using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

public static class TournamentChecks
{
    private sealed class Clock : TimeProvider
    {
        internal long Elapsed;
        public override long TimestampFrequency=>1000;
        public override long GetTimestamp()=>Elapsed;
    }

    private static void Controls(RulesetCatalog rules,string[] people)
    {
        var clock=new Clock();
        var format=TournamentFormats.Standard(true) with {Draft=[
            new(Subject.Card,Intent.Ban,Actors.Simultaneous,1,10,Collision:Collision.Replace),
            new(Subject.Pack,Intent.Pick,Actors.Simultaneous,1,Control:Control.Random,Collision:Collision.Shared),
            new(Subject.Hero,Intent.Pick,Actors.Simultaneous,1,5,Timeout:TimeoutRule.Forfeit,Collision:Collision.Shared)
        ]};
        var desk=new RefereeDraft(format,MatchMode.StandardCasual,clock,872);
        var start=desk.Act("view");
        var card=start.Panel!.Choices.First();
        var found=desk.Act("view",search:card.Dbf.ToString());
        Check(found.Panel!.Choices.Any(x=>x.Key==card.Key && x.Dbf==card.Dbf),"DBF search");
        clock.Elapsed=3000;
        desk.Act("move",1,0,[card.Key],session:start.Room!.Id);
        var pause=desk.Act("pause");
        clock.Elapsed=16000;
        Check(pause.RemainingMs==7000 && desk.Act("resume").RemainingMs==7000,"pause changed budget");
        var both=desk.Act("move",2,0,[card.Key],session:start.Room.Id);
        Check(both.Panel!.Results.Length==2 && both.Panel.Results[0].Extra.Length==1 &&
            both.Panel.Results[1].AutoOne && both.Panel.Results[1].AutoTwo,"random pick");
        var back=desk.Act("undo");
        Check(back.Paused && back.Redo && back.Panel!.Step==0 && back.Side==2,"undo recovered blind state");
        var loaded=RefereeDraft.Import(desk.Export(),clock);
        var restored=loaded.Act("redo");
        Check(JsonSerializer.Serialize(restored.Panel)==JsonSerializer.Serialize(both.Panel),"redo drift");
        try {loaded.Act("move",1,2,["HERO_01"],session:start.Room.Id);throw new Exception("stale desk accepted");}
        catch(MatchException x) when(x.Code=="stale_bp_selection"){}
        loaded.Act("move",1,2,["HERO_01"],session:restored.Room!.Id);
        loaded.Act("resume");
        clock.Elapsed+=5000;
        Check(loaded.Act("view").Winner==1,"referee forfeit");
        loaded.Act("undo");
        var different=loaded.Act("move",2,2,["HERO_02"],session:restored.Room.Id);
        Check(!different.Redo && different.Stage=="complete","redo survived a branch");
        var p=RoomPolicy.Normalize(null);
        var pool=new TournamentPool(rules,MatchMode.StandardCasual,p);
        DateTimeOffset when=DateTimeOffset.UnixEpoch;
        var timed=TournamentFormats.Standard(false) with {Draft=[],
            Series=TournamentFormats.Standard(false).Series with {BuildSeconds=2,ConfirmSeconds=3},
            OnBuildTimeout=BuildTimeout.SeededLineup};
        var series=new TournamentSeries(timed,"standard_casual",p,p,pool,new(people[0],"A"),when);
        series.Join(new(people[1],"X"),2);
        series.Apply(1,new("ready"),"r1",when);series.Apply(2,new("ready"),"r2",when);
        series.Tick(when.AddSeconds(2));
        Check(series.Stage=="confirm" && series.View(people[0],when.AddSeconds(2)).Lineup!.Length==1,"seeded timeout");
        series.Apply(1,new("confirm",Revision:1),"c1",when.AddSeconds(3));
        series.Tick(when.AddSeconds(5));
        Check(series.Stage=="forfeit" && series.Winner==1,"one absent confirmation");
        Console.WriteLine("PASS referee clock, sealed undo, replay branch, DBF search, forced pack, automatic build, confirmation expiry");
    }

    public static async Task Run(IBoardFactory? projection=null,byte[]? boardKey=null)
    {
        var dir=Directory.CreateTempSubdirectory("fh-event-");
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(150));
        var ct=stop.Token;
        var keys=Enumerable.Range(0,6).Select(_=>ECDsa.Create(ECCurve.NamedCurves.nistP256)).ToArray();
        var seats=new MatchClient[6];
        string admins=Path.Combine(dir.FullName,"observers.v1.json");
        File.WriteAllText(admins,JsonSerializer.Serialize(new[]{PlayerIdentity.Id(keys[4])}));
        using var direct=boardKey==null?null:new PeerAdmission(boardKey,teamRoom:true);
        using var host=new GameServer(new(IPAddress.Loopback,0,dir.FullName,ReconnectSeconds:10),projection,direct);
        var endpoint=host.Start();
        var runner=host.RunAsync(ct);
        async Task Login(int i)
        {
            if(seats[i]!=null)await seats[i].DisposeAsync();
            for(int attempt=0;attempt<50;attempt++)
            {
                MatchClient c;
                try
                {
                    c=seats[i]=direct==null?await MatchClient.ConnectAsync(endpoint,host.Rulesets,ct,PlayerIdentity.AssignmentClient)
                        :await (i==0?direct.Local:direct.Guest).Connect(endpoint,host.Rulesets,ct,PlayerIdentity.AssignmentClient);
                }
                catch(IOException) when(attempt<5) {await Task.Delay(35,ct);continue;}
                await c.SendAsync(IdentityNonce,new{},ct);
                var nonce=(await Expect(c,IdentityNonce,ct)).Read<IdentityNonceDto>();
                await c.SendAsync(IdentifyPlayer,PlayerIdentity.Sign(keys[i],nonce,"ABXYOG"[i].ToString()),ct);
                var reply=await c.ReadAsync(ct);
                if(reply.Type==PlayerRoster)return;
                Check(reply.Read<ErrorDto>().Code=="identity_online","identity refused");
                await c.DisposeAsync();
                await Task.Delay(25,ct);
            }
            throw new Exception("identity not released");
        }
        async Task<TournamentView> Send(int i,TournamentRequest req)
        {
            await seats[i].SendAsync(Tournament,req,ct);
            return (await Expect(seats[i],Tournament,ct)).Read<TournamentView>();
        }
        async Task<WatchView> See(int i,WatchRequest req)
        {
            await seats[i].SendAsync(Watch,req,ct);
            return (await Expect(seats[i],Watch,ct)).Read<WatchView>();
        }
        async Task Reject(int i,TournamentRequest req,string code="stage_closed")
        {
            await seats[i].SendAsync(Tournament,req,ct);
            await Refused(seats[i],code,ct);
        }
        int verifiedFrames=0;
        async Task Frame(int i, bool opening=false)
        {
            if(boardKey==null)return;
            if(opening)await seats[i].AttachBoardAsync(boardKey,ct);
            var image=(await Expect(seats[i],BoardFrame,ct)).Read<SignedBoardDto>().Frame;
            Check(image.Seat==seats[i].Ready!.Seat && image.Match==seats[i].Ready!.MatchId &&
                image.Version==seats[i].State!.Version && (!opening || image.Packets.Length>0),"wrong board projection");
            verifiedFrames++;
        }
        async Task End(int who,int other)
        {
            await seats[who].SendAsync(ProtocolMessageTypes.Action,new ClientActionDto{Kind=ClientActionKind.Concede},ct);
            foreach(int k in new[]{who,other})
            {
                await Expect(seats[k],EventBatch,ct);
                var end=(await Expect(seats[k],StateSnapshot,ct)).Read<StateSnapshotDto>();
                Check(end.Phase=="finished","no settlement");
                await Frame(k);
            }
        }
        try
        {
            var catalog=new RulesetCatalog();
            Controls(catalog,keys.Select(PlayerIdentity.Id).ToArray());
            var available=catalog.Eligible(MatchMode.StandardRanked,RoomPolicy.Normalize(null));
            var a=available.First(d=>d.Cards.Count>1);
            var b=available.First(d=>d.HeroId!=a.HeroId && d.Cards.Count>1);
            for(int i=0;i<6;i++)await Login(i);
            if(direct!=null)
            {
                try {await using var excess=await direct.Guest.Connect(endpoint,host.Rulesets,ct,PlayerIdentity.AssignmentClient);
                    throw new Exception("excess guest admitted");}
                catch(Exception ex) when(ex is IOException or InvalidDataException){}
            }
            var created=await Send(0,new("create",Mode:"standard_ranked",Format:"twin"));
            string id=created.Room!.Id;
            await Reject(4,new("join",id,Slot:2),"player_busy");
            for(int i=1;i<4;i++)await Send(i,new("join",id,Slot:i+1));
            await Reject(5,new("join",id,Slot:1),"slot_taken");
            await seats[1].SendAsync(ArenaQueue,new QueueRequestDto("standard_casual",true),ct);
            await Refused(seats[1],"challenge_pending",ct);
            for(int i=0;i<4;i++)await Send(i,new("ready",id));
            var start=await Send(0,new("view"));
            Check(start.Stage=="draft" && start.Panel!.MaySubmit && start.Panel.Subject=="Hero","no draft");
            var bans=start.Panel!.Choices.Select(c=>c.Key).Except([a.HeroId,b.HeroId]).Take(2).ToArray();
            await Reject(1,new("move",id,Step:0,Keys:[bans[0]]));
            await Reject(2,new("move",id,Step:0,Keys:[bans[0]]),"stale_bp_selection");
            await Send(0,new("move",id,Step:0,Keys:[bans[0]]));
            var shared=await Send(2,new("move",id,Step:1,Keys:[bans[1]]));
            string ban=shared.Panel!.Candidates!.Except(a.Cards.Concat(b.Cards)).First();
            var seal=await Send(0,new("move",id,Step:2,Keys:[ban]));
            Check(seal.Ready && !seal.Panel!.MaySubmit,"not sealed");
            await Login(0);
            var restored=await Send(0,new("view"));
            Check(restored.Ready && restored.RemainingMs<=seal.RemainingMs && restored.Panel!.Step==2,"reconnect changed deadline");
            await Reject(0,new("move",id,Step:2,Keys:[ban]),"stale_bp_selection");
            var secret=await Send(2,new("view"));
            Check(secret.Panel!.Candidates!.Contains(ban) && secret.Panel.Results.Length==2 && !secret.Ready,"blind choice leaked");
            var build=await Send(2,new("move",id,Step:2,Keys:[ban]));
            Check(build.Stage=="build" && build.Panel!.Results.Last().Extra.Length==1,"collision");
            var extras=build.Panel!.Results.Last().Extra;
            var allowed=available.Where(d=>d.Cards.Count>1 && !bans.Contains(d.HeroId) &&
                !d.Cards.Any(x=>x==ban || extras.Contains(OfficialCatalog.Name(x))) &&
                build.Pool!.Any(k=>k.Key==d.Id)).ToArray();
            a=allowed.First(); b=allowed.Last();
            await Reject(0,new("add",id,Deck:new(a.HeroId,[a.Cards[0]])),"invalid_deck");
            await Send(0,new("add",id,Deck:new(a.HeroId,a.Cards,a.Sideboards)));
            var mine=await Send(0,new("view"));
            await Send(0,new("build",id,Keys:[mine.Pool!.First(k=>k.Key.StartsWith("personal-")).Key]));
            var theirs=await Send(2,new("view"));
            Check(theirs.Lineup!.Length==0 && theirs.Pool!.All(k=>!k.Key.StartsWith("personal-")),"private build leaked");
            await Send(2,new("build",id,Keys:[b.Id]));
            await Reject(1,new("confirm",id,Revision:2));
            for(int i=0;i<3;i++)await Send(i,new("confirm",id,Revision:1));
            await seats[3].SendAsync(Tournament,new TournamentRequest("confirm",id,Revision:1),ct);
            for(int i=0;i<4;i++)
            {
                await Expect(seats[i],MatchReady,ct);
                await Expect(seats[i],RoomInfo,ct);
                await Expect(seats[i],StateSnapshot,ct);
                await Frame(i,true);
            }
            Check(seats[0].Ready!.Seat==1 && seats[3].Ready!.Seat==1 && seats[1].Ready!.Seat==2 &&
                seats[0].Ready!.MatchId==seats[2].Ready!.MatchId && seats[0].Ready!.MatchId!=seats[3].Ready!.MatchId,"bad rotation");
            IEnumerable<string> Hand(int i)=>seats[i].State!.PlayerView!.Hand.Select(x=>x.CardId);
            Check(Hand(0).SequenceEqual(Hand(3)) && Hand(1).SequenceEqual(Hand(2)),"mirror deal");
            string first=Guid.Parse(seats[0].Ready!.MatchId).ToString("N");
            string second=Guid.Parse(seats[1].Ready!.MatchId).ToString("N");
            Check((await See(5,new())).Items.Length==0,"delayed audience saw opening");
            var ob=await See(4,new(second));
            Check(ob.Current!.Role=="ob" && ob.Frame!.One.Hand!=null && ob.Frame.Two.Hand!=null,"OB mask");
            File.WriteAllText(admins,"[]");
            await seats[4].SendAsync(Watch,new WatchRequest(second),ct);
            await Refused(seats[4],"watch_unavailable",ct);
            foreach(int startSeat in new[]{0,3})
            {
                int other=startSeat==0?2:1;
                await seats[startSeat].SendAsync(ProtocolMessageTypes.Action,new ClientActionDto{Kind=ClientActionKind.Mulligan},ct);
                await Expect(seats[startSeat],StateSnapshot,ct);
                await Expect(seats[other],StateSnapshot,ct);
                await Frame(startSeat);await Frame(other);
                await seats[other].SendAsync(ProtocolMessageTypes.Action,new ClientActionDto{Kind=ClientActionKind.Mulligan},ct);
                foreach(int k in new[]{startSeat,other})
                {
                    await Expect(seats[k],EventBatch,ct);
                    await Expect(seats[k],StateSnapshot,ct);
                    await Frame(k);
                }
            }
            Check(Hand(0).SequenceEqual(Hand(3)) && Hand(1).SequenceEqual(Hand(2)) &&
                seats[3].State!.ActiveSeat==seats[0].State!.ActiveSeat,"same input changed draw order");
            await End(0,2);
            await Login(0); await Login(2);
            var wait=await Send(0,new("view"));
            Check(wait.Watch==second && wait.Games==0 && wait.Home==0 && wait.Away==0,"premature score");
            var home=await See(0,new(second));
            var away=await See(2,new(second));
            Check(home.Current!.Role=="teammate" && home.Frame!.One.Hand==null && home.Frame.Two.Hand!=null &&
                away.Frame!.One.Hand!=null && away.Frame.Two.Hand==null,"team perspective");
            string safe=JsonSerializer.Serialize(home,ProtocolJson.Options);
            foreach(string field in new[]{"player_id","legal_actions","seed","resume_token","opening_proofs","deck_proof"})
                Check(!safe.Contains(field),"unexpected spectator data "+field);
            await seats[0].SendAsync(Watch,new WatchRequest(first),ct);
            await Refused(seats[0],"watch_unavailable",ct);
            await End(1,3);
            var next=await Send(0,new("view"));
            Check(next.Stage=="break" && next.Games==2 && next.Away==4 && next.Watch==null,"table barrier");
            await Reject(0,new("next",id,Round:0));
            for(int board=1;board<=3;board++)
            {
                for(int i=0;i<4;i++)await Login(i);
                for(int i=0;i<3;i++)await Send(i,new("next",id,Round:board));
                await seats[3].SendAsync(Tournament,new TournamentRequest("next",id,Round:board),ct);
                for(int i=0;i<4;i++)
                {
                    await Expect(seats[i],MatchReady,ct);
                    await Expect(seats[i],RoomInfo,ct);
                    await Expect(seats[i],StateSnapshot,ct);
                    await Frame(i,true);
                    Check(seats[i].Room!.Rules.Tuning!.Series!.Board==board+1,"wrong board stamp");
                }
                foreach(int k in new[]{0,1})
                {
                    int other=Enumerable.Range(2,2).Single(j=>seats[k].Ready!.MatchId==seats[j].Ready!.MatchId);
                    await End(k,other);
                }
            }
            await Login(0);
            var complete=await Send(0,new("view"));
            Check(complete.Stage=="complete" && complete.Winner==2 && complete.Games==8 && complete.Away==16,"full series");
            var roomList=await Send(0,new("dismiss",id));
            Check(roomList.Standings is {Length:2} && roomList.History?.Single().Winner==2,"series ladder missing");
            var archive=new ArenaIndex(dir.FullName);
            var rebuilt=new TournamentBook(dir.FullName,archive,catalog);
            Check(rebuilt.Standings(PlayerIdentity.Id(keys[0])).SequenceEqual(roomList.Standings!) &&
                rebuilt.History(PlayerIdentity.Id(keys[0])).Length==1,"duplicate or lost series on restart");
            Check(new MatchJournal(dir.FullName).Standings().Count==0,"series leaked into 1v1 ladder");
            var who=PlayerIdentity.Id(keys[0]);
            var listing=archive.Personal(who).Single(x=>x.Match==first);
            var replay=archive.Replay(who,listing,new(first,0),catalog);
            Check(replay.Verified && replay.Frame!.One.Hand!=null && replay.Frame.Two.Hand==null &&
                replay.Count==4 && replay.Frame.Index==0,"verified archive");
            Check(archive.Replay(who,listing,new(first),catalog).Frame!.Reason=="concede","replay terminal");
            var stranger=PlayerIdentity.Id(keys[5]);
            Check(archive.History(stranger,false,DateTimeOffset.UtcNow,60).Length==0,"spectator bypassed delay by archive");
            var released=archive.History(stranger,false,DateTimeOffset.UtcNow.AddMinutes(2),60).Single(x=>x.Match==first);
            var masked=archive.Replay(stranger,released,new(first,1),catalog);
            Check(masked.Current!.Role=="audience" && masked.Frame!.One.Hand==null && masked.Frame.Two.Hand==null &&
                masked.Frame.Version==0 && masked.Turns!.Length>=2,"archived public perspective");
            var admin=archive.History(stranger,true,DateTimeOffset.UtcNow,60).Single(x=>x.Match==first);
            var full=archive.Replay(stranger,admin,new(first,0,1),catalog);
            Check(full.Current!.Role=="ob" && full.Frame!.One.Hand!=null && full.Frame.Two.Hand!=null &&
                full.Frame.Index>1,"OB replay turn seek");
            var file=new MatchJournal(dir.FullName).PathFor(Guid.Parse(first));
            File.AppendAllText(file,"{}\n");
            try { MatchJournal.VerifyTimeline(file,catalog); throw new Exception("corrupt replay released"); }
            catch(InvalidDataException) {}
            try {archive.Replay(who,listing,new(first),catalog); throw new Exception("stale replay cache accepted");}
            catch(MatchException ex) when(ex.Code=="replay_unavailable") {}
            string custom=Path.Combine(dir.FullName,"tournament.v1.json");
            File.WriteAllText(custom,"""{"schema":1,"revision":1,"id":"local","title":"Open","series":{"regulation_games":2,"tie":"draw","shared_selection":2},"draft":[],"decks_per_team":1}""");
            var forming=await Send(0,new("create",Mode:"standard_casual",Format:"custom"));
            Check(forming.Stage=="forming" && forming.Room!.Revision==1,"custom format");
            File.WriteAllText(custom,"{}");
            Check((await Send(0,new("view"))).Stage=="void","withdrawn format was playable");
            if(boardKey!=null)Console.WriteLine($"PASS four seat projections: {verifiedFrames} signed frames, eight games");
            Console.WriteLine("PASS tournament: six identities, sealed reconnect, mirrored mulligan, eight games, team/OB/delay, barrier, ranked restart, verified replays");
        }
        finally
        {
            foreach(var x in seats)if(x!=null)await x.DisposeAsync();
            foreach(var key in keys)key.Dispose();
            stop.Cancel();
            await runner;
            dir.Delete(true);
        }
    }
}
