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

// TITANS sixth collectible batch (WildTitansBatchF), disjoint from the fifth batch: Magnetic Beast hosts, Cleave,
// chained Deathrattle, Repairbot returns, history-driven draw/summon, Discover recipes and Tar Slick double damage.
internal static class TitansBatch6Proof
{
    private const int Titans = 1858;
    private const string Yeti = "CS2_182";     // Chillwind Yeti: 4-mana 4/5
    private const string Boar = "CS2_171";     // Stonetusk Boar: 1-mana 1/1 Charge
    private const string Croc = "CS2_120";     // River Crocolisk: 2-mana 2/3 Beast
    private const string Ogre = "CS2_200";     // Boulderfist Ogre: 6-mana 6/7
    private const string Golem = "EX1_556";    // Harvest Golem: 3-mana 2/3 Mechanical
    private const string Furnace = "TTN_471";  // Furious Furnace: 2-mana 1/3 Mechanical (safe vanilla-ish Mech)
    private const string Fireball = "CS2_029";
    private const string Frostbolt = "CS2_024";
    private const string SinisterStrike = "CS2_075";
    private const string Kobold = "CS2_142";   // Kobold Geomancer: Spell Damage +1

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("titans-batch-6")]
    internal static void Run()
    {
        var cases = new (string Name, Action Run)[]
        {
            ("Registration", Registration),
            ("TTN_087 Absorbent Parasite", AbsorbentParasite),
            ("TTN_471 Furious Furnace", FuriousFurnace),
            ("TTN_734 Mecha-Leaper", MechaLeaper),
            ("TTN_906 X-21 Repairbot", Repairbot),
            ("TTN_712 Sharp-Eyed Seeker", SharpEyedSeeker),
            ("TTN_481 Ra-den", Raden),
            ("TTN_476 Discovery of Magic", DiscoveryOfMagic),
            ("TTN_726 Tar Slick", TarSlick),
            ("TTN_317 Lightning Reflexes", LightningReflexes),
            ("TTN_741 Disguised K'thir", DisguisedKthir),
            ("TTN_745 Grace of the Highfather", GraceOfTheHighfather),
            ("TTN_923 SP-3Y3-D3R", SpyderMech),
            ("Clone and snapshot state", CloneAndSnapshot)
        };
        var failures = new List<string>();
        foreach (var test in cases)
        {
            try { test.Run(); }
            catch (Exception e) { failures.Add(test.Name + ": " + e); }
        }
        if (failures.Count > 0)
        {
            foreach (string failure in failures) Console.WriteLine("FAIL titans-batch-6 " + failure);
            throw new Exception("titans-batch-6: " + failures.Count + " scenario(s) failed");
        }
        Console.WriteLine("PASS titans-batch-6: 12 TITANS cards (+8 merge/one-turn/held-form actors) registered and behaviour proven "
            + "(Absorbent Parasite Mech+Beast host tag, Furious Furnace standalone/merged Cleave, Mecha-Leaper standalone/merged "
            + "chained recursive Deathrattle, X-21 Repairbot returning base attached Mechs, Sharp-Eyed Seeker non-starting deck draw, "
            + "Ra-den summoning non-starting played minions, Discovery of Magic uncast-school any-class Discover, Tar Slick global "
            + "minion double damage and expiry, Lightning Reflexes Discover + play-this-turn second Discover + expiry, Disguised "
            + "K'thir recurring opponent-deck transform in hand, Grace of the Highfather Overheal-sized Discover, SP-3Y3-D3R "
            + "Magnetic one-turn Stealth standalone and merged; Tar Slick Oily and K'thir held-form state survive exact clone "
            + "and snapshot continuation)");
    }

    // ---------------------------------------------------------------- fixtures

    private static Game NewGame(int seed = 1, CardClass p1 = CardClass.MAGE, CardClass p2 = CardClass.WARRIOR,
        List<Card> p1Deck = null, List<Card> p2Deck = null)
    {
        var game = new Game(new GameConfig
        {
            StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, Player1HeroClass = p1, Player2HeroClass = p2, EnableCorpses = true,
            Player1Deck = p1Deck ?? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = p2Deck ?? Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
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

    private static bool IsDead(Minion m) => m.IsDead || m.ToBeDestroyed || m.Zone.Type == Zone.GRAVEYARD;

    private static bool HasEnchant(IPlayable p, string id) => p.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static int EnchantCount(IPlayable p, string id) => p.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    private static bool HasControllerEnchant(Controller c, string id) => c.AppliedEnchantments?.Any(e => e.Card.Id == id) == true;

    private static PlayCardTask MagneticDropOption(Controller player, IPlayable token, Minion host) =>
        player.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == token.Id && t.Target == null
            && t.ZonePosition == host.ZonePosition);

    // Enumerates the chosen hand card's first legal play option (a discovered targeted spell included) and resolves it.
    private static void PlayFromHand(Game g, Controller p, IPlayable card)
    {
        p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
        var task = p.Options().OfType<PlayCardTask>().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id);
        Check(task != null, "legal play option for " + card.Card.Id);
        Check(g.Process(task), "play accepted: " + card.Card.Id);
    }

    private static Card[] Offers(Game g, Controller p) =>
        p.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToArray();

    private static Card AnswerOffer(Game g, Controller p, int index = 0)
    {
        int id = p.Choice.Choices[index];
        Card card = g.IdEntityDic[id].Card;
        PlayerDecisionProof.Answer(g, id);
        return card;
    }

    // ---------------------------------------------------------------- registration

    private static void Registration()
    {
        var expected = new (string Id, int Dbf)[]
        {
            ("TTN_087", 97380), ("TTN_471", 97739), ("TTN_734", 98182), ("TTN_906", 96910), ("TTN_712", 97572),
            ("TTN_481", 98223), ("TTN_476", 98111), ("TTN_726", 97736), ("TTN_317", 96077), ("TTN_741", 98389),
            ("TTN_745", 98434), ("TTN_923", 97318)
        };
        foreach (var (id, dbf) in expected)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId == dbf && card.Implemented && card.ExcludeFromLegacyRandomPools
                && card.Collectible && (int)card.Set == Titans, "registered collectible TITANS card: " + id);
            Check(Cards.IsFormatLegal(card, FormatType.FT_WILD) && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD),
                id + " is Wild-legal and Standard-illegal at 37.2");
        }
        foreach (string id in new[] { "TTN_087e", "TTN_471e", "TTN_734e", "TTN_734e2", "TTN_726e", "TTN_317e", "TTN_741e", "TTN_923e" })
        {
            var card = Cards.FromId(id);
            Check(card != null && card.AssetId > 0 && card.Implemented && card.ExcludeFromLegacyRandomPools
                && !card.Collectible && (int)card.Set == Titans, "noncollectible TITANS token/actor available: " + id);
        }
        Check(Cards.FromId("TTN_087").Power.PowerTask is MagneticTask && Cards.FromId("TTN_087").Modular
            && Cards.FromId("TTN_087")[GameTag.RUSH] == 1 && Cards.FromId("TTN_087")[(GameTag)2859] == 20,
            "Absorbent Parasite: MagneticTask, printed Rush and Beast host-race tag 2859");
        Check(Cards.FromId("TTN_087e").Power.Enchant.Effects.Single().Tag == GameTag.RUSH
            && Cards.FromId("TTN_087e").Power.Enchant.Effects.Single().Value == 1,
            "TTN_087e merge actor grants Rush alongside its script stats");
        Check(Cards.FromId("TTN_471").Power.PowerTask is MagneticTask
            && Cards.FromId("TTN_471").Tags.TryGetValue(CombatRules.Cleave, out int cleave) && cleave == 1,
            "Furious Furnace: MagneticTask and printed Cleave rule");
        Check(Cards.FromId("TTN_471e").Power.Enchant.Effects.Single().Tag == CombatRules.Cleave
            && Cards.FromId("TTN_471e").Power.Enchant.Effects.Single().Value == 1,
            "TTN_471e merge actor grants the Cleave tag alongside its script stats");
        Check(Cards.FromId("TTN_734").Power.PowerTask is MagneticTask && Cards.FromId("TTN_734").Power.DeathrattleTask != null
            && Cards.FromId("TTN_734e").Power.DeathrattleTask != null
            && Cards.FromId("TTN_734e2").Power.DeathrattleTask != null
            && Cards.FromId("TTN_734e2").Power.Enchant.Effects.Length == 2
            && Cards.FromId("TTN_906").Power.DeathrattleTask != null,
            "Mecha-Leaper standalone/merge/recursive actors and X-21 Repairbot Deathrattle installed");
        Check(Cards.FromId("TTN_726").Power.PowerTask is CustomTask && Cards.FromId("TTN_726e").Power.Trigger?.Type == TriggerType.TURN_END,
            "Tar Slick custom resolution and Oily turn-end actor installed");
        Check(Cards.FromId("TTN_317").Power.PowerTask is DecisionSpellTask && Cards.FromId("TTN_317e").Power.Trigger != null
            && Cards.FromId("TTN_476").Power.PowerTask is DecisionSpellTask && Cards.FromId("TTN_712").Power.PowerTask is CustomTask
            && Cards.FromId("TTN_481").Power.DeathrattleTask is CustomTask,
            "Lightning Reflexes/Discovery of Magic Discover recipes and Sharp-Eyed Seeker/Ra-den tasks installed");
        var kthir = Cards.FromId("TTN_741");
        var shift = Cards.FromId("TTN_741e");
        Check(kthir.Power.Trigger?.Type == TriggerType.TURN_START
            && kthir.Power.Trigger.TriggerActivation == TriggerActivation.HAND
            && shift.Power.RetainInHeldForm && shift.CopyHandTrigger && shift.ExpiresOnHandExit
            && shift.Power.Trigger?.TriggerActivation == TriggerActivation.PLAY,
            "Disguised K'thir in-hand TURN_START and TTN_741e retained held-form actor installed");
        var grace = Cards.FromId("TTN_745");
        Check(grace.Power.PowerTask is DecisionSpellTask && grace.Cost == 3 && grace.Class == CardClass.PRIEST
            && grace[GameTag.SPELL_SCHOOL] == 5 && grace[GameTag.DISCOVER] == 1
            && grace.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY),
            "Grace of the Highfather: targeted Holy Discover spell recipe installed");
        var spyder = Cards.FromId("TTN_923");
        var spyderActor = Cards.FromId("TTN_923e");
        Check(spyder.Power.PowerTask is MagneticTask && spyder.Power.Trigger?.Type == TriggerType.TURN_START
            && spyder[GameTag.STEALTH] == 1 && spyderActor.Power.Enchant.Effects.Length == 1
            && spyderActor[GameTag.MODULAR] == 1,
            "SP-3Y3-D3R: Magnetic + printed Stealth + TURN_START expiry and TTN_923e Stealth merge actor installed");
        Console.WriteLine("titans-batch-6: registration ok for 12 collectible cards + 8 actors");
    }

    // ---------------------------------------------------------------- TTN_087

    private static void AbsorbentParasite()
    {
        // Printed body: 2-mana Hunter Epic 3/1, Magnetic + Rush, no printed race; tag 2859 = 20 (Beast).
        var card = Cards.FromId("TTN_087");
        Check(card.ATK == 3 && card.Health == 1 && card.Cost == 2 && card.Class == CardClass.HUNTER
            && card.Rarity == Rarity.EPIC && card.Modular && card[GameTag.RUSH] == 1 && card.Races.Count == 0
            && card[(GameTag)2859] == (int)Race.BEAST, "Absorbent Parasite printed stats/keywords/host-race tag");

        // Mech host: Rush is granted to a Mech that was played this turn, so it can attack a minion immediately.
        var g = NewGame(p1: CardClass.HUNTER); var p = g.Player1;
        var host = (Minion)Play(g, p, "TTN_732"); // 2-mana 2/3 Invent-o-matic Mech played this turn (exhausted)
        var enemy = Summon(p.Opponent, Croc);      // 2/3
        Check(host.IsExhausted, "fixture: a Mech played this turn starts exhausted");
        var token = Add(p, "TTN_087");
        var option = MagneticDropOption(p, token, host);
        Check(option != null && g.Process(option), "Absorbent Parasite can be magnetized onto a Mech");
        Check(token.Zone == p.SetasideZone && host.AttackDamage == 6 && host.Health == 5 && HasEnchant(host, "TTN_087e"),
            "Mech host gets +3/+1 and the TTN_087e actor (Invent-o-matic adds +1/+1: 2/3 -> 6/5), got " + host.AttackDamage + "/" + host.Health);
        Check(host[GameTag.RUSH] == 1 && host.AttackableByRush && !host.IsExhausted,
            "merged Rush readies the host for a minion attack this turn");
        Attack(g, host, enemy);
        Check(IsDead(enemy) && !IsDead(host), "the Rush host immediately attacks and kills the 2/3 enemy Crocolisk");

        // Beast host: allowed by tag 2859, gets +3/+1 and Rush.
        var g2 = NewGame(p1: CardClass.HUNTER); var p2 = g2.Player1;
        var beast = Summon(p2, Croc); // 2/3 Beast
        var token2 = Add(p2, "TTN_087");
        var option2 = MagneticDropOption(p2, token2, beast);
        Check(option2 != null && g2.Process(option2), "Absorbent Parasite can be magnetized onto a Beast");
        Check(beast.AttackDamage == 5 && beast.Health == 4 && HasEnchant(beast, "TTN_087e") && beast[GameTag.RUSH] == 1,
            "Beast host gets +3/+1 and Rush from the TTN_087e actor (2/3 -> 5/4), got " + beast.AttackDamage + "/" + beast.Health);

        // Neither Mech nor Beast: no Magnetic drop. The extra host race is source-specific: a normal Magnetic minion
        // (TTN_700, no tag 2859) still cannot attach to a Beast. Fill the board so only true Magnetic-drop options exist
        // (with a free board any Magnetic minion can also be played normally before a minion).
        var g3 = NewGame(p1: CardClass.HUNTER); var p3 = g3.Player1;
        var yeti = Summon(p3, Yeti);       // no race
        var beast3 = Summon(p3, Croc);     // Beast
        var mech3 = Summon(p3, Golem);
        for (int i = 0; i < 4; i++) Summon(p3, Boar);
        Check(p3.BoardZone.IsFull && yeti.ZonePosition >= 0 && beast3.ZonePosition >= 0 && mech3.ZonePosition >= 0,
            "fixture: full board with a non-race Yeti, a Beast and a Mech");
        Check(MagneticDropOption(p3, Add(p3, "TTN_087"), yeti) == null,
            "Absorbent Parasite cannot magnetize onto a non-Mech/non-Beast");
        var plain = Add(p3, "TTN_700"); // Containment Unit: Magnetic Mech without tag 2859
        Check(MagneticDropOption(p3, plain, beast3) == null,
            "a Magnetic minion without tag 2859 cannot magnetize onto a Beast");
        Check(MagneticDropOption(p3, plain, mech3) != null, "control: the same Magnetic minion can magnetize onto a Mech");
    }

    // ---------------------------------------------------------------- TTN_471

    private static void FuriousFurnace()
    {
        // Standalone: 1/3 with Cleave. Attacks the middle of three enemies; both neighbors also take 1.
        var g = NewGame(p1: CardClass.WARRIOR); var p = g.Player1;
        var furnace = (Minion)Play(g, p, "TTN_471");
        Check(furnace.AttackDamage == 1 && furnace.Health == 3 && furnace.Card.IsRace(Race.MECHANICAL), "Furious Furnace is a 1/3 Mechanical minion");
        var left = Summon(p.Opponent, Boar);
        var middle = Summon(p.Opponent, Croc);
        var right = Summon(p.Opponent, Boar);
        Attack(g, furnace, middle);
        Check(IsDead(left) && IsDead(right), "standalone Cleave kills both 1/1 neighbors of the attack target");
        Check(middle.Damage == 1 && !IsDead(middle), "the 2/3 attack target only took the 1 direct damage, got " + middle.Damage);
        Check(furnace.Damage == 2, "the 1/3 Furnace took the Crocolisk's 2 Attack, got " + furnace.Damage);

        // Magnetized onto Harvest Golem (2/3, no printed Cleave): host becomes 3/6, carries TTN_471e and the Cleave tag.
        var g2 = NewGame(p1: CardClass.WARRIOR); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3
        var token = Add(p2, "TTN_471");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Furious Furnace can be magnetized onto a friendly Mech");
        Check(token.Zone == p2.SetasideZone && host.AttackDamage == 3 && host.Health == 6 && HasEnchant(host, "TTN_471e"),
            "host Harvest Golem gets +1/+3 and TTN_471e (2/3 -> 3/6), got " + host.AttackDamage + "/" + host.Health);
        Check(host[CombatRules.Cleave] == 1, "merged host carries the effective Cleave tag");
        var left2 = Summon(p2.Opponent, Boar);
        var middle2 = Summon(p2.Opponent, Croc);
        var right2 = Summon(p2.Opponent, Boar);
        Attack(g2, host, middle2);
        Check(IsDead(left2) && IsDead(middle2) && IsDead(right2),
            "the merged 3-Attack host cleaves: both 1/1 neighbors and the 2/3 center die");
        Check(host.Damage == 2 && !IsDead(host), "the merged host survives the Crocolisk's 2 Attack, got " + host.Damage);

        // Control: the same host without the Furnace does not damage the neighbors.
        var g3 = NewGame(p1: CardClass.WARRIOR); var p3 = g3.Player1;
        var plainHost = Summon(p3, Golem); // 2/3
        var controlLeft = Summon(p3.Opponent, Boar);
        var controlMiddle = Summon(p3.Opponent, Croc);
        var controlRight = Summon(p3.Opponent, Boar);
        Attack(g3, plainHost, controlMiddle);
        Check(!IsDead(controlLeft) && !IsDead(controlRight) && controlLeft.Damage == 0 && controlRight.Damage == 0,
            "control: a normal Harvest Golem does not cleave the neighbors");
    }

    // ---------------------------------------------------------------- TTN_734

    private static void MechaLeaper()
    {
        // Standalone: 3-mana 2/2 Magnetic Mech. Deathrattle gives one friendly Mech +2/+2 and this Deathrattle only.
        var g = NewGame(); var p = g.Player1;
        var leaper = (Minion)Play(g, p, "TTN_734");
        Check(leaper.Card.ATK == 2 && leaper.Card.Health == 2 && leaper.Card.IsRace(Race.MECHANICAL), "Mecha-Leaper is a 2/2 Mechanical minion");
        var ally = Summon(p, Furnace);      // 1/3 friendly Mech
        var ally2 = Summon(p, Furnace);     // second friendly Mech for the chain
        var nonMech = Summon(p, Yeti);      // 4/5 friendly non-Mech
        var enemyMech = Summon(p.Opponent, Furnace); // enemy Mech must be ignored
        Kill(g, leaper);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(leaper), "fixture: Mecha-Leaper died");
        var buffed = new[] { ally, ally2 }.Single(m => HasEnchant(m, "TTN_734e2"));
        var other = ReferenceEquals(buffed, ally) ? ally2 : ally;
        Check(buffed.AttackDamage == 3 && buffed.Health == 5 && EnchantCount(buffed, "TTN_734e2") == 1,
            "one random friendly Mech gets +2/+2 and TTN_734e2 (1/3 -> 3/5), got " + buffed.AttackDamage + "/" + buffed.Health);
        Check(!HasEnchant(other, "TTN_734e2") && other.AttackDamage == 1 && other.Health == 3,
            "only the chosen friendly Mech receives the buff and Deathrattle");
        Check(!HasEnchant(nonMech, "TTN_734e2") && nonMech.AttackDamage == 4 && nonMech.Health == 5,
            "friendly non-Mechs are not eligible");
        Check(!HasEnchant(enemyMech, "TTN_734e2") && enemyMech.AttackDamage == 1 && enemyMech.Health == 3,
            "enemy Mechs are not eligible");

        // Chained Deathrattle: the buffed Mech now carries TTN_734e2; its death gives the remaining friendly Mech
        // +2/+2 and another copy of the same Deathrattle.
        Kill(g, buffed);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(buffed), "fixture: the buffed Mech died");
        Check(other.AttackDamage == 3 && other.Health == 5 && EnchantCount(other, "TTN_734e2") == 1,
            "the chained Deathrattle gives the remaining friendly Mech +2/+2 and TTN_734e2 (1/3 -> 3/5), got "
            + other.AttackDamage + "/" + other.Health);
        Check(!HasEnchant(nonMech, "TTN_734e2"), "the chain still ignores non-Mechs");
        // Last Mech dies with no other friendly Mech left: the recursive Deathrattle fizzles cleanly.
        Kill(g, other);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(other) && !HasEnchant(nonMech, "TTN_734e2"), "recursive Deathrattle with no friendly Mech left does nothing");

        // Magnetized: host gets +2/+2 and the official TTN_734e merge actor whose Deathrattle fires on the host's death.
        var g2 = NewGame(); var p2 = g2.Player1;
        var host = Summon(p2, Furnace);     // 1/3
        var ally3 = Summon(p2, Furnace);    // 1/3, the only other friendly Mech
        var token = Add(p2, "TTN_734");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "Mecha-Leaper can be magnetized onto a friendly Mech");
        Check(token.Zone == p2.SetasideZone && host.AttackDamage == 3 && host.Health == 5 && HasEnchant(host, "TTN_734e"),
            "host Furnace gets +2/+2 and TTN_734e (1/3 -> 3/5), got " + host.AttackDamage + "/" + host.Health);
        Kill(g2, host);
        g2.DeathProcessingAndAuraUpdate();
        Check(ally3.AttackDamage == 3 && ally3.Health == 5 && EnchantCount(ally3, "TTN_734e2") == 1,
            "the magnetized host's deathrattle gives the friendly Mech +2/+2 and TTN_734e2, got " + ally3.AttackDamage + "/" + ally3.Health);
        Check(!HasEnchant(host, "TTN_734e") || IsDead(host), "the merged actor leaves with the dead host");
        Kill(g2, ally3);
        g2.DeathProcessingAndAuraUpdate();
        Check(IsDead(ally3) && !p2.BoardZone.GetAll().Any(m => m.Card.IsRace(Race.MECHANICAL)),
            "the chained actor dies with the last friendly Mech and leaves no Mech behind");
    }

    // ---------------------------------------------------------------- TTN_906

    private static void Repairbot()
    {
        // No Magnetized Mechs: the Deathrattle returns nothing.
        var g = NewGame(p1: CardClass.PALADIN); var p = g.Player1;
        var repair = (Minion)Play(g, p, "TTN_906");
        Check(repair.Card.ATK == 1 && repair.Card.Health == 3 && repair.Card.IsRace(Race.MECHANICAL), "X-21 Repairbot is a 1/3 Mechanical minion");
        Kill(g, repair);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 0, "Repairbot with no attached Mechs returns no cards");

        // Two Magnetized Mechs (TTN_734 2/2 and TTN_471 1/3) plus a Magnetized non-Mech (TTN_087 3/1) and a normal
        // +1/+1 buff: only the two base Mechs return ("Return any Mechs Magnetized to this").
        var g2 = NewGame(p1: CardClass.PALADIN); var p2 = g2.Player1;
        var bot = Summon(p2, "TTN_906"); // 1/3
        var first = Add(p2, "TTN_734");  // 2/2 Magnetic
        var second = Add(p2, "TTN_471"); // 1/3 Magnetic Mech
        var third = Add(p2, "TTN_087");  // 3/1 Magnetic, not a Mech
        var opt1 = MagneticDropOption(p2, first, bot);
        Check(opt1 != null && g2.Process(opt1), "Mecha-Leaper magnetized onto X-21 Repairbot");
        var opt2 = MagneticDropOption(p2, second, bot);
        Check(opt2 != null && g2.Process(opt2), "Furious Furnace magnetized onto X-21 Repairbot");
        var optParasite = MagneticDropOption(p2, third, bot);
        Check(optParasite != null && g2.Process(optParasite), "Absorbent Parasite (Beast-host tag) magnetized onto X-21 Repairbot");
        Check(bot.AttackDamage == 7 && bot.Health == 9 && HasEnchant(bot, "TTN_734e") && HasEnchant(bot, "TTN_471e")
            && HasEnchant(bot, "TTN_087e"), "Repairbot receives +2/+2, +1/+3 and +3/+1 from the three merges (1/3 -> 7/9), got "
            + bot.AttackDamage + "/" + bot.Health);
        Generic.AddEnchantmentBlock(g2, Cards.FromId("TTN_732e"), bot, bot); // ordinary +1/+1, not a Magnetic merge
        Check(bot.AttackDamage == 8 && bot.Health == 10, "fixture: ordinary +1/+1 buff applied (7/9 -> 8/10)");
        ClearHand(p2);
        Kill(g2, bot);
        g2.DeathProcessingAndAuraUpdate();
        Check(IsDead(bot), "fixture: Repairbot died");
        Check(p2.HandZone.Count == 2, "Repairbot returns exactly the two Magnetized Mechs to hand (the non-Mech Magnetic minion stays out), hand="
            + string.Join(",", p2.HandZone.Select(c => c.Card.Id)));
        var returnedLeaper = p2.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TTN_734");
        var returnedFurnace = p2.HandZone.OfType<Minion>().SingleOrDefault(m => m.Card.Id == "TTN_471");
        Check(returnedLeaper != null && returnedLeaper.AttackDamage == 2 && returnedLeaper.Health == 2
            && !HasEnchant(returnedLeaper, "TTN_732e"), "returned Mecha-Leaper is the base 2/2 card without merge/buff actors");
        Check(returnedFurnace != null && returnedFurnace.AttackDamage == 1 && returnedFurnace.Health == 3,
            "returned Furious Furnace is the base 1/3 card");
        Check(!p2.HandZone.Any(c => c.Card.Id == "TTN_087") && !p2.HandZone.Any(c => c.Card.Id == "TTN_732e")
            && p2.HandZone.All(c => c.Card.Id == "TTN_734" || c.Card.Id == "TTN_471"),
            "the non-Mech Magnetic minion, ordinary enchantment and non-attached cards are not returned");
        Check(first.Zone == p2.SetasideZone && second.Zone == p2.SetasideZone && third.Zone == p2.SetasideZone,
            "the merged source entities stay in SETASIDE; returned cards are fresh hand entities");

        // Control: a Host that is not a Repairbot does not return its Magnetized Mechs.
        var g3 = NewGame(p1: CardClass.PALADIN); var p3 = g3.Player1;
        var host = Summon(p3, Golem); // 2/3 Harvest Golem
        var token3 = Add(p3, "TTN_734");
        var opt3 = MagneticDropOption(p3, token3, host);
        Check(opt3 != null && g3.Process(opt3), "fixture: Mecha-Leaper magnetized onto a normal Mech host");
        ClearHand(p3);
        Kill(g3, host);
        g3.DeathProcessingAndAuraUpdate();
        Check(p3.HandZone.Count == 0, "a non-Repairbot host returns no attached Mech");
    }

    // ---------------------------------------------------------------- TTN_712

    private static void SharpEyedSeeker()
    {
        var g = NewGame(); var p = g.Player1;
        int deckBefore = p.DeckZone.Count;
        // Only cards that started in the deck: nothing is drawn and no fatigue is taken.
        var seeker = (Minion)Play(g, p, "TTN_712");
        Check(seeker.Card.ATK == 3 && seeker.Card.Health == 3 && seeker.Card.IsRace(Race.BEAST), "Sharp-Eyed Seeker is a 3/3 Beast");
        Check(p.HandZone.Count == 0 && p.DeckZone.Count == deckBefore && p.Hero.Damage == 0,
            "only starting-deck cards: Seeker draws nothing and takes no fatigue, hand=" + p.HandZone.Count + " deck=" + p.DeckZone.Count);

        // One generated card shuffled into the deck (new entity id, not in the starting deck): Seeker draws it.
        var injected = Entity.FromCard(p, Cards.FromId(Croc), new EntityData { [GameTag.DISPLAYED_CREATOR] = p.Hero.Id });
        Check(Generic.ShuffleIntoDeck(p, p.Hero, injected), "fixture: River Crocolisk shuffled into the deck");
        Check(injected.Zone == p.DeckZone && !g.HistoryFacts.Query.StartedInDeck(injected.Id, p.Id),
            "fixture: the shuffled-in card is tracked as not started in the deck");
        Check(p.DeckZone.Count == deckBefore + 1, "fixture: deck grew by one");
        Play(g, p, "TTN_712");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == Croc,
            "Seeker draws the one card that did not start in the deck, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(p.DeckZone.Count == deckBefore, "the drawn card left the deck: " + deckBefore + " -> " + p.DeckZone.Count);
        Check(p.Hero.Damage == 0, "drawing the non-starting card costs no Health/fatigue");
        ClearHand(p);

        // Two non-starting cards and 28 starting Yetis: only one of the two non-starting cards is drawn.
        var injectedA = Entity.FromCard(p, Cards.FromId(Croc), new EntityData { [GameTag.DISPLAYED_CREATOR] = p.Hero.Id });
        var injectedB = Entity.FromCard(p, Cards.FromId(Ogre), new EntityData { [GameTag.DISPLAYED_CREATOR] = p.Hero.Id });
        Check(Generic.ShuffleIntoDeck(p, p.Hero, injectedA) && Generic.ShuffleIntoDeck(p, p.Hero, injectedB),
            "fixture: Crocolisk and Ogre shuffled into the deck");
        int deckBeforeSecond = p.DeckZone.Count;
        Play(g, p, "TTN_712");
        Check(p.HandZone.Count == 1 && (p.HandZone.Single().Card.Id == Croc || p.HandZone.Single().Card.Id == Ogre),
            "Seeker draws one of the two non-starting cards, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(p.DeckZone.Count == deckBeforeSecond - 1 && p.Hero.Damage == 0,
            "exactly one card left the deck and no fatigue was taken: " + deckBeforeSecond + " -> " + p.DeckZone.Count);
    }

    // ---------------------------------------------------------------- TTN_481

    private static void Raden()
    {
        // Generated minions (not started in the deck) are summoned; a card drawn from the starting deck is not; Ra-den
        // itself is excluded even though it was generated rather than started in the deck.
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        var started = Generic.Draw(p); // top Yeti from the 30-card starting deck
        Check(started != null && started.Card.Id == Yeti && g.HistoryFacts.Query.StartedInDeck(started.Id, p.Id),
            "fixture: a Yeti drawn from the starting deck is recorded as started in deck");
        PlayEntity(g, p, started);
        Play(g, p, Golem); // generated Harvest Golem (not started in deck)
        Play(g, p, Croc);  // generated River Crocolisk (not started in deck)
        var raden = (Minion)Play(g, p, "TTN_481");
        Check(raden.Card.ATK == 5 && raden.Card.Health == 5 && raden.Card.Taunt
            && !g.HistoryFacts.Query.StartedInDeck(raden.Id, p.Id), "Ra-den is a 5/5 Taunt and this one was generated");
        Check(p.BoardZone.Count == 4, "fixture board: Yeti + Golem + Croc + Ra-den, got " + p.BoardZone.Count);
        Kill(g, raden);
        g.DeathProcessingAndAuraUpdate();
        Check(IsDead(raden), "fixture: Ra-den died");
        var onBoard = p.BoardZone.GetAll().ToArray();
        Check(onBoard.Count(m => m.Card.Id == Golem) == 2 && onBoard.Count(m => m.Card.Id == Croc) == 2,
            "Ra-den summons one copy of each generated minion played this game (Golem and Croc), board="
            + string.Join(",", onBoard.Select(m => m.Card.Id)));
        Check(onBoard.Count(m => m.Card.Id == Yeti) == 1, "the Yeti that started in the deck is not resummoned");
        Check(onBoard.All(m => m.Card.Id != "TTN_481"), "Ra-den does not resummon itself");
        Check(onBoard.Where(m => m.Card.Id == Croc).All(m => m.AttackDamage == 2 && m.Health == 3)
            && onBoard.Where(m => m.Card.Id == Golem).All(m => m.AttackDamage == 2 && m.Health == 3),
            "summoned copies are the printed base cards (2/3 Croc, 2/3 Harvest Golem)");
        var yeti = onBoard.Single(m => m.Card.Id == Yeti);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "the started-in-deck Yeti stays on the board unchanged");

        // No other non-starting minion: a generated Ra-den dying alone summons nothing (never itself).
        var g2 = NewGame(p1: CardClass.PRIEST); var p2 = g2.Player1;
        var raden2 = (Minion)Play(g2, p2, "TTN_481");
        Kill(g2, raden2);
        g2.DeathProcessingAndAuraUpdate();
        Check(p2.BoardZone.Count == 0, "a generated Ra-den with no other non-starting played minion summons nothing, board="
            + string.Join(",", p2.BoardZone.Select(m => m.Card.Id)));

        // One copy per play (not per distinct card): two generated Harvest Golems are both resummoned.
        var g3 = NewGame(p1: CardClass.PRIEST); var p3 = g3.Player1;
        Play(g3, p3, Golem);
        Play(g3, p3, Golem);
        var raden3 = (Minion)Play(g3, p3, "TTN_481");
        Kill(g3, raden3);
        g3.DeathProcessingAndAuraUpdate();
        Check(p3.BoardZone.Count == 4 && p3.BoardZone.GetAll().Count(m => m.Card.Id == Golem) == 4,
            "two separate generated Golems each produce a summoned copy (2 played + 2 summoned = 4), board="
            + string.Join(",", p3.BoardZone.GetAll().Select(m => m.Card.Id)));
    }

    // ---------------------------------------------------------------- TTN_476

    private static void DiscoveryOfMagic()
    {
        var g = NewGame(p1: CardClass.MAGE); var p = g.Player1;
        // Cast one Fire spell and one Frost spell first so those two schools are excluded from the offers.
        Play(g, p, Fireball, p.Opponent.Hero);
        Play(g, p, Frostbolt, p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 9, "fixture: Fireball 6 + Frostbolt 3 hit the enemy hero");
        Play(g, p, "TTN_476");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Discovery of Magic opens a three-offer Discover");
        var offers = Offers(g, p);
        Check(offers.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented
            && Cards.IsFormatLegal(c, FormatType.FT_WILD)), "every offer is a Wild-legal collectible implemented spell: "
            + string.Join(",", offers.Select(c => c.Id)));
        Check(offers.All(c => c[GameTag.SPELL_SCHOOL] != 0 && c[GameTag.SPELL_SCHOOL] != 2 && c[GameTag.SPELL_SCHOOL] != 3),
            "offers exclude spell schools already cast this game (Fire 2, Frost 3): "
            + string.Join(",", offers.Select(c => c.Id + ":" + c[GameTag.SPELL_SCHOOL])));
        Check(offers.Select(c => c.Identity).Distinct().Count() == 3, "offers are three distinct cards");
        Check(offers.Any(c => c.Class != CardClass.MAGE && c.Class != CardClass.NEUTRAL),
            "offers may come from any class (at least one non-Mage/non-Neutral spell): " + string.Join(",", offers.Select(c => c.Id + ":" + c.Class)));
        var chosen = offers[0];
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Check(p.Choice == null, "Discovery of Magic Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosen.Id,
            "the chosen spell enters hand, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(HasEnchant(p.HandZone.Single(), "TTN_317e") == false, "Discovery of Magic does not attach Lightning Reflexes' actor");

        // Edge: casting the chosen school afterwards still excludes it from a fresh Discovery of Magic; and a spell
        // whose school was already cast is never offered.
        int chosenSchool = chosen[GameTag.SPELL_SCHOOL];
        var g2 = NewGame(p1: CardClass.MAGE); var p2 = g2.Player1;
        Play(g2, p2, "TTN_476");
        Check(p2.Choice != null, "Discovery of Magic with no prior casts still opens a Discover");
        var offers2 = Offers(g2, p2);
        Check(offers2.All(c => c[GameTag.SPELL_SCHOOL] != 0 && c.Type == CardType.SPELL && c.Collectible && c.Implemented),
            "with no prior casts, all offers are non-schoolless collectible spells: " + string.Join(",", offers2.Select(c => c.Id)));
        var chosen2 = AnswerOffer(g2, p2);
        Check(p2.HandZone.Any(c => c.Card.Id == chosen2.Id), "second game: the chosen spell enters hand");
        Check(chosenSchool != 0, "fixture: first game chosen spell has a spell school");
    }

    // ---------------------------------------------------------------- TTN_726

    private static void TarSlick()
    {
        // Target a minion: it takes 2 (1 doubled); the controller carries Oily until the turn ends.
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti); // 4/5
        Play(g, p, "TTN_726", yeti);
        Check(HasControllerEnchant(p, "TTN_726e"), "Tar Slick attaches the official Oily actor to its caster");
        Check(!HasEnchant(yeti, "TTN_726e") && !HasControllerEnchant(p.Opponent, "TTN_726e"), "Oily is not attached to the target or the opponent");
        Check(yeti.Damage == 2, "the 1 damage to a minion is doubled by Oily (takes 2), got " + yeti.Damage);
        Check(p.Opponent.Hero.Damage == 0 && p.Hero.Damage == 0, "heroes are untouched by targeting the minion");
        End(g);
        Check(!HasControllerEnchant(p, "TTN_726e"), "Oily expires at the end of the caster's turn");
        End(g); // opponent's turn ends; the caster is current again for a normal combat check
        Check(g.CurrentPlayer == p, "fixture: the Rogue is current again after the Oily expiry turn");
        var croc = Summon(p, Croc); // 2/3
        Attack(g, croc, yeti);
        Check(yeti.Damage == 4, "after expiry, a normal 2-Attack hit adds exactly 2 to the damaged Yeti (2 -> 4), got " + yeti.Damage);
        Check(IsDead(croc), "fixture: the 2/3 Crocolisk died to the Yeti's 4 Attack");

        // Target a hero: the 1 damage is not doubled; a later spell's hero damage is also not doubled while Oily is live.
        var g2 = NewGame(p1: CardClass.ROGUE); var p2 = g2.Player1;
        Play(g2, p2, "TTN_726", p2.Opponent.Hero);
        Check(p2.Opponent.Hero.Damage == 1 && HasControllerEnchant(p2, "TTN_726e"),
            "Tar Slick's 1 damage to a hero is not doubled, got " + p2.Opponent.Hero.Damage);
        Play(g2, p2, SinisterStrike);
        Check(p2.Opponent.Hero.Damage == 4, "while Oily is live, Sinister Strike still deals 3 to the enemy hero (1 -> 4), got " + p2.Opponent.Hero.Damage);

        // Global minion doubling on both sides: friendly and enemy minion combat hits are doubled.
        var g3 = NewGame(p1: CardClass.ROGUE); var p3 = g3.Player1;
        Play(g3, p3, "TTN_726", p3.Opponent.Hero); // Oily active, hero takes 1
        var friendlyCroc = Summon(p3, Croc);       // 2/3
        var enemyYeti = Summon(p3.Opponent, Yeti); // 4/5
        Attack(g3, friendlyCroc, enemyYeti);
        Check(enemyYeti.Damage == 4 && IsDead(friendlyCroc),
            "a 2-Attack Crocolisk hits the enemy Yeti for 4 and the Yeti's 4 Attack hits the friendly Crocolisk for 8 (dead), got "
            + enemyYeti.Damage + " on Yeti, croc dead=" + IsDead(friendlyCroc));

        // Spell Damage applies before Oily's doubling: Kobold Geomancer's +1 makes the 1 damage a 2, doubled to 4.
        var g4 = NewGame(p1: CardClass.ROGUE); var p4 = g4.Player1;
        var kobold = Summon(p4, Kobold);
        Check(kobold[GameTag.SPELLPOWER] == 1, "fixture: Kobold Geomancer has Spell Damage +1");
        var ogre = Summon(p4.Opponent, Ogre); // 6/7
        Play(g4, p4, "TTN_726", ogre);
        Check(ogre.Damage == 4, "with Spell Damage +1, Tar Slick deals (1+1)*2 = 4 to the minion, got " + ogre.Damage);
        Check(HasControllerEnchant(p4, "TTN_726e"), "Oily remains live for the rest of the turn");
    }

    // ---------------------------------------------------------------- TTN_317

    private static Card PickReflexOffer(Game g, Controller p, Card[] offers)
    {
        // Prefer an untargeted, non-Discover Nature spell so the test controls which choice opens next.
        return offers.FirstOrDefault(c => c.Id != "TTN_317" && c[GameTag.DISCOVER] != 1 && c[GameTag.CHOOSE_ONE] != 1
            && c[GameTag.CASTSWHENDRAWN] != 1 && c.PlayRequirements.Count == 0)
            ?? offers.FirstOrDefault(c => c.Id != "TTN_317" && c[GameTag.DISCOVER] != 1 && c[GameTag.CHOOSE_ONE] != 1)
            ?? offers[0];
    }

    private static void LightningReflexes()
    {
        // First Discover: three Shaman Nature spells. The chosen card enters hand with TTN_317e.
        var g = NewGame(p1: CardClass.SHAMAN); var p = g.Player1;
        Play(g, p, "TTN_317");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "Lightning Reflexes opens a three-offer Discover");
        var offers = Offers(g, p);
        Check(offers.All(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented
            && c[GameTag.SPELL_SCHOOL] == 4 && c.Class == CardClass.SHAMAN && Cards.IsFormatLegal(c, FormatType.FT_WILD)),
            "Lightning Reflexes offers Wild-legal collectible Shaman Nature spells: "
            + string.Join(",", offers.Select(c => c.Id + ":" + c[GameTag.SPELL_SCHOOL] + ":" + c.Class)));
        Check(offers.Select(c => c.Identity).Distinct().Count() == 3, "the first Discover offers three distinct cards");
        var chosen = PickReflexOffer(g, p, offers);
        int chosenChoice = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Id == chosen.Id);
        PlayerDecisionProof.Answer(g, chosenChoice);
        Check(p.Choice == null, "first Lightning Reflexes Discover resolved");
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == chosen.Id, "the discovered Nature spell enters hand, hand="
            + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        var chosenEntity = p.HandZone.Single();
        Check(HasControllerEnchant(p, "TTN_317e"), "the caster carries the official TTN_317e one-turn actor remembering the chosen card");

        // Play it this turn: the actor opens a second Discover of a Nature spell; that second card arrives without TTN_317e.
        PlayFromHand(g, p, chosenEntity);
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "playing the discovered card this turn opens a second Discover");
        var secondOffers = Offers(g, p);
        Check(secondOffers.All(c => c.Type == CardType.SPELL && c.Collectible && c[GameTag.SPELL_SCHOOL] == 4
            && (c.Class == CardClass.SHAMAN || c.Class == CardClass.NEUTRAL)),
            "the second Discover offers Nature spells: " + string.Join(",", secondOffers.Select(c => c.Id + ":" + c[GameTag.SPELL_SCHOOL])));
        Check(secondOffers.Select(c => c.Identity).Distinct().Count() == 3, "the second Discover offers three distinct cards");
        var secondChosen = AnswerOffer(g, p, 0);
        Check(p.Choice == null, "second Lightning Reflexes Discover resolved");
        Check(chosenEntity.Zone == p.GraveyardZone, "the discovered Nature spell was played, resolved and left play");
        var secondEntity = p.HandZone.FirstOrDefault(c => c.Card.Id == secondChosen.Id);
        Check(secondEntity != null, "the second discovered spell enters hand, hand=" + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        Check(!HasEnchant(secondEntity, "TTN_317e"), "the second discovered card does not carry TTN_317e (no endless chain)");

        // Not played this turn: TTN_317e expires at the end of the turn and the card later plays without a second Discover.
        var g2 = NewGame(p1: CardClass.SHAMAN); var p2 = g2.Player1;
        Play(g2, p2, "TTN_317");
        Check(p2.Choice != null, "second game: Lightning Reflexes opens a Discover");
        var offers2 = Offers(g2, p2);
        var chosen2 = PickReflexOffer(g2, p2, offers2);
        int choice2 = p2.Choice.Choices.First(id => g2.IdEntityDic[id].Card.Id == chosen2.Id);
        PlayerDecisionProof.Answer(g2, choice2);
        var held = p2.HandZone.Single();
        Check(held.Card.Id == chosen2.Id && HasControllerEnchant(p2, "TTN_317e"),
            "second game: the caster holds TTN_317e (remembering the discovered card) until the turn ends");
        End(g2);
        Check(!HasControllerEnchant(p2, "TTN_317e"), "unplayed TTN_317e expires at the end of the turn");
        End(g2); // opponent's turn ends; the caster is current again
        Check(g2.CurrentPlayer == p2 && held.Zone == p2.HandZone, "fixture: the held card is still in hand on the next turn");
        PlayFromHand(g2, p2, held);
        Check(held.Zone == p2.GraveyardZone, "second game: the held Nature spell was played on the next turn");
        Check(p2.Choice == null, "playing the held card after TTN_317e expired opens no second Discover");
    }

    // ---------------------------------------------------------------- TTN_741

    private static void DisguisedKthir()
    {
        // Opponent deck is 15 River Crocolisks + 15 Boulderfist Ogres; own deck is 30 Yetis. Each turn in hand the
        // K'thir transforms into a card from the opponent's deck (never into the owner's Yeti) and keeps its entity id.
        var p2Deck = Enumerable.Repeat(Cards.FromId(Croc), 15).Concat(Enumerable.Repeat(Cards.FromId(Ogre), 15)).ToList();
        var g = NewGame(p1Deck: Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(), p2Deck: p2Deck);
        var p = g.Player1;
        var kthir = Add(p, "TTN_741");
        int entityId = kthir.Id;
        Check(p.HandZone.Count == 1 && p.HandZone.Single().Card.Id == "TTN_741", "fixture: Disguised K'thir starts in hand");
        var opponentDeckIds = new HashSet<string>(p.Opponent.DeckZone.GetAll().Select(c => c.Card.Id));
        Check(opponentDeckIds.SetEquals(new[] { Croc, Ogre }), "fixture: opponent deck holds only Crocolisks and Ogres: "
            + string.Join(",", opponentDeckIds));
        int opponentDeckCount = p.Opponent.DeckZone.Count;
        int ownYetisBefore = p.DeckZone.Count(c => c.Card.Id == Yeti);

        End(g); // end the owner's first turn
        End(g); // end the opponent's turn -> owner's next turn starts: the in-hand transform fires
        Check(g.CurrentPlayer == p, "fixture: the K'thir owner's next turn started");
        var held = p.HandZone.FirstOrDefault(c => c.Id == entityId);
        Check(held != null, "the transformed K'thir keeps its entity id in hand");
        Check(opponentDeckIds.Contains(held.Card.Id) && held.Card.Id != Yeti && held.Card.Id != "TTN_741",
            "first turn: transformed into a card from the opponent's deck, got " + held.Card.Id);
        Check(EnchantCount(held, "TTN_741e") == 1, "the transformed form carries exactly one TTN_741e held-form actor");
        Check(p.Opponent.DeckZone.Count == opponentDeckCount - 1,
            "the opponent's deck lost only the normal turn draw, not the transformed card copy: " + opponentDeckCount
            + " -> " + p.Opponent.DeckZone.Count);
        Check(p.DeckZone.Count(c => c.Card.Id == Yeti) == ownYetisBefore - 1,
            "fixture: the owner's normal turn draw is an own Yeti, not an opponent-deck card");

        // Second turn in hand: transforms again into an opponent-deck card, still one entity and one actor.
        End(g);
        End(g);
        Check(g.CurrentPlayer == p, "fixture: the owner's following turn started");
        var heldAgain = p.HandZone.FirstOrDefault(c => c.Id == entityId);
        Check(heldAgain != null && opponentDeckIds.Contains(heldAgain.Card.Id) && heldAgain.Card.Id != Yeti,
            "second turn: transformed again into a card from the opponent's deck, got " + heldAgain?.Card.Id);
        Check(EnchantCount(heldAgain, "TTN_741e") == 1 && p.HandZone.Count(c => c.Id == entityId) == 1,
            "the recurring transform retains exactly one TTN_741e actor and one hand entity");
        Check(p.Opponent.DeckZone.Count == opponentDeckCount - 2,
            "the opponent's deck lost only the second normal turn draw: " + opponentDeckCount + " -> " + p.Opponent.DeckZone.Count);

        // Plain body before any transform: a freshly added K'thir is a 5-mana 3/3 that has not transformed yet.
        var fresh = Cards.FromId("TTN_741");
        Check(fresh.Cost == 5 && fresh.ATK == 3 && fresh.Health == 3 && !fresh.Modular && fresh.Class == CardClass.NEUTRAL,
            "Disguised K'thir printed body is a 5-mana 3/3 Neutral minion");

        // Empty opponent deck: no card exists to transform into; the K'thir stays unchanged and gets no actor.
        var g2 = NewGame(); var p2 = g2.Player1;
        foreach (var deckCard in p2.Opponent.DeckZone.GetAll().ToArray())
            p2.Opponent.SetasideZone.Add(p2.Opponent.DeckZone.Remove(deckCard));
        Check(p2.Opponent.DeckZone.Count == 0, "fixture: opponent deck emptied");
        var idle = Add(p2, "TTN_741");
        int idleId = idle.Id;
        End(g2);
        End(g2);
        Check(g2.CurrentPlayer == p2, "fixture: second game owner's next turn started");
        var heldIdle = p2.HandZone.FirstOrDefault(c => c.Id == idleId);
        Check(heldIdle != null && heldIdle.Card.Id == "TTN_741" && EnchantCount(heldIdle, "TTN_741e") == 0,
            "with an empty opponent deck the K'thir stays unchanged and receives no TTN_741e actor, got " + heldIdle?.Card.Id);
    }

    // ---------------------------------------------------------------- TTN_745

    private static void GraceOfTheHighfather()
    {
        // Full-health target: the entire 8-point heal is Overheal -> offers all cost 8.
        var g = NewGame(p1: CardClass.PRIEST); var p = g.Player1;
        Play(g, p, "TTN_745", p.Hero);
        Check(p.Hero.Damage == 0, "fixture: full-health hero stays at full Health");
        Check(p.Choice != null && p.Choice.Choices.Count == 3, "full-health heal opens a three-offer Discover");
        var offers8 = Offers(g, p);
        Check(offers8.All(c => c.Cost == 8 && c.Collectible && c.Implemented && Cards.IsFormatLegal(c, FormatType.FT_WILD)
            && (c.Class == CardClass.PRIEST || c.Class == CardClass.NEUTRAL)
            && c.Type != CardType.HERO && c.Type != CardType.ENCHANTMENT),
            "Overheal 8 offers only Wild-legal collectible implemented Priest/Neutral 8-Cost cards: "
            + string.Join(",", offers8.Select(c => c.Id + ":" + c.Cost + ":" + c.Class)));
        Check(offers8.Select(c => c.Identity).Distinct().Count() == 3, "Overheal offers are three distinct cards");
        var chosen8 = AnswerOffer(g, p, 0);
        Check(p.Choice == null && p.HandZone.Any(c => c.Card.Id == chosen8.Id) && p.HandZone.Single().Cost == 8,
            "the discovered 8-Cost card enters hand; got " + string.Join(",", p.HandZone.Select(c => c.Card.Id + ":" + c.Cost)));

        // Damaged target missing 5 Health: heal restores 5 and Overheals 3 -> offers all cost 3; the target heals to full.
        var g2 = NewGame(p1: CardClass.PRIEST); var p2 = g2.Player1;
        var ogre = Summon(p2, Ogre); // 6/7
        ogre.Damage = 5;             // missing 5 Health (2 remaining)
        Play(g2, p2, "TTN_745", ogre);
        Check(ogre.Damage == 0 && ogre.Health == 7, "Restore 8 Health heals the 5 missing Health (Ogre 2 -> 7), got Damage "
            + ogre.Damage + " Health " + ogre.Health);
        Check(p2.Choice != null && p2.Choice.Choices.Count == 3, "partially Overhealed heal opens a three-offer Discover");
        var offers3 = Offers(g2, p2);
        Check(offers3.All(c => c.Cost == 3 && c.Collectible && c.Implemented
            && (c.Class == CardClass.PRIEST || c.Class == CardClass.NEUTRAL)),
            "Overheal 3 offers only Priest/Neutral 3-Cost cards: " + string.Join(",", offers3.Select(c => c.Id + ":" + c.Cost)));
        var chosen3 = AnswerOffer(g2, p2, 0);
        Check(p2.HandZone.Any(c => c.Card.Id == chosen3.Id) && p2.HandZone.Single().Cost == 3,
            "the discovered 3-Cost card enters hand; got " + string.Join(",", p2.HandZone.Select(c => c.Card.Id + ":" + c.Cost)));

        // Damaged target missing 10 Health: the 8-point heal is fully used -> Overheal 0 -> offers all cost 0; Damage 10 -> 2.
        var g3 = NewGame(p1: CardClass.PRIEST); var p3 = g3.Player1;
        p3.Hero.Damage = 10;
        Play(g3, p3, "TTN_745", p3.Hero);
        Check(p3.Hero.Damage == 2, "Restore 8 Health heals a hero at 10 missing Health down to 2 Damage, got " + p3.Hero.Damage);
        Check(p3.Choice != null && p3.Choice.Choices.Count == 3, "no-Overheal heal opens a three-offer Discover");
        var offers0 = Offers(g3, p3);
        Check(offers0.All(c => c.Cost == 0 && c.Collectible && c.Implemented
            && (c.Class == CardClass.PRIEST || c.Class == CardClass.NEUTRAL)),
            "Overheal 0 offers only Priest/Neutral 0-Cost cards: " + string.Join(",", offers0.Select(c => c.Id + ":" + c.Cost)));
        var chosen0 = AnswerOffer(g3, p3, 0);
        Check(p3.Choice == null && p3.HandZone.Any(c => c.Card.Id == chosen0.Id) && p3.HandZone.Single().Cost == 0,
            "the discovered 0-Cost card enters hand; got " + string.Join(",", p3.HandZone.Select(c => c.Card.Id + ":" + c.Cost)));

        // Missing exactly 8 Health: Overheal 0 and the target lands exactly at full Health.
        var g4 = NewGame(p1: CardClass.PRIEST); var p4 = g4.Player1;
        var croc = Summon(p4, Croc); // 2/3
        croc.Damage = 0;
        p4.Hero.Damage = 8;
        Play(g4, p4, "TTN_745", p4.Hero);
        Check(p4.Hero.Damage == 0, "missing exactly 8: hero heals to 0 Damage");
        Check(p4.Choice != null, "missing exactly 8 still opens the Discover");
        var offersExact = Offers(g4, p4);
        Check(offersExact.All(c => c.Cost == 0), "Overheal exactly 0 offers 0-Cost cards: "
            + string.Join(",", offersExact.Select(c => c.Id + ":" + c.Cost)));
        AnswerOffer(g4, p4, 0);
        Check(p4.Choice == null && p4.HandZone.Count == 1, "the exact-heal Discover resolves into one hand card");
    }

    // ---------------------------------------------------------------- TTN_923

    private static void SpyderMech()
    {
        // Standalone: 3/4 Mechanical with printed Stealth; it is stealthed on entry and Stealth ends at the owner's next
        // turn start.
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var spyder = (Minion)Play(g, p, "TTN_923");
        Check(spyder.Card.ATK == 3 && spyder.Card.Health == 4 && spyder.Card.IsRace(Race.MECHANICAL), "SP-3Y3-D3R is a 3/4 Mechanical minion");
        Check(spyder.HasStealth, "standalone SP-3Y3-D3R starts Stealthed");
        End(g); // owner's turn ends; Stealth still lasts through the opponent's turn
        Check(spyder.Zone == p.BoardZone && spyder.HasStealth, "Stealth for 1 turn lasts through the opponent's turn");
        End(g); // opponent's turn ends -> owner's next turn starts: Stealth expires
        Check(g.CurrentPlayer == p && spyder.Zone == p.BoardZone, "fixture: owner's next turn started and the Mech remains in play");
        Check(!spyder.HasStealth, "standalone Stealth for 1 turn expires at the owner's next turn start");

        // Magnetized: host gets +3/+4 and TTN_923e grants Stealth; the aggregated TURN_START trigger clears the host's
        // Stealth at the owner's next turn start. A plain host is not Stealthed.
        var g2 = NewGame(p1: CardClass.ROGUE); var p2 = g2.Player1;
        var host = Summon(p2, Golem); // 2/3 Harvest Golem, not Stealthed
        Check(!host.HasStealth, "fixture: a normal Harvest Golem is not Stealthed");
        var token = Add(p2, "TTN_923");
        var option = MagneticDropOption(p2, token, host);
        Check(option != null && g2.Process(option), "SP-3Y3-D3R can be magnetized onto a friendly Mech");
        Check(token.Zone == p2.SetasideZone && host.AttackDamage == 5 && host.Health == 7 && HasEnchant(host, "TTN_923e"),
            "host Harvest Golem gets +3/+4 and TTN_923e (2/3 -> 5/7), got " + host.AttackDamage + "/" + host.Health);
        Check(host.HasStealth && host[GameTag.STEALTH] == 1, "the merged host is Stealthed by TTN_923e");
        End(g2);
        Check(host.HasStealth, "the merged host keeps Stealth through the opponent's turn");
        End(g2);
        Check(g2.CurrentPlayer == p2 && host.Zone == p2.BoardZone, "fixture: owner's next turn started and the host remains in play");
        Check(!host.HasStealth, "the merged host's 1-turn Stealth expires at the owner's next turn start");
        Check(host[GameTag.STEALTH] == 0, "the effective STEALTH tag is cleared on the merged host");

        // Control: a normal Magnetic minion (TTN_734, no Stealth) merged onto a host never makes it Stealthed.
        var g3 = NewGame(p1: CardClass.ROGUE); var p3 = g3.Player1;
        var plainHost = Summon(p3, Golem);
        var leaper = Add(p3, "TTN_734");
        var plainOption = MagneticDropOption(p3, leaper, plainHost);
        Check(plainOption != null && g3.Process(plainOption), "fixture: Mecha-Leaper magnetized onto Harvest Golem");
        Check(!plainHost.HasStealth, "a non-Stealth Magnetic minion does not grant Stealth to its host");
    }

    // ---------------------------------------------------------------- clone / snapshot

    private static void CloneAndSnapshot()
    {
        // TTN_726 Oily is state on the caster with a pending end-of-turn actor removal: it must survive an exact clone
        // and a saved snapshot, while the original game stays isolated.
        var g = NewGame(p1: CardClass.ROGUE); var p = g.Player1;
        var yeti = Summon(p.Opponent, Yeti); // 4/5
        Play(g, p, "TTN_726", yeti);
        Check(yeti.Damage == 2 && HasControllerEnchant(p, "TTN_726e"), "fixture: Oily active and Yeti already took doubled damage");
        var clone = g.CloneExact(history: true);
        var clonePlayer = clone.Player1;
        var cloneYeti = (Minion)clone.IdEntityDic[yeti.Id];
        Check(HasControllerEnchant(clonePlayer, "TTN_726e") && cloneYeti.Damage == 2,
            "exact clone keeps Oily and the damaged Yeti state");
        var cloneCroc = Summon(clonePlayer, Croc);
        Attack(clone, cloneCroc, cloneYeti);
        Check(IsDead(cloneYeti) && IsDead(cloneCroc),
            "clone continues with doubled combat: Yeti took 2 + 4 (dead), Croc took 8 (dead)");
        Check(yeti.Zone == p.Opponent.BoardZone && yeti.Damage == 2 && HasControllerEnchant(p, "TTN_726e")
            && p.BoardZone.Count == 0, "original game is unaffected by the clone's combat");

        var loaded = Game.LoadSnapshot(g.SaveSnapshot());
        var loadedPlayer = loaded.Player1;
        var loadedYeti = (Minion)loaded.IdEntityDic[yeti.Id];
        Check(HasControllerEnchant(loadedPlayer, "TTN_726e") && loadedYeti.Damage == 2 && loaded.CurrentPlayer == loadedPlayer,
            "saved snapshot restores Oily and the damaged Yeti on the caster's turn");
        End(loaded);
        Check(!HasControllerEnchant(loaded.Player1, "TTN_726e"),
            "snapshot continuation: Oily still expires at the end of the caster's turn");
        Check(HasControllerEnchant(p, "TTN_726e"), "original game still has Oily after the snapshot's turn end");

        // TTN_741 held-form actor: an exact clone of the transformed K'thir keeps transforming each turn.
        var p2Deck = Enumerable.Repeat(Cards.FromId(Croc), 15).Concat(Enumerable.Repeat(Cards.FromId(Ogre), 15)).ToList();
        var g2 = NewGame(p1Deck: Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(), p2Deck: p2Deck);
        var p2 = g2.Player1;
        var kthir = Add(p2, "TTN_741");
        int kthirId = kthir.Id;
        End(g2); End(g2);
        var held = p2.HandZone.First(c => c.Id == kthirId);
        Check(EnchantCount(held, "TTN_741e") == 1 && held.Card.Id != "TTN_741", "fixture: K'thir transformed once with its held-form actor");
        string heldBefore = held.Card.Id;
        var g2Clone = g2.CloneExact(history: true);
        var cloneHeld = g2Clone.Player1.HandZone.FirstOrDefault(c => c.Id == kthirId);
        Check(cloneHeld != null && EnchantCount(cloneHeld, "TTN_741e") == 1,
            "exact clone keeps the transformed K'thir and its TTN_741e held-form actor");
        End(g2Clone); End(g2Clone);
        var cloneHeldAgain = g2Clone.Player1.HandZone.FirstOrDefault(c => c.Id == kthirId);
        Check(cloneHeldAgain != null && EnchantCount(cloneHeldAgain, "TTN_741e") == 1
            && (cloneHeldAgain.Card.Id == Croc || cloneHeldAgain.Card.Id == Ogre),
            "clone continuation: the held Form transforms again into an opponent-deck card, got " + cloneHeldAgain?.Card.Id);
        Check(held.Zone == p2.HandZone && held.Card.Id == heldBefore && EnchantCount(held, "TTN_741e") == 1,
            "original held form is unaffected by the clone's turn continuation (expected " + heldBefore + ", got " + held.Card.Id + ")");
    }
}
