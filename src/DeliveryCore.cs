using Renga;
using System.IO;
using System.Text;
using System.Globalization;
using System.Text.Json;

namespace RengaKMD.Lab;

internal sealed partial class ModelNodesCore
{
    // Existing recipes only. No new library entries or design-strength claims.
    internal static readonly string[] GalleryCodes=["LB-11","LS-04","LC-04","LF-06","LJ-08","LZ-02"];
    internal string CreateReleaseGallery(string folder,Placement3D origin,string report,bool suiteZone=false){
        var p=native.Project();var baseline=NativeCore.Snapshot(p.Model);NativeCore.Need(suiteZone||baseline.Values.All(t=>t==EntityTypes.Level),"Выберите новый пустой проект для галереи узлов");
        var catalog=LoadExpandedCatalog(folder);var recipes=GalleryCodes.Select(code=>{var e=catalog.Single(q=>q.Code==code);return BuildCatalog(e,CatalogDefaults(e),20,Anchors[0]);}).ToArray();
        var pt=origin.Origin;var previous=(int[])app.Selection.GetSelectedObjects();var lines=new List<string>();Directory.CreateDirectory(report);
        void Note(string line){lines.Add(line);File.WriteAllLines(Path.Combine(report,"gallery.txt"),lines,new UTF8Encoding(true));}
        try{
            Note(CreateDemoCatalog(origin));
            for(int i=0;i<recipes.Length;i++){var r=recipes[i];var point=NativeCore.At(pt.X+(i%3)*4000,pt.Y+4000+(i/3)*4000,pt.Z);PreviewCustom(r,point);var g=CreateCustom(r,point);NativeCore.Need(g.Parts.Count==r.Parts.Count,"Не подтверждён состав примера "+r.Name);Note(GalleryCodes[i]+" · "+r.Name+" · деталей "+g.Parts.Count+" · GUID узла "+g.Id);File.WriteAllText(Path.Combine(report,GalleryCodes[i]+".json"),JsonSerializer.Serialize(g,new JsonSerializerOptions{WriteIndented=true}));}
            var after=NativeCore.Snapshot(p.Model);NativeCore.Need(baseline.All(k=>after.TryGetValue(k.Key,out var t)&&t==k.Value),"Исходные объекты галереи изменились");Note("Готово: 3 узла на каркасе + 6 схем компонентов. Не для изготовления.");return string.Join("\n",lines)+"\nОтчёт: "+report;
        }catch(NativeCore.RollbackFailure ex){Note("FATAL: "+ex);throw;}catch(Exception ex){Note("FAIL: "+ex);try{var created=Objects(p).Values.Where(o=>!baseline.ContainsKey(o.UniqueId)&&o.ObjectType!=EntityTypes.Level).Select(o=>(o.Id,o.UniqueId)).ToList();FastenerCore.Cleanup(p,created);Note("Созданные экземпляры удалены; служебные стили могут остаться.");}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить неполную галерею. Не сохраняйте проект.",new AggregateException(ex,cleanup));}throw;}finally{try{app.Selection.SetSelectedObjects(previous);}catch(Exception ex){Plugin.Log(ex);}}
    }
}

// Draft documentation: actual Renga views by existing marks, not fabricated dimension entities.
internal sealed class DrawingDraftCore(IApplication app)
{
    private readonly NativeCore native=new(app);
    internal sealed record Row(int Id,Guid Guid,string Mark,string Name,string Type,double X,double Y,double Z);
    private static string Mark(IModelObject o){var c=o.GetParameters();return c.Contains(Parameters.Mark)&&c.Get(Parameters.Mark).HasValue?c.Get(Parameters.Mark).GetStringValue()??"":"";}
    private static bool Supported(Guid t)=>t==EntityTypes.Plate||t==EntityTypes.Beam||t==EntityTypes.Column||t==EntityTypes.Element||t==EntityTypes.AssemblyInstance;
    internal List<Row> Preview(){var p=native.Project();var ids=((int[])app.Selection.GetSelectedObjects()).Distinct().ToArray();NativeCore.Need(ids.Length>0&&ids.Length<=30,"Выберите от 1 до 30 объектов в 3D-модели");var objects=p.Model.GetObjects();var rows=new List<Row>();foreach(int id in ids){var o=objects.GetById(id)??throw new InvalidOperationException("Выбранный объект недоступен");var mark=Mark(o);var b=ConnectionCore.MeshBounds(p,id);rows.Add(new(id,o.UniqueId,mark,o.Name,Supported(o.ObjectType)&&!string.IsNullOrWhiteSpace(mark)?"Вид по марке":"Только данные для ручного оформления",b.X,b.Y,b.Z));}return rows;}
    private static string Q(string s)=>"\""+s.Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";
    internal static void SaveCsv(string path,IEnumerable<Row> rows){var lines=new List<string>{"ID;GUID;Марка;Наименование;Режим;Габарит X, мм;Габарит Y, мм;Габарит Z, мм"};foreach(var r in rows)lines.Add(string.Join(";",r.Id,r.Guid,Q(r.Mark),Q(r.Name),Q(r.Type),r.X.ToString("R",CultureInfo.InvariantCulture),r.Y.ToString("R",CultureInfo.InvariantCulture),r.Z.ToString("R",CultureInfo.InvariantCulture)));File.WriteAllLines(path,lines,new UTF8Encoding(true));}
    private static IModelObject New2(IModel model,Guid type,double x,double y){var a=model.CreateNewEntityArgs();a.TypeId=type;a.Placement2D=new Placement2D{Origin=new Point2D{X=x,Y=y},xAxis=new Vector2D{X=1,Y=0}};return model.CreateObject(a)??throw new InvalidOperationException("Не создан объект чертежа "+type);}
    private static void Text(IModel model,double x,double y,string value){var t=New2(model,EntityTypes.DrawingText,x,y) as ITextObject??throw new InvalidOperationException("Нет ITextObject");var doc=t.GetRichTextDocument();var token=new RichTextToken{Text=value,FontFamily="Arial",FontCapSize=3,FontColor=new Renga.Color{Red=0,Green=0,Blue=0,Alpha=255}};if(doc.ParagraphCount==0)doc.AppendParagraph(new[]{token});else{var para=doc.GetParagraph(0);int n=para.TokenCount;para.AppendToken(token);for(int j=0;j<n;j++)para.RemoveToken(0);}KmdDrawingAutomation.SetTextBounds(t,value,3);}
    internal string Create(Row row,double x,double y,double gap){var p=native.Project();NativeCore.Need(row.Type=="Вид по марке","Выберите штатную деталь или экземпляр сборки для вида; STDL пока оформляйте вручную");NativeCore.Need(new[]{x,y,gap}.All(double.IsFinite)&&x>=10&&y>=20&&gap>=40&&x+gap<=1000&&y<=1000,"Проверьте диапазоны координат листа и шаг видов");
        var obj=p.Model.GetObjects().GetById(row.Id);NativeCore.Need(obj!=null&&obj.UniqueId==row.Guid&&Mark(obj)==row.Mark&&Supported(obj.ObjectType),"Предпросмотр устарел: обновите выделение");var b=ConnectionCore.MeshBounds(p,row.Id);NativeCore.Need(Math.Abs(b.X-row.X)<.05&&Math.Abs(b.Y-row.Y)<.05&&Math.Abs(b.Z-row.Z)<.05,"Предпросмотр устарел: изменились габариты");
        string name=NativeCore.Tag()+"-draft";int drawingId=0;NativeCore.Tx(p,()=>drawingId=NativeCore.Entity(p.Drawings2,EntityTypes.Drawing,name).Id);var e=p.Drawings2.GetById(drawingId);NativeCore.Need(e is IModel&&e is IDrawing,"Созданный чертёж не поддерживает IModel / IDrawing: "+name);var dm=(IModel)e!;var viewIds=new List<int>();
        // A worksheet with real model data is useful even if this runtime refuses the view binding.
        try{NativeCore.Tx(p,()=>{Text(dm,x,y-10,"Марка: "+row.Mark);Text(dm,x,y-16,FormattableString.Invariant($"Габарит XYZ: {row.X:0.##} × {row.Y:0.##} × {row.Z:0.##} мм (справочно)"));Text(dm,x,Math.Max(2,y-22),"ЧЕРНОВИК — проверить виды, масштаб и размеры");},dm);}
        catch(NativeCore.RollbackFailure){throw;}catch(Exception ex){throw new InvalidOperationException("Не удалось записать даже текст чертежа "+name+"; удалите пустой лист вручную. "+ex.Message,ex);}
        string? blocked=null;
        try{NativeCore.Tx(p,()=>{foreach(var d in new[]{2,3}){var o=New2(dm,EntityTypes.EmbeddedEntityView,x+(d-2)*gap,y);var pc=o.GetParameters();var mark=NativeCore.Get(pc,Parameters.ObjectMark);var direction=NativeCore.Get(pc,Parameters.ObjectViewDirection);if(mark.IsReadOnly||direction.IsReadOnly){blocked="API_LIMITATION: ObjectMark="+(mark.IsReadOnly?"RO":"RW")+"; ObjectViewDirection="+(direction.IsReadOnly?"RO":"RW");throw new InvalidOperationException(blocked);}NativeCore.S(pc,Parameters.ObjectMark,row.Mark);NativeCore.I(pc,Parameters.ObjectViewDirection,d);viewIds.Add(o.Id);}},dm);}
        catch(NativeCore.RollbackFailure){throw;}
        catch(Exception) when(blocked!=null){return "Ручной режим: создан лист "+name+" с маркой и справочными габаритами, без видов. "+blocked+". Откройте лист и вставьте штатный вид объекта по марке «"+row.Mark+"». Запись RO не выполнялась.";}
        catch(Exception ex){throw new InvalidOperationException("Виды не созданы; текстовый лист "+name+" оставлен для ручной вставки. "+ex.Message,ex);}
        var report=new List<string>();bool content=true;foreach(int id in viewIds){var v=dm.GetObjects().GetById(id);NativeCore.Need(v!=null&&NativeCore.Get(v.GetParameters(),Parameters.ObjectMark).GetStringValue()==row.Mark&&NativeCore.Get(v.GetParameters(),Parameters.ObjectViewDirection).GetIntValue()==2+viewIds.IndexOf(id),"Не подтверждена марка вида; проверьте лист "+name);bool has=v is IRectBoundedObject r&&r.HasContent;content&=has;report.Add("Вид ID="+id+"; HasContent="+has);}
        return (content?"Создан черновик ":"ВНИМАНИЕ: содержание вида не подтверждено; вставьте/проверьте виды вручную на листе ")+name+". Откройте его в обозревателе проекта.\n"+string.Join("\n",report)+"\nГабариты — справочный текст, не ассоциативные размеры; выноски и обозначения сварки вручную.";
    }
}
