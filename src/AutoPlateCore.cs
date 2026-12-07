using Renga;
using B=RengaKMD.Lab.ConnectionCore.Bounds;
namespace RengaKMD.Lab;
internal sealed partial class ModelNodesCore
{
    private IModelObject PlaceAutoPlate(IProject p,Options o,PlatePlan plan,int level,List<(int,Guid)> created){
        var b=plan.Box;var(u,v)=UV(plan.Axis);var t=fasteners.PlateTemplate();var values=FastenerCore.PlateValues(Size(b,u),Size(b,v),Size(b,plan.Axis),o.StepU,o.StepV,Hole(o));
        var made=fasteners.Create(t,values,At(plan.Axis,Mid(b,u),Mid(b,v),Lo(b,plan.Axis)),level);created.Add((made.Id,made.Guid));
        NativeCore.Need(ConnectionCore.MeshBounds(p,made.Id).Near(b),"Габариты или размещение STDL-пластины не совпали с узлом");
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1})NativeCore.Need(BoltPatternCore.BoreClearProjected(p,made.Id,plan.Axis,Mid(b,u)+i*o.StepU/2,Mid(b,v)+j*o.StepV/2,o.Diameter/2.0+.2),"Не подтверждён проход через отверстия STDL-пластины; увеличьте диаметр отверстия или выберите штатный стиль");
        NativeCore.Need(BoltPatternCore.SurfacePoint(p,made.Id,plan.Axis,Mid(b,u),Mid(b,v),Hi(b,plan.Axis)),"Не подтверждён металл в центре STDL-пластины");return Read(p,made.Id);
    }
    internal Group InsertBase(Options o,Placement3D point,double height,Guid columnStyle=default){
        Validate(o);NativeCore.Need(IsBase(o.Kind),"Выберите БК-03 или БК-04");NativeCore.Need(double.IsFinite(height)&&height>=200&&height<=10000,"Высота колонны 200–10000 мм");var p=native.Project();var org=point.Origin;NativeCore.Need(new[]{org.X,org.Y,org.Z}.All(double.IsFinite),"Некорректная точка вставки");var existing=MeshIndex(p);Free(existing,new B(org.X-o.Width/2,org.Y-o.Height/2,org.Z-o.Length,org.X+o.Width/2,org.Y+o.Height/2,org.Z+o.Thickness+height),new HashSet<int>(),"место готовой базы");
        int material=0;string tag=NativeCore.Tag();NativeCore.Tx(p,()=>material=NativeCore.Material(p,tag+"-steel-demo"));int level=native.Level(p);int cs=columnStyle==Guid.Empty?NativeCore.Style(p,p.ColumnStyles,EntityTypes.ColumnStyle,NativeCore.IShape,tag+"-I200",NativeCore.I200Values()):(p.ColumnStyles.GetByUniqueId(columnStyle)??throw new InvalidOperationException("Выберите существующий стиль колонны")).Id;int id=0;Guid uid=Guid.Empty;var prev=(int[])app.Selection.GetSelectedObjects();
        try{var col=NativeCore.StagedObject(p,p.Model,EntityTypes.Column,NativeCore.At(org.X,org.Y,org.Z+o.Thickness),level,Parameters.ColumnStyleId,cs,Parameters.ColumnHeight,height,material,tag+"-C");id=col.Id;uid=col.UniqueId;var b=ConnectionCore.MeshBounds(p,id);double dx=org.X-b.CX,dy=org.Y-b.CY,dz=org.Z+o.Thickness-b.Z0;if(Math.Abs(dx)+Math.Abs(dy)+Math.Abs(dz)>.01)NativeCore.Tx(p,()=>{var l=(ILevelObject)Read(p,id);var pos=l.GetPlacement();pos.Move(NativeCore.V(dx,dy,dz));l.SetPlacement(pos);},p.Model);
        app.Selection.SetSelectedObjects(new int[]{id});return Create(o);}catch(NativeCore.RollbackFailure){throw;}catch(Exception error){try{FastenerCore.Cleanup(p,[(id,uid)]);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить новую колонну. Не сохраняйте проект.",new AggregateException(error,cleanup));}throw;}finally{try{app.Selection.SetSelectedObjects(prev);}catch(Exception ex){Plugin.Log(ex);}}
    }
}
