using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Runtime proofs for WildIslandBatch: ISLAND_VACATION (Perils in Paradise, set 1905) collectible VAC_/WORK_ cards
/// that were still missing executable scripts, plus the tokens and enchantments they create.
/// </summary>
internal static class IslandBatchProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, "island batch: " + message);

    private static string[] Deck(params string[] ids) => Enumerable.Repeat(ids[0], 30).ToArray();

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null, int seed = 31, bool corpses = false)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true,
            EnableCorpses = corpses,
            Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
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

    // Replace the controller's deck with an explicit bottom-to-top list (last entry is the top card).
    private static void SetDeck(Controller owner, params string[] ids)
    {
        foreach (var card in owner.DeckZone.ToArray()) { owner.DeckZone.Remove(card); owner.SetasideZone.Add(card); }
        foreach (var id in ids) owner.DeckZone.Add(Entity.FromCard(owner, Cards.FromId(id)));
    }

    private static void DamageOwnHero(Game game, Controller owner, int amount)
    {
        new DamageTask(amount, EntityType.HERO).Process(game, owner, owner.Hero, owner.Hero, new TaskStack());
        game.ProcessTasks();
        game.DeathProcessingAndAuraUpdate();
    }

    private static void CheckIdentity(string id, int cost, int attack, int health, CardType type = CardType.MINION)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented, id + " is implemented");
        Check(card.Cost == cost && card.Type == type && (type != CardType.MINION || (card.ATK == attack && card.Health == health)),
            id + " printed cost/stats/type");
        Check(WildCatalog.IsConstructed(id), id + " is Wild deck legal");
    }

    internal static void Run()
    {
        PartyFiend();
        BeachedWhale();
        DreadhoundHandler();
        CatchOfTheDay();
        WavePoolThrasher();
        RangerGilly();
        Grillmaster();
        PowerSpike();
        TravelSecurity();
        JobShadower();
        HotCoals();
        SacrificialImp();
        VacationPlanning();
        EternalLayover();
        BoulderingBuddy();
        SnowShredder();
        EnvoyOfProsperity();
        AllTerrainVoidhound();
        AdrenalineFiend();
        PunchCard();
        BrittleboneBuccaneer();
        TrailMix();
        NewHeights();
        FrostyDecor();
        HydrationTotem();
        CabaretHeadliner();
        Buttons();
        SnatchAndGrab();
        MaroonedArchmage();
        Concierge();
        CustomsEnforcer();
        BrainMasseuse();
        FrostbittenFreebooter();
        TortollanTraveler();
        AdaptiveAmalgam();
        Paraglide();
        LineCook();
        ClumsySteward();
        Turbulus();
        SpiritPeddler();
        SeabreezeChalice();
        NightshadeTea();
        MaltedMagma();
        HealthDrink();
        CupOMuscle();
        DivineBrew();
        DrinkServer();
        SaunaRegular();
        SeasideGiant();
        VolleyMaul();
        SwarthySwordshiner();
        TwilightMedium();
        SlipperySlope();
        RazzleDazzler();
        SensoryDeprivation();
        DeathRoll();
        LifesavingAura();
        SigilOfSkydiving();
        DangerousCliffside();
        HorizonsEdge();
        Xb931Housekeeper();
        SeaShill();
        RayllaSandSculptor();
        VitalityShift();
        Tsunami();
        GhoulsNight();
        FuriousFowls();
        BumblingBellhop();
        BayfinBodybuilder();
        CoconutCannoneer();
        Muensterosity();
        HammTheHungry();
        UndercookedCalamari();
        AfkKay();
        FearlessFlamejuggler();
        CursedSouvenir();
        DreadDeserter();
        TrustyFishingRod();
        ResortValet();
        TravelAgent();
        BloodsailRecruiter();
        HikingTrail();
        TidePools();
        ParrotSanctuary();
        FelfireBonfire();
        Corpsicle();
        PackageDealer();
        PettyTheft();
        SirenSong();
        HuddleUp();
        NaturalTalent();
        DemonicDeal();
        ReservedSpot();
        PortalmancerSkyla();
        HandleWithBear();
        Char();
        FoodFight();
        WeaponsAttendant();
        SnoozinZookeeper();
        BusyPeon();
        MatchingOutfits();
        CarefreeCookie();
        CruiseCaptainLora();
        ScrapbookingStudent();
        SkirtingDeath();
        OctoMasseuse();
        TravelmasterDungar();
        SilvermoonBrochure();
        IcecrownBrochure();
        UngoroBrochure();
        CliffDive();
        DraconicDelicacy();
        FinePrint();
        KingTide();
        HydrationStation();
        AgencyEspionage();
        MonkeyBusiness();
        Lifeguard();
        ClimbingHook();
        Lamplighter();
        TerribleChef();
        Incindius();
        ServiceAce();
        TidepoolPupil();
        PartyPlannerVona();
        Gorgonzormu();
        DozingDragon();
        Sasquawk();
        PetParrot();
        ConnivingConman();
        SleepyResident();
        ChattyMacaw();
        Surfalopod();
        Birdwatching();
        NarainSoothfancy();
        Burndown();
        SeaShanty();
        MaestraMaskMerchant();
        CarryOnGrub();
        Robocaller();
        Ryecleaver();
        CarnivorousCubicle();
        Console.WriteLine("PASS island batch: 142 cards (VAC_940 VAC_934 VAC_514 VAC_412 VAC_947 VAC_413 VAC_917 VAC_915 VAC_414 VAC_950 VAC_429 VAC_943 VAC_930 VAC_927 VAC_436 VAC_508 VAC_949 VAC_305 VAC_954 VAC_437 VAC_700 VAC_435 VAC_463 VAC_440 VAC_512 VAC_402 VAC_518 VAC_958 VAC_928 VAC_337 VAC_520 VAC_404 VAC_323 VAC_951 VAC_338 VAC_916 VAC_461 VAC_418 VAC_439 VAC_921 VAC_701 VAC_423 VAC_513 VAC_301 VAC_417 VAC_416 VAC_922 VAC_925 VAC_929 VAC_425 VAC_956 VAC_332 VAC_424 VAC_426 VAC_509 VAC_445 VAC_410 VAC_521 VAC_531 VAC_532 VAC_339 VAC_340 VAC_341 VAC_446 VAC_942 VAC_944 VAC_447 VAC_960 VAC_432 VAC_438 VAC_430 VAC_517 VAC_522 VAC_409 VAC_952 VAC_427 VAC_441 VAC_335 VAC_308 VAC_329 VAC_526 VAC_533 VAC_924 VAC_421 VAC_324 VAC_450 VAC_506 VAC_524 VAC_527 VAC_529 VAC_926 VAC_931 VAC_936 VAC_948 VAC_321 VAC_442 VAC_919 VAC_932 VAC_946 VAC_304 VAC_920 VAC_945 VAC_955 VAC_333 VAC_415 VAC_511 VAC_961 VAC_406 VAC_407 VAC_408 VAC_420 VAC_443 VAC_336 VAC_525 VAC_558 VAC_935 WORK_004 WORK_006 WORK_008 WORK_017 WORK_020 WORK_026 WORK_030 WORK_043 WORK_050 WORK_010 WORK_032 WORK_028 WORK_022 WORK_003 WORK_031 WORK_011 WORK_040 WORK_013 WORK_015 WORK_012 WORK_014 WORK_021 WORK_063 WORK_024 WORK_041 WORK_042)");
    }

    // [VAC_940] 1-mana 1/1 Warlock Demon: Battlecry: Summon two 1/1 Felbeasts. Deal 3 damage to your hero.
    private static void PartyFiend()
    {
        CheckIdentity("VAC_940", 1, 1, 1);
        var card = Cards.FromId("VAC_940");
        Check(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "VAC_940 prints Demon Battlecry");
        var token = Cards.FromId("VAC_940t");
        Check(token != null && token.Implemented && token.Cost == 1 && token.ATK == 1 && token.Health == 1 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.DEMON), "VAC_940t is the 1/1 Demon Felbeast token");

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_940");
        var felbeasts = p.BoardZone.Where(m => m.Card.Id == "VAC_940t").ToArray();
        Check(p.BoardZone.Count == 3 && felbeasts.Length == 2, "VAC_940 summons two Felbeasts beside itself");
        Check(felbeasts.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.DEMON) && m.Controller == p),
            "both Felbeasts are friendly 1/1 Demons");
        Check(p.Hero.Health == 27 && p.Hero.Damage == 3 && p.Opponent.Hero.Damage == 0, "VAC_940 deals 3 damage to its own hero only");
    }

    // [VAC_934] 7-mana 4/20 Neutral Beast with Taunt: Battlecry: Deal 10 damage to this minion.
    private static void BeachedWhale()
    {
        CheckIdentity("VAC_934", 7, 4, 20);
        var card = Cards.FromId("VAC_934");
        Check(card.IsRace(Race.BEAST) && card[GameTag.TAUNT] == 1 && card[GameTag.BATTLECRY] == 1,
            "VAC_934 prints Taunt Beast Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_934");
        var whale = p.BoardZone.Single(m => m.Card.Id == "VAC_934");
        Check(whale.AttackDamage == 4 && whale.Health == 10 && whale.Damage == 10 && whale.HasTaunt,
            "VAC_934 enters as a 4/20 Taunt that has taken 10 damage");
        Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0 && p.BoardZone.Count == 1,
            "Beached Whale only damages itself");
    }

    // [VAC_514] 2-mana 2/2 Pirate with Rush: Deathrattle: Summon a 1/1 Dreadhound with Reborn.
    private static void DreadhoundHandler()
    {
        CheckIdentity("VAC_514", 2, 2, 2);
        var card = Cards.FromId("VAC_514");
        Check(card.IsRace(Race.PIRATE) && card[GameTag.RUSH] == 1 && card.Deathrattle, "VAC_514 prints Rush Pirate Deathrattle");
        var token = Cards.FromId("VAC_514t");
        Check(token != null && token.Implemented && token.Cost == 1 && token.ATK == 1 && token.Health == 1 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.UNDEAD) && token[GameTag.REBORN] == 1,
            "VAC_514t is the 1/1 Reborn Undead Dreadhound token");

        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_514");
        var handler = p.BoardZone.Single(m => m.Card.Id == "VAC_514");
        Check(handler.AttackDamage == 2 && handler.Health == 2 && handler.IsRush && handler.IsRace(Race.PIRATE),
            "VAC_514 enters as a 2/2 Rush Pirate");
        Core2026Proof.Kill(g, handler);
        var hound = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_514t");
        Check(hound != null && hound.AttackDamage == 1 && hound.Health == 1 && hound.IsRace(Race.UNDEAD) && hound[GameTag.REBORN] == 1,
            "VAC_514 Deathrattle summons a 1/1 Dreadhound with Reborn");
        Check(hound.Controller == p && hound.IsRush == false, "the Dreadhound is a friendly token without Rush");
        Core2026Proof.Kill(g, hound);
        var revived = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_514t");
        Check(revived != null && revived != hound && revived.Health == 1 && revived[GameTag.HAS_BEEN_REBORN] == 1,
            "the Dreadhound's printed Reborn returns it as a 1/1 copy");
    }

    // [VAC_412] 1-mana 3/3 Hunter Beast with Rush: Battlecry: Summon a 2/1 Worm for your opponent.
    private static void CatchOfTheDay()
    {
        CheckIdentity("VAC_412", 1, 3, 3);
        var card = Cards.FromId("VAC_412");
        Check(card.IsRace(Race.BEAST) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1, "VAC_412 prints Rush Beast Battlecry");
        var token = Cards.FromId("VAC_412t");
        Check(token != null && token.Implemented && token.Cost == 1 && token.ATK == 2 && token.Health == 1 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.BEAST), "VAC_412t is the 2/1 Beast Delicious Worm token");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_412");
        var self = p.BoardZone.Single();
        Check(self.Card.Id == "VAC_412" && self.AttackDamage == 3 && self.Health == 3 && self.IsRush, "Catch of the Day enters as a 3/3 Rush Beast");
        var worm = p.Opponent.BoardZone.SingleOrDefault();
        Check(worm != null && worm.Card.Id == "VAC_412t" && worm.Controller == p.Opponent && worm.AttackDamage == 2 && worm.Health == 1,
            "the Delicious Worm is summoned for the opponent");
        Check(p.BoardZone.Count == 1 && p.HandZone.Count == 0, "the controller gets no friendly Worm");
    }

    // [VAC_947] 4-mana 4/5 Neutral Elemental: Battlecry: Give all other minions -1/-1.
    // Deathrattle: Give all other minions +1/+1.
    private static void WavePoolThrasher()
    {
        CheckIdentity("VAC_947", 4, 4, 5);
        var card = Cards.FromId("VAC_947");
        Check(card.IsRace(Race.ELEMENTAL) && card.Deathrattle && card[GameTag.BATTLECRY] == 1, "VAC_947 prints Elemental Battlecry Deathrattle");
        Check(Cards.FromId("VAC_947e1")?.Implemented == true && Cards.FromId("VAC_947e1").Name == "Low Tide", "VAC_947e1 Low Tide enchantment is registered");
        Check(Cards.FromId("VAC_947e2")?.Implemented == true && Cards.FromId("VAC_947e2").Name == "High Tide", "VAC_947e2 High Tide enchantment is registered");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemyA = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var enemyB = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_947");
        var thrasher = p.BoardZone.Single(m => m.Card.Id == "VAC_947");
        Check(thrasher.AttackDamage == 4 && thrasher.Health == 5, "the Thrasher is not affected by its own Battlecry");
        Check(ally.AttackDamage == 3 && ally.Health == 4 && enemyA.AttackDamage == 3 && enemyA.Health == 4 &&
            enemyB.AttackDamage == 3 && enemyB.Health == 4, "Battlecry gives every other minion on both sides -1/-1");
        Check(ally.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_947e1") == true, "Battlecry uses the official Low Tide enchantment");

        Core2026Proof.Kill(g, thrasher);
        Check(ally.AttackDamage == 4 && ally.Health == 5 && enemyA.AttackDamage == 4 && enemyA.Health == 5 &&
            enemyB.AttackDamage == 4 && enemyB.Health == 5, "Deathrattle gives every other minion on both sides +1/+1");
        Check(ally.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_947e2") == true, "Deathrattle uses the official High Tide enchantment");
    }

    // [VAC_413] 5-mana 4/6 Hunter Legendary: At the end of your turn, get a 2/3 Island Crocolisk.
    // Deathrattle: Give all minions in your hand +2/+3.
    private static void RangerGilly()
    {
        CheckIdentity("VAC_413", 5, 4, 6);
        var card = Cards.FromId("VAC_413");
        Check(card[GameTag.TRIGGER_VISUAL] == 1 && card.Deathrattle, "VAC_413 prints trigger and Deathrattle");
        var token = Cards.FromId("VAC_413t");
        Check(token != null && token.Implemented && token.Cost == 2 && token.ATK == 2 && token.Health == 3 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.BEAST), "VAC_413t is the 2/3 Island Crocolisk token");
        Check(Cards.FromId("VAC_413e3")?.Implemented == true && Cards.FromId("VAC_413e3").Name == "Toothy", "VAC_413e3 Toothy enchantment is registered");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_413");
        var gilly = p.BoardZone.Single(m => m.Card.Id == "VAC_413");
        Check(p.HandZone.Count == 0, "no Crocolisk before the end of the turn");
        Core2026Proof.End(g);
        var croc = p.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "VAC_413t");
        Check(croc != null && croc.Card.Cost == 2 && croc.Card.ATK == 2 && croc.Card.Health == 3 && croc.Card.IsRace(Race.BEAST),
            "end of turn adds a 2/3 Beast Island Crocolisk to hand");

        var handMinion = (Minion)Core2026Proof.Add(p, "CS2_182");
        var handSpell = Core2026Proof.Add(p, "CS2_029");
        var handMinion2 = (Minion)Core2026Proof.Add(p, "CS2_120");
        Check(handMinion.AttackDamage == 4 && handMinion.Health == 5, "hand fixture");
        Core2026Proof.Kill(g, gilly);
        Check(handMinion.AttackDamage == 6 && handMinion.Health == 8 && handMinion2.AttackDamage == 4 && handMinion2.Health == 6,
            "Deathrattle gives all minions in hand +2/+3");
        Check(handMinion.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_413e3") == true, "hand buff uses the official Toothy enchantment");
        Check(handSpell.Card.Type == CardType.SPELL && handSpell.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_413e3") != true,
            "the spell in hand is untouched by the Deathrattle");
        Check(croc.AttackDamage == 4 && croc.Health == 6, "the Crocolisk is a minion in hand, so it also receives +2/+3");
    }

    // [VAC_917] 4-mana 3/4 Paladin: Battlecry: Draw your lowest Cost card.
    // Deathrattle: Draw your highest Cost card.
    private static void Grillmaster()
    {
        CheckIdentity("VAC_917", 4, 3, 4);
        var card = Cards.FromId("VAC_917");
        Check(card.Deathrattle && card[GameTag.BATTLECRY] == 1, "VAC_917 prints Battlecry and Deathrattle");

        // Explicit bottom-to-top deck: War Golem (7) is the highest, Magma Rager (3) and River Crocolisk (2) the lowest.
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_182", "CS2_186", "CS2_120", "CS2_182", "CS2_200", "CS2_118", "CS2_182");
        Core2026Proof.Play(g, p, "VAC_917");
        var grillmaster = p.BoardZone.Single(m => m.Card.Id == "VAC_917");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_120", "Battlecry draws the lowest Cost card (River Crocolisk, 2)");
        Check(p.DeckZone.Count == 7 && p.DeckZone.Any(c => c.Card.Id == "CS2_186") && p.DeckZone.Any(c => c.Card.Id == "CS2_200"),
            "higher Cost cards stay in the deck");
        Core2026Proof.Kill(g, grillmaster);
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "CS2_186"), "Deathrattle draws the highest Cost card (War Golem, 7)");
        Check(p.DeckZone.Count == 6 && p.DeckZone.Any(c => c.Card.Id == "CS2_200") && p.DeckZone.Any(c => c.Card.Id == "CS2_118"),
            "the 6-Cost and 3-Cost cards stay in the deck");
    }

    // [VAC_915] 6-mana Paladin Holy spell: Deal $4 damage. Give a random friendly minion +4/+4.
    private static void PowerSpike()
    {
        CheckIdentity("VAC_915", 6, 0, 0, CardType.SPELL);
        var card = Cards.FromId("VAC_915");
        Check(card[GameTag.SPELL_SCHOOL] == 5, "VAC_915 is a Holy spell");
        Check(Cards.FromId("VAC_915e")?.Implemented == true && Cards.FromId("VAC_915e").Name == "Power Spike", "VAC_915e enchantment is registered");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_915", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 4, "Power Spike deals $4 damage to the chosen enemy hero");
        Check(friend.AttackDamage == 8 && friend.Health == 9, "Power Spike gives the friendly minion +4/+4");
        Check(friend.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_915e") == true, "the buff uses the official Power Spike enchantment");

        var alone = NewGame(CardClass.PALADIN);
        var q = alone.Player1;
        Core2026Proof.Play(alone, q, "VAC_915", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 4 && q.BoardZone.Count == 0, "with no friendly minion only the damage happens");
    }

    // [WORK_010] 6-mana 2/2 Death Knight Undead with Taunt: Deathrattle: Summon a random 8-Cost minion.
    private static void TravelSecurity()
    {
        CheckIdentity("WORK_010", 6, 2, 2);
        var card = Cards.FromId("WORK_010");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.TAUNT] == 1 && card.Deathrattle, "WORK_010 prints Taunt Undead Deathrattle");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_010");
        var body = p.BoardZone.Single(m => m.Card.Id == "WORK_010");
        Check(body.AttackDamage == 2 && body.Health == 2 && body.HasTaunt && body.IsRace(Race.UNDEAD), "Travel Security enters as a 2/2 Taunt Undead");
        Core2026Proof.Kill(g, body);
        Check(p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 0, "Deathrattle summons exactly one minion for its controller");
        var summoned = p.BoardZone.Single();
        Check(summoned.Card.Type == CardType.MINION && summoned.Card.Cost == 8 && summoned.Card.Collectible,
            "the summoned minion is a collectible 8-Cost minion");
    }

    // [WORK_032] 3-mana 4/3 Priest Common Undead: Battlecry: If your hero took damage this turn, summon a copy of this.
    private static void JobShadower()
    {
        CheckIdentity("WORK_032", 3, 4, 3);
        var card = Cards.FromId("WORK_032");
        Check(card.IsRace(Race.UNDEAD) && card[GameTag.BATTLECRY] == 1, "WORK_032 prints Undead Battlecry");

        var calm = NewGame(CardClass.PRIEST);
        var p = calm.Player1;
        Core2026Proof.Play(calm, p, "WORK_032");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == "WORK_032", "without hero damage Job Shadower does not copy itself");

        var g = NewGame(CardClass.PRIEST);
        var owner = g.Player1;
        DamageOwnHero(g, owner, 1);
        Check(owner.Hero.Damage == 1 && owner.Hero.DamageTakenThisTurn == 1, "fixture: hero took 1 damage this turn");
        Core2026Proof.Play(g, owner, "WORK_032");
        var copies = owner.BoardZone.Where(m => m.Card.Id == "WORK_032").ToArray();
        Check(copies.Length == 2 && copies.All(m => m.AttackDamage == 4 && m.Health == 3), "after hero damage Job Shadower summons a 4/3 copy of itself");
        Check(owner.HandZone.Count == 0, "the copy is summoned, not added to hand");
    }

    // [VAC_414] 3-mana Priest Fire spell: Deal $2 damage to all enemies. If your hero took damage this turn, deal $1 more.
    private static void HotCoals()
    {
        CheckIdentity("VAC_414", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_414")[GameTag.SPELL_SCHOOL] == 2, "VAC_414 is a Fire spell");

        var plain = NewGame(CardClass.PRIEST);
        var p = plain.Player1;
        var a = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var b = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(plain, p, "VAC_414");
        Check(p.Opponent.Hero.Damage == 2 && a.Health == 3 && b.Health == 3 && p.Hero.Damage == 0,
            "without hero damage Hot Coals deals $2 to all enemies");

        var g = NewGame(CardClass.PRIEST);
        var q = g.Player1;
        var c = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var d = Core2026Proof.Summon(q.Opponent, "CS2_182");
        DamageOwnHero(g, q, 1);
        Core2026Proof.Play(g, q, "VAC_414");
        Check(q.Opponent.Hero.Damage == 3 && c.Health == 2 && d.Health == 2, "after hero damage Hot Coals deals $3 to all enemies");
        Check(q.Hero.Damage == 1, "Hot Coals does not damage the caster's hero");
    }

    // [VAC_943] 3-mana 1/6 Warlock Demon: Deathrattle: If it's your turn, summon a 6/6 Imp with Taunt.
    private static void SacrificialImp()
    {
        CheckIdentity("VAC_943", 3, 1, 6);
        var card = Cards.FromId("VAC_943");
        Check(card.IsRace(Race.DEMON) && card.Deathrattle, "VAC_943 prints Demon Deathrattle");
        var token = Cards.FromId("VAC_943t");
        Check(token != null && token.Implemented && token.Cost == 6 && token.ATK == 6 && token.Health == 6 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.DEMON) && token[GameTag.TAUNT] == 1,
            "VAC_943t is the 6/6 Taunt Demon Monstrous Imp token");

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_943");
        var imp = p.BoardZone.Single(m => m.Card.Id == "VAC_943");
        Check(imp.AttackDamage == 1 && imp.Health == 6 && imp.IsRace(Race.DEMON), "Sacrificial Imp enters as a 1/6 Demon");
        Core2026Proof.Kill(g, imp);
        var big = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_943t");
        Check(big != null && big.AttackDamage == 6 && big.Health == 6 && big.HasTaunt && big.IsRace(Race.DEMON),
            "on its controller's turn the Deathrattle summons a 6/6 Taunt Imp");

        var enemyTurn = NewGame(CardClass.WARLOCK);
        var q = enemyTurn.Player1;
        Core2026Proof.Play(enemyTurn, q, "VAC_943");
        var other = q.BoardZone.Single(m => m.Card.Id == "VAC_943");
        Core2026Proof.End(enemyTurn);
        Core2026Proof.Kill(enemyTurn, other);
        Check(q.BoardZone.Count == 0 && q.Opponent.BoardZone.Count == 0, "on the opponent's turn the Deathrattle summons nothing");
    }

    // [WORK_003] 4-mana Paladin spell: Restore #4 Health. Summon 3 Silver Hand Recruits. Draw 2 cards.
    private static void VacationPlanning()
    {
        CheckIdentity("WORK_003", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        p.Hero.Damage = 6;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "WORK_003", p.Hero);
        Check(p.Hero.Damage == 2 && p.Hero.Health == 28, "Vacation Planning restores 4 Health to the chosen character");
        var recruits = p.BoardZone.Where(m => m.Card.Id == "CS2_101t").ToArray();
        Check(recruits.Length == 3 && recruits.All(m => m.Card.Name == "Silver Hand Recruit" && m.AttackDamage == 1 && m.Health == 1),
            "Vacation Planning summons three 1/1 Silver Hand Recruits");
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2, "Vacation Planning draws 2 cards");
        Check(p.Opponent.Hero.Damage == 0 && p.Opponent.BoardZone.Count == 0, "only the caster's side is affected");
    }

    // [WORK_028] 4-mana Death Knight spell: Give ALL minions Reborn, then destroy all minions.
    private static void EternalLayover()
    {
        CheckIdentity("WORK_028", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p, "CS2_182");
        var b = Core2026Proof.Summon(p, "CS2_120");
        var c = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var d = Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Play(g, p, "WORK_028");
        Check(a.Zone == p.GraveyardZone && b.Zone == p.GraveyardZone && c.Zone == p.Opponent.GraveyardZone && d.Zone == p.Opponent.GraveyardZone,
            "Eternal Layover destroys every original minion");
        var own = p.BoardZone.ToArray();
        var theirs = p.Opponent.BoardZone.ToArray();
        Check(own.Length == 2 && theirs.Length == 2, "every minion on both sides is resummoned by Reborn");
        Check(own.All(m => m.Health == 1 && m[GameTag.HAS_BEEN_REBORN] == 1) &&
            theirs.All(m => m.Health == 1 && m[GameTag.HAS_BEEN_REBORN] == 1),
            "each Reborn copy returns with 1 Health and its Reborn spent");
        Check(own.Any(m => m.Card.Id == "CS2_182" && m.AttackDamage == 4) && own.Any(m => m.Card.Id == "CS2_120" && m.AttackDamage == 2) &&
            theirs.Any(m => m.Card.Id == "CS2_182" && m.AttackDamage == 4) && theirs.Any(m => m.Card.Id == "CS2_120" && m.AttackDamage == 2),
            "the resummoned copies keep their Attack and card identity");
    }

    // [VAC_950] 7-mana 6/7 Druid Elemental with Rush and Taunt: Costs (1) if you have at least 10 Mana Crystals.
    private static void BoulderingBuddy()
    {
        CheckIdentity("VAC_950", 7, 6, 7);
        var card = Cards.FromId("VAC_950");
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.RUSH] == 1 && card[GameTag.TAUNT] == 1, "VAC_950 prints Rush Taunt Elemental");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var cheap = Core2026Proof.Add(p, "VAC_950");
        Check(p.BaseMana == 10 && cheap.Cost == 1, "at 10 Mana Crystals Bouldering Buddy costs (1)");
        Core2026Proof.Play(g, p, "VAC_950");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_950");
        Check(p.UsedMana == 1 && body.AttackDamage == 6 && body.Health == 7 && body.IsRush && body.HasTaunt,
            "Bouldering Buddy is played for 1 Mana as a 6/7 Rush Taunt");

        var low = NewGame(CardClass.DRUID);
        var q = low.Player1;
        q.BaseMana = 9;
        var full = Core2026Proof.Add(q, "VAC_950");
        Check(full.Cost == 7, "with 9 Mana Crystals Bouldering Buddy keeps its printed Cost of 7");
    }

    // [VAC_429] 4-mana 4/4 Death Knight Undead: Costs (1) if a character is Frozen.
    private static void SnowShredder()
    {
        CheckIdentity("VAC_429", 4, 4, 4);
        Check(Cards.FromId("VAC_429").IsRace(Race.UNDEAD), "VAC_429 prints Undead");

        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var card = Core2026Proof.Add(p, "VAC_429");
        Check(card.Cost == 4, "with nothing Frozen Snow Shredder costs 4");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        victim.IsFrozen = true;
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 1, "a Frozen enemy minion makes Snow Shredder cost (1)");
        victim.IsFrozen = false;
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 4, "thawing the minion restores the printed Cost");
        p.Opponent.Hero.IsFrozen = true;
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 1, "a Frozen hero also makes Snow Shredder cost (1)");
        p.Opponent.Hero.IsFrozen = false;
        g.DeathProcessingAndAuraUpdate();
        var friend = Core2026Proof.Summon(p, "CS2_120");
        friend.IsFrozen = true;
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 1, "a Frozen friendly minion also makes Snow Shredder cost (1)");
        friend.IsFrozen = false;
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 4, "no Frozen character restores the printed Cost");
        p.BaseMana = 10;
        p.UsedMana = 0;
        Core2026Proof.Play(g, p, "VAC_429");
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_429"), "Snow Shredder is playable at its printed Cost");
    }

    // [WORK_031] 2-mana 4/4 Priest Rare: Battlecry: Put the highest Cost card in your hand on top of your deck.
    private static void EnvoyOfProsperity()
    {
        CheckIdentity("WORK_031", 2, 4, 4);
        Check(Cards.FromId("WORK_031")[GameTag.BATTLECRY] == 1, "WORK_031 prints Battlecry");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, "CS2_182");
        var ogre = Core2026Proof.Add(p, "CS2_200");
        var croc = Core2026Proof.Add(p, "CS2_120");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "WORK_031");
        Check(p.HandZone.Count == 2 && p.HandZone.Contains(yeti) && p.HandZone.Contains(croc) && !p.HandZone.Contains(ogre),
            "Battlecry moves the highest Cost card (Boulderfist Ogre, 6) out of hand");
        Check(p.DeckZone.Count == deckBefore + 1 && ReferenceEquals(p.DeckZone[p.DeckZone.Count - 1], ogre),
            "the highest Cost card is placed on top of the deck");
        var drawn = Generic.Draw(p);
        Check(ReferenceEquals(drawn, ogre) && p.HandZone.Contains(ogre) && p.HandZone.Count == 3,
            "the next draw is the card put on top");
    }

    // [VAC_930] 7-mana 5/8 Demon Hunter Demon: Whenever this attacks, give your hero +5 Attack this turn.
    private static void AllTerrainVoidhound()
    {
        CheckIdentity("VAC_930", 7, 5, 8);
        Check(Cards.FromId("VAC_930").IsRace(Race.DEMON) && Cards.FromId("VAC_930")[GameTag.TRIGGER_VISUAL] == 1, "VAC_930 prints Demon trigger");
        Check(Cards.FromId("VAC_930e")?.Implemented == true && Cards.FromId("VAC_930e").Name == "Off Road", "VAC_930e Off Road enchantment is registered");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_186");
        Core2026Proof.Play(g, p, "VAC_930");
        var hound = p.BoardZone.Single(m => m.Card.Id == "VAC_930");
        Check(p.Hero.AttackDamage == 0 && hound.AttackDamage == 5 && hound.Health == 8, "fixture: hero has no Attack before the attack");
        Core2026Proof.Attack(g, hound, victim);
        Check(p.Hero.AttackDamage == 5, "attacking with All Terrain Voidhound gives the hero +5 Attack this turn");
        Check(victim.Health == 2 && hound.Health == 1, "the minion combat itself uses the printed 5/8 stats against a 7/7");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +5 Attack expires at the end of the turn");
    }

    // [VAC_927] 2-mana 2/2 Demon Hunter Demon: After a friendly Pirate attacks, give your hero +1 Attack this turn.
    private static void AdrenalineFiend()
    {
        CheckIdentity("VAC_927", 2, 2, 2);
        Check(Cards.FromId("VAC_927").IsRace(Race.DEMON) && Cards.FromId("VAC_927")[GameTag.TRIGGER_VISUAL] == 1, "VAC_927 prints Demon trigger");
        Check(Cards.FromId("VAC_927e")?.Implemented == true && Cards.FromId("VAC_927e").Name == "Adrenaline", "VAC_927e Adrenaline enchantment is registered");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_927");
        var pirateA = Core2026Proof.Summon(p, "VAC_926t");
        var pirateB = Core2026Proof.Summon(p, "VAC_926t");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Check(pirateA.IsRace(Race.PIRATE) && pirateB.IsRace(Race.PIRATE) && !yeti.IsRace(Race.PIRATE), "fixture: two friendly Pirates and a non-Pirate");
        Check(p.Hero.AttackDamage == 0, "fixture: hero starts with no Attack");
        Core2026Proof.Attack(g, yeti, p.Opponent.Hero);
        Check(p.Hero.AttackDamage == 0, "a non-Pirate attack does not trigger Adrenaline Fiend");
        Core2026Proof.Attack(g, pirateA, p.Opponent.Hero);
        Check(p.Hero.AttackDamage == 1, "after a friendly Pirate attacks the hero gains +1 Attack this turn");
        Core2026Proof.Attack(g, pirateB, p.Opponent.Hero);
        Check(p.Hero.AttackDamage == 2, "a second friendly Pirate attack stacks another +1 Attack");
        Check(p.Opponent.Hero.Damage == 6, "the three attackers dealt 4 + 1 + 1 damage to the enemy hero");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +1 Attack expires at the end of the turn");
    }

    // [WORK_022] 3-mana Warrior Rare spell: Give your hero +3 Attack and "Also damages adjacent minions" this turn.
    private static void PunchCard()
    {
        CheckIdentity("WORK_022", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_022e")?.Implemented == true && Cards.FromId("WORK_022e").Name == "Punched In", "WORK_022e Punched In enchantment is registered");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var middle = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var right = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var friend = Core2026Proof.Summon(p, "CS2_120");
        Check(p.Hero.AttackDamage == 0, "fixture: hero starts with no Attack");
        Core2026Proof.Play(g, p, "WORK_022");
        Check(p.Hero.AttackDamage == 3, "Punch Card gives the hero +3 Attack this turn");
        Check(g.Process(HeroAttackTask.Any(p, middle)), "the buffed hero can attack the middle enemy minion");
        Check(middle.Health == 2 && left.Health == 2 && right.Health == 2,
            "the hero's attack also damages both adjacent enemy minions");
        Check(friend.Health == 3 && friend.AttackDamage == 2, "friendly minions are not hit by the cleave");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 4, "only the defender retaliates against the hero");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && p.Hero[CombatRules.Cleave] == 0, "the Attack and cleave both expire at the end of the turn");
    }

    // [VAC_436] 2-mana 1/4 Death Knight Undead: Whenever you play a Deathrattle minion, give it Reborn.
    private static void BrittleboneBuccaneer()
    {
        CheckIdentity("VAC_436", 2, 1, 4);
        Check(Cards.FromId("VAC_436").IsRace(Race.UNDEAD) && Cards.FromId("VAC_436")[GameTag.TRIGGER_VISUAL] == 1, "VAC_436 prints Undead trigger");

        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_436");
        var buccaneer = p.BoardZone.Single(m => m.Card.Id == "VAC_436");
        var plain = Core2026Proof.Summon(p, "CS2_182");
        Check(plain[GameTag.REBORN] == 0, "fixture: a plain minion has no Reborn");
        Core2026Proof.Play(g, p, "VAC_514");
        var handler = p.BoardZone.Single(m => m.Card.Id == "VAC_514");
        Check(handler[GameTag.REBORN] == 1 && handler[GameTag.HAS_BEEN_REBORN] == 0,
            "playing a Deathrattle minion gives it a fresh Reborn");
        Core2026Proof.Play(g, p, "CS2_120");
        var croc = p.BoardZone.Single(m => m.Card.Id == "CS2_120");
        Check(croc[GameTag.REBORN] == 0, "a minion without Deathrattle receives no Reborn");
        Check(buccaneer[GameTag.REBORN] == 0, "Brittlebone Buccaneer does not give itself Reborn");

        Core2026Proof.Kill(g, handler);
        var rebornHandler = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_514" && m.Health == 1);
        var hound = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_514t");
        Check(rebornHandler != null && rebornHandler.AttackDamage == 2 && rebornHandler[GameTag.HAS_BEEN_REBORN] == 1,
            "the granted Reborn returns the Deathrattle minion as a 2/1 copy");
        Check(hound != null && hound.AttackDamage == 1 && hound.Health == 1 && hound[GameTag.REBORN] == 1,
            "the Deathrattle still summons its 1/1 Reborn Dreadhound");
    }

    // [VAC_508] 2-mana Druid spell: Gain 2 Mana Crystals next turn only.
    private static void TrailMix()
    {
        CheckIdentity("VAC_508", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_508");
        Check(p.TemporaryMana == 0 && p.BaseMana == 10 && p.RemainingMana == 8,
            "Trail Mix grants no Mana this turn (2 of 10 paid, 8 left)");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent && p.TemporaryMana == 0, "the booked Mana waits through the opponent's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.TemporaryMana == 2 && p.BaseMana == 10 && p.RemainingMana == 12,
            "start of the next turn grants 2 temporary Mana Crystals only");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.TemporaryMana == 0 && p.RemainingMana == 10,
            "the temporary Mana does not carry into the following turn");
    }

    // [VAC_949] 3-mana Druid Epic spell: Increase your maximum Mana by 3 and gain an empty Mana Crystal.
    private static void NewHeights()
    {
        CheckIdentity("VAC_949", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Check(p[GameTag.MAXRESOURCES] == 10 && p.BaseMana == 10, "fixture: 10 Mana Crystals and a cap of 10");
        // Played through the legal option directly: the spell itself changes UsedMana (empty crystal), so the
        // Play helper's "UsedMana == paid cost" postcondition does not apply.
        var card = Core2026Proof.Add(p, "VAC_949");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var play = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);
        Check(play != null && g.Process(play), "New Heights is accepted as a legal play at 10 Mana Crystals");
        Check(p[GameTag.MAXRESOURCES] == 13, "New Heights raises the maximum Mana by 3 (cap 13)");
        Check(p.BaseMana == 11 && p.UsedMana == 4 && p.RemainingMana == 7,
            "New Heights also grants one empty Mana Crystal: 11 max, 4 spent (3 spell + 1 empty), 7 available");
    }

    // [VAC_305] 5-mana Shaman Rare Frost spell: Summon two 2/4 Elementals with Taunt and "Deathrattle: Gain 4 Armor".
    private static void FrostyDecor()
    {
        CheckIdentity("VAC_305", 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_305")[GameTag.SPELL_SCHOOL] == 3, "VAC_305 is a Frost spell");
        var token = Cards.FromId("VAC_305t");
        Check(token != null && token.Implemented && token.Cost == 3 && token.ATK == 2 && token.Health == 4 &&
            token.Type == CardType.MINION && !token.Collectible && token.IsRace(Race.ELEMENTAL) &&
            token[GameTag.TAUNT] == 1 && token.Deathrattle, "VAC_305t is the 2/4 Taunt Elemental Ice Sculpture token");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_305");
        var sculptures = p.BoardZone.Where(m => m.Card.Id == "VAC_305t").ToArray();
        Check(sculptures.Length == 2 && sculptures.All(m => m.AttackDamage == 2 && m.Health == 4 && m.HasTaunt && m.IsRace(Race.ELEMENTAL)),
            "Frosty Decor summons two 2/4 Taunt Elementals");
        Check(p.Hero.Armor == 0 && p.Opponent.BoardZone.Count == 0, "no Armor before the sculptures die");
        Core2026Proof.Kill(g, sculptures[0]);
        Check(p.Hero.Armor == 4, "the first Ice Sculpture Deathrattle grants 4 Armor");
        Core2026Proof.Kill(g, sculptures[1]);
        Check(p.Hero.Armor == 8 && p.BoardZone.Count == 0, "the second Ice Sculpture grants another 4 Armor");
    }

    // [WORK_011] 2-mana 0/3 Shaman Totem: At the end of your turn, give adjacent minions +1/+1.
    private static void HydrationTotem()
    {
        CheckIdentity("WORK_011", 2, 0, 3);
        Check(Cards.FromId("WORK_011").IsRace(Race.TOTEM) && Cards.FromId("WORK_011")[GameTag.TRIGGER_VISUAL] == 1, "WORK_011 prints Totem trigger");
        Check(Cards.FromId("WORK_011e")?.Implemented == true && Cards.FromId("WORK_011e").Name == "Chatting", "WORK_011e Chatting enchantment is registered");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_011");
        var totem = p.BoardZone.Single(m => m.Card.Id == "WORK_011");
        var left = Core2026Proof.Summon(p, "CS2_182");
        var right = (Minion)Entity.FromCard(p, Cards.FromId("CS2_120"));
        Generic.SummonBlock(g, right, 0, null);
        g.DeathProcessingAndAuraUpdate();
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Check(totem.ZonePosition == 1 && right.ZonePosition == 0 && left.ZonePosition == 2,
            "fixture: Hydration Totem sits between two friendly minions (right, totem, left)");
        Core2026Proof.End(g);
        Check(left.AttackDamage == 5 && left.Health == 6 && right.AttackDamage == 3 && right.Health == 4,
            "at the end of the turn both adjacent minions get +1/+1");
        Check(left.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_011e") == true &&
            right.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_011e") == true, "the buff uses the official Chatting enchantment");
        Check(totem.AttackDamage == 0 && totem.Health == 3 && enemy.AttackDamage == 4 && enemy.Health == 5,
            "the Totem itself and non-adjacent minions are untouched");
    }

    // [VAC_954] 4-mana 3/3 Shaman Naga: Battlecry: Reduce the Cost of a spell of each school in your hand by (2).
    private static void CabaretHeadliner()
    {
        CheckIdentity("VAC_954", 4, 3, 3);
        Check(Cards.FromId("VAC_954").IsRace(Race.NAGA) && Cards.FromId("VAC_954")[GameTag.BATTLECRY] == 1, "VAC_954 prints Naga Battlecry");
        Check(Cards.FromId("VAC_954e1")?.Implemented == true && Cards.FromId("VAC_954e1").Name == "Siren Serenade", "VAC_954e1 Siren Serenade enchantment is registered");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var fireball = (Spell)Core2026Proof.Add(p, "CS2_029");
        var hotCoals = (Spell)Core2026Proof.Add(p, "VAC_414");
        var frost = (Spell)Core2026Proof.Add(p, "VAC_305");
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        Check(fireball.Cost == 4 && hotCoals.Cost == 3 && frost.Cost == 5 && yeti.Cost == 4, "fixture: hand spells and minion at printed Cost");
        Core2026Proof.Play(g, p, "VAC_954");
        Check(frost.Cost == 3 && frost.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_954e1") == true,
            "the only Frost spell in hand gets -2 Cost from VAC_954e1");
        bool fireballReduced = fireball.Cost == 2 && hotCoals.Cost == 3;
        bool hotCoalsReduced = fireball.Cost == 4 && hotCoals.Cost == 1;
        Check(fireballReduced ^ hotCoalsReduced, "exactly one of the two Fire spells gets -2 Cost");
        Check(yeti.Cost == 4 && yeti.AttackDamage == 4 && yeti.Health == 5, "the minion in hand is untouched");
        Check(fireball.Zone == p.HandZone && hotCoals.Zone == p.HandZone && frost.Zone == p.HandZone, "all discounted spells remain in hand");
    }

    // [VAC_437] 4-mana 4/4 Death Knight Legendary Undead: Battlecry: Draw a spell of each spell school.
    private static void Buttons()
    {
        CheckIdentity("VAC_437", 4, 4, 4);
        Check(Cards.FromId("VAC_437").IsRace(Race.UNDEAD) && Cards.FromId("VAC_437")[GameTag.BATTLECRY] == 1, "VAC_437 prints Undead Battlecry");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        // bottom-to-top: one Fire, one Fire, one Frost, one Fel, one minion.
        SetDeck(p, "CS2_029", "VAC_414", "VAC_305", "VAC_951", "CS2_182");
        Core2026Proof.Play(g, p, "VAC_437");
        var drawn = p.HandZone.OfType<Spell>().ToArray();
        Check(drawn.Length == 3, "Buttons draws exactly one spell for each of the three schools present");
        Check(drawn.Select(s => s.Card[GameTag.SPELL_SCHOOL]).OrderBy(x => x).SequenceEqual(new[] { 2, 3, 7 }),
            "the drawn spells cover Fire (2), Frost (3) and Fel (7)");
        Check(p.DeckZone.Count == 2 && p.DeckZone.OfType<Spell>().Single().Card[GameTag.SPELL_SCHOOL] == 2 &&
            p.DeckZone.Any(c => c.Card.Id == "CS2_182"), "the second Fire spell and the minion stay in the deck");
    }

    // [VAC_700] 8-mana Rogue Epic spell: Destroy two random enemy minions.
    // Costs (1) less for each card you've played from another class.
    private static void SnatchAndGrab()
    {
        CheckIdentity("VAC_700", 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var snatch = Core2026Proof.Add(p, "VAC_700");
        Check(snatch.Cost == 8, "with no other-class plays Snatch and Grab costs its printed 8");
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "fixture: Fireball dealt 6 damage to the enemy hero");
        Check(snatch.Cost == 7, "playing a Mage Fireball as a Rogue reduces Snatch and Grab's Cost by (1)");
        g.DeathProcessingAndAuraUpdate();
        Check(snatch.Cost == 7, "the discount persists after the aura update");
        Core2026Proof.Play(g, p, "VAC_700");
        Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Card.Id == "CS2_182",
            "Snatch and Grab destroys two of the three enemy minions");
        Check(p.BoardZone.Count == 0, "the caster's own board is untouched");
    }

    // [VAC_435] 3-mana 3/4 Mage: Your first spell each turn costs (2) less.
    private static void MaroonedArchmage()
    {
        CheckIdentity("VAC_435", 3, 3, 4);
        Check(Cards.FromId("VAC_435")[GameTag.AURA] == 1, "VAC_435 prints the persistent aura tag");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_435");
        var fireball = (Spell)Core2026Proof.Add(p, "CS2_029");
        var intellect = (Spell)Core2026Proof.Add(p, "CS2_023");
        g.DeathProcessingAndAuraUpdate();
        Check(fireball.Cost == 2 && intellect.Cost == 1,
            "before any spell is cast Fireball costs 2 (4-2) and Arcane Intellect costs 1 (3-2); got " + fireball.Cost + "/" + intellect.Cost);
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "the discounted Fireball still deals its 6 damage");
        g.DeathProcessingAndAuraUpdate();
        Check(intellect.Cost == 3, "after the first spell is cast the next spell returns to its printed Cost");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        g.DeathProcessingAndAuraUpdate();
        Check(g.CurrentPlayer == p && intellect.Cost == 1 && fireball.Cost == 2,
            "on the next turn the first spell is discounted again; got " + intellect.Cost);

        var spent = NewGame(CardClass.MAGE);
        var q = spent.Player1;
        Core2026Proof.Play(spent, q, "CS2_029", q.Opponent.Hero);
        Core2026Proof.Play(spent, q, "VAC_435");
        var late = (Spell)Core2026Proof.Add(q, "CS2_029");
        spent.DeathProcessingAndAuraUpdate();
        Check(late.Cost == 4, "if a spell was already cast this turn, later spells get no discount from a newly played Archmage; got " + late.Cost);
    }

    // [VAC_463] 3-mana 3/4 Neutral Pirate: Your cards from another class cost (1) less.
    private static void Concierge()
    {
        CheckIdentity("VAC_463", 3, 3, 4);
        Check(Cards.FromId("VAC_463").IsRace(Race.PIRATE) && Cards.FromId("VAC_463")[GameTag.AURA] == 1, "VAC_463 prints Pirate aura body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_463");
        var mageSpell = (Spell)Core2026Proof.Add(p, "CS2_029");
        var warriorSpell = (Spell)Core2026Proof.Add(p, "WORK_022");
        var neutralMinion = (Minion)Core2026Proof.Add(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(mageSpell.Cost == 3, "a Mage spell in a Warrior's hand costs (1) less (Fireball 4 -> 3)");
        Check(warriorSpell.Cost == 3 && neutralMinion.Cost == 4, "own-class and Neutral cards keep their printed Cost");
    }

    // [VAC_440] 3-mana 2/5 Neutral Rare Pirate: Enemy cards that didn't start in their deck cost (2) more.
    private static void CustomsEnforcer()
    {
        CheckIdentity("VAC_440", 3, 2, 5);
        Check(Cards.FromId("VAC_440").IsRace(Race.PIRATE) && Cards.FromId("VAC_440")[GameTag.AURA] == 1, "VAC_440 prints Pirate aura body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "VAC_440");
        var generated = Core2026Proof.Add(o, "CS2_182");
        var natural = o.DeckZone[o.DeckZone.Count - 1];
        o.DeckZone.Remove(natural);
        Generic.AddHandPhase(o, natural);
        g.DeathProcessingAndAuraUpdate();
        Check(generated.Cost == 6, "an opponent card generated straight into hand costs (2) more (Yeti 4 -> 6)");
        Check(natural.Cost == 4, "an opponent card that started in their deck keeps its printed Cost");
        Check(ReferenceEquals(generated, o.HandZone[o.HandZone.Count - 1]) || o.HandZone.Contains(generated), "fixture: generated card is in the enemy hand");
    }

    // [VAC_512] 1-mana 2/3 Priest Undead: Whenever this minion takes damage, also deal that amount to your hero.
    private static void BrainMasseuse()
    {
        CheckIdentity("VAC_512", 1, 2, 3);
        Check(Cards.FromId("VAC_512").IsRace(Race.UNDEAD) && Cards.FromId("VAC_512")[GameTag.TRIGGER_VISUAL] == 1, "VAC_512 prints Undead trigger");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_512");
        var masseuse = p.BoardZone.Single(m => m.Card.Id == "VAC_512");
        Check(masseuse.AttackDamage == 2 && masseuse.Health == 3 && p.Hero.Damage == 0, "fixture: 2/3 with an undamaged hero");
        new DamageTask(2, EntityType.TARGET).Process(g, p, p.Hero, masseuse, new TaskStack());
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(masseuse.Health == 1 && masseuse.Damage == 2, "Brain Masseuse takes the 2 damage");
        Check(p.Hero.Damage == 2 && p.Opponent.Hero.Damage == 0, "the same 2 damage is also dealt to its controller's hero");
        new DamageTask(1, EntityType.TARGET).Process(g, p, p.Hero, masseuse, new TaskStack());
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(masseuse.Health == 0 && p.Hero.Damage == 3, "a later 1 damage also hits the hero for 1");
    }

    // [VAC_402] 3-mana 2/2 Death Knight Undead:
    // Deathrattle: Freeze 3 random enemies. Any that were already Frozen take 5 damage instead.
    private static void FrostbittenFreebooter()
    {
        CheckIdentity("VAC_402", 3, 2, 2);
        Check(Cards.FromId("VAC_402").IsRace(Race.UNDEAD) && Cards.FromId("VAC_402").Deathrattle, "VAC_402 prints Undead Deathrattle");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var frozen = Core2026Proof.Summon(o, "CS2_186");
        frozen.IsFrozen = true;
        var fresh = Core2026Proof.Summon(o, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(frozen.IsFrozen && !fresh.IsFrozen && !o.Hero.IsFrozen, "fixture: one Frozen 7/7, one unfrozen 4/5 and an unfrozen enemy hero");
        Core2026Proof.Play(g, p, "VAC_402");
        var boot = p.BoardZone.Single(m => m.Card.Id == "VAC_402");
        Core2026Proof.Kill(g, boot);
        Check(o.Hero.IsFrozen, "the enemy hero is one of the three frozen enemies");
        Check(frozen.IsFrozen && frozen.Health == 2 && frozen.Damage == 5, "the already-Frozen 7/7 took 5 damage instead of being Frozen again");
        Check(fresh.IsFrozen && fresh.Health == 5 && fresh.Damage == 0, "the unfrozen 4/5 was Frozen without taking damage");
    }

    // [VAC_518] 3-mana 1/5 Druid Taunt: Deathrattle: Draw another Taunt minion. Reduce its Cost by (2).
    private static void TortollanTraveler()
    {
        CheckIdentity("VAC_518", 3, 1, 5);
        Check(Cards.FromId("VAC_518")[GameTag.TAUNT] == 1 && Cards.FromId("VAC_518").Deathrattle, "VAC_518 prints Taunt Deathrattle");
        Check(Cards.FromId("VAC_518e")?.Implemented == true && Cards.FromId("VAC_518e").Name == "Travelling", "VAC_518e Travelling enchantment is registered");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_125", "CS2_182");
        Core2026Proof.Play(g, p, "VAC_518");
        var traveler = p.BoardZone.Single(m => m.Card.Id == "VAC_518");
        Check(traveler.HasTaunt && traveler.AttackDamage == 1 && traveler.Health == 5, "Tortollan Traveler enters as a 1/5 Taunt");
        Core2026Proof.Kill(g, traveler);
        var drawn = p.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "CS2_125");
        Check(drawn != null, "Deathrattle draws the Taunt minion (Ironfur Grizzly) from the deck");
        Check(drawn.Cost == 1 && drawn.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_518e") == true,
            "the drawn Taunt minion gets -2 Cost from VAC_518e (3 -> 1)");
        Check(p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id == "CS2_182"), "non-Taunt cards stay in the deck");
    }

    // [VAC_958] 1-mana 1/2 Neutral Rare with all minion types:
    // Deathrattle: Shuffle this into your deck. It keeps any enchantments.
    private static void AdaptiveAmalgam()
    {
        CheckIdentity("VAC_958", 1, 1, 2);
        Check(Cards.FromId("VAC_958").IsRace(Race.ALL) && Cards.FromId("VAC_958").Deathrattle, "VAC_958 prints all minion types and Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_958");
        var amalgam = p.BoardZone.Single(m => m.Card.Id == "VAC_958");
        Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_915e"), p.Hero, amalgam);
        Check(amalgam.AttackDamage == 5 && amalgam.Health == 6 && amalgam.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_915e") == true,
            "fixture: the Amalgam carries the +4/+4 Power Spike enchantment");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Kill(g, amalgam);
        Check(amalgam.Zone == p.GraveyardZone && p.DeckZone.Count == deckBefore + 1, "Deathrattle shuffles the Amalgam into the deck");
        var returned = p.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "VAC_958");
        Check(returned != null && returned != amalgam && returned.AttackDamage == 5 && returned.Health == 6,
            "the shuffled Amalgam keeps the +4/+4 enchantment");
        Check(returned.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_915e") == true, "the kept +4/+4 is the same VAC_915e attachment");
    }

    // [VAC_928] 3-mana Demon Hunter Rare spell with Outcast: Both players draw 3 cards. Outcast: Only you do.
    private static void Paraglide()
    {
        CheckIdentity("VAC_928", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_928")[GameTag.OUTCAST] == 1, "VAC_928 prints Outcast");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int ownDeck = p.DeckZone.Count, opDeck = p.Opponent.DeckZone.Count;
        Core2026Proof.Play(g, p, "VAC_928");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == ownDeck - 3, "played from the hand edge (Outcast), only the caster draws 3 cards");
        Check(p.Opponent.HandZone.Count == 0 && p.Opponent.DeckZone.Count == opDeck, "the opponent draws nothing under Outcast");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        int qDeck = q.DeckZone.Count, qOpDeck = q.Opponent.DeckZone.Count;
        var left = Core2026Proof.Add(q, "CS2_182");
        var para = Core2026Proof.Add(q, "VAC_928");
        var right = Core2026Proof.Add(q, "CS2_120");
        Check(para.ZonePosition == 1, "fixture: Paraglide sits in the middle of a three-card hand");
        Core2026Proof.PlayEntity(g2, q, para);
        Check(q.HandZone.Count == 5 && q.DeckZone.Count == qDeck - 3, "without Outcast the controller draws 3 cards (2 kept + 3 drawn)");
        Check(q.Opponent.HandZone.Count == 3 && q.Opponent.DeckZone.Count == qOpDeck - 3, "without Outcast the opponent also draws 3 cards");
        Check(q.HandZone.Contains(left) && q.HandZone.Contains(right), "the other hand cards stay in hand");
    }

    // [VAC_337] 3-mana 2/4 Warrior with Tradeable and Taunt: When you draw this, get a copy of it.
    private static void LineCook()
    {
        CheckIdentity("VAC_337", 3, 2, 4);
        var card = Cards.FromId("VAC_337");
        Check(card[GameTag.TAUNT] == 1 && card[GameTag.TRADEABLE] == 1, "VAC_337 prints Taunt and Tradeable");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "VAC_337");
        var drawn = Generic.Draw(p);
        Check(drawn != null && drawn.Card.Id == "VAC_337", "fixture: drew Line Cook from the top of the deck");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182", "only Line Cook left the deck");
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == "VAC_337") == 2, "drawing Line Cook adds one copy of it to hand");
        Check(p.HandZone.Contains(drawn), "the drawn Line Cook itself stays in hand");
        var copy = p.HandZone.First(c => c.Card.Id == "VAC_337" && !ReferenceEquals(c, drawn));
        Check(copy != drawn && copy.Controller == p && copy.Card.Cost == 3 && copy.Card.ATK == 2 && copy.Card.Health == 4,
            "the copy is a fresh 3-cost 2/4 Line Cook for the drawing player");
    }

    // [WORK_040] 3-mana 2/4 Neutral Rare: After ANY card is drawn, make it Temporary.
    private static void ClumsySteward()
    {
        CheckIdentity("WORK_040", 3, 2, 4);
        Check(Cards.FromId("WORK_040")[GameTag.TRIGGER_VISUAL] == 1, "WORK_040 prints trigger body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_040");
        var own = Generic.Draw(p);
        Check(own != null && TemporaryRules.IsTemporary(own), "a card drawn by the controller becomes Temporary");
        var theirs = Generic.Draw(p.Opponent);
        Check(theirs != null && TemporaryRules.IsTemporary(theirs), "a card drawn by the opponent also becomes Temporary");
        Check(p.HandZone.Contains(own) && p.Opponent.HandZone.Contains(theirs), "both cards are in hand while drawn");
        Core2026Proof.End(g);
        Check(!p.HandZone.Contains(own) && p.HandZone.Count == 0, "the controller's Temporary card is discarded at the end of their turn");
        Check(p.Opponent.HandZone.Contains(theirs), "the opponent's Temporary card waits for their own turn to end");
        Core2026Proof.End(g);
        Check(!p.Opponent.HandZone.Contains(theirs) && p.Opponent.HandZone.Count == 0, "the opponent's Temporary card is discarded at the end of their turn");
    }

    // [WORK_013] 3-mana 3/3 Shaman Elemental: Battlecry: Give +1/+1 to all other Battlecry minions in your hand, deck,
    // and battlefield.
    private static void Turbulus()
    {
        CheckIdentity("WORK_013", 3, 3, 3);
        Check(Cards.FromId("WORK_013").IsRace(Race.ELEMENTAL) && Cards.FromId("WORK_013")[GameTag.BATTLECRY] == 1, "WORK_013 prints Elemental Battlecry");
        Check(Cards.FromId("WORK_013e")?.Implemented == true && Cards.FromId("WORK_013e").Name == "Turbulence", "WORK_013e Turbulence enchantment is registered");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var boardBc = Core2026Proof.Summon(p, "VAC_934");
        var boardPlain = Core2026Proof.Summon(p, "CS2_182");
        var enemyBc = Core2026Proof.Summon(p.Opponent, "VAC_940");
        var handBc = (Minion)Core2026Proof.Add(p, "VAC_940");
        var handPlain = (Minion)Core2026Proof.Add(p, "CS2_182");
        SetDeck(p, "VAC_940", "CS2_182");
        Check(boardBc.AttackDamage == 4 && boardBc.Health == 20 && handBc.AttackDamage == 1 && handBc.Health == 1, "fixture: unbuffed Battlecry minions");
        Core2026Proof.Play(g, p, "WORK_013");
        var turbulus = p.BoardZone.Single(m => m.Card.Id == "WORK_013");
        Check(handBc.AttackDamage == 2 && handBc.Health == 2 && handBc.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_013e") == true,
            "the Battlecry minion in hand gets +1/+1 from WORK_013e");
        Check(boardBc.AttackDamage == 5 && boardBc.Health == 21, "the other friendly Battlecry minion on the battlefield gets +1/+1");
        var deckBc = p.DeckZone.OfType<Minion>().Single(m => m.Card.Id == "VAC_940");
        Check(deckBc.AttackDamage == 2 && deckBc.Health == 2 && deckBc.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_013e") == true,
            "the Battlecry minion in the deck gets +1/+1");
        Check(handPlain.AttackDamage == 4 && handPlain.Health == 5 && boardPlain.AttackDamage == 4 && boardPlain.Health == 5,
            "non-Battlecry minions in hand and battlefield are untouched");
        var deckPlain = p.DeckZone.OfType<Minion>().Single(m => m.Card.Id == "CS2_182");
        Check(deckPlain.AttackDamage == 4 && deckPlain.Health == 5, "the non-Battlecry minion in the deck is untouched");
        Check(turbulus.AttackDamage == 3 && turbulus.Health == 3, "Turbulus does not buff itself");
        Check(enemyBc.AttackDamage == 1 && enemyBc.Health == 1, "enemy Battlecry minions are untouched");
    }

    // [WORK_015] 6-mana 6/6 Demon Hunter Demon with Rush: Deathrattle: Reduce the Cost of a random minion in your
    // hand by (6).
    private static void SpiritPeddler()
    {
        CheckIdentity("WORK_015", 6, 6, 6);
        Check(Cards.FromId("WORK_015").IsRace(Race.DEMON) && Cards.FromId("WORK_015")[GameTag.RUSH] == 1 && Cards.FromId("WORK_015").Deathrattle,
            "WORK_015 prints Rush Demon Deathrattle");
        Check(Cards.FromId("WORK_015e")?.Implemented == true && Cards.FromId("WORK_015e").Name == "Peddled", "WORK_015e Peddled enchantment is registered");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var golem = (Minion)Core2026Proof.Add(p, "CS2_186");
        var spell = Core2026Proof.Add(p, "CS2_029");
        Core2026Proof.Play(g, p, "WORK_015");
        var peddler = p.BoardZone.Single(m => m.Card.Id == "WORK_015");
        Check(peddler.IsRush && peddler.AttackDamage == 6 && peddler.Health == 6, "Spirit Peddler enters as a 6/6 Rush Demon");
        Check(golem.Cost == 7 && spell.Cost == 4, "fixture: no discount while alive");
        Core2026Proof.Kill(g, peddler);
        Check(golem.Cost == 1 && golem.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_015e") == true,
            "Deathrattle reduces the random hand minion's Cost by (6) from WORK_015e (War Golem 7 -> 1)");
        Check(spell.Cost == 4 && spell.Card.Type == CardType.SPELL, "the spell in hand is not discounted");
    }

    // [VAC_520] 1-mana Mage Frost spell: Deal $2 damage randomly split among all enemy minions.
    // (3 Drinks left!) -> VAC_520t (2 Drinks left!) -> VAC_520t2 (Last Drink!).
    private static void SeabreezeChalice()
    {
        CheckIdentity("VAC_520", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_520")[GameTag.SPELL_SCHOOL] == 3, "VAC_520 is a Frost spell");
        foreach (var id in new[] { "VAC_520t", "VAC_520t2" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 1 &&
                token.Class == CardClass.MAGE && token.Rarity == Rarity.COMMON && !token.Collectible,
                id + " is a registered non-collectible 1-cost Mage Drink token");
        }
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p.Opponent, "CS2_186");
        var b = Core2026Proof.Summon(p.Opponent, "CS2_186");
        var c = Core2026Proof.Summon(p.Opponent, "CS2_186");
        int Total() => a.Damage + b.Damage + c.Damage;
        Core2026Proof.Play(g, p, "VAC_520");
        Check(Total() == 2 && p.Opponent.Hero.Damage == 0, "first Chalice deals 2 damage split among the enemy minions only");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_520t", "3-use Chalice returns the 2-drinks version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0]);
        Check(Total() == 4 && p.Opponent.Hero.Damage == 0, "second drink adds another 2 damage among enemy minions");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_520t2", "2-drink Chalice returns the last-drink version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0]);
        Check(Total() == 6 && p.Opponent.Hero.Damage == 0, "last drink adds the final 2 damage among enemy minions");
        Check(p.HandZone.Count == 0, "the last drink is consumed and not returned");
    }

    // [VAC_404] 1-mana Priest Shadow spell: Deal $2 damage to a minion. Deal $2 damage to your hero.
    // (3 Drinks left!) -> VAC_404t1 -> VAC_404t2.
    private static void NightshadeTea()
    {
        CheckIdentity("VAC_404", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_404")[GameTag.SPELL_SCHOOL] == 6, "VAC_404 is a Shadow spell");
        foreach (var id in new[] { "VAC_404t1", "VAC_404t2" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 1 &&
                token.Class == CardClass.PRIEST && token.Rarity == Rarity.RARE && !token.Collectible,
                id + " is a registered non-collectible 1-cost Priest Drink token");
        }
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_404", yeti);
        Check(yeti.Health == 3 && yeti.Damage == 2 && p.Hero.Damage == 2 && p.Opponent.Hero.Damage == 0,
            "Nightshade Tea deals 2 to the minion and 2 to its caster's hero");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_404t1", "3-use Tea returns the 2-drinks version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], yeti);
        Check(yeti.Health == 1 && p.Hero.Damage == 4, "second drink deals another 2 to the minion and 2 to the hero");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_404t2", "2-drink Tea returns the last-drink version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone && p.Hero.Damage == 6 && p.HandZone.Count == 0,
            "last drink destroys the 1-Health minion and deals the final 2 to the hero");
    }

    // [VAC_323] 2-mana Shaman Fire spell: Deal $1 damage to all enemies.
    // (3 Drinks left!) -> VAC_323t -> VAC_323t2.
    private static void MaltedMagma()
    {
        CheckIdentity("VAC_323", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_323")[GameTag.SPELL_SCHOOL] == 2, "VAC_323 is a Fire spell");
        foreach (var id in new[] { "VAC_323t", "VAC_323t2" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 2 &&
                token.Class == CardClass.SHAMAN && token.Rarity == Rarity.COMMON && !token.Collectible,
                id + " is a registered non-collectible 2-cost Shaman Drink token");
        }
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_186");
        var friend = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_323");
        Check(p.Opponent.Hero.Damage == 1 && enemy.Health == 6 && friend.Health == 5 && p.Hero.Damage == 0,
            "first Malted Magma deals 1 damage to all enemies only");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_323t", "3-use Magma returns the 2-drinks version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0]);
        Check(p.Opponent.Hero.Damage == 2 && enemy.Health == 5, "second drink deals another 1 to all enemies");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_323t2", "2-drink Magma returns the last-drink version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0]);
        Check(p.Opponent.Hero.Damage == 3 && enemy.Health == 4 && friend.Health == 5 && p.HandZone.Count == 0,
            "last drink deals the final 1 to all enemies and is consumed");
    }

    // [VAC_951] 3-mana Warlock Lifesteal Fel spell: Deal $3 damage to a minion.
    // (3 Drinks left!) -> VAC_951t -> VAC_951t2.
    private static void HealthDrink()
    {
        CheckIdentity("VAC_951", 3, 0, 0, CardType.SPELL);
        var card = Cards.FromId("VAC_951");
        Check(card[GameTag.LIFESTEAL] == 1 && card[GameTag.SPELL_SCHOOL] == 7, "VAC_951 is a Lifesteal Fel spell");
        foreach (var id in new[] { "VAC_951t", "VAC_951t2" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 3 &&
                token.Class == CardClass.WARLOCK && token.Rarity == Rarity.RARE && !token.Collectible &&
                token[GameTag.LIFESTEAL] == 1, id + " is a registered non-collectible 3-cost Lifesteal Warlock Drink token");
        }
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p.Opponent, "CS2_186");
        var b = Core2026Proof.Summon(p.Opponent, "CS2_186");
        var c = Core2026Proof.Summon(p.Opponent, "CS2_186");
        p.Hero.Damage = 6;
        Core2026Proof.Play(g, p, "VAC_951", a);
        Check(a.Health == 4 && p.Hero.Damage == 3, "Health Drink deals 3 damage to the minion and heals the hero for 3");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_951t", "3-use Health Drink returns the 2-drinks version");
        p.Hero.Damage = 6;
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], b);
        Check(b.Health == 4 && p.Hero.Damage == 3, "the 2-drinks version also deals 3 and heals 3");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_951t2", "2-drink Health Drink returns the last-drink version");
        p.Hero.Damage = 6;
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], c);
        Check(c.Health == 4 && p.Hero.Damage == 3 && p.HandZone.Count == 0, "the last drink deals 3, heals 3 and is consumed");
    }

    // [VAC_338] 1-mana Warrior spell: Give a minion in your hand +2/+1. (3 Drinks left!) -> VAC_338t -> VAC_338t2.
    private static void CupOMuscle()
    {
        CheckIdentity("VAC_338", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_338e")?.Implemented == true && Cards.FromId("VAC_338e").Name == "Meal in a Cup",
            "VAC_338e Meal in a Cup enchantment is registered");
        foreach (var id in new[] { "VAC_338t", "VAC_338t2" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 1 &&
                token.Class == CardClass.WARRIOR && token.Rarity == Rarity.COMMON && !token.Collectible,
                id + " is a registered non-collectible 1-cost Warrior Drink token");
        }
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        var golem = (Minion)Core2026Proof.Add(p, "CS2_186");
        var spell = Core2026Proof.Add(p, "CS2_029");
        Check(yeti.AttackDamage + golem.AttackDamage == 11 && yeti.Health + golem.Health == 12, "fixture: 4/5 + 7/7 in hand");
        Core2026Proof.Play(g, p, "VAC_338");
        Check(yeti.AttackDamage + golem.AttackDamage == 13 && yeti.Health + golem.Health == 13,
            "first Cup o' Muscle gives one random hand minion +2/+1");
        Check(spell.Cost == 4 && spell.Card.Type == CardType.SPELL && spell.AppliedEnchantments == null,
            "the spell in hand is untouched");
        Check(p.HandZone.Any(x => x.Card.Id == "VAC_338t"), "3-use Cup o' Muscle returns the 2-drinks version");
        Check((yeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_338e") == true) ^
            (golem.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_338e") == true),
            "exactly one of the two minions carries the official Meal in a Cup enchantment");
        Core2026Proof.PlayEntity(g, p, p.HandZone.Single(x => x.Card.Id == "VAC_338t"));
        Check(yeti.AttackDamage + golem.AttackDamage == 15 && yeti.Health + golem.Health == 14,
            "second drink gives another +2/+1 to a random minion in hand");
        Check(p.HandZone.Any(x => x.Card.Id == "VAC_338t2"), "2-drink Cup o' Muscle returns the last-drink version");
        Core2026Proof.PlayEntity(g, p, p.HandZone.Single(x => x.Card.Id == "VAC_338t2"));
        Check(yeti.AttackDamage + golem.AttackDamage == 17 && yeti.Health + golem.Health == 15,
            "last drink gives the final +2/+1");
        Check(!p.HandZone.Any(x => x.Card.Id.StartsWith("VAC_338", StringComparison.Ordinal) && x.Card.Type == CardType.SPELL),
            "the Cup o' Muscle cycle ends after three uses");
    }

    // [VAC_916] 1-mana Paladin Holy spell: Give a character Divine Shield. (3 Drinks left!) -> VAC_916t2 -> VAC_916t3.
    private static void DivineBrew()
    {
        CheckIdentity("VAC_916", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_916")[GameTag.SPELL_SCHOOL] == 5, "VAC_916 is a Holy spell");
        foreach (var id in new[] { "VAC_916t2", "VAC_916t3" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && token.Type == CardType.SPELL && token.Cost == 1 &&
                token.Class == CardClass.PALADIN && token.Rarity == Rarity.RARE && !token.Collectible &&
                token[GameTag.SPELL_SCHOOL] == 5, id + " is a registered non-collectible 1-cost Paladin Drink token");
        }
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p, "CS2_182");
        var b = Core2026Proof.Summon(p, "CS2_182");
        var c = Core2026Proof.Summon(p, "CS2_120");
        Core2026Proof.Play(g, p, "VAC_916", a);
        Check(a[GameTag.DIVINE_SHIELD] == 1 && b[GameTag.DIVINE_SHIELD] == 0, "Divine Brew gives the chosen character Divine Shield");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_916t2", "3-use Divine Brew returns the 2-drinks version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], b);
        Check(b[GameTag.DIVINE_SHIELD] == 1 && a[GameTag.DIVINE_SHIELD] == 1, "second drink shields the next chosen character");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_916t3", "2-drink Divine Brew returns the last-drink version");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], c);
        Check(c[GameTag.DIVINE_SHIELD] == 1 && p.HandZone.Count == 0, "last drink shields the final target and is consumed");
    }

    // [VAC_461] 2-mana 2/2 Neutral Pirate: Deathrattle: Get a random Drink spell. (It has 3 uses!)
    private static void DrinkServer()
    {
        CheckIdentity("VAC_461", 2, 2, 2);
        Check(Cards.FromId("VAC_461").IsRace(Race.PIRATE) && Cards.FromId("VAC_461").Deathrattle, "VAC_461 prints Pirate Deathrattle");
        var baseDrinks = new[] { "VAC_520", "VAC_404", "VAC_323", "VAC_951", "VAC_338", "VAC_916" };
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 12; seed++)
        {
            var g = NewGame(CardClass.WARRIOR, seed: seed);
            var p = g.Player1;
            Core2026Proof.Play(g, p, "VAC_461");
            var server = p.BoardZone.Single(m => m.Card.Id == "VAC_461");
            Core2026Proof.Kill(g, server);
            Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Type == CardType.SPELL, "Deathrattle adds one Drink spell to hand");
            string id = p.HandZone[0].Card.Id;
            Check(baseDrinks.Contains(id), "the Drink is one of the six base 3-use Drinks, got " + id);
            Check(Cards.FromId(id).Implemented, "the received base Drink is implemented: " + id);
            seen.Add(id);
        }
        Check(seen.Count >= 2, "over several seeds Drink Server awards different base Drinks");
    }

    // [VAC_418] 5-mana 5/5 Priest Undead with Taunt: Costs (1) less for each time your hero has taken damage on
    // your turn.
    private static void SaunaRegular()
    {
        CheckIdentity("VAC_418", 5, 5, 5);
        Check(Cards.FromId("VAC_418").IsRace(Race.UNDEAD) && Cards.FromId("VAC_418")[GameTag.TAUNT] == 1, "VAC_418 prints Taunt Undead");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var sauna = Core2026Proof.Add(p, "VAC_418");
        Check(sauna.Cost == 5, "with no own-turn hero damage Sauna Regular costs its printed 5");
        DamageOwnHero(g, p, 2);
        g.DeathProcessingAndAuraUpdate();
        Check(sauna.Cost == 4, "one damage event on the controller's own turn reduces the Cost by (1), regardless of amount");
        DamageOwnHero(g, p, 1);
        g.DeathProcessingAndAuraUpdate();
        Check(sauna.Cost == 3, "a second own-turn damage event reduces the Cost by another (1)");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent, "fixture: opponent's turn");
        new DamageTask(1, EntityType.HERO).Process(g, p, p.Hero, p.Hero, new TaskStack());
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(sauna.Cost == 3, "damage taken on the opponent's turn does not count");
        Core2026Proof.End(g);
        g.DeathProcessingAndAuraUpdate();
        Check(sauna.Cost == 3, "the own-turn damage count persists into later turns");
        Core2026Proof.Play(g, p, "VAC_418");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_418");
        Check(p.UsedMana == 3 && body.AttackDamage == 5 && body.Health == 5 && body.HasTaunt && body.IsRace(Race.UNDEAD),
            "Sauna Regular is played for 3 Mana as a 5/5 Taunt Undead");
    }

    // [VAC_439] 10-mana 8/8 Neutral: Costs (2) less for each time you've used a location this game.
    private static void SeasideGiant()
    {
        CheckIdentity("VAC_439", 10, 8, 8);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var giant = Core2026Proof.Add(p, "VAC_439");
        Check(giant.Cost == 10, "with no location uses Seaside Giant costs its printed 10");
        Core2026Proof.Play(g, p, "ETC_449");
        var first = p.BoardZone.GetLocations().Single(l => l.Card.Id == "ETC_449");
        Check(g.Process(new ActivateLocationTask(p, first)), "fixture: first Fan Club activation accepted");
        g.DeathProcessingAndAuraUpdate();
        Check(giant.Cost == 8, "one location use reduces Seaside Giant's Cost by (2)");
        Core2026Proof.Play(g, p, "ETC_449");
        var second = p.BoardZone.GetLocations().Last(l => l.Card.Id == "ETC_449" && !ReferenceEquals(l, first));
        Check(g.Process(new ActivateLocationTask(p, second)), "fixture: second Fan Club activation accepted");
        g.DeathProcessingAndAuraUpdate();
        Check(giant.Cost == 6, "two location uses reduce Seaside Giant's Cost to 6");
        Check(g.HistoryFacts.Query.PlayerActions().Count(f => f.ControllerId == p.Id &&
            f.Kind == HistoryPlayerActionKind.ActivateLocation) == 2, "history recorded exactly two location activations by the controller");
        Core2026Proof.Play(g, p, "VAC_439");
        Check(p.UsedMana == 6 && p.BoardZone.Any(m => m.Card.Id == "VAC_439" && m.AttackDamage == 8 && m.Health == 8),
            "Seaside Giant is played for 6 Mana as an 8/8");
    }

    // [VAC_921] 3-mana 3/2 Paladin weapon: After your hero attacks, get a 1-Cost Sunscreen that gives +1/+2.
    private static void VolleyMaul()
    {
        CheckIdentity("VAC_921", 3, 3, 2, CardType.WEAPON);
        Check(Cards.FromId("VAC_921")[GameTag.TRIGGER_VISUAL] == 1, "VAC_921 prints weapon trigger");
        var sun = Cards.FromId("VAC_917t");
        Check(sun != null && sun.Implemented && sun.Type == CardType.SPELL && sun.Cost == 1 && sun.Class == CardClass.PALADIN &&
            sun.Rarity == Rarity.INVALID && !sun.Collectible, "VAC_917t is the registered 1-cost Sunscreen spell token");
        Check(Cards.FromId("VAC_917e")?.Implemented == true && Cards.FromId("VAC_917e").Name == "Sunscreen", "VAC_917e Sunscreen enchantment is registered");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_921");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "VAC_921" && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "Volley Maul equips as a 3/2 weapon");
        Check(p.HandZone.Count == 0, "no Sunscreen before the hero attacks");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "the hero attacks with Volley Maul");
        Check(p.Opponent.Hero.Damage == 3 && weapon.Durability == 1, "the attack deals 3 damage and consumes one Durability");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "VAC_917t" && p.HandZone[0].Cost == 1,
            "after the hero attacks, get a 1-Cost Sunscreen");
        Core2026Proof.PlayEntity(g, p, p.HandZone[0], yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 7 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_917e") == true,
            "Sunscreen gives the chosen minion +1/+2 through VAC_917e");
    }

    // [VAC_701] 3-mana 3/3 Rogue Epic Pirate: Battlecry: Set the Attack and Durability of your weapon to 3.
    private static void SwarthySwordshiner()
    {
        CheckIdentity("VAC_701", 3, 3, 3);
        Check(Cards.FromId("VAC_701").IsRace(Race.PIRATE) && Cards.FromId("VAC_701")[GameTag.BATTLECRY] == 1, "VAC_701 prints Pirate Battlecry");
        Check(Cards.FromId("VAC_701e")?.Implemented == true && Cards.FromId("VAC_701e").Name == "Polished Sheen", "VAC_701e Polished Sheen enchantment is registered");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_112");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "CS2_112" && weapon.AttackDamage == 5 && weapon.Durability == 2,
            "fixture: Arcanite Reaper is equipped as 5/2");
        Core2026Proof.Play(g, p, "VAC_701");
        Check(weapon.AttackDamage == 3 && weapon.Durability == 3, "Swarthy sets the weapon's Attack and Durability to 3");
        Check(weapon.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_701e") == true, "the weapon receives VAC_701e Polished Sheen");
        var bare = NewGame(CardClass.ROGUE);
        var q = bare.Player1;
        Core2026Proof.Play(bare, q, "VAC_701");
        Check(q.Hero.Weapon == null && q.BoardZone.Any(m => m.Card.Id == "VAC_701" && m.AttackDamage == 3 && m.Health == 3),
            "without a weapon Swarthy is a plain 3/3 and does nothing else");
    }

    // [VAC_423] 5-mana 4/5 Priest Rare with Taunt: Battlecry: Set the Cost of the top card of your deck to (0).
    private static void TwilightMedium()
    {
        CheckIdentity("VAC_423", 5, 4, 5);
        Check(Cards.FromId("VAC_423")[GameTag.TAUNT] == 1 && Cards.FromId("VAC_423")[GameTag.BATTLECRY] == 1, "VAC_423 prints Taunt Battlecry");
        Check(Cards.FromId("VAC_423e4")?.Implemented == true && Cards.FromId("VAC_423e4").Name == "Candle Lit", "VAC_423e4 Candle Lit enchantment is registered");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_200");
        var top = p.DeckZone[p.DeckZone.Count - 1];
        Check(top.Card.Id == "CS2_200" && top.Cost == 6, "fixture: Boulderfist Ogre (6) is on top of the deck");
        Core2026Proof.Play(g, p, "VAC_423");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_423");
        Check(body.AttackDamage == 4 && body.Health == 5 && body.HasTaunt, "Twilight Medium enters as a 4/5 Taunt");
        Check(ReferenceEquals(p.DeckZone[p.DeckZone.Count - 1], top) && top.Cost == 0 &&
            top.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_423e4") == true, "Battlecry sets the top card of the deck to Cost (0) with VAC_423e4");
        var drawn = Generic.Draw(p) as Minion;
        Check(ReferenceEquals(drawn, top) && drawn.Cost == 0 && drawn.AttackDamage == 6 && drawn.Health == 7,
            "the next draw is the free 6/7 Ogre; only its Cost changed");
        var empty = NewGame(CardClass.PRIEST);
        var q = empty.Player1;
        foreach (var c in q.DeckZone.ToArray()) { q.DeckZone.Remove(c); q.SetasideZone.Add(c); }
        Core2026Proof.Play(empty, q, "VAC_423");
        Check(q.BoardZone.Any(m => m.Card.Id == "VAC_423"), "with an empty deck Twilight Medium still enters play");
    }

    // [VAC_513] 2-mana Death Knight Frost spell: Freeze a character. Draw a card for each Frozen character.
    private static void SlipperySlope()
    {
        CheckIdentity("VAC_513", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_513")[GameTag.SPELL_SCHOOL] == 3, "VAC_513 is a Frost spell");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "VAC_513", yeti);
        Check(yeti.IsFrozen && !p.Hero.IsFrozen && !p.Opponent.Hero.IsFrozen, "Slippery Slope freezes the chosen character");
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deckBefore - 1, "one Frozen character draws exactly one card");

        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var a = Core2026Proof.Summon(o2, "CS2_182");
        var b = Core2026Proof.Summon(o2, "CS2_182");
        o2.Hero.IsFrozen = true;
        a.IsFrozen = true;
        g2.DeathProcessingAndAuraUpdate();
        int deckBefore2 = p2.DeckZone.Count;
        Core2026Proof.Play(g2, p2, "VAC_513", b);
        Check(b.IsFrozen && a.IsFrozen && o2.Hero.IsFrozen && !p2.Hero.IsFrozen,
            "the spell freezes the target while two other characters were already Frozen");
        Check(p2.HandZone.Count == 3 && p2.DeckZone.Count == deckBefore2 - 3,
            "three Frozen characters (hero + two minions) draw three cards");
    }

    // [VAC_301] 7-mana 4/4 Shaman Epic Naga: Battlecry: Summon a random 5-Cost minion. Repeat for each spell school
    // you've cast this game.
    private static void RazzleDazzler()
    {
        CheckIdentity("VAC_301", 7, 4, 4);
        Check(Cards.FromId("VAC_301").IsRace(Race.NAGA) && Cards.FromId("VAC_301")[GameTag.BATTLECRY] == 1, "VAC_301 prints Naga Battlecry");
        var none = NewGame(CardClass.SHAMAN);
        var p = none.Player1;
        Core2026Proof.Play(none, p, "VAC_301");
        Check(p.BoardZone.Count == 2 && p.BoardZone.Count(m => m.Card.Id == "VAC_301") == 1,
            "with no spell schools cast Razzle-Dazzler summons one random 5-Cost minion");
        Check(p.BoardZone.Single(m => m.Card.Id != "VAC_301").Card.Cost == 5, "the summoned minion costs (5)");

        var g = NewGame(CardClass.SHAMAN);
        var q = g.Player1;
        Core2026Proof.Play(g, q, "CS2_029", q.Opponent.Hero); // Fire
        Core2026Proof.Play(g, q, "CS2_023");                   // Arcane
        Core2026Proof.Play(g, q, "CS2_029", q.Opponent.Hero); // Fire again: still the same school
        Core2026Proof.Play(g, q, "VAC_301");
        var others = q.BoardZone.Where(m => m.Card.Id != "VAC_301").ToArray();
        Check(q.BoardZone.Count == 4 && others.Length == 3,
            "with two distinct spell schools (Fire, Arcane) Razzle-Dazzler summons three 5-Cost minions");
        Check(others.All(m => m.Card.Cost == 5 && m.Card.Type == CardType.MINION), "every summoned minion costs (5)");
    }

    // [VAC_417] 6-mana Priest Epic Shadow spell: Summon a copy of an enemy minion. If you have 20 or less Health,
    // destroy the original.
    private static void SensoryDeprivation()
    {
        CheckIdentity("VAC_417", 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_417")[GameTag.SPELL_SCHOOL] == 6, "VAC_417 is a Shadow spell");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_417", yeti);
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "CS2_182" && p.BoardZone[0].AttackDamage == 4 &&
            p.BoardZone[0].Health == 5 && p.BoardZone[0].Controller == p && !ReferenceEquals(p.BoardZone[0], yeti),
            "Sensory Deprivation summons a fresh friendly 4/5 copy of the enemy Yeti");
        Check(ReferenceEquals(p.Opponent.BoardZone.Single(), yeti) && p.Hero.Health == 30,
            "above 20 Health the original stays on the opponent's board");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var y2 = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        p2.Hero.Damage = 9; // 21 Health
        Core2026Proof.Play(g2, p2, "VAC_417", y2);
        Check(p2.BoardZone.Count == 1 && p2.Opponent.BoardZone.Count == 1 && y2.Zone == p2.Opponent.BoardZone,
            "at 21 Health the original is not destroyed");

        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        var y3 = Core2026Proof.Summon(p3.Opponent, "CS2_182");
        p3.Hero.Damage = 10; // 20 Health
        Core2026Proof.Play(g3, p3, "VAC_417", y3);
        Check(p3.BoardZone.Count == 1 && p3.BoardZone[0].AttackDamage == 4 && p3.BoardZone[0].Health == 5,
            "at 20 Health the copy is still summoned");
        Check(p3.Opponent.BoardZone.Count == 0 && y3.Zone == p3.Opponent.GraveyardZone,
            "at 20 or less Health the original enemy minion is destroyed");
    }

    // [VAC_416] 5-mana Hunter Epic spell: Destroy an enemy minion. Deal damage equal to its Attack randomly split
    // among all enemies.
    private static void DeathRoll()
    {
        CheckIdentity("VAC_416", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_416", yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone && p.Opponent.BoardZone.Count == 0, "Death Roll destroys the chosen enemy minion");
        Check(p.Opponent.Hero.Damage == 4 && p.Hero.Damage == 0 && p.BoardZone.Count == 0,
            "with only the enemy hero remaining all 4 Attack damage hits that hero");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var y2 = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var golem = Core2026Proof.Summon(p2.Opponent, "CS2_186");
        Core2026Proof.Play(g2, p2, "VAC_416", y2);
        Check(y2.Zone == p2.Opponent.GraveyardZone, "fixture: the 4/5 Yeti is destroyed");
        Check(p2.Opponent.Hero.Damage + golem.Damage == 4, "the 4 damage from its Attack is split among the surviving enemies (hero + 7/7)");
        Check(golem.Zone == p2.Opponent.BoardZone && golem.Health == 7 - golem.Damage && p2.BoardZone.Count == 0,
            "the 7/7 War Golem survives and the friendly side is untouched");
    }

    // [VAC_922] 1-mana Paladin Rare Holy Aura spell: At the end of your turn, get a 1-Cost Sunscreen that gives
    // +1/+2. Lasts 3 turns.
    private static void LifesavingAura()
    {
        CheckIdentity("VAC_922", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_922")[GameTag.SPELL_SCHOOL] == 5, "VAC_922 is a Holy spell");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var auraSpell = (Spell)Core2026Proof.Add(p, "VAC_922");
        Core2026Proof.PlayEntity(g, p, auraSpell);
        var aura = p.SecretZone.Auras.FirstOrDefault(a => a.Card.Id == "VAC_922");
        Check(aura != null && AuraSpellRules.IsActive(aura), "Lifesaving Aura installs as an active timed Aura");
        Check(aura is Spell remaining && AuraSpellRules.Remaining(remaining) == 3, "Lifesaving Aura lasts 3 turns");
        int Sunscreens() => p.HandZone.Count(c => c.Card.Id == "VAC_917t");
        Check(Sunscreens() == 0 && p.BoardZone.Count == 0, "nothing is gained on play");
        Core2026Proof.End(g); // owner end turn 1
        Check(Sunscreens() == 1 && p.HandZone.Where(c => c.Card.Id == "VAC_917t").All(c => c.Cost == 1),
            "first end of turn adds a 1-Cost Sunscreen");
        Core2026Proof.End(g); // opponent turn
        Check(g.CurrentPlayer == p && Sunscreens() == 1, "the opponent's turn adds nothing");
        Core2026Proof.End(g); // owner end turn 2
        Check(Sunscreens() == 2 && p.HandZone.Where(c => c.Card.Id == "VAC_917t").All(c => c.Cost == 1),
            "second end of turn adds another 1-Cost Sunscreen");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // owner end turn 3
        Check(Sunscreens() == 3, "third end of turn adds the third Sunscreen");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // owner end turn 4: expired
        Check(Sunscreens() == 3, "after three turns the Aura has expired and adds nothing more");
    }

    // [VAC_925] 2-mana Demon Hunter Common Fel Sigil: At the start of your next turn, summon two 1/1 Pirates with Charge.
    private static void SigilOfSkydiving()
    {
        CheckIdentity("VAC_925", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_925")[GameTag.SPELL_SCHOOL] == 7 && Cards.FromId("VAC_925")[SigilRules.Sigil] == 1,
            "VAC_925 is a Fel Sigil spell");
        var token = Cards.FromId("VAC_926t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 1 && token.ATK == 1 &&
            token.Health == 1 && token.IsRace(Race.PIRATE) && token[GameTag.CHARGE] == 1 && !token.Collectible,
            "VAC_926t is the 1/1 Charge Pirate Falling Illidari token");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var sigil = Core2026Proof.Add(p, "VAC_925");
        Core2026Proof.PlayEntity(g, p, sigil);
        Check(SigilRules.IsActive(sigil) && sigil.Zone == p.SecretZone && p.SecretZone.OccupiedSecretSlots == 1 &&
            sigil.ActivatedTrigger?.IsActive == true, "Sigil of Skydiving waits armed in the Secret zone as an active Sigil");
        Check(p.BoardZone.Count == 0 && p.HandZone.Count == 0, "no Pirates are summoned on play");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p.Opponent && p.BoardZone.Count == 0 && SigilRules.IsActive(sigil) &&
            p.SecretZone.OccupiedSecretSlots == 1, "the Sigil does not fire on the opponent's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "fixture: back to the controller's turn");
        var pirates = p.BoardZone.Where(m => m.Card.Id == "VAC_926t").ToArray();
        Check(pirates.Length == 2 && pirates.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.PIRATE) &&
            m[GameTag.CHARGE] == 1 && !m.IsExhausted), "start of the next turn summons two ready 1/1 Charge Pirates");
        Check(!SigilRules.IsActive(sigil) && p.SecretZone.OccupiedSecretSlots == 0 && sigil.Zone == p.GraveyardZone,
            "the Sigil is retired from the Secret zone after firing");
    }

    // [VAC_929] 4-mana Demon Hunter Rare location (3 Durability): Summon two 1/1 Pirates with Charge.
    // After your hero attacks, reopen this.
    private static void DangerousCliffside()
    {
        CheckIdentity("VAC_929", 4, 0, 0, CardType.LOCATION);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var location = (BoardObject)Core2026Proof.Play(g, p, "VAC_929");
        Check(location.Card.Id == "VAC_929" && location.Durability == 3 && !location.IsExhausted,
            "Dangerous Cliffside enters with 3 Durability and is ready");
        Check(g.Process(new ActivateLocationTask(p, location)), "first location activation accepted");
        var first = p.BoardZone.Where(m => m.Card.Id == "VAC_926t").ToArray();
        Check(first.Length == 2 && first.All(m => m.AttackDamage == 1 && m.Health == 1 && m[GameTag.CHARGE] == 1 && !m.IsExhausted),
            "activation summons two ready 1/1 Pirates with Charge");
        Check(location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && location.Durability == 2,
            "after activation the location is exhausted and has 2 Durability left");
        Core2026Proof.Play(g, p, "WORK_022");
        var pirateBefore = first[0];
        Check(p.Hero.AttackDamage == 3, "fixture: Punch Card gives the hero +3 Attack");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack accepted");
        Check(p.Opponent.Hero.Damage == 3, "the hero deals 3 damage to the enemy hero");
        g.DeathProcessingAndAuraUpdate();
        Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null),
            "after the hero attacks Dangerous Cliffside is reopened");
        Check(g.Process(new ActivateLocationTask(p, location)), "second location activation accepted");
        Check(p.BoardZone.Count(m => m.Card.Id == "VAC_926t") == 4, "the reopened location summons another two Pirates");
        Check(location.Durability == 1 && location.IsExhausted && pirateBefore.Zone == p.BoardZone,
            "the second use leaves the location at 1 Durability and the first Pirates stay");
    }

    // [VAC_425] 4-mana Death Knight Rare location (5 Durability): Deal 3 damage randomly split among all enemies.
    // After a friendly minion dies, reopen this.
    private static void HorizonsEdge()
    {
        CheckIdentity("VAC_425", 4, 0, 0, CardType.LOCATION);
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var location = (BoardObject)Core2026Proof.Play(g, p, "VAC_425");
        Check(location.Card.Id == "VAC_425" && location.Durability == 5 && !location.IsExhausted,
            "Horizon's Edge enters with 5 Durability and is ready");
        var golem = Core2026Proof.Summon(o, "CS2_186");
        var friend = Core2026Proof.Summon(p, "CS2_120");
        int TotalEnemyDamage() => o.Hero.Damage + golem.Damage;
        Check(g.Process(new ActivateLocationTask(p, location)), "first location activation accepted");
        Check(TotalEnemyDamage() == 3 && friend.Damage == 0 && friend.Health == 3,
            "first activation deals 3 damage split among enemy characters only");
        Check(location.IsExhausted && location.Durability == 4, "location is exhausted at 4 Durability");
        Core2026Proof.Kill(g, friend);
        g.DeathProcessingAndAuraUpdate();
        Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null),
            "a friendly minion's death reopens Horizon's Edge");
        Check(g.Process(new ActivateLocationTask(p, location)), "second location activation accepted");
        Check(TotalEnemyDamage() == 6 && golem.Zone == o.BoardZone && golem.Health == 7 - golem.Damage,
            "second activation deals another 3 damage split among the surviving enemies (7/7 survives)");
        Check(location.Durability == 3 && location.IsExhausted, "second use leaves 3 Durability");
    }

    // [VAC_956] 2-mana 2/3 Neutral Mech: After you use a location, gain 3 Armor.
    private static void Xb931Housekeeper()
    {
        CheckIdentity("VAC_956", 2, 2, 3);
        Check(Cards.FromId("VAC_956").IsRace(Race.MECHANICAL) && Cards.FromId("VAC_956")[GameTag.TRIGGER_VISUAL] == 1,
            "VAC_956 prints Mech trigger body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "VAC_956");
        var housekeeper = p.BoardZone.Single(m => m.Card.Id == "VAC_956");
        Check(housekeeper.AttackDamage == 2 && housekeeper.Health == 3 && housekeeper.IsRace(Race.MECHANICAL),
            "XB-931 Housekeeper enters as a 2/3 Mech");
        Core2026Proof.Play(g, p, "VAC_425");
        var location = p.BoardZone.GetLocations().Single();
        var friend = Core2026Proof.Summon(p, "CS2_120");
        Core2026Proof.Summon(o, "CS2_186");
        Check(p.Hero.Armor == 0 && o.Hero.Armor == 0, "fixture: no Armor before using a location");
        Check(g.Process(new ActivateLocationTask(p, location)), "first location activation accepted");
        Check(p.Hero.Armor == 3 && o.Hero.Armor == 0,
            "after using a location XB-931 Housekeeper grants 3 Armor to its controller only");
        Core2026Proof.Kill(g, friend);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Armor == 3 && !location.IsExhausted, "the friendly death itself grants no Armor but reopens the location");
        Check(g.Process(new ActivateLocationTask(p, location)), "second location activation accepted");
        Check(p.Hero.Armor == 6, "a second location use grants another 3 Armor");

        var bare = NewGame(CardClass.WARRIOR);
        var q = bare.Player1;
        Core2026Proof.Play(bare, q, "VAC_425");
        var bareLocation = q.BoardZone.GetLocations().Single();
        Check(bare.Process(new ActivateLocationTask(q, bareLocation)), "control location activation accepted");
        Check(q.Hero.Armor == 0, "without XB-931 Housekeeper using a location grants no Armor");
    }

    // [VAC_332] 3-mana 3/2 Rogue Common Pirate: Battlecry: The next card you play from another class costs (2) less.
    private static void SeaShill()
    {
        CheckIdentity("VAC_332", 3, 3, 2);
        Check(Cards.FromId("VAC_332").IsRace(Race.PIRATE) && Cards.FromId("VAC_332")[GameTag.BATTLECRY] == 1,
            "VAC_332 prints Pirate Battlecry");
        Check(Cards.FromId("VAC_332e")?.Implemented == true && Cards.FromId("VAC_332e").Name == "Sea Shill",
            "VAC_332e Sea Shill enchantment is registered");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_332");
        var fire1 = (Spell)Core2026Proof.Add(p, "CS2_029");
        var rogue = (Spell)Core2026Proof.Add(p, "VAC_700");
        var fire2 = (Spell)Core2026Proof.Add(p, "CS2_029");
        g.DeathProcessingAndAuraUpdate();
        Check(fire1.Cost == 2 && fire2.Cost == 2, "another-class cards in hand cost (2) less (Fireball 4 -> 2)");
        Check(rogue.Cost == 8, "an own-class card keeps its printed Cost");
        Core2026Proof.Play(g, p, "VAC_700");
        g.DeathProcessingAndAuraUpdate();
        Check(fire1.Cost == 2 && fire2.Cost == 2, "playing an own-class card does not consume the discount");
        Core2026Proof.PlayEntity(g, p, fire1, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "the discounted Fireball is played for 2 and deals 6 damage");
        g.DeathProcessingAndAuraUpdate();
        Check(fire2.Cost == 4, "after playing an another-class card the discount is consumed");
        var fire3 = (Spell)Core2026Proof.Add(p, "CS2_029");
        g.DeathProcessingAndAuraUpdate();
        Check(fire3.Cost == 4, "a later another-class card gets no discount");
    }

    // [VAC_424] 4-mana 2/6 Mage Legendary: After you cast a spell, summon a random 2-Cost minion and give it Divine Shield.
    private static void RayllaSandSculptor()
    {
        CheckIdentity("VAC_424", 4, 2, 6);
        Check(Cards.FromId("VAC_424")[GameTag.TRIGGER_VISUAL] == 1, "VAC_424 prints Mage trigger body");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_424");
        var raylla = p.BoardZone.Single(m => m.Card.Id == "VAC_424");
        Check(raylla.AttackDamage == 2 && raylla.Health == 6 && p.BoardZone.Count == 1,
            "Raylla enters as a 2/6 and summons nothing by herself");
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect, a friendly spell
        var summoned = p.BoardZone.Where(m => m.Card.Id != "VAC_424").ToArray();
        Check(summoned.Length == 1, "after a friendly spell is cast Raylla summons one random 2-Cost minion");
        Check(summoned[0].Card.Type == CardType.MINION && summoned[0].Card.Cost == 2 && summoned[0][GameTag.DIVINE_SHIELD] == 1,
            "the summoned 2-Cost minion enters with Divine Shield");
        Check(raylla[GameTag.DIVINE_SHIELD] == 0 && raylla.Health == 6, "Raylla herself does not receive Divine Shield");
    }

    // [VAC_426] 4-mana 4/3 Death Knight Legendary Pirate: Deathrattle: For the rest of the game, your minions
    // have +1 Attack.
    private static void VitalityShift()
    {
        CheckIdentity("VAC_426", 4, 4, 3);
        Check(Cards.FromId("VAC_426").IsRace(Race.PIRATE) && Cards.FromId("VAC_426").Deathrattle, "VAC_426 prints Pirate Deathrattle");
        Check(Cards.FromId("VAC_426e")?.Implemented == true && Cards.FromId("VAC_426e").Name == "Vitality Shift",
            "VAC_426e Vitality Shift enchantment is registered");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(o, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_426");
        var elite = p.BoardZone.Single(m => m.Card.Id == "VAC_426");
        Check(elite.AttackDamage == 4 && elite.Health == 3 && elite.IsRace(Race.PIRATE), "VAC_426 enters as a 4/3 Pirate");
        Check(friend.AttackDamage == 4 && enemy.AttackDamage == 4, "no Attack bonus while VAC_426 is alive");
        Core2026Proof.Kill(g, elite);
        g.DeathProcessingAndAuraUpdate();
        Check(friend.AttackDamage == 5 && enemy.AttackDamage == 4,
            "Deathrattle gives every friendly minion +1 Attack for the rest of the game; enemies are untouched");
        var late = Core2026Proof.Summon(p, "CS2_120");
        var lateEnemy = Core2026Proof.Summon(o, "CS2_120");
        g.DeathProcessingAndAuraUpdate();
        Check(late.AttackDamage == 3 && late.Health == 3 && lateEnemy.AttackDamage == 2,
            "minions summoned after the Deathrattle also get +1 Attack; enemy minions do not");
    }

    // [VAC_509] 8-mana Mage Epic Frost spell: Summon three 3/6 Water Elementals that Freeze. They attack random enemies.
    private static void Tsunami()
    {
        CheckIdentity("VAC_509", 8, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_509")[GameTag.SPELL_SCHOOL] == 3, "VAC_509 is a Frost spell");
        var token = Cards.FromId("VAC_509t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 4 && token.ATK == 3 &&
            token.Health == 6 && token.Class == CardClass.MAGE && !token.Collectible && token.IsRace(Race.ELEMENTAL) &&
            token[GameTag.FREEZE] == 1, "VAC_509t is the registered 3/6 Freeze Water Elemental token");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_509");
        var elementals = p.BoardZone.Where(m => m.Card.Id == "VAC_509t").ToArray();
        Check(p.BoardZone.Count == 3 && elementals.Length == 3, "Tsunami summons three Water Elementals");
        Check(elementals.All(m => m.AttackDamage == 3 && m.Health == 6 && m.IsRace(Race.ELEMENTAL) && m[GameTag.FREEZE] == 1),
            "each summoned body is a 3/6 Elemental with the printed Freeze tag");
        Check(p.Opponent.Hero.Damage == 9 && p.Opponent.Hero.IsFrozen,
            "with only the enemy hero to attack, all three elementals hit it for 9 total and Freeze it");
        Check(p.Hero.Damage == 0 && p.Opponent.BoardZone.Count == 0, "the friendly hero is untouched");
    }

    // [VAC_445] 4-mana Death Knight spell: Summon five 1/1 Ghouls that attack random enemies.
    private static void GhoulsNight()
    {
        CheckIdentity("VAC_445", 4, 0, 0, CardType.SPELL);
        var token = Cards.FromId("VAC_445t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 1 && token.ATK == 1 &&
            token.Health == 1 && token.Class == CardClass.DEATHKNIGHT && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.IsRace(Race.UNDEAD), "VAC_445t is the registered 1/1 Undead Slumbering Ghoul token");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_445");
        var ghouls = p.BoardZone.Where(m => m.Card.Id == "VAC_445t").ToArray();
        Check(ghouls.Length == 5 && p.BoardZone.Count == 5, "Ghouls' Night summons five Slumbering Ghouls");
        Check(ghouls.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.UNDEAD)), "each Ghoul is a 1/1 Undead");
        Check(p.Opponent.Hero.Damage == 5 && p.Hero.Damage == 0 && p.Opponent.BoardZone.Count == 0,
            "each of the five Ghouls attacked the enemy hero for 1 (5 total)");
    }

    // [VAC_410] 6-mana Hunter Rare spell: Choose an enemy. Summon two 3/3 Birds with Immune while attacking to attack it.
    private static void FuriousFowls()
    {
        CheckIdentity("VAC_410", 6, 0, 0, CardType.SPELL);
        var token = Cards.FromId("VAC_410t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 3 && token.ATK == 3 &&
            token.Health == 3 && token.Class == CardClass.HUNTER && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.IsRace(Race.BEAST) && token[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            "VAC_410t is the registered 3/3 Angry Bird with Immune while attacking");
        var heroTarget = NewGame(CardClass.HUNTER);
        var p = heroTarget.Player1;
        Core2026Proof.Play(heroTarget, p, "VAC_410", p.Opponent.Hero);
        var birds = p.BoardZone.Where(m => m.Card.Id == "VAC_410t").ToArray();
        Check(birds.Length == 2 && p.BoardZone.Count == 2, "Furious Fowls summons two Angry Birds");
        Check(p.Opponent.Hero.Damage == 6 && p.Hero.Damage == 0, "both 3/3 Birds attack the chosen enemy hero for 6 total");
        Check(birds.All(b => b.Zone == p.BoardZone && b.AttackDamage == 3 && b.Health == 3),
            "both Birds survive the attack because they are Immune while attacking");

        var minionTarget = NewGame(CardClass.HUNTER);
        var q = minionTarget.Player1;
        var golem = Core2026Proof.Summon(q.Opponent, "CS2_186");
        Core2026Proof.Play(minionTarget, q, "VAC_410", golem);
        var birds2 = q.BoardZone.Where(m => m.Card.Id == "VAC_410t").ToArray();
        Check(birds2.Length == 2, "Furious Fowls summons two Birds when targeting a minion");
        Check(golem.Health == 1 && golem.Damage == 6, "both Birds attack the chosen 7/7 minion for 6 total");
        Check(birds2.All(b => b.Zone == q.BoardZone && b.Health == 3), "the Birds take no retaliation from the 7/7 while Immune while attacking");
        Check(q.Opponent.Hero.Damage == 0, "the enemy hero is not attacked when a minion was chosen");
    }

    // [VAC_521] 3-mana 3/3 Neutral Rare Undead with Taunt: Battlecry: If you're holding a spell that costs (5) or more,
    // summon a copy of this.
    private static void BumblingBellhop()
    {
        CheckIdentity("VAC_521", 3, 3, 3);
        Check(Cards.FromId("VAC_521").IsRace(Race.UNDEAD) && Cards.FromId("VAC_521")[GameTag.TAUNT] == 1 &&
            Cards.FromId("VAC_521")[GameTag.BATTLECRY] == 1, "VAC_521 prints Taunt Undead Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Add(p, "VAC_305"); // 5-Cost spell in hand
        Core2026Proof.Play(g, p, "VAC_521");
        Check(p.BoardZone.Count(m => m.Card.Id == "VAC_521") == 2,
            "with a 5-Cost spell in hand Bumbling Bellhop summons a copy of itself");
        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        Core2026Proof.Add(q, "CS2_029"); // 4-Cost spell in hand
        Core2026Proof.Play(g2, q, "VAC_521");
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_521") == 1,
            "with only a 4-Cost spell in hand no copy is summoned");
    }

    // [VAC_531] 5-mana 4/7 Neutral Murloc: After a minion is summoned for your opponent during your turn,
    // Silence and destroy it.
    private static void BayfinBodybuilder()
    {
        CheckIdentity("VAC_531", 5, 4, 7);
        Check(Cards.FromId("VAC_531").IsRace(Race.MURLOC) && Cards.FromId("VAC_531")[GameTag.TRIGGER_VISUAL] == 1, "VAC_531 prints Murloc trigger");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "VAC_531");
        var bayfin = p.BoardZone.Single(m => m.Card.Id == "VAC_531");
        Check(bayfin.AttackDamage == 4 && bayfin.Health == 7 && bayfin.IsRace(Race.MURLOC), "Bayfin Bodybuilder enters as a 4/7 Murloc");
        Core2026Proof.Play(g, p, "VAC_412"); // Battlecry summons VAC_412t Delicious Worm for the opponent during our turn
        Check(o.BoardZone.Count == 0 && o.GraveyardZone.Any(c => c.Card.Id == "VAC_412t"),
            "the Worm summoned for the opponent during our turn is Silenced and destroyed");
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_412"), "the friendly Catch of the Day is untouched");
        Core2026Proof.Play(g, p, "CS2_182");
        Check(p.BoardZone.Any(m => m.Card.Id == "CS2_182" && !m.IsSilenced), "a minion summoned for ourselves is untouched");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == o, "fixture: opponent's turn");
        Core2026Proof.Play(g, o, "CS2_120");
        var croc = o.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_120");
        Check(croc != null && !croc.IsSilenced, "during the opponent's own turn Bayfin Bodybuilder does not trigger");
    }

    // [VAC_532] 2-mana 1/4 Neutral Pirate: After an adjacent minion attacks, deal 1 damage to a random enemy.
    private static void CoconutCannoneer()
    {
        CheckIdentity("VAC_532", 2, 1, 4);
        Check(Cards.FromId("VAC_532").IsRace(Race.PIRATE) && Cards.FromId("VAC_532")[GameTag.TRIGGER_VISUAL] == 1, "VAC_532 prints Pirate trigger");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "VAC_532");
        var cannon = p.BoardZone.Single(m => m.Card.Id == "VAC_532");
        var adjacent = Core2026Proof.Summon(p, "CS2_182");
        var far = Core2026Proof.Summon(p, "CS2_120");
        Check(cannon.ZonePosition == 0 && adjacent.ZonePosition == 1 && far.ZonePosition == 2,
            "fixture: Coconut Cannoneer is adjacent only to the Yeti");
        Core2026Proof.Attack(g, adjacent, o.Hero);
        Check(o.Hero.Damage == 5 && p.Hero.Damage == 0,
            "after the adjacent Yeti attacks for 4, Coconut Cannoneer deals 1 damage to the enemy hero (only enemy)");
        Core2026Proof.Attack(g, far, o.Hero);
        Check(o.Hero.Damage == 7, "a non-adjacent attacker does not trigger Coconut Cannoneer");
    }

    // [VAC_339] 9-mana 6/9 Warrior Elemental with Taunt: At the end of your turn, summon an Elemental with stats equal
    // to this minion's.
    private static void Muensterosity()
    {
        CheckIdentity("VAC_339", 9, 6, 9);
        Check(Cards.FromId("VAC_339").IsRace(Race.ELEMENTAL) && Cards.FromId("VAC_339")[GameTag.TAUNT] == 1 &&
            Cards.FromId("VAC_339")[GameTag.TRIGGER_VISUAL] == 1, "VAC_339 prints Taunt Elemental trigger");
        var token = Cards.FromId("VAC_339t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 1 && token.ATK == 1 &&
            token.Health == 1 && token.Class == CardClass.WARRIOR && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.IsRace(Race.ELEMENTAL), "VAC_339t is the registered 1/1 Cheese Elemental token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_339");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_339");
        Check(body.AttackDamage == 6 && body.Health == 9 && body.HasTaunt, "Muensterosity enters as a 6/9 Taunt Elemental");
        Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_915e"), p.Hero, body);
        Check(body.AttackDamage == 10 && body.Health == 13, "fixture: Muensterosity is buffed to 10/13");
        Core2026Proof.End(g);
        var cheese = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_339t");
        Check(cheese != null && p.BoardZone.Count == 2, "at the end of the turn Muensterosity summons one Cheese Elemental");
        Check(cheese.AttackDamage == 10 && cheese.Health == 13 && cheese.IsRace(Race.ELEMENTAL),
            "the summoned Elemental has stats equal to Muensterosity's current stats (10/13)");
    }

    // [VAC_340] 6-mana 3/3 Warrior Legendary with Taunt: At the end of your turn, eat a minion in the enemy's deck
    // to gain +2/+2.
    private static void HammTheHungry()
    {
        CheckIdentity("VAC_340", 6, 3, 3);
        Check(Cards.FromId("VAC_340")[GameTag.TAUNT] == 1 && Cards.FromId("VAC_340")[GameTag.TRIGGER_VISUAL] == 1, "VAC_340 prints Taunt trigger");
        Check(Cards.FromId("VAC_340e")?.Implemented == true && Cards.FromId("VAC_340e").Name == "Stuffed", "VAC_340e Stuffed enchantment is registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        SetDeck(o, "CS2_029", "CS2_182", "CS2_186", "CS2_120"); // one spell + three minions
        Core2026Proof.Play(g, p, "VAC_340");
        var hamm = p.BoardZone.Single(m => m.Card.Id == "VAC_340");
        Check(hamm.AttackDamage == 3 && hamm.Health == 3 && hamm.HasTaunt, "Hamm enters as a 3/3 Taunt");
        Core2026Proof.End(g);
        g.DeathProcessingAndAuraUpdate();
        int inEnemyHandOrDeck = o.DeckZone.Count + o.HandZone.Count;
        int enemyMinionsLeft = o.DeckZone.OfType<Minion>().Count() + o.HandZone.OfType<Minion>().Count();
        bool spellStillThere = o.DeckZone.Any(c => c.Card.Id == "CS2_029") || o.HandZone.Any(c => c.Card.Id == "CS2_029");
        Check(inEnemyHandOrDeck == 3 && enemyMinionsLeft == 2 && spellStillThere,
            "Hamm eats one of the three minions in the enemy deck; the spell stays (deck+hand total 3 after the turn draw)");
        Check(hamm.AttackDamage == 5 && hamm.Health == 5 && hamm.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_340e") == true,
            "Hamm gains +2/+2 from VAC_340e Stuffed (5/5)");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var o2 = q.Opponent;
        SetDeck(o2, "CS2_029", "VAC_414"); // only spells in the enemy deck
        Core2026Proof.Play(g2, q, "VAC_340");
        var hamm2 = q.BoardZone.Single(m => m.Card.Id == "VAC_340");
        Core2026Proof.End(g2);
        g2.DeathProcessingAndAuraUpdate();
        Check(o2.DeckZone.Count + o2.HandZone.Count == 2 && hamm2.AttackDamage == 3 && hamm2.Health == 3,
            "with no minion in the enemy deck Hamm eats nothing and gains nothing");
    }

    // [VAC_341] 4-mana 3/4 Warrior Rare Beast: Battlecry: Destroy an enemy minion with Attack less than or equal to
    // this minion's.
    private static void UndercookedCalamari()
    {
        CheckIdentity("VAC_341", 4, 3, 4);
        Check(Cards.FromId("VAC_341").IsRace(Race.BEAST) && Cards.FromId("VAC_341")[GameTag.BATTLECRY] == 1, "VAC_341 prints Beast Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5, Attack 4 > 3
        Core2026Proof.Play(g, p, "VAC_341", yeti);
        Check(yeti.Zone == p.Opponent.BoardZone && yeti.Health == 5 && yeti.AttackDamage == 4,
            "a 4-Attack Yeti survives Undercooked Calamari (Attack 3 is not enough)");
        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var croc = Core2026Proof.Summon(q.Opponent, "CS2_120"); // 2/3, Attack 2 <= 3
        Core2026Proof.Play(g2, q, "VAC_341", croc);
        Check(croc.Zone == q.Opponent.GraveyardZone && q.Opponent.BoardZone.Count == 0,
            "a 2-Attack Croc is destroyed by the 3-Attack Calamari");
        Check(q.BoardZone.Any(m => m.Card.Id == "VAC_341" && m.AttackDamage == 3 && m.Health == 4), "Calamari remains as a 3/4 Beast");
    }

    // [VAC_446] 5-mana 0/5 Neutral Legendary: At the end of your turn, give all other friendly minions that didn't
    // attack +2/+2.
    private static void AfkKay()
    {
        CheckIdentity("VAC_446", 5, 0, 5);
        Check(Cards.FromId("VAC_446")[GameTag.TRIGGER_VISUAL] == 1, "VAC_446 prints trigger body");
        Check(Cards.FromId("VAC_446e")?.Implemented == true && Cards.FromId("VAC_446e").Name == "AFK", "VAC_446e AFK enchantment is registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_446");
        var afk = p.BoardZone.Single(m => m.Card.Id == "VAC_446");
        Check(afk.AttackDamage == 0 && afk.Health == 5, "A. F. Kay enters as a 0/5");
        var attacker = Core2026Proof.Summon(p, "CS2_182");
        var idle = Core2026Proof.Summon(p, "CS2_120");
        Core2026Proof.Attack(g, attacker, p.Opponent.Hero);
        Check(attacker.NumAttacksThisTurn == 1 && idle.NumAttacksThisTurn == 0, "fixture: the Yeti attacked, the Croc did not");
        Core2026Proof.End(g);
        Check(attacker.AttackDamage == 4 && attacker.Health == 5, "the friendly minion that attacked receives no buff");
        Check(idle.AttackDamage == 4 && idle.Health == 5 && idle.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_446e") == true,
            "the friendly minion that didn't attack gets +2/+2 from VAC_446e (Croc 2/3 -> 4/5)");
        Check(afk.AttackDamage == 0 && afk.Health == 5, "A. F. Kay does not buff itself");
    }

    // [VAC_942] 2-mana 1/1 Warlock Demon: Battlecry: Gain stats equal to the damage your hero has taken this turn.
    private static void FearlessFlamejuggler()
    {
        CheckIdentity("VAC_942", 2, 1, 1);
        Check(Cards.FromId("VAC_942").IsRace(Race.DEMON) && Cards.FromId("VAC_942")[GameTag.BATTLECRY] == 1, "VAC_942 prints Demon Battlecry");
        Check(Cards.FromId("VAC_942e")?.Implemented == true && Cards.FromId("VAC_942e").Name == "Hectic Plans", "VAC_942e Hectic Plans enchantment is registered");
        var plain = NewGame(CardClass.WARLOCK);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "VAC_942");
        var baseBody = a.BoardZone.Single(m => m.Card.Id == "VAC_942");
        Check(baseBody.AttackDamage == 1 && baseBody.Health == 1, "with no hero damage this turn Fearless Flamejuggler stays a 1/1");

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        DamageOwnHero(g, p, 2);
        Check(p.Hero.DamageTakenThisTurn == 2 && p.Hero.Damage == 2, "fixture: the hero took 2 damage this turn");
        Core2026Proof.Play(g, p, "VAC_942");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_942");
        Check(body.AttackDamage == 3 && body.Health == 3, "Fearless Flamejuggler gains +2/+2 for the 2 damage the hero took this turn");
        Check(body.AppliedEnchantments?.Count(e => e.Card.Id == "VAC_942e") == 2, "the stats come from two VAC_942e Hectic Plans attachments");
    }

    // [VAC_944] 2-mana Warlock Epic Shadow spell: Give a minion +3/+3 and "At the start of your turn, deal 3 damage
    // to your hero."
    private static void CursedSouvenir()
    {
        CheckIdentity("VAC_944", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_944")[GameTag.SPELL_SCHOOL] == 6, "VAC_944 is a Shadow spell");
        Check(Cards.FromId("VAC_944e")?.Implemented == true && Cards.FromId("VAC_944e").Name == "Cursed Souvenir", "VAC_944e enchantment is registered");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_944", yeti);
        Check(yeti.AttackDamage == 7 && yeti.Health == 8 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_944e") == true,
            "Cursed Souvenir gives the minion +3/+3 through VAC_944e");
        Check(p.Hero.Damage == 0, "no self damage when the spell is cast");
        Core2026Proof.End(g);
        Check(p.Hero.Damage == 0, "no self damage at the end of the caster's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p, "fixture: back to the caster's turn");
        Check(p.Hero.Damage == 3 && p.Opponent.Hero.Damage == 0,
            "at the start of the controller's turn Cursed Souvenir deals 3 damage to their hero only");
        Check(yeti.AttackDamage == 7 && yeti.Health == 8, "the minion keeps +3/+3");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.Hero.Damage == 6, "the cursed trigger repeats at the start of the next turn");
    }

    // [VAC_447] 6-mana 6/6 Neutral Epic Pirate: Has Charge if this didn't start in your deck.
    private static void DreadDeserter()
    {
        CheckIdentity("VAC_447", 6, 6, 6);
        Check(Cards.FromId("VAC_447").IsRace(Race.PIRATE), "VAC_447 prints Pirate");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_447");
        var generated = p.BoardZone.Single(m => m.Card.Id == "VAC_447");
        Check(generated[GameTag.CHARGE] == 1 && !generated.IsExhausted && generated.CanAttack,
            "a generated Dread Deserter has Charge and is ready to attack immediately");

        var g2 = NewGame(CardClass.ROGUE, Deck("VAC_447"));
        var q = g2.Player1;
        var native = Generic.Draw(q);
        Check(native != null && native.Card.Id == "VAC_447", "fixture: drew Dread Deserter from the starting deck");
        Core2026Proof.PlayEntity(g2, q, native);
        var body = q.BoardZone.Single(m => m.Card.Id == "VAC_447");
        Check(body[GameTag.CHARGE] == 0 && body.IsExhausted && !body.CanAttack,
            "a Dread Deserter that started in the deck has no Charge and is exhausted");
    }

    // [VAC_960] 3-mana 1/2 Hunter Common weapon: After your hero attacks, summon a 1-Cost minion from your deck.
    private static void TrustyFishingRod()
    {
        CheckIdentity("VAC_960", 3, 1, 2, CardType.WEAPON);
        Check(Cards.FromId("VAC_960")[GameTag.TRIGGER_VISUAL] == 1, "VAC_960 prints weapon trigger");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        SetDeck(p, "CS2_171", "CS2_186", "CS2_182"); // Stonetusk Boar (1), War Golem (7), Yeti (4)
        Core2026Proof.Play(g, p, "VAC_960");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "VAC_960" && weapon.AttackDamage == 1 && weapon.Durability == 2,
            "Trusty Fishing Rod equips as a 1/2 weapon");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "the hero attacks with Trusty Fishing Rod");
        Check(p.Opponent.Hero.Damage == 1 && weapon.Durability == 1, "the attack deals 1 damage and consumes one Durability");
        var boar = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_171");
        Check(boar != null && boar.AttackDamage == 1 && boar.Health == 1, "after the attack the 1-Cost Stonetusk Boar is summoned from the deck");
        Check(p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id != "CS2_171"),
            "only the 1-Cost minion leaves the deck; the 7- and 4-Cost cards stay");
    }

    // [VAC_432] 4-mana 3/5 Neutral Common Pirate: Battlecry: Discover a card from the newest expansion.
    private static void ResortValet()
    {
        CheckIdentity("VAC_432", 4, 3, 5);
        Check(Cards.FromId("VAC_432").IsRace(Race.PIRATE) && Cards.FromId("VAC_432")[GameTag.BATTLECRY] == 1, "VAC_432 prints Pirate Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_432");
        var valet = p.BoardZone.Single(m => m.Card.Id == "VAC_432");
        Check(valet.AttackDamage == 3 && valet.Health == 5 && valet.IsRace(Race.PIRATE), "Resort Valet enters as a 3/5 Pirate");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Resort Valet opens a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Resort Valet offers three distinct card identities");
        Check(offers.All(c => c.Collectible && c.Implemented && (int)c.Set == 1905 && c.Id != "VAC_432"),
            "every offer is an implemented collectible ISLAND_VACATION card other than Resort Valet");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Resort Valet Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card.Id == offers[0].Id,
            "the chosen expansion card moves into hand as a normal copy");
        Check(p.Choice == null, "the Discover choice closes after picking");
    }

    // [VAC_438] 2-mana 2/2 Neutral Rare Pirate: Battlecry: Discover a location from any class.
    private static void TravelAgent()
    {
        CheckIdentity("VAC_438", 2, 2, 2);
        Check(Cards.FromId("VAC_438").IsRace(Race.PIRATE) && Cards.FromId("VAC_438")[GameTag.BATTLECRY] == 1, "VAC_438 prints Pirate Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_438");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Travel Agent opens a three-option Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Travel Agent offers three distinct locations");
        Check(offers.All(c => c.Type == CardType.LOCATION && c.Collectible && c.Implemented && c.Id != "VAC_438"),
            "every offer is an implemented collectible location");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Travel Agent Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card.Type == CardType.LOCATION,
            "the chosen location enters hand");
        var classes = new HashSet<CardClass>();
        for (int seed = 1; seed <= 6; seed++)
        {
            var sample = NewGame(CardClass.WARRIOR, seed: seed);
            var sp = sample.Player1;
            Core2026Proof.Play(sample, sp, "VAC_438");
            Check(sp.Choice != null && sp.Choice.Choices.Count == 3, "Travel Agent offers three locations on seed " + seed);
            foreach (int id in sp.Choice.Choices) classes.Add(sample.IdEntityDic[id].Card.Class);
        }
        Check(classes.Count >= 2, "the location Discover pool spans multiple classes; got " + string.Join(",", classes));
    }

    // [VAC_430] 2-mana 4/1 Neutral Common Pirate: Battlecry: Discover a Pirate.
    private static void BloodsailRecruiter()
    {
        CheckIdentity("VAC_430", 2, 4, 1);
        Check(Cards.FromId("VAC_430").IsRace(Race.PIRATE) && Cards.FromId("VAC_430")[GameTag.BATTLECRY] == 1, "VAC_430 prints Pirate Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_430");
        var body = p.BoardZone.Single(m => m.Card.Id == "VAC_430");
        Check(body.AttackDamage == 4 && body.Health == 1 && body.IsRace(Race.PIRATE), "Bloodsail Recruiter enters as a 4/1 Pirate");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Bloodsail Recruiter opens a three-option Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Bloodsail Recruiter offers three distinct Pirates");
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.PIRATE) && c.Collectible && c.Implemented && c.Id != "VAC_430"),
            "every offer is an implemented collectible Pirate minion other than Bloodsail Recruiter");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Bloodsail Recruiter Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card.IsRace(Race.PIRATE),
            "the chosen Pirate enters hand");
        var classes = new HashSet<CardClass>();
        for (int seed = 1; seed <= 6; seed++)
        {
            var sample = NewGame(CardClass.WARRIOR, seed: seed);
            var sp = sample.Player1;
            Core2026Proof.Play(sample, sp, "VAC_430");
            foreach (int id in sp.Choice.Choices) classes.Add(sample.IdEntityDic[id].Card.Class);
        }
        Check(classes.Count >= 2, "the Pirate Discover pool spans multiple classes; got " + string.Join(",", classes));
    }

    // [VAC_517] 3-mana Druid Rare location (3 Durability): Discover a Taunt minion. After you gain Armor, reopen this.
    private static void HikingTrail()
    {
        CheckIdentity("VAC_517", 3, 0, 0, CardType.LOCATION);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var location = (BoardObject)Core2026Proof.Play(g, p, "VAC_517");
        Check(location.Card.Id == "VAC_517" && location.Durability == 3 && !location.IsExhausted,
            "Hiking Trail enters with 3 Durability and is ready");
        Check(g.Process(new ActivateLocationTask(p, location)), "first Hiking Trail activation accepted");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Hiking Trail opens a three-option Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Hiking Trail offers three distinct Taunt minions");
        Check(offers.All(c => c.Type == CardType.MINION && c[GameTag.TAUNT] == 1 && c.Collectible && c.Implemented),
            "every offer is an implemented collectible Taunt minion");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Hiking Trail Discover pick accepted");
        Check(p.HandZone.Any(c => c.Id == picked && c.Card[GameTag.TAUNT] == 1), "the chosen Taunt minion enters hand");
        Check(p.Choice == null && location.IsExhausted && location.Durability == 2,
            "after the Discover resolves the location is exhausted at 2 Durability");
        new ArmorTask(3).Process(g, p, p.Hero, p.Hero, new TaskStack());
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Armor == 3, "fixture: the hero gained 3 Armor");
        Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null),
            "after gaining Armor Hiking Trail reopens");
        Check(g.Process(new ActivateLocationTask(p, location)), "second Hiking Trail activation accepted");
        Check(p.Choice != null && p.Choice.Choices.Count == 3 && location.Durability == 1,
            "the reopened Hiking Trail offers another Discover at 1 Durability");
    }

    // [VAC_522] 3-mana Mage Common location (3 Durability): Discover a spell that costs (3) or less.
    // After you cast a spell, reopen this.
    private static void TidePools()
    {
        CheckIdentity("VAC_522", 3, 0, 0, CardType.LOCATION);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var location = (BoardObject)Core2026Proof.Play(g, p, "VAC_522");
        Check(location.Card.Id == "VAC_522" && location.Durability == 3 && !location.IsExhausted,
            "Tide Pools enters with 3 Durability and is ready");
        Check(g.Process(new ActivateLocationTask(p, location)), "first Tide Pools activation accepted");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Tide Pools opens a three-option Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Tide Pools offers three distinct cheap spells");
        Check(offers.All(c => c.Type == CardType.SPELL && c.Cost >= 0 && c.Cost <= 3 && c.Collectible && c.Implemented),
            "every offer is an implemented collectible spell costing (3) or less");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Tide Pools Discover pick accepted");
        Check(p.HandZone.Any(c => c.Id == picked && c.Card.Type == CardType.SPELL), "the chosen spell enters hand");
        Check(p.Choice == null && location.IsExhausted && location.Durability == 2,
            "after the Discover resolves the location is exhausted at 2 Durability");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.Hero.Damage == 6, "fixture: Fireball resolved for 6 damage");
        Check(!location.IsExhausted && location[GameTag.LOCATION_ACTION_COOLDOWN] == 0 && LocationRules.CanActivate(p, location, null),
            "after casting a spell Tide Pools reopens");
        Check(g.Process(new ActivateLocationTask(p, location)), "second Tide Pools activation accepted");
        Check(p.Choice != null && p.Choice.Choices.Count == 3 && location.Durability == 1,
            "the reopened Tide Pools offers another Discover at 1 Durability");
    }

    // [VAC_409] 2-mana Hunter Rare location (3 Durability): Your next Battlecry minion costs (1) less.
    // After you play a Battlecry minion, reopen this.
    private static void ParrotSanctuary()
    {
        CheckIdentity("VAC_409", 2, 0, 0, CardType.LOCATION);
        Check(Cards.FromId("VAC_409e")?.Implemented == true && Cards.FromId("VAC_409e").Name == "Parroting", "VAC_409e Parroting enchantment is registered");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_409");
        var location = p.BoardZone.GetLocations().Single();
        var battlecry = (Minion)Core2026Proof.Add(p, "VAC_947"); // 4-Cost Battlecry minion held in hand
        Check(location.Durability == 3 && !location.IsExhausted, "Parrot Sanctuary enters with 3 Durability and is ready");
        Check(battlecry.Cost == 4, "no discount before the activation");
        Check(g.Process(new ActivateLocationTask(p, location)), "first Parrot Sanctuary activation accepted");
        g.DeathProcessingAndAuraUpdate();
        Check(battlecry.Cost == 3, "after activation the next Battlecry minion in hand costs (1) less (4 -> 3)");
        Check(location.IsExhausted && location.Durability == 2, "the location is exhausted at 2 Durability");
        var plain = (Minion)Core2026Proof.Add(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(plain.Cost == 4, "a non-Battlecry minion in hand keeps its printed Cost");
        Core2026Proof.Play(g, p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(location.IsExhausted && battlecry.Cost == 3,
            "playing a non-Battlecry minion neither consumes the discount nor reopens the location");
        Core2026Proof.PlayEntity(g, p, battlecry);
        Check(p.UsedMana == 3, "the discounted Battlecry minion is played for 3 Mana");
        g.DeathProcessingAndAuraUpdate();
        Check(!location.IsExhausted && LocationRules.CanActivate(p, location, null),
            "after playing a Battlecry minion Parrot Sanctuary reopens");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_409e") != true, "VAC_409e Parroting is removed after the Battlecry minion is played");
        var nextBattlecry = (Minion)Core2026Proof.Add(p, "VAC_947");
        g.DeathProcessingAndAuraUpdate();
        Check(nextBattlecry.Cost == 4, "the discount is consumed; the next Battlecry minion in hand costs its printed 4");
    }

    // [VAC_952] 4-mana Warlock Rare Fel spell: Deal $4 damage to a minion. If it dies, your next Deathrattle minion
    // costs (3) less.
    private static void FelfireBonfire()
    {
        CheckIdentity("VAC_952", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_952")[GameTag.SPELL_SCHOOL] == 7, "VAC_952 is a Fel spell");
        Check(Cards.FromId("VAC_952e")?.Implemented == true && Cards.FromId("VAC_952e").Name == "Ample Offering", "VAC_952e Ample Offering enchantment is registered");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var rager = Core2026Proof.Summon(p.Opponent, "CS2_118"); // 5/1 Magma Rager
        Core2026Proof.Play(g, p, "VAC_952", rager);
        Check(rager.Zone == p.Opponent.GraveyardZone && p.Opponent.BoardZone.Count == 0, "Felfire Bonfire's 4 damage kills the 5/1 Magma Rager");
        var deathrattle = (Minion)Core2026Proof.Add(p, "VAC_413"); // 5-Cost Deathrattle minion
        var plain = (Minion)Core2026Proof.Add(p, "CS2_182");       // 4-Cost minion without Deathrattle
        g.DeathProcessingAndAuraUpdate();
        Check(deathrattle.Cost == 2, "the next Deathrattle minion in hand costs (3) less (Ranger Gilly 5 -> 2)");
        Check(plain.Cost == 4, "a non-Deathrattle minion keeps its printed Cost");
        Core2026Proof.PlayEntity(g, p, deathrattle);
        Check(p.UsedMana == 2, "Ranger Gilly is played for its discounted Cost of 2");
        g.DeathProcessingAndAuraUpdate();
        Check(plain.Cost == 4, "a non-Deathrattle minion keeps its printed Cost");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_952e") != true, "VAC_952e is removed once the discounted Deathrattle minion is played");
        var late = (Minion)Core2026Proof.Add(p, "VAC_413");
        g.DeathProcessingAndAuraUpdate();
        Check(late.Cost == 5, "a later Deathrattle minion is no longer discounted");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var yeti = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5 survives 4 damage at 1 Health
        Core2026Proof.Play(g2, q, "VAC_952", yeti);
        Check(yeti.Zone == q.Opponent.BoardZone && yeti.Health == 1 && yeti.Damage == 4, "a 4/5 target survives the 4 damage at 1 Health");
        var dr2 = (Minion)Core2026Proof.Add(q, "VAC_413");
        g2.DeathProcessingAndAuraUpdate();
        Check(dr2.Cost == 5, "if the target survives, no Deathrattle discount is granted");
    }

    // [VAC_427] 2-mana Death Knight Common Frost spell: Deal $3 damage. Spend 3 Corpses to return this to your
    // hand at the end of your turn.
    private static void Corpsicle()
    {
        CheckIdentity("VAC_427", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_427")[GameTag.SPELL_SCHOOL] == 3, "VAC_427 is a Frost spell");
        Check(Cards.FromId("VAC_427e")?.Implemented == true && Cards.FromId("VAC_427e").Name == "Corpsicle", "VAC_427e Corpsicle enchantment is registered");
        var g = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var p = g.Player1;
        CorpseRules.Gain(p, 3);
        Check(CorpseRules.Available(p) == 3, "fixture: 3 Corpses available");
        Core2026Proof.Play(g, p, "VAC_427", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3 && p.Hero.Damage == 0, "Corpsicle deals 3 damage to the chosen enemy hero");
        Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3, "3 Corpses are spent at resolution");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_427e") == true, "Corpsicle schedules its return with VAC_427e");
        Check(p.HandZone.Count == 0, "the spell itself is in the graveyard, not yet returned");
        Core2026Proof.End(g);
        var returned = p.HandZone.Where(c => c.Card.Id == "VAC_427").ToArray();
        Check(returned.Length == 1 && returned[0].Card.Type == CardType.SPELL && returned[0].Cost == 2,
            "at the end of the turn one Corpsicle is returned to hand at its printed Cost of 2");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.HandZone.Count(c => c.Card.Id == "VAC_427") == 1,
            "the one-shot return fires once: the returned Corpsicle does not schedule another copy by itself");

        var g2 = NewGame(CardClass.DEATHKNIGHT, corpses: true);
        var q = g2.Player1;
        CorpseRules.Gain(q, 2);
        Core2026Proof.Play(g2, q, "VAC_427", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 3 && CorpseRules.Available(q) == 2, "with only 2 Corpses none are spent but the 3 damage still happens");
        Check(q.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_427e") != true, "no delayed return is scheduled with fewer than 3 Corpses");
        Core2026Proof.End(g2);
        Check(q.HandZone.Count(c => c.Card.Id == "VAC_427") == 0, "no Corpsicle is returned at the end of the turn");
    }

    // [VAC_441] 6-mana 6/7 Neutral Rare: After you draw a card, 50% chance to draw another.
    private static void PackageDealer()
    {
        CheckIdentity("VAC_441", 6, 6, 7);
        Check(Cards.FromId("VAC_441")[GameTag.TRIGGER_VISUAL] == 1, "VAC_441 prints trigger body");
        var handCounts = new List<int>();
        for (int seed = 1; seed <= 16; seed++)
        {
            var g = NewGame(CardClass.WARRIOR, seed: seed);
            var p = g.Player1;
            SetDeck(p, Enumerable.Repeat("CS2_182", 12).ToArray());
            Core2026Proof.Play(g, p, "VAC_441");
            Check(p.DeckZone.Count == 12 && p.HandZone.Count == 0, "fixture: Package Dealer on board, empty hand, 12-card deck");
            var first = Generic.Draw(p);
            Check(first != null && first.Card.Id == "CS2_182", "fixture: one normal draw happens");
            int hand = p.HandZone.Count, deck = p.DeckZone.Count;
            Check(hand >= 1 && hand <= 12 && deck == 12 - hand,
                "each 50% extra draw comes from the deck; hand+deck conserved (seed " + seed + ", hand=" + hand + ", deck=" + deck + ")");
            Check(p.Opponent.HandZone.Count == 0 && p.Opponent.DeckZone.Count > 0, "the opponent's hand is not touched by our draws");
            handCounts.Add(hand);
        }
        Check(handCounts.Any(c => c == 1), "some seeds roll a failed 50% and draw only the original card: " + string.Join(",", handCounts));
        Check(handCounts.Any(c => c >= 2), "some seeds roll a successful 50% and chain extra draws: " + string.Join(",", handCounts));
        Check(handCounts.Sum() >= handCounts.Count + 2, "across 16 seeds the extra draws are a meaningful fraction: " + string.Join(",", handCounts));
    }

    // [VAC_335] 1-mana Rogue Common spell: Get two random 1-Cost spells from other classes.
    private static void PettyTheft()
    {
        CheckIdentity("VAC_335", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_335");
        var got = p.HandZone.ToArray();
        Check(got.Length == 2, "Petty Theft adds two cards to hand");
        Check(got.All(c => c.Card.Type == CardType.SPELL && c.Card.Cost == 1), "both gained cards are 1-Cost spells");
        Check(got.All(c => c.Card.Class != CardClass.ROGUE && c.Card.Class != CardClass.NEUTRAL && c.Card.Class != CardClass.INVALID),
            "both spells come from other classes (not Rogue or Neutral)");
        Check(got.All(c => c.Card.Implemented && c.Card.Collectible), "both generated spells are implemented collectible cards");
    }

    // [VAC_308] 2-mana Shaman Rare spell: Get two random spells from spell schools you haven't cast this game.
    private static void SirenSong()
    {
        CheckIdentity("VAC_308", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fire (2)
        Core2026Proof.Play(g, p, "CS2_023");                   // Arcane (1)
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "VAC_308");
        var got = p.HandZone.Skip(handBefore).ToArray();
        Check(p.HandZone.Count == handBefore + 2 && got.Length == 2, "Siren Song adds two cards to hand");
        Check(got.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] != 0),
            "both gained cards are spells with a spell school");
        Check(got.All(c => c.Card[GameTag.SPELL_SCHOOL] != 1 && c.Card[GameTag.SPELL_SCHOOL] != 2),
            "neither gained spell belongs to Arcane (1) or Fire (2), the schools cast earlier this game");
        Check(got.All(c => c.Card.Implemented && c.Card.Collectible), "both generated spells are implemented collectible cards");
    }

    // [WORK_012] 7-mana Mage Common spell: Fill your board with random Naga.
    private static void HuddleUp()
    {
        CheckIdentity("WORK_012", 7, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_012");
        Check(p.BoardZone.Count == 7, "Huddle Up fills the board with seven minions");
        Check(p.BoardZone.All(m => m.Card.Type == CardType.MINION && m.Card.IsRace(Race.NAGA)), "every summoned minion is a Naga");
        Check(p.BoardZone.All(m => m.Card.Implemented && m.Controller == p), "every summoned Naga is an implemented friendly minion");
    }

    // [VAC_329] 3-mana Shaman Epic Nature spell: Get a random Naga and a random spell. They cost (2) less.
    private static void NaturalTalent()
    {
        CheckIdentity("VAC_329", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_329")[GameTag.SPELL_SCHOOL] == 4, "VAC_329 is a Nature spell");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_329");
        var got = p.HandZone.ToArray();
        Check(got.Length == 2, "Natural Talent adds two cards to hand");
        var naga = got.SingleOrDefault(c => c.Card.Type == CardType.MINION);
        var spell = got.SingleOrDefault(c => c.Card.Type == CardType.SPELL);
        Check(naga != null && naga.Card.IsRace(Race.NAGA), "one gained card is a Naga minion");
        Check(spell != null, "the other gained card is a spell");
        Check(naga.Card.Cost - naga.Cost == Math.Min(2, naga.Card.Cost) && spell.Card.Cost - spell.Cost == Math.Min(2, spell.Card.Cost),
            "both gained cards cost exactly (2) less (floored at 0): Naga " + naga.Card.Cost + "->" + naga.Cost +
            ", spell " + spell.Card.Cost + "->" + spell.Cost);
        Check(naga.Card.Implemented && spell.Card.Implemented, "both generated cards are implemented");
    }

    // [WORK_014] 2-mana Demon Hunter Rare Fel spell with Lifesteal: Deal $4 damage to a minion.
    // Put a random Demon that costs (5) or more on top of your deck.
    private static void DemonicDeal()
    {
        CheckIdentity("WORK_014", 2, 0, 0, CardType.SPELL);
        var card = Cards.FromId("WORK_014");
        Check(card[GameTag.LIFESTEAL] == 1 && card[GameTag.SPELL_SCHOOL] == 7, "WORK_014 is a Lifesteal Fel spell");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_120");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "WORK_014", yeti);
        Check(yeti.Health == 1 && yeti.Damage == 4, "Demonic Deal deals 4 damage to the chosen minion");
        Check(p.Hero.Damage == 1 && p.Hero.Health == 29, "Lifesteal heals the caster's hero for the 4 damage dealt");
        Check(p.DeckZone.Count == 3 && p.DeckZone[0].Card.Id == "CS2_182" && p.DeckZone[1].Card.Id == "CS2_120",
            "a Demon is put on top while the existing two deck cards stay below it");
        var top = p.DeckZone[p.DeckZone.Count - 1];
        Check(top.Card.Type == CardType.MINION && top.Card.IsRace(Race.DEMON) && top.Card.Cost >= 5 && top.Card.Implemented,
            "the top card is an implemented Demon costing (5) or more");
        var drawn = Generic.Draw(p);
        Check(ReferenceEquals(drawn, top) && drawn.Card.IsRace(Race.DEMON), "the next draw is the Demon put on top");
    }

    // [WORK_021] 3-mana Warrior Rare spell: Give a random minion in your hand +4/+4.
    // If it's the only one there, reduce its Cost by (2).
    private static void ReservedSpot()
    {
        CheckIdentity("WORK_021", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_021e")?.Implemented == true && Cards.FromId("WORK_021e").Name == "Reserved", "WORK_021e Reserved enchantment is registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        var spell = Core2026Proof.Add(p, "CS2_029");
        Core2026Proof.Play(g, p, "WORK_021");
        Check(yeti.AttackDamage == 8 && yeti.Health == 9 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_021e") == true,
            "Reserved Spot gives the only minion in hand +4/+4 (Yeti 4/5 -> 8/9) through WORK_021e");
        Check(yeti.Cost == 2, "because it was the only minion in hand its Cost is reduced by (2) (4 -> 2)");
        Check(spell.Cost == 4 && spell.AppliedEnchantments == null, "the spell in hand is untouched");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var a = (Minion)Core2026Proof.Add(q, "CS2_182");
        var b = (Minion)Core2026Proof.Add(q, "CS2_120");
        Core2026Proof.Play(g2, q, "WORK_021");
        Check(a.AttackDamage + b.AttackDamage == 10 && a.Health + b.Health == 12,
            "with two minions in hand exactly one random minion gets +4/+4 (total stats 6/8 -> 10/12)");
        Check((a.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_021e") == true) ^
            (b.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_021e") == true),
            "exactly one of the two hand minions carries WORK_021e");
        Check(a.Cost == 4 && b.Cost == 2, "with two minions in hand neither Cost is reduced");
    }

    // [WORK_063] 6-mana 4/5 Mage Legendary: Battlecry: Swap the Costs of the lowest and highest Cost spells in your hand.
    private static void PortalmancerSkyla()
    {
        CheckIdentity("WORK_063", 6, 4, 5);
        Check(Cards.FromId("WORK_063")[GameTag.BATTLECRY] == 1, "WORK_063 prints Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var fire = (Spell)Core2026Proof.Add(p, "CS2_029");  // 4-Cost Fireball
        var frost = (Spell)Core2026Proof.Add(p, "VAC_305"); // 5-Cost Frosty Decor
        var hot = (Spell)Core2026Proof.Add(p, "VAC_414");   // 3-Cost Hot Coals
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "WORK_063");
        Check(hot.Cost == 5 && frost.Cost == 3, "the lowest (Hot Coals 3) and highest (Frosty Decor 5) spell Costs are swapped");
        Check(fire.Cost == 4 && yeti.Cost == 4, "the middle spell and the minion keep their Costs");
        Check(p.BoardZone.Any(m => m.Card.Id == "WORK_063" && m.AttackDamage == 4 && m.Health == 5),
            "Portalmancer Skyla enters as a 4/5");
    }

    // [WORK_024] 2-mana Druid Rare Nature spell: Get two 3/3 Bears with Taunt. Each turn they are in your hand, they
    // gain +1/+1.
    private static void HandleWithBear()
    {
        CheckIdentity("WORK_024", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_024")[GameTag.SPELL_SCHOOL] == 4, "WORK_024 is a Nature spell");
        var token = Cards.FromId("WORK_024t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 3 && token.ATK == 3 &&
            token.Health == 3 && token.Class == CardClass.DRUID && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.IsRace(Race.BEAST) && token[GameTag.TAUNT] == 1, "WORK_024t is the registered 3/3 Taunt Beast Careful Bear token");
        Check(Cards.FromId("WORK_024te")?.Implemented == true && Cards.FromId("WORK_024te").Name == "Careful", "WORK_024te Careful enchantment is registered");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_024");
        var bears = p.HandZone.Where(c => c.Card.Id == "WORK_024t").Cast<Minion>().ToArray();
        Check(bears.Length == 2, "Handle with Bear adds two Careful Bears to hand");
        Check(bears.All(b => b.AttackDamage == 3 && b.Health == 3 && b.Card[GameTag.TAUNT] == 1 && b.IsRace(Race.BEAST)),
            "each Careful Bear is a 3/3 Taunt Beast");
        Core2026Proof.End(g); // end of controller's turn
        Core2026Proof.End(g); // start of controller's next turn
        Check(bears.All(b => b.AttackDamage == 4 && b.Health == 4), "at the start of the next turn both Bears in hand gain +1/+1 (3/3 -> 4/4)");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(bears.All(b => b.AttackDamage == 5 && b.Health == 5), "at the start of the following turn both Bears gain another +1/+1 (4/4 -> 5/5)");
        Check(bears.All(b => b.AppliedEnchantments?.Count(e => e.Card.Id == "WORK_024te") == 2),
            "each Bear carries two WORK_024te Careful enchantments");
    }

    // [VAC_526] 4-mana Warrior Rare Fire spell: Deal $7 damage to a minion. Give a random minion in your hand stats
    // equal to the excess damage.
    private static void Char()
    {
        CheckIdentity("VAC_526", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_526")[GameTag.SPELL_SCHOOL] == 2, "VAC_526 is a Fire spell");
        Check(Cards.FromId("VAC_526e")?.Implemented == true && Cards.FromId("VAC_526e").Name == "Toasty", "VAC_526e Toasty enchantment is registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5, 5 Health -> 2 excess
        var golem = (Minion)Core2026Proof.Add(p, "CS2_186");     // 7/7 in hand
        Core2026Proof.Play(g, p, "VAC_526", yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone, "Char's 7 damage kills the 4/5 Yeti");
        Check(golem.AttackDamage == 9 && golem.Health == 9 && golem.AppliedEnchantments?.Count(e => e.Card.Id == "VAC_526e") == 2,
            "the 2 excess damage gives the hand minion +2/+2 (War Golem 7/7 -> 9/9) through two VAC_526e");

        var exact = NewGame(CardClass.WARRIOR);
        var q = exact.Player1;
        var big = Core2026Proof.Summon(q.Opponent, "CS2_186"); // 7/7, exactly lethal
        var croc = (Minion)Core2026Proof.Add(q, "CS2_120");
        Core2026Proof.Play(exact, q, "VAC_526", big);
        Check(big.Zone == q.Opponent.GraveyardZone, "the 7/7 dies to exactly 7 damage");
        Check(croc.AttackDamage == 2 && croc.Health == 3 && croc.AppliedEnchantments == null,
            "exactly lethal damage leaves no excess: the hand minion is unchanged");
    }

    // [VAC_533] 3-mana Warrior Epic spell: Summon a 0/4 Entrée for your opponent. When it dies, summon a minion from
    // your deck.
    private static void FoodFight()
    {
        CheckIdentity("VAC_533", 3, 0, 0, CardType.SPELL);
        var token = Cards.FromId("VAC_533t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 3 && token.ATK == 0 &&
            token.Health == 4 && token.Class == CardClass.WARRIOR && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.Deathrattle, "VAC_533t is the registered 0/4 Deathrattle Entrée token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        SetDeck(p, "CS2_186", "CS2_182", "CS2_120");
        Core2026Proof.Play(g, p, "VAC_533");
        var entree = p.Opponent.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_533t");
        Check(entree != null && entree.Controller == p.Opponent && entree.AttackDamage == 0 && entree.Health == 4,
            "Food Fight summons a 0/4 Entrée for the opponent");
        Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 1, "the caster gets no minion");
        Core2026Proof.Kill(g, entree);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 1 && p.DeckZone.Count == 2, "when the Entrée dies the caster summons one minion from their deck");
        var summoned = p.BoardZone[0];
        Check(summoned.Controller == p && summoned.Card.Type == CardType.MINION &&
            (summoned.Card.Id == "CS2_186" || summoned.Card.Id == "CS2_182" || summoned.Card.Id == "CS2_120"),
            "the summoned minion is one of the three minions that were in the caster's deck");
        Check(p.Opponent.BoardZone.Count == 0 && entree.Zone == p.Opponent.GraveyardZone,
            "the Entrée is gone from the opponent's board after dying");
    }

    // [VAC_924] 6-mana 6/4 Neutral Common Pirate: Battlecry: If you control another Pirate, equip a random weapon from
    // your deck.
    private static void WeaponsAttendant()
    {
        CheckIdentity("VAC_924", 6, 6, 4);
        Check(Cards.FromId("VAC_924").IsRace(Race.PIRATE) && Cards.FromId("VAC_924")[GameTag.BATTLECRY] == 1, "VAC_924 prints Pirate Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p, "VAC_926t"); // another friendly Pirate (1/1 Charge Pirate token)
        SetDeck(p, "CS2_186", "CS2_112", "CS2_106", "CS2_182"); // minion, two weapons, minion
        Core2026Proof.Play(g, p, "VAC_924");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && (weapon.Card.Id == "CS2_112" || weapon.Card.Id == "CS2_106") && weapon.Controller == p,
            "with another friendly Pirate Weapons Attendant equips a random weapon from the deck");
        Check(p.DeckZone.Count == 3 && p.DeckZone.OfType<Weapon>().Count() == 1,
            "one of the two deck weapons was removed; the other weapon and the two minions stay");
        Check(weapon.Card.Id == "CS2_112" ? weapon.AttackDamage == 5 : weapon.AttackDamage == 3, "the equipped weapon keeps its printed Attack");
        Check(weapon.Durability == 2, "the equipped weapon keeps its printed 2 Durability");

        var bare = NewGame(CardClass.WARRIOR);
        var q = bare.Player1;
        SetDeck(q, "CS2_112", "CS2_106");
        Core2026Proof.Play(bare, q, "VAC_924");
        Check(q.Hero.Weapon == null && q.DeckZone.Count == 2,
            "without another friendly Pirate no weapon is equipped and the deck is unchanged");
    }

    // [VAC_421] 7-mana 5/8 Neutral Common Beast: Battlecry: Summon an 8/8 Beast for your opponent.
    // It attacks all of their minions.
    private static void SnoozinZookeeper()
    {
        CheckIdentity("VAC_421", 7, 5, 8);
        Check(Cards.FromId("VAC_421")[GameTag.BATTLECRY] == 1, "VAC_421 prints Battlecry");
        var token = Cards.FromId("VAC_421t");
        Check(token != null && token.Implemented && token.Type == CardType.MINION && token.Cost == 8 && token.ATK == 8 &&
            token.Health == 8 && token.Class == CardClass.NEUTRAL && token.Rarity == Rarity.INVALID && !token.Collectible &&
            token.IsRace(Race.BEAST), "VAC_421t is the registered 8/8 Rampaging Beast token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var crocA = Core2026Proof.Summon(o, "CS2_120"); // 2/3
        var crocB = Core2026Proof.Summon(o, "CS2_120"); // 2/3
        Core2026Proof.Play(g, p, "VAC_421");
        var beast = o.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_421t");
        Check(beast != null && beast.Controller == o && beast.Card.Id == "VAC_421t" && beast.AttackDamage == 8,
            "Snoozin' Zookeeper summons the 8-Attack Rampaging Beast for the opponent");
        Check(crocA.Zone == o.GraveyardZone && crocB.Zone == o.GraveyardZone,
            "the Beast attacks and kills both of the opponent's other minions (2/3 Crocs)");
        Check(o.BoardZone.Count == 1 && ReferenceEquals(o.BoardZone[0], beast) && beast.Health == 4 && beast.Damage == 4,
            "the Beast survives with 4 Health after taking 2 + 2 retaliation");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "VAC_421" && p.Hero.Damage == 0 && o.Hero.Damage == 0,
            "the caster's board and both heroes are untouched");

        var empty = NewGame(CardClass.WARRIOR);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "VAC_421");
        var beast2 = q.Opponent.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_421t");
        Check(beast2 != null && beast2.Health == 8 && beast2.Damage == 0 && q.Opponent.BoardZone.Count == 1 && q.Hero.Damage == 0,
            "with no other enemy minions the Beast attacks nothing and stays 8/8");
    }

    // [WORK_041] 2-mana 2/3 Neutral Common: Deathrattle: Your next location costs (2) less.
    private static void BusyPeon()
    {
        CheckIdentity("WORK_041", 2, 2, 3);
        Check(Cards.FromId("WORK_041").Deathrattle, "WORK_041 prints Deathrattle");
        Check(Cards.FromId("WORK_041e")?.Implemented == true && Cards.FromId("WORK_041e").Name == "Zug Zug", "WORK_041e Zug Zug enchantment is registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_041");
        var peon = p.BoardZone.Single(m => m.Card.Id == "WORK_041");
        Core2026Proof.Kill(g, peon);
        g.DeathProcessingAndAuraUpdate();
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_041e") == true, "Busy Peon's Deathrattle attaches WORK_041e Zug Zug");
        var locA = Core2026Proof.Add(p, "ETC_449"); // 1-Cost location
        var locB = Core2026Proof.Add(p, "VAC_929"); // 4-Cost location
        g.DeathProcessingAndAuraUpdate();
        Check(locA.Cost == 0 && locB.Cost == 2, "while active the (2) discount shows on both hand locations (1 -> 0, 4 -> 2)");
        Core2026Proof.PlayEntity(g, p, locA);
        g.DeathProcessingAndAuraUpdate();
        Check(p.UsedMana == 0 && p.BoardZone.GetLocations().Any(l => l.Card.Id == "ETC_449"), "the next location is played at the discounted Cost of 0");
        Check(locB.Cost == 4, "after one location is played the discount is consumed: the next location costs its printed 4");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_041e") != true, "WORK_041e is removed after the first location is played");
    }

    // [VAC_324] 4-mana Shaman Common spell: Transform a minion into a random one that costs (1) more, then summon a
    // copy of it.
    private static void MatchingOutfits()
    {
        CheckIdentity("VAC_324", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4-Cost 4/5
        Core2026Proof.Play(g, p, "VAC_324", yeti);
        var bodies = p.BoardZone.ToArray();
        Check(bodies.Length == 2, "Matching Outfits transforms the target and summons a copy: two bodies on board");
        Check(bodies.All(m => m.Card.Cost == 5 && m.Card.Type == CardType.MINION && m.Card.Implemented),
            "the transformed minion and its copy both cost (5) and are implemented minions");
        Check(bodies[0].Card.Id == bodies[1].Card.Id, "the copy has the same card identity as the transformed minion");
        Check(bodies.All(m => m.Controller == p), "both bodies belong to the spell's controller");
        Check(yeti.Zone != p.BoardZone && bodies.All(m => !ReferenceEquals(m, yeti)) && bodies.All(m => m.Card.Id != "CS2_182"),
            "the original 4-Cost Yeti was replaced by a 5-Cost minion");
        Check(bodies.All(m => m.Zone == p.BoardZone && !m.IsDead), "both the transformed minion and its copy are in play");
    }

    // [VAC_450] 3-mana 2/2 Shaman Legendary Murloc: After a friendly minion dies, summon a random minion that costs
    // (1) more.
    private static void CarefreeCookie()
    {
        CheckIdentity("VAC_450", 3, 2, 2);
        Check(Cards.FromId("VAC_450").IsRace(Race.MURLOC) && Cards.FromId("VAC_450")[GameTag.TRIGGER_VISUAL] == 1, "VAC_450 prints Murloc trigger");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_450");
        var cookie = p.BoardZone.Single(m => m.Card.Id == "VAC_450");
        var croc = Core2026Proof.Summon(p, "CS2_120"); // 2-Cost minion
        Core2026Proof.Kill(g, croc);
        g.DeathProcessingAndAuraUpdate();
        var summoned = p.BoardZone.Where(m => !ReferenceEquals(m, cookie)).ToArray();
        Check(summoned.Length == 1, "after a friendly 2-Cost minion dies Carefree Cookie summons one new minion");
        Check(summoned[0].Card.Type == CardType.MINION && summoned[0].Card.Cost == 3 && summoned[0].Card.Implemented &&
            summoned[0].Controller == p, "the summoned minion costs (1) more than the dead 2-Cost minion: a random 3-Cost minion");
        Check(cookie.Zone == p.BoardZone && croc.Zone == p.GraveyardZone, "the Cookie stays and the dead Croc is in the graveyard");

        var golemGame = NewGame(CardClass.SHAMAN);
        var q = golemGame.Player1;
        Core2026Proof.Play(golemGame, q, "VAC_450");
        var cookie2 = q.BoardZone.Single(m => m.Card.Id == "VAC_450");
        var golem = Core2026Proof.Summon(q, "CS2_186"); // 7-Cost minion
        Core2026Proof.Kill(golemGame, golem);
        golemGame.DeathProcessingAndAuraUpdate();
        var summoned2 = q.BoardZone.Where(m => !ReferenceEquals(m, cookie2)).ToArray();
        Check(summoned2.Length == 1 && summoned2[0].Card.Cost == 8 && summoned2[0].Card.Implemented,
            "after a friendly 7-Cost minion dies the Cookie summons a random 8-Cost minion");

        var enemyGame = NewGame(CardClass.SHAMAN);
        var r = enemyGame.Player1;
        Core2026Proof.Play(enemyGame, r, "VAC_450");
        var enemyCroc = Core2026Proof.Summon(r.Opponent, "CS2_120");
        Core2026Proof.Kill(enemyGame, enemyCroc);
        enemyGame.DeathProcessingAndAuraUpdate();
        Check(r.BoardZone.Count == 1 && r.BoardZone[0].Card.Id == "VAC_450" && r.Opponent.BoardZone.Count == 0,
            "an enemy minion's death does not trigger Carefree Cookie");
    }

    // [VAC_506] 6-mana 4/5 Druid Legendary Pirate: Battlecry: Summon 2 random locations.
    private static void CruiseCaptainLora()
    {
        CheckIdentity("VAC_506", 6, 4, 5);
        Check(Cards.FromId("VAC_506").IsRace(Race.PIRATE) && Cards.FromId("VAC_506")[GameTag.BATTLECRY] == 1, "VAC_506 prints Pirate Battlecry");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_506");
        var lora = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_506");
        Check(lora != null && lora.AttackDamage == 4 && lora.Health == 5, "Cruise Captain Lora enters as a 4/5");
        var locations = p.BoardZone.GetLocations().ToArray();
        Check(locations.Length == 2 && p.BoardZone.Count == 1 && p.BoardZone.SlotCount == 3,
            "Cruise Captain Lora summons two locations beside herself; locs=" + locations.Length + " minions=" + p.BoardZone.Count +
            " slots=" + p.BoardZone.SlotCount + " locCards=" + string.Join(",", locations.Select(l => l.Card.Id)));
        Check(locations.All(l => l.Card.Type == CardType.LOCATION && l.Card.Collectible && l.Card.Implemented &&
            l.Controller == p && l.Zone == p.BoardZone), "both summoned cards are implemented collectible friendly locations");
        Check(locations.All(l => l.Durability == l.Card.Health && !l.IsExhausted && l[GameTag.LOCATION_ACTION_COOLDOWN] == 0),
            "both locations enter ready with full Durability");
        Check(locations.All(l => l.Card.Power?.Trigger == null || l.ActivatedTrigger != null),
            "any triggered location among the two has its trigger armed");
    }

    // [VAC_529] 5-mana 5/5 Neutral Common: Battlecry: Summon a copy of a friendly location.
    private static void ScrapbookingStudent()
    {
        CheckIdentity("VAC_529", 5, 5, 5);
        Check(Cards.FromId("VAC_529")[GameTag.BATTLECRY] == 1, "VAC_529 prints Battlecry");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var original = (BoardObject)Core2026Proof.Play(g, p, "VAC_425"); // Horizon's Edge, 5 Durability
        Check(original.Card.Id == "VAC_425" && original.Durability == 5, "fixture: friendly VAC_425 location with 5 Durability");
        var student = Core2026Proof.Add(p, "VAC_529");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var studentTask = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            t.Source?.Id == student.Id && t.ActionTarget?.Id == original.Id);
        Check(studentTask != null, "a legal location-targeted play option exists for Scrapbooking Student");
        Check(g.Process(studentTask), "Scrapbooking Student location-targeted play accepted");
        Check(p.UsedMana == 5, "Scrapbooking Student paid its 5 Mana");
        Check(p.BoardZone.Count == 1 && p.BoardZone.SlotCount == 3 &&
            p.BoardZone.Any(m => m.Card.Id == "VAC_529" && m.AttackDamage == 5 && m.Health == 5),
            "Scrapbooking Student enters as a 5/5 beside the original location");
        var locations = p.BoardZone.GetLocations().ToArray();
        Check(locations.Length == 2, "the friendly location is copied: two locations on the caster's board");
        var copy = locations.SingleOrDefault(l => !ReferenceEquals(l, original));
        Check(copy != null && copy.Card.Id == "VAC_425" && copy.Controller == p && copy.Zone == p.BoardZone,
            "the copy is another VAC_425 Horizon's Edge controlled by the caster");
        Check(copy.Durability == original.Durability && copy.Durability == 5 && !copy.IsExhausted,
            "the copy starts with the original's remaining Durability and is ready");
        Check(copy.ActivatedTrigger != null && original.ActivatedTrigger != null, "both the original and the copied location have their reopen trigger armed");
        Check(g.Process(new ActivateLocationTask(p, copy)), "the copied location can be activated");
        Check(p.Opponent.Hero.Damage == 3 && copy.IsExhausted && copy.Durability == 4 && original.Durability == 5 && !original.IsExhausted,
            "activating the copy resolves Horizon's Edge (3 damage to the only enemy, the hero) and spends the copy's Durability, leaving the original untouched");
        Core2026Proof.Summon(p, "CS2_171");
        var boar = p.BoardZone.Single(m => m.Card.Id == "CS2_171");
        Core2026Proof.Kill(g, boar);
        g.DeathProcessingAndAuraUpdate();
        Check(!copy.IsExhausted && LocationRules.CanActivate(p, copy, null),
            "the copied location's own after-friendly-minion-dies trigger reopens it");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var enemyLocation = (BoardObject)Entity.FromCard(q.Opponent, Cards.FromId("ETC_449"), zone: q.Opponent.BoardZone);
        Check(LocationRules.TargetsLocations(Cards.FromId("VAC_529")), "VAC_529 declares a location play target");
        Check(!LocationRules.ValidPlayTarget(q, Cards.FromId("VAC_529"), enemyLocation) &&
            LocationRules.PlayTargets(q, Cards.FromId("VAC_529")).Length == 0,
            "the friendly-location target rule rejects enemy locations");
        Core2026Proof.Play(g2, q, "VAC_529");
        Check(q.BoardZone.Count == 1 && q.BoardZone[0].Card.Id == "VAC_529" && q.BoardZone.GetLocations().Length == 0,
            "with no friendly location Scrapbooking Student is playable without a target and summons nothing");
    }

    // [VAC_931] 3-mana Demon Hunter Rare Shadow spell: Choose a minion. This turn, your hero steals 4 Attack from it.
    private static void SkirtingDeath()
    {
        CheckIdentity("VAC_931", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_931")[GameTag.SPELL_SCHOOL] == 6, "VAC_931 is a Shadow spell");
        Check(Cards.FromId("VAC_931e")?.Implemented == true && Cards.FromId("VAC_931e").Name == "Skirting Death", "VAC_931e is registered");
        Check(Cards.FromId("VAC_931e1")?.Implemented == true && Cards.FromId("VAC_931e1").Name == "Skirted", "VAC_931e1 is registered");

        var full = NewGame(CardClass.DEMONHUNTER);
        var p = full.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4 Attack
        Core2026Proof.Play(full, p, "VAC_931", yeti);
        Check(yeti.AttackDamage == 0 && p.Hero.AttackDamage == 4,
            "a 4-Attack Yeti loses all 4 Attack this turn and the hero gains 4 Attack this turn");
        Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_931e") == true &&
            p.Hero.AppliedEnchantments?.Count(e => e.Card.Id == "VAC_931e1") == 4,
            "the Yeti carries one VAC_931e (-4 Attack) and the hero four VAC_931e1 (+1 Attack this turn)");
        Core2026Proof.End(full);
        Check(yeti.AttackDamage == 4 && p.Hero.AttackDamage == 0, "both Attack changes expire at the end of the turn");

        var capped = NewGame(CardClass.DEMONHUNTER);
        var q = capped.Player1;
        var golem = Core2026Proof.Summon(q.Opponent, "CS2_186"); // 7 Attack
        Core2026Proof.Play(capped, q, "VAC_931", golem);
        Check(golem.AttackDamage == 3 && q.Hero.AttackDamage == 4,
            "a 7-Attack War Golem keeps 3 Attack and the hero steals the full 4 Attack");

        var small = NewGame(CardClass.DEMONHUNTER);
        var r = small.Player1;
        var croc = Core2026Proof.Summon(r.Opponent, "CS2_120"); // 2 Attack
        Core2026Proof.Play(small, r, "VAC_931", croc);
        Check(croc.AttackDamage == 0 && r.Hero.AttackDamage == 2,
            "a 2-Attack Crocolisk can only give up 2 Attack: it drops to 0 and the hero gains 2 Attack");
    }

    // [VAC_936] 4-mana 1/8 Neutral Rare Beast: Deals octuple damage to minions.
    private static void OctoMasseuse()
    {
        CheckIdentity("VAC_936", 4, 1, 8);
        Check(Cards.FromId("VAC_936").IsRace(Race.BEAST), "VAC_936 is a Beast");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_936");
        var octo = p.BoardZone.Single(m => m.Card.Id == "VAC_936");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Attack(g, octo, yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone && octo.Zone == p.BoardZone,
            "Octo-masseuse's 1 Attack deals 8 damage to the 4/5 Yeti, killing it while Octo-masseuse survives");
        Check(octo.Health == 4 && octo.Damage == 4, "the Yeti's 4 retaliation damage is not multiplied: Octo-masseuse is at 4 Health");

        var heroGame = NewGame(CardClass.WARRIOR);
        var q = heroGame.Player1;
        Core2026Proof.Play(heroGame, q, "VAC_936");
        var octo2 = q.BoardZone.Single(m => m.Card.Id == "VAC_936");
        Core2026Proof.Attack(heroGame, octo2, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 1 && octo2.Health == 8 && octo2.Damage == 0,
            "damage to the enemy hero is not multiplied: the hero takes 1 damage");

        var plain = NewGame(CardClass.WARRIOR);
        var r = plain.Player1;
        var boar = Core2026Proof.Summon(r, "CS2_171"); // 1/1
        var target = Core2026Proof.Summon(r.Opponent, "CS2_182");
        Core2026Proof.Attack(plain, boar, target);
        Check(target.Damage == 1 && target.Health == 4, "an ordinary 1-Attack minion still deals 1 damage to a minion");
    }

    // [WORK_043] 10-mana 3/3 Neutral Legendary: Battlecry: Summon three minions from your deck that are from different expansions.
    private static void TravelmasterDungar()
    {
        CheckIdentity("WORK_043", 10, 3, 3);
        Check(Cards.FromId("WORK_043")[GameTag.BATTLECRY] == 1, "WORK_043 prints Battlecry");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        SetDeck(p, "CS2_029", "CS2_182", "VAC_413", "TSC_001"); // spell + three minions from three different sets
        Core2026Proof.Play(g, p, "WORK_043");
        Check(p.BoardZone.Any(m => m.Card.Id == "WORK_043" && m.AttackDamage == 3 && m.Health == 3), "Travelmaster Dungar enters as a 3/3");
        var summoned = p.BoardZone.Where(m => m.Card.Id != "WORK_043").ToArray();
        Check(summoned.Length == 3, "Dungar summons three minions from the deck");
        Check(summoned.Select(m => (int)m.Card.Set).Distinct().Count() == 3, "the three summoned minions come from three different expansions");
        Check(summoned.All(m => m.Controller == p && m.Zone == p.BoardZone &&
            (m.Card.Id == "CS2_182" || m.Card.Id == "VAC_413" || m.Card.Id == "TSC_001")),
            "the three summoned minions are the exact minions that were in the deck");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_029", "the spell in the deck is not summoned and stays in the deck");

        var fewer = NewGame(CardClass.DRUID);
        var q = fewer.Player1;
        SetDeck(q, "CS2_029", "CS2_182", "VAC_413"); // only two expansions among minions
        Core2026Proof.Play(fewer, q, "WORK_043");
        var got = q.BoardZone.Where(m => m.Card.Id != "WORK_043").ToArray();
        Check(got.Length == 2 && got.Select(m => (int)m.Card.Set).Distinct().Count() == 2 && q.DeckZone.Count == 1,
            "with only two expansions present Dungar summons one minion from each and leaves the spell in the deck");
    }

    // [WORK_017] 2-mana Priest Rare Holy spell: Give a minion Immune this turn and +2/+2. (Flips each turn.)
    private static void SilvermoonBrochure()
    {
        CheckIdentity("WORK_017", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_017")[GameTag.SPELL_SCHOOL] == 5, "WORK_017 is a Holy spell");
        string gilneasId = Cards.All.First(c => c.Name == "Gilneas Brochure").Id;
        var flip = Cards.FromId(gilneasId);
        Check(flip != null && flip.Implemented && !flip.Collectible && flip.Type == CardType.SPELL && flip.Cost == 2 &&
            flip.Class == CardClass.PRIEST && flip.Rarity == Rarity.RARE && flip[GameTag.SPELL_SCHOOL] == 6,
            "Gilneas Brochure is the registered non-collectible 2-Cost Priest Rare Shadow token");
        Check(Cards.FromId("WORK_017e")?.Implemented == true && Cards.FromId("WORK_017e2")?.Implemented == true &&
            Cards.FromId("WORK_017te")?.Implemented == true, "WORK_017e In Flight, WORK_017e2 Silvermoon Souvenir and WORK_017te Gilnean Curse are registered");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "WORK_017", yeti);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_017e2") == true,
            "Silvermoon Brochure gives +2/+2 through WORK_017e2 (Yeti 4/5 -> 6/7)");
        Check(yeti[GameTag.IMMUNE] == 1 && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_017e") == true,
            "the target is Immune this turn through WORK_017e");
        Core2026Proof.End(g);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && yeti[GameTag.IMMUNE] == 0 &&
            yeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_017e") != true,
            "after the turn the +2/+2 persists and the Immune enchantment has expired");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var enemyYeti = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("WORK_021e"), enemyYeti, enemyYeti); // +4/+4 -> 8/9
        Check(enemyYeti.AttackDamage == 8 && enemyYeti.Health == 9, "fixture: buffed enemy Yeti 8/9");
        Core2026Proof.Play(g2, q, gilneasId, enemyYeti);
        Check(enemyYeti.IsSilenced && enemyYeti.AttackDamage == 2 && enemyYeti.Health == 3,
            "Gilneas Brochure silences the buffed 8/9 Yeti back to 4/5 and then gives it -2/-2 -> 2/3");
        Check(enemyYeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_017te") == true &&
            enemyYeti.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_021e") != true,
            "the +4/+4 was silenced away and only WORK_017te Gilnean Curse remains");

        var g3 = NewGame(CardClass.PRIEST);
        var r = g3.Player1;
        var held = Core2026Proof.Add(r, "WORK_017");
        int heldId = held.Id;
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_017"), "fixture: Silvermoon Brochure in hand");
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == gilneasId),
            "at the start of the controller's next turn the Brochure in hand flips to its Gilneas side");
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_017"),
            "at the start of the following turn it flips back to Silvermoon Brochure");
    }

    // [WORK_030] 2-mana Shaman Rare Frost spell: Deal $3 damage to a minion and Freeze its neighbors. (Flips each turn.)
    private static void IcecrownBrochure()
    {
        CheckIdentity("WORK_030", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_030")[GameTag.SPELL_SCHOOL] == 3, "WORK_030 is a Frost spell");
        var flip = Cards.FromId("WORK_030t");
        Check(flip != null && flip.Implemented && !flip.Collectible && flip.Type == CardType.SPELL && flip.Cost == 2 &&
            flip.Class == CardClass.SHAMAN && flip.Rarity == Rarity.RARE && flip[GameTag.SPELL_SCHOOL] == 2 && flip.Name == "Blackrock Brochure",
            "WORK_030t Blackrock Brochure is the registered non-collectible 2-Cost Shaman Rare Fire token");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var centre = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var right = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "WORK_030", centre);
        Check(centre.Health == 2 && centre.Damage == 3 && !centre.IsFrozen,
            "Icecrown Brochure deals 3 damage to the target Yeti (4/5 -> 2 Health) without Freezing it");
        Check(left.Health == 5 && left.Damage == 0 && right.Health == 5 && right.Damage == 0,
            "Icecrown Brochure's neighbors take no damage");
        Check(left.IsFrozen && right.IsFrozen, "both neighbors of the target are Frozen");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        var l2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var c2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var r2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(g2, q, "WORK_030t", c2);
        Check(c2.Health == 2 && c2.Damage == 3, "Blackrock Brochure deals 3 damage to the target Yeti (4/5 -> 2 Health)");
        Check(l2.Health == 4 && l2.Damage == 1 && r2.Health == 4 && r2.Damage == 1, "Blackrock Brochure deals 1 damage to each neighbor (4/5 -> 4 Health)");
        Check(!l2.IsFrozen && !c2.IsFrozen && !r2.IsFrozen, "Blackrock Brochure does not Freeze");

        var g3 = NewGame(CardClass.SHAMAN);
        var r = g3.Player1;
        var held = Core2026Proof.Add(r, "WORK_030");
        int heldId = held.Id;
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_030t"),
            "at the start of the controller's next turn Icecrown Brochure in hand flips to Blackrock Brochure");
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_030"),
            "at the start of the following turn it flips back to Icecrown Brochure");
    }

    // [WORK_050] 4-mana Druid Common Nature spell: Draw two minions. Give them +2/+2. (Flips each turn.)
    private static void UngoroBrochure()
    {
        CheckIdentity("WORK_050", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_050")[GameTag.SPELL_SCHOOL] == 4, "WORK_050 is a Nature spell");
        var flip = Cards.FromId("WORK_050t");
        Check(flip != null && flip.Implemented && !flip.Collectible && flip.Type == CardType.SPELL && flip.Cost == 4 &&
            flip.Class == CardClass.DRUID && flip.Rarity == Rarity.COMMON && flip[GameTag.SPELL_SCHOOL] == 1 && flip.Name == "Dalaran Brochure",
            "WORK_050t Dalaran Brochure is the registered non-collectible 4-Cost Druid Common Arcane token");
        Check(Cards.FromId("WORK_050e")?.Implemented == true && Cards.FromId("WORK_050e").Name == "Exotic Destination", "WORK_050e Exotic Destination is registered");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_029", "CS2_186", "CS2_120"); // three minions + one spell
        Core2026Proof.Play(g, p, "WORK_050");
        var hand = p.HandZone.OfType<Minion>().ToArray();
        Check(hand.Length == 2 && p.HandZone.Count == 2 && hand.All(c => c.Card.Type == CardType.MINION), "Un'Goro Brochure draws two minions");
        Check(hand.All(c => c.Card.Implemented && c.AttackDamage == c.Card.ATK + 2 && c.Health == c.Card.Health + 2 &&
            c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_050e") == true),
            "each drawn minion gets +2/+2 through WORK_050e");
        Check(p.DeckZone.Count == 2 && p.DeckZone.Any(c => c.Card.Id == "CS2_029") && p.DeckZone.Count(c => c.Card.Type == CardType.MINION) == 1,
            "the spell stays in the deck and one minion remains in the deck");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        SetDeck(q, "CS2_029", "CS2_023", "VAC_305", "CS2_182"); // three spells + one minion
        Core2026Proof.Play(g2, q, "WORK_050t");
        var hand2 = q.HandZone.ToArray();
        Check(hand2.Length == 2 && hand2.All(c => c.Card.Type == CardType.SPELL), "Dalaran Brochure draws two spells");
        Check(hand2.All(c => c.Card.Cost - c.Cost == 1),
            "each drawn spell costs (1) less: " + string.Join(",", hand2.Select(c => c.Card.Id + " " + c.Card.Cost + "->" + c.Cost)));
        Check(q.DeckZone.Count == 2 && q.DeckZone.Any(c => c.Card.Id == "CS2_182") && q.DeckZone.Count(c => c.Card.Type == CardType.SPELL) == 1,
            "the minion stays in the deck and one spell remains in the deck");

        var g3 = NewGame(CardClass.DRUID);
        var r = g3.Player1;
        var held = Core2026Proof.Add(r, "WORK_050");
        int heldId = held.Id;
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_050t"),
            "at the start of the controller's next turn Un'Goro Brochure in hand flips to Dalaran Brochure");
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Check(r.HandZone.Any(c => c.Id == heldId && c.Card.Id == "WORK_050"),
            "at the start of the following turn it flips back to Un'Goro Brochure");
    }

    // [VAC_926] 6-mana Demon Hunter Rare spell: Summon 2 minions from your deck and give them Rush.
    // They go back at the end of your turn.
    private static void CliffDive()
    {
        CheckIdentity("VAC_926", 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_926e")?.Implemented == true && Cards.FromId("VAC_926e").Name == "Bungee Jumping",
            "VAC_926e Bungee Jumping enchantment is registered");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        SetDeck(p, "CS2_029", "CS2_182", "CS2_186"); // one spell + two minions
        Core2026Proof.Play(g, p, "VAC_926");
        var summoned = p.BoardZone.ToArray();
        Check(summoned.Length == 2 && p.BoardZone.SlotCount == 2, "the spell summons two minions from the deck");
        Check(summoned.All(m => m.Card.Type == CardType.MINION && (m.Card.Id == "CS2_182" || m.Card.Id == "CS2_186") && m.Controller == p),
            "the two summoned minions are the two minions that were in the deck");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_029", "the spell in the deck stays in the deck");
        Check(summoned.All(m => m.IsRush && !m.IsExhausted && m.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_926e") == true),
            "both summoned minions have Rush this turn and carry VAC_926e Bungee Jumping");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Attack(g, summoned[0], croc);
        Check(croc.Zone == p.Opponent.GraveyardZone, "a summoned minion can use its Rush immediately to attack and kill an enemy minion");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count == 0 && p.BoardZone.SlotCount == 0, "at the end of the turn both summoned minions leave the board");
        Check(p.DeckZone.Count == 3 && p.DeckZone.Count(c => c.Card.Id == "CS2_182") == 1 && p.DeckZone.Count(c => c.Card.Id == "CS2_186") == 1 &&
            p.DeckZone.Any(c => c.Card.Id == "CS2_029"),
            "both minions are shuffled back into the controller's deck alongside the original spell");
        Check(p.DeckZone.Where(c => c.Card.Id == "CS2_182" || c.Card.Id == "CS2_186")
            .All(c => c.AppliedEnchantments == null || c.AppliedEnchantments.All(e => e.Card.Id != "VAC_926e")),
            "the returned minions no longer carry VAC_926e Bungee Jumping");
    }

    // [VAC_527] 8-mana 6/6 Warrior Rare Dragon: Rush, Elusive. Can only take 1 damage at a time.
    private static void DraconicDelicacy()
    {
        CheckIdentity("VAC_527", 8, 6, 6);
        var card = Cards.FromId("VAC_527");
        Check(card.IsRace(Race.DRAGON) && card[GameTag.RUSH] == 1 && card.Tags.ContainsKey((GameTag)1211),
            "VAC_527 prints Rush, Elusive (client tag 1211) and the Dragon race");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_527");
        var dragon = p.BoardZone.Single(m => m.Card.Id == "VAC_527");
        Check(dragon.AttackDamage == 6 && dragon.Health == 6 && dragon.IsRush, "Draconic Delicacy enters as a 6/6 Rush Dragon");
        new DamageTask(4, EntityType.TARGET).Process(g, p, p.Hero, dragon, new TaskStack());
        g.DeathProcessingAndAuraUpdate();
        Check(dragon.Health == 5 && dragon.Damage == 1, "a 4-damage hit only deals 1 to Draconic Delicacy (Health 6 -> 5)");
        new DamageTask(6, EntityType.TARGET).Process(g, p, p.Hero, dragon, new TaskStack());
        g.DeathProcessingAndAuraUpdate();
        Check(dragon.Health == 4 && dragon.Damage == 2, "a second 6-damage hit also only deals 1 (Health 5 -> 4)");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, dragon, yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.Zone == p.Opponent.GraveyardZone, "Draconic Delicacy's 6 Attack kills the 4/5 Yeti");
        Check(dragon.Zone == p.BoardZone && dragon.Health == 3 && dragon.Damage == 3,
            "the Yeti's 4 retaliation damage is capped to 1 (Health 4 -> 3)");
        var plain = Core2026Proof.Summon(p.Opponent, "CS2_186");
        new DamageTask(3, EntityType.TARGET).Process(g, p, p.Hero, plain, new TaskStack());
        g.DeathProcessingAndAuraUpdate();
        Check(plain.Health == 4 && plain.Damage == 3, "another minion takes the full 3 damage");
    }

    // [WORK_008] 4-mana Warlock Rare Shadow spell: Deal $4 damage to all minions. (Excess damage hits your hero.)
    private static void FinePrint()
    {
        CheckIdentity("WORK_008", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_008")[GameTag.SPELL_SCHOOL] == 6, "WORK_008 is a Shadow spell");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5: survives, no excess
        var enemyCroc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3: 1 excess
        var enemyBoar = Core2026Proof.Summon(p.Opponent, "CS2_171"); // 1/1: 3 excess
        var friendlyGrizzly = Core2026Proof.Summon(p, "CS2_125");    // 3/3 Taunt: 1 excess
        var friendlyYeti = Core2026Proof.Summon(p, "CS2_182");       // 4/5: survives, no excess
        Core2026Proof.Play(g, p, "WORK_008");
        Check(p.Hero.Damage == 5 && p.Opponent.Hero.Damage == 0,
            "excess damage totals 1 + 3 + 1 = 5 and hits the caster's hero; the opponent's hero takes none");
        Check(enemyYeti.Zone == p.Opponent.BoardZone && enemyYeti.Health == 1 && enemyYeti.Damage == 4,
            "the enemy 4/5 Yeti survives at 1 Health and contributes no excess");
        Check(friendlyYeti.Zone == p.BoardZone && friendlyYeti.Health == 1 && friendlyYeti.Damage == 4,
            "the friendly 4/5 Yeti survives at 1 Health and contributes no excess");
        Check(enemyCroc.Zone == p.Opponent.GraveyardZone && enemyBoar.Zone == p.Opponent.GraveyardZone &&
            friendlyGrizzly.Zone == p.GraveyardZone, "the 2/3 Croc, 1/1 Boar and 3/3 Grizzly die to the 4 damage");

        var empty = NewGame(CardClass.WARLOCK);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "WORK_008");
        Check(q.Hero.Damage == 0 && q.Opponent.Hero.Damage == 0, "with no minions in play Fine Print deals no hero damage");

        var survivors = NewGame(CardClass.WARLOCK);
        var r = survivors.Player1;
        var y1 = Core2026Proof.Summon(r.Opponent, "CS2_182");
        var y2 = Core2026Proof.Summon(r, "CS2_182");
        Core2026Proof.Play(survivors, r, "WORK_008");
        Check(r.Hero.Damage == 0 && y1.Health == 1 && y2.Health == 1,
            "when every minion survives at 1 Health there is no excess damage to the hero");
    }

    // [VAC_524] 4-mana 4/4 Mage Legendary: Battlecry: Both players' spells cost (5) until the end of your next turn.
    private static void KingTide()
    {
        CheckIdentity("VAC_524", 4, 4, 4);
        Check(Cards.FromId("VAC_524")[GameTag.BATTLECRY] == 1, "VAC_524 prints Battlecry");
        Check(Cards.FromId("VAC_524e")?.Implemented == true && Cards.FromId("VAC_524e").Name == "Waveriding" &&
            Cards.FromId("VAC_524e").Class == CardClass.MAGE, "VAC_524e Waveriding Mage enchantment is registered");
        Check(Cards.FromId("VAC_524e2")?.Implemented == true && Cards.FromId("VAC_524e2").Name == "Waveriding Rival" &&
            Cards.FromId("VAC_524e2").Class == CardClass.MAGE, "VAC_524e2 Waveriding Rival Mage enchantment is registered");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ownFire = (Spell)Core2026Proof.Add(p, "CS2_029");   // 4-Cost Fireball
        var ownCheap = (Spell)Core2026Proof.Add(p, "VAC_335");  // 1-Cost Petty Theft
        var ownMinion = (Minion)Core2026Proof.Add(p, "CS2_182");
        var oppFire = (Spell)Core2026Proof.Add(p.Opponent, "CS2_029"); // 4-Cost Fireball
        var oppMinion = (Minion)Core2026Proof.Add(p.Opponent, "CS2_182");
        int castTurn = g.Turn;
        Core2026Proof.Play(g, p, "VAC_524");
        g.DeathProcessingAndAuraUpdate();
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_524e") == true &&
            p.Opponent.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_524e2") == true,
            "Waveriding is attached to the caster and Waveriding Rival to the opponent");
        Check(ownFire.Cost == 5 && ownCheap.Cost == 5 && oppFire.Cost == 5,
            "all spells in both players' hands cost (5): own 4 -> 5 and 1 -> 5, opponent 4 -> 5; got ownFire=" + ownFire.Cost +
            " ownCheap=" + ownCheap.Cost + " oppFire=" + oppFire.Cost + " ownMinion=" + ownMinion.Cost + " oppMinion=" + oppMinion.Cost +
            " ownEnch=" + string.Join(",", p.AppliedEnchantments?.Select(e => e.Card.Id) ?? Enumerable.Empty<string>()) +
            " oppEnch=" + string.Join(",", p.Opponent.AppliedEnchantments?.Select(e => e.Card.Id) ?? Enumerable.Empty<string>()));
        Check(ownMinion.Cost == 4 && oppMinion.Cost == 4, "minions in both hands keep their printed Costs");
        Core2026Proof.End(g); // end of the cast turn
        g.DeathProcessingAndAuraUpdate();
        Check(g.Turn == castTurn + 1 && ownFire.Cost == 5 && ownCheap.Cost == 5 && oppFire.Cost == 5 &&
            p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_524e") == true,
            "at the end of the cast turn the effect has not expired yet: spells still cost (5) on the opponent's turn");
        Core2026Proof.End(g); // end of the opponent's turn -> start of the caster's next turn
        g.DeathProcessingAndAuraUpdate();
        Check(g.Turn == castTurn + 2 && ownFire.Cost == 5 && ownCheap.Cost == 5 && oppFire.Cost == 5,
            "during the caster's next turn spells still cost (5)");
        Core2026Proof.End(g); // end of the caster's next turn -> expires
        g.DeathProcessingAndAuraUpdate();
        Check(ownFire.Cost == 4 && ownCheap.Cost == 1 && oppFire.Cost == 4,
            "after the end of the caster's next turn Costs return to normal: own 4 and 1, opponent 4");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_524e") != true &&
            p.Opponent.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_524e2") != true,
            "both Waveriding enchantments are removed when the duration ends");
        Check(ownMinion.Cost == 4 && oppMinion.Cost == 4, "minion Costs were never changed");
    }

    // [VAC_948] 8-mana Druid Rare spell: Resurrect three of your different highest Cost Taunt minions.
    private static void HydrationStation()
    {
        CheckIdentity("VAC_948", 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var grunt = Core2026Proof.Summon(p, "CS2_121");   // 2-Cost 2/2 Taunt
        var grizzly = Core2026Proof.Summon(p, "CS2_125"); // 3-Cost 3/3 Taunt
        var grizzly2 = Core2026Proof.Summon(p, "CS2_125"); // duplicate identity
        var senjin = Core2026Proof.Summon(p, "CS2_179");  // 4-Cost 3/5 Taunt
        var yeti = Core2026Proof.Summon(p, "CS2_182");    // non-Taunt 4-Cost
        foreach (var m in new[] { grunt, grizzly, grizzly2, senjin, yeti }) Core2026Proof.Kill(g, m);
        g.DeathProcessingAndAuraUpdate();
        Check(p.GraveyardZone.OfType<Minion>().Count() == 5, "fixture: five friendly minions in the graveyard");
        Core2026Proof.Play(g, p, "VAC_948");
        var revived = p.BoardZone.ToArray();
        Check(revived.Length == 3, "Hydration Station resurrects three minions");
        Check(revived.Select(m => m.Card.Id).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(new[] { "CS2_121", "CS2_125", "CS2_179" }),
            "the three are the different highest-Cost Taunt minions: 4-Cost Sen'jin, 3-Cost Grizzly, 2-Cost Frostwolf Grunt");
        Check(revived.All(m => m.Controller == p && m.Card[GameTag.TAUNT] == 1 && m.Zone == p.BoardZone && !m.IsDead),
            "all three return as friendly Taunt minions in play");
        var bear = revived.Single(m => m.Card.Id == "CS2_125");
        Check(bear.AttackDamage == 3 && bear.Health == 3, "the duplicate Grizzly identity appears once, with printed stats");
        Check(p.GraveyardZone.OfType<Minion>().Count() == 5, "resurrecting does not remove the dead cards from the graveyard");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var only = Core2026Proof.Summon(q, "CS2_125");
        Core2026Proof.Kill(g2, only);
        g2.DeathProcessingAndAuraUpdate();
        Core2026Proof.Play(g2, q, "VAC_948");
        Check(q.BoardZone.Count == 1 && q.BoardZone[0].Card.Id == "CS2_125",
            "with only one dead Taunt minion Hydration Station resurrects just that one");
    }

    // [WORK_004] 4-mana Rogue Rare spell: Shuffle a card from each other class into your deck. They cost (1). Draw one.
    private static void AgencyEspionage()
    {
        CheckIdentity("WORK_004", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_004e")?.Implemented == true && Cards.FromId("WORK_004e").Name == "Espionage!",
            "WORK_004e Espionage! enchantment is registered");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        SetDeck(p); // empty deck so every card present comes from Agency Espionage
        Core2026Proof.Play(g, p, "WORK_004");
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == 9,
            "Agency Espionage shuffles ten cards (one per other class) into the deck and draws one: hand 1, deck 9");
        var all = p.DeckZone.Concat(p.HandZone).Cast<Playable>().ToArray();
        Check(all.All(c => c.Card.Implemented && c.Card.Collectible && c.Card.Class != CardClass.ROGUE &&
            c.Card.Class != CardClass.NEUTRAL && c.Card.Class != CardClass.INVALID),
            "every shuffled card is an implemented collectible card from another class");
        Check(all.Select(c => c.Card.Class).Distinct().Count() == 10,
            "the ten cards cover ten different classes other than Rogue; got " +
            string.Join(",", all.Select(c => c.Card.Class).Distinct().OrderBy(x => x)));
        Check(all.All(c => c.Cost == 1), "all ten generated cards cost (1) in hand and in deck");
        Check(all.Count(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_004e") == true) == 10,
            "all ten shuffled cards carry WORK_004e Espionage!");
        Check(p.HandZone[0].Cost == 1, "the card drawn immediately costs (1)");
    }

    // [WORK_020] 4-mana Hunter Rare spell: Add 8 Bananas to your hand. Any that can't fit are randomly fed to friendly
    // minions in play.
    private static void MonkeyBusiness()
    {
        CheckIdentity("WORK_020", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        for (int i = 0; i < 8; i++) Core2026Proof.Add(p, "CS2_182"); // eight filler cards in hand
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // friendly 4/5
        Core2026Proof.Play(g, p, "WORK_020");
        Check(p.HandZone.Count == 10 && p.HandZone.Count(c => c.Card.Id == "EX1_014t") == 2,
            "with 8 cards already in hand only 2 Bananas fit; the hand is full at 10");
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_182") == 8, "the 8 existing hand cards remain");
        Check(yeti.AttackDamage == 10 && yeti.Health == 11 && yeti.AppliedEnchantments?.Count(e => e.Card.Id == "EX1_014te") == 6,
            "the 6 Bananas that could not fit were fed to the only friendly minion: +6/+6 (Yeti 4/5 -> 10/11)");
        Check(p.HandZone.Where(c => c.Card.Id == "EX1_014t").All(c => c.Card.Type == CardType.SPELL && c.Card.Implemented && c.Cost == 1),
            "the two Bananas are implemented 1-Cost spell cards");

        var empty = NewGame(CardClass.HUNTER);
        var q = empty.Player1;
        var yeti2 = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(empty, q, "WORK_020");
        Check(q.HandZone.Count == 8 && q.HandZone.All(c => c.Card.Id == "EX1_014t" && c.Cost == 1),
            "with an empty hand all 8 Bananas go to hand");
        Check(yeti2.AttackDamage == 4 && yeti2.Health == 5 && yeti2.AppliedEnchantments == null,
            "with no overflow no stats are fed to the minion");

        var noMinion = NewGame(CardClass.HUNTER);
        var r = noMinion.Player1;
        for (int i = 0; i < 8; i++) Core2026Proof.Add(r, "CS2_182");
        Core2026Proof.Play(noMinion, r, "WORK_020");
        Check(r.HandZone.Count == 10 && r.HandZone.Count(c => c.Card.Id == "EX1_014t") == 2 && r.BoardZone.Count == 0,
            "with no friendly minions in play the overflow Bananas are simply lost");
    }

    // [VAC_919] 4-mana 2/7 Paladin Rare Taunt: Battlecry: The next spell you cast has Lifesteal.
    private static void Lifeguard()
    {
        CheckIdentity("VAC_919", 4, 2, 7);
        Check(Cards.FromId("VAC_919")[GameTag.TAUNT] == 1 && Cards.FromId("VAC_919")[GameTag.BATTLECRY] == 1, "VAC_919 prints Taunt Battlecry");
        Check(Cards.FromId("VAC_919e")?.Implemented == true && Cards.FromId("VAC_919e").Name == "Protection",
            "VAC_919e Protection enchantment is registered");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_919");
        var guard = p.BoardZone.Single(m => m.Card.Id == "VAC_919");
        Check(guard.AttackDamage == 2 && guard.Health == 7 && guard.HasTaunt, "Lifeguard enters as a 2/7 Taunt");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_919e") == true, "Battlecry attaches VAC_919e Protection to the controller");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball deals 6
        g.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.Hero.Damage == 6, "Fireball deals 6 damage to the enemy hero");
        Check(p.Hero.Damage == 0, "the next spell (Fireball) has Lifesteal: the caster's hero is healed to full from 5 damage");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_919e") != true, "Protection is consumed by that Fireball");
        p.Hero.Damage = 3;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Damage == 3 && p.Opponent.Hero.Damage == 12, "the following Fireball has no Lifesteal: the caster's hero stays at 3 damage");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_919");
        q.Hero.Damage = 5;
        Core2026Proof.Play(g2, q, "CS2_023"); // Arcane Intellect: a non-damaging spell
        g2.DeathProcessingAndAuraUpdate();
        Check(q.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_919e") != true && q.Hero.Damage == 5,
            "a non-damaging next spell consumes Protection without healing");
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.Hero.Damage == 5 && q.Opponent.Hero.Damage == 6, "a later damaging spell does not gain Lifesteal once Protection was consumed");
    }

    // [VAC_932] 6-mana 5/2 Demon Hunter Epic weapon: Doesn't lose Durability while you control a minion with 5 or more Attack.
    private static void ClimbingHook()
    {
        CheckIdentity("VAC_932", 6, 5, 2, CardType.WEAPON);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_932");
        var hook = p.Hero.Weapon;
        Check(hook != null && hook.Card.Id == "VAC_932" && hook.AttackDamage == 5 && hook.Durability == 2, "Climbing Hook equips as a 5/2 weapon");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "the hero attacks with Climbing Hook");
        Check(p.Opponent.Hero.Damage == 5 && hook.Durability == 1, "without a 5+ Attack minion the attack deals 5 and consumes 1 Durability");

        var withMinion = NewGame(CardClass.DEMONHUNTER);
        var q = withMinion.Player1;
        Core2026Proof.Play(withMinion, q, "VAC_932");
        var hook2 = q.Hero.Weapon;
        var boar = Core2026Proof.Summon(q, "CS2_171"); // 1/1 Boar
        Generic.AddEnchantmentBlock(withMinion, Cards.FromId("WORK_021e"), boar, boar); // +4/+4 -> 5/5
        Check(boar.AttackDamage == 5, "fixture: a friendly Boar buffed to exactly 5 Attack");
        Check(withMinion.Process(HeroAttackTask.Any(q, q.Opponent.Hero)), "the hero attacks while controlling a 5-Attack minion");
        Check(q.Opponent.Hero.Damage == 5 && hook2.Durability == 2, "with a 5-Attack minion the attack deals 5 damage and loses no Durability");
        Core2026Proof.End(withMinion);
        Core2026Proof.End(withMinion);
        Check(withMinion.Process(HeroAttackTask.Any(q, q.Opponent.Hero)), "the hero attacks again on the next turn");
        Check(q.Opponent.Hero.Damage == 10 && hook2.Durability == 2, "a second attack with the 5-Attack minion still present loses no Durability");

        var weak = NewGame(CardClass.DEMONHUNTER);
        var r = weak.Player1;
        Core2026Proof.Play(weak, r, "VAC_932");
        var hook3 = r.Hero.Weapon;
        Core2026Proof.Summon(r, "CS2_120"); // 2-Attack Croc
        Core2026Proof.Summon(r, "CS2_182"); // 4-Attack Yeti
        Check(weak.Process(HeroAttackTask.Any(r, r.Opponent.Hero)), "the hero attacks with only 4-Attack and 2-Attack minions");
        Check(hook3.Durability == 1 && r.Opponent.Hero.Damage == 5, "a 4-Attack minion does not qualify: the attack consumes 1 Durability");
    }

    // [VAC_442] 4-mana 4/3 Neutral Common Elemental: Battlecry: Deal @ damage (Improved by each turn in a row you've played an Elemental).
    private static void Lamplighter()
    {
        CheckIdentity("VAC_442", 4, 4, 3);
        Check(Cards.FromId("VAC_442").IsRace(Race.ELEMENTAL) && Cards.FromId("VAC_442")[GameTag.BATTLECRY] == 1,
            "VAC_442 prints Elemental Battlecry");
        Check(Cards.FromId("VAC_442")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "the printed base damage value is 1");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_442", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "with no prior Elemental turns Lamplighter deals 2 damage: base 1 + the current Elemental turn");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var yeti = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(g2, q, "VAC_442", yeti);
        Check(yeti.Health == 3 && yeti.Damage == 2, "Lamplighter can target a minion: 2 damage leaves the 4/5 Yeti at 3 Health");

        var g3 = NewGame(CardClass.MAGE);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "VAC_442", r.Opponent.Hero); // turn 1: 2
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Core2026Proof.Play(g3, r, "VAC_442", r.Opponent.Hero); // turn 2: 3 (two in a row)
        Check(r.Opponent.Hero.Damage == 5, "turn 2 Lamplighter deals 3 damage (two Elemental turns in a row): enemy hero at 5 damage");
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Core2026Proof.Play(g3, r, "VAC_442", r.Opponent.Hero); // turn 3: 4 (three in a row)
        Check(r.Opponent.Hero.Damage == 9, "turn 3 Lamplighter deals 4 damage (three Elemental turns in a row): enemy hero at 9 damage");

        var g4 = NewGame(CardClass.MAGE);
        var s = g4.Player1;
        Core2026Proof.Play(g4, s, "VAC_442", s.Opponent.Hero); // turn 1: 2
        Core2026Proof.End(g4);
        Core2026Proof.End(g4);
        Core2026Proof.Play(g4, s, "CS2_182"); // turn 2: non-Elemental minion
        Core2026Proof.End(g4);
        Core2026Proof.End(g4);
        Core2026Proof.Play(g4, s, "VAC_442", s.Opponent.Hero); // turn 3: streak reset -> 2
        Check(s.Opponent.Hero.Damage == 4 && s.BoardZone.Count == 3,
            "after a turn without an Elemental the streak resets: turn 3 Lamplighter deals only 2 (total 4)");
    }

    // [VAC_946] 3-mana 2/1 Neutral Common: Battlecry: Summon a 0/2 Nerubian Egg. Deathrattle: Destroy it.
    private static void TerribleChef()
    {
        CheckIdentity("VAC_946", 3, 2, 1);
        Check(Cards.FromId("VAC_946")[GameTag.BATTLECRY] == 1 && Cards.FromId("VAC_946").Deathrattle, "VAC_946 prints Battlecry and Deathrattle");
        Check(Cards.FromId("FP1_007")?.Implemented == true && Cards.FromId("FP1_007").Name == "Nerubian Egg", "FP1_007 Nerubian Egg is implemented");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_946");
        var chef = p.BoardZone.Single(m => m.Card.Id == "VAC_946");
        var egg = p.BoardZone.SingleOrDefault(m => m.Card.Id == "FP1_007");
        Check(egg != null && egg.AttackDamage == 0 && egg.Health == 2 && egg.Controller == p, "Terrible Chef's Battlecry summons a 0/2 Nerubian Egg");
        Check(egg[GameTag.CREATOR] == chef.Id || egg[GameTag.DISPLAYED_CREATOR] == chef.Id, "the Egg carries its Chef's creator id");
        Check(egg.Card.Deathrattle, "the summoned Nerubian Egg is the classic 2-Cost Egg with its hatch Deathrattle");
        Core2026Proof.Kill(g, chef);
        g.DeathProcessingAndAuraUpdate();
        Check(!p.BoardZone.Any(m => m.Card.Id == "FP1_007"), "when Terrible Chef dies its Deathrattle destroys its Nerubian Egg");
        var nerubian = p.BoardZone.SingleOrDefault(m => m.Card.Id == "FP1_007t");
        Check(nerubian != null && nerubian.AttackDamage == 4 && nerubian.Health == 4 && nerubian.Damage == 0,
            "destroying the Egg triggers its own Deathrattle: a fresh 4/4 Nerubian is summoned");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var otherEgg = Core2026Proof.Summon(q, "FP1_007");
        Core2026Proof.Play(g2, q, "VAC_946");
        var chef2 = q.BoardZone.Single(m => m.Card.Id == "VAC_946");
        Core2026Proof.Kill(g2, chef2);
        g2.DeathProcessingAndAuraUpdate();
        Check(otherEgg.Zone == q.BoardZone && otherEgg.Health == 2 && otherEgg.Damage == 0,
            "an unrelated Nerubian Egg is not destroyed by Terrible Chef's Deathrattle");
        Check(q.BoardZone.Count(m => m.Card.Id == "FP1_007t") == 1 && q.BoardZone.Any(m => m.Card.Id == "FP1_007t" && m.AttackDamage == 4 && m.Health == 4),
            "the Chef's own Egg still hatches into a 4/4 Nerubian while the other Egg survives");
    }

    // [VAC_321] 7-mana 2/10 Neutral Legendary Elemental:
    // Battlecry: Shuffle 5 Eruptions into your deck. At the end of your turn, upgrade your Eruptions.
    private static void Incindius()
    {
        CheckIdentity("VAC_321", 7, 2, 10);
        Check(Cards.FromId("VAC_321").IsRace(Race.ELEMENTAL), "VAC_321 is an Elemental");
        string eruptionId = "VAC_321t";
        var eruption = Cards.FromId(eruptionId);
        Check(eruption != null && eruption.Implemented && !eruption.Collectible && eruption.Name == "Eruption" &&
            eruption.Type == CardType.SPELL && eruption.Cost == 1 && eruption.Rarity == Rarity.INVALID &&
            (int)eruption.Set == 1905 && eruption[GameTag.CASTSWHENDRAWN] == 1 && eruption[GameTag.SPELL_SCHOOL] == 2 &&
            eruption[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && eruption.Power?.TopdeckTask != null,
            "Eruption is the registered 1-mana Fire Casts-When-Drawn spell token with base script damage 1");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        SetDeck(p); // empty deck so only Eruptions are present
        Core2026Proof.Play(g, p, "VAC_321");
        var incindius = p.BoardZone.Single(m => m.Card.Id == "VAC_321");
        Check(incindius.AttackDamage == 2 && incindius.Health == 10 && incindius.IsRace(Race.ELEMENTAL), "Incindius enters as a 2/10 Elemental");
        Check(p.DeckZone.Count == 5 && p.DeckZone.All(c => c.Card.Id == eruptionId), "Incindius's Battlecry shuffles five Eruptions into the deck");
        Check(p.DeckZone.All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1), "each Eruption starts at 1 damage");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3
        foreach (var e in p.DeckZone.Skip(1).ToArray()) { p.DeckZone.Remove(e); p.SetasideZone.Add(e); }
        Check(p.DeckZone.Count == 1, "fixture: one Eruption left in the deck");
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.Hero.Damage == 1 && croc.Health == 2 && croc.Damage == 1,
            "drawing the Eruption casts it: 1 damage to all enemies (hero takes 1, 2/3 Croc falls to 2 Health)");
        Check(p.DeckZone.Count == 0 && p.HandZone.Count == 0, "the Casts-When-Drawn Eruption leaves the deck and does not remain in hand");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        SetDeck(q);
        Core2026Proof.Play(g2, q, "VAC_321");
        // Put two Yetis on top of the deck so the automatic start-of-turn draws do not trigger the Eruptions while
        // the upgrade clock is being observed.
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        Check(q.DeckZone.Count(c => c.Card.Id == eruptionId) == 5 && q.DeckZone.Where(c => c.Card.Id == eruptionId).All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1),
            "fixture: five 1-damage Eruptions under two Yeti blockers");
        Core2026Proof.End(g2); // end of turn 1: Incindius upgrades
        Check(q.DeckZone.Count(c => c.Card.Id == eruptionId) == 5 && q.DeckZone.Where(c => c.Card.Id == eruptionId).All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2),
            "at the end of the first turn all Eruptions upgrade to 2 damage");
        Core2026Proof.End(g2); // opponent's turn ends -> q turn 2 begins; draws the first Yeti blocker
        Check(q.DeckZone.Count(c => c.Card.Id == eruptionId) == 5 && q.DeckZone.Where(c => c.Card.Id == eruptionId).All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2) &&
            q.DeckZone.Count(c => c.Card.Id == "CS2_182") == 1, "no upgrade happens on the opponent's turn: five 2-damage Eruptions remain");
        Core2026Proof.End(g2); // end of q turn 2: upgrades to 3
        Check(q.DeckZone.Count(c => c.Card.Id == eruptionId) == 5 && q.DeckZone.Where(c => c.Card.Id == eruptionId).All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3),
            "after the second end of turn the Eruptions are upgraded to 3 damage");
        Core2026Proof.End(g2); // opponent's turn ends -> q turn 3 begins; draws the second Yeti blocker
        Check(q.DeckZone.Count(c => c.Card.Id == eruptionId) == 5 && q.DeckZone.Where(c => c.Card.Id == eruptionId).All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3) &&
            q.DeckZone.Count(c => c.Card.Id == "CS2_182") == 0, "during the caster's next turn the Eruptions remain at 3 damage");
        var ogre = Core2026Proof.Summon(q.Opponent, "CS2_200"); // 6/7 Boulderfist Ogre
        var croc2 = Core2026Proof.Summon(q.Opponent, "CS2_120"); // 2/3
        foreach (var e in q.DeckZone.Where(c => c.Card.Id == eruptionId).Skip(1).ToArray()) { q.DeckZone.Remove(e); q.SetasideZone.Add(e); }
        Check(q.DeckZone.Count == 1 && q.DeckZone[0].Card.Id == eruptionId && q.DeckZone[0][GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "fixture: one 3-damage Eruption left in the deck");
        Generic.Draw(q);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.Opponent.Hero.Damage == 3 && croc2.Zone == q.Opponent.GraveyardZone && ogre.Health == 4 && ogre.Damage == 3,
            "the upgraded Eruption deals 3 damage to all enemies: hero 3, 2/3 Croc dies, 6/7 Ogre falls to 4 Health");
    }

    // [VAC_920] 2-mana 2/3 Paladin Epic: After this minion gains Attack, reduce the Cost of the highest Cost card in
    // your hand by (1).
    private static void ServiceAce()
    {
        CheckIdentity("VAC_920", 2, 2, 3);
        Check(Cards.FromId("VAC_920")[GameTag.TRIGGER_VISUAL] == 1, "VAC_920 prints trigger body");
        Check(Cards.FromId("VAC_920e")?.Implemented == true && Cards.FromId("VAC_920e").Name == "Excellent Service",
            "VAC_920e Excellent Service enchantment is registered");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_920");
        var ace = p.BoardZone.Single(m => m.Card.Id == "VAC_920");
        var high = (Minion)Core2026Proof.Add(p, "VAC_527"); // 8-Cost card in hand
        var mid = (Spell)Core2026Proof.Add(p, "VAC_305");   // 5-Cost spell in hand
        var fire = (Spell)Core2026Proof.Add(p, "CS2_029");  // 4-Cost spell in hand
        var low = (Minion)Core2026Proof.Add(p, "CS2_171");  // 1-Cost minion in hand
        Check(high.Cost == 8 && mid.Cost == 5 && fire.Cost == 4 && low.Cost == 1, "fixture: hand Costs are 8, 5, 4 and 1");
        Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_021e"), ace, ace); // +4/+4 -> Attack gain
        Check(ace.AttackDamage == 6 && ace.Health == 7, "fixture: Service Ace is buffed to 6/7 (+4 Attack gained)");
        Check(high.Cost == 7 && high.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_920e") == true,
            "after Service Ace gains Attack, the highest Cost card (8 -> 7) receives VAC_920e Excellent Service");
        Check(mid.Cost == 5 && fire.Cost == 4 && low.Cost == 1, "the other hand cards keep their Costs");
        Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_021e"), ace, ace); // second Attack gain
        Check(ace.AttackDamage == 10 && high.Cost == 6, "a second Attack gain reduces the highest Cost card again (7 -> 6)");
        var boar = Core2026Proof.Summon(p, "CS2_171");
        Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_021e"), boar, boar); // buff another friendly minion
        Check(boar.AttackDamage == 5 && high.Cost == 6 && mid.Cost == 5 && fire.Cost == 4,
            "gaining Attack on another friendly minion does not trigger Service Ace");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_920");
        var ace2 = q.BoardZone.Single(m => m.Card.Id == "VAC_920");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("WORK_021e"), ace2, ace2);
        Check(ace2.AttackDamage == 6 && q.HandZone.Count == 0, "an Attack gain with an empty hand triggers safely with no effect");
    }

    // [VAC_304] 2-mana 2/2 Neutral Common: Battlecry: If you've cast 3 spells while holding this, Discover one of them.
    private static void TidepoolPupil()
    {
        CheckIdentity("VAC_304", 2, 2, 2);
        Check(Cards.FromId("VAC_304")[GameTag.BATTLECRY] == 1, "VAC_304 prints Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var pupil = (Minion)Core2026Proof.Add(p, "VAC_304");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // spell 1
        Core2026Proof.Play(g, p, "CS2_023");                 // spell 2
        Core2026Proof.Play(g, p, "VAC_335");                 // spell 3
        Check(p.HandZone.Contains(pupil), "fixture: Tidepool Pupil is still held in hand after three spells were cast");
        Core2026Proof.PlayEntity(g, p, pupil);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "after 3 spells cast while holding it, Tidepool Pupil opens a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        var expected = new[] { "CS2_023", "CS2_029", "VAC_335" }.OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Check(offers.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(expected),
            "the Discover offers exactly the three spells cast while holding Tidepool Pupil; got " + string.Join(",", offers.Select(c => c.Id)));
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Tidepool Pupil Discover pick accepted");
        Check(p.HandZone.Any(c => c.Id == picked && c.Card.Id == offers[0].Id), "the chosen spell enters hand");
        Check(p.Choice == null, "the Discover choice closes after picking");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var pupil2 = (Minion)Core2026Proof.Add(q, "VAC_304");
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_023");
        Core2026Proof.PlayEntity(g2, q, pupil2);
        Check(q.Choice == null && q.BoardZone.Any(m => m.Card.Id == "VAC_304"), "with only 2 spells cast while holding it, Tidepool Pupil opens no Discover choice");

        var g3 = NewGame(CardClass.MAGE);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_029", r.Opponent.Hero);
        Core2026Proof.Play(g3, r, "CS2_023");
        Core2026Proof.Play(g3, r, "VAC_335");
        var pupil3 = (Minion)Core2026Proof.Add(r, "VAC_304"); // enters hand only after the three casts
        Core2026Proof.PlayEntity(g3, r, pupil3);
        Check(r.Choice == null && r.BoardZone.Any(m => m.Card.Id == "VAC_304"), "spells cast before Tidepool Pupil entered hand are not counted");
    }

    // [VAC_945] 6-mana 4/4 Warlock Legendary: Battlecry: If you've taken 8 damage on your turns, summon Ourobos.
    private static void PartyPlannerVona()
    {
        CheckIdentity("VAC_945", 6, 4, 4);
        Check(Cards.FromId("VAC_945")[GameTag.BATTLECRY] == 1, "VAC_945 prints Battlecry");
        var ourobosCard = Cards.FromId("VAC_945t");
        Check(ourobosCard != null && ourobosCard.Implemented && !ourobosCard.Collectible && ourobosCard.Name == "Ourobos, World Serpent" &&
            ourobosCard.Type == CardType.MINION && ourobosCard.Cost == 8 && ourobosCard.ATK == 8 && ourobosCard.Health == 8 &&
            ourobosCard.Class == CardClass.WARLOCK && ourobosCard.Rarity == Rarity.INVALID && ourobosCard.IsRace(Race.BEAST) &&
            ourobosCard[GameTag.TAUNT] == 1 && ourobosCard.Deathrattle, "VAC_945t Ourobos is the registered 8/8 Taunt Beast token");
        Check(Cards.FromId("VAC_945e")?.Implemented == true && Cards.FromId("VAC_945e").Name == "Necessary Expenditures",
            "VAC_945e Necessary Expenditures enchantment is registered");

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var handYeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        DamageOwnHero(g, p, 4);
        DamageOwnHero(g, p, 4); // 8 damage taken on the controller's own turn
        Check(p.Hero.Damage == 8, "fixture: the hero has taken 8 damage during their own turn");
        Core2026Proof.Play(g, p, "VAC_945");
        var vona = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_945");
        var ourobos = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_945t");
        Check(vona != null && vona.AttackDamage == 4 && vona.Health == 4, "Vona enters as a 4/4");
        Check(ourobos != null && ourobos.AttackDamage == 8 && ourobos.Health == 8 && ourobos.HasTaunt && ourobos.Controller == p,
            "after 8 damage taken on your turns, Vona's Battlecry summons Ourobos as an 8/8 Taunt");
        Core2026Proof.Kill(g, ourobos);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Contains(handYeti) && handYeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_945e") == true,
            "Ourobos's Deathrattle gives the minion in hand VAC_945e Necessary Expenditures");
        Core2026Proof.PlayEntity(g, p, handYeti);
        g.DeathProcessingAndAuraUpdate();
        var playedYeti = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(playedYeti != null, "fixture: the enchanted Yeti is played onto the board");
        Core2026Proof.Kill(g, playedYeti);
        g.DeathProcessingAndAuraUpdate();
        var revived = p.BoardZone.SingleOrDefault(m => m.Card.Id == "VAC_945t");
        Check(revived != null && revived.AttackDamage == 8 && revived.Health == 8 && revived.HasTaunt,
            "when the enchanted Yeti dies, its granted Deathrattle summons a fresh 8/8 Taunt Ourobos");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        DamageOwnHero(g2, q, 4); // own turn: counts
        Core2026Proof.End(g2);
        DamageOwnHero(g2, q, 4); // opponent's turn: does not count
        Core2026Proof.End(g2);
        Check(q.Hero.Damage == 8, "fixture: the hero has taken 8 total damage, 4 on their own turn and 4 on the opponent's turn");
        Core2026Proof.Play(g2, q, "VAC_945");
        Check(q.BoardZone.Any(m => m.Card.Id == "VAC_945") && !q.BoardZone.Any(m => m.Card.Id == "VAC_945t"),
            "damage taken on the opponent's turn does not count: only 4 on your own turns, so Vona does not summon Ourobos");
        DamageOwnHero(g2, q, 4); // now 8 on own turns
        Core2026Proof.Play(g2, q, "VAC_945");
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_945t") == 1 && q.BoardZone.Count(m => m.Card.Id == "VAC_945") == 2,
            "after reaching 8 damage on your own turns, a second Vona summons Ourobos");
    }

    // [VAC_955] 3-mana 3/3 Neutral Legendary Dragon: Battlecry: Get a 2-Cost Cheese that summons three 1-Cost minions.
    // It upgrades each turn.
    private static void Gorgonzormu()
    {
        CheckIdentity("VAC_955", 3, 3, 3);
        Check(Cards.FromId("VAC_955").IsRace(Race.DRAGON) && Cards.FromId("VAC_955")[GameTag.BATTLECRY] == 1, "VAC_955 prints Dragon Battlecry");
        string cheeseId = "VAC_955t";
        var cheeseCard = Cards.FromId(cheeseId);
        Check(cheeseCard != null && cheeseCard.Implemented && !cheeseCard.Collectible && cheeseCard.Name == "Delicious Cheese" &&
            cheeseCard.Type == CardType.SPELL && cheeseCard.Cost == 2 && cheeseCard.Class == CardClass.NEUTRAL &&
            cheeseCard.Rarity == Rarity.INVALID && (int)cheeseCard.Set == 1905 && cheeseCard[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "Delicious Cheese is the registered 2-Cost Neutral spell token with initial 1-Cost minion value");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_955");
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_955" && m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.DRAGON)),
            "Gorgonzormu enters as a 3/3 Dragon");
        var cheese = (Spell)p.HandZone.Single(c => c.Card.Id == cheeseId);
        Check(p.HandZone.Count == 1 && cheese.Cost == 2 && cheese[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1,
            "Battlecry adds one 2-Cost Delicious Cheese with minion value 1 to hand");
        Core2026Proof.PlayEntity(g, p, cheese);
        Check(p.UsedMana == 2, "the fresh Cheese costs 2 Mana");
        var fresh = p.BoardZone.Where(m => m.Card.Id != "VAC_955").ToArray();
        Check(fresh.Length == 3 && fresh.All(m => m.Card.Type == CardType.MINION && m.Card.Cost == 1 && m.Card.Implemented && m.Controller == p),
            "casting the fresh Cheese summons three implemented 1-Cost minions");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_955");
        var cheese2 = (Spell)q.HandZone.Single(c => c.Card.Id == cheeseId);
        Check(cheese2.Cost == 2 && cheese2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "fixture: fresh Cheese is 2-Cost with 1-Cost minion value");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // start of the controller's next turn
        Check(cheese2.Zone == q.HandZone && cheese2.Cost == 3 && cheese2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "at the start of the next turn the Cheese in hand upgrades: 3-Cost with 2-Cost minions");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Check(cheese2.Cost == 4 && cheese2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "at the start of the following turn it upgrades again: 4-Cost with 3-Cost minions");
        Core2026Proof.PlayEntity(g2, q, cheese2);
        Check(q.UsedMana == 4, "the upgraded Cheese costs 4 Mana");
        var upgraded = q.BoardZone.Where(m => m.Card.Id != "VAC_955").ToArray();
        Check(upgraded.Length == 3 && upgraded.All(m => m.Card.Type == CardType.MINION && m.Card.Cost == 3 && m.Card.Implemented && m.Controller == q),
            "casting the upgraded Cheese summons three implemented 3-Cost minions");
    }

    // [VAC_511] 5-mana 3/5 Druid Rare Dragon: Dormant for 2 turns. While Dormant, summon a 3/5 Dragon with Taunt at the
    // end of your turn.
    private static void DozingDragon()
    {
        CheckIdentity("VAC_511", 5, 3, 5);
        Check(Cards.FromId("VAC_511").IsRace(Race.DRAGON), "VAC_511 is a Dragon");
        Check(Cards.FromId("VAC_511e")?.Implemented == true && Cards.FromId("VAC_511e").Name == "Oversleeping", "VAC_511e Oversleeping while-dormant actor is registered");
        Check(Cards.FromId("VAC_511e2")?.Implemented == true && Cards.FromId("VAC_511e2").Name == "Sleepy", "VAC_511e2 Sleepy timed-dormant helper is registered");
        var token = Cards.FromId("VAC_511t");
        Check(token != null && token.Implemented && !token.Collectible && token.Name == "Restless Whelp" && token.Type == CardType.MINION &&
            token.Cost == 4 && token.ATK == 3 && token.Health == 5 && token.Class == CardClass.DRUID && token.Rarity == Rarity.INVALID &&
            token.IsRace(Race.DRAGON) && token[GameTag.TAUNT] == 1, "VAC_511t Restless Whelp is the registered 3/5 Taunt Dragon token");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_511");
        var dragon = p.BoardZone.Single(m => m.Card.Id == "VAC_511");
        Check(dragon.IsDormant && dragon.Zone == p.BoardZone && dragon.AttackDamage == 3 && dragon.Health == 5,
            "Dozing Dragon enters play Dormant as a 3/5");
        Check(DormantRules.TurnsRemaining(dragon) == 2, "Dozing Dragon starts Dormant with 2 turns remaining");
        Core2026Proof.End(g); // end of turn 1: while-dormant listener summons a Whelp
        g.DeathProcessingAndAuraUpdate();
        var whelps = p.BoardZone.Where(m => m.Card.Id == "VAC_511t").ToArray();
        Check(whelps.Length == 1 && whelps[0].AttackDamage == 3 && whelps[0].Health == 5 && whelps[0].HasTaunt && whelps[0].Controller == p,
            "at the end of the controller's turn while Dormant, a 3/5 Taunt Restless Whelp is summoned");
        Check(dragon.IsDormant && DormantRules.TurnsRemaining(dragon) == 2, "after the first end of turn the Dragon is still Dormant with 2 turns remaining");
        Core2026Proof.End(g); // opponent turn ends -> controller's next turn starts: 2 -> 1
        g.DeathProcessingAndAuraUpdate();
        Check(dragon.IsDormant && DormantRules.TurnsRemaining(dragon) == 1, "after the controller's next turn starts, 1 Dormant turn remains");
        Core2026Proof.End(g); // end of controller's second turn: second Whelp
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count(m => m.Card.Id == "VAC_511t") == 2 &&
            p.BoardZone.Where(m => m.Card.Id == "VAC_511t").All(m => m.AttackDamage == 3 && m.Health == 5 && m.HasTaunt),
            "a second 3/5 Taunt Whelp is summoned at the end of the next turn while still Dormant");
        Check(dragon.IsDormant && DormantRules.TurnsRemaining(dragon) == 1, "the Dragon is still Dormant with 1 turn remaining after the second summon");
        Core2026Proof.End(g); // opponent turn ends -> controller's following turn starts: awaken
        g.DeathProcessingAndAuraUpdate();
        Check(!dragon.IsDormant && dragon.Zone == p.BoardZone && dragon.AttackDamage == 3 && dragon.Health == 5 && dragon.Damage == 0,
            "at the start of the controller's following turn Dozing Dragon awakens at full 3/5 stats");
        Check(p.BoardZone.Count(m => m.Card.Id == "VAC_511t") == 2, "the two Restless Whelps remain in play after awakening");
        Core2026Proof.End(g); // end of the awakened turn: no further Whelp
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count(m => m.Card.Id == "VAC_511t") == 2, "after awakening, no further Restless Whelps are summoned at end of turn");
    }

    // [VAC_415] 7-mana 4/5 Hunter Legendary Beast: Battlecry: Repeat each card you played last turn.
    private static void Sasquawk()
    {
        CheckIdentity("VAC_415", 7, 4, 5);
        Check(Cards.FromId("VAC_415").IsRace(Race.BEAST) && Cards.FromId("VAC_415")[GameTag.BATTLECRY] == 1, "VAC_415 prints Beast Battlecry");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_023"); // turn 1: Arcane Intellect draws 2 cards
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 2, "fixture: Arcane Intellect drew 2 cards on turn 1");
        Core2026Proof.Play(g, p, "CS2_182"); // turn 1: plain 4/5 Yeti
        Check(p.BoardZone.Count == 1 && p.HandZone.Count == 2, "fixture: a Yeti was played on turn 1");
        Core2026Proof.End(g); // end of turn 1
        Check(p.BoardZone.Count == 1 && p.HandZone.Count == 2, "fixture: at the end of turn 1 nothing has been repeated yet");
        Core2026Proof.End(g); // opponent's turn ends -> controller's turn 2 begins (automatic draw)
        g.DeathProcessingAndAuraUpdate();
        Check(g.Turn == 3 && p.HandZone.Count == 3, "fixture: turn 2 begins and the automatic draw makes hand size 3");
        Core2026Proof.Play(g, p, "VAC_415");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_415" && m.AttackDamage == 4 && m.Health == 5), "Sasquawk enters as a 4/5 Beast");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 2 &&
            p.BoardZone.Where(m => m.Card.Id == "CS2_182").All(m => m.AttackDamage == 4 && m.Health == 5),
            "last turn's Yeti was repeated: a fresh 4/5 Yeti is summoned alongside the original");
        Check(p.HandZone.Count == 5, "last turn's Arcane Intellect was repeated: it drew 2 more cards (hand 3 -> 5)");
        Check(p.BoardZone.Count == 3, "Sasquawk plus the original and repeated Yeti are on the board");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_946"); // turn 1: Terrible Chef + its Nerubian Egg
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_946") == 1 && q.BoardZone.Count(m => m.Card.Id == "FP1_007") == 1,
            "fixture: Terrible Chef summoned its 0/2 Egg on turn 1");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // turn 2 begins
        Core2026Proof.Play(g2, q, "VAC_415");
        g2.DeathProcessingAndAuraUpdate();
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_946") == 2 && q.BoardZone.Count(m => m.Card.Id == "FP1_007") == 2,
            "repeating last turn's Terrible Chef runs its Battlecry again: a second Chef and a second 0/2 Nerubian Egg are summoned");
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_415") == 1 && q.BoardZone.Count == 5,
            "Sasquawk plus two Chefs and two Eggs are on the board");
        Check(q.BoardZone.Any(m => m.Card.Id == "VAC_415" && m.AttackDamage == 4 && m.Health == 5), "Sasquawk is a 4/5");
    }

    // [VAC_961] 2-mana 1/1 Hunter Common Beast: Battlecry: Repeat the last 1-Cost card you played.
    private static void PetParrot()
    {
        CheckIdentity("VAC_961", 2, 1, 1);
        Check(Cards.FromId("VAC_961").IsRace(Race.BEAST) && Cards.FromId("VAC_961")[GameTag.BATTLECRY] == 1, "VAC_961 prints Beast Battlecry");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_171"); // 1-Cost Boar, earlier
        Core2026Proof.Play(g, p, "VAC_335"); // 1-Cost Petty Theft, the LAST 1-Cost card played
        Core2026Proof.Play(g, p, "CS2_182"); // later 4-Cost Yeti does not change the last 1-Cost card
        Check(p.HandZone.Count == 2 && p.BoardZone.Count(m => m.Card.Id == "CS2_171") == 1, "fixture: Boar and Yeti on board, two spells in hand from Petty Theft");
        Core2026Proof.Play(g, p, "VAC_961");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_961" && m.AttackDamage == 1 && m.Health == 1), "Pet Parrot enters as a 1/1 Beast");
        Check(p.HandZone.Count == 4 && p.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card.Cost == 1 && c.Card.Class != CardClass.HUNTER && c.Card.Class != CardClass.NEUTRAL),
            "the last 1-Cost card was Petty Theft: repeating it adds two more 1-Cost other-class spells (hand 2 -> 4)");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_171") == 1, "the earlier Boar is not repeated: only the last 1-Cost card (Petty Theft) is");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "VAC_335"); // 1-Cost spell, earlier
        Core2026Proof.Play(g2, q, "CS2_171"); // 1-Cost Boar, the LAST 1-Cost card played
        Core2026Proof.Play(g2, q, "CS2_182"); // 4-Cost Yeti played afterwards
        int handBefore = q.HandZone.Count;
        Core2026Proof.Play(g2, q, "VAC_961");
        g2.DeathProcessingAndAuraUpdate();
        Check(q.BoardZone.Count(m => m.Card.Id == "CS2_171") == 2 && q.BoardZone.Where(m => m.Card.Id == "CS2_171").All(m => m.AttackDamage == 1 && m.Health == 1),
            "the last 1-Cost card was Stonetusk Boar: repeating it summons a second 1/1 Boar");
        Check(q.HandZone.Count == handBefore && handBefore == 2, "repeating a plain minion does not change the hand (two Petty Theft spells remain)");
        Check(q.BoardZone.Count(m => m.Card.Id == "VAC_961") == 1 && q.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1,
            "Pet Parrot and the later 4-Cost Yeti are also on the board");

        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_182"); // no 1-Cost card has been played
        Core2026Proof.Play(g3, r, "VAC_961");
        g3.DeathProcessingAndAuraUpdate();
        Check(r.BoardZone.Count == 2 && r.BoardZone.Count(m => m.Card.Id == "VAC_961") == 1 && r.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1 && r.HandZone.Count == 0,
            "with no 1-Cost card played yet, Pet Parrot repeats nothing");
    }

    // [VAC_333] 4-mana 4/4 Rogue Rare Pirate: Battlecry: Replay the last card you played from another class.
    private static void ConnivingConman()
    {
        CheckIdentity("VAC_333", 4, 4, 4);
        Check(Cards.FromId("VAC_333").IsRace(Race.PIRATE) && Cards.FromId("VAC_333")[GameTag.BATTLECRY] == 1, "VAC_333 prints Pirate Battlecry");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_032"); // Mage Flamestrike (7 Mana): 5 damage to all enemy minions
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.Zone == p.Opponent.GraveyardZone, "fixture: a 5-damage Flamestrike from another class killed the enemy Yeti");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Play(g, p, "VAC_333");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_333" && m.AttackDamage == 4 && m.Health == 4 && m.IsRace(Race.PIRATE)),
            "Conniving Conman enters as a 4/4 Pirate");
        Check(croc.Zone == p.Opponent.GraveyardZone && p.Opponent.BoardZone.Count == 0,
            "Conniving Conman replays the last other-class card (Mage Flamestrike), killing the new 2/3 Croc");
        Check(p.HandZone.Count == 0, "replaying the spell does not add cards to hand");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        var croc1 = Core2026Proof.Summon(q.Opponent, "CS2_120");
        Core2026Proof.Play(g2, q, "CS2_032"); // other-class card, earlier
        g2.DeathProcessingAndAuraUpdate();
        Check(croc1.Zone == q.Opponent.GraveyardZone, "fixture: the first Croc died to Flamestrike");
        var croc2 = Core2026Proof.Summon(q.Opponent, "CS2_120");
        Core2026Proof.Play(g2, q, "VAC_335"); // Rogue card played later: must be skipped
        Check(q.HandZone.Count == 2, "fixture: the Rogue Petty Theft added two spells to hand");
        Core2026Proof.Play(g2, q, "VAC_333");
        g2.DeathProcessingAndAuraUpdate();
        Check(croc2.Zone == q.Opponent.GraveyardZone && q.Opponent.BoardZone.Count == 0,
            "the later Rogue card is skipped: the last card from another class is still the Mage Flamestrike, which kills the second Croc");
        Check(q.HandZone.Count == 2, "replaying the Mage spell does not alter the two spells in hand");

        var g3 = NewGame(CardClass.ROGUE);
        var r = g3.Player1;
        var croc3 = Core2026Proof.Summon(r.Opponent, "CS2_120");
        Core2026Proof.Play(g3, r, "CS2_182"); // Neutral Yeti only
        Core2026Proof.Play(g3, r, "VAC_333");
        g3.DeathProcessingAndAuraUpdate();
        Check(croc3.Zone == r.Opponent.BoardZone && croc3.Health == 3 && croc3.Damage == 0,
            "when only Neutral cards were played there is no other-class card to replay: the enemy Croc survives untouched");
        Check(r.BoardZone.Count(m => m.Card.Id == "VAC_333") == 1 && r.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1,
            "Conniving Conman enters without replaying the Neutral Yeti");
    }

    // [VAC_406] 4-mana 3/5 Neutral Common Taunt: Deathrattle: ALL other minions fall asleep.
    private static void SleepyResident()
    {
        CheckIdentity("VAC_406", 4, 3, 5);
        Check(Cards.FromId("VAC_406")[GameTag.TAUNT] == 1 && Cards.FromId("VAC_406").Deathrattle, "VAC_406 prints Taunt and Deathrattle");

        // A: dies during the opponent's turn — opponent's awake minions fall asleep
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Play(g, p, "VAC_406");
        var sleepy = p.BoardZone.Single(m => m.Card.Id == "VAC_406");
        Check(sleepy.HasTaunt && sleepy.AttackDamage == 3 && sleepy.Health == 5, "Sleepy Resident enters as a 3/5 Taunt");
        var friendlyYeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyOgre = Core2026Proof.Summon(q, "CS2_200"); // 6/7
        var enemyCroc = Core2026Proof.Summon(q, "CS2_120"); // 2/3
        Core2026Proof.End(g); // opponent's turn begins: their minions wake up
        Check(g.CurrentPlayer == q && !enemyOgre.IsExhausted && !enemyCroc.IsExhausted,
            "fixture: opponent's minions are awake at the start of their turn");
        Check(friendlyYeti.IsExhausted, "fixture: the friendly Yeti summoned last turn is still exhausted during the opponent's turn");
        Core2026Proof.Kill(g, sleepy);
        g.DeathProcessingAndAuraUpdate();
        Check(sleepy.Zone == p.GraveyardZone, "fixture: Sleepy Resident dies during the opponent's turn");
        Check(enemyOgre.IsExhausted && enemyCroc.IsExhausted,
            "Sleepy Resident's Deathrattle puts ALL other minions to sleep: the opponent's ready Ogre and Croc become exhausted");
        Check(friendlyYeti.IsExhausted, "the friendly Yeti is also exhausted");
        Check(!enemyOgre.IsDead && !enemyCroc.IsDead && enemyOgre.Health == 7 && enemyCroc.Health == 3, "falling asleep does not damage the minions");
        Core2026Proof.End(g); // controller's turn begins: their minions wake up
        Check(g.CurrentPlayer == p && !friendlyYeti.IsExhausted,
            "at the start of the controller's next turn their friendly minions wake up and are ready");
        Check(enemyOgre.IsExhausted && enemyCroc.IsExhausted, "the opponent's minions stay asleep until their own next turn begins");

        // B: dies during the controller's turn — the other friendly ready minion falls asleep too
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var q2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, "VAC_406");
        var sleepy2 = p2.BoardZone.Single(m => m.Card.Id == "VAC_406");
        var friendlyYeti2 = Core2026Proof.Summon(p2, "CS2_182");
        var enemyOgre2 = Core2026Proof.Summon(q2, "CS2_200");
        Core2026Proof.End(g2); // opponent's turn begins: enemy Ogre awake
        Core2026Proof.End(g2); // controller's second turn begins: friendly Yeti awake
        Check(g2.CurrentPlayer == p2 && !friendlyYeti2.IsExhausted && !enemyOgre2.IsExhausted,
            "fixture: the friendly Yeti and the enemy Ogre are both awake during the controller's second turn");
        Core2026Proof.Kill(g2, sleepy2);
        g2.DeathProcessingAndAuraUpdate();
        Check(friendlyYeti2.IsExhausted && enemyOgre2.IsExhausted,
            "when Sleepy Resident dies on its controller's turn, the other friendly minion and the enemy minion both fall asleep");
        Core2026Proof.End(g2); // opponent's next turn begins: their Ogre wakes up
        Check(g2.CurrentPlayer == q2 && !enemyOgre2.IsExhausted && friendlyYeti2.IsExhausted,
            "at the start of the opponent's turn their Ogre wakes up while the friendly Yeti remains exhausted until its controller's next turn");
    }

    // [VAC_407] 3-mana 3/3 Hunter Epic Beast: Battlecry: Repeat the last spell you cast at an enemy (at a random enemy if possible).
    private static void ChattyMacaw()
    {
        CheckIdentity("VAC_407", 3, 3, 3);
        Check(Cards.FromId("VAC_407").IsRace(Race.BEAST) && Cards.FromId("VAC_407")[GameTag.BATTLECRY] == 1, "VAC_407 prints Beast Battlecry");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_029", enemyYeti); // Fireball at enemy Yeti
        g.DeathProcessingAndAuraUpdate();
        Check(enemyYeti.Zone == p.Opponent.GraveyardZone, "fixture: Fireball cast at the enemy Yeti killed it");
        Core2026Proof.Play(g, p, "CS2_023"); // later non-targeted spell must not replace the last enemy-targeted spell
        g.DeathProcessingAndAuraUpdate();
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "VAC_407");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_407" && m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.BEAST)),
            "Chatty Macaw enters as a 3/3 Beast");
        Check(p.Opponent.Hero.Damage == 6 && p.Opponent.BoardZone.Count == 0,
            "Chatty Macaw repeats the last spell cast at an enemy (Fireball): with no enemy minions left it hits the enemy hero for 6");
        Check(p.HandZone.Count == handBefore, "repeating the spell does not add cards to hand");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var friendlyYeti = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(g2, q, "CS2_029", friendlyYeti); // Fireball at a friendly character
        g2.DeathProcessingAndAuraUpdate();
        Check(friendlyYeti.Zone == q.GraveyardZone, "fixture: Fireball was cast at a friendly Yeti");
        Core2026Proof.Play(g2, q, "VAC_407");
        g2.DeathProcessingAndAuraUpdate();
        Check(q.Opponent.Hero.Damage == 0 && q.Opponent.BoardZone.Count == 0,
            "a spell cast at a friendly character is not repeated at the enemy: the enemy hero takes no damage");

        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_023"); // only a non-targeted spell
        g3.DeathProcessingAndAuraUpdate();
        int hand3 = r.HandZone.Count;
        Core2026Proof.Play(g3, r, "VAC_407");
        g3.DeathProcessingAndAuraUpdate();
        Check(r.Opponent.Hero.Damage == 0 && r.Opponent.BoardZone.Count == 0 && r.HandZone.Count == hand3,
            "with no spell cast at an enemy, Chatty Macaw repeats nothing");

        var g4 = NewGame(CardClass.HUNTER);
        var s = g4.Player1;
        var targetA = Core2026Proof.Summon(s.Opponent, "CS2_182");
        Core2026Proof.Play(g4, s, "VAC_526", targetA); // Char: 7 damage to a minion (minion-only target)
        g4.DeathProcessingAndAuraUpdate();
        Check(targetA.Zone == s.Opponent.GraveyardZone, "fixture: Char cast at the enemy Yeti killed it");
        var remaining = Core2026Proof.Summon(s.Opponent, "CS2_182");
        Core2026Proof.Play(g4, s, "VAC_407");
        g4.DeathProcessingAndAuraUpdate();
        Check(remaining.Zone == s.Opponent.GraveyardZone && s.Opponent.Hero.Damage == 0,
            "with an enemy minion present, the repeated minion-only spell is aimed at a random enemy if possible: the enemy Yeti dies and the enemy hero takes no damage");
    }

    // [VAC_443] 5-mana 4/4 Mage Rare Beast: Battlecry: The next spell you draw is Cast When Drawn.
    private static void Surfalopod()
    {
        CheckIdentity("VAC_443", 5, 4, 4);
        Check(Cards.FromId("VAC_443").IsRace(Race.BEAST) && Cards.FromId("VAC_443")[GameTag.BATTLECRY] == 1, "VAC_443 prints Beast Battlecry");
        Check(Cards.FromId("VAC_443e")?.Implemented == true && Cards.FromId("VAC_443e").Name == "Ride the Wave" &&
            Cards.FromId("VAC_443e").Class == CardClass.MAGE, "VAC_443e Ride the Wave enchantment is registered");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        SetDeck(p, "CS2_032", "CS2_032", "CS2_182"); // bottom Flamestrike, middle Flamestrike, top Yeti
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_443");
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_443" && m.AttackDamage == 4 && m.Health == 4 && m.IsRace(Race.BEAST)),
            "Surfalopod enters as a 4/4 Beast");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_443e") == true,
            "Battlecry attaches VAC_443e Ride the Wave to the controller");
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate(); // draws top Yeti: non-spell leaves the buff
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182" &&
            p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_443e") == true,
            "drawing a minion does not consume Ride the Wave");
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate(); // draws Flamestrike: auto-casts; replacement drawn normally
        Check(enemyYeti.Zone == p.Opponent.GraveyardZone,
            "drawing a spell while Ride the Wave is active casts it automatically: Flamestrike deals 5 to enemy minions and kills the 4/5 Yeti");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_443e") != true, "Ride the Wave is consumed by the first spell drawn");
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == "CS2_032") == 1 && p.HandZone.Count(c => c.Card.Id == "CS2_182") == 1,
            "the auto-cast Flamestrike does not stay in hand; the replacement draw is the next Flamestrike, which stays in hand alongside the Yeti");
        Check(p.DeckZone.Count == 0, "the deck is empty after the replacement draw");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        SetDeck(q, "CS2_032");
        var croc = Core2026Proof.Summon(q.Opponent, "CS2_120");
        Generic.Draw(q);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Any(c => c.Card.Id == "CS2_032") && croc.Zone == q.Opponent.BoardZone && croc.Health == 3,
            "without Ride the Wave a drawn spell stays in hand and is not cast");
    }

    // [VAC_408] 2-mana Hunter Rare spell: Discover a minion from your deck. Give all copies of it +2/+1 (wherever they are).
    private static void Birdwatching()
    {
        CheckIdentity("VAC_408", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("VAC_408e")?.Implemented == true && Cards.FromId("VAC_408e").Name == "A Bird in the Hand",
            "VAC_408e A Bird in the Hand enchantment is registered");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        SetDeck(p, "CS2_182"); // the only minion in the deck: one Yeti
        var handYeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        var handCroc = (Minion)Core2026Proof.Add(p, "CS2_120");
        var boardYeti = Core2026Proof.Summon(p, "CS2_182");
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 5 && boardYeti.AttackDamage == 4 && boardYeti.Health == 5,
            "fixture: the hand and battlefield Yetis are 4/5");
        Core2026Proof.Play(g, p, "VAC_408");
        Check(p.Choice != null && p.Choice.Choices.Count == 1, "Birdwatching opens a Discover choice over the one minion in the deck");
        Check(g.IdEntityDic[p.Choice.Choices[0]].Card.Id == "CS2_182", "the only offered minion is the Yeti from the deck");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Check(p.Choice == null && !g.Resolution.HasSuspendedEffect, "Birdwatching Discover pick accepted and the spell recipe settles");
        var deckYeti = (Minion)p.DeckZone.Single(c => c.Card.Id == "CS2_182");
        Check(p.DeckZone.Count == 1 && deckYeti.Zone == p.DeckZone, "the chosen Yeti stays in the deck: Discover only selects it");
        Check(handYeti.AttackDamage == 6 && handYeti.Health == 6 && handYeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_408e") == true,
            "the hand copy of the Yeti gets +2/+1 (4/5 -> 6/6) through VAC_408e");
        Check(boardYeti.AttackDamage == 6 && boardYeti.Health == 6 && boardYeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_408e") == true,
            "the battlefield Yeti gets +2/+1 (4/5 -> 6/6)");
        Check(deckYeti.AttackDamage == 6 && deckYeti.Health == 6 && deckYeti.AppliedEnchantments?.Any(e => e.Card.Id == "VAC_408e") == true,
            "the Yeti in the deck gets +2/+1 (4/5 -> 6/6)");
        Check(handCroc.AttackDamage == 2 && handCroc.Health == 3 && handCroc.AppliedEnchantments == null,
            "the Croc in hand is a different card identity and keeps its 2/3 stats");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        SetDeck(q, "CS2_182", "CS2_182"); // two copies in the deck
        Core2026Proof.Play(g2, q, "VAC_408");
        Check(q.Choice != null && q.Choice.Choices.Count >= 1, "with two Yetis in the deck Birdwatching opens a Discover choice");
        PlayerDecisionProof.Answer(g2, q.Choice.Choices[0]);
        Check(q.Choice == null && !g2.Resolution.HasSuspendedEffect, "second Birdwatching pick accepted");
        Check(q.DeckZone.Count == 2 && q.DeckZone.Where(c => c.Card.Id == "CS2_182")
            .All(c => c.AppliedEnchantments?.Count(e => e.Card.Id == "VAC_408e") == 1),
            "all copies of the chosen minion in the deck are buffed with VAC_408e, including the unchosen duplicate");
    }

    // [VAC_420] 4-mana 4/4 Priest Legendary: Battlecry: Get two Fortunes that are copies of the top card of your deck.
    private static void NarainSoothfancy()
    {
        CheckIdentity("VAC_420", 4, 4, 4);
        Check(Cards.FromId("VAC_420")[GameTag.BATTLECRY] == 1, "VAC_420 prints Battlecry");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        SetDeck(p, "CS2_120", "CS2_182"); // bottom Croc, top Yeti
        Core2026Proof.Play(g, p, "VAC_420");
        var copies = p.HandZone.OfType<Minion>().ToArray();
        Check(copies.Length == 2 && copies.All(c => c.Card.Id == "CS2_182" && c.AttackDamage == 4 && c.Health == 5 && c.Controller == p),
            "Narain adds two copies of the top card of the deck (4/5 Yeti) to hand");
        Check(copies[0].Id != copies[1].Id, "the two Fortunes are distinct card entities");
        Check(p.DeckZone.Count == 2 && p.DeckZone[0].Card.Id == "CS2_120" && p.DeckZone[1].Card.Id == "CS2_182",
            "the deck is unchanged: the top Yeti and bottom Croc remain in the deck");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        SetDeck(q, "CS2_182", "CS2_029"); // bottom Yeti, top Fireball
        Core2026Proof.Play(g2, q, "VAC_420");
        Check(q.HandZone.Count == 2 && q.HandZone.All(c => c.Card.Id == "CS2_029" && c.Card.Type == CardType.SPELL && c.Cost == 4),
            "when the top card is a spell (Fireball), Narain adds two copies of that spell to hand");
        Check(q.DeckZone.Count == 2 && q.DeckZone[1].Card.Id == "CS2_029", "the top Fireball stays in the deck");

        var g3 = NewGame(CardClass.PRIEST);
        var r = g3.Player1;
        SetDeck(r);
        Core2026Proof.Play(g3, r, "VAC_420");
        Check(r.HandZone.Count == 0 && r.BoardZone.Any(m => m.Card.Id == "VAC_420"), "with an empty deck Narain's Battlecry adds nothing");
    }

    // [WORK_026] 3-mana Mage Rare Fire spell: Draw 3 cards and light them on fire. In 3 turns, any still in hand are destroyed!
    private static void Burndown()
    {
        CheckIdentity("WORK_026", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_026")[GameTag.SPELL_SCHOOL] == 2, "WORK_026 is a Fire spell");
        Check(Cards.FromId("WORK_026e2")?.Implemented == true && Cards.FromId("WORK_026e2").Name == "This is Fine",
            "WORK_026e2 on-fire marker is registered");
        Check(Cards.FromId("WORK_026e3")?.Implemented == true && Cards.FromId("WORK_026e3").Name == "Engulfed in Flame",
            "WORK_026e3 Engulfed in Flame timer is registered");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182"); // seven Yetis
        Core2026Proof.Play(g, p, "WORK_026");
        g.DeathProcessingAndAuraUpdate();
        var lit = p.HandZone.ToArray();
        Check(lit.Length == 3 && lit.All(c => c.Card.Id == "CS2_182"), "Burndown draws 3 cards: three Yetis in hand");
        Check(lit.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e2") == true &&
            c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e3") == true),
            "all three drawn cards are lit on fire: on-fire marker and burning timer attached");
        Check(lit.All(c => c.AppliedEnchantments.First(e => e.Card.Id == "WORK_026e3")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3),
            "each burning timer starts at 3 turns");
        Check(p.DeckZone.Count == 4, "4 cards remain in the deck after drawing 3");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // controller's next turn starts
        g.DeathProcessingAndAuraUpdate();
        Check(lit.All(c => c.Zone == p.HandZone) && lit.All(c => c.AppliedEnchantments.First(e => e.Card.Id == "WORK_026e3")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2),
            "after one controller turn start the lit cards remain in hand with timers at 2 turns");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // controller's following turn starts
        g.DeathProcessingAndAuraUpdate();
        Check(lit.All(c => c.Zone == p.HandZone) && lit.All(c => c.AppliedEnchantments.First(e => e.Card.Id == "WORK_026e3")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1),
            "after the second controller turn start they remain in hand with timers at 1 turn");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // third controller turn start: timers expire
        g.DeathProcessingAndAuraUpdate();
        Check(lit.All(c => c.Zone == p.GraveyardZone), "after the third controller turn start the still-held lit cards are destroyed");
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "CS2_182" && c.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e3") != true),
            "the three unlit cards drawn at the start of those turns remain in hand");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        SetDeck(q, "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182"); // five Yetis
        Core2026Proof.Play(g2, q, "WORK_026");
        var lit2 = q.HandZone.ToArray();
        Check(lit2.Length == 3, "fixture: three lit Yetis in hand");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // controller's next turn starts
        g2.DeathProcessingAndAuraUpdate();
        var played = (Minion)lit2[0];
        Check(played.Zone == q.HandZone && played.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e3") == true,
            "fixture: the lit Yeti is still in hand at the start of the next turn");
        Core2026Proof.PlayEntity(g2, q, played);
        g2.DeathProcessingAndAuraUpdate();
        Check(played.Zone == q.BoardZone && played.Health == 5 && played.Damage == 0, "the lit Yeti can be played normally and stays a 4/5");
        Check(played.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e3") != true &&
            played.AppliedEnchantments?.Any(e => e.Card.Id == "WORK_026e2") != true,
            "playing the lit Yeti removes both the burning timer and the on-fire marker");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // controller's following turns pass the 3-turn deadline
        g2.DeathProcessingAndAuraUpdate();
        Check(played.Zone == q.BoardZone, "a lit card played before the timer expires is not destroyed later: the Yeti remains on the board");
        Check(lit2.Skip(1).All(c => c.Zone == q.GraveyardZone), "the two lit Yetis still in hand are destroyed when the 3 turns elapse");
    }

    // [VAC_558] 10-mana Paladin Epic spell: Summon three 5/5 Pirates. Costs (1) less for each spell you've cast on characters this game.
    private static void SeaShanty()
    {
        CheckIdentity("VAC_558", 10, 0, 0, CardType.SPELL);
        var token = Cards.FromId("VAC_558t");
        Check(token != null && token.Implemented && !token.Collectible && token.Name == "Chorus Corsair" && token.Type == CardType.MINION &&
            token.Cost == 5 && token.ATK == 5 && token.Health == 5 && token.Class == CardClass.PALADIN && token.Rarity == Rarity.INVALID &&
            token.IsRace(Race.PIRATE), "VAC_558t Chorus Corsair is the registered 5/5 Paladin Pirate token");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var shanty = (Spell)Core2026Proof.Add(p, "VAC_558");
        Check(shanty.Cost == 10, "Sea Shanty starts at its printed Cost of 10 with no spells cast on characters");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball at enemy hero
        g.DeathProcessingAndAuraUpdate();
        Check(shanty.Cost == 9, "after 1 spell cast on a character (Fireball at the enemy hero) Sea Shanty costs 9");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_526", enemyYeti); // Char at enemy minion
        g.DeathProcessingAndAuraUpdate();
        Check(shanty.Cost == 8, "after a second spell cast on a character (Char at an enemy minion) Sea Shanty costs 8");
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: no target
        g.DeathProcessingAndAuraUpdate();
        Check(shanty.Cost == 8, "a spell cast with no character target (Arcane Intellect) does not reduce the Cost");
        var friendlyYeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_029", friendlyYeti); // Fireball at friendly character
        g.DeathProcessingAndAuraUpdate();
        Check(shanty.Cost == 7, "a spell cast on a friendly character also counts: Sea Shanty costs 7");
        Core2026Proof.PlayEntity(g, p, shanty);
        g.DeathProcessingAndAuraUpdate();
        Check(p.UsedMana == 7, "Sea Shanty is played for its reduced Cost of 7 Mana");
        var corsairs = p.BoardZone.Where(m => m.Card.Id == "VAC_558t").ToArray();
        Check(corsairs.Length == 3 && corsairs.All(m => m.AttackDamage == 5 && m.Health == 5 && m.IsRace(Race.PIRATE) && m.Controller == p),
            "Sea Shanty summons three 5/5 Pirate tokens");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        var shanty2 = (Spell)Core2026Proof.Add(q, "VAC_558");
        var croc = Core2026Proof.Summon(q.Opponent, "CS2_120"); // 2/3 target; Attack is stolen repeatedly
        for (int i = 0; i < 10; i++) Core2026Proof.Play(g2, q, "VAC_931", croc);
        g2.DeathProcessingAndAuraUpdate();
        Check(croc.AttackDamage == 0, "fixture: ten Skirting Death casts reduced the target Croc's Attack to 0");
        Check(shanty2.Cost == 0, "after 10 spells cast on characters Sea Shanty's Cost is reduced from 10 to 0");
        Core2026Proof.Play(g2, q, "VAC_931", croc); // 11th counted spell
        Check(shanty2.Cost == 0, "the Cost cannot be reduced below 0");
        Core2026Proof.PlayEntity(g2, q, shanty2);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.UsedMana == 0 && q.BoardZone.Count(m => m.Card.Id == "VAC_558t") == 3,
            "Sea Shanty is played for 0 Mana and still summons three 5/5 Pirates");
    }

    // [VAC_336] 2-mana 3/2 Rogue Legendary (Warlock Tourist): Battlecry: Discover a Hero card from the past (from another class).
    private static void MaestraMaskMerchant()
    {
        CheckIdentity("VAC_336", 2, 3, 2);
        Check(Cards.FromId("VAC_336")[GameTag.BATTLECRY] == 1, "VAC_336 prints Battlecry");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_336");
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_336" && m.AttackDamage == 3 && m.Health == 2), "Maestra enters as a 3/2");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Maestra opens a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "Maestra offers three distinct Hero cards");
        Check(offers.All(c => c.Type == CardType.HERO && c.Collectible && c.Implemented && c.Class != CardClass.ROGUE &&
            c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID),
            "every offer is an implemented collectible Hero card from another class; got " + string.Join(",", offers.Select(c => c.Id + ":" + c.Class)));
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Maestra Discover pick accepted");
        Check(p.Choice == null, "the Discover choice closes after picking");
        var chosen = p.HandZone.SingleOrDefault(c => c.Id == picked);
        Check(chosen != null && chosen.Card.Id == offers[0].Id && chosen.Card.Type == CardType.HERO && chosen.Card.Collectible,
            "the chosen Hero card enters hand as a normal collectible card");
    }

    // [VAC_935] 4-mana 5/4 Neutral Rare Beast: Battlecry: Get a 1-Cost Suitcase. Pack the top 2 cards of your deck into it.
    private static void CarryOnGrub()
    {
        CheckIdentity("VAC_935", 4, 5, 4);
        Check(Cards.FromId("VAC_935").IsRace(Race.BEAST) && Cards.FromId("VAC_935")[GameTag.BATTLECRY] == 1, "VAC_935 prints Beast Battlecry");
        var twoCard = Cards.FromId("VAC_935t");
        var oneCard = Cards.FromId("VAC_935t2");
        Check(twoCard != null && twoCard.Implemented && !twoCard.Collectible && twoCard.Name == "Carry-On Suitcase" &&
            twoCard.Type == CardType.SPELL && twoCard.Cost == 1 && twoCard.Class == CardClass.NEUTRAL && twoCard.Rarity == Rarity.INVALID,
            "VAC_935t two-card Carry-On Suitcase token is registered");
        Check(oneCard != null && oneCard.Implemented && !oneCard.Collectible && oneCard.Name == "Carry-On Suitcase" &&
            oneCard.Type == CardType.SPELL && oneCard.Cost == 1 && oneCard.Class == CardClass.NEUTRAL && oneCard.Rarity == Rarity.INVALID,
            "VAC_935t2 one-card Carry-On Suitcase token is registered");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        SetDeck(p, "CS2_120", "CS2_029", "CS2_182", "CS2_186"); // bottom Croc, Fireball, Yeti, top War Golem
        var before = p.DeckZone.ToArray();
        var top1 = before[3];
        var top2 = before[2];
        Check(top1.Card.Id == "CS2_186" && top2.Card.Id == "CS2_182", "fixture: the top two deck cards are War Golem (top) and Yeti");
        Core2026Proof.Play(g, p, "VAC_935");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "VAC_935" && m.AttackDamage == 5 && m.Health == 4 && m.IsRace(Race.BEAST)),
            "Carry-On Grub enters as a 5/4 Beast");
        Check(p.DeckZone.Count == 2 && p.DeckZone[0].Card.Id == "CS2_120" && p.DeckZone[1].Card.Id == "CS2_029",
            "the top two deck cards are packed away: the Croc and Fireball remain in the deck");
        Check(top1.Zone == p.SetasideZone && top2.Zone == p.SetasideZone, "the two packed cards are the actual deck entities, held in setaside");
        var suitcase = p.HandZone.OfType<Spell>().SingleOrDefault(c => c.Card.Id == "VAC_935t");
        Check(suitcase != null && suitcase.Cost == 1, "Battlecry adds a 1-Cost two-card Carry-On Suitcase to hand");
        Check(suitcase[GameTag.TAG_SCRIPT_DATA_NUM_1] == top1.Id && suitcase[GameTag.TAG_SCRIPT_DATA_NUM_2] == top2.Id,
            "the Suitcase records both packed card entity ids");
        Core2026Proof.PlayEntity(g, p, suitcase);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => ReferenceEquals(c, top1)) && p.HandZone.Any(c => ReferenceEquals(c, top2)),
            "playing the Suitcase returns the actual packed War Golem and Yeti to hand");
        Check(p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id == "CS2_120" || c.Card.Id == "CS2_029"),
            "unpacking does not disturb the two cards left in the deck");
        Check(top1.Zone == p.HandZone && top2.Zone == p.HandZone, "both packed cards leave setaside and are now in hand");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        SetDeck(q, "CS2_120");
        var lone = q.DeckZone[0];
        Core2026Proof.Play(g2, q, "VAC_935");
        Check(q.DeckZone.Count == 0 && lone.Zone == q.SetasideZone, "with one card in the deck, that card is packed and the deck becomes empty");
        var suitcase2 = q.HandZone.OfType<Spell>().SingleOrDefault(c => c.Card.Id == "VAC_935t2");
        Check(suitcase2 != null && suitcase2.Cost == 1 && suitcase2[GameTag.TAG_SCRIPT_DATA_NUM_1] == lone.Id &&
            suitcase2[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0, "the one-card Suitcase VAC_935t2 records only the single packed card");
        Core2026Proof.PlayEntity(g2, q, suitcase2);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Count == 1 && ReferenceEquals(q.HandZone[0], lone) && lone.Zone == q.HandZone,
            "playing the one-card Suitcase returns the packed Croc to hand");

        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        SetDeck(r);
        Core2026Proof.Play(g3, r, "VAC_935");
        var empty = r.HandZone.OfType<Spell>().SingleOrDefault(c => c.Card.Id == "VAC_935t2");
        Check(r.BoardZone.Any(m => m.Card.Id == "VAC_935") && empty != null &&
            empty[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0 && empty[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0,
            "with an empty deck the Grub still creates an empty 1-Cost Suitcase with no packed cards");
        Core2026Proof.PlayEntity(g3, r, empty);
        g3.DeathProcessingAndAuraUpdate();
        Check(r.HandZone.Count == 0 && r.DeckZone.Count == 0, "playing the empty Suitcase returns nothing");
    }

    // [WORK_006] 3-mana 3/2 Rogue Rare Mech: Battlecry: Draw an {0}, {1}, and {2}-Cost card. (Numbers dialed randomly each turn!)
    private static void Robocaller()
    {
        CheckIdentity("WORK_006", 3, 3, 2);
        Check(Cards.FromId("WORK_006").IsRace(Race.MECHANICAL) && Cards.FromId("WORK_006")[GameTag.BATTLECRY] == 1, "WORK_006 prints Mech Battlecry");
        var card = Cards.FromId("WORK_006");
        Check(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && card[GameTag.TAG_SCRIPT_DATA_NUM_2] == 8 && card[GameTag.TAG_SCRIPT_DATA_NUM_3] == 8,
            "Robocaller starts with dial 8,8,8");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        SetDeck(p, "VAC_527", "VAC_527", "VAC_527", "CS2_182"); // three 8-Cost cards and a 4-Cost Yeti
        var robot = (Minion)Core2026Proof.Add(p, "WORK_006");
        Check(robot[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && robot[GameTag.TAG_SCRIPT_DATA_NUM_2] == 8 && robot[GameTag.TAG_SCRIPT_DATA_NUM_3] == 8,
            "a newly added Robocaller in hand has dial 8,8,8");
        Core2026Proof.PlayEntity(g, p, robot);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => ReferenceEquals(m, robot) && m.AttackDamage == 3 && m.Health == 2 && m.IsRace(Race.MECHANICAL)),
            "Robocaller enters as a 3/2 Mech");
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "VAC_527" && c.Card.Cost == 8),
            "with dial 8,8,8 the Battlecry draws three 8-Cost cards");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "CS2_182", "only the non-matching 4-Cost Yeti remains in the deck");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        SetDeck(q, "CS2_171", "CS2_171", "CS2_171"); // cheap Boars for the automatic turn draw
        var robot2 = (Minion)Core2026Proof.Add(q, "WORK_006");
        Check(robot2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 8 && robot2[GameTag.TAG_SCRIPT_DATA_NUM_2] == 8 && robot2[GameTag.TAG_SCRIPT_DATA_NUM_3] == 8,
            "fixture: Robocaller starts at 8,8,8 in hand");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // controller's next turn starts
        g2.DeathProcessingAndAuraUpdate();
        int d1 = robot2[GameTag.TAG_SCRIPT_DATA_NUM_1];
        int d2 = robot2[GameTag.TAG_SCRIPT_DATA_NUM_2];
        int d3 = robot2[GameTag.TAG_SCRIPT_DATA_NUM_3];
        Check(robot2.Zone == q.HandZone, "Robocaller remains held across the turn boundary");
        Check(d1 >= 0 && d1 <= 9 && d2 >= 0 && d2 <= 9 && d3 >= 0 && d3 <= 9,
            "at the start of the controller's next turn all three dials are rerolled to values in 0..9 (got " + d1 + "," + d2 + "," + d3 + ")");
        Check(d1 != 8 || d2 != 8 || d3 != 8, "the dial was actually rerolled away from the starting 8,8,8");

        // Set a known dial (2,4,6) to prove the Battlecry selects one matching Cost per tag.
        robot2[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
        robot2[GameTag.TAG_SCRIPT_DATA_NUM_2] = 4;
        robot2[GameTag.TAG_SCRIPT_DATA_NUM_3] = 6;
        SetDeck(q, "CS2_120", "CS2_182", "CS2_200", "CS2_029"); // Croc(2), Yeti(4), Ogre(6), Fireball(4)
        Core2026Proof.PlayEntity(g2, q, robot2);
        g2.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Count(c => c.Card.Id == "CS2_120") == 1 && q.HandZone.Count(c => c.Card.Id == "CS2_182") == 1 &&
            q.HandZone.Count(c => c.Card.Id == "CS2_200") == 1 && q.HandZone.All(c => c.Card.Id != "CS2_029"),
            "with dial 2,4,6 the Battlecry draws a 2-Cost Croc, a 4-Cost Yeti and a 6-Cost Ogre (one of the two 4-Cost cards)");
        Check(q.DeckZone.Count == 1 && q.DeckZone[0].Card.Id == "CS2_029", "the other 4-Cost card (Fireball) stays in the deck");
    }

    // [VAC_525] 5-mana 4/2 Warrior Legendary weapon: Battlecry and Deathrattle: Get a Slice of Bread. (Get 2 to Sandwich any minions in between!)
    private static void Ryecleaver()
    {
        CheckIdentity("VAC_525", 5, 4, 2, CardType.WEAPON);
        Check(Cards.FromId("VAC_525")[GameTag.BATTLECRY] == 1 && Cards.FromId("VAC_525")[GameTag.DEATHRATTLE] == 1,
            "VAC_525 prints both Battlecry and Deathrattle");
        var sliceCard = Cards.FromId("VAC_525t1");
        Check(sliceCard != null && sliceCard.Implemented && !sliceCard.Collectible && sliceCard.Name == "Slice of Bread" &&
            sliceCard.Type == CardType.SPELL && sliceCard.Cost == 0 && sliceCard.Class == CardClass.WARRIOR,
            "VAC_525t1 Slice of Bread is registered as an unplayable 0-Cost Warrior spell token");
        Check(Cards.FromId("VAC_525t2")?.Implemented == true && Cards.FromId("VAC_525t2").Name == "Minion Sandwich" &&
            Cards.FromId("VAC_525t2").Cost == 2 && Cards.FromId("VAC_525t2").Type == CardType.SPELL,
            "VAC_525t2 Minion Sandwich is registered as a 2-Cost Warrior spell token");
        Check(Cards.FromId("VAC_525e")?.Implemented == true && Cards.FromId("VAC_525e").Name == "Sandwich Tracker",
            "VAC_525e Sandwich Tracker enchant is registered");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_525");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "VAC_525" && p.Hero.Weapon.AttackDamage == 4 && p.Hero.Weapon.Durability == 2,
            "The Ryecleaver equips as a 4/2 weapon");
        var slice1 = p.HandZone.SingleOrDefault(c => c.Card.Id == "VAC_525t1");
        Check(slice1 != null && ReferenceEquals(p.HandZone.Last(), slice1) && slice1.Cost == 0,
            "Battlecry adds the first Slice of Bread as the rightmost card in hand");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == slice1.Id),
            "Slice of Bread cannot be played from hand");
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        var fireball = (Spell)Core2026Proof.Add(p, "CS2_029");
        var boar = (Minion)Core2026Proof.Add(p, "CS2_171");
        var handBefore = p.HandZone.ToArray();
        Check(handBefore.Length == 4 && ReferenceEquals(handBefore[0], slice1) && ReferenceEquals(handBefore[1], yeti) &&
            ReferenceEquals(handBefore[2], fireball) && ReferenceEquals(handBefore[3], boar),
            "fixture: hand order is [first Slice, Yeti, Fireball, Boar]");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "first hero attack with The Ryecleaver accepted");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 1 && p.HandZone.Count(c => c.Card.Id == "VAC_525t1") == 1,
            "after the first attack the weapon has 1 durability left and only one Slice is in hand");
        SetDeck(p); // the automatic turn draw must not add an extra minion between the Slices
        Core2026Proof.End(g);
        Core2026Proof.End(g); // controller's next turn, hero attacks again
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "second hero attack destroys The Ryecleaver");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon == null, "The Ryecleaver is destroyed after losing its last durability");
        Check(p.HandZone.Count(c => c.Card.Id == "VAC_525t1") == 2, "its Deathrattle adds a second Slice of Bread");
        Check(p.HandZone.Any(c => ReferenceEquals(c, fireball)) && p.HandZone.All(c => !ReferenceEquals(c, yeti) && !ReferenceEquals(c, boar)),
            "the minion cards between the two Slices are removed from hand; the spell between them stays");
        Check(yeti.Zone == p.SetasideZone && boar.Zone == p.SetasideZone, "the removed Yeti and Boar are held in setaside");
        var sandwich = p.HandZone.OfType<Spell>().SingleOrDefault(c => c.Card.Id == "VAC_525t2");
        Check(sandwich != null && sandwich.Cost == 2 && ReferenceEquals(p.HandZone.Last(), sandwich),
            "a 2-Cost Minion Sandwich is added to the right side of hand");
        var trackers = sandwich.AppliedEnchantments?.Where(e => e.Card.Id == "VAC_525e").ToArray() ?? Array.Empty<Enchantment>();
        Check(trackers.Length == 2 && trackers.Any(t => t[GameTag.TAG_SCRIPT_DATA_NUM_1] == yeti.Id) &&
            trackers.Any(t => t[GameTag.TAG_SCRIPT_DATA_NUM_1] == boar.Id),
            "two VAC_525e Sandwich Tracker enchants record the packed Yeti and Boar entity ids");
        Core2026Proof.PlayEntity(g, p, sandwich);
        g.DeathProcessingAndAuraUpdate();
        Check(p.UsedMana == 2, "playing Minion Sandwich costs 2 Mana");
        Check(p.BoardZone.Count == 2 && p.BoardZone.Any(m => ReferenceEquals(m, yeti) && m.AttackDamage == 4 && m.Health == 5) &&
            p.BoardZone.Any(m => ReferenceEquals(m, boar) && m.AttackDamage == 1 && m.Health == 1),
            "playing the Sandwich summons the actual packed Yeti (4/5) and Boar (1/1)");
        Check(yeti.Zone == p.BoardZone && boar.Zone == p.BoardZone && p.HandZone.Count == 3 && p.HandZone.Any(c => ReferenceEquals(c, fireball)),
            "the packed minions leave setaside for the board; the two Slices and Fireball remain in hand");
    }

    // [WORK_042] 5-mana 4/6 Neutral Epic: Battlecry: Destroy a friendly minion. Summon a copy of it at the end of your turns.
    private static void CarnivorousCubicle()
    {
        CheckIdentity("WORK_042", 5, 4, 6);
        Check(Cards.FromId("WORK_042")[GameTag.BATTLECRY] == 1, "WORK_042 prints Battlecry");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var enemy = g.Player2;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var croc = Core2026Proof.Summon(enemy, "CS2_120");
        var cubicle = (Minion)Core2026Proof.Add(p, "WORK_042");
        var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cubicle.Id)
            .Select(t => t.Target?.Id ?? 0).Distinct().ToArray();
        Check(targets.Length == 1 && targets[0] == yeti.Id,
            "Carnivorous Cubicle's Battlecry can only target the friendly Yeti, not the enemy Croc (targets: " + string.Join(",", targets) + ")");
        Core2026Proof.PlayEntity(g, p, cubicle, yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 1 && ReferenceEquals(p.BoardZone[0], cubicle) && cubicle.AttackDamage == 4 && cubicle.Health == 6,
            "Carnivorous Cubicle enters as a 4/6; the friendly Yeti is destroyed");
        Check(yeti.Zone == p.GraveyardZone && enemy.BoardZone.Any(m => ReferenceEquals(m, croc)),
            "the targeted friendly Yeti is destroyed; the enemy Croc is untouched");
        Check(!p.BoardZone.Any(m => m.Card.Id == "CS2_182"), "no copy is summoned during the turn the Cubicle is played");
        Core2026Proof.End(g); // controller's turn ends -> end-of-turn trigger summons a copy
        g.DeathProcessingAndAuraUpdate();
        var copies1 = p.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(copies1.Length == 1 && copies1[0].AttackDamage == 4 && copies1[0].Health == 5 && !ReferenceEquals(copies1[0], yeti),
            "at the end of the controller's turn the Cubicle summons a copy of the destroyed Yeti (a fresh 4/5)");
        Core2026Proof.End(g); // opponent turn ends
        Core2026Proof.End(g); // controller's next turn ends -> another copy
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 2,
            "the end-of-turn trigger repeats on the following controller turn, summoning another Yeti copy");

        cubicle.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(cubicle.Zone == p.GraveyardZone, "fixture: Carnivorous Cubicle is destroyed");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 2,
            "once Carnivorous Cubicle is dead its end-of-turn effect no longer summons copies");
    }
}
