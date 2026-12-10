using Renga;
namespace RengaKMD.Lab;
internal sealed partial class KmdDrawingAutomation
{
    // All coordinates passed to this builder are in millimetres on the sheet.
    private static List<Stroke> WeldStrokes(P a,P b,bool factory,double step,double size,int side=1,double angle=45,bool ends=false,double offset=0)
    {
        NativeCore.Need(double.IsFinite(step)&&double.IsFinite(size)&&step>=0.1&&size>=0.1&&size<=step&&step<=100&&size<=30,"Проверьте размеры на листе: 0,1 ≤ длина ≤ шаг; шаг ≤ 100 мм, длина ≤ 30 мм");
        NativeCore.Need((side==1||side==-1)&&double.IsFinite(angle)&&angle>=15&&angle<=165&&double.IsFinite(offset)&&offset>=0,"Проверьте сторону, угол (15–165°) и отступ засечек");
        double dx=b.X-a.X,dy=b.Y-a.Y,len=Math.Sqrt(dx*dx+dy*dy);
        NativeCore.Need(double.IsFinite(len)&&len>size&&len/step<=500,"Линия слишком короткая или слишком много засечек");
        double ux=dx/len,uy=dy/len,nx=-uy*side,ny=ux*side,k=size/Math.Sqrt(2),r=angle*Math.PI/180;
        double along=factory?k/2:size*Math.Cos(r);
        double left=factory?k/2:Math.Max(0,-along),right=factory?k/2:Math.Max(0,along);
        var positions=new List<double>();
        void Add(double d){if(d>=left-1e-8&&d<=len-right+1e-8)positions.Add(d);}
        if(ends){NativeCore.Need(offset*2<=len,"Отступы крайних засечек превышают длину линии");Add(Math.Max(offset,left));Add(Math.Min(len-offset,len-right));}
        for(double d=step/2;d<=len-step/2+.000001;d+=step)Add(d);
        var result=new List<Stroke>();double previous=double.NegativeInfinity;
        foreach(double d in positions.OrderBy(x=>x))
        {
            if(d-previous<Math.Max(0.000001,factory?k:size*0.1))continue;
            previous=d;double x=a.X+ux*d,y=a.Y+uy*d;
            P Pt(double t,double n)=>new(x+ux*t+nx*n,y+uy*t+ny*n);
            if(factory){result.Add(new(Pt(-k/2,0),Pt(k/2,k)));result.Add(new(Pt(k/2,0),Pt(-k/2,k)));}
            else result.Add(new(Pt(0,0),Pt(along,size*Math.Sin(r))));
        }
        NativeCore.Need(result.Count>0,"На линии не помещается ни одной засечки. Уменьшите шаг, длину или отступ.");
        return result;
    }
    private static double WeldSheetValue(double value,bool modelUnits,double scale)
    {
        NativeCore.Need(double.IsFinite(value)&&double.IsFinite(scale)&&scale>=1&&scale<=1000,"Масштаб 1:N: N от 1 до 1000");
        return modelUnits?value/scale:value;
    }
    internal string AddWelds(bool factory,double step,double size,string text,bool removeSource=false,bool modelUnits=false,double scale=1,int side=1,double angle=45,bool ends=false,double offset=0)
    {
        step=WeldSheetValue(step,modelUnits,scale);size=WeldSheetValue(size,modelUnits,scale);offset=WeldSheetValue(offset,modelUnits,scale);
        var p=Project();var av=app.ActiveView as IModelView;
        NativeCore.Need(av!=null&&av.Type==ViewType.ViewType_Drawing,"Откройте чертёж");
        var dm=p.Drawings2.GetById(av!.RepresentedEntityId) as IModel??throw new InvalidOperationException("Нет модели чертежа");
        var ids=((int[])app.Selection.GetSelectedObjects()).Distinct().ToArray();
        NativeCore.Need(ids.Length>0&&ids.Length<=20,"Выберите 1–20 прямых вспомогательных линий сварных швов");
        NativeCore.Need(text.Length<=150,"Слишком длинная аннотация шва");
        var lines=new List<Stroke>();var labels=new List<Label>();var sources=new List<(int Id,Guid Uid,string Evidence)>();
        foreach(int id in ids)
        {
            var obj=dm.GetObjects().GetById(id);
            NativeCore.Need(obj!=null&&obj.ObjectType==EntityTypes.DrawingLine&&obj is IBaseline2DObject,"Выберите только самостоятельные прямые линии чертежа");
            if(removeSource)NativeCore.Need(!obj!.Pinned,"Закреплённую вспомогательную линию нельзя удалить");
            var c=((IBaseline2DObject)obj!).GetBaselineInCS(SheetCs());var a=c.GetBeginPoint();var b=c.GetEndPoint();
            double dx=b.X-a.X,dy=b.Y-a.Y,len=Math.Sqrt(dx*dx+dy*dy);
            NativeCore.Need(len>0&&Math.Abs(len-c.GetLength())<.01,"Поддерживается только прямолинейный шов");
            lines.AddRange(WeldStrokes(new(a.X,a.Y),new(b.X,b.Y),factory,step,size,side,angle,ends,offset));
            if(removeSource)sources.Add((id,obj!.UniqueId,Evidence(obj!)));
            if(!string.IsNullOrWhiteSpace(text))labels.Add(new(new((a.X+b.X)/2-dy/len*side*(size+2),(a.Y+b.Y)/2+dx/len*side*(size+2)),text));
        }
        NativeCore.Need(lines.Count>0&&lines.Count<=2000,"Нет засечек либо превышен лимит");
        NativeCore.Tx(p,()=>{
            foreach(var l in lines)Line(dm,l);
            foreach(var t in labels)Text(dm,t);
            // Delete only the explicitly selected original line objects, after all graphics were created.
            foreach(var s in sources){var obj=dm.GetObjects().GetById(s.Id);NativeCore.Need(obj!=null&&obj.UniqueId==s.Uid&&obj.ObjectType==EntityTypes.DrawingLine&&Evidence(obj!)==s.Evidence,"Вспомогательная линия изменилась: операция отменена");dm.DeleteObjectById(s.Id);}
        },dm);
        return $"Добавлено {lines.Count} графических засечек / {labels.Count} подписей; удалено вспомогательных линий: {sources.Count}. Шаг на листе {N(step)} мм, длина {N(size)} мм. Ctrl+Z отменяет всю операцию. Проверьте обозначение по проекту.";
    }
    private static string WeldRegression()
    {
        var a=new P(0,0);var b=new P(30,0);
        var f=WeldStrokes(a,b,true,5,2);var m=WeldStrokes(a,b,false,5,2);
        NativeCore.Need(f.Count==12&&m.Count==6,"Некорректное количество засечек");
        var scaled=WeldStrokes(a,b,false,WeldSheetValue(50,true,10),WeldSheetValue(20,true,10));
        NativeCore.Need(m.SequenceEqual(scaled),"Ошибка пересчёта масштаба");
        var opposite=WeldStrokes(a,b,false,5,2,-1);
        NativeCore.Need(m.Zip(opposite).All(z=>Math.Abs(z.First.B.Y+z.Second.B.Y)<1e-8&&Math.Abs(z.First.B.X-z.Second.B.X)<1e-8),"Ошибка стороны шва");
        var ends=WeldStrokes(a,b,true,5,2,1,45,true,1);
        NativeCore.Need(ends.Count>=f.Count&&ends.All(s=>s.A.X>=-1e-8&&s.B.X<=30+1e-8&&s.A.X<=30+1e-8&&s.B.X>=-1e-8),"Крайние засечки выходят за границу");
        return "Кресты, одиночные засечки, масштаб 1:10, сторона, крайние засечки — PASS. Удаление исходных линий проверяется на листе.";
    }
}
