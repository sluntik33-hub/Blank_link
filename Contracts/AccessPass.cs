using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace BlankLink.Login;

internal static class AccessPass
{
    internal const int Length = 96;
    internal const long SessionSeconds = 30L * 86400;
    internal const long SignInSeconds = 15 * 60;
    const int TimestampBytes = 8;
    const int SignatureBytes = 64;

    internal static bool IsChallenge(string value) =>
        value.Length == 32 && value.All(char.IsAsciiHexDigit);

    static bool IsLogin(string value) =>
        value.Length == 15 && value.StartsWith("bl-", StringComparison.Ordinal) &&
        value.Skip(3).All(char.IsAsciiHexDigit);

    static byte[] Message(string login, string challenge, long issued) =>
        Encoding.ASCII.GetBytes(FormattableString.Invariant(
            $"Blank_link Windows access v1\n{login}\n{challenge}\n{issued}"));

    internal static string Issue(ECDsa signer, string login, string challenge, long issued)
    {
        if (!IsLogin(login) || !IsChallenge(challenge))
            throw new ArgumentException("Неверные данные для выдачи доступа.");
        var data = new byte[TimestampBytes + SignatureBytes];
        BinaryPrimitives.WriteInt64BigEndian(data, issued);
        byte[] signature = signer.SignData(Message(login, challenge, issued),
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        if (signature.Length != SignatureBytes)
            throw new CryptographicException("Ожидался ключ P-256.");
        signature.CopyTo(data, TimestampBytes);
        return Convert.ToBase64String(data).Replace('+', '-').Replace('/', '_');
    }

    internal static long? Verify(ECDsa verifier, string login, string challenge,
        string password, long now, bool newLogin)
    {
        if (!IsLogin(login) || !IsChallenge(challenge) || password.Length != Length ||
            !password.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return null;

        Span<byte> data = stackalloc byte[TimestampBytes + SignatureBytes];
        if (!Convert.TryFromBase64String(password.Replace('-', '+').Replace('_', '/'), data, out int size) ||
            size != data.Length) return null;

        long issued = BinaryPrimitives.ReadInt64BigEndian(data);
        long ageLimit = newLogin ? SignInSeconds : SessionSeconds;
        if (issued > now + 60 || issued <= now - ageLimit) return null;

        return verifier.VerifyData(Message(login, challenge, issued), data[TimestampBytes..],
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
            ? issued + SessionSeconds : null;
    }
}
