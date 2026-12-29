using System.Windows;
using System.Windows.Threading;
using Tray=System.Windows.Forms;
using Drawing=System.Drawing;

namespace BlankLink.Shell;

// Shared shell integration. Closing a window may hide it only when its tray
// icon exists. Quit always goes through the window's normal shutdown code.
internal sealed class TrayMenu:IDisposable
{
    readonly Window window;
    readonly Action quit;
    readonly Tray.NotifyIcon tray;
    readonly Tray.ContextMenuStrip menu;
    readonly Drawing.Icon icon;
    readonly EventWaitHandle? restore;
    readonly RegisteredWaitHandle? watcher;
    bool closed;
    WindowState previous=WindowState.Normal;
    public TrayMenu(Window window,string title,Action quit,EventWaitHandle? restore=null)
    {
        this.window=window;this.quit=quit;this.restore=restore;
        using var stream=Application.GetResourceStream(new Uri("pack://application:,,,/Blank_link.ico")).Stream;
        using var source=new Drawing.Icon(stream,32,32);
        icon=(Drawing.Icon)source.Clone();
        menu=new Tray.ContextMenuStrip{ShowImageMargin=false,Font=new Drawing.Font("Segoe UI",10)};
        menu.Items.Add("Открыть "+title,null,(_,_)=>Restore());
        menu.Items.Add(new Tray.ToolStripSeparator());
        menu.Items.Add("Выйти",null,(_,_)=>CloseRequested());
        tray=new Tray.NotifyIcon{Icon=icon,Text=title,ContextMenuStrip=menu,Visible=true};
        tray.MouseClick+=(_,e)=>{if(e.Button==Tray.MouseButtons.Left)Restore();};
        if(restore!=null)watcher=ThreadPool.RegisterWaitForSingleObject(restore,(_,_)=>{
            if(!closed&&!window.Dispatcher.HasShutdownStarted)window.Dispatcher.BeginInvoke(Restore);
        },null,Timeout.Infinite,false);
    }
    public void Text(string s){if(!closed)tray.Text=s.Length>63?s[..63]:s;}
    public void Hide()
    {
        if(closed)return;
        if(window.WindowState!=WindowState.Minimized)previous=window.WindowState;
        window.Hide();
    }
    public void Restore()
    {
        if(closed)return;
        if(!window.IsVisible)window.Show();
        if(window.WindowState==WindowState.Minimized)window.WindowState=previous;
        window.Activate();
        window.Focus();
    }
    public void CloseRequested()
    {
        if(!closed)window.Dispatcher.BeginInvoke(quit,DispatcherPriority.Normal);
    }
    public void Dispose()
    {
        if(closed)return;
        closed=true;
        watcher?.Unregister(null);
        tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();
        GC.KeepAlive(restore);
    }
}
