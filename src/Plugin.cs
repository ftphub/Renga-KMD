using Renga;
using System.Windows;
using System.Windows.Interop;
using System.IO;

namespace RengaKMD.Lab;
public sealed class Plugin : Renga.IPlugin
{
    private IApplication? app;
    private ActionEventSource? events;
    private ActionEventSource? drawingEvents;
    private BetaWindow? window;
    private string folder = "";
    public bool Initialize(string pluginFolder)
    {
        try
        {
            folder = pluginFolder;
            app = new Renga.Application();
            var ui = app.UI;
            var panel = ui.CreateUIPanelExtension();
            var action = ui.CreateAction();
            action.DisplayName = "Renga KMD";
            action.ToolTip = "КМД: конструктор узлов, крепёж, маркировка и IFC";
            try { var icon=ui.CreateImage();icon.LoadFromFile(Path.Combine(folder,"Assets","kmd-toolbar.png"));action.Icon=icon; } catch(Exception ex){Log(ex);}
            events = new ActionEventSource(action);
            events.Triggered += Open;
            panel.AddToolButton(action);
            ui.AddExtensionToPrimaryPanel(panel);
            try{var da=ui.CreateAction();da.DisplayName="Оформление КМД";da.ToolTip="Маркировка и справочная графика на выбранном виде (неассоциативно)";try{var icon=ui.CreateImage();icon.LoadFromFile(Path.Combine(folder,"Assets","kmd-toolbar.png"));da.Icon=icon;}catch(Exception ex){Log(ex);}drawingEvents=new ActionEventSource(da);drawingEvents.Triggered+=OpenDrawing;ui.AddToolButtonToActionsPanel(da,ViewType.ViewType_Drawing);}catch(Exception ex){Log(ex);}
            return true;
        }
        catch(Exception ex) { Log(ex); return false; }
    }
    private void Open(object? sender, EventArgs e)
    {
        try
        {
            if (app is null) return;
            if (window is not null) { window.Activate(); return; }
            window = new BetaWindow(app, folder);
            try { var h = app.GetMainWindowHandle(); if(h != 0) new WindowInteropHelper(window).Owner = new IntPtr(h); } catch(Exception ex) { Log(ex); }
            window.Closed += (_,_) => window = null;
            window.Show();
        }
        catch(Exception ex) { Log(ex); MessageBox.Show(ex.ToString(), "Renga KMD"); }
    }
    private void OpenDrawing(object? sender,EventArgs e){Open(sender,e);window?.OpenDrawingTools();}
    public void Stop() { drawingEvents?.Dispose(); drawingEvents=null; window?.Close(); events?.Dispose(); events = null; app = null; }
    internal static void Log(Exception ex)
    {
        try { var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RengaKMD.Lab"); Directory.CreateDirectory(p); File.AppendAllText(Path.Combine(p,"error.log"), $"{DateTime.Now:O} {ex}\n"); } catch { }
    }
}
