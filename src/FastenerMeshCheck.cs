using System.Globalization;

namespace RengaKMD.Lab;

// Mesh vertices are checked in the requested insertion frame. A triangulated circle is
// NOT required to touch both coordinate extrema: 9 segments at R22 give width 42.673.
// This is evidence of tessellated geometry, not a BRep or manufacturing certification.
internal static class FastenerMeshCheck
{
    internal readonly record struct Point(double X,double Y,double Z)
    {
        internal double R => Math.Sqrt(X*X+Y*Y);
    }
    private static void Need(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException("Геометрия STDL: "+message);
    }
    private static string N(double n)=>n.ToString("0.###",CultureInfo.InvariantCulture);
    internal static void Circle(IReadOnlyList<Point> pts,double radius,double z,double tol,string label)
    {
        // Points of a circular rim may be duplicated across faces and angularly uneven.
        // Require samples distributed around the axis, not only one matching extreme.
        var angles=pts.Where(p=>Math.Abs(p.Z-z)<=tol&&Math.Abs(p.R-radius)<=tol)
            .Select(p=>Math.Atan2(p.Y,p.X)).OrderBy(a=>a).ToArray();
        Need(angles.Length>=3,label+": нет точек окружности R="+N(radius)+" на Z="+N(z));
        var unique=new List<double>();foreach(double a in angles)if(unique.Count==0||a-unique[^1]>0.01)unique.Add(a);
        if(unique.Count>1&&unique[0]+2*Math.PI-unique[^1]<0.01)unique.RemoveAt(unique.Count-1);
        Need(unique.Count>=3,label+": недостаточно независимых точек окружности");
        double gap=unique[0]+2*Math.PI-unique[^1];for(int i=1;i<unique.Count;i++)gap=Math.Max(gap,unique[i]-unique[i-1]);
        Need(gap<=2*Math.PI/3+0.02,label+": окружность не подтверждена вокруг заданной оси (R="+N(radius)+", Z="+N(z)+")");
    }
    internal static string Verify(FastenerCore.Template t,IReadOnlyDictionary<string,string> values,FastenerCore.Geometry g,IReadOnlyList<Point> pts,double tol)
    {
        Need(pts.Count>=6&&pts.All(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)),"нет корректной объёмной сетки");
        Need(double.IsFinite(tol)&&tol>=0.02&&tol<=0.15,"недостаточная точность экспортных координат; приблизьте деталь к началу координат");
        double D(string k)=>double.Parse(values[k],CultureInfo.InvariantCulture);bool B(string k)=>bool.Parse(values[k]);
        double zmin=pts.Min(p=>p.Z),zmax=pts.Max(p=>p.Z);int checkedRims=0;
        void Close(double a,double b,string label)=>Need(Math.Abs(a-b)<=tol,label+": "+N(a)+" вместо "+N(b));
        void Extents(double lo,double hi){Close(zmin,lo,"нижняя граница вдоль оси");Close(zmax,hi,"верхняя граница вдоль оси");}
        void Rim(double r,double z,string label){Circle(pts,r,z,tol,label);checkedRims++;}
        void Washer(double outer,double inner,double thick,double at){Rim(outer/2,at,"шайба: наружный контур снизу");Rim(inner/2,at,"шайба: отверстие снизу");Rim(outer/2,at+thick,"шайба: наружный контур сверху");Rim(inner/2,at+thick,"шайба: отверстие сверху");}
        void Hex(double s,double at,string label){double r=s/Math.Sqrt(3);for(int i=0;i<6;i++){double a=i*Math.PI/3,x=r*Math.Cos(a),y=r*Math.Sin(a);Need(pts.Any(p=>Math.Abs(p.Z-at)<=tol&&Math.Sqrt((p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y))<=tol),label+": не найден угол шестигранника "+i+" на Z="+N(at));}}
        void Nut(double s,double d,double m,double at){Hex(s,at,"гайка");Hex(s,at+m,"гайка");Rim(d/2,at,"гайка: отверстие снизу");Rim(d/2,at+m,"гайка: отверстие сверху");}
        void Rectangle(double x,double y,double z,string label){foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1})Need(pts.Any(p=>Math.Abs(p.Z-z)<=tol&&Math.Abs(p.X-sx*x/2)<=tol&&Math.Abs(p.Y-sy*y/2)<=tol),label+": нет угла на Z="+N(z));}
        if(t.Key==FastenerCore.PlateKey){
            double w=D("Dimensions.Width"),h=D("Dimensions.Depth"),th=D("Dimensions.Thickness"),su=D("Dimensions.StepU"),sv=D("Dimensions.StepV"),r=D("Dimensions.HoleDiameter")/2;
            Extents(0,th);Rectangle(w,h,0,"пластина");Rectangle(w,h,th,"пластина");
            Need(pts.All(p=>Math.Abs(p.X)<=w/2+tol&&Math.Abs(p.Y)<=h/2+tol),"вершины вне пластины");
            foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){var local=pts.Select(p=>new Point(p.X-i*su/2,p.Y-j*sv/2,p.Z)).ToList();Circle(local,r,0,tol,"отверстие снизу");Circle(local,r,th,tol,"отверстие сверху");}
            return "Габариты пластины и восемь круговых кромок четырёх отверстий подтверждены; сквозной проход дополнительно проверяется в конструкторе узлов.";
        }
        if(t.Key==FastenerCore.Files[5]){
            // Renga centres this non-symmetric STDL profile on its XY bounding box.
            double leg=D("Dimensions.Leg");Extents(0,D("Dimensions.Length"));Close(pts.Max(p=>p.X)-pts.Min(p=>p.X),leg,"катет X");Close(pts.Max(p=>p.Y)-pts.Min(p=>p.Y),leg,"катет Y");
            Close((pts.Max(p=>p.X)+pts.Min(p=>p.X))/2,0,"центр X");Close((pts.Max(p=>p.Y)+pts.Min(p=>p.Y))/2,0,"центр Y");return "Локальные катеты, центр и длина шва проверены; точная форма треугольника и технология сварки не подтверждены.";
        }
        int d=int.Parse(values["Dimensions.Diameter"][1..],CultureInfo.InvariantCulture);var a=FastenerCore.SizeData(d);double s=a[0],k=a[1],m=a[2],wi=a[3],wo=a[4],wt=a[5];
        // The entire tessellation must fit into the analytical envelope. A smaller
        // polygon AABB is allowed only with separate radial evidence below.
        Need(pts.All(p=>Math.Abs(p.X)<=g.X/2+tol&&Math.Abs(p.Y)<=g.Y/2+tol),"вершины выходят за допустимый контур относительно оси вставки");
        if(t.Key==FastenerCore.Files[0]){Extents(0,m);Nut(s,d,m,0);}
        else if(t.Key==FastenerCore.Files[2]){Extents(0,wt);Washer(wo,wi,wt,0);}
        else if(t.Key==FastenerCore.Files[1]){double l=D("Dimensions.Length");Extents(-k,l);Hex(s,-k,"головка");Rim(d/2,l,"стержень: свободный торец");}
        else if(t.Key==FastenerCore.Files[3]){
            double l=D("Dimensions.Length"),grip=D("Dimensions.Grip");bool h=B("Components.Head"),hw=B("Components.HeadWasher"),nw=B("Components.NutWasher");int n=(int)D("Components.NutCount");
            Extents(h?-k:0,l);if(h)Hex(s,-k,"головка");Rim(d/2,l,"стержень: свободный торец");if(!h)Rim(d/2,0,"стержень: начало");if(hw)Washer(wo,wi,wt,0);double z=(hw?wt:0)+grip;if(nw){Washer(wo,wi,wt,z);z+=wt;}for(int i=0;i<n;i++){Nut(s,d,m,z);z+=m;}
        }else{
            Need(t.Key==FastenerCore.Files[4],"неизвестный шаблон");double l=D("Dimensions.Length"),h=D("Dimensions.Projection"),bottom=h-l;Extents(bottom,h);Rim(d/2,bottom,"анкер: нижний торец стержня");Rim(d/2,h,"анкер: верхний торец стержня");double z=0;if(B("Components.Washer")){Washer(wo,wi,wt,z);z+=wt;}for(int i=0;i<(int)D("Components.NutCount");i++){Nut(s,d,m,z);z+=m;}if(B("Components.Plate")){double w=D("Plate.Width"),dep=D("Plate.Depth"),th=D("Plate.Thickness");Rectangle(w,dep,bottom,"анкерная пластина");Rectangle(w,dep,bottom+th,"анкерная пластина");Rim(wi/2,bottom,"отверстие нижней пластины");Rim(wi/2,bottom+th,"отверстие нижней пластины");}
        }
        return "Локальная ось, осевые границы, номинальные контуры и "+checkedRims+" круговых кромок подтверждены по вершинам сетки (допуск "+N(tol)+" мм). Не точная BRep/проверка сплошности.";
    }
    internal static string Regression(bool negative){
        var points=new List<Point>();foreach(double z in new[]{0d,4d})foreach(double r in new[]{12.5,22d})for(int i=0;i<9;i++){double a=i*2*Math.PI/9;points.Add(new(r*Math.Cos(a),r*Math.Sin(a),z));}
        if(!negative){foreach(double z in new[]{0d,4d})foreach(double r in new[]{12.5,22d})Circle(points,r,z,0.04,"регрессия");double w=points.Max(p=>p.X)-points.Min(p=>p.X);Need(Math.Abs(w-42.6732376573)<0.001,"не воспроизведена аппроксимация");return "9-сегментная окружность Ø44: AABB "+N(w)+" мм; номинальный радиус подтверждён.";}
        void Reject(IReadOnlyList<Point> p,double r,double z){bool rejected=false;try{Circle(p,r,z,0.04,"отрицательный тест");}catch(InvalidOperationException){rejected=true;}Need(rejected,"ложное подтверждение окружности");}
        Reject(points,23,0);Reject(points.Select(p=>new Point(p.X+1,p.Y,p.Z)).ToList(),22,0);Reject(points.Where(p=>p.X>=0).ToList(),22,0);Reject(points,22,5);return "Отклонены неверный радиус, смещённая ось, неполная окружность и неверная высота.";
    }
}
