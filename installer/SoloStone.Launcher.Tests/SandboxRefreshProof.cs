using System;
using System.IO;
using System.Linq;
using SoloStone;

static partial class Program
{
    static void SandboxRefreshProof(string dir, string root, SetupOptions options, InstallRecord prior)
    {
        VerifyBoardPackages(dir, options);
        Check(Options.KitRoot(Path.Combine(dir, "app")) == Path.Combine(dir, "work", SandboxIdentity.Mods),
            "private kit is isolated on its own volume");
        Check(Options.Parse(new[] { "launch", "--unlocked", "--modded" }).Unlocked, "quick play enabled explicitly");
        Check(!Options.Parse(new[] { "launch", "--modded" }).Unlocked, "original progress mode stays independent");
        Refuses(() => Options.Parse(new[] { "launch", "--unlocked" }), "no direct play outside sandbox");
        Refuses(() => Options.Parse(new[] { "setup", "--modded", "--unlocked" }), "setup cannot select a profile");
        Refuses(() => Options.Parse(new[] { "launch", "--modded", "--unlocked", "--unlocked" }), "no conflicting duplicate selectors");
        Refuses(() => Options.KitRoot(Path.Combine(dir, "other")), "wrong private launcher directory");
        Refuses(() => Options.Parse(new[] { "setup", "--private-kit", "--modded" }), "private setup needs exact source");
        Refuses(() => Options.Parse(new[] { "uninstall", "--private-kit", "--modded" }), "private kit cannot uninstall personal copies");
        Refuses(() => Options.Parse(new[] { "launch", "--private-kit", "--sandbox" }), "private kit cannot access trial copy");
        Refuses(() => Options.Parse(new[] { "launch", "--private-kit", "--modded", "--root", dir }), "no custom root");
        Refuses(() => Options.Parse(new[] { "refresh-sandbox" }), "ordinary installation has no local refresh");
        Refuses(() => Options.Parse(new[] { "refresh-sandbox", "--sandbox" }), "trial preview cannot be refreshed");
        Check(Options.Parse(new[] { "refresh-sandbox", "--modded" }).Sandbox == SandboxIdentity.Mods,
            "refresh restricted to modded copies");
        string app = Path.Combine(dir, "new-offline-runtime");
        MakeUpgradeBundle(app, "2.0.1");
        var oldFiles = prior.Payload.Files;
        var next = Json.Read<Payload>(Path.Combine(app, "payload.json"));
        Json.Save(Path.Combine(app, "release.json"), new ReleaseInfo { Schema = 1, Version = "2.0.1",
            SourceRevision = next.SourceRevision, SaveSchema = 18 });
        bool Refresh() => SandboxRefresh.Apply(root, app, Array.Empty<string>(), options.Check);
        Refuses(() => Refresh(), "different loader files cannot be swapped");
        const string engine = "BepInEx/plugins/SabberStoneCore.dll";
        foreach (var row in oldFiles.Where(row => row.Key != PublicNames.PluginPayloadPath && row.Key != engine))
        {
            File.Copy(Safety.Child(prior.Client, row.Key), Safety.Child(Path.Combine(app, "payload"), row.Key), true);
            next.Files[row.Key] = row.Value;
        }
        Json.Save(Path.Combine(app, "payload.json"), next);
        string saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(saves);
        string save = Path.Combine(saves, "keep.txt");
        File.WriteAllText(save, "local profile");
        string custom = Path.Combine(prior.Client, "BepInEx", "plugins", "Custom", "user-mod.txt");
        File.WriteAllText(custom, "custom");
        const string helper = "Hearthstone_Data/Browser/Helper.exe";
        string browser = Safety.Child(prior.Client, helper);
        Directory.CreateDirectory(Path.GetDirectoryName(browser));
        File.WriteAllText(browser, "original helper");
        prior.Files.Add(helper, Hashes.FileHash(browser));
        Json.Save(Path.Combine(root, "install.json"), prior);
        File.WriteAllText(browser, "changed helper");
        Refuses(() => Refresh(), "additional game executables verified before refresh");
        File.WriteAllText(browser, "original helper");
        var backup = Hashes.FileHash(Path.Combine(root, "install.json"));
        Refuses(() => SandboxRefresh.Apply(root, app, Array.Empty<string>(), _ => new Verdict { KindName = "Warning" }),
            "unverified build refused");
        string path = Path.Combine(root, "install.json");
        byte[] original = File.ReadAllBytes(path);
        var broken = InstallRecord.Load(root);
        broken.Payload.PluginSha256 = new string('0', 64);
        Json.Save(path, broken);
        Refuses(() => Refresh(), "mismatched prior manifest refused");
        File.WriteAllBytes(path, original);
        broken = InstallRecord.Load(root);
        broken.ClientVersion = "0.0.0.0";
        Json.Save(path, broken);
        Refuses(() => Refresh(), "different recorded game refused");
        File.WriteAllBytes(path, original);
        string plugin = Safety.Child(prior.Client, PublicNames.PluginPayloadPath);
        byte[] previous = File.ReadAllBytes(plugin);
        File.Copy(Safety.Child(Path.Combine(app, "payload"), PublicNames.PluginPayloadPath), plugin, true);
        Refuses(() => Refresh(), "no partial refresh without the original backup");
        File.WriteAllBytes(plugin, previous);
        prior.Payload.Verify(prior.Client);
        var fault = Atomic.PublishFault;
        try
        {
            Atomic.PublishFault = path => { if (Safety.Same(path, plugin)) throw new InvalidOperationException("simulated locked plugin"); };
            Refuses(() => Refresh(), "interrupted runtime transaction");
        }
        finally { Atomic.PublishFault = fault; }
        Check(Hashes.FileHash(Path.Combine(root, "install.json")) == backup, "refused transaction kept manifest");
        prior.Payload.Verify(prior.Client);
        // Crash between writing the first assembly and publishing the installation record.
        File.Copy(Safety.Child(Path.Combine(app, "payload"), engine), Safety.Child(prior.Client, engine), true);
        Check(Refresh() && !Refresh(), "partial runtime swap resumes and then becomes idempotent");
        var current = InstallRecord.Load(root);
        current.Payload.Verify(current.Client);
        Check(current.ReleaseVersion == "2.0.1" && current.InstallId == prior.InstallId &&
            Hashes.SameSet(current.Files, prior.Files) && Hashes.SameSet(current.IdentityFiles, prior.IdentityFiles) &&
            File.ReadAllText(save) == "local profile" && File.ReadAllText(custom) == "custom",
            "sandbox refresh preserves game identity, save and custom plugins");
        Console.WriteLine("PASS Mods runtime update: ownership, rollback, restart, no game recopy or save changes");
        Check(!WindowsLoader.Upgrade(WindowsLoader.Patched, WindowsLoader.Vendor) &&
            !WindowsLoader.Upgrade(WindowsLoader.LocalExperiment, WindowsLoader.Patched) &&
            !WindowsLoader.Upgrade(WindowsLoader.Vendor, new string('0',64)) &&
            WindowsLoader.Upgrade(WindowsLoader.Vendor.ToUpperInvariant(), WindowsLoader.Patched),
            "Unicode migration is a single, forward, pinned transition");
        string from = Environment.GetEnvironmentVariable("HOU_TEST_MONOMOD_FROM");
        string to = Environment.GetEnvironmentVariable("HOU_TEST_MONOMOD_TO");
        if (!string.IsNullOrEmpty(from) || !string.IsNullOrEmpty(to))
        {
            Check(WindowsLoader.Upgrade(Hashes.FileHash(from), Hashes.FileHash(to)), "wrong compatibility fixtures");
            string name = WindowsLoader.Component;
            string installed = Safety.Child(current.Client, name);
            string incoming = Safety.Child(Path.Combine(app,"payload"),name);
            File.Copy(from, installed);
            File.Copy(to, incoming);
            current.Payload.Files[name] = Hashes.FileHash(installed);
            current.ReleaseVersion = WindowsLoader.Previous;
            Json.Save(path, current);
            next.Files[name] = Hashes.FileHash(incoming);
            Json.Save(Path.Combine(app,"payload.json"),next);
            Json.Save(Path.Combine(app,"release.json"),new ReleaseInfo { Schema=1, Version="0.9.0-preview.9",
                SourceRevision=next.SourceRevision,SaveSchema=18 });
            var priorRecord = Hashes.FileHash(path);
            File.AppendAllText(installed,"bad input");
            Refuses(()=>Refresh(),"unrecorded local DLL substitution refused");
            File.Copy(from,installed,true);
            bool reachedCommit = false;
            try
            {
                Atomic.PublishFault = key =>
                {
                    if (Safety.Same(key,path))
                    {
                        reachedCommit = WindowsLoader.Same(Hashes.FileHash(installed),WindowsLoader.Patched);
                        throw new InvalidOperationException("interrupted manifest commit");
                    }
                };
                Refuses(()=>Refresh(),"Unicode update rollback");
            }
            finally { Atomic.PublishFault=fault; }
            Check(reachedCommit && Hashes.FileHash(path)==priorRecord &&
                WindowsLoader.Same(Hashes.FileHash(installed),WindowsLoader.Vendor),
                "rollback restored loader and installation record together");
            string originalDll = Path.Combine(root,"backups","runtime-"+priorRecord.Substring(0,24),"MonoMod.Utils.dll");
            Check(File.Exists(originalDll) && WindowsLoader.Same(Hashes.FileHash(originalDll),WindowsLoader.Vendor),
                "preserve stock loader before migration");
            File.Copy(to,installed,true);
            Check(Refresh() && !Refresh(),"interrupted loader replacement resumes once");
            var upgraded=InstallRecord.Load(root);
            upgraded.Payload.Verify(upgraded.Client);
            Check(WindowsLoader.Same(upgraded.Payload.Files[name],WindowsLoader.Patched) &&
                upgraded.InstallId==prior.InstallId && File.ReadAllText(save)=="local profile" &&
                File.ReadAllText(custom)=="custom", "loader update must keep client identity and saves");
            Console.WriteLine("PASS Unicode loader fixture migration, mismatch refusal, rollback, restart, idempotence, save isolation");
        }
    }

    // Optional release qualification. Both folders are extracted program-only bundles.
    // The client source is always synthetic and the destination is always inside the test directory.
    static void VerifyBoardPackages(string dir, SetupOptions fixture)
    {
        string before = Environment.GetEnvironmentVariable("HOU_TEST_BOARD_PREVIOUS_APP");
        string after = Environment.GetEnvironmentVariable("HOU_TEST_BOARD_NEW_APP");
        if (string.IsNullOrEmpty(before) && string.IsNullOrEmpty(after)) return;
        Check(Directory.Exists(before) && Directory.Exists(after), "both release app directories required");
        string oldDigest = TreeHash(before), newDigest = TreeHash(after), sourceDigest = TreeHash(fixture.Source);
        foreach (bool upgrade in new[] { false, true })
        {
            string root = Path.Combine(dir, upgrade ? "upgrade" : "fresh", SandboxIdentity.Mods);
            int stage = -1;
            bool copied = false;
            var installed = Installer.Setup(new SetupOptions {
                Source = fixture.Source, Root = root, Sandbox = SandboxIdentity.Mods, Check = fixture.Check,
                SaveRoot = Path.Combine(root, "saves"), Bundle = upgrade ? before : after,
                Progress = step => {
                    Check((int)step.Step == stage || (int)step.Step == stage + 1, "setup sequence");
                    stage = (int)step.Step;
                    if (step.Step == SetupStep.CopyClient && step.Total > 0 && step.Done == step.Total) copied = true;
                }
            });
            Check(stage == (int)SetupStep.Finish && copied, "copy reached 100% and completed");
            Installer.PreparePreviewFolders(installed);
            string record = Path.Combine(root, "install.json");
            string saved = Path.Combine(root, "saves", "keep.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(saved));
            File.WriteAllText(saved, "preserve this save");
            string tag = Hashes.FileHash(record);
            string active = Safety.Child(installed.Client, WindowsLoader.Component);
            bool Apply() => SandboxRefresh.Apply(root, after, Array.Empty<string>(), fixture.Check);
            if (upgrade)
            {
                Check(installed.ReleaseVersion == WindowsLoader.Previous &&
                    WindowsLoader.Same(Hashes.FileHash(active), WindowsLoader.Vendor), "previous package identity");
                Check(Apply(), "actual Board 3 should be upgradeable");
                string backup = Path.Combine(root, "backups", "runtime-" + tag.Substring(0, 24));
                Check(Hashes.FileHash(Path.Combine(backup, "install.json")) == tag &&
                    WindowsLoader.Same(Hashes.FileHash(Path.Combine(backup, "MonoMod.Utils.dll")), WindowsLoader.Vendor),
                    "complete verified old record and loader saved");
            }
            var ready = InstallRecord.Load(root);
            SandboxIdentity.CheckCopy(ready, SandboxIdentity.Mods, installed.InstallId);
            ready.Payload.Verify(ready.Client);
            Check(!Apply() && ready.ReleaseVersion == ReleaseInfo.TryRead(after).Version &&
                WindowsLoader.Same(Hashes.FileHash(active), WindowsLoader.Patched) &&
                File.ReadAllText(saved) == "preserve this save", "fresh and upgraded payloads must converge");
            string good = TreeHash(root);
            Refuses(() => SandboxRefresh.Apply(root, before, Array.Empty<string>(), fixture.Check), "no reverse loader swap");
            Check(TreeHash(root) == good, "old package cannot change current copy");
        }
        Check(TreeHash(before) == oldDigest && TreeHash(after) == newDigest && TreeHash(fixture.Source) == sourceDigest,
            "release qualification must leave both input packages and source untouched");
        Console.WriteLine("PASS released payloads on synthetic client: new install, upgrade, backup, idempotence, downgrade rejection");
    }
}
