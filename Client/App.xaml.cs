using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class App : Application
{
    private const string OpenSignal=@"Local\BlankLinkOpen-4.2";
    private Mutex? instance;
    private EventWaitHandle? wake;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        using var identity = WindowsIdentity.GetCurrent();
        bool elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);

        ShutdownMode=ShutdownMode.OnExplicitShutdown;
        if(e.Args is ["--apply-release",string installPath])
        {
            if(elevated){Shutdown(2);return;}
            try{await ReleaseUpdate.Apply(installPath);Shutdown();}
            catch(Exception ex){MessageBox.Show(ClientError.Describe(ex,update:true),"Обновление Blank_link");Shutdown(1);}
            return;
        }
        bool updated=!elevated && e.Args is ["--updated",_];
        if(updated)await ReleaseUpdate.CleanStage(e.Args[1]);
        bool afterLogin = elevated && e.Args is ["--open-session"];
        if (e.Args.Length > 0 && !afterLogin && !updated)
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
                if(!updated && ReleaseUpdate.TakeInstallRequest() && await ReleaseUpdate.OfferAtStartup()){Shutdown();return;}
                if (!TryRestoreWindow() && Authenticate(new LocalSession()))
                {
                    using var launched = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
                        { UseShellExecute = true, Verb = "runas", Arguments = "--open-session" });
                }
            }
            catch (Win32Exception error) when (error.NativeErrorCode == 1223) { }
            catch (Exception error) { MessageBox.Show(ClientError.Describe(error), "Blank_link"); }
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
            var session=new LocalSession();
            if (afterLogin && !session.Restore())
            {
                MessageBox.Show("Сеанс не найден. Войдите заново и подтвердите запрос Windows под той же учётной записью.", "Blank_link");
                Shutdown(1);
                return;
            }
            if (afterLogin ? !EnsureName(session) : !Authenticate(session)) { Shutdown(); return; }
            var main=new MainWindow(null,session,wake);
            MainWindow=main;
            ShutdownMode=ShutdownMode.OnMainWindowClose;
            MainWindow.Show();
        }
        catch (Exception error)
        {
            MessageBox.Show(ClientError.Describe(error), "Blank_link");
            Shutdown(1);
        }
    }

    private bool Authenticate(LocalSession session)
    {
        if (!session.Restore())
        {
        var login = new SignIn(session);
        MainWindow = login;
        if(login.ShowDialog()!=true)return false;
        }
        return EnsureName(session);
    }

    private bool EnsureName(LocalSession session)
    {
        if (session.User?.Nick != null) return true;
        var intro = new Welcome();
        MainWindow = intro;
        if (intro.ShowDialog() != true) return false;
        session.SaveName(intro.DisplayName);
        return true;
    }

    private static bool TryRestoreWindow()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(OpenSignal,out var signal))
                using (signal) return signal.Set();
            if (!EventWaitHandle.TryOpenExisting(@"Local\BlankLinkOpen",out var older)) return false;
            older.Dispose();
            MessageBox.Show("Уже открыта предыдущая версия. В меню значка Blank_link в трее выберите «Выйти». Затем снова откройте приложение.", "Blank_link");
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
                        foreach (var profile in package.Candidates)
                            writer.WriteLine($"{profile.DisplayName} · параметров {profile.Arguments.Length} · SoundCloud TLS + QUIC");
                    break;
                case "--verify-wallpapers":
                    using (var report = new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write)))
                    {
                        foreach (var item in WallpaperCatalog.All)
                        {
                            var frame = PhotoFrames.Read(item.Id, PhotoStage.SceneWidth);
                            if (frame.PixelWidth != 1280 || frame.PixelHeight != 720 || item.Layers.Length == 0)
                                throw new InvalidDataException("Ошибка размеров фона.");
                            report.WriteLine($"{item.Id} · {item.Title} · {item.Category} · {frame.PixelWidth}×{frame.PixelHeight} · {item.Layers.Length}");
                        }
                    }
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
                    var auth=new SignIn(null,Edition.Dark){ShowInTaskbar=false,Opacity=0,ShowActivated=false};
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
            Console.Error.WriteLine(ClientError.Describe(error));
            Shutdown(1);
        }
    }

    private async Task Preview(string path, Edition edition, bool gallery=false)
    {
        var window = new MainWindow(edition) { ShowInTaskbar = false, Opacity = 0, IsHitTestVisible = false, ShowActivated = false };
        MainWindow = window;
        try
        {
            if(!gallery) window.ChoosePhoto(WallpaperCatalog.Default);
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
