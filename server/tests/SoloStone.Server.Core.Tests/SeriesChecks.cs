using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using SoloStone.Practice;
using System.Text.Json;
using System.Diagnostics;

internal static class SeriesChecks
{
    private static void Need(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
    private static void Reject(Action action,string expected)
    {
        try{action();}catch(MatchException e)when(e.Code==expected){return;}
        throw new InvalidOperationException("expected "+expected);
    }
    internal static void Run(RulesetCatalog rules)
    {
        var now=DateTimeOffset.UnixEpoch;
        RoundGateChecks.Run();
        var pool=Enum.GetValues<Subject>().ToDictionary(s=>s,s=>Enumerable.Range(1,18).Select(i=>"id"+i).ToArray());
        DraftSession Draft(Collision collision,Intent intent=Intent.Ban)=>new([
            new(Subject.Card,intent,Actors.Simultaneous,2,7,Collision:collision),
            new(Subject.Hero,Intent.Ban,Actors.Alternating,2,5,First:2),
            new(Subject.Pack,Intent.Pick,Actors.Simultaneous,2,Control:Control.Random,Collision:Collision.Replace),
            new(Subject.Deck,Intent.Pick,Actors.One,1,0)
        ],pool,549,now);
        foreach(var c in new[]{Collision.Consume,Collision.Replace,Collision.Shared})
        {
            var intent=c==Collision.Shared?Intent.Pick:Intent.Ban;
            var p=Draft(c,intent);var r=Draft(c,intent);
            p.Submit(1,0,"one",["id1","id2"],now);
            var hidden=p.For(2);
            Need(hidden.Resolved.Length==0&&hidden.Choices.Length==18&&!hidden.Submitted,"simultaneous selection is private");
            Reject(()=>p.Submit(1,0,"change",["id4","id5"],now),"stale_bp_selection");
            p.Submit(2,0,"two",["id1","id3"],now);
            r.Submit(2,0,"two",["id3","id1"],now);
            r.Submit(1,0,"one",["id1","id2"],now);
            string Evidence(DraftSession d)=>JsonSerializer.Serialize(d.For(1).Resolved);
            Need(Evidence(p)==Evidence(r),"order independent");
            var done=p.For(1).Resolved[0];
            Need(done.Applied.Length==(c==Collision.Replace?4:3)&&done.Supplements.Length==(c==Collision.Replace?1:0),"duplicate policy");
            Need(p.For(2).MaySubmit&&!p.For(1).MaySubmit,"alternate from team B");
            p.AdvanceTime(now.AddSeconds(5));
            Need(p.For(1).MaySubmit&&p.For(1).Resolved.Last().TwoAutomatic,"timeout automatic pick");
            p.Submit(1,2,"three",p.For(1).Choices.Take(1),now.AddSeconds(6));
            Need(p.For(1).Resolved[3] is {OneAutomatic:true,TwoAutomatic:true,Applied.Length:4},"forced random packs");
            Need(p.For(1).Due==null && !p.AdvanceTime(now.AddDays(1)),"unlimited stage");
            p.Submit(1,4,"four",["id2"],now.AddDays(1));
            Need(p.For(1).Complete,"finished draft");
        }
        var picks=Draft(Collision.Replace,Intent.Pick);
        picks.Submit(1,0,"a",["id1","id2"],now);
        picks.Submit(2,0,"b",["id1","id2"],now);
        var assigned=picks.For(1).Resolved[0];
        Need(assigned.One.Length==2 && assigned.Two.Length==2 && !assigned.One.Intersect(assigned.Two).Any(),"exclusive double pick resolved");
        var timed=new DraftSession([new(Subject.Card,Intent.Ban,Actors.Simultaneous,2,1,Timeout:TimeoutRule.Forfeit)],pool,1,now);
        Reject(()=>timed.Submit(2,0,"late",["id1","id2"],now.AddSeconds(1)),"bp_deadline");
        Need(timed.For(1).Forfeited==0&&timed.For(1).Complete,"double timeout void");
        Reject(()=>new DraftSession([new(Subject.Hero,Intent.Ban,Actors.Simultaneous,11,1)],pool,1,now),"not_enough_candidates");
        var plan=new SeriesPolicy(2,TiePolicy.PairedOvertime);
        Reject(()=>new SeriesLedger(plan with {RegulationGames=3}),"invalid_series_policy");
        var normal=new SeriesLedger(plan with {Tie=TiePolicy.Draw});
        normal.Accept(Guid.NewGuid(),0,1,1);var draw=normal.Accept(Guid.NewGuid(),1,1,1);
        Need(draw is {Winner:0,Complete:true},"even draw allowed");
        var ot=new SeriesLedger(plan);
        for(int i=0;i<20;i++)ot.Accept(Guid.NewGuid(),i,1,1);
        Need(!ot.Score.Complete && ot.Score.OvertimeBlocks==10,"unbounded pair overtime");
        ot.Accept(Guid.NewGuid(),20,1,1);Need(!ot.Score.Complete,"no asymmetric overtime win");
        var decisive=Guid.NewGuid();
        var win=ot.Accept(decisive,21,1,2);
        Need(win is {Complete:true,Winner:1} && ot.Accept(decisive,21,1,2)==win,"winner and idempotent receipt");
        Reject(()=>ot.Accept(decisive,21,1,1),"conflicting_result");
        var pool6=Enumerable.Range(1,6).Select(i=>new DeckCandidate("d"+i,"u"+i,"c"+i,true)).ToArray();
        var reserve=new[]{new DeckCandidate("ref","operator","ref",true)};
        var odds=pool6.SelectMany((x,i)=>pool6.Skip(i+1).Select(y=>new PairEvidence(x.CanonicalId,y.CanonicalId,100,99,0,"build1"))).ToArray();
        foreach(int sample in new[]{2,3,4,6})
        {
            BalancedPair Select(PairEvidence[] stats)=>FairPairing.Select(plan with {SharedSelection=sample},pool6,stats,"build1",reserve,3,1);
            var rejected=Select(odds);
            Need(rejected is {Reserve:true,Left:"ref",Right:"ref"},"bad lineup fallback");
            Need(Select(odds.Select(x=>x with {LeftWins=49,Version="old"}).ToArray()).Reserve,"wrong version evidence discarded");
            var qualified=Select(odds.Select(x=>x with {LeftWins=52}).ToArray());
            Need(!qualified.Reserve&&qualified.Left!=qualified.Right,"qualified joint picks");
            Need(Select(odds.Select(x=>x with {LeftWins=0,Ties=100}).ToArray()).Reserve,"all draws cannot pass as a fair competitive fixture");
            var evidence=odds.Select(x=>x with {LeftWins=50}).ToArray();
            Need(FairPairing.Select(plan,pool6,evidence,"build1",reserve,3,1,2).Reserve,"draw streak rotates into the trusted pool");
            var admin=FairPairing.Select(plan with {Source=LineupSource.Admin},pool6,evidence,"build1",
                [pool6[1],pool6[0]],3,1);
            Need(admin is {Left:"d2",Right:"d1",Reason:"admin_pair"},"admin schedule ignores submitted decks and preserves order");
        }
        string[] home=["a","b"], away=["x","y"];
        var mirrorPlan=plan with{MirrorTeams=true,RegulationGames=8,OvertimeGames=8};
        Reject(()=>new SeriesLedger(mirrorPlan with {OvertimeGames=4}),"invalid_series_policy");
        var ledger=new SeriesLedger(mirrorPlan);
        var tables=Enumerable.Range(0,4).Select(i=>FairPairing.Mirror(79,i,home,away,new("d1","d2",false,"test"))).ToArray();
        Need(tables.Select(t=>t.First.Seed).Distinct().Count()==4,"independent board seeds");
        foreach(string id in home.Concat(away)){
            var games=tables.SelectMany(t=>new[]{t.First,t.Second}).Where(t=>t.SeatOne==id||t.SeatTwo==id).ToArray();
            Need(games.Length==4&&games.Count(g=>g.SeatOne==id)==2,"seat balance");
            Need(games.GroupBy(g=>g.SeatOne==id?g.SeatTwo:g.SeatOne).All(g=>g.Count()==2),"opponent balance");
        }
        foreach(var t in tables)
        {
            int n=ledger.Score.Games;
            ledger.Accept(Guid.NewGuid(),t.Board,2,1);
            Need(ledger.Score.Games==n,"no early leak");
            ledger.Accept(Guid.NewGuid(),t.Board,1,1);
        }
        Need(ledger.Score is {HomeUnits:8,AwayUnits:8,Complete:false,OvertimeBlocks:1},"each board cancels deck-only edge");
        Console.WriteLine("PASS simultaneous/alternate BP, consume/replace/shared, forced picks, timeout, BO and 2v2 side balance, reserve fallback");

        var reference=rules.Presets(MatchMode.StandardRanked);
        var decks=new Dictionary<string,PresetDto>{{"d1",reference[0]},{"d2",reference[1]}};
        var board=tables[0];var folder=Directory.CreateTempSubdirectory("twin-replay-");
        try
        {
            var journal=new MatchJournal(folder.FullName);
            var twin=new TwinBoard(board,MatchMode.StandardRanked,rules,decks,new(),journal);
            var a=twin.First;var b=twin.Second;
            Need(a.MatchId!=b.MatchId,"unique private match identities");
            int actions=0;
            string Position(StateSnapshotDto v)
            {
                var p=v.PlayerView;
                return JsonSerializer.Serialize(new{v.Version,v.Turn,v.ActiveSeat,v.Phase,v.WinnerSeat,v.EndReason,
                    hand=p.Hand,p.MulliganOffer,p.Choices,p.Secrets, own=p.Own with { DisplayName="" },
                    rival=p.Opponent with {DisplayName=""},v.LegalActions});
            }
            while(actions<500)
            {
                foreach(int slot in new[]{1,2})Need(Position(a.BuildSnapshot(slot))==Position(b.BuildSnapshot(slot)),
                    "identical observations after decision "+actions);
                if(a.Phase==MatchPhase.Finished)break;
                int side=a.BuildSnapshot(1).ActiveSeat;
                if(side==0)side=a.BuildSnapshot(1).LegalActions.Any(x=>x.Kind==ClientActionKind.Mulligan)?1:2;
                var view=a.BuildSnapshot(side);
                var move=PracticePilot.Choose(view)??throw new Exception("no deterministic decision");
                if(actions==2)Need(view.ActiveSeat==board.First.StartSeat,"first player is pinned");
                var first=a.ApplyAction(side,"play"+actions,a.Version,move.Intent());
                var second=b.ApplyAction(side,"play"+actions,b.Version,move.Intent());
                Need(first.Accepted&&second.Accepted&&JsonSerializer.Serialize(first.Events)==JsonSerializer.Serialize(second.Events),"same public events");
                actions++;
            }
            Need(a.Phase==MatchPhase.Finished&&b.Phase==MatchPhase.Finished&&actions>5,"pair played to completion");
            foreach(var game in new[]{a,b})Need(MatchJournal.Verify(journal.PathFor(game.MatchId),rules).Version==game.Version,"independent replay");
            Console.WriteLine($"PASS twin board complete, {actions} identical decisions, both player views each step, two verified journals");
        }
        finally{folder.Delete(true);}
    }
}
