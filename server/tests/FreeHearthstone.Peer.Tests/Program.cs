using System.Net;
using SoloStone.LocalPlay;
using SoloStone.Practice;
using SoloStone.Server.Host;
using SoloStone.Server.Rules;
using SoloStone.Server.Protocol;
using SoloStone.Server.Core;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;

if(args is not [var localPath, ..] || args.Length>2 || args.Length==2 && args[1]!="--tournament")
    throw new ArgumentException("Pass your verified local Managed directory and optionally --tournament.");
var root=Path.GetFullPath(localPath);
var adapter=LinkedPeer.Projection(root);
using var factory=(IDisposable)adapter.Factory;
if(args.Length==2)
{
    await TournamentChecks.Run(adapter.Factory,adapter.PublicKey);
    return;
}
using var gate=new PeerAdmission(adapter.PublicKey);
using var game=new GameServer(new(IPAddress.Loopback,0),adapter.Factory,gate);
using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));
var ct=timeout.Token;
var endpoint=game.Start();
var run=game.RunAsync(ct);
async Task<ProtocolEnvelope> Until(MatchClient client,string type)
{
    while(true)
    {
        var env=await client.ReadAsync(ct);
        if(env.Type==type)return env;
        if(env.Type==Error)throw new InvalidDataException(env.Read<ErrorDto>().Code);
        if(env.Type is not (MatchReady or RoomInfo or EventBatch or PeerStatus or StateSnapshot))
            throw new InvalidDataException("unexpected "+env.Type);
    }
}
int frames=0,actions=0,packets=0;
var testCode=Environment.GetEnvironmentVariable("FREE_TEST_DECK");
async Task ReadBoard(MatchClient c)
{
    var frame=(await Until(c,BoardFrame)).Read<SignedBoardDto>().Frame;
    if(frame.Seat!=c.Ready!.Seat || frame.Version!=c.State!.Version)
        throw new InvalidDataException("private board identity");
    if(!string.IsNullOrEmpty(testCode) && frame.Sequence==1)
    {
        bool Has(string key) => frame.Packets.Any(p=>p.Kind==19 &&
            p.Bytes.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(key))>=0);
        if(!Has("HERO_03bg") || !Has("HERO_03ch") || !Has("HERO_03bghp") || !Has("HERO_03chhp") ||
            c.State.PlayerView?.Own.Hero.CardId!="HERO_03" || c.State.PlayerView.Opponent.Hero.CardId!="HERO_03")
            throw new InvalidDataException("linked skin or power identity");
        Console.WriteLine($"PASS seat {frame.Seat} opening: separate skins, two skill visuals, rules use base heroes");
    }
    frames++;
    packets+=frame.Packets.Length;
}
try
{
    foreach(string mode in string.IsNullOrEmpty(testCode)
        ? new[]{"standard_casual","wild_ranked","standard_ranked","wild_casual"} : new[]{"wild_ranked"})
    {
        if(game.ConnectionCount!=0)
            for(int n=0;n<120 && game.ConnectionCount!=0;n++)await Task.Delay(25,ct);
        await using var a=await gate.Local.Connect(endpoint,game.Rulesets,ct,"peer-test-a");
        await using var b=await DirectInvite.Parse(gate.Guest.Share()).Connect(endpoint,game.Rulesets,ct,"peer-test-b");
        await a.SendAsync(Decks,new DeckListRequestDto(mode),ct);
        var decks=(await Until(a,Decks)).Read<DeckListDto>().Decks;
        var one=decks[0];
        var two=decks[1];
        if(!string.IsNullOrEmpty(testCode))
        {
            one=DeckCodes.Decode(MatchMode.WildRanked,testCode);
            two=one with { PortraitId="HERO_03ch" };
        }
        await a.SendAsync(CreateMatch,new CreateMatchRequestDto(mode,"peer-a","A",one.HeroId,one.Cards,
            mode is "wild_ranked" or "wild_casual" ?RulesetIdentity.Wild:RulesetIdentity.Standard,Sideboards:one.Sideboards) {PortraitId=one.PortraitId},ct);
        await Until(a,StateSnapshot);
        await b.SendAsync(JoinMatch,new JoinMatchRequestDto(a.Ready!.MatchId,"peer-b","B",two.HeroId,two.Cards,two.Sideboards,mode) {PortraitId=two.PortraitId},ct);
        foreach(var client in new[]{a,b})
        {
            await Until(client,StateSnapshot);
            await client.AttachBoardAsync(adapter.PublicKey,ct);
            await ReadBoard(client);
        }
        if (a.State!.PlayerView!.Seat==b.State!.PlayerView!.Seat)throw new Exception("duplicate seat");
        int turn=0;
        while(a.State.Phase!="finished" && turn<650)
        {
            var player=a.State.Phase=="mulligan"?(turn%2==0?a:b):a.State.ActiveSeat==1?a:b;
            var move=PracticePilot.Choose(player.State!) ?? throw new InvalidDataException("no action");
            await player.SendAsync(ProtocolMessageTypes.Action,move.Intent(),ct);
            await ReadBoard(a);
            await ReadBoard(b);
            if(a.State.PublicHash!=b.State.PublicHash || a.State.Version!=b.State.Version || a.State.WinnerSeat!=b.State.WinnerSeat)
                throw new InvalidDataException("view mismatch");
            turn++;actions++;
        }
        if(a.State.EndReason!="game_over")throw new InvalidDataException("match stalled");
        Console.WriteLine($"PASS {mode} {turn} legal actions, both signed boards agreed");
    }
}
finally
{
    timeout.Cancel();
    await run;
}
Console.WriteLine($"PASS direct game reports {actions} decisions {frames} verified frames {packets} packets");
