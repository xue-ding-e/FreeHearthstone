using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SoloStone.ClientSetup;

static class BackupChecks
{
    private static void Check(bool value, string problem)
    {
        if (!value) throw new InvalidDataException(problem);
    }

    private static string Fail(Action action, string problem)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        { return error.Message; }
        throw new InvalidDataException(problem);
    }

    private static string Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    private static Dictionary<string, string> Tree(string root)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(root)) return result;
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            result[Path.GetRelativePath(root, file).Replace('\\', '/')] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        return result;
    }

    private static void SameTree(string expected, string actual, string label)
    {
        var left = Tree(expected);
        var right = Tree(actual);
        Check(left.Count == right.Count && left.All(pair => right.TryGetValue(pair.Key, out string? value) && value == pair.Value),
            label + " changed: expected [" + string.Join(", ", left.Select(pair => pair.Key + "=" + pair.Value[..8])) +
            "] actual [" + string.Join(", ", right.Select(pair => pair.Key + "=" + pair.Value[..8])) + "]");
    }

    private static void CopyTree(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static void Rewrite(string source, string target, string entryName, byte[]? replace, string? extra = null)
    {
        using var input = File.OpenRead(source);
        using var zip = new ZipArchive(input, ZipArchiveMode.Read);
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
        using var rewritten = new ZipArchive(output, ZipArchiveMode.Create);
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName == entryName && replace != null)
            {
                using var stream = rewritten.CreateEntry(entry.FullName).Open();
                stream.Write(replace);
                continue;
            }
            using var from = entry.Open();
            using var into = rewritten.CreateEntry(entry.FullName).Open();
            from.CopyTo(into);
        }
        if (extra != null)
        {
            using var stream = rewritten.CreateEntry(extra).Open();
            stream.Write(Encoding.UTF8.GetBytes("unexpected"));
        }
    }

    internal static void Run()
    {
        string temp = Directory.CreateTempSubdirectory("fh-local-backup-").FullName;
        try
        {
            string local = Path.Combine(temp, "local");
            string board = Path.Combine(temp, "board");
            string bundle = Path.Combine(temp, "bundle");
            string match = Path.Combine(local, "SoloStoneMatchLab");
            var clean = ConnectionProfiles.Load(bundle, Path.Combine(local, "FreeHearthstone"));
            clean.Save(clean.Choice("offline", "", ""), true, false);
            Write(Path.Combine(board, "saves", "unlocked", "profile.xml"), "<LocalProfileData><GoldBalance>321</GoldBalance></LocalProfileData>");
            Write(Path.Combine(board, "saves", "unlocked", "profiles.xml"), "<ProfileCatalogData><SelectedId>abc</SelectedId></ProfileCatalogData>");
            Write(Path.Combine(board, "saves", "unlocked", "profiles", "0123456789abcdef0123456789abcdef", "profile.xml"), "<LocalProfileData><GoldBalance>654</GoldBalance></LocalProfileData>");
            Write(Path.Combine(board, "saves", "unlocked", "profiles", "0123456789abcdef0123456789abcdef", "backups", "old.xml"), "<Old/>");
            Write(Path.Combine(board, "saves", "profile.xml"), "<OriginalProgress><Wins>7</Wins></OriginalProgress>");
            string deckId = new('a', 64);
            Write(Path.Combine(match, "PersonalDecks", "v1", deckId + ".deck"), "### 测试套牌\r\nAAECAZIC\r\n");
            Write(Path.Combine(match, "PersonalDecks", "v1", "archive", "20260101-000000-aaaaaaaaaaaa-abcdef.txt"), "### 旧牌\r\nAAECAZIC\r\n");
            Write(Path.Combine(match, "host-rules.json"), """{"schema":1,"bannedCards":["CORE_CS2_029"],"bannedHeroes":["HERO_06"],"bannedDecks":["preset-1"],"banPick":true,"heroBanPick":false}""");
            Write(Path.Combine(match, "contacts-main.json"), """{"Name":"样例","Favorites":{"hou-0001":"好友"}}""");
            Write(Path.Combine(match, "seat-A.txt"), "0123456789abcdef0123456789abcdef");
            Write(Path.Combine(match, "layout-A.json"), """{"Visible":true,"Corner":1,"Size":10}""");
            Write(Path.Combine(match, "decks", "A", "11111111111111111111111111111111.json"), """{"RulesetId":"standard","Deck":{"Id":"11111111111111111111111111111111","Name":"草稿"}}""");
            Write(Path.Combine(match, "decks", "A", "archive", "22222222-333333333333.json"), """{"archived":true}""");
            Write(Path.Combine(match, "receipts", "A", "33333333333333333333333333333333.jsonl"), "{\"stage\":\"dealt\"}\n");
            Write(Path.Combine(match, "classic", "cache.bin"), "do-not-export");
            Write(Path.Combine(match, "runtime", "server.log"), "do-not-export");
            var store = new LocalBackup(local, board, "0.9.0-preview.test");
            var scan = store.Scan();
            Check(scan.Count == 7 && scan.All(item => item.Files > 0),
                "scan did not find all selectable data: " + string.Join(", ", scan.Select(item => item.Key + "=" + item.Files)));
            Check(scan.Single(item => item.Key == "saves").Files == 5, "save file count");
            Check(scan.Single(item => item.Key == "decks").Files == 2, "personal deck count");
            string outDir = Path.Combine(temp, "out");
            Directory.CreateDirectory(outDir);
            string full = Path.Combine(outDir, "full.fhb");
            Write(Path.Combine(local, "FreeHearthstone", "GatewayAccess", "private.dat"), "excluded");
            store.Export(full, LocalBackup.Keys);
            Check(File.Exists(full) && new FileInfo(full).Length > 100, "backup archive not created");
            Check(!Directory.EnumerateFiles(outDir, "*.tmp").Any(), "export left a temporary file");
            using (var input = File.OpenRead(full))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            {
                var names = zip.Entries.Select(entry => entry.FullName).ToArray();
                Check(!names.Any(file => file.Contains("GatewayAccess", StringComparison.OrdinalIgnoreCase)), "login record in backup");
                Check(names.Contains("manifest.json") && names.Contains("payload/platform/FreeHearthstone/preferences.v1.json"), "known payload missing");
                Check(names.Contains("payload/saves/saves/unlocked/profile.xml"), "save payload path not preserved");
                Check(names.Contains("payload/host-rules/SoloStoneMatchLab/host-rules.json"), "host rules missing");
                Check(names.Contains("payload/receipts/SoloStoneMatchLab/receipts/A/33333333333333333333333333333333.jsonl"), "receipt missing");
                Check(names.All(name => name == "manifest.json" || name.StartsWith("payload/", StringComparison.Ordinal)), "unexpected archive member");
                Check(!names.Any(name => name.Contains("classic", StringComparison.OrdinalIgnoreCase) || name.Contains("runtime", StringComparison.OrdinalIgnoreCase)), "cache or logs exported");
                using var reader = new StreamReader(zip.GetEntry("manifest.json")!.Open(), Encoding.UTF8);
                string manifest = reader.ReadToEnd().Replace("\\/", "/");
                Check(manifest.Contains("fh.local-backup/1", StringComparison.Ordinal) && manifest.Contains("0.9.0-preview.test", StringComparison.Ordinal),
                    "manifest identity");
                Check(!manifest.Contains(temp, StringComparison.OrdinalIgnoreCase) && !manifest.Contains(local, StringComparison.OrdinalIgnoreCase), "manifest exposes an absolute machine path");
            }
            var preview = store.Inspect(full);
            Check(preview.Items.Count == 7 && preview.Files == scan.Sum(item => item.Files) && preview.Bytes == scan.Sum(item => item.Bytes), "preview totals");
            Check(preview.CreatedLocal.Length == 16 && preview.Name == "full.fhb", "preview identity");
            string previousArchive = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(full)));
            Fail(() => store.Export(full, new[] { "platform" }), "existing backup overwritten");
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(full))) == previousArchive, "existing backup bytes changed");
            var emptyStore = new LocalBackup(Path.Combine(temp, "empty-local"), Path.Combine(temp, "empty-board"), "test");
            string emptyMessage = Fail(() => emptyStore.Export(Path.Combine(outDir, "missing.fhb"), new[] { "platform" }), "exported an item with no data");
            Check(emptyMessage.Contains("没有可导出的数据", StringComparison.Ordinal) && !File.Exists(Path.Combine(outDir, "missing.fhb")), "empty export selection message");
            Fail(() => store.Export(Path.Combine(outDir, "empty.fhb"), Array.Empty<string>()), "accepted empty export selection");
            Fail(() => store.Export(Path.Combine(outDir, "unknown.fhb"), new[] { "bogus" }), "accepted unknown export item");
            Check(!File.Exists(Path.Combine(outDir, "empty.fhb")) && !File.Exists(Path.Combine(outDir, "unknown.fhb")), "failed export left a file");

            // Fresh account restore: every selected tree matches, unrelated cache is untouched.
            string local2 = Path.Combine(temp, "local2");
            string board2 = Path.Combine(temp, "board2");
            Write(Path.Combine(local2, "SoloStoneMatchLab", "classic", "cache.bin"), "local-cache");
            var fresh = new LocalBackup(local2, board2, "test");
            var restored = fresh.Import(full, LocalBackup.Keys);
            Check(restored.Items.Count == 7 && restored.Files == preview.Files && restored.BackupPath == "", "fresh restore result");
            SameTree(Path.Combine(board, "saves"), Path.Combine(board2, "saves"), "game saves");
            SameTree(Path.Combine(match, "PersonalDecks", "v1"), Path.Combine(local2, "SoloStoneMatchLab", "PersonalDecks", "v1"), "personal decks");
            SameTree(Path.Combine(match, "decks"), Path.Combine(local2, "SoloStoneMatchLab", "decks"), "draft decks");
            SameTree(Path.Combine(match, "receipts"), Path.Combine(local2, "SoloStoneMatchLab", "receipts"), "receipts");
            Check(File.ReadAllText(Path.Combine(local2, "SoloStoneMatchLab", "host-rules.json")) == File.ReadAllText(Path.Combine(match, "host-rules.json")), "host rules not restored");
            Check(File.ReadAllText(Path.Combine(local2, "SoloStoneMatchLab", "classic", "cache.bin")) == "local-cache", "unrelated cache changed");
            Check(File.ReadAllText(Path.Combine(local2, "FreeHearthstone", "preferences.v1.json")) == File.ReadAllText(Path.Combine(local, "FreeHearthstone", "preferences.v1.json")), "preferences not restored");
            Check(!Directory.Exists(Path.Combine(local2, "SoloStoneMatchLab", "runtime")), "excluded runtime directory restored");
            Check(ConnectionProfiles.Load(bundle, Path.Combine(local2, "FreeHearthstone")).Selected.Mode == "offline", "restored platform preferences cannot be loaded");

            // Selective export and import: only the selected item is replaced, stale content is
            // removed, unrelated items stay byte-identical, and old data gets a rollback backup.
            string partial = Path.Combine(outDir, "partial.fhb");
            store.Export(partial, new[] { "decks", "host-rules" });
            Check(store.Inspect(partial).Items.Select(item => item.Key).SequenceEqual(new[] { "decks", "host-rules" }), "partial selection items");
            string local3 = Path.Combine(temp, "local3");
            string board3 = Path.Combine(temp, "board3");
            string match3 = Path.Combine(local3, "SoloStoneMatchLab");
            Write(Path.Combine(local3, "FreeHearthstone", "preferences.v1.json"), "target-platform");
            Write(Path.Combine(board3, "saves", "profile.xml"), "target-saves");
            Write(Path.Combine(match3, "host-rules.json"), "target-host-rules");
            Write(Path.Combine(match3, "PersonalDecks", "v1", "keep.deck"), "target-decks");
            Write(Path.Combine(match3, "decks", "A", "stale.json"), "stale-draft");
            Write(Path.Combine(match3, "receipts", "A", "keep.jsonl"), "target-receipts");
            var target = new LocalBackup(local3, board3, "test");
            var changed = target.Import(partial, new[] { "decks" });
            Check(changed.Items.SequenceEqual(new[] { "decks" }) && changed.Files == 2 && File.Exists(changed.BackupPath), "selective import result");
            Check(File.ReadAllText(Path.Combine(local3, "FreeHearthstone", "preferences.v1.json")) == "target-platform", "platform overwritten by partial import");
            Check(File.ReadAllText(Path.Combine(board3, "saves", "profile.xml")) == "target-saves", "saves overwritten by partial import");
            Check(File.ReadAllText(Path.Combine(match3, "host-rules.json")) == "target-host-rules", "host rules overwritten by partial import");
            Check(!File.Exists(Path.Combine(match3, "PersonalDecks", "v1", "keep.deck")), "stale personal deck survived replacement");
            Check(File.ReadAllText(Path.Combine(match3, "receipts", "A", "keep.jsonl")) == "target-receipts", "receipts overwritten by partial import");
            Check(File.ReadAllText(Path.Combine(match3, "decks", "A", "stale.json")) == "stale-draft", "draft deck changed by personal deck import");
            SameTree(Path.Combine(match, "PersonalDecks", "v1"), Path.Combine(match3, "PersonalDecks", "v1"), "personal deck replacement");
            var rollbackPreview = target.Inspect(changed.BackupPath);
            Check(rollbackPreview.Items.Count == 1 && rollbackPreview.Items[0].Key == "decks" && rollbackPreview.Files == 1, "pre-import backup content");
            var recovered = new LocalBackup(Path.Combine(temp, "recovered-local"), Path.Combine(temp, "recovered-board"), "test");
            recovered.Import(changed.BackupPath, new[] { "decks" });
            Check(File.ReadAllText(Path.Combine(temp, "recovered-local", "SoloStoneMatchLab", "PersonalDecks", "v1", "keep.deck")) == "target-decks" &&
                !File.Exists(Path.Combine(temp, "recovered-local", "SoloStoneMatchLab", "PersonalDecks", "v1", deckId + ".deck")), "pre-import backup did not preserve old state");
            string untouchedBefore = string.Join("\n", Tree(match3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
            Fail(() => target.Import(partial, new[] { "saves" }), "imported an item not in archive");
            Fail(() => target.Import(partial, Array.Empty<string>()), "accepted empty import selection");
            Fail(() => target.Import(partial, new[] { "decks", "decks" }), "accepted duplicate import selection");
            Check(untouchedBefore == string.Join("\n", Tree(match3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "failed import selection changed data");

            // Partial host-rules restore has its own rollback backup and leaves other current items alone.
            string decksBeforeHost = string.Join("\n", Tree(Path.Combine(match3, "PersonalDecks")).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
            var hostOnly = target.Import(partial, new[] { "host-rules" });
            Check(hostOnly.Items.SequenceEqual(new[] { "host-rules" }) && File.ReadAllText(Path.Combine(match3, "host-rules.json")).Contains("CORE_CS2_029", StringComparison.Ordinal), "host rules not imported");
            Check(decksBeforeHost == string.Join("\n", Tree(Path.Combine(match3, "PersonalDecks")).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "personal decks changed by host-rules import");
            Check(target.Inspect(hostOnly.BackupPath).Items.Single().Key == "host-rules" && File.Exists(hostOnly.BackupPath), "host rules rollback backup");

            // Tampered bytes, unlisted members and path traversal are rejected before changes.
            string tampered = Path.Combine(outDir, "tampered.fhb");
            string tamperPath = "payload/saves/saves/profile.xml";
            using (var input = File.OpenRead(full))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            {
                var entry = zip.GetEntry(tamperPath)!;
                using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
                string original = reader.ReadToEnd();
                Rewrite(full, tampered, tamperPath, Encoding.UTF8.GetBytes(original.Replace("7", "8")));
            }
            string targetBefore = string.Join("\n", Tree(local3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
            Fail(() => target.Inspect(tampered), "tampered payload accepted by inspect");
            Fail(() => target.Import(tampered, new[] { "saves" }), "tampered payload imported");
            Check(targetBefore == string.Join("\n", Tree(local3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "tampered import changed data");
            string previewDigest = store.Inspect(full).Digest;
            string replacement = Path.Combine(outDir, "replacement.fhb");
            store.Export(replacement, new[] { "decks" });
            string swapMessage = Fail(() => target.Import(replacement, new[] { "decks" }, previewDigest), "preview replacement accepted");
            Check(swapMessage.Contains("预览后发生变化", StringComparison.Ordinal), "preview replacement message: " + swapMessage);
            Check(targetBefore == string.Join("\n", Tree(local3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "preview replacement changed data");
            string extra = Path.Combine(outDir, "extra.fhb");
            Rewrite(full, extra, "missing-entry-does-not-exist", null, "payload/saves/saves/hidden.txt");
            Fail(() => target.Inspect(extra), "unlisted member accepted");
            string traversal = Path.Combine(outDir, "traversal.fhb");
            using (var input = File.OpenRead(full))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
            using (var output = new FileStream(traversal, FileMode.CreateNew))
            using (var rewritten = new ZipArchive(output, ZipArchiveMode.Create))
            {
                foreach (var entry in zip.Entries)
                {
                    using var from = entry.Open();
                    using var into = rewritten.CreateEntry(entry.FullName).Open();
                    if (entry.FullName != "manifest.json") { from.CopyTo(into); continue; }
                    using var reader = new StreamReader(from, Encoding.UTF8);
                    string manifestText = reader.ReadToEnd();
                    string text = manifestText.Replace("\"path\":\"saves\\/profile.xml\"", "\"path\":\"saves\\/..\\/..\\/escape.txt\"");
                    Check(text != manifestText, "traversal fixture did not modify the manifest");
                    into.Write(Encoding.UTF8.GetBytes(text));
                }
            }
            Fail(() => target.Inspect(traversal), "manifest traversal accepted");
            Check(!File.Exists(Path.Combine(temp, "escape.txt")) && !File.Exists(Path.Combine(board3, "escape.txt")), "traversal wrote outside target");

            // Fault during the commit restores every item from the swap, including earlier items.
            string beforeFault = string.Join("\n", Tree(match3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
            string beforeFaultSaves = string.Join("\n", Tree(Path.Combine(board3, "saves")).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value));
            target.FaultHook = key => { if (key == "host-rules") throw new InvalidDataException("模拟提交失败"); };
            string faultMessage = Fail(() => target.Import(partial, new[] { "decks", "host-rules" }), "fault injection did not fail");
            target.FaultHook = null;
            Check(faultMessage.Contains("导入未完成", StringComparison.Ordinal) || faultMessage.Contains("原有数据", StringComparison.Ordinal), "fault message");
            Check(beforeFault == string.Join("\n", Tree(match3).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "fault rollback did not restore target");
            Check(!Directory.EnumerateFileSystemEntries(match3, "*.fh-old-*", SearchOption.AllDirectories).Any(), "fault left swap directories");
            Check(!Directory.EnumerateDirectories(Path.Combine(local3, "FreeHearthstone", "Backups"), ".staging-*").Any(), "staging directory left behind");
            target.Import(full, new[] { "platform", "saves" });
            Check(File.ReadAllText(Path.Combine(board3, "saves", "profile.xml")) == "<OriginalProgress><Wins>7</Wins></OriginalProgress>" &&
                File.ReadAllText(Path.Combine(board3, "saves", "profile.xml")).Length > 0, "save import");
            Check(beforeFaultSaves != string.Join("\n", Tree(Path.Combine(board3, "saves")).OrderBy(pair => pair.Key).Select(pair => pair.Key + "=" + pair.Value)), "saves test was ineffective");

            // A backup made with a damaged platform file is rejected at apply time before replacing.
            string badLocal = Path.Combine(temp, "bad-local");
            Write(Path.Combine(badLocal, "FreeHearthstone", "preferences.v1.json"), "{not valid json");
            string invalid = Path.Combine(outDir, "invalid-platform.fhb");
            new LocalBackup(badLocal, Path.Combine(temp, "bad-board"), "test").Export(invalid, new[] { "platform" });
            string local4 = Path.Combine(temp, "local4");
            Write(Path.Combine(local4, "FreeHearthstone", "preferences.v1.json"), "keep-platform");
            var reject = new LocalBackup(local4, Path.Combine(temp, "board4"), "test");
            string invalidMessage = Fail(() => reject.Import(invalid, new[] { "platform" }), "invalid platform preferences imported");
            Check(invalidMessage.Contains("平台配置无效", StringComparison.Ordinal), "invalid platform message: " + invalidMessage);
            Check(File.ReadAllText(Path.Combine(local4, "FreeHearthstone", "preferences.v1.json")) == "keep-platform", "invalid platform replaced current settings");
            Console.WriteLine("PASS local backup: selectable export, full/partial restore, rollback backup, tamper/path rejection and atomic fault rollback");
        }
        finally
        {
            try { Directory.Delete(temp, true); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
