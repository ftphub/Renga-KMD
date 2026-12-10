using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using Microsoft.Win32;

namespace RengaKMD.Lab;
internal sealed class LabWindow : Window
{
    private readonly Diagnostics diag;
    private readonly Renga.IApplication app;
    private readonly string pluginFolder;
    private readonly string? auditPath;
    private UnifiedDiagnostics.Report? lastReport;
    private bool running;
    private readonly CheckBox includeIfc=new(){Content="Включить IFC всей тестовой модели в ZIP",IsChecked=true,Margin=new Thickness(0,4,0,0)};
    private ToolsWindow? tools;
    private readonly TextBox output = new() { IsReadOnly=true, FontFamily=new FontFamily("Consolas"), FontSize=13, AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Auto };
    private readonly TextBlock status=new(){Text="Готов к работе",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};
    private readonly WrapPanel buttons=new();
    private readonly TextBox zoneX=new(){Text="10000",Width=74,Margin=new Thickness(5,0,4,0)},zoneY=new(){Text="10000",Width=74,Margin=new Thickness(5,0,4,0)};
    private readonly TextBox skipBox=new(){Width=130,Margin=new Thickness(5,0,0,0),ToolTip="Номера тестов через запятую, только при повторном запуске после сбоя"};
    public LabWindow(Renga.IApplication app,string pluginFolder,string? auditPath=null)
    {
        this.app=app;this.pluginFolder=pluginFolder;this.auditPath=auditPath;
        diag=new Diagnostics(app);Title="Renga KMD · 1.5.0 PRE-RELEASE / AUTO TEST";Width=980;Height=690;MinWidth=650;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(16)};Content=root;
        var header=new StackPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        header.Children.Add(new TextBlock{Text="Renga KMD / Native Metal Core",FontSize=24,FontWeight=FontWeights.SemiBold});
        header.Children.Add(new TextBlock{Text="9.4 · API 2.51 · Штатные детали · STEP-библиотека · Диагностика",Margin=new Thickness(0,4,0,10),TextWrapping=TextWrapping.Wrap});
        header.Children.Add(buttons);
        try{Icon=new System.Windows.Media.Imaging.BitmapImage(new Uri(Path.Combine(pluginFolder,"Assets","kmd.png"),UriKind.Absolute));}catch(Exception ex){Plugin.Log(ex);}
        Add("Детали и STEP-библиотека",()=>{if(tools!=null){tools.Activate();return;}tools=new ToolsWindow(app,pluginFolder,auditPath==null?null:Path.Combine(auditPath,"diagnostic-library")){Owner=this};tools.Closed+=(_,_)=>tools=null;tools.Show();});
        Add("ТЕСТ — все функции",RunFull,true);
        Add("Основной модуль (253)",()=>RunUnified(UnifiedDiagnostics.Mode.Core));
        Add("Чертежи и спецификации",()=>RunUnified(UnifiedDiagnostics.Mode.Drawing));
        Add("STDL: 104 DEFAULT",()=>RunUnified(UnifiedDiagnostics.Mode.StdlDefault));
        Add("STDL: все UserEnum",()=>RunUnified(UnifiedDiagnostics.Mode.StdlEnum));
        Add("STDL: выборочные границы",()=>RunUnified(UnifiedDiagnostics.Mode.StdlBounds));
        Add("Галерея 9 узлов",()=>RunUnified(UnifiedDiagnostics.Mode.Gallery));
        Add("IFC: аудит всей модели",()=>RunUnified(UnifiedDiagnostics.Mode.Ifc));
        Add("Состав модели",()=>Run(diag.Inventory));
        Add("Выбранные объекты",()=>Run(diag.Selection));
        Add("Аудит штатных объектов чертежей (TXT)",()=>Run(()=>{var text=diag.DrawingInventory();var dir=Path.Combine(UnifiedDiagnostics.Root,"Drawing-API");Directory.CreateDirectory(dir);var path=Path.Combine(dir,NativeCore.Tag()+"-drawing-api.txt");File.WriteAllText(path,text,new System.Text.UTF8Encoding(true));return "Отчёт: "+path+"\n\n"+text;}));
        Add("Тест пластины",()=>{if(auditPath!=null||MessageBox.Show(this,"Будет создана штатная пластина в указанных координатах зоны теста. Продолжить?","Тест API",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)Run(()=>diag.TestPlateAt(NativeCore.At(Coordinate(zoneX.Text),Coordinate(zoneY.Text),0)));});
        Add("Сохранить TXT",()=>{var d=new SaveFileDialog{FileName="KMD-Lab-report.txt",Filter="Текстовый отчёт|*.txt"};if(auditPath!=null){Directory.CreateDirectory(auditPath);File.WriteAllText(Path.Combine(auditPath,"diagnostic.txt"),output.Text,new System.Text.UTF8Encoding(true));}else if(d.ShowDialog(this)==true)File.WriteAllText(d.FileName,output.Text,new System.Text.UTF8Encoding(true));});
        Add("ZIP полного отчёта",()=>{if(lastReport?.Zip is not string file||!File.Exists(file))throw new InvalidOperationException("Сначала запустите все тесты.");var d=new SaveFileDialog{FileName=Path.GetFileName(file),Filter="ZIP|*.zip"};if(d.ShowDialog(this)==true){File.Copy(file,d.FileName,true);status.Text="Сохранено: "+d.FileName;}});
        Add("Открыть каталог отчётов",()=>{var path=auditPath??UnifiedDiagnostics.Root;Directory.CreateDirectory(path);if(auditPath==null)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});else status.Text=path;});
        Add("ZIP незавершённого теста",()=>{if(auditPath!=null)throw new InvalidOperationException("Сначала запустите все тесты.");var file=UnifiedDiagnostics.RecoverLast();status.Text="Неполный ZIP: "+file;output.Text="Восстановлен архив незавершённого запуска: "+file+"\nПри краше приложите также аварийный отчёт Renga.";System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","/select,\""+file+"\""){UseShellExecute=true});});
        var recovery=new WrapPanel{Margin=new Thickness(0,5,0,0)};recovery.Children.Add(new TextBlock{Text="Пропустить номера тестов (необязательно):",VerticalAlignment=VerticalAlignment.Center});recovery.Children.Add(skipBox);header.Children.Add(recovery);
        var zone=new WrapPanel{Margin=new Thickness(0,4,0,0)};zone.Children.Add(new TextBlock{Text="Начало зоны полного теста (мм): X",VerticalAlignment=VerticalAlignment.Center});zone.Children.Add(zoneX);zone.Children.Add(new TextBlock{Text="Y",VerticalAlignment=VerticalAlignment.Center});zone.Children.Add(zoneY);header.Children.Add(zone);
        header.Children.Add(includeIfc);header.Children.Add(status);root.Children.Add(output);
        output.Text="ОБЩИЙ ТЕСТ работает в текущей локальной 3D-модели. Проверки недоступных рабочих функций выполняются только для диагностики API; создаваемые тестовые листы/спецификации не являются документацией. Не сохраняет, не закрывает и не переключает проект. Тестовые объекты и листы остаются в модели; для испытаний лучше использовать пустой проект. Зона автоматически сдвигается за существующую геометрию. Отсутствующие эталоны — SKIP. Один ZIP включает основной тест, STDL, галерею, чертежи, маркировку и IFC. Не переключайте проект во время теста. Проверьте ZIP перед передачей: в нём может быть геометрия всей модели. При краше нажмите ZIP незавершённого теста.";
        Closing+=(_,e)=>{if(running)e.Cancel=true;};
    }
    private void Add(string name,Action fn,bool primary=false)
    {var b=new Button{Content=name,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,7,5)};if(primary){b.FontWeight=FontWeights.SemiBold;b.Background=new SolidColorBrush(Color.FromRgb(37,83,129));b.Foreground=Brushes.White;}b.Click+=(_,_)=>{try{fn();}catch(Exception ex){bool refusal=BetaWindow.IsUserNotice(ex);if(!refusal)Plugin.Log(ex);status.Text=(refusal?"Проверьте условия: ":"Ошибка: ")+ex.Message;output.Text=refusal?ex.Message:ex.ToString();}};buttons.Children.Add(b);}
    private void Run(Func<string> fn){try{output.Text=fn();status.Text="Готово";}catch(Exception ex){bool refusal=BetaWindow.IsUserNotice(ex);if(!refusal)Plugin.Log(ex);status.Text=(refusal?"Проверьте условия: ":"Ошибка: ")+ex.Message;output.Text=refusal?ex.Message:ex.ToString();}}
    internal void RunFull()=>RunUnified(UnifiedDiagnostics.Mode.All);
    private void RunUnified(UnifiedDiagnostics.Mode mode)
    {
        if(running)throw new InvalidOperationException("Тест уже выполняется");
        if(auditPath!=null)throw new InvalidOperationException("Рекурсивный автотест не выполняется");
        double ox=Coordinate(zoneX.Text),oy=Coordinate(zoneY.Text);
        var skip=new HashSet<int>();foreach(var item in skipBox.Text.Split(new[]{',',';',' ','\t'},StringSplitOptions.RemoveEmptyEntries)){if(!int.TryParse(item,out int n)||n<1||n>FullLab.TestCount)throw new InvalidOperationException("Некорректный номер теста: "+item);skip.Add(n);}
        var note=mode==UnifiedDiagnostics.Mode.Ifc?"Экспортируется текущая модель. ":"Тест выполняется в текущем проекте; создаёт тестовые объекты, стили и листы, которые останутся в модели. Зона смещается за существующую геометрию. ";
        if(MessageBox.Show(this,note+"RNP не сохраняется автоматически. ZIP включает журналы, геометрию IFC (если выполняется экспорт) и параметры модели. Проверьте архив перед передачей. Начать?","Renga KMD · Диагностика",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        running=true;buttons.IsEnabled=false;skipBox.IsEnabled=false;zoneX.IsEnabled=false;zoneY.IsEnabled=false;includeIfc.IsEnabled=false;lastReport=null;
        try{lastReport=new UnifiedDiagnostics(app,pluginFolder).Run(mode,ox,oy,skip,includeIfc.IsChecked==true,name=>{status.Text="Выполнение: "+name;Dispatcher.Invoke(()=>{},System.Windows.Threading.DispatcherPriority.Render);});output.Text=lastReport.Summary+"\n\nПапка: "+lastReport.Directory+"\nZIP: "+(lastReport.Zip??"не сформирован");status.Text="Тест завершён. "+(lastReport.Zip??lastReport.Directory);if(lastReport.Zip is string zip)try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","/select,\""+zip+"\""){UseShellExecute=true});}catch(Exception ex){Plugin.Log(ex);}}
        finally{running=false;buttons.IsEnabled=true;skipBox.IsEnabled=true;zoneX.IsEnabled=true;zoneY.IsEnabled=true;includeIfc.IsEnabled=true;}
    }
    private static double Coordinate(string s){if(!double.TryParse(s.Trim().Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double n)||!double.IsFinite(n)||Math.Abs(n)>100000000)throw new InvalidOperationException("Некорректная координата зоны теста: "+s);return n;}

    internal List<BetaWindow.UiCheck> Audit(double ox,double oy){NativeCore.Need(auditPath!=null,"Только диагностический тестовый режим");var model=app.Project.Model;var checks=new List<BetaWindow.UiCheck>();zoneX.Text=ox.ToString("R",System.Globalization.CultureInfo.InvariantCulture);zoneY.Text=oy.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        void Click(string name,string expected,int delta=0){var b=buttons.Children.OfType<System.Windows.Controls.Button>().Single(a=>Equals(a.Content,name));var before=NativeCore.Snapshot(model);status.Text="Готов к работе";b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,b));var after=NativeCore.Snapshot(model);var actual=status.Text.StartsWith("Ошибка:")?"ERROR":status.Text.StartsWith("Проверьте условия:")?"REFUSAL":"SUCCESS";bool preserved=before.All(a=>after.TryGetValue(a.Key,out var value)&&value==a.Value);bool ok=actual==(expected=="REQUEST"?"SUCCESS":expected)&&after.Count-before.Count==delta&&preserved&&(expected!="REQUEST"||Directory.Exists(status.Text));if(name=="Сохранить TXT")ok&=File.Exists(Path.Combine(auditPath!,"diagnostic.txt"));checks.Add(new("Диагностика",name,"Встроенный обработчик",ok?(expected=="REFUSAL"?"PASS_REFUSAL":expected=="REQUEST"?"PASS_REQUEST":"PASS_ACTION"):"FAIL",status.Text,after.Count-before.Count));if(!preserved||output.Text.Contains("RollbackFailure"))throw new NativeCore.RollbackFailure("Нарушена целостность состава при диагностике",new InvalidOperationException(output.Text));}
        Click("Состав модели","SUCCESS");Click("Выбранные объекты","SUCCESS");Click("Тест пластины","SUCCESS",1);Click("Сохранить TXT","SUCCESS");Click("Детали и STEP-библиотека","SUCCESS");foreach(Window w in OwnedWindows.Cast<Window>().ToArray())w.Close();Click("ZIP полного отчёта","REFUSAL");checks.Add(new("Диагностика","ZIP полного отчёта","Сохранение после завершения","NOT_RUN","Основной полный ZIP создаётся автоматически в конце; ручной файловый диалог не подменяется"));checks.Add(new("Диагностика","ТЕСТ — все функции","Повторный запуск","NOT_RUN","Рекурсивный автотест не выполняется"));Click("Открыть каталог отчётов","REQUEST");return checks;
    }
}
