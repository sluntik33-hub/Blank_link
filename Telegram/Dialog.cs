using BlankLink.Access;
using System.Net;
using System.Text;
using System.Text.Json;

namespace BlankLink.Telegram;
public sealed partial class Controller
{
    static string Clean(string s,int max=90)
    {
        var filtered=new StringBuilder();
        foreach(var ch in s.EnumerateRunes())
        {
            if(filtered.Length+ch.Utf16SequenceLength>max)break;
            if(Rune.IsControl(ch)||Rune.GetUnicodeCategory(ch)==System.Globalization.UnicodeCategory.Format)continue;
            filtered.Append(ch.ToString());
        }
        return filtered.ToString().Trim();
    }
    static string H(string s)=>WebUtility.HtmlEncode(s);
    static string D(long? at)=>at is long seconds ?
        DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime.ToString("dd.MM.yyyy HH:mm"):"ещё не входил";
    static object Key(string label,string code)=>new{text=label,callback_data=code};
    Task Text(long id,string content,CancellationToken cancel,params object[][] rows)
    {
        var body=new Dictionary<string,object>
        {
            ["chat_id"]=id, ["text"]=content, ["parse_mode"]="HTML",["protect_content"]=true,
            ["link_preview_options"]=new{is_disabled=true}
        };
        if(rows.Length>0)body["reply_markup"]=new{inline_keyboard=rows};
        return api.Call("sendMessage",body,cancel);
    }
    const string Disclosure="После регистрации в базе владельца сохраняются ваш Telegram ID, имя, фамилия, @username, отметка Premium, логин и даты регистрации и входа. Владелец также сможет посмотреть доступные Telegram фото, описание и публичные ссылки. Удалить запись можно командой /delete.";
    const string Help="Введите эти данные в окне входа Blank_link на компьютере с локальной базой. Не пересылайте пароль. Если потеряете его, нажмите /password.";

    public async Task Handle(JsonElement update,CancellationToken ct)
    {
        var cb=update.Get("callback_query");
        bool button=cb.ValueKind==JsonValueKind.Object;
        var msg=button?cb.Get("message"):update.Get("message");
        var chat=msg.Get("chat");var from=(button?cb:msg).Get("from");
        long id=from.Num("id");
        if(id<=0||from.Flag("is_bot")||chat.Str("type")!="private"||chat.Num("id")!=id)return;
        if(button)
        {
            try{await api.Call("answerCallbackQuery",new{callback_query_id=cb.Str("id")},ct);}
            catch(BotFailure){/* The keyboard can outlive Telegram's acknowledgement timeout. */}
        }
        string raw=button?cb.Str("data"):msg.Str("text").Trim();
        if(raw.Length==0||raw.Length>240)return;
        var words=raw.Split(' ',2,StringSplitOptions.RemoveEmptyEntries);
        if(words.Length==0)return;
        string act=button?raw:words[0].Split('@')[0].ToLowerInvariant();
        var profile=new Person(id,Clean(from.Str("first_name")),Clean(from.Str("last_name")),
            Store.ValidName(from.Str("username"))?from.Str("username"):"",from.Flag("is_premium"));
        var service=Current;
        if(service is null)return;
        if(!button&&act=="/start"&&words.Length==2&&words[1].StartsWith("bind_",StringComparison.Ordinal))
        {
            bool valid=!service.Active&&Present(words[1],profile);
            await Text(id,valid?"Подтвердите свой Telegram ID <code>"+id+"</code> в окне Blank_link на компьютере владельца.":"Ссылка недействительна или уже использована.",ct);
            return;
        }
        if(!service.Active){await Text(id,"Blank_link ещё настраивается. Вернитесь чуть позже.",ct);return;}
        var member=store.Find(id);
        if(member!=null&&member.Person!=profile)store.Refresh(profile);
        bool admin=service.OwnerId==id;
        if(act=="/admin" || act.StartsWith("a:",StringComparison.Ordinal))
        {
            if(!admin){await Text(id,"Этот раздел доступен владельцу.",ct);return;}
            await Admin(id,act,ct);return;
        }
        if(act=="/privacy"||act=="info")
        {
            await Text(id,"<b>Ваши данные</b>\n\n"+Disclosure+"\n\nДля проверки пароля сохраняются соль и хеш. Телефон, личные переписки и контакты не запрашиваются.",ct,
                [Key("Вернуться","home")]);return;
        }
        if(member==null)
        {
            if(act=="join"&&button){await Give(profile,false,ct);return;}
            var rows=new List<object[]>{new[]{Key("Получить логин и пароль","join")},new[]{Key("Какие данные хранятся","info")}};
            if(admin)rows.Add([Key("Участники","a:p:0")]);
            await Text(id,"<b>Blank_link для Windows</b>\n\nСоздайте аккаунт для входа в приложение.\n\n"+Disclosure+"\n\nНажимая «Получить логин и пароль», вы подтверждаете регистрацию.",ct,rows.ToArray());return;
        }
        if(button&&act=="reset_yes")
        {
            await Give(profile,true,ct);return;
        }
        if(button&&act=="delete_yes")
        {
            store.Remove(id);Changed?.Invoke();
            await Text(id,"Аккаунт удалён. Сеанс Windows отозван. Для новой регистрации нажмите /start."+
                (admin?" Назначение владельца бота сохраняется.":""),ct);return;
        }
        if(act=="/delete"||act=="delete")
        {
            await Text(id,"Удалить аккаунт Blank_link и завершить сеанс на ПК? Восстановить эти данные будет нельзя.",ct,
                [Key("Удалить аккаунт","delete_yes")],[Key("Отмена","home")]);return;
        }
        if(act=="/password"||act=="reset")
        {
            await Text(id,"Выдать новый пароль? Прежний пароль и вход на ПК перестанут действовать.",ct,
                [Key("Выдать новый пароль","reset_yes")],[Key("Отмена","home")]);return;
        }
        var keys=new List<object[]>{new[]{Key("Изменить пароль","reset")},new[]{Key("Мои данные","info"),Key("Удалить аккаунт","delete")}};
        if(admin)keys.Insert(0,[Key("Участники","a:p:0")]);
        await Text(id,"<b>Мой Blank_link</b>\n\nЛогин  <code>"+member.Login+"</code>\nПоследний вход  "+D(member.LastLogin)+
            "\n\nПароль показан в сообщении при регистрации. Его можно заменить.",ct,keys.ToArray());
    }

    async Task Give(Person person,bool reset,CancellationToken ct)
    {
        var credentials=store.Issue(person,reset);
        if(credentials==null)
        {
            await Text(person.Id,"Повторите через 30 секунд или откройте /account.",ct);return;
        }
        Changed?.Invoke();
        var text=(reset?"<b>Пароль изменён</b>":"<b>Ваш Blank_link готов</b>")+"\n\nЛогин  <code>"+credentials.Login+
            "</code>\nПароль  <code>"+credentials.Password+"</code>\n\n"+Help;
        await Text(person.Id,text,ct,[Key("Мой аккаунт","home")]);
    }

    async Task Admin(long id,string action,CancellationToken ct)
    {
        if(Current?.OwnerId!=id)return;
        const int length=7;
        var parts=action.Split(':');
        int count=store.Count();
        int last=Math.Max(0,(count-1)/length);
        int page=parts.Length>=3&&int.TryParse(parts[^1],out var n)?Math.Clamp(n,0,last):0;
        var rows=new List<object[]>();
        if(parts.Length==4&&parts[1]=="u"&&long.TryParse(parts[2],out long user))
        {
            var member=store.Find(user);
            if(member==null){await Text(id,"Аккаунт уже удалён.",ct,[Key("К списку","a:p:"+page)]);return;}
            var p=member.Person;
            var details=new StringBuilder("<b>Участник Blank_link</b>\n\n");
            void Field(string title,string? text)
            {
                if(!string.IsNullOrWhiteSpace(text))details.Append(title).Append("  ").AppendLine(H(text));
            }
            JsonElement chat=default;
            try{chat=await api.Call("getChat",new{chat_id=user},ct);}catch(BotFailure){ }
            bool fresh=chat.Num("id")==user;
            var username=fresh?chat.Str("username"):p.UserName;
            string name=fresh?Clean(chat.Str("first_name")+" "+chat.Str("last_name"),160):p.Name;
            Field("Имя",name);
            Field("Telegram",Store.ValidName(username)?"@"+username:"без @username");
            Field("Telegram ID",user.ToString());
            if(p.Premium)Field("Premium","да");
            if(fresh)
            {
                var other=chat.Get("active_usernames");
                if(other.ValueKind==JsonValueKind.Array)
                    Field("Другие имена",string.Join(", ",other.EnumerateArray().Where(o=>o.ValueKind==JsonValueKind.String)
                        .Select(o=>o.GetString()).Where(x=>Store.ValidName(x)&&x!=username).Take(8).Select(x=>"@"+x)));
                Field("О себе",Clean(chat.Str("bio"),350));
                var channel=chat.Get("personal_chat").Str("username");
                if(Store.ValidName(channel))Field("Канал","@"+channel);
            }
            Field("Зарегистрирован",D(member.Joined));Field("Последний вход",D(member.LastLogin));
            if(Store.ValidName(username))rows.Add([new{text="Открыть Telegram",url="https://t.me/"+username}]);
            if(fresh&&chat.Get("photo").ValueKind==JsonValueKind.Object)
                rows.Add([Key("Фото профиля",$"a:f:{user}:{page}")]);
            rows.Add([Key("К списку","a:p:"+page)]);
            await Text(id,details.ToString(),ct,rows.ToArray());return;
        }
        if(parts.Length==4&&parts[1]=="f"&&long.TryParse(parts[2],out long key)&&store.Find(key)!=null)
        {
            try
            {
                var result=await api.Call("getUserProfilePhotos",new{user_id=key,limit=1},ct);
                var images=result.Get("photos");
                if(images.ValueKind==JsonValueKind.Array&&images.GetArrayLength()>0&&images[0].GetArrayLength()>0)
                {
                    string file=images[0][images[0].GetArrayLength()-1].Str("file_id");
                    await api.Call("sendPhoto",new{chat_id=id,photo=file,protect_content=true,caption="Telegram ID "+key},ct);return;
                }
            }
            catch(BotFailure){}
            await Text(id,"Фото профиля недоступно.",ct);return;
        }
        foreach(var entry in store.Page(page*length,length))
        {
            var p=entry.Person;
            string display=Clean(p.Name,27)+(p.UserName.Length>0?" · @"+p.UserName:" · "+p.Id);
            rows.Add([Key(display,$"a:u:{p.Id}:{page}")]);
        }
        var nav=new List<object>();
        if(page>0)nav.Add(Key("‹ Назад","a:p:"+(page-1)));
        nav.Add(Key("Обновить","a:p:"+page));
        if(page<last)nav.Add(Key("Далее ›","a:p:"+(page+1)));
        rows.Add(nav.ToArray());rows.Add([Key("Мой аккаунт","home")]);
        await Text(id,$"<b>Участники</b>   {count}\n\n"+(count==0?"Регистраций пока нет.":$"Страница {page+1} из {last+1}. Выберите участника."),ct,rows.ToArray());
    }
}
