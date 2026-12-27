using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone.Server.Core.Competition;

public enum TiePolicy { Draw, PairedOvertime }
public enum LineupSource { PublicReserve, Admin, JointPool }
public sealed record SeriesPolicy(int RegulationGames, TiePolicy Tie, int OvertimeGames=2, int BuildSeconds=0,
    int ConfirmSeconds=90, int MinimumSamples=80, int MaximumEdgeBps=1000, int SharedSelection=4,
    LineupSource Source=LineupSource.JointPool, bool MirrorTeams=false, int MaximumDrawBps=2000,
    int ReserveAfterTiedBlocks=2);
public sealed record DeckCandidate(string Key,string Author,string CanonicalId,bool Valid);
public sealed record PairEvidence(string Left,string Right,int Samples,int LeftWins,int Ties,string Version);
public sealed record BalancedPair(string Left,string Right,bool Reserve,string Reason);
public sealed record TablePlan(int Board,int Table,string SeatOne,string SeatTwo,string DeckOne,string DeckTwo,
    int StartSeat,long Seed);
public sealed record BoardPlan(int Board,TablePlan First,TablePlan Second);
public sealed record SeriesScore(int Games,int HomeUnits,int AwayUnits,int OvertimeBlocks,bool Complete,int? Winner);

public static class FairPairing
{
    public static void Check(SeriesPolicy plan)
    {
        // Only a full rotation balances each seat against each opposing player.
        int group=plan.MirrorTeams?8:2;
        if(!Enum.IsDefined(plan.Source)||!Enum.IsDefined(plan.Tie)||plan.RegulationGames is <2 or >100 ||
            plan.RegulationGames%group!=0 || plan.OvertimeGames<group || plan.OvertimeGames>32 || plan.OvertimeGames%group!=0 ||
            plan.BuildSeconds is <0 or >86400||plan.ConfirmSeconds is <0 or >3600 ||
            plan.MinimumSamples is <1 or >1000000||plan.MaximumEdgeBps is <0 or >2500||
            plan.SharedSelection is <2 or >16 || plan.MaximumDrawBps is <0 or >10000 ||
            plan.ReserveAfterTiedBlocks is <0 or >128)throw new MatchException("invalid_series_policy");
    }

    // Risk is estimated before selecting a pair, not after seeing the tournament's results.
    // Evidence is scoped to one engine/card/rules revision. Missing evidence never means even.
    public static BalancedPair Select(SeriesPolicy plan,IEnumerable<DeckCandidate> submitted,IEnumerable<PairEvidence> evidence,
        string version,IEnumerable<DeckCandidate> reserve,long seed,int block,int tiedBlocks=0)
    {
        Check(plan);
        if(!GameSession.ValidId(version)||block<0||tiedBlocks<0)throw new MatchException("invalid_selection_version");
        var records=evidence.Take(50001).ToArray();
        if(records.Length>50000)throw new MatchException("excessive_pair_evidence");
        records=records.Where(r=>r!=null&&r.Version==version).ToArray();
        BalancedPair? Pick(IEnumerable<DeckCandidate> candidates, bool fallback)
        {
            var active=candidates.Take(65).ToArray();
            if(active.Length>64||active.Any(d=>d==null||!GameSession.ValidId(d.Key)||!GameSession.ValidId(d.CanonicalId))||
                active.Select(d=>d.Key).Distinct().Count()!=active.Length)throw new MatchException("invalid_candidate_list");
            var pool=active.Where(d=>d.Valid).GroupBy(d=>d.CanonicalId,StringComparer.Ordinal)
                .Select(g=>g.OrderBy(v=>v.Key,StringComparer.Ordinal).First()).OrderBy(d=>d.Key,StringComparer.Ordinal).ToArray();
            int wanted=fallback?pool.Length:plan.SharedSelection;
            if(wanted<2||pool.Length<wanted)return null;
            var sample=Draw.Take(seed,$"pool/{block}/{fallback}",pool.Select(d=>d.Key),pool.Length);
            var keys=sample.Take(wanted).ToHashSet(StringComparer.Ordinal);
            var accepted=new List<(string A,string B)>();
            for(int i=0;i<pool.Length;i++)for(int j=i+1;j<pool.Length;j++)
            {
                var one=pool[i];var two=pool[j];
                if(!keys.Contains(one.Key)||!keys.Contains(two.Key))continue;
                var stats=records.Where(r=>r.Left==one.CanonicalId&&r.Right==two.CanonicalId ||
                    r.Left==two.CanonicalId&&r.Right==one.CanonicalId).ToArray();
                if(stats.Length!=1)continue;
                var p=stats[0];
                if(p.Samples<plan.MinimumSamples||p.LeftWins<0||p.Ties<0||p.LeftWins+(long)p.Ties>p.Samples)continue;
                // All draws also average 50%. Reject a low-information match-up.
                if((long)p.Ties*10000>(long)p.Samples*plan.MaximumDrawBps)continue;
                // Use integer half-points, no architecture-dependent rounding at the admission edge.
                if(Math.Abs(2L*p.LeftWins+p.Ties-p.Samples)*5000L>(long)p.Samples*plan.MaximumEdgeBps)continue;
                accepted.Add((one.Key,two.Key));
            }
            if(accepted.Count==0)return null;
            var pair=Draw.Take(seed,$"paired/{block}",accepted.Select(x=>x.A+"/"+x.B),1)[0].Split('/');
            return new(pair[0],pair[1],fallback,fallback?"qualified_reserve":"qualified_pool");
        }
        bool escalate=plan.ReserveAfterTiedBlocks>0 && tiedBlocks>=plan.ReserveAfterTiedBlocks;
        if(!escalate && plan.Source==LineupSource.JointPool && Pick(submitted,false) is {} chosen)return chosen;
        var backup=reserve.Take(65).ToArray();
        if(!escalate && plan.Source==LineupSource.Admin)
        {
            if (backup.Length!=2 || backup.Any(d=>d==null||!d.Valid||!GameSession.ValidId(d.Key)||!GameSession.ValidId(d.CanonicalId)))
                throw new MatchException("invalid_admin_pair");
            // Preserve the administrator's order. An explicitly identical deck is
            // fair by design. A distinct pair still needs evidence.
            if (backup[0].Key==backup[1].Key && backup[0].CanonicalId!=backup[1].CanonicalId)
                throw new MatchException("invalid_admin_pair");
            if (backup[0].CanonicalId==backup[1].CanonicalId)
                return new(backup[0].Key,backup[0].Key,true,"admin_mirror");
            if (Pick(backup,true)!=null) return new(backup[0].Key,backup[1].Key,true,"admin_pair");
        }
        if (escalate && backup.Length==2 && backup[0]!=null && backup[0]==backup[1]) backup=[backup[0]];
        if(Pick(backup,true) is {} trusted)return trusted;
        var neutral=backup.Where(d=>d.Valid&&GameSession.ValidId(d.Key)&&GameSession.ValidId(d.CanonicalId))
            .Select(d=>d.Key).ToArray();
        if(neutral.Length==0)throw new MatchException("no_qualified_reserve");
        string mirror=Draw.Take(seed,$"mirror/{block}",neutral,1)[0];
        return new(mirror,mirror,true,"same_deck_mirror");
    }

    // In an exchange series both teams consent to playing each other's
    // submitted builds. This is independent of qualification for an evidence-based pool.
    public static BalancedPair Exchange(SeriesPolicy plan, DeckCandidate[] locked, long seed, int block)
    {
        Check(plan);
        if (plan.Source != LineupSource.JointPool || locked.Length < plan.SharedSelection ||
            locked.Any(d => !d.Valid || !GameSession.ValidId(d.Key)) || block < 0)
            throw new MatchException("invalid_lineup");
        var pool = Draw.Take(seed, $"exchange/{block}", Enumerable.Range(0, locked.Length)
            .Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)), plan.SharedSelection);
        var pair = Draw.Take(seed, $"tables/{block}", pool, 2);
        return new(locked[int.Parse(pair[0])].Key, locked[int.Parse(pair[1])].Key, false, "joint_exchange");
    }

    // A block has four boards (eight games). Each board runs two simultaneous tables.
    // Seat one is Home on the first table only. The same scenario is viewed by opposite
    // teams. Seeds never repeat across boards. Table results remain private until both close.
    public static BoardPlan Mirror(long seriesSeed,int board,string[] home,string[] away,BalancedPair decks,int start=1)
    {
        if(board<0 || start is not (1 or 2) || home.Length!=2||away.Length!=2||
            home.Concat(away).Any(id=>!GameSession.ValidId(id))||home.Concat(away).Distinct().Count()!=4 ||
            !GameSession.ValidId(decks.Left)||!GameSession.ValidId(decks.Right))throw new MatchException("invalid_mirror_input");
        int a=board%2,b=1-a,x=(board/2+board)%2,y=1-x;
        // AX/YB, BY/XA, AY/XB, BX/YA. Each player has an equal number of each seat.
        long seed=BinaryPrimitives.ReadInt64LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(
            FormattableString.Invariant($"arena-table-v1/{seriesSeed}/{board}"))));
        return new(board,new(board,1,home[a],away[x],decks.Left,decks.Right,start,seed),
            new(board,2,away[y],home[b],decks.Left,decks.Right,start,seed));
    }
}

public sealed class SeriesLedger
{
    private readonly SeriesPolicy plan;
    private readonly object gate=new();
    private readonly Dictionary<(int Board,int Table),int> record=[];
    private readonly Dictionary<Guid,(int Board,int Table,int Outcome)> seen=[];
    private int games,home,away,blocks,boardIndex;
    private bool complete;
    public SeriesLedger(SeriesPolicy plan){FairPairing.Check(plan);this.plan=plan;}
    public SeriesScore Score {get {lock(gate)return Snapshot();}}
    private SeriesScore Snapshot()=>new(games,home,away,blocks,complete,!complete?null:home==away?0:home>away?1:2);
    // Score units are doubled. No individual score or winner can leak across a two-table barrier.
    public SeriesScore Accept(Guid match,int board,int table,int winner)
    {
        lock(gate)
        {
            if(match==Guid.Empty||winner is <0 or >2||board<0||table<1||table>(plan.MirrorTeams?2:1))
                throw new MatchException("invalid_result");
            if(seen.TryGetValue(match,out var duplicate))
                return duplicate==(board,table,winner)?Snapshot():throw new MatchException("conflicting_result");
            if(complete||board!=boardIndex||record.ContainsKey((board,table)))throw new MatchException("out_of_order_result");
            seen[match]=(board,table,winner);
            record.Add((board,table),winner);
            if(plan.MirrorTeams&&(!record.ContainsKey((board,1))||!record.ContainsKey((board,2))))return Snapshot();
            for(int t=1;t<=(plan.MirrorTeams?2:1);t++)
            {
                int homeSeat=plan.MirrorTeams?t:board%2+1;
                int units=record[(board,t)]==0?1:record[(board,t)]==homeSeat?2:0;
                home+=units;away+=2-units;games++;
            }
            boardIndex++;
            if(games==plan.RegulationGames+blocks*plan.OvertimeGames)
            {
                if(home!=away||plan.Tie==TiePolicy.Draw)complete=true;
                else blocks++;
            }
            return Snapshot();
        }
    }
}
