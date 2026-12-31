using Microsoft.Win32;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;

namespace BlankLink.Client;

internal static partial class Diagnostics
{
    internal static string SafeError(Exception error)
    {
        if(error is InvalidOperationException && error.Message.StartsWith("Сетевой модуль уже запущен",StringComparison.Ordinal))
            return "Обнаружен работающий winws/winws2. Проверьте список процессов выше.";
        if(error is Win32Exception native)return $"Windows {native.NativeErrorCode}";
        if(error is HttpRequestException http)return http.HttpRequestError.ToString();
        if(error is InvalidOperationException)
        {
            var code=System.Text.RegularExpressions.Regex.Match(error.Message,@"(?:code|кодом|error)\s*[:=]?\s*(\d{1,8})",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if(code.Success)return "Ошибка модуля, код "+code.Groups[1].Value;
            if(error.Message.Contains("WinDivert",StringComparison.OrdinalIgnoreCase))return "Ошибка WinDivert";
        }
        return $"{error.GetType().Name} (0x{error.HResult:X8})";
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Memory { public uint Size, Load; public ulong Physical, Free, Page, FreePage, Virtual, FreeVirtual, Extended; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory value);

    static string AdapterInfo(NetworkInterface adapter)
    {
        var summary=new StringBuilder(adapter.NetworkInterfaceType.ToString());
        try
        {
            var info=adapter.GetIPProperties();
            summary.Append($" IPv4={adapter.Supports(NetworkInterfaceComponent.IPv4)} IPv6={adapter.Supports(NetworkInterfaceComponent.IPv6)}");
            summary.Append($" DNS={info.DnsAddresses.Count} шлюзов={info.GatewayAddresses.Count}");
            if(adapter.Speed>0)summary.Append($" канал={adapter.Speed/1000000} Мбит/с");
            if(info.GetIPv4Properties() is {} ipv4)summary.Append($" MTU={ipv4.Mtu}");
            var counters=adapter.GetIPStatistics();
            summary.Append($" ошибки RX/TX={counters.IncomingPacketsWithErrors}/{counters.OutgoingPacketsWithErrors}");
            summary.Append($" отброшено RX/TX={counters.IncomingPacketsDiscarded}/{counters.OutgoingPacketsDiscarded}");
        }
        catch(Exception e) when(e is NetworkInformationException or NotSupportedException)
        { summary.Append(" часть счётчиков недоступна"); }
        return summary.ToString();
    }

    internal static string SystemInfo(string bin,int? ownedPid)
    {
        var b=new StringBuilder();
        void Section(string title,Func<string> read)
        {
            try{b.AppendLine(title+": "+read().ReplaceLineEndings(" "));}
            catch(Exception e){b.AppendLine(title+": "+SafeError(e));}
        }
        Section("Windows",()=>RuntimeInformation.OSDescription+" · "+RuntimeInformation.OSArchitecture);
        Section("Регион Windows",()=>RegionInfo.CurrentRegion.DisplayName+" · "+TimeZoneInfo.Local.StandardName);
        Section("CPU",()=>HardwareText(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","?"))+" · потоков "+Environment.ProcessorCount);
        Section("Память",()=>{var m=new Memory{Size=(uint)Marshal.SizeOf<Memory>()};return GlobalMemoryStatusEx(ref m)?$"{m.Physical>>20} МБ, свободно {m.Free>>20} МБ · нагрузка ОЗУ {m.Load}%"+(m.Load>=90?" · мало свободной памяти":""):"нет данных";});
        Section("Графика",()=>{
            using var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if(k==null)return "нет данных";
            var cards=new List<string>();
            foreach(string n in k.GetSubKeyNames().Where(n=>n.Length==4&&n.All(char.IsDigit))){
                using var card=k.OpenSubKey(n);
                if(card?.GetValue("DriverDesc") is string gpu)cards.Add(HardwareText(gpu)+" "+HardwareText(card.GetValue("DriverVersion")));
                if(cards.Count==4)break;
            }
            return string.Join(", ",cards);
        });
        Section("Права администратора",()=>{using var id=WindowsIdentity.GetCurrent();return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator).ToString();});
        Section("Диск клиента",()=>(new DriveInfo(Path.GetPathRoot(AppContext.BaseDirectory)!)).AvailableFreeSpace/1048576+" МБ свободно");
        Section("Драйверы WinDivert",()=>{
            using var services=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services");
            var list=new List<string>();
            foreach(string name in services?.GetSubKeyNames()??[])
            {
                if(!name.StartsWith("WinDivert",StringComparison.OrdinalIgnoreCase))continue;
                using var driver=services!.OpenSubKey(name);
                string kind=Regex.IsMatch(name,@"^WinDivert(?:\d{1,2})?(?:\.\d{1,2})?$",RegexOptions.IgnoreCase)?name:"WinDivert*";
                int start=driver?.GetValue("Start") is int code?code:-1;
                list.Add($"{kind} Start={start}"+(start==4?" (запуск отключён)":"")+" · "+DriverState(name));
                if(list.Count==8)break;
            }
            return list.Count==0?"нет регистраций":string.Join(", ",list);
        });
        Section("Автоконфигурация прокси",()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Internet Settings","AutoConfigURL",null) is string?"да":"нет");
        Section("Системный прокси Windows",()=>Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Internet Settings","ProxyEnable",0) is 1?"1":"0");
        Section("Активные интерфейсы",()=> {
            var adapters=ActiveAdapters();
            int tunnels=adapters.Count(IsTunnel);
            return (adapters.Length==0?"нет":string.Join(", ",adapters.Take(8).Select(AdapterInfo)))+
                (adapters.Length>8?$" · ещё {adapters.Length-8}":"")+$" · признаки туннеля: {tunnels} · "+HostsOverrides();
        });
        foreach(string name in new[]{"winws2.exe","WinDivert.dll","WinDivert64.sys"})
            Section(name,()=>File.Exists(Path.Combine(bin,name))?"присутствует":"отсутствует");
        foreach(string name in new[]{"winws","winws2"})
        {
            Section(name,()=>{
                int foreign=0;
                bool owned=false;
                foreach(var process in Process.GetProcessesByName(name))
                    using(process){if(process.Id==ownedPid)owned=true;else foreign++;}
                return (owned?"текущий профиль":foreign>0?"работает":"нет процессов")+
                    (foreign>0?$" · другие экземпляры: {foreign} · возможен конфликт":"");
            });
        }
        return b.ToString().TrimEnd();
    }

    static readonly string[] Targets=["https://soundcloud.com/","https://api-v2.soundcloud.com/","https://a-v2.sndcdn.com/",
        "https://playback.media-streaming.soundcloud.cloud/","https://discord.com/api/v10/gateway","https://gateway.discord.gg/",
        "https://www.youtube.com/generate_204","https://redirector.googlevideo.com/","https://api.telegram.org/","https://github.com/"];
    internal static Task<string[]> Endpoints(CancellationToken token)=>Task.WhenAll(Targets.Select(url=>ProbeWithTiming(new Uri(url),token)));
    static async Task<string> CompareDns(string host,CancellationToken cancel)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        try
        {
            var remote=await SoundCloudDns.Lookup(host,MusicDns.Google,limit.Token);
            var local=await Dns.GetHostAddressesAsync(host,AddressFamily.InterNetwork,limit.Token);
            bool overlap=local.Intersect(remote).Any();
            return $" · IPv4 Windows/Google DNS {local.Length}/{remote.Length}, общие адреса: {(overlap?"да":"нет")}";
        }
        catch(Exception) when(!cancel.IsCancellationRequested){return " · сравнение DNS недоступно";}
    }

    static async Task<string> Probe(Uri uri,CancellationToken cancel)
    {
        var comparison=uri.Host is "soundcloud.com" or "api-v2.soundcloud.com"
            ? CompareDns(uri.Host,cancel) : Task.FromResult("");
        string stage="DNS";
        var elapsed=Stopwatch.StartNew();
        long connected=0;
        var trace=new StringBuilder(uri.Host+" · ");
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(7));
        try
        {
            using var handler=new SocketsHttpHandler{UseProxy=false,AllowAutoRedirect=false,UseCookies=false};
            handler.ConnectCallback=async (ctx,ct)=>{
                var addresses=await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host,ct);
                trace.Append($"DNS A/AAAA {addresses.Count(a=>a.AddressFamily==AddressFamily.InterNetwork)}/{addresses.Count(a=>a.AddressFamily==AddressFamily.InterNetworkV6)}, {Milliseconds(elapsed.ElapsedMilliseconds)} мс · ");
                addresses=addresses.Where(PublicAddress).ToArray();
                if(addresses.Length==0)
                {
                    trace.Append("нет публичного адреса · ");
                    throw new SocketException((int)SocketError.NoData);
                }
                stage="TCP";
                long tcpStart=elapsed.ElapsedMilliseconds;
                var socket=new Socket(SocketType.Stream,ProtocolType.Tcp);
                try{await socket.ConnectAsync(addresses,ctx.DnsEndPoint.Port,ct);}
                catch{socket.Dispose();throw;}
                connected=elapsed.ElapsedMilliseconds;
                var address=((IPEndPoint)socket.RemoteEndPoint!).Address;
                trace.Append($"TCP {Family(address)} {Milliseconds(connected-tcpStart)} мс · ");
                stage="TLS/HTTPS";
                return new NetworkStream(socket,ownsSocket:true);
            };
            using var client=new HttpClient(handler);
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            using var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,limit.Token);
            trace.Append($"TLS + ответ {elapsed.ElapsedMilliseconds-connected} мс · HTTP {(int)response.StatusCode} · всего {elapsed.ElapsedMilliseconds} мс");
        }
        catch(OperationCanceledException) when(!cancel.IsCancellationRequested){trace.Append(stage+" · тайм-аут");}
        catch(HttpRequestException ex){trace.Append(stage+" · "+ex.HttpRequestError);if(ex.GetBaseException() is SocketException s)trace.Append(" · "+s.SocketErrorCode);}
        cancel.ThrowIfCancellationRequested();
        return trace.ToString()+await comparison;
    }
}
