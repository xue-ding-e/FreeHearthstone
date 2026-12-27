using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.Server.Host;

internal sealed partial class MatchRegistry
{
    private readonly ArenaClocks eventClock=new();
    private readonly TournamentBook seriesBook;
    private readonly Dictionary<string,TournamentSeries> events=new(StringComparer.Ordinal);
    private readonly Dictionary<(MatchMode Mode,RoomRulesDto Policy),TournamentPool> pools=[];
    private readonly Dictionary<string,string> lastEvent=new(StringComparer.Ordinal);
    private TournamentSeries? ActiveEvent(string id) => events.Values.FirstOrDefault(e=>!e.Done && e.Slot(id)>0);
    private bool Enrolled(Peer p) => p.Identity!=null && ActiveEvent(p.Identity.Id)!=null;

    private TournamentFormat? lastFormat;
    private byte[]? lastDefinition;

    private TournamentFormat? CustomFormat()
    {
        if(options.DataDirectory==null)return null;
        var file=new FileInfo(Path.Combine(options.DataDirectory,"tournament.v1.json"));
        if(!file.Exists)return null;
        if(file.Length is <2 or >65536 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new MatchException("invalid_tournament_format");
        var bytes=File.ReadAllBytes(file.FullName);
        if(lastDefinition!=null && bytes.AsSpan().SequenceEqual(lastDefinition))return lastFormat;
        var next=FormatFile.Read(bytes);
        if(lastFormat!=null && next.Revision<=lastFormat.Revision)throw new MatchException("stale_tournament_format");
        lastDefinition=bytes;
        lastFormat=next;
        return next;
    }

    private void SweepEvents()
    {
        var now=eventClock.Now;
        TournamentFormat? active=null;
        if(events.Values.Any(e=>e.Custom && !e.Frozen && !e.Done))
            try {active=CustomFormat();}
            catch(Exception ex) when(ex is IOException or MatchException or UnauthorizedAccessException) { }
        foreach(var e in events.Values.ToArray())
        {
            if(e.Ended is { } ended)
            {
                FileEvent(e);
                if(e.Filed && now-ended>TimeSpan.FromMinutes(30))
                {
                    events.Remove(e.Id);
                    foreach(var p in e.Players.OfType<PlayerCardDto>())
                        if(lastEvent.GetValueOrDefault(p.Id)==e.Id)lastEvent.Remove(p.Id);
                }
                continue;
            }
            try
            {
                if(!e.Frozen && (!Accepting || e.Parent!=Platform || !competition.Allows(e.Policy) ||
                    e.Custom && (e.Format.Id!=active?.Id || e.Format.Revision!=active.Revision)))
                    e.Stop("policy_changed",now);
                e.Tick(now);
                if(e.Done)FileEvent(e);
            }
            catch(Exception ex) when(ex is not OutOfMemoryException) {e.Stop("adjudication_required",now);}
        }
    }

    private void FileEvent(TournamentSeries e)
    {
        if(e.Filed)return;
        try {seriesBook.Record(e);e.Filed=true;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or MatchException)
        {
            // Preserve the original result for a later retry. Never partially update ratings.
        }
    }

    private TournamentSeries CreateEvent(Peer peer, TournamentRequest q)
    {
        if(events.Values.Count(e=>!e.Done)>=64)throw new MatchException("server_full");
        var format=q.Format switch {
            "duel"=>TournamentFormats.Standard(false,false),
            "twin"=>TournamentFormats.Standard(true),
            "custom"=>CustomFormat()??throw new MatchException("invalid_tournament_format"),
            _=>throw new MatchException("invalid_tournament_format")
        };
        if(q.Mode is not ("standard_casual" or "wild_casual" or "standard_ranked" or "wild_ranked"))
            throw new MatchException("unsupported_mode");
        var mode=MatchModeCodec.Parse(q.Mode);
        if(!peer.Negotiated!.Contains(RulesetIdentity.IdFor(mode)))throw new MatchException("ruleset_mismatch");
        var requested=q.Profile==null?null:new RoomRulesDto(Profile:q.Profile,RequestedRevision:q.Revision);
        var policy=MatchRoom.EffectivePolicy(mode,competition.Resolve(q.Mode,requested),Platform,catalog);
        TournamentPool pool;
        if(requested!=null)pool=new(catalog,mode,policy);
        else if(!pools.TryGetValue((mode,Platform),out pool!))
        {
            if(pools.Count>=4)pools.Clear();
            pools[(mode,Platform)]=pool=new(catalog,mode,policy);
        }
        var e=new TournamentSeries(format,q.Mode,policy,Platform,pool,peer.Identity!,eventClock.Now,q.Format!="custom");
        events.Add(e.Id,e);
        return e;
    }

    private void Tournament(Peer peer,ProtocolEnvelope msg)
    {
        var q=msg.Read<TournamentRequest>();
        lock(admission)
        {
            if(peer.Room!=null)throw new MatchException("player_busy");
            var player=peer.Identity!;
            SweepEvents();
            var e=ActiveEvent(player.Id);
            if(q.Action is "create" or "join")
            {
                if(!Accepting || Reserved(peer) || IsObserver(player.Id))throw new MatchException("player_busy");
                if(q.Action=="create")e=CreateEvent(peer,q);
                else
                {
                    if(q.Event==null || !events.TryGetValue(q.Event,out e) || e.Done ||
                        !peer.Negotiated!.Contains(RulesetIdentity.IdFor(MatchModeCodec.Parse(e.Mode))))
                        throw new MatchException("stage_closed");
                    e.Join(player,q.Slot);
                }
                lastEvent[player.Id]=e.Id;
            }
            else if(q.Action=="dismiss")
            {
                if(e!=null || q.Event!=lastEvent.GetValueOrDefault(player.Id))throw new MatchException("stage_closed");
                lastEvent.Remove(player.Id);
            }
            else if(q.Action!="view")
            {
                if(e==null || e.Id!=q.Event)throw new MatchException("stage_closed");
                e.Apply(e.Slot(player.Id),q,msg.RequestId!,eventClock.Now);
                if(e.Slot(player.Id)==0){lastEvent.Remove(player.Id);e=null;}
                if(e?.Stage=="locked")
                {
                    try {OpenTables(e,peer,msg.RequestId!);}
                    catch {e.Stop("opening_failed",eventClock.Now);throw;}
                    return;
                }
            }
            if(e==null && lastEvent.TryGetValue(player.Id,out string? last)) e=events.GetValueOrDefault(last);
            var view=e?.View(player.Id,eventClock.Now) ?? new TournamentView("list",
                events.Values.Where(x=>x.Stage=="forming" && peer.Negotiated!.Contains(RulesetIdentity.IdFor(MatchModeCodec.Parse(x.Mode))))
                    .Select(x=>x.Listing()).Take(64).ToArray(),Formats:AvailableFormats(),
                    Standings:seriesBook.Standings(player.Id),History:seriesBook.History(player.Id));
            peer.Send(ProtocolMessageTypes.Tournament,view,msg.RequestId);
        }
    }

    private string[] AvailableFormats()
    {
        try {return CustomFormat() is { } f ? ["duel","twin",f.Title] : ["duel","twin"];}
        catch(Exception ex) when(ex is MatchException or IOException or UnauthorizedAccessException){return ["duel","twin"];}
    }

    private void OpenTables(TournamentSeries e, Peer actor,string request)
    {
        var roster=e.Players.Select(x=>x!).ToArray();
        var missing=roster.Where(x=>!online.ContainsKey(x.Id)).Select(x=>e.Side(e.Slot(x.Id))).Distinct().ToArray();
        if(missing.Length>0)
        {
            e.Stop("offline_at_lock",eventClock.Now,missing.Length==1?missing[0]:null);
            actor.Send(ProtocolMessageTypes.Tournament,e.View(actor.Identity!.Id,eventClock.Now),request);
            return;
        }
        var people=roster.ToDictionary(x=>x.Id,x=>online[x.Id]);
        if(people.Values.Any(p=>p.Room!=null || !p.Negotiated!.Contains(RulesetIdentity.IdFor(MatchModeCodec.Parse(e.Mode)))))
            throw new MatchException("player_busy");
        if(rooms.Count+roster.Length/2>256)throw new MatchException("server_full");
        // The same rule, deck order and starting seat are used on both tables.
        // Opposite teams occupy seat one. No client supplies a room seed or a result.
        TablePlan[] plans;
        if(roster.Length==4)
        {
            var mirror=FairPairing.Mirror(e.Seed,e.Round,[roster[0].Id,roster[1].Id],[roster[2].Id,roster[3].Id],e.Pair);
            plans=[mirror.First,mirror.Second];
        }
        else
        {
            int a=e.Round%2;
            plans=[new(e.Round,1,roster[a].Id,roster[1-a].Id,e.Pair.Left,e.Pair.Right,1,unchecked(e.Seed+e.Round/2))];
        }
        var tables=new List<MatchRoom>();
        foreach(var plan in plans)
        {
            var x=people[plan.SeatOne].Identity!;
            var y=people[plan.SeatTwo].Identity!;
            var left=e.Deck(plan.DeckOne);
            var right=e.Deck(plan.DeckTwo);
            var tuning=e.Policy.Tuning??new MatchTuning(e.Format.Id,e.Format.Revision,e.Format.Title,[],new(45,90,30));
            var policy=e.Policy with { Profile=tuning.Id,Tuning=tuning with { FirstSeat=plan.StartSeat, CountsForRank=false,
                Series=new(e.Id,e.Format.Id,e.Format.Revision,e.Round+1,plan.Table) } };
            var create=new CreateMatchRequestDto(e.Mode,x.Id,x.Name,left.HeroId,left.Cards,
                RulesetIdentity.IdFor(MatchModeCodec.Parse(e.Mode)),policy,left.Sideboards){PortraitId=left.PortraitId};
            var room=new MatchRoom(create,catalog,e.Parent,options.ReconnectSeconds,log,projection,plan.Seed);
            room.PrepareTable(e.Id,e.Round+1,plan.Table,new(room.Id.ToString(),y.Id,y.Name,right.HeroId,right.Cards,right.Sideboards,e.Mode){PortraitId=right.PortraitId});
            tables.Add(room);
        }
        e.Started(tables.ToArray());
        foreach(var table in tables)rooms[table.Id]=table;
        for(int i=0;i<plans.Length;i++)
            tables[i].OpenTable(people[plans[i].SeatOne],people[plans[i].SeatTwo],actor,request);
    }
}
