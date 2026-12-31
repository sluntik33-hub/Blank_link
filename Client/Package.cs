using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BlankLink.Client;

internal sealed record Strategy(string Name, int Alt, bool Reserve, string[] Arguments, string Sections = "")
{
    internal string Code => $"ALT{Alt}" + (Reserve ? " · резерв" : "");
    internal string DisplayName => Name + " · " + Code;
    internal string Description => Code + (Sections.Length == 0 ? " · Основной режим" : "\nПравила TLS · " + Sections)
        + "\nНа голосовых портах Discord обрабатывается только установка связи.";
}

internal sealed class Package : IDisposable
{
    private const string Digest = "680189E80476E34CA42A7893F40E313D4DD29438C47611E50059CE7DECFEFA2C";
    private readonly string directory;
    internal string Bin { get; }
    internal Strategy[] Profiles { get; }
    internal Strategy[] Candidates { get; }

    internal Package(bool elevated)
    {
        directory = CreateWorkspace(elevated);
        try
        {
            using Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Flowseal.zip")
                ?? throw new InvalidDataException("Встроенный сетевой модуль отсутствует.");
            if (Convert.ToHexString(SHA256.HashData(resource)) != Digest)
                throw new InvalidDataException("Контрольная сумма сетевого модуля не совпала.");

            resource.Position = 0;
            using var archive = new ZipArchive(resource);
            string root = Path.Combine(directory, "zapret-discord-youtube-2.0.0");
            Directory.CreateDirectory(root);
            foreach (var entry in archive.Entries)
            {
                const string prefix = "zapret-discord-youtube-2.0.0/";
                if (!entry.FullName.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidDataException("Неизвестный каталог во встроенном архиве.");
                string path = entry.FullName[prefix.Length..];
                if (entry.Name.Length == 0 || !(path.StartsWith("bin/", StringComparison.Ordinal) ||
                    path.StartsWith("lists/", StringComparison.Ordinal) || path.StartsWith("lua/", StringComparison.Ordinal)
                    || (path.StartsWith("general", StringComparison.Ordinal) && path.EndsWith(".bat", StringComparison.Ordinal))))
                    continue;

                string destination = Path.GetFullPath(Path.Combine(root, path));
                if (!destination.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Недопустимый путь во встроенном архиве.");
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination);
            }
            Bin = Path.Combine(root, "bin");

            using Stream license = Assembly.GetExecutingAssembly().GetManifestResourceStream("Flowseal-LICENSE.txt")!;
            using (var licenseFile = new FileStream(Path.Combine(root, "LICENSE.txt"), FileMode.CreateNew))
                license.CopyTo(licenseFile);

            string lists = Path.Combine(root, "lists");
            File.WriteAllText(Path.Combine(lists, "ipset-exclude-user.txt"), "203.0.113.113/32\r\n");
            File.WriteAllLines(Path.Combine(lists, "list-general-user.txt"), SoundCloud.Domains);
            File.WriteAllText(Path.Combine(lists, "list-exclude-user.txt"), "domain.example.abc\r\n");

            var bases = Catalog.ToDictionary(item=>item.Alt, item=>ReadStrategy(root,Bin,item.Name,item.Alt));
            Candidates = Catalog.SelectMany(item => new[] {
                Tune(bases[item.Alt],false,bases), Tune(bases[item.Alt],true,bases)
            }).ToArray();
            Profiles = Candidates.DistinctBy(x => x.Name).ToArray();

            foreach (string file in new[] { "winws2.exe", "WinDivert.dll", "WinDivert64.sys", "cygwin1.dll" })
                if (!File.Exists(Path.Combine(Bin, file)))
                    throw new InvalidDataException($"В сетевом модуле отсутствует {file}.");

            if (Profiles.Length != 10 || Profiles.Select(x => x.Name).Distinct().Count() != 10)
                throw new InvalidDataException($"Ожидалось 10 разных профилей, найдено {Profiles.Length}.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static string CreateWorkspace(bool elevated)
    {
        // The non-elevated preview and diagnostics never execute the extracted files.
        if (!elevated)
            return Directory.CreateTempSubdirectory("Blank_link-").FullName;

        var parent = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (string.IsNullOrEmpty(parent))
            throw new DirectoryNotFoundException("Windows не вернула путь к Program Files.");

        var group = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var policy = new DirectorySecurity();
        policy.SetOwner(group);
        policy.SetAccessRuleProtection(true, false);
        foreach (var sid in new[] { group, system })
            policy.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));

        var folder = new DirectoryInfo(Path.Combine(parent, "Blank_link-" + Guid.NewGuid().ToString("N")));
        folder.Create(policy);
        return folder.FullName;
    }

    // Keep the ten user-facing names stable. The extra ALT is a second base for КОНСИ.
    private static readonly (int Alt, string Name)[] Catalog =
    [
        (4,  "КОНСИ<3"),
        (7,  "Даша"),
        (6,  "Эля"),
        (8,  "Полинка"),
        (9,  "Госип"),
        (14, "Каечка"),
        (10, "Злата<?3"),
        (5,  "Персик"),
        (11, "Рыжая"),
        (12, "Машка"),
        (13, "КОНСИ<3")
    ];

    // Keep the upstream port restrictions. Within the voice ranges only IP
    // discovery and STUN setup packets need winws. RTP media stays in Windows.
    internal const string VoiceFilter =
        "not udp or udp.DstPort = 443 or " +
        "(udp.PayloadLength = 74 and udp.Payload32[0] = 0x00010046) or " +
        "(udp.PayloadLength >= 20 and udp.Payload[0] < 0x40 and udp.Payload32[1] = 0x2112A442)";

    // Each base retains its own QUIC and voice setup. Use Flowseal's existing
    // TCP sections only for the affected services, before the general rule.
    private static Strategy Tune(Strategy source, bool reserve, IReadOnlyDictionary<int,Strategy> bases)
    {
        var (discord, video, music) = (source.Alt,reserve) switch
        {
            (8,false)  => (0,0,6),
            (9,false)  => (7,6,14),
            (10,false) => (6,7,4),
            (11,false) => (4,0,7),
            (12,false) => (14,6,7),
            (13,false) => (7,7,6),
            (_,false) => (0,0,0),
            (4,true)  => (7,6,6),
            (5,true)  => (6,7,7),
            (6,true)  => (14,7,14),
            (7,true)  => (4,6,4),
            (8,true)  => (7,7,4),
            (9,true)  => (6,7,6),
            (10,true) => (14,6,14),
            (11,true) => (7,6,6),
            (12,true) => (6,7,4),
            (13,true) => (4,6,14),
            (14,true) => (6,6,7),
            _ => throw new InvalidDataException("Нет правил для выбранного варианта.")
        };
        var extra = new List<string>();
        var labels = new List<string>();
        void Rule(int donor, string title, string from, string filter, string hosts)
        {
            if (donor == 0) return;
            var donorArgs = bases[donor].Arguments;
            int start = Array.IndexOf(donorArgs,"--name="+from);
            if(start<0) throw new InvalidDataException($"В ALT{donor} отсутствует раздел {from}.");
            string[] actions=donorArgs.Skip(start+1).TakeWhile(a=>a!="--new")
                .SkipWhile(a=>!a.StartsWith("--payload=",StringComparison.Ordinal)).ToArray();
            if(actions.Length<2 || actions.Any(a=>!a.StartsWith("--payload=") && !a.StartsWith("--lua-desync=")))
                throw new InvalidDataException($"Неизвестный формат правил ALT{donor}.");
            extra.AddRange(["--name="+title+" TLS","--filter-tcp="+filter,hosts,"--import=h"]);
            extra.AddRange(actions);
            extra.Add("--new");
            labels.Add($"{title} ALT{donor}");
        }
        Rule(music,"SoundCloud","Domain TLS","443","--hostlist-domains="+string.Join(",",SoundCloud.Domains));
        Rule(discord,"Discord","Domain TLS","443,2053,2083,2087,2096,8443",
            "--hostlist-domains=discord.com,discord.gg,discord.media,discordapp.com,discordapp.net,discordcdn.com,discord.co,discord.app,dis.gd");
        Rule(video,"YouTube","Youtube","443",@"--hostlist=..\lists\list-google.txt");
        int insert = Array.IndexOf(source.Arguments,"--name=Domain Quic");
        var args=source.Arguments.ToList();
        args.InsertRange(insert,extra);
        return source with { Reserve=reserve, Arguments=args.ToArray(), Sections=string.Join(", ",labels) };
    }

    private static Strategy ReadStrategy(string root, string bin, string name, int alt)
    {
        string path = Path.Combine(root,$"general (ALT{alt}).bat");
        string[] args = Parse(path, bin, name);
        const string hostList = @"--hostlist=..\lists\list-general-user.txt";
        foreach (string section in new[] { "Domain TLS", "Domain Quic" })
        {
            int index = Array.IndexOf(args, "--name=" + section);
            if (index < 0 || !args.Skip(index).TakeWhile(arg => arg != "--new").Contains(hostList))
                throw new InvalidDataException($"В профиле «{name}» отсутствует список SoundCloud для {section}.");
        }
        if (!args.Contains("--name=Discord Voice") || !args.Contains("--wf-udp-out=443,19294-19344,50000-50100") ||
            args.Contains("--name=GooglevideoWS"))
            throw new InvalidDataException($"Не удалось проверить правила ALT{alt}.");
        return new Strategy(name,alt,false,args);
    }

    private static string[] Parse(string path, string bin, string name)
    {
        string script = File.ReadAllText(path);
        var start = Regex.Match(script, @"(?im)^start[^\r\n]*?winws2\.exe""\s+");
        if (!start.Success)
            throw new InvalidDataException($"В профиле «{name}» отсутствует команда запуска.");

        string command = Regex.Replace(script[(start.Index + start.Length)..], @"\^[ \t]*\r?\n(?:[ \t]*\r?\n)*", " ");
        command = command.Replace("\r\n", "\n").Split('\n')[0]
            .Replace("%LISTS%", @"..\lists\")
            .Replace("%LUA%", @"..\lua\")
            .Replace("%BIN%", @".\")
            .Replace("%GameFilterTCP%", "12")
            .Replace("%GameFilterUDP%", "12")
            .Replace("%YoutubeWSOptions%", "")
            .Replace("%YoutubeWSProfile%", "");

        string[] args = Regex.Matches(command, @"(?:[^\s""]|""[^""]*"")+")
            .Select(token => token.Value.Replace("\"", "")).ToArray();

        if (args.Length < 10 || args.Any(arg => !arg.StartsWith("--") || arg.Contains('%')))
            throw new InvalidDataException($"Некорректные параметры профиля «{name}».");

        // The game filter in Flowseal is optional. Exclude its placeholder port
        // and profiles instead of listening on port 12.
        var game = Array.FindIndex(args, a => a == "--name=GameFilter TCP");
        if (game <= 0 || args[game - 1] != "--new")
            throw new InvalidDataException($"Изменилась структура профиля «{name}».");
        args = args.Take(game - 1).Select(a =>
                (a.StartsWith("--wf-udp-out=") || a.StartsWith("--wf-tcp-out=")) && a.EndsWith(",12")
                ? a[..^3] : a)
            .Prepend("--wf-raw-filter=" + VoiceFilter).ToArray();

        foreach (string arg in args)
        {
            int equals = arg.IndexOf('=');
            if (equals < 0)
                continue;

            string value = arg[(equals + 1)..].TrimStart('@');
            if ((value.StartsWith(@"..\") || value.StartsWith(@".\")) &&
                !File.Exists(Path.Combine(bin, value)))
                throw new InvalidDataException($"В профиле «{name}» отсутствует файл {value}.");
        }
        return args;
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
