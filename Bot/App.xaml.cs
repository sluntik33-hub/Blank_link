using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Windows.Threading;
using BlankLink.Access;

namespace BlankLink.Owner;

public partial class App:Application
{
    private Mutex? guard;
    private EventWaitHandle? wake;
    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        try
        {
            if(args.Args.Length>0)
            {
                if(args.Args.Length!=2||args.Args[0]!="--preview"){Shutdown(2);return;}
                ShutdownMode=ShutdownMode.OnExplicitShutdown;
                var p=new Dashboard(null,null){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
                p.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                var view=(FrameworkElement)p.Content;
                var frame=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
                frame.Render(view);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(frame));
                using var output=new FileStream(args.Args[1],FileMode.CreateNew,FileAccess.Write);enc.Save(output);
                p.Close();Shutdown(0);return;
            }
            wake=new(false,EventResetMode.AutoReset,@"Local\BlankLinkBotOpen");
            guard=new(false,@"Local\BlankLinkBot",out bool first);
            if(!first){wake.Set();Shutdown();return;}
            MainWindow=new Dashboard(new Store(),wake);MainWindow.Show();
        }
        catch(Exception)
        {
            if(args.Args.Length==0)MessageBox.Show("Не удалось открыть Blank_link Bot. Проверьте запись в папку %LOCALAPPDATA%\\Blank_link.","Blank_link");
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        wake?.Dispose();guard?.Dispose();base.OnExit(e);
    }
}
