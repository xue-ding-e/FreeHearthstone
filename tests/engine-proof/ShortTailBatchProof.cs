using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.Wild;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>
/// Runtime proofs for WildShortTailBatch: small tail cards across Alterac Valley, Stormwind,
/// Darkmoon Faire and March of the Lich King that build only on shared engine primitives.
/// </summary>
internal static class ShortTailBatchProof
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception("short tail: " + message);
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
        HeavyPlate();
        CargoGuard();
        Peasant();
        HarborScamp();
        HeraldOfLokholar();
        Windchill();
        ArmorVendor();
        RicochetShot();
        TrinketTracker();
        PiggybackImp();
        ColdtoothYeti();
        ImpatientShopkeep();
        LightbringersHammer();
        Sleetbreaker();
        SnowfallGuardian();
        HumongousOwl();
        CostumedSinger();
        Workhorse();
        MetalDetector();
        IncorporealCorporal();
        ScourgeRager();
        AirGuitarist();
        FanClub();
        DanceFloor();
        FuriousHowl();
        BunchOfBananas();
        IceRevenant();
        InfernalStapler();
        AlloyAdvisor();
        CashCow();
        EatTheImp();
        Cryopractor();
        ImployeeOfTheMonth();
        SailboatCaptain();
        SpreadTheWord();
        SplittingSpacerock();
        FirstContact();
        BlackHole();
        GrimtotemBuzzkill();
        Meltemental();
        StockadesGuard();
        GorlocRavager();
        TreasureGuard();
        FrostwolfWarmaster();
        HonorChaser();
        Floecaster();
        BarrensTrapper();
        SelflessSidekick();
        Felgorger();
        FrozenBuckler();
        RisingWaves();
        ArkoniteRevelation();
        MaleficRook();
        AudioAmplifier();
        SoldiersCaravan();
        WhetstoneHatchet();
        Deadline();
        MysteryWinner();
        DeviateDreadfang();
        ApothecarysCaravan();
        GhuunTheBloodGod();
        Console.WriteLine("PASS short tail: 61 cards (29 prior + WORK_019 VAC_939 VAC_327 WORK_009 VAC_937 ETC_384 GDB_331 GDB_864 GDB_126 JAM_035 VAC_328 + SW_067 TSC_034 TSC_938 AV_134 AV_321 + WC_806 + BAR_082 WC_029 SW_043 + AV_109 VAC_953 + GDB_852 TOY_526 + ETC_087 BAR_871 WC_025 + WORK_007 + DMF_122 WC_036 BAR_912 + DMF_056)");
    }

    private static void HeavyPlate()
    {
        CheckIdentity("SW_094", 3, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_094");
        Check(p.Hero.Armor == 8, "SW_094 Heavy Plate gains 8 Armor");
        Check(Cards.FromId("SW_094")[GameTag.TRADEABLE] == 1, "SW_094 carries the printed Tradeable tag");
    }

    private static void CargoGuard()
    {
        CheckIdentity("SW_030", 3, 2, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_030");
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_030"), "SW_030 Cargo Guard enters play");
        Check(p.Hero.Armor == 0, "SW_030 has not granted Armor before end of turn");
        Core2026Proof.End(g);
        Check(p.Hero.Armor == 3, "SW_030 grants 3 Armor at end of the controller's turn");
    }

    private static void Peasant()
    {
        CheckIdentity("SW_319", 1, 2, 1);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "SW_319");
        Check(p.Hero.Armor == 0 && p.BoardZone.Any(m => m.Card.Id == "SW_319"), "SW_319 Peasant enters play");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.DeckZone.Count == deckBefore - 2 && p.HandZone.Count == 2,
            "SW_319 adds one extra draw at the start of its controller's turn (normal turn draw + Peasant draw)");
    }

    private static void HarborScamp()
    {
        CheckIdentity("SW_029", 2, 2, 2);
        var positive = NewGame(CardClass.WARRIOR, Deck("CS2_146"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "SW_029");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_146" && p.HandZone.Single().Card.IsRace(Race.PIRATE),
            "SW_029 Harbor Scamp draws a Pirate from the deck");
        var negative = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "SW_029");
        Check(q.DeckZone.Count == all && q.HandZone.Count == 0, "SW_029 does not draw a non-Pirate");
    }

    private static void HeraldOfLokholar()
    {
        CheckIdentity("AV_101", 4, 3, 5);
        var positive = NewGame(CardClass.MAGE, Deck("CS2_024"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "AV_101");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_024",
            "AV_101 Herald of Lokholar draws a Frost spell (Frostbolt)");
        var negative = NewGame(CardClass.MAGE, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "AV_101");
        Check(q.DeckZone.Count == all && q.HandZone.Count == 0, "AV_101 does not draw a non-spell");
    }

    private static void Windchill()
    {
        CheckIdentity("AV_266", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int deck = p.DeckZone.Count;
        var card = Core2026Proof.Add(p, "AV_266");
        Core2026Proof.PlayEntity(g, p, card, enemy);
        Check(card.Zone == p.GraveyardZone, "AV_266 Windchill resolves");
        Check(enemy.IsFrozen, "AV_266 Freezes its minion target");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_182", "AV_266 draws one card");
    }

    private static void ArmorVendor()
    {
        CheckIdentity("YOP_032", 1, 1, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "YOP_032");
        Check(p.Hero.Armor == 4 && p.Opponent.Hero.Armor == 4, "YOP_032 Armor Vendor gives 4 Armor to each hero");
    }

    private static void RicochetShot()
    {
        CheckIdentity("RLK_818", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_818");
        Check(p.Opponent.Hero.Damage == 3, "RLK_818 Ricochet Shot deals 1 damage three times when the enemy hero is the only enemy");
    }

    private static void TrinketTracker()
    {
        CheckIdentity("NX2_014", 1, 1, 1);
        var positive = NewGame(CardClass.HUNTER, Deck("CS2_027"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "NX2_014");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_027",
            "NX2_014 Trinket Tracker draws a 1-Cost spell");
        var negative = NewGame(CardClass.HUNTER, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "NX2_014");
        Check(q.DeckZone.Count == all && q.HandZone.Count == 0, "NX2_014 does not draw a non-spell");
    }

    private static void PiggybackImp()
    {
        CheckIdentity("AV_309", 3, 4, 1);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "AV_309");
        var imp = p.BoardZone.Single(m => m.Card.Id == "AV_309");
        Core2026Proof.Kill(g, imp);
        Check(!p.BoardZone.Contains(imp), "AV_309 Piggyback Imp dies");
        var token = p.BoardZone.SingleOrDefault(m => m.Card.Id == "AV_309t");
        Check(token != null && token.AttackDamage == 4 && token.Health == 1 && token.Controller == p,
            "AV_309 Deathrattle summons the 4/1 Imp token");
    }

    private static void ColdtoothYeti()
    {
        CheckIdentity("AV_201", 3, 1, 5);
        var plain = NewGame(CardClass.ROGUE);
        var p = plain.Player1;
        Core2026Proof.Play(plain, p, "AV_201");
        Check(p.BoardZone.Single(m => m.Card.Id == "AV_201").AttackDamage == 1,
            "AV_201 Coldtooth Yeti has 1 Attack without Combo");
        var g = NewGame(CardClass.ROGUE);
        var q = g.Player1;
        Core2026Proof.Play(g, q, "CS2_231");
        Core2026Proof.Play(g, q, "AV_201");
        Check(q.BoardZone.Single(m => m.Card.Id == "AV_201").AttackDamage == 4,
            "AV_201 Combo grants +3 Attack");
    }

    private static void ImpatientShopkeep()
    {
        CheckIdentity("SW_055", 3, 3, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_055");
        var shopkeep = p.BoardZone.Single(m => m.Card.Id == "SW_055");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Check(shopkeep.IsRush && !shopkeep.IsExhausted && shopkeep.AttackDamage == 3 && shopkeep.Health == 3,
            "SW_055 Impatient Shopkeep enters with Rush ready");
        Check(Cards.FromId("SW_055")[GameTag.TRADEABLE] == 1, "SW_055 carries the printed Tradeable tag");
        Core2026Proof.Attack(g, shopkeep, enemy);
        Check(enemy.Damage == 3 && shopkeep.IsExhausted, "SW_055 can attack a minion immediately with Rush");
    }

    private static void LightbringersHammer()
    {
        CheckIdentity("SW_314", 3, 3, 2, CardType.WEAPON);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "SW_314");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "SW_314" && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "SW_314 equips as a 3/2 weapon");
        Check(weapon[GameTag.LIFESTEAL] == 1, "SW_314 keeps the printed Lifesteal tag");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target is Hero),
            "SW_314 hero cannot attack the enemy hero while it is equipped");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == enemy),
            "SW_314 hero can still attack an enemy minion");
    }

    private static void Sleetbreaker()
    {
        CheckIdentity("AV_260", 2, 3, 2);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "AV_260");
        Check(p.BoardZone.Any(m => m.Card.Id == "AV_260"), "AV_260 Sleetbreaker enters play");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "AV_266",
            "AV_260 Battlecry adds a Windchill to hand");
    }

    private static void SnowfallGuardian()
    {
        CheckIdentity("AV_255", 6, 5, 5);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var friend = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var wisp = Core2026Proof.Summon(p.Opponent, "CS2_231");
        Core2026Proof.Play(g, p, "AV_255");
        var guardian = p.BoardZone.Single(m => m.Card.Id == "AV_255");
        Check(friend.IsFrozen && enemy.IsFrozen && wisp.IsFrozen, "AV_255 Battlecry Freezes all other minions");
        Check(!guardian.IsFrozen, "AV_255 does not Freeze itself");
    }

    private static void HumongousOwl()
    {
        CheckIdentity("AV_704", 7, 8, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "AV_704");
        var owl = p.BoardZone.Single(m => m.Card.Id == "AV_704");
        Core2026Proof.Kill(g, owl);
        Check(p.Opponent.Hero.Damage == 8, "AV_704 Deathrattle deals 8 damage to the only enemy (hero)");
    }

    private static void CostumedSinger()
    {
        CheckIdentity("JAM_001", 1, 1, 1);
        var g = NewGame(CardClass.MAGE, Deck("EX1_287"));
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "JAM_001");
        Core2026Proof.End(g);
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "EX1_287",
            "JAM_001 Costumed Singer draws a Secret at end of turn");
    }

    private static void Workhorse()
    {
        CheckIdentity("WORK_018", 3, 4, 2);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_018");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "WORK_018"));
        var ponies = p.BoardZone.Where(m => m.Card.Id == "WORK_018t").ToArray();
        Check(ponies.Length == 2 && ponies.All(m => m.AttackDamage == 2 && m.Health == 1),
            "WORK_018 Deathrattle summons two 2/1 Ponies");
    }

    private static void MetalDetector()
    {
        CheckIdentity("VAC_330", 3, 3, 2, CardType.WEAPON);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_330");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "VAC_330" && weapon.AttackDamage == 3 && weapon.Durability == 2,
            "VAC_330 equips as a 3/2 weapon");
        weapon.ToBeDestroyed = true;
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "GAME_005",
            "VAC_330 Deathrattle adds The Coin to hand");
    }

    private static void IncorporealCorporal()
    {
        CheckIdentity("RLK_117", 2, 5, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_117");
        var corporal = p.BoardZone.Single(m => m.Card.Id == "RLK_117");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, corporal, enemy);
        Check(enemy.Zone == p.Opponent.GraveyardZone, "RLK_117 deals its 5 attack damage to the defender");
        Check(corporal.Zone == p.GraveyardZone && !p.BoardZone.Contains(corporal),
            "RLK_117 destroys itself after attacking");
    }

    private static void ScourgeRager()
    {
        CheckIdentity("RLK_900", 3, 5, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "RLK_900");
        Check(!p.BoardZone.Any(m => m.Card.Id == "RLK_900" && m.Health == 4), "RLK_900 dies from its own Battlecry");
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "RLK_900");
        Check(reborn != null && reborn.Health == 1 && reborn[GameTag.REBORN] == 0 && reborn[GameTag.HAS_BEEN_REBORN] == 1,
            "RLK_900 returns as a 1-Health Reborn copy without Reborn");
    }

    private static void AirGuitarist()
    {
        CheckIdentity("ETC_102", 1, 1, 1);
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_314");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 2, "base weapon starts with 2 Durability");
        Core2026Proof.Play(g, p, "ETC_102");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_314" && p.Hero.Weapon.Durability == 3 && p.Hero.Weapon.AttackDamage == 3,
            "ETC_102 Battlecry gives the equipped weapon +1 Durability only");
    }

    private static void FanClub()
    {
        CheckIdentity("ETC_449", 1, 0, 0, CardType.LOCATION);
        var g = LocationProofs.Game();
        var p = g.Player1;
        var club = LocationProofs.Play(p, "ETC_449");
        var ally = LocationProofs.Minion(p, "CS2_182");
        var enemy = LocationProofs.Minion(p.Opponent, "CS2_182");
        ally.Damage = 5;
        p.Hero.Damage = 5;
        enemy.Damage = 2;
        LocationProofs.Use(club);
        Check(ally.Damage == 2 && p.Hero.Damage == 2, "ETC_449 restores 3 Health to all friendly characters");
        Check(enemy.Damage == 2 && p.Opponent.Hero.Damage == 0, "ETC_449 leaves enemy characters untouched");
    }

    private static void DanceFloor()
    {
        CheckIdentity("JAM_009", 2, 0, 0, CardType.LOCATION);
        var g = LocationProofs.Game();
        var p = g.Player1;
        var floor = LocationProofs.Play(p, "JAM_009");
        var ally = LocationProofs.Minion(p, "CS2_182");
        Check(!ally.IsRush, "minion has no Rush before Dance Floor is used");
        LocationProofs.Use(floor);
        Check(ally.IsRush, "JAM_009 gives friendly minions Rush");
    }

    private static void FuriousHowl()
    {
        CheckIdentity("ONY_008", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "ONY_008");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == deck - 3,
            "ONY_008 Furious Howl draws until the hand has at least three cards");
        var more = NewGame(CardClass.HUNTER);
        var q = more.Player1;
        Core2026Proof.Add(q, "CS2_182");
        Core2026Proof.Add(q, "CS2_182");
        Check(q.HandZone.Count == 2, "Furious Howl setup hand has two cards");
        int deck2 = q.DeckZone.Count;
        Core2026Proof.Play(more, q, "ONY_008");
        Check(q.HandZone.Count == 3 && q.DeckZone.Count == deck2 - 1,
            "ONY_008 draws one card when the hand already has two other cards");
    }

    private static void BunchOfBananas()
    {
        CheckIdentity("ETC_201", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p, "CS2_182");
        var first = Core2026Proof.Play(g, p, "ETC_201", target);
        Check(target.AttackDamage == 5 && target.Health == 6, "ETC_201 gives +1/+1");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "ETC_201t" && p.HandZone.Single().Cost == 1,
            "ETC_201 adds the second banana ETC_201t to hand");
        var second = p.HandZone.Single();
        Core2026Proof.PlayEntity(g, p, second, target);
        Check(target.AttackDamage == 6 && target.Health == 7, "second banana gives another +1/+1");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "ETC_201t2" && p.HandZone.Single().Cost == 1,
            "second banana adds the final ETC_201t2 to hand");
        Core2026Proof.PlayEntity(g, p, p.HandZone.Single(), target);
        Check(target.AttackDamage == 7 && target.Health == 8 && p.HandZone.Count == 0,
            "third banana gives +1/+1 and does not add another card");
    }

    private static void IceRevenant()
    {
        CheckIdentity("AV_127", 4, 4, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "AV_127");
        var revenant = p.BoardZone.Single(m => m.Card.Id == "AV_127");
        Core2026Proof.Play(g, p, "CS2_024", p.Opponent.Hero);
        Check(revenant.AttackDamage == 6 && revenant.Health == 7, "AV_127 gains +2/+2 after a Frost spell");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(revenant.AttackDamage == 6 && revenant.Health == 7, "AV_127 ignores a non-Frost spell");
    }

    private static void InfernalStapler()
    {
        CheckIdentity("WORK_016", 3, 3, 3, CardType.WEAPON);
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_016");
        var weapon = p.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == "WORK_016" && weapon.AttackDamage == 3 && weapon.Durability == 3,
            "WORK_016 equips as a 3/3 weapon");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "Infernal Stapler hero attack accepted");
        Check(p.Opponent.Hero.Damage == 3, "Infernal Stapler deals its 3 weapon damage to the enemy hero");
        Check(p.Hero.Damage == 3, "WORK_016 deals 3 damage to its own hero after the attack");
    }

    private static void AlloyAdvisor()
    {
        CheckIdentity("WORK_023", 4, 2, 6);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_023");
        var advisor = p.BoardZone.Single(m => m.Card.Id == "WORK_023");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.End(g);
        Core2026Proof.Attack(g, enemy, advisor);
        Check(advisor.Damage == 4 && advisor.Zone == p.BoardZone, "WORK_023 survives the 4-damage attack at 2 Health");
        Check(p.Hero.Armor == 3, "WORK_023 grants 3 Armor whenever it takes damage");
    }

    private static void CashCow()
    {
        CheckIdentity("WORK_019", 5, 3, 7);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WORK_019");
        var cow = p.BoardZone.Single(m => m.Card.Id == "WORK_019");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.End(g);
        Core2026Proof.Attack(g, enemy, cow);
        Check(cow.Damage == 4 && cow.Zone == p.BoardZone, "WORK_019 Cash Cow survives the attack with Taunt");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "GAME_005",
            "WORK_019 gives The Coin whenever it takes damage");
    }

    private static void EatTheImp()
    {
        CheckIdentity("VAC_939", 2, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        int deck = p.DeckZone.Count;
        var spell = Core2026Proof.Add(p, "VAC_939");
        Core2026Proof.PlayEntity(g, p, spell, ally);
        Check(ally.Zone == p.GraveyardZone && !p.BoardZone.Contains(ally), "VAC_939 destroys the targeted friendly minion");
        Check(p.HandZone.Count == 3 && p.DeckZone.Count == deck - 3 && p.HandZone.All(c => c.Card.Id == "CS2_182"),
            "VAC_939 draws three cards after destroying the friendly minion");
    }

    private static void Cryopractor()
    {
        CheckIdentity("VAC_327", 3, 3, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "VAC_327", enemy);
        Check(enemy.Zone == p.Opponent.BoardZone && enemy.AttackDamage == 7 && enemy.Health == 8 && enemy.IsFrozen,
            "VAC_327 gives the target +3/+3 and Freezes it");
    }

    private static void ImployeeOfTheMonth()
    {
        CheckIdentity("WORK_009", 2, 3, 2);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(!ally.HasLifeSteal, "target has no Lifesteal before WORK_009");
        Core2026Proof.Play(g, p, "WORK_009", ally);
        Check(ally.HasLifeSteal && ally[GameTag.LIFESTEAL] == 1, "WORK_009 gives a friendly minion Lifesteal");
    }

    private static void SailboatCaptain()
    {
        CheckIdentity("VAC_937", 3, 2, 4);
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var pirate = Core2026Proof.Summon(p, "CS2_146");
        Check(pirate.Card.IsRace(Race.PIRATE) && pirate[GameTag.WINDFURY] == 0, "CS2_146 is a Pirate without Windfury");
        Core2026Proof.Play(g, p, "VAC_937", pirate);
        Check(pirate[GameTag.WINDFURY] == 1, "VAC_937 gives a friendly Pirate Windfury");
    }

    private static void SpreadTheWord()
    {
        CheckIdentity("ETC_384", 4, 0, 0, CardType.SPELL);
        var plain = NewGame(CardClass.DRUID);
        var plainCard = Core2026Proof.Add(plain.Player1, "ETC_384");
        Check(plainCard.Cost == 4, "ETC_384 costs 4 with a 0-Attack hero");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "SW_314");
        Check(p.Hero.AttackDamage == 3, "equipped weapon gives the hero 3 Attack");
        g.AuraUpdate();
        var spell = Core2026Proof.Add(p, "ETC_384");
        Check(spell.Cost == 1, "ETC_384 costs (1) less for each point of hero Attack (4 - 3 = 1)");
        int deck = p.DeckZone.Count;
        Core2026Proof.PlayEntity(g, p, spell);
        Check(p.DeckZone.Count == deck - 2 && p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "CS2_182"),
            "ETC_384 draws two cards");
    }

    private static void SplittingSpacerock()
    {
        CheckIdentity("GDB_331", 8, 8, 8);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GDB_331");
        var rock = p.BoardZone.Single(m => m.Card.Id == "GDB_331");
        Core2026Proof.Kill(g, rock);
        var boulders = p.BoardZone.Where(m => m.Card.Id == "GDB_331t1" && m.AttackDamage == 4 && m.Health == 4).ToArray();
        Check(boulders.Length == 2, "GDB_331 Deathrattle summons two 4/4 Splitting Boulders");
        foreach (var boulder in boulders) Core2026Proof.Kill(g, boulder);
        var debris = p.BoardZone.Where(m => m.Card.Id == "GDB_331t2" && m.AttackDamage == 2 && m.Health == 2).ToArray();
        Check(debris.Length == 4, "each Splitting Boulder Deathrattle summons two 2/2 Debris");
        foreach (var pebble in debris) Core2026Proof.Kill(g, pebble);
        Check(p.BoardZone.Count(m => m.Card.Id == "GDB_331t3" && m.AttackDamage == 1 && m.Health == 1) == 7,
            "1/1 pebbles fill all seven board slots (four 2/2 deaths would summon eight; board limit is seven)");
    }

    private static void FirstContact()
    {
        CheckIdentity("GDB_864", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GDB_864");
        Check(p.BoardZone.Count == 2 && p.BoardZone.All(m => m.Card.Cost == 1), "GDB_864 summons two random 1-Cost minions");
        Check(p.OverloadOwed == 1, "GDB_864 Overloads (1)");
    }

    private static void BlackHole()
    {
        CheckIdentity("GDB_126", 8, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var friendYeti = Core2026Proof.Summon(p, "CS2_182");
        var friendDemon = Core2026Proof.Summon(p, "EX1_319");
        var enemyYeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var enemyDemon = Core2026Proof.Summon(p.Opponent, "EX1_319");
        Core2026Proof.Play(g, p, "GDB_126");
        Check(friendYeti.Zone == p.GraveyardZone && enemyYeti.Zone == p.Opponent.GraveyardZone,
            "GDB_126 destroys every non-Demon minion on both boards");
        Check(friendDemon.Zone == p.BoardZone && enemyDemon.Zone == p.Opponent.BoardZone,
            "GDB_126 spares Demons on both boards");
    }

    private static void GrimtotemBuzzkill()
    {
        CheckIdentity("JAM_035", 4, 5, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var weapon = Core2026Proof.Add(p, "SW_314");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "JAM_035");
        Check(p.DiscardedEntities.Contains(weapon.Id) && !p.HandZone.Contains(weapon),
            "JAM_035 discards the weapon card in hand");
        Check(p.DeckZone.Count == deck - 3 && p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "CS2_182"),
            "JAM_035 draws three cards after discarding a weapon");

        var none = NewGame(CardClass.WARRIOR);
        var q = none.Player1;
        int untouched = q.DeckZone.Count;
        Core2026Proof.Play(none, q, "JAM_035");
        Check(q.DeckZone.Count == untouched && q.HandZone.Count == 0, "JAM_035 draws nothing without a weapon to discard");
    }

    private static void Meltemental()
    {
        CheckIdentity("VAC_328", 3, 3, 8);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "VAC_328");
        var elemental = p.BoardZone.Single(m => m.Card.Id == "VAC_328");
        Check(elemental.IsFrozen && elemental[GameTag.TAUNT] == 1, "VAC_328 enters play Frozen with Taunt");
        Core2026Proof.End(g);
        Check(elemental.IsFrozen, "VAC_328 stays Frozen during the opponent's turn");
        Core2026Proof.End(g);
        Check(elemental.IsFrozen, "VAC_328 is Frozen again at the start of its controller's turn");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == elemental.Id),
            "permanently Frozen VAC_328 cannot attack");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(elemental.IsFrozen, "VAC_328 remains Frozen across complete turn cycles");
    }

    private static void StockadesGuard()
    {
        CheckIdentity("SW_067", 1, 1, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(!ally.HasTaunt, "target has no Taunt before SW_067");
        Core2026Proof.Play(g, p, "SW_067", ally);
        Check(ally.HasTaunt && ally[GameTag.TAUNT] == 1, "SW_067 gives a friendly minion Taunt");
    }

    private static void GorlocRavager()
    {
        CheckIdentity("TSC_034", 5, 4, 3);
        Check(Cards.FromId("CS2_168").IsRace(Race.MURLOC), "CS2_168 is a Murloc");
        var positive = NewGame(CardClass.HUNTER, Deck("CS2_168"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "TSC_034");
        Check(p.DeckZone.Count == deck - 3 && p.HandZone.Count == 3 && p.HandZone.All(c => c.Card.Id == "CS2_168"),
            "TSC_034 Gorloc Ravager draws three Murlocs");
        var negative = NewGame(CardClass.HUNTER, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "TSC_034");
        Check(q.DeckZone.Count == all && q.HandZone.Count == 0, "TSC_034 does not draw non-Murlocs");
    }

    private static void TreasureGuard()
    {
        CheckIdentity("TSC_938", 3, 1, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "TSC_938");
        var guard = p.BoardZone.Single(m => m.Card.Id == "TSC_938");
        Check(guard.HasTaunt, "TSC_938 Treasure Guard has Taunt");
        Core2026Proof.Kill(g, guard);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_182" && p.DeckZone.Count == deck - 1,
            "TSC_938 Deathrattle draws one card");
    }

    private static void FrostwolfWarmaster()
    {
        CheckIdentity("AV_134", 4, 3, 3);
        var plain = NewGame(CardClass.MAGE);
        Check(Core2026Proof.Add(plain.Player1, "AV_134").Cost == 4, "AV_134 starts at cost 4 before other cards are played");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_231");
        Core2026Proof.Play(g, p, "CS2_231");
        Check(p.NumCardsPlayedThisTurn == 2, "two cards played this turn");
        g.AuraUpdate();
        var warmaster = Core2026Proof.Add(p, "AV_134");
        Check(warmaster.Cost == 2, "AV_134 costs (1) less for each card played this turn (4 - 2 = 2)");
    }

    private static void HonorChaser()
    {
        CheckIdentity("AV_321", 3, 4, 3);
        var positive = NewGame(CardClass.WARRIOR);
        var p = positive.Player1;
        Core2026Proof.Play(positive, p, "AV_321");
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "TSC_938");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_182" && p.DeckZone.Count == deck - 1,
            "AV_321 draws a card after a friendly Taunt minion is played");
        var negative = NewGame(CardClass.WARRIOR);
        var q = negative.Player1;
        Core2026Proof.Play(negative, q, "AV_321");
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "CS2_182");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == all, "AV_321 does not draw after a non-Taunt minion");
    }

    private static void Floecaster()
    {
        CheckIdentity("WC_806", 6, 5, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var first = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var second = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var card = Core2026Proof.Add(p, "WC_806");
        Check(card.Cost == 6, "WC_806 costs 6 with no Frozen enemy");
        first.IsFrozen = true;
        p.Opponent.Hero.IsFrozen = true;
        g.AuraUpdate();
        Check(card.Cost == 2, "WC_806 costs (2) less per Frozen enemy (2 Frozen enemies: 6 - 4 = 2)");
        second.IsFrozen = true;
        g.AuraUpdate();
        Check(card.Cost == 0, "WC_806 cost is clamped at 0 with three Frozen enemies");
    }

    private static void BarrensTrapper()
    {
        CheckIdentity("BAR_082", 3, 2, 4);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var deathrattle = Core2026Proof.Add(p, "EX1_556");
        var plain = Core2026Proof.Add(p, "CS2_182");
        Check(deathrattle.Cost == 3 && plain.Cost == 4, "base costs before Barrens Trapper");
        Core2026Proof.Play(g, p, "BAR_082");
        g.AuraUpdate();
        Check(deathrattle.Cost == 2, "BAR_082 reduces Deathrattle cards in hand by (1)");
        Check(plain.Cost == 4, "BAR_082 does not reduce non-Deathrattle cards");
    }

    private static void SelflessSidekick()
    {
        CheckIdentity("WC_029", 7, 6, 6);
        var positive = NewGame(CardClass.WARRIOR, Deck("SW_314"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "WC_029");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "SW_314" && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Weapon.Durability == 2,
            "WC_029 equips the weapon drawn from the deck");
        Check(p.DeckZone.Count == deck - 1, "WC_029 removes the equipped weapon from the deck");

        var negative = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "WC_029");
        Check(q.Hero.Weapon == null && q.DeckZone.Count == all, "WC_029 does nothing when the deck contains no weapon");
    }

    private static void Felgorger()
    {
        CheckIdentity("SW_043", 4, 4, 3);
        var positive = NewGame(CardClass.DEMONHUNTER, Deck("SW_040"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "SW_043");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "SW_040",
            "SW_043 Felgorger draws a Fel spell");
        Check(p.HandZone.Single().Cost == 0, "SW_043 reduces the drawn Fel spell's Cost by (2) (SW_040: 2 -> 0)");
        var negative = NewGame(CardClass.DEMONHUNTER, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "SW_043");
        Check(q.DeckZone.Count == all && q.HandZone.Count == 0, "SW_043 does not draw a non-Fel spell");
    }

    private static void FrozenBuckler()
    {
        CheckIdentity("AV_109", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("AV_109e").Type == CardType.ENCHANTMENT && Cards.FromId("AV_109e").Name == "Chilly", "AV_109e Chilly enchant exists");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "AV_109");
        Check(p.Hero.Armor == 10, "AV_109 Frozen Buckler grants 10 Armor");
        Core2026Proof.End(g);
        Check(p.Hero.Armor == 10, "AV_109 does not lose Armor during the opponent's turn");
        Core2026Proof.End(g);
        Check(p.Hero.Armor == 5, "AV_109 loses 5 Armor at the start of your next turn (10 -> 5)");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.Hero.Armor == 5, "AV_109e only fires once");
    }

    private static void RisingWaves()
    {
        CheckIdentity("VAC_953", 3, 0, 0, CardType.SPELL);
        var noDeath = NewGame(CardClass.MAGE);
        var p = noDeath.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(noDeath, p, "VAC_953");
        Check(ally.Health == 1 && enemy.Health == 1 && p.BoardZone.Contains(ally) && p.Opponent.BoardZone.Contains(enemy),
            "VAC_953 deals 2 damage twice to all minions when none die (4/5 -> 1/5)");

        var died = NewGame(CardClass.MAGE);
        var q = died.Player1;
        var wisp = Core2026Proof.Summon(q, "CS2_231");
        var survivor = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(died, q, "VAC_953");
        Check(!q.BoardZone.Contains(wisp) && wisp.Zone.Type != Zone.PLAY, "VAC_953 first wave kills a 1-Health minion");
        Check(survivor.Health == 3 && q.Opponent.BoardZone.Contains(survivor),
            "VAC_953 does not deal the second 2 damage when a minion died (4/5 -> 3/5)");
    }

    private static void ArkoniteRevelation()
    {
        CheckIdentity("GDB_852", 1, 0, 0, CardType.SPELL);
        var positive = NewGame(CardClass.DRUID, Deck("CS2_029"));
        var p = positive.Player1;
        int deck = p.DeckZone.Count;
        Core2026Proof.Play(positive, p, "GDB_852");
        Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "CS2_029",
            "GDB_852 Arkonite Revelation draws a card");
        Check(p.HandZone.Single().Cost == 3, "GDB_852 reduces a drawn spell's Cost by (1) (Fireball: 4 -> 3)");
        var negative = NewGame(CardClass.DRUID, Deck("CS2_182"));
        var q = negative.Player1;
        int all = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "GDB_852");
        Check(q.DeckZone.Count == all - 1 && q.HandZone.Count == 1 && q.HandZone.Single().Card.Id == "CS2_182",
            "GDB_852 still draws a minion");
        Check(q.HandZone.Single().Cost == 4, "GDB_852 does not reduce a drawn minion's Cost");
    }

    private static void MaleficRook()
    {
        CheckIdentity("TOY_526", 3, 5, 6);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "TOY_526");
        Check(p.Hero.Damage == 5, "TOY_526 Malefic Rook attacks YOUR hero for its 5 Attack");
        Check(p.Opponent.Hero.Damage == 0, "TOY_526 does not damage the enemy hero");
        Check(p.BoardZone.Any(m => m.Card.Id == "TOY_526"), "TOY_526 remains on the board after attacking your hero");
    }

    private static void AudioAmplifier()
    {
        CheckIdentity("ETC_087", 2, 2, 3);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_087");
        Check(p[GameTag.MAXRESOURCES] == 11 && p[GameTag.MAXHANDSIZE] == 11,
            "ETC_087 Audio Amplifier sets maximum Mana and hand size tags to 11");
        Check(p.HandZone.Capacity == 11, "ETC_087 raises the hand zone capacity to 11");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BaseMana == 11, "ETC_087 lets the controller reach 11 Mana Crystals on the next turn");
    }

    private static void SoldiersCaravan()
    {
        CheckIdentity("BAR_871", 2, 1, 3);
        Check(Cards.FromId("CS2_101t").Type == CardType.MINION, "Silver Hand Recruit token exists");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "BAR_871");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 0, "BAR_871 does not summon immediately");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 0, "BAR_871 does not trigger during the opponent's turn");
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 2, "BAR_871 summons two Silver Hand Recruits at the start of your turn");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 4, "BAR_871 summons two more Recruits at the next turn start");
    }

    private static void WhetstoneHatchet()
    {
        CheckIdentity("WC_025", 1, 1, 4, CardType.WEAPON);
        Check(Cards.FromId("WC_025e").Type == CardType.ENCHANTMENT && Cards.FromId("WC_025e").Name == "Armed", "WC_025e Armed enchant exists");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var first = (Minion)Core2026Proof.Add(p, "CS2_182");
        var second = (Minion)Core2026Proof.Add(p, "CS2_182");
        Core2026Proof.Play(g, p, "WC_025");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "WC_025", "WC_025 Whetstone Hatchet is equipped");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attack with Whetstone Hatchet accepted");
        Check(p.Opponent.Hero.Damage == 1, "Whetstone Hatchet deals 1 damage to the enemy hero");
        Check(first.AttackDamage + second.AttackDamage == 9 && (first.AttackDamage == 5) != (second.AttackDamage == 5),
            "WC_025 gives +1 Attack to exactly one minion in your hand after the hero attacks");
        Check(p.Hero.Weapon.Durability == 3, "Whetstone Hatchet loses 1 Durability on the attack");
    }

    private static void Deadline()
    {
        CheckIdentity("WORK_007", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("WORK_007")[GameTag.TRADEABLE] == 1 && Cards.FromId("WORK_007")[(GameTag)1743] == 1,
            "WORK_007 Deadline is printed Tradeable and Temporary");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var own = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "WORK_007", enemy);
        Check(!p.Opponent.BoardZone.Contains(enemy) && enemy.Zone.Type == Zone.GRAVEYARD,
            "WORK_007 Deadline destroys an enemy minion");
        Core2026Proof.Play(g, p, "WORK_007", own);
        Check(!p.BoardZone.Contains(own) && own.Zone.Type == Zone.GRAVEYARD,
            "WORK_007 Deadline can also destroy a friendly minion");
    }

    private static void MysteryWinner()
    {
        CheckIdentity("DMF_122", 1, 1, 1);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "DMF_122");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "DMF_122 Mystery Winner offers three Secret Discover choices");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c.IsSecret), "DMF_122 offers only Secrets: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "DMF_122 Secret pick accepted");
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == picked.Id,
            "DMF_122 puts the discovered Secret into hand: " + picked.Id);
        Check(p.SecretZone.Count == 0, "DMF_122 adds the Secret to hand rather than casting it");
    }

    private static void DeviateDreadfang()
    {
        CheckIdentity("WC_036", 8, 4, 9);
        var token = Cards.FromId("WC_036t1");
        Check(token.ATK == 4 && token.Health == 2 && token[GameTag.RUSH] == 1, "WC_036t1 is a 4/2 Rush Viper token");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "WC_036");
        Check(p.BoardZone.Count(m => m.Card.Id == "WC_036t1") == 0, "WC_036 does not summon immediately");
        Core2026Proof.Play(g, p, "CS2_013");
        var vipers = p.BoardZone.Where(m => m.Card.Id == "WC_036t1").ToArray();
        Check(vipers.Length == 1 && vipers[0].AttackDamage == 4 && vipers[0].Health == 2 && vipers[0][GameTag.RUSH] == 1,
            "WC_036 summons a 4/2 Rush Viper after a friendly Nature spell (CS2_013 Wild Growth)");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(p.BoardZone.Count(m => m.Card.Id == "WC_036t1") == 1, "WC_036 does not trigger on a Fire spell");
        Core2026Proof.Play(g, p, "CS2_013");
        Check(p.BoardZone.Count(m => m.Card.Id == "WC_036t1") == 2, "WC_036 summons another Viper after a second Nature spell");
    }

    private static void ApothecarysCaravan()
    {
        CheckIdentity("BAR_912", 2, 1, 3);
        var mixed = Enumerable.Repeat("CS2_168", 10).Concat(Enumerable.Repeat("CS2_182", 20)).ToArray();
        var g = NewGame(CardClass.WARLOCK, mixed);
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "BAR_912");
        Core2026Proof.End(g);
        Core2026Proof.End(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_168") == 1, "BAR_912 summons a 1-Cost minion from your deck at turn start");
        int deckOrigin = p.DeckZone.Count + p.HandZone.Count + (p.BoardZone.Count - 1);
        Check(p.DeckZone.Count == deckBefore - 2 && deckOrigin == deckBefore && p.HandZone.Count == 1
            && p.BoardZone.Single(m => m.Card.Id == "CS2_168").Cost == 1,
            "BAR_912 recruits only a 1-Cost minion from the deck (one turn draw, one recruit, no card created; before=" + deckBefore + " deck=" + p.DeckZone.Count + " hand=" + p.HandZone.Count + " boardOrigin=" + (p.BoardZone.Count - 1) + ")");
        var negative = NewGame(CardClass.WARLOCK, Deck("CS2_182"));
        var q = negative.Player1;
        int negativeDeckBefore = q.DeckZone.Count;
        Core2026Proof.Play(negative, q, "BAR_912");
        Core2026Proof.End(negative);
        Core2026Proof.End(negative);
        Check(q.DeckZone.Count == negativeDeckBefore - 1 && q.BoardZone.Count(m => m.Card.Id == "CS2_168") == 0,
            "BAR_912 summons nothing when the deck has no 1-Cost minion");
    }

    private static void GhuunTheBloodGod()
    {
        CheckIdentity("DMF_056", 8, 8, 8);
        var g = NewGame(CardClass.PRIEST, Deck("CS2_182"));
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "DMF_056");
        Check(p.HandZone.Count == 2 && p.DeckZone.Count == deckBefore - 2 && p.HandZone.All(c => c.Card.Id == "CS2_182"),
            "DMF_056 G'huun draws two cards");
        Check(p.HandZone.All(c => CostRules.PaymentKind(c) == CostPaymentKind.Health),
            "DMF_056 makes both drawn cards cost Health instead of Mana");
        var paid = p.HandZone[0];
        int usedMana = p.UsedMana;
        int healthBefore = p.Hero.Health;
        Check(g.Process(PlayCardTask.Any(p, paid)), "G'huun-drawn Yeti play accepted with Health payment");
        Check(p.UsedMana == usedMana && p.Hero.Health == healthBefore - 4,
            "playing a G'huun-drawn Yeti spends 4 Health and 0 Mana");
        Check(p.HandZone.Count == 1 && CostRules.PaymentKind(p.HandZone[0]) == CostPaymentKind.Health,
            "the second G'huun-drawn card keeps its Health cost");
    }

}
