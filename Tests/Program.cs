using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlankLink.Access;
using BlankLink.Telegram;
using Microsoft.Data.Sqlite;

static class Program
{
    static int checks;
    public static void Check(bool success,string item)
    {
        if(!success)throw new InvalidOperationException("FAIL "+item);
        Console.WriteLine("OK "+item);checks++;
    }
    static async Task Main()
    {
        string directory=Directory.CreateTempSubdirectory("BlankLinkChecks-").FullName;
        try{await Verify(directory);}
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach(string path in Directory.EnumerateFiles(directory))File.Delete(path);
            Directory.Delete(directory);
        }
        Console.WriteLine($"PASS {checks} checks");
    }
    static async Task Verify(string dir)
    {
        var clock=new TestClock();
        var store=new Store(dir,clock);
        var api=new Demo();
        var ctl=new Controller(store,api,clock);
        var ct=CancellationToken.None;
        const long owner=6200000001,other=6500000002;
        Task Send(long id,string action,bool button=false,bool group=false,string user="Sample_user")
        {
            object person=new{id,is_bot=false,first_name="A <X>",last_name="Tester",username=user,is_premium=true};
            object chat=new{id=group?-id:id,type=group?"supergroup":"private"};
            object envelope=button?new{callback_query=new{id="callback",data=action,from=person,message=new{chat}}}:
                new{message=new{chat,from=person,text=action}};
            return ctl.Handle(JsonSerializer.SerializeToElement(envelope),ct);
        }
        await ctl.Connect(ct);
        Check(ctl.Current is {Active:false},"no default administrator");
        await ctl.Brand(ct);
        Check(api.Photo&&api.Names.Contains("setMyCommands")&&api.Names.Contains("setMyName"),"bot profile and menu");
        await Send(other,"/start");Check(!ctl.Current!.Active&&!api.Last.Contains("/admin"),"first visitor cannot own the bot");
        var first=ctl.BeginOwnerLink().Split('=')[1];clock.Forward(302);
        await Send(other,"/start "+first);
        bool denied=false;
        try{await ctl.AcceptOwner(other,ct);}catch(BotFailure){denied=true;}
        Check(denied,"expired link rejected");
        var nonce=ctl.BeginOwnerLink().Split('=')[1];
        long requested=0;ctl.CandidateReady+=p=>requested=p.Id;
        await Send(owner,"/start "+nonce);Check(requested==owner&&!ctl.Current.Active,"Windows confirmation required");
        await Send(other,"/start "+nonce);Check(requested==owner,"owner link single use");
        await ctl.AcceptOwner(owner,ct);
        Check(store.ReadService()!.OwnerId==owner&&!store.BindOwner(100001,other),"fixed numeric administrator");
        int count=api.Names.Count;await Send(other,"/admin",false,true);Check(count==api.Names.Count,"ignore group chat");
        await Send(other,"/admin");Check(api.Last.Contains("владельцу"),"deny admin command");
        await Send(other,"a:u:6200000001:0",true);Check(api.Last.Contains("владельцу"),"deny forged member button");
        await Send(other,"a:f:6200000001:0",true);Check(!api.Names.Contains("getUserProfilePhotos"),"deny forged photo button");
        await Send(other,"/start");Check(store.Count()==0&&api.Last.Contains("сохраняются"),"consent before registration");
        await Send(other,"join",true);
        var issued=Regex.Matches(api.Last,"<code>([^<]+)</code>").Cast<Match>().Select(m=>m.Groups[1].Value).ToArray();
        Check(issued.Length==2&&issued[1].Length>=20&&api.Protected,"credentials generated privately");
        string login=issued[0],pass=issued[1];
        await Send(other,"join",true);Check(store.Count()==1&&!api.Last.Contains(pass),"idempotent registration");
        Check(store.Login("other","invalid")==null,"unknown account");
        var grant=store.Login(login,pass);
        Check(grant!=null&&store.Verify(grant.Token)?.Id==other,"bot credentials work in app");
        var saved=Path.Combine(dir,"session.bin");
        Vault.Write(saved,grant!.Token);
        Check(Vault.Read(saved)==grant.Token&&!Encoding.UTF8.GetString(File.ReadAllBytes(saved)).Contains(grant.Token),"Windows DPAPI session");
        File.Copy(saved,Path.Combine(dir,"telegram.bin"));
        Check(Vault.Read(Path.Combine(dir,"telegram.bin"))==null,"protection bound to token type");
        foreach(var file in Directory.GetFiles(dir,"accounts*"))
        {
            var raw=Encoding.UTF8.GetString(File.ReadAllBytes(file));
            Check(!raw.Contains(pass)&&!raw.Contains(grant.Token),"no plaintext secrets in "+Path.GetExtension(file));
        }
        await Send(owner,"/admin");Check(api.Last.Contains("Участники")&&api.Json.Contains("a:u:"+other),"owner member list");
        await Send(owner,$"a:u:{other}:0",true);
        Check(api.Last.Contains("&lt;X&gt;")&&!api.Last.Contains("<X>")&&!api.Last.Contains(pass)&&!api.Last.Contains(login),"escaped profile without private credentials");
        await Send(owner,$"a:f:{other}:0",true);
        Check(api.Names.Contains("sendPhoto"),"public avatar on request");
        await Send(other,"/account",user:"New_handle");Check(store.Find(other)?.Person.UserName=="New_handle","profile refreshed from Telegram");
        await Send(other,"/password");Check(store.Verify(grant.Token)!=null,"reset asks for confirmation");
        clock.Forward(31);await Send(other,"reset_yes",true);
        string replacement=Regex.Matches(api.Last,"<code>([^<]+)</code>")[1].Groups[1].Value;
        Check(pass!=replacement&&store.Verify(grant.Token)==null&&store.Login(login,pass)==null,"reset revokes old password and session");
        for(int i=0;i<4;i++)store.Login(login,"wrong");
        Check(store.Login(login,replacement)==null,"90 second cooldown after 5 attempts");
        clock.Forward(91);
        var second=store.Login(login,replacement)!;
        Check(new Store(dir,clock).Verify(second.Token)?.Id==other,"restart with saved session");
        clock.Forward(31*86400);Check(store.Verify(second.Token)==null,"session expires");
        var third=store.Login(login,replacement)!;store.EndSession(third.Token);
        Check(store.Verify(third.Token)==null,"logout");
        for(int i=0;i<7;i++)await Send(7000000000L+i,"join",true);
        await Send(owner,"a:p:1",true);Check(api.Last.Contains("2 из 2")&&store.Count()==8,"paged admin panel");
        var fourth=store.Login(login,replacement)!;
        await Send(other,"/delete");Check(store.Count()==8,"deletion confirmation");
        await Send(other,"delete_yes",true);
        Check(store.Find(other)==null&&store.Verify(fourth.Token)==null,"deletion revokes session");
        await Send(owner,$"a:u:{other}:0",true);Check(api.Last.Contains("удалён"),"stale card after deletion");
        using var wire=new Transport("123456:"+new string('x',32),new TelegramWire());
        await wire.UploadPhoto(ct);
        api.Batch=JsonSerializer.SerializeToElement(new[]{new{update_id=65,message=new{from=new{id=other},chat=new{id=other,type="private"},text="/start"}}});
        using var lifetime=new CancellationTokenSource(2500);
        ctl.Status+=_=>lifetime.Cancel();
        await ctl.Poll(lifetime.Token);
        Check(ctl.Current.Offset==66,"polling checkpoint");
    }
}

sealed class TestClock:TimeProvider
{
    long now=1750000000;
    public void Forward(long seconds)=>now+=seconds;
    public override DateTimeOffset GetUtcNow()=>DateTimeOffset.FromUnixTimeSeconds(now);
}
sealed class Demo:ITelegram
{
    public readonly List<string> Names=[];
    public string Last="",Json="";
    public bool Photo,Protected;
    public JsonElement Batch;
    public Task<JsonElement> Call(string method,object data,CancellationToken cancel)
    {
        Names.Add(method);
        var body=JsonSerializer.SerializeToElement(data);
        if(method=="sendMessage")
        {
            Last=body.Str("text");Json=body.GetRawText();Protected=body.Flag("protect_content");
        }
        if(method=="getUpdates")return Task.FromResult(Batch);
        object result=method switch{
            "getMe"=>new{id=100001,is_bot=true,username="Demo_blank_bot"},
            "getWebhookInfo"=>new{url=""},
            "getChat"=>new{id=body.Num("chat_id"),first_name="A <X>",username="Sample_user",bio="About & text",photo=new{}},
            "getUserProfilePhotos"=>new{photos=new[]{new[]{new{file_id="test_image"}}}},
            _=>true};
        return Task.FromResult(JsonSerializer.SerializeToElement(result));
    }
    public Task UploadPhoto(CancellationToken cancel){Photo=true;return Task.CompletedTask;}
}
sealed class TelegramWire:HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
    {
        var parts=((MultipartFormDataContent)req.Content!).ToArray();
        var file=await parts[1].ReadAsByteArrayAsync(ct);
        Program.Check(req.RequestUri!.AbsolutePath.EndsWith("/setMyProfilePhoto")&&file[0]==255&&file[1]==216
            &&(await parts[0].ReadAsStringAsync(ct)).Contains("attach://avatar"),"JPG profile photo request");
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"ok\":true,\"result\":true}")};
    }
}
