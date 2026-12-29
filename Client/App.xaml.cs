using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BlankLink.Access;

namespace BlankLink.Client;

public partial class App : Application
{
    private const string OpenSignal=@"Local\BlankLinkOpen-4.1";
    private Mutex? instance;
    private EventWaitHandle? wake;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        using var identity = WindowsIdentity.GetCurrent();
        bool elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

        bool afterLogin = elevated && e.Args is ["--open-session"];
        if (e.Args.Length > 0 && !afterLogin)
        {
            if (elevated || e.Args.Length != 2)
                Shutdown(2);
            else
                Verify(e.Args[0], e.Args[1]);
            return;
        }

        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        if (!elevated)
        {
            try
            {
                // The sign-in dialog and the Telegram link run at normal integrity.
                // No login, password or bearer token crosses the UAC command line.
                if (!TryRestoreWindow() && Authenticate(new LocalSession(new Store())))
                {
                    using var launched = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
                        { UseShellExecute = true, Verb = "runas", Arguments = "--open-session" });
                }
            }
            catch (Win32Exception error) when (error.NativeErrorCode == 1223) { }
            catch (Exception error) { MessageBox.Show(error.Message, "Blank_link"); }
            Shutdown();
            return;
        }

        wake=new EventWaitHandle(false,EventResetMode.AutoReset,OpenSignal,out bool newHandle);
        instance = new Mutex(false, @"Local\HappLocal-Zapret-2", out bool first);
        if (!first)
        {
            if(!newHandle)wake.Set();
            else MessageBox.Show("Уже открыта предыдущая версия. Завершите её через меню в трее.", "Blank_link");
            Shutdown();
            return;
        }

        try
        {
            var session=new LocalSession(new Store());
            if (afterLogin && !session.Restore())
            {
                MessageBox.Show("Вход не найден. Запустите клиент и бота в одной учётной записи Windows и подтвердите UAC этой же записью.", "Blank_link");
                Shutdown(1);
                return;
            }
            if (!afterLogin && !Authenticate(session)) { Shutdown(); return; }
            MainWindow=new MainWindow(null,session,wake);
            ShutdownMode=ShutdownMode.OnMainWindowClose;
            MainWindow.Show();
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, "Blank_link");
            Shutdown(1);
        }
    }

    private bool Authenticate(LocalSession session)
    {
        if (session.Restore()) return true;
        var login = new SignIn(session);
        MainWindow = login;
        return login.ShowDialog() == true;
    }

    private static bool TryRestoreWindow()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(OpenSignal,out var signal))
                using (signal) return signal.Set();
            if (!EventWaitHandle.TryOpenExisting(@"Local\BlankLinkOpen",out var older)) return false;
            older.Dispose();
            MessageBox.Show("Уже открыта предыдущая версия. В меню значка Blank_link в трее выберите «Выйти». Затем откройте Blank_link 4.1.", "Blank_link");
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (WaitHandleCannotBeOpenedException) { return false; }
    }

    private async void Verify(string command, string path)
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        try
        {
            switch (command)
            {
                case "--verify-payload":
                    using (var package = new Package(false))
                    using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write)))
                        foreach (var profile in package.Profiles)
                            writer.WriteLine($"{profile.Name} · параметров {profile.Arguments.Length} · SoundCloud TLS + QUIC");
                    break;
                case "--verify-network":
                    var result = await NetworkTest.MeasureAsync(CancellationToken.None);
                    using (var writer = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write)))
                        writer.WriteLine($"{result.Summary}\nYouTube HTTPS: {result.YouTubeMilliseconds:0.0} ms\n" +
                            $"Discord TCP: {result.DiscordTcp:0.0} ms\n{result.SoundCloud.Detail}");
                    Shutdown(result.Total > 0 ? 0 : 1);
                    return;
                case "--verify-ui":
                case "--verify-ui-light":
                case "--verify-ui-rgb":
                    await Preview(path, command switch
                    {
                        "--verify-ui-light" => Edition.Light,
                        "--verify-ui-rgb" => Edition.Rgb,
                        _ => Edition.Dark
                    });
                    break;
                case "--verify-gallery":
                    await Preview(path,Edition.Dark,true);
                    break;
                case "--verify-signin":
                    var auth=new SignIn(null,"Blank_link_bot",Edition.Dark){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
                    auth.Show();
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    SavePreview(auth,path);
                    auth.Close();
                    break;
                default:
                    Shutdown(2);
                    return;
            }
            Shutdown(0);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            Shutdown(1);
        }
    }

    private async Task Preview(string path, Edition edition, bool gallery=false)
    {
        var window = new MainWindow(edition) { ShowInTaskbar = false, Opacity = 0, IsHitTestVisible = false, ShowActivated = false };
        MainWindow = window;
        try
        {
            window.Show();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            if(gallery)
            {
                if(Directory.Exists(path))throw new IOException("Для проверки укажите новый каталог.");
                Directory.CreateDirectory(path);
                foreach(var (theme,tab) in new[]{("dark",window.DarkTheme),("light",window.LightTheme),("rgb",window.RgbTheme)})
                {
                    tab.IsChecked=true;
                    foreach(var style in StyleInfo.All)
                    {
                        window.SceneBox.SelectedItem=style;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        await window.WaitForScene();
                        if(!ReferenceEquals(window.SceneBox.SelectedItem,style) || window.PowerGlyph.Data!=style.Symbol)
                            throw new InvalidOperationException($"Не применилось оформление {style.Title} / {theme}.");
                        SavePreview(window,Path.Combine(path,$"{style.Id}-{theme}.png"));
                        window.OpenSettings(true);
                        if(style.Id==VisualStyle.Orbit)
                        {
                            foreach(AgentMode id in Enum.GetValues<AgentMode>())
                            {
                                window.SetMode(id);
                                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                                await window.WaitForScene();
                                SavePreview(window,Path.Combine(path,$"Agent-{id}-{theme}.png"));
                            }
                            window.SetMode(AgentMode.Idle);
                        }
                        window.ShowBackground.IsChecked=true;
                        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                        await window.WaitForScene();
                        SavePreview(window,Path.Combine(path,$"Settings-{style.Id}-{theme}.png"));
                        window.OpenSettings(false);
                    }
                }
                return;
            }
            SavePreview(window,path);
        }
        finally
        {
            window.Close();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        }
    }

    private static void SavePreview(Window window,string path)
    {
        var view = (FrameworkElement)window.Content;
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight,
            96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        encoder.Save(stream);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        wake?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }
}
