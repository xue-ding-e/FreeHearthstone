using SabberStoneCore.Actions;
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
/// Runtime proofs for WildSunkenBatch: THE_SUNKEN_CITY collectible cards that were still missing executable
/// scripts, plus the tokens and enchantments they create.
/// </summary>
internal static class SunkenBatchProof
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("sunken batch: " + message);
    }

    private static string[] Deck(params string[] ids) => Enumerable.Repeat(ids[0], 30).ToArray();

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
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

    internal static void Run()
    {
        Tsc001();
        GangplankDiver();
        SlimescaleDiver();
        HelmetHermit();
        Voidgill();
        SelfishShellfish();
        PelicanDiver();
        TwinFinFinTwin();
        SeascoutOperator();
        GuardTheCity();
        Schooling();
        AnchoredTotem();
        ClickClocker();
        TidalRevenant();
        PiranhaSwarmer();
        Reefwalker();
        PiranhaPoacher();
        AzsharanScavenger();
        AzsharanMooncatcher();
        AzsharanSentinel();
        AzsharanTrident();
        AzsharanDefector();
        AzsharanGardens();
        AzsharanSaber();
        ScaldingGeyser();
        TrenchSurveyor();
        ToppleTheIdol();
        Pufferfist();
        CutlassCourier();
        FossilFanatic();
        Glaiveshark();
        BlackscaleBrute();
        Bioluminescence();
        SpiritOfTheTides();
        Snapdragon();
        ForgedInFlame();
        PriestessValishj();
        Queensguard();
        CommandOfNeptulon();
        Shellshot();
        PolymorphJellyfish();
        CoralKeeper();
        GreenThumbGardener();
        LadyAshvane();
        ConchsCall();
        AbyssalDepths();
        Filletfighter();
        RockBottom();
        TreasureGuard();
        ShimmeringSunfish();
        UrchinSpines();
        ViciousSlitherspear();
        RajNazjan();
        NagaGiant();
        GardensGrace();
        BloodInTheWater();
        ChumBucket();
        SubmergedSpacerock();
        Jackpot();
        StormcoilMothership();
        ClashOfTheColossals();
        Drown();
        BootstrapSunkeneer();
        WaywardSage();
        MechaShark();
        SeafloorGateway();
        Obsidiansmith();
        SeafloorSavior();
        Swordfish();
        K9Otron();
        TidelostBurrower();
        MurkwaterScribe();
        SwiftscaleTrickster();
        BabaNaga();
        CrushclawEnforcer();
        Handmaiden();
        CoilskarCommander();
        SlitheringDeathscale();
        AncientKrakenbane();
        CommanderSivara();
        TwinbowTerrorcoil();
        HeraldOfNature();
        HeraldOfLight();
        HeraldOfChaos();
        HeraldOfShadows();
        SeaweedStrike();
        SerpentWig();
        GiftsOfAzshara();
        Predation();
        NagasPride();
        AzsharanSweeper();
        AzsharanVessel();
        ExcavationSpecialist();
        HolyMakiRoll();
        Volcanomancy();
        CommanderUlthok();
        FlipperFriends();
        Bottomfeeder();
        HedraTheHeretic();
        AmbassadorFaelin();
        WhispersOfTheDeep();
        Switcheroo();
        Bubbler();
        InkveilAmbusher();
        Clownfish();
        AzsharanScroll();
        DisarmingElemental();
        Immolate();
        AzsharanRitual();
        MultiStrike();
        FiresOfZinAzshari();
        BloodscentVilefin();
        FrontLines();
        Spellcoiler();
        WrathspineEnchanter();
        IniStormcoil();
        LadyStheno();
        Trenchstalker();
        AbyssalCurse();
        SchoolTeacher();
        HarpoonGun();
        Whirlpool();
        EmergencyManeuvers();
        DozingKelpkeeper();
        Shattershambler();
        BarbaricSorceress();
        AmalgamOfTheDeep();
        Console.WriteLine("PASS sunken batch: 130 cards (TSC_001 TSC_007 TSC_013 TSC_065 TSC_614 TSC_935 TSC_647 TSC_960 TSC_646 TSC_941 TSC_631 TSC_922 TSC_632 TID_716 TSC_638 TSC_640 TSC_633 TSC_039 TSC_644 TSC_919 TSC_913 TSC_057 TSC_927 TSC_945 TSC_637 TSC_642 TID_703 TSC_002 TSC_085 TID_704 TSC_610 TSC_917 TSC_923 TID_000 TID_710 TSC_939 TSC_828 TSC_213 TID_005 TID_075 TID_708 TSC_648 TSC_652 TSC_943 TSC_072 TSC_608 TSC_963 TSC_925 TSC_938 TSC_060 TSC_946 TSC_827 TSC_073 TSC_829 TSC_061 TSC_932 TSC_957 TID_707 TID_931 TSC_645 TID_715 TID_920 TSC_933 TSC_217 TSC_054 TSC_055 TSC_942 TSC_083 TSC_086 TID_099 TID_003 TSC_823 TSC_936 TSC_017 TSC_826 TSC_212 TSC_609 TSC_064 TID_074 TSC_087 TSC_071 TID_002 TID_085 TID_706 TID_717 TSC_651 TSC_215 TSC_948 TSC_058 TSC_947 TSC_776 TSC_912 TSC_911 TSC_952 TSC_056 TID_719 TSC_650 TSC_653 TSC_658 TSC_067 TSC_211 TSC_702 TID_713 TID_080 TID_004 TSC_772 TID_700 TID_718 TSC_775 TSC_006 TSC_944 TSC_753 TID_949 TSC_643 TSC_630 TSC_649 TSC_218 TSC_659 TSC_924 TSC_955 TSC_956 TSC_959 TSC_052 TSC_070 TSC_209 TSC_929 TSC_657 TID_078 TSC_020 TSC_069)");
    }

    // [TSC_001] 2-mana 0/2 Mech: Deathrattle: Deal 4 damage to the enemy hero.
    private static void Tsc001()
    {
        CheckIdentity("TSC_001", 2, 0, 2);
        Check(WildCatalog.IsConstructed("TSC_001") && Cards.FromId("TSC_001").IsRace(Race.MECHANICAL) && Cards.FromId("TSC_001").Deathrattle,
            "TSC_001 printed Mech Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_001");
        var body = p.BoardZone.Single(m => m.Card.Id == "TSC_001");
        Check(body.AttackDamage == 0 && body.Health == 2 && body.IsRace(Race.MECHANICAL), "TSC_001 enters as a 0/2 Mech");
        Check(p.Opponent.Hero.Damage == 0, "TSC_001 has not dealt damage while alive");
        Core2026Proof.Kill(g, body);
        Check(p.Opponent.Hero.Damage == 4 && p.Hero.Damage == 0, "TSC_001 Deathrattle deals 4 damage to the enemy hero only");
    }

    // [TSC_007] 5-mana 6/4 Pirate: Dormant for 1 turn. Rush. Immune while attacking.
    private static void GangplankDiver()
    {
        CheckIdentity("TSC_007", 5, 6, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_007");
        var diver = p.BoardZone.Single(m => m.Card.Id == "TSC_007");
        Check(diver.IsDormant && diver.IsRace(Race.PIRATE) && diver.IsRush, "TSC_007 enters Dormant as a Rush Pirate");
        Check(!diver.CanAttack, "TSC_007 cannot attack while Dormant");
        Core2026Proof.End(g);
        Check(diver.IsDormant && g.CurrentPlayer == p.Opponent, "TSC_007 stays Dormant through the opponent's turn");
        Core2026Proof.End(g);
        Check(!diver.IsDormant && diver.Zone == p.BoardZone, "TSC_007 awakens at the start of the controller's next turn");
        Check(diver.AttackDamage == 6 && diver.Health == 4 && diver.CanAttack, "awakened TSC_007 is a 6/4 that can attack");
    }

    // [TSC_013] 3-mana 2/4 Murloc: Dormant for 1 turn. Rush, Poisonous.
    private static void SlimescaleDiver()
    {
        CheckIdentity("TSC_013", 3, 2, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_013");
        var diver = p.BoardZone.Single(m => m.Card.Id == "TSC_013");
        Check(diver.IsDormant && diver.IsRace(Race.MURLOC) && diver.IsRush && diver.Poisonous,
            "TSC_013 enters Dormant as a Rush Poisonous Murloc");
        Check(!diver.CanAttack, "TSC_013 cannot attack while Dormant");
        Core2026Proof.End(g);
        Check(diver.IsDormant, "TSC_013 stays Dormant through the opponent's turn");
        Core2026Proof.End(g);
        Check(!diver.IsDormant && diver.AttackDamage == 2 && diver.Health == 4 && diver.Poisonous && diver.IsRush,
            "awakened TSC_013 keeps Rush and Poisonous");
        Check(diver.CanAttack, "awakened TSC_013 can attack");
    }

    // [TSC_065] 1-mana 4/3 Beast: Can't attack.
    private static void HelmetHermit()
    {
        CheckIdentity("TSC_065", 1, 4, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_065");
        var hermit = p.BoardZone.Single(m => m.Card.Id == "TSC_065");
        Check(hermit.AttackDamage == 4 && hermit.Health == 3, "TSC_065 is a 4/3");
        Check(hermit.CantAttack && !hermit.CanAttack, "TSC_065 cannot attack");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == hermit.Id),
            "TSC_065 offers no minion attack option");
        // A fresh Charge minion without the restriction is offered an attack, proving the restriction is card-specific.
        var boar = (Minion)Core2026Proof.Play(g, p, "CS2_171");
        Check(boar.CantAttack == false && boar.CanAttack && p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == boar.Id),
            "unrestricted minion still can attack");
    }

    // [TSC_614] 2-mana 3/2 Murloc: Deathrattle: Give all Murlocs in your hand +1/+1.
    private static void Voidgill()
    {
        CheckIdentity("TSC_614", 2, 3, 2);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var murlocA = (Minion)Core2026Proof.Add(p, "CS2_168");
        var murlocB = (Minion)Core2026Proof.Add(p, "CS2_168");
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        Check(murlocA.AttackDamage == 2 && murlocA.Health == 1 && yeti.AttackDamage == 4 && yeti.Health == 5, "hand setup");
        Core2026Proof.Play(g, p, "TSC_614");
        var voidgill = p.BoardZone.Single(m => m.Card.Id == "TSC_614");
        Check(voidgill.IsRace(Race.MURLOC) && murlocA.AttackDamage == 2 && murlocA.Health == 1 && yeti.AttackDamage == 4,
            "Voidgill does not buff before dying");
        Core2026Proof.Kill(g, voidgill);
        Check(murlocA.AttackDamage == 3 && murlocA.Health == 2 && murlocB.AttackDamage == 3 && murlocB.Health == 2,
            "Voidgill Deathrattle gives every Murloc in hand +1/+1");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Murloc in hand is untouched");
        Check(p.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.MURLOC)).All(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_614e") == true),
            "buff uses the official TSC_614e enchantment");
    }

    // [TSC_935] 4-mana 7/7 Beast: Deathrattle: Your opponent draws 2 cards.
    private static void SelfishShellfish()
    {
        CheckIdentity("TSC_935", 4, 7, 7);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        int opponentDeck = o.DeckZone.Count;
        int ownDeck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_935");
        var body = p.BoardZone.Single(m => m.Card.Id == "TSC_935");
        Check(p.HandZone.Count == 0 && o.HandZone.Count == 0 && o.DeckZone.Count == opponentDeck, "no draw while alive");
        Core2026Proof.Kill(g, body);
        Check(o.HandZone.Count == 2 && o.DeckZone.Count == opponentDeck - 2, "opponent draws 2 cards");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == ownDeck, "controller draws nothing");
    }

    // [TSC_647] 1-mana 4/1 Beast with Rush.
    private static void PelicanDiver()
    {
        CheckIdentity("TSC_647", 1, 4, 1);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_647");
        var diver = p.BoardZone.Single(m => m.Card.Id == "TSC_647");
        Check(diver.IsRush && diver.IsRace(Race.BEAST) && diver.AttackDamage == 4 && diver.Health == 1, "TSC_647 is a 4/1 Rush Beast");
        Check(diver.CanAttack, "Rush lets TSC_647 attack a minion on the turn it enters");
        Core2026Proof.Attack(g, diver, victim);
        Check(victim.Health == 1 && victim.AttackDamage == 4, "TSC_647 deals its 4 Attack to the defender");
    }

    // [TSC_960] 3-mana 2/1 Murloc: Rush. Battlecry: Summon a copy of this.
    private static void TwinFinFinTwin()
    {
        CheckIdentity("TSC_960", 3, 2, 1);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_960");
        var twins = p.BoardZone.Where(m => m.Card.Id == "TSC_960").ToArray();
        Check(twins.Length == 2 && twins.All(m => m.AttackDamage == 2 && m.Health == 1 && m.IsRush && m.IsRace(Race.MURLOC)),
            "TSC_960 summons one 2/1 Rush Murloc copy");
        Check(p.HandZone.Count == 0, "TSC_960 is a Battlecry copy, not a second card");
    }

    // [TSC_646] 3-mana 2/4: Battlecry: If you control a Mech, summon two 2/1 Mechafish.
    private static void SeascoutOperator()
    {
        CheckIdentity("TSC_646", 3, 2, 4);
        var alone = NewGame(CardClass.WARRIOR);
        var solo = alone.Player1;
        Core2026Proof.Play(alone, solo, "TSC_646");
        Check(solo.BoardZone.Count(m => m.Card.Id == "TSC_646t") == 0, "no Mech: no Mechafish are summoned");
        Check(solo.BoardZone.Single().Card.Id == "TSC_646", "Seascout Operator itself enters play");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p, "TSC_928");
        Core2026Proof.Play(g, p, "TSC_646");
        var fish = p.BoardZone.Where(m => m.Card.Id == "TSC_646t").ToArray();
        Check(fish.Length == 2, "with a friendly Mech, two Mechafish are summoned");
        Check(fish.All(m => m.AttackDamage == 2 && m.Health == 1 && m.IsRace(Race.MECHANICAL) && !m.Card.Collectible),
            "Mechafish are 2/1 non-collectible Mechs");
        Check(p.BoardZone.Count == 4, "board holds the Mech, Seascout Operator and two Mechafish");
    }

    // [TSC_941] 2-mana Warrior spell: Gain 3 Armor. Summon a 2/3 Naga with Taunt.
    private static void GuardTheCity()
    {
        CheckIdentity("TSC_941", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_941");
        var naga = p.BoardZone.Single(m => m.Card.Id == "TSC_941t");
        Check(p.Hero.Armor == 3, "TSC_941 gains 3 Armor");
        Check(naga.AttackDamage == 2 && naga.Health == 3 && naga.HasTaunt && naga.IsRace(Race.NAGA) && !naga.Card.Collectible,
            "TSC_941 summons a 2/3 Taunt Naga Centaur token");
        Check(p.UsedMana == 2 && p.HandZone.Count == 0, "spell was paid for and left the hand");
    }

    // [TSC_631] 1-mana Shaman spell: Add three 1/1 Piranha Swarmers to your hand.
    private static void Schooling()
    {
        CheckIdentity("TSC_631", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_631");
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "TSC_638t" && c.Cost == 1),
            "TSC_631 adds three 1-Cost Piranha Swarmer tokens to hand");
        var tokens = p.HandZone.ToArray();
        Check(tokens.All(c => ((Minion)c).AttackDamage == 1 && ((Minion)c).Health == 1 && ((Minion)c).IsRush),
            "added tokens are 1/1 Rush minions");
        Core2026Proof.PlayEntity(g, p, tokens[0]);
        var first = p.BoardZone.Single(m => m.Card.Id == "TSC_638t");
        Check(first.AttackDamage == 1 && first.Health == 1 && first.IsRush, "a Schooling token can be played as a 1/1 Rush Piranha Swarmer");
        Core2026Proof.PlayEntity(g, p, tokens[1]);
        var swarmers = p.BoardZone.Where(m => m.Card.Id == "TSC_638t").OrderBy(m => m.OrderOfPlay).ToArray();
        Check(swarmers.Length == 2 && swarmers[0].AttackDamage == 2 && swarmers[1].AttackDamage == 1,
            "summoning a second Piranha Swarmer gives only the earlier one +1 Attack");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_638t", "third token remains in hand");
    }

    // [TSC_922] 2-mana 0/3 Totem: After you summon a 1-Cost minion, give it +2/+1.
    private static void AnchoredTotem()
    {
        CheckIdentity("TSC_922", 2, 0, 3);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_922");
        var totem = p.BoardZone.Single(m => m.Card.Id == "TSC_922");
        Check(totem.AttackDamage == 0 && totem.Health == 3 && totem.IsRace(Race.TOTEM), "Anchored Totem enters as a 0/3 Totem");
        Core2026Proof.Play(g, p, "CS2_171");
        var boar = p.BoardZone.Single(m => m.Card.Id == "CS2_171");
        Check(boar.AttackDamage == 3 && boar.Health == 2 && boar.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_922e") == true,
            "a summoned 1-Cost minion gets +2/+1 from TSC_922e");
        Core2026Proof.Play(g, p, "CS2_182");
        var yeti = p.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "a 4-Cost minion is not buffed");
        Check(totem.AttackDamage == 0 && totem.Health == 3, "the Totem does not buff itself");
        // Summoning a 1-Cost minion by a spell/Deathrattle path also triggers the Totem.
        Core2026Proof.Summon(p, "CS2_171");
        var second = p.BoardZone.Where(m => m.Card.Id == "CS2_171").OrderBy(m => m.OrderOfPlay).Last();
        Check(second.AttackDamage == 3 && second.Health == 2, "any summon of a 1-Cost minion is buffed");
    }

    // [TSC_632] 1-mana 1/1 Mech with Divine Shield: Battlecry: Give a random Mech in your hand +1/+1.
    private static void ClickClocker()
    {
        CheckIdentity("TSC_632", 1, 1, 1);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var mech = (Minion)Core2026Proof.Add(p, "TSC_928");
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_632");
        var clicker = p.BoardZone.Single(m => m.Card.Id == "TSC_632");
        Check(clicker.AttackDamage == 1 && clicker.Health == 1 && clicker.HasDivineShield && clicker.IsRace(Race.MECHANICAL),
            "Click-Clocker enters as a 1/1 Divine Shield Mech");
        Check(mech.AttackDamage == 2 && mech.Health == 4 && mech.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_632e") == true,
            "the Mech in hand gets +1/+1 from TSC_632e");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "a non-Mech in hand is untouched");

        var none = NewGame(CardClass.WARRIOR);
        var q = none.Player1;
        var nonMech = (Minion)Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Play(none, q, "TSC_632");
        Check(nonMech.AttackDamage == 4 && nonMech.Health == 5, "no Mech in hand: nothing is buffed");
    }

    // [TID_716] 8-mana 5/8 Elemental: Battlecry: Deal 5 damage. Gain 8 Armor.
    private static void TidalRevenant()
    {
        CheckIdentity("TID_716", 8, 5, 8);
        Check(Cards.FromId("TID_716").IsRace(Race.ELEMENTAL), "TID_716 printed Elemental");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_716", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 5, "TID_716 Battlecry deals 5 damage to the targeted enemy hero");
        Check(p.Hero.Armor == 8, "TID_716 Battlecry gains 8 Armor");
        Check(p.BoardZone.Single(m => m.Card.Id == "TID_716").AttackDamage == 5, "TID_716 enters as a 5/8");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var victim = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Play(g2, p2, "TID_716", victim);
        Check(victim.IsDead && victim.Zone == p2.Opponent.GraveyardZone, "TID_716 can target a minion: a 4/5 dies to the 5 damage");
        Check(p2.Hero.Armor == 8, "Armor is gained regardless of the damage target");
    }

    // [TSC_638] / TSC_638t* Piranha Swarmer: 1-mana 1/1 Rush Beast.
    // After you summon a Piranha Swarmer, gain +1 Attack.
    private static void PiranhaSwarmer()
    {
        CheckIdentity("TSC_638", 1, 1, 1);
        foreach (var id in new[] { "TSC_638t", "TSC_638t2", "TSC_638t3", "TSC_638t4" })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && !token.Collectible && token.Cost == 1 && token.ATK == 1 && token.Health == 1 &&
                token.IsRace(Race.BEAST) && token[GameTag.RUSH] == 1, id + " is an implemented 1/1 Rush Beast token");
        }
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_638");
        var first = p.BoardZone.Single(m => m.Card.Id == "TSC_638");
        Check(first.AttackDamage == 1 && first.Health == 1 && first.IsRush, "first Piranha Swarmer enters as a 1/1 Rush Beast");
        Core2026Proof.Play(g, p, "TSC_638");
        var second = p.BoardZone.Where(m => m.Card.Id == "TSC_638").OrderBy(m => m.OrderOfPlay).Last();
        Check(first.AttackDamage == 2 && first.Health == 1, "first Swarmer gains +1 Attack when the second is summoned");
        Check(second.AttackDamage == 1 && second.Health == 1, "the newly summoned Swarmer does not buff itself");
        Core2026Proof.Play(g, p, "TSC_638");
        Check(first.AttackDamage == 3 && second.AttackDamage == 2, "each later Swarmer buffs every earlier Swarmer once");
        // A token summoned by another card is still a Piranha Swarmer and triggers the same growth.
        var q = NewGame(CardClass.SHAMAN).Player1;
        Core2026Proof.Play(q.Game, q, "TSC_638");
        var lone = q.BoardZone.Single(m => m.Card.Id == "TSC_638");
        Core2026Proof.Play(q.Game, q, "TSC_640");
        Check(lone.AttackDamage == 2 && lone.Health == 1, "a Piranha Swarmer summoned by Reefwalker triggers the existing Swarmer");
    }

    // [TSC_640] 3-mana 3/2 Elemental: Battlecry and Deathrattle: Summon a 1/1 Piranha Swarmer.
    private static void Reefwalker()
    {
        CheckIdentity("TSC_640", 3, 3, 2);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_640");
        var reef = p.BoardZone.Single(m => m.Card.Id == "TSC_640");
        var first = p.BoardZone.Single(m => m.Card.Id == "TSC_638t3");
        Check(first.AttackDamage == 1 && first.Health == 1 && first.IsRush && first.IsRace(Race.BEAST),
            "Reefwalker Battlecry summons a 1/1 Rush Piranha Swarmer");
        Core2026Proof.Kill(g, reef);
        var tokens = p.BoardZone.Where(m => m.Card.Id == "TSC_638t3").OrderBy(m => m.OrderOfPlay).ToArray();
        Check(tokens.Length == 2, "Reefwalker Deathrattle summons a second Piranha Swarmer");
        Check(tokens[0].AttackDamage == 2 && tokens[0].Health == 1 && tokens[1].AttackDamage == 1 && tokens[1].Health == 1,
            "the existing Piranha Swarmer gains +1 Attack when the Deathrattle token arrives");
        Check(p.BoardZone.Count == 2 && reef.Zone == p.GraveyardZone, "Reefwalker is gone and two tokens remain");
    }

    // [TSC_633] 3-mana 2/5 Murloc: At the end of your turn, add a 1/1 Piranha Swarmer to your hand.
    private static void PiranhaPoacher()
    {
        CheckIdentity("TSC_633", 3, 2, 5);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_633");
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_633").IsRace(Race.MURLOC), "Piranha Poacher is a Murloc");
        Check(p.HandZone.Count == 0, "no Piranha Swarmer before the end of the turn");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_638t2" && p.HandZone.Single().Cost == 1,
            "end of turn adds one 1-Cost Piranha Swarmer token to hand");
        var token = (Minion)p.HandZone.Single();
        Check(token.AttackDamage == 1 && token.Health == 1 && token.IsRush, "token added by Piranha Poacher is a 1/1 Rush Beast");
        Check(p.Opponent.HandZone.All(c => c.Card.Id != "TSC_638t2"), "the opponent gets no Piranha Swarmer token");
    }

    // A normal legal play from the current mana state (unlike Core2026Proof.PlayEntity, does not reset the mana
    // counters first), so cumulative spend and refreshed Mana can be checked exactly.
    private static IPlayable PlayWithoutReset(Game game, Controller payer, string id, ICharacter target = null)
    {
        var card = Core2026Proof.Add(payer, id);
        var task = payer.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null && game.Process(task), "legal play accepted from the current mana state: " + id);
        return card;
    }

    private static void HeroAttack(Game game, Controller player)
    {
        Check(game.Process(HeroAttackTask.Any(player, player.Opponent.Hero)), "hero attack on the enemy hero accepted");
    }

    private static void AnswerDredge(Game game, int optionIndex)
    {
        var choice = game.GetPendingDecisions().Single();
        Check(game.TryAnswer(new DecisionAnswer(choice.Id, choice.ControllerId, new[] { choice.Options[optionIndex].OptionId }), out _),
            "Dredge choice accepted");
    }

    // [TSC_039] Azsharan Scavenger + [TSC_039t] Sunken Scavenger + TSC_039te.
    private static void AzsharanScavenger()
    {
        CheckIdentity("TSC_039", 2, 2, 3);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_039");
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_039").IsRace(Race.MURLOC), "Azsharan Scavenger is a 2/3 Murloc");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_039t", "Battlecry puts Sunken Scavenger on the bottom of the deck");
        var bottom = p.DeckZone[0];
        Check(!bottom.Card.Collectible && bottom.Card.IsRace(Race.MURLOC) && bottom.Card.Cost == 2, "bottom card is the non-collectible Sunken Scavenger Murloc");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var boardMurloc = Core2026Proof.Summon(q, "CS2_168");
        var boardYeti = Core2026Proof.Summon(q, "CS2_182");
        var handMurloc = (Minion)Core2026Proof.Add(q, "CS2_168");
        var handYeti = (Minion)Core2026Proof.Add(q, "CS2_182");
        var deckMurloc = (Minion)q.DeckZone.AddGenerated(Cards.FromId("CS2_168"), q.Hero, position: 5, reveal: false);
        var deckYeti = (Minion)q.DeckZone.AddGenerated(Cards.FromId("CS2_182"), q.Hero, position: 6, reveal: false);
        Core2026Proof.Play(g2, q, "TSC_039t");
        var token = q.BoardZone.Single(m => m.Card.Id == "TSC_039t");
        Check(boardMurloc.AttackDamage == 3 && boardMurloc.Health == 2, "Sunken Scavenger gives a battlefield Murloc +1/+1");
        Check(handMurloc.AttackDamage == 3 && handMurloc.Health == 2, "Sunken Scavenger gives a Murloc in hand +1/+1");
        Check(deckMurloc.AttackDamage == 3 && deckMurloc.Health == 2, "Sunken Scavenger gives a Murloc in the deck +1/+1");
        Check(boardYeti.AttackDamage == 4 && boardYeti.Health == 5 && handYeti.AttackDamage == 4 && handYeti.Health == 5 &&
            deckYeti.AttackDamage == 4 && deckYeti.Health == 5, "non-Murlocs in every zone are untouched");
        Check(token.AttackDamage == 2 && token.Health == 3 && token.AppliedEnchantments == null,
            "Sunken Scavenger does not buff itself (other Murlocs only)");
        Check(boardMurloc.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_039te") == true, "buff uses the official TSC_039te enchantment");
    }

    // [TSC_644] Azsharan Mooncatcher + [TSC_644t] Sunken Mooncatcher.
    private static void AzsharanMooncatcher()
    {
        CheckIdentity("TSC_644", 3, 4, 2);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_644");
        var moon = p.BoardZone.Single(m => m.Card.Id == "TSC_644");
        Check(moon.AttackDamage == 4 && moon.Health == 2 && moon.HasDivineShield && moon.IsRace(Race.MECHANICAL),
            "Azsharan Mooncatcher enters as a 4/2 Divine Shield Mech");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_644t", "Battlecry puts Sunken Mooncatcher on the bottom of the deck");
        Core2026Proof.Play(g, p, "TSC_644t");
        var moons = p.BoardZone.Where(m => m.Card.Id == "TSC_644t").ToArray();
        Check(moons.Length == 2, "Sunken Mooncatcher Battlecry summons one copy of itself");
        Check(moons.All(m => m.AttackDamage == 4 && m.Health == 2 && m.HasDivineShield && m.IsRace(Race.MECHANICAL) && !m.Card.Collectible),
            "the Sunken Mooncatcher copy is a 4/2 Divine Shield Mech token");
    }

    // [TSC_919] Azsharan Sentinel + [TSC_919t] Sunken Sentinel.
    private static void AzsharanSentinel()
    {
        CheckIdentity("TSC_919", 5, 5, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_919");
        var sentinel = p.BoardZone.Single(m => m.Card.Id == "TSC_919");
        Check(sentinel.AttackDamage == 5 && sentinel.Health == 6 && sentinel.HasTaunt, "Azsharan Sentinel enters as a 5/6 Taunt");
        Check(p.DeckZone.Count == deck, "nothing is put on the bottom while Azsharan Sentinel is alive");
        Core2026Proof.Kill(g, sentinel);
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_919t", "Deathrattle puts Sunken Sentinel on the bottom of the deck");
        Core2026Proof.Play(g, p, "TSC_919t");
        var sunken = p.BoardZone.Single(m => m.Card.Id == "TSC_919t");
        Check(sunken.AttackDamage == 5 && sunken.Health == 6 && sunken.HasTaunt && sunken.HasDivineShield && sunken.HasLifeSteal,
            "Sunken Sentinel enters with Divine Shield, Taunt and Lifesteal");
        Check(!sunken.Card.Collectible, "Sunken Sentinel is a non-collectible token");
    }

    // [TSC_913] Azsharan Trident + [TSC_913t] Sunken Trident.
    private static void AzsharanTrident()
    {
        CheckIdentity("TSC_913", 3, 3, 2, CardType.WEAPON);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_913");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "TSC_913" && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "Azsharan Trident equips as a 3/2 weapon");
        HeroAttack(g, p);
        Check(p.Opponent.Hero.Damage == 3 && p.Hero.Weapon != null && p.Hero.Weapon.Durability == 1,
            "first hero attack deals 3 and leaves 1 Durability");
        p.Hero.IsExhausted = false;
        HeroAttack(g, p);
        Check(p.Opponent.Hero.Damage == 6, "second hero attack deals 3 more");
        Check(p.Hero.Weapon == null, "Trident breaks after losing its last Durability");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_913t", "Deathrattle puts Sunken Trident on the bottom of the deck");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var yetiA = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var yetiB = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        var friendly = Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Play(g2, p2, "TSC_913t");
        Check(p2.Hero.Weapon != null && p2.Hero.Weapon.Card.Id == "TSC_913t" && p2.Hero.Weapon.AttackDamage == 3 && p2.Hero.Weapon.Durability == 2,
            "Sunken Trident equips as a 3/2 weapon");
        HeroAttack(g2, p2);
        Check(p2.Opponent.Hero.Damage == 3, "Sunken Trident's hero attack deals 3 to the enemy hero");
        Check(yetiA.Health == 3 && yetiB.Health == 3, "After your hero attacks, Sunken Trident deals 2 damage to all enemy minions");
        Check(friendly.AttackDamage == 4 && friendly.Health == 5, "friendly minions are not hit by Sunken Trident");
        Check(p2.Hero.Weapon != null && p2.Hero.Weapon.Durability == 1, "Sunken Trident lost one Durability");
    }

    // [TSC_057] Azsharan Defector + [TSC_057t] Sunken Defector.
    private static void AzsharanDefector()
    {
        CheckIdentity("TSC_057", 4, 5, 3);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_057");
        var defector = p.BoardZone.Single(m => m.Card.Id == "TSC_057");
        Check(defector.AttackDamage == 5 && defector.Health == 3 && defector.IsRush, "Azsharan Defector is a 5/3 Rush minion");
        Core2026Proof.Kill(g, defector);
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_057t", "Deathrattle puts Sunken Defector on the bottom of the deck");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Play(g2, p2, "TSC_057t");
        var sunken = p2.BoardZone.Single(m => m.Card.Id == "TSC_057t");
        Check(sunken.AttackDamage == 5 && sunken.Health == 3 && sunken.IsRace(Race.NAGA) && sunken[GameTag.CHARGE] == 1,
            "Sunken Defector is a 5/3 Charge Naga");
        var attackTask = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
            t.Source?.Id == sunken.Id && t.Target?.Id == p2.Opponent.Hero.Id);
        Check(attackTask != null && g2.Process(attackTask), "Charge lets Sunken Defector attack the enemy hero on the turn it is played");
        Check(p2.Opponent.Hero.Damage == 5, "Sunken Defector deals 5 to the enemy hero");
        Check(p2.Opponent.BoardZone.Count == 1 && p2.Opponent.BoardZone.Single().Health == 5 &&
            p2.Opponent.GraveyardZone.Any(m => m.Card.Id == "CS2_182"),
            "After this attacks, Sunken Defector deals 5 damage to a random enemy minion");
    }

    // [TSC_927] Azsharan Gardens + [TSC_927t] Sunken Gardens + TSC_927e.
    private static void AzsharanGardens()
    {
        CheckIdentity("TSC_927", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var handMinion = (Minion)Core2026Proof.Add(p, "CS2_182");
        var handMech = (Minion)Core2026Proof.Add(p, "TSC_928");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_927");
        Check(handMinion.AttackDamage == 5 && handMinion.Health == 6 && handMinion.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_927e") == true,
            "Azsharan Gardens gives a minion in hand +1/+1");
        Check(handMech.AttackDamage == 2 && handMech.Health == 4, "every minion in hand gets +1/+1");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_927t", "Sunken Gardens goes on the bottom of the deck");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var boardMinion = Core2026Proof.Summon(q, "CS2_182");
        var enemyMinion = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var handMinion2 = (Minion)Core2026Proof.Add(q, "CS2_182");
        var deckMinion = (Minion)q.DeckZone.AddGenerated(Cards.FromId("CS2_182"), q.Hero, position: 5, reveal: false);
        Core2026Proof.Play(g2, q, "TSC_927t");
        Check(boardMinion.AttackDamage == 5 && boardMinion.Health == 6, "Sunken Gardens gives +1/+1 to battlefield minions");
        Check(handMinion2.AttackDamage == 5 && handMinion2.Health == 6, "Sunken Gardens gives +1/+1 to minions in hand");
        Check(deckMinion.AttackDamage == 5 && deckMinion.Health == 6, "Sunken Gardens gives +1/+1 to minions in deck");
        Check(enemyMinion.AttackDamage == 4 && enemyMinion.Health == 5, "Sunken Gardens does not buff enemy minions");
    }

    // [TSC_945] Azsharan Saber + [TSC_945t] Sunken Saber.
    private static void AzsharanSaber()
    {
        CheckIdentity("TSC_945", 4, 4, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_945");
        var saber = p.BoardZone.Single(m => m.Card.Id == "TSC_945");
        Check(saber.AttackDamage == 4 && saber.Health == 3 && saber.IsRush && saber.IsRace(Race.BEAST), "Azsharan Saber is a 4/3 Rush Beast");
        Core2026Proof.Kill(g, saber);
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_945t", "Deathrattle puts Sunken Saber on the bottom of the deck");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var beast = q.DeckZone.AddGenerated(Cards.FromId("TSC_638"), q.Hero, position: 5, reveal: false);
        var nonBeast = q.DeckZone.AddGenerated(Cards.FromId("TSC_928"), q.Hero, position: 6, reveal: false);
        Core2026Proof.Play(g2, q, "TSC_945t");
        var sunkenSaber = q.BoardZone.Single(m => m.Card.Id == "TSC_945t");
        Check(sunkenSaber.AttackDamage == 4 && sunkenSaber.Health == 3 && sunkenSaber.IsRush && sunkenSaber.IsRace(Race.BEAST) && !sunkenSaber.Card.Collectible,
            "Sunken Saber is a non-collectible 4/3 Rush Beast");
        Core2026Proof.Kill(g2, sunkenSaber);
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "TSC_638" && q.BoardZone.Single().IsRush,
            "Deathrattle summons the Beast from the deck");
        Check(beast.Zone == q.BoardZone && nonBeast.Zone == q.DeckZone, "only the Beast leaves the deck; the non-Beast stays");

        var g3 = NewGame(CardClass.HUNTER);
        var r = g3.Player1;
        int rDeck = r.DeckZone.Count;
        Core2026Proof.Play(g3, r, "TSC_945t");
        Core2026Proof.Kill(g3, r.BoardZone.Single(m => m.Card.Id == "TSC_945t"));
        Check(r.BoardZone.Count == 0 && r.DeckZone.Count == rDeck, "no Beast in deck: Deathrattle summons nothing");
    }

    // [TSC_637] Scalding Geyser — 1-mana Shaman spell: Deal $2 damage. Dredge.
    private static void ScaldingGeyser()
    {
        CheckIdentity("TSC_637", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var weapon = p.DeckZone.AddGenerated(Cards.FromId("CS2_106"), p.Hero, position: 0, reveal: false);
        var pirate = p.DeckZone.AddGenerated(Cards.FromId("CS2_146"), p.Hero, position: 1, reveal: false);
        var mech = p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 2, reveal: false);
        var topBefore = p.DeckZone.Last();
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_637", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "TSC_637 deals 2 damage to the targeted hero before the Dredge choice");
        Check(p.DeckZone.Last() == topBefore, "the Dredge choice has not moved any card yet");
        AnswerDredge(g, 1); // options follow the offered bottom cards: 0 = weapon, 1 = pirate, 2 = mech
        Check(p.DeckZone.Last() == pirate && p.DeckZone.Count == deckBefore, "the chosen bottom card is put on top of the deck");
        Check(p.DeckZone[0] == weapon && p.DeckZone[1] == mech, "unchosen bottom cards keep their order at the bottom");
        Check(p.HandZone.Count == 0 && p.UsedMana == 1, "Scalding Geyser is paid for and draws nothing by itself");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var bottomYeti = q.DeckZone[0];
        Core2026Proof.Play(g2, q, "TSC_637", victim);
        Check(victim.Health == 3, "Scalding Geyser can target a minion for 2 damage");
        AnswerDredge(g2, 0);
        Check(q.DeckZone.Last() == bottomYeti, "choosing the bottom-most card puts it on top");
    }

    // [TSC_642] Trench Surveyor — 1-mana 2/1 Mage Mech: Battlecry: Dredge. If it's a Mech, draw it.
    private static void TrenchSurveyor()
    {
        CheckIdentity("TSC_642", 1, 2, 1);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var mech = p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 0, reveal: false);
        int deckStart = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_642");
        var surveyor = p.BoardZone.Single(m => m.Card.Id == "TSC_642");
        Check(surveyor.AttackDamage == 2 && surveyor.Health == 1 && surveyor.IsRace(Race.MECHANICAL), "Trench Surveyor enters as a 2/1 Mech");
        AnswerDredge(g, 0);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_928", "if the Dredged card is a Mech, draw it");
        Check(p.DeckZone.Count == deckStart - 1 && p.HandZone.Single() == mech, "the Mech left the deck for the hand");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var nonMech = q.DeckZone[0];
        int qDeck = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TSC_642");
        AnswerDredge(g2, 0);
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == qDeck && q.DeckZone.Last() == nonMech,
            "a non-Mech stays on top of the deck undrawn");
    }

    // [TID_703] Topple the Idol — 4-mana Demon Hunter spell: Dredge. Reveal it and deal damage equal to its Cost to all minions.
    private static void ToppleTheIdol()
    {
        CheckIdentity("TID_703", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var own = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TID_703");
        AnswerDredge(g, 0);
        Check(own.Health == 1 && enemy.Health == 1, "a 4-Cost Dredged card deals 4 damage to all minions");
        Check(own.AttackDamage == 4 && enemy.AttackDamage == 4, "the damage does not change Attack");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged by Topple the Idol");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        var own2 = Core2026Proof.Summon(q, "CS2_182");
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        q.DeckZone.AddGenerated(Cards.FromId("TSC_928"), q.Hero, position: 0, reveal: false); // 2-Cost Mech at the bottom
        Core2026Proof.Play(g2, q, "TID_703");
        AnswerDredge(g2, 0);
        Check(own2.Health == 3 && enemy2.Health == 3, "a 2-Cost Dredged card deals 2 damage to all minions");
        Check(q.DeckZone.Last().Card.Id == "TSC_928", "the Dredged 2-Cost card is on top of the deck");
    }

    // [TSC_002] Pufferfist — After your hero attacks, deal 1 damage to all enemies.
    private static void Pufferfist()
    {
        CheckIdentity("TSC_002", 3, 3, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe 3/2
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_002");
        var puffer = p.BoardZone.Single(m => m.Card.Id == "TSC_002");
        Check(puffer.AttackDamage == 3 && puffer.Health == 4 && puffer.IsRace(Race.PIRATE), "Pufferfist enters as a 3/4 Pirate");
        Check(p.Opponent.Hero.Damage == 0 && enemyMinion.Health == 5, "nothing is damaged before the hero attacks");
        HeroAttack(g, p);
        Check(p.Opponent.Hero.Damage == 4, "Pufferfist deals 1 to the enemy hero after the hero attacks (3 weapon + 1)");
        Check(enemyMinion.Health == 4, "Pufferfist deals 1 to all enemy minions");
        Check(p.Hero.Damage == 0 && puffer.Health == 4, "friendly characters are not damaged");
    }

    // [TSC_085] Cutlass Courier — After your hero attacks, draw a Pirate.
    private static void CutlassCourier()
    {
        CheckIdentity("TSC_085", 3, 2, 5);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106");
        p.DeckZone.AddGenerated(Cards.FromId("CS2_146"), p.Hero, position: 5, reveal: false); // Southsea Deckhand (Pirate)
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_085");
        var courier = p.BoardZone.Single(m => m.Card.Id == "TSC_085");
        Check(courier.AttackDamage == 2 && courier.Health == 5 && courier.IsRace(Race.PIRATE), "Cutlass Courier enters as a 2/5 Pirate");
        Check(p.HandZone.Count == 0, "Cutlass Courier draws nothing before the hero attacks");
        HeroAttack(g, p);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_146" && p.HandZone.Single().Card.IsRace(Race.PIRATE),
            "after the hero attacks, Cutlass Courier draws a Pirate");
        Check(p.DeckZone.Count == deck - 1, "exactly one card was drawn");
    }

    // [TID_704] Fossil Fanatic — After your hero attacks, draw a Fel spell.
    private static void FossilFanatic()
    {
        CheckIdentity("TID_704", 2, 2, 2);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106");
        p.DeckZone.AddGenerated(Cards.FromId("EX1_596"), p.Hero, position: 5, reveal: false); // Demonfire: Fel spell
        p.DeckZone.AddGenerated(Cards.FromId("CS2_029"), p.Hero, position: 7, reveal: false); // Fireball: Fire spell
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_704");
        var fanatic = p.BoardZone.Single(m => m.Card.Id == "TID_704");
        Check(fanatic.AttackDamage == 2 && fanatic.Health == 2, "Fossil Fanatic enters as a 2/2");
        HeroAttack(g, p);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "EX1_596", "Fossil Fanatic draws the Fel spell and not the Fire spell");
        Check(p.DeckZone.Count == deck - 1, "exactly one card was drawn");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "CS2_106");
        q.DeckZone.AddGenerated(Cards.FromId("CS2_029"), q.Hero, position: 5, reveal: false); // only a Fire spell
        Core2026Proof.Play(g2, q, "TID_704");
        HeroAttack(g2, q);
        Check(q.HandZone.Count == 0, "no Fel spell in the deck: nothing is drawn");
    }

    // [TSC_610] Glaiveshark — Battlecry: If your hero attacked this turn, deal 2 damage to all enemies.
    private static void Glaiveshark()
    {
        CheckIdentity("TSC_610", 4, 4, 3);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_610");
        var shark = p.BoardZone.Single(m => m.Card.Id == "TSC_610");
        Check(shark.AttackDamage == 4 && shark.Health == 3 && shark.IsRace(Race.BEAST), "Glaiveshark enters as a 4/3 Beast");
        Check(p.Opponent.Hero.Damage == 0 && enemyMinion.Health == 5, "the hero has not attacked: no damage is dealt");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        var enemyMinion2 = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Play(g2, p2, "CS2_106");
        HeroAttack(g2, p2);
        Check(p2.Opponent.Hero.Damage == 3 && enemyMinion2.Health == 5, "hero attacked with a 3-Attack weapon");
        Core2026Proof.Play(g2, p2, "TSC_610");
        Check(p2.Opponent.Hero.Damage == 5, "Glaiveshark deals 2 to the enemy hero after a hero attack");
        Check(enemyMinion2.Health == 3, "Glaiveshark deals 2 to all enemy minions");
        Check(p2.BoardZone.Single(m => m.Card.Id == "TSC_610").Health == 3, "Glaiveshark itself is not damaged");
    }

    // [TSC_917] Blackscale Brute + [TSC_917t] Firescale Berserker.
    private static void BlackscaleBrute()
    {
        CheckIdentity("TSC_917", 7, 5, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_917");
        var brute = p.BoardZone.Single(m => m.Card.Id == "TSC_917");
        Check(brute.AttackDamage == 5 && brute.Health == 6 && brute.HasTaunt && brute.IsRace(Race.NAGA), "Blackscale Brute enters as a 5/6 Taunt Naga");
        Check(p.BoardZone.Count == 1, "no weapon equipped: no Firescale Berserker is summoned");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, "CS2_106"); // Fiery War Axe
        Core2026Proof.Play(g2, p2, "TSC_917");
        var berserker = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "TSC_917t");
        Check(berserker != null && berserker.AttackDamage == 5 && berserker.Health == 6 && berserker.IsRush && berserker.IsRace(Race.NAGA) && !berserker.Card.Collectible,
            "with a weapon equipped, Blackscale Brute summons a 5/6 Rush Naga");
        Check(p2.BoardZone.Count == 2 && p2.BoardZone.Count(m => m.Card.Id == "TSC_917") == 1 && p2.Hero.Weapon != null,
            "board holds Blackscale Brute and one Firescale Berserker beside the equipped weapon");
    }

    // [TSC_923] Bioluminescence + TSC_923e — Give your minions Spell Damage +1.
    private static void Bioluminescence()
    {
        CheckIdentity("TSC_923", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p, "CS2_182");
        var b = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_923");
        Check(a.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_923e") == true && b.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_923e") == true,
            "Bioluminescence enchants every friendly minion with TSC_923e");
        Check(enemy.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_923e") != true, "enemy minions do not get Spell Damage");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: 6 damage
        Check(p.Opponent.Hero.Damage == 8, "each Bioluminescent minion adds +1 Spell Damage (Fireball 6 -> 8)");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_923");
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 6, "with no minions, Bioluminescence grants no Spell Damage (Fireball stays 6)");
    }

    // [TID_000] Spirit of the Tides + TID_000e — unspent Mana at end of turn: gain +1/+2.
    private static void SpiritOfTheTides()
    {
        CheckIdentity("TID_000", 2, 2, 2);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_000");
        var spirit = p.BoardZone.Single(m => m.Card.Id == "TID_000");
        Check(spirit.AttackDamage == 2 && spirit.Health == 2 && spirit.IsRace(Race.ELEMENTAL), "Spirit of the Tides enters as a 2/2 Elemental");
        Check(spirit.AppliedEnchantments == null, "no buff before the end of the turn");
        Core2026Proof.End(g);
        Check(spirit.AttackDamage == 3 && spirit.Health == 4 && spirit.AppliedEnchantments?.Any(e => e.Card.Id == "TID_000e") == true,
            "with unspent Mana, it gains +1/+2 at the end of your turn");
        Core2026Proof.End(g);
        Check(spirit.AttackDamage == 3 && spirit.Health == 4 && spirit.AppliedEnchantments.Count(e => e.Card.Id == "TID_000e") == 1,
            "it does not grow again at the end of the opponent's turn");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TID_000");
        var spirit2 = q.BoardZone.Single(m => m.Card.Id == "TID_000");
        q.UsedMana = q.BaseMana;
        Core2026Proof.End(g2);
        Check(spirit2.AttackDamage == 2 && spirit2.Health == 2 && spirit2.AppliedEnchantments == null,
            "with no unspent Mana, it does not grow");
    }

    // [TID_710] Snapdragon + TID_710e — Give all Battlecry minions in your deck +1/+1.
    private static void Snapdragon()
    {
        CheckIdentity("TID_710", 3, 3, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var battlecryMinion = (Minion)p.DeckZone.AddGenerated(Cards.FromId("TSC_646"), p.Hero, position: 5, reveal: false); // 2/4 Battlecry
        var plainMinion = (Minion)p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 6, reveal: false); // 1/3 no Battlecry
        var spell = p.DeckZone.AddGenerated(Cards.FromId("CS2_029"), p.Hero, position: 7, reveal: false);
        Core2026Proof.Play(g, p, "TID_710");
        var snap = p.BoardZone.Single(m => m.Card.Id == "TID_710");
        Check(snap.AttackDamage == 3 && snap.Health == 3 && snap.IsRace(Race.BEAST), "Snapdragon enters as a 3/3 Beast");
        Check(battlecryMinion.AttackDamage == 3 && battlecryMinion.Health == 5 && battlecryMinion.AppliedEnchantments?.Any(e => e.Card.Id == "TID_710e") == true,
            "Battlecry minions in the deck get +1/+1 from TID_710e");
        Check(plainMinion.AttackDamage == 1 && plainMinion.Health == 3 && plainMinion.AppliedEnchantments == null,
            "minions without Battlecry in the deck are untouched");
        Check(spell.Zone == p.DeckZone && spell.Cost == 4, "spells in the deck are untouched");
        Check(battlecryMinion.Zone == p.DeckZone && plainMinion.Zone == p.DeckZone, "buffed minions stay in the deck");
    }

    // [TSC_939] Forged in Flame — Destroy your weapon, then draw cards equal to its Attack.
    private static void ForgedInFlame()
    {
        CheckIdentity("TSC_939", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_913"); // 3/2 weapon with a bottom-of-deck Deathrattle
        Check(p.Hero.Weapon != null && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 2, "Azsharan Trident equipped");
        Core2026Proof.Play(g, p, "TSC_939");
        Check(p.Hero.Weapon == null, "Forged in Flame destroys your weapon");
        Check(p.DeckZone[0].Card.Id == "TSC_913t", "the destroyed weapon's Deathrattle resolved: Sunken Trident is on the bottom");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == deck - 2, "draws cards equal to the weapon's 3 Attack (+1 bottom token, -3 draws)");
        Check(p.BoardZone.Count == 0 && p.Hero.Armor == 0, "no minions or Armor are involved");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        int qDeck = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TSC_939");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == qDeck && q.Hero.Weapon == null, "with no weapon, Forged in Flame draws nothing");

        var g3 = NewGame(CardClass.WARRIOR);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_106"); // Fiery War Axe 3/2
        int rDeck = r.DeckZone.Count;
        Core2026Proof.Play(g3, r, "TSC_939");
        Check(r.HandZone.Count == 3 && r.DeckZone.Count == rDeck - 3 && r.Hero.Weapon == null, "a plain 3-Attack weapon draws exactly 3 cards");
    }

    // [TSC_828] Priestess Valishj — Battlecry: Refresh an empty Mana Crystal for each spell you've cast this turn.
    private static void PriestessValishj()
    {
        CheckIdentity("TSC_828", 1, 1, 1);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        PlayWithoutReset(g, p, "CS2_029", p.Opponent.Hero);
        Check(p.UsedMana == 8 && p.RemainingMana == 2, "two Fireballs spent 8 Mana this turn");
        PlayWithoutReset(g, p, "TSC_828");
        Check(p.BoardZone.Any(m => m.Card.Id == "TSC_828"), "Priestess Valishj enters play");
        Check(p.UsedMana == 7 && p.RemainingMana == 3, "two spells cast this turn refresh 2 empty Mana Crystals");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_828");
        Check(q.UsedMana == 1 && q.RemainingMana == 9, "no spells cast this turn: Valishj refreshes nothing");
    }

    // [TSC_213] Queensguard + TSC_213e — Battlecry: Gain +1/+1 for each spell you've cast this turn.
    private static void Queensguard()
    {
        CheckIdentity("TSC_213", 2, 2, 3);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        PlayWithoutReset(g, p, "CS2_029", p.Opponent.Hero);
        Check(p.UsedMana == 8, "two Fireballs spent 8 Mana this turn");
        var card = Core2026Proof.Add(p, "TSC_213");
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);
        Check(task != null && g.Process(task), "Queensguard play accepted from the current mana state");
        var guard = p.BoardZone.Single(m => m.Card.Id == "TSC_213");
        Check(guard.AttackDamage == 4 && guard.Health == 5, "Queensguard gains +1/+1 for each of the two spells cast this turn");
        Check(guard.AppliedEnchantments?.Count(e => e.Card.Id == "TSC_213e") == 2, "two official TSC_213e enchantments were applied");
        Check(p.UsedMana == 10 && p.RemainingMana == 0, "Queensguard cost 2 Mana");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_213");
        var guard2 = q.BoardZone.Single(m => m.Card.Id == "TSC_213");
        Check(guard2.AttackDamage == 2 && guard2.Health == 3 && guard2.AppliedEnchantments == null, "no spells cast: Queensguard stays a 2/3");
    }

    // [TID_005] Command of Neptulon + [TID_005t] Water Revenant.
    private static void CommandOfNeptulon()
    {
        CheckIdentity("TID_005", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_005");
        var elementals = p.BoardZone.Where(m => m.Card.Id == "TID_005t").ToArray();
        Check(elementals.Length == 2 && elementals.All(m => m.AttackDamage == 5 && m.Health == 4 && m.IsRush && m.IsRace(Race.ELEMENTAL) && !m.Card.Collectible),
            "Command of Neptulon summons two 5/4 Rush Elementals");
        Check(p.OverloadOwed == 1 && p.OverloadThisGame == 1, "Command of Neptulon books Overload (1) when cast");
        Check(p.BoardZone.Count == 2 && p.HandZone.Count == 0, "exactly two tokens enter the board");
    }

    // [TID_075] Shellshot — Deal $3 damage to a random enemy minion. Repeat this with 1 less damage.
    private static void Shellshot()
    {
        CheckIdentity("TID_075", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var a = Core2026Proof.Summon(p.Opponent, "CS2_200"); // Boulderfist Ogre 6/7
        var b = Core2026Proof.Summon(p.Opponent, "CS2_200");
        var c = Core2026Proof.Summon(p.Opponent, "CS2_200");
        Core2026Proof.Play(g, p, "TID_075");
        Check(a.Health + b.Health + c.Health == 15, "three 6/7 enemy minions took exactly 3 + 2 + 1 = 6 damage in total");
        Check(a.Health > 0 && b.Health > 0 && c.Health > 0 && a.AttackDamage == 6 && b.AttackDamage == 6 && c.AttackDamage == 6,
            "all three Ogres survive with 6 Attack each");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0 && p.BoardZone.Count == 0, "Shellshot only hits enemy minions");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var lone = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(g2, q, "TID_075");
        Check(lone.Health == 1, "with one enemy minion it takes 3, then 2, then 1 damage (7 -> 1)");
    }

    // [TID_708] Polymorph: Jellyfish + [TID_708t] Jellyfish.
    private static void PolymorphJellyfish()
    {
        CheckIdentity("TID_708", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var own = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "TID_708", own);
        Check(own.Card.Id == "TID_708t" && own.AttackDamage == 4 && own.Health == 1 && own.IsRace(Race.BEAST) && own.Controller == p && !own.Card.Collectible,
            "the targeted Yeti becomes a 4/1 Beast Jellyfish token");
        Check(Cards.FromId("TID_708t").Implemented && Cards.FromId("TID_708t")[GameTag.SPELLPOWER] == 2,
            "Jellyfish carries the printed Spell Damage +2");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball 6 + 2 Spell Damage
        Check(p.Opponent.Hero.Damage == 8, "the Jellyfish's Spell Damage +2 raises Fireball from 6 to 8");
        Check(p.BoardZone.Single().Card.Id == "TID_708t" && p.BoardZone.Single().Health == 1, "the Jellyfish stays a 4/1");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var enemy = Core2026Proof.Summon(p2.Opponent, "CS2_182");
        Core2026Proof.Play(g2, p2, "TID_708", enemy);
        Check(enemy.Card.Id == "TID_708t" && enemy.Controller == p2.Opponent && enemy.Zone == p2.Opponent.BoardZone,
            "an enemy minion can be transformed as well");
    }

    // [TSC_648] Coral Keeper + [TSC_648t] Coral Elemental.
    private static void CoralKeeper()
    {
        CheckIdentity("TSC_648", 5, 3, 4);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_648");
        Check(p.BoardZone.Count(m => m.Card.Id == "TSC_648t") == 0, "no spell school cast this game: no Coral Elementals");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero); // Fireball: Fire (2)
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero); // Frostbolt: Frost (3)
        Core2026Proof.Play(g2, q, "TSC_923");                  // Bioluminescence: Nature (4)
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero); // Fireball again: same school
        Core2026Proof.Play(g2, q, "TSC_648");
        var elementals = q.BoardZone.Where(m => m.Card.Id == "TSC_648t").ToArray();
        Check(elementals.Length == 3 && elementals.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.ELEMENTAL) && !m.Card.Collectible),
            "summons one 3/3 Elemental for each of the three distinct spell schools cast this game");
        Check(q.BoardZone.Count == 4, "Coral Keeper plus three Coral Elementals are on the board");
    }

    // [TSC_652] Green-Thumb Gardener — refresh Mana equal to the highest Cost spell in hand.
    private static void GreenThumbGardener()
    {
        CheckIdentity("TSC_652", 6, 5, 5);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_652");
        Check(p.UsedMana == 6 && p.RemainingMana == 4, "no spell in hand: refreshes nothing (6 Mana spent)");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        Core2026Proof.Add(q, "CS2_024"); // Frostbolt cost 2
        Core2026Proof.Add(q, "CS2_029"); // Fireball cost 4 (highest spell)
        Core2026Proof.Add(q, "CS2_182"); // minion: ignored
        var gardener = Core2026Proof.Add(q, "TSC_652");
        var task = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == gardener.Id);
        Check(task != null && g2.Process(task), "Green-Thumb Gardener play accepted");
        Check(q.BoardZone.Any(m => m.Card.Id == "TSC_652"), "Green-Thumb Gardener enters play");
        Check(q.UsedMana == 2 && q.RemainingMana == 8, "refreshes 4 empty Mana Crystals equal to the highest Cost spell in hand (6 - 4 = 2 spent)");
    }

    // [TSC_943] + TSC_943e — give all weapons in hand, deck and battlefield +1/+1.
    private static void LadyAshvane()
    {
        CheckIdentity("TSC_943", 5, 5, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106"); // equipped Fiery War Axe 3/2
        var handWeapon = (Weapon)Core2026Proof.Add(p, "CS2_112"); // Arcanite Reaper 5/2 in hand
        var deckWeapon = (Weapon)p.DeckZone.AddGenerated(Cards.FromId("CS2_112"), p.Hero, position: 5, reveal: false);
        var handMinion = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_943");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "CS2_106" && p.Hero.Weapon.AttackDamage == 4 && p.Hero.Weapon.Durability == 3,
            "the equipped weapon gets +1/+1 (3/2 -> 4/3)");
        Check(handWeapon.AttackDamage == 6 && handWeapon.Durability == 3 && handWeapon.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_943e") == true,
            "the weapon in hand gets +1/+1 (5/2 -> 6/3)");
        Check(deckWeapon.AttackDamage == 6 && deckWeapon.Durability == 3, "the weapon in the deck gets +1/+1 (5/2 -> 6/3)");
        Check(handMinion.AttackDamage == 4 && handMinion.Health == 5, "minions in hand are untouched");
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_943").Health == 5, "Lady Ashvane itself enters unbuffed as a 5/5");
    }

    // [TSC_072] Conch's Call — Draw a Naga and a spell.
    private static void ConchsCall()
    {
        CheckIdentity("TSC_072", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        p.DeckZone.AddGenerated(Cards.FromId("TSC_648"), p.Hero, position: 5, reveal: false); // Coral Keeper: Naga
        p.DeckZone.AddGenerated(Cards.FromId("CS2_029"), p.Hero, position: 7, reveal: false); // Fireball: spell
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_072");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "TSC_648") && p.HandZone.Any(c => c.Card.Id == "CS2_029"),
            "Conch's Call draws the Naga and the spell");
        Check(p.DeckZone.Count == deck - 2, "two cards left the deck");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        q.DeckZone.AddGenerated(Cards.FromId("CS2_029"), q.Hero, position: 5, reveal: false);
        int qDeck = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TSC_072");
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_029" && q.DeckZone.Count == qDeck - 1,
            "without a Naga in the deck, only the spell is drawn");
    }

    // [TSC_608] Abyssal Depths — Draw your two lowest Cost minions.
    private static void AbyssalDepths()
    {
        CheckIdentity("TSC_608", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        p.DeckZone.AddGenerated(Cards.FromId("CS2_171"), p.Hero, position: 5, reveal: false);  // Stonetusk Boar: 1-Cost
        p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 6, reveal: false);  // Security Automaton: 2-Cost
        var four = p.DeckZone.AddGenerated(Cards.FromId("CS2_182"), p.Hero, position: 7, reveal: false); // Yeti: 4-Cost
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_608");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "CS2_171") && p.HandZone.Any(c => c.Card.Id == "TSC_928"),
            "Abyssal Depths draws the two lowest Cost minions (1-Cost and 2-Cost)");
        Check(!p.HandZone.Any(c => c.Card.Id == "CS2_182") && four.Zone == p.DeckZone && p.DeckZone.Count == deck - 2,
            "the 4-Cost minion and all other cards stay in the deck");
    }

    // [TSC_963] Filletfighter — 1-mana 3/1 Pirate: Battlecry: Deal 1 damage.
    private static void Filletfighter()
    {
        CheckIdentity("TSC_963", 1, 3, 1);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_963", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 1, "Filletfighter Battlecry deals 1 damage to the targeted enemy hero");
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_963").IsRace(Race.PIRATE), "Filletfighter enters as a 3/1 Pirate");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(g2, q, "TSC_963", victim);
        Check(victim.Health == 4 && q.Opponent.Hero.Damage == 0, "Filletfighter can target a minion for 1 damage");
    }

    // [TSC_925] Rock Bottom + [TSC_925t] Coldlight Lurker.
    private static void RockBottom()
    {
        CheckIdentity("TSC_925", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var murloc = p.DeckZone.AddGenerated(Cards.FromId("CS2_168"), p.Hero, position: 0, reveal: false); // bottom-most: Murloc
        Core2026Proof.Play(g, p, "TSC_925");
        var first = p.BoardZone.Where(m => m.Card.Id == "TSC_925t").ToArray();
        Check(first.Length == 1 && first[0].AttackDamage == 1 && first[0].Health == 1 && first[0].IsRace(Race.MURLOC) && !first[0].Card.Collectible,
            "Rock Bottom first summons a 1/1 Coldlight Lurker Murloc");
        AnswerDredge(g, 0);
        Check(p.BoardZone.Count(m => m.Card.Id == "TSC_925t") == 2, "when the Dredged card is also a Murloc, summon one more Coldlight Lurker");
        Check(p.DeckZone.Last() == murloc, "the Dredged Murloc is put on top of the deck");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var yeti = q.DeckZone[0];
        Core2026Proof.Play(g2, q, "TSC_925");
        Check(q.BoardZone.Count(m => m.Card.Id == "TSC_925t") == 1, "Rock Bottom summons one 1/1 Murloc before Dredge");
        AnswerDredge(g2, 0); // a non-Murloc Yeti
        Check(q.BoardZone.Count(m => m.Card.Id == "TSC_925t") == 1, "a non-Murloc Dredged card does not summon a second Murloc");
        Check(q.DeckZone.Last() == yeti, "the Dredged Yeti is put on top of the deck");
    }

    // [TSC_938] Treasure Guard — 3-mana 1/5 Taunt Naga: Deathrattle: Draw a card.
    private static void TreasureGuard()
    {
        CheckIdentity("TSC_938", 3, 1, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_938");
        var guard = p.BoardZone.Single(m => m.Card.Id == "TSC_938");
        Check(guard.AttackDamage == 1 && guard.Health == 5 && guard.HasTaunt && guard.IsRace(Race.NAGA), "Treasure Guard enters as a 1/5 Taunt Naga");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deck, "nothing is drawn while it is alive");
        Core2026Proof.Kill(g, guard);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deck - 1, "Deathrattle draws one card");
    }

    // [TSC_060] Shimmering Sunfish — Battlecry: If you're holding a Holy spell, gain Taunt and Divine Shield.
    private static void ShimmeringSunfish()
    {
        CheckIdentity("TSC_060", 3, 2, 5);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Add(p, "CS2_092"); // Blessing of Kings: Holy spell
        Core2026Proof.Play(g, p, "TSC_060");
        var sunfish = p.BoardZone.Single(m => m.Card.Id == "TSC_060");
        Check(sunfish.AttackDamage == 2 && sunfish.Health == 5 && sunfish.IsRace(Race.BEAST), "Shimmering Sunfish enters as a 2/5 Beast");
        Check(sunfish.HasTaunt && sunfish.HasDivineShield, "holding a Holy spell: gains Taunt and Divine Shield");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        Core2026Proof.Add(q, "CS2_029"); // Fireball: non-Holy spell
        Core2026Proof.Play(g2, q, "TSC_060");
        var fish2 = q.BoardZone.Single(m => m.Card.Id == "TSC_060");
        Check(!fish2.HasTaunt && !fish2.HasDivineShield, "holding only a non-Holy spell: gains neither keyword");

        var g3 = NewGame(CardClass.PALADIN);
        var r = g3.Player1;
        Core2026Proof.Add(r, "CS2_182"); // minion only
        Core2026Proof.Play(g3, r, "TSC_060");
        var fish3 = r.BoardZone.Single(m => m.Card.Id == "TSC_060");
        Check(!fish3.HasTaunt && !fish3.HasDivineShield, "holding no spell: gains neither keyword");
    }

    // [TSC_946] Urchin Spines + TSC_946e — Your spells this turn are Poisonous.
    private static void UrchinSpines()
    {
        CheckIdentity("TSC_946", 1, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.HUNTER);
        var pp = plain.Player1;
        var normalVictim = Core2026Proof.Summon(pp.Opponent, "CS2_182");
        Core2026Proof.Play(plain, pp, "CS2_024", normalVictim); // Frostbolt: 3 damage
        Check(!normalVictim.IsDead && normalVictim.Health == 2 && normalVictim.Zone == pp.Opponent.BoardZone,
            "without Urchin Spines, Frostbolt leaves a 4/5 Yeti alive at 2 Health");

        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_946");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_946e") == true, "Urchin Spines attaches the one-turn TSC_946e actor to the controller");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_024", victim);
        Check(victim.IsDead && victim.Zone == p.Opponent.GraveyardZone, "this turn's spells are Poisonous: Frostbolt's 3 damage destroys the damaged Yeti");
        Core2026Proof.End(g);
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_946e") != true, "TSC_946e expires at the end of the turn");
        Core2026Proof.End(g);
        var laterVictim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "CS2_024", laterVictim);
        Check(!laterVictim.IsDead && laterVictim.Health == 2, "on the next turn the spells are no longer Poisonous");
    }

    // [TSC_827] Vicious Slitherspear + TSC_827e — After you cast a spell, gain +1 Attack until your next turn.
    private static void ViciousSlitherspear()
    {
        CheckIdentity("TSC_827", 1, 1, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_827");
        var spear = p.BoardZone.Single(m => m.Card.Id == "TSC_827");
        Check(spear.AttackDamage == 1 && spear.Health == 3 && spear.IsRace(Race.NAGA), "Vicious Slitherspear enters as a 1/3 Naga");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Check(spear.AttackDamage == 2, "after a friendly spell it gains +1 Attack");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(spear.AttackDamage == 3 && spear.AppliedEnchantments?.Count(e => e.Card.Id == "TSC_827e") == 2, "a second spell adds another +1 Attack (TSC_827e twice)");
        Core2026Proof.End(g);
        Check(spear.AttackDamage == 3, "the +1 Attack effects remain during the opponent's turn");
        Core2026Proof.End(g);
        Check(spear.AttackDamage == 1 && spear.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_827e") != true, "at the start of your next turn the buffs expire");
    }

    // [TSC_073] Raj Naz'jan — After you cast a spell, deal damage equal to its Cost to the enemy Hero.
    private static void RajNazjan()
    {
        CheckIdentity("TSC_073", 2, 2, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_073");
        var raj = p.BoardZone.Single(m => m.Card.Id == "TSC_073");
        Check(raj.AttackDamage == 2 && raj.Health == 3 && raj.IsRace(Race.NAGA), "Raj Naz'jan enters as a 2/3 Naga");
        Check(p.Opponent.Hero.Damage == 0, "no damage before a spell is cast");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: 6 damage, Cost 4
        Check(p.Opponent.Hero.Damage == 10, "Fireball deals 6 and Raj Naz'jan deals damage equal to its 4 Cost");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: 3 damage, Cost 2
        Check(p.Opponent.Hero.Damage == 15, "Frostbolt deals 3 and Raj Naz'jan deals damage equal to its 2 Cost");
        Core2026Proof.Play(g, p, "TSC_938"); // a minion, not a spell
        Check(p.Opponent.Hero.Damage == 15, "playing a minion does not trigger Raj Naz'jan");
    }

    // [TSC_829] Naga Giant — Costs (1) less for each Mana you've spent on spells this game.
    private static void NagaGiant()
    {
        CheckIdentity("TSC_829", 20, 8, 8);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var giant = (Minion)Core2026Proof.Add(p, "TSC_829");
        Check(giant.AttackDamage == 8 && giant.Health == 8 && giant.IsRace(Race.NAGA), "Naga Giant is an 8/8 Naga");
        Check(giant.Cost == 20, "with no Mana spent on spells, Naga Giant costs 20");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: 4 Mana
        Check(giant.Cost == 16, "4 Mana spent on a spell reduces its Cost by 4");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: 2 Mana
        Check(giant.Cost == 14, "6 Mana spent on spells reduces its Cost to 14");
        Core2026Proof.Play(g, p, "CS2_182"); // Yeti: 4 Mana on a minion
        Check(giant.Cost == 14, "Mana spent on a minion does not reduce its Cost");
    }

    // [TSC_061] The Garden's Grace + TSC_061e — +4/+4 and Divine Shield; costs (1) less per Mana spent on Holy spells.
    private static void GardensGrace()
    {
        CheckIdentity("TSC_061", 10, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var friendly = Core2026Proof.Summon(p, "CS2_182"); // 4/5 Yeti
        var grace = (Spell)Core2026Proof.Add(p, "TSC_061");
        Check(grace.Cost == 10, "with no Holy spell cast, The Garden's Grace costs 10");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: 4 Mana, not Holy
        Check(grace.Cost == 10, "Mana spent on a non-Holy spell does not reduce its Cost");
        Core2026Proof.Play(g, p, "CS2_092", friendly); // Blessing of Kings: 4 Mana, Holy
        Check(friendly.AttackDamage == 8 && friendly.Health == 9, "Blessing of Kings gave the Yeti +4/+4");
        Check(grace.Cost == 6, "4 Mana spent on a Holy spell reduces The Garden's Grace by 4");
        Core2026Proof.PlayEntity(g, p, grace, friendly);
        Check(friendly.AttackDamage == 12 && friendly.Health == 13, "The Garden's Grace gives +4/+4 (8/9 -> 12/13)");
        Check(friendly.HasDivineShield && friendly.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_061e") == true, "The Garden's Grace also grants Divine Shield through TSC_061e");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        var target = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(g2, q, "TSC_061", target);
        Check(target.AttackDamage == 8 && target.Health == 9 && target.HasDivineShield, "at full Cost it still gives +4/+4 and Divine Shield");
    }

    // [TSC_932] Blood in the Water + [TSC_932t] Tiger Shark.
    private static void BloodInTheWater()
    {
        CheckIdentity("TSC_932", 6, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_932", victim);
        Check(victim.Health == 2 && !victim.IsDead, "deals 3 damage to the targeted enemy minion");
        var shark = p.BoardZone.SingleOrDefault(m => m.Card.Id == "TSC_932t");
        Check(shark != null && shark.AttackDamage == 5 && shark.Health == 5 && shark.IsRush && shark.IsRace(Race.BEAST) && !shark.Card.Collectible,
            "summons a 5/5 Rush Beast Tiger Shark token");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        var own = Core2026Proof.Summon(q, "CS2_182");
        var card = Core2026Proof.Add(q, "TSC_932");
        Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.Target?.Id == own.Id),
            "friendly minions are not legal targets for 'an enemy'");
        Core2026Proof.PlayEntity(g2, q, card, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 3 && q.BoardZone.Count(m => m.Card.Id == "TSC_932t") == 1, "it can target the enemy hero and still summons the Shark");
    }

    // [TSC_957] Chum Bucket + TSC_957e — Give all Murlocs in your hand +1/+1. Repeat for each Murloc you control.
    private static void ChumBucket()
    {
        CheckIdentity("TSC_957", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Summon(p, "CS2_168"); // Murloc Raider 2/1
        Core2026Proof.Summon(p, "CS2_168");
        var boardYeti = Core2026Proof.Summon(p, "CS2_182");
        var handA = (Minion)Core2026Proof.Add(p, "CS2_168");
        var handB = (Minion)Core2026Proof.Add(p, "CS2_168");
        var handYeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_957");
        Check(handA.AttackDamage == 5 && handA.Health == 4 && handB.AttackDamage == 5 && handB.Health == 4,
            "hand Murlocs get +1/+1 three times (once + once per two Murlocs controlled): 2/1 -> 5/4");
        Check(handA.AppliedEnchantments?.Count(e => e.Card.Id == "TSC_957e") == 3, "each hand Murloc carries three TSC_957e actors");
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 5 && handYeti.AppliedEnchantments == null, "non-Murlocs in hand are untouched");
        Check(boardYeti.AttackDamage == 4 && boardYeti.Health == 5, "battlefield minions are not buffed");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var lone = (Minion)Core2026Proof.Add(q, "CS2_168");
        Core2026Proof.Play(g2, q, "TSC_957");
        Check(lone.AttackDamage == 3 && lone.Health == 2 && lone.AppliedEnchantments?.Count(e => e.Card.Id == "TSC_957e") == 1,
            "with no Murlocs controlled the effect applies once (2/1 -> 3/2)");
    }

    // [TID_707] Submerged Spacerock — Deathrattle: Add two random Arcane Mage spells to your hand. They are Temporary.
    private static void SubmergedSpacerock()
    {
        CheckIdentity("TID_707", 2, 2, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_707");
        var rock = p.BoardZone.Single(m => m.Card.Id == "TID_707");
        Check(rock.AttackDamage == 2 && rock.Health == 2 && rock.IsRace(Race.ELEMENTAL), "Submerged Spacerock enters as a 2/2 Elemental");
        Check(p.HandZone.Count == 0, "nothing is added while it is alive");
        Core2026Proof.Kill(g, rock);
        Check(p.HandZone.Count == 2, "Deathrattle adds two spells to hand");
        foreach (var card in p.HandZone)
        {
            Check(card.Card.Type == CardType.SPELL && card.Card[GameTag.SPELL_SCHOOL] == 1 && card.Card.Implemented,
                "generated card is an implemented Arcane spell: " + card.Card.Id);
            Check(card.Card.Class == CardClass.MAGE || card.Card[GameTag.MULTIPLE_CLASSES] != 0,
                "generated spell is a Mage spell: " + card.Card.Id);
            Check(TemporaryRules.IsTemporary(card), "generated spell is Temporary: " + card.Card.Id);
        }
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 0, "Temporary spells expire at the end of the turn");
    }

    // [TID_931] Jackpot! — Add two random spells from other classes that cost (5) or more to your hand.
    private static void Jackpot()
    {
        CheckIdentity("TID_931", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_931");
        Check(p.HandZone.Count == 2, "Jackpot! adds two spells to hand");
        foreach (var card in p.HandZone)
        {
            Check(card.Card.Type == CardType.SPELL && card.Card.Cost >= 5 && card.Card.Implemented,
                "generated card is an implemented spell costing (5) or more: " + card.Card.Id);
            Check(card.Card.Class != CardClass.ROGUE && card.Card.Class != CardClass.NEUTRAL && card.Card[GameTag.MULTIPLE_CLASSES] == 0 ||
                card.Card.Class != CardClass.ROGUE && card.Card.Class != CardClass.NEUTRAL,
                "generated spell comes from another class: " + card.Card.Id);
            Check(!TemporaryRules.IsTemporary(card), "Jackpot! spells are not Temporary: " + card.Card.Id);
        }
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Type == CardType.SPELL), "the two spells stay in hand at the end of the turn");
    }

    // [TSC_645] Stormcoil Mothership — Deathrattle: Summon two random Mechs that cost (3) or less.
    private static void StormcoilMothership()
    {
        CheckIdentity("TSC_645", 6, 5, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_645");
        var ship = p.BoardZone.Single(m => m.Card.Id == "TSC_645");
        Check(ship.AttackDamage == 5 && ship.Health == 4 && ship.IsRush && ship.IsRace(Race.MECHANICAL), "Stormcoil Mothership enters as a 5/4 Rush Mech");
        Core2026Proof.Kill(g, ship);
        var summoned = p.BoardZone.ToArray();
        Check(summoned.Length >= 2, "Deathrattle summons at least two Mechs (got " + summoned.Length + ")");
        Check(summoned.All(m => m.Card.Type == CardType.MINION && m.Card.IsRace(Race.MECHANICAL) && m.Card.Cost <= 3 && m.Card.Collectible && m.Card.Implemented),
            "every directly summoned minion is an implemented collectible Mech costing (3) or less");
        Check(summoned.All(m => m.Card.Id != "TSC_645"), "the Mothership never summons itself");
        Check(summoned.Any(m => m.Card.Id != "TSC_645" && m.Card.Cost <= 3 && m.Card.IsRace(Race.MECHANICAL)), "the Mechs came from the cost-(3)-or-less Mech pool");
    }

    // [TID_715] Clash of the Colossals + TID_715e — Add a random Colossal minion to both hands. Yours costs (2) less.
    private static void ClashOfTheColossals()
    {
        CheckIdentity("TID_715", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_715");
        Check(p.HandZone.Count == 1 && p.Opponent.HandZone.Count == 1, "both players receive one card");
        var mine = p.HandZone.Single();
        var theirs = p.Opponent.HandZone.Single();
        Check(mine.Card.Id == theirs.Card.Id, "both players receive the same random Colossal minion");
        Check(mine.Card.Type == CardType.MINION && mine.Card[(GameTag)2247] == 1 && mine.Card.ColossalAppendageIds?.Count > 0,
            "the chosen card is a Colossal minion");
        Check(mine.Card.Implemented && mine.Card.Collectible, "the chosen Colossal is an implemented collectible card");
        Check(mine.Controller == p && theirs.Controller == p.Opponent, "each copy is in its recipient's hand");
        Check(theirs.Cost == theirs.Card.Cost, "the opponent's copy costs the full printed Cost");
        Check(mine.Cost == Math.Max(0, mine.Card.Cost - 2), "your copy costs (2) less");
        Check(mine.AppliedEnchantments?.Any(e => e.Card.Id == "TID_715e") == true && theirs.AppliedEnchantments == null, "only your copy carries TID_715e Colossal Advantage");
    }

    // [TID_920] Drown — Put an enemy minion on the bottom of your deck.
    private static void Drown()
    {
        CheckIdentity("TID_920", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int deck = p.DeckZone.Count;
        int opponentDeck = p.Opponent.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_920", victim);
        Check(victim.Zone == p.DeckZone && victim.Controller == p && p.DeckZone[0] == victim && p.DeckZone.Count == deck + 1,
            "the enemy minion is put on the bottom of the caster's deck");
        Check(victim[GameTag.ZONE] == (int)Zone.DECK && victim.ZonePosition == 0, "the moved minion is a deck card at the bottom position");
        Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.DeckZone.Count == opponentDeck && p.Opponent.GraveyardZone.Count == 0,
            "it leaves the opponent's board without dying and does not enter the opponent's deck");
        Check(p.HandZone.Count == 0 && p.GraveyardZone.Count == 1, "Drown itself goes to the caster's graveyard");
    }

    // [TSC_933] Bootstrap Sunkeneer — Combo: Put an enemy minion on the bottom of your opponent's deck.
    private static void BootstrapSunkeneer()
    {
        CheckIdentity("TSC_933", 5, 4, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int opponentDeck = p.Opponent.DeckZone.Count;
        int ownDeck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "GAME_005"); // The Coin activates Combo
        Core2026Proof.Play(g, p, "TSC_933", victim);
        var sunkeneer = p.BoardZone.Single(m => m.Card.Id == "TSC_933");
        Check(sunkeneer.AttackDamage == 4 && sunkeneer.Health == 4 && sunkeneer.IsRace(Race.PIRATE), "Bootstrap Sunkeneer enters as a 4/4 Pirate");
        Check(victim.Zone == p.Opponent.DeckZone && victim.Controller == p.Opponent && p.Opponent.DeckZone[0] == victim &&
            p.Opponent.DeckZone.Count == opponentDeck + 1, "Combo puts the enemy minion on the bottom of the opponent's deck");
        Check(victim[GameTag.ZONE] == (int)Zone.DECK && victim.ZonePosition == 0, "the moved minion is a deck card at the bottom position");
        Check(p.Opponent.BoardZone.Count == 0 && p.DeckZone.Count == ownDeck && p.Opponent.GraveyardZone.Count == 0,
            "it neither dies nor enters the Rogue's deck");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        var victim2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        int qOpponentDeck = q.Opponent.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TSC_933", victim2);
        Check(q.BoardZone.Single(m => m.Card.Id == "TSC_933").AttackDamage == 4, "without Combo the 4/4 body still enters");
        Check(victim2.Zone == q.Opponent.BoardZone && victim2.Health == 5 && q.Opponent.DeckZone.Count == qOpponentDeck,
            "without Combo the targeted enemy minion stays on the board");
    }

    // [TSC_217] Wayward Sage + TSC_217e — Outcast: Reduce the Cost of the left and right-most cards in your hand by (1).
    private static void WaywardSage()
    {
        CheckIdentity("TSC_217", 2, 2, 2);
        // Left-most play: the Sage enters at hand position 0.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var sage = (Minion)Core2026Proof.Add(p, "TSC_217");
        var frost = (Spell)Core2026Proof.Add(p, "CS2_024"); // Frostbolt, Cost 2
        var fire = (Spell)Core2026Proof.Add(p, "CS2_029");  // Fireball, Cost 4 (middle)
        var kings = (Spell)Core2026Proof.Add(p, "CS2_092"); // Blessing of Kings, Cost 4
        Check(sage.ZonePosition == 0 && frost.ZonePosition == 1 && fire.ZonePosition == 2 && kings.ZonePosition == 3,
            "hand setup: Sage is left-most, Frostbolt/Fireball/Blessing follow");
        Core2026Proof.PlayEntity(g, p, sage);
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_217").AttackDamage == 2, "Wayward Sage enters as a 2/2");
        Check(frost.Cost == 1, "left-most card (Frostbolt 2) costs (1) less");
        Check(kings.Cost == 3, "right-most card (Blessing of Kings 4) costs (1) less");
        Check(fire.Cost == 4 && fire.AppliedEnchantments == null, "the middle card is untouched");
        Check(frost.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_217e") == true && kings.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_217e") == true,
            "TSC_217e was applied to both edge cards");

        // Middle play: Outcast is inactive.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        var left = (Spell)Core2026Proof.Add(q, "CS2_024");
        var middle = (Minion)Core2026Proof.Add(q, "TSC_217");
        var right = (Spell)Core2026Proof.Add(q, "CS2_029");
        Check(middle.ZonePosition == 1, "hand setup: Sage is in the middle");
        Core2026Proof.PlayEntity(g2, q, middle);
        Check(q.BoardZone.Single(m => m.Card.Id == "TSC_217").AttackDamage == 2, "Wayward Sage enters as a 2/2 from the middle too");
        Check(left.Cost == 2 && right.Cost == 4 && left.AppliedEnchantments == null && right.AppliedEnchantments == null,
            "playing Wayward Sage from the middle does not reduce any Cost");

        // Right-most play: Outcast is active from the other edge.
        var g3 = NewGame(CardClass.DEMONHUNTER);
        var r = g3.Player1;
        var left3 = (Spell)Core2026Proof.Add(r, "CS2_024");
        var mid3 = (Spell)Core2026Proof.Add(r, "CS2_029");
        var right3 = (Spell)Core2026Proof.Add(r, "CS2_092");
        var sage3 = (Minion)Core2026Proof.Add(r, "TSC_217");
        Check(sage3.ZonePosition == 3, "hand setup: Sage is right-most");
        Core2026Proof.PlayEntity(g3, r, sage3);
        Check(left3.Cost == 1 && right3.Cost == 3 && mid3.Cost == 4, "right-most play reduces the new left-most and right-most cards by (1)");
    }

    // [TSC_054] Mecha-Shark — After you summon a Mech, deal 3 damage randomly split among all enemies.
    private static void MechaShark()
    {
        CheckIdentity("TSC_054", 3, 4, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7 Boulderfist Ogre
        Core2026Proof.Play(g, p, "TSC_054");
        var shark = p.BoardZone.Single(m => m.Card.Id == "TSC_054");
        Check(shark.AttackDamage == 4 && shark.Health == 3 && shark.IsRace(Race.MECHANICAL), "Mecha-Shark enters as a 4/3 Mech");
        Check(p.Opponent.Hero.Damage == 0 && ogre.Health == 7, "its own summon does not trigger Mecha-Shark");
        Core2026Proof.Play(g, p, "TSC_928"); // Security Automaton: another Mech
        int dealt = p.Opponent.Hero.Damage + (7 - ogre.Health);
        Check(dealt == 3, "summoning a Mech deals 3 damage randomly split among all enemies (total dealt " + dealt + ")");
        Check(p.Hero.Damage == 0 && shark.Health == 3 && p.BoardZone.Single(m => m.Card.Id == "TSC_928").Health == 3,
            "friendly characters are not hit by the 3 damage");
        Core2026Proof.Play(g, p, "TSC_928");
        int dealt2 = p.Opponent.Hero.Damage + (7 - ogre.Health);
        Check(dealt2 - dealt == 3, "each further Mech another 3 damage is split among the enemies");
    }

    // [TSC_055] Seafloor Gateway + TSC_055e — Draw a Mech. Reduce the Cost of Mechs in your hand by (1).
    private static void SeafloorGateway()
    {
        CheckIdentity("TSC_055", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 5, reveal: false); // 2-Cost Mech in deck
        var handMech = (Minion)Core2026Proof.Add(p, "TSC_646t"); // 1-Cost Mech in hand
        var handYeti = (Minion)Core2026Proof.Add(p, "CS2_182");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_055");
        Check(p.HandZone.Count == 3, "Seafloor Gateway draws a Mech and keeps the rest of the hand");
        var drawn = p.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TSC_928");
        Check(drawn != null && drawn.Cost == 1 && drawn.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_055e") == true,
            "the drawn 2-Cost Mech is in hand and costs (1) less");
        Check(handMech.Cost == 0 && handMech.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_055e") == true,
            "the Mech already in hand gets Costs (1) less (1 -> 0)");
        Check(handYeti.Cost == 4 && handYeti.AppliedEnchantments == null, "a non-Mech in hand is untouched");
        Check(p.DeckZone.Count == deck - 1, "exactly the Mech left the deck");
    }

    // [TSC_942] Obsidiansmith — Dredge. If it's a minion or a weapon, give it +1/+1.
    private static void Obsidiansmith()
    {
        CheckIdentity("TSC_942", 2, 3, 2);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var mech = (Minion)p.DeckZone.AddGenerated(Cards.FromId("TSC_928"), p.Hero, position: 0, reveal: false); // 1/3 Mech
        Core2026Proof.Play(g, p, "TSC_942");
        var smith = p.BoardZone.Single(m => m.Card.Id == "TSC_942");
        Check(smith.AttackDamage == 3 && smith.Health == 2 && smith.IsRace(Race.PIRATE), "Obsidiansmith enters as a 3/2 Pirate");
        AnswerDredge(g, 0);
        Check(mech.Zone == p.DeckZone && p.DeckZone.Last() == mech, "the Dredged Mech is on top of the deck");
        Check(mech.AttackDamage == 2 && mech.Health == 4 && mech.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_942e") == true,
            "minion Dredge: +1/+1 (1/3 -> 2/4) with TSC_942e");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var axe = (Weapon)q.DeckZone.AddGenerated(Cards.FromId("CS2_106"), q.Hero, position: 0, reveal: false); // Fiery War Axe 3/2
        Core2026Proof.Play(g2, q, "TSC_942");
        AnswerDredge(g2, 0);
        Check(axe.Zone == q.DeckZone && q.DeckZone.Last() == axe, "the Dredged weapon is on top of the deck");
        Check(axe.AttackDamage == 4 && axe.Durability == 3, "weapon Dredge: +1/+1 (3/2 -> 4/3)");

        var g3 = NewGame(CardClass.WARRIOR);
        var r = g3.Player1;
        var fire = (Spell)r.DeckZone.AddGenerated(Cards.FromId("CS2_029"), r.Hero, position: 0, reveal: false);
        Core2026Proof.Play(g3, r, "TSC_942");
        AnswerDredge(g3, 0);
        Check(fire.Zone == r.DeckZone && fire.Cost == 4 && fire.AppliedEnchantments == null, "a Dredged spell is left unchanged");
    }

    // [TSC_083] Seafloor Savior — Dredge. If it's a minion, give it this minion's Attack and Health.
    private static void SeafloorSavior()
    {
        CheckIdentity("TSC_083", 2, 2, 2);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var bottomYeti = (Minion)p.DeckZone[0]; // 4/5 Yeti at the bottom
        Core2026Proof.Play(g, p, "TSC_083");
        var savior = p.BoardZone.Single(m => m.Card.Id == "TSC_083");
        Check(savior.AttackDamage == 2 && savior.Health == 2 && savior.IsRace(Race.MECHANICAL), "Seafloor Savior enters as a 2/2 Mech");
        AnswerDredge(g, 0);
        Check(bottomYeti.Zone == p.DeckZone && p.DeckZone.Last() == bottomYeti, "the Dredged minion is on top of the deck");
        Check(bottomYeti.AttackDamage == 2 && bottomYeti.Health == 2 && bottomYeti.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_083e") == true,
            "the Dredged minion's Attack and Health are set to this minion's 2/2 through TSC_083e");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        var spell = (Spell)q.DeckZone.AddGenerated(Cards.FromId("CS2_029"), q.Hero, position: 0, reveal: false);
        Core2026Proof.Play(g2, q, "TSC_083");
        AnswerDredge(g2, 0);
        Check(spell.Zone == q.DeckZone && spell.Cost == 4 && spell.AppliedEnchantments == null, "a Dredged spell is left unchanged");
    }

    // [TSC_086] Swordfish — Dredge. If it's a Pirate, give this weapon and the Pirate +2 Attack.
    private static void Swordfish()
    {
        CheckIdentity("TSC_086", 3, 2, 3, CardType.WEAPON);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var pirate = (Minion)p.DeckZone.AddGenerated(Cards.FromId("CS2_146"), p.Hero, position: 0, reveal: false); // Southsea Deckhand 2/1 Pirate
        Core2026Proof.Play(g, p, "TSC_086");
        var sword = p.Hero.Weapon;
        Check(sword != null && sword.Card.Id == "TSC_086" && sword.AttackDamage == 2 && sword.Durability == 3, "Swordfish equips as a 2/3 weapon");
        AnswerDredge(g, 0);
        Check(pirate.Zone == p.DeckZone && p.DeckZone.Last() == pirate, "the Dredged Pirate is on top of the deck");
        Check(p.Hero.Weapon.AttackDamage == 4 && p.Hero.Weapon.Durability == 3, "Swordfish itself gets +2 Attack (2/3 -> 4/3)");
        Check(pirate.AttackDamage == 4 && pirate.Health == 1 && pirate.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_086e") == true,
            "the Pirate gets +2 Attack (2/1 -> 4/1)");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_086");
        var bottomYeti = (Minion)q.DeckZone[0];
        AnswerDredge(g2, 0);
        Check(q.Hero.Weapon.AttackDamage == 2 && q.Hero.Weapon.Durability == 3, "a non-Pirate Dredge leaves Swordfish as a 2/3 weapon");
        Check(bottomYeti.Zone == q.DeckZone && q.DeckZone.Last() == bottomYeti && bottomYeti.AttackDamage == 4 && bottomYeti.Health == 5 &&
            bottomYeti.AppliedEnchantments == null, "the Dredged non-Pirate is unchanged");
    }

    // [TID_099] K9-0tron — Dredge. If it's a 1-Cost minion, summon it.
    private static void K9Otron()
    {
        CheckIdentity("TID_099", 2, 2, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var boar = (Minion)p.DeckZone.AddGenerated(Cards.FromId("CS2_171"), p.Hero, position: 0, reveal: false); // 1-Cost 1/1
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_099");
        var bot = p.BoardZone.Single(m => m.Card.Id == "TID_099");
        Check(bot.AttackDamage == 2 && bot.Health == 3 && bot.IsRace(Race.MECHANICAL), "K9-0tron enters as a 2/3 Mech");
        AnswerDredge(g, 0);
        Check(boar.Zone == p.BoardZone && p.BoardZone.Any(m => m.Card.Id == "CS2_171"), "a Dredged 1-Cost minion is summoned from the top of the deck");
        Check(boar.AttackDamage == 1 && boar.Health == 1 && p.DeckZone.Count == deckBefore - 1 && p.BoardZone.Count == 2,
            "the Boar left the deck and entered play with its printed stats");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var yeti = (Minion)q.DeckZone[0];
        int qDeck = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TID_099");
        AnswerDredge(g2, 0);
        Check(q.BoardZone.Count == 1 && yeti.Zone == q.DeckZone && q.DeckZone.Last() == yeti && q.DeckZone.Count == qDeck,
            "a Dredged 4-Cost minion is not summoned and stays on top of the deck");
    }

    // [TID_003] Tidelost Burrower — Dredge. If it's a Murloc, summon a 2/2 copy of it.
    private static void TidelostBurrower()
    {
        CheckIdentity("TID_003", 4, 4, 4);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var murloc = (Minion)p.DeckZone.AddGenerated(Cards.FromId("CS2_168"), p.Hero, position: 0, reveal: false); // 2/1 Murloc Raider
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_003");
        var burrower = p.BoardZone.Single(m => m.Card.Id == "TID_003");
        Check(burrower.AttackDamage == 4 && burrower.Health == 4 && burrower.IsRace(Race.MURLOC), "Tidelost Burrower enters as a 4/4 Murloc");
        AnswerDredge(g, 0);
        var copies = p.BoardZone.Where(m => m.Card.Id == "CS2_168").ToArray();
        Check(copies.Length == 1 && copies[0].AttackDamage == 2 && copies[0].Health == 2 && copies[0].IsRace(Race.MURLOC),
            "a Dredged Murloc is copied as a 2/2 Murloc on the board");
        Check(copies[0].Zone == p.BoardZone && !ReferenceEquals(copies[0], murloc) && p.BoardZone.Count == 2, "the summoned copy is a fresh entity beside the Burrower");
        Check(murloc.Zone == p.DeckZone && p.DeckZone.Last() == murloc && murloc.AttackDamage == 2 && murloc.Health == 1 && p.DeckZone.Count == deckBefore,
            "the original Murloc stays on top of the deck with its printed 2/1 stats");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        var yeti = (Minion)q.DeckZone[0];
        Core2026Proof.Play(g2, q, "TID_003");
        AnswerDredge(g2, 0);
        Check(q.BoardZone.Count == 1 && yeti.Zone == q.DeckZone && q.DeckZone.Last() == yeti && yeti.AttackDamage == 4 && yeti.Health == 5,
            "a Dredged non-Murloc is not copied and stays on top of the deck");
    }

    // [TSC_823] Murkwater Scribe — Battlecry: The next spell you play costs (1) less.
    private static void MurkwaterScribe()
    {
        CheckIdentity("TSC_823", 2, 3, 2);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_823");
        var scribe = p.BoardZone.Single(m => m.Card.Id == "TSC_823");
        Check(scribe.AttackDamage == 3 && scribe.Health == 2 && scribe.IsRace(Race.NAGA), "Murkwater Scribe enters as a 3/2 Naga");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_823e") == true, "the one-use TSC_823e actor is attached to the controller");
        var frost = (Spell)Core2026Proof.Add(p, "CS2_024"); // Frostbolt, Cost 2
        Check(frost.Cost == 1, "the next spell in hand costs (1) less");
        Core2026Proof.Play(g, p, "CS2_182"); // a minion play is not a spell
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_823e") == true && frost.Cost == 1,
            "playing a minion neither consumes nor changes the next-spell discount");
        Core2026Proof.PlayEntity(g, p, frost, p.Opponent.Hero);
        Check(p.UsedMana == 1, "Frostbolt was paid at its discounted Cost of 1");
        var fire = (Spell)Core2026Proof.Add(p, "CS2_029"); // Fireball, Cost 4
        Check(fire.Cost == 4, "after the next spell is played, later spells cost full price");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_823e") != true, "the TSC_823e actor is consumed with the discount");
    }

    // [TSC_936] Swiftscale Trickster — Battlecry: Your next spell this turn costs (0).
    private static void SwiftscaleTrickster()
    {
        CheckIdentity("TSC_936", 6, 4, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_936");
        var trickster = p.BoardZone.Single(m => m.Card.Id == "TSC_936");
        Check(trickster.AttackDamage == 4 && trickster.Health == 4 && trickster.IsRace(Race.NAGA), "Swiftscale Trickster enters as a 4/4 Naga");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_936e") == true, "the TSC_936e actor is attached to the controller");
        var frost = (Spell)Core2026Proof.Add(p, "CS2_024"); // Frostbolt, Cost 2
        Check(frost.Cost == 0, "the next spell this turn costs (0)");
        Core2026Proof.PlayEntity(g, p, frost, p.Opponent.Hero);
        Check(p.UsedMana == 0, "Frostbolt was played for 0 Mana");
        var fire = (Spell)Core2026Proof.Add(p, "CS2_029"); // Fireball, Cost 4
        Check(fire.Cost == 4, "the spell after that costs full price again");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_936e") != true, "TSC_936e is consumed with the discount");

        var g2 = NewGame(CardClass.ROGUE);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_936");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        var later = (Spell)Core2026Proof.Add(q, "CS2_029");
        Check(later.Cost == 4, "the next-spell-this-turn rule expires at the end of the turn");
    }

    // [TSC_017] Baba Naga — Battlecry: If you've cast a spell while holding this, deal 3 damage.
    private static void BabaNaga()
    {
        CheckIdentity("TSC_017", 4, 4, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var baba = (Minion)Core2026Proof.Add(p, "TSC_017");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // spell while holding
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g, p, baba, victim);
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_017").AttackDamage == 4, "Baba Naga enters as a 4/4");
        Check(victim.Health == 2 && !victim.IsDead, "a spell cast while holding Baba Naga lets its Battlecry deal 3 damage");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var baba2 = (Minion)Core2026Proof.Add(q, "TSC_017");
        var victim2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g2, q, baba2, victim2);
        Check(victim2.Health == 5, "without a spell cast while holding it, the Battlecry deals no damage");

        var g3 = NewGame(CardClass.WARRIOR);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero); // cast before Baba Naga enters the hand
        var baba3 = (Minion)Core2026Proof.Add(r, "TSC_017");
        var victim3 = Core2026Proof.Summon(r.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g3, r, baba3, victim3);
        Check(victim3.Health == 5, "a spell cast before Baba Naga entered hand does not count");
    }

    // [TSC_826] Crushclaw Enforcer — Battlecry: If you've cast a spell while holding this, draw a Naga.
    private static void CrushclawEnforcer()
    {
        CheckIdentity("TSC_826", 3, 3, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var enforcer = (Minion)Core2026Proof.Add(p, "TSC_826");
        p.DeckZone.AddGenerated(Cards.FromId("TSC_648"), p.Hero, position: 5, reveal: false); // Coral Keeper: Naga
        p.DeckZone.AddGenerated(Cards.FromId("CS2_029"), p.Hero, position: 7, reveal: false); // Fireball: spell
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.PlayEntity(g, p, enforcer);
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_826").AttackDamage == 3, "Crushclaw Enforcer enters as a 3/4");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_648", "after a spell while holding, it draws the Naga and not the spell");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        q.DeckZone.AddGenerated(Cards.FromId("TSC_648"), q.Hero, position: 5, reveal: false);
        var enforcer2 = (Minion)Core2026Proof.Add(q, "TSC_826");
        Core2026Proof.PlayEntity(g2, q, enforcer2);
        Check(q.HandZone.Count == 0, "without a spell cast while holding it, nothing is drawn");
    }

    // [TSC_212] Handmaiden — Battlecry: If you've cast three spells while holding this, draw 3 cards.
    private static void Handmaiden()
    {
        CheckIdentity("TSC_212", 3, 3, 2);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var held = (Minion)Core2026Proof.Add(p, "TSC_212");
        int deck = p.DeckZone.Count;
        for (int i = 0; i < 2; i++) Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deck, "two spells while holding: Handmaiden draws nothing");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var held2 = (Minion)Core2026Proof.Add(q, "TSC_212");
        int deck2 = q.DeckZone.Count;
        for (int i = 0; i < 3; i++) Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.PlayEntity(g2, q, held2);
        Check(q.HandZone.Count == 3 && q.DeckZone.Count == deck2 - 3, "three spells while holding: Handmaiden draws 3 cards");
    }

    // [TSC_609] Coilskar Commander — Battlecry: If you've cast three spells while holding this, summon two copies of this.
    private static void CoilskarCommander()
    {
        CheckIdentity("TSC_609", 6, 3, 7);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var cmd = (Minion)Core2026Proof.Add(p, "TSC_609");
        for (int i = 0; i < 2; i++) Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.PlayEntity(g, p, cmd);
        Check(p.BoardZone.Count(m => m.Card.Id == "TSC_609") == 1, "two spells while holding: no copies are summoned");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        var cmd2 = (Minion)Core2026Proof.Add(q, "TSC_609");
        for (int i = 0; i < 3; i++) Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.PlayEntity(g2, q, cmd2);
        var copies = q.BoardZone.Where(m => m.Card.Id == "TSC_609").ToArray();
        Check(copies.Length == 3 && copies.All(m => m.AttackDamage == 3 && m.Health == 7 && m.HasTaunt && m.IsRace(Race.NAGA)),
            "three spells while holding: Coilskar Commander summons two 3/7 Taunt Naga copies of itself");
    }

    // [TSC_064] Slithering Deathscale — Battlecry: If you've cast three spells while holding this, deal 3 damage to all enemies.
    private static void SlitheringDeathscale()
    {
        CheckIdentity("TSC_064", 7, 5, 9);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var scale = (Minion)Core2026Proof.Add(p, "TSC_064");
        var ownYeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        for (int i = 0; i < 3; i++) Core2026Proof.Play(g, p, "CS2_092", ownYeti); // Blessing of Kings: no damage
        Core2026Proof.PlayEntity(g, p, scale);
        Check(p.Opponent.Hero.Damage == 3 && enemyYeti.Health == 2, "three spells while holding: deals 3 damage to all enemies (hero and minion)");
        Check(ownYeti.AttackDamage == 16 && ownYeti.Health == 17 && ownYeti.Damage == 0, "friendly minions are not damaged");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var scale2 = (Minion)Core2026Proof.Add(q, "TSC_064");
        var own2 = Core2026Proof.Summon(q, "CS2_182");
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        for (int i = 0; i < 2; i++) Core2026Proof.Play(g2, q, "CS2_092", own2);
        Core2026Proof.PlayEntity(g2, q, scale2);
        Check(enemy2.Health == 5 && q.Opponent.Hero.Damage == 0, "two spells while holding: no damage is dealt");
    }

    // [TID_074] Ancient Krakenbane — Battlecry: If you've cast three spells while holding this, deal 5 damage.
    private static void AncientKrakenbane()
    {
        CheckIdentity("TID_074", 3, 3, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var kraken = (Minion)Core2026Proof.Add(p, "TID_074");
        for (int i = 0; i < 3; i++) Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        Core2026Proof.PlayEntity(g, p, kraken, ogre);
        Check(p.BoardZone.Single(m => m.Card.Id == "TID_074").AttackDamage == 3, "Ancient Krakenbane enters as a 3/3");
        Check(ogre.Health == 2 && !ogre.IsDead, "three spells while holding: the Battlecry deals 5 damage to the target");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var kraken2 = (Minion)Core2026Proof.Add(q, "TID_074");
        for (int i = 0; i < 2; i++) Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        var ogre2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.PlayEntity(g2, q, kraken2, ogre2);
        Check(ogre2.Health == 7, "two spells while holding: no damage is dealt");
    }

    // [TSC_087] Commander Sivara — Battlecry: If you've cast three spells while holding this, add those spells back to your hand.
    private static void CommanderSivara()
    {
        CheckIdentity("TSC_087", 4, 3, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var sivara = (Minion)Core2026Proof.Add(p, "TSC_087");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball again
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_087", "only Sivara is in hand after the three casts");
        Core2026Proof.PlayEntity(g, p, sivara);
        Check(p.HandZone.Count == 3, "three spells while holding: Sivara adds those spells back to hand");
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_029") == 2 && p.HandZone.Count(c => c.Card.Id == "CS2_024") == 1,
            "two Fireballs and one Frostbolt were returned");
        Check(p.HandZone.All(c => c.AppliedEnchantments == null), "the returned spells are fresh copies");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var sivara2 = (Minion)Core2026Proof.Add(q, "TSC_087");
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero);
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero);
        Core2026Proof.PlayEntity(g2, q, sivara2);
        Check(q.HandZone.Count == 0, "two spells while holding: nothing is added back");
    }

    // [TSC_071] Twinbow Terrorcoil — Battlecry: If you've cast a spell while holding this, your next spell casts twice.
    private static void TwinbowTerrorcoil()
    {
        CheckIdentity("TSC_071", 4, 4, 4);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var coil = (Minion)Core2026Proof.Add(p, "TSC_071");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // one spell while holding: 3 damage
        Check(p.Opponent.Hero.Damage == 3, "Frostbolt dealt 3 before the coil was played");
        Core2026Proof.PlayEntity(g, p, coil);
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_071e") == true, "a spell while holding grants the TSC_071e next-spell repeat actor");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball cast twice: 6 + 6
        Check(p.Opponent.Hero.Damage == 15, "the next spell (Fireball) casts twice: 6 + 6 damage");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_071e") != true, "the TSC_071e charge is consumed by that spell");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // single cast: +3
        Check(p.Opponent.Hero.Damage == 18, "the following spell casts only once");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var coil2 = (Minion)Core2026Proof.Add(q, "TSC_071");
        Core2026Proof.PlayEntity(g2, q, coil2);
        Check(q.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_071e") != true, "without a spell cast while holding it, no repeat actor is granted");
        Core2026Proof.Play(g2, q, "CS2_029", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 6, "the next spell casts only once without the repeat actor");
    }

    // [TID_002] Herald of Nature — Battlecry: If you've cast a Nature spell while holding this, give your other minions +1/+1.
    private static void HeraldOfNature()
    {
        CheckIdentity("TID_002", 3, 3, 3);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var herald = (Minion)Core2026Proof.Add(p, "TID_002");
        var ownYeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_651", enemyYeti); // Seaweed Strike: Nature spell, 4 damage to the enemy Yeti
        Check(enemyYeti.Health == 1, "Seaweed Strike (Nature) dealt 4 damage to the enemy Yeti");
        Core2026Proof.PlayEntity(g, p, herald);
        var h = p.BoardZone.Single(m => m.Card.Id == "TID_002");
        Check(h.AttackDamage == 3 && h.Health == 3, "Herald of Nature enters as a 3/3");
        Check(ownYeti.AttackDamage == 5 && ownYeti.Health == 6 && ownYeti.AppliedEnchantments?.Any(e => e.Card.Id == "TID_002e") == true,
            "a Nature spell while holding: other friendly minions get +1/+1 (Yeti 4/5 -> 5/6)");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 1, "enemy minions are not buffed");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var herald2 = (Minion)Core2026Proof.Add(q, "TID_002");
        var own2 = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero); // Frost spell, not Nature
        Core2026Proof.PlayEntity(g2, q, herald2);
        Check(own2.AttackDamage == 4 && own2.Health == 5, "a non-Nature spell while holding does not trigger Herald of Nature");
    }

    // [TID_085] Herald of Light — Battlecry: If you've cast a Holy spell while holding this, restore 6 Health to all friendly characters.
    private static void HeraldOfLight()
    {
        CheckIdentity("TID_085", 3, 3, 4);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var herald = (Minion)Core2026Proof.Add(p, "TID_085");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        p.Hero.Damage = 5;
        ally.Damage = 3;
        enemy.Damage = 4;
        Core2026Proof.Play(g, p, "CS2_092", ally); // Blessing of Kings: Holy spell (+4/+4 to the ally)
        Core2026Proof.PlayEntity(g, p, herald);
        Check(p.Hero.Damage == 0, "a Holy spell while holding: restores 6 Health to the friendly hero (5 missing -> 0)");
        Check(ally.Damage == 0 && ally.AttackDamage == 8 && ally.Health == 9, "the damaged friendly minion is healed to full (8/9)");
        Check(enemy.Damage == 4 && enemy.Health == 1, "enemy characters are not healed");
        var h = p.BoardZone.Single(m => m.Card.Id == "TID_085");
        Check(h.AttackDamage == 3 && h.Health == 4, "Herald of Light enters as a 3/4");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var herald2 = (Minion)Core2026Proof.Add(q, "TID_085");
        q.Hero.Damage = 5;
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero); // Frost spell, not Holy
        Core2026Proof.PlayEntity(g2, q, herald2);
        Check(q.Hero.Damage == 5, "a non-Holy spell while holding does not heal");
    }

    // [TID_706] Herald of Chaos — Battlecry: If you've cast a Fel spell while holding this, gain Rush.
    private static void HeraldOfChaos()
    {
        CheckIdentity("TID_706", 3, 3, 4);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var herald = (Minion)Core2026Proof.Add(p, "TID_706");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "EX1_596", enemyYeti); // Demonfire: Fel spell, 2 damage to a minion
        Check(enemyYeti.Health == 3 && !enemyYeti.IsDead, "Demonfire (Fel) dealt 2 damage to the enemy Yeti");
        Core2026Proof.PlayEntity(g, p, herald);
        var h = p.BoardZone.Single(m => m.Card.Id == "TID_706");
        Check(h.AttackDamage == 3 && h.Health == 4, "Herald of Chaos enters as a 3/4");
        Check(h.IsRush && h.HasLifeSteal && h.AppliedEnchantments?.Any(e => e.Card.Id == "TID_706e") == true,
            "a Fel spell while holding: gains Rush through TID_706e (Lifesteal is printed)");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        var herald2 = (Minion)Core2026Proof.Add(q, "TID_706");
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero); // Frost spell, not Fel
        Core2026Proof.PlayEntity(g2, q, herald2);
        var h2 = q.BoardZone.Single(m => m.Card.Id == "TID_706");
        Check(!h2.IsRush && h2.HasLifeSteal && h2.AppliedEnchantments == null, "a non-Fel spell while holding: no Rush is gained (printed Lifesteal remains)");
    }

    // [TID_717] Herald of Shadows — Battlecry: If you've cast a Shadow spell while holding this, steal 2 Health from a minion.
    private static void HeraldOfShadows()
    {
        CheckIdentity("TID_717", 3, 4, 2);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var herald = (Minion)Core2026Proof.Add(p, "TID_717");
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(g, p, "CS2_057", ogre); // Shadow Bolt: Shadow spell, 4 damage to a minion
        Check(ogre.Health == 3 && !ogre.IsDead, "Shadow Bolt (Shadow) dealt 4 damage to the 6/7 Ogre");
        Core2026Proof.PlayEntity(g, p, herald, ogre);
        var h = p.BoardZone.Single(m => m.Card.Id == "TID_717");
        Check(h.AttackDamage == 4 && h.Health == 4, "a Shadow spell while holding: Herald of Shadows steals 2 Health (4/2 -> 4/4)");
        Check(ogre.Health == 1 && ogre.AttackDamage == 6 && !ogre.IsDead, "the victim loses 2 Health (3 -> 1) and keeps its Attack");
        Check(h.AppliedEnchantments?.Any(e => e.Card.Id == "TID_717e2") == true && ogre.AppliedEnchantments?.Any(e => e.Card.Id == "TID_717e") == true,
            "the steal uses TID_717e on the victim and TID_717e2 on the Herald");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var herald2 = (Minion)Core2026Proof.Add(q, "TID_717");
        var ogre2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(g2, q, "CS2_024", q.Opponent.Hero); // Frost spell, not Shadow
        Core2026Proof.PlayEntity(g2, q, herald2, ogre2);
        var h2 = q.BoardZone.Single(m => m.Card.Id == "TID_717");
        Check(h2.AttackDamage == 4 && h2.Health == 2 && ogre2.Health == 7 && ogre2.AppliedEnchantments == null,
            "without a Shadow spell while holding, no Health is stolen");

        var g3 = NewGame(CardClass.WARLOCK);
        var r = g3.Player1;
        var herald3 = (Minion)Core2026Proof.Add(r, "TID_717");
        var victim3 = Core2026Proof.Summon(r.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g3, r, "CS2_057", victim3); // 4 damage -> 1 Health
        Check(victim3.Health == 1, "Shadow Bolt left the Yeti at 1 Health");
        Core2026Proof.PlayEntity(g3, r, herald3, victim3);
        Check(victim3.IsDead && victim3.Zone == r.Opponent.GraveyardZone, "a steal capped at 1 Health kills the 1-Health minion");
        Check(r.BoardZone.Single(m => m.Card.Id == "TID_717").Health == 3, "the Herald gains only the 1 Health actually stolen (2 -> 3)");
    }

    // [TSC_651] Seaweed Strike — Deal 4 damage to a minion. If you played a Naga while holding this, also give your hero +4 Attack this turn.
    private static void SeaweedStrike()
    {
        CheckIdentity("TSC_651", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "TSC_651");
        Core2026Proof.Play(g, p, "TSC_648"); // Coral Keeper: a Naga played while holding the spell
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g, p, held, victim);
        Check(victim.Health == 1 && !victim.IsDead, "Seaweed Strike deals 4 damage to the targeted minion");
        Check(p.Hero.AttackDamage == 4 && p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_651e") == true,
            "a Naga played while holding: the hero also gets +4 Attack this turn through TSC_651e");
        Check(p.Hero.CanAttack, "the +4 Attack lets the hero attack this turn");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +4 Attack expires at the end of the turn");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var held2 = Core2026Proof.Add(q, "TSC_651");
        var victim2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g2, q, held2, victim2);
        Check(victim2.Health == 1 && q.Hero.AttackDamage == 0 && q.Hero.AppliedEnchantments == null,
            "without a Naga played while holding, only the 4 damage is dealt");
    }

    // [TSC_215] Serpent Wig — Give a minion +1/+2. If you played a Naga while holding this, add a Serpent Wig to your hand.
    private static void SerpentWig()
    {
        CheckIdentity("TSC_215", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "TSC_215");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_648"); // Naga played while holding
        Core2026Proof.PlayEntity(g, p, held, ally);
        Check(ally.AttackDamage == 5 && ally.Health == 7 && ally.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_215e") == true,
            "Serpent Wig gives +1/+2 (4/5 -> 5/7) through TSC_215e");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_215", "a Naga played while holding adds a Serpent Wig to the hand");
        var extra = (Spell)p.HandZone.Single();
        Core2026Proof.PlayEntity(g, p, extra, ally);
        Check(ally.AttackDamage == 6 && ally.Health == 9, "the added Serpent Wig can be cast for another +1/+2");
        Check(p.HandZone.Count == 0, "the freshly added Serpent Wig does not add another copy (no Naga was played while holding it)");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var held2 = Core2026Proof.Add(q, "TSC_215");
        var ally2 = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.PlayEntity(g2, q, held2, ally2);
        Check(ally2.AttackDamage == 5 && ally2.Health == 7 && q.HandZone.Count == 0, "without a Naga played while holding, no Serpent Wig is added");
    }

    // [TSC_948] Gifts of Azshara — Draw a card. If you played a Naga while holding this, do it again.
    private static void GiftsOfAzshara()
    {
        CheckIdentity("TSC_948", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "TSC_948");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_648"); // Naga played while holding
        Core2026Proof.PlayEntity(g, p, held);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "CS2_182"), "a Naga played while holding: Gifts of Azshara draws two cards");
        Check(p.DeckZone.Count == deck - 2, "two cards left the deck");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var held2 = Core2026Proof.Add(q, "TSC_948");
        int deck2 = q.DeckZone.Count;
        Core2026Proof.PlayEntity(g2, q, held2);
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_182" && q.DeckZone.Count == deck2 - 1,
            "without a Naga played while holding, it draws one card");
    }

    // [TSC_058] Predation — Deal $2 damage. Costs (0) if you played a Naga while holding this.
    private static void Predation()
    {
        CheckIdentity("TSC_058", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var held = (Spell)Core2026Proof.Add(p, "TSC_058");
        Check(held.Cost == 2, "Predation costs 2 before any Naga is played");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "TSC_648"); // Naga played while holding
        Check(held.Cost == 0 && held.AppliedEnchantments == null, "a Naga played while holding reduces Predation's Cost to 0");
        Core2026Proof.PlayEntity(g, p, held, victim);
        Check(p.UsedMana == 0, "Predation was paid at Cost 0");
        Check(victim.Health == 3 && !victim.IsDead, "Predation deals 2 damage to the targeted enemy minion");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_648"); // Naga played before Predation enters hand
        var held2 = (Spell)Core2026Proof.Add(q, "TSC_058");
        Check(held2.Cost == 2, "a Naga played before Predation entered hand does not reduce its Cost");
        Core2026Proof.PlayEntity(g2, q, held2, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 2 && q.UsedMana == 2, "without the discount Predation costs 2 and deals 2 to the target");
    }

    // [TSC_947] Naga's Pride + TSC_947t Lionfish + TSC_947e.
    private static void NagasPride()
    {
        CheckIdentity("TSC_947", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var held = Core2026Proof.Add(p, "TSC_947");
        Core2026Proof.Play(g, p, "TSC_648"); // Naga played while holding
        Core2026Proof.PlayEntity(g, p, held);
        var fish = p.BoardZone.Where(m => m.Card.Id == "TSC_947t").ToArray();
        Check(fish.Length == 2 && fish.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.BEAST) && !m.Card.Collectible &&
            m.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_947e") == true),
            "a Naga played while holding: two 2/2 Lionfish are summoned and get +1/+1 through TSC_947e (3/3)");
        Check(p.BoardZone.Count == 3, "board holds Coral Keeper and the two Lionfish");

        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var held2 = Core2026Proof.Add(q, "TSC_947");
        Core2026Proof.PlayEntity(g2, q, held2);
        var fish2 = q.BoardZone.Where(m => m.Card.Id == "TSC_947t").ToArray();
        Check(fish2.Length == 2 && fish2.All(m => m.AttackDamage == 2 && m.Health == 2 && m.AppliedEnchantments == null),
            "without a Naga played while holding, the two Lionfish stay 2/2");
    }

    // [TSC_776] Azsharan Sweeper + [TSC_776t] Sunken Sweeper — put on bottom; Battlecry: Add 3 random Mechs, they cost (1) less.
    private static void AzsharanSweeper()
    {
        CheckIdentity("TSC_776", 3, 3, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_776");
        var sweeper = p.BoardZone.Single(m => m.Card.Id == "TSC_776");
        Check(sweeper.AttackDamage == 3 && sweeper.Health == 4 && sweeper.IsRace(Race.MECHANICAL), "Azsharan Sweeper enters as a 3/4 Mech");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_776t" && !p.DeckZone[0].Card.Collectible,
            "Battlecry puts the non-collectible Sunken Sweeper on the bottom of the deck");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_776t");
        var token = q.BoardZone.Single(m => m.Card.Id == "TSC_776t");
        Check(token.AttackDamage == 3 && token.Health == 4 && token.IsRace(Race.MECHANICAL), "Sunken Sweeper enters as a 3/4 Mech");
        Check(q.HandZone.Count == 3, "Sunken Sweeper Battlecry adds three random Mechs to the hand");
        foreach (var card in q.HandZone)
        {
            Check(card.Card.Type == CardType.MINION && card.Card.IsRace(Race.MECHANICAL) && card.Card.Implemented && card.Card.Collectible,
                "generated card is an implemented collectible Mech: " + card.Card.Id);
            Check(card.Cost == Math.Max(0, card.Card.Cost - 1) && card.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_055e") == true,
                "each generated Mech costs (1) less through TSC_055e: " + card.Card.Id);
        }
    }

    // [TSC_912] Azsharan Vessel + [TSC_912t] Sunken Vessel (Casts When Drawn) + Azsharan/Sunken Pirate tokens.
    private static void AzsharanVessel()
    {
        CheckIdentity("TSC_912", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_912");
        var azsharan = p.BoardZone.Where(m => m.Card.Id == "TSC_912t3").ToArray();
        Check(azsharan.Length == 2 && azsharan.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.PIRATE) && m.HasStealth && !m.Card.Collectible),
            "Azsharan Vessel summons two 3/3 Stealth Azsharan Pirate tokens");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_912t" && !p.DeckZone[0].Card.Collectible,
            "it puts the non-collectible Sunken Vessel on the bottom of the deck");
        var castCard = p.DeckZone[0];
        p.DeckZone.PutOnTop(castCard);
        Generic.Draw(p);
        var sunken = p.BoardZone.Where(m => m.Card.Id == "TSC_912t2").ToArray();
        Check(sunken.Length == 2 && sunken.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.PIRATE) && m.HasStealth && !m.Card.Collectible),
            "when Sunken Vessel is drawn, Casts When Drawn summons two 3/3 Stealth Sunken Pirate tokens");
        Check(p.HandZone.Count == 0, "the Sunken Vessel spell does not stay in hand");
        Check(p.BoardZone.Count == 4, "the board now holds four Stealth Pirates");
        Check(castCard.Zone == p.SetasideZone, "the drawn Sunken Vessel was cast from the hand and removed to the setaside zone");
    }

    // [TSC_911] Excavation Specialist — Battlecry: Dredge. Reduce its Cost by (1).
    private static void ExcavationSpecialist()
    {
        CheckIdentity("TSC_911", 4, 3, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var bottomYeti = (Minion)p.DeckZone[0]; // 4-Cost Yeti at the bottom
        Core2026Proof.Play(g, p, "TSC_911");
        var specialist = p.BoardZone.Single(m => m.Card.Id == "TSC_911");
        Check(specialist.AttackDamage == 3 && specialist.Health == 6, "Excavation Specialist enters as a 3/6");
        Check(bottomYeti.Cost == 4, "no Cost reduction before the Dredge answer");
        AnswerDredge(g, 0);
        Check(bottomYeti.Zone == p.DeckZone && p.DeckZone.Last() == bottomYeti, "the Dredged Yeti is on top of the deck");
        Check(bottomYeti.Cost == 3, "the Dredged card's Cost is reduced by (1) (4 -> 3)");
        Generic.Draw(p);
        Check(p.HandZone.Count == 1 && p.HandZone.Single() == bottomYeti && p.HandZone.Single().Cost == 3,
            "the reduced Cost stays on the card after it is drawn into hand");
    }

    // [TSC_952] Holy Maki Roll — Restore #2 Health. Repeatable this turn (printed NON_KEYWORD_ECHO / Echo copies).
    private static void HolyMakiRoll()
    {
        CheckIdentity("TSC_952", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        ally.Damage = 4;
        Core2026Proof.Play(g, p, "TSC_952", ally);
        Check(ally.Damage == 2, "Holy Maki Roll restores 2 Health (4 -> 2 missing)");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_952", "Repeatable this turn: an Echo copy returns to hand");
        var echo = p.HandZone.Single();
        Check(echo[GameTag.GHOSTLY] == 1 && echo.Cost == 1, "the Echo copy is ghostly and keeps its 1 Mana Cost");
        Core2026Proof.PlayEntity(g, p, echo, ally);
        Check(ally.Damage == 0 && p.UsedMana == 1, "the Echo copy costs 1 Mana and restores another 2 Health (2 -> 0 missing)");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_952", "playing the Echo copy creates another Echo copy");
        var echo2 = p.HandZone.Single();
        Core2026Proof.PlayEntity(g, p, echo2, p.Hero); // no missing Health on the hero: still a legal target
        Check(p.Hero.Damage == 0 && p.HandZone.Count == 1, "the spell can also target a full-Health character and still repeats");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 0, "the Echo copies expire at the end of the turn");
    }

    // [TSC_056] Volcanomancy + TSC_056e — Choose a minion. When it dies, deal 3 damage to all other minions.
    private static void Volcanomancy()
    {
        CheckIdentity("TSC_056", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var chosen = Core2026Proof.Summon(p, "CS2_182");   // friendly 4/5
        var allyOgre = Core2026Proof.Summon(p, "CS2_200"); // friendly 6/7
        var enemyOgre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // enemy 6/7
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // enemy 4/5
        Core2026Proof.Play(g, p, "TSC_056", chosen);
        Check(chosen.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_056e") == true, "Volcanomancy attaches TSC_056e Explosive to the chosen minion");
        Check(allyOgre.Health == 7 && enemyOgre.Health == 7 && enemyYeti.Health == 5, "nothing happens while the chosen minion is alive");
        Core2026Proof.Kill(g, chosen);
        Check(chosen.Zone == p.GraveyardZone, "the chosen minion dies");
        Check(allyOgre.Health == 4 && enemyOgre.Health == 4 && enemyYeti.Health == 2,
            "when it dies, all other minions (both sides) take 3 damage");
        Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0, "heroes are not damaged by Explosive");
        Check(p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 2, "all other minions survive the 3 damage");
    }

    // [TID_719] Commander Ulthok + TID_719e — Your opponent's cards cost Health instead of Mana next turn.
    private static void CommanderUlthok()
    {
        CheckIdentity("TID_719", 5, 7, 7);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "TID_719");
        Check(p.BoardZone.Single(m => m.Card.Id == "TID_719").AttackDamage == 7, "Commander Ulthok enters as a 7/7");
        Check(o.AppliedEnchantments?.Any(e => e.Card.Id == "TID_719e") == true, "TID_719e Blood Squeeze is attached to the opponent controller");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == o, "it is now the opponent's turn");
        Check(o.AppliedEnchantments?.Any(e => e.Card.Id == "TID_719e") == true, "the Blood Squeeze actor is still active on the opponent's turn");
        Check(o.HandZone.Count == 1, "the opponent drew a card at the start of their turn");
        var yeti = (Minion)o.HandZone.Single();
        Check(yeti.Card.Id == "CS2_182", "the drawn card is a Yeti (4-Cost 4/5)");
        Check(CostRules.Quote(o, yeti).Kind == CostPaymentKind.Health, "on the opponent's next turn their cards are quoted as costing Health");
        o.BaseMana = 10; o.UsedMana = 0; o.TemporaryMana = 0;
        var task = o.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == yeti.Id);
        Check(task != null && g.Process(task), "the opponent can play the Yeti for Health");
        Check(o.UsedMana == 0 && o.Hero.Damage == 4 && o.BoardZone.Contains(yeti), "the Yeti cost 4 Health instead of 4 Mana (no Mana spent)");
        Core2026Proof.End(g); // end of the opponent's turn
        Check(o.AppliedEnchantments?.Any(e => e.Card.Id == "TID_719e") != true, "TID_719e expires at the end of the opponent's next turn");
        var late = (Minion)Core2026Proof.Add(o, "CS2_182");
        Check(CostRules.Quote(o, late).Kind == CostPaymentKind.Mana, "after that turn, the opponent's cards cost Mana again");
    }

    // [TSC_650] Flipper Friends — Choose One: Summon a 6/6 Orca with Taunt; or six 1/1 Otters with Rush.
    private static void FlipperFriends()
    {
        CheckIdentity("TSC_650", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var card = Core2026Proof.Add(p, "TSC_650");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var orcaTask = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.ChooseOne == 1);
        Check(orcaTask != null && g.Process(orcaTask), "TSC_650 offers and accepts Order the Orca as Choose One option 1");
        var orca = p.BoardZone.SingleOrDefault(m => m.Card.Id == "TSC_650t");
        Check(orca != null && orca.AttackDamage == 6 && orca.Health == 6 && orca.HasTaunt && orca.IsRace(Race.BEAST) && !orca.Card.Collectible,
            "Order the Orca summons one 6/6 Taunt Orca token");
        Check(p.BoardZone.Count == 1 && p.UsedMana == 5, "Flipper Friends is paid for and leaves only the Orca on the board");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var card2 = Core2026Proof.Add(q, "TSC_650");
        q.BaseMana = 10; q.UsedMana = 0; q.TemporaryMana = 0;
        var otterTask = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card2.Id && t.ChooseOne == 2);
        Check(otterTask != null && g2.Process(otterTask), "TSC_650 offers and accepts Romp of Otters as Choose One option 2");
        var otters = q.BoardZone.Where(m => m.Card.Id == "TSC_650t4").ToArray();
        Check(otters.Length == 6 && otters.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRush && m.IsRace(Race.BEAST) && !m.Card.Collectible),
            "Romp of Otters summons six 1/1 Rush Otter tokens");
        Check(q.HandZone.Count == 0 && q.UsedMana == 5, "Flipper Friends is paid for and leaves the hand");
    }

    // [TSC_653] Bottomfeeder — Deathrattle: Add a Bottomfeeder to the bottom of your deck with permanent +2/+2.
    private static void Bottomfeeder()
    {
        CheckIdentity("TSC_653", 1, 1, 3);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_653");
        var feeder = p.BoardZone.Single(m => m.Card.Id == "TSC_653");
        Check(feeder.AttackDamage == 1 && feeder.Health == 3 && feeder.IsRace(Race.BEAST), "Bottomfeeder enters as a 1/3 Beast");
        Core2026Proof.Kill(g, feeder);
        Check(feeder.Zone == p.GraveyardZone, "the original Bottomfeeder dies");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_653" && !ReferenceEquals(p.DeckZone[0], feeder),
            "Deathrattle adds a fresh Bottomfeeder to the bottom of the deck");
        var buffed = (Minion)p.DeckZone[0];
        Check(buffed.AttackDamage == 3 && buffed.Health == 5, "the added Bottomfeeder has permanent +2/+2 (1/3 -> 3/5)");
        p.DeckZone.PutOnTop(buffed);
        Generic.Draw(p);
        Check(p.HandZone.Count == 1 && ReferenceEquals(p.HandZone.Single(), buffed) && p.HandZone.Single().Cost == 1,
            "drawing it puts the buffed 3/5 Bottomfeeder in hand at its 1 Mana Cost");
        Core2026Proof.PlayEntity(g, p, buffed);
        var played = p.BoardZone.Single(m => m.Card.Id == "TSC_653");
        Check(played.AttackDamage == 3 && played.Health == 5, "the buffed Bottomfeeder enters play as a 3/5");
    }

    // [TSC_658] Hedra the Heretic — Battlecry: For each spell you've cast while holding this, summon a minion of that spell's Cost.
    private static void HedraTheHeretic()
    {
        CheckIdentity("TSC_658", 7, 4, 5);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var hedra = (Minion)Core2026Proof.Add(p, "TSC_658");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: paid Cost 2
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: paid Cost 4
        Core2026Proof.PlayEntity(g, p, hedra);
        var bod = p.BoardZone.Single(m => m.Card.Id == "TSC_658");
        var summoned = p.BoardZone.Where(m => m.Id != bod.Id).ToArray();
        Check(bod.AttackDamage == 4 && bod.Health == 5 && bod.IsRace(Race.NAGA), "Hedra the Heretic enters as a 4/5 Naga");
        Check(summoned.Length == 2, "two spells cast while holding: Hedra summons two minions");
        Check(summoned.All(m => m.Card.Type == CardType.MINION && m.Card.Implemented), "both summoned cards are implemented minions");
        Check(summoned.Select(m => m.Card.Cost).OrderBy(x => x).SequenceEqual(new[] { 2, 4 }),
            "the summoned minions cost 2 and 4, matching the two spells' Costs");

        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        Core2026Proof.PlayEntity(g2, q, Core2026Proof.Add(q, "TSC_658"));
        Check(q.BoardZone.Count == 1, "with no spell cast while holding, Hedra summons nothing");

        var g3 = NewGame(CardClass.DRUID);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "CS2_024", r.Opponent.Hero); // cast BEFORE Hedra enters hand
        Core2026Proof.PlayEntity(g3, r, Core2026Proof.Add(r, "TSC_658"));
        Check(r.BoardZone.Count == 1, "a spell cast before Hedra entered hand is not counted");
    }

    // [TSC_067] Ambassador Faelin — Battlecry: Put 3 Colossal minions on the bottom of your deck.
    private static void AmbassadorFaelin()
    {
        CheckIdentity("TSC_067", 4, 4, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_067");
        var faelin = p.BoardZone.Single(m => m.Card.Id == "TSC_067");
        Check(faelin.AttackDamage == 4 && faelin.Health == 5, "Ambassador Faelin enters as a 4/5");
        Check(p.DeckZone.Count == deck + 3, "Battlecry puts three cards on the bottom of the deck");
        var bottom = p.DeckZone.Take(3).ToArray();
        Check(bottom.All(c => c.Card.Type == CardType.MINION && c.Card[(GameTag)2247] == 1 && c.Card.ColossalAppendageIds?.Count > 0 && c.Card.Implemented),
            "the bottom three cards are implemented Colossal minions");
        Check(bottom.Select(c => c.Card.Id).Distinct().Count() == 3, "the three Colossal minions are different");
        Check(p.DeckZone.Skip(3).All(c => c.Card.Id == "CS2_182"), "the rest of the original deck is unchanged above them");
    }

    // [TSC_211] Whispers of the Deep — Silence a friendly minion, then deal damage equal to its Attack randomly split among all enemy minions.
    private static void WhispersOfTheDeep()
    {
        CheckIdentity("TSC_211", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5 Yeti
        Core2026Proof.Play(g, p, "CS2_092", ally); // Blessing of Kings: 8/9
        Check(ally.AttackDamage == 8 && ally.Health == 9, "the friendly Yeti was buffed to 8/9");
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(g, p, "TSC_211", ally);
        Check(ally.IsSilenced && ally.AttackDamage == 4 && ally.Health == 5 && ally.AppliedEnchantments?.Any() != true,
            "the friendly minion is silenced first (buffed 8/9 Yeti -> 4/5, enchantments removed)");
        Check(ogre.Health == 3 && ogre.AttackDamage == 6 && !ogre.IsDead,
            "its post-silence 4 Attack is dealt as four 1-damage hits to the only enemy minion (7 -> 3)");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged by Whispers of the Deep");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var totem = Core2026Proof.Summon(q, "TSC_922"); // 0/3 Anchored Totem
        Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(g2, q, "TSC_211", totem);
        var ogre2 = q.Opponent.BoardZone.Single();
        Check(totem.IsSilenced && ogre2.Health == 7, "a 0-Attack friendly minion deals no damage after being silenced");
    }

    // [TSC_702] Switcheroo + TSC_702e — Draw 2 minions. Swap their Health.
    private static void Switcheroo()
    {
        CheckIdentity("TSC_702", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.AddGenerated(Cards.FromId("CS2_182"), p.Hero, position: 0, reveal: false); // Yeti 4/5
        p.DeckZone.AddGenerated(Cards.FromId("CS2_200"), p.Hero, position: 0, reveal: false); // Ogre 6/7
        Core2026Proof.Play(g, p, "TSC_702");
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == 0, "Switcheroo draws both minions from the deck");
        var yeti = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_182");
        var ogre = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_200");
        Check(yeti.AttackDamage == 4 && yeti.Health == 7, "Yeti (4/5) gets the Ogre's Health -> 4/7");
        Check(ogre.AttackDamage == 6 && ogre.Health == 5, "Ogre (6/7) gets the Yeti's Health -> 6/5");
        Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_702e") == true && ogre.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_702e") == true,
            "both drawn minions carry TSC_702e Switcheroo'd");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        q.DeckZone.AddGenerated(Cards.FromId("CS2_182"), q.Hero, position: 0, reveal: false);
        Core2026Proof.Play(g2, q, "TSC_702");
        Check(q.HandZone.Count == 1 && ((Minion)q.HandZone.Single()).Health == 5 && q.HandZone.Single().AppliedEnchantments?.Any(e => e.Card.Id == "TSC_702e") != true,
            "with only one minion in the deck it is drawn but no Health is swapped");
    }

    // [TID_713] Bubbler — After this minion takes exactly one damage, destroy it.
    private static void Bubbler()
    {
        CheckIdentity("TID_713", 1, 2, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TID_713");
        var bubbler = p.BoardZone.Single(m => m.Card.Id == "TID_713");
        Check(bubbler.AttackDamage == 2 && bubbler.Health == 4 && bubbler.IsRace(Race.ELEMENTAL), "Bubbler enters as a 2/4 Elemental");
        Core2026Proof.Play(g, p, "TSC_963", bubbler); // Filletfighter Battlecry: deal exactly 1 damage
        Check(bubbler.IsDead && bubbler.Zone == p.GraveyardZone, "after taking exactly 1 damage Bubbler is destroyed (Pop!)");

        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TID_713");
        var bubbler2 = q.BoardZone.Single(m => m.Card.Id == "TID_713");
        Core2026Proof.Play(g2, q, "EX1_596", bubbler2); // Demonfire: 2 damage
        Check(!bubbler2.IsDead && bubbler2.Health == 2 && bubbler2.Zone == q.BoardZone, "taking 2 damage does not destroy Bubbler");

        var g3 = NewGame(CardClass.WARRIOR);
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "TID_713");
        var bubbler3 = r.BoardZone.Single(m => m.Card.Id == "TID_713");
        Core2026Proof.Play(g3, r, "CS2_024", bubbler3); // Frostbolt: 3 damage, survives at 1
        Check(!bubbler3.IsDead && bubbler3.Health == 1 && bubbler3.Zone == r.BoardZone, "taking 3 damage leaves Bubbler alive at 1 Health: only exactly one triggers the pop");
    }

    // [TID_080] Inkveil Ambusher + TID_080e2 — Has +3 Attack and Immune while attacking.
    private static void InkveilAmbusher()
    {
        CheckIdentity("TID_080", 2, 1, 2);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(g, p, "TID_080");
        var ambusher = p.BoardZone.Single(m => m.Card.Id == "TID_080");
        Check(ambusher.AttackDamage == 1 && ambusher.Health == 2 && ambusher.HasStealth && ambusher.IsRace(Race.NAGA),
            "Inkveil Ambusher enters as a 1/2 Stealth Naga");
        Check(ambusher.AppliedEnchantments?.Any(e => e.Card.Id == "TID_080e2") != true, "no attack buff before attacking");
        Core2026Proof.Attack(g, ambusher, ogre);
        Check(ogre.Health == 3 && ogre.AttackDamage == 6, "while attacking, Inkveil Ambusher has +3 Attack: it deals 4 damage to the 6/7 Ogre (7 -> 3)");
        Check(!ambusher.IsDead && ambusher.Health == 2 && ambusher.Zone == p.BoardZone, "the Ogre's 6 retaliation damage is prevented (Immune while attacking)");
        Check(ambusher.AttackDamage == 1 && ambusher.AppliedEnchantments?.Any(e => e.Card.Id == "TID_080e2") != true,
            "after the attack ends, TID_080e2 is removed and Attack returns to 1");
    }

    // [TID_004] Clownfish + TID_004e/TID_004e2 — Battlecry: Your next two Murlocs cost (2) less.
    private static void Clownfish()
    {
        CheckIdentity("TID_004", 3, 3, 2);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var murlocA = (Minion)Core2026Proof.Add(p, "CS2_168"); // 1-Cost Murloc Raider
        var murlocB = (Minion)Core2026Proof.Add(p, "TSC_960"); // 3-Cost Twin-fin Fin Twin (Murloc)
        var murlocC = (Minion)Core2026Proof.Add(p, "TSC_039"); // 2-Cost Azsharan Scavenger (Warlock Murloc)
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182");   // 4-Cost non-Murloc
        Core2026Proof.Play(g, p, "TID_004");
        Check(p.BoardZone.Single(m => m.Card.Id == "TID_004").IsRace(Race.MURLOC), "Clownfish enters as a 3/2 Murloc");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_004e") == true, "TID_004e Clownfish Car is attached to the controller");
        Core2026Proof.PlayEntity(g, p, murlocA);
        Check(p.UsedMana == 0, "first Murloc costs (2) less: 1-Cost Murloc Raider paid 0");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_004e") != true, "the first Murloc consumes TID_004e and arms the second discount");
        Core2026Proof.PlayEntity(g, p, yeti);
        Check(p.UsedMana == 4, "a non-Murloc pays full price (4) and does not consume the Murloc discount");
        Core2026Proof.PlayEntity(g, p, murlocB);
        Check(p.UsedMana == 1, "second Murloc costs (2) less: 3-Cost Twin-fin Fin Twin paid 1");
        Core2026Proof.PlayEntity(g, p, murlocC);
        Check(p.UsedMana == 2, "third Murloc pays full price: 2-Cost Azsharan Scavenger paid 2");
        Check(p.BoardZone.Count(m => m.Card.Id == "TSC_960") == 2, "the discounted Twin-fin Fin Twin still summoned its copy");
        Check(p.BoardZone.Count == 6, "board holds Clownfish, Murloc Raider, Yeti, two Twin-fin Fin Twins and Azsharan Scavenger");
    }

    // [TSC_772] Azsharan Scroll + [TSC_772t] Sunken Scroll — Discover a Fire/Frost/Nature spell; put Sunken Scroll on the bottom.
    private static void AzsharanScroll()
    {
        CheckIdentity("TSC_772", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_772");
        var pending = g.GetPendingDecisions().Single();
        Check(pending.Options.Count == 3, "Azsharan Scroll offers a Discover choice of three spells");
        AnswerDredge(g, 0);
        Check(p.HandZone.Count == 1, "the chosen Discover card is added to the hand");
        var chosen = p.HandZone.Single();
        Check(chosen.Card.Type == CardType.SPELL && chosen.Card.Implemented && IsFireFrostNatureSchool(chosen.Card[GameTag.SPELL_SCHOOL]),
            "the chosen card is an implemented Fire, Frost or Nature spell: " + chosen.Card.Id);
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_772t" && !p.DeckZone[0].Card.Collectible,
            "Azsharan Scroll puts the non-collectible Sunken Scroll on the bottom of the deck");
        Check(p.GraveyardZone.Any(c => c.Card.Id == "TSC_772"), "Azsharan Scroll itself went to the graveyard");

        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "TSC_772t");
        Check(q.HandZone.Count == 3, "Sunken Scroll adds three spells to the hand");
        var spells = q.HandZone.ToArray();
        Check(spells.All(c => c.Card.Type == CardType.SPELL && c.Card.Implemented && IsFireFrostNatureSchool(c.Card[GameTag.SPELL_SCHOOL])),
            "each added card is an implemented Fire, Frost or Nature spell");
        Check(spells.Select(c => c.Card[GameTag.SPELL_SCHOOL]).OrderBy(x => x).SequenceEqual(new[] { 2, 3, 4 }),
            "exactly one Fire, one Frost and one Nature spell are added");
    }

    private static bool IsFireFrostNatureSchool(int school) => school == 2 || school == 3 || school == 4;

    // [TID_700] Disarming Elemental + TID_700e — Battlecry: Dredge for your opponent. Set its Cost to (6).
    private static void DisarmingElemental()
    {
        CheckIdentity("TID_700", 4, 4, 4);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        var bottomYeti = o.DeckZone[0]; // opponent's bottom card: a 4-Cost Yeti
        int oppDeck = o.DeckZone.Count;
        int ownDeck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_700");
        var elemental = p.BoardZone.Single(m => m.Card.Id == "TID_700");
        Check(elemental.AttackDamage == 4 && elemental.Health == 4 && elemental.IsRace(Race.ELEMENTAL), "Disarming Elemental enters as a 4/4 Elemental");
        var pending = g.GetPendingDecisions().Single();
        Check(pending.Options.Count == 3 && pending.ControllerId == p.Id, "the caster gets a choice of the opponent's bottom three cards");
        AnswerDredge(g, 0);
        Check(bottomYeti.Zone == o.DeckZone && o.DeckZone.Last() == bottomYeti, "the chosen card is put on top of the opponent's deck");
        Check(bottomYeti.Cost == 6 && bottomYeti.AppliedEnchantments?.Any(e => e.Card.Id == "TID_700e") == true,
            "its Cost is set to (6) through TID_700e Disarmed");
        Check(o.DeckZone.Count == oppDeck && p.DeckZone.Count == ownDeck, "neither deck loses a card");
        Check(p.BoardZone.Count == 1 && o.BoardZone.Count == 0, "only the Elemental is on the board");
    }

    // [TID_718] Immolate + TID_718e / TID_718e2 — Light every card in the opponent's hand on fire. In 3 turns, any still in hand are destroyed!
    private static void Immolate()
    {
        CheckIdentity("TID_718", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        var yetiA = (Minion)Core2026Proof.Add(o, "CS2_182");
        var ogreB = (Minion)Core2026Proof.Add(o, "CS2_200");
        Core2026Proof.Play(g, p, "TID_718");
        Check(o.HandZone.Count == 2, "the opponent holds two cards when Immolate resolves");
        Check(yetiA.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2") == true && ogreB.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2") == true,
            "every card in the opponent's hand is lit with TID_718e2");
        var actor = o.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "TID_718e");
        Check(actor != null && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "TID_718e is attached to the opponent with a 3-turn countdown");

        Core2026Proof.End(g); // opponent's turn 1
        Check(g.CurrentPlayer == o, "opponent's first turn");
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "first opponent turn: countdown 3 -> 2");
        Check(o.HandZone.Contains(yetiA) && o.HandZone.Contains(ogreB), "both lit cards are still in hand");
        Check(o.HandZone.Count == 3, "the opponent drew a fresh card at turn start");
        var drawn1 = o.HandZone.Single(c => c.Id != yetiA.Id && c.Id != ogreB.Id);
        Check(drawn1.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2") != true, "a card drawn later is not on fire");
        o.BaseMana = 10; o.UsedMana = 0; o.TemporaryMana = 0;
        var playYeti = o.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == yetiA.Id);
        Check(playYeti != null && g.Process(playYeti), "the opponent plays the lit Yeti out of hand");
        Check(o.BoardZone.Contains(yetiA) && !o.HandZone.Contains(yetiA), "the played Yeti left the hand");

        Core2026Proof.End(g); // our turn
        Check(g.CurrentPlayer == p, "back to our turn");
        Check(actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "the countdown only advances on the opponent's turns");
        Core2026Proof.End(g); // opponent's turn 2
        Check(g.CurrentPlayer == o && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "second opponent turn: countdown 2 -> 1");
        Check(o.HandZone.Contains(ogreB), "the lit Ogre is still in hand after two turns");
        Core2026Proof.End(g); // our turn
        Check(g.CurrentPlayer == p, "back to our turn again");
        Core2026Proof.End(g); // opponent's turn 3
        Check(g.CurrentPlayer == o, "opponent's third turn");
        Check(o.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e") != true, "third opponent turn: TID_718e finishes and is removed");
        Check(!o.HandZone.Contains(ogreB), "the lit Ogre that was still in hand is destroyed");
        Check(o.GraveyardZone.Any(c => c.Card.Id == "CS2_200"), "the destroyed Ogre went to the graveyard");
        Check(o.BoardZone.Contains(yetiA) && !yetiA.IsDead, "the lit Yeti played earlier on the board survives");
        Check(o.HandZone.Count > 0 && o.HandZone.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "TID_718e2") != true),
            "only the unlit cards drawn later remain in hand");
    }

    // [TSC_775] Azsharan Ritual (+ TSC_775t Sunken Ritual) — Silence a minion and summon a copy of it; put Sunken Ritual on the bottom.
    private static void AzsharanRitual()
    {
        CheckIdentity("TSC_775", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        var sentinel = Core2026Proof.Summon(o, "TSC_919t"); // Sunken Sentinel: 5/6 Divine Shield, Taunt, Lifesteal
        Check(sentinel.HasTaunt && sentinel.HasDivineShield && sentinel.HasLifeSteal, "the enemy Sunken Sentinel starts with Taunt, Divine Shield and Lifesteal");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_775", sentinel);
        Check(sentinel.IsSilenced && !sentinel.HasTaunt && !sentinel.HasDivineShield && !sentinel.HasLifeSteal && sentinel.AttackDamage == 5 && sentinel.Health == 6,
            "the targeted enemy minion is silenced: it loses Taunt, Divine Shield and Lifesteal and stays 5/6");
        var copies = p.BoardZone.Where(m => m.Card.Id == "TSC_919t").ToArray();
        Check(copies.Length == 1 && copies[0].IsSilenced && copies[0].AttackDamage == 5 && copies[0].Health == 6 && !copies[0].HasTaunt && !copies[0].HasDivineShield && !copies[0].HasLifeSteal,
            "Azsharan Ritual summons one silenced 5/6 copy of it for the caster");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_775t" && !p.DeckZone[0].Card.Collectible,
            "it puts the non-collectible Sunken Ritual on the bottom of the deck");
        Check(p.GraveyardZone.Any(c => c.Card.Id == "TSC_775"), "Azsharan Ritual itself went to the graveyard");

        var g2 = NewGame(CardClass.PRIEST);
        var q = g2.Player1;
        var enemy = q.Opponent;
        var sentinel2 = Core2026Proof.Summon(enemy, "TSC_919t");
        int deck2 = q.DeckZone.Count;
        Core2026Proof.Play(g2, q, "TSC_775t", sentinel2);
        Check(sentinel2.IsSilenced && !sentinel2.HasTaunt && !sentinel2.HasDivineShield && !sentinel2.HasLifeSteal,
            "Sunken Ritual silences the targeted minion");
        var copies2 = q.BoardZone.Where(m => m.Card.Id == "TSC_919t").ToArray();
        Check(copies2.Length == 2 && copies2.All(m => m.IsSilenced && m.AttackDamage == 5 && m.Health == 6 && !m.HasTaunt && !m.HasDivineShield && !m.HasLifeSteal),
            "Sunken Ritual summons two silenced 5/6 copies for the caster");
        Check(q.DeckZone.Count == deck2, "the token spell does not put anything on the bottom of the deck");
    }

    // [TSC_006] Multi-Strike + TSC_006e — Give your hero +2 Attack this turn. They may attack an additional enemy minion.
    private static void MultiStrike()
    {
        CheckIdentity("TSC_006", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var ogre = Core2026Proof.Summon(o, "CS2_200"); // 6/7
        Core2026Proof.Play(g, p, "TSC_006");
        Check(p.Hero.AttackDamage == 2 && p.Hero.CanAttack, "Multi-Strike gives the hero +2 Attack this turn and it can attack");
        Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_006e") == true, "the hero carries TSC_006e Soulbound");
        Check(g.Process(HeroAttackTask.Any(p, o.Hero)), "first hero attack on the enemy hero accepted");
        Check(o.Hero.Damage == 2, "the first attack deals 2 damage to the enemy hero");
        Check(p.Hero.CanAttack, "the hero may attack an additional enemy minion");
        Check(g.Process(HeroAttackTask.Any(p, ogre)), "second hero attack on the enemy Ogre accepted");
        Check(ogre.Health == 5 && ogre.AttackDamage == 6, "the second attack deals 2 damage to the 6/7 Ogre (7 -> 5)");
        Check(p.Hero.Damage == 6 && !p.Hero.IsDead, "the Ogre retaliates for 6 to the hero");
        Check(!p.Hero.CanAttack, "after the additional attack the hero cannot attack again this turn");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +2 Attack expires at the end of the turn");
    }

    // [TSC_944] The Fires of Zin-Azshari + TSC_944e — Replace your deck with minions that cost (5) or more. They cost (5).
    private static void FiresOfZinAzshari()
    {
        CheckIdentity("TSC_944", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_944");
        Check(p.DeckZone.Count == deck, "the deck keeps its size after being replaced");
        Check(p.DeckZone.All(c => c.Card.Type == CardType.MINION && c.Card.Implemented && c.Card.Collectible && c.Card.Cost >= 5),
            "every card in the replaced deck is an implemented collectible minion that costs (5) or more");
        Check(p.DeckZone.All(c => c.Cost == 5), "every replacement minion costs (5)");
        Check(p.DeckZone.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_944e") == true), "each replacement carries TSC_944e The Fiery Deep");
        Check(p.DeckZone.All(c => c.Card.Id != "CS2_182"), "the original Yetis were removed from the deck");
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 0 && p.GraveyardZone.Any(c => c.Card.Id == "TSC_944"),
            "the spell itself went to the graveyard and nothing else is in hand or on the board");
    }

    // [TSC_753] Bloodscent Vilefin + TSC_753e — Battlecry: Dredge. If it's a Murloc, change its Cost to Health instead of Mana.
    private static void BloodscentVilefin()
    {
        CheckIdentity("TSC_753", 3, 3, 4);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var murloc = p.DeckZone.AddGenerated(Cards.FromId("CS2_168"), p.Hero, position: 0, reveal: false); // 1-Cost Murloc Raider at the bottom
        Core2026Proof.Play(g, p, "TSC_753");
        var vilefin = p.BoardZone.Single(m => m.Card.Id == "TSC_753");
        Check(vilefin.AttackDamage == 3 && vilefin.Health == 4 && vilefin.IsRace(Race.MURLOC), "Bloodscent Vilefin enters as a 3/4 Murloc");
        AnswerDredge(g, 0);
        Check(murloc.Zone == p.DeckZone && p.DeckZone.Last() == murloc, "Dredge puts the Murloc Raider on top of the deck");
        Check(murloc.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_753e") == true, "the Murloc gets TSC_753e Fresh Scent");
        Check(CostRules.Quote(p, murloc).Kind == CostPaymentKind.Health, "the Dredged Murloc is quoted as costing Health instead of Mana");
        Generic.Draw(p);
        Check(p.HandZone.Count == 1 && ReferenceEquals(p.HandZone.Single(), murloc), "drawing it puts the Murloc Raider in hand");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var playMurloc = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == murloc.Id);
        Check(playMurloc != null && g.Process(playMurloc), "the Murloc Raider can be played for Health");
        Check(p.UsedMana == 0 && p.Hero.Damage == 1 && p.BoardZone.Contains(murloc), "it costs 1 Health instead of 1 Mana");
        Check(p.HandZone.Count == 0, "the played Murloc left the hand");

        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var yeti = q.DeckZone[0]; // bottom card: a 4-Cost Yeti (not a Murloc)
        Core2026Proof.Play(g2, q, "TSC_753");
        AnswerDredge(g2, 0);
        Check(yeti.Zone == q.DeckZone && q.DeckZone.Last() == yeti, "Dredge puts the bottom Yeti on top of the deck");
        Check(yeti.AppliedEnchantments == null && yeti.Cost == 4 && CostRules.Quote(q, yeti).Kind == CostPaymentKind.Mana,
            "a non-Murloc Dredged card gets no Fresh Scent and keeps its 4 Mana Cost");
    }

    // [TID_949] Front Lines — Summon a minion from each player's deck. Repeat until either side of the battlefield is full.
    private static void FrontLines()
    {
        CheckIdentity("TID_949", 9, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var o = p.Opponent;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        foreach (var card in o.DeckZone.ToArray()) o.DeckZone.Remove(card);
        for (int i = 0; i < 10; i++)
        {
            p.DeckZone.AddGenerated(Cards.FromId("CS2_182"), p.Hero, position: 0, reveal: false);
            o.DeckZone.AddGenerated(Cards.FromId("CS2_182"), o.Hero, position: 0, reveal: false);
        }
        Core2026Proof.Play(g, p, "TID_949");
        Check(p.UsedMana == 9, "Front Lines costs 9 Mana");
        Check(p.BoardZone.Count == 7 && o.BoardZone.Count == 7, "Front Lines fills both battlefields with 7 minions each");
        Check(p.BoardZone.All(m => m.Card.Id == "CS2_182" && m.AttackDamage == 4 && m.Health == 5) && o.BoardZone.All(m => m.Card.Id == "CS2_182"),
            "each summoned minion is a 4/5 Yeti from the respective deck");
        Check(p.DeckZone.Count == 3 && o.DeckZone.Count == 3, "each player recruited seven minions from their own deck");

        var g2 = NewGame(CardClass.PALADIN);
        var q = g2.Player1;
        var enemy = q.Opponent;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        foreach (var card in enemy.DeckZone.ToArray()) enemy.DeckZone.Remove(card);
        for (int i = 0; i < 10; i++)
        {
            q.DeckZone.AddGenerated(Cards.FromId("CS2_182"), q.Hero, position: 0, reveal: false);
            enemy.DeckZone.AddGenerated(Cards.FromId("CS2_182"), enemy.Hero, position: 0, reveal: false);
        }
        for (int i = 0; i < 4; i++) Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(g2, q, "TID_949");
        Check(q.BoardZone.Count == 7 && enemy.BoardZone.Count == 3,
            "with 4 friendly minions already present, the recruits fill the friendly side to 7 and stop once it is full (opponent at 3)");
        Check(q.DeckZone.Count == 7 && enemy.DeckZone.Count == 7, "each side recruited three minions in the staggered case");
        Check(enemy.BoardZone.All(m => m.Card.Id == "CS2_182" && m.Health == 5), "the opponent's three recruited Yetis are unharmed");
    }

    // [TSC_643] Spellcoiler — Battlecry: If you've cast a spell while holding this, Discover a spell.
    private static void Spellcoiler()
    {
        CheckIdentity("TSC_643", 2, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var held = (Minion)Core2026Proof.Add(p, "TSC_643");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // spell cast while holding
        Core2026Proof.PlayEntity(g, p, held);
        var pending = g.GetPendingDecisions().Single();
        Check(pending.Options.Count == 3, "a spell cast while holding Spellcoiler opens a Discover choice of three spells");
        AnswerDredge(g, 0);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Type == CardType.SPELL && p.HandZone.Single().Card.Implemented,
            "the chosen spell is added to the hand: " + (p.HandZone.Count == 1 ? p.HandZone.Single().Card.Id : "none"));
        Check(p.BoardZone.Single(m => m.Card.Id == "TSC_643").AttackDamage == 2 && p.BoardZone.Single(m => m.Card.Id == "TSC_643").Health == 3,
            "Spellcoiler enters as a 2/3 Naga");

        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        Core2026Proof.PlayEntity(g2, q, Core2026Proof.Add(q, "TSC_643"));
        var pending2 = g2.GetPendingDecisions().ToArray();
        Check(q.HandZone.Count == 0 && !pending2.Any(d => d.Kind != DecisionKind.Options) && q.BoardZone.Single(m => m.Card.Id == "TSC_643").AttackDamage == 2,
            "without a spell cast while holding, Spellcoiler enters as a 2/3 with no Discover choice and adds nothing to hand");
    }

    // [TSC_630] Wrathspine Enchanter — Battlecry: Cast a copy of a Fire, Frost, and Nature spell in your hand (targets chosen randomly).
    private static string[] CompletedCastIds(Game g) =>
        g.HistoryFacts.Query.Casts().Where(f => f.DefinitionKnown && f.Outcome == HistoryCastOutcome.Completed && f.ControllerId == g.CurrentPlayer.Id)
            .Select(f => f.Definition.ReadDefinition().Id).ToArray();

    private static void WrathspineEnchanter()
    {
        CheckIdentity("TSC_630", 7, 5, 4);
        // A: one spell of each school in hand, empty enemy board.
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Add(p, "CS2_032"); // Flamestrike: Fire, 5 to all enemy minions
        Core2026Proof.Add(p, "CS2_028"); // Blizzard: Frost, 2 to all enemy minions
        Core2026Proof.Add(p, "TSC_923"); // Bioluminescence: Nature, give your minions Spell Damage +1
        Core2026Proof.Play(g, p, "TSC_630");
        var enchanter = p.BoardZone.Single(m => m.Card.Id == "TSC_630");
        Check(enchanter.AttackDamage == 5 && enchanter.Health == 4 && enchanter.IsRace(Race.NAGA), "Wrathspine Enchanter enters as a 5/4 Naga");
        var castIds = CompletedCastIds(g).OrderBy(x => x).ToArray();
        Check(castIds.SequenceEqual(new[] { "CS2_028", "CS2_032", "TSC_923" }),
            "one Fire, one Frost and one Nature copy were cast: " + string.Join(",", castIds));
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0 && p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 0,
            "with no enemy minions the copied damage spells do nothing and the Nature copy buffs only the friendly board");
        Check(p.HandZone.Count == 3 && p.HandZone.Any(c => c.Card.Id == "CS2_032") && p.HandZone.Any(c => c.Card.Id == "CS2_028") && p.HandZone.Any(c => c.Card.Id == "TSC_923"),
            "the three original spells stay in hand");

        // B: Fire + Frost + a Holy spell (not copied); copies resolve against two enemy Ogres.
        var g2 = NewGame(CardClass.SHAMAN);
        var q = g2.Player1;
        Core2026Proof.Add(q, "CS2_032"); // Fire
        Core2026Proof.Add(q, "CS2_028"); // Frost
        Core2026Proof.Add(q, "CS2_092"); // Blessing of Kings: Holy, not a Fire/Frost/Nature spell
        Core2026Proof.Summon(q.Opponent, "CS2_200"); // 6/7 Ogre
        Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(g2, q, "TSC_630");
        var casts2 = CompletedCastIds(g2).OrderBy(x => x).ToArray();
        Check(casts2.SequenceEqual(new[] { "CS2_028", "CS2_032" }),
            "only the Fire and Frost spells are copied; the Holy spell in hand is ignored: " + string.Join(",", casts2));
        Check(q.Opponent.BoardZone.Count == 0 && q.Opponent.GraveyardZone.Count(c => c.Card.Id == "CS2_200") == 2,
            "the copied Flamestrike (5) plus Blizzard (2) kill both 6/7 Ogres");
        Check(q.HandZone.Count == 3 && q.HandZone.Any(c => c.Card.Id == "CS2_092"), "all three hand spells remain in hand");
        Check(q.Opponent.Hero.Damage == 0 && q.BoardZone.Count == 1, "the enemy hero is untouched and only the Enchanter is on the friendly board");

        // C: two Frost spells in hand: exactly one random Frost spell is copied.
        var g3 = NewGame(CardClass.SHAMAN);
        var r = g3.Player1;
        Core2026Proof.Add(r, "CS2_032"); // Fire
        Core2026Proof.Add(r, "CS2_024"); // Frostbolt: Frost
        Core2026Proof.Add(r, "CS2_028"); // Blizzard: Frost
        Core2026Proof.Play(g3, r, "TSC_630");
        var casts3 = CompletedCastIds(g3);
        Check(casts3.Length == 2 && casts3.Contains("CS2_032") && (casts3.Contains("CS2_024") ^ casts3.Contains("CS2_028")),
            "exactly one random Frost spell is copied when two are in hand: " + string.Join(",", casts3));
        Check(r.HandZone.Count == 3 && r.HandZone.Any(c => c.Card.Id == "CS2_024") && r.HandZone.Any(c => c.Card.Id == "CS2_028"),
            "both Frost originals stay in hand");
    }

    // [TSC_649] Ini Stormcoil — Battlecry: Choose a friendly Mech. Summon a copy of it with Rush, Windfury, and Divine Shield.
    private static void IniStormcoil()
    {
        CheckIdentity("TSC_649", 5, 4, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var mech = Core2026Proof.Summon(p, "TSC_776"); // 3/4 Azsharan Sweeper Mech
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var card = Core2026Proof.Add(p, "TSC_649");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.Target?.Id == yeti.Id),
            "a friendly non-Mech (Yeti) is not a legal target for Ini Stormcoil");
        Core2026Proof.PlayEntity(g, p, card, mech);
        var stormcoil = p.BoardZone.Single(m => m.Card.Id == "TSC_649");
        Check(stormcoil.AttackDamage == 4 && stormcoil.Health == 4, "Ini Stormcoil enters as a 4/4");
        var copies = p.BoardZone.Where(m => m.Card.Id == "TSC_776" && m.Id != mech.Id).ToArray();
        Check(copies.Length == 1 && p.BoardZone.Count == 4, "Battlecry summons one copy of the chosen Mech");
        var copy = copies[0];
        Check(copy.AttackDamage == 3 && copy.Health == 4 && copy.IsRace(Race.MECHANICAL) && copy.IsRush && copy.HasWindfury && copy.HasDivineShield,
            "the copy is a 3/4 Mech with Rush, Windfury and Divine Shield");
        Check(CombatRules.AttackLimit(copy) == 2, "Windfury raises the copy's attack limit to 2");
        Check(!mech.IsRush && !mech.HasWindfury && !mech.HasDivineShield && !ReferenceEquals(mech, copy), "the original Mech keeps its printed keywords only");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == copy.Id && t.Target?.Id == enemyYeti.Id),
            "the copy can attack an enemy minion on the turn it was summoned (Rush)");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == mech.Id),
            "the original Mech cannot attack on the turn it was summoned (no Rush)");
        Core2026Proof.Play(g, p, "TSC_963", copy); // Filletfighter Battlecry: deal 1 damage
        Check(copy.Health == 4 && !copy.HasDivineShield && !copy.IsDead && copy.Zone == p.BoardZone,
            "the copy's Divine Shield absorbs the 1 damage: still at 4 Health with the shield popped");
    }

    // [TSC_218] Lady S'theno — After you cast a spell, attack the lowest Health enemy.
    private static void LadyStheno()
    {
        CheckIdentity("TSC_218", 3, 1, 4);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var ogre = Core2026Proof.Summon(o, "CS2_200"); // 6/7
        var yeti = Core2026Proof.Summon(o, "CS2_182"); // 4/5
        yeti.Damage = 3; // Health 2 -> the lowest-Health enemy
        Core2026Proof.Play(g, p, "TSC_218");
        var stheno = p.BoardZone.Single(m => m.Card.Id == "TSC_218");
        Check(stheno.AttackDamage == 1 && stheno.Health == 4 && stheno.IsRace(Race.NAGA) && stheno[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            "Lady S'theno enters as a 1/4 Naga with Immune while attacking");
        Core2026Proof.Play(g, p, "CS2_024", o.Hero); // Frostbolt: 3 to the enemy hero, then S'theno attacks
        Check(o.Hero.Damage == 3, "Frostbolt dealt 3 damage to the enemy hero");
        Check(yeti.Health == 1 && !yeti.IsDead && ogre.Health == 7, "after the spell S'theno attacked the lowest-Health enemy: the damaged Yeti at 2 Health -> 1");
        Check(stheno.Health == 4 && !stheno.IsDead && stheno.Zone == p.BoardZone, "the Yeti's 4 retaliation damage is prevented by Immune while attacking");
        Core2026Proof.Play(g, p, "CS2_024", o.Hero); // second spell: S'theno attacks the 1-Health Yeti again
        Check(o.Hero.Damage == 6 && yeti.Zone == o.GraveyardZone, "a second spell makes S'theno attack the 1-Health Yeti again and kill it");
        Check(stheno.Health == 4 && !stheno.IsDead && ogre.Health == 7 && ogre.Zone == o.BoardZone, "S'theno is unharmed and the 7-Health Ogre was not chosen");

        // The enemy hero can itself be the lowest-Health enemy.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var q = g2.Player1;
        var enemy = q.Opponent;
        var ogre2 = Core2026Proof.Summon(enemy, "CS2_200"); // 6/7
        enemy.Hero.Damage = 28; // 2 Health -> lowest enemy
        Core2026Proof.Play(g2, q, "TSC_218");
        Core2026Proof.Play(g2, q, "CS2_024", ogre2); // Frostbolt: 3 to the Ogre, then attack the lowest-Health enemy
        Check(ogre2.Health == 4, "Frostbolt dealt 3 damage to the 6/7 Ogre (7 -> 4)");
        Check(enemy.Hero.Damage == 29, "S'theno attacked the enemy hero at 2 Health for 1 (28 -> 29)");
        Check(q.BoardZone.Single(m => m.Card.Id == "TSC_218").Health == 4, "S'theno remains at 4 Health");
    }

    // [TSC_659] Trenchstalker — Battlecry: Attack three different random enemies.
    private static void Trenchstalker()
    {
        CheckIdentity("TSC_659", 9, 8, 9);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var totem1 = Core2026Proof.Summon(o, "TSC_922"); // 0/3 Anchored Totem
        var totem2 = Core2026Proof.Summon(o, "TSC_922");
        Core2026Proof.Play(g, p, "TSC_659");
        var trench = p.BoardZone.Single(m => m.Card.Id == "TSC_659");
        Check(trench.AttackDamage == 8 && trench.Health == 9 && trench.IsRace(Race.BEAST), "Trenchstalker enters as an 8/9 Beast");
        Check(o.Hero.Damage == 8, "with exactly three enemies (hero + two totems), the enemy hero is attacked for 8");
        Check(totem1.Zone == o.GraveyardZone && totem2.Zone == o.GraveyardZone, "both 0/3 Anchored Totems are attacked and destroyed");
        Check(trench.Health == 9 && !trench.IsDead && trench.Zone == p.BoardZone && p.BoardZone.Count == 1,
            "Trenchstalker survives at 9 Health (the totems have 0 Attack) and is alone on the friendly board");
        Check(o.BoardZone.Count == 0, "no enemy minions remain");

        // Four identical 0-Attack totems plus the hero: exactly three different enemies are attacked.
        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var enemy = q.Opponent;
        var totems = new Minion[4];
        for (int i = 0; i < 4; i++) totems[i] = Core2026Proof.Summon(enemy, "TSC_922");
        Core2026Proof.Play(g2, q, "TSC_659");
        var trench2 = q.BoardZone.Single(m => m.Card.Id == "TSC_659");
        int dead = totems.Count(t => t.Zone == enemy.GraveyardZone);
        int heroHits = enemy.Hero.Damage / 8;
        Check(dead + heroHits == 3 && dead <= 3 && (enemy.Hero.Damage == 0 || enemy.Hero.Damage == 8),
            "exactly three different enemies are attacked: " + dead + " totems destroyed, enemy hero damage " + enemy.Hero.Damage);
        Check(enemy.BoardZone.Count == 4 - dead && trench2.Health == 9 && !trench2.IsDead, "the remaining totems are untouched and Trenchstalker survives");
    }

    // Abyssal Curse package — TSC_955 Sira'kess Cultist, TSC_955t Abyssal Curse, TSC_956 Dragged Below,
    // TSC_959 Za'qul (+TSC_959e), TSC_924 Abyssal Wave.
    private static void AbyssalCurse()
    {
        // ---- [TSC_955] Sira'kess Cultist + the Curse's own HAND TURN_START escalation and expiry.
        CheckIdentity("TSC_955", 3, 3, 4);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "TSC_955");
        var cultist = p.BoardZone.Single(m => m.Card.Id == "TSC_955");
        Check(cultist.AttackDamage == 3 && cultist.Health == 4 && cultist.IsRace(Race.NAGA), "Sira'kess Cultist enters as a 3/4 Naga");
        Check(o.HandZone.Count == 1 && o.HandZone.Single().Card.Id == "TSC_955t", "Battlecry gives the opponent an Abyssal Curse token");
        var curse = (Playable)o.HandZone.Single();
        Check(curse.Card.Type == CardType.SPELL && !curse.Card.Collectible && curse.Cost == 2,
            "Abyssal Curse is a non-collectible 2-Cost Warlock spell token");
        Check(curse[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && curse[GameTag.TAG_SCRIPT_DATA_NUM_2] == 2, "the Curse starts at 1 damage with 2 turns remaining");
        Core2026Proof.End(g); // opponent's turn 1
        Check(g.CurrentPlayer == o, "opponent's first turn");
        Check(o.Hero.Damage == 1 && p.Hero.Damage == 0, "at the start of the cursed player's turn the Curse deals 1 damage to them and the Warlock is not healed");
        Check(o.HandZone.Contains(curse) && curse[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && curse[GameTag.TAG_SCRIPT_DATA_NUM_2] == 1,
            "the Curse escalates: now 2 damage with 1 turn remaining");
        Check(o.HandZone.Count == 2, "the opponent drew a card at turn start alongside the Curse");
        Core2026Proof.End(g); // our turn
        Check(g.CurrentPlayer == p && o.Hero.Damage == 1 && o.HandZone.Contains(curse), "the Curse waits unchanged during the Warlock's turn");
        Core2026Proof.End(g); // opponent's turn 2
        Check(g.CurrentPlayer == o && o.Hero.Damage == 3, "the escalated Curse deals 2 more damage on the second turn (total 3)");
        Check(!o.HandZone.Contains(curse) && o.GraveyardZone.Contains(curse), "after two turns the Curse removes itself from hand to the graveyard");
        Check(o.HandZone.Count == 2 && o.HandZone.All(c => c.Card.Id == "CS2_182"), "only the two cards drawn on the turn starts remain in hand");

        // ---- [TSC_956] Dragged Below: 4 damage to a minion + a Curse.
        CheckIdentity("TSC_956", 3, 0, 0, CardType.SPELL);
        var g2 = NewGame(CardClass.WARLOCK);
        var q = g2.Player1;
        var enemy2 = q.Opponent;
        var ogre = Core2026Proof.Summon(enemy2, "CS2_200"); // 6/7
        Core2026Proof.Play(g2, q, "TSC_956", ogre);
        Check(ogre.Health == 3 && !ogre.IsDead && ogre.Zone == enemy2.BoardZone, "Dragged Below deals 4 damage to the targeted minion (6/7 Ogre -> 6/3)");
        Check(enemy2.HandZone.Count == 1 && enemy2.HandZone.Single().Card.Id == "TSC_955t", "it also gives the opponent an Abyssal Curse");
        Check(enemy2.Hero.Damage == 0 && q.Hero.Damage == 0, "no hero damage has happened yet");
        Core2026Proof.End(g2);
        var draggedCurse = enemy2.HandZone.Single(c => c.Card.Id == "TSC_955t");
        Check(enemy2.Hero.Damage == 1 && draggedCurse[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "the Curse ticks on the opponent's turn: 1 damage and it escalates to 2");

        // ---- [TSC_959] Za'qul: heals the Warlock for the damage its Curses deal, until it leaves play.
        CheckIdentity("TSC_959", 5, 6, 5);
        var g3 = NewGame(CardClass.WARLOCK);
        var r = g3.Player1;
        var victim3 = r.Opponent;
        r.Hero.Damage = 5; // missing 5 Health so healing is visible
        Core2026Proof.Play(g3, r, "TSC_959");
        var zaqul = r.BoardZone.Single(m => m.Card.Id == "TSC_959");
        Check(zaqul.AttackDamage == 6 && zaqul.Health == 5, "Za'qul enters as a 6/5");
        Check(r.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_959e") == true, "Za'qul attaches TSC_959e Cursed to the controller");
        Check(victim3.HandZone.Count == 1 && victim3.HandZone.Single().Card.Id == "TSC_955t", "Battlecry gives the opponent an Abyssal Curse");
        Core2026Proof.End(g3); // opponent turn 1
        Check(g3.CurrentPlayer == victim3 && victim3.Hero.Damage == 1, "the Curse deals 1 damage to the opponent at the start of their turn");
        Check(r.Hero.Damage == 4, "Za'qul heals the Warlock for the 1 damage dealt (5 -> 4 missing)");
        Core2026Proof.End(g3); // our turn
        Check(g3.CurrentPlayer == r && r.Hero.Damage == 4 && victim3.Hero.Damage == 1, "no damage or healing on the Warlock's own turn");
        Core2026Proof.End(g3); // opponent turn 2
        Check(g3.CurrentPlayer == victim3 && victim3.Hero.Damage == 3, "the escalated Curse deals 2 more damage on the second turn (total 3)");
        Check(r.Hero.Damage == 2, "Za'qul heals the Warlock for the 2 damage dealt (4 -> 2 missing)");
        Core2026Proof.End(g3); // our turn
        Check(g3.CurrentPlayer == r, "our turn again");
        Core2026Proof.End(g3); // opponent turn 3
        Check(g3.CurrentPlayer == victim3 && victim3.Hero.Damage == 3 && r.Hero.Damage == 2, "the Curse expired after two turns: no further damage or healing");
        Check(victim3.HandZone.All(c => c.Card.Id != "TSC_955t"), "the expired Curse is no longer in the opponent's hand");

        // ---- [TSC_924] Abyssal Wave: 4 damage to all minions + a Curse; multiple Curses tick independently.
        CheckIdentity("TSC_924", 6, 0, 0, CardType.SPELL);
        var g4 = NewGame(CardClass.WARLOCK);
        var s = g4.Player1;
        var enemy4 = s.Opponent;
        var ownYeti = Core2026Proof.Summon(s, "CS2_182"); // 4/5
        var enemyOgre = Core2026Proof.Summon(enemy4, "CS2_200"); // 6/7
        Core2026Proof.Play(g4, s, "TSC_924");
        Check(ownYeti.Health == 1 && !ownYeti.IsDead && ownYeti.Zone == s.BoardZone, "Abyssal Wave deals 4 damage to the Warlock's own 4/5 Yeti (Health 1)");
        Check(enemyOgre.Health == 3 && !enemyOgre.IsDead && enemyOgre.Zone == enemy4.BoardZone, "it also deals 4 damage to the enemy 6/7 Ogre (Health 3)");
        Check(s.Hero.Damage == 0 && enemy4.Hero.Damage == 0, "heroes are not damaged by Abyssal Wave");
        Check(enemy4.HandZone.Count == 1 && enemy4.HandZone.Single().Card.Id == "TSC_955t", "Abyssal Wave gives the opponent an Abyssal Curse");
        Core2026Proof.End(g4);
        Check(enemy4.Hero.Damage == 1 && enemy4.HandZone.Single(c => c.Card.Id == "TSC_955t")[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "the Curse ticks at the start of the opponent's turn: 1 damage, escalating to 2");

        var g5 = NewGame(CardClass.WARLOCK);
        var t = g5.Player1;
        var enemy5 = t.Opponent;
        t.Hero.Damage = 6;
        Core2026Proof.Play(g5, t, "TSC_959"); // Za'qul: aura + first Curse
        Core2026Proof.Play(g5, t, "TSC_955"); // Sira'kess Cultist: second Curse
        Check(enemy5.HandZone.Count(c => c.Card.Id == "TSC_955t") == 2, "two Abyssal Curses sit in the opponent's hand");
        Core2026Proof.End(g5); // opponent turn 1: both tick for 1
        Check(enemy5.Hero.Damage == 2, "both Curses deal 1 damage at the start of the opponent's turn (total 2)");
        Check(t.Hero.Damage == 4, "Za'qul heals the Warlock for the full 2 damage dealt (6 -> 4 missing)");
        Check(enemy5.HandZone.Where(c => c.Card.Id == "TSC_955t").All(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && c[GameTag.TAG_SCRIPT_DATA_NUM_2] == 1),
            "both Curses now read 2 damage with 1 turn remaining");
        Core2026Proof.End(g5); // our turn
        Check(t.Hero.Damage == 4 && enemy5.Hero.Damage == 2, "no Curse damage or healing during the Warlock's turn");
        Core2026Proof.End(g5); // opponent turn 2: both tick for 2
        Check(enemy5.Hero.Damage == 6, "second turn: both escalated Curses deal 2 each (total 4 more, 6 total)");
        Check(t.Hero.Damage == 0, "Za'qul heals the Warlock for the 4 damage dealt (4 -> 0 missing)");
        Check(enemy5.HandZone.All(c => c.Card.Id != "TSC_955t"), "both Curses expire after their second tick");

        // Za'qul must remain on the board for the healing aura.
        var g6 = NewGame(CardClass.WARLOCK);
        var u = g6.Player1;
        var victim6 = u.Opponent;
        u.Hero.Damage = 5;
        Core2026Proof.Play(g6, u, "TSC_959");
        var doomed = u.BoardZone.Single(m => m.Card.Id == "TSC_959");
        Core2026Proof.Kill(g6, doomed);
        Check(doomed.Zone == u.GraveyardZone, "Za'qul dies");
        Core2026Proof.End(g6);
        Check(victim6.Hero.Damage == 1 && u.Hero.Damage == 5, "without Za'qul on the board the Curse still deals 1 damage but the Warlock is not healed");
    }

    // [TSC_052] School Teacher + [TSC_052t] Nagaling — Add a 1/1 Nagaling to your hand. Discover a spell that costs (3) or less to teach it.
    private static void SchoolTeacher()
    {
        CheckIdentity("TSC_052", 4, 5, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TSC_052");
        var teacher = p.BoardZone.Single(m => m.Card.Id == "TSC_052");
        Check(teacher.AttackDamage == 5 && teacher.Health == 4 && teacher.IsRace(Race.NAGA), "School Teacher enters as a 5/4 Naga");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TSC_052t", "Battlecry first adds a 1/1 Nagaling token to the hand");
        var pending = g.GetPendingDecisions().Single(d => d.Kind != DecisionKind.Options);
        Check(pending.Options.Count == 3, "then offers a Discover choice of three spells costing (3) or less");
        AnswerDredge(g, 0);
        var nagaling = (Minion)p.HandZone.Single();
        Check(nagaling.Card.Id == "TSC_052t" && nagaling.Card.Type == CardType.MINION && !nagaling.Card.Collectible && nagaling.Card.IsRace(Race.NAGA),
            "the Nagaling token stays in hand as a non-collectible Naga minion");
        var taught = PayloadRules.Entries(nagaling, 1).FirstOrDefault();
        Check(taught != null && taught.Card.Type == CardType.SPELL && taught.Card.Cost <= 3 && taught.Card.Implemented,
            "the chosen spell is stored on the Nagaling: " + (taught == null ? "none" : taught.Card.Id + " (cost " + taught.Card.Cost + ")"));
        Check(taught != null && nagaling[GameTag.TAG_SCRIPT_DATA_NUM_1] == taught.Id, "the taught payload is exposed through script tag 1 for the client text");
        string taughtId = taught.Card.Id;

        // Play the Nagaling: its Battlecry casts the taught spell (Options supplies a legal target when one is needed).
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var play = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == nagaling.Id);
        Check(play != null, "Nagaling has a legal play option");
        Check(g.Process(play), "Nagaling is played");
        Check(p.UsedMana == 1, "Nagaling costs 1 Mana");
        Check(!p.HandZone.Contains(nagaling), "the played Nagaling leaves the hand");
        var casts = g.HistoryFacts.Query.Casts().Where(f => f.ControllerId == p.Id && f.DefinitionKnown && f.Outcome == HistoryCastOutcome.Completed)
            .Select(f => f.Definition.ReadDefinition().Id).ToArray();
        Check(casts.Contains(taughtId), "Nagaling's Battlecry casts the taught spell (" + taughtId + "); completed casts: " + string.Join(",", casts));
    }

    // [TSC_070] Harpoon Gun — 3-mana 3/2 Hunter Rare weapon: After your hero attacks, Dredge. If it's a Beast, reduce its Cost by (2).
    private static void HarpoonGun()
    {
        CheckIdentity("TSC_070", 3, 3, 2, CardType.WEAPON);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var beast = p.DeckZone.AddGenerated(Cards.FromId("TSC_653"), p.Hero, position: 0, reveal: false); // 1-Cost Bottomfeeder (Beast) at the bottom
        Core2026Proof.Play(g, p, "TSC_070");
        var gun = p.Hero.Weapon;
        Check(gun != null && gun.Card.Id == "TSC_070" && gun.AttackDamage == 3 && gun.Durability == 2, "Harpoon Gun is equipped as a 3/2 weapon");
        Check(g.Process(HeroAttackTask.Any(p, o.Hero)), "the hero attacks the enemy hero with Harpoon Gun");
        Check(o.Hero.Damage == 3, "the attack dealt 3 damage to the enemy hero");
        var choice = g.GetPendingDecisions().Single(d => d.Kind != DecisionKind.Options);
        Check(choice.Options.Count == 3, "after the hero attack Harpoon Gun opens a Dredge choice of three cards");
        Check(g.TryAnswer(new DecisionAnswer(choice.Id, choice.ControllerId, new[] { choice.Options[0].OptionId }), out _), "Dredge choice accepted");
        Check(beast.Zone == p.DeckZone && p.DeckZone.Last() == beast, "Dredge puts the chosen Beast on top of the deck");
        Check(beast.Cost == 0, "because it is a Beast, its Cost is reduced by (2): 1 -> 0");
        Generic.Draw(p);
        Check(p.HandZone.Count == 1 && ReferenceEquals(p.HandZone.Single(), beast) && p.HandZone.Single().Cost == 0,
            "the reduced Cost stays after drawing the Beast into hand");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var playBeast = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == beast.Id);
        Check(playBeast != null && g.Process(playBeast) && p.UsedMana == 0, "the discounted Beast can be played for 0 Mana");
        Check(p.BoardZone.Any(m => m.Card.Id == "TSC_653"), "Bottomfeeder entered play");

        // A non-Beast Dredged card is put on top with its Cost unchanged.
        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var enemy = q.Opponent;
        var yeti = q.DeckZone[0]; // bottom card of the default Yeti deck (not a Beast)
        Core2026Proof.Play(g2, q, "TSC_070");
        Check(g2.Process(HeroAttackTask.Any(q, enemy.Hero)), "second game: the hero attacks with Harpoon Gun");
        var choice2 = g2.GetPendingDecisions().Single(d => d.Kind != DecisionKind.Options);
        Check(g2.TryAnswer(new DecisionAnswer(choice2.Id, choice2.ControllerId, new[] { choice2.Options[0].OptionId }), out _), "Dredge choice accepted");
        Check(yeti.Zone == q.DeckZone && q.DeckZone.Last() == yeti && yeti.Cost == 4 && yeti.AppliedEnchantments == null,
            "a non-Beast Dredged card is put on top with its Cost unchanged (4)");
    }

    // [TSC_209] Whirlpool — Destroy all minions and all copies of them (wherever they are).
    private static void Whirlpool()
    {
        CheckIdentity("TSC_209", 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        foreach (var card in o.DeckZone.ToArray()) o.DeckZone.Remove(card);
        for (int i = 0; i < 15; i++)
        {
            p.DeckZone.AddGenerated(Cards.FromId("CS2_182"), p.Hero, position: 0, reveal: false); // Yeti
            p.DeckZone.AddGenerated(Cards.FromId("CS2_029"), p.Hero, position: 0, reveal: false); // Fireball
            o.DeckZone.AddGenerated(Cards.FromId("CS2_200"), o.Hero, position: 0, reveal: false); // Ogre
            o.DeckZone.AddGenerated(Cards.FromId("CS2_182"), o.Hero, position: 0, reveal: false); // Yeti
        }
        Check(p.DeckZone.Count == 30 && p.DeckZone.Count(c => c.Card.Id == "CS2_182") == 15 && p.DeckZone.Count(c => c.Card.Id == "CS2_029") == 15 &&
            o.DeckZone.Count == 30 && o.DeckZone.Count(c => c.Card.Id == "CS2_200") == 15 && o.DeckZone.Count(c => c.Card.Id == "CS2_182") == 15,
            "test decks hold 15 Yetis + 15 Fireballs (player) and 15 Ogres + 15 Yetis (opponent)");
        Core2026Proof.Summon(p, "CS2_182"); // friendly Yeti on board
        Core2026Proof.Summon(o, "CS2_200"); // enemy Ogre on board
        Core2026Proof.Summon(o, "CS2_182"); // enemy Yeti on board
        Core2026Proof.Add(p, "CS2_029"); // Fireball in hand: not a minion, must survive
        Core2026Proof.Add(p, "CS2_182"); // Yeti copy in hand
        Core2026Proof.Add(p, "CS2_200"); // Ogre copy in hand
        Core2026Proof.Add(o, "CS2_182"); // Yeti copy in opponent hand
        Core2026Proof.Add(o, "TSC_922"); // Anchored Totem in opponent hand: a minion that is not a board copy, must survive
        Core2026Proof.Play(g, p, "TSC_209");
        Check(p.BoardZone.Count == 0 && o.BoardZone.Count == 0, "all minions on both battlefields are destroyed");
        Check(p.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 17, "player graveyard holds the board Yeti, the hand Yeti copy and the 15 Yeti deck copies (17); got " + p.GraveyardZone.Count(c => c.Card.Id == "CS2_182"));
        Check(p.GraveyardZone.Count(c => c.Card.Id == "CS2_200") == 1, "player graveyard holds the hand Ogre copy; got " + p.GraveyardZone.Count(c => c.Card.Id == "CS2_200"));
        Check(p.GraveyardZone.Any(c => c.Card.Id == "TSC_209"), "Whirlpool itself went to the graveyard");
        Check(o.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 17, "opponent graveyard holds the board Yeti, the hand Yeti copy and the 15 Yeti deck copies (17); got " + o.GraveyardZone.Count(c => c.Card.Id == "CS2_182"));
        Check(o.GraveyardZone.Count(c => c.Card.Id == "CS2_200") == 16, "opponent graveyard holds the board Ogre and the 15 Ogre deck copies (16); got " + o.GraveyardZone.Count(c => c.Card.Id == "CS2_200"));
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_029", "the player's hand keeps only the non-minion Fireball; the Yeti and Ogre copies are gone");
        Check(o.HandZone.Count == 1 && o.HandZone.Single().Card.Id == "TSC_922", "the opponent's hand keeps the unrelated minion (Anchored Totem); the Yeti copy is gone");
        Check(p.DeckZone.Count == 15 && p.DeckZone.All(c => c.Card.Id == "CS2_029"), "all 15 Yeti copies are removed from the player's deck, leaving the 15 Fireballs");
        Check(o.DeckZone.Count == 0, "all 15 Ogre and 15 Yeti copies are removed from the opponent's deck");
    }

    // [TSC_929] Emergency Maneuvers + [TSC_929t] Improved Emergency Maneuvers — Secret: When a friendly minion dies, summon a copy/copies Dormant for 1 turn.
    private static void EmergencyManeuvers()
    {
        CheckIdentity("TSC_929", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // friendly 4/5 Yeti
        Core2026Proof.Play(g, p, "TSC_929");
        Check(p.SecretZone.Count == 1 && p.SecretZone.Single().Card.Id == "TSC_929", "Emergency Maneuvers is armed in the Secret zone");
        Core2026Proof.End(g); // opponent's turn: the Secret is live
        Check(g.CurrentPlayer == p.Opponent, "opponent's turn: the Secret is live");
        Core2026Proof.Kill(g, yeti); // friendly Yeti dies during the opponent's turn
        Check(yeti.Zone == p.GraveyardZone, "the friendly Yeti died");
        var copies = p.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(copies.Length == 1 && copies[0].AttackDamage == 4 && copies[0].Health == 5, "when the friendly minion dies, the Secret summons a fresh 4/5 copy of it");
        var copy = copies[0];
        Check(copy.IsDormant && copy[GameTag.DORMANT] == 1 && copy[GameTag.UNTOUCHABLE] == 1 && DormantRules.TurnsRemaining(copy) == 1,
            "the summoned copy is Dormant with 1 turn remaining");
        Check(p.SecretZone.Count == 0 && p.GraveyardZone.Any(c => c.Card.Id == "TSC_929" && c[GameTag.REVEALED] == 1),
            "the Secret is revealed and moved to the graveyard");
        Core2026Proof.End(g); // owner's next turn starts: the Dormant timer ticks
        Check(g.CurrentPlayer == p, "owner's next turn");
        Check(!copy.IsDormant && copy.Zone == p.BoardZone && copy.Health == 5 && copy.AttackDamage == 4,
            "the copy awakens at the start of the owner's next turn as a 4/5");

        // Upgraded token: two copies, both Dormant for 1 turn.
        var g2 = NewGame(CardClass.HUNTER);
        var q = g2.Player1;
        var yeti2 = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(g2, q, "TSC_929t");
        Check(q.SecretZone.Count == 1 && q.SecretZone.Single().Card.Id == "TSC_929t", "Improved Emergency Maneuvers is armed in the Secret zone");
        Core2026Proof.End(g2); // opponent's turn
        Core2026Proof.Kill(g2, yeti2);
        var copies2 = q.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(copies2.Length == 2 && copies2.All(m => m.IsDormant && m.AttackDamage == 4 && m.Health == 5 && DormantRules.TurnsRemaining(m) == 1),
            "Improved Emergency Maneuvers summons two Dormant 4/5 copies when the friendly minion dies");
        Check(q.SecretZone.Count == 0 && q.GraveyardZone.Any(c => c.Card.Id == "TSC_929t" && c[GameTag.REVEALED] == 1), "the upgraded Secret is revealed and consumed");
        Core2026Proof.End(g2); // owner's next turn
        Check(g2.CurrentPlayer == q && copies2.All(m => !m.IsDormant && m.Zone == q.BoardZone), "both copies awaken at the start of the owner's next turn");
    }

    // [TSC_657] Dozing Kelpkeeper — Rush. Starts Dormant. After you've cast 5 Mana worth of spells, awaken.
    private static void DozingKelpkeeper()
    {
        CheckIdentity("TSC_657", 1, 4, 4);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, "TSC_657");
        var kelp = p.BoardZone.Single(m => m.Card.Id == "TSC_657");
        Check(kelp.IsDormant && kelp[GameTag.DORMANT] == 1 && kelp[GameTag.UNTOUCHABLE] == 1 && kelp.AttackDamage == 4 && kelp.Health == 4 && kelp.IsRush,
            "Dozing Kelpkeeper enters as a dormant 4/4 Rush Naga");
        Check(DormantRules.HasState(kelp) && DormantRules.TurnsRemaining(kelp) == 0, "its Dormancy is a condition-timed state (TSC_657e helper active)");
        Core2026Proof.Play(g, p, "CS2_024", o.Hero); // 2 Mana of spells after Dormancy began
        Core2026Proof.Play(g, p, "CS2_024", o.Hero); // 4 Mana total
        Check(kelp.IsDormant, "after 4 Mana worth of spells the Kelpkeeper is still Dormant");
        Core2026Proof.Play(g, p, "CS2_024", o.Hero); // 6 Mana total >= 5
        Check(!kelp.IsDormant && kelp[GameTag.DORMANT] == 0 && kelp.Zone == p.BoardZone && kelp.AttackDamage == 4 && kelp.Health == 4,
            "after the 5-Mana threshold is crossed (6 Mana) the Kelpkeeper awakens as a 4/4");

        // Spells cast before the Kelpkeeper entered play must not count towards the 5 Mana.
        var g2 = NewGame(CardClass.DRUID);
        var q = g2.Player1;
        var enemy = q.Opponent;
        Core2026Proof.Play(g2, q, "CS2_029", enemy.Hero); // Fireball: 4 Mana BEFORE the Kelpkeeper enters play
        Core2026Proof.Play(g2, q, "TSC_657");
        var kelp2 = q.BoardZone.Single(m => m.Card.Id == "TSC_657");
        Check(kelp2.IsDormant, "Kelpkeeper enters Dormant even though 4 Mana of spells were cast earlier");
        Core2026Proof.Play(g2, q, "CS2_024", enemy.Hero); // 2 Mana after entry
        Check(kelp2.IsDormant, "a 2-Mana spell after entry does not count the earlier Fireball: still Dormant");
        Core2026Proof.Play(g2, q, "CS2_024", enemy.Hero); // 4 Mana after entry
        Check(kelp2.IsDormant, "4 Mana of spells after entry is still below the threshold");
        Core2026Proof.Play(g2, q, "CS2_024", enemy.Hero); // 6 Mana after entry
        Check(!kelp2.IsDormant, "the third Frostbolt brings the post-entry total to 6 Mana and awakens the Kelpkeeper");
    }

    // [TID_078] Shattershambler + TID_078e — Battlecry: Your next Deathrattle minion costs (1) less, but immediately dies when played.
    private static void Shattershambler()
    {
        CheckIdentity("TID_078", 1, 1, 3);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var bfA = (Minion)Core2026Proof.Add(p, "TSC_653"); // 1-Cost 1/3 Bottomfeeder, Deathrattle: add a +2/+2 Bottomfeeder to deck bottom
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182"); // 4-Cost 4/5 non-Deathrattle
        var bfB = (Minion)Core2026Proof.Add(p, "TSC_653");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TID_078");
        var sham = p.BoardZone.Single(m => m.Card.Id == "TID_078");
        Check(sham.AttackDamage == 1 && sham.Health == 3 && sham.IsRace(Race.ELEMENTAL), "Shattershambler enters as a 1/3 Elemental");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_078e") == true, "TID_078e In Shambles is attached to the controller");
        Check(bfA.Cost == 0 && bfB.Cost == 0 && yeti.Cost == 4, "Deathrattle minions in hand cost (1) less (Bottomfeeders 1 -> 0); the non-Deathrattle Yeti stays at 4");
        Core2026Proof.PlayEntity(g, p, yeti);
        Check(p.UsedMana == 4 && yeti.Zone == p.BoardZone && !yeti.IsDead, "the non-Deathrattle Yeti is played at full cost (4) and survives");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_078e") == true, "playing a non-Deathrattle minion does not consume In Shambles");
        Core2026Proof.PlayEntity(g, p, bfA);
        Check(p.UsedMana == 0, "the first Deathrattle minion costs (1) less: Bottomfeeder paid 0");
        Check(bfA.Zone == p.GraveyardZone && !p.BoardZone.Contains(bfA), "it immediately dies when played: Bottomfeeder went to the graveyard");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "TID_078e") != true, "In Shambles is consumed and removed");
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone[0].Card.Id == "TSC_653" && ((Minion)p.DeckZone[0]).AttackDamage == 3 && ((Minion)p.DeckZone[0]).Health == 5,
            "its Deathrattle still triggered: a buffed 3/5 Bottomfeeder was added to the bottom of the deck");
        Check(bfB.Cost == 1, "the remaining Deathrattle minion's Cost returns to 1 after In Shambles is removed");
        Core2026Proof.PlayEntity(g, p, bfB);
        Check(p.UsedMana == 1, "the next Deathrattle minion pays its full 1 Mana");
        Check(bfB.Zone == p.BoardZone && !bfB.IsDead && bfB.AttackDamage == 1 && bfB.Health == 3, "the later Deathrattle minion survives on the board as a 1/3: only the next one died");
        Check(p.BoardZone.Count == 3 && p.BoardZone.Any(m => m.Card.Id == "TSC_653"), "board holds Shattershambler, Yeti and the surviving Bottomfeeder");
    }

    // [TSC_020] Barbaric Sorceress — Battlecry: Swap the Cost of a random spell in each player's hand.
    private static void BarbaricSorceress()
    {
        CheckIdentity("TSC_020", 6, 3, 7);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var fireball = (Spell)Core2026Proof.Add(p, "CS2_029"); // 4-Cost spell in the player's hand
        var blizzard = (Spell)Core2026Proof.Add(o, "CS2_028"); // 6-Cost spell in the opponent's hand
        var yeti = (Minion)Core2026Proof.Add(p, "CS2_182"); // non-spell in player hand
        var ogre = (Minion)Core2026Proof.Add(o, "CS2_200"); // non-spell in opponent hand
        Check(fireball.Cost == 4 && blizzard.Cost == 6, "before the Battlecry: player Fireball costs 4, opponent Blizzard costs 6");
        Core2026Proof.Play(g, p, "TSC_020");
        var sorc = p.BoardZone.Single(m => m.Card.Id == "TSC_020");
        Check(sorc.AttackDamage == 3 && sorc.Health == 7 && sorc.HasTaunt && sorc.IsRace(Race.NAGA), "Barbaric Sorceress enters as a 3/7 Taunt Naga");
        Check(fireball.Cost == 6 && blizzard.Cost == 4, "the Costs of the two spells are swapped: Fireball 4 -> 6, Blizzard 6 -> 4");
        Check(fireball.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_020e2") == true && blizzard.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_020e2") == true,
            "both swapped spells carry TSC_020e2 Barbarous");
        Check(yeti.Cost == 4 && ogre.Cost == 6, "non-spell cards in both hands are untouched");
        Core2026Proof.PlayEntity(g, p, fireball, o.Hero);
        Check(p.UsedMana == 6 && o.Hero.Damage == 6, "the swapped Fireball is played for 6 Mana and deals 6 damage");

        // When one side holds no spell, nothing is swapped.
        var g2 = NewGame(CardClass.WARRIOR);
        var q = g2.Player1;
        var enemy = q.Opponent;
        var blizzard2 = (Spell)Core2026Proof.Add(enemy, "CS2_028");
        Core2026Proof.Add(q, "CS2_182"); // only a minion in the player's hand
        Core2026Proof.Play(g2, q, "TSC_020");
        Check(blizzard2.Cost == 6 && blizzard2.AppliedEnchantments == null, "when the player holds no spell, nothing is swapped and the opponent's Blizzard stays at 6");
    }

    // [TSC_069] Amalgam of the Deep — Battlecry: Choose a friendly minion. Discover a minion of the same minion type.
    private static void AmalgamOfTheDeep()
    {
        CheckIdentity("TSC_069", 2, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var murloc = Core2026Proof.Summon(p, "CS2_168"); // Murloc Raider: 2/1 Murloc
        Core2026Proof.Play(g, p, "TSC_069", murloc);
        var amalgam = p.BoardZone.Single(m => m.Card.Id == "TSC_069");
        Check(amalgam.AttackDamage == 2 && amalgam.Health == 3, "Amalgam of the Deep enters as a 2/3");
        var pending = g.GetPendingDecisions().Single(d => d.Kind != DecisionKind.Options);
        Check(pending.Options.Count == 3, "choosing a friendly Murloc leads to a Discover choice of three minions");
        var offers = pending.Options.Select(o => g.IdEntityDic[o.OptionId]).ToArray();
        Check(offers.All(e => e.Card.Type == CardType.MINION && e.Card.Implemented && e.Card.IsRace(Race.MURLOC)),
            "all three offers are implemented Murlocs matching the chosen minion's type: " + string.Join(",", offers.Select(e => e.Card.Id)));
        Check(g.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pending.Options[0].OptionId }), out _), "Discover choice accepted");
        Check(p.HandZone.Count == 1, "the chosen Murloc is added to the hand");
        var chosen = p.HandZone.Single();
        Check(chosen.Card.Type == CardType.MINION && chosen.Card.Implemented && chosen.Card.IsRace(Race.MURLOC), "the chosen card is an implemented Murloc: " + chosen.Card.Id);

        // A friendly minion with no minion type offers no Discover.
        var g2 = NewGame(CardClass.MAGE);
        var q = g2.Player1;
        var yeti = Core2026Proof.Summon(q, "CS2_182"); // Yeti has no minion type
        Core2026Proof.Play(g2, q, "TSC_069", yeti);
        var pend2 = g2.GetPendingDecisions().ToArray();
        Check(!pend2.Any(d => d.Kind != DecisionKind.Options) && q.HandZone.Count == 0 && q.BoardZone.Count(m => m.Card.Id == "TSC_069") == 1,
            "choosing a friendly minion with no minion type opens no Discover and adds nothing to hand");
    }
}
