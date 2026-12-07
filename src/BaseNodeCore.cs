using Renga;

namespace RengaKMD.Lab;

// Model-first template: native perforated plate + 4 editable STDL anchors.
// A column may be selected or explicitly created in free space. Existing objects are never moved.
internal sealed class BaseNodeCore(IApplication app,FastenerCore fasteners)
{
    private readonly NativeCore native=new(app);
    internal sealed record Options(NativeCore.PlateChoice Plate,double Width,double Depth,double Thickness,int Diameter,double AnchorLength,double Projection,double StepX,double StepY,bool Washer,int Nuts);
    internal sealed record Result(Guid Host,ConnectionCore.Created Plate,BoltPatternCore.Result Anchors,string Detail);
    internal static void Validate(Options o){
        NativeCore.Need(new[]{o.Width,o.Depth,o.Thickness,o.AnchorLength,o.Projection,o.StepX,o.StepY}.All(double.IsFinite)&&o.Width>0&&o.Depth>0&&o.Width<=3000&&o.Depth<=3000&&o.Thickness>0&&o.Thickness<=100&&o.StepX>0&&o.StepY>0&&o.StepX<o.Width&&o.StepY<o.Depth,"Некорректные размеры базы");
        NativeCore.Need(new[]{8,10,12,14,16,20,24,30,36}.Contains(o.Diameter)&&o.Nuts>=0&&o.Nuts<=2,"Некорректный крепёж");
        var a=FastenerCore.SizeData(o.Diameter);NativeCore.Need(o.AnchorLength-o.Projection>o.Thickness&&o.Projection>0&&o.Projection>=o.Nuts*a[2]+(o.Washer?a[5]:0),"Недостаточная длина или выступ анкера");
    }
    internal static void Clearance(ConnectionCore.Bounds b,Options o){
        NativeCore.Need(b.X<=o.Width+.01&&b.Y<=o.Depth+.01,"Пластина меньше сечения колонны");
        var a=FastenerCore.SizeData(o.Diameter);double radius=Math.Max(o.Diameter/2.0,Math.Max(o.Nuts>0?a[0]/Math.Sqrt(3):0,o.Washer?a[4]/2:0));
        NativeCore.Need(o.StepX>2*radius&&o.StepY>2*radius&&(o.Width-o.StepX)/2>radius&&(o.Depth-o.StepY)/2>radius,"Комплекты крепежа не помещаются на пластине");
        // Conservative rejection of intersection with the entire bounding rectangle of the column.
        NativeCore.Need(o.StepX/2-radius>b.X/2||o.StepY/2-radius>b.Y/2,"Анкеры пересекают габарит колонны. Увеличьте шаг или размер пластины.");
    }
    private static IModelObject Selected(IApplication app,IProject p){var ids=(int[])app.Selection.GetSelectedObjects();NativeCore.Need(ids.Length==1,"Выберите одну колонну здания");var o=p.Model.GetObjects().GetById(ids[0]);NativeCore.Need(o!=null&&o.ObjectType==EntityTypes.Column,"Выберите одну штатную колонну здания");return o!;}
    private static void CheckStyle(IProject p,Options o){var e=p.PlateStyles.GetById(o.Plate.Id);NativeCore.Need(e!=null&&e.UniqueId==o.Plate.UniqueId,"Выбранный стиль пластины отсутствует; обновите каталог");}
    internal string Preview(Options o){var p=native.Project();Validate(o);CheckStyle(p,o);var host=Selected(app,p);Clearance(ConnectionCore.MeshBounds(p,host.Id),o);return new ConnectionCore(app).Preview(ConnectionCore.Face.ColumnBase,o.Width,o.Depth,o.Thickness)+$"\nСтиль с отверстиями: {o.Plate.Name}; 4 анкера M{o.Diameter}, L={o.AnchorLength}, H={o.Projection}, шаг {o.StepX}×{o.StepY}. Проход через реальные отверстия проверяется после создания пластины, до установки анкеров. Без расчёта прочности.";}
    internal Result CreateSelected(Options o){
        var p=native.Project();Validate(o);CheckStyle(p,o);var host=Selected(app,p);var hostId=host.Id;var hostGuid=host.UniqueId;var before=ConnectionCore.MeshBounds(p,hostId);Clearance(before,o);
        var sel=app.Selection;var previous=(int[])sel.GetSelectedObjects();ConnectionCore.Created? plate=null;BoltPatternCore.Result? anchors=null;
        try{
            plate=new ConnectionCore(app).CreateSelected(ConnectionCore.Face.ColumnBase,o.Width,o.Depth,o.Thickness,o.Plate);
            sel.SetSelectedObjects(new[]{plate.Id});NativeCore.Need(((int[])sel.GetSelectedObjects()).SequenceEqual(new[]{plate.Id}),"Не удалось выделить новую пластину");
            // Uses the same bore and mesh checks as the standalone fastener-pattern command.
            anchors=new BoltPatternCore(app,fasteners).Create(true,o.Diameter,o.AnchorLength,o.Projection,o.StepX,o.StepY,false,o.Washer,o.Nuts);
            NativeCore.Need(anchors.Items.Count==4&&anchors.Plate==plate.Guid&&p.Model.GetObjects().GetById(hostId)?.UniqueId==hostGuid&&ConnectionCore.MeshBounds(p,hostId).Near(before),"Не подтверждён состав узла или исходная колонна изменилась");
            return new(hostGuid,plate,anchors,$"БК-АНК: штатная опорная пластина {o.Plate.Name}, 4 анкера M{o.Diameter}; исходная колонна сохранена.\nГеометрическая проверка отверстий, габаритов и осей пройдена. Крепёж отдельно в здании, связи по GUID. Без фундамента, рёбер, швов, расчёта прочности и полной проверки коллизий. Подрезки вручную.");
        }catch(NativeCore.RollbackFailure){throw;}catch(Exception error){try{var ids=anchors?.Items.Select(i=>(i.Id,i.Guid)).ToList()??new List<(int,Guid)>();if(plate!=null)ids.Add((plate.Id,plate.Guid));FastenerCore.Cleanup(p,ids);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось очистить неполный узел. Не сохраняйте проект.",new AggregateException(error,cleanup));}throw;}
        finally{RestoreSelection(()=>sel.SetSelectedObjects(previous));}
    }
    private static void RestoreSelection(Action action){try{action();}catch(Exception ex){Plugin.Log(ex);}}
    internal Result Insert(Options o,NativeCore.PlateChoice columnStyle,double height,Placement3D pos){
        var p=native.Project();Validate(o);CheckStyle(p,o);NativeCore.Need(double.IsFinite(height)&&height>0&&height<=100000,"Недопустимая высота колонны");var e=p.ColumnStyles.GetById(columnStyle.Id);NativeCore.Need(e!=null&&e.UniqueId==columnStyle.UniqueId,"Стиль колонны не найден; обновите каталог");
        var sel=app.Selection;var previous=(int[])sel.GetSelectedObjects();int id=0;Guid uid=Guid.Empty;
        try{
            int mat=0;var tag=NativeCore.Tag();NativeCore.Tx(p,()=>mat=NativeCore.Material(p,tag+"-steel-demo"));var org=pos.Origin;var col=NativeCore.StagedObject(p,p.Model,EntityTypes.Column,NativeCore.At(org.X,org.Y,org.Z+o.Thickness),native.Level(p),Parameters.ColumnStyleId,columnStyle.Id,Parameters.ColumnHeight,height,mat,tag+"-C");id=col.Id;uid=col.UniqueId;
            // Make the specified point the actual centre of the base, even for an offset column style.
            var b=ConnectionCore.MeshBounds(p,id);double dx=org.X-b.CX,dy=org.Y-b.CY,dz=org.Z+o.Thickness-b.Z0;
            if(Math.Abs(dx)+Math.Abs(dy)+Math.Abs(dz)>.01){NativeCore.Tx(p,()=>{var l=(ILevelObject)p.Model.GetObjects().GetById(id);var placement=l.GetPlacement();placement.Move(NativeCore.V(dx,dy,dz));l.SetPlacement(placement);},p.Model);}
            b=ConnectionCore.MeshBounds(p,id);NativeCore.Need(Math.Abs(b.CX-org.X)<.5&&Math.Abs(b.CY-org.Y)<.5&&Math.Abs(b.Z0-org.Z-o.Thickness)<.5,"Не подтверждена точка вставки новой колонны");
            sel.SetSelectedObjects(new[]{id});var res=CreateSelected(o);return res with{Detail="Создан новый узел с колонной в свободной точке. "+res.Detail};
        }catch(NativeCore.RollbackFailure){throw;}catch(Exception error){try{FastenerCore.Cleanup(p,[(id,uid)]);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить новую колонну. Не сохраняйте проект.",new AggregateException(error,cleanup));}throw;}finally{RestoreSelection(()=>sel.SetSelectedObjects(previous));}
    }
    internal List<NativeCore.PlateChoice> ColumnStyles(){var p=native.Project();return p.ColumnStyles.GetIds().Cast<int>().Select(i=>p.ColumnStyles.GetById(i)).Select(e=>new NativeCore.PlateChoice(e.Id,e.UniqueId,e.Name)).OrderBy(e=>e.Name).ToList();}
}
