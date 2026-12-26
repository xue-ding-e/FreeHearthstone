#if QUICK_PLAY
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

// The platform asks for an explicit selection; no export or import is triggered automatically.
// The archive path chosen in the system dialog stays in this process and is never accepted from
// the UI channel. No player code, invite, device key or diagnostic log belongs to these items.
internal sealed partial class BoardSetupForm
{
    private LocalBackup? backupStore;
    private string? backupRoot;
    private string? backupImportFile;
    private LocalBackup.ArchivePreview? backupPreview;
    private bool backupBusy;

    // The saves item follows the current resolved copy root. The root is fixed once a copy exists,
    // but an earlier scan must not keep reading the default path after a location was chosen.
    private LocalBackup BackupStore
    {
        get
        {
            string root = BoardPaths.Root;
            if (backupStore == null || !string.Equals(backupRoot, root, StringComparison.OrdinalIgnoreCase))
            {
                backupStore = new LocalBackup(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    root, ReleaseNotice.Current.Replace("platform-v", ""));
                backupRoot = root;
            }
            return backupStore;
        }
    }

    private string BackupBlockedReason()
    {
        if (Running("Hearthstone") > 0) return "请先正常退出游戏，再导出或导入本地数据。";
        if (operation != null || exporting) return "请等待当前操作完成后再试。";
        if (boundGame != null || linkedPlayer != null || waitingLogin) return "请先正常退出游戏，再导出或导入本地数据。";
        if (backupBusy) return "正在处理另一项本地数据操作，请稍候。";
        return "";
    }

    private static string[] BackupKeys(string raw) => raw
        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(value => value.Trim())
        .Where(value => value.Length != 0)
        .ToArray();

    private static string BackupSize(long bytes)
    {
        if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " B";
        if (bytes < 1024L * 1024) return (bytes / 1024d).ToString("0.0", CultureInfo.InvariantCulture) + " KiB";
        return (bytes / (1024d * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";
    }

    private async Task PublishBackupScan()
    {
        var scan = await Task.Run(() => BackupStore.Scan());
        foreach (var item in scan)
            ArenaSend("backup-item", item.Key, item.Files.ToString(CultureInfo.InvariantCulture),
                item.Bytes.ToString(CultureInfo.InvariantCulture));
        ArenaSend("backup-scan-done", scan.Sum(item => item.Files).ToString(CultureInfo.InvariantCulture));
    }

    private async Task BackupCommand(string[] args)
    {
        try
        {
            switch (args[0])
            {
                case "backup-scan":
                    backupImportFile = null;
                    backupPreview = null;
                    await PublishBackupScan();
                    return;
                case "backup-export":
                {
                    string blocked = BackupBlockedReason();
                    if (blocked.Length != 0) { ArenaSend("backup-result", "error", blocked); return; }
                    string[] keys = BackupKeys(args.Length >= 2 ? args[1] : "");
                    using var box = new SaveFileDialog
                    {
                        Title = "导出本地配置与数据备份",
                        Filter = "FreeHearthstone 本地备份 (*.fhb)|*.fhb",
                        FileName = "FreeHearthstone-Backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".fhb",
                        DefaultExt = "fhb", AddExtension = true, OverwritePrompt = true, CheckPathExists = true,
                    };
                    if (box.ShowDialog(DialogOwner) != DialogResult.OK) { ArenaSend("backup-idle"); return; }
                    backupBusy = true;
                    string saved = box.FileName;
                    var store = BackupStore;
                    string result = await Task.Run(() => store.Export(saved, keys));
                    var info = new FileInfo(result);
                    log.Record(BoardEvent.LocalDataExported);
                    ArenaSend("backup-result", "ok",
                        "已导出 " + keys.Length + " 项（" + BackupSize(info.Length) + "）：" + Path.GetFileName(result) +
                        "。请妥善保管该备份文件。");
                    return;
                }
                case "backup-import-open":
                {
                    string blocked = BackupBlockedReason();
                    if (blocked.Length != 0) { ArenaSend("backup-result", "error", blocked); return; }
                    backupImportFile = null;
                    backupPreview = null;
                    using var dialog = new OpenFileDialog
                    {
                        Title = "选择 FreeHearthstone 本地备份",
                        Filter = "FreeHearthstone 本地备份 (*.fhb)|*.fhb|所有文件|*.*",
                        CheckFileExists = true, Multiselect = false,
                    };
                    if (dialog.ShowDialog(DialogOwner) != DialogResult.OK) { ArenaSend("backup-idle"); return; }
                    backupBusy = true;
                    string chosen = dialog.FileName;
                    var store = BackupStore;
                    var preview = await Task.Run(() => store.Inspect(chosen));
                    backupImportFile = chosen;
                    backupPreview = preview;
                    ArenaSend("backup-preview-begin", preview.Name, preview.CreatedLocal,
                        preview.Items.Count.ToString(CultureInfo.InvariantCulture),
                        preview.Bytes.ToString(CultureInfo.InvariantCulture));
                    foreach (var item in preview.Items)
                        ArenaSend("backup-archive-item", item.Key, item.Files.ToString(CultureInfo.InvariantCulture),
                            item.Bytes.ToString(CultureInfo.InvariantCulture));
                    ArenaSend("backup-preview-done");
                    return;
                }
                case "backup-import-apply":
                {
                    string blocked = BackupBlockedReason();
                    if (blocked.Length != 0) { ArenaSend("backup-result", "error", blocked); return; }
                    if (backupImportFile == null || backupPreview == null)
                    { ArenaSend("backup-result", "error", "请先选择一份有效的本地备份。"); return; }
                    string[] keys = BackupKeys(args.Length >= 2 ? args[1] : "");
                    backupBusy = true;
                    string path = backupImportFile;
                    var store = BackupStore;
                    if (keys.Contains("saves")) BoardPaths.Check(true);
                    string expected = backupPreview.Digest;
                    var result = await Task.Run(() => store.Import(path, keys, expected));
                    backupImportFile = null;
                    backupPreview = null;
                    profiles = ConnectionProfiles.Load(AppDomain.CurrentDomain.BaseDirectory, ConnectionProfiles.Home);
                    SetAutomation();
                    PublishConnections();
                    PublishRelease();
                    await PublishBackupScan();
                    log.Record(BoardEvent.LocalDataImported);
                    string tip = result.BackupPath.Length == 0
                        ? "未发现需要备份的旧数据。"
                        : "导入前的数据已自动备份到 Backups 目录：" + Path.GetFileName(result.BackupPath) + "。";
                    ArenaSend("backup-result", "ok",
                        "已恢复 " + result.Items.Count + " 项，共 " + result.Files + " 个文件。" + tip);
                    return;
                }
                case "backup-close":
                    backupImportFile = null;
                    backupPreview = null;
                    return;
            }
        }
        catch (InvalidDataException error)
        {
            log.Record(BoardEvent.LocalDataRejected);
            ArenaSend("backup-result", "error", error.Message);
        }
        catch (IOException)
        {
            log.Record(BoardEvent.LocalDataRejected);
            ArenaSend("backup-result", "error",
                "本机文件被占用、不可读或磁盘空间不足。请退出游戏和占用文件的程序，确认保存位置可写后重试。");
        }
        catch (UnauthorizedAccessException)
        {
            log.Record(BoardEvent.LocalDataRejected);
            ArenaSend("backup-result", "error", "Windows 拒绝访问本机数据目录，请检查当前账户权限后重试。");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            log.Record(BoardEvent.LocalDataRejected, error: error);
            ArenaSend("backup-result", "error", "备份操作未完成，请检查备份文件和本机权限后重试。");
        }
        finally
        {
            backupBusy = false;
        }
    }
}
#endif
