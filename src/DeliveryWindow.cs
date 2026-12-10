using System.Windows;
using System.Windows.Controls;
using System.IO;
using Microsoft.Win32;

namespace RengaKMD.Lab;
internal sealed partial class BetaWindow
{
    private string ExportKmdModel(){var dlg=new SaveFileDialog{FileName="KMD-model.ifc",Filter="IFC (*.ifc)|*.ifc"};if(!ChooseSave(dlg))return "Отменено";string target=Path.GetFullPath(dlg.FileName);NativeCore.Need(!File.Exists(target),"Выберите новое имя IFC, существующий файл не заменяется");string dir=Path.Combine(Path.GetDirectoryName(target)!,"KMD-IFC-"+Guid.NewGuid().ToString("N")[..10]);var text=fasteners.ExportWholeModel(dir,Path.Combine(folder,"IFCMap","export_type.json"));File.Copy(Path.Combine(dir,"kmd-model-mapped.ifc"),target,false);return text+"\nГотовый IFC: "+target;}
    private string ReleaseGallery(){if(Confirm("Создать 9 примеров в новом пустом проекте? 3 узла с каркасом и 6 схем соединений. Размеры демонстрационные.","Галерея КМД",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return "Отменено";string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RengaKMD.Lab","Examples","gallery-"+Guid.NewGuid().ToString("N")[..10]);return new ModelNodesCore(app,fasteners).CreateReleaseGallery(folder,Position(false),dir);}
    private FrameworkElement DrawingDraftPage(){var panel=new StackPanel{Margin=new Thickness(12)};panel.Children.Add(DrawingAutomationPanel());panel.Children.Add(new Separator());panel.Children.Add(Heading("Недоступные функции · ожидается уточнение Renga API"));
        panel.Children.Add(Unavailable("Автоматическое создание листа с видами по марке", "ObjectMark / ObjectViewDirection только для чтения. Размещайте виды штатными инструментами Renga."));
        panel.Children.Add(Unavailable("Штатные ассоциативные размеры (линейные, угловые, радиальные, диаметральные)", "Нет подтверждённого способа создания через SDK 2.51."));
        panel.Children.Add(Unavailable("Штатные маркеры и стили маркеров", "Создание и привязка Tag через API не подтверждены."));
        panel.Children.Add(Unavailable("Автоматическое оформление объекта по марке, боковых проекций и разрезов", "Нет подтверждённого преобразования геометрии и видимости для этих видов."));
        panel.Children.Add(Unavailable("Создание заполненной штатной спецификации и вставка на лист", "ScheduleId только для чтения; используйте штатную спецификацию вручную или экспорт CSV/XLSX."));
        panel.Children.Add(Unavailable("Автоматическое обновление при изменении модели", "Справочная графика обновляется только по явной команде."));
        panel.Children.Add(Note("Экспериментальные проверки API сохранены в разделе «Диагностика». Диагностические листы не являются рабочей документацией."));
        return new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};}
}
