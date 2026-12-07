using Renga;
using System.IO;
using System.Globalization;
using System.Text;

namespace RengaKMD.Lab;

// Native-first commands. No existing geometry is modified. All API calls on UI thread.
internal sealed class NativeCore(IApplication app)
{
    internal static readonly Guid Rectangle=new("0aec891f-503a-4802-ab06-670e63dd5b8a"), Ellipse=new("b294773d-4b16-45a3-a29d-30ba259bcd18"), Gusset=new("9fa5c0ad-50fd-4fc9-970f-0ba66c6b5cf5"), IShape=new("e3e442c0-bd44-4d28-af38-31e298367566"), Washer=new("586d2cb3-6e5e-4b8e-90a9-2dbbe3b5737b");
    internal static readonly Guid RoundWasher=new("5ea9d7c2-8e24-4484-bb18-b2b831f9aec2"), RoundOuter=new("3fc7e7e3-7cf9-4a9f-b02e-a64bfde89489"), RoundInner=new("c29dd4dd-6f7c-4a14-a4d9-fecf1a88815d");
    internal static readonly Guid TriangleShape=new("33824293-715b-49ce-8f3b-681296d62fca"), TriangleLength=new("357e1c14-8198-4936-9968-1f7dc84d40d8");
    internal static readonly Guid Width=new("31907aa2-d5f6-4261-9af2-89c2df9345d0"), Height=new("c7d26a7c-e516-4ae4-a586-20f46b67fb7f"), Depth=new("ebbee30a-b521-4abe-ab1d-afc5dc63eea9");
    private static readonly Guid GussetWidth=new("e46e3df2-63e1-45ab-b5c8-be59c4247fba"), GussetLength=new("151da551-9c9b-4eb2-acab-9a40ae582827"), BevelWidth=new("7dfd3f3a-76a2-46b1-a944-28fa1f868555"), BevelLength=new("9f9d551d-ce05-41ec-9a1e-81fcd64043b2");
    private static readonly Guid WasherD1=new("e6198509-21c5-4606-8835-e31b803c1af1"), WasherD2=new("44500c94-a916-4893-9eb7-1c54a1c7f925"), WasherD3=new("1b1a9ec0-b6b2-4f1a-9194-7c2665b37f39");
    private static readonly Guid Web=new("7656ab1a-ab27-48e3-9946-217f0e941917"), Flange=new("7017a292-ed07-495d-a801-cd3bf7b9d328"), Radius=new("bc834358-43ba-42d2-9e5d-26ee117a6049");
    // A known incompatibility of user-supplied style is not an internal construction error.
    internal sealed class PlateStyleMismatch(string message):InvalidOperationException(message) { }
    internal static void ValidatePlateStyle(IProject p,Guid guid,double w,double h,bool bolts){
        if(guid==Guid.Empty)return;
        var e=p.PlateStyles.GetByUniqueId(guid)??throw new PlateStyleMismatch("Стиль пластины отсутствует в проекте. Обновите список или выберите автоматический вариант.");
        var c=PC(e);var pid=Get(c,Parameters.ProfileId).GetIntValue();var profile=p.Profiles.GetById(pid);if(profile==null)throw new PlateStyleMismatch("Профиль выбранного стиля отсутствует. Выберите другой стиль.");
        var shape=profile.UniqueId;Guid? u=null,v=null;
        if(shape==Rectangle||shape==IShape){u=Width;v=Height;}else if(shape==Ellipse){u=Width;v=Depth;}else if(shape==RoundWasher){u=RoundOuter;v=RoundOuter;}else if(shape==Washer){u=WasherD1;v=WasherD2;}else if(shape==Gusset){u=GussetWidth;v=GussetLength;}
        if(u.HasValue&&v.HasValue&&c.Contains(u.Value)&&c.Contains(v.Value)&&Get(c,u.Value).HasValue&&Get(c,v.Value).HasValue){double a=Get(c,u.Value).GetDoubleValue(),b=Get(c,v.Value).GetDoubleValue();
            if(Math.Abs(a-w)>.5||Math.Abs(b-h)>.5)throw new PlateStyleMismatch($"Стиль «{e.Name}»: размеры {a:0.##} × {b:0.##} мм, требуется {w:0.##} × {h:0.##} мм. Выберите подходящий стиль или «Автоматически».");}
        if(bolts&&(shape==Rectangle||shape==Ellipse||shape==IShape||shape==Gusset||shape==RoundWasher))throw new PlateStyleMismatch($"Не подтверждён проход крепежа: стиль «{e.Name}» не является пластиной с четырьмя отверстиями. Выберите подходящий профиль или «Автоматически».");
        // Other project profiles may have arbitrary contours: retain the existing actual mesh/IFC checks.
    }
    internal static void Need(bool b,string msg){if(!b)throw new InvalidOperationException(msg);}
    internal static IParameter Get(IParameterContainer c,Guid id){Need(c.Contains(id),"Нет параметра "+id);return c.Get(id)??throw new InvalidOperationException("Параметр недоступен "+id);}
    private static IParameter W(IParameterContainer c,Guid id){var q=Get(c,id);Need(!q.IsReadOnly,"Только чтение: "+q.Definition.Name);return q;}
    internal static void D(IParameterContainer c,Guid id,double value){var q=W(c,id);string name=q.Definition.Name;try{q.SetDoubleValue(value);}catch(Exception ex){throw new InvalidOperationException($"Запись {name} [{id}] = {value:R} не выполнена (HRESULT=0x{ex.HResult:X8}).",ex);}}
    internal static void I(IParameterContainer c,Guid id,int value){var q=W(c,id);string name=q.Definition.Name;try{q.SetIntValue(value);}catch(Exception ex){throw new InvalidOperationException($"Запись {name} [{id}] = {value} не выполнена (HRESULT=0x{ex.HResult:X8}).",ex);}}
    internal static void S(IParameterContainer c,Guid id,string value)=>W(c,id).SetStringValue(value);
    internal static IParameterContainer PC(IEntity e)=>e as IParameterContainer??throw new InvalidOperationException("Нет IParameterContainer: "+e.Name);
    internal static void Eq(double a,double b,string name)=>Need(double.IsFinite(a)&&Math.Abs(a-b)<0.02,$"{name}: {a} вместо {b}");
    internal static string Tag()=>"KMD-"+DateTime.Now.ToString("yyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")[..6];
    internal static Vector3D V(double x,double y,double z)=>new(){X=x,Y=y,Z=z};
    internal static Placement3D At(double x,double y,double z,Vector3D? axisX=null,Vector3D? axisZ=null)=>new(){Origin=new Point3D{X=x,Y=y,Z=z},xAxis=axisX??V(1,0,0),zAxis=axisZ??V(0,0,1)};
    internal sealed class RollbackFailure(string message,Exception inner):Exception(message,inner) { }
    internal static void Tx(IProject p,Action f,IModel? undo=null){Need(!p.HasActiveOperation(),"Завершите активную операцию Renga.");var op=undo==null?p.CreateOperation():p.CreateOperationWithUndo(undo.Id);bool active=false;try{op.Start();active=true;f();op.Apply();active=false;}catch{if(active)try{op.Rollback();}catch(Exception ex){Plugin.Log(ex);throw new RollbackFailure("Откат не удался. Прекратите работу с модулем и проверьте проект.",ex);}throw;}}
    internal static IEntity Entity(IEntityCollection c,Guid type,string name,string? file=null){var a=c.CreateNewEntityArgs();a.TypeId=type;if(file!=null)a.FilePath=file;var e=c.Create(a)??throw new InvalidOperationException("Не создана сущность "+name);S(PC(e),Parameters.EntityName,name);return e;}
    internal static IModelObject Object(IModel model,Guid type,Placement3D pos,int host,int style){var a=model.CreateNewEntityArgs();a.TypeId=type;a.Placement3D=pos;if(host!=0)a.HostObjectId=host;if(style!=0)a.StyleId=style;return model.CreateObject(a)??throw new InvalidOperationException("Не создан объект "+type);}
    internal static int ProfileId(IProject p,Guid guid){var e=p.Profiles.GetByUniqueId(guid);Need(e!=null,"Профиль отсутствует в проекте: "+guid);return e!.Id;}
    internal static int Material(IProject p,string name){var e=Entity(p.Materials,EntityTypes.Material,name);D(PC(e),Parameters.MassDensity,7850);return e.Id;}
    internal static Dictionary<Guid,double> ShapeValues(Guid shape,double w,double h,double bevel=0){if(shape==RoundWasher){Need(Math.Abs(w-h)<0.001&&bevel>0&&bevel<w,"Круглая шайба: одинаковые наружные диаметры, внутренний меньше наружного");return new(){{RoundOuter,w},{RoundInner,bevel}};}if(shape==Washer)return new(){{WasherD3,bevel},{WasherD1,w},{WasherD2,h}};if(shape==Gusset)return new(){{BevelWidth,bevel},{BevelLength,bevel},{GussetWidth,w},{GussetLength,h}};return new(){{Width,w},{shape==Ellipse?Depth:Height,h}};}
    // Reacquire the entity after each committed operation. Never edit existing user styles.
    private static bool Matches(IParameterContainer c,int pid,Dictionary<Guid,double> values)
    {
        if(!c.Contains(Parameters.ProfileId)||!Get(c,Parameters.ProfileId).HasValue||Get(c,Parameters.ProfileId).GetIntValue()!=pid)return false;
        foreach(var v in values){if(!c.Contains(v.Key))return false;var q=Get(c,v.Key);if(!q.HasValue)return false;double d=q.GetDoubleValue();if(!double.IsFinite(d)||Math.Abs(d-v.Value)>=0.02)return false;}
        return true;
    }
    private static string Available(IParameterContainer c){var sb=new StringBuilder();var ids=c.GetIds();for(int i=0;i<ids.Count;i++){var q=c.Get(ids.Get(i));sb.Append(q.Definition.Name).Append(" [").Append(q.IdS).Append("] ").Append(q.IsReadOnly?"RO":"RW").Append("; ");}return sb.ToString();}
    internal static int Style(IProject p,IEntityCollection collection,Guid type,Guid shape,string name,Dictionary<Guid,double> values)
    {
        int pid=ProfileId(p,shape),id=0;
        foreach(int oldId in collection.GetIds()){
            var old=collection.GetById(oldId);if(old is IParameterContainer pc&&Matches(pc,pid,values))return oldId;
        }
        // 1. Create and commit default style; 2. select profile in its own transaction.
        Tx(p,()=>id=Entity(collection,type,name).Id);
        var before=PC(collection.GetById(id));
        if(Get(before,Parameters.ProfileId).GetIntValue()!=pid){
            Tx(p,()=>I(PC(collection.GetById(id)),Parameters.ProfileId,pid));
        }
        var selected=PC(collection.GetById(id));int actual=Get(selected,Parameters.ProfileId).GetIntValue();
        Need(actual==pid,$"Стиль {name}, ID={id}: Renga не применила смену профиля. Ожидался {pid}, получен {actual}. Доступные параметры: {Available(selected)}. Создайте нужный стиль в Renga вручную и используйте вкладку готовых стилей. Созданный служебный стиль может остаться в проекте.");
        foreach(var v in values)Need(selected.Contains(v.Key),$"Стиль {name}: нет параметра {v.Key}; профиль {actual}; доступно: {Available(selected)}");
        // Update in a single committed dimension operation, re-read each parameter container.
        Tx(p,()=>{foreach(var v in values)D(PC(collection.GetById(id)),v.Key,v.Value);});
        var pcFinal=PC(collection.GetById(id));
        Need(Matches(pcFinal,pid,values),$"Стиль {name}, ID={id}: размеры/профиль не прошли обратное чтение. Доступно: {Available(pcFinal)}");return id;
    }
    private static IModelObject Read(IModel m,int id)=>m.GetObjects().GetById(id)??throw new InvalidOperationException("Объект не найден: "+id);
    // Known successful sequence from tests 07–12; object and style assignment are separate.
    internal static IModelObject StagedObject(IProject p,IModel m,Guid type,Placement3D pos,int host,Guid styleParam,int style,Guid sizeParam,double size,int material,string mark)
    {
        int id=0;Guid uid=Guid.Empty;
        try{
            Tx(p,()=>id=Object(m,type,pos,host,0).Id,m);uid=Read(m,id).UniqueId;
            if(Get(Read(m,id).GetParameters(),styleParam).GetIntValue()!=style)Tx(p,()=>I(Read(m,id).GetParameters(),styleParam,style),m);
            Eq(Get(Read(m,id).GetParameters(),styleParam).GetIntValue(),style,"Стиль объекта");
            Tx(p,()=>D(Read(m,id).GetParameters(),sizeParam,size),m);
            Eq(Get(Read(m,id).GetParameters(),sizeParam).GetDoubleValue(),size,"Размер объекта");
            Tx(p,()=>{var pc=Read(m,id).GetParameters();S(pc,Parameters.Mark,mark);if(material>0)I(pc,Parameters.MaterialId,material);},m);
            var o=Read(m,id);var final=o.GetParameters();Need(Get(final,Parameters.Mark).GetStringValue()==mark,"Марка не записана");if(material>0)Eq(Get(final,Parameters.MaterialId).GetIntValue(),material,"Материал");Eq(Get(final,styleParam).GetIntValue(),style,"Стиль объекта");Eq(Get(final,sizeParam).GetDoubleValue(),size,"Размер объекта");return o;
        }catch(RollbackFailure){throw;}catch(Exception ex){
            if(uid!=Guid.Empty&&!p.HasActiveOperation()){
                try{var current=m.GetObjects().GetById(id);if(current!=null&&current.UniqueId==uid)Tx(p,()=>m.DeleteObjectById(id),m);}catch(RollbackFailure){throw;}catch(Exception cleanup){throw new InvalidOperationException($"Объект ID={id}, GUID={uid} не удалось убрать после ошибки. Проверьте проект. Исходная ошибка: {ex.Message}",new AggregateException(ex,cleanup));}
            }
            throw;
        }
    }
    // Beams are baseline-based objects, not extrusions of a Plate. Commit each change
    // separately (Renga may rebuild style-dependent parameters after Apply).
    internal static IModelObject CreateBeam(IApplication app,IProject p,IModel model,Placement3D pos,int host,int style,int material,double length,string mark,bool alongY)
    {
        int id=0;Guid uid=Guid.Empty;
        try{
            Tx(p,()=>id=Object(model,EntityTypes.Beam,pos,host,0).Id,model);uid=Read(model,id).UniqueId;
            if(Get(Read(model,id).GetParameters(),Parameters.BeamStyleId).GetIntValue()!=style)
                Tx(p,()=>I(Read(model,id).GetParameters(),Parameters.BeamStyleId,style),model);
            Eq(Get(Read(model,id).GetParameters(),Parameters.BeamStyleId).GetIntValue(),style,"Стиль балки");
            // SDK 2.51: SetBaselineInCS/GetBaselineInCS operate in the supplied CS.
            // Use the global identity CS so a Y-aligned beam is not mistaken for a plate
            // or rejected if Renga normalizes its own local frame after changing its path.
            var cs=At(0,0,0);var start=pos.Origin;
            var end=new Point3D{X=start.X+(alongY?0:length),Y=start.Y+(alongY?length:0),Z=start.Z};
            Tx(p,()=>((IBaseline3DObject)Read(model,id)).SetBaselineInCS(cs,app.Math.CreateLineSegment3D(start,end)),model);
            Tx(p,()=>{var pc=Read(model,id).GetParameters();S(pc,Parameters.Mark,mark);if(material>0)I(pc,Parameters.MaterialId,material);},model);
            var o=Read(model,id);Need(o.ObjectType==EntityTypes.Beam&&o is IBeamParams,"Нет штатной балки");
            var c=((IBaseline3DObject)o).GetBaselineInCS(cs);var a=c.GetBeginPoint();var b=c.GetEndPoint();
            Eq(c.GetLength(),length,"Длина оси балки");Eq(a.X,start.X,"Начало X");Eq(a.Y,start.Y,"Начало Y");Eq(a.Z,start.Z,"Начало Z");Eq(b.X-a.X,alongY?0:length,"Направление X");Eq(b.Y-a.Y,alongY?length:0,"Направление Y");Eq(b.Z-a.Z,0,"Направление Z");
            var final=o.GetParameters();Eq(Get(final,Parameters.BeamStyleId).GetIntValue(),style,"Стиль балки");Need(Get(final,Parameters.Mark).GetStringValue()==mark,"Марка не записана");if(material>0)Eq(Get(final,Parameters.MaterialId).GetIntValue(),material,"Материал балки");return o;
        }catch(RollbackFailure){throw;}catch(Exception ex){
            if(uid!=Guid.Empty&&!p.HasActiveOperation()){
                try{var current=model.GetObjects().GetById(id);if(current!=null&&current.UniqueId==uid)Tx(p,()=>model.DeleteObjectById(id),model);}catch(RollbackFailure){throw;}catch(Exception cleanup){throw new InvalidOperationException($"Не удалось удалить тестовую балку ID={id}, GUID={uid} после ошибки.",new AggregateException(ex,cleanup));}
            }
            throw;
        }
    }
    internal static IModelObject Plate(IProject p,IModel model,Placement3D pos,int host,int style,int material,double t,string mark)=>StagedObject(p,model,EntityTypes.Plate,pos,host,Parameters.PlateStyleId,style,Parameters.PlateThickness,t,material,mark);
    internal static double Volume(IModelObject o){var q=o.GetQuantities();Need(q.Contains(Quantities.NetVolume),"Нет NetVolume");var v=q.Get(Quantities.NetVolume);Need(v.HasValue(),"NetVolume не заполнен");return v.AsVolume(VolumeUnit.VolumeUnit_Meters3);}
    internal static string CheckPlateVolume(IModelObject o,Guid shape,double w,double h,double t,double bevel)
    {
        double actual=Volume(o);Need(actual>0,"Объём пластины нулевой");double? expected=shape==Rectangle?w*h*t/1e9:shape==Ellipse?Math.PI*w*h*t/4e9:shape==Gusset?(w*h-bevel*bevel/2)*t/1e9:shape==RoundWasher?Math.PI*(w*w-bevel*bevel)*t/4e9:shape==Washer?(w*h-Math.PI*bevel*bevel/4)*t/1e9:null;
        if(expected is double e)Need(Math.Abs(actual-e)<=Math.Max(1e-10,e*0.005),$"Геометрия объекта ID={o.Id} не соответствует параметрам: объём {actual:R} вместо {e:R} м³. Проверьте форму.");
        return $"V={actual:R} м³"+(expected.HasValue?$"; ожидается {expected.Value:R} м³":"; геометрия пользовательского профиля требует визуального контроля");
    }
    internal static string Describe(IModelObject o)=>$"{o.Name}\nID={o.Id}; GUID={o.UniqueIdS}; тип={o.ObjectType}";
    internal IProject Project(){Need(app.HasProject(),"Откройте проект.");var p=app.Project;Need(!p.Shared,"Текущий проект находится в совместном доступе (Shared=True). Откройте отдельный локальный RNP. Подключение Renga к серверу само по себе не мешает.");Need(!p.HasActiveOperation(),"Завершите активную операцию Renga.");Need(app.ActiveView?.Type==ViewType.ViewType_View3D,"Откройте 3D-вид здания.");return p;}
    internal int Level(IProject p){if(app.ActiveView is IModelView mv){int id=mv.ActiveLevelId;if(id>0&&p.Model.GetObjects().GetById(id)?.ObjectType==EntityTypes.Level)return id;}foreach(int id in p.Model.GetObjects().GetIds())if(p.Model.GetObjects().GetById(id)?.ObjectType==EntityTypes.Level)return id;throw new InvalidOperationException("Не найден уровень.");}
    internal sealed record PlateChoice(int Id,Guid UniqueId,string Name){public override string ToString()=>Name+" ["+Id+"]";}
    internal List<PlateChoice> PlateChoices(){var p=Project();var list=new List<PlateChoice>();foreach(int id in p.PlateStyles.GetIds()){var e=p.PlateStyles.GetById(id);if(e!=null)list.Add(new(id,e.UniqueId,e.Name));}return list.OrderBy(x=>x.Name).ToList();}
    internal string CreatePlateFromStyle(PlateChoice choice,double t,Placement3D pos){Need(t>0&&t<=1000,"Недопустимая толщина");var p=Project();int style=choice.Id;Need(p.PlateStyles.Contains(style)&&p.PlateStyles.GetById(style).UniqueId==choice.UniqueId,"Стиль не найден или проект изменился. Обновите список.");var name=p.PlateStyles.GetById(style).Name;var r=Plate(p,p.Model,pos,Level(p),style,0,t,Tag()+"-P");return "Штатная пластина из существующего стиля: "+name+"\n"+Describe(r)+$"\nТолщина {t} мм; объём {Volume(r):R} м³. Материал не назначен автоматически. Исходный стиль не изменён.";}
    internal Guid PreferredWasher(){var p=Project();if(p.Profiles.ContainsUniqueId(RoundWasher))return RoundWasher;if(p.Profiles.ContainsUniqueId(Washer)){var c=new BetaCore(app);var recipe=c.Prepare(c.Profiles().Single(q=>q.Id==Washer));if(recipe.Dimensions.Select(d=>d.Id).ToHashSet().SetEquals(ShapeValues(Washer,44,44,26).Keys))return Washer;}throw new InvalidOperationException("Нет совместимого профиля круглой или старой квадратной шайбы. Используйте «Профили проекта» либо STDL.");}
    internal string CreatePlate(Guid shape,double w,double h,double t,double bevel,Placement3D pos)
    {
        Need(w>0&&h>0&&t>0&&w<=10000&&h<=10000&&t<=1000,"Недопустимые размеры.");if(shape==Gusset||shape==Washer||shape==RoundWasher)Need(bevel>0&&bevel<Math.Min(w,h),"Скос / диаметр отверстия должен быть меньше обеих сторон.");
        var p=Project();int l=Level(p),sid=Style(p,p.PlateStyles,EntityTypes.PlateStyle,shape,Tag()+"-plate",ShapeValues(shape,w,h,bevel));int material=0;Tx(p,()=>material=Material(p,Tag()+"-steel-demo"));
        var r=Plate(p,p.Model,pos,l,sid,material,t,Tag()+"-P");string check=CheckPlateVolume(r,shape,w,h,t,bevel);return "Штатная пластина Renga создана.\n"+Describe(r)+$"\nРазмеры стиля: {w} × {h}; t={t} мм. {check}. Проверьте форму визуально.\nМатериал: условная сталь, плотность 7850; марка стали не задана.";
    }
    internal static Dictionary<Guid,double> I200Values()=>new(){{Web,8},{Flange,12},{Radius,8},{Width,200},{Depth,200}};
    internal string DemoBase(Placement3D pos)=>BuildBase(pos,400,400,20,600);
    internal string BuildBase(Placement3D pos,double width,double length,double thickness,double columnHeight)
    {
        Need(new[]{width,length,thickness,columnHeight}.All(double.IsFinite)&&width>=400&&length>=400&&width<=3000&&length<=3000&&thickness>0&&thickness<=100&&columnHeight>=200&&columnHeight<=6000,"База: стороны 400–3000, толщина 0–100, колонна 200–6000 мм.");
        var p=Project();int level=Level(p);string tag=Tag();int material=0;Tx(p,()=>material=Material(p,tag+"-steel-demo"));
        int ps=Style(p,p.PlateStyles,EntityTypes.PlateStyle,Rectangle,tag+"-base",ShapeValues(Rectangle,width,length));
        int rs=Style(p,p.PlateStyles,EntityTypes.PlateStyle,Gusset,tag+"-rib",ShapeValues(Gusset,100,140,75));
        int cs=Style(p,p.ColumnStyles,EntityTypes.ColumnStyle,IShape,tag+"-I200",new(){{Web,8},{Flange,12},{Radius,8},{Width,200},{Depth,200}});
        int aid=0;Tx(p,()=>aid=Entity(p.Assemblies,EntityTypes.Assembly,tag+"-BaseDemo").Id);
        IModel AssemblyModel()=>p.Assemblies.GetById(aid) as IModel??throw new InvalidOperationException("Нет модели сборки");
        var baseline=Snapshot(AssemblyModel());
        var expected=new Dictionary<Guid,Guid>();
        string state="";
        try{
            var basePlate=Plate(p,AssemblyModel(),At(0,0,0),0,ps,material,thickness,tag+"-P1");expected.Add(basePlate.UniqueId,EntityTypes.Plate);CheckPlateVolume(basePlate,Rectangle,width,length,thickness,0);
            var col=StagedObject(p,AssemblyModel(),EntityTypes.Column,At(0,0,thickness),0,Parameters.ColumnStyleId,cs,Parameters.ColumnHeight,columnHeight,material,tag+"-C1");expected.Add(col.UniqueId,EntityTypes.Column);
            foreach(var angle in new[]{0.0,Math.PI}){double x=Math.Cos(angle),y=Math.Sin(angle);var rib=Plate(p,AssemblyModel(),At(150*x,150*y,thickness+70,V(x,y,0),V(y,-x,0)),0,rs,material,10,tag+"-R1");expected.Add(rib.UniqueId,EntityTypes.Plate);CheckPlateVolume(rib,Gusset,100,140,10,75);}
            var current=Snapshot(AssemblyModel());var added=current.Where(kv=>!baseline.ContainsKey(kv.Key)).ToDictionary(kv=>kv.Key,kv=>kv.Value);
            state=$"Assembly ID={aid}; исходные={baseline.Count}, итог={current.Count}, новые={added.Count}; ожидаются 4 детали\n"+AssemblyInventory(AssemblyModel());
            // Count newly created part GUIDs, not service objects that existed before creation.
            Need(expected.Count==4&&added.Count==4&&expected.All(kv=>added.TryGetValue(kv.Key,out var actual)&&actual==kv.Value)&&baseline.All(kv=>current.TryGetValue(kv.Key,out var actual)&&actual==kv.Value),"Состав сборки неполный или появились лишние объекты.\n"+state+"\nОжидались: "+string.Join(", ",expected.Keys));
            int inst=0;Tx(p,()=>inst=Object(p.Model,EntityTypes.AssemblyInstance,pos,level,0).Id,p.Model);
            try{
                if(!Get(Read(p.Model,inst).GetParameters(),Parameters.AssemblyId).HasValue||Get(Read(p.Model,inst).GetParameters(),Parameters.AssemblyId).GetIntValue()!=aid)Tx(p,()=>I(Read(p.Model,inst).GetParameters(),Parameters.AssemblyId,aid),p.Model);
                var instance=Read(p.Model,inst);Eq(Get(instance.GetParameters(),Parameters.AssemblyId).GetIntValue(),aid,"Сборка");
                return "ДЕМОНСТРАЦИОННАЯ БАЗА КОЛОННЫ (НЕ ДЛЯ ИЗГОТОВЛЕНИЯ)\n"+Describe(instance)+$"\n{state}\n3 пластины, 1 колонна. Сопряжение рёбер требует визуальной проверки. Анкеры, отверстия и швы не созданы. Несущая способность не проверена.";
            }catch(RollbackFailure){throw;}catch{Tx(p,()=>p.Model.DeleteObjectById(inst),p.Model);throw;}
        }catch(RollbackFailure){throw;}catch(Exception ex){throw new InvalidOperationException($"База {tag}, определение {aid}. Ожидалось созданных деталей {expected.Count}.\n{AssemblyInventory(AssemblyModel())}\n{ex.Message}",ex);}
    }
    internal static Dictionary<Guid,Guid> Snapshot(IModel m){var result=new Dictionary<Guid,Guid>();var objs=m.GetObjects();foreach(int i in objs.GetIds()){var o=objs.GetById(i);if(o!=null)result.Add(o.UniqueId,o.ObjectType);}return result;}
    internal static string AssemblyInventory(IModel m){var sb=new StringBuilder();var objs=m.GetObjects();sb.AppendLine($"Всего GetObjects.Count={objs.Count}; model ID={m.Id}");foreach(int i in objs.GetIds()){var o=objs.GetById(i);if(o!=null)sb.AppendLine(Describe(o));}return sb.ToString();}

    internal string InsertStep(string file,Placement3D pos,double w,double h,double d)
    {
        Need(File.Exists(file),"Файл отсутствует");var p=Project();int l=Level(p),sid=0,id=0;string tag=Tag();
        string hash;using(var stream=File.OpenRead(file))hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))[..16];
        string name="KMD-STEP-"+hash+"-"+Path.GetFileNameWithoutExtension(file);
        foreach(int i in p.ElementStyles.GetIds()){var old=p.ElementStyles.GetById(i);if(old.Name==name){sid=i;break;}}
        bool reused=sid!=0;
        if(!reused)Tx(p,()=>sid=Entity(p.ElementStyles,EntityTypes.ElementStyle,name,Path.GetFullPath(file)).Id);
        var pc=PC(p.ElementStyles.GetById(sid));double aw=Get(pc,Parameters.ElementWidth).GetDoubleValue(),ah=Get(pc,Parameters.ElementHeight).GetDoubleValue(),ad=Get(pc,Parameters.ElementDepth).GetDoubleValue();
        Need(double.IsFinite(aw)&&aw>0&&double.IsFinite(ah)&&ah>0&&double.IsFinite(ad)&&ad>0,"Некорректные габариты стиля элемента.");
        bool expected=w>0&&h>0&&d>0;if(expected){Eq(aw,w,"Ширина импорта");Eq(ah,h,"Высота импорта");Eq(ad,d,"Глубина импорта");}
        Tx(p,()=>{var o=Object(p.Model,EntityTypes.Element,pos,l,sid);id=o.Id;S(o.GetParameters(),Parameters.Mark,tag+"-E");},p.Model);
        var r=p.Model.GetObjects().GetById(id);Eq(Get(r.GetParameters(),Parameters.ElementStyleId).GetIntValue(),sid,"Стиль элемента");
        return "STEP → стиль элемента → экземпляр Renga.\n"+Describe(r)+$"\nШ/В/Г: {aw} / {ah} / {ad} мм. "+(expected?"Габариты совпадают с введёнными.":"Ожидаемые габариты не введены; возможна подстановка стандартной геометрии Renga.")+(reused?"\nИспользован существующий стиль из этого проекта. Проверьте, что стиль не изменён вручную.":"\nСоздан новый стиль.")+"\nПроверьте форму визуально. Материал и масса не назначены автоматически; это не штатная пластина/метиз.";
    }
}
