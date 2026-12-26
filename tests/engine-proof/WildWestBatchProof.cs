using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using HsSim;

/// <summary>
/// Runtime proofs for WildWestBatch: the Showdown in the Badlands (WILD_WEST, set 1892) cards that were still
/// missing executable scripts, with their tokens and enchantments. Every test drives the real engine on a
/// deterministic game: Battlecry / Deathrattle / TURN_END / Quickdraw / Combo / Overload / targeting rules.
/// </summary>
internal static class WildWestBatchProof
{
    private const int WildWest = 1892;
    private const string Coin = "GAME_005";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "wildwest-batch: " + message);

    private static Game NewGame(CardClass p1Class, string[] p1Hand = null, string[] p1Deck = null,
        string[] p2Hand = null, string[] p2Deck = null, CardClass p2Class = CardClass.MAGE, int seed = 37,
        bool enableCorpses = false)
    {
        var config = new GameConfig
        {
            StartPlayer = 1,
            Player1HeroClass = p1Class,
            Player2HeroClass = p2Class,
            Player1Deck = (p1Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (p2Deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false,
            SkipMulligan = true,
            SkipCoin = true,
            History = true,
            Logging = false,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            RandomSeed = seed,
            EnableCorpses = enableCorpses
        };
        var game = new Game(config);
        game.StartGame();
        // The engine deals a random mulligan hand from the deck. Move those cards back to the deck and stage the
        // requested opening hands explicitly; they predate the first turn and therefore never carry Quickdraw.
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var dealt in owner.HandZone.ToArray())
            {
                owner.HandZone.Remove(dealt);
                owner.DeckZone.Add(dealt, 0);
            }
        }
        if (p1Hand != null) foreach (var id in p1Hand) AddHeld(game.Player1, id);
        if (p2Hand != null) foreach (var id in p2Hand) AddHeld(game.Player2, id);
        return game;
    }

    private static IPlayable InHand(Controller c, string id) => c.HandZone.First(x => x.Card.Id == id);

    // An opening-hand card: in hand since before the first turn, so Quickdraw is not active (QuickdrawRules never
    // records a hand-entry turn for it).
    private static IPlayable AddHeld(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        entity.NativeTags.Remove(QuickdrawRules.EnteredHandTurn);
        return entity;
    }

    // A generated card entering its controller's hand during the current turn (Quickdraw-qualifying hand entry).
    private static IPlayable ToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        c.HandZone.Add(entity);
        return entity;
    }

    private static PlayerTask[] PlayOptions(Controller c, IPlayable card) =>
        c.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id).ToArray();

    private static void GiveMana(Controller c, int mana = 10)
    {
        c.BaseMana = Math.Max(c.BaseMana, mana);
        c.UsedMana = 0;
        c.TemporaryMana = 0;
    }

    private static void PlayFromHand(Game game, Controller c, IPlayable card, ICharacter target = null, int mana = 10)
    {
        GiveMana(c, mana);
        int cost = card.Cost;
        var task = PlayOptions(c, card).FirstOrDefault(t => (t.Target?.Id ?? 0) == (target?.Id ?? 0));
        Check(task != null, "play option exists for " + card.Card.Id + (target == null ? " (untargeted)" : " -> " + target.Card.Id));
        Check(task != null && game.Process(task), "play accepted: " + card.Card.Id);
        Check(c.UsedMana == cost, card.Card.Id + " paid its current cost (" + cost + ")");
    }

    private static void EndTurn(Game game, Controller c) =>
        Check(game.Process(EndTurnTask.Any(c)), "end turn accepted: " + c.Name);

    // Replace the deck contents; the last id is the top card drawn by Generic.Draw.
    private static void SetDeck(Controller c, params string[] ids)
    {
        foreach (var card in c.DeckZone.ToArray()) c.DeckZone.Remove(card);
        for (int i = 0; i < ids.Length; i++) c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(ids[i])), i);
    }

    // Suspendable registered recipes (StateTaskList.Suspendable + DiscoverThenContinueTask) are answered through the
    // decision boundary, not ChooseTask.
    private static void AnswerDecision(Game game, int selected)
    {
        var pending = game.GetPendingDecisions();
        Check(pending.Count == 1, "one pending decision (got " + pending.Count + ")");
        Check(game.TryAnswer(new DecisionAnswer(pending[0].Id, pending[0].ControllerId, new[] { selected }), out string error),
            "decision answer accepted: " + error);
    }

    internal static void Run()
    {
        RunCase(Registration, "registration, Wild admission and out-of-legacy-pools");
        RunCase(GreedyPartner, "WW_901 Greedy Partner");
        RunCase(RowdyPartner, "WW_906 Rowdy Partner");
        RunCase(GoldPanner, "WW_391 Gold Panner");
        RunCase(HiHoSilverwing, "WW_344 Hi Ho Silverwing");
        RunCase(SneakySnakes, "WW_806 Sneaky Snakes + WW_806t");
        RunCase(NeedlerockTotem, "DEEP_008 Needlerock Totem");
        RunCase(ElementiumGeode, "DEEP_030 Elementium Geode");
        RunCase(StoneDrake, "DEEP_006 Stone Drake");
        RunCase(GiantTumbleweed, "WW_090 Giant Tumbleweed!!! + WW_090t");
        RunCase(LawfulLongarm, "WW_342 Lawful Longarm + WW_342e");
        RunCase(SaloonBrewmaster, "WW_423 Saloon Brewmaster + WW_423e");
        RunCase(MessengerBuzzard, "WW_807 Messenger Buzzard + WW_807e");
        RunCase(UnluckyPowderman, "WW_367 Unlucky Powderman + WW_367e");
        RunCase(BountyWrangler, "WW_363 Bounty Wrangler");
        RunCase(SilverSerpent, "WW_808 Silver Serpent + WW_808e");
        RunCase(ShaleSpider, "DEEP_034 Elemental-last-turn draw");
        RunCase(HiddenGem, "DEEP_023 Hidden Gem");
        RunCase(WalkingMountain, "WW_382 Walking Mountain");
        RunCase(BurningHeart, "DEEP_011 Burning Heart + DEEP_011e");
        RunCase(SunspotDragon, "WW_434 Sunspot Dragon");
        RunCase(AzeriteChainGang, "WW_360 Azerite Chain Gang");
        RunCase(TrolleyProblem, "WW_436 Trolley Problem + WW_437t");
        RunCase(LinedancePartner, "WW_433 Linedance Partner");
        RunCase(SpinetailDrake, "WW_820 Spinetail Drake");
        RunCase(DragonGolem, "WW_822 Dragon Golem");
        RunCase(Spurfang, "WW_814 Spurfang");
        RunCase(SnakeOilSeller, "WW_332 Snake Oil Seller");
        RunCase(Thunderbringer, "WW_440 Thunderbringer");
        RunCase(Therazane, "DEEP_036 Therazane + DEEP_036e");
        RunCase(LivingHorizon, "WW_366 Living Horizon");
        RunCase(BunnyStomper, "WW_435 Bunny Stomper + WW_435e");
        RunCase(ShadowWordSteal, "DEEP_021 Shadow Word: Steal");
        RunCase(BlastTortoise, "WW_346 Blast Tortoise");
        RunCase(LivingPrairie, "WW_024 Living Prairie + WW_024t");
        RunCase(WhelpWrangler, "WW_827 Whelp Wrangler + WW_816t");
        RunCase(CattleRustler, "WW_351 Cattle Rustler + WW_351e");
        RunCase(TakeToTheSkies, "WW_816 Take to the Skies + WW_816e");
        RunCase(CropRotation, "WW_368 Crop Rotation + WW_368t");
        RunCase(TrustyCompanion, "WW_027 Trusty Companion + WW_027e");
        RunCase(Gattlesnake, "WW_431 Gattlesnake + WW_431e");
        RunCase(DangBlastedElemental, "WW_397 Dang-Blasted Elemental");
        RunCase(FistfulOfCorpses, "WW_354 Fistful of Corpses");
        RunCase(Starshooter, "WW_813 Starshooter");
        RunCase(MinecartCruiser, "WW_326 Minecart Cruiser");
        RunCase(TripleSevens, "WW_410 Triple Sevens");
        RunCase(MidnightWolf, "WW_406 Midnight Wolf");
        RunCase(Battlepickaxe, "WW_347 Battlepickaxe + WW_347e");
        RunCase(HorseshoeSlinger, "WW_900 Horseshoe Slinger");
        RunCase(DartThrow, "WW_006 Dart Throw");
        RunCase(PipThePotent, "WW_394 Pip the Potent");
        RunCase(GaslightGatekeeper, "WW_398 Gaslight Gatekeeper");
        RunCase(ObsidianRevenant, "DEEP_005 Obsidian Revenant");
        RunCase(ShellGame, "WW_416 Shell Game");
        RunCase(EliseBadlandsSavior, "WW_392 Elise, Badlands Savior + WW_392e");
        RunCase(OgreGangOutlaw, "WW_418 Ogre-Gang Outlaw");
        RunCase(OgreGangAce, "WW_420 Ogre-Gang Ace");
        RunCase(SaddleUp, "WW_812 Saddle Up! + WW_812e");
        RunCase(IridescentGyreworm, "DEEP_035 Iridescent Gyreworm");
        RunCase(ThirstyDrifter, "WW_387 Thirsty Drifter");
        RunCase(TramHeist, "WW_053 Tram Heist");
        RunCase(AmphibiousElixir, "WW_080 Amphibious Elixir");
        RunCase(BadlandsBandits, "WW_345 The Badlands Bandits + eight bandit tokens");
        RunCase(DragonTales, "WW_821 Dragon Tales + WW_821t1/t2");
        RunCase(SwarmOfLightbugs, "WW_052 Swarm of Lightbugs + WW_052t/t2");
        RunCase(BarrelAndTramMechanic, "WW_044 Tram Mechanic + WW_044t Barrel played");
        RunCase(DisposalAssistantBarrels, "WW_041 Disposal Assistant");
        RunCase(WasteRemover, "WW_042 Waste Remover");
        RunCase(SludgeOnWheels, "WW_043 Sludge on Wheels");
        RunCase(BarrelDiscard, "WW_044t Barrel discarded by WW_436");
        RunCase(InvasiveShadeleaf, "WW_393 Invasive Shadeleaf + WW_393t");
        RunCase(HolySpringwater, "WW_395 Holy Springwater + WW_395t");
        RunCase(TenGallonHat, "WW_811 Ten Gallon Hat + WW_811e");
        RunCase(PossePossession, "WW_600 Posse Possession + WW_600e");
        RunCase(FyeTheSettingSun, "WW_825 Fye, the Setting Sun");
        RunCase(ReskaThePitBoss, "WW_373 Reska, the Pit Boss");
        RunCase(KingpinPud, "WW_421 Kingpin Pud");
        RunCase(BartendOBot, "WW_408 Bartend-O-Bot");
        RunCase(BenevolentBanker, "WW_384 Benevolent Banker");
        RunCase(CactusConstruct, "WW_818 Cactus Construct + WW_818e");
        RunCase(ChaosCreation, "DEEP_031 Chaos Creation");
        RunCase(MawAndPaw, "WW_357 Maw and Paw + WW_357e");
        RunCase(DeepminerBrann, "DEEP_020 Deepminer Brann + DEEP_020e");
        RunCase(OgreGangRider, "WW_419 Ogre-Gang Rider + WW_419e");
        RunCase(DoctorHollidae, "WW_010 Doctor Holli'dae + WW_010t + WW_010hexfrog");
        RunCase(TrapdoorSpider, "WW_300 Trapdoor Spider");
        RunCase(InjuredHauler, "WW_381 Injured Hauler (Overheal hook)");
        RunCase(FarmHand, "WW_358 Farm Hand + WW_358e");
        RunCase(ElementalCompanion, "DEEP_002 Elemental Companion + DEEP_002t/t2/t3");
        RunCase(FoolsGold, "DEEP_022 Fool's Gold");
        RunCase(HighNoonDuelist, "WW_399 High Noon Duelist");
        RunCase(MantleShaper, "DEEP_004 Mantle Shaper");
        RunCase(ParchedDesperado, "WW_407 Parched Desperado + WW_407e");
        RunCase(HolyCowboyNextSpell, "WW_335 next Holy spell discount + WW_335e");
        RunCase(LoadTheChamber, "WW_409 Load the Chamber + WW_409e/e2/e3");
        RunCase(SummoningWard, "DEEP_000 Summoning Ward");
        RunCase(TheldurinTheLost, "WW_815 Theldurin the Lost + WW_815e");
        RunCase(Rheastrasza, "WW_824 Rheastrasza + WW_824t + WW_824e");
        RunCase(CactusCutter, "WW_327 Cactus Cutter + WW_327e/e2");
        RunCase(DryscaleDeputy, "WW_383 Dryscale Deputy + WW_383e");
        RunCase(OasisOutlaws, "WW_404 Oasis Outlaws");
        RunCase(WishingWell, "WW_415 Wishing Well");
        RunCase(BoombossThogrun, "WW_372 Boomboss Tho'grun + WW_372t T.N.T.");
        RunCase(QuartziteCrusher, "DEEP_016 Quartzite Crusher");
        RunCase(CrimsonExpanse, "DEEP_019 Crimson Expanse + DEEP_019e");
        RunCase(Stargazing, "WW_425 Stargazing + WW_425e");
        RunCase(FanTheHammer, "WW_405 Fan the Hammer");
        RunCase(SheriffBarrelbrim, "WW_359 Sheriff Barrelbrim + WW_359t Badlands Jail");
        RunCase(CamouflageMount, "WW_810 Camouflage Mount + 8 mount tokens + 8 enchantments");
        RunCase(BountyBoard, "WW_003 Bounty Board");
        RunCase(AzeriteVein, "WW_422 Azerite Vein + WW_422e/e2");
        RunCase(Soulfreeze, "DEEP_032 Soulfreeze");
        RunCase(ShimmerShot, "DEEP_003 Shimmer Shot");
        RunCase(PopgarThePutrid, "WW_091 Pop'gar the Putrid");
        RunCase(FlintFirearm, "WW_379 Flint Firearm + WW_379e");
        RunCase(VelarokWindblade, "WW_364 Velarok Windblade + WW_364t + WW_364te");
        RunCase(MaruutStonebinder, "DEEP_037 Maruut Stonebinder");
        Console.WriteLine("PASS wildwest-batch: 116 WILD_WEST cards (WW_901 WW_906 WW_391 WW_344 WW_806 WW_090 WW_342 WW_423 WW_807 WW_367 WW_363 WW_808 WW_382 WW_434 WW_360 WW_436 WW_433 WW_814 WW_427 WW_820 WW_822 WW_332 WW_440 WW_366 WW_435 WW_346 WW_024 WW_827 WW_351 WW_816 WW_368 WW_027 WW_431 WW_397 WW_354 WW_813 WW_326 WW_410 WW_406 WW_347 WW_900 WW_006 WW_394 WW_398 WW_416 WW_392 WW_418 WW_420 WW_812 WW_387 WW_053 WW_080 WW_345 WW_821 WW_052 WW_044 WW_041 WW_042 WW_043 WW_393 WW_395 WW_811 WW_600 WW_825 WW_373 WW_421 WW_408 WW_384 WW_818 WW_357 WW_010 WW_300 WW_381 WW_358 WW_399 WW_407 WW_335 WW_409 WW_815 WW_824 WW_327 WW_383 WW_404 WW_415 WW_372 WW_425 WW_405 WW_359 WW_810 WW_003 WW_422 WW_091 WW_379 WW_364 DEEP_006 DEEP_008 DEEP_030 DEEP_034 DEEP_023 DEEP_011 DEEP_021 DEEP_036 DEEP_005 DEEP_035 DEEP_031 DEEP_020 DEEP_002 DEEP_022 DEEP_004 DEEP_000 DEEP_016 DEEP_019 DEEP_032 DEEP_003 DEEP_037) registered and verified");
    }

    private static void RunCase(Action proof, string name)
    {
        try { proof(); }
        catch (Exception error) { throw new Exception("wildwest-batch/" + name + ": " + error.Message, error); }
    }

    // ------------------------------------------------------------------ registration

    private static void Registration()
    {
        var collectibles = new (string Id, int Dbf)[]
        {
            ("WW_901", 98704), ("WW_906", 98750), ("WW_391", 101966), ("WW_344", 100284), ("WW_806", 100171),
            ("WW_090", 102059), ("WW_342", 100230), ("WW_423", 101871), ("WW_807", 100191), ("WW_367", 101264),
            ("WW_363", 101133), ("WW_808", 100172), ("WW_382", 101482), ("DEEP_006", 102162), ("DEEP_008", 102172),
            ("DEEP_030", 102435), ("DEEP_034", 102732), ("DEEP_023", 102422),
            ("DEEP_011", 102249), ("WW_434", 101969), ("WW_360", 101093), ("WW_436", 103462), ("WW_433", 101968),
            ("WW_820", 101052), ("WW_822", 101053), ("WW_814", 100179), ("WW_332", 100103), ("WW_440", 102902),
            ("DEEP_036", 104573), ("WW_366", 101162), ("WW_435", 101971), ("DEEP_021", 104537),
            ("WW_346", 100537), ("WW_024", 100286), ("WW_827", 102001), ("WW_351", 100553), ("WW_816", 101975),
            ("WW_368", 101265), ("WW_027", 100291),
            ("WW_431", 101881), ("WW_397", 102129), ("WW_354", 100611), ("WW_813", 101953), ("WW_326", 100016),
            ("WW_410", 100935), ("WW_406", 100363), ("WW_347", 100539), ("WW_900", 98701), ("WW_006", 99129),
            ("WW_394", 102052), ("WW_398", 102170), ("WW_416", 100943), ("WW_392", 101989), ("DEEP_005", 102161)
            , ("WW_418", 101549), ("WW_420", 101551), ("WW_812", 100178), ("DEEP_035", 102733), ("WW_387", 101958),
            ("WW_053", 101382), ("WW_080", 102061), ("WW_345", 100285), ("WW_821", 101369), ("WW_052", 101110),
            ("WW_044", 101272), ("WW_041", 101269), ("WW_042", 101270), ("WW_043", 101271), ("WW_393", 102051),
            ("WW_395", 102054), ("WW_811", 101950), ("WW_600", 104999), ("WW_825", 101057), ("WW_373", 101375),
            ("WW_421", 101555), ("WW_408", 100367), ("WW_384", 101955), ("WW_818", 101976), ("WW_357", 100619),
            ("DEEP_031", 102443),
            ("DEEP_020", 104528), ("WW_419", 101550), ("WW_010", 99961), ("WW_300", 98734), ("WW_381", 101481),
            ("WW_358", 100627), ("DEEP_002", 102152), ("DEEP_022", 102421), ("WW_399", 102171), ("DEEP_004", 102160),
            ("WW_407", 100365), ("WW_335", 100118), ("WW_409", 100369), ("DEEP_000", 102149),
            ("WW_815", 100180), ("WW_824", 101055), ("WW_327", 100019), ("WW_383", 101483), ("WW_404", 100361),
            ("WW_415", 100942), ("WW_372", 101367), ("DEEP_016", 104523), ("DEEP_019", 104530), ("WW_425", 101874),
            ("WW_405", 100362), ("WW_359", 100641),
            ("WW_810", 100174), ("WW_003", 98769), ("WW_422", 101849), ("DEEP_032", 102724), ("DEEP_003", 102158),
            ("WW_091", 102144), ("WW_379", 101476), ("WW_364", 101134), ("DEEP_037", 102741)
        };
        foreach (var (id, dbf) in collectibles)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible,
                id + " dbf " + dbf + " is registered implemented/collectible and out of legacy random pools");
            Check((int)card.Set == WildWest, id + " belongs to WILD_WEST (1892)");
            Check(WildCatalog.IsConstructed(id), id + " is Wild constructed-admitted");
            Check(EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " registered as an effect module");
        }
        var tokens = new (string Id, int Dbf)[]
        {
            ("WW_806t", 100185), ("WW_090t", 102060),
            ("WW_342e", 100233), ("WW_423e", 109377), ("WW_807e", 101074), ("WW_808e", 101940), ("WW_367e", 103567),
            ("WW_437t", 103464), ("DEEP_011e", 105125), ("DEEP_036e", 104574), ("WW_435e", 109376),
            ("WW_024t", 100287), ("WW_816t", 101977), ("WW_351e", 100554), ("WW_816e", 102127), ("WW_368t", 102105),
            ("WW_027e", 100295), ("WW_431e", 101882), ("WW_347e", 104460), ("WW_392e", 101990)
            , ("WW_812e", 100190), ("WW_345t1", 102920), ("WW_345t2", 102921), ("WW_345t3", 102922), ("WW_345t4", 102924),
            ("WW_345t5", 102926), ("WW_345t6", 102927), ("WW_345t7", 102928), ("WW_345t8", 102929),
            ("WW_821t1", 102003), ("WW_821t2", 102004), ("WW_052t", 102058), ("WW_052t2", 102057)
            , ("WW_044t", 100963), ("WW_393t", 102056), ("WW_395t", 102055), ("WW_811e", 101951), ("WW_600e", 105000),
            ("WW_818e", 101983), ("WW_357e", 116984),
            ("DEEP_020e", 104529), ("WW_419e", 101972), ("WW_010t", 103489), ("WW_010hexfrog", 109363),
            ("WW_358e", 111091), ("DEEP_002t", 102153), ("DEEP_002t2", 102154), ("DEEP_002t3", 102155),
            ("WW_407e", 100366), ("WW_335e", 100119), ("WW_409e", 109428), ("WW_409e2", 109430), ("WW_409e3", 109431),
            ("WW_815e", 103446), ("WW_824t", 101056), ("WW_824e", 109375), ("WW_327e", 100020), ("WW_327e2", 100021),
            ("WW_383e", 103607), ("WW_372t", 102028), ("DEEP_019e", 104991), ("WW_425e", 102915), ("WW_359t", 103339),
            ("WW_810t1", 100175), ("WW_810t2", 100176), ("WW_810t3", 100177), ("WW_810t4", 100183),
            ("WW_810t5", 100184), ("WW_810t6", 101944), ("WW_810t7", 101945), ("WW_810t8", 101946),
            ("WW_810t1e1", 100187), ("WW_810t2e1", 100188), ("WW_810t3e1", 100189), ("WW_810t4e1", 101942),
            ("WW_810t5e1", 101943), ("WW_810t6e1", 101947), ("WW_810t7e1", 101948), ("WW_810t8e1", 101949),
            ("WW_422e", 101851), ("WW_422e2", 101852), ("WW_379e", 101478), ("WW_364t", 101135), ("WW_364te", 102248)
        };
        foreach (var (id, dbf) in tokens)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools && !card.Collectible,
                id + " token/enchantment dbf " + dbf + " is registered as a non-collectible effect module");
            Check((int)card.Set == WildWest && EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " Wild West token registration");
        }
        Check(Cards.FromId("WW_342e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_423e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_807e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_808e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_367e").Type == CardType.ENCHANTMENT && Cards.FromId("DEEP_011e").Type == CardType.ENCHANTMENT
            && Cards.FromId("DEEP_036e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_435e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_351e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_816e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_027e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_431e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_347e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_392e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_812e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_811e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_600e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_818e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_357e").Type == CardType.ENCHANTMENT && Cards.FromId("DEEP_020e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_419e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_358e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_407e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_335e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_409e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_409e2").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_409e3").Type == CardType.ENCHANTMENT && Cards.FromId("WW_815e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_824e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_327e").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_327e2").Type == CardType.ENCHANTMENT && Cards.FromId("WW_383e").Type == CardType.ENCHANTMENT
            && Cards.FromId("DEEP_019e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_425e").Type == CardType.ENCHANTMENT,
            "thirty-four official WW/DEEP enchantments are typed enchantments");
        Check(Cards.FromId("WW_810t1e1").Type == CardType.ENCHANTMENT && Cards.FromId("WW_810t2e1").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_810t3e1").Type == CardType.ENCHANTMENT && Cards.FromId("WW_810t4e1").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_810t5e1").Type == CardType.ENCHANTMENT && Cards.FromId("WW_810t6e1").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_810t7e1").Type == CardType.ENCHANTMENT && Cards.FromId("WW_810t8e1").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_422e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_422e2").Type == CardType.ENCHANTMENT
            && Cards.FromId("WW_379e").Type == CardType.ENCHANTMENT && Cards.FromId("WW_364te").Type == CardType.ENCHANTMENT,
            "the eight Camouflage Mount, two Azerite Vein, one Flint Firearm and one Velarok enchantment tokens are typed enchantments");
        Check(Cards.FromId("WW_382").Overload == 2, "WW_382 Overload amount is 2 (printed tag is the boolean 1)");
        Check(Cards.FromId("WW_326").Overload == 2, "WW_326 Overload amount is 2 (printed tag is the boolean 1)");
        Check(Cards.FromId("WW_331t").Implemented, "WW_331t Snake Oil token (registered by WildShadowCards) is implemented for WW_332");
    }

    // ------------------------------------------------------------------ WW_901 / WW_906

    private static void GreedyPartner()
    {
        // Holding another 2-Cost card (CS2_120 is a 2-Cost minion): get a Coin.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_901", "CS2_120" });
        var p = g.Player1;
        var card = InHand(p, "WW_901");
        PlayFromHand(g, p, card);
        Check(p.BoardZone.Any(m => m.Card.Id == "WW_901" && m.AttackDamage == 2 && m.Health == 3), "WW_901 enters as a 2/3");
        Check(p.HandZone.Count(c => c.Card.Id == Coin) == 1, "WW_901 grants a Coin when another 2-Cost card is held");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "CS2_120"), "the held card stays and the Coin joins it");

        // Holding a non-2-Cost card: no Coin.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_901", "CS2_182" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_901"));
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_182", "WW_901 does not grant a Coin while holding only a 4-Cost card");

        // "Another" excludes the played minion itself: an otherwise empty hand gives nothing even though WW_901 costs 2.
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_901" });
        var r = g3.Player1;
        PlayFromHand(g3, r, InHand(r, "WW_901"));
        Check(r.HandZone.Count == 0, "WW_901 is not its own 'another 2-Cost card'");
    }

    private static void RowdyPartner()
    {
        // Holding another 4-Cost card (CS2_182 is a 4-Cost minion): target any character and deal 4 damage.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_906", "CS2_182" });
        var p = g.Player1;
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 Yeti survives 4 damage at 1 Health.
        GiveMana(p);
        var card = InHand(p, "WW_906");
        var options = PlayOptions(p, card);
        Check(options.Length > 0 && options.All(t => t.Target != null), "WW_906 requires a target while another 4-Cost card is held");
        var targets = options.Select(t => t.Target).ToArray();
        Check(targets.Any(t => t.Id == enemyMinion.Id) && targets.Any(t => t.Id == p.Opponent.Hero.Id) &&
            targets.Any(t => t.Id == p.Hero.Id), "WW_906 can target any character (minions and both heroes)");
        PlayFromHand(g, p, card, enemyMinion);
        Check(enemyMinion.Damage == 4 && enemyMinion.Health == 1, "WW_906 deals 4 damage to the targeted minion");
        Check(Cards.FromId("WW_906").Cost == 4 && p.BoardZone.Single(m => m.Card.Id == "WW_906").AttackDamage == 4 && p.BoardZone.Single(m => m.Card.Id == "WW_906").Health == 3,
            "WW_906 is the printed 4-mana 4/3 body");

        // Target the enemy hero: 4 damage to the hero.
        var gh = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_906", "CS2_182" });
        var ph = gh.Player1;
        PlayFromHand(gh, ph, InHand(ph, "WW_906"), ph.Opponent.Hero);
        Check(ph.Opponent.Hero.Damage == 4, "WW_906 can deal 4 damage to the enemy hero");

        // Holding only a 2-Cost card: untargeted play is allowed and the Battlecry does nothing.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_906", "CS2_120" });
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_120");
        GiveMana(q);
        var card2 = InHand(q, "WW_906");
        var options2 = PlayOptions(q, card2);
        Check(options2.Length > 0 && options2.All(t => t.Target == null), "WW_906 offers only the untargeted play without another 4-Cost card");
        PlayFromHand(g2, q, card2);
        Check(victim.Damage == 0 && q.Opponent.Hero.Damage == 0, "WW_906 without the held 4-Cost card deals no damage");

        // Only itself (a 4-Cost card) in hand: not "another".
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_906" });
        var r = g3.Player1;
        GiveMana(r);
        var card3 = InHand(r, "WW_906");
        Check(PlayOptions(r, card3).All(t => t.Target == null), "WW_906 is not its own 'another 4-Cost card' for targeting");
        PlayFromHand(g3, r, card3);
        Check(r.Opponent.Hero.Damage == 0, "WW_906 with only itself held deals no damage");
    }

    // ------------------------------------------------------------------ draw / triggers

    private static void GoldPanner()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_391" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_391"));
        var panner = p.BoardZone.Single(m => m.Card.Id == "WW_391");
        Check(panner.AttackDamage == 1 && panner.Health == 2 && p.HandZone.Count == 0 && p.DeckZone.Count == 20,
            "WW_391 enters as a 1/2 and does not draw immediately");
        EndTurn(g, p);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120" && p.DeckZone.Count == 19,
            "WW_391 draws one card at the end of its controller's turn");
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.DeckZone.Count == 19,
            "WW_391 does not draw extra for the opponent (only their normal turn-start draw)");
    }

    private static void HiHoSilverwing()
    {
        // Deck of Holy spells (WW_365 Lay Down the Law is a Holy spell): the Deathrattle draws one.
        var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_344" }, p1Deck: Enumerable.Repeat("WW_365", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_344"));
        var wing = p.BoardZone.Single(m => m.Card.Id == "WW_344");
        Check(wing.AttackDamage == 2 && wing.Health == 1 && wing[GameTag.DIVINE_SHIELD] == 1 && wing.IsRace(Race.DRAGON),
            "WW_344 is a 2/1 Divine Shield Dragon");
        Core2026Proof.Kill(g, wing);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_365" && p.DeckZone.Count == 19,
            "WW_344 Deathrattle draws a Holy spell");

        // Deck without any Holy spell: nothing is drawn.
        var g2 = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_344" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_344"));
        Core2026Proof.Kill(g2, q.BoardZone.Single(m => m.Card.Id == "WW_344"));
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 20, "WW_344 does not draw a non-Holy card (a 4-Cost minion is left untouched)");
    }

    private static void SneakySnakes()
    {
        Check(Cards.FromId("WW_806t").AssetId == 100185 && Cards.FromId("WW_806t")[GameTag.STEALTH] == 1, "WW_806t Sidewinder is a printed Stealth token");
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "CS2_182" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        var spell = ToHand(p, "WW_806");
        PlayFromHand(g, p, spell);
        var snakes = p.BoardZone.Where(m => m.Card.Id == "WW_806t").ToArray();
        Check(snakes.Length == 2 && p.BoardZone.Count == 2 && spell.Zone == p.GraveyardZone, "WW_806 summons two Sidewinders and resolves to the graveyard");
        Check(snakes.All(m => m.Controller == p && m.AttackDamage == 1 && m.Health == 1 && m.IsRace(Race.BEAST) &&
            m[GameTag.STEALTH] == 1 && m.HasStealth), "both Sidewinders are friendly 1/1 Stealth Beasts");
    }

    private static void NeedlerockTotem()
    {
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_008" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_008"));
        var totem = p.BoardZone.Single(m => m.Card.Id == "DEEP_008");
        Check(totem.AttackDamage == 0 && totem.Health == 2 && totem.IsRace(Race.TOTEM), "DEEP_008 enters as a 0/2 Totem");
        Check(p.Hero.Armor == 0 && p.HandZone.Count == 0 && p.DeckZone.Count == 20, "DEEP_008 has no effect before the end of the turn");
        EndTurn(g, p);
        Check(p.Hero.Armor == 2, "DEEP_008 grants 2 Armor at the end of the controller's turn");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120" && p.DeckZone.Count == 19,
            "DEEP_008 draws one card at the end of the controller's turn");
        Check(p.Opponent.Hero.Armor == 0 && p.Opponent.HandZone.Count == 1 && p.Opponent.DeckZone.Count == 19,
            "DEEP_008 gives no Armor or extra draw to the opponent (only their normal turn-start draw)");
    }

    private static void ElementiumGeode()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "DEEP_030" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_030"));
        var geode = p.BoardZone.Single(m => m.Card.Id == "DEEP_030");
        Check(geode.AttackDamage == 2 && geode.Health == 1 && geode.IsRace(Race.ELEMENTAL), "DEEP_030 is a 2/1 Elemental");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120" && p.DeckZone.Count == 19,
            "DEEP_030 Battlecry draws a card");
        Check(p.Hero.Damage == 2 && p.Hero.Health == 28, "DEEP_030 Battlecry deals 2 damage to its controller's hero");
        Core2026Proof.Kill(g, geode);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "CS2_120") && p.DeckZone.Count == 18,
            "DEEP_030 Deathrattle draws another card");
        Check(p.Hero.Damage == 4 && p.Hero.Health == 26, "DEEP_030 Deathrattle deals another 2 damage to its controller's hero");
        Check(p.Opponent.Hero.Damage == 0 && p.Opponent.HandZone.All(c => c.Card.Id != "CS2_120"), "the opponent is untouched");
    }

    private static void StoneDrake()
    {
        var card = Cards.FromId("DEEP_006");
        Check(card[GameTag.TAUNT] == 1 && card[GameTag.DIVINE_SHIELD] == 1 && card[GameTag.LIFESTEAL] == 1 && card[(GameTag)1211] == 1,
            "DEEP_006 carries the printed Taunt, Divine Shield, Lifesteal and Elusive tags");
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "DEEP_006" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_006"));
        var drake = p.BoardZone.Single(m => m.Card.Id == "DEEP_006");
        Check(drake.AttackDamage == 2 && drake.Health == 8 && drake.IsRace(Race.DRAGON), "DEEP_006 is a 2/8 Dragon");
        Check(drake[GameTag.TAUNT] == 1 && drake[GameTag.DIVINE_SHIELD] == 1 && drake[GameTag.LIFESTEAL] == 1 && drake.HasLifeSteal,
            "DEEP_006 enters with Taunt, Divine Shield and Lifesteal active");
        Check(drake[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1, "printed Elusive maps to spell/hero-power targeting protection");

        // Elusive in play: an enemy spell that targets a minion sees every other enemy minion but not the Stone Drake.
        var g2 = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_365" }, p2Hand: new[] { "CS2_120" });
        var paladin = g2.Player1;
        var drake2 = Core2026Proof.Summon(paladin.Opponent, "DEEP_006");
        GiveMana(paladin);
        var spell = InHand(paladin, "WW_365");
        Check(PlayOptions(paladin, spell).Length == 0, "DEEP_006 is not a legal target while it is the only enemy minion");
        var other = Core2026Proof.Summon(paladin.Opponent, "CS2_120");
        var targets = PlayOptions(paladin, spell).Select(t => t.Target).Where(t => t != null).ToArray();
        Check(targets.Length == 1 && targets[0].Id == other.Id && targets.All(t => t.Id != drake2.Id),
            "DEEP_006's Elusive excludes it from targeted enemy spells while other minions stay targetable");
    }

    private static void GiantTumbleweed()
    {
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_090" });
        var p = g.Player1;
        var friendly = Core2026Proof.Summon(p, "CS2_182");   // 4/5 Yeti: dies to 6.
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3 Crocolisk: dies to 6.
        PlayFromHand(g, p, InHand(p, "WW_090"));
        Check(!p.BoardZone.Contains(friendly) && !p.Opponent.BoardZone.Contains(enemy), "WW_090 deals 6 damage to all minions, killing both 5- and 3-Health minions");
        var weed = p.BoardZone.SingleOrDefault(m => m.Card.Id == "WW_090t");
        Check(weed != null && p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 0, "WW_090 then summons a 6/6 Tumbleweed on the caster's side");
        Check(weed.AttackDamage == 6 && weed.Health == 6 && weed.Controller == p, "Tumbleweed is a friendly 6/6 minion");
        Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0, "WW_090 leaves both heroes untouched");

        // A minion with more than 6 Health survives with the exact damage marked (two WW_423e +2/+2 buffs make a 4/5 a 8/9).
        var g2 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_090" });
        var q = g2.Player1;
        var big = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Generic.AddEnchantmentBlock(g2, Cards.FromId("WW_423e"), big, big);
        Generic.AddEnchantmentBlock(g2, Cards.FromId("WW_423e"), big, big);
        Check(big.AttackDamage == 8 && big.Health == 9, "the buffed Yeti is an 8/9 before WW_090");
        PlayFromHand(g2, q, InHand(q, "WW_090"));
        Check(q.Opponent.BoardZone.Count == 1 && big.Health == 3 && big.Damage == 6,
            "a minion with more than 6 Health survives WW_090 with the exact damage marked");
    }

    // ------------------------------------------------------------------ buffs

    private static void LawfulLongarm()
    {
        var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_342", "CS2_120", "CS2_182" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_342"));
        var longarm = p.BoardZone.Single(m => m.Card.Id == "WW_342");
        Check(p.HandZone.Count == 2, "WW_342 leaves the two other cards in hand");
        Check(longarm.AttackDamage == 3 && longarm.Health == 5, "WW_342 gains +1 Attack per other card in hand (1 + 2 = 3 Attack, 5 Health)");
        Check(longarm[GameTag.RUSH] == 1 && longarm[GameTag.LIFESTEAL] == 1 && longarm.HasLifeSteal, "WW_342 has Rush and Lifesteal");

        var g2 = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_342" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_342"));
        Check(q.BoardZone.Single(m => m.Card.Id == "WW_342").AttackDamage == 1, "WW_342 with an empty hand gains no Attack");
    }

    private static void SaloonBrewmaster()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_423" });
        var p = g.Player1;
        var friendly = Core2026Proof.Summon(p, "CS2_120"); // 2/3.
        PlayFromHand(g, p, InHand(p, "WW_423"), friendly);
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == "WW_423", "WW_423 is the only friendly minion left on the board");
        Check(friendly.Zone == p.HandZone && p.HandZone.Count == 1 && p.HandZone.Single().Id == friendly.Id,
            "the targeted friendly minion returns to its controller's hand");
        Check(friendly.AttackDamage == 4 && friendly.Health == 5, "the returned minion keeps WW_423e +2/+2 in hand (2/3 -> 4/5)");
        Check(friendly[GameTag.TAUNT] == 0 && p.BoardZone.Count == 1, "the returned minion is no longer on the board");

        // Playing the buffed minion again keeps the stats.
        PlayFromHand(g, p, friendly);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_120") == 1 && p.BoardZone.Single(m => m.Card.Id == "CS2_120").AttackDamage == 4 &&
            p.BoardZone.Single(m => m.Card.Id == "CS2_120").Health == 5, "the +2/+2 buff persists when the returned minion is replayed");
    }

    private static void MessengerBuzzard()
    {
        // Deck of Beasts (CS2_120 River Crocolisk is a 2/3 Beast). Hand: Buzzard, a non-Beast minion (Yeti 4/5) and a spell.
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_807", "CS2_182", "WW_365" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_807"));
        var buzzard = p.BoardZone.Single(m => m.Card.Id == "WW_807");
        Check(buzzard.IsRace(Race.BEAST) && buzzard.AttackDamage == 1 && buzzard.Health == 2, "WW_807 is a 1/2 Beast");
        Core2026Proof.Kill(g, buzzard);
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == 19, "WW_807 Deathrattle draws one Beast from the deck into the hand");
        var yeti = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_182");
        var croc = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_120");
        var spell = p.HandZone.Single(c => c.Card.Id == "WW_365");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "the non-Beast minion in hand gets +1/+1 (Yeti 4/5 -> 5/6)");
        Check(croc.AttackDamage == 3 && croc.Health == 4, "the freshly drawn Beast gets +1/+1 too (Crocolisk 2/3 -> 3/4)");
        Check(spell.Card.Type == CardType.SPELL && spell.Cost == 2, "the spell in hand is not buffed");

        // No Beast in deck: no draw, but hand minions are still buffed.
        var g2 = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_807", "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_807"));
        Core2026Proof.Kill(g2, q.BoardZone.Single(m => m.Card.Id == "WW_807"));
        Check(q.HandZone.Count == 1 && q.DeckZone.Count == 20, "WW_807 draws nothing when the deck holds no Beast");
        Check(((Minion)q.HandZone.Single()).AttackDamage == 3 && ((Minion)q.HandZone.Single()).Health == 4,
            "WW_807 still gives the minion in hand +1/+1");
    }

    private static void UnluckyPowderman()
    {
        var deck = new[] { "DEEP_006" }.Concat(Enumerable.Repeat("CS2_182", 19)).ToArray();
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_367", "DEEP_006", "CS2_182" }, p1Deck: deck);
        var p = g.Player1;
        var handTaunt = (Minion)p.HandZone.Single(c => c.Card.Id == "DEEP_006");
        var deckTaunt = (Minion)p.DeckZone.Single(c => c.Card.Id == "DEEP_006");
        var handPlain = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_182");
        var deckPlain = p.DeckZone.OfType<Minion>().First(c => c.Card.Id == "CS2_182");
        Check(handTaunt.AttackDamage == 2 && handTaunt.Health == 8 && deckTaunt.AttackDamage == 2 && deckTaunt.Health == 8,
            "before the Deathrattle the Taunt minions in hand and deck are unbuffed 2/8 Drakes");
        PlayFromHand(g, p, InHand(p, "WW_367"));
        var powderman = p.BoardZone.Single(m => m.Card.Id == "WW_367");
        Check(powderman[GameTag.TAUNT] == 1 && powderman.AttackDamage == 2 && powderman.Health == 2, "WW_367 enters as a 2/2 Taunt");
        Core2026Proof.Kill(g, powderman);
        Check(handTaunt.AttackDamage == 3 && handTaunt.Health == 9, "WW_367 buffs the Taunt minion in hand with +1/+1 (2/8 -> 3/9)");
        Check(deckTaunt.AttackDamage == 3 && deckTaunt.Health == 9, "WW_367 buffs the Taunt minion in deck with +1/+1 (2/8 -> 3/9)");
        Check(handPlain.AttackDamage == 4 && handPlain.Health == 5 && deckPlain.AttackDamage == 4 && deckPlain.Health == 5,
            "non-Taunt minions in hand and deck are untouched");
    }

    // ------------------------------------------------------------------ Quickdraw / Combo

    private static void BountyWrangler()
    {
        // (1) Quickdraw only: the card entered hand this turn and is the first card played.
        var g1 = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" });
        var p1 = g1.Player1;
        var drawn = ToHand(p1, "WW_363");
        Check(!p1.IsComboActive, "before the first card of the turn Combo is not active");
        PlayFromHand(g1, p1, drawn);
        Check(p1.HandZone.Count(c => c.Card.Id == Coin) == 1, "WW_363 grants a Coin through Quickdraw when played first from a fresh hand entry");
        Check(p1.BoardZone.Single(m => m.Card.Id == "WW_363").AttackDamage == 3 && p1.BoardZone.Single(m => m.Card.Id == "WW_363").Health == 4,
            "WW_363 enters as a 3/4");

        // (2) Combo only: opening-hand card (never Quickdraw), played after another card.
        var g2 = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_363", "CS2_231" });
        var p2 = g2.Player1;
        PlayFromHand(g2, p2, InHand(p2, "CS2_231"));
        Check(p2.IsComboActive, "the first played card activates Combo");
        PlayFromHand(g2, p2, InHand(p2, "WW_363"));
        Check(p2.HandZone.Count(c => c.Card.Id == Coin) == 1, "WW_363 grants a Coin through Combo when held across the table from the opening hand");
        Check(p2.HandZone.Count == 1, "the Combo branch adds exactly one Coin");

        // (3) Neither: opening-hand card played first.
        var g3 = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_363" });
        var p3 = g3.Player1;
        PlayFromHand(g3, p3, InHand(p3, "WW_363"));
        Check(p3.HandZone.Count == 0, "WW_363 held from the opening hand and played first grants nothing");

        // (4) Both active: drawn this turn and played after another card — still exactly one Coin.
        var g4 = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_231" });
        var p4 = g4.Player1;
        var drawn4 = ToHand(p4, "WW_363");
        PlayFromHand(g4, p4, InHand(p4, "CS2_231"));
        PlayFromHand(g4, p4, drawn4);
        Check(p4.HandZone.Count == 1 && p4.HandZone.Single().Card.Id == Coin,
            "WW_363 with both Combo and Quickdraw active grants exactly one Coin");
    }

    private static void SilverSerpent()
    {
        // Quickdraw active: entered hand this turn.
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var card = ToHand(p, "WW_808");
        PlayFromHand(g, p, card);
        var snake = p.BoardZone.Single(m => m.Card.Id == "WW_808");
        Check(snake.AttackDamage == 2 && snake.Health == 3 && snake.IsRace(Race.BEAST), "WW_808 is a 2/3 Beast");
        Check(snake[GameTag.RUSH] == 1 && snake[GameTag.POISONOUS] == 1, "WW_808 has Rush and Poisonous");
        Check(snake.IsImmune && snake[GameTag.IMMUNE] == 1, "WW_808 Quickdraw grants Immune this turn");
        Check(snake.AppliedEnchantments.Any(e => e.Card.Id == "WW_808e"), "the printed WW_808e Silver Fangs enchantment is attached");

        // The Immunity is only for this turn: after the turn ends it is gone while the minion stays.
        EndTurn(g, p);
        Check(p.BoardZone.Contains(snake), "WW_808 remains on the board after the turn ends");
        Check(!snake.IsImmune && snake[GameTag.IMMUNE] == 0, "WW_808e expires at the end of the turn (no longer Immune on the opponent's turn)");

        // Quickdraw inactive: opening-hand copy gets no Immune.
        var g2 = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_808" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_808"));
        var plain = q.BoardZone.Single(m => m.Card.Id == "WW_808");
        Check(!plain.IsImmune && plain[GameTag.IMMUNE] == 0 && plain.AppliedEnchantments?.Any(e => e.Card.Id == "WW_808e") != true,
            "WW_808 held from the opening hand gains no Immune");
    }

    // ------------------------------------------------------------------ DEEP_034 / DEEP_023

    private static void ShaleSpider()
    {
        // Without an Elemental played last turn the Battlecry draws nothing.
        var g0 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_034" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var q0 = g0.Player1;
        Check(q0.NumElementalsPlayedLastTurn == 0, "no Elemental was played before the first turn");
        PlayFromHand(g0, q0, InHand(q0, "DEEP_034"));
        Check(q0.HandZone.Count == 0 && q0.DeckZone.Count == 20, "DEEP_034 does not draw without an Elemental played last turn");

        // Play an Elemental (DEEP_030) on turn 1, pass the turn cycle, then DEEP_034 draws on turn 2.
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_030" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_030"));
        Check(p.NumElementalsPlayedThisTurn == 1, "DEEP_030 counts as an Elemental played this turn");
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(p.NumElementalsPlayedLastTurn == 1 && p.NumElementalsPlayedThisTurn == 0, "on the controller's next turn the Elemental was played last turn");
        Check(p.DeckZone.Count == 18 && p.HandZone.Count == 2, "two cards were drawn since the battlecry draw and the normal turn draw");
        var spider = ToHand(p, "DEEP_034");
        Check(p.HandZone.Count == 3, "the Shale Spider is in hand");
        PlayFromHand(g, p, spider);
        var body = p.BoardZone.Single(m => m.Card.Id == "DEEP_034");
        Check(body.AttackDamage == 3 && body.Health == 2 && body.IsRace(Race.ELEMENTAL), "DEEP_034 is a 3/2 Elemental");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == 17, "DEEP_034 draws a card when an Elemental was played last turn");
    }

    private static void HiddenGem()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "DEEP_023" });
        var p = g.Player1;
        var friendly = Core2026Proof.Summon(p, "CS2_182"); // 4/5.
        friendly.Damage = 2;
        p.Hero.Damage = 3;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3.
        enemy.Damage = 2;
        p.Opponent.Hero.Damage = 3;
        PlayFromHand(g, p, InHand(p, "DEEP_023"));
        var gem = p.BoardZone.Single(m => m.Card.Id == "DEEP_023");
        Check(gem.AttackDamage == 2 && gem.Health == 2 && gem.IsRace(Race.ELEMENTAL), "DEEP_023 is a 2/2 Elemental");
        Check(gem[GameTag.STEALTH] == 1 && gem.HasStealth, "DEEP_023 has Stealth");
        Check(friendly.Damage == 2 && p.Hero.Damage == 3, "DEEP_023 does not heal before the end of the turn");
        EndTurn(g, p);
        Check(p.Hero.Damage == 1 && p.Hero.Health == 29, "DEEP_023 restores 2 Health to the friendly hero (damage 3 -> 1)");
        Check(friendly.Damage == 0 && friendly.Health == 5, "DEEP_023 restores 2 Health to the damaged friendly minion");
        Check(enemy.Damage == 2 && p.Opponent.Hero.Damage == 3, "enemy characters are not healed by DEEP_023");

        // A second trigger heals what is still missing without overhealing past max Health.
        EndTurn(g, p.Opponent);
        EndTurn(g, p);
        Check(p.Hero.Damage == 0 && friendly.Damage == 0, "DEEP_023 heals the controller's hero to full on the next end of turn");
    }

    // ------------------------------------------------------------------ WW_382

    private static void WalkingMountain()
    {
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_382" });
        var p = g.Player1;
        Check(p.OverloadOwed == 0, "no Overload is owed before playing WW_382");
        PlayFromHand(g, p, InHand(p, "WW_382"));
        var mountain = p.BoardZone.Single(m => m.Card.Id == "WW_382");
        Check(mountain.AttackDamage == 4 && mountain.Health == 16 && mountain.IsRace(Race.ELEMENTAL), "WW_382 is a 4/16 Elemental");
        Check(mountain[GameTag.RUSH] == 1 && mountain[GameTag.LIFESTEAL] == 1 && mountain[GameTag.MEGA_WINDFURY] == 1 && mountain.HasLifeSteal,
            "WW_382 has Rush, Lifesteal and Mega-Windfury");
        Check(p.OverloadOwed == 2 && p.OverloadThisGame == 2, "WW_382 overloads for 2 Mana (Card.Overload amount, not the boolean printed tag)");
        Check(p.OverloadLocked == 0, "the Overload is only owed until the next turn starts");
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(p.OverloadLocked == 2 && p.OverloadOwed == 0, "on the controller's next turn the 2 Mana Overload is locked");
    }

    // ------------------------------------------------------------------ second wave: spells, battlecries, auras

    private static void BurningHeart()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 survives 2 damage.
        Core2026Proof.Play(g, p, "DEEP_011", victim);
        Check(victim.Damage == 2 && victim.Health == 3 && victim.Zone == p.Opponent.BoardZone, "DEEP_011 deals 2 damage and the 4/5 minion survives at 3 Health");
        Check(p.Hero.AttackDamage == 3 && p.Hero[GameTag.ATK] == 3, "DEEP_011 gives the caster's hero +3 Attack this turn when the target survives");
        Check(p.HandZone.Count == 1, "only the fixture card remains in hand");
        EndTurn(g, p);
        Check(p.Hero.AttackDamage == 0, "DEEP_011e is a one-turn effect and the hero's Attack returns to 0 after the turn ends");

        // Lethal damage: the target does not survive, so the hero gains no Attack.
        var g2 = NewGame(CardClass.WARRIOR, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var wisp = Core2026Proof.Summon(q.Opponent, "CS2_231"); // 1/1.
        Core2026Proof.Play(g2, q, "DEEP_011", wisp);
        Check(!q.Opponent.BoardZone.Contains(wisp), "DEEP_011 kills a 1/1 minion with its 2 damage");
        Check(q.Hero.AttackDamage == 0, "DEEP_011 gives no hero Attack when the target dies");
    }

    private static void SunspotDragon()
    {
        var card = Cards.FromId("WW_434");
        Check(card[GameTag.TRADEABLE] == 1 && card[GameTag.LIFESTEAL] == 1 && card.IsRace(Race.DRAGON), "WW_434 is a Tradeable Lifesteal Dragon");

        // Quickdraw active: drawn this turn.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var drawn = ToHand(p, "WW_434");
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182");
        GiveMana(p);
        var options = PlayOptions(p, drawn);
        Check(options.Length > 0 && options.All(t => t.Target != null), "WW_434 requires a target while Quickdraw is active");
        var targets = options.Select(t => t.Target).ToArray();
        Check(targets.Any(t => t.Id == enemyMinion.Id) && targets.Any(t => t.Id == p.Opponent.Hero.Id) && targets.Any(t => t.Id == p.Hero.Id),
            "WW_434 Quickdraw can target any character (enemy minion and both heroes)");
        PlayFromHand(g, p, drawn, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 6, "WW_434 Quickdraw deals 6 damage to the enemy hero");
        var dragon = p.BoardZone.Single(m => m.Card.Id == "WW_434");
        Check(dragon.AttackDamage == 6 && dragon.Health == 6 && dragon.HasLifeSteal, "WW_434 enters as a 6/6 Lifesteal Dragon");

        // Quickdraw active targeting a minion: 6 damage kills a 4/5.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var drawn2 = ToHand(q, "WW_434");
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_182");
        PlayFromHand(g2, q, drawn2, victim);
        Check(!q.Opponent.BoardZone.Contains(victim), "WW_434 Quickdraw kills a 4/5 minion with 6 damage");

        // Opening-hand copy: no Quickdraw, no target offered, no damage.
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_434" });
        var r = g3.Player1;
        var held = InHand(r, "WW_434");
        var bystander = Core2026Proof.Summon(r.Opponent, "CS2_182");
        GiveMana(r);
        Check(PlayOptions(r, held).Length > 0 && PlayOptions(r, held).All(t => t.Target == null),
            "WW_434 held from the opening hand offers only the untargeted play");
        PlayFromHand(g3, r, held);
        Check(bystander.Damage == 0 && r.Opponent.Hero.Damage == 0, "WW_434 without Quickdraw deals no damage");
        Check(r.BoardZone.Single(m => m.Card.Id == "WW_434").AttackDamage == 6, "WW_434 still enters as a 6/6 without Quickdraw");
    }

    private static void AzeriteChainGang()
    {
        // Quickdraw active: Battlecry copy + Quickdraw copy.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var drawn = ToHand(p, "WW_360");
        PlayFromHand(g, p, drawn);
        var gongs = p.BoardZone.Where(m => m.Card.Id == "WW_360").ToArray();
        Check(gongs.Length == 3, "WW_360 Battlecry summons one copy and Quickdraw triggers the same effect for a second copy (three bodies)");
        Check(gongs.All(m => m.Controller == p && m.AttackDamage == 2 && m.Health == 3 && m[GameTag.TAUNT] == 1),
            "all three Azerite Chain Gangs are friendly 2/3 Taunt minions");

        // Opening-hand copy: no Quickdraw, only the Battlecry copy.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_360" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_360"));
        var gongs2 = q.BoardZone.Where(m => m.Card.Id == "WW_360").ToArray();
        Check(gongs2.Length == 2 && gongs2.All(m => m.Controller == q && m.AttackDamage == 2 && m.Health == 3 && m[GameTag.TAUNT] == 1),
            "WW_360 held from the opening hand only gets its Battlecry copy (two Taunt bodies total)");
    }

    private static void TrolleyProblem()
    {
        // Quickdraw active: no discard, two Tram Cars.
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "DEEP_011", "WW_365" });
        var p = g.Player1;
        var drawn = ToHand(p, "WW_436");
        PlayFromHand(g, p, drawn);
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "DEEP_011") && p.HandZone.Any(c => c.Card.Id == "WW_365"),
            "WW_436 Quickdraw skips the discard: both spells stay in hand");
        var cars = p.BoardZone.Where(m => m.Card.Id == "WW_437t").ToArray();
        Check(cars.Length == 2 && cars.All(m => m.Controller == p && m.AttackDamage == 3 && m.Health == 3 && m[GameTag.RUSH] == 1),
            "WW_436 summons two friendly 3/3 Tram Cars with Rush");
        Check(p.GraveyardZone.All(c => c.Card.Id != "DEEP_011" && c.Card.Id != "WW_365"), "no spell was discarded into the graveyard");

        // Opening-hand copy: no Quickdraw, discards only the lowest-Cost spell (DEEP_011, 1 Mana < WW_365, 2 Mana).
        var g2 = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_436", "DEEP_011", "WW_365" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_436"));
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "WW_365", "WW_436 without Quickdraw discards only the lowest-Cost spell and keeps WW_365");
        Check(q.GraveyardZone.Any(c => c.Card.Id == "DEEP_011"), "the discarded lowest-Cost spell goes to the graveyard");
        Check(q.BoardZone.Count(m => m.Card.Id == "WW_437t") == 2, "WW_436 still summons two Tram Cars when it discards");

        // No spell in hand: nothing is discarded, both Tram Cars are still summoned.
        var g3 = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_436", "CS2_182" });
        var r = g3.Player1;
        PlayFromHand(g3, r, InHand(r, "WW_436"));
        Check(r.HandZone.Count == 1 && r.HandZone.Single().Card.Id == "CS2_182", "WW_436 with no spell in hand keeps the non-spell card");
        Check(r.BoardZone.Count(m => m.Card.Id == "WW_437t") == 2, "WW_436 with no spell in hand still summons two Tram Cars");
    }

    private static void LinedancePartner()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_433", "WW_808" }); // WW_808 is a 3-Cost card.
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_433"));
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_433").AttackDamage == 3 && p.BoardZone.Single(m => m.Card.Id == "WW_433").Health == 2,
            "WW_433 enters as a 3/2");
        var summoned = p.BoardZone.Where(m => m.Card.Id != "WW_433").ToArray();
        Check(summoned.Length == 1 && summoned[0].Controller == p && summoned[0].Card.Type == CardType.MINION,
            "WW_433 summons one random minion when another 3-Cost card is held");
        Check(summoned[0].Card.Cost == 3 && summoned[0].Card.Id != "WW_433", "the summoned minion is a random 3-Cost minion and not WW_433 itself");

        // Holding only a 2-Cost card: nothing is summoned.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_433", "CS2_120" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_433"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_433", "WW_433 summons nothing while holding no other 3-Cost card");

        // Only itself (a 3-Cost card) in hand: not "another".
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_433" });
        var r = g3.Player1;
        PlayFromHand(g3, r, InHand(r, "WW_433"));
        Check(r.BoardZone.Count == 1, "WW_433 is not its own 'another 3-Cost card'");
    }

    private static void SpinetailDrake()
    {
        // Holding another Dragon (WW_344): must target an enemy minion and deals 5 damage.
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_820", "WW_344" });
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120");
        GiveMana(p);
        var card = InHand(p, "WW_820");
        var options = PlayOptions(p, card);
        Check(options.Length > 0 && options.All(t => t.Target != null), "WW_820 requires an enemy minion target while another Dragon is held");
        var targets = options.Select(t => t.Target).ToArray();
        Check(targets.Length == 2 && targets.All(t => t is Minion) && targets.All(t => t.Id == yeti.Id || t.Id == croc.Id),
            "WW_820 targets exactly the two enemy minions (not heroes or friendly minions)");
        PlayFromHand(g, p, card, yeti);
        Check(!p.Opponent.BoardZone.Contains(yeti) && p.Opponent.BoardZone.Contains(croc) && croc.Damage == 0,
            "WW_820 deals 5 damage to the chosen enemy minion, killing the 4/5 Yeti and leaving the other minion untouched");
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_820").AttackDamage == 5 && p.BoardZone.Single(m => m.Card.Id == "WW_820").Health == 4,
            "WW_820 enters as a 5/4 Dragon");

        // No other Dragon held: untargeted play, no damage.
        var g2 = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_820", "CS2_120" });
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_120");
        GiveMana(q);
        var held = InHand(q, "WW_820");
        Check(PlayOptions(q, held).Length > 0 && PlayOptions(q, held).All(t => t.Target == null),
            "WW_820 offers only the untargeted play while no other Dragon is held");
        PlayFromHand(g2, q, held);
        Check(victim.Damage == 0 && q.Opponent.Hero.Damage == 0 && q.BoardZone.Any(m => m.Card.Id == "WW_820"),
            "WW_820 without a held Dragon deals no damage and can still be played");

        // Only itself (a Dragon) in hand: does not count as the held Dragon even with an enemy minion present.
        var g3 = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_820" });
        var r = g3.Player1;
        Core2026Proof.Summon(r.Opponent, "CS2_120");
        GiveMana(r);
        Check(PlayOptions(r, InHand(r, "WW_820")).All(t => t.Target == null), "WW_820 does not count itself as the held Dragon");
    }

    private static void DragonGolem()
    {
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_822", "WW_344", "DEEP_006", "CS2_182" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_822"));
        var golems = p.BoardZone.Where(m => m.Card.Id == "WW_822").ToArray();
        Check(golems.Length == 3, "WW_822 summons one copy for each of the two Dragons in hand (three Golems total)");
        Check(golems.All(m => m.Controller == p && m.AttackDamage == 3 && m.Health == 4 && m[GameTag.TAUNT] == 1),
            "the original and every Dragon Golem copy are friendly 3/4 Taunt minions");
        Check(Cards.FromId("WW_822").IsRace(Race.DRAGON), "WW_822 itself is a Dragon");

        // No other Dragon in hand: no copies.
        var g2 = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_822", "CS2_182" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_822"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_822", "WW_822 with no other Dragon in hand summons no copy");
    }

    private static void Spurfang()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_814" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_814"));
        var spur = p.BoardZone.Single(m => m.Card.Id == "WW_814");
        Check(spur.AttackDamage == 2 && spur.Health == 5 && spur.IsRace(Race.BEAST), "WW_814 enters as a 2/5 Beast");
        var fromBattlecry = p.BoardZone.Where(m => m.Card.Id != "WW_814").ToArray();
        Check(fromBattlecry.Length == 1 && fromBattlecry[0].Controller == p && fromBattlecry[0].Card.Type == CardType.MINION &&
            fromBattlecry[0].IsRace(Race.BEAST) && fromBattlecry[0].Card.Cost == 2 && fromBattlecry[0].Card.Id != "WW_814",
            "WW_814 Battlecry summons one random Beast whose Cost equals its 2 Attack");

        // Buff Attack to 3: the Deathrattle pulls a 3-Cost Beast.
        Generic.AddEnchantmentBlock(g, Cards.FromId("WW_342e"), spur, spur);
        Check(spur.AttackDamage == 3, "WW_814's Attack is buffed to 3 before it dies");
        Core2026Proof.Kill(g, spur);
        Check(!p.BoardZone.Contains(spur), "WW_814 dies");
        var fromDeath = p.BoardZone.Where(m => m.Card.Id != "WW_814" && !fromBattlecry.Contains(m)).ToArray();
        Check(fromDeath.Length == 1 && fromDeath[0].Controller == p && fromDeath[0].IsRace(Race.BEAST) && fromDeath[0].Card.Cost == 3 &&
            fromDeath[0].Card.Id != "WW_814", "WW_814 Deathrattle summons one random Beast whose Cost equals its current Attack (3 after the buff)");
        Check(p.BoardZone.Contains(fromBattlecry[0]), "the Beast summoned by the Battlecry stays on the board");
    }

    private static void SnakeOilSeller()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_332" }, p2Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        int opponentDeckBefore = p.Opponent.DeckZone.Count;
        PlayFromHand(g, p, InHand(p, "WW_332"));
        var seller = p.BoardZone.Single(m => m.Card.Id == "WW_332");
        Check(seller.AttackDamage == 4 && seller.Health == 5 && seller.IsRace(Race.NAGA), "WW_332 enters as a 4/5 Naga");
        Core2026Proof.Kill(g, seller);
        var oils = p.Opponent.DeckZone.Where(c => c.Card.Id == "WW_331t").ToArray();
        Check(oils.Length == 2 && p.Opponent.DeckZone.Count == opponentDeckBefore + 2,
            "WW_332 Deathrattle shuffles exactly two Snake Oils into the opponent's deck");
        Check(oils.All(o => o.Controller == p.Opponent && o.Zone == p.Opponent.DeckZone && o.Card.Implemented && o.Card[GameTag.TRADEABLE] == 1),
            "each shuffled Snake Oil is a Tradeable implemented token owned by the opponent and sitting in their deck");
        Check(p.DeckZone.All(c => c.Card.Id != "WW_331t") && p.HandZone.Count == 0 && p.Opponent.HandZone.Count == 0,
            "the caster's deck and both hands are untouched");
    }

    private static void Thunderbringer()
    {
        var deck = new[] { "DEEP_030", "CS2_120" }.Concat(Enumerable.Repeat("CS2_182", 18)).ToArray();
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_440" }, p1Deck: deck);
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_440"));
        var thunder = p.BoardZone.Single(m => m.Card.Id == "WW_440");
        Check(thunder.AttackDamage == 6 && thunder.Health == 6 && thunder[GameTag.TAUNT] == 1 && thunder.IsRace(Race.ELEMENTAL),
            "WW_440 enters as a 6/6 Taunt Elemental");
        Core2026Proof.Kill(g, thunder);
        Check(p.BoardZone.Count == 2 && p.BoardZone.Any(m => m.Card.Id == "DEEP_030" && m.Controller == p) &&
            p.BoardZone.Any(m => m.Card.Id == "CS2_120" && m.Controller == p),
            "WW_440 Deathrattle summons one Elemental (DEEP_030) and one Beast (CS2_120) from the deck");
        Check(p.DeckZone.Count == 18 && p.DeckZone.All(c => c.Card.Id != "DEEP_030" && c.Card.Id != "CS2_120"),
            "the recruited Elemental and Beast are removed from the deck");

        // Only an Elemental available: recruits just that one and does not fail the whole Deathrattle.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_440" },
            p1Deck: new[] { "DEEP_030" }.Concat(Enumerable.Repeat("CS2_182", 19)).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_440"));
        Core2026Proof.Kill(g2, q.BoardZone.Single(m => m.Card.Id == "WW_440"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "DEEP_030" && q.DeckZone.Count == 19,
            "WW_440 recruits only the available type when the deck holds no Beast");
    }

    private static void Therazane()
    {
        var deck = new[] { "DEEP_030" }.Concat(Enumerable.Repeat("CS2_182", 19)).ToArray();
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_036", "DEEP_030", "DEEP_034", "CS2_182" }, p1Deck: deck);
        var p = g.Player1;
        var handGeode = (Minion)p.HandZone.Single(c => c.Card.Id == "DEEP_030");
        var handSpider = (Minion)p.HandZone.Single(c => c.Card.Id == "DEEP_034");
        var handYeti = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_182");
        var deckGeode = (Minion)p.DeckZone.Single(c => c.Card.Id == "DEEP_030");
        var deckYeti = p.DeckZone.OfType<Minion>().First(c => c.Card.Id == "CS2_182");
        Check(handGeode.AttackDamage == 2 && handGeode.Health == 1 && handSpider.AttackDamage == 3 && handSpider.Health == 2 &&
            deckGeode.AttackDamage == 2 && deckGeode.Health == 1, "before the Deathrattle the Elementals sit at their printed stats");
        PlayFromHand(g, p, InHand(p, "DEEP_036"));
        var therazane = p.BoardZone.Single(m => m.Card.Id == "DEEP_036");
        Check(therazane.AttackDamage == 7 && therazane.Health == 5 && therazane[GameTag.TAUNT] == 1 && therazane.IsRace(Race.ELEMENTAL),
            "DEEP_036 Therazane enters as a 7/5 Taunt Elemental");
        Check(p.HandZone.Count == 3, "Therazane leaves the three other hand cards");
        Core2026Proof.Kill(g, therazane);
        Check(handGeode.AttackDamage == 4 && handGeode.Health == 2, "DEEP_036 doubles the 2/1 Elemental in hand to 4/2");
        Check(handSpider.AttackDamage == 6 && handSpider.Health == 4, "DEEP_036 doubles the 3/2 Elemental in hand to 6/4");
        Check(deckGeode.AttackDamage == 4 && deckGeode.Health == 2, "DEEP_036 doubles the 2/1 Elemental in deck to 4/2");
        Check(handYeti.AttackDamage == 4 && handYeti.Health == 5 && deckYeti.AttackDamage == 4 && deckYeti.Health == 5,
            "non-Elemental minions in hand and deck are untouched");
        Check(!p.BoardZone.Any(m => m.Card.Id == "DEEP_036"), "Therazane is destroyed by the kill");
    }

    private static void LivingHorizon()
    {
        var card = Cards.FromId("WW_366");
        Check(card[GameTag.TAUNT] == 1 && card[GameTag.DIVINE_SHIELD] == 1 && card.IsRace(Race.ELEMENTAL),
            "WW_366 is an Elemental with printed Taunt and Divine Shield");
        var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_366", "CS2_120", "CS2_182" });
        var p = g.Player1;
        var horizon = InHand(p, "WW_366");
        Check(horizon.Cost == 8 && horizon[GameTag.COST] == 8, "WW_366 costs (1) less for each of the two other cards in hand (10 -> 8)");
        PlayFromHand(g, p, InHand(p, "CS2_120"));
        Check(p.HandZone.Count == 2, "one other card was played, leaving WW_366 and one other card in hand");
        Check(horizon.Cost == 9 && horizon[GameTag.COST] == 9, "after playing one other card the remaining other card discounts WW_366 by 1 (cost 9)");

        // Only itself in hand: full 10 Mana.
        var g2 = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_366" });
        Check(InHand(g2.Player1, "WW_366").Cost == 10, "WW_366 with no other cards in hand costs its full 10 Mana");

        // Full hand: nine other cards -> (1).
        var fillers = new[] { "WW_366" }.Concat(Enumerable.Repeat("CS2_120", 9)).ToArray();
        var g3 = NewGame(CardClass.PALADIN, p1Hand: fillers);
        var p3 = g3.Player1;
        Check(p3.HandZone.Count == 10 && InHand(p3, "WW_366").Cost == 1, "WW_366 with nine other cards in hand costs (1) (10 - 9)");
    }

    private static void BunnyStomper()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_435" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p, "CS2_120"); // Beast 2/3.
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // non-Beast 4/5.
        Check(croc[GameTag.RUSH] == 0 && yeti[GameTag.RUSH] == 0, "before Bunny Stomper no friendly minion has Rush");
        PlayFromHand(g, p, InHand(p, "WW_435"));
        var bunny = p.BoardZone.Single(m => m.Card.Id == "WW_435");
        Check(bunny.AttackDamage == 1 && bunny.Health == 3 && bunny.IsRace(Race.BEAST), "WW_435 enters as a 1/3 Beast");
        Check(croc[GameTag.RUSH] == 1 && bunny[GameTag.RUSH] == 1, "Bunny Stomper gives Rush to friendly Beasts (itself and CS2_120)");
        Check(yeti[GameTag.RUSH] == 0 && yeti.Card[GameTag.RUSH] == 0, "the non-Beast friendly minion does not gain Rush");
        Core2026Proof.Kill(g, bunny);
        Check(!p.BoardZone.Contains(bunny) && p.BoardZone.Contains(croc), "Bunny Stomper dies while the Crocolisk stays");
        Check(croc[GameTag.RUSH] == 0, "the Rush aura leaves with Bunny Stomper");
    }

    private static void ShadowWordSteal()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        enemy.Damage = 2;
        var bystander = Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Play(g, p, "DEEP_021", enemy);
        Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone.Contains(bystander) && !p.Opponent.BoardZone.Contains(enemy),
            "DEEP_021 removes only the targeted enemy minion from the opponent's board");
        Check(enemy.Zone == p.HandZone && p.HandZone.Contains(enemy) && enemy.Controller == p,
            "the stolen minion is now in the caster's hand and controlled by the caster");
        Check(enemy.AttackDamage == 4 && enemy.Health == 5 && enemy.Damage == 0,
            "the stolen minion is reset to its printed 4/5 stats (damage cleared)");
        Check(p.HandZone.Count == 2 && p.Opponent.HandZone.Count == 0 && p.BoardZone.Count == 0,
            "the caster's hand gains the minion; neither board gains a body and the opponent's hand is untouched");
        Check(enemy.Card.Id == "CS2_182" && p.GraveyardZone.Any(c => c.Card.Id == "DEEP_021"), "the spell goes to the graveyard after resolving");

        // The stolen minion can be played by its new controller.
        PlayFromHand(g, p, enemy);
        Check(p.BoardZone.Contains(enemy) && enemy.Controller == p && enemy.AttackDamage == 4 && enemy.Health == 5,
            "the stolen minion can be played by its new controller and enters as a 4/5");
        Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone.Contains(bystander), "the bystander remains on the opponent's board");
    }

    // ------------------------------------------------------------------ final wave

    private static void BlastTortoise()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_346" });
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1 dies to 2 damage.
        PlayFromHand(g, p, InHand(p, "WW_346"));
        var tortoise = p.BoardZone.Single(m => m.Card.Id == "WW_346");
        Check(tortoise.AttackDamage == 2 && tortoise.Health == 7 && tortoise[GameTag.TAUNT] == 1 && tortoise.IsRace(Race.BEAST),
            "WW_346 enters as a 2/7 Taunt Beast");
        Check(yeti.Damage == 2 && yeti.Health == 3 && yeti.Zone == p.Opponent.BoardZone,
            "WW_346 Battlecry deals its 2 Attack to every enemy minion (the 4/5 survives at 3 Health)");
        Check(!p.Opponent.BoardZone.Contains(wisp), "WW_346 Battlecry kills the 1/1 enemy minion with 2 damage");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0 && tortoise.Damage == 0,
            "WW_346 only damages enemy minions (both heroes and the Tortoise itself are untouched)");
    }

    private static void LivingPrairie()
    {
        // No Elemental played last turn: no Cows.
        var g0 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_024" });
        var q0 = g0.Player1;
        PlayFromHand(g0, q0, InHand(q0, "WW_024"));
        Check(q0.BoardZone.Count == 1 && q0.BoardZone.Single().Card.Id == "WW_024", "WW_024 without an Elemental played last turn summons no Cows");

        // Play an Elemental (DEEP_030) on turn 1, wait for the next own turn, then play Living Prairie.
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_030" }, p1Deck: Enumerable.Repeat("WW_024", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_030"));
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(p.NumElementalsPlayedLastTurn == 1, "fixture: DEEP_030 was an Elemental played on the previous own turn");
        PlayFromHand(g, p, InHand(p, "WW_024"));
        Check(p.BoardZone.Any(m => m.Card.Id == "WW_024" && m.AttackDamage == 5 && m.Health == 4), "WW_024 enters as a 5/4 Elemental");
        var cows = p.BoardZone.Where(m => m.Card.Id == "WW_024t").ToArray();
        Check(cows.Length == 2 && cows.All(m => m.Controller == p && m.AttackDamage == 3 && m.Health == 3 &&
            m[GameTag.RUSH] == 1 && m.IsRace(Race.BEAST)), "WW_024 summons two friendly 3/3 Startled Cows with Rush when an Elemental was played last turn");
    }

    private static void WhelpWrangler()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_827" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_827"));
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_827").AttackDamage == 2 && p.BoardZone.Single(m => m.Card.Id == "WW_827").Health == 3,
            "WW_827 enters as a 2/3");
        Check(p.HandZone.Count == 0, "WW_827 does not add a Whelp immediately");
        EndTurn(g, p);
        var whelp = p.HandZone.SingleOrDefault(c => c.Card.Id == "WW_816t");
        Check(whelp != null && p.HandZone.Count == 1, "WW_827 adds exactly one Happy Whelp to hand at the end of the controller's turn");
        var body = (Minion)whelp;
        Check(body.AttackDamage == 1 && body.Health == 2 && body[GameTag.TAUNT] == 1 && body.Card.IsRace(Race.DRAGON),
            "the generated Happy Whelp is a 1/2 Taunt Dragon");
        Check(p.DeckZone.Count == 20 && p.Opponent.DeckZone.Count == 19,
            "the Whelp is generated, not drawn: the controller's deck is untouched (the opponent only takes their normal turn draw)");
    }

    private static void CattleRustler()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_351" }, p1Deck: Enumerable.Repeat("WW_814", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_351"));
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_351").AttackDamage == 3 && p.BoardZone.Single(m => m.Card.Id == "WW_351").Health == 4,
            "WW_351 enters as a 3/4");
        var drawn = (Minion)p.HandZone.Single(c => c.Card.Id == "WW_814");
        Check(drawn.Card.Cost == 5 && drawn.Cost == 2 && CostRules.Quote(p, drawn).Amount == 2,
            "WW_351 draws a Beast (WW_814, 5 Mana) and WW_351e reduces its Cost by (3) (5 -> 2)");
        Check(p.DeckZone.Count == 19 && p.HandZone.Count == 1, "exactly one Beast is drawn from the deck into the hand");
        Check(drawn.AppliedEnchantments.Any(e => e.Card.Id == "WW_351e"), "the printed WW_351e Rustled enchantment is attached to the drawn Beast");

        // No Beast in the deck: the Battlecry draws nothing.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_351" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_351"));
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 20, "WW_351 draws nothing when the deck holds no Beast");
    }

    private static void TakeToTheSkies()
    {
        // Two Dragons (WW_344 Hi Ho Silverwing is a 2/1 Dragon): both are drawn and buffed to 3/2.
        var deck = new[] { "WW_344", "WW_344" }.Concat(Enumerable.Repeat("CS2_182", 18)).ToArray();
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" }, p1Deck: deck);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WW_816");
        var dragons = p.HandZone.OfType<Minion>().Where(m => m.Card.Id == "WW_344").ToArray();
        Check(dragons.Length == 2 && dragons.All(d => d.AttackDamage == 3 && d.Health == 2),
            "WW_816 draws both Dragons (2/1 Hi Ho Silverwings) and gives each +1/+1 (3/2)");
        Check(p.DeckZone.Count == 18 && p.HandZone.Count == 3, "two Dragons were drawn from the 20-card deck into the hand");
        Check(dragons.All(d => d.AppliedEnchantments.Any(e => e.Card.Id == "WW_816e")), "each drawn Dragon carries the printed WW_816e +1/+1 enchantment");

        // One Dragon available: draw and buff that one.
        var g2 = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" },
            p1Deck: new[] { "WW_344" }.Concat(Enumerable.Repeat("CS2_182", 19)).ToArray());
        var q = g2.Player1;
        Core2026Proof.Play(g2, q, "WW_816");
        var one = (Minion)q.HandZone.Single(c => c.Card.Id == "WW_344");
        Check(one.AttackDamage == 3 && one.Health == 2 && q.DeckZone.Count == 19 && q.HandZone.Count == 2,
            "WW_816 draws and buffs the only Dragon available");

        // No Dragon: nothing drawn.
        var g3 = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var r = g3.Player1;
        Core2026Proof.Play(g3, r, "WW_816");
        Check(r.HandZone.Count == 1 && r.DeckZone.Count == 20, "WW_816 draws nothing when no Dragon is in the deck");
    }

    private static void CropRotation()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WW_368");
        var gnomes = p.BoardZone.Where(m => m.Card.Id == "WW_368t").ToArray();
        Check(gnomes.Length == 4 && gnomes.All(m => m.Controller == p && m.AttackDamage == 1 && m.Health == 1 &&
            m.IsRace(Race.UNDEAD) && m[GameTag.RUSH] == 1), "WW_368 summons four friendly 1/1 Undead with Rush");
        EndTurn(g, p);
        Check(p.BoardZone.Count == 0 && gnomes.All(m => m.Zone == p.GraveyardZone),
            "all four Gnomes on the Range die at the end of the controller's turn");
    }

    private static void TrustyCompanion()
    {
        // Target with a minion type (CS2_120 is a Beast): +2/+3 and draw a Beast.
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        var beast = Core2026Proof.Summon(p, "CS2_120"); // 2/3
        Core2026Proof.Play(g, p, "WW_027", beast);
        Check(beast.AttackDamage == 4 && beast.Health == 6, "WW_027 gives the target Beast +2/+3 (2/3 -> 4/6)");
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == "CS2_120") == 2 && p.DeckZone.Count == 19,
            "WW_027 draws a minion of the target's type (Beast) from the deck");
        Check(beast.AppliedEnchantments.Any(e => e.Card.Id == "WW_027e"), "the printed WW_027e Sidekick's Sidearm enchantment is attached to the target");

        // Target without a minion type (CS2_182 Yeti): +2/+3 only, no draw.
        var g2 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        var yeti = Core2026Proof.Summon(q, "CS2_182"); // 4/5
        Core2026Proof.Play(g2, q, "WW_027", yeti);
        Check(yeti.AttackDamage == 6 && yeti.Health == 8, "WW_027 gives the target Yeti +2/+3 (4/5 -> 6/8)");
        Check(q.HandZone.Count == 1 && q.DeckZone.Count == 20, "WW_027 draws nothing when the target has no minion type");
    }

    // ------------------------------------------------------------------ round 5: bullets, weapons, Outcast, Highlander

    private static void Gattlesnake()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_431" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_431"));
        var snake = p.BoardZone.Single(m => m.Card.Id == "WW_431");
        Check(snake.AttackDamage == 1 && snake.Health == 5 && snake.IsRace(Race.BEAST), "WW_431 enters as a 1/5 Beast");
        Check(snake[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0 && (snake.AppliedEnchantments == null || snake.AppliedEnchantments.All(e => e.Card.Id != "WW_431e")),
            "WW_431 starts with no loaded bullets");
        var big = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        for (int i = 0; i < 3; i++) Generic.AddEnchantmentBlock(g, Cards.FromId("WW_423e"), big, big); // 10/11 survives 4 bullets.
        Check(big.AttackDamage == 10 && big.Health == 11, "fixture: enemy Yeti buffed to 10/11 so it survives the bullet volley");
        EndTurn(g, p);
        Check(snake[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2 && snake.AppliedEnchantments.Count(e => e.Card.Id == "WW_431e") == 2,
            "WW_431 loads two bullets (two WW_431e) at the end of the first turn");
        EndTurn(g, p.Opponent);
        EndTurn(g, p);
        Check(snake[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4 && snake.AppliedEnchantments.Count(e => e.Card.Id == "WW_431e") == 4,
            "WW_431 loads two more bullets at the end of its next turn (four total)");
        Core2026Proof.Kill(g, snake);
        Check(!p.BoardZone.Contains(snake), "WW_431 dies");
        Check(p.Opponent.Hero.Damage + big.Damage == 4, "WW_431 Deathrattle fires its four loaded bullets at random enemies (total 4 damage)");
        Check(p.Hero.Damage == 0 && big.Zone == p.Opponent.BoardZone, "the bullets only hit enemies and the 10/11 minion survives");
    }

    private static void DangBlastedElemental()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_397" });
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");        // friendly non-Elemental 4/5
        var friendlyEle = Core2026Proof.Summon(p, "DEEP_034"); // friendly Elemental 3/2 (would die to 2 damage)
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // enemy 1/1
        var enemyEle = Core2026Proof.Summon(p.Opponent, "DEEP_034"); // enemy Elemental 3/2 (dies to 2 damage)
        PlayFromHand(g, p, InHand(p, "WW_397"));
        var blasted = p.BoardZone.Single(m => m.Card.Id == "WW_397");
        Check(blasted.AttackDamage == 3 && blasted.Health == 3 && blasted[GameTag.TAUNT] == 1 && blasted.IsRace(Race.ELEMENTAL),
            "WW_397 enters as a 3/3 Taunt Elemental");
        Core2026Proof.Kill(g, blasted);
        Check(yeti.Damage == 2 && yeti.Health == 3 && yeti.Zone == p.BoardZone, "WW_397 Deathrattle deals 2 damage to the friendly non-Elemental minion");
        Check(friendlyEle.Damage == 0 && friendlyEle.Health == 2 && friendlyEle.Zone == p.BoardZone,
            "friendly Elementals are exempt from WW_397's Deathrattle");
        Check(!p.Opponent.BoardZone.Contains(wisp) && !p.Opponent.BoardZone.Contains(enemyEle) && p.Opponent.BoardZone.Count == 0,
            "enemy minions (including an enemy Elemental) take 2 damage and die");
        Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0, "WW_397 does not damage either hero");
    }

    private static void FistfulOfCorpses()
    {
        // Four available Corpses: 4 damage to the target, no spending.
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "CS2_120" }, enableCorpses: true);
        var p = g.Player1;
        CorpseRules.Gain(p, 4);
        Check(CorpseRules.Available(p) == 4, "fixture: four Corpses available");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "WW_354", yeti);
        Check(yeti.Damage == 4 && yeti.Health == 1 && yeti.Zone == p.Opponent.BoardZone,
            "WW_354 deals damage equal to the 4 available Corpses to the target minion");
        Check(CorpseRules.Available(p) == 4, "WW_354 does not spend the Corpses it counts");
        Check(p.HandZone.Count == 1, "only the fixture card remains in hand");

        // Zero Corpses: no damage.
        var g2 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "CS2_120" }, enableCorpses: true);
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(g2, q, "WW_354", victim);
        Check(victim.Damage == 0 && victim.Health == 5, "WW_354 deals no damage with zero Corpses");

        // Five Corpses: 5 damage kills a 4/5 minion.
        var g3 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "CS2_120" }, enableCorpses: true);
        var r = g3.Player1;
        CorpseRules.Gain(r, 5);
        var doomed = Core2026Proof.Summon(r.Opponent, "CS2_182");
        Core2026Proof.Play(g3, r, "WW_354", doomed);
        Check(!r.Opponent.BoardZone.Contains(doomed), "WW_354 with five Corpses kills the 4/5 minion");
        Check(CorpseRules.Available(r) == 5, "the lethal Fistful of Corpses still spends no Corpses");
    }

    private static void Starshooter()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_813", "CS2_120" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_813"));
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "WW_813" && weapon.AttackDamage == 2 && weapon.Durability == 3,
            "WW_813 equips as a 2/3 weapon");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120", "the weapon does not add an Arcane Shot before an attack");
        var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == p.Opponent.Hero.Id);
        Check(attack != null && g.Process(attack), "hero attack with Starshooter accepted");
        Check(p.Opponent.Hero.Damage == 2, "the hero deals the weapon's 2 Attack to the enemy hero");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "DS1_185"), "Starshooter grants an Arcane Shot (DS1_185) after the hero attacks");
        Check(p.HandZone.Single(c => c.Card.Id == "DS1_185").Cost == 1, "the granted card is the 1-Cost Classic Arcane Shot");
        Check(weapon.Durability == 2, "the weapon loses 1 Durability for the attack");
        Check(p.Options().All(t => t.PlayerTaskType != PlayerTaskType.HERO_ATTACK), "the hero cannot attack a second time this turn");
    }

    private static void MinecartCruiser()
    {
        // Played an Elemental last turn: no Overload.
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "DEEP_030" }, p1Deck: Enumerable.Repeat("WW_326", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_030"));
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(p.NumElementalsPlayedLastTurn == 1, "fixture: an Elemental (DEEP_030) was played last turn");
        Check(Cards.FromId("WW_326").Overload == 2, "WW_326 printed Overload amount is 2");
        var minecart = InHand(p, "WW_326");
        PlayFromHand(g, p, minecart);
        var cruiser = p.BoardZone.Single(m => m.Card.Id == "WW_326");
        Check(cruiser.AttackDamage == 4 && cruiser.Health == 5 && cruiser[GameTag.RUSH] == 1, "WW_326 enters as a 4/5 with Rush");
        Check(p.OverloadOwed == 0 && p.OverloadThisGame == 0, "WW_326 does not Overload after an Elemental was played last turn");

        // No Elemental last turn: Overload (2).
        var g2 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_326" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_326"));
        Check(q.BoardZone.Single(m => m.Card.Id == "WW_326").AttackDamage == 4, "WW_326 still enters as a 4/5 without an Elemental last turn");
        Check(q.OverloadOwed == 2 && q.OverloadThisGame == 2, "WW_326 overloads for 2 Mana without an Elemental last turn");
    }

    private static void TripleSevens()
    {
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "WW_410", victim);
        Check(!p.Opponent.BoardZone.Contains(victim), "WW_410 deals 7 damage to the target minion, killing the 4/5 Yeti");
        Check(p.HandZone.Count == 8 && p.DeckZone.Count == 13, "WW_410 draws 7 cards (the fixture filler plus 7 drawn = 8 in hand; 20 -> 13 in deck)");
    }

    private static void MidnightWolf()
    {
        // Played from the left edge of the hand: Outcast is active, so a copy is summoned.
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_406", "CS2_120" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_406"));
        var wolves = p.BoardZone.Where(m => m.Card.Id == "WW_406").ToArray();
        Check(wolves.Length == 2 && wolves.All(m => m.Controller == p && m.AttackDamage == 6 && m.Health == 6 && m[GameTag.RUSH] == 1),
            "WW_406 played from the edge of the hand triggers Outcast and summons a copy of itself (two friendly 6/6 Rush Wolves)");

        // Played from the middle of the hand: no Outcast copy.
        var g2 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "CS2_120", "WW_406", "CS2_182" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_406"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_406",
            "WW_406 played from the middle of the hand does not trigger Outcast (one body)");
    }

    private static void Battlepickaxe()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_347" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_347"));
        var pickaxe = p.Hero.Weapon;
        Check(pickaxe != null && pickaxe.Card.Id == "WW_347" && pickaxe.AttackDamage == 4 && pickaxe.Durability == 1,
            "WW_347 equips as a 4/1 weapon");
        Core2026Proof.Play(g, p, "WW_367"); // 2/2 Taunt minion.
        Check(pickaxe.Durability == 2, "playing a Taunt minion with Battlepickaxe equipped adds +1 Durability (1 -> 2)");
        Core2026Proof.Play(g, p, "CS2_182"); // non-Taunt minion.
        Check(pickaxe.Durability == 2, "playing a non-Taunt minion does not add Durability");
        Core2026Proof.Play(g, p, "WW_346"); // 6-mana Taunt Battlecry minion.
        Check(pickaxe.Durability == 3, "every Taunt minion played adds another +1 Durability (2 -> 3)");
        Check(p.BoardZone.Count == 3, "all three played minions are on the board");
    }

    private static void HorseshoeSlinger()
    {
        // Quickdraw active: the random hit plus one of its (original) neighbors each take 2 damage.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var drawn = ToHand(p, "WW_900");
        Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Summon(p.Opponent, "CS2_120");
        PlayFromHand(g, p, drawn);
        var board = p.Opponent.BoardZone.ToArray();
        Check(board.Length == 3 && board.Sum(m => m.Damage) == 4, "WW_900 Quickdraw deals 2 damage to the random target and 2 damage to one neighbor (two 2/3 Crocolisks survive damaged, total 4 damage)");
        var damaged = board.Select((m, i) => (m, i)).Where(x => x.m.Damage > 0).Select(x => x.i).ToArray();
        Check(damaged.Length == 2 && Math.Abs(damaged[0] - damaged[1]) == 1 && damaged.All(i => board[i].Damage == 2),
            "exactly two adjacent enemy minions took the two 2-damage hits");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0 && p.HandZone.All(c => c.Card.Id != "GAME_005"), "both heroes are untouched and no Coin is created");

        // Opening-hand copy: no Quickdraw, exactly one random enemy minion takes 2.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_900" });
        var q = g2.Player1;
        Core2026Proof.Summon(q.Opponent, "CS2_120");
        Core2026Proof.Summon(q.Opponent, "CS2_120");
        Core2026Proof.Summon(q.Opponent, "CS2_120");
        PlayFromHand(g2, q, InHand(q, "WW_900"));
        var board2 = q.Opponent.BoardZone.ToArray();
        Check(board2.Length == 3 && board2.Sum(m => m.Damage) == 2 && board2.Count(m => m.Damage == 2) == 1,
            "WW_900 without Quickdraw deals 2 damage to exactly one random enemy minion");

        // No enemy minions: the Battlecry fizzles and never hits the enemy hero.
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_900" });
        var r = g3.Player1;
        PlayFromHand(g3, r, InHand(r, "WW_900"));
        Check(r.Opponent.Hero.Damage == 0 && r.BoardZone.Any(m => m.Card.Id == "WW_900"), "WW_900 with no enemy minions deals no damage to the enemy hero");
    }

    private static void DartThrow()
    {
        // Both darts hit the only enemy minion (10/11 survives): 4 damage and a Coin.
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var big = Core2026Proof.Summon(p.Opponent, "CS2_182");
        for (int i = 0; i < 3; i++) Generic.AddEnchantmentBlock(g, Cards.FromId("WW_423e"), big, big); // 10/11.
        Core2026Proof.Play(g, p, "WW_006");
        Check(big.Damage == 4 && big.Health == 7 && big.Zone == p.Opponent.BoardZone, "WW_006 throws both $2 darts at the only enemy minion (4 damage)");
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 1, "WW_006 grants a Coin when both darts hit the same minion");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "WW_006 never hits either hero");

        // A lone 1/1 dies to the first dart; the second dart has no target, so the darts did not hit the same minion.
        var g2 = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var wisp = Core2026Proof.Summon(q.Opponent, "CS2_231");
        Core2026Proof.Play(g2, q, "WW_006");
        Check(!q.Opponent.BoardZone.Contains(wisp), "WW_006 kills a lone 1/1 enemy minion with the first dart");
        Check(q.HandZone.All(c => c.Card.Id != "GAME_005"), "WW_006 grants no Coin when the first dart kills the only target");
        Check(q.Opponent.Hero.Damage == 0, "the fizzled second dart does not hit the enemy hero");
    }

    private static void PipThePotent()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_394", "DEEP_011", "WW_806", "CS2_120", "CS2_182" });
        var p = g.Player1;
        Check(p.HandZone.Count(c => c.Cost == 1) == 2, "fixture: two 1-Cost cards (DEEP_011, WW_806) in hand");
        PlayFromHand(g, p, InHand(p, "WW_394"));
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_394").AttackDamage == 3 && p.BoardZone.Single(m => m.Card.Id == "WW_394").Health == 3,
            "WW_394 enters as a 3/3");
        Check(p.HandZone.Count == 6 && p.HandZone.Count(c => c.Card.Id == "DEEP_011") == 2 && p.HandZone.Count(c => c.Card.Id == "WW_806") == 2,
            "WW_394 copies each 1-Cost card in hand once (two DEEP_011 and two WW_806)");
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_120") == 1 && p.HandZone.Count(c => c.Card.Id == "CS2_182") == 1,
            "cards costing more than 1 are not copied");
        Check(p.HandZone.Where(c => c.Card.Id == "DEEP_011").Select(c => c.Id).Distinct().Count() == 2,
            "the copies are new entities, not the same card twice");
    }

    private static void GaslightGatekeeper()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_398", "CS2_120", "DEEP_011" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_398"));
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == 20,
            "WW_398 shuffles the two other hand cards into the deck and draws two cards (20-card deck preserved)");
        var all = p.HandZone.Concat(p.DeckZone).ToArray();
        Check(all.Count(c => c.Card.Id == "CS2_120") == 1 && all.Count(c => c.Card.Id == "DEEP_011") == 1 &&
            all.Count(c => c.Card.Id == "CS2_182") == 20,
            "the shuffled hand cards and the deck keep their exact contents (2 shuffled in, 2 drawn back)");
        Check(p.BoardZone.Count(m => m.Card.Id == "WW_398") == 1 && all.All(c => c.Card.Id != "WW_398"),
            "WW_398 itself stays on the board (never shuffled or redrawn)");

        // Empty hand after playing the Gatekeeper: draws 0 and leaves the deck untouched.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_398" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_398"));
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 20, "WW_398 with no other cards in hand shuffles nothing and draws 0");
    }

    private static void ObsidianRevenant()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "DEEP_005" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_005"));
        var body = p.BoardZone.Single(m => m.Card.Id == "DEEP_005");
        Check(body.AttackDamage == 4 && body.Health == 6 && body[GameTag.TAUNT] == 1 && body.IsRace(Race.ELEMENTAL),
            "DEEP_005 enters as a 4/6 Taunt Elemental");
        Core2026Proof.Kill(g, body);
        var summoned = p.BoardZone.ToArray();
        Check(summoned.Length == 2 && p.BoardZone.Count == 2, "DEEP_005 Deathrattle summons two minions");
        Check(summoned.All(m => m.Controller == p && m.Card.Type == CardType.MINION && m.Card.Cost <= 3 &&
            m.Card[GameTag.DEATHRATTLE] == 1 && m.Card.Id != "DEEP_005"), "both summoned minions are Deathrattle minions costing (3) or less");
        Check(summoned.Select(m => m.Card.Id).Distinct().Count() == 2, "the two summoned Deathrattle minions are distinct");
    }

    private static void ShellGame()
    {
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WW_416");
        var generated = p.HandZone.Where(c => c.Card.Id != "CS2_120").ToArray();
        Check(generated.Length == 3 && p.HandZone.Count == 4, "WW_416 adds one Epic, one Rare and one Common card to the hand");
        Check(generated.Select(c => c.Card.Rarity).OrderBy(r => r)
            .SequenceEqual(new[] { Rarity.COMMON, Rarity.RARE, Rarity.EPIC }.OrderBy(r => r)),
            "the three generated cards are one Common, one Rare and one Epic");
        Check(generated.All(c => c.Card.Class != CardClass.ROGUE && c.Card.Class != CardClass.NEUTRAL && c.Card.Class != CardClass.INVALID),
            "every generated card is a class card from another class (no Rogue, no neutral)");
        Check(generated.All(c => c.Controller == p && c.Zone == p.HandZone), "the generated cards are in the caster's hand");
    }

    private static void EliseBadlandsSavior()
    {
        // Highlander deck: twenty distinct WILD_WEST minions.
        var highlander = new[]
        {
            "WW_901", "WW_906", "WW_391", "WW_344", "WW_342", "WW_423", "WW_807", "WW_367", "WW_363", "WW_808",
            "WW_382", "WW_434", "WW_360", "WW_433", "WW_814", "WW_820", "WW_822", "WW_332", "WW_440", "WW_366"
        };
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_392" }, p1Deck: highlander);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates, "fixture: the 20-card deck started with no duplicate cards");
        PlayFromHand(g, p, InHand(p, "WW_392"));
        var elise = p.BoardZone.Single(m => m.Card.Id == "WW_392");
        Check(elise.AttackDamage == 5 && elise.Health == 5, "WW_392 enters as a 5/5");
        var copies = p.BoardZone.Where(m => m.Card.Id != "WW_392").ToArray();
        Check(copies.Length == 4 && p.BoardZone.Count == 5, "WW_392 summons 5/5 copies of four random minions from the deck");
        Check(copies.All(m => m.Controller == p && m.AttackDamage == 5 && m.Health == 5 && m.Card.Type == CardType.MINION),
            "every summoned copy is a 5/5 minion controlled by the caster");
        Check(p.DeckZone.Count == 20, "the original minions stay in the deck (the Battlecry copies them)");
        Check(copies.All(m => m.AppliedEnchantments.Any(e => e.Card.Id == "WW_392e")), "each copy carries the WW_392e Honorary Outlaw 5/5 enchantment");
        Check(copies.All(m => highlander.Contains(m.Card.Id)), "every copy is a minion that was in the starting deck");
        Check(copies.Select(m => m.Card.Id).Distinct().Count() == 4, "the four copies come from four distinct deck minions");

        // Deck that started with duplicates: no copies.
        var g2 = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_392" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        Check(!q.StartedWithoutDuplicates, "fixture: a deck of twenty Yetis did not start duplicate-free");
        PlayFromHand(g2, q, InHand(q, "WW_392"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_392" && q.DeckZone.Count == 20,
            "WW_392 summons no copies when the deck started with duplicates");
    }

    // ------------------------------------------------------------------ round 5 second wave

    private static void OgreGangOutlaw()
    {
        int normal = 0, redirected = 0;
        for (int seed = 1; seed <= 16; seed++)
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_418" }, seed: seed);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // intended target 4/5
            var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // another enemy 1/1
            PlayFromHand(g, p, InHand(p, "WW_418"));
            var outlaw = p.BoardZone.Single(m => m.Card.Id == "WW_418");
            Check(outlaw.AttackDamage == 4 && outlaw.Health == 4 && outlaw[GameTag.RUSH] == 1, "WW_418 enters as a 4/4 with Rush");
            var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
                t.Source?.Id == outlaw.Id && t.Target?.Id == yeti.Id);
            Check(attack != null && g.Process(attack), "seed " + seed + ": Rush attack on the chosen enemy minion accepted");
            bool hitIntended = yeti.Damage == 4;
            bool hitHero = p.Opponent.Hero.Damage == 4;
            bool hitWisp = !p.Opponent.BoardZone.Contains(wisp);
            Check((hitIntended ? 1 : 0) + (hitHero ? 1 : 0) + (hitWisp ? 1 : 0) == 1,
                "seed " + seed + ": the attack lands on exactly one enemy character (intended Yeti, enemy hero or the other minion)");
            if (hitIntended)
            {
                Check(p.Opponent.Hero.Damage == 0 && wisp.Damage == 0 && yeti.Health == 1, "seed " + seed + ": normal attack hits only the intended Yeti");
                normal++;
            }
            else
            {
                Check(yeti.Damage == 0, "seed " + seed + ": the wrong-enemy redirect leaves the intended Yeti untouched");
                redirected++;
            }
        }
        Check(normal > 0 && redirected > 0, "across 16 seeds both the normal attack and the 50% wrong-enemy attack occur (normal=" + normal + ", redirected=" + redirected + ")");
    }

    private static void OgreGangAce()
    {
        int shield = 0, lifesteal = 0;
        for (int seed = 1; seed <= 20; seed++)
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_420" }, seed: seed);
            var p = g.Player1;
            var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3 target: dies to 5 Attack and only deals 2 back, so the Ace survives.
            p.Hero.Damage = 2;
            PlayFromHand(g, p, InHand(p, "WW_420"));
            var ace = p.BoardZone.Single(m => m.Card.Id == "WW_420");
            Check(ace.AttackDamage == 5 && ace.Health == 4 && ace[GameTag.RUSH] == 1, "WW_420 enters as a 5/4 with Rush");
            var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
                t.Source?.Id == ace.Id && t.Target?.Id == croc.Id);
            Check(attack != null && g.Process(attack), "seed " + seed + ": Ace attacks the enemy Crocolisk");
            Check(!p.Opponent.BoardZone.Contains(croc) && p.BoardZone.Contains(ace),
                "seed " + seed + ": the 5-Attack Ace kills the 2/3 Crocolisk and survives the attack");
            // Divine Shield branch: the granted shield absorbs the Crocolisk's 2 counter-damage (Ace stays at 4 Health).
            // Lifesteal branch: no shield, Ace drops to 2 Health and the Lifesteal tag stays on it.
            bool shieldBranch = ace.Health == 4 && ace.Damage == 0 && ace[GameTag.LIFESTEAL] == 0;
            bool lifestealBranch = ace.Health == 2 && ace[GameTag.LIFESTEAL] == 1;
            Check(shieldBranch != lifestealBranch, "seed " + seed + ": the Ace gains exactly one of Divine Shield (absorbing the counter-damage) or Lifesteal from its attack trigger");
            if (shieldBranch)
            {
                Check(p.Hero.Damage == 2, "seed " + seed + ": the Divine Shield branch does not heal the hero");
                shield++;
            }
            else
            {
                Check(p.Hero.Damage == 0 && p.Hero.Health == 30, "seed " + seed + ": the Lifesteal branch heals the hero for the attack damage");
                lifesteal++;
            }
        }
        Check(shield > 0 && lifesteal > 0, "across 20 seeds both 50% outcomes occur (Divine Shield=" + shield + ", Lifesteal=" + lifesteal + ")");
    }

    private static void SaddleUp()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_812" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p, "CS2_120"); // 2/3 Beast.
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5 non-Beast.
        PlayFromHand(g, p, InHand(p, "WW_812"));
        Check(croc.AppliedEnchantments?.Any(e => e.Card.Id == "WW_812e") == true && yeti.AppliedEnchantments?.Any(e => e.Card.Id == "WW_812e") == true,
            "WW_812 attaches the WW_812e Saddled Up Deathrattle enchantment to every friendly minion");
        Core2026Proof.Kill(g, yeti);
        var first = p.BoardZone.Where(m => m.Id != croc.Id).ToArray();
        Check(first.Length == 1 && p.BoardZone.Contains(croc), "the Yeti's granted Deathrattle summons one Beast while the Crocolisk stays");
        Check(first[0].Controller == p && first[0].IsRace(Race.BEAST) && first[0].Card.Cost <= 3 && first[0].Card.Id != "WW_812",
            "the Beast summoned by the granted Deathrattle costs (3) or less");
        Core2026Proof.Kill(g, croc);
        Check(p.BoardZone.Count == 2, "the Crocolisk's granted Deathrattle summons another Beast");
        Check(p.BoardZone.All(m => m.Controller == p && m.IsRace(Race.BEAST) && m.Card.Cost <= 3),
            "both Beasts summoned by the two granted Deathrattles cost (3) or less");
    }

    private static void IridescentGyreworm()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_035" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p, "CS2_120");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Check(!BonusEffects.Pool.Any(k => BonusEffects.Active(croc, k)) && !BonusEffects.Pool.Any(k => BonusEffects.Active(yeti, k)),
            "fixture: neither friendly minion has a Bonus Effect before the Deathrattle");
        PlayFromHand(g, p, InHand(p, "DEEP_035"));
        var worm = p.BoardZone.Single(m => m.Card.Id == "DEEP_035");
        Check(worm.AttackDamage == 4 && worm.Health == 3 && worm.IsRace(Race.ELEMENTAL), "DEEP_035 enters as a 4/3 Elemental");
        Core2026Proof.Kill(g, worm);
        Check(BonusEffects.Pool.Count(k => BonusEffects.Active(croc, k)) == 1, "DEEP_035 gives the friendly Crocolisk exactly one random Bonus Effect");
        Check(BonusEffects.Pool.Count(k => BonusEffects.Active(yeti, k)) == 1, "DEEP_035 gives the friendly Yeti exactly one random Bonus Effect");
    }

    private static void ThirstyDrifter()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_387", "CS2_120", "WW_806", "DEEP_011" });
        var p = g.Player1;
        var drifter = InHand(p, "WW_387");
        Check(drifter.Cost == 6, "WW_387 costs its full 6 Mana before any 1-Cost card was played");
        PlayFromHand(g, p, InHand(p, "CS2_120")); // 2-Cost card.
        Check(drifter.Cost == 6, "playing a 2-Cost card does not discount WW_387");
        PlayFromHand(g, p, InHand(p, "WW_806")); // 1-Cost spell.
        Check(drifter.Cost == 5, "playing a 1-Cost card discounts WW_387 by (1) (6 -> 5)");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_120");
        PlayFromHand(g, p, InHand(p, "DEEP_011"), victim); // another 1-Cost spell.
        Check(drifter.Cost == 4, "a second 1-Cost card discounts WW_387 again (5 -> 4)");
        PlayFromHand(g, p, drifter);
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_387");
        Check(body.AttackDamage == 4 && body.Health == 6 && body[GameTag.TAUNT] == 1, "WW_387 is played at its reduced cost as a 4/6 Taunt");
    }

    private static void TramHeist()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var p2 = p.Opponent;
        EndTurn(g, p);
        var o1 = AddHeld(p2, "WW_901");
        var o2 = AddHeld(p2, "WW_806");
        PlayFromHand(g, p2, o1);
        PlayFromHand(g, p2, o2);
        Check(p2.BoardZone.Count(m => m.Card.Id == "WW_901") == 1 && p2.BoardZone.Count(m => m.Card.Id == "WW_806t") == 2,
            "fixture: the opponent played WW_901 and WW_806 on its turn");
        EndTurn(g, p2);
        int handBefore = p.HandZone.Count;
        var spell = ToHand(p, "WW_053");
        Check(p.HandZone.Count == handBefore + 1, "fixture: WW_053 is in hand");
        PlayFromHand(g, p, spell);
        Check(p.HandZone.Count == handBefore + 2, "WW_053 adds a copy of each of the opponent's two last-turn plays to the caster's hand");
        Check(p.HandZone.Count(c => c.Card.Id == "WW_901") == 1 && p.HandZone.Count(c => c.Card.Id == "WW_806") == 1,
            "the copies are exactly the cards the opponent played last turn (WW_901 and WW_806)");
        Check(p.GraveyardZone.Any(c => c.Card.Id == "WW_053"), "WW_053 resolves to the graveyard");
        Check(p2.HandZone.Count == 1 && p2.HandZone.Single().Card.Id == "CS2_182",
            "the opponent's hand is untouched: only the normal turn draw (CS2_182) remains, and no copy was taken from it");
    }

    private static void AmphibiousElixir()
    {
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        p.Hero.Damage = 4;
        Core2026Proof.Play(g, p, "WW_080", p.Hero);
        Check(p.Hero.Damage == 0 && p.Hero.Health == 30, "WW_080 restores 5 Health to the damaged friendly hero (4 damage healed to 0)");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "WW_080 opens a three-option Discover after healing");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.SPELL && o.Card.Collectible && o.Card.Implemented),
            "every Discover offer is a collectible implemented spell from the shared spell pool");
        int pickedId = p.Choice.Choices[1];
        string pickedSpellId = g.IdEntityDic[pickedId].Card.Id;
        Check(g.Process(ChooseTask.Pick(p, pickedId)), "WW_080 Discover pick accepted");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == pickedSpellId),
            "the chosen spell enters the caster's hand alongside the fixture card");
    }

    private static void BadlandsBandits()
    {
        // Empty hand: all eight Bandits fit in hand.
        var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_345" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_345"));
        Check(p.BoardZone.Count == 0 && p.HandZone.Count == 8, "WW_345 with an empty hand puts all eight Bandits into the hand");
        var handBandits = p.HandZone.OfType<Minion>().ToArray();
        Check(handBandits.Length == 8 && handBandits.All(m => m.Card.Id.StartsWith("WW_345t", StringComparison.Ordinal) && m.AttackDamage == 3 && m.Health == 2),
            "all eight are 3/2 Bandit tokens");
        Check(handBandits.All(m => BonusEffects.Pool.Any(k => BonusEffects.Active(m, k) || m.Card[k] > 0 ||
            (k == BonusEffects.Elusive && m.Card[(GameTag)1211] == 1))),
            "every Bandit carries one of the eight Bonus Effect keywords");

        // Nine other cards in hand: only one Bandit fits; the other seven are summoned.
        var fillers = new[] { "WW_345" }.Concat(Enumerable.Repeat("CS2_120", 9)).ToArray();
        var g2 = NewGame(CardClass.PALADIN, p1Hand: fillers);
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_345"));
        Check(q.HandZone.Count == 10 && q.HandZone.OfType<Minion>().Count(m => m.Card.Id.StartsWith("WW_345t", StringComparison.Ordinal)) == 1,
            "with nine other cards in hand only one Bandit fits in the hand");
        var summoned = q.BoardZone.ToArray();
        Check(summoned.Length == 7 && summoned.All(m => m.Controller == q && m.Card.Id.StartsWith("WW_345t", StringComparison.Ordinal) &&
            m.AttackDamage == 3 && m.Health == 2),
            "the seven Bandits that could not fit in hand are summoned as 3/2 minions instead");
        Check(summoned.All(m => BonusEffects.Pool.Any(k => BonusEffects.Active(m, k) || m.Card[k] > 0 ||
            (k == BonusEffects.Elusive && m.Card[(GameTag)1211] == 1))),
            "every overflow Bandit also carries one of the eight Bonus Effect keywords");
    }

    private static void DragonTales()
    {
        // Branch 1: Short Stories — two Dragons costing (5) or less.
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var card = ToHand(p, "WW_821");
        GiveMana(p);
        var options = PlayOptions(p, card);
        Check(options.Any(t => t.ChooseOne == 1) && options.Any(t => t.ChooseOne == 2), "WW_821 offers both Choose One branches");
        Check(g.Process(options.First(t => t.ChooseOne == 1)), "WW_821 Short Stories branch accepted");
        var dragons1 = p.HandZone.Where(c => c.Card.Id != "CS2_120").ToArray();
        Check(dragons1.Length == 2 && dragons1.All(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DRAGON) && c.Card.Cost <= 5),
            "Short Stories gives two random Dragons costing (5) or less");
        Check(p.HandZone.Count == 3, "the two Dragons join the fixture card in hand");

        // Branch 2: Tall Tales — two Dragons costing more than (5).
        var g2 = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var card2 = ToHand(q, "WW_821");
        GiveMana(q);
        var branch2 = PlayOptions(q, card2).FirstOrDefault(t => t.ChooseOne == 2);
        Check(branch2 != null && g2.Process(branch2), "WW_821 Tall Tales branch accepted");
        var dragons2 = q.HandZone.Where(c => c.Card.Id != "CS2_120").ToArray();
        Check(dragons2.Length == 2 && dragons2.All(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.DRAGON) && c.Card.Cost > 5),
            "Tall Tales gives two random Dragons costing more than (5)");
        Check(q.HandZone.Count == 3, "the two Dragons join the fixture card in hand");
    }

    private static void SwarmOfLightbugs()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_052" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_052"));
        var bugs = p.BoardZone.Where(m => m.Card.Id == "WW_052t").ToArray();
        Check(bugs.Length == 7 && p.BoardZone.Count == 7, "WW_052 fills the seven-minion board with 1/1 Lightbugs");
        Check(bugs.All(m => m.Controller == p && m.AttackDamage == 1 && m.Health == 1 && m[GameTag.LIFESTEAL] == 1 && m.IsRace(Race.BEAST)),
            "each Lightbug is a friendly 1/1 Lifesteal Beast");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_052t2" && p.HandZone.Single().Cost == 1,
            "the three excess Lightbugs are saved in a 1-Cost Bottled Lightbugs card in hand");
        var bottle = InHand(p, "WW_052t2");
        Check(bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "the Bottle stores the excess count (10 - 7 = 3)");
        Core2026Proof.Kill(g, bugs[0]);
        Core2026Proof.Kill(g, bugs[1]);
        Core2026Proof.Kill(g, bugs[2]);
        Check(p.BoardZone.Count == 4 && p.DeckZone.Count == 20, "fixture: three Lightbugs died, opening three board slots");
        PlayFromHand(g, p, bottle);
        Check(p.BoardZone.Count == 7 && p.BoardZone.Count(m => m.Card.Id == "WW_052t") == 7, "playing the Bottle summons the three stored excess Lightbugs");
        Check(p.HandZone.Count == 0, "the Bottle leaves the hand when played");
        Check(p.GraveyardZone.Count(c => c.Card.Id == "WW_052t") == 3 && p.BoardZone.Count(m => m.Card.Id == "WW_052t") == 7,
            "all ten Lightbugs were summoned across the spell and the Bottle (7 on board + 3 dead)");
    }

    // ------------------------------------------------------------------ round 7: Barrel of Sludge cluster

    private static void BarrelAndTramMechanic()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_044" });
        var p = g.Player1;
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1 lowest-Health enemy.
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5.
        PlayFromHand(g, p, InHand(p, "WW_044"));
        var mechanic = p.BoardZone.Single(m => m.Card.Id == "WW_044");
        Check(mechanic.AttackDamage == 2 && mechanic.Health == 1, "WW_044 enters as a 2/1");
        Core2026Proof.Kill(g, mechanic);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_044t", "WW_044 Deathrattle gives a Barrel of Sludge to hand");
        var barrel = InHand(p, "WW_044t");
        Check(barrel.Cost == 3, "Barrel of Sludge is the printed 3-Cost token");
        PlayFromHand(g, p, barrel);
        Check(!p.Opponent.BoardZone.Contains(wisp) && p.Opponent.BoardZone.Contains(yeti) && yeti.Damage == 0,
            "playing the Barrel deals $4 to the lowest-Health enemy (the 1/1 Wisp dies; the 4/5 Yeti is untouched)");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0 && p.HandZone.Count == 0 && p.GraveyardZone.Any(c => c.Card.Id == "WW_044t"),
            "the played Barrel goes to the graveyard and leaves both heroes unharmed");
    }

    private static void DisposalAssistantBarrels()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_041" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_041"));
        Check(p.DeckZone.Count == 21 && p.DeckZone.First().Card.Id == "WW_044t", "WW_041 Battlecry puts a Barrel on the bottom of the deck (DeckZone index 0)");
        var assistant = p.BoardZone.Single(m => m.Card.Id == "WW_041");
        Check(assistant.AttackDamage == 3 && assistant.Health == 2, "WW_041 enters as a 3/2");
        Core2026Proof.Kill(g, assistant);
        var bottom = p.DeckZone.Take(2).ToArray();
        Check(p.DeckZone.Count == 22 && bottom.All(c => c.Card.Id == "WW_044t"), "WW_041 Deathrattle puts a second Barrel on the bottom of the deck");
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 0 && p.Opponent.Hero.Damage == 0, "the Barrels stay in the deck; nothing is drawn or damaged yet");
    }

    private static void WasteRemover()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_041", "WW_042" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_041")); // puts a Barrel on the bottom.
        PlayFromHand(g, p, InHand(p, "WW_042"));
        var remover = p.BoardZone.Single(m => m.Card.Id == "WW_042");
        Check(remover.AttackDamage == 7 && remover.Health == 7, "WW_042 enters as a 7/7");
        Check(p.Opponent.Hero.Damage == 0 && p.DeckZone.Count == 21, "nothing happens before the end of the turn");
        EndTurn(g, p);
        Check(p.DeckZone.Count == 18, "WW_042 destroys the bottom 3 cards of the deck (21 -> 18)");
        Check(p.GraveyardZone.Count(c => c.Card.Id == "WW_044t") == 1 && p.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 2,
            "the destroyed bottom cards go to the graveyard (one Barrel and two Yetis)");
        Check(p.Opponent.Hero.Damage == 4, "the destroyed Barrel's off-board Deathrattle deals $4 to the lowest-Health enemy (the enemy hero)");
        Check(p.Opponent.BoardZone.Count == 0 && p.BoardZone.Count == 2 && p.BoardZone.Contains(remover),
            "the opponent has no minions and the Waste Remover stays on the board alongside the Disposal Assistant");
    }

    private static void SludgeOnWheels()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_043" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_043"));
        var sludge = p.BoardZone.Single(m => m.Card.Id == "WW_043");
        Check(sludge.AttackDamage == 2 && sludge.Health == 5 && sludge[GameTag.RUSH] == 1, "WW_043 enters as a 2/5 with Rush");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == 20, "nothing is generated before the Sludge takes damage");
        Core2026Proof.Play(g, p, "DEEP_011", sludge); // 1-mana deal 2 to a minion.
        Check(sludge.Damage == 2 && sludge.Health == 3 && sludge.Zone == p.BoardZone, "DEEP_011 deals 2 damage to the Sludge on Wheels; it survives");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_044t", "taking damage gives the controller a Barrel of Sludge in hand");
        Check(p.DeckZone.Count == 21 && p.DeckZone.First().Card.Id == "WW_044t", "taking damage also adds a Barrel of Sludge to the bottom of the deck");
    }

    private static void BarrelDiscard()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_436" });
        var p = g.Player1;
        var barrel = ToHand(p, "WW_044t");
        Check(p.HandZone.Count == 2 && barrel.Cost == 3, "fixture: opening-hand Trolley Problem plus a 3-Cost Barrel in hand");
        PlayFromHand(g, p, InHand(p, "WW_436"));
        Check(p.GraveyardZone.Any(c => c.Card.Id == "WW_044t") && p.HandZone.Count == 0,
            "Trolley Problem discards the lowest-Cost spell (the Barrel) and leaves the hand empty");
        Check(p.Opponent.Hero.Damage == 4, "the discarded Barrel's off-board Deathrattle deals $4 to the lowest-Health enemy (the enemy hero)");
        Check(p.BoardZone.Count(m => m.Card.Id == "WW_437t") == 2, "Trolley Problem still summons its two Tram Cars");
    }

    // ------------------------------------------------------------------ round 7: Bottles, hats, copies, highlander tails

    private static void InvasiveShadeleaf()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 (5 Health).
        Core2026Proof.Play(g, p, "WW_393", victim);
        Check(!p.Opponent.BoardZone.Contains(victim), "WW_393 deals $10 damage to the enemy minion, killing the 4/5 Yeti");
        var bottle = p.HandZone.SingleOrDefault(c => c.Card.Id == "WW_393t");
        Check(bottle != null && bottle.Cost == 1 && bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5,
            "the 5 excess damage is saved in a 1-Cost Bottled Shadeleaf");
        Check(p.HandZone.Count == 2, "the Bottle joins the fixture card in hand");
        var second = Core2026Proof.Summon(p.Opponent, "CS2_182"); // fresh 4/5.
        PlayFromHand(g, p, bottle, second);
        Check(!p.Opponent.BoardZone.Contains(second), "playing the Bottle deals the stored 5 damage to an enemy minion, killing a fresh 4/5 Yeti");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120", "the Bottle leaves the hand when played");

        // No excess: a 16-Health minion survives 10 damage, so no Bottle is created.
        var g2 = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var big = Core2026Proof.Summon(q.Opponent, "WW_382"); // 4/16.
        Core2026Proof.Play(g2, q, "WW_393", big);
        Check(big.Damage == 10 && big.Health == 6 && big.Zone == q.Opponent.BoardZone, "WW_393 deals 10 damage to a 16-Health minion, which survives at 6");
        Check(q.HandZone.Count == 1 && q.HandZone.All(c => c.Card.Id != "WW_393t"), "no Bottle is created when the damage does not exceed the target's Health");
    }

    private static void HolySpringwater()
    {
        // Damaged hero: heal the 3 missing Health, bank the other 5 in a Bottle.
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        p.Hero.Damage = 3;
        Core2026Proof.Play(g, p, "WW_395", p.Hero);
        Check(p.Hero.Damage == 0 && p.Hero.Health == 30, "WW_395 restores 8 Health to the damaged hero (only the 3 missing Health is healed)");
        var bottle = p.HandZone.SingleOrDefault(c => c.Card.Id == "WW_395t");
        Check(bottle != null && bottle.Cost == 1 && bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] == 5,
            "the 5 excess Healing is saved in a 1-Cost Bottled Springwater");
        Check(p.HandZone.Count == 2, "the Bottle joins the fixture card in hand");
        p.Hero.Damage = 8;
        PlayFromHand(g, p, bottle, p.Hero);
        Check(p.Hero.Damage == 3 && p.Hero.Health == 27, "playing the Bottle restores the stored 5 Health (8 damage -> 3)");
        Check(p.HandZone.Count == 1, "the Bottle leaves the hand when played");

        // Damaged minion: 2 missing Health healed, 6 excess banked.
        var g2 = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var yeti = Core2026Proof.Summon(q, "CS2_182");
        yeti.Damage = 2;
        Core2026Proof.Play(g2, q, "WW_395", yeti);
        Check(yeti.Damage == 0 && yeti.Health == 5, "WW_395 heals the damaged friendly minion to full");
        Check(q.HandZone.Any(c => c.Card.Id == "WW_395t" && c[GameTag.TAG_SCRIPT_DATA_NUM_1] == 6),
            "the 6 excess Healing on the minion is saved in the Bottle");
    }

    private static void TenGallonHat()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_811" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_811"));
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == 19, "WW_811 draws one minion from the deck");
        var drawn = (Minion)p.HandZone.Single(c => c.Card.Id == "CS2_182");
        Check(drawn.AttackDamage == 5 && drawn.Health == 6, "the drawn 4/5 Yeti gets +1/+1 (5/6)");
        Check(drawn.AppliedEnchantments?.Any(e => e.Card.Id == "WW_811e") == true, "the printed WW_811e Ten Gallon Hat enchantment is attached");
        PlayFromHand(g, p, drawn);
        var yeti = p.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "the buffed Yeti enters as a 5/6");
        Core2026Proof.Kill(g, yeti);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_811", "the granted Deathrattle gets a Ten Gallon Hat back to hand");

        // Deck with no minion: nothing is drawn and no buff is handed out.
        var g2 = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_811" }, p1Deck: Enumerable.Repeat("DEEP_011", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_811"));
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 20, "WW_811 draws nothing when the deck has no minion");
    }

    private static void PossePossession()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        AddHeld(p.Opponent, "CS2_182");
        AddHeld(p.Opponent, "CS2_120");
        AddHeld(p.Opponent, "DEEP_011");
        Core2026Proof.Play(g, p, "WW_600");
        Check(p.BoardZone.Count == 1, "WW_600 summons one copy of a random minion from the opponent's hand");
        var summoned = p.BoardZone.Single();
        Check(summoned.Controller == p && summoned.AttackDamage == 4 && summoned.Health == 4, "the summoned copy is a friendly 4/4");
        Check(summoned.Card.Id == "CS2_182" || summoned.Card.Id == "CS2_120", "the copy is one of the opponent's hand minions (not the spell)");
        Check(summoned.AppliedEnchantments?.Any(e => e.Card.Id == "WW_600e") == true, "the printed WW_600e 4/4 enchantment is attached");
        Check(p.Opponent.HandZone.Count == 3 && p.Opponent.BoardZone.Count == 0, "the opponent's hand is untouched and no minion is removed or summoned for them");

        // Opponent holds only a spell: nothing is summoned.
        var g2 = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        AddHeld(q.Opponent, "DEEP_011");
        Core2026Proof.Play(g2, q, "WW_600");
        Check(q.BoardZone.Count == 0, "WW_600 summons nothing when the opponent holds no minion");
    }

    private static void FyeTheSettingSun()
    {
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_825", "WW_344", "DEEP_006", "CS2_120" });
        var p = g.Player1;
        var fye = InHand(p, "WW_825");
        Check(fye.Cost == 9, "WW_825 costs its full 9 Mana before any Dragon was summoned");
        PlayFromHand(g, p, InHand(p, "WW_344")); // Dragon.
        Check(fye.Cost == 8, "summoning one Dragon (WW_344) discounts WW_825 by (1) (9 -> 8)");
        PlayFromHand(g, p, InHand(p, "DEEP_006")); // second Dragon.
        Check(fye.Cost == 7, "summoning a second Dragon discounts WW_825 again (8 -> 7)");
        PlayFromHand(g, p, InHand(p, "CS2_120")); // non-Dragon.
        Check(fye.Cost == 7, "summoning a non-Dragon does not discount WW_825");
        PlayFromHand(g, p, fye);
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_825");
        Check(body.AttackDamage == 4 && body.Health == 12 && body[GameTag.RUSH] == 1 && body[GameTag.LIFESTEAL] == 1 &&
            body[GameTag.TAUNT] == 1 && body.IsRace(Race.DRAGON),
            "WW_825 is played at its reduced cost as a 4/12 Dragon with Rush, Lifesteal and Taunt");
    }

    private static void ReskaThePitBoss()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_373" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        var reska = InHand(p, "WW_373");
        Check(reska.Cost == 20, "WW_373 costs its full 20 Mana before any minion died");
        var friendly = Core2026Proof.Summon(p, "CS2_120");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_120");
        Core2026Proof.Kill(g, friendly);
        Check(reska.Cost == 19, "the first minion death discounts WW_373 by (1) (20 -> 19)");
        Core2026Proof.Kill(g, enemy);
        Check(reska.Cost == 18, "the second minion death discounts WW_373 again (19 -> 18)");
        var survivor = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 stays controlled by the opponent.
        PlayFromHand(g, p, reska, mana: 20);
        Check(p.UsedMana == 18, "WW_373 is played for its reduced Cost of 18");
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_373");
        Check(body.AttackDamage == 6 && body.Health == 3 && body[GameTag.RUSH] == 1, "WW_373 enters as a 6/3 with Rush");
        Core2026Proof.Kill(g, body);
        Check(p.BoardZone.Contains(survivor) && survivor.Controller == p && !p.Opponent.BoardZone.Contains(survivor),
            "WW_373 Deathrattle takes control of the enemy minion and moves it to the caster's board");
        Check(p.Opponent.BoardZone.Count == 0 && p.BoardZone.Count == 1 && p.BoardZone.Single() == survivor,
            "the opponent loses the minion and the caster gains it; nothing else remains on either board");
    }

    private static void KingpinPud()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_421", "WW_418", "WW_420", "CS2_120" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_418"));
        PlayFromHand(g, p, InHand(p, "WW_420"));
        var outlaw = p.BoardZone.Single(m => m.Card.Id == "WW_418");
        var ace = p.BoardZone.Single(m => m.Card.Id == "WW_420");
        Core2026Proof.Kill(g, outlaw);
        Core2026Proof.Kill(g, ace);
        Check(p.BoardZone.Count == 0, "fixture: both friendly Ogre-Gang minions died this game");
        PlayFromHand(g, p, InHand(p, "WW_421"));
        var pud = p.BoardZone.Single(m => m.Card.Id == "WW_421");
        Check(pud.AttackDamage == 6 && pud.Health == 7, "WW_421 enters as a 6/7");
        var ogres = p.BoardZone.Where(m => m.Card.Id != "WW_421").ToArray();
        Check(ogres.Length == 2 && ogres.Any(m => m.Card.Id == "WW_418") && ogres.Any(m => m.Card.Id == "WW_420"),
            "WW_421 resurrects both friendly Ogre-Gang minions that died this game");
        Check(ogres.All(m => m.Controller == p && m[GameTag.WINDFURY] == 1), "the resurrected Ogre-Gang minions are given Windfury");
        Check(ogres.Single(m => m.Card.Id == "WW_418").AttackDamage == 4 && ogres.Single(m => m.Card.Id == "WW_418").Health == 4 &&
            ogres.Single(m => m.Card.Id == "WW_420").AttackDamage == 5 && ogres.Single(m => m.Card.Id == "WW_420").Health == 4,
            "the resurrected bodies return with their printed stats (4/4 Outlaw and 5/4 Ace)");
        Check(pud[GameTag.WINDFURY] == 0, "Kingpin Pud itself is not an Ogre-Gang minion and does not gain Windfury");

        // No dead Ogre-Gang: nothing is resurrected.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_421" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_421"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_421", "WW_421 with no dead Ogre-Gang resurrects nothing");
    }

    private static void BartendOBot()
    {
        var deck = new[] { "WW_406" }.Concat(Enumerable.Repeat("CS2_182", 19)).ToArray(); // WW_406 Midnight Wolf is an Outcast card.
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_408", "CS2_120", "CS2_182" }, p1Deck: deck);
        var p = g.Player1;
        Check(p.HandZone[0].Card.Id == "WW_408", "fixture: WW_408 is the leftmost card before playing");
        PlayFromHand(g, p, InHand(p, "WW_408"));
        var bot = p.BoardZone.Single(m => m.Card.Id == "WW_408");
        Check(bot.AttackDamage == 3 && bot.Health == 1 && bot.IsRace(Race.MECHANICAL), "WW_408 enters as a 3/1 Mech");
        Check(p.HandZone.Count == 3 && p.HandZone[0].Card.Id == "WW_406",
            "WW_408 draws the Outcast card (WW_406) and slides it to the leftmost position of the hand");
        Check(p.HandZone[1].Card.Id == "CS2_120" && p.HandZone[2].Card.Id == "CS2_182",
            "the other hand cards keep their relative order after the Outcast card slides to the left");
        Check(p.DeckZone.Count == 19, "exactly one card was drawn from the deck");

        // No Outcast card in the deck: no draw and the hand order is unchanged.
        var g2 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_408", "CS2_120", "CS2_182" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_408"));
        Check(q.HandZone.Count == 2 && q.HandZone[0].Card.Id == "CS2_120" && q.HandZone[1].Card.Id == "CS2_182" && q.DeckZone.Count == 20,
            "WW_408 draws nothing when the deck has no Outcast card and leaves the hand order unchanged");
    }

    private static void BenevolentBanker()
    {
        var deck = new[] { "WW_365", "DEEP_011" }.Concat(Enumerable.Repeat("CS2_182", 18)).ToArray();
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_384" }, p1Deck: deck);
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_384"));
        var banker = p.BoardZone.Single(m => m.Card.Id == "WW_384");
        Check(banker.AttackDamage == 2 && banker.Health == 4, "WW_384 enters as a 2/4");
        Check(p.Choice != null && p.Choice.Choices.Count == 2, "WW_384 opens a Discover offering both spells in the caster's deck");
        var offered = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).OrderBy(i => i, StringComparer.Ordinal).ToArray();
        Check(offered.SequenceEqual(new[] { "DEEP_011", "WW_365" }), "the offers are the deck's spell definitions (DEEP_011 and WW_365)");
        int pickId = p.Choice.Choices[0];
        string pickCardId = g.IdEntityDic[pickId].Card.Id;
        AnswerDecision(g, pickId);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == pickCardId, "the chosen spell is copied into the caster's hand");
        Check(p.DeckZone.Count == 20 && p.DeckZone.Any(c => c.Card.Id == "WW_365") && p.DeckZone.Any(c => c.Card.Id == "DEEP_011"),
            "the original spells stay in the deck (a copy was taken)");

        // Quickdraw: the offers come from the enemy deck instead.
        var enemyDeck = new[] { "WW_365", "DEEP_011" }.Concat(Enumerable.Repeat("CS2_182", 18)).ToArray();
        var g2 = NewGame(CardClass.PRIEST, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray(), p2Deck: enemyDeck);
        var q = g2.Player1;
        var drawn = ToHand(q, "WW_384"); // enters hand this turn: Quickdraw active.
        PlayFromHand(g2, q, drawn);
        Check(q.Choice != null && q.Choice.Choices.Count == 2, "Quickdraw WW_384 opens a Discover over the enemy deck's spells instead");
        var enemyOffers = q.Choice.Choices.Select(id => g2.IdEntityDic[id].Card.Id).OrderBy(i => i, StringComparer.Ordinal).ToArray();
        Check(enemyOffers.SequenceEqual(new[] { "DEEP_011", "WW_365" }), "the Quickdraw offers are the spells in the opponent's deck");
        int enemyPick = q.Choice.Choices[1];
        string enemyPickId = g2.IdEntityDic[enemyPick].Card.Id;
        AnswerDecision(g2, enemyPick);
        Check(q.HandZone.Count == 2 && q.HandZone.Any(c => c.Card.Id == enemyPickId), "the chosen enemy-deck spell is copied into the caster's hand");
        Check(q.Opponent.DeckZone.Count == 20 && q.Opponent.DeckZone.Any(c => c.Card.Id == "WW_365") && q.Opponent.DeckZone.Any(c => c.Card.Id == "DEEP_011"),
            "the opponent's deck keeps its original spells");
    }

    private static void CactusConstruct()
    {
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WW_818");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "WW_818 opens a three-option Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.Cost == 2 && o.Card.Implemented), "every offer is an implemented 2-Cost minion");
        int pickId = p.Choice.Choices[0];
        string pickCardId = g.IdEntityDic[pickId].Card.Id;
        AnswerDecision(g, pickId);
        Check(p.BoardZone.Count == 1, "WW_818 summons one copy of the chosen minion");
        var construct = p.BoardZone.Single();
        Check(construct.Controller == p && construct.Card.Id == pickCardId, "the summoned minion is the chosen 2-Cost minion");
        Check(construct.AttackDamage == 1 && construct.Health == 2, "the summoned copy's stats are set to 1/2");
        Check(construct.AppliedEnchantments?.Any(e => e.Card.Id == "WW_818e") == true, "the printed WW_818e Wittle 1/2 enchantment is attached");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120" && p.DeckZone.Count == 20,
            "the chosen minion is not added to hand and no card was drawn from the deck");
    }

    private static void ChaosCreation()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5.
        Core2026Proof.Play(g, p, "DEEP_031", victim);
        Check(!p.Opponent.BoardZone.Contains(victim), "DEEP_031 deals $6 damage, killing the 4/5 Yeti");
        var summoned = p.BoardZone.ToArray();
        Check(summoned.Length == 1 && summoned[0].Controller == p && summoned[0].Card.Type == CardType.MINION && summoned[0].Card.Cost == 6,
            "DEEP_031 summons one random 6-Cost minion for the caster");
        Check(p.DeckZone.Count == 14, "DEEP_031 destroys the bottom 6 cards of the caster's deck (20 -> 14)");
        Check(p.GraveyardZone.Count(c => c.Card.Id == "CS2_182") == 6, "the six destroyed bottom cards (Yetis) are in the caster's graveyard");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120", "only the fixture card remains in hand");
    }

    private static void MawAndPaw()
    {
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_357" }, enableCorpses: true);
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_357"));
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_357");
        Check(body.AttackDamage == 2 && body.Health == 8 && body.IsRace(Race.UNDEAD), "WW_357 enters as a 2/8 Undead");
        Check(CorpseRules.Available(p) == 0, "no Corpses before the end of the turn");
        EndTurn(g, p);
        Check(CorpseRules.Available(p) == 5, "WW_357 gains 5 Corpses at the end of the controller's turn");
        EndTurn(g, p.Opponent);
        Check(CorpseRules.Available(p) == 0, "at the start of the next turn WW_357 spends the 5 Corpses");
        Check(p.Hero.Health == 35 && p.Hero.Damage == 0, "the hero gains +5 Health from the spent Corpses (30 -> 35)");
        EndTurn(g, p);
        Check(CorpseRules.Available(p) == 5, "the next end of turn gains another 5 Corpses");
        EndTurn(g, p.Opponent);
        Check(CorpseRules.Available(p) == 0 && p.Hero.Health == 40, "the next start of turn spends them for another +5 Health (35 -> 40)");

        // Not enough Corpses at the start of the turn: nothing is spent and the hero gains no Health.
        var g2 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_357" }, enableCorpses: true);
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_357"));
        EndTurn(g2, q);
        Check(CorpseRules.Available(q) == 5, "fixture: 5 Corpses gained at end of turn");
        Check(CorpseRules.TrySpend(q, 3), "fixture: spend 3 Corpses before the start trigger");
        EndTurn(g2, q.Opponent);
        Check(CorpseRules.Available(q) == 2 && q.Hero.Health == 30 && q.Hero.Damage == 0,
            "with only 2 Corpses left WW_357 spends nothing and the hero gains no Health");
    }

    // ------------------------------------------------------------------ round 8: Highlander tails, Ogre-Gang, Overheal, Discover

    private static readonly string[] HighlanderDeck =
    {
        "WW_901", "WW_906", "WW_391", "WW_344", "WW_342", "WW_423", "WW_807", "WW_367", "WW_363", "WW_808",
        "WW_382", "WW_434", "WW_360", "WW_433", "WW_814", "WW_820", "WW_822", "WW_332", "WW_440", "WW_366"
    };

    private static void DeepminerBrann()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "DEEP_020", "WW_901", "CS2_120" }, p1Deck: HighlanderDeck);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates && !p.ExtraBattlecry, "fixture: duplicate-free deck with single Battlecries before the Battlecry");
        PlayFromHand(g, p, InHand(p, "DEEP_020"));
        Check(p.ExtraBattlecry, "Deepminer Brann enables double Battlecries for the rest of the game");
        Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_020e") == true, "the printed DEEP_020e Deepmining enchantment is attached to the hero");
        PlayFromHand(g, p, InHand(p, "WW_901")); // holding another 2-Cost card: CS2_120.
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 2, "the next Battlecry (WW_901) triggers twice, giving two Coins instead of one");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "DEEP_020"));
        Check(p.ExtraBattlecry, "the double-Battlecry aura persists after Deepminer Brann leaves the board");
        var second = ToHand(p, "WW_901");
        PlayFromHand(g, p, second);
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 4, "Battlecries still trigger twice after Brann died (two more Coins)");

        // Deck started with duplicates: no effect.
        var g2 = NewGame(CardClass.WARRIOR, p1Hand: new[] { "DEEP_020", "WW_901", "CS2_120" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        Check(!q.StartedWithoutDuplicates, "fixture: a deck of duplicate Yetis");
        PlayFromHand(g2, q, InHand(q, "DEEP_020"));
        Check(!q.ExtraBattlecry && q.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_020e") != true, "Deepminer Brann does nothing when the deck did not start duplicate-free");
        PlayFromHand(g2, q, InHand(q, "WW_901"));
        Check(q.HandZone.Count(c => c.Card.Id == "GAME_005") == 1, "with duplicates the next Battlecry triggers only once (one Coin)");
    }

    private static void OgreGangRider()
    {
        int normal = 0, replaced = 0;
        bool expiryChecked = false;
        for (int seed = 1; seed <= 24; seed++)
        {
            var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_419" }, seed: seed);
            var p = g.Player1;
            var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 target.
            PlayFromHand(g, p, InHand(p, "WW_419"));
            var rider = p.BoardZone.Single(m => m.Card.Id == "WW_419");
            Check(rider.AttackDamage == 3 && rider.Health == 6 && rider[GameTag.RUSH] == 1, "WW_419 enters as a 3/6 with Rush");
            var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
                t.Source?.Id == rider.Id && t.Target?.Id == yeti.Id);
            Check(attack != null && g.Process(attack), "seed " + seed + ": Rider attack accepted");
            if (p.Hero.AttackDamage == 3)
            {
                Check(yeti.Damage == 0 && rider.Health == 6 && rider.Damage == 0,
                    "seed " + seed + ": the hero gained +3 Attack and the Rider did not attack (Yeti untouched, Rider at full Health)");
                Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "WW_419e") == true, "seed " + seed + ": WW_419e It's All Ogre is attached to the hero");
                replaced++;
                if (!expiryChecked)
                {
                    EndTurn(g, p);
                    Check(p.Hero.AttackDamage == 0, "the +3 Attack from WW_419e expires at the end of the turn");
                    expiryChecked = true;
                }
            }
            else
            {
                Check(p.Hero.AttackDamage == 0 && yeti.Damage == 3 && yeti.Health == 2 && rider.Damage == 4 && rider.Health == 2,
                    "seed " + seed + ": the attack proceeded normally (Yeti took 3, Rider took 4 counter-damage, no hero Attack)");
                Check(p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "WW_419e") != true, "seed " + seed + ": no hero Attack enchantment on a normal attack");
                normal++;
            }
        }
        Check(normal > 0 && replaced > 0 && expiryChecked,
            "across 24 seeds both outcomes occur (normal=" + normal + ", replaced=" + replaced + ")");
    }

    private static void DoctorHollidae()
    {
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_010" }, p1Deck: HighlanderDeck);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates, "fixture: highlander deck");
        PlayFromHand(g, p, InHand(p, "WW_010"));
        var holli = p.BoardZone.Single(m => m.Card.Id == "WW_010");
        Check(holli.AttackDamage == 4 && holli.Health == 5, "WW_010 enters as a 4/5");
        var staff = p.Hero.Weapon;
        Check(staff != null && staff.Card.Id == "WW_010t" && staff.AttackDamage == 2 && staff.Durability == 9, "WW_010 equips the 2/9 Staff of the Nine Frogs");
        Check(p.BoardZone.Count == 1, "no Frog before the hero attacks");
        var attack1 = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == p.Opponent.Hero.Id);
        Check(attack1 != null && g.Process(attack1), "first hero attack with the Staff accepted");
        var frogs1 = p.BoardZone.Where(m => m.Card.Id == "WW_010hexfrog").ToArray();
        Check(frogs1.Length == 1 && frogs1[0].AttackDamage == 1 && frogs1[0].Health == 1 && frogs1[0][GameTag.TAUNT] == 1, "the first attack summons a 1/1 Frog with Taunt");
        Check(p.Opponent.Hero.Damage == 2 && staff.Durability == 8, "the hero dealt 2 damage and the Staff lost 1 Durability");
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        var attack2 = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == p.Opponent.Hero.Id);
        Check(attack2 != null && g.Process(attack2), "second hero attack next turn accepted");
        var frogs2 = p.BoardZone.Where(m => m.Card.Id == "WW_010hexfrog").OrderBy(m => m.AttackDamage).ToArray();
        Check(frogs2.Length == 2 && frogs2[0].AttackDamage == 1 && frogs2[0].Health == 1 && frogs2[1].AttackDamage == 2 && frogs2[1].Health == 2,
            "the second attack summons a bigger 2/2 Frog (the first stays 1/1)");
        Check(frogs2.All(m => m[GameTag.TAUNT] == 1 && m.Controller == p), "both Frogs have Taunt and are controlled by the caster");
        Check(p.Opponent.Hero.Damage == 4 && staff.Durability == 7, "the second attack dealt 2 more damage and the Staff is at 7 Durability");

        // Deck started with duplicates: no weapon.
        var g2 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_010" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_010"));
        Check(q.Hero.Weapon == null && q.BoardZone.Single(m => m.Card.Id == "WW_010").AttackDamage == 4,
            "WW_010 does not equip the Staff when the deck did not start duplicate-free");
    }

    private static void TrapdoorSpider()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_300" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_300"));
        var spider = p.BoardZone.Single(m => m.Card.Id == "WW_300");
        Check(spider.AttackDamage == 1 && spider.Health == 2 && spider[GameTag.STEALTH] == 1 && spider[GameTag.POISONOUS] == 1 && spider.IsRace(Race.BEAST),
            "WW_300 enters as a 1/2 Stealth Poisonous Beast");
        EndTurn(g, p);
        var p2 = p.Opponent;
        var totem = AddHeld(p2, "DEEP_008"); // 0/2 Needlerock Totem.
        PlayFromHand(g, p2, totem);
        Check(!p2.BoardZone.Contains(totem) && p2.BoardZone.Count == 0,
            "when the opponent plays a minion, Trapdoor Spider attacks it; the 1-damage Poisonous hit destroys the 0/2 Needlerock Totem");
        Check(p.BoardZone.Contains(spider) && spider.Zone == p.BoardZone && spider.Damage == 0,
            "the Spider survives the forced attack against the 0-Attack Totem");

        // A second opponent minion on a later turn is attacked again.
        EndTurn(g, p2); // back to the Spider's controller.
        EndTurn(g, p);
        var wisp = AddHeld(p2, "CS2_231"); // 1/1 Wisp.
        PlayFromHand(g, p2, wisp);
        Check(!p2.BoardZone.Contains(wisp), "a later opponent minion (1/1 Wisp) is attacked and destroyed by the Spider too");
        Check(p.BoardZone.Contains(spider) && spider.Damage == 1 && spider.Health == 1, "the Spider survives the 1 damage from the Wisp at 1 Health");
    }

    private static void InjuredHauler()
    {
        var g = NewGame(CardClass.PRIEST, p1Hand: new[] { "WW_381", "WW_395" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1
        PlayFromHand(g, p, InHand(p, "WW_381"));
        var hauler = p.BoardZone.Single(m => m.Card.Id == "WW_381");
        Check(hauler.AttackDamage == 3 && hauler.Damage == 4 && hauler.Health == 3, "WW_381 Battlecry deals 4 damage to itself (3/7 becomes a damaged 3/3)");
        Check(croc.Damage == 0 && wisp.Damage == 0, "no Overheal yet: enemy minions are untouched");
        PlayFromHand(g, p, InHand(p, "WW_395"), hauler); // Holy Springwater: heals 8, only 4 missing → Overheal.
        Check(hauler.Damage == 0 && hauler.Health == 7, "Holy Springwater heals the Injured Hauler to full");
        Check(croc.Damage == 2 && croc.Health == 1 && croc.Zone == p.Opponent.BoardZone, "the Overheal trigger deals 2 damage to all enemy minions (the 2/3 survives at 1)");
        Check(!p.Opponent.BoardZone.Contains(wisp), "the 1/1 enemy minion dies to the Overheal damage");
        Check(p.BoardZone.Count == 1 && hauler.Zone == p.BoardZone && hauler.Damage == 0, "the Hauler itself is not damaged by its Overheal effect");
        Check(p.HandZone.Any(c => c.Card.Id == "WW_395t"), "the excess Healing from Holy Springwater is still banked in its Bottle");
    }

    private static void FarmHand()
    {
        // Opening-hand copy: no Quickdraw, the chosen Undead keeps its printed Cost.
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "WW_358" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_358"));
        var undead = p.BoardZone.Single(m => m.Card.Id == "WW_358");
        Check(undead.AttackDamage == 4 && undead.Health == 3 && undead.IsRace(Race.UNDEAD), "WW_358 enters as a 4/3 Undead");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "WW_358 opens a three-option Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.UNDEAD) && o.Card.Implemented), "every offer is an implemented Undead minion");
        int pickId = p.Choice.Choices[0];
        string pickCardId = g.IdEntityDic[pickId].Card.Id;
        AnswerDecision(g, pickId);
        Check(p.HandZone.Count == 1, "the chosen Undead enters the caster's hand");
        var chosen = p.HandZone.Single();
        Check(chosen.Card.Id == pickCardId && chosen.Cost == chosen.Card.Cost, "opening-hand WW_358 does not discount the chosen Undead");
        Check(chosen.AppliedEnchantments?.Any(e => e.Card.Id == "WW_358e") != true, "no WW_358e Handy enchantment without Quickdraw");

        // Quickdraw: drawn this turn → the chosen Undead costs (2) less.
        var g2 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        var drawn = ToHand(q, "WW_358");
        PlayFromHand(g2, q, drawn);
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "Quickdraw WW_358 opens the Undead Discover");
        int qPick = q.Choice.Choices[1];
        AnswerDecision(g2, qPick);
        var quickChosen = q.HandZone.OfType<Minion>().SingleOrDefault(c => c.Card.Id != "CS2_120");
        Check(quickChosen != null && quickChosen.AppliedEnchantments?.Any(e => e.Card.Id == "WW_358e") == true, "the Quickdraw-chosen Undead carries the WW_358e Handy enchantment");
        Check(quickChosen.Cost == Math.Max(0, quickChosen.Card.Cost - 2), "Quickdraw reduces the chosen Undead's Cost by (2)");
        Check(q.HandZone.Count == 2, "the Quickdraw-chosen Undead joins the fixture card in hand (the played Farm Hand is on the board)");
    }

    private static void ElementalCompanion()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DEEP_002");
        Check(p.BoardZone.Count == 1, "DEEP_002 summons one Elemental Companion");
        var companion = p.BoardZone.Single();
        Check(companion.Controller == p && companion.Card.Cost == 3 && companion.Card.IsRace(Race.ELEMENTAL), "the companion is a 3-Cost friendly Elemental");
        Check(companion.Card.Id == "DEEP_002t" || companion.Card.Id == "DEEP_002t2" || companion.Card.Id == "DEEP_002t3", "the companion is one of Hiffar, Luekk or Me'sho");

        // Hiffar: spells cost (1) less.
        var gH = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_365", "CS2_120" });
        var pH = gH.Player1;
        var hiffar = Core2026Proof.Summon(pH, "DEEP_002t");
        Check(hiffar.AttackDamage == 4 && hiffar.Health == 2 && hiffar.IsRace(Race.ELEMENTAL), "Hiffar is a 4/2 Elemental");
        Check(InHand(pH, "WW_365").Cost == 1 && InHand(pH, "CS2_120").Cost == 2, "Hiffar discounts spells in hand by (1) (2-Cost WW_365 -> 1) and not minions");

        // Luekk: Spell Damage +2.
        var gL = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var pL = gL.Player1;
        var luekk = Core2026Proof.Summon(pL, "DEEP_002t2");
        Check(luekk.AttackDamage == 2 && luekk.Health == 4 && luekk.IsRace(Race.ELEMENTAL), "Luekk is a 2/4 Elemental");
        Check(pL.CurrentSpellPower == 2, "Luekk provides Spell Damage +2");
        var victim = Core2026Proof.Summon(pL.Opponent, "CS2_182"); // 4/5.
        Core2026Proof.Play(gL, pL, "DEEP_011", victim); // "$2 damage" → 4 with Spell Damage +2.
        Check(victim.Damage == 4 && victim.Health == 1, "a $2 damage spell deals 4 damage with Luekk's Spell Damage +2");

        // Me'sho: Elusive.
        var gM = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120" });
        var pM = gM.Player1;
        var mesho = Core2026Proof.Summon(pM, "DEEP_002t3");
        Check(mesho.AttackDamage == 4 && mesho.Health == 4 && BonusEffects.Active(mesho, BonusEffects.Elusive), "Me'sho is a 4/4 Elusive Elemental");
    }

    private static void FoolsGold()
    {
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DEEP_022");
        var generated = p.HandZone.Where(c => c.Card.Id != "CS2_120").ToArray();
        Check(generated.Length == 2 && p.HandZone.Count == 3, "DEEP_022 adds two cards to the hand");
        Check(generated.Any(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.PIRATE)) &&
            generated.Any(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.ELEMENTAL)),
            "one generated card is a Pirate and the other is an Elemental");
        Check(generated.All(c => c[GameTag.PREMIUM] == 1 && c.Card.Class != CardClass.ROGUE && c.Card.Class != CardClass.NEUTRAL && c.Card.Class != CardClass.INVALID),
            "both cards are Golden (PREMIUM=1) class minions from other classes");
        Check(generated.All(c => c.Controller == p && c.Zone == p.HandZone), "the Golden cards are in the caster's hand");
    }

    private static void HighNoonDuelist()
    {
        // Caster draws the cheaper card: it is destroyed; the opponent keeps the pricier one.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_399" },
            p1Deck: Enumerable.Repeat("CS2_120", 20).ToArray(), p2Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_399"));
        Check(p.BoardZone.Single(m => m.Card.Id == "WW_399").AttackDamage == 4 && p.BoardZone.Single(m => m.Card.Id == "WW_399").Health == 3,
            "WW_399 enters as a 4/3");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "WW_399"));
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == 19, "both players drew; the caster's 2-Cost card was destroyed because the opponent drew a 4-Cost card");
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone.Single().Card.Id == "CS2_182" && p.Opponent.DeckZone.Count == 19,
            "the opponent keeps the higher-Cost drawn card in hand");

        // Opponent draws the cheaper card: it is destroyed.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_399" },
            p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray(), p2Deck: Enumerable.Repeat("CS2_120", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_399"));
        Core2026Proof.Kill(g2, q.BoardZone.Single(m => m.Card.Id == "WW_399"));
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_182", "when the opponent drew the cheaper card, the caster keeps its 4-Cost card");
        Check(q.Opponent.HandZone.Count == 0 && q.Opponent.DeckZone.Count == 19, "the opponent's cheaper drawn card is destroyed");

        // Equal Costs: neither card is destroyed.
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_399" },
            p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray(), p2Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var r = g3.Player1;
        PlayFromHand(g3, r, InHand(r, "WW_399"));
        Core2026Proof.Kill(g3, r.BoardZone.Single(m => m.Card.Id == "WW_399"));
        Check(r.HandZone.Count == 1 && r.Opponent.HandZone.Count == 1 && r.HandZone.Single().Card.Id == "CS2_182" && r.Opponent.HandZone.Single().Card.Id == "CS2_182",
            "when both drawn cards cost the same, neither is destroyed");
    }

    private static void MantleShaper()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "CS2_120", "WW_806", "DEEP_011", "CS2_182" });
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_182", "CS2_182", "CS2_182", "DEEP_004"); // DEEP_004 is the top card.
        var drawn = Generic.Draw(p);
        Check(drawn != null && drawn.Card.Id == "DEEP_004" && drawn.Zone == p.HandZone, "fixture: DEEP_004 drawn from the top of the deck");
        Check(drawn.Cost == 5, "DEEP_004 costs 5 before any spell is cast while holding it");
        PlayFromHand(g, p, InHand(p, "WW_806")); // 1-Cost spell.
        Check(drawn.Cost == 4, "casting one spell while holding DEEP_004 reduces its Cost by (1) (5 -> 4)");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_120");
        PlayFromHand(g, p, InHand(p, "DEEP_011"), victim); // another spell.
        Check(drawn.Cost == 3, "casting a second spell while holding DEEP_004 reduces its Cost again (4 -> 3)");
        PlayFromHand(g, p, InHand(p, "CS2_182")); // minion, not a spell.
        Check(drawn.Cost == 3, "playing a minion does not reduce DEEP_004's Cost");
        PlayFromHand(g, p, drawn);
        var body = p.BoardZone.Single(m => m.Card.Id == "DEEP_004");
        Check(body.AttackDamage == 5 && body.Health == 5 && body.IsRace(Race.ELEMENTAL), "DEEP_004 is played at its reduced cost as a 5/5 Elemental");

        // A spell cast before DEEP_004 entered the hand does not count.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_806" });
        var q = g2.Player1;
        SetDeck(q, "CS2_182", "CS2_182", "DEEP_004");
        PlayFromHand(g2, q, InHand(q, "WW_806"));
        var later = Generic.Draw(q);
        Check(later != null && later.Card.Id == "DEEP_004" && later.Cost == 5, "a spell cast before DEEP_004 entered the hand does not discount it (Cost 5)");
        PlayFromHand(g2, q, later);
        Check(q.BoardZone.Single(m => m.Card.Id == "DEEP_004").AttackDamage == 5, "DEEP_004 still enters as a 5/5 when played without a discount");
    }

    private static void ParchedDesperado()
    {
        // Opening-hand copy: a spell cast while holding it satisfies the Battlecry.
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_407", "WW_806" });
        var p = g.Player1;
        Check(p.Hero.AttackDamage == 0, "fixture: hero has no Attack");
        PlayFromHand(g, p, InHand(p, "WW_806")); // spell cast while holding opening-hand WW_407.
        PlayFromHand(g, p, InHand(p, "WW_407"));
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_407");
        Check(body.AttackDamage == 3 && body.Health == 2 && body.IsRace(Race.NAGA), "WW_407 enters as a 3/2 Naga");
        Check(p.Hero.AttackDamage == 3 && p.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "WW_407e") == true,
            "WW_407 gives the hero +3 Attack this turn because a spell was cast while holding it");
        EndTurn(g, p);
        Check(p.Hero.AttackDamage == 0, "WW_407e expires at end of turn");

        // No spell cast while holding: no buff.
        var g2 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_407" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_407"));
        Check(q.Hero.AttackDamage == 0 && q.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "WW_407e") != true,
            "WW_407 gives no Attack when no spell was cast while holding it");

        // Spell cast before drawing it does not count.
        var g3 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_806" });
        var r = g3.Player1;
        SetDeck(r, "CS2_182", "CS2_182", "WW_407");
        PlayFromHand(g3, r, InHand(r, "WW_806")); // cast before the draw.
        var drawn = Generic.Draw(r);
        Check(drawn != null && drawn.Card.Id == "WW_407", "fixture: WW_407 drawn after the spell was cast");
        PlayFromHand(g3, r, drawn);
        Check(r.Hero.AttackDamage == 0, "a spell cast before WW_407 entered the hand does not satisfy its condition");
    }

    private static void HolyCowboyNextSpell()
    {
        var g = NewGame(CardClass.PALADIN, p1Hand: new[] { "WW_335", "WW_365", "WW_395", "DEEP_011", "CS2_120" });
        var p = g.Player1;
        Check(InHand(p, "WW_365").Cost == 2 && InHand(p, "WW_395").Cost == 2 && InHand(p, "DEEP_011").Cost == 1 && InHand(p, "CS2_120").Cost == 2,
            "fixture: printed Costs Holy 2/2, Fire spell 1, minion 2");
        PlayFromHand(g, p, InHand(p, "WW_335"));
        var paladin = p.BoardZone.Single(m => m.Card.Id == "WW_335");
        Check(paladin.AttackDamage == 4 && paladin.Health == 3, "WW_335 enters as a 4/3");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_335e") == true, "WW_335 attaches the printed WW_335e aura to the controller");
        Check(InHand(p, "WW_365").Cost == 0 && InHand(p, "WW_395").Cost == 0 && InHand(p, "DEEP_011").Cost == 1 && InHand(p, "CS2_120").Cost == 2,
            "Holy spells in hand get (2) off (WW_365 and WW_395: 2 -> 0); the Fire spell and the minion keep their Costs");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_120");
        PlayFromHand(g, p, InHand(p, "DEEP_011"), victim); // Fire spell: must not consume the Holy discount.
        Check(InHand(p, "WW_365").Cost == 0 && p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_335e") == true,
            "casting a non-Holy spell does not consume the Holy-spell discount");
        PlayFromHand(g, p, InHand(p, "WW_365"), paladin); // Holy spell, paid 0.
        var transformed = p.BoardZone.Single(m => m.Card.Id == "WW_335");
        Check(transformed.AttackDamage == 1 && transformed.Health == 1, "WW_365 resolves on the target and sets its stats to 1/1");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_335e") != true, "playing the Holy spell consumes the WW_335e aura");
        Check(InHand(p, "WW_395").Cost == 2, "after the aura is consumed the other Holy spell returns to its printed Cost (2)");
    }

    private static void LoadTheChamber()
    {
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_409", "WW_407", "WW_347", "DEEP_031", "DEEP_011" });
        var p = g.Player1;
        Check(InHand(p, "WW_407").Cost == 2 && InHand(p, "WW_347").Cost == 3 && InHand(p, "DEEP_031").Cost == 6 && InHand(p, "DEEP_011").Cost == 1,
            "fixture: printed Costs Naga 2, weapon 3, Fel spell 6, Fire spell 1");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3.
        PlayFromHand(g, p, InHand(p, "WW_409"), victim);
        Check(victim.Damage == 2 && victim.Health == 1 && victim.Zone == p.Opponent.BoardZone, "WW_409 deals $2 damage to the target minion");
        Check(InHand(p, "WW_407").Cost == 1, "the next Naga costs (1) less (WW_407: 2 -> 1)");
        Check(InHand(p, "WW_347").Cost == 2, "the next weapon costs (1) less (WW_347: 3 -> 2)");
        Check(InHand(p, "DEEP_031").Cost == 5, "the next Fel spell costs (1) less (DEEP_031: 6 -> 5)");
        Check(InHand(p, "DEEP_011").Cost == 1, "non-Fel spells are not discounted (DEEP_011 stays 1)");
        Check(new[] { "WW_409e", "WW_409e2", "WW_409e3" }.All(id => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true),
            "the three Loaded aura enchantments are attached to the controller");
        PlayFromHand(g, p, InHand(p, "WW_407")); // Naga consumed.
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_409e") != true, "playing the Naga consumes the Loaded Naga aura");
        Check(InHand(p, "WW_347").Cost == 2 && InHand(p, "DEEP_031").Cost == 5, "the weapon and Fel discounts remain after the Naga is played");
        PlayFromHand(g, p, InHand(p, "WW_347")); // weapon consumed.
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_409e3") != true, "playing the weapon consumes the Loaded Weapon aura");
        Check(InHand(p, "DEEP_031").Cost == 5, "the Fel spell discount remains after the weapon is played");
        PlayFromHand(g, p, InHand(p, "DEEP_031"), p.Opponent.Hero); // Fel spell consumed and resolves.
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_409e2") != true, "playing the Fel spell consumes the Loaded Fel Spell aura");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "DEEP_011", "only the Fire spell remains in hand");
    }

    private static void SummoningWard()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_000", "CS2_182", "CS2_120" });
        var p = g.Player1;
        Core2026Proof.Summon(p, "CS2_182"); // 4-Cost 4/5.
        Core2026Proof.Summon(p, "CS2_120"); // 2-Cost 2/3.
        PlayFromHand(g, p, InHand(p, "DEEP_000"));
        Check(p.SecretZone.Count == 1 && p.SecretZone.Single().Card.Id == "DEEP_000", "DEEP_000 is played as a Secret in the Secret zone");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1, "the Secret has not triggered yet");
        EndTurn(g, p);
        Check(p.SecretZone.Count == 1 && p.BoardZone.Count(m => m.Card.Id == "CS2_182") == 1, "the Secret waits through the opponent's turn");
        EndTurn(g, p.Opponent);
        Check(p.SecretZone.Count == 0, "the Secret reveals and leaves the Secret zone at the start of the caster's turn");
        var copies = p.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(copies.Length == 2 && copies.All(m => m.Controller == p && m.AttackDamage == 4 && m.Health == 5),
            "Summoning Ward summons a copy of the highest-Cost friendly minion (the 4-Cost 4/5 Yeti)");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_120") == 1 && p.BoardZone.Count == 3, "the lower-Cost minion is not copied");
    }

    // ------------------------------------------------------------------ round 10: Highlander, Discover, triggers, locations

    private static void TheldurinTheLost()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_815" }, p1Deck: HighlanderDeck);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates, "fixture: highlander deck");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3.
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5.
        PlayFromHand(g, p, InHand(p, "WW_815"));
        var theldurin = p.BoardZone.Single(m => m.Card.Id == "WW_815");
        Check(theldurin.AttackDamage == 3 && theldurin.Health == 4, "WW_815 enters as a 3/4");
        Check(theldurin[GameTag.IMMUNE] == 1 && theldurin.AppliedEnchantments?.Any(e => e.Card.Id == "WW_815e") == true,
            "Theldurin gains Immune this turn through the printed WW_815e Theldurin's Rage");
        Check(!p.Opponent.BoardZone.Contains(croc), "the first attack (3 damage) kills the 2/3 enemy Crocolisk");
        Check(yeti.Damage == 3 && yeti.Health == 2 && yeti.Zone == p.Opponent.BoardZone, "the second attack deals 3 to the 4/5 Yeti, which survives at 2 Health");
        Check(p.Opponent.Hero.Damage == 3, "the final attack hits the enemy hero for 3");
        Check(theldurin.Damage == 0 && theldurin.Health == 4 && theldurin.Zone == p.BoardZone, "the Immune attacker takes no damage from the retaliation (no damage, still 4 Health)");

        EndTurn(g, p);
        Check(theldurin[GameTag.IMMUNE] == 0 && theldurin.AppliedEnchantments?.Any(e => e.Card.Id == "WW_815e") != true,
            "the Immune effect and WW_815e expire at end of turn");

        // Not a highlander deck: no Immune and no attacks.
        var g2 = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_815" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        var victim = Core2026Proof.Summon(q.Opponent, "CS2_120");
        PlayFromHand(g2, q, InHand(q, "WW_815"));
        var plain = q.BoardZone.Single(m => m.Card.Id == "WW_815");
        Check(victim.Damage == 0 && q.Opponent.Hero.Damage == 0, "with a duplicate deck Theldurin attacks nothing");
        Check(plain[GameTag.IMMUNE] == 0 && plain.AppliedEnchantments?.Any(e => e.Card.Id == "WW_815e") != true, "with a duplicate deck Theldurin gains no Immune");
    }

    private static void Rheastrasza()
    {
        var g = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_824" }, p1Deck: HighlanderDeck);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates, "fixture: highlander deck");
        PlayFromHand(g, p, InHand(p, "WW_824"));
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_824");
        Check(body.AttackDamage == 8 && body.Health == 8 && body.IsRace(Race.DRAGON), "WW_824 enters as an 8/8 Dragon");
        var nest = p.BoardZone.SingleOrDefault(m => m.Card.Id == "WW_824t");
        Check(nest != null && nest.Controller == p && nest.AttackDamage == 0 && nest.Health == 1, "the Battlecry summons the Purified Dragon Nest (0/1)");
        Check(p.HandZone.Count == 0 && p.Choice == null, "no Discover or card is added immediately");
        EndTurn(g, p);
        Check(p.Choice == null && p.BoardZone.Any(m => m.Card.Id == "WW_824t"), "nothing happens during the opponent's turn");
        EndTurn(g, p.Opponent);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "at the start of the controller's turn the Nest opens a three-option Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.DRAGON) && o.Card.Implemented), "every offer is an implemented Dragon minion");
        int pickId = p.Choice.Choices[0];
        AnswerDecision(g, pickId);
        var discounter = p.HandZone.Where(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "WW_824e") == true).ToArray();
        Check(discounter.Length == 1, "the chosen Dragon enters the caster's hand with the printed WW_824e Happily Hatched enchantment");
        var chosen = discounter[0];
        Check(chosen.Card.IsRace(Race.DRAGON) && chosen.Cost == Math.Max(0, chosen.Card.Cost - 4), "the chosen Dragon costs (4) less than its printed Cost");
        Check(p.HandZone.Count == 2 && p.BoardZone.Any(m => m.Card.Id == "WW_824t"), "the caster also drew the turn card; the Nest stays on the board");
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "the Nest triggers again at the start of the following turn");
        AnswerDecision(g, p.Choice.Choices[0]);
        Check(p.HandZone.Count(c => c.AppliedEnchantments?.Any(e => e.Card.Id == "WW_824e") == true) == 2, "a second discounted Dragon is added to hand on the next turn");

        // Duplicate deck: no Nest.
        var g2 = NewGame(CardClass.DRUID, p1Hand: new[] { "WW_824" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_824"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_824", "with a duplicate deck Rheastrasza does not summon the Dragon Nest");
    }

    private static void CactusCutter()
    {
        // Draw a spell and cast it this turn: +1/+2 and Taunt.
        var g = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_327" });
        var p = g.Player1;
        SetDeck(p, "CS2_182", "CS2_182", "CS2_182", "CS2_182", "WW_365"); // WW_365 is a 2-Cost spell on top.
        PlayFromHand(g, p, InHand(p, "WW_327"));
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_327");
        Check(body.AttackDamage == 2 && body.Health == 2 && body[GameTag.TAUNT] == 0, "WW_327 enters as a plain 2/2");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_365" && p.DeckZone.Count == 4, "the Battlecry draws a spell (WW_365) from the deck");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120");
        PlayFromHand(g, p, InHand(p, "WW_365"), croc); // cast the drawn spell this turn.
        Check(body.AttackDamage == 3 && body.Health == 4 && body[GameTag.TAUNT] == 1, "casting the drawn spell this turn gives Cactus Cutter +1/+2 and Taunt");
        Check(body.AppliedEnchantments?.Any(e => e.Card.Id == "WW_327e2") == true, "the printed WW_327e2 buff enchantment is attached");
        Check(!p.Opponent.BoardZone.Contains(croc), "the cast WW_365 still resolves on its target: Quickdraw sets the Crocolisk to 1/1 and the 1 damage destroys it");

        // Drawn spell held until a later turn: no buff when eventually cast.
        var g2 = NewGame(CardClass.SHAMAN, p1Hand: new[] { "WW_327" });
        var q = g2.Player1;
        SetDeck(q, "CS2_182", "CS2_182", "WW_365");
        PlayFromHand(g2, q, InHand(q, "WW_327"));
        var late = q.BoardZone.Single(m => m.Card.Id == "WW_327");
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "WW_365", "fixture: the drawn spell is held");
        EndTurn(g2, q);
        EndTurn(g2, q.Opponent);
        var other = Core2026Proof.Summon(q.Opponent, "CS2_120");
        PlayFromHand(g2, q, InHand(q, "WW_365"), other); // cast on the next turn.
        Check(late.AttackDamage == 2 && late.Health == 2 && late[GameTag.TAUNT] == 0, "casting the drawn spell on a later turn does not give the buff");
        Check(late.AppliedEnchantments?.Any(e => e.Card.Id == "WW_327e2") != true, "no WW_327e2 is attached when the spell is cast on a later turn");
        Check(other.AttackDamage == 1 && other.Health == 1, "the drawn spell itself still resolves");
    }

    private static void DryscaleDeputy()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_383" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_383"));
        var deputy = p.BoardZone.Single(m => m.Card.Id == "WW_383");
        Check(deputy.AttackDamage == 2 && deputy.Health == 2 && deputy.IsRace(Race.NAGA), "WW_383 enters as a 2/2 Naga");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_383e") == true, "the printed WW_383e enchantment is attached to the controller");
        SetDeck(p, "WW_365", "DEEP_011", "CS2_182"); // top: minion CS2_182; then DEEP_011; then WW_365.
        var first = Generic.Draw(p);
        Check(first != null && first.Card.Id == "CS2_182" && p.HandZone.Count == 1, "drawing a minion gives no copy");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_383e") == true, "drawing a minion does not consume the watcher");
        var second = Generic.Draw(p);
        Check(second != null && second.Card.Id == "DEEP_011", "fixture: the next draw is a spell (DEEP_011)");
        Check(p.HandZone.Count(c => c.Card.Id == "DEEP_011") == 2 && p.HandZone.Count == 3, "drawing a spell gives an extra copy of that spell");
        Check(p.AppliedEnchantments?.Any(e => e.Card.Id == "WW_383e") != true, "the WW_383e watcher is consumed by the first drawn spell");
        var third = Generic.Draw(p);
        Check(third != null && third.Card.Id == "WW_365" && p.HandZone.Count(c => c.Card.Id == "WW_365") == 1 && p.HandZone.Count == 4,
            "a later drawn spell gives no further copy");
    }

    private static void OasisOutlaws()
    {
        // No Naga played while holding it: printed Cost.
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_404" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_404"));
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "WW_404 opens a three-option Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.NAGA) && o.Card.Implemented), "every offer is an implemented Naga minion");
        AnswerDecision(g, p.Choice.Choices[0]);
        var plain = p.HandZone.Single();
        Check(plain.Card.IsRace(Race.NAGA) && plain.Cost == plain.Card.Cost, "without a Naga played while holding it, the chosen Naga keeps its printed Cost");

        // Naga played while holding it: chosen Naga costs (1) less.
        var g2 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "WW_404" });
        var q = g2.Player1;
        var naga = ToHand(q, "WW_407"); // Parched Desperado is a Naga minion.
        PlayFromHand(g2, q, naga);
        Check(q.BoardZone.Any(m => m.Card.Id == "WW_407" && m.IsRace(Race.NAGA)), "fixture: a Naga (WW_407) was played while holding Oasis Outlaws");
        PlayFromHand(g2, q, InHand(q, "WW_404"));
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "Oasis Outlaws still opens the Naga Discover");
        AnswerDecision(g2, q.Choice.Choices[0]);
        var discounted = q.HandZone.Single();
        Check(discounted.Card.IsRace(Race.NAGA) && discounted.Cost == Math.Max(0, discounted.Card.Cost - 1), "the chosen Naga costs (1) less than its printed Cost");
        Check(q.HandZone.Count == 1, "the discounted Naga is the only card in hand");
    }

    private static void WishingWell()
    {
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_415" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "WW_415"));
        var well = p.BoardZone.Single(m => m.Card.Id == "WW_415");
        Check(well.AttackDamage == 0 && well.Health == 7, "WW_415 enters as a 0/7");
        Check(p.HandZone.Count == 0, "no Legendary before a Coin is played");
        var coin = ToHand(p, "GAME_005");
        Check(coin.Card.Name == "The Coin", "fixture: The Coin");
        PlayFromHand(g, p, coin);
        var first = p.HandZone.SingleOrDefault();
        Check(first != null, "after playing a Coin, Wishing Well adds one card to hand");
        Check(first.Card.Type == CardType.MINION && first.Card.Rarity == Rarity.LEGENDARY, "the added card is a Legendary minion");
        Check(first.Card.Class != CardClass.ROGUE && first.Card.Class != CardClass.NEUTRAL && first.Card.Class != CardClass.INVALID, "the Legendary minion is from another class");
        Check(first.Cost == 1 && first.Controller == p && first.Zone == p.HandZone, "the generated Legendary minion has its Cost set to (1) in hand");
        var coin2 = ToHand(p, "GAME_005");
        PlayFromHand(g, p, coin2);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Type == CardType.MINION && c.Card.Rarity == Rarity.LEGENDARY && c.Cost == 1),
            "a second Coin generates another Legendary minion set to (1)");

        // Non-Coin play does not trigger.
        var g2 = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_415", "CS2_120" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_415"));
        PlayFromHand(g2, q, InHand(q, "CS2_120"));
        Check(q.HandZone.Count == 0, "playing a non-Coin card does not generate a Legendary minion");
    }

    private static void BoombossThogrun()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_372" });
        var p = g.Player1;
        var p2 = p.Opponent;
        PlayFromHand(g, p, InHand(p, "WW_372"));
        var boss = p.BoardZone.Single(m => m.Card.Id == "WW_372");
        Check(boss.AttackDamage == 7 && boss.Health == 7, "WW_372 enters as a 7/7");
        Check(p2.DeckZone.Count == 23 && p2.DeckZone.Count(c => c.Card.Id == "WW_372t") == 3, "the Battlecry shuffles three T.N.T. into the opponent's 20-card deck");
        Check(p.DeckZone.Count == 20 && p.DeckZone.All(c => c.Card.Id != "WW_372t"), "the caster's own deck is untouched");

        // Stage the opponent's zones, then draw a T.N.T. from the top.
        AddHeld(p2, "CS2_120");
        AddHeld(p2, "CS2_182");
        AddHeld(p2, "CS2_120");
        Core2026Proof.Summon(p2, "CS2_182");
        Core2026Proof.Summon(p2, "CS2_120");
        SetDeck(p2, Enumerable.Repeat("CS2_182", 20).Concat(new[] { "WW_372t" }).ToArray()); // T.N.T. on top.
        Check(p2.HandZone.Count == 3 && p2.BoardZone.Count == 2 && p2.DeckZone.Count == 21, "fixture: opponent has 3 hand cards, 2 minions and a 21-card deck with T.N.T. on top");
        var drawn = Generic.Draw(p2);
        Check(drawn != null && drawn.Card.Id == "WW_372t", "fixture: the drawn card is T.N.T.");
        Check(p2.HandZone.Count == 2, "T.N.T. Casts When Drawn and destroys one random card in the drawer's hand (3 -> 2)");
        Check(p2.BoardZone.Count == 1, "T.N.T. destroys one random minion on the drawer's board (2 -> 1)");
        Check(p2.DeckZone.Count == 19, "T.N.T. destroys one random non-T.N.T. card in the drawer's deck (21 drawn -> 20, then 19)");
        Check(p2.DeckZone.All(c => c.Card.Id != "WW_372t") && p2.HandZone.All(c => c.Card.Id != "WW_372t"), "T.N.T. never destroys another T.N.T. and is not left in hand or deck");
        Check(p2.GraveyardZone.Count(c => c.Card.Id == "WW_372t") == 1, "the cast T.N.T. itself ends up in the graveyard");
        Check(p2.GraveyardZone.Count == 4, "the graveyard holds T.N.T. plus the three destroyed cards (hand, deck and board)");
        Check(p.BoardZone.Any(m => m.Card.Id == "WW_372") && p2.BoardZone.Count == 1, "the Boomboss player's board is untouched");
    }

    private static void QuartziteCrusher()
    {
        // Attack a minion: it is Frozen and Lifesteal heals the hero.
        var g = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "DEEP_016" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_016"));
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "DEEP_016" && weapon.AttackDamage == 3 && weapon.Durability == 3 && weapon[GameTag.LIFESTEAL] == 1,
            "DEEP_016 is equipped as a 3/3 weapon with Lifesteal");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5.
        p.Hero.Damage = 2; // missing 2 Health.
        var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == yeti.Id);
        Check(attack != null && g.Process(attack), "hero attack into the Yeti accepted");
        Check(yeti.Damage == 3 && yeti.Health == 2 && yeti.Zone == p.Opponent.BoardZone, "the hero deals 3 damage to the Yeti");
        Check(yeti[GameTag.FROZEN] == 1, "Quartzite Crusher freezes the character damaged by the hero (the Yeti is Frozen)");
        Check(p.Hero.Damage == 4 && weapon.Durability == 2, "Lifesteal heals the 2 missing Health from the 3 damage dealt before the 4 counter-damage lands (Damage 4), and the weapon loses 1 Durability");
        Check(yeti[GameTag.FROZEN] == 1, "the Frozen Yeti stays Frozen");

        // Attack the enemy hero: the hero is Frozen as well.
        var g2 = NewGame(CardClass.DEATHKNIGHT, p1Hand: new[] { "DEEP_016" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "DEEP_016"));
        q.Hero.Damage = 2;
        var face = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == q.Opponent.Hero.Id);
        Check(face != null && g2.Process(face), "hero attack into the enemy hero accepted");
        Check(q.Opponent.Hero.Damage == 3 && q.Opponent.Hero[GameTag.FROZEN] == 1, "the enemy hero takes 3 and is Frozen by the hero's damage");
        Check(q.Hero.Damage == 0, "Lifesteal heals all 2 missing Health from the 3 damage dealt");
    }

    private static void CrimsonExpanse()
    {
        var g = NewGame(CardClass.WARRIOR, p1Hand: new[] { "DEEP_019" });
        var p = g.Player1;
        PlayFromHand(g, p, InHand(p, "DEEP_019"));
        var loc = p.BoardZone.GetLocations().SingleOrDefault(m => m.Card.Id == "DEEP_019");
        Check(loc != null && loc.Controller == p && loc.Zone == p.BoardZone, "DEEP_019 is played as a Location on the board");
        Check(loc.Durability == 2, "Crimson Expanse starts with its printed 2 Durability");
        var healthy = Core2026Proof.Summon(p, "CS2_182"); // 4/5 undamaged.
        int durability = loc.Durability;
        Check(!LocationRules.Activate(p, loc, healthy), "the location rejects an undamaged minion");
        Check(loc.Durability == durability, "a rejected activation does not spend Durability");
        var damaged = Core2026Proof.Summon(p, "CS2_182");
        damaged.Damage = 2; // 4/5 with 2 damage.
        Check(LocationRules.Activate(p, loc, damaged), "the location accepts a damaged minion");
        var copy = p.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_182" && !ReferenceEquals(m, damaged) && !ReferenceEquals(m, healthy));
        Check(copy != null && copy.Controller == p && copy.Zone == p.BoardZone, "Crimson Expanse summons a copy of the damaged minion for its controller");
        Check(copy != null && copy.IsDormant && DormantRules.TurnsRemaining(copy) == 1, "the summoned copy goes Dormant for one turn");
        Check(copy != null && copy.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_019e") == true, "the printed DEEP_019e Crimson Containment helper is attached to the sleeping copy");
        Check(damaged.Zone == p.BoardZone && !damaged.IsDormant, "the original damaged minion stays awake on the board");
        Check(loc.Durability == durability - 1, "the activation spends one Durability");
        EndTurn(g, p);
        EndTurn(g, p.Opponent);
        Check(copy != null && !copy.IsDormant && DormantRules.TurnsRemaining(copy) == 0 && copy.AttackDamage == 4 && copy.Health == 3 && copy.Damage == 2,
            "the copy awakens after one turn as a 4/5 minion that kept the original's 2 damage (4/3 current stats)");
    }

    private static void Stargazing()
    {
        Check(Cards.FromId("CORE_CS2_023").Type == CardType.SPELL && Cards.FromId("CORE_CS2_023")[GameTag.SPELL_SCHOOL] == 1 &&
            Cards.FromId("CORE_CS2_023").Cost == 3 && Cards.FromId("CORE_CS2_023").Name == "Arcane Intellect",
            "fixture: Arcane Intellect (CORE_CS2_023) is a 3-Cost Arcane spell that draws 2 cards");
        string[] deck = Enumerable.Repeat("CS2_182", 10).Concat(new[] { "CORE_CS2_023" }).ToArray();

        // Played on the same turn: casts twice.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_425" });
        var p = g.Player1;
        SetDeck(p, deck);
        PlayFromHand(g, p, InHand(p, "WW_425"));
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CORE_CS2_023" && p.DeckZone.Count == 10,
            "WW_425 draws a different Arcane spell (Arcane Intellect) from the deck");
        PlayFromHand(g, p, InHand(p, "CORE_CS2_023"));
        Check(p.HandZone.Count == 4 && p.DeckZone.Count == 6, "playing the drawn Arcane spell this turn casts it twice: Arcane Intellect draws 4 cards instead of 2");

        // Held until a later turn: casts once.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_425" });
        var q = g2.Player1;
        SetDeck(q, deck);
        PlayFromHand(g2, q, InHand(q, "WW_425"));
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CORE_CS2_023" && q.DeckZone.Count == 10, "fixture: the drawn Arcane spell is held for later");
        EndTurn(g2, q);
        EndTurn(g2, q.Opponent);
        Check(q.HandZone.Count == 2 && q.DeckZone.Count == 9, "fixture: start-of-turn draw before playing the held spell");
        PlayFromHand(g2, q, InHand(q, "CORE_CS2_023"));
        Check(q.HandZone.Count == 3 && q.DeckZone.Count == 7, "when the drawn Arcane spell is played on a later turn it only casts once: Arcane Intellect draws 2 cards");
    }

    private static void FanTheHammer()
    {
        var g = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // 1/1, lowest Health.
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2/3, next lowest.
        Core2026Proof.Play(g, p, "WW_405");
        Check(!p.Opponent.BoardZone.Contains(wisp), "Fan the Hammer's first point kills the lowest-Health enemy (the 1/1 Wisp)");
        Check(!p.Opponent.BoardZone.Contains(croc), "the next points go to the new lowest-Health enemy (the 2/3 Crocolisk) until it dies");
        Check(p.Opponent.Hero.Damage == 2, "the remaining 2 of the 6 damage goes to the enemy hero (30 -> 28)");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_120" && p.BoardZone.Count == 0, "the spell leaves the board empty and only the fixture card remains in hand");

        // Spell Damage increases the total split.
        var g2 = NewGame(CardClass.DEMONHUNTER, p1Hand: new[] { "CS2_120" });
        var q = g2.Player1;
        Core2026Proof.Summon(q, "DEEP_002t2"); // Luekk: Spell Damage +2.
        var wisp2 = Core2026Proof.Summon(q.Opponent, "CS2_231");
        var croc2 = Core2026Proof.Summon(q.Opponent, "CS2_120");
        Core2026Proof.Play(g2, q, "WW_405");
        Check(!q.Opponent.BoardZone.Contains(wisp2) && !q.Opponent.BoardZone.Contains(croc2), "with Spell Damage +2 the 8 damage still clears the 1/1 and the 2/3");
        Check(q.Opponent.Hero.Damage == 4, "the remaining 4 damage goes to the enemy hero (30 -> 26)");
    }

    private static void SheriffBarrelbrim()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_359" });
        var p = g.Player1;
        p.Hero.Damage = 13; // 17 Health: 20 or less.
        PlayFromHand(g, p, InHand(p, "WW_359"));
        var barrel = p.BoardZone.Single(m => m.Card.Id == "WW_359");
        Check(barrel.AttackDamage == 4 && barrel.Health == 4, "WW_359 enters as a 4/4");
        var jail = p.BoardZone.GetLocations().SingleOrDefault(m => m.Card.Id == "WW_359t");
        Check(jail != null && jail.Controller == p && jail.Zone == p.BoardZone, "with 20 or less Health the Battlecry opens the Badlands Jail location into play");
        Check(jail != null && jail.Durability == 3, "the Badlands Jail starts with its printed 3 Durability");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5.
        int durability = jail.Durability;
        Check(LocationRules.Activate(p, jail, victim), "using the Badlands Jail on an enemy minion is accepted");
        Check(victim.IsDormant && DormantRules.TurnsRemaining(victim) == 3, "the chosen minion goes Dormant for 3 turns");
        Check(jail.Durability == durability - 1, "the activation spends one Durability");
        Check(p.BoardZone.Any(m => m.Card.Id == "WW_359" && m.AttackDamage == 4), "the Sheriff stays on the board alongside the opened Jail");

        // More than 20 Health: no Jail.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_359" });
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "WW_359"));
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Id == "WW_359", "with more than 20 Health the Badlands Jail is not opened");
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_359" });
        var r = g3.Player1;
        r.Hero.Damage = 10; // exactly 20 Health.
        PlayFromHand(g3, r, InHand(r, "WW_359"));
        Check(r.BoardZone.GetLocations().Any(m => m.Card.Id == "WW_359t"), "exactly 20 Health also opens the Badlands Jail (20 or less)");
    }

    // ------------------------------------------------------------------ round 11: mount tokens, Bounty Board, secret, Freeze, Shimmer, Fel Lifesteal, Flint

    private static void CamouflageMount()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "WW_810" });
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5.
        PlayFromHand(g, p, InHand(p, "WW_810"), yeti);
        Check(yeti.AttackDamage == 7 && yeti.Health == 8, "WW_810 gives the target +3/+3 (4/5 Yeti -> 7/8)");
        var variants = new (string Ench, string Beast, int Keyword)[]
        {
            ("WW_810t2e1", "WW_810t2", (int)GameTag.TAUNT),
            ("WW_810t4e1", "WW_810t4", (int)GameTag.WINDFURY),
            ("WW_810t1e1", "WW_810t1", (int)GameTag.DIVINE_SHIELD),
            ("WW_810t6e1", "WW_810t6", (int)GameTag.POISONOUS),
            ("WW_810t5e1", "WW_810t5", 1211),
            ("WW_810t3e1", "WW_810t3", (int)GameTag.RUSH),
            ("WW_810t7e1", "WW_810t7", (int)GameTag.LIFESTEAL),
            ("WW_810t8e1", "WW_810t8", (int)GameTag.REBORN)
        };
        var attached = variants.Where(v => yeti.AppliedEnchantments?.Any(e => e.Card.Id == v.Ench) == true).ToArray();
        Check(attached.Length == 1, "exactly one of the eight official WW_810tXe1 mount enchantments is attached");
        var v = attached[0];
        Check(BonusEffects.Active(yeti, (GameTag)v.Keyword), "the attached mount grants its Bonus Effect keyword, active on the Yeti (" + v.Keyword + ")");
        Core2026Proof.Kill(g, yeti);
        Check(p.BoardZone.Count == 1, "when the mounted minion dies, its granted Deathrattle summons one minion");
        var token = p.BoardZone.Single();
        Check(token.Card.Id == v.Beast, "the summoned token is the 3/3 Beast matching the rolled Bonus Effect (" + v.Beast + ")");
        Check(token.Controller == p && token.AttackDamage == 3 && token.Health == 3 && token.IsRace(Race.BEAST), "the token is a friendly 3/3 Beast");
        Check(BonusEffects.Active(token, (GameTag)v.Keyword), "the summoned 3/3 token carries the same Bonus Effect keyword");
    }

    private static void BountyBoard()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_003", "WW_365", "CORE_SW_072", "WW_421", "CS2_120", "WW_001" });
        var p = g.Player1;
        Check(InHand(p, "WW_365").Cost == 2 && InHand(p, "CORE_SW_072").Cost == 3 && InHand(p, "WW_421").Cost == 6 &&
            InHand(p, "CS2_120").Cost == 2 && InHand(p, "WW_001").Cost == 2,
            "fixture: printed Costs Quickdraw 2, Tradeable 3, Legendary 6, plain 2, Excavate 2");
        PlayFromHand(g, p, InHand(p, "WW_003"));
        var board = p.BoardZone.Single(m => m.Card.Id == "WW_003");
        Check(board.AttackDamage == 0 && board.Health == 5, "WW_003 enters as a 0/5");
        Check(InHand(p, "WW_365").Cost == 1, "the Quickdraw card costs (1) less (WW_365: 2 -> 1)");
        Check(InHand(p, "CORE_SW_072").Cost == 2, "the Tradeable card costs (1) less (CORE_SW_072: 3 -> 2)");
        Check(InHand(p, "WW_421").Cost == 5, "the Legendary card costs (1) less (WW_421: 6 -> 5)");
        Check(InHand(p, "WW_001").Cost == 1, "the Excavate card costs (1) less (WW_001: 2 -> 1)");
        Check(InHand(p, "CS2_120").Cost == 2, "a plain Common minion keeps its printed Cost");
    }

    private static void AzeriteVein()
    {
        // Enemy draws and immediately plays a card: the Secret copies it at Cost 0.
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_422" }, p2Hand: new[] { "CS2_120" });
        var p = g.Player1;
        var p2 = p.Opponent;
        PlayFromHand(g, p, InHand(p, "WW_422"));
        Check(p.SecretZone.Count == 1 && p.SecretZone.Single().Card.Id == "WW_422", "WW_422 is played as a Secret");
        SetDeck(p2, Enumerable.Repeat("CS2_182", 19).Concat(new[] { "WW_806" }).ToArray()); // WW_806 on top.
        EndTurn(g, p);
        Check(p2.HandZone.Count == 2 && p2.HandZone.Any(c => c.Card.Id == "WW_806"), "fixture: opponent holds the staged card plus WW_806 drawn at the start of their turn");
        Check(p.SecretZone.Count == 1, "the Secret waits until that drawn card is played");
        PlayFromHand(g, p2, InHand(p2, "WW_806"));
        Check(p2.BoardZone.Count(m => m.Card.Id == "WW_806t") == 2, "the opponent's WW_806 resolves normally for them (two Sidewinders)");
        Check(p.SecretZone.Count == 0, "playing a card that entered the opponent's hand this turn reveals the Secret");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_806", "the Secret gives the caster a copy of the played card");
        Check(p.HandZone.Single().Cost == 0 && p.HandZone.Single().Controller == p, "the copy costs (0) and belongs to the Secret's controller");

        // Opening-hand card: it did not enter the hand this turn.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_422" }, p2Hand: new[] { "WW_806" });
        var q = g2.Player1;
        var q2 = q.Opponent;
        PlayFromHand(g2, q, InHand(q, "WW_422"));
        EndTurn(g2, q);
        PlayFromHand(g2, q2, InHand(q2, "WW_806"));
        Check(q.SecretZone.Count == 1 && q.HandZone.Count == 0, "a card played from the opponent's opening hand did not enter their hand this turn: the Secret does not trigger");

        // Drawn on an earlier turn: too late to trigger.
        var g3 = NewGame(CardClass.MAGE, p1Hand: new[] { "WW_422" });
        var r = g3.Player1;
        var r2 = r.Opponent;
        PlayFromHand(g3, r, InHand(r, "WW_422"));
        SetDeck(r2, Enumerable.Repeat("CS2_182", 19).Concat(new[] { "WW_806" }).ToArray());
        EndTurn(g3, r);   // opponent's turn 1: draws WW_806.
        EndTurn(g3, r2);
        EndTurn(g3, r);   // opponent's turn 2.
        Check(r2.HandZone.Any(c => c.Card.Id == "WW_806"), "fixture: opponent still holds the WW_806 drawn on the previous turn");
        PlayFromHand(g3, r2, InHand(r2, "WW_806"));
        Check(r.SecretZone.Count == 1 && r.HandZone.All(c => c.Card.Id != "WW_806"), "playing a card drawn on an earlier turn does not trigger the Secret");
    }

    private static void Soulfreeze()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_032" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // left neighbour.
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // target.
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231"); // right neighbour.
        var far = Core2026Proof.Summon(p.Opponent, "CS2_182"); // two slots away.
        PlayFromHand(g, p, InHand(p, "DEEP_032"), yeti);
        Check(croc[GameTag.FROZEN] == 1 && yeti[GameTag.FROZEN] == 1 && wisp[GameTag.FROZEN] == 1, "Soulfreeze freezes the target minion and both of its board neighbours");
        Check(far[GameTag.FROZEN] == 0, "the minion two slots away is not Frozen");
        Check(p.Hero.Damage == 3 && p.Hero.Health == 27, "the caster's hero takes 3 damage, one for each Frozen minion");
        Check(p.Opponent.Hero.Damage == 0, "the enemy hero takes no damage");
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 0, "the spell resolves and leaves play");
    }

    private static void ShimmerShot()
    {
        var g = NewGame(CardClass.HUNTER, p1Hand: new[] { "DEEP_003" });
        var p = g.Player1;
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120"); // 2-Cost 2/3.
        PlayFromHand(g, p, InHand(p, "DEEP_003"), croc);
        Check(croc.Damage == 1 && croc.Health == 2 && croc.Zone == p.Opponent.BoardZone, "Shimmer Shot deals $1 damage to the target minion");
        Check(croc.Cost == 2, "fixture: the damaged target is a 2-Cost minion");
        Check(p.BoardZone.Count == 1, "Shimmer Shot summons one minion for its controller");
        var summoned = p.BoardZone.Single();
        Check(summoned.Controller == p && summoned.Card.Type == CardType.MINION && summoned.Card.Implemented && summoned.Card.Cost == 2,
            "the summoned minion is a random implemented 2-Cost minion (the target's Cost)");

        // A lethal $1 damage still uses the destroyed target's Cost.
        var g2 = NewGame(CardClass.HUNTER, p1Hand: new[] { "DEEP_003" });
        var q = g2.Player1;
        var wisp = Core2026Proof.Summon(q.Opponent, "CS2_231"); // 1/1.
        int wispCost = wisp.Card.Cost;
        PlayFromHand(g2, q, InHand(q, "DEEP_003"), wisp);
        Check(!q.Opponent.BoardZone.Contains(wisp), "the $1 damage kills the 1/1 target");
        Check(q.BoardZone.Count == 1 && q.BoardZone.Single().Card.Implemented && q.BoardZone.Single().Card.Cost == wispCost,
            "a random implemented minion of the destroyed target's Cost is still summoned");
    }

    private static void PopgarThePutrid()
    {
        var g = NewGame(CardClass.WARLOCK, p1Hand: new[] { "WW_091", "DEEP_031", "WW_365" });
        var p = g.Player1;
        var p2 = p.Opponent;
        Check(InHand(p, "DEEP_031").Cost == 6 && InHand(p, "WW_365").Cost == 2, "fixture: Fel spell DEEP_031 costs 6; Holy spell WW_365 costs 2");
        PlayFromHand(g, p, InHand(p, "WW_091"));
        var popgar = p.BoardZone.Single(m => m.Card.Id == "WW_091");
        Check(popgar.AttackDamage == 2 && popgar.Health == 6, "WW_091 enters as a 2/6");
        Check(p.HandZone.Count(c => c.Card.Id == "WW_044t") == 2, "the Battlecry adds two Barrels of Sludge (WW_044t) to hand");
        Check(InHand(p, "DEEP_031").Cost == 4, "the Fel spell costs (2) less (DEEP_031: 6 -> 4)");
        Check(InHand(p, "WW_365").Cost == 2, "the Holy spell keeps its Cost (2)");
        p.Hero.Damage = 2;
        PlayFromHand(g, p, InHand(p, "DEEP_031"), p2.Hero); // Fel spell: 6 damage to the enemy hero.
        Check(p2.Hero.Damage == 6, "the Fel spell DEEP_031 deals 6 damage to the enemy hero");
        Check(p.Hero.Damage == 0, "the Fel spell has Lifesteal: the 2 missing Health is restored (hero Damage 2 -> 0)");
        p.Hero.Damage = 3;
        var yeti = Core2026Proof.Summon(p2, "CS2_182");
        var fire = ToHand(p, "DEEP_011"); // Fire spell, not Fel.
        PlayFromHand(g, p, fire, yeti);
        Check(yeti.Damage == 2, "the Fire spell DEEP_011 still deals its 2 damage");
        Check(p.Hero.Damage == 3, "a non-Fel spell does not gain Lifesteal (hero stays at 3 damage)");
    }

    private static void FlintFirearm()
    {
        int usedSeed = -1;
        Game g = null;
        Controller p = null;
        IPlayable g1 = null;
        for (int seed = 1; seed <= 80 && g1 == null; seed++)
        {
            var dg = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_379" }, seed: seed);
            var dp = dg.Player1;
            PlayFromHand(dg, dp, InHand(dp, "WW_379"));
            var first = dp.HandZone.SingleOrDefault();
            if (first != null && (first.Card.Type == CardType.MINION || first.Card.Type == CardType.WEAPON) &&
                first.Card.Id != "WW_384" && first.Card.Id != "WW_358" && first.Card.Id != "WW_363")
            {
                // WW_363 Bounty Wrangler's own Quickdraw adds The Coin; excluded so the fixture grants a plain body.
                g = dg; p = dp; g1 = first; usedSeed = seed;
            }
        }
        Check(g1 != null, "fixture: found a seed where Flint grants a simple Quickdraw minion/weapon (" + g1?.Card.Id + ")");
        var flint = p.BoardZone.Single(m => m.Card.Id == "WW_379");
        Check(flint.AttackDamage == 2 && flint.Health == 3, "WW_379 enters as a 2/3");
        Check(g1[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 && g1.Card.Implemented && g1.Card.Collectible,
            "the Battlecry adds a random implemented collectible Quickdraw card to hand (" + g1.Card.Id + ")");
        Check(flint.AppliedEnchantments?.Any(e => e.Card.Id == "WW_379e") == true, "the printed WW_379e watcher enchantment is attached to Flint");
        PlayFromHand(g, p, g1);
        Check(p.HandZone.Count == 1,
            "playing the granted Quickdraw card this turn repeats the Battlecry and grants exactly one new card: granted="
            + g1.Card.Id + " hand=[" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
        var g2 = p.HandZone.Single();
        Check(g2[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 && g2.Card.Implemented && g2.Card.Collectible && g2.Id != g1.Id,
            "the repeated grant is another implemented collectible Quickdraw card (" + g2.Card.Id + ")");

        // Held until a later turn: no repeat.
        var ng = NewGame(CardClass.WARRIOR, p1Hand: new[] { "WW_379" }, seed: usedSeed);
        var np = ng.Player1;
        PlayFromHand(ng, np, InHand(np, "WW_379"));
        var held = np.HandZone.Single();
        Check(held[(GameTag)QuickdrawRules.QuickdrawTagId] == 1 && held.Card.Id == g1.Card.Id, "fixture: the repeat game grants the same first Quickdraw card");
        EndTurn(ng, np);
        EndTurn(ng, np.Opponent);
        Check(np.HandZone.Count(c => c[(GameTag)QuickdrawRules.QuickdrawTagId] == 1) == 1 && np.HandZone.Contains(held),
            "holding the granted Quickdraw card until a later turn does not repeat the Battlecry");
    }

    private static void VelarokWindblade()
    {
        var g = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_364" });
        var p = g.Player1;
        Check(p.HandZone.Single().Card.Id == "WW_364", "fixture: Velarok Windblade starts in hand");
        var croc = Core2026Proof.Summon(p.Opponent, "CS2_120");
        var fire = ToHand(p, "DEEP_011"); // Mage spell: another class.
        PlayFromHand(g, p, fire, croc);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "WW_364t", "playing a card from another class while holding Velarok reveals Velarok, the Deceiver in hand");
        var velarok = InHand(p, "WW_364t");
        Check(velarok.Card.IsRace(Race.DRAGON) && velarok.Card[GameTag.CHARGE] == 1 && velarok.Cost == 3, "the true form is a 3-Cost Dragon with Charge");
        PlayFromHand(g, p, velarok);
        var body = p.BoardZone.Single(m => m.Card.Id == "WW_364t");
        Check(body.AttackDamage == 3 && body.Health == 3 && body[GameTag.CHARGE] == 1, "Velarok, the Deceiver enters as a 3/3 with Charge");
        var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == body.Id && t.Target?.Id == p.Opponent.Hero.Id);
        Check(attack != null && g.Process(attack), "Velarok attacks the enemy hero");
        Check(p.Opponent.Hero.Damage == 3, "the attack deals 3 damage to the enemy hero");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "after attacking, Velarok opens a three-option Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Implemented && o.Card.Collectible &&
            (o.Card.Type == CardType.MINION || o.Card.Type == CardType.SPELL || o.Card.Type == CardType.WEAPON) &&
            o.Card.Class != CardClass.ROGUE && o.Card.Class != CardClass.NEUTRAL && o.Card.Class != CardClass.INVALID),
            "every offer is an implemented collectible card from another class");
        int pickId = p.Choice.Choices[0];
        string pickCardId = g.IdEntityDic[pickId].Card.Id;
        AnswerDecision(g, pickId);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == pickCardId, "the discovered other-class card enters the caster's hand");
        var chosen = p.HandZone.Single();
        Check(chosen.AppliedEnchantments?.Any(e => e.Card.Id == "WW_364te") == true, "the printed WW_364te discount enchantment is attached");
        Check(chosen.Cost == Math.Max(0, chosen.Card.Cost - 3), "the discovered card costs (3) less than its printed Cost");

        // Neutral or Rogue cards do not reveal the true form.
        var g2 = NewGame(CardClass.ROGUE, p1Hand: new[] { "WW_364" });
        var q = g2.Player1;
        var neutral = ToHand(q, "CS2_120");
        PlayFromHand(g2, q, neutral);
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "WW_364", "playing a Neutral card does not reveal Velarok");
        var rogueCard = ToHand(q, "WW_415");
        PlayFromHand(g2, q, rogueCard);
        Check(q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "WW_364", "playing a Rogue card does not reveal Velarok");
    }

    private static void MaruutStonebinder()
    {
        var g = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_037" }, p1Deck: HighlanderDeck);
        var p = g.Player1;
        Check(p.StartedWithoutDuplicates, "fixture: highlander deck");
        PlayFromHand(g, p, InHand(p, "DEEP_037"));
        var maruut = p.BoardZone.Single(m => m.Card.Id == "DEEP_037");
        Check(maruut.AttackDamage == 5 && maruut.Health == 6, "DEEP_037 enters as a 5/6");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "the highlander Battlecry opens a three-option Discover");
        var offered = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
        Check(offers.All(o => o.Card.Type == CardType.MINION && o.Card.IsRace(Race.ELEMENTAL) && o.Card.Implemented), "every offer is an implemented Elemental minion");
        AnswerDecision(g, p.Choice.Choices[0]);
        string chosenId = offered[0];
        var summoned = p.BoardZone.Where(m => m.Card.Id != "DEEP_037").ToArray();
        Check(summoned.Length == 1 && summoned[0].Card.Id == chosenId && summoned[0].Controller == p, "the chosen Elemental is summoned for the caster");
        var expectedOthers = offered.Skip(1).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var handIds = p.HandZone.Select(c => c.Card.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Check(handIds.SequenceEqual(expectedOthers) && p.HandZone.Count == 2, "the other two offered Elementals are added to the caster's hand");

        // Duplicate deck: no Discover, no summon, no cards added.
        var g2 = NewGame(CardClass.MAGE, p1Hand: new[] { "DEEP_037" }, p1Deck: Enumerable.Repeat("CS2_182", 20).ToArray());
        var q = g2.Player1;
        PlayFromHand(g2, q, InHand(q, "DEEP_037"));
        Check(q.Choice == null && q.BoardZone.Count == 1 && q.HandZone.Count == 0, "with a duplicate deck Maruut offers no Discover, summons nothing and adds no cards");
    }
}
