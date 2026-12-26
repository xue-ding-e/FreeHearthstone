using System.Net;
using System.Security.Cryptography;
using SoloStone.MatchLab;
using SoloStone.LocalPlay;
using System.Collections.Concurrent;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

// Rejoin after a crash/freeze/F10 miss: the resumed seat re-attaches its signed board in the
// middle of a match (not only during mulligan) and receives a fresh replay stream for the same
// match, then continues receiving frames for later actions. A finished room stays resumable for
// the reconnect window so a game that died on the result screen reopens the confirmed outcome.
internal static class RejoinChecks
{
    private sealed class Commands : TextReader
    {
        private readonly BlockingCollection<string> queue = new();
        internal void Send(string value) => queue.Add(value);
        internal void ClosePipe() => queue.CompleteAdding();
        public override string? ReadLine() => queue.TryTake(out var result, Timeout.Infinite) ? result : null;
    }

    private sealed class Replies : StringWriter
    {
        private readonly System.Threading.Channels.Channel<string> replies =
            System.Threading.Channels.Channel.CreateUnbounded<string>();
        public override Task WriteLineAsync(string? value) => replies.Writer.WriteAsync(value!).AsTask();
        internal ValueTask<string> Ready(CancellationToken token) => replies.Reader.ReadAsync(token);
    }
    // A deterministic projection backed by the real rule engine for the actions exercised here
    // (mulligan, end turn, concede). Each viewer replays the accepted history from the opening, as
    // the native projection does, and returns one valid packet per frame.
    private sealed class ReplayBoard(IRuleEngine opening) : IBoardProjection
    {
        private IRuleEngine engine = opening;
        private int packets;
        public void Apply(int who, ClientActionDto action, BoardInputDto? localInput = null) =>
            engine = engine.Advance(who, action).Next;
        public ClientActionDto Resolve(BoardInputDto input) => input.Kind == "concede"
            ? new ClientActionDto { Kind = ClientActionKind.Concede }
            : throw new MatchException("illegal_board_input");
        public BoardPacketDto[] TakePackets() => [new(19, new byte[] { (byte)(packets++ % 251 + 1) })];
        public DeckOrder Order => engine.Order;
        public int? Winner => engine.WinnerSeat;
        public int Turn => engine.Turn;
        public (MatchPhase Phase, int ActiveSeat) Decision => (engine.Phase, engine.ActiveSeat);
    }

    private sealed class ReplayBoardFactory : IBoardFactory, IDisposable
    {
        private readonly RulesetCatalog catalog = new();
        private readonly ECDsa signing = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        private readonly object gate = new();
        public byte[] PublicKey => signing.ExportSubjectPublicKeyInfo();
        public IBoardProjection Create(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two, int local) =>
            CreateWithRules(mode, seed, one, two, local, new RoomRulesDto());
        public IBoardProjection CreateWithRules(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two,
            int local, RoomRulesDto rules) => new ReplayBoard(catalog.CreateWithRules(mode, seed,
                RulesetCatalog.NormalizeSeat(one), RulesetCatalog.NormalizeSeat(two), rules));
        public SignedBoardDto Sign(BoardFrameDto frame)
        {
            if (!BoardContract.Valid(frame)) throw new InvalidDataException("invalid_board_frame");
            lock (gate) return new(frame, signing.SignData(BoardContract.Encode(frame), HashAlgorithmName.SHA256));
        }
        public void Dispose() => signing.Dispose();
    }

    internal static async Task Run()
    {
        Check(MatchRoom.Retention(false, 240) == TimeSpan.FromHours(1) &&
            MatchRoom.Retention(true, 240) == TimeSpan.FromMinutes(8) &&
            MatchRoom.Retention(true, 3) == TimeSpan.FromMinutes(2), "live room retention must outlast a cold reconnect");
        using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var ct = cancel.Token;
        var journal = Directory.CreateTempSubdirectory("rejoin-room-");
        using var boards = new ReplayBoardFactory();
        using var credentials = new PeerAdmission(boards.PublicKey);
        using var host = new GameServer(new(IPAddress.Loopback, 0, journal.FullName, ReconnectSeconds: 3), boards, credentials);
        using var initialGame = new CancellationTokenSource();
        using var replacementGame = new CancellationTokenSource();
        using var commands = new Commands();
        using var replies = new Replies();
        var run = PeerRoomLifetime.Serve(host, credentials, request => request switch
        {
            "initial" => initialGame.Token,
            "replacement" when initialGame.IsCancellationRequested => replacementGame.Token,
            _ => null
        }, commands, replies, TimeSpan.FromSeconds(3), ct);
        commands.Send("initial");
        try
        {
            var startup = await replies.Ready(ct);
            var codes = startup.Split('\t');
            Check(codes.Length == 3 && codes[0] == "ready" && codes[1] != codes[2], "private room handoff");
            var endpoint = host.LocalEndpoint;
            async Task<MatchClient> Connect(bool local = false)
            {
                return await DirectInvite.Parse(codes[local ? 1 : 2]).Connect(endpoint, host.Rulesets, ct, "rejoin-check");
            }
            async Task<ProtocolEnvelope> Until(MatchClient client, string type)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                while (true)
                {
                    var env = await client.ReadAsync(timeout.Token);
                    if (env.Type == type) return env;
                    if (env.Type == Error) throw new InvalidDataException("error " + env.Read<ErrorDto>().Code);
                    if (env.Type is not (EventBatch or StateSnapshot or RoomInfo or PeerStatus or MatchReady or BoardFrame))
                        throw new InvalidDataException("unexpected " + env.Type);
                }
            }
            async Task<SignedBoardDto> Frame(MatchClient client)
            {
                var signed = (await Until(client, BoardFrame)).Read<SignedBoardDto>();
                Check(BoardContract.Verify(signed, boards.PublicKey), "signed board frame verifies");
                return signed;
            }
            async Task<SignedBoardDto> Attach(MatchClient client)
            {
                await client.AttachBoardAsync(boards.PublicKey, ct);
                return await Frame(client);
            }
            // One accepted action: both seats see the event/snapshot first and then their next frame.
            async Task<(SignedBoardDto Actor, SignedBoardDto Other)> Act(MatchClient actor, MatchClient other, ClientActionDto action)
            {
                await actor.SendAsync(ProtocolMessageTypes.Action, action, ct);
                await Until(actor, StateSnapshot);
                await Until(other, StateSnapshot);
                return (await Frame(actor), await Frame(other));
            }
            async Task<MatchClient> Resume(string matchId, string token, MatchClient observer, bool local = false)
            {
                for (int i=0; i<100 && host.ConnectionCount>1; i++) await Task.Delay(10,ct);
                var fresh = await Connect(local);
                await fresh.SendAsync(ResumeMatch, new ResumeMatchRequestDto(token, -1), ct, matchId: matchId);
                var ready = (await Until(fresh, MatchReady)).Read<MatchReadyDto>();
                Check(ready.MatchId == matchId, "resumed into the same match");
                await Until(fresh, RoomInfo);
                await Until(fresh, StateSnapshot);
                var back = (await Until(observer, PeerStatus)).Read<PeerStatusDto>();
                Check(back.Connected, "the connected seat sees the resumed peer");
                return fresh;
            }

            await using var one = await Connect(local: true);
            await using var two = await Connect();
            await one.SendAsync(Decks, new DeckListRequestDto("standard_casual"), ct);
            var decks = (await Until(one, Decks)).Read<DeckListDto>().Decks;
            var firstDeck = decks[0];
            var secondDeck = decks[1];
            await one.SendAsync(CreateMatch, new CreateMatchRequestDto("standard_casual", "rejoin-a", "A",
                firstDeck.HeroId, firstDeck.Cards, RulesetIdentity.Standard, Sideboards: firstDeck.Sideboards), ct);
            await Until(one, MatchReady);
            await Until(one, RoomInfo);
            await Until(one, StateSnapshot);
            Check(one.Room!.BoardAvailable, "projection available for the rejoin test");
            var matchId = one.Ready!.MatchId;
            await two.SendAsync(JoinMatch, new JoinMatchRequestDto(matchId, "rejoin-b", "B", secondDeck.HeroId,
                secondDeck.Cards, secondDeck.Sideboards, "standard_casual"), ct);
            var secondReady = (await Until(two, MatchReady)).Read<MatchReadyDto>();
            await Until(two, RoomInfo);
            await Until(two, StateSnapshot);
            await Until(one, StateSnapshot);
            Check(one.Ready.Seat == 1 && secondReady.Seat == 2 && secondReady.MatchId == matchId, "seat assignment");

            // Mulligan opening: both attached, sequence 1 at version 0.
            var openingA = await Attach(one);
            var openingB = await Attach(two);
            Check(openingA.Frame is { Sequence: 1, Version: 0 } && openingA.Frame.Seat == 1 && openingA.Frame.Packets.Length > 0,
                "seat 1 opening stream");
            Check(openingB.Frame is { Sequence: 1, Version: 0 } && openingB.Frame.Seat == 2 && openingB.Frame.Packets.Length > 0,
                "seat 2 opening stream");
            var challengeA = openingA.Frame.Challenge;
            var challengeB = openingB.Frame.Challenge;
            Check(challengeA != challengeB, "each seat has its own signed stream challenge");
            // A second attach on the same connection is refused; the stream cannot be reused in place.
            try { await one.AttachBoardAsync(boards.PublicKey, ct); throw new Exception("duplicate attach accepted"); }
            catch (InvalidOperationException) { }

            var mulligan = new ClientActionDto { Kind = ClientActionKind.Mulligan, MulliganEntityIds = [] };
            var (a1, b1) = await Act(one, two, mulligan);
            // Mulligans share the version-zero barrier: the first confirmation is journaled separately
            // but the public version stays 0 until both seats have confirmed.
            Check(a1.Frame is { Sequence: 2, Version: 0 } && b1.Frame is { Sequence: 2, Version: 0 }, "first mulligan frames");
            var (a2, b2) = await Act(two, one, mulligan);
            Check(a2.Frame is { Sequence: 3, Version: 1 } && b2.Frame is { Sequence: 3, Version: 1 }, "second mulligan frames");
            Check(one.State is { Phase: "main_turn", Version: 1 } && two.State is { Phase: "main_turn", Version: 1 },
                "mulligan finished, main turn at version 1");

            // Seat 2's game/companion dies mid-match: the room keeps the seat, a fresh connection resumes
            // it and re-attaches its board AFTER the mulligan (the old refusal case).
            // Run the production ticket path against a real MatchReady, including its wire GUID
            // format. An in-memory DTO alone would never exercise the cold-start transition.
            string ticketDir = Path.Combine(journal.FullName, "saved-seat");
            string hostLabel = LinkedResumeStore.Scope(endpoint.ToString(), "guest", credentials.Guest.BoardKey);
            var stored = new LinkedResumeTicket(hostLabel, secondReady.MatchId, secondReady.ResumeToken, secondReady.Mode, -1);
            Check(LinkedResumeStore.Save(ticketDir, stored), "the real server match id and token must be persisted");
            await two.DisposeAsync();
            var lost = (await Until(one, PeerStatus)).Read<PeerStatusDto>();
            Check(!lost.Connected && lost.ReconnectSeconds == 3, "the remaining seat is told the reconnect window");
            var seatB = LinkedResumeStore.Load(ticketDir) ?? throw new Exception("lost seat on restart");
            Check(seatB == stored && seatB.Matches(hostLabel), "restore the exact credential for this server");
            Check(!seatB.Matches(LinkedResumeStore.Scope(endpoint.ToString(), "host", credentials.Local.BoardKey)) &&
                !seatB.Matches(LinkedResumeStore.Scope(endpoint.ToString(), "guest", new byte[91])),
                "same endpoint under a different seat role or a new board identity cannot reuse the ticket");
            var again = await Resume(seatB.MatchId, seatB.Token, one);
            Check(again.Ready!.Seat == 2 && again.State is { Phase: "main_turn", Version: 1 }, "resumed seat 2 state");
            var reattached = await Attach(again);
            Check(reattached.Frame is { Sequence: 1, Version: 1 } && reattached.Frame.Seat == 2,
                "mid-match re-attach restarts at sequence 1 at the current version");
            Check(reattached.Frame.Challenge != challengeB && reattached.Frame.Challenge != challengeA,
                "re-attach gets a fresh challenge");
            Check(reattached.Frame.Packets.Length > 0 && BoardContract.Verify(reattached, boards.PublicKey),
                "re-attach first frame replays content and verifies");

            // The resumed seat continues with the live match: the next accepted action reaches both
            // streams (the old seat 1 stream and the rebuilt seat 2 stream) at the same version.
            var actor = one.State!.ActiveSeat == 1 ? one : again;
            var other = ReferenceEquals(actor, one) ? again : one;
            var (actorFrame, otherFrame) = await Act(actor, other, new ClientActionDto { Kind = ClientActionKind.EndTurn });
            var frameOne = ReferenceEquals(actor, one) ? actorFrame : otherFrame;
            var frameAgain = ReferenceEquals(actor, one) ? otherFrame : actorFrame;
            Check(frameOne.Frame is { Sequence: 4, Version: 2 } && frameOne.Frame.Challenge == challengeA,
                "seat 1 stream continues without a gap on its original challenge");
            Check(frameAgain.Frame is { Sequence: 2, Version: 2 } && frameAgain.Frame.Challenge == reattached.Frame.Challenge,
                "resumed seat 2 stream continues from its replayed opening");
            Check(one.State!.PublicHash == again.State!.PublicHash && one.State.Version == again.State.Version,
                "both views agree after the resumed seat's rejoin");

            // Rejoining is not one-shot: seat 2 drops again and a third connection resumes and re-attaches.
            await again.DisposeAsync();
            await Until(one, PeerStatus);
            var third = await Resume(matchId, seatB.Token, one);
            var reagain = await Attach(third);
            Check(reagain.Frame is { Sequence: 1, Version: 2 } && reagain.Frame.Seat == 2, "second rejoin replays again");

            // Host game and its helper both exit. The guest stays connected, but there are no
            // new admissions until the next verified game takes over the same authority.
            var firstReady = one.Ready!;
            initialGame.Cancel();
            await one.DisposeAsync();
            Check(!(await Until(third, PeerStatus)).Read<PeerStatusDto>().Connected, "host player immediately offline");
            for (int i = 0; i < 100 && host.Accepting; i++) await Task.Delay(10, ct);
            Check(!host.Accepting && !run.IsCompleted, "host grace holds the room without new admissions");
            commands.Send("replacement");
            Check(await replies.Ready(ct) == startup && host.Accepting, "same two capabilities on verified game replacement");
            await using var returnedHost = await Resume(matchId, firstReady.ResumeToken, third, local: true);
            var hostFrame = await Attach(returnedHost);
            Check(hostFrame.Frame is { Sequence: 1, Version: 2, Seat: 1 } && hostFrame.Frame.Challenge != challengeA &&
                returnedHost.State!.PublicHash == third.State!.PublicHash, "host stream reopens on the original turn");
            commands.ClosePipe();
            await returnedHost.SendAsync(ProtocolMessageTypes.Action, new ClientActionDto { Kind = ClientActionKind.Concede }, ct);
            await Until(returnedHost, StateSnapshot);
            await Until(third, StateSnapshot);
            var lastOne = await Frame(returnedHost);
            var lastThird = await Frame(third);
            Check(returnedHost.State is { Phase: "finished", EndReason: "concede" } && third.State!.Phase == "finished",
                "match finished on both seats");
            Check(lastOne.Frame.Finished && lastOne.Frame.Sequence == 2 && lastThird.Frame.Finished && lastThird.Frame.Sequence == 2,
                "finished frames delivered to both streams");

            // A game that died on the result screen: both connections gone, yet the finished room stays
            // resumable for its window and the confirmed outcome is returned to the rejoining seat.
            var finishedReady = third.Ready!;
            await returnedHost.DisposeAsync();
            await third.DisposeAsync();
            await Task.Delay(900, ct);
            await using (var fourth = await Connect())
            {
                await fourth.SendAsync(ResumeMatch, new ResumeMatchRequestDto(finishedReady.ResumeToken, -1), ct,
                    matchId: matchId);
                await Until(fourth, MatchReady);
                await Until(fourth, RoomInfo);
                await Until(fourth, StateSnapshot);
                Check(fourth.State is { Phase: "finished", EndReason: "concede", Version: 3 } && fourth.Ready!.Seat == 2,
                    "finished room reopens its confirmed outcome within the reconnect window");
                try { await fourth.AttachBoardAsync(boards.PublicKey, ct); throw new Exception("finished board attached"); }
                catch (InvalidOperationException) { }
            }
            replacementGame.Cancel();
            await run.WaitAsync(TimeSpan.FromSeconds(3), ct);
            using var freePort = new System.Net.Sockets.TcpListener(endpoint);
            freePort.Start();
            Console.WriteLine("PASS direct TLS cold ticket, repeated guest rejoin, host restart, signed board catch-up, desktop EOF, confirmed result and port release");
        }
        finally
        {
            commands.ClosePipe();
            cancel.Cancel();
            await run;
            journal.Delete(true);
        }
    }
}
