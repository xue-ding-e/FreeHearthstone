// Small deterministic research baseline. It never opens a game client, network connection,
// player profile or ladder. Actors see RuleView only. Never feed hidden random state into a policy.
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using static SoloStone.Server.Protocol.ClientActionKind;

if(args is not [var path,var output,var train,var holdout] ||
    !int.TryParse(train,out int games) || games is <1 or >4096 ||
    !int.TryParse(holdout,out int blocks) || blocks is <1 or >4096 ||
    Directory.Exists(output) || File.Exists(output))throw new ArgumentException("Pass decks.txt new-output-dir train-games evaluation-seed-count");
var mode=MatchMode.WildRanked;
var rules=new RulesetCatalog();
var decks=File.ReadLines(path).Select(v=>v.Trim()).Where(v=>v.Length>0 && v[0]!='#')
    .Select(v=>DeckCodes.Decode(mode,v)).ToArray();
if(decks.Length<2 || decks.Length>16 || !decks[0].Cards.Contains("ICC_221"))throw new ArgumentException("Provide an ICC_221 deck followed by 1-15 opponents");
foreach(var deck in decks)rules.ValidateDeck(mode,DeckDraftEditor.Player(deck));
Directory.CreateDirectory(output);
string FileAt(string name)=>Path.Combine(output,name);
string Hash(byte[] blob)=>Convert.ToHexStringLower(SHA256.HashData(blob));
string Format(object v)=>JsonSerializer.Serialize(v,ProtocolJson.Options);
var random=new Random(18463);
string[] columns=["end_turn","mulligan","play","attack","power","enemy_hero","friendly_hero","enemy_minion","cost","lethal_attack","weapon_setup","other"];
double[] weights=[-3,0,0.6,0.4,0.2,0.45,-0.65,0.2,0.2,2.0,0.9,-0.4];
var initial=(double[])weights.Clone();
const double eta=.024;
File.WriteAllText(FileAt("plan.json"),Format(new{schema="fh.balance/1",identity=rules.Identity(mode),seed=18463,
    games,blocks,eta,columns,initial,deck_file=Hash(File.ReadAllBytes(path)),decks=decks.Select(d=>new{hero=d.HeroId,cards=d.Cards}),
    objective="REINFORCE terminal outcome, both seats. Evaluation freezes one policy and changes only ICC_221 duration."})+"\n");
using var log=new StreamWriter(FileAt("episodes.jsonl"),false,new UTF8Encoding(false));
static double[] Input(PlayerViewDto p,LegalActionDto a)
{
    double Test(bool ok)=>ok?1d:0d;
    var card=p.Hand.FirstOrDefault(c=>c.EntityId==a.SourceEntityId);
    var enemy=p.Opponent;
    int damage=p.Own.Board.Append(p.Own.Hero).FirstOrDefault(c=>c.EntityId==a.SourceEntityId)?.Attack??0;
    return [Test(a.Kind==EndTurn), Test(a.Kind==Mulligan),Test(a.Kind==PlayCard),Test(a.Kind==Attack),
        Test(a.Kind==HeroPower),Test(a.TargetEntityId==enemy.Hero.EntityId),Test(a.TargetEntityId==p.Own.Hero.EntityId),
        Test(enemy.Board.Any(c=>c.EntityId==a.TargetEntityId)),Math.Clamp((card?.Cost??0)/10d,0,1),
        Test(a.Kind==Attack && a.TargetEntityId==enemy.Hero.EntityId && damage>=enemy.Hero.Health+enemy.Hero.Armor),
        Test(card?.CardId=="ICC_221" && p.Own.Weapon!=null),Test(a.Kind is not (EndTurn or Mulligan or PlayCard or Attack or HeroPower))];
}
(int Reward,int Used,int Moves,int WeaponHealing,int WeaponAttacks) Episode(int seed,int first,int opponent,bool changed,bool learn)
{
    var one=DeckDraftEditor.Player(decks[0]) with {PlayerId="first",DisplayName="A"};
    var two=DeckDraftEditor.Player(decks[opponent]) with {PlayerId="second",DisplayName="B"};
    var treatment=changed?"weapon":"turn";
    var config=new RoomRulesDto(Profile:"evaluation",Tuning:new("evaluation",1,"evaluation",
        [new("ICC_221","lifesteal_duration",treatment)],new(),FirstSeat:first));
    var game=rules.CreateWithRules(mode,seed,one,two,config);
    var gradients=new[]{new double[columns.Length],new double[columns.Length]};
    var actions=new List<int>();
    int exposures=0,healing=0,attacks=0,appliedTurn=-1,weaponId=-1;
    while(game.Phase!=MatchPhase.Finished && actions.Count<700)
    {
        int seat=game.Phase==MatchPhase.Mulligan?(actions.Count==0?1:2):game.ActiveSeat;
        var view=game.View(seat);
        var legal=view.Actions.Where(o=>o.Kind!=Concede).ToArray();
        if(legal.Length==0)throw new InvalidDataException("empty legal action set");
        var rows=legal.Select(o=>Input(view.Player,o)).ToArray();
        var scores=rows.Select(row=>row.Zip(weights,(x,w)=>x*w).Sum()).ToArray();
        double high=scores.Max();
        var raw=scores.Select(v=>Math.Exp(v-high)).ToArray();
        double sum=raw.Sum();
        int pick=Array.IndexOf(scores,high);
        if(learn)
        {
            double draw=random.NextDouble()*sum;
            pick=0;
            while(pick+1<raw.Length && (draw-=raw[pick])>=0)pick++;
            for(int j=0;j<columns.Length;j++)
            {
                double avg=0;
                for(int k=0;k<rows.Length;k++)avg+=raw[k]*rows[k][j]/sum;
                gradients[seat-1][j]+=rows[pick][j]-avg;
            }
        }
        var action=legal[pick];
        if(seat==1 && view.Player.Hand.Any(h=>h.EntityId==action.SourceEntityId && h.CardId=="ICC_221"))
        {
            exposures++;
            appliedTurn=game.Turn;
            weaponId=view.Player.Own.Weapon?.EntityId??-1;
        }
        bool laterHit=seat==1 && action.Kind==Attack && action.SourceEntityId==view.Player.Own.Hero.EntityId &&
            appliedTurn>0 && game.Turn>appliedTurn && view.Player.Own.Weapon?.EntityId==weaponId;
        actions.Add(pick);
        game=game.Advance(seat,action.Intent()).Next;
        if(laterHit)
        {
            attacks++;
            // Net observed health on an unchanged weapon, not a claim of causal healing
            // for attacks into damage, armor, prevention or simultaneous triggers.
            healing+=game.View(1).Player.Own.Hero.Health-view.Player.Own.Hero.Health;
        }
    }
    if(game.Phase!=MatchPhase.Finished)throw new InvalidDataException("turn cap");
    int reward=game.WinnerSeat is 1?1:game.WinnerSeat is 2?-1:0;
    if(learn)for(int j=0;j<columns.Length;j++)
        weights[j]+=eta*reward*Math.Clamp(gradients[0][j]-gradients[1][j],-4,4);
    log.WriteLine(Format(new {stage=learn?"train":"evaluation",seed,first,opponent,treatment,reward,
        exposures,attacks,healing,turn=game.Turn,actions}));
    log.Flush();
    return(reward,exposures,actions.Count,healing,attacks);
}
for(int n=0;n<games;n++)Episode(40000+n,1+n%2,1+n%(decks.Length-1),false,true);
if(initial.SequenceEqual(weights) || weights.Any(w=>!double.IsFinite(w)))throw new Exception("training did not update weights");
File.WriteAllText(FileAt("checkpoint.json"),Format(new{columns,weights,seed=18463,games})+"\n");
var changes=new List<double>();int totalMoves=0,seen=0,either=0;
double before=0,after=0;
int controlHits=0,variantHits=0,controlNet=0,variantNet=0;
for(int i=0;i<blocks;i++)
{
    double delta=0;
    foreach(int seat in new[]{1,2})
    {
        var a=Episode(1000000+i,seat,1+i%(decks.Length-1),false,false);
        var b=Episode(1000000+i,seat,1+i%(decks.Length-1),true,false);
        controlHits+=a.WeaponAttacks;variantHits+=b.WeaponAttacks;
        controlNet+=a.WeaponHealing;variantNet+=b.WeaponHealing;
        totalMoves+=a.Moves+b.Moves;
        seen+=a.Used+b.Used;
        if(a.Used+b.Used>0)either++;
        before+=(1+a.Reward)/2d;
        after+=(1+b.Reward)/2d;
        delta+=(b.Reward-a.Reward)/4d;
    }
    changes.Add(delta);
}
var bootstrap=new Random(51291);
var samples=Enumerable.Range(0,2000).Select(_=>Enumerable.Range(0,changes.Count)
    .Average(_=>changes[bootstrap.Next(changes.Count)])).Order().ToArray();
var summary=Format(new{train_games=games,holdout_blocks=blocks,evaluation_games=blocks*4,
    evaluation_actions=totalMoves,exposures=seen,exposed_pairs=either,turn_points=before/(2*blocks),weapon_points=after/(2*blocks),
    controlHits,variantHits,controlNet,variantNet,
    paired_score_difference=changes.Average(),bootstrap_95=changes.Distinct().Count()>1?new[]{samples[49],samples[1949]}:null,
    nonzero_seed_blocks=changes.Count(x=>x!=0),changed_weights=initial.Zip(weights).Count(e=>e.First!=e.Second),
    limit="offline pipeline smoke only; conditional on this policy and these decks; no balance conclusion"});
File.WriteAllText(FileAt("summary.json"),summary+"\n");
Console.WriteLine(summary);
