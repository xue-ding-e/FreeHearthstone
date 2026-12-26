using System.Globalization;
using System.Text;

namespace SoloStone.MatchLab;

// A linked assistant may be restarted by the player after the game crashed or froze. This is the
// only state that survives that restart: which room this seat was playing, its expiring resume
// token and the public receipt cursor. It lives in the private reports folder next to the seat
// channel, is written only for an in-game linked session, and is removed as soon as the player
// leaves the match or the server refuses the seat. It never crosses to the game plugin.
internal sealed record LinkedResumeTicket(string Endpoint, string MatchId, string Token, string Mode, long LastReceipt)
{
    internal bool Matches(string endpoint) => string.Equals(Endpoint, endpoint, StringComparison.OrdinalIgnoreCase);
    // MatchRoom.Bind sends Guid.ToString() ("D"). Keep the original spelling when re-sending.
    internal bool Valid => (Guid.TryParseExact(MatchId, "D", out var id) || Guid.TryParseExact(MatchId, "N", out id))
        && id != Guid.Empty && MatchId.All(c => char.IsAsciiHexDigit(c) || c == '-')
        && Token is { Length: 64 } && Token.All(char.IsAsciiHexDigit)
        && Endpoint is { Length: > 0 and <= 320 } && !Endpoint.Any(char.IsControl)
        && Mode is "standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual" or "classic_casual"
        && LastReceipt is >= -1 and <= 100000;
    public override string ToString() => "Linked seat (private)";
}

internal static class LinkedResumeStore
{
    internal const string FileName = "resume.ticket";
    private const string Header = "fh-resume-1";

    internal static string PathFor(string directory) => Path.Combine(directory, FileName);

    // A new host can reuse a LAN address, and a preset can rotate its board key.
    // Include the role and exact verification identity before disclosing any seat token.
    internal static string Scope(string endpoint, string role, byte[]? boardKey)
    {
        if (boardKey == null || boardKey.Length == 0) return "";
        var data = Encoding.UTF8.GetBytes(role + "\n" + endpoint.ToLowerInvariant() + "\n" + Convert.ToBase64String(boardKey));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(data));
    }

    internal static LinkedResumeTicket? Load(string directory)
    {
        try
        {
            string path = PathFor(directory);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length is <= 0 or > 4096 || info.LinkTarget != null) return null;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length != 6 || lines[0] != Header ||
                !long.TryParse(lines[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out long receipt)) return null;
            var ticket = new LinkedResumeTicket(lines[1], lines[2], lines[3], lines[4], receipt);
            return ticket.Valid ? ticket : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        { return null; }
    }

    internal static bool Save(string directory, LinkedResumeTicket ticket)
    {
        if (!ticket.Valid) return false;
        string temp = LinkedResumeStore.PathFor(directory) + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllLines(temp, new[] { Header, ticket.Endpoint, ticket.MatchId, ticket.Token, ticket.Mode,
                ticket.LastReceipt.ToString(CultureInfo.InvariantCulture) }, new UTF8Encoding(false));
            File.Move(temp, LinkedResumeStore.PathFor(directory), true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
            return false;
        }
    }

    internal static void Clear(string directory)
    {
        try { File.Delete(PathFor(directory)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

// How many consecutive failed resume attempts the helper makes before clearing the saved seat
// and falling back to the lobby. Re-entering the board restarts the transport, so the first
// resume can meet the previous socket before the server has released it; retry a few times.
internal static class LinkedRejoinPolicy
{
    internal const int TicketAttempts = 3;
    internal const int SavedAttempts = 5;
    internal static bool GiveUp(bool hadSavedSeat, int attempts) => attempts >= (hadSavedSeat ? SavedAttempts : TicketAttempts);
}
