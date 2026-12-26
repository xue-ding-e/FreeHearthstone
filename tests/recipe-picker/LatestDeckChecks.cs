using System.Text.Json;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// The latest official Wild deck codes supplied by the owner. Every entry is decoded from the checked-in code, its DBF
// ids are checked against the pinned official HearthstoneJSON snapshot (via the Python golden generated from it), and
// the native lossless import path must keep all 30/40 main cards and every sideboard pick. All 237 DBFs must map to the
// same card ids as the official snapshot.
internal static class LatestDeckChecks
{
    private static int checks;
    private static void Check(bool ok, string label) { if (!ok) throw new Exception("FAIL " + label); checks++; Console.WriteLine("PASS " + label); }

    private static string Root => RepoRoot.Find("tests/deck-codes/latest-wild-decks.json")
        ?? throw new Exception("FAIL fixture: tests/deck-codes/latest-wild-decks.json not found (run from the repository root or via tests/run.py)");

    private static string IdOf(int dbf) => Cards.FromAssetId(dbf)?.Id;
    private static int DbfOf(string id) => Cards.FromId(id)?.AssetId ?? 0;

    internal static int Run()
    {
        var expansion = OfflinePoolPolicy.LoadFor("black-empire");
        Check(expansion.ActiveMetaId == "black-empire" && expansion.NewestSet == "BE" &&
            expansion.Members.Count(m=>m.Set=="BE" && m.Scope=="Standard")==131, "Black Empire pool and explicit admissions");
        Check(expansion.Members.Count(m=>m.CardId.StartsWith("CAP_") && m.Scope=="Standard")==29,
            "Most Wanted class sets are part of Violet Hold");
        expansion.ValidateRegistration();
        if (OfflinePoolPolicy.Load().ActiveMetaId == "black-empire")
        {
            Check(LocalCardCatalog.IsStandardId("BE_017") && LocalCardCatalog.InActiveMetaPack(Cards.FromId("BE_017")),
                "expansion mode includes BE in standard and packs");
            foreach(var id in new[]{"CS2_008","CS2_013","SCH_259","SCH_302","SCH_427","SCH_702"})
                Check(LocalDecks.IsPlayableWildCard(id), "implemented constructed historic card " + id);
        }
        bool refusedPartial = false;
        try { NativeDeckCodeImport.RequireCompleteImport(new DeckCodePlan { SideboardCardsDropped = 1 }); }
        catch (DeckCodeRefusal) { refusedPartial = true; }
        Check(refusedPartial, "native import refuses a partial list instead of silently deleting unknown picks");
        string root = Root;
        using var fixtureDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/deck-codes/latest-wild-decks.json")));
        using var goldenDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/deck-codes/expected-260747.json")));
        var golden = goldenDoc.RootElement.GetProperty("decks").EnumerateArray()
            .ToDictionary(row => row.GetProperty("key").GetString(), row => row, StringComparer.Ordinal);
        var fixture = fixtureDoc.RootElement.GetProperty("decks").EnumerateArray().ToList();
        Check(fixture.Count == 17 && golden.Count == 17, "fixture: 17 supplied entries, 17 golden decks (13 distinct headings)");

        var plans = new List<(string id, string key, DeckCodePlan plan)>();
        var checkedDbfs = new HashSet<int>();
        foreach (var entry in fixture)
        {
            string id = entry.GetProperty("id").GetString();
            string key = entry.GetProperty("key").GetString();
            string code = entry.GetProperty("code").GetString();
            var data = DeckCodeText.TryDecode(code) ?? throw new Exception("FAIL decode " + id);
            var expected = golden[id];
            Check(data.Format == expected.GetProperty("format").GetInt32() && data.Hero == expected.GetProperty("heroDbf").GetInt32(),
                id + ": header matches official decode (" + data.Format + ", hero " + data.Hero + ")");
            Check(IdOf(data.Hero) == expected.GetProperty("heroId").GetString(), id + ": hero DBF maps to " + expected.GetProperty("heroId").GetString());
            checkedDbfs.Add(data.Hero);

            // Raw code rows must equal the official golden rows. Fabled companions are listed in the code and in the golden.
            var raw = new Dictionary<int, int>();
            foreach (var row in data.Cards) raw[row.dbId] = (raw.TryGetValue(row.dbId, out int n) ? n : 0) + row.qty;
            var expectedMainRaw = new Dictionary<int, int>();
            foreach (var row in expected.GetProperty("main").EnumerateArray())
                expectedMainRaw[row.GetProperty("dbf").GetInt32()] = row.GetProperty("count").GetInt32();
            Check(raw.Count == expectedMainRaw.Count && raw.All(pair => expectedMainRaw.TryGetValue(pair.Key, out int n) && n == pair.Value),
                id + ": code rows match official golden (" + data.CardCount + " main copies)");
            Check(data.CardCount == expected.GetProperty("mainCopies").GetInt32() && data.Sideboards.Sum(row => row.qty) == expected.GetProperty("sideboardCopies").GetInt32(),
                id + ": main/sideboard copy counts match golden");

            foreach (var row in expected.GetProperty("main").EnumerateArray())
            {
                int dbf = row.GetProperty("dbf").GetInt32(); string officialId = row.GetProperty("id").GetString();
                var mapped = IdOf(dbf);
                if (checkedDbfs.Add(dbf)) Check(mapped == officialId, "official DBF " + dbf + " maps to " + officialId + " (engine: " + (mapped ?? "null") + ")");
                else Check(mapped == officialId, "official DBF " + dbf + " still maps to " + officialId);
            }
            foreach (var board in expected.GetProperty("sideboards").EnumerateArray())
            {
                int ownerDbf = board.GetProperty("ownerDbf").GetInt32(); string ownerId = board.GetProperty("ownerId").GetString();
                checkedDbfs.Add(ownerDbf);
                Check(IdOf(ownerDbf) == ownerId, "sideboard owner DBF " + ownerDbf + " maps to " + ownerId);
                foreach (var row in board.GetProperty("cards").EnumerateArray())
                {
                    int dbf = row.GetProperty("dbf").GetInt32(); string officialId = row.GetProperty("id").GetString();
                    checkedDbfs.Add(dbf);
                    Check(IdOf(dbf) == officialId, "sideboard DBF " + dbf + " maps to " + officialId + " (engine: " + (IdOf(dbf) ?? "null") + ")");
                }
            }

            var main = data.Cards.Select(row => (IdOf(row.dbId), row.qty)).ToList();
            var side = data.Sideboards.Select(row => (IdOf(row.owner), IdOf(row.dbId), row.qty)).ToList();
            var plan = NativeDeckCodeImport.Plan(IdOf(data.Hero), entry.GetProperty("heading").GetString(), "New deck", main, side,
                classic: data.Format == 3, wild: data.Format == 1, preserveUnsupported: true);
            Check(ReferenceEquals(plan,NativeDeckCodeImport.RequireCompleteImport(plan)) && plan.Dropped == 0 && plan.SideboardCardsDropped == 0,
                id + ": lossless plan drops nothing (" + plan.CodeCards + " code cards)");
            Check(plan.Cards.Count == expected.GetProperty("mainCopies").GetInt32(), id + ": lossless plan keeps all " + plan.Cards.Count + " main cards");
            Check(plan.AwaitingSupport == 0, id + ": every main and sideboard card is supported");
            var plannedMain = plan.Cards.GroupBy(x => x, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            var officialMain = expected.GetProperty("main").EnumerateArray().SelectMany(row => Enumerable.Repeat(row.GetProperty("id").GetString(), row.GetProperty("count").GetInt32()))
                .GroupBy(x => x, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            Check(plannedMain.Count == officialMain.Count && plannedMain.All(pair => officialMain.TryGetValue(pair.Key, out int n) && n == pair.Value),
                id + ": imported main-deck card ids/counts equal the official content");
            string SideKey(string owner, IEnumerable<string> cards) => owner + ":" + string.Join(",", cards.OrderBy(x => x, StringComparer.Ordinal));
            var plannedSide = plan.Sideboards.Select(board => SideKey(board.Source, board.Cards)).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var officialSide = expected.GetProperty("sideboards").EnumerateArray().Select(board => SideKey(board.GetProperty("ownerId").GetString(),
                board.GetProperty("cards").EnumerateArray().Select(row => row.GetProperty("id").GetString()).ToArray())).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            Check(plannedSide.SequenceEqual(officialSide), id + ": imported sideboards equal the official content (" + plan.Sideboards.Count + " boards, " + plannedSide.Length + " expected)");
            string status = NativeDeckCodeImport.StatusMessage(plan, 0) ?? "";
            Check(plan.AwaitingSupport == 0 ? status == "" : status.StartsWith("套牌已完整保存，" + plan.AwaitingSupport + " 张") && !status.Contains("未导入"), id + ": status reports the saved-but-not-playable cards, not a lossy drop");
            plans.Add((id, key, plan));
        }
        Check(checkedDbfs.Count == 237, "fixture: every distinct official DBF in the golden was checked (" + checkedDbfs.Count + ")");

        string profileRoot = Path.Combine(Path.GetTempPath(), "latest-deck-code-" + Guid.NewGuid());
        Directory.CreateDirectory(profileRoot);
        string path = Path.Combine(profileRoot, "profile.xml");
        try
        {
            // The optional issuer file is never bundled into a player's profile.
            // Load it only into this separate test save and check both cards/decks.
            using (var control = new LocalProfile(Path.Combine(profileRoot,"weapon.xml")))
            {
                var settings = control.PlaySettings;
                settings.SetFullUnlock(true);
                control.ChangePlaySettings(settings);
                Check(control.CustomDeckCount == 0, "no auto-injected test decks");
                string[] sample = File.ReadAllLines(Path.Combine(Root,"docs","handbook","examples","weapon-decks.txt"))
                    .Where(x=>x.Length>0&&!x.StartsWith("#",StringComparison.Ordinal)).ToArray();
                Check(sample.Length==2,"two optional weapon test decks");
                foreach (var text in sample)
                {
                    var data = DeckCodeText.TryDecode(text) ?? throw new Exception("bad control code");
                    var plan=NativeDeckCodeImport.Plan(IdOf(data.Hero),"Control","Control",
                        data.Cards.Select(row=>(IdOf(row.dbId),row.qty)),
                        data.Sideboards.Select(row=>(IdOf(row.owner),IdOf(row.dbId),row.qty)),wild:true,preserveUnsupported:true);
                    Check(data.Format==1 && plan.Cards.Count==30 && plan.Dropped==0 && plan.AwaitingSupport==0,
                        "complete controlled Wild deck "+plan.Hero+" dropped="+plan.Dropped+" pending="+plan.AwaitingSupport);
                    var deck=control.CreateDraftFromCode("Control "+plan.Hero,plan.Hero,plan.Cards,
                        plan.Sideboards,LocalProfile.WildFormat,imported:true);
                    Check(!deck.IncompleteImport && control.IsDeckComplete(deck.Id),
                        "native importer accepts legal control for "+plan.Hero);
                }
            }
            var createdIds = new List<(string id, string key, long profileId, DeckCodePlan plan)>();
            var installed = OfflinePoolPolicy.Load();
            bool LaterPrinting(string id) => installed.ActiveMetaId == "violet-hold" &&
                id.StartsWith("BE_", StringComparison.Ordinal) && !installed.ExtraCards.Contains(id);
            int outsideWindow = 0;
            using (var profile = new LocalProfile(path))
            {
                foreach (var (id, key, plan) in plans)
                {
                    string name = "Imported " + key;
                    var saved = profile.CreateDraftFromCode(name, plan.Hero, plan.Cards, plan.Sideboards, LocalProfile.WildFormat, imported: true);
                    Check(saved.Cards.SequenceEqual(plan.Cards) && saved.Sideboards.Count == plan.Sideboards.Count
                        && saved.Sideboards.Select(board => board.Source + ":" + string.Join(",", board.Cards)).SequenceEqual(plan.Sideboards.Select(board => board.Source + ":" + string.Join(",", board.Cards)))
                        && saved.IncompleteImport == (plan.AwaitingSupport > 0) && saved.Format == LocalProfile.WildFormat,
                        id + ": profile saves the full imported list (" + saved.Cards.Count + " main, " + saved.Sideboards.Sum(b => b.Cards.Count) + " sideboard; flag=" + saved.IncompleteImport
                        + " format=" + saved.Format + " boards=" + string.Join("|", saved.Sideboards.Select(b => b.Source + ":" + string.Join(",", b.Cards)))
                        + " expected=" + string.Join("|", plan.Sideboards.Select(b => b.Source + ":" + string.Join(",", b.Cards))) + " same=" + saved.Cards.SequenceEqual(plan.Cards) + ")");
                    Check(profile.CustomDecks.Any(deck => deck.Id == saved.Id), id + ": imported deck is visible in the saved deck library");
                    if (plan.AwaitingSupport > 0)
                    {
                        Check(!profile.IsDeckComplete(saved.Id), id + ": deck with unsupported cards cannot start a match yet");
                        string reason = profile.NotPlayableReason(saved.Id);
                        Check(reason.Contains("卡效或副牌规则尚未支持"), id + ": playability reason names unsupported cards: " + reason);
                    }
                    else
                    {
                        using var ready = new LocalProfile(Path.Combine(profileRoot,"ready-"+id+".xml"));
                        var settings=ready.PlaySettings;
                        settings.SetFullUnlock(true);
                        ready.ChangePlaySettings(settings);
                        var playable=ready.CreateDraftFromCode(name,plan.Hero,plan.Cards,plan.Sideboards,LocalProfile.WildFormat,true);
                        var mainAndSide = plan.Cards.Concat(plan.Sideboards.SelectMany(row => row.Cards));
                        var later = mainAndSide.Where(LaterPrinting).ToArray();
                        // Check all 17 complete lists against the rules, including those
                        // that a historical collection could not yet own.
                        var engineDeck = LocalProfile.PlayableDeck(name, plan.Hero, plan.Cards, plan.Sideboards, LocalProfile.WildFormat);
                        Check(engineDeck.Build().Select(c => c.Id).SequenceEqual(plan.Cards) &&
                            engineDeck.Sideboards.Count == plan.Sideboards.Count &&
                            plan.Sideboards.All(b => engineDeck.Sideboards[b.Source].SequenceEqual(b.Cards)),
                            id + ": complete engine deck retains each main and sideboard printing");
                        if (later.Length == 0)
                            Check(ready.IsDeckComplete(playable.Id),id+": complete playable wild deck in the unlocked profile");
                        else
                        {
                            outsideWindow++;
                            string reason = ready.NotPlayableReason(playable.Id);
                            Check(!ready.IsDeckComplete(playable.Id) && !playable.IncompleteImport &&
                                ready.MissingDeckSlotCount(playable.Id) == later.Length &&
                                reason.Contains("历史卡池") && later.All(card => reason.Contains(card) && ready.IsImportedCard(card)),
                                id + ": historical collection identifies every unavailable main or sideboard copy");
                        }
                    }
                    var preview = profile.PreviewCodePaste(saved.Id, plan);
                    Check(preview.Cards.SequenceEqual(plan.Cards) && preview.Sideboards.Count == plan.Sideboards.Count, id + ": edit-mode paste previews the full list");
                    Check(profile.GetDraft(saved.Id).Cards.SequenceEqual(plan.Cards), id + ": preview does not commit or alter the saved deck");
                    Check(profile.IsImportedCard(plan.Cards[0]), id + ": imported card is exposed to native collectible projection");
                    createdIds.Add((id, key, saved.Id, plan));
                }
                Check(createdIds.Count == 17 && profile.CustomDecks.Count == 17, "profile: all 17 supplied entries saved as full decks");
                Check(outsideWindow == (installed.ActiveMetaId == "black-empire" ? 0 : 13),
                    "all 17 engine decks supported, historical release restrictions=" + outsideWindow);
                // The save path used after the user edits a lossless draft must keep unsupported cards and the marker.
                // Every supplied sample is complete now, so exercise that path in a separate profile with a
                // still-unimplemented Wild card in place of one card of the first sample. Pick it dynamically so
                // implementing a previously-pending card (WON_143 was the old fixture) does not invalidate the test;
                // if no unimplemented neutral Wild minion remains, the pending-save state no longer exists to exercise.
                string pendingId = Cards.All
                    .Where(c => c.Collectible && !c.Implemented && c.Type == CardType.MINION && c.Class == CardClass.NEUTRAL
                        && WildCatalog.IsPrinting(c) && !WildCatalog.IsConstructed(c.Id))
                    .OrderBy(c => c.AssetId).Select(c => c.Id).FirstOrDefault();
                if (pendingId != null)
                using (var pendingProfile = new LocalProfile(Path.Combine(profileRoot, "pending-edit.xml")))
                {
                    var pendingSettings = pendingProfile.PlaySettings;
                    pendingSettings.SetFullUnlock(true);
                    pendingProfile.ChangePlaySettings(pendingSettings);
                    var first = createdIds[0];
                    var editedPending = first.plan.Cards.Take(first.plan.Cards.Count - 1).Append(pendingId).ToArray();
                    var pendingDraft = pendingProfile.CreateDraftFromCode("Edited " + first.key, first.plan.Hero, editedPending, first.plan.Sideboards, LocalProfile.WildFormat, imported: true);
                    pendingProfile.SaveDraft(pendingDraft.Id, "Edited " + first.key, first.plan.Hero, editedPending, pendingDraft.Id, first.plan.Sideboards, null, LocalProfile.WildFormat);
                    var reseen = pendingProfile.GetDraft(pendingDraft.Id);
                    Check(reseen.IncompleteImport && reseen.Cards.SequenceEqual(editedPending), "edit save of an imported draft keeps the full list and the pending-support marker");
                }
            }
            using (var reopened = new LocalProfile(path))
            {
                Check(reopened.CustomDecks.Count == 17, "profile: all 17 full imported decks reopen and stay visible after a restart");
                foreach (var (id, key, profileId, plan) in createdIds)
                {
                    var back = reopened.GetDraft(profileId);
                    Check(back != null && back.IncompleteImport == (plan.AwaitingSupport > 0) && back.Cards.SequenceEqual(plan.Cards) && back.Sideboards.Count == plan.Sideboards.Count,
                        id + ": full imported list survives profile reload (" + (back?.Cards.Count ?? 0) + " main cards)");
                    Check(reopened.CustomDecks.Any(deck => deck.Id == profileId) && (plan.AwaitingSupport == 0 || !reopened.IsDeckComplete(profileId)), id + ": reloaded imported deck stays visible; pending cards blocked");
                }
            }
        }
        finally { Directory.Delete(profileRoot, true); }
        Console.WriteLine(checks + " latest-deck checks passed");
        return checks;
    }
}
