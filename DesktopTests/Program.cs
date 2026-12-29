using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BlankLink.Access;
using Microsoft.Data.Sqlite;
using static BlankLink.Client.App;

namespace BlankLink.Client;

// These partial classes are compiled only into DesktopTests. No fake service,
// test session, test hook or alternate engine path is in the published client.
public partial class App : Application
{
    static int checks;
    internal static void Require(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        Console.WriteLine("OK " + description);
        checks++;
    }

    protected override async void OnStartup(StartupEventArgs args)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        base.OnStartup(args);
        if (args.Args is ["--wait"])
        {
            await Task.Delay(TimeSpan.FromSeconds(30));
            Shutdown();
            return;
        }
        if(args.Args is ["--particles",string folder,string backend])
        {
            try{AgentDiagnostics.Run(folder,backend);Shutdown(0);}
            catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
            return;
        }
        if(args.Args is ["--render-bench"])
        {
            try
            {
                var sample=new MainWindow(Edition.Dark){Opacity=0,ShowInTaskbar=false,ShowActivated=false};
                MainWindow=sample;
                sample.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                await sample.CheckSceneLoad();
                sample.Close();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Shutdown(0);
            }
            catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
            return;
        }
        if(args.Args is ["--film",string encoder,string file])
        {
            try
            {
                var sample=new MainWindow(Edition.Dark){Opacity=0,ShowInTaskbar=false,ShowActivated=false};
                MainWindow=sample;
                sample.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                sample.Record(encoder,file);
                sample.Close();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Shutdown(0);
            }
            catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
            return;
        }

        string root = Directory.CreateTempSubdirectory("BlankLinkWindow-").FullName;
        int code = 0;
        try
        {
            string? shots = args.Args.FirstOrDefault();
            if (shots != null) Directory.CreateDirectory(shots);
            var clock = new DesktopClock();
            var store = new Store(root,clock);
            var identity = new LocalSession(store);
            Require(!identity.Restore(), "clean Windows profile needs login");
            var login = new SignIn(identity, theme:Edition.Dark)
                { ShowActivated = false, Opacity = 0, ShowInTaskbar = false };
            Require(!login.Submit.IsEnabled, "wait for bot setup");
            login.Close();
            var person = new Person(6000000100, "Демонстрационная проверка длинного имени", "Аккаунт", "demo", false);
            store.Configure(1000001, "Blank_link_test_bot");
            store.BindOwner(1000001, person.Id);
            var secret = store.Issue(person, false)!;
            var form = new SignIn(identity, theme:Edition.Light)
                { ShowActivated = false, Opacity = 0, ShowInTaskbar = false };
            form.Loaded += (_,_) =>
            {
                form.User.Text = secret.Login;
                form.Secret.Password = secret.Password;
                Click(form.Submit);
            };
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            timeout.Tick += (_,_) => form.Close();
            timeout.Start();
            bool accepted = form.ShowDialog() == true;
            timeout.Stop();
            Require(accepted && form.Secret.Password.Length == 0 && identity.Valid(), "WPF form login and password field cleared");
            var restored = new LocalSession(new Store(root,clock));
            Require(restored.Restore() && restored.User?.Id == person.Id, "restart with protected session");
            using var signal = new EventWaitHandle(false, EventResetMode.AutoReset);
            var main = new MainWindow(Edition.Dark)
            {
                Width = 980, Height = 660, Opacity = 0, ShowInTaskbar = false, ShowActivated = false
            };
            MainWindow = main;
            await main.Exercise(restored,signal,shots,false);
            Require(identity.Valid(), "regular tray exit preserves login");
            var again = new MainWindow(Edition.Dark)
                { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
            MainWindow = again;
            Require(store.Issue(person,true)==null && identity.Valid(), "reset cooldown keeps current login");
            clock.Advance(31);
            await again.Exercise(identity,signal,shots,true,()=>Require(store.Issue(person,true)!=null, "password reset accepted"));
            Require(!new LocalSession(store).Restore(), "cannot restore after password reset");
            clock.Advance(31);
            var last = store.Issue(person, true)!;
            Require(identity.Login(last.Login,last.Password), "new password logs in");
            identity.Logout();
            Require(!new LocalSession(store).Restore() && !File.Exists(Path.Combine(root,"desktop.bin")), "logout removes saved session");
            for(int i=0;i<60 && SceneWorker.Count>0;i++)await Task.Delay(25);
            Require(SceneWorker.Count==0,"released every scene worker");
            Console.WriteLine($"PASS {checks} desktop checks");
        }
        catch(Exception ex)
        {
            Console.Error.WriteLine(ex);
            code = 1;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach(string path in Directory.EnumerateFiles(root)) File.Delete(path);
            Directory.Delete(root);
            Shutdown(code);
        }
    }

    internal static void Click(ButtonBase button)
        => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    internal static void Save(Window window, string? folder, string name)
    {
        if (folder == null) return;
        var view = (FrameworkElement)window.Content;
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new FileStream(Path.Combine(folder,name+".png"),FileMode.CreateNew);
        encoder.Save(output);
    }
}

internal sealed class DesktopClock : TimeProvider
{
    DateTimeOffset now=DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow()=>now;
    public void Advance(int seconds)=>now=now.AddSeconds(seconds);
}

public partial class MainWindow
{
    internal async Task Exercise(LocalSession identity, EventWaitHandle signal, string? shots, bool revoke, Action? revokeAction=null)
    {
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Closed += (_,_) => ended.TrySetResult();
        EnableTray(identity, signal);
        Show();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        try
        {
            Require(CheckSession() && Profiles.Items.Count==10 && AccountLabel.Text==identity.User!.Name, "signed in workspace with 10 profiles");
            if (!revoke)
            {
                Click(SettingsButton);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Require(Appearance.IsVisible && !ProfilePanel.IsVisible && !Power.IsHitTestVisible && !Power.Focusable, "gear opens isolated preview");
                await CheckAnimations(shots);
            }
            using var child = engine.AttachTestChild(rows[0].Profile);
            Render();
            Require(engine.Running && PowerLabel.Text=="Остановить", "child running in job");
            ExitWindow(this,new RoutedEventArgs());
            await Task.Delay(150);
            Require(!IsVisible && !ended.Task.IsCompleted && !child.HasExited && engine.Running && spinSpeed==0 && !Agent.Running && !Planet.Running && !Crystals.ClockRunning,
                "close hides window, motion stops, child stays alive");
            if (!revoke)
            {
                shell!.Restore();
                Require(IsVisible && !child.HasExited, "restore from tray");
                Close();
                signal.Set();
                for(int i=0;!IsVisible && i<100;i++)await Task.Delay(20);
                Require(IsVisible && !child.HasExited, "second launch restores same window");
                shell.CloseRequested();
            }
            else
            {
                revokeAction!();
                Require(!CheckSession(),"react to password reset while hidden");
            }
            await ended.Task.WaitAsync(TimeSpan.FromSeconds(6));
            Require(child.WaitForExit(2000) && !engine.Running && shell==null && checkTimer?.IsEnabled==false,
                "exit removes tray and stops child");
        }
        finally
        {
            if (!ended.Task.IsCompleted)
            {
                Quit();
                await ended.Task.WaitAsync(TimeSpan.FromSeconds(6));
            }
        }
    }
}

internal sealed partial class Engine
{
    // Use this test binary in idle mode instead of installing a driver or
    // changing live traffic. The real Windows Job object owns the child.
    internal Process AttachTestChild(Strategy strategy)
    {
        job = Job.Create();
        process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--wait")
            { UseShellExecute=false, CreateNoWindow=true }) ?? throw new InvalidOperationException();
        if (!Job.AssignProcessToJobObject(job,process.SafeHandle))
            throw new System.ComponentModel.Win32Exception(System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        Current = strategy;
        return Process.GetProcessById(process.Id);
    }
}
