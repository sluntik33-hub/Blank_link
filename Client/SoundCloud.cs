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
    internal int Count => (Site ? 1 : 0) + (Api ? 1 : 0) + (Player ? 1 : 0) + (Audio ? 1 : 0);
    internal bool Complete => Site && Api && Player && Audio;
    internal string Detail => $"Сайт {Mark(Site)}   ·   API {Mark(Api)}   ·   Плеер {Mark(Player)}   ·   Аудио {Mark(Audio)}";
    private static string Mark(bool ok) => ok ? "✓" : "×";
}

internal static class SoundCloud
{
    // Flowseal host lists match subdomains as well as the apex.
    internal static readonly string[] Domains = ["soundcloud.com", "sndcdn.com", "soundcloud.cloud"];

    internal static async Task<SoundCloudStatus> CheckAsync(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        var clock = Stopwatch.StartNew();
        var site = ProbeAsync("soundcloud.com", limit.Token);
        var api = ProbeAsync("api-v2.soundcloud.com", limit.Token);
        var player = ProbeAsync("a-v2.sndcdn.com", limit.Token);
        var audio = ProbeAsync("playback.media-streaming.soundcloud.cloud", limit.Token);
        await Task.WhenAll(site, api, player, audio);
        token.ThrowIfCancellationRequested();
        return new SoundCloudStatus(await site, await api, await player, await audio, clock.Elapsed.TotalMilliseconds);
    }

    private static async Task<bool> ProbeAsync(string host, CancellationToken token)
    {
        try
        {
            if (host == "soundcloud.com")
            {
                using var handler = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false };
                using var client = new HttpClient(handler);
                using var request = new HttpRequestMessage(HttpMethod.Head, "https://soundcloud.com/");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
                return response.StatusCode == HttpStatusCode.OK &&
                    response.Content.Headers.ContentType?.MediaType == "text/html";
            }

            // Media URLs require a signed track request. Only test the TLS connection here.
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(host, 443, token);
            using var tls = new SslStream(tcp.GetStream());
            await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, token);
            return tls.IsAuthenticated;
        }
        catch (Exception error) when (error is HttpRequestException or SocketException or IOException
                                     or OperationCanceledException or AuthenticationException)
        {
            return false;
        }
    }
}
