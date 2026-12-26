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
/// Final Forge batch (WildForgeLastBatch): the last two collectible Forge cards, their official forged tokens and
/// printed support enchantments:
///   YOG_525 健身肌器人 Muscle-o-Tron (+ forged YOG_525t, printed hand-buff actors YOG_525e +1/+1 and YOG_525e1 +2/+2)
///   TTN_951 自然之拥 Embrace of Nature (+ forged TTN_951t; no printed enchantment exists, the forged token marks the
///     actually drawn Choose One card with the official per-entity CHOOSE_BOTH 419 tag read by Generic.UsesChooseBoth)
///
/// Expected official data is declared independently here from facts/violet-hold-2026-09.json (DBF / English text /
/// tags) and cross-checked against the pinned 37.2.0.258741 zhCN catalog: 健身肌器人 (YOG_525 / YOG_525t), 练无止境
/// (YOG_525e / YOG_525e1) and 自然之拥 (TTN_951 / TTN_951t).
/// </summary>
internal static class ForgeLastBatchProof
{
    private const string Muscle = "YOG_525";
    private const string ForgedMuscle = "YOG_525t";
    private const string Grind = "YOG_525e";
    private const string GrindBig = "YOG_525e1";
    private const string Embrace = "TTN_951";
    private const string ForgedEmbrace = "TTN_951t";

    private const string Yeti = "CS2_182";        // 4-mana Neutral 4/5
    private const string Boulderfist = "CS2_200"; // 6-mana Neutral 6/7
    private const string Croc = "CS2_120";        // 2-mana Neutral 2/3
    private const string Wisp = "CS2_231";        // 0-mana Neutral 1/1
    private const string HarvestGolem = "EX1_556";// 3-mana Neutral 2/3 Mechanical
    private const string Fireball = "CS2_029";    // 4-mana Mage Fire spell
    private const string LightsJustice = "CS2_091";// 1-mana Paladin 1/4 weapon
    private const string TidePools = "VAC_522";   // 3-mana Mage location
    private const string RenoLoneRanger = "WW_0700"; // 8-mana Neutral Hero card
    private const string Brann = "LOE_077";       // Battlecries trigger twice
    private const string Auctioneer = "EX1_095";  // Whenever you cast a spell, draw a card
    private const string Capture = "AV_295";      // 2-mana Druid spell, Choose One: draw lowest / highest Cost
    private const string CaptureOption = "AV_295a"; // noncollectible option spell, not itself a Choose One card
    private const string Wrath = "CORE_EX1_154";  // 2-mana Druid spell, Choose One: 3 damage / 1 damage + draw a card
    private const string Gloomstone = "DEEP_027"; // 4-mana Druid/Warlock 6/8 Taunt, Choose One minion (Forge base)

    private const int Titans = 1858;
    private const int MiniSetTag = 1824;

    // ---- official printed texts (English facts rows; zhCN cross-checked) ----
    private const string MuscleText = "[x]<b>Battlecry:</b> Give all minions\nin your hand +1/+1.\n<b>Forge:</b> +2/+2 instead.";
    private const string ForgedMuscleText = "[x]<b>Forged</b>\n<b>Battlecry:</b> Give all minions\nin your hand +2/+2.";
    private const string GrindText = "+1/+1.";
    private const string GrindBigText = "+2/+2.";
    private const string EmbraceText = "Draw a <b>Choose_One</b>\ncard. <b>Forge:</b> It has both effects combined.";
    private const string ForgedEmbraceText = "[x]<b>Forged</b>\n Draw a <b>Choose One</b>\ncard. It has both\n effects combined. ";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "ForgeLast: " + message);

    internal static void Run()
    {
        RegistrationAndAdmission();
        MuscleOTronTests();
        EmbraceOfNatureTests();
        Console.WriteLine("PASS forge-last-batch: YOG_525 健身肌器人 / YOG_525t Muscle-o-Tron + YOG_525e/YOG_525e1 and "
            + "TTN_951 自然之拥 / TTN_951t Embrace of Nature registered/admitted; tag-driven Forge gating, base vs forged "
            + "hand buffs (spell/weapon/location/hero/board/opponent excluded, snapshot, Brann), Choose One deck tutor "
            + "(tag filtering, no-eligible/empty-deck no draw/no fatigue, full-hand burn), forged per-card CHOOSE_BOTH "
            + "marker (persistent, single-choice preserved elsewhere, AV_295/Wrath/DEEP_027 both branches, clone/snapshot/history)");
    }

    // ---------------------------------------------------------------- fixtures and helpers

    private static Game NewGame(int seed = 131, CardClass p1 = CardClass.WARRIOR, CardClass p2 = CardClass.MAGE,
        bool history = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = history, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = seed
        };
        var game = new Game(config);
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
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

    private static void FillHand(Controller player, int count, string cardId = Yeti)
    {
        while (player.HandZone.Count < count) Hold(player, cardId);
    }

    private static void SetDeck(Controller player, params string[] ids)
    {
        foreach (var card in player.DeckZone.ToArray()) player.DeckZone.Remove(card);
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

    // Play one explicit branch (1 = a, 2 = b) of an ordinary, unmarked Choose One card.
    private static bool PlayBranch(Game game, Controller player, IPlayable card, int branch, ICharacter target = null, int mana = 10)
    {
        player.BaseMana = Math.Max(player.BaseMana, mana);
        player.UsedMana = 0;
        player.TemporaryMana = 0;
        var task = player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.Source?.Id == card.Id && t.ChooseOne == branch && (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        return task != null && game.Process(task);
    }

    // Play a card that carries the per-entity CHOOSE_BOTH tag: the controller must expose one combined play option with
    // no single-branch sub-option (ChooseOne &lt;= 0), never the two ordinary branch options.
    private static bool PlayCombined(Game game, Controller player, IPlayable card, ICharacter target = null)
    {
        RefreshMana(player);
        var options = player.Options().OfType<PlayCardTask>().Where(t =>
            t.Source?.Id == card.Id && (t.Target?.Id ?? 0) == (target?.Id ?? 0)).ToArray();
        if (options.Length == 0 || options.Any(t => t.ChooseOne > 0)) return false;
        return game.Process(options[0]);
    }

    private static int BuffCount(IPlayable card, string enchantId) =>
        card?.AppliedEnchantments?.Count(e => e.Card.Id == enchantId) ?? 0;

    // ------------------------------------------------------------------ Forge gating shared by both bases

    // Both collectible Forge bases: printed Forge tags, 1-Mana denial without mutation, opponent/wrong/stale denial,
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

        // ---- YOG_525 / YOG_525t Muscle-o-Tron + YOG_525e / YOG_525e1 ----
        MinionData(Muscle, 101112, "Muscle-o-Tron", CardClass.PALADIN, Rarity.COMMON, 3, 2, 4, Titans, true,
            MuscleText, true, false, 101113, 2, 101113);
        MinionData(ForgedMuscle, 101113, "Muscle-o-Tron", CardClass.PALADIN, Rarity.COMMON, 3, 2, 4, Titans, false,
            ForgedMuscleText, false, true, 0, 0, 0);
        {
            var b = Cards.FromId(Muscle);
            var t = Cards.FromId(ForgedMuscle);
            Check(b.IsRace(Race.MECHANICAL) && t.IsRace(Race.MECHANICAL) && b.Races.Count == 1 && t.Races.Count == 1
                && b[GameTag.BATTLECRY] == 1 && t[GameTag.BATTLECRY] == 1
                && b[GameTag.TRIGGER_VISUAL] == 0 && t[GameTag.TRIGGER_VISUAL] == 0
                && !b.Taunt && !t.Taunt && b[GameTag.DIVINE_SHIELD] == 0 && t[GameTag.DIVINE_SHIELD] == 0
                && b[GameTag.RUSH] == 0 && t[GameTag.RUSH] == 0 && b[GameTag.SPELL_SCHOOL] == 0 && t[GameTag.SPELL_SCHOOL] == 0
                && b[(GameTag)MiniSetTag] == 1 && t[(GameTag)MiniSetTag] == 0
                && !b.ChooseOne && !t.ChooseOne && b[GameTag.CHOOSE_ONE] == 0 && t[GameTag.CHOOSE_ONE] == 0
                && b.Power?.PowerTask is CustomTask && t.Power?.PowerTask is CustomTask,
                "YOG_525/YOG_525t: Paladin Mechanical Battlecry minions; base has the mini-set flag, forged token has only FORGED; scripts on both sides");
        }
        foreach (var (id, dbf, name, text, amount) in new[] {
                     (Grind, 101864, "Grind Never Stops", GrindText, 1),
                     (GrindBig, 108375, "Grind NEVER Stops", GrindBigText, 2) })
        {
            var e = Cards.FromId(id);
            Check(e != null && e.AssetId == dbf && e.Name == name && e.Type == CardType.ENCHANTMENT
                && e.Class == CardClass.NEUTRAL && e.Rarity == Rarity.INVALID && (int)e.Set == Titans && !e.Collectible
                && e.Text == text && e.Implemented && e.ExcludeFromLegacyRandomPools
                && EffectModules.ByDbfId.TryGetValue(dbf, out string module) && module == id
                && e.Power?.PowerTask == null && e.Power?.Enchant != null && e.Power.Trigger == null
                && e[GameTag.HEALTH] == 0 && e[GameTag.ATK] == 0 && e.RefTags.Count == 0,
                id + ": official Neutral TITANS noncollectible +" + amount + "/+" + amount + " hand-buff enchantment actor registered");
        }

        // ---- TTN_951 / TTN_951t Embrace of Nature ----
        SpellData(Embrace, 97649, "Embrace of Nature", CardClass.DRUID, Rarity.RARE, 2, Titans, 4, true,
            EmbraceText, true, false, 98335, 2, 98335);
        SpellData(ForgedEmbrace, 98335, "Embrace of Nature", CardClass.DRUID, Rarity.RARE, 2, Titans, 4, false,
            ForgedEmbraceText, false, true, 0, 0, 0);
        {
            var b = Cards.FromId(Embrace);
            var t = Cards.FromId(ForgedEmbrace);
            Check(!b.ChooseOne && !t.ChooseOne && b[GameTag.CHOOSE_ONE] == 0 && t[GameTag.CHOOSE_ONE] == 0
                && b.RefTags.Count == 1 && b.RefTags.TryGetValue(GameTag.CHOOSE_ONE, out int refChooseOne) && refChooseOne == 1
                && t.RefTags.Count == 0
                && b[GameTag.SPELL_SCHOOL] == 4 && t[GameTag.SPELL_SCHOOL] == 4
                && b[GameTag.MULTIPLE_CLASSES] == 0 && t[GameTag.MULTIPLE_CLASSES] == 0
                && b[GameTag.DISCOVER] == 0 && t[GameTag.DISCOVER] == 0
                && b.Power?.PowerTask is StateTaskList && t.Power?.PowerTask is StateTaskList,
                "TTN_951/TTN_951t: Druid Rare Nature Forge spell and 2-Cost forged token; only the base references Choose One in RefTags; deck-draw scripts on both sides");
            // The official catalog has no TTN_951e row: no enchantment is invented. The forged token installs the
            // official per-entity CHOOSE_BOTH (419) tag on the actually drawn card, the same marker Fandral's aura and
            // Noxious Bribe's JAIL_861e set for Generic.UsesChooseBoth.
            Check(!Cards.TryFromId("TTN_951e", out _),
                "official catalog has no TTN_951e enchantment; forged TTN_951t uses the existing per-entity CHOOSE_BOTH tag");
        }

        // ---- Wild admission: bases Wild-legal/playable/admitted, not Standard; tokens/enchantments nondeckable ----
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
                    id + ": noncollectible token/enchantment is not deckable in Wild or Standard");
            }
        }
        Admitted(Muscle, true, CardClass.PALADIN);
        Admitted(ForgedMuscle, false);
        Admitted(Grind, false);
        Admitted(GrindBig, false);
        Admitted(Embrace, true, CardClass.DRUID);
        Admitted(ForgedEmbrace, false);

        // ---- No random generation pool: TTN_951/TTN_951t draw from the actual deck; no batch card is in legacy pools ----
        foreach (string id in new[] { Muscle, ForgedMuscle, Grind, GrindBig, Embrace, ForgedEmbrace })
        {
            Check(Cards.FromId(id).ExcludeFromLegacyRandomPools, id + ": excluded from legacy random pools");
            Check(!OfflinePoolDeclarations.Cards.Any(d => d.CardId == id), id + ": draws no random offline generation pool");
        }
    }

    // ================================================================== YOG_525 健身肌器人 Muscle-o-Tron

    private static void MuscleOTronTests()
    {
        ForgeGating("YOG_525", Muscle, ForgedMuscle, CardClass.PALADIN, seed: 211);

        // Base: 3-mana 2/4, Battlecry gives only the controller's hand minions +1/+1 via YOG_525e. Spells, weapons,
        // locations, hero cards, the board and the opponent's hand are untouched; the played 2/4 itself is not buffed.
        var baseGame = NewGame(seed: 213, p1: CardClass.PALADIN);
        var p = baseGame.Player1;
        var o = baseGame.Player2;
        var yeti = (Minion)Hold(p, Yeti);
        var croc = (Minion)Hold(p, Croc);
        var harvest = (Minion)Hold(p, HarvestGolem);
        var wisp = (Minion)Hold(p, Wisp);
        var fireball = Hold(p, Fireball);
        var weapon = Hold(p, LightsJustice);
        var location = Hold(p, TidePools);
        var heroCard = Hold(p, RenoLoneRanger);
        var enemyYeti = (Minion)Hold(o, Yeti);
        var boardWisp = Summon(p, Wisp);
        var boardYeti = Summon(p, Yeti);
        var enemyBoardYeti = Summon(o, Yeti);
        var muscle = (Minion)Hold(p, Muscle);
        int buffedYetiId = yeti.Id;
        int buffedCrocId = croc.Id;
        int muscleId = muscle.Id;
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && croc.AttackDamage == 2 && croc.Health == 3
            && harvest.AttackDamage == 2 && harvest.Health == 3 && wisp.AttackDamage == 1 && wisp.Health == 1
            && fireball.Card.Type == CardType.SPELL && weapon.Card.Type == CardType.WEAPON
            && location.Card.Type == CardType.LOCATION && heroCard.Card.Type == CardType.HERO,
            "setup: hand holds minions plus a spell, weapon, location and hero card; board/opponent hand staged");
        Check(Play(baseGame, p, muscle, mana: 10) && p.UsedMana == 3 && muscle.Zone == p.BoardZone
            && muscle.Card.Id == Muscle && muscle.AttackDamage == 2 && muscle.Health == 4
            && BuffCount(muscle, Grind) == 0 && BuffCount(muscle, GrindBig) == 0,
            "un-forged YOG_525 plays for 3 Mana as a 2/4 body that is not buffed by its own Battlecry");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6 && BuffCount(yeti, Grind) == 1 && BuffCount(yeti, GrindBig) == 0,
            "base Battlecry: hand Yeti 4/5 -> 5/6 with exactly one YOG_525e +1/+1");
        Check(croc.AttackDamage == 3 && croc.Health == 4 && BuffCount(croc, Grind) == 1,
            "base Battlecry: hand River Crocolisk 2/3 -> 3/4 with one YOG_525e");
        Check(harvest.AttackDamage == 3 && harvest.Health == 4 && BuffCount(harvest, Grind) == 1,
            "base Battlecry: hand Harvest Golem 2/3 -> 3/4 with one YOG_525e");
        Check(wisp.AttackDamage == 2 && wisp.Health == 2 && BuffCount(wisp, Grind) == 1,
            "base Battlecry: hand Wisp 1/1 -> 2/2 with one YOG_525e");
        Check(BuffCount(fireball, Grind) == 0 && BuffCount(weapon, Grind) == 0 && BuffCount(location, Grind) == 0
            && BuffCount(heroCard, Grind) == 0 && fireball.Card.Cost == 4 && weapon.Card.Cost == 1
            && location.Card.Cost == 3 && heroCard.Card.Cost == 8
            && fireball.Zone == p.HandZone && weapon.Zone == p.HandZone && location.Zone == p.HandZone && heroCard.Zone == p.HandZone,
            "base Battlecry leaves hand spell, weapon, location and hero card untouched (no enchantment, costs unchanged)");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5 && BuffCount(enemyYeti, Grind) == 0,
            "base Battlecry never buffs the opponent's hand minions");
        Check(boardWisp.AttackDamage == 1 && boardWisp.Health == 1 && BuffCount(boardWisp, Grind) == 0
            && boardYeti.AttackDamage == 4 && boardYeti.Health == 5 && BuffCount(boardYeti, Grind) == 0
            && enemyBoardYeti.AttackDamage == 4 && enemyBoardYeti.Health == 5 && BuffCount(enemyBoardYeti, Grind) == 0,
            "base Battlecry never buffs board minions (friendly or enemy)");
        Check(p.HandZone.OfType<Minion>().Count(m => BuffCount(m, Grind) == 1 && BuffCount(m, GrindBig) == 0) == 4
            && p.HandZone.OfType<Minion>().All(m => BuffCount(m, Grind) == 1)
            && p.BoardZone.Sum(m => BuffCount(m, Grind)) == 0,
            "exactly the four hand minions present at resolution received one YOG_525e each; no board attachment");
        Check(baseGame.HistoryFacts.EvidenceValid && baseGame.HistoryFacts.Query.Plays().Any(play => play.EntityId == muscleId),
            "base YOG_525 Battlecry history ledger evidence valid and the play recorded");

        // Cards that enter hand AFTER resolution are not buffed: a freshly added Wisp and a card drawn from the deck.
        var addedLater = (Minion)Hold(p, Wisp);
        var lateDeckCard = Entity.FromCard(p, Cards.FromId(Croc));
        p.DeckZone.Add(lateDeckCard);
        var drawnAfter = (Minion)Generic.Draw(p, lateDeckCard);
        Check(addedLater.AttackDamage == 1 && addedLater.Health == 1 && BuffCount(addedLater, Grind) == 0
            && drawnAfter != null && drawnAfter.Zone == p.HandZone && drawnAfter.Card.Id == Croc
            && drawnAfter.AttackDamage == 2 && drawnAfter.Health == 3 && BuffCount(drawnAfter, Grind) == 0
            && p.HandZone.OfType<Minion>().Count(m => BuffCount(m, Grind) == 1) == 4,
            "cards added or drawn after the Battlecry are not buffed (snapshot at resolution)");

        // Buffs are permanent across turns. The hand is full now, so the next turn-start draw is burned, not buffed.
        Core2026Proof.End(baseGame);
        Core2026Proof.End(baseGame);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6 && croc.AttackDamage == 3 && croc.Health == 4
            && harvest.AttackDamage == 3 && harvest.Health == 4 && wisp.AttackDamage == 2 && wisp.Health == 2
            && BuffCount(yeti, Grind) == 1 && BuffCount(croc, Grind) == 1 && BuffCount(harvest, Grind) == 1 && BuffCount(wisp, Grind) == 1
            && addedLater.AttackDamage == 1 && addedLater.Health == 1 && BuffCount(addedLater, Grind) == 0
            && drawnAfter.AttackDamage == 2 && drawnAfter.Health == 3 && BuffCount(drawnAfter, Grind) == 0
            && p.HandZone.OfType<Minion>().Count(m => BuffCount(m, Grind) == 1) == 4,
            "YOG_525e hand buffs are permanent and remain on the next turn; later-arriving minions stay unbuffed");
        // The hand enchantment travels with the minion when it is played.
        var playedYeti = (Minion)baseGame.IdEntityDic[buffedYetiId];
        Core2026Proof.PlayEntity(baseGame, p, playedYeti);
        var playedCroc = (Minion)baseGame.IdEntityDic[buffedCrocId];
        Check(playedYeti.Zone == p.BoardZone && playedYeti.AttackDamage == 5 && playedYeti.Health == 6
            && BuffCount(playedYeti, Grind) == 1,
            "a YOG_525e-buffed minion enters the board with the buffed 5/6 stats and keeps its enchantment");
        BlackTempleProof.VerifyCloneAndSnapshot(baseGame, "YOG_525 base: buffed hand and played buffed Yeti", branch =>
        {
            var bp = branch.Player1;
            var card = (Minion)branch.IdEntityDic[buffedCrocId];
            Check(card.Zone == bp.HandZone && card.AttackDamage == 3 && card.Health == 4 && BuffCount(card, Grind) == 1,
                "clone/snapshot keeps the YOG_525e hand buff and stats");
            Core2026Proof.PlayEntity(branch, bp, card);
            Check(card.Zone == bp.BoardZone && card.AttackDamage == 3 && card.Health == 4 && BuffCount(card, Grind) == 1,
                "clone/snapshot: the buffed Crocolisk is played as a 3/4 with YOG_525e");
        });
        Check(playedCroc.Zone == p.BoardZone && playedCroc.AttackDamage == 3 && playedCroc.Health == 4
            && baseGame.HistoryFacts.EvidenceValid,
            "original game after clone-advance: buffed Crocolisk is a 3/4 on board; history ledger still valid");

        // Brann Bronzebeard: Battlecries trigger twice -> two separate YOG_525e attachments = +2/+2 on the base side.
        {
            var game = NewGame(seed: 217, p1: CardClass.PALADIN);
            var player = game.Player1;
            Summon(player, Brann);
            var target = (Minion)Hold(player, Yeti);
            var spell = Hold(player, Fireball);
            var card = (Minion)Hold(player, Muscle);
            Check(Play(game, player, card, mana: 10) && player.UsedMana == 3 && card.Zone == player.BoardZone
                && target.AttackDamage == 6 && target.Health == 7
                && BuffCount(target, Grind) == 2 && BuffCount(target, GrindBig) == 0
                && target.AppliedEnchantments.Where(e => e.Card.Id == Grind).Select(e => e.Id).Distinct().Count() == 2
                && BuffCount(spell, Grind) == 0 && player.BoardZone.Count == 2,
                "Brann + base YOG_525: two YOG_525e attachments give hand Yeti +2/+2 (4/5 -> 6/7); spell untouched");
        }

        // Forged: Forge costs 2 Mana and does not buff by itself; the 3-Mana YOG_525t Battlecry gives +2/+2 via YOG_525e1.
        var forgedGame = NewGame(seed: 221, p1: CardClass.PALADIN);
        p = forgedGame.Player1;
        o = forgedGame.Player2;
        yeti = (Minion)Hold(p, Yeti);
        croc = (Minion)Hold(p, Croc);
        harvest = (Minion)Hold(p, HarvestGolem);
        wisp = (Minion)Hold(p, Wisp);
        fireball = Hold(p, Fireball);
        weapon = Hold(p, LightsJustice);
        location = Hold(p, TidePools);
        heroCard = Hold(p, RenoLoneRanger);
        enemyYeti = (Minion)Hold(o, Yeti);
        boardWisp = Summon(p, Wisp);
        muscle = (Minion)Hold(p, Muscle);
        int forgedMuscleId = muscle.Id;
        Check(Forge(forgedGame, muscle) && muscle.Card.Id == ForgedMuscle && muscle.Cost == 3 && p.UsedMana == 2
            && yeti.AttackDamage == 4 && yeti.Health == 5 && BuffCount(yeti, Grind) == 0 && BuffCount(yeti, GrindBig) == 0,
            "YOG_525 forged in hand for 2 Mana into YOG_525t (still Cost 3); forging itself does not buff hand minions");
        Check(Play(forgedGame, p, muscle, mana: 10) && p.UsedMana == 3 && muscle.Zone == p.BoardZone
            && muscle.Card.Id == ForgedMuscle && muscle.AttackDamage == 2 && muscle.Health == 4,
            "forged YOG_525t plays for 3 Mana as a 2/4 after being forged");
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && BuffCount(yeti, GrindBig) == 1 && BuffCount(yeti, Grind) == 0,
            "forged Battlecry: hand Yeti 4/5 -> 6/7 with exactly one YOG_525e1 +2/+2 (no +1/+1 actor)");
        Check(croc.AttackDamage == 4 && croc.Health == 5 && BuffCount(croc, GrindBig) == 1
            && harvest.AttackDamage == 4 && harvest.Health == 5 && BuffCount(harvest, GrindBig) == 1
            && wisp.AttackDamage == 3 && wisp.Health == 3 && BuffCount(wisp, GrindBig) == 1,
            "forged Battlecry: every hand minion gets +2/+2 via one YOG_525e1");
        Check(BuffCount(fireball, GrindBig) == 0 && BuffCount(weapon, GrindBig) == 0 && BuffCount(location, GrindBig) == 0
            && BuffCount(heroCard, GrindBig) == 0 && BuffCount(enemyYeti, GrindBig) == 0
            && BuffCount(boardWisp, GrindBig) == 0 && BuffCount(muscle, GrindBig) == 0,
            "forged Battlecry leaves hand spell/weapon/location/hero, opponent hand, board and itself untouched");
        Check(p.HandZone.OfType<Minion>().All(m => BuffCount(m, GrindBig) == 1 && BuffCount(m, Grind) == 0),
            "forged YOG_525t attaches only YOG_525e1, never YOG_525e");
        Core2026Proof.End(forgedGame);
        Core2026Proof.End(forgedGame);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && croc.AttackDamage == 4 && croc.Health == 5
            && BuffCount(yeti, GrindBig) == 1 && BuffCount(croc, GrindBig) == 1,
            "forged YOG_525e1 hand buffs are permanent across turns");
        BlackTempleProof.VerifyCloneAndSnapshot(forgedGame, "forged YOG_525t: +2/+2 buffed hand and board", branch =>
        {
            var bp = branch.Player1;
            var card = (Minion)branch.IdEntityDic[forgedMuscleId];
            Check(card.Zone == bp.BoardZone && card.Card.Id == ForgedMuscle && card.AttackDamage == 2 && card.Health == 4,
                "clone/snapshot keeps the forged YOG_525t on board");
            var held = (Minion)bp.HandZone.First(m => m.Card.Id == Yeti && BuffCount(m, GrindBig) == 1);
            Check(held.AttackDamage == 6 && held.Health == 7, "clone/snapshot keeps the +2/+2 hand buffed Yeti");
        });

        // Forged + Brann: two YOG_525e1 attachments = +4/+4 (4/5 -> 8/9); spells untouched.
        {
            var game = NewGame(seed: 223, p1: CardClass.PALADIN);
            var player = game.Player1;
            Summon(player, Brann);
            var target = (Minion)Hold(player, Yeti);
            var spell = Hold(player, Fireball);
            var card = (Minion)Hold(player, Muscle);
            Check(Forge(game, card) && card.Card.Id == ForgedMuscle, "YOG_525 forged for the Brann forged test");
            Check(Play(game, player, card, mana: 10) && player.UsedMana == 3
                && target.AttackDamage == 8 && target.Health == 9
                && BuffCount(target, GrindBig) == 2 && BuffCount(target, Grind) == 0
                && target.AppliedEnchantments.Where(e => e.Card.Id == GrindBig).Select(e => e.Id).Distinct().Count() == 2
                && BuffCount(spell, GrindBig) == 0 && player.BoardZone.Count == 2,
                "Brann + forged YOG_525t: two YOG_525e1 attachments give hand Yeti +4/+4 (4/5 -> 8/9); spell untouched");
        }
    }

    // ================================================================== TTN_951 自然之拥 Embrace of Nature

    private static void EmbraceOfNatureTests()
    {
        ForgeGating("TTN_951", Embrace, ForgedEmbrace, CardClass.DRUID, seed: 311);

        // Base draw with strict Choose One filtering: two real Choose One cards (Capture AV_295 spell, Wrath CORE_EX1_154
        // spell) are eligible; a copy of TTN_951 itself (RefTags CHOOSE_ONE only), an option card AV_295a, Fireball, Wisp
        // and Yeti are not. Exactly one eligible card is drawn into hand; every non-eligible card stays in the deck.
        {
            var game = NewGame(seed: 313, p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Yeti, Fireball, Embrace, Capture, Wisp, Wrath, CaptureOption);
            var spell = Hold(p, Embrace);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == 1 && p.DeckZone.Count == 6 && p.Hero.Damage == 0,
                "base TTN_951 casts for 2 Mana and draws exactly one card from a 7-card deck");
            var drawn = p.HandZone.Single();
            Check((drawn.Card.Id == Capture || drawn.Card.Id == Wrath) && drawn.Zone == p.HandZone
                && drawn.Card.ChooseOne && drawn[GameTag.CHOOSE_ONE] == 1
                && drawn[GameTag.CHOOSE_BOTH] == 0 && !p.ChooseBoth,
                "base draw is one of the two real Choose One cards (AV_295 / CORE_EX1_154), unmarked and single-choice");
            string other = drawn.Card.Id == Capture ? Wrath : Capture;
            Check(p.DeckZone.Count(c => c.Card.Id == other) == 1, "the other eligible Choose One card stays in the deck");
            foreach (var decoy in new[] { Yeti, Fireball, Embrace, Wisp, CaptureOption })
                Check(p.DeckZone.Count(c => c.Card.Id == decoy) == 1,
                    "non-eligible deck card stays in deck: " + decoy + " (TTN_951 has only RefTags CHOOSE_ONE; option spells carry no CHOOSE_ONE tag)");
            Check(game.HistoryFacts.EvidenceValid && game.HistoryFacts.Query.Plays().Any(play => play.EntityId == spell.Id),
                "base TTN_951 draw history ledger evidence valid");
        }

        // No eligible Choose One card: copies of TTN_951 (RefTags only), AV_295a (option spell), Yeti, Fireball and Wisp
        // must not be drawn; no fatigue damage and the deck is untouched. Empty deck likewise draws nothing, no fatigue.
        foreach (bool forged in new[] { false, true })
        {
            var game = NewGame(seed: 317 + (forged ? 1 : 0), p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Yeti, Fireball, Embrace, CaptureOption, Wisp);
            var spell = Hold(p, Embrace);
            if (forged) Check(Forge(game, spell) && spell.Card.Id == ForgedEmbrace, "TTN_951 forged for the no-eligible test");
            string[] before = p.DeckZone.Select(c => c.Card.Id).ToArray();
            int handBefore = p.HandZone.Count;
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == handBefore - 1 && p.DeckZone.Count == before.Length
                && p.DeckZone.Select(c => c.Card.Id).SequenceEqual(before) && p.Hero.Damage == 0,
                (forged ? "forged TTN_951t" : "base TTN_951") + ": no card with CHOOSE_ONE in the deck -> no draw, no fatigue, deck untouched");
            Check(!game.PowerHistory.Full.OfType<PowerHistoryTagChange>().Any(e => e.Tag == GameTag.CHOOSE_BOTH && e.Value == 1),
                (forged ? "forged TTN_951t" : "base TTN_951") + ": no CHOOSE_BOTH marker is created when nothing is drawn");
        }
        foreach (bool forged in new[] { false, true })
        {
            var game = NewGame(seed: 321 + (forged ? 1 : 0), p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p);
            var spell = Hold(p, Embrace);
            if (forged) Check(Forge(game, spell), "TTN_951 forged for the empty-deck test");
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone
                && p.HandZone.Count == 0 && p.DeckZone.Count == 0 && p.Hero.Damage == 0,
                (forged ? "forged TTN_951t" : "base TTN_951") + ": empty deck -> no draw and no fatigue damage");
        }

        // Base single-choice, no-target Choose One: AV_295 drawn without forging stays two separate branches. The
        // unmarked card rejects a combined play; branch 1 draws only the lowest-Cost card, branch 2 only the highest.
        {
            var game = NewGame(seed: 323, p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Boulderfist, Wisp, Croc, Capture);
            var spell = Hold(p, Embrace);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && p.DeckZone.Count == 3, "base TTN_951 draws AV_295 from the deck");
            var drawn = p.HandZone.Single();
            Check(drawn.Card.Id == Capture && drawn.Zone == p.HandZone && drawn[GameTag.CHOOSE_BOTH] == 0 && !p.ChooseBoth,
                "base TTN_951: drawn AV_295 is unmarked (no per-card CHOOSE_BOTH, controller ChooseBoth false)");
            var options = p.Options().OfType<PlayCardTask>().Where(t => t.Source == drawn && t.Target == null).ToArray();
            Check(options.Length == 2 && options.Select(t => t.ChooseOne).OrderBy(x => x).SequenceEqual(new[] { 1, 2 }),
                "unmarked AV_295 exposes exactly two single-branch play options (1 = More Resources, 2 = More Supplies)");
            int drawnId = drawn.Id;
            Check(!game.Process(PlayCardTask.Spell(p, drawn)) && drawn.Zone == p.HandZone && p.UsedMana == 2
                && p.HandZone.Count == 1 && p.DeckZone.Count == 3 && p.HandZone[0].Card.Id == Capture,
                "unmarked Choose One card rejects a combined (chooseOne 0) play before payment");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_951 base: unmarked AV_295 in hand", branch =>
            {
                var bp = branch.Player1;
                var card = branch.IdEntityDic[drawnId];
                RefreshMana(bp);
                var task = bp.Options().OfType<PlayCardTask>().Single(t => t.Source == card && t.ChooseOne == 1 && t.Target == null);
                Check(branch.Process(task) && bp.UsedMana == 2 && card.Zone == bp.GraveyardZone
                    && bp.HandZone.Count == 1 && bp.HandZone[0].Card.Id == Wisp && bp.DeckZone.Count == 2,
                    "base AV_295 branch 1 resolves only the lowest-Cost draw (Wisp) in clone/restore/original");
            });
            Check(p.UsedMana == 2 && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Wisp
                && drawn.Zone == p.GraveyardZone && p.DeckZone.Count == 2
                && p.DeckZone.Any(c => c.Card.Id == Boulderfist) && p.DeckZone.Any(c => c.Card.Id == Croc)
                && p.Hero.Damage == 0 && game.HistoryFacts.EvidenceValid,
                "base AV_295 branch 1 draws only the lowest-Cost card (Wisp); highest-cost Boulderfist and Croc stay in deck");
        }
        {
            var game = NewGame(seed: 331, p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Boulderfist, Wisp, Croc, Capture);
            var spell = Hold(p, Embrace);
            Check(Play(game, p, spell, mana: 10) && p.DeckZone.Count == 3, "base TTN_951 draws AV_295 (branch 2 fixture)");
            var drawn = p.HandZone.Single();
            Check(PlayBranch(game, p, drawn, 2) && p.UsedMana == 2 && drawn.Zone == p.GraveyardZone
                && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Boulderfist
                && p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == Wisp) && p.DeckZone.Any(c => c.Card.Id == Croc),
                "base AV_295 branch 2 draws only the highest-Cost card (Boulderfist); no lowest-cost draw happened");
        }

        // Base single-choice, targeted Choose One: Wrath drawn without forging stays two branch options; branch 1 deals
        // only 3 damage (no draw), branch 2 deals only 1 and draws one card.
        {
            var game = NewGame(seed: 333, p1: CardClass.DRUID);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, Yeti, Wisp, Croc, Wrath);
            var enemyYeti = Summon(o, Yeti);
            var spell = Hold(p, Embrace);
            Check(Play(game, p, spell, mana: 10) && p.DeckZone.Count == 3 && p.HandZone.Count == 1,
                "base TTN_951 draws Wrath from the deck");
            var drawn = (Spell)p.HandZone.Single();
            Check(drawn.Card.Id == Wrath && drawn[GameTag.CHOOSE_BOTH] == 0 && !p.ChooseBoth,
                "base TTN_951: drawn Wrath is unmarked");
            var options = p.Options().OfType<PlayCardTask>().Where(t => t.Source == drawn && t.Target == enemyYeti).ToArray();
            Check(options.Length == 2 && options.Select(t => t.ChooseOne).OrderBy(x => x).SequenceEqual(new[] { 1, 2 }),
                "unmarked Wrath exposes two single-branch options targeting the enemy Yeti");
            Check(!game.Process(PlayCardTask.SpellTarget(p, drawn, enemyYeti)) && drawn.Zone == p.HandZone
                && p.UsedMana == 2 && enemyYeti.Damage == 0 && p.HandZone.Count == 1 && p.DeckZone.Count == 3,
                "unmarked Wrath rejects a combined (chooseOne 0) targeted play without payment or effects");
            Check(PlayBranch(game, p, drawn, 1, enemyYeti) && p.UsedMana == 2
                && enemyYeti.Damage == 3 && enemyYeti.Health == 2 && enemyYeti.Zone == o.BoardZone
                && drawn.Zone == p.GraveyardZone && p.HandZone.Count == 0 && p.DeckZone.Count == 3 && p.Hero.Damage == 0,
                "base Wrath branch 1 deals only 3 damage to the Yeti and does not draw a card");
        }
        {
            var game = NewGame(seed: 337, p1: CardClass.DRUID);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, Yeti, Wisp, Croc, Wrath);
            var enemyYeti = Summon(o, Yeti);
            var spell = Hold(p, Embrace);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 1, "base TTN_951 draws Wrath (branch 2 fixture)");
            var drawn = (Spell)p.HandZone.Single();
            Check(PlayBranch(game, p, drawn, 2, enemyYeti) && p.UsedMana == 2
                && enemyYeti.Damage == 1 && enemyYeti.Health == 4 && enemyYeti.Zone == o.BoardZone
                && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Croc
                && p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id != Croc),
                "base Wrath branch 2 deals only 1 damage and draws one card (Croc); no 3-damage branch happened");
        }

        // Forged no-target Choose One: AV_295 drawn by TTN_951t carries the native CHOOSE_BOTH marker (history TAG_CHANGE),
        // exposes one combined option, and playing it resolves BOTH draws (lowest then highest) for 2 Mana.
        {
            var game = NewGame(seed: 347, p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Boulderfist, Wisp, Croc, Capture);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell) && spell.Card.Id == ForgedEmbrace && spell.Cost == 2 && p.UsedMana == 2,
                "TTN_951 forged to TTN_951t for 2 Mana at printed Cost 2");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone,
                "forged TTN_951t casts for 2 Mana");
            var drawn = p.HandZone.Single();
            Check(drawn.Card.Id == Capture && drawn.Zone == p.HandZone && drawn.ChooseOne
                && drawn[GameTag.CHOOSE_BOTH] == 1 && !p.ChooseBoth
                && BuffCount(drawn, Grind) == 0 && BuffCount(drawn, GrindBig) == 0,
                "forged TTN_951t: drawn AV_295 carries the per-entity CHOOSE_BOTH=1 tag (controller ChooseBoth stays false)");
            var tagRow = game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .LastOrDefault(e => e.EntityId == drawn.Id && e.Tag == GameTag.CHOOSE_BOTH);
            Check(tagRow != null && tagRow.Value == 1,
                "the combined marker is published as an ordinary CHOOSE_BOTH TAG_CHANGE on the drawn card");
            var options = p.Options().OfType<PlayCardTask>().Where(t => t.Source == drawn && t.Target == null).ToArray();
            Check(options.Length == 1 && options[0].ChooseOne <= 0,
                "marked AV_295 exposes exactly one combined play option (no single-branch sub-options)");
            Check(PlayCombined(game, p, drawn) && p.UsedMana == 2 && drawn.Zone == p.GraveyardZone,
                "combined AV_295 plays for 2 Mana as one combined option");
            Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == Wisp) && p.HandZone.Any(c => c.Card.Id == Boulderfist)
                && p.HandZone.All(c => c[GameTag.CHOOSE_BOTH] == 0)
                && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == Croc && p.Hero.Damage == 0,
                "both AV_295 effects resolved: drew the lowest-Cost Wisp, then the highest-Cost Boulderfist; Croc stays in deck");
            Check(game.HistoryFacts.EvidenceValid, "history ledger evidence valid after forged combined AV_295");
        }

        // Forged targeted Choose One: CORE_EX1_154 Wrath drawn by TTN_951t gets CHOOSE_BOTH=1; the pre-existing Choose One
        // card in hand stays unmarked. Playing Wrath resolves 3 damage + (1 damage and draw a card) on the same Yeti.
        {
            var game = NewGame(seed: 349, p1: CardClass.DRUID);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, Yeti, Wisp, Croc, Wrath);
            var enemyYeti = Summon(o, Yeti);
            var heldCapture = Hold(p, Capture);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell) && spell.Card.Id == ForgedEmbrace, "TTN_951 forged for the combined Wrath test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone,
                "forged TTN_951t casts, drawing the single eligible Wrath");
            var drawn = (Spell)p.HandZone.Single(c => c.Card.Id == Wrath);
            int drawnId = drawn.Id, heldCaptureId = heldCapture.Id, enemyYetiId = enemyYeti.Id;
            Check(drawn.Zone == p.HandZone && drawn[GameTag.CHOOSE_BOTH] == 1 && drawn.Card.ChooseOne
                && heldCapture[GameTag.CHOOSE_BOTH] == 0 && !p.ChooseBoth,
                "forged TTN_951t marks only the drawn Wrath with CHOOSE_BOTH=1; the Choose One card already in hand stays unmarked");
            var heldOptions = p.Options().OfType<PlayCardTask>().Where(t => t.Source == heldCapture).ToArray();
            Check(heldOptions.Length == 2 && heldOptions.Select(t => t.ChooseOne).OrderBy(x => x).SequenceEqual(new[] { 1, 2 }),
                "the other Choose One card in hand still exposes its two single-branch options");
            var combined = p.Options().OfType<PlayCardTask>().Where(t => t.Source == drawn).ToArray();
            Check(combined.Length == 1 && combined[0].Target?.Id == enemyYeti.Id && combined[0].ChooseOne <= 0,
                "marked Wrath exposes exactly one combined option, targeting the only enemy minion");
            RefreshMana(p);
            Check(game.Process(combined[0]) && p.UsedMana == 2 && drawn.Zone == p.GraveyardZone,
                "combined Wrath plays for 2 Mana as one combined option");
            Check(enemyYeti.Damage == 4 && enemyYeti.Health == 1 && enemyYeti.Zone == o.BoardZone,
                "combined Wrath resolves both damage branches on the same Yeti: 3 + 1 = 4 damage (survives at 1 Health)");
            Check(p.HandZone.Count == 2 && p.HandZone.Contains(heldCapture) && p.HandZone.Any(c => c.Card.Id == Croc)
                && p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id != Croc) && p.Hero.Damage == 0,
                "combined Wrath also resolves the draw-a-card branch (draws Croc); held Choose One card remains in hand");
            Check(heldCapture[GameTag.CHOOSE_BOTH] == 0 && heldCapture.Zone == p.HandZone
                && heldCapture.Card.Id == Capture && p.ChooseBoth == false,
                "the combined marker never leaked to the other Choose One card or the controller");
            Check(game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                .Any(e => e.EntityId == drawnId && e.Tag == GameTag.CHOOSE_BOTH && e.Value == 1)
                && !game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
                    .Any(e => e.EntityId == heldCaptureId && e.Tag == GameTag.CHOOSE_BOTH)
                && game.HistoryFacts.EvidenceValid,
                "history publishes CHOOSE_BOTH only on the drawn card; ledger evidence valid");
        }

        // The marker persists in hand across turns and still resolves both branches on a later turn (draw branch only).
        {
            var game = NewGame(seed: 353, p1: CardClass.DRUID);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, Yeti, Wisp, Croc, Wrath);
            var enemyYeti = Summon(o, Yeti);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell), "TTN_951 forged for the persistence test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10), "forged TTN_951t draws Wrath for the persistence test");
            var drawn = (Spell)p.HandZone.Single(c => c.Card.Id == Wrath);
            int drawnId = drawn.Id;
            Check(drawn[GameTag.CHOOSE_BOTH] == 1 && drawn.Zone == p.HandZone, "Wrath is marked right after the draw");
            SetDeck(p);
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId(Yeti)), 0); // auto-drawn at the start of the controller's next turn
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            drawn = (Spell)game.IdEntityDic[drawnId];
            Check(game.CurrentPlayer == p && drawn.Zone == p.HandZone && drawn[GameTag.CHOOSE_BOTH] == 1
                && !p.ChooseBoth && p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == Yeti),
                "the per-card CHOOSE_BOTH marker persists in hand across turns (not a controller aura)");
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId(Wisp)), 0);
            RefreshMana(p);
            var option = p.Options().OfType<PlayCardTask>().Single(t => t.Source == drawn && t.Target == enemyYeti);
            Check(option.ChooseOne <= 0 && game.Process(option) && p.UsedMana == 2
                && enemyYeti.Damage == 4 && enemyYeti.Health == 1
                && p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == Wisp) && p.HandZone.Any(c => c.Card.Id == Yeti),
                "the held combined Wrath still resolves both branches (4 damage + draw Wisp) on a later turn");
        }

        // Forged Choose One minion: DEEP_027 Gloomstone Guardian drawn by TTN_951t keeps the marker into play, so its
        // Battlecry resolves BOTH printed branches: discard the two remaining hand cards AND destroy one Mana Crystal.
        {
            var game = NewGame(seed: 359, p1: CardClass.DRUID);
            var p = game.Player1;
            SetDeck(p, Gloomstone, Yeti);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell), "TTN_951 forged for the Choose One minion test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2, "forged TTN_951t draws DEEP_027 from the deck");
            var drawn = (Minion)p.HandZone.Single(c => c.Card.Id == Gloomstone);
            Check(drawn.Zone == p.HandZone && drawn.ChooseOne && drawn[GameTag.CHOOSE_BOTH] == 1 && !p.ChooseBoth,
                "forged TTN_951t marks the drawn Choose One minion DEEP_027 with CHOOSE_BOTH=1");
            var fillerA = Hold(p, Yeti);
            var fillerB = Hold(p, Boulderfist);
            RefreshMana(p);
            var options = p.Options().OfType<PlayCardTask>().Where(t => t.Source == drawn && t.Target == null).ToArray();
            Check(options.Length >= 1 && options.All(t => t.ChooseOne <= 0),
                "marked DEEP_027 offers only ordinary combined play options (no single-branch options)");
            Check(game.Process(options[0]) && drawn.Zone == p.BoardZone && drawn.Card.Id == Gloomstone
                && drawn.AttackDamage == 6 && drawn.Health == 8 && drawn.HasTaunt
                && p.BaseMana == 9 && p.UsedMana == 3 && p.RemainingMana == 6,
                "combined DEEP_027 enters as a 6/8 Taunt and destroys one spent Mana Crystal (BaseMana 10->9, UsedMana 4->3)");
            Check(p.HandZone.Count == 0 && fillerA.Zone == p.GraveyardZone && fillerB.Zone == p.GraveyardZone
                && p.DiscardedEntities.Count == 2 && p.GraveyardZone.Count == 3,
                "combined DEEP_027 also resolves the discard branch: both remaining hand cards discarded (plus the played spell in graveyard)");
            Check(game.HistoryFacts.EvidenceValid, "history ledger evidence valid after combined Choose One minion");
        }

        // Clone/snapshot/history of the forged combined marker: TTN_951t draws marked Wrath; original, clone and restored
        // snapshot all play it as one combined option for 3 + 1 damage plus a card draw.
        {
            var game = NewGame(seed: 367, p1: CardClass.DRUID);
            var p = game.Player1;
            var o = game.Player2;
            SetDeck(p, Yeti, Wisp, Croc, Wrath);
            var enemyYeti = Summon(o, Yeti);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell), "TTN_951 forged for the clone/snapshot combined test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.HandZone.Count == 1, "forged TTN_951t draws Wrath for clone/snapshot");
            var drawn = (Spell)p.HandZone.Single();
            int drawnId = drawn.Id, enemyYetiId = enemyYeti.Id;
            Check(drawn.Card.Id == Wrath && drawn[GameTag.CHOOSE_BOTH] == 1 && drawn.Zone == p.HandZone,
                "drawn Wrath is marked before clone/snapshot");
            BlackTempleProof.VerifyCloneAndSnapshot(game, "TTN_951t with combined CORE_EX1_154 in hand", branch =>
            {
                var bp = branch.Player1;
                var bo = branch.Player2;
                var card = (Spell)branch.IdEntityDic[drawnId];
                var target = (Minion)branch.IdEntityDic[enemyYetiId];
                Check(card.Zone == bp.HandZone && card[GameTag.CHOOSE_BOTH] == 1 && !bp.ChooseBoth,
                    "clone/snapshot keeps CHOOSE_BOTH on the drawn Wrath (not on the controller)");
                RefreshMana(bp);
                var task = bp.Options().OfType<PlayCardTask>().Single(t => t.Source == card && t.Target == target);
                Check(task.ChooseOne <= 0 && branch.Process(task) && bp.UsedMana == 2,
                    "clone/restore/original can play the marked Wrath as one combined option");
                Check(target.Damage == 4 && target.Health == 1 && target.Zone == bo.BoardZone
                    && card.Zone == bp.GraveyardZone, "clone/restore/original: both Wrath damage branches resolve (4 damage)");
                Check(bp.HandZone.Count == 1 && bp.HandZone[0].Card.Id == Croc && bp.DeckZone.Count == 2,
                    "clone/restore/original: combined Wrath also draws one card (Croc)");
            });
            Check(enemyYeti.Damage == 4 && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Croc
                && game.HistoryFacts.EvidenceValid,
                "original game after clone/snapshot advance: combined Wrath resolved and ledger evidence valid");
        }

        // Bounded choice edge cases around the actual draw: a 10-card hand where Auctioneer's cast trigger fills the
        // freed slot first burns the drawn Choose One card (no marker on the burned entity); with a 9-card hand the
        // Choose One card enters as the 10th card and the forged marker applies; no card/other hand card gets marked.
        foreach (bool forged in new[] { false, true })
        {
            var game = NewGame(seed: 373 + (forged ? 1 : 0), p1: CardClass.DRUID);
            var p = game.Player1;
            Summon(p, Auctioneer);
            SetDeck(p, Capture, Wisp, Yeti); // order: Capture (below), Wisp, Yeti top -> Auctioneer draws Yeti
            var spell = Hold(p, Embrace);
            if (forged) Check(Forge(game, spell), "TTN_951 forged for the full-hand burn test");
            FillHand(p, 10); // 9 Yetis + the spell
            Check(p.HandZone.Count == 10 && p.HandZone.Contains(spell), "full-hand setup: spell + 9 other cards");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && spell.Zone == p.GraveyardZone,
                (forged ? "forged TTN_951t" : "base TTN_951") + ": plays from a full 10-card hand");
            Check(p.HandZone.Count == 10 && p.HandZone.Any(c => c.Card.Id == Yeti) && p.HandZone.All(c => c.Card.Id != Capture),
                (forged ? "forged" : "base") + ": Auctioneer's draw filled the freed slot; the tutored Choose One card was burned");
            var burned = p.GraveyardZone.SingleOrDefault(c => c.Card.Id == Capture);
            Check(burned != null && burned.Zone == p.GraveyardZone && burned[GameTag.CHOOSE_BOTH] == 0
                && p.HandZone.All(c => c[GameTag.CHOOSE_BOTH] == 0) && !p.ChooseBoth,
                (forged ? "forged" : "base") + ": the burned Choose One card receives no CHOOSE_BOTH marker (and no hand card is marked)");
            Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == Wisp && p.Hero.Damage == 0
                && game.HistoryFacts.Query.Burns().Any(b => b.CardId == burned.Id),
                (forged ? "forged" : "base") + ": both cards left the deck, the burn is recorded and no fatigue damage was taken");
        }
        {
            var game = NewGame(seed: 379, p1: CardClass.DRUID);
            var p = game.Player1;
            Summon(p, Auctioneer);
            SetDeck(p, Capture, Wisp, Yeti);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell), "TTN_951 forged for the 9-card boundary test");
            FillHand(p, 9); // 8 Yetis + the spell; one slot remains after the spell leaves
            Check(p.HandZone.Count == 9, "9-card setup: spell + 8 other cards");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && p.HandZone.Count == 10,
                "forged TTN_951t from a 9-card hand: Auctioneer fills to 9, then the tutored Choose One card enters as the 10th");
            var drawn = p.HandZone.Single(c => c.Card.Id == Capture);
            Check(drawn[GameTag.CHOOSE_BOTH] == 1 && drawn.Zone == p.HandZone && !p.ChooseBoth
                && p.HandZone.Where(c => c.Card.Id != Capture).All(c => c[GameTag.CHOOSE_BOTH] == 0)
                && p.GraveyardZone.All(c => c.Card.Id != Capture) && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == Wisp,
                "the drawn AV_295 that actually entered hand as the 10th card is marked; the eight Yetis are not");
            RefreshMana(p);
            Check(PlayCombined(game, p, drawn) && p.UsedMana == 2 && p.HandZone.Count == 10
                && p.HandZone.Any(c => c.Card.Id == Wisp) && p.DeckZone.Count == 0 && p.Hero.Damage == 0,
                "the boundary-marked AV_295 still plays combined: lowest draw gets Wisp, highest draw on the empty deck does nothing");
        }

        // Brann does not affect this spell: exactly one Choose One card is drawn and marked once.
        {
            var game = NewGame(seed: 383, p1: CardClass.DRUID);
            var p = game.Player1;
            Summon(p, Brann);
            SetDeck(p, Wrath, Wisp);
            var spell = Hold(p, Embrace);
            Check(Forge(game, spell), "TTN_951 forged for the Brann irrelevance test");
            RefreshMana(p);
            Check(Play(game, p, spell, mana: 10) && p.UsedMana == 2 && p.HandZone.Count == 1
                && p.HandZone[0].Card.Id == Wrath && p.HandZone[0][GameTag.CHOOSE_BOTH] == 1
                && p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == Wisp && p.BoardZone.Count == 1,
                "Brann on board does not double the spell: TTN_951t draws exactly one Choose One card (marked once)");
        }
    }
}
