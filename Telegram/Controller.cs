using BlankLink.Access;
using System.Security.Cryptography;
using System.Text.Json;

namespace BlankLink.Telegram;

public sealed partial class Controller(Store store, ITelegram api, TimeProvider? clock=null)
{
    readonly TimeProvider time=clock??TimeProvider.System;
    readonly object gate=new();
    string? ticket;
    Person? candidate;
    DateTimeOffset expires;
    public event Action<Person>? CandidateReady;
    public event Action<string>? Status;
    public event Action? Changed;
    public Service? Current=>store.ReadService();
    public async Task<Service> Connect(CancellationToken ct)
    {
        var me=await api.Call("getMe",new{},ct);
        long bot=me.Num("id");
        string userName=me.Str("username");
        if(!me.Flag("is_bot")||bot<=0||!Store.ValidName(userName))throw new BotFailure("Telegram не подтвердил бота.");
        if(Current is {} prior && prior.BotId!=bot)
            throw new BotFailure("В этой базе зарегистрирован другой бот. Введите токен того же бота.");
        var hook=await api.Call("getWebhookInfo",new{},ct);
        if(hook.Str("url").Length>0)
            throw new BotFailure("У этого бота уже настроен webhook. Для Blank_link используйте отдельного бота.");
        store.Configure(bot,userName);
        return Current!;
    }
    public string BeginOwnerLink()
    {
        var service=Current;
        if(service is null||service.Active)throw new BotFailure("Привязка недоступна.");
        lock(gate)
        {
            ticket="bind_"+RandomNumberGenerator.GetHexString(48);
            candidate=null;expires=time.GetUtcNow().AddMinutes(5);
            return "https://t.me/"+service.UserName+"?start="+ticket;
        }
    }
    private bool Present(string data,Person sender)
    {
        lock(gate)
        {
            if(ticket is null||ticket!=data||time.GetUtcNow()>=expires)return false;
            ticket=null;candidate=sender;
        }
        CandidateReady?.Invoke(sender);return true;
    }
    public void CancelOwnerLink(){lock(gate){ticket=null;candidate=null;}}
    public async Task AcceptOwner(long expected,CancellationToken ct)
    {
        lock(gate)
        {
            if(candidate==null||candidate.Id!=expected||time.GetUtcNow()>=expires||
                Current is not {Active:false} service||!store.BindOwner(service.BotId,expected))
                throw new BotFailure("Подтверждение устарело. Откройте новую ссылку.");
            ticket=null;candidate=null;
        }
        Changed?.Invoke();
        await Text(expected,"<b>Blank_link</b>\nПрава владельца подтверждены. Команда /admin открывает список участников.\n\nЧтобы войти в приложение, нажмите /start и зарегистрируйтесь.",ct);
        await AdminCommands(expected,ct);
    }
    static readonly object[] Commands=[
        new{command="start",description="Регистрация и вход в Blank_link"},
        new{command="account",description="Мой логин"},
        new{command="password",description="Заменить пароль"},
        new{command="privacy",description="Данные профиля"},
        new{command="delete",description="Удалить свой аккаунт"}];
    Task AdminCommands(long user,CancellationToken ct)=>api.Call("setMyCommands",new{
        scope=new{type="chat",chat_id=user},
        commands=Commands.Prepend(new{command="admin",description="Участники Blank_link"}).ToArray()
    },ct);
    public async Task Brand(CancellationToken ct)
    {
        await api.Call("setMyName",new{name="Blank_link"},ct);
        await api.Call("setMyDescription",new{description="Создайте аккаунт Blank_link для Windows. Здесь можно получить логин и пароль, изменить пароль или удалить аккаунт."},ct);
        await api.Call("setMyShortDescription",new{short_description="Личный кабинет Blank_link для Windows"},ct);
        await api.Call("setMyCommands",new{commands=Commands},ct);
        if(Current?.OwnerId is long owner)await AdminCommands(owner,ct);
        await api.UploadPhoto(ct);
    }
    public async Task Poll(CancellationToken ct)
    {
        var service=Current??throw new BotFailure("Сначала подключите бота.");
        long next=time.GetUtcNow().ToUnixTimeSeconds()-service.OffsetDate<6*86400?service.Offset:0;
        var errors=0;
        while(!ct.IsCancellationRequested)
        {
            try
            {
                var batch=await api.Call("getUpdates",new{offset=next,timeout=27,limit=30,allowed_updates=new[]{"message","callback_query"}},ct);
                if(batch.ValueKind!=JsonValueKind.Array)throw new BotFailure("Ответ Telegram не распознан.");
                errors=0;
                foreach(var update in batch.EnumerateArray())
                {
                    ct.ThrowIfCancellationRequested();
                    long id=update.Num("update_id");
                    if(id<next)continue;
                    try{await Handle(update,ct);}
                    catch(BotFailure e)
                    {
                        Status?.Invoke(e.Message);
                        if(e.RetrySeconds>0)await Task.Delay(TimeSpan.FromSeconds(e.RetrySeconds),ct);
                    }
                    next=id+1;store.Acknowledge(service.BotId,next);
                }
                Status?.Invoke("Бот принимает сообщения");
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested){return;}
            catch(Exception e)
            {
                var msg=e as BotFailure;
                int delay=Math.Max(Math.Min(1<<Math.Min(6,++errors),60),msg?.RetrySeconds??0);
                Status?.Invoke((msg?.Message??"Проверьте доступ к локальной базе.")+" Повтор через "+delay+" с.");
                await Task.Delay(TimeSpan.FromSeconds(delay),ct);
            }
        }
    }
}
