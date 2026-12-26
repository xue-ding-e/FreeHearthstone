using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using SoloStone.Diagnostics;
using SoloStone.ClientSetup;

internal static class BoardPathChecks
{
    private static void Ensure(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException(problem);
    }

    private static void Rejects(string home, string path, string label)
    {
        Ensure(BoardPaths.BaseProblem(path) != null, label + " was accepted by BaseProblem");
        bool threw = false;
        try { BoardPaths.SaveBase(home, path); }
        catch (InvalidDataException) { threw = true; }
        Ensure(threw, label + " was saved as a preference");
    }

    // Pure BoardPaths checks with an injected temporary home, base and default base. The real
    // %ProgramData% and %LOCALAPPDATA% preference are never created, read or changed here.
    internal static void Run()
    {
        Ensure(BoardPaths.IsAscii(BoardPaths.FolderName("test-account")), "board folder name must be ASCII");
        Ensure(BoardPaths.BaseProblem(null) != null && BoardPaths.BaseProblem("") != null && BoardPaths.BaseProblem("   ") != null,
            "empty base accepted");
        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("PASS board copy path checks skipped on non-Windows");
            return;
        }
        var temp = Directory.CreateTempSubdirectory("solostone-board-paths-");
        try
        {
            if (!BoardPaths.IsAscii(temp.FullName))
            {
                Console.WriteLine("SKIP board copy path checks: temporary directory is not ASCII");
                return;
            }
            string home = Path.Combine(temp.FullName, "home");
            string defaultBase = Path.Combine(temp.FullName, "ProgramData");
            string baseA = Path.Combine(temp.FullName, "GamesA");
            string baseB = Path.Combine(temp.FullName, "GamesB");
            Directory.CreateDirectory(home);
            Directory.CreateDirectory(defaultBase);
            Directory.CreateDirectory(baseA);
            Directory.CreateDirectory(baseB);
            string fullCopy = BoardPaths.RootAt(baseA);
            Ensure(BoardLocation.Resolve("source", baseB, fullCopy) == baseB &&
                BoardLocation.Resolve("copy", baseB, fullCopy) == fullCopy, "use the complete path, never the shortened label");
            Ensure(BoardLocation.Folder("copy", fullCopy, baseA) == baseA && !Directory.Exists(fullCopy),
                "browse before preparation must leave the copy absent");
            foreach (var part in new[] { "client", "saves", "backups" })
            {
                string resolved = BoardLocation.Resolve(part, baseB, fullCopy);
                Ensure(resolved == Path.Combine(fullCopy, part) && BoardLocation.Folder(part, resolved, baseA) == null,
                    "missing child must not open another folder");
            }
            foreach (var unsafeItem in new[] { "..", "client/../saves", "https://example.org", "shell:startup", "" })
            {
                bool refused = false;
                try { BoardLocation.Resolve(unsafeItem, baseB, fullCopy); }
                catch (InvalidDataException) { refused = true; }
                Ensure(refused, "unknown target must not be passed to Explorer");
            }

            using var account = WindowsIdentity.GetCurrent();
            var user = account.User ?? throw new InvalidOperationException("missing test Windows identity");
            string folder = BoardPaths.FolderName(user.Value);
            Ensure(BoardPaths.ParentAt(baseA) == Path.Combine(baseA, folder) &&
                BoardPaths.RootAt(baseA) == Path.Combine(baseA, folder, "SoloStoneMods") &&
                !BoardPaths.SameBase(BoardPaths.RootAt(baseA), BoardPaths.RootAt(defaultBase)),
                "copy layout must follow the chosen base and keep SoloStoneMods as its last part");
            string systemData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            Ensure(BoardPaths.SameBase(BoardPaths.DefaultBase, systemData) &&
                BoardPaths.SameBase(defaultBase + "\\", defaultBase) && !BoardPaths.SameBase(baseA, defaultBase),
                "default base or base equality is wrong");
            Ensure(Directory.Exists(defaultBase) && !BoardPaths.HasCopy(defaultBase) && !BoardPaths.HasCopy(baseA),
                "copy detection must look for Root\\install.json");

            // No preference -> default; save -> preferred; reset -> default again.
            Ensure(BoardPaths.ReadBase(home) == null && BoardPaths.ResolveBase(home, defaultBase) == defaultBase,
                "unsaved preference must resolve to the default base");
            string saved = BoardPaths.SaveBase(home, baseA + "\\");
            Ensure(saved == baseA && BoardPaths.ReadBase(home) == baseA, "saved base did not round-trip as one normalized path");
            Ensure(File.ReadAllText(BoardPaths.PreferencePath(home)) == baseA + "\n", "preference must be one UTF-8 line");
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == baseA, "unprepared preferred base must be selected");

            // Old-copy protection: an existing copy in the default base wins while the preferred
            // base has no copy; a prepared preferred copy wins when both exist.
            string defaultMarker = Path.Combine(BoardPaths.RootAt(defaultBase), "install.json");
            string preferredMarker = Path.Combine(BoardPaths.RootAt(baseA), "install.json");
            Directory.CreateDirectory(BoardPaths.RootAt(defaultBase));
            File.WriteAllText(defaultMarker, "{}");
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == defaultBase, "existing default copy must win over an unprepared preference");
            Directory.CreateDirectory(BoardPaths.RootAt(baseA));
            File.WriteAllText(preferredMarker, "{}");
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == baseA, "prepared preferred copy must win over the default copy");
            File.Delete(preferredMarker);
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == defaultBase, "default copy protection lost after preferred marker removal");
            File.Delete(defaultMarker);
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == baseA, "unprepared preference must remain selected without copies");

            // Invalid bases are refused with a player-facing reason and never persisted.
            string nonAscii = Path.Combine(temp.FullName, "游戏目录");
            Directory.CreateDirectory(nonAscii);
            string nonexistent = Path.Combine(temp.FullName, "missing");
            string ampersand = Path.Combine(temp.FullName, "Games & Stuff");
            string caret = Path.Combine(temp.FullName, "Games^Stuff");
            string percent = Path.Combine(temp.FullName, "Games%20Stuff");
            string spaced = Path.Combine(temp.FullName, "Games With Space");
            Directory.CreateDirectory(ampersand);
            Directory.CreateDirectory(caret);
            Directory.CreateDirectory(percent);
            Directory.CreateDirectory(spaced);
            foreach (var (bad, label) in new[]
            {
                ("", "empty base"), ("relative\\path", "relative base"), ("Games", "bare relative base"),
                ("C:relative", "drive-relative base"), ("D:", "drive without root"), ("\\Games", "root-relative base"),
                (@"\\127.0.0.1\c$\Windows", "UNC base"), ("//127.0.0.1/share/folder", "forward-slash UNC base"),
                (nonAscii, "non-ASCII base"), (baseA + "\u0001", "control-character base"), (nonexistent, "missing base"),
                (ampersand, "ampersand base"), (caret, "caret base"), (percent, "percent base"),
                (Path.Combine(temp.FullName, "Games|Stuff"), "pipe base"),
                (Path.Combine(temp.FullName, "Games<Stuff"), "angle bracket base"),
                (Path.Combine(temp.FullName, "Games\"Stuff"), "quote base"),
                (Path.Combine(temp.FullName, "Games*Stuff"), "wildcard base"),
                (baseA + ".", "dot-terminated segment"), (baseA + " ", "space-terminated segment"),
                (Path.Combine(temp.FullName, "Games ", "Sub"), "inner space-terminated segment"),
                (Path.Combine(temp.FullName, "Games.", "Sub"), "inner dot-terminated segment"),
            })
                Rejects(home, bad, label);
            Ensure(BoardPaths.ReadBase(home) == baseA, "a rejected base changed the saved preference");
            Ensure(BoardPaths.BaseProblem(defaultBase) == null && BoardPaths.BaseProblem(baseA + "\\") == null &&
                BoardPaths.BaseProblem(spaced) == null, "valid local NTFS bases with spaces rejected");
            Ensure(BoardPaths.SaveBase(home, spaced) == spaced && BoardPaths.ReadBase(home) == spaced &&
                BoardPaths.SaveBase(home, baseA) == baseA, "space-separated folder names must be allowed");

            // CheckBase is also the write gate used by the launcher and companion: a stale or
            // edited preference must not create a directory outside the validated base.
            foreach (var (bad, label) in new[] { (nonexistent, "missing"), (nonAscii, "non-ASCII") })
            {
                bool refused = false;
                try { BoardPaths.CheckBase(bad, true); }
                catch (InvalidDataException) { refused = true; }
                Ensure(refused && !Directory.Exists(BoardPaths.ParentAt(bad)),
                    "CheckBase created or accepted an invalid location: " + label);
            }

            // A drive root is a valid base; a drive letter that is not ready is refused.
            string systemRoot = Path.GetPathRoot(temp.FullName)!;
            Ensure(systemRoot.Length == 3 && BoardPaths.BaseProblem(systemRoot) == null &&
                BoardPaths.BaseProblem(systemRoot + "/") == null, "an existing local NTFS drive root must be accepted as a base");
            Ensure(BoardPaths.SaveBase(home, systemRoot) == systemRoot && BoardPaths.ReadBase(home) == systemRoot &&
                BoardPaths.SaveBase(home, baseA) == baseA, "drive root base did not round-trip");
            var used = DriveInfo.GetDrives().Select(drive => char.ToUpperInvariant(drive.Name[0])).ToHashSet();
            char free = 'Z';
            while (free >= 'D' && used.Contains(free)) free--;
            if (free >= 'D')
                Rejects(home, free + ":\\NoSuchFolder", "unavailable drive base");
            Ensure(BoardPaths.ReadBase(home) == baseA, "drive checks changed the saved preference");

            // A damaged or edited preference is ignored as if it had never been saved.
            string preference = BoardPaths.PreferencePath(home);
            foreach (var (text, label) in new[]
            {
                ("relative\\path\n", "relative preference"), ("C:\\中文\n", "non-ASCII preference"),
                (@"\\server\share" + "\n", "UNC preference"), (baseA + "\n" + baseB + "\n", "multi-line preference"),
                ("", "empty preference"), ("\u0001\n", "control preference"),
            })
            {
                File.WriteAllText(preference, text, new UTF8Encoding(false));
                Ensure(BoardPaths.ReadBase(home) == null && BoardPaths.ResolveBase(home, defaultBase) == defaultBase,
                    "corrupt preference admitted: " + label);
            }

            // Save -> reset is idempotent. A temporarily unavailable preferred base (for example an
            // unplugged drive) is never silently replaced by a fresh copy in the default base; only
            // an already existing default copy may be reused.
            Ensure(BoardPaths.SaveBase(home, baseA) == baseA && BoardPaths.ReadBase(home) == baseA, "preference not restored");
            BoardPaths.ResetBase(home);
            Ensure(BoardPaths.ReadBase(home) == null && !File.Exists(preference) &&
                BoardPaths.ResolveBase(home, defaultBase) == defaultBase, "reset must restore the default base");
            BoardPaths.ResetBase(home);
            string baseC = Path.Combine(temp.FullName, "GamesC");
            Directory.CreateDirectory(baseC);
            Ensure(BoardPaths.SaveBase(home, baseC) == baseC && BoardPaths.ResolveBase(home, defaultBase) == baseC,
                "new base not selected");
            Directory.Delete(baseC);
            string unavailable = BoardPaths.ResolveBase(home, defaultBase);
            Ensure(BoardPaths.ReadBase(home) == baseC && unavailable == baseC && BoardPaths.BaseProblem(unavailable) != null,
                "an unavailable preferred base without a default copy must be kept, not silently moved to the default base");
            Directory.CreateDirectory(BoardPaths.RootAt(defaultBase));
            string fallbackMarker = Path.Combine(BoardPaths.RootAt(defaultBase), "install.json");
            File.WriteAllText(fallbackMarker, "{}");
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == defaultBase,
                "an existing default copy may be reused while the preferred base is unavailable");
            File.Delete(fallbackMarker);
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == baseC, "an unavailable preference must stay selected");
            BoardPaths.ResetBase(home);
            Ensure(BoardPaths.ResolveBase(home, defaultBase) == defaultBase, "reset after unavailable preference failed");

            // Choosing a base before the first copy validates it, creates the same private
            // per-account directory as the default base and stores the preference atomically.
            string chosenBase = Path.Combine(temp.FullName, "Chosen");
            Directory.CreateDirectory(chosenBase);
            string chosen = BoardPaths.ChooseBase(home, chosenBase);
            Ensure(chosen == chosenBase && BoardPaths.ReadBase(home) == chosenBase, "chosen base was not saved");
            string privateFolder = BoardPaths.ParentAt(chosenBase);
            Ensure(Directory.Exists(privateFolder) && BoardPaths.BaseProblem(chosenBase) == null,
                "choosing a base must create its private board directory");
            BoardPaths.CheckBase(chosenBase, false);
            var security = new DirectoryInfo(privateFolder).GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
            var principals = new[] { user, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null) };
            Ensure(user.Equals(security.GetOwner(typeof(SecurityIdentifier))) && security.AreAccessRulesProtected &&
                security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().All(rule =>
                    rule.AccessControlType == AccessControlType.Allow && principals.Any(sid => sid.Equals(rule.IdentityReference))),
                "chosen location must keep the private owner-only ACL");

            // An existing directory with inherited/public rights is refused rather than loosened.
            string sharedBase = Path.Combine(temp.FullName, "Shared");
            Directory.CreateDirectory(sharedBase);
            Directory.CreateDirectory(BoardPaths.ParentAt(sharedBase));
            bool checkDenied = false;
            try { BoardPaths.CheckBase(sharedBase, false); }
            catch (UnauthorizedAccessException) { checkDenied = true; }
            Ensure(checkDenied, "an unprotected existing board directory must be rejected");
            bool chooseDenied = false;
            try { BoardPaths.ChooseBase(home, sharedBase); }
            catch (InvalidDataException) { chooseDenied = true; }
            Ensure(chooseDenied && BoardPaths.ReadBase(home) == chosenBase,
                "ChooseBase must reject an existing non-private directory without changing the preference");

            // A junction must never be accepted as a copy base. Junctions are created without
            // elevation on NTFS; if the environment disallows mklink, only this sub-check is skipped.
            string linkedBase = Path.Combine(temp.FullName, "LinkedBase");
            bool linked = false;
            try
            {
                var start = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + linkedBase + "\" \"" + baseA + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
                };
                using var link = Process.Start(start);
                if (link != null)
                {
                    link.WaitForExit();
                    linked = link.ExitCode == 0 && Directory.Exists(linkedBase);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
            if (linked)
            {
                Ensure(BoardPaths.BaseProblem(linkedBase) != null, "junction base accepted");
                Rejects(home, linkedBase, "junction base");
                Directory.Delete(linkedBase);
            }
            Ensure(BoardPaths.ReadBase(home) == chosenBase, "reparse rejection changed the saved preference");

            // A SUBST drive looks like a local fixed NTFS disk to DriveInfo but is a DOS-device
            // alias the launcher refuses. It must be refused here too (skipped if subst fails).
            char alias = 'Y';
            while (alias >= 'N' && (used.Contains(alias) || alias == free)) alias--;
            if (alias >= 'N')
            {
                bool mapped = false;
                Directory.CreateDirectory(Path.Combine(temp.FullName, "AliasBase"));
                try
                {
                    using var map = Process.Start(new ProcessStartInfo("cmd.exe",
                        "/c subst " + alias + ": \"" + Path.Combine(temp.FullName, "AliasBase") + "\"")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                    if (map != null)
                    {
                        map.WaitForExit();
                        mapped = map.ExitCode == 0 && Directory.Exists(alias + ":\\");
                    }
                    if (mapped)
                    {
                        Ensure(BoardPaths.BaseProblem(alias + ":\\") != null, "SUBST drive base accepted");
                        Rejects(home, alias + ":\\", "SUBST drive base");
                        Ensure(BoardPaths.ReadBase(home) == chosenBase, "SUBST rejection changed the saved preference");
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
                finally
                {
                    if (mapped)
                    {
                        try
                        {
                            using var unmap = Process.Start(new ProcessStartInfo("cmd.exe", "/c subst " + alias + ": /D")
                            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                            unmap?.WaitForExit();
                        }
                        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
                    }
                }
            }
        }
        finally { temp.Delete(true); }
        Console.WriteLine("PASS board copy preference default/save/reset, validation, old-copy protection, layout and private ACL");
    }
}
