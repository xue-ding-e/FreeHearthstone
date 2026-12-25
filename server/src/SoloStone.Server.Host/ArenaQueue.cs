using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

// One reservation per authenticated connection. All changes run under the shared
// admission lock, including challenge, pairing, disconnection and policy changes.
internal sealed partial class MatchRegistry
{
    private sealed record Waiter(string Mode, long Order, DateTimeOffset Until);
    private readonly Dictionary<Peer,Waiter> waiting = [];
    private long queueOrder;
    private bool Reserved(Peer peer) => offers.ContainsKey(peer) || waiting.ContainsKey(peer);
    private void SweepQueue(DateTimeOffset now, string? all)
    {
        foreach (var (p, entry) in waiting.Where(k => all != null || k.Value.Until <= now).ToArray())
        {
            waiting.Remove(p);
            p.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(entry.Mode, false, all ?? "expired"));
        }
    }
    private void QueueAction(Peer peer, QueueRequestDto q, string request, DateTimeOffset now)
    {
        if (!peer.SupportsAssignments) throw new MatchException("assignment_not_supported");
        SweepQueue(now, null);
        if (!q.Join)
        {
            if (waiting.Remove(peer, out var left))
                peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(left.Mode, false, "cancelled"), request);
            else peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto("", false, "idle"), request);
            return;
        }
        if (!Accepting) throw new MatchException("admissions_paused");
        if (q.Mode is not ("standard_casual" or "standard_ranked" or "wild_ranked"))
            throw new MatchException("unsupported_mode");
        if (offers.ContainsKey(peer)) throw new MatchException("challenge_pending");
        if (waiting.TryGetValue(peer,out var previous))
        {
            if (previous.Mode != q.Mode) throw new MatchException("player_busy");
            peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(q.Mode, true, "queued"), request);
            return;
        }
        var mode = MatchModeCodec.Parse(q.Mode);
        string ruleset = RulesetIdentity.IdFor(mode);
        if (!peer.Negotiated!.Contains(ruleset)) throw new MatchException("ruleset_mismatch");
        var policy = MatchRoom.EffectivePolicy(mode, null, Platform, catalog);
        if (policy.NeedsDraft()) throw new MatchException("unsupported_mode");
        var target = waiting.Where(kv => kv.Value.Mode == q.Mode && kv.Key.Identity != null &&
                kv.Key.Room == null && !offers.ContainsKey(kv.Key) && kv.Key.Negotiated!.Contains(ruleset))
            .OrderBy(kv => kv.Value.Order).Select(kv => kv.Key).FirstOrDefault();
        if (target == null)
        {
            waiting.Add(peer,new(q.Mode,++queueOrder,now.AddMinutes(3)));
            peer.Send(ProtocolMessageTypes.ArenaQueue,new QueueStateDto(q.Mode,true,"queued"),request);
            return;
        }
        waiting.Remove(target);
        var paired = new QueueStateDto(q.Mode,false,"matched");
        target.Send(ProtocolMessageTypes.ArenaQueue, paired);
        peer.Send(ProtocolMessageTypes.ArenaQueue, paired, request);
        var notice = new ChallengeNoticeDto(Guid.NewGuid().ToString("N"), target.Identity!, peer.Identity!,
            q.Mode,ruleset,policy,now.AddSeconds(90),Assigned:true);
        Register(new Offer(target,peer,null,notice));
    }
}
