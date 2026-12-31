using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace BlankLink.Client;

internal static partial class Diagnostics
{
    static string Family(IPAddress address)=>address.IsIPv4MappedToIPv6 || address.AddressFamily==AddressFamily.InterNetwork?"IPv4":"IPv6";
    static string Milliseconds(long elapsed)=>elapsed==0?"<1":elapsed.ToString();

    static bool PublicAddress(IPAddress address)
    {
        if(address.IsIPv4MappedToIPv6)address=address.MapToIPv4();
        if(IPAddress.IsLoopback(address))return false;
        var b=address.GetAddressBytes();
        if(address.AddressFamily==AddressFamily.InterNetworkV6)
            return (b[0]&0xe0)==0x20 && !(b[0]==0x20 && b[1]==1 && b[2]==0x0d && b[3]==0xb8);
        return !(b[0] is 0 or 10 or 127 or >=224 ||
            b[0]==100 && b[1] is >=64 and <=127 ||
            b[0]==169 && b[1]==254 || b[0]==172 && b[1] is >=16 and <=31 ||
            b[0]==192 && (b[1]==168 || b[1]==0 && b[2] is 0 or 2) ||
            b[0]==198 && (b[1] is 18 or 19 || b[1]==51 && b[2]==100) ||
            b[0]==203 && b[1]==0 && b[2]==113);
    }

    // One fixed address per series isolates changes in TCP setup time from DNS rotation.
    // These handshakes do not measure voice RTT, UDP loss or an audio channel.
    static async Task<string> ProbeWithTiming(Uri uri,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var timing=uri.Host is "gateway.discord.gg" or "www.youtube.com" or "soundcloud.com"
            ? SampleTcp(uri.Host,cancel) : Task.FromResult("");
        var endpoint=await Probe(uri,cancel).ConfigureAwait(false);
        var series=await timing.ConfigureAwait(false);
        return endpoint+series+(uri.Host=="gateway.discord.gg"?" · голосовой UDP-канал не измерялся":"");
    }

    internal static string TimingSummary(string family,IReadOnlyList<int> times,int timeouts,int refused,int other)
    {
        int total=times.Count+timeouts+refused+other;
        string text=$" · серия TCP {family}: {times.Count}/{total}";
        if(times.Count>0)
        {
            var sorted=times.Order().ToArray();
            int median=(sorted[(sorted.Length-1)/2]+sorted[sorted.Length/2])/2;
            text+=$" · медиана {Milliseconds(median)} мс";
            if(sorted.Length>=2 && sorted[0]!=sorted[^1])text+=$" · мин–макс {Milliseconds(sorted[0])}–{Milliseconds(sorted[^1])} мс";
        }
        if(timeouts>0)text+=$" · тайм-аутов {timeouts}";
        if(refused>0)text+=$" · отказов TCP {refused}";
        if(other>0)text+=$" · ошибок сокета {other}";
        return text;
    }

    static async Task<string> SampleTcp(string host,CancellationToken cancel)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(7));
        IPAddress? address;
        try
        {
            var addresses=await Dns.GetHostAddressesAsync(host,limit.Token).ConfigureAwait(false);
            address=addresses.FirstOrDefault(PublicAddress);
        }
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested){return " · серия TCP: тайм-аут DNS";}
        catch(SocketException){return " · серия TCP: ошибка DNS";}
        if(address==null)return " · серия TCP: нет публичного адреса";
        var times=new List<int>(5);
        int timeouts=0,refused=0,other=0;
        for(int i=0;i<5;i++)
        {
            if(i!=0)
            {
                try{await Task.Delay(320,limit.Token).ConfigureAwait(false);}
                catch(OperationCanceledException) when(!cancel.IsCancellationRequested){break;}
            }
            using var attempt=CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
            attempt.CancelAfter(TimeSpan.FromMilliseconds(1500));
            try
            {
                using var socket=new Socket(address.AddressFamily,SocketType.Stream,ProtocolType.Tcp);
                var elapsed=Stopwatch.StartNew();
                await socket.ConnectAsync(address,443,attempt.Token).ConfigureAwait(false);
                times.Add((int)elapsed.ElapsedMilliseconds);
            }
            catch(OperationCanceledException) when(!cancel.IsCancellationRequested){timeouts++;}
            catch(SocketException ex) when(ex.SocketErrorCode==SocketError.ConnectionRefused){refused++;}
            catch(SocketException ex) when(ex.SocketErrorCode==SocketError.TimedOut){timeouts++;}
            catch(SocketException){other++;}
            if(limit.IsCancellationRequested)break;
        }
        cancel.ThrowIfCancellationRequested();
        return TimingSummary(Family(address),times,timeouts,refused,other);
    }
}
