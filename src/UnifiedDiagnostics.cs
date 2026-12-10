using Renga;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;


namespace RengaKMD.Lab;

// One owned session, all COM operations remain on Renga's UI thread.
internal sealed class UnifiedDiagnostics(IApplication app,string folder)
{
    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RengaKMD.Lab","Unified-Reports");
    internal sealed record Stage(string Name,string Status,string Detail);
    internal sealed record Report(string Directory,string? Zip,string Summary);
    internal enum Mode { All, Core, Drawing, StdlDefault, StdlEnum, StdlBounds, Gallery, Ifc }
    internal static string RecoverLast(){
        NativeCore.Need(Directory.Exists(Root),"Сначала запустите все тесты.");
        var dir=Directory.GetDirectories(Root).Where(d=>!File.Exists(d+".zip")&&File.Exists(Path.Combine(d,"session.log"))).OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault();
        NativeCore.Need(dir!=null,"Нет незавершённых сессий без ZIP");
        var zip=dir!+".zip";ZipFile.CreateFromDirectory(dir!,zip,CompressionLevel.Optimal,false);return zip;
    }
    // Current local model only. No project lifecycle operations.
    private static double FreeX(IProject p,double x,double y){
        double maxX=double.NegativeInfinity;
        var c=p.DataExporter.GetObjects3D();
        for(int i=0;i<c.Count;i++){var o=c.Get(i);for(int j=0;j<o.MeshCount;j++){var m=o.GetMesh(j);for(int k=0;k<m.GridCount;k++){var g=m.GetGrid(k);for(int n=0;n<g.VertexCount;n++){var v=g.GetVertex(n);NativeCore.Need(double.IsFinite(v.X)&&double.IsFinite(v.Y),"Некорректная исходная сетка");maxX=Math.Max(maxX,v.X);}}}}
        // If a mesh spans the entire candidate region, vertex inclusion alone is insufficient.
        // Always place the test to the right of all pre-existing mesh vertices.
        if(double.IsFinite(maxX))x=Math.Max(x,maxX+20000);
        NativeCore.Need(Math.Abs(x)<99500000,"Невозможно выделить безопасную тестовую зону в пределах координат");return x;
    }
    private static void WritePreflight(IProject p,string root){
        var objects=p.Model.GetObjects();var list=new List<object>();
        foreach(int id in objects.GetIds()){var o=objects.GetById(id);if(o==null)continue;string name;try{name=o.Name;}catch{name="<name unavailable>";}list.Add(new{Id=id,Guid=o.UniqueId,Type=o.ObjectType,Name=name,Reference=FullLab.ReferenceGuids.Contains(o.UniqueId),IsLevel=o.ObjectType==EntityTypes.Level});}
        var info=new{File=p.HasFile()?p.FilePath:null,Shared=p.Shared,HasUnsavedChanges=p.HasUnsavedChanges(),ReferenceCount=FullLab.ReferenceCount(p),Drawings=p.Drawings2.Count,Assemblies=p.Assemblies.Count,Schedules=p.Schedules.Count,Objects=list};
        File.WriteAllText(Path.Combine(root,"precheck-inventory.json"),JsonSerializer.Serialize(info,new JsonSerializerOptions{WriteIndented=true}),new UTF8Encoding(false));
    }
    internal Report Run(Mode mode,double x,double y,HashSet<int> skips,bool includeIfc,Action<string> progress)
    {
        string root=Path.Combine(Root,NativeCore.Tag()+"-"+mode);Directory.CreateDirectory(root);
        var rows=new List<Stage>();bool stopped=false;FullLab? full=null;Dictionary<Guid,Guid>? baseline=null;int[]? previousSelection=null;Guid originalModel=Guid.Empty;
        string errorPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RengaKMD.Lab","error.log");
        long errorStart=0;try{if(File.Exists(errorPath))errorStart=new FileInfo(errorPath).Length;}catch{}
        var stagesFile=Path.Combine(root,"stages.json");var journal=Path.Combine(root,"session.log");
        void Save(){var tmp=stagesFile+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,stagesFile,true);}
        void Log(string text)=>File.AppendAllText(journal,DateTime.Now.ToString("O")+" "+text+Environment.NewLine,new UTF8Encoding(false));
        void Add(string name,string state,string detail){rows.Add(new(name,state,detail));Save();Log(name+" "+state+" "+detail);}
        void Step(string name,Func<(string State,string Detail)> action){if(stopped){Add(name,"NOT_RUN","Предыдущий этап остановил испытания");return;}Log("START "+name);progress(name);try{var r=action();Add(name,r.State,r.Detail);}catch(OperationCanceledException ex) when(name=="PRECHECK"){Add(name,"CANCELLED",ex.Message);stopped=true;}catch(Exception ex){Plugin.Log(ex);bool fatal=ex is NativeCore.RollbackFailure;Add(name,fatal?"FATAL":"FAIL",ex.ToString());if(fatal||name=="PRECHECK")stopped=true;}}
        (string,string) Ok(string detail)=>("PASS",detail);
        try{
            Step("PRECHECK",()=>{
                NativeCore.Need(double.IsFinite(x)&&double.IsFinite(y)&&Math.Abs(x)<100000000-500000&&Math.Abs(y)<100000000-500000,"Координаты тестовой зоны слишком близки к границе");
                if(mode==Mode.All){NativeCore.Need(skips.Count==0&&includeIfc,"Для общего ТЕСТ снимите исключения и включите IFC; для выборочных тестов используйте локальные кнопки");}
                var p=new NativeCore(app).Project();
                WritePreflight(p,root);
                NativeCore.Need(!p.Shared&&!p.HasActiveOperation(),"Требуется локальная модель без активной операции");
                NativeCore.Need(app.ActiveView?.Type==ViewType.ViewType_View3D,"Перейдите в 3D-вид текущего проекта");
                var snap=NativeCore.Snapshot(p.Model);baseline=snap;originalModel=p.Model.Id;previousSelection=(int[])app.Selection.GetSelectedObjects();if(mode!=Mode.Ifc){x=FreeX(p,x,y);Log($"Safe test zone X={x}, Y={y}");}int refs=FullLab.ReferenceCount(p);
                if(mode==Mode.All&&refs!=3)Log("REFERENCE WARNING: "+refs+"/3 GUID; основной тест зарегистрирует недоступные эталонные проверки как SKIP. См. precheck-inventory.json.");
                return Ok($"Renga {app.VersionS}; исходных объектов {snap.Count}; эталонов {refs}; режим {mode}. Тесты не сохраняют RNP. Фактический состав: precheck-inventory.json.");
            });
            if(mode is Mode.All or Mode.Core or Mode.Drawing)Step("CORE",()=>{
                var actualSkips=new HashSet<int>(skips);
                if(mode==Mode.Drawing){var allowed=Enumerable.Range(1,12).Concat(Enumerable.Range(27,3)).Concat(new[]{37,40,41,42,43,44,45,46,47,48,49,50,51,56}).ToHashSet();actualSkips.UnionWith(Enumerable.Range(1,FullLab.TestCount).Where(i=>!allowed.Contains(i)));}
                full=new FullLab(app,folder,actualSkips,x,y,mode!=Mode.Drawing&&includeIfc,Path.Combine(root,"01-core"));
                full.Run();if(full.Fatal)throw new NativeCore.RollbackFailure("Основной тест остановлен: ошибка отката",new InvalidOperationException(full.ReportDirectory));
                return (full.Failed>0?"FAIL":full.Skipped>0||full.Observed>0?"PARTIAL":"PASS",$"PASS={full.Passed}; OBSERVE={full.Observed}; FAIL={full.Failed}; SKIP={full.Skipped}. См. 01-core/results.json");
            });
            if(mode is Mode.All or Mode.Drawing)Step("DRAWING_DRAFT",()=>{
                var p=app.Project;var objects=p.Model.GetObjects();var previous=(int[])app.Selection.GetSelectedObjects();
                try{
                    var obj=objects.GetIds().Cast<int>().Select(id=>objects.GetById(id)).FirstOrDefault(o=>o!=null&&baseline!=null&&!baseline.ContainsKey(o.UniqueId)&&o.ObjectType==EntityTypes.Plate&&o.GetParameters().Contains(Parameters.Mark)&&o.GetParameters().Get(Parameters.Mark).HasValue&&!string.IsNullOrWhiteSpace(o.GetParameters().Get(Parameters.Mark).GetStringValue()));
                    if(obj==null)return ("NOT_RUN","Нет промаркированной контрольной пластины");
                    app.Selection.SetSelectedObjects(new[]{obj.Id});var core=new DrawingDraftCore(app);var row=core.Preview().Single();var dir=Path.Combine(root,"drawing-draft");Directory.CreateDirectory(dir);DrawingDraftCore.SaveCsv(Path.Combine(dir,"data.csv"),new[]{row});
                    var before=p.Drawings2.GetIds().Cast<int>().ToHashSet();var text=core.Create(row,40,60,100);File.WriteAllText(Path.Combine(dir,"draft.txt"),text,new UTF8Encoding(true));
                    var added=p.Drawings2.GetIds().Cast<int>().Where(id=>!before.Contains(id)).ToArray();NativeCore.Need(added.Length==1,"Ожидался один лист черновика");var sheet=p.Drawings2.GetById(added[0]);NativeCore.Need(sheet is IModel,"Нет модели чертежа");var dm=(IModel)sheet;var os=dm.GetObjects();int labels=os.GetIds().Cast<int>().Count(id=>os.GetById(id).ObjectType==EntityTypes.DrawingText);NativeCore.Need(labels>=3,"На листе не подтверждены три текстовые подписи");
                    return (text.StartsWith("Создан черновик",StringComparison.Ordinal)?"PARTIAL":"API_LIMITATION",text+"\nТекстовых объектов: "+labels+". Штатные маркеры и ассоциативные размеры: NOT_RUN; графические операции — отдельный этап.");
                }finally{app.Selection.SetSelectedObjects(previous);}
            });
            if(mode is Mode.All or Mode.Gallery)Step("GALLERY",()=>{
                var before=NativeCore.Snapshot(app.Project.Model);var dir=Path.Combine(root,"02-gallery");
                var result=new ModelNodesCore(app,new FastenerCore(app,folder)).CreateReleaseGallery(folder,NativeCore.At(mode==Mode.All?x+250000:x,y,0),dir,true);
                var after=NativeCore.Snapshot(app.Project.Model);NativeCore.Need(after.Count-before.Count==47,"Галерея: ожидалось 47 новых объектов; получено "+(after.Count-before.Count));return Ok(result);
            });
            if(mode is Mode.All or Mode.StdlDefault or Mode.StdlEnum or Mode.StdlBounds)Step("STDL",()=>{
                var core=new StdlLibraryCore(app,folder);var catalog=core.Catalog();var cases=mode==Mode.StdlDefault?StdlLibraryCore.Cases(catalog,false):mode==Mode.StdlBounds?StdlLibraryCore.Cases(catalog,true):StdlLibraryCore.EnumCases(catalog);
                if(mode==Mode.All){
                    // Reuse the same DEFAULT specimens; add sampled boundaries without repeating identical inputs.
                    string Key(StdlLibraryCore.Case c)=>c.Entry.Number+"|"+c.Negative+"|"+JsonSerializer.Serialize(c.Values.OrderBy(k=>k.Key).ToArray());
                    var seen=cases.Select(Key).ToHashSet();foreach(var c in StdlLibraryCore.Cases(catalog,true).Where(c=>!c.Keep))if(seen.Add(Key(c)))cases.Add(c);
                }
                var dir=Path.Combine(root,"03-stdl");var result=core.Run(cases,NativeCore.At(mode==Mode.All?x+350000:x,y,0),dir,null,true,false);
                using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(dir,"results.json")));var statuses=doc.RootElement.EnumerateArray().Select(e=>e.GetProperty("Status").GetString()).ToArray();
                if(statuses.Contains("FATAL"))throw new NativeCore.RollbackFailure("STDL: критическая ошибка отката",new InvalidOperationException(dir));
                return (statuses.Any(s=>s is "FAIL" or "BOUNDARY_FAIL" or "FATAL" or "NOT_RUN")?"FAIL":statuses.Any(s=>s is "BLOCKED_ENUM" or "BLOCKED_CONSTRAINT")?"PARTIAL":"PASS",result);
            });
            if(mode is Mode.All or Mode.Drawing)Step("DRAWING_AUTOMATION",()=>{
                var dir=Path.Combine(root,"05-drawing-automation");Directory.CreateDirectory(dir);
                var detail=new KmdDrawingAutomation(app).TestNew(dir,baseline??new());
                return ("PARTIAL",detail);
            });
            if(mode is Mode.All or Mode.Drawing)Step("DRAWING_API_READONLY",()=>{var path=Path.Combine(root,"drawing-api-inventory.txt");File.WriteAllText(path,new Diagnostics(app).DrawingInventory(),new UTF8Encoding(true));return ("OBSERVE","Отчёт чтения параметров существующих объектов листов; ошибки отдельных объектов указаны в TXT. Создание штатных размеров/маркеров не подтверждено.");});
            if(mode==Mode.All||mode==Mode.Ifc)Step("IFC_MIXED",()=>{
                var dir=Path.Combine(root,"04-ifc");var text=new FastenerCore(app,folder).ExportWholeModel(dir,Path.Combine(folder,"IFCMap","export_type.json"));
                if(mode==Mode.All){string file=Path.Combine(root,"03-stdl","results.json");NativeCore.Need(File.Exists(file),"Нет результатов STDL для сквозной проверки IFC");using var doc=JsonDocument.Parse(File.ReadAllText(file));var ids=doc.RootElement.EnumerateArray().Where(e=>e.GetProperty("Scenario").GetString()=="DEFAULT"&&e.GetProperty("Status").GetString()=="PASS_MESH").Select(e=>e.GetProperty("Guid").GetGuid()).ToArray();NativeCore.Need(ids.Length==104,"В модели не подтверждены все 104 базовых STDL");var index=FastenerCore.IndexIfc(Path.Combine(dir,"kmd-model-mapped.ifc"));NativeCore.Need(ids.All(g=>index.TryGetValue(IfcPlateBores.GlobalId(g),out var a)&&a.Count==1&&a[0]=="IFCBUILDINGELEMENTPROXY"),"IFC: не подтверждены все 104 расширенных STDL");text+="\n104/104 базовых STDL подтверждены в смешанном IFC.";}
                return Ok(text);
            });
        }finally{
            if(baseline!=null)try{var p=app.Project;NativeCore.Need(p.Model.Id==originalModel,"Активная модель изменилась во время теста");var after=NativeCore.Snapshot(p.Model);bool preserved=baseline.All(a=>after.TryGetValue(a.Key,out var t)&&t==a.Value);Add("ORIGINAL_GUIDS",preserved?"PASS":"FAIL",$"Исходные GUID/типы: {baseline.Count}; новые объекты: {after.Count-baseline.Count}. Проверка свойств/геометрии этим не заменяется. Тестовые объекты остаются в текущей модели.");if(previousSelection!=null&&app.ActiveView?.Type==ViewType.ViewType_View3D)app.Selection.SetSelectedObjects(previousSelection.Where(i=>p.Model.GetObjects().GetById(i)!=null).ToArray());}catch(Exception ex){Add("ORIGINAL_GUIDS","PARTIAL",ex.Message);}
            // Collect only named logs, never copy an entire project or profile directory.
            if(full!=null&&Directory.Exists(full.ReportDirectory))try{full.CollectLogs();}catch(Exception ex){Add("LOGS","PARTIAL",ex.Message);}
            var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);var logs=Path.Combine(root,"logs");Directory.CreateDirectory(logs);
            foreach(var pair in new[]{(Path.Combine(local,"RengaKMD.Lab","error.log"),"KMD-error.log"),(Path.Combine(local,"Renga Software","Renga Professional","AecApp.log"),"Renga-AecApp.log"),(Path.Combine(local,"Renga Software","Renga","AecApp.log"),"Renga-generic.log")})try{if(File.Exists(pair.Item1)){using var input=new FileStream(pair.Item1,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);bool moduleLog=pair.Item2=="KMD-error.log";if(moduleLog&&input.Length>=errorStart)input.Seek(errorStart,SeekOrigin.Begin);using var target=File.Create(Path.Combine(logs,moduleLog?"KMD-error-current-session.log":pair.Item2));input.CopyTo(target);}}catch(Exception ex){Add("LOGS","PARTIAL",pair.Item2+": "+ex.Message);}
        }
        string summary="Renga KMD 1.5.0 PRE-RELEASE · "+mode+"\n"+string.Join("\n",rows.Select(r=>r.Name+": "+r.Status+" · "+r.Detail))+"\nPASS не подтверждает нормативную точность. Ручная проверка внешнего вида, повторного открытия RNP, маркеров и ассоциативных размеров не заменена автоматикой.";
        File.WriteAllText(Path.Combine(root,"summary.txt"),summary,new UTF8Encoding(true));string? zip=null;try{string dest=root+".zip";ZipFile.CreateFromDirectory(root,dest,CompressionLevel.Optimal,false);zip=dest;}catch(Exception ex){Plugin.Log(ex);summary+="\nZIP не создан: "+ex.Message+". Папка: "+root;}
        return new(root,zip,summary);
    }
}
