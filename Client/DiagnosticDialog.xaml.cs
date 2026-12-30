using System.Windows;

namespace BlankLink.Client;

public partial class DiagnosticDialog : Window
{
    readonly Func<bool,Action<string>,CancellationToken,Task> check;
    CancellationTokenSource? active;
    internal DiagnosticDialog(Func<bool,Action<string>,CancellationToken,Task> check)
    {
        this.check=check;
        InitializeComponent();
        Closing+=(_,e)=>{if(active!=null){e.Cancel=true;active.Cancel();}};
    }
    void Append(string line){Report.AppendText(line+Environment.NewLine);Report.ScrollToEnd();}
    async void Run(object sender,RoutedEventArgs e)
    {
        if(active!=null){active.Cancel();return;}
        using var cancel=new CancellationTokenSource();
        SendReport.Visibility=Visibility.Collapsed;
        active=cancel;Place.IsEnabled=Full.IsEnabled=false;Go.Content="Отменить";Report.Clear();
        Status.Text="Идёт проверка…";
        try
        {
            if(!string.IsNullOrWhiteSpace(Place.Text))Append("Город / провайдер (со слов пользователя): "+Place.Text.Trim());
            await check(Full.IsChecked==true,Append,cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            Report.Text=BlankLink.Reports.ReportFormat.Wrap(Report.Text);
            Report.ScrollToHome();
            SendReport.Visibility=Visibility.Visible;
            Status.Text="Проверка завершена";
        }
        catch(OperationCanceledException){Status.Text="Проверка отменена";}
        catch(Exception ex){Append(Diagnostics.SafeError(ex));Status.Text="Проверка прервана";}
        finally{active=null;Place.IsEnabled=Full.IsEnabled=true;Go.Content="Проверить снова";}
    }
    void SendComplaint(object sender, RoutedEventArgs args)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog {
            FileName="Blank_link-report.txt", Filter="Текстовый отчёт|*.txt",
            Title="Сохраните отчёт и прикрепите его в чате @Blank_link_bot"
        };
        if (dialog.ShowDialog(this)!=true) return;
        try
        {
            System.IO.File.WriteAllText(dialog.FileName,Report.Text);
            Status.Text="Прикрепите файл в чате @Blank_link_bot и дождитесь номера жалобы.";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                $"https://t.me/{OfficialBot.Name}") { UseShellExecute=true });
        }
        catch (System.ComponentModel.Win32Exception) { Status.Text="Файл сохранён. Отправьте его вручную в @Blank_link_bot."; }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        { Status.Text="Не удалось записать файл. Выберите другую папку."; }
    }
}

public partial class MainWindow
{
    void OpenDiagnostic(object sender,RoutedEventArgs e)
    {
        if(preview || Busy || !CheckSession())return;
        var dialog=new DiagnosticDialog(async (full,write,token)=>{
            write("Blank_link "+typeof(MainWindow).Assembly.GetName().Version+" · "+DateTimeOffset.Now.ToString("u"));
            write("Активный профиль: "+(engine.Current?.Name??"прямое соединение"));
            write(await Task.Run(()=>Diagnostics.SystemInfo(package.Bin,engine.Pid),token));
            foreach(string line in await Diagnostics.Endpoints(token))write(line);
            token.ThrowIfCancellationRequested();
            if(full)
            {
                testing=true;
                CancelSoundCloudCheck();
                await StartOperation(async ct=>{
                    using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,token);
                    try{await TestAllAsync(linked.Token,write);}
                    catch(Exception ex) when(ex is not OperationCanceledException){write("Тест профилей: "+Diagnostics.SafeError(ex));}
                });
                token.ThrowIfCancellationRequested();
                write("После проверки: "+(engine.Current?.Name??"прямое соединение"));
            }
        }) { Owner=this };
        dialog.ShowDialog();
    }
}
