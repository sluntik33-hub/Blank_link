using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;

namespace BlankLink.Client;

internal enum MusicDns { Windows, Google, Cloudflare }

// Only the four fixed probes use these answers. No browser or adapter settings are written.
internal static class SoundCloudDns
{
    private static readonly HttpClient Resolver = new(new SocketsHttpHandler
    {
        UseProxy=false, AllowAutoRedirect=false, UseCookies=false,
        PooledConnectionLifetime=TimeSpan.FromMinutes(2)
    }) { MaxResponseContentBufferSize=65536 };

    internal static async Task<IPAddress[]> Lookup(string host, MusicDns mode, CancellationToken token)
    {
        if (mode == MusicDns.Windows) return await Dns.GetHostAddressesAsync(host,token);
        string service=mode switch
        {
            MusicDns.Google=>"https://dns.google/resolve",
            MusicDns.Cloudflare=>"https://cloudflare-dns.com/dns-query",
            _=>throw new ArgumentOutOfRangeException(nameof(mode))
        };
        using var request=new HttpRequestMessage(HttpMethod.Get,$"{service}?name={Uri.EscapeDataString(host)}&type=A");
        request.Headers.Accept.ParseAdd("application/dns-json");
        using var response=await Resolver.SendAsync(request,token);
        response.EnsureSuccessStatusCode();
        using var json=JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var root=json.RootElement;
        if (root.GetProperty("Status").GetInt32()!=0 || !root.TryGetProperty("Answer",out var records))
            throw new SocketException((int)SocketError.HostNotFound);
        var addresses=new HashSet<IPAddress>();
        foreach(var record in records.EnumerateArray())
        {
            if(record.GetProperty("type").GetInt32()!=1 ||
               !IPAddress.TryParse(record.GetProperty("data").GetString(),out var address) ||
               address.AddressFamily!=AddressFamily.InterNetwork)continue;
            var bytes=address.GetAddressBytes();
            if(bytes[0] is 0 or 10 or 127 or >=224 ||
               bytes[0]==169 && bytes[1]==254 || bytes[0]==192 && bytes[1]==168 ||
               bytes[0]==172 && bytes[1] is >=16 and <=31 || bytes[0]==100 && bytes[1] is >=64 and <=127)
                continue;
            addresses.Add(address);
            if(addresses.Count==8) break;
        }
        if(addresses.Count==0) throw new SocketException((int)SocketError.NoData);
        return addresses.ToArray();
    }

    internal static async ValueTask<Stream> ConnectSite(MusicDns mode,CancellationToken token)
    {
        var addresses=await Lookup("soundcloud.com",mode,token);
        var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(addresses,443,token);
            return new NetworkStream(socket,ownsSocket:true);
        }
        catch { socket.Dispose(); throw; }
    }
}
