using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static DragonsProof;

internal static class CompleteBattlecryProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, message);

    [GroupProof("complete-battlecry")]
    internal static void Run()
    {
        foreach (var (id, dbf, cost, attack, health) in new[]
        {
            ("AT_012", 2551, 5, 5, 5), ("AT_018", 2556, 7, 5, 4), ("AT_049", 2615, 5, 3, 6),
            ("GVG_123", 2249, 3, 3, 4), ("ULD_309", 53343, 3, 3, 3), ("UNG_846", 41927, 2, 2, 2)
        })
        {
            var card = Cards.FromId(id);
            Check(card.AssetId == dbf && card.Implemented && card.Cost == cost && card.ATK == attack &&
                card.Health == health && card[GameTag.BATTLECRY] == 1 && card.Power?.PowerTask != null,
                id + " 258741 Battlecry and stats");
            foreach (var alias in ConstructedIds.All.Where(a => a.Equivalent && a.TargetDbf == dbf))
            {
                var printing = ConstructedIds.DeckPrinting(alias.Dbf);
                Check(printing?.Id == alias.Id && printing.IsSameCardAs(card) && printing.Power == card.Power &&
                    printing[GameTag.BATTLECRY] == 1 && printing.Cost == cost && printing.ATK == attack &&
                    printing.Health == health, alias.Id + " inherits the Battlecry and stats");
            }
        }
        Inspire();
        Mechs();
        Tempest();
        Discover();
        Raptors();
        HistoricalReplay();
        Console.WriteLine("PASS 258741 AT_012 AT_018 AT_049 GVG_123 UNG_846 ULD_309 TRL_254 and historical timing");
    }

    private static void Inspire()
    {
        var g = NewGame(CardClass.PRIEST);
        var p = g.Player1;
        Play(g, AddToHand(p, "AT_012"));
        Check(p.Hero.Damage == 4 && p.Opponent.Hero.Damage == 4, "AT_012 hits both heroes on play");
        Check(g.Process(HeroPowerTask.Any(p, p.Hero)) && p.Hero.Damage == 6 && p.Opponent.Hero.Damage == 8,
            "AT_012 Inspire still resolves after the heal");

        g = NewGame(CardClass.PRIEST);
        p = g.Player1;
        var priest = AddToHand(p, "AT_018");
        Play(g, priest);
        var first = p.BoardZone.Single(m => m != priest);
        Check(first.Card.Rarity == Rarity.LEGENDARY && g.Process(HeroPowerTask.Any(p, p.Hero)) &&
            p.BoardZone.Single(m => m != priest && m != first).Card.Rarity == Rarity.LEGENDARY,
            "AT_018 summons separate Legendaries on play and Inspire");
        g = NewGame(CardClass.PRIEST);
        p = g.Player1;
        for (int i = 0; i < 6; ++i) Summon(p, "CS2_182");
        var rng = g.Random.CaptureState();
        Play(g, AddToHand(p, "AT_018"));
        Check(p.BoardZone.IsFull && g.Random.CaptureState().Equals(rng), "AT_018 no roll in the last slot");

        g = NewGame(CardClass.SHAMAN);
        p = g.Player1;
        var own = Summon(p, "CS2_050");
        var enemy = Summon(p.Opponent, "CS2_050");
        var other = Summon(p, "CS2_182");
        Play(g, AddToHand(p, "AT_049"));
        Check(own.AttackDamage == 3 && enemy.AttackDamage == 1 && other.AttackDamage == 4, "AT_049 friendly Totems only");
        Check(g.Process(HeroPowerTask.Any(p)) && own.AttackDamage == 5 && enemy.AttackDamage == 1,
            "AT_049 Inspire stacks with its Battlecry");
    }

    private static void Mechs()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Summon(p.Opponent, "GVG_123");
        var sleeper = Summon(p, "GVG_123");
        sleeper[GameTag.DORMANT] = 1;
        Play(g, AddToHand(p, "GVG_123"));
        Check(p.HandZone.IsEmpty, "GVG_123 ignores self, enemy and dormant Mechs");
        Play(g, AddToHand(p, "GVG_123"));
        var fire = p.HandZone.Single().Card;
        Check(fire.Type == CardType.SPELL && fire[GameTag.SPELL_SCHOOL] == 2 && fire.Implemented,
            "GVG_123 another active Mech grants one Fire spell");
        VerifyCloneAndSnapshot(g, "GVG_123");
    }

    private static void Tempest()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        var body = (Minion)AddToHand(p, "UNG_846");
        Play(g, body);
        var spell = p.HandZone.Single();
        Check(!body.HasDeathrattle && body.Card[GameTag.DEATHRATTLE] == 0 && spell is Spell &&
            CardClassRules.IsClassCard(spell.Card, CardClass.MAGE), "UNG_846 Mage spell on play");
        Core2026Proof.Kill(g, body);
        Core2026Proof.Kill(g, Summon(p, "UNG_846"));
        Check(p.HandZone.Single() == spell, "UNG_846 neither death nor summon grants another spell");
    }

    private static void Discover()
    {
        var g = NewGame(CardClass.MAGE);
        var p = g.Player1;
        Play(g, AddToHand(p, "ULD_309"));
        var choices = p.Choice.Choices;
        Check(choices.Count == 3 && choices.Select(i => g.IdEntityDic[i].Card.Identity).Distinct().Count() == 3,
            "ULD_309 opens three distinct options");
        int selected = choices.First(i => g.IdEntityDic[i].Card.Cost > 0);
        foreach (var game in new[] { g, g.CloneExact(history: true), Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools) })
        {
            var owner = game.Player1;
            CoreCostProof.Answer(game, selected);
            var picked = owner.HandZone.Single();
            Check(picked.Id == selected && picked.Cost == picked.Card.Cost - 1 &&
                picked.AppliedEnchantments.Count(e => e.Card.AssetId == 53344) == 1 &&
                game.HistoryFacts.Query.Discoveries().Count() == 1, "ULD_309 discounts the selected entity exactly once");
            Play(game, AddToHand(owner, "ULD_209"));
            int other = owner.Choice.Choices.First(i => game.IdEntityDic[i].Card.Id != "ULD_209t");
            CoreCostProof.Answer(game, other);
            var later = owner.HandZone.Single(x => x.Id == other);
            Check(later.Cost == later.Card.Cost && game.HistoryFacts.Query.Discoveries().Count() == 2,
                "ULD_309 does not discount a later Discover");
        }
    }

    private static void Raptors()
    {
        var g = NewGame(CardClass.DRUID);
        var p = g.Player1;
        var spell = AddToHand(p, "TRL_254");
        Check(spell.Card.AssetId == 50042 && spell.ChooseOnePlayables[1].Card.AssetId == 49997, "TRL_254 second option");
        Play(g, spell, chooseOneIndex: 2);
        Check(p.BoardZone.Count == 2 && p.BoardZone.Interactable.All(m => m.Card.Id == "TRL_254t" &&
            m.Card.AssetId == 51109 && m.AttackDamage == 3 && m.Health == 2 && m.IsRace(Race.BEAST)),
            "TRL_254b summons two 3/2 Raptors");
        var raptor = p.BoardZone.First();
        Play(g, AddToHand(p, "TRL_254"), raptor, 1);
        Check(raptor.HasTaunt && raptor.AttackDamage == 5 && raptor.Health == 6 && p.BoardZone.Count == 2,
            "TRL_254a still gives +2/+4 and Taunt");
        VerifyCloneAndSnapshot(g, "TRL_254");
    }

    private static void HistoricalReplay()
    {
        var g = QuestLifecycleProof.Fixture();
        var p = g.Player1;
        var old = (Minion)Core2026Proof.Play(g, p, "AT_012");
        Check(old.Card.Cost == 4 && old.Health == 4 && p.Hero.Damage == 0 && p.Opponent.Hero.Damage == 0,
            "historical AT_012 is Inspire only");
        var tempest = (Minion)Core2026Proof.Play(g, p, "UNG_846");
        Check(tempest.HasDeathrattle && tempest.Health == 1 && p.HandZone.IsEmpty, "historical UNG_846 waits for death");
        Core2026Proof.Kill(g, tempest);
        Check(p.HandZone.Single() is Spell, "historical UNG_846 death grants its reward");
        var archaeologist = Core2026Proof.Play(g, p, "ULD_309");
        Check(p.Choice == null && archaeologist.Card.Cost == 2, "historical ULD_309 has no Battlecry");
        VerifyCloneAndSnapshot(g, "historical Battlecry and Deathrattle timing");
        foreach (var game in new[] { g, Game.LoadSnapshotWithPools(g.SaveSnapshot(), g.OfflinePools) })
        {
            var owner = game.Player1;
            Core2026Proof.Play(game, owner, "ULD_209");
            int pick = owner.Choice.Choices.First(i => game.IdEntityDic[i].Card.Id != "ULD_209t");
            CoreCostProof.Answer(game, pick);
            var chosen = owner.HandZone.Single(c => c.Id == pick);
            Check(chosen.AppliedEnchantments?.Any(e => e.Card.AssetId == 53344) == true &&
                chosen.Cost == Math.Max(0, chosen.Card.Cost - 1), "historical ULD_309 discounts other Discovers");
        }
    }
}
