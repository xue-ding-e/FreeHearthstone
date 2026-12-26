#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

// The invited board package has one setup screen. Keep the other editions and offline setup independent.
internal sealed partial class BoardSetupForm : Form
{
    private static readonly Color Ink = Color.FromArgb(25, 45, 63);
    private static readonly Color Teal = Color.FromArgb(0, 100, 94);
    private static readonly Color Muted = Color.FromArgb(67, 88, 103);
    private static readonly Color Warning = Color.FromArgb(149, 58, 21);
    private readonly TextBox source = new() { Width = 394, Anchor = AnchorStyles.Left };
    private readonly Button choose = Key("选择目录");
    private readonly Button browseExe = Key("选 EXE");
    private readonly TextBox copyLocation = new() { Width = 300, Anchor = AnchorStyles.Left, ReadOnly = true, BackColor = Color.White };
    private readonly Button changeLocation = Key("更改位置…");
    private readonly Button resetLocation = Key("恢复默认");
    private readonly Button start = Key("准备并进入游戏", true);
    private readonly Button check = Key("只检查环境");
    private readonly Button support = Key("导出排障包", true);
    private bool exporting;
    private readonly ProgressBar meter = new() { Width = 518, Height = 9 };
    private readonly Label phase = Caption("等待开始", true);
    private readonly Label detail = Caption("");
    private readonly Label feedback = Caption("");
    private readonly Label elapsed = Caption("");
    private readonly System.Windows.Forms.Timer pulse = new() { Interval = 1000 };
    private readonly Stopwatch watch = new();
    private readonly BoardLog log;
    private readonly string playerArgs;
    private CancellationTokenSource? operation;
    private bool preparing;
    private int nextHeartbeat;

    private static Label Caption(string text, bool strong = false) => new()
    {
        AutoSize = true, MaximumSize = new Size(518, 0), UseMnemonic = false, ForeColor = strong ? Ink : Muted,
        Text = text, Margin = new Padding(0, 0, 0, 8), Anchor = AnchorStyles.Left,
        Font = new Font("Microsoft YaHei UI", strong ? 11 : 10, strong ? FontStyle.Bold : FontStyle.Regular)
    };

    private static Button Key(string text, bool primary = false) => new()
    {
        Text = text, FlatStyle = FlatStyle.Flat, Padding = new Padding(10, 4, 10, 4), AutoSize = true,
        ForeColor = primary ? Color.White : Teal, BackColor = primary ? Teal : Color.White, Cursor = Cursors.Hand,
        Margin = new Padding(0, 0, 9, 0), FlatAppearance = { BorderColor = primary ? Teal : Color.FromArgb(192, 212, 211) }
    };

    private static FlowLayoutPanel Row(params Control[] children)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        row.Controls.AddRange(children);
        return row;
    }

    internal BoardSetupForm(string host, IPEndPoint endpoint, BoardLog log)
    {
        this.log = log;
        playerArgs = QuickProfile.TargetArguments("--linked", endpoint, host);
        Text = "FreeHearthstone · 启动与修复工具";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.White;
        ForeColor = Ink;
        MaximizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        AutoScroll = true;
        MaximumSize = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
        Padding = new Padding(24, 18, 24, 16);
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
        void Add(Control control, int gap = 10)
        {
            control.Margin = new Padding(0, 0, 0, gap);
            stack.Controls.Add(control);
        }
        var heading = Caption("游戏内好友约战", true);
        heading.Font = new Font(Font.FontFamily, 19, FontStyle.Bold);
        Add(heading, 3);
        var subtitle = Caption("FreeHearthstone    ·    " + (QuickPlay.PublicArena ? profiles.Selected.Label : host));
        subtitle.ForeColor = Teal;
        Add(subtitle, 17);
        // Never edit, repoint or reuse a legacy Mods tree when preparing the game-first edition.
        // A clean, ASCII-only location also keeps the runtime away from non-ASCII profile names.
        ClientSetup.UseBoardAscii = true;
        log.Record(BoardEvent.LocalPathNonAscii, BoardPaths.IsAscii(ClientSetup.AppData) ? 0 : 1);
        log.Record(BoardEvent.AsciiProfile, 1);
        bool existing = ClientSetup.AlreadyPrepared;
        log.Record(BoardEvent.ExistingCopy, existing ? 1 : 0);
        if (!existing)
        {
            Add(Caption("本机炉石游戏目录", true), 5);
            try { source.Text = FindGame(); }
            catch (Exception e) when (e is not OutOfMemoryException) { log.Record(BoardEvent.ClientCheckUnavailable, error: e); }
            source.Width = 300;
            Add(Row(source, choose, browseExe), 6);
            Add(Caption("选原版游戏文件夹，也可选择 Hearthstone Beta Launcher.exe。先退出炉石和战网。原版只读，不会被改动或备份；首次准备会把游戏复制到下方独立副本目录并逐文件校验，约需 13 GB（建议预留 15 GiB）。"), 12);
            Add(Caption("独立副本位置", true), 5);
            Add(Row(copyLocation, changeLocation, resetLocation), 6);
            Add(Caption("默认在系统数据目录。可点「更改位置…」换到其他已存在的本机 NTFS 英文（ASCII）文件夹；存档、报告和缓存也保存在所选位置的 SoloStoneBoard-<账户散列> 目录下，已有副本后位置固定。"), 14);
        }
        else
        {
            start.Text = "进入游戏";
            Add(Caption("发现独立副本。进入前会核对组件：本次启动器带有较新组件时会询问，可备份并更新，也可沿用副本现有组件启动，不会重新复制游戏。"), 10);
            Add(Caption("当前独立副本位置", true), 5);
            copyLocation.Width = 518;
            Add(copyLocation, 14);
        }
        ShowCopyLocation();
        Add(Row(start, check), 16);
        Add(phase, 6);
        Add(meter, 7);
        Add(elapsed, 3);
        Add(detail, 13);
        detail.Text = "在平台首页选择游玩方式（对战服联机、离线游玩或好友直连）；联机时回到游戏主页按 F6 选择模式、套牌和朋友。";
        Add(Caption("遇到问题", true), 5);
        var copy = Key("复制诊断");
        var save = Key("导出诊断");
        var open = Key("打开日志目录");
        Add(Row(support, copy, save, open), 7);
        Add(feedback, 0);
        SetFeedback();
        Controls.Add(stack);
        AcceptButton = start;
        start.Click += async (_, _) => await Run(false);
        check.Click += async (_, _) => await Run(true);
        choose.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog { Description = "请选择包含 Hearthstone.exe 的游戏目录", ShowNewFolderButton = false };
            if (picker.ShowDialog(this) == DialogResult.OK) source.Text = picker.SelectedPath;
        };
        changeLocation.Click += (_, _) => ChangeCopyLocation();
        resetLocation.Click += (_, _) => ResetCopyLocation();
        browseExe.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = "选择原版启动入口或实际游戏程序",
                Filter = "炉石传说|Hearthstone.exe;Hearthstone Beta Launcher.exe|程序文件|*.exe",
                CheckFileExists = true, Multiselect = false, DereferenceLinks = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { source.Text = BoardPrep.ResolveSource(dialog.FileName); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                detail.Text = "未找到完整游戏。请选择包含 Hearthstone.exe 和 Hearthstone_Data 的原版目录。";
                log.Record(BoardEvent.MissingClient, error: e);
            }
        };
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(log.Summary()); SetFeedback("已复制本次启动诊断。可以粘贴给发起人。"); }
            catch (Exception e) when (e is not OutOfMemoryException) { SetFeedback("剪贴板不可用，请点「导出诊断」。"); }
        };
        save.Click += (_, _) => Export();
        support.Click += async (_, _) => await SaveSupport();
        open.Click += (_, _) =>
        {
            try
            {
                if (log.Location is not string path) { SetFeedback("本机无法自动保存，请复制或导出诊断。"); return; }
                Process.Start(new ProcessStartInfo(Path.GetDirectoryName(path)!) { UseShellExecute = true });
            }
            catch (Exception e) when (e is not OutOfMemoryException) { SetFeedback("无法打开目录，请复制或导出诊断。"); }
        };
        pulse.Tick += (_, _) =>
        {
            elapsed.Text = "本次已用 " + watch.Elapsed.ToString(@"hh\:mm\:ss");
            if (preparing && watch.Elapsed.TotalSeconds >= nextHeartbeat)
            {
                int seconds = (int)watch.Elapsed.TotalSeconds;
                log.Record(BoardEvent.CopyWaiting, seconds);
                nextHeartbeat = seconds + 30;
            }
        };
        FormClosing += (_, e) =>
        {
            if (exporting) { e.Cancel = true; return; }
            if (operation == null) return;
            e.Cancel = true;
            if (preparing) detail.Text = "正在写入或验证副本。请等本阶段自动完成，无需关闭其他窗口。";
            else { operation.Cancel(); detail.Text = "正在取消准备…"; }
        };
        FormClosed += (_, _) => { windowLifetime.Cancel(); StopUpdateChecks(); pulse.Dispose(); };
    }

    private static string FindGame()
    {
        try
        {
            var prior = ClientSetup.SourceOf(ClientSetup.DefaultMods);
            if (prior != null && prior.Length > 3 && prior[1] == ':' && prior[2] == '\\' &&
                new DriveInfo(prior.Substring(0, 3)).DriveType == DriveType.Fixed &&
                File.Exists(Path.Combine(prior, "Hearthstone.exe")) &&
                !File.Exists(Path.Combine(prior, ".solostone-client"))) return prior;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { }
        string found = ClientSetup.DetectGame();
        if (found.Length != 0) return found;
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            foreach (string vendor in new[] { "baoxue", "暴雪", "Battle.net", "Blizzard", "Blizzard Games" })
            {
                var path = Path.Combine(drive.RootDirectory.FullName, vendor, "Hearthstone");
                if (File.Exists(Path.Combine(path, "Hearthstone.exe"))) return path;
            }
        return "";
    }

    private void ShowCopyLocation()
    {
        string root = DisplayRoot();
        copyLocation.Text = root.Length == 0 ? "（副本位置当前不可用，请导出排障包）" : root;
        try
        {
            bool locked = ClientSetup.AlreadyPrepared || operation != null || exporting || backupBusy;
            changeLocation.Enabled = !locked;
            resetLocation.Enabled = !locked && BoardPaths.Custom;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        { changeLocation.Enabled = resetLocation.Enabled = false; }
    }

    private void SetFeedback(string? message = null)
    {
        if (message != null) ArenaSend("info", message);
        feedback.Text = (message ?? (log.Location == null ? "自动日志不可写，请在关闭前复制或导出。" :
            "仅本机保存，不含测试码、昵称、牌表或个人路径。")) + Environment.NewLine +
            log.FileName + Environment.NewLine + log.LocationLabel;
    }

    private SupportPack Inspect(string original)
    {
        using var runtime = QuickPlay.Resource(QuickProfile.SandboxResource);
        using var reference = QuickPlay.Resource("tested-client.json");
        return new SupportPack(log, runtime, reference, original, ClientSetup.Mods, ClientSetup.DefaultMods);
    }

    private static string InspectionText(SupportPack pack)
    {
        if (pack.Problems == 0) return "已检查的文件没有发现差异。";
        return "当前副本异常或差异 " + pack.CurrentProblems + " 项，旧副本 " + pack.LegacyProblems +
            " 项。首项 " + pack.FirstProblem + "。请导出排障包，旧版异常不要求改动新版。";
    }

    private async Task SaveSupport()
    {
        if (exporting || operation != null) return;
        exporting = true;
        support.Enabled = false;
        bool idle = operation == null;
        if (idle) start.Enabled = check.Enabled = choose.Enabled = browseExe.Enabled = changeLocation.Enabled = resetLocation.Enabled = false;
        try
        {
            string original = source.Text;
            SetFeedback("检查原版、独立副本和组件，请稍候…");
            var pack = await Task.Run(() => Inspect(original));
            if (IsDisposed) return;
            var selected = new System.Collections.Generic.List<SupportPack.Sample>();
            if (pack.Samples.Count > 0)
            {
                using var options = new Form
                {
                    Font = Font, Text = "需要反馈的组件 · 默认只发报告", ClientSize = new Size(610, 335),
                    StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi,
                    FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                    BackColor = Color.White
                };
                var help = Caption("下面的组件与基准不同。需要静态分析时才勾选对应 DLL。默认不附带任何样本，文件仅保存在本机，程序不会自动发送。");
                help.Location = new Point(16, 13);
                var rows = new CheckedListBox { CheckOnClick = true, IntegralHeight = false, Bounds = new Rectangle(16, 93, 578, 145) };
                foreach (var sample in pack.Samples) rows.Items.Add(sample, false);
                var done = Key("继续导出", true);
                done.DialogResult = DialogResult.OK;
                var stop = Key("取消");
                stop.DialogResult = DialogResult.Cancel;
                var buttons = Row(done, stop);
                buttons.Location = new Point(16, 265);
                options.Controls.AddRange(new Control[] { help, rows, buttons });
                options.CancelButton = stop;
                if (options.ShowDialog(DialogOwner) != DialogResult.OK) { SetFeedback("已取消排障包导出。"); return; }
                selected.AddRange(rows.CheckedItems.Cast<SupportPack.Sample>());
            }
            using var destination = new SaveFileDialog
            {
                Title = "保存排障包 · 只需反馈这一份 ZIP",
                FileName = "FreeHearthstone-Support-" + log.Session + "-" + DateTime.Now.ToString("HHmmss") + ".zip",
                Filter = "排障压缩包 (*.zip)|*.zip", DefaultExt = "zip", AddExtension = true, OverwritePrompt = true
            };
            if (destination.ShowDialog(DialogOwner) != DialogResult.OK) { SetFeedback("已取消排障包导出。"); return; }
            var path = destination.FileName;
            await Task.Run(() => pack.Export(path, selected));
            SetFeedback("排障包已保存。可回传这一个 ZIP。附带样本 " + selected.Count + " 件。");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.Record(BoardEvent.ExportFailed, error: error);
            SetFeedback("未能保存。请选新的文件名，或取消附带样本后重试。仍失败可复制诊断。");
        }
        finally
        {
            exporting = false;
            if (!IsDisposed)
            {
                support.Enabled = true;
                if (operation == null)
                {
                    start.Enabled = check.Enabled = choose.Enabled = browseExe.Enabled = source.Enabled = true;
                    ShowCopyLocation();
                }
            }
        }
    }

    private void Export()
    {
        using var box = new SaveFileDialog { FileName = log.FileName, Title = "导出本次启动诊断",
            Filter = "脱敏诊断 (*.txt)|*.txt", AddExtension = true, DefaultExt = "txt", OverwritePrompt = true };
        if (box.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            using (var f = new FileStream(box.FileName, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var output = new StreamWriter(f, new UTF8Encoding(true))) output.Write(log.Summary());
            SetFeedback("诊断已导出，只需发送这一个 TXT 文件。");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        { SetFeedback("未覆盖已有文件。请选择新的文件名和可写目录，或复制诊断。"); }
    }

    private static int Running(string name)
    {
        try
        {
            using var current = Process.GetCurrentProcess();
            var processes = Process.GetProcessesByName(name);
            try { return processes.Count(p => p.SessionId == current.SessionId); }
            finally { foreach (var p in processes) p.Dispose(); }
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return -1; }
    }

    private static bool UpdateAgentRunning()
    {
        var processes = Process.GetProcessesByName("Agent");
        try
        {
            foreach (var process in processes)
            {
                try { if (BoardPrep.IsUpdateAgent(process.MainModule?.FileName)) return true; }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
            return false;
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    private static bool HasMonitor(string expected, long gameBirth)
    {
        using var ours = Process.GetCurrentProcess();
        var all = Process.GetProcessesByName("SoloStone");
        try
        {
            foreach (var p in all)
                try
                {
                    if (p.SessionId == ours.SessionId && !p.HasExited && p.StartTime.ToUniversalTime().Ticks <= gameBirth &&
                        string.Equals(p.MainModule?.FileName, expected, StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            return false;
        }
        finally { foreach (var p in all) p.Dispose(); }
    }

    private void Reattach(string reports, string launcher, string companion)
    {
        var run = LinkedGame.CurrentRun(reports);
        using var process = LinkedGame.Open(ClientSetup.Mods, run, 0);
        bool fresh = process != null && new[] { "linked-game.txt","plugin-loaded.txt","client-check.txt" }
            .All(name => File.GetLastWriteTimeUtc(Path.Combine(reports,name)).Ticks >= process.Birth);
        bool monitor = process != null && HasMonitor(launcher, process.Birth);
        bool upgrade = ClientSetup.NeedsRefresh(launcher);
        log.Record(BoardEvent.RunningOwnership, (process != null ? 1 : 0) | (fresh ? 2 : 0) |
            (monitor ? 4 : 0) | (upgrade ? 8 : 0));
        int code = BoardPrep.RunningDecision(Running("Hearthstone"), Running("Battle.net"), Running("SoloStone.MatchLab")+PeerCount(),
            ClientSetup.AlreadyPrepared, process != null, upgrade, fresh, monitor);
        if (code != 0 || process == null || arena == null)
            throw new BootFailure(code == 0 ? 209 : code, code switch
            {
                208 => "旧版独立游戏仍在运行。请先从游戏中退出，再确认备份更新。不会覆盖运行中的副本。",
                204 => "当前游戏已有联机助手。请切回原平台窗口，不要重复登录。",
                209 => "无法核实本次游戏对应的启动记录或监护程序。请正常退出该游戏后从平台重开。",
                _ => "已检测到其他游戏或战网进程。请先确认原版、旧版副本或后台游戏的状态，正常退出后重试。"
            });
        BoardPrep.CheckIdentity(ClientSetup.Mods, log);
        BoardPrep.VerifyLoader(ClientSetup.Mods, log);
        if (QuickPlay.PublicArena && profiles.Selected.Mode=="offline") { ObserveOffline(process); return; }
        var info = PlayerCommand(companion,process);
        ConnectArena(info,process);
        log.Record(BoardEvent.ReattachedGame);
        log.Record(BoardEvent.PlayerProcessStarted);
    }

    private ProcessStartInfo PlayerCommand(string companion, LinkedGame owner)
    {
        var target=profiles.Selected;
        string arguments=!QuickPlay.PublicArena ? playerArgs : target.Validate().Mode switch
        {
            "gateway"=>"--linked --secure-site "+target.Address,
            "host" or "join"=>"--peer "+target.Mode+" "+target.Address,
            _=>throw new InvalidOperationException()
        };
        var info = new ProcessStartInfo(companion, arguments)
            { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(companion)! };
        info.EnvironmentVariables.Remove("FH_BOARD_PUBLIC");
        info.EnvironmentVariables.Remove("FH_BOARD_SITE");
        if (QuickPlay.PublicArena && target.Mode=="gateway")
        {
            info.EnvironmentVariables["FH_BOARD_SITE"]=target.Address;
            info.EnvironmentVariables["FH_BOARD_PUBLIC"]=target.Pin;
        }
        info.EnvironmentVariables[BoardLog.SessionVariable] = log.Session;
        info.EnvironmentVariables[BoardPaths.LocationVariable] = "1";
        info.EnvironmentVariables.Remove("HOU_PRIVATE_COPY");
        owner.Bind(info);
        return info;
    }

    private async Task WaitForUpdateAgent(CancellationToken token)
    {
        if (!UpdateAgentRunning()) return;
        log.Record(BoardEvent.AgentClosing);
        var wait = Stopwatch.StartNew();
        do
        {
            Status(8, "1 / 4    正在等待战网更新代理退出", "请从系统托盘退出战网。程序会自动重试，无需强制结束进程。");
            await Task.Delay(2000, token);
            if (wait.Elapsed.TotalSeconds > 120 && UpdateAgentRunning())
            {
                log.Record(BoardEvent.AgentStillRunning);
                throw new BootFailure(206, "战网更新代理仍在运行。请等更新完成并正常退出战网，稍后重试。");
            }
        } while (UpdateAgentRunning());
        log.Record(BoardEvent.AgentStopped);
    }

    private void Status(int percent, string title, string text)
    {
        ArenaSend("progress", percent.ToString(), title, text);
        meter.Value = percent;
        phase.Text = title;
        detail.ForeColor = Muted;
        detail.Text = text;
    }

    private async Task Run(bool checkOnly)
    {
        if (operation != null || exporting) return;
        using var owner = new CancellationTokenSource();
        operation = owner;
        var token = owner.Token;
        bool finish = false, owns = false;
        Mutex? gate = null;
        BoardPrep? prep = null;
        support.Enabled = start.Enabled = check.Enabled = choose.Enabled = browseExe.Enabled = source.Enabled =
            changeLocation.Enabled = resetLocation.Enabled = false;
        watch.Restart();
        elapsed.Text = "本次已用 00:00:00";
        pulse.Start();
        log.Record(checkOnly ? BoardEvent.CheckStarted : BoardEvent.StartRequested);
        try
        {
            log.Record(BoardEvent.RootPermissionCheck);
            try { BoardPaths.Check(true); }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                log.Record(BoardEvent.AsciiLocationError, error: error);
                throw new BootFailure(252, "无法准备副本目录。请在准备窗口或工具页点「更改位置…」，选择其他已存在的本机 NTFS 英文（ASCII）文件夹，并确认当前用户可写；不要更改系统目录权限。仍失败请导出排障包。");
            }
            prep = new BoardPrep(BoardPaths.Parent, log);
            gate = new Mutex(false, @"Local\SoloStone.Board2.Prepare");
            try { owns = gate.WaitOne(0); } catch (AbandonedMutexException) { owns = true; }
            if (!owns) { prep.Enter(BoardEvent.SetupBusy); throw new InvalidOperationException(); }
            bool existing = ClientSetup.AlreadyPrepared;
            Status(3, "1 / 4    检查游戏和本机权限", existing ? "正在核对程序缓存、剩余空间和现有独立副本。" :
                "正在核对程序缓存、剩余空间和游戏目录。原版只读，不会被改动或备份。");
            var folder = source.Text;
            bool migrateLoader = false;
            string reports = Path.Combine(ClientSetup.Mods, "reports");
            string prior = "";
            string version = "";
            int game = Running("Hearthstone"), battle = Running("Battle.net"), player = Running("SoloStone.MatchLab")+PeerCount();
            log.Record(BoardEvent.GameProcesses, game);
            log.Record(BoardEvent.LauncherProcesses, battle);
            log.Record(BoardEvent.HelperProcesses, player);
            await Task.Run(() =>
            {
                prep.Space();
                prep.CheckCache(true, token);
                prep.CheckCache(false, token);
                if (File.Exists(Path.Combine(ClientSetup.DefaultMods, "install.json")))
                {
                    log.Record(BoardEvent.OldCopyExists);
                    int legacy = BoardPrep.LoaderStatus(ClientSetup.DefaultMods);
                    log.Record(BoardEvent.LegacyLoaderStatus, legacy);
                    if (legacy == 4) log.Record(BoardEvent.PreviousLocalFix);
                    if (!existing)
                        prior = "旧副本仅作诊断。" + StartupEvidence.DescribePrevious(
                            Path.Combine(ClientSetup.DefaultMods, "reports"), log);
                }
                if (existing)
                {
                    prior = StartupEvidence.DescribePrevious(reports, log);
                    BoardPrep.CheckIdentity(ClientSetup.Mods, log);
                    migrateLoader = BoardPrep.VerifyLoader(ClientSetup.Mods, log, ClientSetup.InstalledProgramVersion());
                    if (!File.Exists(Path.Combine(ClientSetup.Mods, "client", "Hearthstone.exe")))
                    { prep.Enter(BoardEvent.CurrentCopyInvalid); throw new InvalidDataException(); }
                    if (Version.TryParse(ClientSetup.InstalledGameVersion(), out var found))
                    {
                        version = "副本版本 " + found + "。";
                        log.Record(BoardEvent.VersionMajor, found.Major);
                        log.Record(BoardEvent.VersionMinor, found.Minor);
                        log.Record(BoardEvent.VersionPatch, found.Build);
                    }
                    prep.CheckSource(Path.Combine(ClientSetup.Mods, "client"), token);
                }
                else
                {
                    folder = prep.CheckSource(folder, token);
                    log.Record(BoardEvent.OriginalGameFound, 1);
                    log.Record(BoardEvent.OriginalLauncherFound,
                        File.Exists(Path.Combine(folder, "Hearthstone Beta Launcher.exe")) ? 1 : 0);
                    if (File.Exists(Path.Combine(folder, ".solostone-client")) ||
                        Directory.Exists(Path.Combine(folder, "BepInEx")))
                        throw new BootFailure(207, "当前目录已包含增强组件。请选原版炉石的干净游戏目录。");
                }
            }, token);
            if (!existing) source.Text = folder;
            string cache = prep.AlternateUsed ? "原缓存不可写或有同名目录，已选用独立备用缓存。" :
                prep.ReadOnlyLock ? "已有锁只读，已采用只读方式安全取得锁。" : "缓存检查正常。";
            string space = prep.FreeGiB < 0 ? "" : "副本所在盘可用 " + prep.FreeGiB + " GiB。";
            string tip = version + (prep.OtherBuild ? "核心文件与参考版本有差异，实际兼容性由副本判断。" :
                "匹配参考构建 " + prep.MatchedBuild + "。");
            if (checkOnly)
            {
                var scan = await Task.Run(() => Inspect(folder), token);
                log.Record(BoardEvent.CurrentDifferences, scan.CurrentProblems);
                log.Record(BoardEvent.LegacyDifferences, scan.LegacyProblems);
                log.Record(BoardEvent.CheckComplete);
                Status(100, migrateLoader ? "检查完成 · 可升级中文路径兼容组件" : "本机检查完成 · 本次未启动游戏", cache + space + tip + prior +
                    (migrateLoader ? "请点「进入游戏」确认备份并更新。" : "") +
                    (player > 0 && game == 0 ? "游戏已退出，仍有旧助手，请正常关闭它。" :
                        game > 0 || battle > 0 ? "游戏或战网仍在运行。" : "") +
                    " " + InspectionText(scan));
                return;
            }
            bool reuse = game == 1 && existing && battle == 0 && arena != null;
            if (!reuse && (game != 0 || battle != 0)) { prep.Enter(BoardEvent.GameAlreadyRunning); throw new InvalidOperationException(); }
            if (player > 0) { prep.Enter(BoardEvent.HelperAlreadyRunning); throw new InvalidOperationException(); }
            await WaitForUpdateAgent(token);
            token.ThrowIfCancellationRequested();
            Status(12, "2 / 4    准备游戏组件和联机助手", cache + space + tip);
            IProgress<int> progress = new Progress<int>(value =>
            {
                if (ReferenceEquals(owner, operation) && value > meter.Value)
                {
                    meter.Value = value;
                    ArenaSend("progress", value.ToString(), phase.Text, detail.Text);
                }
            });
            string Program(bool sandbox)
            {
                using var data = QuickPlay.Resource(sandbox ? QuickProfile.SandboxResource : QuickProfile.PlayerResource);
                int last = -1;
                return prep.Unpack(data, sandbox, p =>
                {
                    int v = (sandbox ? 12 : 34) + p * 22 / 100;
                    if (v > last) { last = v; progress.Report(v); }
                }, token);
            }
            // Verify both packages before launching anything, so a failed player cache never leaves
            // the game running by itself. Use the exact verified executable in the selected root.
            string sandboxExe = await Task.Run(() => Program(true), token);
            string companion = await Task.Run(() => QuickPlay.PublicArena && profiles.Selected.Mode is "host" or "join" ?
                QuickPlay.PlatformTools(n=>progress.Report(34+n*22/100),token) : Program(false), token);
            token.ThrowIfCancellationRequested();
            prep.Enter(BoardEvent.CopyCheck);
            if (reuse)
            {
                Reattach(reports, sandboxExe, companion);
                return;
            }
            string? retainedVersion = null;
            bool update = ClientSetup.NeedsRefresh(sandboxExe);
            if (update)
            {
                var installed = InstalledCopyInfo.Read(ClientSetup.Mods);
                string installedVersion = installed?.Release ?? ClientSetup.InstalledProgramVersion();
                string bundledVersion = ClientSetup.BundledProgramVersion(sandboxExe);
                string? changes = installed?.Changes(InstalledCopyInfo.Bundled(sandboxExe), migrateLoader);
                bool canContinue = QuickPlay.PublicArena && profiles.Selected.Mode == "offline" && !migrateLoader && !startingPuzzle &&
                    installed != null && await Task.Run(() => installed.Intact(ClientSetup.Mods), token);
                var answer = await ConfirmUpdate(ComponentUpdate.Prompt(installedVersion, bundledVersion, migrateLoader,
                    canContinue, changes, profiles.Selected.Mode != "offline", startingPuzzle), canContinue);
                if (!answer.HasValue || (!answer.Value && !canContinue))
                {
                    log.Record(BoardEvent.StartCancelled);
                    Status(56, "已取消启动", "已保留原副本和存档，没有替换组件。");
                    return;
                }
                if (!answer.Value)
                {
                    retainedVersion = installedVersion;
                    update = false;
                }
            }
            bool keptOld = retainedVersion != null;
            string copyRoot = BoardPaths.Root;
            string copyNote = "原版只读，不会被改动或备份；" + (update ? "正在更新独立副本并逐文件校验，位置 " :
                "正在创建独立的增强副本并逐文件校验，位置 ") + copyRoot + "。";
            if (keptOld)
                Status(60, "3 / 4    沿用副本中的旧版组件",
                    "正在校验并启动旧版组件，本次不更新独立副本。" + tip);
            else
                Status(60, "3 / 4    " + (update ? "更新独立副本组件" : "复制到独立副本并校验"),
                    copyNote + "完成后自动继续，无需点击 Close。" + tip);
            if (!keptOld && (!existing || update))
            {
                prep.Enter(update ? BoardEvent.RefreshingCopy : BoardEvent.PreparingCopy);
                nextHeartbeat = (int)watch.Elapsed.TotalSeconds + 30;
                preparing = true;
                int lastStage = -1, lastReported = -10;
                IProgress<(int Step, int Percentage)> copyUpdates = new Progress<(int Step, int Percentage)>(state =>
                {
                    if (IsDisposed || !preparing || !ReferenceEquals(operation, owner)) return;
                    int step = state.Step, pct = state.Percentage;
                    if (lastStage != step) { log.Record(BoardEvent.CopyWorkerStage, step); lastStage = step; }
                    if (step == 2 && (pct >= lastReported + 10 || pct == 100)) { log.Record(BoardEvent.CopyPercent, pct); lastReported = pct; }
                    string title = step switch
                    {
                        0 => "检查原版文件", 1 => "检查安装位置", 2 => "复制到独立副本并校验 " + pct + "%",
                        3 => "核对副本", 4 => "安装已验证的组件", _ => "完成安装检查"
                    };
                    int bar = step switch { 0 => 60, 1 => 61, 2 => 62 + pct * 25 / 100, 3 => 88, 4 => 90, _ => 92 };
                    Status(bar, "3 / 4    " + title, copyNote + "完成后自动进入第 4 步，请保持游戏和战网关闭。");
                });
                try
                {
                    await Task.Run(() => ClientSetup.PrepareOffline(sandboxExe, folder,
                        result => log.Record(BoardEvent.CopyProcessExit, result),
                        (step, percentage) => copyUpdates.Report((step, percentage))));
                }
                finally { preparing = false; }
            }
            token.ThrowIfCancellationRequested();
            BoardPrep.CheckIdentity(ClientSetup.Mods, log);
            BoardPrep.VerifyLoader(ClientSetup.Mods, log);
            if (migrateLoader && !keptOld) log.Record(BoardEvent.LoaderUpdated);
            prep.Enter(BoardEvent.CopyReady);
            Status(93, "4 / 4    等待本次游戏启动", "正在确认游戏状态和所选连接方式。");
            prep.Enter(BoardEvent.StartingGame);
            Guid previous = LinkedGame.CurrentRun(reports);
            long notBefore = DateTime.UtcNow.Ticks;
            using var wrapper = ClientSetup.StartTracked(sandboxExe, true, retainedVersion,
                profiles.Automation && profiles.Selected.Mode == "offline");
            log.Record(BoardEvent.WrapperStarted);
            using var gameOwner = await StartupEvidence.Wait(ClientSetup.Mods, previous, notBefore, wrapper, log,
                title => Status(96, "4 / 4    " + title, "正在核对本次游戏进程。"), token);
            token.ThrowIfCancellationRequested();
            if (gameOwner.Ended.IsCancellationRequested)
                throw new BootFailure(244, "游戏在登录之前已退出，未启动助手。");
            if (QuickPlay.PublicArena && profiles.Selected.Mode=="offline")
            {
                Status(100,"游戏已启动","离线模式不会登录对战平台。");
                if (arena!=null) ObserveOffline(gameOwner);
                else finish=true;
                return;
            }
            Status(100, "4 / 4    游戏已通过启动检查", "请在登录框填写昵称和测试码。");
            prep.Enter(BoardEvent.StartingPlayer);
            var info = PlayerCommand(companion,gameOwner);
            if (arena != null)
            {
                ConnectArena(info, gameOwner);
                log.Record(BoardEvent.PlayerProcessStarted);
                return;
            }
            using var assistant = Process.Start(info) ?? throw new InvalidOperationException();
            log.Record(BoardEvent.PlayerProcessStarted);
            finish = true;
        }
        catch (OperationCanceledException) { log.Record(BoardEvent.SetupCancelled); finish = true; }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            var error = BoardPrep.Describe(prep?.Stage ?? BoardEvent.StorageUnavailable, e);
            log.Record(BoardEvent.SetupError, error.Code, e);
            phase.Text = (checkOnly ? "检查未通过" : "未能启动") + "  ·  B" + error.Code;
            detail.ForeColor = Warning;
            detail.Text = error.Hint + " 请点「导出排障包」回传 ZIP，无需截取个人路径。";
            ArenaSend("failure", "B" + error.Code, error.Hint);
            start.Text = "重试并进入游戏";
        }
        finally
        {
            if (owns) gate!.ReleaseMutex();
            gate?.Dispose();
            pulse.Stop();
            watch.Stop();
            operation = null;
            support.Enabled = start.Enabled = check.Enabled = choose.Enabled = browseExe.Enabled = source.Enabled = true;
            ShowCopyLocation();
            SetFeedback();
            if (arena != null)
            {
                ArenaSend("idle", ClientSetup.AlreadyPrepared ? "1" : "0");
                if (arena.HasExited) Close();
                else AnnounceOrCheck();
            }
            else if (finish) Close();
        }
    }
}
#endif
