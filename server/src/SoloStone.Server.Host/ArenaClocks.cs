using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

// A turn budget is never replenished by playing a card, requesting a snapshot,
// reading an opponent frame, or reconnecting. Entering a choice may shorten it.
public sealed class ArenaClocks
{
    private readonly TimeProvider provider;
    private readonly long origin;
    private readonly DateTimeOffset epoch;
    public ArenaClocks(TimeProvider? clock = null)
    {
        provider = clock ?? TimeProvider.System;
        origin = provider.GetTimestamp();
        epoch = provider.GetUtcNow();
    }
    // Adjusting Windows wall time during a match must not add or subtract play time.
    public DateTimeOffset Now => epoch + provider.GetElapsedTime(origin,provider.GetTimestamp());
    private int turn=-1;
    private long choice=-1;
    private DateTimeOffset? turnDue, choiceDue, opening;
    public DateTimeOffset? Due { get; private set; }
    private static DateTimeOffset? End(DateTimeOffset now,int duration) => duration>0? now.AddSeconds(duration):null;
    public void Observe(StateSnapshotDto state,ActionClock limits,DateTimeOffset now)
    {
        if (state.Phase is "waiting_for_players" or "finished") { Due=null;return; }
        if (state.Phase=="mulligan")
        {
            opening ??= End(now,limits.MulliganSeconds);
            Due=opening;
            return;
        }
        if (state.Turn!=turn)
        {
            turn=state.Turn;
            turnDue=End(now,limits.TurnSeconds);
            choice=-1;
        }
        if (state.Phase=="choice")
        {
            if (choice!=state.Version)
            {
                choice=state.Version;
                choiceDue=End(now,limits.ChoiceSeconds);
            }
        }
        else { choice=-1;choiceDue=null; }
        Due=turnDue==null||choiceDue!=null&&choiceDue<turnDue?choiceDue:turnDue;
    }
}

internal sealed partial class MatchRoom
{
    private readonly ArenaClocks clocks=new();
    private bool SettleDeadline(DateTimeOffset now)
    {
        if (game==null||game.Phase==MatchPhase.Finished||clocks.Due is not { } deadline||now<deadline)return false;
        if (game.Phase==MatchPhase.Mulligan)
        {
            // Expire the simultaneous barrier together. Never select a loser by loop order.
            for(int who=1;who<=2 && game.Phase==MatchPhase.Mulligan;who++)
            {
                if(!game.BuildSnapshot(who).LegalActions.Any(o=>o.Kind==ClientActionKind.Mulligan))continue;
                var kept=game.Deadline(who,true);
                if(!kept.Accepted||kept.Duplicate){Close("settlement_failed");return true;}
                Broadcast(null,null,kept);
                Present(who,new ClientActionDto{Kind=ClientActionKind.Mulligan});
            }
            return true;
        }
        int actor=game.BuildSnapshot(1).ActiveSeat;
        if(actor is not (1 or 2))return false;
        var outcome=game.Deadline(actor,false);
        if(!outcome.Accepted||outcome.Duplicate){Close("settlement_failed");return true;}
        Broadcast(null,null,outcome);
        Present(actor,new ClientActionDto { Kind=ClientActionKind.Concede });
        return true;
    }
}
