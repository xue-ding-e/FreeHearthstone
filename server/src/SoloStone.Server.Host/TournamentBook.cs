using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.Server.Host;

internal sealed partial class ArenaIndex
{
    internal int Result(Guid match,SeriesStamp expected,string mode,string left,string right)
    {
        lock(sync)
        {
            if(!archive.TryGetValue(match,out var game) || game.Series!=expected || game.Mode!=mode ||
                game.A.Key!=left || game.B.Key!=right)throw new MatchException("series_record_mismatch");
            return game.Winner??0;
        }
    }
}

// A series has its own result and rating period. An individual table NEVER goes
// into the ordinary ladder. Teams are keyed by the sorted signed identities, not names.
internal sealed class TournamentBook
{
    private sealed record Entry(int Schema,string Id,TournamentFormat Format,string Mode,RoomRulesDto Rules,
        PlayerCardDto[] Seats,Guid[] Matches,SeriesScore Score,string Stage,int Winner,long Settled,bool Ranked,
        PhaseResult[][] Drafts,RulesetIdentity Engine);
    private sealed record Stats(string Name,string[] Players,Glicko2Rating Rating,int Wins,int Ties,int Losses);
    private readonly Dictionary<string,Entry> entries=new(StringComparer.Ordinal);
    private readonly Dictionary<(string Mode,string Format,int Revision),Dictionary<string,Stats>> ladders=new();
    private readonly string? path;
    private readonly ArenaIndex arena;
    private readonly RulesetCatalog catalog;

    internal TournamentBook(string? root,ArenaIndex arena,RulesetCatalog catalog)
    {
        this.arena=arena;
        this.catalog=catalog;
        if(root==null)return;
        path=Path.Combine(root,"series-v1");
        if(!Directory.Exists(path))return;
        foreach(var file in new DirectoryInfo(path).EnumerateFiles("*.json"))
        {
            try
            {
                if(file.Length is <2 or >16777216 || file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    !Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"N",out var key))continue;
                var row=JsonSerializer.Deserialize<Entry>(File.ReadAllBytes(file.FullName),ProtocolJson.Options);
                if(row==null || row.Id!=key.ToString("N"))continue;
                Check(row);
                entries.TryAdd(row.Id,row);
            }
            catch(Exception ex) when(ex is not OutOfMemoryException)
            { Console.Error.WriteLine("A series report failed validation and was excluded."); }
        }
        Rebuild();
    }

    private void Check(Entry row)
    {
        var format=FormatFile.Freeze(row.Format);
        bool twin=format.Series.MirrorTeams;
        if(row.Schema!=1 || row.Settled<=0 || row.Seats.Length!=(twin?4:2) ||
            row.Seats.Any(p=>!PlayerIdentity.IsId(p.Id) || string.IsNullOrWhiteSpace(p.Name) ||
                p.Name.Length>32 || p.Name.Any(char.IsControl)) ||
            row.Seats.Select(p=>p.Id).Distinct().Count()!=row.Seats.Length || row.Matches.Distinct().Count()!=row.Matches.Length ||
            row.Score.Games!=row.Matches.Length || row.Winner is <0 or >2 ||
            row.Stage is not ("complete" or "forfeit") || row.Stage=="forfeit" && row.Winner==0 ||
            row.Engine.RulesetId!=RulesetIdentity.IdFor(MatchModeCodec.Parse(row.Mode)) ||
            row.Ranked && (!MatchRating.Ranked(row.Mode) || row.Rules.Tuning!=null || format.Id!=(twin?"twin":"duel")))
            throw new MatchException("invalid_series_record");
        var ledger=new SeriesLedger(format.Series);
        string[] roster=row.Seats.Select(s=>s.Id).ToArray();
        for(int i=0;i<row.Matches.Length;i++)
        {
            int board=twin?i/2:i;
            int table=twin?i%2+1:1;
            string left=roster[board%2],right=roster[1-board%2];
            if(twin)
            {
                var pair=FairPairing.Mirror(0,board,roster[..2],roster[2..],new("a","b",false,"rotation"));
                var plan=table==1?pair.First:pair.Second;
                left=plan.SeatOne;right=plan.SeatTwo;
            }
            var stamp=new SeriesStamp(row.Id,format.Id,format.Revision,board+1,table);
            ledger.Accept(row.Matches[i],board,table,arena.Result(row.Matches[i],stamp,row.Mode,left,right));
        }
        if(ledger.Score!=row.Score || ledger.Score.Complete!=(row.Stage=="complete") ||
            ledger.Score.Winner is int w && w!=row.Winner)throw new MatchException("series_record_mismatch");
    }

    internal void Record(TournamentSeries series)
    {
        if(series.Winner is not int winner || series.Ended is not {} end || entries.ContainsKey(series.Id))return;
        var row=new Entry(1,series.Id,series.Format,series.Mode,series.Policy,series.Players.Select(p=>p!).ToArray(),
            series.Results.ToArray(),series.Score,series.Stage,winner,end.ToUnixTimeMilliseconds(),series.Ranked,
            series.Drafts.ToArray(),catalog.Identity(MatchModeCodec.Parse(series.Mode)));
        Check(row);
        if(path!=null)
        {
            Directory.CreateDirectory(path);
            string final=Path.Combine(path,row.Id+".json");
            string temp=final+"."+Guid.NewGuid().ToString("N")+".pending";
            var bytes=JsonSerializer.SerializeToUtf8Bytes(row,ProtocolJson.Options);
            if(File.Exists(final))
            {
                if(!File.ReadAllBytes(final).AsSpan().SequenceEqual(bytes))throw new MatchException("conflicting_result");
            }
            else
            {
                using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {output.Write(bytes);output.Flush(true);}
                File.Move(temp,final);
            }
        }
        entries.Add(row.Id,row);
        Rebuild();
    }

    private static string Name(PlayerCardDto[] group)=>string.Join(" / ",group.Select(x=>x.Name));
    private void Rebuild()
    {
        ladders.Clear();
        foreach(var row in entries.Values.Where(x=>x.Ranked).OrderBy(x=>x.Settled).ThenBy(x=>x.Id,StringComparer.Ordinal))
        {
            var key=(row.Mode,row.Format.Id,row.Format.Revision);
            if(!ladders.TryGetValue(key,out var table))ladders[key]=table=new(StringComparer.Ordinal);
            var teams=row.Seats.Chunk(row.Seats.Length/2).ToArray();
            var ids=teams.Select(t=>t.Select(p=>p.Id).Order(StringComparer.Ordinal).ToArray()).ToArray();
            var keys=ids.Select(k=>string.Join("+",k)).ToArray();
            var old=keys.Select(k=>table.GetValueOrDefault(k)??new Stats("",[],Glicko2Rating.Initial,0,0,0)).ToArray();
            for(int n=0;n<2;n++)
            {
                double points=row.Winner==0?0.5:row.Winner==n+1?1:0;
                var rating=Glicko2.Update(old[n].Rating,old[1-n].Rating,points);
                table[keys[n]]=new(Name(teams[n]),ids[n],rating,old[n].Wins+(points==1?1:0),
                    old[n].Ties+(points==0.5?1:0),old[n].Losses+(points==0?1:0));
            }
        }
    }

    internal SeriesResult[] History(string who)=>entries.Values.Where(x=>x.Seats.Any(p=>p.Id==who))
        .OrderByDescending(x=>x.Settled).Take(30).Select(x=>new SeriesResult(x.Id,x.Format.Title,x.Mode,
            Name(x.Seats[..(x.Seats.Length/2)]),Name(x.Seats[(x.Seats.Length/2)..]),x.Score.HomeUnits,x.Score.AwayUnits,
            x.Winner,x.Stage,x.Score.OvertimeBlocks,x.Settled,x.Ranked)).ToArray();

    internal SeriesRank[] Standings(string who)=>ladders.SelectMany(kv=>kv.Value
        .OrderByDescending(x=>x.Value.Rating.Rating).ThenBy(x=>x.Key,StringComparer.Ordinal)
        .Select((entry,i)=>new SeriesRank(kv.Key.Mode,kv.Key.Format,kv.Key.Revision,i+1,entry.Value.Name,
            (int)Math.Round(entry.Value.Rating.Rating),entry.Value.Wins,entry.Value.Ties,entry.Value.Losses,
            entry.Value.Players.Contains(who))).Where(x=>x.Rank<=20 || x.Self)).Take(100).ToArray();
}
