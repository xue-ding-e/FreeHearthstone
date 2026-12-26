using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// Runtime proofs for WildSpaceBatch: THE_GREAT_DARK_BEYOND (SPACE, set 1935) collectible cards that were still
/// missing executable scripts, together with the tokens and enchantments they create.
/// </summary>
internal static class SpaceBatchProof
{
    private const string ArnokiteCrystal = "GDB_100";
    private const string DimensionalCore = "GDB_101";
    private const string FelfireThrusters = "GDB_104";
    private const string ShattershardTurret = "GDB_105";
    private const string HeartOfTheLegion = "GDB_109";
    private const string FelfusedBattery = "GDB_110";
    private const string Biopod = "GDB_111";
    private const string SoulboundSpire = "GDB_112";
    private const string HostileInvader = "GDB_226";
    private const string LightfusedManasaber = "GDB_322";
    private const string OverzealousHealer = "GDB_454";
    private const string Lightspeed = "GDB_457";
    private const string DivineStar = "GDB_460";
    private const string TroubledMechanic = "GDB_463";
    private const string InterstellarWayfarer = "GDB_721";
    private const string CrimsonCommander = "GDB_722";
    private const string StarGrazer = "GDB_855";
    private const string StarscaleConstellar = "GDB_860";
    private const string CrystalWelder = "GDB_130";
    private const string CaptainsLog = "GDB_228";
    private const string SolarFlare = "GDB_305";
    private const string EredarBrute = "GDB_320";
    private const string SpacePirate = "GDB_333";
    private const string BarrelRoll = "GDB_465";
    private const string WarpDrive = "GDB_474";
    private const string LaserBarrage = "GDB_845";
    private const string PressurePoints = "GDB_881";
    private const string DistressSignal = "GDB_883";
    private const string Infiltrate = "GDB_902";
    private const string LibramOfFaith = "GDB_139";
    private const string Yrel = "GDB_141";
    private const string LunarTrailblazer = "GDB_863";
    private const string AstralVigilant = "GDB_461";
    private const string HologramOperator = "GDB_723";
    private const string Quasar = "GDB_467";
    private const string BanelingBarrage = "SC_001";
    private const string UltraliskCavern = "SC_019";
    private const string EvolutionChamber = "SC_021";
    private const string ChronoBoost = "SC_750";
    private const string Sentry = "SC_764";
    private const string StarlightWanderer = "GDB_720";
    private const string StrandedSpaceman = "GDB_861";
    private const string UnyieldingVindicator = "GDB_232";
    private const string ExpeditionSergeant = "GDB_229";
    private const string IngeniousArtificer = "GDB_135";
    private const string PlanetaryNavigator = "GDB_444";
    private const string Askara = "GDB_455";
    private const string BolideBehemoth = "GDB_434";
    private const string MoonstoneMauler = "GDB_435";
    private const string MeteorStorm = "GDB_445";
    private const string UltravioletBreaker = "GDB_901";
    private const string AsteroidToken = "GDB_430";
    private const string ArkwingPilot = "GDB_134";
    private const string EscapePod = "GDB_877";
    private const string MystifiedTocha = "GDB_440";
    private const string CrystallineGreatmace = "GDB_231";
    private const string InfernalStratagem = "GDB_122";
    private const string EredarSkulker = "GDB_870";
    private const string Suffocate = "GDB_476";
    private const string VoidRay = "SC_783";
    private const string ResonanceCoil = "SC_760";
    private const string Blink = "SC_761";
    private const string NydusWorm = "SC_015";
    private const string Hydralisk = "SC_008";
    private const string AlienEncounters = "GDB_237";
    private const string Supernova = "GDB_301";
    private const string UrzulRager = "GDB_330";
    private const string StalwartAvenger = "GDB_230";
    private const string Braingill = "GDB_878";
    private const string AbductionRay = "GDB_123";
    private const string RelentlessWrathguard = "GDB_132";
    private const string Blasteroid = "GDB_303";
    private const string BlazingAccretion = "GDB_302";
    private const string Infestor = "SC_002";
    private const string Lurker = "SC_009";
    private const string Roach = "SC_012";
    private const string Mothership = "SC_762";
    private const string GuidingFigure = "GDB_106";
    private const string Cosmonaut = "GDB_443";
    private const string Astrobiologist = "GDB_874";
    private const string SpontaneousCombustion = "GDB_456";
    private const string CosmicPhenomenon = "GDB_882";
    private const string SpineCrawler = "SC_023";
    private const string EightHands = "GDB_477";
    private const string GalacticCrusader = "GDB_862";
    private const string ScroungingShipwright = "GDB_876";
    private const string SpacerockCollector = "GDB_875";
    private const string MutatingLifeform = "GDB_321";
    private const string AceWayfinder = "GDB_450";
    private const string BadOmen = "GDB_124";
    private const string Consume = "SC_020";
    private const string Immortal = "SC_763";
    private const string Colossus = "SC_758";
    private const string DarkTemplar = "SC_752";
    private const string HighTemplar = "SC_765";
    private const string Mutalisk = "SC_022";
    private const string Carrier = "SC_756";
    private const string DeepSpaceCurator = "GDB_311";
    private const string Dirdra = "GDB_117";
    private const string EmergencyMeeting = "GDB_119";
    private const string VoroneiRecruiter = "GDB_471";
    private const string Headhunt = "GDB_473";
    private const string OrbitalHalo = "GDB_439";
    private const string OrbitalMoon = "GDB_475";
    private const string RedGiant = "GDB_341";
    private const string Viper = "SC_018";
    private const string Kure = "GDB_442";
    private const string OrbitalSatellite = "GDB_462";
    private const string DetailedNotes = "GDB_844";
    private const string Wakener = "GDB_468";
    private const string AssimilatingBlight = "GDB_478";
    private const string DwarfPlanet = "GDB_233";
    private const string ExtraterrestrialEgg = "GDB_840";
    private const string ExarchAkama = "GDB_235";
    private const string Jettison = "GDB_227";
    private const string Anchorite = "GDB_441";
    private const string Maladaar = "GDB_470";
    private const string BanelingToken = "SC_019t";
    private const string UltraliskToken = "SC_006";
    private const string ZealotToken = "SC_751t";

    private const string Yeti = "CS2_182";
    private const string Wisp = "CS2_231";
    private const string ArcaneExplosion = "CS2_025";
    private const string ArcaneIntellect = "CS2_023";
    private const string BlessingOfMight = "CS2_087";
    private const string KoboldGeomancer = "CS2_142";
    private const string FireElemental = "CS2_042";
    private const string WarGolem = "CS2_186";
    private const string FieryWarAxe = "CS2_106";
    private const string Moonfire = "CS2_008";
    private const string PerditionsBlade = "EX1_133";
    private const string JadeShuriken = "CFM_690";
    private const string DraeneiWanderer = "GDB_720";
    private const string DraeneiResearcher = "GDB_728";
    private const string LibramOfClarity = "GDB_137";
    private const string LibramOfDivinity = "GDB_138";

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("space batch: " + message);
    }

    private static string[] Deck(params string[] ids) => Enumerable.Repeat(ids[0], 30).ToArray();

    // Draw one specific card through the real draw pipeline so Casts When Drawn / Topdeck tasks resolve.
    private static void DrawFromDeck(Game game, Controller player, IPlayable card)
    {
        Check(card.Zone == player.DeckZone, "fixture: the chosen card is in the deck");
        var drawn = Generic.Draw(player, card);
        Check(drawn == card, "fixture: the chosen card was drawn");
    }

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null, bool enableCorpses = false)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = 37, StartPlayer = 1, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, EnableCorpses = enableCorpses,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = (playerDeck ?? Deck(Yeti)).Select(Cards.FromId).ToList(),
            Player2Deck = (opponentDeck ?? Deck(Yeti)).Select(Cards.FromId).ToList(),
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

    private static bool IsStarshipPiece(string id)
    {
        var card = Cards.FromId(id);
        return card[(GameTag)3568] == 1 && card[(GameTag)3684] == 1;
    }

    internal static void Run()
    {
        ArkoniteDefenseCrystal();
        DimensionalCoreCard();
        FelfireThrustersCard();
        ShattershardTurretCard();
        HeartOfTheLegionCard();
        FelfusedBatteryCard();
        BiopodCard();
        SoulboundSpireCard();
        HostileInvaderCard();
        LightfusedManasaberCard();
        OverzealousHealerCard();
        LightspeedCard();
        DivineStarCard();
        TroubledMechanicCard();
        InterstellarWayfarerCard();
        CrimsonCommanderCard();
        StarGrazerCard();
        StarscaleConstellarCard();
        CrystalWelderCard();
        CaptainsLogCard();
        SolarFlareCard();
        EredarBruteCard();
        SpacePirateCard();
        BarrelRollCard();
        WarpDriveCard();
        LaserBarrageCard();
        PressurePointsCard();
        DistressSignalCard();
        InfiltrateCard();
        LibramOfFaithCard();
        YrelCard();
        LunarTrailblazerCard();
        AstralVigilantCard();
        HologramOperatorCard();
        QuasarCard();
        BanelingBarrageCard();
        UltraliskCavernCard();
        EvolutionChamberCard();
        ChronoBoostCard();
        SentryCard();
        StarlightWandererCard();
        StrandedSpacemanCard();
        UnyieldingVindicatorCard();
        ExpeditionSergeantCard();
        IngeniousArtificerCard();
        PlanetaryNavigatorCard();
        AskaraCard();
        BolideBehemothCard();
        MoonstoneMaulerCard();
        MeteorStormCard();
        UltravioletBreakerCard();
        ArkwingPilotCard();
        EscapePodCard();
        MystifiedTochaCard();
        CrystallineGreatmaceCard();
        InfernalStratagemCard();
        EredarSkulkerCard();
        SuffocateCard();
        VoidRayCard();
        ResonanceCoilCard();
        BlinkCard();
        NydusWormCard();
        HydraliskCard();
        AlienEncountersCard();
        SupernovaCard();
        UrzulRagerCard();
        StalwartAvengerCard();
        BraingillCard();
        AbductionRayCard();
        RelentlessWrathguardCard();
        BlasteroidCard();
        BlazingAccretionCard();
        InfestorCard();
        LurkerCard();
        RoachCard();
        MothershipCard();
        GuidingFigureCard();
        CosmonautCard();
        AstrobiologistCard();
        SpontaneousCombustionCard();
        CosmicPhenomenonCard();
        SpineCrawlerCard();
        EightHandsCard();
        GalacticCrusaderCard();
        ScroungingShipwrightCard();
        SpacerockCollectorCard();
        MutatingLifeformCard();
        AceWayfinderCard();
        BadOmenCard();
        ConsumeCard();
        ImmortalCard();
        ColossusCard();
        DarkTemplarCard();
        HighTemplarCard();
        MutaliskCard();
        CarrierCard();
        DeepSpaceCuratorCard();
        DirdraCard();
        CrewmateAdjoiningCard();
        EmergencyMeetingCard();
        VoroneiRecruiterCard();
        HeadhuntCard();
        OrbitalHaloCard();
        OrbitalMoonCard();
        RedGiantCard();
        ViperCard();
        KureCard();
        OrbitalSatelliteCard();
        DetailedNotesCard();
        WakenerCard();
        AssimilatingBlightCard();
        DwarfPlanetCard();
        ExtraterrestrialEggCard();
        ExarchAkamaCard();
        JettisonCard();
        AnchoriteCard();
        MaladaarCard();
        Console.WriteLine("PASS space batch: 116 cards (" + string.Join(" ",
            ArnokiteCrystal, DimensionalCore, FelfireThrusters, ShattershardTurret, HeartOfTheLegion, FelfusedBattery,
            Biopod, SoulboundSpire, HostileInvader, LightfusedManasaber, OverzealousHealer, Lightspeed, DivineStar,
            TroubledMechanic, InterstellarWayfarer, CrimsonCommander, StarGrazer, StarscaleConstellar,
            CrystalWelder, CaptainsLog, SolarFlare, EredarBrute, SpacePirate, BarrelRoll, WarpDrive, LaserBarrage,
            PressurePoints, DistressSignal, Infiltrate, LibramOfFaith, Yrel, LunarTrailblazer, AstralVigilant,
            HologramOperator, Quasar, BanelingBarrage, UltraliskCavern, EvolutionChamber, ChronoBoost, Sentry,
            StarlightWanderer, StrandedSpaceman, UnyieldingVindicator, ExpeditionSergeant, IngeniousArtificer,
            PlanetaryNavigator, Askara, BolideBehemoth, MoonstoneMauler, MeteorStorm, UltravioletBreaker,
            ArkwingPilot, EscapePod, MystifiedTocha, CrystallineGreatmace, InfernalStratagem, EredarSkulker, Suffocate,
            VoidRay, ResonanceCoil, Blink, NydusWorm, Hydralisk, AlienEncounters, Supernova,
            UrzulRager, StalwartAvenger, Braingill, AbductionRay, RelentlessWrathguard, Blasteroid, BlazingAccretion,
            Infestor, Lurker, Roach, Mothership,
            GuidingFigure, Cosmonaut, Astrobiologist, SpontaneousCombustion, CosmicPhenomenon, SpineCrawler, EightHands,
            GalacticCrusader, ScroungingShipwright, SpacerockCollector, MutatingLifeform, AceWayfinder, BadOmen, Consume,
            Immortal, Colossus, DarkTemplar, HighTemplar, Mutalisk, Carrier, DeepSpaceCurator,
            Dirdra, EmergencyMeeting, VoroneiRecruiter, Headhunt, OrbitalHalo, OrbitalMoon, RedGiant,
            Viper, Kure, OrbitalSatellite, DetailedNotes, Wakener, AssimilatingBlight, DwarfPlanet,
            ExtraterrestrialEgg, ExarchAkama, Jettison, Anchorite, Maladaar) + ")");
    }

    // [GDB_100] 4-mana 3/4 Taunt: Deathrattle: Gain 4 Armor. Starship Piece.
    private static void ArkoniteDefenseCrystal()
    {
        CheckIdentity(ArnokiteCrystal, 4, 3, 4);
        var card = Cards.FromId(ArnokiteCrystal);
        Check(card.Taunt && card.Deathrattle && IsStarshipPiece(ArnokiteCrystal), "GDB_100 printed Taunt/Deathrattle/Starship Piece");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, ArnokiteCrystal);
        var body = p.BoardZone.Single(m => m.Card.Id == ArnokiteCrystal);
        Check(body.AttackDamage == 3 && body.Health == 4 && body[GameTag.TAUNT] == 1, "GDB_100 enters as a 3/4 Taunt");
        Check(p.Hero.Armor == 0 && p.Opponent.Hero.Armor == 0, "no Armor before the Deathrattle");
        Core2026Proof.Kill(g, body);
        Check(p.Hero.Armor == 4 && p.Opponent.Hero.Armor == 0, "GDB_100 Deathrattle grants 4 Armor to its controller only");
    }

    // [GDB_101] 2-mana 2/2 Divine Shield. Starship Piece.
    private static void DimensionalCoreCard()
    {
        CheckIdentity(DimensionalCore, 2, 2, 2);
        var card = Cards.FromId(DimensionalCore);
        Check(card.DivineShield && !card.Taunt && IsStarshipPiece(DimensionalCore), "GDB_101 printed Divine Shield/Starship Piece");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, DimensionalCore);
        var body = p.BoardZone.Single(m => m.Card.Id == DimensionalCore);
        Check(body.AttackDamage == 2 && body.Health == 2 && body.HasDivineShield, "GDB_101 enters as a 2/2 with Divine Shield");
        // A 1-damage Moonfire pops the shield and leaves the body untouched.
        Core2026Proof.Play(g, p, "CS2_008", body);
        Check(!body.HasDivineShield && body.Health == 2 && body.Zone == p.BoardZone, "Divine Shield absorbs the first hit");
    }

    // [GDB_104] 3-mana 2/4 Spellburst: Deal this minion's Attack damage to 2 random enemy minions. Starship Piece.
    private static void FelfireThrustersCard()
    {
        CheckIdentity(FelfireThrusters, 3, 2, 4);
        var card = Cards.FromId(FelfireThrusters);
        Check(card[GameTag.SPELLBURST] == 1 && IsStarshipPiece(FelfireThrusters), "GDB_104 printed Spellburst/Starship Piece");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        var e1 = Core2026Proof.Summon(o, Yeti);
        var e2 = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, FelfireThrusters);
        var body = p.BoardZone.Single(m => m.Card.Id == FelfireThrusters);
        Check(body.AttackDamage == 2 && body.Health == 4 && body[GameTag.SPELLBURST] == 1, "GDB_104 enters as a 2/4 with Spellburst");
        Check(e1.Health == 5 && e2.Health == 5, "GDB_104 does not damage before a spell is cast");
        // Arcane Intellect is a spell with no board impact, so all damage comes from the Spellburst.
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(body[GameTag.SPELLBURST] == 0, "GDB_104 Spellburst is spent after the first spell");
        Check(e1.Health == 3 && e2.Health == 3, "two random enemy minions each take the 2 Attack damage");
        Check(body.Health == 4 && p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "GDB_104 does not hit heroes or itself");
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(e1.Health == 3 && e2.Health == 3, "a later spell does not trigger the spent Spellburst again");

        // "this minion's Attack damage" is read at resolution: a +3 Attack Blessing makes the Spellburst deal 5.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var t1 = Core2026Proof.Summon(o2, Yeti);
        var t2 = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, FelfireThrusters);
        var buffed = p2.BoardZone.Single(m => m.Card.Id == FelfireThrusters);
        Core2026Proof.Play(g2, p2, BlessingOfMight, buffed);
        Check(buffed.AttackDamage == 5 && buffed[GameTag.SPELLBURST] == 0, "Blessing resolves before Spellburst and spends it");
        Check(t1.Zone == o2.GraveyardZone && t2.Zone == o2.GraveyardZone, "the Spellburst deals the buffed 5 Attack to both 5-Health minions");

        // A single enemy minion is the only target; with no enemy minion the Spellburst deals nothing.
        var g3 = NewGame(CardClass.WARLOCK);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        var solo = Core2026Proof.Summon(o3, Yeti);
        Core2026Proof.Play(g3, p3, FelfireThrusters);
        Core2026Proof.Add(p3, ArcaneIntellect);
        Core2026Proof.Play(g3, p3, ArcaneIntellect);
        Check(solo.Health == 3, "a lone enemy minion takes the 2 Attack damage once");
        var g4 = NewGame(CardClass.WARLOCK);
        var p4 = g4.Player1;
        Core2026Proof.Play(g4, p4, FelfireThrusters);
        Core2026Proof.Add(p4, ArcaneIntellect);
        Core2026Proof.Play(g4, p4, ArcaneIntellect);
        Check(p4.BoardZone.Single(m => m.Card.Id == FelfireThrusters)[GameTag.SPELLBURST] == 0 && p4.Opponent.Hero.Damage == 0,
            "with no enemy minions the Spellburst is still spent and deals nothing");
    }

    // [GDB_105] 3-mana 2/4 Rush, Windfury. Starship Piece.
    private static void ShattershardTurretCard()
    {
        CheckIdentity(ShattershardTurret, 3, 2, 4);
        var card = Cards.FromId(ShattershardTurret);
        Check(card.Rush && card[GameTag.WINDFURY] == 1 && IsStarshipPiece(ShattershardTurret),
            "GDB_105 printed Rush/Windfury/Starship Piece");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var e1 = Core2026Proof.Summon(o, Wisp);
        var e2 = Core2026Proof.Summon(o, Wisp);
        Core2026Proof.Play(g, p, ShattershardTurret);
        var body = p.BoardZone.Single(m => m.Card.Id == ShattershardTurret);
        Check(body.AttackDamage == 2 && body.Health == 4 && body.IsRush && body[GameTag.WINDFURY] == 1, "GDB_105 is a 2/4 Rush Windfury");
        bool HasAttackOption(Minion source, ICharacter target) => p.Options().Any(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == source.Id && t.Target?.Id == target.Id);
        Check(HasAttackOption(body, e1), "Rush allows GDB_105 to attack an enemy minion on the turn it enters");
        Core2026Proof.Attack(g, body, e1);
        Check(e1.Zone == o.GraveyardZone && body.Health == 3, "the first attack kills the 1/1 and GDB_105 takes 1");
        Check(HasAttackOption(body, e2), "Windfury offers a second attack with GDB_105");
        Core2026Proof.Attack(g, body, e2);
        Check(e2.Zone == o.GraveyardZone && body.Health == 2 && body.Zone == p.BoardZone, "the second Windfury attack resolves and GDB_105 survives");
    }

    // [GDB_109] 2-mana 3/2 Lifesteal. Starship Piece.
    private static void HeartOfTheLegionCard()
    {
        CheckIdentity(HeartOfTheLegion, 2, 3, 2);
        var card = Cards.FromId(HeartOfTheLegion);
        Check(card[GameTag.LIFESTEAL] == 1 && IsStarshipPiece(HeartOfTheLegion), "GDB_109 printed Lifesteal/Starship Piece");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        p.Hero.Damage = 4;
        Check(p.Hero.Health == 26 && p.Hero.Damage == 4, "fixture: the enemy Yeti damaged our hero for 4");
        Core2026Proof.Play(g, p, HeartOfTheLegion);
        var body = p.BoardZone.Single(m => m.Card.Id == HeartOfTheLegion);
        Check(body.AttackDamage == 3 && body.Health == 2 && body[GameTag.LIFESTEAL] == 1, "GDB_109 is a 3/2 with Lifesteal");
        Core2026Proof.Attack(g, body, o.Hero);
        Check(o.Hero.Damage == 3, "GDB_109 deals its 3 Attack to the enemy hero");
        Check(p.Hero.Health == 29 && p.Hero.Damage == 1, "Lifesteal restores 3 Health to its controller");
    }

    // [GDB_110] 2-mana 2/3: After this attacks, give your other minions +1 Attack. Starship Piece.
    private static void FelfusedBatteryCard()
    {
        CheckIdentity(FelfusedBattery, 2, 2, 3);
        var card = Cards.FromId(FelfusedBattery);
        Check(card[GameTag.TRIGGER_VISUAL] == 1 && IsStarshipPiece(FelfusedBattery), "GDB_110 printed attack trigger/Starship Piece");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var enemy = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, FelfusedBattery);
        var battery = p.BoardZone.Single(m => m.Card.Id == FelfusedBattery);
        var ally1 = Core2026Proof.Summon(p, Yeti);
        var ally2 = Core2026Proof.Summon(p, Yeti);
        Check(battery.AttackDamage == 2 && ally1.AttackDamage == 4 && ally2.AttackDamage == 4, "hand/board setup");
        Check(ally1.AppliedEnchantments == null || !ally1.AppliedEnchantments.Any(e => e.Card.Id == "GDB_110e2"), "no buff before attacking");
        Core2026Proof.Attack(g, battery, o.Hero);
        Check(battery.AttackDamage == 2 && ally1.AttackDamage == 5 && ally2.AttackDamage == 5, "after attacking, only the other friendly minions gain +1 Attack");
        Check(ally1.AppliedEnchantments.Any(e => e.Card.Id == "GDB_110e2") && ally2.AppliedEnchantments.Any(e => e.Card.Id == "GDB_110e2"),
            "buff uses the printed GDB_110e2 Felfused enchantment");
        // Another friendly minion attacking must not re-trigger Felfused Battery.
        Core2026Proof.Attack(g, ally1, enemy);
        Check(battery.AttackDamage == 2 && ally1.AttackDamage == 5 && ally2.AttackDamage == 5, "other minions attacking does not trigger GDB_110");
        Check(enemy.Health == 1 || enemy.Zone == o.GraveyardZone, "fixture: the buffed Yeti hit the enemy Yeti for 5");
    }

    // [GDB_111] 2-mana 2/2: Deathrattle: Deal damage equal to this minion's Attack to a random enemy. Starship Piece.
    private static void BiopodCard()
    {
        CheckIdentity(Biopod, 2, 2, 2);
        var card = Cards.FromId(Biopod);
        Check(card.Deathrattle && IsStarshipPiece(Biopod), "GDB_111 printed Deathrattle/Starship Piece");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, Biopod);
        var body = p.BoardZone.Single(m => m.Card.Id == Biopod);
        Check(body.AttackDamage == 2 && body.Health == 2, "GDB_111 is a 2/2");
        Check(o.Hero.Damage == 0, "no damage while GDB_111 is alive");
        Core2026Proof.Kill(g, body);
        Check(o.Hero.Damage == 2 && p.Hero.Damage == 0, "with no enemy minions the 2 Attack goes to the enemy hero");

        // With an enemy minion present the 2 Attack goes to exactly one random enemy; +3 Attack makes it 5.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var enemy = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, Biopod);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == Biopod);
        Core2026Proof.Play(g2, p2, BlessingOfMight, body2);
        Check(body2.AttackDamage == 5 && o2.Hero.Damage == 0 && enemy.Health == 5, "fixture: GDB_111 has 5 Attack before dying");
        Core2026Proof.Kill(g2, body2);
        bool hitHero = o2.Hero.Damage == 5 && enemy.Health == 5 && enemy.Zone == o2.BoardZone;
        bool hitMinion = o2.Hero.Damage == 0 && enemy.Zone != o2.BoardZone;
        Check(hitHero || hitMinion, "GDB_111 deals its Attack as one hit to a single random enemy (hero or minion)");
    }

    // [GDB_112] 3-mana 2/2: Deathrattle: Summon a minion with Cost equal to this minion's Attack (up to 10). Starship Piece.
    private static void SoulboundSpireCard()
    {
        CheckIdentity(SoulboundSpire, 3, 2, 2);
        var card = Cards.FromId(SoulboundSpire);
        Check(card.Deathrattle && IsStarshipPiece(SoulboundSpire), "GDB_112 printed Deathrattle/Starship Piece");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, SoulboundSpire);
        var spire = p.BoardZone.Single(m => m.Card.Id == SoulboundSpire);
        Check(spire.AttackDamage == 2 && spire.Health == 2 && p.BoardZone.Count == 1, "GDB_112 is a 2/2");
        Core2026Proof.Kill(g, spire);
        // Starship batch: a dead Starship Piece now leaves a waiting Permanent Starship in the slot it freed. The
        // Permanent is Untouchable (not an Interactable minion), so the board holds the summoned minion + the Permanent.
        var waiting = p.BoardZone.Slots.OfType<Minion>().SingleOrDefault(m => StarshipRules.IsPermanent(m));
        Check(waiting != null && waiting.Card.Id == "GDB_100t4" && p.BoardZone.Count == 2 && p.BoardZone.Interactable.Length == 1,
            "GDB_112 Deathrattle summons one minion; the dead piece also leaves the Death Knight waiting Starship Permanent");
        Check(waiting.AttackDamage == 2 && waiting.BaseHealth == 2 && StarshipRules.Pieces(waiting).Select(c => c.Id).SequenceEqual(new[] { SoulboundSpire }),
            "the waiting Starship records GDB_112's original 2/2 stats");
        var summoned = p.BoardZone.Interactable[0];
        Check(summoned.Card.Type == CardType.MINION && summoned.Card.Cost == 2 && summoned.Card.Id != SoulboundSpire,
            "2 Attack summons a different 2-Cost minion");

        // Three Blessings make Attack 11; the summon is clamped to the 10-Cost pool.
        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, SoulboundSpire);
        var spire2 = p2.BoardZone.Single(m => m.Card.Id == SoulboundSpire);
        Core2026Proof.Play(g2, p2, BlessingOfMight, spire2);
        Core2026Proof.Play(g2, p2, BlessingOfMight, spire2);
        Core2026Proof.Play(g2, p2, BlessingOfMight, spire2);
        Check(spire2.AttackDamage == 11, "fixture: GDB_112 was buffed to 11 Attack");
        Core2026Proof.Kill(g2, spire2);
        Check(p2.BoardZone.Interactable.Length == 1 && p2.BoardZone.Interactable[0].Card.Cost == 10,
            "Attack above 10 summons a 10-Cost minion (up to 10)");
        var waiting2 = p2.BoardZone.Slots.OfType<Minion>().SingleOrDefault(m => StarshipRules.IsPermanent(m));
        Check(waiting2 != null && waiting2.AttackDamage == 2 && waiting2.BaseHealth == 2,
            "the buffed 11-Attack GDB_112 still contributes only its original 2/2 stats to the waiting Starship");
    }

    // [GDB_226] 5-mana 3/5: Battlecry, Spellburst, and Deathrattle: Deal 2 damage to all other minions.
    private static void HostileInvaderCard()
    {
        CheckIdentity(HostileInvader, 5, 3, 5);
        var card = Cards.FromId(HostileInvader);
        Check(card[GameTag.BATTLECRY] == 1 && card.Deathrattle && card[GameTag.SPELLBURST] == 1, "GDB_226 printed Battlecry/Spellburst/Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var ally = Core2026Proof.Summon(p, Yeti);
        var enemy = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, HostileInvader);
        var body = p.BoardZone.Single(m => m.Card.Id == HostileInvader);
        Check(body.AttackDamage == 3 && body.Health == 5 && body[GameTag.SPELLBURST] == 1, "GDB_226 is a 3/5 with Spellburst");
        Check(ally.Health == 3 && enemy.Health == 3 && body.Health == 5, "Battlecry deals 2 to all other minions only");
        // Arcane Intellect has no board impact; the Spellburst then deals 2 to all other minions.
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(body[GameTag.SPELLBURST] == 0, "GDB_226 Spellburst is spent");
        Check(ally.Health == 1 && enemy.Health == 1 && body.Health == 5, "Spellburst deals 2 to all other minions only");
        var enemy2 = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Kill(g, body);
        Check(p.BoardZone.Count == 0 && o.BoardZone.Count == 1 && o.BoardZone[0] == enemy2 && enemy2.Health == 3,
            "Deathrattle deals 2 to all other minions only (both damaged minions die)");
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(enemy2.Health == 3, "a later spell does not re-trigger the spent Spellburst");
    }

    // [GDB_322] 6-mana 6/6 Rush: Spellburst: Gain Divine Shield.
    private static void LightfusedManasaberCard()
    {
        CheckIdentity(LightfusedManasaber, 6, 6, 6);
        var card = Cards.FromId(LightfusedManasaber);
        Check(card.Rush && card[GameTag.SPELLBURST] == 1, "GDB_322 printed Rush/Spellburst");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, LightfusedManasaber);
        var body = p.BoardZone.Single(m => m.Card.Id == LightfusedManasaber);
        Check(body.AttackDamage == 6 && body.Health == 6 && body.IsRush && !body.HasDivineShield && body[GameTag.SPELLBURST] == 1,
            "GDB_322 enters as a 6/6 Rush without Divine Shield");
        // Playing a minion is not casting a spell.
        Core2026Proof.Play(g, p, Wisp);
        Check(!body.HasDivineShield && body[GameTag.SPELLBURST] == 1, "playing a minion does not trigger Spellburst");
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(body.HasDivineShield && body[GameTag.SPELLBURST] == 0, "the first spell grants Divine Shield and spends Spellburst");
        Core2026Proof.Add(p, ArcaneIntellect);
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(body.HasDivineShield && body[GameTag.SPELLBURST] == 0, "a second spell leaves the spent keyword unchanged");

        // An opponent's spell does not trigger the friendly Spellburst.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, LightfusedManasaber);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == LightfusedManasaber);
        Core2026Proof.End(g2);
        Core2026Proof.Add(o2, ArcaneIntellect);
        Core2026Proof.Play(g2, o2, ArcaneIntellect);
        Check(!body2.HasDivineShield && body2[GameTag.SPELLBURST] == 1, "an enemy spell does not trigger GDB_322's Spellburst");
    }

    // [GDB_454] 1-mana 3/3: Deathrattle: Restore 6 Health to the enemy hero. Spellburst: Silence this minion.
    private static void OverzealousHealerCard()
    {
        CheckIdentity(OverzealousHealer, 1, 3, 3);
        var card = Cards.FromId(OverzealousHealer);
        Check(card.Deathrattle && card[GameTag.SPELLBURST] == 1, "GDB_454 printed Deathrattle/Spellburst");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        var a1 = Core2026Proof.Summon(p, Yeti);
        var a2 = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Attack(g, a1, o.Hero);
        Core2026Proof.Attack(g, a2, o.Hero);
        Check(o.Hero.Health == 22 && p.Hero.Health == 30, "fixture: the enemy hero took 8 damage");
        Core2026Proof.Play(g, p, OverzealousHealer);
        var healer = p.BoardZone.Single(m => m.Card.Id == OverzealousHealer);
        Check(healer.AttackDamage == 3 && healer.Health == 3 && healer[GameTag.DEATHRATTLE] == 1 && healer[GameTag.SPELLBURST] == 1,
            "GDB_454 is a 3/3 with Deathrattle and Spellburst");
        Check(o.Hero.Health == 22 && p.Hero.Health == 30, "no healing while GDB_454 is alive");
        Core2026Proof.Kill(g, healer);
        Check(o.Hero.Health == 28 && o.Hero.Damage == 2, "Deathrattle restores exactly 6 Health to the enemy hero");
        Check(p.Hero.Health == 30, "the controller's hero is not healed");

        // Spellburst silences this minion, removing its Deathrattle before it dies.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var attacker = Core2026Proof.Summon(p2, Yeti);
        Core2026Proof.Attack(g2, attacker, o2.Hero);
        Check(o2.Hero.Health == 26, "fixture: the enemy hero took 4 damage");
        Core2026Proof.Play(g2, p2, OverzealousHealer);
        var healer2 = p2.BoardZone.Single(m => m.Card.Id == OverzealousHealer);
        Core2026Proof.Add(p2, ArcaneExplosion);
        Core2026Proof.Play(g2, p2, ArcaneExplosion);
        Check(healer2.IsSilenced && healer2[GameTag.SPELLBURST] == 0, "the first spell silences GDB_454 and spends Spellburst");
        Core2026Proof.Kill(g2, healer2);
        Check(o2.Hero.Health == 26 && o2.Hero.Damage == 4, "a silenced GDB_454 no longer restores Health to the enemy hero on death");
    }

    // [GDB_457] 2-mana Echo Holy spell: Give a minion +1/+2 and Rush.
    private static void LightspeedCard()
    {
        CheckIdentity(Lightspeed, 2, 0, 0, CardType.SPELL);
        var card = Cards.FromId(Lightspeed);
        Check(card[GameTag.ECHO] == 1 && card[GameTag.SPELL_SCHOOL] == 5 && card.PlayRequirements.Count == 2,
            "GDB_457 printed Echo Holy spell with a minion target requirement");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, Yeti);
        var yeti = p.BoardZone.Single(m => m.Card.Id == Yeti);
        var enemy = Core2026Proof.Summon(o, Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && !yeti.IsRush && yeti[GameTag.RUSH] == 0, "fixture: Yeti has no Rush");
        bool HasAttackOption(Minion source, ICharacter target) => p.Options().Any(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == source.Id && t.Target?.Id == target.Id);
        Check(!HasAttackOption(yeti, enemy), "a Yeti played this turn cannot attack before Lightspeed");
        var light = Core2026Proof.Add(p, Lightspeed);
        Core2026Proof.PlayEntity(g, p, light, yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 7 && yeti[GameTag.RUSH] == 1 && yeti.IsRush,
            "Lightspeed gives +1/+2 and Rush");
        Check(yeti.AppliedEnchantments.Any(e => e.Card.Id == "GDB_457e1"), "Lightspeed uses the printed GDB_457e1 Speed of Light enchantment");
        Check(HasAttackOption(yeti, enemy), "Rush lets the buffed Yeti attack an enemy minion this turn");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Lightspeed, "Echo adds a repeatable copy to the hand");
        Core2026Proof.Attack(g, yeti, enemy);
        Check(enemy.Zone == o.GraveyardZone && yeti.Health == 3 && yeti.AttackDamage == 5, "the Rush attack deals 5 and takes 4");
        var echo = p.HandZone.Single(c => c.Card.Id == Lightspeed);
        Core2026Proof.PlayEntity(g, p, echo, yeti);
        Check(yeti.AttackDamage == 6 && yeti.Health == 5, "the Echo copy can be cast again for another +1/+2");
        Core2026Proof.End(g);
        Check(p.HandZone.All(c => c.Card.Id != Lightspeed), "the Echo copy is discarded at the end of the turn");
        Check(yeti.AttackDamage == 6 && yeti.Health == 5 && yeti[GameTag.RUSH] == 1, "the stats and Rush from Lightspeed are permanent");
    }

    // [GDB_460] 2-mana Holy spell: Deal $3 damage to a minion. Give a random minion in your hand +3 Health.
    private static void DivineStarCard()
    {
        CheckIdentity(DivineStar, 2, 0, 0, CardType.SPELL);
        var card = Cards.FromId(DivineStar);
        Check(card[GameTag.SPELL_SCHOOL] == 5 && card.PlayRequirements.Count == 2, "GDB_460 printed Holy spell with a minion target requirement");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        var target = Core2026Proof.Summon(o, Yeti);
        var handYeti = (Minion)Core2026Proof.Add(p, Yeti);
        var handSpell = Core2026Proof.Add(p, ArcaneIntellect);
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 5, "fixture: a Yeti in hand");
        Core2026Proof.Play(g, p, DivineStar, target);
        Check(target.Health == 2 && target.AttackDamage == 4 && target.Zone == o.BoardZone, "GDB_460 deals 3 damage to the target minion only");
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 8, "the random minion in hand gains +3 Health");
        Check(handYeti.AppliedEnchantments.Any(e => e.Card.Id == "GDB_460e2"), "the hand buff uses the printed GDB_460e2 Moral Compass enchantment");
        Check(p.HandZone.Contains(handSpell) && p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "spells in hand and heroes are untouched");

        // Spell Damage scales the $3 damage; an empty hand simply skips the hand buff.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, KoboldGeomancer);
        var target2 = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, DivineStar, target2);
        Check(target2.Health == 1, "Spell Damage +1 turns GDB_460's $3 into 4 damage");
        Check(p2.HandZone.Count == 0 && p2.Opponent.HandZone.Count == 0, "no hand minion to buff, no card created");
    }

    // [GDB_463] 2-mana 2/1 Divine Shield: Spellburst: Draw a Draenei.
    private static void TroubledMechanicCard()
    {
        CheckIdentity(TroubledMechanic, 2, 2, 1);
        var card = Cards.FromId(TroubledMechanic);
        Check(card.DivineShield && card[GameTag.SPELLBURST] == 1 && card.IsRace(Race.DRAENEI), "GDB_463 printed Divine Shield/Spellburst Draenei");
        var deckWithOneDraenei = Enumerable.Repeat(Yeti, 29).Concat(new[] { DraeneiWanderer }).ToArray();
        var g = NewGame(CardClass.WARRIOR, playerDeck: deckWithOneDraenei);
        var p = g.Player1;
        int initialDeck = p.DeckZone.Count;
        Check(initialDeck > 20 && p.DeckZone.Count(c => c.Card.Id == DraeneiWanderer) == 1, "fixture: the deck holds one Draenei");
        Core2026Proof.Play(g, p, TroubledMechanic);
        var body = p.BoardZone.Single(m => m.Card.Id == TroubledMechanic);
        Check(body.AttackDamage == 2 && body.Health == 1 && body.HasDivineShield && body[GameTag.SPELLBURST] == 1,
            "GDB_463 enters as a 2/1 Divine Shield with Spellburst");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == initialDeck, "no draw before a spell");
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(body[GameTag.SPELLBURST] == 0, "the spell spends GDB_463's Spellburst");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == DraeneiWanderer && p.HandZone[0].Card.IsRace(Race.DRAENEI),
            "Spellburst draws the Draenei from the deck");
        Check(p.DeckZone.Count == initialDeck - 1 && p.DeckZone.All(c => c.Card.Id == Yeti), "non-Draenei cards remain in the deck");
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == initialDeck - 1, "a later spell does not draw again after Spellburst is spent");

        // No Draenei in the deck: nothing is drawn and there is no fatigue.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        int yetiOnlyDeck = p2.DeckZone.Count;
        Check(yetiOnlyDeck > 20 && p2.DeckZone.All(c => c.Card.Id == Yeti), "fixture: a Yeti-only deck");
        Core2026Proof.Play(g2, p2, TroubledMechanic);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == TroubledMechanic);
        Core2026Proof.Play(g2, p2, ArcaneExplosion);
        Check(body2[GameTag.SPELLBURST] == 0 && p2.HandZone.Count == 0 && p2.DeckZone.Count == yetiOnlyDeck && p2.Hero.Health == 30,
            "with no Draenei left in the deck the Spellburst draws nothing and does not fatigue");
    }

    // [GDB_721] 4-mana 4/2 Draenei with Divine Shield: Battlecry and Deathrattle: Reduce the Cost of your Librams by (1) this game.
    private static void InterstellarWayfarerCard()
    {
        CheckIdentity(InterstellarWayfarer, 4, 4, 2);
        var card = Cards.FromId(InterstellarWayfarer);
        Check(card.IsRace(Race.DRAENEI) && card.DivineShield && card.Deathrattle && card[GameTag.BATTLECRY] == 1,
            "GDB_721 printed Draenei Divine Shield Battlecry/Deathrattle");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var clarity = Core2026Proof.Add(p, LibramOfClarity);
        var divinity = Core2026Proof.Add(p, LibramOfDivinity);
        var other = Core2026Proof.Add(p, ArcaneIntellect);
        Check(clarity.Cost == 3 && divinity.Cost == 4 && other.Cost == 3, "Librams and a non-Libram spell start at printed cost");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        var body = p.BoardZone.Single(m => m.Card.Id == InterstellarWayfarer);
        Check(body.AttackDamage == 4 && body.Health == 2 && body.HasDivineShield && body.IsRace(Race.DRAENEI),
            "GDB_721 enters as a 4/2 Draenei with Divine Shield");
        Check(clarity.Cost == 2 && divinity.Cost == 3 && other.Cost == 3, "Battlecry reduces only Librams by (1) this game");
        Core2026Proof.Kill(g, body);
        Check(clarity.Cost == 1 && divinity.Cost == 2 && other.Cost == 3, "Deathrattle reduces Librams by (1) again and the discount persists");
        Core2026Proof.PlayEntity(g, p, clarity);
        Check(p.UsedMana == 1, "the discounted Libram of Clarity is paid at its reduced cost of (1)");
    }

    // [GDB_722] 3-mana 4/3 Draenei: Battlecry and Deathrattle: Give all Draenei in your hand +2/+1.
    private static void CrimsonCommanderCard()
    {
        CheckIdentity(CrimsonCommander, 3, 4, 3);
        var card = Cards.FromId(CrimsonCommander);
        Check(card.IsRace(Race.DRAENEI) && card.Deathrattle && card[GameTag.BATTLECRY] == 1, "GDB_722 printed Draenei Battlecry/Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var draeneiA = (Minion)Core2026Proof.Add(p, DraeneiWanderer);
        var draeneiB = (Minion)Core2026Proof.Add(p, DraeneiResearcher);
        var yeti = (Minion)Core2026Proof.Add(p, Yeti);
        var spell = Core2026Proof.Add(p, ArcaneIntellect);
        Check(draeneiA.AttackDamage == 2 && draeneiA.Health == 1 && draeneiB.AttackDamage == 2 && draeneiB.Health == 2, "fixture: two Draenei in hand");
        Core2026Proof.Play(g, p, CrimsonCommander);
        var body = p.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(draeneiA.AttackDamage == 4 && draeneiA.Health == 2 && draeneiB.AttackDamage == 4 && draeneiB.Health == 3,
            "Battlecry gives all Draenei in hand +2/+1");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && p.HandZone.Contains(spell), "non-Draenei cards in hand are untouched");
        Check(draeneiA.AppliedEnchantments.Any(e => e.Card.Id == "GDB_722e") && draeneiB.AppliedEnchantments.Any(e => e.Card.Id == "GDB_722e"),
            "buff uses the printed GDB_722e Red Shirt enchantment");
        Core2026Proof.Kill(g, body);
        Check(draeneiA.AttackDamage == 6 && draeneiA.Health == 3 && draeneiB.AttackDamage == 6 && draeneiB.Health == 4,
            "Deathrattle gives all Draenei in hand +2/+1 again");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Draenei cards stay untouched after the Deathrattle");
    }

    // [GDB_855] 8-mana 8/8 Elusive Taunt: Spellburst: Give your hero +8 Attack this turn and gain 8 Armor.
    private static void StarGrazerCard()
    {
        CheckIdentity(StarGrazer, 8, 8, 8);
        var card = Cards.FromId(StarGrazer);
        Check(card.Taunt && card[(GameTag)1211] == 1 && card[GameTag.SPELLBURST] == 1, "GDB_855 printed Elusive/Taunt/Spellburst");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, StarGrazer);
        var body = p.BoardZone.Single(m => m.Card.Id == StarGrazer);
        Check(body.AttackDamage == 8 && body.Health == 8 && body[GameTag.TAUNT] == 1 && body[GameTag.SPELLBURST] == 1,
            "GDB_855 enters as an 8/8 Taunt with Spellburst");
        Check(p.Hero.AttackDamage == 0 && p.Hero.Armor == 0, "no hero bonus before a spell");
        Core2026Proof.Add(p, ArcaneExplosion);
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(body[GameTag.SPELLBURST] == 0, "the spell spends GDB_855's Spellburst");
        Check(p.Hero.AttackDamage == 8 && p.Hero.Armor == 8, "Spellburst gives the controller's hero +8 Attack this turn and 8 Armor");
        Check(o.Hero.AttackDamage == 0 && o.Hero.Armor == 0 && p.Hero.Health == 30, "the opponent's hero is untouched");
        Core2026Proof.Add(p, ArcaneExplosion);
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(p.Hero.AttackDamage == 8 && p.Hero.Armor == 8, "a second spell does not trigger the spent Spellburst again");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && p.Hero.Armor == 8, "the +8 Attack expires at end of turn while the 8 Armor remains");
    }

    // [GDB_860] 5-mana 4/7: Spellburst: Double this minion's Attack.
    private static void StarscaleConstellarCard()
    {
        CheckIdentity(StarscaleConstellar, 5, 4, 7);
        var card = Cards.FromId(StarscaleConstellar);
        Check(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_860 printed Spellburst");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, StarscaleConstellar);
        var body = p.BoardZone.Single(m => m.Card.Id == StarscaleConstellar);
        Check(body.AttackDamage == 4 && body.Health == 7 && body[GameTag.SPELLBURST] == 1, "GDB_860 enters as a 4/7 with Spellburst");
        Core2026Proof.Add(p, ArcaneExplosion);
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(body.AttackDamage == 8 && body.Health == 7 && body[GameTag.SPELLBURST] == 0, "Spellburst doubles 4 Attack to 8 Attack");
        Check(body.AppliedEnchantments.Any(e => e.Card.Id == "GDB_860e"), "doubling uses the printed GDB_860e Starscales enchantment");
        Core2026Proof.Add(p, ArcaneExplosion);
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(body.AttackDamage == 8, "a second spell does not trigger the spent Spellburst again");

        // The doubling reads current Attack when the trigger resolves, after the triggering spell finishes.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, StarscaleConstellar);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == StarscaleConstellar);
        Core2026Proof.Play(g2, p2, BlessingOfMight, body2);
        Check(body2.AttackDamage == 14 && body2[GameTag.SPELLBURST] == 0,
            "a +3 Attack Blessing resolves first (7) and Spellburst then doubles the current 7 Attack to 14");
    }

    // [GDB_130] + GDB_130e: 2-mana 2/3 Taunt: Battlecry: If you're building a Starship, gain +2/+2.
    private static void CrystalWelderCard()
    {
        CheckIdentity(CrystalWelder, 2, 2, 3);
        var card = Cards.FromId(CrystalWelder);
        Check(card.Taunt && card[GameTag.BATTLECRY] == 1 && card[(GameTag)3568] == 0, "GDB_130 printed Taunt/Battlecry and no Starship Piece tag");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Play(g, p, CrystalWelder);
        var body = p.BoardZone.Single(m => m.Card.Id == CrystalWelder);
        Check(body.AttackDamage == 2 && body.Health == 3 && body[GameTag.TAUNT] == 1 && ally.AttackDamage == 4 && ally.Health == 5,
            "without a Starship Piece, Crystal Welder is a plain 2/3 Taunt and does not buff anything");

        // An enemy Starship Piece does not count as building your own Starship.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(o2, DimensionalCore);
        Core2026Proof.Play(g2, p2, CrystalWelder);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == CrystalWelder);
        Check(body2.AttackDamage == 2 && body2.Health == 3, "an enemy Starship Piece does not satisfy the Battlecry");

        // A friendly Starship Piece on the board satisfies "you're building a Starship".
        var g3 = NewGame(CardClass.WARRIOR);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        var piece = Core2026Proof.Summon(p3, DimensionalCore);
        var other = Core2026Proof.Summon(p3, Yeti);
        Core2026Proof.Play(g3, p3, CrystalWelder);
        var body3 = p3.BoardZone.Single(m => m.Card.Id == CrystalWelder);
        Check(body3.AttackDamage == 4 && body3.Health == 5, "with a friendly Starship Piece, Battlecry gains +2/+2");
        Check(body3.AppliedEnchantments.Any(e => e.Card.Id == "GDB_130e"), "the buff uses the printed GDB_130e Welding Complete enchantment");
        Check(piece.AttackDamage == 2 && piece.Health == 2 && other.AttackDamage == 4 && other.Health == 5 && o3.Hero.Damage == 0,
            "only Crystal Welder is buffed");
    }

    // [GDB_228] 4-mana Warrior spell: Draw 2 cards. Costs (1) less for each Draenei you control.
    private static void CaptainsLogCard()
    {
        CheckIdentity(CaptainsLog, 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Summon(o, DraeneiWanderer); // enemy Draenei never counts
        Core2026Proof.Summon(p, Yeti);             // friendly non-Draenei never counts
        var log = Core2026Proof.Add(p, CaptainsLog);
        Check(log.Cost == 4, "with no friendly Draenei, Captain's Log costs 4");
        Core2026Proof.Summon(p, DraeneiWanderer);
        Check(log.Cost == 3, "one friendly Draenei reduces the cost by 1");
        Core2026Proof.Summon(p, DraeneiResearcher);
        Check(log.Cost == 2, "two friendly Draenei reduce the cost by 2");
        Core2026Proof.Summon(p, DraeneiWanderer);
        Check(log.Cost == 1, "three friendly Draenei reduce the cost by 3");
        Core2026Proof.Summon(p, DraeneiWanderer);
        Check(log.Cost == 0, "four friendly Draenei cover the full printed cost");
        Core2026Proof.Summon(p, DraeneiResearcher);
        Check(log.Cost == 0, "a fifth Draenei cannot push the cost below 0");
        Core2026Proof.PlayEntity(g, p, log);
        Check(p.UsedMana == 0 && p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Yeti),
            "the zero-cost Captain's Log draws 2 cards");
        Check(p.DeckZone.Count == 24 && p.DeckZone.All(c => c.Card.Id == Yeti), "two cards left the deck");
    }

    // [GDB_305] 5-mana Mage Fire spell: Deal $2 damage to all enemies. Costs (1) less for each Elemental you control.
    private static void SolarFlareCard()
    {
        CheckIdentity(SolarFlare, 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId(SolarFlare)[GameTag.SPELL_SCHOOL] == 2, "GDB_305 printed Fire spell");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var o = p.Opponent;
        var enemyYeti = Core2026Proof.Summon(o, Yeti);
        var enemyWisp = Core2026Proof.Summon(o, Wisp);
        var enemyElemental = Core2026Proof.Summon(o, FireElemental);
        var ownYeti = Core2026Proof.Summon(p, Yeti);
        var flare = Core2026Proof.Add(p, SolarFlare);
        Check(flare.Cost == 5, "non-Elemental friendly minions and enemy Elementals do not reduce Solar Flare's cost");
        var ownElemental = Core2026Proof.Summon(p, FireElemental);
        Check(flare.Cost == 4, "one friendly Elemental reduces the cost by 1");
        Core2026Proof.Summon(p, FireElemental);
        Check(flare.Cost == 3, "two friendly Elementals reduce the cost by 2");
        Core2026Proof.PlayEntity(g, p, flare);
        Check(p.UsedMana == 3, "Solar Flare is paid at its reduced cost of 3");
        Check(o.Hero.Damage == 2 && enemyYeti.Health == 3 && enemyElemental.Health == 3 && enemyWisp.Zone == o.GraveyardZone,
            "Solar Flare deals 2 damage to the enemy hero and every enemy minion (the 1/1 dies)");
        Check(ownYeti.Health == 5 && ownElemental.Health == 5 && p.Hero.Damage == 0, "friendly characters are untouched");
    }

    // [GDB_320] 7-mana 5/6 Taunt, Lifesteal Demon: Costs (1) less for each enemy minion.
    private static void EredarBruteCard()
    {
        CheckIdentity(EredarBrute, 7, 5, 6);
        var card = Cards.FromId(EredarBrute);
        Check(card.Taunt && card[GameTag.LIFESTEAL] == 1 && card.IsRace(Race.DEMON), "GDB_320 printed Taunt/Lifesteal/Demon");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var brute = Core2026Proof.Add(p, EredarBrute);
        Check(brute.Cost == 7, "no enemy minions: Eredar Brute costs 7");
        Core2026Proof.Summon(o, Yeti);
        Check(brute.Cost == 6, "one enemy minion reduces the cost by 1");
        Core2026Proof.Summon(p, Yeti);
        Check(brute.Cost == 6, "friendly minions do not reduce Eredar Brute's cost");
        Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Summon(o, Yeti);
        Check(brute.Cost == 4, "three enemy minions reduce the cost by 3");
        Core2026Proof.PlayEntity(g, p, brute);
        Check(p.UsedMana == 4, "Eredar Brute is paid at its reduced cost of 4");
        var body = p.BoardZone.Single(m => m.Card.Id == EredarBrute);
        Check(body.AttackDamage == 5 && body.Health == 6 && body[GameTag.TAUNT] == 1 && body[GameTag.LIFESTEAL] == 1,
            "Eredar Brute enters as a 5/6 Taunt with Lifesteal");
        p.Hero.Damage = 9;
        Core2026Proof.Attack(g, body, o.Hero);
        Check(o.Hero.Damage == 5, "Eredar Brute attacks the enemy hero for 5");
        Check(p.Hero.Health == 26 && p.Hero.Damage == 4, "Lifesteal restores 5 Health to its controller");
    }

    // [GDB_333] 1-mana 2/1 Pirate: Deathrattle: Your next weapon costs (1) less.
    private static void SpacePirateCard()
    {
        CheckIdentity(SpacePirate, 1, 2, 1);
        var card = Cards.FromId(SpacePirate);
        Check(card.Deathrattle && card.IsRace(Race.PIRATE), "GDB_333 printed Pirate Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var axe = Core2026Proof.Add(p, FieryWarAxe);
        var spell = Core2026Proof.Add(p, ArcaneIntellect);
        Check(axe.Card.Type == CardType.WEAPON && axe.Cost == 3 && spell.Cost == 3, "fixture: a 3-Cost weapon and a 3-Cost spell in hand");
        Core2026Proof.Play(g, p, SpacePirate);
        var body = p.BoardZone.Single(m => m.Card.Id == SpacePirate);
        Check(body.AttackDamage == 2 && body.Health == 1, "GDB_333 is a 2/1");
        Check(axe.Cost == 3 && spell.Cost == 3, "no discount while Space Pirate is alive");
        Core2026Proof.Kill(g, body);
        Check(axe.Cost == 2, "Deathrattle reduces the next weapon's Cost by 1");
        Check(spell.Cost == 3, "non-weapon cards are not discounted");
        Core2026Proof.PlayEntity(g, p, spell);
        Check(p.UsedMana == 3 && axe.Cost == 2, "playing a spell costs full price and leaves the next-weapon discount pending");
        Core2026Proof.PlayEntity(g, p, axe);
        Check(p.UsedMana == 2 && p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == FieryWarAxe,
            "the weapon is equipped and paid at its reduced cost of 2");
        var axe2 = Core2026Proof.Add(p, FieryWarAxe);
        Check(axe2.Cost == 3, "the next-weapon discount is consumed by the weapon play");
    }

    // [GDB_465] 3-mana Rogue spell: Deal $5 damage to an undamaged character. Costs (1) if you're building a Starship.
    private static void BarrelRollCard()
    {
        CheckIdentity(BarrelRoll, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(BarrelRoll).Text.Contains("building a <b>Starship</b>"), "GDB_465 printed Starship-building condition");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var o = p.Opponent;
        var target = Core2026Proof.Summon(o, Yeti);
        var damaged = Core2026Proof.Summon(o, Yeti);
        var roll = Core2026Proof.Add(p, BarrelRoll);
        Check(roll.Cost == 3, "without a Starship Piece, Barrel Roll costs 3");
        Core2026Proof.Play(g, p, Moonfire, damaged);
        Check(damaged.Health == 4, "fixture: the second Yeti is damaged");
        bool HasPlayOption(ICharacter tgt) => p.Options().Any(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == roll.Id && t.Target?.Id == tgt.Id);
        Check(HasPlayOption(target) && HasPlayOption(o.Hero), "an undamaged enemy minion or hero is a legal target");
        Check(!HasPlayOption(damaged), "a damaged minion is not a legal target for Barrel Roll");
        Core2026Proof.PlayEntity(g, p, roll, target);
        Check(target.Zone == o.GraveyardZone && damaged.Health == 4 && o.Hero.Damage == 0 && p.UsedMana == 3,
            "Barrel Roll deals 5 damage to the undamaged Yeti, killing it and leaving the damaged Yeti alone");
        var roll2 = Core2026Proof.Add(p, BarrelRoll);
        Core2026Proof.PlayEntity(g, p, roll2, o.Hero);
        Check(o.Hero.Damage == 5 && p.UsedMana == 3, "an undamaged enemy hero is a legal character target and takes 5 damage");

        // Building a Starship makes Barrel Roll cost (1).
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, DimensionalCore);
        var yeti2 = Core2026Proof.Summon(o2, Yeti);
        var roll3 = Core2026Proof.Add(p2, BarrelRoll);
        Check(roll3.Cost == 1, "while building a Starship, Barrel Roll costs (1)");
        Core2026Proof.PlayEntity(g2, p2, roll3, yeti2);
        Check(p2.UsedMana == 1 && yeti2.Zone == o2.GraveyardZone, "the discounted Barrel Roll is paid at 1 and deals 5 damage");
    }

    // [GDB_474] 3-mana Demon Hunter Fel spell: Draw 2 cards. If you're building a Starship, they cost (2) less.
    private static void WarpDriveCard()
    {
        CheckIdentity(WarpDrive, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(WarpDrive)[GameTag.SPELL_SCHOOL] == 7, "GDB_474 printed Fel spell");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, WarpDrive);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Yeti && c.Cost == 4),
            "without a Starship Piece, Warp Drive draws 2 cards at their normal cost");
        Check(p.DeckZone.Count == deckBefore - 2 && p.UsedMana == 3, "two cards were drawn and Warp Drive was paid at 3");

        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        Core2026Proof.Summon(p2, DimensionalCore);
        int deck2 = p2.DeckZone.Count;
        Core2026Proof.Play(g2, p2, WarpDrive);
        Check(p2.HandZone.Count == 2 && p2.HandZone.All(c => c.Card.Id == Yeti && c.Cost == 2),
            "while building a Starship, the 2 drawn cards cost (2) less (4 -> 2)");
        Check(p2.DeckZone.Count == deck2 - 2 && p2.UsedMana == 3, "two cards were drawn for 3 Mana");
        var first = p2.HandZone[0];
        Core2026Proof.PlayEntity(g2, p2, first);
        Check(p2.UsedMana == 2 && p2.BoardZone.Any(m => m.Card.Id == Yeti), "the discounted card is paid at 2");
    }

    // [GDB_845] 2-mana Hunter spell: Deal $3 damage to a minion. If you're building a Starship, also damage its neighbors.
    private static void LaserBarrageCard()
    {
        CheckIdentity(LaserBarrage, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(LaserBarrage).Text.Contains("building a <b>Starship</b>"), "GDB_845 printed Starship-building condition");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var left = Core2026Proof.Summon(o, Yeti);
        var centre = Core2026Proof.Summon(o, Yeti);
        var right = Core2026Proof.Summon(o, Yeti);
        var far = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, LaserBarrage, centre);
        Check(centre.Health == 2 && left.Health == 5 && right.Health == 5 && far.Health == 5 && o.Hero.Damage == 0,
            "without a Starship Piece only the target minion takes 3 damage");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var myPiece = Core2026Proof.Summon(p2, DimensionalCore);
        var l2 = Core2026Proof.Summon(o2, Yeti);
        var c2 = Core2026Proof.Summon(o2, Yeti);
        var r2 = Core2026Proof.Summon(o2, Yeti);
        var f2 = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, LaserBarrage, c2);
        Check(c2.Health == 2 && l2.Health == 2 && r2.Health == 2, "while building a Starship, the target and both neighbors take 3");
        Check(f2.Health == 5 && o2.Hero.Damage == 0 && myPiece.Health == 2 && myPiece.HasDivineShield,
            "the non-neighbor enemy minion, enemy hero and our own Starship Piece are untouched");
    }

    // [GDB_881] 3-mana Rogue Shadow spell: Deal $3 damage to a minion. Reduce the Cost of Combo cards in your hand by (1).
    private static void PressurePointsCard()
    {
        CheckIdentity(PressurePoints, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(PressurePoints)[GameTag.SPELL_SCHOOL] == 6, "GDB_881 printed Shadow spell");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var o = p.Opponent;
        var target = Core2026Proof.Summon(o, Yeti);
        var comboWeapon = Core2026Proof.Add(p, PerditionsBlade);
        var comboSpell = Core2026Proof.Add(p, JadeShuriken);
        var normalSpell = Core2026Proof.Add(p, ArcaneIntellect);
        var normalMinion = Core2026Proof.Add(p, Yeti);
        Check(comboWeapon.Card[GameTag.COMBO] == 1 && comboSpell.Card[GameTag.COMBO] == 1, "fixture: Perdition's Blade and Jade Shuriken carry the Combo tag");
        Check(comboWeapon.Cost == 3 && comboSpell.Cost == 2 && normalSpell.Cost == 3 && normalMinion.Cost == 4,
            "fixture: Combo cards cost 3 and 2, non-Combo cards cost 3 and 4");
        Core2026Proof.Play(g, p, PressurePoints, target);
        Check(target.Health == 2 && target.AttackDamage == 4, "Pressure Points deals 3 damage to the target minion");
        Check(comboWeapon.Cost == 2 && comboSpell.Cost == 1, "each Combo card in hand costs (1) less");
        Check(normalSpell.Cost == 3 && normalMinion.Cost == 4, "non-Combo cards in hand are untouched");
        Core2026Proof.Play(g, p, PressurePoints, target);
        Check(target.Zone == o.GraveyardZone, "a second Pressure Points kills the damaged Yeti");
        Check(comboWeapon.Cost == 1 && comboSpell.Cost == 0, "a second cast stacks another -1 and floors the 2-Cost Combo spell at 0");
        Check(normalSpell.Cost == 3 && normalMinion.Cost == 4, "non-Combo cards remain untouched");
    }

    // [GDB_883] 4-mana Druid spell: Summon two random 2-Cost minions. Refresh 2 Mana Crystals.
    private static void DistressSignalCard()
    {
        CheckIdentity(DistressSignal, 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId(DistressSignal)[GameTag.SPELL_SCHOOL] == 1, "GDB_883 printed Arcane spell");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var signal = Core2026Proof.Add(p, DistressSignal);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == signal.Id);
        Check(task != null && g.Process(task), "Distress Signal play accepted");
        Check(p.BoardZone.Count == 2 && p.BoardZone.All(m => m.Card.Type == CardType.MINION && m.Card.Cost == 2),
            "Distress Signal summons two random 2-Cost minions");
        Check(p.UsedMana == 2 && p.RemainingMana == 8,
            "after paying 4 and refreshing 2 Mana Crystals, 2 Mana is spent and 8 remains");
        Check(p.HandZone.Count == 0, "the spell left the hand");
    }

    // [GDB_902] 3-mana Demon Hunter spell: Choose a minion. Deal $3 damage to all other minions.
    private static void InfiltrateCard()
    {
        CheckIdentity(Infiltrate, 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var allyYeti = Core2026Proof.Summon(p, Yeti);
        var enemyYeti = Core2026Proof.Summon(o, Yeti);
        var chosen = Core2026Proof.Summon(o, "CS2_120"); // 2/3 River Crocolisk
        var enemyWisp = Core2026Proof.Summon(o, Wisp);
        Core2026Proof.Play(g, p, Infiltrate, chosen);
        Check(chosen.Health == 3 && chosen.AttackDamage == 2 && chosen.Zone == o.BoardZone, "the chosen minion is spared");
        Check(allyYeti.Health == 2 && enemyYeti.Health == 2, "every other minion takes 3 damage, on both sides");
        Check(enemyWisp.Zone == o.GraveyardZone, "a 1/1 other minion dies");
        Check(o.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged");

        // Choosing an enemy minion also spares it while damaging the controller's own board.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var ownYeti = Core2026Proof.Summon(p2, Yeti);
        var enemyCroc = Core2026Proof.Summon(o2, "CS2_120");
        var chosenEnemy = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, Infiltrate, chosenEnemy);
        Check(chosenEnemy.Health == 5 && ownYeti.Health == 2 && enemyCroc.Zone == o2.GraveyardZone,
            "with an enemy minion chosen, friendly minions and other enemy minions take 3 while the chosen enemy is spared");
    }

    // [GDB_139] + GDB_139t: 6-mana Paladin Holy Libram spell: Summon three 3/3 Draenei with Divine Shield.
    // If this costs (0), give them Rush.
    private static void LibramOfFaithCard()
    {
        CheckIdentity(LibramOfFaith, 6, 0, 0, CardType.SPELL);
        var card = Cards.FromId(LibramOfFaith);
        Check(card[GameTag.SPELL_SCHOOL] == 5 && card[(GameTag)1546] == 1, "GDB_139 printed Holy Libram spell");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, LibramOfFaith);
        Check(p.UsedMana == 6 && p.BoardZone.Count == 3, "Libram of Faith costs 6 and summons three tokens");
        var tokens = p.BoardZone.ToArray();
        Check(tokens.All(m => m.Card.Id == "GDB_139t" && m.AttackDamage == 3 && m.Health == 3 && m.HasDivineShield && m.IsRace(Race.DRAENEI)),
            "each token is a 3/3 Draenei with Divine Shield");
        Check(tokens.All(m => m[GameTag.RUSH] == 0 && !m.IsRush), "a full-cost Libram of Faith does not grant Rush");

        // Six Libram discounts (three GDB_721 Battlecries + three Deathrattles) make Libram of Faith cost (0).
        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var enemy = Core2026Proof.Summon(o2, Yeti);
        var faith = Core2026Proof.Add(p2, LibramOfFaith);
        Check(faith.Cost == 6, "fixture: Libram of Faith starts at 6");
        for (int i = 0; i < 3; i++)
        {
            Core2026Proof.Play(g2, p2, InterstellarWayfarer);
            var wayfarer = p2.BoardZone.Single(m => m.Card.Id == InterstellarWayfarer);
            Core2026Proof.Kill(g2, wayfarer);
        }
        Check(faith.Cost == 0, "six Libram discounts (three Battlecries and three Deathrattles) make Libram of Faith cost (0)");
        Core2026Proof.PlayEntity(g2, p2, faith);
        Check(p2.UsedMana == 0, "the zero-cost Libram of Faith is paid at 0");
        var zealots = p2.BoardZone.Where(m => m.Card.Id == "GDB_139t").ToArray();
        Check(zealots.Length == 3 && p2.BoardZone.Count == 3, "zero-cost Libram of Faith summons three Lightforged Draenei");
        Check(zealots.All(m => m.AttackDamage == 3 && m.Health == 3 && m.HasDivineShield && m.IsRush && m[GameTag.RUSH] == 1),
            "zero-cost tokens are 3/3 Divine Shield Draenei with Rush");
        Check(p2.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == zealots[0].Id && t.Target?.Id == enemy.Id),
            "a zero-cost token can attack an enemy minion immediately through Rush");
        Core2026Proof.Attack(g2, zealots[0], enemy);
        Check(enemy.Health == 2, "the Rush token deals 3 damage to the enemy minion");
    }

    // [GDB_141] 3-mana 3/3 Rush Draenei: Deathrattle: Get three different Librams from an older timeline!
    private static void YrelCard()
    {
        CheckIdentity(Yrel, 3, 3, 3);
        var card = Cards.FromId(Yrel);
        Check(card.Rush && card.Deathrattle && card.IsRace(Race.DRAENEI), "GDB_141 printed Rush Draenei Deathrattle");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var o = p.Opponent;
        var enemy = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, Yrel);
        var body = p.BoardZone.Single(m => m.Card.Id == Yrel);
        Check(body.AttackDamage == 3 && body.Health == 3 && body.IsRush, "GDB_141 enters as a 3/3 with Rush");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == body.Id && t.Target?.Id == enemy.Id),
            "Rush lets Yrel attack an enemy minion this turn");
        Check(p.HandZone.Count == 0, "no Librams before Yrel dies");
        Core2026Proof.Kill(g, body);
        var librams = p.HandZone.ToArray();
        var allowed = new[] { "BT_011", "BT_024", "BT_025", "YOP_011" };
        Check(librams.Length == 3, "Deathrattle adds three Librams to hand");
        Check(librams.All(c => c.Card[(GameTag)1546] == 1 && allowed.Contains(c.Card.Id)), "each Libram is one of the four pre-SPACE Librams");
        Check(librams.Select(c => c.Card.Id).Distinct().Count() == 3, "the three Librams are different");
        Check(librams.All(c => c.Card.Id != "GDB_137" && c.Card.Id != "GDB_138" && c.Card.Id != "GDB_139"),
            "the SPACE Librams are not part of the older timeline");
        Check(librams.All(c => c.Card.Type == CardType.SPELL || c.Card.Type == CardType.WEAPON && c.Card.Id == "YOP_011"),
            "the granted cards are the four older Libram spells/weapon");
    }

    // [GDB_863] + GDB_863e: 5-mana 6/4 Draenei: Battlecry: Set the Cost of a random spell in your hand to this minion's Cost.
    private static void LunarTrailblazerCard()
    {
        CheckIdentity(LunarTrailblazer, 5, 6, 4);
        var card = Cards.FromId(LunarTrailblazer);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_863 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var spell = Core2026Proof.Add(p, ArcaneIntellect);
        var minion = Core2026Proof.Add(p, Yeti);
        Core2026Proof.Play(g, p, LunarTrailblazer);
        Check(spell.Cost == 5, "the random spell in hand is set to the minion's Cost (5)");
        Check(spell.AppliedEnchantments != null && spell.AppliedEnchantments.Any(e => e.Card.Id == "GDB_863e"),
            "GDB_863e Trail Blazed is attached to the spell");
        Check(minion.Cost == 4 && p.HandZone.Contains(minion), "non-spell cards in hand keep their Cost");
        Core2026Proof.PlayEntity(g, p, spell);
        Check(p.UsedMana == 5, "the spell is played for its new Cost of 5");

        // No spell in hand: nothing is changed.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var onlyMinion = Core2026Proof.Add(p2, Yeti);
        Core2026Proof.Play(g2, p2, LunarTrailblazer);
        Check(onlyMinion.Cost == 4 && onlyMinion.AppliedEnchantments == null, "with no spell in hand, nothing receives Trail Blazed");

        // With two spells the Battlecry picks one of them at random.
        var g3 = NewGame(CardClass.WARRIOR);
        var p3 = g3.Player1;
        var s1 = Core2026Proof.Add(p3, ArcaneIntellect);
        var s2 = Core2026Proof.Add(p3, Moonfire);
        Core2026Proof.Play(g3, p3, LunarTrailblazer);
        Check((s1.Cost == 5 && s2.Cost == 0) || (s1.Cost == 3 && s2.Cost == 5), "exactly one of the two spells is set to 5");
    }

    // [GDB_461] 1-mana 1/2: Battlecry: Get a copy of the last Draenei you played.
    private static void AstralVigilantCard()
    {
        CheckIdentity(AstralVigilant, 1, 1, 2);
        Check(Cards.FromId(AstralVigilant)[GameTag.BATTLECRY] == 1, "GDB_461 printed Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, AstralVigilant);
        Check(p.HandZone.Count == 0, "no Draenei played yet: Astral Vigilant gets nothing");
        Core2026Proof.Play(g, p, Yeti);
        Core2026Proof.Play(g, p, AstralVigilant);
        Check(p.HandZone.Count == 0, "a non-Draenei play is not copied");
        Core2026Proof.Play(g, p, CrimsonCommander); // GDB_722, 3-Cost 4/3 Draenei
        Core2026Proof.Play(g, p, AstralVigilant);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == CrimsonCommander,
            "Battlecry copies the last Draenei played (Crimson Commander)");
        var copy = (Minion)p.HandZone[0];
        Check(copy.AttackDamage == 4 && copy.Health == 3 && copy.Cost == 3 && copy.Zone == p.HandZone,
            "the copied card is a fresh base 3-Cost 4/3 Crimson Commander in hand");
        Core2026Proof.Play(g, p, InterstellarWayfarer); // GDB_721, 4-Cost 4/2 Draenei
        Core2026Proof.Play(g, p, AstralVigilant);
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == InterstellarWayfarer) == 1
            && p.HandZone.Count(c => c.Card.Id == CrimsonCommander) == 1,
            "a later Astral Vigilant copies the most recently played Draenei (Interstellar Wayfarer)");
    }

    // [GDB_723] 2-mana 3/2 Draenei: Battlecry: Get 3 random Temporary Draenei.
    private static void HologramOperatorCard()
    {
        CheckIdentity(HologramOperator, 2, 3, 2);
        var card = Cards.FromId(HologramOperator);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_723 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, HologramOperator);
        Check(p.HandZone.Count == 3, "Battlecry adds three cards to hand");
        var hand = p.HandZone.ToArray();
        Check(hand.All(c => TemporaryRules.IsTemporary(c) && c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DRAENEI)),
            "each obtained card is a Temporary Draenei minion");
        Check(hand.All(c => c.Card.Collectible && c.Card.Id != HologramOperator), "the three Draenei are collectible cards other than the source");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 0, "Temporary Draenei are discarded at the end of the turn");
    }

    // [GDB_467] 8-mana Rogue spell: Shuffle your hand into your deck. Reduce the Cost of cards in your deck by (3).
    private static void QuasarCard()
    {
        CheckIdentity(Quasar, 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Add(p, Yeti);
        Core2026Proof.Add(p, ArcaneIntellect);
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, Quasar);
        Check(p.HandZone.Count == 0, "the rest of the hand is shuffled into the deck");
        Check(p.DeckZone.Count == deckBefore + 2, "two hand cards joined the deck");
        var deckCards = p.DeckZone.ToArray();
        Check(deckCards.All(c => c.Cost == Math.Max(0, c.Card.Cost - 3)), "every card in the deck costs (3) less, floored at 0");
        Check(deckCards.Any(c => c.Card.Id == Yeti && c.Cost == 1) && deckCards.Any(c => c.Card.Id == ArcaneIntellect && c.Cost == 0),
            "a 4-Cost Yeti becomes 1 and a 3-Cost spell becomes 0");
        Check(p.UsedMana == 8, "Quasar is paid at 8 Mana");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Cost == Math.Max(0, p.HandZone[0].Card.Cost - 3),
            "a card drawn on the next turn keeps the -3 deck discount");
    }

    // [SC_001] + [SC_019t]: 1-mana Zerg spell: Get a 1/1 Baneling that explodes. If you control a Zerg minion, get another.
    private static void BanelingBarrageCard()
    {
        CheckIdentity(BanelingBarrage, 1, 0, 0, CardType.SPELL);
        var card = Cards.FromId(BanelingBarrage);
        Check(card[(GameTag)3457] == 1, "SC_001 printed Zerg spell");
        var tokenCard = Cards.FromId(BanelingToken);
        Check(tokenCard != null && tokenCard.Implemented && !tokenCard.Collectible && tokenCard[GameTag.DEATHRATTLE] == 1,
            "SC_019t Baneling token is registered as a non-collectible Deathrattle minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Play(g, p, BanelingBarrage);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == BanelingToken, "without a Zerg minion Baneling Barrage adds one Baneling");
        var first = (Minion)p.HandZone[0];
        Check(first.Cost == 1 && first.AttackDamage == 1 && first.Health == 1 && first.Card[(GameTag)3457] == 1, "the Baneling is a 1-Cost 1/1 Zerg");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var zergling = Core2026Proof.Summon(p2, "SC_010");
        Check(zergling.Card[(GameTag)3457] == 1 && zergling.Card.Id == "SC_010", "fixture: Zergling is a Zerg minion");
        Core2026Proof.Play(g2, p2, BanelingBarrage);
        Check(p2.HandZone.Count == 2 && p2.HandZone.All(c => c.Card.Id == BanelingToken), "controlling a Zerg minion adds a second Baneling");
        var enemyYeti = Core2026Proof.Summon(o2, Yeti);
        var enemyWisp = Core2026Proof.Summon(o2, Wisp);
        var baneling = (Minion)p2.HandZone[0];
        Core2026Proof.PlayEntity(g2, p2, baneling);
        Check(baneling.Zone == p2.BoardZone && baneling.AttackDamage == 1 && baneling.Health == 1 && baneling.Card[(GameTag)3457] == 1,
            "the Baneling is played as a 1/1 Zerg minion");
        Core2026Proof.Kill(g2, baneling);
        Check(enemyYeti.Health == 4 && enemyWisp.Zone == o2.GraveyardZone, "Baneling Deathrattle deals its 1 Attack to all enemy minions");
        Check(o2.Hero.Damage == 0 && p2.Hero.Damage == 0 && zergling.Health == 1, "heroes and friendly minions are untouched by the explosion");
    }

    // [SC_019] + [SC_006]: 3-mana 3-Durability Zerg Location: Deal 1 damage to all enemies.
    // Deathrattle: Summon an 8/8 Ultralisk with Rush.
    private static void UltraliskCavernCard()
    {
        CheckIdentity(UltraliskCavern, 3, 0, 3, CardType.LOCATION);
        var card = Cards.FromId(UltraliskCavern);
        Check(card.Health == 3 && card.Deathrattle && card[(GameTag)3457] == 1, "SC_019 printed 3-Durability Zerg Location with Deathrattle");
        var tokenCard = Cards.FromId(UltraliskToken);
        Check(tokenCard != null && tokenCard.Implemented && !tokenCard.Collectible && tokenCard.ATK == 8 && tokenCard.Health == 8 && tokenCard.Rush,
            "SC_006 Ultralisk token is registered as an 8/8 Rush minion");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        var enemyYeti = Core2026Proof.Summon(o, Yeti);
        var allyYeti = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Play(g, p, UltraliskCavern);
        var location = p.BoardZone.GetLocations().SingleOrDefault();
        Check(location != null && location.Card.Id == UltraliskCavern && location.Durability == 3 && location.Zone == p.BoardZone,
            "Ultralisk Cavern enters as a 3-Durability Location");
        var activate = p.Options().OfType<ActivateLocationTask>().SingleOrDefault(t => t.Source?.Id == location.Id);
        Check(activate != null && g.Process(activate), "location activation accepted");
        Check(o.Hero.Damage == 1 && enemyYeti.Health == 4 && allyYeti.Health == 5 && p.Hero.Damage == 0,
            "activation deals 1 damage to the enemy hero and enemy minions only");
        Check(location.Durability == 2 && location.Zone == p.BoardZone, "one Durability is spent");
        location.Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(location.Zone == p.GraveyardZone && p.BoardZone.GetLocations().Length == 0, "destroying the Location early removes it");
        var ultralisk = p.BoardZone.SingleOrDefault(m => m.Card.Id == UltraliskToken);
        Check(ultralisk != null && ultralisk.AttackDamage == 8 && ultralisk.Health == 8 && ultralisk.IsRush
            && ultralisk.Card[(GameTag)3457] == 1, "Deathrattle summons the 8/8 Ultralisk with Rush");
    }

    // [SC_021] + [SC_021e] + [SC_021e2]: 2-mana Zerg spell: Give your minions +1 Attack. Give your Zerg an extra +1/+1.
    private static void EvolutionChamberCard()
    {
        CheckIdentity(EvolutionChamber, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(EvolutionChamber)[(GameTag)3457] == 1, "SC_021 printed Zerg spell");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var zergling = Core2026Proof.Summon(p, "SC_010");
        var allyYeti = Core2026Proof.Summon(p, Yeti);
        var enemyYeti = Core2026Proof.Summon(o, Yeti);
        Check(zergling.AttackDamage == 1 && zergling.Health == 1 && zergling.Card[(GameTag)3457] == 1, "fixture: Zergling 1/1 Zerg");
        Core2026Proof.Play(g, p, EvolutionChamber);
        Check(zergling.AttackDamage == 3 && zergling.Health == 2, "the Zerg minion gets +2/+1 (base +1 Attack plus the extra +1/+1)");
        Check(zergling.AppliedEnchantments.Any(e => e.Card.Id == "SC_021e"), "Zerg minion uses the printed SC_021e Perfect Evolution enchantment");
        Check(allyYeti.AttackDamage == 5 && allyYeti.Health == 5, "a non-Zerg friendly minion gets only +1 Attack");
        Check(allyYeti.AppliedEnchantments.Any(e => e.Card.Id == "SC_021e2"), "non-Zerg minion uses the printed SC_021e2 Primal Evolution enchantment");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5, "enemy minions are untouched");
    }

    // [SC_750] + [SC_751t]: 4-mana Protoss spell: Draw 2 Protoss cards. Summon a 3/4 Zealot with Charge.
    private static void ChronoBoostCard()
    {
        CheckIdentity(ChronoBoost, 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId(ChronoBoost)[(GameTag)3469] == 1, "SC_750 printed Protoss spell");
        var deck = Enumerable.Repeat(Yeti, 26).Concat(new[] { "SC_783", "SC_753", "SC_783", "SC_753" }).ToArray();
        var g = NewGame(CardClass.WARRIOR, playerDeck: deck);
        var p = g.Player1;
        var o = p.Opponent;
        int yetisBefore = p.DeckZone.Count(c => c.Card.Id == Yeti);
        Check(p.HandZone.Count == 0 && p.DeckZone.Count(c => c.Card[(GameTag)3469] == 1) == 4, "fixture: four Protoss cards and Yetis remain in the deck");
        var enemy = Core2026Proof.Summon(o, Wisp);
        Core2026Proof.Play(g, p, ChronoBoost);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card[(GameTag)3469] == 1), "Chrono Boost draws two Protoss cards from the deck");
        Check(p.DeckZone.Count(c => c.Card[(GameTag)3469] == 1) == 2 && p.DeckZone.Count(c => c.Card.Id == Yeti) == yetisBefore,
            "non-Protoss cards stay in the deck");
        var zealot = p.BoardZone.SingleOrDefault(m => m.Card.Id == ZealotToken);
        Check(zealot != null && zealot.AttackDamage == 3 && zealot.Health == 4 && zealot.HasCharge && zealot.Card[(GameTag)3469] == 1,
            "Chrono Boost summons a 3/4 Zealot with Charge");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == zealot.Id && t.Target?.Id == enemy.Id),
            "Charge lets the Zealot attack an enemy minion this turn");
        Core2026Proof.Attack(g, zealot, enemy);
        Check(enemy.Zone == o.GraveyardZone && zealot.Health == 3 && zealot.Zone == p.BoardZone,
            "the Zealot attacks immediately, kills the 1/1 and takes 1 damage");
    }

    // [SC_764] 2-mana 2/2 Protoss Lifesteal: Deathrattle: Your Protoss minions cost (1) less this game.
    private static void SentryCard()
    {
        CheckIdentity(Sentry, 2, 2, 2);
        var card = Cards.FromId(Sentry);
        Check(card[GameTag.LIFESTEAL] == 1 && card.Deathrattle && card[(GameTag)3469] == 1, "SC_764 printed Lifesteal Deathrattle Protoss minion");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var voidRay = Core2026Proof.Add(p, "SC_783");
        var coil = Core2026Proof.Add(p, "SC_760");
        var yeti = Core2026Proof.Add(p, Yeti);
        Check(voidRay.Card[(GameTag)3469] == 1 && voidRay.Cost == 3 && coil.Card[(GameTag)3469] == 1 && coil.Cost == 3 && yeti.Cost == 4,
            "fixture: Protoss minion and spell at 3, non-Protoss minion at 4");
        Core2026Proof.Play(g, p, Sentry);
        var sentry = p.BoardZone.Single(m => m.Card.Id == Sentry);
        Check(sentry.AttackDamage == 2 && sentry.Health == 2 && sentry[GameTag.LIFESTEAL] == 1 && voidRay.Cost == 3,
            "no discount while Sentry is alive");
        Core2026Proof.Kill(g, sentry);
        Check(voidRay.Cost == 2, "Deathrattle reduces Protoss minion cards in hand by (1) this game");
        Check(coil.Cost == 3 && yeti.Cost == 4, "Protoss spells and non-Protoss minions are untouched");
        Core2026Proof.Play(g, p, Sentry);
        var sentry2 = p.BoardZone.Single(m => m.Card.Id == Sentry);
        Core2026Proof.Kill(g, sentry2);
        Check(voidRay.Cost == 1 && coil.Cost == 3 && yeti.Cost == 4, "a second Sentry stacks another -1 on Protoss minions only");
        Core2026Proof.PlayEntity(g, p, voidRay);
        Check(p.UsedMana == 1 && p.BoardZone.Any(m => m.Card.Id == "SC_783"), "the discounted Protoss minion is paid at 1 Mana");
    }

    // [GDB_720] + GDB_720e1: 1-mana 2/1 Draenei: Battlecry: The next Draenei you play gains +2/+1.
    private static void StarlightWandererCard()
    {
        CheckIdentity(StarlightWanderer, 1, 2, 1);
        var card = Cards.FromId(StarlightWanderer);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_720 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, StarlightWanderer);
        var first = p.BoardZone.Single(m => m.Card.Id == StarlightWanderer);
        Check(first.AttackDamage == 2 && first.Health == 1 && first.AppliedEnchantments == null,
            "Starlight Wanderer does not buff itself");
        Core2026Proof.Play(g, p, Yeti);
        var yeti = p.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "a non-Draenei Yeti neither consumes nor gains the pending buff");
        Core2026Proof.Play(g, p, StarlightWanderer);
        var second = p.BoardZone.Where(m => m.Card.Id == StarlightWanderer).OrderBy(m => m.OrderOfPlay).Last();
        Check(second.AttackDamage == 4 && second.Health == 2, "the second Starlight Wanderer is a Draenei: it consumes the first buff (2/1 -> 4/2)");
        Check(second.AppliedEnchantments.Any(e => e.Card.Id == "GDB_720e1"), "the consumed buff uses GDB_720e1 Sparkling Starlight");
        Check(first.AttackDamage == 2 && first.Health == 1, "the first Starlight Wanderer is not buffed retroactively");
        Core2026Proof.Play(g, p, CrimsonCommander);
        var commander = p.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(commander.AttackDamage == 6 && commander.Health == 4, "the next Draenei (Crimson Commander 4/3) gains +2/+1 -> 6/4");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        var wayfarer = p.BoardZone.Single(m => m.Card.Id == InterstellarWayfarer);
        Check(wayfarer.AttackDamage == 4 && wayfarer.Health == 2, "the following Draenei (4/2) is no longer buffed");
    }

    // [GDB_861] + GDB_861e2: 2-mana 2/3 Draenei: Battlecry: The next Draenei you play gains +2 Health and Rush.
    private static void StrandedSpacemanCard()
    {
        CheckIdentity(StrandedSpaceman, 2, 2, 3);
        var card = Cards.FromId(StrandedSpaceman);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_861 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var enemy = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, StrandedSpaceman);
        var spaceman = p.BoardZone.Single(m => m.Card.Id == StrandedSpaceman);
        Check(spaceman.AttackDamage == 2 && spaceman.Health == 3 && spaceman[GameTag.RUSH] == 0 && !spaceman.IsRush,
            "Stranded Spaceman does not give itself +2 Health or Rush");
        Core2026Proof.Play(g, p, CrimsonCommander);
        var commander = p.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(commander.AttackDamage == 4 && commander.Health == 5 && commander[GameTag.RUSH] == 1 && commander.IsRush,
            "the next Draenei (Crimson Commander 4/3) gains +2 Health and Rush -> 4/5");
        Check(commander.AppliedEnchantments.Any(e => e.Card.Id == "GDB_861e2"), "the buff uses GDB_861e2 To the Rescue!");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == commander.Id && t.Target?.Id == enemy.Id),
            "Rush lets the buffed Crimson Commander attack an enemy minion this turn");
        Core2026Proof.Attack(g, commander, enemy);
        Check(enemy.Health == 1 && commander.Health == 1 && commander.Zone == p.BoardZone, "the Rush attack deals 4 and takes 4");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        var wayfarer = p.BoardZone.Single(m => m.Card.Id == InterstellarWayfarer);
        Check(wayfarer.AttackDamage == 4 && wayfarer.Health == 2 && wayfarer[GameTag.RUSH] == 0,
            "the following Draenei does not gain +2 Health or Rush");

        // The pending effect persists across turns until a Draenei is played.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, StrandedSpaceman);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.Play(g2, p2, CrimsonCommander);
        var commander2 = p2.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(commander2.AttackDamage == 4 && commander2.Health == 5 && commander2.IsRush,
            "the pending +2 Health and Rush persists across turns");
    }

    // [GDB_232] + GDB_232e2: 4-mana 5/4 Draenei: Battlecry: The next Draenei you play gives your hero its Attack for that turn.
    private static void UnyieldingVindicatorCard()
    {
        CheckIdentity(UnyieldingVindicator, 4, 5, 4);
        var card = Cards.FromId(UnyieldingVindicator);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_232 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, UnyieldingVindicator);
        Check(p.Hero.AttackDamage == 0, "Unyielding Vindicator does not give the hero Attack by itself");
        Core2026Proof.Play(g, p, CrimsonCommander);
        var commander = p.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(commander.AttackDamage == 4 && commander.Health == 3, "Crimson Commander is a 4/3 Draenei");
        Check(p.Hero.AttackDamage == 4, "the next Draenei gives the hero its 4 Attack for that turn");
        Check(p.Hero.AppliedEnchantments != null && p.Hero.AppliedEnchantments.Any(e => e.Card.Id == "GDB_232e2"),
            "uses the printed GDB_232e2 Vindicator's Power one-turn enchantment");
        Core2026Proof.Play(g, p, Yeti);
        Check(p.Hero.AttackDamage == 4, "playing a non-Draenei Yeti does not grant or consume the pending effect");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        Check(p.Hero.AttackDamage == 4, "the following Draenei does not give the hero Attack again");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the granted Attack lasts only for that turn");
    }

    // [GDB_229] 3-mana 3/4 Draenei: Battlecry: The next Draenei you play immediately attacks a random enemy.
    private static void ExpeditionSergeantCard()
    {
        CheckIdentity(ExpeditionSergeant, 3, 3, 4);
        var card = Cards.FromId(ExpeditionSergeant);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_229 printed Draenei Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var wisp = Core2026Proof.Summon(o, Wisp);
        Core2026Proof.Play(g, p, ExpeditionSergeant);
        var sergeant = p.BoardZone.Single(m => m.Card.Id == ExpeditionSergeant);
        Check(o.Hero.Damage == 0 && wisp.Health == 1 && wisp.Zone == o.BoardZone,
            "Expedition Sergeant does not attack by itself");
        Core2026Proof.Play(g, p, CrimsonCommander);
        var commander = p.BoardZone.Single(m => m.Card.Id == CrimsonCommander);
        Check(commander.AttackDamage == 4 && commander.Health == 3, "Crimson Commander is a 4/3 Draenei");
        bool hitHero = o.Hero.Damage == 4 && wisp.Health == 1 && wisp.Zone == o.BoardZone
            && commander.Health == 3 && commander.Zone == p.BoardZone;
        bool hitWisp = o.Hero.Damage == 0 && wisp.Zone == o.GraveyardZone
            && commander.Health == 2 && commander.Zone == p.BoardZone;
        Check(hitHero || hitWisp, "the next Draenei immediately attacks one random enemy (hero for 4, or the 1/1 Wisp)");
        int heroDamage = o.Hero.Damage;
        int wispsAlive = o.BoardZone.Count(m => m.Card.Id == Wisp);
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        Check(o.Hero.Damage == heroDamage && o.BoardZone.Count(m => m.Card.Id == Wisp) == wispsAlive,
            "the following Draenei does not attack immediately");
        Check(sergeant.AttackDamage == 3 && sergeant.Health == 4, "the Sergeant itself never attacked");
    }

    // [GDB_135] 4-mana 4/5 Draenei: Battlecry: The next Draenei you play refreshes Mana Crystals equal to its Attack.
    private static void IngeniousArtificerCard()
    {
        CheckIdentity(IngeniousArtificer, 4, 4, 5);
        var card = Cards.FromId(IngeniousArtificer);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_135 printed Draenei Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var artificer = Core2026Proof.Add(p, IngeniousArtificer);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == artificer.Id);
        Check(task != null && g.Process(task), "Ingenious Artificer play accepted");
        Check(p.UsedMana == 4 && p.RemainingMana == 6, "Artificer does not refresh Mana for itself (4 spent)");
        var commander = Core2026Proof.Add(p, CrimsonCommander);
        var play = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == commander.Id);
        Check(play != null && g.Process(play), "Crimson Commander play accepted");
        Check(p.UsedMana == 3 && p.RemainingMana == 7,
            "playing the next Draenei (3 Mana) refreshes 4 Mana equal to its 4 Attack (4 + 3 - 4 = 3 spent)");
        Check(commander.Zone == p.BoardZone && ((Minion)commander).AttackDamage == 4 && ((Minion)commander).Health == 3,
            "Crimson Commander entered as a 4/3");
        var wayfarer = Core2026Proof.Add(p, InterstellarWayfarer);
        var play2 = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == wayfarer.Id);
        Check(play2 != null && g.Process(play2), "Interstellar Wayfarer play accepted");
        Check(p.UsedMana == 7 && p.RemainingMana == 3, "a later Draenei does not refresh Mana (3 + 4 = 7 spent)");
    }

    // [GDB_444] 2-mana 3/2 Draenei: Battlecry: The next Draenei you play costs (2) less, but has Overload: (2).
    private static void PlanetaryNavigatorCard()
    {
        CheckIdentity(PlanetaryNavigator, 2, 3, 2);
        var card = Cards.FromId(PlanetaryNavigator);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_444 printed Draenei Battlecry");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var commander = Core2026Proof.Add(p, CrimsonCommander);
        var wayfarer = Core2026Proof.Add(p, InterstellarWayfarer);
        var yeti = Core2026Proof.Add(p, Yeti);
        Core2026Proof.Play(g, p, PlanetaryNavigator);
        var navigator = p.BoardZone.Single(m => m.Card.Id == PlanetaryNavigator);
        Check(navigator.AttackDamage == 3 && navigator.Health == 2, "Planetary Navigator is a 3/2 Draenei");
        Check(commander.Cost == 1 && wayfarer.Cost == 2 && yeti.Cost == 4,
            "the next Draenei cards cost (2) less while non-Draenei cards are untouched");
        Check(p.OverloadOwed == 0, "no Overload is booked until the next Draenei is actually played");
        Core2026Proof.PlayEntity(g, p, commander);
        Check(p.UsedMana == 1, "Crimson Commander is paid at its reduced cost of 1");
        Check(commander.Zone == p.BoardZone && p.OverloadOwed == 2 && p.OverloadThisGame == 2,
            "the played Draenei has Overload: (2) booked (owed next turn)");
        Check(wayfarer.Cost == 4 && yeti.Cost == 4, "the one-use Draenei discount is consumed and does not affect later cards");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.OverloadLocked == 2 && p.OverloadOwed == 0,
            "the booked Overload locks 2 Mana Crystals on the next turn");
    }

    // [GDB_455] 4-mana 4/4 Draenei: Battlecry: The next two Draenei you play summon a copy of themselves.
    private static void AskaraCard()
    {
        CheckIdentity(Askara, 4, 4, 4);
        var card = Cards.FromId(Askara);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1,
            "GDB_455 printed Legendary Draenei Battlecry");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, Askara);
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == Askara, "Askara does not copy itself");
        Core2026Proof.Play(g, p, CrimsonCommander);
        Check(p.BoardZone.Count(m => m.Card.Id == CrimsonCommander) == 2 && p.BoardZone.Count == 3,
            "the first Draenei after Askara (Crimson Commander) summons a copy of itself");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        Check(p.BoardZone.Count(m => m.Card.Id == InterstellarWayfarer) == 2 && p.BoardZone.Count == 5,
            "the second Draenei after Askara (Interstellar Wayfarer) also summons a copy");
        Core2026Proof.Play(g, p, InterstellarWayfarer);
        Check(p.BoardZone.Count(m => m.Card.Id == InterstellarWayfarer) == 3 && p.BoardZone.Count == 6,
            "after the next two Draenei, Askara's effect is exhausted (the third Draenei has room for a copy but gets none)");

        // Interleaving a second Askara: the first Askara's waiting effect copies the second Askara; the second
        // Askara's own fresh effect then applies to the following Draenei.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, Askara);
        Core2026Proof.Play(g2, p2, CrimsonCommander);
        Check(p2.BoardZone.Count(m => m.Card.Id == CrimsonCommander) == 2, "the first Askara copies Crimson Commander");
        Core2026Proof.Play(g2, p2, Askara);
        Check(p2.BoardZone.Count(m => m.Card.Id == Askara) == 3 && p2.BoardZone.Count(m => m.Card.Id == CrimsonCommander) == 2
            && p2.BoardZone.Count == 5,
            "the second Askara is the next Draenei, so the first Askara's waiting effect copies the second Askara (three Askaras incl. the original)");
        Core2026Proof.Play(g2, p2, InterstellarWayfarer);
        Check(p2.BoardZone.Count(m => m.Card.Id == Askara) == 3 && p2.BoardZone.Count(m => m.Card.Id == InterstellarWayfarer) == 2
            && p2.BoardZone.Count == 7,
            "the second Askara's fresh effect copies the following Draenei once (the expired first Askara does not copy it)");

        // Non-Draenei plays neither consume nor get copied.
        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        Core2026Proof.Play(g3, p3, Askara);
        Core2026Proof.Play(g3, p3, Yeti);
        Check(p3.BoardZone.Count(m => m.Card.Id == Yeti) == 1 && p3.BoardZone.Count == 2, "a non-Draenei Yeti is not copied");
        Core2026Proof.Play(g3, p3, CrimsonCommander);
        Check(p3.BoardZone.Count(m => m.Card.Id == CrimsonCommander) == 2, "the pending Askara effect survives the non-Draenei play and copies the next Draenei");
    }

    // [GDB_434] 4-mana 3/6 Elemental: Battlecry: Your Asteroids deal 1 more damage this game.
    // Spellburst: Shuffle 3 of them into your deck.
    private static void BolideBehemothCard()
    {
        CheckIdentity(BolideBehemoth, 4, 3, 6);
        var card = Cards.FromId(BolideBehemoth);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1 && card[GameTag.SPELLBURST] == 1,
            "GDB_434 printed Elemental Battlecry/Spellburst");
        var asteroidCard = Cards.FromId(AsteroidToken);
        Check(asteroidCard != null && asteroidCard.Implemented && !asteroidCard.Collectible
            && asteroidCard[GameTag.CASTSWHENDRAWN] == 1 && asteroidCard.Type == CardType.SPELL,
            "GDB_430 Asteroid token is registered as a Casts When Drawn spell");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var o = p.Opponent;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, BolideBehemoth);
        var body = p.BoardZone.Single(m => m.Card.Id == BolideBehemoth);
        Check(body.AttackDamage == 3 && body.Health == 6 && body[GameTag.SPELLBURST] == 1, "Bolide Behemoth is a 3/6 with Spellburst");
        Check(p.DeckZone.Count == deckBefore && p.DeckZone.All(c => c.Card.Id != AsteroidToken), "no Asteroids are shuffled before a spell is cast");
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(body[GameTag.SPELLBURST] == 0, "the first spell spends Bolide Behemoth's Spellburst");
        Check(p.DeckZone.Count == deckBefore + 3 && p.DeckZone.Count(c => c.Card.Id == AsteroidToken) == 3,
            "Spellburst shuffles 3 Asteroids into the deck");
        var asteroid = p.DeckZone.First(c => c.Card.Id == AsteroidToken);
        DrawFromDeck(g, p, asteroid);
        Check(o.Hero.Damage == 3 && p.Hero.Damage == 0,
            "the upgraded Asteroid deals 3 damage (base 2 + Bolide Behemoth 1) to the only enemy (hero)");
        Check(p.HandZone.Count == 0 && !p.DeckZone.Contains(asteroid), "the drawn Asteroid is cast and consumed, not kept in hand");
        Check(p.DeckZone.Count == deckBefore + 2, "two of the shuffled Asteroids remain in the deck");

        // The printed "$@" damage scales with Spell Damage: 2 base + 1 upgrade + 1 Spell Damage = 4.
        var g2 = NewGame(CardClass.SHAMAN);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, KoboldGeomancer);
        Core2026Proof.Play(g2, p2, BolideBehemoth);
        Core2026Proof.Play(g2, p2, ArcaneExplosion);
        var asteroid2 = p2.DeckZone.First(c => c.Card.Id == AsteroidToken);
        DrawFromDeck(g2, p2, asteroid2);
        Check(o2.Hero.Damage == 4, "with Spell Damage +1 the upgraded Asteroid deals 4 damage (2 + 1 + 1)");
    }

    // [GDB_435] 2-mana 2/2 Elemental: Battlecry: Shuffle 3 Asteroids into your deck that deal @ damage when drawn.
    private static void MoonstoneMaulerCard()
    {
        CheckIdentity(MoonstoneMauler, 2, 2, 2);
        var card = Cards.FromId(MoonstoneMauler);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_435 printed Elemental Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, MoonstoneMauler);
        Check(p.DeckZone.Count == deckBefore + 3
            && p.DeckZone.Count(c => c.Card.Id == AsteroidToken && c.Card[GameTag.CASTSWHENDRAWN] == 1) == 3,
            "Battlecry shuffles 3 Asteroid spells into the deck");
        Check(o.Hero.Damage == 0, "no damage before an Asteroid is drawn");
        var asteroids = p.DeckZone.Where(c => c.Card.Id == AsteroidToken).ToArray();
        DrawFromDeck(g, p, asteroids[0]);
        Check(o.Hero.Damage == 2 && p.Hero.Damage == 0, "drawing an Asteroid casts it: 2 damage to the only enemy (hero)");
        Check(p.HandZone.Count == 0, "the drawn Asteroid is consumed by its cast");
        DrawFromDeck(g, p, asteroids[1]);
        Check(o.Hero.Damage == 4, "a second Asteroid deals another 2 damage");
        Check(p.DeckZone.Count == deckBefore + 1 && p.DeckZone.Count(c => c.Card.Id == AsteroidToken) == 1,
            "one Asteroid remains in the deck after two draws");
    }

    // [GDB_445] 6-mana Shaman Nature spell: Deal $5 damage to all minions. Shuffle 5 Asteroids into your deck.
    private static void MeteorStormCard()
    {
        CheckIdentity(MeteorStorm, 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId(MeteorStorm)[GameTag.SPELL_SCHOOL] == 4, "GDB_445 printed Nature spell");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var o = p.Opponent;
        var allyYeti = Core2026Proof.Summon(p, Yeti);
        var enemyYeti = Core2026Proof.Summon(o, Yeti);
        var enemyWisp = Core2026Proof.Summon(o, Wisp);
        var bigEnemy = Core2026Proof.Summon(o, WarGolem); // 7/7 survives with 2 Health
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, MeteorStorm);
        Check(allyYeti.Zone == p.GraveyardZone && p.BoardZone.Count == 0, "Meteor Storm deals 5 damage to all minions: the friendly 4/5 dies");
        Check(enemyYeti.Zone == o.GraveyardZone && enemyWisp.Zone == o.GraveyardZone && bigEnemy.Health == 2 && bigEnemy.Zone == o.BoardZone,
            "enemy minions take 5 as well: the 4/5 and 1/1 die and the 7/7 survives at 2 Health");
        Check(o.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are not damaged");
        Check(p.DeckZone.Count == deckBefore + 5 && p.DeckZone.Count(c => c.Card.Id == AsteroidToken) == 5,
            "Meteor Storm shuffles 5 Asteroids into the deck");
        var asteroid = p.DeckZone.First(c => c.Card.Id == AsteroidToken);
        // Enemy board still has the 7/7 and the enemy hero; either takes 2 damage from the Asteroid.
        DrawFromDeck(g, p, asteroid);
        Check((o.Hero.Damage == 2 && bigEnemy.Health == 2) || (o.Hero.Damage == 0 && bigEnemy.Health == 0),
            "the shuffled Asteroid deals its 2 damage to one random enemy when drawn");
    }

    // [GDB_901] 3-mana 3/2 Elemental: Battlecry: Deal 3 damage to an enemy minion. Shuffle 3 Asteroids into your deck.
    private static void UltravioletBreakerCard()
    {
        CheckIdentity(UltravioletBreaker, 3, 3, 2);
        var card = Cards.FromId(UltravioletBreaker);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_901 printed Elemental Battlecry");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var o = p.Opponent;
        var ally = Core2026Proof.Summon(p, Yeti);
        var target = Core2026Proof.Summon(o, Yeti);
        var bystander = Core2026Proof.Summon(o, Wisp);
        var breaker = Core2026Proof.Add(p, UltravioletBreaker);
        Check(breaker.Card.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET), "GDB_901 requires an enemy target");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == breaker.Id && t.Target?.Id == target.Id),
            "an enemy minion is a legal target");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == breaker.Id && t.Target?.Id == ally.Id),
            "a friendly minion is not a legal target");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, breaker, target);
        Check(target.Health == 2 && target.AttackDamage == 4 && target.Zone == o.BoardZone,
            "Battlecry deals 3 damage to the targeted enemy minion");
        Check(ally.Health == 5 && bystander.Health == 1 && o.Hero.Damage == 0 && p.Hero.Damage == 0,
            "other characters are untouched by the Battlecry");
        Check(p.DeckZone.Count == deckBefore + 3 && p.DeckZone.Count(c => c.Card.Id == AsteroidToken) == 3,
            "Battlecry shuffles 3 Asteroids into the deck");
    }

    // [GDB_134] 6-mana 4/3 Draenei: At the end of your turn, deal 3 damage to a random enemy.
    // Spellburst: Summon an Arkwing Pilot.
    private static void ArkwingPilotCard()
    {
        CheckIdentity(ArkwingPilot, 6, 4, 3);
        var card = Cards.FromId(ArkwingPilot);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.SPELLBURST] == 1,
            "GDB_134 printed Draenei end-of-turn/Spellburst body");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, ArkwingPilot);
        var pilot = p.BoardZone.Single(m => m.Card.Id == ArkwingPilot);
        Check(pilot.AttackDamage == 4 && pilot.Health == 3 && pilot[GameTag.SPELLBURST] == 1, "Arkwing Pilot is a 4/3 with Spellburst");
        Check(o.Hero.Damage == 0, "no end-of-turn damage yet");
        Core2026Proof.End(g);
        Check(o.Hero.Damage == 3, "at the end of the controller's turn Arkwing Pilot deals 3 damage to the only enemy (the hero)");
        Core2026Proof.End(g);
        Check(o.Hero.Damage == 3, "Arkwing Pilot does not trigger at the end of the opponent's turn");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, ArkwingPilot);
        Check(p2.BoardZone.Count == 1, "one Arkwing Pilot before a spell is cast");
        Core2026Proof.Play(g2, p2, ArcaneIntellect);
        Check(p2.BoardZone.Count(m => m.Card.Id == ArkwingPilot) == 2, "Spellburst summons another Arkwing Pilot");
        var first = p2.BoardZone.Where(m => m.Card.Id == ArkwingPilot).OrderBy(m => m.OrderOfPlay).First();
        var second = p2.BoardZone.Where(m => m.Card.Id == ArkwingPilot).OrderBy(m => m.OrderOfPlay).Last();
        Check(first[GameTag.SPELLBURST] == 0 && second[GameTag.SPELLBURST] == 1,
            "the original Spellburst is spent while the summoned copy has a fresh Spellburst");
        Core2026Proof.End(g2);
        Check(o2.Hero.Damage == 6, "at end of turn both Arkwing Pilots deal 3 damage to the enemy hero (3 + 3 = 6)");
    }

    // [GDB_877] + GDB_877e: 3-mana 2/1 Rush: Deathrattle: Give adjacent minions +1/+1 and Rush.
    private static void EscapePodCard()
    {
        CheckIdentity(EscapePod, 3, 2, 1);
        var card = Cards.FromId(EscapePod);
        Check(card.Rush && card.Deathrattle && card[GameTag.BATTLECRY] == 0, "GDB_877 printed Rush Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p, Yeti);
        // Summoned at the right end so the Pod sits between two Yetis (a normally played minion enters at the left edge).
        var pod = Core2026Proof.Summon(p, EscapePod);
        Check(pod.AttackDamage == 2 && pod.Health == 1 && pod.IsRush, "Escape Pod enters as a 2/1 with Rush");
        var right = Core2026Proof.Summon(p, Yeti);
        var far = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Kill(g, pod);
        Check(left.AttackDamage == 5 && left.Health == 6 && left.IsRush && left[GameTag.RUSH] == 1,
            "the left adjacent Yeti gains +1/+1 and Rush (4/5 -> 5/6)");
        Check(right.AttackDamage == 5 && right.Health == 6 && right.IsRush && right[GameTag.RUSH] == 1,
            "the right adjacent Yeti gains +1/+1 and Rush");
        Check(left.AppliedEnchantments.Any(e => e.Card.Id == "GDB_877e") && right.AppliedEnchantments.Any(e => e.Card.Id == "GDB_877e"),
            "buff uses the printed GDB_877e Escaping enchantment");
        Check(far.AttackDamage == 4 && far.Health == 5 && far[GameTag.RUSH] == 0 && !far.IsRush,
            "the non-adjacent Yeti is untouched");

        // An edge Escape Pod has only one adjacent minion.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, EscapePod);
        var pod2 = p2.BoardZone.Single(m => m.Card.Id == EscapePod);
        var onlyRight = Core2026Proof.Summon(p2, Yeti);
        var far2 = Core2026Proof.Summon(p2, Yeti);
        Core2026Proof.Kill(g2, pod2);
        Check(onlyRight.AttackDamage == 5 && onlyRight.Health == 6 && onlyRight.IsRush,
            "a minion directly to the right of an edge Escape Pod gains the buff");
        Check(far2.AttackDamage == 4 && far2.Health == 5 && !far2.IsRush && far2[GameTag.RUSH] == 0,
            "a minion two slots away is not adjacent and gets nothing");
    }

    // [GDB_440] 4-mana 4/2: Battlecry: If the combined Health of both heroes is exactly 42, set your hero's Health to 42.
    private static void MystifiedTochaCard()
    {
        CheckIdentity(MystifiedTocha, 4, 4, 2);
        Check(Cards.FromId(MystifiedTocha)[GameTag.BATTLECRY] == 1, "GDB_440 printed Battlecry");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var o = p.Opponent;
        p.Hero.Damage = 10; // 20 Health
        o.Hero.Damage = 8;  // 22 Health
        Check(p.Hero.Health == 20 && o.Hero.Health == 22, "fixture: heroes are at 20 and 22 Health (combined 42)");
        Core2026Proof.Play(g, p, MystifiedTocha);
        Check(p.Hero.Health == 42 && p.Hero.BaseHealth == 42 && p.Hero.Damage == 0,
            "the Battlecry sets the controller's hero Health to 42 when the combined Health is exactly 42");
        Check(o.Hero.Health == 22 && o.Hero.Damage == 8, "the enemy hero is unchanged");

        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        p2.Hero.Damage = 10;
        o2.Hero.Damage = 9; // 20 + 21 = 41
        Core2026Proof.Play(g2, p2, MystifiedTocha);
        Check(p2.Hero.Health == 20 && o2.Hero.Health == 21, "combined Health 41 does not trigger the Battlecry");

        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        o3.Hero.Damage = 18; // 30 + 12 = 42
        Core2026Proof.Play(g3, p3, MystifiedTocha);
        Check(p3.Hero.Health == 42 && p3.Hero.Damage == 0 && o3.Hero.Health == 12,
            "from 30 Health the controller's hero is set to 42 when the enemy hero has 12");
    }

    // [GDB_231] + GDB_231e: 2-mana 2/2 weapon: After your hero attacks, give all Draenei in your hand +2 Attack.
    private static void CrystallineGreatmaceCard()
    {
        CheckIdentity(CrystallineGreatmace, 2, 2, 2, CardType.WEAPON);
        var card = Cards.FromId(CrystallineGreatmace);
        Check(card.Type == CardType.WEAPON && card.ATK == 2 && card.Health == 2 && card[GameTag.TRIGGER_VISUAL] == 1,
            "GDB_231 printed 2/2 weapon with an attack trigger");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var draeneiA = (Minion)Core2026Proof.Add(p, CrimsonCommander); // 4/3 Draenei
        var draeneiB = (Minion)Core2026Proof.Add(p, InterstellarWayfarer); // 4/2 Draenei
        var yeti = (Minion)Core2026Proof.Add(p, Yeti); // 4/5 non-Draenei
        Core2026Proof.Play(g, p, CrystallineGreatmace);
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == CrystallineGreatmace && p.Hero.Weapon.AttackDamage == 2
            && p.Hero.Weapon.Durability == 2, "Crystalline Greatmace is equipped as a 2/2 weapon");
        Check(draeneiA.AttackDamage == 4 && draeneiB.AttackDamage == 4, "no hand buff before the hero attacks");
        Check(g.Process(HeroAttackTask.Any(p, o.Hero)), "hero attack accepted");
        Check(o.Hero.Damage == 2, "the hero attacks the enemy hero for 2");
        Check(draeneiA.AttackDamage == 6 && draeneiA.Health == 3 && draeneiB.AttackDamage == 6 && draeneiB.Health == 2,
            "all Draenei in hand gain +2 Attack (4/3 -> 6/3 and 4/2 -> 6/2)");
        Check(draeneiA.AppliedEnchantments.Any(e => e.Card.Id == "GDB_231e") && draeneiB.AppliedEnchantments.Any(e => e.Card.Id == "GDB_231e"),
            "buff uses the printed GDB_231e Vindication enchantment");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Draenei cards in hand are untouched");
    }

    // [GDB_122] + GDB_122e: 3-mana Warlock Fel spell: Give a minion +3/+3. If it's a Demon, your next one costs (2) less.
    private static void InfernalStratagemCard()
    {
        CheckIdentity(InfernalStratagem, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(InfernalStratagem)[GameTag.SPELL_SCHOOL] == 7, "GDB_122 printed Fel spell");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, Yeti); // 4/5 non-Demon
        var demon = Core2026Proof.Summon(p, EredarBrute); // 5/6 Demon
        var handDemon = Core2026Proof.Add(p, EredarBrute); // 7-Cost Demon
        var handYeti = Core2026Proof.Add(p, Yeti); // 4-Cost non-Demon
        Check(handDemon.Cost == 7 && handYeti.Cost == 4, "fixture: a Demon at 7 and a non-Demon at 4 in hand");
        Core2026Proof.Play(g, p, InfernalStratagem, yeti);
        Check(yeti.AttackDamage == 7 && yeti.Health == 8 && yeti.AppliedEnchantments.Any(e => e.Card.Id == "GDB_122e"),
            "a non-Demon target gets GDB_122e +3/+3 (4/5 -> 7/8)");
        Check(handDemon.Cost == 7 && handYeti.Cost == 4, "a non-Demon target does not discount the next Demon");
        Core2026Proof.Play(g, p, InfernalStratagem, demon);
        Check(demon.AttackDamage == 8 && demon.Health == 9, "a Demon target gets +3/+3 (5/6 -> 8/9)");
        Check(handDemon.Cost == 5 && handYeti.Cost == 4,
            "the Demon target makes the next Demon cost (2) less; non-Demon cards are untouched");
        Core2026Proof.PlayEntity(g, p, handDemon);
        Check(p.UsedMana == 5, "the discounted Demon is paid at 5 Mana");
        var secondDemon = Core2026Proof.Add(p, EredarBrute);
        Check(secondDemon.Cost == 7, "the next-Demon discount is consumed by the first Demon played");
    }

    // [GDB_870] + GDB_870e2: 2-mana 1/3 Demon: Combo and Spellburst: Gain +2 Attack and Stealth.
    private static void EredarSkulkerCard()
    {
        CheckIdentity(EredarSkulker, 2, 1, 3);
        var card = Cards.FromId(EredarSkulker);
        Check(card.IsRace(Race.DEMON) && card[GameTag.COMBO] == 1 && card[GameTag.SPELLBURST] == 1,
            "GDB_870 printed Combo/Spellburst Demon");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, EredarSkulker);
        var skulker = p.BoardZone.Single(m => m.Card.Id == EredarSkulker);
        Check(skulker.AttackDamage == 1 && skulker.Health == 3 && skulker[GameTag.STEALTH] == 0 && skulker[GameTag.SPELLBURST] == 1,
            "with no Combo active, Eredar Skulker enters as a plain 1/3 with Spellburst");
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(skulker.AttackDamage == 3 && skulker.Health == 3 && skulker[GameTag.STEALTH] == 1 && skulker[GameTag.SPELLBURST] == 0,
            "Spellburst grants +2 Attack and Stealth (1/3 -> 3/3)");
        Check(skulker.AppliedEnchantments.Any(e => e.Card.Id == "GDB_870e2"), "buff uses GDB_870e2 Skulking");
        Core2026Proof.Play(g, p, ArcaneExplosion);
        Check(skulker.AttackDamage == 3 && skulker[GameTag.STEALTH] == 1, "a second spell does not trigger the spent Spellburst");

        // Combo active on play: the Combo branch grants the effect immediately and Spellburst stays fresh.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, Moonfire, o2.Hero);
        Core2026Proof.Play(g2, p2, EredarSkulker);
        var skulker2 = p2.BoardZone.Single(m => m.Card.Id == EredarSkulker);
        Check(skulker2.AttackDamage == 3 && skulker2.Health == 3 && skulker2[GameTag.STEALTH] == 1 && skulker2[GameTag.SPELLBURST] == 1,
            "with Combo active, the Combo branch grants +2 Attack and Stealth on play and leaves Spellburst fresh");
        Core2026Proof.Play(g2, p2, ArcaneExplosion);
        Check(skulker2.AttackDamage == 5 && skulker2[GameTag.STEALTH] == 1 && skulker2[GameTag.SPELLBURST] == 0,
            "the fresh Spellburst then triggers on a later spell for another +2 Attack (3 -> 5)");
    }

    // [GDB_476] 4-mana DK Shadow spell: Destroy a minion. If you're building a Starship, also destroy a random neighbor.
    private static void SuffocateCard()
    {
        CheckIdentity(Suffocate, 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId(Suffocate)[GameTag.SPELL_SCHOOL] == 6, "GDB_476 printed Shadow spell");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var a = Core2026Proof.Summon(o, Yeti);
        var b = Core2026Proof.Summon(o, "CS2_120"); // 2/3 Crocolisk centre
        var c = Core2026Proof.Summon(o, Yeti);
        var d = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, Suffocate, b);
        Check(b.Zone == o.GraveyardZone, "without a Starship Piece, Suffocate destroys the chosen minion");
        Check(a.Zone == o.BoardZone && c.Zone == o.BoardZone && d.Zone == o.BoardZone && o.BoardZone.Count == 3,
            "no neighbor is destroyed when not building a Starship");

        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, DimensionalCore); // friendly Starship Piece
        var a2 = Core2026Proof.Summon(o2, Yeti);
        var b2 = Core2026Proof.Summon(o2, "CS2_120");
        var c2 = Core2026Proof.Summon(o2, Yeti);
        var d2 = Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Play(g2, p2, Suffocate, b2);
        Check(b2.Zone == o2.GraveyardZone, "while building a Starship, the chosen minion is destroyed");
        bool leftDestroyed = a2.Zone == o2.GraveyardZone && c2.Zone == o2.BoardZone;
        bool rightDestroyed = a2.Zone == o2.BoardZone && c2.Zone == o2.GraveyardZone;
        Check(leftDestroyed || rightDestroyed, "exactly one random neighbor of the destroyed minion is also destroyed");
        Check(d2.Zone == o2.BoardZone && o2.BoardZone.Count == 2, "the non-neighbor and one surviving neighbor remain");

        var g3 = NewGame(CardClass.DEATHKNIGHT);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        Core2026Proof.Summon(p3, DimensionalCore);
        var edge = Core2026Proof.Summon(o3, Yeti); // left edge
        var next = Core2026Proof.Summon(o3, Yeti);
        var far3 = Core2026Proof.Summon(o3, Yeti);
        Core2026Proof.Play(g3, p3, Suffocate, edge);
        Check(edge.Zone == o3.GraveyardZone && next.Zone == o3.GraveyardZone && far3.Zone == o3.BoardZone && o3.BoardZone.Count == 1,
            "an edge target has one neighbor, which is destroyed as well");
    }

    // [SC_783] + [SC_783e]: 3-mana 3/2 Protoss: Rush, Divine Shield. Battlecry: If this costs (0), gain +2/+2.
    private static void VoidRayCard()
    {
        CheckIdentity(VoidRay, 3, 3, 2);
        var card = Cards.FromId(VoidRay);
        Check(card.Rush && card.DivineShield && card[(GameTag)3469] == 1 && card[GameTag.BATTLECRY] == 1,
            "SC_783 printed Protoss Rush Divine Shield Battlecry body");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, VoidRay);
        var body = p.BoardZone.Single(m => m.Card.Id == VoidRay);
        Check(body.AttackDamage == 3 && body.Health == 2 && body.IsRush && body.HasDivineShield && p.UsedMana == 3,
            "at printed cost 3, Void Ray is a 3/2 Rush Divine Shield minion without the bonus");
        Check(body.AppliedEnchantments == null || !body.AppliedEnchantments.Any(e => e.Card.Id == "SC_783e"),
            "no Prismatic Alignment bonus at non-zero cost");

        // Reduced to 1 Mana (one Construct Pylons): the "costs (0)" clause still does not apply.
        var g2 = NewGame(CardClass.DRUID);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, "SC_755");
        var ray2 = Core2026Proof.Add(p2, VoidRay);
        Check(ray2.Cost == 1, "one Construct Pylons reduces Void Ray to 1 Mana");
        Core2026Proof.PlayEntity(g2, p2, ray2);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == VoidRay);
        Check(body2.AttackDamage == 3 && body2.Health == 2 && p2.UsedMana == 1
            && (body2.AppliedEnchantments == null || !body2.AppliedEnchantments.Any(e => e.Card.Id == "SC_783e")),
            "paying 1 Mana does not trigger the costs-(0) bonus");

        // Reduced to 0 Mana (Photon Cannon's permanent Protoss-minion -1 plus Construct Pylons' next-Protoss-card -2).
        var g3 = NewGame(CardClass.DRUID);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        var victim = Core2026Proof.Summon(o3, Wisp);
        Core2026Proof.Play(g3, p3, "SC_753", victim); // Photon Cannon: kills the 1/1, so Protoss minions cost (1) less this game
        Check(victim.Zone == o3.GraveyardZone, "fixture: Photon Cannon kills the Wisp and grants the permanent Protoss-minion discount");
        Core2026Proof.Play(g3, p3, "SC_755");
        var ray3 = Core2026Proof.Add(p3, VoidRay);
        Check(ray3.Cost == 0, "the permanent -1 plus Construct Pylons' -2 reduce Void Ray to 0 Mana");
        Core2026Proof.PlayEntity(g3, p3, ray3);
        var body3 = p3.BoardZone.Single(m => m.Card.Id == VoidRay);
        Check(body3.AttackDamage == 5 && body3.Health == 4 && p3.UsedMana == 0,
            "paying 0 Mana triggers the Battlecry: +2/+2 (3/2 -> 5/4)");
        Check(body3.AppliedEnchantments.Any(e => e.Card.Id == "SC_783e"), "bonus uses the printed SC_783e Prismatic Alignment enchantment");
    }

    // [SC_760] 3-mana Mage Protoss spell: Deal $5 damage to a minion. Get a random Protoss spell.
    private static void ResonanceCoilCard()
    {
        CheckIdentity(ResonanceCoil, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(ResonanceCoil)[(GameTag)3469] == 1, "SC_760 printed Protoss spell");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var o = p.Opponent;
        var golem = Core2026Proof.Summon(o, WarGolem); // 7/7
        Core2026Proof.Play(g, p, ResonanceCoil, golem);
        Check(golem.Health == 2 && golem.AttackDamage == 7, "Resonance Coil deals 5 damage to the target minion (7/7 -> 7/2)");
        Check(p.HandZone.Count == 1, "a random Protoss spell is added to hand");
        var gift = p.HandZone[0];
        Check(gift.Card.Type == CardType.SPELL && gift.Card[(GameTag)3469] == 1 && gift.Card.Collectible && gift.Card.Id != ResonanceCoil,
            "the gift is a collectible Protoss spell other than Resonance Coil");
        Check(o.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are untouched");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, KoboldGeomancer);
        var golem2 = Core2026Proof.Summon(o2, WarGolem);
        Core2026Proof.Play(g2, p2, ResonanceCoil, golem2);
        Check(golem2.Health == 1, "with Spell Damage +1 Resonance Coil deals 6 damage (7/7 -> 7/1)");
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Type == CardType.SPELL && p2.HandZone[0].Card[(GameTag)3469] == 1,
            "Spell Damage does not change the random Protoss spell gift");
    }

    // [SC_761] 2-mana Rogue Protoss Combo spell: Draw a Protoss minion. Combo: It costs (2) less.
    private static void BlinkCard()
    {
        CheckIdentity(Blink, 2, 0, 0, CardType.SPELL);
        var card = Cards.FromId(Blink);
        Check(card[(GameTag)3469] == 1 && card[GameTag.COMBO] == 1, "SC_761 printed Protoss Combo spell");
        var deck = Enumerable.Repeat(Yeti, 27).Concat(new[] { "SC_760", "SC_783", "SC_783" }).ToArray();
        var g = NewGame(CardClass.ROGUE, playerDeck: deck);
        var p = g.Player1;
        Check(p.HandZone.Count == 0 && p.DeckZone.Count(c => c.Card.Id == "SC_783") == 2 && p.DeckZone.Count(c => c.Card.Id == "SC_760") == 1,
            "fixture: two Protoss minions and one Protoss spell remain in the deck");
        Core2026Proof.Play(g, p, Blink);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "SC_783" && p.HandZone[0].Cost == 3,
            "without Combo, Blink draws a Protoss minion (Void Ray) at its normal cost");
        Check(p.DeckZone.Count(c => c.Card.Id == "SC_760") == 1 && p.DeckZone.Count(c => c.Card.Id == "SC_783") == 1,
            "the Protoss spell stays in the deck and exactly one Protoss minion was drawn");

        // Combo active: the drawn Protoss minion costs (2) less.
        var g2 = NewGame(CardClass.ROGUE, playerDeck: deck);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, Moonfire, o2.Hero);
        Core2026Proof.Play(g2, p2, Blink);
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Id == "SC_783" && p2.HandZone[0].Cost == 1,
            "with Combo active, the drawn Void Ray costs (2) less (3 -> 1)");
        var drawn = p2.HandZone[0];
        Core2026Proof.PlayEntity(g2, p2, drawn);
        Check(p2.UsedMana == 1 && p2.BoardZone.Any(m => m.Card.Id == "SC_783"), "the discounted Protoss minion is paid at 1 Mana");

        // No Protoss minion in the deck: nothing is drawn and there is no fatigue.
        var g3 = NewGame(CardClass.ROGUE);
        var p3 = g3.Player1;
        int deck3 = p3.DeckZone.Count;
        Core2026Proof.Play(g3, p3, Blink);
        Check(p3.HandZone.Count == 0 && p3.DeckZone.Count == deck3 && p3.Hero.Health == 30,
            "with no Protoss minion in the deck Blink draws nothing and does not fatigue");
    }

    // [SC_015] 3-mana multi-class Zerg spell: Draw two Zerg cards. They cost (1) less.
    private static void NydusWormCard()
    {
        CheckIdentity(NydusWorm, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(NydusWorm)[(GameTag)3457] == 1, "SC_015 printed Zerg spell");
        var deck = Enumerable.Repeat(Yeti, 28).Concat(new[] { "SC_008", "SC_010" }).ToArray();
        var g = NewGame(CardClass.WARLOCK, playerDeck: deck);
        var p = g.Player1;
        Check(p.DeckZone.Count(c => c.Card.Id == "SC_008") == 1 && p.DeckZone.Count(c => c.Card.Id == "SC_010") == 1,
            "fixture: Hydralisk and Zergling remain in the deck");
        Core2026Proof.Play(g, p, NydusWorm);
        Check(p.HandZone.Count == 2, "Nydus Worm draws two Zerg cards");
        var hydra = p.HandZone.Single(c => c.Card.Id == "SC_008");
        var zergling = p.HandZone.Single(c => c.Card.Id == "SC_010");
        Check(hydra.Cost == 2 && zergling.Cost == 0, "the drawn Zerg cards cost (1) less (Hydralisk 3 -> 2, Zergling 1 -> 0)");
        Check(p.DeckZone.Count == 24 && p.DeckZone.All(c => c.Card.Id == Yeti), "non-Zerg cards remain in the deck");

        var g2 = NewGame(CardClass.WARLOCK, playerDeck: Enumerable.Repeat(Yeti, 29).Concat(new[] { "SC_008" }).ToArray());
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, NydusWorm);
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Id == "SC_008" && p2.HandZone[0].Cost == 2
            && p2.DeckZone.Count == 25 && p2.Hero.Health == 30,
            "with only one Zerg card in the deck it draws that card and does not fatigue");
    }

    // [SC_008] 3-mana 4/2 Zerg: Battlecry: Deal 2 damage to a random enemy. Repeat for each other Zerg minion you control.
    private static void HydraliskCard()
    {
        CheckIdentity(Hydralisk, 3, 4, 2);
        var card = Cards.FromId(Hydralisk);
        Check(card[(GameTag)3457] == 1 && card[GameTag.BATTLECRY] == 1, "SC_008 printed Zerg Battlecry body");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, Hydralisk);
        var body = p.BoardZone.Single(m => m.Card.Id == Hydralisk);
        Check(body.AttackDamage == 4 && body.Health == 2 && body.Card[(GameTag)3457] == 1, "Hydralisk enters as a 4/2 Zerg");
        Check(o.Hero.Damage == 2 && p.Hero.Damage == 0, "with no other Zerg minion Hydralisk deals 2 damage once (to the only enemy, the hero)");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, "SC_010"); // other friendly Zerg
        Core2026Proof.Summon(p2, Yeti); // friendly non-Zerg
        Core2026Proof.Play(g2, p2, Hydralisk);
        Check(o2.Hero.Damage == 4 && p2.Hero.Damage == 0,
            "one other friendly Zerg minion repeats the 2 damage once (2 hits -> 4 to the only enemy, the hero); the non-Zerg is ignored");

        var g3 = NewGame(CardClass.HUNTER);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        Core2026Proof.Summon(p3, "SC_010");
        Core2026Proof.Summon(p3, "SC_010");
        Core2026Proof.Play(g3, p3, Hydralisk);
        Check(o3.Hero.Damage == 6, "two other friendly Zerg minions repeat the 2 damage twice (3 hits -> 6 to the hero)");

        // An enemy Zerg minion does not count as one of your other Zerg minions.
        var g4 = NewGame(CardClass.HUNTER);
        var p4 = g4.Player1;
        var o4 = p4.Opponent;
        var enemyZerg = Core2026Proof.Summon(o4, "SC_010");
        Core2026Proof.Play(g4, p4, Hydralisk);
        bool oneHitOnHero = o4.Hero.Damage == 2 && enemyZerg.Health == 1 && enemyZerg.Zone == o4.BoardZone;
        bool oneHitOnZerg = o4.Hero.Damage == 0 && enemyZerg.Zone == o4.GraveyardZone;
        Check(oneHitOnHero || oneHitOnZerg, "an enemy Zerg does not add a repeat: only one 2-damage hit is dealt");
    }

    // [GDB_237] + GDB_237t: 5-mana Hunter spell: Summon two 2/5 Beasts with Taunt.
    // Costs (1) less for each card you Discovered this game.
    private static void AlienEncountersCard()
    {
        CheckIdentity(AlienEncounters, 5, 0, 0, CardType.SPELL);
        var token = Cards.FromId("GDB_237t");
        Check(token != null && token.Implemented && !token.Collectible && token.IsRace(Race.BEAST) && token.Taunt && token.ATK == 2 && token.Health == 5,
            "GDB_237t Snacking Scrunguk is registered as a 2/5 Taunt Beast token");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var alien = Core2026Proof.Add(p, AlienEncounters);
        Check(alien.Cost == 5, "with no Discoveries this game, Alien Encounters costs 5");
        Core2026Proof.Play(g, p, "BAR_065"); // Venomous Scorpid: Battlecry: Discover a spell
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "fixture: Venomous Scorpid offers a three-card Discover");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "first Discover pick accepted");
        Check(alien.Cost == 4, "one Discovered card reduces Alien Encounters by (1)");
        Core2026Proof.Play(g, p, "BAR_065");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "fixture: a second Discover is offered");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "second Discover pick accepted");
        Check(alien.Cost == 3, "two Discovered cards reduce Alien Encounters by (2)");
        Core2026Proof.PlayEntity(g, p, alien);
        Check(p.UsedMana == 3, "Alien Encounters is paid at its reduced cost of 3");
        var tokens = p.BoardZone.Where(m => m.Card.Id == "GDB_237t").ToArray();
        Check(tokens.Length == 2 && tokens.All(m => m.AttackDamage == 2 && m.Health == 5 && m[GameTag.TAUNT] == 1 && m.IsRace(Race.BEAST)),
            "Battlecry summons two 2/5 Taunt Beasts alongside the two Venomous Scorpids used to Discover");

        // The opponent's Discoveries do not count for the controller.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.End(g2); // opponent's turn
        Core2026Proof.Play(g2, o2, "BAR_065");
        Check(o2.Choice != null && o2.Choice.Choices.Count == 3, "fixture: opponent Discover offered");
        Check(g2.Process(ChooseTask.Pick(o2, o2.Choice.Choices[0])), "opponent Discover pick accepted");
        var alien2 = Core2026Proof.Add(p2, AlienEncounters);
        Check(alien2.Cost == 5, "the opponent's Discovery does not reduce the controller's Alien Encounters");
    }

    // [GDB_301] 8-mana Mage Fire spell: Fill your hand with random Fire spells. They cost (1).
    private static void SupernovaCard()
    {
        CheckIdentity(Supernova, 8, 0, 0, CardType.SPELL);
        Check(Cards.FromId(Supernova)[GameTag.SPELL_SCHOOL] == 2, "GDB_301 printed Fire spell");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, Supernova);
        Check(p.UsedMana == 8, "Supernova is paid at 8 Mana");
        Check(p.HandZone.Count == 10, "Supernova fills the empty hand with 10 cards");
        var hand = p.HandZone.ToArray();
        Check(hand.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 2 && c.Card.Collectible),
            "every generated card is a collectible Fire spell");
        Check(hand.All(c => c.Cost == 1), "every generated Fire spell costs (1)");
        Check(hand.All(c => c.Card.Id != Supernova), "Supernova itself is not generated");
        Check(p.DeckZone.Count == deckBefore, "Supernova does not draw from or shuffle into the deck");

        // Existing hand cards are kept; only the remaining slots are filled.
        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        Core2026Proof.Add(p2, Yeti);
        Core2026Proof.Add(p2, ArcaneIntellect);
        Core2026Proof.Play(g2, p2, Supernova);
        Check(p2.HandZone.Count == 10, "with 2 existing cards in hand, Supernova fills the remaining 8 slots to 10");
        Check(p2.HandZone.OfType<Minion>().Single().Card.Id == Yeti && p2.HandZone.Any(c => c.Card.Id == ArcaneIntellect),
            "existing hand cards are preserved");
        var added = p2.HandZone.Where(c => c.Card.Id != Yeti && c.Card.Id != ArcaneIntellect && c.Card.Id != Supernova).ToArray();
        Check(added.Length == 8 && added.All(c => c.Cost == 1 && c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 2),
            "the 8 new cards are 1-Cost Fire spells");
    }

    // [GDB_330] 3-mana 5/1 Demon with Lifesteal: Spellburst: Attack a random enemy minion.
    private static void UrzulRagerCard()
    {
        CheckIdentity(UrzulRager, 3, 5, 1);
        var card = Cards.FromId(UrzulRager);
        Check(card.IsRace(Race.DEMON) && card[GameTag.LIFESTEAL] == 1 && card[GameTag.SPELLBURST] == 1,
            "GDB_330 printed Lifesteal/Spellburst Demon");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var enemy = Core2026Proof.Summon(o, Yeti); // 4/5
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, UrzulRager);
        var rager = p.BoardZone.Single(m => m.Card.Id == UrzulRager);
        Check(rager.AttackDamage == 5 && rager.Health == 1 && rager[GameTag.SPELLBURST] == 1 && p.Hero.Health == 25,
            "Ur'zul Rager enters as a 5/1 with Spellburst while the hero is at 25 Health");
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(enemy.Zone == o.GraveyardZone, "Spellburst attacks the only enemy minion: 5 Attack kills the 4/5 Yeti");
        Check(rager.Zone == p.GraveyardZone && rager[GameTag.SPELLBURST] == 0,
            "the Yeti's 4 retaliation kills the 1-Health Rager and Spellburst is spent");
        Check(p.Hero.Health == 30 && p.Hero.Damage == 0 && o.Hero.Damage == 0,
            "Lifesteal from the attack restores 5 Health to the controller's hero");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, UrzulRager);
        var rager2 = p2.BoardZone.Single(m => m.Card.Id == UrzulRager);
        Core2026Proof.Play(g2, p2, ArcaneIntellect);
        Check(rager2.Zone == p2.BoardZone && rager2.Health == 1 && rager2[GameTag.SPELLBURST] == 0 && o2.Hero.Damage == 0,
            "with no enemy minion the Spellburst is spent without attacking");
    }

    // [GDB_230] + GDB_230e: 4-mana 7/2: Immune while attacking. At the end of EACH turn, swap Attack and Health.
    private static void StalwartAvengerCard()
    {
        CheckIdentity(StalwartAvenger, 4, 7, 2);
        var card = Cards.FromId(StalwartAvenger);
        Check(card[GameTag.IMMUNE_WHILE_ATTACKING] == 1 && card[GameTag.TRIGGER_VISUAL] == 1,
            "GDB_230 printed Immune while attacking and an end-of-each-turn trigger");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var enemy = Core2026Proof.Summon(o, Yeti); // 4/5
        Core2026Proof.Play(g, p, StalwartAvenger);
        var body = p.BoardZone.Single(m => m.Card.Id == StalwartAvenger);
        Check(body.AttackDamage == 7 && body.Health == 2, "Stalwart Avenger enters as a 7/2");
        Core2026Proof.Attack(g, body, enemy);
        Check(enemy.Zone == o.GraveyardZone, "its 7 Attack kills the enemy 4/5 Yeti");
        Check(body.Zone == p.BoardZone && body.AttackDamage == 7 && body.Health == 2,
            "Immune while attacking prevents all retaliation damage");
        Core2026Proof.End(g);
        Check(body.AttackDamage == 2 && body.Health == 7 && body.Zone == p.BoardZone,
            "at the end of the controller's turn the stats swap (7/2 -> 2/7)");
        Core2026Proof.End(g);
        Check(body.AttackDamage == 7 && body.Health == 2 && g.CurrentPlayer == p,
            "at the end of the opponent's turn the stats swap back (2/7 -> 7/2)");
    }

    // [GDB_878] + GDB_878e: 2-mana 2/1 Murloc: Battlecry: Give your other Murlocs "Deathrattle: Draw a card."
    private static void BraingillCard()
    {
        CheckIdentity(Braingill, 2, 2, 1);
        var card = Cards.FromId(Braingill);
        Check(card.IsRace(Race.MURLOC) && card[GameTag.BATTLECRY] == 1, "GDB_878 printed Murloc Battlecry");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var o = p.Opponent;
        var murloc1 = Core2026Proof.Summon(p, "CS2_168"); // Murloc Raider 2/1
        var murloc2 = Core2026Proof.Summon(p, "CS2_168");
        var yeti = Core2026Proof.Summon(p, Yeti);
        var enemyMurloc = Core2026Proof.Summon(o, "CS2_168");
        Check(murloc1.Card.IsRace(Race.MURLOC) && !yeti.Card.IsRace(Race.MURLOC),
            "fixture: two friendly Murlocs, a Yeti and an enemy Murloc");
        Core2026Proof.Play(g, p, Braingill);
        var braingill = p.BoardZone.Single(m => m.Card.Id == Braingill);
        Check(murloc1.AppliedEnchantments != null && murloc1.AppliedEnchantments.Any(e => e.Card.Id == "GDB_878e")
            && murloc2.AppliedEnchantments != null && murloc2.AppliedEnchantments.Any(e => e.Card.Id == "GDB_878e"),
            "both other friendly Murlocs receive GDB_878e MRGLGIGA BRAIN");
        Check(braingill.AppliedEnchantments == null || !braingill.AppliedEnchantments.Any(e => e.Card.Id == "GDB_878e"),
            "Braingill does not enchant itself");
        Check(yeti.AppliedEnchantments == null || !yeti.AppliedEnchantments.Any(e => e.Card.Id == "GDB_878e"),
            "non-Murloc friendly minions are untouched");
        Check(enemyMurloc.AppliedEnchantments == null || !enemyMurloc.AppliedEnchantments.Any(e => e.Card.Id == "GDB_878e"),
            "enemy Murlocs are untouched");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Kill(g, murloc1);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deckBefore - 1,
            "when an enchanted Murloc dies its granted Deathrattle draws a card");
        Core2026Proof.Kill(g, murloc2);
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2,
            "the second enchanted Murloc also draws a card on death");
        Core2026Proof.Kill(g, yeti);
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2, "a non-Murloc dying draws nothing");
        Core2026Proof.Kill(g, braingill);
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2,
            "Braingill itself has no granted Deathrattle and draws nothing");
        Core2026Proof.Kill(g, enemyMurloc);
        Check(p.HandZone.Count == 2, "the enemy Murloc's death does not draw for the controller");
    }

    // [GDB_123] 1-mana Warlock Shadow spell, repeatable this turn: Get a random Demon. Reduce its Cost by (2).
    private static void AbductionRayCard()
    {
        CheckIdentity(AbductionRay, 1, 0, 0, CardType.SPELL);
        var card = Cards.FromId(AbductionRay);
        Check(card[GameTag.NON_KEYWORD_ECHO] == 1 && card[GameTag.SPELL_SCHOOL] == 6, "GDB_123 printed repeatable Shadow spell");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, AbductionRay);
        Check(p.HandZone.Count == 2, "after the first cast the hand holds a Demon and a repeatable copy of Abduction Ray");
        var echo = p.HandZone.Single(c => c.Card.Id == AbductionRay);
        Check(echo.Cost == 1, "the repeatable copy keeps its printed Cost of 1");
        var demon1 = p.HandZone.Single(c => c.Card.Id != AbductionRay);
        Check(demon1.Card.Type == CardType.MINION && demon1.Card.IsRace(Race.DEMON) && demon1.Card.Collectible,
            "the first obtained card is a collectible Demon minion");
        Check(demon1.Cost == Math.Max(0, demon1.Card.Cost - 2), "the obtained Demon's Cost is reduced by (2)");
        Core2026Proof.PlayEntity(g, p, echo);
        Check(p.HandZone.Count == 3, "casting the repeatable copy repeats the effect: a second Demon and another repeatable copy");
        Check(p.HandZone.Count(c => c.Card.Id == AbductionRay) == 1 && p.HandZone.Count(c => c.Card.Id != AbductionRay) == 2,
            "two Demons and one repeatable copy are in hand");
        var demons = p.HandZone.Where(c => c.Card.Id != AbductionRay).ToArray();
        Check(demons.All(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DEMON) && c.Cost == Math.Max(0, c.Card.Cost - 2)),
            "each obtained Demon is a Demon minion costing (2) less");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id != AbductionRay),
            "the repeatable copy is discarded at the end of the turn; both Demons remain");
    }

    // [GDB_132] 3-mana 4/2 Demon: Battlecry: Deal 2 damage to an enemy minion. If it dies, Discover a Demon.
    private static void RelentlessWrathguardCard()
    {
        CheckIdentity(RelentlessWrathguard, 3, 4, 2);
        var card = Cards.FromId(RelentlessWrathguard);
        Check(card.IsRace(Race.DEMON) && card[GameTag.BATTLECRY] == 1, "GDB_132 printed Demon Battlecry");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti); // 4/5
        Core2026Proof.Play(g, p, RelentlessWrathguard, yeti);
        var body = p.BoardZone.Single(m => m.Card.Id == RelentlessWrathguard);
        Check(body.AttackDamage == 4 && body.Health == 2, "Relentless Wrathguard enters as a 4/2");
        Check(yeti.Health == 3 && yeti.Zone == o.BoardZone, "Battlecry deals 2 damage to the targeted enemy minion (4/5 -> 4/3)");
        Check(p.Choice == null, "a surviving target does not offer a Discover");

        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var wisp = Core2026Proof.Summon(o2, Wisp); // 1/1
        Core2026Proof.Play(g2, p2, RelentlessWrathguard, wisp);
        Check(wisp.Zone == o2.GraveyardZone, "Battlecry deals 2 damage to the targeted 1/1, killing it");
        Check(p2.Choice != null && p2.Choice.Choices.Count == 3, "when the target dies, a three-card Demon Discover is offered");
        var offers = p2.Choice.Choices.Select(id => g2.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Collectible),
            "every Discover offer is a collectible Demon minion");
        Check(g2.Process(ChooseTask.Pick(p2, p2.Choice.Choices[0])), "Demon Discover pick accepted");
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Type == CardType.MINION && p2.HandZone[0].Card.IsRace(Race.DEMON),
            "the chosen Demon is added to hand");
    }

    // [GDB_303] 3-mana 3/4 Elemental: Battlecry: Shuffle 5 random Fire spells into your deck. They cost (2) less.
    private static void BlasteroidCard()
    {
        CheckIdentity(Blasteroid, 3, 3, 4);
        var card = Cards.FromId(Blasteroid);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_303 printed Elemental Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, Blasteroid);
        Check(p.UsedMana == 3, "Blasteroid is paid at 3 Mana");
        Check(p.DeckZone.Count == deckBefore + 5, "Battlecry shuffles 5 cards into the deck");
        var added = p.DeckZone.Where(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 2).ToArray();
        Check(added.Length == 5 && added.All(c => c.Card.Collectible && c.Cost == Math.Max(0, c.Card.Cost - 2)),
            "the 5 added cards are collectible Fire spells, each costing (2) less");
        var probe = added[0];
        int printed = probe.Card.Cost;
        DrawFromDeck(g, p, probe);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == probe.Card.Id && p.HandZone[0].Cost == Math.Max(0, printed - 2),
            "drawing one of them keeps the (2)-less cost in hand");
    }

    // [GDB_302] 3-mana 3/1 Elemental: Battlecry: Destroy the top 3 cards of your deck.
    // Any Fire spells or Elementals are drawn instead.
    private static void BlazingAccretionCard()
    {
        CheckIdentity(BlazingAccretion, 3, 3, 1);
        var card = Cards.FromId(BlazingAccretion);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 1, "GDB_302 printed Elemental Battlecry");
        var deck = new[] { Yeti, Yeti, Yeti, Yeti, "CS2_029", "CS2_042", Yeti }.Concat(Enumerable.Repeat(Yeti, 23)).ToArray();
        var g = NewGame(CardClass.MAGE, playerDeck: deck);
        var p = g.Player1;
        var o = p.Opponent;
        Check(p.DeckZone.Count == 26 && p.DeckZone.TopCard.Card.Id == "CS2_029",
            "fixture: Fireball sits on top of the deck after the opening hand");
        Core2026Proof.Play(g, p, BlazingAccretion);
        Check(p.HandZone.Any(c => c.Card.Id == "CS2_029") && p.HandZone.Any(c => c.Card.Id == "CS2_042"),
            "the top Fire spell (Fireball) and Elemental minion (Fire Elemental) are drawn instead of destroyed");
        Check(p.GraveyardZone.Count == 1 && p.GraveyardZone.Count(c => c.Card.Id == Yeti) == 1,
            "the third top card (a Yeti) is destroyed and moved to the graveyard");
        Check(p.DeckZone.Count == 23 && p.DeckZone.All(c => c.Card.Id == Yeti),
            "3 cards left the deck: 2 drawn to hand and 1 destroyed");
        Check(o.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are unaffected");
    }

    // [SC_002] + SC_002e + SC_002e2: 3-mana 4/2 Zerg: Deathrattle: Your Zerg minions have +1 Attack for the rest of the game.
    private static void InfestorCard()
    {
        CheckIdentity(Infestor, 3, 4, 2);
        var card = Cards.FromId(Infestor);
        Check(card.Deathrattle && card[(GameTag)3457] == 1 && card[GameTag.BATTLECRY] == 0, "SC_002 printed Zerg Deathrattle body");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var zerg1 = Core2026Proof.Summon(p, "SC_010"); // 1/1 Zerg
        var yeti = Core2026Proof.Summon(p, Yeti);
        var enemyZerg = Core2026Proof.Summon(o, "SC_010");
        Core2026Proof.Play(g, p, Infestor);
        var infestor = p.BoardZone.Single(m => m.Card.Id == Infestor);
        Check(infestor.AttackDamage == 4 && infestor.Health == 2, "Infestor enters as a 4/2");
        Check(zerg1.AttackDamage == 1 && yeti.AttackDamage == 4 && enemyZerg.AttackDamage == 1,
            "no Zerg attack buff applies while Infestor is alive");
        Core2026Proof.Kill(g, infestor);
        Check(zerg1.AttackDamage == 2 && zerg1.Zone == p.BoardZone,
            "Infestor Deathrattle gives friendly Zerg minions +1 Attack (1 -> 2)");
        Check(zerg1.AppliedEnchantments != null && zerg1.AppliedEnchantments.Any(e => e.Card.Id == "SC_002e2"),
            "the buff is carried by SC_002e2 For the Swarm!");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Zerg friendly minions are untouched");
        Check(enemyZerg.AttackDamage == 1, "enemy Zerg minions are not buffed");
        var zerg2 = Core2026Proof.Summon(p, "SC_010");
        Check(zerg2.AttackDamage == 2, "a friendly Zerg minion summoned later also has +1 Attack");
        var yeti2 = Core2026Proof.Summon(p, Yeti);
        Check(yeti2.AttackDamage == 4, "a non-Zerg minion summoned later stays at 4 Attack");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && zerg1.AttackDamage == 2 && zerg2.AttackDamage == 2,
            "the Zerg +1 Attack aura persists across turns (rest of the game)");
        Core2026Proof.Play(g, p, Infestor);
        var infestor2 = p.BoardZone.Single(m => m.Card.Id == Infestor);
        Core2026Proof.Kill(g, infestor2);
        Check(zerg1.AttackDamage == 3 && zerg2.AttackDamage == 3 && yeti.AttackDamage == 4,
            "a second Infestor stacks another +1 Attack on friendly Zerg only");
    }

    // [SC_009] 4-mana 2/6 Zerg: After a friendly minion attacks, deal 1 damage to a random enemy (or 2 if it is a Zerg).
    private static void LurkerCard()
    {
        CheckIdentity(Lurker, 4, 2, 6);
        var card = Cards.FromId(Lurker);
        Check(card[(GameTag)3457] == 1 && card[GameTag.TRIGGER_VISUAL] == 1, "SC_009 printed Zerg attack-trigger body");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, Lurker);
        var lurker = p.BoardZone.Single(m => m.Card.Id == Lurker);
        Check(lurker.AttackDamage == 2 && lurker.Health == 6, "Lurker enters as a 2/6 Zerg");
        var zergling = Core2026Proof.Summon(p, "SC_010");
        var yeti = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Attack(g, zergling, o.Hero);
        Check(o.Hero.Damage == 3,
            "after a friendly Zerg (Zergling) attacks, Lurker deals 2 to the only enemy, the hero (1 + 2 = 3)");
        Core2026Proof.Attack(g, yeti, o.Hero);
        Check(o.Hero.Damage == 8,
            "after a non-Zerg friendly minion (Yeti) attacks, Lurker deals 1 to the enemy hero (3 + 4 + 1 = 8)");
        Check(lurker.Zone == p.BoardZone && lurker.Health == 6 && p.Hero.Damage == 0,
            "Lurker itself is not damaged by its own trigger");
    }

    // [SC_012] + SC_012e: 2-mana 2/2 Zerg: When you draw this, get a copy of it.
    // Battlecry: If you control another Zerg minion, gain +1/+2.
    private static void RoachCard()
    {
        CheckIdentity(Roach, 2, 2, 2);
        var card = Cards.FromId(Roach);
        Check(card[(GameTag)3457] == 1 && card[GameTag.BATTLECRY] == 1 && !card.Deathrattle, "SC_012 printed Zerg Battlecry body");
        var deck = Enumerable.Repeat(Yeti, 29).Concat(new[] { Roach }).ToArray();
        var g = NewGame(CardClass.HUNTER, playerDeck: deck);
        var p = g.Player1;
        Check(p.HandZone.Count == 0 && p.DeckZone.Count(c => c.Card.Id == Roach) == 1, "fixture: Roach is in the deck");
        DrawFromDeck(g, p, p.DeckZone.Single(c => c.Card.Id == Roach));
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Roach),
            "drawing Roach puts the drawn card and a copy of it into hand");
        Check(p.HandZone.All(c => ((Minion)c).AttackDamage == 2 && ((Minion)c).Health == 2), "both are fresh 2/2 Roaches");
        Check(p.HandZone[0].Id != p.HandZone[1].Id, "the hand copy is a separate entity from the drawn card");
        var firstCard = p.HandZone[0];
        Core2026Proof.PlayEntity(g, p, firstCard);
        var first = p.BoardZone.Single(m => m.Card.Id == Roach);
        Check(first.AttackDamage == 2 && first.Health == 2 && first.AppliedEnchantments == null,
            "with no other Zerg minion, Roach enters as a plain 2/2");
        var secondCard = p.HandZone[0];
        Core2026Proof.PlayEntity(g, p, secondCard);
        var second = p.BoardZone.Where(m => m.Card.Id == Roach).OrderBy(m => m.OrderOfPlay).Last();
        Check(second.AttackDamage == 3 && second.Health == 4 && second.AppliedEnchantments != null
            && second.AppliedEnchantments.Any(e => e.Card.Id == "SC_012e"),
            "with another friendly Zerg (the first Roach), the second Roach gains +1/+2 (2/2 -> 3/4)");

        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(o2, "SC_010");
        Core2026Proof.Play(g2, p2, Roach);
        var lone = p2.BoardZone.Single(m => m.Card.Id == Roach);
        Check(lone.AttackDamage == 2 && lone.Health == 2, "an enemy Zerg minion does not count as another friendly Zerg");
    }

    // [SC_762] 12-mana 10/10 Protoss with Taunt: Battlecry and Deathrattle: Get two random Protoss minions.
    private static void MothershipCard()
    {
        CheckIdentity(Mothership, 12, 10, 10);
        var card = Cards.FromId(Mothership);
        Check(card.Taunt && card.Deathrattle && card[GameTag.BATTLECRY] == 1 && card[(GameTag)3469] == 1,
            "SC_762 printed Taunt Protoss Battlecry/Deathrattle body");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var mother = Core2026Proof.Add(p, Mothership);
        p.BaseMana = 12;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == mother.Id);
        Check(task != null && g.Process(task), "Mothership play accepted at 12 Mana");
        Check(p.UsedMana == 12, "Mothership is paid at 12 Mana");
        var body = p.BoardZone.Single(m => m.Card.Id == Mothership);
        Check(body.AttackDamage == 10 && body.Health == 10 && body[GameTag.TAUNT] == 1, "Mothership enters as a 10/10 with Taunt");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Type == CardType.MINION && c.Card[(GameTag)3469] == 1
            && c.Card.Collectible && c.Card.Id != Mothership),
            "Battlecry adds two random collectible Protoss minions to hand (not Mothership itself)");
        Core2026Proof.Kill(g, body);
        Check(p.HandZone.Count == 4 && p.HandZone.All(c => c.Card.Type == CardType.MINION && c.Card[(GameTag)3469] == 1
            && c.Card.Collectible && c.Card.Id != Mothership),
            "Deathrattle adds two more random collectible Protoss minions to hand");
    }

    // [GDB_106] 2-mana 3/2: Spellburst: Trigger a random friendly minion's Deathrattle.
    private static void GuidingFigureCard()
    {
        CheckIdentity(GuidingFigure, 2, 3, 2);
        var card = Cards.FromId(GuidingFigure);
        Check(card[GameTag.SPELLBURST] == 1 && card[(GameTag)3568] == 1 && card[GameTag.BATTLECRY] == 0,
            "GDB_106 printed Spellburst Starship Piece body");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var crystal = Core2026Proof.Summon(p, "GDB_100"); // Arkonite Defense Crystal 3/4 Taunt, Deathrattle: Gain 4 Armor
        Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Play(g, p, GuidingFigure);
        var figure = p.BoardZone.Single(m => m.Card.Id == GuidingFigure);
        Check(figure.AttackDamage == 3 && figure.Health == 2 && figure[GameTag.SPELLBURST] == 1,
            "Guiding Figure enters as a 3/2 with Spellburst");
        Check(p.Hero.Armor == 0, "no Armor before the Spellburst");
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(p.Hero.Armor == 4, "Spellburst triggers the only friendly Deathrattle (Arkonite Defense Crystal: gain 4 Armor)");
        Check(crystal.Zone == p.BoardZone && crystal.Health == 4 && figure.Zone == p.BoardZone && figure[GameTag.SPELLBURST] == 0,
            "the Deathrattle is triggered without killing the minion and the Spellburst is spent");
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(p.Hero.Armor == 4, "a second spell does not trigger the spent Spellburst");

        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        Core2026Proof.Summon(p2, Yeti);
        Core2026Proof.Play(g2, p2, GuidingFigure);
        var figure2 = p2.BoardZone.Single(m => m.Card.Id == GuidingFigure);
        Core2026Proof.Play(g2, p2, ArcaneIntellect);
        Check(p2.Hero.Armor == 0 && figure2[GameTag.SPELLBURST] == 0,
            "with no friendly minion holding a Deathrattle the Spellburst is spent and does nothing");
    }

    // [GDB_443] 7-mana 5/5: Battlecry: Discover a spell from your deck. Reduce its Cost by (5).
    private static void CosmonautCard()
    {
        CheckIdentity(Cosmonaut, 7, 5, 5);
        var card = Cards.FromId(Cosmonaut);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_443 printed Draenei Battlecry");
        var spells = new[] { "CS2_029", "CS2_023", "CS2_024", "CS2_025" };
        var deck = Enumerable.Repeat(Yeti, 26).Concat(spells).ToArray();
        var g = NewGame(CardClass.SHAMAN, playerDeck: deck);
        var p = g.Player1;
        Check(p.DeckZone.Count == 26 && spells.All(id => p.DeckZone.Any(c => c.Card.Id == id)),
            "fixture: four spells and Yetis remain in the deck");
        Core2026Proof.Play(g, p, Cosmonaut);
        var body = p.BoardZone.Single(m => m.Card.Id == Cosmonaut);
        Check(body.AttackDamage == 5 && body.Health == 5 && p.UsedMana == 7, "Cosmonaut enters as a 5/5 for 7 Mana");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Battlecry offers a three-spell Discover from the deck");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && spells.Contains(c.Id)),
            "every offer is one of the spells actually in the deck");
        var pickedId = p.Choice.Choices[0];
        var pickedCard = g.IdEntityDic[pickedId].Card;
        // The Discover is a suspendable recipe: its answer is submitted through the public pending-decision API.
        var decision = g.GetPendingDecisions().SingleOrDefault(d => d.Kind == DecisionKind.SuspendedEffect && d.ControllerId == p.Id);
        Check(decision != null && decision.Options.Count == 3 && decision.Options.Any(o => o.EntityId == pickedId),
            "the deck Discover is exposed as a pending suspended-effect decision with three options");
        Check(g.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, new[] { pickedId }), out var answerError),
            "spell Discover pick accepted" + (answerError ?? ""));
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == pickedCard.Id, "the chosen spell is drawn into hand");
        Check(p.HandZone[0].Cost == Math.Max(0, pickedCard.Cost - 5), "the discovered spell's Cost is reduced by (5)");
        Check(p.DeckZone.Count == 25 && p.DeckZone.Count(c => c.Card.Id == pickedCard.Id) == spells.Count(id => id == pickedCard.Id) - 1,
            "the chosen physical spell left the deck (it is not duplicated)");

        // A 7-Cost spell proves the full (5) discount on a single-spell deck: 7 -> 2.
        var g2 = NewGame(CardClass.SHAMAN, playerDeck: Enumerable.Repeat(Yeti, 29).Concat(new[] { "CS2_032" }).ToArray());
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, Cosmonaut);
        Check(p2.Choice != null && p2.Choice.Choices.Count >= 1, "a deck with one spell still offers that spell");
        var choice2 = p2.Choice.Choices[0];
        var decision2 = g2.GetPendingDecisions().Single(d => d.Kind == DecisionKind.SuspendedEffect && d.ControllerId == p2.Id);
        Check(g2.TryAnswer(new DecisionAnswer(decision2.Id, decision2.ControllerId, new[] { choice2 }), out var answerError2),
            "Flamestrike Discover pick accepted" + (answerError2 ?? ""));
        Check(p2.HandZone.Count == 1 && p2.HandZone[0].Card.Id == "CS2_032" && p2.HandZone[0].Cost == 2,
            "the 7-Cost Flamestrike is drawn and costs (5) less -> 2 Mana");

        var g3 = NewGame(CardClass.SHAMAN);
        var p3 = g3.Player1;
        int deck3 = p3.DeckZone.Count;
        Core2026Proof.Play(g3, p3, Cosmonaut);
        Check(p3.Choice == null && p3.HandZone.Count == 0 && p3.DeckZone.Count == deck3 && p3.Hero.Health == 30,
            "with no spell in the deck no Discover is offered and nothing is drawn or fatigued");
    }

    // [GDB_874] + GDB_874e: 2-mana 2/2 Draenei: Battlecry: At the start of your next turn, Discover a spell.
    private static void AstrobiologistCard()
    {
        CheckIdentity(Astrobiologist, 2, 2, 2);
        var card = Cards.FromId(Astrobiologist);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_874 printed Draenei Battlecry");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, Astrobiologist);
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == Astrobiologist, "Astrobiologist enters as a 2/2");
        Check(p.AppliedEnchantments != null && p.AppliedEnchantments.Any(e => e.Card.Id == "GDB_874e"),
            "the printed GDB_874e next-turn timer is attached to the controller");
        Check(p.Choice == null && p.HandZone.Count == 0, "no Discover happens immediately");
        Core2026Proof.End(g);
        Check(p.Choice == null && p.HandZone.Count == 0, "no Discover happens during the opponent's turn");
        Core2026Proof.End(g);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "at the start of the controller's next turn a three-card Discover is offered");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL), "every Discover offer is a spell");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Discover pick accepted");
        Check(p.Choice == null && p.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 1,
            "the chosen spell is added to hand (alongside the normal turn-start draw)");
        Check(p.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 1, "after answering, exactly one discovered spell is in hand");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.Choice == null && p.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 1,
            "the Discover does not repeat on later turns");
    }

    // [GDB_456] 2-mana Mage Fire spell: Deal $4 damage to a random enemy.
    // If you played an Elemental last turn, choose the target.
    private static void SpontaneousCombustionCard()
    {
        CheckIdentity(SpontaneousCombustion, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(SpontaneousCombustion)[GameTag.SPELL_SCHOOL] == 2, "GDB_456 printed Fire spell");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti); // 4/5
        var wisp = Core2026Proof.Summon(o, Wisp); // 1/1
        var spell = Core2026Proof.Add(p, SpontaneousCombustion);
        var options = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id).ToArray();
        Check(options.Any(t => t.Target == null), "without an Elemental last turn, Spontaneous Combustion is offered without a target");
        Check(!options.Any(t => t.Target != null), "without an Elemental last turn, no target is offered");
        Core2026Proof.PlayEntity(g, p, spell);
        bool onlyHero = o.Hero.Damage == 4 && yeti.Health == 5 && wisp.Health == 1 && wisp.Zone == o.BoardZone;
        bool onlyYeti = o.Hero.Damage == 0 && yeti.Health == 1 && yeti.Zone == o.BoardZone && wisp.Health == 1;
        bool onlyWisp = o.Hero.Damage == 0 && yeti.Health == 5 && wisp.Zone == o.GraveyardZone;
        Check(onlyHero || onlyYeti || onlyWisp, "without the Elemental bonus, one random enemy (hero, Yeti or Wisp) takes all 4 damage");
        Check(p.Hero.Damage == 0, "the controller's hero is never hit");

        // Elemental played last turn: the spell must be given a chosen enemy target.
        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var enemyYeti = Core2026Proof.Summon(o2, Yeti);
        var enemyWisp = Core2026Proof.Summon(o2, Wisp);
        Core2026Proof.Play(g2, p2, Blasteroid); // 3-mana 3/4 Mage Elemental
        var ownElemental = p2.BoardZone.Single(m => m.Card.Id == Blasteroid);
        Check(ownElemental.Card.IsRace(Race.ELEMENTAL), "fixture: an Elemental (Blasteroid) was played this turn");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        var spell2 = Core2026Proof.Add(p2, SpontaneousCombustion);
        var options2 = p2.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell2.Id).ToArray();
        Check(options2.Any(t => t.Target?.Id == enemyYeti.Id) && options2.Any(t => t.Target?.Id == o2.Hero.Id),
            "after playing an Elemental last turn, enemy minions and the enemy hero are offered as targets");
        Check(!options2.Any(t => t.Target == null) && !options2.Any(t => t.Target?.Id == ownElemental.Id),
            "the target is required and restricted to enemies");
        Core2026Proof.PlayEntity(g2, p2, spell2, enemyYeti);
        Check(enemyYeti.Health == 1 && enemyWisp.Health == 1 && o2.Hero.Damage == 0 && p2.Hero.Damage == 0,
            "the chosen enemy Yeti takes the 4 damage; other enemies and heroes are untouched");
    }

    // [GDB_882] + GDB_882t + GDB_882e: 5-mana Druid Arcane spell: Summon three 2/3 Elementals with Taunt.
    // If your board is full, give your minions +1/+1.
    private static void CosmicPhenomenonCard()
    {
        CheckIdentity(CosmicPhenomenon, 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId(CosmicPhenomenon)[GameTag.SPELL_SCHOOL] == 1, "GDB_882 printed Arcane spell");
        var tokenCard = Cards.FromId("GDB_882t");
        Check(tokenCard != null && tokenCard.Implemented && !tokenCard.Collectible && tokenCard.IsRace(Race.ELEMENTAL)
            && tokenCard.Taunt && tokenCard.ATK == 2 && tokenCard.Health == 3,
            "GDB_882t Living Pulsar is registered as a 2/3 Taunt Elemental token");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, CosmicPhenomenon);
        Check(p.BoardZone.Count == 3 && p.BoardZone.All(m => m.Card.Id == "GDB_882t" && m.AttackDamage == 2 && m.Health == 3
            && m[GameTag.TAUNT] == 1 && m.IsRace(Race.ELEMENTAL)), "Cosmic Phenomenon summons three 2/3 Taunt Elementals");
        Check(p.BoardZone.All(m => m.AppliedEnchantments == null || !m.AppliedEnchantments.Any(e => e.Card.Id == "GDB_882e")),
            "a non-full board (3/7) does not grant Phenomenal +1/+1");

        var g2 = NewGame(CardClass.DRUID);
        var p2 = g2.Player1;
        var existing = Enumerable.Range(0, 4).Select(_ => Core2026Proof.Summon(p2, Yeti)).ToArray();
        Core2026Proof.Play(g2, p2, CosmicPhenomenon);
        Check(p2.BoardZone.Count == 7 && p2.BoardZone.Count(m => m.Card.Id == "GDB_882t") == 3,
            "with 4 friendly minions the spell fills the board to 7 with three Living Pulsars");
        var tokens = p2.BoardZone.Where(m => m.Card.Id == "GDB_882t").ToArray();
        Check(tokens.All(m => m.AttackDamage == 3 && m.Health == 4 && m.AppliedEnchantments.Any(e => e.Card.Id == "GDB_882e")),
            "the 2/3 tokens become 3/4 with GDB_882e when the board is full");
        Check(existing.All(m => m.AttackDamage == 5 && m.Health == 6 && m.AppliedEnchantments.Any(e => e.Card.Id == "GDB_882e")),
            "existing friendly minions (4/5 Yetis) also gain +1/+1 -> 5/6");

        var g3 = NewGame(CardClass.DRUID);
        var p3 = g3.Player1;
        Enumerable.Range(0, 5).Select(_ => Core2026Proof.Summon(p3, Yeti)).ToArray();
        Core2026Proof.Play(g3, p3, CosmicPhenomenon);
        Check(p3.BoardZone.Count == 7 && p3.BoardZone.Count(m => m.Card.Id == "GDB_882t") == 2,
            "with 5 friendly minions only 2 Living Pulsars fit, filling the board to 7");
        Check(p3.BoardZone.All(m => m.AppliedEnchantments != null && m.AppliedEnchantments.Any(e => e.Card.Id == "GDB_882e")),
            "a board that becomes full after the summons grants all friendly minions +1/+1");

        var g4 = NewGame(CardClass.DRUID);
        var p4 = g4.Player1;
        Enumerable.Range(0, 7).Select(_ => Core2026Proof.Summon(p4, Wisp)).ToArray();
        Core2026Proof.Play(g4, p4, CosmicPhenomenon);
        Check(p4.BoardZone.Count == 7 && p4.BoardZone.All(m => m.Card.Id == Wisp && m.AttackDamage == 2 && m.Health == 2
            && m.AppliedEnchantments.Any(e => e.Card.Id == "GDB_882e")),
            "an already full board summons nothing and gives all 7 minions +1/+1");
    }

    // [SC_023] 2-mana 1/6 Zerg: Taunt. Can't attack. Has +3 Attack if you control a location.
    private static void SpineCrawlerCard()
    {
        CheckIdentity(SpineCrawler, 2, 1, 6);
        var card = Cards.FromId(SpineCrawler);
        Check(card.Taunt && card[(GameTag)3457] == 1 && card[GameTag.CANT_ATTACK] == 1,
            "SC_023 printed Zerg Taunt with Can't attack");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Play(g, p, SpineCrawler);
        var crawler = p.BoardZone.Single(m => m.Card.Id == SpineCrawler);
        Check(crawler.AttackDamage == 1 && crawler.Health == 6 && crawler[GameTag.TAUNT] == 1,
            "Spine Crawler enters as a 1/6 Taunt");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == crawler.Id),
            "Can't attack: there is no attack option for Spine Crawler");
        Check(yeti.AttackDamage == 4, "other friendly minions are not buffed");
        Core2026Proof.Play(g, p, "SC_000"); // Spawning Pool: 1-mana 2-Durability Location
        var locations = p.BoardZone.GetLocations();
        Check(locations.Length == 1 && locations[0].Card.Id == "SC_000", "a friendly Spawning Pool Location is in play");
        Check(crawler.AttackDamage == 4 && yeti.AttackDamage == 4,
            "while controlling a location, Spine Crawler has +3 Attack (1 -> 4); other minions are unaffected");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == crawler.Id),
            "the +3 Attack does not remove Can't attack");
        locations[0].Destroy();
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.GetLocations().Length == 0 && crawler.AttackDamage == 1 && yeti.AttackDamage == 4,
            "when the location is destroyed, Spine Crawler returns to 1 Attack");
    }

    // [GDB_477] 8-mana 8/8 Legendary: Battlecry: Destroy both players' decks EXCEPT the 8 highest Cost cards in each.
    private static void EightHandsCard()
    {
        CheckIdentity(EightHands, 8, 8, 8);
        var card = Cards.FromId(EightHands);
        Check(card[GameTag.BATTLECRY] == 1 && card[GameTag.ELITE] == 1, "GDB_477 printed Legendary Battlecry body");
        var pDeck = new[] { Yeti, Yeti, Yeti, Yeti }.Concat(Enumerable.Repeat(Wisp, 16)).Concat(Enumerable.Repeat(WarGolem, 10)).ToArray();
        var g = NewGame(CardClass.DEATHKNIGHT, playerDeck: pDeck);
        var p = g.Player1;
        var o = p.Opponent;
        int pDeckBefore = p.DeckZone.Count;
        int oDeckBefore = o.DeckZone.Count;
        Check(pDeckBefore == 26 && p.DeckZone.Count(c => c.Card.Id == Wisp) == 16 && p.DeckZone.Count(c => c.Card.Id == WarGolem) == 10,
            "fixture: controller deck is 16 Wisps + 10 War Golems after the opening hand");
        Check(o.DeckZone.All(c => c.Card.Id == Yeti) && oDeckBefore >= 24, "fixture: opponent deck is all Yetis");
        Core2026Proof.Play(g, p, EightHands);
        Check(p.DeckZone.Count == 8 && p.DeckZone.All(c => c.Card.Id == WarGolem && c.Cost == 7),
            "only the 8 highest-Cost cards (War Golems) remain in the controller's deck");
        Check(p.GraveyardZone.Count == pDeckBefore - 8 && p.GraveyardZone.Count(c => c.Card.Id == Wisp) == 16
            && p.GraveyardZone.Count(c => c.Card.Id == WarGolem) == 2,
            "the 16 Wisps and 2 excess War Golems are destroyed in the controller's graveyard");
        Check(o.DeckZone.Count == 8 && o.DeckZone.All(c => c.Card.Id == Yeti), "only 8 Yetis remain in the opponent's deck");
        Check(o.GraveyardZone.Count == oDeckBefore - 8 && o.GraveyardZone.All(c => c.Card.Id == Yeti),
            "the opponent's excess cards are destroyed in the opponent's graveyard");

        var g2 = NewGame(CardClass.DEATHKNIGHT, playerDeck: Enumerable.Repeat(WarGolem, 12).ToArray());
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Check(p2.DeckZone.Count == 8, "fixture: controller deck has exactly 8 cards after the opening hand");
        Core2026Proof.Play(g2, p2, EightHands);
        Check(p2.DeckZone.Count == 8 && p2.GraveyardZone.Count == 0, "a deck of 8 cards is left untouched (all 8 are kept)");
        Check(o2.DeckZone.Count == 8, "the opponent's larger deck is still trimmed to 8");
    }

    // [GDB_862] 7-mana 3/9 Neutral Rare Draenei with Taunt:
    // Deathrattle: Get two random Holy spells. They cost (3) less.
    private static void GalacticCrusaderCard()
    {
        CheckIdentity(GalacticCrusader, 7, 3, 9);
        var card = Cards.FromId(GalacticCrusader);
        Check(card.Taunt && card.Deathrattle && card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 0,
            "GDB_862 printed Taunt Draenei Deathrattle body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, GalacticCrusader);
        var body = p.BoardZone.Single(m => m.Card.Id == GalacticCrusader);
        Check(body.AttackDamage == 3 && body.Health == 9 && body[GameTag.TAUNT] == 1, "Galactic Crusader enters as a 3/9 with Taunt");
        Check(p.HandZone.Count == 0, "no spells are in hand before the Deathrattle");
        Core2026Proof.Kill(g, body);
        Check(p.HandZone.Count == 2, "Deathrattle adds two random Holy spells to hand");
        var gifts = p.HandZone.ToArray();
        Check(gifts.All(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 5
            && c.Card.Collectible && c.Card.Implemented), "each gift is a collectible implemented Holy spell");
        Check(gifts.All(c => c.Cost == Math.Max(0, c.Card.Cost - 3)),
            "each gifted Holy spell costs (3) less: " + string.Join(", ", gifts.Select(c => $"{c.Card.Id} cost={c.Cost} printed={c.Card.Cost}")));
        Check(p.DeckZone.Count == 26, "the gifts are created, not drawn from the deck");
    }

    // [GDB_876] 2-mana 3/2 Rogue Common Draenei: Battlecry: Get a random Starship Piece from another class.
    private static void ScroungingShipwrightCard()
    {
        CheckIdentity(ScroungingShipwright, 2, 3, 2);
        var card = Cards.FromId(ScroungingShipwright);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_876 printed Draenei Battlecry body");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, ScroungingShipwright);
        var body = p.BoardZone.Single(m => m.Card.Id == ScroungingShipwright);
        Check(body.AttackDamage == 3 && body.Health == 2, "Scrounging Shipwright enters as a 3/2");
        Check(p.HandZone.Count == 1, "Battlecry adds one Starship Piece to hand");
        var gift = p.HandZone[0].Card;
        Check(gift.Type == CardType.MINION && gift[(GameTag)3568] == 1 && gift[(GameTag)3684] == 1
            && gift.Collectible && gift.Implemented, "the gift is an implemented collectible Starship Piece");
        Check(gift.Class != CardClass.ROGUE && gift.Class != CardClass.NEUTRAL,
            "the Starship Piece comes from another class (not Rogue and not Neutral)");
        Check(p.DeckZone.Count == deckBefore, "the gift is created, not drawn from the deck");
    }

    // [GDB_875] + GDB_875e: 1-mana 2/1 Rogue Draenei: Battlecry: Your next Combo card costs (1) less.
    private static void SpacerockCollectorCard()
    {
        CheckIdentity(SpacerockCollector, 1, 2, 1);
        var card = Cards.FromId(SpacerockCollector);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_875 printed Draenei Battlecry body");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var comboA = Core2026Proof.Add(p, Blink); // SC_761: 2-mana Rogue Combo spell
        var comboB = Core2026Proof.Add(p, Blink);
        var plain = Core2026Proof.Add(p, Yeti);
        Check(comboA.Card.Combo && comboB.Card.Combo && !plain.Card.Combo, "fixture: two Combo cards and one non-Combo card in hand");
        Core2026Proof.Play(g, p, SpacerockCollector);
        Check(comboA.Cost == 1 && comboB.Cost == 1, "Battlecry reduces both Combo cards in hand by (1) (2 -> 1)");
        Check(plain.Cost == 4, "a non-Combo card is not discounted");
        Core2026Proof.PlayEntity(g, p, plain);
        Check(p.UsedMana == 4 && comboA.Cost == 1 && p.AppliedEnchantments != null
            && p.AppliedEnchantments.Any(e => e.Card.Id == "GDB_875e"),
            "playing a non-Combo card neither uses nor removes the next-Combo discount");
        Core2026Proof.PlayEntity(g, p, comboA);
        Check(p.UsedMana == 1, "the next Combo card is played at its reduced Cost of 1");
        Check(comboB.Cost == 2, "the discount is one-use: the remaining Combo card returns to its normal Cost of 2");
        Check(p.AppliedEnchantments == null || !p.AppliedEnchantments.Any(e => e.Card.Id == "GDB_875e"),
            "GDB_875e Rock Collection is removed after the next Combo card is played");
        Core2026Proof.PlayEntity(g, p, comboB);
        Check(p.UsedMana == 2, "the second Combo card pays its full Cost of 2");
    }

    // [GDB_321] 5-mana 3/8 Neutral Epic: After this survives damage, gain a random Bonus Effect.
    private static void MutatingLifeformCard()
    {
        CheckIdentity(MutatingLifeform, 5, 3, 8);
        var card = Cards.FromId(MutatingLifeform);
        Check(card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_321 printed survives-damage trigger body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        var body = Core2026Proof.Summon(p, MutatingLifeform);
        var yeti = Core2026Proof.Summon(o, Yeti);
        var wisp = Core2026Proof.Summon(o, Wisp);
        Check(body.AttackDamage == 3 && body.Health == 8 && BonusEffects.Pool.All(k => !BonusEffects.Active(body, k)),
            "Mutating Lifeform enters as a plain 3/8 with no Bonus Effects");
        Core2026Proof.End(g);
        Core2026Proof.Attack(g, yeti, body);
        Check(body.Zone == p.BoardZone && body.Health == 4 && yeti.Health == 2,
            "the enemy Yeti deals 4 damage; Mutating Lifeform survives at 3/4");
        var afterFirst = BonusEffects.Pool.Where(k => BonusEffects.Active(body, k)).ToArray();
        Check(afterFirst.Length == 1, "after surviving damage it gains exactly one random Bonus Effect");
        Check(body.AppliedEnchantments != null && body.AppliedEnchantments.Count(e => e.Card.Id.StartsWith("TTN_719e")) == 1,
            "the Bonus Effect is carried by one official TTN_719e actor enchantment");
        Core2026Proof.Attack(g, wisp, body);
        Check(body.Zone == p.BoardZone && body.Health == 3 && wisp.Zone == o.GraveyardZone,
            "the enemy Wisp deals 1 damage; Mutating Lifeform survives at 3/3 while the Wisp dies");
        var afterSecond = BonusEffects.Pool.Where(k => BonusEffects.Active(body, k)).ToArray();
        Check(afterSecond.Length == 2 && afterSecond.Distinct().Count() == 2,
            "surviving damage a second time grants another distinct random Bonus Effect (2 total)");
        Check(body.AppliedEnchantments.Count(e => e.Card.Id.StartsWith("TTN_719e")) == 2,
            "two official TTN_719e actor enchantments are attached");
        Core2026Proof.End(g);
        var keywordsBeforeDeath = BonusEffects.Pool.Where(k => BonusEffects.Active(body, k)).ToArray();
        Core2026Proof.Kill(g, body);
        Check(body.Zone == p.GraveyardZone && keywordsBeforeDeath.Length == 2
            && BonusEffects.Pool.Count(k => BonusEffects.Active(body, k)) == 2,
            "no Bonus Effect is granted when it dies instead of surviving damage");
    }

    // [GDB_450] 4-mana 4/4 Neutral Epic Draenei:
    // Battlecry: Gain two random Bonus Effects. The next Draenei you play gains them as well.
    private static void AceWayfinderCard()
    {
        CheckIdentity(AceWayfinder, 4, 4, 4);
        var card = Cards.FromId(AceWayfinder);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1, "GDB_450 printed Draenei Battlecry body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, AceWayfinder);
        var ace = p.BoardZone.Single(m => m.Card.Id == AceWayfinder);
        var aceKeywords = BonusEffects.Pool.Where(k => BonusEffects.Active(ace, k)).ToArray();
        Check(ace.AttackDamage == 4 && ace.Health == 4, "Ace Wayfinder enters as a 4/4");
        Check(aceKeywords.Length == 2, "Battlecry grants two random Bonus Effects from the official pool");
        Check(ace.AppliedEnchantments != null && ace.AppliedEnchantments.Count(e => e.Card.Id.StartsWith("TTN_719e")) == 2,
            "two TTN_719e actor enchantments are attached to Ace");
        Core2026Proof.Play(g, p, Yeti);
        var playedYeti = p.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(BonusEffects.Pool.All(k => !BonusEffects.Active(playedYeti, k)),
            "a played non-Draenei minion does not receive Ace's Bonus Effects");
        Core2026Proof.Play(g, p, ScroungingShipwright); // a Draenei minion
        var firstDraenei = p.BoardZone.Single(m => m.Card.Id == ScroungingShipwright);
        Check(aceKeywords.All(k => BonusEffects.Active(firstDraenei, k)),
            "the next Draenei played after Ace gains the same two Bonus Effects Ace gained");
        Check(firstDraenei.AppliedEnchantments != null
            && firstDraenei.AppliedEnchantments.Count(e => e.Card.Id.StartsWith("TTN_719e")) == 2,
            "the handoff applies the two official TTN_719e actors to that Draenei");
        Core2026Proof.Play(g, p, ScroungingShipwright);
        var secondDraenei = p.BoardZone.Where(m => m.Card.Id == ScroungingShipwright).OrderBy(m => m.OrderOfPlay).Last();
        Check(!ReferenceEquals(secondDraenei, firstDraenei) && BonusEffects.Pool.All(k => !BonusEffects.Active(secondDraenei, k)),
            "the handoff is consumed by the first Draenei; a later Draenei does not gain Ace's effects");
    }

    // [GDB_124] + GDB_124t2: 6-mana Warlock Rare Fel spell:
    // In 2 turns, summon two 6/6 Demons with Taunt. If you're building a Starship, summon them now.
    private static void BadOmenCard()
    {
        CheckIdentity(BadOmen, 6, 0, 0, CardType.SPELL);
        var card = Cards.FromId(BadOmen);
        Check(card[GameTag.SPELL_SCHOOL] == 7 && card.Class == CardClass.WARLOCK && card.Collectible,
            "GDB_124 printed Warlock Fel spell");
        var token = Cards.FromId("GDB_124t2");
        Check(token != null && token.Implemented && !token.Collectible && token.Taunt && token.IsRace(Race.DEMON)
            && token.ATK == 6 && token.Health == 6, "GDB_124t2 Felborne Overfiend registered as a 6/6 Taunt Demon token");
        var timerId = "GDB_124t";
        Check(Cards.FromId(timerId)?.Implemented == true && !Cards.FromId(timerId).Collectible, "the Bad Omen timer definition is registered non-collectible");

        // Delayed path: not building a Starship.
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, BadOmen);
        Check(p.UsedMana == 6 && p.BoardZone.Count == 0, "without a Starship in progress Bad Omen resolves without immediate summons");
        Check(p.AppliedEnchantments != null && p.AppliedEnchantments.Any(e => e.Card.Id == timerId),
            "the Bad Omen timer is attached to the controller");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count == 0, "nothing is summoned during the opponent's turn");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count == 0, "at the controller's first turn start the two-turn timer has not expired");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count == 0, "nothing is summoned at the end of the second controller turn");
        Core2026Proof.End(g);
        var demons = p.BoardZone.Where(m => m.Card.Id == "GDB_124t2").ToArray();
        Check(p.BoardZone.Count == 2 && demons.Length == 2, "in 2 turns Bad Omen summons two Felborne Overfiends");
        Check(demons.All(m => m.AttackDamage == 6 && m.Health == 6 && m[GameTag.TAUNT] == 1 && m.IsRace(Race.DEMON)),
            "both are 6/6 Taunt Demons");
        Check(p.AppliedEnchantments == null || !p.AppliedEnchantments.Any(e => e.Card.Id == timerId),
            "the timer is removed after summoning");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "GDB_124t2") == 2 && g.CurrentPlayer == p,
            "the timer never summons again on later turns");

        // Immediate path: building a Starship.
        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, "GDB_100"); // 4-mana 3/4 Taunt Starship Piece
        Check(p2.BoardZone.Any(m => m.Card.Id == "GDB_100"), "fixture: controlling a Starship Piece means the controller is building a Starship");
        Core2026Proof.Play(g2, p2, BadOmen);
        var immediate = p2.BoardZone.Where(m => m.Card.Id == "GDB_124t2").ToArray();
        Check(immediate.Length == 2 && p2.BoardZone.Count == 3, "while building a Starship both Demons are summoned immediately");
        Check(immediate.All(m => m.AttackDamage == 6 && m.Health == 6 && m[GameTag.TAUNT] == 1 && m.IsRace(Race.DEMON)),
            "the immediately summoned tokens are 6/6 Taunt Demons");
        Check(p2.AppliedEnchantments == null || !p2.AppliedEnchantments.Any(e => e.Card.Id == timerId),
            "no delayed timer is attached in the immediate case");
    }

    // [SC_020] 1-mana Warlock Rare Zerg spell:
    // Remove 1 Durability from a friendly location to restore 8 Health to your hero.
    private static void ConsumeCard()
    {
        CheckIdentity(Consume, 1, 0, 0, CardType.SPELL);
        var card = Cards.FromId(Consume);
        Check(card[(GameTag)3457] == 1, "SC_020 printed Zerg spell");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SC_019"); // Ultralisk Cavern: 3-mana Warlock location with 3 Durability
        var loc = p.BoardZone.GetLocations().Single();
        Check(loc.Card.Id == "SC_019" && loc.Durability == 3, "fixture: friendly Ultralisk Cavern has 3 Durability");
        p.Hero.Damage = 10;
        Check(p.Hero.Health == 20, "hero starts at 20 Health (10 damage taken)");
        Core2026Proof.Play(g, p, Consume);
        Check(p.UsedMana == 1, "Consume is paid at 1 Mana");
        Check(loc.Durability == 2 && loc.Zone == p.BoardZone, "Consume removes 1 Durability (3 -> 2) and keeps the location alive");
        Check(p.Hero.Health == 28 && p.Hero.Damage == 2, "the hero restores 8 Health (20 -> 28)");
        Core2026Proof.Play(g, p, Consume);
        Check(loc.Durability == 1 && loc.Zone == p.BoardZone, "a second Consume removes another Durability (2 -> 1)");
        Check(p.Hero.Health == 30 && p.Hero.Damage == 0, "the hero is healed to full (28 -> 30, capped at 30)");
        Core2026Proof.Play(g, p, Consume);
        Check(p.BoardZone.GetLocations().Length == 0 && loc.Zone == p.GraveyardZone,
            "removing the last Durability destroys the friendly location");
        Check(p.BoardZone.Any(m => m.Card.Id == "SC_006" && m.AttackDamage == 8 && m.Health == 8),
            "the destroyed Ultralisk Cavern's Deathrattle summons its 8/8 Ultralisk");

        var g2 = NewGame(CardClass.WARLOCK);
        var p2 = g2.Player1;
        p2.Hero.Damage = 5;
        Core2026Proof.Play(g2, p2, Consume);
        Check(p2.Hero.Health == 25 && p2.Hero.Damage == 5, "with no friendly location nothing is healed");
    }

    // [SC_763] + SC_763e: 7-mana 5/8 Druid Protoss Mech with Taunt, Divine Shield:
    // Battlecry: Spend 4 Mana to double this minion's stats.
    private static void ImmortalCard()
    {
        CheckIdentity(Immortal, 7, 5, 8);
        var card = Cards.FromId(Immortal);
        Check(card.Taunt && card[GameTag.DIVINE_SHIELD] == 1 && card.IsRace(Race.MECHANICAL) && card[(GameTag)3469] == 1
            && card[GameTag.BATTLECRY] == 1, "SC_763 printed Taunt/Divine Shield Protoss Mech Battlecry body");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, Immortal);
        var body = p.BoardZone.Single(m => m.Card.Id == Immortal);
        Check(body.AttackDamage == 5 && body.Health == 8 && body[GameTag.TAUNT] == 1 && body[GameTag.DIVINE_SHIELD] == 1,
            "Immortal enters as a 5/8 with Taunt and Divine Shield");
        Check(p.UsedMana == 7 && body.AttackDamage == 5 && body.Health == 8,
            "with only 3 Mana remaining after paying 7, the 4 Mana is not spent and stats stay 5/8");
        Check(body.AppliedEnchantments == null || !body.AppliedEnchantments.Any(e => e.Card.Id == "SC_763e"),
            "no SC_763e Plasma Shields enchantment is attached when the 4 Mana cannot be paid");

        var g2 = NewGame(CardClass.DRUID);
        var p2 = g2.Player1;
        var hand = Core2026Proof.Add(p2, Immortal);
        p2.BaseMana = 12;
        p2.UsedMana = 0;
        p2.TemporaryMana = 0;
        var task = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == hand.Id);
        Check(task != null && g2.Process(task), "Immortal play accepted with 12 Mana");
        var body2 = p2.BoardZone.Single(m => m.Card.Id == Immortal);
        Check(p2.UsedMana == 11, "7 Mana for Immortal plus 4 Mana spent by the Battlecry = 11");
        Check(body2.AttackDamage == 10 && body2.Health == 16, "spending 4 Mana doubles the 5/8 stats to 10/16");
        Check(body2.AppliedEnchantments != null && body2.AppliedEnchantments.Any(e => e.Card.Id == "SC_763e"),
            "the printed SC_763e Plasma Shields enchantment carries the doubled stats");
    }

    // [SC_758] 12-mana 9/4 Mage Protoss Mech:
    // Battlecry: Deal @ damage to all enemies, twice. (Improved by each Protoss spell you cast this game.)
    private static void ColossusCard()
    {
        CheckIdentity(Colossus, 12, 9, 4);
        var card = Cards.FromId(Colossus);
        Check(card.IsRace(Race.MECHANICAL) && card[(GameTag)3469] == 1 && card[GameTag.BATTLECRY] == 1,
            "SC_758 printed Protoss Mechanical Battlecry body");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti); // 4/5
        var wisp = Core2026Proof.Summon(o, Wisp); // 1/1
        var hand = Core2026Proof.Add(p, Colossus);
        p.BaseMana = 12;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == hand.Id);
        Check(task != null && g.Process(task), "Colossus play accepted at 12 Mana");
        var body = p.BoardZone.Single(m => m.Card.Id == Colossus);
        Check(body.AttackDamage == 9 && body.Health == 4 && p.UsedMana == 12, "Colossus enters as a 9/4 for 12 Mana");
        Check(o.Hero.Damage == 2, "with no Protoss spells cast, Battlecry deals 1 damage to all enemies twice (hero takes 2)");
        Check(yeti.Health == 3 && yeti.Zone == o.BoardZone, "the enemy 4/5 Yeti takes 1 twice -> 4/3");
        Check(wisp.Zone == o.GraveyardZone, "the enemy 1/1 Wisp dies to the first wave");

        var g2 = NewGame(CardClass.MAGE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, Blink); // SC_761: Protoss spell #1 (no Protoss minion in deck, so only the cast matters)
        Core2026Proof.Play(g2, p2, Blink); // Protoss spell #2
        Core2026Proof.Play(g2, p2, ArcaneIntellect); // non-Protoss spell: must not improve Colossus
        var golem = Core2026Proof.Summon(o2, WarGolem); // 7/7
        var hand2 = Core2026Proof.Add(p2, Colossus);
        p2.BaseMana = 12;
        p2.UsedMana = 0;
        p2.TemporaryMana = 0;
        var task2 = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == hand2.Id);
        Check(task2 != null && g2.Process(task2), "second Colossus play accepted at 12 Mana");
        Check(o2.Hero.Damage == 6, "two Protoss spells cast -> 1 + 2 = 3 damage per wave, twice: the enemy hero takes 6");
        Check(golem.Health == 1 && golem.Zone == o2.BoardZone, "the 7/7 War Golem takes 3 twice -> 7/1 and survives");
    }

    // [SC_752] + [SC_671t1]: 6-mana 5/3 Rogue Protoss with Stealth:
    // Battlecry: Destroy an enemy minion. Play another Templar to merge into an Archon!
    private static void DarkTemplarCard()
    {
        CheckIdentity(DarkTemplar, 6, 5, 3);
        var card = Cards.FromId(DarkTemplar);
        Check(card[GameTag.STEALTH] == 1 && card[GameTag.BATTLECRY] == 1 && card[(GameTag)3469] == 1,
            "SC_752 printed Stealth Protoss Battlecry body");
        var archonCard = Cards.FromId("SC_671t1");
        Check(archonCard != null && archonCard.Implemented && !archonCard.Collectible && archonCard.ATK == 8 && archonCard.Health == 8
            && archonCard.Class == CardClass.ROGUE && archonCard[(GameTag)3469] == 1 && archonCard[GameTag.TRIGGER_VISUAL] == 1,
            "SC_671t1 Archon is registered as a non-collectible 8/8 Protoss Rogue token with an end-of-turn trigger");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, DarkTemplar, yeti);
        var dt = p.BoardZone.Single(m => m.Card.Id == DarkTemplar);
        Check(yeti.Zone == o.GraveyardZone, "Battlecry destroys the targeted enemy minion");
        Check(p.BoardZone.Count == 1 && dt.AttackDamage == 5 && dt.Health == 3 && dt.HasStealth,
            "a lone Dark Templar stays as a stealthed 5/3; no Archon forms without another Templar");

        // Two Dark Templars: 5/3 + 5/3 -> 10/6 Archon.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, DarkTemplar);
        var target2 = Core2026Proof.Summon(o2, Yeti);
        var wisp2 = Core2026Proof.Summon(o2, Wisp);
        Core2026Proof.Play(g2, p2, DarkTemplar, target2);
        Check(target2.Zone == o2.GraveyardZone, "the second Dark Templar destroys its targeted enemy minion");
        var archon2 = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "SC_671t1");
        Check(p2.BoardZone.Count == 1 && archon2 != null,
            "playing a Dark Templar while controlling another Templar merges both into one Archon");
        Check(archon2.AttackDamage == 10 && archon2.Health == 6, "Dark Templar 5/3 + Dark Templar 5/3 merge into a 10/6 Archon [atk="
            + archon2.AttackDamage + " hp=" + archon2.Health + " ench=" + (archon2.AppliedEnchantments == null ? "null"
            : string.Join(",", archon2.AppliedEnchantments.Select(e => e.Card.Id))) + "]");
        Check(archon2.Controller == p2 && archon2[(GameTag)3469] == 1, "Archon is a friendly Protoss minion");
        Core2026Proof.End(g2);
        Check(o2.Hero.Damage == 8, "Archon's end-of-turn trigger deals 8 damage to the enemy hero");
        Check(wisp2.Zone == o2.GraveyardZone && archon2.Zone == p2.BoardZone,
            "the same trigger deals 2 damage to enemy minions (killing the 1/1 Wisp) while Archon stays alive");
    }

    // [SC_765] + [SC_671t1]: 6-mana 3/5 Rogue Protoss:
    // Battlecry: Deal 2 damage to all enemies. Play another Templar to merge into an Archon!
    private static void HighTemplarCard()
    {
        CheckIdentity(HighTemplar, 6, 3, 5);
        var card = Cards.FromId(HighTemplar);
        Check(card[GameTag.BATTLECRY] == 1 && card[(GameTag)3469] == 1, "SC_765 printed Protoss Battlecry body");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti);
        var wisp = Core2026Proof.Summon(o, Wisp);
        Core2026Proof.Play(g, p, HighTemplar);
        var ht = p.BoardZone.Single(m => m.Card.Id == HighTemplar);
        Check(ht.AttackDamage == 3 && ht.Health == 5, "High Templar enters as a 3/5");
        Check(o.Hero.Damage == 2 && yeti.Health == 3 && wisp.Zone == o.GraveyardZone,
            "Battlecry deals 2 damage to all enemies (hero 2, Yeti 4/5 -> 4/3, Wisp dies)");
        Check(p.BoardZone.Count == 1, "a lone High Templar does not merge");

        // Mixed pair: summoned Dark Templar 5/3 + played High Templar 3/5 -> 8/8 Archon.
        var g2 = NewGame(CardClass.ROGUE);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Summon(p2, DarkTemplar);
        Core2026Proof.Summon(o2, Yeti);
        Core2026Proof.Summon(o2, Wisp);
        Core2026Proof.Play(g2, p2, HighTemplar);
        var archon = p2.BoardZone.SingleOrDefault(m => m.Card.Id == "SC_671t1");
        Check(p2.BoardZone.Count == 1 && archon != null && archon.AttackDamage == 8 && archon.Health == 8,
            "High Templar 3/5 + Dark Templar 5/3 merge into an 8/8 Archon");
        Check(o2.Hero.Damage == 2 && o2.BoardZone.Count == 1 && o2.BoardZone.Single().Card.Id == Yeti && o2.BoardZone.Single().Health == 3,
            "the High Templar Battlecry dealt 2 to all enemies before merging: hero 2, Yeti 4/3, Wisp dead");

        // Two High Templars: 3/5 + 3/5 -> 6/10 Archon.
        var g3 = NewGame(CardClass.ROGUE);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        Core2026Proof.Summon(p3, HighTemplar);
        Core2026Proof.Summon(o3, Yeti);
        Core2026Proof.Play(g3, p3, HighTemplar);
        var archon3 = p3.BoardZone.SingleOrDefault(m => m.Card.Id == "SC_671t1");
        Check(p3.BoardZone.Count == 1 && archon3 != null && archon3.AttackDamage == 6 && archon3.Health == 10,
            "High Templar 3/5 + High Templar 3/5 merge into a 6/10 Archon");
        Check(o3.Hero.Damage == 2 && o3.BoardZone.Single().Card.Id == Yeti && o3.BoardZone.Single().Health == 3,
            "the played High Templar's Battlecry deals 2 to all enemies (hero 2, Yeti 4/5 -> 4/3)");
    }

    // [SC_022] 4-mana 5/2 Demon Hunter Zerg: Also damages minions next to whomever this attacks
    // (and the enemy hero if a neighbor is missing).
    private static void MutaliskCard()
    {
        CheckIdentity(Mutalisk, 4, 5, 2);
        var card = Cards.FromId(Mutalisk);
        Check(card[(GameTag)3457] == 1 && card[GameTag.TRIGGER_VISUAL] == 1, "SC_022 printed Zerg attack-trigger body");

        // Middle defender (two neighbors): cleave hits both neighbors, no hero splash.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti);    // pos 0, 4/5
        var golem = Core2026Proof.Summon(o, WarGolem); // pos 1, 7/7
        var wisp = Core2026Proof.Summon(o, Wisp);    // pos 2, 1/1
        Core2026Proof.Play(g, p, Mutalisk);
        var mut = p.BoardZone.Single(m => m.Card.Id == Mutalisk);
        Check(mut.AttackDamage == 5 && mut.Health == 2, "Mutalisk enters as a 5/2 Zerg");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Core2026Proof.Attack(g, mut, golem);
        Check(golem.Health == 2 && golem.Zone == o.BoardZone,
            "attacking the middle enemy (7/7 War Golem) deals 5 to it -> 7/2");
        Check(yeti.Zone == o.GraveyardZone && wisp.Zone == o.GraveyardZone,
            "the cleave also deals 5 to both adjacent enemy minions, killing the 4/5 Yeti and 1/1 Wisp");
        Check(o.Hero.Damage == 0, "a defender with two neighbors causes no enemy-hero splash");
        Check(mut.Zone == p.GraveyardZone, "the War Golem's 7 retaliation kills the 2-Health Mutalisk");

        // Edge defender (one neighbor): cleave hits that neighbor, and the enemy hero is splashed.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var yeti2 = Core2026Proof.Summon(o2, Yeti);   // pos 0 (left edge), 4/5
        var golem2 = Core2026Proof.Summon(o2, WarGolem); // pos 1, 7/7
        Core2026Proof.Play(g2, p2, Mutalisk);
        var mut2 = p2.BoardZone.Single(m => m.Card.Id == Mutalisk);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.Attack(g2, mut2, yeti2);
        Check(yeti2.Zone == o2.GraveyardZone, "attacking the edge Yeti deals 5 and kills it");
        Check(golem2.Health == 2 && golem2.Zone == o2.BoardZone, "the adjacent 7/7 War Golem is also hit by 5 -> 7/2 by cleave");
        Check(o2.Hero.Damage == 5, "because the edge defender has a missing neighbor, the enemy hero also takes the 5 Attack damage");
        Check(mut2.Zone == p2.GraveyardZone, "the Yeti's 4 retaliation kills Mutalisk");

        // Lone defender (no neighbors): enemy hero is splashed and Mutalisk survives the 1 retaliation.
        var g3 = NewGame(CardClass.DEMONHUNTER);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        var wisp3 = Core2026Proof.Summon(o3, Wisp);
        Core2026Proof.Play(g3, p3, Mutalisk);
        var mut3 = p3.BoardZone.Single(m => m.Card.Id == Mutalisk);
        Core2026Proof.End(g3);
        Core2026Proof.End(g3);
        Core2026Proof.Attack(g3, mut3, wisp3);
        Check(wisp3.Zone == o3.GraveyardZone && o3.Hero.Damage == 5,
            "attacking a lone enemy minion (no neighbors) also splashes the enemy hero for 5");
        Check(mut3.Zone == p3.BoardZone && mut3.Health == 1, "Mutalisk survives the Wisp's 1 retaliation at 5/1");
    }

    // [SC_756] + SC_756t: 12-mana 2/14 Druid Protoss Mech:
    // At the end of your turn, summon four 4/1 Interceptors that attack random enemies.
    private static void CarrierCard()
    {
        CheckIdentity(Carrier, 12, 2, 14);
        var card = Cards.FromId(Carrier);
        Check(card.IsRace(Race.MECHANICAL) && card[(GameTag)3469] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
            && card[GameTag.BATTLECRY] == 0, "SC_756 printed Protoss Mechanical end-of-turn trigger body");
        var token = Cards.FromId("SC_756t");
        Check(token != null && token.Implemented && !token.Collectible && token.ATK == 4 && token.Health == 1
            && token.IsRace(Race.MECHANICAL) && token[(GameTag)3469] == 1, "SC_756t Interceptor token registered as a 4/1 Protoss Mech");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var o = p.Opponent;
        var hand = Core2026Proof.Add(p, Carrier);
        p.BaseMana = 12;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == hand.Id);
        Check(task != null && g.Process(task), "Carrier play accepted at 12 Mana");
        var body = p.BoardZone.Single(m => m.Card.Id == Carrier);
        Check(body.AttackDamage == 2 && body.Health == 14 && p.UsedMana == 12, "Carrier enters as a 2/14 for 12 Mana");
        Check(p.BoardZone.Count == 1 && o.Hero.Damage == 0, "no Interceptors before the end of the controller's turn");
        Core2026Proof.End(g);
        var interceptors = p.BoardZone.Where(m => m.Card.Id == "SC_756t").ToArray();
        Check(interceptors.Length == 4 && p.BoardZone.Count == 5, "at the end of the controller's turn Carrier summons four Interceptors");
        Check(interceptors.All(m => m.AttackDamage == 4 && m.Health == 1 && m.IsRace(Race.MECHANICAL) && m[(GameTag)3469] == 1),
            "each Interceptor is a 4/1 Protoss Mech");
        Check(o.Hero.Damage == 16, "with no enemy minions all four Interceptors attack the enemy hero for 4 each (16 damage)");
        Check(body.Zone == p.BoardZone && body.Health == 14, "Carrier itself stays as a 2/14");
        Check(o.BoardZone.Count == 0, "nothing is summoned for the opponent");
    }

    // [GDB_311] 3-mana 2/4 Neutral Common: Spellburst: Get a random minion of the spell's Cost. Set its Cost to (0).
    private static void DeepSpaceCuratorCard()
    {
        CheckIdentity(DeepSpaceCurator, 3, 2, 4);
        var card = Cards.FromId(DeepSpaceCurator);
        Check(card[GameTag.SPELLBURST] == 1 && card[GameTag.BATTLECRY] == 0, "GDB_311 printed Spellburst body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, DeepSpaceCurator);
        var body = p.BoardZone.Single(m => m.Card.Id == DeepSpaceCurator);
        Check(body.AttackDamage == 2 && body.Health == 4 && body[GameTag.SPELLBURST] == 1,
            "Deep Space Curator enters as a 2/4 with Spellburst");
        Core2026Proof.Play(g, p, ArcaneIntellect); // 3-cost spell, draws two Yetis
        Check(body[GameTag.SPELLBURST] == 0, "Spellburst is spent by the first spell");
        Check(p.HandZone.Count == 3, "Arcane Intellect draws two cards and the Spellburst adds one minion");
        var gifts = p.HandZone.Where(c => c.Card.Type == CardType.MINION && c.Card.Cost == 3
            && c.Card.Collectible && c.Card.Implemented).ToArray();
        Check(gifts.Length == 1, "the gift is a collectible implemented 3-Cost minion (the spell's Cost)");
        Check(gifts[0].Cost == 0, "the gifted minion's Cost is set to (0)");
        Check(p.HandZone.Count(c => c.Card.Id == Yeti) == 2, "the other two cards are the Yetis drawn by Arcane Intellect");
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(p.HandZone.Count(c => c.Card.Type == CardType.MINION && c.Cost == 0) == 1 && p.HandZone.Count == 5,
            "a second spell does not trigger the spent Spellburst again");
    }

    private static bool IsCrewmateId(string id) => id != null && id.StartsWith("GDB_471t");

    // [GDB_117] Dirdra, Rebel Captain - 4-mana 5/4 Demon Hunter Legendary Draenei with Rush:
    // Battlecry: Shuffle all 8 Crewmates into your deck. Deathrattle: Draw two Crewmates.
    private static void DirdraCard()
    {
        CheckIdentity(Dirdra, 4, 5, 4);
        var card = Cards.FromId(Dirdra);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.RUSH] == 1 && card[GameTag.BATTLECRY] == 1 && card.Deathrattle
            && card[GameTag.ELITE] == 1, "GDB_117 printed Rush Draenei Battlecry/Deathrattle body");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, Dirdra);
        var body = p.BoardZone.Single(m => m.Card.Id == Dirdra);
        Check(body.AttackDamage == 5 && body.Health == 4 && body[GameTag.RUSH] == 1, "Dirdra enters as a 5/4 with Rush");
        Check(p.HandZone.Count == 0, "no Crewmate is drawn by the Battlecry");
        Check(p.DeckZone.Count == deckBefore + 8, "Battlecry shuffles 8 Crewmates into the deck");
        var crewIds = new[] { "GDB_471t", "GDB_471t2", "GDB_471t3", "GDB_471t4", "GDB_471t5", "GDB_471t6", "GDB_471t7", "GDB_471t8" };
        Check(crewIds.All(id => p.DeckZone.Count(c => c.Card.Id == id) == 1) && p.DeckZone.Count(c => c.Card.Id == Yeti) == deckBefore,
            "all 8 different Crewmates are shuffled into the deck alongside the existing Yetis");
        Core2026Proof.Kill(g, body);
        Check(p.HandZone.Count == 2, "Deathrattle draws two Crewmates");
        var drawn = p.HandZone.ToArray();
        Check(drawn.All(c => IsCrewmateId(c.Card.Id) && c.Card.Type == CardType.MINION && c.Card.ATK == 4 && c.Card.Health == 4
            && !c.Card.Collectible && c.Card.IsRace(Race.DRAENEI)), "both drawn cards are 4/4 Draenei Crewmate tokens");
        Check(drawn.Select(c => c.Card.Id).Distinct().Count() == 2, "two different Crewmates are drawn");
        Check(p.DeckZone.Count == deckBefore + 6 && p.DeckZone.Count(c => IsCrewmateId(c.Card.Id)) == 6,
            "the two drawn Crewmates left the deck; six Crewmates remain");
    }

    // Crewmate tokens (GDB_471t..t8): Battlecry: Summon every adjoining Crewmate.
    private static void CrewmateAdjoiningCard()
    {
        // Middle Crewmate: left neighbor is a Crewmate, right neighbor is a non-Crewmate.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var left = Core2026Proof.Add(p, "GDB_471t");    // Divine Shield Crewmate
        var played = Core2026Proof.Add(p, "GDB_471t2"); // Taunt Crewmate
        var yeti = Core2026Proof.Add(p, Yeti);
        Core2026Proof.PlayEntity(g, p, played);
        var playedBody = p.BoardZone.Single(m => m.Id == played.Id);
        var leftBody = p.BoardZone.SingleOrDefault(m => m.Id == left.Id);
        Check(playedBody.Card.Id == "GDB_471t2" && playedBody.AttackDamage == 4 && playedBody.Health == 4
            && playedBody[GameTag.TAUNT] == 1, "the played Taunt Crewmate enters as a 4/4 with Taunt");
        Check(leftBody != null && leftBody.Zone == p.BoardZone && leftBody.Card.Id == "GDB_471t"
            && leftBody.AttackDamage == 4 && leftBody.Health == 4 && leftBody[GameTag.DIVINE_SHIELD] == 1,
            "Battlecry summons the adjoining left Crewmate (4/4 Divine Shield) from hand onto the board");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == yeti.Id && yeti.Zone == p.HandZone,
            "the non-Crewmate right neighbor stays in hand and is not summoned");

        // Left-edge Crewmate: its sole neighbor on the right is a Crewmate.
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        var first = Core2026Proof.Add(p2, "GDB_471t3");  // Rush Crewmate
        var second = Core2026Proof.Add(p2, "GDB_471t8"); // Reborn Crewmate
        Core2026Proof.PlayEntity(g2, p2, first);
        Check(p2.BoardZone.Count == 2 && p2.HandZone.Count == 0,
            "playing the left-edge Crewmate summons its sole adjoining right Crewmate from hand");
        var bodyFirst = p2.BoardZone.Single(m => m.Id == first.Id);
        var bodySecond = p2.BoardZone.SingleOrDefault(m => m.Id == second.Id);
        Check(bodyFirst.Card.Id == "GDB_471t3" && bodyFirst[GameTag.RUSH] == 1 && bodySecond != null
            && bodySecond.Card.Id == "GDB_471t8" && bodySecond[GameTag.REBORN] == 1,
            "both Crewmates keep their own Bonus Effect keywords after the adjoining summon");

        // Lone Crewmate: no adjoining Crewmate to summon.
        var g3 = NewGame(CardClass.DEMONHUNTER);
        var p3 = g3.Player1;
        Core2026Proof.Play(g3, p3, "GDB_471t");
        Check(p3.BoardZone.Count == 1 && p3.BoardZone[0].Card.Id == "GDB_471t" && p3.HandZone.Count == 0,
            "a Crewmate played with no adjoining Crewmate summons nothing");
    }

    // [GDB_119] 1-mana Demon Hunter Epic spell:
    // Get two 4/4 Crewmates. Put a random Demon that costs (3) or less between them.
    private static void EmergencyMeetingCard()
    {
        CheckIdentity(EmergencyMeeting, 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, EmergencyMeeting);
        Check(p.HandZone.Count == 3, "Emergency Meeting creates three cards in hand");
        var first = p.HandZone[0];
        var middle = p.HandZone[1];
        var last = p.HandZone[2];
        Check(IsCrewmateId(first.Card.Id) && IsCrewmateId(last.Card.Id),
            "the first and last cards are 4/4 Crewmates");
        Check(first.Card.ATK == 4 && first.Card.Health == 4 && last.Card.ATK == 4 && last.Card.Health == 4
            && !first.Card.Collectible && !last.Card.Collectible && first.Card.IsRace(Race.DRAENEI) && last.Card.IsRace(Race.DRAENEI),
            "both Crewmate tokens are non-collectible 4/4 Draenei minions");
        Check(middle.Card.Type == CardType.MINION && middle.Card.IsRace(Race.DEMON) && middle.Card.Collectible
            && middle.Card.Implemented && middle.Card.Cost <= 3 && !IsCrewmateId(middle.Card.Id),
            "the card between them is a random collectible implemented Demon costing (3) or less");
    }

    // [GDB_471] 2-mana 2/3 Demon Hunter Common Draenei:
    // At the end of your turn, get a 4/4 Crewmate with a random Bonus Effect.
    private static void VoroneiRecruiterCard()
    {
        CheckIdentity(VoroneiRecruiter, 2, 2, 3);
        var card = Cards.FromId(VoroneiRecruiter);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
            "GDB_471 printed Draenei end-of-turn trigger body");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, VoroneiRecruiter);
        var body = p.BoardZone.Single(m => m.Card.Id == VoroneiRecruiter);
        Check(body.AttackDamage == 2 && body.Health == 3, "Voronei Recruiter enters as a 2/3");
        Check(p.HandZone.Count == 0, "no Crewmate is added before the end of the controller's turn");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 1, "at the end of the controller's turn it adds one Crewmate to hand");
        var gift = p.HandZone[0];
        Check(IsCrewmateId(gift.Card.Id) && gift.Card.Type == CardType.MINION && gift.Card.ATK == 4 && gift.Card.Health == 4
            && !gift.Card.Collectible && gift.Card.IsRace(Race.DRAENEI), "the gift is a random 4/4 Crewmate token");
        Check(BonusEffects.Pool.Count(k => gift.Card[k] == 1) == 1, "the Crewmate token carries exactly one Bonus Effect keyword");
        Core2026Proof.End(g);
        Check(p.HandZone.Count(c => IsCrewmateId(c.Card.Id)) == 1 && p.HandZone.Count(c => c.Card.Id == Yeti) == 1,
            "no Crewmate is added at the end of the opponent's turn (the only new card is the turn-start draw)");
    }

    // [GDB_473] 1-mana Demon Hunter Rare spell: Deal $2 damage. Get a 4/4 Crewmate with a random Bonus Effect.
    private static void HeadhuntCard()
    {
        CheckIdentity(Headhunt, 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var yeti = Core2026Proof.Summon(o, Yeti);
        Core2026Proof.Play(g, p, Headhunt, yeti);
        Check(yeti.Health == 3 && yeti.Zone == o.BoardZone, "Headhunt deals $2 damage to the targeted Yeti (4/5 -> 4/3)");
        Check(p.HandZone.Count == 1, "Headhunt also adds one card to hand");
        var gift = p.HandZone[0];
        Check(IsCrewmateId(gift.Card.Id) && gift.Card.ATK == 4 && gift.Card.Health == 4 && !gift.Card.Collectible,
            "the added card is a 4/4 Crewmate with a random Bonus Effect");
        var g2 = NewGame(CardClass.DEMONHUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var wisp = Core2026Proof.Summon(o2, Wisp);
        Core2026Proof.Play(g2, p2, Headhunt, wisp);
        Check(wisp.Zone == o2.GraveyardZone, "the $2 damage kills a targeted 1/1 Wisp");
        Check(p2.HandZone.Count == 1 && IsCrewmateId(p2.HandZone[0].Card.Id),
            "the Crewmate is still granted when the damage kills the target");
    }

    // [GDB_439] + GDB_439e: 2-mana Priest Rare Holy spell:
    // Give a minion +1/+1 and Divine Shield. Costs (0) if you played an adjacent card this turn.
    private static void OrbitalHaloCard()
    {
        CheckIdentity(OrbitalHalo, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(OrbitalHalo)[GameTag.SPELL_SCHOOL] == 5, "GDB_439 printed Holy spell");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, Yeti);
        var halo = Core2026Proof.Add(p, OrbitalHalo); // hand [Yeti, Halo]: adjacent
        Check(halo.Cost == 2, "before anything is played Orbital Halo costs 2");
        Core2026Proof.PlayEntity(g, p, yeti);
        Check(p.UsedMana == 4, "the adjacent Yeti is paid at 4 Mana");
        Check(halo.Cost == 0, "after playing the adjacent Yeti this turn, Orbital Halo costs (0)");
        var target = p.BoardZone.Single(m => m.Card.Id == Yeti);
        Core2026Proof.PlayEntity(g, p, halo, target);
        Check(p.UsedMana == 0, "Orbital Halo is played for 0 Mana");
        Check(target.AttackDamage == 5 && target.Health == 6 && target[GameTag.DIVINE_SHIELD] == 1,
            "the targeted Yeti gains +1/+1 (4/5 -> 5/6) and Divine Shield");
        Check(target.AppliedEnchantments != null && target.AppliedEnchantments.Any(e => e.Card.Id == "GDB_439e"),
            "the printed GDB_439e Orbiting Halo enchantment carries the +1/+1");

        // No adjacent play: keeps Cost 2.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var halo2 = Core2026Proof.Add(p2, OrbitalHalo);
        var target2 = Core2026Proof.Summon(p2, Yeti);
        Check(halo2.Cost == 2, "without an adjacent card played this turn Orbital Halo keeps its Cost of 2");
        Core2026Proof.PlayEntity(g2, p2, halo2, target2);
        Check(p2.UsedMana == 2 && target2.AttackDamage == 5 && target2.Health == 6 && target2[GameTag.DIVINE_SHIELD] == 1,
            "played at full Cost 2, it still grants +1/+1 and Divine Shield");

        // Non-adjacent card played first: no discount; playing the actual neighbor discounts it.
        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        var a = Core2026Proof.Add(p3, Yeti);
        var b = Core2026Proof.Add(p3, Yeti);
        var halo3 = Core2026Proof.Add(p3, OrbitalHalo); // hand [a, b, halo3]; only b is adjacent to halo3
        Core2026Proof.PlayEntity(g3, p3, a);
        Check(p3.UsedMana == 4 && halo3.Cost == 2, "playing a non-adjacent card does not discount Orbital Halo");
        var playedB = p3.BoardZone.Single(m => m.Card.Id == Yeti);
        Core2026Proof.PlayEntity(g3, p3, b);
        Check(p3.UsedMana == 4 && halo3.Cost == 0, "playing the card that was adjacent to Orbital Halo discounts it to (0)");
        Core2026Proof.PlayEntity(g3, p3, halo3, playedB);
        Check(p3.UsedMana == 0 && playedB.AttackDamage == 5 && playedB.Health == 6 && playedB[GameTag.DIVINE_SHIELD] == 1,
            "the discounted Orbital Halo resolves for 0 Mana on the adjacent Yeti");
    }

    // [GDB_475] 1-mana Death Knight Common spell:
    // Give a minion Taunt and Lifesteal. If you played an adjacent card this turn, also give it Reborn.
    private static void OrbitalMoonCard()
    {
        CheckIdentity(OrbitalMoon, 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, Yeti);
        var moon = Core2026Proof.Add(p, OrbitalMoon); // hand [Yeti, Moon]: adjacent
        Core2026Proof.PlayEntity(g, p, yeti);
        var target = p.BoardZone.Single(m => m.Card.Id == Yeti);
        Core2026Proof.PlayEntity(g, p, moon, target);
        Check(p.UsedMana == 1, "Orbital Moon is paid at 1 Mana");
        Check(target[GameTag.TAUNT] == 1 && target[GameTag.LIFESTEAL] == 1 && target[GameTag.REBORN] == 1,
            "after an adjacent card was played this turn, the minion gains Taunt, Lifesteal and Reborn");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        p.Hero.Damage = 5;
        var enemy = Core2026Proof.Summon(p.Opponent, Yeti);
        Core2026Proof.Attack(g, target, enemy);
        Check(target.Health == 1 && enemy.Health == 1 && p.Hero.Health == 29 && p.Hero.Damage == 1,
            "Lifesteal restores 4 Health when the 4-Attack Yeti deals combat damage (25 -> 29)");
        Core2026Proof.Kill(g, target);
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == Yeti && m.Id != target.Id);
        Check(target.Zone == p.GraveyardZone && reborn != null && reborn.Health == 1 && p.BoardZone.Count == 1,
            "Reborn summons a fresh 1-Health copy of the Yeti when it dies");

        // Without an adjacent play: Taunt + Lifesteal only, no Reborn summon.
        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        var moon2 = Core2026Proof.Add(p2, OrbitalMoon);
        var target2 = Core2026Proof.Summon(p2, Yeti);
        Core2026Proof.PlayEntity(g2, p2, moon2, target2);
        Check(target2[GameTag.TAUNT] == 1 && target2[GameTag.LIFESTEAL] == 1 && target2[GameTag.REBORN] != 1,
            "without an adjacent card played this turn, Orbital Moon grants Taunt and Lifesteal but not Reborn");
        Core2026Proof.Kill(g2, target2);
        Check(target2.Zone == p2.GraveyardZone && p2.BoardZone.Count == 0,
            "a minion without Reborn is not resummoned when it dies");
    }

    // [GDB_341] 8-mana 8/8 Neutral Epic Elemental:
    // Costs (1) less for each adjacent card played while in hand.
    private static void RedGiantCard()
    {
        CheckIdentity(RedGiant, 8, 8, 8);
        var card = Cards.FromId(RedGiant);
        Check(card.IsRace(Race.ELEMENTAL) && card[GameTag.BATTLECRY] == 0, "GDB_341 printed Elemental giant body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var giant = Core2026Proof.Add(p, RedGiant);
        var a = Core2026Proof.Add(p, Yeti);
        var b = Core2026Proof.Add(p, Yeti); // hand [Giant, a, b]: only a is adjacent to Red Giant
        Check(giant.Cost == 8, "Red Giant starts at Cost 8 in hand");
        Core2026Proof.PlayEntity(g, p, b);
        Check(p.UsedMana == 4 && giant.Cost == 8, "playing the non-adjacent rightmost Yeti does not reduce Red Giant's Cost");
        var c = Core2026Proof.Add(p, Yeti); // hand [Giant, a, c]
        Core2026Proof.PlayEntity(g, p, a);
        Check(p.UsedMana == 4 && giant.Cost == 7, "playing the adjacent Yeti reduces Red Giant's Cost by (1) (8 -> 7)");
        Core2026Proof.PlayEntity(g, p, c); // c is now adjacent to Red Giant after a left the hand
        Check(p.UsedMana == 4 && giant.Cost == 6, "a second adjacent card played while in hand stacks another (1) off (7 -> 6)");
        Core2026Proof.PlayEntity(g, p, giant);
        Check(p.UsedMana == 6, "Red Giant is played at its reduced Cost of 6");
        var body = p.BoardZone.Single(m => m.Card.Id == RedGiant);
        Check(body.AttackDamage == 8 && body.Health == 8, "Red Giant enters as an 8/8");
    }

    // [SC_018] 4-mana 5/3 Death Knight Rare Zerg:
    // Battlecry: Summon a minion from your opponent's hand. Your other Zerg minions gain Reborn and attack it.
    private static void ViperCard()
    {
        CheckIdentity(Viper, 4, 5, 3);
        var card = Cards.FromId(Viper);
        Check(card[(GameTag)3457] == 1 && card[GameTag.BATTLECRY] == 1 && card[GameTag.TRIGGER_VISUAL] == 0,
            "SC_018 printed Zerg Battlecry body");

        // Zergling attacks the summoned Yeti, dies and returns through the granted Reborn; non-Zerg Yeti stays out.
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var o = p.Opponent;
        var zergling = Core2026Proof.Summon(p, "SC_010"); // 1/1 Zerg
        var friendlyYeti = Core2026Proof.Summon(p, Yeti);  // 4/5 non-Zerg
        Core2026Proof.End(g);
        Core2026Proof.End(g); // opponent draws one Yeti; back on the controller's turn
        Check(o.HandZone.Count == 1 && o.HandZone[0].Card.Id == Yeti, "fixture: the opponent holds one Yeti drawn at the start of their turn");
        Core2026Proof.Play(g, p, Viper);
        var viper = p.BoardZone.Single(m => m.Card.Id == Viper);
        Check(viper.AttackDamage == 5 && viper.Health == 3, "Viper enters as a 5/3 Zerg");
        Check(o.HandZone.Count == 0 && o.BoardZone.Count == 1 && o.BoardZone.Single().Card.Id == Yeti,
            "Battlecry summons the minion from the opponent's hand onto the opponent's board");
        var summonedYeti = o.BoardZone.Single();
        Check(summonedYeti.Health == 4 && summonedYeti.AttackDamage == 4, "the summoned Yeti took 1 damage from the attacking Zergling (4/5 -> 4/4)");
        Check(zergling.Zone == p.GraveyardZone, "the 1/1 Zergling died to the Yeti's 4 retaliation");
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SC_010");
        Check(reborn != null && reborn.Id != zergling.Id && reborn.Health == 1 && reborn.AttackDamage == 1,
            "the other friendly Zerg gained Reborn and returned as a fresh 1/1 copy");
        Check(friendlyYeti.Zone == p.BoardZone && friendlyYeti.AttackDamage == 4 && friendlyYeti.Health == 5
            && friendlyYeti[GameTag.REBORN] != 1, "the non-Zerg Yeti did not gain Reborn");
        Check(summonedYeti.Health == 4 && o.Hero.Damage == 0, "the non-Zerg Yeti did not attack the summoned minion or the enemy hero");
        Check(viper.Zone == p.BoardZone && viper[GameTag.REBORN] != 1, "Viper itself is not 'other Zerg' and does not gain Reborn");

        // A surviving other Zerg keeps Reborn and kills the summoned minion.
        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var ultralisk = Core2026Proof.Summon(p2, "SC_006"); // 8/8 Zerg token with Rush
        Check(ultralisk.Card[(GameTag)3457] == 1, "fixture: Ultralisk is a Zerg minion");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        Core2026Proof.Play(g2, p2, Viper);
        var ultraAfter = p2.BoardZone.Single(m => m.Card.Id == "SC_006");
        Check(o2.HandZone.Count == 0 && o2.BoardZone.Count == 0 && o2.GraveyardZone.Any(m => m.Card.Id == Yeti),
            "the summoned Yeti is killed by the attacking 8-Attack Zerg");
        Check(ultraAfter.Zone == p2.BoardZone && ultraAfter.Health == 4 && ultraAfter[GameTag.REBORN] == 1
            && ultraAfter[GameTag.HAS_BEEN_REBORN] == 0, "the surviving Ultralisk keeps its granted Reborn after taking 4 retaliation damage (8/4)");
        Check(o2.Hero.Damage == 0, "the attacking Zerg hit only the summoned minion, not the enemy hero");
    }

    // [GDB_442] 3-mana 3/3 Priest Legendary:
    // Spellburst: Summon a random 3-Cost minion. (Holy spells don't remove this Spellburst.)
    private static void KureCard()
    {
        CheckIdentity(Kure, 3, 3, 3);
        var card = Cards.FromId(Kure);
        Check(card[GameTag.SPELLBURST] == 1 && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 0,
            "GDB_442 printed Spellburst Legendary body");

        // Non-Holy spell triggers once, then spends the Spellburst.
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, Kure);
        var body = p.BoardZone.Single(m => m.Card.Id == Kure);
        Check(body.AttackDamage == 3 && body.Health == 3 && body[GameTag.SPELLBURST] == 1,
            "K'ure enters as a 3/3 with Spellburst");
        Core2026Proof.Play(g, p, ArcaneIntellect); // non-Holy
        var firstTokens = p.BoardZone.Where(m => m.Card.Id != Kure).ToArray();
        Check(firstTokens.Length == 1 && p.BoardZone.Count == 2, "a non-Holy spell triggers Spellburst and summons one minion");
        Check(firstTokens[0].Card.Cost == 3 && firstTokens[0].Card.Type == CardType.MINION && firstTokens[0].Card.Collectible
            && firstTokens[0].Card.Implemented && firstTokens[0].Card.Id != Kure,
            "the summoned minion is a random collectible implemented 3-Cost minion");
        Check(body[GameTag.SPELLBURST] == 0, "the non-Holy spell removes this Spellburst");
        Core2026Proof.Play(g, p, ArcaneIntellect);
        Check(p.BoardZone.Count == 2 && p.BoardZone.Count(m => m.Card.Id != Kure) == 1,
            "once spent, later spells do not summon again");

        // Holy spells keep it; a later non-Holy spell triggers once more and then spends it.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        var wisp = Core2026Proof.Summon(p2, Wisp);
        Core2026Proof.Play(g2, p2, Kure);
        var body2 = p2.BoardZone.Single(m => m.Card.Id == Kure);
        Core2026Proof.Play(g2, p2, OrbitalHalo, wisp); // GDB_439: Holy spell
        Check(p2.BoardZone.Count == 3 && body2[GameTag.SPELLBURST] == 1,
            "after a Holy spell the Spellburst summons a 3-Cost minion and is NOT removed");
        Core2026Proof.Play(g2, p2, OrbitalHalo, wisp); // second Holy spell
        Check(p2.BoardZone.Count == 4 && body2[GameTag.SPELLBURST] == 1,
            "a second Holy spell triggers again and still keeps the Spellburst");
        Core2026Proof.Play(g2, p2, ArcaneIntellect); // non-Holy
        Check(p2.BoardZone.Count == 5 && body2[GameTag.SPELLBURST] == 0,
            "a non-Holy spell triggers one final summon and then removes the Spellburst");
        Core2026Proof.Play(g2, p2, ArcaneIntellect);
        Check(p2.BoardZone.Count == 5, "after the non-Holy spell spent it, no further minion is summoned");
        var summoned = p2.BoardZone.Where(m => m.Card.Id != Kure && m.Id != wisp.Id).ToArray();
        Check(summoned.Length == 3 && summoned.All(m => m.Card.Cost == 3 && m.Card.Type == CardType.MINION
            && m.Card.Collectible && m.Card.Implemented && m.Card.Id != Kure),
            "all three summons are random collectible implemented 3-Cost minions");
    }

    // [GDB_462] 1-mana Paladin Rare spell: Discover a Draenei.
    // If you played an adjacent card this turn, Discover another.
    private static void OrbitalSatelliteCard()
    {
        CheckIdentity(OrbitalSatellite, 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId(OrbitalSatellite)[GameTag.DISCOVER] == 1, "GDB_462 printed Discover spell");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var yeti = Core2026Proof.Add(p, Yeti);
        var sat = Core2026Proof.Add(p, OrbitalSatellite); // hand [Yeti, Satellite]: adjacent
        Core2026Proof.PlayEntity(g, p, yeti);
        Core2026Proof.PlayEntity(g, p, sat);
        Check(p.UsedMana == 1, "Orbital Satellite is paid at 1 Mana");
        Check(p.Choice != null, "the first Discover-a-Draenei choice is offered");
        var firstOffers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(firstOffers.Length >= 1 && firstOffers.All(c => c.Type == CardType.MINION && c.IsRace(Race.DRAENEI)
            && c.Collectible && c.Implemented), "every offer is a collectible implemented Draenei minion");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "first Draenei Discover pick accepted");
        Check(p.Choice != null, "because an adjacent card was played this turn, a second Discover-a-Draenei choice is queued");
        var secondOffers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(secondOffers.Length >= 1 && secondOffers.All(c => c.Type == CardType.MINION && c.IsRace(Race.DRAENEI)
            && c.Collectible && c.Implemented), "every second offer is also a collectible implemented Draenei minion");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "second Draenei Discover pick accepted");
        Check(p.Choice == null && p.HandZone.Count == 2, "both discovered Draenei minions are in hand");
        Check(p.HandZone.All(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DRAENEI)
            && c.Card.Collectible && c.Card.Implemented), "the two hand cards are Draenei minion cards");

        var g2 = NewGame(CardClass.PALADIN);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, OrbitalSatellite);
        Check(p2.Choice != null, "without an adjacent card played this turn, the first Discover is offered");
        Check(g2.Process(ChooseTask.Pick(p2, p2.Choice.Choices[0])), "Draenei Discover pick accepted");
        Check(p2.Choice == null && p2.HandZone.Count == 1 && p2.HandZone[0].Card.Type == CardType.MINION
            && p2.HandZone[0].Card.IsRace(Race.DRAENEI), "only one Draenei is discovered without the adjacent-play condition");
    }

    // [GDB_844] 2-mana Hunter Common spell: Discover a Beast that costs (5) or more. Reduce its Cost by (2).
    private static void DetailedNotesCard()
    {
        CheckIdentity(DetailedNotes, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(DetailedNotes)[GameTag.DISCOVER] == 1, "GDB_844 printed Discover spell");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, DetailedNotes);
        Check(p.Choice != null, "Detailed Notes offers a Beast Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Length >= 1 && offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST)
            && c.Collectible && c.Implemented && c.Cost >= 5), "every offer is a collectible implemented Beast costing (5) or more");
        var pickedId = p.Choice.Choices[0];
        var pickedCard = g.IdEntityDic[pickedId].Card;
        Check(g.Process(ChooseTask.Pick(p, pickedId)), "Beast Discover pick accepted");
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == pickedCard.Id, "the chosen Beast is added to hand");
        Check(p.HandZone[0].Cost == Math.Max(0, pickedCard.Cost - 2), "the discovered Beast's Cost is reduced by (2)");
    }

    // [GDB_468] 10-mana 8/7 Death Knight Rare with Taunt and Reborn:
    // Deathrattle: Resurrect a different friendly Deathrattle minion.
    private static void WakenerCard()
    {
        CheckIdentity(Wakener, 10, 8, 7);
        var card = Cards.FromId(Wakener);
        Check(card.Taunt && card[GameTag.REBORN] == 1 && card.Deathrattle && card[GameTag.BATTLECRY] == 0,
            "GDB_468 printed Taunt Reborn Deathrattle body");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        var crystal = Core2026Proof.Summon(p, "GDB_100"); // 3/4 Taunt, Deathrattle: Gain 4 Armor
        var yeti = Core2026Proof.Summon(p, Yeti);
        Core2026Proof.Kill(g, crystal);
        Check(p.Hero.Armor == 4 && crystal.Zone == p.GraveyardZone,
            "fixture: a friendly Deathrattle minion (Arkonite Defense Crystal) has died");
        Core2026Proof.Play(g, p, Wakener);
        var wakener = p.BoardZone.Single(m => m.Card.Id == Wakener);
        Check(wakener.AttackDamage == 8 && wakener.Health == 7 && wakener[GameTag.TAUNT] == 1 && wakener[GameTag.REBORN] == 1,
            "Wakener enters as an 8/7 with Taunt and Reborn");
        Check(p.UsedMana == 10, "Wakener is paid at 10 Mana");
        Core2026Proof.Kill(g, wakener);
        var revived = p.BoardZone.FirstOrDefault(m => m.Card.Id == "GDB_100");
        Check(revived != null && revived.Id != crystal.Id && revived.AttackDamage == 3 && revived.Health == 4 && revived[GameTag.TAUNT] == 1,
            "Deathrattle resurrects a different friendly Deathrattle minion (Arkonite Defense Crystal 3/4 Taunt)");
        Check(wakener.Zone == p.GraveyardZone && crystal.Zone == p.GraveyardZone, "the original Wakener and original Crystal stay in the graveyard");
        var rebornWakener = p.BoardZone.FirstOrDefault(m => m.Card.Id == Wakener && m.Id != wakener.Id);
        Check(rebornWakener != null && rebornWakener.Health == 1, "Wakener's printed Reborn also resummons a 1-Health copy when it dies");
        // Arkonite Defense Crystal is a Starship Piece, so its earlier death also leaves the untouchable waiting Starship
        // Permanent on the board; count only interactive minions for the resurrected/Reborn bodies.
        Check(p.BoardZone.Interactable.Count() == 3 && yeti.Zone == p.BoardZone,
            "board holds the Yeti, the resurrected Crystal and the Reborn Wakener: interactive=" + p.BoardZone.Interactable.Count()
            + " board=[" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + "]");

        // With no other friendly Deathrattle death it must not resurrect itself.
        var g2 = NewGame(CardClass.DEATHKNIGHT);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, Wakener);
        var w2 = p2.BoardZone.Single(m => m.Card.Id == Wakener);
        Core2026Proof.Kill(g2, w2);
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == Wakener && p2.BoardZone[0].Id != w2.Id
            && p2.BoardZone[0].Health == 1, "with no other friendly Deathrattle death, it does not resurrect itself; only Reborn's 1-Health copy appears");
    }

    // [GDB_478] 3-mana Death Knight Common spell:
    // Discover a 3-Cost Deathrattle minion. Summon it with Reborn.
    private static void AssimilatingBlightCard()
    {
        CheckIdentity(AssimilatingBlight, 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId(AssimilatingBlight)[GameTag.DISCOVER] == 1, "GDB_478 printed Discover spell");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        Core2026Proof.Play(g, p, AssimilatingBlight);
        Check(p.Choice != null, "Assimilating Blight offers a Deathrattle-minion Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.Length >= 1 && offers.All(c => c.Type == CardType.MINION && c.Cost == 3 && c.Collectible && c.Implemented
            && c[GameTag.DEATHRATTLE] == 1), "every offer is a collectible implemented 3-Cost minion with Deathrattle");
        var pickedId = p.Choice.Choices[0];
        var pickedCard = g.IdEntityDic[pickedId].Card;
        Check(g.Process(ChooseTask.Pick(p, pickedId)), "Deathrattle minion Discover pick accepted");
        Check(p.Choice == null && p.HandZone.Count == 0 && p.BoardZone.Count == 1,
            "the chosen minion is summoned directly (not added to hand)");
        var summoned = p.BoardZone.Single();
        Check(summoned.Card.Id == pickedCard.Id && summoned.AttackDamage == pickedCard.ATK && summoned.Health == pickedCard.Health,
            "the summoned minion is the chosen 3-Cost Deathrattle minion with its printed stats");
        Check(summoned[GameTag.REBORN] == 1 && summoned[GameTag.HAS_BEEN_REBORN] == 0, "it is summoned with Reborn");
    }

    // [GDB_233] 10-mana Warrior Epic spell:
    // Fill your board with random 2-Cost minions that attack random enemies.
    private static void DwarfPlanetCard()
    {
        CheckIdentity(DwarfPlanet, 10, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, DwarfPlanet);
        var tokens = p.BoardZone.ToArray();
        Check(tokens.Length == 7 && tokens.All(m => m.Card.Type == CardType.MINION && m.Card.Cost == 2
            && m.Card.Collectible && m.Card.Implemented), "Dwarf Planet fills the empty board with seven random collectible implemented 2-Cost minions");
        // TITANS added Distressed Kvaldir to the implemented 2-Cost collectible pool, so the seeded picks now include
        // Imprisoned Felmaw (BT_211, Dormant 2 turns): a Dormant or Can't attack body legitimately does not attack.
        int expected = tokens.Where(m => !m.IsDormant && m.Card[GameTag.CANT_ATTACK] == 0).Sum(m => m.AttackDamage);
        Check(o.Hero.Damage == expected, "every summoned minion able to attack hit the only enemy (the enemy hero): total damage equals their Attack sum [expected="
            + expected + " actual=" + o.Hero.Damage + " tokens=" + string.Join(",", tokens.Select(m => m.Card.Id + ":" + m.AttackDamage + "/" + m.Health + "@" + m.Zone?.Type)) + "]");
        Check(o.BoardZone.Count == 0, "no enemy minions exist");

        // With one existing friendly Yeti only six minions are summoned; the existing Yeti never attacks.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        var yeti = Core2026Proof.Summon(p2, Yeti);
        Core2026Proof.Play(g2, p2, DwarfPlanet);
        var newTokens = p2.BoardZone.Where(m => m.Id != yeti.Id).ToArray();
        Check(p2.BoardZone.Count == 7 && newTokens.Length == 6 && newTokens.All(m => m.Card.Type == CardType.MINION
            && m.Card.Cost == 2 && m.Card.Collectible && m.Card.Implemented), "with one existing Yeti, six 2-Cost minions are summoned to fill the board");
        int expected2 = newTokens.Where(m => !m.IsDormant && m.Card[GameTag.CANT_ATTACK] == 0).Sum(m => m.AttackDamage);
        Check(o2.Hero.Damage == expected2, "only the newly summoned minions that can attack hit the hero; the pre-existing Yeti does not [expected="
            + expected2 + " actual=" + o2.Hero.Damage + " yetiAtk=" + yeti.AttackDamage + " tokens="
            + string.Join(",", newTokens.Select(m => m.Card.Id + ":" + m.AttackDamage + "/" + m.Health + "@" + m.Zone?.Type)) + "]");
        Check(yeti.NumAttacksThisTurn == 0 && yeti.Health == 5, "the existing Yeti never attacked and is undamaged");

        // Full board: nothing is summoned and existing minions do not attack.
        var g3 = NewGame(CardClass.WARRIOR);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        Enumerable.Range(0, 7).Select(_ => Core2026Proof.Summon(p3, Wisp)).ToArray();
        Core2026Proof.Play(g3, p3, DwarfPlanet);
        Check(p3.BoardZone.Count == 7 && p3.BoardZone.All(m => m.Card.Id == Wisp) && o3.Hero.Damage == 0,
            "on an already full board nothing is summoned and no existing minion attacks");
    }

    // [GDB_840] 2-mana 0/2 Hunter Common: Deathrattle: Summon a 3/5 Beast that attacks the lowest Health enemy.
    private static void ExtraterrestrialEggCard()
    {
        CheckIdentity(ExtraterrestrialEgg, 2, 0, 2);
        var card = Cards.FromId(ExtraterrestrialEgg);
        Check(card.Deathrattle && card[GameTag.BATTLECRY] == 0, "GDB_840 printed Deathrattle body");
        var tokenCard = Cards.FromId("GDB_840t");
        Check(tokenCard != null && tokenCard.Implemented && !tokenCard.Collectible && tokenCard.ATK == 3 && tokenCard.Health == 5
            && tokenCard.IsRace(Race.BEAST) && tokenCard.Class == CardClass.HUNTER,
            "GDB_840t Eggburster registered as a non-collectible 3/5 Hunter Beast token");

        // Lowest-Health enemy is the 1/1 Wisp; the 3/5 Beast kills it and survives the 1 retaliation.
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var o = p.Opponent;
        var wisp = Core2026Proof.Summon(o, Wisp); // 1/1
        var yeti = Core2026Proof.Summon(o, Yeti); // 4/5
        Core2026Proof.Play(g, p, ExtraterrestrialEgg);
        var egg = p.BoardZone.Single(m => m.Card.Id == ExtraterrestrialEgg);
        Check(egg.AttackDamage == 0 && egg.Health == 2 && egg[GameTag.DEATHRATTLE] == 1, "Extraterrestrial Egg enters as a 0/2 with Deathrattle");
        Core2026Proof.Kill(g, egg);
        var burster = p.BoardZone.SingleOrDefault(m => m.Card.Id == "GDB_840t");
        Check(burster != null && burster.AttackDamage == 3 && burster.Health == 4 && burster.IsRace(Race.BEAST),
            "Deathrattle summons the 3/5 Beast, which takes 1 retaliation from the Wisp and survives at 3/4");
        Check(wisp.Zone == o.GraveyardZone, "the 3/5 Beast attacks the lowest Health enemy (the 1/1 Wisp) and kills it");
        Check(yeti.Zone == o.BoardZone && yeti.Health == 5 && o.Hero.Damage == 0,
            "higher-Health enemies (the 4/5 Yeti and 30-Health hero) are not attacked");

        // No enemy minion: the enemy hero is the only enemy and is attacked for 3.
        var g2 = NewGame(CardClass.HUNTER);
        var p2 = g2.Player1;
        var o2 = p2.Opponent;
        Core2026Proof.Play(g2, p2, ExtraterrestrialEgg);
        var egg2 = p2.BoardZone.Single(m => m.Card.Id == ExtraterrestrialEgg);
        Core2026Proof.Kill(g2, egg2);
        var b2 = p2.BoardZone.Single(m => m.Card.Id == "GDB_840t");
        Check(o2.Hero.Damage == 3 && b2.Health == 5 && b2.Zone == p2.BoardZone,
            "with no enemy minions the Eggburster attacks the enemy hero for 3 and stays a 3/5");

        // Enemy hero at 4 Health is lower than the 4/5 Yeti (5 Health), so the hero is the lowest-Health enemy.
        var g3 = NewGame(CardClass.HUNTER);
        var p3 = g3.Player1;
        var o3 = p3.Opponent;
        var yeti3 = Core2026Proof.Summon(o3, Yeti);
        o3.Hero.Damage = 26; // hero at 4 Health
        Core2026Proof.Play(g3, p3, ExtraterrestrialEgg);
        var egg3 = p3.BoardZone.Single(m => m.Card.Id == ExtraterrestrialEgg);
        Core2026Proof.Kill(g3, egg3);
        Check(o3.Hero.Health == 1 && o3.Hero.Damage == 29 && yeti3.Health == 5,
            "the enemy hero at 4 Health is lower than the 4/5 Yeti (5 Health) and is the lowest Health enemy attacked (4 -> 1)");
    }

    // [GDB_235] 5-mana 3/6 Warrior Legendary Draenei:
    // After this attacks, all other friendly minions can attack again (except Exarch Akama).
    private static void ExarchAkamaCard()
    {
        CheckIdentity(ExarchAkama, 5, 3, 6);
        var card = Cards.FromId(ExarchAkama);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.ELITE] == 1 && card[GameTag.TRIGGER_VISUAL] == 1
            && card[GameTag.BATTLECRY] == 0, "GDB_235 printed Legendary Draenei attack-trigger body");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var o = p.Opponent;
        Core2026Proof.Play(g, p, ExarchAkama);
        var akama = p.BoardZone.Single(m => m.Card.Id == ExarchAkama);
        var yeti = Core2026Proof.Summon(p, Yeti);
        var wisp = Core2026Proof.Summon(p, Wisp);
        Check(akama.AttackDamage == 3 && akama.Health == 6, "Exarch Akama enters as a 3/6");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // back on the controller's turn: all three friendly minions are ready
        Core2026Proof.Attack(g, yeti, o.Hero); // 4 damage
        Core2026Proof.Attack(g, wisp, o.Hero); // 1 damage
        Check(o.Hero.Damage == 5, "the Yeti (4) and Wisp (1) attacked the enemy hero and are exhausted");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id)
            && !p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == wisp.Id),
            "the exhausted Yeti and Wisp have no attack option before Akama attacks");
        Core2026Proof.Attack(g, akama, o.Hero); // 3 damage, fires AFTER_ATTACK
        Check(o.Hero.Damage == 8, "Akama's attack deals 3 to the enemy hero (total 8)");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id)
            && p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == wisp.Id),
            "after Akama attacks, both other friendly minions can attack again");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == akama.Id),
            "Exarch Akama itself cannot attack again");
        Core2026Proof.Attack(g, yeti, o.Hero); // +4 = 12
        Core2026Proof.Attack(g, wisp, o.Hero); // +1 = 13
        Check(o.Hero.Damage == 13, "the refreshed Yeti and Wisp attack again for 4 and 1 (total 13)");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id)
            && !p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == akama.Id),
            "after attacking again the Yeti is exhausted and Akama still cannot attack");
    }

    // [GDB_227] 2-mana Warrior Rare spell: Discover a spell. Spend 2 Armor to Discover another.
    private static void JettisonCard()
    {
        CheckIdentity(Jettison, 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId(Jettison)[GameTag.DISCOVER] == 1, "GDB_227 printed Discover spell");

        // 2 Armor: spent, two spell Discovers.
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Armor = 2;
        Core2026Proof.Play(g, p, Jettison);
        Check(p.UsedMana == 2, "Jettison is paid at 2 Mana");
        Check(p.Choice != null && p.Hero.Armor == 0, "with 2 Armor, Jettison spends it (2 -> 0) and offers a spell Discover");
        var offers1 = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers1.Length >= 1 && offers1.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented),
            "every offer is a collectible implemented spell");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "first spell Discover accepted");
        Check(p.Choice != null, "after spending 2 Armor, a second spell Discover is offered");
        var offers2 = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers2.Length >= 1 && offers2.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented),
            "every second offer is also a collectible implemented spell");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "second spell Discover accepted");
        Check(p.Choice == null && p.HandZone.Count == 2
            && p.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Card.Collectible && c.Card.Implemented),
            "two discovered spells are in hand");

        // Only 1 Armor: not spent, one Discover.
        var g2 = NewGame(CardClass.WARRIOR);
        var p2 = g2.Player1;
        p2.Hero.Armor = 1;
        Core2026Proof.Play(g2, p2, Jettison);
        Check(p2.Choice != null && p2.Hero.Armor == 1, "with only 1 Armor, no Armor is spent and the first Discover is still offered");
        Check(g2.Process(ChooseTask.Pick(p2, p2.Choice.Choices[0])), "single spell Discover accepted");
        Check(p2.Choice == null && p2.HandZone.Count == 1 && p2.HandZone[0].Card.Type == CardType.SPELL
            && p2.HandZone[0].Card.Collectible, "only one spell is discovered without 2 Armor to spend");

        // 0 Armor: one Discover, Armor stays 0.
        var g3 = NewGame(CardClass.WARRIOR);
        var p3 = g3.Player1;
        Core2026Proof.Play(g3, p3, Jettison);
        Check(p3.Choice != null && p3.Hero.Armor == 0, "with 0 Armor, the first Discover is offered and Armor stays 0");
        Check(g3.Process(ChooseTask.Pick(p3, p3.Choice.Choices[0])), "zero-Armor spell Discover accepted");
        Check(p3.Choice == null && p3.HandZone.Count == 1 && p3.HandZone[0].Card.Type == CardType.SPELL,
            "only one spell is discovered with 0 Armor");
    }

    // [GDB_441] + GDB_441e: 3-mana 2/4 Priest Rare Draenei:
    // Whenever another minion is Overhealed, give it that much extra Health.
    private static void AnchoriteCard()
    {
        CheckIdentity(Anchorite, 3, 2, 4);
        var card = Cards.FromId(Anchorite);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.TRIGGER_VISUAL] == 1 && card[GameTag.BATTLECRY] == 0,
            "GDB_441 printed Draenei Overheal listener body");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, Anchorite);
        var anchorite = p.BoardZone.Single(m => m.Card.Id == Anchorite);
        var yeti = Core2026Proof.Summon(p, Yeti);
        Check(anchorite.AttackDamage == 2 && anchorite.Health == 4 && yeti.Health == 5,
            "fixture: Anchorite 2/4 and a healthy 4/5 Yeti");
        yeti.Damage = 3; // missing 3 Health -> currently 2/5
        HealingRules.Heal(anchorite, new ICharacter[] { yeti }, 5);
        Check(yeti.Health == 7 && yeti.AttackDamage == 4,
            "healing the damaged Yeti for 5 (missing 3) overheals by 2, and Anchorite gives it +2 extra Health: 2/5 -> healed to 5 -> 7 Health");
        Check(yeti.AppliedEnchantments != null && yeti.AppliedEnchantments.Any(e => e.Card.Id == "GDB_441e"),
            "the extra Health is carried by the printed GDB_441e Devotion enchantment");
        Check(anchorite.Health == 4 && (anchorite.AppliedEnchantments == null
            || !anchorite.AppliedEnchantments.Any(e => e.Card.Id == "GDB_441e")), "Anchorite is not changed by a heal on another minion");

        // Heal equal to missing Health: no Overheal, no extra Health.
        var g2 = NewGame(CardClass.PRIEST);
        var p2 = g2.Player1;
        Core2026Proof.Play(g2, p2, Anchorite);
        var a2 = p2.BoardZone.Single(m => m.Card.Id == Anchorite);
        var y2 = Core2026Proof.Summon(p2, Yeti);
        y2.Damage = 3;
        HealingRules.Heal(a2, new ICharacter[] { y2 }, 3);
        Check(y2.Health == 5 && (y2.AppliedEnchantments == null || !y2.AppliedEnchantments.Any(e => e.Card.Id == "GDB_441e")),
            "a heal that only restores missing Health (no overheal) grants no extra Health");

        // Anchorite overhealed itself: not "another minion" for itself.
        var g3 = NewGame(CardClass.PRIEST);
        var p3 = g3.Player1;
        Core2026Proof.Play(g3, p3, Anchorite);
        var a3 = p3.BoardZone.Single(m => m.Card.Id == Anchorite);
        a3.Damage = 2;
        HealingRules.Heal(a3, new ICharacter[] { a3 }, 4);
        Check(a3.Health == 4 && (a3.AppliedEnchantments == null || !a3.AppliedEnchantments.Any(e => e.Card.Id == "GDB_441e")),
            "overhealing Anchorite itself does not trigger its own 'another minion' effect");
    }

    // [GDB_470] 6-mana 5/5 Death Knight Legendary Draenei:
    // Battlecry: The next card you play this turn costs Corpses instead of Mana.
    private static void MaladaarCard()
    {
        CheckIdentity(Maladaar, 6, 5, 5);
        var card = Cards.FromId(Maladaar);
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1,
            "GDB_470 printed Legendary Draenei Battlecry body");

        var g = NewGame(CardClass.DEATHKNIGHT, enableCorpses: true);
        var p = g.Player1;
        CorpseRules.Gain(p, 10);
        Check(CorpseRules.Available(p) == 10, "fixture: 10 Corpses available");
        Core2026Proof.Play(g, p, Maladaar);
        var body = p.BoardZone.Single(m => m.Card.Id == Maladaar);
        Check(body.AttackDamage == 5 && body.Health == 5 && p.UsedMana == 6, "Maladaar enters as a 5/5 for 6 Mana");
        Check(CorpseRules.Available(p) == 10, "paying Maladaar's own cost uses Mana, not Corpses");
        var yeti = Core2026Proof.Add(p, Yeti);
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == yeti.Id);
        Check(task != null && g.Process(task), "the next card (4-Cost Yeti) is legal using the Corpses alternate cost");
        var playedYeti = p.BoardZone.SingleOrDefault(m => m.Id == yeti.Id);
        Check(playedYeti != null && playedYeti.AttackDamage == 4 && playedYeti.Health == 5, "the Yeti resolves as a 4/5");
        Check(p.UsedMana == 6 && CorpseRules.Available(p) == 6,
            "the next card costs Corpses instead of Mana: 4 Corpses spent (10 -> 6), UsedMana stays 6");
        Core2026Proof.Play(g, p, Yeti);
        Check(p.UsedMana == 4 && CorpseRules.Available(p) == 6,
            "the following card pays Mana again (4 Mana for a second Yeti) and spends no Corpses");

        // The rule expires at the end of the turn.
        var g2 = NewGame(CardClass.DEATHKNIGHT, enableCorpses: true);
        var p2 = g2.Player1;
        CorpseRules.Gain(p2, 10);
        Core2026Proof.Play(g2, p2, Maladaar);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        var y2 = Core2026Proof.Add(p2, Yeti);
        p2.BaseMana = 10;
        p2.UsedMana = 0;
        p2.TemporaryMana = 0;
        var t2 = p2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == y2.Id);
        Check(t2 != null && g2.Process(t2), "next-turn Yeti play accepted");
        Check(p2.UsedMana == 4 && CorpseRules.Available(p2) == 10,
            "the Corpses-payment rule expires at end of turn: the next turn's card pays 4 Mana and no Corpses");

        // Only affordable when the next card's Cost is covered by available Corpses.
        var g3 = NewGame(CardClass.DEATHKNIGHT, enableCorpses: true);
        var p3 = g3.Player1;
        CorpseRules.Gain(p3, 2);
        Core2026Proof.Play(g3, p3, Maladaar);
        var y3 = Core2026Proof.Add(p3, Yeti);
        var w3 = Core2026Proof.Add(p3, "CS2_120"); // 2-Cost River Crocolisk
        Check(!p3.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == y3.Id),
            "with only 2 Corpses, the 4-Cost Yeti cannot be paid with Corpses and is not offered");
        var tw = p3.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == w3.Id);
        Check(tw != null && g3.Process(tw), "the 2-Cost River Crocolisk is legal using the 2 available Corpses");
        Check(p3.UsedMana == 6 && CorpseRules.Available(p3) == 0,
            "the 2-Cost Crocolisk spends 2 Corpses instead of 2 Mana (2 -> 0) and UsedMana stays 6");
    }
}
