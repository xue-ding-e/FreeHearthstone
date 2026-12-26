using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
using L = LocationProofs;

internal static class CompleteRevProof
{
    private const string Yeti = "CS2_182", Croc = "CS2_120", Wisp = "CS2_231", Fire = "CS2_029";

    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    [GroupProof("complete-rev")]
    internal static void Run()
    {
        var failures = new List<string>();
        void Verify(string ids, Action run)
        {
            try { run(); Console.WriteLine("PASS " + ids); }
            catch (Exception e) { failures.Add(ids + " " + e); }
        }
        Verify("REV_925", Transform);
        Verify("MAW_034", Jailer);
        Verify("REV_365", Convoke);
        Verify("REV_316", Blade);
        Verify("MAW_031", Infuse);
        Verify("MAW_006 REV_829", Secret);
        Verify("REV_238", Exchange);
        Verify("REV_959", Gravedigger);
        Verify("REV_377", Courier);
        Verify("REV_011 REV_246 MAW_023", Copies);
        foreach (var id in new[] { "REV_000", "REV_002", "REV_006" }) Verify(id, () => Suspicious(id));
        Verify("REV_022", Holmes);
        Verify("REV_000 repeated battlecry", TwoQuestions);
        Verify("MAW_006 REV_829 locked and destroyed secrets", Locked);
        Verify("REV_011 MAW_023 origin and silence", CopyBoundaries);
        Verify("REV_316 REV_925 full board and breakage", BoardLimits);
        if (failures.Count > 0) throw new Exception(string.Join("\n", failures));
        Console.WriteLine("PASS complete REVENDRETH 17");
    }

    private static Game Start(string[] board = null, string[] enemy = null, CardClass hero = CardClass.MAGE,
        string[] hand = null, string[] other = null)
    {
        var g = new Game(new GameConfig
        {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 24).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 24).ToList(),
            Player1StartingBoard = board, Player2StartingBoard = enemy,
            Player1StartingHand = hand, Player2StartingHand = other,
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, Logging = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, RandomSeed = 31
        });
        g.StartGame();
        foreach (var p in new[] { g.Player1, g.Player2 })
        {
            p.BaseMana = 10;
            foreach (var x in p.HandZone.Where(x => x.Card.Id == (p == g.Player1 ? Yeti : Croc)).ToArray())
                p.SetasideZone.Add(p.HandZone.Remove(x));
        }
        return g;
    }

    private static IPlayable Give(Controller c, string id)
    {
        var x = Entity.FromCard(c, Cards.FromId(id));
        Check(Generic.AddHandPhase(c, x), "give " + id);
        return x;
    }

    private static IPlayable Play(Game g, string id, ICharacter target = null)
    {
        var c = g.CurrentPlayer;
        var x = Give(c, id);
        PlayEntity(g, c, x, target);
        return x;
    }

    private static void Kill(Game g, Minion m)
    {
        m.Destroy();
        g.DeathProcessingAndAuraUpdate();
    }

    private static Game Restore(Game g) => Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);

    private static Game[] Fork(Game g) => new[] { g, g.CloneExact(history: true), Restore(g) };

    private static IPlayable[] Options(Game g) => g.CurrentPlayer.Choice.Choices.Select(i => g.IdEntityDic[i]).ToArray();

    private static void Pick(Game g, string id) => PlayerDecisionProof.Answer(g, Options(g).First(x => x.Card.Id == id).Id);

    private static void Transform()
    {
        var g = Start(enemy: new[] { "REV_925" });
        var e = g.Player2;
        var body = e.BoardZone[0];
        Play(g, "CS2_022", body);
        Check(e.BoardZone.Count == 2 && e.BoardZone[0] == body && e.BoardZone[1].Card.Id == "CS2_tk1",
            "Vashj keeps her body and summons a Sheep for her controller");
        body.Silence();
        Play(g, "CS2_022", body);
        Check(e.BoardZone.Count == 2 && e.BoardZone.All(m => m.Card.Id == "CS2_tk1"), "silence disables replacement");
    }

    private static void Jailer()
    {
        var g = Start(new[] { Croc });
        var p = g.Player1;
        var deck = p.DeckZone.ToArray();
        var boss = (Minion)Play(g, "MAW_034");
        Check(deck.Length > 0 && p.DeckZone.IsEmpty && deck.All(x => x.Zone == p.GraveyardZone), "destroy entire deck");
        Check(boss.IsImmune && !p.BoardZone.Single(m => m != boss).IsImmune && !p.Hero.IsImmune, "only the Jailer becomes immune");
        boss.TakeDamage(g.Player2.Hero, 5);
        Check(boss.Health == 10, "immune to damage");
        boss.Silence();
        Check(!boss.IsImmune, "immunity removed by silence");
    }

    private static void Convoke()
    {
        var g = Start(new[] { Croc }, new[] { Yeti }, CardClass.DRUID);
        var spell = Play(g, "REV_365");
        var spells = g.HistoryFacts.Query.Casts().Where(f => f.EntityId != spell.Id && f.Outcome == HistoryCastOutcome.Completed)
            .Select(f => g.IdEntityDic[f.EntityId].Card).ToArray();
        Check(spells.Length == 8 && spells.All(x => x.Type == CardType.SPELL
            && CardClassRules.IsClassCard(x, CardClass.DRUID) && x.Id != "REV_365")
            && g.Player1.Choice == null, "eight automatic Druid spells: " + string.Join(",", spells.Select(x => x.Id)));
    }

    private static void Blade()
    {
        var g = Start(enemy: new[] { Croc, Wisp });
        var p = g.Player1;
        var body = (Minion)Play(g, "REV_316");
        body.AttackDamage = 7;
        Check(g.Process(MinionAttackTask.Any(p, body, g.Player2.BoardZone[0])), "Rush attack");
        Check(body.Zone == p.SetasideZone && p.Hero.Weapon is { AttackDamage: 7, Durability: 8 },
            "equipped surviving body with current attack and remaining health");
        foreach (var game in Fork(g))
        {
            var c = game.Player1;
            Check(game.Process(HeroAttackTask.Any(c, game.Player2.Hero)), "attack with weapon");
            var returned = c.BoardZone.Single();
            Check(c.Hero.Weapon == null && returned.Card.Id == "REV_316" && returned.Health == 7
                && returned.AttackDamage == 7 && returned.IsRush, "spent one durability and returned as Rush");
            Check(game.Process(MinionAttackTask.Any(c, returned, game.Player2.BoardZone[0]))
                && c.Hero.Weapon?.Durability == 6, "returned body attacks again");
        }
        g = Start(enemy: new[] { Croc });
        body = (Minion)Play(g, "REV_316");
        body.Damage = 9;
        Check(g.Process(MinionAttackTask.Any(g.Player1, body, g.Player2.BoardZone[0]))
            && g.Player1.Hero.Weapon == null && body.Zone == g.Player1.GraveyardZone, "lethal attack cannot equip");
    }

    private static void Infuse()
    {
        var g = Start(new[] { "MAW_031", "MAW_031", Wisp, Wisp, Wisp, Wisp });
        var p = g.Player1;
        var ids = new[] { "REV_244", "REV_601", "MAW_009", "REV_906", "REV_843" };
        var cards = ids.Select(x => Entity.FromCard(p, Cards.FromId(x))).ToArray();
        foreach (var x in cards) p.DeckZone.Add(x);
        Kill(g, p.BoardZone[2]);
        foreach (var game in Fork(g))
        {
            var c = game.Player1;
            var imp = game.IdEntityDic[cards[0].Id];
            Generic.Draw(c, imp);
            Check(imp[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "one progress per death, preserved across draw");
            Kill(game, c.BoardZone[2]);
            Kill(game, c.BoardZone[2]);
            Check(imp.Card.Id == "REV_244t" && game.IdEntityDic[cards[1].Id].Card.Id == "REV_601t", "hand and deck upgrade");
            Check(game.IdEntityDic[cards[2].Id][GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "non-Beast death ignored");
            Check(game.IdEntityDic[cards[3].Id][GameTag.TAG_SCRIPT_DATA_NUM_2] == 6, "endless infuse");
            Check(game.IdEntityDic[cards[4].Id] is Minion golem && golem.Card.Id == "REV_843t"
                && golem.AttackDamage == 5 && golem.Health == 5, "Golem accumulates actual Attack in deck");
            c.BoardZone[0].Silence();
            c.BoardZone[1].Silence();
            Kill(game, c.BoardZone[2]);
            Check(game.IdEntityDic[cards[3].Id][GameTag.TAG_SCRIPT_DATA_NUM_2] == 6, "stops after silence");
            PlayEntity(game, c, imp);
            Check(c.BoardZone.Count(x => x.Card.Id == "REV_244t") == 3, "infused body and two copies");
        }
    }

    private static void Secret()
    {
        var g = Start(new[] { "REV_829" });
        var p = g.Player1;
        var secret = Play(g, "MAW_006");
        Kill(g, p.BoardZone[0]);
        Check(p.BoardZone.Count == 0 && secret.Zone == p.SecretZone, "soul waits inside secret");
        L.End(g);
        foreach (var game in Fork(g))
        {
            var enemy = game.Player2;
            int before = enemy.HandZone.Count;
            var countered = Play(game, "EX1_015");
            Check(countered.Zone == enemy.GraveyardZone && enemy.HandZone.Count == before
                && enemy.BoardZone.Count == 0, "counter before Novice Engineer draws");
            Check(game.Player1.SecretZone.Count == 0 && game.Player1.BoardZone.Single().Card.Id == "REV_829"
                && game.Player1.BoardZone.Single().HasStealth, "trigger releases a fresh Halkias once");
            Play(game, Croc);
            Check(enemy.BoardZone.Count == 1 && game.Player1.BoardZone.Count == 1, "no second counter");
        }
    }

    private static void Exchange()
    {
        var g = Start();
        var a = Give(g.Player1, Fire);
        Give(g.Player1, Wisp);
        var b = Give(g.Player2, Croc);
        Give(g.Player2, Yeti);
        Play(g, "REV_238");
        Pick(g, Croc);
        foreach (var game in Fork(g))
        {
            Pick(game, Fire);
            Check(game.IdEntityDic[b.Id].Zone == game.Player1.HandZone
                && game.IdEntityDic[a.Id].Zone == game.Player2.HandZone && game.Player1.Choice == null,
                "exchange the two selected entities");
        }
        g = Start();
        Give(g.Player2, Yeti);
        Play(g, "REV_238");
        Check(g.Player1.Choice == null, "empty own hand reveals nothing");
    }

    private static void Gravedigger()
    {
        var g = Start(hero: CardClass.ROGUE);
        foreach (var id in new[] { Yeti, Croc, Fire, Wisp }) Give(g.Player2, id);
        Play(g, "REV_959");
        Check(g.Player1.Choice == null, "no secret, no look");
        Play(g, "REV_827");
        Play(g, "REV_959");
        Check(Options(g).Length == 3, "three private offers");
        var pick = Options(g)[1];
        int original = pick[DiscoverRealRules.BoundEntity];
        foreach (var game in Fork(g))
        {
            PlayerDecisionProof.Answer(game, pick.Id);
            Check(game.IdEntityDic[original].Zone == game.Player2.DeckZone
                && game.Player2.HandZone.Count == 3, "only the chosen physical card is shuffled");
        }
    }

    private static void Courier()
    {
        var g = Start(new[] { "REV_377", "REV_377" }, hero: CardClass.PRIEST);
        var p = g.Player1;
        Give(p, Yeti);
        Give(p, "CS1_130");
        Give(p, Fire);
        g.ProcessTasks();
        Check(p.HandZone.Count == 5 && p.HandZone.Count(x => x.Card.Id == Fire) == 3,
            "each Courier copies once, own class and neutral excluded");
        p.BoardZone[0].Silence();
        Give(p, Fire);
        g.ProcessTasks();
        Check(p.HandZone.Count == 7, "silenced Courier stops copying");
    }

    private static void Copies()
    {
        var g = Start(new[] { "REV_011" }, new[] { Croc }, CardClass.PRIEST);
        var p = g.Player1;
        var first = Give(g.Player2, Yeti);
        var second = Give(g.Player2, Yeti);
        var held = Generic.Copy(p, p.BoardZone[0], second, Zone.HAND);
        var inDeck = Generic.Copy(p, p.BoardZone[0], first, Zone.DECK);
        var ordinary = Give(p, Yeti);
        Play(g, "REV_246");
        Check(held.Cost == 2 && inDeck.Cost == 2 && ordinary.Cost == 4, "discount copies only, hand and deck");
        Play(g, "MAW_023", g.Player2.BoardZone[0]);
        PlayEntity(g, p, ordinary);
        Check(g.Player2.BoardZone.Count == 1 && first.Zone == g.Player2.HandZone, "ordinary same print is not a copy");
        foreach (var game in Fork(g))
        {
            PlayEntity(game, game.Player1, game.IdEntityDic[held.Id]);
            Check(game.IdEntityDic[second.Id].Zone == game.Player1.HandZone
                && game.IdEntityDic[first.Id].Zone == game.Player2.HandZone, "steal exact original among duplicates");
            Check(game.Player2.BoardZone.Count == 0, "accusation consumes the next copied play");
        }

        g = Start(new[] { "REV_011" }, hero: CardClass.PRIEST);
        p = g.Player1;
        var original = Give(g.Player2, Croc);
        var copied = Generic.Copy(p, p.BoardZone[0], original, Zone.HAND);
        L.End(g);
        PlayEntity(g, g.Player2, original);
        L.End(g);
        PlayEntity(g, p, copied);
        Check(original.Zone == p.BoardZone && original.Controller == p, "follow original onto the battlefield");
    }

    private static void Suspicious(string id)
    {
        var g = Start(hero: id == "REV_000" ? CardClass.MAGE : id == "REV_006" ? CardClass.WARRIOR : CardClass.PRIEST);
        var source = (Minion)Play(g, id);
        var options = Options(g);
        Check(options.Length == 3 && options.All(x => id == "REV_000" ? x.Card.Type == CardType.SPELL
            : id == "REV_006" ? x.Card.Type == CardType.WEAPON
            : x.Card.Type == CardType.MINION && x.Card.Rarity == Rarity.LEGENDARY), "correct pool");
        var chosen = options[1];
        PlayerDecisionProof.Answer(g, chosen.Id);
        Check(chosen.Zone == g.Player1.HandZone && g.Player2.Choice == null, "discover and defer");
        Kill(g, source);
        g = Restore(g);
        int deck = g.Player2.DeckZone.Count;
        L.End(g);
        Check(g.Player2.DeckZone.Count == deck && Options(g).Select(x => x.Card.Id)
            .SequenceEqual(options.Select(x => x.Card.Id)), "same offers before opponent draw");
        var wrong = Restore(g);
        Pick(wrong, options[0].Card.Id);
        Check(wrong.Player2.HandZone.Count == 1 && wrong.Player2.Choice == null, "wrong answer gets only normal draw");
        foreach (var game in Fork(g))
        {
            Pick(game, chosen.Card.Id);
            Check(game.Player2.HandZone.Count == 2 && game.Player2.HandZone.Any(x => x.Card.Id == chosen.Card.Id)
                && game.Player2.DeckZone.Count == deck - 1, "correct guess earns a copy, then one draw");
            L.End(game);
            L.End(game);
            Check(game.Player2.Choice == null, "question expires");
        }
    }

    private static void TwoQuestions()
    {
        var g = Start(new[] { "LOE_077" });
        Play(g, "REV_000");
        var first = Options(g)[1];
        PlayerDecisionProof.Answer(g, first.Id);
        var second = Options(g)[2];
        PlayerDecisionProof.Answer(g, second.Id);
        Check(g.CurrentPlayer.HandZone.Count == 2, "both Discover answers delivered");
        int before = g.Player2.DeckZone.Count;
        L.End(g);
        Pick(g, first.Card.Id);
        Check(g.Player2.HandZone.Count == 1 && g.Player2.DeckZone.Count == before, "second guess precedes draw");
        g = Restore(g);
        Pick(g, second.Card.Id);
        Check(g.Player2.HandZone.Count == 3 && g.Player2.DeckZone.Count == before - 1
            && g.Player2.HandZone.Count(PayloadRules.CopiedFromOpponent) == 2, "both answers retained separately");
    }

    private static void Locked()
    {
        var g = Start(new[] { "MAW_032", "REV_829" });
        var owner = g.Player1;
        var secret = Play(g, "MAW_006");
        Kill(g, owner.BoardZone[1]);
        L.End(g);
        Play(g, Wisp);
        Check(secret.Zone == owner.SecretZone && g.Player2.BoardZone.Count == 1, "locked secret waits");
        owner.BoardZone[0].Silence();
        Play(g, Croc);
        Check(g.Player2.BoardZone.Count == 1 && owner.BoardZone.Any(x => x.Card.Id == "REV_829"), "unlock then counter");
        g = Start(new[] { "REV_829" });
        owner = g.Player1;
        Play(g, "MAW_006");
        Kill(g, owner.BoardZone[0]);
        L.End(g);
        Play(g, "EX1_544");
        Check(owner.SecretZone.Count == 0 && owner.BoardZone.Count == 0, "Flare destroys without releasing soul");
    }

    private static void CopyBoundaries()
    {
        var g = Start(new[] { "REV_011", "MAW_022" }, new[] { Wisp }, CardClass.PRIEST);
        var p = g.Player1;
        var original = Give(g.Player2, Yeti);
        Kill(g, p.BoardZone[1]);
        g.ProcessTasks();
        var copies = p.HandZone.Where(PayloadRules.CopiedFromOpponent).ToArray();
        Check(copies.Length == 2, "Incriminating Psychic marks both copies");
        Play(g, "MAW_023", g.Player2.BoardZone[0]);
        g.Player2.BoardZone[0].Silence();
        PlayEntity(g, p, copies[0]);
        Check(original.Zone == p.HandZone && g.Player2.BoardZone.Count == 1, "silenced accusation has no victim");
        PlayEntity(g, p, copies[1]);
        Check(p.HandZone.Count == 1 && original.Zone == p.HandZone, "second copy cannot steal again");

        g = Start(new[] { "REV_011" }, hero: CardClass.PRIEST);
        p = g.Player1;
        original = g.Player2.DeckZone[1];
        var copied = Generic.Copy(p, p.BoardZone[0], original, Zone.HAND);
        PlayEntity(g, p, copied);
        Check(original.Zone == p.HandZone && original.Controller == p, "exact deck entity transfers");

        g = Start(new[] { "REV_011" }, hero: CardClass.PRIEST);
        p = g.Player1;
        original = Give(g.Player2, Yeti);
        Play(g, "REV_253");
        g = Restore(g);
        Pick(g, Yeti);
        p = g.Player1;
        copied = p.HandZone.Single();
        Check(PayloadRules.CopiedFromOpponent(copied), "Identity Theft binds the original before suspension");
        PlayEntity(g, p, copied);
        Check(g.IdEntityDic[original.Id].Zone == p.HandZone, "Identity Theft copy steals its original");

        // Existing Secret reacts to casting its copy before the after-play theft window.
        g = Start(new[] { "REV_011" }, hero: CardClass.PRIEST);
        p = g.Player1;
        original = Give(g.Player2, "REV_827");
        copied = Generic.Copy(p, p.BoardZone[0], original, Zone.HAND);
        L.End(g);
        PlayEntity(g, g.Player2, original);
        L.End(g);
        PlayEntity(g, p, copied);
        Check(original.Zone == g.Player2.GraveyardZone && g.Player2.BoardZone.Any(x => x.Card.Id == "REV_827t")
            && copied.Zone == p.SecretZone, "triggered original is already gone");

        foreach (var id in new[] { "CS2_106", "MAW_006", "REV_983" })
        {
            g = Start(new[] { "REV_011" }, hero: CardClass.PRIEST);
            p = g.Player1;
            original = Give(g.Player2, id);
            copied = Generic.Copy(p, p.BoardZone[0], original, Zone.HAND);
            L.End(g);
            PlayEntity(g, g.Player2, original);
            L.End(g);
            PlayEntity(g, p, copied);
            if (id == "CS2_106") Check(p.Hero.Weapon == original && g.Player2.Hero.Weapon == null, "equipped weapon transfers");
            if (id == "MAW_006") Check(original.Zone == g.Player2.SecretZone && p.SecretZone.Count == 1,
                "matching Secret already active, no duplicate");
            if (id == "REV_983") Check(original.Zone == p.BoardZone && original.Controller == p, "location transfers");
        }
    }

    private static void BoardLimits()
    {
        var g = Start(enemy: new[] { "REV_925", Wisp, Wisp, Wisp, Wisp, Wisp, Wisp });
        Play(g, "CS2_022", g.Player2.BoardZone[0]);
        Check(g.Player2.BoardZone.Count == 7 && g.Player2.BoardZone[0].Card.Id == "REV_925",
            "full board prevents replacement summon without transforming Vashj");

        g = Start(enemy: new[] { Wisp });
        var p = g.Player1;
        var body = (Minion)Play(g, "REV_316");
        body.Damage = 8;
        Check(g.Process(MinionAttackTask.Any(p, body, g.Player2.BoardZone[0])) && p.Hero.Weapon?.Durability == 1,
            "one remaining durability");
        Check(g.Process(HeroAttackTask.Any(p, g.Player2.Hero)) && p.Hero.Weapon == null && p.BoardZone.Count == 0,
            "weapon with no durability cannot return");
    }

    private static void Holmes()
    {
        var g = Start(hand: new[] { "REV_022" });
        Give(g.Player2, Fire);
        foreach (var card in g.Player2.DeckZone.ToArray()) g.Player2.SetasideZone.Add(g.Player2.DeckZone.Remove(card));
        g.Player2.DeckZone.Add(Entity.FromCard(g.Player2, Cards.FromId(Yeti)));
        PlayEntity(g, g.Player1, g.Player1.HandZone.Single());
        var wrong = Restore(g);
        PlayerDecisionProof.Answer(wrong, Options(wrong).First(x => x.Card.Id != Croc).Id);
        Check(wrong.Player1.Choice == null && wrong.Player1.HandZone.Count == 0, "no partial prize");
        Pick(g, Croc);
        foreach (var game in Fork(g))
        {
            Pick(game, Fire);
            Check(game.Player1.HandZone.Count == 0, "no prize after two clues");
            Pick(game, Yeti);
            Check(game.Player1.HandZone.Select(x => x.Card.Id).SequenceEqual(new[] { Croc, Fire, Yeti })
                && game.Player1.HandZone.All(PayloadRules.CopiedFromOpponent), "opening, current hand and deck rewards");
        }
    }
}
