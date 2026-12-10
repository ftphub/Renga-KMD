using Renga;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RengaKMD.Lab;

// Conservative first-pass numbering of explicitly selected native root objects.
// Translation-invariant mesh comparison; no rotational/mirror equivalence or fabrication approval.
internal sealed class NumberingCore(IApplication app)
{
    private readonly NativeCore native=new(app);
    internal sealed record Row(int Id,Guid Guid,string Type,string Name,string OldMark,string NewMark,string Fingerprint,string Material,int Quantity);
    internal sealed record Plan(Guid ModelId,List<Row> Rows);
    private sealed record Candidate(int Id,Guid Guid,string Type,string Name,string OldMark,string Key,string Material);
    internal readonly record struct Pt(double X,double Y,double Z);
    internal sealed record Tri(Pt A,Pt B,Pt C,int GridType);
    private static string Mark(IModelObject o){var c=o.GetParameters();if(!c.Contains(Parameters.Mark))return "";var q=c.Get(Parameters.Mark);return q.HasValue?q.GetStringValue()??"":"";}
    private static string Prefix(Guid type)=>type==EntityTypes.Plate?"P":type==EntityTypes.Beam?"B":type==EntityTypes.Column?"C":"";
    private static string Hash(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    private static string Q(double x,double step)=>Math.Round(x/step,MidpointRounding.AwayFromZero).ToString("0",CultureInfo.InvariantCulture);
    internal static string MeshKey(List<Tri> ts){
        NativeCore.Need(ts.Count>0,"Нет экспортной сетки");
        var pts=ts.SelectMany(t=>new[]{t.A,t.B,t.C}).ToArray();
        NativeCore.Need(pts.All(t=>double.IsFinite(t.X)&&double.IsFinite(t.Y)&&double.IsFinite(t.Z)),"Некорректная геометрия");
        double x=pts.Min(t=>t.X),y=pts.Min(t=>t.Y),z=pts.Min(t=>t.Z);
        string K(Pt a)=>Q(a.X-x,0.01)+","+Q(a.Y-y,0.01)+","+Q(a.Z-z,0.01);
        // Sort vertices within each triangle and all triangles. Retain faces and grid type.
        var keys=ts.Select(t=>t.GridType.ToString(CultureInfo.InvariantCulture)+":"+string.Join(";",new[]{K(t.A),K(t.B),K(t.C)}.OrderBy(k=>k,StringComparer.Ordinal))).OrderBy(k=>k,StringComparer.Ordinal);
        return Hash(string.Join("\n",keys));
    }
    internal static Dictionary<int,List<Tri>> Meshes(IProject p,HashSet<int> wanted){
        var result=wanted.ToDictionary(x=>x,x=>new List<Tri>());var c=p.DataExporter.GetObjects3D();
        for(int i=0;i<c.Count;i++){var o=c.Get(i);if(!result.TryGetValue(o.ModelObjectId,out var list))continue;
            for(int j=0;j<o.MeshCount;j++){var mesh=o.GetMesh(j);for(int k=0;k<mesh.GridCount;k++){var g=mesh.GetGrid(k);
                NativeCore.Need(g.VertexCount<=500000&&g.TriangleCount<=500000-list.Count,"Слишком большая сетка для предварительной маркировки");
                var v=new Pt[g.VertexCount];for(int n=0;n<v.Length;n++){var a=g.GetVertex(n);v[n]=new(a.X,a.Y,a.Z);}
                for(int n=0;n<g.TriangleCount;n++){var t=g.GetTriangle(n);list.Add(new(v[checked((int)t.V0)],v[checked((int)t.V1)],v[checked((int)t.V2)],g.GridType));}
            }}
        }return result;
    }
    private static Candidate Read(IProject p,IModelObject o,List<Tri> mesh){
        var type=Prefix(o.ObjectType);NativeCore.Need(type.Length>0,"Выберите только штатные пластины, балки или колонны модели здания");
        var pc=o.GetParameters();var mark=NativeCore.Get(pc,Parameters.Mark);NativeCore.Need(!mark.IsReadOnly,"Марка только для чтения: "+o.Name);
        if(pc.Contains(Parameters.Pinned)){var pinned=pc.Get(Parameters.Pinned);NativeCore.Need(!pinned.HasValue||!pinned.GetBoolValue(),"Закреплённый объект: "+o.Name);}
        var styleId=NativeCore.Get(pc,type=="P"?Parameters.PlateStyleId:type=="B"?Parameters.BeamStyleId:Parameters.ColumnStyleId).GetIntValue();
        var styles=type=="P"?p.PlateStyles:type=="B"?p.BeamStyles:p.ColumnStyles;
        NativeCore.Need(styleId>0&&styles.Contains(styleId),"Назначьте явный стиль: "+o.Name);
        var style=styles.GetById(styleId);int mid=NativeCore.Get(pc,Parameters.MaterialId).GetIntValue();
        NativeCore.Need(mid>0&&p.Materials.Contains(mid),"Назначьте материал: "+o.Name);var mat=p.Materials.GetById(mid);
        double volume=NativeCore.Volume(o);NativeCore.Need(double.IsFinite(volume)&&volume>0,"Нет объёма: "+o.Name);
        var q=o.GetQuantities();NativeCore.Need(q.Contains(Quantities.NetMass)&&q.Get(Quantities.NetMass).HasValue(),"Нет массы: "+o.Name);
        double mass=q.Get(Quantities.NetMass).AsMass(MassUnit.MassUnit_Kilograms);NativeCore.Need(double.IsFinite(mass)&&mass>0,"Нет положительной массы: "+o.Name);
        // Include explicit plate thickness; exact shared style and material entities; geometry and mass checks.
        string thickness=type=="P"?Q(NativeCore.Get(pc,Parameters.PlateThickness).GetDoubleValue(),0.001):"";
        string key=Hash(string.Join("|",type,style.UniqueId.ToString(),mat.UniqueId.ToString(),thickness,Q(volume,1e-12),Q(mass,1e-6),MeshKey(mesh)));
        return new(o.Id,o.UniqueId,type,o.Name,Mark(o),key,mat.Name);
    }
    private static HashSet<string> Marks(IProject p,HashSet<int> excludeRoot){
        var marks=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Scan(IModel model,bool root){var objects=model.GetObjects();foreach(int id in objects.GetIds()){if(root&&excludeRoot.Contains(id))continue;var o=objects.GetById(id);if(o==null)continue;string s=Mark(o);if(!string.IsNullOrWhiteSpace(s))marks.Add(s);}}
        Scan(p.Model,true);foreach(int id in p.Assemblies.GetIds()){var model=p.Assemblies.GetById(id) as IModel??throw new InvalidOperationException("Не удалось прочитать марки определения сборки ID="+id);Scan(model,false);}return marks;
    }
    private static bool Generated(string mark,string type)=>mark.StartsWith("KMD-"+type+"-",StringComparison.Ordinal)&&int.TryParse(mark[(5+type.Length)..],NumberStyles.None,CultureInfo.InvariantCulture,out int n)&&n>0;
    internal Plan PreviewSelected(){var p=native.Project();var ids=((int[])app.Selection.GetSelectedObjects()).Distinct().OrderBy(x=>x).ToArray();NativeCore.Need(ids.Length>0&&ids.Length<=500,"Выберите от 1 до 500 штатных деталей в модели здания");
        var wanted=ids.ToHashSet();var objs=p.Model.GetObjects();foreach(int id in ids){var o=objs.GetById(id);NativeCore.Need(o!=null&&Prefix(o.ObjectType).Length>0,"Выберите только пластины, балки и колонны; сборки и STEP пока исключены");}
        var meshes=Meshes(p,wanted);var candidates=ids.Select(id=>Read(p,objs.GetById(id)??throw new InvalidOperationException("Объект не найден: "+id),meshes[id])).ToArray();
        var external=Marks(p,wanted);var reserved=new HashSet<string>(external,StringComparer.OrdinalIgnoreCase);foreach(var c in candidates)if(!string.IsNullOrWhiteSpace(c.OldMark))reserved.Add(c.OldMark);
        var rows=new List<Row>();var seq=new Dictionary<string,int>();
        foreach(var group in candidates.GroupBy(c=>c.Key).OrderBy(g=>g.First().Type,StringComparer.Ordinal).ThenBy(g=>g.Min(x=>x.Id))){var list=group.ToArray();var first=list[0];var common=first.OldMark;string mark;
            if(Generated(common,first.Type)&&list.All(x=>x.OldMark==common)&&!external.Contains(common)&&!candidates.Any(x=>x.Key!=first.Key&&string.Equals(x.OldMark,common,StringComparison.OrdinalIgnoreCase)))mark=common;
            else{int n=seq.GetValueOrDefault(first.Type);do{n++;mark="KMD-"+first.Type+"-"+n.ToString("D3",CultureInfo.InvariantCulture);}while(reserved.Contains(mark));seq[first.Type]=n;reserved.Add(mark);}
            foreach(var x in list)rows.Add(new(x.Id,x.Guid,x.Type,x.Name,x.OldMark,mark,x.Key,x.Material,list.Length));
        }return new(p.Model.Id,rows.OrderBy(r=>r.Id).ToList());
    }
    internal string Apply(Plan preview){var p=native.Project();var current=PreviewSelected();NativeCore.Need(preview.ModelId==current.ModelId&&preview.Rows.SequenceEqual(current.Rows),"Выделение, марки или геометрия изменились. Сформируйте предпросмотр заново.");
        var changes=current.Rows.Where(r=>r.OldMark!=r.NewMark).ToArray();if(changes.Length==0)return "Марки уже актуальны; изменений нет.";
        NativeCore.Tx(p,()=>{foreach(var r in changes){var o=p.Model.GetObjects().GetById(r.Id);NativeCore.Need(o!=null&&o.UniqueId==r.Guid&&Mark(o)==r.OldMark,"Деталь изменилась: "+r.Id);NativeCore.S(o!.GetParameters(),Parameters.Mark,r.NewMark);}},p.Model);
        foreach(var r in changes){var o=p.Model.GetObjects().GetById(r.Id);NativeCore.Need(o!=null&&o.UniqueId==r.Guid&&Mark(o)==r.NewMark,"Марка не подтверждена после Apply; проверьте проект, при необходимости отмените операцию Ctrl+Z.");}
        return $"Изменено марок: {changes.Length}; групп: {current.Rows.Select(r=>r.NewMark).Distinct().Count()}. Только выделенные детали. Отмена одной операцией Renga.";
    }
}
