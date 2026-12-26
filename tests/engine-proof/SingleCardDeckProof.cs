using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static class SingleCardDeckProof
{
    [GroupProof("single-card-decks")]
    internal static void Run()
    {
        Verify("BOT_914", 50477, 22);
        Verify("DAL_800", 56047, 5);
        Verify("TOY_700", 104819, 11);
        WorkshopEffects();
    }

    private static void Verify(string id, int dbf, int count)
    {
        var source = Cards.FromId(id);
        var recipes = SingleCardDecks.Options(id);
        Core2026Proof.Check(source.AssetId == dbf && source.Implemented && WildCatalog.IsConstructed(id) &&
            FabledRules.DeckSize([id]) == 1 && recipes.Count == count, id + " one-card registration");
        var seeds = new Dictionary<int,int>();
        for (int seed = 0; seeds.Count < count && seed < 1000; seed++)
            seeds.TryAdd(new Util.DeepCloneableRandom(seed).Next(count), seed);
        Core2026Proof.Check(seeds.Count == count, "fixture covers every possible recipe");
        foreach (var (index, seed) in seeds)
        {
            var recipe = recipes[index];
            var submitted = new GameConfig
            {
                RandomSeed = seed, StartPlayer = 1, Shuffle = true, SkipMulligan = false,
                History = true, Logging = false, EnableCorpses = true,
                ConstructedBuild = ConstructedPrintings.Build,
                FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
                Player1HeroClass = CardClass.MAGE, Player1HeroCard = Cards.HeroCard(CardClass.MAGE),
                Player1Deck = [source], Player2HeroClass = CardClass.ROGUE,
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
            };
            var game = new Game(submitted);
            var owner = game.Player1;
            Core2026Proof.Check(owner.BaseClass == recipe.Class && owner.Hero.Card == Cards.HeroCard(recipe.Class) &&
                owner.Hero.HeroPower.Card == Cards.FromAssetId(owner.Hero.Card[GameTag.HERO_POWER]) &&
                owner.DeckCards.Take(recipe.Main.Length).SequenceEqual(recipe.Main.Select(ConstructedPrintings.Current)) &&
                owner.DeckCards.All(card => card.Implemented),
                id + " installs the complete list with the correct hero and power for " + recipe.Season + "/" + recipe.Class);
            if (recipe.Marker != null && recipe.Class == CardClass.ROGUE)
            {
                var treasures = owner.DeckCards.Skip(22).ToArray();
                Core2026Proof.Check(treasures.Length == 8 && treasures.Distinct().Count() == 8 &&
                    treasures.All(ExperimentalDecks.Treasures.Contains), "eight distinct treasures from the permitted pool");
            }
            else Core2026Proof.Check(owner.DeckCards.Count == recipe.Main.Length, "exact recipe size");
            foreach (var picks in recipe.Sideboards ?? new Dictionary<string,string[]>())
                Core2026Proof.Check(DeckbuildingRules.Remaining(owner, picks.Key).Select(c => c.Card.Id)
                    .SequenceEqual(picks.Value), "all recipe sideboard picks belong to their owner");
            game.StartGame();
            int physical = recipe.Main.Any(c => c.Id is "JAIL_397" or "JAIL_430") ? 40 : owner.DeckCards.Count;
            Core2026Proof.Check(owner.Choice != null && owner.DeckZone.Count + owner.HandZone.Count(c => c.Card.Id != "GAME_005") == physical,
                $"opening {recipe.Season}/{recipe.Class} expected {physical} cards, got {owner.DeckZone.Count}+{owner.HandZone.Count}");
            Core2026Proof.Check(submitted.Player1Deck.Single() == source && submitted.Player1HeroClass == CardClass.MAGE &&
                submitted.Player1Sideboards == null, "a match cannot overwrite the submitted one-card deck");
            var restored = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
            Core2026Proof.Check(HsSim.Canonical.State(restored) == HsSim.Canonical.State(game),
                "restoring an opening cannot reroll a recipe");
            if (recipe.Marker == null) continue;
            if (recipe.Class == CardClass.SHAMAN)
                Core2026Proof.Check(owner.Hero.Health == 40 && owner.HandZone.Any(c => c.Card.AssetId == 108886),
                    "quest starter guaranteed before mulligan");
            submitted.SkipMulligan = true;
            var playing = new Game(submitted);
            playing.StartGame();
            var active = playing.Player1;
            Core2026Proof.Check(active.SetasideZone.Any(c => c.Card == recipe.Marker && c[GameTag.REVEALED] == 1),
                "public experimental deck marker " + recipe.Class);
            if (recipe.Class == CardClass.WARRIOR)
            {
                var lackey = Add(active, "DAL_613");
                var ordinary = Add(active, "CS2_182");
                playing.DeathProcessingAndAuraUpdate();
                Core2026Proof.Check(lackey.Cost == 0 && ordinary.Cost == 4,
                    $"only Lackeys get the deck's cost reduction, costs {lackey.Cost} and {ordinary.Cost}");
                var loaded = Game.LoadSnapshotWithPools(playing.SaveSnapshot(), playing.OfflinePools);
                Core2026Proof.Check(loaded.IdEntityDic[lackey.Id].Cost == 0, "permanent Lackey aura survives a snapshot");
            }
            if (recipe.Class == CardClass.MAGE)
            {
                bool Shifted(IPlayable c) => c.AppliedEnchantments?.Any(e => e.Card.AssetId == 106493) == true;
                var first = active.HandZone.Where(Shifted).Select(c => c.Id).ToArray();
                Core2026Proof.Check(first.Length >= 3 && active.HandZone.Where(Shifted).All(c =>
                    c.Cost <= active.RemainingMana && c.Card.Class is CardClass.NEUTRAL or CardClass.MAGE),
                    "opening mage morphs into affordable cards");
                var saved = Game.LoadSnapshotWithPools(playing.SaveSnapshot(), playing.OfflinePools);
                foreach (var test in new[] { playing, saved })
                {
                    End(test);
                    End(test);
                    Core2026Proof.Check(first.All(n => Shifted(test.IdEntityDic[n]) &&
                        test.IdEntityDic[n].Cost <= test.CurrentPlayer.RemainingMana),
                        "the same hand entities morph again after reload");
                }
            }
        }
        Console.WriteLine($"PASS {id} all {count} decks, classes, sideboards and opening snapshots");
    }

    private static void WorkshopEffects()
    {
        foreach (var dbf in new[] { 105092, 113341 })
        {
            var g = WildSetsProof.CreateGame(246, GenerationFormat.Wild);
            var p = g.Player1;
            Play(g, p, Cards.FromAssetId(dbf).Id);
            var offers = p.Choice.Choices.Select(n => g.IdEntityDic[n]).ToArray();
            Core2026Proof.Check(offers.Length == 3 && offers.All(e => e.Card.Implemented), "three real choices");
            if (dbf == 105092)
                Core2026Proof.Check(offers.Count(c => c.Card.Class == CardClass.DRUID && c.Card.Type == CardType.SPELL) == 1 &&
                    offers.Count(c => c.Card.Class == CardClass.DRUID && c.Card.Type == CardType.MINION) == 1 &&
                    offers.Count(c => c.Card.Class == CardClass.NEUTRAL && c.Card.Type == CardType.MINION) == 1 &&
                    offers.All(c => c.Card.Cost <= p.RemainingMana), "three affordable categories");
            int selected = offers[1].Id;
            var restored = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
            PlayerDecisionProof.Answer(restored, selected);
            var hand = restored.Player1;
            Core2026Proof.Check(hand.HandZone.Single().Id == selected && hand.Choice == null,
                "keep selected physical offer after restore");
        }

        var game = WildSetsProof.CreateGame(427, GenerationFormat.Wild);
        var owner = game.Player1;
        Entity.FromCard(owner, Cards.FromId("EX1_506"), null, owner.DeckZone);
        Entity.FromCard(owner, Cards.FromId("EX1_238"), null, owner.DeckZone);
        Play(game, owner, "TOY_700t14");
        Core2026Proof.Check(owner.HandZone.Select(c => c.Card.Id).SequenceEqual(["EX1_506", "EX1_238"]),
            "tutor one Murloc then one Overload card");
        Core2026Proof.Check(owner.SecretZone.Quest?.Card.Id == "UNG_942" &&
            owner.SecretZone.ModernQuests.Select(q => q.Card.Id).SequenceEqual(["ULD_291", "SW_031"]) &&
            !QuestRules.CanInstall(owner, Cards.FromId("SW_028")), "only the starter may install three quests");
        var copy = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
        foreach (var test in new[] { game, copy })
        {
            var player = test.Player1;
            PlayEntity(test, player, player.HandZone.First());
            Core2026Proof.Check(player.SecretZone.Quest.QuestProgress == 2 &&
                player.SecretZone.ModernQuests.First().QuestProgress == 1, "summons and battlecries advance independently");
            for (int i = 0; i < 3; i++) Play(test, player, "EX1_238", player.Opponent.Hero);
            Core2026Proof.Check(player.SecretZone.Quest.QuestProgress == 2 &&
                player.SecretZone.ModernQuests.Any(q => q.Card.AssetId == 64323 && q.QuestProgress == 0) &&
                player.SecretZone.ModernQuests.Count == 2, "a questline advances alongside both other quests");
        }
        Core2026Proof.Check(HsSim.Canonical.State(game) == HsSim.Canonical.State(copy), "three simultaneous quest histories");
        Console.WriteLine("PASS experimental choices, hand changes, player aura and independent quest progression");
    }
}
