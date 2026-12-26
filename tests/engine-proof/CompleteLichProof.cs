
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class CompleteLichProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, message);

    [GroupProof("complete-lich")]
    internal static void Run()
    {
        var failures = new List<Exception>();
        void Prove(string id, int dbf, Action scenario)
        {
            try
            {
                var card = Cards.FromId(id);
                Check(card.AssetId == dbf && card.Implemented && WildCatalog.IsConstructed(id), id + " printing");
                scenario();
                Console.WriteLine("PASS " + id);
            }
            catch (Exception e) { failures.Add(new Exception(id, e)); }
        }
        Prove("RLK_214", 84245, Scythe);
        Prove("NX2_044", 87285, Peddler);
        Prove("RLK_803", 84003, Rommath);
        Prove("RLK_608", 84300, Asvedon);
        Prove("RLK_218", 86557, Arcanist);
        Prove("RLK_677", 93434, Redirect);
        Prove("NX2_033", 86722, Polarity);
        Prove("RLK_591", 86317, Bonelord);
        Prove("RLK_527", 83089, Timewarden);
        Prove("RLK_919", 84399, Anachronos);
        Prove("RLK_604", 93881, Phoenix);
        if (failures.Count != 0) throw new AggregateException(failures);
    }

    private static Game Opening(bool skip, params string[] deck)
    {
        var g = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, Shuffle = false, SkipMulligan = skip, History = true,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.MAGE,
            Player1Deck = deck.Concat(Enumerable.Repeat("CS2_105", 30 - deck.Length)).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList()
        });
        g.StartGame();
        return g;
    }

    private static Game Setup(params string[] deck)
    {
        var g = Opening(true, deck);
        foreach (var p in new[] { g.Player1, g.Player2 })
        {
            p.BaseMana = 10;
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
        }
        return g;
    }

    private static Game Saved(Game g) => Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
    private static void Cycle(Game g) { End(g); End(g); }
    private static bool Is(IPlayable p, string id) => p.Card.IsSameCardAs(Cards.FromId(id));
    private static IPlayable[] Offers(Controller p) => p.Choice.Choices.Select(id => p.Game.IdEntityDic[id]).ToArray();

    private static void Scythe()
    {
        var opening = Opening(false, "CS2_172", "CS2_171", "RLK_214");
        var first = opening.Player1;
        Check(first.HandZone.Any(x => Is(x, "RLK_214")) && first.HandZone.All(x => x is not Minion && !Is(x, "RLK_214t"))
            && first.DeckZone.All(x => x is not Minion && !Is(x, "RLK_214t")), "reserve two before mulligan");
        opening = Saved(opening);
        first = opening.Player1;
        Check(opening.Process(ChooseTask.Mulligan(first, first.Choice.Choices.Where(id =>
            !Is(opening.IdEntityDic[id], "RLK_214")).ToList())), "replace starting weapon");
        Check(opening.Process(ChooseTask.Mulligan(opening.Player2, opening.Player2.Choice.Choices.ToList())), "second keeps");
        Check(first.DeckZone.Any(x => Is(x, "RLK_214")) && first.HandZone.All(x => !Is(x, "RLK_214t")),
            "weapon shuffled back, replacement not a soul");
        opening.MainBegin();
        Check(first.DeckZone.Concat(first.HandZone).Count(x => Is(x, "RLK_214t")) == 2, "weapon still leaves two souls");
        var g = Setup("CS2_182", "CS2_182", "CS2_172", "CS2_171", "RLK_214");
        var p = g.Player1;
        Check(p.DeckZone.Count(x => x is Minion) <= 1 && p.DeckZone.Count(x => Is(x, "RLK_214t")) >= 2,
            "three distinct minions consumed before deal");
        Play(g, p, "RLK_214t");
        var options = Offers(p);
        Check(options.Length == 3 && options.Select(x => x.Card.AssetId).Distinct().Count() == 3, "three real choices");
        var pick = options.Single(x => Is(x, "CS2_172"));
        foreach (var fork in new[] { g.CloneExact(history: true), Saved(g) })
        {
            var owner = fork.Player1;
            DiscoverRealProof.Answer(fork, pick.Id);
            Check(owner.HandZone.Any(x => Is(x, "CS2_172")), "chosen minion in hand");
            var soul = Add(owner, "RLK_214t");
            var copy = Generic.Copy(owner, soul, soul, Zone.HAND);
            PlayEntity(fork, owner, copy);
            Check(Offers(owner).Length == 2 && Offers(owner).All(x => !Is(x, "CS2_172")), "copies share depleted pool");
            DiscoverRealProof.Answer(fork, Offers(owner)[0].Id);
            PlayEntity(fork, owner, soul);
            Check(Offers(owner).Length == 1, "last soul");
            DiscoverRealProof.Answer(fork, Offers(owner)[0].Id);
            Play(fork, owner, "RLK_214t");
            Check(owner.Choice == null && owner.HandZone.Count == 3, "no repeated result");
            End(fork);
            Play(fork, fork.Player2, "RLK_214t");
            Check(fork.Player2.Choice == null, "other player has no pool");
        }
    }

    private static void Peddler()
    {
        var g = Setup();
        var seller = (Minion)Play(g, g.Player1, "NX2_044");
        var options = Offers(g.Player1);
        Check(options.Length == 3 && options.All(o => o.Card.Cost == 1) &&
            options.Select(o => o.Card.AssetId).Distinct().Count() == 3, "distinct 1-cost offers");
        g = Saved(g);
        DiscoverRealProof.Answer(g, options[1].Id);
        var p = g.Player1;
        Check(p.HandZone.Single().Id == options[1].Id && g.Player2.Choice == null, "seller chose first");
        Kill(g, (Minion)g.IdEntityDic[seller.Id]);
        End(g);
        var answers = Offers(g.Player2);
        Check(answers.Select(o => o.Card.AssetId).SequenceEqual(options.Select(o => o.Card.AssetId)), "same question");
        foreach (int index in new[] { 0, 1 })
        {
            var fork = index == 0 ? g.CloneExact(history: true) : Saved(g);
            DiscoverRealProof.Answer(fork, answers[index].Id);
            var hand = fork.Player2.HandZone;
            Check(hand.Count == 1 + index && hand.Any(o => Is(o, "CS2_182")), "one normal draw, only correct guess pays");
            if (index == 1) Check(hand.Any(o => o.Id != options[1].Id && o.Card.IsSameCardAs(options[1].Card)), "independent copy");
            Cycle(fork);
            Check(fork.Player2.Choice == null, "no repeated guess");
        }

        g = Setup();
        for (int i = 0; i < 2; i++)
        {
            Play(g, g.Player1, "NX2_044");
            DiscoverRealProof.Answer(g, Offers(g.Player1)[i].Id);
        }
        End(g);
        DiscoverRealProof.Answer(g, Offers(g.Player2)[0].Id);
        Check(g.Player2.HandZone.Count == 1 && g.Player2.Choice != null, "second guess precedes turn draw");
        g = Saved(g);
        DiscoverRealProof.Answer(g, Offers(g.Player2)[1].Id);
        Check(g.Player2.HandZone.Count == 3 && g.Player2.Choice == null, "two rewards plus one turn draw");
    }

    private static void Rommath()
    {
        var g = Setup();
        var p = g.Player1;
        var original = p.DeckZone.TopCard;
        Generic.Draw(p, original);
        PlayEntity(g, p, original);
        Play(g, p, "EX1_606");
        Play(g, p, "EX1_606");
        Play(g, p, "CS2_105"); // generated copy of the very same printing as the starting spell
        int before = p.Hero.AttackDamage;
        g.Random.SetSeed(-2, 1); // first shuffle index is 2
        var expected = new[] { 1023, 1023, 1007 };
        expected.Shuffle(g.Random.Clone());
        Check(expected[0] == 1007, "fixture exercises out-of-order recast");
        foreach (var fork in new[] { Saved(g), g })
        {
            var caster = fork.Player1;
            Play(fork, caster, "RLK_803");
            var order = fork.HistoryFacts.Query.Casts().Where(f => f.CasterKind == HistoryCastKind.Effect &&
                f.Outcome == HistoryCastOutcome.Completed).Select(f => f.Definition.ReadDefinition().AssetId);
            Check(order.SequenceEqual(expected), "recast shuffled with saved RNG: " + string.Join(",", order));
            Check(caster.Hero.Armor == 20 && caster.Hero.AttackDamage == before + 4, "generated repeats, no starting spell");
        }
        g = Saved(g);
        p = g.Player1;
        Play(g, p, "RLK_803");
        Check(p.Hero.Armor == 20 && p.Hero.AttackDamage == before + 4, "once per player");
    }

    private static void Asvedon()
    {
        var g = Setup();
        Play(g, g.Player1, "RLK_608");
        Check(g.CurrentPlayer.Hero.Armor == 0, "no history");
        End(g);
        Play(g, g.Player2, "CS2_105");
        Play(g, g.Player2, "EX1_606");
        End(g);
        g = Saved(g);
        var p = g.Player1;
        int count = p.HandZone.Count;
        var body = (Minion)Play(g, p, "RLK_608");
        Check(body.HasTaunt && p.Hero.Armor == 5 && p.HandZone.Count == count + 1 && p.Hero.AttackDamage == 0,
            "cast a copy of last opposing spell");
    }

    private static void Arcanist()
    {
        var g = Setup();
        var p = g.Player1;
        var body = (Minion)Play(g, p, "RLK_218");
        var spell = Add(p, "CS2_024");
        var victim = Summon(g.Player2, "CS2_200");
        Check(!spell.IsValidPlayTarget(p.Hero) && !spell.IsValidPlayTarget(g.Player2.Hero) &&
            spell.ValidPlayTargets.All(t => t is Minion) && p.Options().All(o => o.Source != spell || o.Target is Minion),
            "both heroes excluded from spells");
        var battlecry = Add(p, "EX1_166");
        Check(battlecry.ChooseOnePlayables.Any(o => o.IsValidPlayTarget(g.Player2.Hero)), "Choose One Battlecry still targets heroes");
        PlayEntity(g, p, spell, victim);
        Check(victim.Damage == 5, "spell damage +2");
        Kill(g, body);
        g = Saved(g);
        spell = Add(g.Player1, "CS2_029");
        Check(!spell.IsValidPlayTarget(g.Player2.Hero), "battlecry persists without source");
        Cycle(g);
        Check(spell.IsValidPlayTarget(g.Player2.Hero), "targeting restored");
    }

    private static void Redirect()
    {
        var g = Setup();
        var guard = Summon(g.Player2, "RLK_677");
        var victim = Summon(g.Player1, "CS2_200");
        Play(g, g.Player1, "CS2_024", victim);
        Check(victim.Damage == 0 && guard.Damage == 3 && guard.IsFrozen, "enemy spell redirected from either board");
        Play(g, g.Player1, "CS2_024", g.Player2.Hero);
        Check(g.Player2.Hero.Damage == 3 && guard.Damage == 3, "heroes unaffected");
        End(g);
        Play(g, g.Player2, "CS2_024", victim);
        Check(victim.Damage == 3, "own spells untouched");
    }

    private static void Polarity()
    {
        var g = Setup();
        var p = g.Player1;
        var fresh = Summon(p, "NX2_033");
        var beforeCost = g.SaveSnapshot();
        CostRules.AffordableSpells(p, new[] { Cards.FromId("EX1_606"), Cards.FromId("CS2_029") });
        Check(beforeCost.SequenceEqual(g.SaveSnapshot()), "odd/even cost quotes do not initialize health or change state");
        var probe = Add(p, "EX1_606");
        Check(probe.Cost == 1 && fresh.HasTaunt, "fresh Thaddius is odd");
        fresh.Silence();
        Check(probe.Cost == 3, "silence stops discount");
        Kill(g, fresh);
        var thaddius = Add(p, "NX2_033");
        var odd = Add(p, "EX1_606");
        var even = Add(p, "CS2_029");
        var inDeck = Entity.FromCard(p, thaddius.Card);
        p.DeckZone.Add(inDeck, 0);
        Cycle(g);
        Check(odd.Cost == 3 && even.Cost == 4, "no aura while held");
        var copy = Generic.Copy(p, thaddius, thaddius, Zone.HAND);
        PlayEntity(g, p, copy);
        Check(even.Cost == 2 && odd.Cost == 3, "copy preserves hand polarity");
        Generic.Draw(p, inDeck);
        PlayEntity(g, p, inDeck);
        Check(even.Cost == 0 && odd.Cost == 3, "deck polarity and stacking");
        g = Saved(g);
        Cycle(g);
        p = g.Player1;
        Check(g.IdEntityDic[odd.Id].Cost == 0 && g.IdEntityDic[even.Id].Cost == 4, "both board copies flip");
        foreach (var m in p.BoardZone.Interactable) Kill(g, m);
        Check(g.IdEntityDic[odd.Id].Cost == 3, "aura removed");
    }

    private static void Bonelord()
    {
        var g = Setup();
        var p = g.Player1;
        var body = (Minion)Play(g, p, "RLK_591");
        Kill(g, body);
        var card = Add(p, "CS2_200");
        Check(card.Cost == 6, "already played a card this turn");
        Cycle(g);
        g = Saved(g);
        p = g.Player1;
        Check(g.IdEntityDic[card.Id].Cost == 0 && p.Hero.HeroPower.Cost != 0, "first card free, hero power unchanged");
        PlayEntity(g, p, g.IdEntityDic[card.Id]);
        var next = Add(p, "CS2_172");
        Check(next.Cost == 2, "only first card");
        Cycle(g);
        Check(g.State != State.COMPLETE && next.Cost == 0, "third turn still playable");
        End(g);
        Check(g.State == State.COMPLETE && p.PlayState == PlayState.LOST, "dies at third friendly end");
    }

    private static void Timewarden()
    {
        var g = Setup();
        var p = g.Player1;
        var body = (Minion)Play(g, p, "RLK_527");
        Check(!body.HasDivineShield && !body.HasTaunt, "no retroactive grant");
        Kill(g, body);
        var first = Summon(p, "EX1_116t");
        Check(first.HasDivineShield && first.HasTaunt && !Summon(g.Player2, "EX1_116t").HasTaunt, "friendly Dragons only");
        End(g);
        Check(Summon(p, "EX1_116t").HasDivineShield, "enemy turn");
        g = Saved(g);
        End(g);
        p = g.Player1;
        Check(Summon(p, "EX1_116t").HasTaunt && !Summon(p, "CS2_172").HasDivineShield, "next turn");
        End(g);
        Check(!Summon(p, "EX1_116t").HasTaunt && ((Minion)g.IdEntityDic[first.Id]).HasTaunt, "expires without revoking grants");
    }

    private static void Anachronos()
    {
        var g = Setup();
        var p = g.Player1;
        var active = Summon(p, "NX2_033");
        var probe = Add(p, "EX1_606");
        Check(probe.Cost == 1, "aura active before departure");
        var a = Summon(p, "CS2_200");
        a.Damage = 2;
        var b = Summon(g.Player2, "CS2_182");
        var kept = Summon(g.Player2, "RLK_604t");
        var body = (Minion)Play(g, p, "RLK_919");
        Check(p.BoardZone.Interactable.Single() == body && g.Player2.BoardZone.Count == 1 && kept.Untouchable
            && a.Zone == p.SetasideZone && b.Zone == g.Player2.SetasideZone, "both boards, no deaths, egg stays");
        Check(probe.Cost == 3, "absent aura suspended");
        Kill(g, body);
        Cycle(g);
        Check(p.BoardZone.Count == 0 && g.Player2.BoardZone.Count == 1, "no early return");
        var fork = g.CloneExact(history: true);
        while (!fork.Player2.BoardZone.IsFull) Summon(fork.Player2, "CS2_172");
        Cycle(fork);
        Check(fork.IdEntityDic[b.Id].Zone == fork.Player2.SetasideZone, "no room");
        g = Saved(g);
        Cycle(g);
        var returned = g.Player1;
        Check(returned.BoardZone.Interactable.First().Id == active.Id && g.IdEntityDic[probe.Id].Cost == 1, "return in order, resume aura");
        Check(returned.BoardZone.Interactable.Last().Id == a.Id && ((Minion)g.IdEntityDic[a.Id]).Damage == 2 &&
            !((Minion)g.IdEntityDic[a.Id]).CanAttack && g.Player2.BoardZone.Interactable.Single().Id == b.Id,
            "second owner start, original entities and damage, summoning sickness");
    }

    private static void Phoenix()
    {
        var g = Setup();
        var m = (Minion)Play(g, g.Player1, "RLK_604");
        var target = Summon(g.Player2, "CS2_200");
        for (int i = 0; i < 3; i++)
        {
            Kill(g, m);
            var p = g.Player1;
            Check(p.BoardZone.Count == 1 && !p.BoardZone.AnyInteractable(), "egg occupies slot");
            Play(g, p, "CS2_024", g.Player2.Hero);
            Check(!p.BoardZone.AnyInteractable(), "non-Fire ignored");
            if (i == 0)
            {
                End(g);
                Play(g, g.Player2, "CS2_029", p.Hero);
                Check(!p.BoardZone.AnyInteractable(), "opposing Fire ignored");
                End(g);
                g = Saved(g);
            }
            p = g.Player1;
            Play(g, p, "CS2_029", g.Player2.Hero);
            m = p.BoardZone.Interactable.Single();
            Check(Is(m, "RLK_604") && m.IsRush && m.Health == 4, "Fire revives current print at full health");
            Check(p.Options().Any(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
                task.Source == m && task.Target?.Id == target.Id), "revived minion may Rush");
        }

        g = Setup();
        var owner = g.Player1;
        Kill(g, Summon(owner, "RLK_604a"));
        Play(g, owner, "CS2_029", g.Player2.Hero);
        var last = owner.BoardZone.Interactable.Single();
        Check(Is(last, "RLK_604b") && last.IsRush, "finite token's last revival");
        Kill(g, last);
        Check(owner.BoardZone.Count == 0, "final token stays dead");
    }
}
