using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ConstructedPrintingsProof;
using static Core2026Proof;

internal static class ConstructedStandardProof
{
    [GroupProof("verify-standard")]
    internal static void Run()
    {
        foreach (bool current in new[] { true, false })
        {
            Prototype(current);
            Manifest(current);
            Larvae(current);
            Deacon(current);
            Cthun(current);
            Ritual(current);
            Trials(current);
            Quests(current);
            MaskAndEgg(current);
            VioletHold(current);
            Cataclysm(current);
        }
        Events();
        DynamicValues();
        Console.WriteLine("PASS Standard 258741 and archived effects, tokens, hero, events, clone and snapshot");
    }

    private static Game[] Branches(Game g) => new[] {
        g.CloneExact(history: true), Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools), g
    };

    private static void Prototype(bool current)
    {
        var g = Start(current: current);
        var held = (Minion)Add(g.Player1, "CS2_120");
        Add(g.Player1, "GAME_005");
        Kill(g, (Minion)Play(g, g.Player1, "BE_207"));
        foreach (var branch in Branches(g))
        {
            var p = branch.Player1;
            var target = (Minion)branch.IdEntityDic[held.Id];
            var reborn = p.BoardZone.Single();
            Core2026Proof.Check(reborn.Card.AssetId == 131236 && reborn.Health == 1 && target.AttackDamage == held.Card.ATK + 1
                && target.Health == held.Card.Health + (current ? 0 : 1), "BE_207 first buff before reborn");
            Kill(branch, reborn);
            Core2026Proof.Check(target.AttackDamage == held.Card.ATK + 2 && target.Health == held.Card.Health + (current ? 0 : 2)
                && target.AppliedEnchantments.Count(x => x.Card.AssetId == 132440) == 2 && p.BoardZone.IsEmpty,
                "BE_207 second buff on the same hand minion");
        }
    }

    private static void Manifest(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        Play(g, g.Player1, "BE_222");
        Play(g, g.Player1, "GAME_005");
        foreach (var branch in Branches(g))
        {
            var p = branch.Player1;
            int n = current ? 2 : 1;
            Core2026Proof.Check(p.BoardZone.Count == n && p.AppliedEnchantments.Single().Card.AssetId == 130560,
                "BE_222 retains its repeat through a non-Shadow spell");
            Play(branch, p, "BE_071");
            Play(branch, p, "BE_071");
            Core2026Proof.Check(p.BoardZone.Count == 2 * n && p.BoardZone.All(m => m.Card.AssetId == 130406 && m.HasLifeSteal
                && m.AttackDamage == (current ? 3 : 5) && m.Health == (current ? 4 : 5) && m.Card.Cost == (current ? 3 : 5)),
                "BE_222 exactly one repeat of the whole summon");
            p.Hero.Damage = 10;
            Attack(branch, p.BoardZone.First(), p.Opponent.Hero);
            Core2026Proof.Check(p.Hero.Damage == (current ? 7 : 5), "BE_222t lifesteal");
        }
    }

    private static void Larvae(bool current)
    {
        var g = Start(CardClass.ROGUE, current: current);
        var p = g.Player1;
        var swarmer = (Minion)Play(g, p, "BE_722");
        Core2026Proof.Check(swarmer.Card.AssetId == 130118 && swarmer.Card.Cost == (current ? 4 : 3)
            && swarmer.AttackDamage == (current ? 5 : 4) && swarmer.Health == (current ? 4 : 2), "BE_722 stats");
        Kill(g, swarmer);
        foreach (var branch in Branches(g))
        {
            var owner = branch.Player1;
            Core2026Proof.Check(owner.HandZone.Count == 2 && owner.HandZone.All(x => x.Card.Id.StartsWith("BE_720t")
                && x.Card.Class != owner.HeroClass && x.Card.Combo && x.Card.Cost == 1 && x.Cost == (current ? 0 : 1)),
                "BE_722 only discounts generated foreign larvae");
            var combo = owner.HandZone.First();
            var goliath = Add(owner, "BE_721");
            PlayEntity(branch, owner, combo, combo.Card.Class is CardClass.MAGE or CardClass.PRIEST ? owner.Hero : null);
            Core2026Proof.Check(goliath.Cost == 6, "BE_721 still discounts by two per Combo");
            int before = owner.DeckZone.Count;
            PlayEntity(branch, owner, goliath);
            Core2026Proof.Check(before - owner.DeckZone.Count == (current ? 2 : 1), "BE_721 draw count");
            Play(branch, owner, "BE_720");
            Core2026Proof.Check(owner.HandZone.Last().Cost == 1, "BE_720 ordinary larva remains one mana");
        }
    }

    private static void Deacon(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        var p = g.Player1;
        Play(g, p, "BE_071");
        var source = Add(p, "BE_012");
        Play(g, p, "GAME_005");
        Core2026Proof.Check(!PoweredUp.IsMet(source), "BE_012 ignores earlier casts and held non-Shadow spells");
        Play(g, p, "BE_071");
        Core2026Proof.Check(PoweredUp.IsMet(source) == current && source[GameTag.TAG_SCRIPT_DATA_NUM_1] == (current ? 0 : 1),
            "BE_012 display and condition agree after one held Shadow spell");
        PlayEntity(g, p, source);
        Core2026Proof.Check((p.Choice != null) == current, "BE_012 battlecry gate");
        if (!current) return;
        foreach (var branch in Branches(g))
        {
            B16OldGodProof.Pick(branch, "BE_013t4");
            Core2026Proof.Check(branch.Player1.BoardZone.Count(m => m.Card.AssetId == 132349 && m.HasTaunt
                && m.AttackDamage == 2 && m.Health == 2) == 2, "BE_012 pending ability summons two 2/2s");
        }
    }

    private static void Cthun(bool current)
    {
        var g = Start(CardClass.WARRIOR, current: current);
        var p = g.Player1;
        var god = Summon(p, "BE_013");
        p.Hero.Armor = 9;
        foreach (string ability in new[] { "BE_013t1", "BE_013t2", "BE_013t3" })
        {
            Play(g, p, "BE_EVENT_107");
            B16OldGodProof.Pick(g, ability);
        }
        Core2026Proof.Check(p.Hero.Armor == 0 && p.Opponent.Hero.Damage == (current ? 6 : 7)
            && CthunRules.Progress(p) == 7, "BE_EVENT_107 spends armor and triggers base abilities");
        B16OldGodProof.Use(g, god, "BE_013t4");
        var first = p.BoardZone.First(x => x.Card.Id == "BE_013t5");
        Core2026Proof.Check(first.Health == (current ? 2 : 3) && CthunRules.Progress(p) == 15, "fourth ability still unscaled");
        foreach (var other in p.BoardZone.Where(x => x.Card.Id == "BE_EVENT_107").ToArray()) Kill(g, other);
        B16OldGodProof.Use(g, god, "BE_013t2");
        Core2026Proof.Check(first.AttackDamage == (current ? 10 : 8) && first.Health == (current ? 10 : 12), "scaled Domain");
        var fresh = Summon(p, "BE_013");
        B16OldGodProof.Use(g, fresh, "BE_013t4");
        Core2026Proof.Check(p.BoardZone.Count(x => x.Card.Id == "BE_013t5" && x.AttackDamage == (current ? 8 : 6)
            && x.Health == (current ? 8 : 9)) == 2, "scaled summons on another body");
        var target = Summon(p.Opponent, "CS2_182");
        target.BaseHealth = 40;
        p.Hero.Damage = 21;
        B16OldGodProof.Use(g, fresh, "BE_013t6");
        foreach (var branch in Branches(g))
        {
            CoreCostProof.Answer(branch, target.Id);
            var owner = branch.Player1;
            Core2026Proof.Check(((Minion)branch.IdEntityDic[target.Id]).Damage == (current ? 20 : 15)
                && owner.Hero.Damage == (current ? 1 : 6), "scaled Glare retains target and lifesteal");
            StandardSetsProof.ParkBoard(owner.Opponent);
            owner.Opponent.Hero.Armor = 30;
            B16OldGodProof.Use(branch, Summon(owner, "BE_013"), "BE_013t1");
            Core2026Proof.Check(owner.Opponent.Hero.Armor == (current ? 6 : 9), "scaled Wrath");
        }
    }

    private static void Trials(bool current)
    {
        var g = Start(CardClass.WARLOCK, current: current);
        var p = g.Player1;
        var body = Summon(p, "CS2_120");
        Add(p, "CS2_120");
        for (int i = 0; i < 3; i++) Add(p.Opponent, "CS2_182");
        PlayEntity(g, p, B16ObjectivesTrialProof.Trial(p, "CAP_405tb1", "CAP_405t3", "CAP_405t5"));
        int bonus = current ? 2 : 3;
        Core2026Proof.Check(p.Opponent.HandZone.Count == (current ? 2 : 1) && p.HandZone.Count == (current ? 2 : 3)
            && p.HandZone.OfType<Minion>().Append(body).All(m => m.AttackDamage == m.Card.ATK + bonus
                && m.Health == m.Card.Health + bonus), "CAP_405 transfer followed by hand and board buff");
        PlayEntity(g, p, B16ObjectivesTrialProof.Trial(p, "CAP_405tb2", "CAP_405t6", "CAP_405t8"));
        foreach (var branch in Branches(g))
        {
            End(branch); End(branch);
            Core2026Proof.Check(branch.CurrentPlayer.BoardZone.Count(m => m.Id != body.Id && m.Card.Cost == (current ? 2 : 3)) == 3,
                "CAP_405 delayed trial resolves printed cost pool");
        }
    }

    private static void Quests(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        var p = g.Player1;
        Play(g, p, "TLC_817");
        int total = current ? 6 : 4;
        Core2026Proof.Check(p.SecretZone.ModernQuests.Count() == 2 && p.SecretZone.ModernQuests.All(q => q.QuestTotalProgress == total),
            "TLC_817 both quest totals");
        var target = Summon(p, "CS2_182");
        for (int i = 0; i < total - 1; i++)
        {
            Play(g, p, "CORE_AT_055", target);
            Play(g, p, "BE_071");
        }
        Core2026Proof.Check(p.SecretZone.ModernQuests.All(q => q.QuestProgress == total - 1) && p.HandZone.IsEmpty,
            "TLC_817 no early reward");
        Play(g, p, "CORE_AT_055", target);
        Core2026Proof.Check(p.HandZone.Single().Card.AssetId == 118551, "TLC_817 Holy reward");
        foreach (var branch in Branches(g))
        {
            Play(branch, branch.Player1, "BE_071");
            Core2026Proof.Check(branch.CurrentPlayer.HandZone.Single().Card.AssetId == 119879, "TLC_817 merges both rewards");
        }
    }

    private static void MaskAndEgg(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        var egg = Summon(p, "DINO_410");
        var normal = Summon(p, "CS2_182");
        var mask = Add(p, "DINO_402");
        Core2026Proof.Check(p.Options().Any(t => t.Source == mask && t.Target == egg) == !current, "DINO_402 Legendary restriction");
        PlayEntity(g, p, mask, normal);
        Core2026Proof.Check(p.BoardZone.Count(m => m.Card.Id == "CS2_182" && m.Health == 1 && m.AttackDamage == 1) == 6,
            "DINO_402 still fills board with 1/1 copies");
        for (int i = 0; i < 5; i++) Kill(g, p.BoardZone.Single(m => m.Card.Id.StartsWith("DINO_410")));
        var beast = p.BoardZone.Single(m => m.Card.AssetId == 118495);
        Core2026Proof.Check(beast.HasTaunt == !current && beast.Card.Taunt == !current && beast.Health == 20 && beast.AttackDamage == 20,
            "DINO_410 fifth hatch");
    }

    private static void VioletHold(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        Play(g, p, "GAME_005");
        var mage = (Minion)Play(g, p, "JAIL_321");
        Core2026Proof.Check(mage.Health == (current ? 3 : 4) && p.SecretZone.Count == 2, "JAIL_321 casts two secrets");
        Summon(p, "CS2_182");
        var sawbones = Add(p, "JAIL_444");
        int cost = current ? 6 : 5;
        p.UsedMana = 0;
        var play = p.Options().First(t => t.Source == sawbones && t.PlayerTaskType == PlayerTaskType.PLAY_CARD);
        Core2026Proof.Check(g.Process(play) && p.BoardZone.Single() == sawbones && ((Minion)sawbones).AttackDamage == cost
            && p.UsedMana == cost - 2 && p.HandZone.Count == 2, "JAIL_444 destroy, draw and refresh per victim");
    }

    private static void Cataclysm(bool current)
    {
        var g = Start(CardClass.WARRIOR, current: current);
        var p = g.Player1;
        var a = Summon(p, "CS2_182");
        var b = Summon(p.Opponent, "CS2_182");
        Play(g, p, "CATA_581");
        Core2026Proof.Check(p.UsedMana == (current ? 5 : 6) && a.Damage == 3 && b.Damage == 3, "CATA_581 cost and board count");
        var hero = Play(g, p, "CATA_190h");
        foreach (var branch in Branches(g))
        {
            var owner = branch.Player1;
            B16OldGodProof.Pick(branch, "CATA_190t10");
            Core2026Proof.Check(owner.Hero.Id == hero.Id && owner.Hero.Armor == 12 && owner.HeroClass == CardClass.WARRIOR
                && owner.Choice == null && owner.BoardZone.Any(m => m.Card.Id == "CATA_190t14"
                    && m.AttackDamage == 12 && m.Health == 12), "CATA_190h hero and one Cataclysm");
        }
    }

    private static void Ritual(bool current)
    {
        var g = Start(CardClass.ROGUE, current: current);
        Play(g, g.Player1, "BE_726");
        End(g); End(g);
        Summon(g.Player1, "EX1_012");
        End(g); End(g);
        foreach (var branch in Branches(g))
        {
            B16OldGodProof.Pick(branch, "BE_013t1");
            Core2026Proof.Check(branch.Player2.Hero.Damage == (current ? 7 : 8)
                && branch.Step == Step.MAIN_ACTION, "BE_726 spell damage applies once to base Wrath");
        }
    }

    private static void DynamicValues()
    {
        var g = Start();
        var p = g.Player1;
        var shot = Add(p, "JAIL_470");
        Play(g, p, "CS2_120");
        PlayEntity(g, p, shot);
        Core2026Proof.Check(p.Opponent.Hero.Damage == 2, "JAIL_470 one base shot and one two-mana play");
        Play(g, p, "CATA_585", DamagedTarget(p.Opponent));
        var torch = p.HandZone.Single();
        Core2026Proof.Check(torch.Card.AssetId == 123164 && torch[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4,
            "CATA_585 returns with excess from eight damage");
        PlayEntity(g, p, torch, DamagedTarget(p.Opponent));
        Core2026Proof.Check(p.HandZone.IsEmpty, "CATA_585 copy deals only its remaining four");
        Summon(p.Opponent, "CS2_120").Damage = 1;
        Play(g, p, "MEND_500");
        Core2026Proof.Check(p.Opponent.Hero.Damage == 4, "MEND_500 sends two excess damage to hero");

        g = Start(CardClass.DRUID);
        p = g.Player1;
        Kill(g, Summon(p, "END_009t"));
        Play(g, p, "END_009");
        Core2026Proof.Check(p.BoardZone.Count == 2 && p.BoardZone.All(m => m.AttackDamage == 3 && m.Health == 3),
            "END_009 counts friendly Treant deaths");
        var wish = Add(p, "EDR_460");
        var tree = p.BoardZone.First();
        Play(g, p, "FIR_914", tree);
        Core2026Proof.Check(tree.AttackDamage == 4 && tree.Health == 4, "FIR_914 first buff is +1/+1");
        Play(g, p, "GAME_005");
        Core2026Proof.Check(!wish.HasLifeSteal, "EDR_460 not upgraded by two spells");
        Play(g, p, "GAME_005");
        p.Hero.Damage = 10;
        PlayEntity(g, p, wish, Summon(p.Opponent, "CS2_200"));
        Core2026Proof.Check(p.Hero.Damage == 4, "EDR_460 third spell unlocks six lifesteal damage");

        g = Start(CardClass.WARLOCK);
        p = g.Player1;
        Add(p, "BE_722");
        Play(g, p, "TIME_030");
        var halves = p.HandZone.OfType<Minion>().ToArray();
        Core2026Proof.Check(p.UsedMana == 7 && halves.Length == 2 && halves.Sum(x => x.Cost) == 4
            && halves.Sum(x => x.AttackDamage) == 5 && halves.Sum(x => x.Health) == 4,
            "TIME_030 splits the current BE_722 body and cost");
        Play(g, p, "CORE_EX1_323");
        Core2026Proof.Check(p.Hero.Card.AssetId == 69637 && p.Hero.Weapon.AttackDamage == 3
            && p.Hero.Weapon.Durability == 8, "CORE_EX1_323 retains its hero and weapon identity");

        static Minion DamagedTarget(Controller owner)
        {
            var minion = Summon(owner, "CS2_182");
            minion.Damage = 1;
            return minion;
        }
    }

    private static void Events()
    {
        var g = Start(CardClass.ROGUE);
        var p = g.Player1;
        Play(g, p, "BE_EVENT_103");
        var pair = p.HandZone.ToArray();
        PlayEntity(g, p, pair[0]);
        Core2026Proof.Check(p.DiscardedEntities.Contains(pair[1].Id) && p.HandZone.IsEmpty, "BE_EVENT_103 discards linked physical card");
        var oldGod = Add(p, "BE_013");
        Play(g, p, "BE_EVENT_108");
        Core2026Proof.Check(oldGod.Cost == 8 && p.HandZone.Count == 3 && Add(p, "BE_784").Cost == 7,
            "BE_EVENT_108 draw and discount including future current printings");

        g = Start(CardClass.WARRIOR);
        p = g.Player1;
        Play(g, p, "BE_085");
        var body = (Minion)Play(g, p, "BE_557");
        Core2026Proof.Check(body.AttackDamage == 6 && body.Health == 6 && p.Hero.Armor == 20, "BE_557 armor");
        End(g); End(g);
        foreach (var branch in Branches(g))
        {
            End(branch); End(branch);
            var owner = branch.Player1;
            Core2026Proof.Check(owner.BoardZone.Count(m => m.Card.AssetId == 129795 && m.Card.Cost == 3 && m.HasTaunt
                && m.AttackDamage == 2 && m.Health == 4) == 2, "BE_085 after two turns");
            Core2026Proof.Check(owner.Hero.Armor == 0 && owner.BoardZone.Any(m => m.Card.Id == "BE_561t"
                && m.AttackDamage == 20 && m.Health == 20 && m.HasTaunt), "BE_557 converts armor");
        }
    }
}
