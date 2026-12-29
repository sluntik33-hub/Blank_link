using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace BlankLink.Client;

internal sealed record Measurement(int YouTube, int Discord, double? YouTubeMilliseconds, double? DiscordTcp,
    SoundCloudStatus SoundCloud)
{
    internal int Total => YouTube + Discord + SoundCloud.Count;
    internal string Summary => $"YouTube {YouTube}/4 · Discord {Discord}/4 · SoundCloud {SoundCloud.Count}/4";
}

internal static class NetworkTest
{
    internal static async Task<Measurement> MeasureAsync(CancellationToken token)
    {
        var samples = new List<(bool YouTube, double? Time)>();
        var discordTcp = ProbeDiscordTcpAsync(token);
        var soundCloud = SoundCloud.CheckAsync(token);
        var targets = new[]
        {
            (Url: "https://www.youtube.com/generate_204", YouTube: true, Code: HttpStatusCode.NoContent),
            (Url: "https://redirector.googlevideo.com/", YouTube: true, Code: HttpStatusCode.NotFound),
            (Url: "https://discord.com/api/v10/gateway", YouTube: false, Code: HttpStatusCode.OK),
            (Url: "https://gateway.discord.gg/", YouTube: false, Code: HttpStatusCode.NotFound)
        };
        for (int repeat = 0; repeat < 2; repeat++)
        {
            var measurements = await Task.WhenAll(targets.Select(async target =>
                (target.YouTube, Time: await ProbeAsync(target.Url, target.Code, token))));
            samples.AddRange(measurements);
        }

        return new Measurement(samples.Count(s => s.YouTube && s.Time.HasValue),
            samples.Count(s => !s.YouTube && s.Time.HasValue),
            Median(samples.Where(s => s.YouTube && s.Time.HasValue).Select(s => s.Time!.Value)),
            await discordTcp, await soundCloud);
    }

    private static double? Median(IEnumerable<double> values)
    {
        double[] ordered = values.Order().ToArray();
        return ordered.Length == 0 ? null
            : (ordered[(ordered.Length - 1) / 2] + ordered[ordered.Length / 2]) / 2;
    }

    private static async Task<double?> ProbeDiscordTcpAsync(CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        var samples = new List<double>();
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(
                "gateway.discord.gg", AddressFamily.InterNetwork, limit.Token);
            if (addresses.Length == 0)
                return null;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                var elapsed = Stopwatch.StartNew();
                await socket.ConnectAsync(addresses[0], 443, limit.Token);
                samples.Add(elapsed.Elapsed.TotalMilliseconds);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        catch (SocketException) { }
        return Median(samples);
    }

    private static async Task<double?> ProbeAsync(string url, HttpStatusCode expected, CancellationToken token)
    {
        using var sockets = new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false };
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
