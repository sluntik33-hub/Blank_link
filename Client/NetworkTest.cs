using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;

namespace BlankLink.Client;

internal sealed record Measurement(int YouTube, int Discord, double? YouTubeMilliseconds, double? DiscordTcp,
    SoundCloudStatus SoundCloud)
{
    internal bool? GatewayOk { get; init; }
    internal int TcpSuccess { get; init; }
    internal double? TcpSpread { get; init; }
    internal double? YouTubeSpread { get; init; }
    internal string EndpointDetail { get; init; } = "";
    internal bool DiscordReady => Discord >= 3 && GatewayOk == true && DiscordTcp.HasValue && TcpSuccess >= 2;
    internal double DiscordScore => DiscordTcp.HasValue
        ? DiscordTcp.Value + (TcpSpread ?? 0) * .35 + 100 * (3 - TcpSuccess)
        : double.PositiveInfinity;
    internal double YouTubeScore => (YouTubeMilliseconds ?? double.PositiveInfinity) + (YouTubeSpread ?? 0) * .25;
    internal string Stability => $"шлюз WSS {(GatewayOk == true ? "✓" : GatewayOk == false ? "×" : "—")} · TCP {TcpSuccess}/3 · разброс TCP {Format(TcpSpread)} · разброс YouTube {Format(YouTubeSpread)}";
    private static string Format(double? ms) => ms.HasValue ? $"{ms:0} мс" : "—";
    internal int Total => YouTube + Discord + SoundCloud.Count;
    internal string Summary => $"YouTube {YouTube}/4 · Discord {Discord}/4 · SoundCloud {SoundCloud.Count}/4";
}

internal static class NetworkTest
{
    internal static async Task<Measurement> MeasureAsync(CancellationToken token)
    {
        var discordTcp = ProbeDiscordTcpAsync(token);
        var soundCloud = SoundCloud.CheckAsync(token);
        var gateway = GatewayHello(token);
        var site = new List<double>();
        var video = new List<double>();
        int api = 0, gatewayHttp = 0;
        for (int repeat = 0; repeat < 2; repeat++)
        {
            token.ThrowIfCancellationRequested();
            var probes = await Task.WhenAll(
                ProbeAsync("https://www.youtube.com/generate_204", HttpStatusCode.NoContent,token),
                ProbeAsync("https://redirector.googlevideo.com/", HttpStatusCode.NotFound,token),
                ProbeAsync("https://discord.com/api/v10/gateway", HttpStatusCode.OK,token),
                repeat == 0 ? ProbeAsync("https://gateway.discord.gg/", HttpStatusCode.NotFound,token) : Task.FromResult<double?>(null));
            if (probes[0] is double first) site.Add(first);
            if (probes[1] is double second) video.Add(second);
            if (probes[2].HasValue) api++;
            if (probes[3].HasValue) gatewayHttp++;
        }

        var tcp = await discordTcp;
        var ready = await gateway;
        var sc = await soundCloud;
        token.ThrowIfCancellationRequested();
        // Compare repeats for the same host only. Differences between a web site
        // and its video CDN are not a measure of variation along one path.
        return new Measurement(site.Count + video.Count, api + gatewayHttp + (ready ? 1 : 0),
            Median(site.Concat(video)), Median(tcp), sc)
        {
            GatewayOk = ready, TcpSuccess = tcp.Count, TcpSpread = Spread(tcp),
            YouTubeSpread = new[] { Spread(site),Spread(video) }.Max(),
            EndpointDetail = $"YouTube сайт {site.Count}/2, CDN {video.Count}/2 · Discord API {api}/2, HTTPS {gatewayHttp}/1"
        };
    }

    private static double? Spread(List<double> values) => values.Count >= 2 ? values.Max()-values.Min() : null;

    // Public Gateway Hello only. Do not identify, send credentials, join voice or read chats.
    internal static async Task<bool> GatewayHello(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        using var ws = new ClientWebSocket();
        ws.Options.Proxy = null;
        ws.Options.KeepAliveInterval = Timeout.InfiniteTimeSpan;
        try
        {
            await ws.ConnectAsync(new Uri("wss://gateway.discord.gg/?v=10&encoding=json"),limit.Token);
            var buffer = new byte[4096];
            int count=0;
            while(count<buffer.Length)
            {
                var response=await ws.ReceiveAsync(buffer.AsMemory(count),limit.Token);
                if(response.MessageType!=WebSocketMessageType.Text || response.Count==0)return false;
                count+=response.Count;
                if(!response.EndOfMessage)continue;
                using var json=JsonDocument.Parse(buffer.AsMemory(0,count));
                var root=json.RootElement;
                bool hello=root.ValueKind==JsonValueKind.Object && root.TryGetProperty("op",out var op)
                    && op.ValueKind==JsonValueKind.Number && op.TryGetInt32(out int code) && code==10;
                try { await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",limit.Token); }
                catch(WebSocketException) { }
                return hello;
            }
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested) { }
        catch(Exception ex) when(ex is WebSocketException or HttpRequestException or JsonException or System.IO.IOException or SocketException) { }
        return false;
    }

    private static double? Median(IEnumerable<double> values)
    {
        double[] ordered = values.Order().ToArray();
        return ordered.Length == 0 ? null
            : (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2;
    }

    private static async Task<List<double>> ProbeDiscordTcpAsync(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        var samples = new List<double>(3);
        try
        {
            var addresses = await Dns.GetHostAddressesAsync("gateway.discord.gg",limit.Token);
            var address = addresses.FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork) ?? addresses.FirstOrDefault();
            if(address==null)return samples;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if(attempt!=0)await Task.Delay(90,limit.Token);
                using var step=CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
                step.CancelAfter(TimeSpan.FromMilliseconds(1150));
                using var socket = new Socket(address.AddressFamily,SocketType.Stream,ProtocolType.Tcp);
                var elapsed=Stopwatch.StartNew();
                try
                {
                    await socket.ConnectAsync(address,443,step.Token);
                    samples.Add(elapsed.Elapsed.TotalMilliseconds);
                }
                catch(SocketException) { }
                catch(OperationCanceledException) when(!limit.IsCancellationRequested) { }
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (SocketException) { }
        return samples;
    }

    private static async Task<double?> ProbeAsync(string url, HttpStatusCode expected, CancellationToken token)
    {
        using var sockets = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, UseCookies = false };
        using var client = new HttpClient(sockets);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        try
        {
            var watch = Stopwatch.StartNew();
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limit.Token);
            if (response.StatusCode != expected)
                return null;

            if (expected != HttpStatusCode.OK)
                return watch.Elapsed.TotalMilliseconds;

            await response.Content.LoadIntoBufferAsync(16384).WaitAsync(limit.Token);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(limit.Token));
            return body.RootElement.ValueKind == JsonValueKind.Object &&
                body.RootElement.TryGetProperty("url", out var gateway) &&
                gateway.ValueKind == JsonValueKind.String &&
                Uri.TryCreate(gateway.GetString(), UriKind.Absolute, out var address) &&
                address.Scheme == "wss" && address.IsDefaultPort && address.UserInfo.Length == 0 &&
                address.IdnHost.Equals("gateway.discord.gg", StringComparison.OrdinalIgnoreCase)
                ? watch.Elapsed.TotalMilliseconds : null;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
        catch (HttpRequestException) { return null; }
        catch (JsonException) { return null; }
    }
}
