using System.Net;
using System.Net.Sockets;

namespace SoloStone.Server.Protocol;

// A single owner pumps messages. No UI, engine or host is needed to validate a player's view.
public sealed class MatchClient : IAsyncDisposable
{
    private readonly IMatchTransport connection;
    private readonly string prefix = Guid.NewGuid().ToString("N");
    private int sequence;
    public HelloAckDto Hello { get; private set; } = null!;
    public MatchReadyDto? Ready { get; private set; }
    public RoomInfoDto? Room { get; private set; }
    public StateSnapshotDto? State { get; private set; }
    public DraftStateDto? Draft { get; private set; }
    public bool PeerOnline { get; private set; } = true;
    public bool Disconnected { get; private set; }
    public bool BoardAttached => subscription != null;
    public event Action<ProtocolEnvelope>? Message;
    private long eventSequence;
    private long batchVersion = -1;
    private bool resuming;
    private BoardSubscription? subscription;

    private MatchClient(IMatchTransport connection) => this.connection = connection;

    public static async Task<MatchClient> ConnectAsync(IPEndPoint endpoint, IReadOnlyList<string> rulesets,
        CancellationToken token, string clientBuild = "solostone-match-lab")
    {
        if (!NetworkScope.IsPrivate(endpoint.Address))
            throw new ArgumentException("Use a test endpoint on loopback or a trusted private LAN.", nameof(endpoint));
        var tcp = new TcpClient(endpoint.AddressFamily);
        try
        {
            await tcp.ConnectAsync(endpoint, token);
            return await NegotiateAsync(new JsonLineConnection(tcp), clientBuild, rulesets, token);
        }
        catch { tcp.Dispose(); throw; }
    }

    public static async Task<MatchClient> NegotiateAsync(IMatchTransport transport, string clientBuild,
        IReadOnlyList<string> rulesets, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(transport);
        try
        {
            if (string.IsNullOrWhiteSpace(clientBuild) || clientBuild.Length > 96 ||
                rulesets is not { Count: >= 1 and <= 16 } || rulesets.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("invalid_hello");
            var client = new MatchClient(transport);
            var id = client.NextId();
            await client.connection.SendAsync(ProtocolJson.Message(ProtocolMessageTypes.Hello,
                new HelloRequestDto(clientBuild, rulesets), id), token);
            var response = await client.ReadAsync(token);
            if (response.Type == ProtocolMessageTypes.Error) throw new InvalidDataException(response.Read<ErrorDto>().Code);
            if (response.RequestId != id || response.Type != ProtocolMessageTypes.HelloAck ||
                response.Read<HelloAckDto>() is not { ProtocolVersion: ProtocolConstants.CurrentVersion } ack ||
                ack.RulesetIds is not { Count: >= 1 and <= 16 } || ack.RulesetIds.Except(rulesets).Any() ||
                ack.RulesetIds.Distinct().Count() != ack.RulesetIds.Count || ack.PlatformRules == null)
                throw new InvalidDataException("invalid_hello_ack");
            client.Hello = ack;
            return client;
        }
        catch { await transport.DisposeAsync(); throw; }
    }

    public async Task AttachBoardAsync(byte[] trustedPublicKey, CancellationToken token)
    {
        // mulligan, turn play and choice prompts all accept a signed projection. The server replays the
        // accepted history into the first frame, so a viewer can resume the live board after reconnecting.
        if (Ready == null || Room?.BoardAvailable != true || State == null ||
            State.Phase is "waiting_for_players" or "finished" || subscription != null)
            throw new InvalidOperationException("board_requires_opening");
        subscription = new BoardSubscription(Ready, trustedPublicKey);
        try
        {
            await SendAsync(ProtocolMessageTypes.AttachBoard, new BoardAttachDto(subscription.Challenge), token);
        }
        catch { subscription = null; throw; }
    }

    public string NextId() => prefix + "-" + Interlocked.Increment(ref sequence);
    public Task SendAsync<T>(string type, T payload, CancellationToken token, string? requestId = null,
        long? expectedVersion = null, string? matchId = null)
    {
        if (Disconnected) throw new IOException("disconnected");
        if (type == ProtocolMessageTypes.ResumeMatch) resuming = true;
        var message = ProtocolJson.Message(type, payload, requestId ?? NextId(), matchId ?? Ready?.MatchId,
            expectedVersion ?? State?.Version ?? 0);
        return connection.SendAsync(message, token);
    }

    public async Task<ProtocolEnvelope> ReadAsync(CancellationToken token)
    {
        try
        {
            var message = await connection.ReceiveAsync(token) ?? throw new EndOfStreamException("connection_closed");
            if (message.ProtocolVersion != ProtocolConstants.CurrentVersion || message.Version < 0)
                throw new InvalidDataException("protocol_version_mismatch");
            if (Hello == null && message.Type is not (ProtocolMessageTypes.HelloAck or ProtocolMessageTypes.Error))
                throw new InvalidDataException("invalid_hello_ack");
            if (Ready != null && message.MatchId != Ready.MatchId) throw new InvalidDataException("wrong_match");
            switch (message.Type)
            {
                case ProtocolMessageTypes.HelloAck when Hello == null: break;
                case ProtocolMessageTypes.Pong: break;
                case ProtocolMessageTypes.Tournament when Ready == null:
                    var competition = message.Read<TournamentView>();
                    if (competition.Rooms is not { Length: <= 64 } || competition.Room?.Seats is { Length: > 4 } ||
                        competition.Panel?.Choices is { Length: > 8192 } || competition.Panel?.Results is { Length: > 256 } ||
                        competition.Slot is < 0 or > 4 || competition.Side is < 0 or > 2)
                        throw new InvalidDataException("invalid_tournament");
                    break;
                case ProtocolMessageTypes.Watch when Ready == null:
                    var watch = message.Read<WatchView>();
                    if (watch.Items is not { Length: <= 100 } || watch.Count < 0 ||
                        watch.Frame is { } f && (f.Index < 0 || f.Index >= watch.Count || f.One?.Public == null ||
                        f.Two?.Public == null || f.Events == null || watch.Current == null))
                        throw new InvalidDataException("invalid_watch");
                    break;
                case ProtocolMessageTypes.ArenaQueue when Ready == null:
                    var q = message.Read<QueueStateDto>();
                    if (q.Mode is not ("standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual" or "") ||
                        q.Status is not ("queued" or "matched" or "expired" or "cancelled" or "policy_changed" or "idle") ||
                        q.Queued != (q.Status == "queued")) throw new InvalidDataException("invalid_queue_state");
                    break;
                case ProtocolMessageTypes.ArenaSummary when Ready == null:
                    var arena = message.Read<ArenaSummaryDto>();
                    if (arena.Available is not { Length: <= 24 } || arena.Available.Any(a => a is not { Length: >= 1 and <= 7 })
                        || arena.Ranks is not { Length: <= 303 } || arena.History is not { Length: <= 60 }
                        || arena.Participants < 0
                        || arena.Unranked is { Length: > 16 } || arena.Placements is { Length: > 8 }
                        || arena.Ranks.Any(r => r == null || !RankedMode(r.Mode) || r.Name is not { Length: >= 1 and <= 32 }
                            || r.Tag is not { Length: <= 16 } || r.Rank < 1 || r.Wins < 0 || r.Losses < 0 || r.Ties < 0
                            || r.Streak < 0 || r.Rating is <= -1_000_000_000 or >= 1_000_000_000
                            || r.RatingDeviation is < 0 or > 350)
                        || arena.History.Any(h => h == null || !KnownMode(h.Mode) || h.Rival is not { Length: >= 1 and <= 32 }
                            || h.Outcome is < -1 or > 1)
                        || (arena.Unranked is { } unranked && unranked.Any(u => u == null || !UnrankedMode(u.Mode)
                            || u.Wins < 0 || u.Losses < 0 || u.Ties < 0 || u.Streak < 0))
                        || (arena.Placements is { } placements && placements.Any(p => p == null || !RankedMode(p.Mode)
                            || p.Required is < 1 or > 100 || p.Games < 0 || p.Games >= p.Required)))
                        throw new InvalidDataException("invalid_arena_summary");
                    break;
                case ProtocolMessageTypes.IdentityNonce when Ready == null:
                case ProtocolMessageTypes.PlayerRoster when Ready == null:
                case ProtocolMessageTypes.LeaveRoster when Ready == null:
                case ProtocolMessageTypes.ChallengeNotice when Ready == null:
                case ProtocolMessageTypes.ChallengeEnded when Ready == null:
                case ProtocolMessageTypes.Lobby when Ready == null:
                case ProtocolMessageTypes.PuzzleView when Ready == null:
                case ProtocolMessageTypes.Decks when Ready == null: break;
                case ProtocolMessageTypes.MatchReady when Ready == null && Hello != null:
                    var info = message.Read<MatchReadyDto>();
                    if (info.Seat is not (1 or 2) || !Guid.TryParse(info.MatchId, out _) || info.MatchId != message.MatchId
                        || info.Version != message.Version || !Hello.RulesetIds.Contains(info.RulesetId)
                        || string.IsNullOrEmpty(info.ResumeToken)) throw new InvalidDataException("invalid_ready");
                    Ready = info;
                    break;
                case ProtocolMessageTypes.RoomInfo when Ready != null:
                    var room = message.Read<RoomInfoDto>();
                    if (room.MatchId != Ready.MatchId || room.RulesetId != Ready.RulesetId || room.Mode != Ready.Mode)
                        throw new InvalidDataException("invalid_room");
                    Room = room;
                    break;
                case ProtocolMessageTypes.BoardFrame when Room?.BoardAvailable == true && subscription != null:
                    subscription.Accept(message.Read<SignedBoardDto>(), message.Version, State);
                    break;
                case ProtocolMessageTypes.PeerStatus when Ready != null:
                    PeerOnline = message.Read<PeerStatusDto>().Connected;
                    break;
                case ProtocolMessageTypes.DraftState when Room != null:
                    var draft = message.Read<DraftStateDto>();
                    if (draft.Revision < (Draft?.Revision ?? 0) || draft.ActiveSeat is < 0 or > 2)
                        throw new InvalidDataException("invalid_draft");
                    Draft = draft;
                    break;
                case ProtocolMessageTypes.EventBatch when Ready != null && State != null:
                    var batch = message.Read<EventBatchDto>();
                    if (batch.Version != message.Version || batch.Version != State.Version + 1
                        || batchVersion >= 0 || batch.Events is not { Count: > 0 }) throw new InvalidDataException("out_of_order_batch");
                    foreach (var e in batch.Events)
                    {
                        if (e.Sequence != ++eventSequence || string.IsNullOrEmpty(e.Kind) || e.Seat is < 0 or > 2)
                            throw new InvalidDataException("invalid_event");
                    }
                    batchVersion = batch.Version;
                    break;
                case ProtocolMessageTypes.StateSnapshot when Room != null:
                    Apply(message.Read<StateSnapshotDto>(), message.Version);
                    break;
                case ProtocolMessageTypes.Error:
                    var error = message.Read<ErrorDto>();
                    if (error.Snapshot != null) Apply(error.Snapshot, message.Version);
                    break;
                default: throw new InvalidDataException("unexpected_message");
            }
            Message?.Invoke(message);
            return message;
        }
        catch { Disconnected = true; throw; }
    }

    private void Apply(StateSnapshotDto snapshot, long version)
    {
        if (snapshot.DeckProof != null && (!snapshot.DeckProof.IsPlayerSafe() || snapshot.DeckProof.Version > version)
            || snapshot.OpeningProofs?.Any(proof => proof == null || !proof.IsPlayerSafe() || proof.Version > version) == true
            || snapshot.RestoredProofs?.Any(proof => proof == null || !proof.IsPlayerSafe() || proof.Version > version) == true
            || !resuming && snapshot.RestoredProofs?.Count > 0)
            throw new InvalidDataException("invalid_player_receipt");
        if (Ready == null || snapshot.MatchId != Ready.MatchId || snapshot.Version != version
            || version < (State?.Version ?? Ready.Version) || snapshot.ActiveSeat is < 0 or > 2
            || snapshot.Phase is not ("waiting_for_players" or "mulligan" or "main_turn" or "choice" or "finished")
            || snapshot.PublicHash is not { Length: 71 } || !snapshot.PublicHash.StartsWith("sha256:", StringComparison.Ordinal)
            || snapshot.LegalActions == null || snapshot.Phase != "waiting_for_players" &&
            (snapshot.PlayerView == null || snapshot.PlayerView.Seat != Ready.Seat ||
             snapshot.PlayerView.Own.Seat != Ready.Seat || snapshot.PlayerView.Opponent.Seat != 3 - Ready.Seat
             || snapshot.PlayerView.Hand.Count != snapshot.PlayerView.Own.HandCount || snapshot.DeckProof?.Digests.Count != 4))
            throw new InvalidDataException("invalid_snapshot");
        if (State?.DeckProof is { } old && snapshot.DeckProof is { } current &&
            (current.Revision < old.Revision || current.Revision > old.Revision + 1 ||
             current.Revision == old.Revision && (current.Version != old.Version || current.Stage != old.Stage ||
             !current.Digests.SequenceEqual(old.Digests)))) throw new InvalidDataException("receipt_changed");
        if (!resuming && (snapshot.EventSequence != eventSequence || batchVersion >= 0 && batchVersion != version))
            throw new InvalidDataException("event_gap");
        resuming = false;
        eventSequence = snapshot.EventSequence;
        batchVersion = -1;
        State = snapshot with { DisplayUntilUtcMs = snapshot.EstimateDeadline(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) };
    }

    // Ladder modes. Ranked rows only carry standard_ranked / wild_ranked; Unranked only non-ranked modes.
    private static bool KnownMode(string? mode) => mode is "standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual" or "classic_casual";
    private static bool RankedMode(string? mode) => mode is "standard_ranked" or "wild_ranked";
    private static bool UnrankedMode(string? mode) => mode is "standard_casual" or "wild_casual" or "classic_casual";

    public ValueTask DisposeAsync()
    {
        Disconnected = true;
        return connection.DisposeAsync();
    }
}
