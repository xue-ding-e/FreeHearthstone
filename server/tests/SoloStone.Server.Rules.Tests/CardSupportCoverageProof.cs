using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using SoloStone.ClientSetup;

// Offline, data-driven coverage gate for every collectible Wild printing known to the
// pinned card facts and constructed identity table. No external client file, network
// access, player profile or hand-maintained list of supported cards is consulted.
//
// The inventory is compiled under the active ArenaCardPool catalog (violet-hold by
// default, black-empire for the release build), so each catalog has its own baseline.
//
// Three independent things are checked, and they fail differently:
//   1. EFFECT GAPS (baselineable): a collectible normal printing whose executable script
//      does not exist yet (`card.Implemented == false`). Server Wild admission and the
//      assistant both report it as missing; it is tracked in the reviewed baseline TSV.
//   2. ADMISSION/PARITY BUGS (never baselineable, always fail): a card that *is*
//      implemented but is hidden from the Wild pool, a pool entry that is not a real
//      implemented printing, Standard cards missing from Wild, a stored deck that the
//      server's own `RulesetCatalog.Validate` or `DeckInspection` rejects, or an
//      assistant index whose flags/reasons disagree with the authoritative pools.
//   3. BASELINE DRIFT: untracked new gaps fail the ratchet; `--card-coverage-audit`
//      additionally requires the baseline to be exact (no resolved/stale rows).
//
// The default `--card-coverage` is the ratchet used by the `server-rules` suite: known
// debt in the baseline is allowed, a newly appearing unsupported printing fails the
// suite. `--card-coverage-strict` demands zero rule gaps (the "all cards" goal).
// `--card-coverage-audit` is the release/integration audit: exact baseline + full
// parity; `--card-coverage-index <arena-card-index.tsv>` checks a built assistant index;
// `--card-coverage-report <dir>` writes the machine-readable full inventory and gap
// report. Regenerate the baseline ONLY after reviewing a data update or intentionally
// changing support:
//   dotnet run --project server/tests/SoloStone.Server.Rules.Tests -c Release -- \
//     --write-card-coverage-baseline <path-to-card-coverage-baseline.<meta>.tsv>
internal static class CardSupportCoverageProof
{
    private const string HeaderPrefix = "# card-coverage-baseline-v1\t";
    private const string ReportSchema = "card-coverage-report-v1";
    private static string Catalog => OfflinePoolPolicy.Load().ActiveMetaId;
    private static string Header => HeaderPrefix + Catalog;
    private static string DefaultFileName => "card-coverage-baseline." + Catalog + ".tsv";

    // Bit layout shared with installer/ArenaCardIndex/Program.cs and the assistant's
    // CardLookup (shared/DeckIndex/CardLookup.cs). Keep these in sync;
    // --card-coverage-index validates the real built TSV against the pools below.
    private const int FlagStandard = 1, FlagWild = 2, FlagCompanion = 4, FlagImplemented = 8,
        FlagSideboard = 16, FlagPrinting = 32, FlagPortrait = 64, FlagEquivalent = 128, FlagDifferent = 256;

    private const string ReasonPortrait = "英雄外观不能作为套牌卡牌";
    private const string ReasonDifferent = "此印刷版本效果有差异";
    private const string ReasonEffectPending = "可收藏，卡效待补";

    private sealed record Row(string Kind, int Dbf, string Id, string Detail);
    private sealed record DeckBuild(bool Ok, string Error, string[] Cards, Dictionary<string, string[]> Sideboards);

    private sealed class Inventory
    {
        public Card[] Printings;
        public HashSet<int> WildDbfs = new();
        public HashSet<int> StandardDbfs = new();
        public Dictionary<string, Card[]> WildPools = new(StringComparer.Ordinal);
        public Dictionary<string, Card[]> StandardPools = new(StringComparer.Ordinal);
        public Row[] Gaps;
        public Row[] Conflicts;
        public Row[] EquivalentAliases;
        public string[] MissingIdentityTargets;
        public List<string> ParityFailures = new();
        public List<string> ServerRejections = new();
        public List<string> AssistantMismatches = new();
        public Dictionary<string, string> WildValidation = new(StringComparer.Ordinal);
        public Dictionary<string, string> StandardValidation = new(StringComparer.Ordinal);
        public Dictionary<int, int> Flags = new();
        public int StandardValidated;
        public int WildValidated;
        public int AliasesValidated;
    }

    public static void Run(RulesetCatalog catalog, bool strict = false, string baselinePath = null, bool audit = false)
    {
        baselinePath ??= Environment.GetEnvironmentVariable("HOU_CARD_COVERAGE_BASELINE");
        baselinePath ??= Path.Combine(AppContext.BaseDirectory, DefaultFileName);
        var inv = Inspect(catalog);
        if (inv.MissingIdentityTargets.Length > 0)
            throw new InvalidOperationException("card-coverage: constructed identities without a loaded engine definition: " +
                string.Join(", ", inv.MissingIdentityTargets.Take(25)));
        ReportParity(inv);
        var baseline = ReadBaseline(baselinePath);
        var baselineGaps = baseline.Where(r => r.Kind == "gap").ToDictionary(r => r.Id, StringComparer.Ordinal);
        var baselineConflicts = baseline.Where(r => r.Kind == "conflict").ToDictionary(r => r.Id, StringComparer.Ordinal);
        var currentGaps = inv.Gaps.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var currentConflicts = inv.Conflicts.ToDictionary(r => r.Id, StringComparer.Ordinal);
        var newGaps = inv.Gaps.Where(r => !baselineGaps.TryGetValue(r.Id, out var b) || b.Dbf != r.Dbf).ToArray();
        var newConflicts = inv.Conflicts.Where(r => !baselineConflicts.TryGetValue(r.Id, out var b) || b.Dbf != r.Dbf || b.Detail != r.Detail).ToArray();
        var resolved = baselineGaps.Values.Where(r => !currentGaps.ContainsKey(r.Id)).ToArray();
        var topSets = inv.Gaps.GroupBy(r => r.Detail).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.Key + "=" + g.Count()).ToArray();
        Console.WriteLine("card-coverage inventory [" + Catalog + "]: collection=" + inv.Printings.Length + " wild_playable=" + inv.WildDbfs.Count +
            " rule_gaps=" + inv.Gaps.Length + " conflicts=" + inv.Conflicts.Length + " baseline=" + baseline.Length);
        Console.WriteLine("card-coverage remaining gaps by set: " + string.Join(" ", topSets.Take(12)));
        foreach (var row in resolved.Take(25))
            Console.WriteLine("RESOLVED_SINCE_BASELINE dbf=" + row.Dbf + " id=" + row.Id + " set=" + row.Detail);
        if (resolved.Length > 0)
            Console.WriteLine("card-coverage: " + resolved.Length + " baseline cards are now supported; regenerate the baseline to lock in the progress.");
        if (newGaps.Length > 0 || newConflicts.Length > 0)
        {
            foreach (var row in newGaps.Take(40))
                Console.WriteLine("NEW_UNSUPPORTED dbf=" + row.Dbf + " id=" + row.Id + " name=" + NameOf(row.Id) + " set=" + row.Detail);
            foreach (var row in newConflicts.Take(40))
                Console.WriteLine("NEW_IDENTITY_CONFLICT dbf=" + row.Dbf + " id=" + row.Id + " target=" + row.Detail);
            throw new InvalidOperationException("card-coverage: " + newGaps.Length + " newly unsupported collectible card(s) and " +
                newConflicts.Length + " new identity conflict(s) are not in the baseline. Implement their effects and dependencies, or explicitly review and regenerate the baseline.");
        }
        if (audit && resolved.Length > 0)
            throw new InvalidOperationException("card-coverage audit: baseline is stale; " + resolved.Length +
                " supported card(s) are still listed as gaps. Regenerate the baseline with --write-card-coverage-baseline.");
        if (strict)
        {
            if (inv.Gaps.Length > 0)
            {
                foreach (var row in inv.Gaps.Take(40))
                    Console.WriteLine("UNSUPPORTED dbf=" + row.Dbf + " id=" + row.Id + " name=" + NameOf(row.Id) + " set=" + row.Detail);
                throw new InvalidOperationException("card-coverage strict: " + inv.Gaps.Length +
                    " collectible Wild printing(s) still lack a complete executable effect or dependency (see " + DefaultFileName + ").");
            }
            if (inv.Conflicts.Length != 0)
                throw new InvalidOperationException("card-coverage strict: unimplemented historical printings: " +
                    string.Join(", ", inv.Conflicts.Select(c => c.Id)));
            Console.WriteLine("PASS card-coverage strict: " + inv.Printings.Length + " independent Wild definitions and " +
                inv.EquivalentAliases.Length + " equivalent printings, zero unresolved conflicts");
            return;
        }
        if (audit)
            Console.WriteLine("PASS card-coverage audit: exact baseline, parity and server validation verified for " + inv.Printings.Length + " printings");
        Console.WriteLine("PASS card-coverage ratchet: new_gaps=0 new_conflicts=0 known_rule_gaps=" + inv.Gaps.Length +
            " resolved_since_baseline=" + resolved.Length + " intentional_conflicts=" + inv.Conflicts.Length);
    }

    public static void WriteBaseline(RulesetCatalog catalog, string path)
    {
        var inv = Inspect(catalog);
        ReportParity(inv);
        if (inv.MissingIdentityTargets.Length > 0)
            throw new InvalidOperationException("card-coverage: cannot write baseline with missing identity targets: " +
                string.Join(", ", inv.MissingIdentityTargets.Take(25)));
        var lines = new List<string>
        {
            Header,
            "# Known unimplemented/unadmitted collectible Wild printings, from the pinned engine facts and constructed identities.",
            "# gap<TAB>dbf<TAB>id<TAB>set    conflict<TAB>dbf<TAB>id<TAB>target",
        };
        lines.AddRange(inv.Gaps.OrderBy(r => r.Dbf).ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => "gap\t" + r.Dbf + "\t" + r.Id + "\t" + r.Detail));
        lines.AddRange(inv.Conflicts.OrderBy(r => r.Dbf).ThenBy(r => r.Id, StringComparer.Ordinal)
            .Select(r => "conflict\t" + r.Dbf + "\t" + r.Id + "\t" + r.Detail));
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, string.Join("\n", lines) + "\n", new System.Text.UTF8Encoding(false));
        Console.WriteLine("card-coverage baseline written: " + full + " rule_gaps=" + inv.Gaps.Length + " conflicts=" + inv.Conflicts.Length);
    }

    // Writes a deterministic, machine-readable full inventory and gap report. Names are
    // the pinned engine facts (English) unless the localized official catalog is embedded
    // in the Rules assembly, in which case the verified official name is used.
    public static void WriteReport(RulesetCatalog catalog, string directory)
    {
        var inv = Inspect(catalog);
        if (inv.MissingIdentityTargets.Length > 0)
            throw new InvalidOperationException("card-coverage: constructed identities without a loaded engine definition: " +
                string.Join(", ", inv.MissingIdentityTargets.Take(25)));
        ReportParity(inv);
        Directory.CreateDirectory(directory);
        string meta = Catalog;
        var bySet = inv.Printings.GroupBy(c => SetCode(c.Set)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new { set = g.Key, collection = g.Count(), admitted = g.Count(c => inv.WildDbfs.Contains(c.AssetId)), gaps = g.Count(c => !inv.WildDbfs.Contains(c.AssetId)) }).ToArray();
        var byType = inv.Printings.GroupBy(c => c.Type.ToString()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new { type = g.Key, collection = g.Count(), admitted = g.Count(c => inv.WildDbfs.Contains(c.AssetId)), gaps = g.Count(c => !inv.WildDbfs.Contains(c.AssetId)) }).ToArray();
        var byClass = inv.Printings.GroupBy(ClassName).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new { @class = g.Key, collection = g.Count(), admitted = g.Count(c => inv.WildDbfs.Contains(c.AssetId)), gaps = g.Count(c => !inv.WildDbfs.Contains(c.AssetId)) }).ToArray();
        var gapRecords = inv.Gaps.Select(r => GapRecord(inv, ConstructedPrintings.Current(Cards.FromId(r.Id)), r.Detail)).ToArray();
        var allRecords = inv.Printings.Select(c => GapRecord(inv, c, SetCode(c.Set))).ToArray();
        object RowJson(ReportGap g) => new
        {
            dbf = g.Dbf, id = g.Id, name = g.Name, @class = g.Class, type = g.Type, rarity = g.Rarity, set = g.Set, setId = g.SetId,
            gapReason = g.GapReason, offlineCollection = g.OfflineCollection, offlineEnginePlayable = g.OfflineEnginePlayable,
            serverWildAdmitted = g.ServerWildAdmitted, serverStandardAdmitted = g.ServerStandardAdmitted,
            serverValidate = g.ServerValidate, assistantReason = g.AssistantReason, text = g.Text
        };
        var gapRows = gapRecords.Select(RowJson).ToArray();
        var allRows = allRecords.Select(RowJson).ToArray();
        var conflicts = inv.Conflicts.Select(r => new { dbf = r.Dbf, id = r.Id, set = ConflictSet(r.Id), target = r.Detail, reason = "intentional_printing_conflict", assistant = ReasonDifferent }).ToArray();
        var aliases = inv.EquivalentAliases.Select(r =>
        {
            var target = ConstructedPrintings.Current(Cards.FromId(r.Detail));
            bool admitted = target != null && inv.WildDbfs.Contains(target.AssetId);
            return new { dbf = r.Dbf, id = r.Id, targetDbf = target?.AssetId ?? 0, target = target?.Id ?? r.Detail, admitted, reason = admitted ? "admitted_via_target" : "blocked_by_target_gap" };
        }).ToArray();
        var report = new
        {
            schema = ReportSchema,
            constructedBuild = ConstructedPrintings.Build,
            catalog = meta,
            collection = inv.Printings.Length,
            wildAdmitted = inv.WildDbfs.Count,
            standardAdmitted = inv.StandardDbfs.Count,
            effectGaps = inv.Gaps.Length,
            gatingMismatches = inv.ParityFailures.Count,
            serverRejected = inv.ServerRejections.Count,
            assistantMismatches = inv.AssistantMismatches.Count,
            intentionalConflicts = inv.Conflicts.Length,
            equivalentAliases = inv.EquivalentAliases.Length,
            equivalentAliasesAdmitted = aliases.Count(a => a.admitted),
            equivalentAliasesBlocked = aliases.Count(a => !a.admitted),
            equivalentDecksValidated = inv.AliasesValidated,
            wildDecksValidated = inv.WildValidated,
            standardDecksValidated = inv.StandardValidated,
            gapReason = "effect_not_implemented",
            notes = new[]
            {
                "collection: normal collectible Wild printings in the pinned engine facts (WildCatalog.IsPrinting).",
                "offlineCollection=true identifies a known collection printing. Ownership, local expansion availability and native display are tested separately.",
                "offlineEnginePlayable mirrors the plugin/offline-engine Wild admission (WildCatalog.IsConstructed) and equals serverWildAdmitted for every printing.",
                "serverWildAdmitted means the card is in the union of authoritative RulesetCatalog.CardPool(WildRanked, hero) over all playable heroes.",
                "serverValidate=ok means a complete legal deck containing the card was accepted by RulesetCatalog.Validate and DeckInspection.Inspect.",
                "assistantReason is the CardLookup.Reason text for a Wild-format deck; empty means the assistant accepts the card.",
                "Distinct historical printings require their own rules. Conflicts without a verified definition are rejected with '此印刷版本效果有差异'."
            },
            bySet,
            byType,
            byClass,
            gaps = gapRows,
            conflicts,
            aliases,
            inventory = allRows
        };
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        string jsonPath = Path.Combine(directory, "card-coverage-report." + meta + ".json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, options) + "\n", new UTF8Encoding(false));
        string tsvPath = Path.Combine(directory, "card-coverage-gaps." + meta + ".tsv");
        var tsv = new StringBuilder();
        tsv.AppendLine("DBF\tID\tName\tClass\tType\tRarity\tSetCode\tSetId\tGapReason\tOfflineCollection\tOfflineEnginePlayable\tServerWildAdmitted\tAssistantReason\tText");
        foreach (var row in gapRecords)
            tsv.AppendLine(string.Join("\t", row.Dbf, row.Id, Clean(row.Name), row.Class, row.Type, row.Rarity, row.Set, row.SetId,
                row.GapReason, row.OfflineCollection ? "true" : "false", row.OfflineEnginePlayable ? "true" : "false",
                row.ServerWildAdmitted ? "true" : "false", row.AssistantReason, Clean(row.Text)));
        File.WriteAllText(tsvPath, tsv.ToString(), new UTF8Encoding(false));
        WritePrintingProfiles(directory, meta, inv);
        Console.WriteLine("card-coverage report written: " + jsonPath);
        Console.WriteLine("card-coverage gap list written: " + tsvPath + " rows=" + gapRecords.Length);
        Console.WriteLine("card-coverage parity [" + meta + "]: printings=" + inv.Printings.Length + " wild_admitted=" + inv.WildDbfs.Count +
            " standard_admitted=" + inv.StandardDbfs.Count + " effect_gaps=" + inv.Gaps.Length + " gating_mismatches=" + inv.ParityFailures.Count +
            " server_rejected=" + inv.ServerRejections.Count + " assistant_mismatches=" + inv.AssistantMismatches.Count +
            " wild_decks_validated=" + inv.WildValidated + " standard_decks_validated=" + inv.StandardValidated +
            " conflicts=" + inv.Conflicts.Length + " equivalent_aliases=" + inv.EquivalentAliases.Length +
            " aliases_admitted=" + aliases.Count(a => a.admitted));
    }

    // All physical 258741 printings, including the equivalent IDs absent from Cards.All.
    // Stable numerical fields let an independent offline check compare the actual game
    // definitions with a supplied public snapshot without bundling its translated text.
    private static void WritePrintingProfiles(string directory, string meta, Inventory inv)
    {
        var rows = inv.Printings.Concat(inv.EquivalentAliases.Select(r =>
            ConstructedPrintings.Current(ConstructedIds.DeckPrinting(r.Dbf)))).OrderBy(c => c.AssetId);
        using var output = new StreamWriter(Path.Combine(directory, "printing-profiles." + meta + ".tsv"), false, new UTF8Encoding(false));
        output.WriteLine($"printing-profiles-v1\t{ConstructedPrintings.Build}\t{meta}");
        output.WriteLine("DBF\tID\tType\tClasses\tCost\tAttack\tHealth\tDurability\tRaces\tOverload\tRarity\tArmor\tSpellSchool\tImplemented\tWild\tStandard\tRulesID");
        foreach (var c in rows)
        {
            var key = ConstructedIds.Lookup(c.AssetId) is { Equivalent: true } alias ? alias.TargetDbf : c.AssetId;
            var races = string.Join("+", c.Races.Where(r => r != Race.INVALID).Select(r => r.ToString()).Order(StringComparer.Ordinal));
            output.WriteLine(string.Join("\t", c.AssetId, c.Id, c.Type, ClassName(c), c.Cost, c.ATK, c.Health,
                c[GameTag.DURABILITY], races, c.Overload, c.Rarity, c[GameTag.ARMOR], c[GameTag.SPELL_SCHOOL], c.Implemented ? 1 : 0,
                inv.WildDbfs.Contains(key) ? 1 : 0, inv.StandardDbfs.Contains(key) ? 1 : 0, Cards.FromAssetId(key).Id));
        }
    }

    // Validates an actual `arena-card-index.tsv` produced by installer/ArenaCardIndex:
    // every row, DBF, admission/implementation/printing flag and the assistant reason text
    // must agree with the authoritative pools of this build. Release builds pass the
    // index generated with `-p:ArenaCardPool=black-empire`.
    public static void VerifyIndex(RulesetCatalog catalog, string indexPath)
    {
        var inv = Inspect(catalog);
        ReportParity(inv);
        var expected = new Dictionary<int, (string Id, int Flags, string Reason)>();
        var engineByDbf = Cards.All.Where(c => c.AssetId > 0 && Cards.FromAssetId(c.AssetId)?.Id == c.Id)
            .OrderBy(c => c.AssetId).ToDictionary(c => c.AssetId);
        foreach (var card in engineByDbf.Values)
            expected[card.AssetId] = (card.Id, IndexFlags(card, inv.StandardDbfs.Contains(card.AssetId), inv.WildDbfs.Contains(card.AssetId)),
                AssistantReason(IndexFlags(card, inv.StandardDbfs.Contains(card.AssetId), inv.WildDbfs.Contains(card.AssetId)), format: 1));
        foreach (var row in ConstructedIds.All.OrderBy(v => v.Dbf))
        {
            if (engineByDbf.ContainsKey(row.Dbf))
            {
                if (engineByDbf[row.Dbf].Id != row.Id)
                    throw new InvalidOperationException("card-coverage index: conflicting identity for dbf " + row.Dbf);
                continue;
            }
            var target = row.TargetCard() ?? throw new InvalidOperationException("card-coverage index: missing target " + row.Id);
            int flags = row.Portrait ? FlagPortrait : row.Equivalent ? FlagEquivalent : FlagDifferent;
            string reason = row.Portrait ? ReasonPortrait : row.Equivalent ? AssistantReason(flags | 32, 1) : ReasonDifferent;
            if (row.Equivalent)
            {
                flags |= (inv.StandardDbfs.Contains(target.AssetId) ? FlagStandard : 0) | (inv.WildDbfs.Contains(target.AssetId) ? FlagWild : 0) |
                    (target.Implemented ? FlagImplemented : 0) | (DeckbuildingRules.HasSideboard(target.Id) ? FlagSideboard : 0) | FlagPrinting;
                reason = AssistantReason(flags, 1);
            }
            expected[row.Dbf] = (row.Id, flags, reason);
        }
        var rows = new Dictionary<int, (string Id, string Class, int Set, int Flags, string Name)>();
        using (var input = new StreamReader(indexPath, new UTF8Encoding(false, true)))
        {
            string header = input.ReadLine();
            if (header != "arena-card-index-v1\t" + Catalog)
                throw new InvalidOperationException("card-coverage index: header '" + header + "' does not match active catalog '" + Catalog + "'.");
            while (input.ReadLine() is string line)
            {
                var f = line.Split('\t');
                if (f.Length != 6 || !int.TryParse(f[0], out int dbf) || !int.TryParse(f[3], out int set) || !int.TryParse(f[4], out int flags))
                    throw new InvalidDataException("card-coverage index: malformed row: " + line);
                if (!rows.TryAdd(dbf, (f[1], f[2], set, flags, f[5])))
                    throw new InvalidDataException("card-coverage index: duplicate DBF " + dbf);
            }
        }
        var failures = new List<string>();
        using var desktopStream = File.OpenRead(indexPath);
        var desktop = new CardLookup(desktopStream);
        foreach (var (dbf, want) in expected.OrderBy(p => p.Key))
        {
            if (!rows.TryGetValue(dbf, out var got)) { failures.Add("MISSING_INDEX_ROW dbf=" + dbf + " id=" + want.Id); continue; }
            if (got.Id != want.Id || got.Flags != want.Flags)
                failures.Add("INDEX_FLAG_MISMATCH dbf=" + dbf + " id=" + want.Id + " expected_id=" + want.Id + " actual_id=" + got.Id +
                    " expected_flags=" + want.Flags + " actual_flags=" + got.Flags + " reason=" + want.Reason);
        }
        foreach (int dbf in rows.Keys.Where(d => !expected.ContainsKey(d)))
            failures.Add("UNEXPECTED_INDEX_ROW dbf=" + dbf + " id=" + rows[dbf].Id);
        CheckDesktopSelections(desktop, failures);
        // Every collectible printing must be present, be marked as a printing, and its
        // reason must be empty exactly when it is admitted for Wild play.
        foreach (var card in inv.Printings)
        {
            if (!rows.TryGetValue(card.AssetId, out var got)) { failures.Add("MISSING_PRINTING dbf=" + card.AssetId + " id=" + card.Id); continue; }
            if ((got.Flags & FlagPrinting) == 0) failures.Add("NOT_MARKED_PRINTING dbf=" + card.AssetId + " id=" + card.Id);
            string reason = AssistantReason(got.Flags, 1);
            bool admitted = inv.WildDbfs.Contains(card.AssetId);
            if (admitted && reason.Length != 0) failures.Add("ASSISTANT_HIDES_ADMITTED dbf=" + card.AssetId + " id=" + card.Id + " reason=" + reason);
            if (!admitted && card.Implemented) failures.Add("ADMISSION_GAP dbf=" + card.AssetId + " id=" + card.Id + " reason=" + reason);
            if (!admitted && !card.Implemented && reason != ReasonEffectPending)
                failures.Add("ASSISTANT_REASON_MISMATCH dbf=" + card.AssetId + " id=" + card.Id + " reason=" + reason);
        }
        PrintParity(inv);
        if (failures.Count > 0)
        {
            foreach (string failure in failures.Take(40)) Console.WriteLine(failure);
            throw new InvalidOperationException("card-coverage index: " + failures.Count + " mismatch(es) between " + indexPath + " and catalog " + Catalog + ".");
        }
        Console.WriteLine("PASS card-coverage index: " + rows.Count + " rows, " + inv.Printings.Length + " printings and " + inv.WildDbfs.Count +
            " Wild-admitted cards match " + indexPath + " [" + Catalog + "]");
    }

    private static void CheckDesktopSelections(CardLookup desktop, List<string> failures)
    {
        using (var inputs = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "latest-wild-decks.json"))))
        {
            var codes = inputs.RootElement.GetProperty("decks").EnumerateArray()
                .Select(row => row.GetProperty("code").GetString()).Append(KingsbaneFixture.Code).Append(KingsbaneFixture.HistoricalCode);
            foreach (var code in codes)
            {
                var data = DeckCodeText.TryDecode(code, strict: true);
                if (data == null || desktop.Pending(data) != 0 || desktop.Entries(data).Any(line => line.StartsWith("[")))
                    failures.Add("ASSISTANT_INVALID_DECK_STATUS hero=" + data?.Hero);
            }
        }
        var choices = Cards.All.Where(c => DeckbuildingRules.Eligible(DeckbuildingRules.Zilliax, c, FormatType.FT_WILD)).ToArray();
        var modules = choices.Where(ZilliaxRules.IsModule).ToArray();
        var art = choices.Where(ZilliaxRules.IsArt).ToArray();
        if (modules.Length != 8 || art.Length != 8) failures.Add("COMPONENT_CENSUS");
        int owner = Cards.FromId(DeckbuildingRules.Zilliax).AssetId;
        int valid = 0;
        foreach (var piece in art)
        foreach (var first in modules)
        foreach (var second in modules.Where(c => c.AssetId >= first.AssetId))
        {
            var picks = new[] { first, second, piece };
            bool accepted = ZilliaxRules.CompleteSelection(picks.Select(c => c.Id));
            var data = new DeckCodeData { Format = 1, Hero = KingsbaneFixture.Hero, Cards = new() { (owner, 1) },
                Sideboards = picks.Select(c => (c.AssetId, 1, owner)).ToList() };
            if (accepted) valid++;
            if ((desktop.Pending(data) == 0) != accepted)
                failures.Add("COMPONENT_PARITY " + string.Join(",", picks.Select(c => c.Id)));
        }
        if (valid != 224) failures.Add("COMPONENT_COUNT expected=224 actual=" + valid);
        if (failures.Count == 0) Console.WriteLine("PASS desktop index: 17 feedback decks, two Kingsbane printings and 224 module/art combinations");
    }

    private sealed record ReportCard(int Dbf, string Id, string Name, string @Class, string Type, string Rarity, string Set, int SetId,
        bool Implemented, bool InWildPool, bool InStandardPool, int Flags, string ServerValidate, string AssistantReason);
    private sealed record ReportGap(int Dbf, string Id, string Name, string @Class, string Type, string Rarity, string Set, int SetId,
        string GapReason, bool OfflineCollection, bool OfflineEnginePlayable, bool ServerWildAdmitted, bool ServerStandardAdmitted,
        string ServerValidate, string AssistantReason, string Text);

    private static ReportCard CardRecord(Inventory inv, Card card, string set)
    {
        int flags = inv.Flags.TryGetValue(card.AssetId, out int f) ? f : 0;
        return new(card.AssetId, card.Id, NameOf(card.Id), ClassName(card), card.Type.ToString(), card.Rarity.ToString(), set, (int)card.Set,
            card.Implemented, inv.WildDbfs.Contains(card.AssetId), inv.StandardDbfs.Contains(card.AssetId), flags,
            inv.WildValidation.TryGetValue(card.Id, out var validation) ? validation : "not_checked",
            AssistantReason(flags, 1));
    }

    private static ReportGap GapRecord(Inventory inv, Card card, string set)
    {
        var rec = CardRecord(inv, card, set);
        bool gap = !rec.InWildPool;
        return new(rec.Dbf, rec.Id, rec.Name, rec.Class, rec.Type, rec.Rarity, rec.Set, rec.SetId,
            gap ? "effect_not_implemented" : "none", true, WildCatalog.IsConstructed(card.Id), rec.InWildPool, rec.InStandardPool,
            rec.ServerValidate, rec.AssistantReason, card.Text ?? "");
    }

    private static string ConflictSet(string id)
    {
        // Conflicts are historical Core printings kept as distinct identities; the engine set
        // is not loaded for them, so use the public prefix family for triage.
        return id.StartsWith("CORE_", StringComparison.Ordinal) ? "CORE_HIDDEN" : "UNKNOWN";
    }

    private static string Clean(string value) => string.Concat((value ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Where(c => !char.IsControl(c))).Trim();

    private static Inventory Inspect(RulesetCatalog catalog)
    {
        var inv = new Inventory();
        foreach (string hero in RulesetCatalog.Heroes(MatchMode.StandardRanked))
        {
            var pool = RulesetCatalog.CardPool(MatchMode.StandardRanked, hero, new RoomRulesDto()).ToArray();
            inv.StandardPools[hero] = pool;
            foreach (var card in pool) inv.StandardDbfs.Add(card.AssetId);
        }
        foreach (string hero in RulesetCatalog.Heroes(MatchMode.WildRanked))
        {
            var pool = RulesetCatalog.CardPool(MatchMode.WildRanked, hero, new RoomRulesDto()).ToArray();
            inv.WildPools[hero] = pool;
            foreach (var card in pool) inv.WildDbfs.Add(card.AssetId);
        }
        // Mirrors installer/ArenaCardIndex: collection is every normal collectible printing
        // definition; playable is the union of the authoritative Wild ranked pools.
        inv.Printings = Cards.All
            .Where(c => c.AssetId > 0 && Cards.FromAssetId(c.AssetId)?.Id == c.Id && WildCatalog.IsPrinting(c))
            .Select(ConstructedPrintings.Current)
            .OrderBy(c => c.AssetId).ToArray();
        inv.Gaps = inv.Printings.Where(c => !inv.WildDbfs.Contains(c.AssetId))
            .Select(c => new Row("gap", c.AssetId, c.Id, SetCode(c.Set))).ToArray();
        inv.Conflicts = ConstructedIds.All.Where(r => !r.Portrait && !r.Equivalent)
            .OrderBy(r => r.Dbf).Select(r => new Row("conflict", r.Dbf, r.Id, r.Target)).ToArray();
        inv.EquivalentAliases = ConstructedIds.All.Where(r => r.Equivalent)
            .OrderBy(r => r.Dbf).Select(r => new Row("equivalent", r.Dbf, r.Id, r.Target)).ToArray();
        inv.MissingIdentityTargets = ConstructedIds.All.Where(r => r.TargetCard() == null)
            .Select(r => r.Id + "(" + r.Dbf + "->" + r.TargetDbf + ")").ToArray();
        foreach (var card in inv.Printings)
            inv.Flags[card.AssetId] = IndexFlags(card, inv.StandardDbfs.Contains(card.AssetId), inv.WildDbfs.Contains(card.AssetId));
        CheckParity(catalog, inv);
        ServerValidateAll(inv, MatchMode.WildRanked, inv.WildPools, inv.WildDbfs, inv.ServerRejections);
        ServerValidateAll(inv, MatchMode.StandardRanked, inv.StandardPools, inv.StandardDbfs, inv.ServerRejections);
        return inv;
    }

    private static int IndexFlags(Card card, bool standard, bool wild) =>
        (ConstructedIds.Lookup(card.AssetId)?.Portrait == true ? FlagPortrait : 0) |
        (standard ? FlagStandard : 0) | (wild ? FlagWild : 0) |
        (FabledRules.IsCompanion(card.Id) ? FlagCompanion : 0) | (card.Implemented ? FlagImplemented : 0) |
        (DeckbuildingRules.HasSideboard(card.Id) ? FlagSideboard : 0) | (WildCatalog.IsPrinting(card) ? FlagPrinting : 0) |
        (DeckbuildingRules.Eligible(DeckbuildingRules.Zilliax, card, FormatType.FT_WILD)
            ? ZilliaxRules.IsModule(card) ? CardLookup.Module : CardLookup.Art : 0);

    private static string AssistantReason(int flags, int format) => CardLookup.PrintingReason(flags, format);

    // Pure logic parity, independent of validation: offline-engine Wild playability and
    // server Wild admission must be identical for every printing, pool entries must be
    // implemented printings, Standard must be a subset of Wild, and the assistant's
    // derived reason must be empty for every admitted card and "可收藏，卡效待补" for
    // every effect gap. These failures can never be waived by the baseline.
    private static void CheckParity(RulesetCatalog catalog, Inventory inv)
    {
        string Fail(string text)
        {
            inv.ParityFailures.Add(text);
            if (text.StartsWith("ASSISTANT_", StringComparison.Ordinal) || text.StartsWith("ALIAS_HIDDEN", StringComparison.Ordinal))
                inv.AssistantMismatches.Add(text);
            return text;
        }
        foreach (var card in inv.Printings)
        {
            bool offlinePlayable = WildCatalog.IsConstructed(card.Id);
            bool serverAdmitted = inv.WildDbfs.Contains(card.AssetId);
            if (card.Implemented && !serverAdmitted)
                Fail("GATING_MISMATCH dbf=" + card.AssetId + " id=" + card.Id + " implemented card is not in the Wild pool");
            if (offlinePlayable != serverAdmitted)
                Fail("OFFLINE_SERVER_MISMATCH dbf=" + card.AssetId + " id=" + card.Id + " offline_engine_playable=" + offlinePlayable + " server_wild_admitted=" + serverAdmitted);
            if (!card.Implemented && serverAdmitted)
                Fail("POOL_LEAK dbf=" + card.AssetId + " id=" + card.Id + " unimplemented card is in the Wild pool");
            var lookup = ConstructedIds.Lookup(card.AssetId);
            if (lookup != null && !lookup.Equivalent)
                Fail("IDENTITY_MISMATCH dbf=" + card.AssetId + " id=" + card.Id + " engine printing classified as " + (lookup.Portrait ? "portrait" : "different printing"));
            int flags = inv.Flags[card.AssetId];
            string reason = AssistantReason(flags, 1);
            if (serverAdmitted && reason.Length != 0) Fail("ASSISTANT_HIDES_ADMITTED dbf=" + card.AssetId + " id=" + card.Id + " reason=" + reason);
            if (!serverAdmitted && !card.Implemented && reason != ReasonEffectPending)
                Fail("ASSISTANT_REASON_MISMATCH dbf=" + card.AssetId + " id=" + card.Id + " reason=" + reason);
            if (((flags & FlagWild) != 0) != serverAdmitted) Fail("INDEX_WILD_FLAG_MISMATCH dbf=" + card.AssetId + " id=" + card.Id);
            if (((flags & FlagStandard) != 0) != inv.StandardDbfs.Contains(card.AssetId)) Fail("INDEX_STANDARD_FLAG_MISMATCH dbf=" + card.AssetId + " id=" + card.Id);
            if (((flags & FlagImplemented) != 0) != card.Implemented) Fail("INDEX_IMPLEMENTED_FLAG_MISMATCH dbf=" + card.AssetId + " id=" + card.Id);
            if ((flags & FlagPrinting) == 0) Fail("INDEX_PRINTING_FLAG_MISMATCH dbf=" + card.AssetId + " id=" + card.Id);
        }
        foreach (string hero in inv.WildPools.Keys)
            foreach (var card in inv.WildPools[hero])
                if (!WildCatalog.IsPrinting(card) || !card.Implemented || !WildCatalog.IsConstructed(card.Id))
                    Fail("POOL_LEAK dbf=" + card.AssetId + " id=" + card.Id + " hero=" + hero + " is not an implemented printing");
        foreach (int dbf in inv.StandardDbfs.Where(d => !inv.WildDbfs.Contains(d)))
            Fail("STANDARD_NOT_WILD dbf=" + dbf + " id=" + (Cards.FromAssetId(dbf)?.Id ?? "?") + " is Standard-admitted but not Wild-admitted");
        foreach (var card in inv.StandardDbfs.Select(d => ConstructedPrintings.Current(Cards.FromAssetId(d))).Where(c => c != null))
            if (!card.Implemented) Fail("POOL_LEAK_STANDARD dbf=" + card.AssetId + " id=" + card.Id + " unimplemented card is in the Standard pool");
        // Equivalent historical printings inherit the target's admission. An alias whose
        // target is an effect gap is collection-only until the target is implemented; it is
        // not a separate implementation gap (and must not be silently dropped).
        foreach (var alias in inv.EquivalentAliases)
        {
            var target = ConstructedPrintings.Current(Cards.FromId(alias.Detail));
            if (target == null) { Fail("ALIAS_TARGET_MISSING id=" + alias.Id + " target=" + alias.Detail); continue; }
            bool admitted = inv.WildDbfs.Contains(target.AssetId);
            var printing = ConstructedPrintings.Current(ConstructedIds.DeckPrinting(alias.Dbf));
            if (printing?.Id != alias.Id || printing.AssetId != alias.Dbf || !printing.IsSameCardAs(target) ||
                printing.Implemented != target.Implemented || !ReferenceEquals(printing.Power, target.Power) ||
                WildCatalog.IsConstructed(alias.Id) != admitted)
            {
                Fail("PRINTING_MISMATCH dbf=" + alias.Dbf + " id=" + alias.Id + " target=" + alias.Detail);
                continue;
            }
            if (admitted)
            {
                var (ok, error) = TryServerAccept(MatchMode.WildRanked, printing, inv.WildPools);
                if (ok) inv.AliasesValidated++;
                else inv.ServerRejections.Add("PRINTING_REJECTED id=" + alias.Id + " error=" + error);
            }
            int flags = (inv.StandardDbfs.Contains(target.AssetId) ? FlagStandard : 0) | (admitted ? FlagWild : 0) |
                (target.Implemented ? FlagImplemented : 0) | FlagPrinting | FlagEquivalent;
            if (admitted && !target.Implemented)
                Fail("ALIAS_GATING_MISMATCH id=" + alias.Id + " target=" + alias.Detail);
            if (admitted && AssistantReason(flags, 1).Length != 0) Fail("ALIAS_HIDDEN id=" + alias.Id + " target=" + alias.Detail);
        }
    }

    private static void ServerValidateAll(Inventory inv, MatchMode mode, Dictionary<string, Card[]> pools, HashSet<int> dbfs, List<string> rejections)
    {
        int count = 0;
        var distinct = dbfs.Select(d => ConstructedPrintings.Current(Cards.FromAssetId(d)))
            .Where(c => c != null && c.Implemented && WildCatalog.IsPrinting(c)).OrderBy(c => c.AssetId).ToArray();
        foreach (var card in distinct)
        {
            var (ok, error) = TryServerAccept(mode, card, pools);
            if (ok) count++;
            else
            {
                rejections.Add("SERVER_REJECTED mode=" + mode + " dbf=" + card.AssetId + " id=" + card.Id + " error=" + error);
                (mode == MatchMode.WildRanked ? inv.WildValidation : inv.StandardValidation)[card.Id] = "rejected:" + error;
            }
            if (ok) (mode == MatchMode.WildRanked ? inv.WildValidation : inv.StandardValidation)[card.Id] = "ok";
        }
        if (mode == MatchMode.WildRanked) inv.WildValidated = count; else inv.StandardValidated = count;
    }

    private static void ReportParity(Inventory inv)
    {
        PrintParity(inv);
        if (inv.ParityFailures.Count > 0 || inv.ServerRejections.Count > 0 || inv.AssistantMismatches.Count > 0)
        {
            foreach (string failure in inv.ParityFailures.Take(40)) Console.WriteLine(failure);
            foreach (string failure in inv.ServerRejections.Take(40)) Console.WriteLine(failure);
            foreach (string failure in inv.AssistantMismatches.Take(40)) Console.WriteLine(failure);
            throw new InvalidOperationException("card-coverage parity: " + inv.ParityFailures.Count + " gating/offline-server mismatch(es), " +
                inv.ServerRejections.Count + " server rejection(s) and " + inv.AssistantMismatches.Count + " assistant mismatch(es). " +
                "These are admission/validation bugs, not effect gaps; the baseline cannot waive them.");
        }
    }

    private static void PrintParity(Inventory inv)
    {
        Console.WriteLine("card-coverage parity [" + Catalog + "]: printings=" + inv.Printings.Length + " wild_admitted=" + inv.WildDbfs.Count +
            " standard_admitted=" + inv.StandardDbfs.Count + " effect_gaps=" + inv.Gaps.Length + " gating_mismatches=" + inv.ParityFailures.Count +
            " server_rejected=" + inv.ServerRejections.Count + " assistant_mismatches=" + inv.AssistantMismatches.Count +
            " wild_decks_validated=" + inv.WildValidated + " standard_decks_validated=" + inv.StandardValidated +
            " conflicts=" + inv.Conflicts.Length + " equivalent_aliases=" + inv.EquivalentAliases.Length +
            " equivalent_decks_validated=" + inv.AliasesValidated);
    }

    private static (bool Ok, string Error) TryServerAccept(MatchMode mode, Card target, Dictionary<string, Card[]> pools)
    {
        string last = "no playable class pool contains the card";
        var poolId = ConstructedIds.Lookup(target.AssetId) is { Equivalent: true } row ? row.Target : target.Id;
        foreach (string heroId in RulesetCatalog.Heroes(mode))
        {
            if (!pools.TryGetValue(heroId, out var pool) || !pool.Any(c => c.Id == poolId)) continue;
            var hero = RulesetCatalog.Hero(mode, heroId);
            var build = BuildDeck(mode, target, pool, hero.Class);
            if (!build.Ok) { last = "build:" + build.Error; continue; }
            var seat = new PlayerSeatSetup("coverage", "coverage", heroId, build.Cards, build.Sideboards);
            try { RulesetCatalog.Validate(mode, seat, true); }
            catch (MatchException e) { last = "validate:" + e.Code; continue; }
            catch (Exception e) { last = "validate:" + e.GetType().Name + ":" + e.Message; continue; }
            try
            {
                var preset = new PresetDto("", "card-coverage", heroId, build.Cards, build.Sideboards);
                string code = DeckCodes.Encode(mode, preset);
                var roundTrip = DeckCodes.Decode(mode, code);
                if (roundTrip.HeroId != heroId || !roundTrip.Cards.Order().SequenceEqual(preset.Cards.Order()) ||
                    (roundTrip.Sideboards?.Count ?? 0) != build.Sideboards.Count ||
                    build.Sideboards.Any(pair => roundTrip.Sideboards == null ||
                        !roundTrip.Sideboards.TryGetValue(pair.Key, out var cards) || !cards.Order().SequenceEqual(pair.Value.Order())) ||
                    DeckCodes.Encode(mode, roundTrip) != code)
                    return (false, "hero, printing or sideboard changed during round trip");
                var inspection = DeckInspection.Inspect(mode, code);
                var bad = inspection.Cards.FirstOrDefault(c => c.Problem != null);
                if (!inspection.Playable || inspection.Error != null || bad != null)
                {
                    last = "inspect:" + (inspection.Error ?? bad?.Problem ?? "blocked") + (bad != null ? ":" + bad.Id : "");
                    continue;
                }
            }
            catch (Exception e) { last = "inspect:" + e.GetType().Name + ":" + e.Message; continue; }
            return (true, "");
        }
        return (false, last);
    }

    // Builds the smallest legal complete deck that contains `target`: the target (with its
    // Fabled bundle if any), deterministic filler from the same class pool respecting copy
    // limits, rune maxima and 30/40-card size, plus valid sideboard picks when the target is
    // a supported sideboard owner. Used only to prove the server accepts the card.
    private static DeckBuild BuildDeck(MatchMode mode, Card target, Card[] pool, CardClass heroClass)
    {
        var format = RulesetCatalog.Format(mode).Format;
        var ids = new List<string>();
        var runeCards = new List<Card>();
        ids.Add(target.Id);
        runeCards.Add(target);
        foreach (string companion in FabledRules.Bundle(target.Id))
        {
            ids.Add(companion);
            runeCards.Add(Cards.FromId(companion));
        }
        int required = FabledRules.DeckSize(ids);
        if (!RuneRules.IsLegalForClass(RuneRules.FromCards(runeCards), heroClass))
            return new(false, "target violates rune limit", Array.Empty<string>(), new());
        var identityMax = pool.GroupBy(c => c.Identity).ToDictionary(g => g.Key, g => g.Min(c => c.MaxAllowedInDeck));
        var counts = new Dictionary<int, int>();
        foreach (string id in ids)
        {
            var c = Cards.FromId(id);
            counts[c.Identity] = counts.TryGetValue(c.Identity, out int n) ? n + 1 : 1;
        }
        var candidates = pool.Where(c => c.Id != target.Id && !FabledRules.IsFabled(c.Id) && !DeckbuildingRules.HasSideboard(c.Id) &&
                c[(GameTag)997] == 0 && !FabledRules.IsCompanion(c.Id))
            .OrderBy(c => c.Rarity == Rarity.LEGENDARY ? 1 : 0).ThenBy(c => c.Cost).ThenBy(c => c.AssetId).ToArray();
        foreach (var candidate in candidates)
        {
            if (ids.Count >= required) break;
            if (!identityMax.TryGetValue(candidate.Identity, out int max)) continue;
            int have = counts.TryGetValue(candidate.Identity, out int n) ? n : 0;
            if (have >= max) continue;
            if (heroClass == CardClass.DEATHKNIGHT && !RuneRules.IsLegalForClass(RuneRules.FromCards(runeCards.Append(candidate)), heroClass)) continue;
            ids.Add(candidate.Id);
            runeCards.Add(candidate);
            counts[candidate.Identity] = have + 1;
        }
        if (ids.Count < required) return new(false, "not enough filler (" + ids.Count + "/" + required + ")", Array.Empty<string>(), new());
        var sideboards = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (DeckbuildingRules.HasSideboard(target.Id))
        {
            var used = new HashSet<int>(runeCards.Select(c => c.Identity));
            var picks = SideboardPick(mode, format, target.Id, pool, heroClass, used);
            if (picks == null || picks.Length != DeckbuildingRules.SlotCount(target.Id))
                return new(false, "cannot fill sideboard for " + target.Id, Array.Empty<string>(), new());
            sideboards[target.Id] = picks;
        }
        return new(true, "", ids.ToArray(), sideboards);
    }

    private static string[] SideboardPick(MatchMode mode, FormatType format, string owner, Card[] pool, CardClass heroClass, HashSet<int> used)
    {
        int slots = DeckbuildingRules.SlotCount(owner);
        if (owner == DeckbuildingRules.Zilliax)
        {
            // Two distinct Module tokens plus one cosmetic Art Piece; these are noncollectible, so they are not in the
            // collectible class pool passed in. The authoritative engine tags decide the picks.
            var modules = Cards.All.Where(c => ZilliaxRules.IsModule(c) && c.Implemented)
                .GroupBy(c => c.Id).Select(g => g.First()).OrderBy(c => c.AssetId).Take(2).ToArray();
            var art = Cards.All.Where(c => ZilliaxRules.IsArt(c) && c.Implemented)
                .GroupBy(c => c.Id).Select(g => g.First()).OrderBy(c => c.AssetId).FirstOrDefault();
            return modules.Length == 2 && art != null ? modules.Select(c => c.Id).Append(art.Id).ToArray() : null;
        }
        if (owner == DeckbuildingRules.Underbelly)
        {
            var candidates = Cards.All.Where(c => c.AssetId > 0 && Cards.FromAssetId(c.AssetId)?.Id == c.Id &&
                    RulesetCatalog.Admitted(mode, c) && DeckbuildingRules.Eligible(owner, c, format, heroClass) &&
                    !used.Contains(c.Identity) && !DeckbuildingRules.HasSideboard(c.Id) && !FabledRules.IsFabled(c.Id) && !FabledRules.IsCompanion(c.Id))
                .OrderBy(c => c.AssetId).ToArray();
            return candidates.Length >= slots ? candidates.Take(slots).Select(c => c.Id).ToArray() : null;
        }
        var picks = pool.Where(c => c.Id != owner && !used.Contains(c.Identity) && DeckbuildingRules.Eligible(owner, c, format, heroClass) &&
                !DeckbuildingRules.HasSideboard(c.Id) && !FabledRules.IsFabled(c.Id) && !FabledRules.IsCompanion(c.Id))
            .OrderBy(c => c.AssetId).Take(slots).Select(c => c.Id).ToArray();
        return picks.Length == slots ? picks : null;
    }

    private static string NameOf(string id)
    {
        string official = OfficialCatalog.Name(id);
        if (!string.IsNullOrWhiteSpace(official) && official != id) return official;
        return Cards.TryFromId(id, out var card) && !string.IsNullOrWhiteSpace(card.Name) ? card.Name : id;
    }

    private static string ClassName(Card card) => cardsClass(card);
    private static string cardsClass(Card card)
    {
        if (card.Class != CardClass.NEUTRAL && card[GameTag.MULTIPLE_CLASSES] == 0 && card.MultiClassGroup == 0) return card.Class.ToString();
        if (card.Class == CardClass.NEUTRAL && card[GameTag.MULTIPLE_CLASSES] == 0 && card.MultiClassGroup == 0) return "NEUTRAL";
        var classes = PoolRequirement.PlayableClasses.Select(name => Enum.Parse<CardClass>(name)).Where(c => CardClassRules.IsAllowedInDeck(card, c))
            .Select(c => c.ToString()).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).ToArray();
        return classes.Length == 0 ? card.Class.ToString() : string.Join("+", classes);
    }

    // CardSet enum in the pinned engine predates some modern set numbers; use the public codes for triage.
    private static string SetCode(CardSet set) => (int)set switch
    {
        1935 => "SPACE", 1905 => "ISLAND_VACATION", 1858 => "TITANS", 1897 => "WHIZBANGS_WORKSHOP",
        1892 => "WILD_WEST", 1809 => "BATTLE_OF_THE_BANDS", 1691 => "REVENDRETH", 1776 => "RETURN_OF_THE_LICH_KING",
        1626 => "ALTERAC_VALLEY", 1466 => "DARKMOON_FAIRE", 1578 => "STORMWIND", 1525 => "THE_BARRENS",
        1658 => "THE_SUNKEN_CITY", 1898 => "WONDERS", 1635 => "LEGACY", 1810 => "CORE_HIDDEN", 1941 => "EVENT",
        1127 => "BOOMSDAY", 1130 => "DALARAN",
        _ => set.ToString(),
    };

    private static Row[] ReadBaseline(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("card-coverage baseline not found. Generate it explicitly with --write-card-coverage-baseline.", path);
        var lines = File.ReadAllLines(path);
        if (lines.Length == 0 || lines[0] != Header)
            throw new InvalidDataException("card-coverage: baseline " + path + " is not for the active catalog " + Catalog +
                " (expected header '" + Header + "').");
        var rows = new List<Row>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("#", StringComparison.Ordinal)) continue;
            var parts = line.Split('\t');
            if (parts.Length != 4 || parts[0] is not ("gap" or "conflict") || !int.TryParse(parts[1], out int dbf) ||
                dbf <= 0 || string.IsNullOrWhiteSpace(parts[2]) || string.IsNullOrWhiteSpace(parts[3]) || !seen.Add(parts[2]))
                throw new InvalidDataException("card-coverage: malformed baseline row: " + line);
            rows.Add(new Row(parts[0], dbf, parts[2], parts[3]));
        }
        return rows.ToArray();
    }
}
