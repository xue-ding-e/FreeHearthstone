using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Wild Warrior armor spells batch:
///   AV_108 Shield Shatter (裂盾一击): Deal $5 damage to all minions. Costs (1) less for each Armor you have.
///   DEEP_010 Aftershocks (余震): Deal $1 damage to all minions, three times. Costs (2) less if you cast a spell last turn.
///   TOY_907 Safety Goggles (安全护目镜): Gain 6 Armor. Costs (0) if you don't have any Armor.
///   YOG_502 Sanitize (清理污染) / YOG_502t (Forged): the first admitted Forge card; the shared Forge mechanic and
///   the full forge-then-cast flow are proved separately by ForgeYogProof (--forge-yog-only).
/// Covers registration identity/admission, dynamic in-hand Cost, actual Mana charged, Spell Damage, deaths and
/// Deathrattles between AoE waves, previous-own-turn spell history (own/opponent, current/last turn, minion/hero
/// power), multiple copies, cost modifiers, and clone/snapshot round trips.
/// </summary>
internal static class WarriorArmorSpellsProof
{
    private const string ShieldShatter = "AV_108";
    private const string Aftershocks = "DEEP_010";
    private const string SafetyGoggles = "TOY_907";
    private const string Sanitize = "YOG_502";
    private const string ForgedSanitize = "YOG_502t";
    private const string VoidWalker = "CS2_065";

    internal static void Run()
    {
        RegistrationAndAdmission();
        ShieldShatterCostsAndCharges();
        ShieldShatterArmorTracking();
        ShieldShatterEffect();
        ShieldShatterSpellDamage();
        ShieldShatterCloneAndSnapshot();
        AftershocksWavesAndDeaths();
        AftershocksSpellDamageWaves();
        AftershocksCostHistory();
        AftershocksOpponentSpellDoesNotCount();
        AftershocksShamanDualClass();
        AftershocksWithoutPowerHistory();
        AftershocksCloneAndSnapshot();
        SafetyGogglesCostsAndCharges();
        SafetyGogglesArmorTracking();
        SafetyGogglesSpellDamageAndCostModifiers();
        SafetyGogglesCloneAndSnapshot();
        Console.WriteLine("PASS warrior-armor-spells: AV_108, DEEP_010, TOY_907 supported (registration/admission, dynamic Cost and charged Mana, "
            + "AoE + Spell Damage, three waves with deaths/Deathrattles between waves, last-turn spell history, cost modifiers, clone/snapshot); "
            + "YOG_502/YOG_502t registered, implemented and admitted on the shared Forge mechanic");
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "WarriorArmorSpells: " + message);

    private static Game NewGame(CardClass heroClass, int seed) => BlackTempleProof.NewGame(heroClass, seed);

    private static IPlayable Hold(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) =>
        (Minion)Entity.FromCard(player, Cards.FromId(cardId), zone: player.BoardZone);

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play of " + card.Card.Id);
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted for " + game.CurrentPlayer.Name);

    // Official 37.2 facts (facts/violet-hold-2026-09.json): the three armor spells, plus the Forge pair.
    private static void RegistrationAndAdmission()
    {
        var shatter = Cards.FromId(ShieldShatter);
        Check(shatter != null && shatter.AssetId == 67193 && shatter.Name == "Shield Shatter" && shatter.Type == CardType.SPELL
            && shatter.Cost == 10 && shatter.Class == CardClass.WARRIOR && shatter.Rarity == Rarity.RARE
            && (int)shatter.Set == 1626 && shatter.Collectible && shatter[GameTag.SPELL_SCHOOL] == 3
            && shatter[GameTag.MULTIPLE_CLASSES] == 0
            && shatter.Text == "[x]Deal $5 damage to all\nminions. Costs (1) less\nfor each Armor you have.",
            "AV_108 exact DBF 67193, 10-cost Warrior Rare Frost spell, Alterac Valley 1626, official facts text");
        Check(shatter.Implemented && shatter.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(67193, out string shatterModule) && shatterModule == ShieldShatter,
            "AV_108 registered as an implemented effect module, excluded from legacy random pools");
        Check(shatter.Power?.PowerTask is DamageTask shatterDamage && shatterDamage.Amount == 5
            && shatterDamage.Type == EntityType.ALLMINIONS && shatterDamage.SpellDmg,
            "AV_108 PowerTask is a spell-damage-scaled 5-damage ALLMINIONS wave");
        Check(shatter.Power?.Aura is AdaptiveCostEffect, "AV_108 carries an adaptive self cost effect");
        Check(WildCatalog.IsPrinting(shatter) && WildCatalog.IsConstructed(ShieldShatter)
            && LocalDecks.IsLegalWildCard(ShieldShatter) && LocalDecks.IsAdmittedWildCard(ShieldShatter)
            && LocalDecks.IsPlayableWildCard(ShieldShatter),
            "AV_108 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(shatter, FormatType.FT_WILD) && !Cards.IsFormatLegal(shatter, FormatType.FT_STANDARD),
            "AV_108 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(shatter, CardClass.WARRIOR)
            && !CardClassRules.IsAllowedInDeck(shatter, CardClass.MAGE),
            "AV_108 is a Warrior-only class spell");

        var deep = Cards.FromId(Aftershocks);
        Check(deep != null && deep.AssetId == 102175 && deep.Name == "Aftershocks" && deep.Type == CardType.SPELL
            && deep.Cost == 4 && deep.Class == CardClass.WARRIOR && deep.Rarity == Rarity.RARE
            && (int)deep.Set == 1892 && deep.Collectible && deep[GameTag.SPELL_SCHOOL] == 4
            && deep[GameTag.MULTIPLE_CLASSES] == 640
            && deep.Text == "Deal $1 damage to all minions, three times. Costs (2) less if you cast a spell last turn.",
            "DEEP_010 exact DBF 102175, 4-cost Rare Nature spell, Wild West 1892, official facts text");
        Check(deep.Implemented && deep.ExcludeFromLegacyRandomPools && deep.ConsumesHistory
            && EffectModules.ByDbfId.TryGetValue(102175, out string deepModule) && deepModule == Aftershocks,
            "DEEP_010 registered as an implemented history-consuming effect module, excluded from legacy random pools");
        Check(deep.Power?.PowerTask is CustomTask && deep.Power?.Aura is AdaptiveCostEffect,
            "DEEP_010 has a custom three-wave task and an adaptive self cost effect");
        Check(WildCatalog.IsPrinting(deep) && WildCatalog.IsConstructed(Aftershocks)
            && LocalDecks.IsLegalWildCard(Aftershocks) && LocalDecks.IsAdmittedWildCard(Aftershocks)
            && LocalDecks.IsPlayableWildCard(Aftershocks),
            "DEEP_010 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(deep, FormatType.FT_WILD) && !Cards.IsFormatLegal(deep, FormatType.FT_STANDARD),
            "DEEP_010 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(deep, CardClass.WARRIOR) && CardClassRules.IsAllowedInDeck(deep, CardClass.SHAMAN)
            && !CardClassRules.IsAllowedInDeck(deep, CardClass.MAGE) && !CardClassRules.IsAllowedInDeck(deep, CardClass.PALADIN),
            "DEEP_010 official dual-class mask 640 is legal in Warrior and Shaman decks only");

        var goggles = Cards.FromId(SafetyGoggles);
        Check(goggles != null && goggles.AssetId == 102407 && goggles.Name == "Safety Goggles" && goggles.Type == CardType.SPELL
            && goggles.Cost == 2 && goggles.Class == CardClass.WARRIOR && goggles.Rarity == Rarity.COMMON
            && (int)goggles.Set == 1897 && goggles.Collectible && goggles[GameTag.SPELL_SCHOOL] == 0
            && goggles[GameTag.MULTIPLE_CLASSES] == 0
            && goggles.Text == "Gain 6 Armor.\nCosts (0) if you don't\nhave any Armor.",
            "TOY_907 exact DBF 102407, 2-cost Warrior Common spell, Whizbang's Workshop 1897, official facts text");
        Check(goggles.Implemented && goggles.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(102407, out string gogglesModule) && gogglesModule == SafetyGoggles,
            "TOY_907 registered as an implemented effect module, excluded from legacy random pools");
        Check(goggles.Power?.PowerTask is ArmorTask && goggles.Power?.Aura is AdaptiveCostEffect,
            "TOY_907 has a 6-Armor task and an adaptive self cost effect");
        Check(WildCatalog.IsPrinting(goggles) && WildCatalog.IsConstructed(SafetyGoggles)
            && LocalDecks.IsLegalWildCard(SafetyGoggles) && LocalDecks.IsAdmittedWildCard(SafetyGoggles)
            && LocalDecks.IsPlayableWildCard(SafetyGoggles),
            "TOY_907 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(goggles, FormatType.FT_WILD) && !Cards.IsFormatLegal(goggles, FormatType.FT_STANDARD),
            "TOY_907 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(goggles, CardClass.WARRIOR)
            && !CardClassRules.IsAllowedInDeck(goggles, CardClass.MAGE),
            "TOY_907 is a Warrior-only class spell");

        // YOG_502 / YOG_502t: Forge is modeled by ForgeRules/ForgeCardTask, so the card and its forged token are admitted.
        var sanitize = Cards.FromId(Sanitize);
        var forged = Cards.FromId(ForgedSanitize);
        Check(sanitize != null && sanitize.AssetId == 100875 && sanitize.Name == "Sanitize" && sanitize.Cost == 4
            && sanitize.Class == CardClass.WARRIOR && sanitize.Rarity == Rarity.COMMON && (int)sanitize.Set == 1858
            && sanitize.Collectible && sanitize.Text == "[x]Deal damage equal to\nyour Armor to all minions.\n<b>Forge:</b> Gain 3 Armor first."
            && sanitize[GameTag.FORGE] == 1 && sanitize[GameTag.FORGES_INTO] == 100876
            && sanitize[GameTag.DECK_ACTION_COST] == 2 && sanitize[GameTag.FORGED] == 0
            && sanitize[GameTag.COLLECTION_RELATED_CARD_DATABASE_ID] == 100876,
            "YOG_502 official DBF 100875 facts include FORGE=2785, FORGES_INTO=100876 and DECK_ACTION_COST=2");
        Check(forged != null && forged.AssetId == 100876 && forged.Name == "Sanitize" && forged.Cost == 4
            && forged.Class == CardClass.WARRIOR && forged.Rarity == Rarity.COMMON && (int)forged.Set == 1858
            && forged.Type == CardType.SPELL && !forged.Collectible && forged[GameTag.FORGED] == 1
            && forged[GameTag.FORGE] == 0 && forged[GameTag.FORGES_INTO] == 0
            && forged.Text == "<b>Forged</b>\nGain 3 Armor, then deal damage equal to your Armor to all minions.",
            "YOG_502t official DBF 100876 facts are the non-collectible FORGED=3011 token with no Forge tags of its own");
        Check(sanitize.Implemented && forged.Implemented && sanitize.ExcludeFromLegacyRandomPools
            && forged.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(100875, out string sanitizeModule) && sanitizeModule == Sanitize
            && EffectModules.ByDbfId.TryGetValue(100876, out string forgedModule) && forgedModule == ForgedSanitize
            && sanitize.Power?.PowerTask is CustomTask && forged.Power?.PowerTask is StateTaskList,
            "YOG_502 and YOG_502t are implemented effect modules, excluded from legacy random pools");
        Check(WildCatalog.IsPrinting(sanitize) && WildCatalog.IsConstructed(Sanitize)
            && !WildCatalog.IsConstructed(ForgedSanitize) && LocalDecks.IsLegalWildCard(Sanitize)
            && LocalDecks.IsAdmittedWildCard(Sanitize) && LocalDecks.IsPlayableWildCard(Sanitize)
            && Cards.IsFormatLegal(sanitize, FormatType.FT_WILD) && !Cards.IsFormatLegal(sanitize, FormatType.FT_STANDARD)
            && !Cards.IsFormatLegal(forged, FormatType.FT_WILD),
            "YOG_502 is admitted to Wild constructed/playability; the forged token stays non-collectible and non-deckable");
        Check(CardClassRules.IsAllowedInDeck(sanitize, CardClass.WARRIOR)
            && !CardClassRules.IsAllowedInDeck(sanitize, CardClass.MAGE),
            "YOG_502 is a Warrior-only class spell");
    }

    private static void ShieldShatterCostsAndCharges()
    {
        var game = NewGame(CardClass.WARRIOR, 41);
        var p = game.Player1;
        var shatter = Hold(p, ShieldShatter);
        Check(shatter.Cost == 10 && shatter[GameTag.COST] == 10, "AV_108 costs 10 with 0 Armor");

        foreach ((int armor, int expected) in new[] { (3, 7), (7, 3), (10, 0), (12, 0) })
        {
            p.Hero.Armor = armor;
            game.AuraUpdate();
            Check(shatter.Cost == expected && shatter[GameTag.COST] == expected,
                $"AV_108 costs {expected} with {armor} Armor (Cost tag follows)");
        }

        p.Hero.Armor = 0;
        game.AuraUpdate();
        Check(shatter.Cost == 10, "AV_108 returns to 10 when Armor is back at 0");
        p.Hero.Armor = 7;
        game.AuraUpdate();
        Check(shatter.Cost == 3, "AV_108 at 3 Cost with 7 Armor");
        p.BaseMana = 10;
        p.UsedMana = 0;
        Play(game, shatter);
        Check(p.UsedMana == 3 && p.RemainingMana == 7 && p.Hero.Armor == 7 && shatter.Zone == p.GraveyardZone,
            "playing AV_108 with 7 Armor charges the current 3 Mana and does not consume Armor");

        // Armor above the printed Cost: floored at 0, and playable with no Mana remaining.
        var freeGame = NewGame(CardClass.WARRIOR, 43);
        var q = freeGame.Player1;
        var freeShatter = Hold(q, ShieldShatter);
        q.Hero.Armor = 12;
        freeGame.AuraUpdate();
        Check(freeShatter.Cost == 0, "AV_108 costs 0 at 12 Armor (not negative)");
        q.UsedMana = 10;
        Check(q.RemainingMana == 0, "fixture has spent all 10 Mana");
        Play(freeGame, freeShatter);
        Check(q.UsedMana == 10 && q.RemainingMana == 0 && q.Hero.Armor == 12
            && freeShatter.Zone == q.GraveyardZone,
            "AV_108 at 12 Armor is playable with 0 remaining Mana, charges 0 and keeps 12 Armor");

        // External cost modifiers stack with the Armor discount, and the final result still floors at 0.
        var modGame = NewGame(CardClass.WARRIOR, 45);
        var m = modGame.Player1;
        var modded = (Playable)Hold(m, ShieldShatter);
        long added = CostRules.AddModifier(modded, EffectOperator.ADD, 3, modGame.Turn);
        m.Hero.Armor = 7;
        modGame.AuraUpdate();
        Check(modded.Cost == 6, "AV_108 combines Armor (7) with another +3 cost modifier: 10 - 7 + 3 = 6");
        long cut = CostRules.AddModifier(modded, EffectOperator.SUB, 2, modGame.Turn);
        modGame.AuraUpdate();
        Check(modded.Cost == 4, "AV_108 stacks a further -2 discount: 10 - 7 + 3 - 2 = 4");
        CostRules.RemoveApplication(modded, added);
        CostRules.RemoveApplication(modded, cut);
        m.Hero.Armor = 12;
        modGame.AuraUpdate();
        Check(modded.Cost == 0, "AV_108 floors at 0 at 12 Armor after other modifiers are removed");
    }

    private static void ShieldShatterArmorTracking()
    {
        // Armor gained by real game actions while AV_108 is held.
        var game = NewGame(CardClass.WARRIOR, 47);
        var p = game.Player1;
        var shatter = Hold(p, ShieldShatter);
        Check(shatter.Cost == 10 && p.Hero.Armor == 0, "fixture: AV_108 at 10 with no Armor");
        Check(game.Process(HeroPowerTask.Any(p)), "Warrior Hero Power (Armor Up!) accepted");
        Check(p.Hero.Armor == 2 && p.UsedMana == 2 && shatter.Cost == 8,
            "Armor Up!'s 2 Armor reduces the held AV_108 from 10 to 8");
        var block = Hold(p, "CORE_EX1_606");
        Check(block.Cost == 2, "Shield Block fixture costs 2");
        Play(game, block);
        Check(p.Hero.Armor == 7 && p.UsedMana == 4 && shatter.Cost == 3,
            "Shield Block's 5 more Armor reduces the held AV_108 from 8 to 3");
        Play(game, shatter);
        Check(p.UsedMana == 7 && p.RemainingMana == 3 && p.Hero.Armor == 7 && shatter.Zone == p.GraveyardZone,
            "AV_108 charges the updated 3 Mana after Armor was gained while held");

        // Armor lost to opponent damage while AV_108 is held: partial loss, then zero.
        var loss = NewGame(CardClass.WARRIOR, 53);
        var r = loss.Player1;
        var o = loss.Player2;
        var held = Hold(r, ShieldShatter);
        Check(loss.Process(HeroPowerTask.Any(r)) && r.Hero.Armor == 2, "Armor Up! gives the defender 2 Armor");
        Play(loss, Hold(r, "CORE_EX1_606"));
        Check(r.Hero.Armor == 7 && held.Cost == 3, "7 Armor while held: AV_108 costs 3");
        EndTurn(loss);
        Check(loss.CurrentPlayer == o, "opponent's turn");
        var fireball1 = Hold(o, "CS2_029");
        var fireball2 = Hold(o, "CS2_029");
        Check(fireball1.Cost == 4 && fireball2.Cost == 4 && o.RemainingMana == 10, "opponent fixture: two 4-Cost Fireballs, 10 Mana");
        Play(loss, fireball1, r.Hero);
        Check(r.Hero.Armor == 1 && r.Hero.Damage == 0 && held.Cost == 9,
            "partial Armor loss from a Fireball (7 -> 1) raises held AV_108 from 3 to 9");
        Play(loss, fireball2, r.Hero);
        Check(r.Hero.Armor == 0 && r.Hero.Damage == 5 && held.Cost == 10,
            "remaining Armor loss (1 -> 0) restores held AV_108 to its printed 10");
        EndTurn(loss);
        Check(loss.CurrentPlayer == r && held.Cost == 10,
            "AV_108 stays at 10 on the controller's next turn with 0 Armor");
    }

    private static void ShieldShatterEffect()
    {
        var game = NewGame(CardClass.WARRIOR, 59);
        var p = game.Player1;
        var o = game.Player2;
        var friendlyOgre = Summon(p, "CS2_200"); // 6/7
        var friendlyGolem = Summon(p, "CS2_186"); // 7/7
        var enemyYeti = Summon(o, "CS2_182"); // 4/5
        var enemyGolem = Summon(o, "CS2_186"); // 7/7
        var hoarder = Summon(o, "EX1_096"); // 2/1, Deathrattle: Draw a card
        var voidlord = Summon(o, "LOOT_368"); // 3/9, Deathrattle: summon three 1/3 Voidwalkers with Taunt
        voidlord.Damage = 4; // exactly 5 Health left, so the single 5-damage wave kills it
        int enemyHandBefore = o.HandZone.Count;
        int enemyDeckBefore = o.DeckZone.Count;
        var shatter = Hold(p, ShieldShatter);
        Check(shatter.Cost == 10 && p.Hero.Armor == 0, "fixture: AV_108 at 10 with 0 Armor");
        Play(game, shatter);

        Check(friendlyOgre.Damage == 5 && friendlyOgre.Health == 2 && friendlyOgre.Zone == p.BoardZone
            && friendlyGolem.Damage == 5 && friendlyGolem.Health == 2 && friendlyGolem.Zone == p.BoardZone,
            "AV_108 deals 5 to friendly minions; 7-Health bodies survive at 2 Health");
        Check(enemyYeti.Zone == o.GraveyardZone && enemyGolem.Damage == 5 && enemyGolem.Health == 2
            && enemyGolem.Zone == o.BoardZone,
            "AV_108 deals 5 to enemy minions; a 5-Health body dies and a 7-Health body survives at 2");
        Check(hoarder.Zone == o.GraveyardZone && o.HandZone.Count == enemyHandBefore + 1
            && o.DeckZone.Count == enemyDeckBefore - 1 && o.HandZone.Any(c => c.Card.Id == "CS2_182"),
            "enemy Loot Hoarder dies and its Deathrattle draws exactly one card");
        Check(voidlord.Zone == o.GraveyardZone, "the 5-Health-remaining Voidlord dies to AV_108");
        var walkers = o.BoardZone.Where(m => m.Card.Id == VoidWalker).ToArray();
        Check(walkers.Length == 3 && walkers.All(m => m.Damage == 0 && m.Health == 3 && m.Zone == o.BoardZone),
            "Voidlord's three Voidwalkers are summoned after the single damage wave and are undamaged");
        Check(p.Hero.Damage == 0 && p.Hero.Armor == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0
            && p.UsedMana == 10 && p.RemainingMana == 0,
            "AV_108 hits minions only (heroes untouched) and charges 10 with 0 Armor");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "AV_108 after resolution");
    }

    private static void ShieldShatterSpellDamage()
    {
        var game = NewGame(CardClass.WARRIOR, 61);
        var p = game.Player1;
        var o = game.Player2;
        var totem = Summon(p, "CS2_052"); // 0/2, Spell Damage +1
        var golem = Summon(p, "CS2_186"); // 7/7
        var ogre = Summon(o, "CS2_200"); // 6/7
        var yeti = Summon(o, "CS2_182"); // 4/5
        Play(game, Hold(p, ShieldShatter));
        Check(totem.Zone == p.GraveyardZone, "the Spell Damage totem takes 6 from AV_108 and dies");
        Check(golem.Damage == 6 && golem.Health == 1 && golem.Zone == p.BoardZone,
            "friendly 7/7 takes $5 + Spell Damage 1 = 6 and survives at 1 Health");
        Check(ogre.Damage == 6 && ogre.Health == 1 && ogre.Zone == o.BoardZone,
            "enemy 6/7 takes 6 and survives at 1 Health");
        Check(yeti.Zone == o.GraveyardZone, "enemy 4/5 dies to 6 damage");
        Check(p.Hero.Damage == 0 && p.Hero.Armor == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0,
            "the spell-damage-scaled AV_108 still hits only minions");
    }

    private static void ShieldShatterCloneAndSnapshot()
    {
        var game = NewGame(CardClass.WARRIOR, 67);
        var p = game.Player1;
        Check(game.Process(HeroPowerTask.Any(p)), "Armor Up! accepted");
        Play(game, Hold(p, "CORE_EX1_606"));
        var shatter = Hold(p, ShieldShatter);
        Check(p.Hero.Armor == 7 && shatter.Cost == 3 && p.UsedMana == 4,
            "fixture: AV_108 held at 3 Cost with 7 Armor and 4 Mana spent");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "AV_108 held at discounted cost", branch =>
        {
            var copy = branch.Player1.HandZone.Single(c => c.Card.Id == ShieldShatter);
            Check(copy.Cost == 3, "cloned/restored AV_108 keeps its computed 3 Cost with 7 Armor");
            Play(branch, copy);
            Check(branch.Player1.UsedMana == 7 && branch.Player1.Hero.Armor == 7
                && copy.Zone == branch.Player1.GraveyardZone,
                "cloned/restored AV_108 is playable for the discounted 3 Mana and keeps Armor");
        });
    }

    private static void AftershocksWavesAndDeaths()
    {
        var game = NewGame(CardClass.WARRIOR, 71);
        var p = game.Player1;
        var o = game.Player2;
        var friendlyOgre = Summon(p, "CS2_200"); // 6/7
        var hoarder = Summon(p, "EX1_096"); // 2/1, Deathrattle: Draw a card
        var enemyYeti = Summon(o, "CS2_182");
        enemyYeti.Health = 3; // dies exactly on the third 1-damage wave
        var enemyGolem = Summon(o, "CS2_186"); // 7/7
        var voidlord = Summon(o, "LOOT_368");
        voidlord.Damage = 8; // 1 Health left: dies on the first wave, summoning three 1/3 Voidwalkers
        var deep = Hold(p, Aftershocks);
        int handBefore = p.HandZone.Count;
        Check(deep.Cost == 4, "no previous-turn spell: DEEP_010 costs 4");
        Play(game, deep);

        Check(p.UsedMana == 4 && p.RemainingMana == 6 && p.Hero.Armor == 0 && deep.Zone == p.GraveyardZone,
            "DEEP_010 charges 4 with no discount");
        Check(friendlyOgre.Damage == 3 && friendlyOgre.Health == 4 && friendlyOgre.Zone == p.BoardZone,
            "friendly 6/7 takes 1 damage three times and survives at 4 Health");
        Check(enemyGolem.Damage == 3 && enemyGolem.Health == 4 && enemyGolem.Zone == o.BoardZone,
            "enemy 7/7 takes 1 damage three times and survives at 4 Health");
        Check(enemyYeti.Zone == o.GraveyardZone, "the 3-Health enemy dies on the third wave");
        Check(hoarder.Zone == p.GraveyardZone && p.HandZone.Count == handBefore
            && p.HandZone.Any(c => c.Card.Id == "CS2_182"),
            "friendly Loot Hoarder dies on wave 1 and draws one card (hand -1 spell +1 drawn card)");
        Check(voidlord.Zone == o.GraveyardZone, "the 1-Health Voidlord dies on the first wave");
        var walkers = o.BoardZone.Where(m => m.Card.Id == VoidWalker).ToArray();
        Check(walkers.Length == 3 && walkers.All(m => m.Damage == 2 && m.Health == 1 && m.Zone == o.BoardZone),
            "Voidlord's three Voidwalkers are summoned after wave 1 and take only the remaining two waves (Damage 2, 1 Health left)");
        Check(p.Hero.Damage == 0 && p.Hero.Armor == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0,
            "DEEP_010's three waves damage minions only");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "DEEP_010 after three waves");
    }

    private static void AftershocksSpellDamageWaves()
    {
        var game = NewGame(CardClass.WARRIOR, 73);
        var p = game.Player1;
        var o = game.Player2;
        var totem = Summon(p, "CS2_052"); // 0/2, Spell Damage +1: dies on the first empowered wave
        var ogre = Summon(p, "CS2_200"); // 6/7
        var golem = Summon(o, "CS2_186"); // 7/7
        var yeti = Summon(o, "CS2_182");
        yeti.Health = 4; // survives three unempowered waves at 1 Health; only the first-wave +1 kills it
        Play(game, Hold(p, Aftershocks));

        Check(totem.Zone == p.GraveyardZone, "the Spell Damage totem dies to the first wave (2 damage)");
        Check(ogre.Damage == 4 && ogre.Health == 3 && ogre.Zone == p.BoardZone
            && golem.Damage == 4 && golem.Health == 3 && golem.Zone == o.BoardZone,
            "Spell Damage applies to wave 1 only after the totem dies: 2 + 1 + 1 = 4 total damage");
        Check(yeti.Zone == o.GraveyardZone,
            "a 4-Health minion dies only because the first wave dealt 2 (Spell Damage rechecked for each wave)");
        Check(p.Hero.Damage == 0 && p.Hero.Armor == 0 && o.Hero.Damage == 0 && o.Hero.Armor == 0,
            "spell-damage-scaled DEEP_010 waves still hit minions only");
    }

    private static void AftershocksCostHistory()
    {
        var game = NewGame(CardClass.WARRIOR, 79);
        var p = game.Player1;
        var o = game.Player2;
        var deep = Hold(p, Aftershocks);
        var twin = Hold(p, Aftershocks);
        Check(deep.Cost == 4 && twin.Cost == 4 && !PoweredUp.IsMet(deep),
            "no previous-turn spell: both DEEP_010 copies cost 4 and are not powered up");

        // Turn 1 (P1): a spell cast this turn must not discount DEEP_010 during the same turn.
        Play(game, Hold(p, "CORE_EX1_606")); // Shield Block (spell)
        Check(p.Hero.Armor == 5 && p.UsedMana == 2, "fixture: P1 cast Shield Block on turn 1");
        Check(deep.Cost == 4 && twin.Cost == 4 && !PoweredUp.IsMet(deep),
            "a spell cast this turn does not discount DEEP_010 yet");
        EndTurn(game);
        Check(game.CurrentPlayer == o, "turn passes to opponent");
        Check(deep.Cost == 2 && twin.Cost == 2 && PoweredUp.IsMet(deep),
            "after P1's spell turn, both copies cost 2 and show powered-up even during the opponent's turn");
        EndTurn(game);
        Check(game.CurrentPlayer == p && deep.Cost == 2 && twin.Cost == 2,
            "the discount persists into P1's next own turn (turn 3)");

        // Multiple copies in the same turn: both cost 2; casting the first spell this turn does not alter the second.
        Check(p.UsedMana == 0 && p.RemainingMana == 10, "P1 turn 3 mana refreshed to 10");
        Play(game, deep);
        Check(p.UsedMana == 2 && twin.Cost == 2 && PoweredUp.IsMet(twin),
            "first DEEP_010 charges 2; casting it this turn does not change the second copy's 2 Cost");
        Play(game, twin);
        Check(p.UsedMana == 4 && p.RemainingMana == 6 && twin.Zone == p.GraveyardZone,
            "second DEEP_010 also charges 2 (4 Mana total); the previous-turn flag is not consumed");

        // A copy created during the opponent's turn still reads P1's last own turn (turn 3, spells cast).
        EndTurn(game);
        Check(game.CurrentPlayer == o, "turn passes to opponent after two DEEP_010 casts");
        var late = Hold(p, Aftershocks);
        Check(late.Cost == 2 && PoweredUp.IsMet(late),
            "a new DEEP_010 copy during P2's turn costs 2 because P1's last own turn had spells");
        EndTurn(game);
        Check(game.CurrentPlayer == p && late.Cost == 2 && PoweredUp.IsMet(late),
            "on P1's turn 5 the spell on P1's previous turn (turn 3) still discounts to 2");

        // P1 turn 5: minion + Hero Power are not spells; this turn's non-spell actions must not refresh the discount.
        Play(game, Hold(p, "CS2_182"));
        Check(p.UsedMana == 4, "fixture: P1 played a minion for 4 Mana on turn 5");
        Check(game.Process(HeroPowerTask.Any(p)), "Armor Up! accepted on turn 5");
        Check(p.UsedMana == 6 && p.Hero.Armor == 7 && late.Cost == 2,
            "minion and Hero Power are not spells; the held DEEP_010 stays at 2 for the rest of turn 5");
        EndTurn(game);
        Check(game.CurrentPlayer == o, "turn passes to opponent after P1's spell-less turn 5");
        Check(late.Cost == 4 && !PoweredUp.IsMet(late),
            "after P1's spell-less turn, DEEP_010 returns to 4 and loses powered-up on the opponent's turn");
        EndTurn(game);
        Check(game.CurrentPlayer == p && late.Cost == 4 && !PoweredUp.IsMet(late),
            "P1's turn 7 also sees no spell on P1's previous turn (turn 5): Cost stays 4");
    }

    private static void AftershocksOpponentSpellDoesNotCount()
    {
        var game = NewGame(CardClass.WARRIOR, 83);
        var p = game.Player1;
        var o = game.Player2;
        var deep = Hold(p, Aftershocks);
        Check(deep.Cost == 4, "fresh P1 DEEP_010 costs 4");
        EndTurn(game);
        Check(game.CurrentPlayer == o && deep.Cost == 4,
            "on P2's turn P1 has no previous-turn spell: still 4");
        Play(game, Hold(o, "CS2_023")); // opponent Arcane Intellect
        Check(deep.Cost == 4 && !PoweredUp.IsMet(deep),
            "opponent's spell cast this turn does not discount P1's DEEP_010");
        EndTurn(game);
        Check(game.CurrentPlayer == p && deep.Cost == 4 && !PoweredUp.IsMet(deep),
            "opponent's spell on the previous turn does not count as P1's spell on turn 3");
        Play(game, Hold(p, "CS2_182")); // P1 only plays a minion; no spell
        Check(deep.Cost == 4 && !PoweredUp.IsMet(deep),
            "P1's minion on turn 3 is not a spell; DEEP_010 stays at 4");
        EndTurn(game);
        Check(game.CurrentPlayer == o, "turn passes to opponent");
        Play(game, Hold(o, "CS2_023")); // opponent casts another spell on turn 4
        Check(deep.Cost == 4 && !PoweredUp.IsMet(deep),
            "opponent's second spell on turn 4 still does not discount P1's DEEP_010");
        EndTurn(game);
        Check(game.CurrentPlayer == p && deep.Cost == 4 && !PoweredUp.IsMet(deep),
            "opponent spells on turns 2 and 4 never count as P1's previous-turn spell");
    }

    private static void AftershocksCloneAndSnapshot()
    {
        var game = NewGame(CardClass.WARRIOR, 89);
        var p = game.Player1;
        var deep = Hold(p, Aftershocks);
        Check(deep.Cost == 4, "fixture: DEEP_010 starts at 4");
        Play(game, Hold(p, "CORE_EX1_606"));
        Check(deep.Cost == 4, "the same-turn Shield Block does not discount yet");
        EndTurn(game);
        Check(deep.Cost == 2, "P1's completed spell on the previous turn discounts to 2");
        EndTurn(game);
        Check(game.CurrentPlayer == p && deep.Cost == 2 && p.UsedMana == 0,
            "fixture: P1 turn with DEEP_010 at 2 and a fresh 10 Mana");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "DEEP_010 previous-turn discount", branch =>
        {
            var held = branch.Player1.HandZone.Single(c => c.Card.Id == Aftershocks);
            Check(held.Cost == 2 && PoweredUp.IsMet(held),
                "clone/snapshot keeps previous-turn spell history, DEEP_010 Cost 2 and powered-up state");
            Play(branch, held);
            Check(branch.Player1.UsedMana == 2 && branch.Player1.RemainingMana == 8
                && held.Zone == branch.Player1.GraveyardZone,
                "clone/snapshot DEEP_010 charges the discounted 2 Mana");
        });
    }

    // Official DEEP_010 is dual-class Shaman/Warrior (classes [SHAMAN, WARRIOR], MULTIPLE_CLASSES 640): a Shaman
    // hero plays it normally for its three waves.
    private static void AftershocksShamanDualClass()
    {
        var game = NewGame(CardClass.SHAMAN, 139);
        var p = game.Player1;
        var o = game.Player2;
        var enemy = Summon(o, "CS2_182"); // 4/5
        var deep = Hold(p, Aftershocks);
        Check(p.HeroClass == CardClass.SHAMAN && deep.Cost == 4,
            "dual-class DEEP_010 in a Shaman hand costs 4 without a previous-turn spell");
        Play(game, deep);
        Check(enemy.Damage == 3 && enemy.Health == 2 && enemy.Zone == o.BoardZone
            && p.UsedMana == 4 && deep.Zone == p.GraveyardZone,
            "a Shaman plays DEEP_010 for 4 Mana and resolves all three 1-damage waves");
    }

    // The last-turn spell ledger is not PowerHistory: the discount must still work when GameConfig.History is false
    // (the history-fact consumer is enrolled by ConsumesHistory, like Torrent).
    private static void AftershocksWithoutPowerHistory()
    {
        var game = BlackTempleProof.NewGame(CardClass.WARRIOR, 137, history: false);
        var p = game.Player1;
        var deep = Hold(p, Aftershocks);
        Check(!game.History && deep.Cost == 4, "history-less game: DEEP_010 starts at 4 without PowerHistory");
        Play(game, Hold(p, "CORE_EX1_606"));
        Check(deep.Cost == 4, "history-less game: a spell cast this turn does not discount yet");
        EndTurn(game);
        Check(deep.Cost == 2 && PoweredUp.IsMet(deep),
            "history-less game: previous-turn spell still discounts DEEP_010 to 2 through the history ledger");
        EndTurn(game);
        Check(p.UsedMana == 0 && deep.Cost == 2, "history-less game: P1 turn 3 has the discounted 2 Cost");
        Play(game, deep);
        Check(p.UsedMana == 2 && p.RemainingMana == 8 && deep.Zone == p.GraveyardZone,
            "history-less game: DEEP_010 charges 2 and resolves");
    }

    private static void SafetyGogglesCostsAndCharges()
    {
        var game = NewGame(CardClass.WARRIOR, 97);
        var p = game.Player1;
        var goggles = Hold(p, SafetyGoggles);
        Check(goggles.Cost == 0 && goggles[GameTag.COST] == 0 && p.Hero.Armor == 0,
            "TOY_907 costs 0 with no Armor");
        p.UsedMana = 10;
        Check(p.RemainingMana == 0, "fixture has spent all 10 Mana");
        Play(game, goggles);
        Check(p.UsedMana == 10 && p.RemainingMana == 0 && p.Hero.Armor == 6 && goggles.Zone == p.GraveyardZone,
            "with 0 Armor TOY_907 is playable with 0 remaining Mana, charges 0 and gains 6 Armor");

        var second = Hold(p, SafetyGoggles);
        Check(second.Cost == 2, "after gaining 6 Armor from the first copy, the next TOY_907 costs 2");
        p.UsedMana = 0;
        Play(game, second);
        Check(p.UsedMana == 2 && p.RemainingMana == 8 && p.Hero.Armor == 12 && second.Zone == p.GraveyardZone,
            "with Armor, TOY_907 charges 2 Mana and gains 6 more Armor (6 -> 12)");
    }

    private static void SafetyGogglesArmorTracking()
    {
        // Armor from the Warrior Hero Power while held: Cost flips 0 -> 2; actual play spends 2 and gains 6.
        var game = NewGame(CardClass.WARRIOR, 101);
        var p = game.Player1;
        var goggles = Hold(p, SafetyGoggles);
        Check(goggles.Cost == 0, "fixture: TOY_907 at 0 with no Armor");
        Check(game.Process(HeroPowerTask.Any(p)), "Armor Up! accepted");
        Check(p.Hero.Armor == 2 && p.UsedMana == 2 && goggles.Cost == 2,
            "Armor Up!'s 2 Armor makes the held TOY_907 cost 2");
        Play(game, goggles);
        Check(p.UsedMana == 4 && p.RemainingMana == 6 && p.Hero.Armor == 8 && goggles.Zone == p.GraveyardZone,
            "TOY_907 charges 2 when the hero already has Hero Power Armor and gains 6 (2 -> 8)");

        // Armor gained by another card, then spent back to 0 by Shellnado: 0 -> 2 -> 0 while held.
        var flow = NewGame(CardClass.WARRIOR, 103);
        var q = flow.Player1;
        var held = Hold(q, SafetyGoggles);
        Check(held.Cost == 0, "fixture: TOY_907 at 0 with no Armor");
        Play(flow, Hold(q, "CORE_EX1_606"));
        Check(q.Hero.Armor == 5 && held.Cost == 2,
            "Shield Block's 5 Armor flips the held TOY_907 from 0 to 2");
        Play(flow, Hold(q, "TLC_601")); // Shellnado: spend up to 5 Armor
        Check(q.Hero.Armor == 0 && held.Cost == 0 && q.UsedMana == 6,
            "Shellnado spends the 5 Armor; the held TOY_907 returns to 0 (6 Mana spent on the other spells)");
        Play(flow, held);
        Check(q.UsedMana == 6 && q.RemainingMana == 4 && q.Hero.Armor == 6 && held.Zone == q.GraveyardZone,
            "once Armor is gone, TOY_907 plays for 0 and gains 6 Armor");
    }

    private static void SafetyGogglesSpellDamageAndCostModifiers()
    {
        // Spell Damage does not alter the Armor gained or the 0-cost check.
        var game = NewGame(CardClass.WARRIOR, 107);
        var p = game.Player1;
        Summon(p, "CS2_052"); // Spell Damage +1
        var goggles = Hold(p, SafetyGoggles);
        Check(goggles.Cost == 0, "Spell Damage does not change TOY_907's 0-cost condition");
        Play(game, goggles);
        Check(p.Hero.Armor == 6 && p.Hero.Damage == 0 && p.UsedMana == 0,
            "TOY_907 gains exactly 6 Armor with Spell Damage +1 on board and charges 0");

        // Cost-setting 0 dominates an additive cost increase only while there is no Armor.
        var mods = NewGame(CardClass.WARRIOR, 109);
        var m = mods.Player1;
        var modded = (Playable)Hold(m, SafetyGoggles);
        long added = CostRules.AddModifier(modded, EffectOperator.ADD, 2, mods.Turn);
        mods.AuraUpdate();
        Check(modded.Cost == 0, "with no Armor, TOY_907's cost-setting 0 applies over a +2 cost modifier");
        m.Hero.Armor = 1;
        mods.AuraUpdate();
        Check(modded.Cost == 4, "with Armor, TOY_907 keeps printed 2 + 2 added cost = 4");
        CostRules.RemoveApplication(modded, added);
        mods.AuraUpdate();
        Check(modded.Cost == 2, "after removing the +2 modifier, TOY_907 costs its printed 2 with Armor");
        long cut = CostRules.AddModifier(modded, EffectOperator.SUB, 1, mods.Turn);
        mods.AuraUpdate();
        Check(modded.Cost == 1, "with Armor, a -1 discount produces 1");
        m.Hero.Armor = 0;
        mods.AuraUpdate();
        Check(modded.Cost == 0, "losing the last Armor restores the cost-setting 0 even with a discount");
        CostRules.RemoveApplication(modded, cut);
        mods.AuraUpdate();
        Check(modded.Cost == 0, "with no Armor and no other modifiers, TOY_907 still costs 0");
    }

    private static void SafetyGogglesCloneAndSnapshot()
    {
        var game = NewGame(CardClass.WARRIOR, 113);
        var p = game.Player1;
        var goggles = Hold(p, SafetyGoggles);
        Check(goggles.Cost == 0, "fixture: TOY_907 at 0 with no Armor");
        Play(game, Hold(p, "CORE_EX1_606"));
        Check(p.Hero.Armor == 5 && goggles.Cost == 2 && p.UsedMana == 2,
            "fixture: TOY_907 held at 2 with 5 Armor and 2 Mana spent");
        BlackTempleProof.VerifyCloneAndSnapshot(game, "TOY_907 held with Armor", branch =>
        {
            var copy = branch.Player1.HandZone.Single(c => c.Card.Id == SafetyGoggles);
            Check(copy.Cost == 2, "cloned/restored TOY_907 keeps its 2 Cost with 5 Armor");
            Play(branch, copy);
            Check(branch.Player1.UsedMana == 4 && branch.Player1.Hero.Armor == 11
                && copy.Zone == branch.Player1.GraveyardZone,
                "cloned/restored TOY_907 charges 2 and gains 6 Armor (5 -> 11)");
        });
    }
}
