using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BlankLink.Reports;
using static BlankLink.Client.App;

namespace BlankLink.Client;

public partial class App
{
    internal static async Task ProfileChecks(string destination)
    {
        Directory.CreateDirectory(destination);
        using var pack = new Package(false);
        var candidates=pack.Candidates;
        Require(pack.Profiles.Length==10 && candidates.GroupBy(s=>s.Alt).Select(g=>g.Key).Order()
            .SequenceEqual(Enumerable.Range(4,11)), "ten names, ALT4 through ALT14");
        Require(candidates.Length==22 && candidates.GroupBy(s=>s.Alt).All(g=>g.Select(s=>s.Reserve).Distinct().Count()==2),
            "one primary and one reserve for each base");
        Require(candidates.All(s=>s.Arguments.Contains("--wf-raw-filter="+Package.VoiceFilter) &&
            !s.Arguments.Any(a=>a.Contains("GameFilter")||a.Contains('%'))), "no placeholder filters");
        var good=new Measurement(4,4,130,35,new SoundCloudStatus(true,true,true,true,260)
        { ProbeDetails="soundcloud.com HTTP 200 | api-v2.soundcloud.com Tls13 | a-v2.sndcdn.com Tls13 | playback.media-streaming.soundcloud.cloud Tls13" })
        { GatewayOk=true, TcpSuccess=3, TcpSpread=4, YouTubeSpread=20, EndpointDetail="YouTube сайт 2/2, CDN 2/2 · Discord API 2/2, HTTPS 1/1" };
        var unstable=good with {DiscordTcp=20,TcpSpread=420,YouTubeMilliseconds=105,YouTubeSpread=620};
        var blocked=good with {Discord=3,GatewayOk=false,DiscordTcp=1};
        var rows=pack.Profiles.Select(p=>new ProfileRow(p)).ToArray();
        foreach(var row in rows)
        {
            foreach(var variant in candidates.Where(s=>s.Name==row.Name))row.Remember(variant,variant.Reserve?good:unstable);
            row.SelectBest();
        }
        Require(rows.All(r=>r.Profile.Reserve && r.Result==good),"spikes outweigh a small median advantage");
        var bad=new ProfileRow(pack.Profiles[0]);
        bad.Update(blocked);
        Require(!Ranking.Available(blocked) && ProfileRow.BestForDiscord([bad])==null &&
                Ranking.Sort([bad,rows[1]])[0]==rows[1],"missing Gateway Hello precludes Discord recommendation");
        var denied=good with {TcpSuccess=1};
        Require(!Ranking.Available(denied),"reject a single lucky TCP probe");
        Require(!Ranking.Available(good with { GatewayOk = null }) &&
                !Ranking.Available(good with { TcpSuccess = 0 }),"do not treat missing gateway or timing evidence as success");
        Require(rows.All(row => row.StatusOf(row.Profile).Contains("4/4") &&
                row.DetailOf(row.Profile)?.Contains("35 мс") == true),"variant details use that variant's measurements");
        var text=await Diagnostics.CaptureAsync(pack.Bin,null,CancellationToken.None);
        string body=string.Join("\r\n",new[]{"Blank_link 4.8.0.0 · "+DateTimeOffset.UtcNow.ToString("u"),
            "Активный профиль: прямое соединение · Симптом: Discord — обрыв голоса"}.Concat(text));
        Require(ReportFormat.Read(ReportFormat.Wrap(body),out _),"brief report with network, driver and Windows counters");
        string complete=ReportFormat.Wrap(body+"\r\nНапрямую: "+good.Summary+"\r\n"+string.Join("\r\n",rows.Select(r=>r.ReportLine()))+"\r\nПосле проверки: прямое соединение");
        Require(ReportFormat.Read(complete,out _) && Encoding.UTF8.GetByteCount(complete)<=65536 &&
                complete.Contains("выбран ALT7 · резерв") && !ReportFormat.Read(complete+"changed",out _),
                "22 results with selected strategy fit one verified Telegram report");
        Require(!complete.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),StringComparison.OrdinalIgnoreCase) &&
                !complete.Contains(pack.Bin) && !DiagnosticDialog.ValidPlace("123.45.67.89") &&
                !DiagnosticDialog.ValidPlace("@account") && DiagnosticDialog.ValidPlace("Подольск, провайдер"),
                "no account path, contact or IP in complaint fixture");
        foreach(var edition in new[]{Edition.Dark,Edition.Light,Edition.Rgb})
        {
            var window=new MainWindow(edition){ShowInTaskbar=false,ShowActivated=false,Opacity=0};
            try{window.TestChoices(destination,edition,good);}
            finally{window.Close();}
        }
    }
}

public partial class MainWindow
{
    internal void TestChoices(string directory, Edition theme, Measurement sample)
    {
        var row=rows[0];
        testing = true;
        var checking = rows.Single(option => option.Name == "Даша");
        Choose(checking);
        SetStatus(ProfileTestStatus(6, package.Candidates.Length, checking.Name));
        Render();
        Require(TestStatus.Text=="Проверка 6 из 22 · Даша" &&
                VariantButton.Visibility==Visibility.Collapsed, "test progress shows only the profile name and count");
        Progress.Maximum = package.Candidates.Length + 1;
        Progress.Value = 6;
        Progress.Visibility = Visibility.Visible;
        var root = (FrameworkElement)Content;
        var compact = new Size(MinWidth, MinHeight);
        root.Measure(compact);
        root.Arrange(new Rect(compact));
        Save(this, directory, "test-progress-" + theme);
        Progress.Visibility = Visibility.Collapsed;
        testing = false;
        Choose(row);
        Render();
        Require(VariantButton.Visibility==Visibility.Visible, "ALT control returns when the test ends");
        foreach(var variant in package.Candidates.Where(p=>p.Name==row.Name))row.Remember(variant,sample);
        var first=BuildChoices(row);
        Require(first is not null && VariantChoices.Children.Count==4,"all variants available for first row");
        var view=(FrameworkElement)Variants.Child;
        view.Resources=Resources;
        view.Measure(new Size(395,600));
        view.Arrange(new Rect(view.DesiredSize));
        view.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth),(int)Math.Ceiling(view.ActualHeight),96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var output=new PngBitmapEncoder();
        output.Frames.Add(BitmapFrame.Create(bmp));
        using(var file=File.Create(Path.Combine(directory,"variants-"+theme+".png")))output.Save(file);
        Click((Button)VariantChoices.Children[3]);
        Require(row.Profile.Alt==13 && row.Profile.Reserve && row.Result==sample,"alternate selection restores its own measurements");
    }
}
