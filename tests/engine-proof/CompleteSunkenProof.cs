using SabberStoneCore.Actions;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static class CompleteSunkenProof
{
    private const string Yeti = "CS2_182", Strike = "CS2_075", Naga = "TSC_827", Fire = "CS2_029",
        Frost = "CS2_024", Arcane = "CS2_023", Nature = "CS2_009", Holy = "CS2_087";

    [GroupProof("complete-sunken")]
    internal static void Run()
    {
        foreach (var (id, dbf) in new[] {
            ("TSC_023",71709), ("TSC_620",71996), ("TSC_032",72007), ("TID_709",72024),
            ("TSC_635",72423), ("TSC_934",72495), ("TSC_641",72923), ("TSC_074",78113), ("TID_744",85810)
        })
        {
            var card = Cards.FromId(id);
            Core2026Proof.Check(card.AssetId == dbf && card.Implemented && WildCatalog.IsConstructed(id), id + " Wild identity");
        }
        var errors = new List<Exception>();
        foreach (var test in new Action[] { Nets, Siren, Radiance, Kotori, Nazjar, Constrictor, Okani, Hooktusk, Azshara })
        {
            try { test(); }
            catch (Exception error) { errors.Add(new Exception(test.Method.Name, error)); }
        }
        if (errors.Count > 0) throw new AggregateException(errors);
        Console.WriteLine("PASS complete-sunken 9 cards, choices, relics, counters, copies and saved state");
    }

    private static Game Start(bool history = true)
    {
        var g = new Game(new GameConfig
        {
            RandomSeed = 317,
            StartPlayer = 1,
            SkipCoin = true,
            Shuffle = false,
            SkipMulligan = true,
            History = history,
            FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.MAGE,
            Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 30).ToList()
        });
        g.StartGame();
        foreach (var c in new[] { g.Player1, g.Player2 })
        {
            foreach (var item in c.HandZone.ToArray()) { c.HandZone.Remove(item); c.SetasideZone.Add(item); }
            c.BaseMana = 10;
        }
        return g;
    }

    private static Game Restore(Game g)
    {
        BlackTempleProof.VerifyCloneAndSnapshot(g, "complete-sunken");
        return Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
    }

    private static void Answer(Game g, string id, int count)
    {
        var d = g.GetPendingDecisions().Single();
        Core2026Proof.Check(!g.TryAnswer(new DecisionAnswer(d.Id, g.CurrentPlayer.Opponent.Id,
            new[] { d.Options[0].OptionId }), out _), "opponent cannot decide");
        Core2026Proof.Check(d.ControllerId == g.CurrentPlayer.Id && d.Options.Count == count, id + " private choices");
        var selected = d.Options.Single(o => g.IdEntityDic[o.EntityId].Card.IsSameCardAs(Cards.FromId(id)));
        Core2026Proof.Check(g.TryAnswer(new DecisionAnswer(d.Id, d.ControllerId, new[] { selected.OptionId }), out var error), id + " " + error);
    }

    private static void Nets()
    {
        var g = Start();
        var c = g.Player1;
        Play(g, c, Naga);
        var enemy = Summon(g.Player2, Yeti);
        Play(g, c, "TSC_023", enemy);
        Core2026Proof.Check(enemy.Damage == 2 && c.Choice == null, "pre-entry Naga excluded");
        var net = Add(c, "TSC_023");
        Play(g, c, Naga);
        var alternative = Summon(g.Player2, "CS2_120");
        PlayEntity(g, c, net, enemy);
        Core2026Proof.Check(c.Choice.Choices.Count == 2 && c.Choice.Choices.Contains(alternative.Id) && c.Choice.Choices.Contains(g.Player2.Hero.Id), "second target excludes first and friendly");
        g = Restore(g);
        Answer(g, g.Player2.Hero.Card.Id, 2);
        Core2026Proof.Check(g.Player2.Hero.Damage == 2 && g.Player1.Choice == null, "net resumed on second enemy");
        g = Start();
        net = Add(g.Player1, "TSC_023");
        Play(g, g.Player1, Naga);
        PlayEntity(g, g.Player1, net, g.Player2.Hero);
        Core2026Proof.Check(g.Player2.Hero.Damage == 2 && g.Player1.Choice == null, "no second target");
    }

    private static void Siren()
    {
        var g = Start();
        var c = g.Player1;
        Play(g, c, "TSC_620");
        Summon(c, Naga);
        Play(g, c, Strike);
        Core2026Proof.Check(c.UsedMana == 1, "summoning a Naga does not switch");
        void PlayForMana(Controller owner, string id, int expected)
        {
            var card = Add(owner, id);
            owner.UsedMana = 4;
            var task = owner.Options().First(o => o.PlayerTaskType == PlayerTaskType.PLAY_CARD && o.Source == card);
            Core2026Proof.Check(owner.Game.Process(task) && owner.UsedMana == expected, id + " refresh " + owner.UsedMana);
        }
        PlayForMana(c, Naga, 3);
        g = Restore(g);
        c = g.Player1;
        PlayForMana(c, Naga, 5);
        PlayForMana(c, Strike, 3);
        PlayForMana(c, Strike, 5);
        PlayForMana(c, Naga, 3);
        End(g);
        End(g);
        PlayForMana(c, Strike, 3);
        var siren = c.BoardZone.Interactable.Single(m => m.Card.IsSameCardAs(Cards.FromId("TSC_620")));
        siren.Silence();
        PlayForMana(c, Naga, 5);
    }

    private static void Radiance()
    {
        var g = Start();
        var c = g.Player1;
        var nature = Add(c, Nature);
        var body = (Minion)Play(g, c, "TSC_635");
        var entering = Add(c, Nature);
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(nature.Cost == 1 && entering.Cost == 1, $"Nature aura existing {nature.Cost} and entering {entering.Cost}");
        Play(g, c, Fire, g.Player2.Hero);
        Play(g, c, Frost, g.Player2.Hero);
        Core2026Proof.Check(g.Player2.Hero.Damage == 11 && c.Hero.Armor == 3, "Fire +2 and Frost Armor");
        body.Silence();
        g.DeathProcessingAndAuraUpdate();
        Play(g, c, Fire, g.Player2.Hero);
        Play(g, c, Frost, g.Player2.Hero);
        Core2026Proof.Check(nature.Cost == 2 && g.Player2.Hero.Damage == 20 && c.Hero.Armor == 3, "all school effects silenced");
    }

    private static void Kotori()
    {
        var g = Start();
        var c = g.Player1;
        var body = (Minion)Play(g, c, "TSC_074");
        var other = Summon(c, Yeti);
        Play(g, c, Nature, body);
        Play(g, c, Holy, other);
        Core2026Proof.Check(body.AttackDamage == 4 && other.AttackDamage == 7, "school and target required");
        Play(g, c, Holy, body);
        Core2026Proof.Check(body.AttackDamage == 7 && other.AttackDamage == 10, "Holy recast on another friendly minion");
        Restore(g);
    }

    private static void Nazjar()
    {
        foreach (var last in new[] { Arcane, Fire, Frost })
        {
            var g = Start();
            var c = g.Player1;
            var held = Add(c, "TID_709");
            Play(g, c, Strike);
            Core2026Proof.Check(held.Card.AssetId == 72024, "untyped spell ignored");
            Play(g, c, Frost, g.Player2.Hero);
            Core2026Proof.Check(held.Card.AssetId == 72034, "Frost form");
            Play(g, c, Fire, g.Player2.Hero);
            Core2026Proof.Check(held.Card.AssetId == 72033, "Fire replaces Frost");
            Play(g, c, last, last == Arcane ? null : g.Player2.Hero);
            int id = held.Id;
            g = Restore(g);
            c = g.Player1;
            held = g.IdEntityDic[id];
            var test = Add(c, Fire);
            var left = Summon(g.Player2, Yeti);
            var victim = Summon(g.Player2, Yeti);
            var right = Summon(g.Player2, Yeti);
            PlayEntity(g, c, held, last == Fire ? victim : null);
            Core2026Proof.Check(test.Cost == (last == Arcane ? 3 : 4) && c.Hero.Armor == (last == Frost ? 8 : 0), "form effects exclusive");
            Core2026Proof.Check(last == Fire ? victim.Zone == g.Player2.GraveyardZone && left.Damage == 2 && right.Damage == 2 :
                victim.Damage + left.Damage + right.Damage == 0, "Fire 5 and adjacent 2");
        }
    }

    private static void Constrictor()
    {
        var g = Start();
        Play(g, g.Player1, "TID_744");
        Core2026Proof.Check(g.Player1.Choice == null, "empty opponent hand");
        var blocked = Add(g.Player2, Strike);
        Add(g.Player2, Yeti);
        Add(g.Player2, Fire);
        Play(g, g.Player1, "TID_744");
        g = Restore(g);
        Answer(g, Strike, 3);
        End(g);
        g = Restore(g);
        var c = g.Player2;
        blocked = g.IdEntityDic[blocked.Id];
        Core2026Proof.Check(PlayLockRules.BlocksPlay(blocked) && !c.Options().Any(o => o.Source == blocked), "exact card locked");
        Play(g, c, Strike);
        End(g);
        End(g);
        Core2026Proof.Check(!PlayLockRules.BlocksPlay(blocked), "expired at owner turn end");
        PlayEntity(g, c, blocked);
        Core2026Proof.Check(g.Player1.Hero.Damage == 6, "both copies resolved on legal turns");
    }

    private static void Okani()
    {
        foreach (bool secretFirst in new[] { true, false })
        {
            var duel = Start();
            var defender = duel.Player1;
            if (secretFirst) Play(duel, defender, "MAW_006");
            Play(duel, defender, "TSC_032");
            Answer(duel, "TSC_032t", 2);
            if (!secretFirst) Play(duel, defender, "MAW_006");
            End(duel);
            var attacker = duel.Player2;
            Core2026Proof.Check(Play(duel, attacker, Yeti).Zone == attacker.GraveyardZone &&
                defender.SecretZone.Count == (secretFirst ? 0 : 1), "oldest counter consumes the first play");
            Core2026Proof.Check(Play(duel, attacker, Yeti).Zone == attacker.GraveyardZone &&
                defender.SecretZone.Count == 0 && attacker.BoardZone.Count == 0, "the second counter survives");
            Core2026Proof.Check(Play(duel, attacker, Yeti).Zone == attacker.BoardZone, "each counter expires once");
            Restore(duel);
        }
        foreach (bool minion in new[] { true, false })
        {
            var g = Start();
            Play(g, g.Player1, "TSC_032");
            g = Restore(g);
            Answer(g, minion ? "TSC_032t" : "TSC_032t2", 2);
            g = Restore(g);
            End(g);
            var c = g.Player2;
            string tested = minion ? "CS2_189" : Strike;
            if (minion) Play(g, c, Strike);
            else Play(g, c, Yeti);
            var victim = g.Player1.Hero;
            int before = victim.Damage;
            var stopped = Play(g, c, tested, minion ? victim : null);
            Core2026Proof.Check(stopped.Zone == c.GraveyardZone && victim.Damage == before &&
                !g.HistoryFacts.Query.Summons().Any(f => f.EntityId == stopped.Id) &&
                !g.HistoryFacts.Query.Deaths().Any(f => f.EntityId == stopped.Id), "counter paid without summon, damage or death");
            Play(g, c, tested, minion ? victim : null);
            Core2026Proof.Check(victim.Damage == before + (minion ? 1 : 3), "counter consumed exactly once");
            Restore(g);
        }
        var cancelled = Start();
        Play(cancelled, cancelled.Player1, "TSC_032");
        Answer(cancelled, "TSC_032t", 2);
        End(cancelled);
        var hand = cancelled.Player2;
        var nets = Add(hand, "TSC_023");
        Play(cancelled, hand, Naga);
        PlayEntity(cancelled, hand, nets, cancelled.Player1.Hero);
        Core2026Proof.Check(hand.Choice == null && cancelled.Player1.Hero.Damage == 2, "countered Naga never activates Nets");

        var death = Start();
        var inactive = (Minion)Play(death, death.Player1, "TSC_032");
        Answer(death, "TSC_032t", 2);
        Kill(death, inactive);
        End(death);
        Core2026Proof.Check(Play(death, death.Player2, Yeti).Zone == death.Player2.BoardZone, "dead Okani inactive");

        var game = Start(false);
        var body = (Minion)Play(game, game.Player1, "TSC_032");
        Answer(game, "TSC_032t2", 2);
        new SummonCopyTask(EntityType.SOURCE).Process(game, game.Player1, body, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        body.Silence();
        End(game);
        Play(game, game.Player2, Strike);
        Core2026Proof.Check(game.Player1.Hero.Damage == 0, "copied counter survives silence on original without presentation history");
        Play(game, game.Player2, Strike);
        Core2026Proof.Check(game.Player1.Hero.Damage == 3, "silenced counter inactive");
    }

    private static void Hooktusk()
    {
        foreach (string offer in new[] { "", "TSC_934t", "TSC_934t2", "TSC_934t3" })
        {
            var g = Start();
            var c = g.Player1;
            for (int i = 0; i < 6; i++) Kill(g, Summon(c, "CS2_146"));
            End(g);
            End(g);
            if (offer.Length != 0) Summon(c, "TSC_069"); // All minion types count.
            Add(g.Player2, Strike);
            Add(g.Player2, Fire);
            var deck = g.Player2.DeckZone.Select(p => p.Id).ToArray();
            var hand = g.Player2.HandZone.Select(p => p.Id).ToArray();
            var enemy = Summon(g.Player2, Yeti);
            Summon(g.Player2, "CS2_120");
            Play(g, c, "TSC_934");
            if (offer.Length == 0)
            {
                Core2026Proof.Check(c.Choice == null, "six prior Pirates insufficient");
                continue;
            }
            g = Restore(g);
            Answer(g, offer, 3);
            c = g.Player1;
            int Taken(int[] ids) => c.HandZone.Count(p => ids.Contains(p.Id) && p.Controller == c && p[GameTag.CONTROLLER] == c.PlayerId);
            Core2026Proof.Check(Taken(deck) == (offer == "TSC_934t" ? 5 : 0) &&
                Taken(hand) == (offer == "TSC_934t2" ? 2 : 0) &&
                (g.IdEntityDic[enemy.Id].Controller == c) == (offer == "TSC_934t3"), "plunder moves originals " + offer);
            Restore(g);
        }
    }

    private static void Azshara()
    {
        foreach (string relic in new[] { "", "TSC_641ta", "TSC_641tb", "TSC_641tc", "TSC_641td" })
        {
            var g = Start();
            var c = g.Player1;
            Play(g, c, Strike);
            var queen = Add(c, "TSC_641");
            Play(g, c, Strike);
            Play(g, c, Strike);
            if (relic.Length != 0) Play(g, c, Strike);
            PlayEntity(g, c, queen);
            if (relic.Length == 0)
            {
                Core2026Proof.Check(c.Choice == null, "only two spells while held");
                continue;
            }
            g = Restore(g);
            Answer(g, relic, 4);
            c = g.Player1;
            var item = c.HandZone.Single();
            Core2026Proof.Check(item.Card.IsSameCardAs(Cards.FromId(relic)), "selected relic");
            switch (relic)
            {
                case "TSC_641ta":
                    Play(g, c, Fire, g.Player2.Hero);
                    Core2026Proof.Check(item.Card.AssetId == 315 && item.Cost == 1, "ring first transformation");
                    Generic.Copy(c, item, item, Zone.HAND);
                    g = Restore(g);
                    c = g.Player1;
                    Play(g, c, Frost, g.Player2.Hero);
                    Core2026Proof.Check(c.HandZone.Count == 2 && c.HandZone.All(p => p.Cost == 1 && p.Card.IsSameCardAs(Cards.FromId(Frost))),
                        "both rings shift again after copy and restore");
                    PlayEntity(g, c, c.HandZone.First(), g.Player2.Hero);
                    Core2026Proof.Check(g.Player2.Hero.Damage == 24, "copied spell actually cast");
                    break;
                case "TSC_641tb":
                    PlayEntity(g, c, item);
                    var colossal = c.HandZone.Single();
                    Core2026Proof.Check(colossal.Cost == 1 && colossal.Card.ColossalAppendageIds.Count > 0, "discounted Colossal");
                    PlayEntity(g, c, colossal);
                    Core2026Proof.Check(c.BoardZone.Count > 2, "appendages summoned");
                    break;
                case "TSC_641tc":
                    PlayEntity(g, c, item);
                    Play(g, c, Strike);
                    Core2026Proof.Check(g.Player2.Hero.Damage == 17 && c.Hero.Weapon.Damage == 1, "Xal'atath damage and wear");
                    for (int i = 0; i < 4; i++) Play(g, c, Arcane);
                    Core2026Proof.Check(c.Hero.Weapon == null && g.Player2.Hero.Damage == 25, "fifth spell breaks weapon");
                    Play(g, c, Strike);
                    Core2026Proof.Check(g.Player2.Hero.Damage == 28, "broken weapon inactive");
                    break;
                case "TSC_641td":
                    foreach (var old in c.DeckZone.ToArray()) { c.DeckZone.Remove(old); c.SetasideZone.Add(old); }
                    int before = c.DeckZone.Count;
                    PlayEntity(g, c, item);
                    var made = c.DeckZone.Concat(c.HandZone).OfType<Spell>().ToArray();
                    Core2026Proof.Check(c.HandZone.Count == 2 && c.DeckZone.Count == before + 3 && made.Length == 5 &&
                        made.All(p => p.Card.Implemented && p.Cost == 1), "five discounted spells, two draws");
                    break;
            }
            Restore(g);
        }
    }
}
