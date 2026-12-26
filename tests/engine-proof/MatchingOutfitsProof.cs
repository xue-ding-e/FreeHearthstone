using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using static Core2026Proof;

internal static class MatchingOutfitsProof
{
    [GroupProof("vac-324-restore")]
    internal static void Run()
    {
        Verify(enemy: true);
        Verify(enemy: false);
        Verify(enemy: true, full: true);
        Console.WriteLine("PASS VAC_324 target selection, transform history, copy ownership and snapshot restore");
    }

    private static void Verify(bool enemy, bool full = false)
    {
        var game = ConstructedPrintingsProof.Start(CardClass.SHAMAN, seed: 777);
        var caster = game.Player1;
        var targetOwner = enemy ? game.Player2 : caster;
        Summon(targetOwner, "CS2_120");
        var target = Summon(targetOwner, "CS2_182");
        Summon(targetOwner.Opponent, "CS2_120");
        Summon(targetOwner.Opponent, "CS2_182");
        if (full)
            while (!caster.BoardZone.IsFull) Summon(caster, "CS2_120");
        var spell = Add(caster, "VAC_324");
        var opposite = targetOwner.Opponent.BoardZone.Select(m => m.Id).ToArray();
        int position = target.ZonePosition;
        int expectedCopies = full ? 0 : 1;
        int expectedCount = caster.BoardZone.Count + expectedCopies;
        var before = game.HistoryFacts.Query.Summons().Single(f => f.EntityId == target.Id);

        PlayEntity(game, caster, spell, target);
        foreach (var state in new[] { game, game.CloneExact(history: true), Game.LoadSnapshot(game.SaveSnapshot()) })
        {
            var player = state.Player1;
            var owner = enemy ? state.Player2 : player;
            var body = owner.BoardZone[position];
            var history = state.HistoryFacts.Query;
            var form = history.FormChanges().Single();
            var action = history.PlayerActions().Single(f => f.SourceId == spell.Id);
            Core2026Proof.Check(state.UsesCurrentPrintings && state.HistoryFacts.EvidenceValid &&
                action.TargetId == target.Id && player.Choice == null && state.Player2.Choice == null,
                "VAC_324 resolves the selected target without a pending choice");
            Core2026Proof.Check(state.IdEntityDic[spell.Id].Card.Id == "VAC_324" && state.IdEntityDic[spell.Id].Card.AssetId == 106535 &&
                form.OldDefinition.ReadDefinition().Id == "CS2_182" && form.OldDefinition.DbfId == 90,
                "VAC_324 preserves spell and target printings");
            Core2026Proof.Check(form.OldEntityId == target.Id && form.OldIncarnation == before.Incarnation &&
                form.ControllerId == owner.Id && form.NewEntityId == body.Id && body.Controller == owner &&
                form.NewIncarnation != before.Incarnation && body.Id != target.Id &&
                body.Card.Cost == 5 && form.NewDefinition.DbfId == body.Card.AssetId &&
                form.SourceControllerId == player.Id && form.SourceId == spell.Id &&
                history.Casts().Any(f => f.EntityId == spell.Id && f.CastId == form.CastId),
                "VAC_324 replaces the chosen body on its controller's board and links the caster");
            Core2026Proof.Check(state.IdEntityDic[target.Id].Zone == owner.SetasideZone && state.Player2.BoardZone.Count == 2 &&
                owner.Opponent.BoardZone.Take(opposite.Length).Select(m => m.Id).SequenceEqual(opposite),
                "VAC_324 leaves the opposite slots intact");
            var summons = history.Summons().Where(f => f.Sequence > form.Sequence).ToArray();
            Core2026Proof.Check(player.BoardZone.Count == expectedCount && summons.Length == expectedCopies,
                "VAC_324 summons only when the caster has space");
            if (full) continue;
            var copy = player.BoardZone.Last();
            Core2026Proof.Check(copy.Id != body.Id && copy.Controller == player && summons.Single().EntityId == copy.Id &&
                copy.Card.Id == body.Card.Id && copy.Card.AssetId == body.Card.AssetId,
                "VAC_324 summons a separate copy of the exact transformed printing for the caster");
        }
    }
}
