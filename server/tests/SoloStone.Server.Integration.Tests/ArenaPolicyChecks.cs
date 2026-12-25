using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

internal static class ArenaPolicyChecks
{
    private const string WildMode = "wild_ranked";
    private static CompetitionDocument Document(int revision, bool enabled = true) =>
        new(1, revision, enabled, [new("weapon","吸血药膏 · 武器持续", [WildMode],
            [new("ICC_221","lifesteal_duration","weapon")], new(5,5,5), false)]);
    public static async Task Run()
    {
        var root=Directory.CreateTempSubdirectory("arena-clock-");
        string path=Path.Combine(root.FullName,CompetitionCatalog.FileName);
        void Replace(CompetitionDocument d)
        {
            File.WriteAllText(path+".tmp", JsonSerializer.Serialize(d, ProtocolJson.Options));
            File.Move(path+".tmp",path,true);
        }
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(70));
        var ct=stop.Token;
        try
        {
            var test=new CompetitionCatalog(root.FullName);
            Check(test.Options().Length==0,"default room must not select a non-installed server profile");
            Replace(Document(1));
            Check(test.Refresh(true)&&test.Options().Length==1,"live admission");
            var policy=test.Resolve(WildMode,new(Profile:"weapon",RequestedRevision:1))!;
            var frozen=RoomPolicy.Normalize(policy);
            var later=policy.Tuning!.Effects[0];
            policy.Tuning.Effects[0]=new("ICC_221","bogus","weapon");
            Check(test.Resolve(WildMode,new(Profile:"weapon",RequestedRevision:1))!.Tuning!.Effects[0]==later
                && frozen.Tuning!.Effects[0]==later && frozen.RequestedRevision==null,"snapshot isolation");
            File.WriteAllText(path,"{");
            test.Refresh(true);
            Check(test.RejectedUpdate&&test.Options().Length==0,"corrupt rule must not admit a room");
            Replace(Document(2,false));
            Check(test.Refresh(true)&&!test.Allows(policy),"disable invalidates a pending room");
            Replace(Document(1));test.Refresh(true);
            Check(test.RejectedUpdate&&test.Revision==2,"no version rollback");
            Replace(Document(3));
            Check(test.Refresh(true)&&test.Options().Single().Revision==3,"validated revision 3");
            bool refused=false;
            try {test.Resolve(WildMode,policy);}catch(MatchException e) when(e.Code=="server_owned_tuning"){refused=true;}
            Check(refused,"client cannot upload effects");
            var clock=new ArenaClocks();
            var at=DateTimeOffset.UtcNow;
            var caps=new ActionClock(5,30,7);
            var s=new StateSnapshotDto(Guid.NewGuid().ToString(),1,"main_turn",1,8,null,[],"",null,0);
            var skewed=s with { DeadlineUtcMs=180000, TimerSampleUtcMs=150000 };
            Check(skewed.EstimateDeadline(24000000)==24030000 && skewed.EstimateDeadline(0)==30000,
                "advisory timer handles local clocks both ahead and behind the server");
            clock.Observe(s,caps,at);
            clock.Observe(s with {Version=2},caps,at.AddSeconds(21));
            Check(clock.Due==at.AddSeconds(30),"actions do not reset turn budget");
            clock.Observe(s with {Version=3,Phase="choice"},caps,at.AddSeconds(21));
            Check(clock.Due==at.AddSeconds(28),"choice cap");
            clock.Observe(s with {Version=4,Phase="choice"},caps,at.AddSeconds(26));
            Check(clock.Due==at.AddSeconds(30),"choice cannot extend turn");
            clock.Observe(s with {Phase="finished"},caps,at.AddSeconds(31));
            Check(clock.Due==null,"clock cleanup");

            using var server=new GameServer(new(IPAddress.Loopback,0,root.FullName));
            var endpoint=server.Start();
            var running=server.RunAsync(ct);
            try
            {
                async Task<MatchClient> Connect(string name)
                {
                    var p=await MatchClient.ConnectAsync(endpoint,server.Rulesets,ct,PlayerIdentity.AssignmentClient);
                    using var k=ECDsa.Create(ECCurve.NamedCurves.nistP256);
                    await p.SendAsync(IdentityNonce,new{},ct);
                    var nonce=(await Expect(p,IdentityNonce,ct)).Read<IdentityNonceDto>();
                    await p.SendAsync(IdentifyPlayer,PlayerIdentity.Sign(k,nonce,name),ct);
                    await Expect(p,PlayerRoster,ct);
                    await p.SendAsync(ArenaSummary,new ArenaQueryDto("all",1),ct);
                    var snapshot=(await Expect(p,ArenaSummary,ct)).Read<ArenaSummaryDto>();
                    Check(snapshot.Profiles is [{Id:"weapon",Revision:3}],"available room profile");
                    return p;
                }
                await using var a=await Connect("ClockA");
                await using var b=await Connect("ClockB");
                await a.SendAsync(PlayerRoster,new RosterQueryDto(),ct);
                string other=(await Expect(a,PlayerRoster,ct)).Read<RosterDto>().Players.Single().Id;
                await a.SendAsync(Decks,new DeckListRequestDto(WildMode),ct);
                var list=(await Expect(a,Decks,ct)).Read<DeckListDto>().Decks;
                var one=list[0];var two=list[1];
                var request=new ChallengeDto(other,WildMode,RulesetIdentity.Wild,one.HeroId,one.Cards,one.Sideboards,
                    new(Profile:"weapon",RequestedRevision:3));
                await a.SendAsync(SendChallenge,request with {Rules=policy},ct);
                await Refused(a,"server_owned_tuning",ct);
                await a.SendAsync(SendChallenge,request,ct);
                await Expect(a,ChallengeNotice,ct);await Expect(b,ChallengeNotice,ct);
                Replace(Document(4,false));
                foreach(var p in new[]{a,b})
                    Check((await Expect(p,ChallengeEnded,ct)).Read<ChallengeEndDto>().Reason=="policy_changed","cancel before lock");
                Replace(Document(5));
                await Task.Delay(3300,ct);
                await a.SendAsync(SendChallenge,request,ct);
                await Refused(a,"policy_changed",ct);
                await a.SendAsync(SendChallenge,request with { Rules = new(Profile:"weapon",RequestedRevision:5) },ct);
                var offered=(await Expect(a,ChallengeNotice,ct)).Read<ChallengeNoticeDto>();
                Check(offered.Rules.Tuning is {Revision:5},"offer is from new policy");
                await Expect(b,ChallengeNotice,ct);
                await b.SendAsync(AnswerChallenge,new ChallengeAnswerDto(offered.Id,true,two.HeroId,two.Cards,two.Sideboards),ct);
                foreach(var p in new[]{a,b})
                {
                    await Expect(p,MatchReady,ct);await Expect(p,RoomInfo,ct);await Expect(p,StateSnapshot,ct);
                    Check(p.Room!.Rules.Tuning!.Revision==5 && p.State!.DeadlineUtcMs>0 && p.State.TimerSampleUtcMs>0 &&
                        p.State.DisplayUntilUtcMs>0,"pinned snapshot and timer");
                }
                Replace(Document(6,false)); // The already-started match must retain its own deadline and balance.
                foreach(var p in new[]{a,b})
                {
                    while(p.State?.Phase!="finished")
                    {
                        var next=await p.ReadAsync(ct);
                        Check(next.Type is EventBatch or StateSnapshot,"timer input message");
                    }
                    Check(p.State.EndReason=="timeout" && p.Room!.Rules.Tuning!.Revision==5,"locked match completes after revocation");
                }
                var verified=MatchJournal.Verify(new MatchJournal(root.FullName).PathFor(Guid.Parse(a.Ready!.MatchId)),new RulesetCatalog());
                Check(verified.Phase==MatchPhase.Finished && verified.BuildSnapshot(1).EndReason=="timeout","replay uses frozen rule and system deadlines");
                Check(new MatchJournal(root.FullName).Standings().Count==0,"training profile must not count in the ranked table");
                Console.WriteLine("PASS live rule changes, invalid and stale deny, offer cancellation, locked match, simultaneous mulligan timeout, turn timeout and replay");
            }
            finally{stop.Cancel();await running;}
        }
        finally{root.Delete(true);}
    }
}
