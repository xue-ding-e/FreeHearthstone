using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Conditions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Madness at the Darkmoon Faire batch (WildDarkmoonBatch): deterministic runtime proofs for every DMF_* card
// registered by the batch and its printed tokens. Each proof builds a real Game, plays cards through the public
// play options, and asserts the resulting zones, stats, costs and triggers.
internal static class DarkmoonBatchProof
{
    private const string Yeti = "CS2_182";      // 4-mana 4/5 Neutral
    private const string Croc = "CS2_120";      // 2-mana 2/3 Beast
    private const string Wisp = "CS2_231";      // 0-mana 1/1 Undead
    private const string Recruit = "CS2_101t";  // 1-mana 1/1 Silver Hand Recruit token
    private const string Fireball = "CS2_029";  // 4-mana Mage spell: Deal $6 damage
    private const string TrapA = "EX1_610";     // Explosive Trap
    private const string TrapB = "EX1_609";     // Snipe
    private const string TrapC = "EX1_554";     // Snake Trap
    private const string SearingTotem = "CS2_050";
    private const string StoneclawTotem = "CS2_051";
    private const string WrathTotem = "CS2_052";

    private static readonly (string Id, int Dbf)[] CollectibleDmf =
    {
        ("DMF_057", 61449), ("DMF_065", 61616), ("DMF_066", 61620), ("DMF_070", 61629),
        ("DMF_071", 61635), ("DMF_079", 61672), ("DMF_084", 61690), ("DMF_085", 61699),
        ("DMF_086", 61700), ("DMF_091", 61898), ("DMF_100", 61176), ("DMF_103", 61179),
        ("DMF_104", 61180), ("DMF_110", 61202), ("DMF_115", 61207), ("DMF_119", 61648),
        ("DMF_120", 61642), ("DMF_121", 61643), ("DMF_189", 61297), ("DMF_191", 61299),
        ("DMF_194", 61305), ("DMF_202", 60892), ("DMF_219", 61125), ("DMF_221", 61127),
        ("DMF_226", 61132), ("DMF_231", 61137), ("DMF_235", 61186), ("DMF_237", 61188),
        ("DMF_238", 61189), ("DMF_240", 61191), ("DMF_520", 61235), ("DMF_521", 61237),
        ("DMF_522", 61238), ("DMF_523", 61242), ("DMF_525", 61248), ("DMF_528", 61252),
        ("DMF_529", 61262), ("DMF_530", 61263), ("DMF_531", 61426), ("DMF_532", 61428),
        ("DMF_533", 61884), ("DMF_702", 61224), ("DMF_704", 61226), ("DMF_705", 61227),
        ("DMF_706", 61228), ("DMF_709", 61663), ("DMF_732", 61604), ("DMF_733", 61605),
        ("DMF_053", 61434), ("DMF_055", 61436), ("DMF_060", 61461), ("DMF_081", 61676),
        ("DMF_106", 61584), ("DMF_111", 61203), ("DMF_125", 62049), ("DMF_217", 61123),
        ("DMF_225", 61131), ("DMF_227", 61133), ("DMF_241", 61192),
        ("DMF_700", 61222), ("DMF_734", 61606), ("DMF_514", 61157),
        ("DMF_054", 61435), ("DMF_061", 61462), ("DMF_064", 61581), ("DMF_073", 61639), ("DMF_078", 61670),
        ("DMF_080", 61674), ("DMF_082", 61677), ("DMF_083", 61679), ("DMF_090", 61846), ("DMF_101", 61177),
        ("DMF_117", 61254), ("DMF_118", 61646), ("DMF_124", 61685), ("DMF_163", 60926), ("DMF_174", 60979),
        ("DMF_184", 61268), ("DMF_186", 61283), ("DMF_244", 61218), ("DMF_247", 61269), ("DMF_248", 61271),
        ("DMF_517", 61168), ("DMF_526", 61249), ("DMF_701", 61223), ("DMF_703", 61225), ("DMF_730", 61602),
        ("DMF_062", 61580), ("DMF_068", 61625), ("DMF_069", 61626), ("DMF_113", 61205), ("DMF_188", 61308),
        ("DMF_222", 61128), ("DMF_223", 61129), ("DMF_707", 61229), ("DMF_708", 61230),
        ("DMF_102", 61178), ("DMF_116", 61208), ("DMF_229", 61135), ("DMF_249", 61273), ("DMF_518", 61169), ("DMF_534", 61885),
        ("DMF_107", 61585), ("DMF_230", 61136),
        ("DMF_108", 61587), ("DMF_123", 61683),
        ("DMF_089", 61842), ("DMF_109", 61589), ("DMF_513", 61156),
        ("DMF_224", 61130), ("DMF_524", 61246),
        ("DMF_087", 61702), ("DMF_105", 61291), ("DMF_254", 61503),
    };

    private static readonly (string Id, int Dbf)[] CollectibleYop =
    {
        ("YOP_002", 61940), ("YOP_013", 61951), ("YOP_014", 61952), ("YOP_019", 61957),
        ("YOP_020", 61958), ("YOP_022", 61960), ("YOP_023", 61961), ("YOP_026", 61964),
        ("YOP_027", 61965), ("YOP_028", 61966), ("YOP_030", 61968), ("YOP_032", 61970),
        ("YOP_033", 61971),
        ("YOP_005", 61943), ("YOP_009", 61947), ("YOP_016", 61954), ("YOP_035", 61973),
        ("YOP_003", 61941), ("YOP_007", 61945), ("YOP_011", 61949), ("YOP_015", 61953), ("YOP_025", 61963),
        ("YOP_010", 61948), ("YOP_021", 61959),
        ("YOP_006", 61944), ("YOP_008", 61946),
        ("YOP_004", 61942), ("YOP_012", 61950),
    };

    private static readonly (string Id, int Dbf)[] Tokens =
    {
        ("DMF_057o", 61457), ("DMF_065t", 61617), ("DMF_065e", 61618), ("DMF_071e", 61634),
        ("DMF_086e", 61701), ("DMF_091e2", 62046), ("DMF_100t", 61583), ("DMF_104t", 61695),
        ("DMF_119e", 61883), ("DMF_120e2", 63483), ("DMF_121e2", 62100), ("DMF_189e", 62110),
        ("DMF_219e", 62073), ("DMF_235e", 61194), ("DMF_237e", 61704), ("DMF_238t", 62190),
        ("DMF_240e", 61200), ("DMF_520e", 61236), ("DMF_521t", 62240), ("DMF_523t", 61243),
        ("DMF_530e", 63566), ("DMF_531e", 63160), ("DMF_533t", 63273), ("DMF_702e", 61232),
        ("DMF_705e", 63225), ("DMF_706t", 63226), ("DMF_709e", 61664),
        ("DMF_053e", 62043), ("DMF_055e", 62044), ("DMF_061t2", 61465),
        ("YOP_014e", 62003), ("YOP_019t", 61980), ("YOP_022e", 62958), ("YOP_026e", 63818),
        ("DMF_734e", 67283), ("YOP_005t", 62031), ("DMF_514t", 61591), ("DMF_514t2", 61592),
        ("DMF_054e", 66622), ("DMF_061a", 61463), ("DMF_061b", 61464), ("DMF_061t", 61466), ("DMF_064t", 62076),
        ("DMF_073t", 61638), ("DMF_078t", 61671), ("DMF_080t", 61675), ("DMF_082e", 63484), ("DMF_082t", 61678),
        ("DMF_083t", 61688), ("DMF_090t", 61848), ("DMF_090e2", 64463), ("DMF_090e", 61938),
        ("DMF_101t", 61290), ("DMF_117t", 61666), ("DMF_117t2", 61667), ("DMF_118t", 62039),
        ("DMF_124t", 62074), ("DMF_163t", 61624), ("DMF_174t", 61623), ("DMF_184t", 61277),
        ("DMF_186a", 61668), ("DMF_244t", 61219), ("DMF_247t", 61270), ("DMF_248t", 61272), ("DMF_517a", 61630),
        ("DMF_526a", 61427), ("DMF_526e", 61250), ("DMF_701t", 61655), ("DMF_703t", 63268), ("DMF_703t2", 63269),
        ("DMF_730t", 61608), ("DMF_730e", 61607), ("YOP_003t", 61976), ("YOP_007e", 67372), ("YOP_011t", 61981),
        ("YOP_015t", 62001), ("YOP_015e", 62002), ("YOP_025t", 63080),
        ("DMF_069e", 62045), ("DMF_113e", 61209), ("DMF_188e2", 62047), ("DMF_222e", 61142), ("DMF_223t", 61150),
        ("DMF_229e", 61148), ("DMF_229e2", 63540), ("DMF_249e", 63537),
        ("YOP_008e", 62794),
        ("DMF_524e", 61247),
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    private static Game NewGame(string[] p1Hand = null, string[] p1Deck = null, string[] p2Hand = null,
        string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.WARRIOR, int seed = 31, bool raw = false)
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
            // Starting hands and decks are staged exactly as given: no opening draws disturb the fixtures.
            Player1SkipOpeningDraws = true,
            Player2SkipOpeningDraws = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            Player1StartingHand = p1Hand ?? new string[0],
            Player2StartingHand = p2Hand ?? new string[0],
            Player1StartingBoard = p1Board,
            Player2StartingBoard = p2Board
        };
        var game = new Game(config);
        game.StartGame();
        // Raw fixtures keep the cards staged by StartGame itself (original deck entities with their real ids), which
        // origin-sensitive rules such as "cards in your deck that didn't start there" need.
        if (raw) { game.DeathProcessingAndAuraUpdate(); return game; }
        // Stage exact hands and decks: opening draws and the turn-one draw are undone so fixtures are deterministic.
        foreach (var c in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in c.HandZone.ToArray()) c.SetasideZone.Add(c.HandZone.Remove(card));
            foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        }
        var p1Ids = p1Hand ?? new string[0];
        for (int i = 0; i < p1Ids.Length; i++) game.Player1.HandZone.Add(Entity.FromCard(game.Player1, Cards.FromId(p1Ids[i])));
        var p2Ids = p2Hand ?? new string[0];
        for (int i = 0; i < p2Ids.Length; i++) game.Player2.HandZone.Add(Entity.FromCard(game.Player2, Cards.FromId(p2Ids[i])));
        var d1 = p1Deck ?? Enumerable.Repeat(Yeti, 20).ToArray();
        for (int i = 0; i < d1.Length; i++) game.Player1.DeckZone.Add(Entity.FromCard(game.Player1, Cards.FromId(d1[i])), i);
        var d2 = p2Deck ?? Enumerable.Repeat(Croc, 20).ToArray();
        for (int i = 0; i < d2.Length; i++) game.Player2.DeckZone.Add(Entity.FromCard(game.Player2, Cards.FromId(d2[i])), i);
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    private static IPlayable PlayToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static Minion Summon(Game game, Controller c, string id)
    {
        var minion = (Minion)Entity.FromCard(c, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, c.Hero);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10, int chooseOne = 0)
    {
        GiveMana(c, mana);
        var task = c.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && ReferenceEquals(t.Source, card)
            && (chooseOne == 0 ? t.ChooseOne <= 0 : t.ChooseOne == chooseOne)
            && (target == null || ReferenceEquals(t.Target, target)));
        Check(task != null && game.Process(task), "play card accepted: " + card.Card.Id);
    }

    private static void PlayFromHand(Game game, Controller c, string id, ICharacter target = null, int mana = 10, int chooseOne = 0)
        => PlayCard(game, c, InHand(c, id), target, mana, chooseOne);

    // Plays the 10-cost vanilla trigger minion DMF_188 from a hand holding it beside a Corrupt card: the play costs
    // strictly more than every registered Corrupt card, so the shared rule upgrades the named card in place.
    private static IPlayable PlayHigherCostAndCorrupt(Game game, Controller c, string baseId, string expectedId)
    {
        GiveMana(c, 10);
        PlayCard(game, c, InHand(c, "DMF_188"), mana: 10);
        var upgraded = c.HandZone.FirstOrDefault(x => x.Card.Id == expectedId);
        Check(upgraded != null, baseId + " upgrades to " + expectedId + " after a strictly higher-cost play; hand="
            + string.Join(",", c.HandZone.Select(x => x.Card.Id)));
        return upgraded;
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static void Kill(Game game, IPlayable minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    [GroupProof("darkmoon-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(LunarEclipse, "DMF_057 Lunar Eclipse");
        RunCase(BananaVendor, "DMF_065 Banana Vendor");
        RunCase(KnifeVendor, "DMF_066 Knife Vendor");
        RunCase(DarkmoonRabbit, "DMF_070 Darkmoon Rabbit");
        RunCase(Tenwu, "DMF_071 Tenwu of the Red Smoke");
        RunCase(InconspicuousRider, "DMF_079 Inconspicuous Rider");
        RunCase(JewelOfNZoth, "DMF_084 Jewel of N'Zoth");
        RunCase(DarkmoonTonk, "DMF_085 Darkmoon Tonk");
        RunCase(PettingZoo, "DMF_086 Petting Zoo");
        RunCase(WrigglingHorror, "DMF_091 Wriggling Horror");
        RunCase(ConfectionCyclone, "DMF_100 Confection Cyclone");
        RunCase(MaskOfCThun, "DMF_103 Mask of C'Thun");
        RunCase(GrandFinale, "DMF_104 Grand Finale");
        RunCase(FireBreather, "DMF_110 Fire Breather");
        RunCase(RevenantRascal, "DMF_115 Revenant Rascal");
        RunCase(WickedWhispers, "DMF_119 Wicked Whispers");
        RunCase(NazmaniBloodweaver, "DMF_120 Nazmani Bloodweaver");
        RunCase(FortuneTeller, "DMF_121 Fortune Teller");
        RunCase(CostumedEntertainer, "DMF_189 Costumed Entertainer");
        RunCase(Showstopper, "DMF_191 Showstopper");
        RunCase(RedscaleDragontamer, "DMF_194 Redscale Dragontamer");
        RunCase(DerailedCoaster, "DMF_202 Derailed Coaster");
        RunCase(RelentlessPursuit, "DMF_219 Relentless Pursuit");
        RunCase(FelscreamBlast, "DMF_221 Felscream Blast");
        RunCase(BladedLady, "DMF_226 Bladed Lady");
        RunCase(Zai, "DMF_231 Zai, the Incredible");
        RunCase(BalloonMerchant, "DMF_235 Balloon Merchant");
        RunCase(CarnivalBarker, "DMF_237 Carnival Barker");
        RunCase(HammerOfTheNaaru, "DMF_238 Hammer of the Naaru");
        RunCase(Lothraxion, "DMF_240 Lothraxion the Redeemed");
        RunCase(ParadeLeader, "DMF_520 Parade Leader");
        RunCase(SwordEater, "DMF_521 Sword Eater");
        RunCase(Minefield, "DMF_522 Minefield");
        RunCase(BumperCar, "DMF_523 Bumper Car");
        RunCase(RingmasterWhatley, "DMF_525 Ringmaster Whatley");
        RunCase(TentTrasher, "DMF_528 Tent Trasher");
        RunCase(EtcGodOfMetal, "DMF_529 E.T.C., God of Metal");
        RunCase(FeatOfStrength, "DMF_530 Feat of Strength");
        RunCase(StageHand, "DMF_531 Stage Hand");
        RunCase(CircusAmalgam, "DMF_532 Circus Amalgam");
        RunCase(RingMatron, "DMF_533 Ring Matron");
        RunCase(Stormstrike, "DMF_702 Stormstrike");
        RunCase(CagematchCustodian, "DMF_704 Cagematch Custodian");
        RunCase(WhackAGnollHammer, "DMF_705 Whack-A-Gnoll Hammer");
        RunCase(DeathmatchPavilion, "DMF_706 Deathmatch Pavilion");
        RunCase(GrandTotemEysor, "DMF_709 Grand Totem Eys'or");
        RunCase(CenarionWard, "DMF_732 Cenarion Ward");
        RunCase(Kiri, "DMF_733 Kiri, Chosen of Elune");
        RunCase(BloodOfGhuun, "DMF_053 Blood of G'huun");
        RunCase(IdolOfYShaarj, "DMF_055 Idol of Y'Shaarj");
        RunCase(UmbralOwl, "DMF_060 Umbral Owl");
        RunCase(KthirRitualist, "DMF_081 K'thir Ritualist");
        RunCase(OccultConjurer, "DMF_106 Occult Conjurer");
        RunCase(ManariMosher, "DMF_111 Man'ari Mosher");
        RunCase(SafetyInspector, "DMF_125 Safety Inspector");
        RunCase(OutcastDiscountAuras, "DMF_217 Line Hopper / YOP_030 Felfire Deadeye");
        RunCase(ThrowGlaive, "DMF_225 Throw Glaive");
        RunCase(DreadlordsBite, "DMF_227 Dreadlord's Bite");
        RunCase(HighExarchYrel, "DMF_241 High Exarch Yrel");
        RunCase(Felsaber, "YOP_002 Felsaber");
        RunCase(SpikedWheel, "YOP_013 Spiked Wheel");
        RunCase(Ironclad, "YOP_014 Ironclad");
        RunCase(ConjureManaBiscuit, "YOP_019 Conjure Mana Biscuit");
        RunCase(GlacierRacer, "YOP_020 Glacier Racer");
        RunCase(Mistrunner, "YOP_022 Mistrunner");
        RunCase(Landslide, "YOP_023 Landslide");
        RunCase(ArborUp, "YOP_026 Arbor Up");
        RunCase(BolaShot, "YOP_027 Bola Shot");
        RunCase(Saddlemaster, "YOP_028 Saddlemaster");
        RunCase(ArmorVendor, "YOP_032 Armor Vendor");
        RunCase(Backfire, "YOP_033 Backfire");
        RunCase(Revolve, "DMF_700 Revolve");
        RunCase(Greybough, "DMF_734 Greybough");
        RunCase(Barricade, "YOP_005 Barricade");
        RunCase(Rally, "YOP_009 Rally!");
        RunCase(TicketMaster, "DMF_514 Ticket Master");
        RunCase(SparkjoyCheat, "YOP_016 Sparkjoy Cheat");
        RunCase(Moonfang, "YOP_035 Moonfang");
        RunCase(CorruptMinionUpgrades, "Corrupt keyword/stat upgrades");
        RunCase(CorruptInsight, "DMF_054 Insight");
        RunCase(CorruptFaireArborist, "DMF_061 Faire Arborist");
        RunCase(CorruptDarkmoonStatue, "DMF_082 Darkmoon Statue");
        RunCase(CorruptDontFeedTheAnimals, "DMF_090 Don't Feed the Animals");
        RunCase(CorruptFireworkElemental, "DMF_101 Firework Elemental");
        RunCase(CorruptCascadingDisaster, "DMF_117 Cascading Disaster");
        RunCase(CorruptTickatus, "DMF_118 Tickatus");
        RunCase(CorruptHorrendousGrowth, "DMF_124 Horrendous Growth");
        RunCase(CorruptCarnivalClown, "DMF_163 Carnival Clown");
        RunCase(CorruptCircusMedic, "DMF_174 Circus Medic");
        RunCase(CorruptAuspiciousSpirits, "DMF_186 Auspicious Spirits");
        RunCase(CorruptDayAtTheFaire, "DMF_244 Day at the Faire");
        RunCase(CorruptFelsteelExecutioner, "DMF_248 Felsteel Executioner");
        RunCase(CorruptStageDive, "DMF_526 Stage Dive");
        RunCase(CorruptDunkTank, "DMF_701 Dunk Tank");
        RunCase(CorruptPitMaster, "DMF_703 Pit Master");
        RunCase(CorruptMoontouchedAmulet, "DMF_730 Moontouched Amulet");
        RunCase(CorruptLibramOfJudgment, "YOP_011 Libram of Judgment");
        RunCase(CorruptAttackSpell, "YOP_015 Attack spell");
        RunCase(LuckysoulHoarder, "YOP_003 Luckysoul Hoarder");
        RunCase(DarkInquisitorXanesh, "YOP_007 Dark Inquisitor Xanesh");
        RunCase(Gyreworm, "DMF_062 Gyreworm");
        RunCase(OptimisticOgre, "DMF_068 Optimistic Ogre");
        RunCase(ClawMachine, "DMF_069 Claw Machine");
        RunCase(FreeAdmission, "DMF_113 Free Admission");
        RunCase(YShaarjDefiler, "DMF_188 Y'Shaarj, the Defiler");
        RunCase(RedeemedPariah, "DMF_222 Redeemed Pariah");
        RunCase(RenownedPerformer, "DMF_223 Renowned Performer");
        RunCase(Magicfin, "DMF_707 Magicfin");
        RunCase(InaraStormcrash, "DMF_708 Inara Stormcrash");
        RunCase(GameMaster, "DMF_102 Game Master");
        RunCase(NamelessOne, "DMF_116 The Nameless One");
        RunCase(Stiltstepper, "DMF_229 Stiltstepper");
        RunCase(Acrobatics, "DMF_249 Acrobatics");
        RunCase(MalevolentStrike, "DMF_518 Malevolent Strike");
        RunCase(DeckOfChaos, "DMF_534 Deck of Chaos");
        RunCase(ImprisonedCelestial, "YOP_010 Imprisoned Celestial");
        RunCase(ImprisonedPhoenix, "YOP_021 Imprisoned Phoenix");
        RunCase(Lightsteed, "YOP_008 Lightsteed");
        RunCase(Ilgynoth, "DMF_230 Il'gynoth");
        RunCase(RiggedFaireGame, "DMF_107 Rigged Faire Game");
        RunCase(Hysteria, "YOP_006 Hysteria");
        RunCase(DeckOfLunacy, "DMF_108 Deck of Lunacy");
        RunCase(OpenTheCages, "DMF_123 Open the Cages");
        RunCase(EnvoyRustwix, "YOP_004 Envoy Rustwix");
        RunCase(Deathwarden, "YOP_012 Deathwarden");
        RunCase(MaximaBlastenheimer, "DMF_089 Maxima");
        RunCase(Sayge, "DMF_109 Sayge, Seer of Darkmoon");
        RunCase(CurrentReprintSecretHistory, "258741 reprinted Secret before DMF_102 and DMF_109");
        RunCase(ShadowClone, "DMF_513 Shadow Clone");
        RunCase(ExpendablePerformers, "DMF_224 Expendable Performers");
        RunCase(RingmastersBaton, "DMF_524 Ringmaster's Baton");
        RunCase(TramplingRhino, "DMF_087 Trampling Rhino");
        Console.WriteLine("PASS darkmoon-batch: " + (CollectibleDmf.Length + CollectibleYop.Length) + " cards (" + CollectibleDmf.Length + " DMF + " + CollectibleYop.Length + " YOP) and " + Tokens.Length + " tokens registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("darkmoon-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        foreach (var (id, dbf) in CollectibleDmf.Concat(CollectibleYop))
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " identity");
            Check(card.Collectible && card.Implemented && card.ExcludeFromLegacyRandomPools, id + " registered implemented, collectible and out of legacy random pools");
            Check((int)card.Set == 1466 && card[GameTag.PREMIUM] == 0, id + " is a Darkmoon Faire printing");
            Check(EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " registered as an effect module");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check(!OfflinePoolPolicy.Load().IsStandard(card), id + " is not part of the Standard pool");
        }
        foreach (var (id, dbf) in Tokens)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Id == id, id + " dbf " + dbf + " token identity");
            Check(!card.Collectible && card.ExcludeFromLegacyRandomPools && card.Implemented, id + " token registered, non-collectible, out of legacy pools");
            Check(EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " token registered as an effect module");
        }
        Check(Cards.FromId("DMF_070")[GameTag.RUSH] == 1 && Cards.FromId("DMF_070")[GameTag.POISONOUS] == 1, "DMF_070 printed Rush/Poisonous");
        Check(Cards.FromId("DMF_532").Taunt && Cards.FromId("DMF_532").IsRace(Race.ALL), "DMF_532 printed Taunt and CARDRACE=ALL");
        Check(Cards.FromId("DMF_532").IsRace(Race.BEAST) && Cards.FromId("DMF_532").IsRace(Race.MURLOC) && Cards.FromId("DMF_532").IsRace(Race.DEMON) && Cards.FromId("DMF_532").IsRace(Race.MECHANICAL) && Cards.FromId("DMF_532").IsRace(Race.TOTEM), "Circus Amalgam answers every minion type query");
        Check(Cards.FromId("DMF_004") is { Implemented: true, Collectible: true }
            && EffectModules.ByDbfId.GetValueOrDefault(60445) == "DMF_004",
            "DMF_004 is implemented by the special-tail batch (Wheel of Fate; proof in SpecialTailProof)");
    }

    // ------------------------------------------------------------------ DMF_057

    private static void LunarEclipse()
    {
        var game = NewGame(p1Hand: new[] { "DMF_057", "DMF_057", "DMF_702", "DMF_103", Yeti }, p2Board: new[] { Yeti, Croc });
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p2.BoardZone[0]; var croc = p2.BoardZone[1];
        var first = InHand(p1, "DMF_057");
        Check(first.Cost == 2 && InHand(p1, "DMF_702").Cost == 3, "Lunar Eclipse costs 2 and Stormstrike 3 before any discount");
        PlayCard(game, p1, first, yeti, mana: 10);
        Check(yeti.Damage == 3 && yeti.Health == 2, "Lunar Eclipse deals 3 damage to the chosen minion");
        var second = p1.HandZone.First(x => x.Card.Id == "DMF_057" && !ReferenceEquals(x, first));
        Check(second.Cost == 0 && InHand(p1, "DMF_702").Cost == 1 && InHand(p1, "DMF_103").Cost == 5,
            "the next spell in hand costs (2) less: " + second.Cost + "/" + InHand(p1, "DMF_702").Cost + "/" + InHand(p1, "DMF_103").Cost);
        Check(InHand(p1, Yeti).Cost == 4, "the minion in hand is not discounted");
        PlayCard(game, p1, second, croc, mana: 10);
        Check(croc.IsDead && p2.BoardZone.Count == 1, "the second Lunar Eclipse kills the 2/3 Crocolisk");
        game.DeathProcessingAndAuraUpdate();
        Check(InHand(p1, "DMF_702").Cost == 1 && InHand(p1, "DMF_103").Cost == 5, "the second Lunar Eclipse arms a fresh discount: " + InHand(p1, "DMF_702").Cost + "/" + InHand(p1, "DMF_103").Cost);
        PlayFromHand(game, p1, "DMF_702", yeti, mana: 10);
        Check(yeti.IsDead && InHand(p1, "DMF_103").Cost == 7, "the discount is consumed by the next spell: " + InHand(p1, "DMF_103").Cost);

        // The next-spell discount expires at end of turn when no spell was cast.
        var game2 = NewGame(p1Hand: new[] { "DMF_057", "DMF_702" }, p2Board: new[] { Yeti });
        var q1 = game2.Player1; var y2 = game2.Player2.BoardZone[0];
        PlayCard(game2, q1, InHand(q1, "DMF_057"), y2);
        Check(InHand(q1, "DMF_702").Cost == 1, "Stormstrike is discounted to (1) after Lunar Eclipse");
        EndTurn(game2, q1);
        Check(InHand(q1, "DMF_702").Cost == 3, "the Lunar discount expires at end of turn: " + InHand(q1, "DMF_702").Cost);

        // Spell Damage scales the $3 damage.
        var game3 = NewGame(p1Hand: new[] { "DMF_057" }, p1Board: new[] { WrathTotem }, p2Board: new[] { Yeti });
        PlayFromHand(game3, game3.Player1, "DMF_057", game3.Player2.BoardZone[0]);
        Check(game3.Player2.BoardZone[0].Damage == 4, "Spell Damage +1 increases Lunar Eclipse to 4");

        // Target requirement: a minion must be chosen; an empty enemy board does not offer an untargeted play.
        var game4 = NewGame(p1Hand: new[] { "DMF_057" });
        GiveMana(game4.Player1, 10);
        Check(!game4.Player1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Card.Id == "DMF_057"), "Lunar Eclipse requires a minion target");
    }

    // ------------------------------------------------------------------ DMF_065

    private static void BananaVendor()
    {
        var game = NewGame(p1Hand: new[] { "DMF_065" }, p1Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_065");
        Check(p1.HandZone.Count(c => c.Card.Id == "DMF_065t") == 2, "two Bananas are added to your hand");
        Check(p2.HandZone.Count(c => c.Card.Id == "DMF_065t") == 2, "two Bananas are added to the opponent's hand");
        var banana = InHand(p1, "DMF_065t");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        PlayCard(game, p1, banana, yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "Bananas give a minion +1/+1: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(p1.HandZone.Count(c => c.Card.Id == "DMF_065t") == 1 && p2.HandZone.Count(c => c.Card.Id == "DMF_065t") == 2, "only the played Banana was consumed");
    }

    // ------------------------------------------------------------------ DMF_066

    private static void KnifeVendor()
    {
        var game = NewGame(p1Hand: new[] { "DMF_066" }, p1Board: new[] { WrathTotem });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_066");
        Check(p1.Hero.Health == 26 && p2.Hero.Health == 26, "Knife Vendor deals 4 damage to each hero: " + p1.Hero.Health + "/" + p2.Hero.Health);
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_066").AttackDamage == 3, "Knife Vendor is a 3/4 body");
    }

    // ------------------------------------------------------------------ DMF_070

    private static void DarkmoonRabbit()
    {
        var game = NewGame(p1Board: new[] { "DMF_070" }, p2Board: new[] { Yeti, Yeti, Yeti, Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var rabbit = p1.BoardZone[0];
        rabbit.BaseHealth = 20;
        var left = p2.BoardZone[0]; var center = p2.BoardZone[1]; var right = p2.BoardZone[2]; var outside = p2.BoardZone[3];
        Check(rabbit.IsRush && rabbit[GameTag.POISONOUS] == 1 && rabbit.IsRace(Race.BEAST), "Darkmoon Rabbit is a 1/1 Beast with Rush and Poisonous");
        Check(game.Process(MinionAttackTask.Any(p1, rabbit, center)), "the Rush attack on the middle Yeti is accepted");
        Check(center.IsDead, "the Poisonous defender hit destroys the center Yeti");
        Check((left.IsDead || left.Damage > 0) && (right.IsDead || right.Damage > 0), "both immediate neighbors of the defender are also hit by the cleave");
        Check(outside.Damage == 0 && !outside.IsDead, "the fourth Yeti outside the defender's neighbors is untouched");
        Check(rabbit.Zone == p1.BoardZone && rabbit.Damage == 4, "the Rabbit survives with 4 combat damage");
    }

    // ------------------------------------------------------------------ DMF_071

    private static void Tenwu()
    {
        var game = NewGame(p1Hand: new[] { "DMF_071" }, p1Board: new[] { Yeti, Croc }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var friendly = p1.BoardZone[0];
        var tenwu = InHand(p1, "DMF_071");
        GiveMana(p1, 10);
        Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, tenwu)
            && ReferenceEquals(t.Target, p2.BoardZone[0])), "Tenwu cannot target an enemy minion");
        PlayCard(game, p1, tenwu, friendly);
        Check(!p1.BoardZone.Any(m => ReferenceEquals(m, friendly)) && ReferenceEquals(friendly.Zone, p1.HandZone),
            "Tenwu returns the chosen friendly minion to your hand");
        Check(friendly.Cost == 1, "the returned minion costs (1) this turn: " + friendly.Cost);
        Check(p1.BoardZone.Count == 2, "Tenwu itself and the other friendly minion remain on the board");
        EndTurn(game, p1);
        Check(friendly.Cost == 4, "the returned minion's cost returns to (4) after the turn: " + friendly.Cost);
    }

    // ------------------------------------------------------------------ DMF_079

    private static void InconspicuousRider()
    {
        var game = NewGame(p1Hand: new[] { "DMF_079" }, p1Deck: new[] { TrapA, TrapB, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti },
            p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_079");
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Any(s => s.Card.Id == TrapA || s.Card.Id == TrapB),
            "Inconspicuous Rider casts one Secret from the deck: " + string.Join(",", p1.SecretZone.Select(s => s.Card.Id)));
        Check(p1.DeckZone.Count == 9 && p1.DeckZone.Any(c => c.Card.Id == TrapA || c.Card.Id == TrapB),
            "exactly one Secret left the deck and the other remains: deck=" + p1.DeckZone.Count + " ids=" + string.Join(",", p1.DeckZone.Select(c => c.Card.Id)));
        Check(p1.BoardZone.Single().AttackDamage == 2 && p1.BoardZone.Single().Health == 2, "Inconspicuous Rider is a 2/2 body");

        var game2 = NewGame(p1Hand: new[] { "DMF_079" }, p1Deck: Enumerable.Repeat(Yeti, 10).ToArray(), p1Class: CardClass.HUNTER);
        PlayFromHand(game2, game2.Player1, "DMF_079");
        Check(game2.Player1.SecretZone.Count == 0 && game2.Player1.DeckZone.Count == 10, "without a Secret in the deck nothing is cast and nothing is drawn");
    }

    // ------------------------------------------------------------------ DMF_084

    private static void JewelOfNZoth()
    {
        var game = NewGame(p1Hand: new[] { "DMF_084" }, p1Board: new[] { "EX1_096", "DMF_191", "DMF_194", Yeti }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var a = p1.BoardZone.Single(m => m.Card.Id == "EX1_096");
        var b = p1.BoardZone.Single(m => m.Card.Id == "DMF_191");
        var c = p1.BoardZone.Single(m => m.Card.Id == "DMF_194");
        var keep = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        // Kill the Showstopper last: its Deathrattle silences minions still on the board, which would otherwise
        // remove the printed Deathrattle from a Dragontamer still waiting to die.
        Kill(game, a); Kill(game, c); Kill(game, b);
        Check(p1.BoardZone.Count == 1 && ReferenceEquals(p1.BoardZone[0], keep), "fixture: three friendly Deathrattle minions died, the Yeti remains");
        PlayFromHand(game, p1, "DMF_084", mana: 10);
        var ids = p1.BoardZone.Select(m => m.Card.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var expected = new[] { "DMF_191", "DMF_194", "EX1_096", Yeti }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check(p1.BoardZone.Count == 4 && ids.SequenceEqual(expected), "Jewel of N'Zoth resummons all three dead Deathrattle minions: " + string.Join(",", ids));
        Check(p2.BoardZone.Count == 1, "the opponent's board is untouched");

        var game2 = NewGame(p1Hand: new[] { "DMF_084" }, p1Board: new[] { "DMF_191", "DMF_523", Yeti });
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone.Single(m => m.Card.Id == "DMF_523"));
        Kill(game2, q1.BoardZone.Single(m => m.Card.Id == "DMF_191"));
        PlayFromHand(game2, q1, "DMF_084", mana: 10);
        Check(q1.BoardZone.Count == 3 && q1.BoardZone.Count(m => m.Card.Id == "DMF_191" || m.Card.Id == "DMF_523") == 2,
            "Jewel only resummons the two Deathrattle minions that died: " + string.Join(",", q1.BoardZone.Select(m => m.Card.Id)));

        var game3 = NewGame(p1Hand: new[] { "DMF_084" }, p1Board: new[] { Yeti, Yeti });
        PlayFromHand(game3, game3.Player1, "DMF_084", mana: 10);
        Check(game3.Player1.BoardZone.Count == 2, "with no recorded Deathrattle deaths Jewel summons nothing");
    }

    // ------------------------------------------------------------------ DMF_085

    private static void DarkmoonTonk()
    {
        var game = NewGame(p1Board: new[] { "DMF_085" }, p2Board: new[] { Yeti }, p2Hand: new string[0]);
        var p1 = game.Player1; var p2 = game.Player2;
        var tonk = p1.BoardZone[0];
        var yeti = p2.BoardZone[0];
        yeti.BaseHealth = 20;
        game.DeathProcessingAndAuraUpdate();
        Check(p2.Hero.Health == 30 && yeti.Damage == 0, "fixture: enemy hero and 20-Health Yeti undamaged before the Deathrattle");
        Kill(game, tonk);
        int total = (30 - p2.Hero.Health) + yeti.Damage;
        Check(total == 8, "four 2-damage missiles deal 8 total damage to random enemies: " + total);
        Check(yeti.Zone == p2.BoardZone && yeti.Health == 20 - yeti.Damage, "the Yeti is alive with damage equal to the missiles it caught");
        Check(p1.Hero.Health == 30 && p1.BoardZone.Count == 0, "friendly characters are untouched and the Tonk is gone");
    }

    // ------------------------------------------------------------------ DMF_086

    private static void PettingZoo()
    {
        var game = NewGame(p1Hand: new[] { "DMF_086", TrapA, TrapB, TrapC }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, TrapA); PlayFromHand(game, p1, TrapB); PlayFromHand(game, p1, TrapC);
        Check(p1.SecretZone.Count == 3, "fixture: three Secrets in play");
        PlayFromHand(game, p1, "DMF_086");
        var striders = p1.BoardZone.Where(m => m.Card.Id == "DMF_086e").ToArray();
        Check(striders.Length == 4 && striders.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.BEAST)),
            "Petting Zoo summons a 3/3 Strider plus one for each of the three Secrets: " + striders.Length);
        Check(p1.SecretZone.Count == 3, "the Secrets remain in play");

        var game2 = NewGame(p1Hand: new[] { "DMF_086" }, p1Class: CardClass.HUNTER);
        PlayFromHand(game2, game2.Player1, "DMF_086");
        Check(game2.Player1.BoardZone.Count(m => m.Card.Id == "DMF_086e") == 1, "without Secrets a single 3/3 Strider is summoned");
    }

    // ------------------------------------------------------------------ DMF_091

    private static void WrigglingHorror()
    {
        var game = NewGame(p1Hand: new[] { "DMF_091" }, p1Board: new[] { Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_091");
        var horror = p1.BoardZone.Single(m => m.Card.Id == "DMF_091");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(horror.AttackDamage == 2 && horror.Health == 1, "Wriggling Horror itself stays a 2/1");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "the minion adjacent to the played Horror gets +1/+1: " + yeti.AttackDamage + "/" + yeti.Health);

        var game1b = NewGame(p1Hand: new[] { "DMF_091" }, p1Board: new[] { Yeti, Croc });
        var r1 = game1b.Player1;
        PlayFromHand(game1b, r1, "DMF_091");
        var h1b = r1.BoardZone.Single(m => m.Card.Id == "DMF_091");
        var arranged = r1.BoardZone.ToArray();
        int pos = Array.IndexOf(arranged, h1b);
        foreach (var m in arranged.Where(m => !ReferenceEquals(m, h1b)))
        {
            bool adjacent = Math.Abs(Array.IndexOf(arranged, m) - pos) == 1;
            int expectedAtk = m.Card.ATK + (adjacent ? 1 : 0);
            int expectedHp = m.Card.Health + (adjacent ? 1 : 0);
            Check(m.AttackDamage == expectedAtk && m.Health == expectedHp,
                "only the minion directly adjacent to the played Horror is buffed: " + m.Card.Name + " at " + m.AttackDamage + "/" + m.Health);
        }

        var game2 = NewGame(p1Board: new[] { Yeti, "DMF_091", Croc });
        var q1 = game2.Player1;
        var h2 = q1.BoardZone.Single(m => m.Card.Id == "DMF_091");
        var left2 = q1.BoardZone[0]; var right2 = q1.BoardZone[2];
        h2.Card.Power.PowerTask.Process(game2, q1, h2, null, new TaskStack());
        game2.DeathProcessingAndAuraUpdate();
        Check(left2.AttackDamage == left2.Card.ATK + 1 && left2.Health == left2.Card.Health + 1 && right2.AttackDamage == right2.Card.ATK + 1 && right2.Health == right2.Card.Health + 1 && h2.AttackDamage == 2 && h2.Health == 1,
            "with minions on both sides both neighbors get +1/+1 and the Horror does not");

        var game3 = NewGame(p1Hand: new[] { "DMF_091" });
        PlayFromHand(game3, game3.Player1, "DMF_091");
        Check(game3.Player1.BoardZone.Single().AttackDamage == 2 && game3.Player1.BoardZone.Single().Health == 1, "playing onto an empty board simply summons the 2/1");
    }

    // ------------------------------------------------------------------ DMF_100

    private static void ConfectionCyclone()
    {
        var game = NewGame(p1Hand: new[] { "DMF_100" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_100");
        var tokens = p1.HandZone.Where(c => c.Card.Id == "DMF_100t").ToArray();
        Check(tokens.Length == 2 && tokens.All(c => c.Card.Cost == 1 && c is Minion && c.Card.IsRace(Race.ELEMENTAL)),
            "Confection Cyclone adds two 1-mana Sugar Elemental minions to your hand");
        Check(tokens.All(c => ((Minion)c).AttackDamage == 1 && ((Minion)c).Health == 2), "the Sugar Elementals are 1/2");
        Check(p1.BoardZone.Single().AttackDamage == 3 && p1.BoardZone.Single().Health == 2, "Confection Cyclone is a 3/2 body");
    }

    // ------------------------------------------------------------------ DMF_103

    private static void MaskOfCThun()
    {
        var game = NewGame(p1Hand: new[] { "DMF_103" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p2.BoardZone[0];
        yeti.BaseHealth = 20;
        game.DeathProcessingAndAuraUpdate();
        PlayFromHand(game, p1, "DMF_103", mana: 10);
        int total = (30 - p2.Hero.Health) + yeti.Damage;
        Check(total == 10, "Mask of C'Thun deals ten 1-damage hits split among enemies: " + total);
        Check(p1.Hero.Health == 30, "the caster's hero is not hit");

        var game2 = NewGame(p1Hand: new[] { "DMF_103" }, p1Board: new[] { WrathTotem });
        PlayFromHand(game2, game2.Player1, "DMF_103", mana: 10);
        Check(game2.Player2.Hero.Health == 19, "with Spell Damage +1 the ten missiles become eleven: " + game2.Player2.Hero.Health);

        var game3 = NewGame(p1Hand: new[] { "DMF_103" }, p2Board: new[] { Yeti }, seed: 77);
        var q1 = game3.Player1; var q2 = game3.Player2;
        var y3 = q2.BoardZone[0];
        y3.BaseHealth = 20;
        game3.DeathProcessingAndAuraUpdate();
        PlayFromHand(game3, q1, "DMF_103", mana: 10);
        Check((30 - q2.Hero.Health) + y3.Damage == 10, "a second seed still splits all ten damage among the enemies: " + ((30 - q2.Hero.Health) + y3.Damage));
    }

    // ------------------------------------------------------------------ DMF_104

    private static void GrandFinale()
    {
        var game = NewGame(p1Hand: new[] { "DMF_104" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_104", mana: 10);
        Check(p1.BoardZone.Count(m => m.Card.Id == "DMF_104t") == 1 && p1.BoardZone[0].AttackDamage == 8 && p1.BoardZone[0].Health == 8,
            "Grand Finale summons one 8/8 Exploding Sparkler with no Elementals played last turn");

        var game2 = NewGame(p1Hand: new[] { "DMF_100", "DMF_704", "DMF_104" });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_100", mana: 10);
        PlayFromHand(game2, q1, "DMF_704", mana: 10);
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        Check(q1.NumElementalsPlayedLastTurn == 2, "fixture: two Elementals were played last turn: " + q1.NumElementalsPlayedLastTurn);
        PlayFromHand(game2, q1, "DMF_104", mana: 10);
        var sparklers = q1.BoardZone.Where(m => m.Card.Id == "DMF_104t").ToArray();
        Check(sparklers.Length == 3 && sparklers.All(m => m.AttackDamage == 8 && m.Health == 8 && m.IsRace(Race.ELEMENTAL)),
            "Grand Finale summons one 8/8 plus one for each Elemental played last turn: " + sparklers.Length);
        Check(q1.BoardZone.Count == 5, "the board holds the two Elementals and three Sparklers");
    }

    // ------------------------------------------------------------------ DMF_110

    private static void FireBreather()
    {
        var game = NewGame(p1Hand: new[] { "DMF_110" }, p1Board: new[] { Yeti, "DMF_238t" }, p2Board: new[] { "DMF_533t", Yeti, "DMF_532" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_110", mana: 10);
        Check(p1.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 2 && p1.BoardZone.Single(m => m.Card.Id == "DMF_238t").Damage == 2,
            "non-Demon friendly minions take 2 damage");
        Check(p2.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 2, "non-Demon enemy minions take 2 damage");
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_110").Damage == 0 && p2.BoardZone.Single(m => m.Card.Id == "DMF_533t").Damage == 0,
            "Demons (Fire Breather itself and the Fiery Imp) are not damaged");
        Check(p2.BoardZone.Single(m => m.Card.Id == "DMF_532").Damage == 0, "an all-type minion counts as a Demon and is not damaged");
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 30, "heroes are not damaged");
    }

    // ------------------------------------------------------------------ DMF_115

    private static void RevenantRascal()
    {
        var game = NewGame(p1Hand: new[] { "DMF_115" });
        var p1 = game.Player1; var p2 = game.Player2;
        GiveMana(p1, 5); GiveMana(p2, 5);
        PlayFromHand(game, p1, "DMF_115", mana: 5);
        Check(p1.BaseMana == 4 && p2.BaseMana == 4, "each player loses one Mana Crystal: " + p1.BaseMana + "/" + p2.BaseMana);
        Check(p1.BoardZone.Single().AttackDamage == 3 && p1.BoardZone.Single().Health == 3, "Revenant Rascal is a 3/3 body");
        Check(p2.Hero.Health == 30 && p2.HandZone.Count == 0, "opponent's hand and hero are untouched");
    }

    // ------------------------------------------------------------------ DMF_119

    private static void WickedWhispers()
    {
        var game = NewGame(p1Hand: new[] { "DMF_119", Wisp, Fireball, Yeti }, p1Board: new[] { Yeti, Croc });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_119");
        Check(!p1.HandZone.Any(c => c.Card.Id == Wisp) && p1.HandZone.Count == 2 && p1.GraveyardZone.Any(c => c.Card.Id == Wisp),
            "the lowest-Cost card (Wisp) is discarded: hand=" + string.Join(",", p1.HandZone.Select(c => c.Card.Id + ":" + c.Cost))
            + " grave=" + string.Join(",", p1.GraveyardZone.Select(c => c.Card.Id)));
        Check(p1.HandZone.Any(c => c.Card.Id == Fireball) && p1.HandZone.Any(c => c.Card.Id == Yeti), "the higher-Cost cards stay in hand");
        Check(p1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 5 && p1.BoardZone.Single(m => m.Card.Id == Yeti).Health == 6
            && p1.BoardZone.Single(m => m.Card.Id == Croc).AttackDamage == 3 && p1.BoardZone.Single(m => m.Card.Id == Croc).Health == 4,
            "all friendly minions get +1/+1");

        var game2 = NewGame(p1Hand: new[] { "DMF_119", "CS2_089", Fireball, Yeti }, p1Board: new[] { Yeti });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_119");
        Check(!q1.HandZone.Any(c => c.Card.Id == "CS2_089") && q1.HandZone.Any(c => c.Card.Id == Fireball) && q1.HandZone.Any(c => c.Card.Id == Yeti),
            "the lowest-Cost spell is discarded when it is the cheapest card");
        Check(q1.BoardZone[0].AttackDamage == 5 && q1.BoardZone[0].Health == 6, "the board buff still applies");

        var game3 = NewGame(p1Hand: new[] { "DMF_119" }, p1Board: new[] { Yeti });
        PlayFromHand(game3, game3.Player1, "DMF_119");
        Check(game3.Player1.HandZone.Count == 0 && game3.Player1.BoardZone[0].AttackDamage == 5 && game3.Player1.BoardZone[0].Health == 6,
            "with an empty hand only the +1/+1 buff applies");
    }

    // ------------------------------------------------------------------ DMF_120

    private static void NazmaniBloodweaver()
    {
        var game = NewGame(p1Hand: new[] { "DMF_702", Fireball }, p1Board: new[] { "DMF_120" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, Fireball, p2.BoardZone[0]);
        Check(InHand(p1, "DMF_702").Cost == 2, "after a friendly spell the only card in hand costs (1) less: " + InHand(p1, "DMF_702").Cost);

        var game2 = NewGame(p1Hand: new[] { Fireball }, p1Board: new[] { "DMF_120" }, p2Board: new[] { Yeti });
        PlayFromHand(game2, game2.Player1, Fireball, game2.Player2.BoardZone[0]);
        Check(game2.Player1.HandZone.Count == 0, "casting with no other card in hand is a safe no-op");

        var game3 = NewGame(p1Hand: new[] { "DMF_702", Yeti, Fireball }, p1Board: new[] { "DMF_120" }, p2Board: new[] { Yeti });
        var q1 = game3.Player1;
        PlayFromHand(game3, q1, Fireball, game3.Player2.BoardZone[0]);
        int reduced = (3 - InHand(q1, "DMF_702").Cost) + (4 - InHand(q1, Yeti).Cost);
        Check(reduced == 1, "exactly one random card in hand receives a single (1) discount: " + reduced);

        var game4 = NewGame(p1Hand: new[] { "DMF_702" }, p1Board: new[] { "DMF_120", Yeti }, p2Hand: new[] { Fireball }, p2Board: new[] { Yeti });
        var r1 = game4.Player1; var r2 = game4.Player2;
        EndTurn(game4, r1);
        GiveMana(r2, 10);
        PlayCard(game4, r2, InHand(r2, Fireball), r1.BoardZone[1], mana: 10);
        Check(InHand(r1, "DMF_702").Cost == 3, "an opponent's spell does not trigger Nazmani Bloodweaver: " + InHand(r1, "DMF_702").Cost);
    }

    // ------------------------------------------------------------------ DMF_121

    private static void FortuneTeller()
    {
        var game = NewGame(p1Hand: new[] { "DMF_121", Fireball, "DMF_702", Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_121");
        var fortune = p1.BoardZone.Single(m => m.Card.Id == "DMF_121");
        Check(fortune.AttackDamage == 5 && fortune.Health == 5 && fortune.HasTaunt,
            "Fortune Teller gains +1/+1 for each of the two spells in hand: " + fortune.AttackDamage + "/" + fortune.Health);
        Check(InHand(p1, Yeti).Cost == 4 && InHand(p1, Fireball).Cost == 4, "the cards in hand are not modified");

        var game2 = NewGame(p1Hand: new[] { "DMF_121", Yeti });
        PlayFromHand(game2, game2.Player1, "DMF_121");
        var f2 = game2.Player1.BoardZone.Single(m => m.Card.Id == "DMF_121");
        Check(f2.AttackDamage == 3 && f2.Health == 3 && f2.HasTaunt, "with no spells in hand Fortune Teller stays a 3/3 with Taunt");
    }

    // ------------------------------------------------------------------ DMF_189

    private static void CostumedEntertainer()
    {
        var game = NewGame(p1Hand: new[] { "DMF_189", Yeti, Fireball, "DMF_702" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_189");
        var buffed = (Minion)InHand(p1, Yeti);
        Check(buffed.AttackDamage == 6 && buffed.Health == 7, "the only minion in hand gets +2/+2: " + buffed.AttackDamage + "/" + buffed.Health);
        Check(InHand(p1, Fireball).Cost == 4 && InHand(p1, "DMF_702").Cost == 3, "spells in hand are not buffed");

        var game2 = NewGame(p1Hand: new[] { "DMF_189", Fireball });
        PlayFromHand(game2, game2.Player1, "DMF_189");
        Check(game2.Player1.HandZone.Count == 1 && InHand(game2.Player1, Fireball).Cost == 4, "with no minion in hand the Battlecry does nothing");
    }

    // ------------------------------------------------------------------ DMF_191

    private static void Showstopper()
    {
        var game = NewGame(p1Board: new[] { "DMF_191", "DMF_238t" }, p2Board: new[] { "DMF_532", Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var elemental = p1.BoardZone.Single(m => m.Card.Id == "DMF_238t");
        var yeti = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_530e"), elemental, yeti);
        game.DeathProcessingAndAuraUpdate();
        Check(yeti.AttackDamage == 9 && yeti.Health == 10, "fixture: enemy Yeti buffed to 9/10");
        var showstopper = p1.BoardZone.Single(m => m.Card.Id == "DMF_191");
        Kill(game, showstopper);
        Check(!elemental.HasTaunt, "Showstopper's Deathrattle silences the friendly Holy Elemental, removing Taunt");
        Check(!p2.BoardZone.Single(m => m.Card.Id == "DMF_532").HasTaunt, "the enemy Circus Amalgam loses Taunt to the silence");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "the enemy Yeti's +5/+5 enchantment is silenced away: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(p2.Hero.Health == 30 && p1.BoardZone.Count == 1, "no damage is dealt and Showstopper is gone");
    }

    // ------------------------------------------------------------------ DMF_194

    private static void RedscaleDragontamer()
    {
        var game = NewGame(p1Deck: new[] { Yeti, "DMF_528", Yeti, Yeti, Yeti, Yeti }, p1Board: new[] { "DMF_194" });
        var p1 = game.Player1;
        int handBefore = p1.HandZone.Count;
        Kill(game, p1.BoardZone[0]);
        Check(p1.HandZone.Count == handBefore + 1 && p1.HandZone.Any(c => c.Card.Id == "DMF_528"), "Deathrattle draws the Dragon from the deck");
        Check(p1.DeckZone.Count == 5 && !p1.DeckZone.Any(c => c.Card.Id == "DMF_528"), "only the Dragon left the deck");

        var game2 = NewGame(p1Deck: new[] { Yeti, Yeti, Yeti, Yeti, Yeti }, p1Board: new[] { "DMF_194" });
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone[0]);
        Check(q1.HandZone.Count == 0 && q1.DeckZone.Count == 5, "without a Dragon in the deck the Deathrattle draws nothing");
    }

    // ------------------------------------------------------------------ DMF_202

    private static void DerailedCoaster()
    {
        var game = NewGame(p1Hand: new[] { "DMF_202", Yeti, Croc, Fireball, Wisp });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_202");
        var riders = p1.BoardZone.Where(m => m.Card.Id == "DMF_523t").ToArray();
        Check(riders.Length == 3 && riders.All(m => m.AttackDamage == 1 && m.Health == 1 && m.IsRush),
            "one 1/1 Rider with Rush is summoned for each of the three minions in hand: " + riders.Length);
        Check(p1.BoardZone.Count == 4, "the Coaster itself plus three Riders are on the board");

        var game2 = NewGame(p1Hand: new[] { "DMF_202", Fireball });
        PlayFromHand(game2, game2.Player1, "DMF_202");
        Check(game2.Player1.BoardZone.Count(m => m.Card.Id == "DMF_523t") == 0, "with no other minion in hand no Rider is summoned");

        var game3 = NewGame(p1Hand: new[] { "DMF_202", Yeti, Yeti }, p1Board: new[] { Yeti, Yeti, Yeti, Yeti, Yeti, Yeti });
        PlayFromHand(game3, game3.Player1, "DMF_202");
        Check(game3.Player1.BoardZone.Count == 7 && game3.Player1.BoardZone.Count(m => m.Card.Id == "DMF_523t") == 0,
            "a full board after playing the Coaster summons no Riders");
    }

    // ------------------------------------------------------------------ DMF_219

    private static void RelentlessPursuit()
    {
        var game = NewGame(p1Hand: new[] { "DMF_219" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_219", mana: 10);
        Check(p1.Hero.AttackDamage == 4 && p1.Hero.IsImmune, "the hero gains +4 Attack and is Immune this turn: " + p1.Hero.AttackDamage + "/" + p1.Hero.IsImmune);
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0 && !p1.Hero.IsImmune, "the +4 Attack and Immune expire at end of turn: " + p1.Hero.AttackDamage + "/" + p1.Hero.IsImmune);
    }

    // ------------------------------------------------------------------ DMF_221

    private static void FelscreamBlast()
    {
        var game = NewGame(p1Hand: new[] { "DMF_221" }, p1Board: new[] { Yeti }, p2Board: new[] { Croc, Yeti, "DMF_238t" });
        var p1 = game.Player1; var p2 = game.Player2;
        p1.Hero.Damage = 5;
        Check(p1.Hero.Health == 25, "fixture: caster hero at 25 Health");
        var target = p2.BoardZone[1];
        PlayFromHand(game, p1, "DMF_221", target);
        Check(p2.BoardZone[0].Damage == 1 && p2.BoardZone[1].Damage == 1 && p2.BoardZone[2].Damage == 1,
            "the target and both neighbors each take 1 damage: " + string.Join("/", p2.BoardZone.Select(m => m.Damage)));
        Check(p1.BoardZone[0].Damage == 0, "the caster's own minion is untouched");
        Check(p1.Hero.Health == 28, "Lifesteal restores 3 Health for the 3 damage dealt: " + p1.Hero.Health);

        var game2 = NewGame(p1Hand: new[] { "DMF_221" }, p1Board: new[] { WrathTotem }, p2Board: new[] { Yeti, Yeti, Yeti });
        var q1 = game2.Player1; var q2 = game2.Player2;
        q1.Hero.Damage = 5;
        PlayFromHand(game2, q1, "DMF_221", q2.BoardZone[1]);
        Check(q2.BoardZone.All(m => m.Damage == 2), "Spell Damage +1 makes each of the three hits deal 2: " + string.Join("/", q2.BoardZone.Select(m => m.Damage)));
        Check(q1.Hero.Health == 30, "Lifesteal heals 6 but never above 30: " + q1.Hero.Health);
    }

    // ------------------------------------------------------------------ DMF_226

    private static void BladedLady()
    {
        var game = NewGame(p1Hand: new[] { "DMF_226" });
        var p1 = game.Player1;
        var bladed = InHand(p1, "DMF_226");
        Check(bladed.Cost == 6 && Cards.FromId("DMF_226").Rush, "without enough hero Attack Bladed Lady costs (6) and has Rush");
        new WeaponTask("DMF_521t").Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.AttackDamage == 3 && bladed.Cost == 6, "3 hero Attack is not enough: cost " + bladed.Cost);
        new AddEnchantmentTask("DMF_702e", EntityType.HERO).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.AttackDamage == 6 && bladed.Cost == 1, "with 6 hero Attack Bladed Lady costs (1): " + p1.Hero.AttackDamage + "/" + bladed.Cost);
    }

    // ------------------------------------------------------------------ DMF_231

    private static void Zai()
    {
        var game = NewGame(p1Hand: new[] { "DMF_231", Yeti, Wisp, Fireball });
        var p1 = game.Player1;
        var zai = InHand(p1, "DMF_231");
        var yetiCard = InHand(p1, Yeti);
        var wispCard = InHand(p1, Wisp);
        var fireCard = InHand(p1, Fireball);
        Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_530e"), zai, yetiCard);
        Check(((Minion)yetiCard).AttackDamage == 9 && ((Minion)yetiCard).Health == 10, "fixture: left-most Yeti buffed to 9/10 in hand");
        PlayCard(game, p1, zai);
        Check(p1.HandZone.Count == 5, "Zai copies the left- and right-most cards into hand: " + p1.HandZone.Count);
        Check(p1.HandZone.Count(c => c.Card.Id == Yeti) == 2 && p1.HandZone.Count(c => c.Card.Id == Fireball) == 2 && p1.HandZone.Count(c => c.Card.Id == Wisp) == 1,
            "the left-most Yeti and right-most Fireball are copied; the middle Wisp is not");
        Check(p1.HandZone.Count(c => c.Card.Id == Yeti && !ReferenceEquals(c, yetiCard)) == 1
            && p1.HandZone.Count(c => c.Card.Id == Fireball && !ReferenceEquals(c, fireCard)) == 1, "both copies are new entities");
        var yetis = p1.HandZone.Where(c => c.Card.Id == Yeti).OfType<Minion>().ToArray();
        Check(yetis.Length == 2 && yetis.All(m => m.AttackDamage == 9 && m.Health == 10), "the copied card keeps the original's hand buffs");
        Check(ReferenceEquals(wispCard.Zone, p1.HandZone) && wispCard.Cost == 0, "the middle card stays untouched");

        var game2 = NewGame(p1Hand: new[] { "DMF_231", Wisp });
        PlayFromHand(game2, game2.Player1, "DMF_231");
        Check(game2.Player1.HandZone.Count(c => c.Card.Id == Wisp) == 3, "with a single card in hand it is both ends and is copied twice: " + game2.Player1.HandZone.Count);

        var game3 = NewGame(p1Hand: new[] { "DMF_231" });
        PlayFromHand(game3, game3.Player1, "DMF_231");
        Check(game3.Player1.HandZone.Count == 0 && game3.Player1.BoardZone.Count == 1, "with an empty hand nothing is copied");
    }

    // ------------------------------------------------------------------ DMF_235

    private static void BalloonMerchant()
    {
        var game = NewGame(p1Hand: new[] { "DMF_235" }, p1Board: new[] { Recruit, Recruit, Yeti, Recruit });
        var p1 = game.Player1;
        var yeti = p1.BoardZone.First(m => m.Card.Id == Yeti);
        PlayFromHand(game, p1, "DMF_235");
        var recruits = p1.BoardZone.Where(m => m.Card.Id == Recruit).ToArray();
        Check(recruits.Length == 3 && recruits.All(m => m.AttackDamage == 2 && m.Health == 1 && m.HasDivineShield),
            "each Silver Hand Recruit gets +1 Attack and Divine Shield: " + string.Join(",", recruits.Select(m => m.AttackDamage + "/" + m.Health + (m.HasDivineShield ? "+DS" : ""))));
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && !yeti.HasDivineShield, "non-Recruit minions are untouched");
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_235").AttackDamage == 3, "Balloon Merchant is a 3/5 body");
    }

    // ------------------------------------------------------------------ DMF_237

    private static void CarnivalBarker()
    {
        var game = NewGame(p1Hand: new[] { "DMF_237" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_237");
        var barker = p1.BoardZone.Single(m => m.Card.Id == "DMF_237");
        Check(barker.AttackDamage == 3 && barker.Health == 2, "Carnival Barker itself is not buffed");
        var wisp = Summon(game, p1, Wisp);
        Check(wisp.AttackDamage == 2 && wisp.Health == 3, "a summoned 1-Health minion gets +1/+2: " + wisp.AttackDamage + "/" + wisp.Health);
        var croc = Summon(game, p1, Croc);
        Check(croc.AttackDamage == 2 && croc.Health == 3, "a summoned 2/3 is not a 1-Health minion");
        var otherWisp = Summon(game, p1, Wisp);
        Check(otherWisp.AttackDamage == 2 && otherWisp.Health == 3, "every later 1-Health minion is buffed too");

        var game2 = NewGame(p1Hand: new[] { "DMF_237", Wisp });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_237");
        PlayFromHand(game2, q1, Wisp);
        var w = q1.BoardZone.Single(m => m.Card.Id == Wisp);
        Check(w.AttackDamage == 2 && w.Health == 3, "a Wisp played from hand after the Barker gets +1/+2");
    }

    // ------------------------------------------------------------------ DMF_238

    private static void HammerOfTheNaaru()
    {
        var game = NewGame(p1Hand: new[] { "DMF_238" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_238");
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_238" && p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.Weapon.Durability == 3,
            "Hammer of the Naaru is equipped as a 3/3 weapon");
        var elemental = p1.BoardZone.Single(m => m.Card.Id == "DMF_238t");
        Check(elemental.AttackDamage == 6 && elemental.Health == 6 && elemental.HasTaunt && elemental.IsRace(Race.ELEMENTAL),
            "the Battlecry summons a 6/6 Holy Elemental with Taunt");
        Check(p1.BoardZone.Count == 1, "exactly one Elemental is summoned");
    }

    // ------------------------------------------------------------------ DMF_240

    private static void Lothraxion()
    {
        var game = NewGame(p1Hand: new[] { "DMF_240" }, p1Board: new[] { Recruit }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var before = p1.BoardZone[0];
        Check(!before.HasDivineShield, "fixture: Recruit in play has no Divine Shield");
        PlayFromHand(game, p1, "DMF_240");
        Check(!before.HasDivineShield, "Recruits already in play are not given Divine Shield retroactively");
        var later = Summon(game, p1, Recruit);
        Check(later.HasDivineShield, "a Silver Hand Recruit summoned after Lothraxion gains Divine Shield");
        var wisp = Summon(game, p1, Wisp);
        Check(!wisp.HasDivineShield, "non-Recruit minions do not gain Divine Shield");
        var another = Summon(game, p1, Recruit);
        Check(another.HasDivineShield, "the effect lasts for the rest of the game and applies to later Recruits too");
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_240").AttackDamage == 5, "Lothraxion is a 5/5 body");
    }

    // ------------------------------------------------------------------ DMF_520

    private static void ParadeLeader()
    {
        var game = NewGame(p1Hand: new[] { "DMF_520" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_520");
        var rider = Summon(game, p1, "DMF_523t");
        Check(rider.AttackDamage == 3 && rider.Health == 1, "a summoned Rush minion gets +2 Attack: " + rider.AttackDamage + "/" + rider.Health);
        var yeti = Summon(game, p1, Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "a non-Rush minion is not buffed");
        var secondRider = Summon(game, p1, "DMF_523t");
        Check(secondRider.AttackDamage == 3, "later Rush minions are buffed as well");
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_520").AttackDamage == 2, "Parade Leader is a 2/2 body");
    }

    // ------------------------------------------------------------------ DMF_521

    private static void SwordEater()
    {
        var game = NewGame(p1Hand: new[] { "DMF_521" }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_521");
        var eater = p1.BoardZone.Single(m => m.Card.Id == "DMF_521");
        Check(eater.HasTaunt && eater.AttackDamage == 2 && eater.Health == 5, "Sword Eater is a 2/5 with Taunt");
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_521t" && p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.Weapon.Durability == 2,
            "the Battlecry equips the 3/2 Jawbreaker");
    }

    // ------------------------------------------------------------------ DMF_522

    private static void Minefield()
    {
        var game = NewGame(p1Hand: new[] { "DMF_522" }, p1Board: new[] { Yeti, Croc }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var p1 = game.Player1; var p2 = game.Player2;
        foreach (var m in p1.BoardZone.Concat(p2.BoardZone).ToArray()) m.BaseHealth = 20;
        game.DeathProcessingAndAuraUpdate();
        PlayFromHand(game, p1, "DMF_522", mana: 10);
        int total = p1.BoardZone.Sum(m => m.Damage) + p2.BoardZone.Sum(m => m.Damage);
        Check(total == 5, "Minefield deals five 1-damage hits split among all minions: " + total);
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes are not hit by Minefield");

        var game2 = NewGame(p1Hand: new[] { "DMF_522" }, p1Board: new[] { WrathTotem, Yeti }, p2Board: new[] { Yeti });
        var q1 = game2.Player1; var q2 = game2.Player2;
        foreach (var m in q1.BoardZone.Concat(q2.BoardZone).ToArray()) m.BaseHealth = 20;
        game2.DeathProcessingAndAuraUpdate();
        PlayFromHand(game2, q1, "DMF_522", mana: 10);
        int total2 = q1.BoardZone.Sum(m => m.Damage) + q2.BoardZone.Sum(m => m.Damage);
        Check(total2 == 6, "with Spell Damage +1 Minefield fires six hits: " + total2);
    }

    // ------------------------------------------------------------------ DMF_523

    private static void BumperCar()
    {
        var game = NewGame(p1Board: new[] { "DMF_523" });
        var p1 = game.Player1;
        var car = p1.BoardZone[0];
        Check(car.IsRush && car.AttackDamage == 1 && car.Health == 3, "Bumper Car is a 1/3 with Rush");
        Kill(game, car);
        var riders = p1.HandZone.Where(c => c.Card.Id == "DMF_523t").ToArray();
        Check(riders.Length == 2, "Deathrattle adds two Darkmoon Riders to your hand: " + riders.Length);
        Check(riders.All(c => c.Card.Cost == 1 && c[GameTag.RUSH] == 1 && c is Minion), "the Riders are 1-mana 1/1 minions with Rush");
        Check(p1.BoardZone.Count == 0, "nothing is summoned to the board by the Deathrattle");
    }

    // ------------------------------------------------------------------ DMF_525

    private static void RingmasterWhatley()
    {
        var game = NewGame(p1Hand: new[] { "DMF_525" }, p1Deck: new[] { "DMF_085", "DMF_528", "DMF_521", Yeti, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti, Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_525");
        Check(p1.HandZone.Count == 3 && p1.HandZone.Any(c => c.Card.Id == "DMF_085") && p1.HandZone.Any(c => c.Card.Id == "DMF_528") && p1.HandZone.Any(c => c.Card.Id == "DMF_521"),
            "Ringmaster Whatley draws a Mech, a Dragon and a Pirate: " + string.Join(",", p1.HandZone.Select(c => c.Card.Id)));
        Check(p1.DeckZone.Count == 9 && p1.DeckZone.All(c => c.Card.Id == Yeti), "only those three cards left the deck");

        var game2 = NewGame(p1Hand: new[] { "DMF_525" }, p1Deck: new[] { "DMF_085", "DMF_528", Yeti, Yeti, Yeti, Yeti, Yeti, Yeti });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_525");
        Check(q1.HandZone.Count == 2 && q1.HandZone.Any(c => c.Card.Id == "DMF_085") && q1.HandZone.Any(c => c.Card.Id == "DMF_528") && q1.DeckZone.Count == 6,
            "without a Pirate in the deck only the Mech and Dragon are drawn: " + string.Join(",", q1.HandZone.Select(c => c.Card.Id)));

        var game3 = NewGame(p1Hand: new[] { "DMF_525" }, p1Deck: new[] { "DMF_532", "DMF_085", "DMF_528", "DMF_521", Yeti, Yeti });
        var r1 = game3.Player1;
        PlayFromHand(game3, r1, "DMF_525");
        bool mech = r1.HandZone.Any(c => c.Card.Id == "DMF_085" || c.Card.Id == "DMF_532");
        bool dragon = r1.HandZone.Any(c => c.Card.Id == "DMF_528" || c.Card.Id == "DMF_532");
        bool pirate = r1.HandZone.Any(c => c.Card.Id == "DMF_521" || c.Card.Id == "DMF_532");
        Check(r1.HandZone.Count == 3 && mech && dragon && pirate, "an all-type Amalgam can fill a category without losing a draw: " + string.Join(",", r1.HandZone.Select(c => c.Card.Id)));
    }

    // ------------------------------------------------------------------ DMF_528

    private static void TentTrasher()
    {
        int Cost(params string[] board)
        {
            var game = NewGame(p1Hand: new[] { "DMF_528" }, p1Board: board);
            game.DeathProcessingAndAuraUpdate();
            return InHand(game.Player1, "DMF_528").Cost;
        }
        Check(Cards.FromId("DMF_528").Rush, "Tent Trasher has printed Rush");
        Check(Cost() == 5, "empty board: full (5) cost");
        Check(Cost("DMF_523t") == 5, "typeless minions do not discount: " + Cost("DMF_523t"));
        Check(Cost("DMF_086e") == 4, "one Beast discounts by (1): " + Cost("DMF_086e"));
        Check(Cost("DMF_086e", "DMF_086e") == 4, "two Beasts of the same type still discount by (1): " + Cost("DMF_086e", "DMF_086e"));
        Check(Cost("DMF_086e", "DMF_238t") == 3, "Beast + Elemental discount by (2): " + Cost("DMF_086e", "DMF_238t"));
        Check(Cost("DMF_086e", "DMF_238t", "DMF_533t") == 2, "Beast + Elemental + Demon discount by (3): " + Cost("DMF_086e", "DMF_238t", "DMF_533t"));
        Check(Cost("DMF_532", "DMF_086e", "DMF_238t") == 2, "an all-type minion fills one unique type: " + Cost("DMF_532", "DMF_086e", "DMF_238t"));
        Check(Cost("DMF_086e", "DMF_238t", "DMF_533t", "DMF_085", "DMF_528", "DMF_532") == 0, "six distinct types reduce the cost to (0), never below");
    }

    // ------------------------------------------------------------------ DMF_529

    private static void EtcGodOfMetal()
    {
        var game = NewGame(p1Board: new[] { "DMF_529", "DMF_523t", Yeti }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var etc = p1.BoardZone.Single(m => m.Card.Id == "DMF_529");
        var rider = p1.BoardZone.Single(m => m.Card.Id == "DMF_523t");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        var defender = p2.BoardZone[0];
        Check(etc.Card.Id == "DMF_529" && p2.Hero.Health == 30, "fixture: E.T.C. on board and enemy hero at 30");
        Check(game.Process(MinionAttackTask.Any(p1, yeti, defender)), "the non-Rush Yeti attacks the enemy Yeti");
        Check(p2.Hero.Health == 30, "a non-Rush minion attacking does not trigger E.T.C.: " + p2.Hero.Health);
        Check(game.Process(MinionAttackTask.Any(p1, rider, defender)), "the Rush Darkmoon Rider attacks the damaged enemy Yeti");
        Check(p2.Hero.Health == 28, "after the friendly Rush minion attacked, E.T.C. deals 2 damage to the enemy hero: " + p2.Hero.Health);
        Check(defender.IsDead && rider.IsDead, "the 1/1 Rider and the 4/1 Yeti trade");
    }

    // ------------------------------------------------------------------ DMF_530

    private static void FeatOfStrength()
    {
        var game = NewGame(p1Hand: new[] { "DMF_530", Yeti, StoneclawTotem, Fireball });
        var p1 = game.Player1;
        var totem = (Minion)InHand(p1, StoneclawTotem);
        PlayFromHand(game, p1, "DMF_530");
        Check(totem.AttackDamage == 5 && totem.Health == 7, "the only Taunt minion in hand (0/2 Stoneclaw Totem) gets +5/+5: " + totem.AttackDamage + "/" + totem.Health);
        var yeti = (Minion)InHand(p1, Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "non-Taunt minions in hand are untouched");
        Check(InHand(p1, Fireball).Cost == 4, "spells in hand are untouched");

        var game2 = NewGame(p1Hand: new[] { "DMF_530", Yeti, Fireball });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_530");
        Check(((Minion)InHand(q1, Yeti)).AttackDamage == 4 && ((Minion)InHand(q1, Yeti)).Health == 5,
            "with no Taunt minion in hand nothing is buffed");
    }

    // ------------------------------------------------------------------ DMF_531

    private static void StageHand()
    {
        var game = NewGame(p1Hand: new[] { "DMF_531", Yeti, Fireball });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_531");
        var yeti = (Minion)InHand(p1, Yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "Stage Hand gives the only minion in hand +1/+1: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(InHand(p1, Fireball).Cost == 4, "the spell in hand is untouched");
        Check(p1.BoardZone.Single().AttackDamage == 3 && p1.BoardZone.Single().Health == 2, "Stage Hand is a 3/2 body");

        var game2 = NewGame(p1Hand: new[] { "DMF_531", Fireball });
        PlayFromHand(game2, game2.Player1, "DMF_531");
        Check(game2.Player1.HandZone.Count == 1, "with no minion in hand nothing is buffed and no card is lost");
    }

    // ------------------------------------------------------------------ DMF_532

    private static void CircusAmalgam()
    {
        var card = Cards.FromId("DMF_532");
        Check(card.Taunt && card.IsRace(Race.ALL) && card.IsRace(Race.BEAST) && card.IsRace(Race.DRAGON) && card.IsRace(Race.MECHANICAL) && card.IsRace(Race.MURLOC) && card.IsRace(Race.PIRATE) && card.IsRace(Race.TOTEM) && card.IsRace(Race.UNDEAD) && card.IsRace(Race.ELEMENTAL) && card.IsRace(Race.DEMON),
            "Circus Amalgam answers every minion type");
        var game = NewGame(p1Board: new[] { "DMF_532" }, p2Board: new[] { "DMF_532" });
        var mine = game.Player1.BoardZone[0]; var theirs = game.Player2.BoardZone[0];
        Check(mine.HasTaunt && mine.AttackDamage == 4 && mine.Health == 5 && mine.IsRace(Race.MURLOC) && mine.IsRace(Race.DRAGON) && theirs.HasTaunt,
            "on board it is a 4/5 Taunt that is every minion type");
    }

    // ------------------------------------------------------------------ DMF_533

    private static void RingMatron()
    {
        var game = NewGame(p1Board: new[] { "DMF_533" });
        var p1 = game.Player1;
        var matron = p1.BoardZone[0];
        Check(matron.HasTaunt && matron.AttackDamage == 6 && matron.Health == 4 && matron.IsRace(Race.DEMON), "Ring Matron is a 6/4 Demon with Taunt");
        Kill(game, matron);
        var imps = p1.BoardZone.Where(m => m.Card.Id == "DMF_533t").ToArray();
        Check(imps.Length == 2 && imps.All(m => m.AttackDamage == 3 && m.Health == 2 && m.IsRace(Race.DEMON)),
            "Deathrattle summons two 3/2 Fiery Imps: " + imps.Length);
        Check(p1.BoardZone.Count == 2, "only the two Imps remain");
    }

    // ------------------------------------------------------------------ DMF_702

    private static void Stormstrike()
    {
        var game = NewGame(p1Hand: new[] { "DMF_702" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p2.BoardZone[0];
        PlayFromHand(game, p1, "DMF_702", yeti);
        Check(yeti.Damage == 3 && yeti.Health == 2, "Stormstrike deals 3 damage to the chosen minion");
        Check(p1.Hero.AttackDamage == 3, "the hero gains +3 Attack this turn: " + p1.Hero.AttackDamage);
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0, "the +3 Attack expires at end of turn: " + p1.Hero.AttackDamage);
    }

    // ------------------------------------------------------------------ DMF_704

    private static void CagematchCustodian()
    {
        var game = NewGame(p1Hand: new[] { "DMF_704" }, p1Deck: new[] { Yeti, "DMF_521t", Yeti, Yeti, Yeti, Yeti, Yeti, Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_704");
        Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == "DMF_521t", "Cagematch Custodian draws the weapon from the deck: " + string.Join(",", p1.HandZone.Select(c => c.Card.Id)));
        Check(p1.DeckZone.Count == 7 && p1.DeckZone.All(c => c.Card.Id == Yeti), "only the weapon left the deck");

        var game2 = NewGame(p1Hand: new[] { "DMF_704" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray());
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_704");
        Check(q1.HandZone.Count == 0 && q1.DeckZone.Count == 8, "without a weapon in the deck nothing is drawn");
    }

    // ------------------------------------------------------------------ DMF_705

    private static void WhackAGnollHammer()
    {
        var game = NewGame(p1Hand: new[] { "DMF_705" }, p1Board: new[] { Yeti }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p1.BoardZone[0];
        PlayFromHand(game, p1, "DMF_705", mana: 3);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_705" && p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.Weapon.Durability == 2,
            "Whack-A-Gnoll Hammer is equipped as a 3/2 weapon");
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "the hero attacks the enemy hero");
        Check(p2.Hero.Health == 27, "the 3-Attack weapon deals 3 damage to the enemy hero: " + p2.Hero.Health);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "after the hero attack the random friendly minion gets +1/+1: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(p1.Hero.Weapon.Durability == 1, "the weapon loses one Durability");

        var game2 = NewGame(p1Hand: new[] { "DMF_705" }, p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_705", mana: 3);
        Check(game2.Process(HeroAttackTask.Any(q1, q2.Hero)) && q2.Hero.Health == 27 && q1.BoardZone.Count == 0, "attacking with no friendly minions is a safe no-op");
    }

    // ------------------------------------------------------------------ DMF_706

    private static void DeathmatchPavilion()
    {
        var game = NewGame(p1Hand: new[] { "DMF_706" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_706");
        var duelists = p1.BoardZone.Where(m => m.Card.Id == "DMF_706t").ToArray();
        Check(duelists.Length == 1 && duelists[0].AttackDamage == 3 && duelists[0].Health == 2, "without a hero attack one 3/2 Duelist is summoned");

        var game2 = NewGame(p1Hand: new[] { "DMF_706", "DMF_705" }, p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_705", mana: 3);
        Check(game2.Process(HeroAttackTask.Any(q1, q2.Hero)), "fixture: the hero attacked this turn");
        PlayFromHand(game2, q1, "DMF_706", mana: 2);
        var two = q1.BoardZone.Where(m => m.Card.Id == "DMF_706t").ToArray();
        Check(two.Length == 2 && two.All(m => m.AttackDamage == 3 && m.Health == 2), "if the hero attacked this turn another Duelist is summoned: " + two.Length);
    }

    // ------------------------------------------------------------------ DMF_709

    private static void GrandTotemEysor()
    {
        var game = NewGame(p1Hand: new[] { "DMF_709", SearingTotem, StoneclawTotem },
            p1Deck: new[] { SearingTotem, StoneclawTotem, Yeti, Yeti, Yeti, Yeti },
            p1Board: new[] { SearingTotem, Yeti }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_709", mana: 3);
        var eysor = p1.BoardZone.Single(m => m.Card.Id == "DMF_709");
        Check(eysor.AttackDamage == 0 && eysor.Health == 4, "Grand Totem Eys'or is a 0/4 Totem");
        Check(p1.BoardZone.Single(m => m.Card.Id == SearingTotem).AttackDamage == 1, "fixture: board Searing Totem is a 1/1 before the end step");
        EndTurn(game, p1);
        Check(p1.BoardZone.Single(m => m.Card.Id == SearingTotem).AttackDamage == 2 && p1.BoardZone.Single(m => m.Card.Id == SearingTotem).Health == 2,
            "the board Searing Totem gets +1/+1 at the end of your turn");
        Check(p1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 4 && p1.BoardZone.Single(m => m.Card.Id == Yeti).Health == 5,
            "non-Totem minions on the board are untouched");
        Check(eysor.AttackDamage == 0 && eysor.Health == 4, "Grand Totem Eys'or does not buff itself");
        var handSearing = (Minion)InHand(p1, SearingTotem);
        var handStoneclaw = (Minion)InHand(p1, StoneclawTotem);
        Check(handSearing.AttackDamage == 2 && handSearing.Health == 2 && handStoneclaw.AttackDamage == 1 && handStoneclaw.Health == 3,
            "Totems in hand get +1/+1: " + handSearing.AttackDamage + "/" + handSearing.Health + " " + handStoneclaw.AttackDamage + "/" + handStoneclaw.Health);
        var deckSearing = (Minion)p1.DeckZone.First(c => c.Card.Id == SearingTotem);
        var deckStoneclaw = (Minion)p1.DeckZone.First(c => c.Card.Id == StoneclawTotem);
        var deckYeti = (Minion)p1.DeckZone.First(c => c.Card.Id == Yeti);
        Check(deckSearing.AttackDamage == 2 && deckSearing.Health == 2 && deckStoneclaw.AttackDamage == 1 && deckStoneclaw.Health == 3,
            "Totems in the deck get +1/+1: " + deckSearing.AttackDamage + "/" + deckSearing.Health + " " + deckStoneclaw.AttackDamage + "/" + deckStoneclaw.Health);
        Check(deckYeti.AttackDamage == 4 && deckYeti.Health == 5, "non-Totems in the deck are untouched");
    }

    // ------------------------------------------------------------------ DMF_732

    private static void CenarionWard()
    {
        var game = NewGame(p1Hand: new[] { "DMF_732" }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_732", mana: 10);
        Check(p1.Hero.Armor == 8, "Cenarion Ward grants 8 Armor: " + p1.Hero.Armor);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Cost == 8 && p1.BoardZone[0].Card.Type == CardType.MINION,
            "it summons a random 8-Cost minion: " + (p1.BoardZone.Count > 0 ? p1.BoardZone[0].Card.Name + " (" + p1.BoardZone[0].Cost + ")" : "none"));
    }

    // ------------------------------------------------------------------ DMF_733

    private static void Kiri()
    {
        var game = NewGame(p1Hand: new[] { "DMF_733" }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_733");
        Check(p1.HandZone.Count(c => c.Card.Id == "DMF_058") == 1 && p1.HandZone.Count(c => c.Card.Id == "DMF_057") == 1,
            "Kiri adds Solar Eclipse and Lunar Eclipse to your hand: " + string.Join(",", p1.HandZone.Select(c => c.Card.Id)));
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_733").AttackDamage == 2 && p1.BoardZone.Single(m => m.Card.Id == "DMF_733").Health == 2,
            "Kiri is a 2/2 body");
    }

    // ------------------------------------------------------------------ DMF_053

    private static void BloodOfGhuun()
    {
        var game = NewGame(p1Hand: new[] { "DMF_053" }, p1Deck: new[] { "DMF_238t" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_053", mana: 10);
        var ghuun = p1.BoardZone.Single(m => m.Card.Id == "DMF_053");
        Check(ghuun.HasTaunt && ghuun.AttackDamage == 8 && ghuun.Health == 8, "Blood of G'huun is an 8/8 with Taunt");
        Check(!p1.BoardZone.Any(m => m.Card.Id == "DMF_238t"), "nothing is copied before the end step");
        EndTurn(game, p1);
        var copies = p1.BoardZone.Where(m => m.Card.Id == "DMF_238t").ToArray();
        Check(copies.Length == 1 && copies[0].AttackDamage == 5 && copies[0].Health == 5 && copies[0].HasTaunt,
            "at the end of your turn a 5/5 copy of the deck minion is summoned: " + (copies.Length > 0 ? copies[0].AttackDamage + "/" + copies[0].Health : "none"));
        Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == "DMF_238t", "the original minion stays in the deck");

        var game2 = NewGame(p1Hand: new[] { "DMF_053" }, p1Deck: new[] { "CS2_029" }, p1Class: CardClass.PRIEST);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_053", mana: 10);
        EndTurn(game2, q1);
        Check(q1.BoardZone.Count == 1 && q1.DeckZone.Count == 1, "a deck with no minion summons nothing and keeps the spell in the deck");
    }

    // ------------------------------------------------------------------ DMF_055

    private static void IdolOfYShaarj()
    {
        var game = NewGame(p1Hand: new[] { "DMF_055" }, p1Deck: new[] { "DMF_238t" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_055", mana: 10);
        var copy = p1.BoardZone.Single();
        Check(copy.Card.Id == "DMF_238t" && copy.AttackDamage == 10 && copy.Health == 10 && copy.HasTaunt,
            "Idol of Y'Shaarj summons a 10/10 copy of the deck minion: " + copy.Card.Id + " " + copy.AttackDamage + "/" + copy.Health);
        Check(p1.DeckZone.Count == 1 && p1.DeckZone[0].Card.Id == "DMF_238t", "the original stays in the deck");

        var game2 = NewGame(p1Hand: new[] { "DMF_055" }, p1Deck: new[] { "CS2_029" }, p1Class: CardClass.PRIEST);
        PlayFromHand(game2, game2.Player1, "DMF_055", mana: 10);
        Check(game2.Player1.BoardZone.Count == 0 && game2.Player1.DeckZone.Count == 1, "a deck with no minion summons nothing");
    }

    // ------------------------------------------------------------------ DMF_060

    private static void UmbralOwl()
    {
        var game = NewGame(p1Hand: new[] { "DMF_060", Fireball, Fireball }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        var owl = InHand(p1, "DMF_060");
        Check(owl.Cost == 7 && Cards.FromId("DMF_060").Rush, "Umbral Owl starts at (7) and has printed Rush");
        PlayFromHand(game, p1, Fireball, game.Player2.Hero);
        Check(InHand(p1, "DMF_060").Cost == 6, "after one spell it costs (1) less: " + InHand(p1, "DMF_060").Cost);
        PlayFromHand(game, p1, Fireball, game.Player2.Hero);
        Check(InHand(p1, "DMF_060").Cost == 5, "after two spells it costs (2) less: " + InHand(p1, "DMF_060").Cost);
        EndTurn(game, p1);
        Check(InHand(p1, "DMF_060").Cost == 5, "the accumulated spell count is kept across turns: " + InHand(p1, "DMF_060").Cost);

        var game2 = NewGame(p1Hand: new[] { "DMF_060" }, p1Class: CardClass.DRUID);
        Check(InHand(game2.Player1, "DMF_060").Cost == 7, "without spells cast this game the Owl costs the full (7)");
    }

    // ------------------------------------------------------------------ DMF_081

    private static void KthirRitualist()
    {
        var game = NewGame(p1Hand: new[] { "DMF_081" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_081");
        var ritualist = p1.BoardZone.Single();
        Check(ritualist.HasTaunt && ritualist.AttackDamage == 4 && ritualist.Health == 4, "K'thir Ritualist is a 4/4 with Taunt");
        Check(p2.HandZone.Count == 1, "the opponent receives exactly one card: " + p2.HandZone.Count);
        var gift = p2.HandZone.Single();
        Check(gift is Minion && gift.Card.Type == CardType.MINION && gift.Cost == 4, "the added card is a 4-Cost minion: " + gift.Card.Name + " (" + gift.Cost + ")");
        Check(p1.HandZone.Count == 0, "the caster's hand is untouched");
    }

    // ------------------------------------------------------------------ DMF_106

    private static void OccultConjurer()
    {
        var game = NewGame(p1Hand: new[] { "DMF_106", "EX1_289" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "EX1_289", mana: 3);
        Check(p1.SecretZone.Count == 1, "fixture: a Mage Secret is in play");
        PlayFromHand(game, p1, "DMF_106", mana: 4);
        var conjurers = p1.BoardZone.Where(m => m.Card.Id == "DMF_106").ToArray();
        Check(conjurers.Length == 2 && conjurers.All(m => m.AttackDamage == 4 && m.Health == 4), "with a Secret in play a copy of Occult Conjurer is summoned: " + conjurers.Length);

        var game2 = NewGame(p1Hand: new[] { "DMF_106" }, p1Class: CardClass.MAGE);
        PlayFromHand(game2, game2.Player1, "DMF_106", mana: 4);
        Check(game2.Player1.BoardZone.Count(m => m.Card.Id == "DMF_106") == 1, "without a Secret only the played 4/4 is on the board");
    }

    // ------------------------------------------------------------------ DMF_111

    private static void ManariMosher()
    {
        var game = NewGame(p1Hand: new[] { "DMF_111" }, p1Board: new[] { "DMF_533t", Yeti, Recruit }, p2Board: new[] { Yeti }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1; var p2 = game.Player2;
        var imp = p1.BoardZone.Single(m => m.Card.Id == "DMF_533t");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        var mosher = InHand(p1, "DMF_111");
        GiveMana(p1, 10);
        Check(p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, mosher) && ReferenceEquals(t.Target, imp)), "Man'ari Mosher can target a friendly Demon");
        Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, mosher) && (ReferenceEquals(t.Target, yeti) || ReferenceEquals(t.Target, p2.BoardZone[0]) || ReferenceEquals(t.Target, p2.Hero))),
            "Man'ari Mosher cannot target non-Demons or enemies");
        PlayCard(game, p1, mosher, imp);
        Check(imp.AttackDamage == 6 && imp[GameTag.LIFESTEAL] == 1 && imp.Health == 2, "the friendly Demon gets +3 Attack and Lifesteal this turn: " + imp.AttackDamage + "/" + imp.Health + " lifesteal=" + imp[GameTag.LIFESTEAL]);
        Check(yeti.AttackDamage == 4 && yeti[GameTag.LIFESTEAL] == 0, "other friendly minions are untouched");
        EndTurn(game, p1);
        Check(imp.AttackDamage == 3 && imp[GameTag.LIFESTEAL] == 0, "the +3 Attack and Lifesteal expire at end of turn: " + imp.AttackDamage + "/" + imp[GameTag.LIFESTEAL]);
    }

    // ------------------------------------------------------------------ DMF_125

    private static void SafetyInspector()
    {
        var game = NewGame(p1Hand: new[] { "DMF_125", Fireball, Yeti, "CS2_089" }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray());
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_125");
        Check(p1.HandZone.Count == 3 && p1.DeckZone.Count == 5, "the lowest card is shuffled in and one card is drawn: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
        Check(p1.HandZone.Any(c => c.Card.Id == Fireball) && p1.HandZone.Any(c => c.Card.Id == Yeti), "higher-Cost cards stay in hand");
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_089") + p1.DeckZone.Count(c => c.Card.Id == "CS2_089") == 1, "the 2-Cost Holy Light is either still in the deck or was just drawn back");
        Check(p1.HandZone.Count(c => c.Card.Id == Yeti) == 2 || p1.HandZone.Count(c => c.Card.Id == "CS2_089") == 1, "the drawn card is the shuffled Holy Light or a Yeti");

        var game2 = NewGame(p1Hand: new[] { "DMF_125" }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray());
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_125");
        Check(q1.HandZone.Count == 1 && q1.HandZone.Single().Card.Id == Yeti && q1.DeckZone.Count == 4, "with an empty hand after playing the Inspector it simply draws a card");
    }

    // ------------------------------------------------------------------ DMF_217 / YOP_030

    private static void OutcastDiscountAuras()
    {
        foreach (var (id, cls) in new[] { ("DMF_217", CardClass.DEMONHUNTER), ("YOP_030", CardClass.MAGE) })
        {
            var game = NewGame(p1Hand: new[] { id, "DMF_227", "DMF_238" }, p1Class: cls);
            var p1 = game.Player1;
            Check(InHand(p1, "DMF_227").Cost == 3 && InHand(p1, "DMF_238").Cost == 6, id + ": fixture costs before the aura");
            PlayFromHand(game, p1, id);
            Check(InHand(p1, "DMF_227").Cost == 2, id + ": the Outcast card in hand costs (1) less: " + InHand(p1, "DMF_227").Cost);
            Check(InHand(p1, "DMF_238").Cost == 6, id + ": a non-Outcast card is not discounted: " + InHand(p1, "DMF_238").Cost);
            var aura = p1.BoardZone.Single(m => m.Card.Id == id);
            Kill(game, aura);
            Check(InHand(p1, "DMF_227").Cost == 3, id + ": the discount ends when the aura minion leaves play: " + InHand(p1, "DMF_227").Cost);
        }
    }

    // ------------------------------------------------------------------ DMF_225

    private static void ThrowGlaive()
    {
        var game = NewGame(p1Hand: new[] { "DMF_225", "DMF_225" }, p2Board: new[] { Wisp, Yeti }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        var wisp = p2.BoardZone.Single(m => m.Card.Id == Wisp);
        var yeti = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        var first = InHand(p1, "DMF_225");
        var second = p1.HandZone.Single(c => c.Card.Id == "DMF_225" && !ReferenceEquals(c, first));
        Check(!TemporaryRules.IsTemporary(second), "fixture: the starting Throw Glaive is not Temporary");
        PlayCard(game, p1, first, wisp, mana: 10);
        Check(wisp.IsDead && p2.BoardZone.Count == 1, "Throw Glaive deals 2 damage and kills the 1/1 Wisp");
        var glaives = p1.HandZone.Where(c => c.Card.Id == "DMF_225").ToArray();
        Check(glaives.Length == 2, "a killing Throw Glaive adds a copy to hand alongside the second original: " + glaives.Length);
        var temp = glaives.Single(c => !ReferenceEquals(c, second));
        Check(TemporaryRules.IsTemporary(temp) && !ReferenceEquals(temp, first) && !ReferenceEquals(temp, second), "the added copy is a new Temporary card");
        PlayCard(game, p1, second, yeti, mana: 10);
        Check(yeti.Zone == p2.BoardZone && yeti.Damage == 2 && yeti.Health == 3, "the second Throw Glaive deals 2 to the Yeti without killing it");
        Check(p1.HandZone.Count(c => c.Card.Id == "DMF_225") == 1 && TemporaryRules.IsTemporary(p1.HandZone.Single(c => c.Card.Id == "DMF_225")),
            "no copy is added for a surviving target; only the Temporary copy remains in hand");
        EndTurn(game, p1);
        Check(!p1.HandZone.Any(c => c.Card.Id == "DMF_225"), "the Temporary copy is discarded at end of turn");

        var game2 = NewGame(p1Hand: new[] { "DMF_225" }, p2Board: new[] { "DMF_238t" }, p1Board: new[] { WrathTotem }, p1Class: CardClass.DEMONHUNTER);
        var q1 = game2.Player1; var q2 = game2.Player2;
        var holy = q2.BoardZone[0];
        PlayFromHand(game2, q1, "DMF_225", holy);
        Check(holy.Damage == 3 && holy.Zone == q2.BoardZone && q1.HandZone.Count == 0, "Spell Damage +1 makes Throw Glaive deal 3; the 6/6 survives so no copy is added: " + holy.Damage);
    }

    // ------------------------------------------------------------------ DMF_227

    private static void DreadlordsBite()
    {
        var game = NewGame(p1Hand: new[] { "DMF_227", Yeti }, p2Board: new[] { Yeti, Croc }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_227", mana: 3);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_227" && p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.Weapon.Durability == 2,
            "Dreadlord's Bite equips as a 3/2 weapon");
        Check(p2.Hero.Health == 29 && p2.BoardZone.All(m => m.Damage == 1),
            "played from the hand edge, Outcast deals 1 damage to all enemies: hero=" + p2.Hero.Health + " board=" + string.Join("/", p2.BoardZone.Select(m => m.Damage)));
        Check(p1.Hero.Health == 30 && p1.BoardZone.Count == 0, "friendly characters are not hit");

        var game2 = NewGame(p1Hand: new[] { Yeti, "DMF_227", Croc }, p2Board: new[] { Yeti, Croc }, p1Class: CardClass.DEMONHUNTER);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_227", mana: 3);
        Check(q1.Hero.Weapon != null && q1.Hero.Weapon.Card.Id == "DMF_227", "the weapon is still equipped when played from the middle of the hand");
        Check(q2.Hero.Health == 30 && q2.BoardZone.All(m => m.Damage == 0),
            "without Outcast no damage is dealt: hero=" + q2.Hero.Health + " board=" + string.Join("/", q2.BoardZone.Select(m => m.Damage)));
        Check(q1.HandZone.Count == 2, "the other two hand cards remain");
    }

    // ------------------------------------------------------------------ DMF_241

    private static void HighExarchYrel()
    {
        var game = NewGame(p1Hand: new[] { "DMF_241" }, p1Deck: Enumerable.Repeat("CS2_089", 10).ToArray(), p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_241", mana: 10);
        var yrel = p1.BoardZone.Single(m => m.Card.Id == "DMF_241");
        Check(yrel.AttackDamage == 7 && yrel.Health == 5, "High Exarch Yrel is a 7/5 body");
        Check(yrel.IsRush && yrel[GameTag.LIFESTEAL] == 1 && yrel.HasTaunt && yrel.HasDivineShield,
            "with no Neutral cards in the deck Yrel gains Rush, Lifesteal, Taunt and Divine Shield: rush=" + yrel.IsRush
            + " lifesteal=" + yrel[GameTag.LIFESTEAL] + " taunt=" + yrel.HasTaunt + " ds=" + yrel.HasDivineShield);

        var game2 = NewGame(p1Hand: new[] { "DMF_241" }, p1Class: CardClass.PALADIN);
        PlayFromHand(game2, game2.Player1, "DMF_241", mana: 10);
        var vanilla = game2.Player1.BoardZone.Single(m => m.Card.Id == "DMF_241");
        Check(!vanilla.IsRush && vanilla[GameTag.LIFESTEAL] == 0 && !vanilla.HasTaunt && !vanilla.HasDivineShield,
            "with Neutral cards in the deck Yrel gains no keywords");
    }

    // ------------------------------------------------------------------ YOP_002

    private static void Felsaber()
    {
        var game = NewGame(p1Board: new[] { "YOP_002" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        var felsaber = p1.BoardZone.Single(m => m.Card.Id == "YOP_002");
        new WeaponTask("DMF_521t").Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(felsaber.CantAttack && !felsaber.CanAttack, "before the hero attacks Felsaber cannot attack");
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "the hero attacks the enemy hero");
        game.DeathProcessingAndAuraUpdate();
        Check(!felsaber.CantAttack && felsaber.CanAttack, "after the hero attacked this turn Felsaber can attack");
        Check(felsaber.AttackDamage == 5 && felsaber.Health == 6, "Felsaber is a 5/6 Demon: " + felsaber.AttackDamage + "/" + felsaber.Health);
    }

    // ------------------------------------------------------------------ YOP_013

    private static void SpikedWheel()
    {
        var game = NewGame(p1Hand: new[] { "YOP_013" }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_013", mana: 1);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "YOP_013" && p1.Hero.Weapon.AttackDamage == 0 && p1.Hero.Weapon.Durability == 2,
            "Spiked Wheel is equipped as a 0/2 weapon without Armor");
        new ArmorTask(2).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.Weapon.AttackDamage == 3 && p1.Hero.AttackDamage == 3, "with Armor the weapon and hero have 3 Attack: " + p1.Hero.Weapon.AttackDamage + "/" + p1.Hero.AttackDamage);
        Check(p1.Hero.Weapon.Durability == 2, "Durability is unchanged");
        p1.Hero.Armor = 0;
        game.DeathProcessingAndAuraUpdate();
        Check(p1.Hero.Weapon.AttackDamage == 0 && p1.Hero.AttackDamage == 0, "without Armor the bonus Attack is gone: " + p1.Hero.Weapon.AttackDamage + "/" + p1.Hero.AttackDamage);
    }

    // ------------------------------------------------------------------ YOP_014

    private static void Ironclad()
    {
        var game = NewGame(p1Hand: new[] { "YOP_014" }, p1Class: CardClass.WARRIOR);
        PlayFromHand(game, game.Player1, "YOP_014", mana: 3);
        var first = game.Player1.BoardZone.Single(m => m.Card.Id == "YOP_014");
        Check(first.AttackDamage == 2 && first.Health == 4, "without Armor Ironclad stays a 2/4");

        var game2 = NewGame(p1Hand: new[] { "YOP_014" }, p1Class: CardClass.WARRIOR);
        var q1 = game2.Player1;
        new ArmorTask(1).Process(game2, q1, q1.Hero, null, new TaskStack());
        PlayFromHand(game2, q1, "YOP_014", mana: 3);
        var second = q1.BoardZone.Single(m => m.Card.Id == "YOP_014");
        Check(second.AttackDamage == 4 && second.Health == 6, "with Armor Ironclad gains +2/+2: " + second.AttackDamage + "/" + second.Health);
    }

    // ------------------------------------------------------------------ YOP_019

    private static void ConjureManaBiscuit()
    {
        var game = NewGame(p1Hand: new[] { "YOP_019" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_019", mana: 10);
        Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == "YOP_019t" && p1.HandZone.Single().Cost == 0,
            "Conjure Mana Biscuit adds a 0-Cost Mana Biscuit to hand");
        p1.UsedMana = 8;
        var biscuit = InHand(p1, "YOP_019t");
        var task = p1.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, biscuit));
        Check(game.Process(task), "the Mana Biscuit is played");
        Check(p1.BaseMana == 10 && p1.UsedMana == 6, "the Biscuit refreshes 2 spent Mana Crystals: used=" + p1.UsedMana);

        var game2 = NewGame(p1Hand: new[] { "YOP_019", "YOP_019" }, p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "YOP_019", mana: 10);
        PlayFromHand(game2, q1, "YOP_019", mana: 10);
        q1.UsedMana = 1;
        foreach (var b in q1.HandZone.Where(c => c.Card.Id == "YOP_019t").ToArray())
        {
            var tk = q1.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, b));
            Check(game2.Process(tk), "second Biscuit accepted");
        }
        Check(q1.BaseMana == 10 && q1.UsedMana == 0, "refresh never pushes UsedMana below zero: used=" + q1.UsedMana);
    }

    // ------------------------------------------------------------------ YOP_020

    private static void GlacierRacer()
    {
        var game = NewGame(p1Hand: new[] { "YOP_020", "YOP_019t", "YOP_019t" }, p2Board: new[] { Yeti, Croc });
        var p1 = game.Player1; var p2 = game.Player2;
        var croc = p2.BoardZone.Single(m => m.Card.Id == Croc);
        croc.IsFrozen = true;
        p2.Hero.IsFrozen = true;
        PlayFromHand(game, p1, "YOP_020", mana: 1);
        Check(p1.BoardZone.Single().Card.Id == "YOP_020" && p1.BoardZone.Single().AttackDamage == 1 && p1.BoardZone.Single().Health == 3,
            "Glacier Racer is a 1/3 in play");
        PlayFromHand(game, p1, "YOP_019t", mana: 0);
        Check(croc.IsDead && p2.Hero.Health == 27, "Spellburst deals 3 damage to the Frozen enemy minion and hero: croc dead=" + croc.IsDead + " hero=" + p2.Hero.Health);
        Check(p2.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 0 && p1.Hero.Health == 30, "the unfrozen enemy and the friendly hero are untouched");
        PlayFromHand(game, p1, "YOP_019t", mana: 0);
        Check(p2.Hero.Health == 27, "Spellburst only fires once: " + p2.Hero.Health);
    }

    // ------------------------------------------------------------------ YOP_022

    private static void Mistrunner()
    {
        var game = NewGame(p1Hand: new[] { "YOP_022" }, p1Board: new[] { Yeti, Croc }, p2Board: new[] { Yeti }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        var croc = p1.BoardZone.Single(m => m.Card.Id == Croc);
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        var mistrunner = InHand(p1, "YOP_022");
        GiveMana(p1, 10);
        Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, mistrunner) && ReferenceEquals(t.Target, p2.BoardZone[0])),
            "Mistrunner cannot target an enemy minion");
        PlayCard(game, p1, mistrunner, croc, mana: 5);
        Check(croc.AttackDamage == 5 && croc.Health == 6, "the friendly minion gets +3/+3: " + croc.AttackDamage + "/" + croc.Health);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && p2.BoardZone[0].Damage == 0, "other minions are untouched");
        Check(p1.OverloadOwed == 1, "Overload (1) is owed for next turn: " + p1.OverloadOwed);
    }

    // ------------------------------------------------------------------ YOP_023

    private static void Landslide()
    {
        var game = NewGame(p1Hand: new[] { "YOP_023" }, p1Board: new[] { Yeti }, p2Board: new[] { Yeti, Croc }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "YOP_023", mana: 2);
        Check(p2.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 1 && p2.BoardZone.Single(m => m.Card.Id == Croc).Damage == 1 && p1.BoardZone[0].Damage == 0,
            "not Overloaded: each enemy minion takes 1 and friendly minions are untouched");
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 30, "heroes are not hit");

        var game2 = NewGame(p1Hand: new[] { "YOP_023" }, p1Board: new[] { Yeti }, p2Board: new[] { Yeti, "DMF_238t" }, p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1; var q2 = game2.Player2;
        q1.OverloadLocked = 1;
        PlayFromHand(game2, q1, "YOP_023", mana: 10);
        Check(q2.BoardZone.Single(m => m.Card.Id == Yeti).Damage == 2 && q2.BoardZone.Single(m => m.Card.Id == "DMF_238t").Damage == 2,
            "Overloaded: Landslide deals 1 damage twice, total 2: " + string.Join("/", q2.BoardZone.Select(m => m.Damage)));
        Check(q2.BoardZone.Count == 2 && q2.Hero.Health == 30, "both minions survive 2 damage and the enemy hero is untouched");

        var game3 = NewGame(p1Hand: new[] { "YOP_023" }, p1Board: new[] { WrathTotem }, p2Board: new[] { Yeti }, p1Class: CardClass.SHAMAN);
        PlayFromHand(game3, game3.Player1, "YOP_023", mana: 2);
        Check(game3.Player2.BoardZone[0].Damage == 2, "Spell Damage +1 makes the single wave deal 2: " + game3.Player2.BoardZone[0].Damage);
    }

    // ------------------------------------------------------------------ YOP_026

    private static void ArborUp()
    {
        var game = NewGame(p1Hand: new[] { "YOP_026" }, p1Board: new[] { Yeti }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_026", mana: 5);
        var treants = p1.BoardZone.Where(m => m.Card.Id == "DMF_061t2").ToArray();
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(treants.Length == 2 && treants.All(m => m.AttackDamage == 4 && m.Health == 3 && m.Card.ATK == 2 && m.Card.Health == 2),
            "two 2/2 Treants are summoned and buffed to 4/3: " + string.Join(",", treants.Select(m => m.AttackDamage + "/" + m.Health)));
        Check(yeti.AttackDamage == 6 && yeti.Health == 6, "the existing Yeti gets +2/+1: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(p1.BoardZone.Count == 3, "three friendly minions are on the board");
        Check(p1.HandZone.Count == 0, "the spell is consumed");
    }

    // ------------------------------------------------------------------ YOP_027

    private static void BolaShot()
    {
        var game = NewGame(p1Hand: new[] { "YOP_027" }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var p1 = game.Player1; var p2 = game.Player2;
        var croc = p2.BoardZone[1];
        Check(croc.Card.Id == Croc, "fixture: the Crocolisk sits between the Yeti and the Holy Elemental");
        PlayFromHand(game, p1, "YOP_027", croc);
        Check(croc.Damage == 1 && p2.BoardZone[0].Damage == 2 && p2.BoardZone[2].Damage == 2,
            "the target takes 1 and both neighbors take 2: target=" + croc.Damage + " neighbors=" + p2.BoardZone[0].Damage + "/" + p2.BoardZone[2].Damage);
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 30, "heroes are not hit");

        var game2 = NewGame(p1Hand: new[] { "YOP_027" }, p1Board: new[] { WrathTotem }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "YOP_027", q2.BoardZone[1]);
        Check(q2.BoardZone[1].Damage == 2 && q2.BoardZone[0].Damage == 3 && q2.BoardZone[2].Damage == 3,
            "with Spell Damage +1 the target takes 2 and the neighbors take 3: " + string.Join("/", q2.BoardZone.Select(m => m.Damage)));
    }

    // ------------------------------------------------------------------ YOP_028

    private static void Saddlemaster()
    {
        var game = NewGame(p1Hand: new[] { "YOP_028", Croc, Yeti, "DMF_238t" }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_028", mana: 3);
        Check(p1.HandZone.Count == 3, "playing the non-Beast Saddlemaster adds nothing: " + p1.HandZone.Count);
        var before = new HashSet<int>(p1.HandZone.Select(c => c.Id));
        PlayFromHand(game, p1, Croc, mana: 3);
        var added = p1.HandZone.Where(c => !before.Contains(c.Id)).ToArray();
        Check(added.Length == 1 && added[0] is Minion && added[0].Card.Type == CardType.MINION && added[0].Card.IsRace(Race.BEAST),
            "after playing a Beast one random Beast is added to hand: " + (added.Length > 0 ? added[0].Card.Name : "none"));
        Check(p1.HandZone.Count == 3, "hand count: played one Beast and got one Beast");
        var beforeYeti = p1.HandZone.ToArray();
        PlayFromHand(game, p1, Yeti, mana: 10);
        Check(p1.HandZone.Count == beforeYeti.Length - 1, "playing a non-Beast minion adds nothing");
        Check(p1.BoardZone.Count == 3 && p1.BoardZone.Single(m => m.Card.Id == "YOP_028").AttackDamage == 3, "Saddlemaster is a 3/4 body");
    }

    // ------------------------------------------------------------------ YOP_032

    private static void ArmorVendor()
    {
        var game = NewGame(p1Hand: new[] { "YOP_032" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "YOP_032", mana: 1);
        Check(p1.Hero.Armor == 4 && p2.Hero.Armor == 4, "Armor Vendor gives 4 Armor to each hero: " + p1.Hero.Armor + "/" + p2.Hero.Armor);
        Check(p1.BoardZone.Single().AttackDamage == 1 && p1.BoardZone.Single().Health == 3, "Armor Vendor is a 1/3 body");
    }

    // ------------------------------------------------------------------ YOP_033

    private static void Backfire()
    {
        var game = NewGame(p1Hand: new[] { "YOP_033" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p1Class: CardClass.WARLOCK);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "YOP_033", mana: 3);
        Check(p1.HandZone.Count(c => c.Card.Id == Yeti) == 3 && p1.DeckZone.Count == 5, "Backfire draws 3 cards: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
        Check(p1.Hero.Health == 27 && p2.Hero.Health == 30, "it deals 3 damage to your hero only: " + p1.Hero.Health + "/" + p2.Hero.Health);

        var game2 = NewGame(p1Hand: new[] { "YOP_033" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p1Board: new[] { WrathTotem }, p1Class: CardClass.WARLOCK);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "YOP_033", mana: 3);
        Check(q1.Hero.Health == 26 && q1.DeckZone.Count == 5, "Spell Damage +1 increases the self-damage to 4: " + q1.Hero.Health);
    }

    // ------------------------------------------------------------------ DMF_700

    private static void Revolve()
    {
        var game = NewGame(p1Hand: new[] { "DMF_700" }, p1Board: new[] { "DMF_523t" }, p2Board: new[] { "DMF_533t", "DMF_104t" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_700", mana: 1);
        Check(p1.BoardZone.Count == 1 && p2.BoardZone.Count == 2, "Revolve keeps every minion on the board");
        var newOne = p1.BoardZone.Single();
        Check(newOne.Card.Id != "DMF_523t" && newOne.Card.Cost == 1, "the 1-Cost Rider becomes a random 1-Cost minion: " + newOne.Card.Name + " (" + newOne.Card.Cost + ")");
        var newTwo = p2.BoardZone.Single(m => m.Card.Cost == 2);
        Check(newTwo.Card.Id != "DMF_533t", "the 2-Cost Imp becomes a random 2-Cost minion: " + newTwo.Card.Name + " (" + newTwo.Card.Cost + ")");
        var newEight = p2.BoardZone.Single(m => m.Card.Cost == 8);
        Check(newEight.Card.Id != "DMF_104t", "the 8-Cost Sparkler becomes a random 8-Cost minion: " + newEight.Card.Name + " (" + newEight.Card.Cost + ")");
        Check(newOne.Zone == p1.BoardZone && newTwo.Zone == p2.BoardZone && newEight.Zone == p2.BoardZone, "the transformed minions stay in play for their owners");
    }

    // ------------------------------------------------------------------ DMF_734

    private static void Greybough()
    {
        var game = NewGame(p1Board: new[] { "DMF_734", Yeti }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        var grey = p1.BoardZone.Single(m => m.Card.Id == "DMF_734");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(grey.HasTaunt && grey.AttackDamage == 4 && grey.Health == 6, "Greybough is a 4/6 with Taunt");
        Kill(game, grey);
        Check(!p1.BoardZone.Any(m => m.Card.Id == "DMF_734") && ReferenceEquals(p1.BoardZone.Single(), yeti),
            "Greybough dies and leaves the Yeti as the only friendly minion");
        Kill(game, yeti);
        var reborn = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "DMF_734");
        Check(reborn != null && reborn.AttackDamage == 4 && reborn.Health == 6 && reborn.HasTaunt,
            "the granted Deathrattle summons a fresh 4/6 Greybough with Taunt: " + (reborn != null ? reborn.AttackDamage + "/" + reborn.Health : "none"));
        Check(p1.BoardZone.Count == 1, "only the summoned Greybough is on the board");

        var game2 = NewGame(p1Board: new[] { "DMF_734" }, p1Class: CardClass.DRUID);
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone[0]);
        Check(q1.BoardZone.Count == 0, "with no other friendly minion there is nothing to give the Deathrattle to");
    }

    // ------------------------------------------------------------------ YOP_005

    private static void Barricade()
    {
        var game = NewGame(p1Hand: new[] { "YOP_005" });
        PlayFromHand(game, game.Player1, "YOP_005", mana: 4);
        var guards = game.Player1.BoardZone.Where(m => m.Card.Id == "YOP_005t").ToArray();
        Check(guards.Length == 2 && guards.All(m => m.AttackDamage == 2 && m.Health == 4 && m.HasTaunt),
            "on an empty board Barricade summons two 2/4 Guards with Taunt: " + guards.Length);

        var game2 = NewGame(p1Hand: new[] { "YOP_005" }, p1Board: new[] { Yeti });
        PlayFromHand(game2, game2.Player1, "YOP_005", mana: 4);
        Check(game2.Player1.BoardZone.Count(m => m.Card.Id == "YOP_005t") == 1 && game2.Player1.BoardZone.Count == 2,
            "with another friendly minion only one Guard is summoned");

        var game3 = NewGame(p1Hand: new[] { "YOP_005" }, p1Board: new[] { Yeti, Yeti, Yeti, Yeti, Yeti, Yeti });
        PlayFromHand(game3, game3.Player1, "YOP_005", mana: 4);
        Check(game3.Player1.BoardZone.Count == 7 && game3.Player1.BoardZone.Count(m => m.Card.Id == "YOP_005t") == 1,
            "on a board of six minions the single Guard fills the board and no second is summoned");
    }

    // ------------------------------------------------------------------ YOP_009

    private static void Rally()
    {
        var game = NewGame(p1Hand: new[] { "YOP_009" }, p1Board: new[] { Recruit, Croc, "DMF_086e", Yeti });
        var p1 = game.Player1;
        foreach (var m in p1.BoardZone.ToArray()) Kill(game, m);
        Check(p1.BoardZone.Count == 0, "fixture: all four minions died");
        PlayFromHand(game, p1, "YOP_009", mana: 4);
        var ids = p1.BoardZone.Select(m => m.Card.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var expected = new[] { Recruit, Croc, "DMF_086e" }.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check(p1.BoardZone.Count == 3 && ids.SequenceEqual(expected),
            "Rally! resurrects one friendly 1-Cost, 2-Cost and 3-Cost minion and not the 4-Cost Yeti: " + string.Join(",", ids));
        Check(p1.BoardZone.All(m => m.Zone == p1.BoardZone), "all three resurrected minions are in play");

        var game2 = NewGame(p1Hand: new[] { "YOP_009" }, p1Board: new[] { Croc, Yeti });
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone.Single(m => m.Card.Id == Croc));
        PlayFromHand(game2, q1, "YOP_009", mana: 4);
        Check(q1.BoardZone.Count == 2 && q1.BoardZone.Any(m => m.Card.Id == Croc) && q1.BoardZone.Any(m => m.Card.Id == Yeti),
            "only the 2-Cost Crocolisk is resurrected when the other costs did not die: " + string.Join(",", q1.BoardZone.Select(m => m.Card.Id)));

        var game3 = NewGame(p1Hand: new[] { "YOP_009" }, p1Class: CardClass.PALADIN);
        PlayFromHand(game3, game3.Player1, "YOP_009", mana: 4);
        Check(game3.Player1.BoardZone.Count == 0, "with no friendly deaths Rally! summons nothing");
    }

    // ------------------------------------------------------------------ DMF_514

    private static void TicketMaster()
    {
        var game = NewGame(p1Board: new[] { "DMF_514" }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray(), p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        Kill(game, p1.BoardZone[0]);
        int tickets = p1.DeckZone.Count(c => c.Card.Id == "DMF_514t");
        Check(p1.DeckZone.Count == 8 && tickets == 3, "Ticket Master's Deathrattle shuffles 3 Tickets into the deck: deck=" + p1.DeckZone.Count + " tickets=" + tickets);
        new DrawTask(8).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        var bears = p1.BoardZone.Where(m => m.Card.Id == "DMF_514t2").ToArray();
        Check(bears.Length == 3 && bears.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.BEAST)),
            "each drawn Ticket casts when drawn and summons a 3/3 Plush Bear: " + bears.Length);
        Check(p1.HandZone.Count(c => c.Card.Id == Yeti) == 5 && !p1.HandZone.Any(c => c.Card.Id == "DMF_514t") && p1.DeckZone.Count == 0,
            "Tickets leave the hand when cast; the five Yetis are drawn normally: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
    }

    // ------------------------------------------------------------------ YOP_016

    private static void SparkjoyCheat()
    {
        var game = NewGame(p1Hand: new[] { "YOP_016", TrapA, Yeti, Fireball }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray(), p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_016", mana: 3);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Any(s => s.Card.Id == TrapA) && !p1.HandZone.Any(c => c.Card.Id == TrapA),
            "Sparkjoy Cheat casts the Secret held in hand into the Secret zone");
        Check(p1.HandZone.Count == 3 && p1.HandZone.Any(c => c.Card.Id == Yeti) && p1.HandZone.Any(c => c.Card.Id == Fireball) && p1.DeckZone.Count == 4,
            "it then draws a card: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
        Check(p1.BoardZone.Single().AttackDamage == 3 && p1.BoardZone.Single().Health == 3, "Sparkjoy Cheat is a 3/3 body");

        var game2 = NewGame(p1Hand: new[] { "YOP_016", Yeti, Fireball, Croc }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray(), p1Class: CardClass.ROGUE);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "YOP_016", mana: 3);
        Check(q1.SecretZone.Count == 0 && q1.HandZone.Count == 3 && q1.DeckZone.Count == 5,
            "without a Secret in hand nothing is cast or drawn: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count);
    }

    // ------------------------------------------------------------------ YOP_035

    private static void Moonfang()
    {
        var game = NewGame(p1Hand: new[] { Fireball, Fireball }, p2Board: new[] { "YOP_035" });
        var p1 = game.Player1; var p2 = game.Player2;
        var moonfang = p2.BoardZone.Single(m => m.Card.Id == "YOP_035");
        Check(moonfang.AttackDamage == 6 && moonfang.Health == 3 && moonfang.IsRace(Race.BEAST), "Moonfang is a 6/3 Beast");
        PlayFromHand(game, p1, Fireball, moonfang, mana: 4);
        Check(moonfang.Damage == 1 && moonfang.Health == 2 && moonfang.Zone == p2.BoardZone,
            "a 6-damage Fireball deals only 1 damage to Moonfang: damage=" + moonfang.Damage + " health=" + moonfang.Health);
        PlayFromHand(game, p1, Fireball, moonfang, mana: 4);
        Check(moonfang.Damage == 2 && moonfang.Health == 1 && moonfang.Zone == p2.BoardZone,
            "a second 6-damage spell again deals only 1: damage=" + moonfang.Damage + " health=" + moonfang.Health);

        var game2 = NewGame(p1Hand: new[] { "DMF_065t" }, p1Board: new[] { Yeti }, p2Board: new[] { "YOP_035" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        var m2 = q2.BoardZone.Single(m => m.Card.Id == "YOP_035");
        PlayFromHand(game2, q1, "DMF_065t", q1.BoardZone[0], mana: 1);
        Check(game2.Process(MinionAttackTask.Any(q1, q1.BoardZone[0], m2)), "a 5-Attack Yeti attacks Moonfang");
        Check(m2.Damage == 1 && m2.Health == 2 && m2.Zone == q2.BoardZone, "combat damage is also capped at 1: damage=" + m2.Damage + " health=" + m2.Health);
        Check(q1.BoardZone.Count == 0 && q2.Hero.Health == 30, "the 6-Attack defender destroys the Yeti");
    }

    // ------------------------------------------------------------------ Corrupt hand rule

    private static void CorruptMinionUpgrades()
    {
        void Upgrade(string baseId, string corruptId, int atk, int health, bool rush = false, bool divineShield = false,
            bool taunt = false, bool poisonous = false, bool lifesteal = false, bool stealth = false)
        {
            var game = NewGame(p1Hand: new[] { baseId, "DMF_188" });
            var p1 = game.Player1;
            PlayHigherCostAndCorrupt(game, p1, baseId, corruptId);
            PlayFromHand(game, p1, corruptId, mana: 10);
            var m = p1.BoardZone.Single(x => x.Card.Id == corruptId);
            Check(m.AttackDamage == atk && m.Health == health && m.IsRush == rush && m.HasDivineShield == divineShield
                && m.HasTaunt == taunt && (m[GameTag.POISONOUS] == 1) == poisonous && (m[GameTag.LIFESTEAL] == 1) == lifesteal
                && (m[GameTag.STEALTH] == 1) == stealth,
                baseId + "/" + corruptId + " expected " + atk + "/" + health + " rush=" + rush + " ds=" + divineShield + " taunt=" + taunt
                + " poison=" + poisonous + " lifesteal=" + lifesteal + " stealth=" + stealth + " but got " + m.AttackDamage + "/" + m.Health
                + " rush=" + m.IsRush + " ds=" + m.HasDivineShield + " taunt=" + m.HasTaunt + " poison=" + m[GameTag.POISONOUS]
                + " lifesteal=" + m[GameTag.LIFESTEAL] + " stealth=" + m[GameTag.STEALTH]);
        }
        Upgrade("DMF_064", "DMF_064t", 8, 8, divineShield: true, taunt: true);
        Upgrade("DMF_073", "DMF_073t", 3, 2, rush: true, divineShield: true);
        Upgrade("DMF_078", "DMF_078t", 6, 6, taunt: true);
        Upgrade("DMF_080", "DMF_080t", 8, 8, rush: true);
        Upgrade("DMF_083", "DMF_083t", 1, 5, poisonous: true);
        Upgrade("DMF_184", "DMF_184t", 4, 7, taunt: true);
        Upgrade("DMF_247", "DMF_247t", 3, 6, taunt: true, lifesteal: true);
        Upgrade("DMF_517", "DMF_517a", 5, 2, stealth: true);
        Upgrade("YOP_025", "YOP_025t", 5, 6, taunt: true);

        var game = NewGame(p1Hand: new[] { "DMF_078", "DMF_188" });
        var p1 = game.Player1;
        var strongman = PlayHigherCostAndCorrupt(game, p1, "DMF_078", "DMF_078t");
        Check(strongman.Cost == 0, "corrupted Strongman has its printed (0) Cost while in hand: " + strongman.Cost);

        var game2 = NewGame(p1Hand: new[] { "DMF_064", Wisp, Yeti });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, Wisp, mana: 0);
        Check(InHand(q1, "DMF_064").Card.Id == "DMF_064" && InHand(q1, "DMF_064").Cost == 5, "playing a 0-Cost card does not corrupt Carousel Gryphon");
        PlayFromHand(game2, q1, Yeti, mana: 4);
        Check(InHand(q1, "DMF_064").Card.Id == "DMF_064", "a 4-Cost card is not higher than the 5-Cost Carousel Gryphon: no corruption");
    }

    // ------------------------------------------------------------------ DMF_054

    private static void CorruptInsight()
    {
        var game = NewGame(p1Hand: new[] { "DMF_054" }, p1Deck: new[] { Yeti, Croc });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_054", mana: 2);
        var drawn = (Minion)p1.HandZone.Single();
        Check(drawn.Card.Type == CardType.MINION && drawn.Cost == drawn.Card.Cost && p1.DeckZone.Count == 1,
            "base Insight draws a minion without discount: " + drawn.Card.Name + " cost " + drawn.Cost);

        var game2 = NewGame(p1Hand: new[] { "DMF_054", "DMF_188" }, p1Deck: new[] { Yeti }, p2Board: new[] { Yeti });
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_054", "DMF_054t");
        PlayFromHand(game2, q1, "DMF_054t", mana: 2);
        var discounted = (Minion)q1.HandZone.Single();
        Check(discounted.Card.Id == Yeti && discounted.Cost == 2 && discounted.AttackDamage == 4 && discounted.Health == 5 && q1.DeckZone.Count == 0,
            "corrupted Insight draws a minion and reduces its Cost by (2): " + discounted.Card.Id + " cost " + discounted.Cost);
    }

    // ------------------------------------------------------------------ DMF_061

    private static void CorruptFaireArborist()
    {
        var game = NewGame(p1Hand: new[] { "DMF_061" }, p1Deck: new[] { Yeti, Yeti }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        var card = InHand(p1, "DMF_061");
        GiveMana(p1, 10);
        var op = p1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, card)).ToArray();
        Check(op.Any(t => t.ChooseOne == 1) && op.Any(t => t.ChooseOne == 2), "Faire Arborist offers both Choose One branches");
        PlayCard(game, p1, card, mana: 3, chooseOne: 1);
        Check(p1.HandZone.Count == 1 && p1.HandZone.Single().Card.Id == Yeti && p1.DeckZone.Count == 1 && p1.BoardZone.Count == 1,
            "Prune the Fruit draws a card and summons no Treant: board=" + p1.BoardZone.Count + " hand=" + p1.HandZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_061" }, p1Deck: new[] { Yeti, Yeti }, p1Class: CardClass.DRUID);
        var q1 = game2.Player1;
        PlayCard(game2, q1, InHand(q1, "DMF_061"), mana: 3, chooseOne: 2);
        var treant = q1.BoardZone.SingleOrDefault(m => m.Card.Id == "DMF_061t2");
        Check(treant != null && treant.AttackDamage == 2 && treant.Health == 2 && q1.HandZone.Count == 0 && q1.DeckZone.Count == 2,
            "Dig It Up summons a 2/2 Treant without drawing a card");

        var game3 = NewGame(p1Hand: new[] { "DMF_061", "DMF_188" }, p1Deck: new[] { Yeti, Yeti }, p1Class: CardClass.DRUID);
        var r1 = game3.Player1;
        PlayHigherCostAndCorrupt(game3, r1, "DMF_061", "DMF_061t");
        PlayFromHand(game3, r1, "DMF_061t", mana: 3);
        var t3 = r1.BoardZone.SingleOrDefault(m => m.Card.Id == "DMF_061t2");
        Check(t3 != null && t3.AttackDamage == 2 && t3.Health == 2 && r1.BoardZone.Any(m => m.Card.Id == "DMF_061t"),
            "corrupted Faire Arborist's Battlecry summons a 2/2 Treant");
        Check(r1.HandZone.Count == 1 && r1.HandZone.Single().Card.Id == Yeti && r1.DeckZone.Count == 1,
            "corrupted Faire Arborist's Battlecry also draws a card: hand=" + string.Join(",", r1.HandZone.Select(c => c.Card.Id)));
    }

    // ------------------------------------------------------------------ DMF_082

    private static void CorruptDarkmoonStatue()
    {
        var game = NewGame(p1Hand: new[] { "DMF_082" }, p1Board: new[] { Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_082", mana: 3);
        var statue = p1.BoardZone.Single(m => m.Card.Id == "DMF_082");
        Check(statue.AttackDamage == 0 && statue.Health == 5, "base Darkmoon Statue is a 0/5");
        Check(p1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 5, "base Darkmoon Statue gives other friendly minions +1 Attack");

        var game2 = NewGame(p1Hand: new[] { "DMF_082", "DMF_188" }, p1Board: new[] { Yeti, Croc });
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_082", "DMF_082t");
        PlayFromHand(game2, q1, "DMF_082t", mana: 3);
        var corrupted = q1.BoardZone.Single(m => m.Card.Id == "DMF_082t");
        Check(corrupted.AttackDamage == 4 && corrupted.Health == 5, "corrupted Darkmoon Statue is a 4/5");
        Check(q1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 5 && q1.BoardZone.Single(m => m.Card.Id == Croc).AttackDamage == 3,
            "corrupted Darkmoon Statue still gives other friendly minions +1 Attack (Yeti 5, Croc 3)");
        Check(corrupted.AttackDamage == 4 && q1.BoardZone.Single(m => m.Card.Id == "DMF_188").AttackDamage == 11, "the statue does not buff itself but buffs the other minions");
    }

    // ------------------------------------------------------------------ DMF_090

    private static void CorruptDontFeedTheAnimals()
    {
        var game = NewGame(p1Hand: new[] { "DMF_090", Yeti, Croc, Fireball }, p1Board: new[] { Croc });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_090", mana: 2);
        var handCroc = (Minion)InHand(p1, Croc);
        var handYeti = (Minion)InHand(p1, Yeti);
        Check(handCroc.AttackDamage == 3 && handCroc.Health == 4, "base Don't Feed the Animals gives Beasts in hand +1/+1: " + handCroc.AttackDamage + "/" + handCroc.Health);
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 5 && p1.BoardZone.Single(m => m.Card.Id == Croc).AttackDamage == 2 && InHand(p1, Fireball).Cost == 4,
            "non-Beasts, spells and board minions are untouched by the base spell");

        var game2 = NewGame(p1Hand: new[] { "DMF_090", "DMF_188", Yeti, Croc, Fireball }, p1Board: new[] { Croc });
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_090", "DMF_090t");
        PlayFromHand(game2, q1, "DMF_090t", mana: 2);
        var buffed = (Minion)InHand(q1, Croc);
        var yeti = (Minion)InHand(q1, Yeti);
        Check(buffed.AttackDamage == 4 && buffed.Health == 5, "corrupted Don't Feed the Animals gives Beasts in hand +2/+2: " + buffed.AttackDamage + "/" + buffed.Health);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && q1.BoardZone.Single(m => m.Card.Id == Croc).AttackDamage == 2 && InHand(q1, Fireball).Cost == 4,
            "non-Beasts, spells and board minions are untouched by the corrupted spell");
    }

    // ------------------------------------------------------------------ DMF_101

    private static void CorruptFireworkElemental()
    {
        var game = NewGame(p1Hand: new[] { "DMF_101" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_101", p2.BoardZone[0], mana: 5);
        Check(p2.BoardZone[0].Damage == 3 && p2.BoardZone[0].Health == 2 && p2.BoardZone[0].Zone == p2.BoardZone,
            "base Firework Elemental deals 3 damage to the chosen minion (Yeti survives at 2 Health)");

        var game2 = NewGame(p1Hand: new[] { "DMF_101", "DMF_188" }, p2Board: new[] { Yeti });
        var q1 = game2.Player1; var q2 = game2.Player2;
        var yeti = q2.BoardZone[0];
        PlayHigherCostAndCorrupt(game2, q1, "DMF_101", "DMF_101t");
        PlayFromHand(game2, q1, "DMF_101t", yeti, mana: 5);
        Check(yeti.IsDead && q2.BoardZone.Count == 0, "corrupted Firework Elemental deals 12 damage and destroys the 4/5 Yeti");
    }

    // ------------------------------------------------------------------ DMF_117

    private static void CorruptCascadingDisaster()
    {
        var game = NewGame(p1Hand: new[] { "DMF_117" }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_117", mana: 4);
        Check(p2.BoardZone.Count == 2, "base Cascading Disaster destroys 1 random enemy minion: left=" + p2.BoardZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_117", "DMF_188" }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_117", "DMF_117t");
        PlayFromHand(game2, q1, "DMF_117t", mana: 4);
        Check(q2.BoardZone.Count == 1, "corrupted Cascading Disaster destroys 2 random enemy minions: left=" + q2.BoardZone.Count);

        var game3 = NewGame(p1Hand: new[] { "DMF_117", "DMF_188", "DMF_188" }, p2Board: new[] { Yeti, Croc, "DMF_238t" });
        var r1 = game3.Player1; var r2 = game3.Player2;
        var firstForm = PlayHigherCostAndCorrupt(game3, r1, "DMF_117", "DMF_117t");
        Check(firstForm.Card.Id == "DMF_117t", "fixture: first higher-cost play gives DMF_117t");
        PlayCard(game3, r1, InHand(r1, "DMF_188"), mana: 10);
        var secondForm = r1.HandZone.SingleOrDefault(c => c.Card.Id == "DMF_117t2");
        Check(secondForm != null && !r1.HandZone.Any(c => c.Card.Id == "DMF_117t"), "a second higher-cost play advances the chain to DMF_117t2: " + string.Join(",", r1.HandZone.Select(c => c.Card.Id)));
        PlayFromHand(game3, r1, "DMF_117t2", mana: 4);
        Check(r2.BoardZone.Count == 0, "Corrupt Again: DMF_117t2 destroys 3 random enemy minions: left=" + r2.BoardZone.Count);
    }

    // ------------------------------------------------------------------ DMF_118

    private static void CorruptTickatus()
    {
        var game = NewGame(p1Hand: new[] { "DMF_118" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p2Deck: Enumerable.Repeat(Croc, 8).ToArray());
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_118", mana: 6);
        Check(p1.DeckZone.Count == 3 && p1.GraveyardZone.Count(c => c.Card.Id == Yeti) == 5 && p2.DeckZone.Count == 8,
            "base Tickatus removes the top 5 cards of your own deck: own deck=" + p1.DeckZone.Count + " p2 deck=" + p2.DeckZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_118", "DMF_188" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p2Deck: Enumerable.Repeat(Croc, 8).ToArray());
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_118", "DMF_118t");
        PlayFromHand(game2, q1, "DMF_118t", mana: 6);
        Check(q2.DeckZone.Count == 3 && q2.GraveyardZone.Count(c => c.Card.Id == Croc) == 5 && q1.DeckZone.Count == 8,
            "corrupted Tickatus removes the top 5 cards of the opponent's deck: p2 deck=" + q2.DeckZone.Count + " p1 deck=" + q1.DeckZone.Count);
    }

    // ------------------------------------------------------------------ DMF_124

    private static void CorruptHorrendousGrowth()
    {
        var game = NewGame(p1Hand: new[] { "DMF_124", Fireball, Fireball, Fireball }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Fireball), p2.Hero, mana: 4);
        var growth = (Minion)p1.HandZone.Single(c => c.Card.Id == "DMF_124t");
        Check(growth.Card.Id == "DMF_124t" && growth.Cost == 2 && growth.AttackDamage == 3 && growth.Health == 3,
            "the first higher-cost play corrupts Horrendous Growth into a 3/3: " + growth.Card.Id + " " + growth.AttackDamage + "/" + growth.Health);
        PlayCard(game, p1, InHand(p1, Fireball), p2.Hero, mana: 4);
        var growth2 = (Minion)p1.HandZone.Single(c => c.Card.Id == "DMF_124t");
        Check(growth2.Card.Id == "DMF_124t" && growth2.AttackDamage == 4 && growth2.Health == 4,
            "a second higher-cost play grows the endless corrupted Growth to 4/4: " + growth2.AttackDamage + "/" + growth2.Health);
        PlayCard(game, p1, InHand(p1, Fireball), p2.Hero, mana: 4);
        var growth3 = (Minion)p1.HandZone.Single(c => c.Card.Id == "DMF_124t");
        Check(growth3.Card.Id == "DMF_124t" && growth3.AttackDamage == 5 && growth3.Health == 5,
            "a third higher-cost play grows it to 5/5: " + growth3.AttackDamage + "/" + growth3.Health);

        var game2 = NewGame(p1Hand: new[] { "DMF_124", Wisp });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, Wisp, mana: 0);
        Check(InHand(q1, "DMF_124").Card.Id == "DMF_124" && ((Minion)InHand(q1, "DMF_124")).AttackDamage == 2,
            "a lower-cost play does not corrupt Horrendous Growth");
    }

    // ------------------------------------------------------------------ DMF_163

    private static void CorruptCarnivalClown()
    {
        var game = NewGame(p1Hand: new[] { "DMF_163" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_163", mana: 9);
        var clowns = p1.BoardZone.Where(m => m.Card.Id == "DMF_163").ToArray();
        Check(clowns.Length == 3 && clowns.All(m => m.AttackDamage == 4 && m.Health == 4 && m.HasTaunt),
            "base Carnival Clown summons 2 copies of itself: " + clowns.Length);

        var game2 = NewGame(p1Hand: new[] { "DMF_163", "DMF_188" });
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_163", "DMF_163t");
        PlayFromHand(game2, q1, "DMF_163t", mana: 9);
        var copies = q1.BoardZone.Where(m => m.Card.Id == "DMF_163t").ToArray();
        Check(q1.BoardZone.Count == 7 && copies.Length == 6 && copies.All(m => m.AttackDamage == 4 && m.Health == 4 && m.HasTaunt),
            "corrupted Carnival Clown fills the remaining board slots with copies: board=" + q1.BoardZone.Count + " copies=" + copies.Length);
    }

    // ------------------------------------------------------------------ DMF_174

    private static void CorruptCircusMedic()
    {
        var game = NewGame(p1Hand: new[] { "DMF_174" }, p1Board: new[] { Yeti });
        var p1 = game.Player1;
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        yeti.Damage = 3;
        PlayFromHand(game, p1, "DMF_174", yeti, mana: 4);
        Check(yeti.Damage == 0 && yeti.Health == 5, "base Circus Medic restores 4 Health to the chosen character: damage=" + yeti.Damage);

        var game2 = NewGame(p1Hand: new[] { "DMF_174", "DMF_188" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_174", "DMF_174t");
        PlayFromHand(game2, q1, "DMF_174t", q2.Hero, mana: 4);
        Check(q2.Hero.Health == 26 && q1.BoardZone.Any(m => m.Card.Id == "DMF_174t"), "corrupted Circus Medic deals 4 damage to the chosen character: enemy hero=" + q2.Hero.Health);
    }

    // ------------------------------------------------------------------ DMF_186

    private static void CorruptAuspiciousSpirits()
    {
        var game = NewGame(p1Hand: new[] { "DMF_186" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_186", mana: 4);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Cost == 4,
            "base Auspicious Spirits summons a random 4-Cost minion: " + (p1.BoardZone.Count > 0 ? p1.BoardZone[0].Card.Name + " (" + p1.BoardZone[0].Card.Cost + ")" : "none"));

        var game2 = NewGame(p1Hand: new[] { "DMF_186", "DMF_188" }, p1Class: CardClass.PRIEST);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_186", "DMF_186a");
        PlayFromHand(game2, q1, "DMF_186a", mana: 4);
        var summoned = q1.BoardZone.SingleOrDefault(m => m.Card.Id != "DMF_188");
        Check(q1.BoardZone.Count == 2 && summoned != null && summoned.Card.Cost == 7,
            "corrupted Auspicious Spirits summons a random 7-Cost minion: " + (summoned != null ? summoned.Card.Name + " (" + summoned.Card.Cost + ")" : "none"));
    }

    // ------------------------------------------------------------------ DMF_244

    private static void CorruptDayAtTheFaire()
    {
        var game = NewGame(p1Hand: new[] { "DMF_244" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_244", mana: 3);
        Check(p1.BoardZone.Count(m => m.Card.Id == Recruit) == 3, "base Day at the Faire summons 3 Silver Hand Recruits: " + p1.BoardZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_244", "DMF_188" }, p1Class: CardClass.PALADIN);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_244", "DMF_244t");
        PlayFromHand(game2, q1, "DMF_244t", mana: 3);
        Check(q1.BoardZone.Count(m => m.Card.Id == Recruit) == 5, "corrupted Day at the Faire summons 5 Silver Hand Recruits: " + q1.BoardZone.Count(m => m.Card.Id == Recruit));
    }

    // ------------------------------------------------------------------ DMF_248

    private static void CorruptFelsteelExecutioner()
    {
        var game = NewGame(p1Hand: new[] { "DMF_248", "DMF_188" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        PlayHigherCostAndCorrupt(game, p1, "DMF_248", "DMF_248t");
        var transformed = p1.HandZone.Single();
        Check(transformed is Weapon && transformed.Card.Id == "DMF_248t" && transformed.Card.Type == CardType.WEAPON && transformed.Cost == 3,
            "Felsteel Executioner becomes the printed 4/3 Weapon while in hand: " + transformed.GetType().Name + "/" + transformed.Card.Id);
        PlayFromHand(game, p1, "DMF_248t", mana: 3);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_248t" && p1.Hero.Weapon.AttackDamage == 4 && p1.Hero.Weapon.Durability == 3,
            "the corrupted Felsteel Executioner equips as a 4/3 weapon");
        Check(!p1.BoardZone.Any(m => m.Card.Id == "DMF_248"), "no minion body is summoned by the weapon play");
    }

    // ------------------------------------------------------------------ DMF_526

    private static void CorruptStageDive()
    {
        var game = NewGame(p1Hand: new[] { "DMF_526" }, p1Deck: new[] { Yeti, "DMF_523", Yeti }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_526", mana: 1);
        var drawn = (Minion)p1.HandZone.Single();
        Check(drawn.Card.Id == "DMF_523" && drawn.AttackDamage == 1 && drawn.Health == 3 && p1.DeckZone.Count == 2,
            "base Stage Dive draws the Rush minion without buffing it: " + drawn.Card.Id + " " + drawn.AttackDamage + "/" + drawn.Health);

        var game2 = NewGame(p1Hand: new[] { "DMF_526", "DMF_188" }, p1Deck: new[] { Yeti, "DMF_523", Yeti }, p1Class: CardClass.WARRIOR);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_526", "DMF_526a");
        PlayFromHand(game2, q1, "DMF_526a", mana: 1);
        var buffed = (Minion)q1.HandZone.Single(c => c.Card.Id == "DMF_523");
        Check(buffed.AttackDamage == 3 && buffed.Health == 4 && q1.DeckZone.Count == 2,
            "corrupted Stage Dive draws the Rush minion and gives it +2/+1: " + buffed.AttackDamage + "/" + buffed.Health);
    }

    // ------------------------------------------------------------------ DMF_701

    private static void CorruptDunkTank()
    {
        var game = NewGame(p1Hand: new[] { "DMF_701" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_701", p2.BoardZone[0], mana: 4);
        Check(p2.BoardZone[0].Damage == 4 && p2.BoardZone[0].Health == 1 && p2.BoardZone[0].Zone == p2.BoardZone,
            "base Dunk Tank deals 4 damage to the chosen character (Yeti survives at 1 Health)");

        var game2 = NewGame(p1Hand: new[] { "DMF_701", "DMF_188" }, p2Board: new[] { Yeti, "DMF_238t" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        var target = q2.BoardZone.Single(m => m.Card.Id == Yeti);
        PlayHigherCostAndCorrupt(game2, q1, "DMF_701", "DMF_701t");
        PlayFromHand(game2, q1, "DMF_701t", target, mana: 4);
        var holy = q2.BoardZone.SingleOrDefault(m => m.Card.Id == "DMF_238t");
        Check(target.IsDead && holy != null && holy.Damage == 2 && q2.BoardZone.Count == 1 && q2.Hero.Health == 30,
            "corrupted Dunk Tank deals 4 to the target, then 2 to all enemy minions: target dead=" + target.IsDead + " holy damage=" + (holy != null ? holy.Damage : -1));
    }

    // ------------------------------------------------------------------ DMF_703

    private static void CorruptPitMaster()
    {
        var game = NewGame(p1Hand: new[] { "DMF_703" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_703", mana: 3);
        var one = p1.BoardZone.Where(m => m.Card.Id == "DMF_703t2").ToArray();
        Check(one.Length == 1 && one[0].AttackDamage == 3 && one[0].Health == 2, "base Pit Master summons one 3/2 Duelist: " + one.Length);

        var game2 = NewGame(p1Hand: new[] { "DMF_703", "DMF_188" }, p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_703", "DMF_703t");
        PlayFromHand(game2, q1, "DMF_703t", mana: 3);
        var two = q1.BoardZone.Where(m => m.Card.Id == "DMF_703t2").ToArray();
        Check(two.Length == 2 && two.All(m => m.AttackDamage == 3 && m.Health == 2), "corrupted Pit Master summons two 3/2 Duelists: " + two.Length);
    }

    // ------------------------------------------------------------------ DMF_730

    private static void CorruptMoontouchedAmulet()
    {
        var game = NewGame(p1Hand: new[] { "DMF_730" }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_730", mana: 3);
        Check(p1.Hero.AttackDamage == 4 && p1.Hero.Armor == 0, "base Moontouched Amulet gives the hero +4 Attack this turn: " + p1.Hero.AttackDamage + "/" + p1.Hero.Armor);
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0, "the base +4 Attack expires at end of turn: " + p1.Hero.AttackDamage);

        var game2 = NewGame(p1Hand: new[] { "DMF_730", "DMF_188" }, p1Class: CardClass.DRUID);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "DMF_730", "DMF_730t");
        PlayFromHand(game2, q1, "DMF_730t", mana: 3);
        Check(q1.Hero.AttackDamage == 4 && q1.Hero.Armor == 6, "corrupted Moontouched Amulet gives +4 Attack and 6 Armor: " + q1.Hero.AttackDamage + "/" + q1.Hero.Armor);
        EndTurn(game2, q1);
        Check(q1.Hero.AttackDamage == 0 && q1.Hero.Armor == 6, "the Attack expires but the Armor remains: " + q1.Hero.AttackDamage + "/" + q1.Hero.Armor);
    }

    // ------------------------------------------------------------------ YOP_011

    private static void CorruptLibramOfJudgment()
    {
        var game = NewGame(p1Hand: new[] { "YOP_011" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_011", mana: 7);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "YOP_011" && p1.Hero.Weapon.AttackDamage == 5 && p1.Hero.Weapon.Durability == 3
            && p1.Hero.Weapon[GameTag.LIFESTEAL] == 0, "base Libram of Judgment is a 5/3 weapon without Lifesteal");

        var game2 = NewGame(p1Hand: new[] { "YOP_011", "DMF_188" }, p1Class: CardClass.PALADIN);
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "YOP_011", "YOP_011t");
        PlayFromHand(game2, q1, "YOP_011t", mana: 7);
        Check(q1.Hero.Weapon != null && q1.Hero.Weapon.Card.Id == "YOP_011t" && q1.Hero.Weapon.AttackDamage == 5 && q1.Hero.Weapon.Durability == 3
            && q1.Hero.Weapon[GameTag.LIFESTEAL] == 1, "corrupted Libram of Judgment is a 5/3 weapon with Lifesteal");
    }

    // ------------------------------------------------------------------ YOP_015

    private static void CorruptAttackSpell()
    {
        var game = NewGame(p1Hand: new[] { "YOP_015" }, p1Board: new[] { Yeti });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "YOP_015", p1.BoardZone[0], mana: 2);
        Check(p1.BoardZone[0].AttackDamage == 6 && p1.Hero.Weapon == null && p1.Hero.AttackDamage == 0,
            "base YOP_015 gives a minion +2 Attack: " + p1.BoardZone[0].AttackDamage);

        var game2 = NewGame(p1Hand: new[] { "YOP_015", "DMF_238", "DMF_188" }, p1Board: new[] { Yeti });
        var q1 = game2.Player1;
        PlayHigherCostAndCorrupt(game2, q1, "YOP_015", "YOP_015t");
        PlayFromHand(game2, q1, "DMF_238", mana: 6);
        Check(q1.Hero.Weapon != null && q1.Hero.Weapon.AttackDamage == 3, "fixture: Hammer of the Naaru is equipped");
        PlayFromHand(game2, q1, "YOP_015t", q1.BoardZone.Single(m => m.Card.Id == Yeti), mana: 2);
        Check(q1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage == 6 && q1.Hero.Weapon.AttackDamage == 5,
            "corrupted YOP_015 gives +2 Attack to the minion and the weapon: yeti=" + q1.BoardZone.Single(m => m.Card.Id == Yeti).AttackDamage + " weapon=" + q1.Hero.Weapon.AttackDamage);
        Check(q1.Hero.AttackDamage == 5, "the hero's weapon Attack is 5");
    }

    // ------------------------------------------------------------------ YOP_003

    private static void LuckysoulHoarder()
    {
        var game = NewGame(p1Hand: new[] { "YOP_003" }, p1Deck: new string[0]);
        var p1 = game.Player1;
        p1.Hero.Damage = 5;
        PlayFromHand(game, p1, "YOP_003", mana: 3);
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card.Id == "SCH_307t") && p1.HandZone.Count == 0 && p1.Hero.Health == 25,
            "base Luckysoul Hoarder shuffles 2 Soul Fragments into the deck: deck=" + p1.DeckZone.Count + " hand=" + p1.HandZone.Count);
        new DrawTask(1).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.DeckZone.Count == 0 && p1.HandZone.Count == 0 && p1.Hero.Health > 25,
            "drawing the Soul Fragments heals the hero and cycles through them: health=" + p1.Hero.Health + " deck=" + p1.DeckZone.Count + " hand=" + p1.HandZone.Count);

        var game2 = NewGame(p1Hand: new[] { "YOP_003", "DMF_188" }, p1Deck: new string[0]);
        var q1 = game2.Player1;
        q1.Hero.Damage = 5;
        PlayHigherCostAndCorrupt(game2, q1, "YOP_003", "YOP_003t");
        PlayFromHand(game2, q1, "YOP_003t", mana: 3);
        Check(q1.DeckZone.Count < 2 && q1.HandZone.Count == 0 && q1.Hero.Health > 25,
            "corrupted Luckysoul Hoarder shuffles 2 Soul Fragments and draws a card (the drawn Fragment heals): deck=" + q1.DeckZone.Count + " hand=" + q1.HandZone.Count + " health=" + q1.Hero.Health);
    }

    // ------------------------------------------------------------------ YOP_007

    private static void DarkInquisitorXanesh()
    {
        var game = NewGame(p1Hand: new[] { "YOP_007", "DMF_064", "DMF_078", Yeti }, p1Deck: new[] { "DMF_073", "DMF_073t", Yeti }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        Check(InHand(p1, "DMF_064").Cost == 5 && InHand(p1, "DMF_078").Cost == 7 && InHand(p1, Yeti).Cost == 4, "fixture: hand costs before Xanesh");
        Check(p1.DeckZone.First(c => c.Card.Id == "DMF_073").Cost == 3 && p1.DeckZone.First(c => c.Card.Id == "DMF_073t").Cost == 3, "fixture: deck Corrupt/Corrupted costs before Xanesh");
        PlayFromHand(game, p1, "YOP_007", mana: 5);
        Check(InHand(p1, "DMF_064").Cost == 3 && InHand(p1, "DMF_078").Cost == 5, "Xanesh reduces Corrupt cards in hand by (2): " + InHand(p1, "DMF_064").Cost + "/" + InHand(p1, "DMF_078").Cost);
        Check(InHand(p1, Yeti).Cost == 4, "non-Corrupt hand cards are untouched: " + InHand(p1, Yeti).Cost);
        Check(p1.DeckZone.First(c => c.Card.Id == "DMF_073").Cost == 1 && p1.DeckZone.First(c => c.Card.Id == "DMF_073t").Cost == 1,
            "Xanesh reduces Corrupt and Corrupted cards in the deck by (2): " + p1.DeckZone.First(c => c.Card.Id == "DMF_073").Cost + "/" + p1.DeckZone.First(c => c.Card.Id == "DMF_073t").Cost);
        Check(p1.DeckZone.Single(c => c.Card.Id == Yeti).Cost == 4, "non-Corrupt deck cards are untouched: " + p1.DeckZone.Single(c => c.Card.Id == Yeti).Cost);
        Check(p1.BoardZone.Single(m => m.Card.Id == "YOP_007").AttackDamage == 3, "Xanesh is a 3/5 body");
    }

    // ------------------------------------------------------------------ DMF_062

    private static void Gyreworm()
    {
        var game = NewGame(p1Hand: new[] { "DMF_062" }, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        GiveMana(p1, 10);
        var worm = InHand(p1, "DMF_062");
        Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, worm) && ReferenceEquals(t.Target, p2.BoardZone[0])),
            "without an Elemental played last turn Gyreworm offers no damage target");
        PlayCard(game, p1, worm, mana: 3);
        Check(p2.BoardZone[0].Damage == 0 && p1.BoardZone.Single().Card.Id == "DMF_062", "without the Elemental condition Gyreworm deals no damage");

        var game2 = NewGame(p1Hand: new[] { "DMF_100", "DMF_062" }, p2Board: new[] { Yeti }, p1Class: CardClass.DRUID);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_100", mana: 2);
        EndTurn(game2, q1);
        EndTurn(game2, q2);
        var worm2 = InHand(q1, "DMF_062");
        GiveMana(q1, 10);
        Check(q1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, worm2) && ReferenceEquals(t.Target, q2.BoardZone[0])),
            "after playing an Elemental last turn Gyreworm offers the damage target");
        PlayCard(game2, q1, worm2, q2.BoardZone[0], mana: 3);
        var yeti = q2.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(yeti.Damage == 3 && yeti.Zone == q2.BoardZone, "with an Elemental played last turn Gyreworm deals 3 damage to the chosen character: " + yeti.Damage);
    }

    // ------------------------------------------------------------------ DMF_068

    private static void OptimisticOgre()
    {
        var game = NewGame(p1Board: new[] { "DMF_068" });
        var p1 = game.Player1; var p2 = game.Player2;
        var ogre = p1.BoardZone.Single(m => m.Card.Id == "DMF_068");
        Check(ogre.AttackDamage == 6 && ogre.Health == 7, "Optimistic Ogre is a 6/7 body");
        Check(game.Process(MinionAttackTask.Any(p1, ogre, p2.Hero)) && p2.Hero.Health == 24, "with only the enemy hero Optimistic Ogre deals 6 damage: " + p2.Hero.Health);

        int intended = 0, redirected = 0;
        for (int seed = 1; seed <= 24; seed++)
        {
            var g = NewGame(p1Board: new[] { "DMF_068" }, p2Board: new[] { Yeti }, seed: seed);
            var a = g.Player1; var b = g.Player2;
            var m = a.BoardZone.Single(x => x.Card.Id == "DMF_068");
            var yeti = b.BoardZone.Single(x => x.Card.Id == Yeti);
            Check(g.Process(MinionAttackTask.Any(a, m, yeti)), "Ogre attack accepted on seed " + seed);
            if (b.Hero.Health == 24 && yeti.Damage == 0) redirected++;
            else if (b.Hero.Health == 30 && yeti.IsDead) intended++;
            else Check(false, "unexpected Optimistic Ogre outcome on seed " + seed + ": hero=" + b.Hero.Health + " yeti=" + yeti.Damage + " dead=" + yeti.IsDead);
        }
        Check(intended > 0 && redirected > 0 && intended + redirected == 24, "Optimistic Ogre attacks the intended enemy about half the time and is redirected otherwise: intended=" + intended + " redirected=" + redirected);
    }

    // ------------------------------------------------------------------ DMF_069

    private static void ClawMachine()
    {
        var game = NewGame(p1Board: new[] { "DMF_069" }, p1Deck: new[] { Yeti, Croc });
        var p1 = game.Player1;
        var claw = p1.BoardZone.Single();
        Check(claw.IsRush && claw.AttackDamage == 6 && claw.Health == 3, "Claw Machine is a 6/3 with Rush");
        Kill(game, claw);
        var drawn = (Minion)p1.HandZone.Single();
        Check(drawn.Card.Id == Yeti || drawn.Card.Id == Croc, "Deathrattle draws a minion: " + drawn.Card.Id);
        Check(drawn.AttackDamage == drawn.Card.ATK + 3 && drawn.Health == drawn.Card.Health + 3, "the drawn minion gets +3/+3 in hand: " + drawn.AttackDamage + "/" + drawn.Health);
        Check(p1.DeckZone.Count == 1, "exactly one minion left the deck: " + p1.DeckZone.Count);

        var game2 = NewGame(p1Board: new[] { "DMF_069" }, p1Deck: new[] { Fireball, "CS2_089" });
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone[0]);
        Check(q1.HandZone.Count == 0 && q1.DeckZone.Count == 2, "a deck with no minion draws nothing and leaves the spells in the deck");
    }

    // ------------------------------------------------------------------ DMF_113

    private static void FreeAdmission()
    {
        var game = NewGame(p1Hand: new[] { "DMF_113" }, p1Deck: new[] { "DMF_110", "DMF_111" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_113", mana: 3);
        Check(p1.HandZone.Count == 2 && p1.HandZone.Any(c => c.Card.Id == "DMF_110") && p1.HandZone.Any(c => c.Card.Id == "DMF_111") && p1.DeckZone.Count == 0,
            "Free Admission draws both deck minions: " + string.Join(",", p1.HandZone.Select(c => c.Card.Id)));
        Check(InHand(p1, "DMF_110").Cost == 2 && InHand(p1, "DMF_111").Cost == 1,
            "both drawn Demons get their Costs reduced by (2): " + InHand(p1, "DMF_110").Cost + "/" + InHand(p1, "DMF_111").Cost);

        var game2 = NewGame(p1Hand: new[] { "DMF_113" }, p1Deck: new[] { "DMF_110", Yeti });
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_113", mana: 3);
        Check(q1.HandZone.Count == 2 && InHand(q1, "DMF_110").Cost == 4 && InHand(q1, Yeti).Cost == 4,
            "a Demon + non-Demon pair is drawn but not discounted: " + InHand(q1, "DMF_110").Cost + "/" + InHand(q1, Yeti).Cost);

        var game3 = NewGame(p1Hand: new[] { "DMF_113" }, p1Deck: new[] { "DMF_110" });
        var r1 = game3.Player1;
        PlayFromHand(game3, r1, "DMF_113", mana: 3);
        Check(r1.HandZone.Count == 1 && InHand(r1, "DMF_110").Cost == 4 && r1.DeckZone.Count == 0,
            "a single drawn Demon is not discounted: " + InHand(r1, "DMF_110").Cost);
    }

    // ------------------------------------------------------------------ DMF_188

    private static void YShaarjDefiler()
    {
        var game = NewGame(p1Hand: new[] { "DMF_188", "DMF_073", "DMF_238" });
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_238", mana: 6);
        Check(p1.HandZone.Any(c => c.Card.Id == "DMF_073t"), "fixture: Hammer of the Naaru corrupts Darkmoon Dirigible");
        PlayFromHand(game, p1, "DMF_073t", mana: 3);
        Check(p1.BoardZone.Any(m => m.Card.Id == "DMF_073t") && p1.BoardZone.Any(m => m.Card.Id == "DMF_238t"), "fixture: the corrupted Dirigible and the Holy Elemental are in play");
        PlayFromHand(game, p1, "DMF_188", mana: 10);
        var copies = p1.HandZone.Where(c => c.Card.Id == "DMF_073t").ToArray();
        Check(copies.Length == 1 && copies[0].Cost == 0, "Y'Shaarj adds a copy of the Corrupted card played this game, costing (0) this turn: count=" + copies.Length + " cost=" + (copies.Length > 0 ? copies[0].Cost : -1));
        Check(!p1.HandZone.Any(c => c.Card.Id == "DMF_238" || c.Card.Id == "DMF_073"), "non-Corrupted cards played this game are not copied");
        Check(p1.BoardZone.Single(m => m.Card.Id == "DMF_188").AttackDamage == 10, "Y'Shaarj is a 10/10 body");
        EndTurn(game, p1);
        Check(copies[0].Zone == p1.HandZone && copies[0].Cost == 3, "the copied card stays in hand and returns to its normal Cost after the turn: " + copies[0].Cost);
    }

    // ------------------------------------------------------------------ DMF_222

    private static void RedeemedPariah()
    {
        var game = NewGame(p1Hand: new[] { "DMF_222", "DMF_227", Yeti }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_222", mana: 2);
        var pariah = p1.BoardZone.Single(m => m.Card.Id == "DMF_222");
        Check(pariah.AttackDamage == 2 && pariah.Health == 3, "Redeemed Pariah starts as a 2/3");
        PlayFromHand(game, p1, "DMF_227", mana: 3);
        Check(pariah.AttackDamage == 3 && pariah.Health == 4, "after playing an Outcast card Redeemed Pariah gains +1/+1: " + pariah.AttackDamage + "/" + pariah.Health);
        PlayFromHand(game, p1, Yeti, mana: 4);
        Check(pariah.AttackDamage == 3 && pariah.Health == 4, "playing a non-Outcast card does not trigger the Pariah: " + pariah.AttackDamage + "/" + pariah.Health);
    }

    // ------------------------------------------------------------------ DMF_223

    private static void RenownedPerformer()
    {
        var game = NewGame(p1Board: new[] { "DMF_223" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        var performer = p1.BoardZone.Single();
        Check(performer.IsRush && performer.AttackDamage == 3 && performer.Health == 3, "Renowned Performer is a 3/3 with Rush");
        Kill(game, performer);
        var assistants = p1.BoardZone.Where(m => m.Card.Id == "DMF_223t").ToArray();
        Check(assistants.Length == 2 && assistants.All(m => m.AttackDamage == 1 && m.Health == 1 && m.HasTaunt),
            "Deathrattle summons two 1/1 Assistants with Taunt: " + assistants.Length);
    }

    // ------------------------------------------------------------------ DMF_707

    private static void Magicfin()
    {
        var game = NewGame(p1Board: new[] { "DMF_707", "DMF_532" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        Kill(game, p1.BoardZone.Single(m => m.Card.Id == "DMF_532"));
        Check(p1.HandZone.Count == 1, "after a friendly Murloc dies, Magicfin adds one card to hand: " + p1.HandZone.Count);
        if (p1.HandZone.Count == 1)
        {
            var gift = p1.HandZone.Single();
            Check(gift is Minion && gift.Card.Type == CardType.MINION && gift.Card.Rarity == Rarity.LEGENDARY,
                "the added card is a random Legendary minion: " + gift.Card.Name + " (" + gift.Card.Rarity + ")");
        }

        var game2 = NewGame(p1Board: new[] { "DMF_707", Yeti }, p1Class: CardClass.SHAMAN);
        var q1 = game2.Player1;
        Kill(game2, q1.BoardZone.Single(m => m.Card.Id == Yeti));
        Check(q1.HandZone.Count == 0, "a non-Murloc friendly death adds nothing");
    }

    // ------------------------------------------------------------------ DMF_708

    private static void InaraStormcrash()
    {
        var game = NewGame(p1Hand: new[] { "DMF_708" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_708", mana: 5);
        var inara = p1.BoardZone.Single(m => m.Card.Id == "DMF_708");
        Check(inara.AttackDamage == 4 && inara.Health == 5, "Inara Stormcrash is a 4/5 body");
        Check(p1.Hero.AttackDamage == 2 && p1.Hero.HasWindfury, "on your turn your hero has +2 Attack and Windfury: " + p1.Hero.AttackDamage + "/" + p1.Hero.HasWindfury);
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "first hero attack accepted");
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "second hero attack accepted with Windfury");
        Check(p2.Hero.Health == 26, "both 2-Attack hero attacks hit the enemy hero: " + p2.Hero.Health);
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0 && !p1.Hero.HasWindfury, "during the opponent's turn the hero has no Attack and no Windfury: " + p1.Hero.AttackDamage + "/" + p1.Hero.HasWindfury);
        EndTurn(game, p2);
        Check(p1.Hero.AttackDamage == 2 && p1.Hero.HasWindfury, "the aura returns on your next turn: " + p1.Hero.AttackDamage + "/" + p1.Hero.HasWindfury);
    }

    // ------------------------------------------------------------------ DMF_102

    private static void GameMaster()
    {
        var game = NewGame(p1Hand: new[] { "DMF_102", "EX1_287", "EX1_289", Yeti }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        Check(InHand(p1, "EX1_287").Cost == 3 && InHand(p1, "EX1_289").Cost == 3 && InHand(p1, Yeti).Cost == 4, "fixture: secrets cost 3 before Game Master");
        PlayFromHand(game, p1, "DMF_102", mana: 2);
        Check(InHand(p1, "EX1_287").Cost == 1 && InHand(p1, "EX1_289").Cost == 1 && InHand(p1, Yeti).Cost == 4,
            "Game Master makes both Secrets in hand cost (1) and leaves Yeti at 4: " + InHand(p1, "EX1_287").Cost + "/" + InHand(p1, "EX1_289").Cost + "/" + InHand(p1, Yeti).Cost);
        PlayFromHand(game, p1, "EX1_287", mana: 1);
        Check(p1.SecretZone.Count == 1, "the first Secret is played for (1): " + p1.SecretZone.Count);
        Check(InHand(p1, "EX1_289").Cost == 3, "after the first Secret is played, the second Secret returns to its normal Cost: " + InHand(p1, "EX1_289").Cost);
        PlayFromHand(game, p1, "EX1_289", mana: 3);
        Check(p1.SecretZone.Count == 2, "the second Secret is played for its normal (3) Cost: " + p1.SecretZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_102", "EX1_287", "EX1_289", Yeti }, p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_102", mana: 2);
        PlayFromHand(game2, q1, "EX1_287", mana: 1);
        Check(InHand(q1, "EX1_289").Cost == 3, "fixture: second Secret is back to 3 this turn");
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        Check(InHand(q1, "EX1_289").Cost == 1, "on the next turn the first Secret again costs (1): " + InHand(q1, "EX1_289").Cost);
        PlayFromHand(game2, q1, "EX1_289", mana: 1);
        Check(q1.SecretZone.Count == 2, "the first Secret of the next turn is played for (1): " + q1.SecretZone.Count);

        var game3 = NewGame(p1Hand: new[] { "EX1_287", "EX1_289" }, p1Class: CardClass.MAGE);
        Check(InHand(game3.Player1, "EX1_287").Cost == 3 && InHand(game3.Player1, "EX1_289").Cost == 3, "without Game Master Secrets keep their normal Cost");
    }

    // ------------------------------------------------------------------ DMF_116

    private static void NamelessOne()
    {
        var game = NewGame(p1Hand: new[] { "DMF_116" }, p2Board: new[] { "DMF_064t" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1; var p2 = game.Player2;
        var target = p2.BoardZone.Single(m => m.Card.Id == "DMF_064t");
        Check(target.AttackDamage == 8 && target.Health == 8 && target.HasDivineShield && target.HasTaunt, "fixture: enemy Carousel Gryphon is an 8/8 with Divine Shield and Taunt");
        PlayFromHand(game, p1, "DMF_116", target, mana: 4);
        var copy = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "DMF_064t");
        Check(copy != null, "The Nameless One becomes a copy of the chosen minion: " + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
        if (copy != null)
        {
            Check(copy.AttackDamage == 4 && copy.Health == 4 && copy.HasDivineShield && copy.HasTaunt && copy.Card.Name == "Carousel Gryphon",
                "the copy is a 4/4 Carousel Gryphon with its copied Divine Shield and Taunt: " + copy.AttackDamage + "/" + copy.Health + " ds=" + copy.HasDivineShield + " taunt=" + copy.HasTaunt);
        }
        Check(target.Zone == p2.BoardZone && target.AttackDamage == 8 && target.Health == 8 && !target.HasDivineShield && !target.HasTaunt,
            "the chosen minion is Silenced after the copy is taken: " + target.AttackDamage + "/" + target.Health + " ds=" + target.HasDivineShield + " taunt=" + target.HasTaunt);
        Check(!p1.BoardZone.Any(m => m.Card.Id == "DMF_116"), "the original Nameless One body is replaced");
    }

    // ------------------------------------------------------------------ DMF_229

    private static void Stiltstepper()
    {
        var game = NewGame(p1Hand: new[] { "DMF_229", Wisp, Fireball }, p1Deck: new[] { Croc, Croc }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_229", mana: 3);
        var stepper = p1.BoardZone.Single(m => m.Card.Id == "DMF_229");
        Check(stepper.AttackDamage == 4 && stepper.Health == 1, "Stiltstepper is a 4/1 body");
        Check(InHand(p1, Croc) != null && p1.DeckZone.Count == 1 && p1.Hero.AttackDamage == 0, "Battlecry draws a card and the hero has no Attack yet");
        PlayFromHand(game, p1, Wisp, mana: 0);
        Check(p1.Hero.AttackDamage == 0, "playing a different card does not give the hero Attack");
        PlayFromHand(game, p1, Croc, mana: 2);
        Check(p1.Hero.AttackDamage == 4, "playing the card drawn by Stiltstepper gives the hero +4 Attack this turn: " + p1.Hero.AttackDamage);
        PlayFromHand(game, p1, Fireball, p2.Hero, mana: 4);
        Check(p1.Hero.AttackDamage == 4, "the +4 Attack survives other plays during the turn: " + p1.Hero.AttackDamage);
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0, "the +4 Attack expires at end of turn: " + p1.Hero.AttackDamage);

        var game2 = NewGame(p1Hand: new[] { "DMF_229" }, p1Deck: new[] { Croc, Croc }, p1Class: CardClass.DEMONHUNTER);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_229", mana: 3);
        Check(q1.HandZone.Single().Card.Id == Croc && q1.Hero.AttackDamage == 0, "fixture: Stiltstepper drew Croc");
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        PlayFromHand(game2, q1, Croc, mana: 2);
        Check(q1.Hero.AttackDamage == 0, "playing the drawn card on a later turn gives no Attack: " + q1.Hero.AttackDamage);
    }

    // ------------------------------------------------------------------ DMF_249

    private static void Acrobatics()
    {
        var game = NewGame(p1Hand: new[] { "DMF_249", Yeti }, p1Deck: new[] { Wisp, Croc, Croc, Wisp }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_249", mana: 3);
        Check(p1.HandZone.Count(c => c.Card.Id == Wisp) == 1 && p1.HandZone.Count(c => c.Card.Id == Croc) == 1 && p1.DeckZone.Count == 2 && p1.HandZone.Count == 3,
            "Acrobatics draws 2 cards: hand=" + string.Join(",", p1.HandZone.Select(c => c.Card.Id)) + " deck=" + p1.DeckZone.Count);
        PlayFromHand(game, p1, Wisp, mana: 0);
        Check(p1.DeckZone.Count == 2 && p1.HandZone.Count == 2, "playing only the first drawn card draws nothing more: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);
        PlayFromHand(game, p1, Croc, mana: 2);
        Check(p1.DeckZone.Count == 0 && p1.HandZone.Count == 3 && p1.HandZone.Any(c => c.Card.Id == Wisp) && p1.HandZone.Any(c => c.Card.Id == Croc) && p1.HandZone.Any(c => c.Card.Id == Yeti),
            "playing both drawn cards draws 2 more: hand=" + string.Join(",", p1.HandZone.Select(c => c.Card.Id)) + " deck=" + p1.DeckZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_249", Yeti }, p1Deck: new[] { Wisp, Croc, Croc, Wisp }, p1Class: CardClass.DEMONHUNTER);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_249", mana: 3);
        PlayFromHand(game2, q1, Wisp, mana: 0);
        Check(q1.DeckZone.Count == 2 && q1.HandZone.Count == 2, "fixture: one drawn card played, no extra draw yet");
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        PlayFromHand(game2, q1, Croc, mana: 2);
        // The start of turn two draws one card normally (deck 2 -> 1); playing a drawn card after that turn still
        // must not trigger the extra two draws (which would empty the deck and leave three cards in hand).
        Check(q1.DeckZone.Count == 1 && q1.HandZone.Count == 2,
            "playing the second drawn card on a later turn does not draw 2: hand=" + string.Join(",", q1.HandZone.Select(c => c.Card.Id)) + " deck=" + q1.DeckZone.Count);

        var game3 = NewGame(p1Hand: new[] { "DMF_249", Yeti, Fireball }, p1Deck: new[] { Wisp, Croc, Croc, Wisp }, p1Class: CardClass.DEMONHUNTER);
        var r1 = game3.Player1;
        PlayFromHand(game3, r1, "DMF_249", mana: 3);
        PlayFromHand(game3, r1, Yeti, mana: 4);
        Check(r1.DeckZone.Count == 2 && r1.HandZone.Count == 3, "playing another card after Acrobatics without playing the drawn cards does not draw: deck=" + r1.DeckZone.Count + " hand=" + r1.HandZone.Count);
    }

    // ------------------------------------------------------------------ DMF_518

    private static void MalevolentStrike()
    {
        var game = NewGame(p1Hand: new[] { "DMF_518" }, p1Deck: new[] { Yeti, Yeti, Yeti, Yeti, Yeti }, p2Board: new[] { Yeti }, p1Class: CardClass.ROGUE, raw: true);
        var p1 = game.Player1; var p2 = game.Player2;
        // StartGame performs the normal turn-one draw, so four of the five original Yetis remain in the deck.
        Check(p1.DeckZone.Count == 4 && p1.DeckZone.All(m => m.Card.Id == Yeti) && InHand(p1, "DMF_518") != null,
            "fixture: raw deck with four original Yetis: deck=" + p1.DeckZone.Count + " hand=[" + string.Join(",", p1.HandZone.Select(m => m.Card.Id)) + "]");
        int originalNotStarted = p1.DeckZone.Count(m => SelfCondition.IsNotStartInDeck.Eval(m));
        Check(originalNotStarted == 0, "every staged deck card counts as having started in the deck: not-started=" + originalNotStarted + " ids=" + string.Join(",", p1.DeckZone.Select(m => m.Id)));
        Check(InHand(p1, "DMF_518").Cost == 5, "Malevolent Strike starts at 5 with only original deck cards: " + InHand(p1, "DMF_518").Cost);
        for (int i = 0; i < 2; i++) Generic.ShuffleIntoDeck(p1, p1.Hero, Entity.FromCard(p1, Cards.FromId(Yeti)));
        game.DeathProcessingAndAuraUpdate();
        Check(p1.DeckZone.Count == 6 && p1.DeckZone.Count(m => SelfCondition.IsNotStartInDeck.Eval(m)) == 2, "two generated cards are in the deck: deck=" + p1.DeckZone.Count);
        Check(InHand(p1, "DMF_518").Cost == 3, "each card in deck that didn't start there reduces the Cost by (1): " + InHand(p1, "DMF_518").Cost);
        for (int i = 0; i < 4; i++) Generic.ShuffleIntoDeck(p1, p1.Hero, Entity.FromCard(p1, Cards.FromId(Yeti)));
        game.DeathProcessingAndAuraUpdate();
        Check(InHand(p1, "DMF_518").Cost == 0, "six non-original deck cards reduce the 5-Cost spell to 0 (floored): " + InHand(p1, "DMF_518").Cost);
        var target = p2.BoardZone[0];
        PlayFromHand(game, p1, "DMF_518", target, mana: 0);
        Check(target.IsDead && p2.BoardZone.Count == 0, "Malevolent Strike destroys the chosen minion");
    }

    // ------------------------------------------------------------------ DMF_534

    private static void DeckOfChaos()
    {
        var game = NewGame(p1Hand: new[] { "DMF_534" }, p1Deck: new[] { "DMF_070", "DMF_100", "DMF_529", Yeti }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        Check(DeckCard(p1, "DMF_070").Cost == 10 && ((Minion)DeckCard(p1, "DMF_070")).AttackDamage == 1 && ((Minion)DeckCard(p1, "DMF_070")).Health == 1, "fixture: Darkmoon Rabbit is a 10-Cost 1/1");
        Check(DeckCard(p1, "DMF_100").Cost == 2 && ((Minion)DeckCard(p1, "DMF_100")).AttackDamage == 3, "fixture: Confection Cyclone is a 2-Cost 3-Attack minion");
        Check(DeckCard(p1, "DMF_529").Cost == 2 && ((Minion)DeckCard(p1, "DMF_529")).AttackDamage == 1, "fixture: E.T.C. is a 2-Cost 1-Attack minion");
        PlayFromHand(game, p1, "DMF_534", mana: 5);
        Check(DeckCard(p1, "DMF_070").Cost == 1 && ((Minion)DeckCard(p1, "DMF_070")).AttackDamage == 10 && ((Minion)DeckCard(p1, "DMF_070")).Health == 1,
            "Darkmoon Rabbit swaps to a 1-Cost 10-Attack minion with unchanged 1 Health: cost=" + DeckCard(p1, "DMF_070").Cost + " " + ((Minion)DeckCard(p1, "DMF_070")).AttackDamage + "/" + ((Minion)DeckCard(p1, "DMF_070")).Health);
        Check(DeckCard(p1, "DMF_100").Cost == 3 && ((Minion)DeckCard(p1, "DMF_100")).AttackDamage == 2,
            "Confection Cyclone swaps to a 3-Cost 2-Attack minion: cost=" + DeckCard(p1, "DMF_100").Cost + " atk=" + ((Minion)DeckCard(p1, "DMF_100")).AttackDamage);
        Check(DeckCard(p1, "DMF_529").Cost == 1 && ((Minion)DeckCard(p1, "DMF_529")).AttackDamage == 2,
            "E.T.C. swaps to a 1-Cost 2-Attack minion: cost=" + DeckCard(p1, "DMF_529").Cost + " atk=" + ((Minion)DeckCard(p1, "DMF_529")).AttackDamage);
        Check(DeckCard(p1, Yeti).Cost == 4 && ((Minion)DeckCard(p1, Yeti)).AttackDamage == 4, "a 4-Cost 4-Attack minion is unchanged by the swap");
        new DrawTask(4).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.HandZone.Count == 4 && InHand(p1, "DMF_070").Cost == 1 && ((Minion)InHand(p1, "DMF_070")).AttackDamage == 10,
            "the swapped values persist in hand: cost=" + InHand(p1, "DMF_070").Cost + " atk=" + ((Minion)InHand(p1, "DMF_070")).AttackDamage);
        PlayFromHand(game, p1, "DMF_070", mana: 1);
        var rabbit = p1.BoardZone.Single(m => m.Card.Id == "DMF_070");
        Check(rabbit.AttackDamage == 10 && rabbit.Health == 1, "the swapped Darkmoon Rabbit enters play as a 1-Cost 10/1: " + rabbit.AttackDamage + "/" + rabbit.Health);
    }

    private static IPlayable DeckCard(Controller c, string id) => c.DeckZone.First(x => x.Card.Id == id);

    // ------------------------------------------------------------------ YOP_010

    private static void ImprisonedCelestial()
    {
        var game = NewGame(p1Hand: new[] { "YOP_010", Fireball, Fireball }, p1Board: new[] { Yeti }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        PlayFromHand(game, p1, "YOP_010", mana: 3);
        var celestial = p1.BoardZone.Single(m => m.Card.Id == "YOP_010");
        Check(celestial.IsDormant && celestial.AttackDamage == 4 && celestial.Health == 5 && DormantRules.TurnsRemaining(celestial) == 2,
            "Imprisoned Celestial enters Dormant for 2 turns as a 4/5: remaining=" + DormantRules.TurnsRemaining(celestial));
        PlayFromHand(game, p1, Fireball, p2.Hero, mana: 4);
        Check(!yeti.HasDivineShield && !celestial.HasDivineShield, "a spell cast while the Celestial is Dormant does not trigger Spellburst");
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(celestial.IsDormant && DormantRules.TurnsRemaining(celestial) == 1, "after one owned turn start the Celestial still sleeps: remaining=" + DormantRules.TurnsRemaining(celestial));
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(!celestial.IsDormant, "after two turns the Celestial awakens");
        Check(!yeti.HasDivineShield, "no Divine Shield before an awake Spellburst");
        PlayFromHand(game, p1, Fireball, p2.Hero, mana: 4);
        Check(yeti.HasDivineShield && celestial.HasDivineShield && !p1.Hero.HasDivineShield,
            "the first spell after awakening gives every friendly minion Divine Shield: yeti=" + yeti.HasDivineShield + " celestial=" + celestial.HasDivineShield);
    }

    // ------------------------------------------------------------------ YOP_021

    private static void ImprisonedPhoenix()
    {
        var game = NewGame(p1Hand: new[] { "YOP_021", "DMF_701", "DMF_701" });
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "YOP_021", mana: 2);
        var phoenix = p1.BoardZone.Single(m => m.Card.Id == "YOP_021");
        Check(phoenix.IsDormant && phoenix.AttackDamage == 2 && phoenix.Health == 3 && DormantRules.TurnsRemaining(phoenix) == 2,
            "Imprisoned Phoenix enters Dormant for 2 turns as a 2/3: remaining=" + DormantRules.TurnsRemaining(phoenix));
        Check(phoenix.Card.SpellPower == 2 && p1.CurrentSpellPower == 0, "printed Spell Damage stays inactive during Dormant: " + p1.CurrentSpellPower);
        PlayFromHand(game, p1, "DMF_701", p2.Hero, mana: 4);
        Check(p2.Hero.Health == 26, "Dunk Tank deals its base 4 while the Phoenix sleeps: enemy hero=" + p2.Hero.Health);
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(phoenix.IsDormant && DormantRules.TurnsRemaining(phoenix) == 1 && p1.CurrentSpellPower == 0,
            "after one owned turn start the Phoenix still sleeps: remaining=" + DormantRules.TurnsRemaining(phoenix));
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(!phoenix.IsDormant && phoenix.AttackDamage == 2 && phoenix.Health == 3, "after two turns the Phoenix awakens as a 2/3");
        Check(p1.CurrentSpellPower == 2, "after awakening the Phoenix provides Spell Damage +2: " + p1.CurrentSpellPower);
        PlayFromHand(game, p1, "DMF_701", p2.Hero, mana: 4);
        Check(p2.Hero.Health == 20, "after awakening, Dunk Tank deals 6 damage including Spell Damage: enemy hero=" + p2.Hero.Health);
    }

    // ------------------------------------------------------------------ YOP_008

    private static void Lightsteed()
    {
        var game = NewGame(p1Hand: new[] { "YOP_008", "CS2_089" }, p1Board: new[] { Yeti }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        var yeti = p1.BoardZone.Single(m => m.Card.Id == Yeti);
        yeti.Damage = 3;
        PlayFromHand(game, p1, "YOP_008", mana: 4);
        var steed = p1.BoardZone.Single(m => m.Card.Id == "YOP_008");
        Check(steed.AttackDamage == 3 && steed.Health == 6, "Lightsteed is a 3/6 body");
        PlayFromHand(game, p1, "CS2_089", yeti, mana: 2);
        Check(yeti.Damage == 0 && yeti.Health == 7 && yeti.AppliedEnchantments.Any(e => e.Card.Id == "YOP_008e"),
            "Holy Light heals the Yeti to full and Lightsteed adds +2 Health: damage=" + yeti.Damage + " health=" + yeti.Health + " enchants=" + string.Join(",", yeti.AppliedEnchantments.Select(e => e.Card.Id)));
        Check(steed.Health == 6, "the Lightsteed itself is not affected when only the Yeti was healed: " + steed.Health);

        var game2 = NewGame(p1Hand: new[] { "CS2_089" }, p1Board: new[] { Yeti }, p1Class: CardClass.PRIEST);
        var q1 = game2.Player1;
        var yeti2 = q1.BoardZone.Single(m => m.Card.Id == Yeti);
        yeti2.Damage = 3;
        PlayFromHand(game2, q1, "CS2_089", yeti2, mana: 2);
        Check(yeti2.Damage == 0 && yeti2.Health == 5 && !(yeti2.AppliedEnchantments?.Any(e => e.Card.Id == "YOP_008e") ?? false),
            "without Lightsteed Holy Light heals the Yeti to its normal 5 Health: " + yeti2.Health);

        var game3 = NewGame(p1Hand: new[] { "CS2_089" }, p1Board: new[] { Yeti, "YOP_008" }, p1Class: CardClass.PRIEST);
        var r1 = game3.Player1;
        var yeti3 = r1.BoardZone.Single(m => m.Card.Id == Yeti);
        yeti3.Damage = 3;
        r1.BoardZone.Single(m => m.Card.Id == "YOP_008").Silence();
        PlayFromHand(game3, r1, "CS2_089", yeti3, mana: 2);
        Check(yeti3.Health == 5 && !(yeti3.AppliedEnchantments?.Any(e => e.Card.Id == "YOP_008e") ?? false),
            "a silenced Lightsteed grants no +2 Health: " + yeti3.Health);
    }

    // ------------------------------------------------------------------ DMF_230

    private static void Ilgynoth()
    {
        var game = NewGame(p1Board: new[] { "DMF_247t" });
        var p1 = game.Player1; var p2 = game.Player2;
        p1.Hero.Damage = 5;
        var hound = p1.BoardZone.Single(m => m.Card.Id == "DMF_247t");
        Check(hound.HasLifeSteal && hound.AttackDamage == 3, "fixture: 3-Attack Lifesteal Felhound");
        Check(game.Process(MinionAttackTask.Any(p1, hound, p2.Hero)), "baseline Lifesteal attack accepted");
        Check(p1.Hero.Health == 28 && p2.Hero.Health == 27,
            "without Il'gynoth Lifesteal heals its controller for 3 and damages the enemy hero by 3: own=" + p1.Hero.Health + " enemy=" + p2.Hero.Health);

        var game2 = NewGame(p1Board: new[] { "DMF_230", "DMF_247t" });
        var q1 = game2.Player1; var q2 = game2.Player2;
        q1.Hero.Damage = 5;
        var ilgynoth = q1.BoardZone.Single(m => m.Card.Id == "DMF_230");
        Check(ilgynoth.HasLifeSteal && ilgynoth.AttackDamage == 2 && ilgynoth.Health == 6, "Il'gynoth is a 2/6 with Lifesteal");
        var hound2 = q1.BoardZone.Single(m => m.Card.Id == "DMF_247t");
        Check(game2.Process(MinionAttackTask.Any(q1, hound2, q2.Hero)), "Il'gynoth Lifesteal attack accepted");
        Check(q1.Hero.Health == 25 && q2.Hero.Health == 24,
            "with Il'gynoth, Lifesteal leaves the controller's hero at 25 and deals 3 instead to the enemy hero (27 - 3 = 24): own=" + q1.Hero.Health + " enemy=" + q2.Hero.Health);

        var game3 = NewGame(p1Board: new[] { "DMF_230" });
        var r1 = game3.Player1; var r2 = game3.Player2;
        r1.Hero.Damage = 5;
        var body = r1.BoardZone.Single(m => m.Card.Id == "DMF_230");
        Check(game3.Process(MinionAttackTask.Any(r1, body, r2.Hero)), "Il'gynoth attack accepted");
        Check(r1.Hero.Health == 25 && r2.Hero.Health == 26,
            "Il'gynoth's own 2 Lifesteal damage goes to the enemy hero: own=" + r1.Hero.Health + " enemy=" + r2.Hero.Health);

        var game4 = NewGame(p1Board: new[] { "DMF_230", "DMF_247t" });
        var s1 = game4.Player1; var s2 = game4.Player2;
        s1.Hero.Damage = 5;
        s1.BoardZone.Single(m => m.Card.Id == "DMF_230").Silence();
        var hound3 = s1.BoardZone.Single(m => m.Card.Id == "DMF_247t");
        Check(game4.Process(MinionAttackTask.Any(s1, hound3, s2.Hero)), "attack next to silenced Il'gynoth accepted");
        Check(s1.Hero.Health == 28 && s2.Hero.Health == 27,
            "a silenced Il'gynoth does not redirect Lifesteal: own=" + s1.Hero.Health + " enemy=" + s2.Hero.Health);
    }

    // ------------------------------------------------------------------ DMF_107

    private static void RiggedFaireGame()
    {
        var game = NewGame(p1Hand: new[] { "DMF_107" }, p1Deck: Enumerable.Repeat(Yeti, 10).ToArray(), p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_107", mana: 3);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "DMF_107", "Rigged Faire Game is armed in the SecretZone");
        EndTurn(game, p1);
        EndTurn(game, game.Player2);
        Check(p1.SecretZone.Count == 0, "at the owner's next turn start the Secret reveals and leaves the SecretZone: " + p1.SecretZone.Count);
        Check(p1.HandZone.Count == 4 && p1.DeckZone.Count == 6,
            "with no damage taken the Secret draws 3 cards in addition to the normal turn draw: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_107" }, p1Deck: Enumerable.Repeat(Yeti, 10).ToArray(), p2Hand: new[] { Fireball }, p1Class: CardClass.MAGE);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_107", mana: 3);
        EndTurn(game2, q1);
        PlayFromHand(game2, q2, Fireball, q1.Hero, mana: 4);
        Check(q1.Hero.Health == 24, "fixture: the opponent's Fireball damaged the hero to 24");
        Check(q1.SecretZone.Count == 1, "the Secret stays armed after the damage");
        EndTurn(game2, q2);
        Check(q1.SecretZone.Count == 1 && q1.SecretZone.Single().Card.Id == "DMF_107", "taking damage during the opponent's turn prevents the Secret from revealing at turn start");
        Check(q1.HandZone.Count == 1 && q1.DeckZone.Count == 9, "only the normal turn draw happens: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count);
        EndTurn(game2, q1);
        EndTurn(game2, q2);
        Check(q1.SecretZone.Count == 0 && q1.HandZone.Count == 5 && q1.DeckZone.Count == 5,
            "the still-armed Secret reveals on the next undamaged turn start and draws 3: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count + " secret=" + q1.SecretZone.Count);
    }

    // ------------------------------------------------------------------ YOP_006

    private static void Hysteria()
    {
        var wisps = Enumerable.Repeat(Wisp, 6).ToArray();
        var game = NewGame(p1Hand: new[] { "YOP_006" }, p1Board: wisps, p2Board: new[] { Yeti });
        var p1 = game.Player1; var p2 = game.Player2;
        var yeti = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        GiveMana(p1, 10);
        Check(!p1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && ReferenceEquals(t.Source, InHand(p1, "YOP_006")) && ReferenceEquals(t.Target, p1.BoardZone[0])),
            "Hysteria cannot target a friendly minion");
        PlayFromHand(game, p1, "YOP_006", yeti, mana: 4);
        Check(yeti.IsDead && p2.BoardZone.Count == 0, "Hysteria makes the chosen 4/5 Yeti attack Wisps until it dies: enemy board=" + p2.BoardZone.Count);
        Check(p1.BoardZone.Count(m => m.Card.Id == Wisp) == 1, "the Yeti killed five of the six 1/1 Wisps before dying: left=" + p1.BoardZone.Count);
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "all Hysteria combats are between minions; neither hero takes damage");

        var game2 = NewGame(p1Hand: new[] { "YOP_006" }, p1Board: new[] { Yeti }, p2Board: new[] { Croc });
        var q1 = game2.Player1; var q2 = game2.Player2;
        var croc = q2.BoardZone.Single(m => m.Card.Id == Croc);
        var defender2 = q1.BoardZone.Single(m => m.Card.Id == Yeti);
        PlayFromHand(game2, q1, "YOP_006", croc, mana: 4);
        Check(croc.IsDead && q2.BoardZone.Count == 0, "the weak Croc dies attacking the Yeti");
        Check(defender2.Zone == q1.BoardZone && defender2.Damage == 2 && defender2.Health == 3,
            "the Yeti took exactly one 2-damage hit and made only the one counterattack: damage=" + defender2.Damage + " health=" + defender2.Health);

        var game3 = NewGame(p1Hand: new[] { "YOP_006" }, p2Board: new[] { Yeti });
        var r1 = game3.Player1; var r2 = game3.Player2;
        PlayFromHand(game3, r1, "YOP_006", r2.BoardZone[0], mana: 4);
        Check(r2.BoardZone.Count == 1 && r2.BoardZone[0].Damage == 0 && r1.BoardZone.Count == 0, "with no other minion the chosen minion stays untouched");
    }

    // ------------------------------------------------------------------ DMF_108

    private static void DeckOfLunacy()
    {
        var game = NewGame(p1Hand: new[] { "DMF_108" }, p1Deck: new[] { Fireball, "CS2_089", Yeti, "DMF_238" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 4 && p1.DeckZone.Any(c => c.Card.Id == "CS2_089"), "fixture: deck has Fireball, Holy Light, a Yeti and a weapon");
        PlayFromHand(game, p1, "DMF_108", mana: 2);
        Check(p1.DeckZone.Count == 4, "Deck of Lunacy transforms in place; the deck size is unchanged: " + p1.DeckZone.Count);
        var spells = p1.DeckZone.Where(c => c.Card.Type == CardType.SPELL).ToArray();
        Check(spells.Length == 2, "the deck still has exactly two spells: " + spells.Length);
        var high = spells.SingleOrDefault(c => c.Card.Cost == 7);
        var low = spells.SingleOrDefault(c => c.Card.Cost == 5);
        Check(high != null && low != null, "the 4-Cost Fireball became a 7-Cost spell and the 2-Cost Holy Light became a 5-Cost spell: " + string.Join(",", spells.Select(c => c.Card.Cost + "->" + c.Cost)));
        if (high != null && low != null)
        {
            Check(high.Cost == 4 && low.Cost == 2 && high.Card.Collectible && low.Card.Collectible,
                "the transformed spells keep their original Costs (4 and 2): " + high.Cost + "/" + low.Cost + " ids=" + high.Card.Id + "/" + low.Card.Id);
        }
        Check(p1.DeckZone.Single(c => c.Card.Id == Yeti).Cost == 4 && ((Minion)p1.DeckZone.Single(c => c.Card.Id == Yeti)).AttackDamage == 4, "the Yeti in the deck is untouched");
        Check(p1.DeckZone.Any(c => c.Card.Id == "DMF_238" && c.Card.Type == CardType.WEAPON), "the weapon in the deck is untouched");
        new DrawTask(4).Process(game, p1, p1.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(p1.HandZone.Count == 4 && p1.HandZone.Any(c => c.Card.Type == CardType.SPELL && c.Card.Cost == 7 && c.Cost == 4)
            && p1.HandZone.Any(c => c.Card.Type == CardType.SPELL && c.Card.Cost == 5 && c.Cost == 2),
            "the kept Costs persist when the transformed spells are drawn: " + string.Join(",", p1.HandZone.Select(c => c.Card.Id + "(" + c.Card.Cost + "->" + c.Cost + ")")));
    }

    // ------------------------------------------------------------------ DMF_123

    private static void OpenTheCages()
    {
        var companions = new[] { "NEW1_034", "NEW1_033", "NEW1_032" };
        var game = NewGame(p1Hand: new[] { "DMF_123" }, p1Board: new[] { Yeti, Croc }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_123", mana: 2);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "DMF_123", "Open the Cages is armed in the SecretZone");
        Check(p1.BoardZone.Count == 2, "fixture: two friendly minions before the turn starts");
        EndTurn(game, p1);
        EndTurn(game, game.Player2);
        Check(p1.SecretZone.Count == 0, "at the owner's next turn start, with two minions, the Secret reveals: " + p1.SecretZone.Count);
        var companion = p1.BoardZone.FirstOrDefault(m => companions.Contains(m.Card.Id));
        Check(p1.BoardZone.Count == 3 && companion != null && p1.BoardZone.Count(m => companions.Contains(m.Card.Id)) == 1,
            "the Secret summons exactly one Animal Companion (Huffer, Leokk or Misha): board=" + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
        if (companion != null)
        {
            Check((companion.Card.Id == "NEW1_034" && companion.AttackDamage == 4 && companion.Health == 2)
                || (companion.Card.Id == "NEW1_033" && companion.AttackDamage == 2 && companion.Health == 4)
                || (companion.Card.Id == "NEW1_032" && companion.AttackDamage == 4 && companion.Health == 4),
                "the summoned companion has its printed stats: " + companion.Card.Id + " " + companion.AttackDamage + "/" + companion.Health);
        }

        var game2 = NewGame(p1Hand: new[] { "DMF_123", Yeti }, p1Board: new[] { Yeti }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p1Class: CardClass.HUNTER);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_123", mana: 2);
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        Check(q1.SecretZone.Count == 1 && q1.BoardZone.Count == 1 && !q1.BoardZone.Any(m => companions.Contains(m.Card.Id)),
            "with only one minion at turn start the Secret stays armed and summons nothing: board=" + q1.BoardZone.Count + " secret=" + q1.SecretZone.Count);
        PlayFromHand(game2, q1, Yeti, mana: 4);
        Check(q1.BoardZone.Count == 2, "fixture: the second friendly minion is played");
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        var late = q1.BoardZone.FirstOrDefault(m => companions.Contains(m.Card.Id));
        Check(q1.SecretZone.Count == 0 && q1.BoardZone.Count == 3 && late != null,
            "after a later turn starts with two minions the still-armed Secret reveals and summons one Animal Companion: board=" + string.Join(",", q1.BoardZone.Select(m => m.Card.Id)) + " secret=" + q1.SecretZone.Count);
    }

    // ------------------------------------------------------------------ YOP_004

    private static void EnvoyRustwix()
    {
        var primes = new[] { "BT_713t", "BT_197t", "BT_109t", "BT_309t", "BT_123t", "BT_019t", "BT_210t", "BT_028t", "BT_136t" };
        var game = NewGame(p1Board: new[] { "YOP_004" }, p1Deck: Enumerable.Repeat(Yeti, 5).ToArray(), p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        var envoy = p1.BoardZone.Single(m => m.Card.Id == "YOP_004");
        Check(envoy.HasDeathrattle && envoy.AttackDamage == 5 && envoy.Health == 4, "Envoy Rustwix is a 5/4 with Deathrattle");
        Kill(game, envoy);
        Check(p1.DeckZone.Count == 8, "the Deathrattle shuffles 3 cards into the 5-card deck: " + p1.DeckZone.Count);
        var shuffled = p1.DeckZone.Where(c => primes.Contains(c.Card.Id)).ToArray();
        Check(shuffled.Length == 3 && shuffled.All(c => c is Minion && c.Card.Type == CardType.MINION), "all three added cards are Prime Legendary minions: " + string.Join(",", shuffled.Select(c => c.Card.Id)));
        Check(p1.DeckZone.Count(c => c.Card.Id == Yeti) == 5, "the five original Yetis remain in the deck");
        Check(p1.GraveyardZone.Any(c => c.Card.Id == "YOP_004"), "Envoy Rustwix itself is in the graveyard");
    }

    // ------------------------------------------------------------------ YOP_012

    private static void Deathwarden()
    {
        var game = NewGame(p1Board: new[] { "DMF_069" }, p1Deck: new[] { Yeti, Croc });
        var p1 = game.Player1;
        Kill(game, p1.BoardZone.Single(m => m.Card.Id == "DMF_069"));
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 1, "baseline: Claw Machine's Deathrattle draws a minion");

        var game2 = NewGame(p1Board: new[] { "YOP_012", "DMF_069" }, p1Deck: new[] { Yeti, Croc });
        var q1 = game2.Player1;
        var warden = q1.BoardZone.Single(m => m.Card.Id == "YOP_012");
        Check(warden.AttackDamage == 2 && warden.Health == 5, "Deathwarden is a 2/5 body");
        Kill(game2, q1.BoardZone.Single(m => m.Card.Id == "DMF_069"));
        Check(q1.HandZone.Count == 0 && q1.DeckZone.Count == 2 && q1.BoardZone.Any(m => m.Card.Id == "YOP_012"),
            "with Deathwarden in play a friendly Claw Machine's Deathrattle does not trigger: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count);
        Check(q1.GraveyardZone.Any(c => c.Card.Id == "DMF_069"), "the Claw Machine still dies and reaches the graveyard");

        var game3 = NewGame(p1Board: new[] { "DMF_069" }, p2Board: new[] { "YOP_012" }, p1Deck: new[] { Yeti, Croc });
        var r1 = game3.Player1;
        Kill(game3, r1.BoardZone.Single(m => m.Card.Id == "DMF_069"));
        Check(r1.HandZone.Count == 0 && r1.DeckZone.Count == 2, "an enemy Deathwarden also prevents the friendly Claw Machine's Deathrattle: hand=" + r1.HandZone.Count + " deck=" + r1.DeckZone.Count);

        var game4 = NewGame(p1Board: new[] { "YOP_012", "DMF_069" }, p1Deck: new[] { Yeti, Croc });
        var s1 = game4.Player1;
        s1.BoardZone.Single(m => m.Card.Id == "YOP_012").Silence();
        Kill(game4, s1.BoardZone.Single(m => m.Card.Id == "DMF_069"));
        Check(s1.HandZone.Count == 1 && ((Minion)s1.HandZone[0]).AttackDamage == ((Minion)s1.HandZone[0]).Card.ATK + 3,
            "a silenced Deathwarden no longer suppresses Deathrattles: hand=" + s1.HandZone.Count);

        var game5 = NewGame(p1Board: new[] { "YOP_012", "DMF_223" }, p1Class: CardClass.DEMONHUNTER);
        var t1 = game5.Player1;
        Kill(game5, t1.BoardZone.Single(m => m.Card.Id == "DMF_223"));
        Check(t1.BoardZone.Count == 1 && t1.BoardZone[0].Card.Id == "YOP_012", "Deathwarden also suppresses Renowned Performer's summon Deathrattle: board=" + string.Join(",", t1.BoardZone.Select(m => m.Card.Id)));
    }

    // ------------------------------------------------------------------ DMF_089

    private static void MaximaBlastenheimer()
    {
        var game = NewGame(p1Hand: new[] { "DMF_089" }, p1Deck: new[] { Yeti, Fireball, "CS2_089" }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        Check(p1.DeckZone.Count == 3, "fixture: deck holds one Yeti and two spells");
        PlayFromHand(game, p1, "DMF_089", mana: 6);
        Check(p2.Hero.Health == 26, "the recruited Yeti attacks the enemy hero for 4: " + p2.Hero.Health);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == "DMF_089", "the recruited Yeti dies after attacking; only the 4/4 body remains: board=" + string.Join(",", p1.BoardZone.Select(m => m.Card.Id)));
        Check(p1.BoardZone[0].AttackDamage == 4 && p1.BoardZone[0].Health == 4, "the played 4/4 body is still in play");
        Check(p1.GraveyardZone.Count(c => c.Card.Id == Yeti) == 1, "the recruited Yeti is in the graveyard");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card.Type == CardType.SPELL) && p1.HandZone.Count == 0,
            "the recruited minion left the deck and was not drawn: deck=" + p1.DeckZone.Count + " hand=" + p1.HandZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_089" }, p1Deck: new[] { "DMF_223" }, p1Class: CardClass.HUNTER);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_089", mana: 6);
        Check(q2.Hero.Health == 27, "Renowned Performer is summoned from the deck and attacks the enemy hero for 3: " + q2.Hero.Health);
        var board2 = string.Join(",", q1.BoardZone.Select(m => m.Card.Id));
        Check(q1.BoardZone.Count(m => m.Card.Id == "DMF_223t") == 2 && q1.BoardZone.Any(m => m.Card.Id == "DMF_089") && !q1.BoardZone.Any(m => m.Card.Id == "DMF_223"),
            "the recruited Performer dies and its Deathrattle summons two Assistants: board=" + board2);

        var game3 = NewGame(p1Hand: new[] { "DMF_089" }, p1Deck: new[] { Fireball, "CS2_089" }, p1Class: CardClass.HUNTER);
        var r1 = game3.Player1; var r2 = game3.Player2;
        PlayFromHand(game3, r1, "DMF_089", mana: 6);
        Check(r2.Hero.Health == 30 && r1.BoardZone.Count == 1 && r1.BoardZone[0].Card.Id == "DMF_089" && r1.DeckZone.Count == 2,
            "with no minion in the deck nothing is summoned and the enemy hero stays at 30: hero=" + r2.Hero.Health + " board=" + r1.BoardZone.Count);
    }

    private static void CurrentReprintSecretHistory()
    {
        var game = ConstructedPrintingsProof.Start();
        var player = game.Player1;
        var secret = PlayToHand(player, "CORE_EX1_287");
        PlayCard(game, player, secret);
        PlayCard(game, player, PlayToHand(player, "DMF_102"));
        var next = PlayToHand(player, "CORE_EX1_289");
        game.DeathProcessingAndAuraUpdate();
        Check(next.Cost == 3, "a generated Game Master remembers the earlier Secret this turn");

        EndTurn(game, player);
        PlayCard(game, player.Opponent, PlayToHand(player.Opponent, "CORE_EX1_312"));
        Check(secret.Zone.Type == Zone.GRAVEYARD, "the reprinted Secret triggered");
        EndTurn(game, player.Opponent);
        Check(next.Cost == 1, "the first Secret discount resets next turn");
        int before = player.DeckZone.Count;
        PlayCard(game, player, PlayToHand(player, "DMF_109"));
        Check(player.DeckZone.Count == before - 2, "a generated Sayge counts the earlier Secret trigger");
    }

    // ------------------------------------------------------------------ DMF_109

    private static void Sayge()
    {
        var game = NewGame(p1Hand: new[] { "DMF_109" }, p1Deck: Enumerable.Repeat(Yeti, 8).ToArray(), p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_109", mana: 6);
        Check(p1.BoardZone.Single().Card.Id == "DMF_109" && p1.BoardZone.Single().AttackDamage == 5 && p1.BoardZone.Single().Health == 5, "Sayge is a 5/5 body");
        Check(p1.HandZone.Count == 1 && p1.DeckZone.Count == 7, "with no friendly Secret triggered, Sayge draws 1 card: hand=" + p1.HandZone.Count + " deck=" + p1.DeckZone.Count);

        // One Rigged Faire Game triggers at turn 2 start: normal draw 1 + Secret draw 3 leave hand 5 / deck 6.
        var game2 = NewGame(p1Hand: new[] { "DMF_109", "DMF_107" }, p1Deck: Enumerable.Repeat(Yeti, 10).ToArray(), p1Class: CardClass.MAGE);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_107", mana: 3);
        EndTurn(game2, q1);
        EndTurn(game2, game2.Player2);
        Check(q1.SecretZone.Count == 0 && q1.HandZone.Count == 5 && q1.DeckZone.Count == 6,
            "fixture: one Secret revealed, normal draw + Secret draw 3 leave hand 5 / deck 6: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count + " secret=" + q1.SecretZone.Count);
        PlayFromHand(game2, q1, "DMF_109", mana: 6);
        Check(q1.HandZone.Count == 6 && q1.DeckZone.Count == 4, "with one friendly Secret triggered, Sayge draws 2 cards: hand=" + q1.HandZone.Count + " deck=" + q1.DeckZone.Count);

        // Two Rigged Faire Games trigger on consecutive turns: turn 2 start leaves hand 6 / deck 8, then the second
        // turn-3 start leaves hand 9 / deck 4. Sayge draws 3 (hand caps at 10, deck 4 -> 1).
        var game3 = NewGame(p1Hand: new[] { "DMF_109", "DMF_107", "DMF_107" }, p1Deck: Enumerable.Repeat(Yeti, 12).ToArray(), p1Class: CardClass.MAGE);
        var r1 = game3.Player1;
        PlayFromHand(game3, r1, "DMF_107", mana: 3);
        EndTurn(game3, r1);
        EndTurn(game3, game3.Player2);
        Check(r1.SecretZone.Count == 0 && r1.HandZone.Count == 6 && r1.DeckZone.Count == 8,
            "fixture: first Secret revealed, hand 6 / deck 8: hand=" + r1.HandZone.Count + " deck=" + r1.DeckZone.Count);
        PlayFromHand(game3, r1, "DMF_107", mana: 3);
        EndTurn(game3, r1);
        EndTurn(game3, game3.Player2);
        Check(r1.SecretZone.Count == 0 && r1.HandZone.Count == 9 && r1.DeckZone.Count == 4,
            "fixture: second Secret revealed, hand 9 / deck 4: hand=" + r1.HandZone.Count + " deck=" + r1.DeckZone.Count);
        PlayFromHand(game3, r1, "DMF_109", mana: 6);
        Check(r1.HandZone.Count == 10 && r1.DeckZone.Count == 1, "with two friendly Secrets triggered, Sayge draws 3 cards (one burned at the 10-card hand cap): hand=" + r1.HandZone.Count + " deck=" + r1.DeckZone.Count);

        // Three Rigged Faire Games trigger on turns 2, 3 and 4: before Sayge the hand is 10 and the deck 18 -> 6.
        // Sayge draws the capped 4 (three burned) leaving deck 2; drawing only 3 would leave deck 3.
        var game4 = NewGame(p1Hand: new[] { "DMF_109", "DMF_107", "DMF_107", "DMF_107" }, p1Deck: Enumerable.Repeat(Yeti, 18).ToArray(), p1Class: CardClass.MAGE);
        var s1 = game4.Player1;
        PlayFromHand(game4, s1, "DMF_107", mana: 3);
        EndTurn(game4, s1);
        EndTurn(game4, game4.Player2);
        Check(s1.HandZone.Count == 7 && s1.DeckZone.Count == 14, "fixture: first Secret revealed, hand 7 / deck 14: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);
        PlayFromHand(game4, s1, "DMF_107", mana: 3);
        EndTurn(game4, s1);
        EndTurn(game4, game4.Player2);
        Check(s1.HandZone.Count == 10 && s1.DeckZone.Count == 10, "fixture: second Secret revealed, hand 10 / deck 10: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);
        PlayFromHand(game4, s1, "DMF_107", mana: 3);
        EndTurn(game4, s1);
        EndTurn(game4, game4.Player2);
        Check(s1.SecretZone.Count == 0 && s1.DeckZone.Count == 6 && s1.HandZone.Count == 10,
            "fixture: third Secret revealed, hand capped at 10 / deck 6: hand=" + s1.HandZone.Count + " deck=" + s1.DeckZone.Count);
        PlayFromHand(game4, s1, "DMF_109", mana: 6);
        Check(s1.DeckZone.Count == 2 && s1.HandZone.Count == 10, "with three friendly Secrets triggered, Sayge draws the capped 4 cards: deck=" + s1.DeckZone.Count + " hand=" + s1.HandZone.Count);
    }

    // ------------------------------------------------------------------ DMF_513

    private static void ShadowClone()
    {
        var game = NewGame(p1Hand: new[] { "DMF_513" }, p2Board: new[] { Yeti }, p1Class: CardClass.ROGUE);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_513", mana: 2);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == "DMF_513", "Shadow Clone is armed in the SecretZone");
        Check(p1.BoardZone.Count == 0, "fixture: the Secret owner has no minions before the attack");
        var attacker = p2.BoardZone.Single(m => m.Card.Id == Yeti);
        EndTurn(game, p1);
        Check(game.Process(MinionAttackTask.Any(p2, attacker, p1.Hero)), "enemy Yeti attacks the Secret owner's hero");
        Check(p1.Hero.Health == 26, "the Yeti's attack still deals 4 damage to the hero: " + p1.Hero.Health);
        Check(p1.SecretZone.Count == 0, "Shadow Clone reveals after the attack: " + p1.SecretZone.Count);
        var copy = p1.BoardZone.SingleOrDefault();
        Check(copy != null && copy.Card.Id == Yeti && copy.AttackDamage == 4 && copy.Health == 5 && copy.HasStealth,
            "Shadow Clone summons a copy of the attacking Yeti with Stealth: " + (copy == null ? "none" : copy.Card.Id + " " + copy.AttackDamage + "/" + copy.Health + " stealth=" + copy.HasStealth));
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == Yeti && !p2.BoardZone[0].HasStealth, "the original attacking Yeti remains on the opponent's board without Stealth");

        var game2 = NewGame(p1Hand: new[] { "DMF_513" }, p1Board: new[] { Croc }, p2Board: new[] { Yeti }, p1Class: CardClass.ROGUE);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_513", mana: 2);
        EndTurn(game2, q1);
        var yeti2 = q2.BoardZone.Single(m => m.Card.Id == Yeti);
        var croc = q1.BoardZone.Single(m => m.Card.Id == Croc);
        Check(game2.Process(MinionAttackTask.Any(q2, yeti2, croc)), "enemy Yeti attacks the friendly Croc instead");
        Check(q1.SecretZone.Count == 1 && q1.SecretZone.Single().Card.Id == "DMF_513", "the Secret stays armed when the attack targeted a minion, not the hero");
        Check(q1.BoardZone.Count == 0 && q1.Hero.Health == 30, "no copy is summoned and the hero took no damage: board=" + q1.BoardZone.Count + " hero=" + q1.Hero.Health);
    }

    // ------------------------------------------------------------------ DMF_224

    private static void ExpendablePerformers()
    {
        var game = NewGame(p1Hand: new[] { "DMF_224" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        PlayFromHand(game, p1, "DMF_224", mana: 7);
        var firstWave = p1.BoardZone.ToArray();
        Check(firstWave.Length == 7 && firstWave.All(m => m.Card.Id == "BT_036t" && m.AttackDamage == 1 && m.Health == 1 && m.IsRush),
            "Expendable Performers summons seven 1/1 Illidari with Rush: " + string.Join(",", firstWave.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health + " rush=" + m.IsRush)));
        int[] firstIds = firstWave.Select(m => m.Id).ToArray();
        for (int i = 0; i < 6; i++) Kill(game, firstWave[i]);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Id == firstIds[6],
            "after six of seven Illidari die, the last one remains and no second wave has been summoned yet: board=" + p1.BoardZone.Count);
        Kill(game, firstWave[6]);
        var secondWave = p1.BoardZone.ToArray();
        Check(secondWave.Length == 7 && secondWave.All(m => m.Card.Id == "BT_036t" && m.AttackDamage == 1 && m.Health == 1 && m.IsRush) && secondWave.All(m => !firstIds.Contains(m.Id)),
            "when all seven Illidari die this turn, seven new 1/1 Rush Illidari are summoned: " + string.Join(",", secondWave.Select(m => m.Id)));
        foreach (var token in secondWave) Kill(game, token);
        Check(p1.BoardZone.Count == 0, "the second wave is not tracked: if it also dies this turn no third wave is summoned: board=" + p1.BoardZone.Count);

        var game2 = NewGame(p1Hand: new[] { "DMF_224" }, p1Board: new[] { Yeti, Croc }, p1Class: CardClass.DEMONHUNTER);
        var q1 = game2.Player1;
        PlayFromHand(game2, q1, "DMF_224", mana: 7);
        var partial = q1.BoardZone.Where(m => m.Card.Id == "BT_036t").ToArray();
        Check(partial.Length == 5 && q1.BoardZone.Count == 7, "with two minions already on the board only five Illidari are summoned: tokens=" + partial.Length + " board=" + q1.BoardZone.Count);
        foreach (var token in partial) Kill(game2, token);
        var secondPartial = q1.BoardZone.Where(m => m.Card.Id == "BT_036t").ToArray();
        Check(secondPartial.Length == 5 && q1.BoardZone.Count == 7 && q1.BoardZone.Any(m => m.Card.Id == Yeti) && q1.BoardZone.Any(m => m.Card.Id == Croc),
            "when all five summoned Illidari die this turn, five more fill the available slots: tokens=" + secondPartial.Length + " board=" + string.Join(",", q1.BoardZone.Select(m => m.Card.Id)));

        var game3 = NewGame(p1Hand: new[] { "DMF_224" }, p1Class: CardClass.DEMONHUNTER);
        var r1 = game3.Player1;
        PlayFromHand(game3, r1, "DMF_224", mana: 7);
        var late = r1.BoardZone.ToArray();
        EndTurn(game3, r1);
        Check(game3.CurrentPlayer == game3.Player2, "fixture: the turn has passed to the opponent");
        foreach (var token in late) Kill(game3, token);
        Check(r1.BoardZone.Count == 0, "Illidari that die on a later turn do not summon a second wave: board=" + r1.BoardZone.Count);
    }

    // ------------------------------------------------------------------ DMF_524

    private static void RingmastersBaton()
    {
        var game = NewGame(p1Hand: new[] { "DMF_524", "EX1_556", "EX1_556", "NEW1_023", "CS2_146", Yeti }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1; var p2 = game.Player2;
        PlayFromHand(game, p1, "DMF_524", mana: 2);
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "DMF_524" && p1.Hero.Weapon.AttackDamage == 1 && p1.Hero.Weapon.Durability == 3,
            "Ringmaster's Baton equips as a 1/3 weapon");
        var mechs = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "EX1_556").ToArray();
        var dragon = (Minion)p1.HandZone.First(m => m.Card.Id == "NEW1_023");
        var pirate = (Minion)p1.HandZone.First(m => m.Card.Id == "CS2_146");
        var yeti = (Minion)p1.HandZone.First(m => m.Card.Id == Yeti);
        Check(mechs.Length == 2 && mechs.All(m => m.AttackDamage == 2 && m.Health == 3) && dragon.AttackDamage == 3 && dragon.Health == 2 && pirate.AttackDamage == 2 && pirate.Health == 1 && yeti.AttackDamage == 4 && yeti.Health == 5,
            "fixture: hand holds two 2/3 Mechs, a 3/2 Dragon, a 2/1 Pirate and a 4/5 Yeti");
        Check(game.Process(HeroAttackTask.Any(p1, p2.Hero)), "hero attacks the enemy hero with the Baton");
        Check(p2.Hero.Health == 29, "the 1-Attack weapon deals 1 damage to the enemy hero: " + p2.Hero.Health);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5 && !(yeti.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") ?? false), "the neutral Yeti is not buffed: " + yeti.AttackDamage + "/" + yeti.Health);
        Check(dragon.AttackDamage == 4 && dragon.Health == 3 && dragon.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") == true,
            "the Dragon in hand gets +1/+1: " + dragon.AttackDamage + "/" + dragon.Health);
        Check(pirate.AttackDamage == 3 && pirate.Health == 2 && pirate.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") == true,
            "the Pirate in hand gets +1/+1: " + pirate.AttackDamage + "/" + pirate.Health);
        int buffedMechs = mechs.Count(m => m.AttackDamage == 3 && m.Health == 4 && m.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") == true);
        int untouchedMechs = mechs.Count(m => m.AttackDamage == 2 && m.Health == 3 && !(m.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") ?? false));
        Check(buffedMechs == 1 && untouchedMechs == 1, "exactly one random Mech in hand gets +1/+1 while the other stays 2/3: buffed=" + buffedMechs + " untouched=" + untouchedMechs);

        var game2 = NewGame(p1Hand: new[] { "DMF_524", Yeti }, p1Class: CardClass.WARRIOR);
        var q1 = game2.Player1; var q2 = game2.Player2;
        PlayFromHand(game2, q1, "DMF_524", mana: 2);
        Check(game2.Process(HeroAttackTask.Any(q1, q2.Hero)) && q2.Hero.Health == 29, "second game: hero attacks with the Baton");
        var yeti2 = (Minion)q1.HandZone.First(m => m.Card.Id == Yeti);
        Check(yeti2.AttackDamage == 4 && yeti2.Health == 5 && !(yeti2.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_524e") ?? false),
            "with only a neutral minion in hand, nothing is buffed: " + yeti2.AttackDamage + "/" + yeti2.Health);
    }

    // ------------------------------------------------------------------ DMF_087

    private static void TramplingRhino()
    {
        var game = NewGame(p1Board: new[] { "DMF_087" }, p2Board: new[] { Croc }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1; var p2 = game.Player2;
        var rhino = p1.BoardZone.Single(m => m.Card.Id == "DMF_087");
        var croc = p2.BoardZone.Single(m => m.Card.Id == Croc);
        Check(rhino.IsRush && rhino.AttackDamage == 5 && rhino.Health == 5, "Trampling Rhino is a 5/5 with Rush");
        Check(game.Process(MinionAttackTask.Any(p1, rhino, croc)), "Rhino attacks the Croc");
        Check(croc.IsDead && p2.BoardZone.Count == 0, "the 2/3 Croc dies");
        Check(p2.Hero.Health == 28, "2 excess damage (5 attack - 3 Health) hits the enemy hero: " + p2.Hero.Health);
        Check(rhino.Zone == p1.BoardZone && rhino.Damage == 2 && rhino.Health == 3, "the Rhino survives with 2 damage from the Croc: " + rhino.Damage);

        var game2 = NewGame(p1Board: new[] { "DMF_087" }, p2Board: new[] { Yeti }, p1Class: CardClass.HUNTER);
        var q1 = game2.Player1; var q2 = game2.Player2;
        var rhino2 = q1.BoardZone.Single(m => m.Card.Id == "DMF_087");
        var yeti = q2.BoardZone.Single(m => m.Card.Id == Yeti);
        Check(game2.Process(MinionAttackTask.Any(q1, rhino2, yeti)), "Rhino attacks the Yeti");
        Check(yeti.IsDead && q2.BoardZone.Count == 0, "the 4/5 Yeti dies");
        Check(q2.Hero.Health == 30, "with 0 excess damage the enemy hero stays at 30: " + q2.Hero.Health);
        Check(rhino2.Zone == q1.BoardZone && rhino2.Health == 1, "the Rhino survives the 4 counterattack at 1 Health: " + rhino2.Health);

        var game3 = NewGame(p1Board: new[] { "DMF_087" }, p2Board: new[] { Wisp }, p1Class: CardClass.HUNTER);
        var r1 = game3.Player1; var r2 = game3.Player2;
        var rhino3 = r1.BoardZone.Single(m => m.Card.Id == "DMF_087");
        var wisp = r2.BoardZone.Single(m => m.Card.Id == Wisp);
        Check(game3.Process(MinionAttackTask.Any(r1, rhino3, wisp)), "Rhino attacks the Wisp");
        Check(wisp.IsDead && r2.BoardZone.Count == 0 && r2.Hero.Health == 26, "the 1/1 Wisp dies and 4 excess damage hits the enemy hero: hero=" + r2.Hero.Health);
        Check(rhino3.Damage == 1 && rhino3.Health == 4, "the Wisp's 1 counterattack damage stays on the Rhino: " + rhino3.Damage);

        var game4 = NewGame(p1Board: new[] { "DMF_087" }, p1Class: CardClass.HUNTER);
        var s1 = game4.Player1; var s2 = game4.Player2;
        var rhino4 = s1.BoardZone.Single(m => m.Card.Id == "DMF_087");
        EndTurn(game4, s1);
        EndTurn(game4, s2);
        Check(game4.Process(MinionAttackTask.Any(s1, rhino4, s2.Hero)), "Rhino attacks the enemy hero on its next turn");
        Check(s2.Hero.Health == 25 && rhino4.Damage == 0, "attacking the hero deals exactly 5 damage: hero=" + s2.Hero.Health);

        var game5 = NewGame(p1Board: new[] { "DMF_087" }, p2Board: new[] { "DMF_073t" }, p1Class: CardClass.HUNTER);
        var t1 = game5.Player1; var t2 = game5.Player2;
        var rhino5 = t1.BoardZone.Single(m => m.Card.Id == "DMF_087");
        var shielded = t2.BoardZone.Single(m => m.Card.Id == "DMF_073t");
        Check(shielded.HasDivineShield && shielded.Health == 2, "fixture: defender is a 3/2 with Divine Shield");
        Check(game5.Process(MinionAttackTask.Any(t1, rhino5, shielded)), "Rhino attacks the shielded minion");
        Check(shielded.Zone == t2.BoardZone && shielded.Health == 2 && !shielded.HasDivineShield, "the Divine Shield absorbs the hit and the minion survives at 2 Health");
        Check(t2.Hero.Health == 30 && rhino5.Zone == t1.BoardZone && rhino5.Health == 2, "no excess damage reaches the enemy hero because no minion was killed: hero=" + t2.Hero.Health + " rhino=" + rhino5.Health);
    }
}
