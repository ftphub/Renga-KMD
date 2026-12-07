using Renga;
using System.IO;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace RengaKMD.Lab;

// Deliberately narrow analytic IFC4 reader. Recognises a single horizontal extrusion
// with circular voids, as exported by Renga 9.4 for native plates. Rejects everything
// else. It is not a general IFC parser, and never modifies a model.
internal static class IfcPlateBores
{
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private sealed record Entity(string Type,string[] Args);
    internal sealed record Circle(double X,double Y,double R);
    internal sealed record Profile(List<Circle> Holes,double X0,double Y0,double Z0,double X1,double Y1,double Z1,double Volume)
    {
        internal bool Clears(double x,double y,double r)=>Holes.Any(h=>Math.Sqrt((h.X-x)*(h.X-x)+(h.Y-y)*(h.Y-y))+r<=h.R+1e-7);
        internal string Summary()=>string.Join("; ",Holes.Select(h=>FormattableString.Invariant($"({h.X:0.###};{h.Y:0.###}) Ø{2*h.R:0.###}")));
    }
    private readonly record struct Pose(double X,double Y,double Z,double C,double S)
    {
        internal static Pose Identity=>new(0,0,0,1,0);
        internal (double X,double Y) Point(double x,double y)=>(X+C*x-S*y,Y+S*x+C*y);
        internal Pose Then(Pose b){var (x,y)=Point(b.X,b.Y);return new(x,y,Z+b.Z,C*b.C-S*b.S,S*b.C+C*b.S);}
        internal bool IsIdentity=>Math.Abs(X)+Math.Abs(Y)+Math.Abs(Z)+Math.Abs(C-1)+Math.Abs(S)<1e-7;
    }
    private static void Need(bool b,string msg){if(!b)throw new InvalidOperationException("IFC: "+msg);}
    private static double Num(string s){Need(double.TryParse(s,NumberStyles.Float,Inv,out var d)&&double.IsFinite(d),"не число: "+s);return d;}
    private static int Ref(string s){Need(s.StartsWith('#')&&int.TryParse(s[1..],NumberStyles.None,Inv,out _),"не ссылка: "+s);return int.Parse(s[1..],Inv);}
    private static string[] Split(string s){var result=new List<string>();int depth=0,start=0;bool quote=false;for(int i=0;i<s.Length;i++){char c=s[i];if(c=='\''){if(quote&&i+1<s.Length&&s[i+1]=='\''){i++;continue;}quote=!quote;}else if(!quote){if(c=='(')depth++;else if(c==')')depth--;else if(c==','&&depth==0){result.Add(s[start..i].Trim());start=i+1;}Need(depth>=0,"несбалансированные скобки");}}Need(!quote&&depth==0,"незакрытые аргументы");result.Add(s[start..].Trim());return result.ToArray();}
    private static string[] List(string s){Need(s.StartsWith('(')&&s.EndsWith(')'),"ожидался список: "+s);return Split(s[1..^1]);}
    internal static string GlobalId(Guid g){const string chars="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_$";var n=BigInteger.Parse("0"+g.ToString("N"),NumberStyles.AllowHexSpecifier,Inv);var a=new char[22];for(int i=21;i>=0;i--){n=BigInteger.DivRem(n,64,out var rem);a[i]=chars[(int)rem];}return new string(a);}
    internal static Profile Parse(string path,Guid guid)
    {
        Need(new FileInfo(path).Length<=64*1024*1024,"файл больше 64 МБ; аналитическая проверка ограничена");
        var ents=new Dictionary<int,Entity>();var re=new Regex(@"^\s*#(\d+)\s*=\s*([A-Z0-9_]+)\((.*)\);\s*$",RegexOptions.CultureInvariant);
        foreach(var line in File.ReadLines(path)){var m=re.Match(line);if(!m.Success)continue;int id=int.Parse(m.Groups[1].Value,Inv);ents.Add(id,new(m.Groups[2].Value,Split(m.Groups[3].Value)));}
        Entity Get(string r,string type){Need(ents.TryGetValue(Ref(r),out var e)&&e.Type==type,"ожидался "+type+" "+r);return e!;}
        Entity Any(string r){Need(ents.TryGetValue(Ref(r),out var e),"нет сущности "+r);return e!;}
        double[] Point(string r,string type="IFCCARTESIANPOINT")=>List(Get(r,type).Args[0]).Select(Num).ToArray();
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-7;
        bool Vec(string r,double x,double y,double z){if(r=="$")return true;var a=Point(r,"IFCDIRECTION");return a.Length==3&&Near(a[0],x)&&Near(a[1],y)&&Near(a[2],z);}
        Pose Axis(string r){var a=Get(r,"IFCAXIS2PLACEMENT3D").Args;var pt=Point(a[0]);Need(pt.Length==3&&Vec(a[1],0,0,1),"не горизонтальная ось +Z");var x=a[2]=="$"?new[]{1d,0d,0d}:Point(a[2],"IFCDIRECTION");Need(x.Length==3&&Near(x[2],0)&&Near(x[0]*x[0]+x[1]*x[1],1),"не единичная горизонтальная ось X");return new(pt[0],pt[1],pt[2],x[0],x[1]);}
        Pose Placement(string r,int depth=0){Need(depth<32,"слишком глубокая цепочка размещения");if(r=="$")return Pose.Identity;var a=Get(r,"IFCLOCALPLACEMENT").Args;return Placement(a[0],depth+1).Then(Axis(a[1]));}
        var project=ents.Values.Single(e=>e.Type=="IFCPROJECT");var units=List(Get(project.Args[^1],"IFCUNITASSIGNMENT").Args[0]).Select(Any).Where(e=>e.Type=="IFCSIUNIT"&&e.Args[1]==".LENGTHUNIT.").ToArray();Need(units.Length==1&&units[0].Args[2]==".MILLI."&&units[0].Args[3]==".METRE.","ожидались миллиметры");
        var plate=ents.Values.Single(e=>e.Type=="IFCPLATE"&&e.Args[0]=="'"+GlobalId(guid)+"'");var pose=Placement(plate.Args[5]);
        Entity Body(string r){var e=Get(r,"IFCPRODUCTDEFINITIONSHAPE");return List(e.Args[2]).Select(x=>Get(x,"IFCSHAPEREPRESENTATION")).Single(x=>x.Args[1]=="'Body'");}
        Entity Item(Entity body){var items=List(body.Args[3]);Need(items.Length==1,"требуется один элемент Body");return Any(items[0]);}
        var item=Item(Body(plate.Args[6]));if(item.Type=="IFCMAPPEDITEM"){
            var map=Get(item.Args[0],"IFCREPRESENTATIONMAP").Args;Need(Axis(map[0]).IsIdentity,"неединичная исходная матрица отображения");var tr=Get(item.Args[1],"IFCCARTESIANTRANSFORMATIONOPERATOR3D").Args;var pt=Point(tr[2]);Need(tr.Length==5&&Vec(tr[0],1,0,0)&&Vec(tr[1],0,1,0)&&Vec(tr[4],0,0,1)&&pt.Length==3&&pt.All(x=>Near(x,0))&&(tr[3]=="$"||Near(Num(tr[3]),1)),"неединичная матрица отображения");item=Item(Get(map[1],"IFCSHAPEREPRESENTATION"));}
        Need(item.Type=="IFCEXTRUDEDAREASOLID","не одиночная экструзия");var ex=item.Args;pose=pose.Then(ex[1]=="$"?Pose.Identity:Axis(ex[1]));Need(Vec(ex[2],0,0,1),"экструзия не +Z");double thickness=Num(ex[3]);Need(thickness>0,"неположительная толщина");var profile=Get(ex[0],"IFCARBITRARYPROFILEDEFWITHVOIDS").Args;
        Circle CircleOf(string r){var c=Get(r,"IFCCIRCLE").Args;var a=Get(c[0],"IFCAXIS2PLACEMENT2D").Args;var pt=Point(a[0]);Need(pt.Length==2&&Num(c[1])>0,"некорректная окружность");var p=pose.Point(pt[0],pt[1]);return new(p.X,p.Y,Num(c[1]));}
        var holes=List(profile[3]).Select(CircleOf).ToList();Need(holes.Count>0&&holes.Count<=256,"нет круглых отверстий либо их слишком много");double x0,y0,x1,y1,area;var outer=Any(profile[2]);
        if(outer.Type=="IFCCIRCLE"){var c=CircleOf(profile[2]);x0=c.X-c.R;y0=c.Y-c.R;x1=c.X+c.R;y1=c.Y+c.R;area=Math.PI*c.R*c.R;Need(holes.All(h=>Math.Sqrt((h.X-c.X)*(h.X-c.X)+(h.Y-c.Y)*(h.Y-c.Y))+h.R<c.R),"отверстие вне окружности");}
        else{
            Need(outer.Type=="IFCINDEXEDPOLYCURVE","неподдерживаемый наружный контур");var raw=Get(outer.Args[0],"IFCCARTESIANPOINTLIST2D");var pts=List(raw.Args[0]).Select(v=>List(v).Select(Num).ToArray()).ToArray();Need(pts.Length==4&&pts.All(v=>v.Length==2),"наружный контур не прямоугольник");var segments=List(outer.Args[1]);Need(segments.SequenceEqual(new[]{"IFCLINEINDEX((1,2))","IFCLINEINDEX((2,3))","IFCLINEINDEX((3,4))","IFCLINEINDEX((4,1))"}),"неподдерживаемые сегменты прямоугольника");var world=pts.Select(v=>pose.Point(v[0],v[1])).ToArray();x0=world.Min(v=>v.X);x1=world.Max(v=>v.X);y0=world.Min(v=>v.Y);y1=world.Max(v=>v.Y);Need(x1>x0&&y1>y0&&world.All(v=>(Near(v.X,x0)||Near(v.X,x1))&&(Near(v.Y,y0)||Near(v.Y,y1)))&&world.Distinct().Count()==4&&Enumerable.Range(0,4).All(i=>Near(world[i].X,world[(i+1)%4].X)||Near(world[i].Y,world[(i+1)%4].Y)),"повёрнутый или непрямоугольный наружный контур");area=(x1-x0)*(y1-y0);Need(holes.All(h=>h.X-h.R>x0&&h.X+h.R<x1&&h.Y-h.R>y0&&h.Y+h.R<y1),"отверстие вне прямоугольника");}
        for(int i=0;i<holes.Count;i++)for(int j=0;j<i;j++){var a=holes[i];var b=holes[j];Need(Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y))>a.R+b.R,"пересечение отверстий");}
        double volume=(area-holes.Sum(h=>Math.PI*h.R*h.R))*thickness/1e9;Need(volume>0,"неположительный объём");return new(holes,x0,y0,pose.Z,x1,y1,pose.Z+thickness,volume);
    }
    internal static Profile Read(IApplication app,IProject p,IModelObject o,ConnectionCore.Bounds b)
    {
        // Temporary local export only. Never save the RNP and never upload the file.
        string dir=Path.Combine(Path.GetTempPath(),"RengaKMD-IFC-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{string path=Path.Combine(dir,"check.ifc");var settings=app.CreateIfcExportSettings();settings.Version=IfcVersion.IfcVersion_4;Need(p.ExportToIfc2(path,false,settings)==0&&File.Exists(path),"экспорт не выполнен");var profile=Parse(path,o.UniqueId);var box=new ConnectionCore.Bounds(profile.X0,profile.Y0,profile.Z0,profile.X1,profile.Y1,profile.Z1);Need(box.Near(b,1.5),"координаты IFC и сетки не согласуются: "+box+" / "+b);double volume=NativeCore.Volume(o);Need(Math.Abs(profile.Volume-volume)<=Math.Max(1e-10,volume*0.005),"объём IFC и Renga не согласуется");return profile;}
        finally{Directory.Delete(dir,true);}
    }
}
