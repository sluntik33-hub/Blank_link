using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using BlankLink.Access;
using BlankLink.Shell;
using BlankLink.Telegram;

namespace BlankLink.Owner;

internal partial class Dashboard:Window
{
    readonly Store? store;
    readonly TrayMenu? tray;
    readonly string tokenPath="";
    readonly CancellationTokenSource lifetime=new();
    CancellationTokenSource? listener;
    Transport? api;
    Task? pending;
    Controller? controller;
    Person? candidate;
    bool exiting,busy;
    string? networkError;

    internal Dashboard(Store? store,EventWaitHandle? restore)
    {
        InitializeComponent();
        this.store=store;
        if(store is null)return;
        tokenPath=Path.Combine(store.Folder,"telegram.bin");
        Height=Math.Min(Height,Math.Max(MinHeight,SystemParameters.WorkArea.Height-20));
        tray=new TrayMenu(this,"Blank_link Bot",Quit,restore);
        Loaded+=async (_,_)=>{
            var secret=Vault.Read(tokenPath);
            if(!string.IsNullOrEmpty(secret))await Execute(()=>Start(secret,false));
        };
    }

    void ReportLine(string s,bool warning=false)
    {
        Report.Text=s;
        Report.Foreground=warning?new SolidColorBrush(Color.FromRgb(255,169,143)):new SolidColorBrush(Color.FromRgb(165,202,255));
    }
    void Later(Action a)
    {
        if(!exiting&&!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>{if(!exiting)a();}));
    }
    async Task Execute(Func<Task> action)
    {
        if(busy||exiting)return;
        busy=true;
        ConnectButton.IsEnabled=Bind.IsEnabled=Approve.IsEnabled=Reject.IsEnabled=Change.IsEnabled=ApplyBrand.IsEnabled=false;
        try{await action();}
        catch(OperationCanceledException) when(lifetime.IsCancellationRequested){}
        catch(BotFailure e){ReportLine(e.Message,true);}
        catch(Exception){ReportLine("Не удалось выполнить действие. Проверьте подключение и доступ к локальной базе.",true);}
        finally
        {
            busy=false;
            ConnectButton.IsEnabled=Bind.IsEnabled=Approve.IsEnabled=Reject.IsEnabled=Change.IsEnabled=ApplyBrand.IsEnabled=true;
            UpdatePanel();
        }
    }
    async Task Start(string token,bool manual)
    {
        if(store is null)return;
        ReportLine("Проверяем токен в Telegram…");
        var link=new Transport(token);
        var bot=new Controller(store,link);
        try
        {
            await bot.Connect(lifetime.Token);
            if(manual)Vault.Write(tokenPath,token);
        }
        catch{link.Dispose();throw;}
        if(exiting){link.Dispose();return;}
        controller=bot;api=link;
        Secret.Clear();
        controller.CandidateReady+=p=>Later(()=>{
            if(bot!=controller)return;
            candidate=p;
            UpdatePanel();
            tray?.Restore();
            ReportLine("Сверьте ID с сообщением в Telegram. Подтвердите только свой аккаунт.");
        });
        controller.Changed+=()=>Later(()=>{if(controller==bot)UpdatePanel();});
        controller.Status+=message=>Later(()=>{
            if(bot!=controller)return;
            if(message=="Бот принимает сообщения")
            {
                if(networkError!=null&&Report.Text==networkError)ReportLine(message);
                networkError=null;
                tray?.Text("Blank_link Bot · в сети");
            }
            else
            {
                networkError=message;ReportLine(message,true);
                tray?.Text("Blank_link Bot · повтор подключения");
            }
        });
        var cancel=listener=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        pending=Task.Run(()=>bot.Poll(cancel.Token));
        ReportLine(bot.Current?.Active==true?"Бот в сети. Крестик скроет окно в трей.":"Бот подключён. Назначьте владельца.");
        UpdatePanel();
    }

    void UpdatePanel()
    {
        if(exiting)return;
        Service? service;
        try{service=controller?.Current;}
        catch{ReportLine("База временно недоступна.",true);return;}
        bool connected=service!=null;
        SetupPane.Visibility=connected?Visibility.Collapsed:Visibility.Visible;
        Change.Visibility=ApplyBrand.Visibility=connected?Visibility.Visible:Visibility.Collapsed;
        OwnerPane.Visibility=service is {Active:false}?Visibility.Visible:Visibility.Collapsed;
        OnlinePane.Visibility=service is {Active:true}?Visibility.Visible:Visibility.Collapsed;
        if(!connected)
        {
            TitleLine.Text="Подключение бота";
            Lead.Text="Этот компьютер будет принимать регистрации, пока запущен Blank_link Bot.";
            return;
        }
        TitleLine.Text="Blank_link";
        Lead.Text="@"+service!.UserName+"  ·  "+(service.Active?"Владелец назначен":"Ожидает владельца");
        bool match=candidate!=null;
        OwnerBox.Visibility=Reject.Visibility=Approve.Visibility=match?Visibility.Visible:Visibility.Collapsed;
        Bind.Visibility=match?Visibility.Collapsed:Visibility.Visible;
        OwnerInfo.Text=match?$"Telegram ID   {candidate!.Id}\n{candidate.Name}   {candidate.Handle}":"";
        if(service.Active)
        {
            try{Stats.Text=$"Участников   {store!.Count()}     ·     ID владельца   {service.OwnerId}";}
            catch{Stats.Text="Статистика временно недоступна.";}
        }
    }
    async Task Stop()
    {
        var running=pending;
        var source=listener;
        var connection=api;
        listener=null;pending=null;api=null;
        candidate=null;controller?.CancelOwnerLink();controller=null;
        if(source!=null)await source.CancelAsync();
        if(running!=null)try{await running;}catch(Exception){/* Closing or replacing the same owner token. */}
        connection?.Dispose();source?.Dispose();
    }
    void Browse(string url)
    {
        try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
        catch{ReportLine("Не удалось открыть Telegram. Проверьте браузер по умолчанию.",true);}
    }
    void BotFather(object sender,RoutedEventArgs e)=>Browse("https://t.me/BotFather");
    void OpenTelegram(object sender,RoutedEventArgs e)
    {
        if(controller?.Current is {} s && Store.ValidName(s.UserName))Browse("https://t.me/"+s.UserName);
    }
    async void Connect(object sender,RoutedEventArgs e)
    {
        string token=Secret.Password.Trim();Secret.Clear();
        await Execute(()=>Start(token,true));
    }
    async void ChangeToken(object sender,RoutedEventArgs e)
    {
        await Execute(async()=>{
            await Stop();ReportLine("Вставьте новый токен того же бота. База и права владельца сохранятся.");
        });
    }
    async void Branding(object sender,RoutedEventArgs e)
    {
        await Execute(async()=>{
            if(controller is null)return;
            ReportLine("Обновляем название, описание, команды и аватар…");
            await controller.Brand(lifetime.Token);
            ReportLine("Telegram принял оформление Blank_link и список команд.");
        });
    }
    void LinkOwner(object sender,RoutedEventArgs e)
    {
        if(controller is null)return;
        try
        {
            var url=controller.BeginOwnerLink();
            Bind.Content="Открыть новую ссылку";
            ReportLine("В Telegram нажмите «Старт». Ссылка действует пять минут. Не пересылайте её.");
            Browse(url);
        }
        catch{ReportLine("Не удалось создать ссылку. Проверьте подключение.",true);}
    }
    async void ApproveOwner(object sender,RoutedEventArgs e)
    {
        if(controller==null||candidate==null)return;
        await Execute(async()=>{
            await controller.AcceptOwner(candidate.Id,lifetime.Token);
            candidate=null;
            ReportLine("Владелец подтверждён. Теперь откройте бота и нажмите /start.");
        });
    }
    void RejectOwner(object sender,RoutedEventArgs e)
    {
        candidate=null;controller?.CancelOwnerLink();UpdatePanel();ReportLine("Запрос отклонён. Откройте новую ссылку.");
    }
    void HideBot(object sender,RoutedEventArgs e)=>Close();
    void Minimize(object sender,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void ExitNow(object sender,RoutedEventArgs e)=>Quit();
    void ClosingApp(object? sender,CancelEventArgs e)
    {
        if(exiting||tray is null)return;
        e.Cancel=true;tray.Hide();
    }
    async void Quit()
    {
        if(exiting)return;
        exiting=true;
        tray?.Dispose();lifetime.Cancel();
        await Stop();
        Close();
    }
    protected override void OnClosed(EventArgs e)
    {
        tray?.Dispose(); lifetime.Cancel();api?.Dispose();base.OnClosed(e);
    }
}
