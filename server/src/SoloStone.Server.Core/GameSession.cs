using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Core;

public sealed partial class GameSession
{
    private readonly object gate = new();
    private readonly IRuleFactory rules;
    private readonly IMatchLog? log;
    private readonly Dictionary<(int Seat, string Id), string> accepted = [];
    private readonly List<ReplayRecord> history = [];
    private readonly List<GameEventDto> events = [];
    private readonly PlayerSeatSetup first;
    private readonly long seed;
    private readonly byte[] privateProofKey;
    private readonly List<DeckOpening> openings = [];
    public RoomRulesDto RoomRules { get; }
    private MatchHeader? header;
    private IRuleEngine? engine;
    private Frame frame;
    private sealed record Frame(MatchPhase Phase, StateSnapshotDto First, StateSnapshotDto? Second)
    {
        internal StateSnapshotDto At(int seat) => seat switch
        {
            1 => First, 2 when Second != null => Second, _ => throw new MatchException("invalid_seat")
        };
    }

    public GameSession(Guid matchId, MatchMode mode, string rulesetId, long seed, PlayerSeatSetup creator,
        IRuleFactory rules, IMatchLog? log = null, RoomRulesDto? roomRules = null, string? replayKey = null)
    {
        if (matchId == Guid.Empty) throw new MatchException("match_id_required");
        MatchId = matchId;
        Mode = mode;
        this.seed = seed;
        this.rules = rules;
        this.log = log;
        privateProofKey = replayKey == null ? RandomNumberGenerator.GetBytes(32) : Convert.FromHexString(replayKey);
        RoomRules = RoomPolicy.Normalize(roomRules);
        Ruleset = rules.Identity(mode);
        if (Ruleset.RulesetId != rulesetId) throw new MatchException("ruleset_mismatch");
        first = Admit(creator);
        // No mock opening hand: only a fully created game can deal cards.
        frame = new(MatchPhase.WaitingForPlayers, new(MatchId.ToString(), 0, "waiting_for_players",
            0, 0, null, [], Hash(new { MatchId, Mode, Ruleset }), null, 0), null);
    }

    public Guid MatchId { get; }
    public MatchMode Mode { get; }
    public RulesetIdentity Ruleset { get; }
    public MatchPhase Phase { get { lock (gate) return frame.Phase; } }
    public long Version { get { lock (gate) return frame.First.Version; } }

    private PlayerSeatSetup Admit(PlayerSeatSetup setup)
    {
        if (setup == null || !ValidId(setup.PlayerId)) throw new MatchException("invalid_player_id");
        if (string.IsNullOrWhiteSpace(setup.DisplayName) || setup.DisplayName.Length > 32
            || setup.DisplayName.Any(char.IsControl)) throw new MatchException("invalid_display_name");
        if (setup.DeckCardIds == null || setup.DeckCardIds.Count > 40 || setup.Sideboards?.Count > 4
            || setup.Sideboards?.Any(p => !ValidId(p.Key) || p.Value == null || p.Value.Length > 3) == true)
            throw new MatchException("invalid_deck");
        var frozen = setup with
        {
            DeckCardIds = Array.AsReadOnly(setup.DeckCardIds.ToArray()),
            Sideboards = setup.Sideboards?.ToDictionary(p => p.Key, p => p.Value.ToArray(), StringComparer.Ordinal)
        };
        rules.ValidateDeck(Mode, frozen);
        rules.CheckBans(Mode, RoomRules, frozen);
        return frozen;
    }

    public void Join(PlayerSeatSetup player)
    {
        lock (gate)
        {
            if (engine != null) throw new MatchException("match_full");
            var second = Admit(player);
            if (second.PlayerId == first.PlayerId) throw new MatchException("player_already_joined");
            if (RoomRules.Profile != null && RoomRules.Tuning == null) throw new MatchException("unresolved_profile");
            var next = rules.CreateWithRules(Mode, seed, first, second, RoomRules);
            var submitted = new DeckOrder(Submitted(first), Submitted(second));
            var receipts = new List<DeckOpening> { Commit(0, 0, "submitted", submitted) };
            if (next.InitialShuffle != null) receipts.Add(Commit(1, 0, "shuffled", next.InitialShuffle));
            receipts.Add(Commit(receipts.Count, 0, "dealt", next.Order));
            var setup = new MatchHeader(MatchId, Mode, Ruleset, seed, first, second, Convert.ToHexStringLower(privateProofKey),
                receipts.Select(o => o.Proof).ToList().AsReadOnly(), RoomRules, MatchRating.Policy);
            var initial = Project(next, 0, 0, null, receipts[^1].Proof, setup.OpeningProofs);
            log?.Begin(setup);
            openings.AddRange(receipts);
            header = setup;
            engine = next;
            frame = initial;
        }
    }

    private static IReadOnlyList<DeckCard> Submitted(PlayerSeatSetup p)
    {
        var list = p.DeckCardIds.Select((id, index) => new DeckCard(index + 1, id)).ToList();
        if (p.Sideboards != null)
            foreach (var row in p.Sideboards.OrderBy(row => row.Key, StringComparer.Ordinal))
            {
                list.Add(new(-1, row.Key));
                list.AddRange(row.Value.Select((id, i) => new DeckCard(-2 - i, id)));
            }
        return list.AsReadOnly();
    }

    private DeckOpening Commit(long revision, long version, string stage, DeckOrder order) =>
        DeckCommitments.Create(MatchId, Ruleset.RulesetId, revision, version, stage, order, privateProofKey);

    // A reconnect can recover masked rows only. Bound the response even if an unusual game produces many changes.
    public IReadOnlyList<DeckProof> PublicReceiptsAfter(long lastRevision)
    {
        lock (gate)
        {
            if (lastRevision < -1 || lastRevision >= openings.Count) throw new MatchException("invalid_receipt_cursor");
            return openings.Skip((int)(lastRevision + 1)).TakeLast(192).Select(o => o.Proof).ToArray();
        }
    }

    // Offline verification is opt-in, only after a result. This is deliberately absent from the live protocol.
    public IReadOnlyList<DeckOpening> CompletedOpenings()
    {
        lock (gate)
        {
            if (frame.Phase != MatchPhase.Finished) throw new MatchException("match_not_finished");
            return openings.AsReadOnly();
        }
    }

    public static bool ValidId(string? id) => id is { Length: > 0 and <= 96 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    internal string VisiblePortrait(PlayerViewDto player)
    {
        var original = player.Seat==1 ? header!.First : header!.Second;
        return player.Own.Hero.CardId == original.HeroId ? original.PortraitId ?? original.HeroId : player.Own.Hero.CardId;
    }

    public StateSnapshotDto BuildSnapshot(int seat)
    {
        lock (gate) return frame.At(seat);
    }

    public ActionResult ApplyAction(int seat, string? requestId, long expectedVersion, ClientActionDto? action)
    {
        lock (gate) return Apply(seat, requestId, expectedVersion, action, null);
    }

    public ActionResult Disconnect(int seat)
    {
        lock (gate) return Apply(seat, "system-disconnect-" + seat, Version,
            new ClientActionDto { Kind = ClientActionKind.Concede }, "disconnect");
    }

    // Server-only decisions have reserved request ids. Verification replays the
    // recorded decision, without reading wall time or consulting a newer rules file.
    public ActionResult Deadline(int seat, bool keep)
    {
        lock (gate)
        {
            var clock=RoomRules.Tuning?.Clock;
            bool allowed = clock != null && (keep ? frame.Phase==MatchPhase.Mulligan && clock.MulliganSeconds>0 :
                (frame.Phase is MatchPhase.MainTurn or MatchPhase.Choice) && frame.At(seat).ActiveSeat==seat &&
                (clock.TurnSeconds>0 || frame.Phase==MatchPhase.Choice && clock.ChoiceSeconds>0));
            if (!allowed) throw new MatchException("deadline_not_available");
            return Apply(seat, "system-timeout-" + seat + "-" + Version, Version,
                new ClientActionDto { Kind = keep ? ClientActionKind.Mulligan : ClientActionKind.Concede },
                keep ? null : "timeout", automated:true);
        }
    }

    private ActionResult Apply(int seat, string? requestId, long expectedVersion, ClientActionDto? input, string? forcedReason, bool automated = false)
    {
        if (seat != 1 && (seat != 2 || engine == null)) return new(false, false, "invalid_seat", null, []);
        ActionResult Refuse(string code) => new(false, false, code, frame.At(seat), []);
        if (!ValidId(requestId) || !automated && forcedReason == null && requestId!.StartsWith("system-", StringComparison.Ordinal))
            return Refuse("invalid_request_id");
        if (input == null || !Enum.IsDefined(input.Kind) || input.MulliganEntityIds == null
            || input.MulliganEntityIds.Count > 10 || input.Kind != ClientActionKind.Mulligan && input.MulliganEntityIds.Count > 0)
            return Refuse("invalid_action");
        if (engine == null) return Refuse("waiting_for_players");
        var action = input with { MulliganEntityIds = Array.AsReadOnly(input.MulliganEntityIds.Order().ToArray()) };
        var key = (seat, requestId!);
        var signature = Hash(new { expectedVersion, action });
        if (accepted.TryGetValue(key, out string? previous))
            return previous == signature
                ? new(true, true, null, frame.At(seat) with { Duplicate = true }, [])
                : Refuse("request_id_reused");
        if (frame.Phase == MatchPhase.Finished) return Refuse("match_finished");
        long before = frame.First.Version;
        if (expectedVersion != before) return Refuse("stale_version");
        if (!frame.At(seat).LegalActions.Any(action.Matches)) return Refuse("illegal_action");

        RuleStep step;
        Frame projection;
        GameEventDto[] batch;
        ReplayRecord record;
        DeckOpening? changed = null;
        try
        {
            step = engine.Advance(seat, action);
            // Mulligans use a shared version-zero barrier. The first confirmation is journaled separately.
            long after = step.Next.Phase == MatchPhase.Mulligan && action.Kind == ClientActionKind.Mulligan ? before : before + 1;
            string? reason = forcedReason ?? (step.Next.Phase != MatchPhase.Finished ? null
                : action.Kind == ClientActionKind.Concede ? "concede" : "game_over");
            batch = step.Events.Select((e, i) => e with {
                Sequence = events.Count + i + 1, Kind = forcedReason != null && e.Kind == "concede" ? forcedReason : e.Kind
            }).ToArray();
            if (!engine.Order.SameAs(step.Next.Order))
                changed = Commit(openings.Count, after, action.Kind == ClientActionKind.Mulligan ? "mulligan" : "changed", step.Next.Order);
            projection = Project(step.Next, after, events.Count + batch.Length, reason, changed?.Proof ?? openings[^1].Proof);
            record = new(history.Count + 1, seat, requestId!, before, after, action,
                projection.First.PublicHash, reason, step.Next.WinnerSeat, changed?.Proof);
            // Keep timestamps out of deterministic game history and player-visible hashes.
            // Only the authoritative journal receives a clock reading, once at settlement.
            log?.Append(header!, reason == null ? record : record with { SettledUtcMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
        }
        catch (MatchException error) { return Refuse(error.Code); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Refuse("storage_unavailable");
        }
        // No mutation of the current frame, replay, RNG or request cache until the entire step succeeds.
        engine = step.Next;
        if (changed != null) openings.Add(changed);
        frame = projection;
        accepted.Add(key, signature);
        history.Add(record);
        events.AddRange(batch);
        return new(true, false, null, frame.At(seat), batch);
    }

    private Frame Project(IRuleEngine next, long version, long sequence, string? reason, DeckProof proof,
        IReadOnlyList<DeckProof>? initial = null)
    {
        var one = next.View(1);
        var two = next.View(2);
        string phase = JsonNamingPolicy.SnakeCaseLower.ConvertName(next.Phase.ToString());
        var hash = Hash(new { MatchId, Mode, Ruleset, version, phase, next.ActiveSeat, next.Turn, next.WinnerSeat,
            reason, sequence, RoomRules, first = one.Player.Own, second = two.Player.Own });
        StateSnapshotDto For(RuleView view) => new(MatchId.ToString(), version, phase, next.ActiveSeat, next.Turn,
            view.Player, view.Actions, hash, next.WinnerSeat, sequence, reason, DeckProof: proof, OpeningProofs: initial);
        return new(next.Phase, For(one), For(two));
    }

    private static string Hash<T>(T obj) => "sha256:" + Convert.ToHexStringLower(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(obj, ProtocolJson.Options)));

    public IReadOnlyList<GameEventDto> EventsSince(long sequence)
    {
        lock (gate) return events.Where(row => row.Sequence > sequence).ToArray();
    }

    public string ExportReplayJsonl(int viewerSeat)
    {
        lock (gate)
        {
            frame.At(viewerSeat);
            return string.Join("\n", history.Select(row => JsonSerializer.Serialize(new
            {
                row.Seq, row.Seat, row.VersionBefore, row.VersionAfter, row.PublicHash, row.EndReason,
                row.WinnerSeat, Ruleset.RulesetId, action = row.Seat == viewerSeat ? row.Action : null
            }, ProtocolJson.Options)));
        }
    }
}
