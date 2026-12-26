#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using StagingException = System.IO.InvalidDataException;

namespace SoloStone.ClientSetup;

// A downloaded release is only ever the signed ZIP. It is verified again here, extracted into a
// version-specific directory and handed over to the executable that came out of that archive.
// Nothing is extracted over the running program, user data or the game copy; older versions stay
// in place so a rollback can start them again. No path comes from the feed: the version is parsed
// from the signed tag and all archive members are validated before a single byte is written.
internal static class UpdateInstall
{
    internal const string Portable = "portable";
    internal const string Installed = "installed";
    internal const string ExecutableName = "FreeHearthstone.exe";
    internal const string StateFile = "staged.json";
    internal const string HandoffFile = "handoff.json";
    internal const long MaximumBytes = 1024L * 1024 * 1024;
    internal const int MaximumFiles = 8192;
    private const int MaximumStateBytes = 16384;

    internal static string NormalizeMode(string? mode) => mode == Installed ? Installed : Portable;
    internal static string ModeLabel(string? mode) => NormalizeMode(mode) == Installed ? "安装版" : "免安装版";
    // `home` is the per-user FreeHearthstone data folder (%LOCALAPPDATA%\FreeHearthstone).
    internal static string UpdatesRoot(string home) => Path.Combine(home, "Updates");
    // Portable keeps versions beside the user's preferences. Installed mode uses the per-user
    // Programs folder inside the same data folder, which is also the owner directory for its shortcuts.
    internal static string InstallRoot(string mode, string home) => NormalizeMode(mode) == Installed
        ? Path.Combine(home, "Programs", "FreeHearthstone")
        : Path.Combine(home, "Versions");
    internal static string VersionDirectory(string mode, string home, string display) =>
        Path.Combine(InstallRoot(mode, home), SafeDisplay(display));
    internal static string ArchivePath(string home, string display) =>
        Path.Combine(UpdatesRoot(home), SafeDisplay(display), SignedUpdates.AssetName);
    internal static string StatePath(string home, string display, string mode = Portable) =>
        Path.Combine(UpdatesRoot(home), SafeDisplay(display), NormalizeMode(mode) == Installed ? "installed.json" : StateFile);
    internal static string PlanPath(string home, string display) =>
        Path.Combine(UpdatesRoot(home), SafeDisplay(display), HandoffFile);
    internal static string Display(string tag)
    {
        if (ReleaseNotice.Parse(tag) == null || !tag.StartsWith("platform-v", StringComparison.Ordinal))
            throw new InvalidDataException("无效的版本号。");
        return SafeDisplay(tag.Substring("platform-v".Length));
    }
    internal static string SafeDisplay(string display)
    {
        string tag = "platform-v" + display;
        if (string.IsNullOrEmpty(display) || display.Length > 60 || ReleaseNotice.Parse(tag) == null ||
            display.IndexOf("..", StringComparison.Ordinal) >= 0 || display.Any(c => !(char.IsLetterOrDigit(c) || c == '.' || c == '-')))
            throw new InvalidDataException("无效的版本号。");
        return display;
    }
    internal static bool SamePath(string left, string right)
    {
        try { return string.Equals(Path.GetFullPath(left).TrimEnd('\\'), Path.GetFullPath(right).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }
    private static string HashFile(string path)
    {
        using var file = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
    }
    private static void RequireOrdinaryFile(string path, long maximum)
    {
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var info = new FileInfo(path);
        if (!info.Exists || info.Length <= 0 || info.Length > maximum || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new InvalidDataException("更新文件不可用。");
    }
    private static void WriteAtomic(string path, byte[] data)
    {
        string directory = Path.GetDirectoryName(path)!;
        BundleInstall.RequireOrdinaryPath(directory);
        Directory.CreateDirectory(directory);
        BundleInstall.RequireOrdinaryPath(directory);
        if (File.Exists(path) && (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
            throw new InvalidDataException("更新记录不可写。");
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(data, 0, data.Length);
                output.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    private static byte[] Serialize<T>(T value)
    {
        using var memory = new MemoryStream();
        new DataContractJsonSerializer(typeof(T)).WriteObject(memory, value);
        return memory.ToArray();
    }
    private static T? ReadJson<T>(string path, int maximum) where T : class
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length <= 0 || info.Length > maximum || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) return null;
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(path)!);
        using var input = File.OpenRead(path);
        return new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 256 }).ReadObject(input) as T;
    }

    [DataContract]
    internal sealed class StagedUpdate
    {
        [DataMember(Name = "schema", Order = 1)] public int Schema { get; set; }
        [DataMember(Name = "tag", Order = 2)] public string Tag { get; set; } = "";
        [DataMember(Name = "display", Order = 3)] public string Display { get; set; } = "";
        [DataMember(Name = "mode", Order = 4)] public string Mode { get; set; } = Portable;
        [DataMember(Name = "digest", Order = 5)] public string Digest { get; set; } = "";
        [DataMember(Name = "size", Order = 6)] public long Size { get; set; }
        [DataMember(Name = "directory", Order = 7)] public string Directory { get; set; } = "";
        [DataMember(Name = "executable", Order = 8)] public string Executable { get; set; } = "";
        [DataMember(Name = "executableSize", Order = 9)] public long ExecutableSize { get; set; }
        [DataMember(Name = "executableSha256", Order = 10)] public string ExecutableSha256 { get; set; } = "";
        [DataMember(Name = "stagedAt", Order = 11)] public string StagedAt { get; set; } = "";
        [DataMember(Name = "receipt", Order = 12)] public string Receipt { get; set; } = "";
        internal bool Matches(SignedUpdates release) => Tag == release.Tag && Size == release.Size &&
            Digest == release.Digest && Display == release.Display && Receipt == release.Receipt;
    }

    [DataContract]
    internal sealed class HandoffPlan
    {
        [DataMember(Name = "schema", Order = 1)] public int Schema { get; set; }
        [DataMember(Name = "fromVersion", Order = 2)] public string FromVersion { get; set; } = "";
        [DataMember(Name = "toVersion", Order = 3)] public string ToVersion { get; set; } = "";
        [DataMember(Name = "mode", Order = 4)] public string Mode { get; set; } = Portable;
        [DataMember(Name = "executable", Order = 5)] public string Executable { get; set; } = "";
        [DataMember(Name = "previousExecutable", Order = 6)] public string PreviousExecutable { get; set; } = "";
        [DataMember(Name = "parent", Order = 7)] public int Parent { get; set; }
        [DataMember(Name = "birth", Order = 8)] public long Birth { get; set; }
        [DataMember(Name = "ready", Order = 9)] public string Ready { get; set; } = "";
    }

    internal static string ReadyEvent(string nonce) => Guid.TryParseExact(nonce, "N", out var id) && id != Guid.Empty
        ? @"Local\FreeHearthstone.Update." + id.ToString("N") : throw new InvalidDataException("无效的交接标识。");

    // Save only a version, never a launch path. Starting the old portable entry after a
    // successful switch follows the chosen version only after validating its signed receipt.
    private static string ActivePath(string home, string mode) =>
        Path.Combine(UpdatesRoot(home), NormalizeMode(mode) + ".active");
    internal static void Activate(string home, string mode, string display) =>
        WriteAtomic(ActivePath(home, mode), Encoding.ASCII.GetBytes(SafeDisplay(display)));

    internal static string? Preferred(string home, string mode, string currentTag)
    {
        try
        {
            string path = ActivePath(home, mode);
            RequireOrdinaryFile(path, 64);
            string next = SafeDisplay(File.ReadAllText(path, Encoding.ASCII));
            if (ReleaseNotice.Parse("platform-v"+next) <= ReleaseNotice.Parse(currentTag) ||
                ReleaseNotice.Parse(currentTag) == null) return null;
            var staged = VerifiedForStart(home, mode, next);
            return staged?.Executable;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    // ---- archive member policy (independent of BundleInstall's app/ or player/ layout) ----
    private static readonly string[] ReservedNames = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9" };
    internal static string? MemberProblem(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 200) return "更新包中的文件路径无效。";
        if (name.EndsWith("/", StringComparison.Ordinal)) name = name.Substring(0, name.Length - 1);
        if (name.IndexOf('\\') >= 0 || name.StartsWith("/", StringComparison.Ordinal) || name.IndexOf(':') >= 0) return "更新包中的文件路径无效。";
        if (name.Any(char.IsControl)) return "更新包中的文件路径无效。";
        foreach (string part in name.Split('/'))
        {
            if (part.Length == 0 || part == "." || part == ".." || part.Length > 120 ||
                part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal) ||
                part.IndexOfAny(new[] { '*', '?', '"', '<', '>', '|' }) >= 0) return "更新包中的文件路径无效。";
            string stem = part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if (ReservedNames.Contains(stem)) return "更新包中的文件路径无效。";
        }
        return null;
    }

    // Both the optional offline installer and online updater use identical member policy,
    // size limits and verification. The signed feed and the installer resource are separate
    // trust sources. Neither supplies a destination path.
    internal static string InstallEmbedded(Stream sourceZip, string digest, string target, Action<int>? progress,
        CancellationToken token)
    {
        target = Path.GetFullPath(target);
        BundleInstall.RequireOrdinaryPath(target);
        if (Directory.Exists(target) || File.Exists(target))
            throw new IOException("目标已存在。请选择另一个文件夹或直接启动已有版本。");
        string staging = target + ".staging-" + Guid.NewGuid().ToString("N");
        try
        {
            ExtractVerified(sourceZip, digest, staging, progress, token);
            token.ThrowIfCancellationRequested();
            Directory.Move(staging, target);
            return Path.Combine(target, ExecutableName);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    private static (long Length, string Sha256) ExtractVerified(Stream sourceZip, string digest, string staging,
        Action<int>? progress, CancellationToken token)
    {
        if (!sourceZip.CanSeek || sourceZip.Length is <= 0 or > 512L * 1024 * 1024)
            throw new StagingException("安装包大小异常。");
        sourceZip.Position = 0;
        if (BundleInstall.Hash(sourceZip) != digest) throw new StagingException("安装包摘要不匹配。");
        sourceZip.Position = 0;
        BundleInstall.RequireOrdinaryPath(staging);
        var files = new List<(string Relative, long Length, string Sha256)>();
        long total = 0;
        token.ThrowIfCancellationRequested();
        using (var archive = new ZipArchive(sourceZip, ZipArchiveMode.Read, leaveOpen:true))
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = new List<(ZipArchiveEntry Entry, string Relative)>();
            foreach (var entry in archive.Entries)
            {
                string? problem = MemberProblem(entry.FullName);
                if (problem != null) throw new StagingException(problem);
                int unix = (entry.ExternalAttributes >> 16) & 0xf000;
                if (unix is not (0 or 0x4000 or 0x8000) || (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                    throw new StagingException("更新包中不能包含链接或特殊文件。");
                if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                {
                    if (entry.Length != 0) throw new StagingException("更新包中的文件路径无效。");
                    continue;
                }
                if (unix == 0x4000) throw new StagingException("更新包中的目录无效。");
                if (!names.Add(entry.FullName)) throw new StagingException("更新包中存在重名文件。");
                if (entries.Count >= MaximumFiles || entry.Length < 0 || entry.Length > MaximumBytes || (total += entry.Length) > MaximumBytes)
                    throw new StagingException("更新包大小异常。");
                entries.Add((entry, entry.FullName));
            }
            if (!names.Contains(ExecutableName) || entries.Count == 0)
                throw new StagingException("更新包不完整，缺少 FreeHearthstone.exe。");
            if (Directory.Exists(staging) || File.Exists(staging)) throw new IOException("无法创建更新暂存目录。");
            Directory.CreateDirectory(staging);
            BundleInstall.RequireOrdinaryPath(staging);
            long written = 0;
            int last = -1;
            byte[] buffer = new byte[128 * 1024];
            string prefix = Path.GetFullPath(staging).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            foreach (var (entry, relative) in entries)
            {
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                string full = Path.GetFullPath(path);
                if (!full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new StagingException("更新包中的文件路径无效。");
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                long count = 0;
                using var sha = SHA256.Create();
                using (var source = entry.Open())
                using (var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    int n;
                    while ((n = source.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        token.ThrowIfCancellationRequested();
                        count += n;
                        if (count > entry.Length || count > total) throw new StagingException("更新包中的文件长度异常。");
                        sha.TransformBlock(buffer, 0, n, buffer, 0);
                        output.Write(buffer, 0, n);
                        written += n;
                        int percent = (int)(written * 100 / Math.Max(1, total));
                        if (percent > last) progress?.Invoke(last = percent);
                    }
                    output.Flush(true);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                if (count != entry.Length) throw new StagingException("更新包中的文件被截断。");
                files.Add((relative, count, BitConverter.ToString(sha.Hash!).Replace("-", "").ToLowerInvariant()));
            }
        }
        token.ThrowIfCancellationRequested();
        // Verify the staged tree before it may replace anything: same set of files, sizes and hashes.
        var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
        {
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new StagingException("更新暂存目录中出现了链接。");
            actual.Add(file.Substring(Path.GetFullPath(staging).Length + 1).Replace('\\', '/'));
        }
        if (actual.Count != files.Count || files.Any(f => !actual.Contains(f.Relative))) throw new StagingException("更新文件校验失败。");
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(staging, file.Relative.Replace('/', Path.DirectorySeparatorChar));
            var info = new FileInfo(path);
            if (info.Length != file.Length || (info.Attributes & FileAttributes.ReparsePoint) != 0 || HashFile(path) != file.Sha256)
                throw new StagingException("更新文件校验失败。");
        }
        string exe = Path.Combine(staging, ExecutableName);
        using (var magic = File.OpenRead(exe))
        {
            if (magic.ReadByte() != 'M' || magic.ReadByte() != 'Z') throw new StagingException("更新包中的主程序无效。");
        }
        var main = files.Single(f => f.Relative == ExecutableName);
        token.ThrowIfCancellationRequested();
        return (main.Length, main.Sha256);
    }

    // A first installation must be eligible for the same verified offline rollback as an
    // upgrade. The publisher's receipt stays outside the ZIP to avoid signing itself.
    internal static SignedUpdates? ReadEmbeddedReceipt(System.Reflection.Assembly assembly, string digest, long size)
    {
        using var receipt = assembly.GetManifestResourceStream("FreeHearthstone.Receipt");
        if (receipt == null) return null;
        if (receipt.Length is <= 0 or > 2048) throw new StagingException("版本凭据无效。");
        using var reader = new BinaryReader(receipt);
        var release = SignedUpdates.Verify(reader.ReadBytes((int)receipt.Length));
        if (release.Tag != ReleaseNotice.Current || release.Digest != digest || release.Size != size)
            throw new StagingException("版本凭据和程序不一致。");
        return release;
    }

    internal static string InstallFirstRelease(string home, SignedUpdates release, string mode, Stream embedded,
        Action<int>? progress = null, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (!Path.IsPathRooted(home) || !embedded.CanSeek || embedded.Length != release.Size ||
            mode is not (Installed or Portable)) throw new StagingException("免安装包或安装位置无效。");
        embedded.Position = 0;
        if (BundleInstall.Hash(embedded) != release.Digest) throw new StagingException("程序包摘要不匹配。");
        var archive = ArchivePath(home, release.Display);
        var parent = Path.GetDirectoryName(archive)!;
        BundleInstall.RequireOrdinaryPath(parent);
        Directory.CreateDirectory(parent);
        BundleInstall.RequireOrdinaryPath(parent);
        string gate = Path.Combine(parent, ".prepare.lock");
        if (File.Exists(gate) && (File.GetAttributes(gate) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("缓存目录存在重定向。");
        using var lease = new FileStream(gate, FileMode.OpenOrCreate, FileAccess.Read, FileShare.None);
        var previous = VerifiedForStart(home, mode, release.Display, release);
        if (previous != null) { progress?.Invoke(100); return previous.Executable; }
        string destination = VersionDirectory(mode, home, release.Display);
        // Preserve a pre-existing directory that isn't managed by this version.
        if (Directory.Exists(destination))
        {
            var record = ReadJson<StagedUpdate>(StatePath(home, release.Display, mode), MaximumStateBytes);
            if (record == null || record.Mode != mode || !record.Matches(release) || !SamePath(record.Directory, destination))
                throw new IOException("已有同名目录，已保留原文件。");
        }
        bool cached = File.Exists(archive);
        if (cached && (File.GetAttributes(archive) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("程序包路径无效。");
        if (!cached || new FileInfo(archive).Length != release.Size || HashFile(archive) != release.Digest)
        {
            var tmp = archive + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                embedded.Position = 0;
                using (var target = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    embedded.CopyTo(target);
                    target.Flush(true);
                }
                token.ThrowIfCancellationRequested();
                if (HashFile(tmp) != release.Digest) throw new StagingException("未能保存完整程序包。");
                if (cached) File.Replace(tmp, archive, archive + ".replaced-" + Guid.NewGuid().ToString("N"));
                else File.Move(tmp, archive);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }
        return Stage(home, release, mode, archive, progress, token).Executable;
    }

    // Extracts and verifies the signed release ZIP into its version directory and writes the
    // staged marker. Returns the verified state, or throws InvalidDataException/OperationCanceled.
    internal static StagedUpdate Stage(string home, SignedUpdates release, string mode, string archivePath,
        Action<int>? progress = null, CancellationToken token = default)
    {
        if (release == null) throw new ArgumentNullException(nameof(release));
        string display = Display(release.Tag);
        mode = NormalizeMode(mode);
        string target = VersionDirectory(mode, home, display);
        RequireOrdinaryFile(archivePath, 512L * 1024 * 1024);
        if (new FileInfo(archivePath).Length != release.Size) throw new StagingException("更新包大小与签名清单不符。");
        token.ThrowIfCancellationRequested();
        var existing = VerifiedForStart(home, mode, display, release);
        if (existing != null)
        {
            progress?.Invoke(100);
            return existing;
        }
        string installRoot = InstallRoot(mode, home);
        BundleInstall.RequireOrdinaryPath(target);
        Directory.CreateDirectory(installRoot);
        BundleInstall.RequireOrdinaryPath(installRoot);
        Directory.CreateDirectory(UpdatesRoot(home));
        BundleInstall.RequireOrdinaryPath(UpdatesRoot(home));
        string staging = target + ".staging-" + Guid.NewGuid().ToString("N");
        try
        {
            using var sourceZip = File.OpenRead(archivePath);
            var main = ExtractVerified(sourceZip, release.Digest, staging, progress, token);
            string? backup = null;
            if (Directory.Exists(target))
            {
                backup = target + ".replaced-" + Guid.NewGuid().ToString("N");
                Directory.Move(target, backup);
            }
            try { Directory.Move(staging, target); }
            catch
            {
                if (backup != null && !Directory.Exists(target)) Directory.Move(backup, target);
                throw;
            }
            try
            {
                var state = new StagedUpdate
                {
                    Schema = 1, Tag = release.Tag, Display = display, Mode = mode, Digest = release.Digest, Size = release.Size,
                    Receipt = release.Receipt,
                    Directory = target, Executable = Path.Combine(target, ExecutableName), ExecutableSize = main.Length,
                    ExecutableSha256 = main.Sha256, StagedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
                };
                WriteAtomic(StatePath(home, display, mode), Serialize(state));
                progress?.Invoke(100);
                return state;
            }
            catch
            {
                // The marker is part of the commit: without it the new directory is not offered.
                try { if (Directory.Exists(target)) Directory.Delete(target, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                if (backup != null && !Directory.Exists(target)) Directory.Move(backup, target);
                throw;
            }
        }
        finally
        {
            if (Directory.Exists(staging) && !SamePath(staging, target))
            {
                try { Directory.Delete(staging, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    // Reads the marker for one release. When verifyDigest is set the version EXE itself is re-hashed.
    internal static StagedUpdate? LoadStaged(string home, string mode, string display, bool verifyDigest)
    {
        try
        {
            mode = NormalizeMode(mode);
            display = SafeDisplay(display);
            var state = ReadJson<StagedUpdate>(StatePath(home, display, mode), MaximumStateBytes);
            if (state == null || state.Schema != 1 || state.Display != display || state.Mode != mode ||
                state.Tag != "platform-v" + display || state.Digest == null || state.Digest.Length != 64 ||
                state.Digest.Any(c => !Uri.IsHexDigit(c)) || state.Size < 1 || state.Size > 512L * 1024 * 1024 ||
                state.ExecutableSize < 2 || state.ExecutableSize > MaximumBytes ||
                state.ExecutableSha256 == null || state.ExecutableSha256.Length != 64 || state.ExecutableSha256.Any(c => !Uri.IsHexDigit(c)))
                return null;
            string target = VersionDirectory(mode, home, display);
            BundleInstall.RequireOrdinaryPath(target);
            if (!SamePath(state.Directory ?? "", target)) return null;
            string exe = Path.Combine(target, ExecutableName);
            if (!SamePath(state.Executable ?? "", exe)) return null;
            var info = new FileInfo(exe);
            if (!info.Exists || info.Length != state.ExecutableSize || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) return null;
            if (verifyDigest && HashFile(exe) != state.ExecutableSha256) return null;
            return state;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    // A mutable JSON marker alone must never authorize running a program. Compare the
    // complete tree to the exact bytes in the publisher's verified ZIP, including on rollback.
    internal static StagedUpdate? VerifiedForStart(string home, string mode, string display, SignedUpdates? release = null)
    {
        try
        {
            var state = LoadStaged(home, mode, display, true);
            if (state == null || string.IsNullOrEmpty(state.Receipt)) return null;
            release ??= SignedUpdates.Verify(Convert.FromBase64String(state.Receipt));
            if (!state.Matches(release)) return null;
            string archivePath = ArchivePath(home, display);
            RequireOrdinaryFile(archivePath, 512L * 1024 * 1024);
            using var data = File.OpenRead(archivePath);
            if (data.Length != release.Size || BundleInstall.Hash(data) != release.Digest) return null;
            data.Position = 0;
            using var archive = new ZipArchive(data, ZipArchiveMode.Read);
            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (var item in archive.Entries)
            {
                if (MemberProblem(item.FullName) != null) return null;
                if (item.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                if (!expected.Add(item.FullName) || expected.Count > MaximumFiles || item.Length < 0 ||
                    item.Length > MaximumBytes || (total += item.Length) > MaximumBytes) return null;
                var file = new FileInfo(Path.Combine(state.Directory, item.FullName.Replace('/', Path.DirectorySeparatorChar)));
                BundleInstall.RequireOrdinaryPath(file.DirectoryName!);
                if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length != item.Length) return null;
                using var member = item.Open();
                if (BundleInstall.Hash(member) != HashFile(file.FullName)) return null;
            }
            if (!expected.Contains(ExecutableName)) return null;
            var pending = new Stack<DirectoryInfo>();
            pending.Push(new DirectoryInfo(state.Directory));
            int folders = 0;
            while (pending.Count != 0)
            {
                foreach (var item in pending.Pop().EnumerateFileSystemInfos())
                {
                    if ((item.Attributes & FileAttributes.ReparsePoint) != 0) return null;
                    if (item is DirectoryInfo folder)
                    {
                        if (++folders > MaximumFiles) return null;
                        pending.Push(folder);
                    }
                    else if (!expected.Remove(item.FullName.Substring(state.Directory.Length + 1).Replace('\\', '/')))
                        return null;
                }
            }
            return expected.Count == 0 ? state : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    // The highest other version already extracted for this mode, used for the explicit rollback.
    internal static string PreviousVersion(string mode, string home, string currentDisplay)
    {
        try
        {
            string root = InstallRoot(mode, home);
            if (!Directory.Exists(root)) return "";
            var current = ReleaseNotice.Parse("platform-v" + SafeDisplay(currentDisplay));
            string best = "";
            Version? bestVersion = null;
            foreach (string dir in Directory.EnumerateDirectories(root))
            {
                string name = Path.GetFileName(dir);
                if (name.IndexOf(".staging-", StringComparison.Ordinal) >= 0 || name.IndexOf(".replaced-", StringComparison.Ordinal) >= 0) continue;
                if (name == currentDisplay) continue;
                var parsed = ReleaseNotice.Parse("platform-v" + name);
                if (parsed == null || (current != null && parsed >= current)) continue;
                string exe = Path.Combine(dir, ExecutableName);
                var info = new FileInfo(exe);
                if (!info.Exists || info.Length < 2 || (info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) continue;
                var state = LoadStaged(home, mode, name, false);
                if (state == null || !SamePath(state.Directory ?? "", dir) || state.Display != name || state.Mode != NormalizeMode(mode)) continue;
                if (bestVersion == null || parsed > bestVersion) { bestVersion = parsed; best = name; }
            }
            return best;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return ""; }
    }

    // Writes the handoff marker the new executable reads. The plan never carries a command line
    // or arbitrary arguments: only the verified version executable and the old process to await.
    internal static string WriteHandoff(string home, string display, HandoffPlan plan)
    {
        display = SafeDisplay(display);
        if (plan.Schema != 1 || plan.ToVersion != display || plan.Mode != NormalizeMode(plan.Mode) ||
            string.IsNullOrEmpty(plan.Executable) || string.IsNullOrEmpty(plan.FromVersion)) throw new InvalidDataException("更新交接记录无效。");
        string path = PlanPath(home, display);
        if (path.IndexOf('"') >= 0 || path.Any(char.IsControl)) throw new InvalidDataException("更新目录包含不支持的字符。");
        WriteAtomic(path, Serialize(plan));
        return path;
    }

    // Validates the plan against the executable that is reading it. A missing or mismatched plan
    // is ignored (the new launcher still starts normally); a matching plan is consumed once.
    internal static HandoffPlan? ReadHandoff(string home, string display, string expectedExecutable, bool consume)
    {
        try
        {
            var plan = ReadJson<HandoffPlan>(PlanPath(home, display), MaximumStateBytes);
            if (plan == null || plan.Schema != 1 || plan.ToVersion != display || plan.FromVersion.Length == 0 ||
                plan.FromVersion.Length > 64 || plan.Mode != NormalizeMode(plan.Mode) || plan.Executable.Length == 0 ||
                !SamePath(plan.Executable, expectedExecutable)) return null;
            if (consume)
            {
                File.Delete(PlanPath(home, display));
            }
            return plan;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    internal static string QuoteArgument(string value)
    {
        if (value.IndexOf('"') >= 0 || value.Any(char.IsControl)) throw new InvalidDataException("更新目录包含不支持的字符。");
        return "\"" + value + "\"";
    }

    // Parses "--handoff <pid> <plan>" from the executable's own command line.
    internal static bool HandoffArguments(string[] args, out int pid, out string plan)
    {
        pid = 0;
        plan = "";
        if (args == null || args.Length != 3 || args[0] != "--handoff" || args[2].Length == 0 || args[2].Length > 1024 ||
            !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out pid) || pid <= 0) return false;
        plan = args[2];
        return true;
    }

    // Copies the currently running launcher into the per-user installed directory when the player
    // switches to installed mode. Never runs while the target already exists with another program.
    internal static string AdoptInstalled(string home, string currentExe, string currentDisplay, string? serversFile = null)
    {
        currentDisplay = SafeDisplay(currentDisplay);
        string root = InstallRoot(Installed, home);
        string target = VersionDirectory(Installed, home, currentDisplay);
        string exe = Path.Combine(target, ExecutableName);
        string source = Path.GetFullPath(currentExe);
        // The launcher reads its packaged site list next to the executable; keep it beside the copy.
        void CopyServers()
        {
            if (serversFile == null || !File.Exists(serversFile) || new FileInfo(serversFile).Length > 32768) return;
            string destination = Path.Combine(target, "FreeHearthstone.servers.json");
            try
            {
                if (!File.Exists(destination)) File.Copy(serversFile, destination, false);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException) { }
        }
        if (SamePath(source, exe))
        {
            var existing = new FileInfo(exe);
            if (existing.Exists && (existing.Attributes & FileAttributes.ReparsePoint) == 0) { CopyServers(); return exe; }
        }
        BundleInstall.RequireOrdinaryPath(target);
        Directory.CreateDirectory(root);
        BundleInstall.RequireOrdinaryPath(root);
        Directory.CreateDirectory(target);
        BundleInstall.RequireOrdinaryPath(target);
        if (File.Exists(exe) && (File.GetAttributes(exe) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("安装目录不可写。");
        if (File.Exists(exe) && new FileInfo(exe).Length == new FileInfo(source).Length && HashFile(exe) == HashFile(source)) { CopyServers(); return exe; }
        string tmp = exe + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.Copy(source, tmp, false);
            string expected = HashFile(source);
            if (HashFile(tmp) != expected) throw new IOException("安装副本校验失败。");
            if (File.Exists(exe)) throw new InvalidDataException("安装位置已有不同的程序，未覆盖原文件。");
            File.Move(tmp, exe);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
        CopyServers();
        return exe;
    }
}
#endif
