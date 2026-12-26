internal static class PlaySettingsTests
{
    public static void Run(string root)
    {
        static void Check(bool ok, string reason)
        {
            if (!ok) throw new Exception("Play settings: " + reason);
        }

        // Recreate a former direct-play batch entirely from repository recipes. No
        // private XML or game assets are required for this compatibility test.
        var generated = new LocalProfileData { PlayOptions = new ProfileOptions { AllDecks = true } };
        generated.PackCounters.Add(new LocalPackProgress {PackType="ESCAPEFROM_VIOLET_HOLD"});
        if (FairPackRules.IsKnown("BE"))
        {
            generated.LastPack = new LocalPackResult {PackType="BE"};
            Check(!LocalProfile.AdoptExpansionCounter(generated),"never replace a missing counter for a booster already opened");
            generated.LastPack = null;
            Check(LocalProfile.AdoptExpansionCounter(generated) && !LocalProfile.AdoptExpansionCounter(generated) &&
                generated.PackCounters.Count==2 && generated.PackCounters[1].Counters.PacksOpened==0,
                "adopt an empty BE counter once, preserving all existing booster state");
        }
        var shop = LocalShop.Default;
        var ids = shop.Products.Where(p => p.Kind == "Deck" && !p.verify && !shop.Withheld(p))
            .Select(p=>p.RecipeId).Distinct(StringComparer.Ordinal).Take(28);
        foreach (var key in ids)
        {
            var recipe=shop.RecipeRef(key);
            var build=shop.Library.BuildDeck(recipe,_=>0);
            long number=LocalProfile.FirstAllocatedCustomDeckId+generated.CustomDecks.Count;
            generated.CustomDecks.Add(new LocalCustomDeck {
                Id=number, SortOrder=number, Name=recipe.Name, Hero=recipe.Hero, PlayTemplate=key,
                Format=recipe.IsClassic?LocalProfile.ClassicFormat:recipe.IsWild?LocalProfile.WildFormat:LocalProfile.StandardFormat,
                Cards=build.CardIds.ToList(), Sideboards=build.Sideboards.Select(row=>
                    new LocalSideboard { Source=row.Key, Cards=row.Value.ToList() }).ToList()
            });
        }
        var group=generated.CustomDecks;
        Check(group.Count==28,"full batch test has sufficient templates");
        group[0].Name="玩家改名";
        group[1].PickedRecipe=true;
        group[2].CardEntries.RemoveAt(0);
        group[3].RandomCardBack=true;
        group[4].Id+=300;
        LocalProfile.RecognizeLegacyTemplates(generated);
        Check(group.Count==28 && group.Take(5).All(d=>!d.LegacyTemplate) && group.Skip(5).All(d=>d.LegacyTemplate),
            "protect named, manually selected, edited, customized, and unrelated drafts without deleting old templates");
        var unrelated = new LocalProfileData { PlayOptions=generated.PlayOptions, CustomDecks=group.Skip(5).Take(15).ToList() };
        foreach(var row in unrelated.CustomDecks) row.LegacyTemplate=false;
        LocalProfile.RecognizeLegacyTemplates(unrelated);
        Check(unrelated.CustomDecks.All(d=>!d.LegacyTemplate),"weak evidence never hides a small collection");

        string original = Path.Combine(root, "two-modes", "profile.xml");
        var slot = ProfileCatalog.Create(original, "Saved", new ProfileOptions());
        var path = ProfileCatalog.ProfilePathForId(original, slot.Id);
        byte[] before = File.ReadAllBytes(path);
        string options = Path.Combine(Path.GetDirectoryName(path)!, "profile-options.xml");
        byte[] originalOptions = File.ReadAllBytes(options);
        var wizard = new ProfileOptions();
        wizard.SetFullUnlock(true);
        var playerSlot=ProfileCatalog.CreateForPlayer(original,"Manual sandbox",wizard);
        using (var player=new LocalProfile(ProfileCatalog.ProfilePathForId(original,playerSlot.Id)))
        {
            Check(player.PlaySettings.FullUnlock && player.CustomDeckCount==0 && player.Purchases.Count==0
                && player.OwnedCount("TTN_922")>=2, "player wizard unlocks cards and recipes without synthetic receipts");
        }
        var previousWizard=ProfileCatalog.Create(original,"Old sandbox",wizard,false);
        var previousPath=ProfileCatalog.ProfilePathForId(original,previousWizard.Id);
        using (var player=new LocalProfile(previousPath))
        {
            Check(player.Purchases.Count>15 && player.CustomDeckCount==0,"verified old wizard receipts stay off the tray");
            var state=player.PlaySettings;
            state.ShowLegacyTemplates=true;
            player.ChangePlaySettings(state);
            Check(player.CustomDeckCount>15,"old drafts are still accessible");
            var chosen=player.CustomDecks.First();
            player.SaveDraft(chosen.Id,"玩家修改",chosen.Hero,chosen.Cards,chosen.SortOrder,
                chosen.Sideboards,null,chosen.Format);
            state.ShowLegacyTemplates=false;
            player.ChangePlaySettings(state);
            Check(player.CustomDeckCount==1 && player.CustomDecks.Single().Name=="玩家修改","edited legacy receipt deck remains visible");
        }
        using(var player=new LocalProfile(previousPath)) Check(player.CustomDeckCount==1 &&
            player.CustomDecks.Single().PickedRecipe,"manual edit survives restart");
        string legacy = Path.Combine(root, "two-modes", "unlocked", "profile.xml");
        ProfileCatalog.PrepareInstant(legacy);
        string id = ProfileCatalog.SelectedId(legacy);
        Check(!string.IsNullOrEmpty(id) && ProfileCatalog.List(legacy).Count == 1, "initializes exactly once");
        var launch = ProfileCatalog.Startup.ResolveLaunch(legacy, Guid.NewGuid().ToString("D"), null, null);
        Check(!launch.Selector && launch.Startup.IsAuto && launch.Startup.TargetId == id, "no picker in direct mode");
        ProfileCatalog.PrepareInstant(legacy);
        Check(ProfileCatalog.SelectedId(legacy) == id && File.ReadAllBytes(path).SequenceEqual(before),
            "direct mode never selects or alters original progress");
        string play = ProfileCatalog.ProfilePathForId(legacy, id);
        int count;
        using (var p = new LocalProfile(play))
        {
            var s = p.PlaySettings;
            Check(!p.WelcomePopupPending, "direct play starts without a welcome modal");
            Check(s.FullUnlock && s.PreferGoldenDecks && p.IsSandbox && p.InfiniteDust && p.InfiniteGold, "full mode");
            Check(p.Gold == ProfileCatalog.UnlimitedGold && p.DustBalance == ProfileCatalog.UnlimitedDust, "unlimited currencies");
            var all = p.Collection;
            Check(LocalProfile.SupportedCheatCards.All(c => all.ContainsKey(c.Id)), "all supported cards");
            var projected = NativeUIProjection.CollectionStacks(p).Where(v => v.Count > 0).ToArray();
            bool empire = SabberStoneCore.Model.OfflinePoolPolicy.Load().ActiveMetaId == "black-empire";
            Check(all.ContainsKey("BE_152") == empire && p.OwnedCards.Any(v => v.Id == "BE_152" && v.Premium == 1) == empire
                && projected.Any(v => v.Id == "BE_152") == empire && NativeUIProjection.TotalOwned(p).ContainsKey("BE_152") == empire
                && projected.Any(v => v.Id == "BE_036") && projected.Any(v => v.Id == "SCH_120"),
                "full unlock projects released cards and window grants only");
            var registered = NativeUIProjection.NativeCollectiblePool(LocalCrafting.CraftableCardIds,p.OwnedCards).ToHashSet();
            var omitted = projected.Select(v => v.Id).Distinct().Where(id => !registered.Contains(id)
                || !NativeUIProjection.IsNativeCollectible(id,p)).ToArray();
            Check(omitted.Length == 0, "initial collection drops " + omitted.Length + " cards: " + string.Join(",",omitted.Take(12)
                .Select(id => id + "/pool=" + registered.Contains(id)+"/collectible="+NativeUIProjection.IsNativeCollectible(id,p))));
            Console.WriteLine("PASS initial collection, every native stack registered and accepted: " + projected.Length);
            count = p.CustomDeckCount;
            Check(count == 0 && p.CustomDecks.Count == 0 && p.FeatsSnapshot().CustomDecks.Count == 0,
                "enabling recipes must not inject templates into personal decks");
            Check(LocalShop.SupportedCheatHeroSkins.All(p.OwnsHeroSkin), "supported skins");
            Check(LocalShop.EarnedPortraitIds.All(p.OwnedHeroSkins.Contains), "earned portraits projected in direct play");
            var recipes = p.OwnedRecipes.ToHashSet(StringComparer.Ordinal);
            Check(LocalShop.Default.Library.Recipes.All(r => recipes.Contains(r.Id) && p.OwnsRecipe(r.Id)),
                "all currently supported recipes project without synthetic purchases");
            Check(p.OwnedCoins.Count > 1 && p.OwnedCardBacks.Count > 1 && s.PreferGoldenDecks,
                "golden preference and cosmetics stay independent of the empty deck library");
            var mine = p.CreateDraft("我的套牌", "HERO_08");
            Check(p.CustomDeckCount == 1 && p.GetDraft(mine.Id).Name == "我的套牌", "user creation is explicit");
            count = p.CustomDeckCount;
            Check(p.FeatsSnapshot().Purchases.Count == 0, "no synthetic purchase ledger");
            s.SetFullUnlock(false);
            Check(p.InfiniteDust, "detached edit buffer");
            p.ChangePlaySettings(s);
            Check(!p.InfiniteDust && !p.InfiniteGold && !p.IsSandbox, "free play can be turned off");
        }
        using (var p = new LocalProfile(play))
        {
            var s = p.PlaySettings;
            Check(!s.FullUnlock && p.CustomDeckCount == count, "persisted toggle keeps drafts");
            s.SetFullUnlock(true);
            p.ChangePlaySettings(s);
            Check(p.CustomDeckCount == count && p.PlaySettings.FullUnlock, "no duplicate grants");
        }
        using (var p = new LocalProfile(path))
        {
            var snapshot = p.FeatsSnapshot();
            int gold = p.Gold;
            long dust = p.DustBalance;
            int cards = p.Collection.Count;
            var s = p.PlaySettings;
            s.SetFullUnlock(true);
            p.ChangePlaySettings(s);
            var now = p.FeatsSnapshot();
            Check(p.Collection.Count > cards && now.Collection.Count == snapshot.Collection.Count,
                "temporary collection is projected, never granted twice");
            Check(now.GoldBalance == gold && now.DustBalance == dust && now.Purchases.Count == snapshot.Purchases.Count,
                "preserve earned inventory");
            Check(File.ReadAllBytes(options).SequenceEqual(originalOptions), "creation record preserved");
        }
        using (var p = new LocalProfile(path, phase => { if (phase == "write") throw new IOException("intentional"); }))
        {
            var off = p.PlaySettings;
            off.SetFullUnlock(false);
            var prior = File.ReadAllBytes(path);
            bool failed = false;
            try { p.ChangePlaySettings(off); }
            catch (IOException) { failed = true; }
            Check(failed && p.PlaySettings.FullUnlock && File.ReadAllBytes(path).SequenceEqual(prior), "atomic save rollback");
        }
        using (var p = new LocalProfile(path))
        {
            var s = p.PlaySettings;
            s.SetFullUnlock(false);
            s.InfiniteDust = true;
            p.ChangePlaySettings(s);
            Check(p.InfiniteDust && !p.InfiniteGold && p.Gold == p.StoredGoldBalance, "independent settings");
        }
        using (var p = new LocalProfile(path))
            Check(p.InfiniteDust && !p.InfiniteGold && !p.PlaySettings.AllCards, "round trip");
        Check(ProfileCatalog.Describe(original, slot.Id).Sandbox, "picker reflects live settings");
        Console.WriteLine("PASS direct play, original progress, optional settings, persistence, rollback and idempotence");
    }
}
