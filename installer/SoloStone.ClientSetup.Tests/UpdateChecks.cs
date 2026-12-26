using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using SoloStone.ClientSetup;

internal static class UpdateChecks
{
    private static void Check(bool value, string problem)
    {
        if (!value) throw new InvalidDataException(problem);
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or ArgumentException or CryptographicException) { return; }
        throw new InvalidDataException("accepted invalid update input");
    }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            return reply(request, ct);
        }
    }
    private static SignedUpdates Release(byte[] zip, RSA rsa, string tag = "platform-v1.4.0-preview.6")
    {
        string body = "FreeHearthstone/windows-x64/1\n" + tag + "\n" + zip.Length + "\n" +
            Convert.ToHexStringLower(SHA256.HashData(zip)) + "\n";
        string row = body + Convert.ToBase64String(rsa.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) + "\n";
        return SignedUpdates.Verify(Encoding.ASCII.GetBytes(row), rsa.ExportParameters(false));
    }
    private static byte[] ZipOf(params (string Name, byte[] Data, int Attributes)[] entries)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            foreach (var (name, data, attributes) in entries)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.NoCompression);
                if (attributes != 0) entry.ExternalAttributes = attributes;
                using var stream = entry.Open();
                stream.Write(data, 0, data.Length);
            }
        }
        return memory.ToArray();
    }
    private static readonly byte[] Exe = Encoding.ASCII.GetBytes("MZ" + new string('e', 2200));
    private static readonly byte[] Readme = Encoding.UTF8.GetBytes("# FreeHearthstone release\n");
    private static byte[] GoodZip() => ZipOf(
        ("FreeHearthstone.exe", Exe, 0),
        ("fh.exe", Encoding.ASCII.GetBytes("MZ" + new string('f', 600)), 0),
        ("FreeHearthstone.servers.json", Encoding.ASCII.GetBytes("[]"), 0),
        ("docs/README.md", Readme, 0),
        ("docs/", Array.Empty<byte>(), 0));
    private static SignedUpdates WriteArchive(string home, SignedUpdates release, byte[] archive)
    {
        string path = UpdateInstall.ArchivePath(home, release.Display);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, archive);
        return release;
    }

    internal static async Task Run(string temp)
    {
        await Probes(temp);
        Prompt();
        Bundles(temp);
        PreviousPayload(temp);
        Staging(temp);
        Console.WriteLine("PASS gateway reachability probe: real /hs/play endpoint, HTTP/TLS/DNS/timeout classification and latency format");
        Console.WriteLine("PASS component update prompt wording: versions, preserved data, backup, and what declining does in both states");
        Console.WriteLine("PASS offline continuation checks the complete installed payload, classifies component changes and rejects incomplete receipts");
        Console.WriteLine("PASS automatic update staging: verified ZIP re-check, safe extraction, idempotent re-stage, tamper rejection, rollback copy, handoff and install modes");
    }

    private static async Task Probes(string temp)
    {
        var unauthorized = new Handler((request, _) =>
        {
            Check(request.Method == HttpMethod.Get && request.RequestUri!.AbsoluteUri == "https://hub.example/hs/play",
                "probe must GET https://<site>/hs/play: " + request.RequestUri);
            Check(request.Headers.Authorization == null && !request.Headers.Contains("X-Hou-Access"), "probe must not send credentials");
            Check(request.Headers.UserAgent.ToString().Contains("FreeHearthstone"), "probe user agent");
            var reply = new HttpResponseMessage(HttpStatusCode.Unauthorized);
            reply.Headers.Add("X-FreeHearthstone-Gateway", "1");
            return Task.FromResult(reply);
        });
        var (code, ms) = await SiteProbe.CheckAsync("https://hub.example/hs/play", unauthorized, TimeSpan.FromSeconds(2), default);
        Check(code == SiteProbe.Ok && ms >= 1 && unauthorized.Calls == 1, "401 means the gateway is up and wants a ticket");
        foreach (string content in new[] { "ok\n", "an unrelated login", new string('x', 2048) })
        {
            var legacy = new Handler((request, _) =>
            {
                Check(request.RequestUri!.Host == "play.example" && request.RequestUri.Port == 8443 &&
                    !request.Headers.Contains("Cookie") && request.Headers.Authorization == null, "no credentials in legacy probe");
                if (request.RequestUri.AbsolutePath == "/hs/play")
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                Check(request.RequestUri.AbsolutePath == "/hs/health", "check only the same gateway's health route");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });
            });
            var result = await SiteProbe.CheckAsync("play.example:8443", legacy);
            Check(result.Code == (content == "ok\n" ? SiteProbe.Ok : SiteProbe.Unconfirmed) && result.Ms > 0 &&
                legacy.Calls == 2, "a generic 401 or oversized response cannot establish gateway availability");
        }
        var port = new Handler((request, _) =>
        {
            Check(request.RequestUri!.AbsoluteUri == "https://alt.example:18443/hs/play", "custom port endpoint");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        var missing = await SiteProbe.CheckAsync("alt.example:18443", port, TimeSpan.FromSeconds(2), default);
        Check(missing.Code == SiteProbe.Missing && missing.Ms >= 1, "404 must not be reported as reachable");
        var slow = new Handler(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var timed = await SiteProbe.CheckAsync("hub.example", slow, TimeSpan.FromMilliseconds(80), default);
        Check(timed.Code == SiteProbe.Timeout && timed.Ms == -1, "a hanging endpoint must time out");
        var unused = new Handler((_, _) => throw new InvalidOperationException("invalid address contacted the network"));
        var invalid = await SiteProbe.CheckAsync("not a site", unused, TimeSpan.FromMilliseconds(100), default);
        Check(invalid.Code == SiteProbe.Error && unused.Calls == 0, "invalid preset address must not be contacted");
        foreach (var (status, expected) in new[] { (200, SiteProbe.Denied), (301, SiteProbe.Redirect), (302, SiteProbe.Redirect),
            (400, SiteProbe.WebSocket), (401, SiteProbe.Ok), (403, SiteProbe.Denied), (404, SiteProbe.Missing), (410, SiteProbe.Missing),
            (426, SiteProbe.WebSocket), (429, SiteProbe.Busy), (500, SiteProbe.Server), (503, SiteProbe.Server), (418, SiteProbe.Error) })
            Check(SiteProbe.Outcome(status) == expected, "HTTP " + status + " classified as " + SiteProbe.Outcome(status));
        Check(SiteProbe.Reachable(SiteProbe.Ok) && SiteProbe.Reachable(SiteProbe.WebSocket) && SiteProbe.Reachable(SiteProbe.Busy) &&
            !SiteProbe.Reachable(SiteProbe.Missing) && !SiteProbe.Reachable(SiteProbe.Redirect) && !SiteProbe.Reachable(SiteProbe.Server), "reachability classes");
        Check(SiteProbe.Classify(new SocketException((int)SocketError.HostNotFound)) == SiteProbe.Dns, "dns classification");
        Check(SiteProbe.Classify(new SocketException((int)SocketError.ConnectionRefused)) == SiteProbe.Refused, "refused classification");
        Check(SiteProbe.Classify(new WebException("x", null, WebExceptionStatus.TrustFailure, null)) == SiteProbe.Tls, "tls classification");
        Check(SiteProbe.Classify(new HttpRequestException("x", new WebException("x", null, WebExceptionStatus.Timeout, null))) == SiteProbe.Timeout, "wrapped timeout");
        Check(SiteProbe.Classify(new WebException("x", null, WebExceptionStatus.NameResolutionFailure, null)) == SiteProbe.Dns, "wrapped dns");
        Check(SiteProbe.Classify(new HttpRequestException(HttpRequestError.NameResolutionError, "x")) == SiteProbe.Dns, "modern dns hint");
        Check(SiteProbe.Classify(new HttpRequestException(HttpRequestError.ConnectionError, "x")) == SiteProbe.Refused, "modern refused hint");
        Check(SiteProbe.Classify(new HttpRequestException(HttpRequestError.SecureConnectionError, "x")) == SiteProbe.Tls, "modern tls hint");
        Check(SiteProbe.Classify(new InvalidOperationException("x")) == SiteProbe.Error, "unknown error");
        string encoded = SiteProbe.Encode(new[]
        {
            new KeyValuePair<string, (string, int)>("hub.example", (SiteProbe.Ok, 86)),
            new KeyValuePair<string, (string, int)>("old.example", (SiteProbe.Dns, -1))
        });
        Check(encoded == "hub.example|ok|86;old.example|dns|-1", "probe wire format: " + encoded);
        string summary = SiteProbe.Summary(new[] { ("hub.example", SiteProbe.Ok, 86), ("old.example", SiteProbe.Dns, -1) });
        Check(summary.Contains("1/2") && summary.Contains("hub.example 86 ms") && summary.Contains("old.example") && summary.Contains("无法解析域名"),
            "probe summary: " + summary);
        Check(SiteProbe.Summary(Array.Empty<(string, string, int)>()).Contains("没有"), "empty probe summary");
        Check(SiteProbe.Summary(new[] { ("a.example", SiteProbe.Busy, 320) }).Contains("1/1"), "busy gateway is still reachable");
    }

    private static void Prompt()
    {
        var keep = ComponentUpdate.Prompt("0.9.0-preview.16", "0.9.0-preview.17", false, true, "游戏插件（SoloStone.Plugin.dll）");
        Check(keep.Contains("0.9.0-preview.16") && keep.Contains("0.9.0-preview.17"), "prompt names both versions");
        Check(keep.Contains("SoloStone.Plugin.dll") && !keep.Contains("引擎") && keep.Contains("存档") && keep.Contains("原版游戏") &&
            keep.Contains("保持不变") && keep.Contains("backups") && keep.Contains("回退"), "only the actual change is advertised");
        Check(keep.Contains("沿用旧版离线玩") && !keep.Contains("不启动游戏"), "prompt explains continuing with old components");
        Check(keep.Contains("随启动器提供") && keep.Contains("无需单独下载"), "component source must be explained");
        Check(!keep.Contains('\t') && !keep.Contains('\n') && !keep.Contains('\r'), "prompt must be one transport line");
        string cancel = ComponentUpdate.Prompt("0.9.0-preview.16", "0.9.0-preview.17", false, false);
        Check(cancel.Contains("取消启动") && cancel.Contains("不启动游戏") && !cancel.Contains("沿用旧版离线玩"),
            "an unverified old payload never offers launch");
        string loader = ComponentUpdate.Prompt("0.9.0-preview.8", "0.9.0-preview.17", true, false);
        Check(loader.Contains("MonoMod.Utils.dll") && loader.Contains("中文路径兼容加载器"), "loader migration wording");
        Check(cancel.Contains("完整性或版本") && !cancel.Contains("联机"), "offline component verification failure must be clear");
        Check(ComponentUpdate.Prompt("old", "new", false, false, online: true).Contains("联机需要")
            && ComponentUpdate.Prompt("old", "new", false, false, workshop: true).Contains("工坊谜题需要"),
            "required component message explains the selected activity");
        string unknown = ComponentUpdate.Prompt("bad\nrow", "", false, true);
        Check(unknown.Contains("旧版本") && unknown.Contains("新版本") && !unknown.Contains('\n'), "bad metadata is never sent to the UI");
    }

    // Local release check. The prior runtime is kept outside both source
    // repositories and never executed or extracted over a real installation.
    private static void PreviousPayload(string temp)
    {
        string? path = Environment.GetEnvironmentVariable("FREE_TEST_PREVIOUS_PAYLOAD");
        if (string.IsNullOrEmpty(path)) return;
        using var zip = ZipFile.OpenRead(path);
        var dir = Directory.CreateDirectory(Path.Combine(temp, "previous-release")).FullName;
        var entry = zip.GetEntry("app/payload.json") ?? throw new InvalidDataException("missing manifest");
        Check(entry.Length <= 1048576, "manifest too large");
        using var file = new StreamReader(entry.Open(), Encoding.UTF8);
        File.WriteAllText(Path.Combine(dir, "install.json"), "{\"schema\":2,\"releaseVersion\":\"0.9.0-preview.18\",\"payload\":" + file.ReadToEnd() + "}");
        var info = InstalledCopyInfo.Read(dir) ?? throw new InvalidDataException("missing release receipt");
        Check(SoloStone.WindowsLoader.Reviewed(info.Release, info.Revision, info.Plugin, info.Engine, info.Files),
            "the reviewed previous release must be eligible for offline play");
        foreach (var pair in info.Files)
        {
            var component = zip.GetEntry("app/payload/" + pair.Key) ?? throw new InvalidDataException("missing component");
            var target = Path.Combine(dir, "client", pair.Key);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Check(component.Length is >= 0 and <= 512L * 1024 * 1024, "component too large");
            component.ExtractToFile(target);
        }
        Check(info.Intact(dir), "verified copy must survive offline upgrade deferral");
        File.AppendAllText(Path.Combine(dir, "client", "BepInEx", "plugins", "SoloStone.Plugin.dll"), "changed");
        Check(!info.Intact(dir), "modified old plugin must never run");
        Console.WriteLine("PASS previous payload, offline continuation and changed plugin rejection");
    }

    private static void Bundles(string temp)
    {
        const string pluginPath = "BepInEx/plugins/SoloStone.Plugin.dll";
        const string enginePath = "BepInEx/plugins/SabberStoneCore.dll";
        string revision = new('a', 40), plugin = new('b', 64), engine = new('c', 64);
        string baseDir = Path.Combine(temp, "installed-copy");
        Directory.CreateDirectory(baseDir);
        string Manifest(string a, string b) => System.Text.Json.JsonSerializer.Serialize(new
        {
            schema = 1, sourceRevision = revision, pluginSha256 = a, engineSha256 = b,
            files = new Dictionary<string,string> { [pluginPath] = a, [enginePath] = b }
        });
        var receipt = Path.Combine(baseDir, "install.json");
        File.WriteAllText(receipt, "{\"schema\":2,\"releaseVersion\":\"0.9.0-preview.16\",\"payload\":" + Manifest(plugin, engine) + "}");
        var installed = InstalledCopyInfo.Read(baseDir) ?? throw new Exception("missing installed receipt");
        Check(installed.Files.Count == 2 && installed.Plugin == plugin && installed.Engine == engine && installed.Revision == revision,
            "payload file map must be preserved");
        Check(!installed.Intact(baseDir), "release text cannot authorize an unreviewed payload");
        string fingerprint = SoloStone.WindowsLoader.Fingerprint(installed.Release, revision, plugin, engine, installed.Files);
        var reverse = installed.Files.Reverse().ToDictionary(x => x.Key, x => x.Value.ToUpperInvariant());
        Check(fingerprint.Length == 64 && fingerprint == SoloStone.WindowsLoader.Fingerprint(installed.Release, revision, plugin, engine, reverse),
            "payload receipt is independent of order and digest case");
        reverse[enginePath] = plugin;
        Check(fingerprint != SoloStone.WindowsLoader.Fingerprint(installed.Release, revision, plugin, engine, reverse),
            "receipt covers every file");
        var app = Path.Combine(baseDir, "SoloStone.exe");
        foreach (var (a,b,changed) in new[] { (plugin, engine, "组件版本记录"), (new string('1', 64), engine, "游戏插件"),
            (plugin, new string('2', 64), "规则引擎") })
        {
            File.WriteAllText(Path.Combine(baseDir, "payload.json"), Manifest(a,b));
            Check(installed.Changes(InstalledCopyInfo.Bundled(app), false).StartsWith(changed), "targeted change: " + changed);
        }
        File.WriteAllText(receipt, "{}");
        Check(InstalledCopyInfo.Read(baseDir) == null, "reject empty install receipt");
        File.Delete(receipt);
        Check(InstalledCopyInfo.Read(baseDir) == null, "reject missing install receipt");
    }

    private static void Staging(string temp)
    {
        using var rsa = RSA.Create(3072);
        string home = Path.Combine(temp, "update-home");
        byte[] good = GoodZip();
        var release = WriteArchive(home, Release(good, rsa), good);
        foreach (string mode in new[] { UpdateInstall.Portable, UpdateInstall.Installed })
        {
            string fresh = Path.Combine(temp, "signed-" + mode);
            using var embedded = new MemoryStream(good);
            string exe = UpdateInstall.InstallFirstRelease(fresh, release, mode, embedded);
            string cached = UpdateInstall.ArchivePath(fresh, release.Display);
            Check(UpdateInstall.VerifiedForStart(fresh, mode, release.Display, release)?.Executable == exe &&
                File.ReadAllBytes(cached).SequenceEqual(good), "first install remembers verified rollback input");
            Check(UpdateInstall.PreviousVersion(mode, fresh, "1.4.0-preview.7") == release.Display,
                "original version remains available after the first upgrade");
            Check(UpdateInstall.InstallFirstRelease(fresh, release, mode, embedded) == exe,
                "reopening the signed installer reuses the same package");
            File.WriteAllBytes(cached, Array.Empty<byte>());
            File.Delete(exe);
            Check(UpdateInstall.InstallFirstRelease(fresh, release, mode, embedded) == exe &&
                UpdateInstall.VerifiedForStart(fresh, mode, release.Display, release) != null,
                "reopening repairs truncated cache and missing application");
            var modifiedSeed = (byte[])good.Clone();
            modifiedSeed[^1] ^= 1;
            Reject(() => UpdateInstall.InstallFirstRelease(fresh, release, mode, new MemoryStream(modifiedSeed)));
            Check(UpdateInstall.VerifiedForStart(fresh, mode, release.Display, release) != null,
                "modified embedded ZIP cannot replace the working application");
            string unrelated = Path.Combine(temp, "foreign-" + mode);
            string occupied = UpdateInstall.VersionDirectory(mode, unrelated, release.Display);
            Directory.CreateDirectory(occupied);
            string keep = Path.Combine(occupied, "other.txt");
            File.WriteAllText(keep, "original");
            Reject(() => UpdateInstall.InstallFirstRelease(unrelated, release, mode, embedded));
            Check(File.ReadAllText(keep) == "original", "foreign directory retained");
        }
        Console.WriteLine("PASS first signed install: portable and installed, verified rollback, reuse, recovery, tamper and directory collision");
        Check(UpdateInstall.Display(release.Tag) == "1.4.0-preview.6", "display from signed tag");
        Check(UpdateInstall.SafeDisplay("1.4.0-preview.6") == "1.4.0-preview.6", "safe display");
        foreach (string bad in new[] { "", "../x", "a/b", "a\\b", "1.0.0..", "x y" }) Reject(() => UpdateInstall.SafeDisplay(bad));
        Reject(() => UpdateInstall.Display("platform-v../x"));
        Check(UpdateInstall.InstallRoot("portable", home) == Path.Combine(home, "Versions") &&
            UpdateInstall.InstallRoot("installed", home) == Path.Combine(home, "Programs", "FreeHearthstone") &&
            UpdateInstall.InstallRoot("", home) == UpdateInstall.InstallRoot("portable", home), "install roots");
        var staged = UpdateInstall.Stage(home, release, "portable", UpdateInstall.ArchivePath(home, release.Display));
        string target = UpdateInstall.VersionDirectory("portable", home, "1.4.0-preview.6");
        Check(staged.Directory == target && staged.Executable == Path.Combine(target, "FreeHearthstone.exe") &&
            staged.Tag == release.Tag && staged.Digest == release.Digest && staged.Size == good.Length &&
            staged.Mode == "portable" && staged.ExecutableSize == Exe.Length, "staged metadata");
        Check(File.Exists(staged.Executable) && File.ReadAllBytes(staged.Executable).SequenceEqual(Exe) &&
            File.Exists(Path.Combine(target, "docs", "README.md")) && File.Exists(Path.Combine(target, "fh.exe")) &&
            File.Exists(StatePath(home, "1.4.0-preview.6")), "extracted release tree and state marker");
        Check(!Directory.GetDirectories(UpdateInstall.InstallRoot("portable", home), "*.staging-*").Any(), "no staging directory left");
        var loaded = UpdateInstall.LoadStaged(home, "portable", "1.4.0-preview.6", true);
        Check(loaded != null && loaded.Executable == staged.Executable, "verified staged state");
        Check(UpdateInstall.VerifiedForStart(home, "portable", release.Display, release) != null, "compare against the signed feed");
        Check(UpdateInstall.VerifiedForStart(home, "portable", release.Display) == null, "test signer is not the publisher");
        var helper = Path.Combine(target, "fh.exe");
        var originalHelper = File.ReadAllBytes(helper);
        var changed = (byte[])originalHelper.Clone();
        changed[changed.Length - 1] ^= 1;
        File.WriteAllBytes(helper, changed);
        Check(UpdateInstall.VerifiedForStart(home, "portable", release.Display, release) == null, "modified helper detected");
        File.WriteAllBytes(helper, originalHelper);
        File.WriteAllText(Path.Combine(target, "extra.dll"), "unknown");
        Check(UpdateInstall.VerifiedForStart(home, "portable", release.Display, release) == null, "extra executable sibling rejected");
        File.Delete(Path.Combine(target, "extra.dll"));
        Check(UpdateInstall.LoadStaged(home, "installed", "1.4.0-preview.6", true) == null, "state is bound to its mode");
        // Re-staging the same verified release is a no-op (no duplicate backup directories).
        var again = UpdateInstall.Stage(home, release, "portable", UpdateInstall.ArchivePath(home, release.Display));
        Check(again.Executable == staged.Executable && !Directory.GetDirectories(UpdateInstall.InstallRoot("portable", home), "*.replaced-*").Any(), "idempotent stage");
        // Tampering with the extracted executable is detected; re-staging keeps the damaged tree as .replaced-*.
        byte[] damaged = File.ReadAllBytes(staged.Executable);
        damaged[damaged.Length - 1] ^= 0xFF;
        File.WriteAllBytes(staged.Executable, damaged);
        Check(UpdateInstall.LoadStaged(home, "portable", "1.4.0-preview.6", false) != null && UpdateInstall.LoadStaged(home, "portable", "1.4.0-preview.6", true) == null,
            "digest check must reject a modified staged executable");
        var repaired = UpdateInstall.Stage(home, release, "portable", UpdateInstall.ArchivePath(home, release.Display));
        Check(repaired.Executable == staged.Executable && UpdateInstall.LoadStaged(home, "portable", "1.4.0-preview.6", true) != null &&
            Directory.GetDirectories(UpdateInstall.InstallRoot("portable", home), "*.replaced-*").Length == 1 &&
            File.ReadAllBytes(staged.Executable).SequenceEqual(Exe), "re-stage must restore the verified tree and keep the previous one");
        // A tampered archive is refused before anything is extracted.
        byte[] tampered = (byte[])good.Clone();
        tampered[tampered.Length / 2] ^= 0x5A;
        File.WriteAllBytes(UpdateInstall.ArchivePath(home, release.Display), tampered);
        Reject(() => UpdateInstall.Stage(home, release, "portable", UpdateInstall.ArchivePath(home, release.Display)));
        Check(UpdateInstall.LoadStaged(home, "portable", "1.4.0-preview.6", true) != null && File.ReadAllBytes(staged.Executable).SequenceEqual(Exe), "rejected archive must not touch the staged version");

        // Unverified/malicious archive members are refused before anything is written.
        var cases = new (string Name, byte[] Zip)[]
        {
            ("traversal", ZipOf(("FreeHearthstone.exe", Exe, 0), ("../evil.txt", Readme, 0))),
            ("inner-traversal", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/../../evil.txt", Readme, 0))),
            ("rooted", ZipOf(("FreeHearthstone.exe", Exe, 0), ("/evil.txt", Readme, 0))),
            ("drive", ZipOf(("FreeHearthstone.exe", Exe, 0), ("C:/evil.txt", Readme, 0))),
            ("backslash", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs\\evil.txt", Readme, 0))),
            ("reserved", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/CON.txt", Readme, 0))),
            ("directory-traversal", ZipOf(("FreeHearthstone.exe", Exe, 0), ("../", Array.Empty<byte>(), 0))),
            ("overlong", ZipOf(("FreeHearthstone.exe", Exe, 0), (new string('j', 210), Readme, 0))),
            ("trailing-dot", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/name. ", Readme, 0))),
            ("link", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/link", Readme, unchecked((int)0xA1FF0000)))),
            ("duplicate", ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/a.md", Readme, 0), ("docs/A.md", Readme, 0))),
            ("missing-exe", ZipOf(("docs/a.md", Readme, 0))),
            ("empty", ZipOf())
        };
        int index = 0;
        foreach (var (name, zip) in cases)
        {
            string badHome = Path.Combine(temp, "bad-stage-" + index++);
            var badRelease = WriteArchive(badHome, Release(zip, rsa, "platform-v1.4.0-preview." + (index + 10)), zip);
            try
            {
                UpdateInstall.Stage(badHome, badRelease, "portable", UpdateInstall.ArchivePath(badHome, badRelease.Display));
                throw new InvalidDataException("unsafe archive accepted: " + name);
            }
            catch (InvalidDataException e) when (e.Message != "unsafe archive accepted: " + name) { }
            string root = UpdateInstall.InstallRoot("portable", badHome);
            Check(!Directory.Exists(UpdateInstall.VersionDirectory("portable", badHome, badRelease.Display)) &&
                (!Directory.Exists(root) || !Directory.GetDirectories(root, "*.staging-*").Any()), "rejected archive left files: " + name);
        }
        // Another version for the rollback; the earlier version directory stays intact.
        byte[] nextZip = ZipOf(("FreeHearthstone.exe", Exe, 0), ("docs/README.md", Readme, 0), ("NEW.txt", Encoding.UTF8.GetBytes("new"), 0));
        var next = WriteArchive(home, Release(nextZip, rsa, "platform-v1.4.0-preview.7"), nextZip);
        var nextStaged = UpdateInstall.Stage(home, next, "portable", UpdateInstall.ArchivePath(home, next.Display));
        Check(nextStaged.Display == "1.4.0-preview.7" && File.Exists(staged.Executable), "previous version directory must be kept");
        Check(UpdateInstall.PreviousVersion("portable", home, "1.4.0-preview.7") == "1.4.0-preview.6", "rollback finds the previous version");
        Check(UpdateInstall.PreviousVersion("portable", home, "1.4.0-preview.6") == "", "newer versions are not offered as rollback");
        Check(UpdateInstall.PreviousVersion("installed", home, "1.4.0-preview.7") == "", "previous version is per mode");
        // Installed mode stages under the per-user Programs folder.
        string home2 = Path.Combine(temp, "installed-home");
        var installedRelease = WriteArchive(home2, Release(good, rsa), good);
        var installed = UpdateInstall.Stage(home2, installedRelease, "installed", UpdateInstall.ArchivePath(home2, installedRelease.Display));
        Check(installed.Mode == "installed" && installed.Directory == Path.Combine(home2, "Programs", "FreeHearthstone", "1.4.0-preview.6") &&
            UpdateInstall.LoadStaged(home2, "installed", "1.4.0-preview.6", true) != null &&
            UpdateInstall.LoadStaged(home2, "portable", "1.4.0-preview.6", true) == null, "installed mode target");
        Check(UpdateInstall.PreviousVersion("portable", home2, "1.9.9") == "" && UpdateInstall.PreviousVersion("installed", home2, "1.9.9") == "1.4.0-preview.6",
            "rollback scans the mode's own root");
        // Handoff marker: bound to the new executable, consumed once, never accepts a foreign target.
        string plan = UpdateInstall.PlanPath(home, "1.4.0-preview.7");
        var handoff = new UpdateInstall.HandoffPlan { Schema = 1, FromVersion = "1.4.0-preview.6", ToVersion = "1.4.0-preview.7",
            Mode = "portable", Executable = nextStaged.Executable, PreviousExecutable = staged.Executable };
        string written = UpdateInstall.WriteHandoff(home, "1.4.0-preview.7", handoff);
        Check(written == plan && UpdateInstall.ReadHandoff(home, "1.4.0-preview.7", nextStaged.Executable, false) != null, "handoff marker");
        Check(UpdateInstall.ReadHandoff(home, "1.4.0-preview.7", staged.Executable, false) == null, "handoff is bound to the new executable");
        Check(UpdateInstall.ReadHandoff(home, "1.4.0-preview.6", nextStaged.Executable, false) == null, "handoff is bound to its version");
        var consumed = UpdateInstall.ReadHandoff(home, "1.4.0-preview.7", nextStaged.Executable, true);
        Check(consumed != null && consumed.FromVersion == "1.4.0-preview.6" && !File.Exists(plan) &&
            UpdateInstall.ReadHandoff(home, "1.4.0-preview.7", nextStaged.Executable, false) == null, "handoff consumed once");
        Reject(() => UpdateInstall.WriteHandoff(home, "1.4.0-preview.7", new UpdateInstall.HandoffPlan { Schema = 1, FromVersion = "x", ToVersion = "other", Mode = "portable", Executable = nextStaged.Executable }));
        Reject(() => UpdateInstall.WriteHandoff(home, "1.4.0-preview.7", new UpdateInstall.HandoffPlan { Schema = 1, FromVersion = "x", ToVersion = "1.4.0-preview.7", Mode = "weird", Executable = nextStaged.Executable }));
        Check(UpdateInstall.HandoffArguments(new[] { "--handoff", "4321", Path.Combine(temp, "handoff.json") }, out int pid, out string planArg) && pid == 4321 && planArg.EndsWith("handoff.json"),
            "handoff argument parsing");
        foreach (var badArgs in new[] { new[] { "--handoff" }, new[] { "--handoff", "0", "x" }, new[] { "--handoff", "-3", "x" }, new[] { "--handoff", "abc", "x" },
            new[] { "--other", "12", "x" }, new[] { "--handoff", "12", "" } })
            Check(!UpdateInstall.HandoffArguments(badArgs, out _, out _), "malformed handoff arguments");
        Check(UpdateInstall.QuoteArgument("C:\\a b\\c.json") == "\"C:\\a b\\c.json\"", "quoted handoff path");
        Reject(() => UpdateInstall.QuoteArgument("C:\\a\"b"));
        // Installing the current launcher into the per-user Programs folder.
        string home3 = Path.Combine(temp, "adopt-home");
        string loose = Path.Combine(temp, "loose-download", "FreeHearthstone.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(loose)!);
        File.WriteAllBytes(loose, Exe);
        string servers = Path.Combine(temp, "loose-download", "FreeHearthstone.servers.json");
        File.WriteAllText(servers, """[{"mode":"gateway","address":"hub.example","boardPublicKey":"x"}]""");
        string adopted = UpdateInstall.AdoptInstalled(home3, loose, "1.4.0-preview.6", servers);
        Check(adopted == Path.Combine(home3, "Programs", "FreeHearthstone", "1.4.0-preview.6", "FreeHearthstone.exe") &&
            File.ReadAllBytes(adopted).SequenceEqual(Exe) &&
            File.Exists(Path.Combine(Path.GetDirectoryName(adopted)!, "FreeHearthstone.servers.json")), "installed-mode adoption");
        Check(UpdateInstall.AdoptInstalled(home3, loose, "1.4.0-preview.6", servers) == adopted, "adoption is repeatable");
        File.WriteAllText(loose, "different program");
        Reject(() => UpdateInstall.AdoptInstalled(home3, loose, "1.4.0-preview.6", servers));
        Check(File.ReadAllBytes(adopted).SequenceEqual(Exe), "adoption never deletes a different existing executable");
        Check(UpdateInstall.PreviousVersion("installed", home3, "1.4.0-preview.6") == "", "adopted current version is not offered as rollback");
        _ = temp;
    }
    private static string StatePath(string home, string display) => UpdateInstall.StatePath(home, display);
}
