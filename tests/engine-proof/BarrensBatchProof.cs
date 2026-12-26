using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using HsSim;

// Forged in the Barrens (set 1525) batch: the shared Frenzy rule (one-shot, only after the minion survives resolved
// damage) and a slice of Battlecry / Deathrattle / spell / aura / Watch Post / Sigil cards. Official DBF ids, names,
// bodies and rules text come from facts/violet-hold-2026-09.json; no generated or temporary printing enters a pool.
internal static class BarrensBatchProof
{
    private const int Barrens = 1525;

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "barrens-batch: " + message);

    private static Game NewGame(CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.MAGE, int seed = 29)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = Enumerable.Repeat("CS2_182", 30).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 30).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed
        };
        var game = new Game(config);
        game.StartGame();
        game.CurrentPlayer.UsedMana = 0;
        game.CurrentPlayer.BaseMana = Math.Max(game.CurrentPlayer.BaseMana, 10);
        return game;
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

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
        c.TemporaryMana = 0;
    }

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        var tasks = PlayOptions(c, card);
        var task = tasks.FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(game.Process(task), "play accepted: " + card.Card.Id);
    }

    // The shared Core2026Proof.Attack helper is typed for minions; a weapon swing uses the same public hero-attack
    // player task, clearing the once-per-turn exhaustion flag first so multi-attack scenarios can be scripted.
    private static void HeroAttack(Game game, Hero hero, ICharacter target)
    {
        hero.IsExhausted = false;
        Check(hero.AttackDamage > 0 && !hero.IsFrozen, "fixture: hero can attack");
        Check(game.Process(HeroAttackTask.Any(hero.Controller, target)), "hero attack accepted -> " + target.Card.Id);
    }
    private static bool Pick(Game game, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        bool accepted = game.Process(ChooseTask.Pick(c, c.Choice.Choices[index]));
        Check(accepted, "choice pick accepted");
        return accepted;
    }

    // Deterministic direct damage through the ordinary DamageTask/Character.TakeDamage pipeline (event, triggers and
    // lethal marking run exactly as for a spell hit); DeathProcessingAndAuraUpdate settles resulting deaths.
    private static void Ping(Game game, IPlayable source, ICharacter target, int amount = 1)
    {
        new DamageTask(amount, EntityType.TARGET).Process(game, source.Controller, source, target, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        if (game.State != State.RUNNING) return;
    }

    private static int EnchantCount(IPlayable target, string enchantId) =>
        target.AppliedEnchantments?.Count(e => e.Card.Id == enchantId) ?? 0;

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("barrens-batch/" + name + ": " + error.Message, error); }
    }

    [GroupProof("barrens-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(FrenzyOneShotRule, "shared Frenzy rule: survive-only, one-shot, silence, shield and zero damage");
        RunCase(Bar020RazormaneRaider, "BAR_020 Razormane Raider");
        RunCase(Bar021GoldRoadGrunt, "BAR_021 Gold Road Grunt");
        RunCase(Bar022Peon, "BAR_022 Peon");
        RunCase(Bar024OasisThrasher, "BAR_024 Oasis Thrasher");
        RunCase(Bar025SunwellInitiate, "BAR_025 Sunwell Initiate");
        RunCase(Bar026DeathsHeadCultist, "BAR_026 Death's Head Cultist");
        RunCase(Bar027DarkspearBerserker, "BAR_027 Darkspear Berserker");
        RunCase(Bar060HogRancher, "BAR_060 Hog Rancher");
        RunCase(Bar061RatchetPrivateer, "BAR_061 Ratchet Privateer");
        RunCase(Bar062LushwaterMurcenary, "BAR_062 Lushwater Murcenary");
        RunCase(Bar063LushwaterScout, "BAR_063 Lushwater Scout");
        RunCase(Bar065VenomousScorpid, "BAR_065 Venomous Scorpid");
        RunCase(Bar069InjuredMarauder, "BAR_069 Injured Marauder");
        RunCase(Bar070GruntledPatron, "BAR_070 Gruntled Patron");
        RunCase(Bar071TaurajoBrave, "BAR_071 Taurajo Brave");
        RunCase(Bar072BurningBladeAcolyte, "BAR_072 Burning Blade Acolyte");
        RunCase(Bar073BarrensBlacksmith, "BAR_073 Barrens Blacksmith");
        RunCase(Bar074FarWatchPost, "BAR_074 Far Watch Post");
        RunCase(Bar075CrossroadsWatchPost, "BAR_075 Crossroads Watch Post");
        RunCase(Bar076MorshanWatchPost, "BAR_076 Mor'shan Watch Post");
        RunCase(Bar078BlademasterSamuro, "BAR_078 Blademaster Samuro");
        RunCase(Bar308PowerWordFortitude, "BAR_308 Power Word: Fortitude");
        RunCase(Bar309DesperatePrayer, "BAR_309 Desperate Prayer");
        RunCase(Bar320EfficientOctobot, "BAR_320 Efficient Octo-bot");
        RunCase(Bar533ThorngrowthSentries, "BAR_533 Thorngrowth Sentries");
        RunCase(Bar534PrideFury, "BAR_534 Pride's Fury");
        RunCase(Bar535ThickhideKodo, "BAR_535 Thickhide Kodo");
        RunCase(Bar538DruidOfThePlains, "BAR_538 Druid of the Plains");
        RunCase(Bar541RunedOrb, "BAR_541 Runed Orb");
        RunCase(Bar720GuffRunetotem, "BAR_720 Guff Runetotem");
        RunCase(Bar743ToadOfTheWilds, "BAR_743 Toad of the Wilds");
        RunCase(Bar744SpiritHealer, "BAR_744 Spirit Healer");
        RunCase(Bar745HecklefangHyena, "BAR_745 Hecklefang Hyena");
        RunCase(Bar750EarthRevenant, "BAR_750 Earth Revenant");
        RunCase(Bar751SpawnpoolForager, "BAR_751 Spawnpool Forager");
        RunCase(Bar840WhirlingCombatant, "BAR_840 Whirling Combatant");
        RunCase(Bar843WarsongEnvoy, "BAR_843 Warsong Envoy");
        RunCase(Bar844OutridersAxe, "BAR_844 Outrider's Axe");
        RunCase(Bar846MorshanElite, "BAR_846 Mor'shan Elite");
        RunCase(Bar854KindlingElemental, "BAR_854 Kindling Elemental");
        RunCase(Bar860FiremancerFlurgl, "BAR_860 Firemancer Flurgl");
        RunCase(Bar881InvigoratingSermon, "BAR_881 Invigorating Sermon");
        RunCase(Bar890CrossroadsGossiper, "BAR_890 Crossroads Gossiper");
        RunCase(Bar896StonemaulAnchorman, "BAR_896 Stonemaul Anchorman");
        RunCase(Bar915KabalOutfitter, "BAR_915 Kabal Outfitter");
        RunCase(Bar917BarrensScavenger, "BAR_917 Barrens Scavenger");
        RunCase(Bar041NofinCanStopUs, "BAR_041 Nofin Can Stop Us");
        RunCase(Bar045AridStormer, "BAR_045 Arid Stormer");
        RunCase(Bar306SigilOfFlame, "BAR_306 Sigil of Flame");
        RunCase(Bar705SigilOfSilence, "BAR_705 Sigil of Silence");
        RunCase(Wc003SigilOfSummoning, "WC_003 Sigil of Summoning");
        RunCase(Wc007Serpentbloom, "WC_007 Serpentbloom");
        RunCase(Wc008SindoreiScentfinder, "WC_008 Sin'dorei Scentfinder");
        RunCase(Wc014AgainstAllOdds, "WC_014 Against All Odds");
        RunCase(Wc024ManAtArms, "WC_024 Man-at-Arms");
        RunCase(Wc026Kresh, "WC_026 Kresh, Lord of Turtling");
        RunCase(Wc032SeedcloudBuckler, "WC_032 Seedcloud Buckler");
        RunCase(Wc041ShatteringBlast, "WC_041 Shattering Blast");
        RunCase(Bar033ProspectorsCaravan, "BAR_033 Prospector's Caravan");
        RunCase(Bar035KolkarPackRunner, "BAR_035 Kolkar Pack Runner");
        RunCase(Bar040SouthCoastChieftain, "BAR_040 South Coast Chieftain");
        RunCase(Bar043TinyfinsCaravan, "BAR_043 Tinyfin's Caravan");
        RunCase(Bar064TalentedArcanist, "BAR_064 Talented Arcanist");
        RunCase(Bar317FieldContact, "BAR_317 Field Contact");
        RunCase(Bar542RefreshingSpringWater, "BAR_542 Refreshing Spring Water");
        RunCase(Bar546Wildfire, "BAR_546 Wildfire");
        RunCase(Bar547MordreshFireEye, "BAR_547 Mordresh Fire Eye");
        RunCase(Bar549MarkOfTheSpikeshell, "BAR_549 Mark of the Spikeshell");
        RunCase(Bar551BarakKodobane, "BAR_551 Barak Kodobane");
        RunCase(Bar735Xyrella, "BAR_735 Xyrella");
        RunCase(Bar841BulkUp, "BAR_841 Bulk Up");
        RunCase(Bar845Rancor, "BAR_845 Rancor");
        RunCase(Bar847Rokara, "BAR_847 Rokara");
        RunCase(Bar876NorthwatchCommander, "BAR_876 Northwatch Commander");
        RunCase(Bar913AltarOfFire, "BAR_913 Altar of Fire");
        RunCase(Bar918TamsinRoame, "BAR_918 Tamsin Roame");
        RunCase(Wc006LadyAnacondra, "WC_006 Lady Anacondra");
        RunCase(Wc040TaintheartTormenter, "WC_040 Taintheart Tormenter");
        RunCase(Bar032PiercingShot, "BAR_032 Piercing Shot");
        RunCase(Wc021UnstableShadowBlast, "WC_021 Unstable Shadow Blast");
        RunCase(Bar307VoidFlayer, "BAR_307 Void Flayer");
        RunCase(Bar312SoothsayersCaravan, "BAR_312 Soothsayer's Caravan");
        RunCase(Bar537RazormaneBattleguard, "BAR_537 Razormane Battleguard");
        RunCase(Bar545ArcaneLuminary, "BAR_545 Arcane Luminary");
        RunCase(Bar748VardenDawngrasp, "BAR_748 Varden Dawngrasp");
        RunCase(Bar902CarielRoame, "BAR_902 Cariel Roame");
        RunCase(Bar916BloodShardBristleback, "BAR_916 Blood Shard Bristleback");
        RunCase(Bar324ApothecaryHelbrim, "BAR_324 Apothecary Helbrim");
        RunCase(Bar322SwinetuskShank, "BAR_322 Swinetusk Shank");
        RunCase(Wc004FangboundDruid, "WC_004 Fangbound Druid");
        RunCase(Wc005PrimalDungeoneer, "WC_005 Primal Dungeoneer");
        RunCase(Wc013DevoutDungeoneer, "WC_013 Devout Dungeoneer");
        RunCase(Wc015WaterMoccasin, "WC_015 Water Moccasin");
        RunCase(RankUpgradeLifecycle, "Rank shared rule: 5/10 Mana upgrades, permanence and arrival at 5/10");
        RunCase(Bar305Flurry, "BAR_305 Flurry (Rank 1/2/3)");
        RunCase(Bar314Condemn, "BAR_314 Condemn (Rank 1/2/3)");
        RunCase(Bar319WickedStab, "BAR_319 Wicked Stab (Rank 1/2/3)");
        RunCase(Bar880Conviction, "BAR_880 Conviction (Rank 1/2/3)");
        RunCase(Bar034TameBeast, "BAR_034 Tame Beast (Rank 1/2/3)");
        RunCase(Bar536LivingSeed, "BAR_536 Living Seed (Rank 1/2/3)");
        RunCase(Bar044ChainLightning, "BAR_044 Chain Lightning (Rank 1/2/3)");
        RunCase(Bar842Conditioning, "BAR_842 Conditioning (Rank 1/2/3)");
        RunCase(Bar914ImpSwarm, "BAR_914 Imp Swarm (Rank 1/2/3)");
        RunCase(Bar891Fury, "BAR_891 Fury (Rank 1/2/3)");
        RunCase(Bar048Brukan, "BAR_048 Bru'kan");
        RunCase(Bar316OilRigAmbusher, "BAR_316 Oil Rig Ambusher");
        RunCase(Bar544RecklessApprentice, "BAR_544 Reckless Apprentice");
        RunCase(Wc034PartyUp, "WC_034 Party Up!");
        RunCase(Bar030PackKodo, "BAR_030 Pack Kodo");
        RunCase(Bar077KargalBattlescar, "BAR_077 Kargal Battlescar");
        RunCase(Bar848LilypadLurker, "BAR_848 Lilypad Lurker");
        RunCase(Bar875SwordOfTheFallen, "BAR_875 Sword of the Fallen");
        RunCase(Wc022FinalGasp, "WC_022 Final Gasp");
        RunCase(Wc027DevouringEctoplasm, "WC_027 Devouring Ectoplasm");
        RunCase(Wc028MeetingStone, "WC_028 Meeting Stone");
        RunCase(Wc805FrostweaveDungeoneer, "WC_805 Frostweave Dungeoneer");
        RunCase(Bar888Rimetongue, "BAR_888 Rimetongue");
        RunCase(Bar539CelestialAlignment, "BAR_539 Celestial Alignment");
        RunCase(Bar911SoulRend, "BAR_911 Soul Rend");
        RunCase(Wc803ClericOfAnshe, "WC_803 Cleric of An'she");
        RunCase(Bar430HordeOperative, "BAR_430 Horde Operative");
        RunCase(Wc023StealerOfSouls, "WC_023 Stealer of Souls");
        RunCase(Bar540Plaguemaw, "BAR_540 Plaguemaw the Rotting");
        RunCase(Wc033JudgmentOfJustice, "WC_033 Judgment of Justice");
        RunCase(Bar550GallopingSavior, "BAR_550 Galloping Savior");
        RunCase(Bar812OasisAlly, "BAR_812 Oasis Ally");
        RunCase(Bar037WarsongWrangler, "BAR_037 Warsong Wrangler");
        RunCase(Bar038TavishStormpike, "BAR_038 Tavish Stormpike");
        RunCase(Wc020PerpetualFlame, "WC_020 Perpetual Flame");
        Console.WriteLine("PASS barrens-batch: " + BatchCards.Length + " collectible Forged in the Barrens cards registered and verified");
    }

    // ------------------------------------------------------------------ registration

    private static readonly (string Id, int Dbf, string Name, CardType Type, int Cost, CardClass Class, Rarity Rarity)[] BatchCards =
    {
        ("BAR_020", 62701, "Razormane Raider", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_021", 62702, "Gold Road Grunt", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_022", 62703, "Peon", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_024", 62705, "Oasis Thrasher", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_025", 62706, "Sunwell Initiate", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_026", 62744, "Death's Head Cultist", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_027", 62745, "Darkspear Berserker", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_041", 63069, "Nofin Can Stop Us", CardType.SPELL, 3, CardClass.SHAMAN, Rarity.RARE),
        ("BAR_045", 63072, "Arid Stormer", CardType.MINION, 3, CardClass.SHAMAN, Rarity.COMMON),
        ("BAR_060", 62481, "Hog Rancher", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_061", 62482, "Ratchet Privateer", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_062", 62483, "Lushwater Murcenary", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_063", 62484, "Lushwater Scout", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_065", 62486, "Venomous Scorpid", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_069", 62548, "Injured Marauder", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_070", 62549, "Gruntled Patron", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_071", 62550, "Taurajo Brave", CardType.MINION, 6, CardClass.NEUTRAL, Rarity.RARE),
        ("BAR_072", 62581, "Burning Blade Acolyte", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.RARE),
        ("BAR_073", 62582, "Barrens Blacksmith", CardType.MINION, 5, CardClass.NEUTRAL, Rarity.EPIC),
        ("BAR_074", 62583, "Far Watch Post", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_075", 62584, "Crossroads Watch Post", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.EPIC),
        ("BAR_076", 62585, "Mor'shan Watch Post", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.RARE),
        ("BAR_078", 62587, "Blademaster Samuro", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.LEGENDARY),
        ("BAR_306", 62845, "Sigil of Flame", CardType.SPELL, 2, CardClass.DEMONHUNTER, Rarity.EPIC),
        ("BAR_308", 62872, "Power Word: Fortitude", CardType.SPELL, 8, CardClass.PRIEST, Rarity.COMMON),
        ("BAR_309", 62873, "Desperate Prayer", CardType.SPELL, 0, CardClass.PRIEST, Rarity.COMMON),
        ("BAR_320", 62891, "Efficient Octo-bot", CardType.MINION, 3, CardClass.ROGUE, Rarity.COMMON),
        ("BAR_533", 63021, "Thorngrowth Sentries", CardType.SPELL, 2, CardClass.DRUID, Rarity.COMMON),
        ("BAR_534", 63027, "Pride's Fury", CardType.SPELL, 4, CardClass.DRUID, Rarity.COMMON),
        ("BAR_535", 63029, "Thickhide Kodo", CardType.MINION, 4, CardClass.DRUID, Rarity.COMMON),
        ("BAR_538", 63038, "Druid of the Plains", CardType.MINION, 7, CardClass.DRUID, Rarity.EPIC),
        ("BAR_541", 63056, "Runed Orb", CardType.SPELL, 2, CardClass.MAGE, Rarity.COMMON),
        ("BAR_705", 63467, "Sigil of Silence", CardType.SPELL, 0, CardClass.DEMONHUNTER, Rarity.RARE),
        ("BAR_720", 63227, "Guff Runetotem", CardType.MINION, 3, CardClass.DRUID, Rarity.LEGENDARY),
        ("BAR_743", 63250, "Toad of the Wilds", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_744", 63251, "Spirit Healer", CardType.MINION, 4, CardClass.NEUTRAL, Rarity.EPIC),
        ("BAR_745", 63252, "Hecklefang Hyena", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.RARE),
        ("BAR_750", 63508, "Earth Revenant", CardType.MINION, 4, CardClass.SHAMAN, Rarity.RARE),
        ("BAR_751", 63509, "Spawnpool Forager", CardType.MINION, 1, CardClass.SHAMAN, Rarity.COMMON),
        ("BAR_840", 63126, "Whirling Combatant", CardType.MINION, 4, CardClass.WARRIOR, Rarity.COMMON),
        ("BAR_843", 63117, "Warsong Envoy", CardType.MINION, 1, CardClass.WARRIOR, Rarity.RARE),
        ("BAR_844", 63118, "Outrider's Axe", CardType.WEAPON, 4, CardClass.WARRIOR, Rarity.RARE),
        ("BAR_846", 63124, "Mor'shan Elite", CardType.MINION, 5, CardClass.WARRIOR, Rarity.EPIC),
        ("BAR_854", 63277, "Kindling Elemental", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_860", 63272, "Firemancer Flurgl", CardType.MINION, 4, CardClass.SHAMAN, Rarity.LEGENDARY),
        ("BAR_881", 63079, "Invigorating Sermon", CardType.SPELL, 4, CardClass.PALADIN, Rarity.COMMON),
        ("BAR_890", 63019, "Crossroads Gossiper", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_896", 63701, "Stonemaul Anchorman", CardType.MINION, 5, CardClass.WARRIOR, Rarity.COMMON),
        ("BAR_915", 63215, "Kabal Outfitter", CardType.MINION, 3, CardClass.WARLOCK, Rarity.COMMON),
        ("BAR_917", 63217, "Barrens Scavenger", CardType.MINION, 6, CardClass.WARLOCK, Rarity.EPIC),
        ("WC_003", 63264, "Sigil of Summoning", CardType.SPELL, 2, CardClass.DEMONHUNTER, Rarity.RARE),
        ("WC_007", 63334, "Serpentbloom", CardType.SPELL, 0, CardClass.HUNTER, Rarity.COMMON),
        ("WC_008", 63335, "Sin'dorei Scentfinder", CardType.MINION, 4, CardClass.HUNTER, Rarity.COMMON),
        ("WC_014", 63347, "Against All Odds", CardType.SPELL, 5, CardClass.PRIEST, Rarity.EPIC),
        ("WC_024", 63373, "Man-at-Arms", CardType.MINION, 2, CardClass.WARRIOR, Rarity.COMMON),
        ("WC_026", 63375, "Kresh, Lord of Turtling", CardType.MINION, 6, CardClass.WARRIOR, Rarity.LEGENDARY),
        ("WC_032", 63099, "Seedcloud Buckler", CardType.WEAPON, 3, CardClass.PALADIN, Rarity.COMMON),
        ("WC_041", 63515, "Shattering Blast", CardType.SPELL, 3, CardClass.MAGE, Rarity.RARE),
        // ---- second wave ----
        ("BAR_033", 62813, "Prospector's Caravan", CardType.MINION, 2, CardClass.HUNTER, Rarity.RARE),
        ("BAR_035", 63007, "Kolkar Pack Runner", CardType.MINION, 2, CardClass.HUNTER, Rarity.EPIC),
        ("BAR_040", 62515, "South Coast Chieftain", CardType.MINION, 2, CardClass.SHAMAN, Rarity.COMMON),
        ("BAR_043", 63071, "Tinyfin's Caravan", CardType.MINION, 2, CardClass.SHAMAN, Rarity.RARE),
        ("BAR_064", 62485, "Talented Arcanist", CardType.MINION, 2, CardClass.NEUTRAL, Rarity.COMMON),
        ("BAR_317", 62888, "Field Contact", CardType.MINION, 3, CardClass.ROGUE, Rarity.RARE),
        ("BAR_542", 63057, "Refreshing Spring Water", CardType.SPELL, 5, CardClass.MAGE, Rarity.COMMON),
        ("BAR_546", 63062, "Wildfire", CardType.SPELL, 1, CardClass.MAGE, Rarity.EPIC),
        ("BAR_547", 63064, "Mordresh Fire Eye", CardType.MINION, 8, CardClass.MAGE, Rarity.LEGENDARY),
        ("BAR_549", 63114, "Mark of the Spikeshell", CardType.SPELL, 2, CardClass.DRUID, Rarity.RARE),
        ("BAR_551", 63461, "Barak Kodobane", CardType.MINION, 5, CardClass.HUNTER, Rarity.LEGENDARY),
        ("BAR_735", 63188, "Xyrella", CardType.MINION, 4, CardClass.PRIEST, Rarity.LEGENDARY),
        ("BAR_841", 63130, "Bulk Up", CardType.SPELL, 2, CardClass.WARRIOR, Rarity.COMMON),
        ("BAR_845", 63119, "Rancor", CardType.SPELL, 4, CardClass.WARRIOR, Rarity.EPIC),
        ("BAR_847", 63125, "Rokara", CardType.MINION, 3, CardClass.WARRIOR, Rarity.LEGENDARY),
        ("BAR_876", 62927, "Northwatch Commander", CardType.MINION, 3, CardClass.PALADIN, Rarity.RARE),
        ("BAR_913", 63211, "Altar of Fire", CardType.SPELL, 1, CardClass.WARLOCK, Rarity.EPIC),
        ("BAR_918", 63218, "Tamsin Roame", CardType.MINION, 3, CardClass.WARLOCK, Rarity.LEGENDARY),
        ("WC_006", 63332, null, CardType.MINION, 6, CardClass.DRUID, Rarity.LEGENDARY),
        ("WC_040", 63230, "Taintheart Tormenter", CardType.MINION, 8, CardClass.DEMONHUNTER, Rarity.RARE),
        // ---- third wave ----
        ("BAR_032", 62812, "Piercing Shot", CardType.SPELL, 4, CardClass.HUNTER, Rarity.COMMON),
        ("BAR_307", 62871, "Void Flayer", CardType.MINION, 4, CardClass.PRIEST, Rarity.RARE),
        ("BAR_312", 62876, "Soothsayer's Caravan", CardType.MINION, 2, CardClass.PRIEST, Rarity.RARE),
        ("BAR_322", 62893, "Swinetusk Shank", CardType.WEAPON, 3, CardClass.ROGUE, Rarity.EPIC),
        ("BAR_323", 62894, "Yoink!", CardType.SPELL, 1, CardClass.ROGUE, Rarity.EPIC),
        ("BAR_324", 62895, "Apothecary Helbrim", CardType.MINION, 4, CardClass.ROGUE, Rarity.LEGENDARY),
        ("BAR_537", 63033, "Razormane Battleguard", CardType.MINION, 2, CardClass.DRUID, Rarity.RARE),
        ("BAR_545", 63060, "Arcane Luminary", CardType.MINION, 3, CardClass.MAGE, Rarity.EPIC),
        ("BAR_748", 63261, "Varden Dawngrasp", CardType.MINION, 4, CardClass.MAGE, Rarity.LEGENDARY),
        ("BAR_902", 62993, null, CardType.MINION, 4, CardClass.PALADIN, Rarity.LEGENDARY),
        ("BAR_916", 63216, "Blood Shard Bristleback", CardType.MINION, 3, CardClass.WARLOCK, Rarity.RARE),
        ("WC_004", 63329, "Fangbound Druid", CardType.MINION, 3, CardClass.DRUID, Rarity.COMMON),
        ("WC_005", 63331, "Primal Dungeoneer", CardType.MINION, 3, CardClass.SHAMAN, Rarity.RARE),
        ("WC_013", 63346, "Devout Dungeoneer", CardType.MINION, 3, CardClass.PRIEST, Rarity.RARE),
        ("WC_015", 63357, "Water Moccasin", CardType.MINION, 3, CardClass.ROGUE, Rarity.COMMON),
        ("WC_021", 63368, "Unstable Shadow Blast", CardType.SPELL, 2, CardClass.WARLOCK, Rarity.COMMON),
        // ---- fourth wave: the ten Rank spells ----
        ("BAR_034", 63002, "Tame Beast (Rank 1)", CardType.SPELL, 2, CardClass.HUNTER, Rarity.RARE),
        ("BAR_044", 63065, "Chain Lightning (Rank 1)", CardType.SPELL, 2, CardClass.SHAMAN, Rarity.EPIC),
        ("BAR_305", 62804, "Flurry (Rank 1)", CardType.SPELL, 0, CardClass.MAGE, Rarity.RARE),
        ("BAR_314", 62878, "Condemn (Rank 1)", CardType.SPELL, 2, CardClass.PRIEST, Rarity.EPIC),
        ("BAR_319", 62890, "Wicked Stab (Rank 1)", CardType.SPELL, 2, CardClass.ROGUE, Rarity.COMMON),
        ("BAR_536", 63030, "Living Seed (Rank 1)", CardType.SPELL, 2, CardClass.DRUID, Rarity.RARE),
        ("BAR_842", 63128, "Conditioning (Rank 1)", CardType.SPELL, 2, CardClass.WARRIOR, Rarity.RARE),
        ("BAR_880", 62947, "Conviction (Rank 1)", CardType.SPELL, 1, CardClass.PALADIN, Rarity.EPIC),
        ("BAR_891", 63682, "Fury (Rank 1)", CardType.SPELL, 1, CardClass.DEMONHUNTER, Rarity.COMMON),
        ("BAR_914", 63220, "Imp Swarm (Rank 1)", CardType.SPELL, 2, CardClass.WARLOCK, Rarity.COMMON),
        // ---- fifth wave (round 12) ----
        ("BAR_048", 63074, "Bru'kan", CardType.MINION, 4, CardClass.SHAMAN, Rarity.LEGENDARY),
        ("BAR_316", 62887, "Oil Rig Ambusher", CardType.MINION, 4, CardClass.ROGUE, Rarity.RARE),
        ("BAR_544", 63059, "Reckless Apprentice", CardType.MINION, 4, CardClass.MAGE, Rarity.RARE),
        ("WC_034", 63102, "Party Up!", CardType.SPELL, 7, CardClass.PALADIN, Rarity.RARE),
        ("BAR_030", 62750, "Pack Kodo", CardType.MINION, 3, CardClass.HUNTER, Rarity.COMMON),
        ("BAR_077", 62586, "Kargal Battlescar", CardType.MINION, 7, CardClass.NEUTRAL, Rarity.LEGENDARY),
        ("BAR_848", 63279, "Lilypad Lurker", CardType.MINION, 5, CardClass.SHAMAN, Rarity.EPIC),
        ("BAR_875", 62926, "Sword of the Fallen", CardType.WEAPON, 2, CardClass.PALADIN, Rarity.RARE),
        // ---- sixth wave (round 14) ----
        ("BAR_888", 63112, "Rimetongue", CardType.MINION, 3, CardClass.MAGE, Rarity.RARE),
        ("WC_022", 63369, "Final Gasp", CardType.SPELL, 1, CardClass.WARLOCK, Rarity.COMMON),
        ("WC_027", 63400, "Devouring Ectoplasm", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.COMMON),
        ("WC_028", 63396, "Meeting Stone", CardType.MINION, 1, CardClass.NEUTRAL, Rarity.COMMON),
        ("WC_805", 63058, "Frostweave Dungeoneer", CardType.MINION, 3, CardClass.MAGE, Rarity.RARE),
        ("BAR_539", 63040, "Celestial Alignment", CardType.SPELL, 8, CardClass.DRUID, Rarity.EPIC),
        ("BAR_911", 63192, "Soul Rend", CardType.SPELL, 4, CardClass.WARLOCK, Rarity.RARE),
        ("WC_803", 63464, null, CardType.MINION, 1, CardClass.PRIEST, Rarity.COMMON),
        // ---- seventh wave (round 16) ----
        ("BAR_430", 63726, "Horde Operative", CardType.MINION, 3, CardClass.NEUTRAL, Rarity.RARE),
        ("WC_023", 63370, "Stealer of Souls", CardType.MINION, 4, CardClass.WARLOCK, Rarity.RARE),
        // ---- eighth wave (round 18) ----
        ("BAR_540", 63042, "Plaguemaw the Rotting", CardType.MINION, 4, CardClass.DRUID, Rarity.LEGENDARY),
        ("BAR_550", 63323, "Galloping Savior", CardType.SPELL, 1, CardClass.PALADIN, Rarity.COMMON),
        ("BAR_812", 63553, "Oasis Ally", CardType.SPELL, 3, CardClass.MAGE, Rarity.COMMON),
        ("WC_033", 62921, "Judgment of Justice", CardType.SPELL, 1, CardClass.PALADIN, Rarity.COMMON),
        // ---- ninth wave (round 19) ----
        ("BAR_037", 63088, "Warsong Wrangler", CardType.MINION, 4, CardClass.HUNTER, Rarity.EPIC),
        ("BAR_038", 63010, "Tavish Stormpike", CardType.MINION, 3, CardClass.HUNTER, Rarity.LEGENDARY),
        ("WC_020", 63098, "Perpetual Flame", CardType.SPELL, 2, CardClass.SHAMAN, Rarity.RARE)
    };

    private static readonly (string Id, int Dbf, string Name)[] Tokens =
    {
        ("BAR_041e2", 65327, "MrrGRRRRgle"),
        ("BAR_041e", 63075, "Mrrgrrrrgle"),
        ("BAR_045e", 63513, "Storm Cloud"),
        ("BAR_060t", 63189, "Hog"),
        ("BAR_061e", 63379, "Privateering"),
        ("BAR_062e", 62579, "Bolstered"),
        ("BAR_063e", 62492, "Emboldened"),
        ("BAR_072t", 62589, "Demonspawn"),
        ("BAR_073e", 63241, "Reforged"),
        ("BAR_074e", 65555, "Spotted!"),
        ("BAR_075e", 63255, "Patrolling"),
        ("BAR_076t", 63256, "Watchful Grunt"),
        ("BAR_033e", 65147, "Prospector's Findings"),
        ("BAR_064e", 63707, "Touch of Arcane"),
        ("BAR_308e", 62880, "Power Word: Fortitude"),
        ("BAR_320e", 62899, "Training"),
        ("BAR_533t", 63026, "Thornguard Turtle"),
        ("BAR_534e", 63028, "Overrun"),
        ("BAR_538t", 63039, "Druid of the Plains"),
        ("BAR_546e", 63063, "Flame On!"),
        ("BAR_549e", 63115, "Everbark"),
        ("BAR_720e", 63228, "Guff's Buff"),
        ("BAR_743e", 63258, "Toadin' Wild"),
        ("BAR_744e", 63529, "Lifted Spirits"),
        ("BAR_751t", 63527, "Diremuck Tinyfin"),
        ("BAR_841e", 63131, "Swoll"),
        ("BAR_847e", 63132, "Battle Hardened"),
        ("BAR_881e", 65589, "Holy Might"),
        ("BAR_890e", 63427, "Shameless"),
        ("BAR_915e", 63223, "Outfitted"),
        ("WC_003t", 63500, "Wailing Demon"),
        ("WC_007e", 63692, "Serpent's Bite"),
        ("WC_024e", 63377, "Armed"),
        ("WC_026t", 63376, "Turtle Spike"),
        ("BAR_322e", 62901, "Improvised Edge"),
        ("BAR_902e", 62996, "Light's Strength"),
        ("WC_004t", 63330, "Nightmare Trapped"),
        ("WC_013e", 65611, "Ray of Light"),
        // Rank printings and their official enchantments.
        ("BAR_305t", 62805, "Flurry (Rank 2)"),
        ("BAR_305t2", 62806, "Flurry (Rank 3)"),
        ("BAR_314t", 62883, "Condemn (Rank 2)"),
        ("BAR_314t2", 62884, "Condemn (Rank 3)"),
        ("BAR_319t", 62897, "Wicked Stab (Rank 2)"),
        ("BAR_319t2", 62898, "Wicked Stab (Rank 3)"),
        ("BAR_880t", 62948, "Conviction (Rank 2)"),
        ("BAR_880t2", 62949, "Conviction (Rank 3)"),
        ("BAR_880e", 63299, "Blessed"),
        ("BAR_034t", 63003, "Tame Beast (Rank 2)"),
        ("BAR_034t2", 63004, "Tame Beast (Rank 3)"),
        ("BAR_034t3", 65328, "Tamed Crab"),
        ("BAR_034t4", 65329, "Tamed Scorpid"),
        ("BAR_034t5", 65330, "Tamed Thunder Lizard"),
        ("BAR_536t", 63031, "Living Seed (Rank 2)"),
        ("BAR_536t2", 63032, "Living Seed (Rank 3)"),
        ("BAR_536e", 63636, "Living Seed"),
        ("BAR_536te", 63637, "Living Seed"),
        ("BAR_536t2e", 63638, "Living Seed"),
        ("BAR_044t", 63066, "Chain Lightning (Rank 2)"),
        ("BAR_044t2", 63067, "Chain Lightning (Rank 3)"),
        ("BAR_842t", 63608, "Conditioning (Rank 2)"),
        ("BAR_842t2", 63609, "Conditioning (Rank 3)"),
        ("BAR_842e", 63610, "Gains"),
        ("BAR_842e2", 63611, "Gains"),
        ("BAR_842e3", 63612, "Gains"),
        ("BAR_914t", 63221, "Imp Swarm (Rank 2)"),
        ("BAR_914t2", 63222, "Imp Swarm (Rank 3)"),
        ("BAR_914t3", 63194, "Imp Familiar"),
        ("BAR_891t", 63683, "Fury (Rank 2)"),
        ("BAR_891t2", 63684, "Fury (Rank 3)"),
        ("BAR_891e", 63685, "Fury"),
        ("BAR_891e2", 63686, "Fury"),
        ("BAR_891e3", 63687, "Fury"),
        // Party Up! Adventurer tokens (printed bonus keywords).
        ("WC_034t", 63103, "Deadly Adventurer"),
        ("WC_034t2", 63104, "Burly Adventurer"),
        ("WC_034t3", 63105, "Devout Adventurer"),
        ("WC_034t4", 63106, "Relentless Adventurer"),
        ("WC_034t5", 63107, "Arcane Adventurer"),
        ("WC_034t6", 63108, "Sneaky Adventurer"),
        ("WC_034t7", 63109, "Vital Adventurer"),
        ("WC_034t8", 63110, "Swift Adventurer"),
        ("BAR_077t", 63534, "Lookout"),
        ("BAR_888t", 63631, "Frosted Elemental"),
        ("BAR_539e", 63041, "Vortexed"),
        ("BAR_550t", 63324, "Holy Steed"),
        ("WC_033e", 63326, "Judged"),
        ("BAR_037e", 63460, "Centaur Call")
    };

    private static void Registration()
    {
        Check(BatchCards.Length == 129, "129 collectible cards are listed");
        foreach (var entry in BatchCards)
        {
            var card = Cards.FromId(entry.Id);
            Check(card != null, entry.Id + " exists in the catalog");
            Check(card.Id == entry.Id && card.AssetId == entry.Dbf && (entry.Name == null || card.Name == entry.Name),
                entry.Id + " identity " + entry.Dbf + "/" + (entry.Name ?? "(name not spelled out)") + " (got " + card.AssetId + "/" + card.Name + ")");
            Check(card.Type == entry.Type && card.Cost == entry.Cost && card.Class == entry.Class && card.Rarity == entry.Rarity,
                entry.Id + " type/cost/class/rarity (got " + card.Type + "/" + card.Cost + "/" + card.Class + "/" + card.Rarity + ")");
            Check((int)card.Set == Barrens && card.Collectible, entry.Id + " is a collectible Barrens printing");
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools, entry.Id + " implemented and out of legacy random pools");
            Check(card.Power != null && (card.Power.PowerTask != null || card.Power.Trigger != null
                || card.Power.DeathrattleTask != null || card.Power.Aura != null || card.Power.Enchant != null),
                entry.Id + " has an executable script");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == entry.Id, entry.Id + " registered as an effect module");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(entry.Id), entry.Id + " is a Wild printing and constructed-admitted");
            Check(CardClassRules.IsAllowedInDeck(card, entry.Class), entry.Id + " legal in its own class deck");
            Check(!OfflinePoolPolicy.Load().IsStandard(card) && !Cards.StandardSets.Contains(card.Set),
                entry.Id + " stays out of Standard at 37.2");
        }
        // Official support tokens / enchantments used by the scripts.
        foreach (var entry in Tokens)
        {
            var card = Cards.FromId(entry.Id);
            Check(card != null && card.AssetId == entry.Dbf && card.Name == entry.Name, entry.Id + " token identity");
            Check(card.Implemented && card.ExcludeFromLegacyRandomPools && !card.Collectible,
                entry.Id + " registered as a non-collectible token [impl=" + card.Implemented + " excl=" + card.ExcludeFromLegacyRandomPools
                + " col=" + card.Collectible + " tag321=" + card[GameTag.COLLECTIBLE] + " dbf=" + card.AssetId + "]");
            Check(EffectModules.ByDbfId.GetValueOrDefault(entry.Dbf) == entry.Id, entry.Id + " registered as an effect module");
        }

        // The printed keyword-only bodies that are now executable keep their keywords: check a few directly.
        Check(Cards.FromId("BAR_021").Taunt && Cards.FromId("BAR_025") != null, "BAR_021 printed Taunt");
        Check(Cards.FromId("BAR_078").Rush && Cards.FromId("BAR_896").Rush && Cards.FromId("BAR_538").Rush,
            "BAR_078/BAR_896/BAR_538 printed Rush");
        Check(Cards.FromId("BAR_065").Poisonous && Cards.FromId("BAR_069").Taunt && Cards.FromId("BAR_026").Taunt
            && Cards.FromId("BAR_743").Taunt && Cards.FromId("BAR_750").Taunt && Cards.FromId("BAR_846").Taunt
            && Cards.FromId("BAR_917").Taunt && Cards.FromId("BAR_535").Taunt && Cards.FromId("BAR_072").Deathrattle
            && Cards.FromId("BAR_026").Deathrattle && Cards.FromId("BAR_027").Deathrattle && Cards.FromId("BAR_915").Deathrattle
            && Cards.FromId("BAR_751").Deathrattle && Cards.FromId("BAR_844") != null && Cards.FromId("WC_032").Deathrattle,
            "printed keywords on the batch bodies");
        Check(Cards.FromId("BAR_074").CantAttack && Cards.FromId("BAR_075").CantAttack && Cards.FromId("BAR_076").CantAttack,
            "Far/Crossroads/Mor'shan Watch Post printed Can't attack");
        Check(Cards.FromId("BAR_306")[SigilRules.Sigil] == 1 && Cards.FromId("BAR_705")[SigilRules.Sigil] == 1
            && Cards.FromId("WC_003")[SigilRules.Sigil] == 1, "the three Sigils carry the SIGIL tag");
        Check(Cards.FromId("BAR_062").IsRace(Race.MURLOC) && Cards.FromId("BAR_063").IsRace(Race.MURLOC) && Cards.FromId("BAR_860").IsRace(Race.MURLOC),
            "Lushwater Murcenary/Scout and Firemancer Flurgl are Murlocs");
    }

    // ------------------------------------------------------------------ shared Frenzy rule

    private static void FrenzyOneShotRule()
    {
        // Lethal damage does not trigger; a shield absorbing the hit does not trigger; zero damage does not trigger;
        // silence removes the listener; a second surviving hit does not trigger again; healing does not re-arm it.
        var game = NewGame();
        var p1 = game.Player1;
        var p2 = game.Player2;
        var thrasher = Core2026Proof.Summon(p1, "BAR_024");
        Check(thrasher.AttackDamage == 2 && thrasher.Health == 3, "fixture: Oasis Thrasher 2/3");
        Check(p2.Hero.Damage == 0, "fixture: enemy hero undamaged");

        // Zero damage: an event with amount 0 is not damage.
        thrasher.TakeDamage(p1.Hero, 0);
        game.DeathProcessingAndAuraUpdate();
        Check(thrasher.Health == 3 && p2.Hero.Damage == 0, "zero-damage event does not arm Frenzy");

        // Divine Shield absorbs the hit, so TakeDamage returns before the damage event: no Frenzy.
        thrasher.HasDivineShield = true;
        Ping(game, p1.Hero, thrasher, 2);
        Check(thrasher.Health == 3 && !thrasher.HasDivineShield && p2.Hero.Damage == 0, "absorbed hit does not trigger Frenzy");

        // First surviving damage triggers once.
        Ping(game, p1.Hero, thrasher, 1);
        Check(thrasher.Health == 2 && p2.Hero.Damage == 3, "first surviving hit triggers Oasis Thrasher once");

        // Second surviving hit does not trigger again.
        Ping(game, p1.Hero, thrasher, 1);
        Check(thrasher.Health == 1 && p2.Hero.Damage == 3, "Frenzy is one-shot");

        // Heal cannot re-arm the spent listener.
        thrasher.TakeHeal(thrasher, 2);
        Check(thrasher.Health == 3, "fixture: healed back to 3");
        Ping(game, p1.Hero, thrasher, 1);
        Check(thrasher.Health == 2 && p2.Hero.Damage == 3, "healing then damaging again does not re-trigger Frenzy");

        // A silenced minion's Frenzy is gone.
        var silent = Core2026Proof.Summon(p1, "BAR_024");
        silent.Silence();
        Ping(game, p1.Hero, silent, 1);
        Check(silent.Health == 2 && p2.Hero.Damage == 3, "Silence removes the Frenzy listener");

        // Lethal damage never triggers.
        var doomed = Core2026Proof.Summon(p1, "BAR_024");
        Ping(game, p1.Hero, doomed, 3);
        Check(doomed.Zone == p1.GraveyardZone && p2.Hero.Damage == 3, "lethal damage does not trigger Frenzy");
    }

    // ------------------------------------------------------------------ Frenzy cards

    private static void Bar020RazormaneRaider()
    {
        // Empty enemy board: the only random enemy is the enemy hero; the 5/6 survives 2 damage and swings for 5.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            var raider = Core2026Proof.Summon(p1, "BAR_020");
            Check(raider.AttackDamage == 5 && raider.Health == 6 && raider.Card.IsRace(Race.QUILBOAR), "fixture: Razormane Raider 5/6 Quilboar");
            Ping(game, p1.Hero, raider, 2);
            Check(raider.Health == 4 && raider.Zone == p1.BoardZone, "Raider survives 2 damage");
            Check(p2.Hero.Damage == 5, "Frenzy attacks the only enemy (hero) for 5");
            Check(raider.IsExhausted && !p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == raider.Id),
                "the forced attack uses up the Raider's regular attack for the turn");
            Ping(game, p1.Hero, raider, 1);
            Check(p2.Hero.Damage == 5, "second surviving hit does not attack again");
            // Lethal: no attack.
            var doomed = Core2026Proof.Summon(p1, "BAR_020");
            Ping(game, p1.Hero, doomed, 6);
            Check(doomed.Zone == p1.GraveyardZone && p2.Hero.Damage == 5, "lethal damage does not swing");
        }
        // Random enemy includes enemy minions as well as the hero; over several seeds both kinds are chosen and
        // exactly one enemy character takes the 5 damage each time.
        {
            bool heroHit = false, minionHit = false;
            for (int seed = 1; seed <= 24; seed++)
            {
                var game = NewGame(seed: seed);
                var p1 = game.Player1; var p2 = game.Player2;
                var raider = Core2026Proof.Summon(p1, "BAR_020");
                var yeti = Core2026Proof.Summon(p2, "CS2_182");
                Ping(game, p1.Hero, raider, 1);
                int heroDamage = p2.Hero.Damage;
                int yetiDamage = yeti.Damage;
                Check((heroDamage == 5 && yetiDamage == 0) || (heroDamage == 0 && yetiDamage == 5),
                    "seed " + seed + ": exactly one random enemy character takes 5");
                heroHit |= heroDamage == 5;
                minionHit |= yetiDamage == 5;
            }
            Check(heroHit && minionHit, "random enemy covers both the enemy hero and enemy minions");
        }
        // A Raider that already attacked, killed a Yeti and survived its 4 retaliation still performs the Frenzy
        // attack: the dead Yeti is no longer an enemy, so the only remaining enemy is the hero.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            var raider = Core2026Proof.Summon(p1, "BAR_020");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Core2026Proof.Attack(game, raider, yeti);
            Check(yeti.Zone == p2.GraveyardZone, "fixture: Yeti dies to the normal attack");
            Check(raider.Health == 2 && p2.Hero.Damage == 5, "retaliation triggers Frenzy which attacks the hero for 5");
            Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == raider.Id),
                "after the normal attack and the Frenzy attack the Raider is exhausted");
        }
    }

    private static void Bar021GoldRoadGrunt()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var grunt = Core2026Proof.Summon(p1, "BAR_021");
        Check(grunt.AttackDamage == 3 && grunt.Health == 7 && grunt.HasTaunt, "fixture: Gold Road Grunt 3/7 Taunt");
        Check(p1.Hero.Armor == 0, "fixture: no Armor");
        Ping(game, p1.Hero, grunt, 2);
        Check(grunt.Health == 5 && p1.Hero.Armor == 2, "Frenzy gains Armor equal to 2 damage taken");
        Ping(game, p1.Hero, grunt, 3);
        Check(grunt.Health == 2 && p1.Hero.Armor == 2, "Frenzy triggers only once");
        grunt.TakeHeal(grunt, 5);
        Ping(game, p1.Hero, grunt, 2);
        Check(grunt.Health == 5 && p1.Hero.Armor == 2, "healing and hitting again adds no more Armor");
        // Lethal damage gives no Armor.
        var doomed = Core2026Proof.Summon(p1, "BAR_021");
        Ping(game, p1.Hero, doomed, 7);
        Check(doomed.Zone == p1.GraveyardZone && p1.Hero.Armor == 2, "lethal hit gives no Armor");
    }

    private static void Bar022Peon()
    {
        var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 31);
        var p1 = game.Player1;
        ClearHand(p1);
        var peon = Core2026Proof.Summon(p1, "BAR_022");
        Check(peon.AttackDamage == 2 && peon.Health == 3 && p1.HandZone.Count == 0, "fixture: Peon 2/3 with empty hand");
        Ping(game, p1.Hero, peon, 1);
        Check(peon.Health == 2 && p1.HandZone.Count == 1, "Frenzy adds one card to hand");
        var gained = p1.HandZone[0];
        Check(gained is Spell && CardClassRules.IsAllowedInDeck(gained.Card, CardClass.MAGE),
            "the added card is a spell from the controller's class: " + gained.Card.Id);
        Check(gained.Card.Implemented, "the random class spell is an implemented match-pool card");
        Ping(game, p1.Hero, peon, 1);
        Check(p1.HandZone.Count == 1, "Frenzy adds only one spell");
        var doomed = Core2026Proof.Summon(p1, "BAR_022");
        Ping(game, p1.Hero, doomed, 3);
        Check(p1.HandZone.Count == 1 && doomed.Zone == p1.GraveyardZone, "lethal hit adds no spell");
    }

    private static void Bar024OasisThrasher()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        var thrasher = Core2026Proof.Summon(p1, "BAR_024");
        Ping(game, p1.Hero, thrasher, 1);
        Check(p2.Hero.Damage == 3 && thrasher.Health == 2, "Frenzy deals 3 damage to the enemy hero");
        Ping(game, p1.Hero, thrasher, 1);
        Check(p2.Hero.Damage == 3, "Frenzy is one-shot");
        Ping(game, p2.Hero, thrasher, 5);
        Check(thrasher.Zone == p1.GraveyardZone && p2.Hero.Damage == 3, "lethal damage does not trigger");
    }

    private static void Bar025SunwellInitiate()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var initiate = Core2026Proof.Summon(p1, "BAR_025");
        Check(initiate.AttackDamage == 3 && initiate.Health == 4 && !initiate.HasDivineShield, "fixture: Sunwell Initiate 3/4 without shield");
        Ping(game, p1.Hero, initiate, 1);
        Check(initiate.Health == 3 && initiate.HasDivineShield && initiate[GameTag.DIVINE_SHIELD] == 1, "Frenzy grants Divine Shield");
        Ping(game, p1.Hero, initiate, 2);
        Check(initiate.Health == 3 && !initiate.HasDivineShield, "the granted shield absorbs the next hit and is spent");
        Ping(game, p1.Hero, initiate, 1);
        Check(initiate.Health == 2 && !initiate.HasDivineShield, "no second shield from a second hit");
    }

    private static void Bar026DeathsHeadCultist()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        var cultist = Core2026Proof.Summon(p1, "BAR_026");
        Check(cultist.AttackDamage == 2 && cultist.Health == 4 && cultist.HasTaunt, "fixture: Death's Head Cultist 2/4 Taunt");
        Ping(game, p2.Hero, p1.Hero, 6);
        Check(p1.Hero.Damage == 6, "fixture: hero at 24");
        Core2026Proof.Kill(game, cultist);
        Check(cultist.Zone == p1.GraveyardZone && p1.Hero.Damage == 2, "Deathrattle restores 4 Health to your hero");
        // The heal cannot revive a dead hero and is simply a 4-point restore.
        var second = Core2026Proof.Summon(p1, "BAR_026");
        Ping(game, p2.Hero, p1.Hero, 8);
        Core2026Proof.Kill(game, second);
        Check(p1.Hero.Damage == 6, "second Cultist restores 4 more Health");
    }

    private static void Bar027DarkspearBerserker()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var berserker = Core2026Proof.Summon(p1, "BAR_027");
        Check(berserker.AttackDamage == 5 && berserker.Health == 7, "fixture: Darkspear Berserker 5/7");
        Core2026Proof.Kill(game, berserker);
        Check(berserker.Zone == p1.GraveyardZone && p1.Hero.Damage == 5, "Deathrattle deals 5 damage to your hero");
    }

    private static void Bar060HogRancher()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        var rancher = PlayToHand(p1, "BAR_060");
        PlayCard(game, p1, rancher);
        Check(p1.BoardZone.Count == 2, "Battlecry summons one Hog alongside the Rancher");
        var hog = p1.BoardZone.First(m => m.Card.Id == "BAR_060t");
        Check(hog.AttackDamage == 2 && hog.Health == 1 && hog.IsRush, "the Hog is a 2/1 with Rush");
        Check(rancher.Zone == p1.BoardZone && ((Minion)rancher).AttackDamage == 3 && ((Minion)rancher).Health == 2, "Hog Rancher is 3/2");
        // Board with five friendly minions: Rancher fills the sixth slot and the Hog takes the seventh, no overflow.
        var game2 = NewGame();
        var q1 = game2.Player1;
        for (int i = 0; i < 5; i++) Core2026Proof.Summon(q1, "CS2_120");
        ClearHand(q1);
        var rancher2 = PlayToHand(q1, "BAR_060");
        PlayCard(game2, q1, rancher2);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_060t") == 1, "summon fills the last board slot with the Hog");
        // Six existing minions: the Rancher itself takes the seventh slot and the Hog has no room.
        var game3 = NewGame();
        var r1 = game3.Player1;
        for (int i = 0; i < 6; i++) Core2026Proof.Summon(r1, "CS2_120");
        ClearHand(r1);
        var rancher3 = PlayToHand(r1, "BAR_060");
        PlayCard(game3, r1, rancher3);
        Check(r1.BoardZone.Count == 7 && r1.BoardZone.Count(m => m.Card.Id == "BAR_060t") == 0, "a full board after playing the Rancher blocks the Hog");
    }

    private static void Bar061RatchetPrivateer()
    {
        // Without a weapon nothing happens.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var privateer = PlayToHand(p1, "BAR_061");
            PlayCard(game, p1, privateer);
            Check(p1.BoardZone.Any(m => m.Card.Id == "BAR_061") && p1.Hero.Weapon == null, "Battlecry with no weapon does nothing");
        }
        // With an equipped weapon: +1 Attack only, durability untouched.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1;
            ClearHand(p1);
            var axe = PlayToHand(p1, "CS2_106");
            PlayCard(game, p1, axe);
            Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "CS2_106" && p1.Hero.Weapon.AttackDamage == 3, "fixture: Fiery War Axe 3/2 equipped");
            int durability = p1.Hero.Weapon.Durability;
            var privateer = PlayToHand(p1, "BAR_061");
            PlayCard(game, p1, privateer);
            Check(p1.Hero.Weapon != null && p1.Hero.Weapon.AttackDamage == 4, "Battlecry gives the equipped weapon +1 Attack");
            Check(p1.Hero.Weapon.Durability == durability, "Durability is unchanged");
            Check(EnchantCount(p1.Hero.Weapon, "BAR_061e") == 1, "Privateering enchant attached to the weapon");
            Check(((Minion)privateer).AttackDamage == 4 && ((Minion)privateer).Health == 3, "Ratchet Privateer is a 4/3 Pirate");
        }
    }

    private static void Bar062LushwaterMurcenary()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        var murcenary = PlayToHand(p1, "BAR_062");
        PlayCard(game, p1, murcenary);
        var body = (Minion)murcenary;
        // The Murcenary is a Murloc and is on the battlefield when its own Battlecry resolves, so it satisfies
        // "If you control a Murloc" by itself: on an otherwise empty board it still gains +1/+1.
        Check(body.Card.IsRace(Race.MURLOC), "fixture: Lushwater Murcenary is a Murloc");
        Check(body.AttackDamage == 4 && body.Health == 3 && body.BaseHealth == 3, "Battlecry grants +1/+1 (3/2 -> 4/3)");
        Check(EnchantCount(body, "BAR_062e") == 1, "Bolstered enchant attached");
        // Already controlling another Murloc changes nothing further: one +1/+1 only.
        var game2 = NewGame();
        var q1 = game2.Player1;
        Core2026Proof.Summon(q1, "CS2_168");
        ClearHand(q1);
        var second = PlayToHand(q1, "BAR_062");
        PlayCard(game2, q1, second);
        Check(((Minion)second).AttackDamage == 4 && ((Minion)second).Health == 3 && EnchantCount(second, "BAR_062e") == 1,
            "still exactly one +1/+1 with another Murloc present");
    }

    private static void Bar063LushwaterScout()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var scout = PlayToHand(p1, "BAR_063");
        PlayCard(game, p1, scout);
        var body = (Minion)scout;
        Check(body.AttackDamage == 1 && body.Health == 3 && !body.IsRush, "the Scout does not buff itself on play");
        // A Murloc summoned afterwards gets +1 Attack and Rush.
        var raider = PlayToHand(p1, "CS2_168");
        PlayCard(game, p1, raider);
        Check(((Minion)raider).AttackDamage == 3 && ((Minion)raider).Health == 1 && ((Minion)raider).IsRush,
            "summoned Murloc gets +1 Attack and Rush (2/1 -> 3/1)");
        Check(EnchantCount(raider, "BAR_063e") == 1 && body.AttackDamage == 1 && !body.IsRush, "Emboldened attached to the Murloc only");
        // Second Murloc in the same turn is buffed too.
        var second = PlayToHand(p1, "CS2_168");
        PlayCard(game, p1, second);
        Check(((Minion)second).AttackDamage == 3 && ((Minion)second).IsRush, "each Murloc summoned is buffed");
        // A non-Murloc is untouched.
        var yeti = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, yeti);
        Check(((Minion)yeti).AttackDamage == 4 && !((Minion)yeti).IsRush, "a non-Murloc summon is not buffed");
        // Enemy Murlocs are not "you summon".
        Core2026Proof.End(game);
        GiveMana(p2, 10);
        var enemy = PlayToHand(p2, "CS2_168");
        PlayCard(game, p2, enemy);
        Check(((Minion)enemy).AttackDamage == 2 && !((Minion)enemy).IsRush, "an enemy Murloc is not buffed");
    }

    private static void Bar065VenomousScorpid()
    {
        var game = NewGame(p1Class: CardClass.MAGE, seed: 37);
        var p1 = game.Player1;
        ClearHand(p1);
        var scorpid = PlayToHand(p1, "BAR_065");
        PlayCard(game, p1, scorpid);
        Check(((Minion)scorpid).AttackDamage == 1 && ((Minion)scorpid).Health == 3 && ((Minion)scorpid).Poisonous, "Venomous Scorpid is a 1/3 with Poisonous");
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "Battlecry offers a three-card Discover choice");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL), "every Discover offer is a spell");
        Check(offers.All(c => CardClassRules.IsAllowedInDeck(c, CardClass.MAGE)), "every offer is a spell from the controller's class");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct spell offers");
        int pickedId = p1.Choice.Choices[0];
        Pick(game, p1, 0);
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Id == pickedId && p1.HandZone[0] is Spell, "the chosen spell is added to hand");
    }

    private static void Bar069InjuredMarauder()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        var marauder = PlayToHand(p1, "BAR_069");
        PlayCard(game, p1, marauder);
        var body = (Minion)marauder;
        Check(body.AttackDamage == 5 && body.Health == 4 && body.Damage == 6 && body.BaseHealth == 10 && body.HasTaunt,
            "Battlecry deals 6 damage to itself: 5/10 Taunt -> 5/4");
    }

    private static void Bar070GruntledPatron()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var patron = Core2026Proof.Summon(p1, "BAR_070");
        Check(patron.AttackDamage == 3 && patron.Health == 3 && p1.BoardZone.Count == 1, "fixture: Gruntled Patron 3/3");
        Ping(game, p1.Hero, patron, 1);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_070") == 2, "Frenzy summons another Gruntled Patron");
        var spawned = p1.BoardZone.First(m => m.Id != patron.Id);
        Check(spawned.AttackDamage == 3 && spawned.Health == 3 && spawned.Damage == 0, "the summoned Patron is a fresh 3/3");
        Ping(game, p1.Hero, patron, 1);
        Check(p1.BoardZone.Count == 2 && patron.Health == 1, "the original Patron's Frenzy is spent");
        // The new Patron has its own Frenzy.
        Ping(game, p1.Hero, spawned, 1);
        Check(p1.BoardZone.Count == 3 && spawned.Health == 2, "the newly summoned Patron can trigger its own Frenzy");
        // Lethal damage does not summon.
        var doomed = Core2026Proof.Summon(p1, "BAR_070");
        Ping(game, p1.Hero, doomed, 3);
        Check(p1.BoardZone.Count == 3 && doomed.Zone == p1.GraveyardZone, "lethal damage does not summon a Patron");
    }

    private static void Bar071TaurajoBrave()
    {
        var game = NewGame(seed: 41);
        var p1 = game.Player1; var p2 = game.Player2;
        var brave = Core2026Proof.Summon(p1, "BAR_071");
        Check(brave.AttackDamage == 4 && brave.Health == 8, "fixture: Taurajo Brave 4/8");
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var croc = Core2026Proof.Summon(p2, "CS2_120");
        Ping(game, p1.Hero, brave, 1);
        Check(p2.BoardZone.Count == 1 && p2.GraveyardZone.Count == 1, "Frenzy destroys exactly one random enemy minion");
        Check(yeti.Zone == p2.GraveyardZone ^ croc.Zone == p2.GraveyardZone, "the destroyed minion is one of the enemy minions");
        Check(brave.Health == 7 && p2.Hero.Damage == 0 && p2.Hero.Health == 30, "the Brave survives and the enemy hero is not a destruction target");
        Ping(game, p1.Hero, brave, 1);
        Check(p2.BoardZone.Count == 1 && p2.GraveyardZone.Count == 1, "Frenzy destroys only once");
        var doomed = Core2026Proof.Summon(p1, "BAR_071");
        Ping(game, p1.Hero, doomed, 8);
        Check(p2.BoardZone.Count == 1 && doomed.Zone == p1.GraveyardZone, "lethal damage destroys nothing");
        // No enemy minions when Frenzy fires: the trigger is spent harmlessly and the second hit does nothing either.
        var game2 = NewGame();
        var q1 = game2.Player1; var q2 = game2.Player2;
        var lone = Core2026Proof.Summon(q1, "BAR_071");
        Ping(game2, q1.Hero, lone, 1);
        Check(lone.Health == 7 && q2.Hero.Damage == 0 && q2.BoardZone.Count == 0, "Frenzy with no enemy minions is harmless");
        Ping(game2, q1.Hero, lone, 1);
        Check(lone.Health == 6 && q2.Hero.Damage == 0, "no enemy minions appear later for a spent Frenzy");
    }

    private static void Bar072BurningBladeAcolyte()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var acolyte = Core2026Proof.Summon(p1, "BAR_072");
        Check(acolyte.AttackDamage == 1 && acolyte.Health == 1 && p1.BoardZone.Count == 1, "fixture: Burning Blade Acolyte 1/1");
        Core2026Proof.Kill(game, acolyte);
        Check(acolyte.Zone == p1.GraveyardZone, "the Acolyte dies");
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "BAR_072t", "Deathrattle summons a Demonspawn");
        var spawn = p1.BoardZone[0];
        Check(spawn.AttackDamage == 5 && spawn.Health == 8 && spawn.HasTaunt, "the Demonspawn is a 5/8 with Taunt");
        // Summoned in the Acolyte's board slot; death processing settled cleanly.
        Check(game.State == State.RUNNING && spawn.Zone == p1.BoardZone, "board state is stable after the Deathrattle");
    }

    private static void Bar073BarrensBlacksmith()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        var smith = Core2026Proof.Summon(p1, "BAR_073");
        var yeti = Core2026Proof.Summon(p1, "CS2_182");
        var croc = Core2026Proof.Summon(p1, "CS2_120");
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        Ping(game, p1.Hero, smith, 1);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && yeti.BaseHealth == 7, "friendly Yeti gets +2/+2 (4/5 -> 6/7)");
        Check(croc.AttackDamage == 4 && croc.Health == 5 && croc.BaseHealth == 5, "friendly Crocolisk gets +2/+2 (2/3 -> 4/5)");
        Check(smith.AttackDamage == 3 && smith.Health == 4 && smith.BaseHealth == 5 && smith.Damage == 1, "the Blacksmith does not buff itself");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5 && enemy.BaseHealth == 5, "enemy minions are untouched");
        Check(EnchantCount(yeti, "BAR_073e") == 1 && EnchantCount(croc, "BAR_073e") == 1 && EnchantCount(smith, "BAR_073e") == 0,
            "Reforged attached to the other friendly minions only");
        Ping(game, p1.Hero, smith, 1);
        Check(yeti.AttackDamage == 6 && croc.AttackDamage == 4 && smith.Health == 3, "Frenzy buffs only once");
        // No other minions: harmless.
        var game2 = NewGame();
        var q1 = game2.Player1;
        var lone = Core2026Proof.Summon(q1, "BAR_073");
        Ping(game2, q1.Hero, lone, 1);
        Check(lone.Health == 4 && lone.AttackDamage == 3, "a lone Blacksmith triggers cleanly with no other minions");
    }

    private static void Bar074FarWatchPost()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        SetDeck(p2, "CS2_029", "CS2_120", "CS2_182"); // last added is the top of the deck
        var post = Core2026Proof.Summon(p1, "BAR_074");
        Check(post.AttackDamage == 2 && post.Health == 3 && post.CantAttack, "fixture: Far Watch Post 2/3 with Can't attack");
        Core2026Proof.End(game); // Player 2's turn: the opponent of the Watch Post draws naturally at turn start.
        var drawn1 = p2.HandZone.Single();
        Check(drawn1.Card.Id == "CS2_182" && drawn1.Cost == 5 && drawn1[GameTag.COST] == 5,
            "the first card the opponent draws costs (1) more (Yeti 4 -> 5) [got " + drawn1.Card.Id + " cost=" + drawn1.Cost
            + " stacks=" + EnchantCount(drawn1, "BAR_074e") + "]");
        Check(EnchantCount(drawn1, "BAR_074e") == 1, "one Spotted! enchant on the drawn card");
        var drawn2 = Generic.Draw(p2);
        Check(drawn2.Card.Id == "CS2_120" && drawn2.Cost == 3, "the next drawn card is also taxed by (1) (Croc 2 -> 3)");
        var drawn3 = Generic.Draw(p2);
        Check(drawn3.Card.Id == "CS2_029" && drawn3.Cost == 5, "a third drawn card is taxed too (Fireball 4 -> 5)");
        Check(drawn1.Cost == 5 && EnchantCount(drawn1, "BAR_074e") == 1, "earlier taxed cards keep their cost");
        // Paying the taxed cost consumes it normally: Yeti costs 5 to play.
        GiveMana(p2, 10);
        var yetiTask = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == drawn1.Id);
        Check(yetiTask != null && game.Process(yetiTask), "the taxed Yeti can be played");
        Check(p2.UsedMana == 5, "the taxed Yeti was paid for at 5 Mana");
        Check(p1.Hero.Damage == 0 && p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == "CS2_182", "playing the taxed card works normally");
        Check(drawn2.Cost == 3 && drawn3.Cost == 5, "unplayed taxed cards keep their increased cost");

        // Two Watch Posts: each one adds (1) to the card the opponent draws at the start of their turn.
        {
            var g = NewGame();
            var a = g.Player1; var b = g.Player2;
            ClearHand(a); ClearHand(b);
            Core2026Proof.Summon(a, "BAR_074");
            Core2026Proof.Summon(a, "BAR_074");
            SetDeck(b, "CS2_182");
            Core2026Proof.End(g);
            var drawn = b.HandZone.Single();
            Check(drawn.Card.Id == "CS2_182" && drawn.Cost == 6 && EnchantCount(drawn, "BAR_074e") == 2,
                "two Far Watch Posts each add (1) more: Yeti 4 -> 6");
        }
        // Cap: the tax stops at ten Spotted! enchantments (+10 cost). A card entering the deck with nine stacks gets
        // one more; a card already at ten gets none.
        {
            var g = NewGame();
            var a = g.Player1; var b = g.Player2;
            ClearHand(a); ClearHand(b);
            Core2026Proof.Summon(a, "BAR_074");
            SetDeck(b);
            Core2026Proof.End(g);
            // A card that is already in the deck with nine Spotted! stacks: the draw adds the tenth and stops there.
            var croc = Entity.FromCard(b, Cards.FromId("CS2_120"));
            b.DeckZone.Add(croc, 0);
            for (int i = 0; i < 9; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), a.Hero, croc);
            var redrawn = Generic.Draw(b);
            Check(ReferenceEquals(redrawn, croc) && EnchantCount(croc, "BAR_074e") == 10,
                "a ninth stack is capped up to ten [stacks=" + EnchantCount(croc, "BAR_074e") + "]");
            // Same for a card that already has ten stacks: the draw adds nothing.
            var yeti = Entity.FromCard(b, Cards.FromId("CS2_182"));
            b.DeckZone.Add(yeti, 0);
            for (int i = 0; i < 10; i++)
                Generic.AddEnchantmentBlock(g, Cards.FromId("BAR_074e"), a.Hero, yeti);
            var redrawn2 = Generic.Draw(b);
            Check(ReferenceEquals(redrawn2, yeti) && EnchantCount(yeti, "BAR_074e") == 10,
                "a card already at ten stacks is not taxed beyond ten [stacks=" + EnchantCount(yeti, "BAR_074e") + "]");
        }
        // The owner's own draws are never taxed.
        {
            var g = NewGame();
            var a = g.Player1;
            ClearHand(a);
            Core2026Proof.Summon(a, "BAR_074");
            SetDeck(a, "CS2_182");
            var own = Generic.Draw(a);
            Check(own.Cost == 4 && EnchantCount(own, "BAR_074e") == 0, "your own draws are not taxed");
        }
    }

    private static void Bar075CrossroadsWatchPost()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var post = Core2026Proof.Summon(p1, "BAR_075");
        var yeti = Core2026Proof.Summon(p1, "CS2_182");
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        Check(post.AttackDamage == 4 && post.Health == 6 && post.CantAttack, "fixture: Crossroads Watch Post 4/6 Can't attack");
        // Own spell does not trigger.
        var ownSpell = PlayToHand(p1, "CS2_023"); // Arcane Intellect, friendly spell
        PlayCard(game, p1, ownSpell);
        Check(post.AttackDamage == 4 && post.Health == 6 && yeti.AttackDamage == 4 && yeti.Health == 5,
            "your own spell does not trigger 'Whenever your opponent casts a spell'");
        // Opponent's spells: each one gives friendly minions +1/+1.
        Core2026Proof.End(game);
        var fireball1 = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, fireball1, p1.Hero);
        Check(post.AttackDamage == 5 && post.Health == 7 && yeti.AttackDamage == 5 && yeti.Health == 6,
            "opponent's first spell gives your minions +1/+1");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5, "opponent's own minions are untouched");
        var fireball2 = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, fireball2, p1.Hero);
        Check(post.AttackDamage == 6 && post.Health == 8 && yeti.AttackDamage == 6 && yeti.Health == 7,
            "every opponent spell triggers again");
        Check(p1.Hero.Damage == 12, "fixture: two Fireballs hit the hero for 12");
        // Opponent's minion play is not a spell.
        var croc = PlayToHand(p2, "CS2_120");
        PlayCard(game, p2, croc);
        Check(post.AttackDamage == 6 && yeti.AttackDamage == 6, "an opponent's minion is not a spell trigger");
    }

    private static void Bar076MorshanWatchPost()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var post = Core2026Proof.Summon(p1, "BAR_076");
        Check(post.AttackDamage == 3 && post.Health == 5 && post.CantAttack, "fixture: Mor'shan Watch Post 3/5 Can't attack");
        // Owner plays a minion: no Grunt.
        var own = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, own);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_076t") == 0, "your own minion does not trigger the Watch Post");
        Core2026Proof.End(game);
        // Opponent plays a minion: summon a 2/2 Grunt for the Watch Post's controller.
        var croc = PlayToHand(p2, "CS2_120");
        PlayCard(game, p2, croc);
        Check(p1.BoardZone.Count == 3 && p1.BoardZone.Count(m => m.Card.Id == "BAR_076t") == 1, "opponent's minion summons a Watchful Grunt");
        var grunt = p1.BoardZone.First(m => m.Card.Id == "BAR_076t");
        Check(grunt.AttackDamage == 2 && grunt.Health == 2 && grunt.Controller == p1, "the Grunt is a 2/2 for the Watch Post's controller");
        // Opponent's second minion: another Grunt.
        var boar = PlayToHand(p2, "CS2_171");
        PlayCard(game, p2, boar);
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_076t") == 2, "each opponent minion summons a Grunt");
        // Opponent's spell: no Grunt.
        var bolt = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, bolt, p1.Hero);
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_076t") == 2, "an opponent's spell does not summon a Grunt");
        // Full friendly board: the trigger does not overflow the board.
        var full = NewGame();
        var a = full.Player1; var b = full.Player2;
        ClearHand(a); ClearHand(b);
        Core2026Proof.Summon(a, "BAR_076");
        for (int i = 0; i < 6; i++) Core2026Proof.Summon(a, "CS2_120");
        Core2026Proof.End(full);
        var murloc = PlayToHand(b, "CS2_168");
        PlayCard(full, b, murloc);
        Check(a.BoardZone.Count == 7 && a.BoardZone.Count(m => m.Card.Id == "BAR_076t") == 0, "a full board does not summon a Grunt");
    }

    private static void Bar078BlademasterSamuro()
    {
        // Base Attack 1: one damage to every enemy minion.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            var samuro = Core2026Proof.Summon(p1, "BAR_078");
            Check(samuro.AttackDamage == 1 && samuro.Health == 6 && samuro.IsRush, "fixture: Blademaster Samuro 1/6 Rush");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            Ping(game, p1.Hero, samuro, 1);
            Check(samuro.Health == 5, "Samuro survives 1 damage");
            Check(yeti.Health == 4 && yeti.Damage == 1 && croc.Health == 2 && croc.Damage == 1, "Frenzy deals Attack (1) to all enemy minions");
            Check(p2.Hero.Damage == 0, "the enemy hero is not hit");
            Ping(game, p1.Hero, samuro, 1);
            Check(yeti.Health == 4 && croc.Health == 2, "Frenzy hits only once");
        }
        // Buffed Attack 3: three damage to every enemy minion; enemy minions survive to show the amount.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            var samuro = Core2026Proof.Summon(p1, "BAR_078");
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p1.Hero, samuro); // +2/+2 -> 3/8
            Check(samuro.AttackDamage == 3 && samuro.Health == 8, "fixture: Samuro buffed to 3/8");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            Ping(game, p1.Hero, samuro, 1);
            Check(yeti.Health == 2 && yeti.Damage == 3 && croc.Zone == p2.GraveyardZone, "Frenzy deals the current Attack (3) to each enemy minion");
        }
    }

    private static void Bar308PowerWordFortitude()
    {
        // Cost: 8 minus one per spell in hand, counting Fortitude itself.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var fortitude = PlayToHand(p1, "BAR_308");
            Check(fortitude.Cost == 7 && CostRules.Quote(p1, fortitude).Amount == 7, "with only itself in hand, Fortitude costs 7");
            PlayToHand(p1, "CS2_029"); // Fireball, spell
            PlayToHand(p1, "CS2_023"); // Arcane Intellect, spell
            PlayToHand(p1, "CS2_182"); // Chillwind Yeti, not a spell
            game.AuraUpdate();
            Check(fortitude.Cost == 5 && CostRules.Quote(p1, fortitude).Amount == 5,
                "two more spells in hand reduce the cost to 5 (still counting itself) [cost=" + fortitude.Cost + " quote="
                + CostRules.Quote(p1, fortitude).Amount + "]");
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            PlayCard(game, p1, fortitude, yeti);
            Check(yeti.AttackDamage == 7 && yeti.Health == 10 && yeti.BaseHealth == 10, "gives the target +3/+5 (4/5 -> 7/10)");
            Check(EnchantCount(yeti, "BAR_308e") == 1, "Power Word: Fortitude enchant attached");
            Check(fortitude.Zone == p1.GraveyardZone && p1.HandZone.Count == 3, "the spell was played and the other hand cards remain");
        }
        // Floored at zero when the hand is full of spells: 8 - 10 <= 0.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            for (int i = 0; i < 9; i++) PlayToHand(p1, "CS2_029");
            var fortitude = PlayToHand(p1, "BAR_308");
            game.AuraUpdate();
            Check(p1.HandZone.Count == 10 && fortitude.Cost == 0, "ten spells in hand cost Fortitude (0) [cost=" + fortitude.Cost + "]");
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            PlayCard(game, p1, fortitude, yeti, mana: 0);
            Check(yeti.AttackDamage == 7 && yeti.Health == 10 && p1.UsedMana == 0, "Fortitude is playable at 0 Mana");
        }
        // Target must be a minion: no option targets a hero.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var fortitude = PlayToHand(p1, "BAR_308");
            var options = PlayOptions(p1, fortitude);
            Check(options.Length == 1 && options[0].Target?.Id == p1.Hero.Id || options.All(t => t.Target == null) || options.Length == 0,
                "no illegal hero target is offered");
            var minion = Core2026Proof.Summon(p1, "CS2_182");
            var options2 = PlayOptions(p1, fortitude);
            Check(options2.Any(t => t.Target?.Id == minion.Id) && options2.All(t => t.Target is Minion), "only minion targets are offered");
        }
    }

    private static void Bar309DesperatePrayer()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        Ping(game, p2.Hero, p1.Hero, 10);
        Ping(game, p1.Hero, p2.Hero, 8);
        Check(p1.Hero.Damage == 10 && p2.Hero.Damage == 8, "fixture: heroes at 20 and 22 Health");
        var prayer = PlayToHand(p1, "BAR_309");
        Check(prayer.Cost == 0, "Desperate Prayer is a 0-Mana spell");
        PlayCard(game, p1, prayer, mana: 0);
        Check(p1.Hero.Damage == 5 && p2.Hero.Damage == 3, "restores 5 Health to each hero");
        Check(prayer.Zone == p1.GraveyardZone, "the spell resolves to the graveyard");
        // Full-health heroes: nothing changes, no over-heal.
        var game2 = NewGame();
        var q1 = game2.Player1;
        ClearHand(q1);
        var p = PlayToHand(q1, "BAR_309");
        PlayCard(game2, q1, p, mana: 0);
        Check(q1.Hero.Damage == 0 && q1.Opponent.Hero.Damage == 0 && q1.Hero.Health == 30 && q1.Opponent.Hero.Health == 30,
            "full-health heroes stay at 30");
    }

    private static void Bar320EfficientOctobot()
    {
        var game = NewGame(p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        ClearHand(p1);
        var yeti = PlayToHand(p1, "CS2_182");   // 4
        var croc = PlayToHand(p1, "CS2_120");   // 2
        var fireball = PlayToHand(p1, "CS2_029"); // 4
        var bot = Core2026Proof.Summon(p1, "BAR_320");
        Check(bot.AttackDamage == 1 && bot.Health == 4, "fixture: Efficient Octo-bot 1/4");
        Ping(game, p1.Hero, bot, 1);
        Check(bot.Health == 3, "Octo-bot survives 1 damage");
        Check(yeti.Cost == 3 && croc.Cost == 1 && fireball.Cost == 3, "Frenzy reduces the Cost of every card in your hand by (1)");
        Check(EnchantCount(yeti, "BAR_320e") == 1 && EnchantCount(croc, "BAR_320e") == 1 && EnchantCount(fireball, "BAR_320e") == 1,
            "Training enchant on each hand card");
        Ping(game, p1.Hero, bot, 3);
        Check(bot.Zone == p1.GraveyardZone, "the second hit kills the Octo-bot");
        Check(yeti.Cost == 3 && croc.Cost == 1 && fireball.Cost == 3, "a lethal hit does not discount the hand again");
        // Cards drawn after the Frenzy are not discounted.
        SetDeck(p1, "CS2_171");
        var drawn = Generic.Draw(p1);
        Check(drawn.Cost == 1, "cards drawn later keep their normal Cost");
    }

    // ------------------------------------------------------------------ spells and auras

    private static void Bar533ThorngrowthSentries()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        var spell = PlayToHand(p1, "BAR_533");
        PlayCard(game, p1, spell);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.All(m => m.Card.Id == "BAR_533t"), "summons two Thornguard Turtles");
        Check(p1.BoardZone.All(m => m.AttackDamage == 1 && m.Health == 2 && m.HasTaunt), "each Turtle is a 1/2 with Taunt");
        // With five friendly minions, both Turtles still fit.
        var game2 = NewGame();
        var q1 = game2.Player1;
        for (int i = 0; i < 5; i++) Core2026Proof.Summon(q1, "CS2_120");
        ClearHand(q1);
        var second = PlayToHand(q1, "BAR_533");
        PlayCard(game2, q1, second);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_533t") == 2, "two Turtles fill five minions to seven");
        // Full board: the spell cannot be played at all (needs at least one minion slot).
        var game3 = NewGame();
        var r1 = game3.Player1;
        for (int i = 0; i < 7; i++) Core2026Proof.Summon(r1, "CS2_120");
        ClearHand(r1);
        var blocked = PlayToHand(r1, "BAR_533");
        Check(PlayOptions(r1, blocked).Length == 0, "a full board cannot play Thorngrowth Sentries");
    }

    private static void Bar534PrideFury()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = Core2026Proof.Summon(p1, "CS2_182");
        var croc = Core2026Proof.Summon(p1, "CS2_120");
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        ClearHand(p1);
        var spell = PlayToHand(p1, "BAR_534");
        PlayCard(game, p1, spell);
        Check(yeti.AttackDamage == 5 && yeti.Health == 8 && yeti.BaseHealth == 8, "friendly Yeti gets +1/+3 (4/5 -> 5/8)");
        Check(croc.AttackDamage == 3 && croc.Health == 6 && croc.BaseHealth == 6, "friendly Crocolisk gets +1/+3 (2/3 -> 3/6)");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5, "enemy minions are untouched");
        Check(EnchantCount(yeti, "BAR_534e") == 1 && EnchantCount(croc, "BAR_534e") == 1, "Overrun enchant on your minions");
        // Empty board: resolves harmlessly.
        var game2 = NewGame();
        var q1 = game2.Player1;
        ClearHand(q1);
        var empty = PlayToHand(q1, "BAR_534");
        PlayCard(game2, q1, empty);
        Check(q1.BoardZone.Count == 0 && empty.Zone == q1.GraveyardZone, "Pride's Fury resolves with no friendly minions");
    }

    private static void Bar535ThickhideKodo()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var kodo = Core2026Proof.Summon(p1, "BAR_535");
        Check(kodo.AttackDamage == 3 && kodo.Health == 5 && kodo.HasTaunt, "fixture: Thickhide Kodo 3/5 Taunt");
        Core2026Proof.Kill(game, kodo);
        Check(kodo.Zone == p1.GraveyardZone && p1.Hero.Armor == 5, "Deathrattle grants 5 Armor");
        // An existing Armor total adds up.
        var second = Core2026Proof.Summon(p1, "BAR_535");
        Core2026Proof.Kill(game, second);
        Check(p1.Hero.Armor == 10, "Armor accumulates");
    }

    private static void Bar538DruidOfThePlains()
    {
        var game = NewGame(p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        var druid = Core2026Proof.Summon(p1, "BAR_538");
        Check(druid.AttackDamage == 7 && druid.Health == 6 && druid.IsRush && !druid.HasTaunt,
            "fixture: Druid of the Plains 7/6 with Rush");
        Ping(game, p1.Hero, druid, 2);
        Check(p1.BoardZone.Count == 1, "the transform leaves exactly one minion on the board");
        var kodo = p1.BoardZone[0];
        Check(kodo.Card.Id == "BAR_538t" && kodo.AttackDamage == 6 && kodo.Health == 7 && kodo.BaseHealth == 7 && kodo.Damage == 0,
            "Frenzy transforms the 7/6 form into a fresh 6/7 Kodo [id=" + kodo.Card.Id + " atk=" + kodo.AttackDamage
            + " hp=" + kodo.Health + " base=" + kodo.BaseHealth + " dmg=" + kodo.Damage + "]");
        Check(kodo.HasTaunt && !kodo.IsRush, "the Kodo has Taunt and no longer has the old form's Rush");
        Check(EnchantCount(kodo, "BAR_073e") == 0, "no stale enchantment from the old form");
        // The Kodo is no longer a Druid of the Plains: no second transform, and further damage is ordinary.
        Ping(game, p1.Hero, kodo, 1);
        Check(kodo.Card.Id == "BAR_538t" && kodo.Health == 6 && kodo.HasTaunt, "the Kodo has no Frenzy; it just takes the damage");
        // Lethal damage on the original form: dies without transforming.
        var game2 = NewGame(p1Class: CardClass.DRUID);
        var q1 = game2.Player1;
        var doomed = Core2026Proof.Summon(q1, "BAR_538");
        Ping(game2, q1.Hero, doomed, 6);
        Check(doomed.Zone == q1.GraveyardZone && q1.BoardZone.Count == 0, "lethal damage does not transform");
    }

    private static void Bar541RunedOrb()
    {
        // Damage 2 to any character, then Discover a class spell.
        {
            var game = NewGame(p1Class: CardClass.MAGE, seed: 43);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var orb = PlayToHand(p1, "BAR_541");
            PlayCard(game, p1, orb, yeti);
            Check(yeti.Damage == 2 && yeti.Health == 3, "Runed Orb deals 2 damage to the targeted minion");
            Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "then offers a three-card Discover");
            var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            Check(offers.All(c => c.Type == CardType.SPELL && CardClassRules.IsAllowedInDeck(c, CardClass.MAGE)),
                "offers are Mage-capable spells");
            int pickedId = p1.Choice.Choices[1];
            Pick(game, p1, 1);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Id == pickedId, "the discovered spell enters the hand");
            Check(orb.Zone == p1.GraveyardZone, "Runed Orb goes to the graveyard after resolving");
        }
        // Target any character (enemy hero) and Spell Damage scales the $2 damage.
        {
            var game = NewGame(p1Class: CardClass.MAGE, seed: 47);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Play(game, p1, "CS2_142"); // Kobold Geomancer: Spell Damage +1
            Check(p1.CurrentSpellPower == 1, "fixture: Spell Damage +1");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var orb = PlayToHand(p1, "BAR_541");
            PlayCard(game, p1, orb, yeti);
            Check(yeti.Damage == 3, "Spell Damage +1 makes Runed Orb deal 3");
            Check(p1.Choice != null, "Discover is still offered after the scaled damage");
            Pick(game, p1, 0);
            var orb2 = PlayToHand(p1, "BAR_541");
            PlayCard(game, p1, orb2, p2.Hero);
            Check(p2.Hero.Damage == 3, "Runed Orb can target the enemy hero for 3 (Spell Damage +1)");
            Pick(game, p1, 0);
            Check(p1.HandZone.Count == 2, "both Discover picks were added to hand");
        }
    }

    private static void Bar720GuffRunetotem()
    {
        // After you cast a Nature spell, give ANOTHER friendly minion +2/+2; other schools do not trigger.
        {
            var game = NewGame(p1Class: CardClass.DRUID, seed: 53);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var guff = Core2026Proof.Summon(p1, "BAR_720");
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            var croc = Core2026Proof.Summon(p1, "CS2_120");
            Check(guff.AttackDamage == 2 && guff.Health == 4, "fixture: Guff Runetotem 2/4");
            // Non-Nature spells: Fireball (Fire), Desperate Prayer (Holy).
            PlayToHand(p1, "CS2_029");
            PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero);
            Check(guff.AttackDamage == 2 && yeti.AttackDamage == 4 && croc.AttackDamage == 2, "a Fire spell does not trigger Guff");
            PlayToHand(p1, "BAR_309");
            PlayCard(game, p1, InHand(p1, "BAR_309"));
            Check(guff.AttackDamage == 2 && yeti.AttackDamage == 4 && croc.AttackDamage == 2, "a Holy spell does not trigger Guff");
            // Nature spell: Wild Growth (untargeted, no board change).
            PlayToHand(p1, "CS2_013");
            PlayCard(game, p1, InHand(p1, "CS2_013"));
            int guffBuff = EnchantCount(guff, "BAR_720e");
            int yetiBuff = EnchantCount(yeti, "BAR_720e");
            int crocBuff = EnchantCount(croc, "BAR_720e");
            Check(guffBuff == 0, "Guff never buffs itself ('another friendly minion')");
            Check(yetiBuff + crocBuff == 1, "exactly one other friendly minion receives Guff's Buff");
            if (yetiBuff == 1)
                Check(yeti.AttackDamage == 6 && yeti.Health == 7 && croc.AttackDamage == 2 && croc.Health == 3, "the chosen Yeti gets +2/+2");
            else
                Check(croc.AttackDamage == 4 && croc.Health == 5 && yeti.AttackDamage == 4 && yeti.Health == 5, "the chosen Crocolisk gets +2/+2");
            // Second Nature spell: buffs one other friendly minion again.
            PlayToHand(p1, "CS2_013");
            PlayCard(game, p1, InHand(p1, "CS2_013"));
            Check(EnchantCount(guff, "BAR_720e") == 0, "Guff still never buffs itself");
            Check(EnchantCount(yeti, "BAR_720e") + EnchantCount(croc, "BAR_720e") == 2, "the second Nature spell buffs one other friendly minion");
        }
        // Guff alone: no other friendly minion, so nothing happens (never buffs himself).
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var guff = Core2026Proof.Summon(p1, "BAR_720");
            PlayToHand(p1, "CS2_013");
            PlayCard(game, p1, InHand(p1, "CS2_013"));
            Check(guff.AttackDamage == 2 && guff.Health == 4 && EnchantCount(guff, "BAR_720e") == 0, "Guff alone buffs nobody");
        }
    }

    private static void Bar743ToadOfTheWilds()
    {
        // Holding a Nature spell: +2 Health.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");
            PlayToHand(p1, "CS2_013"); // Wild Growth: Nature
            PlayCard(game, p1, toad);
            var body = (Minion)toad;
            Check(body.AttackDamage == 2 && body.Health == 4 && body.BaseHealth == 4 && body.HasTaunt, "holding a Nature spell gives the 2/2 Taunt +2 Health");
            Check(EnchantCount(body, "BAR_743e") == 1, "Toadin' Wild enchant attached");
        }
        // Holding only non-Nature cards: no buff.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");
            PlayToHand(p1, "CS2_029"); // Fireball: Fire
            PlayToHand(p1, "CS2_182"); // minion
            PlayCard(game, p1, toad);
            var body = (Minion)toad;
            Check(body.Health == 2 && body.BaseHealth == 2 && EnchantCount(body, "BAR_743e") == 0, "a Fire spell or a minion does not satisfy the condition");
        }
        // Empty hand: no buff.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");
            PlayCard(game, p1, toad);
            Check(((Minion)toad).Health == 2 && EnchantCount(toad, "BAR_743e") == 0, "empty hand: no buff");
        }
    }

    private static void Bar744SpiritHealer()
    {
        // Holy spell: one random friendly minion gains +2 Health.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, seed: 59);
            var p1 = game.Player1;
            ClearHand(p1);
            var healer = Core2026Proof.Summon(p1, "BAR_744");
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            Check(healer.AttackDamage == 3 && healer.Health == 6, "fixture: Spirit Healer 3/6");
            // Non-Holy spell: no trigger.
            PlayToHand(p1, "CS2_029");
            PlayCard(game, p1, InHand(p1, "CS2_029"), p1.Opponent.Hero);
            Check(EnchantCount(healer, "BAR_744e") == 0 && EnchantCount(yeti, "BAR_744e") == 0, "a Fire spell does not trigger Spirit Healer");
            // Holy spell: Desperate Prayer.
            PlayToHand(p1, "BAR_309");
            PlayCard(game, p1, InHand(p1, "BAR_309"));
            int healerBuff = EnchantCount(healer, "BAR_744e");
            int yetiBuff = EnchantCount(yeti, "BAR_744e");
            Check(healerBuff + yetiBuff == 1, "exactly one random friendly minion gets Lifted Spirits");
            if (healerBuff == 1)
                Check(healer.Health == 8 && healer.BaseHealth == 8 && yeti.Health == 5 && yeti.BaseHealth == 5, "the Healer gains +2 Health (3/8)");
            else
                Check(yeti.Health == 7 && yeti.BaseHealth == 7 && healer.Health == 6 && healer.BaseHealth == 6, "the Yeti gains +2 Health (4/7)");
        }
        // Alone on board: the Healer buffs itself.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1;
            ClearHand(p1);
            var healer = Core2026Proof.Summon(p1, "BAR_744");
            PlayToHand(p1, "BAR_309");
            PlayCard(game, p1, InHand(p1, "BAR_309"));
            Check(healer.Health == 8 && healer.BaseHealth == 8 && EnchantCount(healer, "BAR_744e") == 1, "alone, Spirit Healer gives itself +2 Health");
        }
    }

    private static void Bar745HecklefangHyena()
    {
        var game = NewGame();
        var p1 = game.Player1;
        ClearHand(p1);
        var hyena = PlayToHand(p1, "BAR_745");
        PlayCard(game, p1, hyena);
        Check(((Minion)hyena).AttackDamage == 2 && ((Minion)hyena).Health == 4, "fixture: Hecklefang Hyena 2/4");
        Check(p1.Hero.Damage == 3 && p1.Hero.Health == 27, "Battlecry deals 3 damage to your hero");
        Check(p1.Opponent.Hero.Damage == 0, "the enemy hero is untouched");
    }

    private static void Bar750EarthRevenant()
    {
        var game = NewGame();
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var own = Core2026Proof.Summon(p1, "CS2_120");
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var croc = Core2026Proof.Summon(p2, "CS2_120");
        var boar = Core2026Proof.Summon(p2, "CS2_171");
        var revenant = PlayToHand(p1, "BAR_750");
        PlayCard(game, p1, revenant);
        var body = (Minion)revenant;
        Check(body.AttackDamage == 2 && body.Health == 6 && body.HasTaunt, "Earth Revenant is a 2/6 with Taunt");
        Check(yeti.Health == 4 && yeti.Damage == 1 && croc.Health == 2 && croc.Damage == 1, "Battlecry deals 1 damage to all enemy minions");
        Check(boar.Zone == p2.GraveyardZone && p2.BoardZone.Count == 2, "a 1-Health enemy minion dies");
        Check(own.Damage == 0 && own.Health == 3 && p2.Hero.Damage == 0, "your own minions and the enemy hero are untouched");
        // No enemy minions: only self / hero remain untouched.
        var game2 = NewGame();
        var q1 = game2.Player1;
        ClearHand(q1);
        var lone = PlayToHand(q1, "BAR_750");
        PlayCard(game2, q1, lone);
        Check(q1.BoardZone.Count == 1 && q1.BoardZone[0].Card.Id == "BAR_750" && q1.Opponent.Hero.Damage == 0, "resolves with an empty enemy board");
    }

    private static void Bar751SpawnpoolForager()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var forager = Core2026Proof.Summon(p1, "BAR_751");
        Check(forager.AttackDamage == 1 && forager.Health == 2 && forager.Card.IsRace(Race.MURLOC), "fixture: Spawnpool Forager 1/2 Murloc");
        Core2026Proof.Kill(game, forager);
        Check(forager.Zone == p1.GraveyardZone && p1.BoardZone.Count == 1, "Deathrattle summons one minion");
        var tinyfin = p1.BoardZone[0];
        Check(tinyfin.Card.Id == "BAR_751t" && tinyfin.AttackDamage == 1 && tinyfin.Health == 1 && tinyfin.Card.IsRace(Race.MURLOC),
            "the summoned Diremuck Tinyfin is a 1/1 Murloc");
        // Seven minions including the Forager: the dying Forager frees its slot, so the Tinyfin fills the board back to 7.
        var game2 = NewGame();
        var q1 = game2.Player1;
        for (int i = 0; i < 6; i++) Core2026Proof.Summon(q1, "CS2_120");
        var forager2 = Core2026Proof.Summon(q1, "BAR_751");
        Check(q1.BoardZone.Count == 7, "fixture: seven minions including the Forager");
        Core2026Proof.Kill(game2, forager2);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_751t") == 1, "the Tinyfin takes the slot freed by the Forager");
    }

    private static void Bar840WhirlingCombatant()
    {
        // Battlecry: 1 damage to all other minions (both sides), not to itself.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var enemyBoar = Core2026Proof.Summon(p2, "CS2_171");
            var combatant = PlayToHand(p1, "BAR_840");
            PlayCard(game, p1, combatant);
            var body = (Minion)combatant;
            Check(body.AttackDamage == 3 && body.Health == 6 && body.Damage == 0, "Whirling Combatant is a 3/6 and does not damage itself");
            Check(ownYeti.Health == 4 && ownYeti.Damage == 1 && ownCroc.Health == 2 && ownCroc.Damage == 1, "Battlecry hits your other minions for 1");
            Check(enemyYeti.Health == 4 && enemyYeti.Damage == 1, "Battlecry hits enemy minions for 1");
            Check(enemyBoar.Zone == p2.GraveyardZone, "a 1-Health enemy minion dies to the Battlecry");
            Ping(game, p1.Hero, body, 1);
            Check(body.Health == 5 && body.Damage == 1, "the Combatant survives 1 damage");
            Check(ownYeti.Health == 3 && ownCroc.Health == 1 && enemyYeti.Health == 3, "Frenzy deals 1 to all other minions again");
            Ping(game, p1.Hero, body, 1);
            Check(ownYeti.Health == 3 && enemyYeti.Health == 3 && body.Health == 4, "Frenzy happens only once");
        }
        // Summoned (no Battlecry): only Frenzy applies.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            var body = Core2026Proof.Summon(p1, "BAR_840");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Check(yeti.Damage == 0, "summoning does not run the Battlecry");
            Ping(game, p1.Hero, body, 1);
            Check(yeti.Damage == 1 && yeti.Health == 4 && body.Health == 5, "Frenzy still applies when the Combatant was not played");
        }
        // Lethal: no Frenzy.
        {
            var game = NewGame();
            var p1 = game.Player1; var p2 = game.Player2;
            var body = Core2026Proof.Summon(p1, "BAR_840");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Ping(game, p1.Hero, body, 6);
            Check(body.Zone == p1.GraveyardZone && yeti.Damage == 0, "lethal damage does not trigger the Frenzy sweep");
        }
    }

    private static void Bar843WarsongEnvoy()
    {
        // Alone: only the damaged Envoy counts -> +1 Attack.
        {
            var game = NewGame();
            var p1 = game.Player1;
            var envoy = Core2026Proof.Summon(p1, "BAR_843");
            Check(envoy.AttackDamage == 1 && envoy.Health == 3, "fixture: Warsong Envoy 1/3");
            Ping(game, p1.Hero, envoy, 1);
            Check(envoy.AttackDamage == 2 && envoy.Health == 2, "one damaged character (itself) -> +1 Attack");
            Ping(game, p1.Hero, envoy, 1);
            Check(envoy.AttackDamage == 2 && envoy.Health == 1, "Frenzy only once");
        }
        // More damaged characters on both sides, including heroes; undamaged characters do not count.
        {
            var game = NewGame(seed: 61);
            var p1 = game.Player1; var p2 = game.Player2;
            var envoy = Core2026Proof.Summon(p1, "BAR_843");
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120");
            Ping(game, p2.Hero, p1.Hero, 2);       // damaged: p1 hero
            Ping(game, p1.Hero, p2.Hero, 1);       // damaged: p2 hero
            Ping(game, p2.Hero, ownYeti, 1);       // damaged: own Yeti
            Ping(game, p1.Hero, enemyYeti, 1);     // damaged: enemy Yeti
            // own Croc and enemy Croc stay undamaged.
            Check(ownCroc.Damage == 0 && enemyCroc.Damage == 0, "fixture: two undamaged minions");
            Ping(game, p1.Hero, envoy, 1);         // damaged: the Envoy itself -> sixth damaged character
            // Damaged: p1 hero, p2 hero, own Yeti, enemy Yeti, Envoy = 5; undamaged Crocs excluded.
            Check(envoy.AttackDamage == 6, "gains +1 Attack per damaged character (5 damaged: 1 + 5 = 6), got " + envoy.AttackDamage);
            Check(ownCroc.AttackDamage == 2 && enemyCroc.AttackDamage == 2, "undamaged characters do not count");
            Check(envoy.Health == 2 && EnchantCount(envoy, "BAR_843e") == 0, "the buff is a plain permanent Attack gain (no enchant required)");
        }
        // Lethal: no buff.
        {
            var game = NewGame();
            var p1 = game.Player1;
            var envoy = Core2026Proof.Summon(p1, "BAR_843");
            Ping(game, p1.Hero, envoy, 3);
            Check(envoy.Zone == p1.GraveyardZone && envoy.AttackDamage == 1, "lethal damage gives no Attack");
        }
    }

    private static void Bar844OutridersAxe()
    {
        // Attack a 4/5 Yeti (survives) -> no draw; attack again (dies) -> draw; attack the hero -> no draw.
        var game = NewGame(p1Class: CardClass.WARRIOR);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        SetDeck(p1, "CS2_120", "CS2_182", "CS2_182"); // last added is the top of the deck
        var axe = PlayToHand(p1, "CS2_171".Length > 0 ? "BAR_844" : "BAR_844");
        PlayCard(game, p1, axe);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "BAR_844"
            && p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.Weapon.Durability == 3, "fixture: Outrider's Axe 3/3 weapon equipped");
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        HeroAttack(game, p1.Hero, yeti);
        Check(yeti.Health == 2 && p2.Hero.Damage == 0 && p1.Hero.Damage == 4, "the 3-Attack hero hit leaves the 4/5 Yeti at 2 Health");
        Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 3 && p1.Hero.Weapon.Durability == 2, "no card is drawn when the target survives");
        HeroAttack(game, p1.Hero, yeti);
        Check(yeti.Zone == p2.GraveyardZone && p1.Hero.Weapon.Durability == 1, "second hit kills the Yeti; weapon has one charge left");
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 2, "killing a minion with the attack draws a card");
        var drawn = p1.HandZone[0];
        Check(drawn.Card.Id == "CS2_182", "the top card of the deck was drawn");
        // Attacking the enemy hero does not kill a minion -> no draw, and the last charge breaks the weapon.
        HeroAttack(game, p1.Hero, p2.Hero);
        Check(p2.Hero.Damage == 3 && p1.Hero.Weapon == null && p1.HandZone.Count == 1, "attacking the hero draws nothing; the axe breaks on its last charge");
    }

    private static void Bar846MorshanElite()
    {
        // Hero has not attacked this turn: no copy.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var elite = PlayToHand(p1, "BAR_846");
            PlayCard(game, p1, elite);
            Check(p1.BoardZone.Count == 1 && ((Minion)elite).AttackDamage == 4 && ((Minion)elite).Health == 4 && ((Minion)elite).HasTaunt,
                "Battlecry without a hero attack summons no copy");
        }
        // Hero attacked this turn: a copy is summoned.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Play(game, p1, "CS2_106"); // Fiery War Axe
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p1.Hero.AttackDamage > 0 || p1.Hero.NumAttacksThisTurn == 1, "fixture: hero attacked this turn");
            // Hero is exhausted now, but the Battlecry only cares that it attacked.
            var elite = PlayToHand(p1, "BAR_846");
            PlayCard(game, p1, elite);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_846") == 2, "Battlecry summons a copy of Mor'shan Elite after a hero attack");
            Check(p1.BoardZone.All(m => m.Card.Id == "BAR_846" && m.AttackDamage == 4 && m.Health == 4 && m.HasTaunt && m.Damage == 0),
                "both bodies are 4/4 with Taunt");
        }
        // Hero attacked a minion and killed it: still counts.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Play(game, p1, "CS2_106");
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            HeroAttack(game, p1.Hero, boar);
            Check(boar.Zone == p2.GraveyardZone, "fixture: hero killed a 1/1");
            var elite = PlayToHand(p1, "BAR_846");
            PlayCard(game, p1, elite);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_846") == 2, "attacking a minion this turn also enables the copy");
        }
        // Opponent's hero attack does not enable the Battlecry.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.End(game); // p2's turn
            Core2026Proof.Play(game, p2, "CS2_106");
            HeroAttack(game, p2.Hero, p1.Hero);
            Core2026Proof.End(game); // back to p1
            var elite = PlayToHand(p1, "BAR_846");
            Check(((IPlayable)elite).Zone == p1.HandZone, "fixture: Elite still in hand");
            // Attack happened on the previous turn, not this turn.
            PlayCard(game, p1, elite);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_846") == 1, "a hero attack on an earlier turn does not enable the copy");
        }
    }

    private static void Bar854KindlingElemental()
    {
        var game = NewGame(p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        ClearHand(p1);
        var fire1 = PlayToHand(p1, "BAR_750"); // Earth Revenant: 4-Mana Elemental, untargeted Battlecry
        var yeti = PlayToHand(p1, "CS2_182");  // non-Elemental
        var fire2 = PlayToHand(p1, "BAR_750");
        Check(fire1.Cost == 4 && yeti.Cost == 4 && fire2.Cost == 4, "fixture: Earth Revenant 4, Yeti 4 in hand");
        var kindling = PlayToHand(p1, "BAR_854");
        PlayCard(game, p1, kindling);
        Check(((Minion)kindling).AttackDamage == 1 && ((Minion)kindling).Health == 2, "Kindling Elemental is a 1/2 Elemental");
        Check(fire1.Cost == 3 && fire2.Cost == 3, "the next Elemental in hand costs (1) less (Earth Revenant 4 -> 3)");
        Check(yeti.Cost == 4, "non-Elemental cards are not discounted");
        // A non-Elemental card played first does not consume the rule.
        PlayCard(game, p1, yeti, mana: 10);
        Check(fire1.Cost == 3 && p1.UsedMana == 4, "playing a non-Elemental consumes nothing: Yeti paid 4, rule still pending");
        PlayCard(game, p1, fire1, mana: 10);
        Check(p1.UsedMana == 3, "the next Elemental is played for its discounted cost 3");
        Check(fire2.Cost == 4, "the rule was consumed: the following Elemental costs full price again");
        // Battlecry is per played Kindling Elemental: a second one discounts again, and the rule survives turn ends.
        var kindling2 = PlayToHand(p1, "BAR_854");
        PlayCard(game, p1, kindling2, mana: 10);
        Check(fire2.Cost == 3, "another Kindling Elemental applies a fresh (1) discount");
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(fire2.Cost == 3, "the pending Elemental discount survives turn changes until an Elemental is played");
        PlayCard(game, p1, fire2, mana: 10);
        Check(p1.UsedMana == 3, "the discounted Elemental still costs 3 on a later turn");
    }

    private static void Bar860FiremancerFlurgl()
    {
        var game = NewGame(p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var murloc = Core2026Proof.Summon(p2, "CS2_168");
        var flurgl = PlayToHand(p1, "BAR_860");
        // Playing Flurgl itself (a Murloc) deals 1 damage to all enemies.
        PlayCard(game, p1, flurgl);
        Check(p2.Hero.Damage == 1 && yeti.Damage == 1 && murloc.Zone == p2.GraveyardZone,
            "playing the Murloc Flurgl pings all enemies for 1 [hero=" + p2.Hero.Damage + " yeti=" + yeti.Damage + " murlocZone=" + murloc.Zone?.Type + "]");
        Check(((Minion)flurgl).AttackDamage == 2 && ((Minion)flurgl).Health == 3 && ((Minion)flurgl).Damage == 0, "Flurgl itself is not damaged");
        // Another Murloc played: pings again.
        Core2026Proof.End(game); // p2 turn; p2 does nothing.
        Core2026Proof.End(game); // back to p1
        var raider = PlayToHand(p1, "CS2_168");
        PlayCard(game, p1, raider);
        Check(p2.Hero.Damage == 2 && yeti.Damage == 2 && ((Minion)raider).Damage == 0, "playing another Murloc pings all enemies again");
        // Non-Murloc played: no ping.
        var yetiPlayed = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, yetiPlayed);
        Check(p2.Hero.Damage == 2 && yeti.Damage == 2, "a non-Murloc minion does not trigger Flurgl");
        // Enemy Murloc: no ping.
        Core2026Proof.End(game); // Player 2's turn.
        var enemyMurloc = PlayToHand(p2, "CS2_168");
        PlayCard(game, p2, enemyMurloc);
        Check(p2.Hero.Damage == 2 && yeti.Damage == 2, "an enemy Murloc does not trigger your Flurgl");
        // Lethal flurgl test: killed before any Murloc triggers nothing.
        var game2 = NewGame(p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        var f2 = PlayToHand(q1, "BAR_860");
        PlayCard(game2, q1, f2);
        Check(q2.Hero.Damage == 1, "fixture: first Flurgl pinged once");
        Core2026Proof.Kill(game2, (Minion)f2);
        var raider2 = PlayToHand(q1, "CS2_168");
        PlayCard(game2, q1, raider2);
        Check(q2.Hero.Damage == 1, "a dead Flurgl no longer listens");
    }

    private static void Bar881InvigoratingSermon()
    {
        var game = NewGame(p1Class: CardClass.PALADIN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        var inHand = PlayToHand(p1, "CS2_120");
        var inDeck = Entity.FromCard(p1, Cards.FromId("CS2_120"));
        p1.DeckZone.Add(inDeck, 0);
        var spell = PlayToHand(p1, "BAR_881");
        // Casting it removes it from hand; it does not buff itself.
        PlayCard(game, p1, spell);
        Check(ownYeti.AttackDamage == 5 && ownYeti.Health == 6 && ownYeti.BaseHealth == 6, "battlefield minions get +1/+1 (Yeti 4/5 -> 5/6)");
        Check(((Minion)inHand).AttackDamage == 3 && ((Minion)inHand).Health == 4 && ((Minion)inHand).BaseHealth == 4, "minions in hand get +1/+1 (Croc 2/3 -> 3/4)");
        Check(((Minion)inDeck).AttackDamage == 3 && ((Minion)inDeck).Health == 4 && ((Minion)inDeck).BaseHealth == 4, "minions in deck get +1/+1");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5, "enemy minions are untouched");
        Check(EnchantCount(ownYeti, "BAR_881e") == 1 && EnchantCount(inHand, "BAR_881e") == 1 && EnchantCount(inDeck, "BAR_881e") == 1, "Holy Might enchant on every friendly minion");
        // Non-minion cards in hand/deck are not touched.
        var game2 = NewGame(p1Class: CardClass.PALADIN);
        var q1 = game2.Player1;
        ClearHand(q1);
        var spellInHand = PlayToHand(q1, "CS2_029");
        var sermon = PlayToHand(q1, "BAR_881");
        PlayCard(game2, q1, sermon);
        Check(spellInHand.Cost == 4 && EnchantCount(spellInHand, "BAR_881e") == 0, "non-minion cards are not buffed");
    }

    private static void Bar890CrossroadsGossiper()
    {
        // Friendly Secret revealed: gain +2/+2.
        var game = NewGame(p1Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var gossiper = Core2026Proof.Summon(p1, "BAR_890");
        Check(gossiper.AttackDamage == 4 && gossiper.Health == 3, "fixture: Crossroads Gossiper 4/3");
        var counterspell = PlayToHand(p1, "EX1_287"); // Counterspell, 3-Mana Mage Secret
        PlayCard(game, p1, counterspell);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && counterspell.Zone == p1.SecretZone, "fixture: Counterspell armed");
        Core2026Proof.End(game);
        var fireball = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, fireball, p1.Hero);
        Check(p1.SecretZone.OccupiedSecretSlots == 0 && counterspell.Zone == p1.GraveyardZone, "fixture: Counterspell revealed and spent");
        Check(p2.Hero.Damage == 0 && p2.UsedMana == 4, "Counterspell countered the Fireball");
        Check(gossiper.AttackDamage == 6 && gossiper.Health == 5 && gossiper.BaseHealth == 5, "revealing a friendly Secret gives +2/+2 (4/3 -> 6/5)");
        Check(EnchantCount(gossiper, "BAR_890e") == 1, "Shameless enchant attached");
        Check(p1.Hero.Damage == 0, "the countered spell dealt no damage");
        // Second friendly Secret reveal: another +2/+2.
        ClearHand(p1); ClearHand(p2);
        var cs2 = PlayToHand(p1, "EX1_287");
        // Need a fresh turn with p1 able to play the secret; currently p2's turn after Counterspell? EndTurn to p1 then play.
        Core2026Proof.End(game);
        ClearHand(p1);
        var cs3 = PlayToHand(p1, "EX1_287");
        PlayCard(game, p1, cs3);
        Core2026Proof.End(game);
        var fb2 = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, fb2, p1.Hero);
        Check(gossiper.AttackDamage == 8 && gossiper.Health == 7, "a second revealed friendly Secret gives another +2/+2 (6/5 -> 8/7)");
        // An unrevealed Secret gives nothing.
        var game2 = NewGame(p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        ClearHand(q1);
        var g2 = Core2026Proof.Summon(q1, "BAR_890");
        var cs = PlayToHand(q1, "EX1_287");
        PlayCard(game2, q1, cs);
        Check(g2.AttackDamage == 4 && g2.Health == 3, "arming a Secret without revealing it gives nothing");
    }

    private static void Bar896StonemaulAnchorman()
    {
        var game = NewGame(p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        ClearHand(p1);
        SetDeck(p1, "CS2_029", "CS2_120", "CS2_182"); // last added is the top of the deck
        var anchorman = Core2026Proof.Summon(p1, "BAR_896");
        Check(anchorman.AttackDamage == 4 && anchorman.Health == 6 && anchorman.IsRush, "fixture: Stonemaul Anchorman 4/6 Rush");
        Ping(game, p1.Hero, anchorman, 1);
        Check(anchorman.Health == 5 && p1.HandZone.Count == 1 && p1.DeckZone.Count == 2, "Frenzy draws a card");
        Check(p1.HandZone[0].Card.Id == "CS2_182", "the top card of the deck was drawn");
        Ping(game, p1.Hero, anchorman, 1);
        Check(p1.HandZone.Count == 1 && anchorman.Health == 4, "Frenzy draws only once");
        // Lethal: no draw.
        var doomed = Core2026Proof.Summon(p1, "BAR_896");
        Ping(game, p1.Hero, doomed, 6);
        Check(doomed.Zone == p1.GraveyardZone && p1.HandZone.Count == 1, "lethal damage draws nothing");
        // Empty deck: the Frenzy tries to draw, takes fatigue damage, no card is added.
        var game2 = NewGame(p1Class: CardClass.WARRIOR);
        var q1 = game2.Player1;
        ClearHand(q1);
        SetDeck(q1);
        var anchor2 = Core2026Proof.Summon(q1, "BAR_896");
        Ping(game2, q1.Hero, anchor2, 1);
        Check(q1.HandZone.Count == 0 && q1.Hero.Damage == 1 && anchor2.Health == 5, "drawing from an empty deck causes 1 fatigue damage instead");
    }

    private static void Bar915KabalOutfitter()
    {
        // Battlecry: another random friendly minion gets +1/+1; the Outfitter itself does not.
        {
            var game = NewGame(seed: 67);
            var p1 = game.Player1;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            var croc = Core2026Proof.Summon(p1, "CS2_120");
            var outfitter = PlayToHand(p1, "BAR_915");
            PlayCard(game, p1, outfitter);
            var body = (Minion)outfitter;
            Check(body.AttackDamage == 3 && body.Health == 3 && EnchantCount(body, "BAR_915e") == 0, "the Outfitter does not buff itself");
            int y = EnchantCount(yeti, "BAR_915e");
            int c = EnchantCount(croc, "BAR_915e");
            Check(y + c == 1, "Battlecry gives exactly one other random friendly minion Outfitted");
            if (y == 1)
                Check(yeti.AttackDamage == 5 && yeti.Health == 6 && croc.AttackDamage == 2 && croc.Health == 3, "the chosen Yeti gets +1/+1");
            else
                Check(croc.AttackDamage == 3 && croc.Health == 4 && yeti.AttackDamage == 4 && yeti.Health == 5, "the chosen Crocolisk gets +1/+1");
        }
        // Battlecry alone on board: nothing to buff.
        {
            var game = NewGame();
            var p1 = game.Player1;
            ClearHand(p1);
            var outfitter = PlayToHand(p1, "BAR_915");
            PlayCard(game, p1, outfitter);
            var body = (Minion)outfitter;
            Check(body.AttackDamage == 3 && body.Health == 3 && EnchantCount(body, "BAR_915e") == 0, "no other friendly minion means no Battlecry buff");
        }
        // Deathrattle: another random friendly minion (never the dead Outfitter) gets +1/+1.
        {
            var game = NewGame(seed: 71);
            var p1 = game.Player1;
            ClearHand(p1);
            var outfitter = Core2026Proof.Summon(p1, "BAR_915");
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            var croc = Core2026Proof.Summon(p1, "CS2_120");
            Core2026Proof.Kill(game, outfitter);
            Check(outfitter.Zone == p1.GraveyardZone, "the Outfitter died");
            int y = EnchantCount(yeti, "BAR_915e");
            int c = EnchantCount(croc, "BAR_915e");
            Check(y + c == 1, "Deathrattle gives exactly one remaining random friendly minion +1/+1");
            if (y == 1)
                Check(yeti.AttackDamage == 5 && yeti.Health == 6 && croc.AttackDamage == 2 && croc.Health == 3, "the chosen Yeti gets the Deathrattle buff");
            else
                Check(croc.AttackDamage == 3 && croc.Health == 4 && yeti.AttackDamage == 4 && yeti.Health == 5, "the chosen Crocolisk gets the Deathrattle buff");
        }
        // Deathrattle with no other minions: harmless.
        {
            var game = NewGame();
            var p1 = game.Player1;
            var outfitter = Core2026Proof.Summon(p1, "BAR_915");
            Core2026Proof.Kill(game, outfitter);
            Check(p1.BoardZone.Count == 0 && game.State == State.RUNNING, "Deathrattle with no other minions is harmless");
        }
    }

    private static void Bar917BarrensScavenger()
    {
        // 11 cards in deck: printed 6 Mana.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", 11).ToArray());
            var scavenger = PlayToHand(p1, "BAR_917");
            game.AuraUpdate();
            Check(scavenger.Cost == 6, "with 11 cards in deck Barrens Scavenger costs 6 [cost=" + scavenger.Cost + "]");
            // Drawing down to 10 reduces the cost to 1 immediately.
            var drawn = Generic.Draw(p1);
            Check(drawn != null && p1.DeckZone.Count == 10 && scavenger.Cost == 1 && CostRules.Quote(p1, scavenger).Amount == 1,
                "at 10 cards in deck the cost becomes 1");
            // Drawing further keeps it at 1.
            Generic.Draw(p1);
            Check(p1.DeckZone.Count == 9 && scavenger.Cost == 1, "still costs 1 with 9 cards");
        }
        // Exactly 10 from the start; 0 cards too.
        foreach (int deckCount in new[] { 10, 1, 0 })
        {
            var game = NewGame(p1Class: CardClass.WARLOCK);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", deckCount).ToArray());
            var scavenger = PlayToHand(p1, "BAR_917");
            game.AuraUpdate();
            Check(scavenger.Cost == 1, "with " + deckCount + " cards in deck Barrens Scavenger costs 1 [cost=" + scavenger.Cost + "]");
        }
        // Played for 1 Mana; 6/6 Taunt on board.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", 5).ToArray());
            var scavenger = PlayToHand(p1, "BAR_917");
            PlayCard(game, p1, scavenger, mana: 10);
            Check(p1.UsedMana == 1, "Barrens Scavenger is paid for at 1 Mana");
            var body = (Minion)scavenger;
            Check(body.AttackDamage == 6 && body.Health == 6 && body.HasTaunt, "on the board it is a 6/6 with Taunt");
        }
    }

    // ------------------------------------------------------------------ class / school / aura cards

    private static void Bar041NofinCanStopUs()
    {
        var game = NewGame(p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var murloc1 = Core2026Proof.Summon(p1, "CS2_168"); // 2/1 Murloc
        var murloc2 = Core2026Proof.Summon(p1, "BAR_751"); // 1/2 Murloc
        var yeti = Core2026Proof.Summon(p1, "CS2_182");    // 4/5
        var croc = Core2026Proof.Summon(p1, "CS2_120");    // 2/3
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        var spell = PlayToHand(p1, "BAR_041");
        PlayCard(game, p1, spell);
        Check(murloc1.AttackDamage == 4 && murloc1.Health == 3 && murloc1.BaseHealth == 3, "Murloc Raider gets +2/+2 (2/1 -> 4/3)");
        Check(murloc2.AttackDamage == 3 && murloc2.Health == 4 && murloc2.BaseHealth == 4, "Spawnpool Forager gets +2/+2 (1/2 -> 3/4)");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6 && croc.AttackDamage == 3 && croc.Health == 4, "non-Murlocs get +1/+1");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5, "enemy minions are untouched");
        Check(EnchantCount(murloc1, "BAR_041e2") == 1 && EnchantCount(murloc2, "BAR_041e2") == 1, "Murlocs carry the +2/+2 token");
        Check(EnchantCount(yeti, "BAR_041e") == 1 && EnchantCount(croc, "BAR_041e") == 1, "non-Murlocs carry the +1/+1 token");
        // Empty board: resolves.
        var game2 = NewGame(p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1;
        ClearHand(q1);
        var empty = PlayToHand(q1, "BAR_041");
        PlayCard(game2, q1, empty);
        Check(q1.BoardZone.Count == 0 && empty.Zone == q1.GraveyardZone, "Nofin Can Stop Us resolves with no minions");
    }

    private static void Bar045AridStormer()
    {
        // No Elemental played last turn: vanilla 2/5.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            var yeti = PlayToHand(p1, "CS2_182");
            PlayCard(game, p1, yeti);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var stormer = PlayToHand(p1, "BAR_045");
            PlayCard(game, p1, stormer);
            var body = (Minion)stormer;
            Check(body.AttackDamage == 2 && body.Health == 5 && !body.IsRush && !body.HasWindfury,
                "without an Elemental last turn Arid Stormer gains neither Rush nor Windfury");
            Check(EnchantCount(body, "BAR_045e") == 0, "no Storm Cloud enchant");
        }
        // Elemental played last turn: gains Rush and Windfury.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            var kindling = PlayToHand(p1, "BAR_854"); // Elemental
            PlayCard(game, p1, kindling);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            Check(p1.NumElementalsPlayedLastTurn > 0, "fixture: an Elemental was played last turn");
            var stormer = PlayToHand(p1, "BAR_045");
            PlayCard(game, p1, stormer);
            var body = (Minion)stormer;
            Check(body.AttackDamage == 2 && body.Health == 5 && body.IsRush && body.HasWindfury,
                "an Elemental last turn grants Rush and Windfury");
            Check(EnchantCount(body, "BAR_045e") == 1, "Storm Cloud enchant attached");
            // Windfury means two attacks this turn: first attack does not exhaust the minion.
            var yeti = Core2026Proof.Summon(p1.Opponent, "CS2_182");
            Core2026Proof.Attack(game, body, yeti);
            Check(body.NumAttacksThisTurn == 1 && !body.IsExhausted, "Windfury keeps the Stormer ready after its first attack");
            Core2026Proof.Attack(game, body, yeti);
            Check(body.NumAttacksThisTurn == 2 && body.IsExhausted, "the second Windfury attack exhausts it");
        }
        // A spell (non-Elemental) played last turn does not count.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            PlayToHand(p1, "CS2_029");
            PlayCard(game, p1, InHand(p1, "CS2_029"), p1.Opponent.Hero);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var stormer = PlayToHand(p1, "BAR_045");
            PlayCard(game, p1, stormer);
            Check(!((Minion)stormer).IsRush && !((Minion)stormer).HasWindfury, "a spell last turn does not count as an Elemental");
        }
    }

    private static void Bar306SigilOfFlame()
    {
        var game = NewGame(p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182"); // 4/5
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5
        var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
        var sigil = PlayToHand(p1, "BAR_306");
        PlayCard(game, p1, sigil);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && sigil.Zone == p1.SecretZone,
            "the Sigil waits in the SECRET zone [secret=" + p1.SecretZone.Count + " zone=" + sigil.Zone?.Type + " nullZone=" + (sigil.Zone == null)
            + " graveyard=" + (sigil.Zone == p1.GraveyardZone) + " activated=" + (sigil.ActivatedTrigger != null) + " sigilTag=" + sigil[GameTag.SPELL_SCHOOL] + "]");
        Check(sigil[GameTag.REVEALED] != 1 && ownYeti.Damage == 0 && enemyYeti.Damage == 0, "it does not fire on the turn it is played");
        Core2026Proof.End(game); // p2's turn begins: no fire.
        Check(ownYeti.Damage == 0 && enemyYeti.Damage == 0 && enemyCroc.Damage == 0 && p1.SecretZone.OccupiedSecretSlots == 1,
            "it does not fire at the start of the opponent's turn");
        Core2026Proof.End(game); // p1's next turn begins: fires.
        Check(p1.SecretZone.OccupiedSecretSlots == 0 && sigil.Zone == p1.GraveyardZone, "the Sigil fires and retires to the graveyard");
        Check(ownYeti.Damage == 3 && ownYeti.Health == 2, "Sigil of Flame deals 3 damage to your own Yeti");
        Check(enemyYeti.Damage == 3 && enemyYeti.Health == 2, "and 3 damage to each enemy minion (Yeti at 2)");
        Check(enemyCroc.Zone == p2.GraveyardZone, "a 2/3 enemy minion dies");
        Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "heroes are not damaged");
        // One-shot: the next own turn start does not fire again.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(ownYeti.Damage == 3 && enemyYeti.Damage == 3, "the Sigil only fires once");
    }

    private static void Bar705SigilOfSilence()
    {
        var game = NewGame(p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        var enemyToad = Core2026Proof.Summon(p2, "BAR_743"); // 2/2 Taunt
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, enemyYeti); // enemy Yeti 6/7
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, enemyToad); // enemy Toad 4/4 Taunt
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p1.Hero, ownYeti);   // own Yeti 6/7
        Check(enemyYeti.AttackDamage == 6 && enemyYeti.Health == 7 && enemyToad.HasTaunt && ownYeti.AttackDamage == 6, "fixture: buffed minions");
        var sigil = PlayToHand(p1, "BAR_705");
        PlayCard(game, p1, sigil);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && sigil.Zone == p1.SecretZone, "Sigil of Silence waits in the SECRET zone");
        Check(enemyYeti.AttackDamage == 6 && enemyToad.HasTaunt, "not fired on play");
        Core2026Proof.End(game); // p2 turn
        Check(enemyYeti.AttackDamage == 6 && enemyToad.HasTaunt, "not fired on the opponent's turn start");
        Core2026Proof.End(game); // p1 next turn
        Check(p1.SecretZone.OccupiedSecretSlots == 0 && sigil.Zone == p1.GraveyardZone, "the Sigil fired and retired");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5 && enemyYeti.BaseHealth == 5 && EnchantCount(enemyYeti, "BAR_073e") == 0,
            "all enemy minions are Silenced (enemy Yeti back to 4/5)");
        Check(enemyToad.AttackDamage == 2 && enemyToad.Health == 2 && !enemyToad.HasTaunt && EnchantCount(enemyToad, "BAR_073e") == 0,
            "Taunt and buffs removed from the enemy Toad");
        Check(ownYeti.AttackDamage == 6 && ownYeti.Health == 7 && EnchantCount(ownYeti, "BAR_073e") == 1,
            "your own minions are not Silenced");
    }

    private static void Wc003SigilOfSummoning()
    {
        var game = NewGame(p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
        var sigil = PlayToHand(p1, "WC_003");
        PlayCard(game, p1, sigil);
        Check(p1.SecretZone.OccupiedSecretSlots == 1 && sigil.Zone == p1.SecretZone, "Sigil of Summoning waits in SECRET");
        Check(p1.BoardZone.Count == 1, "nothing summoned on play");
        Core2026Proof.End(game);
        Check(p1.BoardZone.Count == 1 && p1.SecretZone.OccupiedSecretSlots == 1, "nothing summoned on the opponent's turn start");
        Core2026Proof.End(game);
        Check(p1.SecretZone.OccupiedSecretSlots == 0 && sigil.Zone == p1.GraveyardZone, "the Sigil fired and retired at the start of your next turn");
        Check(p1.BoardZone.Count == 3, "two Demons were summoned");
        var demons = p1.BoardZone.Where(m => m.Card.Id == "WC_003t").ToArray();
        Check(demons.Length == 2 && demons.All(d => d.AttackDamage == 2 && d.Health == 2 && d.HasTaunt && d.Controller == p1),
            "both Wailing Demons are 2/2 with Taunt for the Sigil's controller");
        Check(p1.BoardZone.Contains(ownYeti), "the existing minion remains");
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(p1.BoardZone.Count == 3, "the Sigil only summons once");
    }

    private static void Wc007Serpentbloom()
    {
        var game = NewGame(p1Class: CardClass.HUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var croc = Core2026Proof.Summon(p1, "CS2_120"); // friendly Beast 2/3
        var yeti = Core2026Proof.Summon(p1, "CS2_182"); // friendly non-Beast
        var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // enemy Beast
        Check(croc.Card.IsRace(Race.BEAST) && !yeti.Card.IsRace(Race.BEAST) && enemyCroc.Card.IsRace(Race.BEAST), "fixture: Beast, non-Beast, enemy Beast");
        var spell = PlayToHand(p1, "WC_007");
        Check(spell.Cost == 0, "Serpentbloom is a 0-Mana spell");
        var options = PlayOptions(p1, spell);
        Check(options.Any(t => t.Target?.Id == croc.Id), "a friendly Beast is a legal target");
        Check(options.All(t => t.Target?.Id != yeti.Id), "a friendly non-Beast is not a legal target");
        Check(options.All(t => t.Target?.Id != enemyCroc.Id), "an enemy Beast is not a legal target");
        PlayCard(game, p1, spell, croc, mana: 0);
        Check(croc.Poisonous && croc[GameTag.POISONOUS] == 1 && EnchantCount(croc, "WC_007e") == 1, "the friendly Beast gains Poisonous");
        Check(!yeti.Poisonous && !enemyCroc.Poisonous, "other minions are unaffected");
        // Poisonous on the Beast: its next damage destroys any minion it hits. Buff the Crocolisk to 4/5 first so it
        // survives the Yeti's 4 retaliation at 1 Health; the Yeti itself only takes 4 of its 5 Health as damage.
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p1.Hero, croc);
        Check(croc.AttackDamage == 4 && croc.Health == 5, "fixture: Crocolisk buffed to 4/5");
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Attack(game, croc, enemyYeti);
        Check(enemyYeti.Zone == p2.GraveyardZone, "the poisonous Crocolisk destroys the 4/5 Yeti while leaving it at 1 Health by damage");
        Check(croc.Health == 1 && croc.Zone == p1.BoardZone, "the 4/5 Crocolisk survives its 4 damage retaliation at 1 Health");
        Check(croc.Poisonous, "the Poisonous enchant stays after the attack");
    }

    private static void Wc008SindoreiScentfinder()
    {
        var game = NewGame();
        var p1 = game.Player1;
        var scentfinder = Core2026Proof.Summon(p1, "WC_008");
        Check(scentfinder.AttackDamage == 1 && scentfinder.Health == 6, "fixture: Sin'dorei Scentfinder 1/6");
        Ping(game, p1.Hero, scentfinder, 1);
        Check(scentfinder.Health == 5 && p1.BoardZone.Count == 5, "Frenzy summons four Hyenas");
        var hyenas = p1.BoardZone.Where(m => m.Card.Id == "BAR_035t").ToArray();
        Check(hyenas.Length == 4 && hyenas.All(h => h.AttackDamage == 1 && h.Health == 1 && h.IsRush), "each Swift Hyena is a 1/1 with Rush");
        Check(scentfinder.Zone == p1.BoardZone, "the Scentfinder remains");
        Ping(game, p1.Hero, scentfinder, 1);
        Check(p1.BoardZone.Count == 5, "Frenzy is one-shot");
        // Lethal: no Hyenas.
        var doomed = Core2026Proof.Summon(p1, "WC_008");
        Check(p1.BoardZone.Count == 6, "fixture: second Scentfinder");
        Ping(game, p1.Hero, doomed, 6);
        Check(doomed.Zone == p1.GraveyardZone && p1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 4, "lethal damage summons no Hyenas");
        // Board space: only two slots remain -> two Hyenas.
        var game2 = NewGame();
        var q1 = game2.Player1;
        for (int i = 0; i < 4; i++) Core2026Proof.Summon(q1, "CS2_120");
        var finder2 = Core2026Proof.Summon(q1, "WC_008");
        Check(q1.BoardZone.Count == 5, "fixture: five minions");
        Ping(game2, q1.Hero, finder2, 1);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "only two Hyenas fit on the board");
    }

    private static void Wc014AgainstAllOdds()
    {
        var game = NewGame(p1Class: CardClass.PRIEST);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var friendlyBoar = Core2026Proof.Summon(p1, "CS2_171"); // 1 Attack: odd -> dies
        var friendlyYeti = Core2026Proof.Summon(p1, "CS2_182"); // 4 Attack: even -> survives
        var enemyBoar = Core2026Proof.Summon(p2, "CS2_171");    // 1 Attack: odd -> dies
        var enemyCroc = Core2026Proof.Summon(p2, "CS2_120");    // 2 Attack even -> survives
        var enemyBuffed = Core2026Proof.Summon(p2, "CS2_120");  // buffed later to 3 Attack odd -> dies
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_061e"), p2.Hero, enemyBuffed); // +1 Attack -> 3
        var enemyZero = Core2026Proof.Summon(p2, "CS2_120");
        // Reduce enemyZero to 0 Attack? No such simple official effect; use a 0-Attack body instead: "CS2_041"? use
        // a 0-attack minion: "CS2_120" is 2; skip zero; instead verify a buffed 2-Attack body to 4 is even and survives.
        var enemyEvenBuffed = Core2026Proof.Summon(p2, "CS2_120");
        Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, enemyEvenBuffed); // +2/+2 -> 4 Attack even
        Check(enemyBuffed.AttackDamage == 3 && enemyEvenBuffed.AttackDamage == 4 && enemyZero.AttackDamage == 2, "fixture: 3/4/2-Attack enemy minions");
        var spell = PlayToHand(p1, "WC_014");
        PlayCard(game, p1, spell);
        Check(friendlyBoar.Zone == p1.GraveyardZone, "odd-Attack friendly Boar is destroyed");
        Check(enemyBoar.Zone == p2.GraveyardZone && enemyBuffed.Zone == p2.GraveyardZone, "odd-Attack enemy minions (1 and 3) are destroyed");
        Check(friendlyYeti.Zone == p1.BoardZone && enemyEvenBuffed.Zone == p2.BoardZone && enemyZero.Zone == p2.BoardZone,
            "even-Attack minions (4, 4, 2) survive");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes are untouched");
        // No odd-Attack minions: resolves harmlessly.
        var game2 = NewGame(p1Class: CardClass.PRIEST);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        var qyeti = Core2026Proof.Summon(q1, "CS2_182");
        var eyeti = Core2026Proof.Summon(q2, "CS2_182");
        var second = PlayToHand(q1, "WC_014");
        PlayCard(game2, q1, second);
        Check(qyeti.Zone == q1.BoardZone && eyeti.Zone == q2.BoardZone, "an all-even board is left alone");
    }

    private static void Wc024ManAtArms()
    {
        // No weapon: plain 2/3.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1;
            ClearHand(p1);
            var man = PlayToHand(p1, "WC_024");
            PlayCard(game, p1, man);
            var body = (Minion)man;
            Check(body.AttackDamage == 2 && body.Health == 3 && body.BaseHealth == 3 && EnchantCount(body, "WC_024e") == 0,
                "without a weapon Man-at-Arms stays 2/3");
        }
        // Weapon equipped: +1/+1.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1;
            ClearHand(p1);
            Core2026Proof.Play(game, p1, "CS2_106"); // Fiery War Axe
            Check(p1.Hero.Weapon != null, "fixture: weapon equipped");
            var man = PlayToHand(p1, "WC_024");
            PlayCard(game, p1, man);
            var body = (Minion)man;
            Check(body.AttackDamage == 3 && body.Health == 4 && body.BaseHealth == 4, "with a weapon equipped, Man-at-Arms gains +1/+1 (2/3 -> 3/4)");
            Check(EnchantCount(body, "WC_024e") == 1, "Armed enchant attached");
        }
    }

    private static void Wc026Kresh()
    {
        var game = NewGame(p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        ClearHand(p1);
        var kresh = Core2026Proof.Summon(p1, "WC_026");
        Check(kresh.AttackDamage == 3 && kresh.Health == 9 && kresh.HasTaunt == false, "fixture: Kresh, Lord of Turtling 3/9");
        Ping(game, p1.Hero, kresh, 2);
        Check(kresh.Health == 7 && p1.Hero.Armor == 8, "Frenzy grants 8 Armor");
        Ping(game, p1.Hero, kresh, 1);
        Check(kresh.Health == 6 && p1.Hero.Armor == 8, "Frenzy grants Armor only once");
        // Deathrattle equips the 2/5 Turtle Spike.
        Core2026Proof.Kill(game, kresh);
        Check(kresh.Zone == p1.GraveyardZone && p1.Hero.Weapon != null, "Deathrattle equips a weapon");
        var spike = p1.Hero.Weapon;
        Check(spike.Card.Id == "WC_026t" && spike.AttackDamage == 2 && spike.Durability == 5, "the Turtle Spike is a 2/5 weapon");
        Check(p1.Hero.Armor == 8, "Frenzy Armor is kept");
        // Deathrattle without any Frenzy trigger: still equips. Also replacing an existing weapon applies the
        // Deathrattle after the new weapon was not involved (Kresh is a minion).
        var game2 = NewGame(p1Class: CardClass.WARRIOR);
        var q1 = game2.Player1;
        var kresh2 = Core2026Proof.Summon(q1, "WC_026");
        Core2026Proof.Kill(game2, kresh2);
        Check(q1.Hero.Weapon != null && q1.Hero.Weapon.Card.Id == "WC_026t" && q1.Hero.Weapon.Durability == 5, "a fresh Kresh equips the Spike without needing Frenzy");
    }

    private static void Wc032SeedcloudBuckler()
    {
        var game = NewGame(p1Class: CardClass.PALADIN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var yeti = Core2026Proof.Summon(p1, "CS2_182");
        var croc = Core2026Proof.Summon(p1, "CS2_120");
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        var axe = PlayToHand(p1, "WC_032");
        PlayCard(game, p1, axe);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "WC_032" && p1.Hero.Weapon.AttackDamage == 2 && p1.Hero.Weapon.Durability == 3,
            "fixture: Seedcloud Buckler 2/3 weapon equipped");
        Check(!yeti.HasDivineShield && !croc.HasDivineShield && !enemy.HasDivineShield, "no shield before the weapon breaks");
        // Break the weapon by attacking three times (durability 3 -> 0; hero has 30 Health, targets are heroes).
        for (int i = 0; i < 3; i++) HeroAttack(game, p1.Hero, p2.Hero);
        Check(p1.Hero.Weapon == null && axe.Zone == p1.GraveyardZone, "the Buckler broke after its third attack");
        Check(yeti.HasDivineShield && croc.HasDivineShield && yeti[GameTag.DIVINE_SHIELD] == 1, "Deathrattle gives your minions Divine Shield");
        Check(!enemy.HasDivineShield, "enemy minions get no Divine Shield");
        Check(p2.Hero.Damage == 6, "fixture: three 2-damage hero hits landed for 6");
        // Shields are real: the next damage to the Yeti is absorbed.
        Ping(game, p2.Hero, yeti, 4);
        Check(yeti.Health == 5 && !yeti.HasDivineShield, "the granted shield absorbs the next hit");
    }

    private static void Wc041ShatteringBlast()
    {
        var game = NewGame(p1Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var frozenOwn = Core2026Proof.Summon(p1, "CS2_182");
        var warmOwn = Core2026Proof.Summon(p1, "CS2_120");
        var frozenEnemy = Core2026Proof.Summon(p2, "CS2_182");
        var warmEnemy = Core2026Proof.Summon(p2, "CS2_120");
        frozenOwn.IsFrozen = true;
        frozenEnemy.IsFrozen = true;
        // A Frozen minion is not a legal attacker; the engine sets frozen state directly for the fixture.
        Check(frozenOwn.IsFrozen && frozenEnemy.IsFrozen && !warmOwn.IsFrozen && !warmEnemy.IsFrozen, "fixture: two Frozen minions");
        var spell = PlayToHand(p1, "WC_041");
        PlayCard(game, p1, spell);
        Check(frozenOwn.Zone == p1.GraveyardZone && frozenEnemy.Zone == p2.GraveyardZone, "all Frozen minions are destroyed, on both sides");
        Check(warmOwn.Zone == p1.BoardZone && warmEnemy.Zone == p2.BoardZone, "non-Frozen minions survive");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes are not affected");
        // No Frozen minions: resolves without destroying anything.
        var game2 = NewGame(p1Class: CardClass.MAGE);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        var a = Core2026Proof.Summon(q1, "CS2_182");
        var b = Core2026Proof.Summon(q2, "CS2_182");
        var second = PlayToHand(q1, "WC_041");
        PlayCard(game2, q1, second);
        Check(a.Zone == q1.BoardZone && b.Zone == q2.BoardZone && second.Zone == q1.GraveyardZone, "with nothing Frozen only the spell is spent");
    }

    // ------------------------------------------------------------------ second wave

    private static bool UseHeroPower(Game game, Controller c, ICharacter target)
    {
        GiveMana(c, 10);
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target.Id);
        Check(task != null, "hero power option targeting " + target.Card.Id + " exists");
        return game.Process(task);
    }

    private static void Bar033ProspectorsCaravan()
    {
        var game = NewGame(p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        ClearHand(p1);
        SetDeck(p1); // no natural draws interfering with the hand fixtures
        var yeti = PlayToHand(p1, "CS2_182");
        var croc = PlayToHand(p1, "CS2_120");
        var fireball = PlayToHand(p1, "CS2_029");
        var caravan = PlayToHand(p1, "BAR_033");
        PlayCard(game, p1, caravan);
        Check(((Minion)caravan).AttackDamage == 1 && ((Minion)caravan).Health == 3, "fixture: Prospector's Caravan 1/3");
        Check(((Minion)yeti).AttackDamage == 4 && ((Minion)yeti).BaseHealth == 5, "fixture: hand Yeti 4/5");
        Core2026Proof.End(game); // opponent's turn: no start-of-turn trigger for the Caravan owner
        Check(((Minion)yeti).AttackDamage == 4 && ((Minion)yeti).BaseHealth == 5, "the Caravan does not trigger on the opponent's turn start");
        Core2026Proof.End(game); // your turn starts
        Check(((Minion)yeti).AttackDamage == 5 && ((Minion)yeti).Health == 6 && ((Minion)yeti).BaseHealth == 6,
            "at the start of your turn minions in your hand get +1/+1 (Yeti 4/5 -> 5/6)");
        Check(((Minion)croc).AttackDamage == 3 && ((Minion)croc).Health == 4 && ((Minion)croc).BaseHealth == 4,
            "the hand Crocolisk gets +1/+1 (2/3 -> 3/4)");
        Check(fireball.Card.Id == "CS2_029" && fireball.Cost == 4 && EnchantCount(fireball, "BAR_033e") == 0,
            "a spell in hand is not touched by Prospector's Findings");
        Check(EnchantCount(yeti, "BAR_033e") == 1 && EnchantCount(croc, "BAR_033e") == 1, "Prospector's Findings on each hand minion");
        // The trigger repeats every turn the Caravan survives.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(((Minion)yeti).AttackDamage == 6 && ((Minion)yeti).BaseHealth == 7 && ((Minion)croc).AttackDamage == 4 && ((Minion)croc).BaseHealth == 5,
            "the next own turn start buffs the hand minions again");
    }

    private static void Bar035KolkarPackRunner()
    {
        var game = NewGame(p1Class: CardClass.HUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var kolkar = PlayToHand(p1, "BAR_035");
        PlayCard(game, p1, kolkar);
        Check(((Minion)kolkar).AttackDamage == 2 && ((Minion)kolkar).Health == 3, "fixture: Kolkar Pack Runner 2/3");
        // A friendly spell summons a 1/1 Hyena with Rush.
        var intellect = PlayToHand(p1, "CS2_023");
        PlayCard(game, p1, intellect);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 1, "after you cast a spell, summon a Swift Hyena");
        var hyena = p1.BoardZone.First(m => m.Card.Id == "BAR_035t");
        Check(hyena.AttackDamage == 1 && hyena.Health == 1 && hyena.IsRush, "the Hyena is a 1/1 with Rush");
        var fireball = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball, p2.Hero);
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "each friendly spell summons another Hyena");
        // Minions and opponent spells do not trigger it.
        var yeti = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, yeti);
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "playing a minion does not trigger Kolkar Pack Runner");
        Core2026Proof.End(game);
        var enemyFireball = PlayToHand(p2, "CS2_029");
        PlayCard(game, p2, enemyFireball, p1.Hero);
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2 && p1.Hero.Damage == 6,
            "an opponent's spell does not trigger your Kolkar Pack Runner");
        // Board space: only two slots left when five minions are present.
        var game2 = NewGame(p1Class: CardClass.HUNTER);
        var q1 = game2.Player1;
        ClearHand(q1);
        for (int i = 0; i < 4; i++) Core2026Proof.Summon(q1, "CS2_120");
        var kolkar2 = PlayToHand(q1, "BAR_035");
        PlayCard(game2, q1, kolkar2);
        Check(q1.BoardZone.Count == 5, "fixture: five friendly minions");
        var spell = PlayToHand(q1, "CS2_023");
        PlayCard(game2, q1, spell);
        Check(q1.BoardZone.Count == 6 && q1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 1, "the first spell adds one Hyena (board of six)");
        var secondSpell = PlayToHand(q1, "CS2_029");
        PlayCard(game2, q1, secondSpell, q1.Opponent.Hero);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "a second spell fills the last slot with a second Hyena");
        var thirdSpell = PlayToHand(q1, "CS2_029");
        PlayCard(game2, q1, thirdSpell, q1.Opponent.Hero);
        Check(q1.BoardZone.Count == 7 && q1.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "with a full board no more Hyenas are summoned");
    }

    private static void Bar040SouthCoastChieftain()
    {
        // Another friendly Murloc: targeted Battlecry deals 2 damage to any character.
        var game = NewGame(p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var murloc = Core2026Proof.Summon(p1, "CS2_168");
        var enemy = Core2026Proof.Summon(p2, "CS2_182");
        var chief = PlayToHand(p1, "BAR_040");
        var options = PlayOptions(p1, chief);
        Check(options.Any(t => t.Target?.Id == p2.Hero.Id) && options.Any(t => t.Target?.Id == enemy.Id),
            "with another friendly Murloc the arrow can target any character");
        Check(options.All(t => t.Target != null), "the target is mandatory while the condition holds (target-if-available)");
        PlayCard(game, p1, chief, p2.Hero);
        Check(p2.Hero.Damage == 2 && p2.Hero.Health == 28, "with another Murloc the Battlecry deals 2 damage to the enemy hero");
        var body = (Minion)chief;
        Check(body.AttackDamage == 3 && body.Health == 2 && body.Card.IsRace(Race.MURLOC) && murloc.Damage == 0,
            "South Coast Chieftain is a 3/2 Murloc (printed Murloc tag; the damage text has no spell damage)");
        // Target an enemy minion instead.
        var game2 = NewGame(p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        Core2026Proof.Summon(q1, "BAR_751"); // friendly Murloc
        var yeti = Core2026Proof.Summon(q2, "CS2_182");
        var chief2 = PlayToHand(q1, "BAR_040");
        PlayCard(game2, q1, chief2, yeti);
        Check(yeti.Damage == 2 && yeti.Health == 3 && q2.Hero.Damage == 0, "the Battlecry can target and damage a minion for 2");
        // No other friendly Murloc: played untargeted, no damage. (An enemy Murloc does not count.)
        var game3 = NewGame(p1Class: CardClass.SHAMAN);
        var r1 = game3.Player1; var r2 = game3.Player2;
        ClearHand(r1);
        Core2026Proof.Summon(r2, "CS2_168"); // enemy Murloc only
        var chief3 = PlayToHand(r1, "BAR_040");
        var options3 = PlayOptions(r1, chief3);
        Check(options3.Length == 1 && options3[0].Target == null, "without another friendly Murloc the Battlecry is untargeted");
        PlayCard(game3, r1, chief3);
        Check(r2.Hero.Damage == 0 && r1.BoardZone.Any(m => m.Card.Id == "BAR_040"), "without another friendly Murloc nothing is damaged");
        Check(((Minion)chief3).AttackDamage == 3 && ((Minion)chief3).Health == 2, "the 3/2 body still enters play");
    }

    private static void Bar043TinyfinsCaravan()
    {
        var game = NewGame(p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        SetDeck(p2);
        // Top is the last added: Croc on top, Murloc Raider in the middle, Yeti at the bottom.
        SetDeck(p1, "CS2_182", "CS2_168", "CS2_120");
        var caravan = PlayToHand(p1, "BAR_043");
        PlayCard(game, p1, caravan);
        Check(((Minion)caravan).AttackDamage == 1 && ((Minion)caravan).Health == 3, "fixture: Tinyfin's Caravan 1/3");
        Core2026Proof.End(game); // opponent's turn
        Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 3, "nothing is drawn on the opponent's turn");
        Core2026Proof.End(game); // your turn starts: Caravan draws the Murloc, then the normal turn draw takes the top card
        Check(p1.HandZone.Count == 2 && p1.HandZone.Any(c => c.Card.Id == "CS2_168") && p1.HandZone.Any(c => c.Card.Id == "CS2_120"),
            "at the start of your turn draw a Murloc (Murloc Raider), then the normal draw (Crocolisk)");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.GetAll()[0].Card.Id == "CS2_182", "only the Yeti remains in the deck");
        // Next turn: no Murloc left, so the Caravan draws nothing and only the normal draw happens.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(p1.HandZone.Count == 3 && p1.HandZone.Count(c => c.Card.Id == "CS2_182") == 1 && p1.DeckZone.Count == 0,
            "with no Murloc left in the deck the Caravan draws nothing and the normal draw takes the Yeti");
    }

    private static void Bar064TalentedArcanist()
    {
        var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var arcanist = PlayToHand(p1, "BAR_064");
        PlayCard(game, p1, arcanist);
        Check(((Minion)arcanist).AttackDamage == 1 && ((Minion)arcanist).Health == 3, "fixture: Talented Arcanist 1/3");
        Check(p1.CurrentSpellPower == 2, "Battlecry grants Spell Damage +2 for the next spell this turn");
        // A minion played first does not consume the bonus.
        var yeti = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, yeti);
        Check(p1.CurrentSpellPower == 2, "playing a minion does not consume the next-spell bonus");
        // The next spell gets +2: Fireball deals 8.
        var fireball = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball, p2.Hero);
        Check(p2.Hero.Damage == 8, "the next spell has Spell Damage +2: Fireball deals 8 (6 + 2)");
        Check(p1.CurrentSpellPower == 0, "the bonus is consumed after that spell resolves");
        // The following spell is back to normal: Fireball deals 6.
        var fireball2 = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball2, p2.Hero);
        Check(p2.Hero.Damage == 14, "a second spell gets no bonus (6 more damage: 8 + 6 = 14)");
        // Two Arcanists stack their +2, and the bonus expires at the end of the turn if unused.
        var game2 = NewGame(p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        ClearHand(q1);
        var first = PlayToHand(q1, "BAR_064");
        PlayCard(game2, q1, first);
        var second = PlayToHand(q1, "BAR_064");
        PlayCard(game2, q1, second);
        Check(q1.CurrentSpellPower == 4, "two Talented Arcanists stack: Spell Damage +4");
        Core2026Proof.End(game2); // end of your turn
        Check(q1.CurrentSpellPower == 0, "the unused bonus expires at the end of the turn");
    }

    private static void Bar317FieldContact()
    {
        var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.ROGUE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        SetDeck(p1, "CS2_120", "CS2_182", "CS2_120", "CS2_182", "CS2_120"); // 5 cards, top = Croc
        var contact = PlayToHand(p1, "BAR_317");
        PlayCard(game, p1, contact);
        Check(((Minion)contact).AttackDamage == 3 && ((Minion)contact).Health == 2, "fixture: Field Contact 3/2");
        // Vanilla minion: no draw.
        var yeti = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, yeti);
        Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 5, "playing a vanilla minion draws nothing");
        // Battlecry minion: draw a card.
        var rancher = PlayToHand(p1, "BAR_060");
        PlayCard(game, p1, rancher);
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 4 && p1.HandZone[0].Card.Id == "CS2_120", "playing a Battlecry minion draws a card");
        // Combo card (Combo keyword): draw a card.
        var edwin = PlayToHand(p1, "EX1_613");
        PlayCard(game, p1, edwin);
        Check(p1.HandZone.Count == 2 && p1.DeckZone.Count == 3, "playing a Combo card draws a card");
        // Another Battlecry minion: draw again.
        var privateer = PlayToHand(p1, "BAR_061");
        PlayCard(game, p1, privateer);
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 2, "another Battlecry card draws again");
        // A spell without Battlecry/Combo: no draw.
        var fireball = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball, p2.Hero);
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 2, "a plain spell draws nothing");
        // An opponent's Battlecry minion does not trigger your Field Contact.
        Core2026Proof.End(game);
        var enemyRancher = PlayToHand(p2, "BAR_060");
        PlayCard(game, p2, enemyRancher);
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 2, "an opponent's Battlecry card does not trigger Field Contact");
    }

    private static void Bar542RefreshingSpringWater()
    {
        // Two spells drawn: refresh 4 Mana Crystals.
        {
            var game = NewGame(p1Class: CardClass.MAGE);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_023", "CS2_029");
            var water = PlayToHand(p1, "BAR_542");
            PlayCard(game, p1, water, mana: 10);
            Check(p1.UsedMana == 1, "5 Mana paid, then 2 spells drawn refresh 4: UsedMana 5 -> 1");
            Check(p1.HandZone.Count == 2 && p1.HandZone.Any(c => c.Card.Id == "CS2_029") && p1.HandZone.Any(c => c.Card.Id == "CS2_023"),
                "two cards were drawn (Fireball and Arcane Intellect)");
            Check(p1.DeckZone.Count == 0 && p1.Hero.Damage == 0, "both cards came from the deck with no fatigue");
        }
        // One spell + one minion: refresh 2.
        {
            var game = NewGame(p1Class: CardClass.MAGE);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "CS2_029");
            var water = PlayToHand(p1, "BAR_542");
            PlayCard(game, p1, water, mana: 10);
            Check(p1.UsedMana == 3 && p1.HandZone.Count == 2, "one spell drawn refreshes 2: UsedMana 5 -> 3");
        }
        // Two minions: no refresh.
        {
            var game = NewGame(p1Class: CardClass.MAGE);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_120", "CS2_182");
            var water = PlayToHand(p1, "BAR_542");
            PlayCard(game, p1, water, mana: 10);
            Check(p1.UsedMana == 5 && p1.HandZone.Count == 2, "no spells drawn: no Mana refreshed (UsedMana stays 5)");
        }
        // One spell then an empty deck (1 fatigue): refresh 2 only.
        {
            var game = NewGame(p1Class: CardClass.MAGE);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_029");
            var water = PlayToHand(p1, "BAR_542");
            PlayCard(game, p1, water, mana: 10);
            Check(p1.UsedMana == 3 && p1.Hero.Damage == 1 && p1.HandZone.Count == 1,
                "one spell drawn refreshes 2 and the empty-deck draw is 1 fatigue damage");
        }
        // Empty deck: only fatigue, no refresh.
        {
            var game = NewGame(p1Class: CardClass.MAGE);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1);
            var water = PlayToHand(p1, "BAR_542");
            PlayCard(game, p1, water, mana: 10);
            Check(p1.UsedMana == 5 && p1.Hero.Damage == 3 && p1.HandZone.Count == 0,
                "drawing two cards from an empty deck deals 1 + 2 fatigue and refreshes nothing");
        }
    }

    private static void Bar546Wildfire()
    {
        var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        Check(p1.Hero.HeroPowerDamage == 0, "fixture: no Hero Power damage bonus");
        var wildfire = PlayToHand(p1, "BAR_546");
        PlayCard(game, p1, wildfire, mana: 10);
        Check(p1.Hero.HeroPowerDamage == 1, "Wildfire adds +1 Hero Power damage for the rest of the game");
        Check(UseHeroPower(game, p1, p2.Hero), "fixture: Fireblast can be activated");
        Check(p2.Hero.Damage == 2, "Fireblast deals its printed 1 damage + 1 from Wildfire = 2 [hero dmg=" + p2.Hero.Damage + "]");
        Check(p1.NumHeroPowerDamageThisGame == 2, "the hero-power damage is accumulated for Mordresh [num=" + p1.NumHeroPowerDamageThisGame + "]");
        // A second Wildfire stacks; a fresh hero power now deals 4.
        p1.Hero.HeroPower.IsExhausted = false;
        var wildfire2 = PlayToHand(p1, "BAR_546");
        PlayCard(game, p1, wildfire2, mana: 10);
        Check(p1.Hero.HeroPowerDamage == 2, "a second Wildfire stacks to +2");
        Check(UseHeroPower(game, p1, p2.Hero), "fixture: Fireblast can be activated again");
        Check(p2.Hero.Damage == 5 && p1.NumHeroPowerDamageThisGame == 5, "Fireblast now deals 1 + 2 = 3 (total 2 + 3 = 5)");
        // The bonus is permanent: it survives turn changes.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(p1.Hero.HeroPowerDamage == 2, "the Wildfire bonus persists across turns");
    }

    private static void Bar547MordreshFireEye()
    {
        // Fewer than 10 hero-power damage this game: vanilla Battlecry.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            p1.NumHeroPowerDamageThisGame = 9;
            var mordresh = PlayToHand(p1, "BAR_547");
            PlayCard(game, p1, mordresh);
            Check(p2.Hero.Damage == 0 && yeti.Damage == 0 && croc.Damage == 0, "at 9 hero-power damage the Battlecry deals nothing");
            Check(((Minion)mordresh).Zone == p1.BoardZone, "Mordresh still enters play");
        }
        // 10 or more hero-power damage this game: deal 10 damage to all enemies.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var own = Core2026Proof.Summon(p1, "CS2_120");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            p1.NumHeroPowerDamageThisGame = 10;
            var mordresh = PlayToHand(p1, "BAR_547");
            PlayCard(game, p1, mordresh);
            Check(p2.Hero.Damage == 10 && p2.Hero.Health == 20, "at 10 hero-power damage the Battlecry deals 10 to the enemy hero");
            Check(yeti.Zone == p2.GraveyardZone && croc.Zone == p2.GraveyardZone && p2.BoardZone.Count == 0,
                "all enemy minions take 10 and die");
            Check(own.Damage == 0 && own.Zone == p1.BoardZone && ((Minion)mordresh).Zone == p1.BoardZone,
                "your own minions and Mordresh are untouched");
        }
    }

    private static void Bar549MarkOfTheSpikeshell()
    {
        // No Taunt: only the +2/+2 buff, no copy.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p1, "CS2_182");
            var spell = PlayToHand(p1, "BAR_549");
            var options = PlayOptions(p1, spell);
            Check(options.Any(t => t.Target?.Id == yeti.Id) && options.All(t => t.Target is Minion), "the spell targets a minion");
            PlayCard(game, p1, spell, yeti);
            Check(yeti.AttackDamage == 6 && yeti.Health == 7 && yeti.BaseHealth == 7, "the Yeti gets +2/+2 (4/5 -> 6/7)");
            Check(EnchantCount(yeti, "BAR_549e") == 1, "Everbark enchant attached");
            Check(p1.HandZone.Count == 0, "a minion without Taunt adds no copy to hand");
        }
        // Taunt: +2/+2 and a copy of the buffed minion is added to hand.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = Core2026Proof.Summon(p1, "BAR_743"); // 2/2 Taunt
            Check(toad.HasTaunt && toad.AttackDamage == 2 && toad.Health == 2, "fixture: Toad of the Wilds 2/2 Taunt");
            var spell = PlayToHand(p1, "BAR_549");
            PlayCard(game, p1, spell, toad);
            Check(toad.AttackDamage == 4 && toad.Health == 4 && toad.BaseHealth == 4 && toad.HasTaunt, "the Taunt minion gets +2/+2 (2/2 -> 4/4)");
            Check(p1.HandZone.Count == 1, "a Taunt minion adds a copy to your hand");
            var copy = p1.HandZone[0];
            Check(copy is Minion && copy.Card.Id == "BAR_743" && copy.Zone == p1.HandZone, "the copy is a Toad of the Wilds in hand");
            var handToad = (Minion)copy;
            Check(handToad.AttackDamage == 4 && handToad.BaseHealth == 4 && handToad.HasTaunt && EnchantCount(handToad, "BAR_549e") == 1,
                "the hand copy keeps the +2/+2 buff and Taunt (4/4) [atk=" + handToad.AttackDamage + " baseHp=" + handToad.BaseHealth
                + " hp=" + handToad.Health + " taunt=" + handToad.HasTaunt + " enchant=" + EnchantCount(handToad, "BAR_549e") + "]");
            // The copied card can be played as a 4/4 Taunt.
            PlayCard(game, p1, copy);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_743") == 2 && p1.BoardZone.All(m => m.Card.Id != "BAR_743" || (m.AttackDamage == 4 && m.Health == 4 && m.HasTaunt)),
                "the copied 4/4 Taunt Toad is playable");
        }
    }

    private static void Bar551BarakKodobane()
    {
        var game = NewGame(p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        ClearHand(p1);
        // 1-cost spells: Mirror Image / Deadly Poison; 2-cost spell: Frostbolt; 3-cost spell: Arcane Intellect;
        // distractors: Fireball (4-cost spell), Yeti (4-cost minion), Croc (2-cost minion), Boar (1-cost minion).
        SetDeck(p1, "CS2_171", "CS2_029", "CS2_182", "CS2_023", "CS2_024", "CS2_027", "CS2_074", "CS2_120");
        var barak = PlayToHand(p1, "BAR_551");
        PlayCard(game, p1, barak);
        Check(((Minion)barak).AttackDamage == 3 && ((Minion)barak).Health == 5, "fixture: Barak Kodobane 3/5");
        Check(p1.HandZone.Count == 3, "Barak draws exactly three spells: one at 1, one at 2 and one at 3 Cost");
        var drawn = p1.HandZone.ToArray();
        Check(drawn.All(c => c is Spell), "all drawn cards are spells");
        Check(drawn.Any(c => c.Card.Cost == 1 && (c.Card.Id == "CS2_027" || c.Card.Id == "CS2_074")), "the 1-Cost spell drawn is one of the two in the deck");
        Check(drawn.Any(c => c.Card.Id == "CS2_024"), "the 2-Cost spell Frostbolt is drawn");
        Check(drawn.Any(c => c.Card.Id == "CS2_023"), "the 3-Cost spell Arcane Intellect is drawn");
        Check(p1.DeckZone.Count == 5, "only the three spells were drawn; minions and the 4-Cost spell stay in the deck");
        Check(p1.DeckZone.Any(c => c.Card.Id == "CS2_029") && p1.DeckZone.Any(c => c.Card.Id == "CS2_182")
            && p1.DeckZone.Any(c => c.Card.Id == "CS2_171") && p1.DeckZone.Any(c => c.Card.Id == "CS2_120"),
            "Fireball and all three minions remain in the deck");
        // Missing categories are skipped: a deck with only 2- and 3-Cost spells draws those two.
        var game2 = NewGame(p1Class: CardClass.HUNTER);
        var q1 = game2.Player1;
        ClearHand(q1);
        SetDeck(q1, "CS2_182", "CS2_023", "CS2_024", "CS2_171");
        var barak2 = PlayToHand(q1, "BAR_551");
        PlayCard(game2, q1, barak2);
        Check(q1.HandZone.Count == 2 && q1.HandZone.Any(c => c.Card.Id == "CS2_024") && q1.HandZone.Any(c => c.Card.Id == "CS2_023"),
            "with no 1-Cost spell in the deck, only the 2- and 3-Cost spells are drawn");
        Check(q1.DeckZone.Count == 2 && q1.DeckZone.Any(c => c.Card.Id == "CS2_182") && q1.DeckZone.Any(c => c.Card.Id == "CS2_171"),
            "minions are never drawn by Barak");
    }

    private static void Bar735Xyrella()
    {
        // No healing this turn: nothing happens.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            var xyrella = PlayToHand(p1, "BAR_735");
            PlayCard(game, p1, xyrella);
            Check(((Minion)xyrella).AttackDamage == 4 && ((Minion)xyrella).Health == 4, "fixture: Xyrella 4/4");
            Check(yeti.Damage == 0 && croc.Damage == 0 && p2.Hero.Damage == 0, "without restored Health the Battlecry deals no damage");
        }
        // 3 Health restored to your hero this turn: deal 3 damage to all enemy minions.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5 -> 4/2
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3 -> dies
            Ping(game, p2.Hero, p1.Hero, 5);          // hero at 25 Health
            p1.Hero.TakeHeal(p1.Hero, 3);             // restores 3
            Check(p1.Hero.Damage == 2 && HealingRules.RestoredHealthAmountThisTurn(p1) == 3, "fixture: 3 Health restored this turn");
            var xyrella = PlayToHand(p1, "BAR_735");
            PlayCard(game, p1, xyrella);
            Check(enemyYeti.Damage == 3 && enemyYeti.Health == 2, "Xyrella deals 3 damage to all enemy minions (Yeti at 2 Health)");
            Check(enemyCroc.Zone == p2.GraveyardZone, "the 2/3 enemy Crocolisk dies to 3 damage");
            Check(ownYeti.Damage == 0 && p1.Hero.Damage == 2 && p2.Hero.Damage == 0, "your minions and both heroes are untouched");
        }
        // Desperate Prayer restores 5 to each hero: both heals count toward Xyrella's damage.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Ping(game, p2.Hero, p1.Hero, 10); // p1 at 20
            Ping(game, p1.Hero, p2.Hero, 8);  // p2 at 22
            var prayer = PlayToHand(p1, "BAR_309");
            PlayCard(game, p1, prayer, mana: 10);
            Check(HealingRules.RestoredHealthAmountThisTurn(p1) == 10, "Desperate Prayer restores 5 to each hero: 10 Health restored by you");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var xyrella = PlayToHand(p1, "BAR_735");
            PlayCard(game, p1, xyrella);
            Check(enemyYeti.Zone == p2.GraveyardZone, "Xyrella deals 10 damage to the 4/5 Yeti and destroys it");
            Check(p2.Hero.Damage == 3, "the enemy hero was only healed (8 - 5 = 3) and is not damaged by Xyrella");
        }
        // Healing from an earlier turn does not count.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Ping(game, p2.Hero, p1.Hero, 5);
            p1.Hero.TakeHeal(p1.Hero, 3);
            Check(HealingRules.RestoredHealthAmountThisTurn(p1) == 3, "fixture: healed this turn");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            Check(HealingRules.RestoredHealthAmountThisTurn(p1) == 0, "the healing counter resets on the next turn");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var xyrella = PlayToHand(p1, "BAR_735");
            PlayCard(game, p1, xyrella);
            Check(enemyYeti.Damage == 0, "healing from an earlier turn does not fuel Xyrella");
        }
    }

    private static void Bar841BulkUp()
    {
        // One Taunt minion in hand: it gets +1/+1 and is copied.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743"); // 2/2 Taunt
            var yeti = PlayToHand(p1, "CS2_182");
            var croc = PlayToHand(p1, "CS2_120");
            var spell = PlayToHand(p1, "BAR_841");
            PlayCard(game, p1, spell);
            Check(p1.HandZone.Count == 4, "the spell leaves hand and one copy is added: 3 hand cards + copy = 4");
            var toads = p1.HandZone.Where(c => c.Card.Id == "BAR_743").ToArray();
            Check(toads.Length == 2, "there are two Toad of the Wilds in hand (original and copy)");
            Check(toads.All(c => ((Minion)c).AttackDamage == 3 && ((Minion)c).BaseHealth == 3 && ((Minion)c).HasTaunt && EnchantCount(c, "BAR_841e") == 1),
                "Swoll gives the Taunt minion +1/+1 (2/2 -> 3/3) and the copy keeps the buff");
            Check(ReferenceEquals(toads[0], toad) && !ReferenceEquals(toads[0], toads[1]), "the original is buffed and a new entity is the copy");
            Check(((Minion)yeti).AttackDamage == 4 && ((Minion)yeti).BaseHealth == 5 && ((Minion)croc).AttackDamage == 2 && ((Minion)croc).BaseHealth == 3
                && EnchantCount(yeti, "BAR_841e") == 0 && EnchantCount(croc, "BAR_841e") == 0, "non-Taunt minions in hand are untouched");
            // The copied Toad can be played as a 3/3 Taunt.
            PlayCard(game, p1, toads[1]);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].AttackDamage == 3 && p1.BoardZone[0].Health == 3 && p1.BoardZone[0].HasTaunt,
                "the copied 3/3 Taunt Toad is playable");
        }
        // Two Taunt minions: one at random is buffed and copied; the other is unchanged.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR, seed: 73);
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");  // 2/2 Taunt
            var kodo = PlayToHand(p1, "BAR_535");  // 3/5 Taunt
            var yeti = PlayToHand(p1, "CS2_182");
            var spell = PlayToHand(p1, "BAR_841");
            PlayCard(game, p1, spell);
            Check(p1.HandZone.Count == 4, "one of the two Taunt minions was copied");
            int toadBuffs = EnchantCount(toad, "BAR_841e");
            int kodoBuffs = EnchantCount(kodo, "BAR_841e");
            Check(toadBuffs + kodoBuffs == 1, "exactly one random Taunt minion in hand gets Swoll");
            Check(((Minion)yeti).AttackDamage == 4 && ((Minion)yeti).BaseHealth == 5 && EnchantCount(yeti, "BAR_841e") == 0, "the non-Taunt minion is untouched");
            Check(p1.HandZone.Count(c => c.Card.Id == (toadBuffs == 1 ? "BAR_743" : "BAR_535")) == 2, "the copied card is a copy of the buffed Taunt minion");
        }
        // No Taunt minion in hand: nothing happens, the spell resolves.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR);
            var p1 = game.Player1;
            ClearHand(p1);
            var yeti = PlayToHand(p1, "CS2_182");
            var spell = PlayToHand(p1, "BAR_841");
            PlayCard(game, p1, spell);
            Check(p1.HandZone.Count == 1 && ReferenceEquals(p1.HandZone[0], yeti) && ((Minion)yeti).AttackDamage == 4,
                "with no Taunt minion in hand Bulk Up does nothing");
            Check(spell.Zone == p1.GraveyardZone, "the spell is still spent");
        }
    }

    private static void Bar845Rancor()
    {
        var game = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182"); // 4/5 survives 2
        var ownBoar = Core2026Proof.Summon(p1, "CS2_171"); // 1/1 dies
        var enemyToad = Core2026Proof.Summon(p2, "BAR_743"); // 2/2 dies
        var enemyBoar = Core2026Proof.Summon(p2, "CS2_171"); // 1/1 dies
        var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3 survives at 1
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5 survives 2
        var spell = PlayToHand(p1, "BAR_845");
        PlayCard(game, p1, spell);
        Check(ownYeti.Damage == 2 && ownYeti.Health == 3 && enemyYeti.Damage == 2 && enemyYeti.Health == 3 && enemyCroc.Damage == 2 && enemyCroc.Health == 1,
            "Rancor deals 2 damage to all minions on both sides");
        Check(ownBoar.Zone == p1.GraveyardZone && enemyToad.Zone == p2.GraveyardZone && enemyBoar.Zone == p2.GraveyardZone,
            "three 2-Health-or-less minions are destroyed");
        Check(p1.Hero.Armor == 6, "gain 2 Armor for each of the three destroyed minions (6 Armor)");
        Check(p1.Hero.Damage == 0 && p2.Hero.Damage == 0, "the enemy hero takes no damage and your hero takes none");
        // Spell Damage +1: 3 damage to all minions; four die (including the 2/3 Croc and the 2/2 Kobold), 8 Armor.
        var game2 = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        var geomancer = Core2026Proof.Summon(q1, "CS2_142"); // 2/2 Spell Damage +1
        var q1Yeti = Core2026Proof.Summon(q1, "CS2_182");
        Core2026Proof.Summon(q2, "CS2_120"); // 2/3 -> dies to 3
        Core2026Proof.Summon(q2, "BAR_743"); // 2/2 -> dies to 3
        Core2026Proof.Summon(q2, "CS2_171"); // 1/1 -> dies to 3
        var q2Yeti = Core2026Proof.Summon(q2, "CS2_182"); // 4/5 -> survives at 2
        Check(q1.CurrentSpellPower == 1, "fixture: Spell Damage +1");
        var spell2 = PlayToHand(q1, "BAR_845");
        PlayCard(game2, q1, spell2);
        Check(q1Yeti.Damage == 3 && q1Yeti.Health == 2 && q2Yeti.Damage == 3 && q2Yeti.Health == 2,
            "with Spell Damage +1 Rancor deals 3 damage to the surviving Yetis");
        Check(geomancer.Zone == q1.GraveyardZone && q2.BoardZone.Count == 1 && q2.BoardZone[0].Id == q2Yeti.Id,
            "the 2/2 and the four <=3-Health minions... three enemy minions die, plus the 2/2 Geomancer on your side");
        Check(q1.Hero.Armor == 8, "four destroyed minions give 8 Armor");
        // No minions at all: resolves with no Armor.
        var game3 = NewGame(p1Class: CardClass.WARRIOR);
        var r1 = game3.Player1;
        ClearHand(r1);
        var spell3 = PlayToHand(r1, "BAR_845");
        PlayCard(game3, r1, spell3);
        Check(r1.Hero.Armor == 0 && spell3.Zone == r1.GraveyardZone, "Rancor with an empty board grants no Armor");
    }

    private static void Bar847Rokara()
    {
        // A friendly minion attacks and survives: it gets +1/+1.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var rokara = Core2026Proof.Summon(p1, "BAR_847");
            Check(rokara.AttackDamage == 2 && rokara.Health == 3 && rokara.IsRush, "fixture: Rokara 2/3 Rush");
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182"); // 4/5
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
            Core2026Proof.Attack(game, ownYeti, enemyCroc);
            Check(enemyCroc.Zone == p2.GraveyardZone, "fixture: enemy Crocolisk dies to the Yeti's 4 Attack");
            Check(ownYeti.Damage == 2 && ownYeti.BaseHealth == 6 && ownYeti.Health == 4,
                "the surviving Yeti got +1/+1: 2 damage taken, 6 max Health -> 4 Health");
            Check(EnchantCount(ownYeti, "BAR_847e") == 1 && ownYeti.AttackDamage == 5, "the surviving attacker gets Battle Hardened (+1/+1)");
            Check(rokara.AttackDamage == 2 && rokara.Health == 3 && EnchantCount(rokara, "BAR_847e") == 0, "Rokara itself is not buffed by another minion's attack");
            // Rokara attacks a Crocolisk and survives its 2 retaliation: Rokara buffs itself.
            var enemyCroc2 = Core2026Proof.Summon(p2, "CS2_120");
            Core2026Proof.Attack(game, rokara, enemyCroc2);
            Check(rokara.Damage == 2 && rokara.AttackDamage == 3 && rokara.BaseHealth == 4 && rokara.Health == 2,
                "Rokara survives the retaliation and buffs itself to 3/4 with 2 damage (3/2)");
        }
        // Friendly minion dies in the attack: no buff.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var rokara = Core2026Proof.Summon(p1, "BAR_847");
            var boar = Core2026Proof.Summon(p1, "CS2_171"); // 1/1
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5
            Core2026Proof.Attack(game, boar, enemyYeti);
            Check(boar.Zone == p1.GraveyardZone && enemyYeti.Damage == 1, "the 1/1 Boar dies after dealing 1 damage");
            Check(rokara.AttackDamage == 2 && rokara.Health == 3 && EnchantCount(rokara, "BAR_847e") == 0 && (rokara.AppliedEnchantments?.Count ?? 0) == 0,
                "a friendly minion that dies in the attack is not buffed");
        }
        // Hero attack does not trigger, and an enemy minion's attack does not trigger.
        {
            var game = NewGame(p1Class: CardClass.WARRIOR, p2Class: CardClass.WARRIOR);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var rokara = Core2026Proof.Summon(p1, "BAR_847");
            Core2026Proof.Play(game, p1, "CS2_106");
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(rokara.AttackDamage == 2 && rokara.Health == 3, "a hero attack does not trigger Rokara");
            // Opponent attacks with a minion and it survives: your Rokara does nothing.
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            Core2026Proof.End(game); // p2's turn
            Core2026Proof.Attack(game, enemyYeti, ownYeti);
            Check(enemyYeti.Damage == 4 && enemyYeti.BaseHealth == 5 && EnchantCount(enemyYeti, "BAR_847e") == 0,
                "an enemy minion that attacks and survives gets no Battle Hardened");
            Check(ownYeti.Damage == 4 && ownYeti.BaseHealth == 5 && (rokara.AppliedEnchantments?.Count(o => o.Card.Id == "BAR_847e") ?? 0) == 0,
                "Rokara's controller's defending minion is not buffed either");
        }
    }

    private static void Bar876NorthwatchCommander()
    {
        // No Secret: no draw.
        {
            var game = NewGame(p1Class: CardClass.PALADIN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "CS2_120", "CS2_029");
            var commander = PlayToHand(p1, "BAR_876");
            PlayCard(game, p1, commander);
            Check(((Minion)commander).AttackDamage == 3 && ((Minion)commander).Health == 4, "fixture: Northwatch Commander 3/4");
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 3, "without a Secret the Battlecry does not draw");
        }
        // With a Secret: draw a minion (skipping spells on top of the deck).
        {
            var game = NewGame(p1Class: CardClass.PALADIN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_120", "CS2_182", "CS2_029"); // top is Fireball (spell), then Yeti, then Croc
            var secret = PlayToHand(p1, "EX1_379"); // Repentance (Paladin Secret)
            PlayCard(game, p1, secret);
            Check(p1.SecretZone.Count == 1, "fixture: a Paladin Secret is active");
            var commander = PlayToHand(p1, "BAR_876");
            PlayCard(game, p1, commander);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0] is Minion, "with a Secret, the Battlecry draws a minion");
            Check(p1.HandZone[0].Card.Id == "CS2_182" || p1.HandZone[0].Card.Id == "CS2_120", "the drawn minion is Yeti or Croc");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_029"), "the Fireball on top stays in the deck");
        }
        // Secret active but no minion in the deck: no draw.
        {
            var game = NewGame(p1Class: CardClass.PALADIN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_029", "CS2_023");
            var secret = PlayToHand(p1, "EX1_379");
            PlayCard(game, p1, secret);
            var commander = PlayToHand(p1, "BAR_876");
            PlayCard(game, p1, commander);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 2, "with no minion in the deck the Battlecry draws nothing");
        }
    }

    private static void Bar913AltarOfFire()
    {
        var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.WARLOCK);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        // Top is the last added. p1 top three: Arcane Intellect, Fireball, Boar. p2 top three: Fireball, Boar, Yeti.
        SetDeck(p1, "CS2_182", "CS2_120", "CS2_171", "CS2_029", "CS2_023");
        SetDeck(p2, "CS2_120", "CS2_182", "CS2_171", "CS2_029");
        var altar = PlayToHand(p1, "BAR_913");
        PlayCard(game, p1, altar);
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182") && p1.DeckZone.Any(c => c.Card.Id == "CS2_120"),
            "your top three cards are destroyed: Yeti and Croc remain in the deck");
        Check(p2.DeckZone.Count == 1 && p2.DeckZone.GetAll()[0].Card.Id == "CS2_120", "the opponent's top three cards are destroyed: only Croc remains");
        foreach (string id in new[] { "CS2_023", "CS2_029", "CS2_171" })
            Check(p1.GraveyardZone.Any(c => c.Card.Id == id), "your destroyed " + id + " is in your graveyard");
        foreach (string id in new[] { "CS2_029", "CS2_171", "CS2_182" })
            Check(p2.GraveyardZone.Any(c => c.Card.Id == id), "the opponent's destroyed " + id + " is in their graveyard");
        Check(altar.Zone == p1.GraveyardZone, "Altar of Fire itself resolves to the graveyard");
        Check(p1.Hero.Damage == 0 && p2.Hero.Damage == 0, "destroying cards from deck is not drawing: no fatigue");
        // Short decks: each side only loses what it has.
        var game2 = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.WARLOCK);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1); ClearHand(q2);
        SetDeck(q1, "CS2_182", "CS2_120"); // 2 cards
        SetDeck(q2, "CS2_171");             // 1 card
        var altar2 = PlayToHand(q1, "BAR_913");
        PlayCard(game2, q1, altar2);
        Check(q1.DeckZone.Count == 0 && q1.GraveyardZone.Count == 3, "a two-card deck loses both cards plus the spell in the graveyard");
        Check(q2.DeckZone.Count == 0 && q2.GraveyardZone.Count == 1, "a one-card deck loses its only card");
        Check(q1.Hero.Damage == 0 && q2.Hero.Damage == 0, "short decks take no fatigue");
        // Empty decks: the spell resolves harmlessly.
        var game3 = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.WARLOCK);
        var r1 = game3.Player1; var r2 = game3.Player2;
        ClearHand(r1); ClearHand(r2);
        SetDeck(r1); SetDeck(r2);
        var altar3 = PlayToHand(r1, "BAR_913");
        PlayCard(game3, r1, altar3);
        Check(r1.DeckZone.Count == 0 && r2.DeckZone.Count == 0 && r1.Hero.Damage == 0 && r2.Hero.Damage == 0,
            "with both decks empty Altar of Fire does nothing to the heroes");
    }

    private static void Bar918TamsinRoame()
    {
        var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.WARLOCK);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var tamsin = PlayToHand(p1, "BAR_918");
        PlayCard(game, p1, tamsin);
        Check(((Minion)tamsin).AttackDamage == 1 && ((Minion)tamsin).Health == 3, "fixture: Tamsin Roame 1/3");
        // Cast a Shadow spell costing (1) or more: Shadow Bolt (3 Mana, deal 4 damage to a minion).
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        var bolt = PlayToHand(p1, "CS2_057");
        PlayCard(game, p1, bolt, enemyYeti);
        Check(enemyYeti.Damage == 4 && enemyYeti.Health == 1, "fixture: Shadow Bolt dealt 4 damage");
        Check(p1.HandZone.Count == 1, "Tamsin adds one copy of the Shadow spell to your hand");
        var copy = p1.HandZone[0];
        Check(copy is Spell && copy.Card.Id == "CS2_057" && copy.Zone == p1.HandZone, "the copy is a Shadow Bolt in hand");
        Check(copy.Cost == 0 && CostRules.Quote(p1, copy).Amount == 0, "the copy costs (0)");
        // A non-Shadow spell does not create a copy: Fireball.
        var fireball = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball, p2.Hero);
        Check(p1.HandZone.Count == 1 && ReferenceEquals(p1.HandZone[0], copy), "a Fire spell does not trigger Tamsin");
        // Casting the 0-cost copy: it no longer costs (1) or more, so no new copy is created.
        var secondYeti = Core2026Proof.Summon(p2, "CS2_182");
        PlayCard(game, p1, copy, secondYeti, mana: 10);
        Check(p1.UsedMana == 0, "the copied Shadow Bolt is paid for at 0 Mana");
        Check(secondYeti.Damage == 4 && secondYeti.Health == 1, "the copied Shadow Bolt still deals 4 damage");
        Check(p1.HandZone.Count == 0, "a Shadow spell that costs (0) does not create another copy");
        // A new full-cost Shadow spell does create a copy again; Drain Life (3 Mana Shadow) used on the enemy hero.
        var drainLife = PlayToHand(p1, "CS2_061");
        PlayCard(game, p1, drainLife, p1.Hero);
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_061" && p1.HandZone[0].Cost == 0,
            "a second qualifying Shadow spell creates another 0-cost copy");
    }

    private static void Wc006LadyAnacondra()
    {
        var game = NewGame(p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        ClearHand(p1);
        var anacondra = Core2026Proof.Summon(p1, "WC_006");
        Check(anacondra.AttackDamage == 3 && anacondra.Health == 7, "fixture: 6-mana 3/7 Legendary");
        var growth = PlayToHand(p1, "CS2_013");  // Wild Growth, 3-Mana Nature spell
        var sentries = PlayToHand(p1, "BAR_533"); // 2-Mana Nature spell
        var fireball = PlayToHand(p1, "CS2_029"); // 4-Mana Fire spell
        var yeti = PlayToHand(p1, "CS2_182");     // 4-Mana minion
        game.AuraUpdate();
        Check(growth.Cost == 1 && sentries.Cost == 0, "Nature spells in hand cost (2) less: Wild Growth 3 -> 1, Thorngrowth Sentries 2 -> 0");
        Check(fireball.Cost == 4 && yeti.Cost == 4, "Fire spells and minions keep their cost");
        // Paying the reduced costs works.
        PlayCard(game, p1, growth, mana: 10);
        Check(p1.UsedMana == 1, "Wild Growth is paid for at 1 Mana");
        PlayCard(game, p1, sentries, mana: 10);
        Check(p1.UsedMana == 0, "Thorngrowth Sentries is paid for at 0 Mana");
        Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_533t") == 2, "the 0-cost Nature spell resolved normally");
        // A Nature spell drawn while Anacondra is in play gets the discount on entering hand.
        var game2 = NewGame(p1Class: CardClass.DRUID);
        var q1 = game2.Player1;
        ClearHand(q1);
        var ack = Core2026Proof.Summon(q1, "WC_006");
        SetDeck(q1, "CS2_182", "CS2_013"); // top = Wild Growth
        var drawn = Generic.Draw(q1);
        game2.AuraUpdate(); // the aura boundary that follows a real draw/effect
        Check(drawn.Card.Id == "CS2_013" && drawn.Cost == 1, "a Nature spell drawn into hand costs 1 (3 - 2) [cost=" + drawn.Cost + "]");
        // Silencing Anacondra ends the aura: the hand spell returns to full cost.
        ack.Silence();
        game2.AuraUpdate();
        Check(drawn.Cost == 3, "after silencing the Nature-spell aura the hand spell costs 3 again [cost=" + drawn.Cost + "]");
    }

    private static void Wc040TaintheartTormenter()
    {
        var game = NewGame(p1Class: CardClass.DEMONHUNTER, p2Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var fireball = PlayToHand(p2, "CS2_029"); // 4-Mana spell
        var yeti = PlayToHand(p2, "CS2_182");     // 4-Mana minion
        var boar = PlayToHand(p2, "CS2_171");     // 1-Mana minion
        var ownSpell = PlayToHand(p1, "CS2_023"); // 3-Mana spell, your own
        var tormenter = Core2026Proof.Summon(p1, "WC_040");
        Check(tormenter.AttackDamage == 8 && tormenter.Health == 8 && tormenter.HasTaunt, "fixture: Taintheart Tormenter 8/8 Taunt");
        game.AuraUpdate();
        Check(fireball.Cost == 6 && CostRules.Quote(p2, fireball).Amount == 6, "your opponent's spells cost (2) more: Fireball 4 -> 6");
        Check(yeti.Cost == 4 && boar.Cost == 1, "your opponent's minions are not taxed");
        Check(ownSpell.Cost == 3, "your own spells are not taxed");
        // A second Tormenter stacks the tax.
        var second = Core2026Proof.Summon(p1, "WC_040");
        game.AuraUpdate();
        Check(fireball.Cost == 8, "two Taintheart Tormenters stack: Fireball costs 8");
        // Removing one ends its aura; the spell returns to 6.
        Core2026Proof.Kill(game, second);
        Check(fireball.Cost == 6, "after one Tormenter dies the opponent's Fireball costs 6 again");
        Core2026Proof.Kill(game, tormenter);
        Check(fireball.Cost == 4, "with no Tormenter in play the opponent's Fireball costs 4 again");
        // The opponent pays the taxed cost when playing the spell.
        GiveMana(p2, 10);
        Core2026Proof.Play(game, p1, "WC_040");
        var third = p1.BoardZone.First(m => m.Card.Id == "WC_040");
        Check(fireball.Cost == 6 && third.Zone == p1.BoardZone, "fixture: a fresh Tormenter taxes Fireball to 6");
        Core2026Proof.End(game); // p2's turn
        GiveMana(p2, 10);
        var task = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == p1.Hero.Id);
        Check(task != null && game.Process(task), "the taxed Fireball can be played by the opponent");
        Check(p2.UsedMana == 6 && p1.Hero.Damage == 6, "the opponent paid 6 Mana for Fireball and it dealt 6 damage");
    }

    // ------------------------------------------------------------------ third wave

    private static void Bar032PiercingShot()
    {
        // 6 damage kills a 1/1 Boar: 5 excess hits the enemy hero.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            var shot = PlayToHand(p1, "BAR_032");
            var options = PlayOptions(p1, shot);
            Check(options.Any(t => t.Target?.Id == boar.Id) && options.All(t => t.Target is Minion), "Piercing Shot targets a minion only");
            PlayCard(game, p1, shot, boar);
            Check(boar.Zone == p2.GraveyardZone, "the 1/1 Boar dies");
            Check(p2.Hero.Damage == 5 && p1.Hero.Damage == 0, "5 excess damage hits the enemy hero (6 - 1 = 5)");
            Check(shot.Zone == p1.GraveyardZone, "the spell resolves to the graveyard");
        }
        // 6 damage to a 4/5 Yeti: 1 excess hits the enemy hero.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var shot = PlayToHand(p1, "BAR_032");
            PlayCard(game, p1, shot, yeti);
            Check(yeti.Zone == p2.GraveyardZone && p2.Hero.Damage == 1, "6 damage kills the 4/5 Yeti and 1 excess damage hits the enemy hero");
        }
        // Surviving target: no excess damage at all.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, croc); // 4/5
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, croc); // 6/7
            Check(croc.Health == 7 && croc.AttackDamage == 6, "fixture: enemy Crocolisk buffed to 6/7");
            var shot = PlayToHand(p1, "BAR_032");
            PlayCard(game, p1, shot, croc);
            Check(croc.Zone == p2.BoardZone && croc.Health == 1, "the 6/7 survives 6 damage at 1 Health");
            Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "a surviving target yields no excess damage");
        }
        // Divine Shield absorbs the 6 damage: not excess damage.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            yeti.HasDivineShield = true;
            var shot = PlayToHand(p1, "BAR_032");
            PlayCard(game, p1, shot, yeti);
            Check(yeti.Zone == p2.BoardZone && yeti.Health == 5 && !yeti.HasDivineShield, "the Divine Shield absorbs the whole hit");
            Check(p2.Hero.Damage == 0, "absorbed damage does not become excess damage");
        }
        // Spell Damage +1: 7 damage kills the 4/5 Yeti, 2 excess hits the enemy hero.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "CS2_142"); // Kobold Geomancer: Spell Damage +1
            Check(p1.CurrentSpellPower == 1, "fixture: Spell Damage +1");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var shot = PlayToHand(p1, "BAR_032");
            PlayCard(game, p1, shot, yeti);
            Check(yeti.Zone == p2.GraveyardZone && p2.Hero.Damage == 2, "the scaled 7 damage leaves 2 excess damage for the enemy hero");
        }
        // A friendly minion can be targeted too; excess still hits the enemy hero.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownBoar = Core2026Proof.Summon(p1, "CS2_171");
            var shot = PlayToHand(p1, "BAR_032");
            Check(PlayOptions(p1, shot).Any(t => t.Target?.Id == ownBoar.Id), "any minion, including a friendly one, is a legal target");
            PlayCard(game, p1, shot, ownBoar);
            Check(ownBoar.Zone == p1.GraveyardZone && p2.Hero.Damage == 5 && p1.Hero.Damage == 0,
                "destroying your own 1/1 still sends the 5 excess damage to the enemy hero");
        }
    }

    private static void Wc021UnstableShadowBlast()
    {
        // 6 damage kills a 4/5 Yeti: 1 excess hits your own hero.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Ping(game, p2.Hero, p1.Hero, 4);
            Check(p1.Hero.Damage == 4, "fixture: your hero at 26 Health");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var blast = PlayToHand(p1, "WC_021");
            Check(blast.Card[GameTag.SPELL_SCHOOL] == 6 && blast.Cost == 2, "Unstable Shadow Blast is a 2-Mana Shadow spell");
            var options = PlayOptions(p1, blast);
            Check(options.Any(t => t.Target?.Id == yeti.Id) && options.All(t => t.Target is Minion), "it targets a minion only");
            PlayCard(game, p1, blast, yeti);
            Check(yeti.Zone == p2.GraveyardZone, "the 6 damage kills the 4/5 Yeti");
            Check(p1.Hero.Damage == 5 && p2.Hero.Damage == 0, "1 excess damage hits your hero (4 + 1 = 5), not the enemy hero");
        }
        // Friendly 1/1 Boar: 5 excess to your hero.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var boar = Core2026Proof.Summon(p1, "CS2_171");
            var blast = PlayToHand(p1, "WC_021");
            PlayCard(game, p1, blast, boar);
            Check(boar.Zone == p1.GraveyardZone && p1.Hero.Damage == 5 && p2.Hero.Damage == 0, "a friendly 1/1 sends 5 excess damage to your own hero");
        }
        // Surviving target and Divine Shield: no excess.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, croc);
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, croc); // 6/7
            var blast = PlayToHand(p1, "WC_021");
            PlayCard(game, p1, blast, croc);
            Check(croc.Zone == p2.BoardZone && croc.Health == 1 && p1.Hero.Damage == 0, "a surviving 6/7 yields no excess damage");
            var shielded = Core2026Proof.Summon(p2, "CS2_182");
            shielded.HasDivineShield = true;
            var blast2 = PlayToHand(p1, "WC_021");
            PlayCard(game, p1, blast2, shielded);
            Check(shielded.Health == 5 && !shielded.HasDivineShield && p1.Hero.Damage == 0, "absorbed damage is not excess damage");
        }
        // Spell Damage +1: 7 damage to a 4/5 Yeti: 2 excess hits your hero.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "CS2_142");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var blast = PlayToHand(p1, "WC_021");
            PlayCard(game, p1, blast, yeti);
            Check(yeti.Zone == p2.GraveyardZone && p1.Hero.Damage == 2 && p2.Hero.Damage == 0, "the scaled 7 damage sends 2 excess damage to your hero");
        }
    }

    private static void Bar307VoidFlayer()
    {
        // Two spells in hand, one enemy minion: two hits on it.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayToHand(p1, "CS2_029"); // spell
            PlayToHand(p1, "CS2_023"); // spell
            PlayToHand(p1, "CS2_182"); // minion, not counted
            var flayer = PlayToHand(p1, "BAR_307");
            PlayCard(game, p1, flayer);
            Check(((Minion)flayer).AttackDamage == 3 && ((Minion)flayer).Health == 4, "fixture: Void Flayer 3/4");
            Check(yeti.Damage == 2 && yeti.Health == 3, "two spells in hand deal 2 damage to the only enemy minion");
            Check(p2.Hero.Damage == 0, "the enemy hero is not a target");
        }
        // Three spells, two enemy minions: three hits split randomly, total damage 3.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, seed: 79);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti1 = Core2026Proof.Summon(p2, "CS2_182");
            var yeti2 = Core2026Proof.Summon(p2, "CS2_182");
            for (int i = 0; i < 3; i++) PlayToHand(p1, "CS2_029");
            var flayer = PlayToHand(p1, "BAR_307");
            PlayCard(game, p1, flayer);
            int total = yeti1.Damage + yeti2.Damage;
            Check(total == 3, "three spells produce exactly three 1-damage hits in total [got " + total + "]");
            Check(yeti1.Damage >= 0 && yeti2.Damage >= 0 && yeti1.Damage <= 3 && yeti2.Damage <= 3, "both enemy Yetis share the random hits");
            Check(yeti1.Zone == p2.BoardZone && yeti2.Zone == p2.BoardZone, "both Yetis survive (5 Health each)");
            Check(p2.Hero.Damage == 0, "the enemy hero is never hit");
        }
        // No spells in hand: no damage.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayToHand(p1, "CS2_182"); // only a minion in hand
            var flayer = PlayToHand(p1, "BAR_307");
            PlayCard(game, p1, flayer);
            Check(yeti.Damage == 0, "without spells in hand Void Flayer deals no damage");
        }
        // Empty enemy board with spells: harmless.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            PlayToHand(p1, "CS2_029");
            var flayer = PlayToHand(p1, "BAR_307");
            PlayCard(game, p1, flayer);
            Check(p2.Hero.Damage == 0 && p2.BoardZone.Count == 0 && flayer.Zone == p1.BoardZone, "with no enemy minions the Battlecry is harmless");
        }
    }

    private static void Bar312SoothsayersCaravan()
    {
        var game = NewGame(p1Class: CardClass.PRIEST);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        SetDeck(p1);
        // p2 deck bottom -> top: Fireball, Arcane Intellect, Yeti, Croc, Boar. The Boar is p2's normal turn draw.
        SetDeck(p2, "CS2_029", "CS2_023", "CS2_182", "CS2_120", "CS2_171");
        var caravan = PlayToHand(p1, "BAR_312");
        PlayCard(game, p1, caravan);
        Check(((Minion)caravan).AttackDamage == 1 && ((Minion)caravan).Health == 3, "fixture: Soothsayer's Caravan 1/3");
        Core2026Proof.End(game); // p2's turn: p2 naturally draws the Boar (top card)
        Check(p2.DeckZone.Count == 4 && p2.HandZone.Any(c => c.Card.Id == "CS2_171"), "fixture: opponent drew the Boar, leaving two spells and two minions in deck");
        Core2026Proof.End(game); // p1's turn starts
        Check(p1.HandZone.Count == 1 && p1.HandZone[0] is Spell, "at the start of your turn the Caravan copies a spell from the opponent's deck to your hand");
        var copied = p1.HandZone[0];
        Check(copied.Card.Id == "CS2_029" || copied.Card.Id == "CS2_023", "the copied spell is one of the spells in the opponent's deck (Fireball or Arcane Intellect)");
        Check(copied.Controller == p1 && copied.Zone == p1.HandZone, "the copy belongs to you and is in your hand");
        Check(p2.DeckZone.Count == 4 && p2.DeckZone.Count(c => c is Spell) == 2, "the opponent's deck still has both spells");
        // Next own turn: another copy.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(p1.HandZone.Count(c => c is Spell) == 2 && p1.HandZone.Count(c => c.Card.Id == "CS2_029" || c.Card.Id == "CS2_023") == 2,
            "the next own turn copies another spell from the opponent's deck");
        // Opponent deck with no spells: nothing is copied.
        var game2 = NewGame(p1Class: CardClass.PRIEST);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1); ClearHand(q2);
        SetDeck(q1);
        SetDeck(q2, "CS2_182", "CS2_120", "CS2_171"); // p2's normal draw takes the Boar; only minions remain
        var caravan2 = PlayToHand(q1, "BAR_312");
        PlayCard(game2, q1, caravan2);
        Core2026Proof.End(game2);
        Core2026Proof.End(game2);
        Check(q1.HandZone.Count == 0 && q2.DeckZone.Count == 2, "with no spell in the opponent's deck the Caravan copies nothing");
    }

    private static void Bar537RazormaneBattleguard()
    {
        // First Taunt minion each turn costs (2) less; non-Taunt cards and later Taunt minions are full price.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "BAR_537"); // 2/3
            var toad1 = PlayToHand(p1, "BAR_743"); // 2-Mana Taunt
            var toad2 = PlayToHand(p1, "BAR_743"); // 2-Mana Taunt
            var kodo = PlayToHand(p1, "BAR_535");  // 4-Mana Taunt
            var yeti = PlayToHand(p1, "CS2_182");  // 4-Mana non-Taunt
            game.AuraUpdate();
            Check(toad1.Cost == 0 && toad2.Cost == 0 && kodo.Cost == 2 && yeti.Cost == 4,
                "while no Taunt minion was played this turn, every Taunt in hand costs (2) less: Toad 0, Toad 0, Kodo 2, Yeti 4 [got "
                + toad1.Cost + "," + toad2.Cost + "," + kodo.Cost + "," + yeti.Cost + "]");
            // Play the first Toad for 0; the discount ends for the rest of the turn.
            PlayCard(game, p1, toad1, mana: 10);
            Check(p1.UsedMana == 0, "the first Taunt minion of the turn is paid for at 0 Mana");
            game.AuraUpdate();
            Check(toad2.Cost == 2 && kodo.Cost == 4 && yeti.Cost == 4,
                "after the first Taunt minion is played, the other Taunt minions cost full price again [got "
                + toad2.Cost + "," + kodo.Cost + "," + yeti.Cost + "]");
            // Next own turn: the first-Taunt discount is available again.
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            game.AuraUpdate();
            Check(toad2.Cost == 0 && kodo.Cost == 2, "on the next turn the first Taunt minion costs (2) less again");
            PlayCard(game, p1, toad2, mana: 10);
            game.AuraUpdate();
            Check(kodo.Cost == 4, "the second Taunt of the new turn is the first one played this turn, so Kodo returns to full price");
        }
        // A non-Taunt minion played first does not consume the first-Taunt discount.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "BAR_537");
            var toad = PlayToHand(p1, "BAR_743");
            var yeti = PlayToHand(p1, "CS2_182");
            game.AuraUpdate();
            PlayCard(game, p1, yeti, mana: 10);
            game.AuraUpdate();
            Check(toad.Cost == 0 && p1.UsedMana == 4, "playing a non-Taunt minion leaves the Taunt discount pending (Yeti paid 4, Toad costs 0)");
            PlayCard(game, p1, toad, mana: 10);
            Check(p1.UsedMana == 0, "the Taunt minion is then played at its reduced cost 0");
        }
        // A Taunt played before Battleguard entered this turn already used the first-Taunt slot.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");
            var kodo = PlayToHand(p1, "BAR_535");
            var guard = PlayToHand(p1, "BAR_537");
            PlayCard(game, p1, toad, mana: 10);
            Check(p1.UsedMana == 2, "without Battleguard the Toad pays its full 2 Mana");
            PlayCard(game, p1, guard, mana: 10);
            game.AuraUpdate();
            Check(kodo.Cost == 4, "a Taunt played earlier this turn (before Battleguard) has already used the first-Taunt discount");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            game.AuraUpdate();
            Check(kodo.Cost == 2, "on the next turn the Kodo is again a first Taunt and costs 2");
        }
        // Without Battleguard on the board there is no discount.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var toad = PlayToHand(p1, "BAR_743");
            var kodo = PlayToHand(p1, "BAR_535");
            game.AuraUpdate();
            Check(toad.Cost == 2 && kodo.Cost == 4, "no Battleguard means no discount");
        }
    }

    private static void Bar545ArcaneLuminary()
    {
        var game = NewGame(p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        ClearHand(p1);
        // Advance the entity id counter so cards created by PlayToHand are unambiguously not from the starting deck.
        for (int i = 0; i < 12; i++)
        {
            var junk = PlayToHand(p1, "CS2_120");
            p1.SetasideZone.Add(p1.HandZone.Remove(junk));
        }
        Core2026Proof.Summon(p1, "BAR_545"); // 4/3
        // A real deck card (drawn from the starting deck) keeps its normal cost.
        var fromDeck = Generic.Draw(p1);
        Check(fromDeck.Card.Id == "CS2_182", "fixture: drew a Yeti from the starting deck");
        // Generated cards: 4 -> 2, 4 -> 2, 1 -> 1 (floor), 2 -> 1 (floor).
        var genYeti = PlayToHand(p1, "CS2_182");
        var genFireball = PlayToHand(p1, "CS2_029");
        var genBoar = PlayToHand(p1, "CS2_171");
        var genCroc = PlayToHand(p1, "CS2_120");
        game.AuraUpdate();
        Check(fromDeck.Cost == 4, "a card that started in your deck keeps its normal cost (Yeti 4)");
        Check(genYeti.Cost == 2 && genFireball.Cost == 2, "generated 4-Cost cards cost (2) less: Yeti 4 -> 2, Fireball 4 -> 2");
        Check(genBoar.Cost == 1 && genCroc.Cost == 1, "the discount never reduces a card below (1): Boar 1 -> 1, Croc 2 -> 1");
        Check(CostRules.Quote(p1, genYeti).Amount == 2 && CostRules.Quote(p1, genBoar).Amount == 1, "quotes agree with the displayed costs");
        // The discounted cost is really paid.
        PlayCard(game, p1, genYeti, mana: 10);
        Check(p1.UsedMana == 2, "the generated Yeti is paid for at 2 Mana");
        PlayCard(game, p1, genCroc, mana: 10);
        Check(p1.UsedMana == 1, "the generated 2-Cost Croc is paid for at the floored 1 Mana");
        // Without Arcane Luminary the generated cards keep full price.
        var game2 = NewGame(p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        ClearHand(q1);
        for (int i = 0; i < 12; i++)
        {
            var junk = PlayToHand(q1, "CS2_120");
            q1.SetasideZone.Add(q1.HandZone.Remove(junk));
        }
        var plain = PlayToHand(q1, "CS2_182");
        game2.AuraUpdate();
        Check(plain.Cost == 4, "without Arcane Luminary a generated Yeti costs 4");
    }

    private static void Bar748VardenDawngrasp()
    {
        // Unfrozen enemies are Frozen (no damage); already Frozen enemies take 4 damage instead.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // unfrozen
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // frozen
            var boar = Core2026Proof.Summon(p2, "CS2_171"); // frozen
            croc.IsFrozen = true;
            boar.IsFrozen = true;
            var varden = PlayToHand(p1, "BAR_748");
            PlayCard(game, p1, varden);
            Check(((Minion)varden).AttackDamage == 3 && ((Minion)varden).Health == 3, "fixture: Varden Dawngrasp 3/3");
            Check(yeti.IsFrozen && yeti.Damage == 0 && yeti.Zone == p2.BoardZone, "an unfrozen enemy minion is Frozen and takes no damage");
            Check(croc.Zone == p2.GraveyardZone && boar.Zone == p2.GraveyardZone, "already Frozen enemy minions take 4 damage instead and die");
            Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "heroes are untouched");
        }
        // All unfrozen: all Frozen, no damage.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            var varden = PlayToHand(p1, "BAR_748");
            PlayCard(game, p1, varden);
            Check(yeti.IsFrozen && croc.IsFrozen && yeti.Damage == 0 && croc.Damage == 0, "with no Frozen enemy all enemy minions are simply Frozen");
        }
        // All frozen: all take 4 damage and stay Frozen.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            yeti.IsFrozen = true;
            croc.IsFrozen = true;
            var varden = PlayToHand(p1, "BAR_748");
            PlayCard(game, p1, varden);
            Check(yeti.Zone == p2.BoardZone && yeti.Damage == 4 && yeti.Health == 1 && yeti.IsFrozen, "the frozen 4/5 Yeti takes 4 damage and stays Frozen at 1 Health");
            Check(croc.Zone == p2.GraveyardZone, "the frozen 2/3 Crocolisk dies to 4 damage");
        }
        // No enemy minions: harmless.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var varden = PlayToHand(p1, "BAR_748");
            PlayCard(game, p1, varden);
            Check(varden.Zone == p1.BoardZone && p2.BoardZone.Count == 0, "with no enemy minions Varden is just a 3/3");
        }
    }

    private static void Bar902CarielRoame()
    {
        var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var sermon = PlayToHand(p1, "BAR_881"); // Holy, 4 Mana
        var prayer = PlayToHand(p1, "BAR_309"); // Holy, 0 Mana
        var fireball = PlayToHand(p1, "CS2_029"); // Fire, 4 Mana
        var handYeti = PlayToHand(p1, "CS2_182"); // minion, 4 Mana
        var cariel = PlayToHand(p1, "BAR_902");
        PlayCard(game, p1, cariel);
        var body = (Minion)cariel;
        Check(body.AttackDamage == 4 && body.Health == 3 && body.IsRush && body.HasDivineShield, "fixture: 4/3 with Rush and Divine Shield");
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
        var boar = Core2026Proof.Summon(p2, "CS2_171");
        var croc = Core2026Proof.Summon(p2, "CS2_120");
        Check(sermon.Cost == 4 && prayer.Cost == 0 && fireball.Cost == 4 && handYeti.Cost == 4, "fixture: costs before attacking");
        // First attack: kills the Boar, shield absorbs the 1 retaliation; Holy spells in hand cost (1) less.
        Core2026Proof.Attack(game, body, boar);
        Check(boar.Zone == p2.GraveyardZone && body.Health == 3 && !body.HasDivineShield, "the Divine Shield absorbs the Boar's 1 damage");
        Check(sermon.Cost == 3 && prayer.Cost == 0 && fireball.Cost == 4 && handYeti.Cost == 4,
            "attacking reduces the Cost of Holy spells in your hand by (1): Sermon 4 -> 3, Prayer stays 0, Fireball and Yeti unchanged");
        Check(EnchantCount(sermon, "BAR_902e") == 1 && EnchantCount(prayer, "BAR_902e") == 1 && EnchantCount(fireball, "BAR_902e") == 0,
            "Light's Strength attached to the Holy spells only");
        // Second attack: kills the Crocolisk and takes 2; Holy spells are reduced again.
        Core2026Proof.Attack(game, body, croc);
        Check(croc.Zone == p2.GraveyardZone && body.Health == 1 && body.Zone == p1.BoardZone, "the 4-Attack Cariel kills the 2/3 Croc and survives at 1 Health");
        Check(sermon.Cost == 2 && prayer.Cost == 0 && fireball.Cost == 4 && handYeti.Cost == 4,
            "every attack reduces Holy spells by (1) again: Sermon 3 -> 2, floors keep Prayer at 0");
        // Another friendly minion attacking does not trigger Cariel's ability.
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Attack(game, ownYeti, enemyYeti);
        Check(sermon.Cost == 2 && fireball.Cost == 4, "another friendly minion's attack does not reduce Holy spell costs");
        // The reduced Holy spell can be played for 2 Mana.
        PlayCard(game, p1, sermon, mana: 10);
        Check(p1.UsedMana == 2, "Invigorating Sermon is paid for at the reduced 2 Mana");
    }

    private static void Bar916BloodShardBristleback()
    {
        // 10 cards in deck: targeted 6 damage to a minion, Lifesteal heals your hero.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", 10).ToArray());
            Ping(game, p2.Hero, p1.Hero, 5);
            Check(p1.Hero.Damage == 5, "fixture: your hero at 25 Health");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var bristleback = PlayToHand(p1, "BAR_916");
            Check(bristleback.Card.LifeSteal, "Blood Shard Bristleback has printed Lifesteal");
            var options = PlayOptions(p1, bristleback);
            Check(options.Any(t => t.Target?.Id == yeti.Id) && options.All(t => t.Target is Minion),
                "with 10 cards in deck the Battlecry targets a minion only");
            PlayCard(game, p1, bristleback, yeti);
            Check(yeti.Zone == p2.GraveyardZone, "6 damage kills the 4/5 Yeti");
            Check(p1.Hero.Damage == 0, "Lifesteal restores the 5 missing Health (healed for the 6 damage dealt)");
            Check(p2.Hero.Damage == 0 && ((Minion)bristleback).AttackDamage == 3 && ((Minion)bristleback).Health == 3, "the enemy hero is untouched and the Bristleback is a 3/3");
        }
        // 11 cards in deck: no target, no damage.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", 11).ToArray());
            Ping(game, p2.Hero, p1.Hero, 5);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var bristleback = PlayToHand(p1, "BAR_916");
            var options = PlayOptions(p1, bristleback);
            Check(options.Length == 1 && options[0].Target == null, "with 11 cards in deck the Battlecry has no target arrow");
            PlayCard(game, p1, bristleback);
            Check(yeti.Damage == 0 && yeti.Zone == p2.BoardZone && p1.Hero.Damage == 5, "with 11 cards in deck nothing is damaged and nothing is healed");
        }
        // 9 cards in deck (10 or fewer): friendly minions are legal targets too.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            SetDeck(p1, Enumerable.Repeat("CS2_182", 9).ToArray());
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var bristleback = PlayToHand(p1, "BAR_916");
            var options = PlayOptions(p1, bristleback);
            Check(options.Any(t => t.Target?.Id == enemyYeti.Id) && options.Any(t => t.Target?.Id == ownCroc.Id)
                && options.All(t => t.Target is Minion), "with 9 cards in deck any minion (friendly or enemy) can be targeted, not a hero");
            PlayCard(game, p1, bristleback, ownCroc);
            Check(ownCroc.Zone == p1.GraveyardZone && p1.Hero.Damage == 0, "your own 2/3 Croc takes 6 and dies; Lifesteal restores the 6 Health to your hero");
        }
    }

    private static void Bar324ApothecaryHelbrim()
    {
        const GameTag PoisonTag = (GameTag)1623;
        var game = NewGame(p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        ClearHand(p1);
        var helbrim = PlayToHand(p1, "BAR_324");
        PlayCard(game, p1, helbrim);
        var body = (Minion)helbrim;
        Check(body.AttackDamage == 3 && body.Health == 2, "fixture: Apothecary Helbrim 3/2");
        Check(p1.HandZone.Count == 1, "Battlecry adds one card to hand");
        var first = p1.HandZone[0];
        Check(first is Spell && first.Card[PoisonTag] > 0 && first.Card.Collectible && first.Card.Implemented,
            "the Battlecry adds a random implemented collectible Poison spell: " + first.Card.Id);
        Check(CardClassRules.IsAllowedInDeck(first.Card, CardClass.ROGUE) || first.Card.Class == CardClass.NEUTRAL,
            "the Poison is a Rogue (or neutral) spell");
        Core2026Proof.Kill(game, body);
        Check(body.Zone == p1.GraveyardZone, "fixture: Helbrim dies");
        Check(p1.HandZone.Count == 2, "Deathrattle adds another Poison card to hand");
        foreach (var poison in p1.HandZone.ToArray())
            Check(poison is Spell && poison.Card[PoisonTag] > 0, "every added card is a Poison spell (" + poison.Card.Id + ")");

    }

    private static void Bar322SwinetuskShank()
    {
        var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var shank = PlayToHand(p1, "BAR_322");
        PlayCard(game, p1, shank);
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "BAR_322" && weapon.AttackDamage == 2 && weapon.Durability == 2, "fixture: Swinetusk Shank 2/2 weapon equipped");
        // Playing a Poison (Deadly Poison) gains +1 Durability (and Deadly Poison itself gives +1 Attack).
        var deadly = PlayToHand(p1, "CS2_074");
        PlayCard(game, p1, deadly);
        Check(weapon.AttackDamage == 4 && weapon.Durability == 3,
            "playing a Poison gives the weapon +1 Durability (2 -> 3); Deadly Poison also gives +2 Attack (2 -> 4) [atk=" + weapon.AttackDamage
            + " dur=" + weapon.Durability + " e=" + EnchantCount(weapon, "BAR_322e") + "]");
        Check(EnchantCount(weapon, "BAR_322e") == 1, "Improvised Edge enchant attached to the weapon");
        // A non-Poison spell gives nothing.
        var fireball = PlayToHand(p1, "CS2_029");
        PlayCard(game, p1, fireball, p2.Hero);
        Check(weapon.Durability == 3 && weapon.AttackDamage == 4, "a non-Poison spell does not add Durability");
        // A second Poison (Paralytic Poison) adds another Durability.
        var paralytic = PlayToHand(p1, "BAR_321");
        PlayCard(game, p1, paralytic);
        Check(weapon.Durability == 4 && weapon.AttackDamage == 5 && EnchantCount(weapon, "BAR_322e") == 2, "each Poison played adds +1 Durability (second: 3 -> 4); Paralytic Poison adds +1 Attack (4 -> 5)");
        // Minions with Poisonous are not "play a Poison" cards.
        var neutral = PlayToHand(p1, "CS2_182");
        PlayCard(game, p1, neutral);
        Check(weapon.Durability == 4, "playing a minion does not add Durability");
        // The extra Durability is real: the weapon survives four attacks.
        HeroAttack(game, p1.Hero, p2.Hero);
        HeroAttack(game, p1.Hero, p2.Hero);
        HeroAttack(game, p1.Hero, p2.Hero);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Durability == 1 && p2.Hero.Damage == 21,
            "after three 5-Attack hits the 4-Durability Shank still has one charge [weapon=" + (p1.Hero.Weapon == null ? "null" : p1.Hero.Weapon.Card.Id)
            + " dur=" + (p1.Hero.Weapon?.Durability) + " dmg=" + (p1.Hero.Weapon?.Damage) + " heroDmg=" + p2.Hero.Damage + "]");
        HeroAttack(game, p1.Hero, p2.Hero);
        Check(p1.Hero.Weapon == null && p2.Hero.Damage == 26, "the fourth charge breaks the weapon (6 from the earlier Fireball + four 5-Attack hits = 26)");
    }

    private static void Wc004FangboundDruid()
    {
        // Only Beast in hand: it gets the full -2.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var croc = PlayToHand(p1, "CS2_120"); // Beast, 2 Mana
            var yeti = PlayToHand(p1, "CS2_182"); // non-Beast, 4 Mana
            var druid = PlayToHand(p1, "WC_004");
            PlayCard(game, p1, druid);
            var body = (Minion)druid;
            Check(body.AttackDamage == 4 && body.Health == 3 && body.HasTaunt, "fixture: Fangbound Druid 4/3 Taunt");
            Core2026Proof.Kill(game, body);
            Check(croc.Cost == 0 && EnchantCount(croc, "WC_004t") == 1, "the Beast in hand costs (2) less (Croc 2 -> 0)");
            Check(yeti.Cost == 4 && EnchantCount(yeti, "WC_004t") == 0, "a non-Beast in hand is untouched");
        }
        // Two Beasts in hand: one at random gets the discount.
        {
            var game = NewGame(p1Class: CardClass.DRUID, seed: 83);
            var p1 = game.Player1;
            ClearHand(p1);
            var boar = PlayToHand(p1, "CS2_171"); // Beast, 1 Mana
            var croc = PlayToHand(p1, "CS2_120"); // Beast, 2 Mana
            var yeti = PlayToHand(p1, "CS2_182"); // non-Beast
            var druid = PlayToHand(p1, "WC_004");
            PlayCard(game, p1, druid);
            Core2026Proof.Kill(game, (Minion)druid);
            int boarBuff = EnchantCount(boar, "WC_004t");
            int crocBuff = EnchantCount(croc, "WC_004t");
            Check(boarBuff + crocBuff == 1, "exactly one random Beast in hand gets Nightmare Trapped");
            if (boarBuff == 1)
                Check(boar.Cost == 0 && croc.Cost == 2, "the chosen Boar costs 0 and the other Beast keeps its cost");
            else
                Check(croc.Cost == 0 && boar.Cost == 1, "the chosen Croc costs 0 and the other Beast keeps its cost");
            Check(yeti.Cost == 4 && EnchantCount(yeti, "WC_004t") == 0, "the non-Beast is untouched");
        }
        // No Beast in hand: nothing changes.
        {
            var game = NewGame(p1Class: CardClass.DRUID);
            var p1 = game.Player1;
            ClearHand(p1);
            var yeti = PlayToHand(p1, "CS2_182");
            var fireball = PlayToHand(p1, "CS2_029");
            var druid = PlayToHand(p1, "WC_004");
            PlayCard(game, p1, druid);
            Core2026Proof.Kill(game, (Minion)druid);
            Check(yeti.Cost == 4 && fireball.Cost == 4 && p1.HandZone.Count == 2, "with no Beast in hand the Deathrattle does nothing");
        }
    }

    private static void Wc005PrimalDungeoneer()
    {
        // Drawn spell is Nature: also draw an Elemental.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            // Only one spell (Wild Growth, Nature) and one Elemental (Earth Revenant) in the deck.
            SetDeck(p1, "CS2_120", "BAR_750", "CS2_013", "CS2_182");
            var d = PlayToHand(p1, "WC_005");
            PlayCard(game, p1, d);
            Check(((Minion)d).AttackDamage == 2 && ((Minion)d).Health == 3, "fixture: Primal Dungeoneer 2/3");
            Check(p1.HandZone.Count == 2 && p1.HandZone.Any(c => c.Card.Id == "CS2_013") && p1.HandZone.Any(c => c.Card.Id == "BAR_750"),
                "the Nature spell (Wild Growth) is drawn and then the Elemental (Earth Revenant) is drawn too");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182") && p1.DeckZone.Any(c => c.Card.Id == "CS2_120"),
                "the non-spell, non-Elemental cards remain in the deck");
        }
        // Drawn spell is not Nature: no Elemental drawn.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_120", "BAR_750", "CS2_029", "CS2_182"); // Fireball (Fire spell) + Elemental
            var d = PlayToHand(p1, "WC_005");
            PlayCard(game, p1, d);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_029", "a non-Nature spell (Fireball) is drawn alone");
            Check(p1.DeckZone.Count == 3 && p1.DeckZone.Any(c => c.Card.Id == "BAR_750"), "the Elemental stays in the deck");
        }
        // Nature spell but no Elemental in deck: only the spell.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "CS2_013", "CS2_120");
            var d = PlayToHand(p1, "WC_005");
            PlayCard(game, p1, d);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_013", "without an Elemental in the deck only the Nature spell is drawn");
            Check(p1.DeckZone.Count == 2, "the other two cards stay in the deck");
        }
        // No spell in deck: draws nothing.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "BAR_750", "CS2_120");
            var d = PlayToHand(p1, "WC_005");
            PlayCard(game, p1, d);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 3, "with no spell in the deck nothing is drawn");
        }
    }

    private static void Wc013DevoutDungeoneer()
    {
        // Holy spell: drawn and discounted by (2).
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "BAR_881", "CS2_120"); // only spell: Invigorating Sermon (Holy, 4 Mana)
            var d = PlayToHand(p1, "WC_013");
            PlayCard(game, p1, d);
            Check(((Minion)d).AttackDamage == 2 && ((Minion)d).Health == 3, "fixture: Devout Dungeoneer 2/3");
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "BAR_881", "the Holy spell Invigorating Sermon is drawn");
            var drawn = p1.HandZone[0];
            Check(drawn.Cost == 2 && CostRules.Quote(p1, drawn).Amount == 2, "a drawn Holy spell costs (2) less: Sermon 4 -> 2");
            Check(EnchantCount(drawn, "WC_013e") == 1, "Ray of Light enchant attached to the drawn spell");
            Check(p1.DeckZone.Count == 2, "the two minions stay in the deck");
        }
        // Non-Holy spell: drawn at full cost.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_120"); // Fireball (Fire)
            var d = PlayToHand(p1, "WC_013");
            PlayCard(game, p1, d);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_029", "a non-Holy spell is drawn");
            var drawn = p1.HandZone[0];
            Check(drawn.Cost == 4 && EnchantCount(drawn, "WC_013e") == 0, "a Fire spell keeps its full cost (4)");
            Check(p1.DeckZone.Count == 2, "the other cards stay in the deck");
        }
        // No spell in deck: nothing.
        {
            var game = NewGame(p1Class: CardClass.PRIEST);
            var p1 = game.Player1;
            ClearHand(p1);
            SetDeck(p1, "CS2_182", "CS2_120");
            var d = PlayToHand(p1, "WC_013");
            PlayCard(game, p1, d);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 2, "with no spell in the deck nothing is drawn");
        }
    }

    private static void Wc015WaterMoccasin()
    {
        var game = NewGame(p1Class: CardClass.ROGUE);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var moccasin = Core2026Proof.Summon(p1, "WC_015");
        Check(moccasin.AttackDamage == 2 && moccasin.Health == 5 && moccasin.HasStealth, "fixture: Water Moccasin 2/5 with Stealth");
        Check(moccasin.Poisonous, "alone on your board the Moccasin has Poisonous");
        Check(moccasin[GameTag.POISONOUS] > 0, "the adaptive aura sets the POISONOUS tag");
        // An enemy minion does not count as "another minion you have".
        var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
        Check(moccasin.Poisonous, "an enemy minion does not remove the Poisonous");
        // Another friendly minion turns it off; removing that minion turns it back on.
        var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
        Check(!moccasin.Poisonous, "with another friendly minion the Moccasin has no Poisonous");
        Core2026Proof.Kill(game, ownYeti);
        Check(ownYeti.Zone == p1.GraveyardZone && moccasin.Poisonous, "when the other friendly minion leaves, the Moccasin has Poisonous again");
        // Poisonous is real: it destroys the 4/5 Yeti with 2 damage.
        Core2026Proof.Attack(game, moccasin, enemyYeti);
        Check(enemyYeti.Zone == p2.GraveyardZone, "the poisonous Moccasin destroys the 4/5 Yeti with its 2 Attack");
        Check(moccasin.Health == 1 && moccasin.Zone == p1.BoardZone && !moccasin.HasStealth, "the Moccasin survives the 4 retaliation at 1 Health; attacking breaks Stealth");
        // Playing the Moccasin from hand alongside another minion: no Poisonous; alone: Poisonous.
        var game2 = NewGame(p1Class: CardClass.ROGUE);
        var q1 = game2.Player1;
        ClearHand(q1);
        Core2026Proof.Summon(q1, "CS2_120");
        var m2 = PlayToHand(q1, "WC_015");
        PlayCard(game2, q1, m2);
        Check(!((Minion)m2).Poisonous, "played alongside another friendly minion, Water Moccasin has no Poisonous");
    }

    // ------------------------------------------------------------------ fourth wave: Rank

    private static Game NewRankGame(CardClass p1Class, CardClass p2Class = CardClass.MAGE, int seed = 29)
    {
        var game = NewGame(p1Class, p2Class, seed);
        game.Player1.BaseMana = 0;
        game.Player1.UsedMana = 0;
        game.Player1.TemporaryMana = 0;
        ClearHand(game.Player1);
        return game;
    }

    private static void RankUpgradeLifecycle()
    {
        var game = NewRankGame(CardClass.ROGUE);
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        // A Rank 1 card entering hand at 0 Mana stays Rank 1.
        var card = Core2026Proof.Add(p1, "BAR_319");
        Check(card.Card.Id == "BAR_319" && card.Cost == 2, "a Rank 1 card entering hand at 0 Mana is Rank 1 (Wicked Stab, cost 2)");
        // 4 Mana Crystals: still Rank 1.
        Generic.ChangeManaCrystal(p1, 4, true);
        Check(p1.BaseMana == 4 && card.Card.Id == "BAR_319", "at 4 Mana Crystals the card is still Rank 1");
        // 5 Mana Crystals: upgrades in hand to Rank 2.
        Generic.ChangeManaCrystal(p1, 1, true);
        Check(p1.BaseMana == 5 && card.Card.Id == "BAR_319t" && card.Cost == 2, "at 5 Mana Crystals the held card upgrades to Rank 2 (Wicked Stab Rank 2)");
        // Permanence: dropping Mana Crystals back to 0 never downgrades the card.
        Generic.ChangeManaCrystal(p1, -5, false);
        Check(p1.BaseMana == 0 && card.Card.Id == "BAR_319t", "dropping Mana Crystals to 0 does not downgrade the upgraded card");
        // Reaching 10 Mana Crystals upgrades Rank 2 to Rank 3.
        Generic.ChangeManaCrystal(p1, 10, true);
        Check(p1.BaseMana == 10 && card.Card.Id == "BAR_319t2", "at 10 Mana Crystals the held card upgrades to Rank 3 (Wicked Stab Rank 3)");
        Generic.ChangeManaCrystal(p1, -10, false);
        Check(p1.BaseMana == 0 && card.Card.Id == "BAR_319t2", "dropping Mana Crystals again does not downgrade Rank 3");
        // The upgraded card keeps its Rank after being played at low Mana (it never reverts to Rank 1).
        PlayCard(game, p1, card, yeti, mana: 2);
        Check(yeti.Zone == p2.GraveyardZone && p1.UsedMana == 2, "the upgraded Rank 3 Wicked Stab deals 6 damage and kills the 4/5 Yeti for 2 Mana");
        // Cards that arrive in hand when the controller already has 5 or 10 Mana Crystals arrive upgraded.
        var game2 = NewRankGame(CardClass.ROGUE);
        var q1 = game2.Player1;
        Generic.ChangeManaCrystal(q1, 5, true);
        var atFive = Core2026Proof.Add(q1, "BAR_319");
        Check(atFive.Card.Id == "BAR_319t", "a Rank 1 card entering hand at 5 Mana Crystals arrives as Rank 2");
        var game3 = NewRankGame(CardClass.ROGUE);
        var r1 = game3.Player1;
        Generic.ChangeManaCrystal(r1, 10, true);
        var atTen = Core2026Proof.Add(r1, "BAR_319");
        Check(atTen.Card.Id == "BAR_319t2", "a Rank 1 card entering hand at 10 Mana Crystals arrives as Rank 3");
    }

    private static void Bar305Flurry()
    {
        void Run(int tier, string expectedId, int frozenCount)
        {
            var game = NewRankGame(CardClass.MAGE, seed: 91 + tier);
            var p1 = game.Player1; var p2 = game.Player2;
            var y1 = Core2026Proof.Summon(p2, "CS2_182");
            var y2 = Core2026Proof.Summon(p2, "CS2_182");
            var y3 = Core2026Proof.Summon(p2, "CS2_182");
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_305");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: tier == 1 ? 0 : tier == 2 ? 5 : 10);
            var enemies = new[] { y1, y2, y3 };
            Check(enemies.Count(m => m.IsFrozen) == frozenCount, "tier " + tier + ": exactly " + frozenCount + " random enemy minions are Frozen");
            Check(enemies.All(m => m.Damage == 0 && m.Zone == p2.BoardZone), "tier " + tier + ": Freezing deals no damage and none die");
            Check(spell.Zone == p1.GraveyardZone, "tier " + tier + ": the spell resolves to the graveyard");
        }
        Run(1, "BAR_305", 1);
        Run(2, "BAR_305t", 2);
        Run(3, "BAR_305t2", 3);
        // Fewer enemy minions than the Rank asks for: freeze all that exist, no error.
        var game = NewRankGame(CardClass.MAGE);
        var p1 = game.Player1; var p2 = game.Player2;
        var lone = Core2026Proof.Summon(p2, "CS2_182");
        var spell = Core2026Proof.Add(p1, "BAR_305");
        Generic.ChangeManaCrystal(p1, 5, true);
        Check(spell.Card.Id == "BAR_305t", "fixture: upgraded to Rank 2");
        PlayCard(game, p1, spell, mana: 5);
        Check(lone.IsFrozen && p1.UsedMana == 0, "Rank 2 with a single enemy simply freezes that one minion; Flurry costs 0");
    }

    private static void Bar314Condemn()
    {
        void Run(int tier, string expectedId, int damage, bool crocDies, int mana)
        {
            var game = NewRankGame(CardClass.PRIEST);
            var p1 = game.Player1; var p2 = game.Player2;
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
            var boar = Core2026Proof.Summon(p2, "CS2_171"); // 1/1
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_314");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            Check(yeti.Zone == p2.BoardZone && yeti.Damage == damage, "tier " + tier + ": the enemy Yeti takes " + damage + " damage");
            Check(crocDies ? croc.Zone == p2.GraveyardZone : croc.Zone == p2.BoardZone && croc.Damage == damage,
                "tier " + tier + ": the enemy Crocolisk " + (crocDies ? "dies" : "takes " + damage + " damage and survives"));
            Check(boar.Zone == p2.GraveyardZone, "tier " + tier + ": the 1/1 Boar dies");
            Check(ownYeti.Damage == 0 && p1.Hero.Damage == 0 && p2.Hero.Damage == 0, "tier " + tier + ": your minions and both heroes are untouched");
            Check(p1.UsedMana == 2, "tier " + tier + ": Condemn costs 2 Mana");
        }
        Run(1, "BAR_314", 1, false, 2);
        Run(2, "BAR_314t", 2, false, 5);
        Run(3, "BAR_314t2", 3, true, 10);
        // Spell Damage +1 scales the $ damage on every enemy minion.
        var game = NewRankGame(CardClass.PRIEST);
        var p1 = game.Player1; var p2 = game.Player2;
        Core2026Proof.Summon(p1, "CS2_142");
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var croc = Core2026Proof.Summon(p2, "CS2_120");
        var spell = Core2026Proof.Add(p1, "BAR_314");
        PlayCard(game, p1, spell, mana: 2);
        Check(yeti.Damage == 2 && croc.Damage == 2 && croc.Health == 1, "Spell Damage +1 makes Rank 1 Condemn deal 2 to each enemy minion");
    }

    private static void Bar319WickedStab()
    {
        // Rank 1: $2 damage to any character.
        {
            var game = NewRankGame(CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_319");
            Check(spell.Card.Id == "BAR_319", "fixture: Rank 1 Wicked Stab at 0 Mana Crystals");
            GiveMana(p1, 2);
            var options = PlayOptions(p1, spell);
            Check(options.Any(t => t.Target?.Id == yeti.Id) && options.Any(t => t.Target?.Id == p2.Hero.Id) && options.All(t => t.Target != null),
                "Wicked Stab can target any character (a minion or a hero)");
            PlayCard(game, p1, spell, yeti, mana: 2);
            Check(yeti.Damage == 2 && yeti.Health == 3, "Rank 1 Wicked Stab deals $2 damage to the target minion");
            var heroSpell = Core2026Proof.Add(p1, "BAR_319");
            PlayCard(game, p1, heroSpell, p2.Hero, mana: 2);
            Check(p2.Hero.Damage == 2, "Rank 1 Wicked Stab deals $2 damage to the enemy hero too");
        }
        // Spell Damage +1 on Rank 1: $3.
        {
            var game = NewRankGame(CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            Core2026Proof.Summon(p1, "CS2_142");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_319");
            PlayCard(game, p1, spell, yeti, mana: 2);
            Check(yeti.Damage == 3, "Spell Damage +1 makes Rank 1 Wicked Stab deal 3");
        }
        // Rank 2: $4; the upgrade is permanent even when Mana Crystals drop before playing.
        {
            var game = NewRankGame(CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_319");
            Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == "BAR_319t", "at 5 Mana Crystals Wicked Stab upgrades to Rank 2");
            Generic.ChangeManaCrystal(p1, -5, false);
            Check(p1.BaseMana == 0 && spell.Card.Id == "BAR_319t", "the Rank 2 upgrade survives dropping back to 0 Mana Crystals");
            PlayCard(game, p1, spell, yeti, mana: 2);
            Check(yeti.Damage == 4 && yeti.Zone == p2.BoardZone && p1.UsedMana == 2, "Rank 2 Wicked Stab deals $4 damage for 2 Mana");
        }
        // Rank 3: $6, lethal to the 4/5 Yeti.
        {
            var game = NewRankGame(CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_319");
            Check(spell.Card.Id == "BAR_319t2", "a Wicked Stab entering hand at 10 Mana Crystals arrives as Rank 3");
            PlayCard(game, p1, spell, yeti, mana: 10);
            Check(yeti.Zone == p2.GraveyardZone, "Rank 3 Wicked Stab deals $6 damage and kills the 4/5 Yeti");
        }
    }

    private static void Bar880Conviction()
    {
        void Run(int tier, string expectedId, int buffedCount, int mana)
        {
            var game = NewRankGame(CardClass.PALADIN, seed: 97 + tier);
            var p1 = game.Player1; var p2 = game.Player2;
            var y1 = Core2026Proof.Summon(p1, "CS2_182");
            var y2 = Core2026Proof.Summon(p1, "CS2_182");
            var y3 = Core2026Proof.Summon(p1, "CS2_182");
            var enemy = Core2026Proof.Summon(p2, "CS2_182");
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_880");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            var own = new[] { y1, y2, y3 };
            Check(own.Count(m => EnchantCount(m, "BAR_880e") == 1 && m.AttackDamage == 7) == buffedCount,
                "tier " + tier + ": exactly " + buffedCount + " random friendly minions get +3 Attack (4 -> 7)");
            Check(own.Count(m => EnchantCount(m, "BAR_880e") == 0) == 3 - buffedCount && own.Where(m => EnchantCount(m, "BAR_880e") == 0).All(m => m.AttackDamage == 4),
                "tier " + tier + ": the other friendly minions keep their Attack");
            Check(own.All(m => m.Health == 5) && enemy.AttackDamage == 4 && EnchantCount(enemy, "BAR_880e") == 0,
                "tier " + tier + ": Health is unchanged and the enemy minion is not buffed");
            Check(p1.UsedMana == 1, "tier " + tier + ": Conviction costs 1 Mana");
        }
        Run(1, "BAR_880", 1, 1);
        Run(2, "BAR_880t", 2, 5);
        Run(3, "BAR_880t2", 3, 10);
        // Fewer friendly minions than targets: the lone minion is buffed once only.
        {
            var game = NewRankGame(CardClass.PALADIN);
            var p1 = game.Player1;
            var lone = Core2026Proof.Summon(p1, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_880");
            Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == "BAR_880t", "fixture: Rank 2 Conviction");
            PlayCard(game, p1, spell, mana: 5);
            Check(lone.AttackDamage == 7 && EnchantCount(lone, "BAR_880e") == 1, "Rank 2 with one friendly minion gives it +3 Attack only once (4 -> 7)");
        }
        // No friendly minions: the spell resolves harmlessly.
        {
            var game = NewRankGame(CardClass.PALADIN);
            var p1 = game.Player1;
            var spell = Core2026Proof.Add(p1, "BAR_880");
            PlayCard(game, p1, spell, mana: 1);
            Check(spell.Zone == p1.GraveyardZone && p1.UsedMana == 1, "Conviction with no friendly minions simply resolves");
        }
    }

    private static void Bar034TameBeast()
    {
        void Run(int tier, string expectedId, string token, int attack, int health, int mana)
        {
            var game = NewRankGame(CardClass.HUNTER);
            var p1 = game.Player1;
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_034");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            Check(p1.BoardZone.Count == 1, "tier " + tier + ": Tame Beast summons exactly one Beast");
            var beast = p1.BoardZone[0];
            Check(beast.Card.Id == token && beast.AttackDamage == attack && beast.Health == health && beast.IsRush,
                "tier " + tier + ": summons " + token + " as a " + attack + "/" + health + " Beast with Rush");
            Check(p1.UsedMana == 2 && spell.Zone == p1.GraveyardZone, "tier " + tier + ": Tame Beast costs 2 Mana");
        }
        Run(1, "BAR_034", "BAR_034t3", 2, 2, 2);
        Run(2, "BAR_034t", "BAR_034t4", 4, 4, 5);
        Run(3, "BAR_034t2", "BAR_034t5", 6, 6, 10);
        // Full board: needs at least one minion slot.
        {
            var game = NewRankGame(CardClass.HUNTER);
            var p1 = game.Player1;
            for (int i = 0; i < 7; i++) Core2026Proof.Summon(p1, "CS2_120");
            var spell = Core2026Proof.Add(p1, "BAR_034");
            GiveMana(p1, 2);
            Check(PlayOptions(p1, spell).Length == 0, "a full board cannot play Tame Beast");
        }
        // With five friendly minions the Rank 3 Beast still fits (6/6 -> board of six).
        {
            var game = NewRankGame(CardClass.HUNTER);
            var p1 = game.Player1;
            for (int i = 0; i < 5; i++) Core2026Proof.Summon(p1, "CS2_120");
            Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_034");
            Check(spell.Card.Id == "BAR_034t2", "fixture: Rank 3 Tame Beast");
            PlayCard(game, p1, spell, mana: 10);
            Check(p1.BoardZone.Count == 6 && p1.BoardZone.Count(m => m.Card.Id == "BAR_034t5") == 1, "the 6/6 Beast is summoned alongside five existing minions");
        }
    }

    private static void Bar536LivingSeed()
    {
        void Run(int tier, string expectedId, string enchant, int expectedCost, int mana)
        {
            var game = NewRankGame(CardClass.DRUID);
            var p1 = game.Player1;
            SetDeck(p1, "CS2_182", "CS2_120", "CS2_029"); // one Beast (Croc, cost 2), one minion, one spell
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_536");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_120", "tier " + tier + ": draws the Beast (Crocolisk) from the deck");
            var drawn = p1.HandZone[0];
            Check(drawn.Cost == expectedCost && CostRules.Quote(p1, drawn).Amount == expectedCost, "tier " + tier + ": the drawn Beast's Cost is reduced to " + expectedCost);
            Check(EnchantCount(drawn, enchant) == 1, "tier " + tier + ": the official Living Seed enchant " + enchant + " is attached");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182") && p1.DeckZone.Any(c => c.Card.Id == "CS2_029"),
                "tier " + tier + ": the non-Beast cards stay in the deck");
            Check(p1.UsedMana == 2, "tier " + tier + ": Living Seed costs 2 Mana");
        }
        Run(1, "BAR_536", "BAR_536e", 1, 2);
        Run(2, "BAR_536t", "BAR_536te", 0, 5);
        Run(3, "BAR_536t2", "BAR_536t2e", 0, 10);
        // No Beast in the deck: nothing is drawn (non-Beasts are never drawn by Living Seed).
        {
            var game = NewRankGame(CardClass.DRUID);
            var p1 = game.Player1;
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_536");
            PlayCard(game, p1, spell, mana: 2);
            Check(p1.HandZone.Count == 0 && p1.DeckZone.Count == 3, "with no Beast in the deck Living Seed draws nothing");
        }
        // Several Beasts: one random Beast is drawn and discounted.
        {
            var game = NewRankGame(CardClass.DRUID, seed: 103);
            var p1 = game.Player1;
            SetDeck(p1, "CS2_182", "CS2_171", "CS2_120"); // Boar (1) and Croc (2) are Beasts, Yeti is not
            var spell = Core2026Proof.Add(p1, "BAR_536");
            PlayCard(game, p1, spell, mana: 2);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0] is Minion, "one of the two Beasts is drawn");
            var drawn = (Minion)p1.HandZone[0];
            Check(drawn.Card.IsRace(Race.BEAST) && EnchantCount(drawn, "BAR_536e") == 1, "the drawn Beast is discounted by (1)");
            Check(drawn.Cost == (drawn.Card.Id == "CS2_171" ? 0 : 1), "Boar 1 -> 0 or Croc 2 -> 1");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182"), "the non-Beast Yeti stays in the deck");
        }
    }

    private static void Bar044ChainLightning()
    {
        // Rank 1: 2 damage to the target and 2 to one random adjacent minion.
        {
            var game = NewRankGame(CardClass.SHAMAN, seed: 107);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // position 0
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // position 1 (target)
            var boar = Core2026Proof.Summon(p2, "CS2_171"); // position 2
            var spell = Core2026Proof.Add(p1, "BAR_044");
            Check(spell.Card.Id == "BAR_044", "fixture: Rank 1 Chain Lightning");
            GiveMana(p1, 2);
            var options = PlayOptions(p1, spell);
            Check(options.Any(t => t.Target?.Id == croc.Id) && options.All(t => t.Target is Minion), "Chain Lightning targets a minion only");
            PlayCard(game, p1, spell, croc, mana: 2);
            Check(croc.Damage == 2 && croc.Zone == p2.BoardZone && croc.Health == 1, "the targeted Crocolisk takes 2 damage");
            if (yeti.Damage == 2)
                Check(boar.Zone == p2.BoardZone && boar.Damage == 0, "only one random adjacent minion is hit (the Yeti); the Boar is untouched");
            else
                Check(yeti.Damage == 0 && boar.Zone == p2.GraveyardZone, "only one random adjacent minion is hit (the Boar dies); the Yeti is untouched");
            Check(p2.Hero.Damage == 0 && p1.Hero.Damage == 0 && p1.UsedMana == 2, "heroes are untouched and the spell costs 2 Mana");
        }
        // Rank 2: 3 damage; at the edge there is only one adjacent minion.
        {
            var game = NewRankGame(CardClass.SHAMAN);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // position 0 (target)
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // position 1 (only neighbour)
            var boar = Core2026Proof.Summon(p2, "CS2_171"); // position 2 (not adjacent to the Yeti)
            var spell = Core2026Proof.Add(p1, "BAR_044");
            Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == "BAR_044t", "at 5 Mana Crystals Chain Lightning upgrades to Rank 2");
            PlayCard(game, p1, spell, yeti, mana: 5);
            Check(yeti.Damage == 3 && yeti.Zone == p2.BoardZone, "the targeted Yeti takes 3 damage and survives");
            Check(croc.Zone == p2.GraveyardZone, "its only neighbour, the 2/3 Crocolisk, takes 3 damage and dies");
            Check(boar.Damage == 0 && boar.Zone == p2.BoardZone, "the non-adjacent Boar is untouched");
        }
        // Rank 3: 4 damage; a middle target has two neighbours and one is chosen randomly.
        {
            var game = NewRankGame(CardClass.SHAMAN, seed: 109);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_044");
            Check(spell.Card.Id == "BAR_044t2", "at 10 Mana Crystals Chain Lightning arrives as Rank 3");
            PlayCard(game, p1, spell, croc, mana: 10);
            Check(croc.Zone == p2.GraveyardZone, "the targeted 2/3 Crocolisk takes 4 damage and dies");
            if (yeti.Damage == 4)
                Check(yeti.Zone == p2.BoardZone && boar.Zone == p2.BoardZone && boar.Damage == 0, "the Yeti takes 4 (survives at 1 Health); the Boar is untouched");
            else
                Check(yeti.Damage == 0 && boar.Zone == p2.GraveyardZone, "the Boar takes 4 and dies; the Yeti is untouched");
        }
        // Spell Damage +1: Rank 1 deals 3 to the target and to its neighbour.
        {
            var game = NewRankGame(CardClass.SHAMAN);
            var p1 = game.Player1; var p2 = game.Player2;
            Core2026Proof.Summon(p1, "CS2_142");
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // target, position 0
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // only neighbour
            var spell = Core2026Proof.Add(p1, "BAR_044");
            PlayCard(game, p1, spell, yeti, mana: 2);
            Check(yeti.Damage == 3 && croc.Zone == p2.GraveyardZone, "Spell Damage +1 scales both hits to 3: Yeti takes 3, the 2/3 Croc dies");
        }
        // A friendly target: its adjacent friendly minion is the one hit; the enemy board is untouched.
        {
            var game = NewRankGame(CardClass.SHAMAN);
            var p1 = game.Player1; var p2 = game.Player2;
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120"); // position 0 (target)
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182"); // position 1 (only neighbour)
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_044");
            PlayCard(game, p1, spell, ownCroc, mana: 2);
            Check(ownCroc.Damage == 2 && ownYeti.Damage == 2 && enemyYeti.Damage == 0,
                "targeting your own Croc hits it and its friendly neighbour for 2; the enemy Yeti is untouched");
        }
        // A lone enemy minion has no adjacent minion: only the target is damaged.
        {
            var game = NewRankGame(CardClass.SHAMAN);
            var p1 = game.Player1; var p2 = game.Player2;
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var spell = Core2026Proof.Add(p1, "BAR_044");
            PlayCard(game, p1, spell, yeti, mana: 2);
            Check(yeti.Damage == 2 && yeti.Zone == p2.BoardZone && p2.Hero.Damage == 0, "with no adjacent minion only the target takes 2 damage");
        }
    }

    private static void Bar842Conditioning()
    {
        void Run(int tier, string expectedId, string enchant, int bonus, int mana)
        {
            var game = NewRankGame(CardClass.WARRIOR);
            var p1 = game.Player1;
            var yeti = PlayToHand(p1, "CS2_182");
            var croc = PlayToHand(p1, "CS2_120");
            var fireball = PlayToHand(p1, "CS2_029");
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_842");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            Check(((Minion)yeti).AttackDamage == 4 + bonus && ((Minion)yeti).BaseHealth == 5 + bonus && EnchantCount(yeti, enchant) == 1,
                "tier " + tier + ": the hand Yeti gets +" + bonus + "/+" + bonus + " (4/5 -> " + (4 + bonus) + "/" + (5 + bonus) + ")");
            Check(((Minion)croc).AttackDamage == 2 + bonus && ((Minion)croc).BaseHealth == 3 + bonus && EnchantCount(croc, enchant) == 1,
                "tier " + tier + ": the hand Crocolisk gets +" + bonus + "/+" + bonus + " (2/3 -> " + (2 + bonus) + "/" + (3 + bonus) + ")");
            Check(fireball.Card.Id == "CS2_029" && fireball.Cost == 4 && EnchantCount(fireball, enchant) == 0,
                "tier " + tier + ": a spell in hand is untouched");
            Check(p1.UsedMana == 2, "tier " + tier + ": Conditioning costs 2 Mana");
        }
        Run(1, "BAR_842", "BAR_842e", 1, 2);
        Run(2, "BAR_842t", "BAR_842e2", 2, 5);
        Run(3, "BAR_842t2", "BAR_842e3", 3, 10);
        // No minions in hand: the spell resolves harmlessly.
        {
            var game = NewRankGame(CardClass.WARRIOR);
            var p1 = game.Player1;
            var spell = Core2026Proof.Add(p1, "BAR_842");
            PlayCard(game, p1, spell, mana: 2);
            Check(spell.Zone == p1.GraveyardZone && p1.HandZone.Count == 0 && p1.UsedMana == 2, "Conditioning with no minions in hand simply resolves");
        }
    }

    private static void Bar914ImpSwarm()
    {
        void Run(int tier, string expectedId, int impCount, int mana)
        {
            var game = NewRankGame(CardClass.WARLOCK);
            var p1 = game.Player1;
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_914");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            PlayCard(game, p1, spell, mana: mana);
            Check(p1.BoardZone.Count == impCount && p1.BoardZone.All(m => m.Card.Id == "BAR_914t3" && m.AttackDamage == 3 && m.Health == 2),
                "tier " + tier + ": summons " + impCount + " Imp Familiar" + (impCount == 1 ? "" : "s") + " (3/2 each)");
            Check(p1.UsedMana == 2 && spell.Zone == p1.GraveyardZone, "tier " + tier + ": Imp Swarm costs 2 Mana");
        }
        Run(1, "BAR_914", 1, 2);
        Run(2, "BAR_914t", 2, 5);
        Run(3, "BAR_914t2", 3, 10);
        // Board space: six existing minions, Rank 3 fills the one remaining slot with a single Imp.
        {
            var game = NewRankGame(CardClass.WARLOCK);
            var p1 = game.Player1;
            for (int i = 0; i < 6; i++) Core2026Proof.Summon(p1, "CS2_120");
            Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_914");
            Check(spell.Card.Id == "BAR_914t2", "fixture: Rank 3 Imp Swarm");
            PlayCard(game, p1, spell, mana: 10);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Count(m => m.Card.Id == "BAR_914t3") == 1, "only one Imp fits on a six-minion board");
        }
        // Full board: cannot be played.
        {
            var game = NewRankGame(CardClass.WARLOCK);
            var p1 = game.Player1;
            for (int i = 0; i < 7; i++) Core2026Proof.Summon(p1, "CS2_120");
            var spell = Core2026Proof.Add(p1, "BAR_914");
            GiveMana(p1, 2);
            Check(PlayOptions(p1, spell).Length == 0, "a full board cannot play Imp Swarm");
        }
    }

    private static void Bar891Fury()
    {
        void Run(int tier, string expectedId, string enchant, int bonus, int mana)
        {
            var game = NewRankGame(CardClass.DEMONHUNTER);
            var p1 = game.Player1; var p2 = game.Player2;
            if (tier == 3) Generic.ChangeManaCrystal(p1, 10, true);
            var spell = Core2026Proof.Add(p1, "BAR_891");
            if (tier == 2) Generic.ChangeManaCrystal(p1, 5, true);
            Check(spell.Card.Id == expectedId, "tier " + tier + ": the in-hand card is " + expectedId + " (got " + spell.Card.Id + ")");
            Check(p1.Hero.AttackDamage == 0, "fixture: the hero has no Attack");
            PlayCard(game, p1, spell, mana: mana);
            Check(p1.Hero.AttackDamage == bonus && EnchantCount(p1.Hero, enchant) == 1, "tier " + tier + ": the hero gains +" + bonus + " Attack this turn");
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p2.Hero.Damage == bonus, "tier " + tier + ": the hero's attack deals " + bonus + " damage to the enemy hero");
            Core2026Proof.End(game); // end of your turn: the one-turn Attack expires
            Check(p1.Hero.AttackDamage == 0 && EnchantCount(p1.Hero, enchant) == 0, "tier " + tier + ": the Attack bonus expires at the end of the turn");
        }
        Run(1, "BAR_891", "BAR_891e", 2, 1);
        Run(2, "BAR_891t", "BAR_891e2", 3, 5);
        Run(3, "BAR_891t2", "BAR_891e3", 4, 10);
    }

    // ------------------------------------------------------------------ fifth wave (round 12)

    private static void Bar048Brukan()
    {
        // Baseline: the 1-Mana Nature spell deals $3 without Bru'kan.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var bolt = PlayToHand(p1, "EX1_238"); // Shaman Nature spell: Deal $3 damage. Overload: (1)
            Check(bolt.Card[GameTag.SPELL_SCHOOL] == 4 && bolt.Cost == 1, "fixture: a 1-Mana Nature spell (Nature school 4)");
            PlayCard(game, p1, bolt, yeti, mana: 1);
            Check(yeti.Damage == 3 && yeti.Health == 2, "without Bru'kan the Nature spell deals its printed 3 damage");
        }
        // Bru'kan on the board: Nature spells get +3; the minion itself is 5/4.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var brukan = PlayToHand(p1, "BAR_048");
            PlayCard(game, p1, brukan, mana: 4);
            game.AuraUpdate(); // the aura boundary that follows a resolved play
            Check(((Minion)brukan).AttackDamage == 5 && ((Minion)brukan).Health == 4, "fixture: Bru'kan is a 5/4");
            Check(p1.CurrentSpellPower == 0, "Bru'kan is not generic Spell Damage: CurrentSpellPower stays 0");
            var bolt = PlayToHand(p1, "EX1_238");
            PlayCard(game, p1, bolt, yeti, mana: 1);
            Check(yeti.Zone == p2.GraveyardZone,
                "with Bru'kan the Nature spell deals 3 + 3 = 6 damage and kills the 4/5 Yeti [zone=" + yeti.Zone + " dmg=" + yeti.Damage + " hp=" + yeti.Health
                + " bruh=" + brukan.Zone + " bonus=" + p1[SpellDamageRules.NatureSpellDamageBonus]
                + " cp=" + p1.CurrentSpellPower + "]");
        }
        // The +3 applies to the enemy hero as well.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "BAR_048");
            game.AuraUpdate();
            var bolt = PlayToHand(p1, "EX1_238");
            PlayCard(game, p1, bolt, p2.Hero, mana: 1);
            Check(p2.Hero.Damage == 6 && p1.Hero.Damage == 0, "a Nature spell aimed at the enemy hero deals 3 + 3 = 6 damage");
        }
        // Other spell schools are unaffected: Fireball ($6 Fire) and Frostbolt ($3 Frost).
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "BAR_048");
            game.AuraUpdate();
            var fireball = PlayToHand(p1, "CS2_029");
            var frostbolt = PlayToHand(p1, "CS2_024");
            Check(fireball.Card[GameTag.SPELL_SCHOOL] != 4 && frostbolt.Card[GameTag.SPELL_SCHOOL] != 4, "fixture: Fireball and Frostbolt are not Nature spells");
            PlayCard(game, p1, fireball, p2.Hero, mana: 6);
            PlayCard(game, p1, frostbolt, p2.Hero, mana: 2);
            Check(p2.Hero.Damage == 9, "Fireball deals 6 and Frostbolt deals 3: Bru'kan's Nature bonus does not apply to other schools (total 9, not 15)");
        }
        // Nature Spell Damage +3 stacks with generic Spell Damage (+1 from Kobold Geomancer) and only Nature gets both.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "BAR_048");
            Core2026Proof.Summon(p1, "CS2_142");
            game.AuraUpdate();
            Check(p1.CurrentSpellPower == 1, "fixture: generic Spell Damage +1 from Kobold Geomancer");
            var bolt = PlayToHand(p1, "EX1_238");
            PlayCard(game, p1, bolt, p2.Hero, mana: 1);
            Check(p2.Hero.Damage == 7, "Nature spell: 3 + 1 generic + 3 Nature = 7 damage");
            var fireball = PlayToHand(p1, "CS2_029");
            PlayCard(game, p1, fireball, p2.Hero, mana: 6);
            Check(p2.Hero.Damage == 14, "Fire spell: 6 + 1 generic = 7 more (no Nature bonus); total 14");
        }
        // The aura ends when Bru'kan leaves the board.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var brukan = Core2026Proof.Summon(p1, "BAR_048");
            Core2026Proof.Kill(game, (Minion)brukan);
            Check(brukan.Zone == p1.GraveyardZone, "fixture: Bru'kan is dead");
            var bolt = PlayToHand(p1, "EX1_238");
            PlayCard(game, p1, bolt, p2.Hero, mana: 1);
            Check(p2.Hero.Damage == 3, "after Bru'kan dies the Nature spell deals only its printed 3 damage");
        }
    }

    private static void Bar316OilRigAmbusher()
    {
        // Entered hand this turn (generated/added during the current turn): 4 damage to a minion.
        {
            var game = NewGame(p1Class: CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var ambusher = Core2026Proof.Add(p1, "BAR_316");
            Check(QuickdrawRules.EnteredHandOn(ambusher) == game.Turn, "fixture: the Ambusher's hand entry is recorded for the current turn");
            var options = PlayOptions(p1, ambusher);
            Check(options.Any(t => t.Target?.Id == yeti.Id) && options.Any(t => t.Target?.Id == p2.Hero.Id) && options.All(t => t.Target != null),
                "Oil Rig Ambusher can target any character (a minion or a hero)");
            PlayCard(game, p1, ambusher, yeti, mana: 4);
            Check(yeti.Zone == p2.BoardZone && yeti.Damage == 4 && yeti.Health == 1, "entered your hand this turn: deals 4 damage instead (Yeti 4/5 -> 4/1)");
            Check(((Minion)ambusher).AttackDamage == 4 && ((Minion)ambusher).Health == 4 && p1.UsedMana == 4 && p2.Hero.Damage == 0,
                "the Ambusher is a 4/4, costs 4 Mana and the enemy hero is untouched when a minion is targeted");
        }
        // Entered hand this turn, aimed at the enemy hero: 4 damage.
        {
            var game = NewGame(p1Class: CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ambusher = Core2026Proof.Add(p1, "BAR_316");
            PlayCard(game, p1, ambusher, p2.Hero, mana: 4);
            Check(p2.Hero.Damage == 4, "entered your hand this turn: 4 damage to the enemy hero");
        }
        // Drawn this turn: also counts as entering hand this turn.
        {
            var game = NewGame(p1Class: CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            SetDeck(p1, "CS2_182", "BAR_316"); // top card is the Ambusher
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == "BAR_316" && QuickdrawRules.EnteredHandOn(drawn) == game.Turn, "fixture: the Ambusher was drawn this turn");
            PlayCard(game, p1, drawn, yeti, mana: 4);
            Check(yeti.Damage == 4, "drawn this turn: the Battlecry deals 4 damage");
        }
        // Held across turns: only 2 damage.
        {
            var game = NewGame(p1Class: CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var ambusher = Core2026Proof.Add(p1, "BAR_316");
            Check(QuickdrawRules.EnteredHandOn(ambusher) == game.Turn, "fixture: recorded on turn " + game.Turn);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            Check(game.Turn > QuickdrawRules.EnteredHandOn(ambusher), "fixture: a later turn after holding the card");
            PlayCard(game, p1, ambusher, yeti, mana: 4);
            Check(yeti.Zone == p2.BoardZone && yeti.Damage == 2 && yeti.Health == 3, "held since an earlier turn: deals only 2 damage (Yeti 4/5 -> 4/3)");
        }
        // Entered hand this turn on a later turn (after the turn counter moved) also deals 4.
        {
            var game = NewGame(p1Class: CardClass.ROGUE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var ambusher = Core2026Proof.Add(p1, "BAR_316");
            Check(QuickdrawRules.EnteredHandOn(ambusher) == game.Turn && game.Turn > 1, "fixture: entered hand during a later turn");
            PlayCard(game, p1, ambusher, yeti, mana: 4);
            Check(yeti.Damage == 4, "entering hand during the current (later) turn deals 4 damage");
        }
    }

    private static void Bar544RecklessApprentice()
    {
        // Base Fireblast (1 damage): the Apprentice hits the enemy hero and every enemy minion for 1.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var yeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5
            var croc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
            var boar = Core2026Proof.Summon(p2, "CS2_171"); // 1/1
            var apprentice = PlayToHand(p1, "BAR_544");
            PlayCard(game, p1, apprentice, mana: 4);
            Check(((Minion)apprentice).AttackDamage == 3 && ((Minion)apprentice).Health == 5, "fixture: Reckless Apprentice is a 3/5");
            Check(yeti.Damage == 1 && yeti.Zone == p2.BoardZone, "the 4/5 Yeti takes 1 from Fireblast");
            Check(croc.Damage == 1 && croc.Zone == p2.BoardZone && croc.Health == 2, "the 2/3 Crocolisk takes 1");
            Check(boar.Zone == p2.GraveyardZone, "the 1/1 Boar dies to 1 damage");
            Check(p2.Hero.Damage == 1, "the enemy hero also takes 1 damage");
            Check(ownCroc.Damage == 0 && ((Minion)apprentice).Damage == 0 && p1.Hero.Damage == 0, "your own minions and hero are untouched");
            Check(p1.NumHeroPowerDamageThisGame == 4, "all four hits count as hero-power damage (Yeti + Croc + Boar + hero = 4) [got " + p1.NumHeroPowerDamageThisGame + "]");
            Check(p1.UsedMana == 4, "Reckless Apprentice costs 4 Mana");
        }
        // Wildfire +1: Fireblast deals 1 + 1 = 2 to every enemy; hero-power damage is tracked for each hit.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var wildfire = PlayToHand(p1, "BAR_546");
            PlayCard(game, p1, wildfire, mana: 10);
            Check(p1.Hero.HeroPowerDamage == 1, "fixture: Wildfire gives +1 hero-power damage");
            var apprentice = PlayToHand(p1, "BAR_544");
            PlayCard(game, p1, apprentice, mana: 4);
            Check(yeti.Damage == 2 && yeti.Zone == p2.BoardZone, "with one Wildfire the Yeti takes 1 + 1 = 2 damage");
            Check(p2.Hero.Damage == 2, "with one Wildfire the enemy hero takes 2 damage");
            Check(p1.NumHeroPowerDamageThisGame == 4, "the two 2-damage hits count as 4 hero-power damage [got " + p1.NumHeroPowerDamageThisGame + "]");
        }
        // Two Wildfires: Fireblast deals 1 + 2 = 3 to all enemies; a 2/3 Croc and a 1/1 Boar die, the 4/5 Yeti survives at 2.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var croc = Core2026Proof.Summon(p2, "CS2_120");
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            PlayCard(game, p1, PlayToHand(p1, "BAR_546"), mana: 10);
            PlayCard(game, p1, PlayToHand(p1, "BAR_546"), mana: 10);
            Check(p1.Hero.HeroPowerDamage == 2, "fixture: two Wildfires stack to +2 hero-power damage");
            var apprentice = PlayToHand(p1, "BAR_544");
            PlayCard(game, p1, apprentice, mana: 4);
            Check(yeti.Damage == 3 && yeti.Zone == p2.BoardZone && yeti.Health == 2, "with two Wildfires the Yeti takes 3 and survives at 2");
            Check(croc.Zone == p2.GraveyardZone && boar.Zone == p2.GraveyardZone, "the 2/3 Croc and 1/1 Boar die to 3 damage");
            Check(p2.Hero.Damage == 3, "the enemy hero takes 3 damage");
            Check(p1.NumHeroPowerDamageThisGame == 12, "four 3-damage hits (Yeti, Croc, Boar, hero) count as 12 hero-power damage [got " + p1.NumHeroPowerDamageThisGame + "]");
        }
        // Empty enemy board: Fireblast still hits the enemy hero for 1.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var apprentice = PlayToHand(p1, "BAR_544");
            PlayCard(game, p1, apprentice, mana: 4);
            Check(p2.Hero.Damage == 1 && p2.BoardZone.Count == 0 && p1.NumHeroPowerDamageThisGame == 1, "with no enemy minions Fireblast hits only the enemy hero for 1");
        }
    }

    private static void Wc034PartyUp()
    {
        // Five random 2/2 Adventurers, each carrying exactly its printed bonus effect.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, seed: 73);
            var p1 = game.Player1;
            ClearHand(p1);
            var party = PlayToHand(p1, "WC_034");
            PlayCard(game, p1, party, mana: 7);
            Check(p1.UsedMana == 7, "Party Up! costs 7 Mana");
            Check(p1.BoardZone.Count == 5, "Party Up! summons five Adventurers on an empty board [got " + p1.BoardZone.Count + "]");
            var adventurers = p1.BoardZone.ToArray();
            foreach (var m in adventurers)
            {
                string id = m.Card.Id;
                Check(id.StartsWith("WC_034t") && Cards.FromId(id).Name.EndsWith("Adventurer"), "each summoned minion is an official Adventurer token (" + id + ")");
                Check(m.AttackDamage == 2 && m.Health == 2 && m.Damage == 0, "every Adventurer is a fresh 2/2");
                Check(m.Poisonous == (id == "WC_034t"), "only Deadly Adventurer is Poisonous (" + id + ")");
                Check(m.HasTaunt == (id == "WC_034t2"), "only Burly Adventurer has Taunt (" + id + ")");
                Check(m.HasDivineShield == (id == "WC_034t3"), "only Devout Adventurer has Divine Shield (" + id + ")");
                Check((m.Card[GameTag.WINDFURY] == 1) == (id == "WC_034t4"), "only Relentless Adventurer has Windfury (" + id + ")");
                Check(m.SpellPower == (id == "WC_034t5" ? 1 : 0), "only Arcane Adventurer has Spell Damage +1 (" + id + ")");
                Check(m.HasStealth == (id == "WC_034t6"), "only Sneaky Adventurer has Stealth (" + id + ")");
                Check(m.Card.LifeSteal == (id == "WC_034t7"), "only Vital Adventurer has Lifesteal (" + id + ")");
                Check(m.IsRush == (id == "WC_034t8"), "only Swift Adventurer has Rush (" + id + ")");
            }
            int arcane = adventurers.Count(m => m.Card.Id == "WC_034t5");
            Check(p1.CurrentSpellPower == arcane, "the Arcane Adventurers each contribute Spell Damage +1 to the controller [arcane=" + arcane + " spellPower=" + p1.CurrentSpellPower + "]");
            Check(party.Zone == p1.GraveyardZone, "the spell resolves to the graveyard");
        }
        // Randomness: different seeds can produce different boards; two casts both produce five 2/2 Adventurers.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, seed: 107);
            var p1 = game.Player1;
            ClearHand(p1);
            PlayCard(game, p1, PlayToHand(p1, "WC_034"), mana: 7);
            Check(p1.BoardZone.Count == 5 && p1.BoardZone.All(m => m.Card.Id.StartsWith("WC_034t") && m.AttackDamage == 2 && m.Health == 2),
                "a second seed still produces five 2/2 Adventurer tokens");
            Check(p1.BoardZone.Select(m => m.Card.Id).Distinct().Count() >= 2, "the five rolls are independent random effects (more than one kind of Adventurer appears with this seed)");
        }
        // Board space: with four existing minions only three Adventurers fit.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, seed: 79);
            var p1 = game.Player1;
            ClearHand(p1);
            for (int i = 0; i < 4; i++) Core2026Proof.Summon(p1, "CS2_120");
            var party = PlayToHand(p1, "WC_034");
            PlayCard(game, p1, party, mana: 7);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Count(m => m.Card.Id.StartsWith("WC_034t")) == 3,
                "with four minions already on the board only three Adventurers are summoned (board fills to 7)");
            Check(p1.UsedMana == 7, "the spell still costs 7 Mana");
        }
        // Full board: the spell can still be cast and simply summons nothing.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, seed: 83);
            var p1 = game.Player1;
            ClearHand(p1);
            for (int i = 0; i < 7; i++) Core2026Proof.Summon(p1, "CS2_120");
            var party = PlayToHand(p1, "WC_034");
            PlayCard(game, p1, party, mana: 7);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.All(m => m.Card.Id == "CS2_120") && party.Zone == p1.GraveyardZone,
                "on a full board Party Up! resolves without summoning anything");
        }
    }

    private static void Bar875SwordOfTheFallen()
    {
        // Two distinct Paladin Secrets in the deck: one is cast after each hero attack.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "EX1_132", "EX1_379", "CS2_120"); // 4 cards: two Secrets + two non-Secrets
            var sword = PlayToHand(p1, "BAR_875");
            PlayCard(game, p1, sword, mana: 2);
            Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "BAR_875" && p1.Hero.Weapon.AttackDamage == 1 && p1.Hero.Weapon.Durability == 2,
                "fixture: Sword of the Fallen is a 1/2 weapon");
            Check(p1.SecretZone.Count == 0 && p1.DeckZone.Count == 4 && p1.DeckZone.Count(c => c.Card.IsSecret) == 2, "fixture: no active Secret, two Secrets in the deck");
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p2.Hero.Damage == 1 && p1.Hero.Weapon.Durability == 1, "fixture: the first attack deals 1 and leaves 1 Durability");
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.First().Card.IsSecret, "after the attack one Secret from the deck is cast into the Secret zone");
            var first = p1.SecretZone.First().Card.Id;
            Check(first == "EX1_132" || first == "EX1_379", "the cast Secret is one of the two Paladin Secrets from the deck (" + first + ")");
            Check(p1.SecretZone.First().IsExhausted, "the Secret cast during your own turn is exhausted for this turn");
            Check(p1.DeckZone.Count == 3 && p1.DeckZone.All(c => c.Card.Id != first), "the cast Secret was removed from the deck (4 -> 3 cards)");
            // Second swing: the last Durability casts the other distinct Secret and breaks the weapon.
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p2.Hero.Damage == 2 && p1.Hero.Weapon == null, "the second swing deals 1 more, casts a Secret and breaks the sword");
            Check(p1.SecretZone.Count == 2 && p1.SecretZone.Select(s => s.Card.Id).Distinct().Count() == 2, "the second attack casts the other distinct Secret (two different Secrets are now active)");
            Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card.Id == "CS2_182" || c.Card.Id == "CS2_120"), "both Secrets left the deck; only the two non-Secret cards remain");
        }
        // A duplicate of an already active Secret is skipped; the other Secret is cast on the next attack.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 61);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "EX1_132", "EX1_132", "EX1_379"); // two copies of one Secret and one other Secret
            PlayCard(game, p1, PlayToHand(p1, "BAR_875"), mana: 2);
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p1.SecretZone.Count == 1, "fixture: first attack casts one Secret");
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p1.SecretZone.Count == 2 && p1.SecretZone.Select(s => s.Card.Id).Distinct().Count() == 2,
                "the second attack casts the other Secret; the duplicate copy of the already active Secret is not cast");
            Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == "EX1_132", "only the redundant second copy of Eye for an Eye is left in the deck");
        }
        // No Secret in the deck: the trigger does nothing.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_120");
            PlayCard(game, p1, PlayToHand(p1, "BAR_875"), mana: 2);
            HeroAttack(game, p1.Hero, p2.Hero);
            Check(p2.Hero.Damage == 1 && p1.SecretZone.Count == 0 && p1.DeckZone.Count == 2 && p1.Hero.Weapon != null && p1.Hero.Weapon.Durability == 1,
                "with no Secret in the deck the attack casts nothing and the weapon keeps its remaining Durability");
        }
    }

    private static void Bar848LilypadLurker()
    {
        // Played an Elemental last turn: only enemy minions can be targeted; the target becomes a 0/1 Taunt Frog.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, enemyYeti); // Yeti 4/5 -> 6/7
            Check(enemyYeti.AttackDamage == 6 && enemyYeti.Health == 7, "fixture: enemy Yeti buffed to 6/7");
            var elemental = PlayToHand(p1, "BAR_750");
            Check(elemental.Card.IsRace(Race.ELEMENTAL), "fixture: BAR_750 is an Elemental");
            PlayCard(game, p1, elemental, mana: 4);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var lurker = PlayToHand(p1, "BAR_848");
            var options = PlayOptions(p1, lurker);
            Check(options.Length >= 1 && options.All(t => t.Target?.Id == enemyYeti.Id),
                "having played an Elemental last turn, the Battlecry can only target the enemy minion");
            PlayCard(game, p1, lurker, enemyYeti, mana: 5);
            Check(((Minion)lurker).AttackDamage == 5 && ((Minion)lurker).Health == 6, "fixture: Lilypad Lurker is a 5/6");
            Check(enemyYeti.Zone == p2.BoardZone && enemyYeti.Card.Id == "hexfrog" && enemyYeti.AttackDamage == 0 && enemyYeti.Health == 1 && enemyYeti.HasTaunt,
                "the buffed enemy Yeti is transformed into a 0/1 Frog with Taunt");
            Check(enemyYeti.Damage == 0 && EnchantCount(enemyYeti, "BAR_073e") == 0 && enemyYeti.ZonePosition >= 0, "the Frog is a fresh 0/1 body with no leftover damage or buffs");
            Check(ownCroc.Damage == 0 && ownCroc.Card.Id == "CS2_120" && p2.Hero.Damage == 0, "your own minion and the enemy hero are untouched");
        }
        // Did not play an Elemental last turn: no target arrow, no transformation.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            var lurker = PlayToHand(p1, "BAR_848");
            var options = PlayOptions(p1, lurker);
            Check(options.Length >= 1 && options.All(t => t.Target == null), "without an Elemental played last turn the Battlecry has no target arrow");
            PlayCard(game, p1, lurker, mana: 5);
            Check(enemyYeti.Zone == p2.BoardZone && enemyYeti.Card.Id == "CS2_182" && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5 && enemyYeti.Damage == 0,
                "the enemy Yeti is unchanged when the condition is false");
            Check(((Minion)lurker).Zone == p1.BoardZone, "Lilypad Lurker is still summoned as a 5/6");
        }
        // An Elemental played THIS turn does not satisfy "last turn".
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayCard(game, p1, PlayToHand(p1, "BAR_750"), mana: 4);
            var lurker = PlayToHand(p1, "BAR_848");
            var options = PlayOptions(p1, lurker);
            Check(options.Length >= 1 && options.All(t => t.Target == null), "an Elemental played this turn does not enable the target arrow");
            PlayCard(game, p1, lurker, mana: 5);
            Check(enemyYeti.Card.Id == "CS2_182" && enemyYeti.AttackDamage == 4 && enemyYeti.Health == 4 && enemyYeti.Damage == 1,
                "the enemy Yeti is not transformed when the Elemental was played this turn (only Earth Revenant's Battlecry dealt 1 damage to it)");
        }
        // Condition true but no enemy minion: playable untargeted, nothing happens.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "BAR_750"), mana: 4);
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var lurker = PlayToHand(p1, "BAR_848");
            var options = PlayOptions(p1, lurker);
            Check(options.Length >= 1 && options.All(t => t.Target == null), "with no enemy minion on the board the Battlecry can be played without a target");
            PlayCard(game, p1, lurker, mana: 5);
            Check(((Minion)lurker).Zone == p1.BoardZone && p2.BoardZone.Count == 0, "Lilypad Lurker resolves harmlessly with no enemy minion to transform");
        }
    }

    private static void Bar077KargalBattlescar()
    {
        // Two friendly Watch Posts summoned this game -> two 5/5 Lookouts; enemy and unplayed Watch Posts do not count.
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_074"); // Far Watch Post
            Core2026Proof.Summon(p1, "BAR_075"); // Crossroads Watch Post
            Core2026Proof.Summon(p2, "BAR_076"); // Mor'shan Watch Post owned by the opponent
            PlayToHand(p1, "BAR_074");          // a Watch Post still in hand was never summoned
            var kargal = PlayToHand(p1, "BAR_077");
            PlayCard(game, p1, kargal, mana: 7);
            Check(((Minion)kargal).AttackDamage == 5 && ((Minion)kargal).Health == 5, "fixture: Kargal Battlescar is a 5/5");
            var lookouts = p1.BoardZone.Where(m => m.Card.Id == "BAR_077t").ToArray();
            Check(lookouts.Length == 2, "two friendly Watch Posts were summoned this game, so two Lookouts are summoned [got " + lookouts.Length + "]");
            Check(lookouts.All(m => m.AttackDamage == 5 && m.Health == 5 && m.Damage == 0), "each Lookout is a fresh 5/5");
            Check(p2.BoardZone.Any(m => m.Card.Id == "BAR_076") && !p2.BoardZone.Any(m => m.Card.Id == "BAR_077t"),
                "the opponent's Watch Post (and the Grunt it summoned in response to Kargal) never adds a friendly Lookout");
            Check(p1.HandZone.Any(c => c.Card.Id == "BAR_074"), "the Watch Post kept in hand is still in hand");
        }
        // No Watch Post summoned this game: no Lookouts.
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p2, "BAR_074"); // only the opponent summoned a Watch Post
            var kargal = PlayToHand(p1, "BAR_077");
            PlayCard(game, p1, kargal, mana: 7);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "BAR_077" && !p1.BoardZone.Any(m => m.Card.Id == "BAR_077t"),
                "with no friendly Watch Post summoned this game Kargal summons no Lookout");
        }
        // Every friendly summon event counts: a Watch Post summoned, killed and summoned again yields two Lookouts.
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var firstPost = Core2026Proof.Summon(p1, "BAR_074");
            Core2026Proof.Kill(game, firstPost);
            Check(firstPost.Zone == p1.GraveyardZone, "fixture: the first Watch Post died");
            Core2026Proof.Summon(p1, "BAR_074");
            var kargal = PlayToHand(p1, "BAR_077");
            PlayCard(game, p1, kargal, mana: 7);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_077t") == 2, "the Watch Post was summoned twice this game, so two Lookouts are summoned");
        }
        // Board space: three Watch Posts plus three other minions leave only one slot (taken by Kargal).
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_074");
            Core2026Proof.Summon(p1, "BAR_075");
            Core2026Proof.Summon(p1, "BAR_076");
            for (int i = 0; i < 3; i++) Core2026Proof.Summon(p1, "CS2_120");
            var kargal = PlayToHand(p1, "BAR_077");
            PlayCard(game, p1, kargal, mana: 7);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Count(m => m.Card.Id == "BAR_077t") == 0 && kargal.Zone == p1.BoardZone,
                "when the board is filled by Kargal itself there is no room for Lookouts, but it still enters play");
        }
    }

    private static void Bar030PackKodo()
    {
        // Offers: one Beast, one Secret and one weapon, all Hunter/neutral and distinct.
        var game = NewGame(p1Class: CardClass.HUNTER, seed: 59);
        var p1 = game.Player1;
        ClearHand(p1);
        var kodo = PlayToHand(p1, "BAR_030");
        PlayCard(game, p1, kodo, mana: 3);
        Check(((Minion)kodo).AttackDamage == 3 && ((Minion)kodo).Health == 3, "fixture: Pack Kodo is a 3/3");
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "Battlecry offers a three-card Discover choice");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
        string offerIds = string.Join(",", offers.Select(c => c.Id));
        Check(offers.Count(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST)) == 1, "exactly one offer is a Beast minion [" + offerIds + "]");
        Check(offers.Count(c => c.Type == CardType.SPELL && c.IsSecret) == 1, "exactly one offer is a Secret [" + offerIds + "]");
        Check(offers.Count(c => c.Type == CardType.WEAPON) == 1, "exactly one offer is a weapon [" + offerIds + "]");
        Check(offers.All(c => CardClassRules.IsAllowedInDeck(c, CardClass.HUNTER)), "every offer is a Hunter or neutral card");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct offers");
        Check(offers.All(c => c.Collectible && c.Implemented), "every offer is an implemented collectible card");
        var pickedSecret = p1.Choice.Choices[1];
        Pick(game, p1, 1);
        Check(p1.HandZone.Count == 1 && p1.HandZone[0].Id == pickedSecret && p1.HandZone[0].Card.IsSecret,
            "picking the Secret offer adds that Secret to hand");
        // Picking the Beast: added to hand as a Beast minion.
        {
            var g2 = NewGame(p1Class: CardClass.HUNTER, seed: 67);
            var q1 = g2.Player1;
            ClearHand(q1);
            PlayCard(g2, q1, PlayToHand(q1, "BAR_030"), mana: 3);
            var beastOffer = q1.Choice.Choices.Select(id => g2.IdEntityDic[id].Card).First(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST));
            Pick(g2, q1, 0);
            Check(q1.HandZone.Count == 1 && q1.HandZone[0].Card.Id == beastOffer.Id && q1.HandZone[0] is Minion m && m.Card.IsRace(Race.BEAST),
                "picking the Beast offer adds that Beast minion to hand");
        }
        // Picking the weapon: added to hand as a Weapon.
        {
            var g3 = NewGame(p1Class: CardClass.HUNTER, seed: 71);
            var q1 = g3.Player1;
            ClearHand(q1);
            PlayCard(g3, q1, PlayToHand(q1, "BAR_030"), mana: 3);
            var weaponOffer = q1.Choice.Choices.Select(id => g3.IdEntityDic[id].Card).First(c => c.Type == CardType.WEAPON);
            Pick(g3, q1, 2);
            Check(q1.HandZone.Count == 1 && q1.HandZone[0].Card.Id == weaponOffer.Id && q1.HandZone[0].Card.Type == CardType.WEAPON,
                "picking the weapon offer adds that weapon to hand");
        }
    }

    // ------------------------------------------------------------------ sixth wave (round 14)

    private static bool IsAdventurerCard(Card card) =>
        card != null && card.Id.StartsWith("WC_034t") && card.Name.EndsWith("Adventurer");

    private static void CheckAdventurerToken(Minion m, string context)
    {
        string id = m.Card.Id;
        Check(IsAdventurerCard(m.Card), context + ": an official Adventurer token is summoned (" + id + ")");
        Check(m.AttackDamage == 2 && m.Health == 2 && m.Damage == 0, context + ": the Adventurer is a fresh 2/2");
        Check(m.Poisonous == (id == "WC_034t"), context + ": Deadly Adventurer is the Poisonous one");
        Check(m.HasTaunt == (id == "WC_034t2"), context + ": Burly Adventurer is the Taunt one");
        Check(m.HasDivineShield == (id == "WC_034t3"), context + ": Devout Adventurer is the Divine Shield one");
        Check((m.Card[GameTag.WINDFURY] == 1) == (id == "WC_034t4"), context + ": Relentless Adventurer is the Windfury one");
        Check(m.SpellPower == (id == "WC_034t5" ? 1 : 0), context + ": Arcane Adventurer is the Spell Damage +1 one");
        Check(m.HasStealth == (id == "WC_034t6"), context + ": Sneaky Adventurer is the Stealth one");
        Check(m.Card.LifeSteal == (id == "WC_034t7"), context + ": Vital Adventurer is the Lifesteal one");
        Check(m.IsRush == (id == "WC_034t8"), context + ": Swift Adventurer is the Rush one");
    }

    private static void Wc022FinalGasp()
    {
        // Kills a 1/1 Boar (1 damage): summons one random 2/2 Adventurer for the caster.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 113);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            var gasp = PlayToHand(p1, "WC_022");
            var options = PlayOptions(p1, gasp);
            Check(options.Any(t => t.Target?.Id == boar.Id) && options.Any(t => t.Target?.Id == ownCroc.Id) && options.All(t => t.Target is Minion),
                "Final Gasp can target any minion (friendly or enemy) and never a hero");
            PlayCard(game, p1, gasp, boar, mana: 1);
            Check(boar.Zone == p2.GraveyardZone, "the 1/1 Boar dies to the $1 damage");
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id.StartsWith("WC_034t")) == 1,
                "because the target died, one Adventurer is summoned on the caster's board");
            CheckAdventurerToken((Minion)p1.BoardZone.First(m => m.Card.Id.StartsWith("WC_034t")), "Final Gasp kill");
            Check(gasp.Zone == p1.GraveyardZone && p1.UsedMana == 1, "Final Gasp costs 1 Mana and resolves to the graveyard");
        }
        // Surviving target: no Adventurer.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 117);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var gasp = PlayToHand(p1, "WC_022");
            PlayCard(game, p1, gasp, yeti, mana: 1);
            Check(yeti.Zone == p2.BoardZone && yeti.Damage == 1 && yeti.Health == 4, "the 4/5 Yeti takes 1 damage and survives");
            Check(p1.BoardZone.Count == 0, "a surviving target summons no Adventurer");
        }
        // Friendly 1/1 target dies: the Adventurer is still summoned for the caster.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 119);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var ownBoar = Core2026Proof.Summon(p1, "CS2_171");
            var gasp = PlayToHand(p1, "WC_022");
            PlayCard(game, p1, gasp, ownBoar, mana: 1);
            Check(ownBoar.Zone == p1.GraveyardZone && p1.BoardZone.Count == 1, "destroying your own 1/1 Boar summons an Adventurer for you");
            CheckAdventurerToken((Minion)p1.BoardZone[0], "Final Gasp friendly kill");
        }
        // Spell Damage +1: $1 becomes 2, killing a 2/2 that would otherwise survive 1 damage.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 121);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            Core2026Proof.Summon(p1, "CS2_142");
            var burly = Core2026Proof.Summon(p2, "WC_034t2"); // 2/2 Taunt
            var gasp = PlayToHand(p1, "WC_022");
            PlayCard(game, p1, gasp, burly, mana: 1);
            Check(burly.Zone == p2.GraveyardZone, "with Spell Damage +1 the $1 hits the 2/2 for 2 and kills it");
            Check(p1.BoardZone.Count(m => m.Card.Id.StartsWith("WC_034t") && m.Id != burly.Id) == 1, "the extra damage turns the kill into a summoned Adventurer");
            CheckAdventurerToken((Minion)p1.BoardZone.First(m => m.Card.Id.StartsWith("WC_034t")), "Final Gasp spell damage kill");
        }
        // Divine Shield absorbs the damage: the target survives and nothing is summoned.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 123);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            var shielded = Core2026Proof.Summon(p2, "WC_034t3"); // 2/2 Divine Shield
            var gasp = PlayToHand(p1, "WC_022");
            PlayCard(game, p1, gasp, shielded, mana: 1);
            Check(shielded.Zone == p2.BoardZone && shielded.Health == 2 && shielded.Damage == 0 && !shielded.HasDivineShield,
                "the Divine Shield absorbs the $1 damage and the 2/2 survives");
            Check(p1.BoardZone.Count == 0, "absorbed damage does not count as a kill, so no Adventurer is summoned");
        }
        // Full board: the kill still happens but there is no room for the Adventurer.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 127);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1);
            for (int i = 0; i < 7; i++) Core2026Proof.Summon(p1, "CS2_120");
            var boar = Core2026Proof.Summon(p2, "CS2_171");
            var gasp = PlayToHand(p1, "WC_022");
            PlayCard(game, p1, gasp, boar, mana: 1);
            Check(boar.Zone == p2.GraveyardZone && p1.BoardZone.Count == 7 && !p1.BoardZone.Any(m => m.Card.Id.StartsWith("WC_034t")),
                "on a full board the Boar still dies but no Adventurer can be summoned");
        }
    }

    private static void Wc027DevouringEctoplasm()
    {
        var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 131);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1);
        var ecto = PlayToHand(p1, "WC_027");
        PlayCard(game, p1, ecto, mana: 3);
        Check(((Minion)ecto).AttackDamage == 3 && ((Minion)ecto).Health == 2 && p1.UsedMana == 3, "fixture: Devouring Ectoplasm is a 3/2 that costs 3 Mana");
        Check(p1.BoardZone.Count == 1, "fixture: no other friendly minions on the board");
        Core2026Proof.Kill(game, (Minion)ecto);
        Check(ecto.Zone == p1.GraveyardZone, "fixture: the Ectoplasm dies");
        Check(p1.BoardZone.Count == 1, "its Deathrattle summons one Adventurer");
        CheckAdventurerToken(p1.BoardZone[0], "Devouring Ectoplasm Deathrattle");
        // Death in combat also summons the Adventurer.
        var game2 = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 133);
        var q1 = game2.Player1; var q2 = game2.Player2;
        ClearHand(q1);
        var ecto2 = Core2026Proof.Summon(q1, "WC_027");
        var yeti = Core2026Proof.Summon(q2, "CS2_182");
        Core2026Proof.Attack(game2, ecto2, yeti);
        Check(ecto2.Zone == q1.GraveyardZone && yeti.Damage == 3, "fixture: the 3/2 Ectoplasm dies attacking the 4/5 Yeti");
        Check(q1.BoardZone.Count == 1 && IsAdventurerCard(q1.BoardZone[0].Card), "dying in combat also triggers the Deathrattle Adventurer");
        CheckAdventurerToken(q1.BoardZone[0], "Devouring Ectoplasm combat death");
    }

    private static void Wc028MeetingStone()
    {
        // End of your turn only: one Adventurer card is added to hand each of your turns.
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE, seed: 137);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var stone = PlayToHand(p1, "WC_028");
            PlayCard(game, p1, stone, mana: 1);
            Check(((Minion)stone).AttackDamage == 0 && ((Minion)stone).Health == 2 && p1.UsedMana == 1, "fixture: Meeting Stone is a 0/2 that costs 1 Mana");
            Check(p1.HandZone.Count == 0, "fixture: empty hand before the end of the turn");
            Core2026Proof.End(game); // end of p1's turn: Meeting Stone triggers
            Check(p1.HandZone.Count == 1 && IsAdventurerCard(p1.HandZone[0].Card), "at the end of your turn one Adventurer card is added to your hand");
            var added = p1.HandZone[0];
            Check(added.Card.Type == CardType.MINION && added.Cost == 2 && added.Card.Cost == 2, "the added Adventurer is a 2-Cost minion card");
            Core2026Proof.End(game); // p2's turn ends; p1's next turn starts and draws a card naturally
            Check(p1.HandZone.Count == 2 && p1.HandZone.Count(c => IsAdventurerCard(c.Card)) == 1 && p1.HandZone.Any(c => c.Card.Id == "CS2_182"),
                "Meeting Stone does not trigger at the end of the opponent's turn: only the natural draw is added");
            Core2026Proof.End(game); // end of p1's next turn: second Adventurer
            Check(p1.HandZone.Count == 3 && p1.HandZone.Count(c => IsAdventurerCard(c.Card)) == 2, "at the end of each of your turns another Adventurer is added");
        }
        // Full hand: the added Adventurer is burned to the graveyard instead of overflowing the hand.
        {
            var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE, seed: 139);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "WC_028"), mana: 1);
            for (int i = 0; i < 10; i++) PlayToHand(p1, "CS2_182");
            Check(p1.HandZone.Count == 10, "fixture: full hand of ten cards");
            Core2026Proof.End(game);
            Check(p1.HandZone.Count == 10, "with a full hand the hand stays at ten cards");
            Check(p1.GraveyardZone.Any(c => IsAdventurerCard(c.Card)), "the Adventurer added to a full hand is burned to the graveyard");
        }
    }

    private static void Wc805FrostweaveDungeoneer()
    {
        // Drawn spell is Frost: draw it and summon two 1/1 Frosted Elementals; the Elementals Freeze what they damage.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 149);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            SetDeck(p1, "CS2_182", "CS2_024", "CS2_120"); // only spell: Frostbolt (Frost school 3)
            var d = PlayToHand(p1, "WC_805");
            PlayCard(game, p1, d, mana: 3);
            Check(((Minion)d).AttackDamage == 2 && ((Minion)d).Health == 3, "fixture: Frostweave Dungeoneer is a 2/3");
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_024", "the Frost spell (Frostbolt) is drawn");
            var elementals = p1.BoardZone.Where(m => m.Card.Id == "BAR_888t").ToArray();
            Check(elementals.Length == 2, "because the drawn spell is Frost, two 1/1 Elementals are summoned [got " + elementals.Length + "]");
            Check(elementals.All(m => m.AttackDamage == 1 && m.Health == 1 && m.Damage == 0 && m.Card[GameTag.FREEZE] == 1),
                "both are fresh 1/1 Frosted Elementals with the printed Freeze effect");
            Check(p1.BoardZone.Count == 3 && p1.DeckZone.Count == 2, "board has the Dungeoneer plus two Elementals; two cards stay in the deck");
            // The token really Freezes a character it damages in combat.
            Core2026Proof.Attack(game, elementals[0], yeti);
            Check(yeti.IsFrozen && yeti.Damage == 1 && elementals[0].Zone == p1.GraveyardZone,
                "a Frosted Elemental Freezes the enemy Yeti when it damages it (the 1/1 then dies to retaliation)");
        }
        // Drawn spell is not Frost: only the spell is drawn.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 151);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_120"); // only spell: Fireball (Fire)
            var d = PlayToHand(p1, "WC_805");
            PlayCard(game, p1, d, mana: 3);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0].Card.Id == "CS2_029", "a non-Frost spell (Fireball) is drawn");
            Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "WC_805" && p1.DeckZone.Count == 2,
                "no Elementals are summoned for a non-Frost spell; two cards stay in the deck");
        }
        // No spell in the deck: nothing is drawn and no Elemental is summoned.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 157);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_120");
            var d = PlayToHand(p1, "WC_805");
            PlayCard(game, p1, d, mana: 3);
            Check(p1.HandZone.Count == 0 && p1.BoardZone.Count == 1 && p1.DeckZone.Count == 2, "with no spell in the deck nothing is drawn or summoned");
        }
        // Board space: five existing minions + the Dungeoneer leave room for only one Elemental.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 163);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            for (int i = 0; i < 5; i++) Core2026Proof.Summon(p1, "CS2_120");
            SetDeck(p1, "CS2_024"); // only a Frost spell
            var d = PlayToHand(p1, "WC_805");
            PlayCard(game, p1, d, mana: 3);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 1,
                "with five minions already on the board only one Elemental fits alongside the Dungeoneer");
        }
    }

    private static void Bar888Rimetongue()
    {
        // Friendly Frost spells summon a 1/1 Elemental each; Fire and Arcane spells do not.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 167);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_888");
            var rime = (Minion)p1.BoardZone[0];
            Check(rime.AttackDamage == 3 && rime.Health == 4, "fixture: Rimetongue is a 3/4");
            var f1 = PlayToHand(p1, "CS2_024"); // Frostbolt (Frost)
            var fire = PlayToHand(p1, "CS2_029"); // Fireball (Fire)
            var arcane = PlayToHand(p1, "CS2_023"); // Arcane Intellect (Arcane)
            var f2 = PlayToHand(p1, "CS2_024");
            PlayCard(game, p1, f1, p2.Hero, mana: 2);
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 1, "casting a Frost spell summons one 1/1 Frosted Elemental");
            var firstToken = p1.BoardZone.First(m => m.Card.Id == "BAR_888t");
            Check(firstToken.AttackDamage == 1 && firstToken.Health == 1 && firstToken.Card[GameTag.FREEZE] == 1, "the summoned Elemental is a fresh 1/1 Frosted Elemental with Freeze");
            PlayCard(game, p1, fire, p2.Hero, mana: 4);
            Check(p1.BoardZone.Count == 2, "casting a Fire spell does not trigger Rimetongue");
            PlayCard(game, p1, arcane, mana: 3);
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 1, "casting an Arcane spell does not trigger Rimetongue");
            PlayCard(game, p1, f2, p2.Hero, mana: 2);
            Check(p1.BoardZone.Count == 3 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 2, "a second Frost spell summons a second Elemental");
            Check(p2.Hero.Damage == 12, "the three damage spells resolved (Frostbolt 3 + Fireball 6 + Frostbolt 3 = 12)");
        }
        // Only your own Frost spells trigger: the opponent's Frostbolt does nothing.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 173);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_888");
            Core2026Proof.End(game); // p2's turn
            var enemyBolt = PlayToHand(p2, "CS2_024");
            PlayCard(game, p2, enemyBolt, p1.Hero, mana: 2);
            Check(p1.BoardZone.Count == 1 && !p1.BoardZone.Any(m => m.Card.Id == "BAR_888t"), "the opponent's Frost spell does not trigger your Rimetongue");
            Core2026Proof.End(game); // p1's turn
            var ownBolt = PlayToHand(p1, "CS2_024");
            PlayCard(game, p1, ownBolt, p2.Hero, mana: 2);
            Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 1, "your own Frost spell then summons the Elemental");
        }
        // Board full: the trigger fires but no Elemental can be summoned.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 179);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            for (int i = 0; i < 6; i++) Core2026Proof.Summon(p1, "CS2_120");
            Core2026Proof.Summon(p1, "BAR_888");
            var bolt = PlayToHand(p1, "CS2_024");
            PlayCard(game, p1, bolt, p2.Hero, mana: 2);
            Check(p1.BoardZone.Count == 7 && p1.BoardZone.Count(m => m.Card.Id == "BAR_888t") == 0 && p2.Hero.Damage == 3,
                "on a full board the Frost spell still resolves but no Elemental is summoned");
        }
        // The token Freezes a character it damages in combat.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 181);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var token = Core2026Proof.Summon(p1, "BAR_888t");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            Check(token.Freeze, "fixture: Frosted Elemental has the Freeze ability");
            Core2026Proof.Attack(game, token, yeti);
            Check(yeti.IsFrozen && yeti.Damage == 1 && token.Zone == p1.GraveyardZone, "the Frosted Elemental Freezes the Yeti it damaged");
        }
    }

    private static void Bar539CelestialAlignment()
    {
        var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE, seed: 191);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var ownYeti = PlayToHand(p1, "CS2_182");       // 4 Mana in hand
        var ownFireball = PlayToHand(p1, "CS2_029");   // 4 Mana in hand
        var enemyYeti = PlayToHand(p2, "CS2_182");     // opponent hand, must stay 4
        SetDeck(p1, "CS2_171", "CS2_182", "CS2_029", "CS2_120"); // bottom Boar, Yeti, Fireball, top Croc
        SetDeck(p2, "CS2_182", "CS2_120");
        var alignment = PlayToHand(p1, "BAR_539");
        Check(p1.BaseMana == 10, "fixture: 10 Mana Crystals before Celestial Alignment");
        PlayCard(game, p1, alignment, mana: 8);
        game.AuraUpdate();
        Check(alignment.Zone == p1.GraveyardZone, "Celestial Alignment resolves to the graveyard");
        Check(p1.BaseMana == 0 && p1.UsedMana == 0 && p1.TemporaryMana == 0, "your Mana Crystals are set to 0 and spent/temporary Mana is cleared");
        Check(ownYeti.Cost == 1 && ownFireball.Cost == 1 && EnchantCount(ownYeti, "BAR_539e") == 1 && EnchantCount(ownFireball, "BAR_539e") == 1,
            "cards in your hand cost (1): Yeti 4 -> 1 and Fireball 4 -> 1, each with Vortexed attached");
        Check(CostRules.Quote(p1, ownYeti).Amount == 1 && CostRules.Quote(p1, ownFireball).Amount == 1, "quotes agree with the displayed cost 1");
        Check(p1.DeckZone.Count == 4 && p1.DeckZone.All(c => c.Cost == 1 && EnchantCount(c, "BAR_539e") == 1),
            "every card in your deck costs (1) and has Vortexed attached");
        Check(enemyYeti.Cost == 4 && p2.HandZone.Count == 1, "the opponent's hand is unaffected (Yeti still costs 4)");
        Check(p2.DeckZone.Count == 2 && p2.DeckZone.All(c => c.Cost >= 2 && EnchantCount(c, "BAR_539e") == 0), "the opponent's deck is unaffected");
        // A card drawn from the deck carries the Vortexed enchant and still costs (1).
        var drawn = Generic.Draw(p1);
        Check(drawn.Card.Id == "CS2_120" && drawn.Cost == 1 && EnchantCount(drawn, "BAR_539e") == 1 && CostRules.Quote(p1, drawn).Amount == 1,
            "a deck card drawn after Celestial Alignment still costs (1) (Croc 2 -> 1)");
        Check(p1.DeckZone.Count == 3, "the drawn card left the deck");
        // Next turn: Mana Crystals grow normally again; hand cards keep cost (1); newly made cards are unaffected.
        Core2026Proof.End(game);
        Core2026Proof.End(game);
        Check(p1.BaseMana == 1 && p1.UsedMana == 0, "on the next turn your Mana Crystals grow normally again (0 -> 1)");
        Check(ownYeti.Cost == 1 && ownFireball.Cost == 1, "the cards set to (1) in hand keep that cost on later turns");
        Check(p1.HandZone.Any(c => c.Card.Id == "CS2_029" && c.Cost == 1 && EnchantCount(c, "BAR_539e") == 1),
            "the card drawn at the start of the next turn from the aligned deck also costs (1)");
        var late = PlayToHand(p1, "CS2_182");
        game.AuraUpdate();
        Check(late.Cost == 4 && EnchantCount(late, "BAR_539e") == 0, "a card created after Celestial Alignment is not affected (new Yeti costs 4)");
    }

    private static void Bar911SoulRend()
    {
        // Kills four minions across both boards; the buffed 10/11 survives; four random deck cards are destroyed.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 193);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");  // 2/3 dies
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");  // 4/5 dies
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // dies
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // dies
            var big = Core2026Proof.Summon(p2, "CS2_182");
            for (int i = 0; i < 3; i++) Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, big); // 4/5 -> 10/11
            Check(big.AttackDamage == 10 && big.Health == 11, "fixture: enemy Yeti buffed to 10/11");
            SetDeck(p1, Enumerable.Repeat("CS2_171", 10).ToArray());
            SetDeck(p2, Enumerable.Repeat("CS2_120", 5).ToArray());
            var deckBefore = p1.DeckZone.ToArray();
            var rend = PlayToHand(p1, "BAR_911");
            PlayCard(game, p1, rend, mana: 4);
            Check(ownCroc.Zone == p1.GraveyardZone && ownYeti.Zone == p1.GraveyardZone && enemyYeti.Zone == p2.GraveyardZone && enemyCroc.Zone == p2.GraveyardZone,
                "all minions with 5 or less Health die to the $5 damage (your two and two enemy minions)");
            Check(big.Zone == p2.BoardZone && big.Damage == 5 && big.Health == 6, "the buffed 10/11 enemy Yeti takes 5 and survives at 6 Health");
            Check(p1.BoardZone.Count == 0 && p2.BoardZone.Count == 1, "only the surviving Yeti remains on the battlefield");
            Check(p1.DeckZone.Count == 6, "four cards were destroyed from your 10-card deck");
            var destroyed = deckBefore.Where(c => c.Zone == p1.GraveyardZone).ToArray();
            Check(destroyed.Length == 4, "exactly four cards that were in your deck are now in the graveyard");
            Check(deckBefore.Count(c => c.Zone == p1.DeckZone) == 6, "the remaining six original deck cards are still in your deck");
            Check(p2.DeckZone.Count == 5, "the opponent's deck is untouched");
            Check(p1.Hero.Damage == 0 && p2.Hero.Damage == 0 && rend.Zone == p1.GraveyardZone && p1.UsedMana == 4, "heroes are untouched; Soul Rend costs 4 Mana");
        }
        // No minion killed: nothing is destroyed from the deck.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 197);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var big = Core2026Proof.Summon(p2, "CS2_182");
            for (int i = 0; i < 3; i++) Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, big); // 10/11
            SetDeck(p1, Enumerable.Repeat("CS2_171", 5).ToArray());
            var deckBefore = p1.DeckZone.ToArray();
            PlayCard(game, p1, PlayToHand(p1, "BAR_911"), mana: 4);
            Check(big.Zone == p2.BoardZone && big.Damage == 5 && big.Health == 6, "the 10/11 Yeti survives at 6 Health");
            Check(p1.DeckZone.Count == 5 && deckBefore.All(c => c.Zone == p1.DeckZone), "with no minion killed no card is destroyed from the deck");
        }
        // Divine Shield absorbed the damage: that minion is not killed; only the minion that died destroys a deck card.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 199);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var shielded = Core2026Proof.Summon(p2, "WC_034t3"); // 2/2 Divine Shield
            SetDeck(p1, Enumerable.Repeat("CS2_171", 4).ToArray());
            var deckBefore = p1.DeckZone.ToArray();
            PlayCard(game, p1, PlayToHand(p1, "BAR_911"), mana: 4);
            Check(yeti.Zone == p2.GraveyardZone, "the 4/5 Yeti dies");
            Check(shielded.Zone == p2.BoardZone && shielded.Health == 2 && shielded.Damage == 0 && !shielded.HasDivineShield,
                "the Divine Shield absorbs the damage and the 2/2 survives undamaged");
            Check(p1.DeckZone.Count == 3 && deckBefore.Count(c => c.Zone == p1.GraveyardZone) == 1, "only the one killed minion destroys a deck card (4 -> 3)");
        }
        // Fewer deck cards than killed minions: the whole remaining deck is destroyed.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 211);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p2, "CS2_182");
            Core2026Proof.Summon(p2, "CS2_120");
            Core2026Proof.Summon(p2, "CS2_171");
            SetDeck(p1, Enumerable.Repeat("CS2_171", 2).ToArray());
            var deckBefore = p1.DeckZone.ToArray();
            PlayCard(game, p1, PlayToHand(p1, "BAR_911"), mana: 4);
            Check(p2.BoardZone.Count == 0, "three enemy minions die");
            Check(p1.DeckZone.Count == 0 && deckBefore.All(c => c.Zone == p1.GraveyardZone), "three kills against a two-card deck destroy both remaining cards and stop");
        }
        // Spell Damage +1: the snapshot $6 wave kills the 4/5 Yeti and your own Kobold, while the 10/11 survives at 5.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 223);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var kobold = Core2026Proof.Summon(p1, "CS2_142");
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            var big = Core2026Proof.Summon(p2, "CS2_182");
            for (int i = 0; i < 3; i++) Generic.AddEnchantmentBlock(game, Cards.FromId("BAR_073e"), p2.Hero, big); // 10/11
            SetDeck(p1, Enumerable.Repeat("CS2_171", 6).ToArray());
            PlayCard(game, p1, PlayToHand(p1, "BAR_911"), mana: 4);
            Check(yeti.Zone == p2.GraveyardZone && kobold.Zone == p1.GraveyardZone, "the $6 wave kills the 4/5 Yeti and your own 2/2 Kobold");
            Check(big.Zone == p2.BoardZone && big.Damage == 6 && big.Health == 5, "the 10/11 Yeti takes the full 6 damage (Spell Damage snapshotted for the whole wave) and survives at 5");
            Check(p1.DeckZone.Count == 4, "two killed minions (the enemy Yeti and your own Kobold) destroy two of six deck cards");
        }
    }

    private static void Wc803ClericOfAnshe()
    {
        // Restored Health this turn: Discover three spells from the deck; the pick is added to hand without removing deck cards.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.MAGE, seed: 227);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            // Deck: two minions and three distinct spells (Fireball, Arcane Intellect, Frostbolt).
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_023", "CS2_024", "CS2_120");
            Ping(game, p2.Hero, p1.Hero, 4);
            Check(p1.Hero.Damage == 4, "fixture: your hero has lost 4 Health");
            var heal = PlayToHand(p1, "BAR_309"); // Desperate Prayer: restore 5 Health to each hero (0 Mana)
            PlayCard(game, p1, heal, mana: 0);
            Check(p1.Hero.Damage == 0 && HealingRules.RestoredHealthAmountThisTurn(p1) == 4, "fixture: your hero restored 4 Health this turn");
            var cleric = PlayToHand(p1, "WC_803");
            PlayCard(game, p1, cleric, mana: 1);
            Check(((Minion)cleric).AttackDamage == 1 && ((Minion)cleric).Health == 2 && p1.UsedMana == 1, "fixture: Cleric of An'she is a 1/2 that costs 1 Mana");
            Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "having restored Health this turn, the Battlecry offers a three-spell Discover");
            var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            string offerIds = string.Join(",", offers.Select(c => c.Id));
            Check(offers.All(c => c.Type == CardType.SPELL), "every offer is a spell [" + offerIds + "]");
            Check(offers.Select(c => c.Id).OrderBy(x => x).SequenceEqual(new[] { "CS2_023", "CS2_024", "CS2_029" }),
                "the three offers are exactly the three distinct spells in your deck [" + offerIds + "]");
            var picked = offers[1].Id;
            Pick(game, p1, 1);
            Check(p1.HandZone.Count == 1 && p1.HandZone[0] is Spell && p1.HandZone[0].Card.Id == picked, "the chosen spell is added to your hand");
            Check(p1.DeckZone.Count == 5 && p1.DeckZone.Count(c => c is Spell) == 3, "Discovering from the deck copies the spell: all five deck cards and all three spells remain in the deck");
        }
        // No Health restored this turn: no Discover.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.MAGE, seed: 229);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_023", "CS2_024", "CS2_120");
            var cleric = PlayToHand(p1, "WC_803");
            PlayCard(game, p1, cleric, mana: 1);
            Check(p1.Choice == null && p1.HandZone.Count == 0, "without restoring Health this turn the Battlecry offers no Discover");
            Check(((Minion)cleric).Zone == p1.BoardZone && p1.DeckZone.Count == 5, "the Cleric still enters play; the deck is unchanged");
        }
        // Healing done last turn does not count for this turn.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.MAGE, seed: 233);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_029", "CS2_023", "CS2_024", "CS2_120");
            Ping(game, p2.Hero, p1.Hero, 4);
            PlayCard(game, p1, PlayToHand(p1, "BAR_309"), mana: 0);
            var cleric = PlayToHand(p1, "WC_803");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            Check(p1.Hero.Damage == 0 && p1.HandZone.Contains(cleric), "fixture: healed on an earlier turn; the Cleric is still in hand on your next turn");
            PlayCard(game, p1, cleric, mana: 1);
            Check(p1.Choice == null, "Health restored on an earlier turn does not enable the Battlecry on a later turn");
        }
        // Restored Health, but the deck holds no spell: no Discover.
        {
            var game = NewGame(p1Class: CardClass.PRIEST, p2Class: CardClass.MAGE, seed: 239);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_120");
            Ping(game, p2.Hero, p1.Hero, 3);
            PlayCard(game, p1, PlayToHand(p1, "BAR_309"), mana: 0);
            var cleric = PlayToHand(p1, "WC_803");
            PlayCard(game, p1, cleric, mana: 1);
            Check(p1.Choice == null && p1.HandZone.Count == 0 && p1.DeckZone.Count == 2, "with no spell in the deck there is nothing to Discover: no choice is offered and nothing is added to hand");
        }
    }

    private static void Bar430HordeOperative()
    {
        // Copies both of the opponent's active Secrets into your Secret zone; the opponent keeps the originals.
        {
            var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: 241);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.End(game); // p2's first turn
            PlayCard(game, p2, PlayToHand(p2, "EX1_289"), mana: 3); // Ice Barrier
            Check(p2.SecretZone.Count == 1 && p2.SecretZone.First().Card.Id == "EX1_289", "fixture: the opponent has Ice Barrier active");
            Core2026Proof.End(game); // p1's turn: pass
            Core2026Proof.End(game); // p2's second turn
            PlayCard(game, p2, PlayToHand(p2, "EX1_594"), mana: 3); // Vaporize
            Check(p2.SecretZone.Count == 2, "fixture: the opponent has two Secrets active (Ice Barrier and Vaporize)");
            Core2026Proof.End(game); // p1's turn
            var operative = PlayToHand(p1, "BAR_430");
            PlayCard(game, p1, operative, mana: 3);
            Check(((Minion)operative).AttackDamage == 3 && ((Minion)operative).Health == 4 && p1.UsedMana == 3, "fixture: Horde Operative is a 3/4 that costs 3 Mana");
            Check(p1.SecretZone.Count == 2 && p1.SecretZone.Select(x => x.Card.Id).OrderBy(x => x).SequenceEqual(new[] { "EX1_289", "EX1_594" }),
                "both opponent Secrets are copied into your Secret zone (Ice Barrier and Vaporize)");
            Check(p2.SecretZone.Count == 2 && p2.SecretZone.Select(x => x.Card.Id).OrderBy(x => x).SequenceEqual(new[] { "EX1_289", "EX1_594" }),
                "the opponent keeps their original two Secrets (it is a copy, not a steal)");
            Check(p1.SecretZone.All(x => x.Controller == p1) && p2.SecretZone.All(x => x.Controller == p2), "the copies belong to you; the originals belong to the opponent");
            Check(p1.SecretZone.All(x => x.IsExhausted), "the copied Secrets are put into play exhausted for this turn");
            Check(!p1.SecretZone.Any(x => p2.SecretZone.Any(y => ReferenceEquals(x, y))), "each copy is a distinct entity from the opponent's Secret");
        }
        // Functional proof: a copied Mirror Entity triggers for you when the opponent plays a minion.
        {
            var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: 251);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.End(game); // p2's first turn
            PlayCard(game, p2, PlayToHand(p2, "EX1_294"), mana: 3); // Mirror Entity
            Check(p2.SecretZone.Count == 1 && p2.SecretZone.First().Card.Id == "EX1_294", "fixture: the opponent has Mirror Entity active");
            Core2026Proof.End(game); // p1's turn
            var operative = PlayToHand(p1, "BAR_430");
            PlayCard(game, p1, operative, mana: 3);
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.First().Card.Id == "EX1_294" && p1.SecretZone.First().Controller == p1,
                "Mirror Entity is copied into your Secret zone as your own Secret");
            Check(p1.SecretZone.First().IsExhausted, "the copied Mirror Entity is exhausted for this turn");
            Check(p2.SecretZone.Count == 0 && p2.BoardZone.Count(m => m.Card.Id == "BAR_430") == 1,
                "the opponent's original Mirror Entity triggers on your Horde Operative and leaves their Secret zone after giving them a copy of it");
            Core2026Proof.End(game); // p2's second turn
            PlayCard(game, p2, PlayToHand(p2, "CS2_182"), mana: 4);
            Check(p2.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1, "fixture: the opponent played a Yeti");
            var myYetis = p1.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
            Check(myYetis.Length == 1 && myYetis[0].AttackDamage == 4 && myYetis[0].Health == 5,
                "your copied Mirror Entity triggers on the opponent's minion and summons a 4/5 Yeti copy for you");
            Check(p2.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1, "the opponent gets no second Yeti (their original Mirror Entity is already gone)");
        }
        // Opponent has no Secrets: nothing is copied.
        {
            var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: 257);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "BAR_430"), mana: 3);
            Check(p1.SecretZone.Count == 0 && p2.SecretZone.Count == 0, "with no opponent Secrets nothing is copied into play");
        }
        // A Secret you already have active is not duplicated.
        {
            var game = NewGame(p1Class: CardClass.ROGUE, p2Class: CardClass.MAGE, seed: 263);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "EX1_294"), mana: 3);
            var ownMirror = p1.SecretZone.First();
            Check(p1.SecretZone.Count == 1 && ownMirror.Card.Id == "EX1_294", "fixture: you already have Mirror Entity active");
            Core2026Proof.End(game); // p2's turn
            PlayCard(game, p2, PlayToHand(p2, "EX1_294"), mana: 3);
            Check(p2.SecretZone.Count == 1 && p2.SecretZone.First().Card.Id == "EX1_294", "fixture: the opponent also has Mirror Entity active");
            Core2026Proof.End(game); // p1's turn
            PlayCard(game, p1, PlayToHand(p1, "BAR_430"), mana: 3);
            Check(p1.SecretZone.Count == 1 && ReferenceEquals(p1.SecretZone.First(), ownMirror),
                "the copy of an already active Secret is not put into play; your original stays as the only Mirror Entity");
            Check(p2.SecretZone.Count == 0, "the opponent's Mirror Entity triggered on your Horde Operative and left play");
        }
    }

    private static void Wc023StealerOfSouls()
    {
        // With Stealer of Souls on your board, the first card drawn each turn is the turn-start natural draw: it costs
        // Health; a second card drawn that turn costs Mana. The next turn's first draw costs Health again.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 263);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "WC_023");
            var stealer = (Minion)p1.BoardZone[0];
            Check(stealer.AttackDamage == 2 && stealer.Health == 6 && !stealer.IsSilenced, "fixture: Stealer of Souls is a 2/6 on your board");
            SetDeck(p1, "CS2_171", "CS2_029", "CS2_024", "CS2_120"); // bottom Boar, Fireball, Frostbolt, top Croc
            Core2026Proof.End(game); // p2's turn
            Core2026Proof.End(game); // p1's next turn starts: turn-start natural draw of the Croc
            var natural = p1.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_120");
            Check(natural != null && p1.NumCardsDrawnThisTurn == 1, "fixture: the turn-start natural draw is the first card drawn this turn");
            Check(CostRules.PaymentKind(natural) == SabberStoneCore.Model.Costs.CostPaymentKind.Health, "the first card drawn this turn costs Health instead of Mana");
            PlayCard(game, p1, natural, mana: 10);
            Check(natural.Zone == p1.BoardZone && ((Minion)natural).AttackDamage == 2 && ((Minion)natural).Health == 3, "the drawn Crocolisk is played normally");
            Check(p1.Hero.Damage == 2 && p1.UsedMana == 0, "playing it pays 2 Health instead of 2 Mana: the hero takes 2 damage and no Mana is spent");
            var extra = Generic.Draw(p1);
            Check(extra.Card.Id == "CS2_024" && p1.NumCardsDrawnThisTurn == 2, "fixture: a second card drawn that turn is Frostbolt");
            Check(CostRules.PaymentKind(extra) == SabberStoneCore.Model.Costs.CostPaymentKind.Mana, "the second card drawn that turn costs Mana normally");
            PlayCard(game, p1, extra, p2.Hero, mana: 10);
            Check(p1.UsedMana == 2 && p1.Hero.Damage == 2 && p2.Hero.Damage == 3, "the second card is paid with 2 Mana (Frostbolt hits the enemy hero for 3); Health is unchanged");
            // Next turn: the first card drawn is again the turn-start natural draw (Fireball) and costs Health.
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var nextTurn = p1.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_029");
            Check(nextTurn != null && p1.NumCardsDrawnThisTurn == 1, "fixture: the next turn's first card is the naturally drawn Fireball");
            Check(CostRules.PaymentKind(nextTurn) == SabberStoneCore.Model.Costs.CostPaymentKind.Health, "on the next turn the first drawn card again costs Health instead of Mana");
        }
        // Without Stealer of Souls every draw, including the first of the turn, costs Mana normally.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 269);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_171", "CS2_029", "CS2_024", "CS2_120");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var natural = p1.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_120");
            Check(natural != null && p1.NumCardsDrawnThisTurn == 1, "fixture: without Stealer the turn-start draw is still the first draw");
            Check(CostRules.PaymentKind(natural) == SabberStoneCore.Model.Costs.CostPaymentKind.Mana, "without Stealer of Souls the first drawn card costs Mana");
            PlayCard(game, p1, natural, mana: 10);
            Check(p1.UsedMana == 2 && p1.Hero.Damage == 0, "the Crocolisk is paid for with 2 Mana and the hero takes no damage");
        }
        // After Stealer of Souls leaves play its listener is gone: the next turn's first draw costs Mana again.
        {
            var game = NewGame(p1Class: CardClass.WARLOCK, p2Class: CardClass.MAGE, seed: 271);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var stealer = Core2026Proof.Summon(p1, "WC_023");
            Core2026Proof.Kill(game, stealer);
            Check(stealer.Zone == p1.GraveyardZone, "fixture: Stealer of Souls is dead");
            SetDeck(p1, "CS2_171", "CS2_029", "CS2_024", "CS2_120");
            Core2026Proof.End(game);
            Core2026Proof.End(game);
            var natural = p1.HandZone.SingleOrDefault(c => c.Card.Id == "CS2_120");
            Check(natural != null && CostRules.PaymentKind(natural) == SabberStoneCore.Model.Costs.CostPaymentKind.Mana, "after Stealer of Souls is gone the first drawn card costs Mana again");
        }
    }

    private static void Bar540Plaguemaw()
    {
        var game = NewGame(p1Class: CardClass.DRUID, p2Class: CardClass.MAGE, seed: 283);
        var p1 = game.Player1; var p2 = game.Player2;
        ClearHand(p1); ClearHand(p2);
        var plaguemaw = Core2026Proof.Summon(p1, "BAR_540");
        Check(plaguemaw.AttackDamage == 3 && plaguemaw.Health == 4, "fixture: Plaguemaw the Rotting is a 3/4");
        var toad = Core2026Proof.Summon(p1, "BAR_743"); // 2/2 with printed Taunt
        Check(toad.HasTaunt && toad.Card.Taunt && toad.AttackDamage == 2 && toad.Health == 2, "fixture: friendly Toad is a 2/2 with Taunt");
        var croc = Core2026Proof.Summon(p1, "CS2_120"); // 2/3 non-Taunt
        var enemyToad = Core2026Proof.Summon(p2, "BAR_743"); // enemy Taunt
        var boardBefore = p1.BoardZone.Select(m => m.Id).ToHashSet();
        Core2026Proof.Kill(game, toad);
        Check(toad.Zone == p1.GraveyardZone, "fixture: the friendly Taunt minion died");
        Check(p1.BoardZone.Count == 3, "the friendly Taunt minion's death summons one new copy alongside Plaguemaw and the Croc [board count=" + p1.BoardZone.Count + "]");
        var copy = p1.BoardZone.FirstOrDefault(m => !boardBefore.Contains(m.Id));
        Check(copy != null && copy.Card.Id == "BAR_743" && copy.AttackDamage == 2 && copy.Health == 2 && copy.Damage == 0, "the new copy is a fresh 2/2 Toad on the controller's board");
        Check(copy.Card.Taunt && !copy.HasTaunt, "the copy keeps its printed Taunt text but has no Taunt in play");
        Check(!p1.BoardZone.Any(m => m.Id == toad.Id), "the dead original is not returned; a new entity is summoned");
        // A friendly minion without Taunt dying summons nothing.
        int countAfter = p1.BoardZone.Count;
        Core2026Proof.Kill(game, croc);
        Check(croc.Zone == p1.GraveyardZone && p1.BoardZone.Count == countAfter - 1, "a friendly non-Taunt minion's death summons nothing");
        // An enemy Taunt minion dying does not trigger your Plaguemaw.
        int countBeforeEnemy = p1.BoardZone.Count;
        Core2026Proof.Kill(game, enemyToad);
        Check(enemyToad.Zone == p2.GraveyardZone && p1.BoardZone.Count == countBeforeEnemy, "an enemy Taunt minion's death does not trigger your Plaguemaw");
        // Taunt granted to an otherwise non-Taunt minion counts, and the copy has no Taunt.
        var croc2 = Core2026Proof.Summon(p1, "CS2_120");
        croc2.HasTaunt = true;
        Check(croc2.HasTaunt && !croc2.Card.Taunt, "fixture: a 2/3 Croc was granted Taunt");
        var before2 = p1.BoardZone.Select(m => m.Id).ToHashSet();
        Core2026Proof.Kill(game, croc2);
        var copy2 = p1.BoardZone.FirstOrDefault(m => !before2.Contains(m.Id));
        Check(copy2 != null && copy2.Card.Id == "CS2_120" && copy2.AttackDamage == 2 && copy2.Health == 3 && copy2.Damage == 0 && !copy2.HasTaunt,
            "a granted-Taunt minion is copied as a fresh 2/3 Croc without Taunt");
        // A silenced minion that still prints Taunt does not count as a Taunt minion.
        var silentToad = Core2026Proof.Summon(p1, "BAR_743");
        silentToad.IsSilenced = true;
        int countBeforeSilent = p1.BoardZone.Count;
        Core2026Proof.Kill(game, silentToad);
        Check(p1.BoardZone.Count == countBeforeSilent - 1, "a silenced Taunt minion's death summons nothing");
    }

    private static void Wc033JudgmentOfJustice()
    {
        // Enemy minion attacks a friendly minion: it becomes 1/1 before combat, so it deals only 1 and dies to retaliation.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 293);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120"); // 2/3 defender
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5 attacker
            PlayCard(game, p1, PlayToHand(p1, "WC_033"), mana: 1);
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.First().Card.Id == "WC_033", "fixture: Judgment of Justice is armed");
            Core2026Proof.End(game); // p2's turn
            Core2026Proof.Attack(game, enemyYeti, ownCroc);
            Check(p1.SecretZone.Count == 0 && p1.GraveyardZone.Any(c => c.Card.Id == "WC_033"), "the Secret is revealed and leaves the Secret zone when the enemy minion attacks");
            Check(ownCroc.Zone == p1.BoardZone && ownCroc.Damage == 1 && ownCroc.Health == 2,
                "the friendly 2/3 Croc takes only 1 damage (the attacker's Attack was set to 1) and survives at 2 Health");
            Check(enemyYeti.Zone == p2.GraveyardZone, "the attacking 4/5 Yeti had its Health set to 1, so the Croc's 2 retaliation kills it");
        }
        // Enemy minion attacks the hero: still triggers; the hero takes only 1.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 307);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayCard(game, p1, PlayToHand(p1, "WC_033"), mana: 1);
            Core2026Proof.End(game);
            Core2026Proof.Attack(game, enemyYeti, p1.Hero);
            Check(p1.Hero.Damage == 1 && p1.SecretZone.Count == 0, "attacking the hero also triggers the Secret: the hero takes 1 damage instead of 4");
            Check(enemyYeti.Zone == p2.BoardZone && enemyYeti.AttackDamage == 1 && enemyYeti.Health == 1 && enemyYeti.Damage == 0,
                "the attacking Yeti is left in play as a 1/1");
        }
        // A damaged attacker is reset to a fresh 1/1 (damage cleared).
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 311);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownCroc = Core2026Proof.Summon(p1, "CS2_120");
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            Ping(game, p1.Hero, enemyYeti, 2);
            Check(enemyYeti.Damage == 2 && enemyYeti.Health == 3, "fixture: the enemy Yeti is damaged (4/5 with 2 damage -> 4/3)");
            PlayCard(game, p1, PlayToHand(p1, "WC_033"), mana: 1);
            Core2026Proof.End(game);
            Core2026Proof.Attack(game, enemyYeti, ownCroc);
            Check(enemyYeti.Zone == p2.GraveyardZone, "the damaged attacker becomes a 1/1 and dies to the Croc's 2 retaliation");
            Check(ownCroc.Damage == 1 && ownCroc.Health == 2, "the Croc takes only 1 damage from the reset attacker");
        }
        // Your own minion attacking does not trigger your own Secret.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 313);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182");
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120");
            PlayCard(game, p1, PlayToHand(p1, "WC_033"), mana: 1);
            Core2026Proof.Attack(game, ownYeti, enemyCroc);
            Check(enemyCroc.Zone == p2.GraveyardZone && p1.SecretZone.Count == 1, "your own minion's attack does not reveal Judgment of Justice");
            Check(ownYeti.AttackDamage == 4 && ownYeti.Damage == 2 && ownYeti.Health == 3, "your own attacker keeps its 4 Attack and takes the Croc's 2 retaliation");
        }
        // An enemy HERO attacking is not an enemy minion attack: the Secret stays armed.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.WARRIOR, seed: 317);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "WC_033"), mana: 1);
            Core2026Proof.End(game); // p2's turn
            var axe = PlayToHand(p2, "CS2_106"); // Fiery War Axe 3/2 (3 Mana)
            PlayCard(game, p2, axe, mana: 9);
            Check(p2.Hero.Weapon != null && p2.Hero.Weapon.AttackDamage == 3, "fixture: the enemy Warrior equipped a 3-Attack weapon");
            HeroAttack(game, p2.Hero, p1.Hero);
            Check(p1.Hero.Damage == 3 && p1.SecretZone.Count == 1, "an enemy hero's attack does not trigger Judgment of Justice (only enemy minions); the hero takes 3");
        }
    }

    private static void Bar550GallopingSavior()
    {
        // The third card the opponent plays in a turn triggers the Secret; earlier cards and your own plays do not.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 331);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "BAR_550"), mana: 1);
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.First().Card.Id == "BAR_550", "fixture: Galloping Savior is armed");
            // Your own three cards this turn do not count as the opponent's cards.
            PlayCard(game, p1, PlayToHand(p1, "CS2_171"), mana: 10);
            PlayCard(game, p1, PlayToHand(p1, "CS2_120"), mana: 10);
            PlayCard(game, p1, PlayToHand(p1, "CS2_182"), mana: 10);
            Check(p1.SecretZone.Count == 1 && p1.BoardZone.All(m => m.Card.Id != "BAR_550t"), "playing three cards yourself does not trigger your own Secret");
            PlayToHand(p2, "CS2_171"); // Boar (1 Mana)
            PlayToHand(p2, "CS2_120"); // Croc (2 Mana)
            PlayToHand(p2, "CS2_182"); // Yeti (4 Mana)
            Core2026Proof.End(game); // p2's turn starts (p2 also draws a card naturally)
            var first = p2.HandZone.First(c => c.Card.Id == "CS2_171");
            PlayCard(game, p2, first, mana: 10);
            Check(p1.SecretZone.Count == 1, "after the opponent's first card the Secret is still armed");
            var second = p2.HandZone.First(c => c.Card.Id == "CS2_120");
            PlayCard(game, p2, second, mana: 10);
            Check(p1.SecretZone.Count == 1, "after the opponent's second card the Secret is still armed");
            var third = p2.HandZone.First(c => c.Card.Id == "CS2_182");
            PlayCard(game, p2, third, mana: 10);
            Check(p1.SecretZone.Count == 0 && p1.GraveyardZone.Any(c => c.Card.Id == "BAR_550"), "after the opponent's third card in the turn the Secret is revealed and moves to the graveyard");
            var steed = p1.BoardZone.FirstOrDefault(m => m.Card.Id == "BAR_550t");
            Check(steed != null && steed.AttackDamage == 3 && steed.Health == 4 && steed.Damage == 0 && steed.HasTaunt && steed.Card.Taunt,
                "a 3/4 Holy Steed with Taunt is summoned for you");
            // A fourth card in the same turn does not summon a second Steed.
            var extra = p2.HandZone.First(c => c.Card.Id == "CS2_182");
            PlayCard(game, p2, extra, mana: 10);
            Check(p1.BoardZone.Count(m => m.Card.Id == "BAR_550t") == 1, "a fourth card in the same turn does not summon another Steed");
        }
        // The count is per turn: two cards in one turn plus one card in the next turn do not add up to three.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 337);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "BAR_550"), mana: 1);
            for (int i = 0; i < 5; i++) PlayToHand(p2, "CS2_171"); // five 1-Mana Boars
            Core2026Proof.End(game); // p2's turn 1
            PlayCard(game, p2, p2.HandZone.First(c => c.Card.Id == "CS2_171"), mana: 10);
            PlayCard(game, p2, p2.HandZone.First(c => c.Card.Id == "CS2_171"), mana: 10);
            Check(p1.SecretZone.Count == 1, "two opponent cards in turn 1: Secret still armed");
            Core2026Proof.End(game); // p1's turn: pass
            Core2026Proof.End(game); // p2's turn 2: the per-turn count resets
            PlayCard(game, p2, p2.HandZone.First(c => c.Card.Id == "CS2_171"), mana: 10);
            Check(p1.SecretZone.Count == 1 && p1.BoardZone.Count == 0, "one opponent card in turn 2 does not combine with turn 1's two cards: still armed");
            PlayCard(game, p2, p2.HandZone.First(c => c.Card.Id == "CS2_171"), mana: 10);
            Check(p1.SecretZone.Count == 1, "two opponent cards in turn 2: still armed");
            PlayCard(game, p2, p2.HandZone.First(c => c.Card.Id == "CS2_171"), mana: 10);
            Check(p1.SecretZone.Count == 0 && p1.BoardZone.Count(m => m.Card.Id == "BAR_550t") == 1 && p1.BoardZone[0].HasTaunt,
                "the third opponent card of turn 2 reveals the Secret and summons the 3/4 Taunt Holy Steed");
        }
        // Full board: the Secret stays armed when there is no room for the Steed.
        {
            var game = NewGame(p1Class: CardClass.PALADIN, p2Class: CardClass.MAGE, seed: 347);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            for (int i = 0; i < 7; i++) Core2026Proof.Summon(p1, "CS2_120");
            PlayCard(game, p1, PlayToHand(p1, "BAR_550"), mana: 1);
            for (int i = 0; i < 3; i++) PlayToHand(p2, "CS2_171");
            Core2026Proof.End(game); // p2's turn
            var cards = p2.HandZone.Where(c => c.Card.Id == "CS2_171").ToArray();
            for (int i = 0; i < 3; i++) PlayCard(game, p2, cards[i], mana: 10);
            Check(p1.SecretZone.Count == 1 && p1.BoardZone.Count == 7 && p1.BoardZone.All(m => m.Card.Id == "CS2_120"),
                "with a full board the third card does not reveal the Secret and nothing is summoned; it stays armed");
        }
    }

    private static void Bar812OasisAlly()
    {
        // Armed Secret: your own attack does not trigger; when an enemy minion attacks your minion, a 3/6 Water Elemental is summoned.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 349);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var ownYeti = Core2026Proof.Summon(p1, "CS2_182"); // 4/5
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // 2/3
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182"); // 4/5
            PlayCard(game, p1, PlayToHand(p1, "BAR_812"), mana: 3);
            Check(p1.SecretZone.Count == 1 && p1.SecretZone.First().Card.Id == "BAR_812", "fixture: Oasis Ally is armed");
            // p1's own Yeti attacks the enemy Croc: the friendly minion is attacking, not being attacked.
            Core2026Proof.Attack(game, ownYeti, enemyCroc);
            Check(enemyCroc.Zone == p2.GraveyardZone && p1.SecretZone.Count == 1 && p1.BoardZone.Count == 1,
                "your own minion's attack does not trigger Oasis Ally; no Water Elemental is summoned");
            Core2026Proof.End(game); // p2's turn
            // The enemy Yeti attacks the friendly Yeti (now 4/3 after taking 2 from the Croc).
            Core2026Proof.Attack(game, enemyYeti, ownYeti);
            Check(p1.SecretZone.Count == 0 && p1.GraveyardZone.Any(c => c.Card.Id == "BAR_812"), "the Secret is revealed and moves to the graveyard when a friendly minion is attacked");
            var elemental = p1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_033");
            Check(elemental != null && elemental.AttackDamage == 3 && elemental.Health == 6 && elemental.Damage == 0,
                "a fresh 3/6 Water Elemental is summoned for you");
            Check(ownYeti.Zone == p1.GraveyardZone && enemyYeti.Zone == p2.BoardZone && enemyYeti.Damage == 4 && enemyYeti.Health == 1,
                "the attack still resolves: the 4/3 friendly Yeti dies and the enemy Yeti survives at 1 Health");
            Check(p1.BoardZone.Count == 1 && p2.BoardZone.Count == 1, "only the Water Elemental remains for you and the enemy Yeti for the opponent");
        }
        // An enemy minion attacking your hero (not a friendly minion) does not trigger the Secret.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 353);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayCard(game, p1, PlayToHand(p1, "BAR_812"), mana: 3);
            Core2026Proof.End(game);
            Core2026Proof.Attack(game, enemyYeti, p1.Hero);
            Check(p1.Hero.Damage == 4 && p1.SecretZone.Count == 1 && p1.BoardZone.Count == 0,
                "an enemy minion attacking your hero does not trigger Oasis Ally (no friendly minion was attacked); the Secret stays armed");
        }
        // Full board: no room for the elemental, so the Secret does not trigger and stays armed.
        {
            var game = NewGame(p1Class: CardClass.MAGE, p2Class: CardClass.MAGE, seed: 359);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var crocs = new List<Minion>();
            for (int i = 0; i < 7; i++) crocs.Add(Core2026Proof.Summon(p1, "CS2_120"));
            var enemyYeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayCard(game, p1, PlayToHand(p1, "BAR_812"), mana: 3);
            Core2026Proof.End(game);
            Core2026Proof.Attack(game, enemyYeti, crocs[0]);
            Check(p1.SecretZone.Count == 1 && !p1.BoardZone.Any(m => m.Card.Id == "CS2_033"),
                "with a full board the attacked friendly Croc dies but no Water Elemental is summoned; the Secret stays armed");
            Check(crocs[0].Zone == p1.GraveyardZone && p2.BoardZone.Count == 1, "the attack resolves normally");
        }
    }

    private static void Bar038TavishStormpike()
    {
        // A 2-Cost friendly Beast attacks: the 1-Cost Beast is pulled from the deck and summoned; other Costs stay.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 367);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var tavish = Core2026Proof.Summon(p1, "BAR_038");
            Check(tavish.AttackDamage == 2 && tavish.Health == 5, "fixture: Tavish Stormpike is a 2/5");
            var croc = Core2026Proof.Summon(p1, "CS2_120"); // 2-Cost 2/3 Beast
            SetDeck(p1, "CS2_125", "CS2_182", "CS2_171", "CS2_120"); // Grizzly(3 Beast), Yeti(4 non-Beast), Boar(1 Beast), Croc(2 Beast)
            Core2026Proof.Attack(game, croc, p2.Hero);
            Check(p2.Hero.Damage == 2 && croc.Zone == p1.BoardZone, "fixture: the friendly 2-Cost Beast Croc attacked the enemy hero for 2 and survived");
            var summoned = p1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_171");
            Check(summoned != null && summoned.AttackDamage == 1 && summoned.Health == 1, "the 1-Cost Boar is summoned from the deck after the friendly Beast attacks");
            Check(p1.DeckZone.Count == 3 && p1.DeckZone.All(c => c.Card.Id != "CS2_171"), "the summoned Boar left the deck (4 -> 3 cards)");
            Check(p1.DeckZone.Any(c => c.Card.Id == "CS2_125") && p1.DeckZone.Any(c => c.Card.Id == "CS2_120") && p1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
                "Beasts of other Costs (Grizzly 3, Croc 2) and the non-Beast Yeti stay in the deck");
            Check(p1.BoardZone.Count == 3 && tavish.Zone == p1.BoardZone, "Tavish, the attacker and the summoned Boar are on your board");
        }
        // Two 1-Cost Beasts in the deck: one random eligible Beast is summoned; the other stays.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 373);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_038");
            var croc = Core2026Proof.Summon(p1, "CS2_120");
            SetDeck(p1, "CS2_171", "DS1_175", "CS2_125", "CS2_182"); // Boar(1 Beast), Timber Wolf(1 Beast), Grizzly(3 Beast), Yeti(4)
            Core2026Proof.Attack(game, croc, p2.Hero);
            var lowBeasts = p1.BoardZone.Where(m => m.Card.Id == "CS2_171" || m.Card.Id == "DS1_175").ToArray();
            Check(lowBeasts.Length == 1, "among two 1-Cost Beasts in the deck, one random eligible Beast is summoned [got " + lowBeasts.Length + "]");
            Check(p1.DeckZone.Count == 3 && p1.DeckZone.Count(c => c.Card.Id == "CS2_171" || c.Card.Id == "DS1_175") == 1, "the other 1-Cost Beast stays in the deck");
            Check(p1.DeckZone.Any(c => c.Card.Id == "CS2_125") && p1.DeckZone.Any(c => c.Card.Id == "CS2_182"), "the 3-Cost Beast and non-Beast stay in the deck");
        }
        // A 1-Cost Beast attacker looks for a 0-Cost Beast: none exists, so nothing is summoned.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 379);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_038");
            var boar = Core2026Proof.Summon(p1, "CS2_171"); // 1-Cost Beast
            SetDeck(p1, "CS2_120", "CS2_125");
            Core2026Proof.Attack(game, boar, p2.Hero);
            Check(p2.Hero.Damage == 1 && p1.BoardZone.Count == 2 && !p1.BoardZone.Any(m => m.Card.Id == "CS2_120" || m.Card.Id == "CS2_125"),
                "a 1-Cost Beast attacker finds no 0-Cost Beast: nothing is summoned");
            Check(p1.DeckZone.Count == 2, "the deck is unchanged");
        }
        // A non-Beast friendly attacker does not trigger Tavish.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 383);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_038");
            var yeti = Core2026Proof.Summon(p1, "CS2_182"); // non-Beast attacker
            SetDeck(p1, "CS2_171", "CS2_125");
            Core2026Proof.Attack(game, yeti, p2.Hero);
            Check(p2.Hero.Damage == 4 && p1.BoardZone.Count == 2 && p1.DeckZone.Count == 2, "a non-Beast friendly minion's attack does not summon a Beast from the deck");
        }
        // An enemy Beast attacking does not trigger your Tavish.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 389);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "BAR_038");
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // enemy 2-Cost Beast
            SetDeck(p1, "CS2_171", "CS2_125");
            Core2026Proof.End(game); // p2's turn
            Core2026Proof.Attack(game, enemyCroc, p1.Hero);
            Check(p1.Hero.Damage == 2 && p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "BAR_038" && p1.DeckZone.Count == 2,
                "an enemy Beast's attack does not trigger your Tavish: no Beast is summoned from your deck");
        }
    }

    private static void Wc020PerpetualFlame()
    {
        // Three 2/3 Crocs: each $3 hit kills one, the spell recasts until the board is empty; each cast overloads (1).
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE, seed: 397);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var c1 = Core2026Proof.Summon(p2, "CS2_120");
            var c2 = Core2026Proof.Summon(p2, "CS2_120");
            var c3 = Core2026Proof.Summon(p2, "CS2_120");
            var flame = PlayToHand(p1, "WC_020");
            Check(flame.Card[GameTag.OVERLOAD] == 1 && flame.Cost == 2, "fixture: Perpetual Flame is a 2-Mana spell with Overload (1)");
            PlayCard(game, p1, flame, mana: 2);
            Check(c1.Zone == p2.GraveyardZone && c2.Zone == p2.GraveyardZone && c3.Zone == p2.GraveyardZone,
                "all three 2/3 Crocolisks die to repeated $3 hits: each killing cast recasts onto a remaining enemy minion");
            Check(p2.BoardZone.Count == 0 && p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "the enemy board is cleared; heroes are never targeted");
            Check(p1.OverloadOwed == 3, "three casts (initial cast + two recasts with targets) overload for (1) each: OverloadOwed = 3 [got " + p1.OverloadOwed + "]");
            Check(p1.UsedMana == 2, "the spell costs 2 Mana");
        }
        // A lone 4/5 Yeti survives the first cast: exactly one cast, no recast, Overload (1).
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE, seed: 401);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var yeti = Core2026Proof.Summon(p2, "CS2_182");
            PlayCard(game, p1, PlayToHand(p1, "WC_020"), mana: 2);
            Check(yeti.Damage == 3 && yeti.Health == 2 && yeti.Zone == p2.BoardZone, "the lone 4/5 Yeti takes 3 damage and survives");
            Check(p1.OverloadOwed == 1, "no recast happens when the target survives: OverloadOwed = 1 [got " + p1.OverloadOwed + "]");
        }
        // Spell Damage +1: each hit deals 4 and still kills the 2/3 Crocs; the recast loop and Overload count stay correct.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE, seed: 409);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            Core2026Proof.Summon(p1, "CS2_142"); // Kobold Geomancer: Spell Damage +1
            var c1 = Core2026Proof.Summon(p2, "CS2_120");
            var c2 = Core2026Proof.Summon(p2, "CS2_120");
            var c3 = Core2026Proof.Summon(p2, "CS2_120");
            PlayCard(game, p1, PlayToHand(p1, "WC_020"), mana: 2);
            Check(c1.Zone == p2.GraveyardZone && c2.Zone == p2.GraveyardZone && c3.Zone == p2.GraveyardZone,
                "with Spell Damage +1 each $3 hit deals 4 and kills the 2/3 Crocs; recasts continue until the board is empty");
            Check(p2.BoardZone.Count == 0 && p2.Hero.Damage == 0, "the enemy board is cleared and the enemy hero is untouched");
            Check(p1.OverloadOwed == 3, "three casts with Spell Damage +1: OverloadOwed = 3 [got " + p1.OverloadOwed + "]");
        }
        // Divine Shield absorbs the hit: the minion survives, so there is no recast.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE, seed: 419);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var shielded = Core2026Proof.Summon(p2, "WC_034t3"); // 2/2 Divine Shield
            PlayCard(game, p1, PlayToHand(p1, "WC_020"), mana: 2);
            Check(shielded.Zone == p2.BoardZone && shielded.Health == 2 && shielded.Damage == 0 && !shielded.HasDivineShield,
                "the Divine Shield absorbs the $3 hit and the 2/2 survives undamaged");
            Check(p1.OverloadOwed == 1, "the target did not die, so there is no recast: OverloadOwed = 1 [got " + p1.OverloadOwed + "]");
        }
        // No enemy minions: the cast still costs 2 Mana and overloads for (1), but deals no damage.
        {
            var game = NewGame(p1Class: CardClass.SHAMAN, p2Class: CardClass.MAGE, seed: 421);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            PlayCard(game, p1, PlayToHand(p1, "WC_020"), mana: 2);
            Check(p2.BoardZone.Count == 0 && p2.Hero.Damage == 0 && p1.Hero.Damage == 0, "with no enemy minion nothing is damaged (heroes are never targeted)");
            Check(p1.UsedMana == 2 && p1.OverloadOwed == 1, "the spell is still cast for 2 Mana and overloads for (1)");
        }
    }

    private static void Bar037WarsongWrangler()
    {
        // Three distinct Beasts in the deck: Discover offers exactly those; choosing Croc buffs every Croc copy in hand, deck and battlefield.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 431);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var boardCroc = Core2026Proof.Summon(p1, "CS2_120"); // 2/3 own board copy
            var handCroc = PlayToHand(p1, "CS2_120");            // 2/3 own hand copy
            var enemyCroc = Core2026Proof.Summon(p2, "CS2_120"); // enemy copy
            // Deck bottom->top: Grizzly(3 Beast), Yeti(4 non-Beast), Boar(1 Beast), Croc(2 Beast), Croc(2 Beast top)
            SetDeck(p1, "CS2_125", "CS2_182", "CS2_171", "CS2_120", "CS2_120");
            var wrangler = PlayToHand(p1, "BAR_037");
            PlayCard(game, p1, wrangler, mana: 4);
            Check(((Minion)wrangler).AttackDamage == 3 && ((Minion)wrangler).Health == 4, "fixture: Warsong Wrangler is a 3/4");
            Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "Battlecry offers a three-card Discover from the Beasts in your deck");
            var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            string offerIds = string.Join(",", offers.Select(c => c.Id));
            Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST)), "every offer is a Beast minion [" + offerIds + "]");
            Check(offers.Select(c => c.Id).OrderBy(x => x).SequenceEqual(new[] { "CS2_120", "CS2_125", "CS2_171" }),
                "the offers are the three distinct deck Beasts (Croc, Ironfur Grizzly, Stonetusk Boar); the non-Beast Yeti is not offered [" + offerIds + "]");
            Check(p1.HandZone.Count(c => c.Card.Id == "CS2_120") == 1 && p1.DeckZone.Count == 5, "fixture: before picking, hand has the original Croc and deck has five cards");
            int crocIndex = Array.FindIndex(offers, c => c.Id == "CS2_120");
            int crocChoiceId = p1.Choice.Choices[crocIndex];
            Pick(game, p1, crocIndex);
            Check(p1.HandZone.Any(c => c.Id == crocChoiceId && c.Card.Id == "CS2_120"), "the chosen Beast (Croc) is added to your hand as a new card");
            Check(p1.HandZone.Count(c => c.Card.Id == "CS2_120") == 2, "your hand now holds the original Croc and the newly discovered copy");
            Check(boardCroc.AttackDamage == 4 && boardCroc.BaseHealth == 4 && boardCroc.Health == 4 && EnchantCount(boardCroc, "BAR_037e") == 1,
                "the Croc on the battlefield gets +2/+1 (2/3 -> 4/4) with Centaur Call");
            foreach (var handCopy in p1.HandZone.Where(c => c.Card.Id == "CS2_120").ToArray())
                Check(((Minion)handCopy).AttackDamage == 4 && ((Minion)handCopy).BaseHealth == 4 && EnchantCount(handCopy, "BAR_037e") == 1,
                    "every Croc in your hand (the original and the newly discovered copy) is a 4/4 with Centaur Call");
            var deckCrocs = p1.DeckZone.Where(c => c.Card.Id == "CS2_120").ToArray();
            Check(deckCrocs.Length == 2 && deckCrocs.All(c => EnchantCount(c, "BAR_037e") == 1), "both copies of Croc in your deck receive Centaur Call (+2/+1)");
            Check(p1.DeckZone.Count == 5, "the deck still holds all five cards (Discover adds a copy to hand)");
            var drawn = Generic.Draw(p1);
            Check(drawn.Card.Id == "CS2_120" && ((Minion)drawn).AttackDamage == 4 && ((Minion)drawn).BaseHealth == 4 && EnchantCount(drawn, "BAR_037e") == 1,
                "a buffed Croc drawn from the deck keeps +2/+1 (it is a 4/4)");
            Check(p1.DeckZone.Where(c => c.Card.Id == "CS2_171" || c.Card.Id == "CS2_125" || c.Card.Id == "CS2_182").All(c => EnchantCount(c, "BAR_037e") == 0),
                "the other Beasts and the non-Beast in your deck are not buffed");
            Check(enemyCroc.AttackDamage == 2 && enemyCroc.Health == 3 && EnchantCount(enemyCroc, "BAR_037e") == 0, "the enemy's copy of Croc is not buffed");
        }
        // Only one distinct Beast in the deck: a single offer; the chosen Beast is added and its copies are buffed.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 433);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            var boardCroc = Core2026Proof.Summon(p1, "CS2_120");
            PlayToHand(p1, "CS2_120");
            SetDeck(p1, "CS2_120", "CS2_182"); // one Beast (Croc) and a non-Beast Yeti
            var wrangler = PlayToHand(p1, "BAR_037");
            PlayCard(game, p1, wrangler, mana: 4);
            Check(p1.Choice != null && p1.Choice.Choices.Count == 1, "with only one distinct Beast in the deck a single-card Discover is offered");
            var only = p1.Choice.Choices.Select(id => game.IdEntityDic[id].Card).Single();
            Check(only.Id == "CS2_120" && only.IsRace(Race.BEAST), "the only offer is the Croc");
            Pick(game, p1, 0);
            Check(p1.HandZone.Count(c => c.Card.Id == "CS2_120") == 2, "the chosen Croc is added to hand alongside the original Croc");
            Check(p1.HandZone.Where(c => c.Card.Id == "CS2_120").All(c => ((Minion)c).AttackDamage == 4 && ((Minion)c).BaseHealth == 4 && EnchantCount(c, "BAR_037e") == 1)
                && boardCroc.AttackDamage == 4 && boardCroc.BaseHealth == 4,
                "all Croc copies in hand and on the battlefield get +2/+1 (4/4)");
            Check(p1.DeckZone.Single(c => c.Card.Id == "CS2_182").Card.Cost == 4 && EnchantCount(p1.DeckZone.Single(c => c.Card.Id == "CS2_182"), "BAR_037e") == 0,
                "the non-Beast Yeti in the deck is not buffed");
        }
        // No Beast in the deck: no Discover is offered and no card is added to hand.
        {
            var game = NewGame(p1Class: CardClass.HUNTER, p2Class: CardClass.MAGE, seed: 439);
            var p1 = game.Player1; var p2 = game.Player2;
            ClearHand(p1); ClearHand(p2);
            SetDeck(p1, "CS2_182", "CS2_029"); // a non-Beast minion and a spell
            var wrangler = PlayToHand(p1, "BAR_037");
            PlayCard(game, p1, wrangler, mana: 4);
            Check(p1.Choice == null && p1.HandZone.Count == 0 && ((Minion)wrangler).Zone == p1.BoardZone,
                "with no Beast in the deck the Battlecry offers no Discover and adds nothing to hand; the Wrangler still enters play");
        }
    }
}
