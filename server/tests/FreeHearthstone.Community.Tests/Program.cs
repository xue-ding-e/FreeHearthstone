using FreeHearthstone.Community;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using System.Text.Json;

if(SabberStoneCore.Model.OfflinePoolPolicy.Load().ActiveMetaId!="black-empire")
{
    var demo=new PuzzleLibrary();
    try {PuzzleRun.Create(demo.Open("01-sunrise"));throw new Exception("legacy engine admitted later card");}
    catch(MatchException e) when(e.Code=="unsupported_card:DMF_058"){}
    var basic=PuzzleRun.Create(demo.Open("03-twins"));
    var opt=Array.FindIndex(basic.View().Options,x=>x.Kind==ClientActionKind.PlayCard);
    basic.Play(opt);
    if(basic.Status!="solved")throw new Exception("legacy mirror");
    Console.WriteLine("PASS historical pool isolation and mirror replay");
    return;
}
int checks=0;
void Verify(bool ok,string label){checks++;if(!ok)throw new Exception(label);}
void Reject(Action action,string label)
{
    try{action();}
    catch(MatchException){checks++;return;}
    throw new Exception(label);
}
string Save(PuzzleView state)=>JsonSerializer.Serialize(state,PuzzleDocument.Json);
PuzzleSpec Open(int n)=>PuzzleDocument.Read(File.ReadAllText(Directory.GetFiles(
    Path.Combine(AppContext.BaseDirectory,"examples"),n.ToString("00")+"-*.json").Single()));
for(int i=1;i<=8;i++)
{
    var doc=Open(i);
    var run=PuzzleRun.Create(doc);
    var first=run.View();
    Console.WriteLine($"{i} {doc.Title} {first.Status} hand={string.Join(',',first.Player.Hand.Select(x=>x.CardId))} options={first.Options.Length}");
    Verify(first.Status=="playing","premature verdict");
    Verify(first.Player.Hand.Select(c=>c.CardId).SequenceEqual(i==8?doc.Two.Hand:doc.One.Hand),"starting hand");
    int Move(string? card=null,bool mine=false,ClientActionKind kind=ClientActionKind.PlayCard)
    {
        var view=run.View();
        int source=card==null?0:view.Player.Hand.Single(c=>c.CardId==card).EntityId;
        int target=mine?view.Player.Own.Hero.EntityId:view.Player.Opponent.Hero.EntityId;
        var index=Array.FindIndex(view.Options,m=>m.Kind==kind && (source==0 || m.SourceEntityId==source) &&
            (m.TargetEntityId==target || m.TargetEntityId==0));
        Verify(index>=0,"missing action "+card);
        run.Play(index);
        return index;
    }
    switch(i)
    {
        case 1:Move("DMF_058");Move("CS2_008");break;
        case 2:Move("CS2_032");break;
        case 3:Move("CS2_120");break;
        case 4:Move(null,true,ClientActionKind.HeroPower);Move(null,false,ClientActionKind.EndTurn);break;
        case 5:
            Move("CS2_023");
            Verify(run.View().Player.Hand.Select(c=>c.CardId).SequenceEqual(["CS2_029","CS2_120"]),"draw order");
            break;
        case 6:Move("EX1_277");Verify(run.View().RollsUsed==3,"forced random stream");break;
        case 7:
            Verify(first.Player.Opponent.SecretCount==1 && !Save(first).Contains("EX1_287"),"only own perspective");
            Move("CS2_023");Move("CS2_029");break;
        case 8:Move("CS2_029");break;
    }
    Verify(run.Status=="solved", $"wrong verdict: {i} {run.Reason} hp={run.View().Player.Opponent.Hero.Health}");
    var final=run.View();
    string code=run.Share();
    var opened=PuzzleDocument.Read(code);
    Verify(Save(PuzzleRun.Replay(opened,run.Id,final.Path).View())==Save(final),"replay drift");
    Verify(PuzzleRun.Create(opened).Share()==code,"canonical round trip");
    Reject(()=>run.Play(0),"played after success");
    Reject(()=>PuzzleRun.Replay(doc,"bad",final.Path),"wrong engine");
    Reject(()=>PuzzleDocument.Read(code[..12]+(code[12]=='x'?"y":"x")+code[13..]),"bad share");
    Verify(Save(final)==Save(run.View()),"mutation on failed action");
    Console.WriteLine($"PASS {doc.Title} {string.Join(',',final.Path)} {run.Status} {run.Id[..8]}");
}
var baseCase=Open(1);
var armed=baseCase with{One=baseCase.One with{Armor=9,Weapon="CS2_106",Board=[new(){Card="CS2_182",Damage=2,Shield=true,Taunt=true,Ready=false}],Quest=new(){Card="UNG_942",Progress=1}},Effects=["lasting-poison"]};
var armedView=PuzzleRun.Create(armed).View();
Verify(armedView.OwnQuest?.Progress==1 && armedView.Player.Own.Hero.Armor==9 && armedView.Player.Own.Weapon!=null &&
    armedView.Player.Own.Board is [{Health:3,DivineShield:true,Taunt:true,Exhausted:true}],"weapon, quest and unit overrides");
var invalid=new[]{baseCase with {First=3},baseCase with {Limit=97},baseCase with {Effects=["code"]},
    baseCase with {One=baseCase.One with{Secrets=["CS2_008"]}},baseCase with {Engine="mismatched"},
    baseCase with {One=baseCase.One with {Hand=["Fake"]}},baseCase with {Goal=new(){Type="position"}},
    baseCase with {Rolls=[new(){Bound=2,Index=2}]}};
foreach(var spec in invalid)Reject(()=>PuzzleRun.Create(spec),"bad spec");
Reject(()=>PuzzleDocument.Read("""{"schema":"fh.puzzle/1","schema":"other"}"""),"duplicate keys");
Reject(()=>PuzzleDocument.Read(new string('x',32769)),"cap");
var failure=PuzzleRun.Create(baseCase);
failure.Play(Array.FindIndex(failure.View().Options,o=>o.Kind==ClientActionKind.EndTurn));
Verify(failure.Status=="failed" && failure.Reason=="turn_limit","failed case");
Console.WriteLine($"PASS {checks} community checks");
