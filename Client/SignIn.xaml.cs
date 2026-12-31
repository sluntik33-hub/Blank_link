using System.Windows;
using System.Diagnostics;
using System.Windows.Media;

namespace BlankLink.Client;

public partial class SignIn:Window
{
    readonly LocalSession? session;
    bool signing;
    internal SignIn(LocalSession? session,Edition? theme=null)
    {
        InitializeComponent();
        this.session=session;
        var scene=StyleInfo.All.FirstOrDefault(x=>(int)x.Id==Palette.ReadInt("Scene"))??StyleInfo.All[0];
        Palette.Apply(Resources,theme??Palette.Read(),scene);
        if(session is not null)
        {
            double scale=Math.Min(1,Math.Min((SystemParameters.WorkArea.Height-12)/Height,(SystemParameters.WorkArea.Width-12)/Width));
            if(scale<1&&scale>0)
            {
                ((FrameworkElement)Content).LayoutTransform=new ScaleTransform(scale,scale);
                Width*=scale;Height*=scale;
            }
        }
        Loaded+=(_,_)=>User.Focus();
        Closing+=(_,e)=>{if(signing)e.Cancel=true;};
        Closed+=(_,_)=>Secret.Clear();
    }
    void Error(string text)
    {
        Notice.SetResourceReference(ForegroundProperty,"Alert");
        Notice.Text=text;
    }
    private void OpenBot(object sender,RoutedEventArgs e)
    {
        if(session==null)return;
        try
        {
            Process.Start(new ProcessStartInfo(session.BotLink){UseShellExecute=true});
        }
        catch{Error("Не удалось открыть Telegram. Проверьте браузер по умолчанию и нажмите кнопку ещё раз.");}
    }
    private async void Verify(object sender,RoutedEventArgs e)
    {
        if(session==null||signing)return;
        string login=User.Text.Trim(),password=Secret.Password.Trim();
        if(login.Length==0||password.Length==0){Error("Введите логин и пароль из Telegram.");return;}
        signing=true;Submit.IsEnabled=false;Submit.Content="Проверка…";
        Secret.Clear();
        User.IsEnabled=Secret.IsEnabled=false;
        bool ok=false;
        try
        {
            ok=await Task.Run(()=>session.Login(login,password));
            if(!ok)Error("Данные не подошли. Получите свежий пароль у @Blank_link_bot и проверьте логин.");
        }
        catch{Error("Не удалось сохранить вход. Проверьте доступ к профилю Windows.");}
        finally
        {
            password=string.Empty;
            signing=false;
            Submit.Content="Войти";
            User.IsEnabled=Secret.IsEnabled=Submit.IsEnabled=true;
        }
        if(ok)DialogResult=true;
        else Secret.Focus();
    }
}
