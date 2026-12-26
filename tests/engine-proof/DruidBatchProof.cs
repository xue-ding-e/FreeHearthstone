using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Miracle-Druid sample-deck batch:
//   TSC_654 水栖形态          — 0-mana Druid spell: Dredge; draw the chosen card if its Cost fits the Mana left this turn.
//   TID_001 月光射线          — 1-mana Druid spell: Deal $1 damage to an enemy twice.
//   AV_295  占领冷齿矿洞      — 2-mana Druid Choose One spell: draw lowest Cost or highest Cost card (AV_295a / AV_295b).
//   VAC_428 顺水漂流          — 1-mana Mage spell: choose a minion; enemy => Freeze, friendly => Spell Damage +1 (VAC_428e).
internal static class DruidBatchProof
{
    private const string AquaticForm = "TSC_654";
    private const string Moonbeam = "TID_001";
    private const string CaptureColdtoothMine = "AV_295";
    private const string MoreResources = "AV_295a";
    private const string MoreSupplies = "AV_295b";
    private const string GoWithTheFlow = "VAC_428";
    private const string GoWithTheFlowBuff = "VAC_428e";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "druid batch: " + message);

    internal static void Run()
    {
        Registration();
        AquaticFormCard();
        MoonbeamCard();
        CaptureColdtoothMineCard();
        GoWithTheFlowCard();
        Console.WriteLine("PASS druid-batch: TSC_654 水栖形态, TID_001 月光射线, AV_295 占领冷齿矿洞 (AV_295a 更多资源 / AV_295b 更多补给), VAC_428 顺水漂流 (VAC_428e)");
    }

    // ---- fixture helpers ----------------------------------------------------------------

    private static Game Fight(CardClass hero = CardClass.DRUID, int seed = 37, bool history = true)
    {
        CardClass opponent = hero == CardClass.MAGE ? CardClass.DRUID : CardClass.MAGE;
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = history, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = hero, Player2HeroClass = opponent,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList()
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
            player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        }
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable ToHand(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.HandZone.Add(card);
        return card;
    }

    private static IPlayable ToDeck(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(card);
        return card;
    }

    private static void ClearDeck(Controller player)
    {
        foreach (var card in player.DeckZone.ToArray()) player.SetasideZone.Add(player.DeckZone.Remove(card));
    }

    private static void Mana(Controller player, int remaining)
    {
        player.BaseMana = 10;
        player.UsedMana = 10 - Math.Clamp(remaining, 0, 10);
        player.TemporaryMana = 0;
    }

    private static IPlayable PlayAt(Game game, Controller player, string id, ICharacter target = null, int remainingMana = 10)
    {
        var source = ToHand(player, id);
        PlayAt(game, player, source, target, remainingMana);
        return source;
    }

    private static void PlayAt(Game game, Controller player, IPlayable source, ICharacter target = null, int remainingMana = 10)
    {
        Mana(player, remainingMana);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + source.Card.Id + " at " + remainingMana + " Mana");
        Check(game.Process(task), "legal play rejected: " + source.Card.Id + " at " + remainingMana + " Mana");
    }

    private static bool CanPlay(Game game, Controller player, IPlayable source, ICharacter target = null)
    {
        Mana(player, 10);
        return player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
    }

    private static void PlayBranch(Game game, Controller player, IPlayable source, int branch)
    {
        Mana(player, 10);
        var option = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.ChooseOne == branch);
        Check(option != null, "Choose One branch " + branch + " missing: " + source.Card.Id);
        Check(game.Process(option), "Choose One branch " + branch + " rejected: " + source.Card.Id);
    }

    private static void AnswerChoice(Game game, int optionIndex, string what)
    {
        var decision = game.GetPendingDecisions().Single();
        Check(optionIndex < decision.Options.Count, what + ": option index in range");
        Check(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { decision.Options[optionIndex].OptionId }), out var why),
            what + ": choice accepted " + why);
    }

    private static bool HasBuff(IPlayable card, string buffId) =>
        card.AppliedEnchantments != null && card.AppliedEnchantments.Any(e => e.Card.Id == buffId);

    private static int BuffCount(IPlayable card, string buffId) =>
        card.AppliedEnchantments?.Count(e => e.Card.Id == buffId) ?? 0;

    private static DamageResolvedHistoryFact[] Hits(Game game, IPlayable source) =>
        game.HistoryFacts.Query.Damage().Where(f => f.SourceId == source.Id).ToArray();

    // ---- registration, official pinned definitions and Wild admission --------------------

    private static void Registration()
    {
        var aquatic = Cards.FromId(AquaticForm);
        Check(aquatic != null && aquatic.AssetId == 73774 && aquatic.Id == AquaticForm && aquatic.Implemented &&
            aquatic.ExcludeFromLegacyRandomPools && aquatic.Collectible,
            "TSC_654 registered implemented and not routed into legacy generation pools");
        Check(aquatic.Type == CardType.SPELL && aquatic.Cost == 0 && aquatic.Class == CardClass.DRUID &&
            aquatic.Rarity == Rarity.RARE && (int)aquatic.Set == 1658 && aquatic.Name == "Aquatic Form" &&
            aquatic.Text == "<b>Dredge</b>. If you have the Mana to play the card this turn, draw it." &&
            aquatic[(GameTag)2332] == 1 && aquatic[GameTag.SPELL_SCHOOL] == 0 && aquatic[GameTag.MULTIPLE_CLASSES] == 0,
            "TSC_654 printed 0-mana Druid rare Dredge spell (The Sunken City, 1658)");
        Check(EffectModules.ByDbfId.GetValueOrDefault(73774) == AquaticForm, "TSC_654 effect module registered by DBF 73774");

        var moonbeam = Cards.FromId(Moonbeam);
        Check(moonbeam != null && moonbeam.AssetId == 76117 && moonbeam.Id == Moonbeam && moonbeam.Implemented &&
            moonbeam.ExcludeFromLegacyRandomPools && moonbeam.Collectible,
            "TID_001 registered implemented and not routed into legacy generation pools");
        Check(moonbeam.Type == CardType.SPELL && moonbeam.Cost == 1 && moonbeam.Class == CardClass.DRUID &&
            moonbeam.Rarity == Rarity.COMMON && (int)moonbeam.Set == 1658 && moonbeam.Name == "Moonbeam" &&
            moonbeam.Text == "Deal $1 damage to an enemy, twice." &&
            moonbeam[GameTag.SPELL_SCHOOL] == 1 && moonbeam[GameTag.MULTIPLE_CLASSES] == 0,
            "TID_001 printed 1-mana Druid common Arcane spell (The Sunken City, 1658)");
        Check(moonbeam.PlayRequirements.Count == 2 &&
            moonbeam.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int moonTarget) && moonTarget == 0 &&
            moonbeam.PlayRequirements.TryGetValue(PlayReq.REQ_ENEMY_TARGET, out int moonEnemy) && moonEnemy == 0,
            "TID_001 requires an enemy target to play");
        Check(EffectModules.ByDbfId.GetValueOrDefault(76117) == Moonbeam, "TID_001 effect module registered by DBF 76117");

        var capture = Cards.FromId(CaptureColdtoothMine);
        Check(capture != null && capture.AssetId == 70320 && capture.Id == CaptureColdtoothMine && capture.Implemented &&
            capture.ExcludeFromLegacyRandomPools && capture.Collectible,
            "AV_295 registered implemented and not routed into legacy generation pools");
        Check(capture.Type == CardType.SPELL && capture.Cost == 2 && capture.Class == CardClass.DRUID &&
            capture.Rarity == Rarity.EPIC && (int)capture.Set == 1626 && capture.Name == "Capture Coldtooth Mine" &&
            capture.Text == "<b>Choose One -</b> Draw your lowest Cost card;\nor Draw your highest\nCost card." &&
            capture.ChooseOne && capture[GameTag.CHOOSE_ONE] == 1 && capture[GameTag.SPELL_SCHOOL] == 0 &&
            capture[GameTag.MULTIPLE_CLASSES] == 0,
            "AV_295 printed 2-mana Druid epic Choose One spell (Fractured in Alterac Valley, 1626)");
        Check(EffectModules.ByDbfId.GetValueOrDefault(70320) == CaptureColdtoothMine, "AV_295 effect module registered by DBF 70320");
        Check(capture.PlayRequirements.Count == 0, "AV_295 parent has no target requirements");

        var lowest = Cards.FromId(MoreResources);
        Check(lowest != null && lowest.AssetId == 70321 && lowest.Id == MoreResources && lowest.Implemented &&
            lowest.ExcludeFromLegacyRandomPools && !lowest.Collectible &&
            lowest.Type == CardType.SPELL && lowest.Cost == 2 && lowest.Class == CardClass.DRUID &&
            (int)lowest.Set == 1626 && lowest.Name == "More Resources" && lowest.Text == "Draw your lowest Cost card." &&
            !WildCatalog.IsPrinting(lowest) && !WildCatalog.IsConstructed(MoreResources) &&
            EffectModules.ByDbfId.GetValueOrDefault(70321) == MoreResources,
            "AV_295a 更多资源 registered as the non-collectible lowest-Cost option (DBF 70321)");
        var highest = Cards.FromId(MoreSupplies);
        Check(highest != null && highest.AssetId == 70322 && highest.Id == MoreSupplies && highest.Implemented &&
            highest.ExcludeFromLegacyRandomPools && !highest.Collectible &&
            highest.Type == CardType.SPELL && highest.Cost == 2 && highest.Class == CardClass.DRUID &&
            (int)highest.Set == 1626 && highest.Name == "More Supplies" && highest.Text == "Draw your highest Cost card." &&
            !WildCatalog.IsPrinting(highest) && !WildCatalog.IsConstructed(MoreSupplies) &&
            EffectModules.ByDbfId.GetValueOrDefault(70322) == MoreSupplies,
            "AV_295b 更多补给 registered as the non-collectible highest-Cost option (DBF 70322)");

        var flow = Cards.FromId(GoWithTheFlow);
        Check(flow != null && flow.AssetId == 107776 && flow.Id == GoWithTheFlow && flow.Implemented &&
            flow.ExcludeFromLegacyRandomPools && flow.Collectible,
            "VAC_428 registered implemented and not routed into legacy generation pools");
        Check(flow.Type == CardType.SPELL && flow.Cost == 1 && flow.Class == CardClass.MAGE &&
            flow.Rarity == Rarity.EPIC && (int)flow.Set == 1905 && flow.Name == "Go with the Flow" &&
            flow.Text == "Choose a minion.\nIf it's an enemy, <b>Freeze</b> it. If it's friendly, give it <b>Spell Damage +1</b>." &&
            flow[GameTag.SPELL_SCHOOL] == 0 && flow[GameTag.MULTIPLE_CLASSES] == 0,
            "VAC_428 printed 1-mana Mage epic spell (Perils in Paradise / Island Vacation, 1905)");
        Check(flow.PlayRequirements.Count == 2 &&
            flow.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int flowTarget) && flowTarget == 0 &&
            flow.PlayRequirements.TryGetValue(PlayReq.REQ_MINION_TARGET, out int flowMinion) && flowMinion == 0,
            "VAC_428 requires any minion target to play");
        Check(EffectModules.ByDbfId.GetValueOrDefault(107776) == GoWithTheFlow, "VAC_428 effect module registered by DBF 107776");

        var flowBuff = Cards.FromId(GoWithTheFlowBuff);
        Check(flowBuff != null && flowBuff.AssetId == 116919 && flowBuff.Id == GoWithTheFlowBuff && flowBuff.Implemented &&
            flowBuff.ExcludeFromLegacyRandomPools && !flowBuff.Collectible &&
            flowBuff.Type == CardType.ENCHANTMENT && flowBuff.Class == CardClass.NEUTRAL && (int)flowBuff.Set == 1905 &&
            flowBuff.Name == "Going with the Flow" && flowBuff.Text == "<b>Spell Damage +1</b>" &&
            !WildCatalog.IsPrinting(flowBuff) && !WildCatalog.IsConstructed(GoWithTheFlowBuff) &&
            EffectModules.ByDbfId.GetValueOrDefault(116919) == GoWithTheFlowBuff,
            "VAC_428e registered as the official non-collectible Spell Damage enchantment (DBF 116919)");
        Check(flowBuff.Power?.Enchant != null && flowBuff.Power.Enchant.Effects.Length == 1 &&
            flowBuff.Power.Enchant.Effects[0].Tag == GameTag.SPELLPOWER &&
            flowBuff.Power.Enchant.Effects[0].Operator == EffectOperator.ADD &&
            flowBuff.Power.Enchant.Effects[0].Value == 1,
            "VAC_428e is a permanent Spell Damage +1 enchantment");

        foreach (var id in new[] { AquaticForm, Moonbeam, CaptureColdtoothMine, GoWithTheFlow })
        {
            var card = Cards.FromId(id);
            Check(WildCatalog.IsConstructed(id) && WildCatalog.IsPrinting(card) && !WildCatalog.IsAdmitted(id),
                id + " is Wild-constructed admitted without joining the old admitted pool");
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " is Wild-only deck legal in the installed 37.2 meta");
            Check(!Cards.FormatTypeCards(FormatType.FT_WILD).Contains(card) &&
                !Cards.FormatTypeCards(FormatType.FT_STANDARD).Contains(card),
                id + " stays out of the historical global generation pools");
        }
        Check(CardClassRules.IsAllowedInDeck(aquatic, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(aquatic, CardClass.MAGE),
            "TSC_654 belongs to Druid only");
        Check(CardClassRules.IsAllowedInDeck(moonbeam, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(moonbeam, CardClass.MAGE),
            "TID_001 belongs to Druid only");
        Check(CardClassRules.IsAllowedInDeck(capture, CardClass.DRUID) && !CardClassRules.IsAllowedInDeck(capture, CardClass.MAGE),
            "AV_295 belongs to Druid only");
        Check(CardClassRules.IsAllowedInDeck(flow, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(flow, CardClass.DRUID),
            "VAC_428 belongs to Mage only");
    }

        // ---- TSC_654 水栖形态 ---------------------------------------------------------------

    private static void AquaticFormCard()
    {
        // Each of the three bottom cards can be chosen. With enough Mana to pay its Cost, the chosen physical card
        // is put on top and then drawn. Our engine facts pin CS2_171 = 1, CS2_106 = 3, CS2_029 = 4.
        int[] bottomCosts = { 1, 3, 4 };
        for (int pick = 0; pick < 3; pick++)
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var bottom = new[]
            {
                (IPlayable)ToDeck(p, "CS2_171"),
                ToDeck(p, "CS2_106"),
                ToDeck(p, "CS2_029")
            };
            Check(bottom[0].Cost == 1 && bottom[1].Cost == 3 && bottom[2].Cost == 4,
                "Dredge fixture costs are 1 / 3 / 4");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            int mana = bottomCosts[pick];
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: mana);
            Check(p.HandZone.Count == 0 && p.Choice != null && g.GetPendingDecisions().Single().Options.Count == 3,
                "TSC_654 suspends on a Dredge choice offering the three bottom cards");
            Check(p.UsedMana == 10 - mana && p.RemainingMana == mana && p.Hero.Health == 30,
                "TSC_654 is free and leaves " + mana + " Mana");
            AnswerChoice(g, pick, "TSC_654 pick " + pick);
            var chosen = bottom[pick];
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "Dredge choice completes");
            Check(p.HandZone.Count == 1 && p.HandZone.Single() == chosen && chosen.Zone == p.HandZone,
                "affordable chosen card (Cost " + mana + ") is put on top and then drawn to hand");
            Check(p.DeckZone.Count == 4 && p.DeckZone.Contains(filler) && p.DeckZone.Contains(top) && p.DeckZone.Last() == top,
                "the other cards stay in the deck and the deck shrinks by the drawn card");
            Check(bottom.Where((card, index) => index != pick).All(card => card.Zone == p.DeckZone),
                "unchosen bottom cards remain in the deck");
            Check(p.UsedMana == 10 - mana && p.RemainingMana == mana,
                "drawing the chosen card does not spend Mana");
            Check(spell.Zone == p.GraveyardZone, "TSC_654 resolves to the graveyard");
        }

        // Boundary: a 4-cost chosen card is drawn with exactly 4 Mana remaining, but stays on top with 3.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var boar = ToDeck(p, "CS2_171");
            var axe = ToDeck(p, "CS2_106");
            var fireball = ToDeck(p, "CS2_029");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 4);
            AnswerChoice(g, 2, "TSC_654 4-cost at 4 Mana");
            Check(p.HandZone.Count == 1 && p.HandZone.Single() == fireball && fireball.Zone == p.HandZone &&
                p.DeckZone.Count == 4 && p.DeckZone.Last() == top && p.UsedMana == 6 && p.RemainingMana == 4,
                "4-cost chosen card is put on top and drawn with exactly 4 Mana remaining");
        }
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var boar = ToDeck(p, "CS2_171");
            var axe = ToDeck(p, "CS2_106");
            var fireball = ToDeck(p, "CS2_029");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 3);
            AnswerChoice(g, 2, "TSC_654 4-cost at 3 Mana");
            Check(p.HandZone.Count == 0 && fireball.Zone == p.DeckZone && p.DeckZone.Last() == fireball &&
                p.DeckZone.Count == 5 && p.UsedMana == 7 && p.RemainingMana == 3,
                "4-cost chosen card stays on top of the deck and is not drawn with only 3 Mana remaining");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && spell.Zone == p.GraveyardZone,
                "the unaffordable Dredge resolves normally and the spell goes to the graveyard");
            Generic.Draw(p);
            Check(p.HandZone.Single() == fireball && p.DeckZone.Count == 4,
                "the unaffordable chosen card was left on top and is the next card drawn");
        }

        // A 0-cost chosen card is affordable even with 0 Mana remaining.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var wisp = ToDeck(p, "CS2_231");
            ToDeck(p, "CS2_120");
            ToDeck(p, "CS2_182");
            Check(wisp.Cost == 0, "Wisp costs 0");
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 0);
            Check(p.Choice != null && p.RemainingMana == 0, "TSC_654 is playable and Dredges at 0 remaining Mana");
            AnswerChoice(g, 0, "TSC_654 Wisp at 0 Mana");
            Check(p.HandZone.Count == 1 && p.HandZone.Single() == wisp && wisp.Zone == p.HandZone &&
                p.UsedMana == 10 && p.RemainingMana == 0,
                "a 0-cost chosen card is affordable with 0 Mana and is drawn");
        }

        // Current Cost in the deck decides: a discounted 4-cost card costing 2 is affordable with 2 Mana;
        // a 2-cost card raised to 5 is not affordable with 4.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var discounted = ToDeck(p, "CS2_029");
            Effects.SetCost(2).ApplyTo(discounted);
            var raised = ToDeck(p, "CS2_120");
            Effects.SetCost(5).ApplyTo(raised);
            var wisp = ToDeck(p, "CS2_231");
            Check(discounted.Cost == 2 && raised.Cost == 5 && wisp.Cost == 0,
                "deck cards carry their modified current Costs");
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 2);
            AnswerChoice(g, 0, "TSC_654 discounted pick");
            Check(p.HandZone.Single() == discounted && discounted.Zone == p.HandZone,
                "a discounted 4-cost card currently costing 2 is drawn with 2 Mana remaining");
        }
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var wisp = ToDeck(p, "CS2_231");
            var discounted = ToDeck(p, "CS2_029");
            Effects.SetCost(2).ApplyTo(discounted);
            var raised = ToDeck(p, "CS2_120");
            Effects.SetCost(5).ApplyTo(raised);
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 4);
            AnswerChoice(g, 2, "TSC_654 raised-cost pick");
            Check(p.HandZone.Count == 0 && raised.Zone == p.DeckZone && p.DeckZone.Last() == raised &&
                discounted.Zone == p.DeckZone && wisp.Zone == p.DeckZone,
                "a card currently costing 5 is not drawn with 4 Mana remaining (printed Cost 2 is irrelevant)");
        }

        // Short decks offer only the existing bottom cards.
        foreach (int count in new[] { 1, 2 })
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var cards = new List<IPlayable>();
            for (int i = 0; i < count; i++) cards.Add(ToDeck(p, i == 0 ? "CS2_200" : "CS2_029"));
            int mana = count == 1 ? 6 : 4;
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: mana);
            var decision = g.GetPendingDecisions().Single();
            Check(decision.Options.Count == count, "a " + count + "-card deck offers exactly " + count + " Dredge choices");
            AnswerChoice(g, count - 1, "TSC_654 short deck " + count);
            var chosen = cards[count - 1];
            Check(p.HandZone.Count == 1 && p.HandZone.Single() == chosen &&
                p.DeckZone.Count == count - 1 && !p.DeckZone.Contains(chosen),
                "short deck (" + count + " card(s)): the affordable chosen card is drawn");
            if (count == 2)
                Check(p.DeckZone.Single() == cards[0], "short deck: the unchosen card remains in the deck");
        }
        {
            // Two-card deck, 3 Mana, choose the 4-cost bottom card: it stays on top.
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var six = ToDeck(p, "CS2_200");
            var four = ToDeck(p, "CS2_029");
            var spell = ToHand(p, AquaticForm);
            PlayAt(g, p, spell, null, remainingMana: 3);
            AnswerChoice(g, 1, "TSC_654 short deck unaffordable");
            Check(p.HandZone.Count == 0 && p.DeckZone.Count == 2 && p.DeckZone.Last() == four && p.DeckZone[0] == six,
                "short deck: an unaffordable chosen card stays on top with the other card below it");
        }

        // Empty deck: Dredge offers nothing, so there is no chosen card to draw and no fatigue.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var spell = ToHand(p, AquaticForm);
            int drawn = p.NumCardsDrawnThisTurn;
            PlayAt(g, p, spell, null, remainingMana: 10);
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect && p.DeckZone.IsEmpty && p.HandZone.Count == 0 &&
                p.Hero.Health == 30 && p.Hero.Damage == 0 && p.Hero.Fatigue == 0 && p.NumCardsDrawnThisTurn == drawn,
                "empty deck: Dredge offers nothing, nothing is drawn and no fatigue is taken");
            Check(spell.Zone == p.GraveyardZone && p.UsedMana == 0,
                "empty-deck TSC_654 still costs 0 and resolves to the graveyard");
        }

        // Hand overflow: the chosen card is put on top and then drawn through the ordinary draw path, so a full
        // hand burns it (removing it from the deck) and records one burn.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var boar = ToDeck(p, "CS2_171");
            var axe = ToDeck(p, "CS2_106");
            var fireball = ToDeck(p, "CS2_029");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            for (int i = 0; i < 9; i++) ToHand(p, "CS2_182");
            var spell = ToHand(p, AquaticForm);
            Check(p.HandZone.IsFull, "hand starts full with TSC_654 among the ten cards");
            PlayAt(g, p, spell, null, remainingMana: 4);
            Check(p.Choice != null && p.HandZone.Count == 9, "TSC_654 left the hand, leaving nine cards while Dredge awaits an answer");
            ToHand(p, "CS2_182"); // another card enters the hand before the chosen card is drawn
            Check(p.HandZone.IsFull, "hand is full again before the chosen card is drawn");
            int burns = g.HistoryFacts.Query.Burns().Count();
            AnswerChoice(g, 2, "TSC_654 full-hand burn pick");
            Check(p.HandZone.Count == 10 && fireball.Zone == p.GraveyardZone && !p.HandZone.Contains(fireball),
                "affordable chosen card is drawn into a full hand and burned to the graveyard");
            Check(p.DeckZone.Count == 4 && p.DeckZone.Last() == top && boar.Zone == p.DeckZone && axe.Zone == p.DeckZone,
                "burn removes the chosen card from the deck and leaves the other cards in order");
            Check(g.HistoryFacts.Query.Burns().Count() == burns + 1 &&
                g.HistoryFacts.Query.Burns().Any(b => b.CardId == fireball.Id),
                "exactly one full-hand burn fact recorded for the chosen physical card");
        }

        // Clone and snapshot while the Dredge choice is pending resume identically (affordable -> drawn).
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var boar = ToDeck(p, "CS2_171");
            var axe = ToDeck(p, "CS2_106");
            var fireball = ToDeck(p, "CS2_029");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            var spell = ToHand(p, AquaticForm);
            var clone = g.CloneExact(history: true);
            var cloneSpell = (IPlayable)clone.IdEntityDic[spell.Id];
            PlayAt(g, p, spell, null, remainingMana: 4);
            PlayAt(clone, clone.Player1, cloneSpell, null, remainingMana: 4);
            Check(p.Choice != null && clone.Player1.Choice != null &&
                g.Resolution.HasSuspendedEffect && clone.Resolution.HasSuspendedEffect,
                "TSC_654 suspends on the Dredge choice in both original and clone");
            var bytes = g.SaveSnapshot();
            var restored = Game.LoadSnapshot(bytes);
            Check(bytes.SequenceEqual(restored.SaveSnapshot()) && restored.GetPendingDecisions().Single().Options.Count == 3,
                "snapshot round-trips the pending TSC_654 Dredge decision");
            Check(clone.GetPendingDecisions().Single().Options.Select(o => o.OptionId).SequenceEqual(
                g.GetPendingDecisions().Single().Options.Select(o => o.OptionId)),
                "clone preserves the pending Dredge options");
            AnswerChoice(g, 2, "original TSC_654 affordable pick");
            AnswerChoice(clone, 2, "cloned TSC_654 affordable pick");
            AnswerChoice(restored, 2, "restored TSC_654 affordable pick");
            var cloneFireball = clone.IdEntityDic[fireball.Id];
            var restoredFireball = restored.IdEntityDic[fireball.Id];
            Check(p.HandZone.Single() == fireball && clone.Player1.HandZone.Single() == cloneFireball &&
                restored.Player1.HandZone.Single() == restoredFireball,
                "original, exact clone and snapshot all draw the chosen physical card after Dredge");
            Check(p.DeckZone.Count == 4 && clone.Player1.DeckZone.Count == 4 && restored.Player1.DeckZone.Count == 4 &&
                p.RemainingMana == 4 && clone.Player1.RemainingMana == 4 && restored.Player1.RemainingMana == 4,
                "same deck size and remaining Mana in all three variants");
            Check(Canonical.State(g) == Canonical.State(clone), "resolving the pending affordable Dredge is clone-exact");
            Check(Canonical.State(g) == Canonical.State(restored),
                "resolving the pending affordable Dredge after snapshot restore matches the original");
        }

        // Clone and snapshot while pending (unaffordable -> stays on top, not drawn).
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var boar = ToDeck(p, "CS2_171");
            var axe = ToDeck(p, "CS2_106");
            var fireball = ToDeck(p, "CS2_029");
            var filler = ToDeck(p, "CS2_182");
            var top = ToDeck(p, "CS2_120");
            var spell = ToHand(p, AquaticForm);
            var clone = g.CloneExact(history: true);
            var cloneSpell = (IPlayable)clone.IdEntityDic[spell.Id];
            PlayAt(g, p, spell, null, remainingMana: 3);
            PlayAt(clone, clone.Player1, cloneSpell, null, remainingMana: 3);
            var restored = Game.LoadSnapshot(g.SaveSnapshot());
            AnswerChoice(g, 2, "original TSC_654 unaffordable pick");
            AnswerChoice(clone, 2, "cloned TSC_654 unaffordable pick");
            AnswerChoice(restored, 2, "restored TSC_654 unaffordable pick");
            var cloneFireball = clone.IdEntityDic[fireball.Id];
            var restoredFireball = restored.IdEntityDic[fireball.Id];
            Check(p.HandZone.Count == 0 && clone.Player1.HandZone.Count == 0 && restored.Player1.HandZone.Count == 0,
                "unaffordable chosen card is not drawn in original, clone or snapshot");
            Check(p.DeckZone.Last() == fireball && clone.Player1.DeckZone.Last() == cloneFireball &&
                restored.Player1.DeckZone.Last() == restoredFireball && p.DeckZone.Count == 5,
                "unaffordable chosen physical card stays on top of the deck in all variants");
            Check(Canonical.State(g) == Canonical.State(clone), "resolving the pending unaffordable Dredge is clone-exact");
            Check(Canonical.State(g) == Canonical.State(restored),
                "resolving the pending unaffordable Dredge after snapshot restore matches the original");
        }
    }

        // ---- TID_001 月光射线 ---------------------------------------------------------------

    private static void MoonbeamCard()
    {
        // Two separate 1-damage hits on an enemy minion.
        {
            var g = Fight();
            var p = g.Player1;
            var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var source = Core2026Proof.Play(g, p, Moonbeam, victim);
            var hits = Hits(g, source);
            Check(p.UsedMana == 1 && source.Zone == p.GraveyardZone, "TID_001 costs 1 and resolves to the graveyard");
            Check(victim.Damage == 2 && victim.Health == 3 && victim.Zone == p.Opponent.BoardZone,
                "an enemy minion takes 2 total damage from TID_001");
            Check(hits.Length == 2 && hits.All(h => h.Amount == 1 && h.VictimId == victim.Id && h.SourceKind == CardType.SPELL),
                "TID_001 records two separate 1-damage spell hits on the chosen enemy minion");
            Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "only the chosen enemy is damaged");
        }

        // Enemy hero is a legal target.
        {
            var g = Fight();
            var p = g.Player1;
            var source = Core2026Proof.Play(g, p, Moonbeam, p.Opponent.Hero);
            var hits = Hits(g, source);
            Check(p.Opponent.Hero.Damage == 2 && p.Opponent.Hero.Health == 28,
                "TID_001 can target the enemy hero for 2 total damage");
            Check(hits.Length == 2 && hits.All(h => h.Amount == 1 && h.VictimId == p.Opponent.Hero.Id),
                "enemy hero takes two separate 1-damage hits");
        }

        // $1 scales with Spell Damage on each hit: +1 => 2 twice (4), +2 => 3 twice (6).
        {
            var g = Fight();
            var p = g.Player1;
            Core2026Proof.Summon(p, "CS2_142");
            Check(p.CurrentSpellPower == 1, "one Kobold Geomancer gives Spell Damage +1");
            var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var source = Core2026Proof.Play(g, p, Moonbeam, victim);
            var hits = Hits(g, source);
            Check(hits.Length == 2 && hits.All(h => h.Amount == 2) && victim.Damage == 4 && victim.Health == 1,
                "Spell Damage +1 makes each of the two hits deal 2 damage (4 total)");

            Core2026Proof.Summon(p, "CS2_142");
            var second = Core2026Proof.Summon(p.Opponent, "CS2_182");
            source = Core2026Proof.Play(g, p, Moonbeam, second);
            hits = Hits(g, source);
            Check(p.CurrentSpellPower == 2 && hits.Length == 2 && hits.All(h => h.Amount == 3) && second.Damage == 6,
                "Spell Damage +2 makes each of the two hits deal 3 damage (6 total)");

            int before = p.Opponent.Hero.Health;
            source = Core2026Proof.Play(g, p, Moonbeam, p.Opponent.Hero);
            hits = Hits(g, source);
            Check(before - p.Opponent.Hero.Health == 6 && hits.Length == 2 && hits.All(h => h.Amount == 3),
                "Spell Damage applies to each hit on the enemy hero as well");
        }

        // A 1-health minion dies to the first hit; the second hit has no valid target and does not land again.
        {
            var g = Fight();
            var p = g.Player1;
            var victim = Core2026Proof.Summon(p.Opponent, "CS2_171");
            var source = Core2026Proof.Play(g, p, Moonbeam, victim);
            var hits = Hits(g, source);
            Check(victim.Zone == p.Opponent.GraveyardZone && victim.Damage == 1 && victim.Health <= 0,
                "a 1-health minion dies to the first hit");
            Check(hits.Length == 1 && hits[0].Amount == 1 && hits[0].VictimId == victim.Id,
                "the second hit fizzles after the first hit kills the 1-health target");
        }

        // Divine Shield: the first hit is absorbed, the second hit still resolves as its own damage event.
        {
            var g = Fight();
            var p = g.Player1;
            var shield = Core2026Proof.Summon(p.Opponent, "EX1_008");
            Check(shield.HasDivineShield && shield.Health == 1 && shield.AttackDamage == 1,
                "Argent Squire enters as a 1/1 with Divine Shield");
            var source = Core2026Proof.Play(g, p, Moonbeam, shield);
            var hits = Hits(g, source);
            Check(shield.Zone == p.Opponent.GraveyardZone && !shield.HasDivineShield && shield.Damage == 1,
                "Divine Shield absorbs the first hit; the second hit kills the 1-health minion");
            Check(hits.Length == 1 && hits[0].Amount == 1,
                "only the second (unshielded) hit deals damage; the shield absorbed a separate first hit");
        }
        {
            var g = Fight();
            var p = g.Player1;
            var shielded = Core2026Proof.Summon(p.Opponent, "CS2_182");
            shielded.HasDivineShield = true;
            var source = Core2026Proof.Play(g, p, Moonbeam, shielded);
            var hits = Hits(g, source);
            Check(!shielded.HasDivineShield && shielded.Damage == 1 && shielded.Health == 4 &&
                shielded.Zone == p.Opponent.BoardZone,
                "Divine Shield pops on the first hit and the second hit deals 1 damage to a surviving minion");
            Check(hits.Length == 1 && hits[0].Amount == 1, "the surviving shielded minion takes the second hit only");
        }

        // Deathrattles wait for the spell to finish; a lethal first hit still stops the second hit.
        {
            var g = Fight();
            var p = g.Player1;
            var hoarder = Core2026Proof.Summon(p.Opponent, "EX1_096");
            int hand = p.Opponent.HandZone.Count, deck = p.Opponent.DeckZone.Count;
            var source = Core2026Proof.Play(g, p, Moonbeam, hoarder);
            Check(hoarder.Zone == p.Opponent.GraveyardZone && Hits(g, source).Length == 1,
                "Loot Hoarder dies to the first hit (one damage event)");
            Check(p.Opponent.HandZone.Count == hand + 1 && p.Opponent.DeckZone.Count == deck - 1,
                "Loot Hoarder's Deathrattle draws one card after the spell");
        }
        {
            var g = Fight();
            var p = g.Player1;
            var creeper = Core2026Proof.Summon(p.Opponent, "FP1_002");
            var source = Core2026Proof.Play(g, p, Moonbeam, creeper);
            var hits = Hits(g, source);
            Check(creeper.Zone == p.Opponent.GraveyardZone && hits.Length == 2 && hits.All(h => h.Amount == 1),
                "Haunted Creeper takes both 1-damage hits and dies");
            Check(p.Opponent.BoardZone.Count == 2 &&
                p.Opponent.BoardZone.All(m => m.AttackDamage == 1 && m.Health == 1),
                "Haunted Creeper's Deathrattle summons two 1/1 tokens after both hits");
        }

        // Lethal on the enemy hero: the first hit kills, the second hit does not register.
        {
            var g = Fight();
            var p = g.Player1;
            p.Opponent.Hero.Damage = 29;
            var source = Core2026Proof.Play(g, p, Moonbeam, p.Opponent.Hero);
            var hits = Hits(g, source);
            Check(g.State == State.COMPLETE && p.Opponent.Hero.Health == 0 && p.Opponent.Hero.Damage == 30,
                "lethal: the first hit kills a 1-health enemy hero and the second hit does not land");
            Check(hits.Length == 1 && hits[0].Amount == 1 && hits[0].VictimId == p.Opponent.Hero.Id,
                "lethal hero takes exactly one 1-damage hit");
        }

        // Target requirements: required enemy character only; normal Stealth / Elusive targeting rules.
        {
            var g = Fight();
            var p = g.Player1;
            var spell = ToHand(p, Moonbeam);
            var ally = Core2026Proof.Summon(p, "CS2_182");
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var stealth = Core2026Proof.Summon(p.Opponent, "EX1_010");
            var elusive = Core2026Proof.Summon(p.Opponent, "NEW1_023");
            Check(spell.Card.MustHaveTargetToPlay && stealth.HasStealth && elusive.Card.CantBeTargetedBySpells,
                "TID_001 requires a target; fixture Stealth and Elusive minions are active");
            var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id)
                .Select(t => t.Target?.Id ?? 0).ToArray();
            Check(targets.Contains(p.Opponent.Hero.Id) && targets.Contains(enemy.Id),
                "enemy hero and enemy minions are offered as TID_001 targets");
            Check(!targets.Contains(ally.Id) && !targets.Contains(p.Hero.Id) && !targets.Contains(stealth.Id) &&
                !targets.Contains(elusive.Id) && !targets.Contains(0),
                "friendly characters, Stealth, Elusive and a missing target are not offered");
            Check(!CanPlay(g, p, spell) && !CanPlay(g, p, spell, ally) && !CanPlay(g, p, spell, p.Hero) &&
                !CanPlay(g, p, spell, stealth) && !CanPlay(g, p, spell, elusive),
                "TID_001 cannot be played without a target or against friendly / untargetable characters");
            Check(CanPlay(g, p, spell, p.Opponent.Hero) && CanPlay(g, p, spell, enemy),
                "TID_001 is playable against the enemy hero and enemy minions");
            Check(spell.Card.PlayRequirements.Count == 2 &&
                spell.Card.PlayRequirements.TryGetValue(PlayReq.REQ_TARGET_TO_PLAY, out int needTarget) && needTarget == 0 &&
                spell.Card.PlayRequirements.TryGetValue(PlayReq.REQ_ENEMY_TARGET, out int enemyOnly) && enemyOnly == 0,
                "TID_001 play requirements are REQ_TARGET_TO_PLAY and REQ_ENEMY_TARGET only");
        }
    }

        // ---- AV_295 占领冷齿矿洞 ------------------------------------------------------------

    private static void CaptureColdtoothMineCard()
    {
        // Both Choose One branches are offered, owned by the parent, and survive clone / snapshot / transform.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            ToDeck(p, "CS2_171");
            ToDeck(p, "CS2_182");
            ToDeck(p, "CS2_200");
            ChooseOneProof.OptionsSurvive(g, p, CaptureColdtoothMine, MoreResources, MoreSupplies);
        }

        // Each branch draws the expected extreme-Cost card; minions, spells, weapons and locations all count as cards.
        var cases = new (int Branch, string[] Deck, string Expected)[]
        {
            (1, new[] { "CS2_029", "CS2_171", "CS2_106", "VAC_334", "CS2_200" }, "CS2_171"), // lowest: 1-cost minion
            (2, new[] { "CS2_029", "CS2_171", "CS2_106", "VAC_334", "CS2_200" }, "CS2_200"), // highest: 6-cost minion
            (2, new[] { "CS2_171", "CS2_106", "VAC_334", "CS2_029" }, "CS2_029"),            // highest: 4-cost spell
            (1, new[] { "CS2_029", "CS2_106", "CS2_200" }, "CS2_106"),                        // lowest: 3-cost weapon
            (2, new[] { "CS2_171", "CS2_106", "CS2_118", "CS2_200" }, "CS2_200"),            // highest: minion over weapon
            (1, new[] { "CS2_029", "VAC_334" }, "VAC_334"),                                   // lowest: 3-cost location
            (2, new[] { "CS2_171", "VAC_334" }, "VAC_334"),                                   // highest: 3-cost location
            (1, new[] { "CS2_023", "CS2_182", "CS2_200" }, "CS2_023"),                        // lowest: 3-cost spell
            (2, new[] { "CS2_171", "CS2_106", "FP1_021" }, "FP1_021"),                        // highest: 4-cost weapon
        };
        foreach (var (branch, deck, expected) in cases)
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var cards = deck.Select(id => ToDeck(p, id)).ToArray();
            var spell = ToHand(p, CaptureColdtoothMine);
            PlayBranch(g, p, spell, branch);
            Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == expected && p.HandZone.Single().Zone == p.HandZone,
                "AV_295 branch " + branch + " draws " + expected + " from [" + string.Join(",", deck) + "]");
            Check(p.DeckZone.Count == deck.Length - 1 && !p.DeckZone.Contains(p.HandZone.Single()),
                "AV_295 branch " + branch + ": the drawn physical card leaves the deck");
            Check(p.UsedMana == 2 && spell.Zone == p.GraveyardZone,
                "AV_295 branch " + branch + " costs 2 and goes to the graveyard");
            Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "AV_295 branch " + branch + " resolves without a pending choice");
        }

        // Ties among equal-Cost cards are broken uniformly with the game RNG (one RNG call, seeded outcome).
        {
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 8; seed++)
            {
                var g = Fight(seed: seed);
                var p = g.Player1;
                ClearDeck(p);
                var tied = new[] { ToDeck(p, "CS2_106"), ToDeck(p, "CS2_023"), ToDeck(p, "CS2_118") };
                Check(tied.All(c => c.Cost == 3), "lowest-Cost tie fixture: weapon, spell and minion all currently cost 3");
                ToDeck(p, "CS2_200");
                var spell = ToHand(p, CaptureColdtoothMine);
                long draws = g.Random.DrawCount;
                var oracle = g.CloneExact(history: true);
                int expectedIndex = oracle.Random.Next(tied.Length);
                PlayBranch(g, p, spell, 1);
                Check(p.HandZone.Count == 1 && p.HandZone.Single() == tied[expectedIndex],
                    "lowest-Cost tie draws the seeded tied card for seed " + seed);
                Check(g.Random.DrawCount == draws + 1, "lowest-Cost tie consumes exactly one game RNG draw for seed " + seed);
                seen.Add(expectedIndex);
            }
            Check(seen.Count > 1, "lowest-Cost ties exercise more than one RNG outcome across seeds");
        }
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var tied = new[] { ToDeck(p, "CS2_106"), ToDeck(p, "CS2_023"), ToDeck(p, "CS2_118") };
            ToDeck(p, "CS2_171"); // lower, not tied for highest
            var spell = ToHand(p, CaptureColdtoothMine);
            var oracle = g.CloneExact(history: true);
            int expectedIndex = oracle.Random.Next(tied.Length);
            PlayBranch(g, p, spell, 2);
            Check(p.HandZone.Count == 1 && p.HandZone.Single() == tied[expectedIndex],
                "highest-Cost tie draws the seeded tied card");
        }

        // A lone extreme-Cost card consumes no RNG.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var low = ToDeck(p, "CS2_171");
            ToDeck(p, "CS2_182");
            ToDeck(p, "CS2_200");
            var spell = ToHand(p, CaptureColdtoothMine);
            long draws = g.Random.DrawCount;
            PlayBranch(g, p, spell, 1);
            Check(p.HandZone.Single() == low && g.Random.DrawCount == draws,
                "a unique lowest-Cost card is drawn without consuming RNG");
        }
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            ToDeck(p, "CS2_171");
            ToDeck(p, "CS2_182");
            var high = ToDeck(p, "CS2_200");
            var spell = ToHand(p, CaptureColdtoothMine);
            long draws = g.Random.DrawCount;
            PlayBranch(g, p, spell, 2);
            Check(p.HandZone.Single() == high && g.Random.DrawCount == draws,
                "a unique highest-Cost card is drawn without consuming RNG");
        }

        // Fandral Staghelm: Choose Both draws the lowest Cost card and then the highest Cost card remaining.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var low = ToDeck(p, "CS2_171");
            var midA = ToDeck(p, "CS2_182");
            var midB = ToDeck(p, "CS2_120");
            var high = ToDeck(p, "CS2_200");
            ChooseOneProof.Both(p);
            var spell = ToHand(p, CaptureColdtoothMine);
            PlayAt(g, p, spell, null, remainingMana: 10);
            Check(p.HandZone.Count == 2 && p.HandZone[0] == low && p.HandZone[1] == high,
                "Fandral Choose Both draws the lowest then the highest remaining Cost card");
            Check(p.DeckZone.Count == 2 && p.DeckZone.Contains(midA) && p.DeckZone.Contains(midB),
                "the middle-Cost cards stay in the deck");
            Check(p.UsedMana == 2 && p.Choice == null, "AV_295 costs 2 once and resolves both branches");
        }

        // Empty deck: there is no lowest/highest-Cost card to draw. Like the engine's other specific-card draws,
        // a failed tutor selection draws nothing and causes no fatigue.
        foreach (int branch in new[] { 1, 2 })
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var spell = ToHand(p, CaptureColdtoothMine);
            int drawn = p.NumCardsDrawnThisTurn;
            PlayBranch(g, p, spell, branch);
            Check(p.HandZone.Count == 0 && p.DeckZone.IsEmpty && p.Hero.Health == 30 && p.Hero.Damage == 0 &&
                p.Hero.Fatigue == 0 && p.NumCardsDrawnThisTurn == drawn,
                "empty deck: branch " + branch + " draws nothing and takes no fatigue");
            Check(p.UsedMana == 2 && spell.Zone == p.GraveyardZone,
                "empty-deck AV_295 branch " + branch + " still costs 2 and goes to the graveyard");
        }

        // Full hand: the chosen extreme-Cost card is drawn through the normal draw path and burned.
        // Gadgetzan Auctioneer draws the top card when the spell is cast, filling the hand before the branch draws.
        {
            var g = Fight();
            var p = g.Player1;
            ClearDeck(p);
            var low = ToDeck(p, "CS2_171");   // 1
            var mid = ToDeck(p, "CS2_182");   // 4 (will be the highest remaining after Auctioneer's draw)
            var top = ToDeck(p, "CS2_200");   // 6, drawn by Auctioneer
            Core2026Proof.Summon(p, "EX1_095");
            for (int i = 0; i < 9; i++) ToHand(p, "CS2_182");
            var spell = ToHand(p, CaptureColdtoothMine);
            Check(p.HandZone.IsFull, "hand starts full before playing AV_295");
            PlayBranch(g, p, spell, 2);
            Check(p.HandZone.Count == 10 && !p.HandZone.Contains(mid) && mid.Zone == p.GraveyardZone,
                "full hand: the selected highest-Cost remaining card is drawn and burned to the graveyard");
            Check(p.HandZone.Contains(top) && top.Zone == p.HandZone,
                "Gadgetzan Auctioneer's cast-trigger draw put the top card into the hand first");
            Check(p.DeckZone.Count == 1 && p.DeckZone.Single() == low,
                "the burned card leaves the deck; the lower-Cost card stays");
            Check(g.HistoryFacts.Query.Burns().Any(b => b.CardId == mid.Id) &&
                g.HistoryFacts.Query.Burns().Count() == 1,
                "exactly one full-hand burn fact recorded for the selected physical card");
        }
    }

        // ---- VAC_428 顺水漂流 ---------------------------------------------------------------

    private static void GoWithTheFlowCard()
    {
        // Target requirements: any minion; hero targets and a missing target are not playable.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var spell = ToHand(p, GoWithTheFlow);
            Check(spell.Card.MustHaveTargetToPlay, "VAC_428 requires a target to play");
            Check(!CanPlay(g, p, spell), "VAC_428 cannot be played with no target");
            Check(!CanPlay(g, p, spell, p.Hero) && !CanPlay(g, p, spell, p.Opponent.Hero),
                "VAC_428 cannot target friendly or enemy heroes");
            var ally = Core2026Proof.Summon(p, "CS2_182");
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120");
            Check(CanPlay(g, p, spell, ally) && CanPlay(g, p, spell, enemy),
                "VAC_428 can target a friendly minion and an enemy minion");
            var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id)
                .Select(t => t.Target?.Id ?? 0).ToArray();
            Check(targets.Contains(ally.Id) && targets.Contains(enemy.Id) && !targets.Contains(0) &&
                !targets.Contains(p.Hero.Id) && !targets.Contains(p.Opponent.Hero.Id),
                "VAC_428 offers only minion targets and never a hero or no-target play");
        }

        // Enemy minion: Freeze only; no Spell Damage enchantment is applied.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
            var source = Core2026Proof.Play(g, p, GoWithTheFlow, enemy);
            Check(p.UsedMana == 1 && source.Zone == p.GraveyardZone, "VAC_428 costs 1 and resolves to the graveyard");
            Check(enemy.IsFrozen && enemy.Zone == p.Opponent.BoardZone && enemy.AttackDamage == 4 && enemy.Health == 5,
                "an enemy minion is Frozen and keeps its stats");
            Check(!HasBuff(enemy, GoWithTheFlowBuff) && enemy.SpellPower == 0 && p.CurrentSpellPower == 0 &&
                p.Opponent.CurrentSpellPower == 0,
                "an enemy target gets no Spell Damage from VAC_428");
            Check(g.HistoryFacts.Query.Damage().Count() == 0, "VAC_428 deals no damage");
            Check(p.Options().All(t => !(t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == enemy.Id)),
                "the caster's options never let them attack with the opponent's minion");

            // The frozen enemy stays frozen through its own turn and cannot attack; it thaws at the end of it.
            Core2026Proof.End(g);
            Check(g.CurrentPlayer == p.Opponent && enemy.IsFrozen && !enemy.CanAttack,
                "frozen enemy stays frozen on its controller's turn and cannot attack");
            Check(p.Opponent.Options().All(t => !(t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == enemy.Id)),
                "the frozen enemy minion has no attack option");
            Core2026Proof.End(g);
            Check(g.CurrentPlayer == p && !enemy.IsFrozen,
                "the frozen enemy thaws at the end of its controller's next turn");
        }

        // Enemy minion that already has Spell Damage: only Freeze is applied, inherent Spell Power is unchanged.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var enemyKobold = Core2026Proof.Summon(p.Opponent, "CS2_142");
            Core2026Proof.Play(g, p, GoWithTheFlow, enemyKobold);
            Check(enemyKobold.IsFrozen && enemyKobold.SpellPower == 1 && p.Opponent.CurrentSpellPower == 1 &&
                !HasBuff(enemyKobold, GoWithTheFlowBuff) && p.CurrentSpellPower == 0,
                "an enemy Spell Damage minion is only Frozen; its inherent Spell Damage is untouched");
        }

        // Freezing an already frozen enemy leaves it frozen without adding Spell Damage; it still thaws normally.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Core2026Proof.Play(g, p, GoWithTheFlow, enemy);
            Check(enemy.IsFrozen, "first VAC_428 freezes the enemy minion");
            Core2026Proof.Play(g, p, GoWithTheFlow, enemy);
            Check(enemy.IsFrozen && enemy.SpellPower == 0 && !HasBuff(enemy, GoWithTheFlowBuff),
                "re-freezing an already frozen enemy keeps it frozen and gives it no Spell Damage");
            Core2026Proof.End(g);
            Core2026Proof.End(g);
            Check(!enemy.IsFrozen && enemy.Zone == p.Opponent.BoardZone,
                "the re-frozen enemy thaws at the end of its controller's turn as usual");
        }

        // Friendly minion: Spell Damage +1 via the official VAC_428e enchantment; no Freeze.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var ally = Core2026Proof.Summon(p, "CS2_182");
            Check(p.CurrentSpellPower == 0, "no Spell Damage before the buff");
            var source = Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Check(!ally.IsFrozen && ally.Zone == p.BoardZone && ally.AttackDamage == 4 && ally.Health == 5,
                "a friendly minion is not Frozen and keeps its stats");
            Check(HasBuff(ally, GoWithTheFlowBuff) && BuffCount(ally, GoWithTheFlowBuff) == 1 &&
                ally.SpellPower == 1 && p.CurrentSpellPower == 1,
                "friendly minion receives one VAC_428e enchantment and Spell Damage +1");
            Check(p.UsedMana == 1 && source.Zone == p.GraveyardZone, "VAC_428 costs 1 and resolves to the graveyard");

            int before = p.Opponent.Hero.Health;
            Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Health == 7,
                "the +1 Spell Damage applies to a Fireball cast while the minion is alive (6+1)");
        }

        // Stacking: two casts give two VAC_428e enchantments, Spell Damage +2, and Fireball deals 6+2.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var ally = Core2026Proof.Summon(p, "CS2_182");
            Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Check(BuffCount(ally, GoWithTheFlowBuff) == 2 && ally.SpellPower == 2 && p.CurrentSpellPower == 2,
                "two VAC_428 casts stack two enchantments for Spell Damage +2");
            int before = p.Opponent.Hero.Health;
            Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Health == 8, "stacked Spell Damage +2 makes Fireball deal 8");
            var bytes = g.SaveSnapshot();
            var clone = g.CloneExact(history: true);
            var restored = Game.LoadSnapshot(bytes);
            Check(clone.Player1.CurrentSpellPower == 2 && restored.Player1.CurrentSpellPower == 2 &&
                BuffCount(clone.IdEntityDic[ally.Id], GoWithTheFlowBuff) == 2 &&
                BuffCount(restored.IdEntityDic[ally.Id], GoWithTheFlowBuff) == 2,
                "stacked Spell Damage enchantments survive clone and snapshot");
        }

        // Stacks with inherent Spell Damage: Kobold Geomancer (Spell Damage +1) + VAC_428 => +2, Fireball deals 8.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var kobold = Core2026Proof.Summon(p, "CS2_142");
            Check(kobold.SpellPower == 1 && p.CurrentSpellPower == 1, "Kobold Geomancer has inherent Spell Damage +1");
            Core2026Proof.Play(g, p, GoWithTheFlow, kobold);
            Check(kobold.SpellPower == 2 && p.CurrentSpellPower == 2 && HasBuff(kobold, GoWithTheFlowBuff),
                "VAC_428 stacks with inherent Spell Damage (+1 inherent and +1 enchantment = +2)");
            int before = p.Opponent.Hero.Health;
            Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Health == 8, "inherent + granted Spell Damage adds to Fireball (6+2)");
        }

        // Silence removes the granted Spell Damage (and its enchantment); a later spell is unscaled again.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var ally = Core2026Proof.Summon(p, "CS2_182");
            Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Check(p.CurrentSpellPower == 1 && ally.SpellPower == 1, "buff is active before Silence");
            ally.Silence();
            Check(ally.IsSilenced && ally.SpellPower == 0 && p.CurrentSpellPower == 0 && !HasBuff(ally, GoWithTheFlowBuff),
                "Silence removes VAC_428e and drops Spell Damage back to 0");
            int before = p.Opponent.Hero.Health;
            Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Health == 6, "after Silence a Fireball deals its base 6 damage again");
        }

        // Death removes the granted Spell Damage; a later spell is unscaled.
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var ally = Core2026Proof.Summon(p, "CS2_182");
            Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Check(p.CurrentSpellPower == 1, "buff is active while the minion is alive");
            Core2026Proof.Kill(g, ally);
            Check(ally.Zone == p.GraveyardZone && p.CurrentSpellPower == 0 && p.BoardZone.Count == 0,
                "when the buffed minion dies its Spell Damage no longer applies");
            int before = p.Opponent.Hero.Health;
            Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(before - p.Opponent.Hero.Health == 6, "after the buffed minion dies a Fireball deals its base 6 damage again");
        }

        // A friendly minion that is already Frozen still gets Spell Damage +1 (the friendly branch never Freezes,
        // and does not thaw it either).
        {
            var g = Fight(CardClass.MAGE);
            var p = g.Player1;
            var ally = Core2026Proof.Summon(p, "CS2_182");
            ally.IsFrozen = true;
            Core2026Proof.Play(g, p, GoWithTheFlow, ally);
            Check(ally.IsFrozen && ally.SpellPower == 1 && p.CurrentSpellPower == 1 && HasBuff(ally, GoWithTheFlowBuff),
                "friendly branch gives Spell Damage +1 even to a Frozen friendly minion and leaves its Frozen state alone");
        }
    }
}
