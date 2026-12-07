using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using Renga;
using WButton=System.Windows.Controls.Button;
using B=RengaKMD.Lab.ConnectionCore.Bounds;

namespace RengaKMD.Lab;
internal sealed partial class BetaWindow
{
    // Actual WPF commands, not direct calls to Create for the connection under test.
    // Deliberately finite matrix: every implemented typical scheme and supported principal orientation.
    private void AuditTypicalMatrix(UiFixtures f,string output,Func<string,FrameworkElement> page,Action<int[]> select,
        Func<string,string,string,int?,HashSet<Guid>?,bool> click,Action<string,Action> stage,
        Action<string,string,string,string,string> record)
    {
        var p=native.Project();var m=p.Model;var core=new ModelNodesCore(app,fasteners);
        int level=native.Level(p),cs=0,bs=0,material=0,small=0,solid=0;
        string tag=NativeCore.Tag()+"-UI-MATRIX";
        var matrix=new List<(int Kind,bool AlongY,bool Triangle)>();
        for(int i=0;i<ModelNodesCore.Kinds.Length;i++)matrix.Add((i,false,false));
        foreach(int i in new[]{0,3,6,7,8})matrix.Add((i,true,false));
        matrix.Add((2,false,true));matrix.Add((5,false,true));
        IModelObject Get(int id)=>m.GetObjects().GetById(id)??throw new InvalidOperationException("Нет контрольного объекта");
        void EnsureStyles(){if(cs!=0&&bs!=0&&small!=0&&solid!=0&&material!=0)return;NativeCore.Tx(p,()=>material=NativeCore.Material(p,tag+"-steel"));cs=NativeCore.Style(p,p.ColumnStyles,EntityTypes.ColumnStyle,NativeCore.Rectangle,tag+"-C200",NativeCore.ShapeValues(NativeCore.Rectangle,200,200));bs=NativeCore.Style(p,p.BeamStyles,EntityTypes.BeamStyle,NativeCore.Rectangle,tag+"-B160",NativeCore.ShapeValues(NativeCore.Rectangle,160,160));small=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.Rectangle,tag+"-P44",NativeCore.ShapeValues(NativeCore.Rectangle,44,44));solid=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.Rectangle,tag+"-P400",NativeCore.ShapeValues(NativeCore.Rectangle,400,400));}
        B Bounds(int id)=>ConnectionCore.MeshBounds(p,id);
        void Move(int id,double dx,double dy,double dz){if(Math.Abs(dx)+Math.Abs(dy)+Math.Abs(dz)<.001)return;NativeCore.Tx(p,()=>{var lo=(ILevelObject)Get(id);var pl=lo.GetPlacement();pl.Move(NativeCore.V(dx,dy,dz));lo.SetPlacement(pl);},m);}
        IModelObject Col(double x,double y,double z,double height=1000){var o=NativeCore.StagedObject(p,m,EntityTypes.Column,NativeCore.At(x,y,z),level,Parameters.ColumnStyleId,cs,Parameters.ColumnHeight,height,material,tag+"-C");var b=Bounds(o.Id);Move(o.Id,x-b.CX,y-b.CY,z-b.Z0);return Get(o.Id);}
        IModelObject Beam(double x,double y,double z,bool alongY)=>NativeCore.CreateBeam(app,p,m,NativeCore.At(x,y,z),level,bs,material,600,tag+"-B",alongY);
        void AlignBeam(int id,double dx,double dy,double dz){var line=((IBaseline3DObject)Get(id)).GetBaselineInCS(NativeCore.At(0,0,0));var a=line.GetBeginPoint();var b=line.GetEndPoint();a.X+=dx;a.Y+=dy;a.Z+=dz;b.X+=dx;b.Y+=dy;b.Z+=dz;NativeCore.Tx(p,()=>((IBaseline3DObject)Get(id)).SetBaselineInCS(NativeCore.At(0,0,0),app.Math.CreateLineSegment3D(a,b)),m);}
        int[] Hosts(int kind,double x,double y,bool alongY){
            if(kind==0){var a=Beam(x,y,500,alongY);var b=Beam(x+(alongY?0:640),y+(alongY?640:0),500,alongY);var aa=Bounds(a.Id);var bb=Bounds(b.Id);AlignBeam(b.Id,alongY?aa.CX-bb.CX:aa.X1+40-bb.X0,alongY?aa.Y1+40-bb.Y0:aa.CY-bb.CY,aa.CZ-bb.CZ);return new[]{a.Id,b.Id};}
            if(kind==1){var a=Col(x,y,0,600);var b=Col(x,y,640,600);return new[]{a.Id,b.Id};}
            if(kind is 3 or 6){var c=Col(x,y,0);var b=Beam(x+(alongY?0:140),y+(alongY?140:0),500,alongY);var cb=Bounds(c.Id);var bb=Bounds(b.Id);double gap=kind==6?40:0;AlignBeam(b.Id,alongY?cb.CX-bb.CX:cb.X1+gap-bb.X0,alongY?cb.Y1+gap-bb.Y0:cb.CY-bb.CY,kind==6?cb.Z0+500-bb.CZ:cb.Z0+400-bb.Z0);return new[]{c.Id,b.Id};}
            if(kind is 7 or 8)return new[]{Beam(x,y,500,alongY).Id};
            var col=Col(x,y,20);if(kind!=5)return new[]{col.Id};var box=Bounds(col.Id);var plate=NativeCore.Plate(p,m,NativeCore.At(box.CX,box.CY,box.Z0-20),level,solid,material,20,tag+"-P");var pb=Bounds(plate.Id);Move(plate.Id,box.CX-pb.CX,box.CY-pb.CY,box.Z0-pb.Z1);return new[]{col.Id,plate.Id};
        }
        var expected=new List<object>();
        for(int n=0;n<matrix.Count;n++){
            var variant=matrix[n];int k=variant.Kind;string label=ModelNodesCore.Kinds[k]+(variant.AlongY?" / Y":" / основной")+(variant.Triangle?" / треугольные рёбра":"");
            int count=k switch{0 or 1 or 6=>6,2=>7,3 or 5=>2,10=>5,_=>1};
            expected.Add(new{Kind=ModelNodesCore.Kinds[k],Variant=label,Parts=count,Checks=new[]{"каталог","предупреждение без выделения","предупреждение при неверном типе","неверные размеры","несовместимый стиль (если применим)","предпросмотр","создание","состав и габариты","повтор без дублирования"}});
            int i=n;stage("library-matrix / "+label,()=>{
                EnsureStyles();var root=page("library");var kind=libraryKind??throw new InvalidOperationException("Нет списка шаблонов");
                T Control<T>(string name) where T:FrameworkElement=>Elements<T>(root).Single(a=>a.Name==name);
                var style=Control<ComboBox>("KmdTypicalPlateStyle");var viewport=Control<Viewport3D>("KmdTypicalPreview");
                void Set(string name,double v)=>Control<TextBox>("KmdTypical"+name).Text=N(v);
                void SetChoice(string name,object v)=>Control<ComboBox>("KmdTypical"+name).SelectedItem=v;
                void SetFlag(string name,bool v)=>Control<CheckBox>("KmdTypical"+name).IsChecked=v;
                bool Run(string cmd,string scenario,string outcome="SUCCESS",int delta=0)=>click(cmd,label+" | "+scenario,outcome,delta,null);
                Run("Новый узел / выйти","Сброс режима редактирования");
                if(Run("Графический каталог","Открытие каталога")){
                    var catalog=OwnedWindows.Cast<Window>().Single(w=>w.Title.Contains("Каталог соединений"));
                    try{var tile=Elements<WButton>(catalog).Single(b=>b.Content is StackPanel sp&&sp.Children.OfType<TextBlock>().Any(t=>t.Text==ModelNodesCore.Kinds[k]));tile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,tile));NativeCore.Need(kind.SelectedIndex==k,"Карточка каталога не выбрала шаблон");record("library","Карточка каталога",label,"PASS_ACTION","Выбран правильный шаблон");}finally{if(catalog.IsVisible)catalog.Close();}
                }else kind.SelectedIndex=k;
                Run("Обновить стили пластин","Актуальный список стилей");
                var o=ModelNodesCore.Default(ModelNodesCore.Kinds[k]);o=o with{Length=k is 0 or 1 or 6?120:o.Length,Diameter=ModelNodesCore.IsBase(o.Kind)?24:20,Width=k==3?180:o.Width,RibReach=k==3?150:o.RibReach,RibHeight=k==3?120:o.RibHeight,TriangularRibs=variant.Triangle};
                void Fill(){Set("Width",o.Width);Set("Height",o.Height);Set("Thickness",o.Thickness);Set("StepU",o.StepU);Set("StepV",o.StepV);Set("Length",o.Length);Set("Hole",o.HoleDiameter);Set("Projection",o.AnchorProjection);Set("RibReach",o.RibReach);Set("RibHeight",o.RibHeight);Set("RibThickness",o.RibThickness);SetChoice("Diameter",o.Diameter);SetChoice("Nuts",o.Nuts);SetChoice("RibAxis",o.RibAxis==0?"X":"Y");SetFlag("HeadWasher",o.HeadWasher);SetFlag("NutWasher",o.NutWasher);SetFlag("Triangle",o.TriangularRibs);style.SelectedIndex=0;}
                Fill();select(Array.Empty<int>());Run("Предпросмотр / проверки","Нет выделения","REFUSAL");Run("Создать узел","Нет выделения","REFUSAL");
                select(k is 2 or 4 or 9 or 10?new[]{f.BeamA}:new[]{f.OtherColumn});Run("Создать узел","Неподходящий тип или количество оснований","REFUSAL");
                double xx=f.X+(i%6)*5000,yy=f.Y+10000+(i/6)*5000;var ids=Hosts(k,xx,yy,variant.AlongY);select(ids);
                var original=ids.ToDictionary(id=>id,id=>(Guid:Get(id).UniqueId,Box:Bounds(id),Volume:NativeCore.Volume(Get(id))));
                var before=NativeCore.Snapshot(m);var beforeGroups=core.Inventory().Select(r=>r.Id).ToHashSet();
                Set("Thickness",0);Run("Создать узел","Нулевая толщина","REFUSAL");Set("Thickness",o.Thickness);
                if(style.IsEnabled){style.SelectedItem=style.Items.Cast<object>().OfType<NativeCore.PlateChoice>().Single(s=>s.Id==small);Run("Предпросмотр / проверки","Несовместимый стиль 44×44","REFUSAL");Run("Создать узел","Несовместимый стиль 44×44","REFUSAL");
                    if(k is 0 or 1 or 2 or 6 or 10){style.SelectedItem=style.Items.Cast<object>().OfType<NativeCore.PlateChoice>().Single(s=>s.Id==solid);Run("Создать узел","Сплошная пластина без отверстий","REFUSAL");}style.SelectedIndex=0;}
                if(Run("Предпросмотр / проверки","Корректный каркас")){
                    bool mesh=viewport.Camera!=null&&viewport.Children.OfType<ModelVisual3D>().Any(v=>v.Content is Model3DGroup g&&g.Children.OfType<GeometryModel3D>().Any(q=>q.Geometry is MeshGeometry3D mg&&mg.Positions.Count>0&&mg.TriangleIndices.Count>0));NativeCore.Need(mesh,"Предпросмотр не содержит геометрию");record("library","Контроль предпросмотра",label,"PASS_ACTION","Камера и непустые треугольные сетки; не проверка визуальной точности");}
                if(Run("Создать узел","Корректная автоматическая пластина",delta:count)){
                    var rows=core.Inventory().Where(r=>!beforeGroups.Contains(r.Id)).ToArray();NativeCore.Need(rows.Length==1&&rows[0].Status=="OK","Не подтверждён единственный актуальный узел");var g=core.GetGroup(rows[0].Id);var after=NativeCore.Snapshot(m);NativeCore.Need(g.Kind==o.Kind&&g.Parts.Count==count&&g.Hosts.Select(h=>h.Id).ToHashSet().SetEquals(original.Values.Select(v=>v.Guid))&&after.Count==before.Count+count&&before.All(q=>after.TryGetValue(q.Key,out var v)&&v==q.Value),"Неверный состав узла или изменена исходная модель");
                    int bolts=k is 0 or 1 or 6?4:0,anchors=k is 2 or 10?4:0,ribs=k is 2 or 5?2:0;
                    NativeCore.Need(g.Parts.Count(a=>a.Role=="Болтовой комплект")==bolts&&g.Parts.Count(a=>a.Role=="Анкерный комплект")==anchors&&g.Parts.Count(a=>a.Role.StartsWith("Ребро"))==ribs,"Неверная комплектация узла");
                    foreach(var part in g.Parts){var obj=m.GetObjects().GetByUniqueId(part.Id);NativeCore.Need(obj!=null&&obj.ObjectType==part.Type&&Bounds(obj.Id).Near(part.Box)&&part.Box.X>0&&part.Box.Y>0&&part.Box.Z>0,"Нет подтверждения геометрии детали: "+part.Role);}
                    // The actual principal plate dimensions must match requested parameters (not just the recorded geometry).
                    if(k!=3&&k!=5){var dims=new[]{o.Width,o.Height,o.Thickness}.OrderBy(a=>a).ToArray();foreach(var part in g.Parts.Where(a=>a.Role.Contains("пластина",StringComparison.OrdinalIgnoreCase)||a.Role.Contains("заглушка",StringComparison.OrdinalIgnoreCase))){var sizes=new[]{part.Box.X,part.Box.Y,part.Box.Z}.OrderBy(a=>a).ToArray();NativeCore.Need(sizes.Zip(dims,(a,b)=>Math.Abs(a-b)<=.5).All(a=>a),"Размеры главной пластины не совпадают с запросом");}}
                    File.WriteAllText(Path.Combine(output,"typical-"+i.ToString("D2")+".json"),JsonSerializer.Serialize(g,new JsonSerializerOptions{WriteIndented=true}));record("library","Контроль результата",label,"PASS_ACTION",$"{count} деталей; болты {bolts}; анкеры {anchors}; рёбра {ribs}; исходные GUID и параметры; фактическая сетка");select(ids);Run("Создать узел","Повторная вставка в занятую зону","REFUSAL");
                }else record("library","Контроль результата",label,"NOT_RUN","Создание не подтверждено");
                foreach(var kv in original){var obj=Get(kv.Key);if(obj.UniqueId!=kv.Value.Guid||!Bounds(kv.Key).Near(kv.Value.Box)||Math.Abs(NativeCore.Volume(obj)-kv.Value.Volume)>1e-9)throw new NativeCore.RollbackFailure("Изменена исходная конструкция при UI-проверке",new InvalidOperationException(label));}
            });
        }
        File.WriteAllText(Path.Combine(output,"typical-matrix-plan.json"),JsonSerializer.Serialize(expected,new JsonSerializerOptions{WriteIndented=true}));
    }
    private void AuditCustomMatrix(UiFixtures f,string output,Func<string,FrameworkElement> page,Action<int[]> select,Func<string,string,string,int?,HashSet<Guid>?,bool> click,Action<string,Action> stage,Action<string,string,string,string,string> record){
        var p=native.Project();var core=new ModelNodesCore(app,fasteners);var model=p.Model;var recipes=new List<(ModelNodesCore.CustomRecipe Recipe,int Host)>();
        var d=ModelNodesCore.DefaultPart();string tag=NativeCore.Tag()+"-UI-CUSTOM";
        stage("custom / подготовка стилей",()=>{
            int id=NativeCore.Style(p,p.PlateStyles,EntityTypes.PlateStyle,NativeCore.Rectangle,tag,NativeCore.ShapeValues(NativeCore.Rectangle,100,100));
            var template=fasteners.Templates().Single(t=>t.Key==FastenerCore.Files[1]);
            var element=p.ElementStyles.GetIds().Cast<int>().Select(a=>p.ElementStyles.GetById(a)).FirstOrDefault(a=>a.Name.Contains("plate_4holes",StringComparison.OrdinalIgnoreCase));
            for(int i=0;i<ModelNodesCore.PartKinds.Length;i++){
                if(i==6&&element==null){record("custom","Создать мой узел",ModelNodesCore.PartKinds[i],"NOT_RUN","Нет контрольного STEP-стиля");continue;}
                var part=d with{Kind=ModelNodesCore.PartKinds[i],Name=ModelNodesCore.PartKinds[i],Style=i==4?p.PlateStyles.GetById(id).UniqueId:i==6?element!.UniqueId:Guid.Empty,Template=i==5?template.Key:"",Values=i==5?FastenerCore.Defaults(template):new Dictionary<string,string>(),Width=i is 1 or 2?180:100,Height=i is 1 or 2?150:100,Bevel=i==2?60:20};
                recipes.Add((new ModelNodesCore.CustomRecipe("Матрица · "+part.Kind,ModelNodesCore.Anchors[0],new(){part},false),0));
            }
        });
        for(int i=1;i<ModelNodesCore.Anchors.Length;i++){var part=d with{Name="Пластина с привязкой",Y=800};recipes.Add((new ModelNodesCore.CustomRecipe("Матрица · "+ModelNodesCore.Anchors[i],ModelNodesCore.Anchors[i],new(){part},false),i<=2?f.Column:f.BeamA));}
        recipes.AddRange(ModelNodesCore.StarterRecipes().Select(r=>(r,0)));
        for(int n=0;n<recipes.Count;n++){
            var entry=recipes[n];int index=n;string label=entry.Recipe.Name;
            stage("custom-matrix / "+label,()=>{
                var root=page("custom");var grid=Elements<DataGrid>(root).First();var path=Elements<TextBox>(root).Single(t=>t.Name=="KmdCustomPath");
                bool Run(string cmd,string scenario,string expected="SUCCESS",int delta=0)=>click(cmd,label+" | "+scenario,expected,delta,null);
                Run("Выйти из редактирования / новый шаблон","Новый шаблон");
                x.Text=N(f.X+(index%8)*4000);y.Text=N(f.Y+21500+(index/8)*2500);z.Text="0";direction.SelectedIndex=0;
                if(label.StartsWith("Заготовка")){var starter=Elements<ComboBox>(root).Single(c=>c.Name=="KmdCustomStarter");starter.SelectedItem=starter.Items.Cast<object>().OfType<ModelNodesCore.CustomRecipe>().Single(r=>r.Name==label);NativeCore.Need(Run("Загрузить заготовку","Выбор из библиотеки"),"Заготовка не загружена");}
                else{string file=Path.Combine(output,"custom-fixtures","recipe-"+index+".node.json");ModelNodesCore.SaveCustom(file,entry.Recipe);path.Text=file;NativeCore.Need(Run("Загрузить JSON","Пользовательский шаблон"),"Шаблон не загружен");}
                NativeCore.Need(grid.Items.Cast<object>().OfType<ModelNodesCore.CustomPart>().Count()==entry.Recipe.Parts.Count,"Состав загруженного шаблона не совпал");
                grid.SelectedIndex=0;Run("Редактировать выбранную","Редактор компонента");Run("Заменить строку","Применение параметров");
                if(entry.Host!=0){select(Array.Empty<int>());Run("Создать мой узел","Нет объекта привязки","REFUSAL");select(new[]{entry.Host});}else select(Array.Empty<int>());
                var before=core.Inventory().Select(r=>r.Id).ToHashSet();Run("Предпросмотр","Корректный шаблон");
                if(Run("Создать мой узел","Фактическая вставка",delta:entry.Recipe.Parts.Count)){
                    var row=core.Inventory().Single(r=>!before.Contains(r.Id));var g=core.GetGroup(row.Id);NativeCore.Need(row.Status=="OK"&&g.Recipe!=null&&g.Parts.Count==entry.Recipe.Parts.Count&&g.Parts.All(q=>q.Box.X>0&&q.Box.Y>0&&q.Box.Z>0&&model.GetObjects().GetByUniqueId(q.Id)!=null),"Не подтверждён состав/геометрия пользовательского узла");
                    NativeCore.Need(g.Hosts.Count==(entry.Host==0?0:1)&&(entry.Host==0||g.Hosts[0].Id==model.GetObjects().GetById(entry.Host).UniqueId),"Неверная привязка");
                    File.WriteAllText(Path.Combine(output,"custom-"+index+".json"),JsonSerializer.Serialize(g));record("custom","Контроль результата",label,"PASS_ACTION","Подтверждены состав, GUID, геометрия и привязка");
                    Run("Создать мой узел","Повтор в той же точке","REFUSAL");
                }else record("custom","Контроль результата",label,"NOT_RUN","Создание не подтверждено");
            });
        }
    }
    private void AuditFastenerMatrix(UiFixtures f,string output,Func<string,string,string,int?,HashSet<Guid>?,bool> click,Action<string,Action> stage,Action<string,string,string,string,string> record){
        var root=(FrameworkElement)pageHost.Content;var chooser=Elements<ComboBox>(root).Single(c=>c.Name=="KmdFastenerTemplate");var p=native.Project();var m=p.Model;int index=0;
        foreach(var template in chooser.Items.Cast<object>().OfType<FastenerCore.Template>().ToArray()){
            var diam=template.Fields.FirstOrDefault(q=>q.Key=="Dimensions.Diameter");var cases=diam==null?new[]{""}:diam.Options;
            foreach(string size in cases){int i=index++;string label=template.Name+(size.Length==0?"":" / "+size);stage("fastener-matrix / "+label,()=>{
                chooser.SelectedItem=template;var vals=FastenerCore.Defaults(template);if(diam!=null)vals[diam.Key]=size;
                void Fill(){foreach(var field in template.Fields){var control=Elements<FrameworkElement>(root).Single(a=>Equals(a.Tag,field.Key));switch(control){case TextBox t:t.Text=vals[field.Key];break;case ComboBox c:c.SelectedItem=vals[field.Key];break;case CheckBox b:b.IsChecked=bool.Parse(vals[field.Key]);break;default:throw new InvalidOperationException("Неизвестный редактор параметра "+field.Key);}}}
                Fill();x.Text=N(f.X+(i%10)*2000);y.Text=N(f.Y+27000+(i/10)*2000);z.Text="0";direction.SelectedIndex=0;
                var numeric=template.Fields.FirstOrDefault(q=>q.Type!="UserEnum"&&q.Type!="Boolean");if(numeric!=null){Elements<TextBox>(root).Single(a=>Equals(a.Tag,numeric.Key)).Text="-1";click("Проверить параметры",label+" / вне диапазона","REFUSAL",0,null);click("Создать STDL-компонент",label+" / вне диапазона","REFUSAL",0,null);Fill();}else if(diam!=null){Elements<ComboBox>(root).Single(a=>Equals(a.Tag,diam.Key)).SelectedIndex=-1;click("Проверить параметры",label+" / нет диаметра","REFUSAL",0,null);click("Создать STDL-компонент",label+" / нет диаметра","REFUSAL",0,null);Fill();}
                click("Проверить параметры",label+" / расчёт","SUCCESS",0,null);var before=NativeCore.Snapshot(m);
                if(click("Создать STDL-компонент",label+" / вставка","SUCCESS",1,null)){
                    var item=fasteners.ModelStdl().Single(a=>!before.ContainsKey(a.Guid));NativeCore.Need(item.Template==template.Key,"Создан другой шаблон");var actual=fasteners.ReadStyle(template,item.StyleId);var normalized=FastenerCore.Normalize(template,vals);var readback=FastenerCore.Normalize(template,actual);NativeCore.Need(normalized.All(kv=>readback.TryGetValue(kv.Key,out var v)&&v==kv.Value),"Прочитанные параметры не совпадают");var bounds=ConnectionCore.MeshBounds(p,item.Id);NativeCore.Need(bounds.X>0&&bounds.Y>0&&bounds.Z>0,"Нет геометрии STDL");File.WriteAllText(Path.Combine(output,"fastener-"+i+".json"),JsonSerializer.Serialize(new{item,Requested=normalized,Actual=readback,Bounds=bounds}));record("fasteners","Контроль результата",label,"PASS_ACTION","GUID, категория, параметры стиля и непустая геометрия");
                }else record("fasteners","Контроль результата",label,"NOT_RUN","Вставка не подтверждена");
            });}
            if(template.Key==FastenerCore.Files[3]||template.Key==FastenerCore.Files[4]){
                int flags=template.Key==FastenerCore.Files[3]?3:2;
                for(int bits=0;bits<(1<<flags);bits++)for(int nuts=0;nuts<=2;nuts++){
                    int mask=bits,nc=nuts;string label=template.Name+" / M24 / комплектация "+mask+" / гаек "+nc;
                    stage("fastener-config / "+label,()=>{chooser.SelectedItem=template;var vals=FastenerCore.Defaults(template);vals["Dimensions.Diameter"]="M24";vals["Components.NutCount"]=nc.ToString(System.Globalization.CultureInfo.InvariantCulture);string[] keys=template.Key==FastenerCore.Files[3]?new[]{"Components.Head","Components.HeadWasher","Components.NutWasher"}:new[]{"Components.Washer","Components.Plate"};for(int bit=0;bit<keys.Length;bit++)vals[keys[bit]]=((mask&(1<<bit))!=0).ToString();foreach(var field in template.Fields){var control=Elements<FrameworkElement>(root).Single(a=>Equals(a.Tag,field.Key));switch(control){case TextBox t:t.Text=vals[field.Key];break;case ComboBox c:c.SelectedItem=vals[field.Key];break;case CheckBox b:b.IsChecked=bool.Parse(vals[field.Key]);break;}}var expected=FastenerCore.Calculate(template,vals);if(click("Проверить параметры",label,"SUCCESS",0,null))record("fasteners","Расчёт комплектации",label,"PASS_ACTION",$"Расчёт: {expected.Pieces.Sum(a=>a.Count)} компонентов; объём {expected.VolumeMm3:R} мм³. Не тест вставки всех комбинаций.");});
                }
            }
        }
    }
    private static bool AuditFileCommand(string label)=>label is "Сохранить список" or "Сохранить параметры" or "Сохранить мой узел" or "Сохранить отчёт JSON" or "В библиотеку JSON" or "Сохранить CSV" or "Сохранить XLSX" or "Создать IFC mapping для всей модели" or "Ведомость расчётной массы STDL" or "Экспортировать модель IFC4 с крепежом";
    private static string VerifyAuditFiles(string label,string[] files){
        string ext=label switch{"Сохранить CSV" or "Ведомость расчётной массы STDL"=>".csv","Сохранить XLSX"=>".xlsx","Экспортировать модель IFC4 с крепежом"=>".ifc",_=>".json"};
        var matched=files.Where(f=>Path.GetExtension(f).Equals(ext,StringComparison.OrdinalIgnoreCase)).ToArray();
        // Candidate list is JSON in the current implementation; accept CSV only if the command explicitly produced it.
        if(label=="Сохранить список"&&matched.Length==0)matched=files.Where(f=>Path.GetExtension(f).Equals(".csv",StringComparison.OrdinalIgnoreCase)).ToArray();
        NativeCore.Need(matched.Length>0,"Команда не создала ожидаемый файл: "+ext);
        foreach(var file in matched){NativeCore.Need(new FileInfo(file).Length>0,"Пустой файл "+file);switch(Path.GetExtension(file).ToLowerInvariant()){
            case ".json":using(var doc=JsonDocument.Parse(File.ReadAllText(file)))NativeCore.Need(doc.RootElement.ValueKind is JsonValueKind.Object or JsonValueKind.Array,"Некорректный JSON");break;
            case ".xlsx":using(var zip=System.IO.Compression.ZipFile.OpenRead(file)){var sheet=zip.GetEntry("xl/worksheets/sheet1.xml")??throw new InvalidOperationException("В XLSX отсутствует лист");using var s=sheet.Open();var xml=System.Xml.Linq.XDocument.Load(s);NativeCore.Need(xml.Descendants().Count(e=>e.Name.LocalName=="row")>=2,"В XLSX нет строк данных");}break;
            case ".csv":NativeCore.Need(File.ReadLines(file).Count(s=>!string.IsNullOrWhiteSpace(s))>=2,"В CSV нет строк данных");break;
            case ".ifc":NativeCore.Need(File.ReadLines(file).First().TrimStart('\uFEFF').StartsWith("ISO-10303-21;"),"Нет заголовка IFC");break;
        }}return "Файлы: "+string.Join(", ",matched.Select(f=>Path.GetFileName(f)+" ("+new FileInfo(f).Length+" байт)"));
    }
    private void WriteCommandCoverage(string output,List<UiCheck> checks){
        string Q(string v)=>"\""+v.Replace("\"","\"\"").Replace("\r"," ").Replace("\n"," ")+"\"";
        var inventory=pageCache.SelectMany(kv=>Elements<WButton>(kv.Value).Select(b=>(Page:kv.Key,Command:b.Content?.ToString()??"Кнопка"))).Concat(checks.Where(c=>c.Command!="Подготовка"&&c.Command!="Навигация").Select(c=>(c.Page,c.Command))).Distinct().OrderBy(c=>c.Page).ThenBy(c=>c.Command).ToArray();
        var rows=new List<string>{"Раздел;Команда;Успешных действий;Отказов;Блокировок;Отмен;Проверок запроса к Windows;Ошибок;Не выполнено;Статус"};
        foreach(var item in inventory){var r=checks.Where(c=>c.Page==item.Page&&c.Command==item.Command).ToArray();int a=r.Count(c=>c.Status=="PASS_ACTION"),f=r.Count(c=>c.Status=="FAIL"),g=r.Count(c=>c.Status=="NOT_RUN"),b=r.Count(c=>c.Status=="PASS_REFUSAL"),d=r.Count(c=>c.Status=="PASS_GUARD"),cancel=r.Count(c=>c.Status=="PASS_CANCEL"),request=r.Count(c=>c.Status=="PASS_REQUEST");string status=f>0?"FAIL":g>0?"GAP":a==0?request>0?"REQUEST_ONLY":"NO_POSITIVE":"ACTION_TESTED";rows.Add(string.Join(";",new[]{Q(item.Page),Q(item.Command),a.ToString(),b.ToString(),d.ToString(),cancel.ToString(),request.ToString(),f.ToString(),g.ToString(),status}));}
        File.WriteAllLines(Path.Combine(output,"command-coverage.csv"),rows,new UTF8Encoding(true));
    }
}
