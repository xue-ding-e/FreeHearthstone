using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

/// <summary>
/// Runtime proofs for WildStormwindBatch: Battlecry / Deathrattle / spell / trigger / aura cards from
/// United in Stormwind (set 1578) that build on shared engine primitives.
/// </summary>
internal static class StormwindBatchProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, "stormwind-batch: " + message);

    private static string[] Deck(params string[] ids) =>
        Enumerable.Range(0, 30).Select(i => ids[i % ids.Length]).ToArray();

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null, int seed = 31)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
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

    private static IPlayable ToHand(Controller c, string id)
    {
        var entity = Entity.FromCard(c, Cards.FromId(id));
        Check(Generic.AddHandPhase(c, entity), "fixture: added " + id + " to hand");
        return entity;
    }

    private static void Hit(Game g, IPlayable source, ICharacter target, int amount)
    {
        new DamageTask(amount, EntityType.TARGET).Process(g, source.Controller, source, target, new TaskStack());
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        g.ProcessTasks();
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
        StubbornSuspect();
        FirstBladeOfWrynn();
        TravelingMerchant();
        EntrappedSorceress();
        CowardlyGrunt();
        ShiverTheirTimbers();
        SowTheSoil();
        BestInShell();
        StormwindGuard();
        SpiceBreadBaker();
        MailboxDancer();
        LionsGuard();
        RustrotViper();
        CityArchitect();
        GuildTrader();
        BattlegroundBattlemaster();
        BloodboundImp();
        ParkPanther();
        FireSale();
        CityTax();
        RoyalLibrarian();
        Psyfiend();
        SanctumChandler();
        StormwindFreebooter();
        CanalSlogger();
        RodentNest();
        ImportedTarantula();
        KodoMount();
        Composting();
        NobleMount();
        ElekkMount();
        RammingMount();
        CookieTheCook();
        DefiasCannoneer();
        LoanShark();
        ShadyBartender();
        EntitledCustomer();
        TouchOfTheNathrezim();
        Anetheron();
        GoldshireGnoll();
        PackageRunner();
        GraniteForgeborn();
        Florist();
        TwoFacedInvestor();
        AllianceBannerman();
        CatacombGuard();
        RatsOfExtraordinarySize();
        TinyToys();
        Si7Operative();
        Si7Informant();
        StormwindPiper();
        DefiasBlastfisher();
        ManTheCannons();
        MaddestBomber();
        CrowsNestLookout();
        Multicaster();
        PersistentPeddler();
        Metamorfin();
        ChaosLeech();
        Lothar();
        AuctionhouseGavel();
        SpiritAlpha();
        CorneliusRoame();
        CounterfeitBlade();
        MonstrousParrot();
        Hullbreaker();
        DeepwaterEvoker();
        GolakkaGlutton();
        Si7Assassin();
        PrismaticJewelKit();
        OracleOfElune();
        HotStreak();
        EncumberedPackMule();
        LionsFrenzy();
        RemoteControlledGolem();
        MrSmite();
        Ignite();
        NorthshireFarmer();
        Cheesemonger();
        RunedMithrilRod();
        Si7Skulker();
        LeatherworkingKit();
        ProvingGrounds();
        WealthRedistributor();
        Copycat();
        DruidOfTheReef();
        Suckerhook();
        ShadowbladeSlinger();
        NeedForGreed();
        ArcaneOverflow();
        VarianKingOfStormwind();
        DarkAlleyPact();
        DoggieBiscuit();
        AmuletOfUndying();
        RighteousDefense();
        Nobleman();
        Parrrley();
        AimedShot();
        PrestorsPyromancer();
        Overdraft();
        DefiasLeper();
        GreySageParrot();
        BrilliantMacaw();
        BolnerHammerbeak();
        DeeprunEngineer();
        BlessedGoods();
        StockadesPrisoner();
        ClumsyCourier();
        JerryRigCarpenter();
        GrandMagusAntonidas();
        JaceDarkweaver();
        DreadedMount();
        PandarenImporter();
        CelestialInkSet();
        ChargedCall();
        CallOfTheGrave();
        LadyPrestor();
        Garrote();
        EnthusiasticBanker();
        EdwinDefiasKingpin();
        GoliathSneedsMasterpiece();
        FlightmasterDungar();
        Console.WriteLine("PASS stormwind-batch: 122 cards (first slice 34: SW_006 SW_305 SW_307 SW_400 SW_021 SW_027 SW_422 SW_429 SW_054 SW_056 SW_070 SW_071 SW_072 SW_076 SW_061 SW_063 SW_084 SW_431 SW_107 SW_046 SW_066 SW_445 SW_111 SW_093 SW_033 SW_455 SW_463 SW_432 SW_437 SW_316 SW_443 SW_458 DED_522 DED_519; second slice 22: SW_434 SW_086 SW_089 SW_090 SW_092 SW_062 SW_057 SW_032 SW_060 SW_036 SW_315 SW_317 SW_320 SW_034 SW_413 SW_411 SW_459 DED_007 DED_518 DED_521 DED_507 DED_524; third slice 20: SW_042 SW_451 SW_452 SW_024 SW_025 SW_026 SW_080 SW_310 DED_008 DED_505 DED_516 DED_523 SW_417 SW_048 SW_419 SW_462 SW_306 SW_454 SW_097 DED_006; fourth slice 4: SW_110 SW_064 SW_073 SW_003; fifth slice 14: SW_418 SW_457 DED_508 DED_500 DED_514 DED_001 DED_511 DED_503 DED_506 DED_517 SW_081 SW_085 DED_009 DED_512; sixth slice 2: DED_502 SW_074; seventh slice 8: DED_005 SW_321 SW_112 SW_114 DED_513 DED_515 DED_509 SW_115; eighth slice 3: SW_059 SW_049 SW_077; ninth slice 7: SW_109 DED_003 SW_113 SW_044 SW_087 SW_065 SW_001; tenth slice 2: SW_035 SW_440; eleventh slice 1: SW_078; twelfth slice 1: SW_311; thirteenth slice 1: SW_069; fourteenth slice 1: DED_510; fifteenth slice 1: DED_525; sixteenth slice 1: SW_079)");
    }

    // ---------------------------------------------------------------- NEUTRAL

    private static void StubbornSuspect()
    {
        CheckIdentity("SW_006", 4, 3, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "SW_006");
        var suspect = p.BoardZone.Single(m => m.Card.Id == "SW_006");
        Core2026Proof.Kill(g, suspect);
        Check(!p.BoardZone.Contains(suspect), "SW_006 Stubborn Suspect dies");
        var summoned = p.BoardZone.SingleOrDefault();
        Check(summoned != null && summoned.Card.Id != "SW_006" && summoned.Card.Cost == 3,
            "SW_006 Deathrattle summons a random 3-Cost minion: " + (summoned?.Card.Id ?? "none"));
        Check(p.DeckZone.Count == deckBefore, "SW_006 does not consume a deck card");
    }

    private static void FirstBladeOfWrynn()
    {
        CheckIdentity("SW_305", 4, 3, 5);
        var plain = NewGame(CardClass.PALADIN);
        var p = plain.Player1;
        Core2026Proof.Play(plain, p, "SW_305");
        var blade = p.BoardZone.Single(m => m.Card.Id == "SW_305");
        Check(blade.HasDivineShield && !blade.IsRush && blade.AttackDamage == 3,
            "SW_305 printed Divine Shield, 3 Attack and no Rush below 4 Attack");

        var buffed = NewGame(CardClass.PALADIN);
        var q = buffed.Player1;
        var card = Core2026Proof.Add(q, "SW_305");
        Generic.AddEnchantmentBlock(buffed, Cards.FromId("SW_054e"), card, card); // +1/+1 hand buff -> 4 Attack
        Core2026Proof.PlayEntity(buffed, q, card);
        var boosted = q.BoardZone.Single(m => m.Card.Id == "SW_305");
        Check(boosted.AttackDamage == 4 && boosted.IsRush && boosted.HasDivineShield,
            "SW_305 gains Rush when its Attack is at least 4 at Battlecry resolution");
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Attack(buffed, boosted, enemy);
        Check(enemy.Damage == 4, "SW_305 with Rush can attack a minion immediately");
    }

    private static void TravelingMerchant()
    {
        CheckIdentity("SW_307", 3, 2, 3);
        var alone = NewGame(CardClass.MAGE);
        var a = alone.Player1;
        Core2026Proof.Play(alone, a, "SW_307");
        var solo = a.BoardZone.Single(m => m.Card.Id == "SW_307");
        Check(solo.AttackDamage == 2 && solo.Health == 3, "SW_307 gains nothing with no other friendly minion");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_307");
        var merchant = p.BoardZone.Single(m => m.Card.Id == "SW_307");
        Check(merchant.AttackDamage == 4 && merchant.Health == 5,
            "SW_307 gains +1/+1 for each of the two other friendly minions");
        Check(Cards.FromId("SW_307")[GameTag.TRADEABLE] == 1, "SW_307 carries the printed Tradeable tag");
        int stacks = merchant.AppliedEnchantments?.Count(e => e.Card.Id == "SW_307e") ?? 0;
        Check(stacks == 2, "SW_307 applied two SW_307e enchantments");
    }

    private static void EntrappedSorceress()
    {
        CheckIdentity("SW_400", 3, 3, 4);
        var plain = NewGame(CardClass.DEMONHUNTER);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "SW_400");
        Check(a.BoardZone.Any(m => m.Card.Id == "SW_400") && a.Choice == null && a.HandZone.Count == 0,
            "SW_400 without a Quest does not Discover");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_039"); // implemented Demon Hunter Questline, installed in the Secret zone
        Check(p.SecretZone.ModernQuests.Count == 1, "SW_039 installed a Quest");
        Core2026Proof.Play(g, p, "SW_400");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_400"), "SW_400 Entrapped Sorceress enters play");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_400 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL), "every SW_400 Discover offer is a spell");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct spell offers");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "SW_400 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0] is Spell,
            "SW_400 adds the chosen spell to hand");
    }

    private static void CowardlyGrunt()
    {
        CheckIdentity("SW_021", 6, 6, 2);
        var positive = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var p = positive.Player1;
        int before = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "SW_021");
        Core2026Proof.Kill(positive, p.BoardZone.Single(m => m.Card.Id == "SW_021"));
        Check(p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182") != null,
            "SW_021 Deathrattle summons a minion from the deck");
        Check(p.DeckZone.Count == before - 1, "SW_021 pulls the minion out of the deck");

        var negative = NewGame(CardClass.WARRIOR, Deck("CS2_029"));
        var q = negative.Player1;
        int spells = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "SW_021");
        Core2026Proof.Kill(negative, q.BoardZone.Single(m => m.Card.Id == "SW_021"));
        Check(q.BoardZone.Count == 0 && q.DeckZone.Count == spells, "SW_021 does nothing when the deck has no minions");
    }

    private static void ShiverTheirTimbers()
    {
        CheckIdentity("SW_027", 1, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.WARRIOR);
        var a = plain.Player1;
        var targetA = Core2026Proof.Summon(a.Opponent, "CS2_182");
        Core2026Proof.Play(plain, a, "SW_027", targetA);
        Check(targetA.Damage == 2 && targetA.Zone == a.Opponent.BoardZone, "SW_027 deals 2 without a Pirate");
        Check(Cards.FromId("SW_027").PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && Cards.FromId("SW_027").PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET), "SW_027 requires a minion target");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p, "CS2_146"); // Southsea Deckhand, Pirate
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "SW_027", target);
        Check(target.Zone == p.Opponent.GraveyardZone, "SW_027 deals 5 with a friendly Pirate and kills the 4/5");
    }

    private static void SowTheSoil()
    {
        CheckIdentity("SW_422", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_422").ChooseOne, "SW_422 is a Choose One spell");

        // Branch 1: Summon a 2/2 Treant.
        var summonGame = NewGame(CardClass.DRUID);
        var a = summonGame.Player1;
        ChooseOneProof.PlayOption(summonGame, a, "SW_422", 1);
        var treant = a.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_422t");
        Check(treant != null && treant.AttackDamage == 2 && treant.Health == 2,
            "SW_422 branch 1 summons a 2/2 Treant");
        Check(a.UsedMana == 1 && a.Choice == null, "SW_422 resolves for 1 Mana without a pending choice");

        // Branch 2: Give your minions +1 Attack.
        var buffGame = NewGame(CardClass.DRUID);
        var b = buffGame.Player1;
        var y1 = Core2026Proof.Summon(b, "CS2_182");
        var y2 = Core2026Proof.Summon(b, "CS2_182");
        var enemy = Core2026Proof.Summon(b.Opponent, "CS2_182");
        ChooseOneProof.PlayOption(buffGame, b, "SW_422", 2);
        Check(y1.AttackDamage == 5 && y2.AttackDamage == 5, "SW_422 branch 2 gives your minions +1 Attack");
        Check(enemy.AttackDamage == 4, "SW_422 branch 2 leaves enemy minions untouched");
        Check(b.BoardZone.Count == 2, "SW_422 branch 2 does not summon a Treant");
    }

    private static void BestInShell()
    {
        CheckIdentity("SW_429", 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_429")[GameTag.TRADEABLE] == 1, "SW_429 carries the printed Tradeable tag");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_429");
        var turtles = p.BoardZone.Where(m => m.Card.Id == "SW_429t").ToArray();
        Check(turtles.Length == 2 && turtles.All(m => m.AttackDamage == 2 && m.Health == 7 && m.HasTaunt),
            "SW_429 summons two 2/7 Goldshell Turtles with Taunt");
    }

    private static void StormwindGuard()
    {
        CheckIdentity("SW_054", 5, 4, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p, "CS2_182");
        var far = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_054");
        var guard = p.BoardZone.Single(m => m.Card.Id == "SW_054");
        Check(guard.HasTaunt && guard.AttackDamage == 4 && guard.Health == 5, "SW_054 is a 4/5 Taunt");
        Check(far.AttackDamage == 4 && far.Health == 5, "SW_054 leaves non-adjacent minions untouched");
        // Board order after playing the guard: Yeti (far), Yeti (left), Stormwind Guard.
        var adjacent = p.BoardZone[1];
        Check(adjacent.Card.Id == "CS2_182" && adjacent.AttackDamage == 5 && adjacent.Health == 6,
            "SW_054 gives the adjacent minion +1/+1");
        Check(guard.AttackDamage == 4 && guard.Health == 5, "SW_054 does not buff itself");
    }

    private static void SpiceBreadBaker()
    {
        CheckIdentity("SW_056", 4, 3, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Add(p, "CS2_182");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "SW_056");
        Check(p.HandZone.Count == 2, "SW_056 fixture: two cards remain in hand");
        Check(p.Hero.Damage == 3, "SW_056 restores Health to the hero equal to the hand size (2)");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_056"), "SW_056 Spice Bread Baker enters play");
    }

    private static void MailboxDancer()
    {
        CheckIdentity("SW_070", 2, 3, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_070");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "GAME_005", "SW_070 Battlecry adds a Coin to your hand");
        Check(p.Opponent.HandZone.Count == 0, "SW_070 does not give the opponent a Coin yet");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_070"));
        Check(p.HandZone.Count == 1, "SW_070 Deathrattle does not add a Coin to your own hand");
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Card.Id == "GAME_005",
            "SW_070 Deathrattle gives the opponent one Coin");
    }

    private static void LionsGuard()
    {
        CheckIdentity("SW_071", 5, 4, 6);
        var low = NewGame(CardClass.MAGE);
        var a = low.Player1;
        a.Hero.Damage = 15; // 15 Health
        Core2026Proof.Play(low, a, "SW_071");
        var guard = a.BoardZone.Single(m => m.Card.Id == "SW_071");
        Check(guard.AttackDamage == 6 && guard.Health == 10 && guard.HasTaunt,
            "SW_071 at 15 Health gains +2/+4 and Taunt");
        Check(a.Hero.Health == 15, "SW_071 does not change the hero's Health");

        var high = NewGame(CardClass.MAGE);
        var b = high.Player1;
        b.Hero.Damage = 14; // 16 Health
        Core2026Proof.Play(high, b, "SW_071");
        var plain = b.BoardZone.Single(m => m.Card.Id == "SW_071");
        Check(plain.AttackDamage == 4 && plain.Health == 6 && !plain.HasTaunt,
            "SW_071 above 15 Health does not gain stats or Taunt");
    }

    private static void RustrotViper()
    {
        CheckIdentity("SW_072", 3, 3, 4);
        Check(Cards.FromId("SW_072")[GameTag.TRADEABLE] == 1, "SW_072 carries the printed Tradeable tag");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        new WeaponTask("CS2_106", opponent: true).Process(g, p, p.Hero, null, null);
        new WeaponTask("CS2_106").Process(g, p, p.Hero, null, null);
        Check(p.Opponent.Hero.Weapon != null && p.Hero.Weapon != null, "SW_072 fixture: both heroes have weapons");
        Core2026Proof.Play(g, p, "SW_072");
        Check(p.Opponent.Hero.Weapon == null, "SW_072 destroys the opponent's weapon");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "CS2_106", "SW_072 leaves the controller's weapon alone");

        var none = NewGame(CardClass.MAGE);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "SW_072");
        Check(q.BoardZone.Any(m => m.Card.Id == "SW_072") && q.Opponent.Hero.Weapon == null,
            "SW_072 is a clean no-op when the opponent has no weapon");
    }

    private static void CityArchitect()
    {
        CheckIdentity("SW_076", 6, 4, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_076");
        var walls = p.BoardZone.Where(m => m.Card.Id == "SW_076t").ToArray();
        Check(walls.Length == 2 && walls.All(m => m.AttackDamage == 0 && m.Health == 5 && m.HasTaunt),
            "SW_076 summons two 0/5 Castle Walls with Taunt");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_076"), "SW_076 City Architect enters play");
    }

    private static void GuildTrader()
    {
        CheckIdentity("SW_061", 4, 3, 4);
        Check(Cards.FromId("SW_061")[GameTag.SPELLPOWER] == 2 && Cards.FromId("SW_061").SpellPower == 2,
            "SW_061 grants Spell Damage +2 (corrected numeric tag and Card.SpellPower)");
        Check(Cards.FromId("SW_061")[GameTag.TRADEABLE] == 1, "SW_061 carries the printed Tradeable tag");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_061");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: 6 + 2 Spell Damage
        Check(p.Opponent.Hero.Damage == 8, "SW_061 makes Fireball deal 8 damage (6 + 2 Spell Damage)");
    }

    private static void BattlegroundBattlemaster()
    {
        CheckIdentity("SW_063", 6, 5, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var first = Core2026Proof.Summon(p, "CS2_182");
        var second = Core2026Proof.Summon(p, "CS2_182");
        Check(!first.HasWindfury && !second.HasWindfury, "SW_063 fixture: no Windfury before the Battlemaster is played");
        Core2026Proof.Play(g, p, "SW_063");
        g.DeathProcessingAndAuraUpdate();
        var master = p.BoardZone.Single(m => m.Card.Id == "SW_063");
        int pos = master.ZonePosition;
        var adjacent = p.BoardZone.Where(m => m != master && Math.Abs(m.ZonePosition - pos) == 1).ToArray();
        var far = p.BoardZone.Where(m => m != master && Math.Abs(m.ZonePosition - pos) != 1).ToArray();
        Check(adjacent.Length == 1 && adjacent[0].HasWindfury, "SW_063 gives its adjacent minion Windfury");
        Check(far.Length == 1 && !far[0].HasWindfury, "SW_063 does not give Windfury to a non-adjacent minion");
        Check(!master.HasWindfury, "SW_063 does not give itself Windfury");
        Core2026Proof.Kill(g, adjacent[0]);
        Check(far[0].HasWindfury, "SW_063 gives Windfury to the minion that becomes adjacent after a death");
        Core2026Proof.Kill(g, master);
        Check(!far[0].HasWindfury, "Windfury ends when SW_063 leaves play");
    }

    private static void BloodboundImp()
    {
        CheckIdentity("SW_084", 2, 2, 5);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_084");
        var imp = p.BoardZone.Single(m => m.Card.Id == "SW_084");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, imp, enemy);
        Check(p.Hero.Damage == 2, "SW_084 deals 2 damage to your hero whenever it attacks");
        Check(imp.Damage == 4 && enemy.Damage == 2, "SW_084 still deals its combat damage normally");

        var hero = NewGame(CardClass.WARLOCK);
        var q = hero.Player1;
        Core2026Proof.Play(hero, q, "SW_084");
        var imp2 = q.BoardZone.Single(m => m.Card.Id == "SW_084");
        Core2026Proof.Attack(hero, imp2, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 2 && q.Hero.Damage == 2, "SW_084 attacking the enemy hero also damages your own hero by 2");
    }

    private static void ParkPanther()
    {
        CheckIdentity("SW_431", 4, 4, 4);
        Check(Cards.FromId("SW_431")[GameTag.RUSH] == 1, "SW_431 carries the printed Rush tag");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_431");
        var panther = p.BoardZone.Single(m => m.Card.Id == "SW_431");
        Check(panther.IsRush && p.Hero.AttackDamage == 0, "SW_431 enters with Rush and no hero Attack bonus yet");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, panther, enemy);
        Check(p.Hero.AttackDamage == 3, "SW_431 gives your hero +3 Attack this turn when it attacks");
        Check(enemy.Damage == 4, "SW_431 deals its 4 attack damage");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "SW_431 hero Attack bonus expires at end of turn");
    }

    private static void FireSale()
    {
        CheckIdentity("SW_107", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_107")[GameTag.TRADEABLE] == 1, "SW_107 carries the printed Tradeable tag");
        var plain = NewGame(CardClass.MAGE);
        var a = plain.Player1;
        var ownA = Core2026Proof.Summon(a, "CS2_200");
        var foeA = Core2026Proof.Summon(a.Opponent, "CS2_200");
        var wisp = Core2026Proof.Summon(a.Opponent, "CS2_231");
        Core2026Proof.Play(plain, a, "SW_107");
        Check(ownA.Damage == 3 && foeA.Damage == 3, "SW_107 deals 3 damage to all minions");
        Check(wisp.Zone == a.Opponent.GraveyardZone, "SW_107 kills a 1-Health minion");
        Check(a.Hero.Damage == 0 && a.Opponent.Hero.Damage == 0, "SW_107 leaves both heroes untouched");

        var boosted = NewGame(CardClass.MAGE);
        var b = boosted.Player1;
        var own = Core2026Proof.Summon(b, "CS2_200");
        var foe = Core2026Proof.Summon(b.Opponent, "CS2_200");
        Core2026Proof.Play(boosted, b, "SW_061"); // Spell Damage +2
        Core2026Proof.Play(boosted, b, "SW_107");
        Check(own.Damage == 5 && foe.Damage == 5, "SW_107 receives Spell Damage (+2): 3 + 2 = 5 to all minions");
    }

    // ---------------------------------------------------------------- PALADIN

    private static void CityTax()
    {
        CheckIdentity("SW_046", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_046")[GameTag.TRADEABLE] == 1 && Cards.FromId("SW_046")[GameTag.LIFESTEAL] == 1,
            "SW_046 carries the printed Tradeable and Lifesteal tags");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var enemy1 = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var enemy2 = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var friend = Core2026Proof.Summon(p, "CS2_182");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "SW_046");
        Check(enemy1.Damage == 1 && enemy2.Damage == 1, "SW_046 deals 1 damage to all enemy minions");
        Check(friend.Damage == 0, "SW_046 leaves friendly minions untouched");
        Check(p.Opponent.Hero.Damage == 0, "SW_046 leaves the enemy hero untouched");
        Check(p.Hero.Damage == 3, "SW_046 Lifesteal restores 2 Health (2 enemy minions damaged), hero Damage 5 -> 3");
    }

    private static void RoyalLibrarian()
    {
        CheckIdentity("SW_066", 4, 4, 4);
        Check(Cards.FromId("SW_066")[GameTag.TRADEABLE] == 1, "SW_066 carries the printed Tradeable tag");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var wall = Core2026Proof.Summon(p.Opponent, "SW_076t"); // 0/5 Taunt
        Check(wall.HasTaunt, "SW_066 fixture: target has Taunt");
        Core2026Proof.Play(g, p, "SW_066", wall);
        Check(wall.Zone == p.Opponent.BoardZone && !wall.HasTaunt, "SW_066 Battlecry silences the target minion, removing Taunt");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_066"), "SW_066 Royal Librarian enters play");
        Check(Cards.FromId("SW_066").PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && Cards.FromId("SW_066").PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "SW_066 requires a minion target");

        var negative = NewGame(CardClass.MAGE);
        var q = negative.Player1;
        var blob = Core2026Proof.Summon(q.Opponent, "SW_006"); // 3/3 undamaged minion
        Core2026Proof.Play(negative, q, "SW_066", blob);
        Check(blob.Zone == q.Opponent.BoardZone && blob.AttackDamage == 3 && blob.Health == 3,
            "SW_066 silence leaves an already-vanilla minion's stats unchanged");
    }

    // ---------------------------------------------------------------- PRIEST

    private static void Psyfiend()
    {
        CheckIdentity("SW_445", 3, 3, 4);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_445");
        var fiend = p.BoardZone.Single(m => m.Card.Id == "SW_445");
        Core2026Proof.Play(g, p, "DS1_233"); // Mind Blast: Shadow spell, 5 damage to the enemy hero
        Check(p.Opponent.Hero.Damage == 7, "SW_445 adds 2 damage to the enemy hero after a Shadow spell (5 + 2 = 7)");
        Check(p.Hero.Damage == 2, "SW_445 deals 2 damage to the friendly hero too");
        Core2026Proof.Play(g, p, "CS2_004", fiend); // Power Word: Shield: Holy spell, +2 Health and draw a card
        Check(p.Opponent.Hero.Damage == 7 && p.Hero.Damage == 2, "SW_445 ignores a non-Shadow spell");
        Check(fiend.Health == 6, "SW_445 fixture: Power Word: Shield raised the Psyfiend to 6 Health");
        Check(Cards.FromId("DS1_233")[GameTag.SPELL_SCHOOL] == 6 && Cards.FromId("CS2_004")[GameTag.SPELL_SCHOOL] == 5,
            "SW_445 fixture: Mind Blast is Shadow, Power Word: Shield is Holy");
    }

    // ---------------------------------------------------------------- MAGE

    private static void SanctumChandler()
    {
        CheckIdentity("SW_111", 5, 4, 5);
        var g = NewGame(CardClass.MAGE, Deck("CS2_024"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_111");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_111"), "SW_111 Sanctum Chandler enters play");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: Frost spell
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deckBefore, "SW_111 does not draw after a Frost spell");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: Fire spell
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_024" && p.DeckZone.Count == deckBefore - 1,
            "SW_111 draws a spell after a Fire spell");
    }

    // ---------------------------------------------------------------- WARRIOR

    private static void StormwindFreebooter()
    {
        CheckIdentity("SW_093", 3, 3, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Check(p.Hero.AttackDamage == 0, "SW_093 fixture: hero has 0 Attack before playing the Freebooter");
        Core2026Proof.Play(g, p, "SW_093");
        Check(p.Hero.AttackDamage == 2, "SW_093 gives your hero +2 Attack this turn");
        Check(p.Hero.Weapon == null, "SW_093 does not equip a weapon");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "SW_093 hero Attack bonus expires at end of turn");
    }

    private static void CanalSlogger()
    {
        CheckIdentity("SW_033", 4, 6, 4);
        var card = Cards.FromId("SW_033");
        Check(card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 && card[GameTag.OVERLOAD] == 1 && card.Overload == 1,
            "SW_033 prints Rush, Lifesteal and Overload (1)");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_033");
        var slogger = p.BoardZone.Single(m => m.Card.Id == "SW_033");
        Check(slogger.IsRush && slogger.HasLifeSteal && slogger.AttackDamage == 6 && slogger.Health == 4,
            "SW_033 enters as a 6/4 with Rush and Lifesteal");
        Check(p.OverloadOwed == 1 && p.OverloadThisGame == 1, "SW_033 applies Overload (1) when played");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.OverloadLocked == 1 && p.OverloadOwed == 0, "SW_033 locks 1 Mana Crystal on the controller's next turn");
    }

    // ---------------------------------------------------------------- HUNTER

    private static void RodentNest()
    {
        CheckIdentity("SW_455", 4, 2, 2);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_455");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_455"));
        var rats = p.BoardZone.Where(m => m.Card.Id == "SW_455t").ToArray();
        Check(rats.Length == 5 && rats.All(m => m.AttackDamage == 1 && m.Health == 1),
            "SW_455 Deathrattle summons five 1/1 Rats");
    }

    private static void ImportedTarantula()
    {
        CheckIdentity("SW_463", 5, 4, 5);
        Check(Cards.FromId("SW_463")[GameTag.TRADEABLE] == 1, "SW_463 carries the printed Tradeable tag");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_463");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_463"));
        var spiders = p.BoardZone.Where(m => m.Card.Id == "SW_463t").ToArray();
        Check(spiders.Length == 2 && spiders.All(m => m.AttackDamage == 1 && m.Health == 1 && m.Poisonous && m.IsRush),
            "SW_463 Deathrattle summons two 1/1 Spiders with Poisonous and Rush");
    }

    // ---------------------------------------------------------------- MOUNTS / ENCHANTMENT DEATHRATTLES

    private static void KodoMount()
    {
        CheckIdentity("SW_432", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_432", yeti);
        Check(yeti.AttackDamage == 8 && yeti.Health == 7 && yeti.IsRush,
            "SW_432 grants +4/+2 and Rush (4/5 Yeti -> 8/7)");
        Check(Cards.FromId("SW_432").PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET), "SW_432 requires a minion target");
        Core2026Proof.Kill(g, yeti);
        var kodo = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_432t");
        Check(kodo != null && kodo.AttackDamage == 4 && kodo.Health == 2 && kodo.IsRush,
            "SW_432 Deathrattle summons Guff's Kodo 4/2 with Rush when the mounted minion dies");
    }

    private static void Composting()
    {
        CheckIdentity("SW_437", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var friend1 = Core2026Proof.Summon(p, "CS2_182");
        var friend2 = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "SW_437");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Kill(g, enemy);
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deckBefore, "SW_437 only gives Deathrattle to your minions");
        Core2026Proof.Kill(g, friend1);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deckBefore - 1,
            "SW_437 gives a friendly minion 'Deathrattle: Draw a card.'");
        Core2026Proof.Kill(g, friend2);
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2,
            "SW_437 applies to every friendly minion present at resolution");
    }

    private static void NobleMount()
    {
        CheckIdentity("SW_316", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_316", yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6 && yeti.HasDivineShield,
            "SW_316 grants +1/+1 and Divine Shield (4/5 Yeti -> 5/6 with Divine Shield)");
        Core2026Proof.Kill(g, yeti);
        var horse = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_316t");
        Check(horse != null && horse.AttackDamage == 1 && horse.Health == 1 && horse.HasDivineShield,
            "SW_316 Deathrattle summons Cariel's Warhorse 1/1 with Divine Shield");
    }

    private static void ElekkMount()
    {
        CheckIdentity("SW_443", 7, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_443", yeti);
        Check(yeti.AttackDamage == 8 && yeti.Health == 12 && yeti.HasTaunt,
            "SW_443 grants +4/+7 and Taunt (4/5 Yeti -> 8/12 with Taunt)");
        Core2026Proof.Kill(g, yeti);
        var elekk = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_443t");
        Check(elekk != null && elekk.AttackDamage == 4 && elekk.Health == 7 && elekk.HasTaunt,
            "SW_443 Deathrattle summons Xyrella's Elekk 4/7 with Taunt");
    }

    private static void RammingMount()
    {
        CheckIdentity("SW_458", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "SW_458", yeti);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7 && yeti[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            "SW_458 grants +2/+2 and Immune while attacking (4/5 Yeti -> 6/7)");
        Core2026Proof.Attack(g, yeti, enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "SW_458 mounted minion still deals its 6 attack damage");
        Check(yeti.Damage == 0 && yeti.Zone == p.BoardZone, "SW_458 mounted minion takes no retaliation damage while attacking");
        Core2026Proof.Kill(g, yeti);
        var ram = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_458t");
        Check(ram != null && ram.AttackDamage == 2 && ram.Health == 2 && ram[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            "SW_458 Deathrattle summons Tavish's Ram 2/2 with Immune while attacking");
    }

    // ---------------------------------------------------------------- DEMON HUNTER / SHAMAN / WARRIOR TOKENS

    private static void CookieTheCook()
    {
        CheckIdentity("DED_522", 3, 2, 3);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Check(Cards.FromId("DED_522")[GameTag.LIFESTEAL] == 1, "DED_522 prints Lifesteal");
        Core2026Proof.Play(g, p, "DED_522");
        var cookie = p.BoardZone.Single(m => m.Card.Id == "DED_522");
        Check(cookie.HasLifeSteal && p.Hero.Weapon == null, "DED_522 enters with Lifesteal and does not equip yet");
        Core2026Proof.Kill(g, cookie);
        var rod = p.Hero.Weapon;
        Check(rod != null && rod.Card.Id == "DED_522t" && rod.AttackDamage == 2 && rod.Durability == 3 && rod[GameTag.LIFESTEAL] == 1,
            "DED_522 Deathrattle equips Cookie's Stirring Rod 2/3 with Lifesteal");
    }

    private static void DefiasCannoneer()
    {
        CheckIdentity("DED_519", 3, 3, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe 3/2
        Core2026Proof.Play(g, p, "DED_519");
        Check(p.BoardZone.Any(m => m.Card.Id == "DED_519") && p.Hero.Weapon != null,
            "DED_519 fixture: Defias Cannoneer in play and hero has a weapon");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "DED_519 fixture: hero attack accepted");
        Check(p.Opponent.Hero.Damage == 7,
            "DED_519 deals 2 damage to a random enemy twice after the hero attacks (3 weapon + 4 = 7 to the only enemy)");
        Check(p.BoardZone.Any(m => m.Card.Id == "DED_519") && p.Hero.Weapon.Durability == 1,
            "DED_519 itself is not damaged and the weapon loses 1 Durability");
    }

    // ---------------------------------------------------------------- SECOND SLICE

    private static void LoanShark()
    {
        CheckIdentity("SW_434", 3, 3, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_434");
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Card.Id == "GAME_005",
            "SW_434 Battlecry gives the opponent a Coin");
        Check(p.HandZone.Count == 0, "SW_434 Battlecry gives no Coin to the controller");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_434"));
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "GAME_005"),
            "SW_434 Deathrattle gives the controller two Coins");
        Check(p.Opponent.HandZone.Count == 1, "SW_434 Deathrattle does not give the opponent more Coins");
    }

    private static void ShadyBartender()
    {
        CheckIdentity("SW_086", 5, 4, 4);
        Check(Cards.FromId("SW_086")[GameTag.TRADEABLE] == 1, "SW_086 carries the printed Tradeable tag");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var demon = Core2026Proof.Summon(p, "SW_084"); // 2/5 Warlock Demon
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyDemon = Core2026Proof.Summon(p.Opponent, "SW_084");
        Core2026Proof.Play(g, p, "SW_086");
        var bartender = p.BoardZone.Single(m => m.Card.Id == "SW_086");
        Check(demon.AttackDamage == 4 && demon.Health == 7, "SW_086 gives your Demons +2/+2");
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "SW_086 leaves non-Demon friendly minions untouched");
        Check(enemyDemon.AttackDamage == 2 && enemyDemon.Health == 5, "SW_086 leaves enemy Demons untouched");
        Check(bartender.AttackDamage == 4 && bartender.Health == 4, "SW_086 does not buff itself (not a Demon)");
    }

    private static void EntitledCustomer()
    {
        CheckIdentity("SW_089", 6, 3, 2);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        ToHand(p, "CS2_182");
        ToHand(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_089");
        var customer = p.BoardZone.Single(m => m.Card.Id == "SW_089");
        Check(p.HandZone.Count == 2, "SW_089 fixture: two cards remain in hand at resolution");
        Check(friend.Damage == 2 && enemy.Damage == 2,
            "SW_089 deals damage equal to your hand size (2) to all other minions");
        Check(customer.Damage == 0 && customer.AttackDamage == 3 && customer.Health == 2,
            "SW_089 does not damage itself");
    }

    private static void TouchOfTheNathrezim()
    {
        CheckIdentity("SW_090", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "SW_090", yeti);
        Check(yeti.Damage == 2 && yeti.Zone == p.Opponent.BoardZone, "SW_090 deals 2 damage to the target minion");
        Check(p.Hero.Damage == 5, "SW_090 does not restore Health when the target survives");
        Core2026Proof.Play(g, p, "SW_090", wisp);
        Check(wisp.Zone == p.Opponent.GraveyardZone, "SW_090 second cast kills the 1-Health minion");
        Check(p.Hero.Damage == 2, "SW_090 restores 3 Health to your hero when the target dies (5 -> 2)");
    }

    private static void Anetheron()
    {
        CheckIdentity("SW_092", 6, 8, 6);
        var full = NewGame(CardClass.WARLOCK);
        var p = full.Player1;
        for (int i = 0; i < 9; i++) ToHand(p, "CS2_182");
        var an = ToHand(p, "SW_092");
        full.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 10 && p.HandZone.IsFull, "SW_092 fixture: hand is full (10 cards)");
        Check(an.Cost == 1, "SW_092 costs (1) while your hand is full, actual=" + an.Cost);

        var notFull = NewGame(CardClass.WARLOCK);
        var q = notFull.Player1;
        for (int i = 0; i < 8; i++) ToHand(q, "CS2_182");
        var an2 = ToHand(q, "SW_092");
        notFull.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Count == 9 && an2.Cost == 6,
            "SW_092 keeps its printed cost 6 when the hand is not full, actual=" + an2.Cost);
    }

    private static void GoldshireGnoll()
    {
        CheckIdentity("SW_062", 10, 5, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var gnoll = ToHand(p, "SW_062");
        g.DeathProcessingAndAuraUpdate();
        Check(gnoll.Cost == 10, "SW_062 costs 10 with no other cards in hand, actual=" + gnoll.Cost);
        ToHand(p, "CS2_182");
        ToHand(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(gnoll.Cost == 8, "SW_062 costs (1) less for each other card in hand (10 - 2 = 8), actual=" + gnoll.Cost);
    }

    private static void PackageRunner()
    {
        CheckIdentity("SW_057", 3, 5, 6);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_057");
        g.DeathProcessingAndAuraUpdate();
        var runner = p.BoardZone.Single(m => m.Card.Id == "SW_057");
        runner.IsExhausted = false; // fixture: ignore summoning sickness so only CANT_ATTACK is under test
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == runner.Id),
            "SW_057 cannot attack with fewer than 8 cards in hand");
        for (int i = 0; i < 7; i++) ToHand(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == runner.Id),
            "SW_057 still cannot attack with 7 cards in hand");
        ToHand(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 8, "SW_057 fixture: hand now has 8 cards");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == runner.Id),
            "SW_057 can attack with at least 8 cards in hand");
    }

    private static void GraniteForgeborn()
    {
        CheckIdentity("SW_032", 4, 4, 5);
        var g = NewGame(CardClass.SHAMAN, Deck("CS2_033", "CS2_182"));
        var p = g.Player1;
        var handElem = ToHand(p, "CS2_033"); // Water Elemental, cost 4
        var handYeti = ToHand(p, "CS2_182");
        Check(handElem.Cost == 4 && handYeti.Cost == 4, "SW_032 fixture: hand cards start at printed cost 4");
        Core2026Proof.Play(g, p, "SW_032");
        Check(handElem.Cost == 3, "SW_032 reduces an Elemental in hand by (1)");
        Check(handYeti.Cost == 4, "SW_032 leaves a non-Elemental in hand at cost 4");
        var deckElems = p.DeckZone.Where(c => c.Card.Id == "CS2_033").ToArray();
        var deckYetis = p.DeckZone.Where(c => c.Card.Id == "CS2_182").ToArray();
        Check(deckElems.Length > 0 && deckElems.All(c => c.Cost == 3), "SW_032 reduces every Elemental in the deck by (1)");
        Check(deckYetis.Length > 0 && deckYetis.All(c => c.Cost == 4), "SW_032 leaves non-Elemental deck cards at cost 4");
    }

    private static void Florist()
    {
        CheckIdentity("SW_060", 2, 2, 3);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_060");
        var nature = ToHand(p, "SW_422a"); // New Growth: 1-cost Nature spell (school 4)
        var fire = ToHand(p, "CS2_029");
        Check(nature.Cost == 1 && fire.Cost == 4 && Cards.FromId("SW_422a")[GameTag.SPELL_SCHOOL] == 4,
            "SW_060 fixture: Nature spell cost 1 and Fire spell cost 4");
        Core2026Proof.End(g);
        Check(nature.Cost == 0, "SW_060 reduces a Nature spell in hand by (1), actual=" + nature.Cost);
        Check(fire.Cost == 4, "SW_060 leaves a non-Nature spell at cost 4");
    }

    private static void TwoFacedInvestor()
    {
        CheckIdentity("SW_036", 3, 2, 4);
        var costs = new HashSet<int>();
        for (int seed = 1; seed <= 12; seed++)
        {
            var g = NewGame(CardClass.MAGE, seed: seed);
            var p = g.Player1;
            Core2026Proof.Play(g, p, "SW_036");
            var yeti = ToHand(p, "CS2_182"); // only card in hand, printed cost 4
            Core2026Proof.End(g);
            Check(yeti.Cost == 3 || yeti.Cost == 5, "SW_036 changes the hand card's cost by 1 (seed " + seed + "): " + yeti.Cost);
            costs.Add(yeti.Cost);
        }
        Check(costs.Contains(3) && costs.Contains(5), "SW_036 both reduces and increases across seeds: " + string.Join(",", costs));
        var empty = NewGame(CardClass.MAGE);
        var q = empty.Player1;
        Core2026Proof.Play(empty, q, "SW_036");
        Core2026Proof.End(empty);
        Check(q.HandZone.Count == 0, "SW_036 does nothing with an empty hand");
    }

    private static void AllianceBannerman()
    {
        CheckIdentity("SW_315", 3, 2, 2);
        var g = NewGame(CardClass.PALADIN, Deck("CS2_182"));
        var p = g.Player1;
        var spell = ToHand(p, "CS2_029");
        var oldMinion = ToHand(p, "CS2_182");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "SW_315");
        var handMinions = p.HandZone.OfType<Minion>().ToArray();
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == deckBefore - 1,
            "SW_315 draws one minion from the deck (hand: spell + old minion + drawn minion)");
        Check(handMinions.Length == 2 && handMinions.All(m => m.Card.Id == "CS2_182" && m.AttackDamage == 5 && m.Health == 6),
            "SW_315 gives +1/+1 to every minion in your hand, including the drawn one");
        Check(spell is Spell && spell.Cost == 4 && ((Minion)oldMinion).AttackDamage == 5,
            "SW_315 leaves a spell in hand untouched while the old minion is buffed");
    }

    private static void CatacombGuard()
    {
        CheckIdentity("SW_317", 3, 1, 4);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        p.Hero.Damage = 5;
        Core2026Proof.Play(g, p, "SW_317", enemy);
        var guard = p.BoardZone.Single(m => m.Card.Id == "SW_317");
        Check(enemy.Damage == 1, "SW_317 deals damage equal to its Attack (1) to an enemy minion");
        Check(guard.HasLifeSteal && p.Hero.Damage == 4, "SW_317 Lifesteal restores 1 Health to your hero (5 -> 4)");
    }

    private static void RatsOfExtraordinarySize()
    {
        CheckIdentity("SW_320", 6, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        for (int i = 0; i < 5; i++) Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_320");
        var boardRats = p.BoardZone.Where(m => m.Card.Id == "SW_455t").ToArray();
        Check(p.BoardZone.Count == 7 && boardRats.Length == 2 && boardRats.All(m => m.AttackDamage == 1 && m.Health == 1),
            "SW_320 summons two 1/1 Rats into the two free board slots");
        var handRats = p.HandZone.OfType<Minion>().Where(m => m.Card.Id == "SW_455t").ToArray();
        Check(p.HandZone.Count == 5 && handRats.Length == 5,
            "SW_320 sends the five Rats that cannot fit to your hand");
        Check(handRats.All(m => m.AttackDamage == 5 && m.Health == 5
                && (m.AppliedEnchantments?.Count(e => e.Card.Id == "SW_320e") ?? 0) == 1),
            "SW_320 hand Rats receive +4/+4 (1/1 -> 5/5)");
    }

    private static void TinyToys()
    {
        CheckIdentity("SW_034", 6, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_034");
        var toys = p.BoardZone.Interactable;
        Check(toys.Length == 4, "SW_034 summons four minions");
        Check(toys.All(m => m.Card.Cost == 5), "SW_034 summons 5-Cost minions only");
        Check(toys.All(m => m.AttackDamage == 2 && m.Health == 2),
            "SW_034 makes all four summoned minions 2/2: " + string.Join(",", toys.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health)));
        Check(toys.All(m => (m.AppliedEnchantments?.Count(e => e.Card.Id == "SW_034e") ?? 0) == 1),
            "SW_034 each summoned minion carries one SW_034e 2/2 enchantment");
    }

    private static void Si7Operative()
    {
        CheckIdentity("SW_413", 3, 2, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_413");
        var op = p.BoardZone.Single(m => m.Card.Id == "SW_413");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Check(op.IsRush && !op.HasStealth, "SW_413 enters with Rush and no Stealth");
        op.IsExhausted = false;
        var first = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == op.Id && t.Target?.Id == enemy.Id);
        Check(first != null, "SW_413 option to attack the enemy minion exists");
        Check(g.Process(first), "SW_413 attack on enemy minion accepted");
        Check(op.HasStealth, "SW_413 gains Stealth after attacking a minion");
        var h = NewGame(CardClass.ROGUE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_413");
        var op2 = q.BoardZone.Single(m => m.Card.Id == "SW_413");
        Core2026Proof.End(h);
        Core2026Proof.End(h); // back to the controller's next turn: Rush no longer restricts the hero target
        op2.IsExhausted = false;
        var second = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == op2.Id && t.Target?.Id == q.Opponent.Hero.Id);
        Check(second != null, "SW_413 option to attack the enemy hero exists");
        Check(h.Process(second), "SW_413 attack on enemy hero accepted");
        Check(!op2.HasStealth, "SW_413 does not gain Stealth after attacking a hero");
    }

    private static void Si7Informant()
    {
        CheckIdentity("SW_411", 4, 3, 3);
        var plain = NewGame(CardClass.ROGUE);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "SW_411");
        Check(a.BoardZone.Single(m => m.Card.Id == "SW_411").AttackDamage == 3,
            "SW_411 is a 3/3 with no prior SI:7 plays");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_412", p.Opponent.Hero); // SI:7 Extortion, SI:7 tag 1678
        Core2026Proof.Play(g, p, "SW_411");
        var informant = p.BoardZone.Single(m => m.Card.Id == "SW_411");
        Check(informant.AttackDamage == 4 && informant.Health == 4,
            "SW_411 gains +1/+1 for one other SI:7 card played this game");
    }

    private static void StormwindPiper()
    {
        CheckIdentity("SW_459", 3, 1, 6);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_459");
        var piper = p.BoardZone.Single(m => m.Card.Id == "SW_459");
        var beast = Core2026Proof.Summon(p, "CS2_172"); // Bloodfen Raptor 3/2 Beast
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        Check(beast.Card.IsRace(Race.BEAST), "SW_459 fixture: Bloodfen Raptor is a Beast");
        Core2026Proof.Attack(g, piper, p.Opponent.Hero);
        Check(beast.AttackDamage == 4 && beast.Health == 3, "SW_459 gives your Beasts +1/+1 after this minion attacks");
        Check(wisp.AttackDamage == 1 && wisp.Health == 1, "SW_459 leaves non-Beast minions untouched");
        Check(piper.AttackDamage == 1 && piper.Health == 6, "SW_459 (not a Beast) does not buff itself");
    }

    private static void DefiasBlastfisher()
    {
        CheckIdentity("DED_007", 5, 3, 2);
        var solo = NewGame(CardClass.HUNTER);
        var a = solo.Player1;
        Core2026Proof.Play(solo, a, "DED_007");
        Check(a.Opponent.Hero.Damage == 2, "DED_007 deals 2 to a random enemy once with no Beasts");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Summon(p, "CS2_172"); // Bloodfen Raptor, Beast
        Core2026Proof.Summon(p, "CS2_172");
        Core2026Proof.Play(g, p, "DED_007");
        Check(p.Opponent.Hero.Damage == 6,
            "DED_007 repeats for each of your Beasts (1 + 2 = 3 hits = 6 damage to the only enemy)");
    }

    private static void ManTheCannons()
    {
        CheckIdentity("DED_518", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        var otherEnemy = Core2026Proof.Summon(p.Opponent, "CS2_200");
        var friend = Core2026Proof.Summon(p, "CS2_200");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        Core2026Proof.Play(g, p, "DED_518", target);
        Check(target.Damage == 3, "DED_518 deals 3 damage to the chosen minion (not 4)");
        Check(otherEnemy.Damage == 1 && friend.Damage == 1, "DED_518 deals 1 damage to all other minions");
        Check(wisp.Zone == p.Opponent.GraveyardZone, "DED_518's 1 area damage kills a 1-Health minion");
    }

    private static void MaddestBomber()
    {
        CheckIdentity("DED_521", 8, 9, 8);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DED_521");
        var bomber = p.BoardZone.Single(m => m.Card.Id == "DED_521");
        Check(bomber.Damage == 0, "DED_521 does not damage itself");
        Check(p.Hero.Damage + p.Opponent.Hero.Damage == 12,
            "DED_521 deals 12 damage randomly split among all other characters (only both heroes here): "
            + p.Hero.Damage + "+" + p.Opponent.Hero.Damage);
    }

    private static void CrowsNestLookout()
    {
        CheckIdentity("DED_507", 3, 2, 2);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p.Opponent, "CS2_200");
        var middle = Core2026Proof.Summon(p.Opponent, "CS2_200");
        var right = Core2026Proof.Summon(p.Opponent, "CS2_200");
        Core2026Proof.Play(g, p, "DED_507");
        Check(left.Damage == 2 && right.Damage == 2, "DED_507 deals 2 damage to the left-most and right-most enemy minions");
        Check(middle.Damage == 0, "DED_507 leaves the middle enemy minion untouched");
        var single = NewGame(CardClass.DEMONHUNTER);
        var q = single.Player1;
        var wisp = Core2026Proof.Summon(q.Opponent, "CS2_231");
        Core2026Proof.Play(single, q, "DED_507");
        Check(wisp.Zone == q.Opponent.GraveyardZone && q.Opponent.BoardZone.Count == 0,
            "DED_507 kills the lone 1-Health enemy (second hit fizzles after it dies)");
    }

    private static void Multicaster()
    {
        CheckIdentity("DED_524", 4, 3, 4);
        var g = NewGame(CardClass.MAGE, Deck("CS2_182"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fire
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frost
        Core2026Proof.Play(g, p, "CS2_025"); // Arcane Explosion
        int deckBefore = p.DeckZone.Count;
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "DED_524");
        Check(p.HandZone.Count == handBefore + 3 && p.DeckZone.Count == deckBefore - 3,
            "DED_524 draws one card for each of the three different spell schools cast this game");
        var two = NewGame(CardClass.MAGE, Deck("CS2_182"));
        var q = two.Player1;
        Core2026Proof.Play(two, q, "CS2_029", q.Opponent.Hero);
        Core2026Proof.Play(two, q, "CS2_029", q.Opponent.Hero);
        int deck2 = q.DeckZone.Count;
        int hand2 = q.HandZone.Count;
        Core2026Proof.Play(two, q, "DED_524");
        Check(q.HandZone.Count == hand2 + 1 && q.DeckZone.Count == deck2 - 1,
            "DED_524 counts distinct spell schools only (two Fire spells draw one card)");
    }

    // ---------------------------------------------------------------- THIRD SLICE (ROUND 6)

    private static void PersistentPeddler()
    {
        CheckIdentity("SW_042", 4, 4, 3);
        Check(Cards.FromId("SW_042")[GameTag.TRADEABLE] == 1, "SW_042 carries the printed Tradeable tag");
        var g = NewGame(CardClass.DEMONHUNTER, Deck("SW_042"));
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "SW_042");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_042"));
        Check(p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_042") != null,
            "SW_042 Deathrattle summons a Persistent Peddler from the deck");
        Check(p.DeckZone.Count == deckBefore - 1, "SW_042 pulls the Peddler out of the deck");

        var none = NewGame(CardClass.DEMONHUNTER, Deck("CS2_182"));
        var q = none.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(none, q, "SW_042");
        Core2026Proof.Kill(none, q.BoardZone.Single(m => m.Card.Id == "SW_042"));
        Check(q.BoardZone.Count == 0 && q.DeckZone.Count == all, "SW_042 does nothing when no Peddler is in the deck");
    }

    private static void Metamorfin()
    {
        CheckIdentity("SW_451", 1, 1, 2);
        var plain = NewGame(CardClass.DEMONHUNTER);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "SW_451");
        var plainFin = a.BoardZone.Single(m => m.Card.Id == "SW_451");
        Check(plainFin.AttackDamage == 1 && plainFin.Health == 2 && plainFin.HasTaunt,
            "SW_451 enters as a 1/2 Taunt without a Fel spell");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Check(Cards.FromId("SW_040")[GameTag.SPELL_SCHOOL] == 7, "SW_451 fixture: SW_040 Fel Barrage is a Fel spell");
        Core2026Proof.Play(g, p, "SW_040");
        Core2026Proof.Play(g, p, "SW_451");
        var felFin = p.BoardZone.Single(m => m.Card.Id == "SW_451");
        Check(felFin.AttackDamage == 3 && felFin.Health == 4 && felFin.HasTaunt,
            "SW_451 gains +2/+2 after a Fel spell was cast this turn");

        var nonFel = NewGame(CardClass.DEMONHUNTER);
        var b = nonFel.Player1;
        Core2026Proof.Play(nonFel, b, "CS2_024", b.Opponent.Hero); // Frostbolt: Frost, not Fel
        Core2026Proof.Play(nonFel, b, "SW_451");
        var frostFin = b.BoardZone.Single(m => m.Card.Id == "SW_451");
        Check(frostFin.AttackDamage == 1 && frostFin.Health == 2,
            "SW_451 does not trigger from a non-Fel spell cast this turn");
    }

    private static void ChaosLeech()
    {
        CheckIdentity("SW_452", 3, 0, 0, CardType.SPELL);
        var card = Cards.FromId("SW_452");
        Check(card[GameTag.LIFESTEAL] == 1 && card[GameTag.SPELL_SCHOOL] == 7, "SW_452 prints Lifesteal and is a Fel spell");

        // Outcast active: played from the right edge of the hand -> 5 damage, Lifesteal heals 5.
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        p.Hero.Damage = 5;
        ToHand(p, "CS2_182");
        var leech = ToHand(p, "SW_452");
        Check(leech.ZonePosition == p.HandZone.Count - 1, "SW_452 fixture: Chaos Leech at the right hand edge");
        Core2026Proof.PlayEntity(g, p, leech, enemy);
        Check(enemy.Damage == 5, "SW_452 Outcast deals 5 damage to the target minion");
        Check(p.Hero.Damage == 0, "SW_452 Lifesteal restores 5 Health to your hero (5 -> 0)");

        // No Outcast: played from the middle of three hand cards -> 3 damage, Lifesteal heals 3.
        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        q.Hero.Damage = 5;
        ToHand(q, "CS2_182");
        var leech2 = ToHand(q, "SW_452");
        ToHand(q, "CS2_171");
        Check(leech2.ZonePosition == 1 && q.HandZone.Count == 3, "SW_452 fixture: Chaos Leech in the middle of the hand");
        Core2026Proof.PlayEntity(h, q, leech2, enemy2);
        Check(enemy2.Damage == 3, "SW_452 deals 3 damage when not played from a hand edge");
        Check(q.Hero.Damage == 2, "SW_452 Lifesteal restores 3 Health to your hero (5 -> 2)");
    }

    private static void Lothar()
    {
        CheckIdentity("SW_024", 7, 7, 7);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "SW_024");
        Core2026Proof.End(g);
        var lothar = p.BoardZone.Single(m => m.Card.Id == "SW_024");
        Check(yeti.Zone == p.Opponent.GraveyardZone, "SW_024 attacks and kills the only enemy minion at end of turn");
        Check(lothar.AttackDamage == 10 && lothar.Damage == 4 && lothar.Health == 6,
            "SW_024 gains +3/+3 when the defender dies (7/7 -> 10/10 with 4 damage taken)");

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        var big = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Generic.AddEnchantmentBlock(h, Cards.FromId("SW_071e"), q.Hero, big); // +2/+4 Taunt -> 6/9
        Core2026Proof.Play(h, q, "SW_024");
        Core2026Proof.End(h);
        var lothar2 = q.BoardZone.Single(m => m.Card.Id == "SW_024");
        Check(big.Zone == q.Opponent.BoardZone && big.Damage == 7,
            "SW_024 still attacks a random enemy minion that survives");
        Check(lothar2.AttackDamage == 7 && lothar2.Damage == 6 && lothar2.Health == 1,
            "SW_024 does not gain +3/+3 when the defender survives (takes 6 retaliation damage)");

        var e = NewGame(CardClass.WARRIOR);
        var r = e.Player1;
        Core2026Proof.Play(e, r, "SW_024");
        Core2026Proof.End(e);
        var idle = r.BoardZone.Single(m => m.Card.Id == "SW_024");
        Check(idle.AttackDamage == 7 && idle.Damage == 0, "SW_024 does nothing when the opponent has no minions");
    }

    private static void AuctionhouseGavel()
    {
        CheckIdentity("SW_025", 2, 2, 2, CardType.WEAPON);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_025");
        var battlecry = ToHand(p, "SW_071"); // Lion's Guard: Battlecry minion, cost 5
        var vanilla = ToHand(p, "CS2_182");  // non-Battlecry, cost 4
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_025" && p.Hero.Weapon.AttackDamage == 2,
            "SW_025 equips as a 2/2 weapon");
        Check(battlecry.Cost == 5 && vanilla.Cost == 4, "SW_025 fixture: Battlecry minion 5, vanilla minion 4");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "SW_025 fixture: hero attack accepted");
        Check(battlecry.Cost == 4, "SW_025 reduces a Battlecry minion in hand by (1) after the hero attacks");
        Check(vanilla.Cost == 4, "SW_025 leaves a non-Battlecry card in hand untouched");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 1, "SW_025 loses 1 Durability on the hero attack");
    }

    private static void SpiritAlpha()
    {
        CheckIdentity("SW_026", 4, 2, 5);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_026");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_026"), "SW_026 Spirit Alpha enters play");
        Core2026Proof.Play(g, p, "SW_033"); // Canal Slogger: Overload (1)
        var wolves = p.BoardZone.Where(m => m.Card.Id == "EX1_tk11").ToArray();
        Check(wolves.Length == 1 && wolves[0].AttackDamage == 2 && wolves[0].Health == 3 && wolves[0].HasTaunt,
            "SW_026 summons a 2/3 Spirit Wolf with Taunt after an Overload card is played");
        Core2026Proof.Play(g, p, "CS2_182"); // no Overload
        Check(p.BoardZone.Count(m => m.Card.Id == "EX1_tk11") == 1,
            "SW_026 ignores a played card without Overload");
    }

    private static void CorneliusRoame()
    {
        CheckIdentity("SW_080", 6, 4, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_080");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_080") && p.HandZone.Count == 0, "SW_080 Cornelius Roame enters play");
        int deck0 = p.DeckZone.Count;
        Core2026Proof.End(g); // end of p's turn + start of opponent's turn
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deck0 - 2,
            "SW_080 draws at the end of your turn and at the start of the opponent's turn");
        Core2026Proof.End(g); // end of opponent's turn + start of p's turn (normal draw + Cornelius draw)
        Check(p.HandZone.Count == 5 && p.DeckZone.Count == deck0 - 5,
            "SW_080 draws at the end of the opponent's turn and at the start of your turn (plus the normal turn draw)");
    }

    private static void CounterfeitBlade()
    {
        CheckIdentity("SW_310", 4, 4, 2, CardType.WEAPON);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_006"); // Stubborn Suspect: Deathrattle
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_006"));
        Core2026Proof.Play(g, p, "SW_310");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "SW_006",
            "SW_310 Battlecry adds a copy of a friendly Deathrattle minion that died this game");

        var h = NewGame(CardClass.ROGUE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_006");
        Core2026Proof.Play(h, q, "SW_042");
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "SW_042"));
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "SW_006"));
        Core2026Proof.Play(h, q, "SW_310");
        Check(q.HandZone.Count == 1 && (q.HandZone[0].Card.Id == "SW_006" || q.HandZone[0].Card.Id == "SW_042"),
            "SW_310 copies one random friendly Deathrattle minion from the two that died: "
            + (q.HandZone.Count == 1 ? q.HandZone[0].Card.Id : "none"));
    }

    private static void MonstrousParrot()
    {
        CheckIdentity("DED_008", 4, 3, 4);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_455"); // Rodent Nest: Deathrattle
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_455"));
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(g, yeti); // a later non-Deathrattle death must not replace the last Deathrattle minion
        Core2026Proof.Play(g, p, "DED_008");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "SW_455",
            "DED_008 gets a copy of the last friendly Deathrattle minion that died (ignoring a later non-Deathrattle death)");

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_455");
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "SW_455"));
        Core2026Proof.Play(h, q, "SW_006");
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "SW_006"));
        Core2026Proof.Play(h, q, "DED_008");
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "SW_006",
            "DED_008 picks the most recently died friendly Deathrattle minion (SW_006 after SW_455)");
    }

    private static void Hullbreaker()
    {
        CheckIdentity("DED_505", 4, 4, 3);
        var g = NewGame(CardClass.WARLOCK, Deck("CS2_029")); // deck of 4-Cost Fireballs
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DED_505");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029", "DED_505 Battlecry draws a spell");
        Check(p.Hero.Damage == 4, "DED_505 Battlecry deals damage to your hero equal to the drawn spell's Cost (4)");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "DED_505"));
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == "CS2_029") == 2,
            "DED_505 Deathrattle draws another spell");
        Check(p.Hero.Damage == 8, "DED_505 Deathrattle deals 4 more damage to your hero (4 -> 8)");

        var none = NewGame(CardClass.WARLOCK, Deck("CS2_182")); // no spells in deck
        var q = none.Player1;
        Core2026Proof.Play(none, q, "DED_505");
        Check(q.HandZone.Count == 0 && q.Hero.Damage == 0, "DED_505 does nothing when the deck has no spells");
    }

    private static void DeepwaterEvoker()
    {
        CheckIdentity("DED_516", 4, 3, 4);
        var g = NewGame(CardClass.MAGE, Deck("CS2_029")); // deck of 4-Cost Fireballs
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DED_516");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_029", "DED_516 draws a spell");
        Check(p.Hero.Armor == 4, "DED_516 gains Armor equal to the drawn spell's Cost (4)");
        Check(p.Hero.Damage == 0, "DED_516 does not damage the hero");

        var none = NewGame(CardClass.MAGE, Deck("CS2_182")); // no spells in deck
        var q = none.Player1;
        Core2026Proof.Play(none, q, "DED_516");
        Check(q.HandZone.Count == 0 && q.Hero.Armor == 0, "DED_516 does nothing when the deck has no spells");
    }

    private static void GolakkaGlutton()
    {
        CheckIdentity("DED_523", 3, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var beast = Core2026Proof.Summon(p.Opponent, "CS2_172"); // Bloodfen Raptor 3/2 Beast
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "DED_523", beast);
        var glutton = p.BoardZone.Single(m => m.Card.Id == "DED_523");
        Check(beast.Zone == p.Opponent.GraveyardZone, "DED_523 destroys the targeted Beast");
        Check(glutton.AttackDamage == 3 && glutton.Health == 4, "DED_523 gains +1/+1 when it destroys a Beast");
        Check(yeti.Zone == p.Opponent.BoardZone && yeti.Damage == 0, "DED_523 leaves non-Beast minions alone");

        var none = NewGame(CardClass.MAGE);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "DED_523");
        var plain = q.BoardZone.Single(m => m.Card.Id == "DED_523");
        Check(plain.AttackDamage == 2 && plain.Health == 3, "DED_523 stays 2/3 when played without a Beast target");
    }

    private static void Si7Assassin()
    {
        CheckIdentity("SW_417", 7, 4, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var assassin = ToHand(p, "SW_417");
        g.DeathProcessingAndAuraUpdate();
        Check(assassin.Cost == 7, "SW_417 costs 7 with no SI:7 cards played this game, actual=" + assassin.Cost);
        Core2026Proof.Play(g, p, "SW_412", p.Opponent.Hero); // SI:7 Extortion (tag 1678)
        Check(assassin.Cost == 6, "SW_417 costs (1) less after one SI:7 card was played this game, actual=" + assassin.Cost);
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.PlayEntity(g, p, assassin, enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "SW_417 Combo destroys the targeted enemy minion");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_417"), "SW_417 SI:7 Assassin enters play");

        var h = NewGame(CardClass.ROGUE);
        var q = h.Player1;
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(h, q, "SW_417"); // no card played earlier this turn -> no Combo, target not required
        Check(q.BoardZone.Any(m => m.Card.Id == "SW_417") && enemy2.Zone == q.Opponent.BoardZone,
            "SW_417 without Combo can be played untargeted and does not destroy the enemy minion");
    }

    private static void PrismaticJewelKit()
    {
        CheckIdentity("SW_048", 1, 0, 3, CardType.WEAPON);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_048");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_048" && p.Hero.Weapon.Durability == 3,
            "SW_048 equips as a 0/3 weapon");
        var yeti = (Minion)ToHand(p, "CS2_182");
        var spell = ToHand(p, "CS2_029");
        var shielded = Core2026Proof.Summon(p, "SW_316t"); // 1/1 Divine Shield token
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        Check(shielded.HasDivineShield, "SW_048 fixture: friendly minion has Divine Shield");
        Hit(g, wisp, shielded, 1);
        Check(!shielded.HasDivineShield && shielded.Damage == 0,
            "SW_048 fixture: Divine Shield absorbed the 1 damage and was lost");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6,
            "SW_048 gives minions in your hand +1/+1 when a friendly minion loses Divine Shield");
        Check(spell.Cost == 4, "SW_048 leaves spells in hand untouched");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 2, "SW_048 loses 1 Durability when its trigger fires");
    }

    private static void OracleOfElune()
    {
        CheckIdentity("SW_419", 3, 2, 4);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_419");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_419"), "SW_419 Oracle of Elune enters play");
        Core2026Proof.Play(g, p, "CS2_172"); // Bloodfen Raptor, 2-Cost minion
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_172") == 2 && p.BoardZone.Count == 3,
            "SW_419 summons a copy of a friendly 2-Cost minion after it is played");
        Core2026Proof.Play(g, p, "CS2_127"); // Silverback Patriarch, 3-Cost minion
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_127") == 1 && p.BoardZone.Count == 4,
            "SW_419 does not copy a 3-Cost minion");
    }

    private static void HotStreak()
    {
        CheckIdentity("SW_462", 0, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_462");
        var frost = ToHand(p, "CS2_024");
        var fire1 = ToHand(p, "CS2_029");
        var fire2 = ToHand(p, "CS2_029");
        var yeti = ToHand(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(fire1.Cost == 2 && fire2.Cost == 2, "SW_462 reduces Fire spells in hand by (2) (4 -> 2)");
        Check(frost.Cost == 2 && yeti.Cost == 4, "SW_462 leaves non-Fire cards at their printed Cost");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: non-Fire spell
        Check(fire1.Cost == 2 && fire2.Cost == 2, "SW_462 discount is not consumed by a Frost spell");
        Core2026Proof.PlayEntity(g, p, fire1, p.Opponent.Hero); // Fireball consumes the discount
        Check(fire2.Cost == 4, "SW_462 discount is consumed by the next Fire spell, actual=" + fire2.Cost);

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_462");
        var fire = ToHand(q, "CS2_029");
        h.DeathProcessingAndAuraUpdate();
        Check(fire.Cost == 2, "SW_462 fixture: discounted Fireball before end of turn");
        Core2026Proof.End(h);
        Check(fire.Cost == 4, "SW_462 discount expires at end of turn when unused, actual=" + fire.Cost);
    }

    private static void EncumberedPackMule()
    {
        CheckIdentity("SW_306", 2, 2, 3);
        Check(Cards.FromId("SW_306")[GameTag.TAUNT] == 1, "SW_306 prints Taunt");
        var g = NewGame(CardClass.MAGE, Deck("SW_306"));
        var p = g.Player1;
        Check(p.DeckZone.All(c => c.Card.Id == "SW_306"), "SW_306 fixture: deck holds only Encumbered Pack Mules");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.End(g);
        Core2026Proof.End(g); // back to p's turn: normal draw triggers the when-drawn copy
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "SW_306"),
            "SW_306 adds a copy of itself to your hand when drawn (drawn Mule + copy)");
        Check(p.DeckZone.Count == deckBefore - 1, "SW_306 draw removes exactly one card from the deck");
    }

    private static void LionsFrenzy()
    {
        CheckIdentity("SW_454", 3, 0, 2, CardType.WEAPON);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int drawn0 = p.NumCardsDrawnThisTurn; // the engine's turn-start draw (or opening draw) already happened this turn
        Core2026Proof.Play(g, p, "SW_454");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_454" && p.Hero.Weapon.AttackDamage == drawn0,
            "SW_454 equips as a 0/2 weapon whose Attack equals the cards already drawn this turn (" + drawn0 + "), actual="
            + (p.Hero.Weapon?.AttackDamage ?? -1));
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: draw 2 cards
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon.AttackDamage == drawn0 + 2,
            "SW_454 gains +2 Attack after 2 more cards are drawn this turn, actual=" + p.Hero.Weapon.AttackDamage);
        Core2026Proof.Play(g, p, "CS2_023"); // draw 2 more
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon.AttackDamage == drawn0 + 4,
            "SW_454 gains another +2 Attack after 4 more cards drawn this turn, actual=" + p.Hero.Weapon.AttackDamage);
    }

    private static void RemoteControlledGolem()
    {
        CheckIdentity("SW_097", 4, 3, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        Core2026Proof.Play(g, p, "SW_097");
        var golem = p.BoardZone.Single(m => m.Card.Id == "SW_097");
        Hit(g, golem, golem, 1);
        Check(golem.Damage == 1 && golem.Zone == p.BoardZone, "SW_097 survives 1 damage");
        Check(p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Id == "SW_097t"),
            "SW_097 shuffles two Golem Parts into your deck after taking damage");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // p's next turn: draws Golem Parts -> Casts When Drawn summons the Damaged Golem
        var summoned = p.BoardZone.Where(m => m.Card.Id == "skele21").ToArray();
        Check(summoned.Length == 1 && summoned[0].AttackDamage == 2 && summoned[0].Health == 1,
            "SW_097t casts when drawn and summons a 2/1 Damaged Golem");
        Check(p.DeckZone.Count == 1 && p.HandZone.Count == 0,
            "SW_097t leaves the hand when cast and the second Golem Parts remains in the deck");
    }

    private static void MrSmite()
    {
        CheckIdentity("DED_006", 7, 6, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var pirate = Core2026Proof.Summon(p, "CS2_146"); // Southsea Deckhand: Pirate, Charge only while a weapon is equipped
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var enemyPirate = Core2026Proof.Summon(p.Opponent, "CS2_146");
        pirate.IsExhausted = true; // just summoned: only Charge would make it ready
        Check(pirate.Card.IsRace(Race.PIRATE) && !yeti.Card.IsRace(Race.PIRATE), "DED_006 fixture: Pirate and non-Pirate");
        Check(!pirate.HasCharge && !yeti.HasCharge && !enemyPirate.HasCharge, "DED_006 fixture: nobody has Charge before Mr. Smite");
        Core2026Proof.Play(g, p, "DED_006");
        g.DeathProcessingAndAuraUpdate();
        Check(pirate.HasCharge, "DED_006 gives your Pirates Charge");
        Check(!yeti.HasCharge, "DED_006 does not give Charge to non-Pirate friendly minions");
        Check(!enemyPirate.HasCharge, "DED_006 does not give enemy Pirates Charge");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == pirate.Id),
            "DED_006's Charge makes a friendly Pirate able to attack immediately");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "DED_006"));
        Check(!pirate.HasCharge, "DED_006's Charge aura ends when Mr. Smite leaves play");
    }

    // ---------------------------------------------------------------- FOURTH SLICE (ROUND 6)

    private static void Ignite()
    {
        CheckIdentity("SW_110", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card); // empty deck so the shuffled Ignite is deterministic
        Core2026Proof.Play(g, p, "SW_110", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "SW_110 Ignite deals 2 damage to the targeted hero");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0].Card.Id == "SW_110"
            && p.DeckZone[0][GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "SW_110 shuffles an Ignite that deals one more damage (script data 3) into the deck");
        var upgraded = p.DeckZone[0];
        Core2026Proof.End(g);
        Core2026Proof.End(g); // p's turn start: normal draw gets the upgraded Ignite
        Check(p.HandZone.Count == 1 && ReferenceEquals(p.HandZone[0], upgraded), "SW_110 fixture: the upgraded Ignite is drawn");
        Core2026Proof.PlayEntity(g, p, upgraded, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 5, "SW_110 upgraded Ignite deals 3 more damage (2 + 3 = 5 total)");
        Check(p.DeckZone.Count == 1 && p.DeckZone[0][GameTag.TAG_SCRIPT_DATA_NUM_1] == 4,
            "SW_110 shuffles the next Ignite with script data 4 into the deck");
    }

    private static void NorthshireFarmer()
    {
        CheckIdentity("SW_064", 3, 3, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var beast = Core2026Proof.Summon(p, "CS2_172"); // Bloodfen Raptor 3/2 Beast
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "SW_064", beast);
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_064"), "SW_064 Northshire Farmer enters play");
        Check(p.DeckZone.Count == deckBefore + 3, "SW_064 shuffles three copies into your deck");
        var copies = p.DeckZone.OfType<Minion>().Where(c => c.Card.Id == "CS2_172"
            && (c.AppliedEnchantments?.Any(e => e.Card.Id == "SW_064e") ?? false)).ToArray();
        Check(copies.Length == 3 && copies.All(c => c.AttackDamage == 3 && c.Health == 3),
            "SW_064 copies are 3/3 with the SW_064e enchantment: " + copies.Length);
        Check(beast.AttackDamage == 3 && beast.Health == 2, "SW_064 leaves the chosen Beast on the battlefield unchanged");

        var none = NewGame(CardClass.MAGE);
        var q = none.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(none, q, "SW_064");
        Check(q.DeckZone.Count == all && q.BoardZone.Any(m => m.Card.Id == "SW_064"),
            "SW_064 can be played without a friendly Beast and shuffles nothing");
    }

    private static void Cheesemonger()
    {
        CheckIdentity("SW_073", 4, 3, 6);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_073");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // friendly Fireball: must not trigger
        Check(p.HandZone.Count == 0, "SW_073 ignores a spell cast by its own controller");
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.Play(g, g.Player2, "CS2_029", p.Hero); // enemy Fireball, Cost 4
        Check(p.HandZone.Count == 1, "SW_073 adds one card to your hand when the opponent casts a spell");
        var added = p.HandZone[0];
        Check(added.Card.Type == CardType.SPELL && added.Card.Cost == 4 && added.Cost == 4,
            "SW_073 adds a random spell with the same Cost (4): " + added.Card.Id + " cost " + added.Cost);
    }

    private static void RunedMithrilRod()
    {
        CheckIdentity("SW_003", 5, 0, 2, CardType.WEAPON);
        var g = NewGame(CardClass.WARLOCK, Deck("CS2_182"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_003");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_003" && p.Hero.Weapon.Durability == 2,
            "SW_003 equips as a 0/2 weapon");
        var yeti = (Minion)ToHand(p, "CS2_182");
        var fireball = ToHand(p, "CS2_029");
        Check(yeti.Cost == 4 && fireball.Cost == 4, "SW_003 fixture: hand cards start at cost 4");
        Core2026Proof.Play(g, p, "CS2_023"); // draw 2
        Core2026Proof.Play(g, p, "CS2_023"); // draw 2 more -> fourth draw triggers
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.Cost == 3 && fireball.Cost == 3, "SW_003 reduces each card in hand by (1) after the fourth draw");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 1, "SW_003 loses 1 Durability after the fourth draw");
        Core2026Proof.Play(g, p, "CS2_023");
        Core2026Proof.Play(g, p, "CS2_023");
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.Cost == 2 && fireball.Cost == 2, "SW_003's second batch of four draws reduces the hand by another (1)");
        Check(p.Hero.Weapon == null, "SW_003 is destroyed after losing its second Durability");
    }

    // ---------------------------------------------------------------- FIFTH SLICE (ROUND 8)

    private static void Si7Skulker()
    {
        CheckIdentity("SW_418", 2, 2, 2);
        Check(Cards.FromId("SW_418")[GameTag.STEALTH] == 1, "SW_418 prints Stealth");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_418");
        Check(p.BoardZone.Single(m => m.Card.Id == "SW_418").HasStealth, "SW_418 enters play with Stealth");
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: draw 2 cards
        var drawn = p.HandZone.ToArray();
        Check(drawn.Length == 2 && drawn[0].Cost == 3 && drawn[1].Cost == 4,
            "SW_418 makes only the next card drawn cost (1) less (first drawn 3, second 4), actual="
            + string.Join(",", drawn.Select(c => c.Cost)));
    }

    private static void LeatherworkingKit()
    {
        CheckIdentity("SW_457", 1, 0, 3, CardType.WEAPON);
        var g = NewGame(CardClass.HUNTER, Deck("CS2_172")); // deck of Beasts (Bloodfen Raptor)
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_457");
        var kit = p.Hero.Weapon;
        Check(kit != null && kit.Card.Id == "SW_457" && kit.Durability == 3, "SW_457 equips as a 0/3 weapon");
        var beast1 = Core2026Proof.Summon(p, "CS2_172");
        var beast2 = Core2026Proof.Summon(p, "CS2_172");
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        Core2026Proof.Kill(g, beast1);
        Core2026Proof.Kill(g, beast2);
        Core2026Proof.Kill(g, wisp); // non-Beast death must not count
        Check(p.HandZone.Count == 0 && kit.Durability == 3,
            "SW_457 ignores a non-Beast death and waits for the third friendly Beast");
        int deckBefore = p.DeckZone.Count;
        var beast3 = Core2026Proof.Summon(p, "CS2_172");
        Core2026Proof.Kill(g, beast3);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_172",
            "SW_457 draws a Beast after three friendly Beasts die");
        var drawn = (Minion)p.HandZone[0];
        Check(drawn.AttackDamage == 4 && drawn.Health == 3, "SW_457 gives the drawn Beast +1/+1 (3/2 -> 4/3)");
        Check(p.DeckZone.Count == deckBefore - 1, "SW_457 draw removes one Beast from the deck");
        Check(kit.Durability == 2, "SW_457 loses 1 Durability when the third Beast dies, actual=" + kit.Durability);
    }

    private static void ProvingGrounds()
    {
        CheckIdentity("DED_508", 6, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_182"))); // 4/5 Yeti
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_200"))); // 6/7 Ogre
        Core2026Proof.Play(g, p, "DED_508");
        var ogres = p.BoardZone.Where(m => m.Card.Id == "CS2_200").ToArray();
        var yetis = p.BoardZone.Where(m => m.Card.Id == "CS2_182").ToArray();
        Check(ogres.Length == 1 && yetis.Length == 0,
            "DED_508 summons two minions from the deck and they fight: the 4/5 dies, the 6/7 survives");
        Check(ogres[0].Damage == 4 && ogres[0].Zone == p.BoardZone,
            "DED_508 the surviving 6/7 took 4 damage from the 4-Attack minion, actual=" + ogres[0].Damage);
        Check(p.DeckZone.Count == 0, "DED_508 removed both summoned minions from the deck");

        var one = NewGame(CardClass.DEMONHUNTER);
        var q = one.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        Core2026Proof.Play(one, q, "DED_508");
        var soloYeti = q.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(soloYeti != null && soloYeti.Damage == 0,
            "DED_508 with only one minion in the deck summons it without a fight");
    }

    private static void WealthRedistributor()
    {
        CheckIdentity("DED_500", 5, 2, 8);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6 Attack
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4 Attack
        Core2026Proof.Play(g, p, "DED_500"); // enters as 2 Attack -> lowest
        var redistributor = p.BoardZone.Single(m => m.Card.Id == "DED_500");
        Check(redistributor.HasTaunt && redistributor.Health == 8, "DED_500 is a 2/8 Taunt");
        Check(ogre.AttackDamage == 2,
            "DED_500 gives the highest-Attack minion (6) the lowest Attack (2), actual=" + ogre.AttackDamage);
        Check(redistributor.AttackDamage == 6,
            "DED_500 gives the lowest-Attack minion (itself, 2) the highest Attack (6), actual=" + redistributor.AttackDamage);
        Check(yeti.AttackDamage == 4, "DED_500 leaves the middle-Attack minion untouched");
    }

    private static void Copycat()
    {
        CheckIdentity("DED_514", 3, 3, 4);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DED_514");
        Core2026Proof.Play(g, p, "CS2_182"); // friendly card play must not trigger
        Check(p.HandZone.Count == 0, "DED_514 ignores a card played by its own controller");
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.Play(g, g.Player2, "CS2_182"); // opponent plays a card
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182",
            "DED_514 adds a copy of the next card the opponent plays to your hand");
        Core2026Proof.Play(g, g.Player2, "CS2_172"); // opponent plays another card
        Check(p.HandZone.Count == 1, "DED_514 copies only the next opponent card (one-shot)");
    }

    private static void DruidOfTheReef()
    {
        CheckIdentity("DED_001", 1, 1, 1);
        Check(Cards.FromId("DED_001").ChooseOne, "DED_001 is a Choose One minion");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        ChooseOneProof.PlayOption(g, p, "DED_001", 1);
        var shark = p.BoardZone.Interactable.SingleOrDefault();
        Check(shark != null && shark.Card.Id == "DED_001at" && shark.AttackDamage == 3 && shark.Health == 1 && shark.IsRush,
            "DED_001 branch 1 transforms into the 3/1 Shark with Rush, actual=" + (shark?.Card.Id ?? "none"));
        Check(p.UsedMana == 1 && p.Choice == null, "DED_001 resolves for 1 Mana without a pending choice");

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        ChooseOneProof.PlayOption(h, q, "DED_001", 2);
        var turtle = q.BoardZone.Interactable.SingleOrDefault();
        Check(turtle != null && turtle.Card.Id == "DED_001bt" && turtle.AttackDamage == 1 && turtle.Health == 3 && turtle.HasTaunt,
            "DED_001 branch 2 transforms into the 1/3 Turtle with Taunt, actual=" + (turtle?.Card.Id ?? "none"));
    }

    private static void Suckerhook()
    {
        CheckIdentity("DED_511", 4, 3, 6);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_025"); // 2-cost Shaman weapon
        var original = p.Hero.Weapon;
        Check(original != null && original.Card.Id == "SW_025" && original.Card.Cost == 2,
            "DED_511 fixture: 2-cost Shaman weapon equipped");
        Core2026Proof.Play(g, p, "DED_511");
        Core2026Proof.End(g);
        var transformed = p.Hero.Weapon;
        Check(transformed != null && transformed.Card.Id != "SW_025" && transformed.Card.Type == CardType.WEAPON
            && transformed.Card.Cost == 3,
            "DED_511 transforms the weapon into one costing (1) more (2 -> 3): "
            + (transformed?.Card.Id ?? "none") + " cost " + transformed?.Card.Cost);
        Check(transformed.Id == original.Id, "DED_511 transforms the equipped weapon entity in place");

        var none = NewGame(CardClass.SHAMAN);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "DED_511");
        Core2026Proof.End(none);
        Check(q.Hero.Weapon == null, "DED_511 does nothing when no weapon is equipped");
    }

    private static void ShadowbladeSlinger()
    {
        CheckIdentity("DED_503", 1, 2, 1);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200");
        Hit(g, ogre, p.Hero, 3);
        Check(p.Hero.Damage == 3 && p.Hero.DamageTakenThisTurn == 3, "DED_503 fixture: hero took 3 damage this turn");
        Core2026Proof.Play(g, p, "DED_503", ogre);
        Check(ogre.Damage == 3,
            "DED_503 deals damage equal to the damage your hero took this turn (3) to an enemy minion, actual=" + ogre.Damage);
        Check(p.BoardZone.Any(m => m.Card.Id == "DED_503"), "DED_503 Shadowblade Slinger enters play");

        var h = NewGame(CardClass.WARLOCK);
        var q = h.Player1;
        var ogre2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(h, q, "DED_503"); // condition false: untargeted play
        Check(q.BoardZone.Any(m => m.Card.Id == "DED_503") && ogre2.Damage == 0 && q.Hero.DamageTakenThisTurn == 0,
            "DED_503 without damage taken this turn can be played untargeted and deals no damage");
    }

    private static void NeedForGreed()
    {
        CheckIdentity("DED_506", 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId("DED_506")[GameTag.TRADEABLE] == 1, "DED_506 carries the printed Tradeable tag");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("DED_506")));
        Core2026Proof.End(g);
        Core2026Proof.End(g); // p's turn start: normal draw gets Need for Greed
        var greed = p.HandZone.SingleOrDefault(c => c.Card.Id == "DED_506");
        Check(greed != null, "DED_506 fixture: Need for Greed drawn at the start of the turn");
        Check(greed.Cost == 3, "DED_506 costs (3) if drawn this turn, actual=" + greed.Cost);
        for (int i = 0; i < 3; i++) p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_182")));
        Core2026Proof.PlayEntity(g, p, greed);
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "CS2_182"), "DED_506 draws 3 cards");
        Check(p.UsedMana == 3, "DED_506 pays its reduced cost (3), actual=" + p.UsedMana);

        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("DED_506")));
        Core2026Proof.End(h);
        Core2026Proof.End(h); // drawn this turn
        var greed2 = q.HandZone.SingleOrDefault(c => c.Card.Id == "DED_506");
        Check(greed2 != null && greed2.Cost == 3, "DED_506 fixture: drawn this turn costs 3");
        Core2026Proof.End(h);
        Core2026Proof.End(h); // next own turn: the earlier draw was last turn
        Check(greed2.Cost == 5, "DED_506 returns to its printed cost 5 on a later turn, actual=" + greed2.Cost);
    }

    private static void ArcaneOverflow()
    {
        CheckIdentity("DED_517", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "DED_517", yeti);
        Check(yeti.Zone == p.Opponent.GraveyardZone, "DED_517 deals 8 damage to the enemy minion and kills the 4/5");
        var remnant = p.BoardZone.SingleOrDefault(m => m.Card.Id == "DED_517t");
        Check(remnant != null && remnant.AttackDamage == 3 && remnant.Health == 3,
            "DED_517 summons an Arcane Remnant with stats equal to the excess damage (8 - 5 = 3): "
            + (remnant == null ? "none" : remnant.AttackDamage + "/" + remnant.Health));

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        var ogre = Core2026Proof.Summon(q.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(h, q, "DED_517", ogre);
        var remnant2 = q.BoardZone.SingleOrDefault(m => m.Card.Id == "DED_517t");
        Check(remnant2 != null && remnant2.AttackDamage == 1 && remnant2.Health == 1
            && ogre.Zone == q.Opponent.GraveyardZone,
            "DED_517 against a 6/7 leaves excess 1 and summons a 1/1 Arcane Remnant");
    }

    private static void VarianKingOfStormwind()
    {
        CheckIdentity("SW_081", 8, 7, 7);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SW_413"))); // Rush minion
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_127"))); // Taunt minion
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SW_316t"))); // Divine Shield minion
        Core2026Proof.Play(g, p, "SW_081");
        var varian = p.BoardZone.Single(m => m.Card.Id == "SW_081");
        Check(p.HandZone.Count == 3 && p.HandZone.Any(c => c.Card.Id == "SW_413")
            && p.HandZone.Any(c => c.Card.Id == "CS2_127") && p.HandZone.Any(c => c.Card.Id == "SW_316t"),
            "SW_081 draws the Rush, Taunt and Divine Shield minions from the deck");
        Check(varian.IsRush && varian.HasTaunt && varian.HasDivineShield,
            "SW_081 gains Rush, Taunt and Divine Shield from the drawn minions");
        Check(p.DeckZone.Count == 0, "SW_081 drew all three keyword minions from the deck");

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        for (int i = 0; i < 3; i++) q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        Core2026Proof.Play(h, q, "SW_081");
        var varian2 = q.BoardZone.Single(m => m.Card.Id == "SW_081");
        Check(q.HandZone.Count == 0 && !varian2.IsRush && !varian2.HasTaunt && !varian2.HasDivineShield,
            "SW_081 gains nothing when the deck has no matching keyword minions");
    }

    private static void DarkAlleyPact()
    {
        CheckIdentity("SW_085", 4, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        ToHand(p, "CS2_182");
        ToHand(p, "CS2_182");
        ToHand(p, "CS2_182");
        Core2026Proof.Play(g, p, "SW_085");
        Check(p.HandZone.Count == 3, "SW_085 fixture: three cards remain in hand after the spell resolves");
        var fiend = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_085t");
        Check(fiend != null && fiend.AttackDamage == 3 && fiend.Health == 3 && fiend.HasTaunt,
            "SW_085 summons a Fiend with Taunt and stats equal to your hand size (3/3): "
            + (fiend == null ? "none" : fiend.AttackDamage + "/" + fiend.Health));
    }

    private static void DoggieBiscuit()
    {
        CheckIdentity("DED_009", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("DED_009")[GameTag.TRADEABLE] == 1, "DED_009 carries the printed Tradeable tag");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "DED_009", friend);
        Check(friend.AttackDamage == 6 && friend.Health == 8, "DED_009 gives a minion +2/+3 (4/5 Yeti -> 6/8)");

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        var ally = Core2026Proof.Summon(q, "CS2_182");
        var foe = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var biscuit = ToHand(q, "DED_009");
        Check(h.Process(TradeCardTask.Any(q, biscuit)), "DED_009 trade accepted");
        Check(ally.IsRush, "DED_009 gives a friendly minion Rush after you Trade it");
        Check(!foe.IsRush, "DED_009 does not give enemy minions Rush");
        Check(biscuit.Zone == q.DeckZone, "DED_009 returns to the deck after trading");
        Check(q.HandZone.Count == 1 && q.HandZone[0] != biscuit, "DED_009 trade drew the replacement top card");
    }

    private static void AmuletOfUndying()
    {
        CheckIdentity("DED_512", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("DED_512")[GameTag.TRADEABLE] == 1, "DED_512 carries the printed Tradeable tag");
        // Untraded: Resurrect 1 friendly Deathrattle minion.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        Core2026Proof.Play(g, p, "DED_522"); // Cookie the Cook: Deathrattle equips a weapon, no board bodies
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "DED_522"));
        Core2026Proof.Play(g, p, "SW_042"); // Persistent Peddler: Deathrattle recruit, no-op with empty deck
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "SW_042"));
        Core2026Proof.Play(g, p, "DED_512");
        Check(p.BoardZone.Count == 1
            && (p.BoardZone.Single().Card.Id == "DED_522" || p.BoardZone.Single().Card.Id == "SW_042"),
            "DED_512 untraded resurrects 1 friendly Deathrattle minion, actual="
            + (p.BoardZone.Count == 1 ? p.BoardZone.Single().Card.Id : "count " + p.BoardZone.Count));

        // Traded once: the upgrade makes it Resurrect 2.
        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        Core2026Proof.Play(h, q, "DED_522");
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "DED_522"));
        Core2026Proof.Play(h, q, "SW_042");
        Core2026Proof.Kill(h, q.BoardZone.Single(m => m.Card.Id == "SW_042"));
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182"))); // replacement drawn by the trade
        var amulet = ToHand(q, "DED_512");
        Check(h.Process(TradeCardTask.Any(q, amulet)), "DED_512 trade accepted");
        Check(amulet.Zone == q.DeckZone && q.DeckZone.Count == 1 && q.DeckZone[0] == amulet
            && q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "CS2_182",
            "DED_512 trade draws the replacement and returns the Amulet to the deck");
        Core2026Proof.End(h);
        Core2026Proof.End(h); // next own turn: normal draw gets the upgraded Amulet
        Check(q.HandZone.Contains(amulet), "DED_512 fixture: upgraded Amulet drawn on the next turn");
        Core2026Proof.PlayEntity(h, q, amulet);
        Check(q.BoardZone.Count == 2 && q.BoardZone.Any(m => m.Card.Id == "DED_522")
            && q.BoardZone.Any(m => m.Card.Id == "SW_042"),
            "DED_512 traded once resurrects 2 friendly Deathrattle minions");
    }

    // ---------------------------------------------------------------- SIXTH SLICE (ROUND 8)

    private static void RighteousDefense()
    {
        CheckIdentity("DED_502", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        var handYeti = (Minion)ToHand(p, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "DED_502", ogre);
        Check(ogre.AttackDamage == 1 && ogre.Health == 1,
            "DED_502 sets the target minion's stats to 1/1, actual=" + ogre.AttackDamage + "/" + ogre.Health);
        Check(handYeti.AttackDamage == 9 && handYeti.Health == 11,
            "DED_502 gives the stats it lost (+5/+6) to the minion in hand (4/5 -> 9/11), actual="
            + handYeti.AttackDamage + "/" + handYeti.Health);
    }

    private static void Nobleman()
    {
        CheckIdentity("SW_074", 3, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        ToHand(p, "CS2_182");
        ToHand(p, "CS2_029");
        Core2026Proof.Play(g, p, "SW_074");
        Check(p.HandZone.Count == 3, "SW_074 adds a Golden copy of one random hand card (2 originals + 1 copy = 3)");
        var golden = p.HandZone.Where(c => c[GameTag.PREMIUM] == 1).ToArray();
        Check(golden.Length == 1 && (golden[0].Card.Id == "CS2_182" || golden[0].Card.Id == "CS2_029"),
            "SW_074 creates exactly one Golden copy of a random card that was in hand");
        bool keepsIdentity = golden[0].Card.Id == "CS2_182"
            ? golden[0] is Minion yeti && yeti.AttackDamage == 4 && yeti.Health == 5
            : golden[0].Card.Id == "CS2_029";
        Check(keepsIdentity, "SW_074 Golden copy keeps the original card identity and stats");
    }

    // ---------------------------------------------------------------- SEVENTH SLICE (ROUND 11)

    private static void Parrrley()
    {
        CheckIdentity("DED_005", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        foreach (var card in p.Opponent.DeckZone.ToArray()) p.Opponent.DeckZone.Remove(card);
        p.Opponent.DeckZone.Add(Entity.FromCard(p.Opponent, Cards.FromId("CS2_200")));
        Core2026Proof.Play(g, p, "DED_005");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_200",
            "DED_005 swaps Parrrley for the opponent's deck card in your hand");
        Check(p.Opponent.DeckZone.Count == 1 && p.Opponent.DeckZone[0].Card.Id == "DED_005",
            "DED_005 shuffles a fresh Parrrley into the opponent's deck");

        var none = NewGame(CardClass.ROGUE);
        var q = none.Player1;
        foreach (var card in q.Opponent.DeckZone.ToArray()) q.Opponent.DeckZone.Remove(card);
        Core2026Proof.Play(none, q, "DED_005");
        Check(q.HandZone.Count == 0 && q.Opponent.DeckZone.Count == 0,
            "DED_005 does nothing when the opponent's deck is empty");
    }

    private static void AimedShot()
    {
        CheckIdentity("SW_321", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_321", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "SW_321 deals 3 damage to the enemy hero");
        var hp = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(hp != null && g.Process(hp), "SW_321 fixture: hero power accepted");
        Check(p.Opponent.Hero.Damage == 7,
            "SW_321 makes the next hero power deal 2 more damage (2 + 2 = 4; 3 + 4 = 7), actual=" + p.Opponent.Hero.Damage);
        Core2026Proof.End(g);
        Core2026Proof.End(g); // next turn
        var hp2 = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(hp2 != null && g.Process(hp2), "SW_321 fixture: second hero power accepted");
        Check(p.Opponent.Hero.Damage == 9,
            "SW_321's bonus is consumed by the first hero power; the next deals 2 again (7 + 2 = 9), actual=" + p.Opponent.Hero.Damage);
    }

    private static void PrestorsPyromancer()
    {
        CheckIdentity("SW_112", 2, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_112");
        var frost = ToHand(p, "CS2_024");
        var fire1 = ToHand(p, "CS2_029");
        var fire2 = ToHand(p, "CS2_029");
        Core2026Proof.PlayEntity(g, p, frost, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3,
            "SW_112 does not boost or consume on a Frost spell (Frostbolt deals 3), actual=" + p.Opponent.Hero.Damage);
        Core2026Proof.PlayEntity(g, p, fire1, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 11,
            "SW_112 gives the next Fire spell Spell Damage +2 (Fireball 6 + 2 = 8; 3 + 8 = 11), actual=" + p.Opponent.Hero.Damage);
        Core2026Proof.PlayEntity(g, p, fire2, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 17,
            "SW_112's Spell Damage +2 is consumed by the first Fire spell (second Fireball deals 6; 11 + 6 = 17), actual="
            + p.Opponent.Hero.Damage);
    }

    private static void Overdraft()
    {
        CheckIdentity("SW_114", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_114")[GameTag.TRADEABLE] == 1, "SW_114 carries the printed Tradeable tag");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_033"); // Canal Slogger: Overload (1)
        Check(p.OverloadOwed == 1, "SW_114 fixture: Overload (1) owed, actual=" + p.OverloadOwed);
        Core2026Proof.Play(g, p, "SW_114", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 1,
            "SW_114 unlocks 1 owed Overloaded crystal and deals that much damage, actual=" + p.Opponent.Hero.Damage);
        Check(p.OverloadOwed == 0 && p.OverloadLocked == 0, "SW_114 clears the Overload debt");

        var h = NewGame(CardClass.SHAMAN);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_033");
        Core2026Proof.End(h);
        Core2026Proof.End(h); // q's next turn: the crystal is locked
        Check(q.OverloadLocked == 1 && q.OverloadOwed == 0,
            "SW_114 fixture: 1 locked crystal on the next turn, actual=" + q.OverloadLocked);
        Core2026Proof.Play(h, q, "SW_114", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 1,
            "SW_114 unlocks 1 locked Overloaded crystal and deals 1 damage, actual=" + q.Opponent.Hero.Damage);
        Check(q.OverloadLocked == 0, "SW_114 clears the locked Overload, actual=" + q.OverloadLocked);
    }

    private static void DefiasLeper()
    {
        CheckIdentity("DED_513", 2, 3, 2);
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200");
        ToHand(p, "CS2_063"); // Corruption: Warlock Shadow spell (school 6)
        Check(Cards.FromId("CS2_063")[GameTag.SPELL_SCHOOL] == 6, "DED_513 fixture: Corruption is a Shadow spell");
        Core2026Proof.Play(g, p, "DED_513", ogre);
        Check(ogre.Damage == 2, "DED_513 deals 2 damage when holding a Shadow spell, actual=" + ogre.Damage);

        var h = NewGame(CardClass.PRIEST);
        var q = h.Player1;
        var ogre2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(h, q, "DED_513"); // condition false: untargeted play
        Check(q.BoardZone.Any(m => m.Card.Id == "DED_513") && ogre2.Damage == 0,
            "DED_513 without a Shadow spell in hand can be played untargeted and deals no damage");
    }

    private static void GreySageParrot()
    {
        CheckIdentity("DED_515", 6, 4, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(g, p, "CS2_032"); // Flamestrike: 7-mana AoE (5 damage in the pinned core printing)
        Check(ogre.Damage == 5 && ogre.Zone == p.Opponent.BoardZone,
            "DED_515 fixture: Flamestrike dealt 5 to the 6/7, actual=" + ogre.Damage);
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt (cost 2): must not be repeated
        Check(p.Opponent.Hero.Damage == 3, "DED_515 fixture: Frostbolt dealt 3 to the enemy hero");
        Core2026Proof.Play(g, p, "DED_515");
        Check(ogre.Zone == p.Opponent.GraveyardZone, "DED_515 repeats the last spell costing 6+ (Flamestrike kills the 6/7)");
        Check(p.Opponent.Hero.Damage == 3, "DED_515 ignores the later cheaper Frostbolt (enemy hero still took only 3)");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        var ogre2 = Core2026Proof.Summon(q.Opponent, "CS2_200");
        Core2026Proof.Play(h, q, "CS2_024", q.Opponent.Hero); // only a cheap spell cast
        Core2026Proof.Play(h, q, "DED_515");
        Check(ogre2.Damage == 0 && q.Opponent.Hero.Damage == 3,
            "DED_515 does nothing when no spell costing 6+ was cast");
    }

    private static void BrilliantMacaw()
    {
        CheckIdentity("DED_509", 3, 3, 3);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_434"); // Loan Shark Battlecry: opponent gets a Coin
        Check(p.Opponent.HandZone.Count == 1 && p.Opponent.HandZone[0].Card.Id == "GAME_005",
            "DED_509 fixture: Loan Shark gave the opponent a Coin");
        Core2026Proof.Play(g, p, "SW_070"); // Mailbox Dancer Battlecry: controller gets a Coin
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 1,
            "DED_509 fixture: Mailbox Dancer gave the controller a Coin");
        Core2026Proof.Play(g, p, "DED_509");
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 2,
            "DED_509 repeats the last Battlecry played (Mailbox Dancer gives another Coin), actual="
            + p.HandZone.Count(c => c.Card.Id == "GAME_005"));
        Check(p.Opponent.HandZone.Count(c => c.Card.Id == "GAME_005") == 1,
            "DED_509 does not repeat the earlier Loan Shark Battlecry");
    }

    private static void BolnerHammerbeak()
    {
        CheckIdentity("SW_115", 2, 1, 4);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_115");
        Core2026Proof.Play(g, p, "SW_070"); // first Battlecry this turn: Mailbox Dancer -> Coin; Bolner repeats it
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 2,
            "SW_115 repeats the first Battlecry played this turn (Mailbox Dancer gives a second Coin), actual="
            + p.HandZone.Count(c => c.Card.Id == "GAME_005"));
        Core2026Proof.Play(g, p, "SW_434"); // second Battlecry: Loan Shark; Bolner repeats the FIRST (Mailbox Dancer)
        Check(p.HandZone.Count(c => c.Card.Id == "GAME_005") == 3,
            "SW_115 repeats the first Battlecry again after a different second Battlecry, actual="
            + p.HandZone.Count(c => c.Card.Id == "GAME_005"));
        Check(p.Opponent.HandZone.Count(c => c.Card.Id == "GAME_005") == 1,
            "SW_115 does not repeat the second Battlecry (only one Coin went to the opponent), actual="
            + p.Opponent.HandZone.Count(c => c.Card.Id == "GAME_005"));
    }

    // ---------------------------------------------------------------- EIGHTH SLICE (ROUND 11)

    private static void DeeprunEngineer()
    {
        CheckIdentity("SW_059", 2, 1, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_059");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_059"), "SW_059 Deeprun Engineer enters play");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_059 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.MECHANICAL)),
            "every SW_059 Discover offer is a Mech: " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct Mech offers");
        int pickedId = p.Choice.Choices[0];
        var pickedCard = g.IdEntityDic[pickedId].Card;
        PlayerDecisionProof.Answer(g, pickedId);
        Check(p.Choice == null, "SW_059 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == pickedCard.Id,
            "SW_059 adds the chosen Mech to your hand");
        int expected = Math.Max(0, pickedCard.Cost - 1);
        Check(p.HandZone[0].Cost == expected,
            "SW_059 makes the chosen Mech cost (1) less: " + pickedCard.Id + " base " + pickedCard.Cost
            + " -> " + p.HandZone[0].Cost);
    }

    private static void BlessedGoods()
    {
        CheckIdentity("SW_049", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("SW_049")[GameTag.SPELL_SCHOOL] == 5, "SW_049 is a Holy spell");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_049");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_049 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.WEAPON
                || c.Type == CardType.SPELL && c.IsSecret
                || c.Type == CardType.MINION && c.DivineShield),
            "every SW_049 Discover offer is a Secret, weapon, or Divine Shield minion: "
            + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct SW_049 offers");
        int picked = p.Choice.Choices[0];
        string pickedCardId = g.IdEntityDic[picked].Card.Id;
        PlayerDecisionProof.Answer(g, picked);
        Check(p.Choice == null, "SW_049 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == pickedCardId,
            "SW_049 adds the chosen card to your hand");
    }

    private static void StockadesPrisoner()
    {
        CheckIdentity("SW_077", 2, 5, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_077");
        var prisoner = p.BoardZone.Single(m => m.Card.Id == "SW_077");
        Check(prisoner.IsDormant && prisoner[GameTag.UNTOUCHABLE] == 1, "SW_077 starts Dormant and Untouchable");
        Core2026Proof.Play(g, p, "CS2_182");
        Check(prisoner.IsDormant, "SW_077 stays Dormant after 1 card played");
        Core2026Proof.Play(g, p, "CS2_182");
        Check(prisoner.IsDormant, "SW_077 stays Dormant after 2 cards played");
        Core2026Proof.Play(g, p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Check(!prisoner.IsDormant && prisoner[GameTag.UNTOUCHABLE] == 0 && prisoner.Zone == p.BoardZone,
            "SW_077 awakens after the third card is played");
    }

    // ---------------------------------------------------------------- NINTH SLICE (ROUND 13)

    private static void ClumsyCourier()
    {
        CheckIdentity("SW_109", 7, 4, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        ToHand(p, "CS2_024"); // Frostbolt, cost 2
        ToHand(p, "CS2_032"); // Flamestrike, cost 7 (highest)
        ToHand(p, "CS2_182"); // Yeti minion
        Core2026Proof.Play(g, p, "SW_109");
        Check(ogre.Damage == 5,
            "SW_109 casts the highest-Cost spell in hand (Flamestrike deals 5 to the enemy Ogre), actual=" + ogre.Damage);
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "CS2_024")
            && p.HandZone.Any(c => c.Card.Id == "CS2_182"),
            "SW_109 consumes only the highest-Cost spell (Frostbolt and Yeti remain in hand)");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_109"), "SW_109 Clumsy Courier enters play");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        ToHand(q, "CS2_182");
        Core2026Proof.Play(h, q, "SW_109");
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "CS2_182" && q.Opponent.Hero.Damage == 0,
            "SW_109 does nothing when there is no spell in hand");
    }

    private static void JerryRigCarpenter()
    {
        CheckIdentity("DED_003", 2, 2, 1);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("SW_422"))); // Sow the Soil: Choose One spell
        Core2026Proof.Play(g, p, "DED_003");
        Check(p.HandZone.Count == 2 && p.HandZone.Any(c => c.Card.Id == "SW_422a")
            && p.HandZone.Any(c => c.Card.Id == "SW_422b"),
            "DED_003 draws a Choose One spell and splits it into its two option cards: "
            + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(!p.HandZone.Any(c => c.Card.Id == "SW_422"),
            "DED_003 replaces the drawn Choose One parent with the split options");

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        Core2026Proof.Play(h, q, "DED_003");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == 1,
            "DED_003 does nothing when the deck has no Choose One spell");
    }

    private static void GrandMagusAntonidas()
    {
        CheckIdentity("SW_113", 8, 6, 6);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_107"); // Fire Sale: Fire spell (school 2), no hero damage on an empty board
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Core2026Proof.Play(g, p, "SW_107");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Core2026Proof.Play(g, p, "SW_107");
        Core2026Proof.Play(g, p, "SW_113");
        Check(p.Opponent.Hero.Damage == 18,
            "SW_113 casts 3 Fireballs at the only enemy (hero) after Fire spells on the last three turns: "
            + p.Opponent.Hero.Damage);
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_113"), "SW_113 Grand Magus Antonidas enters play");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.End(h);
        Core2026Proof.End(h); // turn 2: no Fire spell on turn 1
        Core2026Proof.Play(h, q, "SW_107");
        Core2026Proof.End(h);
        Core2026Proof.End(h);
        Core2026Proof.Play(h, q, "SW_107");
        Core2026Proof.Play(h, q, "SW_113");
        Check(q.Opponent.Hero.Damage == 0,
            "SW_113 does not trigger when one of the last three turns lacked a Fire spell: " + q.Opponent.Hero.Damage);
    }

    private static void JaceDarkweaver()
    {
        CheckIdentity("SW_044", 8, 7, 5);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_040"); // Fel Barrage: 2 damage twice to the lowest-Health enemy
        Core2026Proof.Play(g, p, "SW_040");
        Check(p.Opponent.Hero.Damage == 8,
            "SW_044 fixture: two Fel Barrages dealt 8 to the enemy hero, actual=" + p.Opponent.Hero.Damage);
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: not a Fel spell
        Check(p.Opponent.Hero.Damage == 11, "SW_044 fixture: Frostbolt added 3, actual=" + p.Opponent.Hero.Damage);
        Core2026Proof.Play(g, p, "SW_044");
        Check(p.Opponent.Hero.Damage == 19,
            "SW_044 replays both Fel Barrages (8 more) and ignores the Frostbolt (11 + 8 = 19), actual=" + p.Opponent.Hero.Damage);
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_044"), "SW_044 Jace Darkweaver enters play");

        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        var ogre = Core2026Proof.Summon(q.Opponent, "CS2_200"); // 6/7
        Core2026Proof.Play(h, q, "SW_452", ogre); // Chaos Leech: Fel spell, Outcast 5 damage
        Check(ogre.Damage == 5 && q.Opponent.Hero.Damage == 0,
            "SW_044 fixture: Chaos Leech dealt 5 to the enemy minion, hero untouched");
        Core2026Proof.Play(h, q, "SW_044");
        Check(ogre.Zone == q.Opponent.GraveyardZone && q.Opponent.Hero.Damage == 0,
            "SW_044 replays Chaos Leech targeting the only enemy minion (3 more kills the 6/7) and does not hit the enemy hero");
    }

    private static void DreadedMount()
    {
        CheckIdentity("SW_087", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "SW_087", yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 6, "SW_087 gives the target minion +1/+1 (4/5 Yeti -> 5/6)");
        Core2026Proof.Kill(g, yeti);
        var first = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_087t");
        Check(first != null && first.AttackDamage == 1 && first.Health == 1,
            "SW_087 Deathrattle summons Tamsin's Dreadsteed 1/1 when the mounted minion dies");
        Core2026Proof.Kill(g, first);
        Check(!p.BoardZone.Any(m => m.Card.Id == "SW_087t"), "Tamsin's Dreadsteed dies and schedules its end-of-turn return");
        Core2026Proof.End(g); // end of p's turn -> EitherTurn TURN_END trigger summons a fresh Dreadsteed
        var second = p.BoardZone.SingleOrDefault(m => m.Card.Id == "SW_087t");
        Check(second != null && second.AttackDamage == 1 && second.Health == 1,
            "SW_087's Dreadsteed returns at the end of the turn (endless)");
        Core2026Proof.Kill(g, second); // now during the opponent's turn
        Check(!p.BoardZone.Any(m => m.Card.Id == "SW_087t"), "Tamsin's Dreadsteed dies again during the opponent's turn");
        Core2026Proof.End(g); // end of opponent's turn -> EitherTurn trigger summons another Dreadsteed
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_087t" && m.AttackDamage == 1 && m.Health == 1),
            "SW_087's Dreadsteed returns again at the end of the opponent's turn (endless across turns)");
    }

    private static void PandarenImporter()
    {
        CheckIdentity("SW_065", 2, 1, 3);
        var g = NewGame(CardClass.MAGE, Deck("CS2_029")); // starting deck is all Fireballs
        var p = g.Player1;
        var fireball = Cards.FromId("CS2_029");
        Core2026Proof.Play(g, p, "SW_065");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_065 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL),
            "every SW_065 Discover offer is a spell: " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.All(c => !c.IsSameCardAs(fireball)),
            "SW_065 excludes spells that started in the deck (Fireball): " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct spell offers");
        int picked = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[picked].Card.Id;
        PlayerDecisionProof.Answer(g, picked);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == pickedId,
            "SW_065 adds the discovered spell to your hand");
    }

    private static void CelestialInkSet()
    {
        CheckIdentity("SW_001", 2, 0, 2, CardType.WEAPON);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_001");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_001" && p.Hero.Weapon.Durability == 2,
            "SW_001 equips as a 0/2 weapon");
        var flame = (Spell)ToHand(p, "CS2_032"); // Flamestrike, cost 7
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero); // Frostbolt: 2 Mana on spells
        Check(flame.Cost == 7 && p.Hero.Weapon.Durability == 2,
            "SW_001 fixture: after 2 Mana on spells nothing triggers yet, actual cost=" + flame.Cost);
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: 3 Mana -> total 5
        Check(flame.Cost == 2, "SW_001 reduces a spell in hand by (5) after 5 Mana spent on spells (7 -> 2), actual=" + flame.Cost);
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 1,
            "SW_001 loses 1 Durability when the 5-Mana threshold is reached");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Core2026Proof.Play(g, p, "CS2_023"); // another 5 Mana
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(flame.Cost == 0, "SW_001 second threshold reduces the remaining spell again (2 -> 0), actual=" + flame.Cost);
        Check(p.Hero.Weapon == null, "SW_001 is destroyed after losing its second Durability");
    }

    // ---------------------------------------------------------------- TENTH SLICE (ROUND 15)

    private static void ChargedCall()
    {
        CheckIdentity("SW_035", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_035");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_035 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Cost == 1),
            "SW_035 with no Overload cards played offers 1-Cost minions: "
            + string.Join(",", offers.Select(c => c.Id + ":" + c.Cost)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct SW_035 offers");
        int picked = p.Choice.Choices[0];
        string pickedId = g.IdEntityDic[picked].Card.Id;
        PlayerDecisionProof.Answer(g, picked);
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(p.Choice == null, "SW_035 Discover pick accepted");
        Check(p.HandZone.Count == 0, "SW_035 summons the discovered minion directly instead of adding it to hand");
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Id == pickedId && p.BoardZone.Single().Cost == 1,
            "SW_035 summons the chosen 1-Cost minion: " + pickedId);

        var h = NewGame(CardClass.SHAMAN);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_033"); // Canal Slogger: Overload (1)
        Core2026Proof.Play(h, q, "SW_033"); // second Overload card played this game
        Core2026Proof.Play(h, q, "SW_035");
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "SW_035 upgraded offers a three-card Discover choice");
        var upgraded = q.Choice.Choices.Select(id => h.IdEntityDic[id].Card).ToArray();
        Check(upgraded.All(c => c.Type == CardType.MINION && c.Cost == 3),
            "SW_035 after 2 Overload cards offers 3-Cost minions (base 1 + 2): "
            + string.Join(",", upgraded.Select(c => c.Id + ":" + c.Cost)));
        Check(upgraded.Select(c => c.Id).Distinct().Count() == 3, "three distinct upgraded SW_035 offers");
        int pick2 = q.Choice.Choices[0];
        string pickedId2 = h.IdEntityDic[pick2].Card.Id;
        PlayerDecisionProof.Answer(h, pick2);
        h.ProcessTasks();
        h.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Count == 0 && q.BoardZone.Count == 3
            && q.BoardZone.Any(m => m.Card.Id == pickedId2 && m.Cost == 3),
            "SW_035 summons the chosen 3-Cost minion alongside the two Overload minions: " + pickedId2);
    }

    private static void CallOfTheGrave()
    {
        CheckIdentity("SW_440", 1, 0, 0, CardType.SPELL);
        int leperSeed = -1;
        for (int seed = 1; seed <= 400 && leperSeed < 0; seed++)
        {
            var trial = NewGame(CardClass.PRIEST, seed: seed);
            var tp = trial.Player1;
            Core2026Proof.Play(trial, tp, "SW_440");
            if (tp.Choice != null && tp.Choice.Choices.Any(id => trial.IdEntityDic[id].Card.Id == "EX1_029"))
                leperSeed = seed;
        }
        Check(leperSeed > 0, "SW_440 fixture: some seed offers Leper Gnome");
        var g = NewGame(CardClass.PRIEST, seed: leperSeed);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_440");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "SW_440 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c[GameTag.DEATHRATTLE] != 0),
            "every SW_440 Discover offer is a Deathrattle minion: " + string.Join(",", offers.Select(c => c.Id)));
        int leperChoice = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == "EX1_029");
        PlayerDecisionProof.Answer(g, leperChoice);
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(p.Choice == null, "SW_440 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "EX1_029",
            "SW_440 adds the chosen Deathrattle minion to your hand");
        Check(p.BoardZone.Count == 0 && p.Opponent.Hero.Damage == 2,
            "SW_440 triggers Leper Gnome's Deathrattle without a death (2 damage to the enemy hero), actual="
            + p.Opponent.Hero.Damage);

        var visible = new HashSet<string> { "BT_155", "LOOT_368", "CORE_LOOT_368", "ICC_214", "CORE_ICC_214" };
        int negSeed = -1;
        string negCardId = null;
        for (int seed = 1; seed <= 800 && negSeed < 0; seed++)
        {
            var trial = NewGame(CardClass.PRIEST, seed: seed);
            var tp = trial.Player1;
            Core2026Proof.Play(trial, tp, "SW_440");
            if (tp.Choice == null) continue;
            var match = tp.Choice.Choices.Select(id => trial.IdEntityDic[id].Card).FirstOrDefault(c => visible.Contains(c.Id));
            if (match != null) { negSeed = seed; negCardId = match.Id; }
        }
        Check(negSeed > 0, "SW_440 fixture: some seed offers a high-Cost visible Deathrattle minion");
        var h = NewGame(CardClass.PRIEST, seed: negSeed);
        var q = h.Player1;
        var enemyYeti = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5; high-Cost target is still unaffordable
        var spell = ToHand(q, "SW_440");
        q.UsedMana = q.BaseMana - 1; // exactly enough to pay SW_440; zero Mana remains afterwards
        var playTask = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id);
        Check(playTask != null && h.Process(playTask), "SW_440 fixture: played with zero Mana left after paying its cost");
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "SW_440 offers Discover even when no follow-up Mana remains");
        int negChoice = q.Choice.Choices.First(id => h.IdEntityDic[id].Card.Id == negCardId);
        PlayerDecisionProof.Answer(h, negChoice);
        h.ProcessTasks();
        h.DeathProcessingAndAuraUpdate();
        Check(q.HandZone.Any(c => c.Card.Id == negCardId), "SW_440 adds the unaffordable chosen minion to hand: " + negCardId);
        Check(q.BoardZone.Count == 0 && enemyYeti.Zone == q.Opponent.BoardZone && enemyYeti.Damage == 0,
            "SW_440 does not trigger the Deathrattle when remaining Mana is below its Cost (" + negCardId + ")");
    }

    // ---------------------------------------------------------------- ELEVENTH SLICE (ROUND 15)

    private static void LadyPrestor()
    {
        CheckIdentity("SW_078", 6, 6, 7);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        var yeti = (Minion)Entity.FromCard(p, Cards.FromId("CS2_182")); // 4/5 cost 4
        var ogre = (Minion)Entity.FromCard(p, Cards.FromId("CS2_200")); // 6/7 cost 6
        var silverback = (Minion)Entity.FromCard(p, Cards.FromId("CS2_127")); // 1/4 Taunt cost 3
        var fireball = (Spell)Entity.FromCard(p, Cards.FromId("CS2_029")); // spell cost 4
        p.DeckZone.Add(yeti);
        p.DeckZone.Add(ogre);
        p.DeckZone.Add(silverback);
        p.DeckZone.Add(fireball);
        Core2026Proof.Play(g, p, "SW_078");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_078"), "SW_078 Lady Prestor enters play");
        Check(p.DeckZone.Count == 4 && p.DeckZone.Contains(yeti) && p.DeckZone.Contains(ogre)
            && p.DeckZone.Contains(silverback),
            "SW_078 transforms deck minions in place without changing deck size or entity ids");
        Check(yeti.Card.IsRace(Race.DRAGON) && ogre.Card.IsRace(Race.DRAGON) && silverback.Card.IsRace(Race.DRAGON),
            "every transformed deck minion is now a Dragon: " + yeti.Card.Id + "," + ogre.Card.Id + "," + silverback.Card.Id);
        Check(yeti.Card.Type == CardType.MINION && yeti.AttackDamage == 4 && yeti.Health == 5 && yeti.Cost == 4,
            "SW_078 Dragon keeps the Yeti's original 4/5 stats and Cost 4, actual="
            + yeti.AttackDamage + "/" + yeti.Health + " cost " + yeti.Cost);
        Check(ogre.AttackDamage == 6 && ogre.Health == 7 && ogre.Cost == 6,
            "SW_078 Dragon keeps the Ogre's original 6/7 stats and Cost 6, actual="
            + ogre.AttackDamage + "/" + ogre.Health + " cost " + ogre.Cost);
        Check(silverback.AttackDamage == 1 && silverback.Health == 4 && silverback.Cost == 3,
            "SW_078 Dragon keeps the Silverback Patriarch's original 1/4 stats and Cost 3, actual="
            + silverback.AttackDamage + "/" + silverback.Health + " cost " + silverback.Cost);
        Check(fireball.Zone == p.DeckZone && fireball.Card.Id == "CS2_029" && fireball.Cost == 4,
            "SW_078 leaves non-minion deck cards (Fireball spell) untouched");
    }

    // ---------------------------------------------------------------- TWELFTH SLICE (ROUND 17)

    private static void Garrote()
    {
        CheckIdentity("SW_311", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        Core2026Proof.Play(g, p, "SW_311");
        Check(p.Opponent.Hero.Damage == 2,
            "SW_311 deals 2 damage to the enemy hero, actual=" + p.Opponent.Hero.Damage);
        Check(p.DeckZone.Count == 3 && p.DeckZone.All(c => c.Card.Id == "SW_311t"),
            "SW_311 shuffles 3 Bleeds into your deck, actual=" + p.DeckZone.Count);
        int[] expected = { 2, 4, 6 };
        int cumulative = 2;
        for (int i = 0; i < 3; i++)
        {
            var drawn = Generic.Draw(p);
            Check(drawn != null && drawn.Card.Id == "SW_311t", "SW_311 fixture: drew Bleed " + (i + 1));
            cumulative += expected[i];
            Check(p.Opponent.Hero.Damage == cumulative,
                "Bleed " + (i + 1) + " deals " + expected[i] + " to the enemy hero when drawn (cumulative "
                + cumulative + "), actual=" + p.Opponent.Hero.Damage);
            Check(p.HandZone.Count == 0, "Bleed " + (i + 1) + " is cast when drawn, not kept in hand");
        }
        Check(p.DeckZone.Count == 0 && p.Opponent.Hero.Damage == 14,
            "three Bleeds deal 2, 4 and 6 (total 14 including Garrote's 2), actual=" + p.Opponent.Hero.Damage);
    }

    // ---------------------------------------------------------------- THIRTEENTH SLICE (ROUND 17)

    private static void EnthusiasticBanker()
    {
        CheckIdentity("SW_069", 3, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        foreach (var card in p.SetasideZone.ToArray()) p.SetasideZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_182")));
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_200")));
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_029")));
        Core2026Proof.Play(g, p, "SW_069");
        var banker = p.BoardZone.Single(m => m.Card.Id == "SW_069");
        Core2026Proof.End(g);
        var storedFirst = p.SetasideZone.SingleOrDefault();
        Check(storedFirst != null && p.DeckZone.Count == 2 && p.HandZone.Count == 0,
            "SW_069 stores one random card from your deck at the end of your turn (deck 3 -> 2, hand stays empty)");
        Core2026Proof.End(g); // opponent's turn ends; the controller draws one card at the start of the next turn
        Check(p.SetasideZone.Count == 1 && p.HandZone.Count == 1 && p.DeckZone.Count == 1,
            "SW_069 does not store on the opponent's turn; only the normal turn draw moved a card (set-aside 1, hand 1, deck 1), actual="
            + p.SetasideZone.Count + "/" + p.HandZone.Count + "/" + p.DeckZone.Count);
        Core2026Proof.End(g); // end of the controller's second turn -> second store (the drawn card stays in hand)
        Check(p.DeckZone.Count == 0 && p.SetasideZone.Count == 2 && p.HandZone.Count == 1,
            "SW_069 stores another card at the end of the next turn (deck 1 -> 0, set-aside 2, normal draw still in hand), actual="
            + p.DeckZone.Count + "/" + p.SetasideZone.Count + "/" + p.HandZone.Count);
        var storedIds = p.SetasideZone.Select(c => c.Card.Id).OrderBy(id => id).ToArray();
        Core2026Proof.Kill(g, banker);
        var returned = p.HandZone.Select(c => c.Card.Id).OrderBy(id => id).ToArray();
        Check(p.HandZone.Count == 3 && storedIds.All(id => returned.Contains(id)) && returned.Except(storedIds).Count() == 1
            && p.SetasideZone.Count == 0 && p.DeckZone.Count == 0,
            "SW_069 Deathrattle adds all stored cards to your hand: stored=" + string.Join(",", storedIds)
            + " hand=" + string.Join(",", returned));
        Check(storedIds.Distinct().Count() == 2, "SW_069 stored two different deck cards across turns");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        foreach (var card in q.SetasideZone.ToArray()) q.SetasideZone.Remove(card);
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        Core2026Proof.Play(h, q, "SW_069");
        var banker2 = q.BoardZone.Single(m => m.Card.Id == "SW_069");
        Core2026Proof.End(h);
        Check(q.DeckZone.Count == 0 && q.SetasideZone.Count == 1, "SW_069 fixture: the single deck card was stored");
        Core2026Proof.End(h); // back to the controller's next turn
        Core2026Proof.End(h); // end of turn with an empty deck: nothing more to store
        Check(q.SetasideZone.Count == 1 && q.HandZone.Count == 0, "SW_069 stores nothing when the deck is empty");
        Core2026Proof.Kill(h, banker2);
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "CS2_182" && q.SetasideZone.Count == 0,
            "SW_069 Deathrattle returns the one stored card even after an empty-deck end step");
    }

    // ---------------------------------------------------------------- FOURTEENTH SLICE (ROUND 18)

    private static void EdwinDefiasKingpin()
    {
        CheckIdentity("DED_510", 4, 4, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_029"))); // Fireball
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_024"))); // Frostbolt
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_182"))); // Yeti
        p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("CS2_200"))); // Ogre
        Core2026Proof.Play(g, p, "DED_510");
        var edwin = p.BoardZone.Single(m => m.Card.Id == "DED_510");
        Check(edwin.AttackDamage == 4 && edwin.Health == 4, "DED_510 starts as a 4/4");
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == 3,
            "DED_510 Battlecry draws a card, actual hand=" + p.HandZone.Count + " deck=" + p.DeckZone.Count);
        Check(p.AppliedEnchantments != null && p.AppliedEnchantments.Any(e => e.Card.Id == "DED_510e"),
            "DED_510 arms the printed one-turn DED_510e Defias Supplies listener for the drawn card");
        var playedIds = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            Check(p.HandZone.Count == 1,
                "DED_510 chain step " + (i + 1) + " has exactly one drawn card in hand, actual=" + p.HandZone.Count);
            var card = p.HandZone[0];
            playedIds.Add(card.Card.Id);
            ICharacter target = card.Card.Type == CardType.SPELL ? p.Opponent.Hero : null;
            Core2026Proof.PlayEntity(g, p, card, target);
            int expected = 4 + 2 * (i + 1);
            Check(edwin.AttackDamage == expected && edwin.Health == expected,
                "DED_510 gains +2/+2 after playing drawn card " + (i + 1) + " (" + card.Card.Id + "), expected "
                + expected + "/" + expected + ", actual=" + edwin.AttackDamage + "/" + edwin.Health);
            Check(p.HandZone.Count == (i < 3 ? 1 : 0),
                "DED_510 repeats its draw after playing drawn card " + (i + 1) + ", hand=" + p.HandZone.Count);
            Check(p.AppliedEnchantments.Count(e => e.Card.Id == "DED_510e") == (i < 3 ? 1 : 0),
                "DED_510 keeps exactly one DED_510e listener while the chain continues (step " + (i + 1) + "), actual="
                + p.AppliedEnchantments.Count(e => e.Card.Id == "DED_510e"));
        }
        Check(edwin.AttackDamage == 12 && edwin.Health == 12 && p.HandZone.Count == 0 && p.DeckZone.Count == 0,
            "DED_510 chain played all four drawn cards: Edwin 12/12, hand and deck empty, actual="
            + edwin.AttackDamage + "/" + edwin.Health + " hand=" + p.HandZone.Count + " deck=" + p.DeckZone.Count);
        Check(playedIds.Distinct().Count() == 4, "DED_510 drew four successive deck cards: " + string.Join(",", playedIds));

        var h = NewGame(CardClass.ROGUE);
        var q = h.Player1;
        foreach (var card in q.DeckZone.ToArray()) q.DeckZone.Remove(card);
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_182")));
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_200")));
        q.DeckZone.Add(Entity.FromCard(q, Cards.FromId("CS2_127")));
        Core2026Proof.Play(h, q, "DED_510");
        var edwin2 = q.BoardZone.Single(m => m.Card.Id == "DED_510");
        var firstDrawn = q.HandZone.Single();
        Check(firstDrawn.Card.Type == CardType.MINION, "DED_510 expiry fixture: first drawn card is a minion");
        Core2026Proof.End(h); // end of turn: the printed one-turn DED_510e expires
        Check(q.AppliedEnchantments == null || !q.AppliedEnchantments.Any(e => e.Card.Id == "DED_510e"),
            "DED_510e expires at the end of the turn when the drawn card was not played");
        Core2026Proof.End(h); // back to the controller's next turn (normal draw adds a second hand card)
        Check(q.HandZone.Count == 2, "DED_510 expiry fixture: next turn hand has the held drawn card plus the normal draw");
        Core2026Proof.PlayEntity(h, q, firstDrawn);
        Check(edwin2.AttackDamage == 4 && edwin2.Health == 4,
            "DED_510 does not gain +2/+2 when the drawn card is played on a later turn, actual="
            + edwin2.AttackDamage + "/" + edwin2.Health);
        Check(q.HandZone.Count == 1 && q.DeckZone.Count == 1,
            "DED_510 does not draw another card when the drawn card is played on a later turn (hand 1, deck 1), actual="
            + q.HandZone.Count + "/" + q.DeckZone.Count);
    }

    // ---------------------------------------------------------------- FIFTEENTH SLICE (ROUND 18)

    private static void GoliathSneedsMasterpiece()
    {
        CheckIdentity("DED_525", 8, 8, 8);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ogre = Core2026Proof.Summon(p.Opponent, "CS2_200"); // 6/7
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "DED_525");
        Check(p.Choice != null && p.Choice.Choices.Count == 2,
            "DED_525 asks the player to pick the first rocket target among 2 enemy minions");
        PlayerDecisionProof.Answer(g, ogre.Id);
        Check(ogre.Damage == 2 && ogre.Zone == p.Opponent.BoardZone,
            "rocket 1 deals 2 damage to the chosen Ogre, actual=" + ogre.Damage);
        PlayerDecisionProof.Answer(g, ogre.Id);
        PlayerDecisionProof.Answer(g, ogre.Id);
        Check(ogre.Damage == 6 && ogre.Zone == p.Opponent.BoardZone,
            "rockets 2-3 pile onto the same chosen Ogre (total 6 damage), actual=" + ogre.Damage);
        PlayerDecisionProof.Answer(g, ogre.Id); // rocket 4: 8 total -> Ogre dies
        Check(ogre.Zone == p.Opponent.GraveyardZone, "rocket 4 kills the 6/7 Ogre after 8 total damage");
        Check(p.Choice != null && p.Choice.Choices.Count == 1 && p.Choice.Choices[0] == yeti.Id,
            "after the Ogre dies, the fifth rocket only offers the surviving Yeti");
        PlayerDecisionProof.Answer(g, yeti.Id);
        Check(p.Choice == null && yeti.Damage == 2 && yeti.Zone == p.Opponent.BoardZone,
            "rocket 5 deals 2 damage to the Yeti and the five-rocket Battlecry completes, actual Yeti damage=" + yeti.Damage);
        var goliath = p.BoardZone.Single(m => m.Card.Id == "DED_525");
        Check(goliath.AttackDamage == 8 && goliath.Health == 8, "DED_525 Goliath enters play as an 8/8");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "DED_525");
        Check(q.Choice == null && q.BoardZone.Any(m => m.Card.Id == "DED_525"),
            "DED_525 completes with no rocket targets when the enemy has no minions");
    }

    // ---------------------------------------------------------------- SIXTEENTH SLICE (ROUND 19)

    private static void FlightmasterDungar()
    {
        CheckIdentity("SW_079", 3, 3, 3);
        string[] adventurers = { "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4", "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8" };

        // Westfall: 1 turn -> summon a random 2/2 Adventurer.
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_079");
        var dungar = p.BoardZone.Single(m => m.Card.Id == "SW_079");
        Check(dungar.IsDormant && p.Choice != null && p.Choice.Choices.Count == 3,
            "SW_079 goes Dormant and offers three flightpath choices");
        var flightIds = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToArray();
        Check(flightIds.Contains("SW_079t") && flightIds.Contains("SW_079t2") && flightIds.Contains("SW_079t3"),
            "SW_079 offers Westfall, Ironforge and Eastern Plaguelands: " + string.Join(",", flightIds));
        int westfall = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == "SW_079t");
        PlayerDecisionProof.Answer(g, westfall);
        g.ProcessTasks();
        g.DeathProcessingAndAuraUpdate();
        Check(p.Choice == null && dungar.IsDormant && DormantRules.TurnsRemaining(dungar) == 1,
            "SW_079 Westfall chosen: Dormant immediately with 1 turn remaining, actual=" + DormantRules.TurnsRemaining(dungar));
        Core2026Proof.End(g); // controller's turn ends; opponent's turn begins
        Check(dungar.IsDormant, "SW_079 Westfall stays Dormant through the opponent's turn");
        Core2026Proof.End(g); // opponent's turn ends; controller's next turn begins -> 1 turn completes
        Check(!dungar.IsDormant && dungar.Zone == p.BoardZone,
            "SW_079 Westfall awakens at the start of the next turn");
        var adventurer = p.BoardZone.SingleOrDefault(m => m.Card.Id != "SW_079");
        Check(adventurer != null && adventurers.Contains(adventurer.Card.Id)
            && adventurer.AttackDamage == 2 && adventurer.Health == 2,
            "SW_079 Westfall awakens with a random 2/2 Adventurer: " + (adventurer?.Card.Id ?? "<none>")
            + " " + (adventurer?.AttackDamage ?? 0) + "/" + (adventurer?.Health ?? 0));

        // Ironforge: 3 turns -> restore 10 Health to the hero.
        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "SW_079");
        var ironDungar = q.BoardZone.Single(m => m.Card.Id == "SW_079");
        q.Hero.Damage = 15; // 15 Health missing; restoring 10 leaves 5 damage
        int ironforge = q.Choice.Choices.First(id => h.IdEntityDic[id].Card.Id == "SW_079t2");
        PlayerDecisionProof.Answer(h, ironforge);
        h.ProcessTasks();
        h.DeathProcessingAndAuraUpdate();
        Check(q.Choice == null && ironDungar.IsDormant && DormantRules.TurnsRemaining(ironDungar) == 3,
            "SW_079 Ironforge chosen: Dormant for 3 turns, actual=" + DormantRules.TurnsRemaining(ironDungar));
        Core2026Proof.End(h);
        Core2026Proof.End(h);
        Check(ironDungar.IsDormant && DormantRules.TurnsRemaining(ironDungar) == 2 && q.Hero.Damage == 15,
            "SW_079 Ironforge still Dormant after 1 completed turn (remaining " + DormantRules.TurnsRemaining(ironDungar) + ")");
        Core2026Proof.End(h);
        Core2026Proof.End(h);
        Check(ironDungar.IsDormant && DormantRules.TurnsRemaining(ironDungar) == 1 && q.Hero.Damage == 15,
            "SW_079 Ironforge still Dormant after 2 completed turns (remaining " + DormantRules.TurnsRemaining(ironDungar) + ")");
        Core2026Proof.End(h);
        Core2026Proof.End(h);
        Check(!ironDungar.IsDormant && q.Hero.Damage == 5,
            "SW_079 Ironforge awakens after 3 turns and restores 10 Health (15 damage -> 5), actual damage=" + q.Hero.Damage);

        // Eastern Plaguelands: 5 turns -> deal 12 damage randomly split among enemies.
        var k = NewGame(CardClass.MAGE);
        var r = k.Player1;
        Core2026Proof.Play(k, r, "SW_079");
        var plagueDungar = r.BoardZone.Single(m => m.Card.Id == "SW_079");
        int plague = r.Choice.Choices.First(id => k.IdEntityDic[id].Card.Id == "SW_079t3");
        PlayerDecisionProof.Answer(k, plague);
        k.ProcessTasks();
        k.DeathProcessingAndAuraUpdate();
        Check(r.Choice == null && plagueDungar.IsDormant && DormantRules.TurnsRemaining(plagueDungar) == 5,
            "SW_079 Eastern Plaguelands chosen: Dormant for 5 turns, actual=" + DormantRules.TurnsRemaining(plagueDungar));
        for (int completed = 1; completed <= 4; completed++)
        {
            Core2026Proof.End(k);
            Core2026Proof.End(k);
            Check(plagueDungar.IsDormant && DormantRules.TurnsRemaining(plagueDungar) == 5 - completed
                && r.Opponent.Hero.Damage == 0,
                "SW_079 Eastern Plaguelands still Dormant after " + completed + " completed turn(s), remaining="
                + DormantRules.TurnsRemaining(plagueDungar));
        }
        Core2026Proof.End(k);
        Core2026Proof.End(k); // fifth turn completes -> awaken and fire the 12-damage split
        Check(!plagueDungar.IsDormant && r.Opponent.Hero.Damage == 12,
            "SW_079 Eastern Plaguelands awakens after 5 turns and deals 12 damage randomly split among enemies (only enemy hero is an enemy here), actual="
            + r.Opponent.Hero.Damage);
    }
}
