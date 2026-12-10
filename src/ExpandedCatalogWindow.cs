using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Media3D;
using System.Globalization;

namespace RengaKMD.Lab;
internal sealed partial class BetaWindow
{
    private Window? expandedCatalogWindow;
    private void OpenExpandedCatalog()
    {
        if(expandedCatalogWindow!=null){expandedCatalogWindow.Activate();return;}
        var core=new ModelNodesCore(app,fasteners);var entries=ModelNodesCore.LoadExpandedCatalog(folder);
        var win=new Window{Title="Renga KMD · Расширенная библиотека (58 схем)",Owner=this,Width=1020,Height=720,MaxWidth=SystemParameters.WorkArea.Width,MaxHeight=SystemParameters.WorkArea.Height,MinWidth=660,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        foreach(var key in Resources.Keys)win.Resources[key]=Resources[key];
        Ref(win,BackgroundProperty,UiBg);Ref(win,ForegroundProperty,UiText);
        var grid=new Grid{Margin=new Thickness(12)};grid.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});win.Content=grid;
        var left=new DockPanel{Margin=new Thickness(0,0,12,0)};grid.Children.Add(left);var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);left.Children.Add(top);top.Children.Add(Heading("Библиотека схем"));var search=WideField("");search.Name="KmdExpandedSearch";top.Children.Add(Note("Поиск по названию / коду"));top.Children.Add(search);var category=Choice(new[]{"Все семейства"}.Concat(entries.Select(e=>e.Category).Distinct()));top.Children.Add(category);
        var list=new ListBox{Name="KmdExpandedList",DisplayMemberPath="Display",HorizontalContentAlignment=HorizontalAlignment.Stretch};left.Children.Add(list);
        var right=new StackPanel();var scroll=new ScrollViewer{Content=right,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);
        var title=Heading("Выберите схему");right.Children.Add(title);var detail=Note("");right.Children.Add(detail);var preview=new Viewport3D{Height=220,ClipToBounds=true};right.Children.Add(PreviewFrame(preview));EnableOrbit(preview);right.Children.Add(Note("Предпросмотр габаритов, не фактическая сетка. Отверстия и скосы проверяются после вставки."));
        var fields=new WrapPanel();right.Children.Add(fields);var numeric=new Dictionary<string,TextBox>();var diameter=Choice(new[]{8,10,12,14,16,20,24,30,36},5);var diaRow=new StackPanel();Captioned(diaRow,"Диаметр M",diameter);right.Children.Add(diaRow);
        var fasten=new CheckBox{Content="Включить болты / анкеры",IsChecked=true};var washers=new CheckBox{Content="Включить шайбы",IsChecked=true};right.Children.Add(fasten);right.Children.Add(washers);
        var anchor=Choice(ModelNodesCore.Anchors);Captioned(right,"Привязка",anchor);var delta=new WrapPanel();var dx=Field("0");var dy=Field("0");var dz=Field("0");delta.Children.Add(Labeled("ΔX",dx));delta.Children.Add(Labeled("ΔY",dy));delta.Children.Add(Labeled("ΔZ",dz));right.Children.Add(delta);
        var xyz=new WrapPanel();var px=Field(x.Text);var py=Field(y.Text);var pz=Field(z.Text);px.Name="KmdExpandedX";py.Name="KmdExpandedY";pz.Name="KmdExpandedZ";xyz.Children.Add(Labeled("X",px));xyz.Children.Add(Labeled("Y",py));xyz.Children.Add(Labeled("Z",pz));right.Children.Add(xyz);right.Children.Add(Note("Для привязки к торцу выделите один подходящий объект Renga. Смещения в глобальных XYZ; автоматической ориентации нет. Узел — детали, без автоматической сварки или сверления каркаса."));
        var status=Note("");right.Children.Add(status);var actions=new WrapPanel();right.Children.Add(actions);
        bool updating=false;
        ModelNodesCore.CustomRecipe Read(){var entry=list.SelectedItem as ModelNodesCore.CatalogEntry??throw new InvalidOperationException("Выберите схему");return core.BuildCatalog(entry,numeric.ToDictionary(k=>k.Key,k=>Number(k.Value)),(int)diameter.SelectedItem,(string)anchor.SelectedItem,Number(dx),Number(dy),Number(dz),fasten.IsChecked==true,washers.IsChecked==true);}
        void RefreshPreview(){if(updating)return;try{var recipe=Read();RenderScene(preview,core.CatalogScene(recipe));status.Text=$"Компонентов: {recipe.Parts.Count}. Проверьте положение в модели.";}catch(Exception ex){preview.Children.Clear();status.Text=ex.Message;}}
        void Filter(){var q=search.Text.Trim();var c=category.SelectedItem?.ToString();list.ItemsSource=entries.Where(e=>(c=="Все семейства"||e.Category==c)&&(e.Display.Contains(q,StringComparison.OrdinalIgnoreCase)||e.Description.Contains(q,StringComparison.OrdinalIgnoreCase))).ToList();list.SelectedIndex=list.Items.Count>0?0:-1;}
        list.SelectionChanged+=(_,_)=>{updating=true;try{fields.Children.Clear();numeric.Clear();if(list.SelectedItem is not ModelNodesCore.CatalogEntry e){title.Text="Нет результатов";detail.Text="";preview.Children.Clear();return;}title.Text=e.Display;detail.Text=e.Description;foreach(var p in e.Parameters){var b=Field(N(p.Default));b.TextChanged+=(_,_)=>RefreshPreview();numeric.Add(p.Key,b);fields.Children.Add(Labeled(p.Label,b));}diaRow.Visibility=e.HasHoles?Visibility.Visible:Visibility.Collapsed;fasten.Visibility=washers.Visibility=e.HasFasteners?Visibility.Visible:Visibility.Collapsed;anchor.SelectedItem=e.Anchor;fasten.IsChecked=washers.IsChecked=true;}finally{updating=false;RefreshPreview();}};
        search.TextChanged+=(_,_)=>Filter();category.SelectionChanged+=(_,_)=>Filter();foreach(var b in new[]{dx,dy,dz})b.TextChanged+=(_,_)=>RefreshPreview();diameter.SelectionChanged+=(_,_)=>RefreshPreview();anchor.SelectionChanged+=(_,_)=>{xyz.Visibility=anchor.SelectedIndex==0?Visibility.Visible:Visibility.Collapsed;RefreshPreview();};foreach(var cb in new[]{fasten,washers}){cb.Checked+=(_,_)=>RefreshPreview();cb.Unchecked+=(_,_)=>RefreshPreview();}
        actions.Children.Add(Button("Проверить размещение",()=>{try{var recipe=Read();var point=NativeCore.At(Number(px),Number(py),Number(pz));status.Text=core.PreviewCustom(recipe,point);RenderScene(preview,core.SceneCustom(recipe,point));return "Размещение проверено.";}catch(Exception ex){status.Text=ex.Message;throw;}},false));
        actions.Children.Add(Button("В конструктор",()=>{try{var recipe=Read();x.Text=N(Number(px));y.Text=N(Number(py));z.Text=N(Number(pz));Jump("custom");NativeCore.Need(loadCatalogRecipe!=null,"Не удалось открыть конструктор");loadCatalogRecipe!(recipe);win.Close();return "Загружена схема "+recipe.Name;}catch(Exception ex){status.Text=ex.Message;throw;}},false));
        actions.Children.Add(Button("Вставить в модель",()=>{try{var recipe=Read();var point=NativeCore.At(Number(px),Number(py),Number(pz));core.PreviewCustom(recipe,point);if(Confirm("Создать компоненты? Проверьте сопряжение с каркасом, отверстия, сварку и проектное решение. Автоматической подрезки и расчёта нет.","Renga KMD",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return "Отменено";var g=core.CreateCustom(recipe,point);status.Text=DescribeGroup(g);ShowGroupMesh(core,g.Id,preview);return DescribeGroup(g);}catch(Exception ex){status.Text=ex.Message;throw;}}));
        expandedCatalogWindow=win;win.Closed+=(_,_)=>expandedCatalogWindow=null;Filter();win.Show();
    }
}
