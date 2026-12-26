using SabberStoneCore.Actions;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using static Core2026Proof;
using static ConstructedPrintingsProof;

internal static class ConstructedModernProof
{
    [GroupProof("verify-modern")]
    internal static void Run()
    {
        foreach (bool current in new[] { true, false })
        {
            Showdown(current);
            ClassMasks(current);
            OpponentCopies(current);
            Reincarnate(current);
            ZergHero(current);
        }
        TurnBoundary();
        DynamicValues();
        Console.WriteLine("PASS modern constructed stages, copied costs, targeting, hero and dynamic effects");
    }

    private static Game[] Fork(Game game) => new[] { game, game.CloneExact(history: true),
        Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools) };

    private static void Showdown(bool current)
    {
        var game = Start(CardClass.DEMONHUNTER, current: current);
        var owner = game.Player1;
        var before = Generic.Draw(owner);
        var quest = Play(game, owner, "SW_039");
        Core2026Proof.Check(quest.Card.AssetId == 64375 && quest.Card[GameTag.QUEST_PROGRESS_TOTAL] == (current ? 5 : 4),
            "SW_039 printed total is versioned independently of installed progress");
        var first = Generic.Draw(owner);
        var generated = Add(owner, "CS2_182");
        for (int i = 0; i < 3; i++) Generic.Draw(owner);
        Core2026Proof.Check(owner.SecretZone.ModernQuests.Single().QuestProgress == 4 && owner.HandZone.All(x => x.Cost == 4),
            "only successful draws after installation count");
        foreach (var copy in Fork(game))
        {
            var p = copy.Player1;
            var fifth = Generic.Draw(p);
            var second = p.SecretZone.ModernQuests.Single();
            Core2026Proof.Check(second.Card.AssetId == 64376 && second.QuestTotalProgress == 6 &&
                second.Card[GameTag.QUEST_PROGRESS_TOTAL] == (current ? 6 : 5), "generated second stage");
            Core2026Proof.Check(copy.IdEntityDic[before.Id].Cost == 4 && copy.IdEntityDic[generated.Id].Cost == 4 &&
                fifth.Cost == (current ? 3 : 4) && p.HandZone.Count(x => x.Cost == 3) == (current ? 5 : 0),
                "only the five stage draws, including the completing draw, receive the current discount");
            var next = Generic.Draw(p);
            Core2026Proof.Check(next.Cost == (current ? 4 : 3), "historical future-draw discount stays isolated");
            if (!current) continue;

            // Leave the first discounted card and the first draw of stage two in hand.
            foreach (var other in p.HandZone.Where(x => x.Id != first.Id && x != next).ToArray())
                p.SetasideZone.Add(p.HandZone.Remove(other));
            for (int i = 0; i < 5; i++) Generic.Draw(p);
            Core2026Proof.Check(p.SecretZone.ModernQuests.Single().Card.AssetId == 65243 && p.HandZone.All(x => x.Cost == 3),
                "second stage takes one off its six draws without stacking on the previous five");
            foreach (var other in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(other));
            for (int i = 0; i < 6; i++) Generic.Draw(p);
            var reward = p.HandZone.Single(x => x.Card.AssetId == 67541);
            Core2026Proof.Check(p.SecretZone.ModernQuests.Count == 0 && Generic.Draw(p).Cost == 4, "no passive discount before the Battlecry");
            PlayEntity(copy, p, reward);
            Core2026Proof.Check(Generic.Draw(p).Cost == 2, "only the final Battlecry reduces future draws by two");
        }
    }

    private static void TurnBoundary()
    {
        var game = Start(CardClass.DEMONHUNTER);
        var p = game.Player1;
        Play(game, p, "SW_039");
        var previous = Generic.Draw(p);
        End(game);
        End(game);
        var natural = p.HandZone.Last();
        var played = Generic.Draw(p);
        PlayEntity(game, p, played);
        for (int i = 0; i < 3; i++) Generic.Draw(p);
        Core2026Proof.Check(previous.Cost == 4 && natural.Cost == 3 && played.Cost == 4 &&
            p.HandZone.Count(x => x.Cost == 3) == 4 && p.SecretZone.ModernQuests.Single().Card.AssetId == 64376,
            "turn-start draw counts, last turn's draw and a departed minion are not discounted");
    }

    private static void ClassMasks(bool current)
    {
        var game = Start(CardClass.PRIEST, current: current);
        var p = game.Player1;
        Summon(p, "REV_377");
        Add(p, "SC_010");
        Add(p, "SC_401");
        Add(p, "SC_783");
        game.ProcessTasks();
        Core2026Proof.Check(p.HandZone.Count(c => c.Card.AssetId == 112867) == (current ? 2 : 1) &&
            p.HandZone.Count(c => c.Card.AssetId == 112820) == (current ? 2 : 1) &&
            p.HandZone.Count(c => c.Card.AssetId == 113733) == 1,
            "REV_377 copies Zerg and Terran cards for Priest, but not Protoss");
    }

    private static void OpponentCopies(bool current)
    {
        var game = Start(CardClass.PRIEST, current: current);
        var p = game.Player1;
        var source = Summon(p, "CS2_120");
        var original = Add(game.Player2, "CS2_182");
        var held = Generic.Copy(p, source, original, Zone.HAND);
        var deck = Generic.Copy(p, source, original, Zone.DECK);
        var ordinary = Add(p, "CS2_182");
        var visitor = Play(game, p, "REV_246");
        Core2026Proof.Check(visitor.Card.AssetId == 77298 && visitor.Card.Text.Contains(current ? "(2)" : "(3)"),
            "REV_246 printed reduction follows the build");
        foreach (var copy in Fork(game))
            Core2026Proof.Check(copy.IdEntityDic[held.Id].Cost == 2 && copy.IdEntityDic[deck.Id].Cost == 2 &&
                copy.IdEntityDic[ordinary.Id].Cost == 4 && copy.IdEntityDic[original.Id].Cost == 4 &&
                copy.IdEntityDic[held.Id].AppliedEnchantments.Single(e => e.Card.AssetId == 78404)
                    .Card.Text.Contains(current ? "(2)" : "(3)"),
                "REV_246 discounts only opponent copies in hand and deck");
    }

    private static void Reincarnate(bool current)
    {
        var game = Start(CardClass.SHAMAN, current: current);
        var p = game.Player1;
        var legendary = Summon(p, "REV_906");
        var target = Summon(p.Opponent, "CS2_182");
        target.Damage = 2;
        var spell = Add(p, "WON_335");
        Core2026Proof.Check(spell.Card.AssetId == 103238 && spell.Card.Text.Contains("non-") == current &&
            !p.Options().Any(t => t.Source?.Id == spell.Id && t.Target?.Id == legendary.Id),
            "WON_335 excludes Legendary targets in both builds");
        PlayEntity(game, p, spell, target);
        var revived = p.Opponent.BoardZone.Interactable.Single();
        Core2026Proof.Check(revived.Card.Id == "CS2_182" && revived.Id != target.Id && revived.Health == 5,
            "WON_335 restores the opponent's minion at full health");
    }

    private static void ZergHero(bool current)
    {
        var game = Start(CardClass.WARLOCK, current: current);
        Play(game, game.Player1, "SC_004");
        foreach (var copy in Fork(game))
        {
            var p = copy.Player1;
            Core2026Proof.Check(p.Hero.Card.AssetId == 112846 && p.HeroClass == CardClass.WARLOCK && p.Hero.Armor == 5 &&
                p.Hero.HeroPower.Card.AssetId == 112847 && p.Opponent.Hero.Damage == 3 &&
                p.BoardZone.CountInteractable(x => x.Card.AssetId == 112834 && x.AttackDamage == 2 && x.Health == 5) == 2,
                "SC_004 retains class, grants armor and summons both Queens");
            Core2026Proof.Check(copy.Process(p.Options().OfType<HeroPowerTask>().Single()) && p.Opponent.Hero.Damage == 8,
                "SC_004hp deals three plus one per friendly Zerg");
            End(copy);
            Core2026Proof.Check(p.HandZone.Count(x => x.Card.AssetId == 113569) == 2, "both Queens generate Larvae");
        }
    }

    private static void DynamicValues()
    {
        var game = Start();
        var p = game.Player1;
        var sire = Add(p, "REV_906");
        for (int i = 0; i < 3; i++) Kill(game, Summon(p, "CS2_120"));
        p.Hero.Damage = 8;
        PlayEntity(game, p, sire);
        Core2026Proof.Check(p.Opponent.Hero.Damage == 6 && p.Hero.Damage == 2, "one completed pair of deaths improves Lifesteal damage");

        game = Start(CardClass.DEATHKNIGHT);
        p = game.Player1;
        Play(game, p, "ETC_210", p.Opponent.Hero);
        Core2026Proof.Check(p.Opponent.Hero.Damage == 6 &&
            p.BoardZone.CountInteractable(x => x.Card.AssetId == 90483 && x.AttackDamage == 2 && x.Health == 2) == 3,
            "ETC_210 starts at six damage and three 2/2 Souls");
    }
}
