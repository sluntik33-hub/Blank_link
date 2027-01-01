using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BlankLink.Login;
using System.Security.Cryptography;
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
        if (args.Args is ["--photo-performance", ..])
        {
            try
            {
                if (args.Args.Length > 2) throw new ArgumentException("Usage: --photo-performance [report.json]");
                await PhotoPerformance(args.Args.ElementAtOrDefault(1) ?? "photo-performance.json");
                Shutdown(0);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Shutdown(1);
            }
            return;
        }
        if (args.Args is ["--photo-film",string tool,string destinationFile])
        {
            try { await PhotoFilm(tool,destinationFile); Shutdown(0); }
            catch(Exception e) { Console.Error.WriteLine(e); Shutdown(1); }
            return;
        }
        if (args.Args is ["--live-photos", string liveReport])
        {
            try
            {
                await LivePhotoChecks(liveReport);
                Console.WriteLine($"PASS {checks} live checks");
                Shutdown(0);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Shutdown(1);
            }
            return;
        }
        if (args.Args is ["--photo-checks", string photoDirectory])
        {
            try
            {
                await PhotoChecks(photoDirectory);
                Console.WriteLine($"PASS {checks} photo checks");
                Shutdown(0);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Shutdown(1);
            }
            return;
        }
        if(args.Args is ["--profile-checks",string previewDirectory])
        {
            try { await ProfileChecks(previewDirectory); Shutdown(0); }
            catch(Exception e) { Console.Error.WriteLine(e); Shutdown(1); }
            return;
        }
        if(args.Args is ["--motion", string kind, string captureDirectory])
        {
            try { MotionChecks.Run(kind,captureDirectory); Shutdown(0); }
            catch(Exception e) { Console.Error.WriteLine(e); Shutdown(1); }
            return;
        }
        if(args.Args is ["--music-check"])
        {
            try
            {
                var dialog=new MusicDialog(Edition.Dark,StyleInfo.All[0],"Каечка");
                dialog.Check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));
                while(!dialog.Check.IsEnabled)await Task.Delay(50,limit.Token);
                foreach(var field in new[]{dialog.SystemScore,dialog.GoogleScore,dialog.CloudflareScore})
                    Console.WriteLine(field.Text+" "+field.ToolTip);
                var content=(FrameworkElement)dialog.Content;
                content.Measure(new Size(570,490));
                content.Arrange(new Rect(0,0,570,490));
                content.UpdateLayout();
                var target=new RenderTargetBitmap(570,490,96,96,PixelFormats.Pbgra32);
                target.Render(content);
                var png=new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(target));
                using(var output=File.Create("BrowserTest/dialog.png"))png.Save(output);
                var info=new ProcessStartInfo(Path.GetFullPath("BrowserTest/bin/Release/net8.0/BrowserTest.exe"))
                    {UseShellExecute=false,CreateNoWindow=true,Arguments="chrome offline-pair"};
                string path=MusicDialog.PlayerFile();
                info.Environment["BLANK_MUSIC_TEST_FILE"]=path;
                Console.WriteLine(Path.GetFileName(path));
                using var check=Process.Start(info)!;
                await check.WaitForExitAsync();
                Require(check.ExitCode==0,"embedded player playback");
                dialog.Close();
                Shutdown(0);
            }
            catch(Exception e){Console.Error.WriteLine(e);Shutdown(1);}
            return;
        }
        if (args.Args is ["--wait"])
        {
            await Task.Delay(TimeSpan.FromSeconds(30));
            Shutdown();
            return;
        }
        if(args.Args is ["--settings-previews",string destination])
        {
            try{
                Directory.CreateDirectory(destination);
                var intro=new Welcome{ShowInTaskbar=false,ShowActivated=false,Opacity=0};
                intro.Show();
                await Task.Delay(1050);
                intro.UpdateLayout();
                Save(intro,destination,"welcome");
                intro.Close();
                var diagnostic=new DiagnosticDialog((_,_,_)=>Task.CompletedTask){ShowInTaskbar=false,ShowActivated=false,Opacity=0};
                diagnostic.Show();
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Save(diagnostic,destination,"diagnostics");
                diagnostic.Close();
                Shutdown(0);
            }catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
            return;
        }
        if(args.Args is ["--release-download", string expected, _, ..])
        {
            try
            {
                var release = await ReleaseUpdate.Latest();
                Require(release.Trusted() && release.Version == expected, $"signed latest version {release.Version}");
                using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(8));
                string image = await ReleaseUpdate.Stage(release, new Progress<(long,long?)>(), deadline.Token);
                try
                {
                    ReleaseUpdate.VerifyFile(image, release.ExeHash);
                    var actual = FileVersionInfo.GetVersionInfo(image);
                    Require(actual.ProductName == "Blank_link" && actual.FileVersion == expected + ".0",
                        "downloaded archive and Windows executable match the manifest");
                    foreach (string original in args.Args.Skip(2))
                    {
                        var dir = Directory.CreateTempSubdirectory("BlankLinkDownloadTest-");
                        string target = Path.Combine(dir.FullName, "Blank_link.exe");
                        try
                        {
                            File.Copy(original, target);
                            string? before = FileVersionInfo.GetVersionInfo(target).FileVersion;
                            await ReleaseUpdate.InstallVerified(release, image, target);
                            ReleaseUpdate.VerifyFile(target, release.ExeHash);
                            Require(FileVersionInfo.GetVersionInfo(target).FileVersion == actual.FileVersion,
                                $"temporary update {before} to {actual.FileVersion}");
                            bool rejected = false;
                            try { await ReleaseUpdate.InstallVerified(release, image, target); }
                            catch (InvalidDataException) { rejected = true; }
                            Require(rejected, "already installed version cannot be applied twice");
                        }
                        finally { File.Delete(target); dir.Delete(); }
                    }
                }
                finally { await ReleaseUpdate.CleanStage(Path.GetDirectoryName(image)!); }
                Require(!File.Exists(image), "download staging removed");
                Shutdown(0);
            }
            catch(Exception ex) { Console.Error.WriteLine(ex); Shutdown(1); }
            return;
        }
        if(args.Args is ["--release-check",string manifest,string source,string previous])
        {
            try
            {
                var info=System.Text.Json.JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(manifest))!;
                Require(info.Trusted(),"release signature");
                Require(!(info with {Version="99.0.0"}).Trusted(),"reject altered release");
                var dir=Directory.CreateTempSubdirectory("BlankLinkSwapTest-");
                var path=Path.Combine(dir.FullName,"Blank_link.exe");
                File.Copy(previous,path);
                try{
                    try{await ReleaseUpdate.InstallVerified(info,previous,path);throw new Exception("accepted wrong exe");}
                    catch(InvalidDataException){ReleaseUpdate.VerifyFile(path,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))));}
                    await ReleaseUpdate.InstallVerified(info,source,path);
                    ReleaseUpdate.VerifyFile(path,info.ExeHash);
                    Require(true,"update replaces an older executable with the verified release");
                }finally{File.Delete(path);dir.Delete();}
                Shutdown(0);
            }catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
            return;
        }
        if(args.Args is ["--diagnostic-check"])
        {
            try{
                foreach(var line in await Diagnostics.CaptureAsync(AppContext.BaseDirectory,null,CancellationToken.None))Console.WriteLine(line);
                var sc=await SoundCloud.CheckAsync(CancellationToken.None);
                Require(sc.ProbeDetails.Split('|').Length==4,"SoundCloud detail for four hosts");
                Shutdown(0);
            }catch(Exception ex){Console.Error.WriteLine(ex);Shutdown(1);}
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
            using var issuer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            string key = Convert.ToBase64String(issuer.ExportSubjectPublicKeyInfo());
            var identity = new LocalSession(root, key, clock);
            string login = "bl-0123456789ab";
            string password = AccessPass.Issue(issuer, login, identity.Challenge, clock.GetUtcNow().ToUnixTimeSeconds());
            Require(!identity.Restore(), "clean Windows profile needs login");
            Require(identity.BotLink.StartsWith("https://t.me/Blank_link_bot?start=win_"), "opens the official bot");
            Require(!identity.Login("123456", "123456"), "reject random numbers");
            Require(!identity.Login(login, new string('A', AccessPass.Length)), "reject unsigned password of correct length");
            Require(!identity.Login("bl-0123456789ac", password), "reject valid password with another login");
            Require(!new LocalSession(root, key, clock).Login(login, password), "reject password from another window");
            using var wrongIssuer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            Require(!identity.Login(login, AccessPass.Issue(wrongIssuer, login, identity.Challenge,
                clock.GetUtcNow().ToUnixTimeSeconds())), "reject password from another issuer");
            Require(!identity.Login(login, AccessPass.Issue(issuer, login, identity.Challenge,
                clock.GetUtcNow().ToUnixTimeSeconds() - AccessPass.SignInSeconds)), "reject expired password on first login");
            var phone = new LocalSession(root, key, clock);
            string mobile = "P."+AccessPass.Issue(issuer, login, new string('0',32), clock.GetUtcNow().ToUnixTimeSeconds());
            Require(phone.Login(login,mobile),"phone password works without desktop link");
            Require(!phone.Login("bl-abcdef012345",mobile),"phone password bound to login");
            phone.SaveName("Гость");
            var returning = new LocalSession(root, key, clock);
            Require(returning.Restore() && returning.User?.Name=="Гость","display name survives restart");
            phone.Logout();
            var intro = new Welcome();
            intro.Nick.Text="   ";
            Require(!intro.ContinueButton.IsEnabled,"empty name rejected");
            intro.Nick.Text="Мария";
            Require(intro.ContinueButton.IsEnabled && intro.DisplayName=="Мария","name input accepts Cyrillic");
            intro.Close();
            var form = new SignIn(identity, theme:Edition.Light)
                { ShowActivated = false, Opacity = 0, ShowInTaskbar = false };
            form.Loaded += (_,_) =>
            {
                form.User.Text = login;
                form.Secret.Password = password;
                Click(form.Submit);
            };
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            timeout.Tick += (_,_) => form.Close();
            timeout.Start();
            bool accepted = form.ShowDialog() == true;
            timeout.Stop();
            Require(accepted && form.Secret.Password.Length == 0 && identity.Valid(), "WPF form login and password field cleared");
            var restored = new LocalSession(root, key, clock);
            Require(restored.Restore() && restored.User?.Login == login, "restart with protected session");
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
            clock.Advance(16 * 60);
            Require(new LocalSession(root, key, clock).Restore(), "restore does not depend on 15-minute sign-in code");
            await again.Exercise(identity, signal, shots, true,
                () => clock.Advance((int)AccessPass.SessionSeconds));
            Require(!new LocalSession(root, key, clock).Restore(), "cannot restore after access expires");
            password = AccessPass.Issue(issuer, login, identity.Challenge, clock.GetUtcNow().ToUnixTimeSeconds());
            Require(identity.Login(login, password), "new password logs in");
            identity.Logout();
            Require(!new LocalSession(root, key, clock).Restore() && !File.Exists(Path.Combine(root,"windows-access.bin")),
                "logout removes saved session");
            Require(!identity.Login(login, password), "logout invalidates the previous sign-in request");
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
                Require(!CheckSession(),"react to access expiry while hidden");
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
