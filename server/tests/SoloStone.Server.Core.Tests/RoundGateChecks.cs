using SoloStone.Server.Core.Competition;
using SoloStone.Server.Core;
using System.Text;

internal static class RoundGateChecks
{
    private static void Need(bool ok,string label) { if(!ok)throw new InvalidOperationException(label); }
    private static void Reject(Action test,string code)
    {
        try { test(); } catch(MatchException e) when(e.Code==code) { return; }
        throw new InvalidOperationException("expected "+code);
    }
    private static byte[] Example(string name)
    {
        using var input=typeof(RoundGateChecks).Assembly.GetManifestResourceStream(name+".v1.json")!;
        using var saved=new MemoryStream();input.CopyTo(saved);return saved.ToArray();
    }
    internal static void Run()
    {
        var now=DateTimeOffset.UnixEpoch;
        var pool=Enum.GetValues<Subject>().ToDictionary(s=>s,s=>Enumerable.Range(1,20).Select(i=>"id"+i).ToArray());
        var body=Example("duplicate-eight");
        var format=FormatFile.Read(body);
        Need(format.Series is {RegulationGames:8,OvertimeGames:8,MirrorTeams:true,SharedSelection:4},"sample mirror policy");
        Reject(()=>FormatFile.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("\"schema\": 1", "\"schema\": 1, \"schema\": 2"))),
            "invalid_tournament_format");
        Reject(()=>FormatFile.Read(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(body).Replace("paired_overtime","unsupported"))),
            "invalid_tournament_format");
        var pre=new RoundGate(format,pool,7,now);
        format.Draft[0]=format.Draft[0] with { Count=10 };
        pre.Move(1,0,"a",["id1"],now);
        pre.Move(2,1,"b",["id2"],now);
        pre.Move(2,2,"c",["id1","id2"],now);
        Need(pre.For(1).Draft is { Step:2, Resolved.Length:2, Submitted:false },"second sealed decision is hidden");
        pre.Move(1,2,"d",["id1","id3"],now);
        var sealedState=pre.For(1);
        Need(sealedState is { Phase:GatePhase.Build, Draft.Resolved.Length:4 } &&
            sealedState.Draft.Resolved[2].Applied.Length==4 && sealedState.Due==now.AddSeconds(180),"BP reaches timed build");
        var pack=sealedState.Draft!.Resolved[3];
        var allowed=pool[Subject.Card].Except(sealedState.Draft.Resolved[2].Applied).First();
        LineupDeck[] Menu(int side)=>Enumerable.Range(1,3).Select(k=>new LineupDeck(
            new DeckCandidate("d"+side+k,"side"+side,"c"+side+k,true),"id4",[allowed],
            [(side==1?pack.One:pack.Two).Single()])).ToArray();
        var invalid=Menu(1);
        invalid[0]=invalid[0] with{Cards=["id1"]};
        Reject(()=>pre.Register(1,"banned",invalid,now),"draft_violation");
        var wrongPack=Menu(2);
        foreach(var row in wrongPack)row.Packs[0]="unpicked";
        Reject(()=>pre.Register(2,"wrong-pack",wrongPack,now),"draft_violation");
        var first=Menu(1);
        pre.Register(1,"red",first,now);pre.Register(2,"blue",Menu(2),now);
        first[0]=first[0] with{Deck=first[0].Deck with{Key="changed"}};
        pre.SubmitLineup(2,"blue",now.AddSeconds(2));
        Need(pre.For(1) is { OwnLineup:null,Submitted:false,AvailableLineups.Length:1 },"sealed build privacy");
        Reject(()=>pre.LockedLineups(),"stage_not_locked");
        pre.Tick(now.AddSeconds(180));
        Need(pre.For(1) is {Phase:GatePhase.Confirm,OwnLineup:"red"},"timeout fills from legal prevalidated menu");
        Reject(()=>pre.Confirm(1,2,now.AddSeconds(181)),"stale_confirmation");
        pre.Confirm(1,1,now.AddSeconds(182));pre.Confirm(2,1,now.AddSeconds(184));
        pre.Reconcile(false,2);
        Need(pre.For(1).Phase==GatePhase.Locked && pre.LockedLineups().Length==6 &&
            pre.LockedLineups().All(row=>row.Key!="changed"),"locked gate survives disabling with a defensive snapshot");
        var duel=FormatFile.Read(Example("duel-four"));
        var pending=new RoundGate(duel,pool,7,now);
        pending.Reconcile(false,duel.Revision);
        Need(pending.For(1).Phase==GatePhase.Voided,"pending gate cancelled when feature suspended");
        var failed=new RoundGate(duel with{Draft=[]},pool,7,now);
        Need(failed.For(1).Due==null,"zero is unlimited");
        failed.Register(1,"alpha",[Menu(1)[0]],now);failed.Register(2,"bravo",[Menu(2)[0]],now);
        failed.SubmitLineup(1,"alpha",now);failed.SubmitLineup(2,"bravo",now);
        failed.Confirm(1,1,now);failed.Tick(now.AddSeconds(45));
        Need(failed.For(1) is { Phase:GatePhase.Forfeit, LostSide:2 },"confirmation cannot be fabricated on timeout");
        var voided=new RoundGate(FormatFile.Freeze(duel with{Draft=[],Series=duel.Series with { BuildSeconds=3 },
            OnBuildTimeout=BuildTimeout.SeededLineup}),pool,7,now);
        voided.Tick(now.AddSeconds(3));
        Need(voided.For(1).Phase==GatePhase.Voided,"no legal lineup on timeout means no game");
        Console.WriteLine("PASS tournament JSON, private draft to validated lineup, timed fallback, confirmation, lock and withdrawal");
    }
}
