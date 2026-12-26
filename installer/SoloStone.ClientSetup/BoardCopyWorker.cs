#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

// The board UI owns setup. The child is a worker, not a second UI requiring an acknowledgement.
// Consume both pipes concurrently. Only the small numeric progress contract can reach the log or UI.
internal static class BoardCopyWorker
{
    internal static ProcessStartInfo Request(string executable, string source, bool refresh)
    {
        if (!refresh && (string.IsNullOrWhiteSpace(source) || !Path.IsPathRooted(source) ||
            source.Contains("\"") || source.Contains("\r") || source.Contains("\n")))
            throw new InvalidDataException("请选择有效的游戏目录。");
        string command = refresh ? "refresh-sandbox" : "setup";
        string arguments = command + " --modded " + BoardPaths.Flag + " --quiet";
        if (!refresh) arguments += " --source \"" + source.TrimEnd('\\') + "\"";
        return new ProcessStartInfo(executable, arguments)
        {
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
    }

    internal static bool Parse(string? line, out int stage, out int percent)
    {
        stage = percent = -1;
        if (line == null || line.Length > 72 || !line.StartsWith("BOARD_COPY|", StringComparison.Ordinal)) return false;
        var f = line.Split('|');
        if (f.Length != 4 || !int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out stage) ||
            stage < 0 || stage > 5 || !long.TryParse(f[2], NumberStyles.None, CultureInfo.InvariantCulture, out long done) ||
            !long.TryParse(f[3], NumberStyles.None, CultureInfo.InvariantCulture, out long total) || done > total)
            return false;
        percent = total == 0 ? 0 : (int)(100m * done / total);
        return true;
    }

    internal static BootFailure? Failure(int code) => code switch
    {
        203 => new(code, "检测到游戏或战网仍在运行。请正常退出后重试。"),
        205 => new(code, "另一个窗口正在准备副本，请等它完成，不要删除锁文件。"),
        206 => new(code, "战网更新代理还未退出。请等待更新完成，退出战网后重试。"),
        211 => new(code, "副本文件被占用。请关闭正在使用该副本的程序后重试。"),
        215 => new(code, "副本所在磁盘可用空间不足。首次准备约需 13 GB，并请预留额外空间；可在准备窗口更改副本位置后重试。"),
        216 => new(code, "部分文件的路径过长，无法准备副本。请保留现有文件。"),
        220 => new(code, "副本准备失败。请保留安装记录和游戏文件。"),
        221 => new(code, "Windows 拒绝读取或写入副本。请使用原来的 Windows 账户，保留目录权限。"),
        223 => new(code, "检测到未完成的副本或已有文件。未覆盖它们，请勿手改安装记录。"),
        224 => new(code, "复制或升级时文件校验失败。请保留现有文件，不要手动换 DLL。"),
        225 => new(code, "游戏版本或绑定检查未通过，当前安装包无法安全准备这份副本。"),
        250 => new(code, "副本与安装记录不一致。请保留原文件，不要改路径或创建目录链接。"),
        251 => new(code, "MonoMod.Utils.dll 校验失败。请保留现有文件，不要手动换 DLL。"),
        _ => null
    };

    internal static bool ParseError(string? line, out int code, out int hr)
    {
        code = hr = 0;
        if (line == null || line.Length > 32 || !line.StartsWith("BOARD_COPY_ERROR|", StringComparison.Ordinal)) return false;
        var f = line.Split('|');
        return f.Length == 3 && f[1].Length == 3 && f[2].Length == 8 &&
            int.TryParse(f[1], NumberStyles.None, CultureInfo.InvariantCulture, out code) && Failure(code) != null &&
            int.TryParse(f[2], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out hr);
    }

    internal static int Run(ProcessStartInfo command, Action<int, int>? status, Action<int>? failure = null)
    {
        int previous = -1, last = -1, reason = 0, hresult = 0;
        using var process = new Process { StartInfo = command };
        process.OutputDataReceived += (_, data) =>
        {
            if (!Parse(data.Data, out int stage, out int percent) || stage < previous ||
                (stage == previous && percent <= last)) return;
            previous = stage;
            last = percent;
            status?.Invoke(stage, percent);
        };
        process.ErrorDataReceived += (_, data) =>
        {
            if (reason != 0 || !ParseError(data.Data, out var code, out var hr)) return;
            reason = code;
            hresult = hr;
        };
        if (!process.Start()) throw new InvalidOperationException("无法启动准备程序。");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            if (reason == 0) reason = process.ExitCode switch { 3 => 205, 4 => 223, _ => 220 };
            BoardLog.Current?.Record(BoardEvent.CopyWorkerError, reason);
            if (hresult != 0) BoardLog.Current?.Record(BoardEvent.CopyWorkerHResult, hresult);
            if (reason == 206) BoardLog.Current?.Record(BoardEvent.AgentStillRunning);
            if (reason is 224 or 251) BoardLog.Current?.Record(BoardEvent.CopyIntegrityFailed);
            failure?.Invoke(reason);
        }
        return process.ExitCode;
    }
}
#endif
