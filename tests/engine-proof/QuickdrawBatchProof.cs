using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using HsSim;

// Quickdraw (Showdown in the Badlands) + 持枪要挟 (WW_411, Stick Up) and the first five other-class Quickdraw cards,
// official zhCN names from the pinned 37.2.0.258741 catalog / official English definitions from the facts overlay:
//   持枪要挟 (WW_411, Stick Up)        — 1-mana Rogue spell: Discover a Quickdraw card from another class.
//   脱水 (WW_325, Dehydrate)           — 3-mana Shaman spell: Lifesteal. Deal $4 damage to a minion. Quickdraw: Costs (1).
//   不许乱动 (WW_365, Lay Down the Law) — 2-mana Paladin spell: Tradeable. Set a minion's Attack/Health to 1.
//                                         Quickdraw: Then deal $1 damage to it. Official token WW_365e Justice Dispensed (1/1).
//   热浪来袭 (WW_377, Heat Wave)       — 2-mana Mage spell: Deal $2 to an enemy minion and its neighbors.
//                                         Quickdraw: To all enemies instead.
//   袋底藏沙 (WW_403, Pocket Sand)     — 2-mana Demon Hunter spell: Deal $3 damage.
//                                         Quickdraw: Your opponent's next card costs (1) more.
//   补水 (WW_823, Rehydrate)           — 2-mana Druid spell: Restore #7 Health. Quickdraw: Refresh 2 Mana Crystals.
internal static class QuickdrawBatchProof
{
    private const string StickUp = "WW_411";
    private const string Dehydrate = "WW_325";
    private const string LayDownTheLaw = "WW_365";
    private const string JusticeDispensed = "WW_365e";
    private const string HeatWave = "WW_377";
    private const string PocketSand = "WW_403";
    private const string Rehydrate = "WW_823";
    private const int WildWest = 1892;
    private const GameTag Quickdraw = (GameTag)2905;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "quickdraw-batch: " + message);

    private static Game NewGame(string[] p1Hand = null, string[] p1Deck = null, string[] p2Hand = null,
        string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.ROGUE, CardClass p2Class = CardClass.MAGE, int seed = 29,
        bool skipMulligan = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = skipMulligan,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand,
            Player2StartingHand = p2Hand,
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static Minion PutOnBoard(Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.PLAY });
        c.BoardZone.Add(minion);
        return minion;
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
            c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10,
        bool giveMana = true)
    {
        if (giveMana) GiveMana(c, mana);
        var task = PlayOptions(c, card).FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(task != null && game.Process(task), "play accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static bool Pick(Game game, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        bool accepted = game.Process(ChooseTask.Pick(c, c.Choice.Choices[index]));
        Check(accepted, "choice pick accepted");
        return accepted;
    }

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    [GroupProof("quickdraw-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(QuickdrawEntryPaths, "Quickdraw hand-entry lifecycle and official entry paths");
        RunCase(QuickdrawMulliganAndTurnChange, "Quickdraw opening hand, mulligan and turn windows");
        RunCase(QuickdrawCloneSnapshotCanonical, "Quickdraw clone, snapshot and canonical state");
        RunCase(StickUpDiscoverPoolAndChoice, "WW_411 pool, offers, choice, play and short pools");
        RunCase(StickUpPendingChoiceState, "WW_411 pending choice clone/snapshot");
        RunCase(DehydrateCostLifesteal, "WW_325 cost, damage, lifesteal, spell damage and state");
        RunCase(LayDownStatsDamageTrade, "WW_365 stats, Quickdraw damage, auras, silence, trade and state");
        RunCase(HeatWaveBaseTargeting, "WW_377 base target and neighbor damage");
        RunCase(HeatWaveQuickdraw, "WW_377 Quickdraw all-enemies mode");
        RunCase(PocketSandDamageAndTax, "WW_403 damage and Quickdraw next-card tax");
        RunCase(PocketSandTaxLifecycle, "WW_403 tax stacking, persistence, non-card actions and state");
        RunCase(RehydrateHealAndRefresh, "WW_823 heal and Quickdraw mana refresh");
        Console.WriteLine("PASS quickdraw-batch: WW_411 WW_325 WW_365 WW_377 WW_403 WW_823 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("quickdraw-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        void WildOnly(Card card, string id, CardClass owner)
        {
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(CardClassRules.IsAllowedInDeck(card, owner), id + " legal in its own class deck");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
        }

        Card stickUp = Cards.FromId(StickUp);
        Check(stickUp != null && stickUp.AssetId == 100936 && stickUp.Id == StickUp && stickUp.Name == "Stick Up",
            "WW_411 dbf 100936 identity");
        Check(stickUp.Implemented && stickUp.ExcludeFromLegacyRandomPools && stickUp.Collectible,
            "WW_411 registered implemented, collectible and out of legacy random pools");
        Check(stickUp.Type == CardType.SPELL && stickUp.Cost == 1 && stickUp.Class == CardClass.ROGUE
            && stickUp.Rarity == Rarity.COMMON && (int)stickUp.Set == WildWest && stickUp[GameTag.DISCOVER] == 1
            && stickUp[GameTag.USE_DISCOVER_VISUALS] == 1 && stickUp[Quickdraw] == 0
            && stickUp.RefTags.TryGetValue(Quickdraw, out int quickdrawRef) && quickdrawRef == 1,
            "WW_411 Wild West 1-mana Rogue common Discover spell referencing Quickdraw (not carrying the play keyword)");
        Check(stickUp.Power?.PowerTask is CustomTask && stickUp.PlayRequirements.Count == 0
            && !QuickdrawRules.IsQuickdrawCard(stickUp), "WW_411 untargeted Discover script without its own Quickdraw bonus");
        WildOnly(stickUp, StickUp, CardClass.ROGUE);

        Card dehydrate = Cards.FromId(Dehydrate);
        Check(dehydrate != null && dehydrate.AssetId == 100015 && dehydrate.Name == "Dehydrate", "WW_325 dbf 100015 identity");
        Check(dehydrate.Implemented && dehydrate.ExcludeFromLegacyRandomPools && dehydrate.Collectible,
            "WW_325 registered implemented, collectible and out of legacy random pools");
        Check(dehydrate.Type == CardType.SPELL && dehydrate.Cost == 3 && dehydrate.Class == CardClass.SHAMAN
            && dehydrate.Rarity == Rarity.COMMON && (int)dehydrate.Set == WildWest && dehydrate[GameTag.LIFESTEAL] == 1
            && dehydrate[Quickdraw] == 1 && dehydrate[GameTag.SPELL_SCHOOL] == 0 && dehydrate.LifeSteal
            && QuickdrawRules.IsQuickdrawCard(dehydrate), "WW_325 3-mana Shaman Lifesteal Quickdraw spell");
        Check(dehydrate.Power?.Aura is AdaptiveCostEffect && dehydrate.Power.PowerTask is DamageTask
            && dehydrate.PlayRequirements.Count == 2 && dehydrate.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && dehydrate.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && !dehydrate.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE),
            "WW_325 adaptive Quickdraw cost and minion-only damage task");
        WildOnly(dehydrate, Dehydrate, CardClass.SHAMAN);
        Check(!CardClassRules.IsAllowedInDeck(dehydrate, CardClass.MAGE), "WW_325 is not a Mage card");

        Card layDown = Cards.FromId(LayDownTheLaw);
        Check(layDown != null && layDown.AssetId == 101142 && layDown.Name == "Lay Down the Law", "WW_365 dbf 101142 identity");
        Check(layDown.Implemented && layDown.ExcludeFromLegacyRandomPools && layDown.Collectible,
            "WW_365 registered implemented, collectible and out of legacy random pools");
        Check(layDown.Type == CardType.SPELL && layDown.Cost == 2 && layDown.Class == CardClass.PALADIN
            && layDown.Rarity == Rarity.RARE && (int)layDown.Set == WildWest && layDown[GameTag.SPELL_SCHOOL] == 5
            && layDown[GameTag.TRADEABLE] == 1 && layDown[GameTag.DECK_ACTION_COST] == 1 && layDown[Quickdraw] == 1
            && QuickdrawRules.IsQuickdrawCard(layDown), "WW_365 2-mana Paladin Holy Tradeable Quickdraw spell");
        Check(layDown.Power?.PowerTask is CustomTask && layDown.Power.Aura == null && layDown.PlayRequirements.Count == 2
            && layDown.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && layDown.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "WW_365 custom minion-target script");
        WildOnly(layDown, LayDownTheLaw, CardClass.PALADIN);
        Check(!CardClassRules.IsAllowedInDeck(layDown, CardClass.MAGE), "WW_365 is not a Mage card");

        Card justice = Cards.FromId(JusticeDispensed);
        Check(justice != null && justice.AssetId == 104990 && justice.Name == "Justice Dispensed"
            && justice.Type == CardType.ENCHANTMENT && justice.Class == CardClass.PALADIN && (int)justice.Set == WildWest
            && !justice.Collectible && !WildCatalog.IsPrinting(justice), "WW_365e Justice Dispensed official token identity");
        Check(justice.Implemented && justice.Power?.Enchant != null && justice.Power.Enchant.Effects.Length == 2
            && justice.Power.Enchant.Effects.Any(e => e.Tag == GameTag.ATK && e.Operator == EffectOperator.SET && e.Value == 1)
            && justice.Power.Enchant.Effects.Any(e => e.Tag == GameTag.HEALTH && e.Operator == EffectOperator.SET && e.Value == 1),
            "WW_365e 1/1 stat-setting enchantment");

        Card heatWave = Cards.FromId(HeatWave);
        Check(heatWave != null && heatWave.AssetId == 101462 && heatWave.Name == "Heat Wave", "WW_377 dbf 101462 identity");
        Check(heatWave.Implemented && heatWave.ExcludeFromLegacyRandomPools && heatWave.Collectible,
            "WW_377 registered implemented, collectible and out of legacy random pools");
        Check(heatWave.Type == CardType.SPELL && heatWave.Cost == 2 && heatWave.Class == CardClass.MAGE
            && heatWave.Rarity == Rarity.RARE && (int)heatWave.Set == WildWest && heatWave[GameTag.SPELL_SCHOOL] == 2
            && heatWave[Quickdraw] == 1 && QuickdrawRules.IsQuickdrawCard(heatWave),
            "WW_377 2-mana Mage Fire Quickdraw spell");
        Check(heatWave.Power?.PowerTask is CustomTask && heatWave.SourceTargetingPredicate != null
            && heatWave.PlayRequirements.Count == 3 && heatWave.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && heatWave.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && heatWave.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET),
            "WW_377 conditional enemy-minion target requirements");
        WildOnly(heatWave, HeatWave, CardClass.MAGE);
        Check(!CardClassRules.IsAllowedInDeck(heatWave, CardClass.ROGUE), "WW_377 is not a Rogue card");

        Card pocketSand = Cards.FromId(PocketSand);
        Check(pocketSand != null && pocketSand.AssetId == 100359 && pocketSand.Name == "Pocket Sand",
            "WW_403 dbf 100359 identity");
        Check(pocketSand.Implemented && pocketSand.ExcludeFromLegacyRandomPools && pocketSand.Collectible,
            "WW_403 registered implemented, collectible and out of legacy random pools");
        Check(pocketSand.Type == CardType.SPELL && pocketSand.Cost == 2 && pocketSand.Class == CardClass.DEMONHUNTER
            && pocketSand.Rarity == Rarity.COMMON && (int)pocketSand.Set == WildWest && pocketSand[GameTag.SPELL_SCHOOL] == 0
            && pocketSand[Quickdraw] == 1 && QuickdrawRules.IsQuickdrawCard(pocketSand),
            "WW_403 2-mana Demon Hunter Quickdraw spell");
        Check(pocketSand.Power?.PowerTask is CustomTask && pocketSand.PlayRequirements.Count == 1
            && pocketSand.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY),
            "WW_403 any-character target and custom task");
        WildOnly(pocketSand, PocketSand, CardClass.DEMONHUNTER);
        Check(!CardClassRules.IsAllowedInDeck(pocketSand, CardClass.MAGE), "WW_403 is not a Mage card");

        Card rehydrate = Cards.FromId(Rehydrate);
        Check(rehydrate != null && rehydrate.AssetId == 101054 && rehydrate.Name == "Rehydrate", "WW_823 dbf 101054 identity");
        Check(rehydrate.Implemented && rehydrate.ExcludeFromLegacyRandomPools && rehydrate.Collectible,
            "WW_823 registered implemented, collectible and out of legacy random pools");
        Check(rehydrate.Type == CardType.SPELL && rehydrate.Cost == 2 && rehydrate.Class == CardClass.DRUID
            && rehydrate.Rarity == Rarity.COMMON && (int)rehydrate.Set == WildWest && rehydrate[GameTag.SPELL_SCHOOL] == 4
            && rehydrate[Quickdraw] == 1 && QuickdrawRules.IsQuickdrawCard(rehydrate),
            "WW_823 2-mana Druid Nature Quickdraw spell");
        Check(rehydrate.Power?.PowerTask is CustomTask && rehydrate.PlayRequirements.Count == 0,
            "WW_823 untargeted heal/refresh script");
        WildOnly(rehydrate, Rehydrate, CardClass.DRUID);
        Check(!CardClassRules.IsAllowedInDeck(rehydrate, CardClass.MAGE), "WW_823 is not a Mage card");

        // Dynamic Discover pool: every implemented other-class Quickdraw card, and only those.
        Card[] pool = QuickdrawRules.OtherClassQuickdrawPool();
        Check(pool.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)
            .SequenceEqual(new[] { "DEEP_024", Dehydrate, LayDownTheLaw, HeatWave, PocketSand, Rehydrate, "WW_348", "WW_358", "WW_384", "WW_436", "WW_808" }.OrderBy(id => id, StringComparer.Ordinal)),
            "WW_411 pool is exactly the implemented other-class Quickdraw cards: " + string.Join(",", pool.Select(c => c.Id)));
        Check(pool.All(c => c.Collectible && c.Implemented && c[Quickdraw] == 1 && c.Class != CardClass.ROGUE
            && c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID && WildCatalog.IsConstructed(c.Id)),
            "pool entries are collectible, implemented, Wild-admitted, Quickdraw-tagged and non-Rogue/non-Neutral");
        // WW_348 误炸 (Misfire, Warrior) is now implemented by WildWestLastBatch, so it joins the dynamic pool: all
        // eleven other-class collectible Quickdraw cards in the catalog are implemented and offered.
        string[] pending = Array.Empty<string>();
        Check(pending.All(id => Cards.FromId(id) != null && !Cards.FromId(id).Implemented)
            && pending.All(id => pool.All(c => c.Id != id)),
            "no unimplemented other-class Quickdraw card remains outside the pool: " + string.Join(",", pending));
        Check(Cards.All.Where(c => c.Collectible && c[Quickdraw] == 1 && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL)
            .All(c => pool.Any(p => p.Id == c.Id)),
            "every other-class Quickdraw card in the catalog is offered by the WW_411 pool");
        Check(pool.All(c => c.Id != StickUp && c.Class != CardClass.ROGUE), "WW_411 and Rogue Quickdraw cards are excluded from the pool");
        Check(Cards.All.Where(c => c.Collectible && c[Quickdraw] == 1 && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL)
            .Count() == 11, "catalog holds eleven non-Rogue/non-Neutral collectible Quickdraw cards");
    }

    // ------------------------------------------------------------------ Quickdraw entry paths

    private static void QuickdrawEntryPaths()
    {
        // (1) Opening hand: dealt before gameplay, never Quickdraw.
        {
            var game = NewGame(p1Hand: new[] { PocketSand, "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var sand = InHand(p1, PocketSand);
            Check(QuickdrawRules.EnteredHandOn(sand) == 0 && !QuickdrawRules.IsActive(sand),
                "opening-hand WW_403 is not Quickdraw-active");
            var p2Card = InHand(p2, "CS2_182");
            Check(p2Card.Cost == 4, "fixture: opponent card starts at 4");
            PlayCard(game, p1, sand, p2.Hero);
            Check(p2.Hero.Damage == 3 && p2Card.Cost == 4 && CostRules.Quote(p2, p2Card).Amount == 4,
                "opening-hand WW_403 deals 3 and adds no next-card tax");
        }

        // (2) Actually drawn this turn (Generic.Draw = the ordinary draw pipeline): Quickdraw active until the turn ends.
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE, p1Deck: Repeat("CS2_120", 20));
            var p1 = game.Player1;
            var p2 = game.Player2;
            SetDeck(p1, "CS2_120", "CS2_120", PocketSand);
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == PocketSand && drawn.Zone == p1.HandZone, "fixture: WW_403 drawn into hand");
            Check(QuickdrawRules.EnteredHandOn(drawn) == game.Turn && QuickdrawRules.IsActive(drawn),
                "drawn-this-turn WW_403 is Quickdraw-active");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, drawn, p2.Hero);
            Check(p2.Hero.Damage == 3 && p2Card.Cost == 5 && p2Card[GameTag.COST] == 5
                && CostRules.Quote(p2, p2Card).Amount == 5,
                "drawn-this-turn WW_403 deals 3 and raises the opponent's next card to 5 immediately");
        }

        // (3) Drawn this turn, held across the turn boundary: the bonus expires.
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            SetDeck(p1, "CS2_120", "CS2_120", PocketSand);
            var drawn = Generic.Draw(p1);
            Check(QuickdrawRules.IsActive(drawn), "fixture: drawn on turn 1 is active");
            EndTurn(game, p1);
            EndTurn(game, p2);
            Check(game.Turn == 3 && drawn.Zone == p1.HandZone, "fixture: card held into turn 3");
            Check(QuickdrawRules.EnteredHandOn(drawn) == 1 && !QuickdrawRules.IsActive(drawn),
                "held WW_403 keeps its entry turn and is no longer Quickdraw-active");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, drawn, p2.Hero);
            Check(p2.Hero.Damage == 3 && p2Card.Cost == 4 && CostRules.Quote(p2, p2Card).Amount == 4,
                "held WW_403 deals 3 with no next-card tax");
        }

        // (4) Drawn during the opponent's turn, played on your next turn: not the same turn.
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            SetDeck(p1, "CS2_120", "CS2_120", PocketSand);
            EndTurn(game, p1);
            Check(game.Turn == 2 && game.CurrentPlayer == p2, "fixture: opponent's turn 2");
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == PocketSand && QuickdrawRules.EnteredHandOn(drawn) == 2,
                "WW_403 drawn for us during the opponent's turn records turn 2");
            EndTurn(game, p2);
            Check(game.Turn == 3 && game.CurrentPlayer == p1 && !QuickdrawRules.IsActive(drawn),
                "drawn on the opponent's turn is not Quickdraw-active on our next turn");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, drawn, p2.Hero);
            Check(p2.Hero.Damage == 3 && p2Card.Cost == 4, "WW_403 drawn during the opponent's turn gives no tax");
        }

        // (5) Generated/added directly to hand without a draw: entering the hand this turn still qualifies.
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var generated = Entity.FromCard(p1, Cards.FromId(PocketSand));
            Check(!QuickdrawRules.IsActive(generated), "a freshly created but not yet held copy is not active");
            Check(Generic.AddHandPhase.Invoke(p1, generated) && generated.Zone == p1.HandZone, "fixture: generated WW_403 added to hand");
            Check(QuickdrawRules.EnteredHandOn(generated) == game.Turn && QuickdrawRules.IsActive(generated),
                "generated card entering hand this turn is Quickdraw-active");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, generated, p2.Hero);
            Check(p2Card.Cost == 5, "generated-this-turn WW_403 triggers its Quickdraw tax");
        }

        // (6) Discovered into hand through WW_411: not a draw, but a hand entry this turn -> Quickdraw active.
        {
            // Pick the first deterministic seed whose three Discover offers include WW_403 (Pocket Sand) for the
            // current implemented other-class Quickdraw pool (eleven cards incl. DEEP_024 / WW_348 / WW_358 / WW_384 / WW_436 / WW_808).
            int seed = -1;
            for (int candidate = 0; candidate < 200 && seed < 0; candidate++)
            {
                var probe = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
                    p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: candidate);
                PlayCard(probe, probe.Player1, InHand(probe.Player1, StickUp), mana: 1);
                if (probe.Player1.Choice?.Choices.Any(id => probe.IdEntityDic[id].Card.Id == PocketSand) == true)
                    seed = candidate;
            }
            Check(seed >= 0, "fixture: a deterministic seed offers WW_403 (Pocket Sand) for this hand/deck fixture");
            var game = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: seed);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var stickUp = InHand(p1, StickUp);
            int drawnBefore = p1.NumCardsDrawnThisTurn;
            PlayCard(game, p1, stickUp, mana: 1);
            Check(p1.Choice != null && p1.Choice.ChoiceAction == ChoiceAction.HAND && p1.Choice.Choices.Count == 3,
                "WW_411 opens a three-option Discover");
            int sandOffer = p1.Choice.Choices.Single(id => game.IdEntityDic[id].Card.Id == PocketSand);
            Check(Pick(game, p1, p1.Choice.Choices.IndexOf(sandOffer)), "Discover pick accepted");
            var chosen = InHand(p1, PocketSand);
            Check(chosen.Id == sandOffer && chosen.Zone == p1.HandZone && p1.NumCardsDrawnThisTurn == drawnBefore,
                "WW_411 Discover adds the chosen card to hand without counting as a draw");
            Check(QuickdrawRules.EnteredHandOn(chosen) == game.Turn && QuickdrawRules.IsActive(chosen),
                "Discovered WW_403 entered hand this turn and is Quickdraw-active");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, chosen, p2.Hero);
            Check(p2Card.Cost == 5, "Discovered-this-turn WW_403 triggers its Quickdraw tax");
        }

        // (7) A copy made directly into hand is a new hand entry and qualifies; a copy parked outside hand does not
        //     inherit the original's marker, and qualifies only once it itself enters the hand.
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var original = PlayToHand(p1, PocketSand);
            Check(QuickdrawRules.IsActive(original), "fixture: original entered hand this turn");
            var inHandCopy = Generic.Copy(p1, p1.Hero, original, Zone.HAND);
            Check(inHandCopy.Id != original.Id && inHandCopy.Zone == p1.HandZone
                && QuickdrawRules.EnteredHandOn(inHandCopy) == game.Turn && QuickdrawRules.IsActive(inHandCopy),
                "a copy created directly into hand is itself a this-turn hand entry and is Quickdraw-active");
            Check(QuickdrawRules.IsActive(original), "the original keeps its own marker after the copy");
            var parked = Generic.Copy(p1, p1.Hero, original, Zone.SETASIDE);
            Check(parked.Zone == p1.SetasideZone && QuickdrawRules.EnteredHandOn(parked) == 0 && !QuickdrawRules.IsActive(parked),
                "a copy created outside hand does not inherit the original's Quickdraw marker");
            Generic.AddHandPhase.Invoke(p1, p1.SetasideZone.Remove(parked));
            Check(parked.Zone == p1.HandZone && QuickdrawRules.EnteredHandOn(parked) == game.Turn && QuickdrawRules.IsActive(parked),
                "that copy qualifies once it enters the hand this turn");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, inHandCopy, p2.Hero);
            Check(p2Card.Cost == 5, "the hand copy triggers Quickdraw on play");
            Check(p1.HandZone.Contains(parked) && QuickdrawRules.IsActive(parked) && QuickdrawRules.IsActive(original),
                "other copies remain active in hand");
        }

        // (8) Returned to hand: the bounce Reset clears the old marker and the new hand entry marks the new turn.
        //     (The batch's Quickdraw cards are spells; this drives the same Reset + hand-entry path a bounced
        //     Quickdraw minion takes in Generic.ReturnToHandBlock.)
        {
            var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var card = PlayToHand(p1, PocketSand);
            Check(QuickdrawRules.IsActive(card), "fixture: hand entry on turn 1");
            p1.SetasideZone.Add(p1.HandZone.Remove(card));
            EndTurn(game, p1);
            EndTurn(game, p2);
            Check(game.Turn == 3 && !QuickdrawRules.IsActive(card), "fixture: earlier entry expired on turn 3");
            card.Reset();
            Check(QuickdrawRules.EnteredHandOn(card) == 0, "Reset clears the old hand-entry marker");
            Check(Generic.AddHandPhase.Invoke(p1, p1.SetasideZone.Remove(card)) && QuickdrawRules.EnteredHandOn(card) == 3
                && QuickdrawRules.IsActive(card), "returning to hand on turn 3 marks the new turn");
            var p2Card = InHand(p2, "CS2_182");
            PlayCard(game, p1, card, p2.Hero);
            Check(p2Card.Cost == 5, "returned-to-hand WW_403 triggers Quickdraw on the same turn it returns");
        }

        // (9) Stolen/swapped into the acting player's hand during their turn: qualifies for the new controller;
        //     the same swap's outgoing card is marked for the current (opponent's) turn only, so the other player
        //     cannot use it on their following turn.
        {
            var game = NewGame(p1Hand: new[] { PocketSand, "CS2_182" }, p2Hand: new[] { PocketSand, "CS2_120" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.DEMONHUNTER);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var p1Sand = p1.HandZone.First(c => c.Card.Id == PocketSand);
            var p2Sand = p2.HandZone.First(c => c.Card.Id == PocketSand);
            Check(!QuickdrawRules.IsActive(p1Sand) && !QuickdrawRules.IsActive(p2Sand), "fixture: both opening-hand copies inactive");
            SwapRules.ExchangeHands(p1);
            Check(p2Sand.Zone == p1.HandZone && p2Sand.Controller == p1 && QuickdrawRules.IsActive(p2Sand),
                "the opponent's WW_403 stolen into our hand during our turn is Quickdraw-active for us");
            Check(p1Sand.Zone == p2.HandZone && p1Sand.Controller == p2 && QuickdrawRules.EnteredHandOn(p1Sand) == game.Turn,
                "our WW_403 moved into the opponent's hand records the current turn");
            var p2Filler = p2.HandZone.First(c => c.Card.Id == "CS2_182");
            PlayCard(game, p1, p2Sand, p2.Hero);
            Check(p2.Hero.Damage == 3 && p2Filler.Cost == 5, "stolen-this-turn WW_403 triggers its Quickdraw tax");
            Check(p2Sand.Zone == p1.GraveyardZone, "the stolen card was played normally");
            EndTurn(game, p1);
            Check(game.Turn == 2 && !QuickdrawRules.IsActive(p1Sand),
                "the swapped-out card is not Quickdraw-active for the opponent on their next turn");
            var p1Filler = p1.HandZone.First(c => c.Card.Id == "CS2_120");
            PlayCard(game, p2, p1Sand, p1.Hero);
            Check(p1.Hero.Damage == 3 && p1Filler.Cost == 2 && p1Filler[GameTag.COST] == 2,
                "the swapped-out card deals 3 without Quickdraw on the opponent's next turn (CS2_120 stays at 2)");
        }

        // (10) Hand-slot exchange (the Shuffle Hands path): both exchanged entities are marked as entering a new
        //      hand on the current turn, even though their controller transfer follows afterwards.
        {
            var game = NewGame(p1Hand: new[] { PocketSand, "CS2_182" }, p2Hand: new[] { PocketSand, "CS2_120" },
                p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.DEMONHUNTER);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var incoming = p2.HandZone.First(c => c.Card.Id == PocketSand);
            var outgoing = p1.HandZone.First(c => c.Card.Id == PocketSand);
            Check(!QuickdrawRules.IsActive(incoming) && QuickdrawRules.EnteredHandOn(outgoing) == 0, "fixture: opening-hand cards inactive");
            p1.HandZone.ExchangeSlots(p2.HandZone, outgoing, incoming);
            Check(incoming.Zone == p1.HandZone && QuickdrawRules.EnteredHandOn(incoming) == game.Turn && QuickdrawRules.IsActive(incoming),
                "hand-slot exchange marks the incoming Quickdraw card for the current turn");
            Check(outgoing.Zone == p2.HandZone && QuickdrawRules.EnteredHandOn(outgoing) == game.Turn,
                "hand-slot exchange marks the outgoing card as entering the other hand this turn");
            EndTurn(game, p1);
            Check(!QuickdrawRules.IsActive(incoming) && !QuickdrawRules.IsActive(outgoing),
                "exchanged cards stop qualifying on the next turn");
        }
    }

    // ------------------------------------------------------------------ mulligan and turn windows

    private static void QuickdrawMulliganAndTurnChange()
    {
        // First player: a card mulliganed INTO the hand on turn 1 counts as entering the hand this turn and can
        // trigger Quickdraw on turn 1. The kept starting-hand Quickdraw card does not.
        {
            // Deck top is the last added card. Opening hand is the top three: [filler, filler, kept WW_403];
            // the next card (the first replacement) is the mulliganed-in WW_403.
            // Shuffle=false draws the configured deck from its first element. The first three (the opening hand) are
            // [CS2_182, PocketSand, CS2_182]; the fourth card - the first mulligan replacement - is another PocketSand.
            var p1Deck = new[] { "CS2_182", PocketSand, "CS2_182", PocketSand,
                "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120" };
            var p2Deck = new[] { "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120", "CS2_120" };
            var game = NewGame(p1Deck: p1Deck, p2Deck: p2Deck, p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE, skipMulligan: false);
            var p1 = game.Player1;
            var p2 = game.Player2;
            Check(game.Step == Step.BEGIN_MULLIGAN && p1.Choice != null && p1.Choice.ChoiceType == ChoiceType.MULLIGAN
                && p2.Choice != null, "fixture: mulligan choices offered");
            var opening = p1.HandZone.ToArray();
            Check(opening.Length == 3 && opening.Count(c => c.Card.Id == PocketSand) == 1,
                "fixture: opening hand holds one WW_403 (hand=" + string.Join(",", opening.Select(c => c.Card.Id))
                + " deck=" + string.Join(",", p1.DeckZone.Select(c => c.Card.Id)) + ")");
            Check(opening.All(c => QuickdrawRules.EnteredHandOn(c) == 0), "opening-hand entities carry no Quickdraw marker before mulligan");

            // Keep the WW_403 and one filler; replace the other filler (the one not in the keep list).
            var kept = opening.Where(c => c.Card.Id == PocketSand).Concat(opening.Where(c => c.Card.Id != PocketSand).Take(1)).ToArray();
            var replaced = opening.Single(c => c.Card.Id != PocketSand && !kept.Contains(c));
            Check(game.Process(ChooseTask.Mulligan(p1, kept.Select(c => c.Id).ToList())), "first player mulligan accepted");
            Check(game.Process(ChooseTask.Mulligan(p2, p2.Choice.Choices.ToList())), "second player keeps opening hand");
            game.MainBegin();
            Check(game.Turn == 1 && game.CurrentPlayer == p1 && game.Step == Step.MAIN_ACTION, "fixture: first player's turn 1");
            var keptSand = opening.Single(c => c.Card.Id == PocketSand);
            var replacement = p1.HandZone.Single(c => c.Card.Id == PocketSand && c.Id != keptSand.Id);
            Check(replacement.Id != keptSand.Id && replaced.Zone != p1.HandZone,
                "fixture: a mulligan replacement was dealt");
            Check(QuickdrawRules.EnteredHandOn(replacement) == 1 && QuickdrawRules.IsActive(replacement),
                "first player's mulligan replacement enters hand on turn 1 and is Quickdraw-active");
            Check(QuickdrawRules.EnteredHandOn(keptSand) == 0,
                "the kept opening-hand WW_403 remains ineligible");

            // The kept opening-hand copy is played first: no tax. Then the mulliganed-in copy: tax.
            var p2Card = PlayToHand(p2, "CS2_182");
            PlayCard(game, p1, keptSand, p2.Hero);
            Check(p2Card.Cost == 4, "kept opening-hand WW_403 gives no Quickdraw tax on turn 1");
            PlayCard(game, p1, replacement, p2.Hero);
            Check(p2Card.Cost == 5, "mulliganed-in WW_403 gives its Quickdraw tax on turn 1");
        }

        // Second player: the mulligan replacement is received during turn 1, so on their turn 2 it is not active.
        {
            // Second player's opening hand is the first four fillers; the fifth card (the first replacement) is WW_403.
            var p2Deck = Repeat("CS2_120", 4).Concat(new[] { PocketSand }).Concat(Repeat("CS2_120", 10)).ToArray();
            var game = NewGame(p1Deck: Repeat("CS2_182", 10), p2Deck: p2Deck,
                p1Class: CardClass.MAGE, p2Class: CardClass.DEMONHUNTER, skipMulligan: false);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var opening2 = p2.HandZone.ToArray();
            Check(opening2.Length == 4 && opening2.All(c => c.Card.Id == "CS2_120"), "fixture: second player's opening hand");
            // Replace the first opening card; keep the other three.
            var replace = opening2[0];
            var keep2 = opening2.Skip(1).Select(c => c.Id).ToList();
            Check(game.Process(ChooseTask.Mulligan(p1, p1.Choice.Choices.ToList())), "first player keeps opening hand");
            Check(game.Process(ChooseTask.Mulligan(p2, keep2)), "second player mulligan accepted");
            game.MainBegin();
            Check(game.Turn == 1 && game.CurrentPlayer == p1 && p2.HandZone.Any(c => c.Card.Id == PocketSand),
                "fixture: second player holds the mulliganed-in WW_403 during turn 1");
            var p2Sand = InHand(p2, PocketSand);
            Check(QuickdrawRules.EnteredHandOn(p2Sand) == 1, "second player's mulligan replacement records turn 1");
            EndTurn(game, p1);
            Check(game.Turn == 2 && game.CurrentPlayer == p2 && !QuickdrawRules.IsActive(p2Sand),
                "second player's mulligan replacement is not Quickdraw-active on their turn 2");
            var p1Card = PlayToHand(p1, "CS2_182");
            PlayCard(game, p2, p2Sand, p1.Hero);
            Check(p1.Hero.Damage == 3 && p1Card.Cost == 4, "second player's mulligan replacement gives no Quickdraw tax");
        }

        // Turn windows for the cost-changing keyword: WW_325 shows (1) while active in hand and reverts on turn change.
        {
            // The natural turn-start draw is a real draw during turn 1: it marks the card as entered this turn.
            var natural = NewGame(p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182", PocketSand, "CS2_120", "CS2_120", "CS2_120", "CS2_120" },
                p2Hand: new[] { "CS2_182" }, p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
            var naturalSand = InHand(natural.Player1, PocketSand);
            Check(naturalSand.Zone == natural.Player1.HandZone && QuickdrawRules.EnteredHandOn(naturalSand) == 1
                && QuickdrawRules.IsActive(naturalSand),
                "the natural turn-start draw on turn 1 is a this-turn draw and marks WW_403");
            PlayCard(natural, natural.Player1, naturalSand, natural.Player2.Hero, mana: 2);
            Check(InHand(natural.Player2, "CS2_182").Cost == 5,
                "a WW_403 drawn by the natural turn-start draw triggers Quickdraw when played on turn 1");

            var naturalCost = NewGame(p1Deck: new[] { "CS2_182", "CS2_182", "CS2_182", Dehydrate, "CS2_120", "CS2_120", "CS2_120", "CS2_120" },
                p2Hand: new[] { "CS2_182" }, p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var turnStartDrawn = InHand(naturalCost.Player1, Dehydrate);
            Check(QuickdrawRules.IsActive(turnStartDrawn) && turnStartDrawn.Cost == 1
                && CostRules.Quote(naturalCost.Player1, turnStartDrawn).Amount == 1,
                "a WW_325 drawn by the natural turn-start draw costs 1 immediately in hand");

            var game = NewGame(p1Hand: new[] { Dehydrate, "CS2_182" }, p1Deck: Repeat("CS2_120", 20),
                p2Hand: new[] { "CS2_120" }, p2Deck: Repeat("CS2_120", 20),
                p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1;
            var p2 = game.Player2;
            var held = InHand(p1, Dehydrate);
            Check(held.Cost == 3 && held[GameTag.COST] == 3 && CostRules.Quote(p1, held).Amount == 3,
                "opening-hand WW_325 costs 3");
            // A second copy drawn this turn costs 1 immediately.
            SetDeck(p1, "CS2_120", "CS2_120", Dehydrate);
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == Dehydrate && drawn.Cost == 1 && drawn[GameTag.COST] == 1
                && CostRules.Quote(p1, drawn).Amount == 1, "WW_325 drawn this turn costs 1 immediately in hand");
            Check(held.Cost == 3, "the opening-hand copy stays at 3");
            // Turn 1 ends: the drawn copy reverts to 3 at the start of the next turn (it was not played).
            EndTurn(game, p1);
            EndTurn(game, p2);
            Check(game.Turn == 3 && drawn.Zone == p1.HandZone && drawn.Cost == 3 && held.Cost == 3,
                "held WW_325 returns to cost 3 after the turn changes: drawn=" + drawn.Cost + " held=" + held.Cost);
        }
    }

    // ------------------------------------------------------------------ clone, snapshot and canonical state

    private static void QuickdrawCloneSnapshotCanonical()
    {
        var game = NewGame(p1Hand: new[] { PocketSand, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var sand = InHand(p1, PocketSand);
        Check(QuickdrawRules.EnteredHandOn(sand) == 0 && !QuickdrawRules.IsActive(sand), "fixture: opening-hand WW_403 inactive");
        // Draw a second copy so one is active while the other is not.
        SetDeck(p1, "CS2_120", "CS2_120", PocketSand);
        var active = Generic.Draw(p1);
        Check(active.Card.Id == PocketSand && QuickdrawRules.EnteredHandOn(active) == game.Turn && QuickdrawRules.IsActive(active),
            "fixture: the drawn copy is active");
        string state = Canonical.State(game);
        string recorded = Canonical.RecordedState(game);
        string history = Canonical.History(game);
        Check(state.Contains("|history-facts-v1:") == false && !state.Contains(((int)QuickdrawRules.EnteredHandTurn).ToString()),
            "Canonical.State excludes the private Quickdraw hand-entry turn");
        Check(!recorded.Contains(((int)QuickdrawRules.EnteredHandTurn).ToString()) && !history.Contains(((int)QuickdrawRules.EnteredHandTurn).ToString()),
            "RecordedState and PowerHistory history exclude the private Quickdraw tag");
        Check(sand.NativeTags.TryGetValue(QuickdrawRules.EnteredHandTurn, out int sandTurn) == false
            && active.NativeTags.TryGetValue(QuickdrawRules.EnteredHandTurn, out int activeTurn) && activeTurn == game.Turn,
            "fixture: only the drawn copy carries the private marker");
        var probe = game.CloneExact(history: true);
        var probeCard = probe.Player1.HandZone.First(c => c.Card.Id == PocketSand && c.Id == sand.Id);
        probeCard.NativeTags[QuickdrawRules.EnteredHandTurn] = 999;
        Check(Canonical.State(probe) == state && Canonical.RecordedState(probe) == recorded,
            "setting the private Quickdraw tag alone leaves Canonical.State and RecordedState byte-identical");

        foreach (var (label, copy) in new[] { ("CloneExact", game.CloneExact(history: true)), ("snapshot", Game.LoadSnapshot(game.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var cOriginal = c1.HandZone.First(c => c.Card.Id == PocketSand && c.Id == sand.Id);
            var cActive = c1.HandZone.First(c => c.Card.Id == PocketSand && c.Id == active.Id);
            Check(QuickdrawRules.EnteredHandOn(cOriginal) == 0 && !QuickdrawRules.IsActive(cOriginal),
                label + ": inactive copy stays inactive");
            Check(QuickdrawRules.EnteredHandOn(cActive) == game.Turn && QuickdrawRules.IsActive(cActive),
                label + ": active copy keeps its Quickdraw marker");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical with the private marker present");
            // Playing the active copy in the copy taxes only the copy's opponent; the original game is untouched.
            var c2 = copy.Player2;
            var c2Card = InHand(c2, "CS2_182");
            PlayCard(copy, c1, cActive, c2.Hero);
            Check(c2Card.Cost == 5 && c2.Hero.Damage == 3, label + ": restored active copy triggers Quickdraw");
            var liveP2Card = InHand(p2, "CS2_182");
            Check(liveP2Card.Cost == 4 && p2.Hero.Damage == 0 && QuickdrawRules.IsActive(active),
                label + ": playing in the copy leaves the original game untouched");
            // Turn change in the copy expires the marker; the original stays active on turn 1.
            var copyNext = label == "CloneExact" ? game.CloneExact(history: true) : Game.LoadSnapshot(game.SaveSnapshot());
            var n1 = copyNext.Player1;
            var nActive = n1.HandZone.First(c => c.Card.Id == PocketSand && c.Id == active.Id);
            EndTurn(copyNext, n1);
            EndTurn(copyNext, copyNext.Player2);
            Check(copyNext.Turn == 3 && !QuickdrawRules.IsActive(nActive) && nActive.Zone == n1.HandZone,
                label + ": turn change in a copy expires its Quickdraw marker");
            Check(QuickdrawRules.IsActive(active) && game.Turn == 1, label + ": original Quickdraw marker is isolated from the copy");
        }

        // A new draw in the restored game updates only the restored game.
        var restored = Game.LoadSnapshot(game.SaveSnapshot());
        var r1 = restored.Player1;
        SetDeck(r1, "CS2_120", "CS2_120", PocketSand);
        var rDrawn = Generic.Draw(r1);
        Check(rDrawn.Card.Id == PocketSand && QuickdrawRules.EnteredHandOn(rDrawn) == restored.Turn && QuickdrawRules.IsActive(rDrawn),
            "restored game marks new draws independently");
        Check(QuickdrawRules.IsActive(active) && p1.HandZone.Count(c => c.Card.Id == PocketSand) == 2,
            "original game does not gain the restored game's draw");
    }

    // ------------------------------------------------------------------ WW_411 持枪要挟

    private static void StickUpDiscoverPoolAndChoice()
    {
        var pool = QuickdrawRules.OtherClassQuickdrawPool();
        // Pick the first deterministic seed whose offers include WW_403 (Pocket Sand) for the live ten-card pool.
        int offerSeed = -1;
        for (int candidate = 0; candidate < 200 && offerSeed < 0; candidate++)
        {
            var probe = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: candidate);
            PlayCard(probe, probe.Player1, InHand(probe.Player1, StickUp), mana: 1);
            if (probe.Player1.Choice?.Choices.Any(id => probe.IdEntityDic[id].Card.Id == PocketSand) == true)
                offerSeed = candidate;
        }
        Check(offerSeed >= 0, "fixture: a deterministic seed offers WW_403 (Pocket Sand) for WW_411's Discover pool");
        var game = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: offerSeed);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var stickUp = InHand(p1, StickUp);
        int handBefore = p1.HandZone.Count;
        int drawnBefore = p1.NumCardsDrawnThisTurn;
        Check(stickUp.Cost == 1 && stickUp.Power?.PowerTask is CustomTask, "fixture: WW_411 in hand");

        PlayCard(game, p1, stickUp, mana: 1);
        Check(p1.UsedMana == 1 && !p1.HandZone.Contains(stickUp) && p1.Choice != null,
            "WW_411 costs 1, leaves the hand and opens a choice");
        Check(p1.Choice.ChoiceType == ChoiceType.GENERAL && p1.Choice.ChoiceAction == ChoiceAction.HAND
            && p1.Choice.Choices.Count == 3 && p1.Choice.HistoryDiscoverId != 0,
            "WW_411 opens an untargeted three-option Discover recorded as a semantic Discover");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == 3, "WW_411 offers three distinct card identities");
        Check(offers.All(o => pool.Any(c => c.Id == o.Card.Id)), "every offer comes from the live Quickdraw pool");
        Check(offers.All(o => o.Card.Collectible && o.Card.Implemented && o.Card[Quickdraw] == 1
            && o.Card.Class != CardClass.ROGUE && o.Card.Class != CardClass.NEUTRAL && o.Card.Class != CardClass.INVALID),
            "every offer is an implemented, collectible, non-Rogue/non-Neutral Quickdraw card");
        Check(offers.All(o => o.Zone == p1.SetasideZone && o[GameTag.CREATOR] == stickUp.Id
            && o[GameTag.DISPLAYED_CREATOR] == stickUp.Id), "offers wait set aside with WW_411 as creator");
        Check(offers.Any(o => o.Card.Id == PocketSand) && offers.Select(o => o.Card.Id).Distinct().Count() == 3,
            "the fixture seed offers three distinct Quickdraw cards including WW_403");
        Check(offers.All(o => o.Card.Id != StickUp), "WW_411 never offers itself or another Rogue card");

        int sandOfferId = offers.Single(o => o.Card.Id == PocketSand).Id;
        int chooseIndex = p1.Choice.Choices.IndexOf(sandOfferId);
        Check(Pick(game, p1, chooseIndex), "WW_411 Discover pick accepted");
        var chosen = InHand(p1, PocketSand);
        Check(chosen.Id == sandOfferId && chosen.Zone == p1.HandZone && p1.Choice == null,
            "the chosen offer entity moves from set-aside into hand and the choice closes");
        Check(stickUp.Zone == p1.GraveyardZone && p1.GraveyardZone.Contains(stickUp),
            "WW_411 is retired to the graveyard once its Discover is answered");
        Check(p1.HandZone.Count == handBefore, "WW_411 leaves the hand and the chosen card enters: net hand count unchanged");
        Check(!TemporaryRules.IsTemporary(chosen) && chosen.Cost == 2 && chosen[GameTag.COST] == 2,
            "the chosen card is a normal, non-Temporary copy at its printed cost");
        Check(p1.NumCardsDrawnThisTurn == drawnBefore, "Discovering a card does not increment cards drawn this turn");
        Check(QuickdrawRules.EnteredHandOn(chosen) == game.Turn && QuickdrawRules.IsActive(chosen),
            "the Discovered card entered hand this turn and is Quickdraw-active");
        Check(game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p1.Id
            && f.SelectedEntityIds.SequenceEqual(new[] { chosen.Id }) && f.DefinitionsKnown),
            "the pick is recorded as a completed Discover of the chosen card");

        var p2Card = InHand(p2, "CS2_182");
        PlayCard(game, p1, chosen, p2.Hero, mana: 2);
        Check(p2.Hero.Damage == 3 && p2Card.Cost == 5,
            "the chosen card is playable and its own Quickdraw triggers when played the turn it was Discovered");

        // No hard-coded offers: different seeds always give three distinct cards from the dynamic pool.
        for (int seed = 1; seed <= 12; seed++)
        {
            var g = NewGame(p1Hand: new[] { StickUp }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: seed);
            var controller = g.Player1;
            PlayCard(g, controller, InHand(controller, StickUp), mana: 1);
            Check(controller.Choice != null && controller.Choice.Choices.Count == 3
                && controller.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).Distinct().Count() == 3
                && controller.Choice.Choices.All(id => pool.Any(c => c.Id == g.IdEntityDic[id].Card.Id)),
                "seed " + seed + ": three distinct offers from the live pool");
        }

        // The shared Discover sampler exposes a short pool in full (up to three options); WW_411 has eleven
        // implemented other-class Quickdraw cards today and grows automatically as more are implemented.
        var sampler = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE).Random;
        var two = DiscoverTask.GetChoices(new[] { pool.Take(2).ToArray() }, 3, sampler);
        Check(two.Length == 2 && two.Select(c => c.Id).Distinct().Count() == 2 && two.All(c => pool.Take(2).Contains(c)),
            "a two-card pool exposes both cards as the Discover options");
        var one = DiscoverTask.GetChoices(new[] { pool.Take(1).ToArray() }, 3, sampler);
        Check(one.Length == 1 && one[0].Id == pool[0].Id, "a one-card pool exposes that single card");
        Check(Cards.All.Where(c => c.Collectible && c[Quickdraw] == 1 && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL)
            .Count(c => c.Implemented) == 11 && pool.Length == 11,
            "the pool is the implemented other-class Quickdraw cards, not a fixed hard-coded list");
    }

    private static void StickUpPendingChoiceState()
    {
        int offerSeed = -1;
        for (int candidate = 0; candidate < 200 && offerSeed < 0; candidate++)
        {
            var probe = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
                p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: candidate);
            PlayCard(probe, probe.Player1, InHand(probe.Player1, StickUp), mana: 1);
            if (probe.Player1.Choice?.Choices.Any(id => probe.IdEntityDic[id].Card.Id == PocketSand) == true)
                offerSeed = candidate;
        }
        Check(offerSeed >= 0, "fixture: a deterministic seed offers WW_403 (Pocket Sand) for the pending-choice state");
        var game = NewGame(p1Hand: new[] { StickUp, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: offerSeed);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var stickUp = InHand(p1, StickUp);
        int stickUpId = stickUp.Id;
        PlayCard(game, p1, stickUp, mana: 1);
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "fixture: pending WW_411 choice");
        int sandOfferId = p1.Choice.Choices.Single(id => game.IdEntityDic[id].Card.Id == PocketSand);
        string[] offered = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();

        foreach (var (label, copy) in new[] {
            ("CloneExact", game.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(game.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            Check(c1.Choice != null && c1.Choice.Choices.Count == 3 && c1.Choice.Choices.Contains(sandOfferId)
                && c1.Choice.HistoryDiscoverId != 0,
                label + ": the pending WW_411 Discover and its offers survive");
            Check(c1.Choice.Choices.Select(id => copy.IdEntityDic[id].Card.Id).OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(offered), label + ": the same three offers are restored");
            Check(Pick(copy, c1, c1.Choice.Choices.IndexOf(sandOfferId)), label + ": pick accepted on the copy");
            var chosen = InHand(c1, PocketSand);
            Check(chosen.Id == sandOfferId && chosen.Zone == c1.HandZone
                && QuickdrawRules.IsActive(chosen) && !TemporaryRules.IsTemporary(chosen),
                label + ": chosen card is added to hand as a normal Quickdraw-active card");
            Check(c1.GraveyardZone.Any(c => c.Id == stickUpId), label + ": the restored spell retires after the pick");
            PlayCard(copy, c1, chosen, c2.Hero, mana: 2);
            Check(c2.Hero.Damage == 3 && InHand(c2, "CS2_182").Cost == 5,
                label + ": the restored Discover resolves and the chosen card's Quickdraw triggers");
            Check(p1.Choice != null && p1.HandZone.Count(c => c.Card.Id == PocketSand) == 0
                && p2.Hero.Damage == 0, label + ": the original game's pending choice is untouched");
        }
    }

    // ------------------------------------------------------------------ WW_325 脱水

    private static void DehydrateCostLifesteal()
    {
        // Opening-hand copy: cost 3, minion-only target, 4 damage and 4 Lifesteal healing.
        var game = NewGame(p1Hand: new[] { Dehydrate, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var held = InHand(p1, Dehydrate);
        var victim = PutOnBoard(p2, "CS2_182");
        var friendly = PutOnBoard(p1, "CS2_182");
        var elusive = PutOnBoard(p2, "EDR_598");
        game.DeathProcessingAndAuraUpdate();
        Check(held.Cost == 3 && held[GameTag.COST] == 3 && CostRules.Quote(p1, held).Amount == 3,
            "opening-hand WW_325 costs 3");
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, held).Select(t => t.Target).Where(t => t != null).ToArray();
        Check(PlayOptions(p1, held).All(t => t.Target != null), "WW_325 has no untargeted play option");
        Check(targets.Any(t => t.Id == victim.Id) && targets.Any(t => t.Id == friendly.Id)
            && targets.All(t => t is Minion), "WW_325 targets any minion, friendly or enemy");
        Check(targets.All(t => t.Id != elusive.Id) && targets.All(t => t.Id != p2.Hero.Id) && targets.All(t => t.Id != p1.Hero.Id),
            "WW_325 cannot target heroes or an Elusive enemy minion");
        p1.BaseMana = 2;
        p1.UsedMana = 0;
        Check(PlayOptions(p1, held).Length == 0, "opening-hand WW_325 is unaffordable with 2 mana");

        p1.Hero.Damage = 4;
        PlayCard(game, p1, held, victim, mana: 3);
        Check(p1.UsedMana == 3, "opening-hand WW_325 charges 3 mana");
        Check(victim.Damage == 4 && victim.Zone == p2.BoardZone && victim.Health == 1, "WW_325 deals 4 damage to the target");
        Check(p1.Hero.Damage == 0 && p1.Hero.Health == 30, "Lifesteal heals the caster's hero for the 4 damage dealt");
        Check(friendly.Damage == 0 && elusive.Damage == 0 && p2.Hero.Damage == 0 && p1.Hero.Armor == 0,
            "other minions and both heroes are untouched");

        // Friendly minion target: still heals the caster's hero, capped at max Health.
        var friendlyGame = NewGame(p1Hand: new[] { Dehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var f1 = friendlyGame.Player1;
        var own = PutOnBoard(f1, "CS2_182");
        f1.Hero.Damage = 2;
        PlayCard(friendlyGame, f1, InHand(f1, Dehydrate), own, mana: 3);
        Check(own.Damage == 4 && f1.Hero.Damage == 0, "WW_325 can hit a friendly minion and heals only the missing Health");

        // No minions: the mandatory minion target makes WW_325 unplayable.
        var empty = NewGame(p1Hand: new[] { Dehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        GiveMana(empty.Player1, 10);
        Check(PlayOptions(empty.Player1, InHand(empty.Player1, Dehydrate)).Length == 0,
            "WW_325 cannot be played with no minion on the board");

        // Spell Damage +1 raises the damage (and therefore the Lifesteal heal) to 5.
        var spellPower = NewGame(p1Hand: new[] { Dehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var s1 = spellPower.Player1;
        var s2 = spellPower.Player2;
        PutOnBoard(s1, "EX1_012");
        var big = PutOnBoard(s2, "CS2_182");
        spellPower.DeathProcessingAndAuraUpdate();
        s1.Hero.Damage = 5;
        PlayCard(spellPower, s1, InHand(s1, Dehydrate), big, mana: 3);
        Check(big.Zone == s2.GraveyardZone && big.Health <= 0 && s1.Hero.Damage == 0,
            "Spell Damage +1 makes WW_325 deal 5 (lethal to a 4/5) and heal 5");

        // Lifesteal heals only for damage actually dealt: a Divine Shield absorbs the 4 damage and heals nothing.
        var shieldGame = NewGame(p1Hand: new[] { Dehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var sh1 = shieldGame.Player1;
        var sh2 = shieldGame.Player2;
        var shielded = PutOnBoard(sh2, "CS2_182");
        shielded.HasDivineShield = true;
        sh1.Hero.Damage = 4;
        PlayCard(shieldGame, sh1, InHand(sh1, Dehydrate), shielded, mana: 3);
        Check(shielded.Zone == sh2.BoardZone && !shielded.HasDivineShield && shielded.Damage == 0
            && sh1.Hero.Damage == 4,
            "Divine Shield prevents WW_325's damage and therefore its Lifesteal healing");

        // Quickdraw cost: a copy drawn this turn costs and charges 1, still deals 4 and heals 4.
        var drawnGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var d1 = drawnGame.Player1;
        var d2 = drawnGame.Player2;
        SetDeck(d1, "CS2_120", "CS2_120", Dehydrate);
        var drawn = Generic.Draw(d1);
        Check(drawn.Card.Id == Dehydrate && QuickdrawRules.IsActive(drawn)
            && drawn.Cost == 1 && drawn[GameTag.COST] == 1 && CostRules.Quote(d1, drawn).Amount == 1,
            "WW_325 drawn this turn costs 1 immediately in hand");
        var target = PutOnBoard(d2, "CS2_182");
        d1.Hero.Damage = 6;
        GiveMana(d1, 1);
        Check(PlayOptions(d1, drawn).Any(t => t.Target?.Id == target.Id), "drawn WW_325 is playable with 1 mana");
        PlayCard(drawnGame, d1, drawn, target, mana: 1);
        Check(d1.UsedMana == 1, "Quickdraw WW_325 charges 1 mana");
        Check(target.Damage == 4 && d1.Hero.Damage == 2, "Quickdraw changes only the cost: still 4 damage and 4 healing");

        // Drawn by a spell effect on the same turn: the ordinary draw pipeline marks it, so it costs 1 at once.
        var effectGame = NewGame(p1Hand: new[] { "CS2_023", "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var x1 = effectGame.Player1;
        var x2 = effectGame.Player2;
        SetDeck(x1, "CS2_120", "CS2_120", Dehydrate, "CS2_120");
        GiveMana(x1, 10);
        PlayCard(effectGame, x1, InHand(x1, "CS2_023"), null, mana: 10);
        var byEffect = InHand(x1, Dehydrate);
        Check(QuickdrawRules.IsActive(byEffect) && byEffect.Cost == 1 && QuickdrawRules.EnteredHandOn(byEffect) == effectGame.Turn,
            "WW_325 drawn by Arcane Intellect this turn is Quickdraw-active and costs 1 immediately");
        var effectVictim = PutOnBoard(x2, "CS2_182");
        PlayCard(effectGame, x1, byEffect, effectVictim, mana: 1);
        Check(x1.UsedMana == 1 && effectVictim.Damage == 4, "the effect-drawn WW_325 is playable for 1 and deals 4");

        // After the turn changes the unplayed drawn copy is back to 3 and charges 3.
        var heldGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var h1 = heldGame.Player1;
        var h2 = heldGame.Player2;
        SetDeck(h1, "CS2_120", "CS2_120", Dehydrate);
        var heldDrawn = Generic.Draw(h1);
        Check(QuickdrawRules.IsActive(heldDrawn) && heldDrawn.Cost == 1, "fixture: drawn copy active on turn 1");
        EndTurn(heldGame, h1);
        EndTurn(heldGame, h2);
        Check(heldGame.Turn == 3 && heldDrawn.Cost == 3 && CostRules.Quote(h1, heldDrawn).Amount == 3,
            "unplayed WW_325 reverts to cost 3 on the following turn");
        var lateTarget = PutOnBoard(h2, "CS2_182");
        heldGame.DeathProcessingAndAuraUpdate();
        h1.Hero.Damage = 4;
        PlayCard(heldGame, h1, heldDrawn, lateTarget, mana: 3);
        Check(h1.UsedMana == 3 && lateTarget.Damage == 4 && h1.Hero.Damage == 0,
            "held-past-the-turn WW_325 charges 3 and still deals 4 with Lifesteal");

        // Clone and snapshot: the active cost and marker travel with the state.
        var stateGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
        var g1 = stateGame.Player1;
        SetDeck(g1, "CS2_120", "CS2_120", Dehydrate);
        var stateCard = Generic.Draw(g1);
        string state = Canonical.State(stateGame);
        foreach (var (label, copy) in new[] {
            ("CloneExact", stateGame.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(stateGame.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cCard = c1.HandZone.Single(c => c.Id == stateCard.Id);
            Check(QuickdrawRules.IsActive(cCard) && cCard.Cost == 1 && CostRules.Quote(c1, cCard).Amount == 1,
                label + ": the active 1-mana Quickdraw cost survives");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before play");
            var cVictim = PutOnBoard(c2, "CS2_182");
            PlayCard(copy, c1, cCard, cVictim, mana: 1);
            Check(c1.UsedMana == 1 && cVictim.Damage == 4, label + ": restored WW_325 plays for 1 and deals 4");
            Check(stateCard.Zone == g1.HandZone && stateCard.Cost == 1 && QuickdrawRules.IsActive(stateCard),
                label + ": the original card stays active in hand");
        }
    }

    // ------------------------------------------------------------------ WW_365 不许乱动

    private static void LayDownStatsDamageTrade()
    {
        // Normal opening-hand mode: set Attack and Health to 1 (clearing damage and overriding buffs), no damage.
        var game = NewGame(p1Hand: new[] { LayDownTheLaw, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var spell = InHand(p1, LayDownTheLaw);
        var enemy = PutOnBoard(p2, "CS2_182");
        var friend = PutOnBoard(p1, "CS2_120");
        enemy.AttackDamage = 7;
        enemy.BaseHealth = 9;
        enemy.Damage = 3;
        Check(spell.Cost == 2 && !QuickdrawRules.IsActive(spell), "opening-hand WW_365 costs 2 and is inactive");
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, spell).Select(t => t.Target).Where(t => t != null).ToArray();
        Check(PlayOptions(p1, spell).All(t => t.Target != null) && targets.Length == 2
            && targets.Any(t => t.Id == enemy.Id) && targets.Any(t => t.Id == friend.Id)
            && targets.All(t => t is Minion), "WW_365 requires a minion target on either side");
        PlayCard(game, p1, spell, enemy, mana: 2);
        Check(p1.UsedMana == 2, "WW_365 charges 2 mana");
        Check(enemy.AttackDamage == 1 && enemy.BaseHealth == 1 && enemy.Health == 1 && enemy.Damage == 0
            && enemy.Zone == p2.BoardZone, "normal WW_365 sets an injured, buffed minion to exactly 1/1 with no damage");
        Check(enemy.AppliedEnchantments?.Any(e => e.Card.Id == JusticeDispensed) == true,
            "the official WW_365e Justice Dispensed enchantment is attached");
        Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0 && friend.Damage == 0, "normal mode deals no damage");
        enemy.Silence();
        Check(enemy.AttackDamage == 4 && enemy.BaseHealth == 5 && enemy.Health == 5
            && enemy.AppliedEnchantments?.Any(e => e.Card.Id == JusticeDispensed) != true,
            "silence removes the 1/1 setting and restores the printed 4/5 stats");

        // Friendly minion is legal, and with Stormwind Champion's +1/+1 aura the base 1/1 becomes 2/2.
        var auraGame = NewGame(p1Hand: new[] { LayDownTheLaw }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var a1 = auraGame.Player1;
        PutOnBoard(a1, "CS2_222");
        var auraTarget = PutOnBoard(a1, "CS2_182");
        auraGame.DeathProcessingAndAuraUpdate();
        Check(auraTarget.AttackDamage == 5 && auraTarget.BaseHealth == 6 && auraTarget.Health == 6,
            "fixture: Stormwind Champion gives the friendly 4/5 +1/+1");
        PlayCard(auraGame, a1, InHand(a1, LayDownTheLaw), auraTarget, mana: 2);
        Check(auraTarget.AttackDamage == 2 && auraTarget.BaseHealth == 2 && auraTarget.Health == 2
            && auraTarget.Zone == a1.BoardZone && auraTarget.Damage == 0,
            "the 1/1 base sits under the +1/+1 aura, yielding 2/2; the friendly minion is legal and undamaged");

        // Quickdraw on a plain 4/5: set to 1/1, then the $1 damage kills it.
        var lethalGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var l1 = lethalGame.Player1;
        var l2 = lethalGame.Player2;
        SetDeck(l1, "CS2_120", "CS2_120", LayDownTheLaw);
        var drawn = Generic.Draw(l1);
        Check(drawn.Card.Id == LayDownTheLaw && QuickdrawRules.IsActive(drawn) && drawn.Cost == 2,
            "WW_365 drawn this turn is Quickdraw-active at cost 2");
        var victim = PutOnBoard(l2, "CS2_182");
        PlayCard(lethalGame, l1, drawn, victim, mana: 2);
        Check(l1.UsedMana == 2, "Quickdraw WW_365 still costs 2");
        Check(victim.Zone == l2.GraveyardZone && l2.BoardZone.Count == 0,
            "Quickdraw WW_365 sets the target to 1 Health then deals 1 damage, killing a 4/5");
        Check(l2.Hero.Damage == 0 && l1.Hero.Damage == 0, "no hero or excess damage");

        // Quickdraw against a Divine Shield: stats still become 1/1, the $1 damage pops the shield and is prevented.
        var shieldGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var sh1 = shieldGame.Player1;
        var sh2 = shieldGame.Player2;
        SetDeck(sh1, "CS2_120", "CS2_120", LayDownTheLaw);
        var shieldDrawn = Generic.Draw(sh1);
        var shieldTarget = PutOnBoard(sh2, "CS2_182");
        shieldTarget.HasDivineShield = true;
        PlayCard(shieldGame, sh1, shieldDrawn, shieldTarget, mana: 2);
        Check(shieldTarget.Zone == sh2.BoardZone && !shieldTarget.HasDivineShield && shieldTarget.Damage == 0
            && shieldTarget.AttackDamage == 1 && shieldTarget.BaseHealth == 1 && shieldTarget.Health == 1
            && shieldTarget.AppliedEnchantments?.Any(e => e.Card.Id == JusticeDispensed) == true,
            "Quickdraw on a shielded minion sets 1/1, absorbs the damage and pops the shield");

        // $1 is spell-damage scaled: with Stormwind Champion's aura the target is 2/2 after the stat set.
        // Without Spell Damage the 1 damage leaves it alive at 1 Health; with +1 Spell Damage it dies.
        var auraQuick = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var aq1 = auraQuick.Player1;
        PutOnBoard(aq1, "CS2_222");
        var aqTarget = PutOnBoard(aq1, "CS2_182");
        SetDeck(aq1, "CS2_120", "CS2_120", LayDownTheLaw);
        var aqDrawn = Generic.Draw(aq1);
        auraQuick.DeathProcessingAndAuraUpdate();
        PlayCard(auraQuick, aq1, aqDrawn, aqTarget, mana: 2);
        Check(aqTarget.Zone == aq1.BoardZone && aqTarget.AttackDamage == 2 && aqTarget.Health == 1
            && aqTarget.Damage == 1, "Quickdraw $1 without Spell Damage leaves the aura-boosted 2/2 alive at 1 Health");

        var spellQuick = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var sq1 = spellQuick.Player1;
        PutOnBoard(sq1, "CS2_222");
        PutOnBoard(sq1, "EX1_012");
        var sqTarget = PutOnBoard(sq1, "CS2_182");
        SetDeck(sq1, "CS2_120", "CS2_120", LayDownTheLaw);
        var sqDrawn = Generic.Draw(sq1);
        spellQuick.DeathProcessingAndAuraUpdate();
        PlayCard(spellQuick, sq1, sqDrawn, sqTarget, mana: 2);
        Check(sqTarget.Zone == sq1.GraveyardZone,
            "Spell Damage +1 raises the Quickdraw damage to 2, killing the aura-boosted 2/2");

        // Tradeable: no target needed to trade; trading is not playing, so the stats are untouched and no damage is
        // dealt. The traded-for card is drawn this turn, so it is Quickdraw-active and its $1 kills the target.
        var tradeGame = NewGame(p1Hand: new[] { LayDownTheLaw, "CS2_120" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var t1 = tradeGame.Player1;
        var t2 = tradeGame.Player2;
        ClearHand(t1);
        var traded = PlayToHand(t1, LayDownTheLaw);
        SetDeck(t1, "CS2_231", LayDownTheLaw);
        var replacement = t1.DeckZone.TopCard;
        GiveMana(t1, 10);
        Check(PlayOptions(t1, traded).Length == 0, "WW_365 cannot be played with no minion on the board");
        Check(TradeCardTask.IsValid(t1, traded), "WW_365 Trade is valid without a target");
        int handBefore = t1.HandZone.Count;
        int deckBefore = t1.DeckZone.Count;
        Check(tradeGame.Process(TradeCardTask.Any(t1, traded)), "WW_365 trade accepted");
        Check(traded.Zone == t1.DeckZone && replacement.Zone == t1.HandZone && t1.HandZone.Count == handBefore
            && t1.DeckZone.Count == deckBefore, "Trade shuffles WW_365 into the deck and draws the top card");
        Check(t1.UsedMana == 1 && t1.Hero.Damage == 0 && t2.Hero.Damage == 0,
            "Trade costs its printed (1) and does not trigger WW_365's effect or damage");
        var tradedFor = InHand(t1, LayDownTheLaw);
        Check(tradedFor.Id == replacement.Id && QuickdrawRules.IsActive(tradedFor)
            && QuickdrawRules.EnteredHandOn(tradedFor) == tradeGame.Turn,
            "the replacement drawn by trading entered hand this turn and is Quickdraw-active");
        var tradeVictim = PutOnBoard(t2, "CS2_182");
        PlayCard(tradeGame, t1, tradedFor, tradeVictim, mana: 2);
        Check(t1.UsedMana == 2 && tradeVictim.Zone == t2.GraveyardZone,
            "the traded-for WW_365 can be played for 2 and its Quickdraw $1 kills the 1/1 target");

        // Clone and snapshot: the active marker and cost travel with the state; playing in a copy leaves the original.
        var stateGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var g1 = stateGame.Player1;
        SetDeck(g1, "CS2_120", "CS2_120", LayDownTheLaw);
        var stateDrawn = Generic.Draw(g1);
        string state = Canonical.State(stateGame);
        foreach (var (label, copy) in new[] {
            ("CloneExact", stateGame.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(stateGame.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cCard = c1.HandZone.Single(c => c.Id == stateDrawn.Id);
            Check(QuickdrawRules.IsActive(cCard) && cCard.Cost == 2, label + ": Quickdraw marker and cost survive");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before play");
            var cTarget = PutOnBoard(c2, "CS2_182");
            PlayCard(copy, c1, cCard, cTarget, mana: 2);
            Check(cTarget.Zone == c2.GraveyardZone, label + ": the active copy kills its target");
            Check(stateDrawn.Zone == g1.HandZone && QuickdrawRules.IsActive(stateDrawn) && g1.BoardZone.Count == 0,
                label + ": the original game is untouched");
        }
    }

    // ------------------------------------------------------------------ WW_377 热浪来袭

    private static void HeatWaveBaseTargeting()
    {
        var game = NewGame(p1Hand: new[] { HeatWave, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var spell = InHand(p1, HeatWave);
        var farLeft = PutOnBoard(p2, "CS2_182");
        var left = PutOnBoard(p2, "CS2_182");
        var center = PutOnBoard(p2, "CS2_182");
        var right = PutOnBoard(p2, "CS2_182");
        var farRight = PutOnBoard(p2, "CS2_182");
        var friendly = PutOnBoard(p1, "CS2_182");
        game.DeathProcessingAndAuraUpdate();
        Check(spell.Cost == 2 && !QuickdrawRules.IsActive(spell), "opening-hand WW_377 costs 2 and is inactive");
        GiveMana(p1, 10);
        var options = PlayOptions(p1, spell);
        var targets = options.Select(t => t.Target).ToArray();
        Check(options.Length == 5 && targets.All(t => t != null && t.Controller == p2 && t is Minion),
            "base WW_377 offers exactly the five enemy minions as targets");
        Check(targets.All(t => t.Id != friendly.Id && t.Id != p2.Hero.Id && t.Id != p1.Hero.Id),
            "base WW_377 cannot target friendly minions or either hero");
        PlayCard(game, p1, spell, center, mana: 2);
        Check(p1.UsedMana == 2, "base WW_377 costs 2");
        Check(center.Damage == 2 && left.Damage == 2 && right.Damage == 2 && center.Health == 3,
            "base WW_377 deals 2 to the target and its two immediate neighbors");
        Check(farLeft.Damage == 0 && farRight.Damage == 0 && friendly.Damage == 0 && p2.Hero.Damage == 0
            && p1.Hero.Damage == 0, "non-neighbors, friendly minion and both heroes are untouched");

        // Edge target: only one existing neighbor takes damage.
        var edgeGame = NewGame(p1Hand: new[] { HeatWave }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var e1 = PutOnBoard(edgeGame.Player2, "CS2_182");
        var e2 = PutOnBoard(edgeGame.Player2, "CS2_182");
        var edgeFriendly = PutOnBoard(edgeGame.Player1, "CS2_120");
        PlayCard(edgeGame, edgeGame.Player1, InHand(edgeGame.Player1, HeatWave), e1, mana: 2);
        Check(e1.Damage == 2 && e2.Damage == 2 && edgeFriendly.Damage == 0 && edgeGame.Player2.Hero.Damage == 0,
            "an edge target damages itself and its sole neighbor only");

        // Lethal centre: the original two neighbors still take 2, the centre dies.
        var lethalGame = NewGame(p1Hand: new[] { HeatWave }, p2Hand: new[] { "CS2_120" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var lLeft = PutOnBoard(lethalGame.Player2, "CS2_182");
        var wisp = PutOnBoard(lethalGame.Player2, "CS2_231");
        var lRight = PutOnBoard(lethalGame.Player2, "CS2_182");
        var lFriendly = PutOnBoard(lethalGame.Player1, "CS2_182");
        PlayCard(lethalGame, lethalGame.Player1, InHand(lethalGame.Player1, HeatWave), wisp, mana: 2);
        Check(wisp.Zone == lethalGame.Player2.GraveyardZone && lLeft.Damage == 2 && lRight.Damage == 2
            && lFriendly.Damage == 0 && lethalGame.Player2.Hero.Damage == 0,
            "a lethal centre still damages its original two neighbors; no hero damage");

        // Spell Damage +1 adds to each of the three hits.
        var spellGame = NewGame(p1Hand: new[] { HeatWave }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var s1 = spellGame.Player1;
        PutOnBoard(s1, "CS2_142");
        var sLeft = PutOnBoard(spellGame.Player2, "CS2_182");
        var sCenter = PutOnBoard(spellGame.Player2, "CS2_182");
        var sRight = PutOnBoard(spellGame.Player2, "CS2_182");
        var sFriendly = PutOnBoard(s1, "CS2_182");
        spellGame.DeathProcessingAndAuraUpdate();
        PlayCard(spellGame, s1, InHand(s1, HeatWave), sCenter, mana: 2);
        Check(sLeft.Damage == 3 && sCenter.Damage == 3 && sRight.Damage == 3 && sFriendly.Damage == 0
            && spellGame.Player2.Hero.Damage == 0,
            "Spell Damage +1 raises each of the target and neighbor hits from 2 to 3");

        // With no legal enemy minion the base mode is playable untargeted and fizzles (REQ_TARGET_IF_AVAILABLE).
        var emptyGame = NewGame(p1Hand: new[] { HeatWave }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        GiveMana(emptyGame.Player1, 10);
        var emptyOptions = PlayOptions(emptyGame.Player1, InHand(emptyGame.Player1, HeatWave));
        Check(emptyOptions.Length == 1 && emptyOptions[0].Target == null,
            "base WW_377 with no enemy minion offers a single untargeted play");
        PlayCard(emptyGame, emptyGame.Player1, InHand(emptyGame.Player1, HeatWave), null, mana: 2);
        Check(emptyGame.Player2.Hero.Damage == 0 && emptyGame.Player2.BoardZone.Count == 0,
            "the untargeted base mode fizzles and never damages the enemy hero");
    }

    private static void HeatWaveQuickdraw()
    {
        var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        SetDeck(p1, "CS2_120", "CS2_120", HeatWave);
        var drawn = Generic.Draw(p1);
        Check(drawn.Card.Id == HeatWave && QuickdrawRules.IsActive(drawn) && drawn.Cost == 2,
            "WW_377 drawn this turn is Quickdraw-active at cost 2");
        var a = PutOnBoard(p2, "CS2_182");
        var b = PutOnBoard(p2, "CS2_182");
        var c = PutOnBoard(p2, "CS2_182");
        var stealth = PutOnBoard(p2, "CS2_182");
        stealth.HasStealth = true;
        var elusive = PutOnBoard(p2, "EDR_598");
        var friendly = PutOnBoard(p1, "CS2_182");
        game.DeathProcessingAndAuraUpdate();
        Check(drawn.ValidPlayTargets.Count() == 0 && !drawn.IsValidPlayTarget(c) && !drawn.IsValidPlayTarget(p2.Hero)
            && drawn.IsValidPlayTarget(null), "Quickdraw WW_377 has no legal target and does not require one");
        GiveMana(p1, 10);
        var options = PlayOptions(p1, drawn);
        Check(options.Length == 1 && options[0].Target == null,
            "Quickdraw WW_377 offers only the untargeted play even with enemy minions present");
        PlayCard(game, p1, drawn, null, mana: 2);
        Check(p1.UsedMana == 2, "Quickdraw WW_377 costs 2");
        Check(p2.Hero.Damage == 2 && a.Damage == 2 && b.Damage == 2 && c.Damage == 2
            && stealth.Damage == 2 && elusive.Damage == 2,
            "Quickdraw WW_377 deals 2 to the enemy hero and every enemy minion, including Stealth and Elusive");
        Check(friendly.Damage == 0 && p1.Hero.Damage == 0, "Quickdraw WW_377 does not damage friendly characters");
        Check(a.Zone == p2.BoardZone && b.Zone == p2.BoardZone && c.Zone == p2.BoardZone,
            "2 damage leaves the 4/5 enemies alive on the board");

        // Empty enemy board: still playable untargeted and hits the enemy hero.
        var emptyGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var e1 = emptyGame.Player1;
        var e2 = emptyGame.Player2;
        SetDeck(e1, "CS2_120", "CS2_120", HeatWave);
        var eDrawn = Generic.Draw(e1);
        GiveMana(e1, 10);
        var eOptions = PlayOptions(e1, eDrawn);
        Check(eOptions.Length == 1 && eOptions[0].Target == null && QuickdrawRules.IsActive(eDrawn),
            "Quickdraw WW_377 with no enemy minion is playable untargeted");
        PlayCard(emptyGame, e1, eDrawn, null, mana: 2);
        Check(e2.Hero.Damage == 2 && e1.Hero.Damage == 0 && e2.BoardZone.Count == 0,
            "Quickdraw WW_377 with an empty enemy board hits the enemy hero for 2");

        // Spell Damage +1 adds to the hero and every enemy minion hit, and kills a 4/5.
        var spellGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var s1 = spellGame.Player1;
        var s2 = spellGame.Player2;
        SetDeck(s1, "CS2_120", "CS2_120", HeatWave);
        var sDrawn = Generic.Draw(s1);
        PutOnBoard(s1, "CS2_142");
        var sVictim = PutOnBoard(s2, "CS2_182");
        var sFriendly = PutOnBoard(s1, "CS2_182");
        spellGame.DeathProcessingAndAuraUpdate();
        PlayCard(spellGame, s1, sDrawn, null, mana: 2);
        Check(s2.Hero.Damage == 3 && sVictim.Damage == 3 && sVictim.Zone == s2.BoardZone
            && sFriendly.Damage == 0 && s1.Hero.Damage == 0,
            "Spell Damage +1 makes Quickdraw WW_377 deal 3 to the enemy hero and every enemy minion (the 4/5 survives at 2 Health)");

        // Clone and snapshot: the Quickdraw marker and untargeted mode travel with the state.
        var stateGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.MAGE, p2Class: CardClass.SHAMAN);
        var g1 = stateGame.Player1;
        SetDeck(g1, "CS2_120", "CS2_120", HeatWave);
        var stateDrawn = Generic.Draw(g1);
        string state = Canonical.State(stateGame);
        foreach (var (label, copy) in new[] {
            ("CloneExact", stateGame.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(stateGame.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cCard = c1.HandZone.Single(c => c.Id == stateDrawn.Id);
            var cEnemy = PutOnBoard(c2, "CS2_182");
            copy.DeathProcessingAndAuraUpdate();
            GiveMana(c1, 10);
            Check(QuickdrawRules.IsActive(cCard) && cCard.Cost == 2
                && PlayOptions(c1, cCard).Length == 1 && PlayOptions(c1, cCard)[0].Target == null,
                label + ": Quickdraw marker and untargeted targeting survive");
            PlayCard(copy, c1, cCard, null, mana: 2);
            Check(c2.Hero.Damage == 2 && cEnemy.Damage == 2, label + ": restored copy hits all enemies");
            Check(stateDrawn.Zone == g1.HandZone && QuickdrawRules.IsActive(stateDrawn)
                && stateGame.Player2.Hero.Damage == 0, label + ": the original game is untouched");
        }
    }

    // ------------------------------------------------------------------ WW_403 袋底藏沙

    private static void PocketSandDamageAndTax()
    {
        // Base mode: any-character target, 3 damage, no tax.
        var game = NewGame(p1Hand: new[] { PocketSand, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var sand = InHand(p1, PocketSand);
        var enemyMinion = PutOnBoard(p2, "CS2_182");
        var friendlyMinion = PutOnBoard(p1, "CS2_120");
        game.DeathProcessingAndAuraUpdate();
        Check(sand.Cost == 2 && !QuickdrawRules.IsActive(sand), "opening-hand WW_403 costs 2 and is inactive");
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, sand).Select(t => t.Target).ToArray();
        Check(targets.Length == 4 && targets.All(t => t != null) && targets.Any(t => t.Id == p1.Hero.Id)
            && targets.Any(t => t.Id == p2.Hero.Id) && targets.Any(t => t.Id == friendlyMinion.Id)
            && targets.Any(t => t.Id == enemyMinion.Id),
            "WW_403 can target any hero or minion, friendly or enemy");
        PlayCard(game, p1, sand, enemyMinion, mana: 2);
        Check(p1.UsedMana == 2 && enemyMinion.Damage == 3 && enemyMinion.Zone == p2.BoardZone,
            "base WW_403 deals 3 to the chosen enemy minion");
        Check(InHand(p2, "CS2_182").Cost == 4 && p2.Hero.Damage == 0 && friendlyMinion.Damage == 0,
            "base WW_403 adds no next-card tax and damages nothing else");

        // Friendly character target and Spell Damage.
        var friendlyGame = NewGame(p1Hand: new[] { PocketSand }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var f1 = friendlyGame.Player1;
        PutOnBoard(f1, "CS2_142");
        var own = PutOnBoard(f1, "CS2_120");
        friendlyGame.DeathProcessingAndAuraUpdate();
        var f2Card = InHand(friendlyGame.Player2, "CS2_182");
        PlayCard(friendlyGame, f1, InHand(f1, PocketSand), own, mana: 2);
        Check(own.Damage == 4, "Spell Damage +1 raises WW_403 damage to 4 on a friendly target");
        Check(f2Card.Cost == 4, "a friendly-minion target still gives no tax in base mode");
        var spellGame = NewGame(p1Hand: new[] { PocketSand }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var sp1 = spellGame.Player1;
        var sp2 = spellGame.Player2;
        PutOnBoard(sp1, "CS2_142");
        spellGame.DeathProcessingAndAuraUpdate();
        var sp2Card = InHand(sp2, "CS2_182");
        PlayCard(spellGame, sp1, InHand(sp1, PocketSand), sp2.Hero, mana: 2);
        Check(sp2.Hero.Damage == 4 && sp2Card.Cost == 4,
            "Spell Damage +1 raises base WW_403 hero damage to 4; there is still no tax");

        // Quickdraw: 3 damage, then the opponent's next card costs (1) more (any card type), consumed by that play.
        var quick = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182", "CS2_120" },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var q1 = quick.Player1;
        var q2 = quick.Player2;
        SetDeck(q1, "CS2_120", "CS2_120", PocketSand);
        var qDrawn = Generic.Draw(q1);
        Check(QuickdrawRules.IsActive(qDrawn) && qDrawn.Cost == 2, "WW_403 drawn this turn is Quickdraw-active at cost 2");
        var qCard = InHand(q2, "CS2_182");
        var qSpell = PlayToHand(q2, "CS2_029");
        var qWeapon = PlayToHand(q2, "CS2_106");
        var qOwn = InHand(q1, "CS2_182");
        Check(qCard.Cost == 4 && qSpell.Cost == 4 && qWeapon.Cost == 3 && qOwn.Cost == 4, "fixture: printed hand costs");
        PlayCard(quick, q1, qDrawn, q2.Hero, mana: 2);
        Check(q1.UsedMana == 2, "Quickdraw WW_403 costs 2");
        Check(q2.Hero.Damage == 3, "Quickdraw WW_403 still deals 3 to the enemy hero");
        Check(qCard.Cost == 5 && qCard[GameTag.COST] == 5 && CostRules.Quote(q2, qCard).Amount == 5,
            "the opponent's minion immediately shows and quotes 5 (4+1)");
        Check(qSpell.Cost == 5 && qWeapon.Cost == 4, "the tax also applies to spells and weapons in the opponent's hand");
        Check(qOwn.Cost == 4, "the tax never applies to the caster's own hand");
        EndTurn(quick, q1);
        Check(quick.Turn == 2 && quick.CurrentPlayer == q2 && qCard.Cost == 5 && qSpell.Cost == 5 && qWeapon.Cost == 4,
            "the tax persists into the opponent's next turn");
        GiveMana(q2, 10);
        var taxedPlay = PlayOptions(q2, qCard).FirstOrDefault(t => t.Target == null);
        Check(taxedPlay != null && quick.Process(taxedPlay), "the opponent plays the taxed minion");
        Check(q2.UsedMana == 5, "the next card charges 5 mana (base 4 + 1)");
        Check(qCard.Zone == q2.BoardZone, "the taxed minion resolved normally");
        Check(qSpell.Cost == 4 && qSpell[GameTag.COST] == 4 && qWeapon.Cost == 3 && qWeapon[GameTag.COST] == 3
            && CostRules.Quote(q2, qSpell).Amount == 4,
            "the one-use tax is consumed: the remaining hand and its COST tags revert to printed costs");
        GiveMana(q2, 10);
        Check(PlayOptions(q2, qWeapon).Any(t => t.Target == null), "the following card is playable at its normal cost");
    }

    private static void PocketSandTaxLifecycle()
    {
        var game = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182", LayDownTheLaw },
            p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        SetDeck(p1, "CS2_120", "CS2_120", PocketSand, PocketSand);
        var first = Generic.Draw(p1);
        var second = Generic.Draw(p1);
        Check(first.Card.Id == PocketSand && second.Card.Id == PocketSand
            && QuickdrawRules.IsActive(first) && QuickdrawRules.IsActive(second),
            "fixture: two WW_403 copies drawn this turn are both active");
        var p2Card = InHand(p2, "CS2_182");
        var p2Tradeable = InHand(p2, LayDownTheLaw);
        var p2Spare = PlayToHand(p2, "CS2_120");
        Check(p2Card.Cost == 4 && p2Tradeable.Cost == 2 && p2Spare.Cost == 2, "fixture: printed costs");
        var p1Own = InHand(p1, "CS2_182");

        PlayCard(game, p1, first, p2.Hero, mana: 2);
        Check(p2.Hero.Damage == 3 && p2Card.Cost == 5 && p2Tradeable.Cost == 3 && p2Spare.Cost == 3,
            "one Quickdraw tax raises every opponent hand card by 1");
        PlayCard(game, p1, second, p2.Hero, mana: 2);
        Check(p2.Hero.Damage == 6 && p2Card.Cost == 6 && CostRules.Quote(p2, p2Card).Amount == 6
            && p2Tradeable.Cost == 4 && p2Spare.Cost == 4 && p1Own.Cost == 4,
            "a second Quickdraw tax stacks to (2) more on the opponent's hand; own hand unaffected");
        Check(Canonical.State(game).Contains(((int)QuickdrawRules.EnteredHandTurn).ToString()) == false,
            "private Quickdraw tags stay out of canonical state even with cost rules active");

        EndTurn(game, p1);
        Check(game.Turn == 2 && game.CurrentPlayer == p2 && p2Card.Cost == 6,
            "the stacked tax persists across the turn boundary");
        var drawnWhileTaxed = game.IdEntityDic[p2.LastCardDrawn];
        Check(drawnWhileTaxed.Card.Id == "CS2_120" && drawnWhileTaxed.Cost == 4 && drawnWhileTaxed[GameTag.COST] == 4,
            "a card drawn while two taxes are pending immediately shows and quotes +2 (2 -> 4)");

        // Clone and snapshot: the stacked taxes travel as cost-rule state.
        string state = Canonical.State(game);
        foreach (var (label, copy) in new[] {
            ("CloneExact", game.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(game.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var c2 = copy.Player2;
            var cCard = c2.HandZone.Single(c => c.Id == p2Card.Id);
            Check(cCard.Cost == 6 && CostRules.Quote(c2, cCard).Amount == 6, label + ": the stacked tax survives");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before the taxed play");
            GiveMana(c2, 10);
            var cPlay = PlayOptions(c2, cCard).FirstOrDefault(t => t.Target == null);
            Check(cPlay != null && copy.Process(cPlay) && c2.UsedMana == 6,
                label + ": the taxed card charges 6 in the copy");
            Check(c2.HandZone.Single(c => c.Id == p2Spare.Id).Cost == 2,
                label + ": the tax is consumed in the copy and the spare reverts to 2");
            Check(p2Card.Zone == p2.HandZone && p2Card.Cost == 6,
                label + ": the original game keeps its card and its tax");
        }

        // Trading is not playing a card: it costs the printed Trade cost, draws a replacement, and leaves the tax.
        Check(TradeCardTask.IsValid(p2, p2Tradeable), "the taxed Tradeable card can still be traded");
        SetDeck(p2, "CS2_231", "CS2_120");
        GiveMana(p2, 10);
        Check(game.Process(TradeCardTask.Any(p2, p2Tradeable)), "Trade accepted while a tax is pending");
        Check(p2.UsedMana == 1 && p2Tradeable.Zone == p2.DeckZone,
            "trading costs only its printed (1), not the card's taxed cost, and consumes no tax");
        Check(p2Card.Cost == 6 && p2Spare.Cost == 4 && CostRules.Quote(p2, p2Card).Amount == 6,
            "trading leaves the stacked tax pending for the next card actually played");

        // Hero Power is not a card: it does not consume the tax either.
        GiveMana(p2, 10);
        Check(game.Process(HeroPowerTask.Any(p2)), "Paladin Hero Power accepted");
        Check(p2.UsedMana == 2 && p2Card.Cost == 6 && CostRules.Quote(p2, p2Card).Amount == 6,
            "using a Hero Power pays its own cost and leaves the tax pending");

        // A minion attack is not a card either.
        var attacker = PutOnBoard(p2, "CS2_171");
        game.DeathProcessingAndAuraUpdate();
        int beforeAttack = p1.Hero.Damage;
        GiveMana(p2, 10);
        Check(game.Process(MinionAttackTask.Any(p2, attacker, p1.Hero)), "minion attack accepted");
        Check(p1.Hero.Damage == beforeAttack + 1 && p2Card.Cost == 6 && CostRules.Quote(p2, p2Card).Amount == 6,
            "attacking with a minion consumes no tax");

        // The next card actually played consumes all stacked taxes; the spare reverts to its printed cost.
        GiveMana(p2, 10);
        var finalPlay = PlayOptions(p2, p2Card).FirstOrDefault(t => t.Target == null);
        Check(finalPlay != null && game.Process(finalPlay), "the taxed minion is played after trade, Hero Power and attack");
        Check(p2.UsedMana == 6 && p2Card.Zone == p2.BoardZone, "the taxed card charges 6 (4+2)");
        Check(p2Spare.Cost == 2 && CostRules.Quote(p2, p2Spare).Amount == 2 && p1Own.Cost == 4,
            "both stacked taxes are consumed; remaining hand cards and the caster's hand are back to normal");
    }

    // ------------------------------------------------------------------ WW_823 补水

    private static void RehydrateHealAndRefresh()
    {
        // Normal opening-hand mode: heals 7 to the hero, costs 2, no Mana refresh.
        var game = NewGame(p1Hand: new[] { Rehydrate, "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var spell = InHand(p1, Rehydrate);
        Check(spell.Cost == 2 && !QuickdrawRules.IsActive(spell) && spell.Card.PlayRequirements.Count == 0,
            "opening-hand WW_823 is an untargeted 2-mana spell");
        GiveMana(p1, 10);
        var options = PlayOptions(p1, spell);
        Check(options.Length == 1 && options[0].Target == null, "WW_823 has a single untargeted play option");
        p1.Hero.Damage = 10;
        GiveMana(p1, 10);
        PlayCard(game, p1, spell, null, mana: 10);
        Check(p1.UsedMana == 2 && p1.BaseMana == 10, "WW_823 costs 2 and does not change maximum Mana");
        Check(p1.Hero.Damage == 3 && p1.Hero.Health == 27, "normal WW_823 restores exactly 7 Health to the hero");
        Check(p1.UsedMana == 2 && p1.RemainingMana == 8, "normal WW_823 refreshes no Mana Crystals");
        Check(p2.Hero.Damage == 0 && p2.Hero.Health == 30, "the opponent's hero is untouched");

        // Healing is capped at max Health.
        var capGame = NewGame(p1Hand: new[] { Rehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var cap1 = capGame.Player1;
        cap1.Hero.Damage = 3;
        PlayCard(capGame, cap1, InHand(cap1, Rehydrate), null, mana: 10);
        Check(cap1.Hero.Damage == 0 && cap1.Hero.Health == 30 && cap1.UsedMana == 2,
            "WW_823 heals only the missing 3 Health and does not refresh Mana in base mode");
        var fullGame = NewGame(p1Hand: new[] { Rehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var f1 = fullGame.Player1;
        PlayCard(fullGame, f1, InHand(f1, Rehydrate), null, mana: 10);
        Check(f1.Hero.Damage == 0 && f1.Hero.Health == 30 && f1.UsedMana == 2,
            "WW_823 at full Health heals 0 and gives no Mana refresh");

        // #7 is not Spell Damage: +1 Spell Damage still heals exactly 7.
        var spellGame = NewGame(p1Hand: new[] { Rehydrate }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var sp1 = spellGame.Player1;
        PutOnBoard(sp1, "CS2_142");
        spellGame.DeathProcessingAndAuraUpdate();
        sp1.Hero.Damage = 12;
        PlayCard(spellGame, sp1, InHand(sp1, Rehydrate), null, mana: 10);
        Check(sp1.Hero.Damage == 5 && sp1.Hero.Health == 25 && sp1.UsedMana == 2,
            "Spell Damage does not increase the #7 heal or refresh Mana in base mode");

        // Quickdraw: drawn this turn, so the heal is followed by refreshing 2 Mana Crystals.
        var quick = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var q1 = quick.Player1;
        SetDeck(q1, "CS2_120", "CS2_120", Rehydrate);
        var drawn = Generic.Draw(q1);
        Check(drawn.Card.Id == Rehydrate && QuickdrawRules.IsActive(drawn) && drawn.Cost == 2,
            "WW_823 drawn this turn is Quickdraw-active at cost 2");
        q1.Hero.Damage = 10;
        q1.BaseMana = 5;
        q1.UsedMana = 3; // 2 Mana available before the play; 2 Spent Mana are already used.
        PlayCard(quick, q1, drawn, null, mana: 0, giveMana: false);
        Check(q1.BaseMana == 5, "refreshing Mana Crystals does not raise maximum Mana");
        Check(q1.UsedMana == 3 && q1.RemainingMana == 2,
            "after paying 2 (UsedMana 5) Quickdraw refreshes 2 spent crystals: UsedMana 3, 2 remaining");
        Check(q1.Hero.Damage == 3 && q1.Hero.Health == 27, "Quickdraw WW_823 still restores 7 Health to the hero");

        // With exactly 2 maximum Mana the play uses both crystals and Quickdraw refreshes both back.
        var twoMana = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var t1 = twoMana.Player1;
        SetDeck(t1, "CS2_120", "CS2_120", Rehydrate);
        var tDrawn = Generic.Draw(t1);
        t1.BaseMana = 2;
        t1.UsedMana = 0;
        t1.Hero.Damage = 0;
        PlayCard(twoMana, t1, tDrawn, null, mana: 0, giveMana: false);
        Check(t1.BaseMana == 2 && t1.UsedMana == 0 && t1.RemainingMana == 2,
            "paying 2 then refreshing 2 leaves 2 of 2 Mana available (no extra maximum crystal)");
        Check(t1.Hero.Damage == 0 && t1.Hero.Health == 30,
            "Quickdraw refreshes Mana even when the hero is at full Health and the heal does nothing");

        // Quickdraw with Spell Damage still heals exactly 7, then refreshes 2.
        var quickSpell = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var qs1 = quickSpell.Player1;
        SetDeck(qs1, "CS2_120", "CS2_120", Rehydrate);
        var qsDrawn = Generic.Draw(qs1);
        PutOnBoard(qs1, "CS2_142");
        quickSpell.DeathProcessingAndAuraUpdate();
        qs1.Hero.Damage = 12;
        qs1.BaseMana = 5;
        qs1.UsedMana = 3;
        PlayCard(quickSpell, qs1, qsDrawn, null, mana: 0, giveMana: false);
        Check(qs1.Hero.Damage == 5 && qs1.UsedMana == 3 && qs1.RemainingMana == 2,
            "Quickdraw WW_823 with Spell Damage +1 still heals 7 (#7) and refreshes 2");

        // Clone and snapshot: Quickdraw marker, Hero Health and Mana state travel with the state.
        var stateGame = NewGame(p1Hand: new[] { "CS2_182" }, p2Hand: new[] { "CS2_182" },
            p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
        var g1 = stateGame.Player1;
        SetDeck(g1, "CS2_120", "CS2_120", Rehydrate);
        var stateDrawn = Generic.Draw(g1);
        g1.Hero.Damage = 8;
        g1.BaseMana = 4;
        g1.UsedMana = 2;
        string state = Canonical.State(stateGame);
        foreach (var (label, copy) in new[] {
            ("CloneExact", stateGame.CloneExact(history: true)),
            ("snapshot", Game.LoadSnapshot(stateGame.SaveSnapshot())) })
        {
            var c1 = copy.Player1;
            var cCard = c1.HandZone.Single(c => c.Id == stateDrawn.Id);
            Check(QuickdrawRules.IsActive(cCard) && cCard.Cost == 2, label + ": the Quickdraw marker survives");
            Check(Canonical.State(copy) == state, label + ": canonical state is identical before play");
            Check(c1.BaseMana == 4 && c1.UsedMana == 2 && c1.Hero.Damage == 8, label + ": Mana and Health state restored");
            PlayCard(copy, c1, cCard, null, mana: 0, giveMana: false);
            Check(c1.Hero.Damage == 1 && c1.UsedMana == 2 && c1.RemainingMana == 2 && c1.BaseMana == 4,
                label + ": restored WW_823 heals 7 and refreshes 2 (pay 2 -> UsedMana 4 -> refresh -> 2)");
            Check(stateDrawn.Zone == g1.HandZone && g1.Hero.Damage == 8 && g1.UsedMana == 2,
                label + ": the original game is untouched");
        }
    }
}
