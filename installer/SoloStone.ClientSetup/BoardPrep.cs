#if QUICK_PLAY
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Threading;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

// Used by both "check only" and normal launch. Neither path writes to the original game directory.
internal sealed class BoardPrep
{
    private readonly string data;
    private readonly BoardLog log;
    internal BoardEvent Stage { get; private set; } = BoardEvent.DirectoryCheck;
    internal bool AlternateUsed { get; private set; }
    internal bool ReadOnlyLock { get; private set; }
    internal bool OtherBuild { get; private set; }
    internal string? MatchedBuild { get; private set; }
    internal int FreeGiB { get; private set; } = -1;

    [DataContract]
    private sealed class CopyData
    {
        [DataMember(Name = "schema")] public int Schema { get; set; }
        [DataMember(Name = "sandbox")] public string Sandbox { get; set; } = "";
        [DataMember(Name = "installId")] public string Id { get; set; } = "";
        [DataMember(Name = "root")] public string Root { get; set; } = "";
        [DataMember(Name = "clientPath")] public string Client { get; set; } = "";
        [DataMember(Name = "payload")] public PayloadTag? Payload { get; set; }
    }
    [DataContract]
    private sealed class PayloadTag
    {
        [DataMember(Name = "schema")] public int Schema { get; set; }
    }

    internal static void CheckIdentity(string mods, BoardLog log)
    {
        string file = Path.Combine(mods, "install.json");
        string client = Path.Combine(mods, "client");
        BundleInstall.RequireOrdinaryPath(client);
        int mismatch = 0;
        try
        {
            var info = new FileInfo(file);
            if (!info.Exists || info.Length > 8 * 1024 * 1024 || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException();
            using var stream = File.OpenRead(file);
            var item = (CopyData)new DataContractJsonSerializer(typeof(CopyData)).ReadObject(stream)!;
            if (item.Schema != 2 || item.Sandbox != "SoloStoneMods") mismatch |= 1;
            if (!string.Equals(item.Root, mods, StringComparison.OrdinalIgnoreCase)) mismatch |= 2;
            if (!string.Equals(item.Client, client, StringComparison.OrdinalIgnoreCase)) mismatch |= 4;
            if (item.Payload == null || item.Payload.Schema < 1) mismatch |= 8;
            var marker = LinkedGame.Lines(Path.Combine(client, ".solostone-client"), 64);
            if (!Guid.TryParseExact(item.Id, "N", out _) || marker.Length == 0 || marker[0].Trim() != item.Id) mismatch |= 16;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.Record(BoardEvent.ClientReadFailed, error: error);
            mismatch |= 32;
        }
        log.Record(BoardEvent.CopyStructure, mismatch);
        if (mismatch != 0)
            throw new BootFailure(250, "本机副本与安装记录不一致。请保留原文件，不要改路径或创建目录链接。");
    }

    internal static bool IsUpdateAgent(string? path) =>
        !string.IsNullOrWhiteSpace(path) && path!.EndsWith(@"\Agent.exe", StringComparison.OrdinalIgnoreCase)
        && path.IndexOf(@"\Battle.net\Agent\", StringComparison.OrdinalIgnoreCase) >= 0;

    // A name count is only a conflict signal. No helper can be attached until the
    // installed copy, actual image, completed run, creation time and wrapper all match.
    internal static int RunningDecision(int games, int battle, int helpers, bool installed, bool verified,
        bool upgrade, bool fresh, bool monitor)
    {
        if (games != 1 || battle != 0 || !installed || !verified) return 203;
        if (upgrade) return 208;
        if (helpers != 0) return 204;
        return fresh && monitor ? 0 : 209;
    }

    internal BoardPrep(string data, BoardLog log)
    {
        if (string.IsNullOrWhiteSpace(data) || !Path.IsPathRooted(data))
            throw new InvalidOperationException("Windows 未提供本机用户目录。");
        this.data = data;
        this.log = log;
    }

    internal void Enter(BoardEvent stage)
    {
        Stage = stage;
        log.Record(stage);
    }

    internal void Space()
    {
        try
        {
            FreeGiB = (int)(new DriveInfo(Path.GetPathRoot(data)!).AvailableFreeSpace / 1073741824L);
            log.Record(BoardEvent.FreeGiB, FreeGiB);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        { log.Record(BoardEvent.StorageUnavailable, error: e); }
    }

    internal static string ResolveSource(string text)
    {
        var folder = text.Trim().Trim('"').Trim();
        if (folder.Length == 0 || !Path.IsPathRooted(folder) || folder.StartsWith(@"\\", StringComparison.Ordinal))
            throw new DirectoryNotFoundException();
        folder = Path.GetFullPath(folder);
        if ((string.Equals(Path.GetFileName(folder), "Hearthstone.exe", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetFileName(folder), "Hearthstone Beta Launcher.exe", StringComparison.OrdinalIgnoreCase)) &&
            File.Exists(folder)) folder = Path.GetDirectoryName(folder)!;
        if (string.Equals(Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar)), "Hearthstone_Data",
            StringComparison.OrdinalIgnoreCase)) folder = Directory.GetParent(folder.TrimEnd(Path.DirectorySeparatorChar))!.FullName;
        if (!File.Exists(Path.Combine(folder, "Hearthstone.exe")) &&
            File.Exists(Path.Combine(folder, "Hearthstone", "Hearthstone.exe")))
            folder = Path.Combine(folder, "Hearthstone");
        // GetAttributes preserves the distinction between missing and permission denied.
        if ((File.GetAttributes(Path.Combine(folder, "Hearthstone.exe")) & FileAttributes.Directory) != 0 ||
            (File.GetAttributes(Path.Combine(folder, "Hearthstone_Data")) & FileAttributes.Directory) == 0)
            throw new DirectoryNotFoundException();
        return folder;
    }

    internal string CheckSource(string input, CancellationToken token)
    {
        Enter(BoardEvent.DirectoryCheck);
        string folder = ResolveSource(input);
        log.Record(BoardEvent.SourceFound);
        log.Record(BoardEvent.GamePathAscii, BoardPaths.IsAscii(folder) ? 1 : 0);
        token.ThrowIfCancellationRequested();
        Enter(BoardEvent.SourceFingerprint);
        try
        {
            MatchedBuild = ClientArchive.MatchingBuild(folder, token);
            OtherBuild = MatchedBuild == null;
            log.Record(OtherBuild ? BoardEvent.ClientOtherBuild : BoardEvent.ClientReferenceMatch);
            if (int.TryParse(MatchedBuild, out int build)) log.Record(BoardEvent.InstalledBuild, build);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            log.Record(BoardEvent.ClientFilesMissing, error: ex);
            throw;
        }
        return folder;
    }

    // Only the pinned offline runtime provides the loader. Never take a file from another copy.
    internal static int LoaderStatus(string mods)
    {
        string core = Path.Combine(mods, "client", "BepInEx", "core");
        try
        {
            BundleInstall.RequireOrdinaryPath(core);
            var file = new FileInfo(Path.Combine(core, "MonoMod.Utils.dll"));
            if (!file.Exists) return 0;
            if (file.Length > 32 * 1024 * 1024 || (file.Attributes & FileAttributes.ReparsePoint) != 0) return -1;
            using var input = file.OpenRead();
            return WindowsLoader.State(BundleInstall.Hash(input));
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return -1; }
    }

    internal static bool VerifyLoader(string mods, BoardLog log, string? upgradingFrom = null)
    {
        int result = LoaderStatus(mods);
        log.Record(BoardEvent.LoaderStatus, result);
        if (result == 3 && upgradingFrom == WindowsLoader.Previous)
        {
            log.Record(BoardEvent.LoaderUpdateAvailable);
            return true;
        }
        if (result != 1) throw new BootFailure(251, "当前副本的 MonoMod.Utils.dll 缺失、不可读或与原包不符。不要手动替换 DLL，请先导出诊断。");
        log.Record(BoardEvent.MonoCompatVerified);
        return false;
    }

    private (string Root, string Alternate) Paths(bool sandbox)
    {
        Enter(sandbox ? BoardEvent.SandboxCache : BoardEvent.PlayerCache);
        var role = sandbox ? "Sandbox" : "Player";
        return (Path.Combine(data, "SoloStoneClients", role),
            Path.Combine(data, "SoloStoneBoard", "Packages", role));
    }

    private void RecordCache(BundleInstall.CacheEvent step, int number)
    {
        if (step == BundleInstall.CacheEvent.Alternate) AlternateUsed = true;
        if (step == BundleInstall.CacheEvent.LockReadOnly) ReadOnlyLock = true;
        if (Enum.TryParse<BoardEvent>(step.ToString(), out var safe))
            log.Record(safe, number == 0 ? (int?)null : number);
    }

    internal void CheckCache(bool sandbox, CancellationToken token)
    {
        var paths = Paths(sandbox);
        BundleInstall.CheckCache(paths.Root, paths.Alternate, token, RecordCache);
    }

    internal string Unpack(Stream content, bool sandbox, Action<int> progress, CancellationToken token)
    {
        var paths = Paths(sandbox);
        return BundleInstall.Install(content, paths.Root, sandbox, progress, token,
            alternateRoot: paths.Alternate, report: RecordCache);
    }

    internal static (int Code, string Hint) Describe(BoardEvent stage, Exception error)
    {
        if (error is BootFailure failure) return (failure.Code, failure.Message);
        int win = error is Win32Exception w ? w.NativeErrorCode : error.HResult & 0xffff;
        bool cache = stage is BoardEvent.SandboxCache or BoardEvent.PlayerCache;
        if (error is BundleInstall.CacheBusyException || error is IOException && win is 32 or 33)
            return (211, "文件正被占用。请等待当前操作完成再试，不要删锁。");
        if (error is BundleInstall.CacheConflictException)
            return (213, "备用锁路径与文件夹重名。保留原文件，复制诊断给发起人。");
        if (error is PathTooLongException || win == 206)
            return (216, "路径太长。请核对目录层级，使用较短的本机路径。");
        if (win is 39 or 112)
            return (215, "磁盘空间不足。请检查副本所在磁盘（默认系统盘）的剩余空间，或在准备窗口更改副本位置后重试。");
        if (error is UnauthorizedAccessException or System.Security.SecurityException || win == 5)
        {
            if (cache) return (210, "用户程序缓存访问被拒绝。请复制诊断，不需要删除锁或修改游戏文件。");
            if (stage is BoardEvent.DirectoryCheck or BoardEvent.SourceFingerprint)
                return (202, "无法读取所选游戏目录。请确认这是当前用户能访问的原版目录。");
            return (221, "副本或启动程序访问被拒绝。请保留现有数据并复制诊断。");
        }
        if (stage is BoardEvent.DirectoryCheck or BoardEvent.SourceFingerprint)
            return (201, "请选同时包含 Hearthstone.exe 和 Hearthstone_Data 的完整游戏目录。");
        if (stage == BoardEvent.CurrentCopyInvalid)
            return (222, "已有副本记录，但游戏文件不完整。请保留存档并复制诊断。");
        if (stage == BoardEvent.GameAlreadyRunning)
            return (203, "请先正常退出炉石和战网。正在进行的对局请先自行处理。");
        if (stage == BoardEvent.HelperAlreadyRunning)
            return (204, "已有联机助手。若上一局游戏已退出，请用 Alt+Tab 找到旧助手并正常关闭，再重试。");
        if (stage == BoardEvent.SetupBusy)
            return (205, "另一个联机窗口正在准备，请等它完成。");
        if (cache && error is InvalidDataException)
            return (212, "程序缓存或安装资源未通过安全校验。请保留文件并复制诊断。");
        if (cache) return (214, "缓存准备失败。请复制诊断并核对完整安装包。");
        if (stage is BoardEvent.StartingGame or BoardEvent.StartingPlayer)
            return (230, "启动程序失败。请复制诊断，记录游戏或登录窗口是否已出现。");
        return (220, "副本准备未完成。请检查副本所在磁盘空间、游戏版本和战网退出状态，再导出排障包。");
    }
}
#endif
