using System.IO;
using System.Security.Cryptography;
using BlankLink.Access;
using BlankLink.Login;

namespace BlankLink.Client;

internal sealed record ClientAccount(string Login, long Until)
{
    internal string Name => Login;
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
        long? until = Verify(login, Challenge, password, newLogin: true);
        if (until == null) return false;

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        Vault.Write(file, string.Join("\n", login, Challenge, password));
        User = new(login, until.Value);
        return true;
    }

    internal bool Restore()
    {
        User = null;
        if (Vault.Read(file)?.Split('\n') is not [string login, string request, string password]) return false;
        long? until = Verify(login, request, password, newLogin: false);
        if (until == null) return false;
        User = new(login, until.Value);
        return true;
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
