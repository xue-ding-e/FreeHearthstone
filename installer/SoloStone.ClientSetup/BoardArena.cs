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
    private TaskCompletionSource<bool>? consent;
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
    private string? guestInvite;
    private int PeerCount()
    {
        // The CLI shares this executable. Only a linked peer holds its dedicated lease.
        if (Mutex.TryOpenExisting(@"Local\FreeHearthstone.GamePeer.v1",out var lease))
        { lease.Dispose(); return 1; }
        return 0;
    }
    private readonly string[] playerCommands = { "mode", "deck", "invite", "answer", "favorite", "refresh", "stats", "retry", "queue", "again","rules" };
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
        try { free = (int)(new DriveInfo(Path.GetPathRoot(BoardPaths.Parent)!).AvailableFreeSpace / 1073741824L); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        ArenaSend("config", ClientSetup.AlreadyPrepared ? "1" : "0", source.Text, free.ToString(), log.FileName,
            Running("Hearthstone").ToString(), Running("Battle.net").ToString());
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
                if (e.Data is { Length: > 0 and <= 768 } line && line.StartsWith("@ui\t",StringComparison.Ordinal))
                    Dispatch(async () => await HandleArena(line.Substring(4)));
            };
            arena.ErrorDataReceived += (_, _) => { }; // Never log a GUI process's raw text or login form.
            arena.Exited += (_, _) => Dispatch(() =>
            {
                log.Record(BoardEvent.ArenaClosed);
                consent?.TrySetResult(false);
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
            detail.Text = "未能打开桌面平台，可以在这里启动和排障。";
            return false;
        }
        Opacity = 0;
        ShowInTaskbar = false;
        Shown += (_, _) => { if (arena != null) Hide(); };
        FormClosed += (_, _) =>
        {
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

    private async Task<bool> ConfirmUpdate(bool loader)
    {
        string prompt = loader ? "将备份并更新中文路径兼容组件及游戏插件，保留游戏文件和存档。" :
            "将备份并更新游戏插件，保留原版游戏和存档，无需重新复制整份游戏。";
        if (arena == null) return MessageBox.Show(this, prompt + " 继续更新？", Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        if (arena.HasExited) return false;
        consent = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ArenaSend("confirm", prompt);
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
                if (line.StartsWith("@arena\tpeer-invite\tFH1.",StringComparison.Ordinal))
                {
                    string value=line.Substring("@arena\tpeer-invite\t".Length);
                    if (profiles.Selected.Mode=="host" && value.Length==200 && !value.Any(char.IsControl))
                    {
                        guestInvite=value;
                        ArenaSend("peer-ready","1");
                    }
                    return;
                }
                if (line.StartsWith("@arena\tlogin\t",StringComparison.Ordinal))
                {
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
                log.Record(BoardEvent.GameWatchExited);
                boundGame = null;
                playerView=null;
                guestInvite=null;
                ArenaSend("peer-ready","0");
                linkedInfo = null;
                observer.Dispose();
                waitingLogin = false;
                ArenaSend("offline", "游戏已退出，联机会话已释放");
                Configuration();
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
            if(args[0]=="puzzle"){ await PuzzleCommand(args);return; }
            if(args[0]=="backup" || args[0].StartsWith("backup-", StringComparison.Ordinal))
            {
                await BackupCommand(args);
                return;
            }
            if (args[0]=="automation" || args[0]=="connection" || args[0].StartsWith("release-", StringComparison.Ordinal))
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
                    if (!updateStartup && profiles.AutomaticUpdates) { updateStartup=true; await CheckRelease(false); }
                    return;
                case "confirm":
                    consent?.TrySetResult(args.Length == 2 && args[1] == "yes");
                    return;
                case "connect":
                    if (waitingLogin && args.Length == 3 && args[1].Length is > 0 and <= 24 &&
                        (profiles.Selected.Mode switch { "host" => args[2]=="host", "join" => args[2].Length==200, _=>args[2].Length==24 }))
                    {
                        waitingLogin = false;
                        WriteLine(playerChannel,line);
                    }
                    return;
                case "peer-copy":
                    if (profiles.Selected.Mode=="host" && guestInvite!=null && boundGame is { } game &&
                        !game.Ended.IsCancellationRequested && linkedPlayer is { HasExited:false })
                    {
                        Clipboard.SetText(guestInvite);
                        ArenaSend("info","本次邀请已复制。请仅私发给对手，另告知可达 IP 和端口。");
                    }
                    return;
                case "game":
                    if (boundGame != null) ActivateWindow(boundGame.MainWindow);
                    return;
                case "relink":
                    if (linkedPlayer == null && boundGame != null && linkedInfo != null && !boundGame.Ended.IsCancellationRequested)
                        ConnectArena(linkedInfo,boundGame);
                    return;
                case "logs":
                    if (log.Location is string file)
                        Process.Start(new ProcessStartInfo(Path.GetDirectoryName(file)!) { UseShellExecute = true })?.Dispose();
                    return;
            }
            if (playerCommands.Contains(args[0]))
            {
                if (linkedPlayer != null && !waitingLogin) WriteLine(playerChannel,line);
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
