using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ConstructedPrintingsProof;
using static Core2026Proof;

internal static class ConstructedMammothProof
{
    [GroupProof("verify-mammoth")]
    internal static void Run()
    {
        foreach (bool current in new[] { true, false })
        {
            Quests(current);
            Spells(current);
            Tokens(current);
            Heroes(current);
            DiscardAndHeal(current);
            Treasures(current);
            Evolution(current);
        }
        Adapt();
        Pack();
        ChooseOne();
        Reprints();
        Spellstones();
        Console.WriteLine("PASS Mammoth 258741 and archived effects, quests, choices, heroes, tokens, clones and saves");
    }

    private static IEnumerable<Game> Copies(Game game) =>
        new[] { game, game.CloneExact(history: true), Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools) };

    private static void Quests(bool current)
    {
        foreach (var (hero, quest, required, action, reward) in new[]
        {
            (CardClass.ROGUE, "UNG_067", 4, "CS2_231", 41221),
            (CardClass.DRUID, "UNG_116", 4, "CS2_200", 41100),
            (CardClass.PRIEST, "UNG_940", 6, "EX1_012", 41950),
            (CardClass.PALADIN, "UNG_954", 5, "CS2_004", 41946)
        })
        {
            var g = Start(hero, current: current);
            var p = g.Player1;
            var q = (Spell)Play(g, p, quest);
            int total = current ? required : required + 1;
            Core2026Proof.Check(q.QuestTotalProgress == total && q[GameTag.QUEST_REWARD_DATABASE_ID] == reward, quest + " goal");
            if (hero == CardClass.ROGUE) Play(g, p, "CS2_182");
            if (hero == CardClass.PALADIN)
            {
                Summon(p, "CS2_182");
                Play(g, p, action, Summon(p.Opponent, "CS2_182"));
                Core2026Proof.Check(q.QuestProgress == 0, "enemy spells excluded from UNG_954");
            }
            void Advance(Game game)
            {
                var owner = game.Player1;
                Play(game, owner, action, hero == CardClass.PALADIN ? owner.BoardZone.First() : null);
            }
            for (int i = 1; i < total; i++) Advance(g);
            Core2026Proof.Check(q.QuestProgress == total - 1 && p.SecretZone.Quest == q &&
                !p.HandZone.Any(c => c.Card.AssetId == reward), quest + " remains active until the last event");
            foreach (var copy in Copies(g))
            {
                var owner = copy.Player1;
                Advance(copy);
                Core2026Proof.Check(owner.SecretZone.Quest == null && copy.IdEntityDic[q.Id].Zone == owner.GraveyardZone,
                    quest + " completion after resume");
                var prize = owner.HandZone.Single(c => c.Card.AssetId == reward);
                if (hero == CardClass.PRIEST) Kill(copy, owner.BoardZone.First());
                PlayEntity(copy, owner, prize);
                switch (hero)
                {
                    case CardClass.ROGUE:
                        Core2026Proof.Check(owner.BoardZone.All(m => m.AttackDamage == 5 && m.Health == 5), "Crystal Core");
                        break;
                    case CardClass.DRUID:
                        Core2026Proof.Check(owner.DeckZone.All(m => m.Cost == 0), "Barnabus");
                        break;
                    case CardClass.PRIEST:
                        Core2026Proof.Check(owner.Hero.Health == 40 && ((Minion)prize).HasTaunt, "Amara");
                        break;
                    case CardClass.PALADIN:
                        for (int i = 0; i < 5; i++) PlayerDecisionProof.Answer(copy, owner.Choice.Choices.First());
                        Core2026Proof.Check(owner.Choice == null, "Galvadon adapts exactly five times");
                        break;
                }
            }
        }
    }

    private static void Spells(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        var p = g.Player1;
        var target = Summon(p.Opponent, "CS2_200");
        Play(g, p, "UNG_004", target);
        Core2026Proof.Check((target.AttackDamage, target.Health) == (current ? (7, 14) : (10, 10)), "Dinosize sets both stats");
        var caller = Add(p, "UNG_022");
        Core2026Proof.Check(p.Options().Any(t => t.Source?.Id == caller.Id && t.Target?.Id == target.Id) == current, "Mirage Caller target side");
        if (current)
        {
            PlayEntity(g, p, caller, target);
            var copy = p.BoardZone.Single(m => m.Card.Id == target.Card.Id);
            Core2026Proof.Check(copy.Health == 1 && copy.AttackDamage == 1 && target.Health == 14, "1/1 enemy copy");
        }
        var middle = Summon(p.Opponent, "CS2_200");
        var right = Summon(p.Opponent, "CS2_200");
        Play(g, p, "UNG_910", middle);
        Core2026Proof.Check(target.Damage == 1 && middle.Damage == (current ? 3 : 2) && right.Damage == 1, "Grievous Bite");
        Play(g, p, "UNG_057");
        Play(g, p, "UNG_058");
        var petals = p.HandZone.Where(c => c.Card.AssetId == 41206).ToArray();
        Core2026Proof.Check(petals.Length == 3, "both Razorpetal generators");
        foreach (var petal in petals) PlayEntity(g, p, petal, p.Opponent.Hero);
        Core2026Proof.Check(p.Opponent.Hero.Damage == (current ? 6 : 3), "Razorpetal damage");
        Summon(p, "UNG_034");
        Summon(p, "UNG_034");
        var zero = Add(p, "GAME_005");
        var one = Add(p, "UNG_057t1");
        var two = Add(p, "UNG_057");
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(zero.Cost == 0 && one.Cost == (current ? 1 : 0) && two.Cost == one.Cost, "stacked spell cost floor");
    }

    private static void Tokens(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        Kill(g, Summon(p, "UNG_027"));
        foreach (var copy in Copies(g))
        {
            var owner = copy.Player1;
            var second = (Minion)owner.HandZone.Single();
            Core2026Proof.Check(second.Card.AssetId == 41164 && second.Cost == (current ? 4 : 6) && second.IsRace(Race.ELEMENTAL)
                && second.IsRace(Race.BEAST) == current, "Pyros second form");
            PlayEntity(copy, owner, second);
            Kill(copy, second);
            var third = (Minion)owner.HandZone.Single();
            Core2026Proof.Check(third.Card.AssetId == 41166 && third.Cost == (current ? 8 : 10) && third.IsRace(Race.ELEMENTAL)
                && third.IsRace(Race.BEAST) == current, "Pyros final form");
            Kill(copy, Summon(owner, "UNG_914"));
            Kill(copy, Summon(owner, "UNG_957"));
            var raptor = (Minion)owner.DeckZone.Single(m => m.Card.AssetId == 41356);
            var direhorn = (Minion)owner.DeckZone.Single(m => m.Card.AssetId == 41889);
            Core2026Proof.Check(raptor.AttackDamage == 4 && raptor.Health == (current ? 5 : 3) && direhorn.HasTaunt &&
                (direhorn.AttackDamage, direhorn.Health) == (current ? (8, 12) : (6, 9)), "shuffled hatchling tokens");
        }
    }

    private static void Heroes(bool current)
    {
        var g = Start(CardClass.HUNTER, current: current);
        var p = g.Player1;
        Summon(p, "CS2_120");
        Play(g, p, "UNG_917");
        foreach (var copy in Copies(g))
        {
            var owner = copy.Player1;
            var beast = owner.BoardZone.Single();
            Core2026Proof.Check(owner.Hero.HeroPower.Card.AssetId == 41362 && copy.Process(HeroPowerTask.Any(owner, beast)) &&
                (beast.AttackDamage, beast.Health) == (current ? (5, 6) : (4, 5)), "Dinomancy after restore");
        }
        g = Start(CardClass.HUNTER, current: current);
        p = g.Player1;
        Play(g, p, "ICC_828");
        Core2026Proof.Check(p.Hero.HeroPower.Card.AssetId == 43183 && g.Process(HeroPowerTask.Any(p)), "Build-A-Beast");
        for (int i = 0; i < 2; i++) PlayerDecisionProof.Answer(g, p.Choice.Choices.First());
        foreach (var copy in Copies(g))
        {
            var beast = (Minion)copy.Player1.HandZone.Single();
            Core2026Proof.Check(beast.Card.AssetId == 46119 && beast.IsRace(Race.BEAST) && beast.IsRace(Race.UNDEAD) == current &&
                beast[GameTag.MODULAR_ENTITY_PART_1] != 0 && beast[GameTag.MODULAR_ENTITY_PART_2] != 0, "Zombeast components and races");
        }
    }

    private static void DiscardAndHeal(bool current)
    {
        var g = Start(CardClass.WARLOCK, current: current);
        var p = g.Player1;
        var quest = (Spell)Play(g, p, "UNG_829");
        var keep = Add(p, "CS2_200");
        Add(p, "CS2_231");
        Add(p, "CS2_120");
        var hound = (Minion)Play(g, p, "UNG_833");
        Core2026Proof.Check(quest.QuestProgress == 2 && p.HandZone.Count == 1 && (!current || p.HandZone.Single() == keep),
            "Lakkari Felhound discards twice and preserves the highest cost card in 258741");
        p.Hero.Damage = 12;
        Play(g, p, "LOOT_017", hound);
        Core2026Proof.Check(hound.Zone == p.GraveyardZone && p.Hero.Damage == (current ? 4 : 8), "Dark Pact");
        Summon(p, "CS2_120");
        Summon(p.Opponent, "CS2_120");
        Add(p, "CS2_231");
        Add(p, "CS2_182");
        var cataclysm = Play(g, p, "LOOT_417");
        Core2026Proof.Check(cataclysm.Card.Cost == (current ? 5 : 4) && p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0 &&
            quest.QuestProgress == (current ? 4 : 5) && p.HandZone.Count == (current ? 1 : 0), "Cataclysm discard count");
    }

    private static void Treasures(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        Play(g, p, "LOOT_998l");
        Core2026Proof.Check(p.HandZone.Count == 3 && p.HandZone.All(c => c.Cost == (current ? 1 : 0)), "Wondrous Wand set cost");
        Play(g, p, "LOOT_998k");
        foreach (var copy in Copies(g))
        {
            var hand = copy.Player1.HandZone;
            Core2026Proof.Check(hand.Count == 3 && hand.All(c => c is Minion && c.Card.Rarity == Rarity.LEGENDARY &&
                c.Cost == Math.Max(0, c.Card.Cost - (current ? 1 : 0))), "Golden Kobold replacement cost");
        }
    }

    private static void Evolution(bool current)
    {
        var g = Start(CardClass.SHAMAN, current: current);
        var p = g.Player1;
        Play(g, p, "LOOT_504", Summon(p, "CS2_231"));
        var repeat = p.HandZone.Single();
        Core2026Proof.Check(p.BoardZone.Single().Card.Cost == 1 && repeat.Card.AssetId == (current ? 46303 : 45904) &&
            repeat.IsEcho == current, "Unstable Evolution repeat identity");
        if (current)
        {
            repeat.Cost = 0;
            Core2026Proof.Check(repeat[GameTag.GHOSTLY] == 1 && repeat.Cost == 1, "Echo price floor");
        }
        PlayEntity(g, p, repeat, p.BoardZone.Single());
        Core2026Proof.Check(p.BoardZone.Single().Card.Cost == 2 && p.HandZone.Count == 1, "one repeat per transformation");
        End(g);
        Core2026Proof.Check(p.HandZone.IsEmpty, "temporary repeat expires");
    }

    private static void Adapt()
    {
        foreach (int occupied in new[] { 1, 6, 7 })
        {
            var g = Start(CardClass.WARLOCK);
            var p = g.Player1;
            var prior = Summon(p, "UNG_834t1");
            while (p.BoardZone.Count < occupied) Summon(p, "CS2_231");
            var enemy = Summon(p.Opponent, "CS2_200");
            Play(g, p, "UNG_834", enemy);
            int count = Math.Min(3, 7 - occupied);
            Core2026Proof.Check(enemy.Damage == 3 && p.BoardZone.Count == occupied + count && (p.Choice == null) == (count == 0),
                "Feeding Time respects capacity");
            if (count == 0) continue;
            foreach (var copy in Copies(g))
            {
                var owner = copy.Player1;
                var choices = owner.Choice.Choices;
                Core2026Proof.Check(choices.Count == 3, "one shared Adapt decision");
                int choice = choices.First();
                string enchant = copy.IdEntityDic[choice].Card.Id + "e";
                PlayerDecisionProof.Answer(copy, choice);
                var adapted = owner.BoardZone.Where(m => m.AppliedEnchantments?.Any(e => e.Card.Id == enchant) == true).ToList();
                Core2026Proof.Check(owner.Choice == null && adapted.Count == count && adapted.All(m => m.Id != prior.Id && m.Card.AssetId == 41943),
                    "only newly summoned Pterrordaxes adapt together: " + enchant);
            }
        }
    }

    private static void Pack()
    {
        foreach (bool unique in new[] { true, false })
        {
            var g = Start();
            var p = g.Player1;
            if (unique)
                foreach (var card in p.DeckZone.Skip(1).ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
            int size = p.DeckZone.Count;
            Play(g, p, "UNG_851");
            Core2026Proof.Check(p.DeckZone.Count == size + (unique ? 0 : 1) && p.HandZone.Any(m => m.Card.AssetId == 41491) == unique &&
                p.DeckZone.Any(m => m.Card.AssetId == 41491) != unique, "Elise draws the shuffled pack only without duplicates");
            if (unique)
            {
                PlayEntity(g, p, p.HandZone.Single());
                Core2026Proof.Check(p.HandZone.Count == 5 && p.HandZone.All(c => c.Card.Set == CardSet.UNGORO), "Un'Goro pack");
            }
        }
    }

    private static void ChooseOne()
    {
        var combined = Start(CardClass.DRUID);
        var player = combined.Player1;
        Summon(player, "OG_044");
        var both = (Minion)Play(combined, player, "ICC_047");
        var observer = Summon(player.Opponent, "CS2_200");
        Kill(combined, both);
        Core2026Proof.Check(both.Card.AssetId == 43431 && observer.Health == 6 && observer.AttackDamage == 8,
            "combined Fatespinner damages and buffs");
        foreach (int branch in new[] { 1, 2 })
        {
            var g = Start(CardClass.DRUID);
            var p = g.Player1;
            void Choose(string id) => ChooseOneProof.PlayOption(g, p, id, branch);
            Choose("UNG_101");
            var dino = p.BoardZone.Single();
            Core2026Proof.Check(branch == 1 ? dino.HasStealth && dino.AttackDamage == 5 && dino.Health == 3 :
                dino.HasTaunt && dino.AttackDamage == 3 && dino.Health == 5, "Shellshifter forms");
            Choose("ICC_051");
            var swarm = p.BoardZone.Single(m => m.Id != dino.Id);
            Core2026Proof.Check(branch == 1 ? swarm.Poisonous && swarm.Health == 2 : swarm.HasTaunt && swarm.Health == 5, "ICC_051 forms");
            Choose("ICC_047");
            var spinner = p.BoardZone.Single(m => m.Card.Id.StartsWith("ICC_047"));
            Core2026Proof.Check(spinner.Card.AssetId == 43430, "both secrets have the same public identity");
            var spectator = Summon(p.Opponent, "CS2_200");
            var saved = Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools);
            var local = saved.Player1;
            // Keep the original alive through the copy's three damage.
            var original = (Minion)saved.IdEntityDic[spinner.Id];
            Play(saved, local, "CS2_004", original);
            Play(saved, local, "UNG_022", original);
            Kill(saved, local.BoardZone.Single(m => m.Card.AssetId == 43430 && m.Id != spinner.Id));
            Core2026Proof.Check(saved.Player2.BoardZone.Single().Health == (branch == 1 ? 9 : 4),
                $"secret choice {branch} after save and copy, enemy health {saved.Player2.BoardZone.Single().Health}");
            Kill(g, spinner);
            Core2026Proof.Check(spinner.IsRace(Race.UNDEAD) && spectator.Health == (branch == 1 ? 9 : 4), "Fatespinner deathrattle");
            Choose("ICC_832");
            Core2026Proof.Check(p.Hero.Card.AssetId == 43417 && p.Hero.HeroPower.Card.AssetId == 43182 &&
                p.BoardZone.Count(m => branch == 1 ? m.Card.AssetId == 45301 && m.HasTaunt :
                    m.Card.AssetId == 45302 && m.Poisonous) == 2, "Malfurion tokens");
            foreach (var copy in Copies(g))
            {
                var owner = copy.Player1;
                var hero = owner.Hero;
                Core2026Proof.Check(hero.HeroPower.ChooseOnePlayables.All(o => o.Card.Cost == 2) &&
                    copy.Process(HeroPowerTask.Any(owner, chooseOne: branch)), "Plague Lord options");
                Core2026Proof.Check(hero.Armor == (branch == 1 ? 8 : 5) && hero.AttackDamage == (branch == 1 ? 0 : 3), "Plague Lord effect");
            }
        }
    }

    private static void Spellstones()
    {
        var g = Start(CardClass.SHAMAN);
        var p = g.Player1;
        var pearl = Add(p, "LOOT_091");
        var sapphire = Add(p, "LOOT_064");
        var minion = Summon(p, "CS2_200");
        minion.Damage = 4;
        End(g);
        Play(g, p.Opponent, "CS2_007", minion);
        Play(g, p.Opponent, "LOOT_060", Summon(p.Opponent, "CS2_120"));
        End(g);
        Core2026Proof.Check(pearl.Card.AssetId == 43382 && sapphire.Card.AssetId == 43331,
            "opponent healing and Overload do not upgrade spellstones");
        for (int step = 1; step <= 2; step++)
        {
            minion.Damage = 3;
            Play(g, p, "CS2_007", minion);
            Play(g, p, "LOOT_060", Summon(p.Opponent, "CS2_120"));
            Core2026Proof.Check(pearl.Card.AssetId == (step == 1 ? 43381 : 43380) &&
                sapphire.Card.AssetId == (step == 1 ? 43333 : 43332), "spellstone rank " + step);
        }
        PlayEntity(g, p, pearl);
        var spirit = p.BoardZone.Single(m => m.Card.AssetId == 46891);
        PlayEntity(g, p, sapphire, spirit);
        Core2026Proof.Check(p.BoardZone.Count(m => m.Card.AssetId == 46891 && m.HasTaunt && m.Health == 6) == 4,
            "fully upgraded spellstones grant a 6/6 spirit and three copies");
    }

    private static void Reprints()
    {
        var g = Start(CardClass.WARLOCK);
        var p = g.Player1;
        var weaver = Summon(p, "ICC_856");
        Play(g, p, "UNG_057t1", p.Opponent.Hero);
        Core2026Proof.Check(p.Opponent.Hero.Damage == 4, "Spellweaver applies the printed +2 Spell Damage");
        Kill(g, weaver);
        var enemy = Summon(p.Opponent, "CS2_200");
        p.Hero.Damage = 6;
        Play(g, p, "ICC_055", enemy);
        Core2026Proof.Check(enemy.Damage == 3 && p.Hero.Damage == 3, "Drain Soul");
        var phoenix = (Minion)Play(g, p, "UNG_084", enemy);
        Core2026Proof.Check(enemy.Damage == 6 && phoenix.Health == 4 && phoenix.IsRace(Race.BEAST) && phoenix.IsRace(Race.ELEMENTAL),
            "Fire Plume Phoenix");
        var tempest = (Minion)Play(g, p, "UNG_846");
        Core2026Proof.Check(tempest.Health == 2 && !tempest.HasDeathrattle && p.HandZone.Count == 1, "Shimmering Tempest battlecry");
        Kill(g, tempest);
        Core2026Proof.Check(p.HandZone.Count == 1, "no duplicate deathrattle");

        g = Start(CardClass.DRUID);
        p = g.Player1;
        Play(g, p, "LOOT_309");
        var recruited = p.BoardZone.Single();
        Core2026Proof.Check(p.Hero.Armor == 6 && recruited.Card.Id == "CS2_182", "Oaken Summons recruits the four-cost minion");
        var ascendant = (Minion)Play(g, p, "ICC_210");
        End(g);
        Core2026Proof.Check(ascendant.Health == 3 && recruited.AttackDamage == 5 && recruited.Health == 6, "Shadow Ascendant");
        End(g);
        var macaw = (Minion)Play(g, p, "UNG_912");
        Core2026Proof.Check(macaw.Health == 2 && p.HandZone.Any(c => c.Card.IsRace(Race.BEAST)), "Jeweled Macaw");
        Play(g, p, "UNG_025");
        Core2026Proof.Check(p.OverloadOwed == 1, "Volcano overload");

        g = Start();
        p = g.Player1;
        var tyrant = Summon(p, "UNG_852");
        var elemental = Summon(p, "UNG_019");
        Core2026Proof.Check(tyrant.HasTaunt && tyrant.CantBeTargetedBySpells && elemental.CantBeTargetedByHeroPowers,
            "printed Taunt and Elusive");
        var serpent = Summon(p, "UNG_086");
        var beast = Add(p, "CS2_200");
        Core2026Proof.Check(serpent.HasTaunt, "Giant Anaconda taunt");
        Kill(g, serpent);
        Core2026Proof.Check(beast.Zone == p.BoardZone, "Giant Anaconda summons from hand");
        var threshadon = Summon(p, "UNG_010");
        Core2026Proof.Check(threshadon.HasTaunt, "Sated Threshadon taunt");
        Kill(g, threshadon);
        Core2026Proof.Check(p.BoardZone.Count(m => m.IsRace(Race.MURLOC) && m.AttackDamage == 1 && m.Health == 1) == 3,
            "Sated Threshadon summons three Murlocs");
    }
}
