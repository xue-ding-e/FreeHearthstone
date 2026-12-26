using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// TITANS fourth collectible batch (WildTitansBatchD): draw scaling, Choose One combination, history cost, excess
// damage, Magnetic cards/merge actors, deck Discover, hand locks, a location and Forbidden Fruit.
internal static class TitansBatch4Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar: 1-mana 1/1
    private const string Croc = "CS2_120";     // River Crocolisk: 2-mana 2/3
    private const string Ogre = "CS2_200";     // Boulderfist Ogre: 6-mana 6/7
    private const string Golem = "EX1_556";    // Harvest Golem: 3-mana 2/3 Mechanical
    private const string Fireball = "CS2_029";
    private const string Windchill = "AV_266"; // 1-mana Shaman Frost spell
    private const string Coin = "GAME_005";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch-4")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_475 Unchained Gladiator", UnchainedGladiator),
            ("TTN_503 Disciple of Eonar", DiscipleOfEonar),
            ("YOG_529 Forbidden Fruit", ForbiddenFruit),
            ("TTN_462 Imprisoned Horror", ImprisonedHorror),
            ("TTN_487 Loken, Jailer of Yogg-Saron", Loken),
            ("TTN_465 Forge of Wills", ForgeOfWills),
            ("TTN_079 Always a Bigger Jormungar", AlwaysABiggerJormungar),
            ("TTN_700 Containment Unit", ContainmentUnit),
            ("TTN_732 Invent-o-matic", InventOMatic),
            ("TTN_852 Noble Minibot", NobleMinibot),
            ("TTN_921 Coppertail Snoop", CoppertailSnoop),
            ("TTN_728 Pit Stop", PitStop),
            ("TTN_735 Northern Navigation", NorthernNavigation),
            ("TTN_744 Frozen Over", FrozenOver),
            ("YOG_520 Soulburner Varia", SoulburnerVaria)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e.Message); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch-4 " + failure);
            throw new Exception("titans-batch-4: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch-4: 15 TITANS/YOG cards (+15 tokens/branches/merge actors) registered and behaviour proven "
            + "(Elemental draw scaling, Choose One combination, history-based cost, excess damage, Magnetic merge + triggers + Deathrattle, Magnetize listener, deck Discover, Frost freeze, hand lock, location stats copy, history-based self-damage cost, Forbidden Fruit)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR, List<Card> p1Deck = null)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = p1Deck ?? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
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

    // 21 Yetis followed by three copies of a three-card pattern at the top of the deck (draws come from the end),
    // so after the opening hand at least one of each pattern card remains in the deck.
    private static List<Card> PatternDeck(params string[] pattern)
    {
        var deck = Enumerable.Repeat(Cards.FromId(Yeti), 21).ToList();
        for (int round = 0; round < 3; round++)
            foreach (string id in pattern)
                deck.Add(Cards.FromId(id));
        return deck;
    }

    private static void ClearHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) player.SetasideZone.Add(player.HandZone.Remove(card));
    }

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    private static bool HasEnchant(IPlayable p, string id) => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(IPlayable p, string id) => p.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static bool HasControllerEnchant(Controller c, string id) => c.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static PlayCardTask MagneticDropOption(Controller player, IPlayable token, Minion host) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == token.Id && t.Target == null
            && t.ZonePosition == host.ZonePosition);

    private static IPlayable Choose(Game g, Controller p, string id, int branch, ICharacter target = null, int usedMana = 0)
    {
        var card = Add(p, id);
        p.BaseMana = 10; p.UsedMana = usedMana; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.Source?.Id == card.Id
            && (branch == 0 ? t.ChooseOne <= 0 : t.ChooseOne == branch)
            && t.Target?.Id == target?.Id);
        if (task == null)
        {
            var dbg = p.Options().Where(t => t.Source?.Id == card.Id).Select(t => t.GetType().Name + ":choose=" + t.ChooseOne
                + ":target=" + (t.Target?.Id ?? -1)).ToArray();
            Check(false, id + " option enumerated: branch " + branch + "; both=" + p.ChooseBoth + " aura="
                + p.ControllerAuraEffects[GameTag.CHOOSE_BOTH] + " opts=[" + string.Join("|", dbg) + "]");
        }
        Check(g.Process(task), id + " option accepted: branch " + branch);
        return card;
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var ids = new[]
        {
            "TTN_475", "TTN_503", "TTN_462", "TTN_487", "TTN_465", "TTN_079", "TTN_700", "TTN_732", "TTN_852",
            "TTN_921", "TTN_728", "TTN_735", "TTN_744", "YOG_520", "YOG_529"
        };
        foreach (string id in ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible
                && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
        }
        foreach (string id in new[]
        {
            "TTN_487t", "TTN_465t", "TTN_700e1", "TTN_732e", "TTN_852e", "TTN_852e2", "TTN_921e", "TTN_079e", "TTN_079e1",
            "TTN_503e", "TTN_728e1", "TTN_744e1", "YOG_529a", "YOG_529b", "YOG_529e"
        })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && !card.Collectible && (int)card.Set == Titans,
                "noncollectible TITANS token/branch/actor available: " + id);
        }
        Check(Cards.FromId("TTN_700").Power.PowerTask is MagneticTask && Cards.FromId("TTN_700").Power.DeathrattleTask != null
            && Cards.FromId("TTN_700e1").Power.Enchant != null && Cards.FromId("TTN_700e1").Power.DeathrattleTask != null,
            "Containment Unit standalone Magnetic/Deathrattle and merge-actor Deathrattle");
        Check(Cards.FromId("TTN_852").Power.PowerTask is MagneticTask && Cards.FromId("TTN_852").Power.Trigger?.Type == TriggerType.AFTER_ATTACK
            && Cards.FromId("TTN_921").Power.PowerTask is MagneticTask && Cards.FromId("TTN_921").Power.Trigger?.Type == TriggerType.ATTACK,
            "Noble Minibot and Coppertail Snoop carry MagneticTask plus their attack triggers");
        Check(Cards.FromId("TTN_079e").Power.Enchant.Effects.Single().Tag == DeathContextRules.ExcessCombat
            && Cards.FromId("TTN_079e1").Power.Enchant.Effects.Single().Tag == GameTag.ATK,
            "TTN_079e marks the excess-damage tag and TTN_079e1 gives +2 Attack");
        Check(Cards.FromId("TTN_503e").Power.Aura != null && Cards.FromId("TTN_503e").Power.Trigger != null
            && Cards.FromId("TTN_744e1").Power.Trigger != null && Cards.FromId("YOG_529e").Power.Enchant.UseScriptTag,
            "Choose One combination, Frozen Solid expiry and Forbidden Fruit script-tag actor installed");
        Check(Cards.FromId("TTN_465").Power.LocationActivation?.TargetCondition != null
            && Cards.FromId("TTN_465").Power.LocationActivation.Task != null
            && Cards.FromId("YOG_529a").Power.PowerTask != null && Cards.FromId("YOG_529b").Power.PowerTask != null,
            "Forge of Wills location activation and Forbidden Fruit branches installed");
        Check(ChooseOneOptions.Overrides.TryGetValue("YOG_529", out var b529)
            && b529.SequenceEqual(new[] { "YOG_529a", "YOG_529b" }), "Forbidden Fruit Choose One override");
        Check(Cards.FromId("TTN_732e").Power.Enchant.Effects.Length == 2 && Cards.FromId("TTN_852e2").Power.Enchant.Effects.Length == 2
            && Cards.FromId("TTN_728e1").Power.Enchant.Effects.Length == 2,
            "Invent-o-matic +1/+1, Mechanical Nobility +1/+1 and Tuned Up +2/+1 actors");
        Console.WriteLine("titans-batch-4: registration ok for 15 collectible cards + 15 tokens/branches/actors");
    }

    // ---------------------------------------------------------------- MAGE / DRUID

    private static void UnchainedGladiator()
    {
        // No Elemental played last turn: draw exactly 1.
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        var card = Play(g, p, "TTN_475");
        Check(((Minion)card).Card.IsRace(Race.ELEMENTAL) && ((Minion)card).AttackDamage == 4 && ((Minion)card).Health == 4,
            "Unchained Gladiator is a 4/4 Elemental");
        Check(p.HandZone.Count == 1, "Battlecry draws 1 card with no Elemental played last turn, got " + p.HandZone.Count);

        // Two Elementals played last turn: draw 1 + 2 repeats = 3.
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        Play(g2, p2, "TTN_479");
        Play(g2, p2, "TTN_479");
        Core2026Proof.End(g2);
        Core2026Proof.End(g2);
        ClearHand(p2);
        Check(p2.NumElementalsPlayedLastTurn == 2, "fixture: two Elementals were played last turn, got " + p2.NumElementalsPlayedLastTurn);
        Play(g2, p2, "TTN_475");
        Check(p2.HandZone.Count == 3, "draws 1 card + one repeat per Elemental (1 + 2 = 3), got " + p2.HandZone.Count);
        Check(p2.HandZone.All(c => c.Card.Id == Yeti), "the repeated draws come from the deck");
    }

    private static void DiscipleOfEonar()
    {
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        var disciple = (Minion)Play(g, p, "TTN_503");
        Check(disciple.Card.ATK == 4 && disciple.Card.Health == 4 && disciple.Card.Rarity == Rarity.EPIC, "Disciple of Eonar is a 4/4 Druid Epic");
        Check(HasControllerEnchant(p, "TTN_503e"), "Battlecry attaches the Symbiotic controller actor");
        // Ancient of Growth normally chooses one branch; with both combined it summons three Treants, then transforms
        // those Treants into 5/5 Ancients with Taunt.
        Choose(g, p, "TTN_926", 0); // with Choose Both active the card is played as one combined (chooseOne 0) option
        Check(p.BoardZone.Count(m => m.Card.Id == "TTN_926") == 1, "Ancient of Growth is in play");
        Check(p.BoardZone.Count(m => m.Card.AssetId == 97457) == 3 && p.BoardZone.Count(m => m.Card.AssetId == 99806) == 0,
            "combined branch runs Summon three Treants then Transform your Treants: three 5/5 Ancients, no Treants left");
        Check(p.BoardZone.Where(m => m.Card.AssetId == 97457).All(m => m.AttackDamage == 5 && m.Health == 5 && m.HasTaunt),
            "the combined result is three 5/5 Timeless Ancients with Taunt");
        Check(!HasControllerEnchant(p, "TTN_503e"), "Symbiotic is consumed by the next Choose One card");

        // Next Choose One only uses the chosen branch again (no both-effects aura left).
        Check(!p.ChooseBoth && p.ControllerAuraEffects[GameTag.CHOOSE_BOTH] == 0,
            "no Choose Both aura remains after Symbiotic is consumed, both=" + p.ChooseBoth + " aura=" + p.ControllerAuraEffects[GameTag.CHOOSE_BOTH]);
        // Pick the transform branch with no Treants around: without both-effects it does nothing, whereas a still-active
        // Symbiotic would first summon Treants and then transform them into additional Ancients.
        Choose(g, p, "TTN_926", 2);
        Check(p.BoardZone.Count(m => m.Card.AssetId == 97457) == 3 && p.BoardZone.Count(m => m.Card.AssetId == 99806) == 0
            && p.BoardZone.Count == 6,
            "a later Choose One card uses only its selected branch (Ancients stay 3, no Treants; board = Disciple + two Ancient of Growth + 3 Ancients): Ancients="
            + p.BoardZone.Count(m => m.Card.AssetId == 97457) + " Treants=" + p.BoardZone.Count(m => m.Card.AssetId == 99806)
            + " board=" + p.BoardZone.Count);
    }

    private static void ForbiddenFruit()
    {
        // Branch 1: spend all 7 remaining Mana, gain 7 Attack this turn.
        var g = NewGame(p1: CardClass.DRUID); var p = g.Player1;
        Choose(g, p, "YOG_529", 1, usedMana: 3);
        Check(p.UsedMana == 10 && p.RemainingMana == 0, "Sinful Sampling spends all remaining Mana (3 + 7 = 10 used), got " + p.UsedMana + "/" + p.RemainingMana);
        Check(p.Hero.AttackDamage == 7, "gains Attack equal to the Mana spent (7), got " + p.Hero.AttackDamage);
        Check(HasEnchant(p.Hero, "YOG_529e"), "one-turn Forbidden Fruit actor attached to the hero");
        Core2026Proof.End(g);
        Check(p.Hero.AttackDamage == 0, "the gained Attack expires at end of turn, got " + p.Hero.AttackDamage);

        // Branch 2: spend all 6 remaining Mana, gain twice as much Armor (12).
        var g2 = NewGame(p1: CardClass.DRUID); var p2 = g2.Player1;
        Choose(g2, p2, "YOG_529", 2, usedMana: 4);
        Check(p2.UsedMana == 10 && p2.RemainingMana == 0, "Reject Temptation spends all remaining Mana (4 + 6 = 10 used), got " + p2.UsedMana);
        Check(p2.Hero.Armor == 12, "gains twice the Mana spent as Armor (2 x 6 = 12), got " + p2.Hero.Armor);
        Check(p2.Hero.AttackDamage == 0, "the Armor branch gives no Attack");
    }

    // ---------------------------------------------------------------- WARLOCK

    private static void ImprisonedHorror()
    {
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        ClearHand(p);
        var horror = Add(p, "TTN_462");
        Check(horror.Card.ATK == 4 && horror.Card.Health == 4 && horror.Card.Rarity == Rarity.EPIC, "Imprisoned Horror is a 4/4 Warlock Epic");
        Check(horror.Cost == 9, "Imprisoned Horror starts at 9 Mana, got " + horror.Cost);
        Play(g, p, "TTN_832"); // Trogg Exile: Battlecry deals 4 damage to your hero, on your turn
        g.AuraUpdate();
        Check(p.Hero.Damage == 4, "fixture: 4 own-turn damage taken");
        Check(horror.Cost == 5, "4 damage taken on your turns reduces Cost by 4 (9 -> 5), got " + horror.Cost);
        Core2026Proof.End(g); // opponent's turn
        var fireball = Add(g.Player2, Fireball);
        PlayEntity(g, g.Player2, fireball, p.Hero);
        Check(g.CurrentPlayer == g.Player2 && p.Hero.Damage == 10, "fixture: opponent dealt 6 damage to our hero on the opponent's turn");
        Core2026Proof.End(g); // back to player 1
        g.AuraUpdate();
        Check(horror.Cost == 5, "damage taken on the opponent's turn does not reduce the Cost (still 5), got " + horror.Cost);
        Play(g, p, "TTN_832"); // 4 more own-turn damage
        g.AuraUpdate();
        Check(p.Hero.Damage == 14, "fixture: 8 own-turn damage taken in total");
        Check(horror.Cost == 1, "8 own-turn damage reduces Cost by 8 (9 -> 1), got " + horror.Cost);
    }

    private static void Loken()
    {
        var g = NewGame(p1: CardClass.WARLOCK, p1Deck: PatternDeck(Yeti, Boar, Ogre));
        var p = g.Player1;
        ClearHand(p);
        p.BaseMana = 10; p.UsedMana = 0;
        var token = Add(p, "TTN_487");
        int deckBefore = p.DeckZone.Count;
        PlayEntity(g, p, token);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Loken opens a three-offer Discover from deck minions");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Collectible), "all offers are collectible minions: " + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct minion offers");
        int yetiOffer = p.Choice.Choices.FirstOrDefault(id => g.IdEntityDic[id].Card.Id == Yeti);
        Check(yetiOffer != 0, "the deck's Chillwind Yeti is one of the offers");
        PlayerDecisionProof.Answer(g, yetiOffer);
        Check(p.Choice == null, "Loken Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Yeti, "the chosen deck minion is drawn into hand");
        Check(p.DeckZone.Count == deckBefore - 1, "the chosen minion left the deck (drawn, not copied): " + deckBefore + " -> " + p.DeckZone.Count);
        var tentacle = p.BoardZone.SingleOrDefault(m => m.Card.AssetId == 100853);
        Check(tentacle != null && tentacle.Card.Id == "TTN_487t" && tentacle.AttackDamage == 4 && tentacle.Health == 5 && tentacle.HasTaunt,
            "an Escaped Tentacle is summoned with the chosen Yeti's stats (4/5) and Taunt");
        Check(p.BoardZone.Any(m => m.Card.Id == "TTN_487") && ((Minion)token).AttackDamage == 3 && ((Minion)token).Health == 3,
            "Loken itself is a 3/3 in play");
    }

    private static void ForgeOfWills()
    {
        var g = NewGame(p1: CardClass.WARLOCK); var p = g.Player1;
        ClearHand(p);
        var location = Play(g, p, "TTN_465");
        Check(location.Card.Type == CardType.LOCATION && p.BoardZone.GetLocations().Any(l => l.Id == location.Id),
            "Forge of Wills enters play as a Location");
        Check(p.UsedMana == 3, "Forge of Wills paid 3 Mana");
        var yeti = Summon(p, Yeti);
        var option = p.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source?.Id == location.Id && t.ActionTarget?.Id == yeti.Id);
        Check(option != null, "the Location offers activation on the friendly Yeti");
        Check(g.Process(option), "Forge of Wills activation accepted");
        g.DeathProcessingAndAuraUpdate();
        var giant = p.BoardZone.SingleOrDefault(m => m.Card.AssetId == 97624);
        Check(giant != null && giant.Card.Id == "TTN_465t" && giant.AttackDamage == 4 && giant.Health == 5 && giant.IsRush,
            "Forge of Wills summons an Ironbound Giant with the chosen minion's 4/5 stats and Rush");
        Check(p.BoardZone.GetLocations().Any(l => l.Id == location.Id), "the Location stays in play on cooldown");
        Check(yeti.Zone == p.BoardZone && yeti.AttackDamage == 4 && yeti.Health == 5, "the chosen minion is only read, not consumed or modified");

        // A buffed target passes its current stats to the Giant.
        var g2 = NewGame(p1: CardClass.WARLOCK); var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "TTN_465");
        var buffed = Summon(p2, Yeti);
        buffed.AttackDamage = 6;
        buffed.BaseHealth = 7;
        var option2 = p2.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source != null && t.Source.Card.Id == "TTN_465" && t.ActionTarget?.Id == buffed.Id);
        Check(option2 != null && g2.Process(option2), "second Forge of Wills activation accepted");
        var giant2 = p2.BoardZone.SingleOrDefault(m => m.Card.AssetId == 97624);
        Check(giant2 != null && giant2.AttackDamage == 6 && giant2.Health == 7 && giant2.IsRush,
            "the Giant copies the target's current buffed stats (6/7), got " + giant2?.AttackDamage + "/" + giant2?.Health);
    }

    // ---------------------------------------------------------------- HUNTER

    private static void AlwaysABiggerJormungar()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var yeti = Summon(p, Yeti);
        var croc = Summon(p.Opponent, Croc); // 2/3
        var spell = Add(p, "TTN_079");
        PlayEntity(g, p, spell, yeti);
        Check(yeti.AttackDamage == 6 && HasEnchant(yeti, "TTN_079e") && HasEnchant(yeti, "TTN_079e1"),
            "Jormungar gives +2 Attack (4 -> 6) and both Gift/Strength of the Hunt actors");
        Attack(g, yeti, croc);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(croc), "fixture: the 6-Attack Yeti kills the 2/3 Croc");
        Check(p.Opponent.Hero.Damage == 3, "excess damage (6 - 3 = 3) hits the enemy hero, got " + p.Opponent.Hero.Damage);
        Check(!IsDead(yeti) && yeti.Damage == 2 && yeti.Health == 3, "the Yeti survives the 2 retaliation at 3 Health, got " + yeti.Health);

        // Without the enchant, excess damage does not hit the enemy hero.
        var g2 = NewGame(p1: CardClass.HUNTER); var p2 = g2.Player1;
        var yeti2 = Summon(p2, Yeti);
        var croc2 = Summon(p2.Opponent, Croc);
        Attack(g2, yeti2, croc2);
        g2.DeathProcessingAndAuraUpdate();
        Check(IsDead(croc2) && p2.Opponent.Hero.Damage == 0, "a plain 4-Attack Yeti's excess 1 damage does not hit the enemy hero");
    }

    // ---------------------------------------------------------------- MAGNETIC / MECH

    private static void ContainmentUnit()
    {
        // Standalone: 7-mana 6/6 Mechanical; Deathrattle summons a random 8-Cost minion.
        var g = NewGame(); var p = g.Player1;
        ClearHand(p);
        var unit = Play(g, p, "TTN_700");
        Check(((Minion)unit).Card.IsRace(Race.MECHANICAL) && ((Minion)unit).AttackDamage == 6 && ((Minion)unit).Health == 6,
            "Containment Unit is a 6/6 Mechanical minion");
        Kill(g, (Minion)unit);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().Card.Cost == 8,
            "standalone Containment Unit Deathrattle summons a random 8-Cost minion, got " + string.Join(",", p.BoardZone.Select(m => m.Card.Id + ":" + m.Card.Cost)));

        // Magnetized onto a Mech: host gets +6/+6 and the official merge actor carrying the Deathrattle.
        var g2 = NewGame(); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3
        var token = Add(p2, "TTN_700");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Containment Unit can be dropped onto a friendly Mech");
        Check(token.Zone == p2.SetasideZone, "the merged Containment Unit leaves the board for SETASIDE");
        Check(host.AttackDamage == 8 && host.Health == 9 && HasEnchant(host, "TTN_700e1"),
            "host Harvest Golem got +6/+6 (2/3 -> 8/9) and the TTN_700e1 merge actor, got " + host.AttackDamage + "/" + host.Health);
        Kill(g2, host);
        g2.DeathProcessingAndAuraUpdate();
        Check(p2.BoardZone.Any(m => m.Card.Cost == 8),
            "when the magnetized host dies, TTN_700e1's Deathrattle summons a random 8-Cost minion; board=" + string.Join(",", p2.BoardZone.Select(m => m.Card.Id + ":" + m.Card.Cost)));
    }

    private static void InventOMatic()
    {
        var g = NewGame(); var p = g.Player1;
        var smith = Summon(p, "TTN_732");
        Check(smith.Card.ATK == 2 && smith.Card.Health == 3 && smith.Card.IsRace(Race.MECHANICAL), "Invent-o-matic is a 2/3 Mechanical minion");
        var yeti = Summon(p, Yeti);
        Check(!HasEnchant(yeti, "TTN_732e"), "normal minion summons do not trigger Invent-o-matic");
        var host = Summon(p, Golem); // 2/3
        var token = Add(p, "TTN_700"); // 6/6 Magnetic
        var option = MagneticDropOption(p, token, host);
        Check(option != null && g.Process(option), "Containment Unit magnetized onto Harvest Golem");
        Check(host.AttackDamage == 9 && host.Health == 10, "host gets +6/+6 merge and +1/+1 from Invent-o-matic (2/3 -> 9/10), got " + host.AttackDamage + "/" + host.Health);
        Check(HasEnchant(host, "TTN_732e") && EnchantCount(host, "TTN_732e") == 1 && HasEnchant(host, "TTN_700e1"),
            "host carries exactly one Eureka! (+1/+1) and the Containment Unit merge actor");
        Check(!HasEnchant(smith, "TTN_732e") && !HasEnchant(yeti, "TTN_732e"), "only the magnetized host is buffed");
        Kill(g, host);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Cost == 8), "the magnetized host still summons a random 8-Cost minion on death");
    }

    private static void NobleMinibot()
    {
        // Standalone: 2-mana 2/3 Mechanical; after it attacks, a random minion in hand gets +1/+1.
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        ClearHand(p);
        var handYeti = (Minion)Add(p, Yeti);
        var minibot = (Minion)Play(g, p, "TTN_852");
        Check(minibot.Card.ATK == 2 && minibot.Card.Health == 3 && minibot.Card.IsRace(Race.MECHANICAL), "Noble Minibot is a 2/3 Mechanical minion");
        Attack(g, minibot, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2, "fixture: minibot dealt 2 to the enemy hero");
        Check(handYeti.AttackDamage == 5 && handYeti.Health == 6 && HasEnchant(handYeti, "TTN_852e2"),
            "after attacking, the random minion in hand gets +1/+1 (Yeti 4/5 -> 5/6), got " + handYeti.AttackDamage + "/" + handYeti.Health);

        // Magnetized: host gets +2/+3 and inherits the attack trigger.
        var g2 = NewGame(p1: CardClass.PALADIN); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3
        var handYeti2 = (Minion)Add(p2, Yeti);
        var token = Add(p2, "TTN_852");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Noble Minibot can be magnetized onto Harvest Golem");
        Check(host.AttackDamage == 4 && host.Health == 6 && HasEnchant(host, "TTN_852e"),
            "host got +2/+3 from the merge (2/3 -> 4/6) and the TTN_852e merge actor, got " + host.AttackDamage + "/" + host.Health);
        Attack(g2, host, p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 4, "fixture: the 4-Attack host dealt 4 to the enemy hero");
        Check(handYeti2.AttackDamage == 5 && handYeti2.Health == 6 && HasEnchant(handYeti2, "TTN_852e2"),
            "the magnetized host's attack trigger gives the random hand minion +1/+1, got " + handYeti2.AttackDamage + "/" + handYeti2.Health);
    }

    private static void CoppertailSnoop()
    {
        // Standalone: 3-mana 4/3 Mechanical; whenever it attacks, get a Coin.
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        ClearHand(p);
        var snoop = (Minion)Play(g, p, "TTN_921");
        Check(snoop.Card.ATK == 4 && snoop.Card.Health == 3 && snoop.Card.IsRace(Race.MECHANICAL), "Coppertail Snoop is a 4/3 Mechanical minion");
        Attack(g, snoop, p.Opponent.Hero);
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Coin,
            "Coppertail Snoop gives a Coin when it attacks, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(p.Opponent.Hero.Damage == 4, "fixture: Snoop dealt 4 to the enemy hero");

        // Magnetized: host gets +4/+3 and inherits the attack trigger.
        var g2 = NewGame(p1: CardClass.ROGUE); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3
        var token = Add(p2, "TTN_921");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Coppertail Snoop can be magnetized onto Harvest Golem");
        Check(host.AttackDamage == 6 && host.Health == 6 && HasEnchant(host, "TTN_921e"),
            "host got +4/+3 from the merge (2/3 -> 6/6) and the TTN_921e merge actor, got " + host.AttackDamage + "/" + host.Health);
        ClearHand(p2);
        Attack(g2, host, p2.Opponent.Hero);
        Check(p2.HandZone.Count == 1 && p2.HandZone.Single().Card.Id == Coin,
            "the magnetized host's attack trigger gives a Coin, hand=" + string.Join(",", p2.HandZone.Select(c => c.Card.Id)));
        Check(p2.Opponent.Hero.Damage == 6, "fixture: the 6-Attack host dealt 6 to the enemy hero");
    }

    // ---------------------------------------------------------------- ROGUE / DEATH KNIGHT

    private static void PitStop()
    {
        var g = NewGame(p1: CardClass.ROGUE, p1Deck: PatternDeck(Golem, "TTN_852", "TTN_921"));
        var p = g.Player1;
        ClearHand(p);
        p.BaseMana = 10; p.UsedMana = 0;
        var card = Add(p, "TTN_728");
        int deckBefore = p.DeckZone.Count;
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Pit Stop opens a three-offer Discover from deck Mechs");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.IsRace(Race.MECHANICAL) && c.Collectible),
            "all offers are collectible Mechanical minions: " + string.Join(",", offers.Select(c => c.Id)));
        int golemOffer = p.Choice.Choices.FirstOrDefault(id => g.IdEntityDic[id].Card.Id == Golem);
        Check(golemOffer != 0, "the deck's Harvest Golem is one of the offers");
        PlayerDecisionProof.Answer(g, golemOffer);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Golem,
            "the chosen Mech is drawn into hand");
        var drawn = (Minion)p.HandZone.Single();
        Check(drawn.AttackDamage == 4 && drawn.Health == 4 && HasEnchant(drawn, "TTN_728e1"),
            "the chosen Harvest Golem gets +2/+1 (2/3 -> 4/4) with the Tuned Up actor, got " + drawn.AttackDamage + "/" + drawn.Health);
        Check(p.DeckZone.Count == deckBefore - 1, "the chosen Mech left the deck (drawn, not copied): " + deckBefore + " -> " + p.DeckZone.Count);
        Check(card.Zone == p.GraveyardZone, "Pit Stop is a spell and leaves play after resolving");
    }

    private static void NorthernNavigation()
    {
        // Frost offer: chosen spell drawn; random enemy minion Frozen.
        var g = NewGame(p1: CardClass.DEATHKNIGHT, p1Deck: PatternDeck(Windchill, Fireball, "TTN_722"));
        var p = g.Player1;
        ClearHand(p);
        var enemy = Summon(p.Opponent, Yeti);
        p.BaseMana = 10; p.UsedMana = 0;
        var card = Add(p, "TTN_735");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Northern Navigation opens a three-offer Discover from deck spells");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c.Collectible), "all offers are collectible spells: " + string.Join(",", offers.Select(c => c.Id)));
        int frostOffer = p.Choice.Choices.FirstOrDefault(id => g.IdEntityDic[id].Card.Id == Windchill);
        Check(frostOffer != 0, "the deck's Frost spell (Windchill) is one of the offers");
        PlayerDecisionProof.Answer(g, frostOffer);
        Check(p.Choice == null, "Northern Navigation Discover resolved");
        Check(p.HandZone.Any(c => c.Card.Id == Windchill), "the chosen Frost spell is drawn into hand");
        Check(enemy.IsFrozen, "choosing a Frost spell Freezes the random enemy minion");
        Check(card.Zone == p.GraveyardZone, "Northern Navigation is a spell");

        // Non-Frost offer: spell drawn, no Freeze.
        var g2 = NewGame(p1: CardClass.DEATHKNIGHT, p1Deck: PatternDeck(Windchill, Fireball, "TTN_722"));
        var p2 = g2.Player1;
        ClearHand(p2);
        var enemy2 = Summon(p2.Opponent, Yeti);
        p2.BaseMana = 10; p2.UsedMana = 0;
        var card2 = Add(p2, "TTN_735");
        PlayEntity(g2, p2, card2);
        Check(p2.Choice != null, "second Northern Navigation opens a Discover");
        int fireOffer = p2.Choice.Choices.FirstOrDefault(id => g2.IdEntityDic[id].Card.Id == Fireball);
        Check(fireOffer != 0, "the non-Frost spell (Fireball) is offered");
        PlayerDecisionProof.Answer(g2, fireOffer);
        Check(p2.HandZone.Any(c => c.Card.Id == Fireball), "the chosen non-Frost spell is drawn into hand");
        Check(!enemy2.IsFrozen, "choosing a non-Frost spell does not Freeze an enemy minion");
    }

    private static void FrozenOver()
    {
        var g = NewGame(p1: CardClass.DEATHKNIGHT); var p = g.Player1;
        ClearHand(p);
        ClearHand(g.Player2);
        p.BaseMana = 10; p.UsedMana = 0;
        var card = Add(p, "TTN_744");
        PlayEntity(g, p, card);
        Check(p.HandZone.Count == 2, "Frozen Over makes the caster draw 2 cards, hand=" + p.HandZone.Count);
        Check(g.Player2.HandZone.Count == 2, "Frozen Over makes the opponent draw 2 cards, hand=" + g.Player2.HandZone.Count);
        var locked = g.Player2.HandZone.ToArray();
        Check(locked.All(h => HasEnchant(h, "TTN_744e1")), "each card the opponent drew carries Frozen Solid");
        Check(locked.All(h => PlayLockRules.BlocksPlay(h)), "the opponent's two drawn cards cannot be played");
        Check(p.HandZone.All(h => !PlayLockRules.BlocksPlay(h) && !HasEnchant(h, "TTN_744e1")), "the caster's own drawn cards are not locked");

        Core2026Proof.End(g); // opponent's turn begins: normal turn draw adds a third card
        var p2 = g.Player2;
        Check(g.CurrentPlayer == p2 && p2.HandZone.Count == 3, "opponent's turn: the two locked cards plus the normal turn draw, got " + p2.HandZone.Count);
        p2.BaseMana = 10; p2.UsedMana = 0; p2.TemporaryMana = 0;
        var playable = p2.Options().OfType<PlayCardTask>().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD)
            .Select(t => t.Source?.Id ?? 0).Distinct().ToArray();
        var lockedIds = locked.Select(h => h.Id).ToArray();
        Check(lockedIds.All(id => !playable.Contains(id)), "the Frozen Solid cards are not offered as play options next turn");
        var unlocked = p2.HandZone.Single(h => !lockedIds.Contains(h.Id));
        Check(playable.Contains(unlocked.Id), "the normal turn draw is offered as a play option");

        Core2026Proof.End(g); // opponent's next turn ends: the locks expire
        Check(locked.All(h => !PlayLockRules.BlocksPlay(h)), "Frozen Solid expires at the end of the opponent's next turn");
        Check(locked.All(h => !HasEnchant(h, "TTN_744e1")), "the Frozen Solid actors are removed after expiry");
    }

    // ---------------------------------------------------------------- YOGG-SARON MINI-SET

    private static void SoulburnerVaria()
    {
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        ClearHand(p);
        var varia = Summon(p, "YOG_520");
        Check(varia.Card.ATK == 1 && varia.Card.Health == 5 && varia.Card.IsRace(Race.UNDEAD), "Soulburner Varia is a 1/5 Undead");
        var undead = Summon(p, "YOG_512"); // Sickly Grimewalker: 3-mana 2/4 Undead
        Check(undead.Card.IsRace(Race.UNDEAD), "fixture: friendly Undead on the board");
        ClearHand(p);
        Kill(g, undead);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.Hero.Damage == 2, "a friendly Undead death deals 2 damage to the enemy hero, got " + p.Opponent.Hero.Damage);
        Check(p.HandZone.Count == 1, "Varia adds one random Shadow Priest spell to hand, hand=" + p.HandZone.Count);
        var got = p.HandZone.Single().Card;
        Check(got.Type == CardType.SPELL && got.Class == CardClass.PRIEST && got[GameTag.SPELL_SCHOOL] == 6 && got.Collectible,
            "the generated card is a collectible Shadow Priest spell: " + got.Id);
        Check(varia.Zone == p.BoardZone && p.Hero.Damage == 0, "Varia remains in play and the friendly hero is unharmed");

        ClearHand(p);
        var yeti = Summon(p, Yeti);
        Kill(g, yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.Hero.Damage == 2 && p.HandZone.Count == 0, "a non-Undead friendly death does not trigger Varia");
    }
}
