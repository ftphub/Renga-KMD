using Renga;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RengaKMD.Lab;

// The extended library is intentionally separate from the seven legacy KMD templates.
internal sealed class StdlLibraryCore(IApplication app, string folder)
{
    private readonly NativeCore native = new(app);
    private readonly FastenerCore fasteners = new(app,folder);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly JsonSerializerOptions Json = new(){WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    internal static readonly string[] Groups = ["Все элементы","Болты, гайки и шайбы","Анкеры и закладные","Пластины, профили и гибы","Сварные швы","Шарниры и специальные детали"];
    internal sealed record Entry(int Number,string Category,FastenerCore.Template Template,string RstHash){public override string ToString()=> $"{Number:000} · {Template.Name}";}
    internal sealed record Case(Entry Entry,string Scenario,Dictionary<string,string> Values,bool Keep,bool Negative=false);
    internal sealed record Row(int Number,string Name,string Scenario,string Status,string Parameters,int? Id,Guid? Guid,int? StyleId,double X,double Y,double Z,double? DX,double? DY,double? DZ,double? NetVolumeM3,long Milliseconds,string Detail);
    internal static string Group(int n)=>n switch{
        >=33 and <=52 or 1 or 2 or 3 or 4 or 16 or 24=>Groups[1],
        >=53 and <=63 or 5 or 13 or 26 or 27 or 28=>Groups[2],
        >=64 and <=83 or 8 or 9 or 10 or 11 or 12 or 14 or 19 or 25 or 32=>Groups[3],
        >=84 and <=94 or 6 or 29 or 30 or 31=>Groups[4],
        _=>Groups[5]};
    internal List<Entry> Catalog(){
        string dir=Path.Combine(folder,"STDL_Library");
        var list=new List<Entry>();
        foreach(var path in Directory.GetFiles(dir,"*.rst")){
            string stem=Path.GetFileNameWithoutExtension(path);int number=int.Parse(stem.Split('_')[0],Inv);
            // Verify the RST and extracted schema/Lua have not diverged before using its parameters.
            using(var archive=ZipFile.OpenRead(path)){
                foreach(var pair in new[]{("parameters.json",".json"),("main.lua",".lua")}){
                    using var source=archive.GetEntry(pair.Item1)?.Open()??throw new InvalidDataException(stem+": отсутствует "+pair.Item1);
                    using var ms=new MemoryStream();source.CopyTo(ms);
                    NativeCore.Need(ms.ToArray().SequenceEqual(File.ReadAllBytes(Path.ChangeExtension(path,pair.Item2))),stem+": исходник не совпадает с RST");
                }
            }
            var t=FastenerCore.Load(path,"LIB_"+stem);
            _=FastenerCore.Normalize(t,FastenerCore.Defaults(t));FastenerCore.CheckEnumSchema(t);
            list.Add(new(number,Group(number),t,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))));
        }
        NativeCore.Need(list.Select(e=>e.Number).OrderBy(i=>i).SequenceEqual(Enumerable.Range(1,105).Where(i=>i!=7)),"Ожидается 104 шаблона (01–105 без 07)");
        return list.OrderBy(e=>e.Number).ToList();
    }
    internal static List<Case> Cases(IEnumerable<Entry> items,bool bounds,bool exhaustive=false){
        var cases=new List<Case>();
        foreach(var e in items){
            var t=e.Template;var defaults=FastenerCore.Defaults(t);cases.Add(new(e,"DEFAULT",defaults,true));
            if(!bounds)continue;
            var fields=t.Fields.Where(f=>f.Type is "Length" or "Real" or "Integer" or "UserEnum" or "Boolean").ToList();
            if(!exhaustive)fields=fields.Take(1).ToList();
            foreach(var f in fields){
                var candidates=new List<(string Name,string Value)>();
                if(f.Type=="Boolean")candidates.Add(("TOGGLE",(!bool.Parse(f.Default)).ToString()));
                else if(f.Type=="UserEnum"){
                    if(f.Options.Length>0){candidates.Add(("MIN",f.Options.First()));candidates.Add(("MAX",f.Options.Last()));}
                }else{
                    if(f.Min.HasValue)candidates.Add(("MIN",f.Min.Value.ToString("R",Inv)));
                    if(f.Max.HasValue)candidates.Add(("MAX",f.Max.Value.ToString("R",Inv)));
                }
                var seen=new HashSet<string>{f.Default};
                foreach(var c in candidates)if(seen.Add(c.Value)){var values=new Dictionary<string,string>(defaults){[f.Key]=c.Value};cases.Add(new(e,c.Name+":"+f.Key,values,false));}
            }
            // One explicit invalid input must be rejected by schema validation without creating anything.
            var negative=t.Fields.FirstOrDefault(f=>f.Min.HasValue||f.Type=="UserEnum"||f.Type=="Boolean");
            if(negative!=null){var values=new Dictionary<string,string>(defaults){[negative.Key]=negative.Min.HasValue?(negative.Min.Value-1).ToString("R",Inv):"__INVALID_KMD__"};cases.Add(new(e,"NEGATIVE:"+negative.Key,values,false,true));}
        }
        return cases;
    }
    internal static List<Case> EnumCases(IEnumerable<Entry> items){
        var cases=new List<Case>();
        foreach(var e in items){var defaults=FastenerCore.Defaults(e.Template);cases.Add(new(e,"DEFAULT",defaults,true));
            foreach(var f in e.Template.Fields.Where(f=>f.Type=="UserEnum")){
                foreach(var key in f.Options.Where(k=>k!=f.Default))cases.Add(new(e,"ENUM:"+f.Key+"="+key,new Dictionary<string,string>(defaults){[f.Key]=key},false));
                cases.Add(new(e,"NEGATIVE_ENUM:"+f.Key,new Dictionary<string,string>(defaults){[f.Key]="__INVALID_KMD__"},false,true));
            }
        }
        return cases;
    }
    internal FastenerCore.Made Create(Entry entry,IReadOnlyDictionary<string,string> input,Placement3D pos)=>fasteners.Create(entry.Template,input,pos);
    internal string ExportAudit(string directory){
        var p=native.Project();var objects=p.Model.GetObjects();var expected=new List<(Guid Guid,string Style,int StyleId)>();
        foreach(int id in objects.GetIds()){
            var o=objects.GetById(id);if(o.ObjectType==EntityTypes.Level)continue;
            NativeCore.Need(o.ObjectType==EntityTypes.Equipment,"IFC-проверка разрешена только в тестовой модели STDL. Для смешанной модели используйте IFC4: экспорт всей модели.");
            int sid=NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue();var style=p.EquipmentStyles.GetById(sid);
            NativeCore.Need(style!=null&&style.Name.StartsWith("KMD-RST-LIB_",StringComparison.Ordinal),"В модели есть объекты вне расширенной библиотеки. Используйте IFC4: экспорт всей модели.");
            expected.Add((o.UniqueId,style!.Name,sid));
        }
        NativeCore.Need(expected.Count>0,"Сначала создайте экземпляры библиотеки");Directory.CreateDirectory(directory);
        string path=Path.Combine(directory,"stdl-test.ifc");var before=NativeCore.Snapshot(p.Model);
        string mapping=Path.Combine(directory,"stdl-proxy-mapping.json");
        fasteners.WriteLibraryProxyMapping(p,Path.Combine(folder,"IFCMap","export_type.json"),mapping,expected.Select(e=>e.StyleId));
        var settings=app.CreateIfcExportSettings();settings.Version=IfcVersion.IfcVersion_4;settings.TypeMappingFilePath=mapping;
        settings.ParameterMappingFilePath=Path.Combine(folder,"IFCMap","export_attr_qto_pset.json");settings.LayerMappingFilePath=Path.Combine(folder,"IFCMap","export_layer.json");
        int rc=p.ExportToIfc2(path,false,settings);NativeCore.Need(rc==0&&File.Exists(path)&&new FileInfo(path).Length>0,"Ошибка экспорта IFC: "+rc);
        var after=NativeCore.Snapshot(p.Model);NativeCore.Need(before.Count==after.Count&&before.All(k=>after.TryGetValue(k.Key,out var t)&&t==k.Value),"Состав модели изменился при экспорте");
        var index=FastenerCore.IndexIfc(path);var lines=new List<string>{"Renga_GUID;IFC_GlobalId;Style;Expected_class;Actual_class;Status"};int fail=0;
        foreach(var e in expected){string key=IfcPlateBores.GlobalId(e.Guid);var kinds=index.GetValueOrDefault(key)??new List<string>();string status=kinds.Count==0?"MISSING":kinds.Count>1?"DUPLICATE":kinds[0]=="IFCBUILDINGELEMENTPROXY"?"FOUND":"WRONG_CLASS";if(status!="FOUND")fail++;lines.Add(string.Join(";",e.Guid.ToString(),key,Q(e.Style),"IFCBUILDINGELEMENTPROXY",Q(string.Join("|",kinds)),status));}
        File.WriteAllLines(Path.Combine(directory,"ifc-audit.csv"),lines,new UTF8Encoding(true));string summary=$"IFC4, временный mapping IFCBUILDINGELEMENTPROXY: FOUND={expected.Count-fail}; FAIL={fail}. Проверены GlobalId и класс proxy; окончательная классификация и геометрия не подтверждены.";
        File.WriteAllText(Path.Combine(directory,"summary.txt"),summary);string zip=directory+".zip";ZipFile.CreateFromDirectory(directory,zip,CompressionLevel.Optimal,false);return summary+"\nОтчёт: "+zip;
    }
    private static string Q(string? s)=>"\""+(s??"").Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";
    private static string N(double? n)=>n?.ToString("R",Inv)??"";
    internal string Run(List<Case> cases,Placement3D origin,string directory,Action<int,int>? progress=null,bool suiteZone=false,bool makeZip=true){
        NativeCore.Need(cases.Count>0,"Выберите хотя бы один шаблон");
        var p=native.Project();var model=p.Model;var baseline=NativeCore.Snapshot(model);
        NativeCore.Need(suiteZone||baseline.Values.All(t=>t==EntityTypes.Level),"Автотест разрешён только в пустом локальном проекте (кроме уровней). Создайте новый проект.");
        int level=native.Level(p);var rows=new List<Row>();var retained=new Dictionary<Guid,Guid>(baseline);bool fatal=false;
        Directory.CreateDirectory(directory);string log=Path.Combine(directory,"trace.log");
        File.WriteAllText(Path.Combine(directory,"run-info.txt"),$"Renga KMD 1.5.0 PRE-RELEASE\n{app.ProductName} {app.VersionS}\n{DateTime.Now:O}\nCases: {cases.Count}\nDefault grid spacing 5000 mm; variations removed after check.\nPASS_MESH = actual parameters + non-empty volumetric mesh, not geometric equivalence or normative compliance.\nBOUNDARY_FAIL may be a legitimate constraint rejection; must be reviewed.\nNo model file included.\n");
        File.WriteAllText(Path.Combine(directory,"catalog.json"),JsonSerializer.Serialize(cases.Select(c=>c.Entry).DistinctBy(e=>e.Number).Select(e=>new{e.Number,e.Category,e.Template.Name,e.Template.Key,e.RstHash,Fields=e.Template.Fields.Select(f=>new{f.Key,f.Label,f.Type,f.Default,f.Min,f.Max,f.Options,f.OptionLabels})}),Json));
        File.WriteAllText(Path.Combine(directory,"plan.json"),JsonSerializer.Serialize(cases.Select(c=>new{c.Entry.Number,c.Scenario,c.Values,c.Keep,c.Negative}),Json));
        using(var csv=new StreamWriter(Path.Combine(directory,"results.csv"),false,new UTF8Encoding(true)))
        using(var journal=new StreamWriter(Path.Combine(directory,"results.jsonl"),false,new UTF8Encoding(false))){
            csv.WriteLine("Number;Name;Scenario;Status;Parameters;Id;GUID;StyleId;X;Y;Z;DX_mm;DY_mm;DZ_mm;NetVolume_m3;Milliseconds;Detail");csv.Flush();
            for(int i=0;i<cases.Count;i++){
                var c=cases[i];var e=c.Entry;int cell=e.Number-1;
                // All default specimens have stable cells by their original file number.
                double x=origin.Origin.X+(cell%10)*5000,y=origin.Origin.Y+(cell/10)*5000,z=origin.Origin.Z;
                if(!c.Keep){x=origin.Origin.X-5000;y=origin.Origin.Y-5000;}
                var watch=Stopwatch.StartNew();FastenerCore.Made? made=null;ConnectionCore.Bounds? mesh=null;double? volume=null;string detail="",status="NOT_RUN";
                fasteners.Trace.Clear();
                if(!fatal){
                    File.AppendAllText(log,$"START {i+1}/{cases.Count} {e.Number} {c.Scenario} {DateTime.Now:O}\n");
                    progress?.Invoke(i+1,cases.Count);
                    try{
                        var before=NativeCore.Snapshot(model);NativeCore.Need(before.Count==retained.Count&&retained.All(k=>before.TryGetValue(k.Key,out var t)&&t==k.Value),"Состав тестовой модели неожиданно изменён");
                        if(c.Negative){bool rejected=false;try{_=FastenerCore.Normalize(e.Template,c.Values);}catch(InvalidOperationException ex){rejected=true;detail=ex.Message;}NativeCore.Need(rejected,"Недопустимый параметр принят");status="PASS_REJECT";}
                        else if(FastenerCore.BlockedLocalizedEnum(e.Template,c.Values) is string blocked){status="BLOCKED_ENUM";detail=blocked+"; API создания не вызван.";}
                        else if(StdlConstraints.Check(e.Template,FastenerCore.Normalize(e.Template,c.Values)) is string invalid){NativeCore.Need(!c.Keep,"Неверные стандартные параметры: "+invalid);status="BLOCKED_CONSTRAINT";detail=invalid+"; API создания не вызван.";}
                        else{
                            made=fasteners.Create(e.Template,c.Values,NativeCore.At(x,y,z),level);
                            mesh=ConnectionCore.MeshBounds(p,made.Id);var obj=model.GetObjects().GetById(made.Id);var qs=obj.GetQuantities();if(qs.Contains(Quantities.NetVolume)&&qs.Get(Quantities.NetVolume).HasValue())volume=NativeCore.Volume(obj);
                            detail=made.Detail;status="PASS_MESH";
                            if(c.Keep){retained.Add(made.Guid,EntityTypes.Equipment);if(mesh.X>5000||mesh.Y>5000)detail+="\nWARNING: exceeds grid spacing";}
                        }
                    }catch(Exception ex){status=c.Keep||c.Negative?"FAIL":"BOUNDARY_FAIL";detail=ex.ToString();if(ex is NativeCore.RollbackFailure)fatal=true;}
                    finally{
                        if(made!=null&&(!c.Keep||status!="PASS_MESH")){
                            try{FastenerCore.Cleanup(p,[(made.Id,made.Guid)]);retained.Remove(made.Guid);}catch(Exception ex){fatal=true;status="FATAL";detail+="\nCleanup: "+ex;}
                        }
                        try{var after=NativeCore.Snapshot(model);if(after.Count!=retained.Count||!retained.All(k=>after.TryGetValue(k.Key,out var t)&&t==k.Value)){fatal=true;status="FATAL";detail+="\nНеожиданное изменение GUID/типов объектов. Не сохраняйте проект.";}}catch(Exception ex){fatal=true;status="FATAL";detail+="\nSnapshot: "+ex;}
                    }
                }else detail="Остановлено после критической ошибки";
                watch.Stop();var row=new Row(e.Number,e.Template.Name,c.Scenario,status,JsonSerializer.Serialize(c.Values),made?.Id,made?.Guid,made?.StyleId,x,y,z,mesh?.X,mesh?.Y,mesh?.Z,volume,watch.ElapsedMilliseconds,detail);rows.Add(row);
                csv.WriteLine(string.Join(";",e.Number.ToString(Inv),Q(row.Name),Q(row.Scenario),row.Status,Q(row.Parameters),row.Id?.ToString(Inv)??"",row.Guid?.ToString()??"",row.StyleId?.ToString(Inv)??"",N(x),N(y),N(z),N(row.DX),N(row.DY),N(row.DZ),N(volume),row.Milliseconds.ToString(Inv),Q(detail)));csv.Flush();
                journal.WriteLine(JsonSerializer.Serialize(row));journal.Flush();File.AppendAllLines(log,new[]{"=== "+e.Number+" "+c.Scenario+" "+status+" ==="}.Concat(fasteners.Trace));
            }
        }
        string summary=string.Join("\n",rows.GroupBy(r=>r.Status).OrderBy(g=>g.Key).Select(g=>g.Key+": "+g.Count()))+"\nВсего: "+rows.Count+"; оставлено экземпляров: "+(retained.Count-baseline.Count)+"\n"+(fatal?"КРИТИЧЕСКАЯ ОШИБКА. Не сохраняйте тестовый проект.\n":"")+"PASS_MESH не означает соответствие форме, ГОСТ или отсутствие коллизий.\n";
        File.WriteAllText(Path.Combine(directory,"summary.txt"),summary);File.WriteAllText(Path.Combine(directory,"results.json"),JsonSerializer.Serialize(rows,Json));
        if(fatal)throw new NativeCore.RollbackFailure("STDL: критическая ошибка, дальнейшие тесты запрещены",new InvalidOperationException(summary));
        if(!makeZip)return summary;
        string zip=directory+".zip";ZipFile.CreateFromDirectory(directory,zip,CompressionLevel.Optimal,false);
        return summary+"Отчёт: "+zip;
    }
}
