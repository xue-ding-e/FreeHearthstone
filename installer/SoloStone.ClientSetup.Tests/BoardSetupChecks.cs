using System.IO.Compression;
using System.Security.AccessControl;
using System.Security.Principal;
using SoloStone.ClientSetup;
using SoloStone.Diagnostics;

internal static class BoardSetupChecks
{
    private static void Ensure(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException(problem);
    }

    private static void DeniedFile(string path, Action check)
    {
        if (!OperatingSystem.IsWindows()) return;
        var f = new FileInfo(path);
        var during = f.GetAccessControl(AccessControlSections.Access);
        using var who = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(who.User!,
            FileSystemRights.ReadData | FileSystemRights.WriteData, AccessControlType.Deny);
        during.AddAccessRule(deny);
        try { f.SetAccessControl(during); check(); }
        finally { during.RemoveAccessRuleSpecific(deny); f.SetAccessControl(during); }
    }

    internal static void Run(string parent, Stream player)
    {
        var root = Path.Combine(parent, "测试用户 空格", "Local");
        var temp = Path.Combine(parent, "Temp");
        var log = new BoardLog(root, temp, false);
        var prep = new BoardPrep(root, log);
        string primary = Path.Combine(root, "SoloStoneClients", "Player");
        string alternate = Path.Combine(root, "SoloStoneBoard", "Packages", "Player");
        string old = Path.Combine(primary, ".install.lock");
        Directory.CreateDirectory(primary);
        File.WriteAllText(old, "do not replace");
        string Install()
        {
            player.Position = 0;
            return prep.Unpack(player, false, _ => { }, default);
        }
        File.SetAttributes(old, FileAttributes.ReadOnly);
        try
        {
            string cached = Install();
            Ensure(prep.ReadOnlyLock && !prep.AlternateUsed && cached.StartsWith(primary) &&
                Install() == cached && File.ReadAllText(old) == "do not replace" &&
                (File.GetAttributes(old) & FileAttributes.ReadOnly) != 0, "readonly cache lock overwritten");
        }
        finally { File.SetAttributes(old, FileAttributes.Normal); }
        Console.WriteLine("PASS existing read-only lock, non-ASCII user path, cache verification and reuse");

        using (var held = File.Open(old, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            using var stop = new CancellationTokenSource(95);
            try { prep.CheckCache(false, stop.Token); throw new Exception("lost concurrent installer"); }
            catch (OperationCanceledException) { }
            if (OperatingSystem.IsWindows())
            {
                try { Install(); throw new Exception("in-use cache bypassed"); }
                catch (BundleInstall.CacheBusyException e)
                { Ensure(BoardPrep.Describe(prep.Stage, e).Code == 211, "wrong busy guidance"); }
            }
            Ensure(!Directory.Exists(alternate), "busy cache fell through to a different install");
        }
        Console.WriteLine("PASS lock contention remains exclusive, bounded retry and cancellation");

        if (OperatingSystem.IsWindows())
        {
            DeniedFile(old, () =>
            {
                string other = Install();
                Ensure(prep.AlternateUsed && other.StartsWith(alternate) && File.Exists(other) &&
                    log.Summary().Contains("AccessDenied") && other == Install(), "access denied fallback");
            });
            Ensure(File.ReadAllText(old) == "do not replace", "legacy lock changed");
            Console.WriteLine("PASS Windows ACL denial falls back to a separate verified player cache");
        }

        var sandboxRoot = Path.Combine(root, "SoloStoneClients", "Sandbox");
        var conflict = Path.Combine(sandboxRoot, ".install.lock");
        Directory.CreateDirectory(conflict);
        using var zip = new MemoryStream();
        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, true))
            foreach (var file in new[] { "SoloStone.exe", "LICENSE", "NOTICE", "payload.json", "release.json" })
            {
                using var w = new StreamWriter(archive.CreateEntry("app/" + file).Open());
                w.Write("test payload");
            }
        string Sandbox()
        {
            zip.Position = 0;
            return prep.Unpack(zip, true, _ => { }, default);
        }
        prep.CheckCache(true, default);
        string alternateSandbox = Path.Combine(root, "SoloStoneBoard", "Packages", "Sandbox");
        var app = Sandbox();
        Ensure(Directory.Exists(conflict) && app.StartsWith(alternateSandbox) && File.Exists(app)
            && Sandbox() == app && log.Summary().Contains("LockDirectory") &&
            !Directory.GetFiles(alternateSandbox, "write-*.tmp").Any(), "directory conflict not isolated");
        DeniedFile(Path.Combine(alternateSandbox, "install.guard"), () =>
        {
            try { Sandbox(); throw new Exception("ignored denied fallback"); }
            catch (UnauthorizedAccessException e)
            {
                Ensure(BoardPrep.Describe(prep.Stage, e).Code == 210 && File.Exists(app),
                    "incorrect fallback error or destroyed known-good files");
            }
        });
        Console.WriteLine("PASS sandbox directory conflict, persistent fallback and dual denial");

        var src = Path.Combine(parent, "baoxue", "Hearthstone");
        var sub = Path.Combine(src, "Hearthstone_Data");
        Directory.CreateDirectory(sub);
        string exe = Path.Combine(src, "Hearthstone.exe");
        File.WriteAllText(exe, "fixture");
        string wrapper = Path.Combine(src, "Hearthstone Beta Launcher.exe");
        File.WriteAllText(wrapper, "shortcut target fixture");
        foreach (var choice in new[] { src, exe, sub, wrapper, Path.GetDirectoryName(src)!, "\"" + src + "\"" })
            Ensure(BoardPrep.ResolveSource(choice) == src, "folder normalization");
        try { prep.CheckSource(temp, default); throw new Exception("bad path accepted"); }
        catch (IOException ex) { Ensure(BoardPrep.Describe(prep.Stage, ex).Code == 201, "bad source error"); }
        var child = new BoardLog(root, temp, true, log.Session);
        Ensure(child.Location == log.Location && log.Location != null, "companion log session mismatch");
        string sentinel = "not-for-a-log:" + Guid.NewGuid().ToString("N");
        child.Record(BoardEvent.ConnectFailed, error: new UnauthorizedAccessException(sentinel + root));
        string content = File.ReadAllText(log.Location!);
        Ensure(content.Contains("SETUP LauncherOpened") && content.Contains("PLAYER PlayerOpened") &&
            content.Contains("hr=0x80070005") && content.Contains("win32=5") && !content.Contains(sentinel)
            && !content.Contains(root) && !content.Contains("测试用户"), "diagnostic data leaked or lost");
        var badParent = Path.Combine(parent, "denied-logs");
        File.WriteAllText(badParent, "unrelated");
        var fallback = new BoardLog(badParent, temp, false);
        var memory = new BoardLog(badParent, badParent, false);
        Ensure(fallback.Location!.StartsWith(temp) && memory.Location == null &&
            memory.Summary().Contains("LauncherOpened"), "no log fallback");
        Ensure(new BoardLog(root, temp, true, "../not-a-session").Session != "../not-a-session" &&
            File.ReadAllText(badParent) == "unrelated", "foreign path admitted");
        Console.WriteLine("PASS directory selection, shared log, no exception text or user paths, temp and memory fallback");
        Ensure(BoardPrep.IsUpdateAgent(@"C:\ProgramData\Battle.net\Agent\Agent.9922\Agent.exe") &&
            !BoardPrep.IsUpdateAgent(@"D:\Utilities\Agent.exe") && !BoardPrep.IsUpdateAgent(null),
            "agent must only match the updater");
        Ensure(BoardPaths.IsAscii(BoardPaths.FolderName("test-account")) && !BoardPaths.IsAscii(@"C:\Users\示例") &&
            BoardPaths.FolderName("test-account") != BoardPaths.FolderName("other-account"), "ASCII profile mapping");
        Console.WriteLine("PASS official launcher selection, path encoding and Battle.net updater distinction");
        string worker = Environment.ProcessPath ?? throw new InvalidOperationException();
        foreach (var refresh in new[]{false, true})
        {
            var request = BoardCopyWorker.Request(worker, src, refresh);
            Ensure(request.CreateNoWindow && !request.UseShellExecute && request.RedirectStandardOutput &&
                request.RedirectStandardError && request.Arguments.Contains("--quiet", StringComparison.Ordinal) &&
                request.Arguments.Contains("--board-ascii", StringComparison.Ordinal) &&
                request.Arguments.Contains("--source") != refresh, "setup must not require a modal window");
            if (Path.GetFileNameWithoutExtension(worker) == "dotnet")
                request.Arguments = "\"" + typeof(BoardSetupChecks).Assembly.Location + "\" ";
            else request.Arguments = "";
            int expectedExit = refresh ? 5 : 0;
            request.Arguments += "--copy-fixture " + expectedExit;
            var events = new List<(int,int)>();
            int failure = 0;
            int exit = BoardCopyWorker.Run(request,(step,percent)=>events.Add((step,percent)), code=>failure=code);
            Ensure(exit == expectedExit && failure == (refresh ? 251 : 0) && events.SequenceEqual(new[]{(0,0),(2,50),(2,100),(5,0)}),
                "worker did not complete or lost exit status/progress");
        }
        Ensure(BoardCopyWorker.ParseError("BOARD_COPY_ERROR|215|80070070",out int code,out int hr) &&
            code == 215 && hr == unchecked((int)0x80070070) && !BoardCopyWorker.ParseError("BOARD_COPY_ERROR|999|80070070",out _,out _) &&
            !BoardCopyWorker.ParseError("BOARD_COPY_ERROR|251|80070005|user",out _,out _) &&
            !BoardCopyWorker.ParseError("arbitrary failure text",out _,out _), "worker diagnostics must be numeric and known");
        Ensure(!BoardCopyWorker.Parse("BOARD_COPY|9|0|1",out _,out _) &&
            !BoardCopyWorker.Parse("BOARD_COPY|2|50|0",out _,out _) &&
            !BoardCopyWorker.Parse("user text",out _,out _), "untrusted progress was accepted");
        Console.WriteLine("PASS headless copy and refresh, automatic return, both pipes drained, error code propagated");
    }
}
