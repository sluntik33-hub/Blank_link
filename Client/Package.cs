using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BlankLink.Client;

internal sealed record Strategy(string Name, string Description, string[] Arguments);

internal sealed class Package : IDisposable
{
    private const string Digest = "72B8B9F728F115A448C0CE10E022E868564386881A1430558A57B66BA8328483";
    private readonly string directory;
    internal string Bin { get; }
    internal Strategy[] Profiles { get; }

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

            Profiles = Catalog.Select(item => ReadStrategy(Path.Combine(root,item.File), Bin, item.Name, item.Description)).ToArray();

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

    // Identifiers bind to specific bundled scripts independently of future display order.
    private static readonly (string File, string Name, string Description)[] Catalog =
    [
        ("general (SIMPLE FAKE ALT).bat", "КОНСИ<3", "Меняет временные метки дополнительных пакетов."),
        ("general (ALT7).bat", "Даша", "Разделяет запрос в четырёх точках, в том числе внутри имени сайта."),
        ("general (ALT6).bat", "Эля", "Отделяет один байт запроса с перекрытием по образцу Google."),
        ("general (FAKE TLS AUTO).bat", "Полинка", "Меняет образец TLS и переставляет части запроса."),
        ("general (ALT2).bat", "Госип", "Делит первый запрос после второго байта."),
        ("general (ALT14).bat", "Каечка", "Меняет порядок частей запроса в начале и середине имени сайта."),
        ("general.bat", "Злата<?3", "Базовый профиль. Попробуйте его первым для всех трёх сервисов."),
        ("general (ALT5).bat", "Персик", "Передаёт данные уже при установке соединения. Экспериментальный режим."),
        ("general (FAKE TLS AUTO ALT2).bat", "Рыжая", "Сдвигает номера дополнительных пакетов и делит начало запроса."),
        ("general (FAKE TLS AUTO ALT4).bat", "Машка", "Переставляет части запроса и добавляет серию из 11 повторов."),
    ];

    private static Strategy ReadStrategy(string path, string bin, string name, string description)
    {
        string[] args = Parse(path, bin, name);
        const string hostList = @"--hostlist=..\lists\list-general-user.txt";
        foreach (string section in new[] { "Domain TLS", "Domain Quic" })
        {
            int index = Array.IndexOf(args, "--name=" + section);
            if (index < 0 || !args.Skip(index).TakeWhile(arg => arg != "--new").Contains(hostList))
                throw new InvalidDataException($"В профиле «{name}» отсутствует список SoundCloud для {section}.");
        }
        return new Strategy(name, description, args);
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
            .Replace("%YoutubeWSOptions%", @"--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@..\lua\wssize-compensate.lua --lua-init=@..\lua\wssize-retry.lua")
            .Replace("%YoutubeWSProfile%",
                "--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com " +
                "--payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate " +
                "--in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello " +
                "--lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero --new");

        string[] args = Regex.Matches(command, @"(?:[^\s""]|""[^""]*"")+")
            .Select(token => token.Value.Replace("\"", "")).ToArray();

        if (args.Length < 10 || args.Any(arg => !arg.StartsWith("--") || arg.Contains('%')))
            throw new InvalidDataException($"Некорректные параметры профиля «{name}».");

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
