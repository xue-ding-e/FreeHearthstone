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
/// Runtime proofs for WildBattleBatch: Festival of Legends / Battle of the Bands (set 1809) cards covering
/// Battlecry / Deathrattle / spell / Finale / Combo / Overload / Cleave / adaptive-cost effects.
/// </summary>
internal static class BattleBatchProof
{
    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, "battle-batch: " + message);

    private static string[] Deck(params string[] ids) =>
        Enumerable.Range(0, 30).Select(i => ids[i % ids.Length]).ToArray();

    private static Game NewGame(CardClass heroClass, string[] playerDeck = null, string[] opponentDeck = null, int seed = 41, bool enableCorpses = false)
    {
        var game = new Game(new GameConfig
        {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            EnableCorpses = enableCorpses,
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

    private static void CheckIdentity(string id, int cost, int attack, int health, CardType type = CardType.MINION)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented, id + " is implemented");
        Check(card.Cost == cost && card.Type == type && (type != CardType.MINION || (card.ATK == attack && card.Health == health)),
            id + " printed cost/stats/type");
        Check(WildCatalog.IsConstructed(id), id + " is Wild deck legal");
    }

    private static void CheckToken(string id, int cost, int attack, int health)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented && card.Type == CardType.MINION && !card.Collectible, id + " token registered");
        Check(card.Cost == cost && card.ATK == attack && card.Health == health, id + " token printed cost/stats");
    }

    private static void CheckEnchant(string id, string text)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented && card.Type == CardType.ENCHANTMENT && !card.Collectible && card.Text == text,
            id + " enchantment registered");
    }

    private static IPlayable PlayWithRemaining(Game g, Controller p, string id, int remaining, ICharacter target = null,
        int zonePosition = -1)
    {
        var source = Core2026Proof.Add(p, id);
        p.BaseMana = 10;
        p.UsedMana = 10 - source.Cost - remaining;
        p.TemporaryMana = 0;
        if (zonePosition < 0)
        {
            var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
                t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
            Check(task != null, "legal play missing: " + id);
            Check(g.Process(task), "legal play rejected: " + id);
        }
        else
        {
            // Explicit board slot (the client lets the player drag a minion between existing minions).
            Check(g.Process(PlayCardTask.Any(p, source, target, zonePosition)), "positioned play rejected: " + id);
        }
        Check(p.RemainingMana == remaining, id + " remaining mana expected " + remaining + " got " + p.RemainingMana);
        return source;
    }

    private static void PlayWithoutManaCheck(Game g, Controller p, IPlayable source, ICharacter target = null)
    {
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            t.Source?.Id == source.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + source.Card.Id);
        Check(g.Process(task), "legal play rejected: " + source.Card.Id);
    }

    private static void HeroAttack(Game g, Controller p, ICharacter target)
    {
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK &&
            t.Target?.Id == target.Id);
        Check(task != null, "hero attack option missing for target " + target.Id);
        Check(g.Process(task), "hero attack rejected");
    }

    private static void UseHeroPower(Game g, Controller p)
    {
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(task != null, "hero power option missing");
        Check(g.Process(task), "hero power rejected");
    }

    private static void DestroyEquippedWeapon(Game g, Controller p)
    {
        var weapon = p.Hero.Weapon;
        Check(weapon != null, "fixture: no equipped weapon to destroy");
        new DamageWeaponTask(false, weapon.Durability).Process(g, p, p.Hero, null, new TaskStack());
        g.DeathProcessingAndAuraUpdate();
    }

    private static bool HasActivateOption(Controller c, BoardObject location) =>
        c.Options().OfType<ActivateLocationTask>().Any(t => t.Source?.Id == location.Id);

    private static void ActivateLocation(Game game, Controller c, BoardObject location, ICharacter target = null)
    {
        var task = c.Options().OfType<ActivateLocationTask>()
            .FirstOrDefault(t => t.Source?.Id == location.Id && (target == null || t.ActionTarget?.Id == target.Id));
        Check(task != null, "location activation option missing for " + location.Card.Id +
            (target == null ? "" : " target " + target.Card.Id));
        Check(game.Process(task), "location activation rejected: " + location.Card.Id);
    }

    internal static void Run()
    {
        GuitarSoloist();
        KeyboardSoloist();
        OperaSoloist();
        DrumSoloist();
        AmplifiedElekk();
        WorgenRoadie();
        CowbellSoloist();
        AudioMedic();
        Paparazzi();
        SaxophoneSoloist();
        Candleraiser();
        RollingStone();
        HollowHound();
        ThroughFelAndFlames();
        Fanottem();
        FiddlefireImp();
        ShadowChordDistort();
        OneHitWonder();
        Plagiarizarrr();
        StarPower();
        JamSession();
        RushTheStage();
        StranglethornHeart();
        BoogieDown();
        AnnoyoTroupe();
        AlteredChord();
        JiveInsect();
        ChillVibes();
        PackTheHouse();
        PeacefulPiper();
        Fanboy();
        Synthesize();
        MisterMukla();
        Jitterbug();
        Snakebite();
        VoidVirtuoso();
        EyeOfShadow();
        Funkfin();
        AudioSplitter();
        LeadDancer();
        Beatboxer();
        DiscJockey();
        PowerChordSynchronize();
        TasteOfChaos();
        Pyrotechnician();
        ArrowSmith();
        StereoTotem();
        MerchSeller();
        Freebird();
        RhymeSpinner();
        PowerSlider();
        OutfitTailor();
        Inzah();
        HeartbreakerHedanis();
        Heartthrob();
        AmbientLightspawn();
        Dreamboat();
        FunnelCake();
        RazorfenRockstar();
        VerseRiff();
        ChorusRiff();
        BridgeRiff();
        HarmonicMood();
        BaritoneImp();
        Crescendo();
        CrazedConductor();
        RinOrchestratorOfDoom();
        DirgeOfDespair();
        DemonicDynamics();
        GhostWriter();
        StaticWaveform();
        StarlightGroove();
        HalveriaDarkraven();
        HarmonicMetal();
        HarmonicDisco();
        Holotechnician();
        Banjosaur();
        DeathMetalKnight();
        JukeboxTotem();
        HornOfTheWindlord();
        BackstageBouncer();
        AbyssalBassist();
        RhythmdancerRisa();
        BloodTreant();
        CoverArtist();
        HarmonicaSoloist();
        Mixtape();
        BounceAround();
        CrowdSurfer();
        VolumeUp();
        IdolsAdoration();
        Spotlight();
        PartyAnimal();
        GoingDownSwinging();
        MishMashMosher();
        Lightshow();
        Rewind();
        ThornmantleMusician();
        BigDreams();
        HiddenMeaning();
        PopularPixie();
        Reverberations();
        Magatha();
        OneAmalgamBand();
        SecurityOutcast();
        RockMasterVoone();
        PozzikAudioEngineer();
        FestivalSecurity();
        MCBlingtron();
        DiscoMaul();
        TimberTambourine();
        Glaivetar();
        RecordScratcher();
        JungleJammer();
        Melomania();
        TonyKingOfPiracy();
        HarmonicPop();
        ScreamingBanshee();
        CosmicKeyboard();
        ZokFogsnout();
        DeathGrowl();
        InstrumentSmasher();
        Flowrider();
        Metrognome();
        MoshPit();
        ConcertPromoDrake();
        HardcoreCultist();
        ToughCrowd();
        Boneshredder();
        KangorDancingKing();
        FreeSpirit();
        GroovyCat();
        FelstringHarp();
        Hipster();
        UnpopularHasBeen();
        KodohideDrumkit();
        Manastorm();
        ArcaniteRipper();
        JazzBass();
        RowdyFan();
        ObsessiveFan();
        AnnoyingFan();
        Console.WriteLine("PASS battle-batch: 142 collectible cards + 81 tokens/enchantments/options (round 4: 35; round 5: 28; round 6: 22; round 9: 13; round 11: 9; round 13: 5; round 15: 4; round 17: 3; round 19: 2 ETC_423 ETC_813; round 20: 3 cards ETC_107 ETC_108 ETC_109; support ETC_107e ETC_108e ETC_109e join prior scripts)");
    }

    // ---------------------------------------------------------------- NEUTRAL

    private static void GuitarSoloist()
    {
        CheckIdentity("ETC_026", 5, 4, 3);
        var g = NewGame(CardClass.DEMONHUNTER, Deck("CS2_029", "CS2_182", "CS2_106"));
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "ETC_026");
        Check(p.HandZone.Count == 3, "ETC_026 alone draws three cards, got " + p.HandZone.Count);
        Check(p.HandZone.Count(c => c.Card.Type == CardType.SPELL) == 1, "ETC_026 draws a spell");
        Check(p.HandZone.Count(c => c.Card.Type == CardType.MINION) == 1, "ETC_026 draws a minion");
        Check(p.HandZone.Count(c => c.Card.Type == CardType.WEAPON) == 1, "ETC_026 draws a weapon");
        Check(p.DeckZone.Count == deckBefore - 3, "ETC_026 pulls the three drawn cards out of the deck");

        var crowded = NewGame(CardClass.DEMONHUNTER, Deck("CS2_029", "CS2_182", "CS2_106"));
        var q = crowded.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        int deckCrowded = q.DeckZone.Count;
        Core2026Proof.Play(crowded, q, "ETC_026");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == deckCrowded, "ETC_026 draws nothing with another friendly minion");
    }

    private static void KeyboardSoloist()
    {
        CheckIdentity("ETC_029", 4, 2, 4);
        CheckToken("ETC_029t", 1, 1, 2);
        Check(Cards.FromId("ETC_029t")[GameTag.SPELLPOWER] == 1, "ETC_029t has Spell Damage +1");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_029");
        var amps = p.BoardZone.Where(m => m.Card.Id == "ETC_029t").ToArray();
        Check(amps.Length == 2, "ETC_029 alone summons two Amps");
        Check(amps.All(m => m.AttackDamage == 1 && m.Health == 2 && m[GameTag.SPELLPOWER] == 1),
            "ETC_029 Amps are 1/2 with Spell Damage +1");

        var crowded = NewGame(CardClass.MAGE);
        var q = crowded.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(crowded, q, "ETC_029");
        Check(q.BoardZone.Count(m => m.Card.Id == "ETC_029t") == 0, "ETC_029 summons nothing with another friendly minion");
    }

    private static void OperaSoloist()
    {
        CheckIdentity("ETC_034", 5, 4, 6);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var enemyA = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var enemyB = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_034");
        Check(enemyA.Damage == 3 && enemyB.Damage == 3, "ETC_034 alone deals 3 to all enemy minions");
        Check(p.Opponent.Hero.Damage == 0, "ETC_034 does not damage the enemy hero");

        var crowded = NewGame(CardClass.WARLOCK);
        var q = crowded.Player1;
        var target = Core2026Proof.Summon(q.Opponent, "CS2_182");
        var ally = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(crowded, q, "ETC_034");
        Check(target.Damage == 0 && ally.Damage == 0, "ETC_034 deals no damage with another friendly minion");
    }

    private static void DrumSoloist()
    {
        CheckIdentity("ETC_035", 5, 5, 5);
        CheckEnchant("ETC_035e", "+2/+2.");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_035");
        var drum = p.BoardZone.Single(m => m.Card.Id == "ETC_035");
        Check(drum.HasTaunt && drum.AttackDamage == 7 && drum.Health == 7 && drum.IsRush,
            "ETC_035 alone gains +2/+2 and Rush");
        Check(Cards.FromId("ETC_035").Taunt && !Cards.FromId("ETC_035").Rush, "ETC_035 prints Taunt only");

        var crowded = NewGame(CardClass.WARRIOR);
        var q = crowded.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(crowded, q, "ETC_035");
        var plain = q.BoardZone.Single(m => m.Card.Id == "ETC_035");
        Check(plain.HasTaunt && plain.AttackDamage == 5 && plain.Health == 5 && !plain.IsRush,
            "ETC_035 stays a 5/5 without Rush when another friendly minion is present");
    }

    private static void AmplifiedElekk()
    {
        CheckIdentity("ETC_086", 10, 6, 12);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var elekk = Core2026Proof.Summon(p, "ETC_086");
        var enemyA = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var enemyB = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(elekk.HasTaunt, "ETC_086 enters with Taunt");
        Core2026Proof.Kill(g, elekk);
        Check(enemyA.Damage == 3 && enemyA.Health == 2 && enemyB.Damage == 3 && enemyB.Health == 2,
            "ETC_086 Deathrattle deals 3 damage to all enemy minions");
        Check(ally.Damage == 0 && p.Opponent.Hero.Damage == 0, "ETC_086 spares friendly minions and the enemy hero");
    }

    private static void WorgenRoadie()
    {
        CheckIdentity("ETC_098", 3, 3, 4);
        CheckToken("ETC_098t", 2, 0, 3);
        Check(Cards.FromId("ETC_098t")[GameTag.DEATHRATTLE] == 1, "ETC_098t has Deathrattle");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Play(g, p, "ETC_098");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_098"), "ETC_098 Worgen Roadie enters play");
        var box = q.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_098t");
        Check(box != null && box.AttackDamage == 0 && box.Health == 3 && box.Controller == q,
            "ETC_098 summons a 0/3 Instrument Case for the opponent");
        Check(p.HandZone.Count == 0 && q.HandZone.Count == 0, "ETC_098 Battlecry adds nothing to hand by itself");

        Core2026Proof.Kill(g, box);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Type == CardType.WEAPON,
            "ETC_098t Deathrattle adds a random weapon to the Roadie controller's hand, got " +
            (p.HandZone.Count == 0 ? "none" : p.HandZone[0].Card.Id));
        Check(q.HandZone.Count == 0, "ETC_098t gives the weapon to its controller's opponent, not its own controller");
        Check(p.HandZone[0].Card.Implemented && WildCatalog.IsConstructed(p.HandZone[0].Card.Id),
            "ETC_098t picks a real implemented Wild weapon");
    }

    private static void CowbellSoloist()
    {
        CheckIdentity("ETC_101", 3, 4, 2);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_101", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "ETC_101 alone deals 2 to the chosen enemy hero");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_101"), "ETC_101 enters play");

        var minionGame = NewGame(CardClass.WARRIOR);
        var a = minionGame.Player1;
        var enemy = Core2026Proof.Summon(a.Opponent, "CS2_182");
        Core2026Proof.Play(minionGame, a, "ETC_101", enemy);
        Check(enemy.Damage == 2 && enemy.Health == 3, "ETC_101 alone can target an enemy minion for 2");

        var crowded = NewGame(CardClass.WARRIOR);
        var q = crowded.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        int heroBefore = q.Opponent.Hero.Damage;
        Core2026Proof.Play(crowded, q, "ETC_101");
        Check(q.Opponent.Hero.Damage == heroBefore && q.Opponent.BoardZone.Count == 0,
            "ETC_101 with another friendly minion is playable untargeted and deals no damage");
        Check(Cards.FromId("ETC_101").PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_IF_AVAILABLE),
            "ETC_101 uses the conditional target requirement");
    }

    private static void AudioMedic()
    {
        CheckIdentity("ETC_325", 2, 2, 3);
        var plain = NewGame(CardClass.WARRIOR);
        var a = plain.Player1;
        PlayWithRemaining(plain, a, "ETC_325", 7);
        var medicA = a.BoardZone.Single(m => m.Card.Id == "ETC_325");
        Check(medicA.IsRush && !medicA.HasLifeSteal, "ETC_325 without Finale is a 2/2 Rush without Lifesteal");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayWithRemaining(g, p, "ETC_325", 0);
        var medic = p.BoardZone.Single(m => m.Card.Id == "ETC_325");
        Check(medic.IsRush && medic.HasLifeSteal, "ETC_325 played with Finale gains Lifesteal");
    }

    private static void Paparazzi()
    {
        CheckIdentity("ETC_326", 3, 3, 4);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_326");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_326"), "ETC_326 Paparazzi enters play");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "ETC_326 offers a three-card Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY),
            "ETC_326 Discover offers are all Legendary minions");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "ETC_326 offers three distinct cards");
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_326 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card.Rarity == Rarity.LEGENDARY,
            "ETC_326 adds the chosen Legendary minion to hand: picked " + picked + " (" + g.IdEntityDic[picked].Card.Id + ") hand=" +
            string.Join(",", p.HandZone.Select(h => h.Id + ":" + h.Card.Id + ":" + h.Card.Rarity)) + " setaside=" + p.SetasideZone.Count);
    }

    private static void SaxophoneSoloist()
    {
        CheckIdentity("ETC_358", 1, 1, 2);
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_358");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "ETC_358",
            "ETC_358 alone adds another Saxophone Soloist to hand");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_358"), "ETC_358 enters play");

        var crowded = NewGame(CardClass.SHAMAN);
        var q = crowded.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(crowded, q, "ETC_358");
        Check(q.HandZone.Count == 0, "ETC_358 adds nothing with another friendly minion");
    }

    private static void Candleraiser()
    {
        CheckIdentity("ETC_543", 4, 3, 3);
        Check(Cards.FromId("ETC_543").DivineShield, "ETC_543 prints Divine Shield");
        var plain = NewGame(CardClass.PALADIN);
        var a = plain.Player1;
        var leftA = Core2026Proof.Summon(a, "CS2_182");
        PlayWithRemaining(plain, a, "ETC_543", 6);
        var cA = a.BoardZone.Single(m => m.Card.Id == "ETC_543");
        var rightA = Core2026Proof.Summon(a, "CS2_182");
        Check(cA.HasDivineShield && !leftA.HasDivineShield && !rightA.HasDivineShield,
            "ETC_543 without Finale gives no Divine Shield to neighbours");

        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p, "CS2_182");
        var right = Core2026Proof.Summon(p, "CS2_182");
        var far = Core2026Proof.Summon(p, "CS2_182");
        PlayWithRemaining(g, p, "ETC_543", 0, null, 1); // board: left, Candleraiser, right, far
        var c = p.BoardZone.Single(m => m.Card.Id == "ETC_543");
        Check(p.BoardZone.Count == 4 && p.BoardZone[1] == c, "fixture: Candleraiser placed between two minions");
        Check(c.HasDivineShield, "ETC_543 keeps its printed Divine Shield");
        Check(left.HasDivineShield && right.HasDivineShield, "ETC_543 Finale gives adjacent minions Divine Shield");
        Check(!far.HasDivineShield, "ETC_543 Finale leaves non-adjacent minions untouched");
    }

    private static void RollingStone()
    {
        CheckIdentity("ETC_742", 2, 2, 2);
        CheckEnchant("ETC_742e", "+1/+1.");
        Check(Cards.FromId("ETC_742").Rush, "ETC_742 prints Rush");

        var first = NewGame(CardClass.WARRIOR);
        var a = first.Player1;
        Core2026Proof.Play(first, a, "ETC_742");
        var stoneA = a.BoardZone.Single(m => m.Card.Id == "ETC_742");
        Check(stoneA.AttackDamage == 2 && stoneA.Health == 2 && stoneA.IsRush,
            "ETC_742 as the first card played stays a 2/2");

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_102"); // 1-cost Air Guitarist
        Core2026Proof.Play(g, p, "ETC_742");
        var stone = p.BoardZone.Single(m => m.Card.Id == "ETC_742");
        Check(stone.AttackDamage == 3 && stone.Health == 3, "ETC_742 gains +1/+1 after a 1-cost card, got " + stone.AttackDamage + "/" + stone.Health);

        var other = NewGame(CardClass.WARRIOR);
        var q = other.Player1;
        Core2026Proof.Play(other, q, "ETC_102"); // 1-cost
        Core2026Proof.Play(other, q, "ETC_098"); // 4-cost becomes the last card played
        Core2026Proof.Play(other, q, "ETC_742");
        var stoneQ = q.BoardZone.Single(m => m.Card.Id == "ETC_742");
        Check(stoneQ.AttackDamage == 2 && stoneQ.Health == 2,
            "ETC_742 checks only the immediately preceding card played");
    }

    // ---------------------------------------------------------------- DEMON HUNTER

    private static void HollowHound()
    {
        CheckIdentity("JAM_004", 6, 3, 4);
        var card = Cards.FromId("JAM_004");
        Check(card.Rush && card.LifeSteal && card.IsRace(Race.BEAST), "JAM_004 prints Rush, Lifesteal and Beast");
        Check(card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_004 is dual-class");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        p.Hero.Damage = 10;
        var hound = Core2026Proof.Summon(p, "JAM_004");
        var left = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var middle = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var right = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Attack(g, hound, middle);
        Check(middle.Damage == 3 && left.Damage == 3 && right.Damage == 3,
            "JAM_004 also damages both minions next to its target: " + left.Damage + "/" + middle.Damage + "/" + right.Damage);
        Check(p.Hero.Health == 29, "JAM_004 Lifesteal heals for all combat and cleave damage, got " + p.Hero.Health);
    }

    private static void ThroughFelAndFlames()
    {
        CheckIdentity("JAM_017", 0, 0, 0, CardType.SPELL);
        CheckEnchant("JAM_017e", "+1/+1.");
        var plain = NewGame(CardClass.DEMONHUNTER);
        var a = plain.Player1;
        var targetA = Core2026Proof.Summon(a, "CS2_182");
        PlayWithRemaining(plain, a, "JAM_017", 6, targetA);
        Check(targetA.IsRush && targetA.AttackDamage == 4 && targetA.Health == 5,
            "JAM_017 without Finale gives Rush and no stats");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p, "CS2_182");
        PlayWithRemaining(g, p, "JAM_017", 0, target);
        Check(target.IsRush && target.AttackDamage == 5 && target.Health == 6,
            "JAM_017 with Finale gives Rush and +1/+1");
        Check(Cards.FromId("JAM_017").PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "JAM_017 requires a minion target");
    }

    // ---------------------------------------------------------------- MAGE / WARLOCK

    private static void Fanottem()
    {
        CheckIdentity("JAM_030", 30, 15, 15);
        var card = Cards.FromId("JAM_030");
        Check(card.Taunt && card.LifeSteal && card.Class == CardClass.WARLOCK, "JAM_030 prints Taunt, Lifesteal and Warlock");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var fanottem = ToHand(p, "JAM_030");
        int deckCount = p.DeckZone.Count;
        Check(fanottem.Cost == deckCount, "JAM_030 hand cost equals deck size, expected " + deckCount + " got " + fanottem.Cost);
        // A real draw action runs the engine's end-of-action aura refresh, so the hand cost follows the deck.
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect draws two cards
        Check(p.DeckZone.Count == deckCount - 2, "fixture: Arcane Intellect drew two cards");
        Check(fanottem.Cost == deckCount - 2, "JAM_030 cost follows the deck after a draw, got " + fanottem.Cost);
        foreach (var c in p.DeckZone.ToArray()) { p.DeckZone.Remove(c); p.SetasideZone.Add(c); }
        g.AuraUpdate(); // direct zone edits skip the action-end aura refresh
        Check(fanottem.Cost == 0, "JAM_030 costs (0) with an empty deck, got " + fanottem.Cost);
    }

    private static void FiddlefireImp()
    {
        CheckIdentity("JAM_032", 3, 3, 3);
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "JAM_032");
        Check(p.HandZone.Count == 2, "JAM_032 adds two spells, got " + p.HandZone.Count);
        var added = p.HandZone.ToArray();
        Check(added.All(x => x is Spell && x.Card[GameTag.SPELL_SCHOOL] == 2),
            "JAM_032 adds two Fire spells: " + string.Join(",", added.Select(x => x.Card.Id)));
        Check(added.Any(x => x.Card.Class == CardClass.MAGE), "JAM_032 adds a Mage Fire spell");
        Check(added.Any(x => x.Card.Class == CardClass.WARLOCK), "JAM_032 adds a Warlock Fire spell");
        Check(added.All(x => x.Card.Implemented), "JAM_032 picks implemented cards");
    }

    // ---------------------------------------------------------------- PRIEST

    private static void ShadowChordDistort()
    {
        CheckIdentity("ETC_305", 3, 0, 0, CardType.SPELL);
        CheckEnchant("ETC_305e", "-5/-5.");
        var card = Cards.FromId("ETC_305");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY) &&
            card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET), "ETC_305 requires a minion target");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var big = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5 -> 0/0 dies
        Core2026Proof.Play(g, p, "ETC_305", big);
        Check(big.Zone == p.Opponent.GraveyardZone, "ETC_305 turns a 4/5 into a dead 0/0");

        var survive = NewGame(CardClass.PRIEST);
        var q = survive.Player1;
        var sturdy = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5
        Generic.AddEnchantmentBlock(survive, Cards.FromId("SW_054e"), sturdy, sturdy); // +1/+1
        Generic.AddEnchantmentBlock(survive, Cards.FromId("SW_054e"), sturdy, sturdy); // 6/7
        Check(sturdy.AttackDamage == 6 && sturdy.Health == 7, "fixture: 6/7 target");
        Core2026Proof.Play(survive, q, "ETC_305", sturdy);
        Check(sturdy.Zone == q.Opponent.BoardZone && sturdy.AttackDamage == 1 && sturdy.Health == 2,
            "ETC_305 leaves a 6/7 target alive as a 1/2");

        var lowAttack = NewGame(CardClass.PRIEST);
        var r = lowAttack.Player1;
        var wall = Core2026Proof.Summon(r.Opponent, "CS2_182"); // 4/5
        Generic.AddEnchantmentBlock(lowAttack, Cards.FromId("EX1_195e"), wall, wall); // +2 Health -> 4/7
        Generic.AddEnchantmentBlock(lowAttack, Cards.FromId("EX1_195e"), wall, wall); // 4/9
        Check(wall.AttackDamage == 4 && wall.Health == 9, "fixture: 4/9 target");
        Core2026Proof.Play(lowAttack, r, "ETC_305", wall);
        Check(wall.Zone == r.Opponent.GraveyardZone,
            "ETC_305 destroys a surviving minion whose Attack was reduced to 0 (health would be 4)");
    }

    // ---------------------------------------------------------------- ROGUE

    private static void OneHitWonder()
    {
        CheckIdentity("JAM_021", 2, 2, 1);
        Check(Cards.FromId("JAM_021").Rush && Cards.FromId("JAM_021").Combo, "JAM_021 prints Rush and Combo");
        var plain = NewGame(CardClass.ROGUE);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "JAM_021");
        var oneA = a.BoardZone.Single(m => m.Card.Id == "JAM_021");
        Check(oneA.IsRush && oneA[GameTag.POISONOUS] == 0, "JAM_021 without Combo has no Poisonous");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GAME_005"); // The Coin activates Combo
        Core2026Proof.Play(g, p, "JAM_021");
        var one = p.BoardZone.Single(m => m.Card.Id == "JAM_021");
        Check(one[GameTag.POISONOUS] == 1, "JAM_021 with Combo gains Poisonous");
        Check(one.IsRush && one.AttackDamage == 2 && one.Health == 1, "JAM_021 Combo keeps its printed 2/1 Rush body");
    }

    private static void Plagiarizarrr()
    {
        CheckIdentity("JAM_023", 3, 4, 3);
        var g = NewGame(CardClass.ROGUE, Deck("CS2_182"), Deck("CS2_029", "CS2_182"));
        var p = g.Player1;
        var q = p.Opponent;
        var top = q.DeckZone.TopCard; // the draw end of the deck (the next card Generic.Draw removes)
        int deckBefore = q.DeckZone.Count;
        Core2026Proof.Play(g, p, "JAM_023");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == top.Card.Id,
            "JAM_023 copies the opponent's top card to hand, expected " + top.Card.Id + " got " +
            (p.HandZone.Count == 0 ? "none" : p.HandZone[0].Card.Id));
        Check(p.HandZone[0].Id != top.Id, "JAM_023 adds a copy, not the opponent's physical card");
        Check(q.DeckZone.Count == deckBefore && q.DeckZone.TopCard == top, "JAM_023 leaves the opponent's deck untouched");
        var drawn = Generic.Draw(q);
        Check(drawn != null && drawn.Id == top.Id && p.HandZone[0].Card.Id == drawn.Card.Id,
            "JAM_023 copied the card the opponent actually draws next");

        var empty = NewGame(CardClass.ROGUE, Deck("CS2_182"), Deck("CS2_182"));
        var a = empty.Player1;
        foreach (var c in a.Opponent.DeckZone.ToArray()) { a.Opponent.DeckZone.Remove(c); a.Opponent.SetasideZone.Add(c); }
        Core2026Proof.Play(empty, a, "JAM_023");
        Check(a.HandZone.Count == 0 && a.Opponent.Hero.Damage == 0, "JAM_023 copies nothing from an empty opponent deck");
    }

    // ---------------------------------------------------------------- MAGE

    private static void StarPower()
    {
        CheckIdentity("JAM_002", 5, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        for (int i = 0; i < 6; i++)
            Generic.AddEnchantmentBlock(g, Cards.FromId("EX1_195e"), target, target); // +2 Health each -> 4/17
        Check(target.Health == 17, "fixture: 4/17 target");
        Core2026Proof.Play(g, p, "JAM_002");
        Check(target.Damage == 15 && target.Health == 2,
            "JAM_002 deals 5+4+3+2+1 = 15 to the only enemy minion, got damage " + target.Damage);
        Check(p.Opponent.Hero.Damage == 0, "JAM_002 never hits the enemy hero");

        var lethal = NewGame(CardClass.MAGE);
        var q = lethal.Player1;
        var yeti = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5, dies to the first 5-damage hit
        Core2026Proof.Play(lethal, q, "JAM_002");
        Check(yeti.Zone == q.Opponent.GraveyardZone, "JAM_002 kills a 4/5 on the first hit");
        Check(q.Opponent.Hero.Damage == 0, "JAM_002 stops repeating when no enemy minion remains");
    }

    // ---------------------------------------------------------------- SHAMAN / WARRIOR

    private static void JamSession()
    {
        CheckIdentity("JAM_013", 2, 0, 0, CardType.SPELL);
        CheckEnchant("JAM_013e", "+3/+3.");
        var card = Cards.FromId("JAM_013");
        Check(card.Overload == 1 && card[GameTag.SPELL_SCHOOL] == 2, "JAM_013 is an Overload (1) Fire spell");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) &&
            card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET), "JAM_013 requires a friendly minion target");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var other = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "JAM_013", ally);
        Check(ally.AttackDamage == 7 && ally.Health == 8 && ally.Damage == 0,
            "JAM_013 gives the friendly target +3/+3 and excludes it from the damage");
        Check(other.Damage == 1 && enemy.Damage == 1, "JAM_013 deals 1 to all other minions");
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "JAM_013 deals no hero damage");
        Check(p.OverloadOwed == 1, "JAM_013 books Overload (1), owed " + p.OverloadOwed);
    }

    // ---------------------------------------------------------------- SECOND WAVE

    private static void RushTheStage()
    {
        CheckIdentity("ETC_200", 3, 0, 0, CardType.SPELL);
        CheckEnchant("ETC_200e", "Costs (1) less.");
        var g = NewGame(CardClass.DEMONHUNTER, Deck("ETC_325", "ETC_742", "CS2_182"));
        var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "ETC_200");
        Check(p.HandZone.Count == 2, "ETC_200 draws two Rush minions, got " + p.HandZone.Count);
        Check(p.HandZone.All(c => c is Minion m && m.Card.Rush), "ETC_200 only draws printed Rush minions");
        Check(p.DeckZone.Count == deckBefore - 2, "ETC_200 pulls the two drawn minions out of the deck");
        Check(p.HandZone.All(c => c.Cost == c.Card.Cost - 1),
            "ETC_200 makes each drawn Rush minion cost (1) less, got " +
            string.Join(",", p.HandZone.Select(c => c.Card.Id + ":" + c.Card.Cost + "->" + c.Cost)));

        var noRush = NewGame(CardClass.DEMONHUNTER, Deck("CS2_182"));
        var q = noRush.Player1;
        int deckCount = q.DeckZone.Count;
        Core2026Proof.Play(noRush, q, "ETC_200");
        Check(q.HandZone.Count == 0 && q.DeckZone.Count == deckCount, "ETC_200 draws nothing when the deck has no Rush minions");
    }

    private static void StranglethornHeart()
    {
        CheckIdentity("ETC_208", 8, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_208")[GameTag.TRADEABLE] == 1, "ETC_208 prints Tradeable");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var highmane = Core2026Proof.Summon(p, "EX1_534"); // Savannah Highmane: 6-Cost 6/5 Beast
        var yeti = Core2026Proof.Summon(p, "CS2_182"); // non-Beast
        Check(highmane.Card.IsRace(Race.BEAST) && highmane.Card.Cost >= 5, "fixture: Highmane is a 6-Cost Beast");
        Core2026Proof.Kill(g, yeti);
        Core2026Proof.Kill(g, highmane);
        int boardBefore = p.BoardZone.Count;
        Core2026Proof.Play(g, p, "ETC_208");
        Check(p.BoardZone.Count(m => m.Card.Id == "EX1_534") == 1, "ETC_208 resurrects the friendly Beast that cost (5) or more");
        Check(!p.BoardZone.Any(m => m.Card.Id == "CS2_182"), "ETC_208 does not resurrect non-Beasts");
        Check(p.BoardZone.Count == boardBefore + 1, "ETC_208 resurrects exactly the qualifying Beast");

        var low = NewGame(CardClass.HUNTER);
        var q = low.Player1;
        var boar = Core2026Proof.Summon(q, "CS2_171"); // Stonetusk Boar: 1-Cost Beast
        Core2026Proof.Kill(low, boar);
        Core2026Proof.Play(low, q, "ETC_208");
        Check(q.BoardZone.Count == 0, "ETC_208 does not resurrect a Beast that cost less than (5)");
    }

    private static void BoogieDown()
    {
        CheckIdentity("ETC_318", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_318")[(GameTag)2820] == 1, "ETC_318 prints Finale");
        var plain = NewGame(CardClass.PALADIN, Deck("CS2_065", "CS2_171", "CS2_182"));
        var a = plain.Player1;
        int deckPlain = a.DeckZone.Count;
        PlayWithRemaining(plain, a, "ETC_318", 7);
        Check(a.BoardZone.Count == 2 && a.BoardZone.All(m => m.Card.Cost == 1),
            "ETC_318 without Finale summons two 1-Cost minions from the deck, got " +
            string.Join(",", a.BoardZone.Select(m => m.Card.Id + ":" + m.Card.Cost)));
        Check(a.DeckZone.Count == deckPlain - 2, "ETC_318 removes the summoned minions from the deck");

        var g = NewGame(CardClass.PALADIN, Deck("CS2_065", "CS2_171", "CS2_182"));
        var p = g.Player1;
        int deckFinale = p.DeckZone.Count;
        PlayWithRemaining(g, p, "ETC_318", 0);
        Check(p.BoardZone.Count == 3 && p.BoardZone.All(m => m.Card.Cost == 1),
            "ETC_318 Finale summons a third 1-Cost minion, got " +
            string.Join(",", p.BoardZone.Select(m => m.Card.Id + ":" + m.Card.Cost)));
        Check(p.DeckZone.Count == deckFinale - 3, "ETC_318 Finale removes three minions from the deck");

        var none = NewGame(CardClass.PALADIN, Deck("CS2_182"));
        var q = none.Player1;
        PlayWithRemaining(none, q, "ETC_318", 0);
        Check(q.BoardZone.Count == 0, "ETC_318 summons nothing without 1-Cost minions in the deck");
    }

    private static void AnnoyoTroupe()
    {
        CheckIdentity("ETC_321", 9, 3, 6);
        var card = Cards.FromId("ETC_321");
        Check(card.Taunt && card.DivineShield && card.IsRace(Race.MECHANICAL), "ETC_321 prints Taunt, Divine Shield and Mech");
        Check(Cards.FromId("CORE_GVG_085").Implemented, "fixture: CORE_GVG_085 Annoy-o-Tron is implemented");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var troupe = Core2026Proof.Summon(p, "ETC_321");
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(troupe.HasTaunt && troupe.HasDivineShield, "ETC_321 enters with Taunt and Divine Shield");
        Core2026Proof.Kill(g, troupe);
        var tokens = p.BoardZone.Where(m => m.Card.Id == "CORE_GVG_085").ToArray();
        Check(tokens.Length == 3, "ETC_321 Deathrattle summons three Annoy-o-Trons, got " + tokens.Length);
        Check(tokens.All(m => m.AttackDamage == 1 && m.Health == 2 && m.HasTaunt && m.HasDivineShield),
            "ETC_321 tokens are 1/2 Mechs with Taunt and Divine Shield");
        Check(ally.Zone == p.BoardZone, "ETC_321 leaves other friendly minions on the board");
    }

    private static void AlteredChord()
    {
        CheckIdentity("ETC_356", 5, 0, 0, CardType.SPELL);
        var card = Cards.FromId("ETC_356");
        Check(card.LifeSteal && card[GameTag.SPELL_SCHOOL] == 4, "ETC_356 prints Lifesteal and is a Nature spell");
        var hand = NewGame(CardClass.SHAMAN);
        var h = hand.Player1;
        var spell = ToHand(h, "ETC_356");
        Check(spell.Cost == 5, "ETC_356 costs (5) while not Overloaded, got " + spell.Cost);
        h.OverloadOwed = 1;
        hand.AuraUpdate();
        Check(spell.Cost == 2, "ETC_356 costs (3) less while Overloaded, got " + spell.Cost);
        h.OverloadOwed = 0;
        hand.AuraUpdate();
        Check(spell.Cost == 5, "ETC_356 returns to (5) once no longer Overloaded, got " + spell.Cost);

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        p.Hero.Damage = 10;
        p.OverloadOwed = 1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Generic.AddEnchantmentBlock(g, Cards.FromId("EX1_195e"), target, target);
        Generic.AddEnchantmentBlock(g, Cards.FromId("EX1_195e"), target, target); // 4/9
        Core2026Proof.Play(g, p, "ETC_356", target);
        Check(p.UsedMana == 2, "ETC_356 paid the Overload-discounted cost (2), used " + p.UsedMana);
        Check(target.Damage == 6 && target.Health == 3, "ETC_356 deals 6 damage to the target minion");
        Check(p.Hero.Health == 26, "ETC_356 Lifesteal heals the caster's hero for 6, got " + p.Hero.Health);

        var normal = NewGame(CardClass.SHAMAN);
        var q = normal.Player1;
        var yeti = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(normal, q, "ETC_356", yeti);
        Check(q.UsedMana == 5, "ETC_356 pays full (5) Mana without Overload, used " + q.UsedMana);
        Check(yeti.Zone == q.Opponent.GraveyardZone, "ETC_356 kills a 4/5 target without Overload");
    }

    private static void JiveInsect()
    {
        CheckIdentity("ETC_362", 5, 0, 0, CardType.SPELL);
        var card = Cards.FromId("ETC_362");
        Check(card[GameTag.OVERLOAD] == 1 && card.Overload == 2, "ETC_362 is Overload (2), got " + card.Overload);
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET), "ETC_362 requires a minion target");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_362", p.Opponent.BoardZone[0]);
        var transformed = p.Opponent.BoardZone.Single();
        Check(transformed.Card.Id == "EX1_298" && transformed.Card.Name == "Ragnaros the Firelord",
            "ETC_362 transforms the target into Ragnaros the Firelord, got " + transformed.Card.Id);
        Check(transformed.AttackDamage == 8 && transformed.Health == 8,
            "ETC_362 Ragnaros is an 8/8, got " + transformed.AttackDamage + "/" + transformed.Health);
        Check(p.OverloadOwed == 2, "ETC_362 books Overload (2), owed " + p.OverloadOwed);
    }

    private static void ChillVibes()
    {
        CheckIdentity("ETC_369", 3, 0, 0, CardType.SPELL);
        CheckToken("ETC_369t", 3, 3, 3);
        Check(Cards.FromId("ETC_369t").Taunt && Cards.FromId("ETC_369t").IsRace(Race.ELEMENTAL), "ETC_369t is a 3/3 Taunt Elemental");
        var plain = NewGame(CardClass.SHAMAN);
        var a = plain.Player1;
        a.Hero.Damage = 10;
        PlayWithRemaining(plain, a, "ETC_369", 5, a.Hero);
        Check(a.Hero.Health == 28, "ETC_369 restores 8 Health to the chosen hero, got " + a.Hero.Health);
        Check(a.BoardZone.Count == 0, "ETC_369 without Finale summons no Elemental");

        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        ally.Damage = 3;
        PlayWithRemaining(g, p, "ETC_369", 0, ally);
        Check(ally.Damage == 0 && ally.Health == 5, "ETC_369 Finale still restores 8 Health to the chosen minion");
        var elemental = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_369t");
        Check(elemental != null && elemental.AttackDamage == 3 && elemental.Health == 3 && elemental.HasTaunt,
            "ETC_369 Finale summons a 3/3 Elemental with Taunt");
    }

    private static void PackTheHouse()
    {
        CheckIdentity("ETC_370", 7, 0, 0, CardType.SPELL);
        var card = Cards.FromId("ETC_370");
        Check(card[GameTag.OVERLOAD] == 1 && card[(GameTag)2731] == 2 && card.Overload == 2, "ETC_370 is Overload (2)");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_370");
        var costs = p.BoardZone.Select(m => m.Card.Cost).OrderBy(c => c).ToArray();
        Check(p.BoardZone.Count == 4 && costs.SequenceEqual(new[] { 3, 4, 5, 6 }),
            "ETC_370 summons one random 6, 5, 4 and 3-Cost minion, got costs " + string.Join(",", costs));
        Check(p.OverloadOwed == 2, "ETC_370 books Overload (2), owed " + p.OverloadOwed);
    }

    private static void PeacefulPiper()
    {
        CheckIdentity("ETC_375", 1, 1, 1);
        var card = Cards.FromId("ETC_375");
        Check(card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1, "ETC_375 is a Choose One minion");
        Check(Cards.FromId("ETC_375a").Implemented && Cards.FromId("ETC_375b").Implemented, "ETC_375 option cards registered");

        var draw = NewGame(CardClass.DRUID, Deck("CS2_171", "CS2_182"));
        var a = draw.Player1;
        int deckBefore = a.DeckZone.Count;
        ChooseOneProof.PlayOption(draw, a, "ETC_375", 1);
        Check(a.BoardZone.Any(m => m.Card.Id == "ETC_375"), "ETC_375 enters play");
        Check(a.HandZone.Count == 1 && a.HandZone[0].Card.IsRace(Race.BEAST),
            "ETC_375 Friendly Face draws a Beast, got " + (a.HandZone.Count == 0 ? "none" : a.HandZone[0].Card.Id));
        Check(a.DeckZone.Count == deckBefore - 1, "ETC_375 Friendly Face draws from the physical deck");

        var discover = NewGame(CardClass.DRUID);
        var p = discover.Player1;
        ChooseOneProof.PlayOption(discover, p, "ETC_375", 2);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "ETC_375 Happy Hippie offers a three-card Discover");
        var offers = p.Choice.Choices.Select(id => discover.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST)), "ETC_375 Discover offers are all Beasts");
        int picked = p.Choice.Choices[0];
        Check(discover.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_375 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card.IsRace(Race.BEAST),
            "ETC_375 Discover adds the chosen Beast to hand");
    }

    private static void Fanboy()
    {
        CheckIdentity("JAM_027", 2, 2, 2);
        var card = Cards.FromId("JAM_027");
        Check(card.ChooseOne && card[GameTag.CHOOSE_ONE] == 1 && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_027 is a dual-class Choose One minion");
        Check(Cards.FromId("JAM_027a").Implemented && Cards.FromId("JAM_027b").Implemented, "JAM_027 option cards registered");
        Check(Cards.FromId("JAM_027ae").Implemented && Cards.FromId("JAM_027be").Implemented, "JAM_027 enchantments registered");
        Check(Cards.FromId("JAM_027a").PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET) &&
            Cards.FromId("JAM_027b").PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET), "JAM_027 options require a friendly target");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        ChooseOneProof.PlayOption(g, p, "JAM_027", 1, ally);
        Check(ally.AttackDamage == 6 && ally.Health == 5 && ally.IsRush,
            "JAM_027 Zok Rocks! gives +2 Attack and Rush, got " + ally.AttackDamage + "/" + ally.Health + " rush=" + ally.IsRush);
        Check(!ally.HasLifeSteal, "JAM_027 Zok Rocks! does not grant Lifesteal");

        var heal = NewGame(CardClass.PRIEST);
        var q = heal.Player1;
        var target = Core2026Proof.Summon(q, "CS2_182");
        ChooseOneProof.PlayOption(heal, q, "JAM_027", 2, target);
        Check(target.AttackDamage == 4 && target.Health == 7 && target.HasLifeSteal,
            "JAM_027 Poison Bloom!! gives +2 Health and Lifesteal, got " + target.AttackDamage + "/" + target.Health + " lifesteal=" + target.HasLifeSteal);
        Check(!target.IsRush, "JAM_027 Poison Bloom!! does not grant Rush");
    }

    private static void Synthesize()
    {
        CheckIdentity("ETC_535", 1, 0, 0, CardType.SPELL);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_535");
        Check(p.HandZone.Count == 3, "ETC_535 adds three Elementals, got " + p.HandZone.Count);
        var added = p.HandZone.ToArray();
        Check(added.All(x => x is Minion && x.Card.IsRace(Race.ELEMENTAL)),
            "ETC_535 adds Elemental minions: " + string.Join(",", added.Select(x => x.Card.Id)));
        var costs = added.Select(x => x.Card.Cost).OrderBy(c => c).ToArray();
        Check(costs.SequenceEqual(new[] { 1, 2, 3 }), "ETC_535 adds one 1, 2 and 3-Cost Elemental, got costs " + string.Join(",", costs));
        Check(added.All(x => x.Card.Implemented), "ETC_535 picks implemented cards");
    }

    private static void MisterMukla()
    {
        CheckIdentity("ETC_836", 6, 10, 10);
        var card = Cards.FromId("ETC_836");
        Check(card.Rush && card.IsRace(Race.BEAST), "ETC_836 prints Rush and is a Beast");
        Check(Cards.FromId("EX1_014t").Implemented && Cards.FromId("EX1_014t").Type == CardType.SPELL &&
            Cards.FromId("EX1_014t").Cost == 1 && Cards.FromId("EX1_014t").Name == "Bananas",
            "fixture: EX1_014t is the implemented 1-cost Bananas spell");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Play(g, p, "ETC_836");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_836"), "ETC_836 Mister Mukla enters play");
        Check(q.HandZone.Count == 10 && q.HandZone.All(c => c.Card.Id == "EX1_014t"),
            "ETC_836 fills the opponent's empty hand with ten Bananas, got " + q.HandZone.Count);
        Check(p.HandZone.Count == 0, "ETC_836 adds no Bananas to its own controller's hand");

        var partial = NewGame(CardClass.HUNTER);
        var a = partial.Player1;
        for (int i = 0; i < 8; i++) ToHand(a.Opponent, "CS2_182");
        Core2026Proof.Play(partial, a, "ETC_836");
        Check(a.Opponent.HandZone.Count == 10, "ETC_836 tops the opponent's hand up to ten cards, got " + a.Opponent.HandZone.Count);
        Check(a.Opponent.HandZone.Count(c => c.Card.Id == "EX1_014t") == 2, "ETC_836 adds only the missing two Bananas");
        Check(a.Opponent.HandZone.Count(c => c.Card.Id == "CS2_182") == 8, "ETC_836 keeps the opponent's existing cards");
    }

    private static void Jitterbug()
    {
        CheckIdentity("ETC_324", 4, 4, 3);
        Check(Cards.FromId("ETC_324").DivineShield, "ETC_324 prints Divine Shield");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var bug = Core2026Proof.Summon(p, "ETC_324");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Attack(g, bug, enemy);
        Check(!bug.HasDivineShield, "fixture: Jitterbug's own Divine Shield is lost in combat");
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deckBefore - 1,
            "ETC_324 draws a card after a friendly character loses Divine Shield, hand=" + p.HandZone.Count);

        var h = NewGame(CardClass.PALADIN);
        var q = h.Player1;
        Core2026Proof.Summon(q, "ETC_324");
        var annoy = Core2026Proof.Summon(q.Opponent, "CORE_GVG_085");
        var attacker = Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Attack(h, attacker, annoy);
        Check(!annoy.HasDivineShield, "fixture: the enemy Annoy-o-Tron lost its Divine Shield");
        Check(q.HandZone.Count == 0, "ETC_324 does not draw when an enemy loses Divine Shield");
    }

    private static void Snakebite()
    {
        CheckIdentity("ETC_410", 2, 1, 1);
        CheckEnchant("ETC_410e", "+1/+1.");
        Check(Cards.FromId("ETC_410").Rush, "ETC_410 prints Rush");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Kill(g, ally);
        Core2026Proof.Kill(g, enemy);
        Core2026Proof.Play(g, p, "ETC_410");
        var snake = p.BoardZone.Single(m => m.Card.Id == "ETC_410");
        Check(snake.AttackDamage == 3 && snake.Health == 3 && snake.IsRush,
            "ETC_410 gains +1/+1 for each of two minions that died this turn, got " + snake.AttackDamage + "/" + snake.Health);

        var none = NewGame(CardClass.DEMONHUNTER);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "ETC_410");
        var plain = q.BoardZone.Single(m => m.Card.Id == "ETC_410");
        Check(plain.AttackDamage == 1 && plain.Health == 1, "ETC_410 stays a 1/1 with no deaths this turn");
    }

    // ---------------------------------------------------------------- ROUND 5 WAVE 1

    private static void VoidVirtuoso()
    {
        CheckIdentity("ETC_081", 1, 1, 3);
        var card = Cards.FromId("ETC_081");
        Check(card.Class == CardClass.WARLOCK, "ETC_081 is a Warlock card");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_081");
        Check(p.Hero.IsImmune, "ETC_081 makes your hero Immune during your turn");
        Check(!p.Opponent.Hero.IsImmune, "ETC_081 does not make the enemy hero Immune");
        int before = p.Hero.Damage;
        new DamageTask(3, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
        Check(p.Hero.Damage == before, "ETC_081 prevents damage to the Immune hero during your turn");

        Core2026Proof.End(g); // opponent's turn
        Check(g.CurrentPlayer == p.Opponent, "fixture: opponent's turn");
        Check(!p.Hero.IsImmune, "ETC_081 hero is not Immune during the opponent's turn");
        new DamageTask(3, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
        Check(p.Hero.Damage == before + 3, "ETC_081 hero takes damage again on the opponent's turn, got " + p.Hero.Damage);

        Core2026Proof.End(g); // back to own turn
        Check(p.Hero.IsImmune, "ETC_081 regains Immunity at the start of the controller's next turn");
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "ETC_081"));
        Check(!p.Hero.IsImmune, "ETC_081 Immunity ends when the minion leaves play");
    }

    private static void EyeOfShadow()
    {
        CheckIdentity("ETC_398", 2, 2, 3);
        Check(Cards.FromId("ETC_398").Class == CardClass.DEMONHUNTER, "ETC_398 is a Demon Hunter card");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        p.Hero.Damage = 10;
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe 3/2
        Check(p.Hero.Weapon != null, "fixture: weapon equipped");
        Core2026Proof.Play(g, p, "ETC_398");
        Check(p.Hero.HasLifeSteal, "ETC_398 gives your hero Lifesteal");
        Check(!p.Opponent.Hero.HasLifeSteal, "ETC_398 does not give the enemy hero Lifesteal");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == enemy.Id);
        Check(attack != null && g.Process(attack), "hero attack accepted");
        Check(enemy.Damage == 3, "fixture: the hero's weapon dealt 3 damage");
        Check(p.Hero.Health == 19,
            "ETC_398 hero Lifesteal heals 3 for the 3 damage the hero dealt, then the hero takes 4 combat damage (20+3-4=19), got " + p.Hero.Health);
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "ETC_398"));
        Check(!p.Hero.HasLifeSteal, "ETC_398 hero Lifesteal ends when the minion leaves play");
    }

    private static void Funkfin()
    {
        CheckIdentity("ETC_337", 3, 2, 2);
        Check(Cards.FromId("ETC_337").DivineShield, "ETC_337 prints Divine Shield");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_337");
        var funk = p.BoardZone.Single(m => m.Card.Id == "ETC_337");
        Check(funk.HasDivineShield && funk.AttackDamage == 4,
            "ETC_337 has Divine Shield and gives itself +2 Attack, got " + funk.AttackDamage);
        var annoy = Core2026Proof.Summon(p, "CORE_GVG_085"); // 1/2 Divine Shield
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5 no Divine Shield
        var enemyDs = Core2026Proof.Summon(p.Opponent, "CORE_GVG_085");
        Check(annoy.AttackDamage == 3, "ETC_337 gives a friendly Divine Shield minion +2 Attack, got " + annoy.AttackDamage);
        Check(ally.AttackDamage == 4, "ETC_337 leaves friendly minions without Divine Shield unchanged, got " + ally.AttackDamage);
        Check(enemyDs.AttackDamage == 1, "ETC_337 leaves enemy Divine Shield minions unchanged, got " + enemyDs.AttackDamage);

        Core2026Proof.Attack(g, funk, enemyDs); // taunt forces Funkfin to attack the enemy Annoy-o-Tron
        Check(!funk.HasDivineShield && !enemyDs.HasDivineShield, "fixture: both Divine Shields were lost in combat");
        Check(funk.AttackDamage == 2, "ETC_337 Funkfin loses the +2 Attack after its own Divine Shield is lost, got " + funk.AttackDamage);
        Check(annoy.AttackDamage == 3, "ETC_337 other friendly Divine Shield minion keeps +2 Attack, got " + annoy.AttackDamage);
        Check(enemyDs.AttackDamage == 1, "ETC_337 enemy minion still has no bonus after losing its shield, got " + enemyDs.AttackDamage);
    }

    private static void AudioSplitter()
    {
        CheckIdentity("ETC_536", 2, 3, 2);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var splitter = Core2026Proof.Summon(p, "ETC_536");
        ToHand(p, "CS2_029"); // Fireball, 4
        ToHand(p, "CS2_023"); // Arcane Intellect, 3
        ToHand(p, "CS2_025"); // Arcane Explosion, 2
        Core2026Proof.Kill(g, splitter);
        Check(p.HandZone.Count == 4, "ETC_536 copies one spell, hand got " + p.HandZone.Count);
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_029") == 2, "ETC_536 copies the highest Cost spell (Fireball)");
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_023") == 1 && p.HandZone.Count(c => c.Card.Id == "CS2_025") == 1,
            "ETC_536 leaves lower Cost spells uncopied");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        var noSpell = Core2026Proof.Summon(q, "ETC_536");
        ToHand(q, "CS2_182");
        Core2026Proof.Kill(h, noSpell);
        Check(q.HandZone.Count == 1 && q.HandZone[0].Card.Id == "CS2_182", "ETC_536 does nothing without a spell in hand");
    }

    private static void LeadDancer()
    {
        CheckIdentity("ETC_328", 6, 4, 2);
        var g = NewGame(CardClass.PALADIN, Deck("CS2_182", "CS2_171")); // 4-Attack Yetis and 1-Attack Boars
        var p = g.Player1;
        var dancer = Core2026Proof.Summon(p, "ETC_328");
        int deckBefore = p.DeckZone.Count;
        int yetisBefore = p.DeckZone.Count(c => c.Card.Id == "CS2_182");
        Core2026Proof.Kill(g, dancer);
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "CS2_171",
            "ETC_328 summons a deck minion with less Attack than the 4-Attack Lead Dancer, got " +
            (p.BoardZone.Count == 0 ? "none" : p.BoardZone[0].Card.Id));
        Check(p.DeckZone.Count == deckBefore - 1, "ETC_328 pulls the summoned minion out of the deck");
        Check(p.DeckZone.Count(c => c.Card.Id == "CS2_182") == yetisBefore, "ETC_328 leaves equal-Attack minions in the deck");

        var none = NewGame(CardClass.PALADIN, Deck("CS2_182")); // only 4-Attack minions
        var q = none.Player1;
        var dancer2 = Core2026Proof.Summon(q, "ETC_328");
        int deck2 = q.DeckZone.Count;
        Core2026Proof.Kill(none, dancer2);
        Check(q.BoardZone.Count == 0 && q.DeckZone.Count == deck2,
            "ETC_328 summons nothing when no deck minion has less Attack");
    }

    private static void Beatboxer()
    {
        CheckIdentity("ETC_072", 3, 4, 3);
        Check(Cards.FromId("ETC_072").Combo, "ETC_072 prints Combo");
        var plain = NewGame(CardClass.ROGUE);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "ETC_072");
        Check(a.Opponent.Hero.Damage == 0 && a.Opponent.BoardZone.Count == 0, "ETC_072 without Combo deals no damage");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GAME_005"); // Coin activates Combo
        Core2026Proof.Play(g, p, "ETC_072");
        Check(p.Opponent.Hero.Damage == 4, "ETC_072 Combo deals 4 damage to the lone enemy hero, got " + p.Opponent.Hero.Damage);

        var spread = NewGame(CardClass.ROGUE);
        var q = spread.Player1;
        Core2026Proof.Play(spread, q, "GAME_005");
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5 survives all four hits
        Core2026Proof.Play(spread, q, "ETC_072");
        Check(q.Opponent.Hero.Damage + enemy.Damage == 4,
            "ETC_072 Combo splits 4 total damage among all enemies, got hero " + q.Opponent.Hero.Damage + " + minion " + enemy.Damage);
        Check(q.BoardZone.Single(m => m.Card.Id == "ETC_072").Health == 3, "ETC_072 itself takes no damage");
    }

    private static void DiscJockey()
    {
        CheckIdentity("ETC_077", 2, 4, 1);
        Check(Cards.FromId("ETC_077").Combo, "ETC_077 prints Combo");
        var plain = NewGame(CardClass.ROGUE);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "ETC_077");
        Check(a.HandZone.Count == 0, "ETC_077 without Combo adds nothing");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GAME_005");
        Core2026Proof.Play(g, p, "ETC_077");
        Check(p.HandZone.Count == 1, "ETC_077 Combo adds one card, got " + p.HandZone.Count);
        Check(p.HandZone[0].Card.Combo && p.HandZone[0].Card.Implemented && p.HandZone[0].Card.Id != "ETC_077",
            "ETC_077 adds a random implemented Combo card other than itself, got " +
            (p.HandZone.Count == 0 ? "none" : p.HandZone[0].Card.Id));
    }

    private static void PowerChordSynchronize()
    {
        CheckIdentity("ETC_338", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_338")[GameTag.SPELL_SCHOOL] == 5, "ETC_338 is a Holy spell");
        CheckEnchant("ETC_338e", "+1/+2.");
        var plain = NewGame(CardClass.PRIEST);
        var a = plain.Player1;
        var allyA = Core2026Proof.Summon(a, "CS2_182");
        PlayWithRemaining(plain, a, "ETC_338", 6, allyA);
        Check(a.HandZone.Count == 1 && a.HandZone[0].Card.Id == "CS2_182",
            "ETC_338 adds a copy of the chosen minion to hand");
        Check(allyA.AttackDamage == 4 && allyA.Health == 5 && a.HandZone[0].Cost == 4,
            "ETC_338 without Finale leaves both the target and the copy unchanged");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        PlayWithRemaining(g, p, "ETC_338", 0, ally);
        Check(ally.AttackDamage == 5 && ally.Health == 7,
            "ETC_338 Finale gives the original minion +1/+2, got " + ally.AttackDamage + "/" + ally.Health);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182", "ETC_338 Finale still adds the copy");
        var copy = p.HandZone[0];
        Core2026Proof.PlayEntity(g, p, copy);
        var onBoard = p.BoardZone.Single(m => m.Id == copy.Id);
        Check(onBoard.Card.Id == "CS2_182" && onBoard.AttackDamage == 5 && onBoard.Health == 7,
            "ETC_338 Finale also gives the copy +1/+2, got " + onBoard.AttackDamage + "/" + onBoard.Health);
    }

    private static void TasteOfChaos()
    {
        CheckIdentity("ETC_394", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_394")[GameTag.SPELL_SCHOOL] == 7, "ETC_394 is a Fel spell");
        Check(Cards.FromId("ETC_394").PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET), "ETC_394 requires a minion target");
        var plain = NewGame(CardClass.DEMONHUNTER);
        var a = plain.Player1;
        var targetA = Core2026Proof.Summon(a.Opponent, "CS2_182");
        PlayWithRemaining(plain, a, "ETC_394", 6, targetA);
        Check(targetA.Damage == 2 && targetA.Health == 3, "ETC_394 deals 2 damage to the target minion");
        Check(a.Choice == null && a.HandZone.Count == 0, "ETC_394 without Finale does not Discover");

        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var target = Core2026Proof.Summon(p.Opponent, "CS2_182");
        PlayWithRemaining(g, p, "ETC_394", 0, target);
        Check(target.Damage == 2, "ETC_394 Finale still deals 2 damage");
        Check(p.Choice != null && p.Choice.Choices.Count >= 1, "ETC_394 Finale offers a Discover choice");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == 7),
            "ETC_394 Discover offers are Fel spells: " + string.Join(",", offers.Select(c => c.Id)));
        int picked = p.Choice.Choices[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_394 Discover pick accepted");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Id == picked && p.HandZone[0].Card[GameTag.SPELL_SCHOOL] == 7,
            "ETC_394 adds the chosen Fel spell to hand");
    }

    private static void Pyrotechnician()
    {
        CheckIdentity("ETC_540", 4, 2, 5);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Summon(p, "ETC_540");
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball
        Check(p.HandZone.Count == 1 && p.HandZone[0] is Spell && p.HandZone[0].Card[GameTag.SPELL_SCHOOL] == 2,
            "ETC_540 adds a random Fire spell after you cast a spell, got " +
            (p.HandZone.Count == 0 ? "none" : string.Join(",", p.HandZone.Select(h => h.Card.Id))));

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.Summon(q, "ETC_540");
        Core2026Proof.End(h); // opponent's turn: the opponent is now the current player
        Core2026Proof.Play(h, q.Opponent, "CS2_029", q.Hero); // enemy spell
        Check(q.HandZone.Count == 0, "ETC_540 does not trigger when the opponent casts a spell");
    }

    private static void ArrowSmith()
    {
        CheckIdentity("ETC_833", 2, 2, 3);
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Summon(p, "ETC_833");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        enemy.Damage = 4; // 1 Health: the lowest Health enemy
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: draws two, deals no damage
        Check(enemy.Zone == p.Opponent.GraveyardZone, "ETC_833 deals 1 damage to the lowest Health enemy (the 1-Health minion dies)");
        Check(p.Opponent.Hero.Damage == 0, "ETC_833 does not hit the higher-Health enemy hero");

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        Core2026Proof.Summon(q, "ETC_833");
        Core2026Proof.Play(h, q, "CS2_023");
        Check(q.Opponent.Hero.Damage == 1, "ETC_833 hits the enemy hero when it is the lowest Health enemy, got " + q.Opponent.Hero.Damage);

        var e = NewGame(CardClass.HUNTER);
        var ep = e.Player1;
        Core2026Proof.Summon(ep, "ETC_833");
        Core2026Proof.End(e); // opponent's turn
        Core2026Proof.Play(e, ep.Opponent, "CS2_023");
        Check(ep.Opponent.Hero.Damage == 0 && ep.Hero.Damage == 0, "ETC_833 does not trigger when the opponent casts a spell");
    }

    private static void StereoTotem()
    {
        CheckIdentity("ETC_105", 2, 0, 3);
        CheckEnchant("ETC_105e", "+2/+2.");
        Check(Cards.FromId("ETC_105").IsRace(Race.TOTEM), "ETC_105 is a Totem");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Summon(p, "ETC_105");
        var yeti = ToHand(p, "CS2_182");
        var fireball = ToHand(p, "CS2_029");
        Core2026Proof.End(g); // end of own turn: Stereo Totem triggers
        Core2026Proof.End(g); // opponent's turn end: Stereo Totem must not trigger again
        Core2026Proof.PlayEntity(g, p, yeti);
        var played = p.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(played.AttackDamage == 6 && played.Health == 7,
            "ETC_105 gives a random minion in hand +2/+2 once at the end of your turn, got " + played.AttackDamage + "/" + played.Health);
        Check(fireball.Zone == p.HandZone && fireball.Cost == 4, "ETC_105 leaves spells in hand untouched");
    }

    private static void MerchSeller()
    {
        CheckIdentity("ETC_111", 4, 3, 5);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Summon(p, "ETC_111");
        int qDeckBefore = q.DeckZone.Count;
        Core2026Proof.End(g); // end of own turn: put a random spell on top of q's deck; q starts a turn and draws it
        Check(q.HandZone.Count == 1 && q.HandZone[0] is Spell,
            "ETC_111 puts a random spell on top of the opponent's deck and they draw it next, got " +
            string.Join(",", q.HandZone.Select(h => h.Card.Id)) + " top=" + (q.DeckZone.TopCard?.Card.Id ?? "none"));
        Check(q.DeckZone.Count == qDeckBefore, "ETC_111 added one card to the opponent's deck and the turn draw removed it");
        Check(p.HandZone.Count == 0, "ETC_111 adds nothing to its own controller's hand");

        Core2026Proof.End(g); // end of opponent's turn: Merch Seller only triggers at the end of your own turn
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_182",
            "ETC_111 does not trigger at the end of the opponent's turn; player drew their own Yeti, got " +
            string.Join(",", p.HandZone.Select(h => h.Card.Id)));
        Check(q.HandZone.Count == 1, "ETC_111 added nothing further to the opponent's hand");
    }

    private static void Freebird()
    {
        CheckIdentity("ETC_336", 4, 2, 2);
        CheckEnchant("ETC_336e", "+1/+1.");
        Check(Cards.FromId("ETC_336").Charge, "ETC_336 prints Charge");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_336");
        // Newly played minions are placed at the left of the board (index 0); keep the references by identity.
        var firstBird = p.BoardZone.Single();
        Check(firstBird.AttackDamage == 2 && firstBird.Health == 2, "ETC_336 as the first Freebird stays a 2/2");
        Core2026Proof.Play(g, p, "ETC_336");
        var secondBird = p.BoardZone.Single(m => m != firstBird);
        Check(secondBird.AttackDamage == 3 && secondBird.Health == 3,
            "ETC_336 second Freebird gains +1/+1 for the first, got " + secondBird.AttackDamage + "/" + secondBird.Health);
        Core2026Proof.Play(g, p, "ETC_336");
        var thirdBird = p.BoardZone.Single(m => m != firstBird && m != secondBird);
        Check(thirdBird.AttackDamage == 4 && thirdBird.Health == 4,
            "ETC_336 third Freebird gains +1/+1 for each other Freebird played, got " + thirdBird.AttackDamage + "/" + thirdBird.Health);
        Check(firstBird.AttackDamage == 2 && firstBird.Health == 2, "ETC_336 does not retroactively buff earlier Freebirds");
    }

    private static void RhymeSpinner()
    {
        CheckIdentity("ETC_073", 3, 1, 3);
        CheckEnchant("ETC_073e", "+1/+1.");
        Check(Cards.FromId("ETC_073").Rush && Cards.FromId("ETC_073").Combo, "ETC_073 prints Rush and Combo");
        var plain = NewGame(CardClass.ROGUE);
        var a = plain.Player1;
        Core2026Proof.Play(plain, a, "ETC_073");
        var plainSpinner = a.BoardZone.Single(m => m.Card.Id == "ETC_073");
        Check(plainSpinner.AttackDamage == 1 && plainSpinner.Health == 3, "ETC_073 without Combo stays a 1/3");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "GAME_005"); // Coin: enables Combo but is not a Combo card
        Core2026Proof.Play(g, p, "ETC_073");
        var first = p.BoardZone.Single(m => m.Card.Id == "ETC_073");
        Check(first.AttackDamage == 1 && first.Health == 3, "ETC_073 with Combo but no other Combo cards played stays a 1/3");
        Core2026Proof.Play(g, p, "JAM_021"); // One Hit Wonder: a Combo card
        Core2026Proof.Play(g, p, "ETC_073");
        var second = p.BoardZone.Single(m => m.Card.Id == "ETC_073" && m != first);
        Check(second.AttackDamage == 3 && second.Health == 5,
            "ETC_073 second copy gains +1/+1 for each other Combo card played (One Hit Wonder and first Rhyme Spinner), got " +
            second.AttackDamage + "/" + second.Health);
    }

    private static void PowerSlider()
    {
        CheckIdentity("ETC_408", 3, 2, 3);
        CheckEnchant("ETC_408e", "+1/+1.");
        Check(Cards.FromId("ETC_408").Rush, "ETC_408 prints Rush");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_065"); // Voidwalker: Demon
        Core2026Proof.Play(g, p, "CS2_171"); // Stonetusk Boar: Beast
        Core2026Proof.Play(g, p, "CS2_172"); // Bloodfen Raptor: Beast (duplicate type)
        Core2026Proof.Play(g, p, "CORE_GVG_085"); // Annoy-o-Tron: Mech
        Core2026Proof.Play(g, p, "CS2_182"); // Chillwind Yeti: no minion type
        Core2026Proof.Play(g, p, "ETC_408");
        var slider = p.BoardZone.Single(m => m.Card.Id == "ETC_408");
        Check(slider.AttackDamage == 5 && slider.Health == 6,
            "ETC_408 gains +1/+1 for each distinct minion type played (Demon, Beast, Mech = 3), got " + slider.AttackDamage + "/" + slider.Health);

        var none = NewGame(CardClass.WARRIOR);
        var q = none.Player1;
        Core2026Proof.Play(none, q, "ETC_408");
        var plain = q.BoardZone.Single(m => m.Card.Id == "ETC_408");
        Check(plain.AttackDamage == 2 && plain.Health == 3, "ETC_408 with no prior minions stays a 2/3");
    }

    private static void OutfitTailor()
    {
        CheckIdentity("ETC_420", 3, 2, 2);
        CheckEnchant("ETC_420e", "Increased stats.");
        var card = Cards.FromId("ETC_420");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET), "ETC_420 requires a friendly target");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_420", ally);
        Check(ally.AttackDamage == 6 && ally.Health == 7,
            "ETC_420 gives the friendly target +2/+2 equal to the 2/2 Outfit Tailor, got " + ally.AttackDamage + "/" + ally.Health);

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        var target = Core2026Proof.Summon(q, "CS2_182");
        var tailor = (Minion)Core2026Proof.Add(q, "ETC_420");
        Generic.AddEnchantmentBlock(h, Cards.FromId("SW_054e"), tailor, tailor); // +1/+1
        Generic.AddEnchantmentBlock(h, Cards.FromId("SW_054e"), tailor, tailor); // 4/4 in hand
        Check(tailor.AttackDamage == 4 && tailor.Health == 4, "fixture: 4/4 Outfit Tailor buffed in hand");
        Core2026Proof.PlayEntity(h, q, tailor, target);
        Check(target.AttackDamage == 8 && target.Health == 9,
            "ETC_420 uses the Tailor's current Attack and Health (4/4) for the buff, got target " + target.AttackDamage + "/" + target.Health);
    }

    private static void Inzah()
    {
        CheckIdentity("ETC_371", 5, 5, 5);
        Check(Cards.FromId("ETC_371e1").Implemented, "ETC_371e1 Super Cool registered");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var overloadCard = ToHand(p, "ETC_370"); // 7-cost Overload spell
        var normal = ToHand(p, "CS2_182"); // 4-cost Yeti, no Overload
        Check(overloadCard.Cost == 7 && normal.Cost == 4, "fixture: printed costs before Inzah");
        Core2026Proof.Play(g, p, "ETC_371");
        Check(overloadCard.Cost == 6, "ETC_371 reduces Overload cards already in hand by (1), got " + overloadCard.Cost);
        Check(normal.Cost == 4, "ETC_371 leaves non-Overload cards unchanged, got " + normal.Cost);
        Core2026Proof.Kill(g, p.BoardZone.Single(m => m.Card.Id == "ETC_371"));
        Check(overloadCard.Cost == 6, "ETC_371 Overload discount lasts for the rest of the game after Inzah dies, got " + overloadCard.Cost);
        var second = ToHand(p, "JAM_013"); // 2-cost Overload spell added later
        g.AuraUpdate();
        Check(second.Cost == 1, "ETC_371 discounts Overload cards added later too, got " + second.Cost);
    }

    // ---------------------------------------------------------------- ROUND 5 WAVE 2

    private static void HeartbreakerHedanis()
    {
        CheckIdentity("ETC_334", 4, 4, 8);
        Check(Cards.FromId("ETC_334").Class == CardClass.PRIEST, "ETC_334 is a Priest card");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_334");
        var hedanis = p.BoardZone.Single(m => m.Card.Id == "ETC_334");
        Check(hedanis.Damage == 4 && hedanis.Health == 4, "ETC_334 Battlecry deals 4 damage to itself, got Damage=" + hedanis.Damage);
        Check(p.Opponent.Hero.Damage == 0, "ETC_334 does not trigger Overheal before it is healed");
        Core2026Proof.Play(g, p, "ETC_369", hedanis); // Chill Vibes: Restore 8 Health
        Check(hedanis.Damage == 0 && hedanis.Health == 8, "fixture: Chill Vibes healed Hedanis to full, got Health=" + hedanis.Health);
        Check(p.Opponent.Hero.Damage == 5, "ETC_334 Overheal deals 5 damage to the random enemy (lone enemy hero), got " + p.Opponent.Hero.Damage);
    }

    private static void Heartthrob()
    {
        CheckIdentity("ETC_339", 3, 2, 5);
        Check(Cards.FromId("ETC_339").Class == CardClass.PRIEST, "ETC_339 is a Priest card");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var heart = Core2026Proof.Summon(p, "ETC_339");
        heart.Damage = 2; // 5 Health with 2 missing
        Core2026Proof.Play(g, p, "ETC_369", heart); // heal 8 into 2 missing -> Overheal 6
        Check(heart.Damage == 0, "fixture: Heartthrob healed to full");
        var summoned = p.BoardZone.Where(m => m.Id != heart.Id).ToArray();
        Check(summoned.Length == 1 && summoned[0].Card.Cost == 6,
            "ETC_339 Overheal summons a random minion with Cost equal to the 6 overhealed, got " +
            string.Join(",", summoned.Select(m => m.Card.Id + ":" + m.Card.Cost)));

        // Healing exactly to full (2 into 2 missing) is not Overheal: nothing is summoned.
        var h = NewGame(CardClass.PRIEST);
        var q = h.Player1;
        var heart2 = Core2026Proof.Summon(q, "ETC_339");
        var source = q.Hero;
        heart2.Damage = 2;
        new HealTask(2, EntityType.TARGET).Process(h, q, source, heart2, new TaskStack());
        Check(heart2.Damage == 0 && q.BoardZone.Count == 1,
            "ETC_339 does not trigger when a 2-Health heal exactly fills 2 missing Health");
    }

    private static void AmbientLightspawn()
    {
        CheckIdentity("JAM_024", 4, 3, 4);
        CheckEnchant("JAM_024e", "+2/+2.");
        var plain = NewGame(CardClass.PRIEST);
        var a = plain.Player1;
        var allyA = Core2026Proof.Summon(a, "CS2_182");
        PlayWithRemaining(plain, a, "JAM_024", 5);
        Check(a.BoardZone.Any(m => m.Card.Id == "JAM_024"), "JAM_024 enters play");
        Check(allyA.AttackDamage == 4 && allyA.Health == 5, "JAM_024 without Finale or Overheal gives no buff");

        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        PlayWithRemaining(g, p, "JAM_024", 0);
        var spawn = p.BoardZone.Single(m => m.Card.Id == "JAM_024");
        Check(spawn.AttackDamage == 3 && spawn.Health == 4, "JAM_024 does not buff itself");
        Check(ally.AttackDamage == 6 && ally.Health == 7,
            "JAM_024 Finale gives another random friendly minion +2/+2, got " + ally.AttackDamage + "/" + ally.Health);

        var h = NewGame(CardClass.PRIEST);
        var q = h.Player1;
        var ally2 = Core2026Proof.Summon(q, "CS2_182");
        var spawn2 = Core2026Proof.Summon(q, "JAM_024");
        spawn2.Damage = 2; // missing 2; heal 8 -> Overheal 6
        Core2026Proof.Play(h, q, "ETC_369", spawn2);
        Check(ally2.AttackDamage == 6 && ally2.Health == 7,
            "JAM_024 Overheal gives another random friendly minion +2/+2, got " + ally2.AttackDamage + "/" + ally2.Health);
        Check(spawn2.AttackDamage == 3 && spawn2.Health == 4 && spawn2.Damage == 0,
            "JAM_024 Overheal heals itself to full without buffing itself");
    }

    private static void Dreamboat()
    {
        CheckIdentity("ETC_332", 2, 1, 2);
        CheckEnchant("ETC_332e", "+1/+1.");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var full = Core2026Proof.Summon(p, "CS2_182"); // missing 0 -> Overhealed by a 3 heal
        var light = Core2026Proof.Summon(p, "CS2_182");
        light.Damage = 2; // missing 2 -> Overhealed (3 > 2)
        var heavy = Core2026Proof.Summon(p, "CS2_182");
        heavy.Damage = 4; // missing 4 -> not Overhealed (3 <= 4)
        Core2026Proof.Play(g, p, "ETC_332");
        var boat = p.BoardZone.Single(m => m.Card.Id == "ETC_332");
        Check(full.Damage == 0 && full.Health == 5, "ETC_332 leaves a full-Health friendly minion at full Health");
        Check(light.Damage == 0 && light.Health == 5, "ETC_332 restores 3 Health to a damaged friendly minion (to full)");
        Check(heavy.Damage == 1 && heavy.Health == 4, "ETC_332 restores only 3 Health to a heavily damaged friendly minion");
        Check(boat.AttackDamage == 3 && boat.Health == 4,
            "ETC_332 gains +1/+1 for each of the two Overhealed minions (not the third), got " + boat.AttackDamage + "/" + boat.Health);
    }

    private static void FunnelCake()
    {
        CheckIdentity("JAM_025", 2, 0, 0, CardType.SPELL);
        var card = Cards.FromId("JAM_025");
        Check(card[GameTag.MULTIPLE_CLASSES] != 0 && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET),
            "JAM_025 is dual-class and requires a minion target");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        for (int i = 0; i < 3; i++) Core2026Proof.Summon(p, "CS2_182");
        var board = p.BoardZone.ToArray();
        var left = board[0];
        var middle = board[1];
        var right = board[2];
        left.Damage = 0; // missing 0 -> Overhealed
        middle.Damage = 4; // missing 4 -> not Overhealed
        right.Damage = 2; // missing 2 -> Overhealed
        var source = Core2026Proof.Add(p, "JAM_025");
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && t.Target?.Id == middle.Id);
        Check(task != null && g.Process(task), "JAM_025 play accepted");
        Check(left.Damage == 0 && middle.Damage == 1 && right.Damage == 0,
            "JAM_025 restores 3 Health to the target and both neighbors: left/middle/right damage " +
            left.Damage + "/" + middle.Damage + "/" + right.Damage);
        Check(p.UsedMana == 0, "JAM_025 refreshes one Mana Crystal for each of the two Overhealed minions, UsedMana=" + p.UsedMana);

        // No Overheal: three minions each missing 4, so healing 3 is never Overheal and no Mana is refreshed.
        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        for (int i = 0; i < 3; i++) Core2026Proof.Summon(q, "CS2_182");
        var board2 = q.BoardZone.ToArray();
        foreach (var m in board2) m.Damage = 4;
        var source2 = Core2026Proof.Add(q, "JAM_025");
        q.BaseMana = 10; q.UsedMana = 0; q.TemporaryMana = 0;
        var task2 = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source2.Id && t.Target?.Id == board2[1].Id);
        Check(task2 != null && h.Process(task2), "JAM_025 second play accepted");
        Check(board2.All(m => m.Damage == 1), "JAM_025 heals each heavily damaged minion for 3");
        Check(q.UsedMana == 2, "JAM_025 refreshes no Mana when nobody is Overhealed, UsedMana=" + q.UsedMana);
    }

    private static void RazorfenRockstar()
    {
        CheckIdentity("ETC_355", 1, 1, 3);
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Summon(p, "ETC_355");
        Check(p.Hero.Armor == 0, "fixture: hero starts with no Armor");
        Core2026Proof.Play(g, p, "EX1_606"); // Shield Block: Gain 5 Armor. Draw a card.
        Check(p.Hero.Armor == 7, "ETC_355 adds 2 more Armor after the hero gains 5 (exactly once, no recursion), got " + p.Hero.Armor);
        Core2026Proof.Play(g, p, "ETC_363"); // Verse Riff: Gain 2 Armor
        Check(p.Hero.Armor == 11, "ETC_355 triggers again on the next Armor gain (2 -> 4), got " + p.Hero.Armor);

        int mine = p.Hero.Armor;
        Core2026Proof.End(g); // opponent's turn
        Check(g.CurrentPlayer == p.Opponent, "fixture: opponent's turn");
        Core2026Proof.Play(g, p.Opponent, "EX1_606");
        Check(p.Opponent.Hero.Armor == 5, "fixture: opponent gained 5 Armor");
        Check(p.Hero.Armor == mine, "ETC_355 does not trigger when the opponent gains Armor, got " + p.Hero.Armor);
    }

    private static void VerseRiff()
    {
        CheckIdentity("ETC_363", 1, 0, 0, CardType.SPELL);
        CheckEnchant("ETC_363e", "+2 Attack this turn.");
        var g = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_363");
        Check(p.Hero.AttackDamage == 2 && p.Hero.Armor == 2,
            "ETC_363 gives the hero +2 Attack this turn and 2 Armor, got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && p.Hero.Armor == 2,
            "ETC_363 Attack expires at end of turn while the Armor stays, got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);
    }

    private static void ChorusRiff()
    {
        CheckIdentity("ETC_364", 3, 0, 0, CardType.SPELL);
        CheckEnchant("ETC_364e", "+3/+3.");
        // Plain non-Finale Chorus Riff: draws a minion and gives it +3/+3; no previous Riff exists anyway.
        var plain = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var a = plain.Player1;
        PlayWithRemaining(plain, a, "ETC_364", 5);
        var drawn = a.HandZone.OfType<Minion>().SingleOrDefault();
        Check(drawn != null, "ETC_364 draws a minion");
        Core2026Proof.PlayEntity(plain, a, drawn);
        var yeti = a.BoardZone.Single(m => m.Id == drawn.Id);
        Check(yeti.AttackDamage == 7 && yeti.Health == 8,
            "ETC_364 gives the drawn minion +3/+3, got " + yeti.AttackDamage + "/" + yeti.Health);

        // Verse then Chorus without Finale: Chorus does not replay Verse.
        var noFinale = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var b = noFinale.Player1;
        PlayWithRemaining(noFinale, b, "ETC_363", 5);
        PlayWithRemaining(noFinale, b, "ETC_364", 5);
        Check(b.Hero.AttackDamage == 2 && b.Hero.Armor == 2,
            "Chorus Riff without Finale does not replay the previous Verse Riff, got atk " + b.Hero.AttackDamage + " armor " + b.Hero.Armor);
    }

    private static void BridgeRiff()
    {
        CheckIdentity("ETC_365", 5, 0, 0, CardType.SPELL);
        CheckToken("ETC_365t", 3, 3, 4);
        CheckToken("ETC_365t2", 3, 4, 3);
        Check(Cards.FromId("ETC_365t").Taunt && Cards.FromId("ETC_365t2").Rush, "ETC_365 tokens print Taunt and Rush");
        var g = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var p = g.Player1;
        PlayWithRemaining(g, p, "ETC_363", 5); // Verse Riff, no Finale: +2 Attack, +2 Armor
        PlayWithRemaining(g, p, "ETC_364", 0); // Chorus Riff Finale: draws +3/+3 minion, replays Verse
        Check(p.Hero.AttackDamage == 4 && p.Hero.Armor == 4,
            "Chorus Riff Finale replays the previous Verse Riff (+2 Attack, +2 Armor), got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);
        var drawn1 = p.HandZone.OfType<Minion>().SingleOrDefault();
        Check(drawn1 != null, "Chorus Riff draws a minion");
        Core2026Proof.PlayEntity(g, p, drawn1);
        var yeti1 = p.BoardZone.Single(m => m.Id == drawn1.Id);
        Check(yeti1.AttackDamage == 7 && yeti1.Health == 8,
            "Chorus Riff gives the drawn minion +3/+3, got " + yeti1.AttackDamage + "/" + yeti1.Health);

        PlayWithRemaining(g, p, "ETC_365", 0); // Bridge Riff Finale: two Rockers, replays the last Riff (Chorus)
        var tough = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_365t");
        var hyped = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_365t2");
        Check(tough != null && tough.AttackDamage == 3 && tough.Health == 4 && tough.HasTaunt,
            "ETC_365 summons a 3/4 Rocker with Taunt");
        Check(hyped != null && hyped.AttackDamage == 4 && hyped.Health == 3 && hyped.IsRush,
            "ETC_365 summons a 4/3 Rocker with Rush");
        Check(p.Hero.AttackDamage == 4 && p.Hero.Armor == 4,
            "Bridge Riff Finale replays Chorus Riff (not Verse), so hero stats stay, got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);
        var drawn2 = p.HandZone.OfType<Minion>().SingleOrDefault();
        Check(drawn2 != null, "Bridge Riff Finale replays Chorus Riff: draws another minion");
        Core2026Proof.PlayEntity(g, p, drawn2);
        var yeti2 = p.BoardZone.Single(m => m.Id == drawn2.Id);
        Check(yeti2.AttackDamage == 7 && yeti2.Health == 8,
            "the minion drawn by the replayed Chorus Riff gets +3/+3, got " + yeti2.AttackDamage + "/" + yeti2.Health);

        // First Riff with Finale and no previous Riff: just Verse.
        var firstFinale = NewGame(CardClass.WARRIOR, Deck("CS2_182"));
        var q = firstFinale.Player1;
        PlayWithRemaining(firstFinale, q, "ETC_363", 0);
        Check(q.Hero.AttackDamage == 2 && q.Hero.Armor == 2,
            "Verse Riff with Finale and no previous Riff resolves once (+2 Attack, +2 Armor), got atk " + q.Hero.AttackDamage + " armor " + q.Hero.Armor);
    }

    private static void HarmonicMood()
    {
        CheckIdentity("ETC_379", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_379").Class == CardClass.DRUID, "ETC_379 is a Druid spell");
        Check(Cards.FromId("ETC_379t").Implemented && !Cards.FromId("ETC_379t").Collectible, "ETC_379t Dissonant Mood registered as a non-collectible token");
        CheckEnchant("ETC_379e", "+2 Attack this turn.");
        CheckEnchant("ETC_379e2", "+4 Attack this turn.");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_379");
        Check(p.Hero.AttackDamage == 2 && p.Hero.Armor == 4,
            "ETC_379 gives the hero +2 Attack this turn and 4 Armor, got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0 && p.Hero.Armor == 4,
            "ETC_379 Attack expires at end of turn while the Armor stays, got atk " + p.Hero.AttackDamage + " armor " + p.Hero.Armor);

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        ToHand(q, "ETC_379");
        Core2026Proof.End(h); // end of own turn 1: swaps to Dissonant Mood; opponent's turn begins
        var afterOne = q.HandZone.Single(c => c.Card.Id == "ETC_379" || c.Card.Id == "ETC_379t");
        Check(afterOne.Card.Id == "ETC_379t", "ETC_379 swaps to Dissonant Mood at the end of your turn, got " + afterOne.Card.Id);
        Core2026Proof.End(h); // end of opponent's turn 1: no swap; own turn 2 begins
        var afterTwo = q.HandZone.Single(c => c.Card.Id == "ETC_379" || c.Card.Id == "ETC_379t");
        Check(afterTwo.Card.Id == "ETC_379t", "ETC_379 does not swap at the end of the opponent's turn, got " + afterTwo.Card.Id);
        Core2026Proof.PlayEntity(h, q, afterTwo); // play Dissonant Mood
        Check(q.Hero.AttackDamage == 4 && q.Hero.Armor == 2,
            "Dissonant Mood gives the hero +4 Attack this turn and 2 Armor, got atk " + q.Hero.AttackDamage + " armor " + q.Hero.Armor);

        var b = NewGame(CardClass.DRUID);
        var r = b.Player1;
        ToHand(r, "ETC_379");
        Core2026Proof.End(b); // own turn 1 end -> Dissonant Mood
        Core2026Proof.End(b); // opponent's turn end -> own turn 2
        var mid = r.HandZone.Single(c => c.Card.Id == "ETC_379" || c.Card.Id == "ETC_379t");
        Check(mid.Card.Id == "ETC_379t", "fixture: Dissonant Mood in hand at the start of turn 2");
        Core2026Proof.End(b); // own turn 2 end -> swaps back
        var back = r.HandZone.Single(c => c.Card.Id == "ETC_379" || c.Card.Id == "ETC_379t");
        Check(back.Card.Id == "ETC_379", "Dissonant Mood swaps back to Harmonic Mood at the end of the next own turn, got " + back.Card.Id);
    }

    // ---------------------------------------------------------------- ROUND 6 WAVE 1

    private static void BaritoneImp()
    {
        CheckIdentity("ETC_068", 2, 2, 2);
        CheckEnchant("ETC_068e", "Increased stats.");
        Check(Cards.FromId("ETC_068").IsRace(Race.DEMON), "ETC_068 is a Demon");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_068");
        var imp = p.BoardZone.Single(m => m.Card.Id == "ETC_068");
        Check(p.Hero.Damage == 1 && p.Hero.Fatigue == 1, "ETC_068 takes 1 Fatigue damage (first fatigue), hero Damage=" + p.Hero.Damage);
        Check(imp.AttackDamage == 3 && imp.Health == 3, "ETC_068 gains +1/+1 for the 1 fatigue damage, got " + imp.AttackDamage + "/" + imp.Health);
        Core2026Proof.Play(g, p, "ETC_068");
        var imp2 = p.BoardZone.Single(m => m.Card.Id == "ETC_068" && m != imp);
        Check(p.Hero.Damage == 3 && p.Hero.Fatigue == 2, "second ETC_068 takes 2 Fatigue damage (total hero Damage 3), got " + p.Hero.Damage);
        Check(imp2.AttackDamage == 4 && imp2.Health == 4, "second ETC_068 gains +2/+2 for the 2 fatigue damage, got " + imp2.AttackDamage + "/" + imp2.Health);
        Check(imp.AttackDamage == 3 && imp.Health == 3, "the first Baritone Imp keeps its own +1/+1");
    }

    private static void Crescendo()
    {
        CheckIdentity("ETC_069", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_069")[GameTag.SPELL_SCHOOL] == 7, "ETC_069 is a Fel spell");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var enemyMinion = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "ETC_069");
        Check(p.Hero.Damage == 1 && p.Hero.Fatigue == 1, "ETC_069 takes 1 Fatigue damage, hero Damage=" + p.Hero.Damage);
        Check(p.Opponent.Hero.Damage == 1 && enemyMinion.Damage == 1 && enemyMinion.Zone == p.Opponent.BoardZone,
            "ETC_069 deals 1 to all enemies: hero " + p.Opponent.Hero.Damage + ", minion damage " + enemyMinion.Damage);
        Core2026Proof.Play(g, p, "ETC_069");
        Check(p.Hero.Damage == 3 && p.Hero.Fatigue == 2, "second ETC_069 takes 2 Fatigue damage (hero Damage 3), got " + p.Hero.Damage);
        Check(p.Opponent.Hero.Damage == 3 && enemyMinion.Damage == 3,
            "second ETC_069 deals 2 to all enemies (hero 3, minion 3), got hero " + p.Opponent.Hero.Damage + " minion " + enemyMinion.Damage);
    }

    private static void CrazedConductor()
    {
        CheckIdentity("ETC_070", 4, 3, 4);
        CheckToken("ETC_070t", 3, 3, 3);
        Check(Cards.FromId("ETC_070t").IsRace(Race.DEMON), "ETC_070t Orchestral Imp is a Demon");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_070");
        Check(p.Hero.Damage == 1 && p.Hero.Fatigue == 1, "ETC_070 takes 1 Fatigue damage, hero Damage=" + p.Hero.Damage);
        Check(p.BoardZone.Count(m => m.Card.Id == "ETC_070t") == 1, "ETC_070 summons one Imp for the 1 fatigue damage");
        Core2026Proof.Play(g, p, "ETC_070");
        var imps = p.BoardZone.Where(m => m.Card.Id == "ETC_070t").ToArray();
        Check(p.Hero.Damage == 3, "second ETC_070 takes 2 Fatigue damage (hero Damage 3), got " + p.Hero.Damage);
        Check(imps.Length == 3 && imps.All(m => m.AttackDamage == 3 && m.Health == 3),
            "second ETC_070 summons two more 3/3 Imps (three total), got " + imps.Length);
    }

    private static void RinOrchestratorOfDoom()
    {
        CheckIdentity("ETC_071", 5, 3, 6);
        Check(Cards.FromId("ETC_071").Taunt && Cards.FromId("ETC_071")[GameTag.DEATHRATTLE] == 1,
            "ETC_071 prints Taunt and Deathrattle");
        var g = NewGame(CardClass.WARLOCK, Deck("CS2_182"), Deck("CS2_182"));
        var p = g.Player1;
        var q = p.Opponent;
        int pDeck = p.DeckZone.Count;
        int qDeck = q.DeckZone.Count;
        Check(p.HandZone.Count == 0 && q.HandZone.Count == 0, "fixture: both hands empty");
        var rin = Core2026Proof.Summon(p, "ETC_071");
        Core2026Proof.Kill(g, rin);
        Check(p.DeckZone.Count == pDeck - 4 && q.DeckZone.Count == qDeck - 4,
            "ETC_071 removes four cards from each deck (2 drawn + 2 destroyed): p " + p.DeckZone.Count + " (was " + pDeck + "), q " + q.DeckZone.Count + " (was " + qDeck + ")");
        Check(p.HandZone.Count == 0 && q.HandZone.Count == 0,
            "ETC_071 each player drew 2 and discarded 2, so both hands end empty: p=" + p.HandZone.Count + " q=" + q.HandZone.Count);
        Check(p.GraveyardZone.Count == 5 && q.GraveyardZone.Count == 4,
            "ETC_071 graveyards hold Rin + 2 discarded + 2 destroyed (p=5) and 2 discarded + 2 destroyed (q=4), got " + p.GraveyardZone.Count + "/" + q.GraveyardZone.Count);
    }

    private static void DirgeOfDespair()
    {
        CheckIdentity("ETC_082", 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_082")[GameTag.SPELL_SCHOOL] == 6, "ETC_082 is a Shadow spell");
        var g = NewGame(CardClass.WARLOCK, Deck("CS2_065", "CS2_182")); // Voidwalker Demon + Yeti
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "ETC_082", enemy);
        Check(enemy.Damage == 3 && enemy.Zone == p.Opponent.BoardZone, "ETC_082 deals 3 but the 4/5 survives");
        Check(p.BoardZone.Count == 0, "ETC_082 summons no Demon when the target survives");

        var doomed = Core2026Proof.Summon(p.Opponent, "CS2_182");
        doomed.Damage = 2; // 3 Health
        int deckBefore = p.DeckZone.Count;
        int demonsBefore = p.DeckZone.Count(c => c.Card.Id == "CS2_065");
        Core2026Proof.Play(g, p, "ETC_082", doomed);
        Check(doomed.Zone == p.Opponent.GraveyardZone, "ETC_082 kills the 3-Health target");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "CS2_065" && p.BoardZone[0].AttackDamage == 1 && p.BoardZone[0].Health == 3,
            "ETC_082 summons a Demon (Voidwalker 1/3) from the deck, got " + (p.BoardZone.Count == 0 ? "none" : p.BoardZone[0].Card.Id));
        Check(p.DeckZone.Count == deckBefore - 1 && p.DeckZone.Count(c => c.Card.Id == "CS2_065") == demonsBefore - 1,
            "ETC_082 pulls the summoned Demon out of the deck");

        var h = NewGame(CardClass.WARLOCK, Deck("CS2_065", "CS2_182"));
        var q = h.Player1;
        int deckH = q.DeckZone.Count;
        Core2026Proof.Play(h, q, "ETC_082", q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 3 && q.BoardZone.Count == 0 && q.DeckZone.Count == deckH,
            "ETC_082 can damage the enemy hero for 3 and summons no Demon because the hero did not die");
    }

    private static void DemonicDynamics()
    {
        CheckIdentity("ETC_083", 2, 0, 0, CardType.SPELL);
        CheckEnchant("ETC_083e", "+1/+2.");
        var plain = NewGame(CardClass.WARLOCK);
        var a = plain.Player1;
        PlayWithRemaining(plain, a, "ETC_083", 5);
        Check(a.Choice != null && a.Choice.Choices.Count == 3, "ETC_083 offers the first three-card Demon Discover");
        var offers1 = a.Choice.Choices.Select(id => plain.IdEntityDic[id].Card).ToArray();
        Check(offers1.All(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON)),
            "ETC_083 offers are Demons: " + string.Join(",", offers1.Select(c => c.Id)));
        Check(plain.Process(ChooseTask.Pick(a, a.Choice.Choices[0])), "ETC_083 first pick accepted");
        Check(a.Choice != null && a.Choice.Choices.Count == 3, "ETC_083 offers a second Discover choice");
        var offers2 = a.Choice.Choices.Select(id => plain.IdEntityDic[id].Card).ToArray();
        Check(offers2.All(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON)),
            "second ETC_083 offers are Demons: " + string.Join(",", offers2.Select(c => c.Id)));
        Check(plain.Process(ChooseTask.Pick(a, a.Choice.Choices[0])), "ETC_083 second pick accepted");
        Check(a.Choice == null && a.HandZone.Count == 2, "ETC_083 delivers both Demons to hand, hand=" + a.HandZone.Count);
        Check(a.HandZone.All(h => h.Card.IsRace(Race.DEMON)), "ETC_083 delivered cards are Demons");
        Check(a.HandZone.OfType<Minion>().All(h => h.AttackDamage == h.Card.ATK && h.Health == h.Card.Health),
            "ETC_083 without Finale gives no buff: " + string.Join(",", a.HandZone.OfType<Minion>().Select(h => h.Card.Id + ":" + h.AttackDamage + "/" + h.Health)));

        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        PlayWithRemaining(g, p, "ETC_083", 0);
        Check(p.Choice != null, "ETC_083 Finale offers the first Demon Discover");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_083 Finale first pick");
        Check(p.Choice != null, "ETC_083 Finale offers the second Demon Discover");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_083 Finale second pick");
        Check(p.Choice == null && p.HandZone.Count == 2, "ETC_083 Finale delivers both Demons, hand=" + p.HandZone.Count);
        Check(p.HandZone.OfType<Minion>().All(h => h.AttackDamage == h.Card.ATK + 1 && h.Health == h.Card.Health + 2),
            "ETC_083 Finale gives both Demons +1/+2: " + string.Join(",", p.HandZone.OfType<Minion>().Select(h => h.Card.Id + ":" + h.AttackDamage + "/" + h.Health)));
    }

    private static void GhostWriter()
    {
        CheckIdentity("ETC_088", 5, 4, 4);
        var plain = NewGame(CardClass.WARRIOR);
        var a = plain.Player1;
        PlayWithRemaining(plain, a, "ETC_088", 5);
        Check(a.Choice != null && a.Choice.Choices.Count == 3, "ETC_088 non-Finale offers one spell Discover");
        var offers = a.Choice.Choices.Select(id => plain.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL), "ETC_088 offers spells: " + string.Join(",", offers.Select(c => c.Id)));
        Check(plain.Process(ChooseTask.Pick(a, a.Choice.Choices[0])), "ETC_088 first pick accepted");
        Check(a.Choice == null && a.HandZone.Count == 1 && a.HandZone[0].Card.Type == CardType.SPELL,
            "ETC_088 non-Finale adds one spell and stops, hand=" + a.HandZone.Count + " choice=" + (a.Choice == null ? "none" : "pending"));

        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        PlayWithRemaining(g, p, "ETC_088", 0);
        Check(p.Choice != null, "ETC_088 Finale offers the first spell Discover");
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_088 Finale first pick");
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "ETC_088 Finale offers a second spell Discover, choice=" + (p.Choice == null ? "none" : p.Choice.Choices.Count.ToString()));
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_088 Finale second pick");
        Check(p.Choice == null && p.HandZone.Count == 2 && p.HandZone.All(h => h.Card.Type == CardType.SPELL),
            "ETC_088 Finale adds two discovered spells, hand=" + p.HandZone.Count);
    }

    private static void StaticWaveform()
    {
        CheckIdentity("ETC_089", 3, 5, 6);
        CheckEnchant("ETC_089e", "-1 Attack.");
        CheckEnchant("ETC_089e2", "-1 Health.");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var wave = Core2026Proof.Summon(p, "ETC_089");
        Check(wave.AttackDamage == 5 && wave.Health == 6, "fixture: 5/6 Static Waveform");
        Core2026Proof.End(g); // own turn ends -> opponent's turn starts: start-of-turn trigger
        int atk1 = wave.AttackDamage, hp1 = wave.Health;
        Check(atk1 + hp1 == 10 && atk1 <= 5 && atk1 >= 4 && hp1 <= 6 && hp1 >= 5 && (atk1 == 4) != (hp1 == 5),
            "ETC_089 loses exactly 1 Attack or Health at the start of the opponent's turn, got " + atk1 + "/" + hp1);
        Core2026Proof.End(g); // opponent turn ends -> own turn starts: triggers again
        int atk2 = wave.AttackDamage, hp2 = wave.Health;
        Check(atk2 + hp2 == 9 && atk2 <= atk1 && hp2 <= hp1 && (atk1 - atk2) + (hp1 - hp2) == 1,
            "ETC_089 loses another 1 Attack or Health at the start of its controller's turn, got " + atk2 + "/" + hp2);
    }

    private static void StarlightGroove()
    {
        CheckIdentity("ETC_330", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_330")[GameTag.SPELL_SCHOOL] == 5 && Cards.FromId("ETC_330").Class == CardClass.PALADIN,
            "ETC_330 is a Paladin Holy spell");
        Check(Cards.FromId("ETC_330e1").Implemented, "ETC_330e1 Feeling the Groove registered");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_330");
        Check(p.Hero.HasDivineShield, "ETC_330 gives the hero Divine Shield");
        new SetGameTagTask(GameTag.DIVINE_SHIELD, 0, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
        Check(!p.Hero.HasDivineShield, "fixture: hero's Divine Shield removed");
        Core2026Proof.Play(g, p, "ETC_318"); // Boogie Down: Holy spell
        Check(p.Hero.HasDivineShield, "ETC_330 refreshes the hero's Divine Shield after a Holy spell (ETC_318 Boogie Down)");
        new SetGameTagTask(GameTag.DIVINE_SHIELD, 0, EntityType.HERO).Process(g, p, p.Hero, null, new TaskStack());
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: Arcane spell
        Check(!p.Hero.HasDivineShield, "ETC_330 does not refresh after a non-Holy spell (Arcane Intellect)");
        Core2026Proof.Play(g, p, "ETC_318"); // Holy spell again
        Check(p.Hero.HasDivineShield, "ETC_330 refreshes again on the next Holy spell");
    }

    private static void HalveriaDarkraven()
    {
        CheckIdentity("ETC_399", 4, 4, 3);
        Check(Cards.FromId("ETC_399").Rush, "ETC_399 prints Rush");
        CheckEnchant("ETC_399e", "+1 Attack.");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_399");
        var hal = p.BoardZone.Single(m => m.Card.Id == "ETC_399");
        Core2026Proof.Play(g, p, "ETC_325"); // Audio Medic 2/3 Rush
        var medic = p.BoardZone.Single(m => m.Card.Id == "ETC_325");
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_065"); // Voidwalker 1/3: medic survives the retaliation
        Core2026Proof.Attack(g, medic, enemy);
        Check(medic.Zone == p.BoardZone && enemy.Damage == 2, "fixture: Rush Audio Medic attacked the 1/3 Voidwalker and survived");
        Check(hal.AttackDamage == 5 && medic.AttackDamage == 3 && yeti.AttackDamage == 5,
            "ETC_399 gives all friendly minions +1 Attack after a friendly Rush minion attacks, got " + hal.AttackDamage + "/" + medic.AttackDamage + "/" + yeti.AttackDamage);

        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_399");
        var hal2 = q.BoardZone.Single(m => m.Card.Id == "ETC_399");
        var yeti2 = Core2026Proof.Summon(q, "CS2_182");
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Attack(h, yeti2, enemy2); // non-Rush minion attacks
        Check(hal2.AttackDamage == 4 && yeti2.AttackDamage == 4,
            "ETC_399 does not trigger when a non-Rush minion attacks, got " + hal2.AttackDamage + "/" + yeti2.AttackDamage);
    }

    private static void HarmonicMetal()
    {
        CheckIdentity("ETC_427", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_427").Class == CardClass.DEATHKNIGHT, "ETC_427 is a Death Knight spell");
        Check(Cards.FromId("ETC_427t").Implemented && !Cards.FromId("ETC_427t").Collectible, "ETC_427t Dissonant Metal registered as a token");
        CheckEnchant("ETC_427e", "+2/+2.");
        CheckEnchant("ETC_427e2", "+4/+4.");
        var g = NewGame(CardClass.DEATHKNIGHT);
        var p = g.Player1;
        for (int i = 0; i < 5; i++) ToHand(p, "CS2_182");
        var spellInHand = ToHand(p, "CS2_029");
        Core2026Proof.Play(g, p, "ETC_427");
        Check(p.HandZone.Count == 6, "fixture: hand holds 5 minions and a spell, count=" + p.HandZone.Count);
        var buffed = p.HandZone.OfType<Minion>().Where(m => m.AttackDamage == 6 && m.Health == 7).ToArray();
        var plain = p.HandZone.OfType<Minion>().Where(m => m.AttackDamage == 4 && m.Health == 5).ToArray();
        Check(buffed.Length == 4 && plain.Length == 1,
            "ETC_427 gives exactly 4 random hand minions +2/+2 (one left plain), buffed=" + buffed.Length + " plain=" + plain.Length);
        Check(spellInHand.Cost == 4 && spellInHand.Zone == p.HandZone, "ETC_427 leaves spells in hand untouched");

        var h = NewGame(CardClass.DEATHKNIGHT, Deck("CS2_029")); // spell-only deck so the turn-2 draw adds no minion
        var q = h.Player1;
        ToHand(q, "ETC_427");
        for (int i = 0; i < 3; i++) ToHand(q, "CS2_182");
        Core2026Proof.End(h); // own turn 1 end -> Dissonant Metal
        Core2026Proof.End(h); // opponent's turn end -> own turn 2
        var current = q.HandZone.Single(c => c.Card.Id == "ETC_427" || c.Card.Id == "ETC_427t");
        Check(current.Card.Id == "ETC_427t", "ETC_427 Harmonic Metal swaps to Dissonant Metal at the end of your turn, got " + current.Card.Id);
        Core2026Proof.PlayEntity(h, q, current);
        var minions = q.HandZone.OfType<Minion>().ToArray();
        Check(minions.Count(m => m.AttackDamage == 8 && m.Health == 9) == 2 && minions.Count(m => m.AttackDamage == 4 && m.Health == 5) == 1,
            "ETC_427t Dissonant Metal gives exactly 2 of the 3 hand minions +4/+4, got " +
            string.Join(",", minions.Select(m => m.AttackDamage + "/" + m.Health)));
    }

    private static void HarmonicDisco()
    {
        CheckIdentity("ETC_506", 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_506").Class == CardClass.PALADIN && Cards.FromId("ETC_506")[GameTag.SPELL_SCHOOL] == 5,
            "ETC_506 is a Paladin Holy spell");
        Check(Cards.FromId("ETC_506t").Implemented && !Cards.FromId("ETC_506t").Collectible, "ETC_506t Dissonant Disco registered as a token");
        CheckEnchant("ETC_506e", "+1/+1.");
        CheckEnchant("ETC_506te", "+5/+5.");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_506");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "ETC_506 offers a three-card Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Cost == 5), "ETC_506 offers are 5-Cost minions: " + string.Join(",", offers.Select(c => c.Id + ":" + c.Cost)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_506 pick accepted");
        var summoned = p.BoardZone.SingleOrDefault(m => m.Card.Id == picked.Id);
        Check(summoned != null && summoned.AttackDamage == picked.ATK + 1 && summoned.Health == picked.Health + 1,
            "ETC_506 summons the picked 5-Cost minion with +1/+1, got " +
            (summoned == null ? "none" : summoned.Card.Id + " " + summoned.AttackDamage + "/" + summoned.Health + " base " + picked.ATK + "/" + picked.Health));
        Check(p.HandZone.Count == 0, "ETC_506 puts no discovered card into hand");

        var h = NewGame(CardClass.PALADIN, Deck("CS2_029")); // spell-only deck so the turn-2 draw adds no minion
        var q = h.Player1;
        ToHand(q, "ETC_506");
        Core2026Proof.End(h); // own turn 1 end -> Dissonant Disco
        Core2026Proof.End(h); // opponent's turn end -> own turn 2
        var current = q.HandZone.Single(c => c.Card.Id == "ETC_506" || c.Card.Id == "ETC_506t");
        Check(current.Card.Id == "ETC_506t", "ETC_506 Harmonic Disco swaps to Dissonant Disco at the end of your turn, got " + current.Card.Id);
        Core2026Proof.PlayEntity(h, q, current);
        Check(q.Choice != null && q.Choice.Choices.Count == 3, "ETC_506t offers a three-card Discover");
        var offers2 = q.Choice.Choices.Select(id => h.IdEntityDic[id].Card).ToArray();
        Check(offers2.All(c => c.Type == CardType.MINION && c.Cost == 1), "ETC_506t offers are 1-Cost minions: " + string.Join(",", offers2.Select(c => c.Id + ":" + c.Cost)));
        var picked2 = offers2[0];
        Check(h.Process(ChooseTask.Pick(q, q.Choice.Choices[0])), "ETC_506t pick accepted");
        var summoned2 = q.BoardZone.SingleOrDefault(m => m.Card.Id == picked2.Id);
        Check(summoned2 != null && summoned2.AttackDamage == picked2.ATK + 5 && summoned2.Health == picked2.Health + 5,
            "ETC_506t summons the picked 1-Cost minion with +5/+5, got " +
            (summoned2 == null ? "none" : summoned2.Card.Id + " " + summoned2.AttackDamage + "/" + summoned2.Health + " base " + picked2.ATK + "/" + picked2.Health));
    }

    private static void Holotechnician()
    {
        CheckIdentity("ETC_534", 3, 3, 4);
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_534");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(g, p, "CS2_025"); // Arcane Explosion: 1 damage to all enemy minions
        Check(enemy.Damage == 1 && enemy.Zone == p.Opponent.GraveyardZone,
            "ETC_534 destroys a minion that took exactly 1 damage (Arcane Explosion), damage " + enemy.Damage + " zone " + enemy.Zone);
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_534"), "ETC_534 itself stays when only enemy minions took damage");

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_534");
        var enemy2 = Core2026Proof.Summon(q.Opponent, "CS2_182");
        Core2026Proof.Play(h, q, "ETC_394", enemy2); // Deal 2 damage to a minion
        Check(enemy2.Damage == 2 && enemy2.Zone == q.Opponent.BoardZone,
            "ETC_534 does not destroy a minion that took 2 damage, got Damage=" + enemy2.Damage + " zone " + enemy2.Zone);

        var z = NewGame(CardClass.MAGE);
        var r = z.Player1;
        Core2026Proof.Play(z, r, "ETC_534");
        var shielded = Core2026Proof.Summon(r.Opponent, "CORE_GVG_085"); // 1/2 Divine Shield
        Core2026Proof.Play(z, r, "CS2_025");
        Check(shielded.Zone == r.Opponent.BoardZone && !shielded.HasDivineShield && shielded.Damage == 0,
            "ETC_534 does not destroy a minion whose Divine Shield absorbed the 1 damage (0 damage taken)");
    }

    private static void Banjosaur()
    {
        CheckIdentity("ETC_840", 10, 5, 6);
        CheckEnchant("ETC_840e", "Increased stats.");
        Check(Cards.FromId("ETC_840").Rush && Cards.FromId("ETC_840").IsRace(Race.BEAST), "ETC_840 prints Rush and is a Beast");
        var g = NewGame(CardClass.HUNTER, Deck("CS2_171", "CS2_182")); // Stonetusk Boar (Beast 1/1) + Yeti
        var p = g.Player1;
        var banjo = Core2026Proof.Summon(p, "ETC_840");
        var victim = Core2026Proof.Summon(p.Opponent, "CS2_065"); // Voidwalker 1/3: a Rush minion may attack it this turn
        Core2026Proof.Attack(g, banjo, victim);
        Check(victim.Zone == p.Opponent.GraveyardZone, "fixture: Banjosaur (Rush) attacked and killed the 1/3 Voidwalker");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_171",
            "ETC_840 draws a Beast when it attacks, got " + string.Join(",", p.HandZone.Select(h => h.Card.Id)));
        Check(banjo.AttackDamage == 6 && banjo.Health == 6,
            "ETC_840 gains the drawn Beast's stats (Boar 1/1) after taking 1 combat damage (5/6 -> 5/5 -> 6/6), got " + banjo.AttackDamage + "/" + banjo.Health);

        var h = NewGame(CardClass.HUNTER); // default deck: Yetis only (no Beasts)
        var q = h.Player1;
        var banjo2 = Core2026Proof.Summon(q, "ETC_840");
        var victim2 = Core2026Proof.Summon(q.Opponent, "CS2_065");
        Core2026Proof.Attack(h, banjo2, victim2);
        Check(q.HandZone.Count == 0 && banjo2.AttackDamage == 5 && banjo2.Health == 5,
            "ETC_840 draws and gains nothing when the deck has no Beast (5/6 -> 5/5 after combat), got " + banjo2.AttackDamage + "/" + banjo2.Health + " hand=" + q.HandZone.Count);
    }

    private static void DeathMetalKnight()
    {
        CheckIdentity("ETC_523", 3, 3, 4);
        Check(Cards.FromId("ETC_523").Taunt, "ETC_523 prints Taunt");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_523");
        Check(p.UsedMana == 3 && p.Hero.Damage == 0 && p.BoardZone.Any(m => m.Card.Id == "ETC_523"),
            "ETC_523 costs (3) Mana when the hero was not healed this turn, UsedMana=" + p.UsedMana + " heroDamage=" + p.Hero.Damage);

        var h = NewGame(CardClass.PRIEST);
        var q = h.Player1;
        q.Hero.Damage = 10;
        Core2026Proof.Play(h, q, "ETC_369", q.Hero); // Chill Vibes: Restore 8 Health to the hero => healed this turn
        Check(q.Hero.Health == 28, "fixture: hero was healed to 28 Health, got " + q.Hero.Health);
        var knight = Core2026Proof.Add(q, "ETC_523");
        PlayWithoutManaCheck(h, q, knight);
        Check(q.UsedMana == 0, "ETC_523 costs Health instead of Mana after the hero was healed this turn, UsedMana=" + q.UsedMana);
        Check(q.Hero.Health == 25, "ETC_523 paid its (3) Cost as Health (28 -> 25), got " + q.Hero.Health);
        Check(knight.Zone == q.BoardZone, "ETC_523 entered play after paying Health");
    }

    private static void JukeboxTotem()
    {
        CheckIdentity("JAM_010", 2, 0, 4);
        Check(Cards.FromId("JAM_010").IsRace(Race.TOTEM) && Cards.FromId("JAM_010")[GameTag.MULTIPLE_CLASSES] != 0,
            "JAM_010 is a dual-class Totem");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Summon(p, "JAM_010");
        Core2026Proof.End(g); // own turn end: summon a 1/1 Silver Hand Recruit
        var recruits = p.BoardZone.Where(m => m.Card.Id == "CS2_101t").ToArray();
        Check(recruits.Length == 1 && recruits[0].AttackDamage == 1 && recruits[0].Health == 1,
            "JAM_010 summons a 1/1 Silver Hand Recruit at the end of your turn, count=" + recruits.Length);
        Core2026Proof.End(g); // opponent's turn end: JAM_010 must not trigger
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t") == 1,
            "JAM_010 does not summon at the end of the opponent's turn, count=" + p.BoardZone.Count(m => m.Card.Id == "CS2_101t"));
    }

    private static void HornOfTheWindlord()
    {
        CheckIdentity("JAM_011", 6, 3, 0, CardType.WEAPON);
        CheckEnchant("JAM_011e", "3/3.");
        var card = Cards.FromId("JAM_011");
        Check(card.Type == CardType.WEAPON && card.ATK == 3 && card.Health == 4 && card[GameTag.WINDFURY] == 1
            && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_011 is a 3/4 Windfury dual-class weapon");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "JAM_011");
        Check(p.Hero.Weapon != null && p.Hero.AttackDamage == 3, "fixture: Horn of the Windlord equipped (hero Attack 3)");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // 4/5
        HeroAttack(g, p, enemy);
        Check(enemy.Zone == p.Opponent.BoardZone, "fixture: defender survives the 3 weapon damage");
        Check(enemy.AttackDamage == 3 && enemy.Health == 3 && enemy.Damage == 0,
            "JAM_011 sets the attacked minion's stats to a clean 3/3, got " + enemy.AttackDamage + "/" + enemy.Health + " damage " + enemy.Damage);
        Check(p.Hero.Health == 26, "fixture: hero took 4 combat damage from the Yeti (30 -> 26), got " + p.Hero.Health);

        var h = NewGame(CardClass.PALADIN);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "JAM_011");
        HeroAttack(h, q, q.Opponent.Hero);
        Check(q.Opponent.Hero.Damage == 3, "JAM_011 deals 3 when the hero attacks the enemy hero, got " + q.Opponent.Hero.Damage);
    }

    private static void BackstageBouncer()
    {
        CheckIdentity("JAM_014", 4, 4, 5);
        Check(Cards.FromId("JAM_014").Taunt && Cards.FromId("JAM_014")[GameTag.MULTIPLE_CLASSES] != 0,
            "JAM_014 is a dual-class Taunt minion");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182"); // Yeti 4/5
        Core2026Proof.Play(g, p, "JAM_014", ally);
        Check(ally.Zone == p.BoardZone && ally.Card.Id == "JAM_014" && ally.AttackDamage == 4 && ally.Health == 5 && ally.HasTaunt,
            "JAM_014 transforms a friendly minion into a copy of itself (4/5 Taunt), got " + ally.Card.Id + " " + ally.AttackDamage + "/" + ally.Health + " taunt=" + ally.HasTaunt);
        Check(p.BoardZone.Count(m => m.Card.Id == "JAM_014") == 2, "JAM_014 leaves the played Bouncer and the transformed copy on the board");
    }

    private static void AbyssalBassist()
    {
        CheckIdentity("JAM_016", 7, 4, 7);
        Check(Cards.FromId("JAM_016").Taunt && Cards.FromId("JAM_016").LifeSteal && Cards.FromId("JAM_016")[GameTag.MULTIPLE_CLASSES] != 0,
            "JAM_016 prints Taunt, Lifesteal and is dual-class");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var bass = ToHand(p, "JAM_016");
        Check(bass.Cost == 7, "JAM_016 starts at printed Cost 7, got " + bass.Cost);
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe: first weapon equipped this game
        g.AuraUpdate();
        Check(bass.Cost == 5, "JAM_016 costs (2) less after one weapon equipped this game, got " + bass.Cost);
        Core2026Proof.Play(g, p, "CS2_106"); // second weapon equipped this game
        g.AuraUpdate();
        Check(bass.Cost == 3, "JAM_016 costs (2) less for each of two weapons equipped this game, got " + bass.Cost);
        Core2026Proof.Play(g, p, "CS2_106"); // third weapon
        g.AuraUpdate();
        Check(bass.Cost == 1, "JAM_016 costs (2) less for each of three weapons equipped this game, got " + bass.Cost);
    }

    private static void RhythmdancerRisa()
    {
        CheckIdentity("JAM_019", 4, 3, 5);
        Check(Cards.FromId("JAM_019").Rush && Cards.FromId("JAM_019")[GameTag.MULTIPLE_CLASSES] != 0,
            "JAM_019 prints Rush and is dual-class");
        CheckEnchant("JAM_019e", "Costs (1).");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe 3/2
        Core2026Proof.Play(g, p, "JAM_019");
        Check(p.BoardZone.Any(m => m.Card.Id == "JAM_019"), "JAM_019 Rhythmdancer Risa enters play");
        HeroAttack(g, p, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "fixture: hero weapon dealt 3 damage");
        var inHand = p.HandZone.SingleOrDefault(h => h.Card.Id == "JAM_019");
        Check(inHand != null && inHand.Cost == 1, "JAM_019 returns to hand after your hero attacks and costs (1), cost=" + (inHand?.Cost ?? -1));
        Check(!p.BoardZone.Any(m => m.Card.Id == "JAM_019"), "JAM_019 left the board when returned to hand");
    }

    private static void BloodTreant()
    {
        CheckIdentity("JAM_028", 5, 2, 2);
        Check(Cards.FromId("JAM_028")[GameTag.MULTIPLE_CLASSES] != 0, "JAM_028 is dual-class");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var treant = Core2026Proof.Add(p, "JAM_028");
        PlayWithoutManaCheck(g, p, treant);
        Check(p.UsedMana == 0, "JAM_028 costs Health instead of Mana, UsedMana=" + p.UsedMana);
        Check(p.Hero.Health == 25, "JAM_028 pays its (5) Cost as Health (30 -> 25), got " + p.Hero.Health);
        Check(treant is Minion tree && tree.Zone == p.BoardZone && tree.AttackDamage == 2 && tree.Health == 2, "JAM_028 enters play as a 2/2 after paying Health");
    }

    private static void CoverArtist()
    {
        CheckIdentity("ETC_110", 4, 3, 3);
        CheckEnchant("ETC_110e", "3/3.");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // Yeti 4/5
        Core2026Proof.Play(g, p, "ETC_110", enemy);
        var artist = p.BoardZone.Single();
        Check(artist.Card.Id == "CS2_182" && artist.AttackDamage == 3 && artist.Health == 3 && artist.Damage == 0,
            "ETC_110 transforms into a clean 3/3 copy of the targeted Yeti, got " + artist.Card.Id + " " + artist.AttackDamage + "/" + artist.Health + " damage " + artist.Damage);
        Check(enemy.Zone == p.Opponent.BoardZone && enemy.AttackDamage == 4 && enemy.Health == 5,
            "ETC_110 leaves the copied target untouched");
    }

    // ---------------------------------------------------------------- ROUND 7 WAVE 1

    private static void HarmonicaSoloist()
    {
        CheckIdentity("ETC_028", 3, 4, 2);
        Check(Cards.FromId("ETC_028").Class == CardClass.HUNTER && Cards.FromId("ETC_028")[GameTag.BATTLECRY] == 1,
            "ETC_028 is a Hunter Battlecry minion");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_028");
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "ETC_028 offers three Secrets when controlling no other minion, count=" + (p.Choice == null ? 0 : p.Choice.Choices.Count));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c.IsSecret),
            "ETC_028 Discover offers are Secrets: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_028 Secret pick accepted");
        Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == picked.Id,
            "ETC_028 casts the discovered Secret into the SecretZone, zone=" + p.SecretZone.Count + " id=" +
            (p.SecretZone.Count > 0 ? p.SecretZone[0].Card.Id : "none"));
        Check(p.HandZone.Count == 0 && p.Choice == null, "ETC_028 puts no Secret in hand and closes the Discover");

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        Core2026Proof.Summon(q, "CS2_182");
        Core2026Proof.Play(h, q, "ETC_028");
        Check(q.Choice == null && q.SecretZone.Count == 0,
            "ETC_028 does not Discover or cast a Secret when controlling another minion");
    }

    private static void Mixtape()
    {
        CheckIdentity("ETC_074", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_074").Class == CardClass.ROGUE && Cards.FromId("ETC_074")[GameTag.SPELL_SCHOOL] == 2,
            "ETC_074 is a Rogue Fire spell");
        var n = NewGame(CardClass.ROGUE);
        var a = n.Player1;
        Core2026Proof.Play(n, a, "ETC_074");
        Check(a.Choice == null && a.HandZone.Count == 0, "ETC_074 does nothing when the opponent has played no cards");

        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.Play(g, q, "CS2_182"); // Yeti minion
        Core2026Proof.Play(g, q, "CS2_029", p.Hero); // Fireball to p's hero
        Check(q.BoardZone.Count == 1 && p.Hero.Damage == 6, "fixture: opponent played a Yeti and a Fireball, hero Damage=" + p.Hero.Damage);
        Core2026Proof.End(g); // back to p
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "ETC_074");
        Check(p.Choice != null && p.Choice.Choices.Count == 2,
            "ETC_074 offers the two distinct cards the opponent played, count=" + (p.Choice == null ? 0 : p.Choice.Choices.Count));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Id == "CS2_182" || c.Id == "CS2_029"),
            "ETC_074 offers only cards the opponent played: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_074 pick accepted");
        Check(p.HandZone.Count == handBefore + 1 && p.HandZone.Any(h => h.Card.Id == picked.Id && h.Zone == p.HandZone),
            "ETC_074 adds a copy of the picked card to hand, hand " + handBefore + " -> " + p.HandZone.Count);
    }

    private static void BounceAround()
    {
        CheckIdentity("ETC_079", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_079").Class == CardClass.ROGUE, "ETC_079 is a Rogue spell");
        CheckEnchant("ETC_079e", "Costs (1) this turn.");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        var medic = Core2026Proof.Summon(p, "ETC_325"); // Audio Medic 2/3
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        var held = ToHand(p, "CS2_029"); // Fireball already in hand (cost 4)
        Check(yeti.Zone == p.BoardZone && medic.Zone == p.BoardZone, "fixture: two friendly minions on board");
        Core2026Proof.Play(g, p, "ETC_079");
        Check(p.BoardZone.Count == 0, "ETC_079 returns all friendly minions to hand, board=" + p.BoardZone.Count);
        Check(enemy.Zone == p.Opponent.BoardZone, "ETC_079 leaves enemy minions alone");
        var hYeti = p.HandZone.SingleOrDefault(h => h.Card.Id == "CS2_182");
        var hMedic = p.HandZone.SingleOrDefault(h => h.Card.Id == "ETC_325");
        Check(hYeti != null && hMedic != null, "ETC_079 puts both friendly minions into hand");
        Check(hYeti.Cost == 1 && hMedic.Cost == 1, "ETC_079 makes the returned minions cost (1) this turn, got " + hYeti.Cost + "/" + hMedic.Cost);
        Check(held.Cost == 4 && held.Zone == p.HandZone, "ETC_079 does not discount cards that were already in hand, cost=" + held.Cost);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var play = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == hMedic.Id);
        Check(play != null, "ETC_079 returned Audio Medic is playable");
        Check(g.Process(play), "ETC_079 playing returned Audio Medic accepted");
        Check(p.UsedMana == 1, "ETC_079 returned minion actually costs (1) this turn: paid " + p.UsedMana + " Mana");
        Core2026Proof.End(g); // own turn ends
        Core2026Proof.End(g); // opponent's turn ends -> own turn 2
        Check(hYeti.Zone == p.HandZone && hYeti.Cost == 4, "ETC_079's (1) cost runs out at end of turn: returned Yeti costs " + hYeti.Cost + " on the next turn");
    }

    private static void CrowdSurfer()
    {
        CheckIdentity("ETC_104", 1, 1, 1);
        Check(Cards.FromId("ETC_104").IsRace(Race.MURLOC) && Cards.FromId("ETC_104")[GameTag.DEATHRATTLE] == 1,
            "ETC_104 is a Murloc with Deathrattle");
        Check(Cards.FromId("ETC_104e").Implemented, "ETC_104e Crowd Surfing registered");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var surfer = Core2026Proof.Summon(p, "ETC_104");
        var ally = Core2026Proof.Summon(p, "CS2_182"); // Yeti 4/5
        Core2026Proof.Kill(g, surfer);
        Check(surfer.Zone == p.GraveyardZone, "fixture: Crowd Surfer died");
        Check(ally.AttackDamage == 5 && ally.Health == 6, "ETC_104 gives the only other minion +1/+1 (Yeti 4/5 -> 5/6), got " + ally.AttackDamage + "/" + ally.Health);
        Check(ally.AppliedEnchantments != null && ally.AppliedEnchantments.Any(e => e.Card.Id == "ETC_104e"),
            "ETC_104 attaches the ETC_104e Deathrattle enchantment to the minion");
        var next = Core2026Proof.Summon(p, "CS2_065"); // Voidwalker 1/3
        Core2026Proof.Kill(g, ally);
        Check(ally.Zone == p.GraveyardZone, "fixture: the enchanted Yeti died");
        Check(next.AttackDamage == 2 && next.Health == 4, "ETC_104e's Deathrattle repeats: the next other minion gets +1/+1 (Voidwalker 1/3 -> 2/4), got " + next.AttackDamage + "/" + next.Health);
        Check(next.AppliedEnchantments != null && next.AppliedEnchantments.Any(e => e.Card.Id == "ETC_104e"),
            "the repeated gift attaches ETC_104e to the next minion too");
    }

    private static void VolumeUp()
    {
        CheckIdentity("ETC_205", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_205").Class == CardClass.MAGE && Cards.FromId("ETC_205")[GameTag.SPELL_SCHOOL] == 1
            && Cards.FromId("ETC_205")[(GameTag)2820] == 1, "ETC_205 is a Mage Arcane Finale spell");
        var g = NewGame(CardClass.MAGE, Deck("CS2_029", "CS2_023", "CS2_025"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_205");
        Check(p.HandZone.Count == 3 && p.HandZone.All(h => h.Card.Type == CardType.SPELL),
            "ETC_205 draws 3 spells without Finale, hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(h => h.Card.Id)) + "]");
        Check(p.Choice == null, "ETC_205 does not Discover without Finale");

        var h = NewGame(CardClass.MAGE, Deck("CS2_029", "CS2_023", "CS2_025"));
        var q = h.Player1;
        PlayWithRemaining(h, q, "ETC_205", 0);
        var drawn = q.HandZone.ToArray();
        Check(drawn.Length == 3 && drawn.All(c => c.Card.Type == CardType.SPELL),
            "ETC_205 Finale draws 3 spells, got " + drawn.Length + " [" + string.Join(",", drawn.Select(c => c.Card.Id)) + "]");
        Check(q.Choice != null && q.Choice.Choices.Count >= 1 && q.Choice.Choices.Count <= 3,
            "ETC_205 Finale opens a Discover of the drawn spells, count=" + (q.Choice == null ? 0 : q.Choice.Choices.Count));
        var offers = q.Choice.Choices.Select(id => h.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => drawn.Any(d => d.Card.Id == c.Id)),
            "ETC_205 offers only spells drawn by this cast: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        int drawnOfPicked = drawn.Count(d => d.Card.Id == picked.Id);
        Check(h.Process(ChooseTask.Pick(q, q.Choice.Choices[0])), "ETC_205 Finale pick accepted");
        Check(q.Choice == null && q.HandZone.Count == 4, "ETC_205 Finale leaves the 3 drawn spells and adds one copy, hand=" + q.HandZone.Count);
        Check(q.HandZone.Count(c => c.Card.Id == picked.Id) == drawnOfPicked + 1,
            "ETC_205 Finale adds a copy of the picked drawn spell " + picked.Id + ": " + drawnOfPicked + " -> " + q.HandZone.Count(c => c.Card.Id == picked.Id));
    }

    private static void IdolsAdoration()
    {
        CheckIdentity("ETC_312", 1, 0, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_312");
        Check(card.Class == CardClass.PRIEST && card.Type == CardType.WEAPON && card.Cost == 1 && card.ATK == 0 && card.Health == 2,
            "ETC_312 is a 1-mana 0/2 Priest weapon");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Check(p.Hero.HeroPower.Cost == 2, "fixture: Druid hero power costs 2, got " + p.Hero.HeroPower.Cost);
        Core2026Proof.Play(g, p, "ETC_312");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "ETC_312", "fixture: Idol's Adoration equipped");
        Check(p.Hero.HeroPower.Cost == 0, "ETC_312 makes the hero power cost (0), got " + p.Hero.HeroPower.Cost);
        p.BaseMana = 10;
        p.UsedMana = 0;
        UseHeroPower(g, p);
        Check(p.Hero.HeroPower.IsExhausted, "fixture: hero power used and exhausted");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Damage == 1 && p.Hero.Weapon.Durability == 1,
            "ETC_312 loses 1 Durability after the hero power is used (2 -> 1), Damage=" + (p.Hero.Weapon == null ? -1 : p.Hero.Weapon.Damage));
        Check(p.Hero.Armor == 1, "fixture: Druid Shapeshift granted 1 Armor, got " + p.Hero.Armor);
        ChooseOneProof.PlayOption(g, p, "JAM_026", 1); // Soothing Melody: refresh the hero power
        Check(!p.Hero.HeroPower.IsExhausted, "fixture: Popular Pixie refreshed the hero power");
        Check(p.Hero.HeroPower.Cost == 0 && p.Hero.Weapon != null, "ETC_312 keeps the hero power free while equipped");
        UseHeroPower(g, p);
        Check(p.Hero.Weapon == null, "ETC_312 breaks after the second hero power use (0 Durability)");
        Check(p.Hero.HeroPower.Cost == 2, "the hero power returns to cost (2) after Idol's Adoration breaks, got " + p.Hero.HeroPower.Cost);
    }

    private static void Spotlight()
    {
        CheckIdentity("ETC_320", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_320").Class == CardClass.PALADIN && Cards.FromId("ETC_320")[GameTag.SPELL_SCHOOL] == 5
            && Cards.FromId("ETC_320")[GameTag.TRADEABLE] == 1, "ETC_320 is a Paladin Holy Tradeable spell");
        CheckToken("ETC_320t", 5, 5, 5);
        Check(Cards.FromId("ETC_320t").IsRace(Race.ELEMENTAL), "ETC_320t Living Spotlight is a 5/5 Elemental");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var annoy = Core2026Proof.Summon(p, "CORE_GVG_085"); // 1/2 Divine Shield Taunt
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_320", annoy);
        Check(annoy.Zone == p.BoardZone && !annoy.HasDivineShield && annoy.AttackDamage == 1 && annoy.Health == 2,
            "ETC_320 converts the minion's Divine Shield without killing it (Annoy-o-Tron 1/2 shieldless)");
        var token = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_320t");
        Check(token != null && token.AttackDamage == 5 && token.Health == 5 && token.IsRace(Race.ELEMENTAL),
            "ETC_320 summons a 5/5 Elemental Living Spotlight, got " +
            (token == null ? "none" : token.Card.Id + " " + token.AttackDamage + "/" + token.Health));
        Check(yeti.Zone == p.BoardZone && yeti.AttackDamage == 4 && yeti.Health == 5, "ETC_320 leaves the other friendly minion untouched");

        var h = NewGame(CardClass.PALADIN);
        var q = h.Player1;
        var plain = Core2026Proof.Summon(q, "CS2_182");
        var inHand = Core2026Proof.Add(q, "ETC_320");
        q.BaseMana = 10;
        q.UsedMana = 0;
        Check(!q.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == inHand.Id),
            "ETC_320 is not playable without a friendly Divine Shield minion");
        var shielded = Core2026Proof.Summon(q, "CORE_GVG_085");
        var plays = q.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == inHand.Id).ToArray();
        Check(plays.Length == 1 && plays[0].Target?.Id == shielded.Id,
            "ETC_320 is playable only targeting the friendly minion that has Divine Shield, options=" + plays.Length +
            " target=" + (plays.Length > 0 ? plays[0].Target?.Card.Id : "none"));
    }

    private static void PartyAnimal()
    {
        CheckIdentity("ETC_350", 2, 2, 3);
        Check(Cards.FromId("ETC_350").IsRace(Race.BEAST) && Cards.FromId("ETC_350")[GameTag.BATTLECRY] == 1,
            "ETC_350 is a Beast with Battlecry");
        CheckEnchant("ETC_350e", "+1/+1.");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var boar1 = (Minion)ToHand(p, "CS2_171"); // Beast 1/1
        var boar2 = (Minion)ToHand(p, "CS2_171"); // Beast 1/1
        var demon = (Minion)ToHand(p, "CS2_065"); // Voidwalker Demon 1/3
        var mech = (Minion)ToHand(p, "CORE_GVG_085"); // Annoy-o-Tron Mech 1/2
        var plain = (Minion)ToHand(p, "CS2_182"); // Yeti typeless 4/5
        var spell = ToHand(p, "CS2_029");
        Core2026Proof.Play(g, p, "ETC_350");
        var beasts = new[] { boar1, boar2 };
        Check(beasts.Count(m => m.AttackDamage == 2 && m.Health == 2) == 1 && beasts.Count(m => m.AttackDamage == 1 && m.Health == 1) == 1,
            "ETC_350 gives +1/+1 to exactly one Beast in hand, got " + string.Join(",", beasts.Select(m => m.AttackDamage + "/" + m.Health)));
        Check(demon.AttackDamage == 2 && demon.Health == 4, "ETC_350 buffs the Demon in hand (Voidwalker 1/3 -> 2/4), got " + demon.AttackDamage + "/" + demon.Health);
        Check(mech.AttackDamage == 2 && mech.Health == 3, "ETC_350 buffs the Mech in hand (Annoy-o-Tron 1/2 -> 2/3), got " + mech.AttackDamage + "/" + mech.Health);
        Check(plain.AttackDamage == 4 && plain.Health == 5, "ETC_350 leaves the typeless Yeti in hand untouched, got " + plain.AttackDamage + "/" + plain.Health);
        Check(spell.Cost == 4 && spell.Zone == p.HandZone, "ETC_350 leaves spells in hand untouched");
    }

    private static void GoingDownSwinging()
    {
        CheckIdentity("ETC_413", 4, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_413").Class == CardClass.DEMONHUNTER, "ETC_413 is a Demon Hunter spell");
        CheckEnchant("ETC_413e", "+2 Attack this turn.");
        Check(Cards.FromId("ETC_413e2").Implemented, "ETC_413e2 Going Down (Immune this turn) registered");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var boar1 = Core2026Proof.Summon(p.Opponent, "CS2_171");
        var voidwalker = Core2026Proof.Summon(p.Opponent, "CS2_065"); // 1/3
        var boar2 = Core2026Proof.Summon(p.Opponent, "CS2_171");
        Core2026Proof.Play(g, p, "ETC_413");
        Check(boar1.Zone == p.Opponent.GraveyardZone && boar2.Zone == p.Opponent.GraveyardZone,
            "ETC_413's hero attacks kill both 1/1 Boars");
        Check(voidwalker.Zone == p.Opponent.BoardZone && voidwalker.Damage == 2,
            "ETC_413 attacks each enemy minion: the 1/3 Voidwalker took 2 and survived, Damage=" + voidwalker.Damage + " zone=" + voidwalker.Zone);
        Check(p.Hero.Health == 30 && p.Hero.Armor == 0, "ETC_413's Immune this turn prevented all retaliation damage, hero Health=" + p.Hero.Health);
        Check(p.Hero.IsImmune && p.Hero.AttackDamage == 2, "ETC_413 gives the hero +2 Attack and Immune this turn, Attack=" + p.Hero.AttackDamage + " immune=" + p.Hero.IsImmune);
        Check(p.Opponent.Hero.Damage == 0, "ETC_413 does not attack the enemy hero");
        Core2026Proof.End(g);
        Check(!p.Hero.IsImmune && p.Hero.AttackDamage == 0, "ETC_413's +2 Attack and Immune expire at end of turn, Attack=" + p.Hero.AttackDamage + " immune=" + p.Hero.IsImmune);
    }

    private static void MishMashMosher()
    {
        CheckIdentity("ETC_419", 8, 3, 10);
        Check(Cards.FromId("ETC_419").Rush && Cards.FromId("ETC_419").IsRace(Race.UNDEAD), "ETC_419 is a Rush Undead");
        CheckEnchant("ETC_419e", "+1 Attack.");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var mosher = Core2026Proof.Summon(p, "ETC_419");
        var boar1 = Core2026Proof.Summon(p.Opponent, "CS2_171");
        Core2026Proof.Attack(g, mosher, boar1);
        Check(boar1.Zone == p.Opponent.GraveyardZone, "fixture: Mosher's attack killed the only enemy Boar");
        Check(mosher.AttackDamage == 4, "ETC_419 gains +1 Attack after attacking (3 -> 4), got " + mosher.AttackDamage);
        Check(p.Opponent.BoardZone.Count == 0, "ETC_419 does not force an attack when no enemy minion remains");

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        var mosher2 = Core2026Proof.Summon(q, "ETC_419");
        var b1 = Core2026Proof.Summon(q.Opponent, "CS2_171");
        var b2 = Core2026Proof.Summon(q.Opponent, "CS2_171");
        Core2026Proof.Attack(h, mosher2, b1);
        Check(b1.Zone == q.Opponent.GraveyardZone && b2.Zone == q.Opponent.GraveyardZone,
            "ETC_419's forced follow-up attack kills the second Boar (both Boars dead), zones=" + b1.Zone + "/" + b2.Zone);
        Check(mosher2.AttackDamage == 5, "ETC_419 gains +1 Attack for each attack including the forced attack (3 -> 4 -> 5), got " + mosher2.AttackDamage);
        Check(mosher2.Health == 8, "ETC_419 took 1 combat damage from each Boar (10 -> 8), got " + mosher2.Health);
    }

    private static void Lightshow()
    {
        CheckIdentity("ETC_528", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_528").Class == CardClass.MAGE && Cards.FromId("ETC_528")[GameTag.SPELL_SCHOOL] == 1
            && Cards.FromId("ETC_528")[(GameTag)2] == 2, "ETC_528 is a Mage Arcane spell with printed script tag 2 (two initial beams)");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_528");
        Check(p.Opponent.Hero.Damage == 4, "ETC_528 first cast shoots 2 beams of 2 damage at the lone enemy hero (4), got " + p.Opponent.Hero.Damage);
        Core2026Proof.Play(g, p, "ETC_528");
        Check(p.Opponent.Hero.Damage == 10, "ETC_528 second cast shoots 3 beams (6 damage, total 10), got " + p.Opponent.Hero.Damage);
        Core2026Proof.Play(g, p, "ETC_528");
        Check(p.Opponent.Hero.Damage == 18, "ETC_528 third cast shoots 4 beams (8 damage, total 18), got " + p.Opponent.Hero.Damage);

        var h = NewGame(CardClass.MAGE);
        var q = h.Player1;
        var yeti = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5
        Core2026Proof.Play(h, q, "ETC_528");
        int total = q.Opponent.Hero.Damage + yeti.Damage;
        Check(total == 4, "ETC_528 beams split randomly between enemy hero and enemy minions: 2 beams of 2 = 4 total damage, got " +
            total + " (hero " + q.Opponent.Hero.Damage + ", Yeti damage " + yeti.Damage + ")");
        Check(yeti.Zone == q.Opponent.BoardZone, "fixture: the 4/5 Yeti survives two 2-damage beams");
    }

    private static void Rewind()
    {
        CheckIdentity("ETC_532", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_532").Class == CardClass.MAGE && Cards.FromId("ETC_532")[GameTag.SPELL_SCHOOL] == 1,
            "ETC_532 is a Mage Arcane spell");
        var n = NewGame(CardClass.MAGE);
        var a = n.Player1;
        Core2026Proof.Play(n, a, "ETC_532");
        Check(a.Choice == null && a.HandZone.Count == 0, "ETC_532 does nothing when you have cast no other spell this game");

        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "ETC_532");
        Check(p.Choice != null && p.Choice.Choices.Count == 2,
            "ETC_532 offers the two other spells cast this game, count=" + (p.Choice == null ? 0 : p.Choice.Choices.Count));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Id == "CS2_023" || c.Id == "CS2_029"),
            "ETC_532 offers only previously cast spells and excludes Rewind itself: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_532 pick accepted");
        Check(p.HandZone.Count == handBefore + 1 && p.HandZone.Any(h => h.Card.Id == picked.Id && h.Zone == p.HandZone),
            "ETC_532 adds a copy of the picked spell to hand, hand " + handBefore + " -> " + p.HandZone.Count);
    }

    private static void ThornmantleMusician()
    {
        CheckIdentity("ETC_831", 1, 1, 3);
        Check(Cards.FromId("ETC_831").IsRace(Race.QUILBOAR) && Cards.FromId("ETC_831")[(GameTag)2820] == 1,
            "ETC_831 is a Quilboar with Finale");
        Check(Cards.FromId("ETC_831e").Implemented && Cards.FromId("ETC_831e1").Implemented, "ETC_831e / ETC_831e1 registered");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        PlayWithRemaining(g, p, "ETC_831", 0);
        Core2026Proof.Play(g, p, "CS2_171"); // Stonetusk Boar 1/1 Beast
        var first = p.BoardZone.Single(m => m.Card.Id == "CS2_171");
        Check(first.AttackDamage == 2 && first.Health == 2,
            "ETC_831 Finale: the next Beast summoned gets +1/+1 (Boar 1/1 -> 2/2), got " + first.AttackDamage + "/" + first.Health);
        Check(first.AppliedEnchantments != null && first.AppliedEnchantments.Any(e => e.Card.Id == "ETC_831e1"),
            "ETC_831 applies ETC_831e1 to the summoned Beast");
        Core2026Proof.Play(g, p, "CS2_171");
        var second = p.BoardZone.Single(m => m.Card.Id == "CS2_171" && m != first);
        Check(second.AttackDamage == 1 && second.Health == 1,
            "ETC_831's next-Beast effect is consumed: the second Boar remains 1/1, got " + second.AttackDamage + "/" + second.Health);

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        PlayWithRemaining(h, q, "ETC_831", 5);
        Core2026Proof.Play(h, q, "CS2_171");
        var plainBoar = q.BoardZone.Single(m => m.Card.Id == "CS2_171");
        Check(plainBoar.AttackDamage == 1 && plainBoar.Health == 1,
            "ETC_831 without Finale does not arm the next-Beast buff, got " + plainBoar.AttackDamage + "/" + plainBoar.Health);
    }

    private static void BigDreams()
    {
        CheckIdentity("ETC_838", 5, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_838").Class == CardClass.HUNTER, "ETC_838 is a Hunter spell");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        var boar = (Minion)ToHand(p, "CS2_171"); // 1-cost Beast
        var highmane = (Minion)ToHand(p, "EX1_534"); // 6-cost Beast (Savannah Highmane 6/5)
        var yeti = (Minion)ToHand(p, "CS2_182"); // 4-cost non-Beast
        Core2026Proof.Play(g, p, "ETC_838");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "EX1_534",
            "ETC_838 summons the highest-Cost Beast from hand (Savannah Highmane over Boar), board=" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)));
        var summoned = p.BoardZone[0];
        Check(summoned.IsDormant && !summoned.CanAttack,
            "ETC_838's summoned Beast goes Dormant and cannot attack, dormant=" + summoned.IsDormant + " canAttack=" + summoned.CanAttack + " stats=" + summoned.AttackDamage + "/" + summoned.Health);
        Check(highmane.Zone != p.HandZone && boar.Zone == p.HandZone && yeti.Zone == p.HandZone,
            "ETC_838 removes only the chosen Beast from hand (Boar and Yeti stay), zones=" + highmane.Zone + "/" + boar.Zone + "/" + yeti.Zone);
        Check(p.HandZone.Count == 2, "ETC_838 leaves the other two hand cards, hand=" + p.HandZone.Count);
        Core2026Proof.End(g); // own turn 1 ends
        Check(summoned.IsDormant, "ETC_838's Beast is still Dormant during the opponent's turn");
        Core2026Proof.End(g); // opponent's turn ends -> own turn 2 starts (first turn of the Dormant timer)
        Check(summoned.IsDormant, "ETC_838's Beast is still Dormant at the start of the first own turn after casting");
        Core2026Proof.End(g); // own turn 2 ends
        Core2026Proof.End(g); // opponent's turn ends -> own turn 3 starts (second turn of the Dormant timer)
        Check(!summoned.IsDormant && summoned.Zone == p.BoardZone && summoned.AttackDamage == 7 && summoned.Health == 5,
            "ETC_838's 7/5 Highmane awakens after 2 turns of Dormant, dormant=" + summoned.IsDormant + " zone=" + summoned.Zone + " stats=" + summoned.AttackDamage + "/" + summoned.Health);
        Core2026Proof.End(g); // own turn 3 ends
        Core2026Proof.End(g); // opponent's turn ends -> own turn 4: awakened Highmane is ready to attack
        Check(summoned.CanAttack, "ETC_838's awakened Highmane can attack on the following turn, exhausted=" + summoned.IsExhausted);
    }

    private static void HiddenMeaning()
    {
        CheckIdentity("JAM_003", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("JAM_003").IsSecret && Cards.FromId("JAM_003").Class == CardClass.HUNTER, "JAM_003 is a Hunter Secret");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "JAM_003");
        Check(p.SecretZone.Count == 1 && p.SecretZone[0].Card.Id == "JAM_003", "JAM_003 is armed in the SecretZone");
        p.UsedMana = 10; // own turn ends with zero Mana
        Core2026Proof.End(g);
        Check(p.SecretZone.Count == 1 && p.BoardZone.Count == 0,
            "JAM_003 does not trigger when its owner ends their own turn with no Mana");
        Core2026Proof.End(g); // opponent ends their turn with 10 Mana left
        Check(p.SecretZone.Count == 1 && p.BoardZone.Count == 0,
            "JAM_003 does not trigger when the opponent ends their turn with Mana remaining");

        var h = NewGame(CardClass.HUNTER);
        var a = h.Player1;
        var b = a.Opponent;
        Core2026Proof.Play(h, a, "JAM_003");
        Core2026Proof.End(h); // a's turn ends -> b's turn begins
        Check(a.SecretZone.Count == 1, "JAM_003 stays armed after the owner's turn ends");
        b.BaseMana = 10;
        b.UsedMana = 10; // opponent ends the turn with no Mana
        Core2026Proof.End(h);
        Check(a.SecretZone.Count == 0 && a.GraveyardZone.Any(c => c.Card.Id == "JAM_003" && c[GameTag.REVEALED] == 1),
            "JAM_003 reveals and leaves the SecretZone when the opponent ends their turn with no Mana, secrets=" + a.SecretZone.Count);
        Check(a.BoardZone.Count == 1 && a.BoardZone[0].Card.Cost == 3,
            "JAM_003 summons a random 3-Cost minion for the Secret's owner, got " +
            (a.BoardZone.Count == 0 ? "none" : a.BoardZone[0].Card.Id + ":" + a.BoardZone[0].Card.Cost));
    }

    private static void PopularPixie()
    {
        CheckIdentity("JAM_026", 2, 2, 3);
        Check(Cards.FromId("JAM_026").Class == CardClass.DRUID && Cards.FromId("JAM_026").ChooseOne,
            "JAM_026 is a Druid Choose One minion");
        Check(Cards.FromId("JAM_026a").Implemented && Cards.FromId("JAM_026b").Implemented && Cards.FromId("JAM_026e").Implemented,
            "JAM_026a / JAM_026b / JAM_026e registered");

        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        UseHeroPower(g, p);
        Check(p.Hero.HeroPower.IsExhausted, "fixture: hero power used and exhausted");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER), "fixture: used hero power cannot be used again this turn");
        ChooseOneProof.PlayOption(g, p, "JAM_026", 1); // Soothing Melody: Refresh your hero power
        Check(p.BoardZone.Any(m => m.Card.Id == "JAM_026"), "JAM_026 Popular Pixie (2/3) enters play with its Choose One option");
        Check(!p.Hero.HeroPower.IsExhausted, "JAM_026a Soothing Melody refreshes the exhausted hero power");
        Check(p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER), "refreshed hero power is usable again this turn");
        Check(p.Hero.Armor == 1, "fixture: first hero power granted 1 Armor, got " + p.Hero.Armor);
        UseHeroPower(g, p);
        Check(p.Hero.Armor == 2, "JAM_026a lets the hero power be used a second time this turn (Armor 1 -> 2), got " + p.Hero.Armor);

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        ChooseOneProof.PlayOption(h, q, "JAM_026", 2); // Inspirational Lyrics: next hero power costs (0)
        Check(q.BoardZone.Any(m => m.Card.Id == "JAM_026"), "JAM_026 enters play with Inspirational Lyrics");
        Check(q.Hero.HeroPower.Cost == 0, "JAM_026b makes the next hero power cost (0), got " + q.Hero.HeroPower.Cost);
        q.BaseMana = 10;
        q.UsedMana = 0;
        UseHeroPower(h, q);
        Check(q.UsedMana == 0, "the discounted hero power costs 0 Mana, UsedMana=" + q.UsedMana);
        Check(q.Hero.HeroPower.IsExhausted, "fixture: hero power used");
        Check(q.Hero.HeroPower.Cost == 2, "the JAM_026e next-hero-power discount is consumed after one use, cost=" + q.Hero.HeroPower.Cost);
    }

    private static void Reverberations()
    {
        CheckIdentity("JAM_031", 3, 0, 0, CardType.SPELL);
        Check(Cards.FromId("JAM_031")[GameTag.SPELL_SCHOOL] == 6 && Cards.FromId("JAM_031")[GameTag.MULTIPLE_CLASSES] != 0,
            "JAM_031 is a dual-class Shadow spell");
        Check(Cards.FromId("JAM_031e").Implemented, "Reverberations enchantment registered");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182"); // Yeti 4/5
        Core2026Proof.Play(g, p, "JAM_031", enemy);
        var copy = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(copy != null && copy.AttackDamage == 4 && copy.Health == 5,
            "JAM_031 summons a 4/5 copy of the targeted enemy Yeti for the caster, got " +
            (copy == null ? "none" : copy.AttackDamage + "/" + copy.Health));
        Check(copy.AppliedEnchantments != null && copy.AppliedEnchantments.Any(e => e.Card.Id == "JAM_031e")
            && enemy.AppliedEnchantments != null && enemy.AppliedEnchantments.Any(e => e.Card.Id == "JAM_031e"),
            "JAM_031 attaches the Reverberations enchantment to both the original and the copy");
        Check(enemy.Zone == p.Opponent.BoardZone && copy.Zone == p.BoardZone, "fixture: both Yetis are alive before taking damage");
        Core2026Proof.Play(g, p, "CS2_025"); // Arcane Explosion: 1 damage to all enemy minions
        Check(enemy.Zone == p.Opponent.GraveyardZone, "JAM_031: the enemy Yeti dies after taking 1 damage");
        Check(copy.Zone == p.BoardZone && copy.Damage == 0, "JAM_031: the friendly copy is untouched by enemy-only damage");
        Core2026Proof.Play(g, p, "ETC_394", copy); // Deal 2 damage to a minion: copy survives the damage, then the enchantment destroys it
        Check(copy.Zone == p.GraveyardZone, "JAM_031: the friendly copy also dies after taking damage, zone=" + copy.Zone);
    }

    private static void Magatha()
    {
        CheckIdentity("JAM_036", 5, 5, 5);
        Check(Cards.FromId("JAM_036").Class == CardClass.NEUTRAL && Cards.FromId("JAM_036")[GameTag.BATTLECRY] == 1,
            "JAM_036 is a Neutral Battlecry minion");
        var g = NewGame(CardClass.WARRIOR, Deck("CS2_029", "CS2_182")); // alternating Fireball spell + Yeti minion
        var p = g.Player1;
        var q = p.Opponent;
        Check(p.HandZone.Count == 0 && q.HandZone.Count == 0, "fixture: both hands empty");
        int deckBefore = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "JAM_036");
        Check(p.DeckZone.Count == deckBefore - 5, "JAM_036 draws five cards (deck " + deckBefore + " -> " + p.DeckZone.Count + ")");
        Check(p.HandZone.Count + q.HandZone.Count == 5,
            "JAM_036 delivers all five drawn cards between the two hands: p=" + p.HandZone.Count + " q=" + q.HandZone.Count);
        Check(q.HandZone.Count > 0 && q.HandZone.All(c => c.Card.Type == CardType.SPELL),
            "JAM_036 gives every drawn spell to the opponent: " + string.Join(",", q.HandZone.Select(c => c.Card.Id)));
        Check(p.HandZone.Count > 0 && p.HandZone.All(c => c.Card.Type == CardType.MINION),
            "JAM_036 keeps every non-spell draw in the controller's hand: " + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(q.HandZone.All(c => c.Controller == q) && p.HandZone.All(c => c.Controller == p),
            "JAM_036 transferred spells now belong to the opponent");
    }

    // ---------------------------------------------------------------- ROUND 9 WAVE 1

    private static void OneAmalgamBand()
    {
        CheckIdentity("ETC_409", 7, 6, 6);
        Check(Cards.FromId("ETC_409").IsRace(Race.ALL) && Cards.FromId("ETC_409")[GameTag.BATTLECRY] == 1,
            "ETC_409 is an All-type Battlecry minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "CS2_171"); // Beast
        Core2026Proof.Play(g, p, "CS2_065"); // Demon
        Core2026Proof.Play(g, p, "CORE_GVG_085"); // Mech
        Core2026Proof.Play(g, p, "ETC_409");
        var amalgam = p.BoardZone.Single(m => m.Card.Id == "ETC_409");
        var activeKeywords = SabberStoneCore.Actions.BonusEffects.Pool
            .Where(k => SabberStoneCore.Actions.BonusEffects.Active(amalgam, k)).ToArray();
        Check(activeKeywords.Length == 3,
            "ETC_409 gains one random Bonus Effect per distinct minion type played (Beast, Demon, Mech = 3), active=" +
            activeKeywords.Length + " [" + string.Join(",", activeKeywords) + "]");

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "CS2_171");
        Core2026Proof.Play(h, q, "CS2_171"); // same type twice
        Core2026Proof.Play(h, q, "ETC_409");
        var a2 = q.BoardZone.Single(m => m.Card.Id == "ETC_409");
        int active2 = SabberStoneCore.Actions.BonusEffects.Pool
            .Count(k => SabberStoneCore.Actions.BonusEffects.Active(a2, k));
        Check(active2 == 1, "ETC_409 counts distinct types: two Beasts give one Bonus Effect, active=" + active2);

        var z = NewGame(CardClass.WARRIOR);
        var r = z.Player1;
        Core2026Proof.Play(z, r, "ETC_409");
        var solo = r.BoardZone.Single(m => m.Card.Id == "ETC_409");
        int active3 = SabberStoneCore.Actions.BonusEffects.Pool
            .Count(k => SabberStoneCore.Actions.BonusEffects.Active(solo, k));
        Check(active3 == 0, "ETC_409 played with no prior minions of a type gains no Bonus Effect, active=" + active3);
    }

    private static void SecurityOutcast()
    {
        CheckIdentity("ETC_411", 2, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_411").Class == CardClass.DEMONHUNTER && Cards.FromId("ETC_411")[GameTag.OUTCAST] == 1,
            "ETC_411 is a Demon Hunter Outcast spell");
        CheckToken("BT_036t", 1, 1, 1);
        Check(Cards.FromId("BT_036t").Rush && !Cards.FromId("BT_036t").Collectible,
            "BT_036t Illidari Initiate is the printed 1/1 Rush token");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var sec = Core2026Proof.Add(p, "ETC_411");
        Check(SabberStoneCore.Actions.OutcastRules.AtEdge(sec), "fixture: SECURITY!! is at the hand edge (Outcast active)");
        Core2026Proof.PlayEntity(g, p, sec);
        var tokens = p.BoardZone.Where(m => m.Card.Id == "BT_036t").ToArray();
        Check(tokens.Length == 3 && tokens.All(m => m.AttackDamage == 1 && m.Health == 1),
            "ETC_411 with Outcast active summons three 1/1 Illidari with Rush, got " + tokens.Length);

        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        ToHand(q, "CS2_182");
        var sec2 = Core2026Proof.Add(q, "ETC_411");
        ToHand(q, "CS2_029");
        Check(!SabberStoneCore.Actions.OutcastRules.AtEdge(sec2),
            "fixture: SECURITY!! sits in the middle of the hand (Outcast inactive), pos=" + sec2.ZonePosition +
            " hand=" + q.HandZone.Count + " [" + string.Join(",", q.HandZone.Select(c => c.Card.Id)) + "]");
        Core2026Proof.PlayEntity(h, q, sec2);
        var tokens2 = q.BoardZone.Where(m => m.Card.Id == "BT_036t").ToArray();
        Check(tokens2.Length == 2 && tokens2.All(m => m.AttackDamage == 1 && m.Health == 1),
            "ETC_411 without Outcast summons two 1/1 Illidari with Rush, got " + tokens2.Length);
    }

    private static void RockMasterVoone()
    {
        CheckIdentity("ETC_121", 3, 4, 3);
        Check(Cards.FromId("ETC_121").Class == CardClass.WARRIOR && Cards.FromId("ETC_121")[GameTag.BATTLECRY] == 1,
            "ETC_121 is a Warrior Battlecry minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        ToHand(p, "CS2_171"); // Beast
        ToHand(p, "CS2_171"); // Beast (second)
        ToHand(p, "CS2_065"); // Demon
        ToHand(p, "CORE_GVG_085"); // Mech
        ToHand(p, "CS2_182"); // typeless Yeti
        ToHand(p, "CS2_029"); // spell
        Core2026Proof.Play(g, p, "ETC_121");
        Check(p.HandZone.Count == 9, "ETC_121 copies one minion per distinct type: hand 6 -> 9, got " + p.HandZone.Count);
        Check(p.HandZone.Count(h => h.Card.Id == "CS2_171") == 3, "ETC_121 adds one Beast copy (Boars 2 -> 3), got " + p.HandZone.Count(h => h.Card.Id == "CS2_171"));
        Check(p.HandZone.Count(h => h.Card.Id == "CS2_065") == 2, "ETC_121 adds one Demon copy (Voidwalker 1 -> 2), got " + p.HandZone.Count(h => h.Card.Id == "CS2_065"));
        Check(p.HandZone.Count(h => h.Card.Id == "CORE_GVG_085") == 2, "ETC_121 adds one Mech copy (Annoy-o-Tron 1 -> 2), got " + p.HandZone.Count(h => h.Card.Id == "CORE_GVG_085"));
        Check(p.HandZone.Count(h => h.Card.Id == "CS2_182") == 1 && p.HandZone.Count(h => h.Card.Id == "CS2_029") == 1,
            "ETC_121 does not copy typeless minions or spells");
        Check(p.HandZone.All(h => h.Controller == p), "ETC_121's copied cards belong to the controller");
    }

    private static void PozzikAudioEngineer()
    {
        CheckIdentity("ETC_425", 4, 5, 4);
        CheckToken("ETC_425t", 3, 3, 3);
        Check(Cards.FromId("ETC_425t").IsRace(Race.MECHANICAL), "ETC_425t Audio Bot is a 3/3 Mech token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Play(g, p, "ETC_425");
        var bots = q.HandZone.OfType<Minion>().Where(h => h.Card.Id == "ETC_425t").ToArray();
        Check(bots.Length == 2 && bots.All(b => b.AttackDamage == 3 && b.Health == 3),
            "ETC_425 adds two 3/3 Audio Bots to the opponent's hand, got " + bots.Length);
        Check(p.HandZone.Count == 0 && p.BoardZone.Count(m => m.Card.Id == "ETC_425t") == 0,
            "ETC_425 does not put Audio Bots in the controller's hand or board");
        var poz = p.BoardZone.Single(m => m.Card.Id == "ETC_425");
        Core2026Proof.Kill(g, poz);
        var mine = p.BoardZone.Where(m => m.Card.Id == "ETC_425t").ToArray();
        Check(mine.Length == 2 && mine.All(b => b.AttackDamage == 3 && b.Health == 3),
            "ETC_425's Deathrattle summons two 3/3 Audio Bots for its controller, got " + mine.Length);
        Check(q.HandZone.Count(h => h.Card.Id == "ETC_425t") == 2, "the opponent keeps the two Audio Bots in hand");
    }

    private static void FestivalSecurity()
    {
        CheckIdentity("ETC_542", 3, 2, 5);
        Check(Cards.FromId("ETC_542").Taunt && Cards.FromId("ETC_542")[(GameTag)2820] == 1,
            "ETC_542 is a Taunt Finale minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var boar1 = Core2026Proof.Summon(p.Opponent, "CS2_171");
        var boar2 = Core2026Proof.Summon(p.Opponent, "CS2_171");
        PlayWithRemaining(g, p, "ETC_542", 0);
        var sec = p.BoardZone.Single(m => m.Card.Id == "ETC_542");
        Check(boar1.Zone == p.Opponent.GraveyardZone && boar2.Zone == p.Opponent.GraveyardZone,
            "ETC_542 Finale forces both enemy Boars to attack and die to its 2 Attack, zones=" + boar1.Zone + "/" + boar2.Zone);
        Check(sec.Zone == p.BoardZone && sec.Health == 3 && sec.Damage == 2,
            "ETC_542 survives the two 1/1 attackers as a 2/5 with 2 damage (3 Health), got health " + sec.Health + " damage " + sec.Damage);
        Check(p.Opponent.BoardZone.Count == 0, "ETC_542 clears the enemy board in this fixture");

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        var stay = Core2026Proof.Summon(q.Opponent, "CS2_171");
        PlayWithRemaining(h, q, "ETC_542", 5);
        var sec2 = q.BoardZone.Single(m => m.Card.Id == "ETC_542");
        Check(stay.Zone == q.Opponent.BoardZone && stay.Damage == 0 && sec2.Damage == 0,
            "ETC_542 without Finale does not force enemy minions to attack (Boar undamaged, Security undamaged)");
    }

    private static void MCBlingtron()
    {
        CheckIdentity("ETC_078", 5, 5, 5);
        Check(Cards.FromId("ETC_078").Class == CardClass.ROGUE && Cards.FromId("ETC_078").IsRace(Race.MECHANICAL),
            "ETC_078 is a Rogue Mech");
        Check(Cards.FromId("ETC_078t").Type == CardType.WEAPON && Cards.FromId("ETC_078t").Cost == 1 && Cards.FromId("ETC_078t").ATK == 1
            && Cards.FromId("ETC_078t").Health == 2 && !Cards.FromId("ETC_078t").Collectible
            && Cards.FromId("ETC_078t").Text == "Your hero takes 1 additional damage from all sources.",
            "ETC_078t Broken Microphone is a 1/2 weapon that increases damage to its hero by 1");
        Check(Cards.FromId("ETC_078t2").Type == CardType.WEAPON && Cards.FromId("ETC_078t2").Cost == 1 && Cards.FromId("ETC_078t2").ATK == 1
            && Cards.FromId("ETC_078t2").Health == 2 && !Cards.FromId("ETC_078t2").Collectible,
            "ETC_078t2 Golden Microphone is a vanilla 1/2 weapon token");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var q = p.Opponent;
        Core2026Proof.Play(g, p, "ETC_078");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "ETC_078t2" && p.Hero.AttackDamage == 1 && p.Hero.Weapon.Durability == 2,
            "ETC_078 equips the controller with a 1/2 Golden Microphone, got " + (p.Hero.Weapon == null ? "none" : p.Hero.Weapon.Card.Id + " " + p.Hero.AttackDamage + "/" + p.Hero.Weapon.Durability));
        Check(q.Hero.Weapon != null && q.Hero.Weapon.Card.Id == "ETC_078t" && q.Hero.Weapon.AttackDamage == 1 && q.Hero.Weapon.Durability == 2,
            "ETC_078 equips the opponent with a 1/2 Broken Microphone, got " + (q.Hero.Weapon == null ? "none" : q.Hero.Weapon.Card.Id + " " + q.Hero.Weapon.AttackDamage + "/" + q.Hero.Weapon.Durability));
        Core2026Proof.Play(g, p, "ETC_069"); // Crescendo: own hero takes 1 fatigue, enemy hero would take 1
        Check(p.Hero.Damage == 1, "the controller's Golden Microphone does not increase damage to its own hero: fatigue dealt 1, Damage=" + p.Hero.Damage);
        Check(q.Hero.Damage == 2, "the opponent's Broken Microphone increases all damage they take by 1: Crescendo's 1 damage becomes 2, Damage=" + q.Hero.Damage);
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.Play(g, q, "CS2_106"); // opponent equips a new weapon, replacing Broken Microphone
        Core2026Proof.End(g); // back to controller
        Check(q.Hero.Weapon != null && q.Hero.Weapon.Card.Id == "CS2_106", "fixture: opponent replaced Broken Microphone with Fiery War Axe");
        Core2026Proof.Play(g, p, "ETC_069"); // second Crescendo: fatigue 2 to own hero, 2 damage to enemy hero (no bonus now)
        Check(p.Hero.Damage == 3, "second Crescendo takes 2 more fatigue damage (controller Damage 3), got " + p.Hero.Damage);
        Check(q.Hero.Damage == 4, "after Broken Microphone is replaced, the second Crescendo deals only 2 to the enemy hero (total 4), got " + q.Hero.Damage);
    }

    private static void DiscoMaul()
    {
        CheckIdentity("ETC_317", 3, 3, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_317");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.PALADIN && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_317 is a 3-mana 3/2 Paladin weapon with base @ = 1");
        CheckEnchant("ETC_317e", "Increased stats.");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_317");
        DestroyEquippedWeapon(g, p);
        Check(p.Hero.Weapon == null, "fixture: Disco Maul destroyed");
        Check(yeti.AttackDamage == 5 && yeti.Health == 6,
            "ETC_317 Deathrattle gives a random friendly minion +1/+1 without improvement (Yeti 4/5 -> 5/6), got " + yeti.AttackDamage + "/" + yeti.Health);
        Check(yeti.AppliedEnchantments != null && yeti.AppliedEnchantments.Any(e => e.Card.Id == "ETC_317e"),
            "ETC_317 applies the printed ETC_317e Power of Disco enchantment");

        var h = NewGame(CardClass.PALADIN);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_317");
        Core2026Proof.Play(h, q, "CS2_171"); // Boar 1/1: played while equipped (+1 improvement)
        Core2026Proof.Play(h, q, "CS2_182"); // Yeti 4/5: played while equipped (+1 improvement)
        var boar = q.BoardZone.Single(m => m.Card.Id == "CS2_171");
        var yeti2 = q.BoardZone.Single(m => m.Card.Id == "CS2_182");
        DestroyEquippedWeapon(h, q);
        bool boarBuffed = boar.AttackDamage == 4 && boar.Health == 4;
        bool yetiBuffed = yeti2.AttackDamage == 7 && yeti2.Health == 8;
        Check(boarBuffed ^ yetiBuffed,
            "ETC_317 improved by two minions played while equipped gives one random friendly minion +3/+3, got Boar " +
            boar.AttackDamage + "/" + boar.Health + " Yeti " + yeti2.AttackDamage + "/" + yeti2.Health);
    }

    private static void TimberTambourine()
    {
        CheckIdentity("ETC_388", 4, 2, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_388");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.DRUID && card.Cost == 4 && card.ATK == 2 && card.Health == 3 && card[(GameTag)2] == 1,
            "ETC_388 is a 4-mana 2/3 Druid weapon with base @ = 1");
        CheckToken("ETC_387bt", 5, 5, 5);
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_388");
        DestroyEquippedWeapon(g, p);
        var ancients = p.BoardZone.Where(m => m.Card.Id == "ETC_387bt").ToArray();
        Check(ancients.Length == 1 && ancients[0].AttackDamage == 5 && ancients[0].Health == 5,
            "ETC_388 Deathrattle summons one 5/5 Ancient without improvement, got " + ancients.Length);

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_388");
        Core2026Proof.Play(h, q, "CS2_029", q.Opponent.Hero); // cost 4: below (5), ignored
        Core2026Proof.Play(h, q, "EX1_534"); // cost 6: improves (+1)
        Core2026Proof.Play(h, q, "EX1_534"); // second cost 6: improves (+1)
        DestroyEquippedWeapon(h, q);
        var made = q.BoardZone.Where(m => m.Card.Id == "ETC_387bt").ToArray();
        Check(made.Length == 3 && made.All(m => m.AttackDamage == 5 && m.Health == 5),
            "ETC_388 improved by two cards costing (5)+ summons three 5/5 Ancients (cost-4 spell ignored), got " + made.Length);
    }

    private static void Glaivetar()
    {
        CheckIdentity("ETC_405", 4, 4, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_405");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.DEMONHUNTER && card.Cost == 4 && card.ATK == 4 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_405 is a 4-mana 4/2 Demon Hunter weapon with base @ = 1");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        int deck0 = p.DeckZone.Count;
        Core2026Proof.Play(g, p, "ETC_405");
        DestroyEquippedWeapon(g, p);
        Check(p.HandZone.Count == 1 && p.DeckZone.Count == deck0 - 1,
            "ETC_405 Deathrattle draws one card without improvement, hand=" + p.HandZone.Count + " deck " + deck0 + " -> " + p.DeckZone.Count);

        var h = NewGame(CardClass.DEMONHUNTER);
        var q = h.Player1;
        int deck1 = q.DeckZone.Count;
        Core2026Proof.Play(h, q, "ETC_405");
        Core2026Proof.Play(h, q, "ETC_411"); // Outcast spell: +1 improvement
        Core2026Proof.Play(h, q, "CS2_025"); // non-Outcast spell: ignored
        DestroyEquippedWeapon(h, q);
        Check(q.HandZone.Count == 2 && q.DeckZone.Count == deck1 - 2,
            "ETC_405 improved by one Outcast card draws two cards (non-Outcast spell ignored), hand=" + q.HandZone.Count + " deck " + deck1 + " -> " + q.DeckZone.Count);
    }

    private static void RecordScratcher()
    {
        CheckIdentity("ETC_518", 3, 3, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_518");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.ROGUE && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_518 is a 3-mana 3/2 Rogue weapon with base @ = 1");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_518");
        p.BaseMana = 10;
        p.UsedMana = 6;
        p.TemporaryMana = 0;
        DestroyEquippedWeapon(g, p);
        Check(p.UsedMana == 5, "ETC_518 Deathrattle refreshes one Mana Crystal without improvement (UsedMana 6 -> 5), got " + p.UsedMana);

        var h = NewGame(CardClass.ROGUE);
        var q = h.Player1;
        Check(Cards.FromId("AV_201").Combo, "fixture: Coldtooth Yeti is a Combo card");
        Core2026Proof.Play(h, q, "ETC_518");
        Core2026Proof.Play(h, q, "CS2_182"); // non-Combo minion: ignored
        Core2026Proof.Play(h, q, "AV_201"); // Combo minion: +1 improvement
        q.BaseMana = 10;
        q.UsedMana = 6;
        q.TemporaryMana = 0;
        DestroyEquippedWeapon(h, q);
        Check(q.UsedMana == 4, "ETC_518 improved by one Combo card refreshes two Mana Crystals (UsedMana 6 -> 4), got " + q.UsedMana);
    }

    private static void JungleJammer()
    {
        CheckIdentity("ETC_832", 4, 4, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_832");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.HUNTER && card.Cost == 4 && card.ATK == 4 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_832 is a 4-mana 4/2 Hunter weapon with base @ = 1");
        var g = NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_832");
        Core2026Proof.Play(g, p, "CS2_182"); // non-spell minion: ignored
        DestroyEquippedWeapon(g, p);
        var beast1 = p.BoardZone.SingleOrDefault(m => m.IsRace(Race.BEAST));
        Check(beast1 != null && beast1.Card.Cost == 1 && p.BoardZone.Any(m => m.Card.Id == "CS2_182"),
            "ETC_832 Deathrattle summons a random 1-Cost Beast without improvement (minion play ignored), got " +
            (beast1 == null ? "none" : beast1.Card.Id + " cost " + beast1.Card.Cost));

        var h = NewGame(CardClass.HUNTER);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_832");
        Core2026Proof.Play(h, q, "CS2_025"); // Arcane Explosion: spell cast while equipped (+1)
        Core2026Proof.Play(h, q, "CS2_029", q.Opponent.Hero); // Fireball: spell cast while equipped (+1)
        DestroyEquippedWeapon(h, q);
        var beast3 = q.BoardZone.SingleOrDefault(m => m.IsRace(Race.BEAST));
        Check(beast3 != null && beast3.Card.Cost == 3,
            "ETC_832 improved by two spells summons a random 3-Cost Beast, got " +
            (beast3 == null ? "none" : beast3.Card.Id + " cost " + beast3.Card.Cost));
    }

    private static void Melomania()
    {
        Check(Cards.FromId("ETC_367").Name == "Melomania" && Cards.FromId("ETC_367").Type == CardType.SPELL
            && Cards.FromId("ETC_367").Class == CardClass.SHAMAN && Cards.FromId("ETC_367").Cost == 0
            && Cards.FromId("ETC_367").Collectible, "ETC_367 is a 0-cost Shaman Epic spell");
        CheckEnchant("ETC_367e", "This turn, when you play a minion add a random Shaman spell to your hand.");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_367");
        Check(p.AppliedEnchantments != null && p.AppliedEnchantments.Any(e => e.Card.Id == "ETC_367e"),
            "ETC_367 attaches the ETC_367e Melomania enchantment to its controller");
        Core2026Proof.Play(g, p, "CS2_171"); // first minion
        Core2026Proof.Play(g, p, "CS2_182"); // second minion
        var spells = p.HandZone.OfType<Spell>().ToArray();
        Check(p.HandZone.Count == 2 && spells.Length == 2 && spells.All(s => s.Card.Class == CardClass.SHAMAN),
            "ETC_367 adds a random Shaman spell for each of two minions played, hand=" + p.HandZone.Count + " [" +
            string.Join(",", p.HandZone.Select(h => h.Card.Id)) + "]");
        Core2026Proof.End(g); // own turn ends: one-turn enchantment expires
        Core2026Proof.End(g); // opponent's turn ends -> own turn 2
        Core2026Proof.Play(g, p, "CS2_171"); // third minion next turn: no trigger
        var spellsAfter = p.HandZone.OfType<Spell>().ToArray();
        Check(spellsAfter.Length == 2,
            "ETC_367e expires at end of turn: the next turn's minion adds no Shaman spell, spells=" + spellsAfter.Length +
            " hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(h => h.Card.Id)) + "]");
    }

    private static void TonyKingOfPiracy()
    {
        CheckIdentity("ETC_541", 7, 4, 6);
        Check(Cards.FromId("ETC_541").IsRace(Race.PIRATE) && Cards.FromId("ETC_541")[GameTag.BATTLECRY] == 1,
            "ETC_541 is a Pirate Battlecry minion");
        var g = NewGame(CardClass.WARRIOR, Deck("CS2_182"), Deck("CS2_029")); // controller Yetis, opponent Fireballs
        var p = g.Player1;
        var q = p.Opponent;
        Check(p.DeckZone.All(c => c.Card.Id == "CS2_182") && q.DeckZone.All(c => c.Card.Id == "CS2_029"),
            "fixture: controller deck is Yetis, opponent deck is Fireballs");
        int qDeck = q.DeckZone.Count;
        Core2026Proof.Play(g, p, "ETC_541");
        Check(p.DeckZone.Count == qDeck && p.DeckZone.All(c => c.Card.Id == "CS2_029"),
            "ETC_541 replaces the controller's deck with a copy of the opponent's deck (" + qDeck + " Fireballs), got " +
            p.DeckZone.Count + " [" + string.Join(",", p.DeckZone.Select(c => c.Card.Id).Distinct()) + "]");
        Check(q.DeckZone.Count == qDeck && q.DeckZone.All(c => c.Card.Id == "CS2_029"),
            "ETC_541 leaves the opponent's own deck untouched");
        Check(p.DeckZone.All(c => c.Controller == p), "ETC_541's copied cards belong to the controller");
        Check(p.HandZone.Count == 0, "ETC_541 without Finale does not draw a card, hand=" + p.HandZone.Count);

        var h = NewGame(CardClass.WARRIOR, Deck("CS2_182"), Deck("CS2_029"));
        var a = h.Player1;
        var b = a.Opponent;
        int bDeck = b.DeckZone.Count;
        PlayWithRemaining(h, a, "ETC_541", 0);
        Check(a.DeckZone.Count == bDeck - 1 && a.HandZone.Count == 1 && a.HandZone[0].Card.Id == "CS2_029",
            "ETC_541 Finale draws a card after replacing the deck: deck " + bDeck + " -> " + a.DeckZone.Count +
            ", hand=" + a.HandZone.Count + " [" + string.Join(",", a.HandZone.Select(c => c.Card.Id)) + "]");
        Check(a.DeckZone.All(c => c.Card.Id == "CS2_029"), "ETC_541's remaining deck after the Finale draw is all copied Fireballs");
    }

    // ---------------------------------------------------------------- ROUND 11 WAVE 1

    private static void HarmonicPop()
    {
        CheckIdentity("ETC_314", 6, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_314").Class == CardClass.PRIEST && Cards.FromId("ETC_314")[GameTag.SPELL_SCHOOL] == 5,
            "ETC_314 is a Priest Holy spell");
        Check(Cards.FromId("ETC_314t").Implemented && !Cards.FromId("ETC_314t").Collectible, "ETC_314t Dissonant Pop registered as a token");
        Check(Cards.FromId("ETC_314t2").Implemented, "Popstar token registered");
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182"); // 4/5
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_314");
        Check(ally.Zone == p.BoardZone && ally.Damage == 3 && enemy.Zone == p.Opponent.BoardZone && enemy.Damage == 3,
            "ETC_314 deals 3 damage to all minions (friendly Yeti Damage=" + ally.Damage + ", enemy Yeti Damage=" + enemy.Damage + ")");
        var pop = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_314t2");
        Check(pop != null && pop.AttackDamage == 6 && pop.Health == 6,
            "ETC_314 summons a 6/6 Popstar, got " + (pop == null ? "none" : pop.Card.Id + " " + pop.AttackDamage + "/" + pop.Health));

        var h = NewGame(CardClass.PRIEST, Deck("CS2_029")); // spell-only deck so the turn-2 draw adds no minion
        var q = h.Player1;
        ToHand(q, "ETC_314");
        Core2026Proof.End(h); // own turn 1 end -> Dissonant Pop
        Core2026Proof.End(h); // opponent's turn end -> own turn 2
        var current = q.HandZone.Single(c => c.Card.Id == "ETC_314" || c.Card.Id == "ETC_314t");
        Check(current.Card.Id == "ETC_314t", "ETC_314 Harmonic Pop swaps to Dissonant Pop at the end of your turn, got " + current.Card.Id);
        var small = Core2026Proof.Summon(q, "CS2_065"); // Voidwalker 1/3
        var enemySmall = Core2026Proof.Summon(q.Opponent, "CS2_171"); // Boar 1/1
        Core2026Proof.PlayEntity(h, q, current);
        Check(small.Zone == q.GraveyardZone && enemySmall.Zone == q.Opponent.GraveyardZone,
            "ETC_314t deals 6 damage to all minions (kills a 1/3 and a 1/1), zones=" + small.Zone + "/" + enemySmall.Zone);
        var pop3 = q.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_314t2");
        Check(pop3 != null && pop3.AttackDamage == 3 && pop3.Health == 3,
            "ETC_314t summons a 3/3 Popstar, got " + (pop3 == null ? "none" : pop3.AttackDamage + "/" + pop3.Health));
    }

    private static void ScreamingBanshee()
    {
        CheckIdentity("ETC_522", 5, 3, 6);
        Check(Cards.FromId("ETC_522").Class == CardClass.DEATHKNIGHT && Cards.FromId("ETC_522").LifeSteal
            && Cards.FromId("ETC_522").IsRace(Race.UNDEAD), "ETC_522 is a Lifesteal Undead Death Knight minion");
        CheckToken("ETC_522t", 1, 1, 1);
        Check(Cards.FromId("ETC_522t").IsRace(Race.UNDEAD), "ETC_522t Die-Hard Fan is a 1/1 Undead token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_522");
        p.Hero.Damage = 10;
        Core2026Proof.Play(g, p, "ETC_369", p.Hero); // Restore 8 Health to the hero
        Check(p.Hero.Health == 28, "fixture: ETC_369 healed the hero from 20 to 28, got " + p.Hero.Health);
        var fan = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_522t");
        Check(fan != null && fan.AttackDamage == 8 && fan.Health == 8 && fan.IsRace(Race.UNDEAD),
            "ETC_522 summons a Soul with stats equal to the 8 Health gained (8/8 Die-Hard Fan), got " +
            (fan == null ? "none" : fan.AttackDamage + "/" + fan.Health));
        Core2026Proof.Play(g, p, "ETC_369", p.Hero); // heal the remaining 2 Health
        var fans = p.BoardZone.Where(m => m.Card.Id == "ETC_522t").ToArray();
        Check(fans.Length == 2 && fans.Any(m => m.AttackDamage == 2 && m.Health == 2) && fans.Any(m => m.AttackDamage == 8 && m.Health == 8),
            "ETC_522 triggers again for the 2 Health gained and summons a 2/2 Die-Hard Fan, got " +
            string.Join(",", fans.Select(m => m.AttackDamage + "/" + m.Health)));
    }

    private static void CosmicKeyboard()
    {
        CheckIdentity("ETC_521", 2, 0, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_521");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.MAGE && card.Cost == 2 && card.ATK == 0 && card.Health == 3,
            "ETC_521 is a 2-mana 0/3 Mage weapon");
        Check(Cards.FromId("ETC_521t").Implemented && Cards.FromId("ETC_521t").IsRace(Race.ELEMENTAL),
            "Cosmic Creation token registered as an Elemental");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_521");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "ETC_521" && p.Hero.Weapon.Durability == 3,
            "fixture: Cosmic Keyboard equipped (0/3)");
        Core2026Proof.Play(g, p, "CS2_023"); // Arcane Intellect: Cost 3
        var first = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_521t");
        Check(first != null && first.AttackDamage == 3 && first.Health == 3 && first.IsRace(Race.ELEMENTAL),
            "ETC_521 summons a 3/3 Elemental after a 3-Cost spell, got " + (first == null ? "none" : first.AttackDamage + "/" + first.Health));
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Damage == 1 && p.Hero.Weapon.Durability == 2,
            "ETC_521 loses 1 Durability per spell (3 -> 2), Damage=" + (p.Hero.Weapon == null ? -1 : p.Hero.Weapon.Damage));
        Core2026Proof.Play(g, p, "CS2_025"); // Arcane Explosion: Cost 2
        Core2026Proof.Play(g, p, "CS2_029", p.Opponent.Hero); // Fireball: Cost 4
        var elems = p.BoardZone.Where(m => m.Card.Id == "ETC_521t").ToArray();
        Check(elems.Length == 3 && elems.All(e => e.IsRace(Race.ELEMENTAL)),
            "ETC_521 summons one Elemental per spell, count=" + elems.Length);
        Check(elems.Any(e => e.AttackDamage == 2 && e.Health == 2) && elems.Any(e => e.AttackDamage == 3 && e.Health == 3)
            && elems.Any(e => e.AttackDamage == 4 && e.Health == 4),
            "ETC_521 Elemental stats equal the spell Costs (2/2 for Arcane Explosion, 3/3 for Arcane Intellect, 4/4 for Fireball), got " +
            string.Join(",", elems.Select(e => e.AttackDamage + "/" + e.Health).OrderBy(s => s)));
        Check(p.Hero.Weapon == null, "ETC_521 breaks after three spells (0 Durability), weapon=" + (p.Hero.Weapon == null ? "none" : p.Hero.Weapon.Card.Id));
    }

    private static void ZokFogsnout()
    {
        CheckIdentity("ETC_386", 6, 6, 6);
        Check(Cards.FromId("ETC_386").Class == CardClass.DRUID && Cards.FromId("ETC_386").IsRace(Race.QUILBOAR)
            && Cards.FromId("ETC_386")[GameTag.BATTLECRY] == 1, "ETC_386 is a Quilboar Druid Battlecry minion");
        CheckToken("ETC_386t", 1, 1, 1);
        Check(Cards.FromId("ETC_386t").Taunt && Cards.FromId("ETC_386t").IsRace(Race.QUILBOAR),
            "ETC_386t Fogsnout Fan is a 1/1 Taunt Quilboar token");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_386");
        var baseFans = p.BoardZone.Where(m => m.Card.Id == "ETC_386t").ToArray();
        Check(baseFans.Length == 2 && baseFans.All(m => m.AttackDamage == 1 && m.Health == 1 && m.HasTaunt),
            "ETC_386 without hero Attack/Armor gained this turn summons two 1/1 Taunt Quilboar, got " +
            string.Join(",", baseFans.Select(m => m.AttackDamage + "/" + m.Health)));

        var h = NewGame(CardClass.DRUID);
        var q = h.Player1;
        UseHeroPower(h, q); // Shapeshift: +1 Attack this turn, +1 Armor
        ChooseOneProof.PlayOption(h, q, "JAM_026", 1); // Popular Pixie: refresh hero power
        UseHeroPower(h, q); // second Shapeshift: +1 Attack, +1 Armor
        Check(q.Hero.Armor == 2 && q.Hero.AttackDamage == 2,
            "fixture: two Shapeshifts give +2 Armor and +2 Attack this turn, got Armor " + q.Hero.Armor + " Attack " + q.Hero.AttackDamage);
        Core2026Proof.Play(h, q, "ETC_386");
        var fans = q.BoardZone.Where(m => m.Card.Id == "ETC_386t").ToArray();
        Check(fans.Length == 2 && fans.All(m => m.AttackDamage == 3 && m.Health == 3 && m.HasTaunt),
            "ETC_386 improved by +2 hero Attack and +2 Armor gained this turn summons two 3/3 Taunt Quilboar, got " +
            string.Join(",", fans.Select(m => m.AttackDamage + "/" + m.Health)));
    }

    private static void DeathGrowl()
    {
        CheckIdentity("ETC_424", 1, 0, 0, CardType.SPELL);
        Check(Cards.FromId("ETC_424").Class == CardClass.DEATHKNIGHT, "ETC_424 is a Death Knight spell");
        Check(Cards.FromId("ETC_424e").Implemented && !Cards.FromId("ETC_424e").Collectible,
            "ETC_424e Wall of Death registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var left = Core2026Proof.Summon(p, "CS2_065"); // Voidwalker 1/3 (no Deathrattle)
        var middle = Core2026Proof.Summon(p, "EX1_534"); // Savannah Highmane with Deathrattle
        var right = Core2026Proof.Summon(p, "CS2_182"); // Yeti (no Deathrattle)
        Check(middle.GetAdjacentMinions().Contains(left) && middle.GetAdjacentMinions().Contains(right),
            "fixture: Highmane sits between Voidwalker and Yeti");
        Check(middle.Card.Power?.DeathrattleTask != null, "fixture: Savannah Highmane has a printed Deathrattle task");
        Core2026Proof.Play(g, p, "ETC_424", middle);
        Check(left.AppliedEnchantments != null && left.AppliedEnchantments.Any(e => e.Card.Id == "ETC_424e")
            && right.AppliedEnchantments != null && right.AppliedEnchantments.Any(e => e.Card.Id == "ETC_424e"),
            "ETC_424 attaches ETC_424e to both adjacent minions");
        Check(middle.AppliedEnchantments == null || !middle.AppliedEnchantments.Any(e => e.Card.Id == "ETC_424e"),
            "ETC_424 leaves the chosen minion without the copied-deathrattle enchantment");
        Core2026Proof.Kill(g, left); // Voidwalker dies: copied Highmane Deathrattle summons two 2/2 Hyenas
        int hyenas1 = p.BoardZone.Count(m => m.Card.Id == "EX1_534t");
        Check(hyenas1 == 2 && p.BoardZone.Where(m => m.Card.Id == "EX1_534t").All(m => m.AttackDamage == 2 && m.Health == 2),
            "ETC_424: when the adjacent Voidwalker dies, the copied Deathrattle summons two 2/2 Hyenas, got " + hyenas1);
        Core2026Proof.Kill(g, middle); // Original Highmane dies: its own Deathrattle also summons two Hyenas
        int hyenas2 = p.BoardZone.Count(m => m.Card.Id == "EX1_534t");
        Check(hyenas2 == 4, "ETC_424 leaves the original Deathrattle intact: Highmane's death summons two more Hyenas (4 total), got " + hyenas2);
        Core2026Proof.Kill(g, right); // Yeti dies: copied Deathrattle summons two more Hyenas
        int hyenas3 = p.BoardZone.Count(m => m.Card.Id == "EX1_534t");
        Check(hyenas3 == 6, "ETC_424: when the other adjacent Yeti dies, its copied Deathrattle summons two more Hyenas (6 total), got " + hyenas3);
    }

    private static void InstrumentSmasher()
    {
        CheckIdentity("ETC_400", 4, 3, 6);
        Check(Cards.FromId("ETC_400").Class == CardClass.DEMONHUNTER, "ETC_400 is a Demon Hunter minion");
        var g = NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_400");
        var other = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(g, other);
        Check(p.Hero.Weapon == null, "ETC_400 does not trigger when a friendly minion dies (no weapon equipped)");
        Core2026Proof.Play(g, p, "CS2_106"); // Fiery War Axe: any class weapon
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "CS2_106", "fixture: Fiery War Axe equipped");
        DestroyEquippedWeapon(g, p);
        Check(p.Hero.Weapon != null, "ETC_400 equips a new weapon after the equipped weapon is destroyed, got none");
        var replaced = p.Hero.Weapon;
        Check(replaced.Card.Type == CardType.WEAPON && replaced.Card.Class == CardClass.DEMONHUNTER && replaced.Card.Collectible,
            "ETC_400 equips a random collectible Demon Hunter weapon, got " + replaced.Card.Id + " class " + replaced.Card.Class);
    }

    private static void Flowrider()
    {
        CheckIdentity("ETC_359", 1, 2, 1);
        Check(Cards.FromId("ETC_359").Class == CardClass.SHAMAN && Cards.FromId("ETC_359").IsRace(Race.NAGA)
            && Cards.FromId("ETC_359")[GameTag.BATTLECRY] == 1, "ETC_359 is a Naga Shaman Battlecry minion");
        var n = NewGame(CardClass.SHAMAN, Deck("CS2_029", "CS2_023", "CS2_025"));
        var a = n.Player1;
        Core2026Proof.Play(n, a, "ETC_359");
        Check(a.Choice == null && a.HandZone.Count == 0, "ETC_359 does not Discover when not Overloaded");

        var g = NewGame(CardClass.SHAMAN, Deck("CS2_029", "CS2_023", "CS2_025"));
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_370"); // Pack the House: Overload (2)
        Core2026Proof.End(g); // own turn ends
        Core2026Proof.End(g); // opponent's turn ends -> own turn 2: Overload locked
        Check(p.OverloadLocked == 2, "fixture: Overload (2) from Pack the House locks 2 Mana Crystals next turn, got " + p.OverloadLocked);
        int handBefore = p.HandZone.Count;
        Core2026Proof.Play(g, p, "ETC_359");
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "ETC_359 while Overloaded offers a three-card Discover from the spells in the deck, count=" + (p.Choice == null ? 0 : p.Choice.Choices.Count));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && (c.Id == "CS2_029" || c.Id == "CS2_023" || c.Id == "CS2_025")),
            "ETC_359 offers only spells from the controller's deck: " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "ETC_359 offers the three distinct deck spells");
        int deckBefore = p.DeckZone.Count;
        var picked = offers[0];
        int pickedBefore = p.HandZone.Count(c => c.Card.Id == picked.Id);
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_359 pick accepted");
        Check(p.Choice == null && p.HandZone.Count == handBefore + 1 && p.HandZone.Count(c => c.Card.Id == picked.Id) == pickedBefore + 1,
            "ETC_359 adds a copy of the discovered spell to hand, hand " + handBefore + " -> " + p.HandZone.Count + " [" +
            string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
        Check(p.DeckZone.Count == deckBefore, "ETC_359 Discover from deck does not remove the card from the deck, deck=" + p.DeckZone.Count);
    }

    private static void Metrognome()
    {
        CheckIdentity("ETC_422", 3, 2, 4);
        Check(Cards.FromId("ETC_422").Class == CardClass.NEUTRAL && Cards.FromId("ETC_422").IsRace(Race.MECHANICAL)
            && Cards.FromId("ETC_422")[(GameTag)2] == 1 && Cards.FromId("ETC_422")[(GameTag)3] == 2,
            "ETC_422 is a Mech with printed script tags {0}=1 and {1}=2");
        var g = NewGame(CardClass.WARRIOR, Deck("CORE_GVG_085", "AV_201", "CS2_182")); // 2-cost, 3-cost, 4-cost cards
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_422");
        Core2026Proof.Play(g, p, "CS2_171"); // 1-Cost card -> draw a 2-Cost card
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CORE_GVG_085",
            "ETC_422 after a 1-Cost card draws a 2-Cost card, hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
        Core2026Proof.Play(g, p, "CS2_171"); // another 1-Cost card: now expects 2-Cost, so no draw
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CORE_GVG_085",
            "ETC_422 ignores a 1-Cost card after the ladder increased to 2-Cost, hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
        Core2026Proof.Play(g, p, "CORE_GVG_085"); // 2-Cost card -> draw a 3-Cost card
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == "AV_201") == 1,
            "ETC_422 after a 2-Cost card draws a 3-Cost card, hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
        Core2026Proof.Play(g, p, "AV_201"); // 3-Cost card -> draw a 4-Cost card
        Check(p.HandZone.Count == 3 && p.HandZone.Count(c => c.Card.Id == "CS2_182") == 1,
            "ETC_422 after a 3-Cost card draws a 4-Cost card, hand=" + p.HandZone.Count + " [" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
    }

    private static void MoshPit()
    {
        var card = Cards.FromId("ETC_533");
        Check(card.Name == "Mosh Pit" && card.Type == CardType.LOCATION && card.Class == CardClass.DEATHKNIGHT
            && card.Cost == 2 && card.Health == 2 && (int)card.Set == 1809 && card.Collectible
            && card[(GameTag)4058] == 1, "ETC_533 is a 2-mana 2-Durability Death Knight Location with CORPSE_SPENDER");
        var g = NewGame(CardClass.WARRIOR, enableCorpses: true);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_533");
        var loc = p.BoardZone.GetLocations().SingleOrDefault(l => l.Card.Id == "ETC_533");
        Check(loc != null && loc.Zone == p.BoardZone, "ETC_533 Mosh Pit enters play as a Location, got " + (loc == null ? "none" : loc.Card.Id));
        var ally = Core2026Proof.Summon(p, "CS2_182");
        Check(!HasActivateOption(p, loc), "Mosh Pit cannot be activated with 0 Corpses (spend 3 required)");
        for (int i = 0; i < 3; i++)
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_171"));
        Check(CorpseRules.Available(p) == 3, "fixture: three friendly minions died -> 3 Corpses available, got " + CorpseRules.Available(p));
        Check(HasActivateOption(p, loc), "Mosh Pit is activatable with 3 Corpses and a friendly minion");
        ActivateLocation(g, p, loc, ally);
        Check(CorpseRules.Available(p) == 0, "Mosh Pit activation spends 3 Corpses, remaining=" + CorpseRules.Available(p));
        Check(ally[GameTag.REBORN] == 1 && ally[GameTag.HAS_BEEN_REBORN] == 0,
            "Mosh Pit gives the friendly minion Reborn (REBORN=1, HAS_BEEN_REBORN=0), tags=" + ally[GameTag.REBORN] + "/" + ally[GameTag.HAS_BEEN_REBORN]);
        Check(loc.Zone == p.BoardZone && loc.Durability == 1 && !HasActivateOption(p, loc),
            "Mosh Pit has 1 Durability left and is on cooldown after the first use, durability=" + loc.Durability +
            " cd=" + loc[GameTag.LOCATION_ACTION_COOLDOWN]);
        Core2026Proof.Kill(g, ally);
        var reborn = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Check(reborn != null && reborn != ally && reborn.AttackDamage == 4 && reborn.Health == 1,
            "the Reborn Yeti returns to the board as a new 4/1 minion, got " +
            (reborn == null ? "none" : (reborn == ally ? "same entity " : "new entity ") + reborn.AttackDamage + "/" + reborn.Health));
    }

    // ---------------------------------------------------------------- ROUND 13

    private static void ConcertPromoDrake()
    {
        CheckIdentity("ETC_099", 8, 8, 8);
        Check(Cards.FromId("ETC_099").Class == CardClass.NEUTRAL && Cards.FromId("ETC_099").IsRace(Race.DRAGON)
            && Cards.FromId("ETC_099")[GameTag.TRADEABLE] == 1 && Cards.FromId("ETC_099")[(GameTag)2820] == 1,
            "ETC_099 is a Tradeable Finale Dragon");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        var enemy = Core2026Proof.Summon(q, "CS2_182");
        var own = Core2026Proof.Summon(p, "CS2_065");
        var drake = Core2026Proof.Add(p, "ETC_099");
        p.BaseMana = 10;
        p.UsedMana = 2; // RemainingMana 8 == Cost 8 -> Finale active
        p.TemporaryMana = 0;
        var finalTasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == drake.Id).ToArray();
        Check(finalTasks.Length >= 1 && finalTasks.All(t => t.Target?.Id == enemy.Id),
            "ETC_099 in Finale mode offers only the enemy minion as target (not friendly minions/heroes), tasks=" +
            finalTasks.Length + " targets=" + string.Join(",", finalTasks.Select(t => t.Target == null ? "null" : t.Target.Card.Id).Distinct()));
        Check(g.Process(finalTasks[0]), "ETC_099 Finale play accepted");
        Check(enemy.Zone == q.GraveyardZone, "ETC_099 Finale destroys the targeted enemy minion, zone=" + enemy.Zone);
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_099" && m.AttackDamage == 8 && m.Health == 8), "ETC_099 enters play as an 8/8");
        Check(own.Zone == p.BoardZone && q.Hero.Damage == 0, "ETC_099 leaves the controller's minion and enemy hero untouched");

        var h = NewGame(CardClass.WARRIOR);
        var a = h.Player1;
        var b = a.Opponent;
        var still = Core2026Proof.Summon(b, "CS2_182");
        var drake2 = Core2026Proof.Add(a, "ETC_099");
        a.BaseMana = 10;
        a.UsedMana = 0; // RemainingMana 10 > Cost 8 -> Finale inactive
        a.TemporaryMana = 0;
        var plainTasks = a.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == drake2.Id).ToArray();
        Check(plainTasks.Length >= 1 && plainTasks.All(t => t.Target == null),
            "ETC_099 without Finale is offered only as untargeted plays, tasks=" + plainTasks.Length +
            " targets=" + string.Join(",", plainTasks.Select(t => t.Target == null ? "null" : t.Target.Card.Id).Distinct()));
        Check(h.Process(plainTasks[0]), "ETC_099 non-Finale play accepted");
        Check(still.Zone == b.BoardZone && still.Damage == 0, "ETC_099 without Finale does not destroy the enemy minion, zone=" + still.Zone);
        Check(a.BoardZone.Any(m => m.Card.Id == "ETC_099" && m.AttackDamage == 8 && m.Health == 8), "ETC_099 enters play as a vanilla 8/8 without Finale");
    }

    private static void HardcoreCultist()
    {
        CheckIdentity("ETC_209", 3, 2, 1);
        Check(Cards.FromId("ETC_209").Class == CardClass.DEATHKNIGHT && Cards.FromId("ETC_209").IsRace(Race.UNDEAD)
            && Cards.FromId("ETC_209")[(GameTag)2820] == 1, "ETC_209 is an Undead Finale minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        var enemyMinion = Core2026Proof.Summon(q, "CS2_182");
        var ownMinion = Core2026Proof.Summon(p, "CS2_182");
        var cult = Core2026Proof.Add(p, "ETC_209");
        p.BaseMana = 10;
        p.UsedMana = 0; // RemainingMana 10 > Cost 3 -> non-Finale, target required
        p.TemporaryMana = 0;
        var targeted = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cult.Id).ToArray();
        var targetIds = targeted.Where(t => t.Target != null).Select(t => t.Target.Id).Distinct().ToArray();
        Check(targeted.Length >= 4 && targeted.All(t => t.Target != null) && targetIds.Length == 4,
            "ETC_209 without Finale offers targeted plays for any character (4 distinct targets), tasks=" + targeted.Length + " targets=" + targetIds.Length);
        Check(targetIds.Contains(q.Hero.Id) && targetIds.Contains(enemyMinion.Id)
            && targetIds.Contains(ownMinion.Id) && targetIds.Contains(p.Hero.Id),
            "ETC_209 non-Finale target options include both heroes and minions on either side");
        var pick = targeted.First(t => t.Target?.Id == enemyMinion.Id);
        Check(g.Process(pick), "ETC_209 non-Finale play accepted");
        Check(enemyMinion.Damage == 2 && enemyMinion.Zone == q.BoardZone, "ETC_209 non-Finale deals 2 damage to the chosen character only, enemy Yeti Damage=" + enemyMinion.Damage);
        Check(q.Hero.Damage == 0 && ownMinion.Damage == 0 && p.Hero.Damage == 0, "ETC_209 non-Finale leaves all other characters undamaged");
        Check(p.BoardZone.Any(m => m.Card.Id == "ETC_209" && m.AttackDamage == 2 && m.Health == 1), "ETC_209 enters play as a 2/1");

        var h = NewGame(CardClass.WARRIOR);
        var a = h.Player1;
        var b = a.Opponent;
        var yeti = Core2026Proof.Summon(b, "CS2_182"); // 4/5
        var voidwalker = Core2026Proof.Summon(b, "CS2_065"); // 1/3
        var own = Core2026Proof.Summon(a, "CS2_182");
        var cult2 = Core2026Proof.Add(a, "ETC_209");
        a.BaseMana = 10;
        a.UsedMana = 7; // RemainingMana 3 == Cost 3 -> Finale active, no target
        a.TemporaryMana = 0;
        var finaleTasks = a.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cult2.Id).ToArray();
        Check(finaleTasks.Length >= 1 && finaleTasks.All(t => t.Target == null),
            "ETC_209 in Finale mode is offered only as untargeted plays, tasks=" + finaleTasks.Length +
            " targets=" + string.Join(",", finaleTasks.Select(t => t.Target == null ? "null" : t.Target.Card.Id).Distinct()));
        Check(h.Process(finaleTasks[0]), "ETC_209 Finale play accepted");
        Check(b.Hero.Damage == 2 && yeti.Damage == 2 && voidwalker.Damage == 2,
            "ETC_209 Finale deals 2 damage to all enemies: enemy hero " + b.Hero.Damage + ", Yeti " + yeti.Damage + ", Voidwalker " + voidwalker.Damage);
        Check(a.Hero.Damage == 0 && own.Damage == 0, "ETC_209 Finale leaves friendly characters undamaged (own hero " + a.Hero.Damage + ", Yeti " + own.Damage + ")");
    }

    private static void ToughCrowd()
    {
        var card = Cards.FromId("JAM_020");
        Check(card.Name == "Tough Crowd" && card.Type == CardType.MINION && card.Cost == 3 && card.ATK == 2 && card.Health == 1
            && (int)card.Set == 1809 && card.Collectible && card.IsRace(Race.DEMON) && card[GameTag.OUTCAST] == 1
            && card[GameTag.MULTIPLE_CLASSES] != 0, "JAM_020 is an Outcast dual-class Demon minion");
        var g = NewGame(CardClass.ROGUE);
        var p = g.Player1;
        var q = p.Opponent;
        var enemy = Core2026Proof.Summon(q, "CS2_182");
        var crowd = Core2026Proof.Add(p, "JAM_020");
        Check(SabberStoneCore.Actions.OutcastRules.AtEdge(crowd), "fixture: Tough Crowd is at the hand edge (Outcast active)");
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var edgeTasks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == crowd.Id).ToArray();
        Check(edgeTasks.Length >= 1 && edgeTasks.All(t => t.Target?.Id == enemy.Id), "JAM_020 at the hand edge is offered only targeting the enemy minion, tasks=" + edgeTasks.Length);
        Check(g.Process(edgeTasks[0]), "JAM_020 Outcast play accepted");
        Check(enemy.Zone == q.HandZone && q.HandZone.Any(h => h.Id == enemy.Id), "JAM_020 Outcast returns the targeted enemy minion to its owner's hand, zone=" + enemy.Zone);
        Check(p.BoardZone.Any(m => m.Card.Id == "JAM_020" && m.AttackDamage == 2 && m.Health == 1), "JAM_020 enters play as a 2/1 after returning the minion");

        var h = NewGame(CardClass.ROGUE);
        var a = h.Player1;
        var b = a.Opponent;
        var enemy2 = Core2026Proof.Summon(b, "CS2_182");
        ToHand(a, "CS2_182");
        var crowd2 = Core2026Proof.Add(a, "JAM_020");
        ToHand(a, "CS2_029");
        Check(!SabberStoneCore.Actions.OutcastRules.AtEdge(crowd2),
            "fixture: Tough Crowd sits in the middle of the hand (Outcast inactive), pos=" + crowd2.ZonePosition);
        a.BaseMana = 10;
        a.UsedMana = 0;
        a.TemporaryMana = 0;
        var midTasks = a.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == crowd2.Id).ToArray();
        Check(midTasks.Length >= 1 && midTasks.All(t => t.Target == null),
            "JAM_020 without Outcast is offered only as untargeted plays, tasks=" + midTasks.Length);
        Check(h.Process(midTasks[0]), "JAM_020 non-Outcast play accepted");
        Check(enemy2.Zone == b.BoardZone && b.HandZone.Count == 0,
            "JAM_020 without Outcast does not bounce the enemy minion or add to the opponent's hand, zone=" + enemy2.Zone + " oppHand=" + b.HandZone.Count);
        Check(a.BoardZone.Any(m => m.Card.Id == "JAM_020"), "JAM_020 enters play as a vanilla 2/1 without Outcast");
    }

    private static void Boneshredder()
    {
        CheckIdentity("ETC_428", 5, 5, 4);
        Check(Cards.FromId("ETC_428").Class == CardClass.DEATHKNIGHT && Cards.FromId("ETC_428").IsRace(Race.UNDEAD)
            && Cards.FromId("ETC_428")[GameTag.BATTLECRY] == 1 && Cards.FromId("ETC_428")[(GameTag)4058] == 1,
            "ETC_428 is an Undead Battlecry minion with CORPSE_SPENDER");
        Check(Cards.FromId("ETC_428e").Implemented && !Cards.FromId("ETC_428e").Collectible, "ETC_428e Shredding registered");
        var g = NewGame(CardClass.WARRIOR, enableCorpses: true);
        var p = g.Player1;
        var highmane = Core2026Proof.Summon(p, "EX1_534");
        Core2026Proof.Kill(g, highmane); // Highmane's own Deathrattle summons two Hyenas; 1 Corpse
        for (int i = 0; i < 4; i++)
            Core2026Proof.Kill(g, Core2026Proof.Summon(p, "CS2_171"));
        Check(CorpseRules.Available(p) == 5, "fixture: Highmane + four Boars died -> 5 Corpses, got " + CorpseRules.Available(p));
        Check(p.BoardZone.Count(m => m.Card.Id == "EX1_534t") == 2, "fixture: Highmane's own Deathrattle summoned two Hyenas, got " + p.BoardZone.Count(m => m.Card.Id == "EX1_534t"));
        Core2026Proof.Play(g, p, "ETC_428");
        var shredder = p.BoardZone.Single(m => m.Card.Id == "ETC_428");
        Check(CorpseRules.Available(p) == 0, "ETC_428 spends 5 Corpses, remaining=" + CorpseRules.Available(p));
        Check(p.BoardZone.Count(m => m.Card.Id == "EX1_534t") == 4,
            "ETC_428 triggers the copied Highmane Deathrattle immediately: two more Hyenas (4 total), got " + p.BoardZone.Count(m => m.Card.Id == "EX1_534t"));
        Check(shredder.AppliedEnchantments != null && shredder.AppliedEnchantments.Any(e => e.Card.Id == "ETC_428e"),
            "ETC_428 gains the ETC_428e Shredding enchantment holding the copied Deathrattle");
        Core2026Proof.Kill(g, shredder);
        Check(p.BoardZone.Count(m => m.Card.Id == "EX1_534t") == 6,
            "ETC_428's gained Deathrattle triggers on its own death: two more Hyenas (6 total), got " + p.BoardZone.Count(m => m.Card.Id == "EX1_534t"));

        var h = NewGame(CardClass.WARRIOR, enableCorpses: true);
        var q = h.Player1;
        var hm = Core2026Proof.Summon(q, "EX1_534");
        Core2026Proof.Kill(h, hm);
        Check(CorpseRules.Available(q) == 1, "fixture: only 1 Corpse is available, got " + CorpseRules.Available(q));
        Core2026Proof.Play(h, q, "ETC_428");
        var shred2 = q.BoardZone.Single(m => m.Card.Id == "ETC_428");
        Check(CorpseRules.Available(q) == 1 && q.BoardZone.Count(m => m.Card.Id == "EX1_534t") == 2
            && (shred2.AppliedEnchantments == null || !shred2.AppliedEnchantments.Any(e => e.Card.Id == "ETC_428e")),
            "ETC_428 with fewer than 5 Corpses does nothing: Corpses=" + CorpseRules.Available(q) +
            " Hyenas=" + q.BoardZone.Count(m => m.Card.Id == "EX1_534t"));
    }

    private static void KangorDancingKing()
    {
        CheckIdentity("ETC_329", 5, 3, 3);
        Check(Cards.FromId("ETC_329").Class == CardClass.PALADIN && Cards.FromId("ETC_329").LifeSteal
            && Cards.FromId("ETC_329")[GameTag.DEATHRATTLE] == 1, "ETC_329 is a Lifesteal Paladin Deathrattle minion");
        var g = NewGame(CardClass.PALADIN);
        var p = g.Player1;
        var handYeti = (Minion)ToHand(p, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_329");
        var kangor = p.BoardZone.Single(m => m.Card.Id == "ETC_329");
        Check(handYeti.Zone == p.HandZone, "fixture: Yeti is in hand while Kangor is on the board");
        Core2026Proof.Kill(g, kangor);
        Check(kangor.Zone != p.BoardZone, "fixture: Kangor died");
        Check(handYeti.Zone == p.BoardZone && p.BoardZone.Contains(handYeti),
            "ETC_329 swaps the hand minion onto the board, got Yeti zone " + handYeti.Zone);
        Check(handYeti[GameTag.LIFESTEAL] == 1 && handYeti.AppliedEnchantments != null
            && handYeti.AppliedEnchantments.Any(e => e.Card.Id == "TTN_719e7"),
            "ETC_329 gives the summoned minion Lifesteal, tag=" + handYeti[GameTag.LIFESTEAL]);
        Check(p.HandZone.Count(h => h.Card.Id == "ETC_329") == 1,
            "ETC_329 returns to the controller's hand to complete the swap, hand=[" + string.Join(",", p.HandZone.Select(h => h.Card.Id)) + "]");
        var returned = p.HandZone.Single(h => h.Card.Id == "ETC_329");
        Check(returned.Controller == p && returned is Minion, "the returned Kangor is a minion card owned by the controller");

        var h = NewGame(CardClass.PALADIN);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_329");
        var kangor2 = q.BoardZone.Single(m => m.Card.Id == "ETC_329");
        Core2026Proof.Kill(h, kangor2);
        Check(q.HandZone.Count == 0 && q.BoardZone.Count == 0,
            "ETC_329 with no minion in hand does not swap or return to hand, hand=" + q.HandZone.Count + " board=" + q.BoardZone.Count);
    }

    // ---------------------------------------------------------------- ROUND 15

    private static void FreeSpirit()
    {
        CheckIdentity("ETC_382", 1, 1, 2);
        Check(Cards.FromId("ETC_382").Class == CardClass.DRUID && Cards.FromId("ETC_382").IsRace(Race.BEAST)
            && Cards.FromId("ETC_382")[GameTag.BATTLECRY] == 1 && Cards.FromId("ETC_382")[GameTag.DEATHRATTLE] == 1,
            "ETC_382 is a Druid Beast with Battlecry and Deathrattle");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        UseHeroPower(g, p);
        Check(p.Hero.Armor == 1, "fixture: base Shapeshift grants 1 Armor, got " + p.Hero.Armor);
        Core2026Proof.Play(g, p, "ETC_382");
        ChooseOneProof.PlayOption(g, p, "JAM_026", 1); // refresh hero power
        Check(!p.Hero.HeroPower.IsExhausted, "fixture: Popular Pixie refreshed the hero power");
        UseHeroPower(g, p);
        Check(p.Hero.Armor == 3, "Free Spirit's Battlecry adds 1 Armor to the hero power: Shapeshift grants 2 Armor (total 3), got " + p.Hero.Armor);
        var spirit = p.BoardZone.Single(m => m.Card.Id == "ETC_382");
        Core2026Proof.Kill(g, spirit);
        ChooseOneProof.PlayOption(g, p, "JAM_026", 1); // refresh hero power again
        Check(!p.Hero.HeroPower.IsExhausted, "fixture: second Popular Pixie refreshed the hero power");
        UseHeroPower(g, p);
        Check(p.Hero.Armor == 6, "Free Spirit's Deathrattle adds another 1 Armor: Shapeshift now grants 3 Armor (total 6), got " + p.Hero.Armor);
    }

    private static void GroovyCat()
    {
        CheckIdentity("ETC_385", 2, 2, 1);
        Check(Cards.FromId("ETC_385").Class == CardClass.DRUID && Cards.FromId("ETC_385").IsRace(Race.BEAST)
            && Cards.FromId("ETC_385")[GameTag.BATTLECRY] == 1 && Cards.FromId("ETC_385")[GameTag.DEATHRATTLE] == 1,
            "ETC_385 is a Druid Beast with Battlecry and Deathrattle");
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_385");
        UseHeroPower(g, p);
        Check(p.Hero.AttackDamage == 2, "Groovy Cat's Battlecry makes Shapeshift grant +1 more Attack: hero Attack = 2, got " + p.Hero.AttackDamage);
        var cat = p.BoardZone.Single(m => m.Card.Id == "ETC_385");
        Core2026Proof.Kill(g, cat);
        ChooseOneProof.PlayOption(g, p, "JAM_026", 1);
        Check(!p.Hero.HeroPower.IsExhausted, "fixture: Popular Pixie refreshed the hero power");
        int before = p.Hero.AttackDamage;
        UseHeroPower(g, p);
        Check(before == 2 && p.Hero.AttackDamage == 5, "Groovy Cat's Deathrattle adds another +1 Attack: second Shapeshift grants +3 Attack (2 -> 5), got " + p.Hero.AttackDamage);
    }

    private static void FelstringHarp()
    {
        CheckIdentity("ETC_084", 1, 0, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_084");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.WARLOCK && card.Cost == 1 && card.ATK == 0 && card.Health == 3,
            "ETC_084 is a 1-mana 0/3 Warlock weapon");
        var g = NewGame(CardClass.WARLOCK);
        var p = g.Player1;
        var q = p.Opponent;
        p.Hero.Damage = 5; // Health 25
        Core2026Proof.Play(g, p, "ETC_084");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "ETC_084", "fixture: Felstring Harp equipped (0/3)");
        Core2026Proof.Play(g, p, "ETC_069"); // Crescendo: 1 Fatigue damage to own hero, which would be taken
        Check(p.Hero.Health == 27 && p.Hero.Damage == 3,
            "ETC_084 replaces the 1 Fatigue damage on your turn with restoring 2 Health (25 -> 27), got Health " + p.Hero.Health + " Damage " + p.Hero.Damage);
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Damage == 1 && p.Hero.Weapon.Durability == 2,
            "ETC_084 loses 1 Durability when it replaces damage (3 -> 2), Damage=" + (p.Hero.Weapon == null ? -1 : p.Hero.Weapon.Damage));
        Core2026Proof.End(g); // opponent's turn
        Core2026Proof.Play(g, q, "ETC_069"); // opponent's Crescendo deals 1 to our hero: not replaced (not our turn)
        Check(p.Hero.Health == 26 && p.Hero.Damage == 4,
            "ETC_084 does not replace damage on the opponent's turn: hero takes 1 (27 -> 26), got Health " + p.Hero.Health + " Damage " + p.Hero.Damage);
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Damage == 1,
            "ETC_084 durability is unchanged on the opponent's turn, Damage=" + (p.Hero.Weapon == null ? -1 : p.Hero.Weapon.Damage));
    }

    private static void Hipster()
    {
        CheckIdentity("ETC_103", 2, 1, 3);
        Check(Cards.FromId("ETC_103").Class == CardClass.NEUTRAL && Cards.FromId("ETC_103")[GameTag.BATTLECRY] == 1,
            "ETC_103 is a Neutral Battlecry minion");
        var g = NewGame(CardClass.WARRIOR, Deck("CS2_182"), Deck("CS2_029")); // opponent is Mage with a deck of only Fireball
        var p = g.Player1;
        var q = p.Opponent;
        Check(q.HeroClass == CardClass.MAGE && q.DeckZone.All(c => c.Card.Id == "CS2_029"),
            "fixture: opponent is a Mage whose deck contains only Fireball");
        Core2026Proof.Play(g, p, "ETC_103");
        Check(p.Choice != null && p.Choice.Choices.Count == 3,
            "ETC_103 offers a three-card Discover, count=" + (p.Choice == null ? 0 : p.Choice.Choices.Count));
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE),
            "ETC_103 offers only Mage spells (the opponent's class): " + string.Join(",", offers.Select(c => c.Id + ":" + c.Class)));
        Check(offers.All(c => !c.IsSameCardAs(Cards.FromId("CS2_029"))) && offers.Select(c => c.Id).Distinct().Count() == 3,
            "ETC_103 excludes spells in the opponent's deck (Fireball) and offers 3 distinct spells: " + string.Join(",", offers.Select(c => c.Id)));
        var picked = offers[0];
        Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "ETC_103 pick accepted");
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone[0].Card.Id == picked.Id,
            "ETC_103 adds the discovered Mage spell to hand, hand=[" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + "]");
    }

    // ---------------------------------------------------------------- ROUND 17

    private static void UnpopularHasBeen()
    {
        CheckIdentity("ETC_349", 6, 5, 5);
        Check(Cards.FromId("ETC_349").Class == CardClass.NEUTRAL && Cards.FromId("ETC_349").IsRace(Race.UNDEAD)
            && Cards.FromId("ETC_349")[GameTag.DEATHRATTLE] == 1, "ETC_349 is a Neutral Undead Deathrattle minion");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var hasBeen = Core2026Proof.Summon(p, "ETC_349");
        Core2026Proof.Kill(g, hasBeen);
        var summoned = p.BoardZone.SingleOrDefault();
        Check(p.BoardZone.Count == 1 && summoned != null,
            "ETC_349's Deathrattle summons one minion, board=" + p.BoardZone.Count + " [" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + "]");
        Check(summoned != null && summoned.Card.Cost == 5 && summoned.Card.Type == CardType.MINION,
            "ETC_349 summons a 5-Cost minion, got " + (summoned == null ? "none" : summoned.Card.Id + " cost " + summoned.Card.Cost));
        Check(summoned != null && g.OfflinePools.Past.Any(m => m.CardId == summoned.Card.Id),
            "ETC_349's summoned minion comes from the Past pool, got " + (summoned == null ? "none" : summoned.Card.Id));
    }

    private static void KodohideDrumkit()
    {
        CheckIdentity("ETC_520", 4, 3, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_520");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.WARRIOR && card.Cost == 4 && card.ATK == 3 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_520 is a 4-mana 3/2 Warrior weapon with base @ = 1");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var ally = Core2026Proof.Summon(p, "CS2_182");
        var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(g, p, "ETC_520");
        DestroyEquippedWeapon(g, p);
        Check(ally.Zone == p.BoardZone && ally.Damage == 1 && enemy.Zone == p.Opponent.BoardZone && enemy.Damage == 1,
            "ETC_520 Deathrattle deals 1 damage to all minions without improvement, got friendly " + ally.Damage + " enemy " + enemy.Damage);

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        var opp = q.Opponent;
        var ally2 = Core2026Proof.Summon(q, "CS2_182");
        var enemy2 = Core2026Proof.Summon(opp, "CS2_182");
        Core2026Proof.Play(h, q, "ETC_520");
        // Armor gains in real play run inside the task queue (ArmorTask); frame them as one event so enqueued ARMOR
        // triggers are flushed before the weapon is destroyed.
        h.TaskQueue.StartEvent();
        new ArmorTask(1).Process(h, q, q.Hero, null, new TaskStack());
        new ArmorTask(1).Process(h, q, q.Hero, null, new TaskStack());
        new ArmorTask(5).Process(h, opp, opp.Hero, null, new TaskStack());
        h.ProcessTasks();
        h.TaskQueue.EndEvent();
        Check(q.Hero.Armor == 2 && opp.Hero.Armor == 5,
            "fixture: controller gained 2 Armor in two events, opponent gained 5, got " + q.Hero.Armor + "/" + opp.Hero.Armor);
        DestroyEquippedWeapon(h, q);
        Check(ally2.Damage == 3 && enemy2.Damage == 3,
            "ETC_520 improved by two controller Armor gains deals 3 damage to all minions (opponent Armor ignored), got friendly " + ally2.Damage + " enemy " + enemy2.Damage);
    }

    private static void Manastorm()
    {
        CheckIdentity("ETC_395", 9, 8, 8);
        Check(Cards.FromId("ETC_395").Class == CardClass.MAGE && Cards.FromId("ETC_395")[GameTag.BATTLECRY] == 1,
            "ETC_395 is a Mage Battlecry minion");
        Check(Cards.FromId("ETC_395e").Implemented && !Cards.FromId("ETC_395e").Collectible,
            "ETC_395e Millhouse in the House! registered");
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var fireball = ToHand(p, "CS2_029");
        var intellect = ToHand(p, "CS2_023");
        var explosion = ToHand(p, "CS2_025");
        var yeti = ToHand(p, "CS2_182");
        Check(fireball.Cost == 4 && intellect.Cost == 3 && explosion.Cost == 2 && yeti.Cost == 4,
            "fixture: spells cost 4/3/2 and Yeti costs 4, got " + fireball.Cost + "/" + intellect.Cost + "/" + explosion.Cost + "/" + yeti.Cost);
        Core2026Proof.Play(g, p, "ETC_395");
        Check(fireball.Cost == 0 && intellect.Cost == 0 && explosion.Cost == 0,
            "ETC_395 sets all spells in hand to cost (0), got " + fireball.Cost + "/" + intellect.Cost + "/" + explosion.Cost);
        Check(yeti.Cost == 4, "ETC_395 leaves minions' costs unchanged, Yeti cost=" + yeti.Cost);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var playInt = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == intellect.Id);
        Check(playInt != null && g.Process(playInt), "cast discounted Arcane Intellect");
        Check(p.UsedMana == 0, "the discounted Arcane Intellect costs 0 Mana, UsedMana=" + p.UsedMana);
        Check(fireball.Cost == 1 && explosion.Cost == 1,
            "after casting one discounted spell the others cost (1) more, got Fireball " + fireball.Cost + " / Arcane Explosion " + explosion.Cost);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var playExp = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == explosion.Id);
        Check(playExp != null && g.Process(playExp), "cast discounted Arcane Explosion");
        Check(p.UsedMana == 1, "the second discounted spell costs 1 Mana, UsedMana=" + p.UsedMana);
        Check(fireball.Cost == 2, "after casting a second discounted spell the remaining one costs (2), got Fireball cost " + fireball.Cost);
    }

    // ---------------------------------------------------------------- ROUND 19

    private static void ArcaniteRipper()
    {
        CheckIdentity("ETC_423", 3, 3, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_423");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.DEATHKNIGHT && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_423 is a 3-mana 3/2 Death Knight weapon with base @ = 1");
        CheckToken("ETC_423t", 1, 1, 1);
        Check(Cards.FromId("ETC_423t").IsRace(Race.UNDEAD) && Cards.FromId("ETC_423t").LifeSteal,
            "ETC_423t Blighthead is a 1/1 Lifesteal Undead token");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        Core2026Proof.Play(g, p, "ETC_423");
        DestroyEquippedWeapon(g, p);
        var baseToken = p.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_423t");
        Check(baseToken != null && baseToken.AttackDamage == 1 && baseToken.Health == 1 && baseToken.IsRace(Race.UNDEAD) && baseToken[GameTag.LIFESTEAL] == 1,
            "ETC_423 Deathrattle summons a 1/1 Lifesteal Undead without improvement, got " +
            (baseToken == null ? "none" : baseToken.Card.Id + " " + baseToken.AttackDamage + "/" + baseToken.Health + " lifesteal=" + baseToken[GameTag.LIFESTEAL]));

        var h = NewGame(CardClass.WARRIOR);
        var q = h.Player1;
        Core2026Proof.Play(h, q, "ETC_423");
        var enemy = Core2026Proof.Summon(q.Opponent, "CS2_182"); // 4/5 Yeti
        HeroAttack(h, q, enemy); // hero deals 3, takes 4 on own turn; weapon loses 1 Durability
        Check(q.Hero.Damage == 4 && enemy.Damage == 3,
            "fixture: hero attacked the Yeti and took 4 combat damage (hero Damage=" + q.Hero.Damage + ", Yeti Damage=" + enemy.Damage + ")");
        Check(q.Hero.Weapon != null && q.Hero.Weapon.Damage == 1,
            "fixture: Arcanite Ripper lost 1 Durability from the attack, Damage=" + (q.Hero.Weapon == null ? -1 : q.Hero.Weapon.Damage));
        Core2026Proof.Play(h, q, "ETC_369", q.Hero); // Restore 8 Health: heals 4 to full
        Check(q.Hero.Health == 30, "fixture: ETC_369 healed the hero's 4 missing Health to 30, got " + q.Hero.Health);
        DestroyEquippedWeapon(h, q);
        var token = q.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_423t");
        Check(token != null && token.AttackDamage == 3 && token.Health == 3,
            "ETC_423 improved by one Health loss and one Health gain on your turn summons a 3/3 Blighthead, got " +
            (token == null ? "none" : token.AttackDamage + "/" + token.Health));
        Check(token != null && token.IsRace(Race.UNDEAD) && token[GameTag.LIFESTEAL] == 1,
            "the improved Blighthead is an Undead with Lifesteal, lifesteal=" + (token == null ? -1 : token[GameTag.LIFESTEAL]));

        var z = NewGame(CardClass.WARRIOR);
        var a = z.Player1;
        var b = a.Opponent;
        Core2026Proof.Play(z, a, "ETC_423");
        Core2026Proof.End(z); // opponent's turn
        Core2026Proof.Play(z, b, "ETC_069"); // opponent fatigue 1 and deals 1 to our hero
        Check(a.Hero.Damage == 1, "fixture: our hero took 1 damage on the opponent's turn, got " + a.Hero.Damage);
        Core2026Proof.End(z); // back to our turn
        DestroyEquippedWeapon(z, a);
        var token2 = a.BoardZone.SingleOrDefault(m => m.Card.Id == "ETC_423t");
        Check(token2 != null && token2.AttackDamage == 1 && token2.Health == 1,
            "ETC_423 ignores Health changes on the opponent's turn: still a 1/1 Blighthead, got " +
            (token2 == null ? "none" : token2.AttackDamage + "/" + token2.Health));
    }

    private static void JazzBass()
    {
        CheckIdentity("ETC_813", 3, 3, 0, CardType.WEAPON);
        var card = Cards.FromId("ETC_813");
        Check(card.Type == CardType.WEAPON && card.Class == CardClass.SHAMAN && card.Cost == 3 && card.ATK == 3 && card.Health == 2 && card[(GameTag)2] == 1,
            "ETC_813 is a 3-mana 3/2 Shaman weapon with base @ = 1");
        Check(Cards.FromId("ETC_813e").Implemented && !Cards.FromId("ETC_813e").Collectible, "ETC_813e Electric Slide registered");
        var g = NewGame(CardClass.SHAMAN);
        var p = g.Player1;
        var fireball = ToHand(p, "CS2_029");
        var intellect = ToHand(p, "CS2_023");
        Check(fireball.Cost == 4 && intellect.Cost == 3, "fixture: Fireball costs 4 and Arcane Intellect costs 3, got " + fireball.Cost + "/" + intellect.Cost);
        Core2026Proof.Play(g, p, "ETC_813");
        Check(fireball.Cost == 4 && intellect.Cost == 3, "ETC_813 gives no discount while equipped, got " + fireball.Cost + "/" + intellect.Cost);
        DestroyEquippedWeapon(g, p);
        Check(fireball.Cost == 3 && intellect.Cost == 2,
            "ETC_813 Deathrattle reduces the next spell's cost by (1): Fireball 4 -> 3, Arcane Intellect 3 -> 2, got " + fireball.Cost + "/" + intellect.Cost);
        p.BaseMana = 10;
        p.UsedMana = 0;
        p.TemporaryMana = 0;
        var cast = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == p.Opponent.Hero.Id);
        Check(cast != null && g.Process(cast), "cast discounted Fireball at the enemy hero");
        Check(p.UsedMana == 3, "the discounted Fireball costs 3 Mana, UsedMana=" + p.UsedMana);
        Check(intellect.Cost == 3, "the next-spell discount is consumed by the Fireball: Arcane Intellect costs 3 again, got " + intellect.Cost);

        var h = NewGame(CardClass.SHAMAN);
        var q = h.Player1;
        var fb2 = ToHand(q, "CS2_029");
        var int2 = ToHand(q, "CS2_023");
        Core2026Proof.Play(h, q, "ETC_813");
        Check(q.Hero.Weapon != null && q.Hero.Weapon.Card.Id == "ETC_813" && q.Hero.Weapon.ActivatedTrigger != null,
            "fixture: Jazz Bass equipped with an activated trigger, weapon=" + (q.Hero.Weapon == null ? "none" : q.Hero.Weapon.Card.Id));
        var victim = Core2026Proof.Summon(q, "CS2_171"); // Boar to transform into Ragnaros
        Core2026Proof.Play(h, q, "ETC_362", victim); // JIVE, INSECT!: Overload (2) while equipped -> improves by 1
        h.ProcessTasks(); // flush the OVERLOAD trigger task enqueued after the spell's OverloadBlock
        Check(q.OverloadOwed == 2, "fixture: JIVE, INSECT! queued Overload (2), got " + q.OverloadOwed);
        Check(q.Hero.Weapon != null && q.Hero.Weapon.Card.Id == "ETC_813" && q.Hero.Weapon.ActivatedTrigger != null,
            "fixture: Jazz Bass still equipped with its trigger after JIVE, INSECT!, weapon=" + (q.Hero.Weapon == null ? "none" : q.Hero.Weapon.Card.Id));
        DestroyEquippedWeapon(h, q);
        int marks = q.AppliedEnchantments?.Count(e => e.Card.Id == "ETC_813e") ?? -1;
        Check(fb2.Cost == 2 && int2.Cost == 1,
            "ETC_813 improved by one Overload event attaches two discount auras (marks=" + marks + "): Fireball 4 -> 2, Arcane Intellect 3 -> 1, got " + fb2.Cost + "/" + int2.Cost);
        q.BaseMana = 10;
        q.UsedMana = 0;
        q.TemporaryMana = 0;
        var cast2 = q.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fb2.Id && t.Target?.Id == q.Opponent.Hero.Id);
        Check(cast2 != null && h.Process(cast2), "cast twice-discounted Fireball at the enemy hero");
        Check(q.UsedMana == 2, "the twice-discounted Fireball costs 2 Mana, UsedMana=" + q.UsedMana);
        Check(int2.Cost == 3, "both discount auras are consumed by the Fireball: Arcane Intellect costs 3 again, got " + int2.Cost);
    }

    // ---------------------------------------------------------------- ROUND 20

    private static void RowdyFan()
    {
        CheckIdentity("ETC_107", 3, 1, 5);
        Check(Cards.FromId("ETC_107").Class == CardClass.NEUTRAL && Cards.FromId("ETC_107").IsRace(Race.QUILBOAR)
            && Cards.FromId("ETC_107")[GameTag.BATTLECRY] == 1, "ETC_107 is a Quilboar Battlecry minion");
        Check(Cards.FromId("ETC_107e").Implemented && !Cards.FromId("ETC_107e").Collectible, "ETC_107e Rowdy registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var q = p.Opponent;
        var enemy = Core2026Proof.Summon(q, "CS2_182"); // enemy Yeti 4/5
        Check(enemy.AttackDamage == 4, "fixture: enemy Yeti starts at 4 Attack, got " + enemy.AttackDamage);
        Core2026Proof.Play(g, p, "ETC_107", enemy);
        Check(enemy.AttackDamage == 8, "Rowdy Fan gives the chosen enemy minion +4 Attack while alive (Yeti 4 -> 8), got " + enemy.AttackDamage);
        var fan = p.BoardZone.Single(m => m.Card.Id == "ETC_107");
        Core2026Proof.Kill(g, fan);
        Check(enemy.AttackDamage == 4, "Rowdy Fan's +4 Attack aura ends when the Fan dies (Yeti 8 -> 4), got " + enemy.AttackDamage);

        var h = NewGame(CardClass.WARRIOR);
        var a = h.Player1;
        var b = a.Opponent;
        var enemy2 = Core2026Proof.Summon(b, "CS2_182");
        Core2026Proof.Play(h, a, "ETC_107", enemy2);
        Check(enemy2.AttackDamage == 8, "fixture: second Rowdy Fan gives the enemy Yeti +4 Attack, got " + enemy2.AttackDamage);
        Core2026Proof.Play(h, a, "ETC_079"); // Bounce Around: return all friendly minions to hand
        Check(a.BoardZone.Count == 0 && a.HandZone.Any(c => c.Card.Id == "ETC_107"), "fixture: Bounce Around returned Rowdy Fan to hand");
        Check(enemy2.AttackDamage == 4, "Rowdy Fan's +4 Attack aura ends when the Fan is bounced out of play (Yeti 8 -> 4), got " + enemy2.AttackDamage);
    }

    private static void ObsessiveFan()
    {
        CheckIdentity("ETC_108", 4, 2, 6);
        Check(Cards.FromId("ETC_108").Class == CardClass.NEUTRAL && Cards.FromId("ETC_108")[GameTag.BATTLECRY] == 1,
            "ETC_108 is a Neutral Battlecry minion");
        Check(Cards.FromId("ETC_108e").Implemented && !Cards.FromId("ETC_108e").Collectible, "ETC_108e Obsessive registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var own = Core2026Proof.Summon(p, "CS2_182"); // friendly Yeti, targetable by opponent normally
        Check(!own.HasStealth, "fixture: friendly Yeti is not stealthed before Obsessive Fan");
        Core2026Proof.Play(g, p, "ETC_108", own);
        Check(own.HasStealth, "Obsessive Fan gives the chosen minion Stealth while alive, HasStealth=" + own.HasStealth);
        var fan = p.BoardZone.Single(m => m.Card.Id == "ETC_108");
        Core2026Proof.Kill(g, fan);
        Check(!own.HasStealth, "Obsessive Fan's Stealth aura ends when the Fan dies, HasStealth=" + own.HasStealth);
    }

    private static void AnnoyingFan()
    {
        CheckIdentity("ETC_109", 1, 1, 2);
        Check(Cards.FromId("ETC_109").Class == CardClass.NEUTRAL && Cards.FromId("ETC_109").IsRace(Race.MECHANICAL)
            && Cards.FromId("ETC_109")[GameTag.BATTLECRY] == 1, "ETC_109 is a Mech Battlecry minion");
        Check(Cards.FromId("ETC_109e").Implemented && !Cards.FromId("ETC_109e").Collectible, "ETC_109e Annoying registered");
        var g = NewGame(CardClass.WARRIOR);
        var p = g.Player1;
        var own = Core2026Proof.Summon(p, "CS2_182");
        own.IsExhausted = false;
        Check(own.CanAttack, "fixture: friendly Yeti can attack before Annoying Fan, CanAttack=" + own.CanAttack);
        Core2026Proof.Play(g, p, "ETC_109", own);
        Check(!own.CanAttack, "Annoying Fan prevents the chosen minion from attacking while alive, CanAttack=" + own.CanAttack);
        var fan = p.BoardZone.Single(m => m.Card.Id == "ETC_109");
        Core2026Proof.Kill(g, fan);
        Check(own.CanAttack, "the can't-attack aura ends when Annoying Fan dies: Yeti can attack again, CanAttack=" + own.CanAttack);
    }
}
