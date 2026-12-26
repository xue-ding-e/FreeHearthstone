using System;
using System.IO;
using System.Runtime.InteropServices;

namespace SoloStone.ClientSetup;

internal static class InstallerLinks
{
    internal static void Create(string exe, string title, string arguments, string owner)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("无法创建快捷方式。");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            foreach (var special in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs })
            {
                string parent = Environment.GetFolderPath(special);
                if (string.IsNullOrEmpty(parent)) continue;
                Directory.CreateDirectory(parent);
                string name = Path.Combine(parent, title + ".lnk");
                dynamic link = shell.CreateShortcut(name);
                try
                {
                    if (File.Exists(name) && !((string)link.TargetPath).StartsWith(owner + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                        throw new IOException("同名快捷方式属于其他程序，已保留。");
                    link.TargetPath = exe;
                    link.Arguments = arguments;
                    link.WorkingDirectory = Path.GetDirectoryName(exe);
                    link.IconLocation = exe + ",0";
                    link.Description = title;
                    link.Save();
                }
                finally { Marshal.FinalReleaseComObject(link); }
            }
        }
        finally { Marshal.FinalReleaseComObject(shell); }
    }
}
