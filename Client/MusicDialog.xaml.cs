using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace BlankLink.Client;

public partial class MainWindow
{
    private void OpenMusic(object sender,RoutedEventArgs args)
    {
        if(preview || Busy || !CheckSession())return;
        var dialog=new MusicDialog(edition,visualStyle,engine.Current?.Name) { Owner=this };
        dialog.ShowDialog();
    }
}

public partial class MusicDialog : Window
{
    readonly CancellationTokenSource lifetime=new();
    internal MusicDialog(Edition edition, StyleInfo style, string? profile)
    {
        InitializeComponent();
        Palette.Apply(Resources,edition,style);
        Current.Text=profile??"Прямое соединение";
        Closed+=(_,_)=>{lifetime.Cancel();lifetime.Dispose();};
    }

    async void Compare(object sender,RoutedEventArgs args)
    {
        var token=lifetime.Token;
        Check.IsEnabled=false;
        SystemScore.Text=GoogleScore.Text=CloudflareScore.Text="Проверяем…";
        Advice.Text="Дождитесь ответов. Наведите мышь на результат для подробностей.";
        try
        {
            var results=await Task.WhenAll(Measure(MusicDns.Windows,SystemScore,token),
                Measure(MusicDns.Google,GoogleScore,token),Measure(MusicDns.Cloudflare,CloudflareScore,token));
            token.ThrowIfCancellationRequested();
            if(results[0].Complete)
                Advice.Text="Через Windows доступны все четыре узла. Откройте плеер и проверьте воспроизведение.";
            else if(results[1].Complete || results[2].Complete)
            {
                string provider=results[1].Complete?"Google":"Cloudflare";
                Advice.Text=$"В настройках браузера найдите «Безопасный DNS», выберите {provider} и перезапустите браузер. Проверьте трек в плеере.";
            }
            else
                Advice.Text="Попробуйте плеер с текущим профилем. Если трек не играет, смените профиль и повторите проверку.";
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested) { }
        catch(Exception ex){Advice.Text=Diagnostics.SafeError(ex);}
        finally { Check.IsEnabled=true; }
    }

    static async Task<SoundCloudStatus> Measure(MusicDns mode,TextBlock output,CancellationToken token)
    {
        var result=await SoundCloud.CheckWithDnsAsync(mode,token);
        token.ThrowIfCancellationRequested();
        output.Text=$"{result.Count}/4    {result.Detail}";
        output.ToolTip=result.ProbeDetails;
        output.SetResourceReference(ForegroundProperty,result.Complete?"Accent":"Ink");
        return result;
    }

    void Site(object sender,RoutedEventArgs args)
    {
        try { Process.Start(new ProcessStartInfo("https://soundcloud.com/"){UseShellExecute=true})?.Dispose(); }
        catch(Exception) { Advice.Text="Откройте https://soundcloud.com/ в браузере."; }
    }

    private static FileStream? page;
    internal static string PlayerFile()
    {
        if(page!=null)return page.Name;
        string path=Path.Combine(Path.GetTempPath(),$"Blank_link-SoundCloud-{Guid.NewGuid():N}.html");
        using var source=typeof(MusicDialog).Assembly.GetManifestResourceStream("SoundCloud.html")
            ??throw new FileNotFoundException();
        var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,4096,FileOptions.DeleteOnClose);
        try
        {
            source.CopyTo(file);
            file.Flush();
            page=file;
            return path;
        }
        catch {file.Dispose();throw;}
    }

    void Play(object sender,RoutedEventArgs args)
    {
        try
        {
            string path=PlayerFile();
            var open=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"))
                {UseShellExecute=false};
            open.ArgumentList.Add(path);
            Process.Start(open)?.Dispose();
        }
        catch(Exception){Advice.Text="Не удалось открыть плеер. Проверьте, какой браузер выбран для HTML в Windows.";}
    }
}
