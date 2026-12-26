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

// TITANS second collectible batch (WildTitansBatchB): draw/attack/summon/turn triggers, cost rules, Discover
// recipes, the Summoned-When-Drawn giant token and the remaining non-Forge Yogg-Saron mini-set cards.
internal static class TitansBatch2Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar: 1-mana 1/1 Charge
    private const string Croc = "CS2_120";     // River Crocolisk: 2-mana 2/3 Beast
    private const string Ogre = "CS2_200";     // Boulderfist Ogre: 6-mana 6/7
    private const string Golem = "EX1_556";    // Harvest Golem: 3-mana 2/3 Mechanical
    private const string Fireball = "CS2_029"; // 4-mana Fire spell
    private const string Bolt = "EX1_238";     // 1-mana Overload: (1) spell
    private const string FireTyrant = "TTN_083t";
    private const string ValkyrChampion = "TTN_470t";
    private const string Chimaera = "YOG_506t";

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch-2")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_479 Flame Revenant", FlameRevenant),
            ("TTN_080 Fable Stablehand", FableStablehand),
            ("TTN_078 Observer of Myths", ObserverOfMyths),
            ("TTN_081 Awakening Tremors", AwakeningTremors),
            ("TTN_083 Son of Hodir", SonOfHodir),
            ("TTN_095 Aqua Archivist", AquaArchivist),
            ("TTN_468 Steam Guardian", SteamGuardian),
            ("TTN_469 Stoneskin Armorer", StoneskinArmorer),
            ("TTN_470 Trial by Fire", TrialByFire),
            ("TTN_711 Saronite Tol'vir", SaroniteTolvir),
            ("TTN_715 Time-Lost Protodrake", TimeLostProtodrake),
            ("TTN_723 Tram Operator", TramOperator),
            ("TTN_731 Careless Mechanist", CarelessMechanist),
            ("TTN_833 Disciple of Golganneth", DiscipleOfGolganneth),
            ("TTN_835 Thorim, Stormlord", ThorimStormlord),
            ("TTN_859 Fate Splitter", FateSplitter),
            ("TTN_925 Kaja'mite Creation", KajamiteCreation),
            ("YOG_410 Assembly Line", AssemblyLine),
            ("YOG_501 Battleworn Faceless", BattlewornFaceless),
            ("YOG_506 Twisted Frostwing", TwistedFrostwing),
            ("YOG_509 Keeper's Strength", KeepersStrength),
            ("YOG_510 Alarmed Securitybot", AlarmedSecuritybot),
            ("YOG_513 Sinister Soulcage", SinisterSoulcage),
            ("YOG_519 Tainted Remnant", TaintedRemnant),
            ("YOG_524 Shock Hopper", ShockHopper)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e.Message); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch-2 " + failure);
            throw new Exception("titans-batch-2: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch-2: 25 TITANS/YOG cards (+4 tokens, 10 enchantments) registered and behaviour proven "
            + "(draw/attack/summon/turn triggers, next-card cost rules, Discover pools, Summoned-When-Drawn, random Overload, corpses, transform copy)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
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

    private static void PlayCard(Game g, Controller p, IPlayable card, int usedMana = 0, ICharacter target = null)
    {
        p.BaseMana = 10; p.UsedMana = usedMana; p.TemporaryMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        Check(task != null, "legal play missing: " + card.Card.Id);
        Check(g.Process(task), "legal play rejected: " + card.Card.Id);
    }

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    private static bool HasEnchant(IPlayable p, string id) => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var ids = new[]
        {
            "TTN_479", "TTN_080", "TTN_078", "TTN_081", "TTN_083", "TTN_095", "TTN_468", "TTN_469", "TTN_470",
            "TTN_711", "TTN_715", "TTN_723", "TTN_731", "TTN_833", "TTN_835", "TTN_859", "TTN_925",
            "YOG_410", "YOG_501", "YOG_506", "YOG_509", "YOG_510", "YOG_513", "YOG_519", "YOG_524"
        };
        foreach (string id in ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools && card.Collectible
                && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
        }
        foreach (string id in new[] { "TTN_081t", ValkyrChampion, FireTyrant, Chimaera })
        {
            var token = Cards.FromId(id);
            Check(token != null && token.Implemented && !token.Collectible && token.ExcludeFromLegacyRandomPools
                && (int)token.Set == Titans, "registered noncollectible TITANS token: " + id);
        }
        foreach (string id in new[] { "TTN_479e", "TTN_080e1", "TTN_078e", "TTN_468e", "TTN_470e", "TTN_833e", "YOG_509e", "YOG_510e", "YOG_510e2", "YOG_513e" })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.ENCHANTMENT && card.Implemented && !card.Collectible
                && card.Power?.Enchant != null, "registered enchantment actor: " + id);
        }
        Check(Cards.FromId("TTN_479e").Power.Enchant.Effects.Length == 2, "TTN_479e is +1/+1");
        Check(Cards.FromId("TTN_078e").Power.Enchant.Effects.Single().Tag == GameTag.ATK, "TTN_078e is +1 Attack");
        Check(Cards.FromId("TTN_468e").Power.Enchant.Effects.Single().Tag == GameTag.COST, "TTN_468e reduces Cost");
        Check(Cards.FromId("YOG_510e").Power.Enchant.Effects.Length == 2 && Cards.FromId("YOG_510e2").Power.Enchant.Effects.Single().Tag == GameTag.COST,
            "YOG_510e sets 5/5 and YOG_510e2 sets Cost 5");
        Check(Cards.FromId("TTN_083").Power.PowerTask != null && Cards.FromId(FireTyrant).Power.TopdeckTask != null
            && Cards.FromId(FireTyrant)[(GameTag)3128] == 1, "Frost Tyrant is wired as Summoned When Drawn");
        Check(Cards.FromId(ValkyrChampion).Power.DeathrattleTask != null && Cards.FromId(Chimaera).Power != null,
            "Val'kyr Champion Deathrattle and Chimaera token installed");
        Check(Cards.FromId("TTN_470").Power.PowerTask is SummonTask && Cards.FromId("TTN_081").Power.PowerTask is AddCardTo
            && Cards.FromId("TTN_925").Power.PowerTask is DecisionBattlecryTask && Cards.FromId("YOG_410").Power.PowerTask is DecisionSpellTask,
            "Trial by Fire / Awakening Tremors / Discover recipes installed");
        Check(Cards.FromId("TTN_711").Power.Trigger.Type == TriggerType.ATTACK && Cards.FromId("TTN_711").Power.Trigger.TriggerSource == TriggerSource.SELF_AS_TARGET,
            "TTN_711 listens for being attacked");
        Check(Cards.FromId("TTN_715").Power.Trigger.Type == TriggerType.DRAW && Cards.FromId("TTN_715").Power.Trigger.TriggerActivation == TriggerActivation.HAND,
            "TTN_715 listens for its own draw from hand");
        Check(Cards.FromId("TTN_731").Power.Trigger.Type == TriggerType.DRAW && Cards.FromId("TTN_833").Power.Trigger.Type == TriggerType.TURN_END,
            "TTN_731 draw trigger and TTN_833 turn-end trigger installed");
        Check(Cards.FromId("TTN_479").Power.Trigger.Type == TriggerType.AFTER_SUMMON && Cards.FromId("TTN_078").Power.Trigger.Type == TriggerType.AFTER_SUMMON,
            "Elemental/Attack-comparison summon triggers installed");
        Console.WriteLine("titans-batch-2: registration ok for 25 collectible cards + 4 tokens + 10 enchantments");
    }

    // ---------------------------------------------------------------- HUNTER

    private static void FlameRevenant()
    {
        var g = NewGame(); var p = g.Player1;
        var flame = Summon(p, "TTN_479");
        Check(flame.Card.ATK == 2 && flame.Card.Health == 3 && flame.Card.IsRace(Race.ELEMENTAL), "TTN_479 is a 2/3 Elemental");
        var yeti = Summon(p, Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "summoning a non-Elemental gets no buff");
        var second = Summon(p, "TTN_479");
        Check(second.AttackDamage == 3 && second.Health == 4 && HasEnchant(second, "TTN_479e"),
            "a later friendly Elemental gets +1/+1 from the first Flame Revenant, got " + second.AttackDamage + "/" + second.Health);
        Check(flame.AttackDamage == 2 && flame.Health == 3, "the trigger does not buff the Flame Revenant itself");
        var wave = Summon(p, "TTN_833t"); // 3/3 Elemental
        Check(wave.AttackDamage == 5 && wave.Health == 5, "two Flame Revenants each give +1/+1 to a newly summoned Elemental (3/3 -> 5/5), got " + wave.AttackDamage + "/" + wave.Health);
        Check(yeti.AttackDamage == 4, "non-Elementals remain untouched");
    }

    private static void FableStablehand()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var card = Play(g, p, "TTN_080");
        var m = (Minion)card;
        Check(m.AttackDamage == 3 && m.Health == 3 && m.IsRush, "TTN_080 is a 3/3 with Rush and no buff without a 4-Attack minion");
        Check(!HasEnchant(m, "TTN_080e1"), "no TTN_080e1 when the condition fails");

        var g2 = NewGame(p1: CardClass.HUNTER); var p2 = g2.Player1;
        var yeti = Summon(p2, Yeti); // 4 Attack
        var buffed = (Minion)Play(g2, p2, "TTN_080");
        Check(yeti.AttackDamage == 4, "fixture: Yeti is a 4-Attack minion");
        Check(buffed.AttackDamage == 5 && buffed.Health == 5 && buffed.IsRush
            && HasEnchant(buffed, "TTN_080e1"), "TTN_080 gains +2/+2 with a 4+ Attack minion controlled, got " + buffed.AttackDamage + "/" + buffed.Health);
    }

    private static void ObserverOfMyths()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var observer = Summon(p, "TTN_078");
        Check(observer.Card.ATK == 1 && observer.Card.Health == 4 && observer.AttackDamage == 1, "TTN_078 is a 1/4");
        var yeti = Summon(p, Yeti); // 4 > 1: all friendly +1 Attack
        Check(observer.AttackDamage == 2 && yeti.AttackDamage == 5,
            "summoning a 4-Attack Yeti buffs all friendly minions by +1 Attack (Observer 2, Yeti 5), got " + observer.AttackDamage + "/" + yeti.AttackDamage);
        var boar = Summon(p, Boar); // 1 > 2 false
        Check(boar.AttackDamage == 1 && observer.AttackDamage == 2, "a 1-Attack Boar does not exceed the Observer's 2 Attack");
        var croc = Summon(p, Croc); // 2 > 2 false
        Check(croc.AttackDamage == 2 && observer.AttackDamage == 2, "equal Attack does not trigger the Observer");
        var ogre = Summon(p, Ogre); // 6 > 2 true: all friendly +1
        Check(observer.AttackDamage == 3 && yeti.AttackDamage == 6 && boar.AttackDamage == 2
            && croc.AttackDamage == 3 && ogre.AttackDamage == 7,
            "a bigger summon buffs every friendly minion including previously small ones, got " + string.Join("/", new[] { observer, yeti, boar, croc, ogre }.Select(m => m.AttackDamage)));
        Check(HasEnchant(observer, "TTN_078e"), "buff uses the official TTN_078e actor");
    }

    private static void AwakeningTremors()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        Play(g, p, "TTN_081");
        Check(p.HandZone.Count == 3, "TTN_081 adds three Worms to hand, got " + p.HandZone.Count);
        Check(p.HandZone.All(c => c.Card.Id == "TTN_081t" && c.Card.AssetId == 97097 && c.Card.Type == CardType.MINION
            && !c.Card.Collectible && c.Card.IsRace(Race.BEAST) && c.Card.ATK == 4 && c.Card.Health == 1 && c.Cost == 1),
            "each Worm is a 1-Cost 4/1 Beast token (Bursting Jormungar)");
        Check(p.BoardZone.Count == 0, "Awakening Tremors itself is a spell and leaves no body");
        PlayCard(g, p, p.HandZone.First(), usedMana: 0, target: null);
        Check(p.BoardZone.Count == 1 && p.BoardZone.Single().AttackDamage == 4 && p.BoardZone.Single().Health == 1,
            "a Worm can be played for its printed 1 Mana as a 4/1");
    }

    private static void SonOfHodir()
    {
        var g = NewGame(); var p = g.Player1;
        var card = Add(p, "TTN_083");
        int deckBefore = p.DeckZone.Count;
        PlayEntity(g, p, card);
        Check(p.BoardZone.Single().Card.Id == "TTN_083" && p.BoardZone.Single().AttackDamage == 8 && p.BoardZone.Single().Health == 8,
            "TTN_083 is an 8/8 in play");
        Check(p.DeckZone.Count == deckBefore + 4, "Battlecry shuffles four Giants into the deck, deck " + deckBefore + " -> " + p.DeckZone.Count);
        var tyrants = p.DeckZone.Where(c => c.Card.Id == FireTyrant).ToArray();
        Check(tyrants.Length == 4 && tyrants.All(c => c.Card.AssetId == 97529 && !c.Card.Collectible && c.Card.ATK == 8
            && c.Card.Health == 8 && c[(GameTag)3128] == 1 && c.Card.Power.TopdeckTask != null),
            "the four shuffled cards are 8/8 Frost Tyrants with the Summoned-When-Drawn tag and TopdeckTask");
        // Force one Tyrant to be the next draw.
        p.DeckZone.PutOnTop(tyrants[0]);
        Generic.Draw(p);
        var summoned = p.BoardZone.Where(m => m.Card.AssetId == 97529).ToArray();
        Check(summoned.Length == 1 && summoned[0].AttackDamage == 8 && summoned[0].Health == 8 && !IsDead(summoned[0]),
            "drawing a Frost Tyrant summons it as an 8/8");
        Check(!p.HandZone.Any(c => c.Card.Id == FireTyrant), "the drawn Tyrant does not stay in hand");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Yeti, "drawing the Tyrant draws a replacement card");
        Check(p.DeckZone.Count == deckBefore + 2, "deck after the Tyrant draw and replacement draw = before + 2, got " + p.DeckZone.Count);
        Check(p.DeckZone.Count(c => c.Card.Id == FireTyrant) == 3, "three Frost Tyrants remain in the deck");
    }

    // ---------------------------------------------------------------- MAGE

    private static void AquaArchivist()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        var archivist = Play(g, p, "TTN_095");
        Check(((Minion)archivist).AttackDamage == 2 && ((Minion)archivist).Health == 2 && ((Minion)archivist).Card.IsRace(Race.ELEMENTAL),
            "TTN_095 is a 2/2 Elemental");
        var flame = Add(p, "TTN_479"); // 2-mana Elemental
        Check(flame.Cost == 0, "the next Elemental (Flame Revenant 2 Mana) costs 0, got " + flame.Cost);
        var yeti = Add(p, Yeti);
        Check(yeti.Cost == 4, "a non-Elemental card is not discounted");
        PlayCard(g, p, yeti, usedMana: 0);
        Check(yeti.Zone == p.BoardZone, "fixture: Yeti played");
        Check(flame.Cost == 0, "playing a non-Elemental does not consume the next-Elemental discount, got " + flame.Cost);
        PlayCard(g, p, flame, usedMana: 0);
        Check(p.UsedMana == 0 && flame.Zone == p.BoardZone, "the discounted Elemental is played for 0 Mana");
        Check(p.BoardZone.Any(m => m.Card.Id == "TTN_479"), "Flame Revenant entered play");
    }

    // ---------------------------------------------------------------- WARRIOR

    private static void SteamGuardian()
    {
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        p.DeckZone.PutOnTop(Entity.FromCard(p, Cards.FromId(Fireball)));
        var card = Play(g, p, "TTN_468");
        Check(((Minion)card).AttackDamage == 3 && ((Minion)card).Health == 3 && ((Minion)card).Card.IsRace(Race.ELEMENTAL),
            "TTN_468 is a 3/3 Elemental");
        var fire = p.HandZone.SingleOrDefault(c => c.Card.Id == Fireball);
        Check(fire != null, "Battlecry draws a spell from the deck (Fireball)");
        Check(fire.Cost == 3 && HasEnchant(fire, "TTN_468e"),
            "the drawn Fire spell is the random Fire spell in hand and costs 1 less (4->3), got " + fire.Cost);
        Check(p.UsedMana == 3, "TTN_468 paid 3 Mana");
    }

    private static void StoneskinArmorer()
    {
        // No Armor change this turn: no draw.
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        Play(g, p, "TTN_469");
        Check(p.HandZone.Count == 0, "TTN_469 draws nothing when Armor did not change this turn");

        // Armor gained this turn: draw 2.
        var g2 = NewGame(p1: CardClass.WARRIOR); var p2 = g2.Player1;
        Play(g2, p2, "EX1_606"); // Shield Block: gain 5 Armor, draw a card
        Check(p2.Hero.Armor == 5, "fixture: Shield Block gained 5 Armor");
        ClearHand(p2);
        var armorer = Play(g2, p2, "TTN_469");
        Check(((Minion)armorer).AttackDamage == 2 && ((Minion)armorer).Health == 2, "TTN_469 is a 2/2");
        Check(p2.HandZone.Count == 2 && p2.HandZone.All(c => c.Card.Id == Yeti),
            "TTN_469 draws 2 cards after Armor was gained this turn, got " + p2.HandZone.Count);

        // Armor lost to combat damage on the controller's own turn: draw 2.
        var g3 = NewGame(p1: CardClass.WARRIOR); var p3 = g3.Player1;
        Play(g3, p3, "EX1_606");
        ClearHand(p3);
        Core2026Proof.End(g3);
        Core2026Proof.End(g3); // back to player 1's next turn
        ClearHand(p3);
        Check(p3.Hero.Armor == 5, "fixture: 5 Armor carried into the next turn");
        Summon(p3.Opponent, Boar);
        Play(g3, p3, "CS2_106"); // Fiery War Axe 2/2 weapon
        Check(p3.Hero.Weapon != null, "fixture: equipped a plain weapon");
        HeroAttack(g3, p3, p3.Opponent.BoardZone.Single());
        Check(p3.Hero.Armor == 4, "fixture: the 1 attack of the Boar consumed 1 Armor, got " + p3.Hero.Armor);
        ClearHand(p3);
        Play(g3, p3, "TTN_469");
        Check(p3.HandZone.Count == 2, "TTN_469 draws 2 when Armor was lost this turn, got " + p3.HandZone.Count);
    }

    private static void TrialByFire()
    {
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        Play(g, p, "TTN_470");
        var tokens = p.BoardZone.Where(m => m.Card.AssetId == 97069).ToArray();
        Check(tokens.Length == 5, "TTN_470 summons five Val'kyr Champions, got " + tokens.Length);
        Check(tokens.All(m => m.Card.Id == ValkyrChampion && m.AttackDamage == 1 && m.Health == 1 && m.IsRush
            && m.Card.IsRace(Race.UNDEAD) && m.Card.Deathrattle), "each is a 1/1 Undead with Rush and Deathrattle");
        Check(p.UsedMana == 7, "TTN_470 paid 7 Mana");
        var first = tokens[0];
        Kill(g, first);
        var remaining = tokens.Skip(1).ToArray();
        Check(IsDead(first) && remaining.All(m => m.Zone == p.BoardZone && m.AttackDamage == 2 && m.Health == 2
            && HasEnchant(m, "TTN_470e")),
            "when one Val'kyr Champion dies, each of the other four gets +1/+1 (2/2)");
        Kill(g, remaining[0]);
        var lastThree = remaining.Skip(1).ToArray();
        Check(lastThree.All(m => m.Zone == p.BoardZone && m.AttackDamage == 3 && m.Health == 3),
            "a second death gives the remaining three another +1/+1 (3/3), got " + string.Join("/", lastThree.Select(m => m.AttackDamage + "x" + m.Health)));
    }

    // ---------------------------------------------------------------- NEUTRAL

    private static void SaroniteTolvir()
    {
        var g = NewGame(); var p = g.Player1;
        var tolvir = Summon(p, "TTN_711");
        Check(tolvir.Card.ATK == 3 && tolvir.Card.Health == 5 && tolvir.HasTaunt, "TTN_711 is a 3/5 with Taunt");
        var attacker = Summon(p.Opponent, Yeti);
        Core2026Proof.End(g); // opponent's turn
        Check(g.CurrentPlayer == p.Opponent, "fixture: opponent is attacking");
        ClearHand(p);
        Attack(g, attacker, tolvir);
        Check(tolvir.Zone == p.BoardZone && tolvir.Damage == 4, "fixture: Tol'vir survived the Yeti's 4 damage");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Yeti,
            "TTN_711 draws a card when it is attacked, got hand " + p.HandZone.Count);
        Check(attacker.Damage == 3, "fixture: the attacker took the 3 retaliation damage");
    }

    private static void TimeLostProtodrake()
    {
        var g = NewGame(); var p = g.Player1;
        ClearHand(p);
        p.DeckZone.PutOnTop(Entity.FromCard(p, Cards.FromId("TTN_715")));
        Generic.Draw(p);
        Check(p.HandZone.Any(c => c.Card.Id == "TTN_715"), "drew Time-Lost Protodrake");
        Check(p.HandZone.Count == 2, "drawing TTN_715 adds one random Dragon to hand, hand size " + p.HandZone.Count);
        Check(p.HandZone.All(c => c.Card.IsRace(Race.DRAGON) && c.Card.Collectible),
            "the added card is a collectible Dragon (both hand cards are Dragons)");
        Check(Cards.FromId("TTN_715").ATK == 4 && Cards.FromId("TTN_715").Health == 5 && Cards.FromId("TTN_715").Taunt,
            "Time-Lost Protodrake is a 4/5 Taunt Dragon");
    }

    private static void TramOperator()
    {
        var g = NewGame(); var p = g.Player1;
        p.DeckZone.PutOnTop(Entity.FromCard(p, Cards.FromId(Golem)));
        var card = Play(g, p, "TTN_723");
        Check(((Minion)card).Card.IsRace(Race.MECHANICAL) && ((Minion)card).AttackDamage == 4 && ((Minion)card).Health == 4,
            "TTN_723 is a 4/4 Mech");
        var golem = p.HandZone.SingleOrDefault(c => c.Card.Id == Golem);
        Check(golem != null, "Battlecry draws a Mech from the deck (Harvest Golem)");
        Check(golem.Cost == 1, "the next Mech costs 2 less (Harvest Golem 3->1), got " + golem.Cost);
        var yeti = Add(p, Yeti);
        Check(yeti.Cost == 4, "non-Mech cards are not discounted");
        PlayCard(g, p, yeti, usedMana: 0);
        Check(golem.Cost == 1, "playing a non-Mech does not consume the next-Mech discount, got " + golem.Cost);
        PlayCard(g, p, golem, usedMana: 0);
        Check(p.UsedMana == 1 && golem.Zone == p.BoardZone, "the discounted Mech is played for 1 Mana, got " + p.UsedMana);
    }

    private static void CarelessMechanist()
    {
        // Same turn: first draw survives, second draw destroys it.
        var g = NewGame(); var p = g.Player1;
        var m = Summon(p, "TTN_731");
        Check(m.Card.ATK == 4 && m.Card.Health == 5, "TTN_731 is a 4/5");
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate();
        Check(m.Zone == p.BoardZone && !IsDead(m), "TTN_731 survives the first card drawn in a turn");
        Generic.Draw(p);
        g.DeathProcessingAndAuraUpdate();
        Check(m.Zone == p.GraveyardZone, "TTN_731 is destroyed after the second card drawn in the same turn, zone=" + m.Zone?.Type);

        // Turn boundary: normal turn draw counts as the first card of the new turn; one more draw destroys it.
        var g2 = NewGame(); var p2 = g2.Player1;
        var m2 = Summon(p2, "TTN_731");
        Generic.Draw(p2);
        Core2026Proof.End(g2);
        Core2026Proof.End(g2); // player 1's next turn starts: normal draw is the first card this turn
        Check(p2.NumCardsDrawnThisTurn == 1, "fixture: turn-start normal draw is the first card this turn, got " + p2.NumCardsDrawnThisTurn);
        Check(m2.Zone == p2.BoardZone && !IsDead(m2), "the first card drawn in a new turn does not destroy TTN_731");
        Generic.Draw(p2);
        g2.DeathProcessingAndAuraUpdate();
        Check(m2.Zone == p2.GraveyardZone, "the second card drawn in the new turn destroys TTN_731");
    }

    private static void DiscipleOfGolganneth()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        var bolt = Add(p, Bolt);        // 1-mana Overload spell
        var yeti = Add(p, Yeti);        // non-Overload card
        var disciple = Summon(p, "TTN_833");
        Check(disciple.Card.ATK == 2 && disciple.Card.Health == 3, "TTN_833 is a 2/3");
        Core2026Proof.End(g);
        Check(bolt.Cost == 0 && HasEnchant(bolt, "TTN_833e"),
            "at end of turn the random Overload card in hand is reduced by 1 (Bolt 1->0), got " + bolt.Cost);
        Check(yeti.Cost == 4 && !HasEnchant(yeti, "TTN_833e"),
            "non-Overload cards in hand are untouched, Yeti cost " + yeti.Cost);

        // No Overload card in hand: nothing happens, no random event.
        var g2 = NewGame(p1: CardClass.SHAMAN); var p2 = g2.Player1;
        var plainYeti = Add(p2, Yeti);
        Summon(p2, "TTN_833");
        Core2026Proof.End(g2);
        Check(plainYeti.Cost == 4, "no Overload card in hand leaves all costs unchanged, got " + plainYeti.Cost);
    }

    private static void ThorimStormlord()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        Play(g, p, "TTN_722");
        Play(g, p, "TTN_722");
        Check(p.OverloadOwed == 2 && p.OverloadLocked == 0, "fixture: two Overload (1) spells leave 2 Overload owed");
        Core2026Proof.End(g);
        Core2026Proof.End(g); // player 1's next turn: the owed Overload locks
        Check(g.CurrentPlayer == p && p.OverloadLocked == 2 && p.OverloadOwed == 0,
            "fixture: 2 Mana Crystals are Overloaded on the next turn, locked=" + p.OverloadLocked);
        ClearHand(p);
        var thorim = Play(g, p, "TTN_835");
        Check(((Minion)thorim).AttackDamage == 3 && ((Minion)thorim).Health == 4, "TTN_835 is a 3/4 Legendary minion in play");
        Check(p.OverloadLocked == 0, "Thorim unlocks the Overloaded Mana Crystals, locked=" + p.OverloadLocked);
        Check(p.HandZone.Count == 2, "Thorim draws that many cards (2), got " + p.HandZone.Count);
        Check(p.UsedMana == 3 && p.RemainingMana == 7,
            "after paying 3 Mana with the 2 locked crystals unlocked: UsedMana=3, RemainingMana=7, got " + p.UsedMana + "/" + p.RemainingMana);

        // No Overload: draws nothing and does not touch the board.
        var g2 = NewGame(p1: CardClass.SHAMAN); var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "TTN_835");
        Check(p2.HandZone.Count == 0 && p2.OverloadLocked == 0, "Thorim draws 0 with no Overloaded Mana Crystals, hand=" + p2.HandZone.Count);
    }

    private static void FateSplitter()
    {
        var g = NewGame(); var p = g.Player1;
        var splitter = Summon(p, "TTN_859");
        Check(splitter.Card.ATK == 3 && splitter.Card.Health == 3 && splitter.Card.Deathrattle, "TTN_859 is a 3/3 with Deathrattle");
        Core2026Proof.End(g); // opponent's turn
        var fireball = Add(g.Player2, Fireball);
        PlayEntity(g, g.Player2, fireball, p.Hero);
        Check(p.Hero.Damage == 6, "fixture: opponent played Fireball at our hero");
        Core2026Proof.End(g); // back to player 1
        ClearHand(p);
        Kill(g, splitter);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Fireball,
            "TTN_859 Deathrattle gives a copy of the last card the opponent played (Fireball), hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
    }

    // ---------------------------------------------------------------- DISCOVER RECIPES

    private static void KajamiteCreation()
    {
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var card = Add(p, "TTN_925");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "TTN_925 opens a three-offer Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.SPELL && c.Collectible && c.Cost <= 3 && c.Class != CardClass.ROGUE),
            "all offers are spells from another class costing (3) or less: " + string.Join(",", offers.Select(c => c.Id + ":" + c.Cost + ":" + c.Class)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct offers");
        int chosenId = p.Choice.Choices[1];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId
            && p.HandZone.Single().Card.Type == CardType.SPELL, "the chosen other-class spell is added to hand");
        Check(card.Zone == p.BoardZone && ((Minion)card).AttackDamage == 3 && ((Minion)card).Health == 2, "TTN_925 enters play as a 3/2 after the Discover");
    }

    private static void AssemblyLine()
    {
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var card = Add(p, "YOG_410");
        PlayEntity(g, p, card);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "YOG_410 opens a three-offer Discover");
        var offers = p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();
        Check(offers.All(c => c.Type == CardType.MINION && c.Collectible && c.IsRace(Race.MECHANICAL) && c.Class != CardClass.ROGUE),
            "all offers are Mechanical minions from another class: " + string.Join(",", offers.Select(c => c.Id + ":" + c.Class)));
        Check(offers.Select(c => c.Id).Distinct().Count() == 3, "three distinct offers");
        int chosenId = p.Choice.Choices[0];
        string chosenCardId = g.IdEntityDic[chosenId].Card.Id;
        PlayerDecisionProof.Answer(g, chosenId);
        Check(p.Choice == null && p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosenCardId
            && p.HandZone.Single().Card.IsRace(Race.MECHANICAL), "the chosen other-class Mech is added to hand");
        Check(card.Zone == p.GraveyardZone, "Assembly Line is a spell and leaves play after resolving");
    }

    // ---------------------------------------------------------------- YOGG-SARON MINI-SET (remaining)

    private static void BattlewornFaceless()
    {
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        var target = Summon(p.Opponent, Yeti);
        target.Damage = 2; // damaged 4/5 -> current 3 Health
        var card = Add(p, "YOG_501");
        PlayEntity(g, p, card, target);
        Check(p.BoardZone.Count == 1, "Battleworn Faceless transforms in place (one friendly minion)");
        var copy = p.BoardZone.Single();
        Check(copy.Card.Id == Yeti && copy.AttackDamage == 4 && copy.Health == 3 && copy.Damage == 2,
            "became a copy of the damaged Yeti (4 Attack, 5 max Health, 2 damage), got " + copy.Card.Id + " " + copy.AttackDamage + "/" + copy.Health + " dmg=" + copy.Damage);
        Check(copy.Zone == p.BoardZone && target.Zone == p.Opponent.BoardZone && target.Health == 3, "the original damaged Yeti is unchanged");
    }

    private static void TwistedFrostwing()
    {
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var frostwing = Summon(p, "YOG_506");
        Check(frostwing.Card.ATK == 3 && frostwing.Card.Health == 3 && frostwing.Card.IsRace(Race.BEAST) && frostwing.IsRush,
            "TTN/YOG_506 Twisted Frostwing is a 3/3 Rush Beast");
        frostwing.AttackDamage = 5; // attack value at death
        Kill(g, frostwing);
        g.DeathProcessingAndAuraUpdate();
        var chimaera = p.BoardZone.SingleOrDefault(m => m.Card.AssetId == 100994);
        Check(chimaera != null && chimaera.Card.Id == Chimaera && chimaera.Card.IsRace(Race.BEAST),
            "Deathrattle summons a Chimaera Matriarch token");
        Check(chimaera.AttackDamage == 5 && chimaera.Health == 5 && chimaera.BaseHealth == 5,
            "Chimaera stats equal the Frostwing's Attack at death (5/5), got " + chimaera.AttackDamage + "/" + chimaera.Health);

        // Base 3 Attack produces a 3/3 Chimaera.
        var g2 = NewGame(p1: CardClass.HUNTER); var p2 = g2.Player1;
        Kill(g2, Summon(p2, "YOG_506"));
        g2.DeathProcessingAndAuraUpdate();
        var baseChimaera = p2.BoardZone.Single(m => m.Card.AssetId == 100994);
        Check(baseChimaera.AttackDamage == 3 && baseChimaera.Health == 3, "unbuffed Frostwing summons a 3/3 Chimaera, got " + baseChimaera.AttackDamage + "/" + baseChimaera.Health);
    }

    private static void KeepersStrength()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var target = Summon(p, Yeti);            // 4/5 -> 6/7
        var allyBoar = Summon(p, Boar);          // 1/1: takes 6, dies
        var enemyYeti = Summon(p.Opponent, Yeti); // 4/5: takes 6, dies
        var enemyBoar = Summon(p.Opponent, Boar); // 1/1: takes 6, dies
        var card = Add(p, "YOG_509");
        PlayEntity(g, p, card, target);
        g.DeathProcessingAndAuraUpdate();
        Check(target.AttackDamage == 6 && target.Health == 7 && target.Damage == 0 && target.Zone == p.BoardZone,
            "Keeper's Strength gives the friendly Yeti +2/+2 (6/7) and spares it from the AoE, got " + target.AttackDamage + "/" + target.Health);
        Check(HasEnchant(target, "YOG_509e"), "target carries the official YOG_509e +2/+2 actor");
        Check(IsDead(allyBoar) && IsDead(enemyYeti) && IsDead(enemyBoar),
            "the buffed minion's 6 Attack damages every other minion: 1/1 Boar, 4/5 Yeti and enemy 1/1 Boar die");
        Check(p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0, "Keeper's Strength does not damage either hero");
        Check(p.UsedMana == 4, "Keeper's Strength paid 4 Mana");
    }

    private static void AlarmedSecuritybot()
    {
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var bot = Summon(p, "YOG_510");
        Check(bot.Card.ATK == 4 && bot.Card.Health == 3 && bot.Card.IsRace(Race.MECHANICAL) && bot.Card.Deathrattle,
            "YOG_510 is a 4/3 Mechanical minion with Deathrattle");
        ClearHand(p);
        Kill(g, bot);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 1, "Deathrattle draws one minion, hand=" + p.HandZone.Count);
        var drawn = (Minion)p.HandZone.Single();
        Check(drawn.Card.Id == Yeti, "the drawn card is the minion from the deck (Yeti)");
        Check(drawn.AttackDamage == 5 && drawn.Health == 5 && drawn.Cost == 5,
            "drawn minion's Attack, Health and Cost are set to 5 (5/5 Cost 5), got " + drawn.AttackDamage + "/" + drawn.Health + " cost " + drawn.Cost);
        Check(HasEnchant(drawn, "YOG_510e") && HasEnchant(drawn, "YOG_510e2"),
            "official Ordered (5/5) and Enforced (Cost 5) actors attached");
    }

    private static void SinisterSoulcage()
    {
        var g = NewGame(p1: CardClass.DEATHKNIGHT); var p = g.Player1;
        var undead = Summon(p, "YOG_512"); // 2/4 Undead
        Check(undead.Card.IsRace(Race.UNDEAD), "fixture: friendly target is Undead");
        CorpseRules.Gain(p, 5);
        Check(CorpseRules.Available(p) == 5, "fixture: 5 Corpses available, got " + CorpseRules.Available(p));
        var card = Add(p, "YOG_513");
        PlayEntity(g, p, card, undead);
        Check(undead.AttackDamage == 4 && undead.Health == 6 && HasEnchant(undead, "YOG_513e"),
            "Sinister Soulcage gives the friendly Undead +2/+2 (4/6), got " + undead.AttackDamage + "/" + undead.Health);
        Check(CorpseRules.Available(p) == 0, "5 Corpses were spent, remaining=" + CorpseRules.Available(p));
        Check(p.BoardZone.Count == 2, "spending 5 Corpses summons a copy of the Undead, board=" + p.BoardZone.Count);
        var copy = p.BoardZone.First(m => m != undead);
        Check(copy.Card.Id == "YOG_512" && copy.AttackDamage == 4 && copy.Health == 6,
            "the summoned copy has the buffed 4/6 stats, got " + copy.AttackDamage + "/" + copy.Health);

        // Fewer than 5 Corpses: buff only, no copy, no spend.
        var g2 = NewGame(p1: CardClass.DEATHKNIGHT); var p2 = g2.Player1;
        var undead2 = Summon(p2, "YOG_512");
        CorpseRules.Gain(p2, 4);
        var card2 = Add(p2, "YOG_513");
        PlayEntity(g2, p2, card2, undead2);
        Check(undead2.AttackDamage == 4 && undead2.Health == 6, "with fewer than 5 Corpses the +2/+2 still applies");
        Check(p2.BoardZone.Count == 1 && CorpseRules.Available(p2) == 4,
            "with only 4 Corpses no copy is summoned and no Corpses are spent, board=" + p2.BoardZone.Count + " corpses=" + CorpseRules.Available(p2));
    }

    private static void TaintedRemnant()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        Play(g, p, "TTN_833t"); // 3/3 Elemental played this turn (no board-buff trigger)
        Core2026Proof.End(g);
        Core2026Proof.End(g); // player 1's next turn: last turn had an Elemental
        ClearHand(p);
        Check(p.NumElementalsPlayedLastTurn >= 1, "fixture: an Elemental was played last turn, count=" + p.NumElementalsPlayedLastTurn);
        var card = Add(p, "YOG_519");
        PlayEntity(g, p, card);
        Check(((Minion)card).AttackDamage == 7 && ((Minion)card).Health == 4 && ((Minion)card).Card.IsRace(Race.ELEMENTAL),
            "YOG_519 is a 7/4 Elemental, got " + ((Minion)card).AttackDamage + "/" + ((Minion)card).Health + " race=" + string.Join(",", ((Minion)card).Card.Races));
        Check(p.Opponent.Hero.Damage == 7, "Tainted Remnant deals 7 damage split among all enemies; with only the enemy hero it takes all 7, got " + p.Opponent.Hero.Damage);
        Check(p.Hero.Damage == 0 && p.BoardZone.All(m => m.Damage == 0), "no damage to the controller's hero or board");

        // No Elemental last turn: nothing happens.
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        ClearHand(p2);
        Play(g2, p2, "YOG_519");
        Check(p2.Opponent.Hero.Damage == 0, "Tainted Remnant deals no damage without an Elemental played last turn, got " + p2.Opponent.Hero.Damage);
    }

    private static void ShockHopper()
    {
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        ClearHand(p);
        Play(g, p, "YOG_524");
        Check(p.BoardZone.Single().Card.Id == "YOG_524" && p.BoardZone.Single().AttackDamage == 1 && p.BoardZone.Single().Health == 2
            && p.BoardZone.Single().Card.IsRace(Race.BEAST), "YOG_524 is a 1/2 Beast");
        Check(p.HandZone.Count == 1, "Battlecry adds one random Overload card to hand, got " + p.HandZone.Count);
        var card = p.HandZone.Single().Card;
        Check(card.Collectible && (card.HasOverload || card.Overload > 0 || card[GameTag.OVERLOAD] != 0),
            "the generated card is a collectible Overload card: " + card.Id + " overload=" + card.Overload + " tag=" + card[GameTag.OVERLOAD]);
        Check(p.UsedMana == 1, "YOG_524 paid 1 Mana");
    }
}
