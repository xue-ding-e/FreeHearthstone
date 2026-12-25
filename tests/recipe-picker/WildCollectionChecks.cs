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
            long saved, pending;
            using (var profile = new LocalProfile(path))
            {
                var settings = profile.PlaySettings;
                settings.SetFullUnlock(true);
                profile.ChangePlaySettings(settings);
                var inventory = profile.Collection;
                var available = Cards.All.Where(WildCatalog.IsPrinting).ToArray();
                var absent = available.Where(c=>!inventory.TryGetValue(c.Id,out int count) || count<c.MaxAllowedInDeck).ToArray();
                Check(absent.Length==0,"missing from full collection: "+absent.Length+" "+string.Join(",",absent.Take(12).Select(r=>r.Id)));
                Check(available.All(c=>LocalDecks.IsLegalWildCard(c.Id) && LocalProfile.KnownLedgerCard(c.Id)),"full deck editor coverage");
                var identities = ConstructedIds.All.Where(v=>v.Portrait && v.Id!=v.Target).ToArray();
                var portraits = profile.OwnedHeroSkins.ToHashSet();
                Check(identities.All(v=>portraits.Contains(v.Id) && LocalShop.Default.IsHeroSkinForClass(v.Target,v.Id)),
                    "all portrait identities, including ones outside the legacy shop");
                var copy = profile.CreateDraftFromCode("Wild",plan.Hero,plan.Cards,plan.Sideboards,LocalProfile.WildFormat,true,portrait.Id);
                saved=copy.Id;
                Check(!copy.IncompleteImport && profile.IsDeckComplete(saved) && profile.DeckHero(saved,plan.Hero)==portrait.Id,
                    "new deck ready with original portrait");
                profile.SetFavoriteHeroSkin("HERO_03","HERO_03ch");
                var blocked = profile.CreateDraftFromCode("Pending",plan.Hero,
                    plan.Cards.Skip(1).Append("BOT_914"),null,LocalProfile.WildFormat);
                pending=blocked.Id;
                Check(blocked.IncompleteImport && !profile.IsDeckComplete(pending) &&
                    profile.NotPlayableReason(pending).Contains("BOT_914"),"unimplemented collectible blocked with exact ID");
                Console.WriteLine($"PASS collection={available.Length} portraits={identities.Length} selectable={portraits.Count} " +
                    $"backs={profile.OwnedCardBacks.Count} coins={profile.OwnedCoins.Count} boards={profile.UsableBoards.Count} " +
                    $"themes={profile.UsableHubThemes.Count} blocked=BOT_914 complete=30/30");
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
                Check(reopened.GetDraft(pending).IncompleteImport && !reopened.IsDeckComplete(pending),
                    "old unsupported import stays blocked");
                Console.WriteLine("PASS upgraded import, pending import, custom portrait and favorite persist");
            }
        }
        finally { Directory.Delete(slot,true); }
    }
}
