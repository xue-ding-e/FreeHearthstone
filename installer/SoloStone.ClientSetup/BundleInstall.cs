using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace SoloStone.ClientSetup;

// All writes are confined to a new staging folder under the current user's application data.
// Never put saved games, decks, replays, credentials or configuration into a version directory.
internal static partial class BundleInstall
{
    // No paths or exception text go to the caller's shareable diagnostic stream.
    internal enum CacheEvent
    {
        Primary, Alternate, LockProbe, LockNew, LockExisting, LockReadOnly, LockDirectory, LockWait,
        LockBusy, Locked, AccessDenied, WriteProbe, WriteTest, ExistingVerified, Extract, Verify, Commit, Complete
    }

    internal sealed class CacheConflictException : IOException
    {
        internal CacheConflictException() : base("安装锁的位置已被同名文件夹占用。") { }
    }

    internal sealed class CacheBusyException : IOException
    {
        internal CacheBusyException(IOException inner) : base("当前缓存锁被其他程序独占，请稍后重试。", inner)
            => HResult = inner.HResult;
    }

    // Retain the legacy lock name and FileShare.None, including across old/new installers.
    // Neither the contents nor the write permission of an existing lock are needed.
    private static FileStream Acquire(string root, bool alternate, CancellationToken token,
        Action<CacheEvent, int>? report)
    {
        token.ThrowIfCancellationRequested();
        report?.Invoke(alternate ? CacheEvent.Alternate : CacheEvent.Primary, 0);
        RequireOrdinaryPath(root);
        Directory.CreateDirectory(root);
        RequireOrdinaryPath(root);
        string path = Path.Combine(root, alternate ? "install.guard" : ".install.lock");
        report?.Invoke(CacheEvent.LockProbe, 0);
        const int retries = 12;
        for (int n = 0; ; n++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                FileAttributes attrs;
                try { attrs = File.GetAttributes(path); }
                catch (FileNotFoundException)
                {
                    report?.Invoke(CacheEvent.LockNew, 0);
                    return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                }
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("安装锁不能是链接或重定向文件。");
                if ((attrs & FileAttributes.Directory) != 0)
                {
                    report?.Invoke(CacheEvent.LockDirectory, 0);
                    throw new CacheConflictException();
                }
                if (n == 0) report?.Invoke((attrs & FileAttributes.ReadOnly) != 0
                    ? CacheEvent.LockReadOnly : CacheEvent.LockExisting, 0);
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            }
            // Sharing/lock violations and a race creating the lock are different from access denied.
            // On Unix the managed FileShare.None lock maps EAGAIN and EEXIST to 11 and 17.
            // Keep EACCES separate so the permission fallback is never considered for a live lock.
            catch (IOException error) when ((error.HResult & 0xffff) is 32 or 33 or 80 or 183 ||
                Path.DirectorySeparatorChar=='/' && (error.HResult & 0xffff) is 11 or 17 || error is FileNotFoundException)
            {
                if (n >= retries)
                {
                    report?.Invoke(CacheEvent.LockBusy, error.HResult);
                    throw new CacheBusyException(error);
                }
                if (n == 0) report?.Invoke(CacheEvent.LockWait, error.HResult);
                token.WaitHandle.WaitOne(150);
            }
        }
    }

    private static FileStream ChooseCache(ref string root, string? alternateRoot, CancellationToken token,
        Action<CacheEvent, int>? report, bool probe)
    {
        root = Path.GetFullPath(root);
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                var gate = Acquire(root, attempt != 0, token, report);
                try
                {
                    report?.Invoke(CacheEvent.Locked, 0);
                    if (probe)
                    {
                        report?.Invoke(CacheEvent.WriteProbe, 0);
                        // Only a new, random empty file. Never delete, write or unlock an existing file.
                        using var test = new FileStream(Path.Combine(root, "write-" + Guid.NewGuid().ToString("N") + ".tmp"),
                            FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
                        report?.Invoke(CacheEvent.WriteTest, 0);
                    }
                    return gate;
                }
                catch { gate.Dispose(); throw; }
            }
            catch (Exception error) when (error is UnauthorizedAccessException or CacheConflictException)
            {
                if (error is UnauthorizedAccessException) report?.Invoke(CacheEvent.AccessDenied, error.HResult);
                if (attempt != 0 || string.IsNullOrEmpty(alternateRoot)) throw;
                string other = Path.GetFullPath(alternateRoot!);
                if (string.Equals(other.TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase)) throw;
                // Use an independent, per-user *program cache*. Never redirect saves or the game copy.
                // Do not retry an archive, link, verification, in-use, or executable write failure here.
                root = other;
            }
        }
    }

    internal static void CheckCache(string root, string alternateRoot, CancellationToken token, Action<CacheEvent, int> report)
    {
        using var held = ChooseCache(ref root, alternateRoot, token, report, true);
    }

    internal static string Hash(Stream stream)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    internal static void RequireOrdinaryPath(string path)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(path)); dir != null; dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("请选择不含链接或重定向的安装位置。");
    }

    internal static string RelativeFile(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 230 || name.IndexOfAny(new[] { '\\', ':', '*', '?', '"', '|', '<', '>' }) >= 0 ||
            name.Any(char.IsControl) || Path.IsPathRooted(name))
            throw new InvalidDataException("安装包中的相对路径无效。");
        foreach (string part in name.Split('/'))
        {
            string stem = part.Split('.')[0].ToUpperInvariant();
            if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(" ", StringComparison.Ordinal) ||
                part.EndsWith(".", StringComparison.Ordinal) || stem is "CON" or "PRN" or "AUX" or "NUL" ||
                (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                    stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsDigit(stem[3])))
                throw new InvalidDataException("安装包中的文件名无效。");
        }
        return name.Replace('/', Path.DirectorySeparatorChar);
    }

    internal static readonly string[] PracticeFiles = {
        "player/SoloStone.LocalPlay.exe", "player/SoloStone.LocalPlay.dll", "player/SoloStone.LocalPlay.deps.json",
        "player/SoloStone.LocalPlay.runtimeconfig.json", "player/SoloStone.Server.Host.dll"
    };

    internal static string Install(Stream bundle, string root, bool sandbox, Action<int> progress, CancellationToken token,
        Stream? practice = null, string? alternateRoot = null, Action<CacheEvent, int>? report = null)
    {
        if (!bundle.CanSeek) throw new InvalidDataException("安装资源不可读。");
        string prefix = sandbox ? "app/" : "player/";
        string executable = sandbox ? "app/SoloStone.exe" : "player/SoloStone.MatchLab.exe";
        string identity = Hash(bundle);
        bundle.Position = 0;
        using var zip = new ZipArchive(bundle, ZipArchiveMode.Read, leaveOpen: true);
        if (practice != null)
        {
            if (sandbox || !practice.CanSeek) throw new InvalidDataException("无效的单机练习包。");
            string practiceHash = Hash(practice);
            using var key = new MemoryStream(System.Text.Encoding.ASCII.GetBytes(identity + ":" + practiceHash));
            identity = Hash(key);
            practice.Position = 0;
            executable = PracticeFiles[0];
        }
        using var local = practice == null ? null : new ZipArchive(practice, ZipArchiveMode.Read, leaveOpen: true);
        if (local != null && (local.Entries.Count != PracticeFiles.Length ||
            !new HashSet<string>(PracticeFiles, StringComparer.Ordinal).SetEquals(local.Entries.Select(e => e.FullName))))
            throw new InvalidDataException("单机练习组件不匹配。");
        if (!sandbox && zip.Entries.Any(e => PracticeFiles.Contains(e.FullName, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("桌面联机包中有意外的单机组件。");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<(ZipArchiveEntry Entry, string Relative)>();
        long size = 0;
        foreach (var entry in local == null ? zip.Entries.AsEnumerable() : zip.Entries.Concat(local.Entries))
        {
            string key = entry.FullName;
            string path = RelativeFile(key);
            if (!names.Add(key) || ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000 ||
                (entry.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("安装包中存在重名文件或链接。");
            if (!key.StartsWith(prefix, StringComparison.Ordinal))
            {
                if (key is "MATCH-LAB.md" or "TESTER-START.md" or "OFFLINE-VERSIONS.md") { }
                else if (!key.Contains("/") && key.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)) continue;
                else throw new InvalidDataException("该安装包包含其他角色的文件。");
            }
            if (files.Count >= 4096 || entry.Length > 512L * 1024 * 1024 ||
                (size += entry.Length) > 1024L * 1024 * 1024)
                throw new InvalidDataException("安装包大小异常。");
            files.Add((entry, path));
        }
        if (!names.Contains(executable) || (!sandbox && !names.Contains("player/SoloStone.MatchLab.exe")) || !names.Contains(prefix + "LICENSE") || !names.Contains(prefix + "NOTICE") ||
            (sandbox && (!names.Contains("app/payload.json") || !names.Contains("app/release.json"))))
            throw new InvalidDataException("安装包不完整。");

        return CacheValidatedFiles(root, alternateRoot, identity, executable, files, size, progress, token, report);
    }

    // Each package format owns its allowlist. Share locking, verified reuse and atomic repair.
    private static string CacheValidatedFiles(string root, string? alternateRoot, string identity, string executable,
        List<(ZipArchiveEntry Entry, string Relative)> files, long size, Action<int> progress, CancellationToken token,
        Action<CacheEvent, int>? report)
    {
        using var gate = ChooseCache(ref root, alternateRoot, token, report, alternateRoot != null);
        string destination = Path.Combine(root, identity.Substring(0, 24));
        RequireOrdinaryPath(destination);
        token.ThrowIfCancellationRequested();
        if (Directory.Exists(destination) && Verify(destination, files, token))
        {
            report?.Invoke(CacheEvent.ExistingVerified, files.Count);
            progress(100);
            return Path.Combine(destination, RelativeFile(executable));
        }

        string stage = Path.Combine(root, ".install-" + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(stage) || File.Exists(stage)) throw new IOException("无法创建临时目录。");
        report?.Invoke(CacheEvent.Extract, files.Count);
        Directory.CreateDirectory(stage);
        try
        {
            long written = 0;
            var buffer = new byte[128 * 1024];
            foreach (var file in files)
            {
                token.ThrowIfCancellationRequested();
                string path = Path.Combine(stage, file.Relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var source = file.Entry.Open();
                using var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                long count = 0;
                int n;
                while ((n = source.Read(buffer, 0, buffer.Length)) != 0)
                {
                    token.ThrowIfCancellationRequested();
                    count += n;
                    if (count > file.Entry.Length) throw new InvalidDataException("文件长度校验失败。");
                    target.Write(buffer, 0, n);
                    written += n;
                }
                if (count != file.Entry.Length) throw new InvalidDataException("安装包中的文件被截断。");
                progress((int)(written * 80 / Math.Max(1, size)));
            }
            report?.Invoke(CacheEvent.Verify, files.Count);
            if (!Verify(stage, files, token)) throw new InvalidDataException("写入校验失败，请重新下载或检查可用空间。");
            token.ThrowIfCancellationRequested();
            progress(95);
            // A damaged installation may contain local additions. Keep it available for recovery.
            report?.Invoke(CacheEvent.Commit, 0);
            string? backup = null;
            if (Directory.Exists(destination))
            {
                backup = destination + ".replaced-" + Guid.NewGuid().ToString("N");
                Directory.Move(destination, backup);
            }
            try { Directory.Move(stage, destination); }
            catch
            {
                if (backup != null && !Directory.Exists(destination)) Directory.Move(backup, destination);
                throw;
            }
            report?.Invoke(CacheEvent.Complete, files.Count);
            progress(100);
            return Path.Combine(destination, RelativeFile(executable));
        }
        finally
        {
            if (Directory.Exists(stage) && Directory.GetParent(stage)?.FullName == new DirectoryInfo(root).FullName)
                Directory.Delete(stage, true);
        }
    }

    private static bool Verify(string root, List<(ZipArchiveEntry Entry, string Relative)> files, CancellationToken token)
    {
        var queue = new Queue<DirectoryInfo>();
        queue.Enqueue(new DirectoryInfo(root));
        int count = 0;
        while (queue.Count > 0)
        {
            foreach (var file in queue.Dequeue().EnumerateFileSystemInfos())
            {
                if ((file.Attributes & FileAttributes.ReparsePoint) != 0) return false;
                if (file is DirectoryInfo child) queue.Enqueue(child); else count++;
            }
        }
        if (count != files.Count) return false;
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(root, file.Relative);
            if (!File.Exists(path) || new FileInfo(path).Length != file.Entry.Length) return false;
            using var actual = File.OpenRead(path);
            using var original = file.Entry.Open();
            if (!string.Equals(Hash(actual), Hash(original), StringComparison.Ordinal)) return false;
        }
        return true;
    }
}
