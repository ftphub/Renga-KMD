using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Globalization;
using System.Windows.Threading;

namespace RengaKMD.Lab;
internal sealed partial class BetaWindow
{
    private FrameworkElement StdlLibraryPage(){
        var core=new StdlLibraryCore(app,folder);var panel=new StackPanel{Margin=new Thickness(12)};
        panel.Children.Add(Heading("Расширенная библиотека STDL · 104 шаблона"));
        panel.Children.Add(Note("Базовые наборы 104 шаблонов прошли построение в 1.4.0. Старые семь RST и типовые узлы не заменяются. Объекты создаются как оборудование Renga; материал, расчётная масса, IFC-классы и нормативные размеры пока не аттестованы."));
        var catalog=core.Catalog();var category=new ComboBox{ItemsSource=StdlLibraryCore.Groups,SelectedIndex=0,MinWidth=250};panel.Children.Add(category);
        var search=WideField("");panel.Children.Add(Note("Поиск по номеру, названию или имени файла"));panel.Children.Add(search);
        var chooser=new ComboBox{MinWidth=300};panel.Children.Add(chooser);var description=Note("");panel.Children.Add(description);
        var editor=new StackPanel();panel.Children.Add(editor);var inputs=new Dictionary<string,Func<string>>();var invalidText=Unavailable("Создание элемента", "Выберите допустимые параметры.");invalidText.Visibility=Visibility.Collapsed;panel.Children.Add(invalidText);Button? create=null;bool filling=false;
        List<StdlLibraryCore.Entry> VisibleEntries()=>catalog.Where(e=>(category.SelectedIndex==0||e.Category==(string?)category.SelectedItem)&&(string.IsNullOrWhiteSpace(search.Text)||e.ToString().Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)||e.Template.Key.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))).ToList();
        void Filter(){chooser.ItemsSource=VisibleEntries();chooser.SelectedIndex=chooser.Items.Count>0?0:-1;}
        StdlLibraryCore.Entry Selected()=>chooser.SelectedItem as StdlLibraryCore.Entry??throw new InvalidOperationException("Выберите шаблон");
        Dictionary<string,string> Values()=>inputs.ToDictionary(k=>k.Key,k=>k.Value());
        void Validate(){if(filling||create==null)return;string? problem=null;try{var e=Selected();var vals=FastenerCore.Normalize(e.Template,Values());problem=FastenerCore.BlockedLocalizedEnum(e.Template,vals)??StdlConstraints.Check(e.Template,vals);}catch(Exception ex){problem=ex.Message;}create.IsEnabled=problem==null;invalidText.Text=problem==null?"":"НЕДОСТУПНО — "+problem.Replace("НЕДОСТУПНО: ","");invalidText.Visibility=problem==null?Visibility.Collapsed:Visibility.Visible;}
        void Fill(){filling=true;editor.Children.Clear();inputs.Clear();if(chooser.SelectedItem is not StdlLibraryCore.Entry e){description.Text="Нет элементов";filling=false;Validate();return;}
            description.Text=e.Template.Key[4..]+" · "+e.Category+" · "+e.Template.Fields.Count+" параметров";
            foreach(var f in e.Template.Fields){var line=new StackPanel{Margin=new Thickness(0,3,0,3)};line.Children.Add(Note(f.Label+(f.Type=="Length"?", мм":"")+" ["+f.Key+"]"+(f.Min.HasValue||f.Max.HasValue?" · "+f.Min?.ToString(CultureInfo.InvariantCulture)+" … "+f.Max?.ToString(CultureInfo.InvariantCulture):"")));
                if(f.Type=="UserEnum"){var box=new ComboBox{ItemsSource=f.Options,SelectedItem=f.Default,MinWidth=180,IsEnabled=f.Options.SequenceEqual(f.OptionLabels,StringComparer.Ordinal)};if(!box.IsEnabled)line.Children.Add(Unavailable("Другие значения UserEnum", "Доступно только значение по умолчанию до исправления API."));line.Children.Add(box);inputs.Add(f.Key,()=>box.SelectedItem?.ToString()??"");box.SelectionChanged+=(_,_)=>Validate();}
                else if(f.Type=="Boolean"){var box=new CheckBox{IsChecked=bool.Parse(f.Default),Content="Включить"};line.Children.Add(box);inputs.Add(f.Key,()=>(box.IsChecked==true).ToString());box.Checked+=(_,_)=>Validate();box.Unchecked+=(_,_)=>Validate();}
                else{var box=WideField(f.Default);line.Children.Add(box);inputs.Add(f.Key,()=>box.Text);box.TextChanged+=(_,_)=>Validate();}editor.Children.Add(line);
            }filling=false;Validate();
        }
        chooser.SelectionChanged+=(_,_)=>Fill();category.SelectionChanged+=(_,_)=>Filter();search.TextChanged+=(_,_)=>Filter();Filter();
        var actions=new WrapPanel();panel.Children.Add(actions);
        actions.Children.Add(Button("Параметры по умолчанию",()=>{Fill();return "Параметры сброшены";},false));
        actions.Children.Add(Button("Проверить диапазоны STDL",()=>{var e=Selected();var values=FastenerCore.Normalize(e.Template,Values());var blocked=FastenerCore.BlockedLocalizedEnum(e.Template,values);if(blocked!=null)return blocked;var invalid=StdlConstraints.Check(e.Template,values);if(invalid!=null)return invalid;return "Проверено полей: "+values.Count+". Известные ошибочные сочетания отсеяны; геометрия ещё не проверена.";},false));
        create=Button("Создать элемент библиотеки",()=>core.Create(Selected(),Values(),Position()).Detail);actions.Children.Add(create);rowGates[create]=()=>invalidText.Visibility!=Visibility.Visible;Validate();
        actions.Children.Add(Button("IFC4: экспорт всей модели",()=>ExportKmdModel(),false));
        panel.Children.Add(Note("Все автоматические испытания библиотеки и IFC находятся в разделе «Диагностика»."));
        return new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
}
