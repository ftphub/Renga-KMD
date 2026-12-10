using Renga;
using System.Text;
using System.Globalization;

namespace RengaKMD.Lab;
internal sealed class Diagnostics(IApplication app)
{
    private static string F(double x) => x.ToString("0.######", CultureInfo.InvariantCulture);
    private static string Pt(Point3D p) => $"({F(p.X)}; {F(p.Y)}; {F(p.Z)})";
    private static string Vec(Vector3D p) => $"({F(p.X)}; {F(p.Y)}; {F(p.Z)})";
    private IProject Project() => app.Project ?? throw new InvalidOperationException("Откройте проект Renga.");
    private static string TypeName(Guid g) => g == EntityTypes.Beam ? "Балка" : g == EntityTypes.Column ? "Колонна" : g == EntityTypes.Plate ? "Пластина" : g == EntityTypes.AssemblyInstance ? "Сборка" : g == EntityTypes.Hole ? "Отверстие" : g == EntityTypes.Element ? "Элемент" : g.ToString();
    private string Header(IProject p) => $"Renga KMD 1.5.0 PRE-RELEASE\n{app.ProductName} {app.VersionS}\n{DateTime.Now:O}\nПроект: {p.FilePath}\n";
    public string Inventory()
    {
        var p = Project(); var s = new StringBuilder(Header(p));
        var root = p.Model.GetObjects();
        s.AppendLine($"\nОбъекты модели здания: {root.Count}");
        Count(root,s);
        s.AppendLine($"\nСтили сборок: {p.Assemblies.Count}; чертежи: {p.Drawings2.Count}; спецификации: {p.Schedules.Count}");
        var aggregate = new Dictionary<string,int>();
        int failed=0;
        for(int i=0;i<p.Assemblies.Count;i++)
        {
            try
            {
                var entity=p.Assemblies.GetByIndex(i);
                if(entity is not IModel model) { failed++; continue; }
                foreach(var pair in Counts(model.GetObjects())) aggregate[pair.Key]=aggregate.GetValueOrDefault(pair.Key)+pair.Value;
            }
            catch(Exception ex) { failed++; s.AppendLine($"Ошибка сборки {i}: {ex.Message}"); }
        }
        s.AppendLine("\nСодержимое определений сборок (не умножено на число экземпляров):");
        foreach(var pair in aggregate.OrderBy(x=>x.Key)) s.AppendLine($"{pair.Key}: {pair.Value}");
        s.AppendLine($"Недоступных определений: {failed}");
        return s.ToString();
    }
    private static Dictionary<string,int> Counts(IModelObjectCollection items)
    {
        var result = new Dictionary<string,int>();
        foreach(int id in items.GetIds())
        {
            var o=items.GetById(id); if(o is null) continue;
            string name=TypeName(o.ObjectType); if(name==o.ObjectType.ToString()) name=o.Name+" ["+name+"]";
            result[name]=result.GetValueOrDefault(name)+1;
        }
        return result;
    }
    private static void Count(IModelObjectCollection items,StringBuilder s) { foreach(var pair in Counts(items).OrderBy(x=>x.Key)) s.AppendLine($"{pair.Key}: {pair.Value}"); }
    public string Selection()
    {
        var p=Project(); var s=new StringBuilder(Header(p));
        var v=app.ActiveView ?? throw new InvalidOperationException("Откройте 3D-вид, уровень или сборку.");
        IModel m=p.Model;
        if(v.Type==ViewType.ViewType_Assembly && v is IModelView mv)
            m=p.Assemblies.GetById(mv.RepresentedEntityId) as IModel ?? throw new InvalidOperationException("Модель сборки недоступна.");
        else if(v.Type!=ViewType.ViewType_View3D && v.Type!=ViewType.ViewType_Level) throw new InvalidOperationException("Откройте 3D-вид, уровень или сборку.");
        var ids=(int[])app.Selection.GetSelectedObjects();
        s.AppendLine($"Выделено: {ids.Length}. Анализ первых {Math.Min(ids.Length,30)}.");
        var items=m.GetObjects();
        foreach(int id in ids.Take(30))
        {
            try { var o=items.GetById(id); if(o is null) {s.AppendLine($"ID {id}: недоступен"); continue;} Describe(p,o,s); }
            catch(Exception ex) {s.AppendLine($"Ошибка ID {id}: {ex}");}
        }
        return s.ToString();
    }
    public string DrawingInventory(){var p=Project();var s=new StringBuilder(Header(p));s.AppendLine("READ ONLY · параметры всех листов, без изменений проекта");foreach(int id in p.Drawings2.GetIds()){try{var e=p.Drawings2.GetById(id);s.AppendLine($"\nЛист {e.Name}; ID {id}; GUID {e.UniqueId}");if(e is not IModel dm)continue;var os=dm.GetObjects();foreach(int oid in os.GetIds()){var o=os.GetById(oid);if(o==null)continue;try{s.AppendLine($"\n--- {o.Name} | {o.ObjectType} | ID {o.Id} | GUID {o.UniqueIdS} ---");Try(s,"Параметры",()=>Dump(o.GetParameters(),s));Try(s,"Размещение 2D",()=>{if(o is IPlacement2DObject a){var q=a.GetPlacement();s.AppendLine($"Origin=({F(q.Origin.X)}, {F(q.Origin.Y)}); X=({F(q.AxisX.X)}, {F(q.AxisX.Y)})");}});Try(s,"Границы",()=>{if(o is IRectBoundedObject b){var r=b.BoundRect;s.AppendLine($"HasContent={b.HasContent}; bounds={F(r.Left)},{F(r.Bottom)},{F(r.Right)},{F(r.Top)}");}if(o is ITextObject t){var r=t.BoundRect;s.AppendLine($"Text bounds={F(r.Left)},{F(r.Bottom)},{F(r.Right)},{F(r.Top)}");}});}catch(Exception ex){s.AppendLine("Объект недоступен: "+ex.Message);}}}catch(Exception ex){s.AppendLine("Лист недоступен: "+ex.Message);}}s.AppendLine("\nСпецификации: "+p.Schedules.Count);foreach(int id in p.Schedules.GetIds()){try{var e=p.Schedules.GetById(id);s.AppendLine($"{e.Name} | ID={id} | GUID={e.UniqueId}");if(e is IParameterContainer pc)Dump(pc,s);}catch(Exception ex){s.AppendLine(ex.Message);}}return s.ToString();}
    private static void Describe(IProject p,IModelObject o,StringBuilder s)
    {
        s.AppendLine($"\n--- {o.Name} | {TypeName(o.ObjectType)} | ID {o.Id} | GUID {o.UniqueIdS} ---");
        Try(s,"Марка",()=> {if(o is IObjectWithMark mark)s.AppendLine($"Марка: {mark.Mark}");});
        Try(s,"Размещение",()=> {if(o is ILevelObject l) {var pl=l.GetPlacement(); s.AppendLine($"Уровень ID {l.LevelId}; локальное размещение {Pt(pl.Origin)}; X={Vec(pl.AxisX)}; Z={Vec(pl.AxisZ)}; смещение Z={F(l.VerticalOffset)}");}});
        Try(s,"Параметры объекта",()=> Dump(o.GetParameters(),s));
        Try(s,"Профиль",()=> {
            if(o is IBeamParams b) { var curve=b.GetBaseline(); s.AppendLine($"Базовая линия в координатах уровня: {Pt(curve.GetBeginPoint())} → {Pt(curve.GetEndPoint())}; длина {F(curve.GetLength())}"); var profile=p.BeamStyleManager.GetBeamStyle(b.StyleId).Profile; s.AppendLine($"Стиль {b.StyleId}; контурных областей {profile.Regions.Count}"); Dump(profile.Parameters,s); }
            if(o is IColumnParams c) {s.AppendLine($"Положение колонны (API): {Pt(c.Position)}; высота {F(c.Height)}; стиль {c.StyleId}"); var profile=p.ColumnStyleManager.GetColumnStyle(c.StyleId).Profile; s.AppendLine($"Контурных областей {profile.Regions.Count}"); Dump(profile.Parameters,s);}
        });
    }
    private static void Try(StringBuilder s,string section,Action a) {try {a();}catch(Exception ex){s.AppendLine($"[{section}] {ex.Message}");}}
    private static void Dump(IParameterContainer pc,StringBuilder s)
    {
        if(pc is null) return; var ids=pc.GetIds();
        for(int i=0;i<ids.Count;i++)
        {
            try {var x=pc.Get(ids.Get(i)); object? val=null;
                if(x.HasValue) val=x.ValueType switch {ParameterValueType.ParameterValueType_Double=>x.GetDoubleValue(),ParameterValueType.ParameterValueType_Int=>x.GetIntValue(),ParameterValueType.ParameterValueType_Bool=>x.GetBoolValue(),ParameterValueType.ParameterValueType_String=>x.GetStringValue(),_=>"?"};
                s.AppendLine($"  {x.Definition.Text} [{x.Definition.Name}] = {Convert.ToString(val,CultureInfo.InvariantCulture) ?? "—"} ({x.Definition.ParameterType}; {(x.IsReadOnly?"RO":"RW")}; {x.IdS})");
            } catch(Exception ex){s.AppendLine($"  Параметр {i}: {ex.Message}");}
        }
    }
    public string TestPlate()=>TestPlateAt(NativeCore.At(10000,10000,0));
    internal string TestPlateAt(Placement3D at)
    {
        var p=Project();
        if(p.Shared) throw new InvalidOperationException("Текущий проект находится в совместном доступе (Shared=True). Откройте отдельный локальный RNP.");
        if(app.ActiveView?.Type!=ViewType.ViewType_View3D) throw new InvalidOperationException("Откройте 3D-вид нового проекта.");
        if(p.HasActiveOperation()) throw new InvalidOperationException("Завершите активную операцию Renga.");
        var model=p.Model; var objects=model.GetObjects();

        var a=model.CreateNewEntityArgs(); a.TypeId=EntityTypes.Plate;
        a.Placement3D=at;
        var op=p.CreateOperationWithUndo(model.Id); bool started=false;
        IModelObject? plate=null;
        try {op.Start(); started=true; plate=model.CreateObject(a) ?? throw new InvalidOperationException("Пластина не создана: "+app.LastError); op.Apply(); started=false; }
        catch {if(started) {try{op.Rollback();}catch(Exception ex){Plugin.Log(ex);throw new NativeCore.RollbackFailure("Откат тестовой пластины не удался",ex);}} throw;}
        var s=new StringBuilder(Header(p)); s.AppendLine("Создана штатная пластина с параметрами по умолчанию. Это тест API, не проектный узел. Отмена: Ctrl+Z в Renga.");
        Describe(p,plate!,s); return s.ToString();
    }
}
