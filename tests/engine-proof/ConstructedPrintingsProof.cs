using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using static Core2026Proof;

internal static class ConstructedPrintingsProof
{
    internal static Game Start(CardClass hero = CardClass.MAGE, int seed = 76, bool current = true)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, SkipCoin = true, Shuffle = false, SkipMulligan = true,
            Logging = false, History = true, EnableCorpses = true, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            ConstructedBuild = current ? ConstructedPrintings.Build : 0,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 30).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10;
        }
        return game;
    }

    [GroupProof("constructed-printings")]
    internal static void Run()
    {
        var current = Start(CardClass.WARLOCK);
        var archived = Start(CardClass.WARLOCK, current: false);
        foreach (var branch in new[] { 1, 2 })
        {
            var fixture = Start(CardClass.DRUID);
            var caster = fixture.CurrentPlayer;
            var spell = Add(caster, "SCH_612");
            Core2026Proof.Check(spell.Card.AssetId == 59542 && spell.Card.Overload == 2 &&
                spell.Card[GameTag.OVERLOAD] == 2 && !spell.Card.HasOverload &&
                fixture.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(caster, spell, chooseOne: branch)) &&
                caster.OverloadOwed == (branch == 2 ? 2 : 0) && caster.BoardZone.Count == 4 &&
                caster.BoardZone.All(m => m.Card.Id == "SCH_612t" && m.IsRush == (branch == 2)),
                "258741 Runic Carvings charges only the Rush option");
        }
        var owner = current.Player1;
        foreach (var (id, rarity) in new[] { ("CS2_009", Rarity.FREE), ("DS1_184", Rarity.FREE),
            ("CS2_235", Rarity.COMMON), ("CS2_236", Rarity.COMMON), ("CORE_CS2_182", Rarity.COMMON),
            ("CORE_CS2_033", Rarity.RARE) })
            Core2026Proof.Check(current.MatchCard(Cards.FromId(id)).Rarity == rarity,
                "258741 physical rarity " + id);
        foreach (var original in Cards.All.Where(WildCatalog.IsPrinting)
            .Concat(ConstructedIds.All.Where(a => a.Equivalent).Select(a => Cards.FromId(a.Id))))
        {
            var printed = current.MatchCard(original);
            Core2026Proof.Check(ReferenceEquals(original, archived.MatchCard(original)) &&
                original.AssetId == printed.AssetId && original.Id == printed.Id && original.Set == printed.Set &&
                original.IsSameCardAs(printed) && original.Implemented == printed.Implemented,
                "versioned printing is a stable physical identity " + original.Id);
        }
        Core2026Proof.Check(!ReferenceEquals(Cards.RandomPool(current), Cards.RandomPool(archived)),
            "current and historical costs cannot share cached candidates");
        var twoMana = new OfflinePoolFilter(scope: PoolScope.Wild, type: CardType.MINION, minCost: 2, maxCost: 2,
            cardIds: ["AT_011"]);
        var priest = ConstructedPrintings.Current(Cards.FromId("AT_011"));
        var options = OfflineCardPools.Candidates(current, CardClass.PRIEST, twoMana, 0);
        Core2026Proof.Check(options.SingleOrDefault() == priest &&
            OfflineCardPools.Candidates(archived, CardClass.PRIEST, twoMana, 0).Count == 0 &&
            OfflineCardPools.Candidates(current, CardClass.PRIEST, twoMana, 0).Single() == priest,
            "active mana-cost filter and cached results must match the selected printing");
        var growth = Add(owner, "CS2_013");
        var old = Add(archived.Player1, "CS2_013");
        Core2026Proof.Check(growth.Cost == 2 && old.Cost == 3, "distinct ramp costs");
        var jaraxxus = Add(owner, "EX1_323");
        Core2026Proof.Check(jaraxxus.Card.Type == CardType.HERO && jaraxxus.Cost == 8 &&
            Add(archived.Player1, "EX1_323").Card.Type == CardType.MINION, "historical and current card types");
        foreach (var game in new[] { current, current.CloneExact(history: true),
            Game.LoadSnapshotWithPools(current.SaveSnapshot(), current.OfflinePools) })
        {
            var player = game.Player1;
            Core2026Proof.Check(game.UsesCurrentPrintings && game.IdEntityDic[growth.Id].Cost == 2,
                "copy and restore retain the build");
            PlayEntity(game, player, game.IdEntityDic[jaraxxus.Id]);
            Core2026Proof.Check(player.Hero.Card.AssetId == 777 && player.Hero.Armor == 5 &&
                player.Hero.HeroPower.Card.AssetId == 1178 && player.Hero.Weapon.Card.AssetId == 1660,
                "hero replacement, weapon, armor and power on the original DBF");
            Play(game, player, "CS2_042", player.Opponent.Hero);
            Core2026Proof.Check(player.Opponent.Hero.Damage == 4, "generated current card uses its 258741 battlecry");
        }
        Play(archived, archived.Player1, "CS2_042", archived.Player2.Hero);
        Core2026Proof.Check(archived.Player2.Hero.Damage == 3, "archived effect after a current match");
        Console.WriteLine("PASS 258741 printed rules, deck identity, version isolation, clone and snapshot");
    }
}
