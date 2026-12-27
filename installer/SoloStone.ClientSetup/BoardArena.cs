#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private Process? arena, linkedPlayer;
    private LinkedGame? boundGame;
    private StreamWriter? uiChannel, playerChannel;
    private TaskCompletionSource<bool?>? consent;
    private sealed class DialogHost(IntPtr window) : IWin32Window { public IntPtr Handle => window; }
    private IWin32Window DialogOwner
    {
        get
        {
            if (arena == null || arena.HasExited) return this;
            arena.Refresh();
            var handle = arena.MainWindowHandle;
            return handle == IntPtr.Zero ? this : new DialogHost(handle);
        }
    }
    private bool uiReady, waitingLogin;
    private readonly GatewayLoginMemory gatewayMemory = new(ConnectionProfiles.Home);
    private string? guestInvite;
    // Guest direct mode: the invite this launcher already passed to a running helper is kept in
    // memory only (never written to disk, logs or the Arena channel). When the game/helper
    // crashes and the player relaunches from the same Arena profile, the restarted helper can
    // re-authenticate to the same host without asking the player to paste the 200-char invite
    // again; the MatchLab helper then resumes the saved seat. A rejected invite still opens the
    // normal Arena login/retry flow so a changed host invite can be entered.
    private string? guestJoinConnect, guestJoinAddress;
    private int PeerCount()
    {
        // The CLI shares this executable. Only a linked peer holds its dedicated lease.
        if (Mutex.TryOpenExisting(@"Local\FreeHearthstone.GamePeer.v1",out var lease))
        { lease.Dispose(); return 1; }
        return 0;
    }
    private readonly string[] playerCommands = { "mode", "deck", "invite", "answer", "favorite", "refresh", "stats", "retry", "queue", "again","rules","event","watch" };
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);

    private static string MaterializeUi(Stream payload)
    {
        BoardPaths.Check(true);
        string digest = BundleInstall.Hash(payload);
        string folder = Path.Combine(BoardPaths.Parent, "Arena", digest.Substring(0, 24));
        BundleInstall.RequireOrdinaryPath(folder);
        Directory.CreateDirectory(folder);
        BundleInstall.RequireOrdinaryPath(folder);
        string path = Path.Combine(folder, "FreeHearthstone-Arena.exe");
        if (!File.Exists(path))
        {
            string pending = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                payload.Position = 0;
                using (var f = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None)) payload.CopyTo(f);
                try { File.Move(pending, path); }
                catch (IOException) when (File.Exists(path)) { }
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
        using var check = File.OpenRead(path);
        if (check.Length != payload.Length || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 ||
            BundleInstall.Hash(check) != digest) throw new InvalidDataException("平台程序校验失败。");
        return path;
    }

    private static void Pipes(ProcessStartInfo start)
    {
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.StandardOutputEncoding = new UTF8Encoding(false, true);
        start.StandardErrorEncoding = Encoding.UTF8;
    }

    // Explicit UTF-8 in both directions, including on Windows installations using a legacy OEM code page.
    private static StreamWriter InputOf(Process p) =>
        new StreamWriter(p.StandardInput.BaseStream, new UTF8Encoding(false, true)) { AutoFlush = true, NewLine = "\n" };

    private void Dispatch(Action callback)
    {
        try { if (!IsDisposed && IsHandleCreated) BeginInvoke(callback); }
        catch (InvalidOperationException) { }
    }

    private static void WriteLine(StreamWriter? writer, string line)
    {
        try { writer?.WriteLine(line); }
        catch (Exception e) when (e is IOException || e is ObjectDisposedException) { }
    }

    private void ArenaSend(string topic, params string[] fields)
    {
        if (uiChannel == null) return;
        WriteLine(uiChannel, topic + "\t" + string.Join("\t",fields.Select(s =>
            (s ?? "").Replace('\r',' ').Replace('\n',' ').Replace('\t',' '))));
    }
    private void Configuration()
    {
        int free = -1;
        string root = "", custom = "0";
        try
        {
            root = BoardPaths.Root;
            custom = BoardPaths.Custom ? "1" : "0";
            free = (int)(new DriveInfo(Path.GetPathRoot(BoardPaths.Base)!).AvailableFreeSpace / 1073741824L);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        ArenaSend("config", ClientSetup.AlreadyPrepared ? "1" : "0", source.Text, free.ToString(), log.FileName,
            Running("Hearthstone").ToString(), Running("Battle.net").ToString(), root, custom);
    }

    private static string DisplayRoot()
    {
        try { return BoardPaths.Root; } catch (Exception e) when (e is not OutOfMemoryException) { return ""; }
    }

    private void LocationAction(string item, string action)
    {
        try
        {
            string path = BoardLocation.Resolve(item, source.Text, DisplayRoot());
            if (action == "copy")
            {
                Clipboard.SetText(path, TextDataFormat.UnicodeText);
                ArenaSend("info", item == "source" ? "已复制原版游戏目录。" : "已复制独立副本的完整路径。");
                return;
            }
            if (action != "open") return;
            string? folder = BoardLocation.Folder(item, path, item == "copy" ? BoardPaths.Base : "");
            if (folder == null)
            {
                ArenaSend("info", item switch
                {
                    "saves" => "还没有存档目录。首次进入游戏后再试。",
                    "backups" => "还没有副本备份。更新组件后再试。",
                    _ => "文件夹不存在或当前无法访问，请检查磁盘和路径。"
                });
                return;
            }
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
            if (folder != path) ArenaSend("info", "副本尚未创建，已打开所选的上级目录。");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            ArenaSend("info", action == "copy" ? "无法复制路径，请检查目录或剪贴板后重试。" : "无法打开目录，请检查所选位置。");
        }
    }

    // True when the resolved base is currently unusable (for example the chosen drive is not
    // connected). The fallback window explains how to recover instead of silently moving the copy.
    private static bool BaseUnavailable()
    {
        try { return BoardPaths.BaseProblem(BoardPaths.Base) != null; }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }

    // Choosing a location only changes where the first copy will be created. It is rejected while
    // a copy exists, the game is running or another setup/data operation is in progress.
    private bool LocationBlocked(out string reason)
    {
        reason = "";
        if (ClientSetup.AlreadyPrepared)
        {
            reason = "已有独立副本，副本位置已固定，不能更改。如需更换位置，请保留现有副本和存档。";
            return true;
        }
        if (operation != null || exporting || backupBusy)
        {
            reason = "正在准备或导出，请等待当前操作完成后再更改副本位置。";
            return true;
        }
        if (boundGame != null || linkedPlayer != null || waitingLogin)
        {
            reason = "游戏或联机助手正在运行，请先正常退出后再更改副本位置。";
            return true;
        }
        if (Running("Hearthstone") > 0 || Running("Battle.net") > 0)
        {
            reason = "请先正常退出炉石和战网，再更改副本位置。";
            return true;
        }
        try
        {
            if (Mutex.TryOpenExisting(@"Local\SoloStone.Board2.Prepare", out var other))
            {
                other.Dispose();
                reason = "另一个窗口正在准备副本，请等它完成后再更改位置。";
                return true;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        return false;
    }

    // Validate and persist a new base before the first copy. Existing copies are never moved and
    // nothing is copied here; the next start reads the same preference in the worker process.
    private bool ChangeCopyLocation()
    {
        if (LocationBlocked(out string blocked)) { SetFeedback(blocked); return false; }
        string current;
        try { current = BoardPaths.Base; }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Record(BoardEvent.RuntimeError, error: e);
            SetFeedback("无法读取当前副本位置，请导出排障包。");
            return false;
        }
        string initial = current;
        try
        {
            if (!Directory.Exists(initial))
            {
                string root = Path.GetPathRoot(initial) ?? "";
                initial = root.Length != 0 && Directory.Exists(root) ? root : BoardPaths.DefaultBase;
                if (!Directory.Exists(initial)) initial = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { initial = ""; }
        using var dialog = new FolderBrowserDialog
        {
            Description = "选择独立副本的存放位置（已存在的本机 NTFS 英文路径）",
            ShowNewFolderButton = true,
            SelectedPath = initial
        };
        if (dialog.ShowDialog(DialogOwner) != DialogResult.OK) return false;
        string chosen = dialog.SelectedPath;
        string? problem = BoardPaths.BaseProblem(chosen);
        if (problem == null)
        {
            // The worker refuses a copy inside the original game folder; tell the player now
            // instead of letting setup fail later with a generic copy error.
            try
            {
                string game = BoardPrep.ResolveSource(source.Text).TrimEnd('\\');
                string candidate = Path.GetFullPath(chosen).TrimEnd('\\');
                if (string.Equals(candidate, game, StringComparison.OrdinalIgnoreCase) ||
                    candidate.StartsWith(game + "\\", StringComparison.OrdinalIgnoreCase))
                    problem = "副本位置不能选在原版游戏目录内，请换一个独立的文件夹。";
            }
            catch (Exception e) when (e is not OutOfMemoryException) { }
        }
        if (problem == null)
        {
            try { chosen = BoardPaths.ChooseBase(BoardPaths.Home, chosen); }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                log.Record(BoardEvent.CopyLocationRejected, error: error);
                problem = error is InvalidDataException ? error.Message
                    : "无法更改副本位置，请换一个当前用户可写的本机 NTFS 英文文件夹。";
            }
        }
        if (problem != null)
        {
            log.Record(BoardEvent.CopyLocationRejected);
            SetFeedback(problem);
            return false;
        }
        bool prepared = ClientSetup.AlreadyPrepared;
        log.Record(BoardEvent.CopyLocationChanged, BoardPaths.Custom ? 1 : 0);
        ShowCopyLocation();
        Configuration();
        SetFeedback(prepared
            ? "已切换到该位置已有的独立副本：" + DisplayRoot() + "。"
            : "副本位置已设为 " + DisplayRoot() + "。点击开始准备后才会复制并校验，原版游戏不会被改动或备份。");
        return true;
    }

    private bool ResetCopyLocation()
    {
        if (LocationBlocked(out string blocked)) { SetFeedback(blocked); return false; }
        try { BoardPaths.ResetBase(BoardPaths.Home); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.Record(BoardEvent.CopyLocationRejected, error: error);
            SetFeedback("无法恢复默认副本位置，请检查本机用户目录是否可写。");
            return false;
        }
        log.Record(BoardEvent.CopyLocationReset, BoardPaths.Custom ? 1 : 0);
        ShowCopyLocation();
        Configuration();
        SetFeedback("已恢复默认副本位置：" + DisplayRoot() + "。点击开始准备后才会复制并校验，原版游戏不会被改动或备份。");
        return true;
    }
    internal bool StartArena()
    {
        using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("SoloStone.Arena.exe");
        if (resource == null) return false;
        using var instance = new Mutex(false, @"Local\FreeHearthstone.Arena.Desktop.v1");
        bool taken;
        try { taken = instance.WaitOne(0); }
        catch (AbandonedMutexException) { taken = true; }
        if (!taken)
        {
            using var current = Process.GetCurrentProcess();
            var running = Process.GetProcessesByName("FreeHearthstone-Arena");
            try
            {
                foreach (var existing in running)
                {
                    try
                    {
                        if (existing.SessionId != current.SessionId || existing.MainWindowHandle == IntPtr.Zero ||
                            existing.MainModule?.FileName?.StartsWith(Path.Combine(BoardPaths.Parent,"Arena") + "\\",
                                StringComparison.OrdinalIgnoreCase) != true) continue;
                        ActivateWindow(existing.MainWindowHandle);
                        break;
                    }
                    catch (Exception e) when (e is not OutOfMemoryException) { }
                }
            }
            finally { foreach (var p in running) p.Dispose(); }
            return true;
        }
        try { return RunArena(resource); }
        finally { instance.ReleaseMutex(); }
    }

    private bool RunArena(Stream resource)
    {
        try
        {
            var exe = MaterializeUi(resource);
            var start = new ProcessStartInfo(exe,"--board-ui") { WorkingDirectory = Path.GetDirectoryName(exe)! };
            Pipes(start);
            _ = Handle;
            arena = new Process { StartInfo = start, EnableRaisingEvents = true };
            arena.OutputDataReceived += (_, e) =>
            {
                if (e.Data is { } line && PersonalDecks.AcceptUiLine(line))
                    Dispatch(async () => await HandleArena(line.Substring(4)));
            };
            arena.ErrorDataReceived += (_, _) => { }; // Never log a GUI process's raw text or login form.
            arena.Exited += (_, _) => Dispatch(() =>
            {
                log.Record(BoardEvent.ArenaClosed);
                consent?.TrySetResult(null);
                if (!uiReady)
                {
                    arena?.Dispose();
                    arena = null;
                    uiChannel = null;
                    Opacity = 1;
                    ShowInTaskbar = true;
                    Show();
                    detail.Text = "桌面平台未能加载。可以使用本窗口进入游戏并导出排障包。";
                }
                else if (operation == null && !exporting) Close();
            });
            if (!arena.Start()) throw new IOException();
            uiChannel = InputOf(arena);
            arena.BeginOutputReadLine();
            arena.BeginErrorReadLine();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Record(BoardEvent.RuntimeError,error:e);
            arena?.Dispose();
            arena = null;
            uiChannel = null;
            detail.Text = BaseUnavailable()
                ? "当前副本位置不可用。请重新连接磁盘，或点「更改位置…」选择其他本机 NTFS 英文文件夹后重试。"
                : "未能打开桌面平台，可以在这里启动和排障。";
            return false;
        }
        Opacity = 0;
        ShowInTaskbar = false;
        Shown += (_, _) => { if (arena != null) Hide(); };
        FormClosed += (_, _) =>
        {
            gatewayMemory.Reset();
            ReleaseRoom(false);
            CloseWorkshop();
            automation?.Cancel();
            boundGame?.Dispose();
            uiChannel?.Dispose();
            playerChannel?.Dispose();
            linkedPlayer?.Dispose();
            arena?.Dispose();
        };
        log.Record(BoardEvent.ArenaOpened);
        Application.Run(this);
        return true;
    }

    private async Task<bool?> ConfirmUpdate(string prompt, bool canContinue)
    {
        if (arena == null)
        {
            var answer = MessageBox.Show(this, prompt + (canContinue ? " 选择“是”更新，“否”沿用旧版。" : " 是否备份并更新？"),
                Text, canContinue ? MessageBoxButtons.YesNoCancel : MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes || answer == DialogResult.OK ? true :
                canContinue && answer == DialogResult.No ? false : (bool?)null;
        }
        if (arena.HasExited) return null;
        consent = new TaskCompletionSource<bool?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ArenaSend("confirm", prompt, canContinue ? "1" : "0");
        try { return await consent.Task; }
        finally { consent = null; }
    }

    private void ConnectArena(ProcessStartInfo info, LinkedGame game)
    {
        Pipes(info);
        info.EnvironmentVariables["HOU_ARENA_SESSION"] = log.Session;
        var observer = LinkedGame.Open(ClientSetup.Mods, game.Run, 0, game.Birth) ??
            throw new BootFailure(244, "游戏已在登录前退出。");
        var helper = new Process { StartInfo = info, EnableRaisingEvents = true };
        var finished = observer.Ended;
        gatewayMemory.Reset();
        var site = profiles.Selected;
        bool invited = QuickPlay.PublicArena && site.Mode == "gateway";
        helper.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not { Length: > 7 and <= 1048576 } line || !line.StartsWith("@arena\t",StringComparison.Ordinal)) return;
            Dispatch(() =>
            {
                if (linkedPlayer != helper || finished.IsCancellationRequested) return;
                if(line.StartsWith("@arena\tplayer-view\t",StringComparison.Ordinal))
                {
                    var json=line.Substring("@arena\tplayer-view\t".Length);
                    playerView=profiles.Automation && json.Length<=48000 && json.StartsWith("{",StringComparison.Ordinal) &&
                        json.EndsWith("}",StringComparison.Ordinal) && !json.Any(char.IsControl)?json:null;
                    return;
                }
                if (invited && line == "@arena\tgateway-confirmed\t{}")
                {
                    string notice = gatewayMemory.Confirm(site);
                    if (notice.Length != 0) { PublishConnections(); ArenaSend("info", notice); }
                    return;
                }
                if (invited && line == "@arena\tproblem\t{\"denied\":true}" && playerChannel != null)
                {
                    string warning = gatewayMemory.Denied(site);
                    PublishConnections();
                    if (warning.Length != 0) ArenaSend("info", warning);
                    // The helper has one stdio reader. Reuse its retry command to open
                    // a fresh manual prompt. A rejected code is never retried automatically.
                    WriteLine(playerChannel, "retry");
                    return;
                }
                if (line.StartsWith("@arena\tlogin\t",StringComparison.Ordinal))
                {
                    bool rejected = line.IndexOf("\"rejected\":true", StringComparison.Ordinal) >= 0;
                    if (profiles.Selected.Mode == "host" && roomNickname != null && RoomAlive &&
                        roomAddress == profiles.Selected.Address && !rejected)
                    {
                        _ = ConnectHost(roomNickname,teamRoom);
                        return;
                    }
                    if (profiles.Selected.Mode == "join" && guestJoinConnect != null &&
                        guestJoinAddress == profiles.Selected.Address &&
                        !rejected && playerChannel != null)
                    {
                        // Same host endpoint and an already accepted invite: reconnect silently;
                        // the MatchLab helper's own persisted ticket resumes the previous match.
                        WriteLine(playerChannel, guestJoinConnect);
                        return;
                    }
                    if (invited && playerChannel != null)
                    {
                        var saved = gatewayMemory.Offer(site, rejected, out string warning);
                        if (warning.Length != 0) ArenaSend("info", warning);
                        if (saved != null)
                        {
                            waitingLogin = false;
                            WriteLine(playerChannel, saved);
                            return;
                        }
                    }
                    waitingLogin = true;
                    if (arena is { HasExited: false }) { arena.Refresh(); ActivateWindow(arena.MainWindowHandle); }
                }
                WriteLine(uiChannel, line.Substring(7));
            });
        };
        helper.ErrorDataReceived += (_, _) => { };
        helper.Exited += (_, _) => Dispatch(() =>
        {
            if (linkedPlayer != helper) return;
            gatewayMemory.Reset();
            playerView=null;
            guestInvite=null;
            ArenaSend("peer-ready","0");
            bool gameEnded = finished.IsCancellationRequested;
            waitingLogin = false;
            linkedPlayer = null;
            playerChannel?.Dispose();
            playerChannel = null;
            helper.Dispose();
            if (!gameEnded) ArenaSend("assistant-exit", "助手已退出。请重新连接当前游戏。");
        });
        try
        {
            if (!helper.Start()) throw new IOException();
            linkedPlayer = helper;
            playerChannel = InputOf(helper);
            linkedInfo = info;
            boundGame?.Dispose();
            boundGame = observer;
            finished.Register(() => Dispatch(() =>
            {
                if (boundGame != observer) return;
                gatewayMemory.Reset();
                log.Record(BoardEvent.GameWatchExited);
                boundGame = null;
                playerView=null;
                guestInvite=null;
                ArenaSend("peer-ready","0");
                linkedInfo = null;
                observer.Dispose();
                waitingLogin = false;
                ArenaSend("offline", RoomAlive ? "游戏已下线。如有未结束的主机对局，请在 4 分钟内重新进入游戏。" : "游戏已退出，联机会话已释放");
                Configuration();
                AnnounceOrCheck();
            }));
            helper.BeginOutputReadLine();
            helper.BeginErrorReadLine();
            log.Record(BoardEvent.GameWatchStarted);
            ArenaSend("game", "游戏已启动");
        }
        catch { observer.Dispose(); helper.Dispose(); throw; }
    }

    private ProcessStartInfo? linkedInfo;
    private static void ActivateWindow(IntPtr handle)
    {
        if (handle == IntPtr.Zero) return;
        if (IsIconic(handle)) ShowWindowAsync(handle, 9);
        SetForegroundWindow(handle);
    }

    private async Task HandleArena(string line)
    {
        try
        {
            var args = line.Split('\t');
            if (args.Length == 0 || args.Any(s => s.Any(char.IsControl))) return;
            if (applying && args[0] != "logs")
            { ArenaSend("info", "正在准备切换版本，请稍候。"); return; }
            if(args[0] is "puzzle" or "referee"){ await PuzzleCommand(args);return; }
            if(args[0]=="backup" || args[0].StartsWith("backup-", StringComparison.Ordinal))
            {
                await BackupCommand(args);
                return;
            }
            if (args[0]=="automation" || args[0]=="connection" || args[0]=="preset" || args[0]=="credential-forget" ||
                args[0].StartsWith("preset-", StringComparison.Ordinal) || args[0].StartsWith("release-", StringComparison.Ordinal))
            {
                await DistributionCommand(args);
                return;
            }
            if (args[0] == "book" || args[0].StartsWith("book-", StringComparison.Ordinal))
            {
                await LibraryCommand(args);
                return;
            }
            switch (args[0])
            {
                case "ready":
                    if(!uiReady)SetAutomation();
                    uiReady = true;
                    Configuration();
                    PublishConnections();
                    PublishRelease();
                    BeginUpdateChecks();
                    if (!updateStartup && profiles.AutomaticUpdates) { updateStartup=true; await CheckRelease(false); }
                    return;
                case "confirm":
                    consent?.TrySetResult(args.Length != 2 ? null : args[1] switch { "yes" => true, "no" => false, _ => (bool?)null });
                    return;
                case "connect":
                    if (!waitingLogin || playerChannel == null || linkedPlayer is not { HasExited: false } ||
                        boundGame == null || boundGame.Ended.IsCancellationRequested) return;
                    if (QuickPlay.PublicArena && profiles.Selected.Mode == "gateway")
                    {
                        string? submitted = gatewayMemory.Submit(profiles.Selected, args, out string warning);
                        if (warning.Length != 0) ArenaSend("info", warning);
                        if (submitted == null)
                        {
                            ArenaSend("login", "{\"invalid\":true}");
                            return;
                        }
                        waitingLogin = false;
                        WriteLine(playerChannel, submitted);
                        return;
                    }
                    if (args.Length != 3 || !GatewayLoginMemory.ValidName(args[1]))
                    {
                        ArenaSend("login", "{\"invalid\":true}");
                        return;
                    }
                    if (profiles.Selected.Mode == "host" && args[2] is "host" or "team-host")
                    {
                        await ConnectHost(args[1],args[2]=="team-host");
                        return;
                    }
                    if (profiles.Selected.Mode == "join" && IsCapability(args[2]))
                    {
                        guestJoinConnect = line;
                        guestJoinAddress = profiles.Selected.Address;
                    }
                    else if (QuickPlay.PublicArena || args[2].Length != 24)
                    {
                        ArenaSend("login", "{\"rejected\":true}");
                        return;
                    }
                    waitingLogin = false;
                    WriteLine(playerChannel, line);
                    return;
                case "peer-copy":
                    if (profiles.Selected.Mode=="host" && guestInvite!=null && boundGame is { } game &&
                        !game.Ended.IsCancellationRequested && linkedPlayer is { HasExited:false })
                    {
                        Clipboard.SetText(guestInvite);
                        ArenaSend("info",teamRoom?"比赛邀请已复制。最多五名访客，请仅私发给本次参赛与观赛人员。":"本次邀请已复制。请仅私发给对手，另告知可达 IP 和端口。");
                    }
                    return;
                case "game":
                    if (boundGame != null) ActivateWindow(boundGame.MainWindow);
                    return;
                case "relink":
                    if (linkedPlayer == null && boundGame != null && linkedInfo != null && !boundGame.Ended.IsCancellationRequested)
                        ConnectArena(linkedInfo,boundGame);
                    return;
                case "copy-location":
                    ChangeCopyLocation();
                    return;
                case "copy-location-reset":
                    ResetCopyLocation();
                    return;
                case "location" when args.Length == 3:
                    LocationAction(args[1], args[2]);
                    return;
                case "logs":
                    if (log.Location is string file)
                        Process.Start(new ProcessStartInfo(Path.GetDirectoryName(file)!) { UseShellExecute = true })?.Dispose();
                    return;
            }
            if (playerCommands.Contains(args[0]))
            {
                if (linkedPlayer != null && !waitingLogin) WriteLine(playerChannel,line);
                else if(args[0] is "event" or "watch") ArenaSend("event-error","请先接入支持赛事的服务器。");
                return;
            }
            if (operation != null || exporting) return;
            switch (args[0])
            {
                case "support":
                    await SaveSupport();
                    if (arena?.HasExited == true) Close();
                    break;
                case "diagnostic":
                    Clipboard.SetText(log.Summary() + log.Recent());
                    ArenaSend("info","已复制本次脱敏诊断。");
                    break;
                case "browse":
                    if (ClientSetup.AlreadyPrepared || boundGame != null) break;
                    using (var dialog = new OpenFileDialog { Title = "选择原版炉石游戏程序",
                        Filter = "炉石传说|Hearthstone.exe;Hearthstone Beta Launcher.exe", CheckFileExists = true })
                    {
                        if (dialog.ShowDialog(DialogOwner) == DialogResult.OK) source.Text = BoardPrep.ResolveSource(dialog.FileName);
                    }
                    Configuration();
                    break;
                case "folder":
                    if (ClientSetup.AlreadyPrepared || boundGame != null) break;
                    using (var dialog = new FolderBrowserDialog { Description = "选择包含 Hearthstone.exe 的目录", ShowNewFolderButton = false })
                        if (dialog.ShowDialog(DialogOwner) == DialogResult.OK) source.Text = BoardPrep.ResolveSource(dialog.SelectedPath);
                    Configuration();
                    break;
                case "check":
                case "start":
                    if (boundGame != null && args[0] == "start") { ActivateWindow(boundGame.MainWindow); return; }
                    Configuration();
                    await Run(args[0] == "check");
                    break;
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.Record(BoardEvent.RuntimeError,error:error);
            ArenaSend("info", "操作未能完成，请确认所选目录或导出排障包。");
        }
    }
}
#endif
