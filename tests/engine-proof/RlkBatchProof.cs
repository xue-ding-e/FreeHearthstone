using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// Runtime proofs for WildRlkBatch: the March of the Lich King (RETURN_OF_THE_LICH_KING, 1776) cards that build on
/// existing shared primitives (Undead, Reborn, Manathirst, Overload, Deathrattle grants, damage, healing, adaptive
/// cost and the "friendly Undead died after your last turn" history window). Each scenario checks the printed data,
/// the positive effect and, where the text is conditional, the negative branch.
/// </summary>
internal static class RlkBatchProof
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("rlk batch: " + message);
    }

    private static string[] Deck(params string[] ids) => Enumerable.Repeat(ids[0], 30).ToArray();

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null,
        bool enableCorpses = false)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, EnableCorpses = enableCorpses,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = (playerDeck ?? Deck("CS2_182")).Select(Cards.FromId).ToList(),
            Player2Deck = (opponentDeck ?? Deck("CS2_182")).Select(Cards.FromId).ToList(),
        });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) { p.HandZone.Remove(card); p.SetasideZone.Add(card); }
            p.BaseMana = 10;
            p.UsedMana = 0;
            p.TemporaryMana = 0;
        }
        return game;
    }

    private static void CheckIdentity(string id, int cost, int attack, int health, CardType type = CardType.MINION)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented, id + " is implemented");
        Check(card.Cost == cost && card.Type == type && (type != CardType.MINION || (card.ATK == attack && card.Health == health)),
            id + " printed cost/stats/type");
        Check(WildCatalog.IsConstructed(id), id + " is Wild deck legal");
    }

    private static bool HasEnchant(IPlayable entity, string enchantId) =>
        entity.AppliedEnchantments?.Any(e => e.Card.Id == enchantId) == true;

    /// <summary>Plays a hand card through the regular PLAY_CARD option without asserting Mana payment (alternate Health/Armor costs).</summary>
    private static void PlayForAlternateCost(Game g, Controller player, IPlayable card, ICharacter target = null)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + card.Card.Id);
        Check(g.Process(task), "legal play rejected: " + card.Card.Id);
    }

    /// <summary>Puts a fresh card at the bottom of the deck fixture (DeckZone.Add order is what Dredge offers).</summary>
    private static IPlayable ToDeck(Controller player, string id)
    {
        var card = Entity.FromCard(player, Cards.FromId(id));
        player.DeckZone.Add(card);
        return card;
    }

    /// <summary>Answers the single pending Dredge/decision choice (DecisionBattlecryTask) by option index.</summary>
    private static void AnswerDecision(Game g, int optionIndex, string what)
    {
        var decision = g.GetPendingDecisions().Single();
        Check(optionIndex < decision.Options.Count, what + ": option index in range");
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { decision.Options[optionIndex].OptionId }), out var why),
            what + ": choice accepted " + why);
    }

    /// <summary>Plays a Choose One spell choosing the given branch (1 = first option, 2 = second option).</summary>
    private static IPlayable PlayChoose(Game g, Controller p, string id, int branch, int baseMana = 10)
    {
        var source = Core2026Proof.Add(p, id);
        p.BaseMana = baseMana; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.ChooseOne == branch);
        Check(task != null, "legal choose-one play missing: " + id + " branch " + branch);
        Check(g.Process(task), "legal choose-one play rejected: " + id + " branch " + branch);
        return source;
    }

    /// <summary>Plays a hand card with a chosen permanent-mana count (for the negative side of Manathirst).</summary>
    private static IPlayable PlayAtMana(Game g, Controller p, string id, int baseMana, ICharacter target = null)
    {
        var source = Core2026Proof.Add(p, id);
        p.BaseMana = baseMana; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + id + " at " + baseMana + " mana");
        Check(g.Process(task), "legal play rejected: " + id + " at " + baseMana + " mana");
        return source;
    }

    /// <summary>Plays a friendly Undead on the controller's turn, kills it during the opponent's turn and returns to the controller.</summary>
    private static void KillFriendlyUndeadOnOpponentTurn(Game g, Controller p)
    {
        var undead = Core2026Proof.Summon(p, "RLK_070t");
        Check(undead.IsRace(Race.UNDEAD), "RLK_070t is an Undead");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn after ending the controller's turn");
        Core2026Proof.Kill(g, undead);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "controller's turn again");
    }

    internal static void Run()
    {
        ShatterskinGargoyle();
        InfectedPeasant();
        StreetSweeper();
        BrittleskinZombie();
        DrakkariEmbalmer();
        BoneFlinger();
        SilvermoonSentinel();
        DarKhanDrathir();
        SilverfuryStalwart();
        LingeringZombie();
        CryptKeeper();
        FoulEgg();
        ArcaneBolt();
        AmberWhelp();
        BloodiedKnight();
        SilvermoonArmorer();
        WailingBanshee();
        Invincible();
        DaringDrake();
        ForQuelThalas();
        SanguineSoldier();
        SealOfBlood();
        FeastAndFamine();
        ConjuredArrow();
        Bonecaller();
        ShadowWordUndeath();
        Arcsplitter();
        ArcaneWyrm();
        Rotgill();
        BlightbloodBerserker();
        UnlivingChampion();
        HarkenerOfDread();
        DeathweaverAura();
        ShadowSuffusion();
        NerubianFlyer();
        NoxiousInfiltrator();
        KnightOfTheDead();
        ShamblingChow();
        MarkOfScorn();
        FeldoreiWarband();
        UnleashFel();
        DealWithADevil();
        EversongPortal();
        SilvermoonFarstrider();
        MagistersApprentice();
        ArcaneDefenders();
        AnimateDead();
        EmbersOfStrength();
        RottingRodent();
        InfantryReanimator();
        SavageYmirjar();
        ShallowGrave();
        TwistedTether();
        SunfireSmithing();
        LastStand();
        InfectiousGhoul();
        ChitinousPlating();
        ArmsDealer();
        VrykulNecrolyte();
        UnendingSwarm();
        SpectralTrainee();
        JollyRoger();
        FrostfinChomper();
        Rake();
        NofinsImpossible();
        PlagueEruption();
        Fleshshaper();
        DarkfallenShadow();
        SunfuryClergy();
        TenaciousSanlayn();
        LorThemarTheron();
        DisruptiveSpellbreaker();
        FleshBehemoth();
        MindEater();
        HawkstriderRancher();
        Coroner();
        MeatGrinder();
        LightOfThePhoenix();
        BlazingPower();
        SunfuryChampion();
        GraveDigging();
        HighCultistBasaleph();
        Beetlemancy();
        Prescience();
        ColdStorage();
        Cannibalize();
        WalkingDead();
        SoulBarrage();
        NecroticMortician();
        PrismaticElemental();
        TheSunwell();
        Plaguespreader();
        NerubianVizier();
        UmbralGeist();
        FlightOfTheBronze();
        TearReality();
        LostExarch();
        FierceOutsider();
        BrutalAnnihilan();
        Wither();
        ElderNadox();
        KeeneyeSpotter();
        HopeOfQuelThalas();
        Drakuru();
        Liadrin();
        CrystalBroker();
        Whirlweaver();
        RottingNecromancer();
        RivendareHorsemen();
        SisterSvalna();
        CalamitysGrasp();
        StitchedCreation();
        LifeFromDeath();
        Felerin();
        ScourgeSupplies();
        AmorphousSlime();
        HalduronBrightwing();
        UndyingAllies();
        Shockspitter();
        Ransack();
        Zombeees();
        WretchedExile();
        DevourerOfSouls();
        HauntingNightmare();
        Vexallus();
        ScourgeTroll();
        ConcoctionPackage();
        PotionBelt();
        ArcaneQuiver();
        FelscaleEvoker();
        RimescaleSiren();
        Blightfang();
        ScourgeTamer();
        VengefulWalloper();
        ThePurator();
        TrainingSession();
        TranslocationInstructor();
        VastWisdom();
        BlazingTransmutation();
        FaithfulCompanions();
        Enchanter();
        FromDeOtherSide();
        EnergyShaper();
        BloodCrusader();
        AnubRekhan();
        Console.WriteLine("PASS rlk batch: 148 cards (RLK_029 RLK_070 RLK_104 RLK_113 RLK_119 RLK_123 RLK_518 RLK_539 RLK_602 RLK_650 RLK_651 RLK_833 RLK_843 RLK_915 RLK_926 RLK_955 RLK_957 RLK_592 RLK_916 RLK_918 RLK_921 RLK_922 RLK_923 RLK_804 RLK_813 RLK_815 RLK_542 RLK_548 RLK_550 RLK_551 RLK_552 RLK_554 RLK_909 RLK_910 RLK_956 RLK_529 NX2_021 NX2_024 RLK_206 RLK_208 RLK_209 RLK_211 RLK_819 RLK_826 RLK_543 RLK_544 RLK_812 RLK_960 RLK_216 RLK_531 RLK_535 RLK_536 RLK_537 RLK_600 RLK_601 RLK_653 RLK_656 RLK_824 RLK_867 RLK_652 NX2_002 NX2_006 NX2_007 NX2_012 NX2_016 NX2_017 NX2_027 NX2_051 RLK_219 RLK_220 RLK_593 RLK_607 RLK_830 RLK_845 RLK_970 RLK_951 RLK_120 RLK_603 RLK_605 RLK_609 RLK_829 RLK_832 RLK_654 RLK_553 NX2_009 NX2_020 RLK_532 RLK_534 RLK_116 RLK_547 RLK_590 RLK_831 RLK_834 RLK_914 RLK_917 NX2_001 NX2_032 RLK_207 RLK_212 RLK_655 RLK_658 RLK_827 RLK_828 RLK_913 RLK_924 RLK_221 NX2_003 NX2_018 NX2_034 RLK_816 NX2_005 NX2_011 NX2_025 RLK_215 RLK_533 RLK_540 RLK_820 RLK_823 RLK_825 NX2_004 NX2_013 RLK_210 RLK_538 RLK_822 RLK_541 RLK_912 RLK_568 RLK_570 RLK_571 RLK_572 RLK_569 RLK_817 NX2_026 NX2_035 RLK_225 RLK_821 RLK_213 NX2_023 NX2_029 RLK_950 RLK_546 NX2_008 NX2_015 RLK_952 RLK_911 RLK_545 RLK_927 RLK_659)");
    }

    // ------------------------------------------------------------------ NEUTRAL

    private static void ShatterskinGargoyle()
    {
        CheckIdentity("RLK_029", 6, 4, 6);
        var card = Cards.FromId("RLK_029");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "RLK_029 prints Undead, Taunt and Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_029");
        var gargoyle = p.BoardZone.Single(m => m.Card.Id == "RLK_029");
        Check(gargoyle.HasTaunt && gargoyle.AttackDamage == 4 && gargoyle.Health == 6, "RLK_029 enters as a 4/6 with Taunt");
        Core2026Proof.Kill(g, gargoyle);
        Check(p.Opponent.Hero.Damage == 4, "RLK_029 Deathrattle deals 4 damage to the only enemy (the enemy hero)");
    }

    private static void InfectedPeasant()
    {
        CheckIdentity("RLK_070", 2, 2, 1);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_070");
        var peasant = p.BoardZone.Single(m => m.Card.Id == "RLK_070");
        Core2026Proof.Kill(g, peasant);
        var token = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(token != null && token.AttackDamage == 2 && token.Health == 2 && token.Controller == p && token.IsRace(Race.UNDEAD),
            "RLK_070 Deathrattle summons the 2/2 Undead Peasant token");
    }

    private static void StreetSweeper()
    {
        CheckIdentity("RLK_104", 4, 2, 2);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        Core2026Proof.Play(g, p, "RLK_104");
        var sweeper = p.BoardZone.Single(m => m.Card.Id == "RLK_104");
        Check(sweeper.Damage == 0 && sweeper.Health == 2, "RLK_104 Battlecry does not damage itself");
        Check(ally.Damage == 2 && enemy.Damage == 2, "RLK_104 Battlecry deals 2 damage to all other minions");
        Check(wisp.Zone == p.Opponent.GraveyardZone, "RLK_104 kills a 1-Health minion");
    }

    private static void BrittleskinZombie()
    {
        CheckIdentity("RLK_113", 3, 4, 3);
        Check(Cards.FromId("RLK_113").IsRace(Race.UNDEAD), "RLK_113 prints Undead");
        var ownTurn = NewGame(CardClass.WARRIOR);
        var a = ownTurn.Player1;
        Core2026Proof.Play(ownTurn, a, "RLK_113");
        Core2026Proof.Kill(ownTurn, a.BoardZone.Single(m => m.Card.Id == "RLK_113"));
        Check(a.Opponent.Hero.Damage == 0, "RLK_113 deals nothing when it dies on its controller's turn");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_113");
        var zombie = p.BoardZone.Single(m => m.Card.Id == "RLK_113");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn");
        Core2026Proof.Kill(g, zombie);
        Check(p.Opponent.Hero.Damage == 3, "RLK_113 Deathrattle deals 3 damage to the opponent on their turn");
        Check(p.Hero.Damage == 0, "RLK_113 never damages its own hero");
    }

    private static void DrakkariEmbalmer()
    {
        CheckIdentity("RLK_119", 3, 3, 4);
        Check(Cards.FromId("RLK_119").IsRace(Race.UNDEAD), "RLK_119 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.Play(g, p, "RLK_119", ally);
        Check(ally[GameTag.REBORN] == 1 && ally[GameTag.HAS_BEEN_REBORN] == 0, "RLK_119 Battlecry gives the friendly Undead Reborn");
        Core2026Proof.Kill(g, ally);
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(reborn != null && reborn != ally && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "the granted Reborn returns the Undead as a 1-Health copy");

        var empty = NewGame(CardClass.WARRIOR);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "RLK_119");
        Check(q.BoardZone.Any(m => m.Card.Id == "RLK_119"), "RLK_119 is playable without an Undead on the board");
    }

    private static void BoneFlinger()
    {
        CheckIdentity("RLK_123", 2, 2, 3);
        Check(Cards.FromId("RLK_123").IsRace(Race.UNDEAD), "RLK_123 prints Undead");

        var negative = NewGame(CardClass.WARRIOR);
        var q = negative.Player1;
        Core2026Proof.Play(negative, q, "RLK_123", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 0, "RLK_123 deals nothing without a qualifying Undead death");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        KillFriendlyUndeadOnOpponentTurn(g, p);
        Core2026Proof.Play(g, p, "RLK_123", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "RLK_123 deals 2 after a friendly Undead died after the last turn");
    }

    private static void SilvermoonSentinel()
    {
        CheckIdentity("RLK_518", 3, 2, 5);
        var card = Cards.FromId("RLK_518");
        Check(card[GameTag.TAUNT] == 1 && card[(GameTag)2498] == 8, "RLK_518 prints Taunt and Manathirst (8)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_518", 7);
        var plain = q.BoardZone.Single(m => m.Card.Id == "RLK_518");
        Check(plain.AttackDamage == 2 && plain.Health == 5 && plain.HasTaunt && !plain.HasDivineShield,
            "RLK_518 gets no Manathirst bonus at 7 mana");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayAtMana(g, p, "RLK_518", 8);
        var buffed = p.BoardZone.Single(m => m.Card.Id == "RLK_518");
        Check(buffed.AttackDamage == 4 && buffed.Health == 7 && buffed.HasTaunt && buffed.HasDivineShield,
            "RLK_518 Manathirst (8) grants +2/+2 and Divine Shield (atk=" + buffed.AttackDamage + ", hp=" + buffed.Health
            + ", taunt=" + buffed.HasTaunt + ", ds=" + buffed.HasDivineShield + ")");
    }

    private static void DarKhanDrathir()
    {
        CheckIdentity("RLK_539", 7, 6, 6);
        var card = Cards.FromId("RLK_539");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.LIFESTEAL] == 1, "RLK_539 prints Undead and Lifesteal");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_539");
        var darKhan = p.BoardZone.Single(m => m.Card.Id == "RLK_539");
        Check(p.Opponent.Hero.Damage == 0, "RLK_539 does not fire before the end of the turn");
        p.Hero.Damage = 4;
        Core2026Proof.End(g);
        Check(p.Opponent.Hero.Damage == 6, "RLK_539 deals 6 damage to the enemy hero at the end of your turn");
        Check(p.Hero.Damage == 0, "RLK_539 Lifesteal restores 6 Health to your hero");
        Check(darKhan.Zone == p.BoardZone, "RLK_539 stays in play");
    }

    private static void SilverfuryStalwart()
    {
        CheckIdentity("RLK_602", 6, 4, 8);
        var card = Cards.FromId("RLK_602");
        Check(card[GameTag.RUSH] == 1 && card[BonusEffects.Elusive] == 1 && card[GameTag.TAUNT] == 1,
            "RLK_602 prints Rush, Elusive and Taunt");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_602");
        var stalwart = p.BoardZone.Single(m => m.Card.Id == "RLK_602");
        Check(stalwart.HasTaunt && stalwart.IsRush && !stalwart.IsExhausted && stalwart[BonusEffects.Elusive] == 1,
            "RLK_602 enters as a 4/8 with Taunt and Rush ready, and keeps Elusive");
    }

    private static void LingeringZombie()
    {
        CheckIdentity("RLK_650", 1, 1, 1);
        Check(Cards.FromId("RLK_650").IsRace(Race.UNDEAD), "RLK_650 prints Undead");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_650");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_650"));
        var disarmed = p.BoardZone.SingleOrDefault(m => m.Card.Name == "Disarmed Zombie");
        Check(disarmed != null && disarmed.AttackDamage == 1 && disarmed.Health == 1 && disarmed.IsRace(Race.UNDEAD),
            "RLK_650 Deathrattle summons a 1/1 Disarmed Zombie");
        Core2026Proof.Kill(g, disarmed);
        var unarmed = p.BoardZone.SingleOrDefault(m => m.Card.Name == "Unarmed Zombie");
        Check(unarmed != null && unarmed.AttackDamage == 1 && unarmed.Health == 1 && unarmed.Card.Id == "RLK_650t2",
            "the Disarmed Zombie's own Deathrattle summons a 1/1 Unarmed Zombie");
        Core2026Proof.Kill(g, unarmed);
        Check(p.BoardZone.Count == 0, "the chain ends at the 1/1 Unarmed Zombie");
    }

    private static void CryptKeeper()
    {
        CheckIdentity("RLK_651", 8, 4, 6);
        var card = Cards.FromId("RLK_651");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_651 prints Undead and Taunt");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "RLK_651");
        g.AuraUpdate();
        Check(held.Cost == 8, "RLK_651 costs 8 with no Armor");
        p.Hero.Armor = 3;
        g.AuraUpdate();
        Check(held.Cost == 5, "RLK_651 costs (1) less per Armor (3 Armor -> 5)");
        p.Hero.Armor = 10;
        g.AuraUpdate();
        Check(held.Cost == 0, "RLK_651 cost is floored at 0 when Armor exceeds its Cost");
        Core2026Proof.PlayEntity(g, p, held);
        var keeper = p.BoardZone.Single(m => m.Card.Id == "RLK_651");
        Check(keeper.AttackDamage == 4 && keeper.Health == 6 && keeper.HasTaunt, "RLK_651 enters as a 4/6 with Taunt");
    }

    private static void FoulEgg()
    {
        CheckIdentity("RLK_833", 1, 0, 2);
        Check(Cards.FromId("RLK_833").IsRace(Race.UNDEAD), "RLK_833 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_833");
        var egg = p.BoardZone.Single(m => m.Card.Id == "RLK_833");
        Check(egg.AttackDamage == 0 && egg.Health == 2, "RLK_833 enters as a 0/2");
        Core2026Proof.Kill(g, egg);
        var fowl = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_833t");
        Check(fowl != null && fowl.AttackDamage == 3 && fowl.Health == 3 && fowl.IsRace(Race.UNDEAD),
            "RLK_833 Deathrattle summons the 3/3 Foul Fowl");
    }

    private static void ArcaneBolt()
    {
        CheckIdentity("RLK_843", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_843")[(GameTag)2498] == 8, "RLK_843 prints Manathirst (8)");

        var low = NewGame(CardClass.MAGE);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_843", 7, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 2, "RLK_843 deals 2 damage below Manathirst (8)");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        PlayAtMana(g, p, "RLK_843", 8, enemy);
        Check(enemy.Damage == 3, "RLK_843 Manathirst (8) deals 3 damage instead");
        Check(p.Opponent.Hero.Damage == 0, "RLK_843 damages only its target");
    }

    private static void AmberWhelp()
    {
        CheckIdentity("RLK_915", 3, 3, 3);
        Check(Cards.FromId("RLK_915").IsRace(Race.DRAGON), "RLK_915 prints Dragon");

        var negative = NewGame(CardClass.WARRIOR);
        var q = negative.Player1;
        Core2026Proof.Play(negative, q, "RLK_915", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 0, "RLK_915 deals nothing without a Dragon in hand");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Add(p, "RLK_916");
        Core2026Proof.Play(g, p, "RLK_915", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "RLK_915 deals 3 damage while holding a Dragon");
    }

    private static void BloodiedKnight()
    {
        CheckIdentity("RLK_926", 3, 4, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_926");
        Check(p.Hero.Damage == 0, "RLK_926 does not damage your hero immediately");
        Core2026Proof.End(g);
        Check(p.Hero.Damage == 2, "RLK_926 deals 2 damage to your hero at the end of your turn");
    }

    private static void SilvermoonArmorer()
    {
        CheckIdentity("RLK_955", 4, 4, 4);
        var card = Cards.FromId("RLK_955");
        Check(card[GameTag.RUSH] == 1 && card[(GameTag)2498] == 7, "RLK_955 prints Rush and Manathirst (7)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_955", 6);
        var plain = q.BoardZone.Single(m => m.Card.Id == "RLK_955");
        Check(plain.AttackDamage == 4 && plain.Health == 4 && plain.IsRush && !plain.IsExhausted,
            "RLK_955 is a 4/4 with Rush ready and no Manathirst bonus at 6 mana");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayAtMana(g, p, "RLK_955", 7);
        var buffed = p.BoardZone.Single(m => m.Card.Id == "RLK_955");
        Check(buffed.AttackDamage == 6 && buffed.Health == 6 && buffed.IsRush && !buffed.IsExhausted,
            "RLK_955 Manathirst (7) grants +2/+2 and keeps Rush");
    }

    private static void WailingBanshee()
    {
        CheckIdentity("RLK_957", 1, 2, 1);
        Check(Cards.FromId("RLK_957").IsRace(Race.UNDEAD), "RLK_957 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var undead = Core2026Proof.Summon(p, "RLK_070t");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_957");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_957"));
        Check(undead.AttackDamage == 4 && undead.Health == 3, "RLK_957 Deathrattle gives the friendly Undead +2/+1");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "RLK_957 does not buff a non-Undead friendly minion");
    }

    private static void Invincible()
    {
        CheckIdentity("RLK_592", 8, 5, 5);
        var card = Cards.FromId("RLK_592");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.REBORN] == 1 && card[GameTag.BATTLECRY] == 1
            && card[GameTag.DEATHRATTLE] == 1, "RLK_592 prints Undead, Reborn, Battlecry and Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var undead = Core2026Proof.Summon(p, "RLK_070t");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_592");
        Check(undead.AttackDamage == 7 && undead.Health == 7 && undead.HasTaunt,
            "RLK_592 Battlecry gives another random friendly Undead +5/+5 and Taunt");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && !yeti.HasTaunt,
            "RLK_592 does not buff a non-Undead friendly minion");
        var invincible = p.BoardZone.Single(m => m.Card.Id == "RLK_592");
        Check(invincible.AttackDamage == 5 && invincible.Health == 5 && invincible[GameTag.REBORN] == 1,
            "RLK_592 enters as a 5/5 with Reborn");
        Core2026Proof.Kill(g, invincible);
        Check(undead.AttackDamage == 12 && undead.Health == 12 && undead.HasTaunt,
            "RLK_592 Deathrattle gives another random friendly Undead +5/+5 and Taunt");
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_592");
        Check(reborn != null && reborn.AttackDamage == 5 && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "RLK_592 Reborn returns it as a 5/1 copy");
    }

    // ------------------------------------------------------------------ PALADIN

    private static void DaringDrake()
    {
        CheckIdentity("RLK_916", 4, 4, 4);
        var card = Cards.FromId("RLK_916");
        Check(card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1,
            "RLK_916 prints Dragon, Rush and Battlecry");

        var low = NewGame(CardClass.PALADIN);
        var q = low.Player1;
        Core2026Proof.Play(low, q, "RLK_916");
        var plain = q.BoardZone.Single(m => m.Card.Id == "RLK_916");
        Check(plain.AttackDamage == 4 && plain.Health == 4 && plain.IsRush && !plain.IsExhausted,
            "RLK_916 is a 4/4 with Rush ready without a Dragon in hand");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Add(p, "RLK_915");
        Core2026Proof.Play(g, p, "RLK_916");
        var drake = p.BoardZone.Single(m => m.Card.Id == "RLK_916");
        Check(drake.AttackDamage == 5 && drake.Health == 5 && drake.IsRush,
            "RLK_916 gains +1/+1 while holding a Dragon");
    }

    private static void ForQuelThalas()
    {
        CheckIdentity("RLK_918", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_918", ally);
        Check(ally.AttackDamage == 7 && ally.Health == 5 && HasEnchant(ally, "RLK_918e"),
            "RLK_918 gives the friendly minion +3 Attack only");
        Check(p.Hero.AttackDamage == 2 && HasEnchant(p.Hero, "RLK_918e2"), "RLK_918 gives your hero +2 Attack this turn");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "RLK_918 hero Attack bonus expires at the end of the turn");
        Check(ally.AttackDamage == 7, "RLK_918 minion Attack bonus is permanent");
    }

    private static void SanguineSoldier()
    {
        CheckIdentity("RLK_921", 1, 2, 1);
        var card = Cards.FromId("RLK_921");
        Check(card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.BATTLECRY] == 1, "RLK_921 prints Divine Shield and Battlecry");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_921");
        var soldier = p.BoardZone.Single(m => m.Card.Id == "RLK_921");
        Check(soldier.AttackDamage == 2 && soldier.Health == 1 && soldier.HasDivineShield, "RLK_921 enters as a 2/1 with Divine Shield");
        Check(p.Hero.Damage == 2 && p.Hero.Health == 28, "RLK_921 Battlecry deals 2 damage to your hero");
    }

    private static void SealOfBlood()
    {
        CheckIdentity("RLK_922", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_922", ally);
        Check(ally.AttackDamage == 7 && ally.Health == 8 && ally.HasDivineShield && HasEnchant(ally, "RLK_922e"),
            "RLK_922 gives the target +3/+3 and Divine Shield");
        Check(p.Hero.Damage == 3 && p.Hero.Health == 27, "RLK_922 deals 3 damage to your hero");
    }

    private static void FeastAndFamine()
    {
        CheckIdentity("RLK_923", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_923")[(GameTag)2498] == 4, "RLK_923 prints Manathirst (4)");

        var low = NewGame(CardClass.PALADIN);
        var q = low.Player1;
        q.Hero.Damage = 3;
        PlayAtMana(low, q, "RLK_923", 3);
        Check(q.Hero.AttackDamage == 3 && !q.Hero.HasLifeSteal, "RLK_923 gives +3 Attack this turn with no Lifesteal below Manathirst (4)");
        Check(low.Process(HeroAttackTask.Any(q, q.Opponent.Hero)), "RLK_923 hero attack accepted");
        Check(q.Opponent.Hero.Damage == 3, "RLK_923 hero deals 3 damage");
        Check(q.Hero.Damage == 3, "RLK_923 without Manathirst heals nothing");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        p.Hero.Damage = 3;
        PlayAtMana(g, p, "RLK_923", 4);
        Check(p.Hero.AttackDamage == 3 && p.Hero.HasLifeSteal && HasEnchant(p.Hero, "RLK_923e3"),
            "RLK_923 Manathirst (4) also grants Lifesteal this turn");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "RLK_923 hero attack accepted with Lifesteal");
        Check(p.Opponent.Hero.Damage == 3, "RLK_923 hero deals 3 damage with Lifesteal active");
        Check(p.Hero.Damage == 0, "RLK_923 Lifesteal restores 3 Health to your hero");
    }

    // ------------------------------------------------------------------ HUNTER

    private static void ConjuredArrow()
    {
        CheckIdentity("RLK_804", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_804")[(GameTag)2498] == 6, "RLK_804 prints Manathirst (6)");

        var low = NewGame(CardClass.HUNTER);
        var q = low.Player1;
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182");
        int deckBefore = q.DeckZone.Count;
        PlayAtMana(low, q, "RLK_804", 5, enemy);
        Check(enemy.Damage == 2, "RLK_804 deals 2 damage to the chosen minion");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == deckBefore, "RLK_804 draws nothing below Manathirst (6)");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int deck = p.DeckZone.Count;
        PlayAtMana(g, p, "RLK_804", 6, target);
        Check(target.Damage == 2, "RLK_804 still deals 2 damage at Manathirst (6)");
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck - 2, "RLK_804 Manathirst (6) draws 2 cards");
    }

    // ------------------------------------------------------------------ PRIEST

    private static void Bonecaller()
    {
        CheckIdentity("RLK_813", 4, 2, 5);
        var card = Cards.FromId("RLK_813");
        Check(card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_813 prints Taunt and Deathrattle");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var fallen = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.Kill(g, fallen);
        Core2026Proof.Play(g, p, "RLK_813");
        var caller = p.BoardZone.Single(m => m.Card.Id == "RLK_813");
        Check(caller.HasTaunt && caller.AttackDamage == 2 && caller.Health == 5, "RLK_813 enters as a 2/5 with Taunt");
        Core2026Proof.Kill(g, caller);
        var revived = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(revived != null && revived.AttackDamage == 2 && revived.Health == 2 && revived.Controller == p,
            "RLK_813 Deathrattle resurrects a friendly Undead that died this game");

        var empty = NewGame(CardClass.PRIEST);
        var q = empty.Player1;
        var other = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Kill(empty, other);
        Core2026Proof.Play(empty, q, "RLK_813");
        Core2026Proof.Kill(empty, q.BoardZone.Single(m => m.Card.Id == "RLK_813"));
        Check(q.BoardZone.Count == 0, "RLK_813 resurrects nothing when no friendly Undead died");
    }

    private static void ShadowWordUndeath()
    {
        CheckIdentity("RLK_815", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_815");
        Check(p.Opponent.Hero.Damage == 2 && enemyMinion.Damage == 2 && p.Hero.Damage == 0,
            "RLK_815 deals 2 damage to all enemies only");

        var boosted = NewGame(CardClass.PRIEST);
        var b = boosted.Player1;
        var undead = Core2026Proof.Summon(b, "RLK_070t");
        var enemy = Core2026Proof.Summon(b.Opponent, "CS2_182");
        Core2026Proof.End(boosted);
        Core2026Proof.Kill(boosted, undead);
        Core2026Proof.End(boosted);
        Core2026Proof.Play(boosted, b, "RLK_815");
        Check(b.Opponent.Hero.Damage == 4 && enemy.Damage == 4, "RLK_815 deals 2 more after a friendly Undead died after the last turn");
        Check(b.Hero.Damage == 0, "RLK_815 still leaves friendly characters untouched");
    }

    // ------------------------------------------------------------------ MAGE

    private static void Arcsplitter()
    {
        CheckIdentity("RLK_542", 3, 3, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_542");
        var splitter = p.BoardZone.Single(m => m.Card.Id == "RLK_542");
        Core2026Proof.Kill(g, splitter);
        var bolts = p.HandZone.Where(h => h.Card.Id == "RLK_843").ToArray();
        Check(p.HandZone.Count == 2 && bolts.Length == 2 && bolts.All(h => h.Cost == 1),
            "RLK_542 Deathrattle adds two 1-Cost Arcane Bolts to hand");
    }

    private static void ArcaneWyrm()
    {
        CheckIdentity("RLK_548", 1, 1, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_548");
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_548"), "RLK_548 enters play");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "RLK_843" && p.HandZone.Single().Cost == 1,
            "RLK_548 Battlecry adds an Arcane Bolt to hand");
    }

    // ------------------------------------------------------------------ SHAMAN

    private static void Rotgill()
    {
        CheckIdentity("RLK_550", 5, 3, 6);
        Check(Cards.FromId("RLK_550").IsRace(Race.UNDEAD), "RLK_550 prints Undead");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        Core2026Proof.Play(g, p, "RLK_550");
        var rotgill = p.BoardZone.Single(m => m.Card.Id == "RLK_550");
        Check(HasEnchant(yeti, "RLK_550e") && HasEnchant(wisp, "RLK_550e"),
            "RLK_550 Battlecry gives your other minions the Deathwatch Deathrattle");
        Check(!HasEnchant(rotgill, "RLK_550e"), "RLK_550 does not enchant itself");
        Core2026Proof.Kill(g, yeti);
        Check(rotgill.AttackDamage == 4 && rotgill.Health == 7, "Deathwatch gives Rotgill +1/+1");
        Check(wisp.AttackDamage == 2 && wisp.Health == 2, "Deathwatch gives the other surviving friendly minion +1/+1");
    }

    private static void BlightbloodBerserker()
    {
        CheckIdentity("RLK_551", 7, 3, 8);
        var card = Cards.FromId("RLK_551");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.LIFESTEAL] == 1
            && card[GameTag.REBORN] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "RLK_551 prints Undead, Taunt, Lifesteal, Reborn and Deathrattle");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_551");
        var berserker = p.BoardZone.Single(m => m.Card.Id == "RLK_551");
        Check(berserker.HasTaunt && berserker.AttackDamage == 3 && berserker.Health == 8 && berserker.HasLifeSteal,
            "RLK_551 enters as a 3/8 with Taunt and Lifesteal");
        Core2026Proof.Kill(g, berserker);
        Check(p.Opponent.Hero.Damage == 3, "RLK_551 Deathrattle deals 3 damage to the random enemy (hero)");
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_551");
        Check(reborn != null && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "RLK_551 Reborn returns it as a 3/1 copy");
    }

    private static void UnlivingChampion()
    {
        CheckIdentity("RLK_552", 3, 3, 2);
        Check(Cards.FromId("RLK_552").IsRace(Race.UNDEAD), "RLK_552 prints Undead");

        var negative = NewGame(CardClass.SHAMAN);
        var q = negative.Player1;
        Core2026Proof.Play(negative, q, "RLK_552");
        Check(q.BoardZone.Count == 1 && !q.BoardZone.Any(m => m.Card.Id == "RLK_909t"),
            "RLK_552 summons no Zombies without a qualifying Undead death");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        KillFriendlyUndeadOnOpponentTurn(g, p);
        Core2026Proof.Play(g, p, "RLK_552");
        var zombies = p.BoardZone.Where(m => m.Card.Id == "RLK_909t").ToArray();
        Check(zombies.Length == 2 && zombies.All(z => z.AttackDamage == 3 && z.Health == 2 && z.Controller == p),
            "RLK_552 Battlecry summons two 3/2 Zombies after a friendly Undead died after the last turn");
    }

    private static void HarkenerOfDread()
    {
        CheckIdentity("RLK_554", 5, 2, 2);
        var card = Cards.FromId("RLK_554");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.REBORN] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "RLK_554 prints Undead, Taunt, Reborn and Deathrattle");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_554");
        var harkener = p.BoardZone.Single(m => m.Card.Id == "RLK_554");
        Check(harkener.HasTaunt && harkener.AttackDamage == 2 && harkener.Health == 2, "RLK_554 enters as a 2/2 with Taunt");
        Core2026Proof.Kill(g, harkener);
        var specter = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_554t");
        Check(specter != null && specter.AttackDamage == 4 && specter.Health == 4 && specter.HasTaunt && specter.IsRace(Race.UNDEAD),
            "RLK_554 Deathrattle summons the 4/4 Drakkari Specter with Taunt");
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_554");
        Check(reborn != null && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "RLK_554 Reborn returns it as a 2/1 copy");
    }

    private static void DeathweaverAura()
    {
        CheckIdentity("RLK_909", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_909")[GameTag.OVERLOAD] == 1, "RLK_909 prints Overload (1)");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_909", ally);
        Check(p.OverloadOwed == 1, "RLK_909 Overload (1) is owed for next turn");
        Check(HasEnchant(ally, "RLK_909e"), "RLK_909 gives the target minion the Voodoo Be With You Deathrattle");
        Core2026Proof.Kill(g, ally);
        var zombies = p.BoardZone.Where(m => m.Card.Id == "RLK_909t").ToArray();
        Check(zombies.Length == 2 && zombies.All(z => z.AttackDamage == 3 && z.Health == 2 && z.Controller == p),
            "RLK_909 Deathrattle summons two 3/2 Zombies");
    }

    private static void ShadowSuffusion()
    {
        CheckIdentity("RLK_910", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        Core2026Proof.Play(g, p, "RLK_910");
        Check(HasEnchant(yeti, "RLK_910e") && HasEnchant(wisp, "RLK_910e"),
            "RLK_910 gives each friendly minion the Mojo Missile Deathrattle");
        Core2026Proof.Kill(g, yeti);
        Check(p.Opponent.Hero.Damage == 3, "RLK_910 Deathrattle deals 3 damage to the only enemy (hero)");
        Core2026Proof.Kill(g, wisp);
        Check(p.Opponent.Hero.Damage == 6, "each friendly minion carries its own Mojo Missile");
    }

    private static void NerubianFlyer()
    {
        CheckIdentity("RLK_956", 2, 2, 3);
        Check(Cards.FromId("RLK_956").IsRace(Race.UNDEAD), "RLK_956 prints Undead");

        var negative = NewGame(CardClass.DRUID);
        var q = negative.Player1;
        Core2026Proof.Play(negative, q, "RLK_956");
        Check(q.BoardZone.Count == 1 && !q.BoardZone.Any(m => m.Card.Id == "RLK_956t"),
            "RLK_956 summons no Nerubian without a qualifying Undead death");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        KillFriendlyUndeadOnOpponentTurn(g, p);
        Core2026Proof.Play(g, p, "RLK_956");
        var nerubian = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_956t");
        Check(nerubian != null && nerubian.AttackDamage == 2 && nerubian.Health == 2 && nerubian.Controller == p,
            "RLK_956 Battlecry summons a 2/2 Nerubian Skitterer after a friendly Undead died after the last turn");
    }

    // ------------------------------------------------------------------ ROGUE

    private static void NoxiousInfiltrator()
    {
        CheckIdentity("RLK_529", 4, 2, 5);
        Check(Cards.FromId("RLK_529")[GameTag.POISONOUS] == 1, "RLK_529 prints Poisonous");

        var negative = NewGame(CardClass.ROGUE);
        var q = negative.Player1;
        var target0 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(negative, q, "RLK_529", target0);
        Check(target0.Damage == 0, "RLK_529 deals nothing without a qualifying Undead death");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        KillFriendlyUndeadOnOpponentTurn(g, p);
        Core2026Proof.Play(g, p, "RLK_529", target);
        Check(target.Damage == 1, "RLK_529 deals 1 damage to the chosen minion after a friendly Undead died after the last turn");
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_529" && m[GameTag.POISONOUS] == 1), "RLK_529 keeps Poisonous");
    }

    // ------------------------------------------------------------------ NX2 mini-set

    private static void KnightOfTheDead()
    {
        CheckIdentity("NX2_021", 3, 5, 5);
        var card = Cards.FromId("NX2_021");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1 && card[(GameTag)2498] == 7,
            "NX2_021 prints Undead, Battlecry and Manathirst (7)");

        var low = NewGame(CardClass.PALADIN);
        var q = low.Player1;
        PlayAtMana(low, q, "NX2_021", 6);
        Check(q.Hero.Damage == 5 && q.Hero.Health == 25, "NX2_021 deals 5 damage to your hero below Manathirst (7)");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        p.Hero.Damage = 3;
        PlayAtMana(g, p, "NX2_021", 7);
        Check(p.Hero.Damage == 0 && p.Hero.Health == 30, "NX2_021 Manathirst (7) restores 5 Health to your hero instead");
        var knight = p.BoardZone.Single(m => m.Card.Id == "NX2_021");
        Check(knight.AttackDamage == 5 && knight.Health == 5, "NX2_021 enters as a 5/5");
    }

    private static void ShamblingChow()
    {
        CheckIdentity("NX2_024", 1, 2, 3);
        var card = Cards.FromId("NX2_024");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "NX2_024 prints Undead, Rush and Deathrattle");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_024");
        var chow = p.BoardZone.Single(m => m.Card.Id == "NX2_024");
        Check(chow.AttackDamage == 2 && chow.Health == 3 && chow.IsRush && !chow.IsExhausted, "NX2_024 enters as a 2/3 with Rush ready");
        Core2026Proof.Kill(g, chow);
        Check(p.Hero.Damage == 4 && p.Hero.Health == 26, "NX2_024 Deathrattle deals 4 damage to your hero");
    }

    // ------------------------------------------------------------------ WAVE 2 — DEMON HUNTER

    private static void MarkOfScorn()
    {
        CheckIdentity("RLK_206", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER, Deck("CS2_029"));
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        yeti.Damage = 3;
        Core2026Proof.Play(g, p, "RLK_206");
        var drawn = p.HandZone.Single();
        Check(drawn.Card.Id == "CS2_029" && drawn.Zone == p.HandZone, "RLK_206 draws a card (Fireball)");
        Check(yeti.Zone == p.Opponent.GraveyardZone, "RLK_206 deals 4 damage to the lowest Health enemy (2-Health Yeti dies)");
        Check(p.Opponent.Hero.Damage == 0, "RLK_206 does not damage the higher-Health enemy hero");

        var minionGame = NewGame(CardClass.DEMONHUNTER);
        var q = minionGame.Player1;
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182");
        enemy.Damage = 3;
        Core2026Proof.Play(minionGame, q, "RLK_206");
        Check(q.HandZone.Single().Card.Id == "CS2_182", "RLK_206 draws a minion from a minion deck");
        Check(enemy.Damage == 3 && q.Opponent.Hero.Damage == 0, "RLK_206 deals no damage when the drawn card is a minion");
    }

    private static void FeldoreiWarband()
    {
        CheckIdentity("RLK_208", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER, Deck("CS2_029"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_208", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 4, "RLK_208 deals 4 damage to the target");
        var illidari = p.BoardZone.Where(m => m.Card.Id == "BT_036t").ToArray();
        Check(illidari.Length == 4 && illidari.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRush && m.Controller == p),
            "RLK_208 summons four 1/1 Illidari with Rush when the deck has no minions");

        var minionGame = NewGame(CardClass.DEMONHUNTER);
        var q = minionGame.Player1;
        Core2026Proof.Play(minionGame, q, "RLK_208", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 4, "RLK_208 still deals 4 damage with minions in the deck");
        Check(q.BoardZone.Count == 0, "RLK_208 summons no Illidari when the deck contains minions");
    }

    private static void UnleashFel()
    {
        CheckIdentity("RLK_209", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_209")[(GameTag)2498] == 6, "RLK_209 prints Manathirst (6)");

        var low = NewGame(CardClass.DEMONHUNTER);
        var q = low.Player1;
        q.Hero.Damage = 3;
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182");
        PlayAtMana(low, q, "RLK_209", 5);
        Check(q.Opponent.Hero.Damage == 1 && enemy.Damage == 1, "RLK_209 deals 1 damage to all enemies");
        Check(q.Hero.Damage == 3, "RLK_209 without Manathirst does not heal your hero");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        p.Hero.Damage = 3;
        PlayAtMana(g, p, "RLK_209", 6);
        Check(p.Opponent.Hero.Damage == 1, "RLK_209 still deals 1 damage to all enemies at Manathirst (6)");
        Check(p.Hero.Damage == 2, "RLK_209 Manathirst (6) Lifesteal restores 1 Health to your hero");
    }

    private static void DealWithADevil()
    {
        CheckIdentity("RLK_211", 5, 0, 0, CardType.SPELL);

        var g = NewGame(CardClass.DEMONHUNTER, Deck("CS2_029"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_211");
        var felfiends = p.BoardZone.Where(m => m.Card.Name == "Felfiend").ToArray();
        Check(felfiends.Length == 4 && felfiends.All(m => m.AttackDamage == 3 && m.Health == 3
            && m.HasLifeSteal && m.IsRace(Race.DEMON) && m.Controller == p),
            "RLK_211 summons four 3/3 Felfiends with Lifesteal when the deck has no minions");

        var minionGame = NewGame(CardClass.DEMONHUNTER);
        var q = minionGame.Player1;
        Core2026Proof.Play(minionGame, q, "RLK_211");
        var two = q.BoardZone.Where(m => m.Card.Name == "Felfiend").ToArray();
        Check(two.Length == 2 && two.All(m => m.AttackDamage == 3 && m.Health == 3 && m.HasLifeSteal),
            "RLK_211 summons two Felfiends when the deck contains minions");
    }

    // ------------------------------------------------------------------ WAVE 2 — HUNTER

    private static void EversongPortal()
    {
        CheckIdentity("RLK_819", 4, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.HUNTER);
        var q = plain.Player1;
        Core2026Proof.Play(plain, q, "RLK_819");
        var one = q.BoardZone.Where(m => m.Card.Id == "RLK_819t").ToArray();
        Check(one.Length == 1 && one[0].AttackDamage == 4 && one[0].Health == 4 && one[0].IsRush && one[0].IsRace(Race.BEAST),
            "RLK_819 summons one 4/4 Eversong Lynx with Rush without Spell Damage");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var kobold = Core2026Proof.Summon(p, "CS2_142");
        Check(p.CurrentSpellPower == 1, "Kobold Geomancer provides Spell Damage +1");
        Core2026Proof.Play(g, p, "RLK_819");
        var two = p.BoardZone.Where(m => m.Card.Id == "RLK_819t").ToArray();
        Check(two.Length == 2 && two.All(m => m.AttackDamage == 4 && m.Health == 4 && m.IsRush && m.IsRace(Race.BEAST)),
            "RLK_819 summons 1 + Spell Damage Lynxes (two with Spell Damage +1)");
        Check(kobold.Zone == p.BoardZone, "Kobold Geomancer stays in play");
    }

    private static void SilvermoonFarstrider()
    {
        CheckIdentity("RLK_826", 2, 2, 3);
        Check(Cards.FromId("RLK_826").IsRace(Race.UNDEAD) == false && Cards.FromId("RLK_826")[GameTag.BATTLECRY] == 1,
            "RLK_826 prints Battlecry");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var arcane = Core2026Proof.Add(p, "RLK_843");
        var shadow = Core2026Proof.Add(p, "RLK_909");
        var minion = Core2026Proof.Add(p, "CS2_182");
        Check(arcane[GameTag.SPELLPOWER] == 0 && shadow[GameTag.SPELLPOWER] == 0, "no Spell Damage before the Battlecry");
        Core2026Proof.Play(g, p, "RLK_826");
        Check(arcane[GameTag.SPELLPOWER] == 1 && HasEnchant(arcane, "RLK_826e"),
            "RLK_826 gives the Arcane spell in hand Spell Damage +1");
        Check(shadow[GameTag.SPELLPOWER] == 0 && !HasEnchant(shadow, "RLK_826e"),
            "RLK_826 leaves a non-Arcane spell in hand untouched");
        Check(minion[GameTag.SPELLPOWER] == 0, "RLK_826 leaves a minion in hand untouched");
    }

    // ------------------------------------------------------------------ WAVE 2 — MAGE

    private static void MagistersApprentice()
    {
        CheckIdentity("RLK_543", 2, 3, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var arcane = Core2026Proof.Add(p, "RLK_843");
        var shadow = Core2026Proof.Add(p, "RLK_909");
        g.AuraUpdate();
        Check(arcane.Cost == 1 && shadow.Cost == 2, "base costs before Magister's Apprentice");
        Core2026Proof.Play(g, p, "RLK_543");
        g.AuraUpdate();
        Check(arcane.Cost == 0 && arcane.Card.Cost == 1, "RLK_543 makes Arcane spells in hand cost (1) less");
        Check(shadow.Cost == 2, "RLK_543 leaves non-Arcane spells at their printed Cost");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_543"));
        g.AuraUpdate();
        Check(arcane.Cost == 1, "the Arcane discount ends when Magister's Apprentice leaves play");
    }

    private static void ArcaneDefenders()
    {
        CheckIdentity("RLK_544", 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_544");
        var golems = p.BoardZone.Where(m => m.Card.Id == "RLK_544t").ToArray();
        Check(golems.Length == 2 && golems.All(m => m.AttackDamage == 5 && m.Health == 6 && m.HasTaunt
            && m[BonusEffects.Elusive] == 1 && m.Controller == p),
            "RLK_544 summons two 5/6 Golem Guardians with Taunt and Elusive");
    }

    // ------------------------------------------------------------------ WAVE 2 — PRIEST

    private static void AnimateDead()
    {
        CheckIdentity("RLK_812", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var eligible = Core2026Proof.Summon(p, "RLK_070t");
        var expensive = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(g, eligible);
        Core2026Proof.Kill(g, expensive);
        Core2026Proof.Play(g, p, "RLK_812");
        var revived = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(revived != null && revived.AttackDamage == 2 && revived.Health == 2 && revived.Controller == p,
            "RLK_812 resurrects the friendly minion that costs (3) or less");
        Check(!p.BoardZone.Any(m => m.Card.Id == "CS2_182"), "RLK_812 does not resurrect the 4-Cost Yeti");

        var empty = NewGame(CardClass.PRIEST);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "RLK_812");
        Check(q.BoardZone.Count == 0, "RLK_812 resurrects nothing when no friendly minion died");
    }

    // ------------------------------------------------------------------ WAVE 2 — WARRIOR

    private static void EmbersOfStrength()
    {
        CheckIdentity("RLK_960", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_960")[(GameTag)2498] == 6 && Cards.FromId("RLK_960").Class == CardClass.WARRIOR,
            "RLK_960 is the Warrior spell with Manathirst (6)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_960", 5);
        var plain = q.BoardZone.Where(m => m.Card.Id == "RLK_960t").ToArray();
        Check(plain.Length == 2 && plain.All(g0 => g0.AttackDamage == 1 && g0.Health == 2 && g0.HasTaunt && !HasEnchant(g0, "RLK_960e")),
            "RLK_960 summons two 1/2 Guards with Taunt below Manathirst (6)");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayAtMana(g, p, "RLK_960", 6);
        var buffed = p.BoardZone.Where(m => m.Card.Id == "RLK_960t").ToArray();
        Check(buffed.Length == 2 && buffed.All(g0 => g0.AttackDamage == 2 && g0.Health == 4 && g0.HasTaunt && HasEnchant(g0, "RLK_960e")),
            "RLK_960 Manathirst (6) gives both summoned Guards +1/+2");
    }

    private static void RottingRodent()
    {
        CheckIdentity("RLK_216", 2, 2, 1);
        Check(Cards.FromId("RLK_216").IsRace(Race.UNDEAD), "RLK_216 prints Undead");
        var deck = Enumerable.Repeat("RLK_070", 15).Concat(Enumerable.Repeat("CS2_182", 15)).ToArray();
        var g = NewGame(CardClass.ROGUE, deck);
        var p = g.Player1;
        Check(p.DeckZone.Any(c => c.Card.Id == "RLK_070") && p.DeckZone.Any(c => c.Card.Id == "CS2_182"),
            "the mixed deck holds both Deathrattle and plain cards");
        Core2026Proof.Play(g, p, "RLK_216");
        Check(p.DeckZone.Where(c => c.Card.Id == "RLK_070").All(c => c.Cost == 1 && HasEnchant(c, "RLK_216e")),
            "RLK_216 reduces the Cost of all Deathrattle cards in the deck by (1)");
        Check(p.DeckZone.Where(c => c.Card.Id == "CS2_182").All(c => c.Cost == 4 && !HasEnchant(c, "RLK_216e")),
            "RLK_216 leaves non-Deathrattle cards in the deck untouched");
    }

    // ------------------------------------------------------------------ WAVE 2 — NEUTRAL / WARLOCK

    private static void InfantryReanimator()
    {
        CheckIdentity("RLK_531", 5, 4, 4);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var fallen = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.Kill(g, fallen);
        Core2026Proof.Play(g, p, "RLK_531");
        var revived = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(revived != null && revived.AttackDamage == 2 && revived.Health == 2
            && revived[GameTag.REBORN] == 1 && revived[GameTag.HAS_BEEN_REBORN] == 0,
            "RLK_531 resurrects the friendly Undead and gives it Reborn");
        Core2026Proof.Kill(g, revived);
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(reborn != null && reborn != revived && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "the Reborn granted by RLK_531 triggers on death");

        var empty = NewGame(CardClass.WARLOCK);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "RLK_531");
        Check(!q.BoardZone.Any(m => m.Card.Id == "RLK_070t"), "RLK_531 resurrects nothing when no friendly Undead died");
    }

    private static void SavageYmirjar()
    {
        CheckIdentity("RLK_535", 5, 7, 7);
        var card = Cards.FromId("RLK_535");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1,
            "RLK_535 prints Undead, Rush and Battlecry");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Add(p, "CS2_024");
        Core2026Proof.Play(g, p, "RLK_535");
        var ymirjar = p.BoardZone.Single(m => m.Card.Id == "RLK_535");
        Check(ymirjar.AttackDamage == 7 && ymirjar.Health == 7 && ymirjar.IsRush && !ymirjar.IsExhausted,
            "RLK_535 enters as a 7/7 with Rush ready");
        Check(p.NumDiscardedThisGame == 2 && p.HandZone.Count == 0, "RLK_535 Battlecry discards 2 cards");
    }

    private static void ShallowGrave()
    {
        CheckIdentity("RLK_536", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var peasant = (Minion)Core2026Proof.Play(g, p, "RLK_070");
        Core2026Proof.Play(g, p, "RLK_536", peasant);
        Check(peasant.Zone == p.GraveyardZone, "RLK_536 destroys the target after triggering its Deathrattle");
        // The spell triggers the Deathrattle once, then the destruction triggers the ordinary death Deathrattle again,
        // which is the card's designed double trigger (same as any "trigger, then destroy" wording).
        var tokens = p.BoardZone.Where(m => m.Card.Id == "RLK_070t").ToArray();
        Check(tokens.Length == 2 && tokens.All(t => t.AttackDamage == 2 && t.Health == 2 && t.Controller == p),
            "RLK_536 triggers the friendly minion's Deathrattle, then destroy it triggers its Deathrattle again");
    }

    private static void TwistedTether()
    {
        CheckIdentity("RLK_537", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var undead = (Minion)Core2026Proof.Add(p, "RLK_070t");
        var plain = (Minion)Core2026Proof.Add(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_537", enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "RLK_537 destroys the target minion");
        Check(undead.AttackDamage == 6 && undead.Health == 7 && HasEnchant(undead, "RLK_537e"),
            "RLK_537 gives the destroyed minion's 4/5 stats to the random Undead in hand");
        Check(plain.AttackDamage == 4 && plain.Health == 5 && !HasEnchant(plain, "RLK_537e"),
            "RLK_537 does not buff a non-Undead minion in hand");
    }

    private static void SunfireSmithing()
    {
        CheckIdentity("RLK_600", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var minion = (Minion)Core2026Proof.Add(p, "CS2_182");
        var spell = Core2026Proof.Add(p, "CS2_024");
        Core2026Proof.Play(g, p, "RLK_600");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "RLK_600t" && weapon.AttackDamage == 4 && weapon.Durability == 2,
            "RLK_600 equips the 4/2 Flamberge");
        Check(minion.AttackDamage == 8 && minion.Health == 7 && HasEnchant(minion, "RLK_600e"),
            "RLK_600 gives the random minion in hand +4/+2");
        Check(spell.Card.Id == "CS2_024" && !HasEnchant(spell, "RLK_600e"), "RLK_600 does not enchant spells in hand");
    }

    private static void LastStand()
    {
        CheckIdentity("RLK_601", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_601")[(GameTag)2498] == 7, "RLK_601 prints Manathirst (7)");

        var low = NewGame(CardClass.WARRIOR, Deck("RLK_602"));
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_601", 6);
        var plain = (Minion)q.HandZone.Single();
        Check(plain.Card.Id == "RLK_602" && plain.AttackDamage == 4 && plain.Health == 8,
            "RLK_601 draws a Taunt minion and leaves its stats unchanged below Manathirst (7)");

        var g = NewGame(CardClass.WARRIOR, Deck("RLK_602"));
        var p = g.Player1;
        PlayAtMana(g, p, "RLK_601", 7);
        var drawn = (Minion)p.HandZone.Single();
        Check(drawn.Card.Id == "RLK_602" && drawn.AttackDamage == 8 && drawn.Health == 16 && HasEnchant(drawn, "RLK_601e"),
            "RLK_601 Manathirst (7) doubles the drawn Taunt minion's Attack and Health");

        var noTaunt = NewGame(CardClass.WARRIOR);
        var r = noTaunt.Player1;
        int deckBefore = r.DeckZone.Count;
        Core2026Proof.Play(noTaunt, r, "RLK_601");
        Check(r.HandZone.Count == 0 && r.DeckZone.Count == deckBefore, "RLK_601 draws nothing when no Taunt minion remains");
    }

    private static void InfectiousGhoul()
    {
        CheckIdentity("RLK_653", 5, 5, 4);
        Check(Cards.FromId("RLK_653").IsRace(Race.UNDEAD), "RLK_653 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var undead = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.Play(g, p, "RLK_653");
        var ghoul = p.BoardZone.Single(m => m.Card.Id == "RLK_653");
        Core2026Proof.Kill(g, ghoul);
        Check(HasEnchant(undead, "RLK_653e"), "RLK_653 Deathrattle gives a random friendly minion the Infected Deathrattle");
        Check(!p.BoardZone.Any(m => m.Card.Id == "RLK_653"), "the original Infectious Ghoul stays dead");
        Core2026Proof.Kill(g, undead);
        var newGhoul = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_653");
        Check(newGhoul != null && newGhoul.AttackDamage == 5 && newGhoul.Health == 4 && newGhoul.IsRace(Race.UNDEAD),
            "the granted Deathrattle summons a fresh 5/4 Infectious Ghoul");
    }

    private static void ChitinousPlating()
    {
        CheckIdentity("RLK_656", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_656");
        Check(p.Hero.Armor == 4 && HasEnchant(p.Hero, "RLK_656e"), "RLK_656 grants 4 Armor now and schedules 4 more");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent && p.Hero.Armor == 4, "RLK_656 does not grant the delayed Armor during the opponent's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.Hero.Armor == 8, "RLK_656 grants 4 more Armor at the start of your next turn");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.Hero.Armor == 8, "RLK_656's delayed Armor triggers only once");
    }

    private static void ArmsDealer()
    {
        CheckIdentity("RLK_824", 1, 1, 2);
        Check(Cards.FromId("RLK_824").IsRace(Race.UNDEAD), "RLK_824 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_824");
        var dealer = p.BoardZone.Single(m => m.Card.Id == "RLK_824");
        Check(dealer.AttackDamage == 1 && dealer.Health == 2 && !HasEnchant(dealer, "RLK_824e"),
            "RLK_824 does not buff its own body when played (the summon trigger is not live for its own entry)");
        Core2026Proof.Play(g, p, "RLK_824");
        var dealers = p.BoardZone.Where(m => m.Card.Id == "RLK_824").ToArray();
        var second = dealers.Single(m => m != dealer);
        Check(dealer.AttackDamage == 1 && second.AttackDamage == 2 && second.Health == 2 && HasEnchant(second, "RLK_824e"),
            "the first RLK_824 gives a newly summoned Undead (the second Arms Dealer) +1 Attack");
        var undead = Core2026Proof.Summon(p, "RLK_070t");
        Check(undead.AttackDamage == 4 && HasEnchant(undead, "RLK_824e"),
            "both RLK_824s give a later summoned Undead +1 Attack each (2/2 -> 4/2)");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Check(yeti.AttackDamage == 4 && !HasEnchant(yeti, "RLK_824e"), "RLK_824 does not buff a summoned non-Undead minion");
    }

    private static void VrykulNecrolyte()
    {
        CheckIdentity("RLK_867", 2, 2, 2);
        Check(Cards.FromId("RLK_867").IsRace(Race.UNDEAD), "RLK_867 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_867", ally);
        Check(HasEnchant(ally, "RLK_867e"), "RLK_867 gives the friendly minion It's Necro-Lit");
        Core2026Proof.Kill(g, ally);
        var zombie = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_018t");
        Check(zombie != null && zombie.AttackDamage == 2 && zombie.Health == 2 && zombie.IsRush && zombie.Controller == p,
            "RLK_867's Deathrattle summon a 2/2 Rampaging Zombie with Rush");
    }

    private static void UnendingSwarm()
    {
        CheckIdentity("RLK_652", 6, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var twoCost = Core2026Proof.Summon(p, "RLK_070t");
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        var expensive = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(g, twoCost);
        Core2026Proof.Kill(g, wisp);
        Core2026Proof.Kill(g, expensive);
        Core2026Proof.Play(g, p, "RLK_652");
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_070t" && m.AttackDamage == 2 && m.Health == 2),
            "RLK_652 resurrects the friendly 2-Cost minion");
        Check(p.BoardZone.Any(m => m.Card.Id == "CS2_231" && m.AttackDamage == 1 && m.Health == 1),
            "RLK_652 resurrects the friendly 0-Cost minion");
        Check(!p.BoardZone.Any(m => m.Card.Id == "CS2_182") && p.BoardZone.Count == 2,
            "RLK_652 does not resurrect the 4-Cost Yeti");
    }

    // ------------------------------------------------------------------ WAVE 2 — NX2 MINI-SET

    private static void SpectralTrainee()
    {
        CheckIdentity("NX2_002", 3, 1, 4);
        Check(Cards.FromId("NX2_002").IsRace(Race.UNDEAD), "NX2_002 prints Undead");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_002");
        var trainee = p.BoardZone.Single(m => m.Card.Id == "NX2_002");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        Check(yeti.Damage == 0 && wisp.Zone == p.Opponent.BoardZone, "NX2_002 does nothing before a spell is cast");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "the Frostbolt deals 3 damage to the enemy hero");
        Check(yeti.Damage == 1, "after you cast a spell, NX2_002 deals 1 damage to all enemy minions");
        Check(wisp.Zone == p.Opponent.GraveyardZone, "the 1-Health enemy minion dies from the 1 damage");
        Check(trainee.Damage == 0, "NX2_002 does not damage friendly minions");
    }

    private static void JollyRoger()
    {
        CheckIdentity("NX2_006", 1, 1, 3);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_330");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.AttackDamage == 3, "a 3/2 weapon is equipped");
        Core2026Proof.Play(g, p, "NX2_006");
        Check(p.BoardZone.Any(m => m.Card.Id == "NX2_006"), "NX2_006 enters play");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack accepted");
        Check(p.Opponent.Hero.Damage == 3, "the weapon deals 3 damage to the enemy hero");
        var pirate = p.BoardZone.SingleOrDefault(m => m.Card.Id == "NX2_006t");
        Check(pirate != null && pirate.AttackDamage == 1 && pirate.Health == 1 && pirate.Controller == p,
            "after your hero attacks, NX2_006 summons a 1/1 Zombie Pirate");
    }

    private static void FrostfinChomper()
    {
        CheckIdentity("NX2_007", 3, 2, 3);
        Check(Cards.FromId("NX2_007").IsRace(Race.ELEMENTAL), "NX2_007 prints Elemental");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_007");
        Check(!p.BoardZone.Any(m => m.Card.Id == "NX2_007t"), "NX2_007 summons no Murlocs without an Elemental played last turn");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's turn");
        Core2026Proof.Play(g, p, "NX2_007");
        var murlocs = p.BoardZone.Where(m => m.Card.Id == "NX2_007t").ToArray();
        Check(murlocs.Length == 3 && murlocs.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.MURLOC) && m.Controller == p),
            "NX2_007 Battlecry summons three 1/1 Chillgills after an Elemental was played last turn");
    }

    private static void Rake()
    {
        CheckIdentity("NX2_012", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "NX2_012", target);
        Check(p.Hero.AttackDamage == 2 && HasEnchant(p.Hero, "NX2_012e"), "NX2_012 gives your hero +2 Attack this turn");
        Check(target.Damage == 2, "NX2_012 deals damage equal to your hero's Attack to the target minion");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the NX2_012 hero Attack bonus expires at the end of the turn");
    }

    private static void NofinsImpossible()
    {
        CheckIdentity("NX2_016", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var felfiend = Core2026Proof.Summon(p, "RLK_211t");
        var murloc = Core2026Proof.Summon(p, "NX2_007t");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "NX2_016");
        Check(HasEnchant(felfiend, "NX2_016e") && HasEnchant(murloc, "NX2_016e"),
            "NX2_016 gives friendly Demons and Murlocs the Imploc Deathrattle");
        Check(!HasEnchant(yeti, "NX2_016e"), "NX2_016 does not enchant a non-Demon, non-Murloc minion");
        Core2026Proof.Kill(g, felfiend);
        var imploc = p.BoardZone.SingleOrDefault(m => m.Card.Id == "NX2_016t");
        Check(imploc != null && imploc.AttackDamage == 2 && imploc.Health == 2 && imploc.IsRace(Race.MURLOC),
            "the Demon's Deathrattle summons a 2/2 Imploc");
        Core2026Proof.Kill(g, murloc);
        Check(p.BoardZone.Count(m => m.Card.Id == "NX2_016t") == 2, "the Murloc's Deathrattle summons another Imploc");
    }

    private static void PlagueEruption()
    {
        CheckIdentity("NX2_017", 3, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.WARLOCK);
        var q = plain.Player1;
        var enemy0 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(plain, q, "NX2_017");
        Check(enemy0.Damage == 2, "NX2_017 deals 2 damage to all minions when nothing was discarded");

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Add(p, "CS2_024");
        Core2026Proof.Add(p, "CS2_024");
        Core2026Proof.Play(g, p, "RLK_535");
        Check(p.NumDiscardedThisGame == 2, "Savage Ymirjar discarded 2 cards first");
        Core2026Proof.Play(g, p, "NX2_017");
        Check(enemy.Damage == 3, "NX2_017 deals 1 more damage after a card was discarded this game");
    }

    private static void Fleshshaper()
    {
        CheckIdentity("NX2_027", 6, 3, 8);
        var card = Cards.FromId("NX2_027");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
            "NX2_027 prints Undead, Taunt and Battlecry");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        q.Hero.Armor = 4;
        Core2026Proof.Play(low, q, "NX2_027");
        Check(q.BoardZone.Count(m => m.Card.Id == "NX2_027") == 1, "NX2_027 does not summon a copy with only 4 Armor");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Armor = 5;
        Core2026Proof.Play(g, p, "NX2_027");
        var copies = p.BoardZone.Where(m => m.Card.Id == "NX2_027").ToArray();
        Check(copies.Length == 2 && copies.All(m => m.AttackDamage == 3 && m.Health == 8 && m.HasTaunt && m.Controller == p),
            "NX2_027 Battlecry summons a copy of itself with 5 or more Armor");
    }

    private static void DarkfallenShadow()
    {
        CheckIdentity("NX2_051", 3, 3, 3);
        var card = Cards.FromId("NX2_051");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.RUSH] == 1 && card[(GameTag)2498] == 6,
            "NX2_051 prints Undead, Rush and Manathirst (6)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        PlayAtMana(low, q, "NX2_051", 5);
        var plain = q.BoardZone.Single(m => m.Card.Id == "NX2_051");
        Check(plain.AttackDamage == 3 && plain.Health == 3 && plain.IsRush && !plain.IsExhausted && plain[GameTag.REBORN] == 0,
            "NX2_051 is a 3/3 with Rush ready and no Reborn below Manathirst (6)");
        Core2026Proof.Kill(low, plain);
        Check(q.BoardZone.Count == 0, "NX2_051 does not return without Manathirst");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayAtMana(g, p, "NX2_051", 6);
        var shadow = p.BoardZone.Single(m => m.Card.Id == "NX2_051");
        Check(shadow[GameTag.REBORN] == 1 && shadow.IsRush && !shadow.IsExhausted, "NX2_051 Manathirst (6) grants Reborn");
        Core2026Proof.Kill(g, shadow);
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "NX2_051");
        Check(reborn != null && reborn.AttackDamage == 3 && reborn.Health == 1 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "NX2_051 Reborn returns it as a 3/1 copy");
    }

    // ------------------------------------------------------------------ ROUND 5 — NEUTRAL

    private static void SunfuryClergy()
    {
        CheckIdentity("RLK_219", 3, 2, 4);
        Check(Cards.FromId("RLK_219")[(GameTag)2498] == 6, "RLK_219 prints Manathirst (6)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        q.Hero.Damage = 5;
        var ally = Core2026Proof.Summon(q, "CS2_182");
        ally.Damage = 4;
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182");
        enemy.Damage = 3;
        PlayAtMana(low, q, "RLK_219", 5);
        Check(q.Hero.Damage == 2 && ally.Damage == 1, "RLK_219 restores 3 Health to all friendly characters below Manathirst (6)");
        Check(enemy.Damage == 3 && q.Opponent.Hero.Damage == 0, "RLK_219 does not heal enemy characters");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Damage = 8;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        friend.Damage = 4;
        PlayAtMana(g, p, "RLK_219", 6);
        Check(p.Hero.Damage == 2, "RLK_219 Manathirst (6) restores 6 Health to your hero");
        Check(friend.Damage == 0, "RLK_219 Manathirst (6) restores 6 Health to friendly minions (capped at full)");
    }

    private static void TenaciousSanlayn()
    {
        CheckIdentity("RLK_220", 5, 4, 6);
        var card = Cards.FromId("RLK_220");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.LIFESTEAL] == 1, "RLK_220 prints Undead and Lifesteal");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Damage = 6;
        Core2026Proof.Play(g, p, "RLK_220");
        var sanlayn = p.BoardZone.Single(m => m.Card.Id == "RLK_220");
        Core2026Proof.Attack(g, sanlayn, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "RLK_220 deals its 4 attack damage and the 2 trigger damage to the enemy hero");
        Check(p.Hero.Damage == 0, "RLK_220 Lifesteal restores 6 Health to your hero");
    }

    private static void LorThemarTheron()
    {
        CheckIdentity("RLK_593", 7, 7, 7);
        var deck = Enumerable.Repeat("CS2_182", 12).Concat(Enumerable.Repeat("CS2_024", 9))
            .Concat(Enumerable.Repeat("RLK_070t", 9)).ToArray();
        var g = NewGame(CardClass.WARRIOR, deck);
        var p = g.Player1;
        int minions = p.DeckZone.Count(c => c.Card.Type == CardType.MINION);
        int spells = p.DeckZone.Count(c => c.Card.Type == CardType.SPELL);
        Check(minions > 0 && spells > 0, "the mixed deck holds minions and spells");
        Core2026Proof.Play(g, p, "RLK_593");
        var deckMinions = p.DeckZone.Where(c => c.Card.Type == CardType.MINION).OfType<Minion>().ToArray();
        Check(deckMinions.Length == minions && deckMinions.All(m => HasEnchant(m, "RLK_593e")
            && m.AttackDamage == 2 * m.Card.ATK && m.Health == 2 * m.Card.Health),
            "RLK_593 doubles the Attack and Health of every minion in the deck");
        Check(p.DeckZone.Where(c => c.Card.Type == CardType.SPELL).All(c => !HasEnchant(c, "RLK_593e") && c.Cost == c.Card.Cost),
            "RLK_593 leaves spells in the deck untouched");
    }

    private static void DisruptiveSpellbreaker()
    {
        CheckIdentity("RLK_607", 5, 4, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Add(p.Opponent, "CS2_024");
        Core2026Proof.Add(p.Opponent, "CS2_029");
        Core2026Proof.Add(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_607");
        Check(p.Opponent.HandZone.Count == 3, "opponent holds two spells and a minion before the end of your turn");
        Core2026Proof.End(g);
        Check(p.Opponent.NumDiscardedThisGame == 1, "RLK_607 makes the opponent discard one spell at the end of your turn");
        Check(p.Opponent.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 1, "one spell remains in the opponent's hand");
        Check(p.Opponent.HandZone.Any(c => c.Card.Id == "CS2_182"), "the opponent's minion is not discarded");

        var quiet = NewGame(CardClass.WARRIOR);
        var q = quiet.Player1;
        Core2026Proof.Add(q.Opponent, "CS2_182");
        Core2026Proof.Play(quiet, q, "RLK_607");
        Core2026Proof.End(quiet);
        Check(q.Opponent.HandZone.All(c => c.Card.Type != CardType.SPELL) && q.Opponent.NumDiscardedThisGame == 0,
            "RLK_607 discards nothing when the opponent holds no spell");
    }

    private static void FleshBehemoth()
    {
        CheckIdentity("RLK_830", 9, 4, 8);
        var card = Cards.FromId("RLK_830");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card[GameTag.DEATHRATTLE] == 1,
            "RLK_830 prints Undead, Taunt and Deathrattle");
        var g = NewGame(CardClass.WARRIOR, Deck("RLK_552"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_830");
        var behemoth = p.BoardZone.Single(m => m.Card.Id == "RLK_830");
        Check(behemoth.HasTaunt && behemoth.AttackDamage == 4 && behemoth.Health == 8, "RLK_830 enters as a 4/8 with Taunt");
        Core2026Proof.Kill(g, behemoth);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "RLK_552", "RLK_830 draws an Undead from the deck");
        var copy = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_552");
        Check(copy != null && copy.AttackDamage == 3 && copy.Health == 2 && copy.Controller == p,
            "RLK_830 summons a copy of the drawn Undead");

        var none = NewGame(CardClass.WARRIOR);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "RLK_830");
        Core2026Proof.Kill(none, q.BoardZone.Single(m => m.Card.Id == "RLK_830"));
        Check(q.HandZone.Count == 0 && q.BoardZone.Count == 0, "RLK_830 draws and summons nothing without an Undead in the deck");
    }

    private static void MindEater()
    {
        CheckIdentity("RLK_845", 2, 3, 2);
        Check(Cards.FromId("RLK_845").IsRace(Race.UNDEAD), "RLK_845 prints Undead");
        var g = NewGame(CardClass.PRIEST, Deck("CS2_182"), Deck("CS2_024"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_845");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_845"));
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_024" && p.HandZone.Single().Cost == 2,
            "RLK_845 adds a copy of a card in the opponent's deck (Frostbolt) to your hand");
    }

    private static void HawkstriderRancher()
    {
        CheckIdentity("RLK_970", 3, 2, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_970");
        var rancher = p.BoardZone.Single(m => m.Card.Id == "RLK_970");
        // Established engine shape (Risky Skipper YOD_022 / Security Automaton TSC_928): a play-minion trigger is not
        // live for the owner's own entry, so the Rancher enters as printed 2/5; every other friendly minion played
        // after it gets +1/+1 and the official Hawkriding Deathrattle.
        Check(rancher.AttackDamage == 2 && rancher.Health == 5 && !HasEnchant(rancher, "RLK_970e"),
            "RLK_970 does not buff its own body when played (the play-minion trigger is not live for its own entry)");
        Core2026Proof.Play(g, p, "CS2_182");
        var yeti = p.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6 && HasEnchant(yeti, "RLK_970e"),
            "a friendly minion you play after RLK_970 gets +1/+1 and the Hawkriding Deathrattle");
        Core2026Proof.Kill(g, yeti);
        var hawk = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_970t");
        Check(hawk != null && hawk.AttackDamage == 1 && hawk.Health == 1 && hawk.IsRace(Race.BEAST) && hawk.Controller == p,
            "the granted Hawkriding Deathrattle summons a 1/1 Hawkstrider");
        Core2026Proof.Play(g, p, "RLK_970");
        var ranchers = p.BoardZone.Where(m => m.Card.Id == "RLK_970").ToArray();
        var second = ranchers.Single(m => m != rancher);
        Check(rancher.AttackDamage == 2 && second.AttackDamage == 3 && second.Health == 6 && HasEnchant(second, "RLK_970e"),
            "the existing Rancher gives a later played minion (a second Rancher) +1/+1 and the Deathrattle");
    }

    private static void Coroner()
    {
        CheckIdentity("RLK_951", 2, 2, 2);
        Check(Cards.FromId("RLK_951")[(GameTag)2498] == 6, "RLK_951 prints Manathirst (6)");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        var guard0 = Core2026Proof.Summon(q.Opponent, "RLK_602");
        PlayAtMana(low, q, "RLK_951", 5, guard0);
        Check(guard0.IsFrozen && guard0.HasTaunt,
            "RLK_951 Freezes the enemy minion without Silencing it below Manathirst (6)");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var guard = Core2026Proof.Summon(p.Opponent, "RLK_602");
        PlayAtMana(g, p, "RLK_951", 6, guard);
        Check(guard.IsFrozen, "RLK_951 Freezes the enemy minion at Manathirst (6)");
        Check(!guard.HasTaunt && guard[GameTag.TAUNT] == 0, "RLK_951 Manathirst (6) Silences the enemy minion before Freezing it");
    }

    // ------------------------------------------------------------------ ROUND 5 — DEATH KNIGHT / WARRIOR

    private static void MeatGrinder()
    {
        CheckIdentity("RLK_120", 3, 3, 4);
        Check(Cards.FromId("RLK_120").IsRace(Race.MECHANICAL), "RLK_120 prints Mechanical");
        var deck = Enumerable.Repeat("RLK_070", 15).Concat(Enumerable.Repeat("CS2_029", 15)).ToArray();
        var g = NewGame(CardClass.DEATHKNIGHT, deck, enableCorpses: true);
        var p = g.Player1;
        int minions = p.DeckZone.Count(c => c.Card.Type == CardType.MINION);
        int spells = p.DeckZone.Count(c => c.Card.Type == CardType.SPELL);
        Check(minions > 0 && spells > 0 && p[GameTag.CORPSES] == 0,
            "Corpses-enabled game starts with a mixed deck and no Corpses");
        Core2026Proof.Play(g, p, "RLK_120");
        Check(p.DeckZone.Count(c => c.Card.Type == CardType.MINION) == minions - 1, "RLK_120 shreds one random minion from the deck");
        Check(p.DeckZone.Count(c => c.Card.Type == CardType.SPELL) == spells, "RLK_120 leaves spells in the deck untouched");
        Check(p[GameTag.CORPSES] == 4, "RLK_120 grants 4 Corpses");

        var noMinions = NewGame(CardClass.DEATHKNIGHT, Deck("CS2_029"), enableCorpses: true);
        var q = noMinions.Player1;
        int deckBefore = q.DeckZone.Count;
        Core2026Proof.Play(noMinions, q, "RLK_120");
        Check(q[GameTag.CORPSES] == 0 && q.DeckZone.Count == deckBefore && q.DeckZone.All(c => c.Card.Id == "CS2_029"),
            "RLK_120 gains no Corpses and removes nothing when the deck has no minion");
    }

    private static void LightOfThePhoenix()
    {
        CheckIdentity("RLK_603", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "RLK_603");
        g.AuraUpdate();
        Check(held.Cost == 4, "RLK_603 costs 4 with no damaged friendly character");
        p.Hero.Damage = 2;
        g.AuraUpdate();
        Check(held.Cost == 3, "RLK_603 costs (1) less for a damaged friendly hero");
        var a = Core2026Proof.Summon(p, "CS2_182");
        a.Damage = 1;
        var b = Core2026Proof.Summon(p, "CS2_182");
        b.Damage = 1;
        g.AuraUpdate();
        Check(held.Cost == 1, "RLK_603 costs (1) less for each damaged friendly character (hero + two minions -> 1)");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        enemy.Damage = 1;
        g.AuraUpdate();
        Check(held.Cost == 1, "a damaged enemy minion does not reduce RLK_603's Cost");
        int deck = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck - 2, "RLK_603 draws 2 cards");
    }

    private static void BlazingPower()
    {
        CheckIdentity("RLK_605", 2, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.WARRIOR);
        var q = plain.Player1;
        var target0 = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(plain, q, "RLK_605", target0);
        Check(target0.AttackDamage == 5 && target0.Health == 6, "RLK_605 gives +1/+1 with no damaged friendly character");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Damage = 1;
        var damaged = Core2026Proof.Summon(p, "CS2_182");
        damaged.Damage = 1;
        Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_605", enemy);
        Check(enemy.AttackDamage == 7 && enemy.Health == 8,
            "RLK_605 repeats +1/+1 for each damaged friendly character (1 + hero + one minion = 3)");
    }

    private static void SunfuryChampion()
    {
        CheckIdentity("RLK_609", 1, 1, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_609");
        var champion = p.BoardZone.Single(m => m.Card.Id == "RLK_609");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        Core2026Proof.Play(g, p, "RLK_603"); // a Fire spell
        Check(ally.Damage == 1 && enemy.Damage == 1, "after a Fire spell, RLK_609 deals 1 damage to all minions");
        Check(wisp.Zone == p.Opponent.GraveyardZone, "the 1-Health enemy minion dies");
        Check(champion.Damage == 1 && champion.Zone == p.BoardZone, "RLK_609 damages itself too");
        Core2026Proof.Play(g, p, "SW_094"); // Heavy Plate: a non-Fire Warrior spell
        Check(ally.Damage == 1 && enemy.Damage == 1 && champion.Damage == 1, "a non-Fire spell does not trigger RLK_609");
    }

    // ------------------------------------------------------------------ ROUND 5 — PRIEST / DRUID / SHAMAN

    private static void GraveDigging()
    {
        CheckIdentity("RLK_829", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "RLK_829");
        g.AuraUpdate();
        Check(held.Cost == 4, "RLK_829 costs 4 with no qualifying Undead death");
        KillFriendlyUndeadOnOpponentTurn(g, p);
        g.AuraUpdate();
        Check(held.Cost == 1, "RLK_829 costs (1) after a friendly Undead died after your last turn");
        int deck = p.DeckZone.Count;
        int hand = p.HandZone.Count;
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.HandZone.Count == hand - 1 + 2 && p.DeckZone.Count == deck - 2, "RLK_829 draws 2 cards");
    }

    private static void HighCultistBasaleph()
    {
        CheckIdentity("RLK_832", 4, 3, 5);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var oldUndead = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.Kill(g, oldUndead); // died during turn 1: before the last turn ended
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's second turn");
        var freshUndead = Core2026Proof.Summon(p, "RLK_070t");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn");
        Core2026Proof.Kill(g, freshUndead); // died on the opponent's turn: after the controller's last turn ended
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's third turn");
        Core2026Proof.Play(g, p, "RLK_832");
        var raised = p.BoardZone.Where(m => m.Card.Id == "RLK_070t").ToArray();
        Check(raised.Length == 1 && raised[0].AttackDamage == 2 && raised[0].Health == 2,
            "RLK_832 resurrects only the friendly Undead that died after your last turn");

        var none = NewGame(CardClass.PRIEST);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "RLK_832");
        Check(!q.BoardZone.Any(m => m.Card.Id == "RLK_070t"), "RLK_832 resurrects nothing when no friendly Undead died after the last turn");
    }

    private static void Beetlemancy()
    {
        CheckIdentity("RLK_654", 5, 0, 0, CardType.SPELL);
        var parent = Cards.FromId("RLK_654");
        Check(parent.ChooseOne && parent[GameTag.CHOOSE_ONE] == 1, "RLK_654 prints Choose One");

        var armor = NewGame(CardClass.DRUID);
        var a = armor.Player1;
        PlayChoose(armor, a, "RLK_654", 1);
        Check(a.Hero.Armor == 12, "Beetle Juice (branch 1) grants 12 Armor");
        Check(!a.BoardZone.Any(m => m.Card.Id == "RLK_654t"), "Beetle Juice summons no Beetles");

        var swarm = NewGame(CardClass.DRUID);
        var s = swarm.Player1;
        PlayChoose(swarm, s, "RLK_654", 2);
        var beetles = s.BoardZone.Where(m => m.Card.Id == "RLK_654t").ToArray();
        Check(beetles.Length == 2 && beetles.All(m => m.AttackDamage == 3 && m.Health == 3 && m.HasTaunt && m.IsRace(Race.BEAST)),
            "Bug Snacks (branch 2) summons two 3/3 Beetles with Taunt");
        Check(s.Hero.Armor == 0, "Bug Snacks grants no Armor");
    }

    private static void Prescience()
    {
        CheckIdentity("RLK_553", 4, 0, 0, CardType.SPELL);
        var high = NewGame(CardClass.SHAMAN, Deck("RLK_602"));
        var h = high.Player1;
        Core2026Proof.Play(high, h, "RLK_553");
        Check(h.HandZone.Count == 2 && h.HandZone.All(c => c.Card.Id == "RLK_602"), "RLK_553 draws 2 minions");
        var spirits = h.BoardZone.Where(m => m.Card.Id == "RLK_553t").ToArray();
        Check(spirits.Length == 2 && spirits.All(m => m.AttackDamage == 2 && m.Health == 3 && m.HasTaunt && m.IsRace(Race.UNDEAD)),
            "RLK_553 summons a 2/3 Ghastly Apparition with Taunt for each drawn minion costing (5) or more");

        var low = NewGame(CardClass.SHAMAN, Deck("RLK_552"));
        var l = low.Player1;
        Core2026Proof.Play(low, l, "RLK_553");
        Check(l.HandZone.Count == 2 && !l.BoardZone.Any(m => m.Card.Id == "RLK_553t"),
            "RLK_553 summons no Spirit for drawn minions costing less than (5)");
    }

    private static void ColdStorage()
    {
        CheckIdentity("NX2_009", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "NX2_009", yeti);
        Check(yeti.IsFrozen, "NX2_009 Freezes the target minion");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_182" && p.HandZone.Single().Cost == 4,
            "NX2_009 adds a copy of the frozen minion to your hand");
    }

    private static void Cannibalize()
    {
        CheckIdentity("NX2_020", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        p.Hero.Damage = 8;
        var ally = Core2026Proof.Summon(p, "RLK_602");
        ally.Damage = 6; // 4/8 with 6 damage -> 2 Health
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5, 5 Health
        Core2026Proof.Play(g, p, "NX2_020", enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "NX2_020 destroys the target minion");
        Check(p.Hero.Damage == 3, "NX2_020 restores the destroyed minion's 5 Health to your hero");
        Check(ally.Damage == 1, "NX2_020 restores the destroyed minion's Health to your friendly minions");
        Check(p.Opponent.Hero.Damage == 0 && p.Opponent.Hero.Health == 30, "NX2_020 does not heal enemy characters");
    }

    // ------------------------------------------------------------------ ROUND 5 — WARLOCK

    private static void WalkingDead()
    {
        CheckIdentity("RLK_532", 3, 2, 5);
        var card = Cards.FromId("RLK_532");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1, "RLK_532 prints Undead and Taunt");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Add(p, "RLK_532");
        Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_535");
        Check(p.HandZone.Count == 0 && p.NumDiscardedThisGame == 2,
            "Savage Ymirjar discarded both cards in hand (Walking Dead + filler)");
        var dead = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_532");
        Check(dead != null && dead.AttackDamage == 2 && dead.Health == 5 && dead.HasTaunt && dead.Controller == p,
            "RLK_532 summons itself from the discard pile");
    }

    private static void SoulBarrage()
    {
        CheckIdentity("RLK_534", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_534");
        Check(p.Opponent.Hero.Damage == 5, "RLK_534 deals 5 damage split among all enemies when played (only enemy hero)");

        var sd = NewGame(CardClass.WARLOCK);
        var s = sd.Player1;
        Core2026Proof.Summon(s, "CS2_142");
        Core2026Proof.Play(sd, s, "RLK_534");
        Check(s.Opponent.Hero.Damage == 6, "RLK_534's $5 gains an extra point from Spell Damage +1");

        var d = NewGame(CardClass.WARLOCK);
        var q = d.Player1;
        Core2026Proof.Add(q, "RLK_534");
        Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Play(d, q, "RLK_535");
        Check(q.NumDiscardedThisGame == 2, "Soul Barrage was discarded by Savage Ymirjar");
        Check(q.Opponent.Hero.Damage == 5, "RLK_534 deals 5 damage when discarded");
    }

    // ------------------------------------------------------------------ ROUND 5 — DISCOVER / RANDOM POOLS

    private static void NecroticMortician()
    {
        CheckIdentity("RLK_116", 2, 2, 3);
        Check(Cards.FromId("RLK_116").Class == CardClass.DEATHKNIGHT && Cards.FromId("RLK_116")[GameTag.BATTLECRY] == 1,
            "RLK_116 is the Death Knight Battlecry minion");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_116").Pools.Single();
        Check(pool.Filter.Keyword == GameTag.COST_UNHOLY && pool.ClassDomain.Contains("DEATHKNIGHT"),
            "RLK_116 declares the unholy-rune Death Knight discover pool");

        var negative = NewGame(CardClass.DEATHKNIGHT);
        var n = negative.Player1;
        Core2026Proof.Play(negative, n, "RLK_116");
        Check(n.Choice == null && n.HandZone.Count == 0, "RLK_116 discovers nothing without a qualifying Undead death");

        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        KillFriendlyUndeadOnOpponentTurn(g, p);
        Core2026Proof.Play(g, p, "RLK_116");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "RLK_116 Battlecry opens a Discover choice");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card[GameTag.COST_UNHOLY] > 0),
            "every offered card is an Unholy Rune card");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, pick)), "RLK_116 discover pick accepted");
        Check(p.Choice == null && p.HandZone.Any(c => c.Card.Id == pickedId && c.Card[GameTag.COST_UNHOLY] > 0),
            "the chosen Unholy Rune card is added to hand");
    }

    private static void PrismaticElemental()
    {
        CheckIdentity("RLK_547", 2, 1, 3);
        Check(Cards.FromId("RLK_547").IsRace(Race.ELEMENTAL), "RLK_547 prints Elemental");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_547").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.ClassMode == PoolClassMode.Any && pool.ClassDomain.Contains("MAGE"),
            "RLK_547 declares a spell pool from any class");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var before = p.HandZone.ToArray();
        Core2026Proof.Play(g, p, "RLK_547");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "RLK_547 Battlecry opens a Discover of 3 spells");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL), "every offered card is a spell");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        int baseCost = g.IdEntityDic[pick].Card.Cost;
        Check(g.Process(ChooseTask.Pick(p, pick)), "RLK_547 discover pick accepted");
        var chosen = p.HandZone.FirstOrDefault(c => !before.Contains(c));
        Check(chosen != null && chosen.Card.Id == pickedId && chosen.Card.Type == CardType.SPELL, "the chosen spell is added to hand");
        Check(HasEnchant(chosen, "RLK_547e") && chosen.Cost == Math.Max(0, baseCost - 1),
            "RLK_547 makes the chosen spell cost (1) less");
    }

    private static void TheSunwell()
    {
        CheckIdentity("RLK_590", 9, 0, 0, CardType.SPELL);
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_590").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.ClassMode == PoolClassMode.Any,
            "RLK_590 declares a random spell pool");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "RLK_590");
        g.AuraUpdate();
        Check(held.Cost == 9, "RLK_590 costs its printed 9 with no other card in hand");
        Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Add(p, "CS2_182");
        g.AuraUpdate();
        Check(held.Cost == 6, "RLK_590 costs (1) less for each other card in hand (3 other cards -> 6)");
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.HandZone.Count == 10, "RLK_590 fills your hand to 10 cards");
        Check(p.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 7 && p.HandZone.Count(c => c.Card.Id == "CS2_182") == 3,
            "the 7 added cards are random spells and the existing cards stay");
    }

    private static void Plaguespreader()
    {
        CheckIdentity("RLK_831", 4, 4, 4);
        Check(Cards.FromId("RLK_831").IsRace(Race.UNDEAD), "RLK_831 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Add(p.Opponent, "CS2_182");
        Core2026Proof.Add(p.Opponent, "CS2_024");
        Core2026Proof.Play(g, p, "RLK_831");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_831"));
        Check(p.Opponent.HandZone.Any(c => c.Card.Id == "RLK_831" && c.Card.Type == CardType.MINION && c.Cost == 4),
            "RLK_831 transforms a random minion in the opponent's hand into a Plaguespreader");
        Check(p.Opponent.HandZone.Any(c => c.Card.Id == "CS2_024") && p.Opponent.HandZone.Count == 2,
            "the opponent's spell in hand is untouched and the hand size is unchanged");

        var none = NewGame(CardClass.WARRIOR);
        var q = none.Player1;
        Core2026Proof.Add(q.Opponent, "CS2_024");
        Core2026Proof.Play(none, q, "RLK_831");
        Core2026Proof.Kill(none, q.BoardZone.Single(m => m.Card.Id == "RLK_831"));
        Check(q.Opponent.HandZone.Count == 1 && q.Opponent.HandZone.Single().Card.Id == "CS2_024",
            "RLK_831 transforms nothing when the opponent holds no minion");
    }

    private static void NerubianVizier()
    {
        CheckIdentity("RLK_834", 3, 2, 4);
        Check(Cards.FromId("RLK_834").IsRace(Race.UNDEAD), "RLK_834 prints Undead");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        KillFriendlyUndeadOnOpponentTurn(g, p);
        var before = p.HandZone.ToArray();
        Core2026Proof.Play(g, p, "RLK_834");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "RLK_834 Battlecry opens a Discover of 3 spells");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL), "RLK_834 offers spells");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        int baseCost = g.IdEntityDic[pick].Card.Cost;
        Check(g.Process(ChooseTask.Pick(p, pick)), "RLK_834 discover pick accepted");
        var chosen = p.HandZone.FirstOrDefault(c => !before.Contains(c));
        Check(chosen != null && chosen.Card.Id == pickedId && HasEnchant(chosen, "RLK_834e")
            && chosen.Cost == Math.Max(0, baseCost - 2),
            "after a friendly Undead died after the last turn, the discovered spell costs (2) less");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        var beforeLow = q.HandZone.ToArray();
        Core2026Proof.Play(low, q, "RLK_834");
        Check(q.Choice != null, "RLK_834 still Discovers without a qualifying death");
        int pickLow = q.Choice.Choices[0];
        string idLow = low.IdEntityDic[pickLow].Card.Id;
        int costLow = low.IdEntityDic[pickLow].Card.Cost;
        Check(low.Process(ChooseTask.Pick(q, pickLow)), "second RLK_834 pick accepted");
        var chosenLow = q.HandZone.FirstOrDefault(c => !beforeLow.Contains(c));
        Check(chosenLow != null && chosenLow.Card.Id == idLow && !HasEnchant(chosenLow, "RLK_834e") && chosenLow.Cost == costLow,
            "the discovered spell keeps its printed Cost without a qualifying Undead death");
    }

    private static void UmbralGeist()
    {
        CheckIdentity("RLK_914", 2, 3, 1);
        Check(Cards.FromId("RLK_914").IsRace(Race.UNDEAD), "RLK_914 prints Undead");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_914").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.SpellSchool == 6, "RLK_914 declares a Shadow spell pool");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_914");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_914"));
        Check(p.HandZone.Count == 1, "RLK_914 Deathrattle adds one card to hand");
        var spell = p.HandZone.Single();
        Check(spell.Card.Type == CardType.SPELL && spell.Card[GameTag.SPELL_SCHOOL] == 6 && spell.Cost == spell.Card.Cost,
            "the added card is a Shadow spell at its printed Cost");
    }

    private static void FlightOfTheBronze()
    {
        CheckIdentity("RLK_917", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_917")[(GameTag)2498] == 7, "RLK_917 prints Manathirst (7)");

        var low = NewGame(CardClass.PALADIN);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_917", 6);
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "RLK_917 Discovers a Dragon below Manathirst (7)");
        Check(q.Choice.Choices.All(key => low.IdEntityDic[key].Card.IsRace(Race.DRAGON)), "every offered card is a Dragon");
        int pick0 = q.Choice.Choices[0];
        Check(low.Process(ChooseTask.Pick(q, pick0)), "RLK_917 discover pick accepted");
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.IsRace(Race.DRAGON), "the chosen Dragon is added to hand");
        Check(!q.BoardZone.Any(m => m.Card.Id == "RLK_917t"), "RLK_917 summons no Drake below Manathirst (7)");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        PlayAtMana(g, p, "RLK_917", 7);
        var drake = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_917t");
        Check(drake != null && drake.AttackDamage == 5 && drake.Health == 5 && drake.HasTaunt && drake.IsRace(Race.DRAGON),
            "RLK_917 Manathirst (7) summons the 5/5 Bronze Defender with Taunt");
        Check(p.Choice != null, "RLK_917 still opens the Dragon Discover at Manathirst (7)");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, pick)), "RLK_917 discover pick accepted at Manathirst (7)");
        Check(p.HandZone.Any(c => c.Card.Id == pickedId && c.Card.IsRace(Race.DRAGON)), "the chosen Dragon is added to hand");
    }

    private static void TearReality()
    {
        CheckIdentity("NX2_001", 4, 0, 0, CardType.SPELL);
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "NX2_001").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.Scope == PoolScope.Past && pool.Filter.ExactClass == CardClass.MAGE,
            "NX2_001 declares a past Mage spell pool");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_001");
        Check(p.HandZone.Count == 2, "NX2_001 adds two spells to hand");
        var added = p.HandZone.ToArray();
        Check(added.All(c => c.Card.Type == CardType.SPELL && CardClassRules.IsAllowedInDeck(c.Card, CardClass.MAGE)),
            "both added cards are Mage spells from the declared past pool");
        Check(added.All(c => HasEnchant(c, "NX2_001e") && c.Cost == Math.Max(0, c.Card.Cost - 2)),
            "both added spells cost (2) less");
    }

    private static void LostExarch()
    {
        CheckIdentity("NX2_032", 4, 5, 4);
        Check(Cards.FromId("NX2_032").IsRace(Race.UNDEAD), "NX2_032 prints Undead");
        var empty = NewGame(CardClass.WARRIOR);
        var q = empty.Player1;
        PlayAtMana(empty, q, "NX2_032", 4);
        Check(q.RemainingMana == 0, "playing Lost Exarch with 4 mana leaves no Mana");
        Core2026Proof.Kill(empty, q.BoardZone.Single(m => m.Card.Id == "NX2_032"));
        Check(!q.BoardZone.Any(m => m.Card.Id == "RLK_018t"), "NX2_032 summons no Zombie with no Mana left");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayAtMana(g, p, "NX2_032", 10);
        Check(p.RemainingMana == 6, "Lost Exarch leaves 6 Mana after being played for 4");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "NX2_032"));
        var zombies = p.BoardZone.Where(m => m.Card.Id == "RLK_018t").ToArray();
        Check(p.RemainingMana == 0, "NX2_032 spends all remaining Mana");
        Check(zombies.Length == 6 && zombies.All(z => z.AttackDamage == 2 && z.Health == 2 && z.IsRush && z.Controller == p),
            "NX2_032 summons six 2/2 Rampaging Zombies with Rush for 6 spent Mana");
    }

    // ------------------------------------------------------------------ ROUND 6 — COMBAT / TRIGGER CARDS

    private static void FierceOutsider()
    {
        CheckIdentity("RLK_207", 1, 2, 1);
        var card = Cards.FromId("RLK_207");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.OUTCAST] == 1, "RLK_207 prints Rush and Outcast");

        // Outcast active: the played copy is appended at the right edge of the hand.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "RLK_207");
        Core2026Proof.Play(g, p, "RLK_207");
        g.AuraUpdate();
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_207e") == true,
            "RLK_207 Outcast grants the Introverted controller enchantment");
        Check(held.Cost == 0, "RLK_207 Outcast makes the next Outcast card in hand cost (1) less (1 -> 0)");

        // Not at an edge: the Outcast effect does not trigger.
        var noEdge = NewGame(CardClass.DEMONHUNTER);
        var q = noEdge.Player1;
        Core2026Proof.Add(q, "CS2_182");
        var middle = Core2026Proof.Add(q, "RLK_207");
        Core2026Proof.Add(q, "CS2_182");
        Check(middle.ZonePosition == 1, "the RLK_207 copy sits between two other cards");
        Core2026Proof.PlayEntity(noEdge, q, middle);
        Check(q.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_207e") != true,
            "RLK_207 played from the middle of hand does not trigger Outcast");
        var nextCard = Core2026Proof.Add(q, "RLK_207");
        noEdge.AuraUpdate();
        Check(nextCard.Cost == 1, "without the Outcast discount, the next Outcast card keeps its printed Cost");
    }

    private static void BrutalAnnihilan()
    {
        CheckIdentity("RLK_212", 9, 9, 9);
        var card = Cards.FromId("RLK_212");
        Check(card.IsRace(Race.DEMON) && card[GameTag.TAUNT] == 1 && card[GameTag.RUSH] == 1,
            "RLK_212 prints Demon, Taunt and Rush");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_212");
        var annihilan = p.BoardZone.Single(m => m.Card.Id == "RLK_212");
        var attacker = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn: the enemy Yeti can attack");
        Core2026Proof.Attack(g, attacker, annihilan);
        Check(annihilan.Damage == 4 && annihilan.Zone == p.BoardZone, "RLK_212 survives the 4-damage Yeti attack");
        Check(p.Opponent.Hero.Damage == 4, "RLK_212 deals the 4 damage it survived to the enemy hero");
        Check(attacker.Zone == p.Opponent.GraveyardZone, "the 4/5 attacker dies from the 9 return damage");
    }

    private static void Wither()
    {
        CheckIdentity("RLK_655", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var undeadA = Core2026Proof.Summon(p, "RLK_070t"); // 2/2 Undead
        var undeadB = Core2026Proof.Summon(p, "RLK_552"); // 3/2 Undead
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // friendly non-Undead 4/5
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 target
        Core2026Proof.Play(g, p, "RLK_655", enemy);
        Check(enemy.AttackDamage == 2 && enemy.Health == 3,
            "the target minion loses 1 Attack and 1 Health per friendly Undead (4/5 -> 2/3)");
        Check(undeadA.AttackDamage == 3 && undeadA.Health == 3, "the first friendly Undead stole 1 Attack and 1 Health (2/2 -> 3/3)");
        Check(undeadB.AttackDamage == 4 && undeadB.Health == 3, "the second friendly Undead stole 1 Attack and 1 Health (3/2 -> 4/3)");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "a non-Undead friendly minion steals nothing");
    }

    private static void ElderNadox()
    {
        CheckIdentity("RLK_658", 5, 5, 4);
        Check(Cards.FromId("RLK_658").IsRace(Race.UNDEAD), "RLK_658 prints Undead");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p, "RLK_070t"); // 2/2 Undead
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "RLK_658", victim);
        Check(victim.Zone == p.GraveyardZone, "RLK_658 destroys the friendly Undead target");
        var nadox = p.BoardZone.Single(m => m.Card.Id == "RLK_658");
        Check(nadox.AttackDamage == 7 && nadox.Health == 4, "Elder Nadox gains the destroyed Undead's 2 Attack (5/4 -> 7/4)");
        Check(yeti.AttackDamage == 6 && yeti.Health == 5 && HasEnchant(yeti, "RLK_658e"),
            "the other friendly minion gains the destroyed Undead's Attack too (4/5 -> 6/5)");

        var none = NewGame(CardClass.DRUID);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "RLK_658");
        var solo = q.BoardZone.Single(m => m.Card.Id == "RLK_658");
        Check(solo.AttackDamage == 5 && solo.Health == 4, "Elder Nadox is playable with no friendly Undead and gains nothing");
    }

    private static void KeeneyeSpotter()
    {
        CheckIdentity("RLK_827", 3, 3, 4);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_828"); // 4/2 weapon to enable hero attacks
        Core2026Proof.Play(g, p, "RLK_827");
        var spotter = p.BoardZone.Single(m => m.Card.Id == "RLK_827");
        var guard = Core2026Proof.Summon(p.Opponent, "RLK_602"); // 4/8 Taunt
        Check(g.Process(HeroAttackTask.Any(p, guard)), "hero attack into the enemy minion accepted");
        Check(guard.Zone == p.Opponent.BoardZone, "the 4/8 defender survives the 4 weapon damage");
        Check(guard.Damage == 7 && guard.Health == 1, "RLK_827 sets the attacked minion's Health to 1 after the hero attack");
        Check(spotter.Zone == p.BoardZone, "Keeneye Spotter remains in play");
    }

    private static void HopeOfQuelThalas()
    {
        CheckIdentity("RLK_828", 6, 4, 2, CardType.WEAPON);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var inHand = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_828");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "RLK_828" && weapon.AttackDamage == 4 && weapon.Durability == 2,
            "RLK_828 equips as a 4/2 weapon");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack accepted");
        Check(p.Opponent.Hero.Damage == 4, "the weapon deals 4 damage to the enemy hero");
        Check(ally.AttackDamage == 5 && ally.Health == 6, "RLK_828 gives the friendly minion on the battlefield +1/+1");
        Check(inHand.AttackDamage == 5 && inHand.Health == 6, "RLK_828 gives the friendly minion in hand +1/+1 (wherever they are)");
        var deckMinions = p.DeckZone.Where(c => c.Card.Type == CardType.MINION).OfType<Minion>().ToArray();
        Check(deckMinions.Length > 0 && deckMinions.All(m => m.AttackDamage == 5 && m.Health == 6 && HasEnchant(m, "RLK_828e")),
            "RLK_828 gives the friendly minions in the deck +1/+1 (wherever they are)");
    }

    private static void Drakuru()
    {
        CheckIdentity("RLK_913", 9, 6, 8);
        var card = Cards.FromId("RLK_913");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.WINDFURY] == 1, "RLK_913 prints Rush and Windfury");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_913");
        var drakuru = p.BoardZone.Single(m => m.Card.Id == "RLK_913");
        var prey = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g, drakuru, prey);
        Check(prey.Zone == p.Opponent.GraveyardZone, "Drakuru kills the 4/5 defender with its 6 Attack");
        var raised = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(raised != null && raised.Controller == p && raised.AttackDamage == 4 && raised.Health == 5,
            "Drakuru resurrects the killed minion on your side");

        var tough = NewGame(CardClass.SHAMAN);
        var q = tough.Player1;
        Core2026Proof.Play(tough, q, "RLK_913");
        var drakuru2 = q.BoardZone.Single(m => m.Card.Id == "RLK_913");
        var survivor = Core2026Proof.Summon(q.Opponent, "RLK_602"); // 4/8 Taunt
        Core2026Proof.Attack(tough, drakuru2, survivor);
        Check(survivor.Zone == q.Opponent.BoardZone && survivor.Damage == 6, "the 4/8 defender survives Drakuru's attack");
        Check(!q.BoardZone.Any(m => m.Card.Id == "RLK_602"), "Drakuru resurrects nothing when the attacked minion survives");
    }

    private static void Liadrin()
    {
        CheckIdentity("RLK_924", 2, 3, 2);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_924");
        var liadrin = p.BoardZone.Single(m => m.Card.Id == "RLK_924");
        var small = Core2026Proof.Summon(p, "CS2_231"); // Wisp 1/1
        Check(small.AttackDamage == 1 && small.HasDivineShield && small.IsRush && HasEnchant(small, "RLK_924e"),
            "RLK_924 gives a summoned minion with less Attack Divine Shield and Rush");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == small.Id && t.Target?.Id == enemy.Id),
            "the granted Rush makes the attack option available on the turn the minion was summoned");
        Core2026Proof.Attack(g, small, enemy);
        Check(enemy.Damage == 1 && small.Zone == p.BoardZone, "the Divine Shield absorbs the counterattack while the Wisp deals 1 damage");
        var big = Core2026Proof.Summon(p, "CS2_182"); // 4/5: Attack 4 is not less than Liadrin's 3
        Check(big.AttackDamage == 4 && big.Health == 5 && !big.HasDivineShield && !big.IsRush && !HasEnchant(big, "RLK_924e"),
            "RLK_924 does not buff a summoned minion with equal or greater Attack");
        Check(liadrin.Zone == p.BoardZone, "Liadrin remains in play");
    }

    private static void CrystalBroker()
    {
        CheckIdentity("RLK_221", 3, 3, 2);
        Check(Cards.FromId("RLK_221")[(GameTag)2498] == 5, "RLK_221 prints Manathirst (5)");
        var pools = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_221").Pools;
        Check(pools.Count == 2
            && pools.Any(p => p.Filter.MinCost == 3 && p.Filter.MaxCost == 3 && p.Destination == PoolDestination.Summon)
            && pools.Any(p => p.Filter.MinCost == 8 && p.Filter.MaxCost == 8 && p.Destination == PoolDestination.Summon),
            "RLK_221 declares the 3-Cost and 8-Cost summon pools");

        var low = NewGame(CardClass.WARRIOR);
        var q = low.Player1;
        PlayAtMana(low, q, "RLK_221", 4);
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "RLK_221", "RLK_221 summons nothing at 4 mana");

        var mid = NewGame(CardClass.WARRIOR);
        var m = mid.Player1;
        PlayAtMana(mid, m, "RLK_221", 5);
        var summoned3 = m.BoardZone.Where(x => x.Card.Id != "RLK_221").ToArray();
        Check(summoned3.Length == 1 && summoned3[0].Card.Cost == 3 && summoned3[0].Controller == m,
            "Manathirst (5) summons a random 3-Cost minion");

        var top = NewGame(CardClass.WARRIOR);
        var t = top.Player1;
        PlayAtMana(top, t, "RLK_221", 10);
        var summoned8 = t.BoardZone.Where(x => x.Card.Id != "RLK_221").ToArray();
        Check(summoned8.Length == 1 && summoned8[0].Card.Cost == 8 && summoned8[0].Controller == t,
            "Manathirst (10) summons a random 8-Cost minion instead");
    }

    private static void Whirlweaver()
    {
        CheckIdentity("NX2_003", 3, 4, 3);
        Check(Cards.FromId("NX2_003").IsRace(Race.ELEMENTAL), "NX2_003 prints Elemental");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_843", p.Opponent.Hero); // cast a spell on turn 1
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's second turn");
        Core2026Proof.Play(g, p, "NX2_003");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "NX2_003 Discovers an Elemental after a spell was cast last turn");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.IsRace(Race.ELEMENTAL)), "every offered card is an Elemental");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, pick)), "Whirlweaver discover pick accepted");
        Check(p.HandZone.Any(c => c.Card.Id == pickedId && c.Card.IsRace(Race.ELEMENTAL)), "the chosen Elemental is added to hand");

        var none = NewGame(CardClass.MAGE);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "NX2_003");
        Check(q.Choice == null, "NX2_003 does not Discover without a spell cast last turn");
    }

    private static void RottingNecromancer()
    {
        CheckIdentity("NX2_018", 4, 5, 4);
        Check(Cards.FromId("NX2_018").IsRace(Race.UNDEAD), "NX2_018 prints Undead");
        // Dredge offers the three bottom cards (DeckZone.Take(3)); PutOnTop moves the chosen original to the top (Last()).
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        var bottom = new[] { ToDeck(p, "RLK_552"), ToDeck(p, "RLK_552"), ToDeck(p, "RLK_552") };
        var top = ToDeck(p, "CS2_182");
        Core2026Proof.Play(g, p, "NX2_018");
        Check(p.Choice != null && g.GetPendingDecisions().Single().Options.Count == 3, "NX2_018 Battlecry opens the Dredge choice");
        Check(p.Choice.Choices.Count == 3 && p.Choice.Choices.All(key => g.IdEntityDic[key].Card.IsRace(Race.UNDEAD)),
            "the three Dredge offers are the Undead cards at the bottom of the deck");
        string pickedId = g.IdEntityDic[p.Choice.Choices[0]].Card.Id;
        AnswerDecision(g, 0, "NX2_018 Undead Dredge");
        Check(p.Choice == null, "the Dredge choice resolves");
        Check(p.Opponent.Hero.Damage == 5, "NX2_018 deals 5 damage to the enemy hero because the dredged card is an Undead");
        Check(pickedId == "RLK_552" && p.DeckZone.Last() == bottom[0] && p.DeckZone.Count == 4 && top.Zone == p.DeckZone,
            "the chosen Undead card is put on top of the deck and the other cards stay");

        var none = NewGame(CardClass.PRIEST);
        var q = none.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.SetasideZone.Add(q.DeckZone.Remove(card));
        var first = ToDeck(q, "CS2_182");
        ToDeck(q, "CS2_182");
        ToDeck(q, "CS2_182");
        ToDeck(q, "CS2_182");
        Core2026Proof.Play(none, q, "NX2_018");
        Check(q.Choice != null && none.GetPendingDecisions().Single().Options.Count == 3, "the fixture offers three cards to Dredge");
        Check(q.Choice.Choices.All(key => !none.IdEntityDic[key].Card.IsRace(Race.UNDEAD)), "the fixture bottom cards are non-Undead");
        AnswerDecision(none, 0, "NX2_018 non-Undead Dredge");
        Check(q.Opponent.Hero.Damage == 0 && q.DeckZone.Last() == first && q.DeckZone.Count == 4,
            "NX2_018 deals no damage when the dredged card is not an Undead; the chosen card still goes on top");
    }

    private static void RivendareHorsemen()
    {
        CheckIdentity("NX2_034", 6, 6, 6);
        Check(Cards.FromId("NX2_034").IsRace(Race.UNDEAD) && Cards.FromId("NX2_034")[GameTag.DEATHRATTLE] == 1,
            "NX2_034 prints Undead and Deathrattle");
        var tokenSpecs = new (string Id, int Keyword)[]
        {
            ("NX2_034t", 685), ("NX2_034t1", 791), ("NX2_034t2", 190)
        };
        foreach (var spec in tokenSpecs)
        {
            var token = Cards.FromId(spec.Id);
            Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 6
                && token.ATK == 6 && token.Health == 6 && !token.Collectible && token.IsRace(Race.UNDEAD)
                && token[(GameTag)spec.Keyword] == 1 && token[GameTag.DEATHRATTLE] == 1, spec.Id + " Horseman token data");
        }
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "NX2_034");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "NX2_034"));
        Check(p.DeckZone.Count == deckBefore + 3, "NX2_034 shuffles three cards into the deck");
        foreach (var spec in tokenSpecs)
            Check(p.DeckZone.Any(c => c.Card.Id == spec.Id), "NX2_034 shuffles " + spec.Id + " into the deck");

        var win = NewGame(CardClass.WARRIOR);
        var w = win.Player1;
        var horsemen = new[] { "NX2_034", "NX2_034t", "NX2_034t1", "NX2_034t2" }.Select(id => Core2026Proof.Summon(w, id)).ToArray();
        for (int i = 0; i < 3; i++) Core2026Proof.Kill(win, horsemen[i]);
        Check(win.State == State.RUNNING && w.Opponent.Hero.Health == 30 && !w.Opponent.Hero.ToBeDestroyed,
            "three Horsemen dying does not destroy the enemy hero");
        Core2026Proof.Kill(win, horsemen[3]);
        Check(w.Opponent.Hero.ToBeDestroyed || w.Opponent.Hero.Health <= 0 || win.State == State.COMPLETE,
            "when all four Horsemen have died this game, the fourth Deathrattle destroys the enemy hero");
    }

    // ------------------------------------------------------------------ ROUND 6 — INFUSE / DISCOVER / RANDOM OUTCAST

    private static void SisterSvalna()
    {
        CheckIdentity("RLK_816", 6, 6, 6);
        Check(Cards.FromId("RLK_816").IsRace(Race.UNDEAD) && Cards.FromId("RLK_816")[GameTag.BATTLECRY] == 1,
            "RLK_816 prints Undead and Battlecry");
        var token = Cards.FromId("RLK_816t3");
        Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 3 && !token.Collectible
            && token.Class == CardClass.PRIEST && token[GameTag.SPELL_SCHOOL] == 6, "RLK_816t3 is the 3-mana Priest Shadow spell token");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_816t3").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.SpellSchool == 6 && pool.ClassDomain.Contains("PRIEST"),
            "RLK_816t3 declares the Shadow spell discover pool");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_816");
        var vision = p.HandZone.SingleOrDefault(c => c.Card.Id == "RLK_816t3");
        Check(vision != null && vision.Cost == 3 && vision.Card.Type == CardType.SPELL,
            "RLK_816 Battlecry adds a Vision of Darkness to your hand");
        var before = p.HandZone.ToArray();
        Core2026Proof.PlayEntity(g, p, vision);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Vision of Darkness discovers a Shadow spell");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL
            && g.IdEntityDic[key].Card[GameTag.SPELL_SCHOOL] == 6), "every offered card is a Shadow spell");
        int pick = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[pick].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, pick)), "Vision of Darkness discover pick accepted");
        var added = p.HandZone.Where(c => !before.Contains(c)).ToArray();
        Check(added.Any(c => c.Card.Id == pickedId && c.Card[GameTag.SPELL_SCHOOL] == 6), "the chosen Shadow spell is added to hand");
        Check(added.Count(c => c.Card.Id == "RLK_816t3") == 1 && p.HandZone.Count(c => c.Card.Id == "RLK_816t3") == 1,
            "Vision of Darkness stays in your hand after being played");
    }

    private static void CalamitysGrasp()
    {
        CheckIdentity("NX2_025", 1, 1, 2, CardType.WEAPON);
        Check(Cards.FromId("NX2_025")[GameTag.DEATHRATTLE] == 1, "NX2_025 prints Deathrattle");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "NX2_025").Pools.Single();
        Check(pool.Filter.Keyword == GameTag.OUTCAST && pool.ClassDomain.Contains("DEMONHUNTER"),
            "NX2_025 declares the random Outcast card pool");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_025");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "NX2_025" && weapon.AttackDamage == 1 && weapon.Durability == 2,
            "NX2_025 equips as a 1/2 weapon");
        weapon.ToBeDestroyed = true;
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon == null, "the weapon is destroyed");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card[GameTag.OUTCAST] == 1,
            "NX2_025 Deathrattle adds a random Outcast card to your hand");
    }

    private static void StitchedCreation()
    {
        CheckIdentity("NX2_005", 3, 1, 1);
        var baseCard = Cards.FromId("NX2_005");
        Check(baseCard.IsRace(Race.UNDEAD) && baseCard[GameTag.COMBO] == 1 && baseCard[(GameTag)2498] == 8
            && baseCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "NX2_005 prints Undead, Combo, Manathirst (8) and Infuse (2)");
        var token = Cards.FromId("NX2_005t");
        Check(token != null && token.Implemented && token.Cost == 3 && token.ATK == 4 && token.Health == 4
            && !token.Collectible && token.IsRace(Race.UNDEAD), "NX2_005t is the 3-mana 4/4 infused token");

        // Base body with no Combo: Manathirst (8) active at 10 mana -> 1/1 + 4/4 = 5/5.
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_005");
        var plain = p.BoardZone.Single(m => m.Card.Id == "NX2_005");
        Check(plain.AttackDamage == 5 && plain.Health == 5 && !HasEnchant(plain, "NX2_005e") && HasEnchant(plain, "NX2_005e2"),
            "NX2_005 with no Combo gains only Manathirst (+4/+4): 1/1 -> 5/5");

        // Combo + Manathirst: 1/1 + 2/2 + 4/4 = 7/7.
        var combo = NewGame(CardClass.ROGUE);
        var q = combo.Player1;
        Core2026Proof.Play(combo, q, "CS2_231");
        Core2026Proof.Play(combo, q, "NX2_005");
        var comboBody = q.BoardZone.Single(m => m.Card.Id == "NX2_005");
        Check(comboBody.AttackDamage == 7 && comboBody.Health == 7
            && HasEnchant(comboBody, "NX2_005e") && HasEnchant(comboBody, "NX2_005e2"),
            "NX2_005 with Combo gains +2/+2 and Manathirst +4/+4: 1/1 -> 7/7");

        // Infuse (2): two friendly minion deaths while holding swap the card to the 4/4 infused token.
        var inf = NewGame(CardClass.ROGUE);
        var r = inf.Player1;
        var held = Core2026Proof.Add(r, "NX2_005");
        Check(held.Card.Id == "NX2_005" && held.Cost == 3, "before Infuse the card is the 3-mana 1/1 base printing");
        for (int i = 0; i < 2; i++)
        {
            var wisp = Core2026Proof.Summon(r, "CS2_231");
            Core2026Proof.Kill(inf, wisp);
        }
        Check(held.Card.Id == "NX2_005t" && held.Cost == 3,
            "after two friendly minion deaths while holding, NX2_005 becomes the infused 4/4 token");
        Core2026Proof.PlayEntity(inf, r, held);
        var infused = r.BoardZone.Single(m => m.Card.Id == "NX2_005t");
        Check(infused.AttackDamage == 8 && infused.Health == 8 && HasEnchant(infused, "NX2_005e2"),
            "the infused Stitched Creation enters as 4/4 and Manathirst (8) adds +4/+4: 8/8");
    }

    private static void LifeFromDeath()
    {
        CheckIdentity("NX2_011", 6, 0, 0, CardType.SPELL);
        var baseCard = Cards.FromId("NX2_011");
        Check(baseCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 6 && baseCard[GameTag.SPELL_SCHOOL] == 4,
            "NX2_011 prints Infuse (6) and is a Nature spell");
        var token = Cards.FromId("NX2_011t");
        Check(token != null && token.Implemented && token.Cost == 1 && token.Type == CardType.SPELL && !token.Collectible
            && token[GameTag.SPELL_SCHOOL] == 4, "NX2_011t is the 1-mana infused Nature spell token");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "NX2_011");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == deck - 3, "base Life from Death draws 3 cards for 6 mana");

        var inf = NewGame(CardClass.DRUID);
        var r = inf.Player1;
        var held = Core2026Proof.Add(r, "NX2_011");
        Check(held.Card.Id == "NX2_011" && held.Cost == 6, "before Infuse the card is the 6-mana base printing");
        for (int i = 0; i < 5; i++)
        {
            var wisp = Core2026Proof.Summon(r, "CS2_231");
            Core2026Proof.Kill(inf, wisp);
        }
        Check(held.Card.Id == "NX2_011", "five friendly minion deaths are not enough for Infuse (6)");
        var last = Core2026Proof.Summon(r, "CS2_231");
        Core2026Proof.Kill(inf, last);
        Check(held.Card.Id == "NX2_011t" && held.Cost == 1,
            "after six friendly minion deaths while holding, NX2_011 becomes the 1-mana infused token");
        int hand = r.HandZone.Count;
        int deck2 = r.DeckZone.Count;
        Core2026Proof.PlayEntity(inf, r, held);
        Check(r.HandZone.Count == hand - 1 + 3 && r.DeckZone.Count == deck2 - 3, "the infused token draws 3 cards for 1 mana");
    }

    // ------------------------------------------------------------------ ROUND 9 — TRACTABLE TAILS

    private static void Felerin()
    {
        CheckIdentity("RLK_215", 4, 3, 3);
        Check(Cards.FromId("RLK_215")[GameTag.BATTLECRY] == 1, "RLK_215 prints Battlecry");
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_215").Pools.Single();
        Check(pool.Filter.Keyword == GameTag.OUTCAST && pool.ClassDomain.Contains("DEMONHUNTER"),
            "RLK_215 declares the random Outcast card pool");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var middle = Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_215");
        Check(p.HandZone.Count == 3, "RLK_215 adds two Outcast cards around the existing hand card");
        var hand = p.HandZone.ToArray();
        Check(hand[0].Card[GameTag.OUTCAST] == 1 && hand[2].Card[GameTag.OUTCAST] == 1 && hand[1] == middle,
            "one random Outcast card is added to the left side and one to the right side of the hand");
        Check(hand[0].Cost == Math.Max(0, hand[0].Card.Cost - 2) && hand[2].Cost == Math.Max(0, hand[2].Card.Cost - 2),
            "both added Outcast cards cost (2) less");
    }

    private static void ScourgeSupplies()
    {
        CheckIdentity("RLK_533", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        ToDeck(p, "CS2_171");
        ToDeck(p, "CS2_120");
        ToDeck(p, "CS2_024");
        Core2026Proof.Play(g, p, "RLK_533");
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 3, "RLK_533 draws 3 cards");
        var decision = g.GetPendingDecisions().Single();
        Check(decision.Options.Count == 3, "RLK_533 asks to choose one of the three drawn cards");
        Check(decision.Options.All(o => g.IdEntityDic.ContainsKey(o.OptionId)), "each choice option maps to a real hand entity");
        var pick = decision.Options.First(o => g.IdEntityDic[o.OptionId].Card.Id == "CS2_120");
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { pick.OptionId }), out var why),
            "hand discard choice accepted " + why);
        Check(p.HandZone.Count == 2 && p.HandZone.All(x => x.Card.Id != "CS2_120"), "the chosen card leaves the hand");
        Check(p.GraveyardZone.Any(x => x.Card.Id == "CS2_120") && p.NumDiscardedThisGame == 1, "the chosen card is discarded");
        Check(p.HandZone.Any(x => x.Card.Id == "CS2_171") && p.HandZone.Any(x => x.Card.Id == "CS2_024"),
            "the other two drawn cards remain in hand");
    }

    private static void AmorphousSlime()
    {
        CheckIdentity("RLK_540", 5, 5, 3);
        var card = Cards.FromId("RLK_540");
        Check(card[GameTag.BATTLECRY] == 1 && card[GameTag.DEATHRATTLE] == 1, "RLK_540 prints Battlecry and Deathrattle");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Add(p, "RLK_070t"); // Undead 2/2
        Core2026Proof.Add(p, "CS2_024"); // spell filler
        Core2026Proof.Play(g, p, "RLK_540");
        var slime = p.BoardZone.Single(m => m.Card.Id == "RLK_540");
        Check(p.NumDiscardedThisGame == 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_024",
            "RLK_540 discards the random Undead in hand and keeps the other card");
        Check(p.GraveyardZone.Any(x => x.Card.Id == "RLK_070t"), "the discarded Undead is in the graveyard");
        var marker = slime.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "RLK_540e");
        Check(marker != null && marker[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0, "RLK_540 stores the discarded card's asset id on the Morphing enchantment");
        Core2026Proof.Kill(g, slime);
        var copy = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_070t");
        Check(copy != null && copy.AttackDamage == 2 && copy.Health == 2 && copy.Controller == p,
            "RLK_540 Deathrattle summons a copy of the discarded Undead");

        var none = NewGame(CardClass.WARLOCK);
        var q = none.Player1;
        Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Play(none, q, "RLK_540");
        Check(q.NumDiscardedThisGame == 0 && q.HandZone.Count == 1, "RLK_540 discards nothing without an Undead in hand");
        Core2026Proof.Kill(none, q.BoardZone.Single(m => m.Card.Id == "RLK_540"));
        Check(q.BoardZone.Count == 0, "RLK_540 summons nothing when no Undead was discarded");
    }

    private static void HalduronBrightwing()
    {
        CheckIdentity("RLK_820", 3, 3, 4);
        var deck = Enumerable.Repeat("RLK_843", 10).Concat(Enumerable.Repeat("RLK_909", 10))
            .Concat(Enumerable.Repeat("CS2_182", 10)).ToArray();
        var g = NewGame(CardClass.HUNTER, deck);
        var p = g.Player1;
        var handArcane = Core2026Proof.Add(p, "RLK_843");
        var handShadow = Core2026Proof.Add(p, "RLK_909");
        var handMinion = Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_820");
        Check(handArcane[GameTag.SPELLPOWER] == 1 && HasEnchant(handArcane, "RLK_826e"),
            "RLK_820 gives the Arcane spell in hand Spell Damage +1");
        var deckArcane = p.DeckZone.Where(c => c.Card.Id == "RLK_843").ToArray();
        var deckShadow = p.DeckZone.Where(c => c.Card.Id == "RLK_909").ToArray();
        Check(deckArcane.Length > 0 && deckArcane.All(c => c[GameTag.SPELLPOWER] == 1 && HasEnchant(c, "RLK_826e")),
            "RLK_820 gives every Arcane spell in the deck Spell Damage +1");
        Check(deckShadow.Length > 0 && deckShadow.All(c => c[GameTag.SPELLPOWER] == 0 && !HasEnchant(c, "RLK_826e")),
            "RLK_820 leaves Shadow spells in the deck untouched");
        Check(handShadow[GameTag.SPELLPOWER] == 0 && handMinion[GameTag.SPELLPOWER] == 0,
            "RLK_820 leaves non-Arcane hand cards untouched");
    }

    private static void UndyingAllies()
    {
        CheckIdentity("RLK_823", 0, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_823")[GameTag.SPELL_SCHOOL] == 6, "RLK_823 is a Shadow spell");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_823");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_823e") == true,
            "RLK_823 applies the Grave Calling enchantment to the controller");
        Core2026Proof.Play(g, p, "RLK_070t"); // Undead 2/2
        var undead = p.BoardZone.Single(m => m.Card.Id == "RLK_070t");
        Check(undead[GameTag.REBORN] == 1 && undead[GameTag.HAS_BEEN_REBORN] == 0, "an Undead played this turn gets Reborn");
        Core2026Proof.Play(g, p, "CS2_182");
        var yeti = p.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(yeti[GameTag.REBORN] == 0, "a non-Undead played this turn does not get Reborn");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_823e") != true,
            "Grave Calling expires at the end of the turn");
        Core2026Proof.Play(g, p, "RLK_070t");
        var later = p.BoardZone.Where(m => m.Card.Id == "RLK_070t" && m != undead).Single();
        Check(later[GameTag.REBORN] == 0, "an Undead played on a later turn does not get Reborn");
    }

    private static void Shockspitter()
    {
        CheckIdentity("RLK_825", 4, 3, 3);
        var card = Cards.FromId("RLK_825");
        Check(card.IsRace(Race.BEAST) && card[GameTag.BATTLECRY] == 1 && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "RLK_825 is a Beast with Battlecry and printed base damage 1");
        var fresh = NewGame(CardClass.HUNTER);
        var q = fresh.Player1;
        Core2026Proof.Play(fresh, q, "RLK_825", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 1, "RLK_825 deals its base 1 damage with no hero attacks this game");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_828"); // 4/2 weapon
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "first hero attack accepted");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's second turn");
        Core2026Proof.Attack(g, ally, p.Opponent.Hero); // a minion attack must not improve RLK_825; RLK_828 buffed it to 5 Attack
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "second hero attack accepted");
        Check(p.Opponent.Hero.Damage == 13, "two hero attacks (4 + 4) and the RLK_828-buffed minion attack (5) dealt 13 damage");
        Core2026Proof.Play(g, p, "RLK_825", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 16, "RLK_825 deals 1 + 2 hero attacks = 3 damage (the minion attack does not count)");
    }

    private static void Ransack()
    {
        CheckIdentity("NX2_004", 0, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "NX2_004", yeti);
        Check(yeti.Damage == 1, "NX2_004 deals 1 damage with no other-class card played this turn");

        var boosted = NewGame(CardClass.ROGUE);
        var q = boosted.Player1;
        var target = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(boosted, q, "RLK_843", q.Opponent.Hero); // a Mage spell played by the Rogue
        Check(q.CardsPlayedThisTurn.Any(card => CardClassRules.IsFromAnotherClass(card, q.HeroClass)),
            "another-class card was played this turn");
        Check(q.Opponent.Hero.Damage == 3, "the Arcane Bolt dealt its Manathirst damage");
        Core2026Proof.Play(boosted, q, "NX2_004", target);
        Check(target.Damage == 4, "NX2_004 deals 4 damage after a card from another class was played this turn");
    }

    private static void Zombeees()
    {
        CheckIdentity("NX2_013", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("NX2_013")[GameTag.SECRET] == 1, "NX2_013 is a Secret");
        var token = Cards.FromId("NX2_013t");
        Check(token != null && token.Implemented && token.Cost == 1 && token.ATK == 1 && token.Health == 1 && !token.Collectible
            && token.IsRace(Race.BEAST) && token.IsRace(Race.UNDEAD), "NX2_013t is the 1/1 Zombee Undead Beast token");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_013");
        Check(p.SecretZone.Count == 1, "NX2_013 is played as a Secret");
        Core2026Proof.Play(g, p, "CS2_182");
        Check(p.SecretZone.Count == 1 && !p.BoardZone.Any(m => m.Card.Id == "NX2_013t"),
            "the Secret does not trigger on your own minion");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn");
        var played = (Minion)Core2026Proof.Play(g, p.Opponent, "CS2_182");
        Check(p.SecretZone.Count == 0, "the Secret triggers and is revealed when the opponent plays a minion");
        Check(played.Damage == 4 && played.Zone == p.Opponent.BoardZone, "four 1/1 Zombees each attack the played minion (4 damage)");
        Check(!p.BoardZone.Any(m => m.Card.Id == "NX2_013t"), "the 1/1 Zombees die to the 4-Attack counterattack");
    }

    private static void WretchedExile()
    {
        CheckIdentity("RLK_210", 2, 2, 3);
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_210").Pools.Single();
        Check(pool.Filter.Keyword == GameTag.OUTCAST && pool.ClassDomain.Contains("DEMONHUNTER"),
            "RLK_210 declares the random Outcast card pool");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_210");
        Core2026Proof.Play(g, p, "RLK_207"); // appended at the right edge: Outcast is active
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card[GameTag.OUTCAST] == 1,
            "after you play an Outcast card, RLK_210 adds a random Outcast card to your hand");

        var noEdge = NewGame(CardClass.DEMONHUNTER);
        var q = noEdge.Player1;
        Core2026Proof.Play(noEdge, q, "RLK_210");
        Core2026Proof.Add(q, "CS2_182");
        var middle = Core2026Proof.Add(q, "RLK_207");
        Core2026Proof.Add(q, "CS2_182");
        Check(middle.ZonePosition == 1, "the Outcast card sits in the middle of the hand");
        Core2026Proof.PlayEntity(noEdge, q, middle);
        Check(q.HandZone.Count == 2 && q.HandZone.All(c => c.Card[GameTag.OUTCAST] == 0),
            "playing an Outcast card from the middle of hand does not trigger RLK_210");
    }

    private static void DevourerOfSouls()
    {
        CheckIdentity("RLK_538", 1, 1, 3);
        Check(Cards.FromId("RLK_538").IsRace(Race.UNDEAD), "RLK_538 prints Undead");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_538");
        var devourer = p.BoardZone.Single(m => m.Card.Id == "RLK_538");
        var plain = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(g, plain);
        Check(devourer.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_538e") != true,
            "a friendly minion without a Deathrattle grants nothing");
        var enemyGhoul = Core2026Proof.Summon(p.Opponent, "RLK_070");
        Core2026Proof.Kill(g, enemyGhoul);
        Check(devourer.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_538e") != true,
            "an enemy Deathrattle minion grants nothing");
        var peasant = Core2026Proof.Summon(p, "RLK_070"); // Deathrattle: Summon a 2/2 Undead Peasant
        Core2026Proof.Kill(g, peasant);
        var copied = devourer.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "RLK_538e");
        Check(copied != null && copied[GameTag.TAG_SCRIPT_DATA_NUM_1] == peasant.Card.AssetId,
            "RLK_538 copies the friendly minion's printed Deathrattle into a Devoured Soul enchantment");
        var ownToken = p.BoardZone.Count(m => m.Card.Id == "RLK_070t");
        Check(ownToken == 1, "the dead peasant's own Deathrattle summoned one 2/2 Undead Peasant");
        Core2026Proof.Kill(g, devourer);
        var tokens = p.BoardZone.Where(m => m.Card.Id == "RLK_070t").ToArray();
        Check(tokens.Length == 2 && tokens.All(m => m.AttackDamage == 2 && m.Health == 2),
            "the gained Deathrattle summons another 2/2 Undead Peasant when the Devourer dies");

        var granted = NewGame(CardClass.WARLOCK);
        var q = granted.Player1;
        Core2026Proof.Play(granted, q, "RLK_538");
        var dev = q.BoardZone.Single(m => m.Card.Id == "RLK_538");
        var ally = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(granted, q, "RLK_867", ally); // grants: Deathrattle: Summon a 2/2 Zombie with Rush
        Check(ally.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_867e") == true,
            "the friendly Yeti carries the granted Necro-Lit Deathrattle enchantment");
        Core2026Proof.Kill(granted, ally);
        Check(dev.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_538e") == true,
            "RLK_538 also copies a Deathrattle granted by an enchantment");
        var ownZombie = q.BoardZone.Count(m => m.Card.Id == "RLK_018t");
        Check(ownZombie == 1, "the haunted minion's own granted Deathrattle summoned one 2/2 Rampaging Zombie with Rush");
        Core2026Proof.Kill(granted, dev);
        var zombies = q.BoardZone.Where(m => m.Card.Id == "RLK_018t").ToArray();
        Check(zombies.Length == 2 && zombies.All(m => m.AttackDamage == 2 && m.Health == 2 && m.IsRush),
            "the copied granted Deathrattle summons another 2/2 Rampaging Zombie with Rush when the Devourer dies");
    }

    private static void HauntingNightmare()
    {
        CheckIdentity("RLK_822", 3, 4, 3);
        Check(Cards.FromId("RLK_822").IsRace(Race.UNDEAD) && Cards.FromId("RLK_822")[GameTag.DEATHRATTLE] == 1,
            "RLK_822 prints Undead and Deathrattle");
        var token = Cards.FromId("RLK_822t");
        Check(token != null && token.Implemented && token.Cost == 3 && token.ATK == 4 && token.Health == 3 && !token.Collectible,
            "RLK_822t is the 4/3 Haunted Soldier token");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, "CS2_182");
        var boar = Core2026Proof.Add(p, "CS2_171");
        Core2026Proof.Play(g, p, "RLK_822");
        var nightmare = p.BoardZone.Single(m => m.Card.Id == "RLK_822");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_822e") != true, "no haunt exists before the Nightmare dies");
        Core2026Proof.Kill(g, nightmare);
        var mark = p.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "RLK_822e");
        Check(mark != null && (mark[GameTag.TAG_SCRIPT_DATA_NUM_1] == yeti.Id || mark[GameTag.TAG_SCRIPT_DATA_NUM_1] == boar.Id),
            "RLK_822 Deathrattle haunts a card in your hand (Cold Sweat remembers its entity id)");
        int hauntedId = mark[GameTag.TAG_SCRIPT_DATA_NUM_1];
        var unhaunted = hauntedId == yeti.Id ? boar : yeti;
        var chosen = hauntedId == yeti.Id ? yeti : boar;
        Core2026Proof.PlayEntity(g, p, unhaunted);
        Check(!p.BoardZone.Any(m => m.Card.Id == "RLK_822t")
            && p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_822e") == true,
            "playing a different card does not summon the Haunted Soldier");
        Core2026Proof.PlayEntity(g, p, chosen);
        var soldier = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_822t");
        Check(soldier != null && soldier.AttackDamage == 4 && soldier.Health == 3 && soldier.Controller == p,
            "playing the haunted card summons the 4/3 Haunted Soldier");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_822e") != true,
            "the haunt is consumed after the haunted card is played");

        var empty = NewGame(CardClass.PRIEST);
        var r = empty.Player1;
        Core2026Proof.Play(empty, r, "RLK_822");
        Core2026Proof.Kill(empty, r.BoardZone.Single(m => m.Card.Id == "RLK_822"));
        Check(r.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_822e") != true,
            "RLK_822 haunts nothing when the hand is empty");
    }

    // ------------------------------------------------------------------ ROUND 12 — REPEAT / DEATHRATTLE

    private static void Vexallus()
    {
        CheckIdentity("RLK_541", 5, 3, 5);
        Check(Cards.FromId("RLK_541").IsRace(Race.ELEMENTAL), "RLK_541 is an Elemental");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_541");
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_541"), "Vexallus is on the board");
        Core2026Proof.Play(g, p, "RLK_843", p.Opponent.Hero); // Arcane Bolt: Arcane spell, 3 damage at Manathirst (10)
        Check(p.Opponent.Hero.Damage == 6, "an Arcane spell cast with Vexallus on the board resolves twice (3 + 3 damage)");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: Frost spell, 3 damage
        Check(p.Opponent.Hero.Damage == 9, "a non-Arcane spell still resolves once (3 damage)");
        var noVex = NewGame(CardClass.MAGE);
        var q = noVex.Player1;
        Core2026Proof.Play(noVex, q, "RLK_843", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 3, "without Vexallus the same Arcane spell resolves once");
    }

    private static void ScourgeTroll()
    {
        CheckIdentity("RLK_912", 1, 1, 3);
        Check(Cards.FromId("RLK_912").IsRace(Race.UNDEAD), "RLK_912 prints Undead");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_912");
        var troll = p.BoardZone.Single(m => m.Card.Id == "RLK_912");
        Core2026Proof.Play(g, p, "RLK_867", troll); // grants "Deathrattle: Summon a 2/2 Zombie with Rush"
        Check(troll.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_867e") == true,
            "Scourge Troll carries the given Necro-Lit Deathrattle");
        Core2026Proof.Kill(g, troll);
        var zombies = p.BoardZone.Where(m => m.Card.Id == "RLK_018t").ToArray();
        Check(zombies.Length == 2 && zombies.All(z => z.AttackDamage == 2 && z.Health == 2 && z.IsRush),
            "a Deathrattle given to Scourge Troll triggers twice: two 2/2 Rampaging Zombies with Rush");
        var control = NewGame(CardClass.SHAMAN);
        var q = control.Player1;
        var plain = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(control, q, "RLK_867", plain);
        Core2026Proof.Kill(control, plain);
        Check(q.BoardZone.Count(m => m.Card.Id == "RLK_018t") == 1,
            "the same Deathrattle granted to an ordinary minion triggers only once");
    }

    // ------------------------------------------------------------------ ROUND 12 — CONCOCTION PACKAGE

    private static void ConcoctionPackage()
    {
        var basicIds = new[] { "RLK_570t1", "RLK_570t2", "RLK_570t3", "RLK_570t4", "RLK_570t5" };
        var mixedIds = new[]
        {
            "RLK_570t1t1", "RLK_570t1t2", "RLK_570t1t3", "RLK_570t1t4", "RLK_570t2t1", "RLK_570t2t2", "RLK_570t3t",
            "RLK_570t4t1", "RLK_570t4t2", "RLK_570t4t3", "RLK_570tt1", "RLK_570tt2", "RLK_570tt3", "RLK_570tt4", "RLK_570tt5"
        };
        CheckIdentity("RLK_568", 1, 1, 2);
        CheckIdentity("RLK_570", 2, 3, 2);
        CheckIdentity("RLK_571", 3, 2, 4);
        CheckIdentity("RLK_572", 2, 1, 4);
        foreach (var id in basicIds)
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Class == CardClass.ROGUE
                && token.Cost == 3 && !token.Collectible && token[(GameTag)2500] == 1,
                id + " is a registered 3-cost Rogue basic Concoction token");
        }
        foreach (var id in mixedIds)
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Name == "Mixed Concoction" && token.Type == CardType.SPELL
                && token.Class == CardClass.ROGUE && token.Cost == 3 && !token.Collectible && token[(GameTag)2500] == 1,
                id + " is a registered 3-cost Rogue Mixed Concoction token");
        }
        var declared = OfflinePoolDeclarations.Cards;
        Check(new[] { "RLK_570t1", "RLK_570t1t1", "RLK_570t1t2", "RLK_570t1t3", "RLK_570t1t4", "RLK_570tt1" }
            .All(id => declared.Single(d => d.CardId == id).Pools.Any(p => p.Name == "3-cost-minion"
                && p.Filter.Type == CardType.MINION && p.Filter.MinCost == 3 && p.Filter.MaxCost == 3)),
            "Slimy Concoction tokens declare the random 3-Cost minion pool");
        Check(new[] { "RLK_570t4", "RLK_570t1t1", "RLK_570t4t1", "RLK_570t4t2", "RLK_570t4t3", "RLK_570tt3" }
            .All(id => declared.Single(d => d.CardId == id).Pools.Any(p => p.Name == "other-class-card"
                && p.Filter.ClassMode == PoolClassMode.OtherClass)),
            "Hazy Concoction tokens declare the other-class card pool");

        // ---- generators: random basic Concoction, and automatic in-hand mixing with an existing basic Concoction.
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_568");
        Check(p.HandZone.Count == 1 && basicIds.Contains(p.HandZone.Single().Card.Id) && p.HandZone.Single().Cost == 3,
            "RLK_568 Battlecry adds one random basic Concoction to hand");
        Core2026Proof.Play(g, p, "RLK_568");
        Check(p.HandZone.Count == 1 && mixedIds.Contains(p.HandZone.Single().Card.Id) && p.HandZone.Single().Cost == 3,
            "a second Concoction added while holding a basic Concoction mixes the pair into one official Mixed Concoction");

        // ---- each basic Concoction resolves its printed effect, then adds another random basic Concoction to hand.
        {
            var g1 = NewGame(CardClass.ROGUE);
            var p1 = g1.Player1;
            var slimy = Core2026Proof.Add(p1, "RLK_570t1");
            Core2026Proof.PlayEntity(g1, p1, slimy);
            Check(p1.BoardZone.Count == 1 && p1.BoardZone.Single().Card.Type == CardType.MINION && p1.BoardZone.Single().Card.Cost == 3,
                "Slimy Concoction summons a random 3-Cost minion");
            Check(p1.HandZone.Count == 1 && basicIds.Contains(p1.HandZone.Single().Card.Id) && p1.HandZone.Single().Card[(GameTag)2500] == 1,
                "Slimy Concoction adds another random basic Concoction to hand");
        }
        {
            var g2 = NewGame(CardClass.ROGUE);
            var p2 = g2.Player1;
            var first = Core2026Proof.Summon(p2.Opponent, "CS2_182");
            var second = Core2026Proof.Summon(p2.Opponent, "CS2_120");
            var dreadful = Core2026Proof.Add(p2, "RLK_570t2");
            Core2026Proof.PlayEntity(g2, p2, dreadful);
            Check(p2.Opponent.BoardZone.Count == 1 && (first.Zone != p2.Opponent.BoardZone || second.Zone != p2.Opponent.BoardZone),
                "Dreadful Concoction destroys one random enemy minion");
            Check(p2.HandZone.Count == 1 && basicIds.Contains(p2.HandZone.Single().Card.Id),
                "Dreadful Concoction adds another random basic Concoction to hand");
        }
        {
            var g3 = NewGame(CardClass.ROGUE);
            var p3 = g3.Player1;
            var target = Core2026Proof.Summon(p3.Opponent, "CS2_182"); // 4/5
            var bubbling = Core2026Proof.Add(p3, "RLK_570t3");
            Core2026Proof.PlayEntity(g3, p3, bubbling, target);
            Check(target.Damage == 3 && target.Zone == p3.Opponent.BoardZone, "Bubbling Concoction deals 3 damage to the chosen target");
            Check(p3.HandZone.Count == 1 && basicIds.Contains(p3.HandZone.Single().Card.Id),
                "Bubbling Concoction adds another random basic Concoction to hand");
        }
        {
            var g4 = NewGame(CardClass.ROGUE);
            var p4 = g4.Player1;
            var hazy = Core2026Proof.Add(p4, "RLK_570t4");
            Core2026Proof.PlayEntity(g4, p4, hazy);
            Check(p4.HandZone.Count == 2, "Hazy Concoction adds an other-class card and the random basic Concoction reminder");
            var other = p4.HandZone.SingleOrDefault(c => c.Card[(GameTag)2500] != 1);
            var reminder = p4.HandZone.SingleOrDefault(c => c.Card[(GameTag)2500] == 1);
            Check(other != null && other.Card.Class != CardClass.ROGUE && other.Card.Class != CardClass.NEUTRAL,
                "Hazy Concoction adds a card from another class");
            Check(other.Cost == Math.Max(0, other.Card.Cost - 3), "the added other-class card costs (3) less");
            Check(reminder != null && basicIds.Contains(reminder.Card.Id) && reminder.Cost == 3,
                "Hazy Concoction's reminder adds a random basic Concoction at normal cost");
        }
        {
            var g5 = NewGame(CardClass.ROGUE);
            var p5 = g5.Player1;
            int deck = p5.DeckZone.Count;
            var gleaming = Core2026Proof.Add(p5, "RLK_570t5");
            Core2026Proof.PlayEntity(g5, p5, gleaming);
            Check(p5.HandZone.Count == 3 && p5.DeckZone.Count == deck - 2 && p5.HandZone.Count(c => basicIds.Contains(c.Card.Id)) == 1,
                "Gleaming Concoction draws 2 cards and adds another random basic Concoction to hand");
        }

        // ---- all 15 official Mixed Concoctions resolve and add no reminder. Targeted ones choose the enemy hero.
        var targetedMixed = new HashSet<string> { "RLK_570t1t3", "RLK_570t2t1", "RLK_570t3t", "RLK_570t4t2", "RLK_570tt2" };
        foreach (var mixedId in mixedIds)
        {
            var mg = NewGame(CardClass.ROGUE);
            var mp = mg.Player1;
            Core2026Proof.Summon(mp.Opponent, "CS2_182");
            var token = Core2026Proof.Add(mp, mixedId);
            Check(token.Cost == 3 && token.Card.Id == mixedId, mixedId + " enters hand as the expected 3-cost token");
            Core2026Proof.PlayEntity(mg, mp, token, targetedMixed.Contains(mixedId) ? (ICharacter)mp.Opponent.Hero : null);
            Check(mp.HandZone.All(c => c.Card[(GameTag)2500] != 1), mixedId + " resolves without adding a reminder Concoction");
        }
        // Representative printed effects of Mixed Concoctions.
        {
            var m1 = NewGame(CardClass.ROGUE);
            var q1 = m1.Player1;
            int deck1 = q1.DeckZone.Count;
            Core2026Proof.PlayEntity(m1, q1, Core2026Proof.Add(q1, "RLK_570tt5"));
            Check(q1.HandZone.Count == 4 && q1.DeckZone.Count == deck1 - 4, "Mixed Concoction (Gleaming-Gleaming) draws 4 cards");
        }
        {
            var m2 = NewGame(CardClass.ROGUE);
            var q2 = m2.Player1;
            Core2026Proof.PlayEntity(m2, q2, Core2026Proof.Add(q2, "RLK_570t3t"), q2.Opponent.Hero);
            Check(q2.Opponent.Hero.Damage == 6 && q2.HandZone.Count == 0, "Mixed Concoction (Bubbling-Bubbling) deals 3 damage twice to the chosen target");
        }
        {
            var m3 = NewGame(CardClass.ROGUE);
            var q3 = m3.Player1;
            Core2026Proof.Summon(q3.Opponent, "CS2_182");
            Core2026Proof.Summon(q3.Opponent, "CS2_120");
            Core2026Proof.Summon(q3.Opponent, "CS2_171");
            Core2026Proof.PlayEntity(m3, q3, Core2026Proof.Add(q3, "RLK_570t2t2"));
            Check(q3.Opponent.BoardZone.Count == 1 && q3.HandZone.Count == 0, "Mixed Concoction (Dreadful-Dreadful) destroys two random enemy minions");
        }
        {
            var m4 = NewGame(CardClass.ROGUE);
            var q4 = m4.Player1;
            int deck4 = q4.DeckZone.Count;
            Core2026Proof.PlayEntity(m4, q4, Core2026Proof.Add(q4, "RLK_570tt1"));
            Check(q4.BoardZone.Count == 1 && q4.BoardZone.Single().Card.Cost == 3 && q4.HandZone.Count == 2 && q4.DeckZone.Count == deck4 - 2,
                "Mixed Concoction (Gleaming-Slimy) draws 2 cards and summons a random 3-Cost minion");
        }
        {
            var m5 = NewGame(CardClass.ROGUE);
            var q5 = m5.Player1;
            var victim = Core2026Proof.Summon(q5.Opponent, "CS2_182");
            Core2026Proof.PlayEntity(m5, q5, Core2026Proof.Add(q5, "RLK_570tt2"), victim);
            Check(victim.Damage == 3 && q5.Opponent.BoardZone.Contains(victim) && q5.HandZone.Count == 2,
                "Mixed Concoction (Bubbling-Gleaming) deals 3 damage to the chosen target and draws 2 cards");
        }
        {
            var m6 = NewGame(CardClass.ROGUE);
            var q6 = m6.Player1;
            Core2026Proof.PlayEntity(m6, q6, Core2026Proof.Add(q6, "RLK_570t4t3"));
            Check(q6.HandZone.Count == 2 && q6.HandZone.All(c => c.Card.Class != CardClass.ROGUE && c.Card.Class != CardClass.NEUTRAL
                && c.Cost == Math.Max(0, c.Card.Cost - 3)), "Mixed Concoction (Hazy-Hazy) adds two other-class cards that each cost (3) less");
        }
        {
            var m7 = NewGame(CardClass.ROGUE);
            var q7 = m7.Player1;
            Core2026Proof.Summon(q7.Opponent, "CS2_182");
            Core2026Proof.PlayEntity(m7, q7, Core2026Proof.Add(q7, "RLK_570t1t2"));
            Check(q7.BoardZone.Count == 1 && q7.BoardZone.Single().Card.Cost == 3 && q7.Opponent.BoardZone.Count == 0 && q7.HandZone.Count == 0,
                "Mixed Concoction (Slimy-Dreadful) summons a random 3-Cost minion and destroys the random enemy minion");
        }
        {
            var m8 = NewGame(CardClass.ROGUE);
            var q8 = m8.Player1;
            Core2026Proof.PlayEntity(m8, q8, Core2026Proof.Add(q8, "RLK_570t1t1"));
            Check(q8.BoardZone.Count == 1 && q8.BoardZone.Single().Card.Cost == 3 && q8.HandZone.Count == 1
                && q8.HandZone.Single().Card.Class != CardClass.ROGUE && q8.HandZone.Single().Card.Class != CardClass.NEUTRAL
                && q8.HandZone.Single().Cost == Math.Max(0, q8.HandZone.Single().Card.Cost - 3),
                "Mixed Concoction (Slimy-Hazy) summons a random 3-Cost minion and adds an other-class card costing (3) less");
        }

        // ---- RLK_570 Ghoulish Alchemist: next Concoction costs (0); Doctored is consumed by that Concoction.
        {
            var d1 = NewGame(CardClass.ROGUE);
            var r1 = d1.Player1;
            Core2026Proof.Play(d1, r1, "RLK_570");
            Check(r1.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_570e4") == true,
                "RLK_570 applies the Doctored enchantment to the controller");
            Core2026Proof.Play(d1, r1, "RLK_568");
            var discounted = r1.HandZone.Single();
            Check(basicIds.Contains(discounted.Card.Id) && discounted.Cost == 0, "the next Concoction added costs (0) under Doctored");
            Core2026Proof.PlayEntity(d1, r1, discounted, discounted.Card.Id == "RLK_570t3" ? (ICharacter)r1.Opponent.Hero : null);
            Check(r1.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_570e4") != true, "playing the discounted Concoction consumes Doctored");
            var reminder = r1.HandZone.Single();
            Check(basicIds.Contains(reminder.Card.Id) && reminder.Cost == 3,
                "the reminder Concoction added after Doctored was consumed costs normal (3)");
            Core2026Proof.Play(d1, r1, "RLK_568");
            Check(r1.HandZone.Count == 1 && mixedIds.Contains(r1.HandZone.Single().Card.Id) && r1.HandZone.Single().Cost == 3,
                "the next, mixed Concoction costs normal (3)");
        }
        {
            // Doctored waits through unrelated cards and is only consumed by a Concoction.
            var d2 = NewGame(CardClass.ROGUE);
            var r2 = d2.Player1;
            Core2026Proof.Play(d2, r2, "RLK_570");
            Core2026Proof.Play(d2, r2, "RLK_568");
            var held = r2.HandZone.Single();
            Core2026Proof.Play(d2, r2, "CS2_024", r2.Opponent.Hero); // non-Concoction spell
            Check(held.Cost == 0 && r2.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_570e4") == true,
                "playing a non-Concoction spell leaves the Doctored discount intact");
            Core2026Proof.PlayEntity(d2, r2, held, held.Card.Id == "RLK_570t3" ? (ICharacter)r2.Opponent.Hero : null);
            Check(r2.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_570e4") != true, "the held Concoction is still free and consumes Doctored");
        }

        // ---- RLK_571 Vile Apothecary: end-of-turn random Concoction.
        {
            var v1 = NewGame(CardClass.ROGUE);
            var a1 = v1.Player1;
            Core2026Proof.Play(v1, a1, "RLK_571");
            Check(a1.HandZone.Count == 0, "no Concoction before the turn ends");
            Core2026Proof.End(v1);
            Check(v1.CurrentPlayer == a1.Opponent && a1.HandZone.Count == 1 && basicIds.Contains(a1.HandZone.Single().Card.Id),
                "RLK_571 adds a random basic Concoction at the end of your turn");
            Core2026Proof.End(v1);
            Check(v1.CurrentPlayer == a1 && a1.HandZone.Count(c => basicIds.Contains(c.Card.Id)) == 1,
                "RLK_571 does not trigger at the opponent's end of turn (only the turn-start draw was added)");
        }

        // ---- RLK_572 Potionmaster Putricide: a Concoction after any minion dies; multiple deaths mix in hand.
        {
            var u1 = NewGame(CardClass.ROGUE);
            var b1 = u1.Player1;
            Core2026Proof.Play(u1, b1, "RLK_572");
            var friendly = Core2026Proof.Summon(b1, "CS2_182");
            Core2026Proof.Kill(u1, friendly);
            Check(b1.HandZone.Count == 1 && basicIds.Contains(b1.HandZone.Single().Card.Id),
                "RLK_572 adds a random basic Concoction after a friendly minion dies");
            var enemy = Core2026Proof.Summon(b1.Opponent, "CS2_182");
            Core2026Proof.Kill(u1, enemy);
            Check(b1.HandZone.Count == 1 && mixedIds.Contains(b1.HandZone.Single().Card.Id),
                "RLK_572 also triggers on an enemy minion's death, and the second Concoction mixes with the first");
            var third = Core2026Proof.Summon(b1, "CS2_120");
            Core2026Proof.Kill(u1, third);
            Check(b1.HandZone.Count == 2 && b1.HandZone.Count(c => mixedIds.Contains(c.Card.Id)) == 1
                && b1.HandZone.Count(c => basicIds.Contains(c.Card.Id)) == 1,
                "a third Concoction stays basic beside the existing Mixed Concoction");
        }
    }

    private static void PotionBelt()
    {
        var basicIds = new[] { "RLK_570t1", "RLK_570t2", "RLK_570t3", "RLK_570t4", "RLK_570t5" };
        var mixedIds = new[]
        {
            "RLK_570t1t1", "RLK_570t1t2", "RLK_570t1t3", "RLK_570t1t4", "RLK_570t2t1", "RLK_570t2t2", "RLK_570t3t",
            "RLK_570t4t1", "RLK_570t4t2", "RLK_570t4t3", "RLK_570tt1", "RLK_570tt2", "RLK_570tt3", "RLK_570tt4", "RLK_570tt5"
        };
        CheckIdentity("RLK_569", 2, 0, 0, CardType.SPELL);

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_569");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Potion Belt opens the first Discover with three offers");
        Check(p.Choice.Choices.All(key => basicIds.Contains(g.IdEntityDic[key].Card.Id)),
            "every offer of the first Discover is a basic Concoction");
        Check(p.HandZone.Count == 0, "nothing is added before a choice is made");
        int firstPick = p.Choice.Choices[0];
        string firstId = g.IdEntityDic[firstPick].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, firstPick)), "first Potion Belt discover choice accepted");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == firstId,
            "the first chosen Concoction enters the hand");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Potion Belt opens the second Discover with three offers");
        Check(p.Choice.Choices.All(key => basicIds.Contains(g.IdEntityDic[key].Card.Id)),
            "every offer of the second Discover is a basic Concoction");
        int secondPick = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, secondPick)), "second Potion Belt discover choice accepted");
        Check(p.Choice == null, "both Discover prompts are resolved");
        Check(p.HandZone.Count == 1 && mixedIds.Contains(p.HandZone.Single().Card.Id) && p.HandZone.Single().Cost == 3,
            "the two discovered basic Concoctions mixed into one official Mixed Concoction in hand");

        // With a basic Concoction already in hand before the spell: the existing card and the first pick mix, the second pick stays basic.
        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        Core2026Proof.Add(q, "RLK_570t2"); // Dreadful basic already in hand
        Core2026Proof.Play(g2, q, "RLK_569");
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "second game: first Discover offered");
        string first2 = g2.IdEntityDic[q.Choice.Choices[0]].Card.Id;
        Check(g2.Process(ChooseTask.Pick(q, q.Choice.Choices[0])), "second game: first pick accepted");
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "second game: second Discover offered");
        string second2 = g2.IdEntityDic[q.Choice.Choices[0]].Card.Id;
        Check(g2.Process(ChooseTask.Pick(q, q.Choice.Choices[0])), "second game: second pick accepted");
        Check(q.Choice == null, "second game: both prompts resolved");
        var hand = q.HandZone.ToArray();
        Check(hand.Length == 2, "with a pre-existing basic, the two discoveries leave two cards: one mixed and one basic");
        var mixed = hand.SingleOrDefault(c => mixedIds.Contains(c.Card.Id));
        var leftover = hand.SingleOrDefault(c => basicIds.Contains(c.Card.Id));
        Check(mixed != null && leftover != null && mixed.Cost == 3 && leftover.Cost == 3,
            "the discovered pair (or existing + first pick) mixed; one basic remains (picks " + first2 + ", " + second2 + ")");
    }

    // ------------------------------------------------------------------ ROUND 14 — DISCOVER / WHILE-HOLDING / TAILS

    private static void ArcaneQuiver()
    {
        CheckIdentity("RLK_817", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_817")[GameTag.SPELL_SCHOOL] == 1, "RLK_817 is an Arcane spell");
        var deck = Enumerable.Repeat("RLK_843", 10).Concat(Enumerable.Repeat("CS2_024", 10))
            .Concat(Enumerable.Repeat("CS2_182", 10)).ToArray();
        var g = NewGame(CardClass.HUNTER, deck);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "RLK_817");
        Check(p.Choice != null && p.Choice.Choices.Count >= 1, "RLK_817 opens a Discover from the spells in the deck");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL),
            "every Arcane Quiver offer is a spell from the deck");
        int arcaneKey = p.Choice.Choices.First(key => g.IdEntityDic[key].Card.Id == "RLK_843");
        int arcaneInDeck = p.DeckZone.Count(c => c.Card.Id == "RLK_843");
        PlayerDecisionProof.Answer(g, arcaneKey);
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "the Discover choice resolves");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "RLK_843", "the chosen Arcane spell is drawn into hand");
        var drawn = p.HandZone.Single();
        Check(p.DeckZone.Count == deckBefore - 1 && p.DeckZone.Count(c => c.Card.Id == "RLK_843") == arcaneInDeck - 1,
            "the chosen spell leaves the deck (a physical draw, not a copy)");
        Check(drawn[GameTag.SPELLPOWER] == 1 && HasEnchant(drawn, "RLK_826e"),
            "the drawn Arcane spell gets Spell Damage +1 (official RLK_826e enchantment)");

        // Non-Arcane spell: drawn normally, no Spell Damage.
        var frostDeck = Enumerable.Repeat("CS2_024", 10).Concat(Enumerable.Repeat("CS2_182", 20)).ToArray();
        var g2 = NewGame(CardClass.HUNTER, frostDeck);
        var q = g2.Player1;
        int deck2 = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "RLK_817");
        Check(q.Choice != null && q.Choice.Choices.Count >= 1 && q.Choice.Choices.All(key => g2.IdEntityDic[key].Card.Id == "CS2_024"),
            "a deck with only Frost spells offers only the available deck spells");
        PlayerDecisionProof.Answer(g2, q.Choice.Choices[0]);
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_024", "the chosen Frost spell is drawn into hand");
        var frost = q.HandZone.Single();
        Check(frost[GameTag.SPELLPOWER] == 0 && !HasEnchant(frost, "RLK_826e") && q.DeckZone.Count == deck2 - 1,
            "a non-Arcane drawn spell is not buffed and still leaves the deck");

        // No spells in deck: no Discover, nothing drawn.
        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        int deck3 = r.DeckZone.Count;
        Core2026Proof.Play(g3, r, "RLK_817");
        Check(r.Choice == null && r.HandZone.Count == 0 && r.DeckZone.Count == deck3,
            "a deck with no spells offers nothing and draws nothing");

        // An older Arcane spell already in hand must not be buffed when a non-Arcane spell is the drawn card.
        var g4 = NewGame(CardClass.HUNTER, frostDeck);
        var w = g4.Player1;
        var heldArcane = Core2026Proof.Add(w, "RLK_843");
        Core2026Proof.Play(g4, w, "RLK_817");
        Check(w.Choice != null, "mixed hand: the Discover opened");
        PlayerDecisionProof.Answer(g4, w.Choice.Choices[0]);
        Check(heldArcane[GameTag.SPELLPOWER] == 0 && !HasEnchant(heldArcane, "RLK_826e") && w.HandZone.Count == 2,
            "only the freshly drawn card can be buffed; an older Arcane spell in hand is untouched");
    }

    private static void FelscaleEvoker()
    {
        CheckIdentity("NX2_026", 6, 5, 7);
        var card = Cards.FromId("NX2_026");
        Check(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "NX2_026 is a Demon with Battlecry");
        // Four Demons at the end of the 30-card list stay in the deck after the opening hand is dealt.
        var deck = Enumerable.Repeat("CS2_182", 26).Concat(Enumerable.Repeat("RLK_212", 4)).ToArray();

        // Only two spells while holding: not ready, nothing summoned.
        var g = NewGame(CardClass.DEMONHUNTER, deck);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "NX2_026");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.BoardZone.Count(m => m.Card.Id == "RLK_212") == 0 && p.DeckZone.Count == deckBefore,
            "NX2_026 does nothing after only two spells cast while holding it");

        // Three spells while holding: ready, recruits one different Demon from the deck.
        var g2 = NewGame(CardClass.DEMONHUNTER, deck);
        var q = g2.Player1;
        var held2 = Core2026Proof.Add(q, "NX2_026");
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Check(q.HandZone.Contains(held2), "NX2_026 is still held after three spells");
        int deckBefore2 = q.DeckZone.Count;
        int demonsInDeck = q.DeckZone.Count(m => m.Card.Id == "RLK_212");
        Core2026Proof.PlayEntity(g2, q, held2);
        var summoned = q.BoardZone.Where(m => m.Card.Id == "RLK_212").ToArray();
        Check(summoned.Length == 1 && summoned[0].AttackDamage == 9 && summoned[0].Health == 9,
            "NX2_026 summons a different Demon from the deck after three spells while holding it");
        Check(q.DeckZone.Count == deckBefore2 - 1 && q.DeckZone.Count(m => m.Card.Id == "RLK_212") == demonsInDeck - 1,
            "the summoned Demon leaves the deck");

        // Spells cast before NX2_026 entered hand do not count.
        var g3 = NewGame(CardClass.DEMONHUNTER, deck);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        var late = Core2026Proof.Add(r, "NX2_026");
        Core2026Proof.PlayEntity(g3, r, late);
        Check(r.BoardZone.Count(m => m.Card.Id == "RLK_212") == 0,
            "spells cast before NX2_026 entered hand do not count");

        // Only copies of Felscale Evoker itself are Demons in the deck: no different Demon qualifies.
        var selfDeck = Enumerable.Repeat("CS2_182", 27).Concat(Enumerable.Repeat("NX2_026", 3)).ToArray();
        var g4 = NewGame(CardClass.DEMONHUNTER, selfDeck);
        var w = g4.Player1;
        var held4 = Core2026Proof.Add(w, "NX2_026");
        Core2026Proof.Play(g4, w, "CS2_024", w.Opponent.Hero);
        Core2026Proof.Play(g4, w, "CS2_024", w.Opponent.Hero);
        Core2026Proof.Play(g4, w, "CS2_024", w.Opponent.Hero);
        Core2026Proof.PlayEntity(g4, w, held4);
        Check(w.BoardZone.Count == 1 && w.BoardZone.Single().Card.Id == "NX2_026",
            "NX2_026 does not summon itself: only a different Demon qualifies");
    }

    private static void RimescaleSiren()
    {
        CheckIdentity("NX2_035", 3, 2, 3);
        var card = Cards.FromId("NX2_035");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "NX2_035 is an Undead with Battlecry");

        // Only two spells while holding: not ready, nothing frozen.
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var enemies = new[]
        {
            Core2026Proof.Summon(p.Opponent, "CS2_182"), Core2026Proof.Summon(p.Opponent, "CS2_120"),
            Core2026Proof.Summon(p.Opponent, "CS2_171"), Core2026Proof.Summon(p.Opponent, "CS2_142")
        };
        var held = Core2026Proof.Add(p, "NX2_035");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.PlayEntity(g, p, held);
        Check(enemies.All(m => !m.IsFrozen), "NX2_035 does nothing after only two spells cast while holding it");

        // Three spells while holding: ready, freezes exactly 3 of the 4 enemy minions.
        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var q = g2.Player1;
        var targets = new[]
        {
            Core2026Proof.Summon(q.Opponent, "CS2_182"), Core2026Proof.Summon(q.Opponent, "CS2_120"),
            Core2026Proof.Summon(q.Opponent, "CS2_171"), Core2026Proof.Summon(q.Opponent, "CS2_142")
        };
        var held2 = Core2026Proof.Add(q, "NX2_035");
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.PlayEntity(g2, q, held2);
        Check(targets.Count(m => m.IsFrozen) == 3 && targets.Count(m => !m.IsFrozen) == 1,
            "NX2_035 freezes 3 random enemy minions after three spells while holding it");

        // Spells cast before NX2_035 entered hand do not count.
        var g3 = NewGame(CardClass.DEATHKNIGHT);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero);
        var one = Core2026Proof.Summon(r.Opponent, "CS2_182");
        var late = Core2026Proof.Add(r, "NX2_035");
        Core2026Proof.PlayEntity(g3, r, late);
        Check(!one.IsFrozen, "spells cast before NX2_035 entered hand do not count");
    }

    private static void Blightfang()
    {
        CheckIdentity("RLK_225", 3, 3, 3);
        Check(Cards.FromId("RLK_225").IsRace(Race.BEAST) && Cards.FromId("RLK_225")[GameTag.BATTLECRY] == 1,
            "RLK_225 is a Beast with Battlecry");
        var zombieToken = Cards.FromId("RLK_118t3");
        Check(zombieToken != null && zombieToken.Implemented && zombieToken.ATK == 2 && zombieToken.Health == 2
            && zombieToken[GameTag.TAUNT] == 1 && zombieToken.IsRace(Race.UNDEAD), "RLK_118t3 is the 2/2 Undead Menacing Zombie with Taunt");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var e1 = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var e2 = Core2026Proof.Summon(p.Opponent, "CS2_120");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "RLK_225");
        Check(e1.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_225e") == true
            && e2.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_225e") == true,
            "RLK_225 infects all enemy minions with the official Plagued enchantment");
        Check(ally.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_225e") != true, "friendly minions are not infected");
        Core2026Proof.Kill(g, ally);
        Check(p.BoardZone.Count(m => m.Card.Id == "RLK_118t3") == 0, "an uninfected friendly minion's death summons no Menacing Zombie");
        Core2026Proof.Kill(g, e1);
        var zombie1 = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_118t3");
        Check(zombie1 != null && zombie1.Controller == p && zombie1.AttackDamage == 2 && zombie1.Health == 2 && zombie1.HasTaunt,
            "when an infected enemy minion dies, Blightfang's controller summons a 2/2 Menacing Zombie with Taunt");
        Check(p.Opponent.BoardZone.Count(m => m.Card.Id == "RLK_118t3") == 0, "the Zombie is summoned for the infecting player, not the infected minion's controller");
        Core2026Proof.Kill(g, e2);
        Check(p.BoardZone.Count(m => m.Card.Id == "RLK_118t3") == 2 && e2.Zone == p.Opponent.GraveyardZone,
            "each infected enemy minion summons its own Menacing Zombie for Blightfang's controller");
    }

    private static void ScourgeTamer()
    {
        CheckIdentity("RLK_821", 1, 1, 2);
        var card = Cards.FromId("RLK_821");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_821 is an Undead with Battlecry");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_821");
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_821"), "Scourge Tamer is on the board");
        Check(p.Choice != null && p.Choice.Choices.Count == 3 && p.Choice.NextChoice != null && p.Choice.NextChoice.Choices.Count == 3,
            "RLK_821 opens two three-offer Build-A-Beast picks");
        var first = g.IdEntityDic[p.Choice.Choices[0]];
        var second = g.IdEntityDic[p.Choice.NextChoice.Choices[0]];
        Check(first.Card.Type == CardType.MINION && second.Card.Type == CardType.MINION
            && first.Card.IsRace(Race.BEAST) && second.Card.IsRace(Race.BEAST), "both picks offer Beasts");
        PlayerDecisionProof.Answer(g, first.Id);
        PlayerDecisionProof.Answer(g, second.Id);
        Check(p.Choice == null && p.HandZone.Count == 1, "the two picks complete and add one crafted Zombeast card to hand");
        var crafted = p.HandZone.OfType<Minion>().Single();
        Check(crafted.Card.Id == "ICC_828t" && crafted[GameTag.MODULAR_ENTITY_PART_1] == first.Card.AssetId
            && crafted[GameTag.MODULAR_ENTITY_PART_2] == second.Card.AssetId, "the Zombeast keeps both chosen Beasts as its modular parts");
        Check(crafted.AttackDamage == first.Card.ATK + second.Card.ATK && crafted.Health == first.Card.Health + second.Card.Health
            && crafted.Cost == first.Card.Cost + second.Card.Cost, "the Zombeast combines both Beasts' Attack, Health and Cost");
    }

    // ------------------------------------------------------------------ ROUND 15 — DECK TYPING / REPEAT / OUTCAST HISTORY

    private static void VengefulWalloper()
    {
        CheckIdentity("RLK_213", 7, 5, 5);
        var card = Cards.FromId("RLK_213");
        Check(card.IsRace(Race.DEMON) && card[GameTag.RUSH] == 1, "RLK_213 is a Demon with Rush");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var walloper = Core2026Proof.Add(p, "RLK_213");
        Check(walloper.Cost == 7, "RLK_213 starts at printed Cost 7 with no Outcast cards played");
        Core2026Proof.Play(g, p, "RLK_207"); // Outcast-keyword Demon Hunter card
        Check(walloper.Cost == 6, "playing one Outcast card reduces RLK_213's Cost by (1)");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_207")); // keep board space free
        Core2026Proof.Play(g, p, "RLK_207");
        Check(walloper.Cost == 5, "a second Outcast card played reduces the Cost to 5");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_207"));
        var yeti = Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.PlayEntity(g, p, yeti);
        Check(walloper.Cost == 5, "playing a non-Outcast card does not reduce the Cost");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "CS2_182"));
        // An Outcast-keyword card played from the middle of the hand is still an Outcast card played.
        var middle = Core2026Proof.Add(p, "RLK_207");
        Core2026Proof.Add(p, "CS2_182");
        Check(middle.ZonePosition == 1, "the Outcast card sits in the middle of the hand");
        Core2026Proof.PlayEntity(g, p, middle);
        Check(walloper.Cost == 4, "an Outcast-keyword card played from the middle still counts as an Outcast card played");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_207"));
        // Opponent's Outcast plays do not count; the controller's count persists across turns.
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn");
        Core2026Proof.Play(g, p.Opponent, "RLK_207");
        Check(walloper.Cost == 4, "Outcast cards played by the opponent do not count");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "back to the controller's next turn");
        Check(walloper.Cost == 4, "the Outcast-card count persists across turns");
        for (int i = 0; i < 4; i++)
        {
            Core2026Proof.Play(g, p, "RLK_207");
            Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "RLK_207"));
        }
        Check(walloper.Cost == 0, "the Cost reduces by (1) per Outcast card played and is floored at 0");
        Core2026Proof.PlayEntity(g, p, walloper);
        Check(walloper.Zone == p.BoardZone && p.UsedMana == 0, "RLK_213 is played for 0 mana");
    }

    private static void ThePurator()
    {
        CheckIdentity("NX2_023", 5, 4, 6);
        var card = Cards.FromId("NX2_023");
        Check(card.IsRace(Race.MECHANICAL) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
            "NX2_023 is a Mechanical Taunt minion with Battlecry");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        foreach (var c in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(c));
        ToDeck(p, "RLK_225"); // Death Knight Beast
        ToDeck(p, "RLK_225"); // a second Beast of the same type
        ToDeck(p, "RLK_212"); // Demon Hunter Demon
        ToDeck(p, "RLK_547"); // Mage Elemental
        ToDeck(p, "RLK_552"); // Shaman Undead
        ToDeck(p, "CS2_024"); // Mage spell (non-neutral filler)
        ToDeck(p, "CS2_024");
        Check(p.DeckZone.All(c => c.Card.Class != CardClass.NEUTRAL), "the fixture deck contains no Neutral cards");
        Core2026Proof.Play(g, p, "NX2_023");
        Check(p.HandZone.Count == 4, "The Purator draws one minion for each of the four minion types present in the deck");
        Check(p.HandZone.Count(c => c.Card.Id == "RLK_225") == 1 && p.HandZone.Count(c => c.Card.Id == "RLK_212") == 1
            && p.HandZone.Count(c => c.Card.Id == "RLK_547") == 1 && p.HandZone.Count(c => c.Card.Id == "RLK_552") == 1,
            "the hand contains one Beast, one Demon, one Elemental and one Undead");
        Check(p.HandZone.All(c => c.Card.Id != "CS2_024"), "non-minion cards are not drawn by The Purator");
        Check(p.DeckZone.Count == 3 && p.DeckZone.Count(c => c.Card.Id == "RLK_225") == 1 && p.DeckZone.Count(c => c.Card.Id == "CS2_024") == 2,
            "only one of the two Beasts was drawn; the other Beast and both spells remain in the deck");

        // Any Neutral card in the deck switches the Battlecry off.
        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        foreach (var c in q.DeckZone.ToArray()) q.SetasideZone.Add(q.DeckZone.Remove(c));
        ToDeck(q, "RLK_225"); ToDeck(q, "RLK_212"); ToDeck(q, "CS2_182"); // Chillwind Yeti is Neutral
        Core2026Proof.Play(g2, q, "NX2_023");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 3, "a Neutral card in the deck prevents all draws");

        // Non-neutral spell-only deck: no minion types to draw.
        var g3 = NewGame(CardClass.PALADIN);
        var r = g3.Player1;
        foreach (var c in r.DeckZone.ToArray()) r.SetasideZone.Add(r.DeckZone.Remove(c));
        ToDeck(r, "CS2_024"); ToDeck(r, "CS2_029");
        Core2026Proof.Play(g3, r, "NX2_023");
        Check(r.HandZone.Count == 0 && r.DeckZone.Count == 2, "a deck with no minions draws nothing");
    }

    private static void TrainingSession()
    {
        CheckIdentity("NX2_029", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "NX2_029");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Training Session opens a Discover with three offers");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.MINION && g.IdEntityDic[key].Card[GameTag.TAUNT] == 1),
            "every Training Session offer is a Taunt minion");
        int firstKey = p.Choice.Choices.First(key => g.IdEntityDic[key].Card.Cost <= 10 && g.IdEntityDic[key].Card[GameTag.BATTLECRY] == 0);
        Check(g.Process(ChooseTask.Pick(p, firstKey)), "the first Training Session discover choice is accepted");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == g.IdEntityDic[firstKey].Card.Id,
            "the discovered Taunt minion enters the hand");
        var firstPicked = p.HandZone.Single();
        var firstMark = p.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "NX2_029e");
        Check(firstMark != null && firstMark.ScriptTag1 == firstPicked.Id && firstMark.ScriptTag2 == g.Turn,
            "the discovered minion is marked: if played this turn, Discover another Taunt minion");
        Core2026Proof.PlayEntity(g, p, firstPicked);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "playing the marked Taunt minion repeats Training Session: a fresh Discover opens");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.MINION && g.IdEntityDic[key].Card[GameTag.TAUNT] == 1),
            "the repeated Discover also offers only Taunt minions");
        int secondKey = p.Choice.Choices.First(key => g.IdEntityDic[key].Card.Cost <= 10 && g.IdEntityDic[key].Card[GameTag.BATTLECRY] == 0);
        Check(g.Process(ChooseTask.Pick(p, secondKey)), "the repeated discover choice is accepted");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == g.IdEntityDic[secondKey].Card.Id,
            "the second discovered Taunt minion enters the hand");
        var secondPicked = p.HandZone.Single();
        var secondMark = p.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "NX2_029e");
        Check(secondMark != null && secondMark.ScriptTag1 == secondPicked.Id && secondMark.ScriptTag2 == g.Turn,
            "the second picked minion receives its own repeat mark");

        // Not playing the discovered card: an unrelated minion does not repeat; a later turn does not repeat either.
        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "NX2_029");
        int key2 = q.Choice.Choices.First(key => g2.IdEntityDic[key].Card.Cost <= 10 && g2.IdEntityDic[key].Card[GameTag.BATTLECRY] == 0);
        Check(g2.Process(ChooseTask.Pick(q, key2)), "second game: discover pick accepted");
        var held = q.HandZone.Single();
        var unrelated = Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.PlayEntity(g2, q, unrelated);
        Check(q.Choice == null && q.HandZone.Contains(held), "playing an unrelated minion does not repeat Training Session");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Check(g2.CurrentPlayer == q, "back to the Warrior's next turn");
        Core2026Proof.PlayEntity(g2, q, held);
        Check(q.Choice == null, "a Taunt minion discovered last turn does not repeat Training Session when played later");
    }

    private static void TranslocationInstructor()
    {
        CheckIdentity("RLK_950", 5, 4, 4);
        Check(Cards.FromId("RLK_950").Class == CardClass.NEUTRAL && Cards.FromId("RLK_950")[GameTag.BATTLECRY] == 1,
            "RLK_950 is a Neutral minion with Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var opp = p.Opponent;
        foreach (var c in opp.DeckZone.ToArray()) opp.SetasideZone.Add(opp.DeckZone.Remove(c));
        ToDeck(opp, "RLK_212"); // 9/9 Demon minion — the only minion in the opponent's deck
        ToDeck(opp, "CS2_024"); // Frostbolt spell
        var victim = Core2026Proof.Summon(opp, "CS2_182"); // 4/5 Chillwind Yeti on the opponent's board
        Core2026Proof.Play(g, p, "RLK_950", victim);
        Check(opp.BoardZone.Count == 1 && opp.BoardZone.Single().Card.Id == "RLK_212"
            && opp.BoardZone.Single().AttackDamage == 9 && opp.BoardZone.Single().Health == 9,
            "the chosen enemy minion is swapped with the random minion from the opponent's deck, which enters the battlefield");
        Check(opp.DeckZone.Count == 2 && opp.DeckZone.Any(c => c.Card.Id == "CS2_182") && opp.DeckZone.All(c => c.Card.Id != "RLK_212"),
            "the chosen Yeti is shuffled into the opponent's deck and the summoned Demon has left the deck");
        Check(victim.Zone == opp.DeckZone, "the swapped-out minion's zone is the opponent's deck");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == "RLK_950", "only the instructor is on the controller's board");

        // No minion in the opponent's deck: nothing is swapped.
        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var o2 = q.Opponent;
        foreach (var c in o2.DeckZone.ToArray()) o2.SetasideZone.Add(o2.DeckZone.Remove(c));
        ToDeck(o2, "CS2_024"); ToDeck(o2, "CS2_029");
        var victim2 = Core2026Proof.Summon(o2, "CS2_182");
        Core2026Proof.Play(g2, q, "RLK_950", victim2);
        Check(o2.BoardZone.Count == 1 && o2.BoardZone.Single() == victim2 && victim2.Zone == o2.BoardZone
            && o2.DeckZone.Count == 2 && o2.DeckZone.All(c => c.Card.Type == CardType.SPELL),
            "with no minion in the opponent's deck, the chosen enemy minion stays on the battlefield");
    }

    // ------------------------------------------------------------------ ROUND 18 — DISCOVER / COST-SWAP / TRANSMUTATION

    private static void VastWisdom()
    {
        CheckIdentity("RLK_546", 2, 0, 0, CardType.SPELL);
        var pool = OfflinePoolDeclarations.Cards.Single(d => d.CardId == "RLK_546").Pools.Single();
        Check(pool.Filter.Type == CardType.SPELL && pool.Filter.MaxCost == 3 && pool.ClassDomain.Contains("MAGE"),
            "RLK_546 declares the cost-(3)-or-less spell Discover pool");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_546");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Vast Wisdom opens the first Discover with three offers");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL && g.IdEntityDic[key].Card.Cost <= 3),
            "every first offer is a spell costing (3) or less");
        int firstKey = p.Choice.Choices[0];
        var firstEntity = g.IdEntityDic[firstKey];
        int firstCost = firstEntity.Card.Cost;
        Check(g.Process(ChooseTask.Pick(p, firstKey)), "the first Vast Wisdom discover choice is accepted");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Id == firstEntity.Id, "the first discovered spell enters the hand");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Vast Wisdom opens the second Discover with three offers");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.SPELL && g.IdEntityDic[key].Card.Cost <= 3),
            "every second offer is a spell costing (3) or less");
        int secondKey = p.Choice.Choices.FirstOrDefault(key => g.IdEntityDic[key].Card.Cost != firstCost);
        if (secondKey == 0) secondKey = p.Choice.Choices[0];
        var secondEntity = g.IdEntityDic[secondKey];
        int secondCost = secondEntity.Card.Cost;
        Check(g.Process(ChooseTask.Pick(p, secondKey)), "the second Vast Wisdom discover choice is accepted");
        Check(p.Choice == null, "both Discover prompts are resolved");
        Check(p.HandZone.Count == 2 && p.HandZone.Contains(firstEntity) && p.HandZone.Contains(secondEntity),
            "both discovered spells are in hand");
        var firstPicked = (Playable)firstEntity;
        var secondPicked = (Playable)secondEntity;
        Check(firstPicked.Cost == secondCost && secondPicked.Cost == firstCost,
            "the two discovered spells swap their Costs (" + firstCost + " <-> " + secondCost + ", got "
            + firstPicked.Cost + " / " + secondPicked.Cost + ")");
        Check(HasEnchant(firstPicked, "RLK_546e") && HasEnchant(secondPicked, "RLK_546e"),
            "both swapped spells carry the official Infinite Wisdom enchantment");
    }

    private static void BlazingTransmutation()
    {
        CheckIdentity("NX2_008", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("NX2_008")[GameTag.SPELL_SCHOOL] == 2, "NX2_008 is a Nature spell");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p, "CS2_182"); // friendly 4-Cost 4/5 Yeti
        Core2026Proof.Play(g, p, "NX2_008", target);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Blazing Transmutation opens a Discover with three offers");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.Type == CardType.MINION && g.IdEntityDic[key].Card.Cost == 5),
            "every offer is a minion costing (1) more than the chosen 4-Cost minion");
        int pickKey = p.Choice.Choices[0];
        var picked = g.IdEntityDic[pickKey];
        Check(g.Process(ChooseTask.Pick(p, pickKey)), "the Blazing Transmutation discover choice is accepted");
        Check(p.Choice == null && p.HandZone.Count == 0, "the discovered minion is not added to hand");
        Check(target.Zone == p.BoardZone && target.Card.Id == picked.Card.Id && target.Controller == p
            && target.AttackDamage == picked.Card.ATK && target.Health == picked.Card.Health,
            "the chosen friendly minion is transformed in place into the discovered 5-Cost minion");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single() == target, "the transformed minion keeps its battlefield identity");

        // Enemy minion target: transformed for its owner, still no card added to the caster's hand.
        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_120"); // 2-Cost 2/3 Crocolisk
        Core2026Proof.Play(g2, q, "NX2_008", enemy);
        Check(q.Choice != null && q.Choice.Choices.All(key => g2.IdEntityDic[key].Card.Cost == 3),
            "a 2-Cost enemy minion discovers 3-Cost minions");
        int k2 = q.Choice.Choices[0];
        var picked2 = g2.IdEntityDic[k2];
        Check(g2.Process(ChooseTask.Pick(q, k2)), "the second Blazing Transmutation pick is accepted");
        Check(enemy.Zone == q.Opponent.BoardZone && enemy.Controller == q.Opponent && enemy.Card.Id == picked2.Card.Id
            && q.HandZone.Count == 0, "the enemy minion is transformed in place into the discovered 3-Cost minion for its owner");
    }

    private static void FaithfulCompanions()
    {
        CheckIdentity("NX2_015", 7, 0, 0, CardType.SPELL);
        Check(Cards.FromId("NX2_015")[(GameTag)2498] == 10, "NX2_015 prints Manathirst (10)");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        ToDeck(p, "RLK_225"); ToDeck(p, "RLK_225"); ToDeck(p, "CS2_120"); ToDeck(p, "CS2_182"); ToDeck(p, "CS2_024");
        Check(p.DeckZone.Count == 5, "fixture deck: two RLK_225 Beasts, Crocolisk Beast, Yeti, Frostbolt");
        Core2026Proof.Play(g, p, "NX2_015");
        Check(p.Choice != null && p.Choice.Choices.Count == 2, "Faithful Companions offers the two distinct Beasts in the deck");
        Check(p.Choice.Choices.All(key => g.IdEntityDic[key].Card.IsRace(Race.BEAST) && g.IdEntityDic[key].Card.Type == CardType.MINION),
            "every offer is a Beast from the deck");
        int key = p.Choice.Choices.First(k => g.IdEntityDic[k].Card.Id == "RLK_225");
        Check(g.Process(ChooseTask.Pick(p, key)), "the Faithful Companions discover choice is accepted");
        Check(p.Choice == null && p.HandZone.Count == 0, "the discovered Beast is summoned, not added to hand");
        var board = p.BoardZone.ToArray();
        Check(board.Length == 2 && board.All(m => m.Card.Id == "RLK_225" && m.AttackDamage == 3 && m.Health == 3 && m.Controller == p),
            "Manathirst (10): the chosen Beast is summoned from the deck and a copy of it is also summoned");
        Check(p.DeckZone.Count == 4 && p.DeckZone.Count(c => c.Card.Id == "RLK_225") == 1 && p.DeckZone.Any(c => c.Card.Id == "CS2_120"),
            "only one physical RLK_225 left the deck; the other copy and the other Beast remain");

        // Only 7 mana crystals: Manathirst (10) is not active, so only one Beast is summoned.
        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.SetasideZone.Add(q.DeckZone.Remove(card));
        ToDeck(q, "RLK_225"); ToDeck(q, "CS2_120");
        PlayAtMana(g2, q, "NX2_015", 7);
        Check(q.Choice != null && q.Choice.Choices.Count == 2, "at 7 mana the Discover still opens");
        int key2 = q.Choice.Choices.First(k => g2.IdEntityDic[k].Card.Id == "RLK_225");
        Check(g2.Process(ChooseTask.Pick(q, key2)), "the non-Manathirst pick is accepted");
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "RLK_225" && q.HandZone.Count == 0 && q.DeckZone.Count == 1,
            "without Manathirst (10) only the single chosen Beast is summoned and removed from the deck");

        // No Beasts in deck: no Discover, nothing summoned.
        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        foreach (var card in r.DeckZone.ToArray()) r.SetasideZone.Add(r.DeckZone.Remove(card));
        ToDeck(r, "CS2_182"); ToDeck(r, "CS2_024");
        Core2026Proof.Play(g3, r, "NX2_015");
        Check(r.Choice == null && r.BoardZone.Count == 0 && r.HandZone.Count == 0 && r.DeckZone.Count == 2,
            "a deck without Beasts opens no Discover and summons nothing");
    }

    private static void Enchanter()
    {
        CheckIdentity("RLK_952", 3, 3, 3);

        // During the Enchanter controller's turn, spell damage to enemy minions is doubled; friendly minions and heroes are not.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_952");
        var enemy = Core2026Proof.Summon(p.Opponent, "NX2_026"); // 5/7 enemy Demon (no damage-trigger interference)
        var ally = Core2026Proof.Summon(p, "NX2_026"); // friendly 5/7
        Core2026Proof.Play(g, p, "CS2_024", enemy); // Frostbolt: 3 damage
        Check(enemy.Damage == 6 && enemy.Zone == p.Opponent.BoardZone,
            "Enchanter doubles spell damage to an enemy minion during your turn (3 -> 6)");
        Core2026Proof.Play(g, p, "CS2_024", ally);
        Check(ally.Damage == 3, "a friendly minion still takes normal spell damage (3)");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "the enemy hero still takes normal spell damage (3)");

        // Combat damage to an enemy minion on the controller's turn is doubled as well.
        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "RLK_952");
        var enemy2 = Core2026Proof.Summon(q.Opponent, "RLK_212"); // 9/9
        Core2026Proof.Play(g2, q, "RLK_828"); // 4/2 weapon
        Check(g2.Process(HeroAttackTask.Any(q, enemy2)), "hero attack into the enemy minion is accepted");
        Check(enemy2.Damage == 8 && enemy2.Zone == q.Opponent.BoardZone,
            "Enchanter also doubles combat damage to an enemy minion during your turn (4 -> 8)");

        // During the opponent's turn nothing is doubled, even for minions that are enemies of the Enchanter's controller.
        var g3 = NewGame(CardClass.MAGE);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "RLK_952");
        var theirs = Core2026Proof.Summon(r.Opponent, "NX2_026"); // 5/7 enemy minion relative to the Enchanter's controller
        var friendlyYeti = Core2026Proof.Summon(r, "CS2_182"); // 4/5
        Core2026Proof.End(g3);
        Check(g3.CurrentPlayer == r.Opponent, "opponent's turn");
        Core2026Proof.Attack(g3, theirs, friendlyYeti); // opponent's 5/7 attacks a friendly 4/5; attacker takes 4 retaliation
        Check(theirs.Damage == 4 && theirs.Zone == r.Opponent.BoardZone && friendlyYeti.Zone == r.GraveyardZone,
            "during the opponent's turn the attacker only takes normal retaliation damage (4, not 8)");

        // Two Enchanters stack multiplicatively: 3 damage becomes 12, destroying a 9/9 enemy minion.
        var g4 = NewGame(CardClass.MAGE);
        var w = g4.Player1;
        Core2026Proof.Play(g4, w, "RLK_952");
        Core2026Proof.Play(g4, w, "RLK_952");
        var stacked = Core2026Proof.Summon(w.Opponent, "NX2_026"); // 5/7
        Core2026Proof.Play(g4, w, "CS2_024", stacked);
        Check(stacked.Zone == w.Opponent.GraveyardZone && w.Opponent.BoardZone.Count == 0,
            "two Enchanters stack: 3 damage becomes 12 and destroys a 5/7 enemy minion (single doubling would leave it alive)");
    }

    // ------------------------------------------------------------------ ROUND 20 — SHADOW SUMMONS / SPELL TRANSFORMS

    private static void FromDeOtherSide()
    {
        CheckIdentity("RLK_911", 9, 0, 0, CardType.SPELL);
        Check(Cards.FromId("RLK_911")[GameTag.SPELL_SCHOOL] == 6, "RLK_911 is a Shadow spell");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, "CS2_182"); // 4/5
        var boar = Core2026Proof.Add(p, "CS2_171"); // 1/1
        var spell = Core2026Proof.Add(p, "CS2_024"); // non-minion card, not copied
        var enemy = Core2026Proof.Summon(p.Opponent, "RLK_602"); // 4/8, survives both attacks
        Core2026Proof.Play(g, p, "RLK_911");
        Check(p.Choice == null && p.HandZone.Count == 3 && p.HandZone.Contains(yeti) && p.HandZone.Contains(boar) && p.HandZone.Contains(spell),
            "the originals stay in hand; only copies are summoned");
        Check(p.BoardZone.Count == 0, "every summoned copy attacks and then dies");
        Check(enemy.Zone == p.Opponent.BoardZone && enemy.Damage == 5 && enemy.Health == 3,
            "the copies attacked the only enemy minion: 4 (Yeti) + 1 (Boar) = 5 damage");
        Check(p.Opponent.BoardZone.Count == 1, "the enemy minion survived and remains on the board");

        // No enemy minions: copies are summoned and die without attacking.
        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        var only = Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Play(g2, q, "RLK_911");
        Check(q.BoardZone.Count == 0 && q.HandZone.Count == 1 && q.HandZone.Contains(only) && q.Opponent.BoardZone.Count == 0,
            "with no enemy minions the copies still die without attacking");

        // Hand with no minions: nothing is summoned.
        var g3 = NewGame(CardClass.SHAMAN);
        var r = g3.Player1;
        Core2026Proof.Add(r, "CS2_024");
        Core2026Proof.Play(g3, r, "RLK_911");
        Check(r.BoardZone.Count == 0 && r.HandZone.Count == 1, "a hand with no minions summons no copies");
    }

    private static void EnergyShaper()
    {
        CheckIdentity("RLK_545", 3, 3, 4);
        Check(Cards.FromId("RLK_545")[GameTag.BATTLECRY] == 1, "RLK_545 prints Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Add(p, "CS2_024"); // 2-Cost Frostbolt
        Core2026Proof.Add(p, "CS2_029"); // 4-Cost Fireball
        Core2026Proof.Add(p, "CS2_023"); // 3-Cost Arcane Intellect
        var yeti = Core2026Proof.Add(p, "CS2_182"); // minion, untouched
        Core2026Proof.Play(g, p, "RLK_545");
        Check(p.HandZone.Count == 4 && p.HandZone.Contains(yeti), "non-spell cards stay in hand untouched");
        var hand = p.HandZone.ToArray();
        // The same hand slots were transformed in place: 2 -> printed 5, 4 -> printed 7, 3 -> printed 6, each keeping its old Cost.
        Check(hand[0].Card.Type == CardType.SPELL && hand[0].Card.Cost == 5 && hand[0].Cost == 2,
            "the 2-Cost spell became a spell that costs (3) more (printed Cost 5) while keeping its original Cost 2");
        Check(hand[1].Card.Type == CardType.SPELL && hand[1].Card.Cost == 7 && hand[1].Cost == 4,
            "the 4-Cost spell became a spell that costs (3) more (printed Cost 7) while keeping its original Cost 4");
        Check(hand[2].Card.Type == CardType.SPELL && hand[2].Card.Cost == 6 && hand[2].Cost == 3,
            "the 3-Cost spell became a spell that costs (3) more (printed Cost 6) while keeping its original Cost 3");
        Check(hand[0].Card.Id != "CS2_024" && hand[1].Card.Id != "CS2_029" && hand[2].Card.Id != "CS2_023",
            "each spell identity was replaced by a different spell");
        Check(hand[3] == yeti && yeti.Cost == 4 && yeti.Card.Id == "CS2_182", "the minion in hand keeps its card and Cost");

        // Hand with only a minion: nothing changes.
        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var only = Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Play(g2, q, "RLK_545");
        Check(q.HandZone.Count == 1 && q.HandZone.Single() == only && only.Cost == 4, "with no spells in hand nothing is transformed");
    }

    private static void BloodCrusader()
    {
        CheckIdentity("RLK_927", 6, 5, 5);
        Check(Cards.FromId("RLK_927")[GameTag.BATTLECRY] == 1, "RLK_927 prints Battlecry");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var paladin1 = Core2026Proof.Add(p, "RLK_917t"); // Paladin 5-Cost 5/5 Dragon minion
        var paladin2 = Core2026Proof.Add(p, "RLK_917t");
        var neutral = Core2026Proof.Add(p, "CS2_182"); // Neutral 4-Cost Yeti
        Check(paladin1.Card.Class == CardClass.PALADIN && paladin1.Card.Type == CardType.MINION && paladin1.Card.Cost == 5
            && neutral.Card.Class == CardClass.NEUTRAL && neutral.Card.Cost == 4, "fixture: two 5-Cost Paladin minions and a 4-Cost Neutral minion");
        Core2026Proof.Play(g, p, "RLK_927");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_927e") == true,
            "RLK_927 applies the official Crusade enchantment to the controller");
        Check(CostRules.Quote(p, (Playable)paladin1).Kind == CostPaymentKind.Health && CostRules.Quote(p, (Playable)paladin1).Amount == 5,
            "the next Paladin minion is quoted as costing 5 Health instead of Mana");
        Check(CostRules.Quote(p, (Playable)neutral).Kind == CostPaymentKind.Mana,
            "a Neutral minion is still quoted as costing Mana");
        Core2026Proof.PlayEntity(g, p, neutral);
        Check(p.Hero.Health == 30 && p.UsedMana == 4 && p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_927e") == true,
            "playing a Neutral minion first pays Mana and leaves the Paladin rule and enchantment active");
        PlayForAlternateCost(g, p, paladin1);
        Check(p.BoardZone.Contains(paladin1) && p.Hero.Health == 25 && p.UsedMana == 0,
            "the next Paladin minion is played for Health instead of Mana: hero loses 5 Health and no Mana is spent");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_927e") != true,
            "the one-use Crusade rule and its enchantment are consumed");
        var quote2 = CostRules.Quote(p, (Playable)paladin2);
        Check(quote2.Kind == CostPaymentKind.Mana && quote2.Amount == 5,
            "the following Paladin minion is back to paying its normal 5 Mana");
        Core2026Proof.PlayEntity(g, p, paladin2);
        Check(p.UsedMana == 5 && p.Hero.Health == 25 && p.BoardZone.Contains(paladin2),
            "playing another Paladin minion now spends Mana and leaves Health unchanged (mana=" + p.UsedMana + ", health=" + p.Hero.Health
            + ", board=" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + ")");
    }

    private static void AnubRekhan()
    {
        CheckIdentity("RLK_659", 8, 7, 7);
        var card = Cards.FromId("RLK_659");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "RLK_659 is an Undead with Battlecry");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var boar1 = (Playable)Core2026Proof.Add(p, "CS2_171"); // 1-Cost minion
        var boar2 = (Playable)Core2026Proof.Add(p, "CS2_171");
        var boar3 = (Playable)Core2026Proof.Add(p, "CS2_171");
        var yeti = (Playable)Core2026Proof.Add(p, "CS2_182"); // 4-Cost minion
        Core2026Proof.Play(g, p, "RLK_659");
        Check(p.Hero.Armor == 5, "RLK_659 grants 5 Armor");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_659e") == true,
            "RLK_659 applies the official Hardened Carapace controller enchantment");
        Check(CostRules.Quote(p, boar1).Kind == CostPaymentKind.Armor && CostRules.Quote(p, boar1).Amount == 1
            && CostRules.Quote(p, yeti).Kind == CostPaymentKind.Armor && CostRules.Quote(p, yeti).Amount == 4,
            "while the rule is armed, minions are quoted as costing Armor instead of Mana (1 / 4), not just the first one");
        PlayForAlternateCost(g, p, boar1);
        Check(p.Hero.Armor == 4 && p.UsedMana == 0 && p.BoardZone.Contains(boar1),
            "first minion: 1 Armor paid, no Mana spent");
        PlayForAlternateCost(g, p, boar2);
        Check(p.Hero.Armor == 3 && p.UsedMana == 0 && p.BoardZone.Contains(boar2),
            "second minion: 1 Armor paid, no Mana spent");
        PlayForAlternateCost(g, p, boar3);
        Check(p.Hero.Armor == 2 && p.UsedMana == 0 && p.BoardZone.Contains(boar3),
            "third minion: 1 Armor paid, no Mana spent");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_659e") != true,
            "after the third minion the three-use Hardened Carapace rule and enchantment are consumed");
        var yetiQuote = CostRules.Quote(p, yeti);
        Check(yetiQuote.Kind == CostPaymentKind.Mana && yetiQuote.Amount == 4,
            "the fourth minion is no longer changed to Armor: it quotes its normal 4 Mana");
        Core2026Proof.PlayEntity(g, p, yeti);
        Check(p.UsedMana == 4 && p.Hero.Armor == 2 && p.Hero.Health == 30 && p.BoardZone.Contains(yeti),
            "the fourth minion spends 4 Mana and leaves Armor and Health untouched");
    }
}
