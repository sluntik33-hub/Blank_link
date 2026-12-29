using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlankLink.Telegram;

public sealed class BotFailure(string message,int retry=0):Exception(message)
{
    public int RetrySeconds {get;}=retry;
}
public interface ITelegram
{
    Task<JsonElement> Call(string method,object data,CancellationToken cancel);
    Task UploadPhoto(CancellationToken cancel);
}

public static class Fields
{
    public static JsonElement Get(this JsonElement obj,string name)
        =>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(name,out var v)?v:default;
    public static string Str(this JsonElement obj,string name)=>obj.Get(name).ValueKind==JsonValueKind.String?obj.Get(name).GetString()??"":"";
    public static long Num(this JsonElement obj,string name)=>obj.Get(name).ValueKind==JsonValueKind.Number&&obj.Get(name).TryGetInt64(out long n)?n:0;
    public static bool Flag(this JsonElement obj,string name)=>obj.Get(name).ValueKind==JsonValueKind.True;
}

// No bot token in query strings, diagnostics or command-line arguments.
public sealed class Transport:ITelegram,IDisposable
{
    readonly HttpClient http;
    public Transport(string token,HttpMessageHandler? testHandler=null)
    {
        if(!Regex.IsMatch(token,@"\A[0-9]{5,20}:[A-Za-z0-9_-]{20,128}\z"))
            throw new BotFailure("Проверьте токен из BotFather. Нужна вся строка с двоеточием.");
        http=new HttpClient(testHandler??new SocketsHttpHandler{
            AllowAutoRedirect=false,UseCookies=false,ConnectTimeout=TimeSpan.FromSeconds(10),
            PooledConnectionLifetime=TimeSpan.FromMinutes(8) })
        {
            BaseAddress=new Uri("https://api.telegram.org/bot"+token+"/"),
            Timeout=TimeSpan.FromSeconds(46),
            MaxResponseContentBufferSize=3*1024*1024
        };
    }
    private async Task<JsonElement> Send(string method,HttpContent body,CancellationToken cancel)
    {
        try
        {
            if(method.Length>70||method.Length==0||!method.All(char.IsAsciiLetterOrDigit))
                throw new BotFailure("Неизвестный метод Telegram.");
            using var response=await http.PostAsync(method,body,cancel).ConfigureAwait(false);
            if(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound)
                throw new BotFailure("Telegram отклонил токен. Получите действующий токен в BotFather.");
            if(response.StatusCode==HttpStatusCode.Conflict)
                throw new BotFailure("Другой процесс уже получает сообщения этого бота.",20);
            using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false));
            var obj=json.RootElement;
            if(!obj.Flag("ok")||!response.IsSuccessStatusCode)
            {
                int delay=(int)Math.Clamp(obj.Get("parameters").Num("retry_after"),0,3600);
                if(delay>0)throw new BotFailure($"Telegram просит повторить через {delay} с.",delay);
                throw new BotFailure("Telegram отклонил запрос "+method+" ("+(int)response.StatusCode+").");
            }
            return obj.Get("result").Clone();
        }
        catch(OperationCanceledException) when(cancel.IsCancellationRequested){throw;}
        catch(BotFailure){throw;}
        catch(Exception) { throw new BotFailure("Нет ответа от Telegram. Проверьте подключение.",5); }
    }
    public async Task<JsonElement> Call(string method,object data,CancellationToken cancel)
    {
        using var content=JsonContent.Create(data);
        return await Send(method,content,cancel).ConfigureAwait(false);
    }
    public async Task UploadPhoto(CancellationToken cancel)
    {
        using var form=new MultipartFormDataContent();
        var photoJson=JsonSerializer.Serialize(new{type="static",photo="attach://avatar"});
        form.Add(new StringContent(photoJson,Encoding.UTF8),"photo");
        using var img=Assembly.GetExecutingAssembly().GetManifestResourceStream("Telegram.jpg")!;
        var file=new StreamContent(img);
        file.Headers.ContentType=new MediaTypeHeaderValue("image/jpeg");
        form.Add(file,"avatar","Blank_link.jpg");
        await Send("setMyProfilePhoto",form,cancel).ConfigureAwait(false);
    }
    public void Dispose()=>http.Dispose();
}
