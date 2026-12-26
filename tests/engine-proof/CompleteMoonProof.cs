
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
using Fixture = BlackTempleProof;

internal static class CompleteMoonProof
{
    private const string Yeti = "CS2_182", Croc = "CS2_120", Wisp = "CS2_231", Fireball = "CS2_029";

    private static void Check(bool ok, string message) => Core2026Proof.Check(ok, message);

    [GroupProof("complete-moon")]
    internal static void Run()
    {
        var cases = new (string Id, int Dbf, Action Test)[] {
            ("DMF_516", 61162, Copies), ("DMF_236", 61187, Yogg), ("DMF_105", 61291, Toss),
            ("DMF_195", 61306, Snack), ("DMF_254", 61503, Shattered), ("DMF_074", 61640, Silas),
            ("DMF_075", 61649, Weight), ("DMF_088", 61839, Rifle), ("YOP_001", 61939, Studies),
            ("YOP_017", 61955, Banana), ("YOP_018", 61956, Ivory), ("YOP_024", 61962, Guidance),
            ("YOP_029", 61967, Pouch)
        };
        foreach (var (id, dbf) in new (string, int)[] {
            ("DMF_074a",63280), ("DMF_074b",63281), ("DMF_075a",61650), ("DMF_075a2",61651),
            ("DMF_105t",61292), ("DMF_236t",67182), ("DMF_254t3",61873), ("DMF_254t4",61874),
            ("DMF_254t5",61875), ("DMF_254t5t",61879), ("DMF_254t7",61877), ("YOP_001e",62005),
            ("YOP_018e",71162), ("YOP_024t",63148), ("EX1_014t",1694) })
        {
            var card = Cards.FromId(id);
            Check(card.AssetId == dbf && !card.Collectible && card.Implemented, id + " dependency");
        }
        var failures = new List<Exception>();
        foreach (var (id, dbf, test) in cases)
        {
            try
            {
                var card = Cards.FromId(id);
                Check(card.AssetId == dbf && card.Implemented && card.Collectible && (int)card.Set == 1466 &&
                    card.ExcludeFromLegacyRandomPools && WildCatalog.IsConstructed(id) &&
                    EffectModules.ByDbfId.GetValueOrDefault(dbf) == id, id + " Wild registration");
                test();
                Console.WriteLine($"PASS complete-moon {id} {dbf}");
            }
            catch (Exception ex) { failures.Add(new Exception(id, ex)); }
        }
        if (failures.Count > 0) throw new AggregateException(failures);
    }

    private static IPlayable Use(Game g, string id, ICharacter target = null)
    {
        var c = g.CurrentPlayer;
        c.UsedMana = 0;
        var card = Add(c, id);
        Fixture.Play(g, card, target);
        return card;
    }

    private static IPlayable[] Offers(Game g, bool discover = true)
    {
        var choice = g.CurrentPlayer.Choice;
        Check(choice != null && (choice.HistoryDiscoverId != 0) == discover, "expected choice, Discover=" + discover);
        return choice.Choices.Select(id => g.IdEntityDic[id]).ToArray();
    }

    private static void Choose(Game g, int entity)
    {
        var pending = g.GetPendingDecisions().Single(d => d.ControllerId == g.CurrentPlayer.Id);
        int option = pending.Options.Single(o => o.EntityId == entity).OptionId;
        Check(g.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { option }), out _),
            "accept selected offer");
    }

    private static void Copies()
    {
        var empty = Fixture.NewGame(CardClass.ROGUE);
        B15DrawReplacementProof.EmptyDeck(empty.Player1);
        Use(empty, "DMF_516");
        Check(empty.Player1.Choice == null && empty.Player1.Hero.Damage == 0, "empty deck has no offers or fatigue");

        var g = Fixture.NewGame(CardClass.ROGUE);
        var c = g.Player1;
        var copies = new[] { Croc, Wisp, Croc }.Select(id => Entity.FromCard(c, Cards.FromId(id))).ToArray();
        foreach (var card in copies) c.DeckZone.PutOnTop(card);
        Use(g, "DMF_516");
        var offers = Offers(g);
        Check(offers.Length == 3 && c.HandZone.Count == 0, "one offer per distinct deck card");
        int selected = offers.Single(p => p.Card.Id == Croc).Id;
        Fixture.VerifyCloneAndSnapshot(g, "Shek'zara", branch =>
        {
            Choose(branch, selected);
            var p = branch.Player1;
            Check(p.HandZone.Select(x => x.Id).Order().SequenceEqual(new[] { copies[0].Id, copies[2].Id }.Order())
                && p.DeckZone.Any(x => x.Id == copies[1].Id), "draw both originals and leave the other card");
        });
    }

    private static void Silas()
    {
        var doubled = Fixture.NewGame(CardClass.ROGUE);
        Summon(doubled.Player1, "LOE_077");
        var actor = Add(doubled.Player1, "DMF_074");
        Check(doubled.Process(PlayCardTask.Any(doubled.Player1, actor, zonePosition: 1)), "double rotation");
        Choose(doubled, Offers(doubled, false)[1].Id);
        Check(doubled.Player1.Choice == null && actor.Controller == doubled.Player1,
            "Silas changes sides, then the repeated rotation returns him");
        foreach (bool clockwise in new[] { true, false })
        {
            var g = Fixture.NewGame(CardClass.ROGUE);
            var c = g.Player1;
            var left = Summon(c, Croc);
            var first = Summon(g.Player2, Yeti);
            var last = Summon(g.Player2, Wisp);
            var sleeper = Summon(g.Player2, "BT_004");
            var silas = Add(c, "DMF_074");
            Check(g.Process(PlayCardTask.Any(c, silas, zonePosition: 1)), "play Silas at right");
            var pick = Offers(g, false).Single(o => o.Card.Id == (clockwise ? "DMF_074a" : "DMF_074b"));
            Choose(g, pick.Id);
            Check(sleeper.Controller == g.Player2 && sleeper.Untouchable && c.BoardZone.CountInteractable() == 2
                && (clockwise ? c.BoardZone.LastInteractable == last && g.Player2.BoardZone.FirstInteractable == left
                    : c.BoardZone.FirstInteractable == first && g.Player2.BoardZone.LastInteractable == silas),
                "opposite edges rotate and skip Dormant");
        }
    }

    private static void Weight()
    {
        var last = Fixture.NewGame(CardClass.DRUID);
        B15DrawReplacementProof.EmptyDeck(last.Player1);
        last.Player1.DeckZone.PutOnTop(Entity.FromCard(last.Player1, Cards.FromId(Wisp)));
        Use(last, "DMF_075");
        Check(last.Player1.Choice == null && last.Player1.HandZone.Single().Card.Id == Wisp
            && last.Player1.Hero.Damage == 0, "no guess or second draw on an empty deck");

        foreach (var (next, guess, win) in new[] { (Yeti, "DMF_075a", true), (Wisp, "DMF_075a2", true),
            (Croc, "DMF_075a", false), (Croc, "DMF_075a2", false), (Yeti, "DMF_075a2", false) })
        {
            var g = Fixture.NewGame(CardClass.DRUID);
            var c = g.Player1;
            var second = Entity.FromCard(c, Cards.FromId(next));
            c.DeckZone.PutOnTop(second);
            c.DeckZone.PutOnTop(Entity.FromCard(c, Cards.FromId(Croc)));
            Use(g, "DMF_075");
            Check(c.HandZone.Single().Card.Id == Croc && c.DeckZone.TopCard == second, "first draw before guess");
            int pick = Offers(g, false).Single(o => o.Card.Id == guess).Id;
            Fixture.VerifyCloneAndSnapshot(g, "Guess the Weight", branch =>
            {
                Choose(branch, pick);
                var p = branch.Player1;
                Check(branch.IdEntityDic[second.Id].Zone.Type == (win ? Zone.HAND : Zone.DECK)
                    && p.HandZone.Count == (win ? 2 : 1), "strict comparison and no draw on tie");
            });
        }
    }

    private static void Secret(Game g, CardClass cls)
    {
        var offers = Offers(g);
        Check(offers.Length == 3 && offers.Select(p => p.Card.Identity).Distinct().Count() == 3
            && offers.All(x => x.Card.IsSecret && x.Card.Class == cls && !g.CurrentPlayer.SecretZone.HasSameCard(x.Card)),
            "three distinct available class Secrets");
        var selected = offers[1];
        Choose(g, selected.Id);
        Check(selected.Zone == g.CurrentPlayer.SecretZone && selected.IsExhausted, "selected Secret cast in place");
    }

    private static void Toss()
    {
        var g = Fixture.NewGame(CardClass.MAGE);
        var c = g.Player1;
        Use(g, "DMF_105");
        Secret(g, CardClass.MAGE);
        Check(c.Choice == null && c.SecretZone.Count == 1 && c.UsedMana == 4, "one Secret on base cast");
        var held = Add(c, "DMF_105");
        Use(g, Yeti);
        Check(held.Card.Id == "DMF_105", "equal cost does not corrupt");
        Use(g, "CS2_200");
        Check(held.Card.Id == "DMF_105t", "strictly higher cost corrupts Ring Toss");
        c.UsedMana = 0;
        Fixture.Play(g, held);
        Secret(g, CardClass.MAGE);
        Fixture.VerifyCloneAndSnapshot(g, "Ring Toss second pick", branch =>
        {
            Secret(branch, CardClass.MAGE);
            Check(branch.Player1.SecretZone.Count == 3 && branch.Player1.Choice == null &&
                branch.Player1.UsedMana == 4, "two sequential free Secret casts");
        });
    }

    private static void Rifle()
    {
        var g = Fixture.NewGame(CardClass.HUNTER);
        var p = g.Player1;
        Use(g, "DMF_088");
        Check(p.Choice == null && g.Process(HeroAttackTask.Any(p, g.Player2.Hero)), "hero attack opens choice");
        Secret(g, CardClass.HUNTER);
        End(g);
        End(g);
        Check(g.Process(HeroAttackTask.Any(p, g.Player2.Hero)) && p.Hero.Weapon == null, "last durability consumed");
        Fixture.VerifyCloneAndSnapshot(g, "Rifle after breaking", branch =>
        {
            Secret(branch, CardClass.HUNTER);
            Check(branch.Player1.SecretZone.Count == 2 && branch.Player1.Choice == null, "last attack casts Secret");
        });
    }

    private static void Snack()
    {
        var g = Fixture.NewGame(CardClass.PALADIN);
        var c = g.Player1;
        c.Hero.Damage = 18;
        Use(g, "DMF_195");
        var spells = Offers(g);
        Check(spells.All(x => x.Card.Type == CardType.SPELL && x.Card.Id != "DMF_195"
            && CardClassRules.IsAllowedInDeck(x.Card, c.HeroClass)), "legal class spells");
        var pick = spells.MaxBy(p => p.Card.Cost);
        Choose(g, pick.Id);
        Check(pick.Card.Cost > 0 && c.HandZone.Single() == pick && c.Hero.Damage == 18 - pick.Card.Cost,
            "heal for the cost of the selected spell");
    }

    private static void Studies()
    {
        var g = Fixture.NewGame(CardClass.DEMONHUNTER);
        var p = g.Player1;
        var one = Add(p, "BT_491");
        var two = Add(p, "BT_480");
        Use(g, "YOP_001");
        var offers = Offers(g);
        Check(offers.Length == 3 && offers.All(x => x.Card[GameTag.OUTCAST] != 0), "Outcast only");
        Choose(g, offers[1].Id);
        Use(g, Wisp);
        End(g);
        End(g);
        Check(one.Cost == 1 && two.Cost == 0 && offers[1].Zone == p.HandZone, "discount survives a turn and ordinary play");
        Fixture.VerifyCloneAndSnapshot(g, "Studies", branch =>
        {
            Fixture.Play(branch, branch.IdEntityDic[one.Id]);
            Check(branch.Player1.UsedMana == 1 && branch.IdEntityDic[two.Id].Cost == 1,
                "only first Outcast card consumes discount");
        });
    }

    private static void Guidance()
    {
        foreach (int index in new[] { 0, 1, 2 })
        {
            var g = Fixture.NewGame(CardClass.SHAMAN);
            Use(g, "YOP_024");
            var options = Offers(g, false);
            Check(options.Length == 3 && options[2].Card.Id == "YOP_024t"
                && options.Take(2).All(x => x.Card.Type == CardType.SPELL && x.Card.Id != "YOP_024")
                && !options[0].Card.IsSameCardAs(options[1].Card), "two spells and Spirit Path");
            Fixture.VerifyCloneAndSnapshot(g, "Guidance", branch =>
            {
                var p = branch.Player1;
                Choose(branch, options[index].Id);
                var expected = index == 2 ? options.Take(2) : options.Skip(index).Take(1);
                Check(p.HandZone.Select(x => x.Card.Id).SequenceEqual(expected.Select(x => x.Card.Id))
                    && p.OverloadOwed == (index == 2 ? 1 : 0) && !branch.HistoryFacts.Query.Discoveries().Any(),
                    "selected spell(s), conditional Overload, no Discover");
                End(branch);
                End(branch);
                Check(p.OverloadLocked == (index == 2 ? 1 : 0), "next turn crystals");
            });
        }
    }

    private static void Pouch()
    {
        var high = Fixture.NewGame(CardClass.HUNTER);
        high.Player1.TemporaryMana = 20;
        var source = Use(high, "YOP_029");
        var pool = Cards.RandomPool(high, PoolDestination.Hand, source, high.Player1);
        int highest = pool.ClassAndNeutral(CardClass.HUNTER).Max(x => x.Cost);
        var offers = Offers(high);
        Check(highest < high.Player1.RemainingMana && offers.All(x => x.Card.Cost == highest),
            "when no exact cost exists use the highest available lower cost");
        Choose(high, offers[0].Id);

        foreach (int mana in new[] { 1, 6 })
        {
            var g = Fixture.NewGame(CardClass.HUNTER);
            var p = g.Player1;
            p.BaseMana = mana;
            Use(g, "YOP_029");
            var options = Offers(g);
            Check(options.Length == 3 && options.All(o => o.Card.Cost == mana - 1
                && CardClassRules.IsAllowedInDeck(o.Card, p.HeroClass)), "use available mana after payment");
            Choose(g, options[2].Id);
            Check(p.HandZone.Single() == options[2], "only selected card enters hand");
        }
    }

    private static void Ivory()
    {
        var twice = Fixture.NewGame(CardClass.MAGE, history: false);
        Summon(twice.Player1, "LOE_077");
        Use(twice, "YOP_018");
        var a = Offers(twice)[0];
        Choose(twice, a.Id);
        var b = Offers(twice).First(x => !a.Card.IsSameCardAs(x.Card));
        Choose(twice, b.Id);
        Use(twice, Fireball, twice.Player2.Hero);
        Check(twice.Player1.HandZone.Count(x => x.Card.IsSameCardAs(a.Card)) == 2 &&
            twice.Player1.HandZone.Count(x => x.Card.IsSameCardAs(b.Card)) == 2,
            "repeated battlecry retains both choices without presentation history");

        var g = Fixture.NewGame(CardClass.MAGE);
        var p = g.Player1;
        var body = Use(g, "YOP_018");
        var options = Offers(g);
        Check(options.Length == 3 && options.All(o => o.Card.Type == CardType.SPELL &&
            System.Numerics.BitOperations.PopCount((uint)o.Card[GameTag.MULTIPLE_CLASSES]) == 2), "dual-class spells only");
        var chosen = options[1];
        Choose(g, chosen.Id);
        var copy = Generic.Copy(p, body, body, Zone.PLAY);
        g.DeathProcessingAndAuraUpdate();
        Check(chosen.Zone == p.HandZone && copy.Zone == p.BoardZone, "selected spell and copied minion");
        Fixture.VerifyCloneAndSnapshot(g, "Ivory captured spell", branch =>
        {
            var c = branch.Player1;
            Use(branch, Fireball, branch.Player2.Hero);
            Check(c.HandZone.Count(x => x.Card.Id == chosen.Card.Id) == 3 &&
                branch.IdEntityDic[body.Id][GameTag.SPELLBURST] == 0 && branch.IdEntityDic[copy.Id][GameTag.SPELLBURST] == 0,
                "both Spellbursts recall the selected spell");
            Use(branch, Fireball, branch.Player2.Hero);
            Check(c.HandZone.Count == 3, "no retrigger");
        });
    }

    private static void Banana()
    {
        var g = Fixture.NewGame(CardClass.ROGUE);
        var c = g.Player2;
        Use(g, "YOP_017");
        End(g);
        Check(c.NumCardsDrawnThisTurn == 1 && g.Player1.SecretZone.Count == 1, "first turn draw is safe");
        Add(c, Wisp);
        End(g);
        End(g);
        var doomed = Entity.FromCard(c, Cards.FromId("EX1_012"));
        c.DeckZone.PutOnTop(doomed);
        Fixture.VerifyCloneAndSnapshot(g, "Shenanigans armed", branch =>
        {
            var p = branch.Player2;
            var banana = Generic.Draw(p);
            Check(banana == branch.IdEntityDic[doomed.Id] && banana.Cost == 1, "draw returns the transformed card");
            Check(p.NumCardsDrawnThisTurn == 2 && banana.Zone == p.HandZone && banana.Card.Id == "EX1_014t"
                && banana is Spell && !banana.HasDeathrattle && branch.Player1.SecretZone.Count == 0, "second draw transforms once");
            var target = Summon(p, Croc);
            Fixture.Play(branch, banana, target);
            Check(target.AttackDamage == 3 && target.Health == 4 && Generic.Draw(p).Card.Id == Yeti,
                "Banana buffs the chosen minion and third draw unaffected");
        });
    }

    private static void Yogg()
    {
        // Select a reproducible RNG seed for a specific effect, independent of pool ordering.
        foreach (bool legalTarget in new[] { true, false })
        {
            var test = Fixture.NewGame(CardClass.PALADIN);
            var secret = Use(test, "DMF_236");
            End(test);
            var caster = test.Player2;
            var paid = Add(caster, Fireball);
            paid.Cost = 2;
            var minion = legalTarget ? Summon(caster, Croc) : null;
            var spells = Cards.RandomPool(test, PoolDestination.Other, secret, caster).All
                .Where(x => x.Type == CardType.SPELL && x.Cost == 2).ToArray();
            int buff = Array.FindIndex(spells, x => x.IsSameCardAs(Cards.FromId("CS2_009")));
            Check(buff >= 0, "Mark of the Wild available");
            int seed = Enumerable.Range(1, 10000).First(i => new Util.DeepCloneableRandom(i).Next(spells.Length) == buff);
            test.SetRandomSeed(seed);
            Fixture.Play(test, paid, test.Player1.Hero);
            Check(paid.Card.IsSameCardAs(Cards.FromId("CS2_009")) && paid.Zone == caster.GraveyardZone && caster.UsedMana == 2
                && test.Player1.Hero.Damage == 0 && caster.NumSpellsPlayedThisGame == 1,
                "uses discounted cost and never resolves the original Fireball");
            if (legalTarget)
                Check(minion.HasTaunt && minion.AttackDamage == 4 && minion.Health == 6,
                    "replacement picks a fresh valid target");
            else Check(!caster.BoardZone.AnyInteractable(), "no legal target fizzles");
        }
        var g = Fixture.NewGame(CardClass.PALADIN);
        Use(g, "DMF_236");
        End(g);
        var spell = Add(g.Player2, Fireball);
        Fixture.VerifyCloneAndSnapshot(g, "Oh My Yogg!", branch =>
        {
            var original = (Spell)branch.IdEntityDic[spell.Id];
            Fixture.Play(branch, original, branch.Player1.Hero);
            Check(original.Card.Id != Fireball && original.Card.Cost == 4 && original.Controller == branch.Player2
                && original.Card.Type == CardType.SPELL && !original.IsCountered && branch.Player1.SecretZone.Count == 0
                && branch.Player2.Choice == null && branch.Player2.UsedMana == 4 && branch.Player2.NumSpellsPlayedThisGame == 1,
                "same-Cost replacement, single payment, opposing caster, single cast");
            Check(branch.HistoryFacts.EvidenceValid, "valid cast evidence");
        });
    }

    private static void Shattered()
    {
        var counter = Fixture.NewGame(CardClass.MAGE);
        Use(counter, "EX1_287");
        End(counter);
        var tracked = Add(counter.Player2, "DMF_254t4");
        var blocked = Use(counter, "DMF_254t3");
        Check(((Spell)blocked).IsCountered && tracked[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0
            && counter.Player1.Hero.Damage == 0, "countered Eye gives no progress");
        Summon(counter.Player2, "EX1_012");
        Use(counter, "DMF_254t3");
        Check(tracked[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1 && counter.Player1.Hero.Damage == 8,
            "caster with no initial pieces gains progress and Spell Damage adds one missile");

        var g = new Game(new GameConfig
        {
            RandomSeed = 31, StartPlayer = 1, History = true, Shuffle = false, SkipMulligan = false,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.ROGUE,
            Player1Deck = Enumerable.Repeat(Yeti, 29).Prepend("DMF_254").Select(Cards.FromId).ToList(),
            Player2Deck = Fixture.Deck(Croc)
        });
        g.StartGame();
        var p = g.Player1;
        Check(p.HandZone.All(x => x.Card.Id == Yeti) && p.DeckZone.TopCard.Card.Id == "DMF_254", "excluded from initial deal");
        foreach (var owner in new[] { p, g.Player2 })
            Check(g.Process(ChooseTask.Mulligan(owner, new List<int>())), "replace opening hand");
        Check(p.HandZone.All(x => x.Card.Id == Yeti), "also excluded from replacement draws");
        g.MainBegin();
        string[] pieces = { "DMF_254t3", "DMF_254t4", "DMF_254t5", "DMF_254t7" };
        var cards = p.DeckZone.Concat(p.HandZone).ToArray();
        Check(cards.Length == 33 && cards.All(x => x.Card.Id != "DMF_254") &&
            pieces.All(id => cards.Count(x => x.Card.Id == id) == 1), "one original becomes four pieces");
        p.BaseMana = 10;
        foreach (string id in pieces)
        {
            var piece = cards.Single(x => x.Card.Id == id);
            if (piece.Zone == p.DeckZone) Generic.Draw(p, piece);
        }
        void Cast(string id)
        {
            p.UsedMana = 0;
            Fixture.Play(g, p.HandZone.Single(x => x.Card.Id == id));
        }
        Cast(pieces[0]);
        Check(g.Player2.Hero.Damage == 7, "Eye deals seven split hits");
        Use(g, pieces[0]);
        Check(p.HandZone.Where(x => pieces.Contains(x.Card.Id)).All(x => x[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1),
            "duplicate casts leave the visible tracker at one");
        Cast(pieces[2]);
        var body = p.BoardZone.Interactable.Single();
        Check(body.Card.Id == "DMF_254t5t" && body.HasTaunt && body.Health == 6 && body.AttackDamage == 6,
            "Body summons a 6/6 with Taunt");
        var foe = Summon(g.Player2, Yeti);
        Cast(pieces[1]);
        Check(body.Health == 3 && foe.Health == 2 && !p.DeckZone.Any(x => x.Card.Id == "DMF_254"),
            "Heart damages both boards and duplicate Eye does not finish");
        Check(p.HandZone.Single(x => x.Card.Id == pieces[3])[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3,
            "held piece shows three distinct casts");
        Fixture.VerifyCloneAndSnapshot(g, "three different pieces", branch =>
        {
            var c = branch.Player1;
            c.UsedMana = 0;
            Fixture.Play(branch, c.HandZone.Single(x => x.Card.Id == pieces[3]), (Minion)branch.IdEntityDic[foe.Id]);
            Check(branch.IdEntityDic[foe.Id].Zone == branch.Player2.GraveyardZone, "Maw destroys selected minion");
            var assembled = c.DeckZone.Single(x => x.Card.Id == "DMF_254");
            Use(branch, pieces[3], (Minion)branch.IdEntityDic[body.Id]);
            Check(c.DeckZone.Count(x => x.Card.Id == "DMF_254") == 1, "completion resets all piece flags");
            Generic.Draw(c, assembled);
            c.UsedMana = 0;
            branch.Player2.Hero.Armor = 35;
            Fixture.Play(branch, assembled);
            Check(branch.Player2.Hero.Armor == 5, "assembled battlecry deals 30 split hits");
        });
    }
}
