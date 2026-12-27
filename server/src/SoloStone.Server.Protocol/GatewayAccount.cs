using System.Security.Cryptography;
using System.Text;

namespace SoloStone.Server.Protocol;

// A 401 at the trusted HTTPS gateway is distinct from a failed TLS / hello handshake.
public sealed class GatewayAccessDeniedException() : IOException("网关未接受登录信息。");

// Account names belong solely to the admission gateway. Roster names and the device
// signing identity stay unchanged, as do all v3 gameplay and replay messages.
public static class GatewayAccount
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static bool ValidName(string? name) => name is { Length: >= 1 and <= 64 } &&
        char.IsAsciiLetterOrDigit(name[0]) &&
        name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.' or '@');

    public static bool ValidPassphrase(string? value)
    {
        if (value is not { Length: >= 15 and <= 256 } || value.Any(char.IsControl)) return false;
        try { _ = Utf8.GetByteCount(value); }
        catch (EncoderFallbackException) { return false; }
        return value.EnumerateRunes().Count() is >= 15 and <= 128;
    }

    // Basic is used only with the named WSS transport, never a redirect or query.
    public static string Authorization(string name, string passphrase)
    {
        if (!ValidName(name) || !ValidPassphrase(passphrase)) throw new InvalidDataException("invalid_gateway_credentials");
        byte[] bytes = Utf8.GetBytes(name + ":" + passphrase);
        try { return "Basic " + Convert.ToBase64String(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public static bool TryRead(string? header, out string name, out string passphrase)
    {
        name = passphrase = "";
        if (header is not { Length: > 6 and <= 800 } || !header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase)
            || header.AsSpan(6).ContainsAny(" \r\n\t,")) return false;
        Span<byte> buffer = stackalloc byte[580];
        try
        {
            if (!Convert.TryFromBase64Chars(header.AsSpan(6), buffer, out int size)) return false;
            int colon = buffer[..size].IndexOf((byte)':');
            if (colon is < 1 or > 64) return false;
            string account = Utf8.GetString(buffer[..colon]);
            string phrase = Utf8.GetString(buffer[(colon + 1)..size]);
            if (!ValidName(account) || !ValidPassphrase(phrase)) return false;
            name = account;
            passphrase = phrase;
            return true;
        }
        catch (DecoderFallbackException) { return false; }
        finally { CryptographicOperations.ZeroMemory(buffer); }
    }
}
