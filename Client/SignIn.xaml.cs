using System.Windows;
using System.IO;
using System.Diagnostics;
using System.Windows.Media;
using BlankLink.Access;

namespace BlankLink.Client;

internal sealed class LocalSession(Store store)
{
    private readonly string path=Path.Combine(store.Folder,"desktop.bin");
    private string? token;
    internal Account? User {get;private set;}
    internal string? BotName=>store.ReadService() is {Active:true} bot && Store.ValidName(bot.UserName)?bot.UserName:null;
    internal bool Restore()
    {
        token=Vault.Read(path);
        return Valid();
    }
    internal bool Valid()
    {
        User=store.Verify(token);
        return User!=null;
    }
    internal bool Login(string username,string pass)
    {
        if(BotName is null)return false;
        var grant=store.Login(username,pass);
        if(grant==null)return false;
        try{Vault.Write(path,grant.Token);}
        catch{store.EndSession(grant.Token);throw;}
        User=grant.Account;token=grant.Token;return true;
    }
    internal void Logout()
    {
        store.EndSession(token);
        token=null;User=null;
        if(File.Exists(path))File.Delete(path);
    }
}

public partial class SignIn:Window
{
    readonly LocalSession? session;
    string? handle;
    bool signing;
    internal SignIn(LocalSession? session,string? previewName=null,Edition? theme=null)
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
        State(previewName??session?.BotName);
        Loaded+=(_,_)=>User.Focus();
        Closing+=(_,e)=>{if(signing)e.Cancel=true;};
    }
    void State(string? name)
    {
        handle=name;
        bool ready=name!=null;
        User.IsEnabled=Secret.IsEnabled=Submit.IsEnabled=ready;
        Telegram.Content=ready?"Открыть @"+name:"Проверить подключение бота";
        Hint.Text=ready?"Для регистрации нажмите в боте «Старт», затем «Получить логин и пароль».":"На этом ПК ещё нет бота. Откройте Blank_link.Bot.exe и подтвердите владельца.";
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
            State(session.BotName);
            if(handle!=null)Process.Start(new ProcessStartInfo("https://t.me/"+handle+"?start=windows"){UseShellExecute=true});
            else Error("Бот пока не подключён к этой учётной записи Windows.");
        }
        catch{Error("Не удалось открыть Telegram. Перейдите к боту вручную.");}
    }
    private async void Verify(object sender,RoutedEventArgs e)
    {
        if(session==null||signing)return;
        string login=User.Text.Trim(),password=Secret.Password.Trim();
        if(login.Length==0||password.Length==0){Error("Введите логин и пароль из Telegram.");return;}
        signing=true;Submit.IsEnabled=false;Submit.Content="Проверка…";
        bool ok=false;
        try
        {
            ok=await Task.Run(()=>session.Login(login,password));
            if(!ok)Error("Проверьте логин и пароль. После пяти ошибок подождите 90 секунд.");
        }
        catch{Error("Локальная база недоступна. Проверьте права Windows и повторите вход.");}
        finally{signing=false;Secret.Clear();Submit.Content="Войти";Submit.IsEnabled=true;}
        if(ok)DialogResult=true;
        else Secret.Focus();
    }
}
