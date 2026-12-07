using Renga;
using System.IO;
using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text;

namespace RengaKMD.Lab;
internal sealed class BetaCore(IApplication app)
{
    private readonly NativeCore core=new(app);
    internal sealed record ProfileChoice(Guid Id,string Name){public override string ToString()=>Id==NativeCore.TriangleShape?Name+" (треугольный профиль SDK)":Name;}
    internal sealed class Dimension(Guid id,string name,double value){public Guid Id{get;}=id; public string Name{get;}=name; public double Value{get;set;}=value;}
    internal enum ProfileObjectKind { Plate, Beam, Column }
    internal sealed record ProfileRecipe(ProfileChoice Profile,NativeCore.PlateChoice Seed,List<Dimension> Dimensions,ProfileObjectKind Kind=ProfileObjectKind.Plate);
    private static (IEntityCollection Collection,Guid StyleType) ProfileStyles(IProject p,ProfileObjectKind kind)=>kind switch{
        ProfileObjectKind.Plate=>(p.PlateStyles,EntityTypes.PlateStyle),
        ProfileObjectKind.Beam=>(p.BeamStyles,EntityTypes.BeamStyle),
        ProfileObjectKind.Column=>(p.ColumnStyles,EntityTypes.ColumnStyle),
        _=>throw new InvalidOperationException("Неизвестный тип объекта")};
    internal List<ProfileChoice> Profiles(){var p=core.Project();return p.Profiles.GetIds().Cast<int>().Select(i=>p.Profiles.GetById(i)).Select(e=>new ProfileChoice(e.UniqueId,e.Name)).OrderBy(e=>e.Name).ToList();}
    internal ProfileRecipe Prepare(ProfileChoice profile,ProfileObjectKind kind=ProfileObjectKind.Plate){var p=core.Project();var (collection,type)=ProfileStyles(p,kind);int id=NativeCore.Style(p,collection,type,profile.Id,NativeCore.Tag()+"-profile-"+kind,new());var e=collection.GetById(id);return new(profile,new(id,e.UniqueId,e.Name),Dimensions(NativeCore.PC(e)),kind);}
    private static List<Dimension> Dimensions(IParameterContainer c){var result=new List<Dimension>();var ids=c.GetIds();for(int i=0;i<ids.Count;i++){var q=c.Get(ids.Get(i));if(q.IsReadOnly||!q.HasValue||q.Definition.ParameterType!=ParameterType.ParameterType_Length)continue;result.Add(new(q.Id,string.IsNullOrWhiteSpace(q.Definition.Text)?q.Definition.Name:q.Definition.Text,q.GetDoubleValue()));}return result;}
    // Never edit the original profile/style. Re-read the seed of the chosen object type.
    private static Dictionary<Guid,double> ProfileValues(IProject p,ProfileRecipe recipe){
        var (collection,_)=ProfileStyles(p,recipe.Kind);NativeCore.Need(collection.Contains(recipe.Seed.Id),"Исходный стиль отсутствует. Загрузите профиль снова.");var seed=collection.GetById(recipe.Seed.Id);
        NativeCore.Need(seed!=null&&seed.UniqueId==recipe.Seed.UniqueId,"Исходный стиль изменён или проект сменился. Загрузите профиль снова.");
        var pc=NativeCore.PC(seed!);NativeCore.Need(NativeCore.Get(pc,Parameters.ProfileId).GetIntValue()==NativeCore.ProfileId(p,recipe.Profile.Id),"Профиль изменён");var actual=Dimensions(pc);NativeCore.Need(actual.Select(x=>x.Id).ToHashSet().SetEquals(recipe.Dimensions.Select(x=>x.Id)),"Набор параметров изменился");
        var vals=recipe.Dimensions.ToDictionary(x=>x.Id,x=>x.Value);NativeCore.Need(vals.Values.All(x=>double.IsFinite(x)&&Math.Abs(x)<=100000),"Недопустимый размер профиля");return vals;
    }
    internal string CreateProfilePlate(ProfileRecipe recipe,double thickness,Placement3D pos,double? expectedVolume=null){
        NativeCore.Need(recipe.Kind==ProfileObjectKind.Plate,"Для пластины загрузите стиль пластины");NativeCore.Need(double.IsFinite(thickness)&&thickness>0&&thickness<=1000,"Толщина 0–1000 мм");var p=core.Project();var vals=ProfileValues(p,recipe);
        var sid=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,recipe.Profile.Id,NativeCore.Tag()+"-custom",vals);return CreateVerified(p,sid,thickness,pos,expectedVolume,"Пластина по профилю «"+recipe.Profile.Name+"»");
    }
    internal string CreateProfileMember(ProfileRecipe recipe,double length,Placement3D pos,bool alongY=false,double? expectedVolume=null){
        NativeCore.Need(recipe.Kind==ProfileObjectKind.Beam||recipe.Kind==ProfileObjectKind.Column,"Выберите балку или колонну");NativeCore.Need(double.IsFinite(length)&&length>0&&length<=100000,"Длина/высота должна быть больше 0 и не более 100000 мм");
        // Current UI supports horizontal beams (+X/+Y) and vertical columns (+Z).
        var org=pos.Origin;pos=NativeCore.At(org.X,org.Y,org.Z);var p=core.Project();var vals=ProfileValues(p,recipe);var (collection,type)=ProfileStyles(p,recipe.Kind);string tag=NativeCore.Tag();
        int sid=NativeCore.Style(p,collection,type,recipe.Profile.Id,tag+"-"+recipe.Kind,vals),mat=0;NativeCore.Tx(p,()=>mat=NativeCore.Material(p,tag+"-steel-demo"));
        var o=recipe.Kind==ProfileObjectKind.Beam?NativeCore.CreateBeam(app,p,p.Model,pos,core.Level(p),sid,mat,length,tag+"-B",alongY):NativeCore.StagedObject(p,p.Model,EntityTypes.Column,pos,core.Level(p),Parameters.ColumnStyleId,sid,Parameters.ColumnHeight,length,mat,tag+"-C");
        int id=o.Id;Guid uid=o.UniqueId;try{
            NativeCore.Need(o.ObjectType==(recipe.Kind==ProfileObjectKind.Beam?EntityTypes.Beam:EntityTypes.Column),"Неверный тип объекта");
            double vol=NativeCore.Volume(o);NativeCore.Need(double.IsFinite(vol)&&vol>0,"Нулевой объём");if(expectedVolume is double v)NativeCore.Need(Math.Abs(vol-v)<=Math.Max(1e-10,v*0.005),$"Объём {vol:R}, ожидалось {v:R}");
            var q=o.GetQuantities();NativeCore.Need(q.Contains(Quantities.NetMass)&&q.Get(Quantities.NetMass).HasValue(),"Не получена масса");double mass=q.Get(Quantities.NetMass).AsMass(MassUnit.MassUnit_Kilograms);NativeCore.Need(double.IsFinite(mass)&&Math.Abs(mass-vol*7850)<=Math.Max(0.001,vol*7850*0.005),"Масса не соответствует объёму и плотности");
            return (recipe.Kind==ProfileObjectKind.Beam?"Штатная балка":"Штатная колонна")+" по профилю «"+recipe.Profile.Name+"»\n"+NativeCore.Describe(o)+$"\nДлина/высота {length:R} мм; V={vol:R} м³; m={mass:R} кг. Материал условный, 7850 кг/м³; марка стали не задана. Контуры и сопряжения требуют проверки.";
        }catch(NativeCore.RollbackFailure){throw;}catch{if(!p.HasActiveOperation()&&p.Model.GetObjects().GetById(id)?.UniqueId==uid)NativeCore.Tx(p,()=>p.Model.DeleteObjectById(id),p.Model);throw;}
    }
    private string CreateVerified(IProject p,int sid,double thickness,Placement3D pos,double? expected,string label){int mat=0;NativeCore.Tx(p,()=>mat=NativeCore.Material(p,NativeCore.Tag()+"-steel-demo"));var o=NativeCore.Plate(p,p.Model,pos,core.Level(p),sid,mat,thickness,NativeCore.Tag()+"-P");int id=o.Id;Guid uid=o.UniqueId;try{double vol=NativeCore.Volume(o);NativeCore.Need(vol>0,"Нулевой объём");if(expected is double v)NativeCore.Need(Math.Abs(vol-v)<=Math.Max(1e-10,v*0.005),$"Объём {vol:R}, ожидалось {v:R}");return label+"\n"+NativeCore.Describe(o)+$"\nV={vol:R} м³; "+(expected.HasValue?"объём проверен":"контуры пользовательского профиля требуют проверки")+". Материал условный, 7850 кг/м³.";}catch{if(!p.HasActiveOperation()&&p.Model.GetObjects().GetById(id)?.UniqueId==uid)NativeCore.Tx(p,()=>p.Model.DeleteObjectById(id),p.Model);throw;}}
    internal string Rod(double diameter,double length,Placement3D pos){NativeCore.Need(double.IsFinite(diameter)&&double.IsFinite(length)&&diameter>0&&diameter<=1000&&length>0&&length<=1000,"Диаметр и длина: >0 и ≤1000 мм");var p=core.Project();int sid=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.Ellipse,NativeCore.Tag()+"-rod",NativeCore.ShapeValues(NativeCore.Ellipse,diameter,diameter));return CreateVerified(p,sid,length,pos,Math.PI*diameter*diameter*length/4e9,"Гладкий стержень — штатная пластина круглого профиля; не резьбовой болт");}
    // SDK 2.51: TriangleProfileId (displayed as «Уголок» in the Russian project).
    // Distinct from LShapeProfileId and OneBevelGussetProfileId; no degenerate bevel.
    internal string Triangle(double w,double h,double thickness,Placement3D pos)
    {
        NativeCore.Need(double.IsFinite(w)&&double.IsFinite(h)&&double.IsFinite(thickness)&&w>0&&h>0&&w<=10000&&h<=10000&&thickness>0&&thickness<=1000,"Недопустимые размеры треугольника");
        var p=core.Project();
        NativeCore.Need(p.Profiles.ContainsUniqueId(NativeCore.TriangleShape),"Штатный TriangleProfileId отсутствует. Выберите готовый треугольный профиль во вкладке «Профили проекта»; STEP не подставляется автоматически.");
        var vals=new Dictionary<Guid,double>{{NativeCore.Width,w},{NativeCore.TriangleLength,h}};
        int sid=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.TriangleShape,NativeCore.Tag()+"-triangle",vals);
        var profile=p.Profiles.GetByUniqueId(NativeCore.TriangleShape);
        return CreateVerified(p,sid,thickness,pos,w*h*thickness/2e9,"Треугольная пластина — штатный TriangleProfileId; имя профиля: "+profile.Name+"; GUID="+NativeCore.TriangleShape+"; катеты "+w+" × "+h+" мм");
    }
    internal string Base(double w,double h,double t,double columnHeight,Placement3D pos)=>core.BuildBase(pos,w,h,t,columnHeight);
    internal string BaseGroup(double w,double h,double t,double columnHeight,int count,double step,Placement3D pos){NativeCore.Need(count>=1&&count<=20&&double.IsFinite(step)&&(count==1||step>=w+100),"Количество 1–20; шаг не менее ширины базы + 100 мм");var messages=new List<string>();for(int i=0;i<count;i++){var pt=pos;var origin=pt.Origin;origin.X+=i*step;pt.Origin=origin;try{messages.Add(Base(w,h,t,columnHeight,pt));}catch(Exception ex){if(ex is NativeCore.RollbackFailure)throw;throw new InvalidOperationException($"Группа: создано {messages.Count} из {count}. Уже созданные сборки сохранены.\n"+string.Join("\n",messages),ex);}}return string.Join("\n\n",messages);}
    internal string Weld(double leg,double length,Placement3D pos){return "Условная геометрия углового шва; не расчёт и не технологическое обозначение.\n"+Triangle(leg,leg,length,pos);}
    internal sealed record PartRow(string Assembly,string Type,string Name,string Mark,string Guid,string Style,string Material,double? Volume,double? Mass);
    private static string TextParam(IParameterContainer c,Guid id){if(!c.Contains(id))return "";var q=c.Get(id);return q.HasValue?q.GetStringValue():"";}
    private static int IntParam(IParameterContainer c,Guid id){if(!c.Contains(id))return 0;var q=c.Get(id);return q.HasValue?q.GetIntValue():0;}
    private static string Name(IEntityCollection c,int id)=>id>0&&c.Contains(id)?c.GetById(id).Name:"";
    internal List<PartRow> Parts(bool selectionOnly){NativeCore.Need(app.HasProject(),"Откройте проект");var p=app.Project;var rows=new List<PartRow>();var selected=selectionOnly?((int[])app.Selection.GetSelectedObjects()).ToHashSet():null;if(selectionOnly)NativeCore.Need(selected!.Count>0,"Выберите детали или сборки на 3D-виде");
        void Walk(IModel model,string path,HashSet<int> stack,bool root){var objects=model.GetObjects();foreach(int id in objects.GetIds()){if(root&&selected!=null&&!selected.Contains(id))continue;var o=objects.GetById(id);if(o==null)continue;var type=o.ObjectType;if(type!=EntityTypes.AssemblyInstance&&type!=EntityTypes.Plate&&type!=EntityTypes.Beam&&type!=EntityTypes.Column&&type!=EntityTypes.Element)continue;var c=o.GetParameters();string mark=TextParam(c,Parameters.Mark);if(type==EntityTypes.AssemblyInstance){int aid=IntParam(c,Parameters.AssemblyId);if(aid<=0||!p.Assemblies.Contains(aid)||!stack.Add(aid))throw new InvalidOperationException("Некорректная или циклическая сборка: "+o.Name);var e=p.Assemblies.GetById(aid);if(e is not IModel sub)throw new InvalidOperationException("Нет модели сборки: "+e.Name);Walk(sub,path+"/"+e.Name+" ["+o.UniqueIdS+"]",stack,false);stack.Remove(aid);continue;}
            string style=type==EntityTypes.Plate?Name(p.PlateStyles,IntParam(c,Parameters.PlateStyleId)):type==EntityTypes.Beam?Name(p.BeamStyles,IntParam(c,Parameters.BeamStyleId)):type==EntityTypes.Column?Name(p.ColumnStyles,IntParam(c,Parameters.ColumnStyleId)):Name(p.ElementStyles,IntParam(c,Parameters.ElementStyleId));string material=Name(p.Materials,IntParam(c,Parameters.MaterialId));double? vol=null,mass=null;try{vol=NativeCore.Volume(o);}catch{}try{var q=o.GetQuantities();if(q.Contains(Quantities.NetMass)){var value=q.Get(Quantities.NetMass);if(value.HasValue())mass=value.AsMass(MassUnit.MassUnit_Kilograms);}}catch{}rows.Add(new(path,type==EntityTypes.Plate?"Пластина":type==EntityTypes.Beam?"Балка":type==EntityTypes.Column?"Колонна":"Элемент",o.Name,mark,o.UniqueIdS,style,material,vol,mass));if(rows.Count>100000)throw new InvalidOperationException("Слишком большая ведомость (>100 000 строк)");}}
        Walk(p.Model,"Здание",new(),true);return rows;}
    internal static string Summary(List<PartRow> rows)=>$"Деталей (с учётом экземпляров сборок): {rows.Count}; масса известных: {rows.Sum(x=>x.Mass??0):0.###} кг; без массы: {rows.Count(x=>x.Mass==null)}. Все балки, колонны, пластины и элементы выбранного охвата; материал/назначение проверяет проектировщик.";
    internal static void ExportXlsx(string path,List<PartRow> rows){
        XNamespace s="http://schemas.openxmlformats.org/spreadsheetml/2006/main",r="http://schemas.openxmlformats.org/officeDocument/2006/relationships",pr="http://schemas.openxmlformats.org/package/2006/relationships",ct="http://schemas.openxmlformats.org/package/2006/content-types";
        var headers=new[]{"Сборка / экземпляр","Тип","Имя","Марка","GUID определения детали","Стиль","Материал","Объём, м³","Масса, кг"};
        XElement Cell(object? value)=>value is double d&&double.IsFinite(d)?new(s+"c",new XElement(s+"v",d.ToString("R",CultureInfo.InvariantCulture))):new(s+"c",new XAttribute("t","inlineStr"),new XElement(s+"is",new XElement(s+"t",new XAttribute(XNamespace.Xml+"space","preserve"),value?.ToString()??"")));
        var data=new XElement(s+"sheetData",new XElement(s+"row",headers.Select(Cell)));foreach(var x in rows)data.Add(new XElement(s+"row",new object?[]{x.Assembly,x.Type,x.Name,x.Mark,x.Guid,x.Style,x.Material,x.Volume,x.Mass}.Select(Cell)));
        var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var zip=ZipFile.Open(tmp,ZipArchiveMode.Create)){void Add(string name,XElement xml){using var stream=zip.CreateEntry(name).Open();new XDocument(new XDeclaration("1.0","UTF-8","yes"),xml).Save(stream);}
        Add("[Content_Types].xml",new(ct+"Types",new XElement(ct+"Default",new XAttribute("Extension","rels"),new XAttribute("ContentType","application/vnd.openxmlformats-package.relationships+xml")),new XElement(ct+"Default",new XAttribute("Extension","xml"),new XAttribute("ContentType","application/xml")),new XElement(ct+"Override",new XAttribute("PartName","/xl/workbook.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),new XElement(ct+"Override",new XAttribute("PartName","/xl/worksheets/sheet1.xml"),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
        XElement Rel(string id,string type,string target)=>new(pr+"Relationship",new XAttribute("Id",id),new XAttribute("Type",r.NamespaceName+"/"+type),new XAttribute("Target",target));Add("_rels/.rels",new(pr+"Relationships",Rel("rId1","officeDocument","xl/workbook.xml")));Add("xl/workbook.xml",new(s+"workbook",new XAttribute(XNamespace.Xmlns+"r",r),new XElement(s+"sheets",new XElement(s+"sheet",new XAttribute("name","Детали"),new XAttribute("sheetId",1),new XAttribute(r+"id","rId1")))));Add("xl/_rels/workbook.xml.rels",new(pr+"Relationships",Rel("rId1","worksheet","worksheets/sheet1.xml")));Add("xl/worksheets/sheet1.xml",new(s+"worksheet",new XElement(s+"cols",Enumerable.Range(1,9).Select(i=>new XElement(s+"col",new XAttribute("min",i),new XAttribute("max",i),new XAttribute("width",i==1?55:i==5?42:i==3||i==6?40:20),new XAttribute("customWidth",1)))),data,new XElement(s+"autoFilter",new XAttribute("ref","A1:I"+(rows.Count+1)))));}
        File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
}
