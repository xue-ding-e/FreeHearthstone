using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

// Direct invitations stay editable while the sender waits for the friend's answer: the sender can
// replace the pending deck, a rejected revision never damages the pending offer, both sides are
// notified with the unchanged notice format, and the match starts from the latest legal deck.
// Assigned (quick-match) offers and ended offers refuse revision.
internal static class InviteRevisionChecks
{
    public static async Task Run()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var ct = cancel.Token;
        var journal = Directory.CreateTempSubdirectory("invite-revision-");
        using var host = new GameServer(new(IPAddress.Loopback, 0, journal.FullName));
        var endpoint = host.Start();
        var run = host.RunAsync(ct);
        try
        {
            async Task<MatchClient> Login(ECDsa key, string label, bool assignment = false)
            {
                var player = await MatchClient.ConnectAsync(endpoint, host.Rulesets, ct,
                    assignment ? PlayerIdentity.AssignmentClient : "solostone-match-lab");
                await player.SendAsync(IdentityNonce, new { }, ct);
                var nonce = (await Expect(player, IdentityNonce, ct)).Read<IdentityNonceDto>();
                await player.SendAsync(IdentifyPlayer, PlayerIdentity.Sign(key, nonce, label), ct);
                var roster = (await Expect(player, PlayerRoster, ct)).Read<RosterDto>();
                Check(roster.Self.Id == PlayerIdentity.Id(key) && roster.Self.Name == label, "player signature " + label);
                return player;
            }
            async Task<(ChallengeNoticeDto Sender, ChallengeNoticeDto Receiver, ProtocolEnvelope First, ProtocolEnvelope Second)> Notices(
                MatchClient a, MatchClient b, string requestId = "")
            {
                var first = await Expect(a, ChallengeNotice, ct);
                var second = await Expect(b, ChallengeNotice, ct);
                var fromA = first.Read<ChallengeNoticeDto>();
                var fromB = second.Read<ChallengeNoticeDto>();
                Check(fromA.Id == fromB.Id && fromA.From.Id == fromB.From.Id && fromA.To.Id == fromB.To.Id &&
                    fromA.Mode == fromB.Mode && fromA.RulesetId == fromB.RulesetId && fromA.Expires == fromB.Expires,
                    "both peers see the same invitation");
                if (requestId.Length != 0)
                    Check(first.RequestId == requestId && second.RequestId == null,
                        "only the sender's resent notice acknowledges the revision request");
                return (fromA, fromB, first, second);
            }
            static bool Private(ProtocolEnvelope notice) =>
                notice.Payload.ValueKind == JsonValueKind.Object &&
                !notice.Payload.TryGetProperty("cards", out _) && !notice.Payload.TryGetProperty("hero_id", out _) &&
                !notice.Payload.TryGetProperty("sideboards", out _) && !notice.Payload.TryGetProperty("revision", out _);
            async Task<ChallengeRevisionDto> Revise(MatchClient sender, MatchClient friend, string id, PresetDto deck, string? requestId = null)
            {
                var revision = new ChallengeRevisionDto(id, deck.HeroId, deck.Cards, deck.Sideboards) { PortraitId = deck.PortraitId };
                await sender.SendAsync(ReviseChallenge, revision, ct, requestId);
                return revision;
            }
            using var keyA = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyB = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var aId = PlayerIdentity.Id(keyA);
            var bId = PlayerIdentity.Id(keyB);
            await using var a = await Login(keyA, "炉边甲");
            await using var b = await Login(keyB, "炉边乙");
            await a.SendAsync(Decks, new DeckListRequestDto("standard_casual"), ct);
            var decks = (await Expect(a, Decks, ct)).Read<DeckListDto>().Decks;
            Check(decks.Count >= 3, "three presets to revise through");
            var firstDeck = decks[0];
            var secondDeck = decks[1];
            var thirdDeck = decks[2];
            Check(firstDeck.HeroId != secondDeck.HeroId || !firstDeck.Cards.SequenceEqual(secondDeck.Cards), "distinct presets");

            // 1. A direct invitation starts on the first deck and keeps the original notice format.
            await a.SendAsync(SendChallenge, new ChallengeDto(bId, "standard_casual", RulesetIdentity.Standard,
                firstDeck.HeroId, firstDeck.Cards, firstDeck.Sideboards) { PortraitId = firstDeck.PortraitId }, ct);
            var (offer, receiverOffer, offerEnvelope, receiverEnvelope) = await Notices(a, b);
            Check(offer.Id == receiverOffer.Id && offer.From.Id == aId && offer.To.Id == bId &&
                !offer.Assigned && Private(offerEnvelope) && Private(receiverEnvelope),
                "initial notice is private and unchanged");
            Check(host.ChallengeCount == 1 && host.RoomCount == 0, "pending invitation is not a room");

            // 2. The recipient and unrelated ids cannot revise; the offer survives those refusals.
            await Revise(b, a, offer.Id, secondDeck);
            await Refused(b, "challenge_not_sender", ct);
            await Revise(a, b, Guid.NewGuid().ToString("N"), secondDeck);
            await Refused(a, "challenge_not_found", ct);
            Check(host.ChallengeCount == 1 && host.RoomCount == 0, "refused revisions keep the pending invitation");

            // 3. The sender changes the pending deck; both peers receive the same notice id again.
            var revise1 = a.NextId();
            await Revise(a, b, offer.Id, secondDeck, revise1);
            var (changed, changedReceiver, changedEnvelope, changedReceiverEnvelope) = await Notices(a, b, revise1);
            Check(changed.Id == offer.Id && changed.From.Id == aId && changed.To.Id == bId && changed.Mode == offer.Mode &&
                changed.Expires == offer.Expires && Private(changedEnvelope) && Private(changedReceiverEnvelope),
                "revision resends the unchanged notice without leaking the deck");
            Check(host.ChallengeCount == 1 && host.RoomCount == 0, "revision does not create a public room or second offer");

            // 4. Repeating the same revision is idempotent; a later valid revision wins.
            var reviseRepeat = a.NextId();
            await Revise(a, b, offer.Id, secondDeck, reviseRepeat);
            var (repeat, _, repeatEnvelope, _) = await Notices(a, b, reviseRepeat);
            Check(repeat.Id == offer.Id && Private(repeatEnvelope) && repeatEnvelope.RequestId == reviseRepeat, "repeated revision is idempotent");
            var reviseThird = a.NextId();
            await Revise(a, b, offer.Id, thirdDeck, reviseThird);
            var (third, _, _, _) = await Notices(a, b, reviseThird);
            Check(third.Id == offer.Id, "latest revision addressed to the same offer");

            // 5. An incomplete or wrongly built deck is refused and leaves the latest valid deck pending.
            var incomplete = new ChallengeRevisionDto(offer.Id, firstDeck.HeroId, firstDeck.Cards.Take(10).ToArray());
            await a.SendAsync(ReviseChallenge, incomplete, ct);
            var incompleteError = (await Expect(a, Error, ct)).Read<ErrorDto>();
            Check(incompleteError.Code.StartsWith("deck_must_have_", StringComparison.Ordinal), "incomplete revision refused: " + incompleteError.Code);
            await a.SendAsync(ReviseChallenge, new ChallengeRevisionDto(offer.Id, "NOT_A_HERO", firstDeck.Cards), ct);
            await Refused(a, "invalid_hero", ct);
            Check(host.ChallengeCount == 1 && host.RoomCount == 0, "invalid revisions keep the pending offer alive");

            // 6. The recipient accepts; the private match starts from the sender's latest valid deck.
            await b.SendAsync(AnswerChallenge, new ChallengeAnswerDto(offer.Id, true, secondDeck.HeroId, secondDeck.Cards, secondDeck.Sideboards) { PortraitId = secondDeck.PortraitId }, ct);
            foreach (var peer in new[] { a, b })
            {
                await Expect(peer, MatchReady, ct);
                await Expect(peer, RoomInfo, ct);
                await Expect(peer, StateSnapshot, ct);
            }
            Check(a.Ready!.Seat == 1 && b.Ready!.Seat == 2 && a.Ready.MatchId == b.Ready.MatchId &&
                host.ChallengeCount == 0 && host.RoomCount == 1 && a.State!.Phase == "mulligan" && b.State!.Phase == "mulligan",
                "accept starts one private match");
            var headerFile = Path.Combine(journal.FullName, Guid.Parse(a.Ready.MatchId).ToString("N") + ".jsonl");
            for (int i = 0; i < 200 && !File.Exists(headerFile); i++) await Task.Delay(20, ct);
            Check(File.Exists(headerFile), "match journal exists");
            var header = JsonSerializer.Deserialize<MatchHeader>(File.ReadLines(headerFile).First(), ProtocolJson.Options)!;
            Check(header.First.PlayerId == aId && header.First.HeroId == thirdDeck.HeroId &&
                header.First.DeckCardIds.SequenceEqual(thirdDeck.Cards) && header.First.PortraitId == thirdDeck.PortraitId,
                "match starts with the sender's latest legal revised deck, not the initial or rejected one");
            Check(header.Second.PlayerId == bId && header.Second.HeroId == secondDeck.HeroId &&
                header.Second.DeckCardIds.SequenceEqual(secondDeck.Cards), "recipient's accepted deck is unchanged");

            // 7. Once the room exists the old offer is gone; revising it is refused as joined traffic.
            await Revise(a, b, offer.Id, firstDeck);
            await Refused(a, "connection_already_joined", ct);
            await a.SendAsync(ProtocolMessageTypes.Action, new ClientActionDto { Kind = ClientActionKind.Concede }, ct);
            foreach (var peer in new[] { a, b })
            {
                await Expect(peer, EventBatch, ct);
                await Expect(peer, StateSnapshot, ct);
            }
            Check(a.State!.WinnerSeat == 2 && b.State!.WinnerSeat == 2, "revised-deck match settles on both sides");
            Console.WriteLine("PASS invite revision: sender-only, idempotent, validated, private duplicate notice, latest deck in match, locked after start");

            // 8. Quick-match (assigned) offers choose decks at confirmation and cannot be revised.
            using var keyX = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var keyY = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var xId = PlayerIdentity.Id(keyX);
            var yId = PlayerIdentity.Id(keyY);
            await using var x = await Login(keyX, "队列甲", true);
            await using var y = await Login(keyY, "队列乙", true);
            await x.SendAsync(ArenaQueue, new QueueRequestDto("standard_ranked", true), ct);
            Check((await Expect(x, ArenaQueue, ct)).Read<QueueStateDto>().Status == "queued", "first player queued");
            await y.SendAsync(ArenaQueue, new QueueRequestDto("standard_ranked", true), ct);
            Check((await Expect(y, ArenaQueue, ct)).Read<QueueStateDto>().Status == "matched", "second player matched");
            Check((await Expect(x, ArenaQueue, ct)).Read<QueueStateDto>().Status == "matched", "first player notified of match");
            var xNotice = (await Expect(x, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            var yNotice = (await Expect(y, ChallengeNotice, ct)).Read<ChallengeNoticeDto>();
            Check(xNotice.Assigned && xNotice.Id == yNotice.Id && xNotice.From.Id == xId && xNotice.To.Id == yId,
                "assigned invitation names the earlier waiter as sender");
            await Revise(x, y, xNotice.Id, secondDeck);
            await Refused(x, "challenge_locked", ct);
            await Revise(y, x, xNotice.Id, secondDeck);
            await Refused(y, "challenge_not_sender", ct);
            Check(host.ChallengeCount == 1 && host.RoomCount == 1, "assigned offer and finished room are untouched");
            await y.SendAsync(AnswerChallenge, new ChallengeAnswerDto(xNotice.Id, false), ct);
            foreach (var peer in new[] { x, y })
                Check((await Expect(peer, ChallengeEnded, ct)).Read<ChallengeEndDto>().Reason == "declined", "assigned decline after refused revision");
            Console.WriteLine("PASS assigned quick-match offers refuse revision (sender locked, recipient not sender), decline still works");
        }
        finally { cancel.Cancel(); await run; journal.Delete(true); }
    }
}
