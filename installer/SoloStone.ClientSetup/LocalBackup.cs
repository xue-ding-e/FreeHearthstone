#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace SoloStone.ClientSetup;

// Selectable local data backup. It never receives credentials, player codes or private keys, and
// every archive path is rebuilt from the fixed item table below. No archive is allowed to choose
// a directory outside an explicitly selected item.
internal sealed class LocalBackup
{
    internal const string Format = "fh.local-backup/1";
    internal const long MaxArchiveBytes = 768L * 1024 * 1024;
    internal const long MaxTotalBytes = 768L * 1024 * 1024;
    internal const long MaxFileBytes = 64L * 1024 * 1024;
    internal const int MaxFiles = 20000;
    private const int MaxManifestBytes = 8 * 1024 * 1024;
    private const string ManifestName = "manifest.json";
    private const string PayloadPrefix = "payload/";
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    internal static readonly string[] Keys = { "platform", "saves", "decks", "host-rules", "match-notes", "match-decks", "receipts" };
    private static readonly Regex Digest = new Regex(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Created = new Regex(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}Z\z",
        RegexOptions.CultureInvariant);

    private sealed class Include
    {
        internal readonly string Path;
        internal readonly bool IsDirectory;
        internal Include(string path, bool isDirectory) { Path = path; IsDirectory = isDirectory; }
    }

    private sealed class ItemSpec
    {
        internal readonly string Key, Title, Base;
        internal readonly Include[] Includes;
        internal ItemSpec(string key, string title, string basePath, params Include[] includes)
        { Key = key; Title = title; Base = basePath; Includes = includes; }
    }

    private sealed class EntryRef
    {
        internal readonly ItemSpec Item;
        internal readonly string Path, FullPath;
        internal readonly long Size;
        internal EntryRef(ItemSpec item, string path, string fullPath, long size)
        { Item = item; Path = path; FullPath = fullPath; Size = size; }
    }

    [DataContract]
    private sealed class Manifest
    {
        [DataMember(Name = "format")] public string Format { get; set; } = "";
        [DataMember(Name = "createdAt")] public string CreatedAt { get; set; } = "";
        [DataMember(Name = "appVersion")] public string AppVersion { get; set; } = "";
        [DataMember(Name = "items")] public ManifestItem[] Items { get; set; } = new ManifestItem[0];
        [DataMember(Name = "files")] public ManifestFile[] Files { get; set; } = new ManifestFile[0];
    }

    [DataContract]
    private sealed class ManifestItem
    {
        [DataMember(Name = "key")] public string Key { get; set; } = "";
        [DataMember(Name = "files")] public long Files { get; set; }
        [DataMember(Name = "bytes")] public long Bytes { get; set; }
    }

    [DataContract]
    private sealed class ManifestFile
    {
        [DataMember(Name = "item")] public string Item { get; set; } = "";
        [DataMember(Name = "path")] public string Path { get; set; } = "";
        [DataMember(Name = "size")] public long Size { get; set; }
        [DataMember(Name = "sha256")] public string Sha256 { get; set; } = "";
    }

    internal sealed class ItemState
    {
        internal string Key = "", Title = "";
        internal int Files;
        internal long Bytes;
    }

    internal sealed class ArchiveItem
    {
        internal string Key = "", Title = "";
        internal int Files;
        internal long Bytes;
    }

    internal sealed class ArchivePreview
    {
        internal string Path = "", Name = "", CreatedLocal = "", Digest = "";
        internal int Files;
        internal long Bytes;
        internal List<ArchiveItem> Items = new List<ArchiveItem>();
    }

    internal sealed class ImportResult
    {
        internal string BackupPath = "";
        internal int Files;
        internal List<string> Items = new List<string>();
    }

    private sealed class ValidatedArchive
    {
        internal Manifest Manifest = new Manifest();
        internal ArchivePreview Preview = new ArchivePreview();
        internal Dictionary<string, List<ManifestFile>> ByItem = new Dictionary<string, List<ManifestFile>>(StringComparer.Ordinal);
    }

    private sealed class Applied
    {
        internal string Target = "", Old = "";
        internal bool HadOld, IsDirectory;
        internal Applied(string target, string oldPath, bool hadOld, bool isDirectory)
        { Target = target; Old = oldPath; HadOld = hadOld; IsDirectory = isDirectory; }
    }

    private readonly string localAppData, boardRoot, appVersion, backupFolder;
    private readonly ItemSpec[] specs;
    internal Action<string>? FaultHook { get; set; }

    internal LocalBackup(string localAppData, string boardRoot, string appVersion)
    {
        if (string.IsNullOrWhiteSpace(localAppData) || !Path.IsPathRooted(localAppData) ||
            string.IsNullOrWhiteSpace(boardRoot) || !Path.IsPathRooted(boardRoot))
            throw new InvalidOperationException("本机数据目录不可用。");
        this.localAppData = Path.GetFullPath(localAppData).TrimEnd(Path.DirectorySeparatorChar);
        this.boardRoot = Path.GetFullPath(boardRoot).TrimEnd(Path.DirectorySeparatorChar);
        this.appVersion = string.IsNullOrWhiteSpace(appVersion) ? "" : appVersion.Trim();
        backupFolder = Path.Combine(this.localAppData, "FreeHearthstone", "Backups");
        specs = new[]
        {
            new ItemSpec("platform", "平台配置", this.localAppData,
                new Include("FreeHearthstone/preferences.v1.json", false)),
            new ItemSpec("saves", "游戏存档与整体进度", this.boardRoot,
                new Include("saves", true)),
            new ItemSpec("decks", "个人牌库", this.localAppData,
                new Include("SoloStoneMatchLab/PersonalDecks/v1", true)),
            new ItemSpec("host-rules", "本地主机房规", this.localAppData,
                new Include("SoloStoneMatchLab/host-rules.json", false)),
            new ItemSpec("match-notes", "联系人、席位与界面布局", this.localAppData,
                new Include("SoloStoneMatchLab/contacts-main.json", false),
                new Include("SoloStoneMatchLab/contacts-pair-b.json", false),
                new Include("SoloStoneMatchLab/seat-A.txt", false),
                new Include("SoloStoneMatchLab/seat-B.txt", false),
                new Include("SoloStoneMatchLab/layout-A.json", false),
                new Include("SoloStoneMatchLab/layout-B.json", false)),
            new ItemSpec("match-decks", "本地对战草稿套牌", this.localAppData,
                new Include("SoloStoneMatchLab/decks", true)),
            new ItemSpec("receipts", "本机对局回执", this.localAppData,
                new Include("SoloStoneMatchLab/receipts", true)),
        };
    }

    internal static LocalBackup Current(string appVersion) => new LocalBackup(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        SoloStone.Diagnostics.BoardPaths.Root, appVersion);

    internal static string KeyLabel(string key) => key switch
    {
        "platform" => "平台配置",
        "saves" => "游戏存档与整体进度",
        "decks" => "个人牌库",
        "host-rules" => "本地主机房规",
        "match-notes" => "联系人、席位与界面布局",
        "match-decks" => "本地对战草稿套牌",
        "receipts" => "本机对局回执",
        _ => key,
    };

    private ItemSpec Spec(string key) => specs.Single(s => s.Key == key);

    private static List<string> NormalizeKeys(IEnumerable<string> values)
    {
        var result = new List<string>();
        foreach (string raw in values)
        {
            string key = (raw ?? "").Trim();
            if (Array.IndexOf(Keys, key) < 0) throw new InvalidDataException("备份项目无效。");
            if (result.Contains(key)) throw new InvalidDataException("备份项目重复。");
            result.Add(key);
        }
        return result;
    }

    private static string Hex(byte[] bytes)
    {
        var text = new StringBuilder(bytes.Length * 2);
        foreach (byte value in bytes) text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
        return text.ToString();
    }

    private static string Sha256File(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var sha = SHA256.Create();
        return Hex(sha.ComputeHash(input));
    }

    private static string Sha256Entry(Stream stream, long expected)
    {
        using var sha = SHA256.Create();
        byte[] buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            int read = stream.Read(buffer, 0, buffer.Length);
            if (read == 0) break;
            total += read;
            if (total > expected || total > MaxFileBytes) throw new InvalidDataException("备份文件内容与清单不符。");
            sha.TransformBlock(buffer, 0, read, buffer, 0);
        }
        if (total != expected) throw new InvalidDataException("备份文件内容不完整。");
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Hex(sha.Hash!);
    }

    private static void EnsureOrdinaryFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new InvalidDataException("本机数据文件不可用或不是普通文件。");
    }

    private static void EnsureNoLinks(string target)
    {
        if (!File.Exists(target) && !Directory.Exists(target)) return;
        var attributes = File.GetAttributes(target);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("本机数据包含链接或重定向，未执行备份操作。");
        if ((attributes & FileAttributes.Directory) == 0) return;
        foreach (string entry in Directory.EnumerateFileSystemEntries(target))
        {
            var next = File.GetAttributes(entry);
            if ((next & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("本机数据包含链接或重定向，未执行备份操作。");
            if ((next & FileAttributes.Directory) != 0) EnsureNoLinks(entry);
        }
    }

    private List<EntryRef> Collect(ItemSpec item)
    {
        var result = new List<EntryRef>();
        BundleInstall.RequireOrdinaryPath(item.Base);
        if (!Directory.Exists(item.Base)) return result;
        foreach (Include include in item.Includes)
        {
            string relative = BundleInstall.RelativeFile(include.Path);
            string target = Path.Combine(item.Base, relative);
            if (include.IsDirectory)
            {
                if (!Directory.Exists(target)) continue;
                EnsureNoLinks(target);
                Walk(item, target, include.Path, result);
            }
            else if (File.Exists(target))
            {
                EnsureNoLinks(target);
                var info = new FileInfo(target);
                result.Add(new EntryRef(item, include.Path, target, info.Length));
            }
        }
        return result.OrderBy(row => row.Path, StringComparer.Ordinal).ToList();
    }

    private static void Walk(ItemSpec item, string directory, string relative, List<EntryRef> result)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory).OrderBy(x => x, StringComparer.Ordinal))
        {
            var attributes = File.GetAttributes(entry);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("本机数据包含链接或重定向，未执行备份操作。");
            string name = Path.GetFileName(entry);
            string childRelative = relative + "/" + name;
            if ((attributes & FileAttributes.Directory) != 0)
            {
                Walk(item, entry, childRelative, result);
            }
            else
            {
                var info = new FileInfo(entry);
                result.Add(new EntryRef(item, childRelative, entry, info.Length));
            }
        }
    }

    internal List<ItemState> Scan()
    {
        var result = new List<ItemState>();
        foreach (ItemSpec item in specs)
        {
            var state = new ItemState { Key = item.Key, Title = item.Title };
            try
            {
                List<EntryRef> entries = Collect(item);
                if (entries.Count > 0)
                {
                    state.Files = entries.Count;
                    state.Bytes = entries.Sum(row => row.Size);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // A directory that cannot be read is shown as having no known data. Export repeats
                // the strict check and reports the specific problem instead of writing a partial backup.
            }
            result.Add(state);
        }
        return result;
    }

    internal ArchivePreview Inspect(string archivePath) => ReadArchive(archivePath, true).Preview;

    private ValidatedArchive ReadArchive(string archivePath, bool verifyHashes)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !Path.IsPathRooted(archivePath))
            throw new InvalidDataException("请选择本机保存的 FreeHearthstone 备份文件。");
        string full = Path.GetFullPath(archivePath);
        EnsureOrdinaryFile(full);
        var fileInfo = new FileInfo(full);
        if (fileInfo.Length <= 0 || fileInfo.Length > MaxArchiveBytes)
            throw new InvalidDataException("备份文件大小超出支持范围或为空。");
        string digest = Sha256File(full);
        using var input = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = OpenZip(input);
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string name = entry.FullName;
            if (name.Contains('\\') || name.Length == 0 || name.Length > 512 || name.Any(char.IsControl))
                throw new InvalidDataException("备份文件中包含无效路径。");
            if (entries.ContainsKey(name)) throw new InvalidDataException("备份文件包含重复成员。");
            entries[name] = entry;
        }
        if (!entries.TryGetValue(ManifestName, out ZipArchiveEntry? manifestEntry) || manifestEntry.Length > MaxManifestBytes ||
            manifestEntry.Length <= 0)
            throw new InvalidDataException("这不是有效的 FreeHearthstone 本地备份（缺少清单）。");
        Manifest manifest;
        using (Stream manifestStream = manifestEntry.Open())
        {
            using var copy = new MemoryStream();
            byte[] buffer = new byte[81920];
            long total = 0;
            while (true)
            {
                int read = manifestStream.Read(buffer, 0, buffer.Length);
                if (read == 0) break;
                total += read;
                if (total > MaxManifestBytes) throw new InvalidDataException("备份清单过大。");
                copy.Write(buffer, 0, read);
            }
            copy.Position = 0;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(Manifest),
                    new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 200000 });
                manifest = (Manifest?)serializer.ReadObject(copy) ?? throw new InvalidDataException("备份清单为空。");
            }
            catch (Exception e) when (e is SerializationException or InvalidCastException or FormatException or ArgumentException or XmlException)
            {
                throw new InvalidDataException("备份清单损坏，未执行任何操作。");
            }
        }
        if (manifest.Format != Format || manifest.CreatedAt == null || !Created.IsMatch(manifest.CreatedAt) ||
            manifest.Items == null || manifest.Files == null || manifest.Items.Length == 0 ||
            manifest.Items.Length > specs.Length || manifest.Files.Length == 0 || manifest.Files.Length > MaxFiles ||
            manifest.AppVersion == null || manifest.AppVersion.Length > 64 || manifest.AppVersion.Any(char.IsControl))
            throw new InvalidDataException("备份格式或版本不受支持，未执行任何操作。");
        DateTimeOffset createdUtc;
        if (!DateTimeOffset.TryParseExact(manifest.CreatedAt, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out createdUtc))
            throw new InvalidDataException("备份创建时间无效。");
        var byItem = new Dictionary<string, List<ManifestFile>>(StringComparer.Ordinal);
        var itemFiles = new Dictionary<string, int>(StringComparer.Ordinal);
        var itemBytes = new Dictionary<string, long>(StringComparer.Ordinal);
        var preview = new ArchivePreview
        {
            Path = full, Name = Path.GetFileName(full),
            CreatedLocal = createdUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            Digest = digest,
        };
        foreach (ManifestItem item in manifest.Items)
        {
            if (item == null || item.Key == null || Array.IndexOf(Keys, item.Key) < 0 || byItem.ContainsKey(item.Key) ||
                item.Files <= 0 || item.Files > MaxFiles || item.Bytes < 0 || item.Bytes > MaxTotalBytes)
                throw new InvalidDataException("备份项目清单无效。");
            byItem[item.Key] = new List<ManifestFile>();
            itemFiles[item.Key] = 0;
            itemBytes[item.Key] = 0;
            preview.Items.Add(new ArchiveItem { Key = item.Key, Title = KeyLabel(item.Key), Files = (int)item.Files, Bytes = item.Bytes });
        }
        var usedEntries = new HashSet<string>(StringComparer.Ordinal);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalFiles = 0, totalBytes = 0;
        foreach (ManifestFile file in manifest.Files)
        {
            if (file == null || file.Item == null || file.Path == null || file.Sha256 == null ||
                !byItem.TryGetValue(file.Item, out List<ManifestFile>? list) || !Digest.IsMatch(file.Sha256) ||
                file.Size < 0 || file.Size > MaxFileBytes)
                throw new InvalidDataException("备份文件清单无效。");
            ItemSpec spec = Spec(file.Item);
            string path = file.Path;
            if (path.Contains('\\')) throw new InvalidDataException("备份文件路径无效。");
            BundleInstall.RelativeFile(path);
            if (!Allowed(spec, path) || !seenPaths.Add(file.Item + "/" + path))
                throw new InvalidDataException("备份文件路径超出了对应项目范围。");
            string entryName = PayloadPrefix + file.Item + "/" + path;
            if (!entries.TryGetValue(entryName, out ZipArchiveEntry? entry) || !usedEntries.Add(entryName) ||
                entry.Length != file.Size)
                throw new InvalidDataException("备份文件不完整或与清单不一致。");
            list.Add(file);
            itemFiles[file.Item]++;
            itemBytes[file.Item] += file.Size;
            totalFiles++;
            totalBytes += file.Size;
            if (totalFiles > MaxFiles || totalBytes > MaxTotalBytes)
                throw new InvalidDataException("备份文件内容超出支持范围。");
        }
        if (entries.Count != usedEntries.Count + 1)
            throw new InvalidDataException("备份文件包含清单之外的成员。");
        foreach (ManifestItem item in manifest.Items)
        {
            if (itemFiles[item.Key] != item.Files || itemBytes[item.Key] != item.Bytes || byItem[item.Key].Count == 0)
                throw new InvalidDataException("备份项目统计与文件清单不一致。");
        }
        preview.Files = (int)totalFiles;
        preview.Bytes = totalBytes;
        // Order the preview by the fixed item order so the dialog never follows archive order.
        preview.Items = preview.Items.OrderBy(item => Array.IndexOf(Keys, item.Key)).ToList();
        var validated = new ValidatedArchive { Manifest = manifest, Preview = preview, ByItem = byItem };
        if (verifyHashes)
        {
            foreach (ManifestFile file in manifest.Files)
            {
                using Stream stream = entries[PayloadPrefix + file.Item + "/" + file.Path].Open();
                string actual = Sha256Entry(stream, file.Size);
                if (!string.Equals(actual, file.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("备份校验失败，文件可能已损坏。未执行任何操作。");
            }
        }
        // Bind this preview to the exact bytes read. Apply re-reads and re-verifies the file and
        // rejects a replacement between preview and confirmation.
        if (!string.Equals(digest, Sha256File(full), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("备份文件在读取期间发生变化，请重新选择。");
        return validated;
    }

    private static bool Allowed(ItemSpec item, string path)
    {
        foreach (Include include in item.Includes)
        {
            if (include.IsDirectory)
            {
                if (path.StartsWith(include.Path + "/", StringComparison.Ordinal)) return true;
            }
            else if (path == include.Path) return true;
        }
        return false;
    }

    private string UniquePath(string folder, string stem, string extension)
    {
        string path = Path.Combine(folder, stem + extension);
        for (int n = 2; File.Exists(path) || Directory.Exists(path); n++)
            path = Path.Combine(folder, stem + "-" + n.ToString(CultureInfo.InvariantCulture) + extension);
        return path;
    }

    internal string Export(string output, IEnumerable<string> selectedKeys)
    {
        List<string> keys = NormalizeKeys(selectedKeys);
        if (keys.Count == 0) throw new InvalidDataException("请至少选择一项要导出的本地数据。");
        var chosen = specs.Where(spec => keys.Contains(spec.Key)).ToList();
        var rows = new List<EntryRef>();
        foreach (ItemSpec item in chosen)
        {
            List<EntryRef> entries = Collect(item);
            if (entries.Count == 0) throw new InvalidDataException("所选项目中「" + item.Title + "」没有可导出的数据，请取消该项后重试。");
            rows.AddRange(entries);
        }
        if (rows.Count > MaxFiles || rows.Sum(row => row.Size) > MaxTotalBytes || rows.Any(row => row.Size > MaxFileBytes))
            throw new InvalidDataException("所选数据超过备份上限（20,000 个文件、单文件 64 MiB 或合计 768 MiB），未生成备份。");
        string? parent = Path.GetDirectoryName(output);
        if (string.IsNullOrEmpty(parent)) throw new InvalidDataException("请选择完整的备份文件保存路径。");
        BundleInstall.RequireOrdinaryPath(parent);
        Directory.CreateDirectory(parent);
        BundleInstall.RequireOrdinaryPath(parent);
        string fullOutput = Path.GetFullPath(output);
        if (Directory.Exists(fullOutput) || File.Exists(fullOutput))
            throw new InvalidDataException("同名文件已存在，请为备份选择一个新文件名。");
        WriteArchive(fullOutput, chosen, rows);
        return fullOutput;
    }

    private void WriteArchive(string output, List<ItemSpec> chosen, List<EntryRef> rows)
    {
        string temp = output + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool moved = false;
        try
        {
            var manifest = new Manifest
            {
                Format = Format, CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                AppVersion = appVersion,
            };
            var items = new List<ManifestItem>();
            var files = new List<ManifestFile>();
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    foreach (EntryRef row in rows.OrderBy(row => Array.IndexOf(Keys, row.Item.Key)).ThenBy(row => row.Path, StringComparer.Ordinal))
                    {
                        EnsureNoLinks(row.FullPath);
                        EnsureOrdinaryFile(row.FullPath);
                        var entry = archive.CreateEntry(PayloadPrefix + row.Item.Key + "/" + row.Path, CompressionLevel.Optimal);
                        using var source = new FileStream(row.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                        if (source.Length != row.Size) throw new InvalidDataException("本机数据在导出期间发生变化，请退出游戏后重试。");
                        using Stream destination = entry.Open();
                        using var sha = SHA256.Create();
                        byte[] buffer = new byte[81920];
                        long total = 0;
                        while (true)
                        {
                            int read = source.Read(buffer, 0, buffer.Length);
                            if (read == 0) break;
                            total += read;
                            if (total > row.Size || total > MaxFileBytes) throw new InvalidDataException("本机数据在导出期间发生变化，请重试。");
                            sha.TransformBlock(buffer, 0, read, buffer, 0);
                            destination.Write(buffer, 0, read);
                        }
                        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                        if (total != row.Size) throw new InvalidDataException("本机数据在导出期间发生变化，请重试。");
                        files.Add(new ManifestFile { Item = row.Item.Key, Path = row.Path, Size = total, Sha256 = Hex(sha.Hash!) });
                    }
                    foreach (ItemSpec item in chosen)
                    {
                        List<ManifestFile> own = files.Where(file => file.Item == item.Key).ToList();
                        items.Add(new ManifestItem { Key = item.Key, Files = own.Count, Bytes = own.Sum(file => file.Size) });
                    }
                    manifest.Items = items.ToArray();
                    manifest.Files = files.ToArray();
                    var manifestEntry = archive.CreateEntry(ManifestName, CompressionLevel.Optimal);
                    using Stream manifestStream = manifestEntry.Open();
                    new DataContractJsonSerializer(typeof(Manifest)).WriteObject(manifestStream, manifest);
                }
                stream.Flush(true);
                if (stream.Length > MaxArchiveBytes) throw new InvalidDataException("备份文件超过大小上限，未生成备份。");
            }
            if (File.Exists(output) || Directory.Exists(output)) throw new InvalidDataException("同名文件已存在，请为备份选择一个新文件名。");
            File.Move(temp, output);
            moved = true;
        }
        finally
        {
            if (!moved && File.Exists(temp))
            {
                try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private string RollbackBackup(List<string> keys)
    {
        var chosen = new List<ItemSpec>();
        var rows = new List<EntryRef>();
        foreach (ItemSpec item in specs.Where(spec => keys.Contains(spec.Key)))
        {
            List<EntryRef> entries = Collect(item);
            if (entries.Count == 0) continue;
            chosen.Add(item);
            rows.AddRange(entries);
        }
        if (rows.Count == 0) return "";
        if (rows.Count > MaxFiles || rows.Sum(row => row.Size) > MaxTotalBytes || rows.Any(row => row.Size > MaxFileBytes))
            throw new InvalidDataException("当前本机数据超过自动备份上限，未执行导入。请先自行备份并减少数据后重试。");
        BundleInstall.RequireOrdinaryPath(backupFolder);
        Directory.CreateDirectory(backupFolder);
        BundleInstall.RequireOrdinaryPath(backupFolder);
        string target = UniquePath(backupFolder,
            "Before-Import-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), ".fhb");
        WriteArchive(target, chosen, rows);
        return target;
    }

    internal ImportResult Import(string archivePath, IEnumerable<string> selectedKeys, string? expectedSha256 = null)
    {
        List<string> keys = NormalizeKeys(selectedKeys);
        if (keys.Count == 0) throw new InvalidDataException("请至少选择一项要导入的内容。");
        ValidatedArchive archive = ReadArchive(archivePath, true);
        if (!string.IsNullOrEmpty(expectedSha256) &&
            !string.Equals(archive.Preview.Digest, expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("备份文件在预览后发生变化，请重新选择并核对内容。未执行导入。");
        foreach (string key in keys)
            if (!archive.ByItem.ContainsKey(key))
                throw new InvalidDataException("备份中不包含所选项目「" + KeyLabel(key) + "」。");
        BundleInstall.RequireOrdinaryPath(backupFolder);
        Directory.CreateDirectory(backupFolder);
        BundleInstall.RequireOrdinaryPath(backupFolder);
        string staging = Path.Combine(backupFolder, ".staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string? rollback = null;
        var applied = new List<Applied>();
        try
        {
            var stagedByItem = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var zipInput = new FileStream(archive.Preview.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var zip = OpenZip(zipInput))
            {
                var zipEntries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
                foreach (ZipArchiveEntry candidate in zip.Entries) zipEntries[candidate.FullName] = candidate;
                foreach (string key in keys)
                {
                    foreach (ManifestFile file in archive.ByItem[key])
                    {
                        string relative = BundleInstall.RelativeFile(file.Path);
                        string staged = Path.Combine(staging, key, relative);
                        string directory = Path.GetDirectoryName(staged)!;
                        Directory.CreateDirectory(directory);
                        if (!zipEntries.TryGetValue(PayloadPrefix + key + "/" + file.Path, out ZipArchiveEntry? entry))
                            throw new InvalidDataException("备份文件不完整，未执行导入。");
                        using Stream input = entry.Open();
                        using (var output = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            using var sha = SHA256.Create();
                            byte[] buffer = new byte[81920];
                            long total = 0;
                            while (true)
                            {
                                int read = input.Read(buffer, 0, buffer.Length);
                                if (read == 0) break;
                                total += read;
                                if (total > file.Size || total > MaxFileBytes) throw new InvalidDataException("备份文件内容与清单不符，未执行导入。");
                                sha.TransformBlock(buffer, 0, read, buffer, 0);
                                output.Write(buffer, 0, read);
                            }
                            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                            if (total != file.Size || !string.Equals(Hex(sha.Hash!), file.Sha256, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("备份校验失败，文件可能已损坏。未执行导入。");
                            output.Flush(true);
                        }
                    }
                    stagedByItem[key] = Path.Combine(staging, key);
                }
            }
            if (keys.Contains("platform"))
            {
                string prefs = Path.Combine(stagedByItem["platform"], "FreeHearthstone", "preferences.v1.json");
                try { ConnectionProfiles.ValidateFile(prefs); }
                catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or SerializationException)
                { throw new InvalidDataException("备份中的平台配置无效，未执行导入。"); }
            }
            // Validate and stage the entire archive before touching the user's data. The automatic
            // backup is created immediately before the first replacement, and only once the
            // archive is known to be usable.
            string rollbackPath = RollbackBackup(keys);
            rollback = rollbackPath.Length == 0 ? null : rollbackPath;
            string mark = Guid.NewGuid().ToString("N").Substring(0, 10);
            foreach (string key in keys)
            {
                ItemSpec spec = Spec(key);
                string stagedItem = stagedByItem[key];
                foreach (Include include in spec.Includes)
                {
                    string relative = BundleInstall.RelativeFile(include.Path);
                    string target = Path.Combine(spec.Base, relative);
                    string staged = Path.Combine(stagedItem, relative);
                    bool had = File.Exists(target) || Directory.Exists(target);
                    bool targetIsDirectory = Directory.Exists(target);
                    if (had) EnsureNoLinks(target);
                    string parent = Path.GetDirectoryName(target)!;
                    BundleInstall.RequireOrdinaryPath(parent);
                    Directory.CreateDirectory(parent);
                    BundleInstall.RequireOrdinaryPath(parent);
                    string old = target + ".fh-old-" + mark;
                    if (had)
                    {
                        if (targetIsDirectory) Directory.Move(target, old);
                        else File.Move(target, old);
                    }
                    applied.Add(new Applied(target, old, had, targetIsDirectory));
                    FaultHook?.Invoke(key);
                    if (Directory.Exists(staged))
                    {
                        CopyDirectory(staged, target);
                    }
                    else if (File.Exists(staged))
                    {
                        File.Copy(staged, target, false);
                    }
                }
            }
            foreach (Applied entry in applied)
            {
                if (!entry.HadOld) continue;
                try
                {
                    if (entry.IsDirectory) Directory.Delete(entry.Old, true);
                    else File.Delete(entry.Old);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            var result = new ImportResult
            {
                BackupPath = rollback ?? "", Files = keys.Sum(key => archive.ByItem[key].Count), Items = keys,
            };
            return result;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            bool rollbackFailed = false;
            for (int index = applied.Count - 1; index >= 0; index--)
            {
                Applied entry = applied[index];
                try
                {
                    if (File.Exists(entry.Target) || Directory.Exists(entry.Target))
                    {
                        if (Directory.Exists(entry.Target)) Directory.Delete(entry.Target, true);
                        else File.Delete(entry.Target);
                    }
                    if (entry.HadOld)
                    {
                        if (Directory.Exists(entry.Old)) Directory.Move(entry.Old, entry.Target);
                        else if (File.Exists(entry.Old)) File.Move(entry.Old, entry.Target);
                        else rollbackFailed = true;
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { rollbackFailed = true; }
            }
            string message = rollbackFailed
                ? "导入中断，部分原数据未能自动恢复。请先不要继续游戏，保留原有文件" +
                  (rollback == null ? "。" : "，并从自动备份恢复：" + rollback + "。")
                : "导入未完成，原有数据已保留。" + (error is InvalidDataException ? " " + error.Message : "");
            throw new InvalidDataException(message);
        }
        finally
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            string relative = directory.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar);
            Directory.CreateDirectory(Path.Combine(destination, relative));
        }
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar);
            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, false);
        }
    }

    private static ZipArchive OpenZip(Stream input)
    {
        try { return new ZipArchive(input, ZipArchiveMode.Read, true); }
        catch (InvalidDataException) { throw new InvalidDataException("备份文件损坏或不是有效的 FreeHearthstone 备份，未执行任何操作。"); }
    }
}
#endif
