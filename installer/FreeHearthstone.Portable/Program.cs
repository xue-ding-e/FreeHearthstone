using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using SoloStone.ClientSetup;

namespace FreeHearthstone.Portable;

internal static class Program
{
    private static string Prepare(string home)
    {
        var assembly = typeof(Program).Assembly;
        string digest = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(item => item.Key == "PackageSha256").Value!.ToLowerInvariant();
        using var zip = assembly.GetManifestResourceStream("FreeHearthstone.Package.zip")
            ?? throw new InvalidDataException();
        // Backfilling an existing release can use its original signed ZIP receipt. Fresh
        // candidates are built before the publisher signs the update channel.
        using var receipt = assembly.GetManifestResourceStream("FreeHearthstone.Receipt");
        if (receipt != null)
        {
            if (receipt.Length > 2048) throw new InvalidDataException();
            using var input = new BinaryReader(receipt);
            var release = SignedUpdates.Verify(input.ReadBytes((int)receipt.Length));
            if (release.Tag != ReleaseNotice.Current || release.Size != zip.Length || release.Digest != digest)
                throw new InvalidDataException();
        }
        return BundleInstall.PreparePortable(zip, digest, home);
    }

    private static Process Start(string exe, bool test) =>
        Process.Start(new ProcessStartInfo(exe, test ? "--self-test" : "")
        {
            WorkingDirectory = Path.GetDirectoryName(exe)!,
            UseShellExecute = false
        }) ?? throw new IOException();

    // Exercise the actual cache and process handoff without using player settings or a game.
    private static int SelfTest()
    {
        string home = Path.Combine(Path.GetTempPath(), "fh-portable-" + Guid.NewGuid().ToString("N"));
        BundleInstall.RequireOrdinaryPath(home);
        if (Directory.Exists(home) || File.Exists(home)) return 1;
        Directory.CreateDirectory(home);
        try
        {
            string exe = Prepare(home);
            var tag = Assembly.ReflectionOnlyLoad(File.ReadAllBytes(exe)).GetCustomAttributesData()
                .Single(a => a.AttributeType == typeof(AssemblyMetadataAttribute) &&
                    (string?)a.ConstructorArguments[0].Value == "ProgramTag");
            if ((string?)tag.ConstructorArguments[1].Value != ReleaseNotice.Current) return 2;
            using var child = Start(exe, true);
            child.WaitForExit();
            return child.ExitCode;
        }
        finally
        {
            BundleInstall.RequireOrdinaryPath(home);
            Directory.Delete(home, true);
        }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        bool test = args.Length == 1 && args[0] == "--self-test";
        if (!test && args.Length != 0) return 64;
        try
        {
            if (test) return SelfTest();
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local)) throw new IOException();
            // A second double-click during a slow first unpack should not contend for the
            // file lock. Once started, the platform handles its own single-instance policy.
            using var launch = new Mutex(false, @"Local\FreeHearthstone.Portable." + ReleaseNotice.Current);
            try { if (!launch.WaitOne(0)) return 0; }
            catch (AbandonedMutexException) { }
            try
            {
                string exe = Prepare(Path.Combine(local, "FreeHearthstone"));
                using var child = Start(exe, false);
                return 0;
            }
            finally { launch.ReleaseMutex(); }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (!test)
                MessageBox.Show(error is InvalidDataException
                    ? "单文件免安装版未通过校验。请从发布页重新下载 FreeHearthstone-Portable.exe。"
                    : @"无法启动平台。请检查磁盘空间和 %LOCALAPPDATA%\FreeHearthstone\Portable 的写入权限，或改用完整 ZIP 版。",
                    "FreeHearthstone · 免安装版", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
