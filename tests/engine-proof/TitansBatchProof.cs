using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// TITANS remaining-collectible batch: Battlecry / Deathrattle / spell / trigger / adaptive cost / Discover scripts
// plus the Yogg-Saron mini-set cards, registered by WildTitansBatch.
internal static class TitansBatchProof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar: 1-mana 1/1 Charge
    private const string Croc = "CS2_120";     // River Crocolisk: 2-mana 2/3 Beast
    private const string Golem = "EX1_556";    // Harvest Golem: 3-mana 2/3 Mechanical
    private const string Tendril = "YOG_514";  // Chaotic Tendril: 1-mana 1/1

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration), ("TTN_832 Trogg Exile", TroggExile), ("TTN_713 Angry Helhound", AngryHelhound),
            ("TTN_931 Imposing Anubisath", ImposingAnubisath), ("TTN_907 Astral Serpent", AstralSerpent),
            ("TTN_812 Victorious Vrykul", VictoriousVrykul), ("TTN_733 Relentless Worg", RelentlessWorg),
            ("TTN_456 Thornveil Tentacle", ThornveilTentacle), ("TTN_861 Disciple of Argus", DiscipleOfArgus),
            ("TTN_714 Runefueled Golem", RunefueledGolem),
            ("TTN_466 Minotauren", Minotauren), ("TTN_467 Craftsman's Hammer", CraftsmanHammer),
            ("TTN_725 Tempest Hammer", TempestHammer), ("TTN_722 Turn the Tides", TurnTheTides),
            ("TTN_831 Crash of Thunder", CrashOfThunder), ("TTN_085 Wisdom of Norgannon", WisdomOfNorgannon),
            ("TTN_478 Inquisitive Creation", InquisitiveCreation), ("TTN_483 Serenity", Serenity),
            ("TTN_486 Monstrous Form", MonstrousForm), ("TTN_853 Judge Unworthy", JudgeUnworthy),
            ("TTN_841 Momentum", Momentum), ("TTN_844 Argunite Golem", ArguniteGolem),
            ("YOG_515 Eye of Chaos", EyeOfChaos), ("YOG_523 Infested Watcher", InfestedWatcher),
            ("YOG_517 Tentacle Tender", TentacleTender), ("YOG_403 Aerosoilizer", Aerosoilizer),
            ("YOG_505 Bestial Madness", BestialMadness), ("YOG_508 Twilight Torrent", TwilightTorrent),
            ("YOG_526 Tentacle Grip", TentacleGrip), ("YOG_521 Saronite Shambler", SaroniteShambler),
            ("YOG_518 Meddlesome Servant", MeddlesomeServant), ("YOG_411 Prison Breaker", PrisonBreaker),
            ("YOG_528 Contaminated Lasher", ContaminatedLasher), ("YOG_512 Sickly Grimewalker", SicklyGrimewalker),
            ("YOG_402 Mindbender", Mindbender), ("YOG_527 Tiny Worldbreaker", TinyWorldbreaker)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e.Message); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch " + failure);
            throw new Exception("titans-batch: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch: 35 TITANS/YOG cards (+3 tokens, 7 enchantments) registered and behaviour proven "
            + "(Battlecry/Deathrattle/spell/attack/summon/turn triggers, adaptive cost/attack, Discover pool)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        game.StartGame();
        ClearHand(game.Player1);
        ClearHand(game.Player2);
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            player.BaseMana = 10;
            player.UsedMana = 0;
            player.TemporaryMana = 0;
            player.NumCardsDrawnThisTurn = 0;
        }
        return game;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static void HeroAttack(Game g, Controller p, ICharacter target)
    {
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == target.Id);
        Check(task != null && g.Process(task), "hero attack accepted");
    }

    // Play a card already in hand with an exact pre-payment UsedMana, without resetting the turn counters.
    private static void PlayCard(Game g, Controller p, IPlayable card, int usedMana = 0, ICharacter target = null)
    {
        p.BaseMana = 10; p.UsedMana = usedMana; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + card.Card.Id);
        Check(g.Process(task), "legal play rejected: " + card.Card.Id);
    }

    private static void RushAttack(Game g, Minion m, ICharacter target)
    {
        m.IsExhausted = false;
        var opts = m.Controller.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == m.Id).ToArray();
        var task = opts.FirstOrDefault(t => t.Target?.Id == target.Id);
        if (task == null) throw new Exception("no attack option for " + m.Card.Id + " -> " + target.Card?.Id + "; opts=" + string.Join(",", opts.Select(t => (t.Target?.Id ?? 0) + ":" + t.Target?.GetType().Name)));
        if (!g.Process(task)) throw new Exception("attack rejected " + m.Card.Id + " exhausted=" + m.IsExhausted + " rush=" + m.IsRush + " abr=" + m.AttackableByRush + " atk=" + m.AttackDamage + " hp=" + m.Health + " target=" + target.Card?.Id + " zone=" + target.Zone.Type + " health=" + target.Health + " taunt=" + target.Card?.Taunt);
    }

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var ids = new[]
        {
            "TTN_832", "TTN_713", "TTN_931", "TTN_907", "TTN_812", "TTN_733", "TTN_456", "TTN_861",
            "TTN_714", "TTN_466", "TTN_467", "TTN_725", "TTN_722", "TTN_831", "TTN_085", "TTN_478",
            "TTN_483", "TTN_486", "TTN_853", "TTN_841", "TTN_844", "YOG_515", "YOG_523", "YOG_517", "YOG_403",
            "YOG_505", "YOG_508", "YOG_526", "YOG_521", "YOG_518", "YOG_411", "YOG_528", "YOG_512", "YOG_402", "YOG_527"
        };
        foreach (string id in ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible
                && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
        }
        foreach (string id in new[] { "TTN_483e", "TTN_486e", "TTN_853e", "TTN_841e1", "TTN_833e1", "YOG_505e", "YOG_521e" })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.ENCHANTMENT && card.Implemented && !card.Collectible
                && card.Power?.Enchant != null, "registered enchantment actor: " + id);
        }
        foreach (var token in new[] { Cards.FromId("TTN_812t"), Cards.FromId("TTN_833t") })
            Check(token != null && token.Implemented && !token.Collectible && token.ExcludeFromLegacyRandomPools
                && (int)token.Set == Titans, "registered noncollectible TITANS token: " + token?.Id);
        Check(Cards.FromId("TTN_483e").Power.Enchant.Effects.Single().Tag == GameTag.ATK, "TTN_483e is -2 Attack");
        Check(Cards.FromId("TTN_853e").Power.Enchant.Effects.Single().Tag == GameTag.HEALTH, "TTN_853e sets Health to 1");
        Check(Cards.FromId("TTN_722").Overload == 1 && Cards.FromId("TTN_722").Power.PowerTask != null, "TTN_722 Overload 1 with spell task");
        Check(Cards.FromId("TTN_467").Power.Trigger.Type == TriggerType.ATTACK && Cards.FromId("TTN_467").Power.Trigger.TriggerSource == TriggerSource.HERO,
            "TTN_467 weapon listens to hero ATTACK");
        Check(Cards.FromId("TTN_725").Power.Trigger.Type == TriggerType.AFTER_ATTACK && Cards.FromId("TTN_725").Power.Trigger.TriggerSource == TriggerSource.HERO,
            "TTN_725 weapon listens to hero AFTER_ATTACK");
        Check(Cards.FromId("TTN_466").Power.Trigger.Type == TriggerType.DEAL_DAMAGE && Cards.FromId("TTN_466").Power.Trigger.TriggerSource == TriggerSource.SELF,
            "TTN_466 listens to its own DEAL_DAMAGE");
        Check(Cards.FromId("TTN_931").CantAttack, "TTN_931 printed Can't attack restriction marked");
        Check(Cards.FromId("TTN_907").Power.Trigger.Type == TriggerType.TURN_END, "TTN_907 turn-end draw trigger");
        Check(Cards.FromId("TTN_714").Power.PowerTask is DecisionBattlecryTask,
            "TTN_714 Battlecry Discover recipe");
        Check(Cards.FromId("TTN_456").Power.PowerTask != null && Cards.FromId("TTN_861").Power.DeathrattleTask != null,
            "TTN_456 Battlecry and TTN_861 Deathrattle installed");
        Check(Cards.FromId("TTN_085").Power.Aura != null && Cards.FromId("TTN_831").Power.Aura != null
            && Cards.FromId("TTN_841").Power.Aura != null, "adaptive cost auras installed on TTN_085/TTN_831/TTN_841");
        Check(Cards.FromId("TTN_713").Power.Aura != null && Cards.FromId("TTN_844").Power.Aura != null, "adaptive attack auras installed");
        Console.WriteLine("titans-batch: registration ok for 35 collectible cards + 3 tokens + 7 enchantments");
    }

    // ---------------------------------------------------------------- NEUTRAL / trigger cards

    private static void TroggExile()
    {
        var g = NewGame(); var p = g.Player1;
        p.Hero.Damage = 5;
        var card = Add(p, "TTN_832");
        PlayEntity(g, p, card);
        var m = p.BoardZone.Single();
        Check(m.Card.Id == "TTN_832" && m.AttackDamage == 4 && m.Health == 4 && m.IsRush, "TTN_832 enters as a 4/4 with Rush");
        Check(p.Hero.Damage == 9 && p.Opponent.Hero.Damage == 0, "TTN_832 Battlecry deals 4 to the controller's hero only");
        Check(p.UsedMana == 3, "TTN_832 paid 3 Mana");
    }

    private static void AngryHelhound()
    {
        var g = NewGame(); var p = g.Player1;
        var m = Summon(p, "TTN_713");
        Check(m.Card.ATK == 2 && m.Card.Health == 5 && m.Health == 5 && m.IsRush && m.Card.IsRace(Race.BEAST), "TTN_713 is a 2/5 Rush Beast");
        Check(m.AttackDamage == 6, "TTN_713 has +4 Attack on its controller's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == g.Player2 && m.AttackDamage == 2, "TTN_713 loses the +4 Attack on the opponent's turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && m.AttackDamage == 6, "TTN_713 regains +4 Attack on its controller's next turn");
    }

    private static void ImposingAnubisath()
    {
        var g = NewGame(); var p = g.Player1;
        var m = Summon(p, "TTN_931");
        Check(m.AttackDamage == 7 && m.Health == 7 && m.HasTaunt && m.CantAttack, "TTN_931 is a 7/7 Taunt that cannot attack");
        Check(m[GameTag.CANT_ATTACK] == 1, "TTN_931 CANT_ATTACK tag set");
        Check(!p.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == m.Id),
            "TTN_931 has no attack option");
        Core2026Proof.End(g);
        Check(!g.Player2.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == m.Id),
            "TTN_931 has no attack option on the opponent's turn either");
    }

    private static void AstralSerpent()
    {
        // Did not attack: end of controller's turn draws 2; opponent's turn end does not.
        var g = NewGame(); var p = g.Player1;
        Summon(p, "TTN_907");
        Check(p.HandZone.Count == 0, "fixture: empty hand");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Yeti), "TTN_907 draws 2 at the end of its controller's turn");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 3, "TTN_907 does not draw again at the end of the opponent's turn (only the normal turn draw adds one, 2->3)");

        // Attacked this turn: no draw.
        var g2 = NewGame(); var p2 = g2.Player1;
        var serpent = Summon(p2, "TTN_907");
        Check(serpent.AttackDamage == 3 && serpent.Health == 3 && serpent.Card.IsRace(Race.DRAGON), "TTN_907 is a 3/3 Dragon");
        Attack(g2, serpent, p2.Opponent.Hero);
        Check(serpent.NumAttacksThisTurn == 1, "fixture: serpent attacked");
        Core2026Proof.End(g2);
        Check(p2.HandZone.Count == 0, "TTN_907 does not draw after attacking");
    }

    private static void VictoriousVrykul()
    {
        var g = NewGame(); var p = g.Player1;
        var m = Summon(p, "TTN_812");
        Check(m.Card.AssetId == 97053 && m.AttackDamage == 1 && m.Health == 2, "TTN_812 is a 1/2");
        Attack(g, m, p.Opponent.Hero);
        Check(p.HandZone.Count == 1, "TTN_812 adds one Val'kyr after attacking");
        var token = p.HandZone.Single();
        Check(token.Card.AssetId == 97054 && token.Card.Id == "TTN_812t" && token.Cost == 1
            && token.Card.ATK == 2 && token.Card.Health == 3, "the Val'kyr is a 1-Cost 2/3 token");
        // Not attacking: no token.
        var g2 = NewGame(); var p2 = g2.Player1;
        Summon(p2, "TTN_812");
        Core2026Proof.End(g2);
        Check(p2.HandZone.Count == 0, "TTN_812 gives no Val'kyr without attacking");
    }

    private static void RelentlessWorg()
    {
        var g = NewGame(); var p = g.Player1;
        var w = Summon(p, "TTN_733");
        Check(w.AttackDamage == 2 && w.Health == 4 && w.IsRush && w.Card.IsRace(Race.BEAST), "TTN_733 is a 2/4 Rush Beast");
        w.Damage = 2; // current Health 2
        var boar = Summon(p.Opponent, Boar);
        RushAttack(g, w, boar);
        Check(IsDead(boar), "TTN_733 kills the 1/1 Boar");
        Check(!IsDead(w) && w.Damage == 0 && w.Health == 4, "TTN_733 restores itself to full Health after an attack kill, got " + w.Damage);

        // Attack that does not kill a minion: no heal (Rush cannot attack heroes). Worg 2 Attack hits the 2/3 Croc;
        // the Croc survives at 1 Health and retaliates 2, so the Worg ends at 1 pre-damage + 2 combat damage.
        var g2 = NewGame(); var p2 = g2.Player1;
        var w2 = Summon(p2, "TTN_733");
        w2.Damage = 1;
        var croc = Summon(p2.Opponent, Croc);
        RushAttack(g2, w2, croc);
        Check(!IsDead(croc) && croc.Damage == 2, "fixture: the 2/3 Croc survives the Worg's 2 damage at 1 Health");
        Check(!IsDead(w2) && w2.Damage == 3 && w2.Health == 1, "TTN_733 is not healed when its attack does not kill the defender, got Damage=" + w2.Damage);
    }

    private static void ThornveilTentacle()
    {
        var g = NewGame(); var p = g.Player1;
        p.Hero.Damage = 10;
        var yeti = Summon(p.Opponent, Yeti);
        Play(g, p, "TTN_456");
        var tentacle = p.BoardZone.Single();
        Check(tentacle.Card.Id == "TTN_456" && tentacle.AttackDamage == 2 && tentacle.Health == 2 && tentacle.HasLifeSteal,
            "TTN_456 is a 2/2 Lifesteal minion");
        Check(yeti.Damage == 2 && yeti.Zone == p.Opponent.BoardZone, "TTN_456 Battlecry deals 2 to the random enemy minion");
        Check(p.Hero.Damage == 8 && p.Opponent.Hero.Damage == 0, "TTN_456 Lifesteal restores 2 Health to its controller's hero");
        Check(p.UsedMana == 2, "TTN_456 paid 2 Mana");

        // With two enemy minions exactly one takes the 2 damage; no hero damage.
        var g2 = NewGame(); var p2 = g2.Player1;
        var a = Summon(p2.Opponent, Yeti);
        var b = Summon(p2.Opponent, "CS2_200"); // Boulderfist Ogre 6/7
        Play(g2, p2, "TTN_456");
        Check(a.Damage + b.Damage == 2 && (a.Damage == 2 || b.Damage == 2), "TTN_456 hits exactly one random enemy minion for 2");
        Check(p2.Opponent.Hero.Damage == 0, "TTN_456 never hits the enemy hero");
    }

    private static void DiscipleOfArgus()
    {
        var g = NewGame(); var p = g.Player1;
        var d = Summon(p, "TTN_861");
        Check(d.AttackDamage == 2 && d.Health == 2 && d.Card.Class == CardClass.DEMONHUNTER, "TTN_861 is a 2/2 Demon Hunter minion");
        Kill(g, d);
        var tokens = p.BoardZone.Where(m => m.Card.AssetId == 98348).ToArray();
        Check(tokens.Length == 2, "TTN_861 Deathrattle summons two Crystal Elementals");
        Check(tokens.All(m => m.Card.Name == "Crystal Elemental" && m.AttackDamage == 2 && m.Health == 2 && m.HasTaunt && m.Card.IsRace(Race.ELEMENTAL)),
            "each summoned Crystal Elemental is a 2/2 Taunt Elemental");
    }

    // ---------------------------------------------------------------- Discover Battlecries

    private static void RunefueledGolem()
    {
        var g = NewGame(); var p = g.Player1;
        var card = Add(p, "TTN_714");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "TTN_714 opens a three-offer Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.WEAPON && c.Collectible), "all TTN_714 offers are collectible weapons");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "TTN_714 offers three distinct weapons");
        int chosenId = p.Choice.Choices[1];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null, "TTN_714 Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId && p.HandZone.Single().Card.Type == CardType.WEAPON,
            "the chosen weapon is added to hand");
        Check(card.Zone == p.BoardZone && p.BoardZone.Single().Card.Id == "TTN_714", "TTN_714 enters play after the Discover");
    }

    private static void FalseDisciple()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        var card = Add(p, "TTN_484");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "TTN_484 opens a three-offer Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY && c.Class == CardClass.PRIEST && c.Collectible),
            "all TTN_484 offers are collectible Legendary Priest minions");
        Check(offers.All(c => (int)c.Set != Titans), "TTN_484 offers come from the past, not the current TITANS set");
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "TTN_484 offers three distinct cards");
        int chosenId = p.Choice.Choices[0];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId,
            "the chosen Legendary Priest minion is added to hand");
        Check(card.Zone == p.BoardZone, "TTN_484 enters play after the Discover");
    }

    // ---------------------------------------------------------------- WARRIOR

    private static void Minotauren()
    {
        var g = NewGame(); var p = g.Player1;
        var m = Summon(p, "TTN_466");
        Check(m.AttackDamage == 5 && m.Health == 5 && m.IsRush, "TTN_466 is a 5/5 with Rush");
        var yeti = Summon(p.Opponent, Yeti);
        RushAttack(g, m, yeti);
        Check(IsDead(yeti), "Minotauren kills the 4/5 Yeti with its 5 damage");
        Check(p.Hero.Armor == 5, "TTN_466 gains Armor equal to the damage it dealt (5), got " + p.Hero.Armor);
        Check(!IsDead(m) && m.Health == 1, "Minotauren survives the 4 retaliation damage at 1 Health");

        // Damage to a surviving enemy minion also grants that much Armor (Rush cannot attack heroes).
        var g2 = NewGame(); var p2 = g2.Player1;
        var m2 = Summon(p2, "TTN_466");
        var ogre = Summon(p2.Opponent, "CS2_200"); // Boulderfist Ogre 6/7
        RushAttack(g2, m2, ogre);
        Check(ogre.Damage == 5 && !IsDead(ogre), "fixture: the 6/7 Ogre survives Minotauren's 5 damage at 2 Health");
        Check(p2.Hero.Armor == 5, "TTN_466 gains 5 Armor when its attack damages a surviving enemy minion, got " + p2.Hero.Armor);
        Check(IsDead(m2), "fixture: the 6-Attack Ogre's retaliation kills the 5/5 Minotauren");
    }

    private static void CraftsmanHammer()
    {
        var g = NewGame(); var p = g.Player1;
        Play(g, p, "TTN_467");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "TTN_467" && p.Hero.Weapon.AttackDamage == 3 && p.Hero.Armor == 0,
            "TTN_467 equips a 3/3 weapon without immediate Armor");
        HeroAttack(g, p, p.Opponent.Hero);
        Check(p.Hero.Armor == 4, "TTN_467 grants 4 Armor when the hero attacks, got " + p.Hero.Armor);
        Check(p.Opponent.Hero.Damage == 3, "the 3/3 weapon dealt 3 damage to the enemy hero");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Durability == 2, "the weapon lost 1 Durability");
    }

    // ---------------------------------------------------------------- SHAMAN

    private static void TempestHammer()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        Play(g, p, "TTN_725");
        Check(p.Hero.Weapon != null && p.Hero.Weapon.Card.Id == "TTN_725" && p.Hero.Weapon.AttackDamage == 1 && p.Hero.Weapon.Durability == 3,
            "TTN_725 equips a 1/3 weapon");
        var yeti = Summon(p.Opponent, Yeti);       // 4/5
        var boar = Summon(p.Opponent, Boar);       // 1/1, the lowest-Health enemy
        HeroAttack(g, p, p.Opponent.Hero);
        Check(IsDead(boar), "TTN_725 after-attack hit kills the lowest-Health enemy (1/1 Boar)");
        Check(yeti.Damage == 0 && yeti.Zone == p.Opponent.BoardZone, "the higher-Health Yeti is not hit");
        Check(p.Opponent.Hero.Damage == 1, "the hero attack itself dealt 1 to the enemy hero; the trigger did not hit the hero at 19 Health");
    }

    private static void TurnTheTides()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        Play(g, p, "TTN_722");
        var wave = p.BoardZone.Single();
        Check(wave.Card.AssetId == 97673 && wave.AttackDamage == 3 && wave.Health == 3 && wave.IsRush && wave.Card.IsRace(Race.ELEMENTAL),
            "TTN_722 summons a 3/3 Rush Elemental (Waveling)");
        Check(p.Hero.AttackDamage == 3, "TTN_722 gives the hero +3 Attack this turn, got " + p.Hero.AttackDamage);
        Check(p.OverloadOwed == 1 && p.OverloadThisGame == 1 && p.OverloadLocked == 0,
            "TTN_722 overloads for (1): owed now, locked next turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == g.Player2 && p.Hero.AttackDamage == 0, "the +3 Attack expires at end of turn");
        Core2026Proof.End(g);
        Check(g.CurrentPlayer == p && p.OverloadLocked == 1 && p.OverloadOwed == 0,
            "on the next own turn the 1 Mana Crystal is locked");
    }

    private static void CrashOfThunder()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        var crash = Add(p, "TTN_831");
        Check(crash.Cost == 5, "TTN_831 starts at 5 Mana");
        Play(g, p, "TTN_722"); // a Nature spell cast this turn
        Check(crash.Cost == 4, "one Nature spell cast this turn reduces TTN_831 by 1, got " + crash.Cost);
        Play(g, p, "TTN_722"); // second Nature spell
        Check(crash.Cost == 3, "two Nature spells cast this turn reduce TTN_831 to 3, got " + crash.Cost);
        var a = Summon(p.Opponent, Yeti);
        var b = Summon(p.Opponent, Yeti);
        p.UsedMana = 0; p.BaseMana = 10;
        PlayEntity(g, p, crash);
        Check(p.UsedMana == 3, "TTN_831 paid its discounted cost 3");
        Check(a.Damage == 3 && b.Damage == 3, "TTN_831 deals 3 to each enemy minion (Yetis at 3 damage)");
        Check(p.Opponent.Hero.Damage == 3, "TTN_831 deals 3 to the enemy hero as well");
        Check(p.Hero.Damage == 0 && p.BoardZone.All(m => m.Damage == 0), "TTN_831 damages enemies only");
    }

    // ---------------------------------------------------------------- MAGE

    private static void WisdomOfNorgannon()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        var card = Add(p, "TTN_085");
        Check(card.Cost == 5, "TTN_085 starts at 5 Mana");
        Play(g, p, "TTN_722"); // Nature
        Play(g, p, "TTN_722"); // same school again: no extra reduction
        Check(card.Cost == 4, "two casts of the same school reduce TTN_085 once, got " + card.Cost);
        Play(g, p, "TTN_483"); // Holy: second distinct school
        Check(card.Cost == 3, "two distinct schools reduce TTN_085 by 2, got " + card.Cost);
        ClearHand(p); // remove any lingering cards; keep only TTN_085
        p.HandZone.Add(p.SetasideZone.Remove(p.SetasideZone.Single(c => c.Card.Id == "TTN_085")));
        p.BaseMana = 10; p.UsedMana = 0;
        var task = p.Options().OfType<PlayCardTask>().First(t => t.Source?.Id == card.Id);
        Check(g.Process(task), "TTN_085 played at its discounted cost");
        Check(p.UsedMana == 3, "TTN_085 paid 3 Mana");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Yeti), "TTN_085 draws 2 cards");
    }

    private static void InquisitiveCreation()
    {
        // Zero spell schools: base 1 damage to all enemy minions.
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        var a = Summon(p.Opponent, Yeti);
        var b = Summon(p.Opponent, Yeti);
        Play(g, p, "TTN_478");
        Check(a.Damage == 1 && b.Damage == 1, "TTN_478 deals its printed base 1 damage with no spell schools cast");
        Check(p.Opponent.Hero.Damage == 0, "TTN_478 hits enemy minions only");

        // Two distinct schools: 1 + 2 = 3 damage to each enemy minion.
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        Play(g2, p2, "TTN_722"); // Nature
        Play(g2, p2, "TTN_483"); // Holy
        var c = Summon(p2.Opponent, Yeti);
        var d = Summon(p2.Opponent, Yeti);
        var creation = Play(g2, p2, "TTN_478");
        Check(c.Damage == 3 && d.Damage == 3, "TTN_478 deals 1 + 2 schools = 3 damage to each enemy minion");
        Check(p2.Opponent.Hero.Damage == 0, "TTN_478 still spares the enemy hero");
        Check(((Minion)creation).AttackDamage == 3 && ((Minion)creation).Health == 4 && ((Minion)creation).Card.IsRace(Race.MECHANICAL),
            "TTN_478 body is a 3/4 Mechanical minion");
    }

    // ---------------------------------------------------------------- PRIEST

    private static void Serenity()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti);          // 4/5 -> 2 Attack, survives
        var croc = Summon(p.Opponent, Croc);          // 2/3 -> 0 Attack, destroyed
        var boar = Summon(p.Opponent, Boar);          // 1/1 -> -1 Attack, destroyed
        var own = Summon(p, Yeti);                    // friendly: untouched
        Play(g, p, "TTN_483");
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.AttackDamage == 2 && yeti.Zone == p.Opponent.BoardZone && !IsDead(yeti),
            "TTN_483 gives -2 Attack to the 4-Attack Yeti, which survives at 2 Attack");
        Check(yeti.AppliedEnchantments.Any(e => e.Card.Id == "TTN_483e"), "the Yeti carries the official TTN_483e -2 Attack actor");
        Check(IsDead(croc) && IsDead(boar), "TTN_483 destroys enemy minions whose Attack fell to 0 or below");
        Check(own.AttackDamage == 4 && own.Damage == 0 && !IsDead(own), "TTN_483 leaves friendly minions untouched");
        Check(p.Opponent.Hero.Damage == 0 && p.Opponent.Hero.Armor == 0, "TTN_483 does not damage the enemy hero");
    }

    private static void MonstrousForm()
    {
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        var friend = Summon(p, Yeti);   // 4/5
        var card = Add(p, "TTN_486");
        PlayEntity(g, p, card, friend);
        Check(friend.AttackDamage == 7 && friend.Health == 8, "TTN_486 gives +3/+3, got " + friend.AttackDamage + "/" + friend.Health);
        Check(friend.AppliedEnchantments.Any(e => e.Card.Id == "TTN_486e"), "target carries the official TTN_486e actor");
        Core2026Proof.End(g);
        Check(friend.AttackDamage == 7 && friend.Health == 8, "the +3/+3 persists through the opponent's turn");
        Core2026Proof.End(g);
        Check(friend.AttackDamage == 4 && friend.Health == 5 && friend.Damage == 0,
            "the +3/+3 expires at the start of the caster's next turn, got " + friend.AttackDamage + "/" + friend.Health);
        Check(!friend.AppliedEnchantments.Any(e => e.Card.Id == "TTN_486e"), "TTN_486e removed at the caster's next turn start");

    }

    // ---------------------------------------------------------------- PALADIN

    private static void JudgeUnworthy()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var big = Summon(p.Opponent, Yeti);     // 4/5: set to 1 Health then killed by the 1 damage
        var small = Summon(p.Opponent, Boar);   // 1/1: killed by the 1 damage
        var ally = Summon(p, Yeti);
        var card = Add(p, "TTN_853");
        PlayEntity(g, p, card, big);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(big), "TTN_853 sets the target's Health to 1, so the following 1 damage kills the 4/5 Yeti");
        Check(IsDead(small), "TTN_853's 1 damage to all enemies also kills the 1/1 Boar");
        Check(p.Opponent.Hero.Damage == 1, "TTN_853 deals 1 to the enemy hero");
        Check(ally.Damage == 0 && ally.Zone == p.BoardZone && !IsDead(ally) && p.Hero.Damage == 0,
            "TTN_853 damages enemies only");
        Check(p.UsedMana == 4, "TTN_853 paid 4 Mana");

        // Only enemy minions are legal targets.
        var g2 = NewGame(p1: CardClass.PALADIN); var p2 = g2.Player1;
        var own = Summon(p2, Yeti);
        var enemy = Summon(p2.Opponent, Yeti);
        var judge = Add(p2, "TTN_853");
        var legal = p2.Options().OfType<PlayCardTask>().Where(t => t.Source?.Id == judge.Id).Select(t => t.Target?.Id ?? 0).ToArray();
        Check(!legal.Contains(0) && !legal.Contains(own.Id) && legal.Contains(enemy.Id), "TTN_853 requires an enemy minion target");
    }

    // ---------------------------------------------------------------- DEMON HUNTER

    private static void Momentum()
    {
        var g = NewGame(p1: CardClass.DEMONHUNTER); var p = g.Player1;
        var card = Add(p, "TTN_841");
        Check(card.Cost == 5, "TTN_841 starts at 5 Mana");
        Generic.Draw(p);
        g.AuraUpdate();
        Check(card.Cost == 4, "one card drawn this turn reduces TTN_841 to 4, got " + card.Cost);
        Generic.Draw(p);
        g.AuraUpdate();
        Check(card.Cost == 3, "two cards drawn this turn reduce TTN_841 to 3, got " + card.Cost);
        PlayCard(g, p, card);
        Check(p.UsedMana == 3, "TTN_841 paid its discounted cost 3");
        Check(p.Hero.AttackDamage == 4, "TTN_841 gives the hero +4 Attack this turn, got " + p.Hero.AttackDamage);
        Check(p.HandZone.OfType<Minion>().All(m => m.AttackDamage == 4), "Momentum does not buff hand minions");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the +4 Attack expires at end of turn");
    }

    private static void ArguniteGolem()
    {
        var g = NewGame(p1: CardClass.DEMONHUNTER); var p = g.Player1;
        var golem = Summon(p, "TTN_844");
        Check(golem.AttackDamage == 1 && golem.Health == 5, "TTN_844 is a 1/5");
        Check(golem.AttackDamage == 1, "TTN_844 has 1 Attack before any draw this turn");
        Generic.Draw(p);
        g.AuraUpdate();
        Check(golem.AttackDamage == 2, "TTN_844 gains +1 Attack after one card drawn this turn, got " + golem.AttackDamage);
        Generic.Draw(p);
        g.AuraUpdate();
        Check(golem.AttackDamage == 3, "TTN_844 gains another +1 Attack after a second draw, got " + golem.AttackDamage);
        Generic.Draw(p.Opponent);
        g.AuraUpdate();
        Check(golem.AttackDamage == 3, "opponent draws do not increase TTN_844's Attack");
        Core2026Proof.End(g);
        Check(golem.AttackDamage == 1, "TTN_844 resets to base Attack on the next turn, got " + golem.AttackDamage);
    }

    // ---------------------------------------------------------------- YOGG-SARON MINI-SET

    private static void EyeOfChaos()
    {
        var g = NewGame(); var p = g.Player1;
        Play(g, p, "YOG_515");
        var m = p.BoardZone.Single();
        Check(m.Card.Id == "YOG_515" && m.AttackDamage == 5 && m.Health == 4, "YOG_515 is a 5/4");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Tendril && c.Cost == 1 && ((Minion)c).AttackDamage == 1 && ((Minion)c).Health == 1),
            "YOG_515 adds two 1-Cost 1/1 Chaotic Tendrils to hand");
    }

    private static void InfestedWatcher()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        var w = Summon(p, "YOG_523");
        Check(w.AttackDamage == 4 && w.Health == 4 && w.HasTaunt, "YOG_523 is a 4/4 with Taunt");
        Kill(g, w);
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Tendril), "YOG_523 Deathrattle adds two Chaotic Tendrils to hand");
    }

    private static void TentacleTender()
    {
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        var t = Summon(p, "YOG_517");
        Check(t.AttackDamage == 2 && t.Health == 5, "YOG_517 is a 2/5");
        Check(p.HandZone.Count == 0, "no Tendril before the turn ends");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Tendril, "YOG_517 adds one Chaotic Tendril at end of controller's turn");
        Core2026Proof.End(g);
        Check(p.HandZone.Count == 2 && p.HandZone.Count(c => c.Card.Id == Tendril) == 1,
            "YOG_517 does not trigger at the end of the opponent's turn (hand holds the Tendril plus the normal turn draw)");
    }

    private static void Aerosoilizer()
    {
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        var card = Add(p, "YOG_403");
        PlayEntity(g, p, card);
        var treants = p.BoardZone.Where(m => m.Card.AssetId == 99806).ToArray();
        Check(treants.Length == 1 && treants[0].AttackDamage == 2 && treants[0].Health == 2,
            "YOG_403 Battlecry summons one 2/2 Treant token");
        Check(p.BoardZone.Count == 2 && p.BoardZone.Contains((Minion)card), "YOG_403 itself is a 2/2 in play");
        Kill(g, (Minion)card);
        treants = p.BoardZone.Where(m => m.Card.AssetId == 99806).ToArray();
        Check(treants.Length == 2 && treants.All(m => m.AttackDamage == 2 && m.Health == 2),
            "YOG_403 Deathrattle summons a second 2/2 Treant");
    }

    private static void BestialMadness()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var hand = (Minion)Add(p, Yeti);
        var deckMinion = (Minion)p.DeckZone.First(m => m.Card.Id == Yeti);
        var ownBoard = Summon(p, Yeti);
        var enemyBoard = Summon(p.Opponent, Yeti);
        var enemyHand = (Minion)Add(p.Opponent, Yeti);
        var enemyDeckMinion = (Minion)p.Opponent.DeckZone.First(m => m.Card.Id == Yeti);
        Play(g, p, "YOG_505");
        Check(hand.AttackDamage == 5 && hand.AppliedEnchantments.Any(e => e.Card.Id == "YOG_505e"),
            "YOG_505 gives +1 Attack to minions in the controller's hand");
        Check(deckMinion.AttackDamage == 5, "YOG_505 gives +1 Attack to minions in the controller's deck, got " + deckMinion.AttackDamage);
        Check(ownBoard.AttackDamage == 5, "YOG_505 gives +1 Attack to friendly board minions");
        Check(enemyBoard.AttackDamage == 5, "YOG_505 gives +1 Attack to enemy board minions on the battlefield");
        Check(enemyHand.AttackDamage == 4, "YOG_505 does not buff the opponent's hand");
        Check(enemyDeckMinion.AttackDamage == 4, "YOG_505 does not buff the opponent's deck");
        Check(ownBoard.Health == 5 && hand.Health == 5, "YOG_505 changes Attack only, not Health");
    }

    private static void TwilightTorrent()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        p.Hero.Damage = 10;
        var friend = Summon(p, Yeti);
        friend.Damage = 2;
        var enemy = Summon(p.Opponent, Yeti);
        enemy.Damage = 1;
        p.Opponent.Hero.Damage = 1;

        var a = Add(p, "YOG_508");
        PlayEntity(g, p, a, p.Hero);
        Check(p.Hero.Damage == 4 && p.Opponent.Hero.Damage == 1, "friendly hero target restores 6 Health only");

        var b = Add(p, "YOG_508");
        PlayEntity(g, p, b, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 4 && p.Hero.Damage == 4, "enemy hero target takes 3 damage only");

        var c = Add(p, "YOG_508");
        PlayEntity(g, p, c, enemy);
        Check(enemy.Damage == 4 && enemy.Zone == p.Opponent.BoardZone, "enemy minion target takes 3 damage");

        var d = Add(p, "YOG_508");
        PlayEntity(g, p, d, friend);
        Check(friend.Damage == 0 && friend.Health == 5 && friend.Zone == p.BoardZone, "friendly minion target restores 6 Health (heals the 2 damage)");
        Check(p.HandZone.Count == 0 && p.BoardZone.Count == 1, "Twilight Torrent itself never stays on the board");
    }

    private static void TentacleGrip()
    {
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti);
        var first = Add(p, "YOG_526");
        PlayEntity(g, p, first, yeti);
        Check(yeti.Damage == 3, "YOG_526 deals $3 damage to the chosen target");
        Check(p.HandZone.Count == 0, "YOG_526 without Combo gives no Chaotic Tendril");

        var second = Add(p, "YOG_526");
        PlayEntity(g, p, second, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "second YOG_526 deals 3 to the enemy hero");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Tendril,
            "YOG_526 with Combo active adds one Chaotic Tendril to hand");
    }

    private static void SaroniteShambler()
    {
        // Five completed spells this game: hero gains +4 Attack this turn.
        var g = NewGame(p1: CardClass.DEMONHUNTER); var p = g.Player1;
        for (int i = 0; i < 5; i++) Play(g, p, "TTN_483");
        var card = Play(g, p, "YOG_521");
        var m = (Minion)card;
        Check(m.AttackDamage == 2 && m.Health == 3 && m.Card.IsRace(Race.ELEMENTAL), "YOG_521 is a 2/3 Elemental");
        Check(p.Hero.AttackDamage == 4, "YOG_521 grants +4 Attack this turn after 5 spells, got " + p.Hero.AttackDamage);
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "YOG_521's +4 Attack expires at end of turn");

        // Only four spells: no Attack buff.
        var g2 = NewGame(p1: CardClass.DEMONHUNTER); var p2 = g2.Player1;
        for (int i = 0; i < 4; i++) Play(g2, p2, "TTN_483");
        Play(g2, p2, "YOG_521");
        Check(p2.Hero.AttackDamage == 0, "YOG_521 gives no Attack before 5 spells have been cast");
    }

    private static void MeddlesomeServant()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        for (int i = 0; i < 4; i++) Play(g, p, "TTN_483");
        Play(g, p, "YOG_518");
        Check(p.HandZone.Count == 0, "YOG_518 draws nothing with only 4 spells cast");

        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        for (int i = 0; i < 5; i++) Play(g2, p2, "TTN_483");
        Play(g2, p2, "YOG_518");
        Check(p2.HandZone.Count == 2 && p2.HandZone.All(c => c.Card.Id == Yeti), "YOG_518 draws 2 cards after 5 spells");
        Check(p2.BoardZone.Single().Card.Health == 4 && p2.BoardZone.Single().Card.ATK == 3, "YOG_518 is a 3/4 body in play");
    }

    private static void PrisonBreaker()
    {
        var g = NewGame(); var p = g.Player1;
        for (int i = 0; i < 4; i++) Play(g, p, "TTN_483");
        var a = Summon(p.Opponent, Yeti);
        Play(g, p, "YOG_411");
        Check(a.Damage == 0 && p.Opponent.Hero.Damage == 0, "YOG_411 deals no damage with only 4 spells cast");
        Core2026Proof.End(g);

        var g2 = NewGame(); var p2 = g2.Player1;
        for (int i = 0; i < 5; i++) Play(g2, p2, "TTN_483");
        var b = Summon(p2.Opponent, Yeti);
        var c = Summon(p2.Opponent, Boar);
        Play(g2, p2, "YOG_411");
        g2.DeathProcessingAndAuraUpdate();
        Check(b.Damage == 2 && !IsDead(b), "YOG_411 deals 2 to enemy minions after 5 spells (Yeti survives at 3 Health)");
        Check(IsDead(c), "YOG_411's 2 damage kills the 1/1 Boar");
        Check(p2.Opponent.Hero.Damage == 2, "YOG_411 deals 2 to the enemy hero");
        Check(p2.Hero.Damage == 0 && p2.BoardZone.All(m => m.Damage == 0), "YOG_411 damages enemies only");
    }

    private static void ContaminatedLasher()
    {
        // 5+ spells: refresh 4 Mana Crystals (7 spent + 3 cost = 10 used, refresh 4 -> 6 used).
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        for (int i = 0; i < 5; i++) Play(g, p, "TTN_483");
        var card = Add(p, "YOG_528");
        PlayCard(g, p, card, usedMana: 7);
        Check(p.UsedMana == 6, "YOG_528 refreshes 4 Mana after 5 spells (7 + 3 - 4 = 6), got " + p.UsedMana);

        // Only 4 spells: no refresh (7 + 3 = 10 used).
        var g2 = NewGame(p1: CardClass.DRUID); var p2 = g2.Player1;
        for (int i = 0; i < 4; i++) Play(g2, p2, "TTN_483");
        var card2 = Add(p2, "YOG_528");
        Check(((Minion)card2).AttackDamage == 3 && ((Minion)card2).Health == 3, "YOG_528 is a 3/3");
        PlayCard(g2, p2, card2, usedMana: 7);
        Check(p2.UsedMana == 10, "YOG_528 does not refresh Mana with only 4 spells, got " + p2.UsedMana);
    }

    private static void SicklyGrimewalker()
    {
        var g = NewGame(p1: CardClass.DEATHKNIGHT); var p = g.Player1;
        var first = Summon(p, "YOG_512");
        Check(first.AttackDamage == 2 && first.Health == 4 && first.Card.IsRace(Race.UNDEAD), "YOG_512 is a 2/4 Undead");
        Check(!first.Poisonous, "YOG_512's after-summon trigger does not hit itself");
        var yeti = Summon(p, Yeti);
        Check(!yeti.Poisonous, "non-Undead summons receive no Poisonous");
        var second = Summon(p, "YOG_512");
        Check(second.Poisonous && second[GameTag.POISONOUS] == 1, "a second Undead summon gains Poisonous");
        Check(!first.Poisonous, "the trigger only buffs the newly summoned Undead");
        var third = Summon(p, "YOG_512");
        Check(third.Poisonous, "each later Undead summon gains Poisonous");
    }

    private static void Mindbender()
    {
        var g = NewGame(p1: CardClass.DEMONHUNTER); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti);
        int before = p.NumCardsDrawnThisTurn;
        Check(before == 0, "fixture: no card drawn yet this turn");
        Generic.Draw(p); // +1 card drawn this turn
        int expected = before + 1;
        Check(p.NumCardsDrawnThisTurn == expected && expected >= 1, "fixture: drawn-this-turn counter tracks the added card");
        var card = Add(p, "YOG_402");
        PlayEntity(g, p, card, yeti);
        Check(yeti.Damage == expected, "YOG_402 deals 1 damage per card drawn this turn (" + expected + "), got " + yeti.Damage);
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "YOG_402 hits only the chosen target");
        Check(((Minion)card).AttackDamage == 4 && ((Minion)card).Health == 4, "YOG_402 is a 4/4 body in play");
    }

    private static void TinyWorldbreaker()
    {
        // No other Mech: the played Tiny Worldbreaker itself does not count, so no damage.
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var card = Add(p, "YOG_527");
        PlayEntity(g, p, card, p.Opponent.Hero);
        Check(((Minion)card).Card.IsRace(Race.MECHANICAL) && ((Minion)card).AttackDamage == 4 && ((Minion)card).Health == 4,
            "YOG_527 is a 4/4 Mech");
        Check(p.Opponent.Hero.Damage == 0, "YOG_527 deals no damage without another friendly Mech");

        // Another friendly Mech controlled: Battlecry deals 4 to the chosen target.
        var g2 = NewGame(p1: CardClass.ROGUE); var p2 = g2.Player1;
        Summon(p2, Golem);
        var yeti = Summon(p2.Opponent, Yeti);
        var card2 = Add(p2, "YOG_527");
        PlayEntity(g2, p2, card2, yeti);
        Check(yeti.Damage == 4 && yeti.Zone == p2.Opponent.BoardZone, "YOG_527 deals 4 damage with another friendly Mech in play");
        Check(p2.Opponent.Hero.Damage == 0, "YOG_527 hits only the chosen enemy minion");
    }
}
