using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

namespace BlankLink.Client;

internal sealed record SoundCloudStatus(bool Site, bool Api, bool Player, bool Audio, double ElapsedMs)
{
    internal string ProbeDetails { get; init; } = "";
    internal int Count => (Site ? 1 : 0) + (Api ? 1 : 0) + (Player ? 1 : 0) + (Audio ? 1 : 0);
    internal bool Complete => Site && Api && Player && Audio;
    internal string Detail => $"Сайт {Mark(Site)}   ·   API {Mark(Api)}   ·   Плеер {Mark(Player)}   ·   Аудио {Mark(Audio)}";
    private static string Mark(bool ok) => ok ? "✓" : "×";
}

internal static class SoundCloud
{
    // Flowseal host lists match subdomains as well as the apex.
    internal static readonly string[] Domains = ["soundcloud.com", "sndcdn.com", "soundcloud.cloud"];

    internal static Task<SoundCloudStatus> CheckAsync(CancellationToken token) =>
        CheckWithDnsAsync(MusicDns.Windows,token);

    internal static async Task<SoundCloudStatus> CheckWithDnsAsync(MusicDns mode,CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(mode==MusicDns.Windows?4:8));
        var clock = Stopwatch.StartNew();
        var site = ProbeAsync("soundcloud.com",mode, limit.Token);
        var api = ProbeAsync("api-v2.soundcloud.com",mode, limit.Token);
        var player = ProbeAsync("a-v2.sndcdn.com",mode, limit.Token);
        var audio = ProbeAsync("playback.media-streaming.soundcloud.cloud",mode, limit.Token);
        await Task.WhenAll(site, api, player, audio);
        token.ThrowIfCancellationRequested();
        var checks=new[]{await site,await api,await player,await audio};
        return new SoundCloudStatus(checks[0].Ok,checks[1].Ok,checks[2].Ok,checks[3].Ok,clock.Elapsed.TotalMilliseconds)
        { ProbeDetails=string.Join(" | ",checks.Select(c=>c.Reason)) };
    }

    private static async Task<(bool Ok,string Reason)> ProbeAsync(string host, MusicDns mode, CancellationToken token)
    {
        string stage="HTTPS";
        try
        {
            if (host == "soundcloud.com")
            {
                using var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false };
                if(mode!=MusicDns.Windows)
                    handler.ConnectCallback=(_,ct)=>SoundCloudDns.ConnectSite(mode,ct);
                using var client = new HttpClient(handler);
                using var request = new HttpRequestMessage(HttpMethod.Get, "https://soundcloud.com/");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                return (response.StatusCode == HttpStatusCode.OK &&
                    response.Content.Headers.ContentType?.MediaType == "text/html", host+" HTTP "+(int)response.StatusCode);
            }

            // Media URLs require a signed track request. Only test the TLS connection here.
            stage="DNS";
            var addresses=await SoundCloudDns.Lookup(host,mode,token);
            if(addresses.Length==0)return (false,host+" DNS нет адресов");
            stage="TCP";
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(addresses, 443, token);
            stage="TLS";
            SslPolicyErrors validation=SslPolicyErrors.None;
            using var tls = new SslStream(tcp.GetStream(),false,(_,_,_,errors)=>{
                validation=errors;
                return errors==SslPolicyErrors.None;
            });
            try { await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, token); }
            catch(AuthenticationException) when(validation!=SslPolicyErrors.None)
            { return (false,host+" TLS "+validation); }
            return (tls.IsAuthenticated,host+" "+tls.SslProtocol);
        }
        catch (Exception error) when (error is HttpRequestException or SocketException or IOException
                                     or OperationCanceledException or AuthenticationException
                                     or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException
                                     or FormatException)
        {
            string reason=error switch
            {
                OperationCanceledException=>"тайм-аут",
                SocketException socket=>socket.SocketErrorCode.ToString(),
                HttpRequestException http=>http.HttpRequestError.ToString(),
                _=>error.GetType().Name
            };
            return (false,host+" "+stage+" "+reason);
        }
    }
}
