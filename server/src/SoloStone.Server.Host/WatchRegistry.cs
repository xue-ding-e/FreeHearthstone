using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.Server.Host;

internal sealed partial class ArenaIndex
{
    private readonly Dictionary<Guid,Played> archive=[];
    private sealed record CachedReplay(MatchTimeline Tape,long Bytes,DateTime Written);
    private readonly Dictionary<Guid,CachedReplay> verified=[];
    private readonly object playbackLock=new();

    internal WatchListing[] Personal(string id) => History(id,false,DateTimeOffset.MinValue,0,true);
    internal WatchListing[] History(string id,bool observer, DateTimeOffset now,int delay,bool personalOnly=false)
    {
        if(journal==null)return [];
        lock(sync)
        {
            bool Own(Played p)=>p.A.Key==id || p.B.Key==id;
            var entered=archive.Values.Where(p=>p.Series!=null && Own(p)).Select(p=>p.Series!.Id).ToHashSet();
            long cutoff=now.ToUnixTimeMilliseconds()-delay*1000L;
            return archive.Values.Where(row=>Own(row) || !personalOnly && row.Series is { } stamp &&
                !entered.Contains(stamp.Id) && (observer || row.When<=cutoff))
                .OrderByDescending(row=>row.When).ThenBy(row=>row.Match).Take(80)
                .Select(row=>new WatchListing(row.Match.ToString("N"),row.Mode,row.A.Name,row.B.Name,
                    Own(row)?"self":observer?"ob":"audience",false,0,row.When,
                    row.Series?.Board??0,row.Series?.Table??0,row.Series?.Id)).ToArray();
        }
    }

    // Disk I/O and engine re-execution must not hold the admission or scoring locks.
    internal WatchView Replay(string id,WatchListing listing,WatchRequest query,RulesetCatalog catalog)
    {
        var key=Guid.ParseExact(listing.Match,"N");
        if(!Monitor.TryEnter(playbackLock))throw new MatchException("replay_busy");
        try
        {
            var file=new FileInfo(journal!.PathFor(key));
            if(!file.Exists || file.Length is <1 or >67108864 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new MatchException("replay_unavailable");
            if(!verified.TryGetValue(key,out var cache) || cache.Bytes!=file.Length || cache.Written!=file.LastWriteTimeUtc)
            {
                MatchTimeline tape;
                try {tape=MatchJournal.VerifyTimeline(file.FullName,catalog);}
                catch(Exception e) when(e is not OutOfMemoryException) {throw new MatchException("replay_unavailable");}
                if(tape.Id!=key)throw new MatchException("replay_unavailable");
                if(verified.Count>=6)verified.Remove(verified.Keys.First());
                verified[key]=cache=new(tape,file.Length,file.LastWriteTimeUtc);
            }
            var recording=cache.Tape;
            int seat=recording.SeatOf(id);
            int mask=listing.Role switch {
                "self" when seat!=0=>seat,
                "ob" or "audience" when seat==0 && recording.Tuning?.Series is {} stamp &&
                    listing.Series==stamp.Id && listing.Board==stamp.Board && listing.Table==stamp.Table=>
                    listing.Role=="ob"?3:0,
                _=>throw new MatchException("replay_unavailable")
            };
            return recording.Project(listing,query,mask,long.MaxValue,true);
        }
        finally {Monitor.Exit(playbackLock);}
    }
}

internal sealed partial class MatchRegistry
{
    private const int AudienceDelay=60;

    // Server-side allowlist of authenticated public identifiers. Re-read on every
    // request so revocation does not require an existing viewer to reconnect.
    private bool IsObserver(string id)
    {
        if(options.DataDirectory==null)return false;
        try
        {
            var file=new FileInfo(Path.Combine(options.DataDirectory,"observers.v1.json"));
            if(!file.Exists || file.Length is <2 or >16384 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))return false;
            var allowed=JsonSerializer.Deserialize<string[]>(File.ReadAllBytes(file.FullName),ProtocolJson.Options);
            return allowed is {Length:<=128} && allowed.All(PlayerIdentity.IsId) && allowed.Contains(id);
        }
        catch(Exception e) when(e is IOException or JsonException or UnauthorizedAccessException){return false;}
    }

    private void Watch(Peer peer,ProtocolEnvelope msg)
    {
        var query=msg.Read<WatchRequest>();
        if(query.Match!=null&&!Guid.TryParseExact(query.Match,"N",out _))throw new MatchException("invalid_watch");
        string who=peer.Identity!.Id;
        var visible=new List<(MatchTimeline Tape,WatchListing Listing,long Cutoff,int Mask)>();
        WatchListing[] history;
        lock(admission)
        {
            SweepEvents();
            var enrolled=ActiveEvent(who);
            var teammate=enrolled?.Teammate(who);
            bool ob=enrolled==null && IsObserver(who);
            history=enrolled==null?arena.History(who,ob,eventClock.Now,AudienceDelay):[];
            foreach(var table in rooms.Values)
            {
                if(history.Any(row=>row.Match==table.Id.ToString("N")))continue;
                string role;
                int mask,delay=0;
                if(enrolled!=null)
                {
                    if(table!=teammate)continue;
                    int side=enrolled.Side(enrolled.Slot(who));
                    mask=table.Table==1?side:3-side;
                    role="teammate";
                }
                else if(table.SeatFor(who) is 1 or 2 && table.Outcome().Done)
                {
                    mask=table.SeatFor(who);
                    role="self";
                }
                else if(table.Series!=null && table.SeatFor(who)==0)
                {
                    // No role upgrade for participants in their own series, even after adjudication.
                    if(events.TryGetValue(table.Series,out var series) && series.Slot(who)>0)continue;
                    role=ob?"ob":"audience";
                    mask=ob?3:0;
                    delay=ob?0:AudienceDelay;
                }
                else continue;
                if(table.Playback(role,delay) is { } view)
                    visible.Add((view.Tape,view.Listing,view.Cutoff,mask));
            }
        }
        WatchView response;
        if(query.Match==null)
            response=new(visible.Select(x=>x.Listing).Concat(history)
                .OrderByDescending(x=>x.Live).ThenByDescending(x=>x.Started).Take(100).ToArray());
        else if(visible.FirstOrDefault(v=>v.Listing.Match==query.Match) is {Tape:not null} item)
            response=item.Tape.Project(item.Listing,query,item.Mask,item.Cutoff,false);
        else if(history.FirstOrDefault(v=>v.Match==query.Match) is { } mine)
            response=arena.Replay(who,mine,query,catalog);
        else throw new MatchException("watch_unavailable");
        if(response.Current?.Role=="ob" && !IsObserver(who))throw new MatchException("watch_unavailable");
        peer.Send(ProtocolMessageTypes.Watch,response,msg.RequestId);
    }
}
