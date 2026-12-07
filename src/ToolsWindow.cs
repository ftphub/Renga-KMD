using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using System.Globalization;
using Microsoft.Win32;

namespace RengaKMD.Lab;
internal sealed class ToolsWindow : Window
{
    private readonly NativeCore core;
    private readonly Renga.IApplication app;
    private readonly string? auditLibrary;
    private string auditOutcome="NOT_RUN";
    private readonly List<System.Windows.Controls.Button> commandButtons=new();
    private TabControl? auditTabs;
    private readonly string library;
    private readonly string fixtures;
    private readonly TextBox output=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=95};
    private readonly ComboBox shapes=new(){ItemsSource=new[]{"Прямоугольник","Эллипс / круг","Фасонка с одним скосом","Шайба (круглая при наличии профиля)"},SelectedIndex=0,MinWidth=200};
    private readonly TextBox width=Field("400"),height=Field("400"),thickness=Field("20"),bevel=Field("75"),x=Field("10000"),y=Field("10000"),z=Field("0");
    private readonly TextBox stepW=Field(""),stepH=Field(""),stepD=Field("");
    private readonly ListBox items=new(){DisplayMemberPath="Name",MinHeight=140,MaxHeight=220};

    internal ToolsWindow(Renga.IApplication app,string pluginFolder,string? auditLibrary=null)
    {
        this.app=app;this.auditLibrary=auditLibrary;core=new NativeCore(app);fixtures=Path.Combine(pluginFolder,"Fixtures");if(!Directory.Exists(fixtures))fixtures=Path.Combine(AppContext.BaseDirectory,"Fixtures");
        library=auditLibrary??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RengaKMD.Lab","Library");Directory.CreateDirectory(library);
        Title="Renga KMD · Native Metal Core 1.0.3 / библиотека";Width=700;Height=690;MaxHeight=SystemParameters.WorkArea.Height;MinWidth=550;MinHeight=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(14)};Content=root;var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="КМД · Инструменты моделирования",FontSize=22,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="Координаты вставки в модели здания, мм (глобальные). Проверьте свободное место.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)});
        var xyz=new WrapPanel();xyz.Children.Add(Label("X",x));xyz.Children.Add(Label("Y",y));xyz.Children.Add(Label("Z",z));top.Children.Add(xyz);
        var tabs=new TabControl{Margin=new Thickness(0,8,0,8)};auditTabs=tabs;top.Children.Add(tabs);
        var native=new StackPanel{Margin=new Thickness(10)};tabs.Items.Add(new TabItem{Header="Штатные детали",Content=new ScrollViewer{Content=native,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});native.Children.Add(shapes);
        var dims=new WrapPanel{Margin=new Thickness(0,8,0,5)};dims.Children.Add(Label("Ширина",width));dims.Children.Add(Label("Длина",height));dims.Children.Add(Label("Толщина",thickness));dims.Children.Add(Label("Скос / отв.",bevel));native.Children.Add(dims);
        native.Children.Add(Button("Создать штатную пластину",()=>{var shape=shapes.SelectedIndex switch{1=>NativeCore.Ellipse,2=>NativeCore.Gusset,3=>core.PreferredWasher(),_=>NativeCore.Rectangle};return core.CreatePlate(shape,Number(width,true),Number(height,true),Number(thickness,true),(shape==NativeCore.Gusset||shape==NativeCore.Washer||shape==NativeCore.RoundWasher)?Number(bevel,true):0,Position());}));
        var existing=new ComboBox{MinWidth=200,Margin=new Thickness(0,5,0,2)};
        native.Children.Add(new TextBlock{Text="Готовые стили пластин текущего проекта (резерв без STEP):",TextWrapping=TextWrapping.Wrap});native.Children.Add(existing);
        var readyBar=new WrapPanel();readyBar.Children.Add(Button("Обновить стили",()=>{existing.ItemsSource=core.PlateChoices();existing.SelectedIndex=existing.Items.Count>0?0:-1;return $"Стилей: {existing.Items.Count}";}));readyBar.Children.Add(Button("Вставить по готовому стилю",()=>{if(existing.SelectedItem is not NativeCore.PlateChoice c)throw new InvalidOperationException("Обновите список и выберите стиль.");return core.CreatePlateFromStyle(c,Number(thickness,true),Position());}));native.Children.Add(readyBar);
        native.Children.Add(new TextBlock{Text="Нативная сборка: опорная пластина, двутавровая колонна и две фасонки. Без отверстий, анкеров и расчёта прочности.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,4)});
        native.Children.Add(Button("Создать демонстрационную базу колонны",()=>core.DemoBase(Position())));
        var lib=new StackPanel{Margin=new Thickness(10)};tabs.Items.Add(new TabItem{Header="STEP / STP библиотека",Content=lib});lib.Children.Add(new TextBlock{Text="Пользовательские файлы хранятся отдельно от плагина. Импорт создаёт стиль элемента и экземпляр; не штатную пластину. Для контрольных габаритов заполните Ш/В/Г. Для своих файлов можно оставить все три поля пустыми и проверить форму после вставки.",TextWrapping=TextWrapping.Wrap});
        lib.Children.Add(items);var bar=new WrapPanel();bar.Children.Add(Button("Добавить STEP/STP",AddFiles));bar.Children.Add(Button("Обновить",()=>{Refresh();return "Каталог обновлён.";}));bar.Children.Add(Button("Открыть папку",()=>{if(auditLibrary==null)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(library){UseShellExecute=true});else NativeCore.Need(Directory.Exists(library),"Нет каталога библиотеки");return library;}));lib.Children.Add(bar);
        var dim2=new WrapPanel();dim2.Children.Add(Label("Ширина",stepW));dim2.Children.Add(Label("Высота",stepH));dim2.Children.Add(Label("Глубина",stepD));lib.Children.Add(dim2);
        items.SelectionChanged+=(_,_)=>{stepW.Text=stepH.Text=stepD.Text="";if(items.SelectedItem is not LibraryStore.Entry e||!e.BuiltIn)return;var vals=Path.GetFileNameWithoutExtension(e.Path) switch{"plate_4holes"=>new[]{"400","20","400"},"plate_rect_hole"=>new[]{"300","16","250"},"bolt_M24_simplified"=>new[]{"41.569219","95","36"},"nut_M24_simplified"=>new[]{"41.569219","19","36"},"washer_M24_simplified"=>new[]{"44","4","44"},"anchor_M24_simplified"=>new[]{"24","250","24"},"gusset"=>new[]{"180","10","150"},"weld_surrogate"=>new[]{"120","6","6"},_=>null};if(vals!=null){stepW.Text=vals[0];stepH.Text=vals[1];stepD.Text=vals[2];}};
        lib.Children.Add(Button("Вставить выбранный элемент",()=>{if(items.SelectedItem is not LibraryStore.Entry e)throw new InvalidOperationException("Выберите файл.");bool empty=string.IsNullOrWhiteSpace(stepW.Text)&&string.IsNullOrWhiteSpace(stepH.Text)&&string.IsNullOrWhiteSpace(stepD.Text);if(empty){if(MessageBox.Show(this,"Габариты не заданы. При ошибке импорта Renga может подставить модель по умолчанию. Вставить с обязательной визуальной проверкой?","STEP",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return "Отменено";return core.InsertStep(e.Path,Position(),0,0,0);}return core.InsertStep(e.Path,Position(),Number(stepW,true),Number(stepH,true),Number(stepD,true));}));
        root.Children.Add(output);output.Text="Готов к работе. Размеры демонстрационные; проект не сохраняется автоматически. Для испытаний используйте копию проекта.";Refresh();
    }
    private static TextBox Field(string text)=>new(){Text=text,Width=82,Margin=new Thickness(4)};
    private static StackPanel Label(string text,TextBox input){var p=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(2)};p.Children.Add(new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center});p.Children.Add(input);return p;}
    private static double Number(TextBox input,bool positive=false){var v=input.Text.Trim().Replace(',','.');if(!double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)||!double.IsFinite(n)||Math.Abs(n)>100000000||(positive&&n<=0))throw new InvalidOperationException("Проверьте числовое значение: "+input.Text);return n;}
    private Renga.Placement3D Position()=>NativeCore.At(Number(x),Number(y),Number(z));
    private Button Button(string name,Func<string> cmd){var b=new Button{Content=name,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,4,6,4),HorizontalAlignment=HorizontalAlignment.Left};commandButtons.Add(b);b.Click+=(_,_)=>{b.IsEnabled=false;try{output.Text=cmd();auditOutcome=output.Text.StartsWith("Отменено")?"CANCEL":"SUCCESS";}catch(Exception ex){bool refusal=ex is InvalidOperationException&&(ex.Message.StartsWith("Выберите")||ex.Message.StartsWith("Обновите список")||ex.Message.StartsWith("Проверьте числовое")||ex.Message.StartsWith("Нет совместимого профиля"));auditOutcome=refusal?"REFUSAL":"ERROR";if(!refusal)Plugin.Log(ex);output.Text=refusal?"Проверьте условия: "+ex.Message:ex.ToString();}finally{b.IsEnabled=true;}};return b;}
    private void Refresh()=>items.ItemsSource=LibraryStore.List(fixtures,library);
    private string AddFiles(){if(auditLibrary!=null){string file=Directory.GetFiles(fixtures,"*.step").OrderBy(a=>a).First();int count=LibraryStore.Add(library,new[]{file});Refresh();return $"Добавлено файлов: {count}. Каталог: {library}";}var d=new OpenFileDialog{Filter="STEP / STP|*.step;*.stp",Multiselect=true};if(d.ShowDialog(this)!=true)return "Отменено";int n=LibraryStore.Add(library,d.FileNames);Refresh();return $"Добавлено файлов: {n}. Каталог: {library}";}
    internal List<BetaWindow.UiCheck> Audit(double ox,double oy){NativeCore.Need(auditLibrary!=null,"Только изолированная библиотека теста");var report=new List<BetaWindow.UiCheck>();var model=app.Project.Model;void Pos(double dx){x.Text=(ox+dx).ToString("R",CultureInfo.InvariantCulture);y.Text=oy.ToString("R",CultureInfo.InvariantCulture);z.Text="0";}
        void Click(string name,string scenario,string expected="SUCCESS",int count=0){var b=commandButtons.Single(a=>Equals(a.Content,name));var before=NativeCore.Snapshot(model);auditOutcome="NOT_RUN";b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,b));var after=NativeCore.Snapshot(model);bool intact=before.All(a=>after.TryGetValue(a.Key,out var v)&&v==a.Value);bool ok=auditOutcome==(expected=="REQUEST"?"SUCCESS":expected)&&after.Count-before.Count==count&&intact&&(expected!="REQUEST"||Directory.Exists(output.Text));report.Add(new("STEP / STP",name,scenario,ok?(expected=="REFUSAL"?"PASS_REFUSAL":expected=="REQUEST"?"PASS_REQUEST":"PASS_ACTION"):"FAIL",output.Text,after.Count-before.Count));if(!intact||output.Text.Contains("RollbackFailure"))throw new NativeCore.RollbackFailure("Нарушена целостность состава при проверке ToolsWindow",new InvalidOperationException(output.Text));}
        Pos(0);Click("Создать штатную пластину","Прямоугольник","SUCCESS",1);Click("Обновить стили","Список стилей");Pos(1000);Click("Вставить по готовому стилю","Первый стиль проекта","SUCCESS",1);Pos(2000);Click("Создать демонстрационную базу колонны","Штатная сборка","SUCCESS",1);
        if(auditTabs!=null)auditTabs.SelectedIndex=1;items.SelectedIndex=-1;Click("Вставить выбранный элемент","Нет файла","REFUSAL");Click("Добавить STEP/STP","Копирование штатного примера в изолированную библиотеку");Click("Обновить","Список файлов");var fixture=items.Items.Cast<object>().OfType<LibraryStore.Entry>().First(a=>a.BuiltIn&&Path.GetFileNameWithoutExtension(a.Path)=="plate_4holes");items.SelectedItem=fixture;Pos(4000);Click("Вставить выбранный элемент","STEP пластина с четырьмя отверстиями","SUCCESS",1);Click("Открыть папку","Проверка пути запроса Explorer","REQUEST");return report;
    }
}
