using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone.Server.Core.Competition;

// All public IDs are opaque, bounded catalog keys. Internal seeds must never be sent
// to the active seats. A frozen draft can be replayed by feeding the same decisions.
public enum Subject { Hero, Card, Deck, Pack }
public enum Intent { Ban, Pick }
public enum Actors { One, Two, Alternating, Simultaneous }
public enum Control { Player, Random }
public enum Collision { Consume, Replace, Shared }
public enum TimeoutRule { Auto, Pass, Forfeit }
public sealed record PhaseRule(Subject Subject,Intent Intent,Actors Actors,int Count,int Seconds=0,
    Control Control=Control.Player,Collision Collision=Collision.Consume,TimeoutRule Timeout=TimeoutRule.Auto,int First=1);
public sealed record PhaseResult(int Number,PhaseRule Rule,string[] One,string[] Two,string[] Applied,string[] Supplements,
    bool OneAutomatic,bool TwoAutomatic);
public sealed record DraftView(int Step, bool Complete,int? Forfeited,DateTimeOffset? Due,bool MaySubmit,bool Submitted,
    string[] Choices,PhaseResult[] Resolved);

internal static class Draw
{
    public static string[] Take(long seed,string scope,IEnumerable<string> source,int count)
    {
        var items=source.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (count<0||items.Length<count) throw new MatchException("not_enough_candidates");
        // Domain separation makes simultaneous choices independent of packet arrival order.
        int nonce=0;
        for (int i=0;i<count;i++)
        {
            uint n=(uint)(items.Length-i);
            ulong limit=(1UL<<32)/n*n;
            uint random;
            do
            {
                string text=FormattableString.Invariant($"arena-draw-v1/{seed}/{scope}/{nonce++}");
                random=BinaryPrimitives.ReadUInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            }while(random>=limit);
            int j=i+(int)(random%n);
            (items[i],items[j])=(items[j],items[i]);
        }
        return items.Take(count).ToArray();
    }
}

public sealed class DraftSession
{
    private readonly object gate=new();
    private readonly long seed;
    private readonly PhaseRule[] steps;
    private readonly Dictionary<Subject,HashSet<string>> pools;
    private readonly Dictionary<int,string[]> sealedPicks=[];
    private readonly HashSet<int> automatic=[];
    private readonly List<PhaseResult> resolved=[];
    private readonly HashSet<string> usedRequests=new(StringComparer.Ordinal);
    private DateTimeOffset? due;
    private int? lost;
    private int step;
    private bool Done=>lost!=null||step==steps.Length;
    internal static void ValidateRules(PhaseRule[] rules)
    {
        int count=0;
        foreach(var rule in rules)
        {
            if(rule==null||!Enum.IsDefined(rule.Subject)||!Enum.IsDefined(rule.Intent)||!Enum.IsDefined(rule.Actors)||
                !Enum.IsDefined(rule.Control)||!Enum.IsDefined(rule.Timeout)||!Enum.IsDefined(rule.Collision)||
                rule.Count is <1 or >64 || rule.Seconds is <0 or >3600 ||rule.First is not (1 or 2)||
                rule.Collision==Collision.Shared&&rule.Intent!=Intent.Pick)
                throw new MatchException("invalid_bp_config");
            count+=rule.Actors==Actors.Alternating?rule.Count:1;
        }
        if(count>256)throw new MatchException("too_many_bp_steps");
    }
    public DraftSession(IEnumerable<PhaseRule> rules,IReadOnlyDictionary<Subject,string[]> catalog,long seed,DateTimeOffset now)
    {
        this.seed=seed;
        var plan=rules.Take(65).ToArray();
        if(plan.Length is <1 or >64||catalog.Count>4)throw new MatchException("invalid_bp_config");
        ValidateRules(plan);
        pools=[];
        foreach(var (subject,ids) in catalog)
        {
            if(!Enum.IsDefined(subject)||ids==null||ids.Length is <1 or >8192||ids.Any(id=>!GameSession.ValidId(id)) ||
                ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)throw new MatchException("invalid_candidate_list");
            pools.Add(subject,new HashSet<string>(ids,StringComparer.Ordinal));
        }
        var expanded=new List<PhaseRule>();
        foreach(var rule in plan)
        {
            if(!pools.ContainsKey(rule.Subject))throw new MatchException("invalid_bp_config");
            if(rule.Actors==Actors.Alternating)
                for(int i=0;i<rule.Count;i++)
                    expanded.Add(rule with { Count=1,Actors=(i+rule.First)%2==1?Actors.One:Actors.Two });
            else expanded.Add(rule);
        }
        steps=expanded.ToArray();
        foreach(var part in steps.GroupBy(v=>v.Subject))
            if(part.Sum(v=>v.Count*(v.Actors==Actors.Simultaneous?2:1))>pools[part.Key].Count)
                throw new MatchException("not_enough_candidates");
        Arm(now);
    }
    private static bool Acts(PhaseRule rule,int side)=>rule.Actors==Actors.Simultaneous ||
        (side==1 ? rule.Actors==Actors.One : rule.Actors==Actors.Two);
    public PhaseRule? Current { get { lock(gate) return Done ? null : steps[step]; } }
    public DraftView For(int side)
    {
        if(side is not (1 or 2))throw new MatchException("invalid_seat");
        lock(gate)
        {
            bool sent=sealedPicks.ContainsKey(side);
            bool active=!Done && !sent && Acts(steps[step],side);
            return new(step,Done,lost,due,active,sent,active?pools[steps[step].Subject].Order(StringComparer.Ordinal).ToArray():[],
                resolved.Select(v=>v with{One=v.One.ToArray(),Two=v.Two.ToArray(),Applied=v.Applied.ToArray(),
                    Supplements=v.Supplements.ToArray()}).ToArray());
        }
    }
    public void Submit(int side,int expectedStep,string request,IEnumerable<string> chosen,DateTimeOffset now)
    {
        lock(gate)
        {
            if(side is not (1 or 2)||!GameSession.ValidId(request))throw new MatchException("invalid_bp_request");
            if(!Done && due!=null && now>=due){AdvanceTime(now);throw new MatchException("bp_deadline");}
            if(Done||expectedStep!=step||!Acts(steps[step],side)||sealedPicks.ContainsKey(side)||
                usedRequests.Contains(side+"/"+request))throw new MatchException("stale_bp_selection");
            var rule=steps[step];
            var rows=chosen.Take(rule.Count+1).ToArray();
            if(rows.Length!=rule.Count||rows.Distinct(StringComparer.Ordinal).Count()!=rows.Length||
                rows.Any(id=>!pools[rule.Subject].Contains(id)))throw new MatchException("invalid_bp_choice");
            usedRequests.Add(side+"/"+request);
            sealedPicks[side]=rows.Order(StringComparer.Ordinal).ToArray();
            if(CompleteStep()){Resolve();Arm(now);}
        }
    }
    public bool AdvanceTime(DateTimeOffset now)
    {
        lock(gate)
        {
            if(Done||due==null||now<due)return false;
            var rule=steps[step];
            int[] missing=new[]{1,2}.Where(i=>Acts(rule,i)&&!sealedPicks.ContainsKey(i)).ToArray();
            if(rule.Timeout==TimeoutRule.Forfeit)
            {
                lost=missing.Length==2?0:missing.Single();
                due=null;sealedPicks.Clear();return true;
            }
            foreach(int side in missing)Auto(rule,side,rule.Timeout==TimeoutRule.Pass);
            Resolve();Arm(now);return true;
        }
    }
    private bool CompleteStep()=>Enumerable.Range(1,2).All(side=>!Acts(steps[step],side)||sealedPicks.ContainsKey(side));
    private void Auto(PhaseRule rule,int side,bool skip)
    {
        automatic.Add(side);
        sealedPicks[side]=skip?[]:Draw.Take(seed,$"draft/{step}/{side}",pools[rule.Subject],rule.Count);
    }
    private void Arm(DateTimeOffset now)
    {
        due=null;
        while(!Done)
        {
            var rule=steps[step];
            if(rule.Control==Control.Player)
            {due=rule.Seconds>0?now.AddSeconds(rule.Seconds):null;return;}
            for(int side=1;side<=2;side++)if(Acts(rule,side))Auto(rule,side,false);
            Resolve();
        }
    }
    private void Resolve()
    {
        var rule=steps[step];
        var candidates=pools[rule.Subject];
        var a=sealedPicks.GetValueOrDefault(1,[]);
        var b=sealedPicks.GetValueOrDefault(2,[]);
        var common=a.Intersect(b,StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var unique=a.Union(b,StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var extra=rule.Collision==Collision.Replace?Draw.Take(seed,$"fill/{step}",candidates.Except(unique),common.Length):[];
        // Both users banning the same card is one ban with Consume. Exclusive picks
        // resolve each conflict with reproducible priority and optional compensation.
        if(rule.Intent==Intent.Pick && rule.Collision!=Collision.Shared)
        {
            for(int i=0;i<common.Length;i++)
            {
                bool keepLeft=Draw.Take(seed,$"tie/{step}/{i}",["1","2"],1)[0]=="1";
                string[] Replace(string[] values)=>values.Where(k=>k!=common[i]).Concat(i<extra.Length?[extra[i]]:Array.Empty<string>()).ToArray();
                if(keepLeft)b=Replace(b);else a=Replace(a);
            }
        }
        foreach(var id in unique.Concat(extra))candidates.Remove(id);
        resolved.Add(new(step,rule,a,b,unique.Concat(extra).ToArray(),extra,automatic.Contains(1),automatic.Contains(2)));
        sealedPicks.Clear();automatic.Clear();step++;
    }
}
