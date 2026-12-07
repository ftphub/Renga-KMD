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
    private FullLab? full;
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
        diag=new Diagnostics(app);Title="Renga KMD · 1.0.3 RC / AUTO TEST";Width=980;Height=690;MinWidth=650;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(16)};Content=root;
        var header=new StackPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        header.Children.Add(new TextBlock{Text="Renga KMD / Native Metal Core",FontSize=24,FontWeight=FontWeights.SemiBold});
        header.Children.Add(new TextBlock{Text="9.4 · API 2.51 · Штатные детали · STEP-библиотека · Диагностика",Margin=new Thickness(0,4,0,10),TextWrapping=TextWrapping.Wrap});
        header.Children.Add(buttons);
        try{Icon=new System.Windows.Media.Imaging.BitmapImage(new Uri(Path.Combine(pluginFolder,"Assets","kmd.png"),UriKind.Absolute));}catch(Exception ex){Plugin.Log(ex);}
        Add("Детали и STEP-библиотека",()=>{if(tools!=null){tools.Activate();return;}tools=new ToolsWindow(app,pluginFolder,auditPath==null?null:Path.Combine(auditPath,"diagnostic-library")){Owner=this};tools.Closed+=(_,_)=>tools=null;tools.Show();},true);
        Add("Проверить всё",RunFull,true);
        Add("Состав модели",()=>Run(diag.Inventory));
        Add("Выбранные объекты",()=>Run(diag.Selection));
        Add("Тест пластины",()=>{if(auditPath!=null||MessageBox.Show(this,"Будет создана штатная пластина в указанных координатах зоны теста. Продолжить?","Тест API",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)Run(()=>diag.TestPlateAt(NativeCore.At(Coordinate(zoneX.Text),Coordinate(zoneY.Text),0)));});
        Add("Сохранить TXT",()=>{var d=new SaveFileDialog{FileName="KMD-Lab-report.txt",Filter="Текстовый отчёт|*.txt"};if(auditPath!=null){Directory.CreateDirectory(auditPath);File.WriteAllText(Path.Combine(auditPath,"diagnostic.txt"),output.Text,new System.Text.UTF8Encoding(true));}else if(d.ShowDialog(this)==true)File.WriteAllText(d.FileName,output.Text,new System.Text.UTF8Encoding(true));});
        Add("ZIP полного отчёта",()=>{if(full is null)throw new InvalidOperationException("Сначала запустите все тесты.");var file=full.MakeZip();var d=new SaveFileDialog{FileName="RengaKMD_FULL_LAB_report.zip",Filter="ZIP|*.zip"};if(d.ShowDialog(this)==true){File.Copy(file,d.FileName,true);status.Text="Сохранено: "+d.FileName;}});
        Add("Открыть каталог отчётов",()=>{var path=auditPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RengaKMD.Lab","reports");Directory.CreateDirectory(path);if(auditPath==null)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});else status.Text=path;});
        var recovery=new WrapPanel{Margin=new Thickness(0,5,0,0)};recovery.Children.Add(new TextBlock{Text="Пропустить номера тестов (необязательно):",VerticalAlignment=VerticalAlignment.Center});recovery.Children.Add(skipBox);header.Children.Add(recovery);
        var zone=new WrapPanel{Margin=new Thickness(0,4,0,0)};zone.Children.Add(new TextBlock{Text="Начало зоны полного теста (мм): X",VerticalAlignment=VerticalAlignment.Center});zone.Children.Add(zoneX);zone.Children.Add(new TextBlock{Text="Y",VerticalAlignment=VerticalAlignment.Center});zone.Children.Add(zoneY);header.Children.Add(zone);
        header.Children.Add(includeIfc);header.Children.Add(status);root.Children.Add(output);
        output.Text="1. Откройте локальный тестовый проект или его копию. Существующие листы и объекты не препятствуют тесту.\n2. Откройте 3D-вид и нажмите «Проверить всё».\n3. ZIP будет сформирован автоматически; путь отобразится внизу.\n\nТесты создают объекты, стили, свойства и сборки. Чертежи, размеры и подрезки отложены. Не запускайте на рабочем проекте.\nПри аварийном завершении промежуточный report.txt остаётся в %LOCALAPPDATA%\\RengaKMD.Lab\\reports.\nДля рабочих моделей разрешены отдельные команды чтения «Состав модели» и «Выбранные объекты».";
    }
    private void Add(string name,Action fn,bool primary=false)
    {var b=new Button{Content=name,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,0,7,5)};if(primary){b.FontWeight=FontWeights.SemiBold;b.Background=new SolidColorBrush(Color.FromRgb(37,83,129));b.Foreground=Brushes.White;}b.Click+=(_,_)=>{try{fn();}catch(Exception ex){bool refusal=BetaWindow.IsUserNotice(ex);if(!refusal)Plugin.Log(ex);status.Text=(refusal?"Проверьте условия: ":"Ошибка: ")+ex.Message;output.Text=refusal?ex.Message:ex.ToString();}};buttons.Children.Add(b);}
    private void Run(Func<string> fn){try{output.Text=fn();status.Text="Готово";}catch(Exception ex){bool refusal=BetaWindow.IsUserNotice(ex);if(!refusal)Plugin.Log(ex);status.Text=(refusal?"Проверьте условия: ":"Ошибка: ")+ex.Message;output.Text=refusal?ex.Message:ex.ToString();}}
    internal void RunFull()
    {
        double ox=Coordinate(zoneX.Text),oy=Coordinate(zoneY.Text);
        string referenceWarning="";
        try{if(app.HasProject()&&!app.Project.Shared){int count=FullLab.ReferenceCount(app.Project);if(count<3)referenceWarning=$"ВНИМАНИЕ: в открытой модели найдено {count}/3 исходных эталонных пластин.\nДля проверки старых штатных профилей можно открыть копию Reference/KMD_reference.rnp. В пустом проекте новые узлы используют STDL; старые тесты могут быть пропущены.\n\n";}}catch(Exception ex){referenceWarning="Не удалось проверить эталон: "+ex.Message+"\n\n";}
        if(MessageBox.Show(this,$"{referenceWarning}Тест создаст служебные объекты и стили в зоне X={ox}, Y={oy} мм (до X+35000, Y+105000) и сборки. Чертежи не создаются. Существующие листы/объекты не удаляются. Используйте тестовую копию и свободную зону. Проект не сохраняется. ZIP включит журналы Renga и KMD, параметры новых объектов и экспортные файлы; IFC всей модели: {(includeIfc.IsChecked==true?"ДА":"НЕТ")}. Проверьте ZIP перед передачей. Начать?","FULL API TEST",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        var skip=new HashSet<int>();foreach(var item in skipBox.Text.Split(new[]{',',';',' ','\t'},StringSplitOptions.RemoveEmptyEntries)){if(!int.TryParse(item,out int n)||n<1||n>FullLab.TestCount)throw new InvalidOperationException("Некорректный номер теста: "+item);skip.Add(n);}
        full=new FullLab(app,pluginFolder,skip,ox,oy,includeIfc.IsChecked==true);buttons.IsEnabled=false;skipBox.IsEnabled=false;status.Text=$"Выполнение {FullLab.TestCount} проверок; отчёт записывается после каждого шага.";
        try{output.Text=full.Run();status.Text="Тест завершён.";}
        catch(Exception ex){Plugin.Log(ex);status.Text="Тест прерван: "+ex.Message+". Папка: "+full.ReportDirectory;output.Text=ex.ToString();}
        finally{try{if(Directory.Exists(full.ReportDirectory)){full.CollectLogs();var zip=full.MakeZip();status.Text+=" ZIP: "+zip;output.AppendText("\n\nZIP полного отчёта: "+zip);try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","/select,\""+zip+"\""){UseShellExecute=true});}catch(Exception ex){Plugin.Log(ex);}}}catch(Exception ex){Plugin.Log(ex);status.Text+=" Не удалось автоматически собрать ZIP: "+ex.Message;}finally{buttons.IsEnabled=true;skipBox.IsEnabled=true;}}
    }
    private static double Coordinate(string s){if(!double.TryParse(s.Trim().Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double n)||!double.IsFinite(n)||Math.Abs(n)>100000000)throw new InvalidOperationException("Некорректная координата зоны теста: "+s);return n;}

    internal List<BetaWindow.UiCheck> Audit(double ox,double oy){NativeCore.Need(auditPath!=null,"Только диагностический тестовый режим");var model=app.Project.Model;var checks=new List<BetaWindow.UiCheck>();zoneX.Text=ox.ToString("R",System.Globalization.CultureInfo.InvariantCulture);zoneY.Text=oy.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        void Click(string name,string expected,int delta=0){var b=buttons.Children.OfType<System.Windows.Controls.Button>().Single(a=>Equals(a.Content,name));var before=NativeCore.Snapshot(model);status.Text="Готов к работе";b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,b));var after=NativeCore.Snapshot(model);var actual=status.Text.StartsWith("Ошибка:")?"ERROR":status.Text.StartsWith("Проверьте условия:")?"REFUSAL":"SUCCESS";bool preserved=before.All(a=>after.TryGetValue(a.Key,out var value)&&value==a.Value);bool ok=actual==(expected=="REQUEST"?"SUCCESS":expected)&&after.Count-before.Count==delta&&preserved&&(expected!="REQUEST"||Directory.Exists(status.Text));if(name=="Сохранить TXT")ok&=File.Exists(Path.Combine(auditPath!,"diagnostic.txt"));checks.Add(new("Диагностика",name,"Встроенный обработчик",ok?(expected=="REFUSAL"?"PASS_REFUSAL":expected=="REQUEST"?"PASS_REQUEST":"PASS_ACTION"):"FAIL",status.Text,after.Count-before.Count));if(!preserved||output.Text.Contains("RollbackFailure"))throw new NativeCore.RollbackFailure("Нарушена целостность состава при диагностике",new InvalidOperationException(output.Text));}
        Click("Состав модели","SUCCESS");Click("Выбранные объекты","SUCCESS");Click("Тест пластины","SUCCESS",1);Click("Сохранить TXT","SUCCESS");Click("Детали и STEP-библиотека","SUCCESS");foreach(Window w in OwnedWindows.Cast<Window>().ToArray())w.Close();Click("ZIP полного отчёта","REFUSAL");checks.Add(new("Диагностика","ZIP полного отчёта","Сохранение после завершения","NOT_RUN","Основной полный ZIP создаётся автоматически в конце; ручной файловый диалог не подменяется"));checks.Add(new("Диагностика","Проверить всё","Повторный запуск","NOT_RUN","Рекурсивный автотест не выполняется"));Click("Открыть каталог отчётов","REQUEST");return checks;
    }
}
