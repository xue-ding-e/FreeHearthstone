#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed class BootFailure : Exception
{
    internal int Code { get; }
    internal BootFailure(int code, string safeHint) : base(safeHint) => Code = code;
}

// Never infer that a game is running from the outer SoloStone progress dialog. It can remain
// alive on its error screen after the actual game exits. Compare the run markers, not just mtime.
internal sealed class StartupEvidence
{
    internal readonly Guid Run;
    internal readonly int Stage;
    internal readonly bool Held, Refused, Released, Loaded;

    internal StartupEvidence(string reports)
    {
        var stage = LinkedGame.Lines(Path.Combine(reports, "startup-stage.txt"), 512);
        Run = LinkedGame.FirstId(stage);
        if (Run == Guid.Empty) return;
        Stage = stage.Length < 2 ? 0 : stage[1] switch
        {
            "checking client bindings" => 1,
            "checking network isolation" => 2,
            "loading card data and game features" => 3,
            "opening saves" => 4,
            _ => 0
        };
        var check = LinkedGame.Lines(Path.Combine(reports, "client-check.txt"));
        if (!check.Contains("runId=" + Run.ToString("D"))) return;
        Held = check.Contains("state=held");
        Refused = check.Contains("state=refused");
        Released = check.Contains("state=released") && check.Contains("check=cards");
        Loaded = Released && LinkedGame.FirstId(LinkedGame.Lines(Path.Combine(reports, "plugin-loaded.txt"), 2048)) == Run;
    }

    internal string StageText => Stage switch
    {
        1 => "客户端接口检查", 2 => "网络隔离检查", 3 => "卡牌数据检查", 4 => "副本初始化",
        _ => "游戏启动"
    };

    internal void Record(BoardLog log, bool previous)
    {
        if (previous) log.Record(BoardEvent.PreviousRun);
        log.Record(BoardEvent.LaunchStage, Stage);
        if (Refused) log.Record(BoardEvent.CheckRefused);
        else if (Held) log.Record(BoardEvent.CheckHeld);
        else if (Released) log.Record(BoardEvent.CheckReleased);
        else log.Record(BoardEvent.ReportUnavailable);
        if (previous && Loaded) log.Record(BoardEvent.PreviousReady);
    }

    // Only aggregate fixed failure classes. Never append raw Unity lines, stack traces or paths.
    internal static void FailureDetails(string reports, BoardLog log)
    {
        string path = Path.Combine(reports, "Unity.log");
        try
        {
            BundleInstall.RequireOrdinaryPath(reports);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            const int limit = 384 * 1024;
            if (source.Length > limit) source.Seek(-limit, SeekOrigin.End);
            using var reader = new StreamReader(source);
            var buffer = new char[limit];
            var text = new string(buffer, 0, reader.ReadBlock(buffer, 0, buffer.Length));
            var missing = Regex.Match(text, @"CLIENT_CHECK bindings rows=[0-9]{1,6} missing=([0-9]{1,6})");
            if (missing.Success && int.TryParse(missing.Groups[1].Value, out int count))
                log.Record(BoardEvent.BindingCountMissing, count);
            int start = text.LastIndexOf("Offline probe initialization failed", StringComparison.Ordinal);
            if (start < 0) return;
            log.Record(BoardEvent.InitFailure);
            string detail = text.Substring(start, Math.Min(8192, text.Length - start));
            if (detail.Contains("ExecutionEngineException") &&
                (detail.Contains("Illegal byte sequence") || detail.Contains("String conversion error")))
                log.Record(BoardEvent.MonoPathEncoding);
            if (detail.Contains("HarmonyLib.") || detail.Contains("HarmonyException")) log.Record(BoardEvent.PatchError);
            if (detail.Contains("MissingMemberException") || detail.Contains("MissingMethodException") ||
                detail.Contains("MissingFieldException")) log.Record(BoardEvent.MissingMember);
            if (detail.Contains("TypeLoadException")) log.Record(BoardEvent.TypeLoad);
            if (detail.Contains("FileNotFoundException") || detail.Contains("FileLoadException")) log.Record(BoardEvent.DependencyMissing);
            if (detail.Contains("UnauthorizedAccessException")) log.Record(BoardEvent.SystemDenied);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { log.Record(BoardEvent.ReportUnavailable, error: ex); }
    }

    internal static string DescribePrevious(string reports, BoardLog log)
    {
        var prior = new StartupEvidence(reports);
        if (prior.Run == Guid.Empty) return "没有可核对的上次启动记录。";
        prior.Record(log, true);
        if (prior.Loaded) return "上次启动曾完成初始化。";
        FailureDetails(reports, log);
        return "上次记录停在“" + prior.StageText + "”，" +
            (prior.Refused ? "客户端检查未通过。" : "未见同一轮的启动完成标记。");
    }

    internal static BootFailure Stop(StartupEvidence? last)
    {
        if (last?.Stage == 1)
            return new BootFailure(242, "游戏停在客户端接口检查。请保留副本，用「导出诊断」反馈。本次没有启动联机助手。");
        if (last?.Refused == true) return new BootFailure(243, "客户端自检未通过。请核对副本版本并导出诊断。");
        if (last?.Loaded == true) return new BootFailure(244, "未能确认本次游戏进程。请保留诊断，不要启动第二个助手。");
        return new BootFailure(241, "未确认游戏完成启动。请在工具页导出排障包。");
    }

    internal static async Task<LinkedGame> Wait(string mods, Guid previous, long notBefore, Process wrapper,
        BoardLog log, Action<string> progress, CancellationToken token)
    {
        string reports = Path.Combine(mods, "reports");
        var elapsed = Stopwatch.StartNew();
        int nextNotice = 15;
        StartupEvidence? last = null;
        TimeSpan? loadedAt = null;
        TimeSpan? missingAt = null;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var snapshot = new StartupEvidence(reports);
            if (snapshot.Run != previous && snapshot.Run != Guid.Empty)
            {
                if (last == null || last.Run != snapshot.Run || last.Stage != snapshot.Stage ||
                    last.Refused != snapshot.Refused || last.Held != snapshot.Held || last.Released != snapshot.Released)
                {
                    snapshot.Record(log, false);
                    progress(snapshot.StageText);
                }
                last = snapshot;
                if (snapshot.Refused) break;
                if (snapshot.Loaded)
                {
                    var verified = LinkedGame.Open(mods, snapshot.Run, notBefore);
                    if (verified != null)
                    {
                        log.Record(BoardEvent.InstanceVerified);
                        return verified;
                    }
                    loadedAt ??= elapsed.Elapsed;
                    if ((elapsed.Elapsed - loadedAt.Value).TotalSeconds > 6)
                    { log.Record(BoardEvent.OwnerMarkerMissing); break; }
                }
                // Board launch has no modal window. Keep the marker grace period on process exit.
                if (RunningGame()) missingAt = null;
                else
                {
                    missingAt ??= elapsed.Elapsed;
                    if ((elapsed.Elapsed - missingAt.Value).TotalSeconds > 2) break;
                }
            }
            if (wrapper.HasExited)
            {
                log.Record(BoardEvent.WrapperExited, wrapper.ExitCode);
                if (last == null) throw new BootFailure(231, "游戏启动前引导程序已退出。请确认游戏和战网已关闭，并检查副本校验报告。");
                break;
            }
            if (elapsed.Elapsed.TotalSeconds >= nextNotice)
            {
                log.Record(BoardEvent.LaunchWaiting, nextNotice);
                nextNotice += 15;
            }
            if (elapsed.Elapsed.TotalMinutes > 11)
            {
                log.Record(BoardEvent.GameBootTimeout);
                throw new BootFailure(245, "未等到本次游戏通过检查。没有关闭任何程序，请先确认游戏窗口的实际状态。");
            }
            await Task.Delay(400, token);
        }
        log.Record(BoardEvent.GameBootFailed);
        if (last != null) FailureDetails(reports, log);
        throw Stop(last);
    }

    private static bool RunningGame()
    {
        try
        {
            var matches = Process.GetProcessesByName("Hearthstone");
            try { return matches.Length > 0; }
            finally { foreach (var p in matches) p.Dispose(); }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { return true; }
    }
}
#endif
