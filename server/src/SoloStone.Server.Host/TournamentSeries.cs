using System.Security.Cryptography;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.Server.Host;

// Mutated only under the registry admission lock. Membership is by authenticated
// identity, not socket, so a reconnect never reopens a sealed decision or a timer.
internal sealed class TournamentSeries
{
    internal readonly string Id = Guid.NewGuid().ToString("N");
    internal readonly TournamentFormat Format;
    internal bool Ranked {get;}
    internal bool Custom {get;}
    internal bool Filed {get;set;}
    internal readonly List<PhaseResult[]> Drafts=[];
    internal readonly string Mode;
    internal readonly RoomRulesDto Policy;
    internal readonly RoomRulesDto Parent;
    internal readonly PlayerCardDto?[] Players;
    internal readonly long Seed = BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8));
    internal readonly TournamentPool Pool;
    private readonly SeriesLedger ledger;
    private readonly HashSet<int> ready = [];
    private readonly Dictionary<string,PresetDto>[] decks = [new(),new()];
    private readonly Dictionary<string,PresetDto> locked = new();
    private readonly Dictionary<string,string[]> automatic=new();
    private readonly string[][] eligible=[[],[]];
    private readonly string[][] labels = [[],[]];
    private readonly List<Guid> results = [];
    private RoundGate? gate;
    private DateTimeOffset? deadline;
    private int? winner;
    private string? reason;
    internal int Round {get; private set;}
    internal bool Frozen {get; private set;}
    internal DateTimeOffset? Ended {get; private set;}
    internal string Stage {get; private set;} = "forming";
    internal MatchRoom[] Tables {get; private set;} = [];
    internal bool Done => Ended != null;
    internal int? Winner => winner;
    internal IReadOnlyList<Guid> Results => results;
    internal SeriesScore Score => ledger.Score;
    internal BalancedPair Pair {get; private set;} = null!;
    internal PresetDto Deck(string key) => locked[key];
    internal int Slot(string id) => Array.FindIndex(Players,x=>x?.Id==id)+1;
    internal int Side(int slot) => slot <= Players.Length/2 ? 1 : 2;
    private bool Captain(int slot) => slot==1 || slot==Players.Length/2+1;
    private int Group => Format.Series.MirrorTeams?4:2;

    internal TournamentSeries(TournamentFormat format,string mode,RoomRulesDto policy,RoomRulesDto parent,
        TournamentPool pool,PlayerCardDto owner, DateTimeOffset now, bool builtIn=false)
    {
        Format=FormatFile.Freeze(format);
        Custom=!builtIn;
        Ranked=builtIn && MatchRating.Ranked(mode) && policy.Tuning==null;
        Mode=mode;
        Parent=parent;
        Policy=policy;
        Pool=pool;
        if (Format.Series.Source!=LineupSource.JointPool || policy.NeedsDraft())
            throw new MatchException("unsupported_tournament");
        Players=new PlayerCardDto?[Format.Series.MirrorTeams?4:2];
        Players[0]=owner;
        ledger=new SeriesLedger(Format.Series);
        deadline=now.AddMinutes(10);
        // Preflight capacity before listing the room. No live clock until all accept.
        _=new RoundGate(Format,Pool.Candidates(Format),Seed,now);
    }

    internal TournamentListing Listing()=>new(Id,Format.Title,Mode,Players.Select(x=>x?.Name??"").ToArray(),Stage,
        Format.Revision,Format.Series.RegulationGames,Format.Series.Tie==TiePolicy.Draw?0:Format.Series.OvertimeGames,
        Policy.Tuning?.Title??"默认规则",Ranked);

    internal void Join(PlayerCardDto player, int slot)
    {
        if(Stage!="forming" || slot<1 || slot>Players.Length || Players[slot-1]!=null || Slot(player.Id)!=0)
            throw new MatchException("slot_taken");
        Players[slot-1]=player;
    }

    internal void Stop(string code, DateTimeOffset now, int? side=null)
    {
        if(Done)return;
        Stage=side is 1 or 2 ? "forfeit" : "void";
        reason=code;
        winner=side is 1 or 2 ? 3-side : null;
        Ended=now;
        deadline=null;
        gate=null;
    }

    private void Draft(DateTimeOffset now)
    {
        ready.Clear();
        for(int i=0;i<2;i++) {decks[i].Clear();eligible[i]=[];labels[i]=[];}
        automatic.Clear();
        Stage="draft";
        locked.Clear();
        gate=new RoundGate(Format,Pool.Candidates(Format),unchecked(Seed + Round),now);
        Sync(now);
    }

    private void Sync(DateTimeOffset now)
    {
        var state=gate!.For(1);
        if(state.Phase==GatePhase.Build && Stage!="build")OfferBuilds(state.Draft?.Resolved??[],now);
        if(state.Phase==GatePhase.Confirm && Stage=="build")
        {
            foreach(int side in new[]{1,2})
            {
                string? key=gate.For(side).OwnLineup;
                if(key!=null && automatic.TryGetValue(key,out var names))
                    labels[side-1]=names.Select(k=>"自动 · "+Pool.Deck(k).Label).ToArray();
            }
        }
        deadline=state.Due;
        Stage=state.Phase switch {
            GatePhase.Draft=>"draft",GatePhase.Build=>"build",GatePhase.Confirm=>"confirm",
            GatePhase.Locked=>"locked",_=>"void"
        };
        if(state.Phase is GatePhase.Voided or GatePhase.Forfeit) Stop("deadline",now,state.LostSide);
    }

    private static string Entry(DeckCandidate deck) => deck.Author+"-"+deck.CanonicalId;
    // The timeout pool is deliberately restricted to server presets. A player's
    // private registration can only be used by the captain's explicit submission.
    private void OfferBuilds(PhaseResult[] results, DateTimeOffset now)
    {
        foreach(int side in new[]{1,2})
        {
            var rows=Pool.Presets.Values.Where(d=>d.Cards.Count>1).Select(d=>Pool.Inspect(d,side))
                .Where(d=>RoundGate.Allows(results,side,[d],Format.DecksPerTeam==1)).ToArray();
            eligible[side-1]=rows.Select(x=>x.Deck.Key).ToArray();
            if(Format.OnBuildTimeout!=BuildTimeout.SeededLineup || Format.Series.BuildSeconds==0)continue;
            int start=0,registered=0;
            while(start+Format.DecksPerTeam<=rows.Length && registered<64)
            {
                var lineup=rows.AsSpan(start++,Format.DecksPerTeam).ToArray();
                if(!RoundGate.Allows(results,side,lineup,true))continue;
                string key="auto-"+side+"-"+registered++;
                gate!.Register(side,key,lineup,now);
                automatic[key]=lineup.Select(x=>x.Deck.Key).ToArray();
                foreach(var row in lineup)locked[Entry(row.Deck)]=Pool.Presets[row.Deck.Key];
            }
        }
    }

    private void Submit(int side,TournamentRequest request, DateTimeOffset now)
    {
        if(request.Keys is not {Length:>=1 and <=8} ids || ids.Length!=Format.DecksPerTeam ||
            ids.Any(id=>!GameSession.ValidId(id)) || ids.Distinct().Count()!=ids.Length)
            throw new MatchException("invalid_lineup");
        var menu=decks[side-1];
        var lineup=ids.Select(id=>menu.GetValueOrDefault(id)??Pool.Presets.GetValueOrDefault(id)
            ??throw new MatchException("invalid_lineup")).ToArray();
        var inspected=lineup.Select(x=>Pool.Inspect(x,side)).ToArray();
        string entry="side-"+side;
        gate!.Register(side,entry,inspected,now);
        gate.SubmitLineup(side,entry,now);
        for(int i=0;i<lineup.Length;i++)locked[Entry(inspected[i].Deck)]=lineup[i];
        labels[side-1]=lineup.Select(x=>HeroNames.Chinese(x.HeroId)+" · "+x.Name).ToArray();
        Sync(now);
    }

    private void AddDeck(int side, LockDeckDto? input)
    {
        if(input==null || decks[side-1].Count>=16 || gate!.For(side).Submitted)throw new MatchException("invalid_lineup");
        var item=new PresetDto("custom","个人构筑 "+(decks[side-1].Count+1),
            input.HeroId,input.Cards,input.Sideboards){PortraitId=input.PortraitId};
        if(!GameSession.ValidId(item.HeroId))throw new MatchException("invalid_deck");
        var normalized=RulesetCatalog.NormalizeSeat(new("preview","preview",item.HeroId,item.Cards,item.Sideboards){PortraitId=item.PortraitId});
        item=item with {HeroId=normalized.HeroId,PortraitId=normalized.PortraitId};
        var row=Pool.Inspect(item,side);
        if(!RoundGate.Allows(gate!.For(side).Draft?.Resolved??[],side,[row],Format.DecksPerTeam==1))
            throw new MatchException("draft_violation");
        string key="personal-"+row.Deck.CanonicalId;
        if(!decks[side-1].TryAdd(key,item with {Id=key, HeroId=row.Hero}))
            throw new MatchException("duplicate_deck");
    }

    internal void Apply(int slot,TournamentRequest request,string key,DateTimeOffset now)
    {
        Tick(now);
        if(Done || request.Round!=Round || slot<1 || slot>Players.Length || Players[slot-1]==null)
            throw new MatchException("stage_closed");
        int side=Side(slot);
        switch(Stage,request.Action)
        {
            case ("forming","leave"):
                if(slot==1)Stop("cancelled",now);
                else {Players[slot-1]=null;ready.Clear();}
                return;
            case ("forming","ready") when Players.All(p=>p!=null):
                if(!ready.Add(slot))throw new MatchException("already_ready");
                if(ready.Count==Players.Length)Draft(now);
                return;
            case ("draft","move") when Captain(slot):
                if(request.Keys is not {Length:>=1 and <=64} || request.Keys.Any(id=>!GameSession.ValidId(id)))
                    throw new MatchException("invalid_bp_choice");
                gate!.Move(side,request.Step,key,request.Keys,now);
                Sync(now);
                return;
            case ("build","add"):
                AddDeck(side,request.Deck);
                return;
            case ("build","build") when Captain(slot):
                Submit(side,request,now);
                return;
            case ("confirm","confirm") when request.Revision==Format.Revision:
                if(!ready.Add(slot))throw new MatchException("already_ready");
                if(Enumerable.Range(1,Players.Length).Where(i=>Side(i)==side).All(ready.Contains))
                    gate!.Confirm(side,Format.Revision,now);
                Sync(now);
                if(Stage=="locked")
                {
                    Pair=FairPairing.Exchange(Format.Series,gate!.LockedLineups().Select(d=>d with {Key=Entry(d)}).ToArray(),Seed,Round/Group);
                    Drafts.Add(gate.For(1).Draft?.Resolved??[]);
                    Frozen=true;
                }
                return;
            case ("break","next"):
                if(!ready.Add(slot))throw new MatchException("already_ready");
                if(ready.Count==Players.Length)
                {
                    if(Round%Group==0)Draft(now);
                    else Stage="locked";
                }
                return;
            default: throw new MatchException("stage_closed");
        }
    }

    internal void Started(MatchRoom[] tables)
    {
        Tables=tables;
        Stage="playing";
        deadline=null;
        ready.Clear();
    }

    internal void Tick(DateTimeOffset now)
    {
        if(Done)return;
        if(Stage=="playing")
        {
            var all=Tables.Select(t=>t.Outcome()).ToArray();
            if(all.Any(x=>x.Closed&&!x.Done)) {Stop("table_cancelled",now);return;}
            if(!all.All(x=>x.Done))return;
            for(int i=0;i<Tables.Length;i++)
            {
                ledger.Accept(Tables[i].Id,Round,i+1,all[i].Winner);
                results.Add(Tables[i].Id);
            }
            Tables=[];
            Round++;
            if(Score.Complete)
            {
                Stage="complete"; Ended=now; winner=Score.Winner;
                return;
            }
            Stage="break";
            deadline=Format.Series.ConfirmSeconds==0 ? null : now.AddSeconds(Format.Series.ConfirmSeconds);
            return;
        }
        if(deadline==null || now<deadline)return;
        if(Stage=="forming") {Stop("expired",now);return;}
        if(Stage=="break")
        {
            var missing=Enumerable.Range(1,Players.Length).Except(ready).Select(Side).Distinct().ToArray();
            Stop("deadline",now,missing.Length==1?missing[0]:null);
            return;
        }
        gate!.Tick(now);
        Sync(now);
    }

    internal MatchRoom? Teammate(string id)
    {
        if(Stage!="playing" || Tables.Length!=2 || Slot(id)==0)return null;
        var own=Tables.Single(t=>t.SeatFor(id)!=0);
        return own.Outcome().Done ? Tables.Single(t=>t!=own) : null;
    }

    internal TournamentView View(string id, DateTimeOffset now)
    {
        int slot=Slot(id);
        if(slot==0)throw new MatchException("not_enrolled");
        int side=Side(slot);
        var state=gate?.For(side);
        var panel=state?.Draft is { } draft ? Pool.Panel(draft,gate!.Current,Captain(slot)&&Stage=="draft") : null;
        DraftChoice[]? pool=Stage=="build" && !state!.Submitted ?
            decks[side-1].Select(x=>TournamentPool.DeckLabel(x.Key,x.Value))
                .Concat(eligible[side-1].Select(Pool.Deck)).ToArray() : null;
        return new(Stage,[],Listing(),slot,side,Captain(slot),
            Stage is "draft" or "build" ? state!.Submitted : ready.Contains(slot),
            deadline.HasValue?Math.Max(0,(long)(deadline.Value-now).TotalMilliseconds):null,
            Round,Score.HomeUnits,Score.AwayUnits,Score.Games,Score.OvertimeBlocks,winner,panel,
            Format.DecksPerTeam,pool,labels[side-1],Teammate(id)?.Id.ToString("N"),Reason:reason,
            Schedule:TournamentFormats.Describe(Format));
    }
}
