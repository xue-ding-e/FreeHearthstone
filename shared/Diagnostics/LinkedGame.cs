#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace SoloStone.Diagnostics;

// This file is compiled into the installer and the desktop companion, never the game. It
// observes one process, not "any Hearthstone.exe". It has no API for terminating that process.
internal sealed class LinkedGame : IDisposable
{
    internal const string RunVariable = "HOU_LINKED_GAME_RUN";
    internal const string BirthVariable = "HOU_LINKED_GAME_BIRTH";
    private readonly Process process;
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    internal CancellationToken Ended => lifetime.Token;
    internal Guid Run { get; }
    internal IntPtr MainWindow
    {
        get
        {
            try { process.Refresh(); return process.HasExited ? IntPtr.Zero : process.MainWindowHandle; }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception) { return IntPtr.Zero; }
        }
    }
    internal long Birth { get; }

    private LinkedGame(Process process, Guid run, long birth)
    {
        this.process = process;
        Run = run;
        Birth = birth;
        process.Exited += OnExit;
        process.EnableRaisingEvents = true;
        if (process.HasExited) OnExit(process, EventArgs.Empty);
    }

    private void OnExit(object? sender, EventArgs args)
    {
        try { lifetime.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        process.Exited -= OnExit;
        process.Dispose();
        lifetime.Dispose();
    }

    internal static string[] Lines(string path, int limit = 8192)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 1 || info.Length > limit ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0) return Array.Empty<string>();
            for (var dir = info.Directory; dir != null; dir = dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) return Array.Empty<string>();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > limit) return Array.Empty<string>();
            using var reader = new StreamReader(stream);
            var chars = new char[limit + 1];
            int n = reader.ReadBlock(chars, 0, chars.Length);
            if (n > limit) return Array.Empty<string>();
            return new string(chars, 0, n).Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException)
        { return Array.Empty<string>(); }
    }

    internal static Guid FirstId(string[] lines) =>
        lines.Length != 0 && Guid.TryParseExact(lines[0], "D", out var id) ? id : Guid.Empty;

    internal static Guid CurrentRun(string reports) =>
        FirstId(Lines(Path.Combine(reports, "startup-stage.txt"), 512));

    internal static bool Ready(string reports, Guid run, out int pid)
    {
        pid = 0;
        if (run == Guid.Empty || run != CurrentRun(reports)) return false;
        var check = Lines(Path.Combine(reports, "client-check.txt"));
        var loaded = Lines(Path.Combine(reports, "plugin-loaded.txt"), 2048);
        var owner = Lines(Path.Combine(reports, "linked-game.txt"), 256);
        return check.Contains("runId=" + run.ToString("D")) && check.Contains("state=released") &&
            check.Contains("check=cards") && loaded.Length >= 2 && FirstId(loaded) == run &&
            owner.Length == 2 && FirstId(owner) == run &&
            int.TryParse(owner[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid) && pid > 0;
    }

    internal static LinkedGame? Open(string mods, Guid expectedRun, long notBefore, long expectedBirth = 0)
    {
        string reports = Path.Combine(mods, "reports");
        if (!Ready(reports, expectedRun, out int pid)) return null;
        var owner = Observe(pid, Path.Combine(mods, "client", "Hearthstone.exe"), expectedRun, notBefore, expectedBirth);
        if (owner == null) return null;
        if (Ready(reports, expectedRun, out int confirmed) && confirmed == pid && !owner.Ended.IsCancellationRequested)
            return owner;
        owner.Dispose();
        return null;
    }

    // Separate for deterministic tests with a disposable child executable.
    internal static LinkedGame? Observe(int pid, string expectedImage, Guid run, long notBefore, long expectedBirth)
    {
        Process? candidate = null;
        try
        {
            using var self = Process.GetCurrentProcess();
            candidate = Process.GetProcessById(pid);
            if (candidate.HasExited || candidate.SessionId != self.SessionId || run == Guid.Empty) return null;
            string? image = candidate.MainModule?.FileName;
            if (string.IsNullOrEmpty(image) || !string.Equals(Path.GetFullPath(expectedImage),
                Path.GetFullPath(image!), StringComparison.OrdinalIgnoreCase)) return null;
            long birth = candidate.StartTime.ToUniversalTime().Ticks;
            if (birth < notBefore || expectedBirth != 0 && expectedBirth != birth) return null;
            var result = new LinkedGame(candidate, run, birth);
            candidate = null;
            if (!result.Ended.IsCancellationRequested) return result;
            result.Dispose();
            return null;
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or Win32Exception or
            IOException or UnauthorizedAccessException or NotSupportedException) { return null; }
        finally { candidate?.Dispose(); }
    }

    internal void Bind(ProcessStartInfo child)
    {
        Ended.ThrowIfCancellationRequested();
        child.EnvironmentVariables[RunVariable] = Run.ToString("D");
        child.EnvironmentVariables[BirthVariable] = Birth.ToString(CultureInfo.InvariantCulture);
    }

    internal static LinkedGame? Inherit(string mods)
    {
        string? run = Environment.GetEnvironmentVariable(RunVariable);
        string? stamp = Environment.GetEnvironmentVariable(BirthVariable);
        if (!Guid.TryParseExact(run, "D", out Guid expected) ||
            !long.TryParse(stamp, NumberStyles.None, CultureInfo.InvariantCulture, out long birth) || birth <= 0)
            return null;
        return Open(mods, expected, 0, birth);
    }
}
