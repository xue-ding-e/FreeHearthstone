using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ConstructedPrintingsProof;
using static Core2026Proof;

internal static class ConstructedLegacyProof
{
    [GroupProof("verify-ancient")]
    internal static void Run()
    {
        foreach (bool current in new[] { true, false })
        {
            Commander(current);
            Charge(current);
            Paladin(current);
            Pact(current);
            Shadowform(current);
            Satyr(current);
            Overload(current);
            Jaraxxus(current);
            Dreams(current);
            Tokens(current);
            Dragons(current);
        }
        Reprints();
        Console.WriteLine("PASS original printings, 258741 and archived effects, copies and snapshots");
    }

    private static Game[] Forks(Game g) => new[] { g, g.CloneExact(history: true),
        Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools) };

    private static PlayerTask Face(Minion m) => m.Controller.Options().FirstOrDefault(t =>
        t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source == m && t.Target == m.Controller.Opponent.Hero);

    private static void Commander(bool current)
    {
        var game = Start(CardClass.WARRIOR, current: current);
        var commander = (Minion)Play(game, game.Player1, "EX1_084");
        Core2026Proof.Check(!commander.HasCharge, "commander does not trigger on itself");
        foreach (var g in Forks(game))
        {
            var p = g.Player1;
            var small = (Minion)Play(g, p, "CS2_172");
            var big = (Minion)Play(g, p, "CS2_182");
            var enemy = Summon(p.Opponent, "CS2_120");
            Core2026Proof.Check(small.HasCharge == current && (Face(small) != null) == current &&
                small.AttackDamage == 3 && !big.HasCharge && !enemy.HasCharge, "summon threshold and ownership");
            Play(g, p, "EX1_025");
            var dragon = p.BoardZone.Interactable.Single(m => m.Card.AssetId == 59);
            Core2026Proof.Check(dragon.HasCharge == current && (Face(dragon) != null) == current, "battlecry summon");
            var rider = (Minion)Play(g, p, "CS2_124");
            Core2026Proof.Check(rider.AttackDamage == (current ? 3 : 4), "only historical commander is an attack aura");
            var sleeper = (Minion)Play(g, p, "EDR_469");
            Core2026Proof.Check(sleeper.IsDormant && !sleeper.HasCharge, "dormant summons cannot receive charge");
            Kill(g, (Minion)g.IdEntityDic[commander.Id]);
            Core2026Proof.Check(small.HasCharge == current && rider.AttackDamage == 3, "charge persists after commander dies");
        }
    }

    private static void Charge(bool current)
    {
        var game = Start(CardClass.WARRIOR, current: current);
        var minion = (Minion)Play(game, game.Player1, "CS2_182");
        Play(game, game.Player1, "CS2_103", minion);
        foreach (var g in Forks(game))
        {
            var p = g.Player1;
            var m = (Minion)g.IdEntityDic[minion.Id];
            Core2026Proof.Check(m.HasCharge && m.AttackDamage == (current ? 6 : 4) && (Face(m) != null) == current,
                "charge enchantment and hero attack restriction");
            var copy = (Minion)Generic.Copy(p, p.Hero, m, Zone.PLAY);
            g.DeathProcessingAndAuraUpdate();
            Core2026Proof.Check(copy.HasCharge == current && copy.AttackDamage == m.AttackDamage && (Face(copy) != null) == current,
                "plain board copy retains granted charge only under current rules");
            var exact = (Minion)Generic.Copy(p, p.Hero, m, Zone.PLAY, preserveBoardMinionState: true);
            g.DeathProcessingAndAuraUpdate();
            Core2026Proof.Check(exact.HasCharge && exact.AttackDamage == m.AttackDamage && (Face(exact) != null) == current,
                "full-state copy preserves the versioned charge restriction");
            copy.Silence();
            g.DeathProcessingAndAuraUpdate();
            Core2026Proof.Check(!copy.HasCharge && Face(copy) == null && copy.AttackDamage == 4 && m.HasCharge,
                "silence removes only the copy's buff and restores exhaustion");
            if (current) Core2026Proof.Check(g.Process(Face(m)) && g.Player2.Hero.Damage == 6, "charge hits hero immediately");
        }
    }

    private static void Paladin(bool current)
    {
        var g = Start(CardClass.PALADIN, current: current);
        var p = g.Player1;
        p.Hero.Damage = 15;
        var light = Add(p, "CS2_089");
        Core2026Proof.Check(light.Card.MustHaveTargetToPlay != current && light.ValidPlayTargets.Any() != current, "healing arrow");
        PlayEntity(g, p, light, current ? null : p.Hero);
        Core2026Proof.Check(p.Hero.Damage == (current ? 7 : 9), "hero heal amount");
        Play(g, p, "CS2_097");
        var attack = p.Options().Single(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == g.Player2.Hero);
        Core2026Proof.Check(g.Process(attack) && p.Hero.Damage == (current ? 4 : 7) && g.Player2.Hero.Damage == 4, "weapon heal");
        p.UsedMana = 0;
        var wrath = Add(p, "EX1_365");
        Core2026Proof.Check(p.Options().Any(t => t.Source == wrath) != current, "wrath needs a minion in the current game");
        var friendly = Summon(p, "CS2_182");
        var enemy = Summon(g.Player2, "CS2_182");
        Core2026Proof.Check(wrath.ValidPlayTargets.Contains(friendly) && wrath.ValidPlayTargets.Contains(enemy) &&
            wrath.ValidPlayTargets.Contains(p.Hero) != current && wrath.ValidPlayTargets.Contains(g.Player2.Hero) != current,
            "wrath targets");
        PlayEntity(g, p, wrath, current ? enemy : g.Player2.Hero);
        Core2026Proof.Check(p.HandZone.Single().Cost == 4 && enemy.Damage == (current ? 4 : 0) &&
            g.Player2.Hero.Damage == (current ? 4 : 8), "wrath draws and deals the cost");
    }

    private static void Pact(bool current)
    {
        var g = Start(CardClass.WARLOCK, current: current);
        var p = g.Player1;
        p.Hero.Damage = 7;
        var ally = Summon(p, "EX1_598");
        var enemy = Summon(g.Player2, "EX1_598");
        var beast = Summon(p, "CS2_172");
        var pact = Add(p, "NEW1_003");
        Core2026Proof.Check(pact.ValidPlayTargets.Contains(ally) && pact.ValidPlayTargets.Contains(enemy) != current &&
            !pact.ValidPlayTargets.Contains(beast), "pact demon ownership");
        PlayEntity(g, p, pact, current ? ally : enemy);
        Core2026Proof.Check(p.Hero.Damage == 2 && (ally.Zone == p.GraveyardZone) == current &&
            (enemy.Zone == g.Player2.GraveyardZone) != current, "pact destroys and heals");
    }

    private static void Shadowform(bool current)
    {
        var game = Start(CardClass.PRIEST, current: current);
        Play(game, game.Player1, "EX1_625");
        var second = Add(game.Player1, "EX1_625");
        Core2026Proof.Check(game.Player1.Hero.HeroPower.Card.AssetId == 1622 && PoweredUp.IsMet(second) != current,
            "shadowform upgrade indicator");
        foreach (var g in Forks(game))
        {
            var p = g.Player1;
            PlayEntity(g, p, g.IdEntityDic[second.Id]);
            Core2026Proof.Check(p.Hero.HeroPower.Card.AssetId == (current ? 1622 : 1623) &&
                g.Process(HeroPowerTask.Any(p, g.Player2.Hero)) && g.Player2.Hero.Damage == (current ? 2 : 3),
                "second shadowform damage");
        }
    }

    private static void Satyr(bool current)
    {
        var game = Start(current: current);
        Play(game, game.Player1, "EX1_614");
        Core2026Proof.Check(game.Player1.BoardZone.CountExceptUntouchables == 1, "no self summon");
        foreach (var g in Forks(game))
        {
            var p = g.Player1;
            Play(g, p, "EX1_400");
            Core2026Proof.Check(p.BoardZone.CountExceptUntouchables == (current ? 2 : 1), "summon after whirlwind");
            Play(g, p, "CS2_182");
            var token = p.BoardZone.Interactable.First(m => m.Card.AssetId == 1751);
            Core2026Proof.Check(token.AttackDamage == 2 && token.Health == 1 && token.IsRace(Race.DEMON) == current &&
                token.IsRace(Race.ELEMENTAL) != current, "satyr printing");
        }
    }

    private static void Overload(bool current)
    {
        var g = Start(CardClass.SHAMAN, current: current);
        var p = g.Player1;
        var elemental = (Minion)Play(g, p, "EX1_258");
        elemental.Damage = 1;
        Play(g, p, "EX1_238", elemental);
        Core2026Proof.Check((elemental.Zone == p.GraveyardZone) == current, "overload buff comes after lethal damage");
        var next = (Minion)Play(g, p, "EX1_258");
        Play(g, p, "EX1_250");
        Core2026Proof.Check(next.AttackDamage == (current ? 4 : 3) && next.Health == 5 &&
            p.OverloadOwed == (current ? 3 : 4), "overload buff and debt");
    }

    private static void Jaraxxus(bool current)
    {
        var game = Start(CardClass.WARLOCK, current: current);
        var player = game.Player1;
        player.Hero.Damage = 8;
        player.Hero.Armor = 2;
        Play(game, player, "EX1_323");
        foreach (var g in Forks(game))
        {
            var p = g.Player1;
            var hero = p.Hero;
            Core2026Proof.Check(hero.Card.AssetId == (current ? 777 : 492) && hero.Health == (current ? 22 : 15) &&
                hero.Armor == (current ? 7 : 0) && hero.HeroPower.Card.AssetId == 1178 &&
                hero.Weapon.Card.AssetId == 1660 && hero.Weapon.AttackDamage == 3 && hero.Weapon.Durability == 8,
                "hero replacement, retained damage, armor and weapon");
            p.UsedMana = 0;
            Core2026Proof.Check(g.Process(HeroPowerTask.Any(p)), "infernal power");
            var infernal = p.BoardZone.Interactable.Single();
            Core2026Proof.Check(infernal.Card.AssetId == 1143 && infernal.IsRace(Race.DEMON) &&
                infernal.AttackDamage == 6 && infernal.Health == 6, "infernal token");
        }
    }

    private static void Dreams(bool current)
    {
        var game = Start(current: current);
        Play(game, game.Player1, "EX1_572");
        foreach (var g in Forks(game))
        {
            End(g);
            var hand = g.Player1.HandZone;
            Core2026Proof.Check(hand.Count == (current ? 2 : 1) && hand.All(c => c.Card.AssetId is 340 or 301 or 489 or 808 or 217),
                "end of turn dreams");
            var restored = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
            Core2026Proof.Check(restored.Player1.HandZone.Select(c => (c.Card.AssetId, c.Cost))
                .SequenceEqual(hand.Select(c => (c.Card.AssetId, c.Cost))), "generated dream snapshot");
        }
    }

    private static void Tokens(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        Play(g, p, "EX1_025");
        var dragon = p.BoardZone.Interactable.Single(m => m.Card.AssetId == 59);
        Core2026Proof.Check(dragon.IsRace(Race.DRAGON) == current && dragon.IsRace(Race.MECHANICAL), "dragonling races");
        var cairne = (Minion)Play(g, p, "EX1_110");
        Core2026Proof.Check(cairne.HasTaunt == current, "taunt on original printing");
        Kill(g, cairne);
        var baine = p.BoardZone.Interactable.Single(m => m.Card.AssetId == 318);
        Core2026Proof.Check(baine.AttackDamage == (current ? 5 : 4) && baine.Health == 5 && baine.Card.Cost == (current ? 5 : 4),
            "deathrattle token stats");
        string history = g.HistoryFacts.CanonicalText();
        foreach (var restored in Forks(g))
        {
            var play = restored.HistoryFacts.Query.Plays().Single(f => f.EntityId == cairne.Id);
            var definition = play.Definition.Materialize();
            Core2026Proof.Check(restored.HistoryFacts.CanonicalText() == history && definition.AssetId == 420 &&
                definition.Taunt == current && play.Definition.ReadDefinition() == restored.MatchCard(Cards.FromId("EX1_110")),
                "original Cairne history keeps the exact ruleset and deathrattle through clone and restore");
        }
        var beast = (Minion)Play(g, p, "EX1_577");
        Kill(g, beast);
        var pip = g.Player2.BoardZone.Interactable.Single();
        Core2026Proof.Check(pip.Card.AssetId == 1006 && pip.AttackDamage == 3 && pip.Health == 3, "opponent deathrattle token");
        Play(g, p, "EX1_130");
        End(g);
        Core2026Proof.Check(g.Process(Face(pip)) && p.Hero.Damage == 0 && pip.Damage == 2, "secret redirects attack");
        var defender = p.GraveyardZone.Single(m => m.Card.AssetId == 102);
        Core2026Proof.Check(defender.Card.IsRace(Race.DRAENEI) == current, "defender race");
    }

    private static void Dragons(bool current)
    {
        var game = Start(current: current);
        var first = Summon(game.Player1, "EX1_560");
        var second = Summon(game.Player2, "EX1_560");
        int limit = current ? 15 : 20;
        foreach (var g in Forks(game))
        {
            Core2026Proof.Check(g.Player1.TimeOut == limit && g.Player2.TimeOut == limit, "overlapping time limits");
            Kill(g, (Minion)g.IdEntityDic[first.Id]);
            Core2026Proof.Check(g.Player1.TimeOut == limit && g.Player2.TimeOut == limit, "remaining time limit");
            Kill(g, (Minion)g.IdEntityDic[second.Id]);
            Core2026Proof.Check(g.Player1.TimeOut == 75 && g.Player2.TimeOut == 75, "normal timer restored");
        }
        if (!current) return;
        game.Player1.TimeOut = game.Player2.TimeOut = 15;
        Summon(game.Player1, "EX1_560");
        Core2026Proof.Check(game.Player1.TimeOut == 15 && game.Player2.TimeOut == 15, "existing 15-second timer");
        var enemy = game.Player2.Hero;
        enemy.Armor = 3;
        Play(game, game.Player1, "EX1_561", enemy);
        Core2026Proof.Check(enemy.Health == 15 && enemy.BaseHealth == 30 && enemy.Armor == 3,
            "remaining health setter leaves maximum health and armor intact");
    }

    private static void Reprints()
    {
        var g = Start();
        var p = g.Player1;
        var enemy = Summon(g.Player2, "CS2_182");
        var ally = Summon(p, "CS2_182");
        Play(g, p, "CS2_009", ally);
        Core2026Proof.Check(ally.HasTaunt && ally.AttackDamage == 6 && ally.Health == 8, "current mark");
        ally.Damage = p.Hero.Damage = 3;
        Play(g, p, "CS1_112");
        Core2026Proof.Check(ally.Damage == 1 && p.Hero.Damage == 1 && enemy.Damage == 2 && g.Player2.Hero.Damage == 0,
            "nova hits enemy minions only and heals all friendlies");
        var smite = Add(p, "CS1_130");
        Core2026Proof.Check(!smite.ValidPlayTargets.Contains(g.Player2.Hero), "smite excludes heroes");
        PlayEntity(g, p, smite, enemy);
        Core2026Proof.Check(enemy.Zone == g.Player2.GraveyardZone, "smite deals three");
        Play(g, p, "EX1_134", g.Player2.Hero);
        Core2026Proof.Check(g.Player2.Hero.Damage == 3, "combo damage");
        var guardian = (Minion)Play(g, p, "CS2_088");
        Core2026Proof.Check(guardian.HasTaunt && guardian.Health == 7 && p.Hero.Damage == 0, "guardian taunt and heal");
        g.Player2.BaseMana = 3;
        var golem = (Minion)Play(g, p, "EX1_089");
        Core2026Proof.Check(golem.Health == 2 && Face(golem) != null && g.Player2.BaseMana == 4,
            "golem can attack immediately and gives a mana crystal");
        var location = Play(g, p, "REV_371");
        Play(g, p, "EX1_312");
        Core2026Proof.Check(location.Zone == p.GraveyardZone && !p.BoardZone.AnyInteractable(), "nether includes locations");
        var target = Summon(g.Player2, "CS2_182");
        Play(g, p, "EX1_259");
        Core2026Proof.Check(target.Damage == 3 && p.OverloadOwed == 1, "lightning storm damage and debt");
        Play(g, p, "EX1_302", Summon(g.Player2, "EX1_598"));
        Core2026Proof.Check(p.HandZone.Count == 1, "coil draws on lethal damage");
        p.Hero.Damage = 12;
        var giant = Add(p, "EX1_620");
        Core2026Proof.Check(giant.Cost == giant.Card.Cost - 12, "missing health discount");
        Play(g, p, "CS2_089");
        Core2026Proof.Check(giant.Cost == giant.Card.Cost - 4, "healing raises molten giant cost");
        var elusive = (Minion)Play(g, p, "NEW1_023");
        var mark = Add(p, "CS2_009");
        Core2026Proof.Check(!mark.IsValidPlayTarget(elusive) && !p.Options().Any(t => t.Source == mark && t.Target == elusive),
            "elusive rejects spells");
    }
}
