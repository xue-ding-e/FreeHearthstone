using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
using static CompleteToyFixtures;

internal static partial class CompleteToyProof
{
    private static void Workshop()
    {
        var failures = new System.Collections.Generic.List<Exception>();
        foreach (var test in new Action[] { Spirit, Hemet, Wrench, ReturnPolicy, Junk, Whack, Secrets, Hagatha, Nemsy,
                     Box, Khadgar, Orb, Shudder, ShudderChoice, Gamer })
        {
            try { test(); Console.WriteLine("PASS " + test.Method.Name); }
            catch (Exception ex) { failures.Add(ex); Console.WriteLine("FAIL " + test.Method.Name + " " + ex.Message); }
        }
        if (failures.Count != 0) throw new AggregateException(failures);
        Console.WriteLine("PASS complete-toy TOY_028/355/373/378/501/504/524/604/879 and MIS_102/700/706/914/916");
    }

    private static void Verify(bool condition, string message) => Core2026Proof.Check(condition, message);

    private static string[] Offers(Game g) => g.GetPendingDecisions().Single().Options
        .Select(o => g.IdEntityDic[o.EntityId].Card.Id).ToArray();

    private static void Answer(Game g, string id)
    {
        var choice = g.GetPendingDecisions().Single();
        var option = choice.Options.Single(x => g.IdEntityDic[x.EntityId].Card.Id == id);
        Verify(g.TryAnswer(new DecisionAnswer(choice.Id, choice.ControllerId, new[] { option.OptionId }), out var error),
            id + " " + error);
    }

    private static void Spirit()
    {
        var g = Fresh();
        var c = g.CurrentPlayer;
        var m = (Minion)Play(g, c, "TOY_028");
        Verify(m.HasStealth && c.Hero.AttackDamage == 2, "friendly turn aura");
        End(g);
        Verify(m.HasStealth && c.Hero.AttackDamage == 0, "hidden through enemy turn");
        Replay(g, "Spirit", branch =>
        {
            End(branch);
            var spirit = (Minion)branch.IdEntityDic[m.Id];
            Verify(!spirit.HasStealth && branch.CurrentPlayer.Hero.AttackDamage == 2, "expiry and restored aura");
            Kill(branch, spirit);
            Verify(branch.CurrentPlayer.Hero.AttackDamage == 0, "aura removed");
        });
    }

    private static void Hemet()
    {
        var g = Fresh(CardClass.HUNTER);
        var c = g.CurrentPlayer;
        Play(g, c, "TOY_355");
        Kill(g, Summon(c.Opponent, "CS2_120"));
        Kill(g, Summon(c, "CS2_182"));
        Verify(c.HandZone.IsEmpty, "ignore enemy and non-Beast deaths");
        Replay(g, "Hemet", branch =>
        {
            var owner = branch.CurrentPlayer;
            Kill(branch, Summon(owner, "CS2_120"));
            var beast = owner.HandZone.Single();
            Verify(beast.Card.IsRace(Race.BEAST) && beast.Card.Rarity == Rarity.LEGENDARY
                && beast.Cost == Math.Max(0, beast.Card.Cost - 2), "discounted past Beast");
        });
    }

    private static void Wrench()
    {
        var g = Fresh(CardClass.WARRIOR);
        var c = g.CurrentPlayer;
        var dummy = Summon(c, "TOY_606");
        var enemy = Summon(c.Opponent, "CS2_182");
        Play(g, c, "TOY_604");
        var mini = c.HandZone.Single();
        Verify(mini.Card.AssetId == 105916 && mini.Cost == 1 && c.Hero.Weapon.Durability == 2, "mini in hand");
        PlayEntity(g, c, mini);
        Verify(enemy.IsDead && !dummy.IsDead && c.Hero.Weapon.Durability == 1 && c.HandZone.IsEmpty, "original wrench breaks");
        var other = Summon(c.Opponent, "CS2_182");
        Verify(g.Process(HeroAttackTask.Any(c, c.Opponent.Hero)) && other.IsDead && !dummy.IsDead, "mini breaks");
    }

    private static void ReturnPolicy()
    {
        var empty = Fresh();
        Play(empty, empty.CurrentPlayer, "MIS_102");
        Verify(empty.CurrentPlayer.HandZone.IsEmpty && !empty.Resolution.HasSuspendedEffect, "empty history");
        var weaponGame = Fresh(CardClass.WARRIOR);
        var warrior = weaponGame.CurrentPlayer;
        Summon(warrior, "TOY_606");
        Play(weaponGame, warrior, "TOY_604");
        var victim = Summon(warrior.Opponent, "CS2_182");
        Play(weaponGame, warrior, "MIS_102");
        Answer(weaponGame, "TOY_604");
        Verify(victim.IsDead && warrior.HandZone.Any(x => x.Card.Id == "TOY_604"), "weapon deathrattle from hand");

        var g = Fresh();
        var c = g.CurrentPlayer;
        Summon(c, "EX1_029");
        Play(g, c, "TOY_382");
        Play(g, c, "MIS_102");
        Verify(Offers(g).SequenceEqual(new[] { "TOY_382" }), "summoned only excluded");
        Replay(g, "Return Policy", branch =>
        {
            Answer(branch, "TOY_382");
            var owner = branch.CurrentPlayer;
            Verify(owner.HandZone.Count(x => x.Card.Id == "TOY_382t") == 2 && owner.HandZone.Any(x => x.Card.Id == "TOY_382"),
                "grant and trigger chosen Deathrattle");
        });
    }

    private static void Junk()
    {
        var g = Fresh(CardClass.ROGUE);
        var c = g.CurrentPlayer;
        string[] ids = { "GAME_005", "WW_001t", "EX1_014t", "CS2_082" };
        Verify(ids.All(id => Cards.FromId(id).Implemented), "all four junk definitions");
        var bunny = (Minion)Play(g, c, "MIS_706");
        Verify(c.HandZone.Count == 1, "one piece on play");
        Kill(g, bunny);
        Verify(c.HandZone.Count == 2 && c.HandZone.All(x => ids.Contains(x.Card.Id)), "one more on death");
    }

    private static void Whack()
    {
        var g = Fresh(CardClass.PALADIN);
        var c = g.CurrentPlayer;
        Play(g, c, "MIS_700");
        Verify(c.Choice != null, "past weapon pool");
        var offers = Offers(g);
        Verify(offers.Distinct().Count() == 3 && offers.All(id => Cards.FromId(id).Type == CardType.WEAPON
            && Cards.FromId(id).Class == CardClass.PALADIN), "three Paladin weapons");
        Replay(g, "Whack", branch =>
        {
            Answer(branch, offers[1]);
            var weapon = (Weapon)branch.CurrentPlayer.HandZone.Single();
            Verify(weapon.Card.Id == offers[1] && weapon.AttackDamage == weapon.Card.ATK + 1 &&
                weapon.Durability == weapon.Card[GameTag.DURABILITY] + 1, "chosen weapon +1/+1");
        });
    }

    private static void Secrets()
    {
        var g = Fresh(CardClass.HUNTER);
        var c = g.CurrentPlayer;
        Play(g, c, "EX1_287");
        Play(g, c, "EX1_289");
        End(g);
        Play(g, c.Opponent, "CS2_023");
        End(g);
        Verify(c.SecretZone.Count == 1, "one triggered, one active");
        Replay(g, "Product 9", branch =>
        {
            var owner = branch.CurrentPlayer;
            Play(branch, owner, "MIS_914");
            Verify(owner.SecretZone.Count == 2 && owner.SecretZone.Any(x => x.Card.Id == "EX1_287"), "recast revealed secret");
            Play(branch, owner, "MIS_914");
            Verify(owner.SecretZone.Count == 2, "active secrets not duplicated");
        });
    }

    private static void Hagatha()
    {
        var g = Fresh(CardClass.SHAMAN);
        var c = g.CurrentPlayer;
        foreach (string id in new[] { "CS2_024", "EX1_279", "CS2_032" })
            c.DeckZone.Add(Entity.FromCard(c, Cards.FromId(id)));
        Play(g, c, "TOY_504");
        Verify(c.HandZone.Count == 2 && c.HandZone.All(x => x.Card.Id == "TOY_504t" && x is Minion m
            && m.AttackDamage == m.Cost && m.Health == m.Cost), "spell cost sets three slime stats");
        var slime = c.HandZone.Single(x => x.Cost == 10);
        var copy = Generic.Copy(c, slime, slime, Zone.HAND);
        Replay(g, "taught slimes", branch =>
        {
            var owner = branch.CurrentPlayer;
            PlayEntity(branch, owner, branch.IdEntityDic[copy.Id], owner.Opponent.Hero);
            Verify(owner.Opponent.Hero.Health == 20, "copy retains targeted spell");
            var victim = Summon(owner.Opponent, "CS2_182");
            PlayEntity(branch, owner, owner.HandZone.Single(x => x.Cost == 7));
            Verify(victim.IsDead, "untargeted spell");
        });
    }

    private static void Nemsy()
    {
        var stale = Fresh(CardClass.WARLOCK);
        var warlock = stale.CurrentPlayer;
        warlock.DeckZone.Add(Entity.FromCard(warlock, Cards.FromId("EX1_310")));
        var first = (Minion)Play(stale, warlock, "TOY_524");
        PlayEntity(stale, warlock, warlock.HandZone.Single());
        var same = Add(warlock, "EX1_310");
        Kill(stale, first);
        Verify(warlock.HandZone.Single() == same, "a different copy cannot satisfy a stale link");

        var g = Fresh(CardClass.WARLOCK);
        var c = g.CurrentPlayer;
        var demon = Entity.FromCard(c, Cards.FromId("EX1_310"));
        c.DeckZone.Add(demon);
        var spare = Add(c, "EX1_310");
        var nemsy = (Minion)Play(g, c, "TOY_524");
        Verify(demon.Zone == c.HandZone, "specific demon drawn");
        Replay(g, "linked demon", branch =>
        {
            var owner = branch.CurrentPlayer;
            Kill(branch, (Minion)branch.IdEntityDic[nemsy.Id]);
            Verify(branch.IdEntityDic[demon.Id].Zone == owner.BoardZone && branch.IdEntityDic[spare.Id].Zone == owner.HandZone
                && owner.HandZone.Any(x => x.Card.Id == "TOY_524"), "only linked demon swaps");
        });
    }

    private static void Box()
    {
        var g = Fresh(CardClass.PRIEST);
        var c = g.CurrentPlayer;
        Summon(c, "EX1_029");
        Summon(c.Opponent, "CS2_120");
        var dormant = Summon(c.Opponent, "TOY_400t4");
        Play(g, c, "TOY_879");
        Verify(!c.BoardZone.Interactable.Any() && !c.Opponent.BoardZone.Interactable.Any() && dormant.IsDormant
            && c.Opponent.Hero.Health == 30, "remove both sides without death");
        var box = c.Opponent.DeckZone.Single(x => x.Card.Id == "TOY_879t");
        Verify(box.Cost == 2 && box[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "opponent receives box");
        var copy = Generic.Copy(c, c.Hero, box, Zone.HAND);
        Replay(g, "copied box", branch =>
        {
            var owner = branch.CurrentPlayer;
            PlayEntity(branch, owner, branch.IdEntityDic[copy.Id]);
            Verify(owner.HandZone.Any(x => x.Card.Id == "CS2_120") && owner.HandZone.Any(x => x.Card.Id == "EX1_029"),
                "box copy returns both cards to caster");
            End(branch);
            var original = branch.IdEntityDic[box.Id];
            if (original.Zone == branch.CurrentPlayer.DeckZone) Generic.Draw(branch.CurrentPlayer, original);
            PlayEntity(branch, branch.CurrentPlayer, original);
            Verify(branch.CurrentPlayer.HandZone.Any(x => x.Card.Id == "EX1_029"), "original independent");
        });
    }

    private static void Khadgar()
    {
        // Only Fireball is useful here: full friendly board, no deck, both Secrets
        // already active, no enemy minions and the opposing hero in six-damage range.
        var lethal = Fresh(CardClass.MAGE);
        var mage = lethal.CurrentPlayer;
        Play(lethal, mage, "EX1_287");
        Play(lethal, mage, "EX1_289");
        Play(lethal, mage, "TOY_373");
        while (!mage.BoardZone.IsFull) Summon(mage, "CS2_231");
        foreach (var card in mage.DeckZone.ToArray()) mage.SetasideZone.Add(mage.DeckZone.Remove(card));
        mage.Opponent.Hero.Damage = 24;
        End(lethal);
        Verify(mage.Opponent.Hero.Health <= 0 && mage.Hero.Health == 30, "only useful enemy-targeted cast");

        var g = Fresh(CardClass.MAGE);
        var c = g.CurrentPlayer;
        string[] pool = { "CS2_022", "CS2_023", "CS2_024", "CS2_027", "CS2_028", "CS2_029", "CS2_032",
            "EX1_277", "EX1_287", "EX1_289" };
        Verify(pool.All(id => Cards.FromId(id).Implemented), "all ten spells installed");
        Play(g, c, "TOY_373");
        Verify(c.Hero.Weapon.Card.AssetId == 103271 && c.Hero.Weapon.Durability == 6 && c.Hero.Weapon.AttackDamage == 0,
            "equip Wisdomball");
        Summon(c.Opponent, "CS2_231");
        Summon(c.Opponent, "CS2_182");
        Replay(g, "Wisdomball", branch =>
        {
            var owner = branch.CurrentPlayer;
            for (int i = 1; i <= 6; i++)
            {
                End(branch);
                Verify(branch.HistoryFacts.Query.Casts().Count(f => f.ControllerId == owner.Id
                    && f.Outcome == HistoryCastOutcome.Completed && pool.Contains(Cards.FromAssetId(f.DbfId).Id)) == i,
                    "one helpful spell per friendly end " + i);
                Verify(i == 6 ? owner.Hero.Weapon == null : owner.Hero.Weapon.Durability == 6 - i, "weapon charge " + i);
                End(branch);
            }
        });
    }

    private static void Orb()
    {
        var g = Fresh(CardClass.MAGE);
        var c = g.CurrentPlayer;
        Play(g, c, "CS2_029", c.Opponent.Hero);
        Play(g, c, "CS2_024", c.Opponent.Hero);
        Play(g, c, "CS2_024", c.Opponent.Hero);
        Replay(g, "Orb", branch =>
        {
            var owner = branch.CurrentPlayer;
            Play(branch, owner, "TOY_378");
            Verify(owner.Opponent.Hero.Health == 9 && owner.Hero.Health == 30, "one spell per cost targets enemy");
            var order = branch.HistoryFacts.Query.Casts().Where(x => x.CasterKind == HistoryCastKind.Effect
                && x.Outcome == HistoryCastOutcome.Completed).Select(x => x.DbfId);
            Verify(order.SequenceEqual(new[] { 662, 315 }), "ascending cost order");
        });
    }

    private static void Shudder()
    {
        var auto = Fresh(CardClass.SHAMAN);
        var shaman = auto.CurrentPlayer;
        Play(auto, shaman, "TOY_501");
        AutoPlayRules.Play(Entity.FromCard(shaman, Cards.FromId("EX1_015"), zone: shaman.SetasideZone), shaman.Hero, battlecry: true);
        Verify(shaman.HandZone.Count == 4, "automatic battlecry draws three and retains the Mini");

        var g = Fresh(CardClass.SHAMAN);
        var c = g.CurrentPlayer;
        Play(g, c, "TOY_501");
        var mini = c.HandZone.Single();
        Verify(mini.Card.AssetId == 108516 && mini.Cost == 1, "mini Shudderblock");
        Play(g, c, "CS2_231");
        End(g); End(g);
        Replay(g, "Shudderblock armed", branch =>
        {
            var owner = branch.CurrentPlayer;
            Play(branch, owner, "CS2_189", owner.Opponent.Hero);
            Verify(owner.Opponent.Hero.Health == 30, "no direct enemy hero damage");
            Play(branch, owner, "CS2_189", owner.Opponent.Hero);
            Verify(owner.Opponent.Hero.Health == 29, "charge spent");
            PlayEntity(branch, owner, branch.IdEntityDic[mini.Id]);
            var victim = Summon(owner.Opponent, "CS2_182");
            Play(branch, owner, "CS2_189", victim);
            Verify(victim.Damage == 3, "mini triples against minion");
        });
    }

    private static void ShudderChoice()
    {
        var edge = Fresh(CardClass.SHAMAN);
        Play(edge, edge.CurrentPlayer, "TOY_501");
        Play(edge, edge.CurrentPlayer, "TOY_913");
        Verify(edge.CurrentPlayer.HandZone.Count == 5, "three Battlecries, one Outcast and the Mini");

        var cast = Fresh(CardClass.SHAMAN);
        var owner = cast.CurrentPlayer;
        owner.DeckZone.Add(Entity.FromCard(owner, Cards.FromId("EX1_624")));
        Play(cast, owner, "TOY_504");
        Play(cast, owner, "TOY_501");
        PlayEntity(cast, owner, owner.HandZone.Single(x => x.Card.Id == "TOY_504t"), owner.Opponent.Hero);
        Verify(owner.Opponent.Hero.Health == 15, "three indirect spell hits bypass direct damage restriction");

        var g = Fresh(CardClass.SHAMAN);
        var c = g.CurrentPlayer;
        Play(g, c, "TOY_501");
        Play(g, c, "TOY_006");
        Replay(g, "three real discovers", branch =>
        {
            for (int i = 0; i < 3; i++) Answer(branch, Offers(branch)[1]);
            Verify(branch.CurrentPlayer.HandZone.Count == 4 && !branch.Resolution.HasSuspendedEffect, "all three picks");
        });
    }

    private static void Gamer()
    {
        foreach (string reply in new[] { "MIS_916a", "MIS_916b", "MIS_916c" })
        {
            var g = Fresh();
            var c = g.CurrentPlayer;
            Play(g, c, "MIS_916");
            Verify(Offers(g).Length == 3, "first gesture");
            Answer(g, "MIS_916a");
            End(g);
            Verify(g.CurrentPlayer == c.Opponent && c.Opponent.Choice != null && c.Opponent.HandZone.IsEmpty,
                "opponent chooses before natural draw");
            Replay(g, "reply " + reply, branch =>
            {
                var other = branch.CurrentPlayer;
                Answer(branch, reply);
                Verify(other.HandZone.Count == (reply == "MIS_916b" ? 3 : 1)
                    && other.Opponent.HandZone.Count == (reply == "MIS_916c" ? 2 : 0), "winner draws two, tie draws none");
                End(branch); End(branch);
                Verify(!branch.Resolution.HasSuspendedEffect, "one-shot challenge");
            });
        }
        var doubled = Fresh(CardClass.SHAMAN);
        var player = doubled.CurrentPlayer;
        Play(doubled, player, "TOY_501");
        Play(doubled, player, "MIS_916");
        for (int i = 0; i < 3; i++) Answer(doubled, "MIS_916c");
        End(doubled);
        Replay(doubled, "three queued replies", branch =>
        {
            for (int i = 0; i < 3; i++) Answer(branch, "MIS_916a");
            Verify(branch.CurrentPlayer.HandZone.Count == 7, "each challenge gets a separate response");
        });

        var copied = Fresh();
        var pro = Play(copied, copied.CurrentPlayer, "MIS_916");
        Answer(copied, "MIS_916a");
        Generic.Copy(copied.CurrentPlayer, pro, pro, Zone.PLAY, preserveBoardMinionState: true);
        End(copied);
        Answer(copied, "MIS_916b");
        Answer(copied, "MIS_916b");
        Verify(copied.CurrentPlayer.HandZone.Count == 5, "copied challenger retains independent choice");

        var cancelled = Fresh();
        var gamer = (Minion)Play(cancelled, cancelled.CurrentPlayer, "MIS_916");
        Answer(cancelled, "MIS_916b");
        Kill(cancelled, gamer);
        End(cancelled);
        Verify(cancelled.CurrentPlayer.Choice == null, "dead challenger cannot ask");
    }
}
