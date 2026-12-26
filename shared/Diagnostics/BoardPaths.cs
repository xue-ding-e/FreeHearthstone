#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone.Diagnostics;

// One fixed, private Windows location per account. The default base is the machine's common data
// folder. Before the first copy the player may choose another existing local NTFS folder; the
// per-account SoloStoneBoard-<hash> directory, the SoloStoneMods root and the private ACL rules
// stay identical wherever it lives. No preference, caller-supplied directory, symlink or
// redefinition of LOCALAPPDATA can redirect an existing copy.
internal static class BoardPaths
{
    internal const string Flag = "--board-ascii";
    internal const string LocationVariable = "HOU_LINKED_BOARD_ASCII";
    internal const string PreferenceFolder = "FreeHearthstone";
    internal const string PreferenceName = "board-copy.v1";
    private const int MaximumPreferenceBytes = 1024;

    internal static bool IsAscii(string path) => !string.IsNullOrWhiteSpace(path) && path.All(c => c >= 32 && c <= 126);

    internal static string FolderName(string sid)
    {
        using var hasher = SHA256.Create();
        var bytes = hasher.ComputeHash(Encoding.UTF8.GetBytes("SoloStone/Board/1/" + sid));
        return "SoloStoneBoard-" + BitConverter.ToString(bytes, 0, 10).Replace("-", "").ToLowerInvariant();
    }

    private static string CurrentSid()
    {
        using var account = WindowsIdentity.GetCurrent();
        return (account.User ?? throw new InvalidOperationException("Unable to identify the Windows user.")).Value;
    }

    // The machine-wide default base. Invalid system folders still fail with the original error.
    internal static string DefaultBase
    {
        get
        {
            if (Path.DirectorySeparatorChar != '\\') throw new PlatformNotSupportedException();
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (!IsAscii(common) || common.Length < 3 || !Path.IsPathRooted(common) || common[1] != ':' ||
                new DriveInfo(Path.GetPathRoot(common)!).DriveType != DriveType.Fixed)
                throw new InvalidOperationException("A local, ASCII system data folder is required.");
            return NormalizeBase(common);
        }
    }

    // The player's local application folder. It only stores this machine's copy-location preference.
    internal static string Home
    {
        get
        {
            try
            {
                return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolderOption.DoNotVerify);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { return ""; }
        }
    }

    internal static string PreferencePath(string home) => Path.Combine(home, PreferenceFolder, PreferenceName);

    internal static string ParentAt(string @base) => Path.Combine(@base, FolderName(CurrentSid()));
    internal static string RootAt(string @base) => Path.Combine(ParentAt(@base), "SoloStoneMods");
    internal static bool HasCopy(string @base) => File.Exists(Path.Combine(RootAt(@base), "install.json"));

    // Resolve the preferred base, protecting an existing copy in the default location:
    // a prepared preferred copy wins; otherwise a prepared default copy wins; otherwise use the
    // preference. No saved preference means the default base. When the preferred base is
    // temporarily unavailable (for example its drive is not connected), only an existing default
    // copy is reused; otherwise the preference is kept so preparation reports the missing
    // location instead of silently creating a new copy on the default drive.
    internal static string ResolveBase(string home, string defaultBase)
    {
        string? preferred = ReadBase(home);
        if (preferred == null) return defaultBase;
        if (BaseProblem(preferred) == null)
        {
            if (HasCopy(preferred)) return preferred;
            if (!SameBase(preferred, defaultBase) && HasCopy(defaultBase)) return defaultBase;
            return preferred;
        }
        if (!SameBase(preferred, defaultBase) && HasCopy(defaultBase)) return defaultBase;
        return preferred;
    }

    internal static string Base => ResolveBase(Home, DefaultBase);
    internal static bool Custom => !SameBase(Base, DefaultBase);
    internal static string Parent => ParentAt(Base);
    internal static string Root => RootAt(Base);

    internal static bool SameBase(string left, string right) =>
        string.Equals(left.TrimEnd('\\'), right.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    // The preference is a runtime-local file, not a backup, save, log or installation marker.
    // It holds exactly one ASCII absolute path (with an optional trailing newline).
    internal static string? ReadBase(string home)
    {
        if (string.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home)) return null;
        try
        {
            string path = PreferencePath(home);
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > MaximumPreferenceBytes ||
                (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) return null;
            string text = File.ReadAllText(path, new UTF8Encoding(false, true));
            if (text.EndsWith("\r\n", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 2);
            else if (text.EndsWith("\n", StringComparison.Ordinal) || text.EndsWith("\r", StringComparison.Ordinal))
                text = text.Substring(0, text.Length - 1);
            if (text.Length == 0 || text.IndexOf('\r') >= 0 || text.IndexOf('\n') >= 0) return null;
            return TryNormalizeBase(text, out string normalized) ? normalized : null;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
            e is NotSupportedException || e is System.Security.SecurityException) { return null; }
    }

    // Characters the launcher's firewall/command path rules cannot carry. Keep Base, Root and
    // the client copy free of them so a chosen location never passes here and fails in the worker.
    private static readonly char[] UnsafePathCharacters = { '&', '|', '<', '>', '^', '%', '"', '*', '?' };

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint QueryDosDevice(string name, StringBuilder target, int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetDriveType(string root);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string mount, StringBuilder volume, int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumePathNamesForVolumeName(string volume, [Out] char[] paths, uint size, out uint required);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetLongPathNameW")]
    private static extern uint GetLongPathName(string shortPath, StringBuilder longPath, int size);

    // The launcher's path canonicalisation rejects SUBST, mapped drives and DOS-device aliases
    // before a copy is created. Apply the same physical-volume rule when a base is chosen.
    private static bool LocalVolume(string root)
    {
        string drive = root.Substring(0, 2);
        var target = new StringBuilder(32768);
        if (QueryDosDevice(drive, target, target.Capacity) == 0) return false;
        var volume = new StringBuilder(128);
        var mounts = new char[32768];
        bool registered = GetVolumeNameForVolumeMountPoint(drive + "\\", volume, volume.Capacity) &&
            GetVolumePathNamesForVolumeName(volume.ToString(), mounts, (uint)mounts.Length, out _) &&
            new string(mounts).Split('\0').Any(mount => string.Equals(mount, drive + "\\", StringComparison.OrdinalIgnoreCase));
        const string prefix = @"\Device\HarddiskVolume";
        string resolved = target.ToString();
        return GetDriveType(drive + "\\") == 3 && registered &&
            resolved.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && resolved.Length > prefix.Length &&
            resolved.Substring(prefix.Length).All(char.IsDigit);
    }

    // The launcher expands 8.3 short names (a path containing '~') before comparing roots and
    // installation records. Store the same long spelling so both processes resolve one Root.
    private static string LongPath(string path)
    {
        if (Path.DirectorySeparatorChar != '\\' || path.IndexOf('~') < 0) return path;
        var buffer = new StringBuilder(32768);
        uint length = GetLongPathName(path, buffer, buffer.Capacity);
        return length > 0 && length < buffer.Capacity ? buffer.ToString() : path;
    }

    // Null when the folder can be used as a copy base, otherwise the player-facing reason.
    // Base must already exist, be pure ASCII, on a local fixed NTFS disk, not a UNC or reparse
    // path, and contain no control characters. A drive root such as D:\ is allowed. Spaces are
    // allowed, but a path segment may not end in a dot or space and the path may not contain
    // characters the launcher's firewall/command layer refuses (& | < > ^ % " * ?).
    internal static string? BaseProblem(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "请选择独立副本的存放位置。";
        string raw = path!;
        if (raw.Any(char.IsControl)) return "副本位置不能包含控制字符。";
        if (!IsAscii(raw)) return "副本位置必须使用纯英文（ASCII）路径，请换一个不含中文或特殊字符的文件夹。";
        if (raw.StartsWith(@"\\", StringComparison.Ordinal) || raw.StartsWith("//", StringComparison.Ordinal))
            return "副本位置不能是网络共享（UNC）路径，请选择本机固定磁盘上的文件夹。";
        string slashed = raw.Replace('/', '\\');
        if (slashed.IndexOfAny(UnsafePathCharacters) >= 0)
            return "副本位置不能包含 & | < > ^ % \" * ? 等特殊字符，请换一个普通英文文件夹。";
        foreach (string part in slashed.Split('\\'))
            if (part.Length != 0 && (part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)))
                return "文件夹名称不能以点或空格结尾，请换一个普通英文文件夹。";
        if (!TryNormalizeBase(raw.Trim(), out string normalized))
            return "请选择本机磁盘上的完整绝对路径，例如 D:\\Games 或 D:\\。";
        try
        {
            string driveRoot = Path.GetPathRoot(normalized)!;
            var drive = new DriveInfo(driveRoot);
            if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                return "副本位置当前不可用或不是本机固定磁盘。请确认磁盘已连接；网络共享、U 盘和光驱不能用作副本位置。";
            if (!string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
                return "副本位置所在磁盘必须是 NTFS 格式。";
            if (Path.DirectorySeparatorChar == '\\' && !LocalVolume(driveRoot))
                return "副本位置必须位于本机物理磁盘，不能使用 SUBST、映射的驱动器或设备别名。";
            if (!Directory.Exists(normalized))
                return "所选副本位置不存在，请先创建文件夹或选择已存在的目录。";
            var attributes = File.GetAttributes(normalized);
            if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                return "副本位置不能是目录链接或重解析点，请选择普通文件夹。";
            CheckParents(normalized);
            return null;
        }
        catch (InvalidDataException)
        {
            return "副本位置或其上级目录是目录链接或重解析点，请选择普通文件夹。";
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
            e is ArgumentException || e is NotSupportedException || e is System.Security.SecurityException)
        {
            return "无法访问所选副本位置，请确认它位于本机固定 NTFS 磁盘且当前用户可读写。";
        }
    }

    // Validate and atomically persist a new preferred base. No game files are touched.
    internal static string SaveBase(string home, string path)
    {
        if (string.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home))
            throw new InvalidOperationException("Windows 未提供本机用户目录。");
        string? problem = BaseProblem(path);
        if (problem != null) throw new InvalidDataException(problem);
        if (!TryNormalizeBase(path, out string normalized))
            throw new InvalidDataException("请选择本机磁盘上的完整英文路径。");
        string directory = Path.Combine(home, PreferenceFolder);
        string target = PreferencePath(home);
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        Directory.CreateDirectory(directory);
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                writer.Write(normalized + "\n");
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(target)) File.Replace(temporary, target, null);
            else File.Move(temporary, target);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                try { File.Delete(temporary); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }
        return normalized;
    }

    // Choose a location before the first copy: validate, prove the private directory can be
    // created there with the unchanged ACL rules, then save the preference. Nothing is copied.
    internal static string ChooseBase(string home, string path)
    {
        if (string.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home))
            throw new InvalidOperationException("Windows 未提供本机用户目录。");
        string? problem = BaseProblem(path);
        if (problem != null) throw new InvalidDataException(problem);
        if (!TryNormalizeBase(path, out string normalized))
            throw new InvalidDataException("请选择本机磁盘上的完整英文路径。");
        try { CheckBase(normalized, true); }
        catch (Exception error) when (error is UnauthorizedAccessException || error is IOException || error is InvalidDataException)
        {
            throw new InvalidDataException("无法在该位置创建专属副本目录，请换一个当前用户可写的本机 NTFS 英文文件夹；不要改动系统目录权限。", error);
        }
        try { return SaveBase(home, normalized); }
        catch (Exception error) when (error is UnauthorizedAccessException || error is IOException)
        {
            throw new InvalidDataException("无法保存副本位置偏好，请检查本机用户目录是否可写。", error);
        }
    }

    internal static void ResetBase(string home)
    {
        if (string.IsNullOrWhiteSpace(home) || !Path.IsPathRooted(home)) return;
        try
        {
            var file = new FileInfo(PreferencePath(home));
            if (file.Exists && (file.Attributes & FileAttributes.Directory) == 0) file.Delete();
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    private static string NormalizeBase(string path) => TryNormalizeBase(path, out string normalized)
        ? normalized : throw new InvalidDataException("请使用本地 NTFS 数据目录。");

    private static bool TryNormalizeBase(string? value, out string normalized)
    {
        normalized = "";
        if (string.IsNullOrWhiteSpace(value)) return false;
        string text = value!.Trim();
        if (text.Length < 3 || !IsAscii(text) || text.Any(char.IsControl)) return false;
        if (text.StartsWith(@"\\", StringComparison.Ordinal) || text.StartsWith("//", StringComparison.Ordinal)) return false;
        if (text[1] != ':' || !((text[0] >= 'A' && text[0] <= 'Z') || (text[0] >= 'a' && text[0] <= 'z'))) return false;
        if (text.IndexOf('/') >= 0) text = text.Replace('/', '\\');
        if (text[2] != '\\') return false;
        try
        {
            string full = Path.GetFullPath(text);
            while (full.Length > 3 && full.EndsWith("\\", StringComparison.Ordinal))
                full = full.Substring(0, full.Length - 1);
            full = LongPath(full);
            if (full.Length < 3 || full[1] != ':' || full[2] != '\\' || full.IndexOf(':', 2) >= 0 ||
                full.IndexOfAny(UnsafePathCharacters) >= 0 || !IsAscii(full)) return false;
            foreach (string part in full.Substring(3).Split('\\'))
                if (part.EndsWith(".", StringComparison.Ordinal) || part.EndsWith(" ", StringComparison.Ordinal)) return false;
            normalized = full;
            return true;
        }
        catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is PathTooLongException ||
            e is System.Security.SecurityException) { return false; }
    }

    internal static void Check(bool create) => CheckBase(Base, create);

    internal static void CheckBase(string @base, bool create)
    {
        if (Path.DirectorySeparatorChar != '\\') throw new PlatformNotSupportedException();
        if (!TryNormalizeBase(@base, out string normalizedBase)) throw new InvalidDataException("请使用本地 NTFS 数据目录。");
        // Keep the write path on the same rules as the chooser: a tampered or stale preference
        // must not create directories on a link, SUBST/mapped drive or non-NTFS volume.
        string? problem = BaseProblem(normalizedBase);
        if (problem != null) throw new InvalidDataException(problem);
        string path = ParentAt(normalizedBase);
        var folder = new DirectoryInfo(path);
        if (!Directory.Exists(folder.Parent!.FullName) || new DriveInfo(Path.GetPathRoot(path)!).DriveFormat != "NTFS")
            throw new InvalidDataException("请使用本地 NTFS 数据目录。");
        CheckParents(path);
        using var account = WindowsIdentity.GetCurrent();
        var user = account.User ?? throw new InvalidOperationException("Missing Windows identity.");
        var principals = new[] { user, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) };
        if (!folder.Exists && create)
        {
            var policy = new DirectorySecurity();
            policy.SetAccessRuleProtection(true, false);
            policy.SetOwner(user);
            foreach (var sid in principals)
                policy.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                    AccessControlType.Allow));
#if NETFRAMEWORK
            Directory.CreateDirectory(path, policy);
#else
            FileSystemAclExtensions.Create(folder, policy);
#endif
            folder.Refresh();
        }
        CheckParents(RootAt(normalizedBase));
        if (!folder.Exists) throw new DirectoryNotFoundException();
#if NETFRAMEWORK
        var actual = folder.GetAccessControl();
#else
        var actual = FileSystemAclExtensions.GetAccessControl(folder);
#endif
        if (!user.Equals(actual.GetOwner(typeof(SecurityIdentifier))) || !actual.AreAccessRulesProtected ||
            actual.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .Any(r => r.AccessControlType == AccessControlType.Allow && !principals.Any(p => p.Equals(r.IdentityReference))))
            throw new UnauthorizedAccessException("The board data folder is not private to the current user.");
    }

    internal static void CheckParents(string path)
    {
        for (DirectoryInfo? d = new DirectoryInfo(path); d != null; d = d.Parent)
        {
            try
            {
                var flags = File.GetAttributes(d.FullName);
                if ((flags & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != FileAttributes.Directory)
                    throw new InvalidDataException("Unsupported installation path.");
            }
            catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { }
        }
    }
}
