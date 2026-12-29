using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using BlankLink.Shell;
namespace BlankLink.Client;

public partial class MainWindow
{
    TrayMenu? shell;
    LocalSession? account;
    DispatcherTimer? checkTimer;
    bool quit;
    int readFailures;

    void EnableTray(LocalSession identity,EventWaitHandle? wake)
    {
        account=identity;
        string name=account.User?.Name??"Аккаунт";
        AccountLabel.Text=string.IsNullOrWhiteSpace(name)?"Аккаунт":name;
        UserButton.ToolTip="Выйти из аккаунта";
        AutomationProperties.SetName(UserButton,"Выйти из аккаунта");
        shell=new TrayMenu(this,"Blank_link",Quit,wake);
        checkTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(45)};
        checkTimer.Tick+=(_,_)=>CheckSession();
        checkTimer.Start();
    }
    bool CheckSession()
    {
        if(account==null||closing||quit)return false;
        try
        {
            if(account.Valid()){readFailures=0;return true;}
        }
        catch
        {
            SetStatus("Не удалось проверить вход. Повторим через 45 секунд.",true);
            if(++readFailures<3)return false;
        }
        // A password change or deletion also invalidates a hidden running instance.
        Quit();
        return false;
    }
    void UserClick(object sender,RoutedEventArgs e)
    {
        if(account==null||closing||quit)return;
        if(MessageBox.Show(this,"Завершить сеанс на этом ПК? Подключение будет остановлено, а Blank_link закроется.",
            "Выйти из аккаунта",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        try{account.Logout();Quit();}
        catch{SetStatus("Не удалось завершить сеанс. Повторите попытку.",true);}
    }
    void Quit(){quit=true;Close();}
    protected override void OnClosed(EventArgs e)
    {
        checkTimer?.Stop();
        shell?.Dispose();
        base.OnClosed(e);
    }
}
