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

internal static class CompleteToyFixtures
{
    internal static Game Fresh(CardClass hero = CardClass.DEMONHUNTER) => BlackTempleProof.NewGame(hero);
    internal static void Replay(Game game, string label, Action<Game> advance = null) =>
        BlackTempleProof.VerifyCloneAndSnapshot(game, label, advance);
}

internal static partial class CompleteToyProof
{
    [GroupProof("complete-toy")]
    internal static void Run()
    {
        FirstEditions();
        Workshop();
        Console.WriteLine("PASS complete-toy TOY_913 and 11 first editions, second spell, enchantment and both powers");
    }

    private static void FirstEditions()
    {
        string[] rolls = { "TOY_401t2", "TOY_401t", "TOY_400t3", "TOY_400t4", "TOY_400t5", "TOY_400t6",
            "TOY_400t7", "TOY_400t8", "TOY_913t1", "TOY_913t2", "TOY_913t3" };
        int[] dbfs = { 102321, 102322, 102323, 102327, 102330, 102331, 102334, 102335, 103174, 103175, 103176 };
        for (int i = 0; i < rolls.Length; i++)
        {
            var card = Cards.FromId(rolls[i]);
            Core2026Proof.Check(card.Implemented && card.AssetId == dbfs[i] && !card.Collectible, rolls[i]);
        }
        var g = Fresh();
        var p = g.CurrentPlayer;
        var seller = (Minion)Play(g, p, "TOY_913");
        Core2026Proof.Check(p.HandZone.Count == 2, "battlecry and outcast each generate one");
        Replay(g, "Ci'Cigi", branch =>
        {
            var c = branch.CurrentPlayer;
            Kill(branch, (Minion)branch.IdEntityDic[seller.Id]);
            Core2026Proof.Check(c.HandZone.Count == 3 && c.HandZone.All(x => rolls.Contains(x.Card.Id)), "three independent prints");
            var middle = Add(c, "TOY_913");
            Add(c, "CS2_182");
            PlayEntity(branch, c, middle);
            Core2026Proof.Check(c.HandZone.Count == 5, "middle gets only battlecry");
        });

        g = Fresh();
        p = g.CurrentPlayer;
        Play(g, p, "TOY_401t");
        Core2026Proof.Check(p.HandZone.Count == 3 && p.HandZone.All(x => x.Cost == 1), "first edition Skull discount");
        Play(g, p, "TOY_400t3");
        var second = p.HandZone.Single(x => x.Card.AssetId == 102326);
        Core2026Proof.Check(second.Cost == 0 && p.Hero.AttackDamage == 1, "zero-cost first Slice");
        PlayEntity(g, p, second);
        Core2026Proof.Check(p.Hero.AttackDamage == 2, "second Slice stacks");
        End(g);
        Core2026Proof.Check(p.Hero.AttackDamage == 0, "both Slices expire");

        g = Fresh();
        p = g.CurrentPlayer;
        var demon = (Minion)Play(g, p, "TOY_400t4");
        Core2026Proof.Check(demon.IsDormant && demon.AttackDamage == 10, "Antaen starts dormant");
        End(g); End(g);
        Core2026Proof.Check(demon.IsDormant && p.Opponent.Hero.Health == 30, "one turn remains");
        Replay(g, "Antaen", branch =>
        {
            End(branch); End(branch);
            Core2026Proof.Check(!((Minion)branch.IdEntityDic[demon.Id]).IsDormant && branch.CurrentPlayer.Opponent.Hero.Health == 20,
                "second friendly start releases ten missiles");
        });
        Play(g, p, "TOY_400t5");
        End(g);
        Core2026Proof.Check(p.Opponent.Hero.Health == 14, "Priestess fires six");

        g = Fresh();
        p = g.CurrentPlayer;
        int original = p.Hero.HeroPower.Id;
        Play(g, p, "TOY_400t6");
        Core2026Proof.Check(p.Hero.HeroPower.Card.AssetId == 102332 && g.Process(HeroPowerTask.Any(p, p.Opponent.Hero))
            && p.Hero.HeroPower.Card.AssetId == 102333 && p.Opponent.Hero.Health == 25, "first blast");
        Replay(g, "one blast left", branch =>
        {
            End(branch); End(branch);
            var c = branch.CurrentPlayer;
            Core2026Proof.Check(branch.Process(HeroPowerTask.Any(c, c.Opponent.Hero)) && c.Opponent.Hero.Health == 20
                && c.Hero.HeroPower.Id == original, "last blast restores the original power entity");
        });

        g = Fresh();
        p = g.CurrentPlayer;
        p.Hero.Damage = 8;
        var victim = Summon(p.Opponent, "CS2_182");
        Add(p, "CS2_182");
        var beam = Add(p, "TOY_400t8");
        Core2026Proof.Check(beam.Cost == 0, "rightmost Beam");
        Add(p, "CS2_182");
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(beam.Cost == 3, "middle Beam " + beam.Cost);
        PlayEntity(g, p, beam, victim);
        Core2026Proof.Check(p.Hero.Damage == 5 && victim.Damage == 3, "Beam lifesteal");
        var fiend = (Minion)Play(g, p, "TOY_913t2");
        Play(g, p, "TOY_913t1");
        Core2026Proof.Check(p.Hero.Weapon.Durability == 3 && g.Process(HeroAttackTask.Any(p, p.Opponent.Hero))
            && fiend.AttackDamage == 3 && p.Hero.Damage == 3, "weapon lifesteal and Battlefiend");
        var adept = (Minion)Play(g, p, "TOY_913t3", p.Opponent.Hero);
        Core2026Proof.Check(adept.AttackDamage == 7 && p.Opponent.Hero.Health == 24, "Adept targets after attack");

        g = Fresh();
        p = g.CurrentPlayer;
        Play(g, p, "TOY_400t7");
        Core2026Proof.Check(p.Hero.Weapon.Durability == 4 && g.Process(HeroAttackTask.Any(p, Summon(p.Opponent, "CS2_231")))
            && !p.Hero.IsExhausted && g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Hero.IsExhausted,
            "Warglaives refresh after minion only");
        Summon(p, "TOY_401t2");
        Play(g, p, "CS2_231");
        Core2026Proof.Check(p.Opponent.Hero.Health == 26, "Altruis hits after an edge play");
    }
}
