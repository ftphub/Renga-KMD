using System.IO;
using System.Text.Json;
using System.Globalization;
using Renga;

namespace RengaKMD.Lab;

// Original, declarative geometry recipes. No proprietary connection algorithms or geometry.
internal sealed partial class ModelNodesCore
{
    internal sealed record CatalogParameter(string Key,string Label,double Default,double Min,double Max);
    internal sealed record CatalogPart(string Name,int Kind,int Axis,double[][] Dimensions,string Pattern);
    internal sealed record CatalogEntry(string Code,string Category,string Name,string Description,string Anchor,bool AllowOverlap,List<CatalogParameter> Parameters,List<CatalogPart> Parts)
    {
        public string Display=>Code+" · "+Name;
        public bool HasHoles=>Parts.Any(p=>p.Pattern=="plate");
        public bool HasFasteners=>Parts.Any(p=>p.Pattern is "bolt" or "anchor" or "anchor_double" or "anchor_plate");
    }
    internal static List<CatalogEntry> LoadExpandedCatalog(string folder)
    {
        var path=Path.Combine(folder,"ConnectionCatalog","catalog.json");
        NativeCore.Need(File.Exists(path),"Нет файла расширенного каталога: "+path);
        var rows=JsonSerializer.Deserialize<List<CatalogEntry>>(File.ReadAllText(path))??throw new InvalidOperationException("Некорректный каталог");
        NativeCore.Need(rows.Count==58&&rows.Select(x=>x.Code).Distinct().Count()==rows.Count,"Некорректный состав каталога");return rows;
    }
    internal static Dictionary<string,double> CatalogDefaults(CatalogEntry entry)=>entry.Parameters.ToDictionary(p=>p.Key,p=>p.Default);
    internal CustomRecipe BuildCatalog(CatalogEntry entry,IReadOnlyDictionary<string,double> parameters,int diameter,string anchor,double dx=0,double dy=0,double dz=0,bool includeFasteners=true,bool washers=true)
    {
        NativeCore.Need(new[]{8,10,12,14,16,20,24,30,36}.Contains(diameter),"Недопустимый диаметр крепежа");
        var values=CatalogDefaults(entry);foreach(var par in entry.Parameters){NativeCore.Need(parameters.TryGetValue(par.Key,out double val)&&double.IsFinite(val)&&val>=par.Min&&val<=par.Max,"Вне диапазона: "+par.Label);values[par.Key]=val;}
        double Get(string key)=>values.TryGetValue(key,out double val)?val:0;
        var sizes=FastenerCore.SizeData(diameter);double wt=washers?sizes[5]:0;
        var vector=new[]{1d,Get("W"),Get("H"),Get("T"),Get("R"),Get("G"),wt,Get("SU"),Get("SV")};
        double Eval(double[] terms){NativeCore.Need(terms.Length==vector.Length&&terms.All(double.IsFinite),"Некорректная формула каталога");return terms.Zip(vector,(a,b)=>a*b).Sum();}
        var templates=entry.HasHoles?fasteners.AllTemplates():new List<FastenerCore.Template>();
        string Num(double v)=>v.ToString("R",CultureInfo.InvariantCulture);
        var parts=new List<CustomPart>();
        double hole=Get("HD")>0?Get("HD"):diameter+4;
        if(entry.HasHoles){double radius=Math.Max(sizes[0]/Math.Sqrt(3),washers?sizes[4]/2:diameter/2d);if(entry.Parts.Any(x=>x.Pattern=="anchor_plate"))radius=Math.Max(radius,Math.Max(35,diameter*1.5));NativeCore.Need(hole<(washers?sizes[4]:sizes[0]),"Отверстие не оставляет опорного контура под головкой, гайкой или шайбой");NativeCore.Need(hole>=diameter+1,"Диаметр отверстия должен быть больше диаметра стержня минимум на 1 мм");NativeCore.Need(Get("SU")/2>radius&&Get("SV")/2>radius&&(Get("W")-Get("SU"))/2>radius&&(Get("H")-Get("SV"))/2>radius,"Крепёж не помещается: увеличьте ширину/высоту или уменьшите диаметр");}
        foreach(var part in entry.Parts){var d=part.Dimensions.Select(Eval).ToArray();NativeCore.Need(d.Length==7&&part.Axis is >=0 and <=2,"Некорректная деталь каталога");string key="";var vals=new Dictionary<string,string>();if(part.Pattern=="plate"){key=FastenerCore.PlateKey;vals=FastenerCore.PlateValues(d[3],d[4],d[5],Get("SU"),Get("SV"),hole);}
            else if(part.Pattern=="bolt"){if(!includeFasteners)continue;key=FastenerCore.Files[3];vals=new(){{"Dimensions.Diameter","M"+diameter},{"Dimensions.Grip",Num(d[5])},{"Dimensions.Length",Num(Get("L")>0?Get("L"):Math.Ceiling((d[5]+2*wt+sizes[2]+diameter*.3)/5)*5)},{"Components.Head","True"},{"Components.HeadWasher",washers.ToString()},{"Components.NutWasher",washers.ToString()},{"Components.NutCount","1"}};}
            else if(part.Pattern.StartsWith("anchor",StringComparison.Ordinal)){if(!includeFasteners)continue;key=FastenerCore.Files[4];int nuts=part.Pattern=="anchor_double"?2:1;double proj=Get("P")>0?Get("P"):Math.Max(70,wt+nuts*sizes[2]+diameter*.3);double len=Get("L")>0?Get("L"):Math.Max(300,proj+d[5]+150);NativeCore.Need(len>proj+d[5],"Недостаточная длина стержня для прохода через плиту");double side=Math.Max(70,3*diameter);vals=new(){{"Dimensions.Diameter","M"+diameter},{"Dimensions.Length",Num(len)},{"Dimensions.Projection",Num(proj)},{"Components.Washer",washers.ToString()},{"Components.NutCount",nuts.ToString(CultureInfo.InvariantCulture)},{"Components.Plate",(part.Pattern=="anchor_plate").ToString()},{"Plate.Width",Num(side)},{"Plate.Depth",Num(side)},{"Plate.Thickness","10"}};}
            else NativeCore.Need(part.Pattern=="","Неизвестный компонент каталога");
            if(key!=""){var template=templates.Single(x=>x.Key==key);vals=FastenerCore.Normalize(template,vals);FastenerCore.Calculate(template,vals);}
            parts.Add(new(PartKinds[part.Kind],part.Name,d[0]+dx,d[1]+dy,d[2]+dz,part.Axis,d[3],d[4],d[5],d[6],Guid.Empty,key,vals));}
        var recipe=new CustomRecipe(entry.Display,anchor,parts,entry.AllowOverlap&&includeFasteners,true);ValidateCustom(recipe);
        var scene=CatalogScene(recipe); // detect all unintended collisions before the model is modified
        for(int i=0;i<parts.Count;i++)for(int j=0;j<i;j++)if(Overlap(scene[i].Bounds,scene[j].Bounds)){
            bool IsBore(CustomPart a,CustomPart b)=>a.Template==FastenerCore.PlateKey&&(b.Template==FastenerCore.Files[3]||b.Template==FastenerCore.Files[4]);
            NativeCore.Need(IsBore(parts[i],parts[j])||IsBore(parts[j],parts[i]),"В зоне «"+parts[i].Name+" / "+parts[j].Name+"» пересекаются габариты деталей. Измените размеры.");}
        return recipe;
    }
    internal List<SceneBox> CatalogScene(CustomRecipe recipe)
    {
        var list=new List<SceneBox>();var templates=recipe.Parts.Any(x=>x.Kind==PartKinds[5])?fasteners.AllTemplates():new List<FastenerCore.Template>();
        foreach(var part in recipe.Parts){var pos=new Point3D(){X=part.X,Y=part.Y,Z=part.Z};double w=part.Width,h=part.Height,lo=0,hi=part.Thickness;bool isFastener=false;if(part.Kind==PartKinds[5]){var template=templates.Single(x=>x.Key==part.Template);var vals=FastenerCore.Normalize(template,part.Values);var g=FastenerCore.Calculate(template,vals);w=h=Math.Max(g.X,g.Y);hi=g.Z;if(part.Template==FastenerCore.PlateKey){w=g.X;h=g.Y;}else{isFastener=true;double len=double.Parse(vals["Dimensions.Length"],CultureInfo.InvariantCulture);if(part.Template==FastenerCore.Files[4]){hi=double.Parse(vals["Dimensions.Projection"],CultureInfo.InvariantCulture);lo=hi-len;}else{hi=len;lo=len-g.Z;}}}list.Add(new(Around(pos,part.Axis,w,h,lo,hi),part.Name,false,isFastener));}return list;
    }
    private static void VerifyCatalogPlate(IProject p,int id,CustomPart part,ConnectionCore.Bounds? planned,CustomRecipe recipe)
    {
        var b=ConnectionCore.MeshBounds(p,id);NativeCore.Need(planned!=null&&b.Near(planned),"Габариты или размещение STDL-пластины не совпали с каталогом");
        double Value(string key)=>double.Parse(part.Values[key],CultureInfo.InvariantCulture);
        var (u,v)=UV(part.Axis);double su=Value("Dimensions.StepU"),sv=Value("Dimensions.StepV"),hole=Value("Dimensions.HoleDiameter");
        var diameters=recipe.Parts.Where(q=>q.Template==FastenerCore.Files[3]||q.Template==FastenerCore.Files[4]).Select(q=>int.Parse(q.Values["Dimensions.Diameter"][1..],CultureInfo.InvariantCulture)).ToList();double radius=diameters.Count>0?diameters.Max()/2d+.2:hole/2-0.8;
        var proof=new List<string>();bool clear=true;
        foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){double cu=Mid(b,u)+i*su/2,cv=Mid(b,v)+j*sv/2;var result=BoltPatternCore.BoreDiagnosticProjected(p,id,part.Axis,cu,cv,radius);bool ok=result.Clear;if(!ok&&diameters.Count==0&&!result.CentreHit){ok=BoltPatternCore.VerifyNominalBore(p,id,part.Axis,cu,cv,Lo(b,part.Axis),Hi(b,part.Axis),hole/2,out var rim);proof.Add(rim);}clear&=ok;proof.Add(FormattableString.Invariant($"U={cu:R}; V={cv:R}; Rmesh={result.Distance:R}; centreHit={result.CentreHit}; triangles={result.Triangles}; clear={ok}"));}
        NativeCore.Need(clear,FormattableString.Invariant($"Не подтверждён сквозной проход в пластине каталога: {part.Name}; axis={part.Axis}; hole={hole:R}; requiredRadius={radius:R}; StepU={su:R}; StepV={sv:R}\n")+string.Join("\n",proof));
        NativeCore.Need(BoltPatternCore.SurfacePoint(p,id,part.Axis,Mid(b,u),Mid(b,v),Hi(b,part.Axis)),"Не подтверждён металл в центре пластины каталога");
    }

}
