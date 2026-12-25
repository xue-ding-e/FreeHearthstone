#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone.Diagnostics;

// One fixed, private Windows location per account. No caller-supplied directory, symlink,
// redefinition of LOCALAPPDATA, or rewrite of an earlier installation's marker is accepted.
internal static class BoardPaths
{
    internal const string Flag = "--board-ascii";
    internal const string LocationVariable = "HOU_LINKED_BOARD_ASCII";
    internal static bool IsAscii(string path) => !string.IsNullOrWhiteSpace(path) && path.All(c => c >= 32 && c <= 126);

    internal static string FolderName(string sid)
    {
        using var hasher = SHA256.Create();
        var bytes = hasher.ComputeHash(Encoding.UTF8.GetBytes("SoloStone/Board/1/" + sid));
        return "SoloStoneBoard-" + BitConverter.ToString(bytes, 0, 10).Replace("-", "").ToLowerInvariant();
    }

    internal static string Parent
    {
        get
        {
            if (Path.DirectorySeparatorChar != '\\') throw new PlatformNotSupportedException();
            using var account = WindowsIdentity.GetCurrent();
            var user = account.User ?? throw new InvalidOperationException("Unable to identify the Windows user.");
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (!IsAscii(common) || common.Length < 3 || !Path.IsPathRooted(common) || common[1] != ':' ||
                new DriveInfo(Path.GetPathRoot(common)!).DriveType != DriveType.Fixed)
                throw new InvalidOperationException("A local, ASCII system data folder is required.");
            return Path.Combine(common, FolderName(user.Value));
        }
    }

    internal static string Root => Path.Combine(Parent, "SoloStoneMods");

    internal static void Check(bool create)
    {
        if (Path.DirectorySeparatorChar != '\\') throw new PlatformNotSupportedException();
        string path = Parent;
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
        CheckParents(Root);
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

    private static void CheckParents(string path)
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
