using System.Globalization;
namespace RengaKMD.Lab;

// Coupled limits transcribed from the frozen Lua geometry contracts 08–13.
// A rejected combination is never sent to the native style builder.
internal static class StdlConstraints
{
    internal static string? Check(FastenerCore.Template t,IReadOnlyDictionary<string,string> v)
    {
        if(StdlKnownFailures.Check(t,v) is string known)return known;
        if(t.Key is not ("LIB_08_PerforatedPlate" or "LIB_09_SlottedPlate" or "LIB_10_PerforatedAngle" or "LIB_11_GussetPlate" or "LIB_12_RoundFlange" or "LIB_13_BentAnchor"))return null;
        const double eps=.00001;
        double N(string k)=>double.Parse(v[k],CultureInfo.InvariantCulture);
        double D(string k)=>N("Dimensions."+k);
        string? Reject(bool ok,string s)=>ok?null:"Проверьте сочетание размеров: "+s;
        string? Grid(string g,double w,double h,Func<double,double,double,bool> inside,bool slot=false){
            double G(string k)=>N(g+"."+k);int nx=(int)G("NX"),ny=(int)G("NY");double dia=G("Diameter"),len=slot?G("SlotLength"):dia;
            if(len<dia)return Reject(false,"длина паза меньше ширины");if(nx==0||ny==0)return null;
            double sx=G("StepX"),sy=G("StepY"),x0=-(nx-1)*sx/2,y0=-(ny-1)*sy/2;
            if(v[g+".Mode"]=="Margins") {sx=nx>1?(w-G("Left")-G("Right"))/(nx-1):0;sy=ny>1?(h-G("Bottom")-G("Top"))/(ny-1):0;x0=nx>1?-w/2+G("Left"):(G("Left")-G("Right"))/2;y0=ny>1?-h/2+G("Bottom"):(G("Bottom")-G("Top"))/2;}
            if((nx>1&&sx<=0)||(ny>1&&sy<=0))return Reject(false,"шаг отверстий должен быть положительным");
            if((nx>1&&sx<=len+eps)||(ny>1&&sy<=len+eps))return Reject(false,"отверстия/пазы пересекаются");
            double a=slot?G("Angle")*Math.PI/180:0,k=(len-dia)/2,dx=k*Math.Cos(a),dy=k*Math.Sin(a);
            foreach(int i in new[]{0,nx-1})foreach(int j in new[]{0,ny-1}){double x=x0+i*sx+G("OffsetX"),y=y0+j*sy+G("OffsetY");if(!inside(x-dx,y-dy,dia/2)||!inside(x+dx,y+dy,dia/2))return Reject(false,"отверстие или паз выходит за край");}
            return null;
        }
        bool Rect(double x,double y,double r,double w,double h)=>Math.Abs(x)+r<w/2-eps&&Math.Abs(y)+r<h/2-eps;
        if(t.Key is "LIB_08_PerforatedPlate" or "LIB_09_SlottedPlate"){double w=D("Width"),h=D("Height");return Grid("Holes",w,h,(x,y,r)=>Rect(x,y,r,w,h),t.Key=="LIB_09_SlottedPlate");}
        if(t.Key=="LIB_10_PerforatedAngle"){double x=D("LegX"),y=D("LegY"),t0=D("Thickness"),l=D("Length");if(x<=t0||y<=t0)return Reject(false,"полка уголка должна быть больше толщины");return Grid("HolesX",x-t0,l,(a,b,r)=>Rect(a,b,r,x-t0,l))??Grid("HolesY",y-t0,l,(a,b,r)=>Rect(a,b,r,y-t0,l));}
        if(t.Key=="LIB_11_GussetPlate"){double w=D("Width"),h=D("Height"),x=w/2,y=h/2;var shape=v["Dimensions.Shape"];var q=new List<(double X,double Y)>();if(shape=="Triangle"){double a=D("ApexOffset");if(Math.Abs(a)>=x)return Reject(false,"вершина фасонки вне основания");q.AddRange([(-x,-y),(x,-y),(a,y)]);}else if(shape=="Trapezoid"){double a=D("LeftCut"),b=D("RightCut");if(a+b>=w)return Reject(false,"верхняя кромка фасонки отсутствует");q.AddRange([(-x,-y),(x,-y),(x-b,y),(-x+a,y)]);}else{double c=D("Chamfer");if(c>=Math.Min(x,y))return Reject(false,"слишком большой скос");if(c==0)q.AddRange([(-x,-y),(x,-y),(x,y),(-x,y)]);else q.AddRange([(-x+c,-y),(x-c,-y),(x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c)]);}
            return Grid("Holes",w,h,(a,b,r)=>{for(int i=0;i<q.Count;i++){var u=q[i];var z=q[(i+1)%q.Count];double dx=z.X-u.X,dy=z.Y-u.Y;if((dx*(b-u.Y)-dy*(a-u.X))/Math.Sqrt(dx*dx+dy*dy)<=r+eps)return false;}return true;});}
        if(t.Key=="LIB_12_RoundFlange"){double o=D("Outer"),b=D("Inner"),r=N("Holes.PCD")/2,d=N("Holes.Diameter");int n=(int)N("Holes.Count");if(o<=b)return Reject(false,"наружный диаметр должен превышать внутренний");if(n==0)return null;if(r+d/2>=o/2-eps||(b>0&&r-d/2<=b/2+eps))return Reject(false,"отверстие выходит за границы кольца");return Reject(n<=1||2*r*Math.Sin(Math.PI/n)>d+eps,"отверстия фланца пересекаются");}
        double dia0=D("Diameter"),radius=D("Radius"),depth=D("Depth"),proj=D("Projection"),foot=D("Foot"),spacing=D("Spacing");string kind=v["Dimensions.Shape"];bool washer=bool.Parse(v["Hardware.Washer"]);double count=N("Hardware.NutCount");if(radius<=dia0/2||depth<=radius)return Reject(false,"малый радиус или глубина загиба");if(kind=="L"&&foot<=0||kind=="J"&&(foot<=0||-depth+radius+foot>=0)||kind!="L"&&kind!="J"&&spacing<2*radius)return Reject(false,"недопустимая геометрия загиба анкера");if((washer?N("Hardware.WasherT"):0)+count*N("Hardware.NutHeight")>proj||washer&&N("Hardware.WasherID")<dia0)return Reject(false,"крепёж не помещается на выступе анкера");if(kind!="L"&&kind!="J"&&spacing<=Math.Max(washer?N("Hardware.WasherOD"):0,count>0?2*N("Hardware.Across")/Math.Sqrt(3):0))return Reject(false,"крепёж пересекается на ветвях анкера");return null;
    }
}
