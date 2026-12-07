using Renga;
namespace RengaKMD.Lab;
internal sealed partial class ModelNodesCore
{
    // The native triangular profile may have different orientation in the installed catalog.
    // Try only four orthonormal frames, align the actual mesh, and require the three correct corners.
    private static IModelObject PlaceTriangularRib(IProject p,PlatePlan plan,int level,int material,string tag,List<(int,Guid)> created){
        var b=plan.Box;var(u,v)=UV(plan.Axis);double w=Size(b,u),h=Size(b,v),t=Size(b,plan.Axis);NativeCore.Need(plan.Axis is 0 or 1&&p.Profiles.ContainsUniqueId(NativeCore.TriangleShape),"Нет совместимого профиля треугольного ребра; выберите прямоугольное");
        int style=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.TriangleShape,tag,new Dictionary<Guid,double>{{NativeCore.Width,w},{NativeCore.TriangleLength,h}});
        bool innerLow=plan.Role.EndsWith("+",StringComparison.Ordinal);double uIn=innerLow?Lo(b,u)+.05*w:Hi(b,u)-.05*w;double uOut=innerLow?Hi(b,u)-.2*w:Lo(b,u)+.2*w;double low=Lo(b,v)+.05*h,high=Hi(b,v)-.2*h;
        foreach(int sx in new[]{1,-1})foreach(int sz in new[]{1,-1}){int id=0;Guid guid=Guid.Empty;try{var origin=World(plan.Axis,Mid(b,u),Mid(b,v),Lo(b,plan.Axis));var x=plan.Axis==0?NativeCore.V(0,sx,0):NativeCore.V(sx,0,0);var z=plan.Axis==0?NativeCore.V(sz,0,0):NativeCore.V(0,sz,0);var obj=NativeCore.Plate(p,p.Model,NativeCore.At(origin.X,origin.Y,origin.Z,x,z),level,style,material,t,tag);id=obj.Id;guid=obj.UniqueId;var actual=ConnectionCore.MeshBounds(p,id);if(new[]{0,1,2}.All(k=>Near(Size(b,k),Size(actual,k),.5))){NativeCore.Tx(p,()=>{var lo=(ILevelObject)Read(p,id);var pos=lo.GetPlacement();pos.Move(NativeCore.V(b.X0-actual.X0,b.Y0-actual.Y0,b.Z0-actual.Z0));lo.SetPlacement(pos);},p.Model);actual=ConnectionCore.MeshBounds(p,id);double face=Hi(b,plan.Axis);bool Hit(double a,double c)=>BoltPatternCore.SurfacePoint(p,id,plan.Axis,a,c,face);double volume=NativeCore.Volume(Read(p,id));double expected=w*h*t/2e9;if(actual.Near(b)&&Math.Abs(volume-expected)<=Math.Max(1e-10,expected*.005)&&Hit(uIn,low)&&Hit(uOut,low)&&Hit(uIn,high)&&!Hit(uOut,high)){created.Add((id,guid));return Read(p,id);}}
            FastenerCore.Cleanup(p,new[]{(id,guid)});
        }catch(NativeCore.RollbackFailure){throw;}catch(Exception ex){try{FastenerCore.Cleanup(p,new[]{(id,guid)});}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить контрольную фасонку. Не сохраняйте проект.",new AggregateException(ex,cleanup));}throw;}}
        throw new InvalidOperationException("Не подтверждена ориентация треугольного ребра. Используйте прямоугольное ребро или готовый стиль.");
    }
}
