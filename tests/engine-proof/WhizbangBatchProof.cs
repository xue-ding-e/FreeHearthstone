using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using HsSim;

// Whizbang's Workshop batch, official English names/text from the pinned 37.2 facts export:
//   TOY_000 Tar Slime, TOY_006 Scarab Keychain, TOY_350 Painted Canvasaur, TOY_352 Fetch!, TOY_353 Patchwork Pals,
//   TOY_354 R.C. Rampage (+TOY_354e), TOY_356 Toyrannosaurus, TOY_358 Remote Control (+TOY_358t), TOY_370 Triplewick
//   Trickster, TOY_380 Clay Matriarch (+TOY_380t/TOY_380t2), TOY_382 Careless Crafter (+TOY_382t), TOY_384 Purifying
//   Power (+TOY_384e), TOY_390 Clearance Promoter (+TOY_390e), TOY_500 Baking Soda Volcano, TOY_503 Shining Sentinel,
//   TOY_505 Toy Boat, TOY_513 Sand Art Elemental (+TOY_513t/TOY_513e), TOY_516 Bargain Bin Buccaneer, TOY_606 Testing
//   Dummy, TOY_641 Umpire's Grasp, TOY_642 Ball Hog, TOY_646 Messmaker, TOY_811 Tigress Plushy (+TOY_811t), TOY_814
//   Bucket of Soldiers (+8 Toy Soldier tokens), TOY_824 Darkthorn Quilter, TOY_881 Fancy Packaging (+TOY_881e), TOY_891
//   Workshop Janitor, TOY_908 Fireworker, TOY_914 Wretched Queen (+TOY_914t), MIS_300 Snuggle Teddy (+MIS_300t),
//   MIS_306 Rocket Hopper, MIS_712 Toyrantus (+MIS_712e).
internal static class WhizbangBatchProof
{
    private const string TarSlime = "TOY_000";
    private const string ScarabKeychain = "TOY_006";
    private const string PaintedCanvasaur = "TOY_350";
    private const string Fetch = "TOY_352";
    private const string PatchworkPals = "TOY_353";
    private const string RCRampage = "TOY_354";
    private const string Toyrannosaurus = "TOY_356";
    private const string RemoteControl = "TOY_358";
    private const string RCHound = "TOY_358t";
    private const string Triplewick = "TOY_370";
    private const string ClayMatriarch = "TOY_380";
    private const string ClayMatriarchMini = "TOY_380t";
    private const string ClayWhelp = "TOY_380t2";
    private const string CarelessCrafter = "TOY_382";
    private const string Bandage = "TOY_382t";
    private const string PurifyingPower = "TOY_384";
    private const string Purified = "TOY_384e";
    private const string ClearancePromoter = "TOY_390";
    private const string DiscountToy = "TOY_390e";
    private const string BakingSodaVolcano = "TOY_500";
    private const string ShiningSentinel = "TOY_503";
    private const string ToyBoat = "TOY_505";
    private const string SandArtElemental = "TOY_513";
    private const string SandArtMini = "TOY_513t";
    private const string SwirlingColors = "TOY_513e";
    private const string BargainBin = "TOY_516";
    private const string TestingDummy = "TOY_606";
    private const string UmpiresGrasp = "TOY_641";
    private const string BallHog = "TOY_642";
    private const string Messmaker = "TOY_646";
    private const string TigressPlushy = "TOY_811";
    private const string TigressMini = "TOY_811t";
    private const string BucketOfSoldiers = "TOY_814";
    private const string DarkthornQuilter = "TOY_824";
    private const string FancyPackaging = "TOY_881";
    private const string VacuumSealed = "TOY_881e";
    private const string WorkshopJanitor = "TOY_891";
    private const string Fireworker = "TOY_908";
    private const string BoomBot = "GVG_110t";
    private const string WretchedQueen = "TOY_914";
    private const string IgnobleKnight = "TOY_914t";
    private const string SnuggleTeddy = "MIS_300";
    private const string SnuggleTeddyGigantic = "MIS_300t";
    private const string RocketHopper = "MIS_306";
    private const string Toyrantus = "MIS_712";
    private const string DinoMojo = "MIS_712e";
    private const string NestingGolem = "TOY_893";
    private const string OrigamiFrog = "TOY_894";
    private const string FoldingPaper = "TOY_894e";
    private const string OrigamiCrane = "TOY_895";
    private const string CranePaper = "TOY_895e";
    private const string OrigamiDragon = "TOY_896";
    private const string FrogPaper = "TOY_896e";
    private const string FloppyHydra = "TOY_897";
    private const string ThreadsOfDespair = "TOY_826";
    private const string ThreadsOfTheDead = "TOY_826e";
    private const string AmateurPuppeteer = "TOY_828";
    private const string AmateurPuppeteerMini = "TOY_828t";
    private const string StringsAttached = "TOY_828e4";
    private const string SketchArtist = "TOY_916";
    private const string Infernal = "MIS_703";
    private const string MassProduction = "MIS_707";
    private const string GigglingToymaker = "TOY_670";
    private const string FlashSale = "TOY_716";
    private const string AmazingSavings = "TOY_716e";
    private const string AnnoyOTron = "CORE_GVG_085";
    private const string PaintersVirtue = "TOY_810";
    private const string Colorful = "TOY_810e";
    private const string SleetSkater = "TOY_375";
    private const string SleetSkaterMini = "TOY_375t";
    private const string SweetenedSnowflurry = "TOY_307";
    private const string SweetenedSnowflurryMini = "TOY_307t";
    private const string NostalgicInitiate = "TOY_340";
    private const string NostalgicInitiateMini = "TOY_340t1";
    private const string Intrepid = "TOY_340t";
    private const string GiftwrappedWhelp = "TOY_386";
    private const string DraconicGift = "TOY_386e";
    private const string OvergrownBeanstalk = "MIS_301";
    private const string OvergrownTreant = "MIS_301t";
    private const string Malfunction = "MIS_107";
    private const string MurlocGrowfin = "MIS_307";
    private const string MoldedTinyfin = "MIS_307t";
    private const string MurlocGrowfinGigantic = "MIS_307t1";
    private const string SandboxScoundrel = "TOY_521";
    private const string SandboxScoundrelMini = "TOY_521t1";
    private const string TabletopRoleplayer = "TOY_915";
    private const string TabletopRoleplayerMini = "TOY_915t";
    private const string InCharacter = "TOY_915e";
    private const string WishUponAStar = "TOY_877";
    private const string WishGranted = "TOY_877e1";
    private const string HiddenObjects = "TOY_037";
    private const string FoundIt = "TOY_037e";
    private const string IncredibleValue = "TOY_046";
    private const string FlameWreathed = "TOY_046e";
    private const string ThistleTeaSet = "TOY_514";
    private const string ToysnatchingGeist = "MIS_006";
    private const string ToysnatchingGeistGigantic = "MIS_006t";
    private const string StandardizedPack = "MIS_705";
    private const string WildernessPack = "MIS_104";
    private const string TwistedPack = "MIS_708";
    private const string ScaleReplica = "TOY_387";
    private const string PluckyPaintfin = "TOY_517";
    private const string CaricatureArtist = "TOY_391";
    private const string Caricature = "TOY_391e";
    private const string PlayhouseGiant = "TOY_530";
    private const string TableFlip = "TOY_883";
    private const string FlickeringLightbot = "MIS_918";
    private const string FlickeringLightbotGigantic = "MIS_918t";
    private const string GibberingReject = "MIS_911";
    private const string Explodineer = "MIS_308";
    private const string SafetyExpert = "MIS_711";
    private const string Bomb = "BOT_511t";
    private const string HelmOfHumiliation = "MIS_100";
    private const string Humiliated = "MIS_100e";
    private const string DiscountLichKing = "MIS_100e1";
    private const string RambunctiousStuffy = "TOY_821";
    private const string Endgame = "TOY_886";
    private const string WoodlandWonders = "TOY_804";
    private const string GroveBeetle = "TOY_804t";
    private const string Ensmallen = "TOY_805";
    private const string Ensmallened = "TOY_805e2";
    private const string ToyCaptainTarim = "TOY_813";
    private const string ToyCaptainTarimMini = "TOY_813t";
    private const string Toytanic = "TOY_813e3";
    private const string PopUpBook = "TOY_508";
    private const string HolyGlowsticks = "MIS_709";
    private const string HexFrog = "hexfrog";
    private const string Botface = "TOY_906";
    private const string ManufacturingErrorCard = "TOY_371";
    private const string UniqueDefect = "TOY_371e";
    private const string FrostLichCrossStitch = "TOY_377";
    private const string ChemicalSpill = "TOY_602";
    private const string OnceUponATime = "TOY_506";
    private const string FlyOffTheShelves = "TOY_714";
    private const string DubiousPurchase = "MIS_903";
    private const string BuyOneGetOneFreeze = "MIS_302";
    private const string ShamblingZombietank = "TOY_827";
    private const string Foamrender = "MIS_101";
    private const string BuildingBlockGolem = "MIS_314";
    private const string MagicalDollhouse = "TOY_850";
    private const string MagicalHarvest = "TOY_850e";
    private const string JungleGym = "TOY_359";
    private const string PuppetTheatre = "MIS_919";
    private const string Puppet = "MIS_919e";
    private const string RedCard = "TOY_644";
    private const string RedCarded = "Toy_644e1";
    private const string PuppetmasterDorian = "MIS_026";
    private const string CreepyPuppet = "MIS_026e";
    private const string CraftersAura = "TOY_808";
    private const string MysteryEgg = "TOY_351";
    private const string MysteryEggMini = "TOY_351t";
    private const string Hatched = "TOY_351e1";
    private const string KingPlush = "TOY_357";
    private const string FairyTaleForest = "TOY_507";
    private const string Enchanted = "TOY_507e";
    private const string SonyaWaterdancer = "TOY_515";
    private const string FancyFootwork = "TOY_515e3";
    private const string LabPatron = "TOY_651";
    private const string SkyMotherAviana = "TOY_806";
    private const string HarpysBlessing = "TOY_806e";
    private const string PipsiPainthoof = "TOY_812";
    private const string TrinketArtist = "TOY_882";
    private const string PartScrapper = "MIS_902";
    private const string CardGrader = "TOY_054";
    private const string WatercolorArtist = "TOY_376";
    private const string WashedOut = "TOY_376e";
    private const string Drying = "TOY_376e1";
    private const string ChalkArtist = "TOY_388";
    private const string CraneGame = "TOY_884";
    private const string SockPuppet = "MIS_710";
    private const string DelayedProduct = "MIS_305";
    private const string Delayed = "MIS_305e2";
    private const string RainbowSeamstress = "TOY_823";
    private const string CardboardGolem = "TOY_809";
    private const string CosplayContestant = "TOY_878";
    private const string CoolCostume = "TOY_878e";
    private const string SpotTheDifference = "TOY_374";
    private const string Magtheridon = "TOY_647";
    private const string SweepingUp = "TOY_647e2";
    private const string WorkingOvertime = "TOY_647e3";
    private const string RazaTheResealed = "TOY_383";
    private const string Resealed = "TOY_383e2";
    private const string BottomlessToyChest = "TOY_851";
    private const string WindowShopper = "TOY_652";
    private const string WindowShopperMini = "TOY_652t";
    private const string ChiaSeedling = "TOY_801";
    private const string ChiaMini = "TOY_801t";
    private const string CultivateCard = "TOY_801a";
    private const string SeedlingGrowthCard = "TOY_801b";
    private const string ChiaSpellPower = "TOY_801e";
    private const string CursedCampaign = "TOY_527";
    private const string FinalSession = "TOY_527e";
    private const string AwakenedEvil = "TOY_527e1";
    private const string WaveOfNostalgia = "MIS_701";
    private const string Colifero = "TOY_703";
    private const string BargainBinSecret = "MIS_105";
    private const string WindUpMusician = "TOY_509";
    private const string WindUpSapling = "TOY_802";
    private const string WindUpEnforcer = "TOY_880";
    private const string ShopManager = "TOY_531";
    private const string SparklingPhial = "TOY_800";
    private const string DrStitchensew = "TOY_830";
    private const string ForgottenAnimatronic = "TOY_820";
    private const string Owlonius = "TOY_807";
    private const string CrystalCove = "TOY_512";
    private const string CovetedCrystals = "TOY_512e";
    private const string TreasuresBelow = "TOY_512e1";
    private const string CorridorSleeper = "TOY_866";
    private const string CreepingCorridors = "TOY_866e";
    private const string JoymancerJepetto = "TOY_960";
    private const string YoggInTheBox = "TOY_372";
    private const string SingAlongBuddy = "TOY_528";
    private const string DarkmoonMagician = "MIS_303";
    private const string FunhouseMirror = "MIS_714";
    private const string WheelOfDeath = "TOY_529";
    private const string WheelOfDeathCounter = "TOY_529e1";
    private const string TimewinderZarimi = "TOY_385";
    private const string OpalSpellstone = "TOY_645";
    private const string OpalSpellstoneUpgraded = "TOY_645t";
    private const string OpalSpellstoneGreater = "TOY_645t1";
    private const string SpinelSpellstone = "TOY_825";
    private const string SpinelSpellstoneUpgraded = "TOY_825t";
    private const string SpinelSpellstoneGreater = "TOY_825t2";
    private const string LesserSoulbind = "TOY_825e";
    private const string Soulbind = "TOY_825e2";
    private const string GreaterSoulbind = "TOY_825e3";
    private const string RumbleEnthusiast = "TOY_943";
    private const string ShoplifterGoldbeard = "TOY_511";
    private const string FactoryAssemblybot = "TOY_601";
    private const string FactoryAssemblybotMini = "TOY_601t";
    private const string Copybot = "TOY_601t2";
    private const string Watercannon = "TOY_522";
    private const string Waterslider = "TOY_522t";
    private const string WreckEmAndDeckEm = "TOY_603";
    private const string WorkshopMishap = "TOY_640";
    private const string BlindBox = "TOY_643";
    private const string NostalgicGnome = "TOY_312";
    private const string NostalgicGnomeMini = "TOY_312t";
    private const string ReplicatorInator = "MIS_025";
    private const string ReplicatorMini = "MIS_025t";
    private const string ReplicatorGigantic = "MIS_025t1";
    private const string InventorBoom = "TOY_607";
    private const string ObserverOfMysteries = "TOY_520";
    private const string PonderingWisdom = "TOY_520e";
    private const string NostalgicClown = "TOY_341";
    private const string NostalgicClownMini = "TOY_341t";
    private const string JadeDisplay = "TOY_803";
    private const string JadeSales = "TOY_803e";
    private const string JadeProfits = "TOY_803e2";
    private const string SilkStitching = "TOY_822";
    private const string DarknessWithin = "TOY_822e";
    private const int Whizbang = 1897;

    private static readonly string[] CollectibleIds =
    {
        TarSlime, ScarabKeychain, PaintedCanvasaur, Fetch, PatchworkPals, RCRampage, Toyrannosaurus, RemoteControl,
        Triplewick, ClayMatriarch, CarelessCrafter, PurifyingPower, ClearancePromoter, BakingSodaVolcano, ShiningSentinel,
        ToyBoat, SandArtElemental, BargainBin, TestingDummy, UmpiresGrasp, BallHog, Messmaker, TigressPlushy,
        BucketOfSoldiers, DarkthornQuilter, FancyPackaging, WorkshopJanitor, Fireworker, WretchedQueen, SnuggleTeddy,
        RocketHopper, Toyrantus, NestingGolem, OrigamiFrog, OrigamiCrane, OrigamiDragon, FloppyHydra, ThreadsOfDespair,
        AmateurPuppeteer, SketchArtist, Infernal, MassProduction, GigglingToymaker, FlashSale, PaintersVirtue,
        SleetSkater, SweetenedSnowflurry, NostalgicInitiate, GiftwrappedWhelp, OvergrownBeanstalk, Malfunction,
        MurlocGrowfin, SandboxScoundrel, TabletopRoleplayer, WishUponAStar, HiddenObjects, IncredibleValue, ThistleTeaSet,
        ToysnatchingGeist, StandardizedPack, WildernessPack, TwistedPack, ScaleReplica, PluckyPaintfin, CaricatureArtist,
        PlayhouseGiant, TableFlip, FlickeringLightbot, GibberingReject, Explodineer, SafetyExpert, HelmOfHumiliation,
        RambunctiousStuffy, Endgame, WoodlandWonders, Ensmallen, ToyCaptainTarim, PopUpBook, HolyGlowsticks, Botface,
        ManufacturingErrorCard, FrostLichCrossStitch, ChemicalSpill, OnceUponATime, FlyOffTheShelves, DubiousPurchase,
        BuyOneGetOneFreeze, ShamblingZombietank, Foamrender, BuildingBlockGolem, MagicalDollhouse, JungleGym,
        PuppetTheatre, RedCard, PuppetmasterDorian, CraftersAura, MysteryEgg, KingPlush, FairyTaleForest,
        SonyaWaterdancer, LabPatron, SkyMotherAviana, PipsiPainthoof, TrinketArtist, PartScrapper, CardGrader,
        WatercolorArtist, ChalkArtist, CraneGame, SockPuppet, DelayedProduct, RainbowSeamstress, CardboardGolem,
        CosplayContestant, SpotTheDifference, Magtheridon, RazaTheResealed, BottomlessToyChest, WindowShopper,
        ChiaSeedling, CursedCampaign, WaveOfNostalgia, Colifero, BargainBinSecret, WindUpMusician, WindUpSapling,
        WindUpEnforcer, ShopManager, SparklingPhial, DrStitchensew, ForgottenAnimatronic, Owlonius, CrystalCove,
        CorridorSleeper, JoymancerJepetto, YoggInTheBox, SingAlongBuddy, DarkmoonMagician, FunhouseMirror, WheelOfDeath,
        TimewinderZarimi, OpalSpellstone, SpinelSpellstone, RumbleEnthusiast, ShoplifterGoldbeard, FactoryAssemblybot,
        Watercannon, WreckEmAndDeckEm, WorkshopMishap, BlindBox, NostalgicGnome, ReplicatorInator, InventorBoom,
        ObserverOfMysteries, NostalgicClown, JadeDisplay, SilkStitching
    };

    private static readonly string[] TokenIds =
    {
        "TOY_354e", RCHound, "TOY_382t", Purified, DiscountToy, TigressMini, "TOY_814t", "TOY_814t2", "TOY_814t3",
        "TOY_814t4", "TOY_814t5", "TOY_814t6", "TOY_814t7", "TOY_814t8", VacuumSealed, IgnobleKnight, SandArtMini,
        SwirlingColors, SnuggleTeddyGigantic, DinoMojo, ClayMatriarchMini, ClayWhelp, FoldingPaper, CranePaper,
        FrogPaper, ThreadsOfTheDead, AmateurPuppeteerMini, StringsAttached, AmazingSavings, Colorful, SleetSkaterMini,
        SweetenedSnowflurryMini, NostalgicInitiateMini, Intrepid, DraconicGift, OvergrownTreant, MoldedTinyfin,
        MurlocGrowfinGigantic, SandboxScoundrelMini, TabletopRoleplayerMini, InCharacter, WishGranted, FoundIt,
        FlameWreathed, ToysnatchingGeistGigantic, Caricature, FlickeringLightbotGigantic, Humiliated, DiscountLichKing,
        GroveBeetle, Ensmallened, ToyCaptainTarimMini, Toytanic, UniqueDefect, MagicalHarvest, Puppet, RedCarded,
        CreepyPuppet, MysteryEggMini, Hatched, Enchanted, FancyFootwork, HarpysBlessing, WashedOut, Drying, Delayed,
        CoolCostume, SweepingUp, WorkingOvertime, Resealed, WindowShopperMini, ChiaMini, CultivateCard,
        SeedlingGrowthCard, ChiaSpellPower, FinalSession, AwakenedEvil, CovetedCrystals, TreasuresBelow,
        CreepingCorridors, WheelOfDeathCounter, OpalSpellstoneUpgraded, OpalSpellstoneGreater, SpinelSpellstoneUpgraded,
        SpinelSpellstoneGreater, LesserSoulbind, Soulbind, GreaterSoulbind, FactoryAssemblybotMini, Copybot, Waterslider,
        NostalgicGnomeMini, ReplicatorMini, ReplicatorGigantic, PonderingWisdom, NostalgicClownMini, JadeSales,
        JadeProfits, DarknessWithin
    };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("whizbang-batch: " + message);
    }

    private static Game NewGame(string[] p1Hand = null, string[] p1Deck = null, string[] p2Hand = null,
        string[] p2Deck = null, string[] p1Board = null, string[] p2Board = null,
        CardClass p1Class = CardClass.MAGE, CardClass p2Class = CardClass.WARRIOR, int seed = 37,
        bool skipMulligan = true)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = skipMulligan,
            SkipCoin = true,
            History = true,
            Logging = false,
            EnableCorpses = true,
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

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
    }

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static void PlayCard(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10,
        bool giveMana = true)
    {
        if (giveMana) GiveMana(c, mana);
        var task = PlayOptions(c, card).FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(task != null && game.Process(task), "play accepted: " + card.Card.Id);
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    private static bool Pick(Game game, Controller c, int index)
    {
        Check(c.Choice != null && index >= 0 && index < c.Choice.Choices.Count, "choice with option " + index + " available");
        bool accepted = game.Process(ChooseTask.Pick(c, c.Choice.Choices[index]));
        Check(accepted, "choice pick accepted");
        return accepted;
    }

    // Suspendable registered recipes (DecisionBattlecryTask / StateTaskList.Suspendable) are answered through the
    // decision boundary, not ChooseTask.
    private static void Answer(Game game, int selected)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "one pending decision (got " + pending.Count + ")");
        Check(game.TryAnswer(new DecisionAnswer(pending[0].Id, pending[0].ControllerId, new[] { selected }), out string error),
            "decision answer accepted: " + error);
    }

    private static void Kill(Game game, IPlayable minion)
    {
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    private static void HeroAttack(Game game, Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null && game.Process(task), "hero attack accepted");
    }

    private static void DamageHero(Game game, Controller owner, int amount)
    {
        new DamageTask(amount, EntityType.HERO).Process(game, owner, owner.Hero, owner.Hero, new TaskStack());
    }

    private static int DamageTaken(Minion minion, int initialHealth) =>
        minion.IsDead || minion.ToBeDestroyed || minion.Zone != minion.Controller.BoardZone
            ? initialHealth
            : initialHealth - minion.Health;

    private static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

    [GroupProof("whizbang-batch")]
    internal static void Run()
    {
        RunCase(Registration, "registration and Wild admission");
        RunCase(TarSlimeAura, "TOY_000 opponent-turn Attack aura");
        RunCase(ShiningSentinelCopy, "TOY_503 Taunt/Elusive copy");
        RunCase(BargainBinCombo, "TOY_516 Rush and Combo copy");
        RunCase(ToyBoatDraw, "TOY_505 Pirate summon draw");
        RunCase(RCRampageHounds, "TOY_354 six Hounds and overflow buff");
        RunCase(RemoteControlWeapon, "TOY_358 attack trigger summons Hound");
        RunCase(ToyrannosaurusDeathrattle, "TOY_356 random enemy damage");
        RunCase(MessmakerDeathrattle, "TOY_646 all-enemy damage and Lifesteal");
        RunCase(TestingDummySplit, "TOY_606 random split among enemy minions");
        RunCase(BakingSodaVolcanoSplit, "TOY_500 split damage, Lifesteal, Spell Damage and Overload");
        RunCase(TriplewickHits, "TOY_370 three random enemy hits");
        RunCase(PaintedCanvasaurBonusEffects, "TOY_350 random Bonus Effects on other friendly Beasts");
        RunCase(BucketOfSoldiersTokens, "TOY_814 five random Bonus Effect Soldiers");
        RunCase(FireworkerBoomBots, "TOY_908 two Boom Bots and their explosions");
        RunCase(WretchedQueenKnights, "TOY_914 two 4/6 Taunt Knights");
        RunCase(CarelessCrafterBandages, "TOY_382 two zero-Cost Bandages and heal");
        RunCase(ClearancePromoterDiscounts, "TOY_390 two spells in hand discounted");
        RunCase(DarkthornQuilterEndTurn, "TOY_824 end-of-turn split damage");
        RunCase(UmpiresGraspDemon, "TOY_641 weapon Deathrattle draws and discounts a Demon");
        RunCase(BallHogLowestHealth, "TOY_642 lowest-Health enemy hits and Lifesteal");
        RunCase(ToyrannosaurusRushAndRocketHopper, "MIS_306 printed Rush and Overload (4)");
        RunCase(MiniaturizeTigress, "TOY_811 Miniaturize token and keywords");
        RunCase(GigantifySnuggleTeddy, "MIS_300 Gigantify token and keywords");
        RunCase(MiniaturizeClayMatriarch, "TOY_380 Miniaturize and Deathrattle Whelp");
        RunCase(MiniaturizeSandArt, "TOY_513 Miniaturize and hero Attack/Windfury");
        RunCase(FancyPackagingCard, "TOY_881 Divine Shield target restriction and +2/+3");
        RunCase(PurifyingPowerCard, "TOY_384 silence then +1/+2");
        RunCase(WorkshopJanitorCard, "TOY_891 location-gated draw 2");
        RunCase(ToyrantusTenMana, "MIS_712 ten-Mana-Crystal +7/+7");
        RunCase(ScarabKeychainDiscover, "TOY_006 Discover a 2-Cost card");
        RunCase(FetchDraw, "TOY_352 draw minion and Beast follow-up spell");
        RunCase(PatchworkPalsCompanions, "TOY_353 three Animal Companions at (1) less");
        RunCase(NestingGolemChain, "TOY_893 resummon with -1/-1 chain");
        RunCase(OrigamiFrogSwapAttack, "TOY_894 swap Attack with another minion");
        RunCase(OrigamiCraneSwapHealth, "TOY_895 swap Health with another minion");
        RunCase(OrigamiDragonSwapStats, "TOY_896 swap stats with another minion");
        RunCase(FloppyHydraDoubling, "TOY_897 doubled copy shuffled into deck");
        RunCase(ThreadsOfDespairDeathrattle, "TOY_826 all minions gain the 1-damage Deathrattle");
        RunCase(AmateurPuppeteerHandbuff, "TOY_828 Miniaturize, Taunt and Undead hand +2/+2");
        RunCase(SketchArtistShadowCopy, "TOY_916 draw Shadow spell and Temporary copy");
        RunCase(InfernalHeroHealth, "MIS_703 set hero remaining Health to 15");
        RunCase(MassProductionDrawDamageCoins, "MIS_707 draw 2, own-hero damage and two deck copies");
        RunCase(GigglingToymakerMechs, "TOY_670 two 1/2 Taunt Divine Shield Mechs");
        RunCase(FlashSaleMechAndBuff, "TOY_716 summon Annoy-o-Tron and +1/+2 to minions");
        RunCase(PaintersVirtueHandbuff, "TOY_810 Lifesteal weapon handbuff after attack");
        RunCase(SleetSkaterFreezeArmor, "TOY_375 Miniaturize, Freeze and Armor");
        RunCase(SweetenedSnowflurryFrost, "TOY_307 Miniaturize and Temporary Frost spells");
        RunCase(NostalgicInitiateFirstSpell, "TOY_340 Miniaturize and first-spell +2/+2");
        RunCase(GiftwrappedWhelpDragon, "TOY_386 held Dragon and self +1/+1");
        RunCase(OvergrownBeanstalkTreants, "MIS_301 Treant summon and per-Treant draw");
        RunCase(MalfunctionSplit, "MIS_107 split damage and no-minion bonus");
        RunCase(MurlocGrowfinTinyfins, "MIS_307 Gigantify and stats-equal Tinyfin");
        RunCase(SandboxScoundrelDiscount, "TOY_521 Miniaturize and next-card discount");
        RunCase(TabletopRoleplayerDemon, "TOY_915 friendly Demon +2 Attack and Immune");
        RunCase(WishUponAStarAllZones, "TOY_877 +2/+3 to hand, deck and board minions");
        RunCase(HiddenObjectsDiscover, "TOY_037 Discover a Secret and set its Cost to (1)");
        RunCase(IncredibleValueDiscover, "TOY_046 Discover a 4-Cost minion and set it to 7/7");
        RunCase(ThistleTeaSetDiscover, "TOY_514 Discover another class's spell and get a copy");
        RunCase(ToysnatchingGeistDiscover, "MIS_006 Gigantify and Undead Discover discount");
        RunCase(StandardizedPackCards, "MIS_705 five Temporary Taunt minions");
        RunCase(WildernessPackCards, "MIS_104 five Temporary Beasts");
        RunCase(TwistedPackCards, "MIS_708 five Temporary cards from other classes");
        RunCase(ScaleReplicaDragons, "TOY_387 lowest and highest Cost Dragon draws");
        RunCase(PluckyPaintfinRush, "TOY_517 Poisonous and Rush minion draw");
        RunCase(CaricatureArtistMustache, "TOY_391 draw a 5+ Cost minion and give it a mustache");
        RunCase(PlayhouseGiantCost, "TOY_530 discount per card drawn this game");
        RunCase(TableFlipCostAndAoe, "TOY_883 hand-size discount and enemy AoE");
        RunCase(FlickeringLightbotCost, "MIS_918 Gigantify and Holy-spell discount");
        RunCase(GibberingRejectAttacks, "MIS_911 hero attacks summon another copy");
        RunCase(ExplodineerBomb, "MIS_308 end-of-turn Bomb shuffle and 5 damage");
        RunCase(SafetyExpertBombs, "MIS_711 Rush and three Bombs on Deathrattle");
        RunCase(HelmOfHumiliationSwap, "MIS_100 -5/-5 target and random hand +5/+5");
        RunCase(RambunctiousStuffyReborn, "TOY_821 Frost spell grants Reborn");
        RunCase(EndgameDemon, "TOY_886 resurrect the last Demon that died");
        RunCase(WoodlandWondersBeetles, "TOY_804 Spell Damage discount and two 2/5 Taunt Beetles");
        RunCase(EnsmallenDeckDebuff, "TOY_805 deck minions -1 Attack and -1 Cost");
        RunCase(ToyCaptainTarimStats, "TOY_813 Miniaturize and set target stats to this minion's");
        RunCase(PopUpBookFrogs, "TOY_508 2 damage and two 0/1 Taunt Frogs");
        RunCase(HolyGlowsticksDiscount, "MIS_709 Lifesteal damage and Holy-spell discount");
        RunCase(BotfaceMinis, "TOY_906 taking damage yields two random Minis");
        RunCase(ManufacturingErrorDraw, "TOY_371 draw 3 and no-minion discount");
        RunCase(FrostLichCrossStitchSummon, "TOY_377 lethal damage summons a Freezing Water Elemental");
        RunCase(ChemicalSpillHighest, "TOY_602 summon highest-Cost hand minion and deal 5");
        RunCase(OnceUponATimeRaces, "TOY_506 random 3-Cost Beast/Dragon/Elemental/Murloc");
        RunCase(FlyOffTheShelvesDragons, "TOY_714 repeat AoE per held Dragon");
        RunCase(DubiousPurchaseCombo, "MIS_903 draw 3 and Combo destroy random enemy minion");
        RunCase(BuyOneGetOneFreezeCopy, "MIS_302 Freeze a minion and summon a Frozen copy");
        RunCase(ShamblingZombietankCorpses, "TOY_827 spend 5 Corpses to summon a copy");
        RunCase(FoamrenderDurability, "MIS_101 spend 3 Corpses on attack to gain Durability");
        RunCase(BuildingBlockGolemSummons, "MIS_314 Rush and three random 1-Cost minions");
        RunCase(MagicalDollhouseSpellPower, "TOY_850 Spell Damage +1 this turn only");
        RunCase(JungleGymRepeats, "TOY_359 repeated random enemy damage per Beast");
        RunCase(PuppetTheatreEnemyCopy, "MIS_919 enemy minion 1/1 copy costing (1)");
        RunCase(RedCardDormant, "TOY_644 Dormant for 2 turns then awakens");
        RunCase(PuppetmasterDorianCopy, "MIS_026 drawn minion 1/1 copy costing (1)");
        RunCase(CraftersAuraTicks, "TOY_808 three end-of-turn 6-Cost summons");
        RunCase(MysteryEggCopies, "TOY_351 Mini and Beast deck copy with -3 Cost");
        RunCase(KingPlushReturns, "TOY_357 Charge and return lower-Attack minions to decks");
        RunCase(FairyTaleForestDraws, "TOY_507 location draws a Battlecry minion with -1 Cost");
        RunCase(SonyaWaterdancerCopy, "TOY_515 1-Cost minion copy costing (0)");
        RunCase(LabPatronArmor, "TOY_651 Armor gain summons Patrons once per turn each");
        RunCase(SkyMotherAvianaShuffle, "TOY_806 ten Legendary minions shuffled costing (1)");
        RunCase(PipsiPainthoofSummons, "TOY_812 Deathrattle summons DS/Rush/Taunt minions from deck");
        RunCase(TrinketArtistDraws, "TOY_882 draws a Divine Shield minion and an Aura");
        RunCase(PartScrapperMechDiscount, "MIS_902 lose up to 5 Armor and discount the next Mech");
        RunCase(CardGraderDiscover, "TOY_054 spell-while-holding gated Discover from deck");
        RunCase(WatercolorArtistTicks, "TOY_376 draw Frost spell and reduce its Cost each turn");
        RunCase(ChalkArtistTransform, "TOY_388 transform drawn minion keeping stats and Cost");
        RunCase(CraneGameCopies, "TOY_884 summon copies of two Demons in deck");
        RunCase(SockPuppetSlitherspearAttack, "MIS_710 Attack improved by hero's Attack");
        RunCase(DelayedProductDormant, "MIS_305 Discover 8+ minion, summon and Dormant 2 turns");
        RunCase(RainbowSeamstressRunes, "TOY_823 Blood/Frost/Unholy deck runes grant keywords");
        RunCase(CardboardGolemAuras, "TOY_809 extend Aura durations in hand, deck and battlefield");
        RunCase(CosplayContestantTransform, "TOY_878 transform into a 3/4 copy of the opponent's minion");
        RunCase(SpotTheDifferenceDiscover, "TOY_374 Discover-summon 3-Cost minions, repeat with no deck minions");
        RunCase(MagtheridonDormant, "TOY_647 Dormant 2 turns with end-of-turn 3 AoE while asleep");
        RunCase(RazaTheResealedShuffle, "TOY_383 shuffle copies of five dead friendly minions costing (0)");
        RunCase(BottomlessToyChestCopy, "TOY_851 Discover from deck, copy with Spell Damage");
        RunCase(WindowShopperDemon, "TOY_652 Discover a Demon, set its stats and Cost");
        RunCase(ChiaSeedlingChooseOne, "TOY_801 Choose One Spell Damage +1 or draw a spell, plus Mini");
        RunCase(CursedCampaignDormant, "TOY_527 Deathrattle summons two Dormant copies for 2 turns");
        RunCase(WaveOfNostalgiaTransform, "MIS_701 transform all minions into Past Legendary minions");
        RunCase(ColiferoCopies, "TOY_703 transform other friendly minions into copies of the drawn minion");
        RunCase(BargainBinTriggers, "MIS_105 Secret draws the other two card types after opponent plays");
        RunCase(WindUpMusicianUpgrade, "TOY_509 Wind-Up Musician: Trade upgrades AoE damage");
        RunCase(WindUpSaplingRefresh, "TOY_802 Wind-Up Sapling: Trade upgrades Mana refresh");
        RunCase(WindUpEnforcerCopies, "TOY_880 Wind-Up Enforcer: Trade upgrades self copies");
        RunCase(ShopManagerFillsBoard, "TOY_531 Li'Na fills the board with minions of the spell's Cost");
        RunCase(SparklingPhialDiscount, "TOY_800 damage and next-card discount this turn");
        RunCase(DrStitchensewStitch, "TOY_830 Discover 5/3/1 minions, Deathrattle summons the 5-Cost");
        RunCase(ForgottenAnimatronicEndTurn, "TOY_820 end of turn destroys a minion with less Attack");
        RunCase(OwloniusDoubleBonus, "TOY_807 spells get double Spell Damage bonus");
        RunCase(CrystalCoveNextSummon, "TOY_512 next summoned minion becomes 4/4 this turn");
        RunCase(CorridorSleeperAwakens, "TOY_866 starts Dormant and awakens after 7 deaths");
        RunCase(JoymancerJepettoCopies, "TOY_960 copies of played 1-Attack or 1-Health minions");
        RunCase(YoggInTheBoxCasts, "TOY_372 cast 5 random spells, cost 5+ with no deck minions");
        RunCase(SingAlongBuddyHeroPower, "TOY_528 hero power triggers twice for one payment");
        RunCase(DarkmoonMagicianRandomCast, "MIS_303 after a spell cast a random spell costing (1) more");
        RunCase(FunhouseMirrorCopyAttack, "MIS_714 copy an enemy minion, it attacks the original");
        RunCase(WheelOfDeathCountdown, "TOY_529 destroy deck, destroy enemy hero after 5 turns");
        RunCase(TimewinderZarimiExtraTurn, "TOY_385 extra turn after 8 other Dragons, once per game");
        RunCase(OpalSpellstoneUpgrades, "TOY_645 hero attacks upgrade Opal Spellstone draw 1/2/3");
        RunCase(SpinelSpellstoneUpgrades, "TOY_825 Corpses upgrade Spinel Spellstone hand buff +1/+2/+3");
        RunCase(RumbleEnthusiastHandEdges, "TOY_943 left/right-most card play deals 1 to random enemy");
        RunCase(ShoplifterGoldbeardCopy, "TOY_511 summoned Pirate copy attacks a random enemy then dies");
        RunCase(FactoryAssemblybotTurnEnd, "TOY_601 end of turn 6/7 Copybot attacks; Mini token same");
        RunCase(WatercannonPirateAttack, "TOY_522 after hero attacks summon 1/1 Pirate that attacks");
        RunCase(WreckEmAndDeckEmCopy, "TOY_603 friendly Mech copy attacks random enemy then dies");
        RunCase(WorkshopMishapExcess, "TOY_640 excess damage hits both neighbors; Outcast Lifesteal");
        RunCase(BlindBoxOutcast, "TOY_643 random Demons, Outcast Discover twice instead");
        RunCase(NostalgicGnomeExactLethal, "TOY_312 exact lethal on your turn draws; overkill/nonlethal/enemy turn do not");
        RunCase(ReplicatorInatorCopies, "MIS_025 same-Attack minion copies; Mini/Gigantic tokens");
        RunCase(InventorBoomResurrect, "TOY_607 resurrect two different 5+ Cost friendly Mechs, they attack");
        RunCase(ObserverOfMysteriesSecrets, "TOY_520 cast 2 random Secrets, destroy them at your next turn start");
        RunCase(NostalgicClownConditionalDamage, "TOY_341 higher-Cost card while holding -> Battlecry deals 4; Mini too");
        RunCase(JadeDisplayDeathrattle, "TOY_803 +1/+1 stacking and 2 buffed copies shuffled into deck");
        RunCase(SilkStitchingDiscoverCast, "TOY_822 Discover a <=4 spell; chosen minion casts it when it dies");
        Console.WriteLine("PASS whizbang-batch: " + (CollectibleIds.Length + TokenIds.Length) +
            " Whizbang's Workshop scripts/tokens registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("whizbang-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        foreach (string id in CollectibleIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools, id + " registered with a script");
            Check(WildCatalog.IsPrinting(card) && WildCatalog.IsConstructed(id), id + " is a Wild printing and constructed-admitted");
            Check((int)card.Set == Whizbang && card.Collectible, id + " is a collectible Whizbang's Workshop printing");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " registered as effect module by DBF");
        }
        foreach (string id in TokenIds)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools, id + " token/enchantment registered");
            Check(!card.Collectible, id + " is a non-collectible token/enchantment");
            Check(EffectModules.ByDbfId.GetValueOrDefault(card.AssetId) == id, id + " token registered as effect module by DBF");
        }
        Check(Cards.FromId("TOY_354e").Name == "CHARGE!" && Cards.FromId("TOY_382t").Name == "Bandage" &&
            Cards.FromId("TOY_382t").Cost == 0 && Cards.FromId("TOY_390e").Name == "Discount Toy" &&
            Cards.FromId("TOY_881e").Name == "Vacuum Sealed" && Cards.FromId("TOY_914t").Name == "Ignoble Knight" &&
            Cards.FromId("TOY_380t2").Name == "Clay Whelp" && Cards.FromId("MIS_712e").Name == "Dino Mojo" &&
            Cards.FromId("TOY_811t").AssetId == 103637 && Cards.FromId("TOY_513t").AssetId == 103380 &&
            Cards.FromId("TOY_814t5").AssetId == 105468 && Cards.FromId("TOY_814t8").AssetId == 105471,
            "pinned official token identities");
    }

    // ------------------------------------------------------------------ TOY_000

    private static void TarSlimeAura()
    {
        var game = NewGame(p1Board: new[] { TarSlime }, p1Deck: Repeat("CS2_182", 20));
        var slime = game.Player1.BoardZone.Single(m => m.Card.Id == TarSlime);
        Check(slime.Card[GameTag.TAUNT] == 1 && slime.HasTaunt, "Tar Slime has printed Taunt");
        Check(slime.AttackDamage == 0 && slime.Health == 3, "own turn: 0/3");
        EndTurn(game, game.Player1);
        Check(game.CurrentPlayer == game.Player2, "opponent turn started");
        Check(slime.AttackDamage == 2 && slime.Health == 3, "opponent turn: +2 Attack -> 2/3");
        EndTurn(game, game.Player2);
        Check(game.CurrentPlayer == game.Player1, "own turn started again");
        Check(slime.AttackDamage == 0 && slime.Health == 3, "back to 0/3 on own turn");
    }

    // ------------------------------------------------------------------ TOY_503

    private static void ShiningSentinelCopy()
    {
        var game = NewGame(p1Hand: new[] { ShiningSentinel }, p1Class: CardClass.SHAMAN);
        var hand = InHand(game.Player1, ShiningSentinel);
        PlayCard(game, game.Player1, hand);
        var sentinels = game.Player1.BoardZone.Where(m => m.Card.Id == ShiningSentinel).ToArray();
        Check(sentinels.Length == 2, "Battlecry summoned a copy of this");
        foreach (var m in sentinels)
        {
            Check(m.AttackDamage == 3 && m.Health == 7, "each Shining Sentinel is 3/7");
            Check(m.HasTaunt && m.CantBeTargetedBySpells && m.CantBeTargetedByHeroPowers, "each copy has Taunt and Elusive");
        }
    }

    // ------------------------------------------------------------------ TOY_516

    private static void BargainBinCombo()
    {
        var game = NewGame(p1Hand: new[] { BargainBin, BargainBin }, p1Class: CardClass.ROGUE);
        var first = InHand(game.Player1, BargainBin);
        PlayCard(game, game.Player1, first, mana: 3);
        Check(game.Player1.BoardZone.Count(m => m.Card.Id == BargainBin) == 1, "first play without Combo is a single body");
        var second = InHand(game.Player1, BargainBin);
        PlayCard(game, game.Player1, second, mana: 9);
        var bodies = game.Player1.BoardZone.Where(m => m.Card.Id == BargainBin).ToArray();
        Check(bodies.Length == 3, "Combo play summoned a copy of this");
        Check(bodies.All(m => m.IsRush), "Bargain Bin Buccaneer has printed Rush");
    }

    // ------------------------------------------------------------------ TOY_505

    private static void ToyBoatDraw()
    {
        // Toy Boat has no Pirate race in the pinned facts; Southsea Deckhand (CS2_146) is the Pirate.
        // Four Yetis are drawn by the opening hand / turn draw; the remaining deck is all Fireballs.
        string[] deck = Repeat("CS2_182", 4).Concat(Repeat("CS2_029", 8)).ToArray();
        var game = NewGame(p1Hand: new[] { ToyBoat, "CS2_146" }, p1Deck: deck, p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        Check(p1.BoardZone.Count == 0 && p1.HandZone.Count(c => c.Card.Id == ToyBoat) == 1 &&
              p1.HandZone.Count(c => c.Card.Id == "CS2_146") == 1 &&
              !p1.HandZone.Any(c => c.Card.Id == "CS2_029") && p1.DeckZone.Count == 8,
            "setup: Toy Boat and Southsea Deckhand in hand, only Yetis drawn, eight Fireballs left in deck");
        PlayCard(game, p1, InHand(p1, ToyBoat), mana: 2);
        Check(p1.BoardZone.Count == 1 && p1.HandZone.Count(c => c.Card.Id == "CS2_146") == 1 &&
              !p1.HandZone.Any(c => c.Card.Id == "CS2_029") && p1.DeckZone.Count == 8,
            "Toy Boat does not trigger on its own summon");
        PlayCard(game, p1, InHand(p1, "CS2_146"), mana: 1);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Any(m => m.Card.Id == "CS2_146"), "Southsea Deckhand summoned");
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_029") == 1 && p1.DeckZone.Count == 7,
            "Toy Boat drew a card after a friendly Pirate was summoned");

        var other = NewGame(p1Hand: new[] { ToyBoat, "CS2_146" }, p1Deck: deck, p1Class: CardClass.ROGUE);
        var q = other.Player1;
        int deckBefore = q.DeckZone.Count;
        PlayCard(other, q, InHand(q, ToyBoat), mana: 2);
        PlayCard(other, q, q.HandZone.First(c => c.Card.Id == "CS2_182"), mana: 4);
        Check(q.DeckZone.Count == deckBefore && !q.HandZone.Any(c => c.Card.Id == "CS2_029"),
            "summoning a non-Pirate did not draw");
    }

    // ------------------------------------------------------------------ TOY_354

    private static void RCRampageHounds()
    {
        var game = NewGame(p1Hand: new[] { RCRampage }, p1Board: Repeat("CS2_182", 5), p1Class: CardClass.HUNTER);
        PlayCard(game, game.Player1, InHand(game.Player1, RCRampage), mana: 4);
        Check(game.Player1.BoardZone.Count == 7, "board filled to seven minions");
        var hounds = game.Player1.BoardZone.Where(m => m.Card.Id == RCHound).ToArray();
        Check(hounds.Length == 2, "two of the six Hounds fit");
        Check(hounds.All(m => m.AttackDamage == 5 && m.Health == 5),
            "each Hound that fit got +4/+4 from the four that could not");
        Check(game.Player1.BoardZone.Count(m => m.Card.Id == "CS2_182") == 5, "existing minions untouched");

        var empty = NewGame(p1Hand: new[] { RCRampage }, p1Class: CardClass.HUNTER);
        PlayCard(empty, empty.Player1, InHand(empty.Player1, RCRampage), mana: 4);
        var all = empty.Player1.BoardZone.Where(m => m.Card.Id == RCHound).ToArray();
        Check(all.Length == 6 && all.All(m => m.AttackDamage == 1 && m.Health == 1),
            "empty board receives six 1/1 Hounds");
    }

    // ------------------------------------------------------------------ TOY_358

    private static void RemoteControlWeapon()
    {
        var game = NewGame(p1Hand: new[] { RemoteControl }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, RemoteControl), mana: 2);
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == RemoteControl && weapon.AttackDamage == 1 && weapon.Durability == 3,
            "Remote Control equipped as a 1/3 weapon");
        HeroAttack(game, p1, p1.Opponent.Hero);
        Check(p1.Opponent.Hero.Health == 29, "hero dealt 1 damage");
        var hounds = p1.BoardZone.Where(m => m.Card.Id == RCHound).ToArray();
        Check(hounds.Length == 1 && hounds[0].AttackDamage == 1 && hounds[0].Health == 1,
            "after hero attack a 1/1 R.C. Hound was summoned");
        Check(weapon.Durability == 2, "weapon spent one durability");
    }

    // ------------------------------------------------------------------ TOY_356

    private static void ToyrannosaurusDeathrattle()
    {
        var game = NewGame(p1Board: new[] { Toyrannosaurus }, p1Class: CardClass.HUNTER, seed: 41);
        var toy = game.Player1.BoardZone.Single(m => m.Card.Id == Toyrannosaurus);
        Check(toy.IsRush && toy.AttackDamage == 7 && toy.Health == 7, "Toyrannosaurus is a 7/7 with Rush");
        Kill(game, toy);
        Check(game.Player2.Hero.Health == 23, "with no enemy minions the 7 damage hits the enemy hero");

        var fog = NewGame(p1Board: new[] { Toyrannosaurus }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.HUNTER, seed: 43);
        var toy2 = fog.Player1.BoardZone.Single(m => m.Card.Id == Toyrannosaurus);
        Kill(fog, toy2);
        int heroLost = 30 - fog.Player2.Hero.Health;
        var yeti = fog.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_182");
        bool yetiDied = yeti == null || yeti.IsDead;
        Check(heroLost == 7 && !yetiDied || heroLost == 0 && yetiDied, "7 damage went to exactly one random enemy");
        Check(fog.Player1.Hero.Health == 30, "own hero untouched");
    }

    // ------------------------------------------------------------------ TOY_646

    private static void MessmakerDeathrattle()
    {
        var game = NewGame(p1Board: new[] { Messmaker }, p2Board: new[] { "CS2_182", "CS2_120" }, p2Hand: new[] { "CS2_182" },
            p2Deck: Repeat("CS2_182", 20));
        var mess = game.Player1.BoardZone.Single(m => m.Card.Id == Messmaker);
        Check(mess.HasTaunt && mess.HasLifeSteal, "Messmaker has Taunt and Lifesteal");
        DamageHero(game, game.Player1, 10);
        Check(game.Player1.Hero.Health == 20, "own hero at 20 before the Deathrattle");
        int p1HandBefore = game.Player1.HandZone.Count;
        int p2HandBefore = game.Player2.HandZone.Count;
        int p2DeckBefore = game.Player2.DeckZone.Count;
        Kill(game, mess);
        Check(game.Player2.Hero.Health == 29, "Deathrattle dealt 1 to the enemy hero");
        Check(game.Player2.BoardZone.Count == 2 && game.Player2.BoardZone.All(m => m.Health == (m.Card.Id == "CS2_182" ? 4 : 2)),
            "Deathrattle dealt 1 to every enemy minion");
        Check(game.Player2.HandZone.Count == p2HandBefore && game.Player1.HandZone.Count == p1HandBefore &&
              game.Player2.DeckZone.Count == p2DeckBefore, "no other zones changed");
        Check(game.Player1.Hero.Health == 23, "Lifesteal healed own hero for the 3 damage dealt");
    }

    // ------------------------------------------------------------------ TOY_606

    private static void TestingDummySplit()
    {
        var game = NewGame(p1Board: new[] { TestingDummy }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.WARRIOR, seed: 47);
        var dummy = game.Player1.BoardZone.Single(m => m.Card.Id == TestingDummy);
        Check(dummy.HasTaunt && dummy.AttackDamage == 4 && dummy.Health == 8, "Testing Dummy is a 4/8 with Taunt");
        var yetis = game.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(yetis.Length == 2, "two 4/5 enemy minions before the Deathrattle");
        Kill(game, dummy);
        int dealt = yetis.Sum(m => DamageTaken(m, 5));
        Check(dealt == 8, "all 8 damage was split among the enemy minions (dealt " + dealt + ")");
        Check(game.Player2.Hero.Health == 30 && game.Player1.Hero.Health == 30, "no hero took damage");
        int survivors = game.Player2.BoardZone.Count(m => m.Card.Id == "CS2_182");
        Check(yetis.Count(m => m.Zone == game.Player2.BoardZone) == survivors, "dead Yetis left the board normally");

        var single = NewGame(p1Board: new[] { TestingDummy }, p2Board: new[] { "CS2_118" }, p1Class: CardClass.WARRIOR);
        Kill(single, single.Player1.BoardZone.Single(m => m.Card.Id == TestingDummy));
        Check(single.Player2.BoardZone.Count == 0 && single.Player2.Hero.Health == 30,
            "a 1-Health enemy minion is killed and its hero takes nothing");
    }

    // ------------------------------------------------------------------ TOY_500

    private static void BakingSodaVolcanoSplit()
    {
        // Four 4/5 minions: enough Health that the 10 (or 11 with Spell Damage) damage is fully absorbed.
        var game = NewGame(p1Hand: new[] { BakingSodaVolcano }, p1Board: Repeat("CS2_182", 2), p2Board: Repeat("CS2_182", 2),
            p1Class: CardClass.SHAMAN, seed: 53);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var allMinions = p1.BoardZone.Concat(p2.BoardZone).ToArray();
        Check(allMinions.Length == 4 && allMinions.All(m => m.Card.Id == "CS2_182"), "four 4/5 minions before the spell");
        DamageHero(game, p1, 20);
        Check(p1.Hero.Health == 10, "own hero at 10 before the spell");
        PlayCard(game, p1, InHand(p1, BakingSodaVolcano), mana: 4);
        int dealt = allMinions.Sum(m => DamageTaken(m, 5));
        Check(dealt == 10, "10 damage split among all minions (dealt " + dealt + ")");
        Check(p2.Hero.Health == 30, "enemy hero took no damage");
        Check(p1.Hero.Health == 20, "Lifesteal healed own hero for the 10 damage dealt");
        Check(p1.OverloadOwed == 1 && p1.OverloadThisGame == 1, "Overload (1) recorded");

        var spell = NewGame(p1Hand: new[] { BakingSodaVolcano }, p1Board: new[] { "CS2_142", "CS2_182", "CS2_182" },
            p2Board: Repeat("CS2_182", 2), p1Class: CardClass.SHAMAN, seed: 59);
        var q1 = spell.Player1;
        var q2 = spell.Player2;
        var spellMinions = q1.BoardZone.Concat(q2.BoardZone).ToArray();
        Check(q1.BoardZone.Single(m => m.Card.Id == "CS2_142").SpellPower == 1, "Kobold Geomancer has Spell Damage +1");
        DamageHero(spell, q1, 20);
        PlayCard(spell, q1, InHand(q1, BakingSodaVolcano), mana: 4);
        int total = spellMinions.Sum(m => m.Card.Id == "CS2_182" ? DamageTaken(m, 5)
            : m.Card.Id == "CS2_142" ? DamageTaken(m, 2) : 0);
        Check(total == 11, "Spell Damage +1 turns the split into 11 damage (dealt " + total + ")");
        Check(q1.Hero.Health == 21, "Lifesteal healed for the 11 damage dealt");
    }

    // ------------------------------------------------------------------ TOY_370

    private static void TriplewickHits()
    {
        var game = NewGame(p1Hand: new[] { Triplewick }, p1Class: CardClass.MAGE, seed: 61);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, Triplewick), mana: 4);
        Check(game.Player2.Hero.Health == 24, "empty enemy board: three hits of 2 to the enemy hero");
        Check(p1.BoardZone.Single(m => m.Card.Id == Triplewick).AttackDamage == 2, "Triplewick is a 2/3");

        var board = NewGame(p1Hand: new[] { Triplewick }, p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.MAGE, seed: 67);
        var q = board.Player1;
        var enemyYetis = board.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(enemyYetis.Length == 2, "two enemy minions before Triplewick");
        PlayCard(board, q, InHand(q, Triplewick), mana: 4);
        int heroLost = 30 - board.Player2.Hero.Health;
        int minionLost = enemyYetis.Sum(m => DamageTaken(m, 5));
        Check(heroLost + minionLost == 6, "6 damage distributed between hero and minion (dealt " + (heroLost + minionLost) + ")");
        Check(board.Player1.Hero.Health == 30 && board.Player1.BoardZone.Count == 1, "own side untouched");
    }

    // ------------------------------------------------------------------ TOY_350

    private static void PaintedCanvasaurBonusEffects()
    {
        var game = NewGame(p1Hand: new[] { PaintedCanvasaur },
            p1Board: new[] { "CS2_120", "CS2_182", "CS2_120" }, p1Class: CardClass.HUNTER, seed: 71);
        var p1 = game.Player1;
        var beasts = p1.BoardZone.Where(m => m.Card.Id == "CS2_120").ToArray();
        PlayCard(game, p1, InHand(p1, PaintedCanvasaur), mana: 2);
        var canvasaur = p1.BoardZone.Single(m => m.Card.Id == PaintedCanvasaur);
        Check(!BonusEffects.HasState(canvasaur), "Painted Canvasaur does not buff itself");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(!BonusEffects.HasState(yeti), "non-Beast is not buffed");
        Check(beasts.Length == 2, "two pre-existing friendly Beasts");
        foreach (var beast in beasts)
        {
            Check(BonusEffects.HasState(beast), "each other friendly Beast received a Bonus Effect");
            int active = BonusEffects.Pool.Count(k => BonusEffects.Active(beast, k));
            Check(active == 1, "exactly one random Bonus Effect keyword became active (active " + active + ")");
        }
    }

    // ------------------------------------------------------------------ TOY_814

    private static void BucketOfSoldiersTokens()
    {
        var game = NewGame(p1Board: new[] { BucketOfSoldiers }, seed: 73);
        var bucket = game.Player1.BoardZone.Single(m => m.Card.Id == BucketOfSoldiers);
        Check(bucket.AttackDamage == 0 && bucket.Health == 2, "Bucket of Soldiers is a 0/2");
        Kill(game, bucket);
        var soldiers = game.Player1.BoardZone.ToArray();
        Check(soldiers.Length == 5, "Deathrattle summoned five 1/1 Toy Soldiers");
        var allowed = new[] { "TOY_814t", "TOY_814t2", "TOY_814t3", "TOY_814t4", "TOY_814t5", "TOY_814t6", "TOY_814t7", "TOY_814t8" };
        foreach (var soldier in soldiers)
        {
            Check(soldier.Card.Name == "Toy Soldier" && soldier.AttackDamage == 1 && soldier.Health == 1,
                "summoned body is a 1/1 Toy Soldier");
            Check(allowed.Contains(soldier.Card.Id), "Toy Soldier token carries a printed Bonus Effect");
            int keywords = (soldier.HasDivineShield ? 1 : 0) + (soldier.HasTaunt ? 1 : 0) + (soldier.IsRush ? 1 : 0)
                + (soldier.HasWindfury ? 1 : 0) + (soldier.CantBeTargetedBySpells ? 1 : 0) + (soldier.Poisonous ? 1 : 0)
                + (soldier.HasLifeSteal ? 1 : 0) + (soldier[GameTag.REBORN] == 1 ? 1 : 0);
            Check(keywords == 1, "each Soldier has exactly one Bonus Effect keyword (found " + keywords + ")");
        }
        Check(soldiers.Select(s => s.Card.Id).Distinct().Count() >= 1, "random tokens chosen");
    }

    // ------------------------------------------------------------------ TOY_908

    private static void FireworkerBoomBots()
    {
        var game = NewGame(p1Board: new[] { Fireworker }, p1Class: CardClass.WARRIOR, seed: 79);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Kill(game, p1.BoardZone.Single(m => m.Card.Id == Fireworker));
        var bots = p1.BoardZone.Where(m => m.Card.Id == BoomBot).ToArray();
        Check(bots.Length == 2, "Fireworker summoned two Boom Bots");
        Check(bots.All(b => b.Card.Name == "Boom Bot" && b.AttackDamage == 1 && b.Health == 1), "Boom Bots are 1/1");
        foreach (var bot in bots.ToArray()) Kill(game, bot);
        int blast = 30 - p2.Hero.Health;
        Check(blast >= 2 && blast <= 8, "two Boom Bot explosions dealt 1-4 each to the enemy hero (dealt " + blast + ")");
        Check(p1.BoardZone.Count == 0, "Boom Bots are gone after exploding");
    }

    // ------------------------------------------------------------------ TOY_914

    private static void WretchedQueenKnights()
    {
        var game = NewGame(p1Board: new[] { WretchedQueen }, p1Class: CardClass.WARLOCK);
        var queen = game.Player1.BoardZone.Single(m => m.Card.Id == WretchedQueen);
        Check(queen.HasTaunt && queen.AttackDamage == 4 && queen.Health == 4, "Wretched Queen is a 4/4 with Taunt");
        Kill(game, queen);
        var knights = game.Player1.BoardZone.Where(m => m.Card.Id == IgnobleKnight).ToArray();
        Check(knights.Length == 2, "Deathrattle summoned two Ignoble Knights");
        Check(knights.All(k => k.Card.Name == "Ignoble Knight" && k.AttackDamage == 4 && k.Health == 6 && k.HasTaunt),
            "each Ignoble Knight is a 4/6 with Taunt");
    }

    // ------------------------------------------------------------------ TOY_382 / TOY_382t

    private static void CarelessCrafterBandages()
    {
        var game = NewGame(p1Board: new[] { CarelessCrafter }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        Kill(game, p1.BoardZone.Single(m => m.Card.Id == CarelessCrafter));
        var bandages = p1.HandZone.Where(c => c.Card.Id == Bandage).ToArray();
        Check(bandages.Length == 2, "Deathrattle added two Bandages to hand");
        Check(bandages.All(b => b.Cost == 0 && b.Card.Name == "Bandage"), "Bandages cost (0)");
        DamageHero(game, p1, 10);
        Check(p1.Hero.Health == 20, "own hero at 20 before healing");
        PlayCard(game, p1, bandages[0], p1.Hero, mana: 0);
        Check(p1.Hero.Health == 23, "Bandage restored 3 Health");
        Check(p1.HandZone.Count(c => c.Card.Id == Bandage) == 1, "one Bandage remains in hand");
    }

    // ------------------------------------------------------------------ TOY_390

    private static void ClearancePromoterDiscounts()
    {
        var game = NewGame(p1Hand: new[] { "CS2_029", "CS2_029", "CS2_029", "CS2_182" },
            p1Board: new[] { ClearancePromoter }, p1Class: CardClass.MAGE, seed: 83);
        var p1 = game.Player1;
        Kill(game, p1.BoardZone.Single(m => m.Card.Id == ClearancePromoter));
        var spells = p1.HandZone.Where(c => c.Card.Id == "CS2_029").ToArray();
        Check(spells.Length == 3, "three Fireballs in hand");
        Check(spells.Count(s => s.Cost == 3) == 2 && spells.Count(s => s.Cost == 4) == 1,
            "exactly two random spells were reduced by (1)");
        Check(p1.HandZone.Where(c => c.Card.Id == "CS2_182").All(c => c.Cost == 4), "non-spell hand cards untouched");
        Check(p1.HandZone.Count == 8, "hand size unchanged by the Deathrattle");

        var few = NewGame(p1Hand: new[] { "CS2_029" }, p1Board: new[] { ClearancePromoter }, p1Class: CardClass.MAGE);
        Kill(few, few.Player1.BoardZone.Single(m => m.Card.Id == ClearancePromoter));
        Check(few.Player1.HandZone.Single(c => c.Card.Id == "CS2_029").Cost == 3,
            "with a single spell that spell gets the (1) discount");

        var none = NewGame(p1Hand: new[] { "CS2_182" }, p1Board: new[] { ClearancePromoter }, p1Class: CardClass.MAGE);
        Kill(none, none.Player1.BoardZone.Single(m => m.Card.Id == ClearancePromoter));
        Check(none.Player1.HandZone.All(c => c.Cost == 4), "no spells in hand: nothing happens");
    }

    // ------------------------------------------------------------------ TOY_824

    private static void DarkthornQuilterEndTurn()
    {
        var game = NewGame(p1Board: new[] { DarkthornQuilter }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.DEATHKNIGHT, seed: 89);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.BoardZone.Single(m => m.Card.Id == DarkthornQuilter).AttackDamage == 2, "Darkthorn Quilter is a 2/4");
        EndTurn(game, p1);
        int heroLost = 30 - p2.Hero.Health;
        var yetis = p2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        int dealt = heroLost + yetis.Sum(m => DamageTaken(m, 5));
        Check(dealt == 2, "end of own turn dealt 2 damage split among enemies (dealt " + dealt + ")");
        EndTurn(game, p2);
        Check(p2.Hero.Health == 30 - heroLost && p2.BoardZone.Where(m => m.Card.Id == "CS2_182").Sum(m => m.IsDead ? 5 : 5 - m.Health) == dealt - heroLost,
            "enemy turn end does not trigger the Quilter again");
    }

    // ------------------------------------------------------------------ TOY_641

    private static void UmpiresGraspDemon()
    {
        // Shuffle=false stores the configured deck reversed; the last stored card is the top. Four filler Yetis are
        // drawn by the opening hand and the next top card (a Yeti) by the turn-2 draw, leaving Doomguard on top.
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "EX1_310", "CS2_029" }).ToArray();
        var game = NewGame(p1Hand: new[] { UmpiresGrasp },
            p1Deck: deck, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, UmpiresGrasp), mana: 4);
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == UmpiresGrasp && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "Umpire's Grasp equipped as a 3/2 weapon");
        Check(p1.DeckZone.Count == 3, "setup: three cards left in deck");
        HeroAttack(game, p1, p1.Opponent.Hero);
        EndTurn(game, p1);
        EndTurn(game, game.Player2);
        Check(p1.Hero.Weapon == weapon && weapon.Durability == 1, "weapon survives the first attack with 1 durability");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Last().Card.Id == "EX1_310",
            "turn-start draw took the top non-Demon Yeti, leaving the Demon on top");
        HeroAttack(game, p1, p1.Opponent.Hero);
        Check(p1.Hero.Weapon == null && weapon.Zone == p1.GraveyardZone, "second attack broke the weapon");
        var demon = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "EX1_310");
        Check(demon != null && demon.Card.IsRace(Race.DEMON), "Deathrattle drew the Demon from the deck");
        Check(demon.Cost == 3, "drawn Demon's Cost reduced by (2) (was 5, now " + demon.Cost + ")");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_029",
            "only the Demon left the deck for the Deathrattle");
    }
    // ------------------------------------------------------------------ TOY_642

    private static void BallHogLowestHealth()
    {
        var game = NewGame(p1Hand: new[] { BallHog }, p1Board: new[] { "CS2_182" }, p2Board: new[] { "CS2_120", "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, seed: 97);
        var p1 = game.Player1;
        var p2 = game.Player2;
        DamageHero(game, p1, 10);
        Check(p2.BoardZone.Single(m => m.Card.Id == "CS2_120").Health == 3, "River Crocolisk is a 2/3");
        Check(p2.BoardZone.Single(m => m.Card.Id == "CS2_182").Health == 5, "Chillwind Yeti is a 4/5");
        PlayCard(game, p1, InHand(p1, BallHog), mana: 4);
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == "CS2_182", "Battlecry killed the lowest-Health enemy (2/3)");
        Check(p2.Hero.Health == 30 && p1.Hero.Health == 23, "hero untouched; Lifesteal healed own hero for 3");
        var hog = p1.BoardZone.Single(m => m.Card.Id == BallHog);
        Check(hog.HasLifeSteal && hog.AttackDamage == 3 && hog.Health == 3, "Ball Hog is a 3/3 with Lifesteal");
        Kill(game, hog);
        Check(p2.BoardZone.Single(m => m.Card.Id == "CS2_182").Health == 2, "Deathrattle dealt 3 to the lowest-Health enemy (Yeti 5->2)");
        Check(p1.Hero.Health == 26, "Deathrattle Lifesteal healed own hero for 3 again");
        Check(p2.Hero.Health == 30, "enemy hero still untouched");
    }

    // ------------------------------------------------------------------ MIS_306

    private static void ToyrannosaurusRushAndRocketHopper()
    {
        var game = NewGame(p1Hand: new[] { RocketHopper }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        var hopper = InHand(p1, RocketHopper);
        Check(hopper.Card.Overload == 4 && hopper.Card[GameTag.OVERLOAD] == 1, "Rocket Hopper prints Overload (4)");
        PlayCard(game, p1, hopper, mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == RocketHopper);
        Check(body.AttackDamage == 10 && body.Health == 10 && body.IsRush, "Rocket Hopper is a 10/10 with Rush");
        Check(p1.OverloadOwed == 4 && p1.OverloadThisGame == 4, "played card overloaded for 4");
        EndTurn(game, p1);
        EndTurn(game, game.Player2);
        Check(p1.OverloadLocked == 4 && p1.OverloadOwed == 0, "next own turn locks 4 Mana Crystals");
    }

    // ------------------------------------------------------------------ TOY_811

    private static void MiniaturizeTigress()
    {
        var game = NewGame(p1Hand: new[] { TigressPlushy }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, TigressPlushy), mana: 3);
        var full = p1.BoardZone.Single(m => m.Card.Id == TigressPlushy);
        Check(full.AttackDamage == 3 && full.Health == 2 && full.HasDivineShield && full.HasLifeSteal && full.IsRush,
            "Tigress Plushy is a 3/2 with Divine Shield, Lifesteal and Rush");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == TigressMini);
        Check(mini != null, "Miniaturize added the Mini token to hand");
        Check(mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1, "Mini token is a 1/1 costing (1)");
        Check(mini.HasDivineShield && mini.HasLifeSteal && mini.IsRush, "Mini token keeps the printed keywords");
        PlayCard(game, p1, mini, mana: 1);
        Check(p1.BoardZone.Count == 2 && p1.HandZone.Count(c => c.Card.Id == TigressMini) == 0,
            "playing the Mini token generates no further copy");
        var miniBody = p1.BoardZone.Single(m => m.Card.Id == TigressMini);
        Check(miniBody.AttackDamage == 1 && miniBody.Health == 1 && miniBody.HasDivineShield && miniBody.IsRush,
            "Mini plays as a 1/1 with its keywords");
    }

    // ------------------------------------------------------------------ MIS_300

    private static void GigantifySnuggleTeddy()
    {
        var game = NewGame(p1Hand: new[] { SnuggleTeddy }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, SnuggleTeddy), mana: 3);
        var small = p1.BoardZone.Single(m => m.Card.Id == SnuggleTeddy);
        Check(small.AttackDamage == 2 && small.Health == 4 && small.HasTaunt && small.HasLifeSteal &&
              small.CantBeTargetedBySpells && small.CantBeTargetedByHeroPowers, "Snuggle Teddy is a 2/4 with Taunt, Lifesteal and Elusive");
        var giant = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == SnuggleTeddyGigantic);
        Check(giant != null, "Gigantify added the Gigantic token to hand");
        Check(giant.Cost == 8 && giant.AttackDamage == 8 && giant.Health == 8, "Gigantic token is an 8/8 costing (8)");
        Check(giant.HasTaunt && giant.HasLifeSteal && giant.CantBeTargetedBySpells && giant.CantBeTargetedByHeroPowers,
            "Gigantic token keeps Taunt, Lifesteal and Elusive");
        PlayCard(game, p1, giant, mana: 8);
        Check(p1.BoardZone.Count == 2 && p1.HandZone.Count(c => c.Card.Id == SnuggleTeddyGigantic) == 0,
            "playing the Gigantic token generates no further copy");
        Check(p1.BoardZone.Single(m => m.Card.Id == SnuggleTeddyGigantic).AttackDamage == 8, "Gigantic plays as an 8/8");
    }

    // ------------------------------------------------------------------ TOY_380

    private static void MiniaturizeClayMatriarch()
    {
        var game = NewGame(p1Hand: new[] { ClayMatriarch }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, ClayMatriarch), mana: 6);
        var matriarch = p1.BoardZone.Single(m => m.Card.Id == ClayMatriarch);
        Check(matriarch.HasTaunt && matriarch.AttackDamage == 3 && matriarch.Health == 7, "Clay Matriarch is a 3/7 with Taunt");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == ClayMatriarchMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1 && mini.HasTaunt,
            "Miniaturize added a 1/1 Taunt Mini costing (1)");
        Kill(game, matriarch);
        var whelp = p1.BoardZone.SingleOrDefault(m => m.Card.Id == ClayWhelp);
        Check(whelp != null && whelp.AttackDamage == 4 && whelp.Health == 4, "Deathrattle summoned a 4/4 Clay Whelp");
        Check(whelp.CantBeTargetedBySpells && whelp.CantBeTargetedByHeroPowers, "Clay Whelp has Elusive");
        PlayCard(game, p1, mini, mana: 1);
        Check(!p1.HandZone.Any(c => c.Card.Id == ClayMatriarchMini), "Mini token does not generate another copy");
        var miniBody = p1.BoardZone.Single(m => m.Card.Id == ClayMatriarchMini);
        Check(miniBody.AttackDamage == 1 && miniBody.Health == 1 && miniBody.HasTaunt, "Mini plays as a 1/1 with Taunt");
        Kill(game, miniBody);
        Check(p1.BoardZone.Count(m => m.Card.Id == ClayWhelp) == 2, "Mini's Deathrattle also summons a 4/4 Elusive Whelp");
    }

    // ------------------------------------------------------------------ TOY_513

    private static void MiniaturizeSandArt()
    {
        var game = NewGame(p1Hand: new[] { SandArtElemental }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, SandArtElemental), mana: 4);
        Check(p1.BoardZone.Single(m => m.Card.Id == SandArtElemental).AttackDamage == 4, "Sand Art Elemental is a 4/4");
        Check(p1.Hero.AttackDamage == 1 && p1.Hero.HasWindfury, "Battlecry gave hero +1 Attack and Windfury this turn");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == SandArtMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1, "Miniaturize added a 1/1 Mini costing (1)");
        HeroAttack(game, p1, p1.Opponent.Hero);
        HeroAttack(game, p1, p1.Opponent.Hero);
        Check(p1.Opponent.Hero.Health == 28, "hero attacked twice this turn (Windfury) for 1 each");
        PlayCard(game, p1, mini, mana: 1);
        Check(!p1.HandZone.Any(c => c.Card.Id == SandArtMini) && p1.Hero.AttackDamage == 2,
            "Mini Battlecry stacks another +1 Attack this turn and generates no further copy");
        EndTurn(game, p1);
        Check(p1.Hero.AttackDamage == 0, "Attack bonus expired");
        Check(!p1.Hero.HasWindfury, "Windfury expired at end of turn");
    }

    // ------------------------------------------------------------------ TOY_881

    private static void FancyPackagingCard()
    {
        var game = NewGame(p1Hand: new[] { FancyPackaging }, p1Board: new[] { "CS2_182", "EX1_008" },
            p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var spell = InHand(p1, FancyPackaging);
        var squire = p1.BoardZone.Single(m => m.Card.Id == "EX1_008");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(squire.HasDivineShield && squire.AttackDamage == 1 && squire.Health == 1, "Argent Squire is a 1/1 with Divine Shield");
        var options = PlayOptions(p1, spell);
        Check(options.Any(t => t.Target?.Id == squire.Id), "Divine Shield minion is a legal target");
        Check(!options.Any(t => t.Target?.Id == yeti.Id), "minion without Divine Shield is not a legal target");
        Check(!options.Any(t => t.Target == null), "spell cannot be played without a target");
        PlayCard(game, p1, spell, squire, mana: 1);
        Check(squire.AttackDamage == 3 && squire.Health == 4 && squire.HasDivineShield,
            "target got +2/+3 (1/1 -> 3/4) and kept Divine Shield");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "other minion untouched");
        Check(squire.AppliedEnchantments.Any(e => e.Card.Id == VacuumSealed), "official Vacuum Sealed enchantment attached");
    }

    // ------------------------------------------------------------------ TOY_384

    private static void PurifyingPowerCard()
    {
        var game = NewGame(p1Hand: new[] { PurifyingPower }, p1Board: new[] { "EX1_032", TarSlime },
            p2Board: new[] { "CS2_182" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        var sunwalker = p1.BoardZone.Single(m => m.Card.Id == "EX1_032");
        var slime = p1.BoardZone.Single(m => m.Card.Id == TarSlime);
        var enemyYeti = game.Player2.BoardZone.Single();
        Check(sunwalker.HasTaunt && sunwalker.HasDivineShield && sunwalker.AttackDamage == 4 && sunwalker.Health == 5,
            "Sunwalker is a 4/5 with Taunt and Divine Shield");
        PlayCard(game, p1, InHand(p1, PurifyingPower), mana: 2);
        Check(!sunwalker.HasTaunt && !sunwalker.HasDivineShield && sunwalker.IsSilenced, "Sunwalker was silenced, then buffed");
        Check(sunwalker.AttackDamage == 5 && sunwalker.Health == 7, "silenced Sunwalker became 5/7 after +1/+2");
        Check(slime.AttackDamage == 1 && slime.Health == 5 && !slime.HasTaunt, "silenced Tar Slime became 1/5");
        Check(sunwalker.AppliedEnchantments.Any(e => e.Card.Id == Purified), "official Purified enchantment attached");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5 && !enemyYeti.IsSilenced, "enemy minion untouched");
    }

    // ------------------------------------------------------------------ TOY_891

    private static void WorkshopJanitorCard()
    {
        // REV_290 is an implemented location; playing it puts a location on the controller's battlefield.
        var game = NewGame(p1Hand: new[] { WorkshopJanitor, "CS2_182" }, p1Deck: Repeat("CS2_182", 10),
            p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var janitor = InHand(p1, WorkshopJanitor);
        int handBefore = p1.HandZone.Count;
        Check(!p1.BoardZone.GetLocations().Any(), "no location before playing one");
        PlayCard(game, p1, janitor, mana: 5);
        Check(p1.HandZone.Count == handBefore - 1, "without a location the Battlecry draws nothing");

        var withLocation = NewGame(p1Hand: new[] { WorkshopJanitor, "REV_290" }, p1Deck: Repeat("CS2_182", 10),
            p1Class: CardClass.MAGE);
        var q = withLocation.Player1;
        PlayCard(withLocation, q, InHand(q, "REV_290"), mana: 10);
        Check(q.BoardZone.GetLocations().Any(), "location played");
        int handBefore2 = q.HandZone.Count;
        PlayCard(withLocation, q, InHand(q, WorkshopJanitor), mana: 5);
        Check(q.HandZone.Count == handBefore2 + 1, "controlling a location drew 2 cards (played one, drew two)");
    }

    // ------------------------------------------------------------------ MIS_712

    private static void ToyrantusTenMana()
    {
        var game = NewGame(p1Hand: new[] { Toyrantus }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        GiveMana(p1, 10);
        PlayCard(game, p1, InHand(p1, Toyrantus), mana: 10);
        var body = p1.BoardZone.Single(m => m.Card.Id == Toyrantus);
        Check(body.HasTaunt && body.CantBeTargetedBySpells && body.CantBeTargetedByHeroPowers,
            "Toyrantus has Taunt and Elusive");
        Check(body.AttackDamage == 14 && body.Health == 14, "at 10 Mana Crystals Toyrantus gained +7/+7 (14/14)");
        Check(body.AppliedEnchantments.Any(e => e.Card.Id == DinoMojo), "official Dino Mojo enchantment attached");

        var low = NewGame(p1Hand: new[] { Toyrantus }, p1Class: CardClass.DRUID);
        var q = low.Player1;
        GiveMana(q, 6);
        PlayCard(low, q, InHand(q, Toyrantus), mana: 6);
        var plain = q.BoardZone.Single(m => m.Card.Id == Toyrantus);
        Check(plain.AttackDamage == 7 && plain.Health == 7 && plain.AppliedEnchantments == null,
            "below 10 Mana Crystals Toyrantus stays a vanilla 7/7");
    }

    // ------------------------------------------------------------------ TOY_006

    private static void ScarabKeychainDiscover()
    {
        var game = NewGame(p1Hand: new[] { ScarabKeychain }, p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, ScarabKeychain), mana: 1);
        Check(p1.Choice != null && p1.Choice.Choices.Count == 3, "Discover offered three choices");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Cost == 2), "every offered card costs (2)");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == 3, "three distinct identities offered");
        string chosenId = game.IdEntityDic[p1.Choice.Choices[1]].Card.Id;
        int selected = p1.Choice.Choices[1];
        Answer(game, selected);
        Check(p1.Choice == null, "Discover resolved after the pick");
        var chosen = p1.HandZone.FirstOrDefault(c => c.Card.Id == chosenId);
        Check(chosen != null && chosen.Cost == 2, "chosen 2-Cost card entered hand");
        Check(p1.BoardZone.Single().Card.Id == ScarabKeychain && p1.HandZone.Count == handBefore,
            "Scarab Keychain is on board and the picked card replaced it in hand");
    }

    // ------------------------------------------------------------------ TOY_352

    private static void FetchDraw()
    {
        // With Shuffle=false the configured order is the draw order; the opening hand takes four filler Yetis first.
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_120", "CS2_029" }).ToArray();
        var game = NewGame(p1Hand: new[] { Fetch }, p1Deck: deck, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_120") &&
              p1.DeckZone.Any(c => c.Card.Id == "CS2_029"),
            "setup: the deck holds exactly River Crocolisk and Fireball");
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, Fetch), mana: 1);
        var ids = p1.HandZone.Select(c => c.Card.Id).ToArray();
        Check(p1.HandZone.Count == handBefore + 1 && ids.Contains("CS2_120") && ids.Contains("CS2_029"),
            "drew the Beast minion and, because it was a Beast, a spell too (" + string.Join(",", ids) + ")");
        Check(p1.DeckZone.Count == 0, "only the Beast and the spell left the deck");

        var nonBeast = NewGame(p1Hand: new[] { Fetch },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "CS2_029" }).ToArray(),
            p1Class: CardClass.HUNTER);
        var q = nonBeast.Player1;
        int handBefore2 = q.HandZone.Count;
        PlayCard(nonBeast, q, InHand(q, Fetch), mana: 1);
        Check(q.HandZone.Count == handBefore2 && q.HandZone.All(c => c.Card.Id == "CS2_182"),
            "non-Beast minion drawn: no follow-up spell");
        Check(q.DeckZone.Count == 1 && q.DeckZone.Single().Card.Id == "CS2_029",
            "deck still holds the spell");
    }
    // ------------------------------------------------------------------ TOY_353

    private static void PatchworkPalsCompanions()
    {
        var game = NewGame(p1Hand: new[] { PatchworkPals }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, PatchworkPals), mana: 2);
        var companions = p1.HandZone.OfType<Minion>().Where(c => c.Card.Id.StartsWith("NEW1_", StringComparison.Ordinal)).ToArray();
        Check(companions.Length == 3, "Patchwork Pals added all three Animal Companions");
        var ids = companions.Select(c => c.Card.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Check(ids.SequenceEqual(new[] { "NEW1_032", "NEW1_033", "NEW1_034" }), "Misha, Leokk and Huffer were added");
        Check(companions.All(c => c.Cost == 2), "each Animal Companion costs (1) less than its printed (3)");
        Check(p1.BoardZone.Count == 0, "companions go to hand, not the battlefield");
    }

    // ------------------------------------------------------------------ TOY_893

    private static void NestingGolemChain()
    {
        var game = NewGame(p1Board: new[] { NestingGolem });
        var p1 = game.Player1;
        var golem = p1.BoardZone.Single();
        Check(golem.Card.Id == NestingGolem && golem.AttackDamage == 4 && golem.Health == 3,
            "Nesting Golem starts as a 4/3");
        Kill(game, golem);
        var second = p1.BoardZone.SingleOrDefault();
        Check(second != null && second.Card.Id == NestingGolem && second.AttackDamage == 3 && second.Health == 2,
            "first resummon is a 3/2");
        Check(second[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1, "first resummon carries stage tag 1");
        Kill(game, second);
        var third = p1.BoardZone.SingleOrDefault();
        Check(third != null && third.Card.Id == NestingGolem && third.AttackDamage == 2 && third.Health == 1,
            "second resummon is a 2/1");
        Kill(game, third);
        Check(p1.BoardZone.Count == 0, "the chain ends when the next body would have 0 Health");
    }

    // ------------------------------------------------------------------ TOY_894 / TOY_895 / TOY_896

    private static void OrigamiFrogSwapAttack()
    {
        var game = NewGame(p1Hand: new[] { OrigamiFrog }, p1Board: new[] { "CS2_182" }, p2Board: new[] { "CS2_120" });
        var p1 = game.Player1;
        var frog = InHand(p1, OrigamiFrog);
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var croc = game.Player2.BoardZone.Single();
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, frog).Select(t => t.Target).Where(t => t != null)
            .GroupBy(t => t.Id).Select(group => group.First()).ToArray();
        Check(targets.Length == 2 && targets.Any(t => t.Id == yeti.Id) && targets.Any(t => t.Id == croc.Id),
            "another minion target may be friendly or enemy; no hero target");
        Check(targets.All(t => t is Minion), "only minion targets are legal");
        PlayCard(game, p1, frog, yeti, mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == OrigamiFrog);
        Check(body.IsRush && body.Health == 4, "Origami Frog keeps Rush and its 4 Health");
        Check(body.AttackDamage == 4, "Frog Attack became the Yeti's 4");
        Check(yeti.AttackDamage == 1 && yeti.Health == 5, "Yeti Attack became the Frog's 1 and Health stayed 5");
        Check(body.AppliedEnchantments.Any(e => e.Card.Id == FoldingPaper) &&
              yeti.AppliedEnchantments.Any(e => e.Card.Id == FoldingPaper), "Folding Paper attached to both minions");
    }

    private static void OrigamiCraneSwapHealth()
    {
        var game = NewGame(p1Hand: new[] { OrigamiCrane }, p1Board: new[] { "CS2_182" });
        var p1 = game.Player1;
        var crane = InHand(p1, OrigamiCrane);
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        PlayCard(game, p1, crane, yeti, mana: 4);
        var body = p1.BoardZone.Single(m => m.Card.Id == OrigamiCrane);
        Check(body.HasTaunt && body.AttackDamage == 4, "Origami Crane keeps Taunt and its 4 Attack");
        Check(body.Health == 5, "Crane Health became the Yeti's 5");
        Check(yeti.AttackDamage == 4 && yeti.Health == 1, "Yeti Health became the Crane's 1 and Attack stayed 4");
        Check(body.AppliedEnchantments.Any(e => e.Card.Id == CranePaper) &&
              yeti.AppliedEnchantments.Any(e => e.Card.Id == CranePaper), "Crane Paper attached to both minions");
    }

    private static void OrigamiDragonSwapStats()
    {
        var game = NewGame(p1Hand: new[] { OrigamiDragon }, p1Board: new[] { "CS2_182" });
        var p1 = game.Player1;
        var dragon = InHand(p1, OrigamiDragon);
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        PlayCard(game, p1, dragon, yeti, mana: 6);
        var body = p1.BoardZone.Single(m => m.Card.Id == OrigamiDragon);
        Check(body.HasDivineShield && body.HasLifeSteal, "Origami Dragon keeps Divine Shield and Lifesteal");
        Check(body.AttackDamage == 4 && body.Health == 5, "Dragon stats became the Yeti's 4/5");
        Check(yeti.AttackDamage == 1 && yeti.Health == 1, "Yeti stats became the Dragon's 1/1");
        Check(body.AppliedEnchantments.Any(e => e.Card.Id == FrogPaper) &&
              yeti.AppliedEnchantments.Any(e => e.Card.Id == FrogPaper), "Frog Paper attached to both minions");
    }

    // ------------------------------------------------------------------ TOY_897

    private static void FloppyHydraDoubling()
    {
        var game = NewGame(p1Board: new[] { FloppyHydra });
        var p1 = game.Player1;
        var hydra = p1.BoardZone.Single();
        Check(hydra.AttackDamage == 2 && hydra.Health == 4, "Floppy Hydra starts as a 2/4");
        Kill(game, hydra);
        var copy = p1.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == FloppyHydra);
        Check(copy != null, "Deathrattle shuffled a copy of Floppy Hydra into the deck");
        Check(copy.AttackDamage == 4 && copy.BaseHealth == 8 && copy.Health == 8,
            "shuffled copy has permanently doubled 4/8 stats");
        Check(p1.DeckZone.Count == 17, "one card was added to the deck");
        Generic.Draw(p1, copy);
        Check(copy.Zone == p1.HandZone, "the doubled copy is drawn into hand");
        PlayCard(game, p1, copy, mana: 3);
        var body = p1.BoardZone.Single(m => m.Card.Id == FloppyHydra);
        Check(body.AttackDamage == 4 && body.Health == 8, "the doubled copy plays as a 4/8");
        Kill(game, body);
        var second = p1.DeckZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == FloppyHydra);
        Check(second != null && second.AttackDamage == 8 && second.BaseHealth == 16 && second.Health == 16,
            "a second doubling shuffles an 8/16 copy");
    }

    // ------------------------------------------------------------------ TOY_826

    private static void ThreadsOfDespairDeathrattle()
    {
        var game = NewGame(p1Hand: new[] { ThreadsOfDespair }, p1Board: new[] { "CS2_182" },
            p2Board: new[] { "CS2_118", "CS2_182" }, p1Class: CardClass.DEATHKNIGHT);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var ownYeti = p1.BoardZone.Single();
        var rager = p2.BoardZone.Single(m => m.Card.Id == "CS2_118");
        var enemyYeti = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(rager.AttackDamage == 5 && rager.Health == 1, "Magma Rager is a 5/1");
        PlayCard(game, p1, InHand(p1, ThreadsOfDespair), mana: 2);
        foreach (var minion in new[] { ownYeti, rager, enemyYeti })
            Check(minion.AppliedEnchantments.Any(e => e.Card.Id == ThreadsOfTheDead),
                "every minion on both battlefields gained the Threads of the Dead Deathrattle");
        Kill(game, rager);
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == "CS2_182", "Magma Rager died");
        Check(ownYeti.Health == 4 && enemyYeti.Health == 4,
            "the dying minion's granted Deathrattle dealt 1 damage to all other minions");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes are not damaged by the minion Deathrattle");
    }

    // ------------------------------------------------------------------ TOY_828

    private static void AmateurPuppeteerHandbuff()
    {
        var game = NewGame(p1Hand: new[] { AmateurPuppeteer, "EX1_012" }, p1Class: CardClass.DEATHKNIGHT);
        var p1 = game.Player1;
        var puppeteer = InHand(p1, AmateurPuppeteer);
        var thalnos = p1.HandZone.OfType<Minion>().Single(m => m.Card.Id == "EX1_012");
        Check(thalnos.Card.IsRace(Race.UNDEAD) && thalnos.AttackDamage == 1 && thalnos.BaseHealth == 1,
            "Bloodmage Thalnos is a 1/1 Undead in hand");
        PlayCard(game, p1, puppeteer, mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == AmateurPuppeteer);
        Check(body.HasTaunt && body.AttackDamage == 2 && body.Health == 6, "Amateur Puppeteer is a 2/6 with Taunt");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == AmateurPuppeteerMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1 && mini.HasTaunt &&
              mini.Card.IsRace(Race.UNDEAD), "Miniaturize added a 1/1 Taunt Undead Mini costing (1)");
        Kill(game, body);
        Check(thalnos.AttackDamage == 3 && thalnos.BaseHealth == 3 && thalnos.Health == 3,
            "Undead in hand got +2/+2 (Thalnos 1/1 -> 3/3)");
        Check(mini.AttackDamage == 3 && mini.BaseHealth == 3 && mini.Health == 3,
            "the Undead Mini token in hand also got +2/+2 (1/1 -> 3/3)");
        Check(thalnos.AppliedEnchantments.Any(e => e.Card.Id == StringsAttached) &&
              mini.AppliedEnchantments.Any(e => e.Card.Id == StringsAttached), "Strings Attached actor attached");
        Check(p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").All(m => m.AttackDamage == 4 && m.BaseHealth == 5),
            "non-Undead cards in hand are untouched");
    }

    // ------------------------------------------------------------------ TOY_916

    private static void SketchArtistShadowCopy()
    {
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_057", "CS2_029", "CS2_182" }).ToArray();
        var game = NewGame(p1Hand: new[] { SketchArtist }, p1Deck: deck, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3 && p1.DeckZone.Any(c => c.Card.Id == "CS2_057") &&
              p1.DeckZone.Any(c => c.Card.Id == "CS2_029"), "setup: deck holds Shadow Bolt, Fireball and a Yeti");
        PlayCard(game, p1, InHand(p1, SketchArtist), mana: 3);
        var bolts = p1.HandZone.Where(c => c.Card.Id == "CS2_057").ToArray();
        Check(bolts.Length == 2, "drew the Shadow Bolt and got a copy of it");
        Check(bolts.Count(c => TemporaryRules.IsTemporary(c)) == 1, "exactly one of the two Shadow Bolts is Temporary");
        Check(p1.DeckZone.Count == 2 && !p1.DeckZone.Any(c => c.Card.Id == "CS2_057"), "Shadow Bolt left the deck");
        Check(p1.HandZone.Count == 6, "opening Yetis + Shadow Bolt + copy");
        EndTurn(game, p1);
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_057") == 1, "the Temporary copy was discarded at end of turn");
        Check(p1.HandZone.Single(c => c.Card.Id == "CS2_057").Zone == p1.HandZone &&
              !TemporaryRules.IsTemporary(p1.HandZone.Single(c => c.Card.Id == "CS2_057")), "the drawn Shadow Bolt remains");
    }

    // ------------------------------------------------------------------ MIS_703

    private static void InfernalHeroHealth()
    {
        var game = NewGame(p1Hand: new[] { Infernal }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        DamageHero(game, p1, 10);
        p1.Hero.Armor += 3;
        Check(p1.Hero.Health == 20 && p1.Hero.Armor == 3, "own hero at 20 Health with 3 Armor");
        PlayCard(game, p1, InHand(p1, Infernal), mana: 4);
        var body = p1.BoardZone.Single(m => m.Card.Id == Infernal);
        Check(body.HasTaunt && body.AttackDamage == 6 && body.Health == 6, "INFERNAL! is a 6/6 with Taunt");
        Check(p1.Hero.Health == 15, "setting remaining Health to 15 lowered 20 Health by 5");
        Check(p1.Hero.Armor == 3, "Armor was not touched by the Health setting");

        var low = NewGame(p1Hand: new[] { Infernal }, p1Class: CardClass.WARLOCK);
        var q = low.Player1;
        DamageHero(low, q, 20);
        Check(q.Hero.Health == 10, "own hero at 10 Health");
        PlayCard(low, q, InHand(q, Infernal), mana: 4);
        Check(q.Hero.Health == 15, "setting remaining Health to 15 raised 10 Health to 15");
    }

    // ------------------------------------------------------------------ MIS_707

    private static void MassProductionDrawDamageCoins()
    {
        var game = NewGame(p1Hand: new[] { MassProduction }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 16 && p1.Hero.Health == 30,
            "setup: Mass Production plus four opening Yetis, 16 cards left in deck");
        PlayCard(game, p1, InHand(p1, MassProduction), mana: 1);
        Check(p1.HandZone.Count == 6 && p1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "drew 2 cards (hand: six Yetis)");
        Check(p1.Hero.Health == 27, "dealt 3 damage to own hero");
        Check(p1.DeckZone.Count == 16 && p1.DeckZone.Count(c => c.Card.Id == MassProduction) == 2,
            "two copies of Mass Production were shuffled into the deck");
        Check(p1.HandZone.Count(c => c.Card.Id == MassProduction) == 0, "no copy stays in hand");
    }

    // ------------------------------------------------------------------ TOY_670 / TOY_716

    private static void GigglingToymakerMechs()
    {
        var game = NewGame(p1Board: new[] { GigglingToymaker });
        var p1 = game.Player1;
        var toymaker = p1.BoardZone.Single();
        Check(toymaker.AttackDamage == 2 && toymaker.Health == 1, "Giggling Toymaker is a 2/1");
        Kill(game, toymaker);
        var mechs = p1.BoardZone.Where(m => m.Card.Id == AnnoyOTron).ToArray();
        Check(mechs.Length == 2, "Deathrattle summoned two 1/2 Mechs");
        Check(mechs.All(m => m.AttackDamage == 1 && m.Health == 2 && m.HasTaunt && m.HasDivineShield),
            "each summoned Mech is a 1/2 Annoy-o-Tron with Taunt and Divine Shield");
    }

    private static void FlashSaleMechAndBuff()
    {
        var game = NewGame(p1Hand: new[] { FlashSale }, p1Board: new[] { "CS2_182" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var yeti = p1.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, FlashSale), mana: 4);
        var mech = p1.BoardZone.SingleOrDefault(m => m.Card.Id == AnnoyOTron);
        Check(mech != null && mech.HasTaunt && mech.HasDivineShield, "Flash Sale summoned an Annoy-o-Tron");
        Check(mech.AttackDamage == 2 && mech.Health == 4, "the new Mech got +1/+2 (1/2 -> 2/4)");
        Check(yeti.AttackDamage == 5 && yeti.Health == 7, "existing friendly Yeti got +1/+2 (4/5 -> 5/7)");
        Check(p1.BoardZone.Count == 2, "only the Mech was summoned");
    }

    // ------------------------------------------------------------------ TOY_810

    private static void PaintersVirtueHandbuff()
    {
        var game = NewGame(p1Hand: new[] { PaintersVirtue, "CS2_182", "CS2_182", "CS2_029" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var weapon = InHand(p1, PaintersVirtue);
        PlayCard(game, p1, weapon, mana: 4);
        var blade = p1.Hero.Weapon;
        Check(blade != null && blade.Card.Id == PaintersVirtue && blade.AttackDamage == 2 && blade.Durability == 3 &&
              blade.HasLifeSteal, "Painter's Virtue is a 2/3 Lifesteal weapon");
        Check(p1.HandZone.OfType<Minion>().Count(m => m.Card.Id == "CS2_182") == 6, "six Yetis in hand");
        HeroAttack(game, p1, p1.Opponent.Hero);
        Check(p1.Opponent.Hero.Health == 28, "weapon dealt 2 damage");
        var minions = p1.HandZone.OfType<Minion>().ToArray();
        Check(minions.All(m => m.AttackDamage == 5 && m.BaseHealth == 6 && m.Health == 6),
            "all minions in hand got +1/+1 (Yetis 4/5 -> 5/6)");
        Check(p1.HandZone.OfType<Spell>().Single().Cost == 4, "non-minion hand card untouched");
        Check(blade.Durability == 2, "weapon spent one durability");
    }

    // ------------------------------------------------------------------ TOY_375

    private static void SleetSkaterFreezeArmor()
    {
        var game = NewGame(p1Hand: new[] { SleetSkater }, p2Board: new[] { "CS2_182", "CS2_120" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var skater = InHand(p1, SleetSkater);
        var yeti = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var croc = p2.BoardZone.Single(m => m.Card.Id == "CS2_120");
        GiveMana(p1, 10);
        var options = PlayOptions(p1, skater);
        var targetIds = options.Where(t => t.Target != null).Select(t => t.Target.Id).Distinct().ToArray();
        Check(options.All(t => t.Target != null), "Sleet Skater requires a target");
        Check(targetIds.Length == 2 && targetIds.Contains(yeti.Id) && targetIds.Contains(croc.Id),
            "only enemy minions are legal targets");
        PlayCard(game, p1, skater, yeti, mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == SleetSkater);
        Check(body.AttackDamage == 3 && body.Health == 4, "Sleet Skater is a 3/4");
        Check(yeti[GameTag.FROZEN] == 1, "target enemy minion is Frozen");
        Check(p1.Hero.Armor == 4, "gained Armor equal to the target's 4 Attack");
        Check(croc[GameTag.FROZEN] != 1, "the other enemy minion is not Frozen");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == SleetSkaterMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added a 1/1 Mini costing (1)");
        PlayCard(game, p1, mini, croc, mana: 1);
        Check(croc[GameTag.FROZEN] == 1, "Mini's Battlecry froze the other enemy minion");
        Check(p1.Hero.Armor == 6, "Mini added Armor equal to the 2-Attack Crocolisk");
        Check(!p1.HandZone.Any(c => c.Card.Id == SleetSkaterMini), "Mini generated no further copy");
    }

    // ------------------------------------------------------------------ TOY_307

    private static void SweetenedSnowflurryFrost()
    {
        var game = NewGame(p1Hand: new[] { SweetenedSnowflurry }, p1Class: CardClass.MAGE, seed: 101);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, SweetenedSnowflurry), mana: 3);
        Check(p1.BoardZone.Single().Card.Id == SweetenedSnowflurry, "Sweetened Snowflurry is on board");
        var frost = p1.HandZone.Where(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 3).ToArray();
        Check(frost.Length == 2, "got 2 Frost spells");
        Check(frost.All(f => TemporaryRules.IsTemporary(f)), "both Frost spells are Temporary");
        Check(frost.Select(f => f.Card.Id).Distinct().Count() == 2, "two distinct Frost spells");
        Check(p1.HandZone.OfType<Minion>().Any(m => m.Card.Id == SweetenedSnowflurryMini),
            "Miniaturize added the 1/1 Mini token to hand");
        var mini = p1.HandZone.OfType<Minion>().Single(m => m.Card.Id == SweetenedSnowflurryMini);
        Check(mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1, "Mini token costs (1) and is a 1/1");
        PlayCard(game, p1, mini, mana: 1);
        var allFrost = p1.HandZone.Where(c => c.Card.Type == CardType.SPELL && c.Card[GameTag.SPELL_SCHOOL] == 3).ToArray();
        Check(allFrost.Length == 4 && allFrost.All(f => TemporaryRules.IsTemporary(f)),
            "Mini's Battlecry added 2 more Temporary Frost spells");
        Check(!p1.HandZone.Any(c => c.Card.Id == SweetenedSnowflurryMini), "Mini generated no further copy");
        EndTurn(game, p1);
        Check(p1.HandZone.Count == 4 && p1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "all Temporary Frost spells were discarded at end of turn");
    }

    // ------------------------------------------------------------------ TOY_340

    private static void NostalgicInitiateFirstSpell()
    {
        var game = NewGame(p1Hand: new[] { NostalgicInitiate, "CS2_029", "CS2_029", "CS2_025" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, NostalgicInitiate), mana: 3);
        var main = p1.BoardZone.Single(m => m.Card.Id == NostalgicInitiate);
        Check(main.AttackDamage == 2 && main.Health == 3, "Nostalgic Initiate is a 2/3");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == NostalgicInitiateMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added a 1/1 Mini costing (1)");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 24, "first Fireball dealt 6");
        Check(main.AttackDamage == 4 && main.Health == 5, "first spell cast gave Nostalgic Initiate +2/+2 (2/3 -> 4/5)");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 18, "second Fireball dealt 6");
        Check(main.AttackDamage == 4 && main.Health == 5, "second spell did not trigger the Initiate again");
        PlayCard(game, p1, mini, mana: 1);
        var miniBody = p1.BoardZone.Single(m => m.Card.Id == NostalgicInitiateMini);
        Check(miniBody.AttackDamage == 1 && miniBody.Health == 1, "Mini token plays as a 1/1 with its own trigger");
        PlayCard(game, p1, InHand(p1, "CS2_025"), mana: 2);
        Check(miniBody.AttackDamage == 3 && miniBody.Health == 3, "Mini's first spell gave it +2/+2 (1/1 -> 3/3)");
        Check(main.AttackDamage == 4 && main.Health == 5, "main Initiate remains 4/5");
    }

    // ------------------------------------------------------------------ TOY_386

    private static void GiftwrappedWhelpDragon()
    {
        var game = NewGame(p1Hand: new[] { GiftwrappedWhelp, "EX1_284", "CS2_182" });
        var p1 = game.Player1;
        var whelp = InHand(p1, GiftwrappedWhelp);
        var drake = p1.HandZone.OfType<Minion>().Single(m => m.Card.Id == "EX1_284");
        Check(drake.Card.IsRace(Race.DRAGON) && drake.AttackDamage == 4 && drake.BaseHealth == 5,
            "Azure Drake is a 4/5 Dragon in hand");
        PlayCard(game, p1, whelp, mana: 1);
        var body = p1.BoardZone.Single(m => m.Card.Id == GiftwrappedWhelp);
        Check(body.AttackDamage == 3 && body.Health == 2, "Whelp got +1/+1 (2/1 -> 3/2)");
        Check(drake.AttackDamage == 5 && drake.BaseHealth == 6 && drake.Health == 6,
            "held Dragon got +1/+1 (4/5 -> 5/6)");
        Check(p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").All(m => m.AttackDamage == 4 && m.BaseHealth == 5),
            "held non-Dragons are untouched");
        Check(p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").Count() == 5, "opening Yetis plus the explicit Yeti");

        var noDragon = NewGame(p1Hand: new[] { GiftwrappedWhelp, "CS2_182" });
        PlayCard(noDragon, noDragon.Player1, InHand(noDragon.Player1, GiftwrappedWhelp), mana: 1);
        var plain = noDragon.Player1.BoardZone.Single(m => m.Card.Id == GiftwrappedWhelp);
        Check(plain.AttackDamage == 2 && plain.Health == 1, "without a held Dragon the Whelp stays 2/1");
        Check(noDragon.Player1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").All(m => m.AttackDamage == 4 && m.BaseHealth == 5),
            "held non-Dragons stay untouched without a Dragon");
    }

    // ------------------------------------------------------------------ MIS_301

    private static void OvergrownBeanstalkTreants()
    {
        var game = NewGame(p1Hand: new[] { OvergrownBeanstalk }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 16, "setup: spell plus four opening Yetis, 16 in deck");
        PlayCard(game, p1, InHand(p1, OvergrownBeanstalk), mana: 3);
        var treant = p1.BoardZone.SingleOrDefault(m => m.Card.Id == OvergrownTreant);
        Check(treant != null && treant.AttackDamage == 2 && treant.Health == 2 && treant.Card.Name == "Treant",
            "summoned a 2/2 Treant");
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 15, "drew 1 card for the single Treant controlled");

        var many = NewGame(p1Hand: new[] { OvergrownBeanstalk },
            p1Board: new[] { OvergrownTreant, OvergrownTreant }, p1Class: CardClass.DRUID);
        var q = many.Player1;
        Check(q.BoardZone.Count == 2 && q.HandZone.Count == 5 && q.DeckZone.Count == 16, "setup: two Treants already controlled");
        PlayCard(many, q, InHand(q, OvergrownBeanstalk), mana: 3);
        Check(q.BoardZone.Count(m => m.Card.Id == OvergrownTreant) == 3, "a third Treant was summoned");
        Check(q.HandZone.Count == 7, "drew 3 cards for the three Treants controlled");
        Check(q.DeckZone.Count == 13, "three cards left the deck");
    }

    // ------------------------------------------------------------------ MIS_107

    private static void MalfunctionSplit()
    {
        var withMinions = NewGame(p1Hand: new[] { Malfunction }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.MAGE, seed: 103);
        var a = withMinions.Player1;
        var aYetis = withMinions.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        PlayCard(withMinions, a, InHand(a, Malfunction), mana: 2);
        int dealtA = aYetis.Sum(m => DamageTaken(m, 5));
        Check(dealtA == 3, "with a minion in deck the spell deals 3 split damage (dealt " + dealtA + ")");
        Check(withMinions.Player2.Hero.Health == 30, "enemy hero took nothing");

        var noMinions = NewGame(p1Hand: new[] { Malfunction }, p1Deck: Repeat("CS2_029", 10),
            p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.MAGE, seed: 107);
        var b = noMinions.Player1;
        var bYetis = noMinions.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(b.DeckZone.Count == 6 && b.DeckZone.All(c => c.Card.Type == CardType.SPELL), "setup: deck has no minions");
        PlayCard(noMinions, b, InHand(b, Malfunction), mana: 2);
        int dealtB = bYetis.Sum(m => DamageTaken(m, 5));
        Check(dealtB == 6, "with no minions in deck the total is 6 (dealt " + dealtB + ")");

        var spellPower = NewGame(p1Hand: new[] { Malfunction }, p1Deck: Repeat("CS2_029", 10),
            p1Board: new[] { "CS2_142" }, p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.MAGE, seed: 109);
        var c1 = spellPower.Player1;
        var cYetis = spellPower.Player2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(c1.BoardZone.Single(m => m.Card.Id == "CS2_142").SpellPower == 1, "Kobold Geomancer has Spell Damage +1");
        PlayCard(spellPower, c1, InHand(c1, Malfunction), mana: 2);
        int dealtC = cYetis.Sum(m => DamageTaken(m, 5));
        Check(dealtC == 7, "Spell Damage +1 adds one more point: 6 + 1 = 7 (dealt " + dealtC + ")");
    }

    // ------------------------------------------------------------------ MIS_307

    private static void MurlocGrowfinTinyfins()
    {
        var game = NewGame(p1Hand: new[] { MurlocGrowfin }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, MurlocGrowfin), mana: 1);
        var growfin = p1.BoardZone.Single(m => m.Card.Id == MurlocGrowfin);
        Check(growfin.AttackDamage == 1 && growfin.Health == 1, "Murloc Growfin is a 1/1");
        var tiny = p1.BoardZone.SingleOrDefault(m => m.Card.Id == MoldedTinyfin);
        Check(tiny != null && tiny.AttackDamage == 1 && tiny.Health == 1 && tiny.IsRush,
            "Battlecry summoned a 1/1 Molded Tinyfin with Rush");
        var giant = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == MurlocGrowfinGigantic);
        Check(giant != null && giant.Cost == 8 && giant.AttackDamage == 8 && giant.Health == 8,
            "Gigantify added the 8/8 Gigantic token costing (8) to hand");
        PlayCard(game, p1, giant, mana: 8);
        var giantBody = p1.BoardZone.Single(m => m.Card.Id == MurlocGrowfinGigantic);
        Check(giantBody.AttackDamage == 8 && giantBody.Health == 8, "Gigantic plays as an 8/8");
        var tinyfins = p1.BoardZone.Where(m => m.Card.Id == MoldedTinyfin).ToArray();
        Check(tinyfins.Length == 2, "Gigantic's Battlecry summoned a second Tinyfin");
        Check(tinyfins.Any(t => t.AttackDamage == 8 && t.Health == 8 && t.IsRush),
            "Gigantic's Tinyfin has stats equal to the 8/8 Growfin and Rush");
        Check(!p1.HandZone.Any(c => c.Card.Id == MurlocGrowfinGigantic), "playing the Gigantic token generated no further copy");
    }

    // ------------------------------------------------------------------ TOY_521

    private static void SandboxScoundrelDiscount()
    {
        var game = NewGame(p1Hand: new[] { SandboxScoundrel, "CS2_182", "CS2_029" }, p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, SandboxScoundrel), mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == SandboxScoundrel);
        Check(body.AttackDamage == 4 && body.Health == 3, "Sandbox Scoundrel is a 4/3");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == SandboxScoundrelMini);
        Check(mini != null && mini.AttackDamage == 1 && mini.Health == 1 && mini.Cost == 0,
            "Miniaturize added a 1/1 Mini; the pending next-card discount also applies to it (1 -> 0)");
        var fireball = p1.HandZone.First(c => c.Card.Id == "CS2_029");
        var yeti = p1.HandZone.OfType<Minion>().First(m => m.Card.Id == "CS2_182");
        Check(fireball.Cost == 2 && yeti.Cost == 2, "next card this turn costs (2) less (4 -> 2)");
        PlayCard(game, p1, fireball, p2.Hero, mana: 2);
        Check(p2.Hero.Health == 24, "Fireball was played at the discounted cost and dealt 6");
        Check(yeti.Cost == 4, "the discount was consumed by the next card");
        PlayCard(game, p1, mini, mana: 1);
        Check(yeti.Cost == 2, "Mini's Battlecry again discounts the next card by (2)");
        Check(!p1.HandZone.Any(c => c.Card.Id == SandboxScoundrelMini), "Mini generated no further copy");
        EndTurn(game, p1);
        Check(yeti.Cost == 4, "the one-turn discount expires at end of turn");
    }

    // ------------------------------------------------------------------ TOY_915

    private static void TabletopRoleplayerDemon()
    {
        var game = NewGame(p1Hand: new[] { TabletopRoleplayer }, p1Board: new[] { "CS2_065", "CS2_182" },
            p2Board: new[] { "CS2_065" }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var demon = p1.BoardZone.Single(m => m.Card.Id == "CS2_065");
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var enemyDemon = p2.BoardZone.Single(m => m.Card.Id == "CS2_065");
        Check(demon.Card.IsRace(Race.DEMON) && demon.AttackDamage == 1 && demon.Health == 3, "Voidwalker is a 1/3 Demon");
        GiveMana(p1, 10);
        var options = PlayOptions(p1, InHand(p1, TabletopRoleplayer));
        var targetIds = options.Where(t => t.Target != null).Select(t => t.Target.Id).Distinct().ToArray();
        Check(targetIds.Length == 1 && targetIds[0] == demon.Id,
            "only the friendly Demon is a legal target (not the non-Demon, enemy Demon or heroes)");
        Check(options.All(t => t.Target != null), "Tabletop Roleplayer requires a target");
        PlayCard(game, p1, InHand(p1, TabletopRoleplayer), demon, mana: 4);
        Check(demon.AttackDamage == 3 && demon.IsImmune, "friendly Demon got +2 Attack and Immune this turn (1 -> 3)");
        Check(yeti.AttackDamage == 4 && !yeti.IsImmune, "friendly non-Demon untouched");
        Check(enemyDemon.AttackDamage == 1 && enemyDemon.IsImmune == false, "enemy Demon untouched");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == TabletopRoleplayerMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added a 1/1 Mini costing (1)");
        PlayCard(game, p1, mini, demon, mana: 1);
        Check(demon.AttackDamage == 5 && demon.IsImmune, "Mini's Battlecry stacks another +2 Attack and Immune (3 -> 5)");
        Check(!p1.HandZone.Any(c => c.Card.Id == TabletopRoleplayerMini), "Mini generated no further copy");
        EndTurn(game, p1);
        Check(demon.AttackDamage == 1 && !demon.IsImmune, "both +2 Attack and Immune effects expired at end of turn");
    }

    // ------------------------------------------------------------------ TOY_877

    private static void WishUponAStarAllZones()
    {
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "CS2_029", "CS2_182" }).ToArray();
        var game = NewGame(p1Hand: new[] { WishUponAStar, "CS2_182" }, p1Deck: deck,
            p1Board: new[] { "CS2_120" }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        var croc = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var enemyYeti = game.Player2.BoardZone.Single();
        Check(p1.DeckZone.Count == 3, "setup: deck holds two Yetis and a Fireball");
        PlayCard(game, p1, InHand(p1, WishUponAStar), mana: 7);
        Check(croc.AttackDamage == 4 && croc.Health == 6, "friendly board Crocolisk got +2/+3 (2/3 -> 4/6)");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5, "enemy battlefield minion untouched");
        var handMinions = p1.HandZone.OfType<Minion>().ToArray();
        Check(handMinions.Length == 5 && handMinions.All(m => m.AttackDamage == 6 && m.BaseHealth == 8 && m.Health == 8),
            "all five minions in hand got +2/+3 (Yetis 4/5 -> 6/8)");
        var deckMinions = p1.DeckZone.OfType<Minion>().ToArray();
        Check(deckMinions.Length == 2 && deckMinions.All(m => m.AttackDamage == 6 && m.BaseHealth == 8 && m.Health == 8),
            "both minions in deck got +2/+3 (Yetis 4/5 -> 6/8)");
        Check(p1.DeckZone.OfType<Spell>().Single().Cost == 4, "the spell in deck is unchanged");
        var buffed = handMinions[0];
        PlayCard(game, p1, buffed, mana: 4);
        var played = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(played.AttackDamage == 6 && played.Health == 8, "a buffed hand minion plays as a 6/8");
    }

    // ------------------------------------------------------------------ TOY_037

    private static void HiddenObjectsDiscover()
    {
        var game = NewGame(p1Hand: new[] { HiddenObjects }, p1Class: CardClass.MAGE, seed: 127);
        var p1 = game.Player1;
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, HiddenObjects), mana: 2);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered Mage Secrets");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.SPELL && o.Card.IsSecret && o.Card.Class == CardClass.MAGE),
            "every offer is a Mage Secret");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct Secrets offered");
        int selected = p1.Choice.Choices[0];
        Answer(game, selected);
        game.AuraUpdate();
        Check(p1.Choice == null, "Discover resolved");
        var chosen = game.IdEntityDic[selected];
        Check(chosen.Zone == p1.HandZone && chosen.Card.IsSecret, "chosen Secret entered hand");
        Check(chosen.Cost == 1, "chosen Secret's Cost was set to (1)");
        Check(chosen.AppliedEnchantments.Any(e => e.Card.Id == FoundIt), "official Found it! actor attached");
        Check(p1.HandZone.Count == handBefore, "hand count unchanged (played one, added one)");
    }

    // ------------------------------------------------------------------ TOY_046

    private static void IncredibleValueDiscover()
    {
        var game = NewGame(p1Hand: new[] { IncredibleValue }, p1Class: CardClass.SHAMAN, seed: 131);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, IncredibleValue), mana: 3);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered 4-Cost minions");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 4), "every offer is a 4-Cost minion");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct minions offered");
        int index = Array.FindIndex(offers, o => !o.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && !o.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE)
            && !o.Card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_FOR_COMBO));
        Check(index >= 0, "at least one offered 4-Cost minion needs no target");
        int selected = p1.Choice.Choices[index];
        Answer(game, selected);
        var chosen = (Minion)game.IdEntityDic[selected];
        Check(chosen.Zone == p1.HandZone, "chosen minion entered hand");
        Check(chosen.Cost == 4, "Cost stays 4");
        Check(chosen.AttackDamage == 7 && chosen.BaseHealth == 7 && chosen.Health == 7, "Attack and Health were set to 7");
        Check(chosen.AppliedEnchantments.Any(e => e.Card.Id == FlameWreathed), "official Flame Wreathed actor attached");
        PlayCard(game, p1, chosen, mana: 4);
        var body = p1.BoardZone.Single(m => m.Card.Id == chosen.Card.Id);
        Check(body.AttackDamage == 7 && body.Health == 7, "the 7/7 body plays with those stats");
    }

    // ------------------------------------------------------------------ TOY_514

    private static void ThistleTeaSetDiscover()
    {
        var game = NewGame(p1Hand: new[] { ThistleTeaSet }, p1Class: CardClass.ROGUE, seed: 137);
        var p1 = game.Player1;
        var pool = Cards.RandomPool(game, PoolDestination.Hand, null, p1);
        string own = OfflineCardPools.ClassName(p1.HeroClass);
        var allowed = new HashSet<string>();
        for (int i = 0; i < pool.All.Count; i++)
            if (!pool.Members[i].Classes.Contains("NEUTRAL") && !pool.Members[i].Classes.Contains(own))
                allowed.Add(pool.All[i].Id);
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, ThistleTeaSet), mana: 2);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered spells from another class");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.SPELL && allowed.Contains(o.Card.Id)),
            "every offer is a spell that belongs to neither Rogue nor Neutral");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct spells offered");
        int selected = p1.Choice.Choices[0];
        string chosenId = game.IdEntityDic[selected].Card.Id;
        Answer(game, selected);
        var chosen = game.IdEntityDic[selected];
        Check(chosen.Zone == p1.HandZone && chosen.Card.Id == chosenId, "chosen spell entered hand");
        var copies = p1.HandZone.Where(c => c.Card.Id == chosenId).ToArray();
        Check(copies.Length == 2, "got the discovered spell and a copy of it");
        Check(copies.All(c => c.Card.Type == CardType.SPELL && c.Cost == chosen.Card.Cost), "both copies are normal spells");
        Check(p1.HandZone.Count == handBefore + 1, "hand count: played one, added two");
    }

    // ------------------------------------------------------------------ MIS_006

    private static void ToysnatchingGeistDiscover()
    {
        var game = NewGame(p1Hand: new[] { ToysnatchingGeist }, p1Class: CardClass.DEATHKNIGHT, seed: 139);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, ToysnatchingGeist), mana: 3);
        var body = p1.BoardZone.Single(m => m.Card.Id == ToysnatchingGeist);
        Check(body.AttackDamage == 2 && body.Health == 1, "Toysnatching Geist is a 2/1");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered Undead minions");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.UNDEAD)), "every offer is an Undead minion");
        int selected = p1.Choice.Choices[0];
        int baseCost = game.IdEntityDic[selected].Card.Cost;
        Answer(game, selected);
        var chosen = game.IdEntityDic[selected];
        Check(chosen.Zone == p1.HandZone, "chosen Undead entered hand");
        Check(chosen.Cost == Math.Max(0, baseCost - 2), "chosen Undead's Cost was reduced by the Geist's 2 Attack");
        var giant = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == ToysnatchingGeistGigantic);
        Check(giant != null && giant.Cost == 8 && giant.AttackDamage == 8 && giant.Health == 8,
            "Gigantify added the 8/8 Gigantic token costing (8)");
        PlayCard(game, p1, giant, mana: 8);
        Check(p1.BoardZone.Count(m => m.Card.Id == ToysnatchingGeist || m.Card.Id == ToysnatchingGeistGigantic) == 2,
            "the Gigantic Geist is on board");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Gigantic Battlecry opened a second Discover");
        var offers2 = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers2.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.UNDEAD)), "second Discover offers Undead");
        int selected2 = p1.Choice.Choices[0];
        int baseCost2 = game.IdEntityDic[selected2].Card.Cost;
        Answer(game, selected2);
        var chosen2 = game.IdEntityDic[selected2];
        Check(chosen2.Zone == p1.HandZone && chosen2.Cost == Math.Max(0, baseCost2 - 8),
            "Gigantic Geist reduced the chosen Undead's Cost by 8");
    }

    // ------------------------------------------------------------------ MIS_705 / MIS_104 / MIS_708

    private static void StandardizedPackCards()
    {
        var game = NewGame(p1Hand: new[] { StandardizedPack }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, StandardizedPack), mana: 1);
        var added = p1.HandZone.Where(c => c.Card.Type == CardType.MINION && c.Card.Taunt).ToArray();
        Check(added.Length == 5, "added 5 Taunt minions to hand");
        Check(added.All(c => TemporaryRules.IsTemporary(c)), "all five are Temporary");
        Check(p1.HandZone.Count == handBefore + 4, "hand: played one, added five");
        EndTurn(game, p1);
        Check(p1.HandZone.Count == handBefore - 1 && p1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "Temporary Taunt minions were discarded at end of turn");
    }

    private static void WildernessPackCards()
    {
        var game = NewGame(p1Hand: new[] { WildernessPack }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, WildernessPack), mana: 1);
        var added = p1.HandZone.Where(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.BEAST) &&
            c.Card.Id != "CS2_120" && c.Card.Id != "CS2_182").ToArray();
        // Opening Yetis are not Beasts; all Beasts in hand must be generated by the Pack.
        Check(added.Length == 5, "added 5 Beasts to hand");
        Check(added.All(c => TemporaryRules.IsTemporary(c)), "all five Beasts are Temporary");
        Check(p1.HandZone.Count == handBefore + 4, "hand: played one, added five");
    }

    private static void TwistedPackCards()
    {
        var game = NewGame(p1Hand: new[] { TwistedPack }, p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        var pool = Cards.RandomPool(game, PoolDestination.Hand, null, p1);
        string own = OfflineCardPools.ClassName(p1.HeroClass);
        var allowed = new HashSet<string>();
        for (int i = 0; i < pool.All.Count; i++)
            if (!pool.Members[i].Classes.Contains("NEUTRAL") && !pool.Members[i].Classes.Contains(own))
                allowed.Add(pool.All[i].Id);
        int handBefore = p1.HandZone.Count;
        PlayCard(game, p1, InHand(p1, TwistedPack), mana: 1);
        var added = p1.HandZone.Where(c => allowed.Contains(c.Card.Id)).ToArray();
        Check(added.Length == 5, "added 5 cards from other classes");
        Check(added.All(c => TemporaryRules.IsTemporary(c)), "all five are Temporary");
        Check(p1.HandZone.Count == handBefore + 4, "hand: played one, added five");
        EndTurn(game, p1);
        Check(p1.HandZone.Count == handBefore - 1 && p1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "Temporary other-class cards were discarded at end of turn");
    }

    // ------------------------------------------------------------------ TOY_387

    private static void ScaleReplicaDragons()
    {
        // Opening draws the four filler Yetis; the remaining deck is Coldarra Drake (6), Twilight Whelp (1), Azure Drake (5).
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "AT_008", "BRM_004", "EX1_284" }).ToArray();
        var game = NewGame(p1Hand: new[] { ScaleReplica }, p1Deck: deck, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3 && p1.HandZone.Count == 5, "setup: spell plus four Yetis; three Dragons in deck");
        PlayCard(game, p1, InHand(p1, ScaleReplica), mana: 2);
        Check(p1.HandZone.Count(c => c.Card.Id == "BRM_004") == 1, "drew the lowest Cost Dragon (Twilight Whelp, 1)");
        Check(p1.HandZone.Count(c => c.Card.Id == "AT_008") == 1, "drew the highest Cost Dragon (Coldarra Drake, 6)");
        Check(p1.HandZone.Count(c => c.Card.Id == "EX1_284") == 0, "the middle 5-Cost Dragon was not drawn");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "EX1_284", "Azure Drake remains in deck");
        Check(p1.HandZone.Count == 6, "hand: played one, drew two");

        var one = NewGame(p1Hand: new[] { ScaleReplica },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "EX1_284" }).ToArray(), p1Class: CardClass.PRIEST);
        PlayCard(one, one.Player1, InHand(one.Player1, ScaleReplica), mana: 2);
        Check(one.Player1.HandZone.Count(c => c.Card.Id == "EX1_284") == 1 && one.Player1.DeckZone.Count == 0,
            "a lone Dragon is drawn once");

        var tied = NewGame(p1Hand: new[] { ScaleReplica },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "AT_008", "AT_008", "BRM_004" }).ToArray(), p1Class: CardClass.PRIEST);
        PlayCard(tied, tied.Player1, InHand(tied.Player1, ScaleReplica), mana: 2);
        Check(tied.Player1.HandZone.Count(c => c.Card.Id == "AT_008") == 1 &&
              tied.Player1.HandZone.Any(c => c.Card.Id == "BRM_004"), "one of two tied highest Dragons is drawn with the lowest");
        Check(tied.Player1.DeckZone.Count == 1 && tied.Player1.DeckZone.Single().Card.Id == "AT_008",
            "the other tied Coldarra Drake remains in deck");
    }

    // ------------------------------------------------------------------ TOY_517

    private static void PluckyPaintfinRush()
    {
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "TOY_356", "CS2_120" }).ToArray();
        var game = NewGame(p1Hand: new[] { PluckyPaintfin }, p1Deck: deck);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3, "setup: non-Rush Yeti, Rush Toyrannosaurus and Crocolisk remain in deck");
        PlayCard(game, p1, InHand(p1, PluckyPaintfin), mana: 3);
        var body = p1.BoardZone.Single(m => m.Card.Id == PluckyPaintfin);
        Check(body.Poisonous && body.AttackDamage == 2 && body.Health == 3, "Plucky Paintfin is a 2/3 with Poisonous");
        Check(p1.HandZone.Any(c => c.Card.Id == "TOY_356"), "drew the Rush minion (Toyrannosaurus)");
        Check(p1.HandZone.Count == 5, "opening Yetis plus the drawn Rush minion");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.All(c => c.Card.Id != "TOY_356"), "only the Rush minion left the deck");

        var none = NewGame(p1Hand: new[] { PluckyPaintfin },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_182" }).ToArray());
        PlayCard(none, none.Player1, InHand(none.Player1, PluckyPaintfin), mana: 3);
        Check(none.Player1.HandZone.Count == 4 && none.Player1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "with no Rush minion in deck nothing is drawn");
        Check(none.Player1.DeckZone.Count == 1, "deck unchanged");
    }

    // ------------------------------------------------------------------ TOY_391

    private static void CaricatureArtistMustache()
    {
        string[] deck = Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "EX1_284", "CS2_029" }).ToArray();
        var game = NewGame(p1Hand: new[] { CaricatureArtist }, p1Deck: deck);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, CaricatureArtist), mana: 4);
        var drake = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "EX1_284");
        Check(drake != null && drake.AttackDamage == 4 && drake.Health == 5, "drew the 5-Cost Azure Drake (4/5) without stat changes");
        Check(drake.AppliedEnchantments.Any(e => e.Card.Id == Caricature), "it received the cosmetic Caricature enchantment");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182") && p1.DeckZone.Any(c => c.Card.Id == "CS2_029"),
            "the 4-Cost Yeti and the spell stayed in deck");
        Check(p1.HandZone.Count == 5 && p1.HandZone.Count(c => c.Card.Id == "CS2_182") == 4, "hand: four Yetis plus the drawn Drake");
    }

    // ------------------------------------------------------------------ TOY_530

    private static void PlayhouseGiantCost()
    {
        var game = NewGame(p1Hand: new[] { PlayhouseGiant });
        var p1 = game.Player1;
        game.AuraUpdate();
        var giant = InHand(p1, PlayhouseGiant);
        int drawn = game.HistoryFacts.Query.HandEntries().Count(f => f.ControllerId == p1.Id
            && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw));
        Check(drawn == 4, "setup: four cards drawn this game (opening/turn draw), got " + drawn);
        Check(giant.Cost == 25 - drawn, "costs (1) less per drawn card (" + giant.Cost + " after " + drawn + " draws)");
        Generic.Draw(p1);
        game.AuraUpdate();
        Check(giant.Cost == 24 - drawn, "one more draw lowers the Cost by (1)");
        new DrawTask(3).Process(game, p1, p1.Hero, p1.Hero, new TaskStack());
        game.AuraUpdate();
        Check(giant.Cost == 21 - drawn, "three more draws lower the Cost by (3)");
        PlayToHand(p1, "CS2_182");
        game.AuraUpdate();
        Check(giant.Cost == 21 - drawn, "a card added to hand without drawing does not discount");
        GiveMana(p1, giant.Cost);
        PlayCard(game, p1, giant);
        var body = p1.BoardZone.Single(m => m.Card.Id == PlayhouseGiant);
        Check(body.AttackDamage == 8 && body.Health == 8, "played at the discounted cost as an 8/8");
    }

    // ------------------------------------------------------------------ TOY_883

    private static void TableFlipCostAndAoe()
    {
        var game = NewGame(p1Hand: new[] { TableFlip, "CS2_182", "CS2_182", "CS2_029" },
            p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var flip = InHand(p1, TableFlip);
        Check(p1.HandZone.Count == 8, "setup: Table Flip plus seven other cards in hand");
        game.AuraUpdate();
        Check(flip.Cost == 3, "costs (1) less for each of the 7 other cards in hand (10 -> 3)");
        var yetis = p2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        PlayCard(game, p1, flip, mana: 3);
        Check(yetis.All(m => m.Health == 2), "dealt 3 to every enemy minion (Yetis 4/5 -> 4/2)");
        Check(p2.Hero.Health == 30 && p1.BoardZone.Count == 0, "no hero or friendly minion was damaged");

        var few = NewGame(p1Hand: new[] { TableFlip }, p1Class: CardClass.WARLOCK);
        few.AuraUpdate();
        Check(InHand(few.Player1, TableFlip).Cost == 6, "with 4 other cards in hand it costs 6");

        var spell = NewGame(p1Hand: new[] { TableFlip }, p1Board: new[] { "CS2_142" },
            p2Board: new[] { "CS2_182" }, p1Class: CardClass.WARLOCK);
        var q = spell.Player1;
        spell.AuraUpdate();
        Check(InHand(q, TableFlip).Cost == 6, "board Spell Damage does not change the hand-size cost");
        PlayCard(spell, q, InHand(q, TableFlip), mana: 6);
        Check(spell.Player2.BoardZone.Single().Health == 1, "Spell Damage +1 turns 3 into 4 damage (Yeti 5 -> 1)");
    }

    // ------------------------------------------------------------------ MIS_918

    private static void FlickeringLightbotCost()
    {
        var game = NewGame(p1Hand: new[] { FlickeringLightbot, "CS2_087", "CS2_087", "CS2_087" },
            p1Board: new[] { "CS2_182" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var yeti = p1.BoardZone.Single();
        var lightbot = InHand(p1, FlickeringLightbot);
        game.AuraUpdate();
        Check(lightbot.Cost == 5, "no Holy spell cast yet: costs 5");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_087"), yeti, mana: 1);
        game.AuraUpdate();
        Check(lightbot.Cost == 4, "one Holy spell cast: costs 4");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_087"), yeti, mana: 1);
        game.AuraUpdate();
        Check(lightbot.Cost == 3, "two Holy spells cast: costs 3");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_087"), yeti, mana: 1);
        game.AuraUpdate();
        Check(lightbot.Cost == 2, "three Holy spells cast: costs 2");
        PlayCard(game, p1, lightbot, mana: 2);
        Check(p1.BoardZone.Single(m => m.Card.Id == FlickeringLightbot).AttackDamage == 3, "Flickering Lightbot is a 3/3");
        var giant = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == FlickeringLightbotGigantic);
        Check(giant != null && giant.AttackDamage == 8 && giant.Health == 8, "Gigantify added the 8/8 Gigantic token");
        game.AuraUpdate();
        Check(giant.Cost == 5, "Gigantic Lightbot costs 8 - 3 = 5");
    }

    // ------------------------------------------------------------------ MIS_911

    private static void GibberingRejectAttacks()
    {
        var game = NewGame(p1Hand: new[] { GibberingReject, "TOY_641" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, "TOY_641"), mana: 4);
        PlayCard(game, p1, InHand(p1, GibberingReject), mana: 4);
        Check(p1.BoardZone.Count(m => m.Card.Id == GibberingReject) == 1, "one Gibbering Reject on board");
        Check(p1.Hero.Weapon != null && p1.Hero.Weapon.Card.Id == "TOY_641", "weapon equipped for hero attacks");
        HeroAttack(game, p1, p2.Hero);
        var rejects = p1.BoardZone.Where(m => m.Card.Id == GibberingReject).ToArray();
        Check(rejects.Length == 2 && rejects.All(m => m.AttackDamage == 3 && m.Health == 3),
            "after hero attack another 3/3 Gibbering Reject was summoned");
        Check(p2.Hero.Health == 27, "weapon dealt 3");
        EndTurn(game, p1);
        EndTurn(game, p2);
        HeroAttack(game, p1, p2.Hero);
        Check(p1.BoardZone.Count(m => m.Card.Id == GibberingReject) == 4,
            "second hero attack: both existing Rejects each summoned another (4 total)");
        Check(p2.Hero.Health == 24, "weapon dealt 3 again");
    }

    // ------------------------------------------------------------------ MIS_308 / MIS_711

    private static void ExplodineerBomb()
    {
        var game = NewGame(p1Board: new[] { Explodineer });
        var p1 = game.Player1;
        var p2 = game.Player2;
        var miner = p1.BoardZone.Single();
        Check(miner.AttackDamage == 2 && miner.Health == 4, "Explodineer is a 2/4");
        int deckBefore = p2.DeckZone.Count;
        EndTurn(game, p1);
        var bomb = p2.DeckZone.FirstOrDefault(c => c.Card.Id == Bomb);
        if (bomb != null)
        {
            Check(p2.Hero.Health == 30 && p2.DeckZone.Count == deckBefore,
                "end of turn shuffled one Bomb into the opponent's deck");
            Check(bomb.Card.Name == "Bomb", "the shuffled card is a Bomb");
            Generic.Draw(p2, bomb);
        }
        else
        {
            Check(p2.Hero.Health == 25 && p2.DeckZone.Count == deckBefore - 1,
                "the freshly shuffled Bomb was drawn on the opponent's turn start");
        }
        Check(p2.Hero.Health == 25, "drawing the Bomb exploded for 5 damage to the opponent hero");
        Check(!p2.DeckZone.Any(c => c.Card.Id == Bomb), "the Bomb left the deck after exploding");
    }

    private static void SafetyExpertBombs()
    {
        var game = NewGame(p1Board: new[] { SafetyExpert }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var expert = p1.BoardZone.Single();
        Check(expert.IsRush && expert.AttackDamage == 8 && expert.Health == 8, "Safety Expert is an 8/8 with Rush");
        int before = p2.DeckZone.Count;
        Kill(game, expert);
        Check(p2.DeckZone.Count == before + 3 && p2.DeckZone.Count(c => c.Card.Id == Bomb) == 3,
            "Deathrattle shuffled three Bombs into the opponent's deck");
        var bomb = p2.DeckZone.First(c => c.Card.Id == Bomb);
        Generic.Draw(p2, bomb);
        Check(p2.Hero.Health == 25, "drawing one of the Bombs explodes for 5 damage");
        Check(p2.DeckZone.Count(c => c.Card.Id == Bomb) == 2, "two Bombs remain in the opponent's deck");
    }

    // ------------------------------------------------------------------ MIS_100

    private static void HelmOfHumiliationSwap()
    {
        var game = NewGame(p1Hand: new[] { HelmOfHumiliation }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.DEATHKNIGHT, seed: 149);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var target = p2.BoardZone.First();
        PlayCard(game, p1, InHand(p1, HelmOfHumiliation), target, mana: 4);
        Check(p2.BoardZone.Count == 1 && target.Zone != p2.BoardZone, "the targeted 4/5 Yeti got -5/-5 and died");
        var handYetis = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(handYetis.Length == 4, "four Yetis remain in hand");
        Check(handYetis.Count(m => m.AttackDamage == 9 && m.BaseHealth == 10 && m.Health == 10) == 1,
            "exactly one random minion in hand got +5/+5 (4/5 -> 9/10)");
        Check(handYetis.Count(m => m.AttackDamage == 4 && m.BaseHealth == 5) == 3, "the other hand minions are untouched");
        Check(p2.Hero.Health == 30 && p1.BoardZone.Count == 0, "nothing else changed");

        var noMinion = NewGame(p1Hand: new[] { HelmOfHumiliation }, p1Deck: Repeat("CS2_029", 10),
            p1Class: CardClass.DEATHKNIGHT, p2Board: new[] { "CS2_182" });
        var q = noMinion.Player1;
        PlayCard(noMinion, q, InHand(q, HelmOfHumiliation), noMinion.Player2.BoardZone.Single(), mana: 4);
        Check(noMinion.Player2.BoardZone.Count == 0, "target died with no minion in hand");
        Check(q.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Cost == 4), "no hand card was changed");
    }

    // ------------------------------------------------------------------ TOY_821

    private static void RambunctiousStuffyReborn()
    {
        var game = NewGame(p1Hand: new[] { RambunctiousStuffy, "CS2_024", "CS2_029" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, RambunctiousStuffy), mana: 3);
        var body = p1.BoardZone.Single(m => m.Card.Id == RambunctiousStuffy);
        Check(body.IsRush && body.AttackDamage == 4 && body.Health == 2 && body.Card.IsRace(Race.UNDEAD),
            "Rambunctious Stuffy is a 4/2 Undead with Rush");
        Check(body[GameTag.REBORN] == 0, "no Reborn before a Frost spell");
        PlayCard(game, p1, InHand(p1, "CS2_024"), p2.Hero, mana: 2);
        Check(p2.Hero.Health == 27 && p2.Hero[GameTag.FROZEN] == 1, "Frostbolt dealt 3 and froze the enemy hero");
        Check(body[GameTag.REBORN] == 1, "casting a Frost spell granted Reborn");
        Kill(game, body);
        var reborn = p1.BoardZone.SingleOrDefault(m => m.Card.Id == RambunctiousStuffy);
        Check(reborn != null && reborn.AttackDamage == 4 && reborn.Health == 1, "Reborn resummoned it with 1 Health");
        Check(reborn == null || !ReferenceEquals(reborn, body), "Reborn created a fresh body");

        var nonFrost = NewGame(p1Hand: new[] { RambunctiousStuffy, "CS2_029" }, p1Class: CardClass.MAGE);
        PlayCard(nonFrost, nonFrost.Player1, InHand(nonFrost.Player1, RambunctiousStuffy), mana: 3);
        var plain = nonFrost.Player1.BoardZone.Single(m => m.Card.Id == RambunctiousStuffy);
        PlayCard(nonFrost, nonFrost.Player1, InHand(nonFrost.Player1, "CS2_029"), nonFrost.Player2.Hero, mana: 4);
        Check(plain[GameTag.REBORN] == 0, "a Fire spell does not grant Reborn");
    }

    // ------------------------------------------------------------------ TOY_886

    private static void EndgameDemon()
    {
        var game = NewGame(p1Hand: new[] { Endgame }, p1Board: new[] { "CS2_065", "EX1_310" }, p1Class: CardClass.WARLOCK);
        var p1 = game.Player1;
        var voidwalker = p1.BoardZone.Single(m => m.Card.Id == "CS2_065");
        var doomguard = p1.BoardZone.Single(m => m.Card.Id == "EX1_310");
        Kill(game, voidwalker);
        Kill(game, doomguard);
        Check(p1.BoardZone.Count == 0, "both Demons died");
        PlayCard(game, p1, InHand(p1, Endgame), mana: 2);
        var back = p1.BoardZone.SingleOrDefault();
        Check(back != null && back.Card.Id == "EX1_310" && back.AttackDamage == 5 && back.Health == 7,
            "resurrected the last Demon that died (Doomguard 5/7)");
        Check(p1.BoardZone.Count == 1, "only the last Demon returned");

        var none = NewGame(p1Hand: new[] { Endgame }, p1Class: CardClass.WARLOCK);
        PlayCard(none, none.Player1, InHand(none.Player1, Endgame), mana: 2);
        Check(none.Player1.BoardZone.Count == 0, "no Demon died: nothing is resurrected");
    }

    // ------------------------------------------------------------------ TOY_804

    private static void WoodlandWondersBeetles()
    {
        var game = NewGame(p1Hand: new[] { WoodlandWonders }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        game.AuraUpdate();
        Check(InHand(p1, WoodlandWonders).Cost == 5, "without Spell Damage Woodland Wonders costs 5");
        PlayCard(game, p1, InHand(p1, WoodlandWonders), mana: 5);
        var beetles = p1.BoardZone.Where(m => m.Card.Id == GroveBeetle).ToArray();
        Check(beetles.Length == 2 && beetles.All(b => b.AttackDamage == 2 && b.Health == 5 && b.HasTaunt && b.Card.Name == "Grove Beetle"),
            "summoned two 2/5 Grove Beetles with Taunt");

        var cheap = NewGame(p1Hand: new[] { WoodlandWonders }, p1Board: new[] { "CS2_142" }, p1Class: CardClass.DRUID);
        var q = cheap.Player1;
        cheap.AuraUpdate();
        Check(InHand(q, WoodlandWonders).Cost == 2, "with Spell Damage +1 it costs (3) less (5 -> 2)");
        PlayCard(cheap, q, InHand(q, WoodlandWonders), mana: 2);
        Check(q.BoardZone.Count(m => m.Card.Id == GroveBeetle) == 2, "played for 2 mana and summoned two Beetles");
    }

    // ------------------------------------------------------------------ TOY_805

    private static void EnsmallenDeckDebuff()
    {
        string[] deck = Repeat("CS2_182", 8).Concat(new[] { "CS2_182", "CS2_029", "EX1_284" }).ToArray();
        var game = NewGame(p1Hand: new[] { Ensmallen }, p1Deck: deck, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 7 && p1.DeckZone.OfType<Minion>().Count() == 6, "setup: six minions and a spell in deck");
        var handYetis = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(handYetis.Length == 4, "four Yetis in hand before Ensmallen");
        PlayCard(game, p1, InHand(p1, Ensmallen), mana: 3);
        var deckMinions = p1.DeckZone.OfType<Minion>().ToArray();
        var deckYetis = deckMinions.Where(m => m.Card.Id == "CS2_182").ToArray();
        var azure = deckMinions.SingleOrDefault(m => m.Card.Id == "EX1_284");
        Check(deckYetis.Length == 5 && deckYetis.All(m => m.AttackDamage == 3 && m.BaseHealth == 5 && m.Cost == 3),
            "deck Yetis became 3/5 costing (3)");
        Check(azure != null && azure.AttackDamage == 3 && azure.BaseHealth == 5 && azure.Cost == 4,
            "deck Azure Drake became 3/5 costing (4)");
        Check(deckMinions.All(m => m.AppliedEnchantments.Any(e => e.Card.Id == Ensmallened)), "Ensmallened actor attached to each deck minion");
        Check(p1.DeckZone.OfType<Spell>().Single().Cost == 4, "spell in deck untouched");
        Check(handYetis.All(m => m.AttackDamage == 4 && m.BaseHealth == 5 && m.Cost == 4), "hand minions untouched");
        var yeti = deckYetis[0];
        Generic.Draw(p1, yeti);
        game.AuraUpdate();
        Check(yeti.Zone == p1.HandZone && yeti.Cost == 3 && yeti.AttackDamage == 3 && yeti.BaseHealth == 5,
            "drawn Ensmallened Yeti keeps -1 Attack and reduced Cost");
        PlayCard(game, p1, yeti, mana: 3);
        var body = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(body.AttackDamage == 3 && body.Health == 5, "played Ensmallened Yeti is a 3/5");
    }

    // ------------------------------------------------------------------ TOY_813

    private static void ToyCaptainTarimStats()
    {
        var game = NewGame(p1Hand: new[] { ToyCaptainTarim }, p1Board: new[] { "CS2_182" },
            p2Board: new[] { "CS2_120" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p1.BoardZone.Single();
        var croc = p2.BoardZone.Single();
        GiveMana(p1, 10);
        var tarim = InHand(p1, ToyCaptainTarim);
        var targets = PlayOptions(p1, tarim).Select(t => t.Target).Where(t => t != null)
            .GroupBy(t => t.Id).Select(group => group.First()).ToArray();
        Check(targets.Length == 2 && targets.Any(t => t.Id == yeti.Id) && targets.Any(t => t.Id == croc.Id),
            "any minion (friendly or enemy) is a legal target");
        PlayCard(game, p1, tarim, croc, mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == ToyCaptainTarim);
        Check(body.HasTaunt && body.AttackDamage == 3 && body.Health == 7, "Toy Captain Tarim is a 3/7 with Taunt");
        Check(croc.AttackDamage == 3 && croc.Health == 7, "targeted enemy Crocolisk had its stats set to 3/7");
        Check(croc.AppliedEnchantments.Any(e => e.Card.Id == Toytanic), "official Toytanic actor attached");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == ToyCaptainTarimMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1 && mini.HasTaunt,
            "Miniaturize added a 1/1 Taunt Mini costing (1)");
        PlayCard(game, p1, mini, yeti, mana: 1);
        Check(yeti.AttackDamage == 1 && yeti.Health == 1, "Mini's Battlecry set the friendly 4/5 Yeti to 1/1");
        var miniBody = p1.BoardZone.Single(m => m.Card.Id == ToyCaptainTarimMini);
        Check(miniBody.AttackDamage == 1 && miniBody.Health == 1 && miniBody.HasTaunt && p1.BoardZone.Count == 3,
            "Mini token is on board as a 1/1 with Taunt (Yeti + Tarim + Mini)");
    }

    // ------------------------------------------------------------------ TOY_508

    private static void PopUpBookFrogs()
    {
        var game = NewGame(p1Hand: new[] { PopUpBook }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var book = InHand(p1, PopUpBook);
        var yeti = p2.BoardZone.Single();
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, book).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(yeti.Id) && targets.Contains(p2.Hero.Id), "any character is a legal target");
        PlayCard(game, p1, book, yeti, mana: 1);
        Check(yeti.Health == 3, "dealt 2 damage to the targeted Yeti (5 -> 3)");
        var frogs = p1.BoardZone.Where(m => m.Card.Id == HexFrog).ToArray();
        Check(frogs.Length == 2 && frogs.All(f => f.Card.Name == "Frog" && f.AttackDamage == 0 && f.Health == 1 && f.HasTaunt),
            "summoned two 0/1 Frogs with Taunt");
    }

    // ------------------------------------------------------------------ MIS_709

    private static void HolyGlowsticksDiscount()
    {
        var game = NewGame(p1Hand: new[] { HolyGlowsticks, "CS2_087" }, p1Board: new[] { "CS2_182" },
            p2Board: new[] { "CS2_182" }, p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var ownYeti = p1.BoardZone.Single();
        var enemyYeti = p2.BoardZone.Single();
        var sticks = InHand(p1, HolyGlowsticks);
        game.AuraUpdate();
        Check(sticks.Cost == 4, "without a Holy spell this turn Glowsticks costs 4");
        PlayCard(game, p1, InHand(p1, "CS2_087"), ownYeti, mana: 1);
        game.AuraUpdate();
        Check(sticks.Cost == 1, "after casting a Holy spell this turn it costs (1)");
        DamageHero(game, p1, 10);
        Check(p1.Hero.Health == 20, "own hero at 20 before Glowsticks");
        PlayCard(game, p1, sticks, enemyYeti, mana: 1);
        Check(enemyYeti.Health == 1, "dealt 4 damage to the enemy Yeti (5 -> 1)");
        Check(p1.Hero.Health == 24, "Lifesteal healed own hero for 4");
        Check(p2.Hero.Health == 30, "enemy hero untouched");

        var plain = NewGame(p1Hand: new[] { HolyGlowsticks }, p1Deck: Repeat("CS2_182", 20),
            p2Board: new[] { "CS2_182" }, p1Class: CardClass.PALADIN);
        var q = plain.Player1;
        plain.AuraUpdate();
        Check(InHand(q, HolyGlowsticks).Cost == 4, "no Holy spell cast: still costs 4");
        var target = plain.Player2.BoardZone.Single();
        PlayCard(plain, q, InHand(q, HolyGlowsticks), target, mana: 4);
        Check(target.Health == 1 && plain.Player2.Hero.Health == 30, "played for 4 at full cost and dealt 4 to the minion");
    }

    // ------------------------------------------------------------------ TOY_906

    private static void BotfaceMinis()
    {
        var game = NewGame(p1Board: new[] { Botface }, p1Class: CardClass.WARRIOR, seed: 151);
        var p1 = game.Player1;
        var botface = p1.BoardZone.Single();
        Check(botface.HasTaunt && botface.AttackDamage == 4 && botface.Health == 12, "Botface is a 4/12 with Taunt");
        int handBefore = p1.HandZone.Count;
        new DamageTask(1, EntityType.TARGET).Process(game, p1, p1.Hero, botface, new TaskStack());
        game.ProcessTasks();
        Check(botface.Health == 11, "Botface took 1 damage");
        var minis = p1.HandZone.Where(c => c.Card[(GameTag)3319] == 1).ToArray();
        Check(minis.Length == 2, "taking damage added two Mini cards to hand");
        Check(minis.All(m => m.Card.Implemented && m.Zone == p1.HandZone), "both Minis are implemented cards in hand");
        Check(p1.HandZone.Count == handBefore + 2, "exactly two cards were added");
    }

    // ------------------------------------------------------------------ TOY_371

    private static void ManufacturingErrorDraw()
    {
        var noMinions = NewGame(p1Hand: new[] { ManufacturingErrorCard }, p1Deck: Repeat("CS2_029", 10),
            p1Class: CardClass.MAGE, seed: 157);
        var p1 = noMinions.Player1;
        Check(p1.DeckZone.Count == 6 && p1.DeckZone.All(c => c.Card.Type == CardType.SPELL), "setup: six spells in deck, no minions");
        PlayCard(noMinions, p1, InHand(p1, ManufacturingErrorCard), mana: 5);
        var balls = p1.HandZone.Where(c => c.Card.Id == "CS2_029").ToArray();
        Check(balls.Length == 7, "opening four Fireballs plus three drawn");
        Check(balls.Count(b => b.Cost == 1) == 3, "the three drawn cards cost (3) less (4 -> 1)");
        Check(balls.Count(b => b.Cost == 4) == 4, "the opening four cards keep their normal cost");
        Check(p1.DeckZone.Count == 3, "three cards left the deck");

        var withMinions = NewGame(p1Hand: new[] { ManufacturingErrorCard }, p1Class: CardClass.MAGE);
        var q = withMinions.Player1;
        PlayCard(withMinions, q, InHand(q, ManufacturingErrorCard), mana: 5);
        Check(q.HandZone.Count == 7 && q.HandZone.All(c => c.Cost == 4),
            "with minions still in deck the drawn cards keep their normal cost");
    }

    // ------------------------------------------------------------------ TOY_377

    private static void FrostLichCrossStitchSummon()
    {
        var game = NewGame(p1Hand: new[] { FrostLichCrossStitch }, p2Board: new[] { "CS2_118", "CS2_182" },
            p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var rager = p2.BoardZone.Single(m => m.Card.Id == "CS2_118");
        var yeti = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var spell = InHand(p1, FrostLichCrossStitch);
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, spell).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(rager.Id) && targets.Contains(yeti.Id) && targets.Contains(p2.Hero.Id),
            "any character (minion or hero) is a legal target");
        PlayCard(game, p1, spell, rager, mana: 4);
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == "CS2_182", "3 damage killed the 5/1 Magma Rager");
        var water = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_033");
        Check(water != null && water.AttackDamage == 3 && water.Health == 6 && water.Card.Name == "Water Elemental",
            "summoned a 3/6 Water Elemental for the caster");
        Check(water.Card[GameTag.FREEZE] == 1, "the Water Elemental has the printed FREEZE ability");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "heroes untouched");
        EndTurn(game, p1);
        EndTurn(game, p2);
        var attack = p1.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && task.Source?.Id == water.Id && task.Target?.Id == yeti.Id);
        Check(attack != null && game.Process(attack), "Water Elemental attack accepted on the next turn");
        Check(yeti[GameTag.FROZEN] == 1, "damage from the Water Elemental froze the Yeti");

        var survive = NewGame(p1Hand: new[] { FrostLichCrossStitch }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.MAGE);
        var q = survive.Player1;
        var enemy = survive.Player2;
        var target = enemy.BoardZone.Single();
        PlayCard(survive, q, InHand(q, FrostLichCrossStitch), target, mana: 4);
        Check(target.Health == 2 && q.BoardZone.Count == 0, "non-lethal 3 damage summons no Water Elemental");

        var heroGame = NewGame(p1Hand: new[] { FrostLichCrossStitch }, p1Class: CardClass.MAGE);
        var r = heroGame.Player1;
        var opp = heroGame.Player2;
        PlayCard(heroGame, r, InHand(r, FrostLichCrossStitch), opp.Hero, mana: 4);
        Check(opp.Hero.Health == 27 && r.BoardZone.Count == 0, "hitting the enemy hero deals 3 and summons nothing");
    }

    // ------------------------------------------------------------------ TOY_602

    private static void ChemicalSpillHighest()
    {
        var game = NewGame(p1Hand: new[] { ChemicalSpill, "EX1_310", "CS2_182", "CS2_120" }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        Check(p1.HandZone.Count == 8, "setup: spell, Doomguard (5), Yeti (4), Croc (2) and four opening Yetis");
        PlayCard(game, p1, InHand(p1, ChemicalSpill), mana: 6);
        var body = p1.BoardZone.SingleOrDefault();
        Check(body != null && body.Card.Id == "EX1_310", "the highest Cost minion in hand (Doomguard, 5) was summoned");
        Check(body.AttackDamage == 5 && body.Health == 2, "it then took 5 damage (5/7 -> 5/2)");
        Check(body.Zone == p1.BoardZone && body.Controller == p1, "summoned on the caster's board");
        Check(p1.HandZone.Count == 6 && !p1.HandZone.Any(c => c.Card.Id == "EX1_310"), "Doomguard left the hand; spell and six others remain");
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_182") == 5 && p1.HandZone.Any(c => c.Card.Id == "CS2_120"),
            "the lower-Cost minions stayed in hand");
    }

    // ------------------------------------------------------------------ TOY_506

    private static void OnceUponATimeRaces()
    {
        var game = NewGame(p1Hand: new[] { OnceUponATime }, p1Class: CardClass.SHAMAN, seed: 163);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, OnceUponATime), mana: 6);
        var board = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(board.Length == 4, "summoned four minions");
        Check(board.All(m => m.Card.Cost == 3 && m.Card.Type == CardType.MINION && m.Controller == p1 && m.Card.Implemented),
            "each summoned minion is an implemented 3-Cost minion");
        foreach (var race in new[] { Race.BEAST, Race.DRAGON, Race.ELEMENTAL, Race.MURLOC })
            Check(board.Count(m => m.Card.IsRace(race)) >= 1, "summoned a " + race + " minion");

        var full = NewGame(p1Hand: new[] { OnceUponATime }, p1Board: Repeat("CS2_182", 5), p1Class: CardClass.SHAMAN);
        var q = full.Player1;
        PlayCard(full, q, InHand(q, OnceUponATime), mana: 6);
        Check(q.BoardZone.Count == 7, "board filled to the cap");
        Check(q.BoardZone.Count(m => m.Card.Cost == 3) == 2, "only two of the four minions could fit");
    }

    // ------------------------------------------------------------------ TOY_714

    private static void FlyOffTheShelvesDragons()
    {
        var game = NewGame(p1Hand: new[] { FlyOffTheShelves, "EX1_284", "AT_008" },
            p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yetis = p2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(p1.HandZone.OfType<Minion>().Count(m => m.Card.IsRace(Race.DRAGON)) == 2, "holding two Dragons");
        PlayCard(game, p1, InHand(p1, FlyOffTheShelves), mana: 3);
        Check(yetis.All(m => m.Health == 2), "with two held Dragons the 1 damage repeated three times (Yetis 5 -> 2)");
        Check(p2.Hero.Health == 30 && p1.BoardZone.Count == 0, "enemy hero and own board untouched");

        var none = NewGame(p1Hand: new[] { FlyOffTheShelves }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.PRIEST);
        PlayCard(none, none.Player1, InHand(none.Player1, FlyOffTheShelves), mana: 3);
        Check(none.Player2.BoardZone.Single().Health == 4, "holding no Dragons: the damage happens only once (Yeti 5 -> 4)");
    }

    // ------------------------------------------------------------------ MIS_903

    private static void DubiousPurchaseCombo()
    {
        var game = NewGame(p1Hand: new[] { DubiousPurchase }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.ROGUE, seed: 167);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 5, "setup: spell plus four opening Yetis");
        PlayCard(game, p1, InHand(p1, DubiousPurchase), mana: 4);
        Check(p1.HandZone.Count == 7, "drew 3 cards");
        Check(p2.BoardZone.Count == 2, "without Combo no enemy minion was destroyed");

        var combo = NewGame(p1Hand: new[] { DubiousPurchase, "GAME_005" }, p2Board: new[] { "CS2_182", "CS2_120" },
            p1Class: CardClass.ROGUE, seed: 173);
        var q = combo.Player1;
        var opp = combo.Player2;
        Check(q.HandZone.Count == 6, "setup: Combo spell, Coin and four opening Yetis");
        PlayCard(combo, q, InHand(q, "GAME_005"), mana: 0);
        PlayCard(combo, q, InHand(q, DubiousPurchase), mana: 4);
        Check(q.HandZone.Count == 7, "Combo drew 3 cards");
        Check(opp.BoardZone.Count == 1, "Combo destroyed one random enemy minion");
        var remaining = opp.BoardZone.Single();
        Check(remaining.Card.Id == "CS2_182" || remaining.Card.Id == "CS2_120", "the survivor is one of the two original minions");
        Check(q.BoardZone.Count == 0, "own board untouched");
    }

    // ------------------------------------------------------------------ MIS_302

    private static void BuyOneGetOneFreezeCopy()
    {
        var game = NewGame(p1Hand: new[] { BuyOneGetOneFreeze }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p2.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, BuyOneGetOneFreeze), yeti, mana: 3);
        Check(yeti[GameTag.FROZEN] == 1, "the targeted enemy minion was Frozen");
        var copy = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null && copy.AttackDamage == 4 && copy.Health == 5, "a 4/5 copy of the Yeti was summoned for the caster");
        Check(copy[GameTag.FROZEN] == 1, "the summoned copy is Frozen");
        Check(copy.Controller == p1 && p2.BoardZone.Count == 1 && p2.BoardZone[0] == yeti,
            "the original stays on the enemy board and the copy is on the caster's board");

        var own = NewGame(p1Hand: new[] { BuyOneGetOneFreeze }, p1Board: new[] { "CS2_120" }, p1Class: CardClass.MAGE);
        var q = own.Player1;
        var croc = q.BoardZone.Single();
        PlayCard(own, q, InHand(q, BuyOneGetOneFreeze), croc, mana: 3);
        Check(croc[GameTag.FROZEN] == 1, "a friendly minion may also be targeted and frozen");
        Check(q.BoardZone.Count == 2 && q.BoardZone.All(m => m.Card.Id == "CS2_120" && m[GameTag.FROZEN] == 1),
            "the friendly Crocolisk was copied as another Frozen 2/3");
    }

    // ------------------------------------------------------------------ TOY_827

    private static void ShamblingZombietankCorpses()
    {
        var game = NewGame(p1Hand: new[] { ShamblingZombietank }, p1Class: CardClass.DEATHKNIGHT);
        var p1 = game.Player1;
        CorpseRules.Gain(p1, 5);
        Check(CorpseRules.Available(p1) == 5, "five Corpses available");
        PlayCard(game, p1, InHand(p1, ShamblingZombietank), mana: 2);
        var tanks = p1.BoardZone.Where(m => m.Card.Id == ShamblingZombietank).ToArray();
        Check(tanks.Length == 2, "spending 5 Corpses summoned a copy of this");
        Check(tanks.All(m => m.AttackDamage == 3 && m.Health == 2 && m.HasTaunt && m.Card.IsRace(Race.UNDEAD)),
            "both Zombietanks are 3/2 Taunt Undead");
        Check(CorpseRules.Available(p1) == 0, "all 5 Corpses were spent");

        var poor = NewGame(p1Hand: new[] { ShamblingZombietank }, p1Class: CardClass.DEATHKNIGHT);
        var q = poor.Player1;
        CorpseRules.Gain(q, 4);
        PlayCard(poor, q, InHand(q, ShamblingZombietank), mana: 2);
        Check(q.BoardZone.Count(m => m.Card.Id == ShamblingZombietank) == 1, "with only 4 Corpses no copy is summoned");
        Check(CorpseRules.Available(q) == 4, "Corpses are not spent when the cost cannot be paid");
    }

    // ------------------------------------------------------------------ MIS_101

    private static void FoamrenderDurability()
    {
        var game = NewGame(p1Hand: new[] { Foamrender }, p1Class: CardClass.DEATHKNIGHT);
        var p1 = game.Player1;
        var p2 = game.Player2;
        CorpseRules.Gain(p1, 6);
        PlayCard(game, p1, InHand(p1, Foamrender), mana: 5);
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Foamrender && weapon.AttackDamage == 5 && weapon.Durability == 1,
            "Foamrender is a 5/1 weapon");
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 25, "first attack dealt 5");
        Check(p1.Hero.Weapon == weapon && weapon.Durability == 1,
            "spent 3 Corpses to gain +1 Durability, leaving the 5/1 weapon equipped after attacking");
        Check(CorpseRules.Available(p1) == 3, "3 of 6 Corpses spent");
        EndTurn(game, p1);
        EndTurn(game, p2);
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 20, "second attack dealt 5");
        Check(p1.Hero.Weapon == weapon && weapon.Durability == 1 && CorpseRules.Available(p1) == 0,
            "second attack spent the last 3 Corpses and kept the weapon equipped");
        EndTurn(game, p1);
        EndTurn(game, p2);
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 15, "third attack dealt 5");
        Check(p1.Hero.Weapon == null && weapon.Zone == p1.GraveyardZone,
            "with no Corpses left the 1-durability weapon broke after attacking");
    }

    // ------------------------------------------------------------------ MIS_314

    private static void BuildingBlockGolemSummons()
    {
        var game = NewGame(p1Board: new[] { BuildingBlockGolem }, seed: 191);
        var p1 = game.Player1;
        var golem = p1.BoardZone.Single();
        Check(golem.IsRush && golem.AttackDamage == 6 && golem.Health == 3, "Building-Block Golem is a 6/3 with Rush");
        Kill(game, golem);
        var summoned = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(summoned.Length == 3, "Deathrattle summoned three minions");
        Check(summoned.All(m => m.Card.Cost == 1 && m.Card.Type == CardType.MINION && m.Card.Implemented && m.Controller == p1),
            "all three are implemented 1-Cost minions on the controller's board");
    }

    // ------------------------------------------------------------------ TOY_850

    private static void MagicalDollhouseSpellPower()
    {
        var game = NewGame(p1Hand: new[] { MagicalDollhouse, "CS2_029" }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, MagicalDollhouse), mana: 2);
        var loc = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(loc != null && loc.Card.Id == MagicalDollhouse && loc.Durability == 3,
            "Magical Dollhouse is a 0/3 location on the board");
        Check(p1.CurrentSpellPower == 0, "no Spell Damage before activation");
        Check(LocationRules.Activate(p1, loc), "location activation accepted");
        Check(p1.CurrentSpellPower == 1, "gained Spell Damage +1");
        Check(!LocationRules.CanActivate(p1, loc, null), "location is on cooldown after activation");
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 23, "Fireball dealt 7 with Spell Damage +1 (6 + 1)");
        EndTurn(game, p1);
        Check(p1.CurrentSpellPower == 0, "Spell Damage +1 expired at end of turn");
    }

    // ------------------------------------------------------------------ TOY_359

    private static void JungleGymRepeats()
    {
        var game = NewGame(p1Hand: new[] { JungleGym }, p1Board: new[] { "CS2_120", "CS2_120" },
            p2Board: new[] { "CS2_182", "CS2_182" }, p1Class: CardClass.HUNTER, seed: 193);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var crocs = p1.BoardZone.Where(m => m.Card.Id == "CS2_120").ToArray();
        var yetis = p2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        PlayCard(game, p1, InHand(p1, JungleGym), mana: 2);
        var loc = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(loc != null && loc.Card.Id == JungleGym && loc.Durability == 3, "Jungle Gym is a 0/3 location");
        Check(LocationRules.Activate(p1, loc), "location activation accepted");
        Check(loc.Durability == 2, "one durability was spent");
        int heroLost = 30 - p2.Hero.Health;
        int dealt = heroLost + yetis.Sum(m => DamageTaken(m, 5));
        Check(dealt == 3, "1 damage plus one per friendly Beast = 3 damage split among enemies (dealt " + dealt + ")");
        Check(crocs.All(m => m.Health == 3), "own Beasts untouched");

        var none = NewGame(p1Hand: new[] { JungleGym }, p2Board: new[] { "CS2_182", "CS2_182" },
            p1Class: CardClass.HUNTER, seed: 197);
        var q = none.Player1;
        var opp = none.Player2;
        var enemyYetis = opp.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        PlayCard(none, q, InHand(q, JungleGym), mana: 2);
        var loc2 = q.BoardZone.GetLocations().Single();
        Check(LocationRules.Activate(q, loc2), "second game activation accepted");
        int dealt2 = (30 - opp.Hero.Health) + enemyYetis.Sum(m => DamageTaken(m, 5));
        Check(dealt2 == 1, "with no Beasts only the base 1 damage is dealt (dealt " + dealt2 + ")");
    }

    // ------------------------------------------------------------------ MIS_919

    private static void PuppetTheatreEnemyCopy()
    {
        var game = NewGame(p1Hand: new[] { PuppetTheatre }, p1Board: new[] { "CS2_182" },
            p2Board: new[] { "CS2_182", "CS2_120" }, p1Class: CardClass.PRIEST);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, PuppetTheatre), mana: 4);
        var loc = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(loc != null && loc.Card.Id == PuppetTheatre && loc.Durability == 2, "Puppet Theatre is a 0/2 location");
        var ownYeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var enemyYeti = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(!LocationRules.CanActivate(p1, loc, ownYeti), "friendly minion is not a legal target");
        Check(LocationRules.CanActivate(p1, loc, enemyYeti), "enemy minion is a legal target");
        Check(LocationRules.Activate(p1, loc, enemyYeti), "activation accepted");
        var copy = p1.HandZone.OfType<Minion>().SingleOrDefault(m =>
            m.AppliedEnchantments?.Any(e => e.Card.Id == Puppet) == true);
        Check(copy != null && copy.Card.Id == "CS2_182", "got a copy of the chosen enemy Yeti in hand");
        Check(copy.AttackDamage == 1 && copy.BaseHealth == 1 && copy.Health == 1 && copy.Cost == 1,
            "copy is a 1/1 that costs (1)");
        Check(copy.AppliedEnchantments.Any(e => e.Card.Id == Puppet), "official Puppet actor attached");
        Check(enemyYeti.AttackDamage == 4 && enemyYeti.Health == 5 && enemyYeti.Zone == p2.BoardZone,
            "original enemy Yeti untouched");
        Check(p1.HandZone.Count == 5, "hand: opening four Yetis plus the 1/1 copy");
    }

    // ------------------------------------------------------------------ TOY_644

    private static void RedCardDormant()
    {
        var game = NewGame(p1Hand: new[] { RedCard }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p2.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, RedCard), yeti, mana: 1);
        Check(yeti.IsDormant && yeti[GameTag.DORMANT] == 1, "Red Card made the minion Dormant");
        Check(yeti.Untouchable && yeti.Zone == p2.BoardZone, "Dormant minion is Untouchable and stays on board");
        Check(yeti.AppliedEnchantments.Any(e => e.Card.Id == RedCarded), "official Red Carded clock actor attached");
        EndTurn(game, p1);
        Check(yeti.IsDormant, "still Dormant after the first opponent turn start (one turn remaining)");
        EndTurn(game, p2);
        Check(yeti.IsDormant, "still Dormant during the caster's next turn");
        EndTurn(game, p1);
        Check(!yeti.IsDormant && !yeti.Untouchable && yeti.Zone == p2.BoardZone,
            "awakened at the controller's second turn start");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "awakened Yeti keeps its 4/5 stats");
    }

    // ------------------------------------------------------------------ MIS_026

    private static void PuppetmasterDorianCopy()
    {
        var game = NewGame(p1Hand: new[] { PuppetmasterDorian },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "CS2_029" }).ToArray());
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 2 && p1.HandZone.Count == 5, "setup: Dorian plus four opening Yetis; deck has a Yeti and a Fireball");
        PlayCard(game, p1, InHand(p1, PuppetmasterDorian), mana: 5);
        var dorian = p1.BoardZone.Single(m => m.Card.Id == PuppetmasterDorian);
        Check(dorian.AttackDamage == 2 && dorian.Health == 6, "Puppetmaster Dorian is a 2/6");
        var drawn = Generic.Draw(p1);
        Check(drawn != null && drawn.Card.Id == "CS2_182" && drawn.Zone == p1.HandZone, "drew a Yeti");
        Check(p1.HandZone.Count == 6, "hand: four opening Yetis + drawn Yeti + 1/1 copy");
        var yetis = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(yetis.Length == 6, "six Yeti cards in hand");
        var puppet = yetis.SingleOrDefault(m => m.AppliedEnchantments?.Any(e => e.Card.Id == CreepyPuppet) == true);
        Check(puppet != null && puppet.AttackDamage == 1 && puppet.BaseHealth == 1 && puppet.Health == 1 && puppet.Cost == 1,
            "the copy is a 1/1 that costs (1)");
        Check(yetis.Count(m => m.AttackDamage == 4 && m.BaseHealth == 5 && m.Cost == 4) == 5,
            "the five real Yetis are still 4/5 costing (4)");
        var spellDrawn = Generic.Draw(p1);
        Check(spellDrawn != null && spellDrawn.Card.Id == "CS2_029", "drew the Fireball");
        Check(p1.HandZone.Count == 7 && p1.HandZone.Count(c => c.Card.Id == "CS2_029") == 1,
            "drawing a spell creates no copy");
        Check(p1.HandZone.OfType<Minion>().Count(m => m.AppliedEnchantments?.Any(e => e.Card.Id == CreepyPuppet) == true) == 1,
            "still exactly one 1/1 copy");
    }

    // ------------------------------------------------------------------ TOY_808

    private static void CraftersAuraTicks()
    {
        var game = NewGame(p1Hand: new[] { CraftersAura }, p1Class: CardClass.PALADIN, seed: 179);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, CraftersAura), mana: 7);
        var aura = p1.SecretZone.Auras.FirstOrDefault(a => a.Card.Id == CraftersAura);
        Check(aura != null && AuraSpellRules.IsActive(aura), "Crafter's Aura was installed as an active timed Aura");
        Check(aura is Spell auraSpell && AuraSpellRules.Remaining(auraSpell) == 3, "Crafter's Aura lasts 3 turns");
        Check(p1.BoardZone.Count == 0, "nothing is summoned on play");
        EndTurn(game, p1);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Cost == 6 && p1.BoardZone[0].Card.Type == CardType.MINION,
            "first owner end turn summoned a random 6-Cost minion");
        EndTurn(game, p2);
        EndTurn(game, p1);
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.All(m => m.Card.Cost == 6), "second owner end turn summoned another 6-Cost minion");
        EndTurn(game, p2);
        EndTurn(game, p1);
        Check(p1.BoardZone.Count == 3 && p1.BoardZone.All(m => m.Card.Cost == 6), "third owner end turn summoned another 6-Cost minion");
        EndTurn(game, p2);
        EndTurn(game, p1);
        Check(p1.BoardZone.Count == 3, "after three turns the Aura expired and summons nothing more");
    }

    // ------------------------------------------------------------------ TOY_351

    private static void MysteryEggCopies()
    {
        var game = NewGame(p1Hand: new[] { MysteryEgg },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_120", "CS2_182" }).ToArray());
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 2 && p1.HandZone.Count == 5, "setup: Egg plus four opening Yetis; deck has a Beast and a Yeti");
        PlayCard(game, p1, InHand(p1, MysteryEgg), mana: 4);
        var egg = p1.BoardZone.Single(m => m.Card.Id == MysteryEgg);
        Check(egg.AttackDamage == 0 && egg.Health == 3, "Mystery Egg is a 0/3 on board");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == MysteryEggMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added the 1/1 Mystery Egg Mini costing (1)");
        Kill(game, egg);
        var copies = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_120").ToArray();
        Check(copies.Length == 1, "Deathrattle added a copy of the only Beast in the deck (River Crocolisk)");
        var copy = copies[0];
        Check(copy.Cost == 0 && copy.AttackDamage == 2 && copy.BaseHealth == 3 && copy.Zone == p1.HandZone,
            "the copied Beast costs (3) less (2 -> 0) and keeps its 2/3 stats");
        Check(copy.AppliedEnchantments?.Any(e => e.Card.Id == Hatched) == true, "official Hatched! actor attached");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.OfType<Minion>().Any(m => m.Card.Id == "CS2_120"),
            "the original Beast is still in the deck");
        Check(p1.HandZone.Count == 6, "hand: four Yetis + Mini + copied Beast");
        PlayCard(game, p1, mini, mana: 1);
        var miniBody = p1.BoardZone.Single(m => m.Card.Id == MysteryEggMini);
        Kill(game, miniBody);
        var copies2 = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_120").ToArray();
        Check(copies2.Length == 2 && copies2.All(m => m.Cost == 0), "the Mini's Deathrattle also copied the Beast with the discount");
    }

    // ------------------------------------------------------------------ TOY_357

    private static void KingPlushReturns()
    {
        var game = NewGame(p1Hand: new[] { KingPlush }, p1Board: new[] { "CS2_120", "CS2_182", "CS2_118" },
            p2Board: new[] { "CS2_118", "CS2_182", "TOY_356" }, p1Class: CardClass.HUNTER);
        var p1 = game.Player1;
        var p2 = game.Player2;
        int p1Deck = p1.DeckZone.Count;
        int p2Deck = p2.DeckZone.Count;
        var plush = InHand(p1, KingPlush);
        Check(plush.Card[GameTag.CHARGE] == 1, "King Plush has Charge");
        PlayCard(game, p1, plush, mana: 9);
        Check(p1.BoardZone.Count == 1 && p1.BoardZone[0].Card.Id == KingPlush,
            "King Plush stays; own 2/3, 4/5 and 5/1 minions returned to deck");
        Check(p1.BoardZone[0].AttackDamage == 6 && p1.BoardZone[0].Health == 6, "King Plush is a 6/6");
        Check(p2.BoardZone.Count == 1 && p2.BoardZone[0].Card.Id == "TOY_356",
            "enemy minions with less than 6 Attack returned; the 7/7 Toyrannosaurus stays");
        Check(p1.DeckZone.Count == p1Deck + 3, "three friendly minions shuffled into own deck");
        Check(p2.DeckZone.Count == p2Deck + 2, "two enemy minions shuffled into opponent's deck");
        Check(p1.DeckZone.Any(c => c.Card.Id == "CS2_120") && p1.DeckZone.Any(c => c.Card.Id == "CS2_118"),
            "returned friendly Croc and Magma Rager are in own deck");
        Check(p2.DeckZone.Any(c => c.Card.Id == "CS2_118"), "returned enemy Magma Rager is in the opponent's deck");
    }

    // ------------------------------------------------------------------ TOY_507

    private static void FairyTaleForestDraws()
    {
        var game = NewGame(p1Hand: new[] { FairyTaleForest },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_181", "CS2_182", "CS2_029" }).ToArray(),
            p1Class: CardClass.SHAMAN);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3, "setup: Blademaster (Battlecry), Yeti and Fireball remain in deck");
        PlayCard(game, p1, InHand(p1, FairyTaleForest), mana: 3);
        var loc = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(loc != null && loc.Card.Id == FairyTaleForest && loc.Durability == 2, "Fairy Tale Forest is a 0/2 location");
        Check(LocationRules.Activate(p1, loc), "location activation accepted");
        var drawn = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "CS2_181");
        Check(drawn != null && drawn.Cost == 2, "drew a Battlecry minion and it costs (1) less (Injured Blademaster 3 -> 2)");
        Check(drawn.AppliedEnchantments?.Any(e => e.Card.Id == Enchanted) == true, "official Enchanted actor attached");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_182") && p1.DeckZone.Any(c => c.Card.Id == "CS2_029"),
            "the non-Battlecry Yeti and Fireball stayed in deck");
        Check(p1.HandZone.Count == 5, "opening four Yetis plus the drawn Blademaster");
    }

    // ------------------------------------------------------------------ TOY_515

    private static void SonyaWaterdancerCopy()
    {
        var game = NewGame(p1Hand: new[] { SonyaWaterdancer, "CS2_065", "CS2_182" }, p1Class: CardClass.ROGUE);
        var p1 = game.Player1;
        Check(p1.HandZone.Count == 7, "setup: Sonya, Voidwalker (1), Yeti plus four opening Yetis");
        PlayCard(game, p1, InHand(p1, SonyaWaterdancer), mana: 4);
        var sonya = p1.BoardZone.Single(m => m.Card.Id == SonyaWaterdancer);
        Check(sonya.AttackDamage == 3 && sonya.Health == 3, "Sonya Waterdancer is a 3/3");
        PlayCard(game, p1, InHand(p1, "CS2_065"), mana: 1);
        Check(p1.BoardZone.Any(m => m.Card.Id == "CS2_065"), "Voidwalker is on the board");
        var copies = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_065").ToArray();
        Check(copies.Length == 1, "got a copy of the 1-Cost minion in hand");
        var copy = copies[0];
        Check(copy.Cost == 0 && copy.AttackDamage == 1 && copy.BaseHealth == 3, "the copy costs (0) and keeps its 1/3 stats");
        Check(copy.AppliedEnchantments?.Any(e => e.Card.Id == FancyFootwork) == true, "official Fancy Footwork actor attached");
        Check(p1.HandZone.Count == 6, "hand: five Yetis plus the 0-Cost copy");
        PlayCard(game, p1, InHand(p1, "CS2_182"), mana: 4);
        Check(p1.HandZone.Count == 5 && p1.HandZone.Count(c => c.Card.Id == "CS2_065") == 1,
            "playing a 4-Cost minion creates no copy");
    }

    // ------------------------------------------------------------------ TOY_651

    private static void LabPatronArmor()
    {
        var game = NewGame(p1Board: new[] { LabPatron }, p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var patron = p1.BoardZone.Single();
        Check(patron.AttackDamage == 3 && patron.Health == 3, "Lab Patron is a 3/3");
        p1.Hero.GainArmor(patron, 2);
        game.ProcessTasks();
        Check(p1.Hero.Armor == 2, "gained 2 Armor");
        Check(p1.BoardZone.Count(m => m.Card.Id == LabPatron) == 2, "gaining Armor summoned another Lab Patron");
        p1.Hero.GainArmor(patron, 1);
        game.ProcessTasks();
        Check(p1.Hero.Armor == 3, "gained 1 more Armor");
        Check(p1.BoardZone.Count(m => m.Card.Id == LabPatron) == 3,
            "the new copy can trigger once on a later gain this turn; the original cannot");
        p1.Hero.GainArmor(patron, 1);
        game.ProcessTasks();
        Check(p1.BoardZone.Count(m => m.Card.Id == LabPatron) == 4,
            "each gain triggers only the copies that have not triggered this turn");
        EndTurn(game, p1);
        EndTurn(game, p2);
        p1.Hero.GainArmor(patron, 2);
        game.ProcessTasks();
        Check(p1.BoardZone.Count == 7, "new turn: the four existing Patrons each trigger once, filling the board to 7");
        p1.Hero.GainArmor(patron, 2);
        game.ProcessTasks();
        Check(p1.BoardZone.Count == 7, "with a full board no more Patrons can be summoned");
    }

    // ------------------------------------------------------------------ TOY_806

    private static void SkyMotherAvianaShuffle()
    {
        var game = NewGame(p1Hand: new[] { SkyMotherAviana }, p1Class: CardClass.DRUID);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 16 && p1.HandZone.Count == 5, "setup: Aviana plus four opening Yetis; 16 Yetis left in deck");
        PlayCard(game, p1, InHand(p1, SkyMotherAviana), mana: 5);
        var body = p1.BoardZone.Single(m => m.Card.Id == SkyMotherAviana);
        Check(body.AttackDamage == 5 && body.Health == 5, "Sky Mother Aviana is a 5/5");
        Check(p1.DeckZone.Count == 26, "ten cards were shuffled into the deck");
        var legends = p1.DeckZone.OfType<Minion>().Where(m => m.Card.Rarity == Rarity.LEGENDARY).ToArray();
        Check(legends.Length == 10, "shuffled 10 Legendary minions into the deck");
        Check(legends.All(m => m.Card.Type == CardType.MINION && m.Card.Implemented && m.Controller == p1),
            "each added card is an implemented Legendary minion controlled by the caster");
        Check(legends.All(m => m.Cost == 1 && m.AppliedEnchantments?.Any(e => e.Card.Id == HarpysBlessing) == true),
            "each costs (1) through the official Harpy's Blessing actor");
        Check(p1.DeckZone.Count(c => c.Card.Rarity != Rarity.LEGENDARY) == 16, "the original 16 Yetis remain in the deck");
        var one = legends[0];
        Generic.Draw(p1, one);
        game.AuraUpdate();
        Check(one.Zone == p1.HandZone && one.Cost == 1, "drawing a blessed Legendary keeps its Cost at (1)");
        Check(p1.HandZone.Count == 5, "hand: four Yetis plus the drawn Legendary");
    }

    // ------------------------------------------------------------------ TOY_812

    private static void PipsiPainthoofSummons()
    {
        var game = NewGame(p1Board: new[] { PipsiPainthoof },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "EX1_008", "TOY_356", "CS2_065", "CS2_182" }).ToArray());
        var p1 = game.Player1;
        var pipsi = p1.BoardZone.Single();
        Check(pipsi.AttackDamage == 4 && pipsi.Health == 4, "Pipsi Painthoof is a 4/4");
        Check(p1.DeckZone.Count == 4, "setup: Argent Squire (Divine Shield), Toyrannosaurus (Rush), Voidwalker (Taunt), Yeti in deck");
        Kill(game, pipsi);
        var board = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(board.Length == 3, "Deathrattle summoned three minions from the deck");
        Check(board.Any(m => m.Card.Id == "EX1_008" && m.Card[GameTag.DIVINE_SHIELD] == 1), "summoned the Divine Shield minion (Argent Squire)");
        Check(board.Any(m => m.Card.Id == "TOY_356" && m.Card[GameTag.RUSH] == 1), "summoned the Rush minion (Toyrannosaurus)");
        Check(board.Any(m => m.Card.Id == "CS2_065" && m.Card[GameTag.TAUNT] == 1), "summoned the Taunt minion (Voidwalker)");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_182", "the three were removed from the deck; the plain Yeti remains");
    }

    // ------------------------------------------------------------------ TOY_882

    private static void TrinketArtistDraws()
    {
        var game = NewGame(p1Hand: new[] { TrinketArtist },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "EX1_008", "TOY_808", "CS2_182" }).ToArray(),
            p1Class: CardClass.PALADIN);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3, "setup: Argent Squire (Divine Shield), Crafter's Aura and a Yeti remain in deck");
        PlayCard(game, p1, InHand(p1, TrinketArtist), mana: 3);
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == TrinketArtist);
        Check(body != null && body.AttackDamage == 2 && body.Health == 3, "Trinket Artist is a 2/3");
        Check(p1.HandZone.Any(c => c.Card.Id == "EX1_008"), "drew a Divine Shield minion (Argent Squire)");
        Check(p1.HandZone.Any(c => c.Card.Id == "TOY_808"), "drew an Aura (Crafter's Aura)");
        Check(p1.HandZone.Count == 6, "hand: four opening Yetis + Argent Squire + Crafter's Aura");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_182", "the plain Yeti stayed in the deck");
    }

    // ------------------------------------------------------------------ MIS_902

    private static void PartScrapperMechDiscount()
    {
        var game = NewGame(p1Hand: new[] { PartScrapper, "CORE_GVG_085", "CORE_GVG_085", "CS2_182", "CS2_029" },
            p1Class: CardClass.WARRIOR);
        var p1 = game.Player1;
        p1.Hero.Armor = 8;
        Check(p1.Hero.Armor == 8, "hero starts with 8 Armor");
        PlayCard(game, p1, InHand(p1, PartScrapper), mana: 2);
        Check(p1.Hero.Armor == 3, "lost up to 5 Armor (8 -> 3)");
        game.AuraUpdate();
        var mechs = p1.HandZone.Where(c => c.Card.Id == "CORE_GVG_085").ToArray();
        Check(mechs.Length == 2 && mechs.All(m => m.Cost == 0), "the next Mech costs (5) less (Annoy-o-Tron 2 -> 0)");
        Check(InHand(p1, "CS2_182").Cost == 4 && InHand(p1, "CS2_029").Cost == 4, "non-Mech cards keep their cost");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_182"), mana: 4);
        game.AuraUpdate();
        Check(p1.HandZone.Where(c => c.Card.Id == "CORE_GVG_085").All(m => m.Cost == 0),
            "playing a non-Mech did not consume the Mech discount");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CORE_GVG_085"), mana: 0);
        game.AuraUpdate();
        Check(p1.HandZone.Single(c => c.Card.Id == "CORE_GVG_085").Cost == 2, "after playing the next Mech the discount is consumed");

        var zero = NewGame(p1Hand: new[] { PartScrapper, "CORE_GVG_085" }, p1Class: CardClass.WARRIOR);
        var q = zero.Player1;
        PlayCard(zero, q, InHand(q, PartScrapper), mana: 2);
        zero.AuraUpdate();
        Check(q.Hero.Armor == 0 && InHand(q, "CORE_GVG_085").Cost == 2, "with no Armor nothing is lost and no discount applies");
    }

    // ------------------------------------------------------------------ TOY_054

    private static void CardGraderDiscover()
    {
        var game = NewGame(p1Hand: new[] { CardGrader, "CS2_029" }, p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 6 && p1.DeckZone.Count == 16, "setup: Card Grader, Fireball, four opening Yetis; sixteen Yetis in deck");
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero, mana: 4);
        Check(p1.HandZone.Count == 5, "cast Fireball while holding Card Grader");
        PlayCard(game, p1, InHand(p1, CardGrader), mana: 3);
        Check(p1.BoardZone.SingleOrDefault(m => m.Card.Id == CardGrader) != null && p1.BoardZone.Single().Health == 4,
            "Card Grader is a 2/4 on the board");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Battlecry opened a Discover from the deck");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Id == "CS2_182" && o.Card.Type == CardType.MINION), "offers are cards from the deck (Yetis)");
        Answer(game, p1.Choice.Choices[0]);
        game.AuraUpdate();
        Check(p1.Choice == null, "Discover resolved");
        Check(p1.HandZone.Count == 5 && p1.HandZone.All(c => c.Card.Id == "CS2_182"), "hand: four opening Yetis plus the discovered copy");
        Check(p1.DeckZone.Count == 16 && p1.DeckZone.All(c => c.Card.Id == "CS2_182"), "the chosen card was copied from the deck; the original stays");

        var noCast = NewGame(p1Hand: new[] { CardGrader }, p1Class: CardClass.MAGE);
        var q = noCast.Player1;
        PlayCard(noCast, q, InHand(q, CardGrader), mana: 3);
        Check(q.Choice == null, "without casting a spell while holding it, no Discover is opened");
        Check(q.HandZone.Count == 4 && q.HandZone.All(c => c.Card.Id == "CS2_182"), "no card was added to hand");
        Check(q.DeckZone.Count == 16, "deck untouched");
    }

    // ------------------------------------------------------------------ TOY_376

    private static void WatercolorArtistTicks()
    {
        var game = NewGame(p1Hand: new[] { WatercolorArtist },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_024", "CS2_029", "CS2_182" }).ToArray(),
            p1Class: CardClass.MAGE);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.DeckZone.Count == 3, "setup: Frostbolt, Fireball and Yeti remain in deck");
        PlayCard(game, p1, InHand(p1, WatercolorArtist), mana: 3);
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == WatercolorArtist);
        Check(body != null && body.AttackDamage == 3 && body.Health == 3, "Watercolor Artist is a 3/3");
        var bolt = p1.HandZone.OfType<Spell>().SingleOrDefault(s => s.Card.Id == "CS2_024");
        Check(bolt != null && bolt.Cost == 2, "drew the Frost spell (Frostbolt) at its normal Cost (2)");
        Check(bolt.AppliedEnchantments?.Any(e => e.Card.Id == Drying) == true, "official Drying clock actor attached");
        Check(p1.HandZone.Count == 5 && p1.HandZone.Count(c => c.Card.Id == "CS2_024") == 1, "hand: four Yetis plus Frostbolt");
        Check(p1.DeckZone.Count == 2 && p1.DeckZone.Any(c => c.Card.Id == "CS2_029") && p1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
            "the Fire spell and Yeti remain in deck");
        EndTurn(game, p1);
        Check(bolt.Cost == 2, "no reduction at the opponent's turn start");
        EndTurn(game, p2);
        game.AuraUpdate();
        Check(bolt.Cost == 1, "at the start of your turn its Cost is reduced by (1) (2 -> 1)");
        Check(bolt.AppliedEnchantments?.Any(e => e.Card.Id == WashedOut) == true, "official Washed Out actor added");
        EndTurn(game, p1);
        EndTurn(game, p2);
        game.AuraUpdate();
        Check(bolt.Cost == 0, "next turn the Cost is reduced again (1 -> 0)");
    }

    // ------------------------------------------------------------------ TOY_388

    private static void ChalkArtistTransform()
    {
        var game = NewGame(p1Hand: new[] { ChalkArtist },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "CS2_029" }).ToArray(),
            p1Class: CardClass.PRIEST, seed: 211);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 2 && p1.HandZone.Count == 5, "setup: Chalk Artist plus four opening Yetis; deck has a Yeti and a Fireball");
        PlayCard(game, p1, InHand(p1, ChalkArtist), mana: 4);
        var artist = p1.BoardZone.SingleOrDefault(m => m.Card.Id == ChalkArtist);
        Check(artist != null && artist.AttackDamage == 4 && artist.Health == 3, "Chalk Artist is a 4/3");
        var transformed = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Rarity == Rarity.LEGENDARY);
        Check(transformed != null, "drew a minion and transformed it into a Legendary minion");
        Check(transformed.Card.Id != "CS2_182" && transformed.Card.Type == CardType.MINION && transformed.Card.Implemented,
            "the card is a printed implemented Legendary minion, not a Yeti");
        Check(transformed.AttackDamage == 4 && transformed.BaseHealth == 5 && transformed.Health == 5,
            "kept the drawn Yeti's 4/5 stats");
        Check(transformed.Cost == 4, "kept the drawn Yeti's Cost (4)");
        Check(p1.HandZone.Count == 5 && transformed.Zone == p1.HandZone && transformed.Controller == p1,
            "hand: four opening Yetis plus the transformed minion");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_029", "the Fireball stayed in deck");
    }

    // ------------------------------------------------------------------ TOY_884

    private static void CraneGameCopies()
    {
        var game = NewGame(p1Hand: new[] { CraneGame },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_065", "EX1_310", "CS2_182" }).ToArray(),
            p1Class: CardClass.WARLOCK, seed: 223);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 3, "setup: Voidwalker (Demon), Doomguard (Demon) and a Yeti remain in deck");
        PlayCard(game, p1, InHand(p1, CraneGame), mana: 8);
        var board = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(board.Length == 2, "summoned copies of two Demons");
        Check(board.Any(m => m.Card.Id == "CS2_065" && m.AttackDamage == 1 && m.Health == 3), "a Voidwalker copy (1/3 Taunt) is on the board");
        Check(board.Any(m => m.Card.Id == "EX1_310" && m.AttackDamage == 5 && m.Health == 7), "a Doomguard copy (5/7) is on the board");
        Check(board.All(m => m.Controller == p1), "both copies belong to the caster");
        Check(p1.DeckZone.Count == 3 && p1.DeckZone.Any(c => c.Card.Id == "CS2_065") && p1.DeckZone.Any(c => c.Card.Id == "EX1_310"),
            "the original Demons stay in the deck");
    }

    // ------------------------------------------------------------------ MIS_710

    private static void SockPuppetSlitherspearAttack()
    {
        var game = NewGame(p1Hand: new[] { "TOY_641" }, p1Board: new[] { SockPuppet }, p1Class: CardClass.DEMONHUNTER);
        var p1 = game.Player1;
        var sock = p1.BoardZone.Single(m => m.Card.Id == SockPuppet);
        game.AuraUpdate();
        Check(sock.AttackDamage == 1 && sock.Health == 2, "with no hero Attack, Sock Puppet Slitherspear is a 1/2");
        Check(p1.Hero.AttackDamage == 0, "hero has no Attack");
        PlayCard(game, p1, InHand(p1, "TOY_641"), mana: 4);
        game.AuraUpdate();
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "TOY_641" && weapon.AttackDamage == 3, "equipped Umpire's Grasp (3 Attack)");
        Check(p1.Hero.AttackDamage == 3, "hero now has 3 Attack");
        Check(sock.AttackDamage == 4, "Sock Puppet's Attack is improved by the hero's (1 + 3 = 4)");
        Check(sock.Health == 2 && sock.Zone == p1.BoardZone, "stats otherwise unchanged");

        var rock = NewGame(p1Hand: new[] { SockPuppet, "CS2_045" }, p1Class: CardClass.DEMONHUNTER);
        var q = rock.Player1;
        PlayCard(rock, q, InHand(q, SockPuppet), mana: 1);
        var sock2 = q.BoardZone.Single(m => m.Card.Id == SockPuppet);
        PlayCard(rock, q, InHand(q, "CS2_045"), q.Hero, mana: 2);
        rock.AuraUpdate();
        Check(q.Hero.AttackDamage == 3 && sock2.AttackDamage == 4, "Rockbiter Weapon's +3 hero Attack raises the Sock Puppet to 4 Attack");
        EndTurn(rock, q);
        rock.AuraUpdate();
        Check(q.Hero.AttackDamage == 0 && sock2.AttackDamage == 1, "when the hero Attack buff expires the Sock Puppet returns to 1 Attack");
    }

    // ------------------------------------------------------------------ MIS_305

    private static void DelayedProductDormant()
    {
        var game = NewGame(p1Hand: new[] { DelayedProduct }, p1Class: CardClass.PRIEST, seed: 227);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, DelayedProduct), mana: 4);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered minions costing (8) or more");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost >= 8), "every offer is an 8+ Cost minion");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct minions offered");
        int selected = p1.Choice.Choices[0];
        string chosenId = game.IdEntityDic[selected].Card.Id;
        int chosenCost = game.IdEntityDic[selected].Card.Cost;
        Answer(game, selected);
        game.AuraUpdate();
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == chosenId && !m.IsDead);
        Check(body != null && body.Card.Cost == chosenCost, "the chosen 8+ Cost minion was summoned onto the caster's board");
        Check(body.IsDormant && body[GameTag.DORMANT] == 1 && body.Untouchable, "it went Dormant and is Untouchable");
        Check(body.AppliedEnchantments?.Any(e => e.Card.Id == Delayed) == true, "official Delayed clock actor attached");
        Check(p1.Choice == null, "Discover resolved");
        EndTurn(game, p1);
        Check(body.IsDormant, "still Dormant after the opponent's turn starts (two turns remaining for the caster)");
        EndTurn(game, p2);
        Check(body.IsDormant, "still Dormant at the caster's next turn start (one turn remaining)");
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(!body.IsDormant && !body.Untouchable && body.Zone == p1.BoardZone, "awakened at the caster's second turn start");
    }

    // ------------------------------------------------------------------ TOY_823

    private static void RainbowSeamstressRunes()
    {
        var all = NewGame(p1Hand: new[] { RainbowSeamstress },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "MIS_100", "TOY_821", "TOY_827" }).ToArray(),
            p1Class: CardClass.DEATHKNIGHT);
        var p1 = all.Player1;
        PlayCard(all, p1, InHand(p1, RainbowSeamstress), mana: 3);
        var me = p1.BoardZone.Single(m => m.Card.Id == RainbowSeamstress);
        Check(me.AttackDamage == 3 && me.Health == 3, "Rainbow Seamstress is a 3/3");
        Check(me.HasLifeSteal, "a Blood card in the starting deck grants Lifesteal");
        Check(me[GameTag.REBORN] == 1, "a Frost card in the starting deck grants Reborn");
        Check(me.IsRush, "an Unholy card in the starting deck grants Rush");

        var blood = NewGame(p1Hand: new[] { RainbowSeamstress },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "MIS_100" }).ToArray(), p1Class: CardClass.DEATHKNIGHT);
        PlayCard(blood, blood.Player1, InHand(blood.Player1, RainbowSeamstress), mana: 3);
        var bm = blood.Player1.BoardZone.Single(m => m.Card.Id == RainbowSeamstress);
        Check(bm.HasLifeSteal && bm[GameTag.REBORN] == 0 && !bm.IsRush, "only Blood in deck: Lifesteal only");

        var frost = NewGame(p1Hand: new[] { RainbowSeamstress },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "TOY_821" }).ToArray(), p1Class: CardClass.DEATHKNIGHT);
        PlayCard(frost, frost.Player1, InHand(frost.Player1, RainbowSeamstress), mana: 3);
        var fm = frost.Player1.BoardZone.Single(m => m.Card.Id == RainbowSeamstress);
        Check(!fm.HasLifeSteal && fm[GameTag.REBORN] == 1 && !fm.IsRush, "only Frost in deck: Reborn only");

        var unholy = NewGame(p1Hand: new[] { RainbowSeamstress },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "TOY_827" }).ToArray(), p1Class: CardClass.DEATHKNIGHT);
        PlayCard(unholy, unholy.Player1, InHand(unholy.Player1, RainbowSeamstress), mana: 3);
        var um = unholy.Player1.BoardZone.Single(m => m.Card.Id == RainbowSeamstress);
        Check(!um.HasLifeSteal && um[GameTag.REBORN] == 0 && um.IsRush, "only Unholy in deck: Rush only");

        var none = NewGame(p1Hand: new[] { RainbowSeamstress }, p1Class: CardClass.DEATHKNIGHT);
        PlayCard(none, none.Player1, InHand(none.Player1, RainbowSeamstress), mana: 3);
        var nm = none.Player1.BoardZone.Single(m => m.Card.Id == RainbowSeamstress);
        Check(!nm.HasLifeSteal && nm[GameTag.REBORN] == 0 && !nm.IsRush, "no rune cards in deck: no keywords gained");
    }

    // ------------------------------------------------------------------ TOY_809

    private static void CardboardGolemAuras()
    {
        var game = NewGame(p1Hand: new[] { CardboardGolem, CraftersAura, CraftersAura },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { CraftersAura }).ToArray(), p1Class: CardClass.PALADIN, seed: 233);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 7 && p1.DeckZone.Count == 1, "setup: Golem, two hand Auras, four Yetis; one Aura in deck");
        PlayCard(game, p1, InHand(p1, CraftersAura), mana: 7);
        var active = p1.SecretZone.Auras.OfType<Spell>().SingleOrDefault(a => a.Card.Id == CraftersAura);
        Check(active != null && AuraSpellRules.Remaining(active) == 3, "one Crafter's Aura is active with 3 turns remaining");
        PlayCard(game, p1, InHand(p1, CardboardGolem), mana: 3);
        var golem = p1.BoardZone.SingleOrDefault(m => m.Card.Id == CardboardGolem);
        Check(golem != null && golem.AttackDamage == 3 && golem.Health == 3, "Cardboard Golem is a 3/3");
        var handAura = p1.HandZone.OfType<Spell>().SingleOrDefault(s => s.Card.Id == CraftersAura);
        var deckAura = p1.DeckZone.OfType<Spell>().SingleOrDefault(s => s.Card.Id == CraftersAura);
        Check(handAura != null && AuraSpellRules.Remaining(handAura) == 4, "Aura in hand duration increased by 1 (3 -> 4)");
        Check(deckAura != null && AuraSpellRules.Remaining(deckAura) == 4, "Aura in deck duration increased by 1 (3 -> 4)");
        Check(AuraSpellRules.Remaining(active) == 4, "active battlefield Aura remaining ticks increased by 1 (3 -> 4)");
        for (int cycle = 0; cycle < 4; cycle++)
        {
            EndTurn(game, p1);
            Check(p1.BoardZone.Count(m => m.Card.Cost == 6) == cycle + 1, "extended Aura summoned on owner end turn " + (cycle + 1));
            EndTurn(game, p2);
        }
        EndTurn(game, p1);
        Check(p1.BoardZone.Count(m => m.Card.Cost == 6) == 4, "after 4 ticks the extended Aura expired and summons nothing more");
    }

    // ------------------------------------------------------------------ TOY_878

    private static void CosplayContestantTransform()
    {
        var game = NewGame(p1Board: new[] { CosplayContestant }, p2Hand: new[] { "CS2_182", "CS2_120" }, seed: 239);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var contestant = p1.BoardZone.Single();
        Check(contestant.Card.Id == CosplayContestant && contestant.AttackDamage == 3 && contestant.Health == 4,
            "Cosplay Contestant starts as a 3/4");
        EndTurn(game, p1);
        PlayCard(game, p2, InHand(p2, "CS2_182"), mana: 4);
        var copy = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null, "after the opponent played a Yeti, Cosplay Contestant transformed into a Yeti copy");
        Check(copy.AttackDamage == 3 && copy.BaseHealth == 4 && copy.Health == 4, "the copy has 3/4 stats");
        Check(copy.AppliedEnchantments?.Any(e => e.Card.Id == CoolCostume) == true, "official Cool Costume actor attached");
        Check(p2.BoardZone.Single().Card.Id == "CS2_182" && p2.BoardZone.Single().AttackDamage == 4,
            "the opponent's Yeti is unchanged (4/5)");
        PlayCard(game, p2, InHand(p2, "CS2_120"), mana: 2);
        Check(p1.BoardZone.Single().Card.Id == "CS2_182" && p1.BoardZone.Single().AttackDamage == 3 && p1.BoardZone.Single().Health == 4,
            "the transformed minion no longer triggers on a second enemy minion (Croc)");
    }

    // ------------------------------------------------------------------ TOY_374

    private static void SpotTheDifferenceDiscover()
    {
        var game = NewGame(p1Hand: new[] { SpotTheDifference }, p1Class: CardClass.MAGE, seed: 241);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 16 && p1.DeckZone.All(c => c.Card.Type == CardType.MINION), "setup: sixteen Yetis remain in deck");
        PlayCard(game, p1, InHand(p1, SpotTheDifference), mana: 4);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered 3-Cost minions to summon");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 3 && o.Card.Implemented),
            "every offer is an implemented 3-Cost minion");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct minions offered");
        int firstId = p1.Choice.Choices[0];
        string firstCard = game.IdEntityDic[firstId].Card.Id;
        Answer(game, firstId);
        var board = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(board.Length == 1 && board[0].Card.Id == firstCard && board[0].Card.Cost == 3, "the chosen 3-Cost minion was summoned");
        Check(p1.Choice == null, "deck still has minions: the Discover does not repeat");
        Check(p1.HandZone.Count == 4 && p1.DeckZone.Count == 16, "hand: four opening Yetis; deck untouched");

        var spells = NewGame(p1Hand: new[] { SpotTheDifference }, p1Deck: Repeat("CS2_029", 20), p1Class: CardClass.MAGE, seed: 251);
        var q = spells.Player1;
        Check(q.DeckZone.Count == 16 && q.DeckZone.All(c => c.Card.Type == CardType.SPELL), "setup: only Fireballs remain in deck (no minions)");
        PlayCard(spells, q, InHand(q, SpotTheDifference), mana: 4);
        for (int i = 0; i < 7; i++)
        {
            Check(q.Choice != null && q.Choice.Choices.Count >= 1, "repeat #" + (i + 1) + " opened a Discover (deck has no minions)");
            Answer(spells, q.Choice.Choices[0]);
        }
        var built = q.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(built.Length == 7 && built.All(m => m.Card.Cost == 3), "seven 3-Cost minions were summoned, filling the board");
        Check(q.Choice == null, "with the board full the spell stops repeating");
        Check(q.DeckZone.Count == 16, "deck untouched by Discover-and-summon");
    }

    // ------------------------------------------------------------------ TOY_647

    private static void MagtheridonDormant()
    {
        var game = NewGame(p1Hand: new[] { Magtheridon }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.DEMONHUNTER, seed: 257);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p2.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, Magtheridon), mana: 8);
        var mag = p1.BoardZone.SingleOrDefault(m => m.Card.Id == Magtheridon);
        Check(mag != null && mag.AttackDamage == 12 && mag.BaseHealth == 12, "Magtheridon, Unreleased is a 12/12 body");
        Check(mag.IsDormant && mag[GameTag.DORMANT] == 1 && mag.Untouchable, "it starts Dormant and Untouchable");
        Check(mag.AppliedEnchantments?.Any(e => e.Card.Id == WorkingOvertime) == true, "official Working Overtime while-Dormant actor attached");
        EndTurn(game, p1);
        Check(p2.Hero.Health == 27, "end of your turn while Dormant: 3 damage to the enemy hero");
        Check(yeti.Health == 2, "3 damage to the enemy Yeti (5 -> 2)");
        Check(mag.IsDormant, "still Dormant after the first turn");
        EndTurn(game, p2);
        Check(mag.IsDormant, "still Dormant at the start of the caster's second turn (one turn remaining)");
        EndTurn(game, p1);
        Check(p2.Hero.Health == 24, "second end of turn while Dormant: another 3 damage to the enemy hero");
        Check(p2.BoardZone.Count == 0, "the 2-Health Yeti dies to the second 3-damage pulse");
        EndTurn(game, p2);
        Check(!mag.IsDormant && !mag.Untouchable, "Magtheridon awakens at the start of the caster's third turn");
        EndTurn(game, p1);
        Check(p2.Hero.Health == 24, "awake: no further end-of-turn damage");
        Check(mag.AttackDamage == 12 && mag.Health == 12, "awakened Magtheridon is still a 12/12");
    }

    // ------------------------------------------------------------------ TOY_383

    private static void RazaTheResealedShuffle()
    {
        var game = NewGame(p1Hand: new[] { RazaTheResealed },
            p1Board: new[] { "CS2_120", "CS2_118", "CS2_182", "EX1_008", "CS2_065", "EX1_284" },
            p2Board: new[] { "TOY_356" }, p1Class: CardClass.PRIEST, seed: 263);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var dead = p1.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
        Check(dead.Length == 6, "setup: six friendly minions on board and one enemy minion");
        foreach (var m in dead) Kill(game, m);
        Kill(game, p2.BoardZone.Single());
        Check(p1.BoardZone.Count == 0 && p2.BoardZone.Count == 0 && p1.GraveyardZone.Count >= 6, "all minions died");
        int deckBefore = p1.DeckZone.Count;
        PlayCard(game, p1, InHand(p1, RazaTheResealed), mana: 5);
        Check(p1.DeckZone.Count == deckBefore + 5, "five copies were shuffled into the deck");
        var added = p1.DeckZone.Where(c => c.AppliedEnchantments?.Any(e => e.Card.Id == Resealed) == true).ToArray();
        Check(added.Length == 5, "exactly five cards carry the official Resealed actor");
        Check(added.All(c => c.Card.Type == CardType.MINION && c.Controller == p1 && c.Cost == 0),
            "all five are minion cards costing (0)");
        var deadIds = new HashSet<string> { "CS2_120", "CS2_118", "CS2_182", "EX1_008", "CS2_065", "EX1_284" };
        Check(added.All(c => deadIds.Contains(c.Card.Id)), "every copy is one of the friendly minions that died");
        Check(!added.Any(c => c.Card.Id == "TOY_356"), "the enemy minion that died is not included");
        Check(p1.DeckZone.Count(c => c.Card.Id == "CS2_182" && c.AppliedEnchantments?.Any(e => e.Card.Id == Resealed) != true) == 16,
            "the original 16 Yetis remain unchanged in the deck");
        var one = added[0];
        Generic.Draw(p1, one);
        game.AuraUpdate();
        Check(one.Zone == p1.HandZone && one.Cost == 0, "drawing a Resealed copy keeps its Cost at (0)");
    }

    // ------------------------------------------------------------------ TOY_851

    private static void BottomlessToyChestCopy()
    {
        var with = NewGame(p1Hand: new[] { BottomlessToyChest }, p1Board: new[] { "CS2_142" },
            p1Class: CardClass.DRUID, seed: 269);
        var p1 = with.Player1;
        Check(p1.CurrentSpellPower == 1, "Kobold Geomancer gives Spell Damage +1");
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 16, "setup: Chest plus four opening Yetis; sixteen Yetis in deck");
        PlayCard(with, p1, InHand(p1, BottomlessToyChest), mana: 2);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover opened from the deck");
        var offers = p1.Choice.Choices.Select(id => with.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Id == "CS2_182" && o.Card.Type == CardType.MINION), "offers are cards from the deck");
        Answer(with, p1.Choice.Choices[0]);
        with.AuraUpdate();
        Check(p1.Choice == null, "Discover resolved");
        Check(p1.HandZone.Count == 6 && p1.HandZone.All(c => c.Card.Id == "CS2_182"),
            "with Spell Damage the discovered card was copied: two copies in hand");
        Check(p1.DeckZone.Count == 16 && p1.DeckZone.All(c => c.Card.Id == "CS2_182"), "the original stays in the deck");

        var without = NewGame(p1Hand: new[] { BottomlessToyChest }, p1Class: CardClass.DRUID, seed: 271);
        var q = without.Player1;
        Check(q.CurrentSpellPower == 0, "no Spell Damage");
        PlayCard(without, q, InHand(q, BottomlessToyChest), mana: 2);
        Check(q.Choice != null && q.Choice.Choices.Count >= 1, "Discover opened from the deck");
        Answer(without, q.Choice.Choices[0]);
        without.AuraUpdate();
        Check(q.HandZone.Count == 5 && q.HandZone.All(c => c.Card.Id == "CS2_182"),
            "without Spell Damage only one copy is added (four opening + one)");
        Check(q.DeckZone.Count == 16, "the original stays in the deck");
    }

    // ------------------------------------------------------------------ TOY_652

    private static void WindowShopperDemon()
    {
        var game = NewGame(p1Hand: new[] { WindowShopper }, p1Class: CardClass.DEMONHUNTER, seed: 277);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, WindowShopper), mana: 5);
        var shopper = p1.BoardZone.SingleOrDefault(m => m.Card.Id == WindowShopper);
        Check(shopper != null && shopper.AttackDamage == 6 && shopper.Health == 5, "Window Shopper is a 6/5 on board");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover offered Demons");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.DEMON)), "every offer is a Demon minion");
        Check(offers.Select(o => o.Card.Id).Distinct().Count() == offers.Length, "distinct Demons offered");
        int selected = p1.Choice.Choices[0];
        string chosenId = game.IdEntityDic[selected].Card.Id;
        int shopperAtk = shopper.AttackDamage, shopperHealth = shopper.Health, shopperCost = shopper.Cost;
        Answer(game, selected);
        game.AuraUpdate();
        var chosen = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == chosenId);
        Check(chosen != null, "the chosen Demon entered hand");
        Check(chosen.AttackDamage == shopperAtk && chosen.BaseHealth == shopperHealth && chosen.Health == shopperHealth,
            "its Attack and Health were set to Window Shopper's (" + shopperAtk + "/" + shopperHealth + ")");
        Check(chosen.Cost == shopperCost, "its Cost was set to Window Shopper's Cost (" + shopperCost + ")");
        Check(p1.Choice == null, "Discover resolved");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == WindowShopperMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1, "Miniaturize added the 1/1 Mini costing (1)");
        PlayCard(game, p1, mini, mana: 1);
        var miniBody = p1.BoardZone.SingleOrDefault(m => m.Card.Id == WindowShopperMini);
        Check(miniBody != null, "the Mini is on board");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Mini's Battlecry opened a second Discover");
        var offers2 = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers2.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.DEMON)), "second Discover offers Demons");
        int selected2 = p1.Choice.Choices[0];
        string chosenId2 = game.IdEntityDic[selected2].Card.Id;
        Answer(game, selected2);
        game.AuraUpdate();
        var chosen2 = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == chosenId2).ToArray();
        Check(chosen2.Length >= 1, "the second chosen Demon entered hand");
        var altered2 = chosen2.FirstOrDefault(m => m.AttackDamage == miniBody.AttackDamage && m.BaseHealth == miniBody.Health && m.Cost == miniBody.Cost);
        Check(altered2 != null, "its stats and Cost were set to the Mini's (" + miniBody.AttackDamage + "/" + miniBody.Health + ", Cost " + miniBody.Cost + ")");
    }

    // ------------------------------------------------------------------ TOY_801

    private static void ChiaSeedlingChooseOne()
    {
        var game = NewGame(p1Hand: new[] { ChiaSeedling }, p1Class: CardClass.DRUID, seed: 281);
        var p1 = game.Player1;
        GiveMana(p1, 10);
        var card = InHand(p1, ChiaSeedling);
        var opts = PlayOptions(p1, card);
        Check(opts.Any(t => t.ChooseOne == 1) && opts.Any(t => t.ChooseOne == 2), "the Choose One minion offers two play options");
        var opt2 = opts.FirstOrDefault(t => t.ChooseOne == 2);
        Check(opt2 != null && game.Process(opt2), "Seedling Growth option accepted");
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == ChiaSeedling);
        Check(body != null && body.AttackDamage == 3 && body.Health == 5, "Chia Drake is a 3/5 on board");
        Check(body.SpellPower == 1 && p1.CurrentSpellPower == 1, "Seedling Growth granted Spell Damage +1");
        Check(body.AppliedEnchantments?.Any(e => e.Card.Id == ChiaSpellPower) == true, "official Ch-Ch-Ch-Chia actor attached");
        var mini = p1.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == ChiaMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1, "Miniaturize added the 1/1 Mini costing (1)");
        Check(p1.HandZone.Count == 5 && p1.DeckZone.Count == 16, "hand: four opening Yetis plus the Mini; deck untouched (no card drawn)");
        GiveMana(p1, 10);
        var miniOpts = PlayOptions(p1, mini);
        Check(miniOpts.Any(t => t.ChooseOne == 1) && miniOpts.Any(t => t.ChooseOne == 2), "the Mini token also offers both Choose One branches");

        var draw = NewGame(p1Hand: new[] { ChiaSeedling },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_024", "CS2_182", "CS2_029" }).ToArray(),
            p1Class: CardClass.DRUID, seed: 283);
        var q = draw.Player1;
        Check(q.DeckZone.Count == 3, "setup: Frostbolt, Yeti and Fireball remain in deck");
        GiveMana(q, 10);
        var opt1 = PlayOptions(q, InHand(q, ChiaSeedling)).FirstOrDefault(t => t.ChooseOne == 1);
        Check(opt1 != null && draw.Process(opt1), "Cultivate option accepted");
        var body2 = q.BoardZone.SingleOrDefault(m => m.Card.Id == ChiaSeedling);
        Check(body2 != null && body2.AttackDamage == 3 && body2.Health == 5, "the minion is on board after Cultivate");
        Check(body2.SpellPower == 0 && body2.AppliedEnchantments?.Any(e => e.Card.Id == ChiaSpellPower) != true, "Cultivate grants no Spell Damage");
        var drawnSpell = q.HandZone.OfType<Spell>().SingleOrDefault(s => s.Card.Id == "CS2_024" || s.Card.Id == "CS2_029");
        Check(drawnSpell != null, "Cultivate drew a spell from the deck (Frostbolt or Fireball)");
        Check(q.HandZone.Count == 6, "hand: four opening Yetis, the drawn spell and the Mini");
        Check(q.DeckZone.Count == 2 && q.DeckZone.Any(c => c.Card.Id == "CS2_182")
            && q.DeckZone.Any(c => (c.Card.Id == "CS2_024" || c.Card.Id == "CS2_029") && c.Id != drawnSpell.Id),
            "the Yeti and the other spell stay in deck");
    }

    // ------------------------------------------------------------------ TOY_527

    private static void CursedCampaignDormant()
    {
        var game = NewGame(p1Hand: new[] { CursedCampaign }, p1Board: new[] { "CS2_182" }, p1Class: CardClass.WARLOCK, seed: 293);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p1.BoardZone.Single();
        PlayCard(game, p1, InHand(p1, CursedCampaign), yeti, mana: 3);
        Check(yeti.Zone == p1.BoardZone && yeti.AttackDamage == 4 && yeti.Health == 5, "the friendly Yeti is still a 4/5");
        Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == FinalSession) == true, "official Final Session Deathrattle actor attached");
        Kill(game, yeti);
        var copies = p1.BoardZone.Where(m => m.Card.Id == "CS2_182" && !m.IsDead).ToArray();
        Check(copies.Length == 2, "the Deathrattle summoned two copies of the Yeti");
        Check(copies.All(c => c.AttackDamage == 4 && c.Health == 5 && c.Controller == p1), "both copies are 4/5 Yetis for the caster");
        Check(copies.All(c => c.IsDormant && c[GameTag.DORMANT] == 1 && c.Untouchable), "both copies are Dormant and Untouchable");
        Check(copies.All(c => c.AppliedEnchantments?.Any(e => e.Card.Id == AwakenedEvil) == true),
            "official Awakened Evil clock actor attached to each copy");
        EndTurn(game, p1);
        Check(copies.All(c => c.IsDormant), "still Dormant after the opponent's turn starts");
        EndTurn(game, p2);
        Check(copies.All(c => c.IsDormant), "still Dormant at the caster's next turn start (one turn remaining)");
        EndTurn(game, p1);
        EndTurn(game, p2);
        Check(copies.All(c => !c.IsDormant && !c.Untouchable && c.Zone == p1.BoardZone), "both copies awaken at the caster's second turn start");
        Check(copies.All(c => c.AttackDamage == 4 && c.Health == 5), "awakened copies are still 4/5");
    }

    // ------------------------------------------------------------------ MIS_701

    private static void WaveOfNostalgiaTransform()
    {
        var game = NewGame(p1Hand: new[] { WaveOfNostalgia }, p1Board: new[] { "CS2_182" },
            p2Board: new[] { "CS2_120", "CS2_120" }, p1Class: CardClass.SHAMAN, seed: 307);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var pool = OfflineCardPools.Candidates(game, CardClass.SHAMAN,
            new OfflinePoolFilter(scope: PoolScope.Past, type: CardType.MINION, rarity: Rarity.LEGENDARY),
            105500, PoolDestination.Transform, controller: p1);
        Check(pool.Count > 0, "the offline manifest provides Past Legendary minions for the pool");
        var ids = new HashSet<string>(pool.Select(card => card.Id));
        PlayCard(game, p1, InHand(p1, WaveOfNostalgia), mana: 5);
        Check(p1.BoardZone.Count == 1 && p2.BoardZone.Count == 2, "all three minions remain on their boards");
        var all = p1.BoardZone.Concat(p2.BoardZone).ToArray();
        Check(all.All(m => m.Card.Rarity == Rarity.LEGENDARY && m.Card.Type == CardType.MINION && m.Card.Implemented),
            "every minion is now an implemented Legendary minion");
        Check(all.All(m => ids.Contains(m.Card.Id)), "every new minion comes from the Past Legendary pool");
        Check(p1.BoardZone.All(m => m.Controller == p1) && p2.BoardZone.All(m => m.Controller == p2),
            "boards keep their controllers and counts");
        Check(all.All(m => m.Card.Id != "CS2_182" && m.Card.Id != "CS2_120"), "none of the original minions remain");
    }

    // ------------------------------------------------------------------ TOY_703

    private static void ColiferoCopies()
    {
        var game = NewGame(p1Hand: new[] { Colifero }, p1Board: new[] { "CS2_120", "CS2_182" },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_182", "CS2_029" }).ToArray(), p1Class: CardClass.DRUID, seed: 311);
        var p1 = game.Player1;
        Check(p1.DeckZone.Count == 2 && p1.BoardZone.Count == 2, "setup: Colifero in hand, Croc and Yeti on board; Yeti and Fireball in deck");
        PlayCard(game, p1, InHand(p1, Colifero), mana: 8);
        var colifero = p1.BoardZone.SingleOrDefault(m => m.Card.Id == Colifero);
        Check(colifero != null && colifero.AttackDamage == 6 && colifero.Health == 5, "Colifero the Artist is a 6/5 on board");
        var others = p1.BoardZone.Where(m => m.Card.Id != Colifero).ToArray();
        Check(others.Length == 2, "two other friendly minions remain beside Colifero");
        Check(others.All(m => m.Card.Id == "CS2_182" && m.AttackDamage == 4 && m.Health == 5 && m.BaseHealth == 5 && m.Controller == p1),
            "both were transformed into 4/5 copies of the drawn Yeti");
        Check(p1.HandZone.Count == 5 && p1.HandZone.All(c => c.Card.Id == "CS2_182"), "hand: four opening Yetis plus the drawn Yeti");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_029", "the Fireball stays in deck");
    }

    // ------------------------------------------------------------------ MIS_105

    private static void BargainBinTriggers()
    {
        var game = NewGame(p1Hand: new[] { BargainBinSecret },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_029", "TOY_641", "CS2_182" }).ToArray(),
            p2Hand: new[] { "CS2_120" }, p1Class: CardClass.HUNTER, seed: 313);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.DeckZone.Count == 3 && p1.DeckZone.Any(c => c.Card.Id == "CS2_029")
            && p1.DeckZone.Any(c => c.Card.Id == "TOY_641") && p1.DeckZone.Any(c => c.Card.Id == "CS2_182"),
            "setup: deck has a spell, a weapon and a minion");
        PlayCard(game, p1, InHand(p1, BargainBinSecret), mana: 2);
        Check(p1.SecretZone.Count == 1 && p1.SecretZone.Single().Card.Id == BargainBinSecret, "Bargain Bin is installed as a Secret");
        EndTurn(game, p1);
        PlayCard(game, p2, InHand(p2, "CS2_120"), mana: 2);
        Check(p1.HandZone.Count == 6, "opponent played a minion: drew one spell and one weapon (4 opening Yetis + 2 drawn)");
        Check(p1.HandZone.Any(c => c.Card.Id == "CS2_029") && p1.HandZone.Any(c => c.Card.Id == "TOY_641"),
            "drew the spell (Fireball) and the weapon (Umpire's Grasp)");
        Check(p1.DeckZone.Count == 1 && p1.DeckZone.Single().Card.Id == "CS2_182", "only the minion stayed in the deck");
        Check(p1.SecretZone.Count == 0, "the Secret was revealed and left the Secret zone");
        Check(p2.BoardZone.Single().Card.Id == "CS2_120", "the opponent's Crocolisk resolved normally");

        var spellGame = NewGame(p1Hand: new[] { BargainBinSecret },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_029", "TOY_641", "CS2_182" }).ToArray(),
            p2Hand: new[] { "GAME_005" }, p1Class: CardClass.HUNTER, seed: 317);
        var q = spellGame.Player1;
        var opp = spellGame.Player2;
        PlayCard(spellGame, q, InHand(q, BargainBinSecret), mana: 2);
        EndTurn(spellGame, q);
        PlayCard(spellGame, opp, InHand(opp, "GAME_005"), mana: 0);
        Check(!opp.HandZone.Any(c => c.Card.Id == "GAME_005") && opp.HandZone.Count > 0, "opponent played a spell (The Coin)");
        Check(q.HandZone.Count == 6 && q.HandZone.Count(c => c.Card.Id == "CS2_182") == 5 && q.HandZone.Any(c => c.Card.Id == "TOY_641"),
            "drew a minion (Yeti) and a weapon (Umpire's Grasp)");
        Check(q.DeckZone.Count == 1 && q.DeckZone.Single().Card.Id == "CS2_029", "the spell stayed in the deck");
        Check(q.SecretZone.Count == 0, "the Secret was consumed");

        var weaponGame = NewGame(p1Hand: new[] { BargainBinSecret },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "CS2_029", "TOY_641", "CS2_182" }).ToArray(),
            p2Hand: new[] { "TOY_641" }, p1Class: CardClass.HUNTER, p2Class: CardClass.DEMONHUNTER, seed: 319);
        var r = weaponGame.Player1;
        var demon = weaponGame.Player2;
        PlayCard(weaponGame, r, InHand(r, BargainBinSecret), mana: 2);
        EndTurn(weaponGame, r);
        PlayCard(weaponGame, demon, InHand(demon, "TOY_641"), mana: 4);
        Check(demon.Hero.Weapon != null && demon.Hero.Weapon.Card.Id == "TOY_641", "opponent equipped a weapon");
        Check(r.HandZone.Count == 6 && r.HandZone.Count(c => c.Card.Id == "CS2_182") == 5 && r.HandZone.Any(c => c.Card.Id == "CS2_029"),
            "drew a minion (Yeti) and a spell (Fireball)");
        Check(r.DeckZone.Count == 1 && r.DeckZone.Single().Card.Id == "TOY_641", "the weapon stayed in the deck");
        Check(r.SecretZone.Count == 0, "the Secret was consumed");
    }

    // ------------------------------------------------------------------ TOY_509

    private static void WindUpMusicianUpgrade()
    {
        var game = NewGame(p1Hand: new[] { WindUpMusician }, p2Board: new[] { "CS2_182", "CS2_182" }, seed: 331);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yetis = p2.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        GiveMana(p1, 10);
        var card = InHand(p1, WindUpMusician);
        Check(game.Process(TradeCardTask.Any(p1, card)), "first Trade accepted");
        Check(card.Zone == p1.DeckZone, "traded card was shuffled into the deck");
        Check(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "the first Trade upgraded the card (1 -> 2)");
        Generic.Draw(p1, card);
        Check(card.Zone == p1.HandZone && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "drawing it back keeps the upgrade");
        PlayCard(game, p1, card, mana: 6);
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == WindUpMusician);
        Check(body != null && body.AttackDamage == 5 && body.Health == 5, "Wind-Up Musician is a 5/5 on board");
        Check(yetis.All(y => y.Health == 3), "with @ = 2 the Battlecry dealt 2 damage to all enemy minions (Yetis 5 -> 3)");
        Check(p2.Hero.Health == 30, "the enemy hero was not damaged");

        var plain = NewGame(p1Hand: new[] { WindUpMusician }, p2Board: new[] { "CS2_182" }, seed: 337);
        var q = plain.Player1;
        PlayCard(plain, q, InHand(q, WindUpMusician), mana: 6);
        Check(plain.Player2.BoardZone.Single().Health == 4, "with no Trade @ = 1: only 1 damage to enemy minions (Yeti 5 -> 4)");

        var twice = NewGame(p1Hand: new[] { WindUpMusician }, p2Board: new[] { "CS2_182" }, seed: 347);
        var r = twice.Player1;
        var c2 = InHand(r, WindUpMusician);
        GiveMana(r, 10);
        Check(twice.Process(TradeCardTask.Any(r, c2)), "first of two Trades accepted");
        Generic.Draw(r, c2);
        GiveMana(r, 10);
        Check(twice.Process(TradeCardTask.Any(r, c2)), "second Trade accepted");
        Check(c2[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "two Trades upgraded the card to 3");
        Generic.Draw(r, c2);
        PlayCard(twice, r, c2, mana: 6);
        Check(twice.Player2.BoardZone.Single().Health == 2, "with @ = 3 the Battlecry dealt 3 damage (Yeti 5 -> 2)");
    }

    // ------------------------------------------------------------------ TOY_802

    private static void WindUpSaplingRefresh()
    {
        var game = NewGame(p1Hand: new[] { WindUpSapling }, seed: 349);
        var p1 = game.Player1;
        var card = InHand(p1, WindUpSapling);
        GiveMana(p1, 10);
        Check(game.Process(TradeCardTask.Any(p1, card)) && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "one Trade upgraded Wind-Up Sapling to @ = 2");
        Generic.Draw(p1, card);
        GiveMana(p1, 10);
        PlayCard(game, p1, card, mana: 2);
        Check(p1.BoardZone.SingleOrDefault(m => m.Card.Id == WindUpSapling) != null, "Wind-Up Sapling is on board");
        Check(p1.RemainingMana == 10, "spent 2 and refreshed 2 Mana Crystals (10 mana remaining)");

        var plain = NewGame(p1Hand: new[] { WindUpSapling }, seed: 353);
        var q = plain.Player1;
        GiveMana(q, 10);
        PlayCard(plain, q, InHand(q, WindUpSapling), mana: 2);
        Check(q.RemainingMana == 9, "no Trade (@ = 1): spent 2 and refreshed 1, leaving 9 of 10 mana");
    }

    // ------------------------------------------------------------------ TOY_880

    private static void WindUpEnforcerCopies()
    {
        var plain = NewGame(p1Hand: new[] { WindUpEnforcer }, p1Class: CardClass.PALADIN, seed: 359);
        var q = plain.Player1;
        PlayCard(plain, q, InHand(q, WindUpEnforcer), mana: 6);
        var baseBoard = q.BoardZone.Where(m => m.Card.Id == WindUpEnforcer).ToArray();
        Check(baseBoard.Length == 2, "with @ = 1 the Battlecry summoned one copy (original + 1 = 2)");
        Check(baseBoard.All(m => m.AttackDamage == 3 && m.Health == 5 && m.Controller == q), "both Enforcers are 3/5");

        var game = NewGame(p1Hand: new[] { WindUpEnforcer }, p1Class: CardClass.PALADIN, seed: 367);
        var p1 = game.Player1;
        var card = InHand(p1, WindUpEnforcer);
        GiveMana(p1, 10);
        Check(game.Process(TradeCardTask.Any(p1, card)) && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2,
            "one Trade upgraded Wind-Up Enforcer to @ = 2");
        Generic.Draw(p1, card);
        PlayCard(game, p1, card, mana: 6);
        var board = p1.BoardZone.Where(m => m.Card.Id == WindUpEnforcer).ToArray();
        Check(board.Length == 3, "with @ = 2 the Battlecry summoned two copies (original + 2 = 3)");
        Check(board.All(m => m.AttackDamage == 3 && m.Health == 5 && m.Controller == p1), "all three Enforcers are 3/5");
    }

    // ------------------------------------------------------------------ TOY_531

    private static void ShopManagerFillsBoard()
    {
        var game = NewGame(p1Hand: new[] { ShopManager, "CS2_029" }, p1Class: CardClass.MAGE, seed: 373);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, ShopManager), mana: 6);
        var lina = p1.BoardZone.SingleOrDefault(m => m.Card.Id == ShopManager);
        Check(lina != null && lina.AttackDamage == 3 && lina.Health == 3, "Li'Na, Shop Manager is a 3/3 on board");
        Check(p1.BoardZone.Count == 1, "no minions were summoned before a spell is cast");
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 24, "Fireball dealt 6 to the enemy hero");
        Check(p1.BoardZone.Count == 7, "casting the 4-Cost spell filled the board to 7");
        var fills = p1.BoardZone.Where(m => m.Card.Id != ShopManager).ToArray();
        Check(fills.Length == 6 && fills.All(m => m.Card.Cost == 4 && m.Card.Type == CardType.MINION && m.Card.Implemented && m.Controller == p1),
            "six random implemented 4-Cost minions were summoned (matching the spell's Cost)");
        Check(lina.Zone == p1.BoardZone, "Li'Na stays on board");
    }

    // ------------------------------------------------------------------ TOY_800

    private static void SparklingPhialDiscount()
    {
        var game = NewGame(p1Hand: new[] { SparklingPhial, "CS2_182", "CS2_029" }, p1Class: CardClass.DRUID, seed: 379);
        var p1 = game.Player1;
        var p2 = game.Player2;
        GiveMana(p1, 10);
        var phial = InHand(p1, SparklingPhial);
        var targets = PlayOptions(p1, phial).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(p2.Hero.Id) && targets.Contains(p1.Hero.Id), "any character (including both heroes) is a legal target");
        PlayCard(game, p1, phial, p2.Hero, mana: 4);
        Check(p2.Hero.Health == 28, "Sparkling Phial dealt 2 damage to the enemy hero");
        game.AuraUpdate();
        Check(InHand(p1, "CS2_182").Cost == 2 && InHand(p1, "CS2_029").Cost == 2,
            "the next card this turn costs (2) less (Yeti 4 -> 2, Fireball 4 -> 2)");
        PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_182"), mana: 2);
        game.AuraUpdate();
        Check(p1.HandZone.OfType<Spell>().Single(s => s.Card.Id == "CS2_029").Cost == 4,
            "after playing the next card the discount is consumed (Fireball back to 4)");

        var sp = NewGame(p1Hand: new[] { SparklingPhial, "CS2_182" }, p1Board: new[] { "CS2_142" },
            p1Class: CardClass.DRUID, seed: 383);
        var q = sp.Player1;
        PlayCard(sp, q, InHand(q, SparklingPhial), sp.Player2.Hero, mana: 4);
        Check(sp.Player2.Hero.Health == 27, "with Spell Damage +1 Sparkling Phial dealt 3");
        sp.AuraUpdate();
        Check(InHand(q, "CS2_182").Cost == 1, "the next card costs (3) less (Yeti 4 -> 1)");

        var ds = NewGame(p1Hand: new[] { SparklingPhial, "CS2_182" }, p2Board: new[] { "EX1_008" },
            p1Class: CardClass.DRUID, seed: 389);
        var r = ds.Player1;
        var squire = ds.Player2.BoardZone.Single();
        PlayCard(ds, r, InHand(r, SparklingPhial), squire, mana: 4);
        Check(squire.Zone == ds.Player2.BoardZone && squire.Health == 1 && !squire.HasDivineShield,
            "the Divine Shield absorbed the 2 damage (Squire still a 1/1)");
        ds.AuraUpdate();
        Check(InHand(r, "CS2_182").Cost == 4, "0 damage resolved: no discount");

        var exp = NewGame(p1Hand: new[] { SparklingPhial, "CS2_182" }, p1Class: CardClass.DRUID, seed: 397);
        var s = exp.Player1;
        PlayCard(exp, s, InHand(s, SparklingPhial), exp.Player2.Hero, mana: 4);
        exp.AuraUpdate();
        Check(InHand(s, "CS2_182").Cost == 2, "discount applies this turn");
        EndTurn(exp, s);
        exp.AuraUpdate();
        Check(InHand(s, "CS2_182").Cost == 4, "the next-card discount expires at the end of the turn");
    }

    // ------------------------------------------------------------------ TOY_830

    private static void DrStitchensewStitch()
    {
        var game = NewGame(p1Hand: new[] { DrStitchensew }, p1Class: CardClass.DEATHKNIGHT, seed: 401);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, DrStitchensew), mana: 5);
        var doctor = p1.BoardZone.SingleOrDefault(m => m.Card.Id == DrStitchensew);
        Check(doctor != null && doctor.AttackDamage == 5 && doctor.Health == 4, "Dr. Stitchensew is a 5/4 on board");
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "first Discover offered 5-Cost minions");
        var fiveOffers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(fiveOffers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 5), "first offers are 5-Cost minions");
        string chosenFive = fiveOffers[0].Card.Id;
        int fiveAsset = fiveOffers[0].Card.AssetId;
        Answer(game, p1.Choice.Choices[0]);
        Check(p1.Choice != null, "second Discover opened after picking the 5-Cost minion");
        var threeOffers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(threeOffers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 3), "second offers are 3-Cost minions");
        string chosenThree = threeOffers[0].Card.Id;
        Answer(game, p1.Choice.Choices[0]);
        Check(p1.Choice != null, "third Discover opened after picking the 3-Cost minion");
        var oneOffers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(oneOffers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 1), "third offers are 1-Cost minions");
        string chosenOne = oneOffers[0].Card.Id;
        Answer(game, p1.Choice.Choices[0]);
        Check(p1.Choice == null, "all three Discovers resolved");
        Check(doctor[GameTag.TAG_SCRIPT_DATA_NUM_1] == fiveAsset && doctor[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0 && doctor[GameTag.TAG_SCRIPT_DATA_NUM_3] != 0,
            "the three stitched definitions are stored on Dr. Stitchensew");
        Check(p1.HandZone.Count == 4 && p1.HandZone.All(c => c.Card.Id == "CS2_182"), "stitched cards are not added to hand");
        Check(p1.DeckZone.Count == 16 && p1.BoardZone.Count == 1, "deck and board unchanged besides Dr. Stitchensew");
        Kill(game, doctor);
        var summoned = p1.BoardZone.SingleOrDefault();
        Check(summoned != null && summoned.Card.Id == chosenFive && summoned.Card.Cost == 5 && summoned.Controller == p1,
            "Deathrattle summoned the stitched 5-Cost minion");
        Check(p1.BoardZone.Count == 1, "only the 5-Cost stitch is summoned");
        Check(chosenFive != chosenThree && chosenFive != chosenOne, "the 5-Cost stitch is distinct from the 3-Cost and 1-Cost stitches");
    }

    // ------------------------------------------------------------------ TOY_820

    private static void ForgottenAnimatronicEndTurn()
    {
        var game = NewGame(p1Board: new[] { ForgottenAnimatronic, "CS2_120", "CS2_182" },
            p2Board: new[] { "CS2_182", "CS2_118", "EX1_008" }, seed: 409);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var animatronic = p1.BoardZone.Single(m => m.Card.Id == ForgottenAnimatronic);
        var croc = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var ownYeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var enemyYeti = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var rager = p2.BoardZone.Single(m => m.Card.Id == "CS2_118");
        var squire = p2.BoardZone.Single(m => m.Card.Id == "EX1_008");
        Check(animatronic.AttackDamage == 4 && animatronic.Health == 6, "Forgotten Animatronic is a 4/6");
        EndTurn(game, p1);
        bool crocDead = croc.Zone != p1.BoardZone || croc.IsDead;
        bool squireDead = squire.Zone != p2.BoardZone || squire.IsDead;
        Check(crocDead ^ squireDead, "exactly one of the two minions with less Attack (2-Attack Croc or 1-Attack Squire) was destroyed");
        Check(animatronic.Zone == p1.BoardZone && ownYeti.Zone == p1.BoardZone && enemyYeti.Zone == p2.BoardZone && rager.Zone == p2.BoardZone,
            "minions with Attack >= 4 (both Yetis, Magma Rager) and the Animatronic survive");

        var friendly = NewGame(p1Board: new[] { ForgottenAnimatronic, "CS2_120" }, p2Board: new[] { "CS2_182", "CS2_118" }, seed: 419);
        var q = friendly.Player1;
        var qCroc = q.BoardZone.Single(m => m.Card.Id == "CS2_120");
        EndTurn(friendly, q);
        Check(qCroc.Zone != q.BoardZone || qCroc.IsDead, "when only a friendly minion has less Attack, it is the one destroyed");
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == ForgottenAnimatronic, "Animatronic remains alone on the friendly board");

        var none = NewGame(p1Board: new[] { ForgottenAnimatronic }, p2Board: new[] { "CS2_182", "CS2_118" }, seed: 421);
        var r = none.Player1;
        EndTurn(none, r);
        Check(r.BoardZone.Count == 1 && none.Player2.BoardZone.Count == 2, "no minion with less Attack: nothing is destroyed");
    }

    // ------------------------------------------------------------------ TOY_807

    private static void OwloniusDoubleBonus()
    {
        var game = NewGame(p1Hand: new[] { "CS2_029" }, p1Board: new[] { Owlonius }, p1Class: CardClass.DRUID, seed: 431);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var owlonius = p1.BoardZone.Single();
        Check(owlonius.Card.Id == Owlonius && owlonius.AttackDamage == 6 && owlonius.Health == 6 && owlonius.SpellPower == 1,
            "Owlonius is a 6/6 with printed Spell Damage +1");
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 22, "Fireball dealt 8: base 6 + doubled Spell Damage bonus (1 -> +2)");

        var both = NewGame(p1Hand: new[] { "CS2_029" }, p1Board: new[] { Owlonius, "CS2_142" }, p1Class: CardClass.DRUID, seed: 433);
        var q = both.Player1;
        Check(q.CurrentSpellPower == 2, "Owlonius plus Kobold Geomancer give Spell Damage +2");
        PlayCard(both, q, InHand(q, "CS2_029"), both.Player2.Hero, mana: 4);
        Check(both.Player2.Hero.Health == 20, "with Spell Damage +2 the doubled bonus is +4: Fireball dealt 10");

        var control = NewGame(p1Hand: new[] { "CS2_029" }, p1Board: new[] { "CS2_142" }, p1Class: CardClass.DRUID, seed: 439);
        var r = control.Player1;
        PlayCard(control, r, InHand(r, "CS2_029"), control.Player2.Hero, mana: 4);
        Check(control.Player2.Hero.Health == 23, "without Owlonius, Spell Damage +1 gives the normal +1: Fireball dealt 7");
    }

    // ------------------------------------------------------------------ TOY_512

    private static void CrystalCoveNextSummon()
    {
        var game = NewGame(p1Hand: new[] { CrystalCove, "CS2_182", "CS2_120" }, p1Class: CardClass.ROGUE, seed: 443);
        var p1 = game.Player1;
        PlayCard(game, p1, InHand(p1, CrystalCove), mana: 3);
        var loc = p1.BoardZone.GetLocations().SingleOrDefault();
        Check(loc != null && loc.Card.Id == CrystalCove && loc.Durability == 3, "The Crystal Cove is a 0/3 location");
        Check(LocationRules.Activate(p1, loc), "location activation accepted");
        Check(p1.AppliedEnchantments?.Any(e => e.Card.Id == TreasuresBelow) == true,
            "next-summon tracker actor attached to the controller");
        PlayCard(game, p1, InHand(p1, "CS2_182"), mana: 4);
        var yeti = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(yeti != null && yeti.AttackDamage == 4 && yeti.BaseHealth == 4 && yeti.Health == 4,
            "the next summoned minion has its stats set to 4/4 (Yeti 4/5 -> 4/4)");
        Check(yeti.AppliedEnchantments?.Any(e => e.Card.Id == CovetedCrystals) == true, "official Coveted Crystals actor attached");
        Check(p1.AppliedEnchantments?.Any(e => e.Card.Id == TreasuresBelow) != true, "the tracker is consumed after the first summon");
        PlayCard(game, p1, InHand(p1, "CS2_120"), mana: 2);
        var croc = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_120");
        Check(croc != null && croc.AttackDamage == 2 && croc.Health == 3, "a later minion this turn keeps its printed 2/3 stats");

        var exp = NewGame(p1Hand: new[] { CrystalCove, "CS2_182" }, p1Class: CardClass.ROGUE, seed: 449);
        var q = exp.Player1;
        PlayCard(exp, q, InHand(q, CrystalCove), mana: 3);
        var loc2 = q.BoardZone.GetLocations().Single();
        Check(LocationRules.Activate(q, loc2), "second game activation accepted");
        EndTurn(exp, q);
        Check(q.AppliedEnchantments?.Any(e => e.Card.Id == TreasuresBelow) != true,
            "the tracker expires at the end of the turn if no minion was summoned");
        EndTurn(exp, exp.Player2);
        PlayCard(exp, q, InHand(q, "CS2_182"), mana: 4);
        var yeti2 = q.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(yeti2 != null && yeti2.AttackDamage == 4 && yeti2.Health == 5, "on a later turn the minion keeps its 4/5 stats (no 4/4 override)");
    }

    // ------------------------------------------------------------------ TOY_866

    private static void CorridorSleeperAwakens()
    {
        var game = NewGame(p1Hand: new[] { CorridorSleeper }, p1Board: Repeat("CS2_182", 6),
            p2Board: new[] { "CS2_120" }, seed: 457);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var sacrifices = p1.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(sacrifices.Length == 6, "setup: six friendly Yetis on board and one enemy Crocolisk");
        PlayCard(game, p1, InHand(p1, CorridorSleeper), mana: 1);
        var sleeper = p1.BoardZone.SingleOrDefault(m => m.Card.Id == CorridorSleeper);
        Check(sleeper != null && sleeper.AttackDamage == 3 && sleeper.BaseHealth == 5, "Corridor Sleeper is a 3/5 body");
        Check(sleeper.IsDormant && sleeper[GameTag.DORMANT] == 1 && sleeper.Untouchable, "it starts Dormant and Untouchable");
        Check(sleeper.AppliedEnchantments?.Any(e => e.Card.Id == CreepingCorridors) == true,
            "official Creeping the Corridors actor attached");
        for (int i = 0; i < 6; i++)
        {
            Kill(game, sacrifices[i]);
            Check(sleeper.IsDormant, "after " + (i + 1) + " deaths it is still Dormant");
        }
        Check(p1.BoardZone.Count == 1 && p1.BoardZone.Single().Id == sleeper.Id, "six friendly minions died");
        Kill(game, p2.BoardZone.Single());
        Check(!sleeper.IsDormant && !sleeper.Untouchable && sleeper.Zone == p1.BoardZone, "the seventh death awakens Corridor Sleeper");
        Check(sleeper.AttackDamage == 3 && sleeper.Health == 5, "awakened Corridor Sleeper is still a 3/5");
    }

    // ------------------------------------------------------------------ TOY_960

    private static void JoymancerJepettoCopies()
    {
        var game = NewGame(p1Hand: new[] { JoymancerJepetto, "CS2_065", "CS2_118", "CS2_182" });
        var p1 = game.Player1;
        Check(p1.HandZone.Count == 8, "setup: Jepetto, Voidwalker (1 Attack), Magma Rager (1 Health), Yeti plus four opening Yetis");
        PlayCard(game, p1, InHand(p1, "CS2_065"), mana: 1);
        PlayCard(game, p1, InHand(p1, "CS2_118"), mana: 3);
        PlayCard(game, p1, InHand(p1, "CS2_182"), mana: 4);
        Check(p1.BoardZone.Count == 3, "played a 1-Attack minion, a 1-Health minion and a plain 4/5 Yeti");
        PlayCard(game, p1, InHand(p1, JoymancerJepetto), mana: 8);
        var jepetto = p1.BoardZone.SingleOrDefault(m => m.Card.Id == JoymancerJepetto);
        Check(jepetto != null && jepetto.AttackDamage == 6 && jepetto.Health == 6, "Joymancer Jepetto is a 6/6 on board");
        var copies = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_065" || m.Card.Id == "CS2_118").ToArray();
        Check(copies.Length == 2 && copies.Any(m => m.Card.Id == "CS2_065") && copies.Any(m => m.Card.Id == "CS2_118"),
            "got copies of the 1-Attack Voidwalker and the 1-Health Magma Rager");
        Check(p1.HandZone.Count == 6, "hand: four opening Yetis plus the two qualifying copies");
        Check(p1.HandZone.Count(c => c.Card.Id == "CS2_182") == 4 && p1.HandZone.All(c => c.Zone == p1.HandZone),
            "no copy of the 4/5 Yeti or of Jepetto himself");
        Check(p1.DeckZone.Count == 16, "deck untouched");
    }

    // ------------------------------------------------------------------ TOY_372

    private static void YoggInTheBoxCasts()
    {
        var game = NewGame(p1Hand: new[] { YoggInTheBox }, p1Class: CardClass.MAGE, seed: 461);
        var p1 = game.Player1;
        int before = game.HistoryFacts.Query.Casts().Count();
        PlayCard(game, p1, InHand(p1, YoggInTheBox), mana: 7);
        var casts = game.HistoryFacts.Query.Casts().Skip(before).Where(f => f.Outcome == HistoryCastOutcome.Completed).ToArray();
        var defs = casts.Select(f => f.DefinitionKnown ? f.Definition.ReadDefinition() : null).ToArray();
        Check(casts.Length == 6, "Yogg plus five random spells were cast (got " + casts.Length + ": "
            + string.Join(",", defs.Where(d => d != null).Select(d => d.Id + ":" + d.Cost)) + ")");
        int ownIndex = Array.FindIndex(defs, d => d != null && d.Id == YoggInTheBox);
        Check(ownIndex >= 0, "Yogg in the Box itself is recorded as cast");
        var randomDefs = defs.Where((d, i) => i != ownIndex).ToArray();
        Check(randomDefs.Length == 5 && randomDefs.All(d => d != null && d.Type == CardType.SPELL), "the five random casts are spells");

        var high = NewGame(p1Hand: new[] { YoggInTheBox }, p1Deck: Repeat("CS2_029", 20), p1Class: CardClass.MAGE, seed: 463);
        var q = high.Player1;
        Check(q.DeckZone.All(c => c.Card.Type == CardType.SPELL) && q.DeckZone.Count > 0, "setup: deck has no minions");
        int before2 = high.HistoryFacts.Query.Casts().Count();
        PlayCard(high, q, InHand(q, YoggInTheBox), mana: 7);
        var casts2 = high.HistoryFacts.Query.Casts().Skip(before2).Where(f => f.Outcome == HistoryCastOutcome.Completed).ToArray();
        var defs2 = casts2.Select(f => f.DefinitionKnown ? f.Definition.ReadDefinition() : null).ToArray();
        Check(casts2.Length == 6, "Yogg plus five random spells were cast with a spell-only deck (got " + casts2.Length + ": "
            + string.Join(",", defs2.Where(d => d != null).Select(d => d.Id + ":" + d.Cost)) + ")");
        int ownIndex2 = Array.FindIndex(defs2, d => d != null && d.Id == YoggInTheBox);
        Check(ownIndex2 >= 0, "Yogg in the Box itself is recorded as cast");
        var randomHigh = defs2.Where((d, i) => i != ownIndex2).ToArray();
        Check(randomHigh.Length == 5 && randomHigh.All(d => d != null && d.Type == CardType.SPELL && d.Cost >= 5),
            "with no minions in deck every random spell cast costs (5) or more: "
            + string.Join(",", randomHigh.Select(d => d == null ? "?" : d.Id + ":" + d.Cost)));
    }

    // ------------------------------------------------------------------ TOY_528

    private static void SingAlongBuddyHeroPower()
    {
        var game = NewGame(p1Board: new[] { SingAlongBuddy }, p1Class: CardClass.MAGE, seed: 467);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var buddy = p1.BoardZone.Single();
        Check(buddy.AttackDamage == 2 && buddy.Health == 4, "Sing-Along Buddy is a 2/4");
        GiveMana(p1, 10);
        Check(game.Process(HeroPowerTask.Any(p1, p2.Hero)), "Fireblast hero power accepted");
        Check(p2.Hero.Health == 28, "with Sing-Along Buddy the Mage hero power triggered twice (2 damage to the enemy hero)");
        Check(p1.RemainingMana == 8, "the hero power was paid for only once (2 mana spent)");
        Check(p1.Hero.HeroPower.IsExhausted, "the hero power is exhausted after the single use");

        var plain = NewGame(p1Class: CardClass.MAGE, seed: 479);
        var q = plain.Player1;
        GiveMana(q, 10);
        Check(plain.Process(HeroPowerTask.Any(q, plain.Player2.Hero)), "control hero power accepted");
        Check(plain.Player2.Hero.Health == 29, "without Sing-Along Buddy the hero power triggers once (1 damage)");
    }

    // ------------------------------------------------------------------ MIS_303

    private static void DarkmoonMagicianRandomCast()
    {
        var game = NewGame(p1Hand: new[] { "CS2_029" }, p1Board: new[] { DarkmoonMagician }, p1Class: CardClass.MAGE, seed: 487);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var magician = p1.BoardZone.Single();
        Check(magician.AttackDamage == 2 && magician.Health == 4, "Darkmoon Magician is a 2/4");
        Check(magician.CantBeTargetedBySpells && magician.CantBeTargetedByHeroPowers, "Elusive: cannot be targeted by spells or hero powers");
        int before = game.HistoryFacts.Query.Casts().Count();
        PlayCard(game, p1, InHand(p1, "CS2_029"), p2.Hero, mana: 4);
        Check(p2.Hero.Health == 24, "Fireball dealt 6 to the enemy hero");
        var casts = game.HistoryFacts.Query.Casts().Skip(before).Where(f => f.Outcome == HistoryCastOutcome.Completed).ToArray();
        var defs = casts.Select(f => f.DefinitionKnown ? f.Definition.ReadDefinition() : null).ToArray();
        Check(casts.Length == 2, "Fireball plus one random spell triggered by the Magician were cast (got " + casts.Length + ": "
            + string.Join(",", defs.Where(d => d != null).Select(d => d.Id + ":" + d.Cost)) + ")");
        Check(defs.Any(d => d != null && d.Id == "CS2_029" && d.Cost == 4), "the player's Fireball (Cost 4) is recorded");
        var random = defs.FirstOrDefault(d => d != null && d.Id != "CS2_029");
        Check(random != null && random.Type == CardType.SPELL && random.Cost == 5,
            "the Magician cast a random spell costing (1) more than Fireball (Cost 5)");
    }

    // ------------------------------------------------------------------ MIS_714

    private static void FunhouseMirrorCopyAttack()
    {
        var game = NewGame(p1Hand: new[] { FunhouseMirror }, p1Board: new[] { "CS2_120" }, p2Board: new[] { "CS2_182" },
            p1Class: CardClass.PRIEST, seed: 491);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var original = p2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var ownCroc = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var mirror = InHand(p1, FunhouseMirror);
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, mirror).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(original.Id), "an enemy minion is a legal target");
        Check(!targets.Contains(ownCroc.Id) && !targets.Contains(p1.Hero.Id) && !targets.Contains(p2.Hero.Id),
            "friendly minions and heroes are not legal targets");
        PlayCard(game, p1, mirror, original, mana: 3);
        var copy = p1.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null && copy.AttackDamage == 4 && copy.Health == 1, "a 4/5 copy was summoned for the caster and took 4 combat damage (now 4/1)");
        Check(original.Zone == p2.BoardZone && original.Health == 1, "the copy attacked the original enemy Yeti (5 -> 1)");
        Check(copy.Controller == p1 && original.Controller == p2, "ownership unchanged");
        Check(p2.BoardZone.Count == 1 && p1.BoardZone.Count == 2, "boards: caster's Croc + copy; opponent's damaged Yeti");
        Check(p1.Hero.Health == 30 && p2.Hero.Health == 30, "no hero was damaged");
    }

    // ------------------------------------------------------------------ TOY_529

    private static void WheelOfDeathCountdown()
    {
        var game = NewGame(p1Hand: new[] { WheelOfDeath }, p1Class: CardClass.WARLOCK, seed: 499);
        var p1 = game.Player1;
        var p2 = game.Player2;
        int deckBefore = p1.DeckZone.Count;
        Check(deckBefore == 16, "setup: sixteen Yetis remain in the deck");
        PlayCard(game, p1, InHand(p1, WheelOfDeath), mana: 8);
        Check(p1.DeckZone.Count == 0, "Wheel of DEATH destroyed the caster's entire deck");
        Check(p1.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == deckBefore, "the destroyed deck cards went to the graveyard");
        Check(p2.Hero.AppliedEnchantments?.Any(e => e.Card.Id == WheelOfDeathCounter) == true, "Wheel of Death Counter attached to the enemy hero");
        var counter = p2.Hero.AppliedEnchantments.Single(e => e.Card.Id == WheelOfDeathCounter);
        Check(counter[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5, "the counter starts at 5 turns");
        Check(game.State == State.RUNNING && p2.PlayState == PlayState.PLAYING, "the game continues after the wheel starts turning");
        for (int i = 1; i <= 4; i++)
        {
            EndTurn(game, p1);
            Check(game.State == State.RUNNING && p2.PlayState == PlayState.PLAYING, "tick " + i + ": the enemy hero is still alive");
            Check(counter[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5 - i, "counter decremented to " + (5 - i) + " at the enemy's turn start");
            EndTurn(game, p2);
        }
        Check(game.State == State.RUNNING && p2.PlayState == PlayState.PLAYING, "after four enemy turns the wheel has not finished");
        EndTurn(game, p1);
        Check(game.State == State.COMPLETE, "the fifth enemy turn start destroys the enemy hero and ends the game");
        Check(p2.PlayState == PlayState.LOST && p1.PlayState == PlayState.WON, "the Wheel's caster wins");
        Check(p1.Hero.Health > 0, "the caster is still alive");
    }

    // ------------------------------------------------------------------ TOY_385

    private static void TimewinderZarimiExtraTurn()
    {
        var game = NewGame(p1Hand: new[] { TimewinderZarimi, "BRM_004", "BRM_004", "BRM_004", "BRM_004", "BRM_004" },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "BRM_004", "BRM_004", "BRM_004", TimewinderZarimi }).ToArray(),
            p1Class: CardClass.PRIEST, seed: 503);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(p1.HandZone.Count == 10, "setup: Zarimi, five Twilight Whelps and four opening Yetis in hand; 3 Whelps + Zarimi in deck");
        for (int i = 0; i < 8; i++)
        {
            IPlayable whelp = i < 5 ? p1.HandZone.First(c => c.Card.Id == "BRM_004") : Generic.Draw(p1);
            Check(whelp != null && whelp.Card.Id == "BRM_004", "Whelp #" + (i + 1) + " is in hand");
            PlayCard(game, p1, whelp, mana: 1);
            var onBoard = p1.BoardZone.FirstOrDefault(m => m.Card.Id == "BRM_004");
            Check(onBoard != null, "Whelp #" + (i + 1) + " entered the board");
            Kill(game, onBoard);
        }
        Check(p1.BoardZone.Count == 0 && p1.HandZone.Count == 5, "eight Dragons were played; hand has Zarimi plus four Yetis");
        var zarimi = InHand(p1, TimewinderZarimi);
        Check(zarimi.Card.IsRace(Race.DRAGON) && zarimi.Card.Cost == 5, "Timewinder Zarimi is a 5-Cost Dragon");
        PlayCard(game, p1, zarimi, mana: 5);
        var body = p1.BoardZone.SingleOrDefault(m => m.Card.Id == TimewinderZarimi);
        Check(body != null && body.AttackDamage == 4 && body.Health == 6, "Timewinder Zarimi is a 4/6 on board");
        EndTurn(game, p1);
        Check(game.CurrentPlayer == p1 && game.State == State.RUNNING, "after playing 8 other Dragons, Zarimi grants the caster an extra turn");
        var second = p1.HandZone.OfType<Minion>().FirstOrDefault(m => m.Card.Id == TimewinderZarimi);
        if (second == null) second = Generic.Draw(p1) as Minion;
        Check(second != null && second.Card.Id == TimewinderZarimi && second.Zone == p1.HandZone, "the second Zarimi is in hand for the extra turn");
        PlayCard(game, p1, second, mana: 5);
        Check(p1.BoardZone.Count(m => m.Card.Id == TimewinderZarimi) == 2, "the second Zarimi resolved its Battlecry on the extra turn");
        EndTurn(game, p1);
        Check(game.CurrentPlayer == p2, "once per game: the second Zarimi does not grant another extra turn");

        var seven = NewGame(p1Hand: new[] { TimewinderZarimi, "BRM_004", "BRM_004", "BRM_004", "BRM_004", "BRM_004" },
            p1Deck: Repeat("CS2_182", 4).Concat(new[] { "BRM_004", "BRM_004" }).ToArray(), p1Class: CardClass.PRIEST, seed: 509);
        var q = seven.Player1;
        for (int i = 0; i < 7; i++)
        {
            IPlayable whelp = i < 5 ? q.HandZone.First(c => c.Card.Id == "BRM_004") : Generic.Draw(q);
            PlayCard(seven, q, whelp, mana: 1);
            Kill(seven, q.BoardZone.First(m => m.Card.Id == "BRM_004"));
        }
        PlayCard(seven, q, InHand(q, TimewinderZarimi), mana: 5);
        EndTurn(seven, q);
        Check(seven.CurrentPlayer == seven.Player2, "with only 7 other Dragons played, Zarimi does not grant an extra turn");
    }

    // ------------------------------------------------------------------ TOY_645

    private static void OpalSpellstoneUpgrades()
    {
        var plain = NewGame(p1Hand: new[] { OpalSpellstone }, p1Class: CardClass.DEMONHUNTER, seed: 521);
        var q = plain.Player1;
        Check(q.HandZone.Count == 5 && q.DeckZone.Count == 16, "setup: spellstone plus four opening Yetis; sixteen Yetis in deck");
        PlayCard(plain, q, InHand(q, OpalSpellstone), mana: 2);
        Check(q.HandZone.Count == 5 && q.HandZone.Count(c => c.Card.Id == "CS2_182") == 5,
            "Lesser Opal Spellstone drew 1 card (four opening Yetis + 1 drawn)");
        Check(q.DeckZone.Count == 15, "one card left the deck");

        var game = NewGame(p1Hand: new[] { OpalSpellstone, "CS2_045", "CS2_045", "CS2_045" },
            p1Class: CardClass.DEMONHUNTER, seed: 523);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var stone = InHand(p1, OpalSpellstone);
        Check(p1.HandZone.Count == 8 && p2.Hero.Health == 30, "setup: spellstone, three Rockbiter Weapons and four opening Yetis");
        for (int i = 1; i <= 3; i++)
        {
            GiveMana(p1, 10);
            PlayCard(game, p1, p1.HandZone.First(c => c.Card.Id == "CS2_045"), p1.Hero, mana: 2);
            HeroAttack(game, p1, p2.Hero);
            if (i < 3)
            {
                Check(stone.Card.Id == OpalSpellstone && stone[GameTag.TAG_SCRIPT_DATA_NUM_2] == i,
                    "after " + i + " hero attack(s) the spellstone is still Lesser with " + i + "/3 progress");
                EndTurn(game, p1);
                EndTurn(game, p2);
            }
        }
        Check(stone.Card.Id == OpalSpellstoneUpgraded, "after 3 hero attacks the spellstone upgraded to Opal Spellstone");
        Check(stone[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0, "the upgrade resets the attack counter");
        Check(p2.Hero.Health == 21, "three hero attacks with Rockbiter Weapon dealt 9 damage to the enemy hero");
        var handBefore = p1.HandZone.Count;
        int deckBefore = p1.DeckZone.Count;
        PlayCard(game, p1, stone, mana: 2);
        Check(p1.DeckZone.Count == deckBefore - 2, "Opal Spellstone drew 2 cards");
        Check(p1.HandZone.Count == handBefore - 1 + 2, "hand: played upgraded spellstone then drew two cards");

        var second = NewGame(p1Hand: new[] { OpalSpellstoneUpgraded, "CS2_045", "CS2_045", "CS2_045" },
            p1Class: CardClass.DEMONHUNTER, seed: 541);
        var r = second.Player1;
        var opp = second.Player2;
        var st2 = InHand(r, OpalSpellstoneUpgraded);
        for (int i = 1; i <= 3; i++)
        {
            GiveMana(r, 10);
            PlayCard(second, r, r.HandZone.First(c => c.Card.Id == "CS2_045"), r.Hero, mana: 2);
            HeroAttack(second, r, opp.Hero);
            if (i < 3)
            {
                Check(st2.Card.Id == OpalSpellstoneUpgraded && st2[GameTag.TAG_SCRIPT_DATA_NUM_2] == i,
                    "after " + i + " hero attack(s) Opal Spellstone shows " + i + "/3 progress");
                EndTurn(second, r);
                EndTurn(second, opp);
            }
        }
        Check(st2.Card.Id == OpalSpellstoneGreater, "three more hero attacks upgrade Opal Spellstone into Greater Opal Spellstone");
        var handBefore2 = r.HandZone.Count;
        int deckBefore2 = r.DeckZone.Count;
        PlayCard(second, r, st2, mana: 2);
        Check(r.DeckZone.Count == deckBefore2 - 3, "Greater Opal Spellstone drew 3 cards");
        Check(r.HandZone.Count == handBefore2 - 1 + 3, "hand: played Greater spellstone then drew three cards");
    }

    // ------------------------------------------------------------------ TOY_825

    private static void SpinelSpellstoneUpgrades()
    {
        var game = NewGame(p1Hand: new[] { SpinelSpellstone, "TOY_827", "CS2_182" }, p1Class: CardClass.DEATHKNIGHT, seed: 547);
        var p1 = game.Player1;
        var zombie = p1.HandZone.OfType<Minion>().Single(m => m.Card.Id == "TOY_827");
        Check(zombie.Card.IsRace(Race.UNDEAD) && zombie.AttackDamage == 3 && zombie.BaseHealth == 2,
            "setup: Shambling Zombietank (Undead 3/2) in hand");
        PlayCard(game, p1, InHand(p1, SpinelSpellstone), mana: 1);
        Check(zombie.Zone == p1.HandZone && zombie.AttackDamage == 4 && zombie.BaseHealth == 3,
            "Lesser Spinel Spellstone gave Undead in hand +1/+1 (Zombietank 3/2 -> 4/3)");
        Check(zombie.AppliedEnchantments?.Any(e => e.Card.Id == LesserSoulbind) == true, "official Lesser Soulbind actor attached");
        var handYetis = p1.HandZone.OfType<Minion>().Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(handYetis.Length == 5 && handYetis.All(m => m.AttackDamage == 4 && m.BaseHealth == 5), "non-Undead Yetis in hand are untouched");

        var mid = NewGame(p1Hand: new[] { SpinelSpellstone, "TOY_827" }, p1Class: CardClass.DEATHKNIGHT, seed: 557);
        var q = mid.Player1;
        var stone = InHand(q, SpinelSpellstone);
        var z2 = q.HandZone.OfType<Minion>().Single(m => m.Card.Id == "TOY_827");
        CorpseRules.Gain(q, 5);
        Check(stone.Card.Id == SpinelSpellstoneUpgraded && stone.Zone == q.HandZone,
            "gaining 5 Corpses upgraded the Lesser Spinel Spellstone to Spinel Spellstone");
        Check(stone[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0, "upgrade resets the Corpse progress");
        PlayCard(mid, q, stone, mana: 1);
        Check(z2.AttackDamage == 5 && z2.BaseHealth == 4 && z2.AppliedEnchantments?.Any(e => e.Card.Id == Soulbind) == true,
            "Spinel Spellstone gave Undead in hand +2/+2 (Zombietank 3/2 -> 5/4)");

        var high = NewGame(p1Hand: new[] { SpinelSpellstone, "TOY_827" }, p1Class: CardClass.DEATHKNIGHT, seed: 563);
        var r = high.Player1;
        var st = InHand(r, SpinelSpellstone);
        var z3 = r.HandZone.OfType<Minion>().Single(m => m.Card.Id == "TOY_827");
        CorpseRules.Gain(r, 3);
        Check(st.Card.Id == SpinelSpellstone && st[GameTag.TAG_SCRIPT_DATA_NUM_2] == 3, "3 Corpses gained: still Lesser with 3/5 progress");
        CorpseRules.Gain(r, 2);
        Check(st.Card.Id == SpinelSpellstoneUpgraded && st[GameTag.TAG_SCRIPT_DATA_NUM_2] == 0,
            "2 more Corpses complete the first upgrade (3+2=5)");
        CorpseRules.Gain(r, 7);
        Check(st.Card.Id == SpinelSpellstoneGreater && st[GameTag.TAG_SCRIPT_DATA_NUM_2] == 2,
            "7 more Corpses upgrade to Greater Spinel Spellstone and carry 2 progress");
        PlayCard(high, r, st, mana: 1);
        Check(z3.AttackDamage == 6 && z3.BaseHealth == 5 && z3.AppliedEnchantments?.Any(e => e.Card.Id == GreaterSoulbind) == true,
            "Greater Spinel Spellstone gave Undead in hand +3/+3 (Zombietank 3/2 -> 6/5)");
    }

    // ------------------------------------------------------------------ TOY_943

    private static void RumbleEnthusiastHandEdges()
    {
        var game = NewGame(p1Hand: new[] { "CS2_182", "CS2_120", "CS2_065", "CS2_118" },
            p1Board: new[] { RumbleEnthusiast }, p1Class: CardClass.MAGE, seed: 571);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var rumble = p1.BoardZone.Single();
        Check(rumble.Card.Id == RumbleEnthusiast && rumble.AttackDamage == 2 && rumble.Health == 5, "Rumble Enthusiast is a 2/5 on board");
        Check(p1.HandZone.Count == 8, "setup: four specified minions plus four opening Yetis in hand");
        var left = p1.HandZone[0];
        PlayCard(game, p1, left, mana: 4);
        Check(p2.Hero.Health == 29, "playing the left-most card dealt 1 damage to a random enemy (enemy hero, no minions)");
        var right = p1.HandZone[p1.HandZone.Count - 1];
        PlayCard(game, p1, right, mana: 4);
        Check(p2.Hero.Health == 28, "playing the right-most card dealt 1 damage to a random enemy");
        Check(p1.HandZone.Count == 6, "two cards played; six remain in hand");
        var middle = p1.HandZone[2];
        PlayCard(game, p1, middle, mana: 4);
        Check(p2.Hero.Health == 28, "playing a card that was neither left-most nor right-most deals no damage");
    }

    // ------------------------------------------------------------------ TOY_511

    private static void ShoplifterGoldbeardCopy()
    {
        var game = NewGame(p1Hand: new[] { "CS2_146" }, p1Board: new[] { ShoplifterGoldbeard }, p1Class: CardClass.ROGUE, seed: 577);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var goldbeard = p1.BoardZone.Single();
        Check(goldbeard.Card.Id == ShoplifterGoldbeard && goldbeard.AttackDamage == 5 && goldbeard.Health == 5,
            "Shoplifter Goldbeard is a 5/5 on board");
        Check(goldbeard.Card.IsRace(Race.PIRATE), "Shoplifter Goldbeard is a Pirate");
        var deckhand = InHand(p1, "CS2_146");
        Check(deckhand.Card.IsRace(Race.PIRATE) && deckhand.Card.Name == "Southsea Deckhand", "Southsea Deckhand is a 1-Cost 2/1 Pirate");
        PlayCard(game, p1, deckhand, mana: 1);
        Check(p2.Hero.Health == 28, "the summoned copy attacked the enemy hero for 2 (no enemy minions)");
        Check(p1.BoardZone.Count == 2, "only Goldbeard and the original Deckhand remain: the attacking copy died");
        var originals = p1.BoardZone.Where(m => m.Card.Id == "CS2_146").ToArray();
        Check(originals.Length == 1 && originals[0].AttackDamage == 2 && originals[0].Health == 1 && originals[0].Controller == p1,
            "the original Deckhand is untouched as a 2/1");
        Check(p1.BoardZone.Any(m => m.Card.Id == ShoplifterGoldbeard), "Shoplifter Goldbeard stays on board");
        Check(p1.BoardZone.Count(m => m.Card.IsRace(Race.PIRATE)) == 2,
            "no chain reaction: exactly two Pirates remain on board (Goldbeard and the original Deckhand)");
    }

    // ------------------------------------------------------------------ TOY_601

    private static void FactoryAssemblybotTurnEnd()
    {
        var game = NewGame(p1Board: new[] { FactoryAssemblybot }, seed: 587);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var bot = p1.BoardZone.Single();
        Check(bot.Card.Id == FactoryAssemblybot && bot.AttackDamage == 6 && bot.Health == 7, "Factory Assemblybot is a 6/7 on board");
        EndTurn(game, p1);
        Check(p2.Hero.Health == 24, "end of turn: the summoned 6/7 Copybot attacked the enemy hero for 6");
        var copybot = p1.BoardZone.SingleOrDefault(m => m.Card.Id == Copybot);
        Check(copybot != null && copybot.AttackDamage == 6 && copybot.Health == 7 && copybot.Controller == p1,
            "Copybot is a 6/7 on the caster's board");
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Any(m => m.Card.Id == FactoryAssemblybot),
            "board: Factory Assemblybot plus the surviving Copybot");

        var miniGame = NewGame(p1Hand: new[] { FactoryAssemblybot }, seed: 593);
        var q = miniGame.Player1;
        PlayCard(miniGame, q, InHand(q, FactoryAssemblybot), mana: 10);
        var mini = q.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == FactoryAssemblybotMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added the 1/1 Factory Assemblybot Mini costing (1)");

        var solo = NewGame(p1Hand: new[] { FactoryAssemblybotMini }, seed: 599);
        var r = solo.Player1;
        PlayCard(solo, r, InHand(r, FactoryAssemblybotMini), mana: 1);
        Check(r.BoardZone.Count == 1 && r.BoardZone.Single().Card.Id == FactoryAssemblybotMini, "the 1/1 Mini token is on board alone");
        EndTurn(solo, r);
        Check(solo.Player2.Hero.Health == 24, "the Mini's end-of-turn listener also summons a Copybot that attacks the enemy hero for 6");
        Check(r.BoardZone.Count == 2 && r.BoardZone.Any(m => m.Card.Id == Copybot) && r.BoardZone.Any(m => m.Card.Id == FactoryAssemblybotMini),
            "board after the Mini's trigger: the Mini plus the surviving 6/7 Copybot");
    }

    // ------------------------------------------------------------------ TOY_522

    private static void WatercannonPirateAttack()
    {
        var game = NewGame(p1Hand: new[] { Watercannon }, p1Class: CardClass.ROGUE, seed: 601);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, Watercannon), mana: 4);
        var weapon = p1.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Watercannon && weapon.AttackDamage == 3 && weapon.Durability == 3, "Watercannon is a 3/3 weapon");
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 26, "first hero attack: 3 weapon damage + 1 damage from the summoned 1/1 Pirate (30 -> 26)");
        Check(weapon.Durability == 2 && p1.Hero.Weapon == weapon, "the weapon has 2 Durability left");
        var first = p1.BoardZone.SingleOrDefault(m => m.Card.Id == Waterslider);
        Check(first != null && first.AttackDamage == 1 && first.Health == 1 && first.Card.IsRace(Race.PIRATE) && first.Controller == p1,
            "a 1/1 Pirate (Waterslider) was summoned and stayed on board");
        EndTurn(game, p1);
        EndTurn(game, p2);
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 22, "second hero attack: another 4 total damage (26 -> 22)");
        Check(p1.BoardZone.Count(m => m.Card.Id == Waterslider) == 2, "a second 1/1 Pirate joined the board");
        EndTurn(game, p1);
        EndTurn(game, p2);
        HeroAttack(game, p1, p2.Hero);
        Check(p2.Hero.Health == 18, "third hero attack (final Durability): another 4 total damage (22 -> 18)");
        Check(p1.BoardZone.Count(m => m.Card.Id == Waterslider) == 3,
            "a third 1/1 Pirate was summoned even on the weapon's last Durability");
        Check(p1.Hero.Weapon == null || p1.Hero.Weapon.Durability <= 0, "the 3-Durability Watercannon broke after its third attack");
    }

    // ------------------------------------------------------------------ TOY_603

    private static void WreckEmAndDeckEmCopy()
    {
        var game = NewGame(p1Hand: new[] { WreckEmAndDeckEm }, p1Board: new[] { "CORE_GVG_085", "CS2_120" },
            p1Class: CardClass.WARRIOR, seed: 607);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var annoy = p1.BoardZone.Single(m => m.Card.Id == "CORE_GVG_085");
        var croc = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var spell = InHand(p1, WreckEmAndDeckEm);
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, spell).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(annoy.Id), "a friendly Mech is a legal target");
        Check(!targets.Contains(croc.Id) && !targets.Contains(p1.Hero.Id) && !targets.Contains(p2.Hero.Id),
            "non-Mech friendly minions and heroes are not legal targets");
        PlayCard(game, p1, spell, annoy, mana: 3);
        Check(p2.Hero.Health == 29, "the summoned Annoy-o-Tron copy attacked the enemy hero for 1 (no enemy minions)");
        Check(p1.BoardZone.Count == 2 && p1.BoardZone.Count(m => m.Card.Id == "CORE_GVG_085") == 1,
            "the attacking copy died; only the original Annoy-o-Tron and Croc remain");
        Check(annoy.Zone == p1.BoardZone && annoy.HasDivineShield && annoy.Health == 2, "the original Annoy-o-Tron is untouched (1/2 with Divine Shield)");
        Check(croc.Zone == p1.BoardZone && croc.Health == 3, "the friendly Crocolisk is untouched");
    }

    // ------------------------------------------------------------------ TOY_640

    private static void WorkshopMishapExcess()
    {
        var game = NewGame(p1Hand: new[] { "CS2_182", WorkshopMishap, "CS2_120" },
            p2Board: new[] { "CS2_182", "CS2_120", "CS2_182" }, p1Class: CardClass.DEMONHUNTER, seed: 613);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var order = p2.BoardZone.GetAll().OrderBy(m => m.ZonePosition).ToArray();
        Check(order.Length == 3 && order[1].Card.Id == "CS2_120" && order[0].Card.Id == "CS2_182" && order[2].Card.Id == "CS2_182",
            "setup: enemy board is Yeti, Crocolisk, Yeti; Blind Box-style middle hand position for the spell");
        var leftYeti = order[0];
        var croc = order[1];
        var rightYeti = order[2];
        int mishapIdx = p1.HandZone.ToList().FindIndex(c => c.Card.Id == WorkshopMishap);
        Check(mishapIdx > 0 && mishapIdx < p1.HandZone.Count - 1 && p1.HandZone.Count == 7, "Workshop Mishap is in the middle of the hand (not Outcast)");
        PlayCard(game, p1, InHand(p1, WorkshopMishap), croc, mana: 4);
        Check(croc.Zone != p2.BoardZone, "the 2/3 Crocolisk died to 5 damage");
        Check(p2.BoardZone.Count == 2 && leftYeti.Zone == p2.BoardZone && rightYeti.Zone == p2.BoardZone,
            "both neighboring Yetis remain on board");
        Check(leftYeti.Health == 3 && rightYeti.Health == 3, "both neighbors took the 2 excess damage (Yetis 5 -> 3)");
        Check(p1.Hero.Health == 30 && p1.HandZone.Count == 6, "not Outcast: no Lifesteal; no extra cards");

        var outcastGame = NewGame(p1Hand: new[] { "CS2_182" },
            p1Deck: Repeat("CS2_182", 3).Concat(new[] { WorkshopMishap, "CS2_182", "CS2_182" }).ToArray(),
            p2Board: new[] { "CS2_182" }, p1Class: CardClass.DEMONHUNTER, seed: 617);
        var q = outcastGame.Player1;
        var opp = outcastGame.Player2;
        DamageHero(outcastGame, q, 10);
        var target = opp.BoardZone.Single();
        Check(q.HandZone.Count == 5 && q.HandZone[4].Card.Id == WorkshopMishap, "setup: Workshop Mishap is the right-most card (Outcast active)");
        Check(q.Hero.Health == 20 && target.Health == 5, "caster at 20 Health; enemy Yeti at 5 Health");
        PlayCard(outcastGame, q, InHand(q, WorkshopMishap), target, mana: 4);
        Check(opp.BoardZone.Count == 0, "the Yeti died to 5 damage");
        Check(q.Hero.Health == 25, "Outcast Lifesteal healed the caster for the 5 damage dealt (20 -> 25)");

        var plain = NewGame(p1Hand: new[] { "CS2_182", WorkshopMishap, "CS2_120" }, p2Board: new[] { "CS2_182" },
            p1Class: CardClass.DEMONHUNTER, seed: 619);
        var r = plain.Player1;
        var enemy = plain.Player2;
        DamageHero(plain, r, 10);
        var t2 = enemy.BoardZone.Single();
        int controlIdx = r.HandZone.ToList().FindIndex(c => c.Card.Id == WorkshopMishap);
        Check(controlIdx > 0 && controlIdx < r.HandZone.Count - 1 && r.HandZone.Count == 7, "control: Workshop Mishap is in the middle of hand");
        PlayCard(plain, r, InHand(r, WorkshopMishap), t2, mana: 4);
        Check(enemy.BoardZone.Count == 0, "control: the Yeti also died to 5 damage");
        Check(r.Hero.Health == 20, "not Outcast: no Lifesteal, caster stays at 20 Health");
    }

    // ------------------------------------------------------------------ TOY_643

    private static void BlindBoxOutcast()
    {
        var randomGame = NewGame(p1Hand: new[] { "CS2_182", BlindBox, "CS2_120" }, p1Class: CardClass.DEMONHUNTER, seed: 627);
        var p1 = randomGame.Player1;
        int boxIdx = p1.HandZone.ToList().FindIndex(c => c.Card.Id == BlindBox);
        Check(p1.HandZone.Count == 7 && boxIdx > 0 && boxIdx < 6, "setup: Blind Box in the middle of a seven-card hand (not Outcast)");
        PlayCard(randomGame, p1, InHand(p1, BlindBox), mana: 2);
        Check(p1.Choice == null, "non-Outcast Blind Box opens no Discover");
        Check(p1.HandZone.Count == 8, "played one card and got two random Demons");
        var randoms = p1.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON)).ToArray();
        Check(randoms.Length == 2 && randoms.All(m => m.Card.Type == CardType.MINION && m.Card.Implemented && m.Controller == p1),
            "exactly two implemented Demon minions were added to hand");

        var game = NewGame(p1Hand: new[] { "CS2_182" },
            p1Deck: Repeat("CS2_182", 3).Concat(new[] { BlindBox, "CS2_182", "CS2_182" }).ToArray(),
            p1Class: CardClass.DEMONHUNTER, seed: 631);
        var q = game.Player1;
        Check(q.HandZone.Count == 5 && q.HandZone[4].Card.Id == BlindBox, "setup: Blind Box is the right-most card of five (Outcast active)");
        PlayCard(game, q, InHand(q, BlindBox), mana: 2);
        Check(q.Choice != null && q.Choice.Choices.Count >= 1, "Outcast: first Discover opened");
        var offers1 = q.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers1.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.DEMON) && o.Card.Implemented),
            "first Discover offers only implemented Demon minions");
        Check(offers1.Select(o => o.Card.Id).Distinct().Count() == offers1.Length, "distinct Demons offered");
        string picked1 = offers1[0].Card.Id;
        Answer(game, q.Choice.Choices[0]);
        Check(q.Choice != null && q.Choice.Choices.Count >= 1, "Outcast: second Discover opened");
        var offers2 = q.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers2.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.DEMON) && o.Card.Implemented),
            "second Discover offers only implemented Demon minions");
        string picked2 = offers2[0].Card.Id;
        Answer(game, q.Choice.Choices[0]);
        game.AuraUpdate();
        Check(q.Choice == null, "both Discovers resolved");
        Check(q.HandZone.Count == 6, "hand: four Yetis plus the two Discovered Demons");
        var demons = q.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON)).ToArray();
        Check(demons.Length == 2 && demons.All(m => m.Controller == q), "two Demon minions were added to hand");
        Check(demons.Any(m => m.Card.Id == picked1) && demons.Any(m => m.Card.Id == picked2),
            "the added Demons are the two chosen Discoveries");
    }

    // ------------------------------------------------------------------ TOY_312

    private static void NostalgicGnomeExactLethal()
    {
        var game = NewGame(p1Board: new[] { NostalgicGnome }, p2Board: new[] { "EX1_405" }, p1Class: CardClass.WARRIOR, seed: 641);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var gnome = p1.BoardZone.Single();
        var target = p2.BoardZone.Single();
        Check(gnome.Card.Id == NostalgicGnome && gnome.AttackDamage == 4 && gnome.Health == 4 && gnome.IsRush,
            "Nostalgic Gnome is a 4/4 with Rush");
        Check(target.Card.Id == "EX1_405" && target.AttackDamage == 0 && target.Health == 4, "target: Shieldbearer is a 0/4");
        int handBefore = p1.HandZone.Count;
        int deckBefore = p1.DeckZone.Count;
        var attack = p1.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && task.Source?.Id == gnome.Id && task.Target?.Id == target.Id);
        Check(attack != null && game.Process(attack), "the Gnome attacked the 0/4 Shieldbearer");
        Check(target.Zone != p2.BoardZone, "the Shieldbearer died from exactly 4 damage");
        Check(p1.HandZone.Count == handBefore + 1 && p1.DeckZone.Count == deckBefore - 1, "exact lethal on your turn drew a card");
        Check(gnome.Zone == p1.BoardZone && gnome.Health == 4, "the 0-Attack Shieldbearer dealt no damage back");

        var over = NewGame(p1Board: new[] { NostalgicGnome }, p2Board: new[] { "CS2_118" }, p1Class: CardClass.WARRIOR, seed: 643);
        var q = over.Player1;
        var rager = over.Player2.BoardZone.Single();
        int h = q.HandZone.Count;
        var atk = q.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && task.Source?.Id == q.BoardZone.Single().Id && task.Target?.Id == rager.Id);
        Check(atk != null && over.Process(atk), "the Gnome attacked the 5/1 Magma Rager");
        Check(rager.Zone != over.Player2.BoardZone, "the 5/1 Magma Rager died (overkill)");
        Check(q.HandZone.Count == h, "overkill (4 damage to a 1-Health minion) is not exact lethal: no card drawn");

        var non = NewGame(p1Board: new[] { NostalgicGnome }, p2Board: new[] { "CS2_182" }, p1Class: CardClass.WARRIOR, seed: 647);
        var r = non.Player1;
        var yeti = non.Player2.BoardZone.Single();
        int h2 = r.HandZone.Count;
        var atk2 = r.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Target?.Id == yeti.Id);
        Check(atk2 != null && non.Process(atk2), "the Gnome attacked the 4/5 Yeti");
        Check(yeti.Zone == non.Player2.BoardZone && yeti.Health == 1 && r.HandZone.Count == h2, "non-lethal 4 damage draws no card");

        var opp = NewGame(p1Board: new[] { NostalgicGnome }, p2Board: new[] { "EX1_402" }, p1Class: CardClass.WARRIOR, seed: 653);
        var a = opp.Player1;
        var b = opp.Player2;
        var gn = a.BoardZone.Single();
        var armorsmith = b.BoardZone.Single();
        Check(armorsmith.Card.Id == "EX1_402" && armorsmith.AttackDamage == 1 && armorsmith.Health == 4,
            "opponent's Armorsmith is a 1/4");
        int h3 = a.HandZone.Count;
        EndTurn(opp, a);
        var enemyAttack = b.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && task.Source?.Id == armorsmith.Id && task.Target?.Id == gn.Id);
        Check(enemyAttack != null && opp.Process(enemyAttack), "on the opponent's turn the Armorsmith attacked the Gnome");
        Check(armorsmith.Zone != b.BoardZone && armorsmith.IsDead, "the Armorsmith died to the Gnome's 4 damage (exact lethal from 4 Health)");
        Check(a.HandZone.Count == h3, "exact lethal on the opponent's turn: no card drawn");

        var miniGame = NewGame(p1Board: new[] { NostalgicGnomeMini }, p2Board: new[] { "CS2_118" }, p1Class: CardClass.WARRIOR, seed: 659);
        var m = miniGame.Player1;
        var mini = m.BoardZone.Single();
        var rager2 = miniGame.Player2.BoardZone.Single();
        Check(mini.Card.Id == NostalgicGnomeMini && mini.IsRush && mini.AttackDamage == 1 && mini.Health == 1,
            "Nostalgic Gnome Mini is a 1/1 with Rush");
        int h4 = m.HandZone.Count;
        var miniAtk = m.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && task.Source?.Id == mini.Id && task.Target?.Id == rager2.Id);
        Check(miniAtk != null && miniGame.Process(miniAtk), "the Mini attacked the 5/1 Magma Rager");
        Check(rager2.Zone != miniGame.Player2.BoardZone && m.HandZone.Count == h4 + 1,
            "the Mini's exact lethal 1 damage also drew a card");
    }

    // ------------------------------------------------------------------ MIS_025

    private static void ReplicatorInatorCopies()
    {
        var game = NewGame(p1Board: new[] { ReplicatorInator }, p1Hand: new[] { "CS2_118", "CS2_182" },
            p1Class: CardClass.WARRIOR, seed: 661);
        var p1 = game.Player1;
        var rep = p1.BoardZone.Single();
        Check(rep.Card.Id == ReplicatorInator && rep.AttackDamage == 5 && rep.Health == 5 && rep.Card.IsRace(Race.MECHANICAL),
            "The Replicator-inator is a 5/5 Mech on board");
        PlayCard(game, p1, InHand(p1, "CS2_118"), mana: 3);
        Check(p1.BoardZone.Count == 3, "playing a 5-Attack Magma Rager made a copy: Replicator-inator + 2 Magma Ragers");
        Check(p1.BoardZone.Count(m => m.Card.Id == "CS2_118") == 2, "the played Magma Rager and its summoned copy are both on board");
        Check(p1.BoardZone.Count(m => m.Card.Id == "CS2_118" && m.AttackDamage == 5 && m.Health == 1 && m.Controller == p1) == 2,
            "both are 5/1 Magma Ragers controlled by the caster");
        PlayCard(game, p1, InHand(p1, "CS2_182"), mana: 4);
        Check(p1.BoardZone.Count == 4 && p1.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1,
            "playing a 4-Attack Yeti does not match the 5 Attack: no copy");

        var miniGame = NewGame(p1Board: new[] { ReplicatorMini }, p1Hand: new[] { "EX1_008", "CS2_182" },
            p1Class: CardClass.WARRIOR, seed: 673);
        var q = miniGame.Player1;
        var mini = q.BoardZone.Single();
        Check(mini.Card.Id == ReplicatorMini && mini.AttackDamage == 1 && mini.Health == 1 && mini.Cost == 1, "Mini token is a 1-Cost 1/1");
        PlayCard(miniGame, q, InHand(q, "EX1_008"), mana: 1);
        Check(q.BoardZone.Count == 3 && q.BoardZone.Count(m => m.Card.Id == "EX1_008") == 2,
            "playing a 1-Attack Argent Squire made a copy of it");
        PlayCard(miniGame, q, InHand(q, "CS2_182"), mana: 4);
        Check(q.BoardZone.Count == 4 && q.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1,
            "a 4-Attack minion does not match the Mini's 1 Attack: no copy");

        var giantGame = NewGame(p1Board: new[] { ReplicatorGigantic }, p1Hand: new[] { "MIS_918t" },
            p1Class: CardClass.WARRIOR, seed: 677);
        var r = giantGame.Player1;
        var giant = r.BoardZone.Single();
        Check(giant.Card.Id == ReplicatorGigantic && giant.AttackDamage == 8 && giant.Health == 8 && giant.Cost == 8,
            "Gigantic token is an 8-Cost 8/8");
        GiveMana(r, 10);
        PlayCard(giantGame, r, InHand(r, "MIS_918t"), mana: 10);
        Check(r.BoardZone.Count == 3 && r.BoardZone.Count(m => m.Card.Id == "MIS_918t") == 2,
            "playing an 8-Attack Gigantic Lightbot made a copy of it");
    }

    // ------------------------------------------------------------------ TOY_607

    private static void InventorBoomResurrect()
    {
        var game = NewGame(p1Hand: new[] { InventorBoom },
            p1Board: new[] { "MIS_918", "MIS_918", "MIS_918t", "CORE_GVG_085" }, p1Class: CardClass.WARRIOR, seed: 683);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var dying = p1.BoardZone.GetAll().ToArray();
        Check(dying.Length == 4, "setup: two Flickering Lightbots (5-Cost), one Gigantic Lightbot (8-Cost) and one Annoy-o-Tron (2-Cost Mech)");
        foreach (var m in dying) Kill(game, m);
        Check(p1.BoardZone.Count == 0, "all four friendly Mechs died");
        Check(p2.Hero.Health == 30, "enemy hero untouched before the Battlecry");
        GiveMana(p1, 10);
        PlayCard(game, p1, InHand(p1, InventorBoom), mana: 8);
        Check(p1.BoardZone.Count(m => m.Card.Id == InventorBoom) == 1, "Inventor Boom (7/7) is on board");
        Check(p1.BoardZone.Count(m => m.Card.Id == "MIS_918") == 1 && p1.BoardZone.Count(m => m.Card.Id == "MIS_918t") == 1,
            "exactly two different Mechs were resurrected: one Flickering Lightbot and one Gigantic Lightbot, despite two Flickering Lightbot deaths");
        Check(p1.BoardZone.All(m => m.Card.Id != "CORE_GVG_085"), "the 2-Cost Annoy-o-Tron is excluded by the (5) or more Cost filter");
        var lightbot = p1.BoardZone.Single(m => m.Card.Id == "MIS_918");
        var giant = p1.BoardZone.Single(m => m.Card.Id == "MIS_918t");
        Check(lightbot.AttackDamage == 3 && lightbot.Health == 3, "the resurrected Flickering Lightbot is a fresh 3/3");
        Check(giant.AttackDamage == 8 && giant.Health == 8, "the resurrected Gigantic Lightbot is a fresh 8/8");
        Check(p2.Hero.Health == 19, "both resurrected Mechs attacked the enemy hero: 3 + 8 = 11 damage (30 -> 19)");
        Check(p1.BoardZone.Count == 3, "board: Inventor Boom plus the two resurrected Mechs");
    }

    // ------------------------------------------------------------------ TOY_520

    private static void ObserverOfMysteriesSecrets()
    {
        var game = NewGame(p1Hand: new[] { ObserverOfMysteries }, p1Class: CardClass.MAGE, seed: 691);
        var p1 = game.Player1;
        var p2 = game.Player2;
        PlayCard(game, p1, InHand(p1, ObserverOfMysteries), mana: 3);
        Check(p1.BoardZone.Any(m => m.Card.Id == ObserverOfMysteries), "Observer of Mysteries (2/2) is on board");
        Check(p1.SecretZone.Count == 2, "Battlecry cast 2 random Secrets (got " + p1.SecretZone.Count + ": "
            + string.Join(",", p1.SecretZone.Select(sec => sec.Card.Id + ":" + sec.Card.Name)) + ")");
        var secrets = p1.SecretZone.ToArray();
        Check(secrets.All(sec => sec.Card.IsSecret && sec.Controller == p1 && sec.Zone == p1.SecretZone),
            "both are Secret spells controlled by the caster");
        Check(secrets.Select(sec => sec.Card.Id).Distinct().Count() == 2, "two different Secrets");
        Check(secrets.All(sec => sec.AppliedEnchantments?.Any(e => e.Card.Id == PonderingWisdom) == true),
            "each cast Secret carries the official Pondering Wisdom actor (TOY_520e)");
        var secretIds = secrets.Select(sec => sec.Id).ToHashSet();
        EndTurn(game, p1);
        Check(game.State == State.RUNNING && p1.SecretZone.Count == 2, "at the opponent's turn start the Secrets are not destroyed yet");
        EndTurn(game, p2);
        Check(p1.SecretZone.Count == 0, "at the start of the caster's next turn the Pondering Wisdom actors destroyed both Secrets");
        Check(secretIds.All(id => game.IdEntityDic.ContainsKey(id) && ((Spell)game.IdEntityDic[id]).Zone == p1.GraveyardZone),
            "the destroyed Secrets went to the caster's graveyard");
        Check(game.State == State.RUNNING, "the game continues after the Secrets are destroyed");
    }

    // ------------------------------------------------------------------ TOY_341

    private static void NostalgicClownConditionalDamage()
    {
        var game = NewGame(p1Hand: new[] { "TOY_356", NostalgicClown }, p1Class: CardClass.WARRIOR, seed: 701);
        var p1 = game.Player1;
        var p2 = game.Player2;
        Check(InHand(p1, "TOY_356") != null && InHand(p1, NostalgicClown) != null,
            "setup: 7-Cost Toyrannosaurus and 5-Cost Nostalgic Clown are both in hand");
        PlayCard(game, p1, InHand(p1, "TOY_356"), mana: 7);
        Check(p1.BoardZone.Any(m => m.Card.Id == "TOY_356"), "played the 7-Cost Toyrannosaurus while holding the Clown");
        PlayCard(game, p1, InHand(p1, NostalgicClown), p2.Hero, mana: 5);
        Check(p2.Hero.Health == 26, "a higher-Cost card was played while holding the Clown: its Battlecry dealt 4 to the enemy hero (30 -> 26)");
        var clown = p1.BoardZone.SingleOrDefault(m => m.Card.Id == NostalgicClown);
        Check(clown != null && clown.AttackDamage == 6 && clown.Health == 5, "Nostalgic Clown is a 6/5 on board");

        var lower = NewGame(p1Hand: new[] { "CS2_182", NostalgicClown }, p1Class: CardClass.WARRIOR, seed: 709);
        var q = lower.Player1;
        var opp = lower.Player2;
        PlayCard(lower, q, InHand(q, "CS2_182"), mana: 4);
        PlayCard(lower, q, InHand(q, NostalgicClown), opp.Hero, mana: 5);
        Check(opp.Hero.Health == 30, "playing only a 4-Cost Yeti while holding the 5-Cost Clown does not satisfy the condition: no damage");
        Check(q.BoardZone.Any(m => m.Card.Id == NostalgicClown) && q.BoardZone.Any(m => m.Card.Id == "CS2_182"),
            "both the Yeti and the Clown are on board");

        var miniGame = NewGame(p1Hand: new[] { NostalgicClown }, p1Class: CardClass.WARRIOR, seed: 719);
        var r = miniGame.Player1;
        var e = miniGame.Player2;
        PlayCard(miniGame, r, InHand(r, NostalgicClown), e.Hero, mana: 5);
        Check(e.Hero.Health == 30, "Clown played with no higher-Cost card played deals no damage");
        var mini = r.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == NostalgicClownMini);
        Check(mini != null && mini.Cost == 1 && mini.AttackDamage == 1 && mini.Health == 1,
            "Miniaturize added the 1-Cost 1/1 Nostalgic Clown Mini to hand");
        PlayCard(miniGame, r, InHand(r, "CS2_182"), mana: 4);
        PlayCard(miniGame, r, mini, e.Hero, mana: 1);
        Check(e.Hero.Health == 26, "after playing a 4-Cost card while holding the Mini, its Battlecry dealt 4 to the enemy hero (30 -> 26)");
        Check(r.BoardZone.Any(m => m.Card.Id == NostalgicClownMini) && r.BoardZone.Any(m => m.Card.Id == NostalgicClown),
            "the Mini token is on board alongside the original Clown");
    }

    // ------------------------------------------------------------------ TOY_803

    private static void JadeDisplayDeathrattle()
    {
        var game = NewGame(p1Board: new[] { JadeDisplay }, p1Class: CardClass.DRUID, seed: 727);
        var p1 = game.Player1;
        var jade = p1.BoardZone.Single();
        Check(jade.Card.Id == JadeDisplay && jade.AttackDamage == 1 && jade.Health == 1, "Jade Display is a 1/1 on board");
        int deckBefore = p1.DeckZone.Count;
        Kill(game, jade);
        Check(p1.BoardZone.Count == 0, "the Jade Display died");
        Check(p1.AppliedEnchantments?.Count(e => e.Card.Id == JadeSales) == 1,
            "the Deathrattle added one official Jade Sales tracker to the controller");
        var copies = p1.DeckZone.OfType<Minion>().Where(m => m.Card.Id == JadeDisplay).ToArray();
        Check(copies.Length == 2 && p1.DeckZone.Count == deckBefore + 2, "two Jade Displays were shuffled into the deck");
        Check(copies.All(m => m.AttackDamage == 2 && m.Health == 2), "both shuffled copies are 2/2 (+1/+1 from one Jade Sales)");
        Check(copies.All(m => m.AppliedEnchantments?.Count(e => e.Card.Id == JadeProfits) == 1),
            "each shuffled copy carries one official Jade Profits (+1/+1) actor");

        var targetCopy = copies[0];
        var drawn = Generic.Draw(p1, targetCopy);
        Check(drawn != null && drawn.Card.Id == JadeDisplay && drawn.Zone == p1.HandZone, "drew one of the buffed copies");
        PlayCard(game, p1, drawn, mana: 1);
        var second = p1.BoardZone.SingleOrDefault(m => m.Card.Id == JadeDisplay);
        Check(second != null && second.AttackDamage == 2 && second.Health == 2, "the played copy is a 2/2 on board");
        Kill(game, second);
        Check(p1.AppliedEnchantments?.Count(e => e.Card.Id == JadeSales) == 2, "the second death added another Jade Sales (two stacks)");
        var after = p1.DeckZone.OfType<Minion>().Where(m => m.Card.Id == JadeDisplay).ToArray();
        Check(after.Length == 3, "the deck now holds the untouched first copy plus two new copies");
        Check(after.All(m => m.AttackDamage == 3 && m.Health == 3), "all three Jade Displays in deck are 3/3 (+1/+1 for each of two deaths)");
        Check(after.All(m => m.AppliedEnchantments?.Count(e => e.Card.Id == JadeProfits) == 2),
            "each deck Jade Display carries two Jade Profits stacks");
    }

    // ------------------------------------------------------------------ TOY_822

    private static void SilkStitchingDiscoverCast()
    {
        var game = NewGame(p1Hand: new[] { SilkStitching }, p1Board: new[] { "CS2_182", "CS2_120" },
            p2Board: new[] { "CS2_120" }, p1Class: CardClass.DEATHKNIGHT, seed: 733);
        var p1 = game.Player1;
        var p2 = game.Player2;
        var yeti = p1.BoardZone.Single(m => m.Card.Id == "CS2_182");
        var croc = p1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var enemyCroc = p2.BoardZone.Single();
        var spell = InHand(p1, SilkStitching);
        GiveMana(p1, 10);
        var targets = PlayOptions(p1, spell).Select(t => t.Target).Where(t => t != null).Select(t => t.Id).Distinct().ToArray();
        Check(targets.Contains(yeti.Id) && targets.Contains(croc.Id), "friendly minions are legal targets");
        Check(!targets.Contains(enemyCroc.Id) && !targets.Contains(p1.Hero.Id) && !targets.Contains(p2.Hero.Id),
            "enemy minions and heroes are not legal targets");
        PlayCard(game, p1, spell, yeti, mana: 2);
        Check(p1.Choice != null && p1.Choice.Choices.Count >= 1, "Discover opened for a spell costing (4) or less");
        var offers = p1.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.SPELL && o.Card.Cost <= 4 && o.Card.Implemented),
            "offers are implemented spells costing (4) or less");
        var picked = offers[0].Card;
        Answer(game, p1.Choice.Choices[0]);
        game.AuraUpdate();
        Check(p1.Choice == null, "Discover resolved");
        var actor = yeti.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == DarknessWithin);
        Check(actor != null && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] == picked.AssetId,
            "the chosen spell is stored on the official Darkness Within actor attached to the chosen minion");
        Check(yeti.Zone == p1.BoardZone && yeti.Health == 5 && croc.Zone == p1.BoardZone && croc.Health == 3,
            "the chosen friendly minion and other minions are unchanged before it dies");
        int castCount = game.HistoryFacts.Query.Casts().Count();
        Kill(game, yeti);
        var newCasts = game.HistoryFacts.Query.Casts().Skip(castCount).Where(f => f.Outcome == HistoryCastOutcome.Completed).ToArray();
        Check(newCasts.Any(f => f.DefinitionKnown && f.Definition.ReadDefinition().Id == picked.Id),
            "when the minion died, its Darkness Within actor cast the chosen spell " + picked.Id + " (recorded: "
            + string.Join(",", newCasts.Select(f => f.DefinitionKnown ? f.Definition.ReadDefinition().Id : "?")) + ")");
        Check(game.State == State.RUNNING, "the game continues after the deathrattle cast");
    }
}
