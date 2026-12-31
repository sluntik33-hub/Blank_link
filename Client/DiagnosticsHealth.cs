using Microsoft.Win32.SafeHandles;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BlankLink.Client;

internal static partial class Diagnostics
{
    // Keep adapter identifiers and service handles local. The report carries only aggregate changes.
    static NetworkInterface[] ActiveAdapters()=>NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();

    static readonly string[] TunnelNames=["Wintun","WireGuard","TAP-Windows","OpenVPN","sing-box","Happ","Amnezia"];
    static bool IsTunnel(NetworkInterface adapter)=>adapter.NetworkInterfaceType is NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp ||
        TunnelNames.Any(tag=>adapter.Description.Contains(tag,StringComparison.OrdinalIgnoreCase) || adapter.Name.Contains(tag,StringComparison.OrdinalIgnoreCase));

    static string HardwareText(object? value)
    {
        if(value is not string text || text.Length is 0 or >128 || text.Any(char.IsControl) ||
            text.IndexOfAny(['\\','/','@',':'])>=0 || Regex.IsMatch(text,@"\b(?:\d{1,3}\.){3}\d{1,3}\b") && !Version.TryParse(text,out _))
            return "нет данных";
        return text.Trim();
    }

    static string HostsOverrides()
    {
        try
        {
            string path=Path.Combine(Environment.SystemDirectory,"drivers","etc","hosts");
            if(!File.Exists(path))return "hosts: нет файла";
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return "hosts: пропуск";
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(stream.Length>1024*1024)return "hosts: большой файл, пропуск";
            using var reader=new StreamReader(stream);
            var targets=Targets.Select(s=>new Uri(s).Host).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var found=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while(reader.ReadLine() is {} line)
            {
                string entry=line.Split('#',2)[0];
                foreach(string item in entry.Split([' ','\t'],StringSplitOptions.RemoveEmptyEntries).Skip(1))
                {
                    string host=item.TrimEnd('.').ToLowerInvariant();
                    if(targets.Contains(host))found.Add(host);
                }
            }
            return "hosts: "+(found.Count==0?"нет записей для целей":string.Join(", ",found.Order()));
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return "hosts: нет доступа";}
    }

    // Query only Discord application crash events. Do not fetch formatted messages or crash paths.
    static string DiscordCrashes()
    {
        const string query="*[System[Provider[@Name='Application Error'] and EventID=1000 and TimeCreated[timediff(@SystemTime) <= 86400000]] and EventData[Data='Discord.exe' or Data='DiscordPTB.exe' or Data='DiscordCanary.exe']]";
        const string label="сбоев Discord за 24 ч в журнале Windows: ";
        try
        {
            using var logs=new EventLogReader(new EventLogQuery("Application",PathType.LogName,query){ReverseDirection=true});
            int count=0;
            while(count<20)
            {
                using var record=logs.ReadEvent();
                if(record==null)break;
                count++;
            }
            return label+(count==20?"20+":count.ToString());
        }
        catch(Exception e) when(e is EventLogException or UnauthorizedAccessException or NotSupportedException)
        { return label+"нет данных"; }
    }

    sealed class ServiceHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public ServiceHandle():base(true){}
        protected override bool ReleaseHandle()=>CloseServiceHandle(handle);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ServiceStatus
    {
        public uint Type, State, Accepted, ExitCode, ServiceExitCode, Checkpoint, WaitHint;
    }
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
    static extern ServiceHandle OpenSCManager(string? computer,string? database,uint access);
    [DllImport("advapi32.dll",CharSet=CharSet.Unicode)]
    static extern ServiceHandle OpenService(ServiceHandle manager,string service,uint access);
    [DllImport("advapi32.dll")] static extern bool QueryServiceStatus(ServiceHandle service,out ServiceStatus status);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr handle);

    static string DriverState(string name)
    {
        const uint connect=1, queryStatus=4;
        const string unknown="статус недоступен";
        using var manager=OpenSCManager(null,null,connect);
        if(manager.IsInvalid)return unknown;
        using var service=OpenService(manager,name,queryStatus);
        if(service.IsInvalid || !QueryServiceStatus(service,out var status))return unknown;
        string state=status.State switch{1=>"остановлен",2=>"запускается",3=>"останавливается",4=>"работает",_=>unknown};
        return state+(status.ExitCode==0?"":$" · код Windows {status.ExitCode}");
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    readonly record struct HostCounters(long Idle,long Cpu,long? TcpResent,long? UdpErrors,
        Dictionary<string,(long Errors,long Dropped)>? Adapters)
    {
        internal static HostCounters Read()
        {
            long? resent=null,errors=null;
            Dictionary<string,(long,long)>? adapters=null;
            try
            {
                var ip=IPGlobalProperties.GetIPGlobalProperties();
                resent=ip.GetTcpIPv4Statistics().SegmentsResent+(Socket.OSSupportsIPv6?ip.GetTcpIPv6Statistics().SegmentsResent:0);
                errors=ip.GetUdpIPv4Statistics().IncomingDatagramsWithErrors+(Socket.OSSupportsIPv6?ip.GetUdpIPv6Statistics().IncomingDatagramsWithErrors:0);
            }
            catch(Exception e) when(e is NetworkInformationException or NotSupportedException){}
            try
            {
                adapters=ActiveAdapters().ToDictionary(n=>n.Id,n=>{
                    var c=n.GetIPStatistics();
                    return (c.IncomingPacketsWithErrors+c.OutgoingPacketsWithErrors,c.IncomingPacketsDiscarded+c.OutgoingPacketsDiscarded);
                });
            }
            catch(Exception e) when(e is ArgumentException or NetworkInformationException or NotSupportedException){}
            if(!GetSystemTimes(out long idle,out long kernel,out long user))idle=kernel=user=0;
            return new(idle,kernel+user,resent,errors,adapters);
        }

        internal string Changes(HostCounters now,TimeSpan elapsed)
        {
            static string Diff(long? first,long? second)=>second-first is long n && n>=0?n.ToString():"н/д";
            var text=new StringBuilder($"ПК за время проверки ({elapsed.TotalSeconds:F1} с)");
            if(Cpu>0 && now.Cpu>Cpu && now.Idle>=Idle)
                text.Append($" · загрузка CPU {Math.Clamp(100d*(1d-(double)(now.Idle-Idle)/(now.Cpu-Cpu)),0,100):F0}%");
            text.Append($" · повторы TCP {Diff(TcpResent,now.TcpResent)} · входящие ошибки UDP {Diff(UdpErrors,now.UdpErrors)}");
            if(Adapters==null || now.Adapters==null)text.Append(" · счётчики адаптеров недоступны");
            else if(Adapters.Count!=now.Adapters.Count || !Adapters.Keys.All(now.Adapters.ContainsKey))
                text.Append(" · сменился набор активных интерфейсов");
            else
            {
                long errors=0,drops=0;
                foreach(var (id,before) in Adapters)
                {
                    var after=now.Adapters[id];
                    if(after.Errors<before.Errors || after.Dropped<before.Dropped)
                        return text.Append(" · сбросились счётчики адаптера").ToString();
                    errors+=after.Errors-before.Errors;
                    drops+=after.Dropped-before.Dropped;
                }
                text.Append($" · ошибки адаптеров {errors} · отброшено {drops}");
            }
            return text.ToString();
        }
    }

    // Keep the original line order understood by already installed owner panels.
    internal static async Task<string[]> CaptureAsync(string bin,int? ownedPid,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        var system=SystemInfo(bin,ownedPid).ReplaceLineEndings("\n").Split('\n');
        var crashes=DiscordCrashes();
        var before=HostCounters.Read();
        var watch=Stopwatch.StartNew();
        var hello=NetworkTest.GatewayHello(cancel);
        var endpoints=await Endpoints(cancel).ConfigureAwait(false);
        bool gateway=await hello.ConfigureAwait(false);
        cancel.ThrowIfCancellationRequested();
        var after=HostCounters.Read();
        int index=Array.FindIndex(system,s=>s.StartsWith("Активные интерфейсы:",StringComparison.Ordinal));
        if(index>=0)system[index]+=" · "+before.Changes(after,watch.Elapsed);
        index=Array.FindIndex(endpoints,s=>s.StartsWith("discord.com · ",StringComparison.Ordinal));
        if(index>=0)endpoints[index]+=" · "+crashes;
        index=Array.FindIndex(endpoints,s=>s.StartsWith("gateway.discord.gg · ",StringComparison.Ordinal));
        if(index>=0)endpoints[index]+=gateway?" · WSS Hello получен":" · WSS Hello не получен";
        return [..system,..endpoints];
    }
}
