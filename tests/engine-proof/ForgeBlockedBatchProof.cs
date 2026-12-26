using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Last Forge gap batch (WildForgeBlockedBatch): the five remaining collectible Forge cards with real scripts, plus
/// their official forged tokens and printed support tokens/enchantments:
///   DEEP_027 暗石守卫 Gloomstone Guardian (+ DEEP_027a 碎裂形态, DEEP_027b 法力裂解, forged DEEP_027t)
///   TTN_490 萨格拉斯的信徒 Disciple of Sargeras (+ forged TTN_490t, Felblaze Imp token dbf 101511, TTN_960t4e Fel Infusion)
///   TTN_302 泰坦锻造陷阱 Titanforged Traps (+ forged TTN_302t)
///   TTN_430 造物协议 Creation Protocol (+ forged TTN_430t)
///   TTN_855t 提尔之涕 Tyr's Tears (+ forged TTN_855, TTN_855e1 Tyrful)
///
/// Expected official data is declared independently here from facts/violet-hold-2026-09.json (DBF/English text/tags)
/// and cross-checked against the pinned 37.2.0.258741 zhCN catalog. Note the official id inversion on Tyr's Tears:
/// TTN_855t (dbf 98626) is the collectible Forge base and TTN_855 (dbf 98057) is the forged token.
/// </summary>
internal static class ForgeBlockedBatchProof
{
    private const string Gloomstone = "DEEP_027";
    private const string SplinteredForm = "DEEP_027a";
    private const string ManaDisintegration = "DEEP_027b";
    private const string ForgedGloomstone = "DEEP_027t";
    private const string Disciple = "TTN_490";
    private const string ForgedDisciple = "TTN_490t";
    private const string FelblazeImpId = "TTN_960t6";
    private const string FelInfusion = "TTN_960t4e";
    private const string FelInfusionName = "Fel Fueled";
    private const string Traps = "TTN_302";
    private const string ForgedTraps = "TTN_302t";
    private const string Creation = "TTN_430";
    private const string ForgedCreation = "TTN_430t";
    private const string TyrsTears = "TTN_855t";
    private const string ForgedTyrsTears = "TTN_855";
    private const string Tyrful = "TTN_855e1";

    private const string Yeti = "CS2_182";        // 4-mana Neutral 4/5
    private const string Boulderfist = "CS2_200"; // 6-mana Neutral 6/7
    private const string WarGolem = "CS2_186";    // 7-mana Neutral 7/7
    private const string RiverCrocolisk = "CS2_120"; // 2-mana Neutral 2/3
    private const string Fireball = "CS2_029";    // 4-mana Mage Fire spell, deal 6 damage
    private const string HealingTouch = "CS2_007"; // 3-mana Druid Nature spell, restore 8 Health
    private const string ArgentProtector = "EX1_362"; // 2-mana Paladin 2/2
    private const string AldorPeacekeeper = "EX1_382"; // 3-mana Paladin 3/3
    private const string TirionFordring = "EX1_383"; // 8-mana Paladin 6/6 Taunt, Divine Shield
    private const string GuardianOfKings = "CS2_088"; // 7-mana Paladin 5/6
    private const string ProstheticHand = "DEEP_015"; // 3-mana DeathKnight/Paladin 3/1 dual-class (mask 17 = DK|Paladin)
    private const string StarvingBuzzard = "CS2_237"; // 2-mana Hunter 2/1 (another class)
    private const string Fandral = "OG_044";       // Choose Both

    private const int Titans = 1858;
    private const int WildWest = 1892;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "ForgeBlocked: " + message);

    internal static void Run()
    {
        RegistrationAndAdmission();
        GloomstoneGuardianTests();
        DiscipleOfSargerasTests();
        TitanforgedTrapsTests();
        CreationProtocolTests();
        TyrsTearsTests();
        Console.WriteLine("PASS forge-blocked-batch: 5 Forge cards + forged tokens registered/admitted (DEEP_027/DEEP_027a/b/DEEP_027t, "
            + "TTN_490/TTN_490t + Felblaze Imp + TTN_960t4e, TTN_302/TTN_302t, TTN_430/TTN_430t, TTN_855t/TTN_855 + TTN_855e1); "
            + "tag-driven Forge gating, normal vs forged behavior, declared Secret Discover pool, deck-copy Discover, class resurrection, "
            + "discard/copy/resurrect/secret edge cases, clone/snapshot/history");
    }

    // ---------------------------------------------------------------- fixtures and helpers

    private static Game NewGame(int seed = 131, CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        bool history = true, string[] p1Hand = null, string[] p2Hand = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = history, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed,
            Player1StartingHand = p1Hand, Player2StartingHand = p2Hand
        };
        var game = new Game(config);
        game.StartGame();
        if (p1Hand == null) ClearHand(game.Player1);
        if (p2Hand == null) ClearHand(game.Player2);
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            owner.BaseMana = 10;
            owner.UsedMana = 0;
            owner.TemporaryMana = 0;
        }
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray())
            player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void RefreshMana(Controller player)
    {
        player.BaseMana = 10;
        player.UsedMana = 0;
        player.TemporaryMana = 0;
    }

    private static IPlayable Hold(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) => Core2026Proof.Summon(player, cardId);

    private static void Kill(Game game, Minion minion) => Core2026Proof.Kill(game, minion);

    private static void FillHand(Controller player, int count, string cardId = Yeti)
    {
        while (player.HandZone.Count < count) Hold(player, cardId);
    }

    private static void SetDeck(Controller player, params string[] ids)
    {
        foreach (var card in player.DeckZone.ToArray()) player.SetasideZone.Add(player.DeckZone.Remove(card));
        for (int i = 0; i < ids.Length; i++)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(ids[i])), i);
    }

    private static ForgeCardTask ForgeOption(Controller player, IPlayable card) =>
        player.Options().OfType<ForgeCardTask>().FirstOrDefault(task => task.Source == card);

    private static bool Forge(Game game, IPlayable card)
    {
        var task = ForgeOption(card.Controller, card);
        return task != null && game.Process(task);
    }

    private static PlayCardTask PlayOption(Controller player, IPlayable card, ICharacter target = null) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(task =>
            task.Source?.Id == card.Id && (task.Target?.Id ?? 0) == (target?.Id ?? 0));

    private static bool Play(Game game, Controller player, IPlayable card, ICharacter target = null, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.UsedMana = 0;
        player.TemporaryMana = 0;
        var task = PlayOption(player, card, target);
        return task != null && game.Process(task);
    }

    // Play a Choose One card through the atomic branch option (1 = DEEP_027a, 2 = DEEP_027b).
    private static bool PlayBranch(Game game, Controller player, IPlayable card, int branch, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.TemporaryMana = 0;
        var task = player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.Source?.Id == card.Id && t.ChooseOne == branch && t.Target == null);
        return task != null && game.Process(task);
    }

    // Answer a suspending recipe decision (Mechagnome Guide / Pendant of Earth pattern) by the offered entity id.
    private static bool Answer(Game game, Controller player, int entityId)
    {
        var pending = game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
        var selected = pending.Options.SingleOrDefault(o => o.EntityId == entityId);
        return selected != null
            && game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { selected.OptionId }), out _);
    }

    private static Card[] OfflineCandidates(Game game, Controller player, OfflinePoolFilter filter, int sourceDbf) =>
        OfflineCardPools.Candidates(game, player.HeroClass, filter, sourceDbf, PoolDestination.Hand, controller: player).ToArray();

    private static OfflinePoolFilter SecretFilter() => OfflinePoolFilter.Discover(type: CardType.SPELL, keyword: GameTag.SECRET);

    private static Enchantment[] EnchantmentsOf(IPlayable card) =>
        card.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();

    // ------------------------------------------------------------------ Forge gating shared by all five bases

    // Every collectible Forge base: printed Forge tags, 1-Mana denial without mutation, opponent/wrong/stale denial,
    // exact 2-Mana payment, in-place transform with the same entity id/hand slot/neighbours, DECK_ACTION history +
    // Forge payment and no play, no reforge of the forged token, clone/snapshot with the forged card in hand.
    private static void ForgeGating(string label, string baseId, string tokenId, CardClass cls, int seed = 131)
    {
        var game = NewGame(seed: seed, p1: cls);
        var p = game.Player1;
        var o = game.Player2;
        var left = Hold(p, Yeti);
        var card = Hold(p, baseId);
        var right = Hold(p, Boulderfist);
        var wrong = Hold(p, "CS2_120");
        var enemyCard = Hold(o, baseId);
        p.BaseMana = 10;
        p.UsedMana = 9;
        p.TemporaryMana = 0;

        var baseCard = Cards.FromId(baseId);
        var tokenCard = Cards.FromId(tokenId);
        Check(baseCard != null && tokenCard != null && baseCard[GameTag.FORGE] == 1 && baseCard[GameTag.FORGED] == 0
            && baseCard[GameTag.DECK_ACTION_COST] == 2 && baseCard[GameTag.FORGES_INTO] == tokenCard.AssetId
            && ForgeRules.ForgedCard(card) == tokenCard && ForgeRules.ManaCost(card) == 2,
            label + ": " + baseId + " is forgeable for 2 Mana and turns into " + tokenId);
        string handBefore = string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition));
        Check(ForgeOption(p, card) == null && !ForgeCardTask.IsValid(p, card) && !game.Process(ForgeCardTask.Any(p, card))
            && p.UsedMana == 9 && card.Card.Id == baseId && card.Zone == p.HandZone && card.Card.Implemented
            && string.Join(",", p.HandZone.Select(c => c.Card.Id + "@" + c.ZonePosition)) == handBefore,
            label + ": 1 Mana: no Forge option, rejected with no payment/mutation");

        p.UsedMana = 8;
        Check(ForgeOption(p, card) != null && ForgeCardTask.IsValid(p, card) && p.RemainingMana == 2,
            label + ": exactly 2 Mana offers the Forge action");
        Check(!ForgeCardTask.IsValid(o, enemyCard) && !game.Process(ForgeCardTask.Any(o, enemyCard))
            && !game.Process(ForgeCardTask.Any(p, enemyCard)) && enemyCard.Card.Id == baseId && enemyCard.Zone == o.HandZone,
            label + ": opponent's Forge card cannot be forged by either seat");
        Check(ForgeOption(p, wrong) == null && !ForgeCardTask.IsValid(p, wrong) && !game.Process(ForgeCardTask.Any(p, wrong))
            && wrong.Card.Id == "CS2_120", label + ": a non-Forge card has no Forge option and is rejected");
        Check(ForgeOption(p, left) == null && ForgeOption(p, right) == null && !ForgeCardTask.IsValid(p, (IPlayable)null)
            && !ForgeCardTask.IsValid(null, card), label + ": ordinary neighbours and null guards are rejected");

        int id = card.Id, position = card.ZonePosition, handCount = p.HandZone.Count;
        string[] deckBefore = p.DeckZone.Select(c => c.Card.Id).ToArray();
        Check(Forge(game, card), label + ": Forge accepted with exactly 2 Mana");
        Check(p.UsedMana == 10 && p.RemainingMana == 0 && p.TotalManaSpentThisGame == 2 && p.TemporaryMana == 0,
            label + ": Forge charges exactly 2 Mana");
        Check(card.Zone == p.HandZone && card.ZonePosition == position && p.HandZone.Count == handCount
            && ReferenceEquals(p.HandZone[position], card) && ReferenceEquals(p.HandZone[0], left)
            && ReferenceEquals(p.HandZone[2], right) && left.Card.Id == Yeti && right.Card.Id == Boulderfist,
            label + ": forged card stays in the same hand slot; neighbours untouched");
        Check(card.Id == id && ReferenceEquals(game.IdEntityDic[id], card) && card.Card.Id == tokenId
            && card[GameTag.FORGED] == 1 && card[GameTag.FORGE] == 0 && card[GameTag.FORGES_INTO] == 0
            && card.Card.Implemented && p.DeckZone.Count == deckBefore.Length
            && p.DeckZone.Select(c => c.Card.Id).SequenceEqual(deckBefore),
            label + ": in-place transform to " + tokenId + " (same id, Forged=1, no deck shuffle)");
        Check(o.HandZone.Contains(enemyCard) && enemyCard.Card.Id == baseId, label + ": opponent hand untouched");

        var change = game.PowerHistory.Last.OfType<PowerHistoryChangeEntity>().LastOrDefault(c => c.Entity.Id == id);
        Check(change != null && change.CardId == tokenId && change.Entity.Tags[GameTag.FORGED] == 1
            && change.Entity.Tags[GameTag.FORGE] == 0,
            label + ": CHANGE_ENTITY on the same entity publishes " + tokenId + " and its Forge/Forged tags");
        Check(game.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.DECK_ACTION && b.Source == id)
            && !game.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.PLAY)
            && !game.HistoryFacts.Query.Plays().Any(play => play.EntityId == id),
            label + ": history is a DECK_ACTION block around the same entity, never a play");
        var action = game.HistoryFacts.Query.PlayerActions().LastOrDefault(a => a.SourceId == id);
        var payment = game.HistoryFacts.Query.Payments().LastOrDefault(x => x.EntityId == id);
        Check(action != null && action.Kind == HistoryPlayerActionKind.ForgeCard
            && payment != null && payment.ActionKind == HistoryPaymentKind.Forge && payment.Mana == 2,
            label + ": history ledger records a 2-Mana Forge payment/action");
        Check(game.HistoryFacts.EvidenceValid, label + ": history ledger evidence valid after Forge");

        Check(ForgeRules.ForgedCard(card) == null && ForgeOption(p, card) == null && !ForgeCardTask.IsValid(p, card)
            && !game.Process(ForgeCardTask.Any(p, card)) && card.Card.Id == tokenId && p.UsedMana == 10,
            label + ": forged token " + tokenId + " cannot be reforged and charges nothing");

        var stale = Hold(p, baseId);
        p.HandZone.Remove(stale);
        p.SetasideZone.Add(stale);
        p.UsedMana = 0;
        Check(!ForgeCardTask.IsValid(p, stale) && ForgeOption(p, stale) == null && !game.Process(ForgeCardTask.Any(p, stale))
            && stale.Card.Id == baseId && p.UsedMana == 0,
            label + ": a removed/stale hand card is rejected without payment");

        BlackTempleProof.VerifyCloneAndSnapshot(game, label + " with " + tokenId + " forged in hand", branch =>
        {
            var resumed = branch.Player1.HandZone[position];
            Check(resumed.Id == id && resumed.Card.Id == tokenId && resumed[GameTag.FORGED] == 1
                && resumed.ZonePosition == position,
                label + ": clone/snapshot keeps the forged definition, entity id and hand slot");
        });
    }

    // ------------------------------------------------------------------ registration, official data, pools and admission

    private static void RegistrationAndAdmission()
    {
        void MinionData(string id, int dbf, string name, CardClass cls, Rarity rarity, int cost, int atk, int hp,
            int set, bool collectible, string text, bool forge, bool forged, int into, int dac, int related)
        {
            var c = Cards.FromId(id);
            Check(c != null && c.AssetId == dbf && c.Id == id && c.Name == name && c.Type == CardType.MINION
                && c.Class == cls && c.Rarity == rarity && c.Cost == cost && c.ATK == atk && c.Health == hp
                && (int)c.Set == set && c.Collectible == collectible && c.Text == text
                && c[GameTag.FORGE] == (forge ? 1 : 0) && c[GameTag.FORGED] == (forged ? 1 : 0) && c[GameTag.FORGES_INTO] == into
                && c[GameTag.DECK_ACTION_COST] == dac
                && (related == 0 || c[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == related)
                && c.Implemented && c.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id,
                id + " registered with official DBF/name/type/class/rarity/cost/stats/set/text/Forge tags and implemented");
        }

        void SpellData(string id, int dbf, string name, CardClass cls, Rarity rarity, int cost, int set, int school,
            bool collectible, string text, bool forge, bool forged, int into, int dac, int related)
        {
            var c = Cards.FromId(id);
            Check(c != null && c.AssetId == dbf && c.Id == id && c.Name == name && c.Type == CardType.SPELL
                && c.Class == cls && c.Rarity == rarity && c.Cost == cost && c.ATK == 0 && c.Health == 0
                && (int)c.Set == set && c.Collectible == collectible && c.Text == text
                && c[GameTag.SPELL_SCHOOL] == school
                && c[GameTag.FORGE] == (forge ? 1 : 0) && c[GameTag.FORGED] == (forged ? 1 : 0) && c[GameTag.FORGES_INTO] == into
                && c[GameTag.DECK_ACTION_COST] == dac
                && (related == 0 || c[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == related)
                && c.Implemented && c.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id,
                id + " registered with official DBF/name/type/class/rarity/cost/school/set/text/Forge tags and implemented");
        }

        // ---- DEEP_027 / DEEP_027a / DEEP_027b / DEEP_027t Gloomstone Guardian ----
        MinionData(Gloomstone, 102427, "Gloomstone Guardian", CardClass.DRUID, Rarity.RARE, 4, 6, 8, WildWest, true,
            "[x]<b>Taunt</b>. <b>Choose One -</b>\nDiscard 2 cards; or Destroy\none of your Mana Crystals.\n<b>Forge:</b> Do NEITHER.",
            true, false, 102431, 2, 102431);
        MinionData(ForgedGloomstone, 102431, "Gloomstone Guardian", CardClass.DRUID, Rarity.RARE, 4, 6, 8, WildWest, false,
            "<b>Forged</b>\n<b>Taunt</b>", false, true, 0, 0, 0);
        {
            var b = Cards.FromId(Gloomstone);
            var t = Cards.FromId(ForgedGloomstone);
            Check(b.IsRace(Race.ELEMENTAL) && t.IsRace(Race.ELEMENTAL) && b.Taunt && t.Taunt && b.ChooseOne && !t.ChooseOne
                && b[GameTag.CHOOSE_ONE] == 1 && t[GameTag.CHOOSE_ONE] == 0
                && b[GameTag.MULTIPLE_CLASSES] == 258 && t[GameTag.MULTIPLE_CLASSES] == 258
                && b[(GameTag)1824] == 1 && b[GameTag.BATTLECRY] == 0
                && b.Power?.PowerTask == null && t.Power?.PowerTask == null,
                "DEEP_027/DEEP_027t: Taunt Elemental, Druid/Warlock dual-class (258), mini-set, Choose One only on the base; no script beyond the option cards");
            foreach (var (id, dbf, name, text, taskOk) in new[] {
                (SplinteredForm, 102428, "Splintered Form", "Discard 2 cards.", true),
                (ManaDisintegration, 102430, "Mana Disintegration", "Destroy one of your Mana Crystals.", true) })
            {
                SpellData(id, dbf, name, CardClass.DRUID, Rarity.INVALID, 4, WildWest, 0, false, text, false, false, 0, 0, 0);
                var o = Cards.FromId(id);
                Check(o[GameTag.MULTIPLE_CLASSES] == 258 && !o.ChooseOne && o[GameTag.CHOOSE_ONE] == 0
                    && o[GameTag.BATTLECRY] == 0 && (o.Power?.PowerTask is CustomTask) == taskOk,
                    id + ": noncollectible Druid/Warlock Choose One option spell with its own script");
            }
        }

        // ---- TTN_490 / TTN_490t Disciple of Sargeras + Felblaze Imp + TTN_960t4e ----
        MinionData(Disciple, 98394, "Disciple of Sargeras", CardClass.WARLOCK, Rarity.RARE, 4, 3, 3, Titans, true,
            "<b>Battlecry:</b> Discard a spell\nto summon two 3/2 Imps. <b>Forge:</b> Give them\n+2 Health and <b>Taunt</b>.",
            true, false, 98395, 2, 0);
        MinionData(ForgedDisciple, 98395, "Disciple of Sargeras", CardClass.WARLOCK, Rarity.RARE, 4, 3, 3, Titans, false,
            "[x]<b>Forged</b>\n<b>Battlecry:</b> Discard a spell to\nsummon two 3/2 Imps with\n+2 Health and <b>Taunt</b>.",
            false, true, 0, 0, 0);
        MinionData(FelblazeImpId, 101511, "Felblaze Imp", CardClass.WARLOCK, Rarity.INVALID, 2, 3, 2, Titans, false, "",
            false, false, 0, 0, 0);
        Check(Cards.FromId(Disciple)[GameTag.BATTLECRY] == 1 && Cards.FromId(ForgedDisciple)[GameTag.BATTLECRY] == 1
            && !Cards.FromId(Disciple).Taunt && !Cards.FromId(ForgedDisciple).Taunt
            && Cards.FromId(Disciple).Power?.PowerTask is CustomTask && Cards.FromId(ForgedDisciple).Power?.PowerTask is CustomTask
            && Cards.FromId(FelblazeImpId).IsRace(Race.DEMON)
            && Cards.FromId(FelblazeImpId).Power?.PowerTask == null,
            "TTN_490/TTN_490t: Battlecry scripts on both (the forged token itself is still a 3/3 without Taunt); Felblaze Imp is the plain 3/2 Demon token");
        {
            var e = Cards.FromId(FelInfusion);
            Check(e != null && e.AssetId == 100112 && e.Name == FelInfusionName && e.Type == CardType.ENCHANTMENT
                && e.Class == CardClass.NEUTRAL && e.Rarity == Rarity.INVALID && (int)e.Set == Titans && !e.Collectible
                && e.Text == "+2 Health and <b>Taunt</b>." && e.Implemented && e.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(100112, out string module) && module == FelInfusion
                && e.Power?.PowerTask == null && e.Power?.Enchant != null && e.Power.Trigger == null,
                "TTN_960t4e: official Neutral noncollectible +2 Health and Taunt buff actor registered");
        }

        // ---- TTN_302 / TTN_302t Titanforged Traps ----
        SpellData(Traps, 95967, "Titanforged Traps", CardClass.HUNTER, Rarity.RARE, 2, Titans, 0, true,
            "<b>Discover</b> and\ncast a <b>Secret</b>.\n<b>Forge:</b> Do it twice.", true, false, 95968, 2, 95968);
        SpellData(ForgedTraps, 95968, "Titanforged Traps", CardClass.HUNTER, Rarity.RARE, 2, Titans, 0, false,
            "<b>Forged</b>\n<b>Discover</b> and cast\ntwo <b>Secrets</b>.", false, true, 0, 0, 0);
        Check(Cards.FromId(Traps)[GameTag.DISCOVER] == 1 && Cards.FromId(Traps)[GameTag.USE_DISCOVER_VISUALS] == 1
            && !Cards.FromId(Traps).IsSecret && Cards.FromId(Traps).Power?.PowerTask is DecisionSpellTask
            && Cards.FromId(ForgedTraps)[GameTag.DISCOVER] == 1 && Cards.FromId(ForgedTraps)[GameTag.USE_DISCOVER_VISUALS] == 1
            && !Cards.FromId(ForgedTraps).IsSecret && Cards.FromId(ForgedTraps).Power?.PowerTask is DecisionSpellTask,
            "TTN_302/TTN_302t: Discover Hunter spells (neither is itself a Secret) with recipe scripts on both sides");

        // ---- TTN_430 / TTN_430t Creation Protocol ----
        SpellData(Creation, 97261, "Creation Protocol", CardClass.PRIEST, Rarity.RARE, 2, Titans, 5, true,
            "<b>Discover</b> a copy of a minion in your deck. <b>Forge:</b> Get another copy.", true, false, 97264, 2, 97264);
        SpellData(ForgedCreation, 97264, "Creation Protocol", CardClass.PRIEST, Rarity.RARE, 2, Titans, 5, false,
            "<b>Forged</b>\n<b>Discover</b> a copy of a minion in your deck.\nGet another copy of it.", false, true, 0, 0, 0);
        Check(Cards.FromId(Creation)[GameTag.DISCOVER] == 1 && Cards.FromId(Creation)[GameTag.USE_DISCOVER_VISUALS] == 1
            && Cards.FromId(Creation).Power?.PowerTask is DecisionSpellTask
            && Cards.FromId(ForgedCreation)[GameTag.DISCOVER] == 1 && Cards.FromId(ForgedCreation)[GameTag.USE_DISCOVER_VISUALS] == 1
            && Cards.FromId(ForgedCreation).Power?.PowerTask is DecisionSpellTask,
            "TTN_430/TTN_430t: Holy Discover spells with recipe scripts on both sides");

        // ---- TTN_855t (base) / TTN_855 (forged token) Tyr's Tears + TTN_855e1 ----
        SpellData(TyrsTears, 98626, "Tyr's Tears", CardClass.PALADIN, Rarity.RARE, 5, Titans, 5, true,
            "[x]Resurrect 3 different\n minions from your class.\nSet their stats to 2/2.\n<b>Forge:</b> Resurrect another.",
            true, false, 98057, 2, 98057);
        SpellData(ForgedTyrsTears, 98057, "Tyr's Tears", CardClass.PALADIN, Rarity.RARE, 5, Titans, 5, false,
            "<b>Forged</b>\nResurrect 4 different minions from your class.\nSet their stats to 2/2.", false, true, 0, 0, 0);
        Check(Cards.FromId(TyrsTears).Power?.PowerTask is CustomTask && Cards.FromId(ForgedTyrsTears).Power?.PowerTask is CustomTask
            && Cards.FromId(TyrsTears)[GameTag.DISCOVER] == 0 && Cards.FromId(ForgedTyrsTears)[GameTag.DISCOVER] == 0
            && Cards.FromId(TyrsTears).Name == Cards.FromId(ForgedTyrsTears).Name,
            "TTN_855t/TTN_855: collectible base TTN_855t (98626) -> forged TTN_855 (98057), resurrection scripts on both sides");
        {
            var e = Cards.FromId(Tyrful);
            Check(e != null && e.AssetId == 100922 && e.Name == "Tyrful" && e.Type == CardType.ENCHANTMENT
                && e.Class == CardClass.PALADIN && e.Rarity == Rarity.INVALID && (int)e.Set == Titans && !e.Collectible
                && e.Text == "2/2." && e.Implemented && e.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(100922, out string module) && module == Tyrful
                && e.Power?.PowerTask == null && e.Power?.Enchant != null && e.Power.Trigger == null,
                "TTN_855e1: official Paladin noncollectible 2/2 stat-set actor registered");
        }

        // ---- Wild admission: bases Wild-legal/playable/admitted, not Standard; every token nondeckable ----
        void Admitted(string id, bool collectible, params CardClass[] classes)
        {
            var c = Cards.FromId(id);
            Check(WildCatalog.IsPrinting(c) == collectible, id + ": collection printing flag");
            if (collectible)
            {
                Check(WildCatalog.IsConstructed(id) && LocalDecks.IsLegalWildCard(id) && LocalDecks.IsAdmittedWildCard(id)
                    && LocalDecks.IsPlayableWildCard(id) && Cards.IsFormatLegal(c, FormatType.FT_WILD)
                    && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD)
                    && classes.All(cls => CardClassRules.IsAllowedInDeck(c, cls))
                    && !classes.Contains(CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(c, CardClass.MAGE),
                    id + ": admitted to Wild constructed/playability, not Standard, class-restricted to " + string.Join("+", classes));
            }
            else
            {
                Check(!WildCatalog.IsConstructed(id) && !LocalDecks.IsAdmittedWildCard(id)
                    && !Cards.IsFormatLegal(c, FormatType.FT_WILD) && !Cards.IsFormatLegal(c, FormatType.FT_STANDARD),
                    id + ": noncollectible token/option is not deckable in Wild or Standard");
            }
        }
        Admitted(Gloomstone, true, CardClass.DRUID, CardClass.WARLOCK);
        Admitted(ForgedGloomstone, false);
        Admitted(SplinteredForm, false);
        Admitted(ManaDisintegration, false);
        Admitted(Disciple, true, CardClass.WARLOCK);
        Admitted(ForgedDisciple, false);
        Admitted(FelblazeImpId, false);
        Admitted(FelInfusion, false);
        Admitted(Traps, true, CardClass.HUNTER);
        Admitted(ForgedTraps, false);
        Admitted(Creation, true, CardClass.PRIEST);
        Admitted(ForgedCreation, false);
        Admitted(TyrsTears, true, CardClass.PALADIN);
        Admitted(ForgedTyrsTears, false);
        Admitted(Tyrful, false);

        // ---- Declared offline pools: TTN_302 / TTN_302t Discover Hunter Secrets; TTN_430 and TTN_855 draw no pool ----
        void Pool(string id, int dbf, string name, OfflinePoolFilter filter, string cls)
        {
            var decl = OfflinePoolDeclarations.Cards.SingleOrDefault(d => d.CardId == id && d.DbfId == dbf);
            Check(decl != null && decl.Pools.Count == 1 && decl.Pools[0].Name == name && decl.Pools[0].Filter == filter
                && decl.Pools[0].ClassDomain.SequenceEqual(new[] { cls }) && decl.Pools[0].Destination == PoolDestination.Hand,
                id + ": offline pool '" + name + "' declared for " + dbf + "/" + cls + " matching the recipe filter");
        }
        Pool(Traps, 95967, "discover-secret", SecretFilter(), "HUNTER");
        Pool(ForgedTraps, 95968, "discover-secret", SecretFilter(), "HUNTER");
        Check(WildForgeBlockedBatch.SecretPool() == SecretFilter(), "WildForgeBlockedBatch.SecretPool equals the declared Discover filter");
        foreach (string id in new[] { Creation, ForgedCreation, TyrsTears, ForgedTyrsTears })
            Check(!OfflinePoolDeclarations.Cards.Any(d => d.CardId == id),
                id + ": derives offers from the deck/death ledger, so declares no random offline pool");

        // The declared Hunter-Secret pool has enough implemented, collectible Secrets to offer a full Discover.
        {
            var game = NewGame(seed: 117, p1: CardClass.HUNTER);
            var candidates = OfflineCandidates(game, game.Player1, WildForgeBlockedBatch.SecretPool(), 95967);
            Check(candidates.Length >= 8 && candidates.All(c2 => c2.Type == CardType.SPELL && c2.IsSecret && !c2.IsQuest
                && c2.Class == CardClass.HUNTER && c2.Collectible),
                "declared Hunter-Secret pool offers " + candidates.Length + " distinct implemented Secrets for Discover");
        }

        // Legacy random pools never contain any batch card.
        foreach (string id in new[] { Gloomstone, ForgedGloomstone, SplinteredForm, ManaDisintegration, Disciple, ForgedDisciple,
                     FelblazeImpId, FelInfusion, Traps, ForgedTraps, Creation, ForgedCreation, TyrsTears, ForgedTyrsTears, Tyrful })
            Check(Cards.FromId(id).ExcludeFromLegacyRandomPools, id + ": excluded from legacy random pools");
    }

    // ------------------------------------------------------------------ DEEP_027 Gloomstone Guardian

    private static void GloomstoneGuardianTests()
    {
        ForgeGating("DEEP_027", Gloomstone, ForgedGloomstone, CardClass.DRUID, seed: 301);

        // Choose One options on the hand entity: the two printed option cards DEEP_027a / DEEP_027b in order.
        {
            var game = NewGame(seed: 303, p1: CardClass.DRUID);
            var p = game.Player1;
            var card = (Minion)Hold(p, Gloomstone);
            Check(card.ChooseOnePlayables != null && card.ChooseOnePlayables.Select(o => o.Card.Id).SequenceEqual(new[] { SplinteredForm, ManaDisintegration })
                && card.ChooseOnePlayables.All(o => o[GameTag.CREATOR] == card.Id && o[GameTag.PARENT_CARD] == card.Id
                    && o.Zone == p.SetasideZone && !o.Card.Collectible && o.Card.Implemented),
                "DEEP_027: hand entity exposes the two printed Choose One option cards in order (DEEP_027a, DEEP_027b)");
            var branches = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id && t.Target == null)
                .Select(t => t.ChooseOne).OrderBy(x => x).ToArray();
            Check(branches.SequenceEqual(new[] { 1, 2 }), "DEEP_027: exactly two legal play branches (1/2), no untargeted choice 0");
        }

        // Branch 1 DEEP_027a: "Discard 2 cards." Two random distinct cards from the remaining hand; 4/6/8 Taunt enters play.
        {
            var game = NewGame(seed: 305, p1: CardClass.DRUID);
            var p = game.Player1;
            var yeti = Hold(p, Yeti);
            var card = (Minion)Hold(p, Gloomstone);
            var ogre = Hold(p, Boulderfist);
            var croc = Hold(p, RiverCrocolisk);
            var extra = new[] { yeti, ogre, croc };
            Check(PlayBranch(game, p, card, 1) && p.UsedMana == 4 && p.BaseMana == 10 && p.RemainingMana == 6
                && card.Zone == p.BoardZone && card.AttackDamage == 6 && card.Health == 8 && card.HasTaunt
                && card[GameTag.TAUNT] == 1 && card.Card.Id == Gloomstone,
                "DEEP_027 branch 1: plays for 4 Mana as a 6/8 Taunt on the board");
            var discarded = extra.Where(c => c.Zone == p.GraveyardZone).ToArray();
            var kept = extra.Where(c => c.Zone == p.HandZone).ToArray();
            Check(discarded.Length == 2 && kept.Length == 1 && p.HandZone.Count == 1 && ReferenceEquals(p.HandZone[0], kept[0])
                && p.GraveyardZone.Count == 2 && p.GraveyardZone.Contains(discarded[0]) && p.GraveyardZone.Contains(discarded[1])
                && p.DiscardedEntities.Count == 2 && p.DiscardedEntities.Contains(discarded[0].Id) && p.DiscardedEntities.Contains(discarded[1].Id)
                && p.DiscardedEntities.Distinct().Count() == 2
                && discarded.Select(c => c.Id).OrderBy(x => x).SequenceEqual(p.DiscardedEntities.OrderBy(x => x))
                && p.BaseMana == 10 && p.Hero.Armor == 0,
                "DEEP_027a: discards exactly two distinct random cards from the remaining hand into the graveyard/discard ledger; the third stays in hand");
            Check(game.HistoryFacts.EvidenceValid && game.HistoryFacts.Query.Events<CardDiscardedFact>().Count() == 2,
                "DEEP_027a: history ledger records the two discards and stays valid");
        }

        // Branch 1 with only one other card / none: discards what exists, never the played card.
        {
            var game = NewGame(seed: 307, p1: CardClass.DRUID);
            var p = game.Player1;
            var card = (Minion)Hold(p, Gloomstone);
            var only = Hold(p, Yeti);
            Check(PlayBranch(game, p, card, 1) && only.Zone == p.GraveyardZone && p.HandZone.Count == 0
                && p.DiscardedEntities.SequenceEqual(new[] { only.Id }) && p.GraveyardZone.Count == 1
                && card.Zone == p.BoardZone && card.AttackDamage == 6 && card.Health == 8 && card.HasTaunt,
                "DEEP_027a with one other card: discards it; the played Guardian stays on the board");
        }
        {
            var game = NewGame(seed: 309, p1: CardClass.DRUID);
            var p = game.Player1;
            var card = (Minion)Hold(p, Gloomstone);
            Check(PlayBranch(game, p, card, 1) && p.HandZone.Count == 0 && p.GraveyardZone.Count == 0
                && p.DiscardedEntities.Count == 0 && card.Zone == p.BoardZone && card.AttackDamage == 6 && card.Health == 8,
                "DEEP_027a with an empty hand: discards nothing and still summons the 6/8 Taunt");
        }

        // Branch 2 DEEP_027b: "Destroy one of your Mana Crystals." One spent (empty) crystal is removed first: maximum
        // Mana drops by 1 while current Mana stays; no cards are discarded and the 6/8 Taunt still enters play.
        {
            var game = NewGame(seed: 311, p1: CardClass.DRUID);
            var p = game.Player1;
            var yeti = Hold(p, Yeti);
            var card = (Minion)Hold(p, Gloomstone);
            var ogre = Hold(p, Boulderfist);
            p.BaseMana = 10;
            p.UsedMana = 2;
            p.TemporaryMana = 0;
            Check(PlayBranch(game, p, card, 2) && p.BaseMana == 9 && p.UsedMana == 5 && p.RemainingMana == 4
                && card.Zone == p.BoardZone && card.AttackDamage == 6 && card.Health == 8 && card.HasTaunt
                && p.HandZone.Count == 2 && p.HandZone.Contains(yeti) && p.HandZone.Contains(ogre)
                && p.GraveyardZone.Count == 0 && p.DiscardedEntities.Count == 0,
                "DEEP_027b: pays 4 (UsedMana 2->6), then destroys one empty crystal (BaseMana 10->9, UsedMana 6->5, 4 Mana still available); no discard");
        }
        {
            var game = NewGame(seed: 313, p1: CardClass.DRUID);
            var p = game.Player1;
            var card = (Minion)Hold(p, Gloomstone);
            p.BaseMana = 4;
            p.UsedMana = 0;
            Check(PlayBranch(game, p, card, 2, mana: 4) && p.BaseMana == 3 && p.UsedMana == 3 && p.RemainingMana == 0
                && card.Zone == p.BoardZone && p.HandZone.Count == 0 && p.GraveyardZone.Count == 0,
                "DEEP_027b at 4/4 spent crystals: BaseMana 4->3, UsedMana 4->3 (clamped/empty crystal), 0 remaining Mana, no negative UsedMana");
        }

        // Forged DEEP_027t: plain 4-mana 6/8 Taunt; "Forge: Do NEITHER." No discard, no Mana Crystal destroyed, no
        // Choose One branch any more (the token is a normal minion).
        {
            var game = NewGame(seed: 317, p1: CardClass.DRUID);
            var p = game.Player1;
            var yeti = Hold(p, Yeti);
            var card = (Minion)Hold(p, Gloomstone);
            var ogre = Hold(p, Boulderfist);
            Check(Forge(game, card) && card.Card.Id == ForgedGloomstone && card.Cost == 4 && card.AttackDamage == 6
                && card.BaseHealth == 8 && card.HasTaunt && !card.ChooseOne && card.ChooseOnePlayables == null
                && p.UsedMana == 2,
                "DEEP_027 forged into DEEP_027t for 2 Mana: 4-Cost 6/8 Taunt, no Choose One branches");
            RefreshMana(p);
            var forgedOptions = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id).ToArray();
            Check(forgedOptions.Length == 1 && forgedOptions[0].Target == null && forgedOptions[0].ChooseOne == -1,
                "DEEP_027t has exactly one ordinary untargeted play option (no Choose One branches)");
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 4 && p.BaseMana == 10 && p.RemainingMana == 6
                && card.Zone == p.BoardZone && card.Card.Id == ForgedGloomstone && card.AttackDamage == 6 && card.Health == 8
                && card.HasTaunt && p.HandZone.Count == 2 && p.HandZone.Contains(yeti) && p.HandZone.Contains(ogre)
                && p.GraveyardZone.Count == 0 && p.DiscardedEntities.Count == 0,
                "forged DEEP_027t plays for 4 Mana: no cards discarded, no Mana Crystal destroyed (BaseMana stays 10), 6/8 Taunt");
        }

        // Fandral Staghelm (Choose Both): a Choose One card performs both printed options.
        {
            var game = NewGame(seed: 319, p1: CardClass.DRUID);
            var p = game.Player1;
            var fandral = Summon(p, Fandral);
            var yeti = Hold(p, Yeti);
            var card = (Minion)Hold(p, Gloomstone);
            var ogre = Hold(p, Boulderfist);
            var croc = Hold(p, RiverCrocolisk);
            var extra = new[] { yeti, ogre, croc };
            var bothOptions = p.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == card.Id && t.Target == null).ToArray();
            Check(p.ChooseBoth && bothOptions.Length >= 1 && bothOptions.All(t => t.ChooseOne == -1),
                "DEEP_027 with Fandral Staghelm: Choose Both exposes ordinary untargeted play options only (no single-branch options)");
            Check(Play(game, p, card, mana: 10) && fandral.Zone == p.BoardZone && card.Zone == p.BoardZone
                && card.Card.Id == Gloomstone && card.AttackDamage == 6 && card.Health == 8 && card.HasTaunt,
                "DEEP_027 Choose Both plays as a 6/8 Taunt beside Fandral");
            var discarded = extra.Where(c => c.Zone == p.GraveyardZone).ToArray();
            Check(discarded.Length == 2 && extra.Count(c => c.Zone == p.HandZone) == 1 && p.HandZone.Count == 1
                && p.GraveyardZone.Count == 2 && p.DiscardedEntities.Count == 2
                && p.DiscardedEntities.Contains(discarded[0].Id) && p.DiscardedEntities.Contains(discarded[1].Id),
                "DEEP_027 Choose Both applies DEEP_027a too: two random cards are discarded");
            Check(p.BaseMana == 9 && p.UsedMana == 3 && p.RemainingMana == 6,
                "DEEP_027 Choose Both applies DEEP_027b too: paying 4 then destroying one empty crystal leaves BaseMana 9, UsedMana 3, 6 Mana available");
        }
    }

    // ------------------------------------------------------------------ TTN_490 Disciple of Sargeras

    private static void DiscipleOfSargerasTests()
    {
        ForgeGating("TTN_490", Disciple, ForgedDisciple, CardClass.WARLOCK, seed: 331);

        // Base: one random spell is discarded; two plain 3/2 Felblaze Imps are summoned; the Disciple stays a 3/3 without Taunt.
        {
            var game = NewGame(seed: 333, p1: CardClass.WARLOCK);
            var p = game.Player1;
            var card = (Minion)Hold(p, Disciple);
            var fireball = Hold(p, Fireball);
            var touch = Hold(p, HealingTouch);
            var yeti = Hold(p, Yeti);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 4 && card.Zone == p.BoardZone
                && card.AttackDamage == 3 && card.Health == 3 && !card.HasTaunt && EnchantmentsOf(card).Length == 0
                && p.BoardZone.Count == 3,
                "TTN_490 base: plays for 4 Mana as a 3/3 without Taunt; board holds the Disciple and two summons");
            var imps = p.BoardZone.Where(m => m.Card.Id == FelblazeImpId).ToArray();
            Check(imps.Length == 2 && imps.All(i => i.Card.Name == "Felblaze Imp" && i.AttackDamage == 3 && i.Health == 2
                && i.BaseHealth == 2 && !i.HasTaunt && i[GameTag.TAUNT] == 0 && EnchantmentsOf(i).Length == 0
                && i.Card.Rarity == Rarity.INVALID && !i.Card.Collectible && i.IsRace(Race.DEMON)),
                "un-forged Battlecry summons two plain 3/2 Felblaze Imps (no Taunt, no buffs)");
            var discarded = new[] { fireball, touch }.Where(c => c.Zone == p.GraveyardZone).ToArray();
            var keptSpell = new[] { fireball, touch }.Single(c => c.Zone == p.HandZone);
            Check(discarded.Length == 1 && p.DiscardedEntities.SequenceEqual(new[] { discarded[0].Id })
                && p.LastCardDiscarded == discarded[0].Id && p.GraveyardZone.Contains(discarded[0])
                && p.HandZone.Count == 2 && p.HandZone.Contains(keptSpell) && p.HandZone.Contains(yeti)
                && game.HistoryFacts.Query.Events<CardDiscardedFact>().Count() == 1 && game.HistoryFacts.EvidenceValid,
                "TTN_490 discards exactly one random spell (the other spell and the minion stay in hand) and records it in the discard ledger");
        }

        // No spell in hand: nothing is discarded and no Imp is summoned (base and forged).
        foreach (bool forged in new[] { false, true })
        {
            var game = NewGame(seed: 335, p1: CardClass.WARLOCK);
            var p = game.Player1;
            var card = (Minion)Hold(p, Disciple);
            if (forged) Check(Forge(game, card), "TTN_490 forged for no-spell test");
            var yeti = Hold(p, Yeti);
            var croc = Hold(p, RiverCrocolisk);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && card.Zone == p.BoardZone && p.BoardZone.Count == 1
                && !p.BoardZone.Any(m => m.Card.Id == FelblazeImpId)
                && p.HandZone.Count == 2 && p.HandZone.Contains(yeti) && p.HandZone.Contains(croc)
                && p.GraveyardZone.Count == 0 && p.DiscardedEntities.Count == 0 && p.UsedMana == 4,
                (forged ? "forged TTN_490t" : "un-forged TTN_490") + " with no spell in hand: discards nothing, summons no Imps, hand untouched");
        }

        // Randomness + determinism: across seeds the discarded spell varies; replaying a seed repeats it.
        {
            var outcomes = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 1; seed <= 24; seed++)
            {
                string first = RunDiscipleDiscard(seed, forged: false);
                string replay = RunDiscipleDiscard(seed, forged: false);
                Check(first == replay && (first == Fireball || first == HealingTouch), "TTN_490 seed " + seed + ": deterministic discard of a spell (" + first + ")");
                outcomes.Add(first);
            }
            Check(outcomes.Count == 2, "TTN_490 random spell discard chooses either held spell across seeds: " + string.Join(",", outcomes));
        }

        // Board room: the discard still happens; Imps enter only as far as the board has room.
        {
            var game = NewGame(seed: 337, p1: CardClass.WARLOCK);
            var p = game.Player1;
            for (int i = 0; i < 6; i++) Summon(p, Yeti);
            var card = (Minion)Hold(p, Disciple);
            var fireball = Hold(p, Fireball);
            Check(Play(game, p, card, mana: 10) && card.Zone == p.BoardZone && p.BoardZone.Count == 7
                && p.BoardZone.Count(m => m.Card.Id == FelblazeImpId) == 0
                && fireball.Zone == p.GraveyardZone && p.DiscardedEntities.SequenceEqual(new[] { fireball.Id })
                && p.HandZone.Count == 0,
                "TTN_490 on a board of 6 (full after the Disciple): the spell is still discarded, no Imp can be summoned");
        }
        {
            var game = NewGame(seed: 339, p1: CardClass.WARLOCK);
            var p = game.Player1;
            for (int i = 0; i < 5; i++) Summon(p, Yeti);
            var card = (Minion)Hold(p, Disciple);
            var fireball = Hold(p, Fireball);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 7
                && p.BoardZone.Count(m => m.Card.Id == FelblazeImpId) == 1
                && p.BoardZone.Single(m => m.Card.Id == FelblazeImpId).AttackDamage == 3
                && p.BoardZone.Single(m => m.Card.Id == FelblazeImpId).Health == 2
                && fireball.Zone == p.GraveyardZone && p.DiscardedEntities.SequenceEqual(new[] { fireball.Id }),
                "TTN_490 on a board of 5: one Imp fills the seventh slot, the second cannot enter; the spell is still discarded");
        }

        // Forged TTN_490t: same discard gate, but the summoned Imps are 3/4 with Taunt via the printed TTN_960t4e actor.
        {
            var game = NewGame(seed: 341, p1: CardClass.WARLOCK);
            var p = game.Player1;
            var card = (Minion)Hold(p, Disciple);
            Check(Forge(game, card) && card.Card.Id == ForgedDisciple && card.AttackDamage == 3 && card.BaseHealth == 3
                && EnchantmentsOf(card).Length == 0 && p.UsedMana == 2,
                "TTN_490 forged into TTN_490t for 2 Mana: still a 3/3 without Taunt or enchantments");
            var fireball = Hold(p, Fireball);
            var touch = Hold(p, HealingTouch);
            var yeti = Hold(p, Yeti);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 4 && card.Zone == p.BoardZone
                && card.AttackDamage == 3 && card.Health == 3 && !card.HasTaunt && EnchantmentsOf(card).Length == 0
                && p.BoardZone.Count == 3,
                "forged TTN_490t plays for 4 Mana: the Disciple itself gains nothing; board holds it and two Imps");
            var imps = p.BoardZone.Where(m => m.Card.Id == FelblazeImpId).ToArray();
            Check(imps.Length == 2 && imps.All(i => i.AttackDamage == 3 && i.Health == 4 && i.BaseHealth == 4
                && i.HasTaunt && i[GameTag.TAUNT] == 1 && !i.Card.Taunt && i.IsRace(Race.DEMON)
                && EnchantmentsOf(i).Length == 1 && EnchantmentsOf(i)[0].Card.Id == FelInfusion
                && ReferenceEquals(EnchantmentsOf(i)[0].Target, i) && EnchantmentsOf(i)[0].Card.Implemented),
                "forged TTN_490t Battlecry: two 3/2 Felblaze Imps each enter with the printed TTN_960t4e (+2 Health and Taunt) -> 3/4 Taunt Demons");
            var discarded = new[] { fireball, touch }.Single(c => c.Zone == p.GraveyardZone);
            Check(p.DiscardedEntities.SequenceEqual(new[] { discarded.Id }) && p.HandZone.Count == 2
                && p.HandZone.Contains(yeti) && game.HistoryFacts.EvidenceValid,
                "forged TTN_490t still discards exactly one random spell and keeps the other hand cards");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_490t with two 3/4 Taunt Imps", branch =>
            {
                var copied = branch.Player1.BoardZone.Where(m => m.Card.Id == FelblazeImpId).ToArray();
                Check(copied.Length == 2 && copied.All(i => i.AttackDamage == 3 && i.Health == 4 && i.HasTaunt
                    && EnchantmentsOf(i).Any(e => e.Card.Id == FelInfusion && ReferenceEquals(e.Target, i))),
                    "clone/snapshot keeps both buffed 3/4 Taunt Imps and their TTN_960t4e actor");
            });
        }

        // Forged with no spell: no Imps, no buffs. Forged on a full board: discard only.
        {
            var game = NewGame(seed: 343, p1: CardClass.WARLOCK);
            var p = game.Player1;
            var card = (Minion)Hold(p, Disciple);
            Check(Forge(game, card), "TTN_490 forged for no-spell forged test");
            var yeti = Hold(p, Yeti);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 1 && !p.BoardZone.Any(m => m.Card.Id == FelblazeImpId)
                && p.HandZone.Count == 1 && p.HandZone.Contains(yeti) && p.DiscardedEntities.Count == 0,
                "forged TTN_490t with no spell in hand: no discard, no buffed Imps");
        }

        // Brann Bronzebeard doubles the Battlecry: with two spells in hand both are discarded and four Imps are summoned.
        {
            var game = NewGame(seed: 345, p1: CardClass.WARLOCK);
            var p = game.Player1;
            var brann = Summon(p, "LOE_077");
            var card = (Minion)Hold(p, Disciple);
            var fireball = Hold(p, Fireball);
            var touch = Hold(p, HealingTouch);
            Check(p.ExtraBattlecry, "fixture: Brann Bronzebeard enables an extra Battlecry");
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 6
                && p.BoardZone.Count(m => m.Card.Id == FelblazeImpId) == 4
                && p.BoardZone.Where(m => m.Card.Id == FelblazeImpId).All(i => i.AttackDamage == 3 && i.Health == 2 && !i.HasTaunt)
                && fireball.Zone == p.GraveyardZone && touch.Zone == p.GraveyardZone
                && p.DiscardedEntities.Count == 2 && p.DiscardedEntities.Contains(fireball.Id) && p.DiscardedEntities.Contains(touch.Id)
                && p.HandZone.Count == 0,
                "TTN_490 with Brann: the doubled Battlecry discards both held spells and summons two Imps twice (four 3/2 Imps)");
        }
    }

    private static string RunDiscipleDiscard(int seed, bool forged)
    {
        var game = NewGame(seed: seed, p1: CardClass.WARLOCK);
        var p = game.Player1;
        var card = (Minion)Hold(p, Disciple);
        if (forged) Forge(game, card);
        var fireball = Hold(p, Fireball);
        var touch = Hold(p, HealingTouch);
        RefreshMana(p);
        Check(Play(game, p, card, mana: 10), "seed " + seed + ": TTN_490 played for discard randomness");
        var discarded = new[] { fireball, touch }.Single(c => c.Zone == p.GraveyardZone);
        Check(p.BoardZone.Count(m => m.Card.Id == FelblazeImpId) == 2 && p.DiscardedEntities.SequenceEqual(new[] { discarded.Id }),
            "seed " + seed + ": one spell discarded and two Imps summoned");
        return discarded.Card.Id;
    }

    // ------------------------------------------------------------------ TTN_302 Titanforged Traps

    private static void TitanforgedTrapsTests()
    {
        ForgeGating("TTN_302", Traps, ForgedTraps, CardClass.HUNTER, seed: 351);

        var probe = NewGame(seed: 353, p1: CardClass.HUNTER);
        var candidates = OfflineCandidates(probe, probe.Player1, WildForgeBlockedBatch.SecretPool(), 95967);
        Check(candidates.Length >= 8 && candidates.All(c => c.Type == CardType.SPELL && c.IsSecret && !c.IsQuest
            && c.Collectible && c.Class == CardClass.HUNTER),
            "fixture: at least eight distinct Hunter Secrets in the declared Discover pool (" + candidates.Length + ")");

        // Base: Discover three implemented Hunter Secrets, cast the pick for free into the SecretZone.
        {
            var game = NewGame(seed: 355, p1: CardClass.HUNTER);
            var p = game.Player1;
            var card = Hold(p, Traps);
            var other = Hold(p, Yeti);
            bool played = Play(game, p, card, mana: 10);
            Check(played && p.UsedMana == 2
                && p.Choice != null && p.Choice.ChoiceType == ChoiceType.GENERAL && p.Choice.HistoryDiscoverId != 0
                && p.Choice.Choices.Count == 3,
                "TTN_302 plays for 2 Mana and opens one semantic Discover with three choices (played=" + played + ", used=" + p.UsedMana
                + ", zone=" + card.Zone?.Type + ", choice=" + (p.Choice == null ? "null" : p.Choice.Choices.Count + "/" + p.Choice.ChoiceType + "/hist=" + p.Choice.HistoryDiscoverId)
                + ", hand=" + p.HandZone.Count + ", pending=" + game.GetPendingDecisions().Count() + ")");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.Select(o => o.Card.Id).Distinct().Count() == 3
                && offers.All(o => o.Zone == p.SetasideZone && o.Card.Type == CardType.SPELL && o.Card.IsSecret && !o.Card.IsQuest
                    && o.Card.Collectible && o.Card.Class == CardClass.HUNTER && o[GameTag.CREATOR] == card.Id
                    && candidates.Any(c => c.Id == o.Card.Id))
                && p.SecretZone.Count == 0 && p.HandZone.Count == 1 && p.HandZone.Contains(other),
                "TTN_302 offers three distinct eligible Hunter Secrets from the declared pool; no Secret is in hand and none is active yet");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_302 with Discover pending");
            var chosen = offers[0];
            Check(Answer(game, p, chosen.Id), "TTN_302 Discover pick accepted");
            var secret = p.SecretZone.SingleOrDefault();
            Check(p.Choice == null && p.SecretZone.Count == 1 && secret != null
                && secret.Id == chosen.Id && secret.Card.Id == chosen.Card.Id && secret.Zone == p.SecretZone
                && secret.IsSecret && secret.Card.IsSecret && !p.HandZone.Contains(secret)
                && p.HandZone.Count == 1 && p.HandZone.Contains(other) && p.UsedMana == 2
                && game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown
                    && f.SelectedEntityIds.SequenceEqual(new[] { secret.Id }))
                && game.HistoryFacts.EvidenceValid,
                "TTN_302 casts the chosen Secret for free into the SecretZone (same entity as the offer), never into hand; semantic Discover recorded");
            Check(secret.IsExhausted, "TTN_302's Secret enters exhausted on its owner's turn (waits for the opponent's turn)");
        }

        // An already active Secret cannot be cast again (one copy of each Secret active), so it is not offered.
        {
            var game = NewGame(seed: 357, p1: CardClass.HUNTER);
            var p = game.Player1;
            var activeCard = candidates[0];
            var active = (Spell)Entity.FromCard(p, activeCard);
            p.SecretZone.Add(active);
            active.Power.Trigger?.Activate(active);
            var card = Hold(p, Traps);
            Check(Play(game, p, card, mana: 10) && p.Choice != null, "TTN_302 with an active Secret opens Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int expected = Math.Min(3, candidates.Count(c => !c.IsSameCardAs(activeCard)));
            Check(offers.Length == expected && offers.All(o => !o.Card.IsSameCardAs(activeCard))
                && offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length,
                "TTN_302 does not offer the already active Secret (" + activeCard.Id + "); " + expected + " eligible choices remain");
            Check(Answer(game, p, offers[0].Id) && p.SecretZone.Count == 2
                && p.SecretZone.Any(s => ReferenceEquals(s, active))
                && p.SecretZone.Any(s => s.Id == offers[0].Id && s.Card.Id == offers[0].Card.Id),
                "TTN_302 casts a different Secret beside the active one; the pre-existing Secret is untouched");
        }

        // Forged TTN_302t: two sequential Discover-and-cast resolutions, each casting a different Secret for free.
        {
            var game = NewGame(seed: 359, p1: CardClass.HUNTER);
            var p = game.Player1;
            var card = Hold(p, Traps);
            Check(Forge(game, card) && card.Card.Id == ForgedTraps && card.Cost == 2 && p.UsedMana == 2,
                "TTN_302 forged into TTN_302t for 2 Mana at Cost 2");
            var other = Hold(p, Yeti);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 2 && p.Choice != null && p.Choice.Choices.Count == 3
                && p.SecretZone.Count == 0,
                "forged TTN_302t plays for 2 Mana and opens the first Discover");
            var firstOffers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(firstOffers.Length == 3 && firstOffers.All(o => o.Card.IsSecret && !p.SecretZone.HasSameCard(o.Card))
                && firstOffers.Select(o => o.Card.Id).Distinct().Count() == 3,
                "forged first Discover offers three distinct non-active Hunter Secrets");
            var secretA = firstOffers[0];
            Check(Answer(game, p, secretA.Id), "forged first Discover pick accepted");
            Check(p.SecretZone.Count == 1 && p.SecretZone.Single().Id == secretA.Id
                && p.SecretZone.Single().Card.Id == secretA.Card.Id && p.Choice != null,
                "forged first pick is cast into the SecretZone and the second Discover opens immediately");
            var secondOffers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int expectedSecond = Math.Min(3, candidates.Count(c => !c.IsSameCardAs(secretA.Card)));
            Check(secondOffers.Length == expectedSecond && secondOffers.All(o => o.Zone == p.SetasideZone
                    && o.Card.IsSecret && !o.Card.IsSameCardAs(secretA.Card) && !p.SecretZone.HasSameCard(o.Card)
                    && candidates.Any(c => c.Id == o.Card.Id))
                && secondOffers.Select(o => o.Card.Id).Distinct().Count() == secondOffers.Length
                && p.Choice.HistoryDiscoverId != 0,
                "forged second Discover excludes the Secret already cast by the first pick (" + secretA.Card.Id + "); " + expectedSecond + " choices");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_302t with the second Discover pending");
            var secretB = secondOffers[0];
            Check(Answer(game, p, secretB.Id), "forged second Discover pick accepted");
            var secrets = p.SecretZone.ToArray();
            Check(p.Choice == null && p.SecretZone.Count == 2 && secrets.Any(s => s.Id == secretA.Id) && secrets.Any(s => s.Id == secretB.Id)
                && !secrets[0].Card.IsSameCardAs(secrets[1].Card) && secrets.All(s => s.Zone == p.SecretZone && s.IsSecret)
                && p.HandZone.Count == 1 && p.HandZone.Contains(other) && p.UsedMana == 2
                && p.GraveyardZone.Count(c => c.Card.IsSecret) == 0
                && game.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p.Id && f.DefinitionsKnown) == 2
                && game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown
                    && f.SelectedEntityIds.SequenceEqual(new[] { secretB.Id }))
                && game.HistoryFacts.EvidenceValid,
                "forged TTN_302t casts two distinct Secrets for free after two Discover picks; two semantic Discovers recorded; no Secret in hand");
        }

        // Full SecretZone: Discover still completes, but the free cast fizzles to the graveyard (CastSpell's failed-Secret rule).
        {
            var game = NewGame(seed: 361, p1: CardClass.HUNTER);
            var p = game.Player1;
            for (int i = 0; i < 5; i++)
            {
                var s = (Spell)Entity.FromCard(p, candidates[i]);
                p.SecretZone.Add(s);
                s.Power.Trigger?.Activate(s);
            }
            var card = Hold(p, Traps);
            Check(Play(game, p, card, mana: 10) && p.Choice != null && p.SecretZone.Count == 5,
                "TTN_302 with five active Secrets still opens the Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.Length == 3 && offers.All(o => !p.SecretZone.HasSameCard(o.Card)
                    && candidates.Skip(5).Any(c => c.Id == o.Card.Id)),
                "with a full SecretZone the Discover offers only Secrets that are not active");
            var pick = offers[0];
            Check(Answer(game, p, pick.Id) && p.Choice == null && p.SecretZone.Count == 5
                && game.IdEntityDic[pick.Id].Zone == p.GraveyardZone && !p.HandZone.Contains(game.IdEntityDic[pick.Id])
                && p.UsedMana == 2,
                "a Secret discovered with a full SecretZone fizzles into the graveyard; active Secrets and hand are untouched");
        }

        // Forged with an active Secret already in play: both Discovers exclude every active Secret; the two picks and
        // the pre-existing Secret end up as three distinct active Secrets.
        {
            var game = NewGame(seed: 363, p1: CardClass.HUNTER);
            var p = game.Player1;
            var activeCard = candidates[0];
            var active = (Spell)Entity.FromCard(p, activeCard);
            p.SecretZone.Add(active);
            active.Power.Trigger?.Activate(active);
            var card = Hold(p, Traps);
            Check(Forge(game, card), "TTN_302 forged for the active-Secret forged test");
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.Choice != null && p.SecretZone.Count == 1,
                "forged TTN_302t with a pre-existing active Secret opens the first Discover");
            var firstOffers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int expectedFirst = Math.Min(3, candidates.Count(c => !c.IsSameCardAs(activeCard)));
            Check(firstOffers.Length == expectedFirst && firstOffers.All(o => !o.Card.IsSameCardAs(activeCard))
                    && firstOffers.Select(o => o.Card.Id).Distinct().Count() == firstOffers.Length,
                "forged first Discover excludes the pre-existing active Secret (" + activeCard.Id + ")");
            var pickA = firstOffers[0];
            Check(Answer(game, p, pickA.Id) && p.Choice != null && p.SecretZone.Count == 2,
                "forged first pick is cast beside the pre-existing Secret and the second Discover opens");
            var secondOffers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            int expectedSecond = Math.Min(3, candidates.Count(c => !c.IsSameCardAs(activeCard) && !c.IsSameCardAs(pickA.Card)));
            Check(secondOffers.Length == expectedSecond
                    && secondOffers.All(o => !o.Card.IsSameCardAs(activeCard) && !o.Card.IsSameCardAs(pickA.Card))
                    && secondOffers.Select(o => o.Card.Id).Distinct().Count() == secondOffers.Length
                    && secondOffers.All(o => candidates.Any(c => c.Id == o.Card.Id)),
                "forged second Discover excludes both active Secrets (" + activeCard.Id + ", " + pickA.Card.Id + ")");
            var pickB = secondOffers[0];
            Check(Answer(game, p, pickB.Id), "forged second pick accepted in the active-Secret forged test");
            var secrets = p.SecretZone.ToArray();
            Check(p.Choice == null && p.SecretZone.Count == 3 && p.HandZone.Count == 0
                && secrets.Any(s => ReferenceEquals(s, active))
                && secrets.Any(s => s.Id == pickA.Id && s.Card.Id == pickA.Card.Id)
                && secrets.Any(s => s.Id == pickB.Id && s.Card.Id == pickB.Card.Id)
                && secrets.Select(s => s.Card.Id).Distinct().Count() == 3 && p.UsedMana == 2,
                "forged TTN_302t with an active Secret ends with three distinct active Secrets (pre-existing + two free casts)");
        }
    }

    // ------------------------------------------------------------------ TTN_430 Creation Protocol

    private static void CreationProtocolTests()
    {
        ForgeGating("TTN_430", Creation, ForgedCreation, CardClass.PRIEST, seed: 371);

        // Base: Discover a copy of a deck minion. Duplicates collapse to one offer; the original stays in the deck.
        {
            var game = NewGame(seed: 373, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Yeti, Yeti, Boulderfist, RiverCrocolisk);
            var deckBefore = p.DeckZone.ToArray();
            var card = Hold(p, Creation);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 2 && p.Choice != null
                && p.Choice.ChoiceType == ChoiceType.GENERAL && p.Choice.HistoryDiscoverId != 0
                && p.Choice.Choices.Count == 3 && p.HandZone.Count == 0,
                "TTN_430 plays for 2 Mana and opens a three-choice semantic Discover over the deck's distinct minions");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.Select(o => o.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(new[] { Yeti, Boulderfist, RiverCrocolisk }.OrderBy(x => x, StringComparer.Ordinal))
                && offers.All(o => o.Zone == p.SetasideZone && o[GameTag.CREATOR] == card.Id && o[GameTag.DISPLAYED_CREATOR] == card.Id),
                "TTN_430 offers each distinct deck minion identity once (two Yeti copies -> one Yeti offer)");
            var bounds = offers.Select(o => o[DiscoverRealRules.BoundEntity]).ToArray();
            Check(offers.All(o => o[DiscoverRealRules.BoundEntity] != 0
                    && game.IdEntityDic.TryGetValue(o[DiscoverRealRules.BoundEntity], out var real)
                    && real.Zone == p.DeckZone && real.Card.Id == o.Card.Id)
                && bounds.Distinct().Count() == 3 && bounds.All(id => deckBefore.Any(c => c.Id == id))
                && p.DeckZone.SequenceEqual(deckBefore) && p.DeckZone.Count == 4,
                "TTN_430 offers are SETASIDE proxies bound to physical deck entities; opening the Discover removes/modifies no deck card");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_430 with deck-minion Discover pending");
            var chosen = offers[0];
            int boundId = chosen[DiscoverRealRules.BoundEntity];
            Check(Answer(game, p, chosen.Id), "TTN_430 Discover pick accepted");
            var copy = p.HandZone.SingleOrDefault();
            Check(p.Choice == null && copy != null && copy.Card.Id == chosen.Card.Id && copy.Zone == p.HandZone
                && copy.Id != boundId && copy[GameTag.DISPLAYED_CREATOR] == card.Id
                && p.DeckZone.Count == 4 && p.DeckZone.SequenceEqual(deckBefore)
                && ReferenceEquals(p.DeckZone.First(c => c.Id == boundId), game.IdEntityDic[boundId])
                && game.IdEntityDic[boundId].Zone == p.DeckZone
                && p.UsedMana == 2 && p.GraveyardZone.Count(c => c.Card.Id == chosen.Card.Id) == 0,
                "TTN_430 adds one fresh copy (new entity) of the chosen minion to hand; the physical original stays in the deck at its slot");
            Check(game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id && f.DefinitionsKnown)
                && game.HistoryFacts.EvidenceValid,
                "TTN_430 records a completed semantic Discover and keeps history evidence valid");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_430 with the copied minion in hand", branch =>
            {
                var kept = branch.Player1.HandZone.Single();
                Check(kept.Card.Id == copy.Card.Id && kept.Id == copy.Id && branch.Player1.DeckZone.Count == 4,
                    "clone/snapshot keeps the hand copy and the intact four-card deck");
            });
        }

        // Duplicate-only and two-identity decks expose fewer offers.
        {
            var game = NewGame(seed: 375, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Yeti, Yeti);
            var card = Hold(p, Creation);
            Check(Play(game, p, card, mana: 10) && p.Choice != null && p.Choice.Choices.Count == 1
                && game.IdEntityDic[p.Choice.Choices[0]].Card.Id == Yeti,
                "TTN_430 with two copies of one minion offers that one identity only");
            Check(Answer(game, p, p.Choice.Choices[0]) && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Yeti
                && p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id == Yeti),
                "TTN_430 with a single distinct offer still copies it once; both physical copies stay in the deck");
        }
        {
            var game = NewGame(seed: 377, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Yeti, Yeti, Boulderfist);
            var card = Hold(p, Creation);
            Check(Play(game, p, card, mana: 10) && p.Choice != null && p.Choice.Choices.Count == 2
                && p.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(new[] { Yeti, Boulderfist }.OrderBy(x => x, StringComparer.Ordinal)),
                "TTN_430 with two distinct identities offers exactly those two choices");
            Check(Answer(game, p, p.Choice.Choices[0]) && p.HandZone.Count == 1 && p.DeckZone.Count == 3
                && p.DeckZone.Count(c => c.Card.Id == Yeti) == 2,
                "TTN_430 copies the chosen identity without consuming either deck copy");
        }

        // No minion in the deck: no Discover, no copy (base and forged).
        foreach (bool forged in new[] { false, true })
        {
            var game = NewGame(seed: 379, p1: CardClass.PRIEST);
            var p = game.Player1;
            var card = Hold(p, Creation);
            if (forged) Check(Forge(game, card), "TTN_430 forged for no-minion test");
            SetDeck(p, Fireball, HealingTouch, Fireball);
            RefreshMana(p);
            var deckIds = p.DeckZone.Select(c => c.Id).ToArray();
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 2 && p.Choice == null && p.HandZone.Count == 0
                && p.DeckZone.Select(c => c.Id).SequenceEqual(deckIds) && p.DeckZone.Count == 3
                && !game.HistoryFacts.Query.Discoveries().Any(f => f.ControllerId == p.Id)
                && game.HistoryFacts.EvidenceValid,
                (forged ? "forged TTN_430t" : "un-forged TTN_430") + " with only spells in the deck: no Discover, no copy added, deck untouched");
        }

        // Forged: same Discover, then "Get another copy of it": two copies of the same chosen card enter hand; original stays.
        {
            var game = NewGame(seed: 383, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Yeti, Boulderfist, RiverCrocolisk, WarGolem);
            var deckBefore = p.DeckZone.ToArray();
            var card = Hold(p, Creation);
            Check(Forge(game, card) && card.Card.Id == ForgedCreation && card.Cost == 2 && p.UsedMana == 2,
                "TTN_430 forged into TTN_430t for 2 Mana at Cost 2");
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 2 && p.Choice != null && p.Choice.Choices.Count == 3,
                "forged TTN_430t plays for 2 Mana and opens the same deck-minion Discover");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
            Check(offers.All(o => o.Zone == p.SetasideZone && p.DeckZone.SequenceEqual(deckBefore)),
                "forged Discover offers are bound deck proxies; the deck is untouched");
            var chosen = offers[1];
            int boundId = chosen[DiscoverRealRules.BoundEntity];
            Check(Answer(game, p, chosen.Id), "forged TTN_430t Discover pick accepted");
            var copies = p.HandZone.ToArray();
            Check(p.Choice == null && copies.Length == 2 && copies.All(c => c.Card.Id == chosen.Card.Id && c.Zone == p.HandZone
                    && c.Id != boundId) && copies[0].Id != copies[1].Id
                && p.DeckZone.Count == 4 && p.DeckZone.SequenceEqual(deckBefore) && game.IdEntityDic[boundId].Zone == p.DeckZone
                && p.UsedMana == 2 && p.GraveyardZone.Count(c => c.Card.Id == chosen.Card.Id) == 0,
                "forged TTN_430t: after one Discover, two distinct copies of the chosen card enter hand; the original stays in the four-card deck");
            Check(game.HistoryFacts.Query.Discoveries().Count(f => f.ControllerId == p.Id && f.DefinitionsKnown) == 1
                && game.HistoryFacts.EvidenceValid,
                "forged TTN_430t records exactly one Discover (the second copy is not a second Discover)");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_430t with two copies in hand", branch =>
            {
                var kept = branch.Player1.HandZone.ToArray();
                Check(kept.Length == 2 && kept.All(c => c.Card.Id == copies[0].Card.Id) && kept.Select(c => c.Id).OrderBy(x => x).SequenceEqual(copies.Select(c => c.Id).OrderBy(x => x))
                    && branch.Player1.DeckZone.Count == 4,
                    "clone/snapshot keeps both forged copies in hand and the intact deck");
            });
        }

        // Hand overflow: playing from a 10-card hand leaves room for the first copy; the forged extra copy is burned.
        {
            var game = NewGame(seed: 385, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Boulderfist);
            var card = Hold(p, Creation);
            FillHand(p, 10);
            Check(Play(game, p, card, mana: 10) && p.HandZone.Count == 9 && p.Choice != null && p.Choice.Choices.Count == 1,
                "TTN_430 base from a full hand: spell leaves hand (9 cards) and opens the single offer");
            Check(Answer(game, p, p.Choice.Choices[0]) && p.HandZone.Count == 10
                && p.HandZone.Count(c => c.Card.Id == Boulderfist) == 1
                && p.GraveyardZone.Count(c => c.Card.Id == Boulderfist) == 0 && p.DeckZone.Count == 1,
                "TTN_430 base from a full hand: the one copy fills the tenth slot; nothing is burned");
        }
        {
            var game = NewGame(seed: 387, p1: CardClass.PRIEST);
            var p = game.Player1;
            SetDeck(p, Boulderfist);
            var card = Hold(p, Creation);
            Check(Forge(game, card) && card.Card.Id == ForgedCreation && p.HandZone.Count == 1,
                "TTN_430 forged before filling the hand");
            FillHand(p, 10);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.HandZone.Count == 9 && p.Choice != null && p.Choice.Choices.Count == 1,
                "forged TTN_430t from a full hand: spell leaves hand (9 cards) and opens the single offer");
            Check(Answer(game, p, p.Choice.Choices[0]), "forged TTN_430t full-hand pick accepted");
            var inHand = p.HandZone.Where(c => c.Card.Id == Boulderfist).ToArray();
            var burned = p.GraveyardZone.Where(c => c.Card.Id == Boulderfist).ToArray();
            Check(p.HandZone.Count == 10 && inHand.Length == 1 && burned.Length == 1 && inHand[0].Id != burned[0].Id
                && burned[0].Zone == p.GraveyardZone && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == Boulderfist
                && p.UsedMana == 2,
                "forged TTN_430t from a full hand: first copy fills the tenth slot, the extra copy is burned to the graveyard; original stays in deck");
        }
    }

    // ------------------------------------------------------------------ TTN_855t Tyr's Tears

    private static readonly string[] PaladinDeaths = { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings, ProstheticHand };
    private static readonly HashSet<string> PaladinMinions = new HashSet<string>(PaladinDeaths, StringComparer.Ordinal);

    private static Game NewTyrsTearsGame(int seed, string[] deaths, string[] board = null, CardClass p1 = CardClass.PALADIN)
    {
        var game = NewGame(seed: seed, p1: p1);
        var p = game.Player1;
        if (board != null)
            foreach (var id in board) Summon(p, id);
        foreach (var id in deaths ?? Array.Empty<string>())
        {
            var minion = Summon(p, id);
            Kill(game, minion);
            // Reborn minions (Prosthetic Hand) come back once; kill the reborn body too so the fixture board is empty
            // and the identity still has exactly the recorded friendly deaths the resurrection ledger sees.
            for (int i = 0; i < 2 && p.BoardZone.FirstOrDefault(m => m.Card.Id == id) is Minion again; i++)
                Kill(game, again);
        }
        return game;
    }

    private static void TyrsTearsTests()
    {
        ForgeGating("TTN_855t", TyrsTears, ForgedTyrsTears, CardClass.PALADIN, seed: 391);

        // No friendly death: nothing is resurrected.
        {
            var game = NewTyrsTearsGame(393, Array.Empty<string>());
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 5 && card.Zone == p.GraveyardZone
                && p.BoardZone.Count == 0 && p.HandZone.Count == 0 && game.HistoryFacts.EvidenceValid,
                "TTN_855t with no friendly deaths: pays 5 Mana, resurrects nothing, no crash");
        }

        // Base: resurrects 3 different Paladin-class minions from the friendly-death ledger (including the
        // DeathKnight/Paladin multi-class card), never Neutral or another class; each becomes a 2/2 with TTN_855e1.
        {
            var deaths = new[] { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings, ProstheticHand, Yeti, StarvingBuzzard };
            var game = NewTyrsTearsGame(395, deaths);
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            var preBoard = p.BoardZone.Select(m => m.Card.Id).ToArray();
            bool played855 = Play(game, p, card, mana: 10);
            Check(played855 && p.UsedMana == 5 && p.HandZone.Count == 0 && p.BoardZone.Count == 3,
                "TTN_855t base: pays 5 Mana and resurrects exactly three different minions (played=" + played855 + ", used=" + p.UsedMana
                + ", hand=" + p.HandZone.Count + ", zone=" + card.Zone?.Type + ", board=" + p.BoardZone.Count
                + "[" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + "], deaths=" + game.HistoryFacts.Query.Deaths().Count()
                + ", friendly=" + game.HistoryFacts.Query.FriendlyDeaths(p.Id).Count()
                + ", preBoard=" + string.Join(",", preBoard) + ")");
            var revived = p.BoardZone.ToArray();
            Check(revived.All(m => PaladinMinions.Contains(m.Card.Id) && m.Zone == p.BoardZone)
                && revived.Select(m => m.Card.Id).Distinct().Count() == 3
                && !revived.Any(m => m.Card.Id == Yeti || m.Card.Id == StarvingBuzzard),
                "TTN_855t resurrects only Paladin-class minions (multi-class Paladin included), never Neutral Yeti or Hunter Buzzard: "
                + string.Join(",", revived.Select(m => m.Card.Id)));
            Check(revived.All(m => m.AttackDamage == 2 && m.Health == 2 && m.BaseHealth == 2
                    && CardClassRules.IsClassCard(m.Card, CardClass.PALADIN)
                    && EnchantmentsOf(m).SingleOrDefault(e => e.Card.Id == Tyrful) is Enchantment e && ReferenceEquals(e.Target, m)),
                "TTN_855t sets each resurrected minion's stats to 2/2 via the printed TTN_855e1 Tyrful actor");
            Check(game.HistoryFacts.EvidenceValid, "TTN_855t: history evidence valid after resurrections");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_855t with three resurrected 2/2 Paladin minions", branch =>
            {
                var copied = branch.Player1.BoardZone.ToArray();
                Check(copied.Length == 3 && copied.All(m => m.AttackDamage == 2 && m.Health == 2 && m.BaseHealth == 2
                        && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful && ReferenceEquals(e.Target, m))),
                    "clone/snapshot keeps the three 2/2 resurrected minions and their Tyrful actors");
            });
        }

        // Determinism + randomness: the same seed repeats the same ordered picks; different seeds produce different sets.
        {
            var deaths = new[] { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings, ProstheticHand };
            string Run(int seed, out string[] picked)
            {
                var g = NewTyrsTearsGame(seed, deaths);
                var player = g.Player1;
                var c = Hold(player, TyrsTears);
                Check(Play(g, player, c, mana: 10) && player.BoardZone.Count == 3,
                    "seed " + seed + ": TTN_855t resurrects three");
                picked = player.BoardZone.Select(m => m.Card.Id).ToArray();
                return string.Join(",", picked);
            }
            string firstA = Run(397, out var pickedA);
            string firstB = Run(397, out var pickedB);
            Check(firstA == firstB && pickedA.SequenceEqual(pickedB), "TTN_855t same seed repeats the same three resurrections: " + firstA);
            var sets = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 1; seed <= 24; seed++)
            {
                Run(seed, out var picked);
                Check(picked.Length == 3 && picked.Distinct().Count() == 3 && picked.All(PaladinMinions.Contains),
                    "seed " + seed + ": three distinct Paladin-class minions");
                sets.Add(string.Join(",", picked.OrderBy(x => x, StringComparer.Ordinal)));
            }
            Check(sets.Count > 1, "TTN_855t chooses its three different minions randomly without replacement across seeds (" + sets.Count + " subsets)");
        }

        // "Different": two copies of the same minion that died are one identity; fewer than three identities -> all of them.
        {
            var game = NewTyrsTearsGame(399, new[] { ArgentProtector, ArgentProtector, AldorPeacekeeper, Yeti, StarvingBuzzard });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 2,
                "TTN_855t with only two distinct Paladin identities dead resurrects exactly two minions");
            var revived = p.BoardZone.ToArray();
            Check(revived.Select(m => m.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(new[] { ArgentProtector, AldorPeacekeeper }.OrderBy(x => x, StringComparer.Ordinal))
                && revived.All(m => m.AttackDamage == 2 && m.Health == 2 && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful)),
                "two deaths of the same Argent Protector collapse to one resurrected copy; Aldor Peacekeeper is the second; both 2/2");
        }
        {
            var game = NewTyrsTearsGame(401, new[] { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 3
                && p.BoardZone.Select(m => m.Card.Id).Distinct().Count() == 3
                && p.BoardZone.All(m => PaladinMinions.Contains(m.Card.Id) && m.AttackDamage == 2 && m.Health == 2),
                "TTN_855t with four distinct identities dead picks three of them (random, without replacement), all 2/2");
        }

        // Forged TTN_855: resurrects 4 different class minions, all 2/2.
        {
            var deaths = new[] { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings, ProstheticHand, Yeti, StarvingBuzzard };
            var game = NewTyrsTearsGame(403, deaths);
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Forge(game, card) && card.Card.Id == ForgedTyrsTears && card.Cost == 5 && p.UsedMana == 2,
                "TTN_855t forged into TTN_855 for 2 Mana at Cost 5");
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.UsedMana == 5 && card.Zone == p.GraveyardZone
                && p.BoardZone.Count == 4 && p.HandZone.Count == 0,
                "forged TTN_855: pays 5 Mana and resurrects exactly four different minions");
            var revived = p.BoardZone.ToArray();
            Check(revived.All(m => PaladinMinions.Contains(m.Card.Id) && m.Zone == p.BoardZone)
                && revived.Select(m => m.Card.Id).Distinct().Count() == 4
                && !revived.Any(m => m.Card.Id == Yeti || m.Card.Id == StarvingBuzzard)
                && revived.All(m => m.AttackDamage == 2 && m.Health == 2 && m.BaseHealth == 2
                    && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful && ReferenceEquals(e.Target, m))),
                "forged TTN_855 resurrects four different Paladin-class minions and sets each to 2/2 via TTN_855e1: "
                + string.Join(",", revived.Select(m => m.Card.Id)));
            BlackTempleProof.VerifyCloneAndSnapshot(game, "forged TTN_855 with four resurrected 2/2 Paladin minions", branch =>
            {
                var copied = branch.Player1.BoardZone.ToArray();
                Check(copied.Length == 4 && copied.All(m => m.AttackDamage == 2 && m.Health == 2 && m.BaseHealth == 2
                        && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful)),
                    "clone/snapshot keeps the four forged 2/2 resurrected minions and their Tyrful actors");
            });
        }
        {
            var game = NewTyrsTearsGame(405, new[] { ArgentProtector, AldorPeacekeeper, Yeti });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Forge(game, card), "TTN_855t forged for the fewer-than-four test");
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 2
                && p.BoardZone.Select(m => m.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(new[] { ArgentProtector, AldorPeacekeeper }.OrderBy(x => x, StringComparer.Ordinal))
                && p.BoardZone.All(m => m.AttackDamage == 2 && m.Health == 2 && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful)),
                "forged TTN_855 with only two distinct Paladin identities dead resurrects both (and nothing more)");
        }

        // Board room: with five minions already in play the resurrection stops at seven; only two return, all 2/2.
        {
            var game = NewTyrsTearsGame(407, new[] { ArgentProtector, AldorPeacekeeper, TirionFordring, GuardianOfKings },
                board: new[] { Yeti, Yeti, Yeti, Yeti, Yeti });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 7
                && p.BoardZone.Count(m => m.Card.Id == Yeti) == 5
                && p.BoardZone.Count(m => PaladinMinions.Contains(m.Card.Id)) == 2,
                "TTN_855t on a board of five living minions: only two of the three resurrections fit (board reaches seven)");
            var revived = p.BoardZone.Where(m => PaladinMinions.Contains(m.Card.Id)).ToArray();
            Check(revived.All(m => m.AttackDamage == 2 && m.Health == 2 && EnchantmentsOf(m).Any(e => e.Card.Id == Tyrful))
                && revived.Select(m => m.Card.Id).Distinct().Count() == 2,
                "the two resurrected minions that fit are distinct and both 2/2 with Tyrful; the living Yetis are untouched");
        }

        // "Set their stats to 2/2": printed 6/6 Tirion with Taunt + Divine Shield returns with 2/2 while keeping its keywords.
        {
            var game = NewTyrsTearsGame(409, new[] { TirionFordring });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 1, "TTN_855t with only Tirion dead resurrects him");
            var tirion = p.BoardZone.Single();
            Check(tirion.Card.Id == TirionFordring && tirion.AttackDamage == 2 && tirion.Health == 2 && tirion.BaseHealth == 2
                && tirion.HasTaunt && tirion.HasDivineShield
                && EnchantmentsOf(tirion).Any(e => e.Card.Id == Tyrful && ReferenceEquals(e.Target, tirion)),
                "Tirion Fordring returns as a 2/2 (printed 6/6 overwritten by TTN_855e1) while keeping printed Taunt and Divine Shield");
        }

        // "From your class": only the controller's class counts. A Warrior controller gets neither Paladin minions nor
        // Neutral, and a Mage controller only its own dead class minion. (Paladin's multi-class card counts for Paladin.)
        {
            var game = NewTyrsTearsGame(411, new[] { ArgentProtector, AldorPeacekeeper, Yeti }, p1: CardClass.WARRIOR);
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            RefreshMana(p);
            Check(Play(game, p, card, mana: 10) && p.BoardZone.Count == 0,
                "TTN_855t played by a Warrior: no Paladin-class or Neutral minion is resurrected");
        }
        {
            // A Paladin-controller game where the Paladin-class multi-class minion is the only dead card still returns it.
            var game = NewTyrsTearsGame(415, new[] { ProstheticHand });
            var p = game.Player1;
            var card = Hold(p, TyrsTears);
            Check(Cards.FromId(ProstheticHand).Class == CardClass.DEATHKNIGHT
                && Cards.FromId(ProstheticHand)[GameTag.MULTIPLE_CLASSES] == 17
                && CardClassRules.IsClassCard(Cards.FromId(ProstheticHand), CardClass.PALADIN)
                && !CardClassRules.IsClassCard(Cards.FromId(ProstheticHand), CardClass.MAGE),
                "fixture: Prosthetic Hand is a DeathKnight/Paladin multi-class minion (printed class DeathKnight, mask 17)");
            Check(Play(game, p, card, mana: 10) && p.BoardZone.SingleOrDefault() is Minion hand
                && hand.Card.Id == ProstheticHand && hand.AttackDamage == 2 && hand.Health == 2
                && EnchantmentsOf(hand).Any(e => e.Card.Id == Tyrful),
                "TTN_855t resurrects the dual-class Paladin minion for a Paladin controller as a 2/2");
        }
    }
}
