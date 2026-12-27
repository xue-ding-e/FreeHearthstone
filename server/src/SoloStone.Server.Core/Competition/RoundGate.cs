using System.Text.Json;
using System.Text.Json.Serialization;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Core.Competition;

public enum GatePhase { Draft, Build, Confirm, Locked, Voided, Forfeit }
public enum BuildTimeout { SeededLineup, Forfeit, Void }
public sealed record TournamentFormat(int Schema,int Revision,string Id,string Title,SeriesPolicy Series,
    PhaseRule[] Draft,int DecksPerTeam=3,BuildTimeout OnBuildTimeout=BuildTimeout.SeededLineup);
public sealed record LineupDeck(DeckCandidate Deck,string Hero,string[] Cards,string[] Packs);
public sealed record GateView(GatePhase Phase, DateTimeOffset? Due, bool Submitted, DraftView? Draft,
    string[] AvailableLineups, string? OwnLineup, int? LostSide, int FormatRevision);

public static class FormatFile
{
    private static readonly JsonSerializerOptions Options=new(ProtocolJson.Options)
    {
        RespectRequiredConstructorParameters=true,
        Converters={new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower,allowIntegerValues:false)}
    };

    // The transport never accepts a serialized format from a player. This parser is
    // for the operator's format library. Admission snapshots the normalized value.
    public static TournamentFormat Read(ReadOnlySpan<byte> utf8)
    {
        if(utf8.Length is <2 or >65536)throw new MatchException("invalid_tournament_format");
        try
        {
            var value=JsonSerializer.Deserialize<TournamentFormat>(utf8,Options);
            return Freeze(value);
        }
        catch(JsonException){throw new MatchException("invalid_tournament_format");}
    }
    public static TournamentFormat Freeze(TournamentFormat? value)
    {
        if(value==null || value.Schema!=1 || value.Revision<1 || !GameSession.ValidId(value.Id) ||
            value.Id.Length>40 || string.IsNullOrWhiteSpace(value.Title) || value.Title.Length>60 ||
            value.Title.Any(char.IsControl) || value.Series==null || value.Draft is not { Length:<=64 } ||
            value.DecksPerTeam is <1 or >8 || !Enum.IsDefined(value.OnBuildTimeout) ||
            (value.Series.Source==LineupSource.JointPool ? value.Series.SharedSelection>2*value.DecksPerTeam :
                value.Draft.Length>0) ||
            value.Draft.Any(step=>step==null))throw new MatchException("invalid_tournament_format");
        FairPairing.Check(value.Series);
        DraftSession.ValidateRules(value.Draft);
        return value with { Draft=value.Draft.ToArray() };
    }
}

// Coordinator for one draft/build/confirmation boundary. This type has no network
// authority. The server supplies legal, version-bound deck metadata and candidate
// lineups. A seat chooses only a key. Never derive the Valid flag from player input.
public sealed class RoundGate
{
    private readonly object gate=new();
    private readonly TournamentFormat format;
    private readonly DraftSession? draft;
    private readonly long seed;
    private readonly Dictionary<int,Dictionary<string,LineupDeck[]>> menus = new() { [1]=new(),[2]=new() };
    private readonly Dictionary<int,string> submissions=[];
    private readonly HashSet<int> confirmations=[];
    private DateTimeOffset last;
    private DateTimeOffset? deadline;
    private GatePhase phase;
    private int? lost;
    public RoundGate(TournamentFormat format,IReadOnlyDictionary<Subject,string[]> catalog,long seed,DateTimeOffset now)
    {
        this.format=FormatFile.Freeze(format);
        this.seed=seed;last=now;
        if(this.format.Draft.Length>0) draft=new DraftSession(this.format.Draft,catalog,seed,now);
        phase=GatePhase.Draft;
        AfterDraft(now);
    }
    private static void Side(int side)
    {
        if(side is not (1 or 2))throw new MatchException("invalid_seat");
    }
    private static DateTimeOffset? End(DateTimeOffset now,int seconds)=>seconds==0?null:now.AddSeconds(seconds);
    private void Stop(int side)
    {
        phase=side==0?GatePhase.Voided:GatePhase.Forfeit;
        lost=side;
        deadline=null;
        submissions.Clear();
        confirmations.Clear();
        menus[1].Clear();menus[2].Clear();
    }
    private void AfterDraft(DateTimeOffset now)
    {
        if(phase!=GatePhase.Draft)return;
        var view=draft?.For(1);
        if(view?.Forfeited is int loser){Stop(loser);return;}
        if(view?.Complete==false){deadline=view.Due;return;}
        if(format.Series.Source!=LineupSource.JointPool){ConfirmAt(now);return;}
        phase=GatePhase.Build;
        deadline=End(now,format.Series.BuildSeconds);
    }
    private void ConfirmAt(DateTimeOffset now)
    {
        phase=GatePhase.Confirm;
        deadline=End(now,format.Series.ConfirmSeconds);
    }
    public PhaseRule? Current => draft?.Current;
    public GateView For(int side)
    {
        lock(gate)
        {
            Side(side);
            return new(phase,deadline,phase switch
                {GatePhase.Draft=>draft!.For(side).Submitted,GatePhase.Build=>submissions.ContainsKey(side),
                 GatePhase.Confirm or GatePhase.Locked=>confirmations.Contains(side),_=>false},
                draft?.For(side),phase==GatePhase.Build?menus[side].Keys.Order(StringComparer.Ordinal).ToArray():[],
                submissions.GetValueOrDefault(side),lost,format.Revision);
        }
    }
    public void Tick(DateTimeOffset now)
    {
        lock(gate)
        {
            if(now<last)throw new MatchException("clock_went_backwards");
            last=now;
            if(deadline==null || now<deadline)return;
            if(phase==GatePhase.Draft){draft!.AdvanceTime(now);AfterDraft(now);return;}
            int[] missing=new[]{1,2}.Where(side=>phase==GatePhase.Confirm?!confirmations.Contains(side):
                !submissions.ContainsKey(side)).ToArray();
            if(phase==GatePhase.Confirm || format.OnBuildTimeout==BuildTimeout.Forfeit)
            {Stop(missing.Length==1?missing[0]:0);return;}
            if(format.OnBuildTimeout==BuildTimeout.Void || missing.Any(side=>menus[side].Count==0)){Stop(0);return;}
            foreach(int side in missing)
                submissions[side]=Draw.Take(seed,"build/"+side,menus[side].Keys,1)[0];
            ConfirmAt(now);
        }
    }
    // A capability withdrawal before lock cancels all hidden decisions. A frozen
    // pair continues under its own rules and will be checked again next round.
    public void Reconcile(bool enabled,int activeRevision)
    {
        lock(gate)
            if(phase is GatePhase.Draft or GatePhase.Build or GatePhase.Confirm &&
                (!enabled || activeRevision!=format.Revision))Stop(0);
    }
    private void Require(int side,GatePhase expected,DateTimeOffset now)
    {
        Side(side);
        bool expired=deadline!=null&&now>=deadline;
        Tick(now);
        if(expired || phase!=expected)throw new MatchException("stage_closed");
    }
    public void Move(int side,int step,string request,string[] keys,DateTimeOffset now)
    {
        lock(gate)
        {
            Require(side,GatePhase.Draft,now);
            draft!.Submit(side,step,request,keys,now);
            AfterDraft(now);
        }
    }
    private static bool ValidIds(string[]? ids,int max)=> ids is { Length:>0 } && ids.Length<=max && ids.All(GameSession.ValidId);
    // All bans are global. Every forced pick must occur at least once in this
    // side's submitted lineup. A pack is a curated, server-resolved key.
    public void Register(int side,string key,LineupDeck[] lineup,DateTimeOffset now)
    {
        lock(gate)
        {
            Require(side,GatePhase.Build,now);
            if(!GameSession.ValidId(key)||menus[side].Count>=128||menus[side].ContainsKey(key)||
                submissions.ContainsKey(side)||lineup==null||lineup.Length!=format.DecksPerTeam||
                lineup.Any(row=>row?.Deck is not {Valid:true} ||!GameSession.ValidId(row.Deck.Key) ||
                    !GameSession.ValidId(row.Deck.CanonicalId)||!GameSession.ValidId(row.Hero)||
                    !ValidIds(row.Cards,128)||!ValidIds(row.Packs,128)) ||
                lineup.Select(row=>row.Deck.CanonicalId).Distinct().Count()!=lineup.Length ||
                lineup.Select(row=>row.Deck.Key).Distinct().Count()!=lineup.Length)
                throw new MatchException("invalid_lineup");
            if (!Allows(draft?.For(side).Resolved??[],side,lineup,true)) throw new MatchException("draft_violation");
            menus[side].Add(key,lineup.Select(row=>row with{Cards=row.Cards.ToArray(),Packs=row.Packs.ToArray()}).ToArray());
        }
    }
    public static bool Allows(IEnumerable<PhaseResult> results,int side,LineupDeck[] lineup,bool complete)
    {
            var tags=new Dictionary<Subject,HashSet<string>>
            {
                [Subject.Deck]=lineup.Select(d=>d.Deck.Key).ToHashSet(StringComparer.Ordinal),
                [Subject.Hero]=lineup.Select(d=>d.Hero).ToHashSet(StringComparer.Ordinal),
                [Subject.Card]=lineup.SelectMany(d=>d.Cards).ToHashSet(StringComparer.Ordinal),
                [Subject.Pack]=lineup.SelectMany(d=>d.Packs).ToHashSet(StringComparer.Ordinal)
            };
            foreach(var result in results)
            {
                var pool=tags[result.Rule.Subject];
                if(result.Rule.Intent==Intent.Ban?result.Applied.Any(pool.Contains):
                    complete && (side==1?result.One:result.Two).Any(id=>!pool.Contains(id)))
                    return false;
            }
            return true;
    }
    public void SubmitLineup(int side,string key,DateTimeOffset now)
    {
        lock(gate)
        {
            Require(side,GatePhase.Build,now);
            if(!menus[side].ContainsKey(key) || !submissions.TryAdd(side,key))throw new MatchException("invalid_lineup");
            if(submissions.Count==2)ConfirmAt(now);
        }
    }
    public void Confirm(int side,int revision,DateTimeOffset now)
    {
        lock(gate)
        {
            Require(side,GatePhase.Confirm,now);
            if(revision!=format.Revision || !confirmations.Add(side))throw new MatchException("stale_confirmation");
            if(confirmations.Count==2){phase=GatePhase.Locked;deadline=null;}
        }
    }
    public DeckCandidate[] LockedLineups()
    {
        lock(gate)
        {
            if(phase!=GatePhase.Locked)throw new MatchException("stage_not_locked");
            if(format.Series.Source!=LineupSource.JointPool)return [];
            return new[]{1,2}.SelectMany(side=>menus[side][submissions[side]]).Select(x=>x.Deck).ToArray();
        }
    }
}
