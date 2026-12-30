using System.IO;
using BlankLink.Access;
using System.Security.Cryptography;
using BlankLink.Login;

namespace BlankLink.Client;

internal sealed record ClientAccount(string Login, long Until, string? Nick = null)
{
    internal string Name => Nick ?? Login;
}

internal sealed class LocalSession
{
    readonly string file;
    readonly string publicKey;
    readonly TimeProvider clock;

    internal LocalSession(string? folder = null, string? verificationKey = null, TimeProvider? time = null)
    {
        folder ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Blank_link");
        file = Path.Combine(folder, "windows-access.bin");
        publicKey = verificationKey ?? OfficialBot.PublicKey;
        clock = time ?? TimeProvider.System;
    }

    internal string Challenge { get; private set; } = NewChallenge();
    internal ClientAccount? User { get; private set; }

    internal string BotLink => $"https://t.me/{OfficialBot.Name}?start=win_{Challenge}";

    internal bool Login(string login, string password)
    {
        login = login.ToLowerInvariant();
        string request = Challenge;
        if (password.StartsWith("P.", StringComparison.Ordinal))
        {
            request = new string('0', 32);
            password = password[2..];
        }
        long? until = Verify(login, request, password, newLogin: true);
        if (until == null) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Vault.Write(file, string.Join("\n", login, request, password));
        User = new(login, until.Value, ReadName(login));
        return true;
    }

    internal bool Restore()
    {
        User = null;
        if (Vault.Read(file)?.Split('\n') is not [string login, string request, string password]) return false;
        long? until = Verify(login, request, password, newLogin: false);
        if (until == null) return false;
        User = new(login, until.Value, ReadName(login));
        return true;
    }

    string NameFile(string login)
    {
        var digest = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(login));
        return Path.Combine(Path.GetDirectoryName(file)!, Convert.ToHexString(digest) + ".name");
    }
    static internal bool ValidDisplayName(string? name) => name is {Length: >0 and <=32} &&
        !string.IsNullOrWhiteSpace(name) && !name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);
    string? ReadName(string login)
    {
        var name=Vault.Read(NameFile(login));
        if (ValidDisplayName(name)) return name;
        string legacy = Path.Combine(Path.GetDirectoryName(file)!, login + ".name");
        name = Vault.Read(legacy);
        if (!ValidDisplayName(name)) return null;
        Vault.Write(NameFile(login), name!);
        File.Delete(legacy);
        return name;
    }
    internal void SaveName(string name)
    {
        if(User==null || !ValidDisplayName(name))throw new ArgumentException("Введите имя от 1 до 32 символов.");
        Vault.Write(NameFile(User.Login),name.Trim());
        User=User with {Nick=name.Trim()};
    }

    internal bool Valid() => User is { } account && account.Until > Now;

    internal void Logout()
    {
        File.Delete(file);
        User = null;
        Challenge = NewChallenge();
    }

    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();

    private static string NewChallenge() => RandomNumberGenerator.GetHexString(32, lowercase: true);

    private long? Verify(string login, string request, string password, bool newLogin)
    {
        using var verifier = ECDsa.Create();
        byte[] key = Convert.FromBase64String(publicKey);
        verifier.ImportSubjectPublicKeyInfo(key, out int read);
        if (read != key.Length || verifier.KeySize != 256) return null;
        return AccessPass.Verify(verifier, login, request, password, Now, newLogin);
    }
}
