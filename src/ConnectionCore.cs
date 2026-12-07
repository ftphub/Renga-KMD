using Renga;
using System.Text.Json;
using System.Globalization;

namespace RengaKMD.Lab;

// First host-based detailing commands. Plates remain native, independently editable Renga objects.
// A GUID property records the relationship; it is not a native dependent-object constraint.
internal sealed class ConnectionCore(IApplication app)
{
    private readonly NativeCore native=new(app);
    internal static readonly Guid LinkProperty=new("9b0a7e7c-323d-4c7e-96db-153c3fa94c7d");
    private const string LinkName="КМД: связь с конструкцией";
    public enum Face { ColumnBase, BeamStart, BeamEnd }
    public sealed record Bounds(double X0,double Y0,double Z0,double X1,double Y1,double Z1)
    {
        public double X=>X1-X0; public double Y=>Y1-Y0; public double Z=>Z1-Z0;
        public double CX=>(X0+X1)/2; public double CY=>(Y0+Y1)/2; public double CZ=>(Z0+Z1)/2;
        internal bool Near(Bounds b,double t=0.5)=>new[]{X0-b.X0,Y0-b.Y0,Z0-b.Z0,X1-b.X1,Y1-b.Y1,Z1-b.Z1}.All(x=>Math.Abs(x)<=t);
        public override string ToString()=>FormattableString.Invariant($"({X0:0.###}; {Y0:0.###}; {Z0:0.###}) – ({X1:0.###}; {Y1:0.###}; {Z1:0.###}) мм");
    }
    public sealed record Link(Guid Host,Face Face,Bounds HostBounds,Bounds PlateBounds,double Width,double Height,double Thickness,double HostVolume,Guid HostStyle,double? PlateVolume=null,Guid? PlateStyle=null);
    internal sealed record Plan(IModelObject Host,int Level,Bounds HostBounds,Bounds PlateBounds,Placement3D Placement,Guid HostStyle,double HostVolume);
    internal sealed record Created(int Id,Guid Guid,Link Link,string Message);
    internal sealed record Status(Guid Plate,Guid Host,Face Face,string State,string Detail);
    internal static Bounds MeshBounds(IProject p,int id)
    {
        double x0=double.PositiveInfinity,y0=x0,z0=x0,x1=double.NegativeInfinity,y1=x1,z1=x1;int count=0;
        var c=p.DataExporter.GetObjects3D();for(int i=0;i<c.Count;i++){var o=c.Get(i);if(o.ModelObjectId!=id)continue;for(int j=0;j<o.MeshCount;j++){var mesh=o.GetMesh(j);for(int k=0;k<mesh.GridCount;k++){var g=mesh.GetGrid(k);for(int v=0;v<g.VertexCount;v++){var pt=g.GetVertex(v);NativeCore.Need(double.IsFinite(pt.X)&&double.IsFinite(pt.Y)&&double.IsFinite(pt.Z),"Некорректная вершина сетки");x0=Math.Min(x0,pt.X);y0=Math.Min(y0,pt.Y);z0=Math.Min(z0,pt.Z);x1=Math.Max(x1,pt.X);y1=Math.Max(y1,pt.Y);z1=Math.Max(z1,pt.Z);count++;}}}}
        NativeCore.Need(count>0&&x1>x0&&y1>y0&&z1>z0,"Нет объёмной сетки объекта ID="+id);return new(x0,y0,z0,x1,y1,z1);
    }
    private IModelObject Selected(IProject p){var ids=(int[])app.Selection.GetSelectedObjects();NativeCore.Need(ids.Length==1,"Выберите ровно одну балку или колонну в модели здания");return p.Model.GetObjects().GetById(ids[0])??throw new InvalidOperationException("Объект не найден в модели здания");}
    private static IModelObject Read(IProject p,int id)=>p.Model.GetObjects().GetById(id)??throw new InvalidOperationException("Объект не найден: "+id);
    private static Guid StyleKey(IProject p,IModelObject host){bool col=host.ObjectType==EntityTypes.Column;int id=NativeCore.Get(host.GetParameters(),col?Parameters.ColumnStyleId:Parameters.BeamStyleId).GetIntValue();if(id==0)return Guid.Empty;var entity=(col?p.ColumnStyles:p.BeamStyles).GetById(id);return entity?.UniqueId??Guid.Empty;}
    internal string Preview(Face face,double w,double h,double t){var p=native.Project();var plan=Prepare(p,Selected(p),face,w,h,t);return $"Основание: {NativeCore.Describe(plan.Host)}\nГабариты основания: {plan.HostBounds}\nПроектируемая пластина: {plan.PlateBounds}\nУровень ID={plan.Level}. Предварительная геометрическая проверка, не расчёт.";}
    private Plan Prepare(IProject p,IModelObject host,Face face,double w,double h,double t)
    {
        NativeCore.Need(new[]{w,h,t}.All(double.IsFinite)&&w>0&&h>0&&w<=3000&&h<=3000&&t>0&&t<=100,"Стороны 0–3000 мм, толщина 0–100 мм");
        bool col=face==Face.ColumnBase;NativeCore.Need(host.ObjectType==(col?EntityTypes.Column:EntityTypes.Beam),col?"Для базы выберите колонну":"Для торцевой пластины выберите балку");
        var lo=host as ILevelObject??throw new InvalidOperationException("Нет уровня исходной конструкции");int level=lo.LevelId;
        NativeCore.Need(p.Model.GetObjects().GetById(level)?.ObjectType==EntityTypes.Level,"Допускаются только объекты модели здания на уровне");
        var b=MeshBounds(p,host.Id);Bounds dest;Placement3D pos;
        if(col){
            var pl=lo.GetPlacement();NativeCore.Need(Math.Abs(pl.AxisZ.Z-1)<1e-6,"Наклонная колонна не поддерживается");
            NativeCore.Need(w+0.01>=b.X&&h+0.01>=b.Y,"Пластина должна перекрывать габарит сечения колонны в XY");
            dest=new(b.CX-w/2,b.CY-h/2,b.Z0-t,b.CX+w/2,b.CY+h/2,b.Z0);pos=NativeCore.At(b.CX,b.CY,b.Z0-t);
        }else{
            var baseObj=host as IBaseline3DObject??throw new InvalidOperationException("Нет оси балки");var curve=baseObj.GetBaselineInCS(NativeCore.At(0,0,0));var a=curve.GetBeginPoint();var end=curve.GetEndPoint();double dx=end.X-a.X,dy=end.Y-a.Y,dz=end.Z-a.Z;double length=curve.GetLength();
            NativeCore.Need(length>1&&Math.Abs(dz)<0.01&&Math.Abs(length-Math.Sqrt(dx*dx+dy*dy))<0.05,"Поддерживаются только прямые горизонтальные балки");bool alongX=Math.Abs(dy)<0.01&&Math.Abs(dx)>1;bool alongY=Math.Abs(dx)<0.01&&Math.Abs(dy)>1;NativeCore.Need(alongX||alongY,"Пока поддерживаются оси ±X и ±Y");
            bool high=(alongX?dx:dy)>0; if(face==Face.BeamStart)high=!high;
            NativeCore.Need(w+0.01>=(alongX?b.Y:b.X)&&h+0.01>=b.Z,"Пластина должна перекрывать габарит торца балки");
            if(alongX){double x=high?b.X1:b.X0-t;dest=new(x,b.CY-w/2,b.CZ-h/2,x+t,b.CY+w/2,b.CZ+h/2);pos=NativeCore.At(x,b.CY,b.CZ,NativeCore.V(0,1,0),NativeCore.V(1,0,0));}
            else {double y=high?b.Y1:b.Y0-t;dest=new(b.CX-w/2,y,b.CZ-h/2,b.CX+w/2,y+t,b.CZ+h/2);pos=NativeCore.At(b.CX,y,b.CZ,NativeCore.V(1,0,0),NativeCore.V(0,1,0));}
        }
        return new(host,level,b,dest,pos,StyleKey(p,host),NativeCore.Volume(host));
    }
    private static Link? ReadLink(IModelObject o){var c=o.GetProperties();if(!c.Contains(LinkProperty))return null;var property=c.Get(LinkProperty);if(!property.HasValue())return null;var value=property.GetStringValue();return string.IsNullOrWhiteSpace(value)?null:JsonSerializer.Deserialize<Link>(value)??throw new InvalidOperationException("Некорректная связь КМД");}
    private static void EnsureProperty(IProject p){var pm=p.PropertyManager;if(pm.IsPropertyRegistered(LinkProperty)){NativeCore.Need(pm.GetPropertyName(LinkProperty)==LinkName&&pm.GetPropertyType(LinkProperty)==PropertyType.PropertyType_String,"Конфликт GUID свойства КМД");}else NativeCore.Tx(p,()=>pm.RegisterPropertyS(LinkProperty.ToString("B"),LinkName,PropertyType.PropertyType_String));if(!pm.IsPropertyAssignedToType(LinkProperty,EntityTypes.Plate))NativeCore.Tx(p,()=>pm.AssignPropertyToType(LinkProperty,EntityTypes.Plate));}
    internal Created CreateSelected(Face face,double w,double h,double t,NativeCore.PlateChoice? preparedStyle=null)
    {
        var p=native.Project();var plan=Prepare(p,Selected(p),face,w,h,t);Guid hostGuid=plan.Host.UniqueId;int hostId=plan.Host.Id;
        foreach(int id in p.Model.GetObjects().GetIds()){var o=Read(p,id);if(o.ObjectType!=EntityTypes.Plate)continue;var link=ReadLink(o);NativeCore.Need(link==null||link.Host!=hostGuid||link.Face!=face,"Для этой грани уже есть связанная пластина КМД. Удалите её или выберите другую грань.");}
        EnsureProperty(p);string tag=NativeCore.Tag();int style,mat=0;
        if(preparedStyle!=null){var e=p.PlateStyles.GetById(preparedStyle.Id);NativeCore.Need(e!=null&&e.UniqueId==preparedStyle.UniqueId,"Стиль пластины изменился; обновите список");style=preparedStyle.Id;}
        else style=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.Rectangle,tag+"-connection",NativeCore.ShapeValues(NativeCore.Rectangle,w,h));
        NativeCore.Tx(p,()=>mat=NativeCore.Material(p,tag+"-steel-demo"));
        var oNew=NativeCore.Plate(p,p.Model,plan.Placement,plan.Level,style,mat,t,tag+"-P");int idNew=oNew.Id;Guid uid=oNew.UniqueId;
        try{
            var expected=plan.PlateBounds;var actual=MeshBounds(p,idNew);
            // Compensate for style-dependent insertion anchor using measured world-coordinate geometry.
            NativeCore.Need(Math.Abs(actual.X-expected.X)<0.5&&Math.Abs(actual.Y-expected.Y)<0.5&&Math.Abs(actual.Z-expected.Z)<0.5,"Неверные габариты созданной пластины");
            if(!actual.Near(expected)){NativeCore.Tx(p,()=>{var l=(ILevelObject)Read(p,idNew);var pl=l.GetPlacement();pl.Move(NativeCore.V(expected.X0-actual.X0,expected.Y0-actual.Y0,expected.Z0-actual.Z0));l.SetPlacement(pl);},p.Model);actual=MeshBounds(p,idNew);}
            NativeCore.Need(actual.Near(expected),"Пластина не совпала с расчётным положением: "+actual+" / "+expected);
            var host=Read(p,hostId);NativeCore.Need(host.UniqueId==hostGuid&&StyleKey(p,host)==plan.HostStyle&&MeshBounds(p,hostId).Near(plan.HostBounds)&&Math.Abs(NativeCore.Volume(host)-plan.HostVolume)<1e-9,"Исходная конструкция изменилась при создании пластины");
            NativeCore.Need(((ILevelObject)Read(p,idNew)).LevelId==plan.Level,"Пластина создана не на уровне исходной конструкции");double actualVolume=NativeCore.Volume(Read(p,idNew));
            if(preparedStyle==null)NativeCore.CheckPlateVolume(Read(p,idNew),NativeCore.Rectangle,w,h,t,0);
            else NativeCore.Need(actualVolume>0&&actualVolume<=w*h*t/1e9*1.005,"Объём пластины не соответствует её габаритам");
            var link=new Link(hostGuid,face,plan.HostBounds,expected,w,h,t,plan.HostVolume,plan.HostStyle,preparedStyle==null?null:actualVolume,preparedStyle?.UniqueId);NativeCore.Tx(p,()=>Read(p,idNew).GetProperties().Get(LinkProperty).SetStringValue(JsonSerializer.Serialize(link)),p.Model);
            NativeCore.Need(ReadLink(Read(p,idNew))==link,"Связь с GUID основания не сохранилась");
            return new(idNew,uid,link,$"Создана штатная пластина: {NativeCore.Describe(Read(p,idNew))}\nСвязь КМД: {hostGuid}, {face}\nГабариты: {actual}\nИсходная конструкция сохранена. Материал условный 7850 кг/м³. Без крепежа и проверки прочности; связь информационная, не ассоциативная.");
        }catch(NativeCore.RollbackFailure){throw;}catch(Exception error){try{FastenerCore.Cleanup(p,[(idNew,uid)]);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить пластину после ошибки. Не сохраняйте проект.",new AggregateException(error,cleanup));}throw;}
    }
    internal List<Status> CheckAll(){var p=native.Project();var list=new List<Status>();var objs=p.Model.GetObjects();var map=objs.GetIds().Cast<int>().Select(i=>objs.GetById(i)).Where(o=>o!=null).ToDictionary(o=>o.UniqueId,o=>o);foreach(var o in map.Values){if(o.ObjectType!=EntityTypes.Plate)continue;Link? link=null;try{link=ReadLink(o);if(link==null)continue;if(!map.TryGetValue(link.Host,out var host)){list.Add(new(o.UniqueId,link.Host,link.Face,"MISSING","Исходная конструкция удалена"));continue;}if(host.ObjectType!=(link.Face==Face.ColumnBase?EntityTypes.Column:EntityTypes.Beam)){list.Add(new(o.UniqueId,link.Host,link.Face,"STALE","Тип основания изменён"));continue;}bool ok=StyleKey(p,host)==link.HostStyle&&Math.Abs(NativeCore.Volume(host)-link.HostVolume)<1e-9&&MeshBounds(p,host.Id).Near(link.HostBounds)&&MeshBounds(p,o.Id).Near(link.PlateBounds)&&Math.Abs(NativeCore.Get(o.GetParameters(),Parameters.PlateThickness).GetDoubleValue()-link.Thickness)<0.02&&Math.Abs(NativeCore.Volume(o)-(link.PlateVolume??(link.Width*link.Height*link.Thickness/1e9)))<Math.Max(1e-10,(link.PlateVolume??(link.Width*link.Height*link.Thickness/1e9))*0.005)&&(link.PlateStyle==null||p.PlateStyles.GetById(NativeCore.Get(o.GetParameters(),Parameters.PlateStyleId).GetIntValue())?.UniqueId==link.PlateStyle)&&((ILevelObject)o).LevelId==((ILevelObject)host).LevelId;list.Add(new(o.UniqueId,link.Host,link.Face,ok?"OK":"STALE",ok?"Габариты, стиль основания и объём совпадают":"Изменены контрольные параметры/положение; проверьте соединение"));}catch(Exception ex){list.Add(new(o.UniqueId,link?.Host??Guid.Empty,link?.Face??Face.ColumnBase,"ERROR",ex.Message));}}return list;}
    internal string StatusText(){var rows=CheckAll();return $"Связанных пластин: {rows.Count}; OK={rows.Count(x=>x.State=="OK")}; требуется проверка={rows.Count(x=>x.State!="OK")}\n"+string.Join("\n",rows.Select(r=>$"{r.State} | {r.Face} | пластина {r.Plate} | основание {r.Host} | {r.Detail}"));}
}
