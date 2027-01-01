using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace BlankLink.Client;

public partial class MainWindow
{
    bool checkingRelease;

    DateTime nextReleaseCheck;
    void WatchReleases()
    {
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};
        timer.Tick+=async (_,_)=>await ShowRelease(false);
        void RefreshTimer()
        {
            timer.IsEnabled=IsVisible && IsActive && WindowState!=WindowState.Minimized && !closing;
        }
        IsVisibleChanged+=(_,_)=>RefreshTimer();
        StateChanged+=(_,_)=>RefreshTimer();
        RefreshTimer();
        Closed+=(_,_)=>timer.Stop();
        Loaded+=async (_,_)=>await ShowRelease(false);
        Activated+=async (_,_)=>{RefreshTimer();await ShowRelease(false);};
        Deactivated+=(_,_)=>RefreshTimer();
    }
    async void CheckReleaseClick(object sender,RoutedEventArgs e)=>await ShowRelease(true);
    async void PreviewUpdateClick(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        e.Handled=true;
        if(preview || closing || !IsVisible || !IsActive)return;
        try { await DownloadWindow.Preview(this); }
        catch(Exception) { SetStatus("Не удалось открыть предпросмотр обновления.",true); }
    }

    async Task ShowRelease(bool manual)
    {
        if(preview || closing || checkingRelease || Busy || WindowState==WindowState.Minimized || !IsVisible)return;
        if(!manual && (!IsActive || DateTime.UtcNow<nextReleaseCheck))return;
        nextReleaseCheck=DateTime.UtcNow.AddMinutes(30);
        checkingRelease=true;
        try
        {
            var info=await ReleaseUpdate.Latest();
            if(closing || Busy || !IsVisible)return;
            if(!ReleaseUpdate.Newer(info)){
                if(manual && IsActive && MessageBox.Show(this,
                    $"Установлена актуальная версия {ReleaseUpdate.Installed.ToString(3)}.\nПоказать анимацию обновления?",
                    "Обновления",MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes)
                    await DownloadWindow.Preview(this);
                return;
            }
            AvailableRelease.Content="Обновить до "+info.Version;
            AvailableRelease.Visibility=Visibility.Visible;
            if(!manual || !IsActive)return;
            if(MessageBox.Show(this,$"Версия {info.Version} доступна. Остановить профиль и перейти к обновлению?",
                "Обновить Blank_link",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            // Explorer starts the portable launcher in the interactive user's normal security context.
            var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")){UseShellExecute=false};
            start.ArgumentList.Add(Environment.ProcessPath!);
            ReleaseUpdate.RequestInstall();
            using var child=Process.Start(start)??throw new IOException("Не удалось перезапустить клиент.");
            Quit();
        }
        catch(Exception ex){if(manual&&IsActive&&!closing)MessageBox.Show(this,ClientError.Describe(ex,update:true),"Не удалось проверить обновления");}
        finally{checkingRelease=false;}
    }
}
