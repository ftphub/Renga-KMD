using Renga;
using System.IO;
using System.IO.Compression;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace RengaKMD.Lab;

// Only the six supplied templates are trusted by the KMD-specific counting rules.
// Styles are copied/created, never modify a user's existing style or category.
internal sealed class FastenerCore(IApplication app,string folder)
{
    private readonly NativeCore native=new(app);
    internal static readonly string[] Files=["01_HexNut","02_HexBolt","03_PlainWasher","04_BoltAssembly","05_Anchor","06_FilletWeld"];
    internal sealed record Field(string Key,string Label,string Type,string Default,double? Min,double? Max,string[] Options){internal string[] OptionLabels {get;init;}=Options;}
    internal sealed record Template(string Key,string Name,string Path,string Hash,List<Field> Fields){public override string ToString()=>Name;}
    internal sealed record Piece(string Kind,string Size,int Count,double? Length);
    internal sealed record Geometry(double X,double Y,double Z,double VolumeMm3,List<Piece> Pieces);
    internal sealed record Made(int Id,Guid Guid,int StyleId,string Template,string Detail);
    internal sealed record Stock(string Kind,string Size,double? Length,int Quantity);
    private readonly Dictionary<(Guid,string),Guid> categoryCache=new();
    private readonly Dictionary<(Guid,string),(Guid Style,Guid Category)> styleCache=new();
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private static readonly Dictionary<int,double[]> Sizes=new(){[8]=[13,5.3,6.8,8.4,16,1.6],[10]=[16,6.4,8.4,10.5,20,2],[12]=[18,7.5,10.8,13,24,2.5],[14]=[21,8.8,12.8,15,28,2.5],[16]=[24,10,14.8,17,30,3],[20]=[30,12.5,18,21,37,3],[24]=[36,15,21.5,25,44,4],[30]=[46,18.7,25.6,31,56,4],[36]=[55,22.5,31,37,66,5]};
    internal static double[] SizeData(int d)=>Sizes[d];
    internal List<Template> Templates()=>Files.Select(k=>Load(Path.Combine(folder,"Fasteners",k+".rst"),k)).ToList();
    internal const string PlateKey="07_PerforatedPlate";
    internal Template PlateTemplate()=>Load(Path.Combine(folder,"Fasteners",PlateKey+".rst"),PlateKey);
    internal List<Template> AllTemplates(){var list=Templates();if(File.Exists(Path.Combine(folder,"Fasteners",PlateKey+".rst")))list.Add(PlateTemplate());return list;}
    internal static Dictionary<string,string> PlateValues(double w,double h,double thickness,double su,double sv,double hole)=>new(){{"Dimensions.Width",w.ToString("R",Inv)},{"Dimensions.Depth",h.ToString("R",Inv)},{"Dimensions.Thickness",thickness.ToString("R",Inv)},{"Dimensions.StepU",su.ToString("R",Inv)},{"Dimensions.StepV",sv.ToString("R",Inv)},{"Dimensions.HoleDiameter",hole.ToString("R",Inv)}};
    internal static Template Load(string path,string key){
        NativeCore.Need(File.Exists(path),"Нет шаблона "+path);var schema=Path.ChangeExtension(path,".json");var lua=Path.ChangeExtension(path,".lua");NativeCore.Need(File.Exists(schema)&&File.Exists(lua),"Нет исходников шаблона "+key);
        using var doc=JsonDocument.Parse(File.ReadAllText(schema));var root=doc.RootElement;var fields=new List<Field>();
        foreach(var group in root.GetProperty("styleParameters").EnumerateArray())foreach(var par in group.GetProperty("params").EnumerateArray()){
            string type=par.GetProperty("type").GetString()!;if(type=="Id")continue;string full=group.GetProperty("name").GetString()+"."+par.GetProperty("name").GetString();
            NativeCore.Need(type is "Length" or "Real" or "String" or "Integer" or "Boolean" or "UserEnum","Неподдерживаемый тип "+type);
            string def=par.GetProperty("default").ToString();string[] options=type=="UserEnum"?par.GetProperty("items").EnumerateArray().Select(i=>i.GetProperty("key").GetString()!).ToArray():[];
            fields.Add(new(full,par.GetProperty("text").GetString()!,type,def,par.TryGetProperty("min",out var mn)?mn.GetDouble():null,par.TryGetProperty("max",out var mx)?mx.GetDouble():null,options){OptionLabels=type=="UserEnum"?par.GetProperty("items").EnumerateArray().Select(i=>i.GetProperty("text").GetString()!).ToArray():[]});
        }
        return new(key,root.GetProperty("metadata").GetProperty("defaultName").GetString()!,path,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(schema).Concat(File.ReadAllBytes(lua)).ToArray())),fields);
    }
    internal static Dictionary<string,string> Defaults(Template t)=>t.Fields.ToDictionary(f=>f.Key,f=>f.Default);
    private static double Num(string s){NativeCore.Need(double.TryParse(s.Replace(',','.'),NumberStyles.Float,Inv,out var d)&&double.IsFinite(d),"Некорректное число: "+s);return d;}
    internal static Dictionary<string,string> Normalize(Template t,IReadOnlyDictionary<string,string> input){var vals=Defaults(t);foreach(var kv in input){NativeCore.Need(vals.ContainsKey(kv.Key),"Неизвестный параметр "+kv.Key);vals[kv.Key]=kv.Value;}foreach(var f in t.Fields){var s=vals[f.Key];if(f.Type=="Boolean"){NativeCore.Need(bool.TryParse(s,out var b),"Булево значение "+f.Label);vals[f.Key]=b.ToString();}else if(f.Type=="UserEnum"){NativeCore.Need(f.Options.Contains(s),"Недопустимый типоразмер "+s);}else if(f.Type=="String"){NativeCore.Need(s.Length<=65536,"Слишком длинный текст: "+f.Label);}else{var d=Num(s);NativeCore.Need((f.Min==null||d>=f.Min)&&(f.Max==null||d<=f.Max)&&(f.Type!="Integer"||d==Math.Truncate(d)),"Вне диапазона: "+f.Label);vals[f.Key]=d.ToString("R",Inv);}}return vals;}
    internal static Geometry Calculate(Template t,IReadOnlyDictionary<string,string> input){var v=Normalize(t,input);double N(string k)=>Num(v[k]);bool B(string k)=>bool.Parse(v[k]);var pieces=new List<Piece>();
        if(t.Key==PlateKey){double w=N("Dimensions.Width"),h=N("Dimensions.Depth"),th=N("Dimensions.Thickness"),su=N("Dimensions.StepU"),sv=N("Dimensions.StepV"),holeDia=N("Dimensions.HoleDiameter");NativeCore.Need(w>su+holeDia&&h>sv+holeDia&&su>holeDia&&sv>holeDia&&th>0,"Отверстия пересекаются или выходят за край пластины");return new(w,h,th,(w*h-Math.PI*holeDia*holeDia)*th,[]);}
        if(t.Key==Files[5]){double leg=N("Dimensions.Leg"),len=N("Dimensions.Length");return new(leg,leg,len,leg*leg*len/2,[new("Шов (условный)","k="+leg.ToString(Inv),1,len)]);}
        var size=v["Dimensions.Diameter"];int d=int.Parse(size[1..],Inv);var a=Sizes[d];double s=a[0],k=a[1],m=a[2],wi=a[3],wo=a[4],wt=a[5],hex=s*s*Math.Sqrt(3)/2,outer=2*s/Math.Sqrt(3),shaft=Math.PI*d*d/4,nut=(hex-shaft)*m,washer=Math.PI*(wo*wo-wi*wi)*wt/4;
        if(t.Key==Files[0])return new(outer,s,m,nut,[new("Гайка",size,1,null)]);
        if(t.Key==Files[2])return new(wo,wo,wt,washer,[new("Шайба",size,1,null)]);
        double l=N("Dimensions.Length");if(t.Key==Files[1])return new(outer,s,l+k,shaft*l+hex*k,[new("Болт",size,1,l)]);
        if(t.Key==Files[3]){double g=N("Dimensions.Grip");int n=(int)N("Components.NutCount");bool h=B("Components.Head");int w=(B("Components.HeadWasher")?1:0)+(B("Components.NutWasher")?1:0);NativeCore.Need(g+w*wt+n*m<=l+1e-8,"Недостаточная длина стержня для пакета, шайб и гаек");pieces.Add(new(h?"Болт":"Шпилька",size,1,l));if(n>0)pieces.Add(new("Гайка",size,n,null));if(w>0)pieces.Add(new("Шайба",size,w,null));return new(Math.Max(h||n>0?outer:d,w>0?wo:d),Math.Max(h||n>0?s:d,w>0?wo:d),l+(h?k:0),shaft*l+(h?hex*k:0)+n*nut+w*washer,pieces);}
        NativeCore.Need(t.Key==Files[4],"Неизвестный шаблон");double projection=N("Dimensions.Projection");int nc=(int)N("Components.NutCount");bool wash=B("Components.Washer"),plate=B("Components.Plate");NativeCore.Need(projection<l&&nc*m+(wash?wt:0)<=projection+1e-8,"Недопустимый выступ анкера");double x=Math.Max(nc>0?outer:d,wash?wo:d),y=Math.Max(nc>0?s:d,wash?wo:d),vol=shaft*l+nc*nut+(wash?washer:0);pieces.Add(new("Анкер прямой (условный)",size,1,l));if(nc>0)pieces.Add(new("Гайка",size,nc,null));if(wash)pieces.Add(new("Шайба",size,1,null));if(plate){double w=N("Plate.Width"),dep=N("Plate.Depth"),th=N("Plate.Thickness");NativeCore.Need(Math.Min(w,dep)>wi&&th<=l-projection,"Недопустимая анкерная пластина");x=Math.Max(x,w);y=Math.Max(y,dep);vol+=(w*dep-Math.PI*wi*wi/4)*th;pieces.Add(new("Анкерная пластина (условная)",FormattableString.Invariant($"{w}×{dep}×{th}"),1,null));}return new(x,y,l,vol,pieces);
    }
    private static IParameter Find(IParameterContainer c,string name){var ids=c.GetIds();var matches=new List<IParameter>();for(int i=0;i<ids.Count;i++){var q=c.Get(ids.Get(i));if(string.Equals(q.Definition.Name,name,StringComparison.OrdinalIgnoreCase))matches.Add(q);}NativeCore.Need(matches.Count==1,"STDL-параметр не найден или неоднозначен: "+name+"; доступно: "+DescribeParameters(c));return matches[0];}
    private static string Raw(IParameter q){try{return !q.HasValue?"<empty>":q.ValueType switch{ParameterValueType.ParameterValueType_Double=>q.GetDoubleValue().ToString("R",Inv),ParameterValueType.ParameterValueType_Int=>q.GetIntValue().ToString(Inv),ParameterValueType.ParameterValueType_Bool=>q.GetBoolValue().ToString(),ParameterValueType.ParameterValueType_String=>q.GetStringValue()??"",_=>"?"};}catch(Exception ex){return "ERROR:"+ex.Message;}}
    private static string DescribeParameters(IParameterContainer c){var rows=new List<string>();var ids=c.GetIds();for(int i=0;i<ids.Count;i++){var q=c.Get(ids.Get(i));rows.Add(q.Definition.Name+" ["+q.IdS+"] "+q.ValueType+"="+Raw(q)+(q.IsReadOnly?" RO":" RW"));}return string.Join("; ",rows);}
    internal List<string> Trace {get;}=new();
    private void Log(string s)=>Trace.Add(DateTime.Now.ToString("O",Inv)+" | "+s);
    // Renga 9.4 can return localized display text for a string UserEnum (2026-12-08 report).
    // Resolve only exact, unambiguous matches within this field's schema, never by ordinal guess.
    internal static string EnumKey(Field f,string? raw){
        NativeCore.Need(f.Options.Length==f.OptionLabels.Length,"Некорректная схема UserEnum "+f.Key);
        var matches=Enumerable.Range(0,f.Options.Length).Where(i=>raw==f.Options[i]||raw==f.OptionLabels[i]).ToArray();
        NativeCore.Need(raw!=null&&matches.Length==1,"Неизвестное или неоднозначное значение UserEnum "+f.Key+": "+raw);
        return f.Options[matches[0]];
    }
    private static string ReadEnum(IParameter q,Field f){
        string? value=q.ValueType switch{
            ParameterValueType.ParameterValueType_String=>q.GetStringValue(),
            ParameterValueType.ParameterValueType_Int=>q.Definition.GetEnumerationItemText(q.GetIntValue()),
            _=>throw new InvalidOperationException("Неподдерживаемый тип UserEnum "+f.Key+": "+q.ValueType)};
        return EnumKey(f,value);
    }
    internal static string EnumStringForWrite(Field f,string key,string? current){
        int target=Array.IndexOf(f.Options,key);NativeCore.Need(target>=0,"Неизвестный ключ UserEnum "+key);
        // Never infer the write representation from a localized readback.
        // This helper returns the schema key; localized changes are blocked before API writes.
        if(current!=null)_=EnumKey(f,current);
        return key;
    }
    internal static void CheckEnumSchema(Template t){
        foreach(var f in t.Fields.Where(f=>f.Type=="UserEnum"))foreach(var key in f.Options){
            int i=Array.IndexOf(f.Options,key);NativeCore.Need(EnumKey(f,key)==key&&EnumKey(f,f.OptionLabels[i])==key,"Неоднозначная схема "+t.Key+" / "+f.Key);
            foreach(var raw in f.Options.Concat(f.OptionLabels))NativeCore.Need(EnumKey(f,EnumStringForWrite(f,key,raw))==key,"Ошибка преобразования "+f.Key);
        }
    }
    internal static string? BlockedLocalizedEnum(Template t,IReadOnlyDictionary<string,string> vals){
        if(!t.Key.StartsWith("LIB_",StringComparison.Ordinal))return null;
        foreach(var f in t.Fields.Where(f=>f.Type=="UserEnum")){
            if(vals.TryGetValue(f.Key,out var value)&&value!=f.Default&&!f.Options.SequenceEqual(f.OptionLabels,StringComparer.Ordinal))
                return f.Key+"="+value+": запись локализованного UserEnum временно заблокирована (авария PropertiesGrid 09.12.2026)";
        }
        return null;
    }
    private static string Read(IParameter q,Field f){if(f.Type=="String"&&!q.HasValue)return "";NativeCore.Need(q.HasValue,"Нет значения "+f.Key);return f.Type switch{"String"=>q.GetStringValue()??"","Length" or "Real"=>q.GetDoubleValue().ToString("R",Inv),"Integer"=>q.GetIntValue().ToString(Inv),"Boolean"=>q.GetBoolValue().ToString(),"UserEnum"=>ReadEnum(q,f),_=>throw new InvalidOperationException(f.Type)};}
    private static bool Equal(Field f,string a,string b)=>(f.Type is "Length" or "Real")?Math.Abs(Num(a)-Num(b))<0.0001:f.Type=="Boolean"?bool.Parse(a)==bool.Parse(b):a==b;
    private static void Write(IParameter q,Field f,string value){if(q.HasValue){try{if(Equal(f,Read(q,f),value))return;}catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}}NativeCore.Need(!q.IsReadOnly,"Параметр RO: "+f.Key);switch(f.Type){case "String":q.SetStringValue(value);break;case "Real":case "Length":q.SetDoubleValue(Num(value));break;case "Integer":q.SetIntValue(int.Parse(value,Inv));break;case "Boolean":q.SetBoolValue(bool.Parse(value));break;case "UserEnum":
        NativeCore.Need(f.Options.Contains(value,StringComparer.Ordinal),"Неизвестный ключ UserEnum "+value);
        if(q.ValueType==ParameterValueType.ParameterValueType_String){NativeCore.Need(f.Options.SequenceEqual(f.OptionLabels,StringComparer.Ordinal),"Запись локализованного UserEnum запрещена: "+f.Key);q.SetStringValue(EnumStringForWrite(f,value,q.HasValue?q.GetStringValue():null));break;}
        NativeCore.Need(q.ValueType==ParameterValueType.ParameterValueType_Int,"Неподдерживаемый тип UserEnum "+f.Key+": "+q.ValueType);
        int? chosen=null;for(int i=0;i<f.Options.Length;i++){string? text=null;try{text=q.Definition.GetEnumerationItemText(i);}catch(System.Runtime.InteropServices.COMException){}if(text==value||text==f.OptionLabels[Array.IndexOf(f.Options,value)]){NativeCore.Need(chosen==null,"Неоднозначное перечисление "+f.Key);chosen=i;}}NativeCore.Need(chosen!=null,"Не найдено значение перечисления "+value+"; raw="+Raw(q));q.SetIntValue(chosen!.Value);break;
        default:throw new InvalidOperationException(f.Type);}}
    internal Dictionary<string,string> ReadStyle(Template t,int styleId){var p=native.Project();var e=p.EquipmentStyles.GetById(styleId)??throw new InvalidOperationException("Нет стиля STDL "+styleId);var pc=NativeCore.PC(e);return t.Fields.ToDictionary(f=>f.Key,f=>Read(Find(pc,f.Key),f));}
    // CategoryId is documented as a category UNIQUE ID; the creation argument is an integer ID.
    // Accept the actual API representation (GUID string or integer reference), never conflate them.
    private static int? ReadCategory(IProject p,IParameterContainer c){if(!c.Contains(Parameters.CategoryId))return null;var q=c.Get(Parameters.CategoryId);if(!q.HasValue)return null;var raw=Raw(q);if(Guid.TryParse(raw,out var uid)){var e=p.EquipmentCategories.GetByUniqueId(uid);NativeCore.Need(e!=null,"Не найдена категория GUID="+uid);return e!.Id;}if(int.TryParse(raw,NumberStyles.Integer,Inv,out int id)&&p.EquipmentCategories.Contains(id))return id;throw new InvalidOperationException("Не удалось определить категорию: "+q.ValueType+"="+raw);}
    private int Category(IProject p,Template t){var cache=(p.Model.Id,t.Hash);if(categoryCache.TryGetValue(cache,out var uid)){var old=p.EquipmentCategories.GetByUniqueId(uid);if(old!=null)return old.Id;categoryCache.Remove(cache);}
        // Import a fresh category; never update an existing category. Reuse only imported GUIDs in this session.
        int id=0;NativeCore.Tx(p,()=>{var e=p.ImportCategory(EntityTypes.EquipmentCategory,t.Path)??throw new InvalidOperationException("RST не импортирован: "+app.LastError);id=e.Id;});var cat=p.EquipmentCategories.GetById(id)??throw new InvalidOperationException("Категория не найдена после Apply");categoryCache[cache]=cat.UniqueId;return id;
    }
    private static string StylePrefix(Template t)=>"KMD-RST-"+t.Key+"-"+t.Hash[..12]+"-";
    private int Style(IProject p,Template t,Dictionary<string,string> vals){string signature=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((t.Key.StartsWith("LIB_",StringComparison.Ordinal)?JsonSerializer.Serialize(vals.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray()):string.Join(";",vals.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+"="+x.Value))))))[..12];string name=StylePrefix(t)+signature;
        var priorCats=new HashSet<int>();foreach(int i in p.EquipmentStyles.GetIds()){var old=p.EquipmentStyles.GetById(i);if(old.Name.StartsWith(StylePrefix(t),StringComparison.Ordinal)){try{int? cid=ReadCategory(p,NativeCore.PC(old));if(cid.HasValue)priorCats.Add(cid.Value);}catch(Exception ex){Log("Существующий стиль "+old.Name+": "+ex.Message);}}}NativeCore.Need(priorCats.Count<=1,"Найдено несколько категорий для шаблона; проверьте стили");int cat=priorCats.Count==1?priorCats.Single():Category(p,t);Log(t.Key+" category="+cat+" GUID="+p.EquipmentCategories.GetById(cat).UniqueId);
        void Verify(IEntity e,bool requireCategory){var pc=NativeCore.PC(e);int? read=ReadCategory(p,pc);NativeCore.Need(!requireCategory||read.HasValue,"Нет читаемого CategoryId для повторного использования стиля");NativeCore.Need(!read.HasValue||read.Value==cat,"Категория не совпала: "+read+" вместо "+cat);foreach(var f in t.Fields){var q=Find(pc,f.Key);string actual=Read(q,f);NativeCore.Need(Equal(f,actual,vals[f.Key]),f.Key+": ожидалось "+vals[f.Key]+", прочитано "+actual+"; raw="+Raw(q));}}
        var key=(p.Model.Id,name);if(styleCache.TryGetValue(key,out var cached)){var old=p.EquipmentStyles.GetByUniqueId(cached.Style);if(old!=null&&old.Name==name&&p.EquipmentCategories.GetById(cat).UniqueId==cached.Category){try{Verify(old,false);return old.Id;}catch(Exception ex){Log("Стиль сеанса изменился: "+ex.Message);}}styleCache.Remove(key);}
        foreach(int id in p.EquipmentStyles.GetIds()){var old=p.EquipmentStyles.GetById(id);if(old.Name!=name)continue;try{Verify(old,true);return id;}catch(Exception ex){Log("Не используем старый стиль "+id+": "+ex.Message);}}
        int sid=0;NativeCore.Tx(p,()=>{var collection=p.EquipmentStyles;var a=collection.CreateNewEntityArgs();a.TypeId=EntityTypes.EquipmentStyle;a.CategoryId=cat;var e=collection.Create(a)??throw new InvalidOperationException("Стиль STDL не создан: "+app.LastError);sid=e.Id;});
        var created=p.EquipmentStyles.GetById(sid)??throw new InvalidOperationException("Стиль не найден после Apply");Log(t.Key+" new style="+sid+" before: "+DescribeParameters(NativeCore.PC(created)));
        // Each read uses a fresh entity/container after Apply. All requested values are written together so Lua sees a consistent kit.
        NativeCore.Tx(p,()=>{foreach(var f in t.Fields){var pc=NativeCore.PC(p.EquipmentStyles.GetById(sid));Write(Find(pc,f.Key),f,vals[f.Key]);}NativeCore.S(NativeCore.PC(p.EquipmentStyles.GetById(sid)),Parameters.EntityName,name);});
        var committed=p.EquipmentStyles.GetById(sid)??throw new InvalidOperationException("Стиль исчез после записи");var final=NativeCore.PC(committed);Log(t.Key+" committed: "+DescribeParameters(final));
        try{Verify(committed,false);if(!ReadCategory(p,final).HasValue)Log("CategoryId не доступен для чтения; новый стиль создан с CategoryId="+cat+"; повторное использование вне текущего сеанса запрещено.");}catch(Exception ex){throw new InvalidOperationException("STDL "+t.Key+" ID="+sid+": "+ex.Message+". Фактические параметры: "+DescribeParameters(final),ex);}styleCache[key]=(committed.UniqueId,p.EquipmentCategories.GetById(cat).UniqueId);return sid;
    }
    internal Made Create(Template t,IReadOnlyDictionary<string,string> input,Placement3D pos,int? level=null){var vals=Normalize(t,input);var blocked=BlockedLocalizedEnum(t,vals);NativeCore.Need(blocked==null,blocked??"");var invalid=StdlConstraints.Check(t,vals);NativeCore.Need(invalid==null,invalid??"");var expected=t.Key.StartsWith("LIB_",StringComparison.Ordinal)?null:Calculate(t,vals);var p=native.Project();int targetLevel=level??native.Level(p);NativeCore.Need(p.Model.GetObjects().GetById(targetLevel)?.ObjectType==EntityTypes.Level,"Не найден уровень крепежа");int sid=Style(p,t,vals),id=0;Guid uid=Guid.Empty;
        try{NativeCore.Tx(p,()=>{var created=NativeCore.Object(p.Model,EntityTypes.Equipment,pos,targetLevel,sid);id=created.Id;uid=created.UniqueId;},p.Model);var o=p.Model.GetObjects().GetById(id)??throw new InvalidOperationException("Нет экземпляра оборудования");uid=o.UniqueId;NativeCore.Need(o.ObjectType==EntityTypes.Equipment,"Неверный тип STDL");if(NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue()!=sid){NativeCore.Tx(p,()=>NativeCore.I(p.Model.GetObjects().GetById(id).GetParameters(),Parameters.EquipmentStyleId,sid),p.Model);o=p.Model.GetObjects().GetById(id);}NativeCore.Need(NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue()==sid,"Неверный стиль STDL");
            var lo=(ILevelObject)o;NativeCore.Need(lo.LevelId==targetLevel,"Крепёж создан не на выбранном уровне");var placement=lo.GetPlacement();bool SameAxis(Vector3D a,Vector3D b)=>Math.Abs(a.X-b.X)<1e-6&&Math.Abs(a.Y-b.Y)<1e-6&&Math.Abs(a.Z-b.Z)<1e-6;NativeCore.Need(SameAxis(placement.AxisZ,pos.zAxis)&&SameAxis(placement.AxisX,pos.xAxis),"Оси STDL не совпали с заданными");
            var b=ConnectionCore.MeshBounds(p,id);string meshEvidence=expected==null?"Объёмная сетка существует; эталон формы и отверстий не проверен.":VerifyMesh(p,id,t,vals,expected,pos);Log(t.Key+" mesh: "+meshEvidence+"; "+b);
            var actualStyle=ReadStyle(t,sid);NativeCore.Need(t.Fields.All(f=>Equal(f,actualStyle[f.Key],vals[f.Key])),"Параметры стиля изменились после создания экземпляра");
            if(expected==null){var actualVolume="NetVolume недоступен";var quantities=o.GetQuantities();if(quantities.Contains(Quantities.NetVolume)&&quantities.Get(Quantities.NetVolume).HasValue()){double measured=NativeCore.Volume(o);NativeCore.Need(double.IsFinite(measured)&&measured>0,"Недопустимый NetVolume");actualVolume="NetVolume, м³: "+measured.ToString("R",Inv);}return new(id,uid,sid,t.Key,NativeCore.Describe(o)+"\nГабариты сетки: "+b+"\n"+meshEvidence+"\n"+actualVolume+"\nМасса, материал, соответствие ГОСТ и точная форма не подтверждены.");}
            var q=o.GetQuantities();string volume="NetVolume недоступен; объём только расчётный";if(q.Contains(Quantities.NetVolume)&&q.Get(Quantities.NetVolume).HasValue()){double a=NativeCore.Volume(o);NativeCore.Need(Math.Abs(a-expected.VolumeMm3/1e9)<=Math.Max(1e-10,expected.VolumeMm3/1e9*0.015),"Объём STDL не совпадает с формулой: "+a);volume="NetVolume подтверждён: "+a.ToString("R",Inv);}
            return new(id,uid,sid,t.Key,NativeCore.Describe(o)+"\nГабариты сетки: "+b+"\n"+meshEvidence+"\n"+volume+"\nРасчётный объём, мм³: "+expected.VolumeMm3.ToString("0.###",Inv)+". Материал и нормативная пригодность не подтверждены.");
        }catch(NativeCore.RollbackFailure){throw;}catch(Exception error){try{Cleanup(p,[(id,uid)]);}catch(Exception cleanup){throw new NativeCore.RollbackFailure("Не удалось удалить не прошедший проверку экземпляр STDL. Не сохраняйте проект.",new AggregateException(error,cleanup));}throw;}}
    internal static void Cleanup(IProject p,IEnumerable<(int Id,Guid Guid)> candidates){
        bool Exists((int Id,Guid Guid) item){var objects=p.Model.GetObjects();return item.Id>0&&item.Guid!=Guid.Empty&&objects.GetIds().Cast<int>().Contains(item.Id)&&objects.GetById(item.Id)?.UniqueId==item.Guid;}
        var items=candidates.Where(Exists).ToList();if(items.Count==0)return;NativeCore.Need(!p.HasActiveOperation(),"Нельзя безопасно удалить тестовые объекты при активной операции");NativeCore.Tx(p,()=>{foreach(var item in items)if(Exists(item))p.Model.DeleteObjectById(item.Id);},p.Model);NativeCore.Need(!items.Any(Exists),"Не все созданные объекты удалены");
    }
    private string VerifyMesh(IProject p,int id,Template t,Dictionary<string,string> vals,Geometry expected,Placement3D pos){
        var x=pos.xAxis;var z=pos.zAxis;var y=NativeCore.V(z.Y*x.Z-z.Z*x.Y,z.Z*x.X-z.X*x.Z,z.X*x.Y-z.Y*x.X);
        double Dot(Vector3D a,Vector3D b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;NativeCore.Need(Math.Abs(Dot(x,x)-1)<1e-6&&Math.Abs(Dot(z,z)-1)<1e-6&&Math.Abs(Dot(x,z))<1e-6,"Некорректная система координат крепежа");
        var points=new List<FastenerMeshCheck.Point>();var c=p.DataExporter.GetObjects3D();double maxCoordinate=0;for(int i=0;i<c.Count;i++){var o=c.Get(i);if(o.ModelObjectId!=id)continue;for(int j=0;j<o.MeshCount;j++){var mesh=o.GetMesh(j);for(int k=0;k<mesh.GridCount;k++){var grid=mesh.GetGrid(k);NativeCore.Need(grid.VertexCount<=500000-points.Count,"Слишком большая сетка STDL");for(int n=0;n<grid.VertexCount;n++){var v=grid.GetVertex(n);maxCoordinate=Math.Max(maxCoordinate,Math.Max(Math.Abs(v.X),Math.Max(Math.Abs(v.Y),Math.Abs(v.Z))));var a=NativeCore.V(v.X-pos.Origin.X,v.Y-pos.Origin.Y,v.Z-pos.Origin.Z);points.Add(new(Dot(a,x),Dot(a,y),Dot(a,z)));}}}}
        // FloatPoint3D uses single precision world coordinates. Account for quantisation,
        // but fail closed rather than allowing a large tolerance to hide a wrong diameter.
        double tolerance=Math.Max(0.04,maxCoordinate*1.2e-7+0.02);try{return FastenerMeshCheck.Verify(t,vals,expected,points,tolerance);}catch(Exception ex){
            Log(t.Key+" mesh FAILED: "+ex.Message+"; point count="+points.Count+"; values="+JsonSerializer.Serialize(vals)+"; local vertex sample (mm): "+string.Join("; ",points.Distinct().Take(1500).Select(pt=>FormattableString.Invariant($"{pt.X:R},{pt.Y:R},{pt.Z:R}"))));throw;}

    }
    // IFC4 (not IFC4.3): NUT and WASHER are not members of IfcMechanicalFastenerTypeEnum.
    // BOLT permits a bolt with nuts and washers. The category-wide kit mapping includes headless variants;
    // a style-specific override for studs is deferred.
    internal static (string Instance,string Style) MappingTypes(string template)=>template switch{
        "01_HexNut" or "03_PlainWasher"=>("IfcMechanicalFastener.NOTDEFINED","IfcMechanicalFastenerType.NOTDEFINED"),
        "02_HexBolt"=>("IfcMechanicalFastener.BOLT","IfcMechanicalFastenerType.BOLT"),
        // Categories are shared by headed and headless kits; category-wide mapping must not vary by style.
        "04_BoltAssembly"=>("IfcMechanicalFastener.BOLT","IfcMechanicalFastenerType.BOLT"),
        "05_Anchor"=>("IfcMechanicalFastener.ANCHORBOLT","IfcMechanicalFastenerType.ANCHORBOLT"),
        "06_FilletWeld"=>("IfcFastener.WELD","IfcFastenerType.WELD"),
        PlateKey=>("IfcPlate.SHEET","IfcPlateType.SHEET"),
        _=>throw new InvalidOperationException("Неизвестный шаблон IFC: "+template)};
    internal Guid MappingCategory(IProject p,int sid){var style=p.EquipmentStyles.GetById(sid)??throw new InvalidOperationException("Стиль исчез перед IFC");int? cat=ReadCategory(p,NativeCore.PC(style));
        if(!cat.HasValue){var key=(p.Model.Id,style.Name);if(styleCache.TryGetValue(key,out var entry)&&entry.Style==style.UniqueId)cat=p.EquipmentCategories.GetByUniqueId(entry.Category)?.Id;}
        NativeCore.Need(cat.HasValue,"Нет подтверждённой категории для IFC: "+style.Name);return p.EquipmentCategories.GetById(cat!.Value).UniqueId;
    }
    private Dictionary<string,HashSet<string>> MappingEntries(IProject p,IEnumerable<(int StyleId,string Template)> items){var map=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);var owners=new Dictionary<string,string>(StringComparer.Ordinal);
        void Add(string key,string source){if(owners.TryGetValue(source,out var previous))NativeCore.Need(previous==key,"Неоднозначное сопоставление категории "+source);else owners.Add(source,key);if(!map.TryGetValue(key,out var set))map.Add(key,set=new(StringComparer.Ordinal));set.Add(source);}
        foreach(var item in items.Distinct()){var cat=MappingCategory(p,item.StyleId);NativeCore.Need(cat!=Guid.Empty,"Пустой GUID категории");var pair=MappingTypes(item.Template);Add(pair.Instance,EntityTypes.Equipment.ToString("B")+"."+cat.ToString("B"));Add(pair.Style,EntityTypes.EquipmentStyle.ToString("B")+"."+cat.ToString("B"));}return map;
    }
    // .NET 8 JsonNode values created by Add(string) and assignment require an explicit resolver
    // when a custom options instance is supplied to ToJsonString (also in the Renga host).
    private static readonly JsonSerializerOptions MapJson=new(){WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,TypeInfoResolver=new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver()};
    // Existing styles provide the actual GUIDs assigned by the current Renga project.
    private static List<(int StyleId,string Template)> MappingStyles(IProject p,IReadOnlyList<Template> all){
        var items=new List<(int StyleId,string Template)>();
        foreach(int sid in p.EquipmentStyles.GetIds()){var style=p.EquipmentStyles.GetById(sid);if(style==null)continue;var t=all.SingleOrDefault(x=>style.Name.StartsWith(StylePrefix(x),StringComparison.Ordinal));if(t!=null)items.Add((sid,t.Key));}
        return items;
    }
    private static bool IsLibraryStyle(string name)=>name.StartsWith("KMD-RST-LIB_",StringComparison.Ordinal);
    private List<Made> ModelLibraryStdl(IProject p){var result=new List<Made>();var objects=p.Model.GetObjects();foreach(int id in objects.GetIds()){var o=objects.GetById(id);if(o.ObjectType!=EntityTypes.Equipment)continue;int sid=NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue();var style=p.EquipmentStyles.GetById(sid);if(style!=null&&IsLibraryStyle(style.Name))result.Add(new(id,o.UniqueId,sid,"LIB_",style.Name));}return result;}
    private Dictionary<string,HashSet<string>> CombinedMapping(IProject p,IEnumerable<(int StyleId,string Template)> legacy){
        var entries=MappingEntries(p,legacy);var owners=entries.SelectMany(kv=>kv.Value.Select(v=>(Source:v,Key:kv.Key))).ToDictionary(x=>x.Source,x=>x.Key,StringComparer.Ordinal);
        void Add(string key,string source){if(owners.TryGetValue(source,out var previous))NativeCore.Need(previous==key,"Неоднозначное сопоставление категории "+source);else owners.Add(source,key);if(!entries.TryGetValue(key,out var set))entries.Add(key,set=new(StringComparer.Ordinal));set.Add(source);}
        foreach(int sid in p.EquipmentStyles.GetIds()){var style=p.EquipmentStyles.GetById(sid);if(style==null||!IsLibraryStyle(style.Name))continue;var cat=MappingCategory(p,sid);NativeCore.Need(cat!=Guid.Empty,"Нет GUID категории STDL");Add("IfcBuildingElementProxy",EntityTypes.Equipment.ToString("B")+"."+cat.ToString("B"));Add("IfcBuildingElementProxyType.NOTDEFINED",EntityTypes.EquipmentStyle.ToString("B")+"."+cat.ToString("B"));}
        return entries;
    }
    internal string[] MissingMappingTemplates(){var p=native.Project();var all=AllTemplates();var known=MappingStyles(p,all).Select(i=>i.Template).ToHashSet(StringComparer.Ordinal);return all.Where(t=>!known.Contains(t.Key)).Select(t=>t.Name).ToArray();}
    // Preserve all existing mapping rules. Never overwrite an installed mapping file.
    // The optional preparation mode imports categories and default styles only, never model instances.
    internal string WriteMergedMapping(string input,string output,bool prepareMissing=false){
        var p=native.Project();NativeCore.Need(!string.Equals(Path.GetFullPath(input),Path.GetFullPath(output),StringComparison.OrdinalIgnoreCase),"Выберите новый файл, не заменяйте исходный mapping");
        var all=AllTemplates();var items=MappingStyles(p,all);int prepared=0;
        if(prepareMissing){
            // Validate source and destination before modifying project styles.
            _=ReadTypeMapping(input);if(File.Exists(output))throw new IOException("Файл уже существует: "+output);
            NativeCore.Need(Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(output))),"Нет каталога для сохранения mapping");
            var known=items.Select(i=>i.Template).ToHashSet(StringComparer.Ordinal);
            var pending=all.Where(t=>!known.Contains(t.Key)).Select(t=>(Template:t,Values:Normalize(t,Defaults(t)))).ToList();
            foreach(var item in pending)_=Calculate(item.Template,item.Values);
            // Check the existing styles' categories before importing anything new.
            _=MappingEntries(p,items);
            var before=NativeCore.Snapshot(p.Model);
            foreach(var item in pending){_=Style(p,item.Template,item.Values);prepared++;}
            var after=NativeCore.Snapshot(p.Model);
            NativeCore.Need(before.Count==after.Count&&before.All(kv=>after.TryGetValue(kv.Key,out var value)&&value==kv.Value),"Подготовка стилей неожиданно изменила состав модели");
            items=MappingStyles(p,all);NativeCore.Need(all.All(t=>items.Any(i=>i.Template==t.Key)),"Не все шаблоны подготовлены");
        }
        if(items.Count==0&&!p.EquipmentStyles.GetIds().Cast<int>().Any(id=>IsLibraryStyle(p.EquipmentStyles.GetById(id)?.Name??"")))return "Mapping не создан: в проекте пока нет стилей крепежа КМД. Повторите команду и подтвердите подготовку категорий и стилей; экземпляры крепежа в модели не нужны.";
        var entries=CombinedMapping(p,items);MergeTypeMapping(input,output,entries);
        int covered=items.Select(i=>i.Template).Distinct().Count();
        return "Создана отдельная копия mapping: "+output+"\nУчтено "+items.Count+" стилей STDL, шаблонов "+covered+" из "+all.Count+". Подготовлено недостающих шаблонов: "+prepared+". Объекты модели не создавались. Исходный файл сохранён. Выберите новый файл в Настройки → Экспорт → IFC, сопоставление типов. "+(covered<all.Count?"Для оставшихся шаблонов потребуется повторное дополнение mapping после их подготовки. ":"")+"Расширенная библиотека: категории существующих стилей включены как IFC proxy. GUID-сопоставление категорий; именные и специальные переопределения проверяются отдельно.";
    }
    private static string CanonicalSource(string source){var parts=source.Split('.');if((parts.Length is 1 or 2)&&parts.All(x=>Guid.TryParse(x,out _)))return string.Join(".",parts.Select(x=>Guid.Parse(x).ToString("B")));return source;}
    private static System.Text.Json.Nodes.JsonObject ReadTypeMapping(string input){
        var root=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(input)) as System.Text.Json.Nodes.JsonObject??throw new InvalidOperationException("Ожидается JSON-объект mapping");NativeCore.Need(root["type"]?.ToString()=="export"&&root["version"]?.ToString()=="4"&&root["IfcPlate"] is System.Text.Json.Nodes.JsonArray&&root["IfcColumn"] is System.Text.Json.Nodes.JsonArray,"Нужен полный файл сопоставления типов IFC4 для экспорта");return root;
    }
    private static void MergeTypeMapping(string input,string output,Dictionary<string,HashSet<string>> entries){
        var root=ReadTypeMapping(input);
        var owners=entries.SelectMany(kv=>kv.Value.Select(v=>(Source:CanonicalSource(v),Key:kv.Key))).ToDictionary(x=>x.Source,x=>x.Key,StringComparer.Ordinal);
        foreach(var kv in root.ToList()){if(kv.Value is not System.Text.Json.Nodes.JsonArray arr)continue;foreach(var n in arr){if(n==null)continue;var source=CanonicalSource(n.ToString());if(owners.TryGetValue(source,out var expected))NativeCore.Need(kv.Key==expected,"В исходном mapping есть конфликт: "+source+" уже указан в "+kv.Key+". Выберите штатный файл.");}}
        foreach(var kv in entries){if(root[kv.Key]==null)root[kv.Key]=new System.Text.Json.Nodes.JsonArray();var arr=root[kv.Key] as System.Text.Json.Nodes.JsonArray??throw new InvalidOperationException("Некорректный массив "+kv.Key);foreach(var source in kv.Value.OrderBy(x=>x))if(!arr.Any(n=>n!=null&&CanonicalSource(n.ToString())==source))arr.Add(source);}
        var name=root["name"]?.ToString()??"IFC4";if(!name.StartsWith("Renga KMD + ",StringComparison.Ordinal))root["name"]="Renga KMD + "+name;
        // Serialize and parse before touching the destination. A failed serialization must not
        // leave a zero-byte JSON; a failed write must not replace an existing file.
        string json=root.ToJsonString(MapJson);using(var check=JsonDocument.Parse(json)){NativeCore.Need(check.RootElement.ValueKind==JsonValueKind.Object,"Некорректный результат сериализации mapping");}
        string target=Path.GetFullPath(output),temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";bool created=false;
        try{
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){created=true;using var writer=new StreamWriter(stream,new System.Text.UTF8Encoding(false));writer.Write(json);}
            File.Move(temp,target,false);
        }finally{if(created&&File.Exists(temp))File.Delete(temp);}

    }
    // Diagnostic-only mapping for the extended library. Do not mix with the legacy KMD classifications.
    internal void WriteLibraryProxyMapping(IProject p,string input,string output,IEnumerable<int> styleIds){
        var instance=new HashSet<string>(StringComparer.Ordinal);var style=new HashSet<string>(StringComparer.Ordinal);
        foreach(int sid in styleIds.Distinct()){
            var cat=MappingCategory(p,sid);NativeCore.Need(cat!=Guid.Empty,"Нет GUID категории STDL");
            instance.Add(EntityTypes.Equipment.ToString("B")+"."+cat.ToString("B"));
            style.Add(EntityTypes.EquipmentStyle.ToString("B")+"."+cat.ToString("B"));
        }
        NativeCore.Need(instance.Count>0,"Нет категорий STDL для mapping");
        MergeTypeMapping(input,output,new Dictionary<string,HashSet<string>>(StringComparer.Ordinal){["IfcBuildingElementProxy"]=instance,["IfcBuildingElementProxyType.NOTDEFINED"]=style});
    }
    // Renga 9.4 writes one STEP entity per line. Index only entities with a GlobalId first argument.
    internal static Dictionary<string,List<string>> IndexIfc(string path){
        var result=new Dictionary<string,List<string>>(StringComparer.Ordinal);
        var rx=new System.Text.RegularExpressions.Regex(@"^\s*#\d+\s*=\s*(IFC[A-Z0-9_]+)\s*\(\s*'([0-9A-Za-z_$]{22})'",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach(var line in File.ReadLines(path)){var m=rx.Match(line);if(!m.Success)continue;string guid=m.Groups[2].Value;if(!result.TryGetValue(guid,out var kinds))result[guid]=kinds=new List<string>();kinds.Add(m.Groups[1].Value.ToUpperInvariant());}return result;
    }
    internal static string VerifyMappedIfc(string path,IReadOnlyList<Made> items){
        var index=IndexIfc(path);var missing=items.Where(item=>{var kind=MappingTypes(item.Template).Instance.Split('.')[0].ToUpperInvariant();return !index.TryGetValue(IfcPlateBores.GlobalId(item.Guid),out var actual)||actual.Count!=1||actual[0]!=kind;}).Select(item=>item.Guid.ToString()).ToArray();
        NativeCore.Need(missing.Length==0,"IFC: не найдены уникальные экземпляры STDL нужного класса: "+string.Join(", ",missing)+". Проверьте kmd-stdl-ifc-map.json и журнал экспорта.");
        return "IFC: "+items.Count+" экземпляров STDL проверены по GlobalId и классу. Предопределённые типы и точная геометрия требуют отдельной проверки.";
    }
    // Audit supported root structural objects and every recognised KMD STDL occurrence, including pre-existing ones.
    // Nested assembly occurrence GUIDs, native holes, other equipment and arbitrary IFC overrides are outside this audit.
    private static string AuditIfc(IProject p,string path,IReadOnlyList<Made> items,IReadOnlyList<Made> library){
        var expected=new Dictionary<Guid,string>();
        foreach(var kv in NativeCore.Snapshot(p.Model)){
            string? type=kv.Value==EntityTypes.Plate?"IFCPLATE":kv.Value==EntityTypes.Column?"IFCCOLUMN":kv.Value==EntityTypes.Beam?"IFCBEAM":kv.Value==EntityTypes.AssemblyInstance?"IFCELEMENTASSEMBLY":kv.Value==EntityTypes.Element?"IFCBUILDINGELEMENTPROXY":null;
            if(type!=null)expected.Add(kv.Key,type);
        }
        foreach(var item in items)expected.Add(item.Guid,MappingTypes(item.Template).Instance.Split('.')[0].ToUpperInvariant());
        foreach(var item in library)expected.Add(item.Guid,"IFCBUILDINGELEMENTPROXY");
        NativeCore.Need(expected.Count>0,"Сначала создайте контролируемые объекты КМД для экспорта");
        var index=IndexIfc(path);var rows=new List<string>{"Renga_GUID;IFC_GlobalId;Expected_class;Actual_class;Status"};int errors=0;
        foreach(var kv in expected.OrderBy(x=>x.Key)){string guid=IfcPlateBores.GlobalId(kv.Key);var actual=index.TryGetValue(guid,out var kinds)?kinds:new List<string>();string status=actual.Count==0?"MISSING":actual.Count!=1?"DUPLICATE":actual[0]!=kv.Value?"WRONG_CLASS":"OK";if(status!="OK")errors++;rows.Add(kv.Key+";"+guid+";"+kv.Value+";"+string.Join("|",actual)+";"+status);}
        File.WriteAllLines(Path.Combine(Path.GetDirectoryName(path)!,"ifc-audit.csv"),rows,new System.Text.UTF8Encoding(true));
        NativeCore.Need(errors==0,"IFC: "+errors+" из "+expected.Count+" контролируемых объектов отсутствуют, дублируются или имеют иной класс. См. ifc-audit.csv (при пользовательском переопределении класса проверьте mapping).");
        return "IFC audit: "+expected.Count+" объектов верхнего уровня (штатные конструкции/элементы/сборки и STDL КМД), "+items.Count+" исходных STDL, "+library.Count+" расширенных STDL (proxy); пропусков, дубликатов и несовпадений классов нет. Вложенные вхождения и точная геометрия отдельно не проверяются.";
    }
    internal List<Made> ModelFasteners(bool selected=false)=>ModelStdl(selected,false);
    internal List<Made> ModelStdl(bool selected=false,bool includePlates=true){var p=native.Project();var all=includePlates?AllTemplates():Templates();var ids=selected?((int[])app.Selection.GetSelectedObjects()).ToHashSet():null;if(selected)NativeCore.Need(ids!.Count>0,"Выберите крепёж");var result=new List<Made>();var objects=p.Model.GetObjects();foreach(int id in objects.GetIds()){if(ids!=null&&!ids.Contains(id))continue;var o=objects.GetById(id);if(o.ObjectType!=EntityTypes.Equipment)continue;int sid=NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue();var style=p.EquipmentStyles.GetById(sid);if(style==null)continue;var t=all.SingleOrDefault(x=>style.Name.StartsWith(StylePrefix(x),StringComparison.Ordinal));if(t!=null)result.Add(new(id,o.UniqueId,sid,t.Key,style.Name));}return result;}
    internal string ExportWholeModel(string dir,string input){
        var p=native.Project();Directory.CreateDirectory(dir);
        var before=NativeCore.Snapshot(p.Model);var items=ModelStdl();var library=ModelLibraryStdl(p);
        // Re-read ALL current KMD styles and live instances; never reuse an earlier mapping from the report.
        var entries=CombinedMapping(p,MappingStyles(p,AllTemplates()).Concat(items.Select(i=>(i.StyleId,i.Template))));
        string mapping=Path.Combine(dir,"kmd-stdl-ifc-map.json"),path=Path.Combine(dir,"kmd-model-mapped.ifc");
        NativeCore.Need(!File.Exists(path),"Файл IFC уже существует");MergeTypeMapping(input,mapping,entries);
        var settings=app.CreateIfcExportSettings();settings.Version=IfcVersion.IfcVersion_4;settings.TypeMappingFilePath=mapping;settings.ParameterMappingFilePath=Path.Combine(folder,"IFCMap","export_attr_qto_pset.json");settings.LayerMappingFilePath=Path.Combine(folder,"IFCMap","export_layer.json");
        NativeCore.Need(p.ExportToIfc2(path,false,settings)==0&&File.Exists(path)&&new FileInfo(path).Length>0,"Не выполнен экспорт IFC4");
        var after=NativeCore.Snapshot(p.Model);NativeCore.Need(before.Count==after.Count&&before.All(kv=>after.TryGetValue(kv.Key,out var value)&&value==kv.Value),"Экспорт неожиданно изменил состав модели");
        return AuditIfc(p,path,items,library)+"\nФайлы IFC и mapping: "+dir;
    }
    internal sealed record MassRow(Guid Id,string Template,string Style,double VolumeMm3,double Density,double EstimatedKg);
    internal List<MassRow> EstimateMass(bool selected,double density){NativeCore.Need(double.IsFinite(density)&&density>0&&density<=100000,"Недопустимая расчётная плотность");var templates=Templates();return ModelFasteners(selected).Select(item=>{var t=templates.Single(x=>x.Key==item.Template);var g=Calculate(t,ReadStyle(t,item.StyleId));return new MassRow(item.Guid,t.Name,item.Detail,g.VolumeMm3,density,g.VolumeMm3/1e9*density);}).ToList();}
    internal static void ExportMass(string path,IReadOnlyList<MassRow> rows){string Q(string s)=>"\""+s.Replace("\"","\"\"")+"\"";string N(double v)=>v.ToString("R",CultureInfo.InvariantCulture);var lines=new List<string>{"GUID;Шаблон;Стиль;Объем расчетный мм3;Плотность кг/м3;Масса расчетная кг"};lines.AddRange(rows.Select(r=>string.Join(";",r.Id.ToString(),Q(r.Template),Q(r.Style),N(r.VolumeMm3),N(r.Density),N(r.EstimatedKg))));File.WriteAllLines(path,lines,new System.Text.UTF8Encoding(true));}
    internal List<Stock> StockList(bool selected){var p=native.Project();var all=Templates();var ids=selected?((int[])app.Selection.GetSelectedObjects()).ToHashSet():null;if(selected)NativeCore.Need(ids!.Count>0,"Выберите экземпляры крепежа");var list=new List<Piece>();var objects=p.Model.GetObjects();foreach(int id in objects.GetIds()){if(ids!=null&&!ids.Contains(id))continue;var o=objects.GetById(id);if(o.ObjectType!=EntityTypes.Equipment)continue;int sid=NativeCore.Get(o.GetParameters(),Parameters.EquipmentStyleId).GetIntValue();var style=p.EquipmentStyles.GetById(sid);if(style==null)continue;var t=all.SingleOrDefault(x=>style.Name.StartsWith(StylePrefix(x),StringComparison.Ordinal));if(t==null)continue;var pc=NativeCore.PC(style);var values=t.Fields.ToDictionary(f=>f.Key,f=>Read(Find(pc,f.Key),f));list.AddRange(Calculate(t,values).Pieces);}
        return list.GroupBy(x=>(x.Kind,x.Size,x.Length)).Select(g=>new Stock(g.Key.Kind,g.Key.Size,g.Key.Length,g.Sum(x=>x.Count))).OrderBy(x=>x.Kind).ThenBy(x=>x.Size).ThenBy(x=>x.Length).ToList();}
    internal static void ExportStock(string path,List<Stock> rows){var lines=new List<string>{"Тип;Размер;Длина, мм;Количество"};foreach(var r in rows)lines.Add(string.Join(";",r.Kind,r.Size,r.Length?.ToString("R",Inv)??"",r.Quantity.ToString(Inv)));File.WriteAllLines(path,lines,new System.Text.UTF8Encoding(true));}
}
