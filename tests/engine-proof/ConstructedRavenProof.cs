using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ConstructedPrintingsProof;
using static Core2026Proof;

internal static class ConstructedRavenProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("verify-raven")]
    internal static void Run()
    {
        foreach (bool current in new[] { true, false })
        {
            Gilneas(current);
            Gloop(current);
            Subject(current);
            Experimenter(current);
            Boom(current);
            Twinspells(current);
            Pilgrim(current);
            Dragons(current);
        }
        Schemes();
        ExistingBindings();
        Targeting();
        Discoveries();
        Rewards();
        Console.WriteLine("PASS Raven and Dalaran 258741 effects, dependencies, archived games, clones and snapshots");
    }

    private static Game[] Branches(Game game) => new[]
    {
        game, game.CloneExact(history: true), Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)
    };

    private static void Gilneas(bool current)
    {
        var g = Start(current: current);
        var p = g.Player1;
        var treants = Play(g, p, "GIL_663");
        Check(treants.Card.Cost == (current ? 1 : 2) && p.HandZone.Count == (current ? 2 : 3) &&
            p.HandZone.All(m => m.Card.AssetId == 48911 && m.Cost == (current ? 1 : 2) &&
                m.Card.ATK == 2 && m.Card.Health == 2), "GIL_663 count and token cost");
        var ordinary = Summon(p, "CS2_182");
        var hidden = Summon(p, "GIL_562");
        hidden[GameTag.DORMANT] = hidden[GameTag.UNTOUCHABLE] = 1;
        Play(g, p, "GIL_653");
        p.Hero.Weapon.ToBeDestroyed = true;
        g.DeathProcessingAndAuraUpdate();
        Check(ordinary.AttackDamage == (current ? 6 : 4) && ordinary.Health == (current ? 6 : 5) &&
            hidden.AttackDamage == 1, "GIL_653 accepts visible non-Rush minions only in current games");
        p.Hero.Damage = 9;
        var tree = Summon(p, "GIL_667");
        Check(tree.Health == (current ? 6 : 5), "GIL_667 body");
        Kill(g, tree);
        Check(p.Hero.Damage == (current ? 3 : 5), "GIL_667 heal");
    }

    private static void Gloop(bool current)
    {
        var g = Start(CardClass.DRUID, current: current);
        Play(g, g.Player1, "BOT_444");
        foreach (var game in Branches(g))
        {
            var p = game.Player1;
            Kill(game, Summon(p.Opponent, "CS2_182"));
            Kill(game, Summon(p, "CS2_182"));
            Check(p.UsedMana == (current ? 0 : 1) && p.TemporaryMana == (current ? 0 : 2),
                "BOT_444 refreshes only spent crystals, for deaths on either side");
            End(game);
            p.UsedMana = 2;
            int temporary = p.TemporaryMana;
            Kill(game, Summon(p, "CS2_182"));
            Check(p.UsedMana == 2 && p.TemporaryMana == temporary, "BOT_444 expires");
        }
    }

    private static void Subject(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        var subject = Summon(g.Player1, "BOT_558");
        Play(g, g.Player1, "CS2_087", subject);
        var copy = (Minion)Generic.Copy(g.Player1, subject, subject, Zone.PLAY);
        g.DeathProcessingAndAuraUpdate();
        foreach (var game in Branches(g))
        {
            var p = game.Player1;
            var body = (Minion)game.IdEntityDic[subject.Id];
            int before = p.DeckZone.Count;
            Play(game, p, "CS1_130", body);
            Check(body.Zone == p.GraveyardZone && p.DeckZone.Count == before + (current ? 2 : 0) &&
                p.HandZone.Count == (current ? 0 : 2), "BOT_558 returns both spells to the correct zone");
            foreach (string id in new[] { "CS2_087", "CS1_130" })
                Check((current ? p.DeckZone.Count(c => c.Card.Id == id) : p.HandZone.Count(c => c.Card.Id == id)) == 1,
                    "BOT_558 captures each spell including lethal " + id);
            Kill(game, (Minion)game.IdEntityDic[copy.Id]);
            Check((current ? p.DeckZone.Count(c => c.Card.Id == "CS2_087") : p.HandZone.Count(c => c.Card.Id == "CS2_087")) == 2 &&
                p.DeckZone.Count + p.HandZone.Count == before + 3, "BOT_558 copy retains only its own captured spell");
        }
    }

    private static void Experimenter(bool current)
    {
        var g = Start(CardClass.PRIEST, current: current);
        var p = g.Player1;
        var low = Add(p, "BOT_558");
        var high = Add(p, "GIL_667");
        var plain = Add(p, "CS2_182");
        var first = Summon(p, "BOT_566");
        var second = Summon(p, "BOT_566");
        Check(low.Cost == (current ? 0 : 1) && high.Cost == low.Cost && plain.Cost == 4, "BOT_566 stacked discounts");
        Kill(g, first);
        Check(high.Cost == 2 && low.Cost == (current ? 0 : 1), "BOT_566 removes one discount");
        PlayEntity(g, p, low);
        Kill(g, second);
        Check(high.Cost == 5, "BOT_566 removes last discount");
        End(g);
        Check(low.Zone == p.GraveyardZone, "BOT_566 delayed death survives provider removal");
    }

    private static void Boom(bool current)
    {
        var g = Start(CardClass.WARRIOR, current: current);
        Play(g, g.Player1, "BOT_238");
        foreach (var game in Branches(g))
        {
            var p = game.Player1;
            var power = p.Hero.HeroPower.Card;
            Check(p.UsedMana == (current ? 7 : 9) && p.Hero.Armor == 7 && p.Hero.Card.AssetId == 48146 &&
                Cards.FromId("BOT_238p").Entourage.Contains(power.Id), "BOT_238 hero replacement and Mech Suit");
            Kill(game, Summon(p, "BOT_537"));
            var mech = p.BoardZone.Interactable.Single();
            Check(mech.Card.AssetId == 49168 && mech.IsRush && mech.IsRace(Race.MECHANICAL) &&
                mech.IsRace(Race.BEAST) == current, "BOT_537t tribes and BOT_238 persistent Rush");
            End(game);
            End(game);
            Check(p.Hero.HeroPower.Card.Id != power.Id, "BOT_238 rotates its power");
        }
    }

    private static void Twinspells(bool current)
    {
        var g = Start(CardClass.HUNTER, current: current);
        var p = g.Player1;
        Summon(p, "CS2_142");
        int cost = current ? 2 : 1;
        Play(g, p, "DAL_373", p.Opponent.Hero);
        var twin = p.HandZone.Single();
        Check(p.UsedMana == cost && twin.Card.AssetId == 54143 && twin.Cost == cost &&
            p.Opponent.Hero.Damage == cost + 1, "DAL_373 damage, Spell Damage and twin cost");
        PlayEntity(g, p, twin, p.Opponent.Hero);
        Check(p.HandZone.IsEmpty && p.Opponent.Hero.Damage == 2 * (cost + 1), "DAL_373ts scales without another twin");
        Play(g, p, "DAL_177", Summon(p.Opponent, "CS2_182"));
        var copy = p.HandZone.Single();
        Check(p.UsedMana == (current ? 3 : 4) && copy.Cost == p.UsedMana && copy.Card.AssetId == 52637 &&
            p.Opponent.BoardZone.Count == 2, "DAL_177 creates matching twin and two replacements");
    }

    private static void Pilgrim(bool current)
    {
        var g = Start(current: current);
        var spell = Entity.FromCard(g.Player1, Cards.FromId("CS2_025"));
        var other = Entity.FromCard(g.Player1, Cards.FromId("CS2_029"));
        spell.Controller.DeckZone.Add(spell);
        other.Controller.DeckZone.Add(other);
        var enemy = Summon(g.Player2, "CS2_182");
        Play(g, g.Player1, "ULD_236");
        foreach (var game in Branches(g))
        {
            var p = game.Player1;
            CoreCostProof.Answer(game, p.Choice.Choices.Single(id => game.IdEntityDic[id].Card.Id == "CS2_025"));
            var original = game.IdEntityDic[spell.Id];
            Check((current ? original.Zone == p.GraveyardZone : original.Zone == p.DeckZone) &&
                game.IdEntityDic[other.Id].Zone == p.DeckZone && ((Minion)game.IdEntityDic[enemy.Id]).Damage == 1 &&
                p.HandZone.IsEmpty && game.HistoryFacts.Query.Discoveries().Count() == 1, "ULD_236 casts the selected spell or a historical copy");
        }
    }

    private static void Dragons(bool current)
    {
        var g = Start(CardClass.PALADIN, current: current);
        var p = g.Player1;
        while (!p.DeckZone.IsEmpty) p.SetasideZone.Add(p.DeckZone.Draw());
        p.Hero.Damage = 5;
        Play(g, p, "DRG_232");
        Check(p.Hero.Weapon.Card.AssetId == 57936 && g.Process(p.Options().Single(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == p.Opponent.Hero)) &&
            p.Hero.Damage == (current ? 2 : 3), "DRG_232t attack heal");
        Play(g, p, "DRG_403");
        End(g);
        var other = p.Opponent;
        Check(other.Hero.HeroPower.Cost == (current ? 4 : 3) && g.Process(HeroPowerTask.Any(other)) &&
            other.Hero.HeroPower.Cost == 2, "DRG_403 taxes only the next power");

        g = Start(CardClass.HUNTER, current: current);
        p = g.Player1;
        var quest = (Spell)Play(g, p, "DRG_255");
        for (int i = 1; i <= 2; i++)
        {
            Check(g.Process(HeroPowerTask.Any(p)) && quest.QuestProgress == i, "DRG_255 progress");
            End(g);
            End(g);
        }
        foreach (var game in Branches(g))
        {
            var owner = game.Player1;
            Check(game.Process(HeroPowerTask.Any(owner)) && owner.BoardZone.Count == 3 &&
                owner.BoardZone.Interactable.All(m => m.Card.AssetId == (current ? 658 : 57937) &&
                    m.AttackDamage == (current ? 2 : 1) && m.Health == 1), "DRG_255 versioned reward");
            Kill(game, owner.BoardZone.Interactable.First());
            Check(owner.Opponent.Hero.Damage == 8, "DRG_255 reward Deathrattle");
        }
    }

    private static void Schemes()
    {
        var g = Start();
        var p = g.Player1;
        var schemes = new[] { "DAL_007", "DAL_008", "DAL_009", "DAL_010", "DAL_011" }.Select(id => Add(p, id)).ToArray();
        Check(schemes.All(x => x[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1), "Schemes start at one");
        End(g);
        End(g);
        Check(schemes.All(x => x[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2), "Schemes upgrade once per friendly turn");
        PlayEntity(g, p, schemes[0]);
        Check(p.BoardZone.Count == 2 && p.BoardZone.Interactable.All(m => m.Card.Id == "DAL_751t"), "DAL_007 Imps");
        PlayEntity(g, p, schemes[1]);
        Check(p.Hero.Armor == 2, "DAL_008 armor");
        var enemy = Summon(p.Opponent, "CS2_182");
        PlayEntity(g, p, schemes[4], enemy);
        Check(enemy.AttackDamage == 2, "DAL_011 reduction");
        int before = p.DeckZone.Count;
        PlayEntity(g, p, schemes[3], enemy);
        Check(p.DeckZone.Count == before + 2, "DAL_010 copies");
        Summon(p, "CS2_142");
        PlayEntity(g, p, schemes[2]);
        Check(enemy.Damage == 3 && p.BoardZone.Count == 0, "DAL_009 upgrade with Spell Damage");
        End(g);
        Check(enemy.AttackDamage == 2, "DAL_011 lasts through enemy turn");
        End(g);
        Check(enemy.AttackDamage == 4, "DAL_011 expires");
    }

    private static void ExistingBindings()
    {
        var g = Start(CardClass.WARLOCK);
        var p = g.Player1;
        Play(g, p, "BOT_568");
        Check(p.UsedMana == 2 && p.HandZone.Count == 3 && p.HandZone.All(TemporaryRules.IsTemporary), "BOT_568 temporary draws");
        End(g);
        Check(p.HandZone.IsEmpty, "BOT_568 discards them");
        g = Start(CardClass.SHAMAN);
        p = g.Player1;
        Play(g, p, "GIL_836");
        int selected = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Cost > 0);
        foreach (var game in Branches(g))
        {
            CoreCostProof.Answer(game, selected);
            var owner = game.Player1;
            var chosen = owner.HandZone.Single();
            Check(chosen.Card[GameTag.BATTLECRY] != 0 && chosen.Cost == chosen.Card.Cost - 1, "GIL_836 discount");
        }
        g = Start(CardClass.HUNTER);
        p = g.Player1;
        var lynx = (Minion)Play(g, p, "TRL_900");
        Check(lynx.IsRush && p.HandZone.IsFull && p.HandZone.All(m => m.Card.AssetId == 50213 && m.Card.Rush), "TRL_900 Rush");
    }

    private static void Targeting()
    {
        var g = Start();
        var p = g.Player1;
        var mech = Summon(p, "BOT_031");
        Check(g.Process(PlayCardTask.Any(p, Add(p, "BOT_563"), zonePosition: 0)) &&
            mech.AttackDamage == 6 && mech.Health == 7, "BOT_563 Magnetic uses printed Attack");
        p.UsedMana = 0;
        var reserve = Add(p, "CORE_BOT_563");
        Check(reserve.Card.AssetId == 102218 && g.Process(PlayCardTask.Any(p, reserve, zonePosition: 0)) &&
            reserve.Card.Id == "CORE_BOT_563" && reserve.Zone == p.SetasideZone && mech.AttackDamage == 12 &&
            mech.Health == 12 && mech.AppliedEnchantments.Count(e => e.Card.AssetId == 49355 && e.Card.Id == "BOT_563e") == 2,
            $"CORE_BOT_563 uses the verified BOT_563e while preserving the physical source, got {mech.AttackDamage}/{mech.Health}, " +
            string.Join(",", mech.AppliedEnchantments.Select(e => e.Card.Id)));
        p.UsedMana = 0;
        Check(g.Process(PlayCardTask.Any(p, Add(p, "BOT_237"), zonePosition: 0)) &&
            mech.CantBeTargetedBySpells && mech.CantBeTargetedByHeroPowers, "BOT_237 lends Elusive");
        var bolt = Add(p, "CS2_029");
        foreach (string id in new[] { "DRG_066", "DRG_073", "DRG_079", "DRG_310" })
        {
            var dragon = Summon(p.Opponent, id);
            Check(!bolt.IsValidPlayTarget(dragon) && !p.Hero.HeroPower.IsValidPlayTarget(dragon), id + " Elusive");
        }
        Play(g, p, "DAL_081");
        End(g);
        Check(p.Hero.CantBeTargetedBySpells && p.Hero.CantBeTargetedByHeroPowers, "DAL_081 enemy turn");
        End(g);
        Check(!p.Hero.CantBeTargetedBySpells && !p.Hero.CantBeTargetedByHeroPowers, "DAL_081 expires");
        var all = Summon(p, "GIL_681");
        Check(all.IsRace(Race.NAGA) && all.IsRace(Race.QUILBOAR) && all.IsRace(Race.UNDEAD), "GIL_681 all types");
        var boar = Summon(p.Opponent, "DAL_040");
        Check(boar.IsRace(Race.QUILBOAR), "DAL_040 Quilboar");
        Play(g, p, "GIL_134", boar);
        Check(p.HandZone.All(x => x.Card.Id != "DAL_040"), "GIL_134 no copy on survival");
        Play(g, p, "GIL_687", boar);
        Check(p.HandZone.Any(x => x.Card.Id == "GAME_005"), "GIL_687 lethal Coin");
        Play(g, p, "GIL_134", Summon(p.Opponent, "CS2_120"));
        Check(p.HandZone.Any(x => x.Card.Id == "CS2_120"), "GIL_134 lethal copy");
        Play(g, p, "DAL_366t1", Summon(p.Opponent, "CS2_182"));
        Check(p.BoardZone.Any(m => m.Card.AssetId == 1133 && m.Health == 2), "DAL_366t1 current summon");
    }

    private static void Discoveries()
    {
        var g = Start(CardClass.DRUID);
        var p = g.Player1;
        Play(g, p, "DAL_352");
        Check(p.Choice == null && p.HandZone.Count == 3 && p.HandZone.All(m => m is Minion), "DAL_352 keep all");
        Play(g, p, "BOT_299");
        Check(p.Choice == null && p.HandZone.Count == 6 &&
            p.HandZone.Skip(3).All(m => m.Card.IsRace(Race.MECHANICAL)), "BOT_299 keep all");
        g = Start(CardClass.HUNTER);
        p = g.Player1;
        Play(g, p, "DRG_089");
        Check(p.HandZone.IsEmpty, "DRG_089 duplicate deck");
        while (!p.DeckZone.IsEmpty) p.SetasideZone.Add(p.DeckZone.Draw());
        foreach (string id in new[] { "CS2_120", "CS2_125", "EX1_531" })
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId(id)));
        Play(g, p, "TRL_339");
        Check(p.DeckZone.IsEmpty && p.HandZone.Count == 3, "TRL_339 draws all three Beasts");
        var queen = Play(g, p, "DRG_089");
        Check(p.HandZone.Count == 5 && p.HandZone.Skip(3).All(m => !m.Card.IsSameCardAs(queen.Card) &&
            m.Card.IsRace(Race.DRAGON) && m.Cost == 0), "DRG_089 two other free Dragons");
        Play(g, p, "ULD_309");
        int pick = p.Choice.Choices.First(id => g.IdEntityDic[id].Card.Cost > 0);
        CoreCostProof.Answer(g, pick);
        var card = g.IdEntityDic[pick];
        Check(card.Zone == p.HandZone && card.Cost == card.Card.Cost - 1, "ULD_309 Battlecry");
    }

    private static void Rewards()
    {
        var g = Start(CardClass.DRUID);
        var p = g.Player1;
        DragonsProof.Play(g, Add(p, "GIL_188"), chooseOneIndex: 1);
        DragonsProof.Play(g, Add(p, "GIL_188"), chooseOneIndex: 2);
        Check(p.BoardZone.Any(m => m.Card.AssetId == 48305 && m.IsRush) &&
            p.BoardZone.Any(m => m.Card.AssetId == 48306 && m.HasTaunt), "GIL_188 keywords on transformed forms");
        g = Start(CardClass.HUNTER);
        p = g.Player1;
        Play(g, p, "ULD_155");
        for (int i = 0; i < 19; i++) Kill(g, Summon(p, "CS2_182"));
        var last = Summon(p, "CS2_182");
        Check(p.Hero.HeroPower.Card.AssetId == 53925 && g.Process(HeroPowerTask.Any(p)) &&
            last.AttackDamage == 6, "ULD_155 reward grants +2 Attack");
        g = Start(CardClass.WARLOCK);
        p = g.Player1;
        var vulture = Summon(p, "ULD_167");
        Check(g.Process(HeroPowerTask.Any(p)) && p.BoardZone.Interactable.Single(m => m != vulture).Card.Cost == 3,
            "ULD_167 triggers on own turn hero damage");
        g = Start(CardClass.DRUID);
        p = g.Player1;
        DragonsProof.Play(g, Add(p, "TRL_254"), chooseOneIndex: 2);
        Check(p.BoardZone.Count == 2 && p.BoardZone.Interactable.All(m => m.Card.AssetId == 51109),
            "TRL_254b summons both Raptors");
        DragonsProof.Play(g, Add(p, "YOD_001"), chooseOneIndex: 2);
        Check(p.BoardZone.Any(m => m.Card.Id == "YOD_001t"), "YOD_001 summon");
        DragonsProof.Play(g, p.HandZone.Single(m => m.Card.Id == "YOD_001ts"), chooseOneIndex: 1);
        Check(p.HandZone.Single().Card.Id == "CS2_182", "YOD_001ts draw");
    }
}
