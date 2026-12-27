using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SoloStone.Server.Protocol;

// Omitting auth or explicitly disabling account login always leaves the invitation
// gate in place. Configuration errors fail at startup, never as an anonymous mode.
internal sealed record GatewayAuthSettings(string Mode, string? AccountsFile = null);

internal interface IAccountVerifier
{
    bool Verify(string username, string passphrase);
}

internal enum AccessResult { Denied, Accepted, Busy }

internal sealed class GatewayAuthentication
{
    private readonly byte[]? ticketHash;
    private readonly IAccountVerifier? accounts;
    internal bool UsesAccounts => accounts != null;
    private GatewayAuthentication(byte[] hash) => ticketHash = hash;
    internal GatewayAuthentication(IAccountVerifier verifier) => accounts = verifier;

    internal static GatewayAuthentication Create(GatewayAuthSettings? settings, string? ticketFile)
    {
        if (settings is { Mode: "account_password", AccountsFile: { } path })
            return new GatewayAuthentication(FileAccounts.Load(path));
        if (settings is not (null or { Mode: "disabled", AccountsFile: null }))
            throw new InvalidDataException("invalid_gateway_auth");

        var file = PrivateFile(ticketFile, 24, 28);
        var ticket = File.ReadAllText(file.FullName, Encoding.ASCII).Trim();
        if (!WebSocketMatchTransport.ValidTicket(ticket)) throw new InvalidDataException("invalid_ticket");
        return new GatewayAuthentication(Hash(ticket));
    }

    internal static FileInfo PrivateFile(string? path, int min, int max)
    {
        if (!Path.IsPathFullyQualified(path ?? "")) throw new InvalidDataException("invalid_access_file");
        var file = new FileInfo(path!);
        if (!file.Exists || file.Length < min || file.Length > max || file.LinkTarget != null ||
            file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
            (!OperatingSystem.IsWindows() && ((int)File.GetUnixFileMode(file.FullName) & 0x3f) != 0))
            throw new InvalidDataException("invalid_access_file");
        return file;
    }

    private static byte[] Hash(string ticket) => SHA256.HashData(Encoding.ASCII.GetBytes(ticket.ToLowerInvariant()));

    internal AccessResult Request(HttpRequest request)
    {
        var code = request.Headers[WebSocketMatchTransport.TicketHeader];
        var auth = request.Headers.Authorization;
        if (accounts == null) return code.Count == 1 ? Ticket(code[0]) : AccessResult.Denied;
        if (code.Count != 0 || auth.Count != 1 || !GatewayAccount.TryRead(auth[0], out var name, out var phrase))
            return AccessResult.Denied;
        return Account(name, phrase);
    }

    internal AccessResult Form(IFormCollection form)
    {
        if (form.Files.Count != 0) return AccessResult.Denied;
        if (accounts == null)
            return form.Count == 1 && form["code"].Count == 1 ? Ticket(form["code"][0]?.Trim()) : AccessResult.Denied;
        if (form.Count != 2 || form["account"].Count != 1 || form["passphrase"].Count != 1)
            return AccessResult.Denied;
        return Account(form["account"].ToString(), form["passphrase"].ToString());
    }

    private AccessResult Ticket(string? value) =>
        ticketHash != null && WebSocketMatchTransport.ValidTicket(value) &&
        CryptographicOperations.FixedTimeEquals(ticketHash, Hash(value!)) ? AccessResult.Accepted : AccessResult.Denied;

    // Only account mode does expensive work. Limit both parallel derivations and
    // attempts on one account independently of the existing per-address request limit.
    private readonly SemaphoreSlim slots = new(2, 2);
    private readonly Dictionary<string,int> attempts = new(StringComparer.Ordinal);
    private long window = Environment.TickCount64;

    private AccessResult Account(string name, string phrase)
    {
        if (accounts == null || !GatewayAccount.ValidName(name) || !GatewayAccount.ValidPassphrase(phrase))
            return AccessResult.Denied;
        if (!slots.Wait(0)) return AccessResult.Busy;
        try
        {
            lock (attempts)
            {
                long now = Environment.TickCount64;
                if (now - window >= 60_000) { window = now; attempts.Clear(); }
                if ((!attempts.TryGetValue(name, out int count) && attempts.Count >= 4096) || count >= 8)
                    return AccessResult.Busy;
                attempts[name] = count + 1;
            }
            if (!accounts.Verify(name, phrase)) return AccessResult.Denied;
            lock (attempts) attempts.Remove(name);
            return AccessResult.Accepted;
        }
        finally { slots.Release(); }
    }
}

// The verifier is replaceable independently of WSS, the download surface and player identity.
internal sealed class FileAccounts : IAccountVerifier
{
    private const int Iterations = 600_000;
    private sealed record AccountFile(int Schema, string Algorithm, List<Row> Accounts);
    private sealed record Row(string Username, byte[] Salt, byte[] Hash, int Iterations, bool Enabled);
    private readonly Dictionary<string, Row> rows = new(StringComparer.Ordinal);
    private readonly Row unknown = new("", RandomNumberGenerator.GetBytes(16), new byte[32], Iterations, false);

    private FileAccounts() { }

    internal static FileAccounts Load(string path)
    {
        var file = GatewayAuthentication.PrivateFile(path, 2, 2 * 1024 * 1024);
        AccountFile? document;
        try { document = JsonSerializer.Deserialize<AccountFile>(File.ReadAllBytes(file.FullName), ProtocolJson.Options); }
        catch (JsonException) { throw new InvalidDataException("invalid_account_file"); }
        if (document is not { Schema: 1, Algorithm: "pbkdf2-sha256", Accounts.Count: > 0 and <= 4096 })
            throw new InvalidDataException("invalid_account_file");
        var result = new FileAccounts();
        var salts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in document.Accounts)
        {
            if (row is not { Salt.Length: 16, Hash.Length: 32, Iterations: Iterations } ||
                !GatewayAccount.ValidName(row.Username) || !result.rows.TryAdd(row.Username, row) ||
                !salts.Add(Convert.ToBase64String(row.Salt)))
                throw new InvalidDataException("invalid_account_file");
        }
        return result;
    }

    public bool Verify(string username, string passphrase)
    {
        Row row = rows.GetValueOrDefault(username, unknown);
        Span<byte> derived = stackalloc byte[32];
        try
        {
            Rfc2898DeriveBytes.Pbkdf2(passphrase, row.Salt, derived, row.Iterations, HashAlgorithmName.SHA256);
            return CryptographicOperations.FixedTimeEquals(derived, row.Hash) && row.Enabled;
        }
        finally { CryptographicOperations.ZeroMemory(derived); }
    }
}
