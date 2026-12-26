using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Paladin sample-deck support batch:
///   WW_336 棱彩光束 (Prismatic Beam): Deal $3 damage to all enemies. Costs (1) less for each enemy minion.
///   WW_051 决战！ (Showdown!) + WW_051t 歹徒 (Outlaw): Both players summon three 3/3 Outlaws. Give yours Rush.
///   BAR_873 圣礼骑士 (Knight of Anointment): Battlecry: Draw a Holy spell.
///   TID_098 纳迦侍从 (Myrmidon): After you cast a spell on this minion, draw a card.
///   TID_077 光鳐 (Lightray): Taunt. Costs (1) less for each Paladin card you've played this game.
/// Covers registration against the pinned 37.2 facts, Wild admission, dynamic in-hand Cost (enemy board, Paladin
/// card plays, Dormant, multi-class, turns, opponent plays, Hero Power), actual Mana charged, Spell Damage and
/// healing-order effects, Rush/Taunt combat, full boards, target-only triggers, death/counter/redirect, draw
/// filtering/burn, and clone/snapshot round trips.
/// </summary>
internal static class PaladinBatchProof
{
    private const string PrismaticBeam = "WW_336";
    private const string Showdown = "WW_051";
    private const string Outlaw = "WW_051t";
    private const string KnightOfAnointment = "BAR_873";
    private const string Myrmidon = "TID_098";
    private const string Lightray = "TID_077";

    private const string Yeti = "CS2_182";
    private const string Croc = "CS2_120";
    private const string Wisp = "CS2_231";
    private const string Kobold = "CS2_142";
    private const string BlessingOfMight = "CS2_087";
    private const string HandOfProtection = "EX1_371";
    private const string HammerOfWrath = "CS2_094";
    private const string Equality = "EX1_619";
    private const string Fireball = "CS2_029";
    private const string Counterspell = "EX1_287";
    private const string Spellbender = "tt_010";
    private const string WaveOfApathy = "SCH_250";
    private const string GrimestreetSmuggler = "CFM_853";

    private static readonly string[] HolySpells = { HandOfProtection, "CS2_093", "CS2_089" };

    [GroupProof("paladin-batch")]
    internal static void Run()
    {
        RunCase(RegistrationAndAdmission, "registration");
        RunCase(PrismaticBeamCostsAndCharges, "WW_336 costs and charges");
        RunCase(PrismaticBeamDormantEnemy, "WW_336 Dormant enemy");
        RunCase(PrismaticBeamEffectAndSpellDamage, "WW_336 effect and Spell Damage");
        RunCase(PrismaticBeamOpponentSummons, "WW_336 enemy board changes while held");
        RunCase(PrismaticBeamCloneAndSnapshot, "WW_336 clone and snapshot");
        RunCase(ShowdownBoardsAndTokens, "WW_051 boards and token stats");
        RunCase(ShowdownRush, "WW_051 Rush");
        RunCase(ShowdownFullBoards, "WW_051 full boards");
        RunCase(ShowdownCloneAndSnapshot, "WW_051 clone and snapshot");
        RunCase(KnightDrawsHolyOnly, "BAR_873 Holy-only draw");
        RunCase(KnightEdgeCases, "BAR_873 no Holy and empty deck");
        RunCase(KnightBurn, "BAR_873 full-hand burn");
        RunCase(MyrmidonTargetsAndDraw, "TID_098 targeted draw");
        RunCase(MyrmidonScope, "TID_098 target scope");
        RunCase(MyrmidonOpponentCast, "TID_098 opponent cast");
        RunCase(MyrmidonDeathAndCounterspell, "TID_098 death and Counterspell");
        RunCase(MyrmidonSpellbender, "TID_098 Spellbender redirect");
        RunCase(MyrmidonBurn, "TID_098 full-hand burn");
        RunCase(LightrayCostCounting, "TID_077 Paladin-card counting");
        RunCase(LightrayCounteredSpell, "TID_077 countered Paladin spell");
        RunCase(LightrayPlayedBeforeDraw, "TID_077 play before draw");
        RunCase(LightrayChargesFloorAndTaunt, "TID_077 charges, floor and Taunt");
        RunCase(LightrayCloneAndSnapshot, "TID_077 clone and snapshot");
        Console.WriteLine("PASS paladin-batch: WW_336, WW_051 + WW_051t, BAR_873, TID_098, TID_077 supported (registration/admission, "
            + "dynamic Cost and charged Mana, AoE + Spell Damage, token boards/Rush/full boards, Holy-only draw and burn, "
            + "target-only after-cast draw/death/Counter/Spellbender, Paladin-card counting and Taunt, clone/snapshot); "
            + "all five cards are implemented");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("paladin-batch/" + name + ": " + error.Message, error); }
    }

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "PaladinBatch: " + message);

    private static Game NewGame(CardClass p1Class = CardClass.PALADIN, CardClass p2Class = CardClass.MAGE, int seed = 29,
        string[] p1Board = null, string[] p2Board = null, string[] p1Hand = null, string[] p2Hand = null,
        string[] p1Deck = null, string[] p2Deck = null)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray()).Select(Cards.FromId).ToList(),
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
        c.TemporaryMana = 0;
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id));
        Check(task != null && game.Process(task), "legal play: " + card.Card.Id);
    }

    private static bool HasAttackOption(Controller c, Minion attacker, ICharacter target) =>
        c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == target.Id);

    private static void Attack(Game game, Controller c, Minion attacker, ICharacter target)
    {
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == target.Id);
        Check(task != null && game.Process(task), "legal attack: " + attacker.Card.Id);
    }

    private static void EndTurn(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn accepted for " + game.CurrentPlayer.Name);

    private static Minion Summon(Controller c, string id) => Core2026Proof.Summon(c, id);

    private static void Kill(Game game, Minion minion) => Core2026Proof.Kill(game, minion);

    // ------------------------------------------------------------------ registration and admission

    // Official 37.2.0.258741 zhCN names: 棱彩光束 WW_336, 决战！ WW_051, 歹徒 WW_051t, 圣礼骑士 BAR_873,
    // 纳迦侍从 TID_098, 光鳐 TID_077. Engine facts (facts/violet-hold-2026-09.json) carry the printed English names.
    private static void RegistrationAndAdmission()
    {
        var beam = Cards.FromId(PrismaticBeam);
        Check(beam != null && beam.AssetId == 100121 && beam.Id == PrismaticBeam && beam.Name == "Prismatic Beam"
            && beam.Type == CardType.SPELL && beam.Cost == 7 && beam.Class == CardClass.PALADIN
            && beam.Rarity == Rarity.COMMON && (int)beam.Set == 1892 && beam.Collectible
            && beam[GameTag.SPELL_SCHOOL] == 0 && beam[GameTag.MULTIPLE_CLASSES] == 0
            && beam.Text == "[x]Deal $3 damage to all \nenemies. Costs (1) less\nfor each enemy minion.",
            "WW_336 exact DBF 100121, 7-cost Paladin Common spell, Wild West 1892, official facts text");
        Check(beam.Implemented && beam.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(100121, out string beamModule) && beamModule == PrismaticBeam,
            "WW_336 registered as an implemented effect module, excluded from legacy random pools");
        Check(beam.Power?.PowerTask is DamageTask beamDamage && beamDamage.Amount == 3
            && beamDamage.Type == EntityType.ENEMIES && beamDamage.SpellDmg,
            "WW_336 PowerTask is a spell-damage-scaled 3-damage ENEMIES wave");
        Check(beam.Power?.Aura is AdaptiveCostEffect && beam.Power.Trigger == null,
            "WW_336 carries an adaptive self cost effect and no trigger");
        Check(WildCatalog.IsPrinting(beam) && WildCatalog.IsConstructed(PrismaticBeam)
            && LocalDecks.IsLegalWildCard(PrismaticBeam) && LocalDecks.IsAdmittedWildCard(PrismaticBeam)
            && LocalDecks.IsPlayableWildCard(PrismaticBeam),
            "WW_336 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(beam, FormatType.FT_WILD) && !Cards.IsFormatLegal(beam, FormatType.FT_STANDARD),
            "WW_336 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(beam, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(beam, CardClass.MAGE),
            "WW_336 is a Paladin-only class spell");

        var showdown = Cards.FromId(Showdown);
        Check(showdown != null && showdown.AssetId == 101109 && showdown.Id == Showdown && showdown.Name == "Showdown!"
            && showdown.Type == CardType.SPELL && showdown.Cost == 2 && showdown.Class == CardClass.PALADIN
            && showdown.Rarity == Rarity.EPIC && (int)showdown.Set == 1892 && showdown.Collectible
            && showdown[GameTag.SPELL_SCHOOL] == 0 && showdown[GameTag.MULTIPLE_CLASSES] == 0
            && showdown.Text == "Both players summon three 3/3 Outlaws.\nGive yours <b>Rush</b>.",
            "WW_051 exact DBF 101109, 2-cost Paladin Epic spell, Wild West 1892, official facts text");
        Check(showdown.Implemented && showdown.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(101109, out string showdownModule) && showdownModule == Showdown,
            "WW_051 registered as an implemented effect module, excluded from legacy random pools");
        Check(showdown.Power?.PowerTask is CustomTask && showdown.Power.Aura == null && showdown.Power.Trigger == null,
            "WW_051 has its own summon task and no cost aura or trigger");
        Check(showdown.RefTags.TryGetValue(GameTag.RUSH, out int rushReference) && rushReference == 1
            && showdown[GameTag.RUSH] == 0,
            "WW_051 references Rush for the Outlaws it grants; the spell itself is not a Rush card");
        Check(WildCatalog.IsPrinting(showdown) && WildCatalog.IsConstructed(Showdown)
            && LocalDecks.IsLegalWildCard(Showdown) && LocalDecks.IsAdmittedWildCard(Showdown)
            && LocalDecks.IsPlayableWildCard(Showdown),
            "WW_051 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(showdown, FormatType.FT_WILD) && !Cards.IsFormatLegal(showdown, FormatType.FT_STANDARD),
            "WW_051 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(showdown, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(showdown, CardClass.MAGE),
            "WW_051 is a Paladin-only class spell");

        var outlaw = Cards.FromId(Outlaw);
        Check(outlaw != null && outlaw.AssetId == 101431 && outlaw.Id == Outlaw && outlaw.Name == "Outlaw"
            && outlaw.Type == CardType.MINION && outlaw.Cost == 3 && outlaw.ATK == 3 && outlaw.Health == 3
            && outlaw.Class == CardClass.PALADIN && outlaw.Rarity == Rarity.INVALID && (int)outlaw.Set == 1892
            && !outlaw.Collectible && outlaw.Races.Count == 0 && !outlaw.Taunt && !outlaw.Rush
            && outlaw[GameTag.BATTLECRY] == 0 && outlaw[GameTag.TRIGGER_VISUAL] == 0
            && outlaw[GameTag.SPELL_SCHOOL] == 0 && string.IsNullOrEmpty(outlaw.Text),
            "WW_051t exact DBF 101431, non-collectible 3/3 Paladin Outlaw token, Wild West 1892, no text or keywords");
        Check(outlaw.Implemented && outlaw.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(101431, out string outlawModule) && outlawModule == Outlaw,
            "WW_051t registered as an implemented token, excluded from legacy random pools");
        Check(!WildCatalog.IsPrinting(outlaw) && !WildCatalog.IsConstructed(Outlaw)
            && !LocalDecks.IsAdmittedWildCard(Outlaw) && !LocalDecks.IsPlayableWildCard(Outlaw),
            "WW_051t is never a collectible printing or Wild constructed/playable card");

        var knight = Cards.FromId(KnightOfAnointment);
        Check(knight != null && knight.AssetId == 62924 && knight.Id == KnightOfAnointment && knight.Name == "Knight of Anointment"
            && knight.Type == CardType.MINION && knight.Cost == 1 && knight.ATK == 1 && knight.Health == 1
            && knight.Class == CardClass.PALADIN && knight.Rarity == Rarity.COMMON && (int)knight.Set == 1525
            && knight.Collectible && knight.Races.Count == 0 && knight[GameTag.BATTLECRY] == 1
            && knight[GameTag.SPELL_SCHOOL] == 0 && knight[GameTag.MULTIPLE_CLASSES] == 0
            && knight.Text == "<b>Battlecry:</b> Draw a\nHoly spell.",
            "BAR_873 exact DBF 62924, 1-cost 1/1 Paladin Common minion, The Barrens 1525, official facts text");
        Check(knight.Implemented && knight.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(62924, out string knightModule) && knightModule == KnightOfAnointment,
            "BAR_873 registered as an implemented effect module, excluded from legacy random pools");
        Check(knight.Power?.PowerTask != null && knight.Power.Aura == null && knight.Power.Trigger == null,
            "BAR_873 has its own battlecry task and no cost aura or trigger");
        Check(WildCatalog.IsPrinting(knight) && WildCatalog.IsConstructed(KnightOfAnointment)
            && LocalDecks.IsLegalWildCard(KnightOfAnointment) && LocalDecks.IsAdmittedWildCard(KnightOfAnointment)
            && LocalDecks.IsPlayableWildCard(KnightOfAnointment),
            "BAR_873 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(knight, FormatType.FT_WILD) && !Cards.IsFormatLegal(knight, FormatType.FT_STANDARD),
            "BAR_873 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(knight, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(knight, CardClass.MAGE),
            "BAR_873 is a Paladin-only class minion");

        var myrmidon = Cards.FromId(Myrmidon);
        Check(myrmidon != null && myrmidon.AssetId == 73427 && myrmidon.Id == Myrmidon && myrmidon.Name == "Myrmidon"
            && myrmidon.Type == CardType.MINION && myrmidon.Cost == 3 && myrmidon.ATK == 3 && myrmidon.Health == 4
            && myrmidon.Class == CardClass.PALADIN && myrmidon.Rarity == Rarity.COMMON && (int)myrmidon.Set == 1658
            && myrmidon.Collectible && myrmidon.IsRace(Race.NAGA) && myrmidon.Races.Count == 1
            && myrmidon[GameTag.TRIGGER_VISUAL] == 1 && myrmidon[GameTag.BATTLECRY] == 0
            && myrmidon[GameTag.SPELL_SCHOOL] == 0 && myrmidon[GameTag.MULTIPLE_CLASSES] == 0
            && myrmidon.Text == "After you cast a spell on this minion, draw a card.",
            "TID_098 exact DBF 73427, 3-cost 3/4 Paladin Common Naga minion, The Sunken City 1658, official facts text");
        Check(myrmidon.Implemented && myrmidon.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(73427, out string myrmidonModule) && myrmidonModule == Myrmidon,
            "TID_098 registered as an implemented effect module, excluded from legacy random pools");
        Check(myrmidon.Power?.Trigger != null && myrmidon.Power.Trigger.Type == TriggerType.AFTER_CAST
            && myrmidon.Power.PowerTask == null && myrmidon.Power.Aura == null,
            "TID_098 carries only an AFTER_CAST trigger");
        Check(WildCatalog.IsPrinting(myrmidon) && WildCatalog.IsConstructed(Myrmidon)
            && LocalDecks.IsLegalWildCard(Myrmidon) && LocalDecks.IsAdmittedWildCard(Myrmidon)
            && LocalDecks.IsPlayableWildCard(Myrmidon),
            "TID_098 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(myrmidon, FormatType.FT_WILD) && !Cards.IsFormatLegal(myrmidon, FormatType.FT_STANDARD),
            "TID_098 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(myrmidon, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(myrmidon, CardClass.MAGE),
            "TID_098 is a Paladin-only class minion");

        var lightray = Cards.FromId(Lightray);
        Check(lightray != null && lightray.AssetId == 76258 && lightray.Id == Lightray && lightray.Name == "Lightray"
            && lightray.Type == CardType.MINION && lightray.Cost == 9 && lightray.ATK == 5 && lightray.Health == 5
            && lightray.Class == CardClass.PALADIN && lightray.Rarity == Rarity.COMMON && (int)lightray.Set == 1658
            && lightray.Collectible && lightray.Taunt && lightray[GameTag.TAUNT] == 1 && lightray[GameTag.BATTLECRY] == 0
            && lightray.IsRace(Race.ELEMENTAL) && lightray.IsRace(Race.BEAST) && lightray.Races.Count == 2
            && lightray[GameTag.SPELL_SCHOOL] == 0 && lightray[GameTag.MULTIPLE_CLASSES] == 0
            && lightray.Text == "<b>Taunt</b>\nCosts (1) less for each Paladin card you've played this game.",
            "TID_077 exact DBF 76258, 9-cost 5/5 Paladin Common Elemental/Beast minion with Taunt, The Sunken City 1658");
        Check(lightray.Implemented && lightray.ExcludeFromLegacyRandomPools
            && EffectModules.ByDbfId.TryGetValue(76258, out string lightrayModule) && lightrayModule == Lightray,
            "TID_077 registered as an implemented effect module, excluded from legacy random pools");
        Check(lightray.Power?.Aura is AdaptiveCostEffect && lightray.Power.PowerTask == null && lightray.Power.Trigger == null,
            "TID_077 carries only the adaptive self cost effect; Taunt is printed");
        Check(WildCatalog.IsPrinting(lightray) && WildCatalog.IsConstructed(Lightray)
            && LocalDecks.IsLegalWildCard(Lightray) && LocalDecks.IsAdmittedWildCard(Lightray)
            && LocalDecks.IsPlayableWildCard(Lightray),
            "TID_077 is a Wild printing admitted to Wild constructed by engine and plugin gates");
        Check(Cards.IsFormatLegal(lightray, FormatType.FT_WILD) && !Cards.IsFormatLegal(lightray, FormatType.FT_STANDARD),
            "TID_077 legal in Wild, not in the current Standard meta");
        Check(CardClassRules.IsAllowedInDeck(lightray, CardClass.PALADIN) && !CardClassRules.IsAllowedInDeck(lightray, CardClass.MAGE),
            "TID_077 is a Paladin-only class minion");
    }

    // ------------------------------------------------------------------ 棱彩光束 (WW_336)

    private static void PrismaticBeamCostsAndCharges()
    {
        var game = NewGame(seed: 41);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        Check(beam.Cost == 7 && beam[GameTag.COST] == 7, "WW_336 costs 7 with 0 enemy minions");
        Summon(p1, Yeti);
        Summon(p1, Croc);
        Check(beam.Cost == 7, "friendly minions do not discount WW_336");

        var first = Summon(p2, Yeti);
        Check(beam.Cost == 6 && beam[GameTag.COST] == 6, "one enemy minion discounts WW_336 to 6");
        Summon(p2, Croc);
        Summon(p2, Wisp);
        Check(beam.Cost == 4 && beam[GameTag.COST] == 4, "three enemy minions discount WW_336 to 4");
        for (int i = 0; i < 4; i++) Summon(p2, Yeti);
        Check(p2.BoardZone.Count == 7 && beam.Cost == 0 && beam[GameTag.COST] == 0,
            "seven enemy minions reduce WW_336 to 0 (never negative)");
        Kill(game, first);
        Check(p2.BoardZone.Count == 6 && beam.Cost == 1, "destroying one enemy minion restores WW_336 to cost 1");
        BeamChargeGame(3);
        BeamChargeGame(7);
    }

    private static void BeamChargeGame(int enemyCount)
    {
        var game = NewGame(seed: 43 + enemyCount);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        for (int i = 0; i < enemyCount; i++) Summon(p2, Yeti);
        int expected = Math.Max(0, 7 - enemyCount);
        Check(beam.Cost == expected, $"fixture: WW_336 costs {expected} against {enemyCount} enemy minions");
        GiveMana(p1, 10);
        if (expected == 0) p1.UsedMana = 10;
        int manaBefore = p1.UsedMana;
        Play(game, beam);
        Check(beam.Zone == p1.GraveyardZone && p1.UsedMana == manaBefore + expected,
            $"playing WW_336 at {enemyCount} enemy minions charges exactly {expected} Mana");
        Check(p2.Hero.Health == 27 && p2.BoardZone.All(m => m.Damage == 3 || m.Zone != p2.BoardZone),
            "the resolved WW_336 still deals 3 to the enemy hero and enemy minions");
    }

    private static void PrismaticBeamDormantEnemy()
    {
        var game = NewGame(seed: 47);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        var awake = Summon(p2, Yeti);
        var sleeper = Summon(p2, Croc);
        Check(DormantRules.Make(sleeper, 2, "TIME_046e", p2.Hero), "Dormant fixture accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(sleeper.IsDormant && sleeper.Untouchable, "fixture: enemy Croc is Dormant and untouchable");
        Check(beam.Cost == 6, "a Dormant enemy minion does not discount WW_336");
        GiveMana(p1, 10);
        Play(game, beam);
        Check(awake.Damage == 3 && awake.Zone == p2.BoardZone && sleeper.Zone == p2.BoardZone && sleeper.Damage == 0,
            "WW_336 damages the awake enemy minion and skips the Dormant one");
        Check(p2.Hero.Health == 27 && p1.UsedMana == 6, "single awake enemy minion charges 6 and the hero still takes 3");

        var awakeGame = NewGame(seed: 49);
        var a1 = awakeGame.Player1;
        var a2 = awakeGame.Player2;
        ClearHand(a1);
        ClearHand(a2);
        var beam2 = PlayToHand(a1, PrismaticBeam);
        Summon(a2, Yeti);
        var sleeper2 = Summon(a2, Croc);
        DormantRules.Make(sleeper2, 2, "TIME_046e", a2.Hero);
        awakeGame.DeathProcessingAndAuraUpdate();
        Check(beam2.Cost == 6, "fixture: one awake and one Dormant enemy minion");
        DormantRules.Awaken(sleeper2);
        awakeGame.DeathProcessingAndAuraUpdate();
        Check(beam2.Cost == 5, "an awakened enemy minion discounts WW_336 again");

        var stealthGame = NewGame(seed: 50);
        var s1 = stealthGame.Player1;
        var s2 = stealthGame.Player2;
        ClearHand(s1);
        ClearHand(s2);
        var stealthBeam = PlayToHand(s1, PrismaticBeam);
        var stealth = Summon(s2, "EX1_010");
        Check(stealth.HasStealth, "fixture: enemy Worgen Infiltrator has Stealth");
        Check(stealthBeam.Cost == 6, "a Stealthed enemy minion still counts for WW_336's cost");
        GiveMana(s1, 10);
        Play(stealthGame, stealthBeam);
        Check(stealth.Zone == s2.GraveyardZone && s2.Hero.Health == 27 && s1.UsedMana == 6,
            "WW_336 hits and kills the Stealthed 2/1 enemy minion plus the enemy hero");
    }

    private static void PrismaticBeamEffectAndSpellDamage()
    {
        var game = NewGame(seed: 51);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        var ownYeti = Summon(p1, Yeti);
        var ownCroc = Summon(p1, Croc);
        var wisp = Summon(p2, Wisp);
        var croc = Summon(p2, Croc);
        var enemyYeti = Summon(p2, Yeti);
        Check(p2.BoardZone.Count == 3 && beam.Cost == 4, "fixture: three enemy minions, WW_336 costs 4");
        GiveMana(p1, 10);
        Play(game, beam);
        Check(beam.Zone == p1.GraveyardZone && p1.UsedMana == 4, "WW_336 resolves to the graveyard for 4 Mana");
        Check(p2.Hero.Health == 27 && p2.Hero.Damage == 3, "WW_336 deals 3 damage to the enemy hero");
        Check(wisp.Zone == p2.GraveyardZone && croc.Zone == p2.GraveyardZone,
            "the 1/1 Wisp and 2/3 Croc die to 3 damage");
        Check(enemyYeti.Zone == p2.BoardZone && enemyYeti.Damage == 3 && enemyYeti.Health == 2,
            "the 4/5 Yeti survives with 2 Health");
        Check(ownYeti.Damage == 0 && ownCroc.Damage == 0 && p1.Hero.Health == 30 && p1.Hero.Damage == 0,
            "friendly minions and the friendly hero take no damage");

        var sd = NewGame(seed: 53);
        var s1 = sd.Player1;
        var s2 = sd.Player2;
        ClearHand(s1);
        ClearHand(s2);
        var sdBeam = PlayToHand(s1, PrismaticBeam);
        var kobold = Summon(s1, Kobold);
        var sdYeti = Summon(s2, Yeti);
        var sdCroc = Summon(s2, Croc);
        Check(sdBeam.Cost == 5, "Kobold Geomancer gives Spell Damage +1 without affecting the enemy-minion cost");
        GiveMana(s1, 10);
        Play(sd, sdBeam);
        Check(kobold.SpellPower == 1 && s2.Hero.Health == 26 && s1.UsedMana == 5,
            "Spell Damage +1 raises WW_336's hero damage to 4 and only 5 Mana is charged");
        Check(sdYeti.Damage == 4 && sdYeti.Health == 1 && sdCroc.Zone == s2.GraveyardZone,
            "Spell Damage +1 applies to every enemy-minion hit: 4/5 Yeti at 1 Health, 2/3 Croc dead");
        Check(s1.Hero.Health == 30 && kobold.Damage == 0, "the caster and the Spell Damage minion are unharmed");
    }

    private static void PrismaticBeamOpponentSummons()
    {
        var game = NewGame(seed: 55, p2Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        PlayToHand(p2, Croc);
        Check(beam.Cost == 7, "fixture: no enemy minions before the opponent's turn");
        EndTurn(game);
        GiveMana(p2, 10);
        Play(game, InHand(p2, Croc));
        Check(p2.BoardZone.Single().Card.Id == Croc, "opponent played Croc");
        Check(beam.Cost == 6, "a minion the opponent summons while WW_336 is held discounts it immediately");
        EndTurn(game);
        Check(beam.Cost == 6, "the discount persists across turns while the enemy Croc stays in play");
        Kill(game, p2.BoardZone.Single());
        Check(beam.Cost == 7 && p2.BoardZone.IsEmpty, "the enemy minion leaving play restores WW_336 to 7");
        GiveMana(p1, 10);
        Play(game, beam);
        Check(p1.UsedMana == 7 && p2.Hero.Health == 27, "with the board empty again, WW_336 charges 7 and hits the hero");
    }

    private static void PrismaticBeamCloneAndSnapshot()
    {
        var game = NewGame(seed: 57);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var beam = PlayToHand(p1, PrismaticBeam);
        Summon(p2, Yeti);
        Summon(p2, Croc);
        Check(beam.Cost == 5, "fixture: two enemy minions, WW_336 costs 5");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        Check(restored.Player2.BoardZone.Count == 2 && InHand(restored.Player1, PrismaticBeam).Cost == 5,
            "snapshot restores the enemy board and discounted WW_336 cost");
        Summon(restored.Player2, Yeti);
        Check(InHand(restored.Player1, PrismaticBeam).Cost == 4 && beam.Cost == 5,
            "restored game tracks enemy board changes without touching the original");
        GiveMana(restored.Player1, 10);
        Play(restored, InHand(restored.Player1, PrismaticBeam));
        Check(restored.Player1.UsedMana == 4 && restored.Player2.Hero.Health == 27,
            "restored WW_336 charges its discounted 4 Mana");

        var clone = game.CloneExact();
        Check(clone.Player2.BoardZone.Count == 2 && InHand(clone.Player1, PrismaticBeam).Cost == 5,
            "CloneExact copies the enemy board and in-hand WW_336 cost");
        Summon(clone.Player2, Yeti);
        Check(InHand(clone.Player1, PrismaticBeam).Cost == 4 && beam.Cost == 5,
            "clone cost advances independently while the original stays at 5");
        GiveMana(clone.Player1, 10);
        Play(clone, InHand(clone.Player1, PrismaticBeam));
        Check(clone.Player1.UsedMana == 4 && p1.UsedMana == 0 && beam.Zone == p1.HandZone,
            "clone play charges the clone only; the original WW_336 is still in hand");
    }

    // ------------------------------------------------------------------ 决战！ (WW_051) + 歹徒 (WW_051t)

    private static void ShowdownBoardsAndTokens()
    {
        var game = NewGame(seed: 61, p1Board: new[] { Croc }, p2Board: new[] { Yeti, Wisp });
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var spell = PlayToHand(p1, Showdown);
        Check(spell.Cost == 2, "WW_051 costs 2");
        GiveMana(p1, 10);
        Play(game, spell);
        Check(spell.Zone == p1.GraveyardZone && p1.UsedMana == 2, "WW_051 resolves to the graveyard for 2 Mana");
        Check(p1.BoardZone.Count == 4 && p2.BoardZone.Count == 5,
            "both players summon three Outlaws on top of their existing minions");
        Check(p1.BoardZone[0].Card.Id == Croc && p2.BoardZone[0].Card.Id == Yeti && p2.BoardZone[1].Card.Id == Wisp,
            "existing minions keep their board positions");
        var mine = p1.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        var theirs = p2.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        Check(mine.Length == 3 && theirs.Length == 3, "exactly three 歹徒 per player");
        Check(mine.Concat(theirs).All(m => m.AttackDamage == 3 && m.Health == 3 && m.BaseHealth == 3 && m.Damage == 0
                && m.Card.AssetId == 101431 && !m.Card.Collectible && m.Card.Class == CardClass.PALADIN
                && m.Card.Cost == 3 && m.Card.Races.Count == 0 && m.Card.Type == CardType.MINION && !m.HasTaunt),
            "all six Outlaws are undamaged 3/3 Paladin tokens from DBF 101431 with no minion type or Taunt");
        Check(mine.All(m => m.Controller == p1 && m.Zone == p1.BoardZone && m.IsRush && !m.HasCharge
                && m.AttackableByRush && !m.IsExhausted),
            "the caster's 歹徒 enter with Rush and are ready to attack minions this turn");
        Check(theirs.All(m => m.Controller == p2 && m.Zone == p2.BoardZone && !m.IsRush && !m.HasCharge && !m.AttackableByRush),
            "the opponent's 歹徒 have no Rush or Charge");
        Check(p1.BoardZone.Skip(1).All(m => m.Card.Id == Outlaw) && p2.BoardZone.Skip(2).All(m => m.Card.Id == Outlaw),
            "new Outlaws are appended in board order");
    }

    private static void ShowdownRush()
    {
        var game = NewGame(seed: 63, p2Board: new[] { Yeti, Croc });
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, Showdown));
        var mine = p1.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        var theirs = p2.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        Check(mine.Length == 3 && theirs.Length == 3, "fixture: three Outlaws on each side");
        var attacker = mine[0];
        var yeti = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        var croc = p2.BoardZone.Single(m => m.Card.Id == Croc);
        Check(!HasAttackOption(p1, attacker, p2.Hero), "a Rush Outlaw cannot attack the enemy hero on its first turn");
        Check(HasAttackOption(p1, attacker, yeti) && HasAttackOption(p1, attacker, croc)
            && HasAttackOption(p1, attacker, theirs[0]), "a Rush Outlaw can attack any enemy minion immediately");
        Attack(game, p1, attacker, yeti);
        Check(yeti.Damage == 3 && yeti.Zone == p2.BoardZone && attacker.Zone == p1.GraveyardZone,
            "the Rush Outlaw deals 3 combat damage and dies to the 4/5 Yeti");

        var attacker2 = mine[1];
        Attack(game, p1, attacker2, croc);
        Check(croc.Zone == p2.GraveyardZone && attacker2.Zone == p1.BoardZone && attacker2.Damage == 2 && attacker2.Health == 1,
            "the second Rush Outlaw kills the 2/3 Croc and survives at 1 Health");
        Check(p1.Options().All(t => !(t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker2.Id)),
            "an Outlaw may attack only once this turn");

        EndTurn(game);
        var enemyAttacker = theirs[2];
        Check(HasAttackOption(p2, enemyAttacker, p1.Hero), "on their own turn, the opponent's non-Rush Outlaw attacks normally");
        Attack(game, p2, enemyAttacker, p1.Hero);
        Check(p1.Hero.Health == 27 && enemyAttacker.Damage == 0, "the opponent's Outlaw deals 3 damage to the hero");
        EndTurn(game);
        Check(HasAttackOption(p1, attacker2, p2.Hero), "on the next turn, the Rush Outlaw may attack the enemy hero");
        Attack(game, p1, attacker2, p2.Hero);
        Check(p2.Hero.Health == 27 && attacker2.Zone == p1.BoardZone, "the surviving Outlaw's later hero attack deals 3");
    }

    private static void ShowdownFullBoards()
    {
        var oneSlot = NewGame(seed: 65, p1Board: Enumerable.Repeat(Croc, 6).ToArray(), p2Board: new string[0]);
        var a1 = oneSlot.Player1;
        var a2 = oneSlot.Player2;
        ClearHand(a1);
        ClearHand(a2);
        GiveMana(a1, 10);
        Play(oneSlot, PlayToHand(a1, Showdown));
        Check(a1.BoardZone.Count == 7 && a1.BoardZone.Count(m => m.Card.Id == Outlaw) == 1,
            "with six friendly minions, the caster summons only the one Outlaw that fits");
        var last = a1.BoardZone[6];
        Check(last.Card.Id == Outlaw && last.IsRush && last.AttackableByRush, "the single Outlaw that fits still has Rush");
        Check(a2.BoardZone.Count == 3 && a2.BoardZone.All(m => m.Card.Id == Outlaw && !m.IsRush),
            "an empty enemy board still receives all three non-Rush Outlaws");

        var fullOneSide = NewGame(seed: 67, p1Board: Enumerable.Repeat(Croc, 7).ToArray(), p2Board: Enumerable.Repeat(Yeti, 5).ToArray());
        var b1 = fullOneSide.Player1;
        var b2 = fullOneSide.Player2;
        ClearHand(b1);
        ClearHand(b2);
        GiveMana(b1, 10);
        Play(fullOneSide, PlayToHand(b1, Showdown));
        Check(b1.BoardZone.Count == 7 && b1.BoardZone.All(m => m.Card.Id == Croc), "a full friendly board summons no Outlaw");
        Check(b2.BoardZone.Count == 7 && b2.BoardZone.Count(m => m.Card.Id == Outlaw) == 2
            && b2.BoardZone.Take(5).All(m => m.Card.Id == Yeti),
            "the enemy still gets three Outlaws until its own board reaches seven (five Yetis + two Outlaws)");

        var bothFull = NewGame(seed: 69, p1Board: Enumerable.Repeat(Croc, 7).ToArray(), p2Board: Enumerable.Repeat(Yeti, 7).ToArray());
        var c1 = bothFull.Player1;
        var c2 = bothFull.Player2;
        ClearHand(c1);
        ClearHand(c2);
        var spell = PlayToHand(c1, Showdown);
        GiveMana(c1, 10);
        Play(bothFull, spell);
        Check(c1.BoardZone.Count == 7 && c2.BoardZone.Count == 7
            && c1.BoardZone.All(m => m.Card.Id == Croc) && c2.BoardZone.All(m => m.Card.Id == Yeti),
            "with both boards full, WW_051 summons nothing and leaves both boards untouched");
        Check(spell.Zone == c1.GraveyardZone && c1.UsedMana == 2 && c2.Hero.Health == 30 && c1.Hero.Health == 30,
            "the spell still resolves and is spent normally when no Outlaw can enter");
    }

    private static void ShowdownCloneAndSnapshot()
    {
        var game = NewGame(seed: 71, p2Board: new[] { Yeti });
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        GiveMana(p1, 10);
        var spell = PlayToHand(p1, Showdown);
        Play(game, spell);
        var mine = p1.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        Check(mine.Length == 3 && p2.BoardZone.Count(m => m.Card.Id == Outlaw) == 3, "fixture: six Outlaws resolved");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        var restoredMine = restored.Player1.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        var restoredTheirs = restored.Player2.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        Check(restoredMine.Length == 3 && restoredTheirs.Length == 3
            && restoredMine.All(m => m.IsRush && m.AttackableByRush && !m.IsExhausted)
            && restoredTheirs.All(m => !m.IsRush && !m.AttackableByRush),
            "snapshot preserves both boards' Outlaws and their Rush readiness");
        var restoredYeti = restored.Player2.BoardZone.Single(m => m.Card.Id == Yeti);
        Attack(restored, restored.Player1, restoredMine[0], restoredYeti);
        Check(restoredYeti.Damage == 3 && restoredMine[0].Zone == restored.Player1.GraveyardZone
            && mine[0].Zone == p1.BoardZone && p2.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 0,
            "restored Rush Outlaw attacks independently; the original board is unchanged");

        var clone = game.CloneExact();
        var cloneMine = clone.Player1.BoardZone.Where(m => m.Card.Id == Outlaw).ToArray();
        Check(cloneMine.Length == 3 && cloneMine.All(m => m.IsRush && m.AttackableByRush && !m.IsExhausted),
            "CloneExact copies the Outlaws' Rush readiness");
        Attack(clone, clone.Player1, cloneMine[0], clone.Player2.BoardZone.Single(m => m.Card.Id == Yeti));
        Check(mine[0].Zone == p1.BoardZone && cloneMine[0].Zone == clone.Player1.GraveyardZone,
            "the clone's Rush attack leaves the original Outlaw able to attack");
    }

    // ------------------------------------------------------------------ 圣礼骑士 (BAR_873)

    private static void KnightDrawsHolyOnly()
    {
        var game = NewGame(seed: 73);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Yeti, Fireball, "CS2_093", "CS2_023", "CS2_106");
        var knight = (Minion)PlayToHand(p1, KnightOfAnointment);
        Check(knight.Cost == 1 && knight.AttackDamage == 1 && knight.Health == 1, "BAR_873 is a 1-mana 1/1");
        GiveMana(p1, 10);
        Play(game, knight);
        Check(knight.Zone == p1.BoardZone && knight.AttackDamage == 1 && knight.Health == 1 && p1.UsedMana == 1,
            "BAR_873 enters as a 1/1 for 1 Mana");
        var drawn = p1.HandZone.ToArray();
        Check(drawn.Length == 1 && drawn[0].Card.Id == "CS2_093",
            "the battlecry draws the only Holy spell (Consecration) from anywhere in the deck");
        Check(p1.DeckZone.Count == 4 && p1.DeckZone.All(c => c.Card.Id != "CS2_093")
            && p1.DeckZone.Any(c => c.Card.Id == Yeti) && p1.DeckZone.Any(c => c.Card.Id == Fireball)
            && p1.DeckZone.Any(c => c.Card.Id == "CS2_023") && p1.DeckZone.Any(c => c.Card.Id == "CS2_106"),
            "non-Holy minion, Fire spell, Arcane spell and weapon remain in the deck");

        var multi = NewGame(seed: 75);
        var m1 = multi.Player1;
        ClearHand(m1);
        ClearHand(multi.Player2);
        SetDeck(m1, HandOfProtection, Fireball, "CS2_093", "CS2_023", "CS2_089", Yeti);
        GiveMana(m1, 10);
        Play(multi, PlayToHand(m1, KnightOfAnointment));
        var picks = m1.HandZone.ToArray();
        Check(picks.Length == 1 && HolySpells.Contains(picks[0].Card.Id) && picks[0].Card[GameTag.SPELL_SCHOOL] == 5,
            "with three Holy spells in the deck, exactly one Holy spell is drawn: " + string.Join(",", picks.Select(c => c.Card.Id)));
        Check(m1.DeckZone.Count == 5 && m1.DeckZone.Count(c => HolySpells.Contains(c.Card.Id)) == 2
            && m1.DeckZone.Any(c => c.Card.Id == Fireball) && m1.DeckZone.Any(c => c.Card.Id == "CS2_023")
            && m1.DeckZone.Any(c => c.Card.Id == Yeti),
            "the other two Holy spells and every non-Holy card remain after the single draw");
    }

    private static void KnightEdgeCases()
    {
        var none = NewGame(seed: 77);
        var n1 = none.Player1;
        ClearHand(n1);
        ClearHand(none.Player2);
        SetDeck(n1, Yeti, Fireball, "CS2_023", "CS2_106");
        GiveMana(n1, 10);
        Play(none, PlayToHand(n1, KnightOfAnointment));
        Check(n1.HandZone.IsEmpty && n1.DeckZone.Count == 4 && n1.Hero.Health == 30,
            "with no Holy spell in the deck, BAR_873 draws nothing and takes no fatigue");
        Check(n1.BoardZone.Single().Card.Id == KnightOfAnointment && n1.UsedMana == 1,
            "BAR_873 still enters and costs 1 when there is no Holy spell");

        var empty = NewGame(seed: 79);
        var e1 = empty.Player1;
        ClearHand(e1);
        ClearHand(empty.Player2);
        SetDeck(e1);
        GiveMana(e1, 10);
        Play(empty, PlayToHand(e1, KnightOfAnointment));
        Check(e1.HandZone.IsEmpty && e1.DeckZone.Count == 0 && e1.Hero.Health == 30,
            "with an empty deck, BAR_873 draws nothing and takes no fatigue");
    }

    private static void KnightBurn()
    {
        // The battlecry draw uses normal draw rules. Playing BAR_873 from a non-hand zone while the hand is already
        // full lets the Holy spell reach the draw with no free hand slot, so it burns like any other overdrawn card.
        var game = NewGame(seed: 81);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, "CS2_093", Yeti);
        for (int i = 0; i < 10; i++) PlayToHand(p1, Kobold);
        var knight = Entity.FromCard(p1, Cards.FromId(KnightOfAnointment), zone: p1.SetasideZone);
        Check(p1.HandZone.Count == 10 && p1.HandZone.All(c => c.Card.Id == Kobold), "fixture: hand is full of ten non-Holy minions");
        Check(knight.Zone == p1.SetasideZone, "fixture: BAR_873 is staged outside the hand");
        GiveMana(p1, 10);
        Check(Generic.PlayCard(p1, knight, null, -1, 0, skipPrePhase: true), "forced BAR_873 play accepted");
        Check(knight.Zone == p1.BoardZone && p1.UsedMana == 1, "BAR_873 entered the board for 1 Mana");
        Check(p1.HandZone.Count == 10 && p1.HandZone.All(c => c.Card.Id == Kobold),
            "with a full hand the drawn Holy spell does not enter the hand");
        Check(p1.GraveyardZone.Any(c => c.Card.Id == "CS2_093") && p1.DeckZone.Count == 1
            && p1.DeckZone.Single().Card.Id == Yeti,
            "the Holy spell Consecration was drawn from the deck and burned to the graveyard; the Yeti stays in the deck");
        Check(p1.Hero.Health == 30, "burning the drawn Holy spell is not fatigue damage");
    }

    // ------------------------------------------------------------------ 纳迦侍从 (TID_098)

    private static void MyrmidonTargetsAndDraw()
    {
        var game = NewGame(seed: 83);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        var myrmidon = Summon(p1, Myrmidon);
        Check(myrmidon.AttackDamage == 3 && myrmidon.Health == 4 && myrmidon.IsRace(Race.NAGA) && myrmidon.Zone == p1.BoardZone,
            "纳迦侍从 enters as a 3/4 Naga");
        SetDeck(p1, Wisp, Croc, Yeti);
        var hop = PlayToHand(p1, HandOfProtection);
        GiveMana(p1, 10);
        Play(game, hop, myrmidon);
        Check(myrmidon.HasDivineShield && hop.Zone == p1.GraveyardZone, "Hand of Protection resolves on 纳迦侍从");
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == Yeti && p1.DeckZone.Count == 2 && p1.UsedMana == 1,
            "after the spell resolves, 纳迦侍从 draws exactly the top card of the deck");

        var two = NewGame(seed: 85);
        var t1 = two.Player1;
        ClearHand(t1);
        ClearHand(two.Player2);
        var first = Summon(t1, Myrmidon);
        var second = Summon(t1, Myrmidon);
        SetDeck(t1, Croc, Yeti);
        var hop2 = PlayToHand(t1, HandOfProtection);
        GiveMana(t1, 10);
        Play(two, hop2, first);
        Check(first.HasDivineShield && !second.HasDivineShield, "only the targeted 纳迦侍从 gets Divine Shield");
        Check(t1.HandZone.Count == 1 && t1.HandZone[0].Card.Id == Yeti && t1.DeckZone.Count == 1,
            "two 纳迦侍从 on board draw only once: only the targeted copy triggers");
    }

    private static void MyrmidonScope()
    {
        // Spell on another friendly minion: neither 纳迦侍从 is "this minion".
        var other = NewGame(seed: 87);
        var o1 = other.Player1;
        ClearHand(o1);
        ClearHand(other.Player2);
        var myrmidon = Summon(o1, Myrmidon);
        var croc = Summon(o1, Croc);
        SetDeck(o1, Yeti, Croc);
        var hop = PlayToHand(o1, HandOfProtection);
        GiveMana(o1, 10);
        Play(other, hop, croc);
        Check(croc.HasDivineShield && !myrmidon.HasDivineShield, "Hand of Protection on another friendly minion resolves normally");
        Check(o1.HandZone.IsEmpty && o1.DeckZone.Count == 2,
            "casting a spell on another friendly minion does not make 纳迦侍从 draw");

        // Untargeted AoE: Equality changes 纳迦侍从's Health without targeting it.
        var aoe = NewGame(seed: 89);
        var a1 = aoe.Player1;
        ClearHand(a1);
        ClearHand(aoe.Player2);
        var naga = Summon(a1, Myrmidon);
        var ally = Summon(a1, Croc);
        SetDeck(a1, Yeti, Croc);
        var equality = PlayToHand(a1, Equality);
        GiveMana(a1, 10);
        Play(aoe, equality);
        Check(naga.Zone == a1.BoardZone && naga.Health == 1 && ally.Health == 1,
            "Equality affects all minions, including 纳迦侍从, without targeting it");
        Check(a1.HandZone.IsEmpty && a1.DeckZone.Count == 2,
            "an untargeted spell that changes 纳迦侍从 does not trigger the draw");

        // A spell on a different friendly minion followed by the same spell on 纳迦侍从: only the latter draws.
        var follow = NewGame(seed: 91);
        var f1 = follow.Player1;
        ClearHand(f1);
        ClearHand(follow.Player2);
        var target = Summon(f1, Myrmidon);
        var bystander = Summon(f1, Croc);
        SetDeck(f1, Wisp, Croc, Yeti);
        var firstHop = PlayToHand(f1, HandOfProtection);
        var secondHop = PlayToHand(f1, HandOfProtection);
        GiveMana(f1, 10);
        Play(follow, firstHop, bystander);
        Check(f1.HandZone.Count == 1 && f1.DeckZone.Count == 3, "no draw from the spell on the other minion");
        Play(follow, secondHop, target);
        Check(target.HasDivineShield && f1.HandZone.Count == 1 && f1.HandZone[0].Card.Id == Yeti && f1.DeckZone.Count == 2,
            "only the spell actually cast on 纳迦侍从 draws a card");
    }

    private static void MyrmidonOpponentCast()
    {
        var game = NewGame(seed: 93, p2Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var myrmidon = Summon(p1, Myrmidon);
        SetDeck(p1, Yeti, Croc);
        SetDeck(p2, Yeti, Croc);
        var enemyHop = PlayToHand(p2, HandOfProtection);
        EndTurn(game);
        GiveMana(p2, 10);
        Play(game, enemyHop, myrmidon);
        Check(myrmidon.HasDivineShield && enemyHop.Zone == p2.GraveyardZone,
            "the opponent's Hand of Protection resolves on 纳迦侍从");
        Check(p1.HandZone.IsEmpty && p1.DeckZone.Count == 2,
            "an opponent's spell cast on 纳迦侍从 never makes its controller draw");
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Id == Croc && p2.DeckZone.Count == 1
            && p2.DeckZone[0].Card.Id == Yeti,
            "the opponent's own draw is only the turn draw (Croc); the spell on 纳迦侍从 drew nothing for them either");
        EndTurn(game);
        ClearHand(p1);
        SetDeck(p1, Croc, Yeti);
        var ownHop = PlayToHand(p1, HandOfProtection);
        GiveMana(p1, 10);
        Play(game, ownHop, myrmidon);
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == Yeti && p1.DeckZone.Count == 1
            && p1.DeckZone[0].Card.Id == Croc,
            "once its own controller casts a spell on it, 纳迦侍从 draws normally");
    }

    private static void MyrmidonDeathAndCounterspell()
    {
        var dead = NewGame(seed: 95);
        var d1 = dead.Player1;
        ClearHand(d1);
        ClearHand(dead.Player2);
        var victim = Summon(d1, Myrmidon);
        SetDeck(d1, Yeti, Croc);
        var fireball = PlayToHand(d1, Fireball);
        GiveMana(d1, 10);
        Play(dead, fireball, victim);
        Check(victim.Zone == d1.GraveyardZone && fireball.Zone == d1.GraveyardZone,
            "Fireball kills the 3/4 纳迦侍从 during spell resolution");
        Check(d1.HandZone.IsEmpty && d1.DeckZone.Count == 2,
            "a 纳迦侍从 killed by the spell it was targeted with is gone before AFTER_CAST and does not draw");

        // Counterspell: the spell never lands on 纳迦侍从 (Trigger.InvalidateAll clears validated triggers).
        var countered = NewGame(seed: 97);
        var c1 = countered.Player1;
        var c2 = countered.Player2;
        ClearHand(c1);
        ClearHand(c2);
        var naga = Summon(c1, Myrmidon);
        SetDeck(c1, Yeti, Croc);
        var secret = (Spell)Entity.FromCard(c2, Cards.FromId(Counterspell));
        c2.SecretZone.Add(secret);
        secret.Power.Trigger.Activate(secret);
        var hop = PlayToHand(c1, HandOfProtection);
        GiveMana(c1, 10);
        Play(countered, hop, naga);
        Check(c2.SecretZone.IsEmpty && c2.GraveyardZone.Any(c => c.Card.Id == Counterspell && c[GameTag.REVEALED] == 1),
            "Counterspell is revealed and counters Hand of Protection");
        Check(!naga.HasDivineShield && naga.Zone == c1.BoardZone, "the countered spell never gives 纳迦侍从 Divine Shield");
        Check(c1.HandZone.IsEmpty && c1.DeckZone.Count == 2,
            "a Counterspelled spell was not cast on 纳迦侍从 and does not draw");
    }

    private static void MyrmidonSpellbender()
    {
        var game = NewGame(seed: 99);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var naga = Summon(p1, Myrmidon);
        SetDeck(p1, Yeti, Croc);
        var secret = (Spell)Entity.FromCard(p2, Cards.FromId(Spellbender));
        p2.SecretZone.Add(secret);
        secret.Power.Trigger.Activate(secret);
        var hop = PlayToHand(p1, HandOfProtection);
        GiveMana(p1, 10);
        Play(game, hop, naga);
        var decoy = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "tt_010a");
        Check(decoy != null && decoy.HasDivineShield, "Spellbender summons a 1/3 as the new target and it gets Divine Shield");
        Check(!naga.HasDivineShield, "the original target 纳迦侍从 does not get Divine Shield");
        Check(p1.HandZone.IsEmpty && p1.DeckZone.Count == 2,
            "a Spellbendered spell did not resolve on 纳迦侍从, so it does not draw");
    }

    private static void MyrmidonBurn()
    {
        var game = NewGame(seed: 101);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        var naga = Summon(p1, Myrmidon);
        SetDeck(p1, Wisp, Yeti, Croc);
        var hammer = PlayToHand(p1, HammerOfWrath);
        for (int i = 0; i < 9; i++) PlayToHand(p1, Kobold);
        Check(p1.HandZone.Count == 10, "fixture: hand starts full with Hammer of Wrath and nine Kobolds");
        GiveMana(p1, 10);
        Play(game, hammer, naga);
        Check(naga.Damage == 3 && naga.Health == 1 && naga.Zone == p1.BoardZone,
            "Hammer of Wrath damages 纳迦侍从 from 4 to 1 Health without killing it");
        Check(p1.HandZone.Count == 10 && p1.HandZone.Count(c => c.Card.Id == Croc) == 1
            && p1.HandZone.Count(c => c.Card.Id == Kobold) == 9 && p1.HandZone.All(c => c.Card.Id != Yeti),
            "Hammer draws Croc into the last hand slot; 纳迦侍从's draw is burned");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == Wisp,
            "the Yeti drawn by 纳迦侍从 left the deck and the Wisp remains on top");
        Check(p1.GraveyardZone.Count(c => c.Card.Id == Yeti) == 1 && p1.GraveyardZone.Count(c => c.Card.Id == Croc) == 0
            && p1.GraveyardZone.Any(c => c.Card.Id == HammerOfWrath),
            "the burned Yeti and resolved Hammer are in the graveyard; Croc stayed in hand");
        Check(p1.Hero.Health == 30, "burning 纳迦侍从's draw is not fatigue damage");
    }

    // ------------------------------------------------------------------ 光鳐 (TID_077)

    private static void LightrayCostCounting()
    {
        var game = NewGame(seed: 103, p2Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var lightray = PlayToHand(p1, Lightray);
        var buffTarget = Summon(p1, Croc);
        Check(lightray.Cost == 9 && lightray[GameTag.COST] == 9 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 0,
            "光鳐 costs 9 before any Paladin card is played");
        Check(!CardClassRules.IsClassCard(Cards.FromId(Yeti), CardClass.PALADIN)
            && CardClassRules.IsClassCard(Cards.FromId(BlessingOfMight), CardClass.PALADIN)
            && CardClassRules.IsClassCard(Cards.FromId(WaveOfApathy), CardClass.PALADIN)
            && CardClassRules.IsClassCard(Cards.FromId(GrimestreetSmuggler), CardClass.PALADIN),
            "fixture: Yeti is neutral; Blessing of Might is Paladin; Wave of Apathy is Paladin/Priest; Grimestreet Smuggler is tri-class");
        Check(Cards.FromId(WaveOfApathy)[GameTag.MULTIPLE_CLASSES] != 0 && Cards.FromId(GrimestreetSmuggler)[GameTag.MULTI_CLASS_GROUP] != 0,
            "fixture: Wave of Apathy uses the modern class mask and Grimestreet Smuggler the historical multi-class group");

        var neutral = PlayToHand(p1, Yeti);
        GiveMana(p1, 10);
        Play(game, neutral);
        Check(lightray.Cost == 9 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 0,
            "a neutral minion does not reduce 光鳐");

        var might = PlayToHand(p1, BlessingOfMight);
        GiveMana(p1, 10);
        Play(game, might, buffTarget);
        Check(lightray.Cost == 8 && lightray[GameTag.COST] == 8 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 1,
            "one Paladin card played: 光鳐 costs 8");

        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, KnightOfAnointment));
        Check(lightray.Cost == 7 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 2,
            "a Paladin minion counts: 光鳐 costs 7");

        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, WaveOfApathy));
        Check(lightray.Cost == 6 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 3,
            "a modern Paladin/Priest multi-class spell counts: 光鳐 costs 6");

        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, GrimestreetSmuggler));
        Check(lightray.Cost == 5 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 4,
            "a historical Grimy Goons tri-class card counts: 光鳐 costs 5");

        GiveMana(p1, 10);
        Check(game.Process(HeroPowerTask.Any(p1)), "Paladin Hero Power accepted");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 4 && lightray.Cost == 5,
            "the Paladin Hero Power is not a card and does not reduce 光鳐");

        // Opponent's Paladin cards belong to the opponent's count, and the discount is a game-long count.
        var p2Lightray = PlayToHand(p2, Lightray);
        PlayToHand(p2, KnightOfAnointment);
        EndTurn(game);
        Check(p2Lightray.Cost == 9, "the opponent's 光鳐 starts at 9 before they play a Paladin card");
        GiveMana(p2, 10);
        Play(game, InHand(p2, KnightOfAnointment));
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p2) == 1 && p2Lightray.Cost == 8,
            "the opponent's Paladin card discounts only the opponent's 光鳐");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 4 && lightray.Cost == 5 && lightray[GameTag.COST] == 5,
            "the opponent's Paladin play leaves this player's count and 光鳐 cost unchanged");
        EndTurn(game);
        Check(lightray.Cost == 5 && p2Lightray.Cost == 8,
            "across turns, each controller keeps their own Paladin-card count and 光鳐 cost");
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, HandOfProtection), buffTarget);
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 5 && lightray.Cost == 4 && p2Lightray.Cost == 8,
            "a fifth Paladin card reduces only this player's 光鳐 to 4; the opponent's stays at 8");
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, BlessingOfMight), buffTarget);
        Check(lightray.Cost == 3 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 6,
            "the earlier turns' Paladin cards still count later in the game");
    }

    private static void LightrayPlayedBeforeDraw()
    {
        var game = NewGame(seed: 105);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        SetDeck(p1, Croc, Yeti, Lightray);
        var hammer = PlayToHand(p1, HammerOfWrath);
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 3, "fixture: Hammer of Wrath in hand, 光鳐 on top of the deck");
        GiveMana(p1, 10);
        Play(game, hammer, game.Player2.Hero);
        var drawn = p1.HandZone.Single(c => c.Card.Id == Lightray);
        Check(drawn != null && drawn.Zone == p1.HandZone && p1.DeckZone.Count == 2, "Hammer of Wrath drew 光鳐");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 1, "the Hammer of Wrath play is counted");
        Check(drawn.Cost == 8 && drawn[GameTag.COST] == 8,
            "光鳐 drawn during a Paladin spell's resolution counts that spell immediately: 9 - 1 = 8");

        var might = PlayToHand(p1, BlessingOfMight);
        var target = Summon(p1, Croc);
        GiveMana(p1, 10);
        Play(game, might, target);
        Check(drawn.Cost == 7, "the next Paladin card discounts the newly drawn 光鳐 immediately");

        var fresh = NewGame(seed: 107);
        var f1 = fresh.Player1;
        ClearHand(f1);
        ClearHand(fresh.Player2);
        GiveMana(f1, 10);
        Play(fresh, PlayToHand(f1, KnightOfAnointment));
        Play(fresh, PlayToHand(f1, WaveOfApathy));
        GiveMana(f1, 10);
        Play(fresh, PlayToHand(f1, "CS2_097"));
        var late = PlayToHand(f1, Lightray);
        Check(late.Cost == 6 && WildPaladinSupportBatch.PaladinCardsPlayed(f1) == 3,
            "a 光鳐 created in hand after a Paladin minion, spell and weapon already counts all three: 9 - 3 = 6");

        var full = NewGame(seed: 121);
        var g1 = full.Player1;
        ClearHand(g1);
        ClearHand(full.Player2);
        var plain = PlayToHand(g1, Lightray);
        Check(plain.Cost == 9, "a fresh 光鳐 with no Paladin cards played costs the printed 9");
        GiveMana(g1, 10);
        Play(full, plain);
        Check(g1.UsedMana == 9 && g1.RemainingMana == 1 && g1.BoardZone.Single().Card.Id == Lightray
            && g1.BoardZone.Single().HasTaunt,
            "with no Paladin cards played, 光鳐 charges its full printed 9 Mana");
    }

    private static void LightrayCounteredSpell()
    {
        // Same committed-play bookkeeping as GDB_142: a Counterspelled spell is voided and never counted.
        var game = NewGame(seed: 117);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var lightray = PlayToHand(p1, Lightray);
        var target = Summon(p1, Croc);
        var secret = (Spell)Entity.FromCard(p2, Cards.FromId(Counterspell));
        p2.SecretZone.Add(secret);
        secret.Power.Trigger.Activate(secret);
        var might = PlayToHand(p1, BlessingOfMight);
        GiveMana(p1, 10);
        Play(game, might, target);
        Check(p2.SecretZone.IsEmpty && target.AttackDamage == 2 && target.Damage == 0
            && p2.GraveyardZone.Any(c => c.Card.Id == Counterspell && c[GameTag.REVEALED] == 1),
            "Counterspell revealed and countered the Paladin Blessing of Might");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 0 && lightray.Cost == 9 && lightray[GameTag.COST] == 9,
            "a Counterspelled Paladin spell is not counted as played and does not discount 光鳐");
    }

    private static void LightrayChargesFloorAndTaunt()
    {
        var game = NewGame(seed: 109);
        var p1 = game.Player1;
        ClearHand(p1);
        ClearHand(game.Player2);
        var lightray = PlayToHand(p1, Lightray);
        var copy = PlayToHand(p1, Lightray);
        var target = Summon(p1, Croc);
        for (int i = 0; i < 3; i++)
        {
            GiveMana(p1, 10);
            Play(game, PlayToHand(p1, BlessingOfMight), target);
        }
        Check(lightray.Cost == 6 && copy.Cost == 6 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 3,
            "three Paladin cards reduce both held 光鳐 copies to 6");
        GiveMana(p1, 10);
        Play(game, lightray);
        var played = p1.BoardZone.Single(m => m.Card.Id == Lightray);
        Check(played.AttackDamage == 5 && played.Health == 5 && played.HasTaunt
            && played.IsRace(Race.ELEMENTAL) && played.IsRace(Race.BEAST),
            "光鳐 enters as a 5/5 Taunt Elemental/Beast");
        Check(p1.UsedMana == 6 && p1.RemainingMana == 4,
            "playing 光鳐 charges its current 6 Mana cost, not the printed 9");
        Check(copy.Cost == 5 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 4,
            "playing 光鳐 counts as a fourth Paladin card and discounts the copy in hand to 5");

        var floor = NewGame(seed: 111);
        var f1 = floor.Player1;
        ClearHand(f1);
        ClearHand(floor.Player2);
        var free = PlayToHand(f1, Lightray);
        var free2 = PlayToHand(f1, Lightray);
        var fTarget = Summon(f1, Croc);
        GiveMana(f1, 10);
        for (int i = 0; i < 10; i++)
            Play(floor, PlayToHand(f1, BlessingOfMight), fTarget);
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(f1) == 10 && f1.UsedMana == 10 && f1.RemainingMana == 0,
            "fixture: ten 1-Mana Paladin cards played, all 10 Mana spent");
        Check(free.Cost == 0 && free[GameTag.COST] == 0 && free2.Cost == 0,
            "ten Paladin cards reduce 光鳐 to 0, never below zero");
        Play(floor, free);
        Check(f1.UsedMana == 10 && f1.RemainingMana == 0 && f1.BoardZone.Any(m => m.Card.Id == Lightray),
            "a 0-cost 光鳐 is playable with no Mana remaining and charges 0");
        for (int i = 0; i < 2; i++)
        {
            GiveMana(f1, 10);
            Play(floor, PlayToHand(f1, BlessingOfMight), fTarget);
        }
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(f1) == 13 && free2.Cost == 0,
            "additional Paladin cards past ten keep 光鳐 at 0");

        var taunt = NewGame(seed: 113, p2Board: new[] { Yeti });
        var t1 = taunt.Player1;
        var t2 = taunt.Player2;
        ClearHand(t1);
        ClearHand(t2);
        GiveMana(t1, 10);
        Play(taunt, PlayToHand(t1, Lightray));
        var wall = t1.BoardZone.Single(m => m.Card.Id == Lightray);
        Check(wall.HasTaunt && wall.Health == 5, "fixture: 光鳐 on board with Taunt");
        EndTurn(taunt);
        var attacker = t2.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(!HasAttackOption(t2, attacker, t1.Hero) && HasAttackOption(t2, attacker, wall),
            "Taunt forces the enemy Yeti to attack 光鳐 instead of the hero");
        Attack(taunt, t2, attacker, wall);
        Check(attacker.Zone == t2.GraveyardZone && wall.Zone == t1.BoardZone && wall.Damage == 4 && wall.Health == 1,
            "the enemy Yeti dies to 光鳐 and 光鳐 survives with 1 Health");
    }

    private static void LightrayCloneAndSnapshot()
    {
        var game = NewGame(seed: 115);
        var p1 = game.Player1;
        var p2 = game.Player2;
        ClearHand(p1);
        ClearHand(p2);
        var lightray = PlayToHand(p1, Lightray);
        var target = Summon(p1, Croc);
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, BlessingOfMight), target);
        GiveMana(p1, 10);
        Play(game, PlayToHand(p1, KnightOfAnointment));
        PlayToHand(p1, WaveOfApathy);
        Check(lightray.Cost == 7 && WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 2,
            "fixture: two Paladin cards played, 光鳐 costs 7");

        byte[] snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(restored.Player1) == 2
            && InHand(restored.Player1, Lightray).Cost == 7 && InHand(restored.Player1, Lightray)[GameTag.COST] == 7,
            "snapshot restores the Paladin-card counter and discounted 光鳐 cost");
        GiveMana(restored.Player1, 10);
        Play(restored, InHand(restored.Player1, WaveOfApathy));
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(restored.Player1) == 3
            && InHand(restored.Player1, Lightray).Cost == 6,
            "the restored game keeps counting Paladin cards and updates the held 光鳐");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 2 && lightray.Cost == 7,
            "the original game is unaffected by the restored game's play");

        var clone = game.CloneExact();
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(clone.Player1) == 2
            && InHand(clone.Player1, Lightray).Cost == 7,
            "CloneExact copies the counter and discounted 光鳐 cost");
        GiveMana(clone.Player1, 10);
        Play(clone, InHand(clone.Player1, WaveOfApathy));
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(clone.Player1) == 3
            && InHand(clone.Player1, Lightray).Cost == 6,
            "the clone counts Paladin cards independently");
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 2 && lightray.Cost == 7,
            "the original game is unchanged by the clone's Paladin card");
        GiveMana(p1, 10);
        Play(game, InHand(p1, WaveOfApathy));
        Check(WildPaladinSupportBatch.PaladinCardsPlayed(p1) == 3 && lightray.Cost == 6
            && WildPaladinSupportBatch.PaladinCardsPlayed(clone.Player1) == 3,
            "the original continues counting independently after the clone advanced");
    }
}
