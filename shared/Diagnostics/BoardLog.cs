#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SoloStone.Diagnostics;

// Intentionally no free-text payloads: paths, nicknames, request bodies, stack traces, credentials,
// PSKs, player IDs, match IDs, deck selections and game state cannot be accidentally formatted here.
internal enum BoardEvent
{
    LauncherOpened, PlayerOpened, System64Bit, Runtime, FreeGiB, ExistingCopy, GameProcesses, LauncherProcesses,
    HelperProcesses, CheckStarted, CheckComplete, StartRequested, StartCancelled, DirectoryCheck, SourceFound,
    ClientFilesMissing, ClientReferenceMatch, ClientOtherBuild, ClientCheckUnavailable, CurrentCopyInvalid,
    SandboxCache, PlayerCache, Primary, Alternate, LockProbe, LockNew, LockExisting, LockReadOnly, LockDirectory,
    LockWait, LockBusy, Locked, AccessDenied, WriteProbe, WriteTest, ExistingVerified, Extract, Verify, Commit, Complete,
    PreparingCopy, RefreshingCopy, CopyProcessExit, CopyReady, StartingGame, GameProcessStarted,
    StartingPlayer, PlayerProcessStarted, SetupError, SetupCancelled, AlreadyRunning, RuntimeError,
    LoginPrompt, LoginCancelled, LoginSubmitted, IdentityStarted, IdentityOnline, IdentityProblem, GameLinkReady,
    GameLinkFailed, ConnectAttempt, Connected, ConnectDenied, ConnectFailed, Disconnected, Recovered, DeckList,
    DeckApplied, DeckRejected, InviteSent, InviteReceived, InviteAccepted, InviteDeclined, InviteEnded,
    MatchReady, BoardMissing, AttachRequested, AttachFailed, VerifiedOpening, OpeningConsumed, BoardInput,
    BoardStopped, BoardRejected, PeerLost, PeerBack, MatchFinished, BackToLobby, PlayerExit,
    ServerDenied, StorageUnavailable, SetupBusy, InvitationFailed, LobbyProblem, ActionProblem,
    BoardProblem, GameAlreadyRunning, HelperAlreadyRunning, CopyCheck, CopyWaiting, SourceFingerprint,
    PreviousRun, LaunchStage, CheckHeld, CheckRefused, CheckReleased, PreviousReady, WrapperStarted,
    WrapperExited, BindingCountMissing, InitFailure, InvalidMarker, GameBootFailed, GameBootTimeout,
    InstanceVerified, GameExited, TransportClosing, GameNotRunning, LaunchWaiting, CopyVersion,
    VersionMajor, VersionMinor, VersionPatch, SourceDiffers, InstalledBuild, BindingFailure,
    ReportUnavailable, ClientReadFailed, OwnerMarkerMissing, LiveReady, FormatSelected,
    LocalPathNonAscii, AsciiProfile, AsciiLocationError, PreviousProfile, OriginalLauncherFound,
    OriginalGameFound, CopyStructure, CopyMarker, MonoPathEncoding, AgentClosing, AgentStopped, AgentStillRunning,
    OldCopyExists, LegacyLoaderStatus, LoaderStatus, GamePathAscii, RootPermissionCheck, MissingClient,
    CurrentDifferences, LegacyDifferences, ExportFailed, PatchError, MissingMember, TypeLoad, DependencyMissing, SystemDenied,
    CopyWorkerStage, CopyPercent, CopyIntegrityFailed, CopyWorkerError, LoaderUpdateAvailable, LoaderUpdated,
    MonoCompatVerified, PreviousLocalFix, CopyWorkerHResult, ResultPublished, ResultAcknowledged,
    ArenaOpened, ArenaClosed, StatisticsReceived, StatisticsFailed, GameWatchStarted, GameWatchExited,
    RunningOwnership, ReattachedGame, LibraryRead, LibraryStored, LibraryRejected, ProfileDecksRead, LibraryExported,
    LocalDataExported, LocalDataImported, LocalDataRejected, CopyLocationChanged, CopyLocationReset,
    CopyLocationRejected, ResumeOffered, ResumeRecovered, ResumeRejected, ResumeCleared, BoardReattachRequested,
    BoardReattachStarted
}

internal sealed class BoardLog
{
    internal const string SessionVariable = "HOU_BOARD_DIAG_SESSION";
    private const int MaximumLength = 512 * 1024;
    private static readonly Regex SessionPattern = new Regex(@"\A[0-9]{8}-[0-9]{6}-[a-f0-9]{10}\z",
        RegexOptions.CultureInvariant);
    private readonly object gate = new object();
    private readonly Queue<string> lines = new Queue<string>();
    private readonly string component;
    private readonly string[] roots;
    private int rootIndex;
    private string? file;
    internal string Session { get; }
    private const string FilePrefix="FreeHearthstone-";
    internal string FileName => FilePrefix + Session + ".txt";
    internal string? Location { get { lock (gate) return file; } }
    internal string LocationLabel => Location == null ? "仅保留在当前窗口" :
        (rootIndex == 0 ? @"%LOCALAPPDATA%" : @"%TEMP%") + @"\FreeHearthstone\Diagnostics";
    internal static BoardLog? Current { get; private set; }

    private static string NewSession() => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
        + "-" + Guid.NewGuid().ToString("N").Substring(0, 10);

    internal static BoardLog Begin(bool player)
    {
        string? inherited = player ? Environment.GetEnvironmentVariable(SessionVariable) : null;
        string primary = "", temp = "";
        try { primary = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        try { temp = Path.GetTempPath(); }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        Current = new BoardLog(primary, temp, player, inherited);
        return Current;
    }

    internal BoardLog(string primary, string temp, bool player, string? inherited = null)
    {
        component = player ? "PLAYER" : "SETUP";
        bool resume = player && inherited != null && inherited.Length == 26 && SessionPattern.IsMatch(inherited);
        Session = resume ? inherited! : NewSession();
        roots = new[] { primary, temp };
        if (!resume || !SelectFile(true)) SelectFile(false);
        Record(player ? BoardEvent.PlayerOpened : BoardEvent.LauncherOpened);
        Record(BoardEvent.System64Bit, Environment.Is64BitOperatingSystem ? 1 : 0);
        Record(BoardEvent.Runtime, Environment.Version.Major);
    }

    private static bool Ordinary(string parent)
    {
        for (var folder = new DirectoryInfo(parent); folder != null; folder = folder.Parent)
            if (folder.Exists && (folder.Attributes & FileAttributes.ReparsePoint) != 0) return false;
        return true;
    }

    private bool SelectFile(bool existing)
    {
        for (int i = 0; i < roots.Length; i++)
        {
            try
            {
                string root = roots[i];
                if (string.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) || root.StartsWith(@"\\", StringComparison.Ordinal))
                    continue;
                string dir = Path.Combine(root, "FreeHearthstone", "Diagnostics");
                string path = Path.Combine(dir, FileName);
                if (!Ordinary(dir)) continue;
                if (existing)
                {
                    if (!SafeFile(path)) continue;
                    using var input = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
                    if (input.ReadLine() != Header) continue;
                }
                else
                {
                    Directory.CreateDirectory(dir);
                    if (!Ordinary(dir)) continue;
                    using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                    using var writer = new StreamWriter(output, new UTF8Encoding(true));
                    writer.WriteLine(Header);
                    foreach (var line in lines) writer.WriteLine(line);
                }
                rootIndex = i;
                file = path;
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { }
        }
        return false;
    }

    private string Header => "FreeHearthstone | " + Session + " | UTC | local diagnostics";
    private static bool SafeFile(string path)
    {
        var f = new FileInfo(path);
        return f.Exists && (f.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0 &&
            f.Length <= MaximumLength && Ordinary(f.DirectoryName!);
    }

    internal void Record(BoardEvent code, int? value = null, Exception? error = null)
    {
        lock (gate)
        {
            var line = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) +
                " " + component + " " + code;
            if (value.HasValue)
            {
                if (code is BoardEvent.AccessDenied or BoardEvent.LockBusy or BoardEvent.LockWait)
                    line += " hr=0x" + value.Value.ToString("X8", CultureInfo.InvariantCulture)
                        + " win32=" + (value.Value & 0xffff).ToString(CultureInfo.InvariantCulture);
                else line += " value=" + value.Value.ToString(CultureInfo.InvariantCulture);
            }
            if (error != null)
            {
                var reason = error.GetBaseException();
                line += " hr=0x" + reason.HResult.ToString("X8", CultureInfo.InvariantCulture);
                if (reason is Win32Exception native) line += " win32=" + native.NativeErrorCode.ToString(CultureInfo.InvariantCulture);
                else if ((reason.HResult & 0xffff0000L) == 0x80070000L)
                    line += " win32=" + (reason.HResult & 0xffff).ToString(CultureInfo.InvariantCulture);
                line += reason switch
                {
                    UnauthorizedAccessException => " access", SocketException => " socket", IOException => " io",
                    InvalidDataException => " data", OperationCanceledException => " cancelled",
                    System.Security.Cryptography.CryptographicException => " key", Win32Exception => " system",
                    _ => " runtime"
                };
            }
            if (lines.Count >= 400) lines.Dequeue();
            lines.Enqueue(line);
            if (file == null) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    if (!SafeFile(file)) break;
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.Read);
                    stream.Seek(0, SeekOrigin.End);
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                    writer.WriteLine(line);
                    return;
                }
                catch (IOException e) when ((e.HResult & 0xffff) is 32 or 33) { Thread.Sleep(10); }
                catch (Exception e) when (e is not OutOfMemoryException) { break; }
            }
            // Disk trouble must never block setup or a match. Preserve the in-memory copy even
            // if both locations reject writes. Only a newly-created file can be used as a fallback.
            file = null;
            if (rootIndex == 0) SelectFile(false);
        }
    }

    internal string Summary()
    {
        lock (gate) return Header + Environment.NewLine + string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

    // The desktop and game companion can still be running. Include only the other writer's
    // validated events from this session as well as structured lines from recent sessions.
    internal string Recent()
    {
        var output = new StringBuilder();
        var names = new HashSet<string>(Enum.GetNames(typeof(BoardEvent)), StringComparer.Ordinal);
        var rule = new Regex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}:[0-9]{2}\.[0-9]{3}Z (SETUP|PLAYER) ([A-Za-z]{2,40})( value=-?[0-9]{1,10})?( hr=0x[0-9A-F]{8})?( win32=-?[0-9]{1,10})?( access| socket| io| data| cancelled| key| system| runtime)?\z",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        string? location = Location;
        if (location == null) return "";
        try
        {
            var dir = new DirectoryInfo(Path.GetDirectoryName(location)!);
            if (!Ordinary(dir.FullName)) return "";
            foreach (var item in dir.EnumerateFiles("FreeHearthstone-*.txt").Where(f =>
                f.Name.Length == FilePrefix.Length+30 && SessionPattern.IsMatch(f.Name.Substring(FilePrefix.Length,26)) &&
                (f.Name == FileName || f.LastWriteTimeUtc > DateTime.UtcNow.AddDays(-2)))
                .OrderByDescending(f => f.Name == FileName).ThenByDescending(f => f.LastWriteTimeUtc).Take(3))
            {
                if (!SafeFile(item.FullName)) continue;
                using var stream = new FileStream(item.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                string prefix = reader.ReadLine() ?? "";
                string suffix = " | " + item.Name.Substring(FilePrefix.Length,26) + " | UTC | local diagnostics";
                if (prefix != "FreeHearthstone" + suffix) continue;
                bool current = item.Name == FileName;
                if (!current) output.AppendLine("--- previous run ---");
                var safe = new Queue<string>();
                for (int i = 0; i < 16000 && reader.ReadLine() is string line; i++)
                {
                    if (line.Length > 150) continue;
                    var match = rule.Match(line);
                    if (!match.Success || !names.Contains(match.Groups[2].Value) ||
                        current && match.Groups[1].Value == component) continue;
                    if (safe.Count == 600) safe.Dequeue();
                    safe.Enqueue(line);
                }
                if (current && safe.Count != 0) output.AppendLine("--- linked component ---");
                foreach (string entry in safe) output.AppendLine(entry);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        return output.ToString();
    }
}
