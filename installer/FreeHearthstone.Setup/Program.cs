using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.ClientSetup;

namespace FreeHearthstone.Setup;

internal sealed class SetupWindow : Form
{
    private static string VersionLabel => UpdateInstall.Display(ReleaseNotice.Current);
    private static string Extract(string directory, Action<int>? progress, CancellationToken token, string? installHome = null)
    {
        var assembly = Assembly.GetExecutingAssembly();
        string digest = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "PackageSha256").Value!.ToLowerInvariant();
        using var source = assembly.GetManifestResourceStream("FreeHearthstone.Package.zip")
            ?? throw new InvalidDataException("安装包不完整。");
        var release = UpdateInstall.ReadEmbeddedReceipt(assembly, digest, source.Length);
        if (installHome != null && release != null)
        {
            if (!UpdateInstall.SamePath(directory, UpdateInstall.VersionDirectory(UpdateInstall.Installed, installHome, VersionLabel)))
                throw new InvalidDataException("安装位置和版本不一致。");
            return UpdateInstall.InstallFirstRelease(installHome, release, UpdateInstall.Installed, source, progress, token);
        }
        return UpdateInstall.InstallEmbedded(source, digest, directory, progress, token);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test")
        {
            string root = Path.Combine(Path.GetTempPath(), "fh-setup-" + Guid.NewGuid().ToString("N"));
            try
            {
                var target = UpdateInstall.VersionDirectory(UpdateInstall.Installed, root, VersionLabel);
                var exe = Extract(target, null, default, root);
                var portable = Extract(Path.Combine(root, "extracted"), null, default);
                return File.Exists(exe) && File.Exists(portable) && File.Exists(Path.Combine(target, "fh.exe")) &&
                    File.Exists(Path.Combine(target, "FreeHearthstone.servers.json")) && VersionLabel.Length > 0 ? 0 : 1;
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return 2; }
            finally
            {
                if (Directory.Exists(root))
                {
                    BundleInstall.RequireOrdinaryPath(root);
                    Directory.Delete(root, true);
                }
            }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var window = new SetupWindow();
        if (args.Length == 2 && args[0] == "--preview" && Path.GetExtension(args[1]).Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            string png = args[1];
            window.ShowInTaskbar = false;
            window.Opacity = 0;
            window.StartPosition = FormStartPosition.Manual;
            window.Location = new Point(-32000, -32000);
            window.Show();
            Application.DoEvents();
            window.PerformLayout();
            using var bitmap = new Bitmap(window.ClientSize.Width, window.ClientSize.Height);
            window.content.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            using var output = new FileStream(png, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            bitmap.Save(output, System.Drawing.Imaging.ImageFormat.Png);
            window.Close();
            return 0;
        }
        if (args.Length != 0) return 64;
        Application.Run(window);
        return 0;
    }

    private static readonly Color Paper = Color.FromArgb(250, 246, 236);
    private static readonly Color Brown = Color.FromArgb(55, 36, 30);
    private static readonly Color Ink = Color.FromArgb(61, 43, 35);
    private static readonly Color Quiet = Color.FromArgb(112, 92, 73);
    private static readonly Color Gold = Color.FromArgb(246, 194, 92);
    private static readonly Color Copper = Color.FromArgb(139, 74, 29);
    private readonly Panel content = new() { Dock = DockStyle.Fill, BackColor = Paper };
    private readonly RadioButton installed = new(), portable = new();
    private readonly Button browse = new(), commit = new(), cancel = new();
    private readonly CheckBox launch = new();
    private readonly Label folder = new(), status = new();
    private readonly ProgressBar meter = new();
    private readonly CancellationTokenSource lifetime = new();
    private string parent = AppDomain.CurrentDomain.BaseDirectory;
    private bool busy;
    private string? prepared;

    private SetupWindow()
    {
        Text = "FreeHearthstone  ·  安装向导";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI", 10);
        ForeColor = Ink;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new Size(660, 487);
        Controls.Add(content);
        void Put(Control widget, int x, int y, int w, int h, string caption)
        {
            widget.SetBounds(x, y, w, h);
            widget.Text = caption;
            widget.AutoSize = false;
            content.Controls.Add(widget);
        }
        void Line(int x, int y, int w, int h, string text, float size, Color color, bool bold = false, Color? background = null)
        {
            var label = new Label { ForeColor = color, Font = new Font(Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleLeft, BackColor = background ?? Paper, UseMnemonic = false };
            Put(label, x, y, w, h, text);
        }
        void ButtonStyle(Button b, bool primary)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(194, 173, 143);
            b.BackColor = primary ? Copper : Paper;
            b.ForeColor = primary ? Color.White : Ink;
            b.Cursor = Cursors.Hand;
        }
        content.Paint += (_, e) =>
        {
            using var ink = new SolidBrush(Brown);
            using var brass = new SolidBrush(Gold);
            int height = 86 * content.Width / 660;
            e.Graphics.FillRectangle(ink, 0, 0, content.Width, height);
            e.Graphics.FillRectangle(brass, 0, height, content.Width, 2);
        };
        Line(30, 14, 428, 42, "FreeHearthstone", 21, Gold, true, Brown);
        Line(32, 53, 408, 24, "对战平台   /   Windows  x64", 9, Color.FromArgb(238,220,191), false, Brown);
        Line(442, 23, 204, 34, VersionLabel, 11, Paper, true, Brown);
        Line(30, 103, 580, 31, "选择使用方式", 14, Ink, true);
        Put(installed, 32, 145, 258, 27, "安装到这台电脑");
        Put(portable, 342, 145, 250, 27, "免安装版");
        foreach (var choice in new[] { installed, portable })
        {
            choice.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
            choice.CheckedChanged += (_, _) => RefreshChoice();
        }
        Line(52, 175, 277, 50, "为当前用户创建桌面和开始菜单快捷方式，无需管理员权限。", 9.5f, Quiet);
        Line(362, 175, 264, 50, "解压到所选文件夹，直接运行程序。不会创建快捷方式。", 9.5f, Quiet);
        Line(31, 236, 199, 23, "程序位置", 9.5f, Quiet, true);
        folder.UseMnemonic = false;
        folder.AutoEllipsis = true;
        folder.TextAlign = ContentAlignment.MiddleLeft;
        Put(folder, 31, 264, 487, 44, "");
        ButtonStyle(browse, false);
        Put(browse, 524, 269, 105, 34, "更改位置");
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = parent, ShowNewFolderButton = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) { parent = dialog.SelectedPath; RefreshChoice(); }
        };
        Line(31, 314, 603, 29, "两种方式均保留现有存档和套牌。更新沿用所选方式，游戏本体需自行准备。", 9.5f, Quiet);
        Put(meter, 32, 353, 596, 6, "");
        status.ForeColor = Copper;
        status.UseMnemonic = false;
        Put(status, 31, 371, 597, 41, "");
        Put(launch, 32, 428, 244, 29, "完成后打开对战平台");
        launch.Checked = true;
        ButtonStyle(cancel, false);
        ButtonStyle(commit, true);
        Put(cancel, 319, 420, 100, 42, "取消");
        Put(commit, 432, 420, 197, 42, "开始安装");
        AcceptButton = commit;
        CancelButton = cancel;
        cancel.Click += (_, _) => { if (busy) lifetime.Cancel(); else Close(); };
        commit.Click += async (_, _) => await Prepare();
        FormClosing += (_, e) => { if (busy) { e.Cancel = true; lifetime.Cancel(); } };
        FormClosed += (_, _) => lifetime.Dispose();
        installed.Checked = true;
        RefreshChoice();
    }

    private string Target => installed.Checked
        ? UpdateInstall.VersionDirectory(UpdateInstall.Installed, ConnectionProfiles.Home, VersionLabel)
        : Path.Combine(parent, "FreeHearthstone-" + VersionLabel);
    private void RefreshChoice()
    {
        browse.Enabled = !busy && portable.Checked && prepared == null;
        browse.Visible = portable.Checked;
        folder.Width = portable.Checked ? browse.Left - folder.Left - 8 : browse.Right - folder.Left;
        // Keep the version segment visible at standard DPI. WinForms ellipsizes a
        // continuous path instead of wrapping it at a directory separator.
        folder.Text = installed.Checked
            ? UpdateInstall.InstallRoot(UpdateInstall.Installed, @"%LOCALAPPDATA%\FreeHearthstone")
                + Path.DirectorySeparatorChar + Environment.NewLine + VersionLabel
            : Target;
        if (prepared == null) commit.Text = installed.Checked ? "开始安装" : "解压免安装版";
    }

    private async Task Prepare()
    {
        if (busy) return;
        if (prepared != null)
        {
            if (launch.Checked)
            {
                try
                {
                    using var process = Process.Start(new ProcessStartInfo(prepared)
                        { WorkingDirectory = Path.GetDirectoryName(prepared)!, UseShellExecute = false });
                    if (process == null) throw new IOException();
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                { status.Text = "未能自动启动。请从上面的程序位置打开 FreeHearthstone.exe。"; return; }
            }
            Close();
            return;
        }
        using var lease = new Mutex(false, @"Local\FreeHearthstone.Arena.Desktop.v1");
        bool owns;
        try { owns = lease.WaitOne(0); }
        catch (AbandonedMutexException) { owns = true; }
        if (!owns) { status.Text = "请先正常关闭对战平台，再继续安装。"; return; }
        busy = true;
        installed.Enabled = portable.Enabled = browse.Enabled = commit.Enabled = false;
        string target = Target;
        string mode = installed.Checked ? UpdateInstall.Installed : UpdateInstall.Portable;
        bool done = false;
        try
        {
            status.Text = "正在核对安装包并准备文件…";
            IProgress<int> progress = new Progress<int>(value => { if (busy) meter.Value = value; });
            prepared = await Task.Run(() => Extract(target, progress.Report, lifetime.Token,
                mode == UpdateInstall.Installed ? ConnectionProfiles.Home : null));
            var settings = ConnectionProfiles.Load(target, ConnectionProfiles.Home);
            if (settings.Notice.Length != 0) throw new InvalidDataException("保留了原有设置。请启动后检查安装方式。");
            settings.SetInstallMode(mode);
            if (mode == UpdateInstall.Installed)
                InstallerLinks.Create(prepared, "FreeHearthstone", "", UpdateInstall.InstallRoot(mode, ConnectionProfiles.Home));
            done = true;
        }
        catch (OperationCanceledException) { status.Text = "已取消，未替换任何已有版本。"; }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            status.Text = prepared != null ? "程序已就绪，设置或快捷方式未能全部保存。可直接从上方位置打开。"
                : Directory.Exists(target) ? "该版本文件夹已存在，已保留原文件。请打开已有程序，或更换免安装位置。"
                : "未能准备程序。请确认空间、写入权限和安装包完整性。";
        }
        finally
        {
            lease.ReleaseMutex();
            busy = false;
            if (lifetime.IsCancellationRequested) Close();
            else if (prepared == null) { installed.Enabled = portable.Enabled = commit.Enabled = true; RefreshChoice(); }
            else { meter.Value = 100; commit.Text = "完成"; commit.Enabled = true; cancel.Text = "关闭"; }
        }
        if (done && !IsDisposed) await Prepare();
    }
}
