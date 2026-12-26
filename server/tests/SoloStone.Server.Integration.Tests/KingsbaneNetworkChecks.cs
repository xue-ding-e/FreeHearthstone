using System.Net;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

internal static class KingsbaneNetworkChecks
{
    // The product receives a submitted deck, not a collection. Send the original
    // and alternate physical printings through the actual two TCP endpoints.
    internal static async Task Run()
    {
        await CheckMode("wild_ranked", MatchMode.WildRanked);
        await CheckMode("wild_casual", MatchMode.WildCasual);
    }

    private static async Task CheckMode(string mode, MatchMode format)
    {
        var codes = new[] { KingsbaneFixture.Code, KingsbaneFixture.HistoricalCode };
        var decks = codes.Select(code => DeckCodes.Decode(format, code)).ToArray();
        var directory = Directory.CreateTempSubdirectory("fh-wild-");
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = stop.Token;
        using var server = new GameServer(new(IPAddress.Loopback, 0, directory.FullName));
        var endpoint = server.Start();
        var loop = server.RunAsync(ct);
        try
        {
            await using var first = await MatchClient.ConnectAsync(endpoint, server.Rulesets, ct);
            await using var second = await MatchClient.ConnectAsync(endpoint, server.Rulesets, ct);
            var pair = new[] { first, second };
            await first.SendAsync(CreateMatch, new CreateMatchRequestDto(mode, "first", "A", decks[0].HeroId,
                decks[0].Cards, RulesetIdentity.Wild, Sideboards: decks[0].Sideboards), ct);
            foreach (var type in new[] { MatchReady, RoomInfo, StateSnapshot }) await Expect(first, type, ct);
            Check(first.State?.PlayerView == null, "waiting seat must not see cards");
            string match = first.Ready!.MatchId;
            await second.SendAsync(JoinMatch, new JoinMatchRequestDto(match, "second", "B", decks[1].HeroId,
                decks[1].Cards, decks[1].Sideboards, mode), ct);
            await Expect(second, MatchReady, ct);
            await Expect(second, RoomInfo, ct);
            foreach (var seat in pair)
            {
                await Expect(seat, StateSnapshot, ct);
                var view = seat.State!.PlayerView!;
                Check(view.MulliganOffer.Count is 3 or 4 && view.Own.DeckCount + view.MulliganOffer.Count == 40 &&
                    view.Own.Hero.CardId == "HERO_03" && view.Own.Hero.MaxHealth == 40, "40-card opening on both seats");
            }
            Agree(pair);
            var path = new MatchJournal(directory.FullName).PathFor(Guid.Parse(match));
            var header = JsonSerializer.Deserialize<MatchHeader>(File.ReadLines(path).First(), ProtocolJson.Options)!;
            var submissions = new[] { header.First, header.Second };
            for (int i = 0; i < submissions.Length; i++)
            {
                var player = submissions[i];
                var roundTrip = new PresetDto("", "Wild", player.HeroId, player.DeckCardIds, player.Sideboards);
                Check(player.DeckCardIds.Count == 40 && player.Sideboards is { Count: 1 } &&
                    player.Sideboards["ETC_080"].Length == 3 && DeckCodes.Encode(format, roundTrip) == codes[i],
                    "TCP submission changed a printing, copy count or band owner");
            }
            await Task.WhenAll(pair.Select(seat => seat.SendAsync(ProtocolMessageTypes.Action, new ClientActionDto
            {
                Kind = ClientActionKind.Mulligan, MulliganEntityIds = seat.State!.PlayerView!.MulliganOffer.Take(1).ToArray()
            }, ct, "replace-one", 0)));
            foreach (var seat in pair)
            {
                await Expect(seat, StateSnapshot, ct);
                await Expect(seat, EventBatch, ct);
                await Expect(seat, StateSnapshot, ct);
                Check(seat.State!.PlayerView!.Own.Hero.MaxHealth == 40 && seat.State.PlayerView.MulliganOffer.Count == 0,
                    "Kingsbane did not leave the opening stage intact");
            }
            Agree(pair);
            var resumed = MatchJournal.Verify(path, new RulesetCatalog(), requireResult: false);
            foreach (var seat in pair)
            {
                var restored = resumed.BuildSnapshot(seat.Ready!.Seat);
                Check(restored.PublicHash == seat.State!.PublicHash &&
                    restored.PlayerView!.Hand.SequenceEqual(seat.State.PlayerView!.Hand), "opening replay differs on this seat");
            }
            Console.WriteLine($"PASS TCP Kingsbane {mode}: both 40+3 submissions, 40 Health, replace one, private views and opening replay");
        }
        finally
        {
            stop.Cancel();
            await loop;
            directory.Delete(recursive: true);
        }
    }
}
