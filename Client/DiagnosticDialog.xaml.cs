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
        active=cancel;Place.IsEnabled=Full.IsEnabled=false;Go.Content="Отменить";Report.Clear();
        Status.Text="Идёт проверка…";
        try
        {
            if(!string.IsNullOrWhiteSpace(Place.Text))Append("Город / провайдер (со слов пользователя): "+Place.Text.Trim());
            await check(Full.IsChecked==true,Append,cancel.Token);
            cancel.Token.ThrowIfCancellationRequested();
            try{Clipboard.SetText(Report.Text);Status.Text="Отчёт скопирован";}
            catch(System.Runtime.InteropServices.COMException){Report.SelectAll();Report.Focus();Status.Text="Буфер занят. Нажмите Ctrl+C.";}
        }
        catch(OperationCanceledException){Status.Text="Проверка отменена";}
        catch(Exception ex){Append(Diagnostics.SafeError(ex));Status.Text="Проверка прервана";}
        finally{active=null;Place.IsEnabled=Full.IsEnabled=true;Go.Content="Проверить снова";}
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
