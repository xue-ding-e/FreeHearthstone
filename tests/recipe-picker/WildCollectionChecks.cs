using SabberStoneCore.Loader;
using SabberStoneCore.Model;

internal static class WildCollectionChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run()
    {
        string slot = Path.Combine(Path.GetTempPath(), "wild-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(slot);
        try
        {
            VerifyKingsbane(Path.Combine(slot, "kingsbane.xml"), KingsbaneFixture.Code);
            VerifyKingsbane(Path.Combine(slot, "reserve.xml"), KingsbaneFixture.HistoricalCode);
            var singles = new[]{"ICC_221","ICC_233","LOOT_214","LOOT_542","TSC_908","SCH_305","BAR_321","TSC_916","JAM_022","WORK_005"};
            var pairs = new[]{"CS2_233","LOOT_033","CORE_CS2_074","CORE_EX1_145","SCH_623","BAR_318","ETC_717","ETC_075","ETC_418","TTN_922"};
            var list = singles.Concat(pairs).Concat(pairs).Order().ToArray();
            var code = Environment.GetEnvironmentVariable("FREE_TEST_DECK") ?? DeckCodeText.Write(1,121643,
                list.GroupBy(id=>Cards.FromId(id).AssetId).Select(g=>(g.Key,g.Count())),null);
            var data = DeckCodeText.TryDecode(code) ?? throw new InvalidOperationException("bad test input");
            var portrait = ConstructedIds.Lookup(data.Hero);
            var plan = NativeDeckCodeImport.Plan(ConstructedIds.Hero(data.Hero).Id, "Wild", "Wild",
                data.Cards.Select(v=>(ConstructedIds.DeckCard(v.dbId).Id,v.qty)),null,wild:true,preserveUnsupported:true);
            Check(plan.Cards.Order().SequenceEqual(list) && plan.Dropped==0 && plan.AwaitingSupport==0 &&
                NativeDeckCodeImport.StatusMessage(plan,0)==null,"full import in the game");
            string path = Path.Combine(slot,"profile.xml");
            long saved, mixed;
            var generators = new Dictionary<long, string>();
            using (var profile = new LocalProfile(path))
            {
                var settings = profile.PlaySettings;
                settings.SetFullUnlock(true);
                profile.ChangePlaySettings(settings);
                var inventory = profile.Collection;
                var policy = OfflinePoolPolicy.Load();
                var printings = Cards.All.Where(WildCatalog.IsPrinting).ToArray();
                // The archived release predates BE except for its four dated grants.
                // Assert the full set and its complement independently of the UI filter.
                bool InWindow(Card card) => policy.ActiveMetaId == "black-empire" ||
                    !card.Id.StartsWith("BE_", StringComparison.Ordinal) || policy.ExtraCards.Contains(card.Id);
                var available = printings.Where(InWindow).ToArray();
                var later = printings.Where(c => !InWindow(c)).ToArray();
                Check(printings.Length == 6544 && later.Length == (policy.ActiveMetaId == "black-empire" ? 0 : 140) &&
                    later.All(c => !inventory.ContainsKey(c.Id) && LocalProfile.KnownLedgerCard(c.Id)),
                    "full unlock follows the installed catalog, while the ledger retains future identities");
                var absent = available.Where(c=>!inventory.TryGetValue(c.Id,out int count) || count<c.MaxAllowedInDeck).ToArray();
                Check(absent.Length==0,"missing from full collection: "+absent.Length+" "+string.Join(",",absent.Take(12).Select(r=>r.Id)));
                Check(printings.All(c=>LocalDecks.IsLegalWildCard(c.Id) && LocalProfile.KnownLedgerCard(c.Id)),"full deck editor coverage");
                var identities = ConstructedIds.All.Where(v=>v.Portrait && v.Id!=v.Target).ToArray();
                var portraits = profile.OwnedHeroSkins.ToHashSet();
                Check(identities.All(v=>portraits.Contains(v.Id) && LocalShop.Default.IsHeroSkinForClass(v.Target,v.Id)),
                    "all portrait identities, including ones outside the legacy shop");
                var copy = profile.CreateDraftFromCode("Wild",plan.Hero,plan.Cards,plan.Sideboards,LocalProfile.WildFormat,true,portrait.Id);
                saved=copy.Id;
                Check(!copy.IncompleteImport && profile.IsDeckComplete(saved) && profile.DeckHero(saved,plan.Hero)==portrait.Id,
                    "new deck ready with original portrait");
                profile.SetFavoriteHeroSkin("HERO_03","HERO_03ch");
                foreach (string id in new[] { "BOT_914", "DAL_800", "TOY_700" })
                {
                    var single = NativeDeckCodeImport.Plan(plan.Hero, id, "Wild", new[] { (id, 1) }, null,
                        wild: true, preserveUnsupported: true);
                    NativeDeckCodeImport.RequireCompleteImport(single);
                    var one = profile.CreateDraftFromCode(id, plan.Hero, single.Cards, single.Sideboards,
                        LocalProfile.WildFormat, imported: true);
                    Check(!one.IncompleteImport && profile.IsDeckComplete(one.Id) && one.Cards.Single() == id,
                        id + " has exactly one submitted card");
                    generators.Add(one.Id, id);
                }
                var blocked = profile.CreateDraftFromCode("Mixed",plan.Hero,
                    plan.Cards.Skip(1).Append("BOT_914"),null,LocalProfile.WildFormat,imported:true);
                mixed=blocked.Id;
                Check(!blocked.IncompleteImport && !profile.IsDeckComplete(mixed) && blocked.Cards.Count == 30,
                    "an invalid mixed deck remains complete in storage and cannot start");
                Console.WriteLine($"PASS collection={available.Length} portraits={identities.Length} selectable={portraits.Count} " +
                    $"backs={profile.OwnedCardBacks.Count} coins={profile.OwnedCoins.Count} boards={profile.UsableBoards.Count} " +
                    $"themes={profile.UsableHubThemes.Count} one-card decks={generators.Count} complete=30/30");
            }
            // Model a draft saved before its effects existed. Only the test XML is touched.
            var xml=System.Xml.Linq.XDocument.Load(path);
            var first=xml.Root.Element("CustomDecks").Elements().Single(e=>e.Element("Id").Value==saved.ToString());
            first.SetElementValue("IncompleteImport",true);
            xml.Save(path);
            using (var reopened = new LocalProfile(path))
            {
                var valid=reopened.GetDraft(saved);
                Check(!valid.IncompleteImport && valid.Cards.SequenceEqual(plan.Cards) && reopened.IsDeckComplete(saved)
                    && reopened.FavoriteHero("HERO_03")=="HERO_03ch" && reopened.DeckHero(saved,plan.Hero)==portrait.Id,
                    "old supported import and cosmetics recovered");
                Check(!reopened.IsDeckComplete(mixed) && reopened.GetDraft(mixed).Cards.SequenceEqual(plan.Cards.Skip(1).Append("BOT_914")),
                    "no silent replacement of a mixed list");
                foreach (var entry in generators)
                    Check(reopened.IsDeckComplete(entry.Key) && reopened.GetDraft(entry.Key).Cards.Single() == entry.Value,
                        "only the original generator is saved");
                Console.WriteLine("PASS upgraded import, mixed and one-card drafts, custom portrait and favorite persist");
            }
        }
        finally { Directory.Delete(slot,true); }
    }

    private static void VerifyKingsbane(string path, string code)
    {
        var data = DeckCodeText.TryDecode(code);
        string Id(int dbf) => ConstructedIds.DeckPrinting(dbf).Id;
        var plan = NativeDeckCodeImport.Plan(ConstructedIds.Hero(data.Hero).Id, "Kingsbane", "Wild",
            data.Cards.Select(row => (Id(row.dbId), row.qty)),
            data.Sideboards.Select(row => (Id(row.owner), Id(row.dbId), row.qty)),
            wild: true, preserveUnsupported: true);
        NativeDeckCodeImport.RequireCompleteImport(plan);
        Check(plan.AwaitingSupport == 0 && plan.Dropped == 0 && plan.Cards.Count == 40 &&
            plan.Sideboards.Count == 1 && plan.Sideboards.Single().Source == "ETC_080",
            "Kingsbane import keeps the entire deck and its band");
        long id;
        using (var profile = new LocalProfile(path))
        {
            Check(profile.CustomDeckCount == 0, "no automatic deck insertion");
            var settings = profile.PlaySettings;
            settings.SetFullUnlock(true);
            profile.ChangePlaySettings(settings);
            var saved = profile.CreateDraftFromCode("Kingsbane", plan.Hero, plan.Cards, plan.Sideboards,
                LocalProfile.WildFormat, imported: true);
            id = saved.Id;
            Check(profile.IsDeckComplete(id) && !saved.IncompleteImport, "Kingsbane native draft is complete");
        }
        using var reopened = new LocalProfile(path);
        var deck = reopened.GetDraft(id);
        Check(reopened.IsDeckComplete(id) && deck.Hero == "HERO_03" && deck.Format == LocalProfile.WildFormat &&
            deck.Cards.Select(c => Cards.FromId(c).AssetId).Order().SequenceEqual(
                data.Cards.SelectMany(row => Enumerable.Repeat(row.dbId, row.qty)).Order()) &&
            deck.Sideboards.Single().Source == "ETC_080" &&
            deck.Sideboards.Single().Cards.Select(c => Cards.FromId(c).AssetId).Order().SequenceEqual(
                data.Sideboards.Select(row => row.dbId).Order()),
            "Kingsbane save and reopen must preserve every main and sideboard DBF");
        Console.WriteLine("PASS native draft Kingsbane: import, save, reopen, 40 main + 3 band");
    }
}
