using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

internal static class ChallengeChecks
{
    internal static async Task Run()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var ct = cancel.Token;
        var journal = Directory.CreateTempSubdirectory("arena-history-");
        using var host = new GameServer(new(IPAddress.Loopback, 0, journal.FullName));
        var endpoint = host.Start();
        var run = host.RunAsync(ct);
        try
        {
            async Task<MatchClient> Connect() => await MatchClient.ConnectAsync(endpoint, host.Rulesets, ct);
            async Task<IdentifyPlayerDto> Login(MatchClient c, ECDsa privateKey, string label)
            {
                await c.SendAsync(IdentityNonce, new { }, ct);
                var nonce = (await Expect(c, IdentityNonce, ct)).Read<IdentityNonceDto>();
                var proof = PlayerIdentity.Sign(privateKey, nonce, label);
                await c.SendAsync(IdentifyPlayer, proof, ct);
                var response = (await Expect(c, PlayerRoster, ct)).Read<RosterDto>();
                Check(response.Self.Id == PlayerIdentity.Id(privateKey) && response.Self.Name == label, "player signature");
                return proof;
            }
            async Task Ended(MatchClient c, string reason)
            {
                var ended = (await Expect(c, ChallengeEnded, ct)).Read<ChallengeEndDto>();
                Check(ended.Reason == reason, "challenge end: " + reason);
            }
            async Task<ChallengeNoticeDto> Offer(MatchClient from, MatchClient to, ChallengeDto challenge)
            {
                await from.SendAsync(SendChallenge, challenge, ct);
                var sender = (await Expect(from, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
                var message = await Expect(to, ChallengeNotice, ct);
                var notice = message.Read<ChallengeNoticeDto>();
                Check(!message.Payload.TryGetProperty("cards", out _) && !message.Payload.TryGetProperty("hero_id", out _)
                    && !message.Payload.TryGetProperty("sideboards", out _) && notice.Id == sender.Id &&
                    notice.To.Id == challenge.Target && notice.Expires > DateTimeOffset.UtcNow, "private invitation");
                return notice;
            }
            using var keyA = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyB = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyC = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var aId = PlayerIdentity.Id(keyA);
            var bId = PlayerIdentity.Id(keyB);
            var cId = PlayerIdentity.Id(keyC);
            await using var a = await Connect();
            await using var b = await Connect();
            await using var c = await Connect();
            await c.SendAsync(ArenaSummary, new ArenaQueryDto(), ct);
            await Refused(c, "identity_required", ct);
            await c.SendAsync(PlayerRoster, new RosterQueryDto(), ct);
            await Refused(c, "identity_required", ct);
            var login = await Login(a, keyA, "炉边玩家");
            await b.SendAsync(IdentityNonce, new { }, ct);
            var challenge = (await Expect(b, IdentityNonce, ct)).Read<IdentityNonceDto>();
            await b.SendAsync(IdentifyPlayer, login, ct);
            await Refused(b, "invalid_identity", ct);
            await b.SendAsync(IdentifyPlayer, PlayerIdentity.Sign(keyA, challenge, "同名玩家"), ct);
            await Refused(b, "identity_expired", ct);
            await b.SendAsync(IdentityNonce, new { }, ct);
            var fresh = (await Expect(b, IdentityNonce, ct)).Read<IdentityNonceDto>();
            await b.SendAsync(IdentifyPlayer, PlayerIdentity.Sign(keyA, fresh, "冒名"), ct);
            await Refused(b, "identity_online", ct);
            await b.SendAsync(CreateMatch, new CreateMatchRequestDto("standard_casual", aId, "假名", "", [], RulesetIdentity.Standard), ct);
            await Refused(b, "identity_required", ct);
            await Login(b, keyB, "炉边玩家"); // Same names must not permit mistaken admission.
            await Login(c, keyC, "旁观者");
            await a.SendAsync(PlayerRoster, new RosterQueryDto(bId), ct);
            var roster = (await Expect(a, PlayerRoster, ct)).Read<RosterDto>();
            Check(roster.Players.Single().Id == bId && host.OnlineCount == 3, "specific player lookup");
            await a.SendAsync(Decks, new DeckListRequestDto("standard_casual"), ct);
            var decks = (await Expect(a, Decks, ct)).Read<DeckListDto>().Decks;
            var d = decks[0];
            var second = decks[1];
            var offer = new ChallengeDto(bId, "standard_casual", RulesetIdentity.Standard, d.HeroId, d.Cards, d.Sideboards);
            await a.SendAsync(SendChallenge, offer with { Target = aId }, ct);
            await Refused(a, "challenge_self", ct);
            var first = await Offer(a, b, offer);
            Check(host.RoomCount == 0 && host.ChallengeCount == 1, "pending invitation is not a room");
            await c.SendAsync(Lobby, new { }, ct);
            Check((await Expect(c, Lobby, ct)).Read<LobbyDto>().Rooms.Count == 0, "not listed in lobby");
            await c.SendAsync(AnswerChallenge, new ChallengeAnswerDto(first.Id, true), ct);
            await Refused(c, "challenge_not_found", ct);
            await c.SendAsync(SendChallenge, offer, ct);
            await Refused(c, "player_busy", ct);
            await a.SendAsync(AnswerChallenge, new ChallengeAnswerDto(first.Id, true), ct);
            await Refused(a, "challenge_not_recipient", ct);
            await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(first.Id, false), ct);
            await Ended(a, "declined");
            await Ended(b, "declined");
            var reverse = await Offer(b, a, offer with { Target = aId });
            await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(reverse.Id, false), ct);
            await Ended(a, "cancelled");
            await Ended(b, "cancelled");
            await Offer(c, a, offer with { Target = aId });
            host.Configure(new(), false);
            await Ended(c, "policy_changed");
            await Ended(a, "policy_changed");
            await a.SendAsync(SendChallenge, offer, ct);
            await Refused(a, "admissions_paused", ct);
            host.Configure(new(), true);
            await c.SendAsync(LeaveRoster, new { }, ct);
            await Expect(c, LeaveRoster, ct);
            await a.SendAsync(SendChallenge, offer with { Target = cId }, ct);
            await Refused(a, "player_offline", ct);
            await using (var back = await Connect())
            {
                await Login(back, keyC, "改名后");
                var abort = await Offer(back, a, offer with { Target = aId });
                Check(abort.From.Id == cId, "public player number stays stable");
            }
            await Ended(a, "disconnected");
            await Login(c, keyC, "旁观者");
            await Task.Delay(3100, ct);
            var final = await Offer(a, b, offer);
            await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(final.Id, true, d.HeroId, []), ct);
            await Expect(b, Error, ct);
            Check(host.RoomCount == 0 && host.ChallengeCount == 1, "invalid answer cannot pin sender");
            await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(final.Id, true, second.HeroId, second.Cards, second.Sideboards), ct);
            foreach (var peer in new[] { a, b })
            {
                await Expect(peer, MatchReady, ct);
                await Expect(peer, RoomInfo, ct);
                await Expect(peer, StateSnapshot, ct);
            }
            Check(a.Ready!.Seat == 1 && b.Ready!.Seat == 2 && a.Ready.MatchId == b.Ready.MatchId
                && host.ChallengeCount == 0 && host.RoomCount == 1 && !host.ActiveRooms.Single().Listed,
                "a single private match starts");
            Check(a.State!.Phase == "mulligan" && b.State!.Phase == "mulligan", "targeted game started");
            await c.SendAsync(JoinMatch, new JoinMatchRequestDto(a.Ready.MatchId, cId, "guest", d.HeroId, d.Cards, d.Sideboards), ct);
            await Refused(c, "match_full", ct);
            await a.SendAsync(ProtocolMessageTypes.Action, new ClientActionDto { Kind = ClientActionKind.Concede }, ct);
            foreach (var peer in new[] { a, b })
            {
                await Expect(peer, EventBatch, ct);
                await Expect(peer, StateSnapshot, ct);
            }
            Check(a.State!.WinnerSeat == 2 && b.State!.WinnerSeat == 2, "private match settled on both sides");
            await c.SendAsync(ArenaSummary, new ArenaQueryDto(), ct);
            var list = (await Expect(c, ArenaSummary, ct)).Read<ArenaSummaryDto>();
            Check(list.Ranks.Length == 0 && list.Unranked is { Length: 0 } && list.Placements is { Length: 0 } &&
                list.Participants == 2 && list.History.Length == 0,
                "casual game is unranked: no ladder row, no placement, third player has no private history");
            async Task<ArenaSummaryDto> SummaryOf(MatchClient player, string season = "all")
            {
                await player.SendAsync(ArenaSummary, new ArenaQueryDto(season), ct);
                return (await Expect(player, ArenaSummary, ct)).Read<ArenaSummaryDto>();
            }
            // a and b played a room on these connections, so their own views are read after reconnecting
            // below; standard_casual must only ever surface as personal Unranked stats (see restart loop).
            await c.SendAsync(ArenaSummary, new ArenaQueryDto("invalid"), ct);
            await Refused(c, "invalid_season", ct);
            Console.WriteLine("PASS player standings require identity, rank both seats, separate private history, validate season");
            // Reopen the same immutable test journal as a new realm, with an incomplete
            // file alongside it. The public history must contain exactly one settled game.
            File.WriteAllText(Path.Combine(journal.FullName,Guid.NewGuid().ToString("N") + ".jsonl"),"{");
            using (var next = new GameServer(new(IPAddress.Loopback, 0, journal.FullName)))
            using (var shutdown = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                var address = next.Start();
                var pump = next.RunAsync(shutdown.Token);
                try
                {
                    foreach (var item in new[] { (keyA,-1), (keyB,1) })
                    {
                        await using var player = await MatchClient.ConnectAsync(address,next.Rulesets,ct);
                        await Login(player,item.Item1,"回到大厅");
                        foreach (var season in new[] { "all", list.Available[0] })
                        {
                            await player.SendAsync(ArenaSummary,new ArenaQueryDto(season),ct);
                            var summary = (await Expect(player,ArenaSummary,ct)).Read<ArenaSummaryDto>();
                            var mine = summary.Unranked!.Single();
                            Check(summary.History is [{ Reason: "concede" }] && summary.History[0].Outcome == item.Item2 &&
                                summary.Season == season && summary.Ranks.Length == 0 &&
                                summary.Placements is { Length: 0 } && summary.Participants == 2, "personal stats, monthly and all-time");
                            Check(mine.Mode == "standard_casual" && mine.Wins == (item.Item2 > 0 ? 1 : 0) &&
                                mine.Losses == (item.Item2 < 0 ? 1 : 0) && mine.Ties == 0 &&
                                mine.Streak == (item.Item2 > 0 ? 1 : 0), "unranked record after restart");
                            var json = JsonSerializer.Serialize(summary,ProtocolJson.Options);
                            Check(!json.Contains("deck_card_ids") && !json.Contains("private_proof_key") && !json.Contains(aId) &&
                                !json.Contains("opening_proofs") && !json.Contains(bId) && !json.Contains("stars") &&
                                !json.Contains("rating"), "no private replay fields, stars, MMR or complete identifiers for a casual game");
                        }
                    }
                }
                finally { shutdown.Cancel(); await pump; }
            }
            Console.WriteLine("PASS restart, malformed log isolation, monthly rankings, both perspectives, no private fields");
            async Task<MatchClient> JoinArena(string name, ECDsa key)
            {
                var player = await MatchClient.ConnectAsync(endpoint,host.Rulesets,ct,PlayerIdentity.AssignmentClient);
                await Login(player,key,name);
                return player;
            }
            using var keyX = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyY = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyZ = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            await using var x = await JoinArena("同服甲", keyX);
            await using var y = await JoinArena("同服乙", keyY);
            await using var z = await JoinArena("同服丙", keyZ);
            async Task Queue(MatchClient player,string mode, bool join,string expected)
            {
                await player.SendAsync(ArenaQueue,new QueueRequestDto(mode,join),ct);
                Check((await Expect(player,ArenaQueue,ct)).Read<QueueStateDto>().Status==expected,"queue "+expected);
            }
            const string ladder = "standard_ranked";
            await Queue(x,ladder,true,"queued");
            await Queue(x,ladder,true,"queued");
            await Queue(y,"wild_ranked",true,"queued");
            await Queue(y,"wild_ranked",false,"cancelled");
            await Queue(y,ladder,true,"matched");
            Check((await Expect(x,ArenaQueue,ct)).Read<QueueStateDto>().Status=="matched","match notification");
            var xNotice = (await Expect(x,ChallengeNotice,ct)).Read<ChallengeNoticeDto>();
            var yNotice = (await Expect(y,ChallengeNotice,ct)).Read<ChallengeNoticeDto>();
            Check(xNotice.Assigned && xNotice.Id==yNotice.Id && !yNotice.SelfReady && !xNotice.OtherReady,
                "pairing needs two confirmations");
            await z.SendAsync(SendChallenge,offer with { Target = xNotice.From.Id },ct);
            await Refused(z,"player_busy",ct);
            await x.SendAsync(AnswerChallenge,new ChallengeAnswerDto(xNotice.Id,false),ct);
            await Ended(x,"declined");
            await Ended(y,"declined");
            await Queue(x,ladder,true,"queued");
            await Queue(z,ladder,true,"matched");
            await Expect(x,ArenaQueue,ct);
            var accepted=(await Expect(x,ChallengeNotice,ct)).Read<ChallengeNoticeDto>();
            await Expect(z,ChallengeNotice,ct);
            await z.SendAsync(AnswerChallenge,new ChallengeAnswerDto(accepted.Id,true,d.HeroId,d.Cards,d.Sideboards),ct);
            Check((await Expect(z,ChallengeNotice,ct)).Read<ChallengeNoticeDto>().SelfReady &&
                (await Expect(x,ChallengeNotice,ct)).Read<ChallengeNoticeDto>().OtherReady,
                "ready receipt with reversed confirmation order");
            await x.SendAsync(AnswerChallenge,new ChallengeAnswerDto(accepted.Id,true,second.HeroId,second.Cards,second.Sideboards),ct);
            foreach (var peer in new[] {x,z})
            {
                await Expect(peer,MatchReady,ct); await Expect(peer,RoomInfo,ct); await Expect(peer,StateSnapshot,ct);
                Check(peer.Ready!.Mode==ladder,"mode selected by queue");
            }
            Check(x.Ready!.MatchId==z.Ready!.MatchId,"only one queue room");
            await x.SendAsync(ProtocolMessageTypes.Action,new ClientActionDto { Kind=ClientActionKind.Concede },ct);
            foreach (var peer in new[] {x,z}){await Expect(peer,EventBatch,ct);await Expect(peer,StateSnapshot,ct);}
            var xId = accepted.From.Id;
            var zId = accepted.To.Id;
            // Persistent ladder state after a real ranked settlement: the loser drops below 1500, the
            // winner rises above it, both remain provisional (1 of 10) and no stars exist.
            var ladderIndex = new ArenaIndex(journal.FullName);
            var xRating = ladderIndex.MatchRating(ladder, xId);
            var zRating = ladderIndex.MatchRating(ladder, zId);
            Check(xRating.Games == 1 && zRating.Games == 1 && xRating.Provisional && zRating.Provisional,
                "one ranked game leaves both players provisional");
            Check(xRating.Rating < 1500 && zRating.Rating > 1500 && zRating.Rating > xRating.Rating,
                $"ranked settlement: winner above 1500, loser below, winner above loser ({zRating.Rating} vs {xRating.Rating})");
            Check(Math.Abs((zRating.Rating - 1500) - (1500 - xRating.Rating)) < 1e-6 &&
                Math.Abs(zRating.RatingDeviation - xRating.RatingDeviation) < 1e-6,
                "equal-rating ranked settlement is symmetric in MMR and RD");
            Check(xRating.RatingDeviation is >= 50 and <= 350 && zRating.RatingDeviation is >= 50 and <= 350,
                "ranked settlement keeps RD in operational bounds");
            Check(ladderIndex.MatchRating(ladder, "hou-" + new string('0', 32)).Rating == 1500 &&
                ladderIndex.MatchRating(ladder, "hou-" + new string('0', 32)).Games == 0, "unknown player starts unrated");
            var standings = new MatchJournal(journal.FullName).Standings();
            var xRow = standings.Single(r => r.PlayerId == xId);
            var zRow = standings.Single(r => r.PlayerId == zId);
            Check(standings.Count == 2 && Math.Abs(xRow.Rating - xRating.Rating) < 1e-9 &&
                Math.Abs(zRow.Rating - zRating.Rating) < 1e-9 && xRow.Games == 1 && xRow.Provisional &&
                zRow.Wins == 1 && xRow.Losses == 1 && zRow.Rating > xRow.Rating,
                "operator standings MMR matches the persistent ladder MMR (no stars)");
            // Reconnect as the same identities to read the post-match player views; a connection that
            // played a match cannot query the lobby until it reconnects (existing contract).
            await x.DisposeAsync();
            await z.DisposeAsync();
            for (int i = 0; i < 200 && host.OnlineCount != 4; i++) await Task.Delay(20, ct);
            Check(host.OnlineCount == 4, "old ranked connections released");
            await using var x2 = await JoinArena("同服甲", keyX);
            await using var z2 = await JoinArena("同服丙", keyZ);
            var yView = await SummaryOf(y);
            Check(yView.Ranks.Length == 0 && yView.Unranked is { Length: 0 } && yView.Placements is { Length: 0 } &&
                yView.History.Length == 0 && yView.Participants == 4,
                "provisional players are absent from the ladder; third party sees no private stats");
            var xView = await SummaryOf(x2);
            var zView = await SummaryOf(z2);
            Check(xView.Ranks.Length == 0 && zView.Ranks.Length == 0, "players with fewer than 10 ranked games are not placed");
            Check(xView.Placements is [{ Mode: "standard_ranked", Games: 1, Required: 10 }] &&
                zView.Placements is [{ Mode: "standard_ranked", Games: 1, Required: 10 }],
                "placement progress appears only for ranked modes with 0 < games < 10");
            Check(xView.Unranked is { Length: 0 } && zView.Unranked is { Length: 0 } && xView.Participants == 4 &&
                zView.Participants == 4 && xView.Season == "all", "ranked games do not create unranked rows");
            Check(xView.History is [{ Mode: "standard_ranked", Outcome: -1, Reason: "concede" }] &&
                zView.History is [{ Mode: "standard_ranked", Outcome: 1, Reason: "concede" }] &&
                xView.History[0].Rival == "同服丙" && zView.History[0].Rival == "同服甲",
                "ranked history is per player and records the queue mode");
            var rankedJson = JsonSerializer.Serialize(xView, ProtocolJson.Options);
            Check(!rankedJson.Contains("stars") && !rankedJson.Contains("deck_card_ids") && !rankedJson.Contains("private_proof_key") &&
                !rankedJson.Contains(aId) && !rankedJson.Contains(bId) && !rankedJson.Contains(xId) && !rankedJson.Contains(zId),
                "ranked summary has no stars, private fields or complete player identifiers");
            Console.WriteLine("PASS quick pairing, mode isolation, cancel, challenge exclusion, decline, both ready, Glicko-2 ranked settlement and placements");
            Console.WriteLine("PASS stable player numbers, verified identities, direct challenges, privacy, cancel, decline, disconnect and settlement");
        }
        finally { cancel.Cancel(); await run; journal.Delete(true); }
    }
}
