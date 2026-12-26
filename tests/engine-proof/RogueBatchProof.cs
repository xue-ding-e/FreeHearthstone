using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Rogue sample-deck support batch, official zhCN names from the pinned 37.2.0.258741 catalog:
//   军情七处的要挟 (SW_412, SI:7 Extortion) — Tradeable; deal 3 damage to an undamaged character.
//   简略情报 (SW_405, Sketchy Information) — draw a Deathrattle card costing (4) or less; trigger its Deathrattle.
//   锯齿骨刺 (REV_939, Serrated Bone Spike) — deal 3 damage to a minion; if it dies, next card this turn costs (2) less.
//   假面狂欢者 (REV_015, Masked Reveler) — Rush; Deathrattle: summon a 2/2 copy of another minion in your deck.
//   天灾幻术师 (RLK_217, Scourge Illusionist) — Deathrattle: add a 4/4 copy of another Deathrattle minion
//     in your deck to your hand; it costs (4) less.
//   持枪要挟 (WW_411, Stick Up) — implemented by the shared Quickdraw batch (WildQuickdrawBatch).
internal static class RogueBatchProof
{
    private const string Extortion = "SW_412";
    private const string Sketchy = "SW_405";
    private const string BoneSpike = "REV_939";
    private const string Reveler = "REV_015";
    private const string Illusionist = "RLK_217";
    private const string StickUp = "WW_411";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    private static Game NewGame(string[] p1Hand = null, string[] p1Deck = null, string[] p2Hand = null,
        string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.ROGUE, CardClass p2Class = CardClass.MAGE, int seed = 29)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_120", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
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

    private static void ClearHand(Controller c)
    {
        foreach (var card in c.HandZone.ToArray())
            c.SetasideZone.Add(c.HandZone.Remove(card));
    }

    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++)
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null || t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void Kill(Game game, IPlayable minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    [GroupProof("rogue-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(ExtortionTargetsAndDamage, "SW_412 targets and damage");
        RunCase(ExtortionTradeable, "SW_412 Tradeable");
        RunCase(SketchyMinionDeathrattles, "SW_405 minion Deathrattles");
        RunCase(SketchyCostsAndTypes, "SW_405 cost, weapons, locations and empty pool");
        RunCase(SketchyBurnAndState, "SW_405 overdraw, random choice, clone/snapshot");
        RunCase(BoneSpikeKillDiscount, "REV_939 kill discount");
        RunCase(BoneSpikeBoundaries, "REV_939 survival, shield, spell damage and target rules");
        RunCase(BoneSpikeOneUseExpiryState, "REV_939 one-use, expiry, trade and clone/snapshot");
        RunCase(RevelerStatsAndKeywords, "REV_015 Rush and 2/2 copy");
        RunCase(RevelerCandidatesAndEdges, "REV_015 candidates, self-copy, board full and random");
        RunCase(IllusionistCopyAndPlay, "RLK_217 4/4 Deathrattle copy and cost");
        RunCase(IllusionistCostsAndExclusions, "RLK_217 cost floor, exclusions and second copy");
        RunCase(IllusionistRandomBurnState, "RLK_217 random choice, overdraw and clone/snapshot");
        Console.WriteLine("PASS rogue-batch: SW_412 SW_405 REV_939 REV_015 RLK_217 WW_411 registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("rogue-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        void WildOnly(Card card, string id)
        {
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(CardClassRules.IsAllowedInDeck(card, CardClass.ROGUE), id + " legal in a Rogue deck");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !StandardSets.CollectibleIds.Contains(id)
                && !Cards.StandardSets.Contains(card.Set), id + " stays out of Standard at 37.2");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as an effect module");
        }

        Card extortion = Cards.FromId(Extortion);
        Check(extortion != null && extortion.AssetId == 64033 && extortion.Id == Extortion && extortion.Name == "SI:7 Extortion",
            "SW_412 dbf 64033 identity");
        Check(extortion.Implemented && extortion.ExcludeFromLegacyRandomPools && extortion.Collectible,
            "SW_412 registered implemented, collectible and out of legacy random pools");
        Check(extortion.Type == CardType.SPELL && extortion.Cost == 1 && extortion.Class == CardClass.ROGUE
            && extortion.Rarity == Rarity.RARE && (int)extortion.Set == 1578 && extortion[GameTag.TRADEABLE] == 1
            && extortion[GameTag.DECK_ACTION_COST] == 1, "SW_412 Stormwind 1-mana Rogue rare Tradeable spell");
        Check(extortion.Power?.PowerTask is DamageTask && extortion.Power.Aura == null && extortion.Power.Trigger == null
            && extortion.PlayRequirements.Count == 2 && extortion.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && extortion.PlayRequirements.ContainsKey(PlayReq.REQ_UNDAMAGED_TARGET)
            && extortion.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) == false,
            "SW_412 damage task and undamaged-character target requirements");
        WildOnly(extortion, Extortion);
        Check(!CardClassRules.IsAllowedInDeck(extortion, CardClass.MAGE), "SW_412 is not a Mage card");

        Card sketchy = Cards.FromId(Sketchy);
        Check(sketchy != null && sketchy.AssetId == 63955 && sketchy.Id == Sketchy && sketchy.Name == "Sketchy Information",
            "SW_405 dbf 63955 identity");
        Check(sketchy.Implemented && sketchy.ExcludeFromLegacyRandomPools && sketchy.Collectible,
            "SW_405 registered implemented, collectible and out of legacy random pools");
        Check(sketchy.Type == CardType.SPELL && sketchy.Cost == 4 && sketchy.Class == CardClass.ROGUE
            && sketchy.Rarity == Rarity.RARE && (int)sketchy.Set == 1578 && sketchy.PlayRequirements.Count == 0,
            "SW_405 Stormwind 4-mana Rogue rare untargeted spell");
        Check(sketchy.Power?.PowerTask is CustomTask && sketchy.Power.Aura == null && sketchy.Power.Trigger == null,
            "SW_405 custom spell task");
        WildOnly(sketchy, Sketchy);
        Check(!CardClassRules.IsAllowedInDeck(sketchy, CardClass.MAGE), "SW_405 is not a Mage card");

        Card spike = Cards.FromId(BoneSpike);
        Check(spike != null && spike.AssetId == 77557 && spike.Id == BoneSpike && spike.Name == "Serrated Bone Spike",
            "REV_939 dbf 77557 identity");
        Check(spike.Implemented && spike.ExcludeFromLegacyRandomPools && spike.Collectible,
            "REV_939 registered implemented, collectible and out of legacy random pools");
        Check(spike.Type == CardType.SPELL && spike.Cost == 2 && spike.Class == CardClass.ROGUE
            && spike.Rarity == Rarity.RARE && (int)spike.Set == 1691, "REV_939 Revendreth 2-mana Rogue rare spell");
        Check(spike.Power?.PowerTask is CustomTask && spike.PlayRequirements.Count == 2
            && spike.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && spike.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && !spike.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE),
            "REV_939 custom task and minion-only target requirements");
        WildOnly(spike, BoneSpike);
        Check(!CardClassRules.IsAllowedInDeck(spike, CardClass.MAGE), "REV_939 is not a Mage card");

        Card reveler = Cards.FromId(Reveler);
        Check(reveler != null && reveler.AssetId == 79563 && reveler.Id == Reveler && reveler.Name == "Masked Reveler",
            "REV_015 dbf 79563 identity");
        Check(reveler.Implemented && reveler.ExcludeFromLegacyRandomPools && reveler.Collectible,
            "REV_015 registered implemented, collectible and out of legacy random pools");
        Check(reveler.Type == CardType.MINION && reveler.Cost == 6 && reveler.ATK == 4 && reveler.Health == 4
            && reveler.Class == CardClass.NEUTRAL && reveler.Rarity == Rarity.COMMON && (int)reveler.Set == 1691
            && reveler.Races.Count == 0 && reveler[GameTag.RUSH] == 1 && reveler[GameTag.DEATHRATTLE] == 1,
            "REV_015 Revendreth 6-mana neutral common 4/4 Rush Deathrattle minion");
        Check(reveler.Rush && reveler.Power?.DeathrattleTask is CustomTask && reveler.Power.PowerTask == null
            && reveler.Power.Aura == null && reveler.Power.Trigger == null, "REV_015 Rush and Deathrattle-only script");
        WildOnly(reveler, Reveler);
        Check(CardClassRules.IsAllowedInDeck(reveler, CardClass.MAGE), "REV_015 neutral card allowed in Mage deck too");
        Check(!OfflinePoolPolicy.Load().IsStandard(reveler), "REV_015 itself is a Wild-only printing");

        Card illusionist = Cards.FromId(Illusionist);
        Check(illusionist != null && illusionist.AssetId == 84385 && illusionist.Id == Illusionist
            && illusionist.Name == "Scourge Illusionist", "RLK_217 dbf 84385 identity");
        Check(illusionist.Implemented && illusionist.ExcludeFromLegacyRandomPools && illusionist.Collectible,
            "RLK_217 registered implemented, collectible and out of legacy random pools");
        Check(illusionist.Type == CardType.MINION && illusionist.Cost == 4 && illusionist.ATK == 4 && illusionist.Health == 4
            && illusionist.Class == CardClass.ROGUE && illusionist.Rarity == Rarity.EPIC && (int)illusionist.Set == 1776
            && illusionist.IsRace(Race.UNDEAD) && illusionist.Races.Count == 1
            && illusionist[GameTag.DEATHRATTLE] == 1 && illusionist[GameTag.RUSH] == 0,
            "RLK_217 Lich King 4-mana Rogue epic 4/4 Undead Deathrattle minion");
        Check(illusionist.Power?.DeathrattleTask is CustomTask && illusionist.Power.PowerTask == null
            && illusionist.Power.Aura == null && illusionist.Power.Trigger == null, "RLK_217 Deathrattle-only script");
        WildOnly(illusionist, Illusionist);
        Check(!CardClassRules.IsAllowedInDeck(illusionist, CardClass.MAGE), "RLK_217 is not a Mage card");

        // WW_411 持枪要挟 (Stick Up) audit: registered with the shared Quickdraw batch. Its Discover pool is the
        // implemented other-class Quickdraw cards from the pinned catalog (eleven incl. DEEP_024 + WILD_WEST's
        // WW_348/WW_358/WW_384/WW_436/WW_808; none remains pending after WildWestLastBatch implemented WW_348).
        Card stickUp = Cards.FromId(StickUp);
        Check(stickUp != null && stickUp.AssetId == 100936 && stickUp.Name == "Stick Up" && stickUp.Type == CardType.SPELL
            && stickUp.Cost == 1 && stickUp.Class == CardClass.ROGUE && stickUp.Rarity == Rarity.COMMON
            && (int)stickUp.Set == 1892 && stickUp.RefTags.TryGetValue((GameTag)2905, out int quickdrawRef) && quickdrawRef == 1,
            "WW_411 dbf 100936 Wild West 1-mana Rogue common Discover spell referencing Quickdraw (tag 2905)");
        Check(stickUp.Implemented && stickUp.ExcludeFromLegacyRandomPools && WildCatalog.IsConstructed(StickUp)
            && EffectModules.ByDbfId.GetValueOrDefault(100936) == StickUp && stickUp.Power?.PowerTask is CustomTask
            && stickUp.PlayRequirements.Count == 0, "WW_411 registered implemented, Wild-admitted and scripted");
        WildOnly(stickUp, StickUp);
        Check(!CardClassRules.IsAllowedInDeck(stickUp, CardClass.MAGE), "WW_411 is not a Mage card");
        const GameTag Quickdraw = (GameTag)2905;
        Card[] otherClassQuickdraw = Cards.All.Where(c => c.Collectible && c[(GameTag)2905] == 1
            && c.Class != CardClass.ROGUE && c.Class != CardClass.NEUTRAL).ToArray();
        Check(otherClassQuickdraw.Length == 11, "the catalog holds eleven non-Rogue, non-Neutral Quickdraw cards");
        Check(otherClassQuickdraw.Where(c => c.Implemented).Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)
            .SequenceEqual(new[] { "DEEP_024", "WW_325", "WW_348", "WW_358", "WW_365", "WW_377", "WW_384", "WW_403", "WW_436", "WW_808", "WW_823" }),
            "eleven other-class Quickdraw cards are implemented for WW_411's Discover pool: "
            + string.Join(",", otherClassQuickdraw.Where(c => c.Implemented).Select(c => c.Id)));
        Check(otherClassQuickdraw.Count(c => !c.Implemented) == 0,
            "no other-class Quickdraw card remains pending: "
            + string.Join(",", otherClassQuickdraw.Where(c => !c.Implemented).Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal)));
        // The WILD_WEST batch later implemented Rogue's WW_363 Bounty Wrangler and Neutral's WW_434 Sunspot Dragon,
        // both carrying the Quickdraw play tag. WW_411's Discover pool stays other-class only (the filter above), and
        // WW_411 itself remains a non-Quickdraw spell.
        Check(Cards.FromId("WW_363").Implemented && Cards.FromId("WW_434").Implemented
            && Cards.FromId("WW_363")[Quickdraw] == 1 && Cards.FromId("WW_434")[Quickdraw] == 1
            && !otherClassQuickdraw.Any(c => c.Class == CardClass.ROGUE || c.Class == CardClass.NEUTRAL),
            "WW_411's Discover pool excludes the implemented Rogue WW_363 and Neutral WW_434 Quickdraw cards");
        Check(stickUp[Quickdraw] == 0, "WW_411 itself does not carry the Quickdraw play tag");
    }

    // ------------------------------------------------------------------ SW_412

    private static void ExtortionTargetsAndDamage()
    {
        var game = NewGame(p1Hand: new[] { Extortion, Extortion }, p2Hand: new[] { "CS2_120" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var first = InHand(p1, Extortion);
        var second = p1.HandZone.Last(c => c.Card.Id == Extortion);

        var undamagedFriendly = PutOnBoard(p1, "CS2_182");
        var damagedFriendly = PutOnBoard(p1, "CS2_120");
        damagedFriendly.Damage = 1;
        var undamagedEnemy = PutOnBoard(p2, "CS2_182");
        var damagedEnemy = PutOnBoard(p2, "CS2_120");
        damagedEnemy.Damage = 1;
        var stealthedEnemy = PutOnBoard(p2, "CS2_172");
        stealthedEnemy.HasStealth = true;

        var options = PlayOptions(p1, first);
        int[] targets = options.Select(t => t.Target?.Id ?? 0).OrderBy(id => id).ToArray();
        int[] expected = new[] { p1.Hero.Id, p2.Hero.Id, undamagedFriendly.Id, undamagedEnemy.Id }.OrderBy(id => id).ToArray();
        Check(targets.SequenceEqual(expected),
            "SW_412 can target both heroes and undamaged friendly/enemy minions, never a damaged minion or a stealthed one: "
            + string.Join(",", targets));
        Check(options.All(t => t.Target is ICharacter), "SW_412 targets are characters");
        Check(p1.Options().OfType<TradeCardTask>().Any(t => t.Source?.Id == first.Id), "SW_412 offers Trade in hand");

        // Damage to an enemy minion; the target is now damaged and can no longer be chosen.
        GiveMana(p1);
        int deckBefore = p1.DeckZone.Count;
        PlayCard(game, p1, first, undamagedEnemy, mana: 10);
        Check(first.Zone == p1.GraveyardZone && undamagedEnemy.Damage == 3 && undamagedEnemy.Health == 2,
            "SW_412 deals exactly 3 to an undamaged enemy minion and goes to the graveyard");
        Check(p1.UsedMana == 1 && p1.DeckZone.Count == deckBefore, "SW_412 costs 1 mana and does not draw");
        int[] secondTargets = PlayOptions(p1, second).Select(t => t.Target?.Id ?? 0).ToArray();
        Check(!secondTargets.Contains(undamagedEnemy.Id) && secondTargets.Contains(p2.Hero.Id) && secondTargets.Contains(p1.Hero.Id),
            "a minion damaged by the first SW_412 is no longer a legal target; undamaged characters remain legal");
        Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "undamaged heroes are untouched so far");

        // Damage to the enemy hero; the enemy hero becomes damaged and drops out of the legal target set.
        PlayCard(game, p1, second, p2.Hero, mana: 10);
        Check(p2.Hero.Health == 27 && p1.Hero.Health == 30, "SW_412 deals 3 to the enemy hero");
        var third = PlayToHand(p1, Extortion);
        int[] thirdTargets = PlayOptions(p1, third).Select(t => t.Target?.Id ?? 0).ToArray();
        Check(!thirdTargets.Contains(p2.Hero.Id) && thirdTargets.Contains(p1.Hero.Id) && thirdTargets.Contains(undamagedFriendly.Id),
            "a damaged enemy hero is not a legal SW_412 target; the undamaged friendly hero and minion still are");

        // A Divine Shield prevents the damage, so an undamaged shielded minion stays undamaged and legal.
        var shieldGame = NewGame(p1Hand: new[] { Extortion });
        var s1 = shieldGame.Player1;
        var s2 = shieldGame.Player2;
        var shielded = PutOnBoard(s2, "EX1_020");
        Check(shielded.HasDivineShield && shielded.Damage == 0, "Scarlet Crusader starts with Divine Shield");
        PlayCard(shieldGame, s1, InHand(s1, Extortion), shielded);
        Check(!shielded.HasDivineShield && shielded.Damage == 0 && shielded.Health == shielded.BaseHealth
            && shielded.Health == 1 && shielded.Zone == s2.BoardZone,
            "SW_412 into Divine Shield spends the shield and deals no damage; the 3/1 Crusader survives undamaged: shield="
            + shielded.HasDivineShield + " damage=" + shielded.Damage + " health=" + shielded.Health + " max=" + shielded.BaseHealth);

        // Healed characters become undamaged again and are legal targets once more.
        s2.Hero.Damage = 4;
        var afterHeal = PlayToHand(s1, Extortion);
        Check(!PlayOptions(s1, afterHeal).Any(t => t.Target?.Id == s2.Hero.Id), "a hero at 26/30 is not a legal target");
        s2.Hero.Damage = 0;
        Check(PlayOptions(s1, afterHeal).Any(t => t.Target?.Id == s2.Hero.Id), "a hero healed back to full Health is legal again");

        // Damage may hit friendly heroes too; the target only has to be undamaged.
        PlayCard(shieldGame, s1, afterHeal, s1.Hero);
        Check(s1.Hero.Health == 27 && s1.Hero.Damage == 3, "SW_412 can damage the caster's own undamaged hero");

        // No undamaged character exists: the spell has no legal target and cannot be played; a healed hero reopens it.
        var locked = NewGame(p1Hand: new[] { Extortion });
        var l1 = locked.Player1;
        var l2 = locked.Player2;
        l1.Hero.Damage = 1;
        l2.Hero.Damage = 1;
        var lockedCard = InHand(l1, Extortion);
        Check(PlayOptions(l1, lockedCard).Length == 0, "SW_412 is unplayable when every character is damaged");
        l1.Hero.Damage = 0;
        Check(PlayOptions(l1, lockedCard).Length == 1 && PlayOptions(l1, lockedCard)[0].Target?.Id == l1.Hero.Id,
            "an undamaged friendly hero is the only legal target once healed");
    }

    private static void ExtortionTradeable()
    {
        // Tradeable works without a target, even while every character is damaged.
        var game = NewGame(p1Hand: new[] { Extortion, "CS2_120" });
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        var extortion = PlayToHand(p1, Extortion);
        SetDeck(p1, "CS2_231", "CS2_182");
        var replacement = p1.DeckZone.TopCard;
        p1.Hero.Damage = 1;
        p2.Hero.Damage = 1;
        Check(PlayOptions(p1, extortion).Length == 0, "no SW_412 play option when both heroes are damaged");
        Check(TradeCardTask.IsValid(p1, extortion), "SW_412 Trade is valid without a damage target");
        GiveMana(p1);
        int handBefore = p1.HandZone.Count;
        int deckBefore = p1.DeckZone.Count;
        Check(game.Process(TradeCardTask.Any(p1, extortion)), "Trade accepted");
        Check(extortion.Zone == p1.DeckZone && p1.HandZone.Contains(replacement) && p1.HandZone.Count == handBefore
            && p1.DeckZone.Count == deckBefore, "Trade shuffles SW_412 into the deck and draws the top card; no damage is dealt");
        Check(p1.Hero.Damage == 1 && p2.Hero.Damage == 1 && p2.Hero.Health == 29 && p1.Hero.Health == 29,
            "trading SW_412 does not trigger its damage or require an undamaged character");
        Check(p1.UsedMana == 1, "Trade costs its printed 1 mana");

        // Spell Damage applies to the damage, and an undamaged target is still chosen before the +1 is added.
        var spellPower = NewGame(p1Hand: new[] { Extortion });
        var s1 = spellPower.Player1;
        var s2 = spellPower.Player2;
        PutOnBoard(s1, "CS2_142");
        var yeti = PutOnBoard(s2, "CS2_182");
        PlayCard(spellPower, s1, InHand(s1, Extortion), yeti);
        Check(yeti.Damage == 4 && yeti.Health == 1 && yeti.Zone == s2.BoardZone,
            "Kobold Geomancer makes SW_412 deal 4 damage to an undamaged minion without killing a 4/5 Yeti");
        var heroGame = NewGame(p1Hand: new[] { Extortion });
        var h1 = heroGame.Player1;
        var h2 = heroGame.Player2;
        PutOnBoard(h1, "CS2_142");
        PlayCard(heroGame, h1, InHand(h1, Extortion), h2.Hero);
        Check(h2.Hero.Health == 26 && h2.Hero.Damage == 4, "Spell Damage +1 raises hero damage to 4 as well");
    }

    // ------------------------------------------------------------------ SW_405

    private static void SketchyMinionDeathrattles()
    {
        // Leper Gnome: drawn into hand, its Deathrattle deals 2 to the enemy hero once now, and again when it
        // later dies normally. The drawn card is kept in hand and is not destroyed/consumed by the trigger.
        var leperGame = NewGame(p1Hand: new[] { Sketchy });
        var p1 = leperGame.Player1;
        var p2 = leperGame.Player2;
        ClearHand(p1);
        SetDeck(p1, "EX1_029", "CS2_182", "CS2_029", "EX1_534");
        var leperRef = p1.DeckZone[0];
        PlayCard(leperGame, p1, PlayToHand(p1, Sketchy));
        Check(leperRef.Zone == p1.HandZone, "Leper Gnome is drawn into hand");
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Id == leperRef.Id, "the drawn Deathrattle minion is the only hand card");
        Check(p2.Hero.Health == 28 && p2.Hero.Damage == 2, "Leper Gnome's Deathrattle triggered once immediately");
        Check(p1.DeckZone.Count == 3 && p1.DeckZone.All(c => c.Card.Id != "EX1_029"), "one card was drawn from the deck");
        Check(leperRef.Zone == p1.HandZone && !p1.GraveyardZone.Contains(leperRef), "triggering Deathrattle does not destroy the card");
        PlayCard(leperGame, p1, leperRef);
        Check(leperRef.Zone == p1.BoardZone, "the drawn Leper Gnome can be played normally");
        Kill(leperGame, leperRef);
        Check(p2.Hero.Health == 26 && p2.Hero.Damage == 4, "the drawn Leper Gnome still triggers its Deathrattle again when it dies");
        Check(p1.GraveyardZone.Contains(leperRef), "the Leper Gnome is in the graveyard after dying");

        // Loot Hoarder: the triggered Deathrattle draws a card while the Loot Hoarder stays in hand; later
        // death draws another card. Exactly one immediate draw is caused by triggering its Deathrattle.
        var lootGame = NewGame(p1Hand: new[] { Sketchy });
        var l1 = lootGame.Player1;
        ClearHand(l1);
        SetDeck(l1, "EX1_096", "CS2_182", "CS2_029", "CS2_120");
        var lootRef = l1.DeckZone[0];
        PlayCard(lootGame, l1, PlayToHand(l1, Sketchy));
        Check(lootRef.Zone == l1.HandZone && l1.HandZone.Count == 2 && l1.DeckZone.Count == 2,
            "Sketchy Information draws Loot Hoarder, whose triggered Deathrattle draws one more card");
        Check(l1.HandZone.Any(c => c.Card.Id == "EX1_096") && lootRef.Id == l1.HandZone.First(c => c.Card.Id == "EX1_096").Id,
            "Loot Hoarder remains in hand after triggering");
        var secondDraw = l1.HandZone.Single(c => c.Id != lootRef.Id);
        Check(l1.HandZone.Count(c => c.Id == secondDraw.Id) == 1 && secondDraw.Zone == l1.HandZone
            && l1.DeckZone.Count == 2 && l1.DeckZone.All(c => c.Id != secondDraw.Id),
            "the second hand card is the card drawn by Loot Hoarder's Deathrattle");
        PlayCard(lootGame, l1, lootRef);
        Kill(lootGame, lootRef);
        Check(lootRef.Zone == l1.GraveyardZone && l1.HandZone.Count == 2 && l1.DeckZone.Count == 1,
            "Loot Hoarder's normal death later triggers its Deathrattle again (draws one more)");
        Check(l1.HandZone.Count(c => c.Card.Id == "EX1_096") == 0 && l1.HandZone.All(c => c.Id != lootRef.Id),
            "the played Loot Hoarder left hand; no copy was created");

        // Haunted Creeper: its Deathrattle summons two 1/1 Spectral Spiders immediately, and again when the
        // drawn Creeper later dies. The summoned tokens and the drawn card's Deathrattle are real scripts.
        var creeperGame = NewGame(p1Hand: new[] { Sketchy });
        var c1 = creeperGame.Player1;
        var c2 = creeperGame.Player2;
        ClearHand(c1);
        SetDeck(c1, "CS2_182", "FP1_002", "CS2_029");
        var creeperRef = c1.DeckZone[1];
        PlayCard(creeperGame, c1, PlayToHand(c1, Sketchy));
        Check(creeperRef.Zone == c1.HandZone, "Haunted Creeper is drawn into hand");
        Minion[] spiders = c1.BoardZone.GetAll().Where(m => m.Card.Id == "FP1_002t").ToArray();
        Check(spiders.Length == 2 && spiders.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.BEAST)),
            "Haunted Creeper's triggered Deathrattle summoned two 1/1 Spectral Spiders");
        Check(c1.HandZone.Count == 1 && c1.HandZone[0].Zone == c1.HandZone && c1.HandZone[0].Card.Id == "FP1_002"
            && c1.HandZone[0].Id == creeperRef.Id, "the drawn Haunted Creeper stays in hand");
        Check(c1.DeckZone.Count == 2 && c2.BoardZone.IsEmpty, "only the one filtered draw left the deck");
        PlayCard(creeperGame, c1, creeperRef);
        Kill(creeperGame, creeperRef);
        Check(creeperRef.Zone == c1.GraveyardZone && c1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 4,
            "the Haunted Creeper still triggers its Deathrattle when it dies later (two more Spiders)");
        Check(c1.HandZone.IsEmpty, "no extra card was added by the second Deathrattle");
    }

    private static void SketchyCostsAndTypes()
    {
        // 4-cost Deathrattle minion is eligible and its Deathrattle resolves immediately.
        var four = NewGame(p1Hand: new[] { Sketchy });
        var f1 = four.Player1;
        ClearHand(f1);
        SetDeck(f1, "GVG_096", "CS2_182");
        var shredder = f1.DeckZone[0];
        PlayCard(four, f1, PlayToHand(f1, Sketchy));
        Check(shredder.Zone == f1.HandZone && f1.HandZone.Count == 1 && f1.DeckZone.Count == 1,
            "a 4-cost Deathrattle minion (Piloted Shredder) is drawn and stays in hand");
        Check(f1.BoardZone.Count == 1 && f1.BoardZone[0].Cost == 2 && f1.BoardZone[0].Health > 0,
            "Piloted Shredder's Deathrattle summoned a 2-Cost minion: "
            + (f1.BoardZone.Count == 1 ? f1.BoardZone[0].Card.Id : "none"));

        // A 4-cost Deathrattle minion whose current cost is 5 is excluded.
        var raised = NewGame(p1Hand: new[] { Sketchy });
        var r1 = raised.Player1;
        ClearHand(r1);
        SetDeck(r1);
        var raisedShredder = Entity.FromCard(r1, Cards.FromId("GVG_096"));
        raisedShredder.Cost = 5;
        r1.DeckZone.Add(raisedShredder, 0);
        int raisedDeck = r1.DeckZone.Count;
        int raisedHp = raised.Player1.Opponent.Hero.Health;
        PlayCard(raised, r1, PlayToHand(r1, Sketchy));
        Check(raisedShredder.Cost == 5 && raisedShredder.Zone == r1.DeckZone && r1.DeckZone.Count == raisedDeck
            && r1.HandZone.IsEmpty && r1.BoardZone.IsEmpty && r1.Opponent.Hero.Health == raisedHp,
            "a Deathrattle card whose current cost is 5 is not drawn when no eligible Deathrattle card exists");

        // A 6-cost Deathrattle minion reduced to 4 is eligible; its Deathrattle summons two 2/2 Hyenas.
        var reduced = NewGame(p1Hand: new[] { Sketchy });
        var d1 = reduced.Player1;
        ClearHand(d1);
        SetDeck(d1);
        var highmane = Entity.FromCard(d1, Cards.FromId("EX1_534"));
        highmane.Cost = 4;
        d1.DeckZone.Add(highmane, 0);
        PlayCard(reduced, d1, PlayToHand(d1, Sketchy));
        Check(highmane.Zone == d1.HandZone && highmane.Cost == 4, "Savannah Highmane reduced to current cost 4 is drawn");
        Minion[] hyenas = d1.BoardZone.GetAll().ToArray();
        Check(hyenas.Length == 2 && hyenas.All(m => m.AttackDamage == 2 && m.Health == 2),
            "drawn Savannah Highmane's triggered Deathrattle summoned two 2/2 Hyenas");

        // A Deathrattle weapon is a "Deathrattle card": Tuskpiercer (1-cost weapon, Deathrattle: draw a
        // Deathrattle minion) is drawn into hand and its Deathrattle draws the Deathrattle minion from the deck.
        var weapon = NewGame(p1Hand: new[] { Sketchy });
        var w1 = weapon.Player1;
        ClearHand(w1);
        SetDeck(w1);
        var tusk = Entity.FromCard(w1, Cards.FromId("BAR_330"));
        var leper = Entity.FromCard(w1, Cards.FromId("EX1_029"));
        leper.Cost = 5; // make Leper Gnome ineligible for Sketchy Information so the weapon is the only pick
        var yeti = Entity.FromCard(w1, Cards.FromId("CS2_182"));
        w1.DeckZone.Add(tusk, 0);
        w1.DeckZone.Add(leper, 1);
        w1.DeckZone.Add(yeti, 2);
        int weaponDeck = w1.DeckZone.Count;
        Check(tusk.HasDeathrattle && leper.Cost == 5 && yeti.HasDeathrattle == false, "weapon Deathrattle fixture");
        PlayCard(weapon, w1, PlayToHand(w1, Sketchy));
        Check(tusk.Zone == w1.HandZone && w1.Hero.Weapon == null, "Tuskpiercer is drawn to hand, not equipped, and triggers");
        Check(leper.Zone == w1.HandZone && yeti.Zone == w1.DeckZone && w1.DeckZone.Count == weaponDeck - 2,
            "Tuskpiercer's triggered Deathrattle drew Leper Gnome (a Deathrattle minion) from the deck");
        Check(w1.HandZone.Count == 2 && w1.HandZone.Any(c => c.Id == tusk.Id) && w1.HandZone.Any(c => c.Id == leper.Id),
            "weapon and drawn Deathrattle minion are both in hand");
        Check(w1.GraveyardZone.Count == 1 && w1.GraveyardZone[0].Card.Id == Sketchy, "only the spell is in the graveyard");

        // A Deathrattle location is a "Deathrattle card" too: Nespirah, Enthralled is drawn to hand and its
        // Deathrattle summons Nespirah, Unshackled on the board.
        var location = NewGame(p1Hand: new[] { Sketchy });
        var loc = location.Player1;
        ClearHand(loc);
        SetDeck(loc);
        var nespirah = Entity.FromCard(loc, Cards.FromId("CATA_527"));
        loc.DeckZone.Add(nespirah, 0);
        Check(nespirah is BoardObject && nespirah.HasDeathrattle, "Nespirah, Enthralled is a Deathrattle location");
        PlayCard(location, loc, PlayToHand(loc, Sketchy));
        Check(nespirah.Zone == loc.HandZone && loc.HandZone.Count == 1 && loc.DeckZone.IsEmpty,
            "the Deathrattle location is drawn into hand");
        Check(loc.BoardZone.GetAll().Any(m => m.Card.Id == "CATA_527t2" && m.AttackDamage == 6 && m.Health == 6),
            "the location's triggered Deathrattle summoned Nespirah, Unshackled");
        Check(loc.BoardZone.GetAll().Any(m => m.Card.Id == "CATA_527t2" && m.Card.Id != "CATA_527"), "location stays in hand");

        // A Deathrattle granted by an enchantment also makes a deck card a "Deathrattle card": Yeti with
        // BOT_258e's Deathrattle is drawn and the attached Deathrattle (summon Zerek, Master Cloner) fires.
        var granted = NewGame(p1Hand: new[] { Sketchy });
        var gr1 = granted.Player1;
        ClearHand(gr1);
        SetDeck(gr1, "CS2_182");
        var grantedYeti = (Minion)gr1.DeckZone[0];
        Enchantment.GetInstance(gr1, gr1.Hero, grantedYeti, Cards.FromId("BOT_258e"));
        Check(grantedYeti.HasDeathrattle && !grantedYeti.Card.Deathrattle, "fixture Yeti has only a granted Deathrattle");
        PlayCard(granted, gr1, PlayToHand(gr1, Sketchy));
        Check(grantedYeti.Zone == gr1.HandZone && gr1.BoardZone.GetAll().Any(m => m.Card.Id == "BOT_258" && m.AttackDamage == 5 && m.Health == 5),
            "the drawn card's granted Deathrattle triggered and summoned Zerek, Master Cloner (5/5)");
        Check(gr1.DeckZone.IsEmpty && gr1.HandZone.Count == 1, "the granted-Deathrattle Yeti was drawn and kept in hand");

        // Cross-card: Sketchy Information draws Scourge Illusionist (a 4-Cost Deathrattle minion) and triggers its
        // Deathrattle while the Illusionist sits in hand; its 4/4 Voidlord copy is added and the Illusionist stays.
        var chain = NewGame(p1Hand: new[] { Sketchy });
        var ch1 = chain.Player1;
        ClearHand(ch1);
        SetDeck(ch1, "RLK_217", "LOOT_368", "CS2_182");
        var drawnIllusionist = ch1.DeckZone[0];
        PlayCard(chain, ch1, PlayToHand(ch1, Sketchy));
        Check(drawnIllusionist.Zone == ch1.HandZone && ch1.HandZone.Any(c => c.Id == drawnIllusionist.Id),
            "the 4-Cost Deathrattle minion Scourge Illusionist was drawn into hand and stays there");
        Minion chainedCopy = ch1.HandZone.OfType<Minion>().Single(m => m.Card.Id == "LOOT_368");
        Check(chainedCopy.AttackDamage == 4 && chainedCopy.BaseHealth == 4 && chainedCopy.Cost == 5 && chainedCopy.HasTaunt
            && chainedCopy.HasDeathrattle, "the triggered Scourge Illusionist Deathrattle added a 4/4, 5-Cost Voidlord copy");
        Check(ch1.DeckZone.Count == 2 && ch1.DeckZone.Any(c => c.Card.Id == "LOOT_368") && ch1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
            "Voidlord and Yeti remain in the deck; the drawn Illusionist is in hand, so it is not its own copy target");
        Check(ch1.HandZone.Count == 2 && ch1.BoardZone.IsEmpty, "only the Illusionist and the copied Voidlord are in hand");

        // Empty deck and no eligible card: nothing is drawn and no fatigue damage is taken.
        var none = NewGame(p1Hand: new[] { Sketchy });
        var n1 = none.Player1;
        var n2 = none.Player2;
        ClearHand(n1);
        SetDeck(n1, "CS2_182", "CS2_029", "LOOT_368");
        int noneHp = n2.Hero.Health;
        PlayCard(none, n1, PlayToHand(n1, Sketchy));
        Check(n1.HandZone.IsEmpty && n1.DeckZone.Count == 3 && n1.BoardZone.IsEmpty && n2.Hero.Health == noneHp,
            "no eligible Deathrattle card cost <= 4: no draw, no Deathrattle, no fatigue");
        var empty = NewGame(p1Hand: new[] { Sketchy });
        var e1 = empty.Player1;
        var e2 = empty.Player2;
        ClearHand(e1);
        SetDeck(e1);
        int emptyHp = e2.Hero.Health;
        PlayCard(empty, e1, PlayToHand(e1, Sketchy));
        Check(e1.HandZone.IsEmpty && e2.Hero.Health == emptyHp && e2.Hero.Health == 30,
            "empty deck: no draw and no fatigue");
    }

    private static void SketchyBurnAndState()
    {
        // Overdraw: a full hand at resolution burns the drawn Deathrattle card, but its Deathrattle still
        // resolves immediately (same rule as Nine Lives). The hand stays full and the card is in the graveyard.
        var burn = NewGame(p1Hand: new[] { Sketchy });
        var b1 = burn.Player1;
        var b2 = burn.Player2;
        ClearHand(b1);
        for (int i = 0; i < 9; i++) PlayToHand(b1, "CS2_106");
        var burnSpell = PlayToHand(b1, Sketchy);
        SetDeck(b1, "EX1_029", "CS2_182");
        var burnLeper = b1.DeckZone[0];
        Check(b1.HandZone.Count == 10 && b1.HandZone.IsFull, "fixture hand is full");
        // A normally played spell frees its own slot before its effect draws, so a single draw cannot overdraw
        // from a legal hand. Exercise the full-hand branch directly on the same script with the hand still full.
        burnSpell.Card.Power.PowerTask.Process(burn, b1, burnSpell, null, new TaskStack());
        burn.ProcessTasks();
        Check(b1.HandZone.Count == 10 && burnLeper.Zone == b1.GraveyardZone && !b1.HandZone.Contains(burnLeper),
            "the drawn Leper Gnome was burned to the graveyard instead of entering hand");
        Check(b2.Hero.Health == 28 && b2.Hero.Damage == 2,
            "the burned card's Deathrattle still triggers immediately");
        Check(b1.DeckZone.Count == 1 && b1.DeckZone[0].Card.Id == "CS2_182", "only the burned card left the deck");

        // Multiple eligible Deathrattle cards: the choice is uniformly among the eligible deck entities; either
        // candidate is possible across seeds and the chosen one is the only card drawn by the spell.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(p1Hand: new string[0], seed: seed);
            var r1 = random.Player1;
            var r2 = random.Player2;
            ClearHand(r1);
            SetDeck(r1, "EX1_029", "EX1_096", "CS2_182");
            PlayCard(random, r1, PlayToHand(r1, Sketchy));
            var drawn = r1.HandZone.Where(c => c.Card.Id is "EX1_029" or "EX1_096").ToArray();
            Check(drawn.Length == 1, "exactly one of the two eligible Deathrattle cards was chosen: " + string.Join(",", r1.HandZone.Select(c => c.Card.Id)));
            seen.Add(drawn[0].Card.Id);
            if (drawn[0].Card.Id == "EX1_029")
            {
                Check(r2.Hero.Damage == 2 && r1.HandZone.Count == 1 && r1.DeckZone.Any(c => c.Card.Id == "EX1_096"),
                    "Leper Gnome chosen: its Deathrattle hit the enemy hero, the other Deathrattle minion stays in deck");
            }
            else
            {
                Check(r2.Hero.Damage == 0 && r1.HandZone.Count == 2 && r1.HandZone.Any(c => c.Card.Id == "EX1_096")
                    && r1.DeckZone.Any(c => c.Card.Id == "EX1_029"),
                    "the draw-Deathrattle minion chosen: its Deathrattle drew the top card (Yeti), Leper Gnome stays in deck, no hero damage");
            }
            Check(r1.DeckZone.All(c => c.Card.Id != drawn[0].Card.Id), "the chosen card left the deck");
        }
        Check(seen.Count == 2 && seen.Contains("EX1_029") && seen.Contains("EX1_096"),
            "both eligible Deathrattle candidates were chosen across seeded games: " + string.Join(",", seen));

        // Snapshot and exact clone after resolution: hand, deck, board and graveyard stay consistent.
        var state = NewGame(p1Hand: new[] { Sketchy });
        var s1 = state.Player1;
        ClearHand(s1);
        SetDeck(s1, "FP1_002", "CS2_182", "CS2_029");
        PlayCard(state, s1, PlayToHand(s1, Sketchy));
        var creeper = s1.HandZone.Single(c => c.Card.Id == "FP1_002");
        var snapshot = state.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var rs1 = restored.Player1;
        Check(rs1.HandZone.Any(c => c.Card.Id == "FP1_002") && rs1.HandZone.Count == 1 && rs1.DeckZone.Count == 2
            && rs1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 2,
            "snapshot keeps the drawn Creeper, remaining deck and two Spectral Spiders");
        var clone = state.CloneExact();
        var cs1 = clone.Player1;
        var cloneCreeper = cs1.HandZone.Single(c => c.Card.Id == "FP1_002");
        PlayCard(clone, cs1, cloneCreeper);
        Kill(clone, cloneCreeper);
        Check(cloneCreeper.Zone == cs1.GraveyardZone && cs1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 4,
            "the Creeper still triggers its Deathrattle later in an exact clone");
        Check(creeper.Zone == s1.HandZone && s1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 2,
            "the original game is unchanged by the clone's play and death");
        // The restored game is also independent: play the Creeper there and confirm its Deathrattle fires again.
        PlayCard(restored, rs1, rs1.HandZone.Single(c => c.Card.Id == "FP1_002"));
        Kill(restored, rs1.BoardZone.Single(m => m.Card.Id == "FP1_002"));
        Check(rs1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 4, "restored game resolves the Creeper's death independently");
    }

    // ------------------------------------------------------------------ REV_939

    private static void BoneSpikeKillDiscount()
    {
        var game = NewGame(p1Hand: new[] { BoneSpike });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var victim = PutOnBoard(p2, "CS2_120"); // River Crocolisk 2/3: exactly lethal to 3 damage
        var survivor = PutOnBoard(p2, "CS2_182"); // Chillwind Yeti 4/5
        var next = PlayToHand(p1, "CS2_182");
        var third = PlayToHand(p1, "CS2_120");
        var spike = InHand(p1, BoneSpike);
        GiveMana(p1, 10);

        var options = PlayOptions(p1, spike);
        Check(options.Length == 2 && options.All(t => t.Target is Minion) && options.Any(t => t.Target?.Id == victim.Id)
            && options.Any(t => t.Target?.Id == survivor.Id),
            "REV_939 can target minions only, including enemy minions, and never a hero: count=" + options.Length + " targets="
            + string.Join(",", options.Select(t => (t.Target == null ? "null" : t.Target.Card.Id + "/" + (t.Target is Minion)))));
        Check(next.Cost == 4 && third.Cost == 2, "fixture hand costs before the kill");

        PlayCard(game, p1, spike, victim, mana: 10);
        Check(victim.Zone == p2.GraveyardZone && p1.GraveyardZone.Contains(spike), "River Crocolisk died to Serrated Bone Spike");
        Check(spike.Zone == p1.GraveyardZone && p1.UsedMana == 2, "Serrated Bone Spike costs 2");
        Check(next.Cost == 2, "a lethal Serrated Bone Spike makes the next card cost (2) less: " + next.Cost);
        // The engine publishes a pending one-use cost rule on every eligible hand card's Cost; only the next card
        // actually played consumes it, so the 2-Cost River Crocolisk currently reads 0 as well.
        Check(third.Cost == 0, "the pending one-use rule is visible on other eligible hand cards until payment: " + third.Cost);

        // Playing the next card pays the reduced cost and consumes the one-use discount.
        GiveMana(p1, 10);
        PlayCard(game, p1, next, mana: 10);
        Check(next.Zone == p1.BoardZone && p1.UsedMana == 2, "the next card (Yeti, printed cost 4) was charged 2 mana: " + p1.UsedMana);
        Check(third.Cost == 2, "after the next card is played, the one-use discount is consumed; River Crocolisk still costs 2");

        // A surviving target grants no discount.
        var surviveGame = NewGame(p1Hand: new[] { BoneSpike });
        var s1 = surviveGame.Player1;
        var s2 = surviveGame.Player2;
        var yeti = PutOnBoard(s2, "CS2_182");
        var nextAfterSurvive = PlayToHand(s1, "CS2_182");
        PlayCard(surviveGame, s1, InHand(s1, BoneSpike), yeti);
        Check(yeti.Zone == s2.BoardZone && yeti.Damage == 3 && yeti.Health == 2,
            "Chillwind Yeti survives 3 damage at 2 Health");
        Check(nextAfterSurvive.Cost == 4, "a surviving target grants no discount");

        // A friendly minion is a legal target as well; killing it grants the same next-card discount.
        var friendlyGame = NewGame(p1Hand: new[] { BoneSpike });
        var f1 = friendlyGame.Player1;
        var friendlyVictim = PutOnBoard(f1, "CS2_120");
        var nextAfterFriendly = PlayToHand(f1, "CS2_182");
        PlayCard(friendlyGame, f1, InHand(f1, BoneSpike), friendlyVictim);
        Check(friendlyVictim.Zone == f1.GraveyardZone && nextAfterFriendly.Cost == 2,
            "Serrated Bone Spike may kill a friendly minion and discounts the next card");
    }

    private static void BoneSpikeBoundaries()
    {
        // No minion on the board: the spell has no legal target.
        var empty = NewGame(p1Hand: new[] { BoneSpike });
        var e1 = empty.Player1;
        GiveMana(e1, 10);
        Check(PlayOptions(e1, InHand(e1, BoneSpike)).Length == 0, "REV_939 is unplayable with no minion on the board");

        // Divine Shield absorbs the damage, so the minion does not die and no discount is scheduled.
        var shieldGame = NewGame(p1Hand: new[] { BoneSpike });
        var sh1 = shieldGame.Player1;
        var sh2 = shieldGame.Player2;
        var crusader = PutOnBoard(sh2, "EX1_020");
        var nextShield = PlayToHand(sh1, "CS2_182");
        PlayCard(shieldGame, sh1, InHand(sh1, BoneSpike), crusader);
        Check(!crusader.HasDivineShield && crusader.Damage == 0 && crusader.Health == crusader.BaseHealth
            && crusader.Health == 1 && crusader.Zone == sh2.BoardZone,
            "Scarlet Crusader's Divine Shield prevents the 3 damage and it survives undamaged at 1 Health");
        Check(nextShield.Cost == 4, "a Divine Shield survival does not grant the next-card discount");

        // Spell Damage +1 turns 3 into 4, which is lethal for a 4-Health Evil Heckler; without it, 3 damage leaves 1 Health.
        var noSpellPower = NewGame(p1Hand: new[] { BoneSpike });
        var n1 = noSpellPower.Player1;
        var n2 = noSpellPower.Player2;
        var heckler0 = PutOnBoard(n2, "AT_114");
        var next0 = PlayToHand(n1, "CS2_182");
        PlayCard(noSpellPower, n1, InHand(n1, BoneSpike), heckler0);
        Check(heckler0.Zone == n2.BoardZone && heckler0.Damage == 3 && heckler0.Health == 1 && next0.Cost == 4,
            "3 damage leaves the 4-Health Evil Heckler alive at 1 Health with no discount");

        var spellPower = NewGame(p1Hand: new[] { BoneSpike });
        var sp1 = spellPower.Player1;
        var sp2 = spellPower.Player2;
        PutOnBoard(sp1, "CS2_142"); // Kobold Geomancer: Spell Damage +1
        var heckler = PutOnBoard(sp2, "AT_114");
        var next = PlayToHand(sp1, "CS2_182");
        PlayCard(spellPower, sp1, InHand(sp1, BoneSpike), heckler);
        Check(heckler.Zone == sp2.GraveyardZone && heckler.Damage == 4 && next.Cost == 2,
            "Spell Damage +1 makes Serrated Bone Spike deal 4, killing Evil Heckler and granting the discount: " + next.Cost);

        // Target eligibility is evaluated from the live board: a damaged minion is still a legal Bone Spike target.
        var damagedGame = NewGame(p1Hand: new[] { BoneSpike });
        var d1 = damagedGame.Player1;
        var d2 = damagedGame.Player2;
        var damaged = PutOnBoard(d2, "CS2_182");
        damaged.Damage = 2; // 2 Health left; 3 damage is lethal
        var nextDamaged = PlayToHand(d1, "CS2_182");
        GiveMana(d1, 10);
        Check(PlayOptions(d1, InHand(d1, BoneSpike)).Any(t => t.Target?.Id == damaged.Id), "a damaged minion is a legal REV_939 target");
        PlayCard(damagedGame, d1, InHand(d1, BoneSpike), damaged);
        Check(damaged.Zone == d2.GraveyardZone && nextDamaged.Cost == 2, "killing an already-damaged minion still grants the discount");
    }

    private static void BoneSpikeOneUseExpiryState()
    {
        // Two kills in sequence: the second Bone Spike is the "next card", so it costs 0 (2-2) and consumes the
        // first discount; its own lethal damage schedules a fresh -2 discount for the following card.
        var chain = NewGame(p1Hand: new[] { BoneSpike, BoneSpike });
        var p1 = chain.Player1;
        var p2 = chain.Player2;
        var firstSpike = InHand(p1, BoneSpike);
        var secondSpike = p1.HandZone.Last(c => c.Card.Id == BoneSpike);
        var target1 = PutOnBoard(p2, "CS2_120");
        var target2 = PutOnBoard(p2, "CS2_120");
        var third = PlayToHand(p1, "CS2_182");
        PlayCard(chain, p1, firstSpike, target1, mana: 10);
        Check(target1.Zone == p2.GraveyardZone && secondSpike.Cost == 0,
            "first lethal spike discounts the next card (the second spike) to 0: " + secondSpike.Cost);
        GiveMana(p1, 10);
        PlayCard(chain, p1, secondSpike, target2, mana: 10);
        Check(target2.Zone == p2.GraveyardZone && p1.UsedMana == 0 && third.Cost == 2,
            "the second spike paid the discounted 0 mana and its own kill scheduled a new -2 for the next card: "
            + p1.UsedMana + "/" + third.Cost);
        GiveMana(p1, 10);
        PlayCard(chain, p1, third, mana: 10);
        Check(p1.UsedMana == 2, "the card after the second lethal spike paid 2 instead of 4: " + p1.UsedMana);

        // The first discount is consumed by the second spike even when that spike is non-lethal: with no new kill
        // scheduled, the following 4-Cost card returns to its full cost.
        var consumed = NewGame(p1Hand: new[] { BoneSpike, BoneSpike });
        var k1 = consumed.Player1;
        var k2 = consumed.Player2;
        var kFirst = InHand(k1, BoneSpike);
        var kSecond = k1.HandZone.Last(c => c.Card.Id == BoneSpike);
        var kTarget = PutOnBoard(k2, "CS2_120");
        var kSurvivor = PutOnBoard(k2, "CS2_182");
        var kThird = PlayToHand(k1, "CS2_182");
        PlayCard(consumed, k1, kFirst, kTarget, mana: 10);
        Check(kSecond.Cost == 0, "first lethal spike discounts the second spike to 0");
        GiveMana(k1, 10);
        PlayCard(consumed, k1, kSecond, kSurvivor, mana: 10);
        Check(kSurvivor.Zone == k2.BoardZone && kSurvivor.Damage == 3 && k1.UsedMana == 0,
            "the second spike paid the discounted 0 and failed to kill the 4/5 Yeti");
        Check(kThird.Cost == 4, "the first discount was consumed by the second spike; a non-lethal hit schedules no new discount: " + kThird.Cost);

        // A card costing less than the discount still consumes the whole one-use rule: a 0-Cost Wisp is free and
        // the following 4-Cost card returns to full cost.
        var cheap = NewGame(p1Hand: new[] { BoneSpike });
        var ch1 = cheap.Player1;
        var ch2 = cheap.Player2;
        var cheapSpike = InHand(ch1, BoneSpike);
        var wisp = PlayToHand(ch1, "CS2_231");
        var afterWisp = PlayToHand(ch1, "CS2_182");
        var cheapVictim = PutOnBoard(ch2, "CS2_120");
        PlayCard(cheap, ch1, cheapSpike, cheapVictim, mana: 10);
        Check(cheapVictim.Zone == ch2.GraveyardZone && wisp.Cost == 0 && afterWisp.Cost == 2,
            "pending discount is visible on 0-Cost and 4-Cost hand cards");
        GiveMana(ch1, 10);
        PlayCard(cheap, ch1, wisp, mana: 10);
        Check(wisp.Zone == ch1.BoardZone && ch1.UsedMana == 0 && afterWisp.Cost == 4,
            "playing a 0-Cost card consumes the one-use discount; the next card is back to 4: " + afterWisp.Cost);

        // Trading does not consume the next-card discount; a Hero Power is not a card either.
        var trade = NewGame(p1Hand: new[] { BoneSpike, Extortion });
        var t1 = trade.Player1;
        var t2 = trade.Player2;
        ClearHand(t1);
        var tradeSpike = PlayToHand(t1, BoneSpike);
        var tradeExtortion = PlayToHand(t1, Extortion);
        SetDeck(t1, "CS2_231", "CS2_182");
        var next = PlayToHand(t1, "CS2_182");
        var victim = PutOnBoard(t2, "CS2_120");
        PlayCard(trade, t1, tradeSpike, victim, mana: 10);
        Check(victim.Zone == t2.GraveyardZone && next.Cost == 2 && tradeExtortion.Zone == t1.HandZone,
            "lethal spike schedules the discount while SW_412 waits in hand");
        GiveMana(t1, 10);
        Check(trade.Process(TradeCardTask.Any(t1, tradeExtortion)), "Trade accepted after the kill");
        Check(next.Cost == 2, "trading does not consume the next-card discount: " + next.Cost);
        // Rogue Hero Power equips a dagger; it is not a card play and must leave the discount for the next card.
        t1.BaseMana = 10;
        t1.UsedMana = 0;
        Check(Generic.HeroPower(t1, null, skipPrePhase: true), "Rogue Hero Power accepted");
        Check(t1.Hero.Weapon != null && next.Cost == 2, "Hero Power does not consume the next-card discount");
        GiveMana(t1, 10);
        PlayCard(trade, t1, next, mana: 10);
        Check(t1.UsedMana == 2, "the next card still received the -2 discount after trading and using the Hero Power: " + t1.UsedMana);

        // Unused discount expires at the end of the turn.
        var expiry = NewGame(p1Hand: new[] { BoneSpike });
        var x1 = expiry.Player1;
        var x2 = expiry.Player2;
        var expNext = PlayToHand(x1, "CS2_182");
        var expVictim = PutOnBoard(x2, "CS2_120");
        PlayCard(expiry, x1, InHand(x1, BoneSpike), expVictim, mana: 10);
        Check(expNext.Cost == 2, "discount active immediately after the lethal kill");
        EndTurn(expiry, x1);
        Check(expNext.Cost == 4, "the discount expires when the turn ends if unused: " + expNext.Cost);
        EndTurn(expiry, x2);
        Check(expNext.Cost == 4, "the discount stays expired on the player's next turn");

        // Snapshot and exact clone while the one-use discount is pending.
        var state = NewGame(p1Hand: new[] { BoneSpike, BoneSpike, "CS2_182" });
        var s1 = state.Player1;
        var s2 = state.Player2;
        var stateNext = InHand(s1, "CS2_182");
        var stateVictim = PutOnBoard(s2, "CS2_120");
        PlayCard(state, s1, InHand(s1, BoneSpike), stateVictim, mana: 10);
        Check(stateNext.Cost == 2, "discount pending before snapshot");
        var snapshot = state.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var restoredNext = InHand(restored.Player1, "CS2_182");
        Check(restoredNext.Cost == 2, "snapshot restores the pending one-use next-card discount");
        PlayCard(restored, restored.Player1, restoredNext, mana: 10);
        Check(restored.Player1.UsedMana == 2 && InHand(restored.Player1, BoneSpike).Cost == 2,
            "restored game charges the discounted 2 for the next card and leaves the second spike at 2");
        var clone = state.CloneExact();
        var cloneNext = InHand(clone.Player1, "CS2_182");
        Check(cloneNext.Cost == 2, "CloneExact copies the pending next-card rule");
        PlayCard(clone, clone.Player1, cloneNext, mana: 10);
        Check(clone.Player1.UsedMana == 2, "clone charges the discounted 2 for its next card");
        Check(stateNext.Cost == 2 && stateNext.Zone == s1.HandZone && stateNext.Cost == 2,
            "the original game's pending discount and hand card are untouched by the clone");
    }

    // ------------------------------------------------------------------ REV_015

    private static void RevelerStatsAndKeywords()
    {
        var game = NewGame(p1Hand: new[] { Reveler }, p2Board: new[] { "CS2_200" }); // Boulderfist Ogre 6/7
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        SetDeck(p1, "FP1_002", "CS2_182", "CS2_029");
        var creeperRef = p1.DeckZone[0];
        var yetiRef = p1.DeckZone[1];
        var fireballRef = p1.DeckZone[2];
        var reveler = (Minion)PlayToHand(p1, Reveler);
        PlayCard(game, p1, reveler, mana: 10);
        Check(reveler.Zone == p1.BoardZone && reveler.AttackDamage == 4 && reveler.Health == 4 && reveler.IsRush
            && reveler.HasDeathrattle, "Masked Reveler enters as a 4/4 Rush Deathrattle minion");
        Check(p1.UsedMana == 6, "Masked Reveler costs 6");

        // Rush: it may attack the enemy Ogre on the turn it was played, but never the enemy hero.
        var ogre = p2.BoardZone.Single();
        var attacks = p1.Options().OfType<MinionAttackTask>().Where(t => t.Source?.Id == reveler.Id).ToArray();
        Check(attacks.Any(t => t.Target?.Id == ogre.Id), "Rush allows Masked Reveler to attack an enemy minion immediately");
        Check(!attacks.Any(t => t.Target?.Id == p2.Hero.Id), "Rush does not allow Masked Reveler to attack the enemy hero");

        // Attacking the 6/7 Ogre kills the 4/4 Reveler; its Deathrattle summons a 2/2 copy of Haunted Creeper
        // from the deck, keeping beast type and Deathrattle text. The deck card itself stays in the deck.
        Check(game.Process(MinionAttackTask.Any(p1, reveler, ogre)), "Masked Reveler attacked the Ogre");
        Check(reveler.Zone == p1.GraveyardZone && ogre.Damage == 4 && ogre.Zone == p2.BoardZone,
            "the 6/7 Ogre survives with 4 damage; the 4/4 Reveler died to retaliation");
        Minion copy = p1.BoardZone.GetAll().Single();
        Check(copy.Id != creeperRef.Id && copy.Card.Id == "FP1_002" && copy.AttackDamage == 2 && copy.BaseHealth == 2
            && copy.Health == 2 && copy.Damage == 0, "the summoned Creeper copy is a new 2/2 entity");
        Check(copy.IsRace(Race.BEAST) && copy.HasDeathrattle && copy.Card.Name == "Haunted Creeper",
            "the 2/2 copy keeps minion type, card text identity and Deathrattle");
        Check(copy.IsExhausted, "a freshly summoned copy without Rush/Charge is exhausted");
        Check(creeperRef.Zone == p1.DeckZone && yetiRef.Zone == p1.DeckZone && fireballRef.Zone == p1.DeckZone
            && p1.DeckZone.Count == 3, "the copied card and every other deck card remain in the deck");
        Check(!p1.HandZone.Contains(copy) && !p1.HandZone.Contains(creeperRef), "the copy is summoned, not added to hand");

        // The copied Haunted Creeper has a working Deathrattle: dying later summons two 1/1 Spectral Spiders.
        Kill(game, copy);
        Check(copy.Zone == p1.GraveyardZone && p1.BoardZone.GetAll().Count(m => m.Card.Id == "FP1_002t") == 2
            && p1.BoardZone.GetAll().All(m => m.Card.Id == "FP1_002t" && m.AttackDamage == 1 && m.Health == 1),
            "the 2/2 copy's Deathrattle later summons two 1/1 Spectral Spiders");
        Check(creeperRef.Zone == p1.DeckZone && p1.DeckZone.Count == 3, "the original Creeper still stays in the deck");

        // A 9-Cost 3/9 Voidlord copy is still a 2/2 Taunt Demon with its Deathrattle, and it costs nothing to copy.
        var big = NewGame(p1Hand: new[] { Reveler });
        var b1 = big.Player1;
        ClearHand(b1);
        SetDeck(b1, "LOOT_368", "CS2_029");
        var voidlord = (Minion)b1.DeckZone[0];
        PlayCard(big, b1, PlayToHand(b1, Reveler), mana: 10);
        var bigReveler = b1.BoardZone.Single(m => m.Card.Id == Reveler);
        Kill(big, bigReveler);
        Minion voidCopy = b1.BoardZone.GetAll().Single();
        Check(voidCopy.Card.Id == "LOOT_368" && voidCopy.Id != voidlord.Id && voidCopy.AttackDamage == 2
            && voidCopy.BaseHealth == 2 && voidCopy.Health == 2 && voidCopy.Damage == 0,
            "a 9-Cost Voidlord is copied as a 2/2 body");
        Check(voidCopy.HasTaunt && voidCopy.HasDeathrattle && voidCopy.Card.IsRace(Race.DEMON)
            && voidlord.Zone == b1.DeckZone && voidlord.AttackDamage == 3 && voidlord.BaseHealth == 9,
            "the Voidlord copy keeps Taunt, Demon type and Deathrattle; the original 3/9 stays in the deck");
        // The copy's own Voidlord Deathrattle summons three 1/3 Taunt Demons (Voidwalkers).
        Kill(big, voidCopy);
        Minion[] voidwalkers = b1.BoardZone.GetAll().Where(m => m.Card.Id == "CS2_065").ToArray();
        Check(voidwalkers.Length == 3 && voidwalkers.All(m => m.AttackDamage == 1 && m.Health == 3 && m.HasTaunt),
            "the copied Voidlord's Deathrattle summons three 1/3 Taunt Demons");

        // A buffed deck minion is still copied with 2/2 stats, not with the buffed stats.
        var buffed = NewGame(p1Hand: new[] { Reveler });
        var u1 = buffed.Player1;
        ClearHand(u1);
        SetDeck(u1, "LOOT_368");
        var buffedVoidlord = (Minion)u1.DeckZone[0];
        Generic.AddEnchantmentBlock(buffed, Cards.FromId("ETC_417e"), u1.Hero, buffedVoidlord, 5, 5);
        Check(buffedVoidlord.AttackDamage == 8 && buffedVoidlord.BaseHealth == 14, "fixture Voidlord is buffed to 8/14 in the deck");
        PlayCard(buffed, u1, PlayToHand(u1, Reveler), mana: 10);
        Kill(buffed, u1.BoardZone.Single(m => m.Card.Id == Reveler));
        Minion buffedCopy = u1.BoardZone.GetAll().Single();
        Check(buffedCopy.Card.Id == "LOOT_368" && buffedCopy.AttackDamage == 2 && buffedCopy.BaseHealth == 2
            && buffedCopy.Health == 2 && buffedCopy.Damage == 0, "the buffed deck minion is still summoned as a 2/2 copy");
        Check(buffedVoidlord.Zone == u1.DeckZone && buffedVoidlord.AttackDamage == 8 && buffedVoidlord.BaseHealth == 14,
            "the buffed original remains in the deck unchanged");
    }

    private static void RevelerCandidatesAndEdges()
    {
        // No other minion in the deck: spells/weapons are ignored and nothing is summoned.
        var none = NewGame(p1Hand: new[] { Reveler });
        var n1 = none.Player1;
        ClearHand(n1);
        SetDeck(n1, "CS2_029", "CS2_106");
        PlayCard(none, n1, PlayToHand(n1, Reveler), mana: 10);
        var noneReveler = n1.BoardZone.Single();
        int noneDeck = n1.DeckZone.Count;
        Kill(none, noneReveler);
        Check(n1.BoardZone.IsEmpty && n1.DeckZone.Count == noneDeck && noneReveler.Zone == n1.GraveyardZone,
            "no other minion in deck: the Deathrattle summons nothing and leaves the deck untouched");
        Check(n1.DeckZone.All(c => c.Card.Type != CardType.MINION), "non-minion deck cards are not copied");

        // Another copy of Masked Reveler in the deck is "another minion": the copy is a 2/2 Rush Deathrattle Reveler,
        // the second copy stays in the deck, and killing the copy can copy the second copy again (entity-relative).
        var self = NewGame(p1Hand: new[] { Reveler });
        var s1 = self.Player1;
        ClearHand(s1);
        SetDeck(s1, Reveler);
        var secondCopy = s1.DeckZone[0];
        PlayCard(self, s1, PlayToHand(s1, Reveler), mana: 10);
        var firstCopy = s1.BoardZone.Single(m => m.Card.Id == Reveler);
        Kill(self, firstCopy);
        Minion reCopy = s1.BoardZone.GetAll().Single();
        Check(reCopy.Id != firstCopy.Id && reCopy.Id != secondCopy.Id && reCopy.Card.Id == Reveler
            && reCopy.AttackDamage == 2 && reCopy.BaseHealth == 2 && reCopy.Health == 2 && reCopy.IsRush && reCopy.HasDeathrattle,
            "a second Masked Reveler in the deck is copied as a 2/2 Rush Deathrattle body");
        Check(secondCopy.Zone == s1.DeckZone && s1.DeckZone.Count == 1, "the second copy remains in the deck as the original");
        Kill(self, reCopy);
        Minion thirdCopy = s1.BoardZone.GetAll().Single();
        Check(thirdCopy.Id != reCopy.Id && thirdCopy.Id != secondCopy.Id && thirdCopy.Card.Id == Reveler
            && thirdCopy.AttackDamage == 2 && thirdCopy.Health == 2 && secondCopy.Zone == s1.DeckZone && s1.DeckZone.Count == 1,
            "the copied Reveler's own Deathrattle copies another minion in the deck (the surviving second copy)");
        Check(s1.GraveyardZone.Count(c => c.Card.Id == Reveler) == 2, "both dead Revelers are in the graveyard");

        // A full board at resolution blocks the summon. The Reveler is still on the board here (its Deathrattle is
        // triggered without dying, as Play Dead does); a normal death frees the dying minion's own slot first.
        var full = NewGame(p1Hand: new[] { Reveler });
        var f1 = full.Player1;
        ClearHand(f1);
        SetDeck(f1, "FP1_002");
        var creeper = f1.DeckZone[0];
        for (int i = 0; i < 6; i++) PutOnBoard(f1, "CS2_231");
        PlayCard(full, f1, PlayToHand(f1, Reveler), mana: 10);
        var fullReveler = f1.BoardZone.Single(m => m.Card.Id == Reveler);
        Check(f1.BoardZone.IsFull && f1.BoardZone.Count == 7, "fixture board is full with six Wisps and Masked Reveler");
        fullReveler.ActivateTask(PowerActivation.DEATHRATTLE, fromDeath: false);
        full.ProcessTasks();
        Check(f1.BoardZone.IsFull && f1.BoardZone.Count == 7 && f1.BoardZone.All(m => m.Card.Id is "CS2_231" or Reveler),
            "a full board prevents the 2/2 copy from being summoned");
        Check(creeper.Zone == f1.DeckZone && f1.DeckZone.Count == 1, "the deck minion remains in the deck when the board is full");
        // A normal death frees the Reveler's slot first, so the Deathrattle may use that freed slot.
        Kill(full, fullReveler);
        Check(fullReveler.Zone == f1.GraveyardZone && f1.BoardZone.Count == 7 && f1.BoardZone.Count(m => m.Card.Id == "FP1_002") == 1,
            "on a normal death the freed slot lets the 2/2 copy be summoned");

        // Random selection: with two eligible minions of different types, both are possible across seeds and every
        // result is a new 2/2 copy; the chosen card is not removed from the deck.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(p1Hand: new string[0], seed: seed);
            var r1 = random.Player1;
            ClearHand(r1);
            SetDeck(r1, "FP1_002", "CS2_182");
            var source = PutOnBoard(r1, Reveler);
            Kill(random, source);
            Minion chosen = r1.BoardZone.GetAll().Single();
            seen.Add(chosen.Card.Id);
            Check((chosen.Card.Id == "FP1_002" || chosen.Card.Id == "CS2_182") && chosen.AttackDamage == 2
                && chosen.BaseHealth == 2 && chosen.Health == 2 && chosen.Damage == 0,
                "random copy is a 2/2 of an eligible deck minion: " + chosen.Card.Id);
            Check(r1.DeckZone.Count == 2 && r1.DeckZone.Any(c => c.Card.Id == "FP1_002") && r1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "the chosen deck card and the other minion both remain in the deck");
            Check(r1.BoardZone.Count == 1 && r1.BoardZone[0].Id != source.Id, "only the new copy is on the board");
        }
        Check(seen.Count == 2 && seen.Contains("FP1_002") && seen.Contains("CS2_182"),
            "both deck minions were selected across seeded games: " + string.Join(",", seen));

        // Snapshot/clone while the 2/2 copy is on the board: the copy keeps its stats, Taunt and Deathrattle.
        var state = NewGame(p1Hand: new[] { Reveler });
        var t1 = state.Player1;
        ClearHand(t1);
        SetDeck(t1, "LOOT_368", "CS2_182");
        PlayCard(state, t1, PlayToHand(t1, Reveler), mana: 10);
        Kill(state, t1.BoardZone.Single(m => m.Card.Id == Reveler));
        Minion stateCopy = t1.BoardZone.GetAll().Single(m => m.Card.Id == "LOOT_368");
        var snapshot = state.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        Minion restoredCopy = restored.Player1.BoardZone.GetAll().Single(m => m.Card.Id == "LOOT_368");
        Check(restoredCopy.AttackDamage == 2 && restoredCopy.BaseHealth == 2 && restoredCopy.HasTaunt
            && restoredCopy.HasDeathrattle && restored.Player1.DeckZone.Count == 2,
            "snapshot keeps the 2/2 Voidlord copy with Taunt/Deathrattle and both original deck cards");
        var clone = state.CloneExact();
        Minion cloneCopy = clone.Player1.BoardZone.GetAll().Single(m => m.Card.Id == "LOOT_368");
        Check(cloneCopy.AttackDamage == 2 && cloneCopy.BaseHealth == 2 && cloneCopy.HasTaunt && cloneCopy.HasDeathrattle,
            "CloneExact keeps the 2/2 copy state");
        Kill(clone, cloneCopy);
        Check(clone.Player1.BoardZone.GetAll().Count(m => m.Card.Id == "CS2_065") == 3
            && stateCopy.Zone == t1.BoardZone && stateCopy.AttackDamage == 2 && t1.BoardZone.GetAll().Count(m => m.Card.Id == "CS2_065") == 0,
            "the clone's copy resolves its Deathrattle independently while the original board is untouched");
        Kill(restored, restoredCopy);
        Check(restored.Player1.BoardZone.GetAll().Count(m => m.Card.Id == "CS2_065") == 3,
            "the restored game's copy resolves its Deathrattle independently");
    }

    // ------------------------------------------------------------------ RLK_217

    private static void IllusionistCopyAndPlay()
    {
        var game = NewGame(p1Hand: new[] { Illusionist });
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        SetDeck(p1, "LOOT_368", "CS2_182", "CS2_029", "BAR_330", "CATA_527");
        var voidlord = (Minion)p1.DeckZone[0];
        var yeti = p1.DeckZone[1];
        var fireball = p1.DeckZone[2];
        var tusk = p1.DeckZone[3];
        var nespirah = p1.DeckZone[4];
        // Buff the deck minion so the copy's 4/4 stats cannot accidentally come from the original.
        Generic.AddEnchantmentBlock(game, Cards.FromId("ETC_417e"), p1.Hero, voidlord, 5, 5);
        Check(voidlord.AttackDamage == 8 && voidlord.BaseHealth == 14, "fixture Voidlord is buffed to 8/14 in the deck");
        int deckBefore = p1.DeckZone.Count;
        PlayCard(game, p1, PlayToHand(p1, Illusionist), mana: 10);
        var illusionist = p1.BoardZone.Single();
        Check(illusionist.Card.Id == Illusionist && illusionist.AttackDamage == 4 && illusionist.Health == 4 && p1.UsedMana == 4,
            "Scourge Illusionist enters as a 4/4 for 4 mana");
        Kill(game, illusionist);
        Check(illusionist.Zone == p1.GraveyardZone, "Scourge Illusionist died");
        Minion copy = p1.HandZone.OfType<Minion>().Single();
        Check(copy.Card.Id == "LOOT_368" && copy.Id != voidlord.Id, "a new copy of the only Deathrattle minion (Voidlord) was added to hand");
        Check(copy.AttackDamage == 4 && copy.BaseHealth == 4 && copy.Health == 4 && copy.Damage == 0,
            "the copy has 4/4 stats even though the deck Voidlord was buffed to 8/14");
        Check(copy.Cost == 5, "Voidlord copy costs 9-4 = 5: " + copy.Cost);
        Check(copy.HasTaunt && copy.HasDeathrattle && copy.Card.IsRace(Race.DEMON) && copy.Zone == p1.HandZone,
            "the copy keeps Taunt, Demon type and Deathrattle in hand");
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == deckBefore, "only the copy is in hand and the deck count is unchanged");
        Check(voidlord.Zone == p1.DeckZone && voidlord.AttackDamage == 8 && voidlord.BaseHealth == 14,
            "the buffed Voidlord remains in the deck unchanged");
        Check(yeti.Zone == p1.DeckZone && fireball.Zone == p1.DeckZone && tusk.Zone == p1.DeckZone && nespirah.Zone == p1.DeckZone,
            "non-Deathrattle minion, spell, Deathrattle weapon and Deathrattle location are not chosen");
        Check(!p1.HandZone.Any(c => c.Card.Id is "BAR_330" or "CATA_527" or "CS2_182" or "CS2_029"), "no non-minion or non-Deathrattle card was added");

        // The copy is playable for its reduced cost and keeps 4/4 stats and Deathrattle on the board.
        PlayCard(game, p1, copy, mana: 10);
        Check(copy.Zone == p1.BoardZone && p1.UsedMana == 5, "the 4/4 Voidlord copy was played for its discounted 5 mana: " + p1.UsedMana);
        Check(copy.AttackDamage == 4 && copy.Health == 4 && copy.BaseHealth == 4 && copy.HasTaunt && copy.HasDeathrattle,
            "the played copy is a 4/4 Taunt Deathrattle minion on the board");
        // Its Deathrattle still works: it summons three 1/3 Taunt Demons.
        Kill(game, copy);
        Minion[] voidwalkers = p1.BoardZone.GetAll().Where(m => m.Card.Id == "CS2_065").ToArray();
        Check(voidwalkers.Length == 3 && voidwalkers.All(m => m.AttackDamage == 1 && m.Health == 3 && m.HasTaunt),
            "the 4/4 Voidlord copy's death still summons three 1/3 Taunt Demons");
        Check(voidlord.Zone == p1.DeckZone && p1.DeckZone.Count == deckBefore, "the original Voidlord was never removed from the deck");
    }

    private static void IllusionistCostsAndExclusions()
    {
        // Cost floor: a 2-Cost Loot Hoarder copy costs 0, is a 4/4, can be played for free and its Deathrattle draws.
        var lootGame = NewGame(p1Hand: new[] { Illusionist });
        var l1 = lootGame.Player1;
        ClearHand(l1);
        SetDeck(l1, "EX1_096", "CS2_182", "CS2_029");
        PlayCard(lootGame, l1, PlayToHand(l1, Illusionist), mana: 10);
        Kill(lootGame, l1.BoardZone.Single());
        Minion lootCopy = l1.HandZone.OfType<Minion>().Single();
        Check(lootCopy.Card.Id == "EX1_096" && lootCopy.AttackDamage == 4 && lootCopy.BaseHealth == 4 && lootCopy.Cost == 0,
            "Loot Hoarder copy is 4/4 and costs (2-4) floored at 0: " + lootCopy.Cost);
        int handBefore = l1.HandZone.Count;
        int deckBefore = l1.DeckZone.Count;
        PlayCard(lootGame, l1, lootCopy, mana: 0);
        Check(lootCopy.Zone == l1.BoardZone && l1.UsedMana == 0 && l1.HandZone.Count == handBefore - 1,
            "the 0-cost Loot Hoarder copy was played for 0 mana");
        Kill(lootGame, lootCopy);
        Check(lootCopy.Zone == l1.GraveyardZone && l1.HandZone.Count == handBefore && l1.DeckZone.Count == deckBefore - 1,
            "the 4/4 Loot Hoarder copy's Deathrattle drew a card when it died");

        // A 1-Cost Leper Gnome copy also floors at 0 and its Deathrattle deals 2 to the enemy hero.
        var leperGame = NewGame(p1Hand: new[] { Illusionist });
        var g1 = leperGame.Player1;
        var g2 = leperGame.Player2;
        ClearHand(g1);
        SetDeck(g1, "EX1_029", "CS2_182");
        PlayCard(leperGame, g1, PlayToHand(g1, Illusionist), mana: 10);
        Kill(leperGame, g1.BoardZone.Single());
        Minion leperCopy = g1.HandZone.OfType<Minion>().Single();
        Check(leperCopy.Card.Id == "EX1_029" && leperCopy.AttackDamage == 4 && leperCopy.BaseHealth == 4 && leperCopy.Cost == 0,
            "Leper Gnome copy is 4/4 and costs 0");
        PlayCard(leperGame, g1, leperCopy, mana: 10);
        Kill(leperGame, leperCopy);
        Check(g2.Hero.Damage == 2, "the 4/4 Leper Gnome copy's Deathrattle dealt 2 damage to the enemy hero");

        // Exclusions: only "Deathrattle minion" cards qualify. A Deathrattle weapon, a Deathrattle location,
        // a non-Deathrattle minion and a spell are all ignored when no Deathrattle minion is in the deck.
        var none = NewGame(p1Hand: new[] { Illusionist });
        var n1 = none.Player1;
        ClearHand(n1);
        SetDeck(n1, "BAR_330", "CATA_527", "CS2_182", "CS2_029");
        int noneDeck = n1.DeckZone.Count;
        PlayCard(none, n1, PlayToHand(n1, Illusionist), mana: 10);
        Kill(none, n1.BoardZone.Single());
        Check(n1.HandZone.IsEmpty && n1.DeckZone.Count == noneDeck && n1.HandZone.Count == 0,
            "Deathrattle weapon/location, non-Deathrattle minion and spell are not eligible: no card is added");

        // A Deathrattle minion costing more than 4 is eligible (Savannah Highmane 6 -> copy 4/4 costing 2).
        var high = NewGame(p1Hand: new[] { Illusionist });
        var h1 = high.Player1;
        ClearHand(h1);
        SetDeck(h1, "EX1_534", "CS2_182");
        var highmane = h1.DeckZone[0];
        PlayCard(high, h1, PlayToHand(h1, Illusionist), mana: 10);
        Kill(high, h1.BoardZone.Single());
        Minion highCopy = h1.HandZone.OfType<Minion>().Single();
        Check(highCopy.Card.Id == "EX1_534" && highCopy.AttackDamage == 4 && highCopy.BaseHealth == 4 && highCopy.Cost == 2,
            "a 6-Cost Deathrattle minion is eligible and its 4/4 copy costs 6-4 = 2: " + highCopy.Cost);
        Check(highmane.Zone == h1.DeckZone && h1.DeckZone.Count == 2, "the 6-Cost Deathrattle minion stays in the deck");

        // Another copy of Scourge Illusionist in the deck is "another Deathrattle minion": copy it as a 0-Cost 4/4,
        // and the copy's own Deathrattle can copy the surviving second copy again.
        var self = NewGame(p1Hand: new[] { Illusionist });
        var s1 = self.Player1;
        ClearHand(s1);
        SetDeck(s1, Illusionist);
        var second = s1.DeckZone[0];
        PlayCard(self, s1, PlayToHand(s1, Illusionist), mana: 10);
        Kill(self, s1.BoardZone.Single());
        Minion selfCopy = s1.HandZone.OfType<Minion>().Single();
        Check(selfCopy.Card.Id == Illusionist && selfCopy.Id != second.Id && selfCopy.AttackDamage == 4
            && selfCopy.BaseHealth == 4 && selfCopy.Cost == 0 && selfCopy.HasDeathrattle,
            "a second Scourge Illusionist in the deck is copied as a 4/4, 0-Cost Deathrattle minion");
        Check(second.Zone == s1.DeckZone && s1.DeckZone.Count == 1, "the second copy remains in the deck");
        PlayCard(self, s1, selfCopy, mana: 10);
        Kill(self, selfCopy);
        Minion chained = s1.HandZone.OfType<Minion>().Single();
        Check(chained.Card.Id == Illusionist && chained.Id != selfCopy.Id && chained.Id != second.Id
            && chained.AttackDamage == 4 && chained.Cost == 0 && second.Zone == s1.DeckZone && s1.DeckZone.Count == 1,
            "the copied Illusionist's Deathrattle copies the surviving second Illusionist from the deck");
        Check(selfCopy.Zone == s1.GraveyardZone && s1.GraveyardZone.Count(c => c.Card.Id == Illusionist) == 2,
            "the played copy went to the graveyard; its Deathrattle did not consume the deck copy");
    }

    private static void IllusionistRandomBurnState()
    {
        // Multiple eligible Deathrattle minions: selection is random across seeds; the chosen card stays in the
        // deck; every result is a 4/4 with the right reduced cost.
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 24; seed++)
        {
            var random = NewGame(p1Hand: new string[0], seed: seed);
            var r1 = random.Player1;
            ClearHand(r1);
            SetDeck(r1, "EX1_096", "EX1_029", "CS2_182");
            var source = PutOnBoard(r1, Illusionist);
            Kill(random, source);
            Minion chosen = r1.HandZone.OfType<Minion>().Single();
            seen.Add(chosen.Card.Id);
            int expectedCost = chosen.Card.Id == "EX1_029" ? 0 : 0; // 1-4 and 2-4 both floor at 0
            Check((chosen.Card.Id == "EX1_096" || chosen.Card.Id == "EX1_029") && chosen.AttackDamage == 4
                && chosen.BaseHealth == 4 && chosen.Cost == expectedCost && chosen.HasDeathrattle,
                "random copy is a 4/4 Deathrattle minion at reduced cost: " + chosen.Card.Id + "/" + chosen.Cost);
            Check(r1.DeckZone.Count == 3 && r1.DeckZone.Any(c => c.Card.Id == "EX1_096")
                && r1.DeckZone.Any(c => c.Card.Id == "EX1_029") && r1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "both Deathrattle minions and the non-Deathrattle minion remain in the deck");
            Check(r1.HandZone.Count == 1 && r1.BoardZone.IsEmpty, "only the new copy is in hand and the source left the board");
        }
        Check(seen.Count == 2 && seen.Contains("EX1_096") && seen.Contains("EX1_029"),
            "both Deathrattle minions were selected across seeded games: " + string.Join(",", seen));

        // Full hand: the 4/4 copy is burned; the hand stays at 10, the deck original stays, and nothing is added.
        var burn = NewGame(p1Hand: new[] { Illusionist });
        var b1 = burn.Player1;
        ClearHand(b1);
        SetDeck(b1, "LOOT_368", "CS2_182");
        var burnVoidlord = b1.DeckZone[0];
        var sourceOnBoard = PutOnBoard(b1, Illusionist);
        for (int i = 0; i < 10; i++) PlayToHand(b1, "CS2_106");
        Check(b1.HandZone.IsFull && b1.HandZone.Count == 10, "fixture hand is full while Scourge Illusionist is on the board");
        Kill(burn, sourceOnBoard);
        Check(b1.HandZone.Count == 10 && b1.HandZone.All(c => c.Card.Id == "CS2_106" && c.Zone == b1.HandZone),
            "the copy is burned rather than added to a full hand");
        Check(burnVoidlord.Zone == b1.DeckZone && b1.DeckZone.Count == 2, "the original Voidlord remains in the deck after the copy is burned");
        Check(sourceOnBoard.Zone == b1.GraveyardZone, "the source Illusionist is in the graveyard");

        // Snapshot/clone while the 4/4, -4 Cost copy is in hand: stats, cost and Deathrattle survive, and the
        // restored/cloned games can play it for 5 and resolve its Deathrattle independently.
        var state = NewGame(p1Hand: new[] { Illusionist });
        var s1 = state.Player1;
        ClearHand(s1);
        SetDeck(s1, "LOOT_368", "CS2_182");
        PlayCard(state, s1, PlayToHand(s1, Illusionist), mana: 10);
        Kill(state, s1.BoardZone.Single());
        Minion stateCopy = s1.HandZone.OfType<Minion>().Single();
        Check(stateCopy.AttackDamage == 4 && stateCopy.BaseHealth == 4 && stateCopy.Cost == 5, "copy in hand before snapshot");
        var snapshot = state.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var rs1 = restored.Player1;
        Minion restoredCopy = rs1.HandZone.OfType<Minion>().Single();
        Check(restoredCopy.Card.Id == "LOOT_368" && restoredCopy.AttackDamage == 4 && restoredCopy.BaseHealth == 4
            && restoredCopy.Cost == 5 && restoredCopy.HasTaunt && restoredCopy.HasDeathrattle && rs1.DeckZone.Count == 2,
            "snapshot restores the 4/4 copy, its 5 Cost, Taunt/Deathrattle and the original deck cards");
        PlayCard(restored, rs1, restoredCopy, mana: 10);
        Check(rs1.UsedMana == 5 && restoredCopy.Zone == rs1.BoardZone && restoredCopy.AttackDamage == 4,
            "restored game plays the 4/4 copy for 5 mana");
        Kill(restored, restoredCopy);
        Check(rs1.BoardZone.GetAll().Count(m => m.Card.Id == "CS2_065") == 3, "restored copy's Deathrattle summons three Voidwalkers");
        var clone = state.CloneExact();
        var cs1 = clone.Player1;
        Minion cloneCopy = cs1.HandZone.OfType<Minion>().Single();
        Check(cloneCopy.Cost == 5 && cloneCopy.AttackDamage == 4 && cloneCopy.BaseHealth == 4 && cloneCopy.HasDeathrattle,
            "CloneExact copies the 4/4 reduced-cost hand card");
        PlayCard(clone, cs1, cloneCopy, mana: 10);
        Kill(clone, cloneCopy);
        Check(cs1.UsedMana == 5 && cs1.BoardZone.GetAll().Count(m => m.Card.Id == "CS2_065") == 3,
            "clone plays the copy for 5 and resolves its Deathrattle");
        Check(stateCopy.Zone == s1.HandZone && stateCopy.Cost == 5 && stateCopy.AttackDamage == 4
            && s1.BoardZone.IsEmpty && s1.DeckZone.Count == 2,
            "the original game's hand copy and board are untouched by snapshot, restore and clone");
    }
}
