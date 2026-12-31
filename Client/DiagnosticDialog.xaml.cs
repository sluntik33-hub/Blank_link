using BlankLink.Reports;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace BlankLink.Client;

public partial class DiagnosticDialog : Window
{
    readonly Func<bool,Action<string>,CancellationToken,Task> check;
    CancellationTokenSource? active;
    internal DiagnosticDialog(Func<bool,Action<string>,CancellationToken,Task> check)
    {
        this.check=check;
        InitializeComponent();
        Problem.ItemsSource=new[]{"Общая проверка","Discord — обрыв голоса","Discord — скачки задержки",
            "Discord — вылет приложения","YouTube","SoundCloud","Запуск профиля"};
        Problem.SelectedIndex=0;
        Problem.SelectionChanged+=(_,_)=>ResetReport();
        Place.TextChanged+=(_,_)=>ResetReport();
        Full.Checked+=(_,_)=>ResetReport();
        Full.Unchecked+=(_,_)=>ResetReport();
        Closing+=(_,e)=>{if(active!=null){e.Cancel=true;active.Cancel();}};
    }
    void ResetReport()
    {
        if(active!=null)return;
        if(Report.Text.Length==0)
        {
            Status.Text=Full.IsChecked==true?"Сравнение временно прервёт соединение.":"Проверка без смены профиля.";
            return;
        }
        SendReport.Visibility=Visibility.Collapsed;
        Report.Clear();
        Status.Text="Параметры изменились. Запустите проверку снова.";
    }
    internal static bool ValidPlace(string value)
    {
        if(value.Length>100 || !Regex.IsMatch(value,@"\A[\p{L}\p{M}0-9 .,'’()\-+]*\z"))return false;
        const string privateData=@"(?:\d[\s()+.\-]*){7}|(?:\d{1,3}\.){3}\d{1,3}|(?:[A-Za-z0-9-]+\.)+[A-Za-z]{2,}\b|\bbl-[A-Za-z0-9]{6,}|[A-Za-z0-9]{20,}";
        return !Regex.IsMatch(value,privateData,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    void Append(string line){Report.AppendText(line+Environment.NewLine);Report.ScrollToEnd();}
    bool FinishReport()
    {
        string wrapped=ReportFormat.Wrap(Report.Text);
        if(!ReportFormat.Read(wrapped,out _))return false;
        Report.Text=wrapped;
        Report.ScrollToHome();
        SendReport.Visibility=Visibility.Visible;
        return true;
    }
    async void Run(object sender,RoutedEventArgs e)
    {
        if(active!=null){active.Cancel();return;}
        var place=Place.Text.Trim();
        if(!ValidPlace(place))
        {
            Place.Focus();
            Status.Text="Оставьте только город и провайдера без адресов, ссылок и контактов.";
            return;
        }
        using var cancel=new CancellationTokenSource();
        SendReport.Visibility=Visibility.Collapsed;
        active=cancel;Problem.IsEnabled=Place.IsEnabled=Full.IsEnabled=false;Go.Content="Отменить";Report.Clear();
        Status.Text="Проверяем сеть и нагрузку на ПК…";
        try
        {
            if(place.Length>0)Append("Город / провайдер (со слов пользователя): "+place);
            await check(Full.IsChecked==true,line=>{
                if(line.StartsWith("Активный профиль: ",StringComparison.Ordinal))line+=" · Симптом: "+Problem.SelectedItem;
                if(line.StartsWith("github.com · ",StringComparison.Ordinal) && Full.IsChecked==true)
                    Status.Text="Сравниваем профили…";
                Append(line);
            },cancel.Token);
            Status.Text=FinishReport()
                ? (cancel.IsCancellationRequested?"Сравнение отменено. Собранные данные доступны.":"Отчёт готов. Проверьте его перед отправкой.")
                : "Отчёт неполный. Повторите проверку.";
        }
        catch(OperationCanceledException){Status.Text="Проверка отменена";}
        catch(Exception ex){Append(Diagnostics.SafeError(ex));Status.Text="Проверка прервана";}
        finally{active=null;Problem.IsEnabled=Place.IsEnabled=Full.IsEnabled=true;Go.Content="Проверить снова";}
    }
    void SendComplaint(object sender, RoutedEventArgs args)
    {
        if(active!=null || !ReportFormat.Read(Report.Text,out var number))return;
        var dialog = new Microsoft.Win32.SaveFileDialog {
            FileName=$"Blank_link-{number}.txt", Filter="Текстовый отчёт|*.txt",
            DefaultExt=".txt",AddExtension=true,OverwritePrompt=true,ValidateNames=true,
            Title="Сохраните отчёт и прикрепите его в чате @Blank_link_bot"
        };
        if (dialog.ShowDialog(this)!=true) return;
        if(!System.IO.Path.GetExtension(dialog.FileName).Equals(".txt",StringComparison.OrdinalIgnoreCase) ||
            System.IO.Path.GetFileName(dialog.FileName).Contains(':'))
        { Status.Text="Сохраните отчёт с расширением .txt."; return; }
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
            write("Активный профиль: "+(engine.Current?.DisplayName??"прямое соединение"));
            string bin=package.Bin;
            int? ownedPid=engine.Pid;
            foreach(string line in await Task.Run(()=>Diagnostics.CaptureAsync(bin,ownedPid,token),token))
                write(line.StartsWith("winws2: ",StringComparison.Ordinal) && engine.LastInterruption is {} last
                    ? line+" · последний сбой за сеанс: "+last : line);
            token.ThrowIfCancellationRequested();
            if(full)
            {
                testing=true;
                CancelSoundCloudCheck();
                await StartOperation(async ct=>{
                    using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,token);
                    try{await TestAllAsync(linked.Token,write);}
                    catch(OperationCanceledException) when(linked.IsCancellationRequested){write("Тест профилей: сравнение отменено");}
                    catch(Exception ex) when(ex is not OperationCanceledException){write("Тест профилей: "+Diagnostics.SafeError(ex));}
                });
                write("После проверки: "+(engine.Current?.DisplayName??"прямое соединение"));
            }
        }) { Owner=this };
        dialog.ShowDialog();
    }
}
