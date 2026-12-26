using System.IO.Compression;
using System.Text;
using SoloStone.ClientSetup;

internal static class PortableChecks
{
    private const string Main = "FreeHearthstone.exe";
    private const string Sites = "FreeHearthstone.servers.json";
    private const string Body = "MZ fake program, never executed";

    private static byte[] Package(string? extra = null, string? skip = null, bool link = false, string main = Body)
    {
        var files = new Dictionary<string, string>
        {
            [Main] = main, [Sites] = "[]", ["fh.exe"] = "MZ",
            ["licenses/LICENSE"] = "terms", ["licenses/NOTICE"] = "notice",
            ["licenses/LICENSE-ADDITIONAL-PERMISSION.md"] = "permission",
            ["examples/01-example.json"] = "{}", ["00-玩家完整指引.md"] = "guide"
        };
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var item in files.Where(p => p.Key != skip))
            {
                var entry = zip.CreateEntry(item.Key);
                if (link && item.Key == Sites) entry.ExternalAttributes = unchecked((int)0xa0000000);
                using var writer = entry.Open();
                writer.Write(Encoding.UTF8.GetBytes(item.Value));
            }
            if (extra != null) zip.CreateEntry(extra);
        }
        return bytes.ToArray();
    }

    private static string Prepare(string home, byte[] bytes, string? digest = null)
    {
        using var zip = new MemoryStream(bytes);
        return BundleInstall.PreparePortable(zip, digest ?? BundleInstall.Hash(zip), home);
    }

    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Unexpected portable package state.");
    }

    internal static void Run()
    {
        var temp = Directory.CreateTempSubdirectory("fh-single-");
        try
        {
            string home = Path.Combine(temp.FullName, "玩家 A");
            byte[] original = Package();
            void Reject(byte[] bytes, string? digest = null)
            {
                try { Prepare(home, bytes, digest); }
                catch (InvalidDataException) { Check(!Directory.Exists(home)); return; }
                throw new InvalidOperationException("Invalid portable artifact was accepted.");
            }
            Reject(original, new string('0', 64));
            Reject(Package(skip: Sites));
            Reject(Package(skip: Main));
            Reject(Package(skip: "licenses/NOTICE"));
            Reject(Package(main: "not a program"));
            Reject(Package(link: true));
            foreach (string extra in new[] { "../escape", "licenses/../bad.txt", "aux.txt", "FREEHEARTHSTONE.EXE",
                "licenses/NOTICE", "fh.exe.config", "extra.dll", "settings.json", "examples/nested/test.json" })
                Reject(Package(extra));
            Directory.CreateDirectory(home);
            string prefs = Path.Combine(home, "preferences.v1.json");
            File.WriteAllText(prefs, "unchanged");
            string[] starts = Task.WhenAll(Enumerable.Range(0, 3)
                .Select(_ => Task.Run(() => Prepare(home, original)))).GetAwaiter().GetResult();
            string exe = starts[0], root = Path.GetDirectoryName(exe)!;
            Check(starts.All(path => path == exe) && File.ReadAllText(exe) == Body &&
                Path.GetDirectoryName(root) == Path.Combine(home, "Portable"));
            DateTime stamp = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(exe, stamp);
            Check(Prepare(home, original) == exe && File.GetLastWriteTimeUtc(exe) == stamp);
            File.WriteAllText(exe, new string('x', Body.Length));
            Check(Prepare(home, original) == exe && File.ReadAllText(exe) == Body);
            File.WriteAllText(Path.Combine(root, Sites), "{}");
            Check(Prepare(home, original) == exe && File.ReadAllText(Path.Combine(root, Sites)) == "[]");
            File.WriteAllText(Path.Combine(root, "extra.txt"), "preserve");
            Check(Prepare(home, original) == exe && !File.Exists(Path.Combine(root, "extra.txt")));
            Check(Directory.EnumerateDirectories(Path.GetDirectoryName(root)!, "*.replaced-*")
                .Any(path => File.Exists(Path.Combine(path, "extra.txt"))));
            Check(Prepare(home, Package(main: "MZ second version")) != exe && File.ReadAllText(exe) == Body);
            Check(File.ReadAllText(prefs) == "unchanged" && Directory.GetFileSystemEntries(home).Length == 2);
            Console.WriteLine("PASS portable ZIP allowlist, isolated cache, concurrent start, reuse, repair and preservation");
        }
        finally { temp.Delete(true); }
    }
}
