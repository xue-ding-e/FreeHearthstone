using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Host;

// Pure quick-match window helpers (rating points / seconds). Internal so the integration suite can
// unit-check the formulas directly. See docs/handbook/MATCHMAKING.md.
internal static class QueueWindows
{
    public const double MinBaseWindow = 80.0;
    public const double MaxBaseWindow = 450.0;
    public const double MaxWindow = 700.0;
    public const double WaitGrowthPerSecond = 12.0;
    // A provisional player may only be paired with a placed player after waiting at least this long.
    public const double PlacementFallbackSeconds = 8.0;

    // BaseWindow(rd) = clamp(1.25 * rd, 80, 450).
    public static double BaseWindow(double deviation) => Math.Clamp(1.25 * deviation, MinBaseWindow, MaxBaseWindow);

    // WindowAt(rd, waitedSeconds) = min(700, BaseWindow(rd) + 12 * waitedSeconds).
    public static double WindowAt(double deviation, double waitedSeconds) =>
        Math.Min(MaxWindow, BaseWindow(deviation) + WaitGrowthPerSecond * Math.Max(0.0, waitedSeconds));

    // Both players' searches must accept the other: gap <= min(WindowAt(a), WindowAt(b)).
    // Normal pairs (two provisional or two placed) follow the window only; a mixed provisional/placed
    // pair is additionally gated on the provisional player's own wait reaching 8 seconds.
    public static bool Accepts(QueueCandidate a, QueueCandidate b)
    {
        double gap = Math.Abs(a.Rating - b.Rating);
        if (!(gap <= Math.Min(WindowAt(a.Deviation, a.WaitedSeconds), WindowAt(b.Deviation, b.WaitedSeconds)))) return false;
        if (a.Provisional != b.Provisional)
        {
            var provisional = a.Provisional ? a : b;
            if (provisional.WaitedSeconds < PlacementFallbackSeconds) return false;
        }
        return true;
    }
}

// Snapshot of one waiting player at a given instant; the waiter's immutable state plus waited time.
internal readonly record struct QueueCandidate(double Rating, double Deviation, bool Provisional, double WaitedSeconds, long Order);

// One reservation per authenticated connection. All changes run under the shared
// admission lock, including challenge, pairing, disconnection and policy changes.
//
// Quick-match pairing is MMR proximity with wait-time widening:
//   gap = |ratingA - ratingB| <= min(WindowAt(a), WindowAt(b))
// Among eligible candidates the smallest rating gap wins; ties go to the earliest queue Order.
// The same rules apply to every queue mode; each casual format uses its own hidden rating pool taken
// from ArenaIndex.MatchRating at join time, never ranked MMR. There is no rank/tier matching.
internal sealed partial class MatchRegistry
{
    // JoinedAt/Until are wall-clock instants; Rating/Deviation/Provisional are the persistent
    // per-mode pool snapshot at join time (Games is kept as debug/observability data only).
    private sealed record Waiter(string Mode, long Order, DateTimeOffset JoinedAt, DateTimeOffset Until,
        double Rating, double Deviation, bool Provisional, int Games);
    private readonly Dictionary<Peer,Waiter> waiting = [];
    private long queueOrder;
    private bool Reserved(Peer peer) => offers.ContainsKey(peer) || waiting.ContainsKey(peer) || Enrolled(peer);

    private static QueueCandidate Candidate(Waiter waiter, DateTimeOffset now) =>
        new(waiter.Rating, waiter.Deviation, waiter.Provisional, Math.Max(0.0, (now - waiter.JoinedAt).TotalSeconds), waiter.Order);

    // Removes expired waiters, or every waiter with the given policy-change reason.
    private void ExpireWaiters(DateTimeOffset now, string? all)
    {
        foreach (var (p, entry) in waiting.Where(k => all != null || k.Value.Until <= now).ToArray())
        {
            waiting.Remove(p);
            p.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(entry.Mode, false, all ?? "expired"));
        }
    }

    // Periodic sweep / join-time sweep: expire first, then reconcile waiting pairs so wait-window
    // widening and the 8 second provisional/placed fallback happen without a third join.
    // Never pairs while admissions are paused; a later sweep after resume can pair remaining waiters.
    private void SweepQueue(DateTimeOffset now, string? all)
    {
        ExpireWaiters(now, all);
        if (all != null || !Accepting) return;
        ReconcileQueue(now);
    }

    // Pairs waiting players until no acceptable pair remains. Deterministic: the earliest-Order
    // waiter that has any eligible candidate pairs with its best candidate (smallest gap, then
    // earliest Order); repeat. Runs under the admission lock, so no offer can race or double-pair.
    private void ReconcileQueue(DateTimeOffset now)
    {
        if (!Accepting || waiting.Count < 2) return;
        while (true)
        {
            bool paired = false;
            foreach (var peer in waiting.OrderBy(kv => kv.Value.Order).Select(kv => kv.Key).ToArray())
            {
                if (!waiting.TryGetValue(peer, out var waiter)) continue;
                if (FindCandidate(peer, waiter, now) is not { } match) continue;
                waiting.Remove(peer);
                waiting.Remove(match.Peer);
                // Keep the same orientation as a join-time pair: the earlier-ordered waiter is the
                // offer sender, the candidate found for it is the receiver.
                SendPair(peer, waiter, match.Peer, match.Waiter, now, receiverRequest: null);
                paired = true;
                break;
            }
            if (!paired) return;
        }
    }

    // Best eligible candidate for `waiter` among the currently waiting peers: same mode, different
    // identity, not reserved/offered, compatible ruleset, both windows accept, and placement rule.
    private (Peer Peer, Waiter Waiter)? FindCandidate(Peer peer, Waiter waiter, DateTimeOffset now)
    {
        if (peer.Identity == null) return null;
        string ruleset = Ruleset(waiter.Mode);
        if (ruleset.Length == 0) return null;
        var mine = Candidate(waiter, now);
        (Peer Peer, Waiter Waiter)? best = null;
        double bestGap = double.PositiveInfinity;
        long bestOrder = long.MaxValue;
        foreach (var (other, candidate) in waiting)
        {
            if (other == peer || candidate.Mode != waiter.Mode) continue;
            if (other.Identity == null || other.Identity.Id == peer.Identity.Id) continue;
            if (other.Room != null || offers.ContainsKey(other) || other.Negotiated?.Contains(ruleset) != true) continue;
            if (!QueueWindows.Accepts(mine, Candidate(candidate, now))) continue;
            double gap = Math.Abs(waiter.Rating - candidate.Rating);
            if (best == null || gap < bestGap || gap == bestGap && candidate.Order < bestOrder)
            {
                best = (other, candidate);
                bestGap = gap;
                bestOrder = candidate.Order;
            }
        }
        return best;
    }

    private static string Ruleset(string mode) => mode switch
    {
        "standard_casual" or "standard_ranked" => RulesetIdentity.Standard,
        "wild_ranked" or "wild_casual" => RulesetIdentity.Wild,
        _ => ""
    };

    // The first peer is the earlier-ordered waiter (sender of the assigned offer, unsolicited
    // "matched" queue state); the second is the newly arriving peer, whose "matched" response
    // carries its request id. Both then receive the same assigned ChallengeNotice via Register.
    private void SendPair(Peer sender, Waiter senderWaiter, Peer receiver, Waiter receiverWaiter,
        DateTimeOffset now, string? receiverRequest)
    {
        var mode = MatchModeCodec.Parse(senderWaiter.Mode);
        string ruleset = RulesetIdentity.IdFor(mode);
        var policy = MatchRoom.EffectivePolicy(mode, null, Platform, catalog);
        var paired = new QueueStateDto(senderWaiter.Mode, false, "matched");
        sender.Send(ProtocolMessageTypes.ArenaQueue, paired);
        receiver.Send(ProtocolMessageTypes.ArenaQueue, paired, receiverRequest);
        var notice = new ChallengeNoticeDto(Guid.NewGuid().ToString("N"), sender.Identity!, receiver.Identity!,
            senderWaiter.Mode, ruleset, policy, now.AddSeconds(90), Assigned: true);
        Register(new Offer(sender, receiver, null, notice));
    }

    private void QueueAction(Peer peer, QueueRequestDto q, string request, DateTimeOffset now)
    {
        if (!peer.SupportsAssignments) throw new MatchException("assignment_not_supported");
        if (!q.Join)
        {
            // Cancel only: expire stale waiters, but never let reconciliation pair the caller who
            // is leaving. Disconnect and policy changes remove waiters in their own paths too.
            ExpireWaiters(now, null);
            if (waiting.Remove(peer, out var left))
                peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(left.Mode, false, "cancelled"), request);
            else peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto("", false, "idle"), request);
            return;
        }
        SweepQueue(now, null);
        if (!Accepting) throw new MatchException("admissions_paused");
        if (q.Mode is not ("standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual"))
            throw new MatchException("unsupported_mode");
        if (offers.ContainsKey(peer) || Enrolled(peer)) throw new MatchException("challenge_pending");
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
        // Snapshot the persistent rating for this queue's own mode pool at join time. Ranked modes
        // read their ranked ladder MMR; standard_casual reads its own hidden casual pool. Never cross.
        var rating = arena.MatchRating(q.Mode, peer.Identity!.Id);
        var waiter = new Waiter(q.Mode, ++queueOrder, now, now.AddMinutes(3), rating.Rating, rating.RatingDeviation,
            rating.Provisional, rating.Games);
        waiting.Add(peer, waiter);
        if (FindCandidate(peer, waiter, now) is { } match)
        {
            waiting.Remove(peer);
            waiting.Remove(match.Peer);
            SendPair(match.Peer, match.Waiter, peer, waiter, now, request);
            return;
        }
        peer.Send(ProtocolMessageTypes.ArenaQueue, new QueueStateDto(q.Mode, true, "queued"), request);
    }
}
