using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Rules;

// Local hot-seat controller. Never instantiated by MatchRegistry. Every undo/redo
// replays the validated prefix, including timeouts and the original random draws.
public sealed class RefereeDraft
{
    private sealed record Decision(int Side,int Step,string[] Values,long Millis);
    private sealed record Save(int Schema,string Engine,string Data,MatchMode Mode,TournamentFormat Format,
        long Seed,Decision[] History,int Cursor,long Millis);
    private readonly List<Decision> history=[];
    private readonly TournamentPool pool;
    private readonly TournamentFormat format;
    private readonly MatchMode mode;
    private readonly RulesetIdentity identity;
    private readonly long seed;
    private DraftSession draft;
    private int cursor;
    private long elapsed, anchor;
    private bool paused;
    private readonly TimeProvider clock;
    private readonly string id=Guid.NewGuid().ToString("N");

    public RefereeDraft(TournamentFormat format,MatchMode mode,TimeProvider? clock=null,long? seed=null)
    {
        this.format=FormatFile.Freeze(format);
        if(this.format.Draft.Length==0 || mode is not (MatchMode.StandardCasual or MatchMode.WildCasual))
            throw new MatchException("invalid_tournament_format");
        this.mode=mode;
        this.clock=clock??TimeProvider.System;
        this.seed=seed??BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8));
        var rules=new RulesetCatalog();
        identity=rules.Identity(mode);
        pool=new(rules,mode,RoomPolicy.Normalize(null));
        draft=Fresh();
        anchor=this.clock.GetTimestamp();
    }

    private DraftSession Fresh()=>new(format.Draft,pool.Candidates(format),seed,DateTimeOffset.UnixEpoch);
    private static void Step(DraftSession state,Decision row,int index)
    {
        var view=state.For(1);
        if(row.Millis is <0 or >31536000000L || row.Step!=view.Step || view.Complete ||
            row.Values is not {Length:<=64} || row.Values.Any(k=>!GameSession.ValidId(k)))
            throw new MatchException("invalid_draft_record");
        var now=DateTimeOffset.UnixEpoch.AddMilliseconds(row.Millis);
        if(row.Side==0)
        {
            if(row.Values.Length!=0 || view.Due!=now || !state.AdvanceTime(now))
                throw new MatchException("invalid_draft_record");
        }
        else
        {
            if(now>=view.Due)throw new MatchException("bp_deadline");
            state.Submit(row.Side,row.Step,"desk-"+index,row.Values,now);
        }
    }
    private void Commit(Decision row)
    {
        Step(draft,row,cursor);
        history.RemoveRange(cursor,history.Count-cursor);
        history.Add(row);
        cursor++;
    }
    private void Update()
    {
        long now=clock.GetTimestamp();
        if(!paused)elapsed+=(long)clock.GetElapsedTime(anchor,now).TotalMilliseconds;
        anchor=now;
        var view=draft.For(1);
        while(view.Due is { } due && elapsed>=due.ToUnixTimeMilliseconds())
        {
            Commit(new(0,view.Step,[],due.ToUnixTimeMilliseconds()));
            view=draft.For(1);
        }
    }
    private void Restore(int length)
    {
        if(length<0 || length>history.Count)throw new MatchException("invalid_draft_record");
        var state=Fresh();
        long last=0;
        for(int i=0;i<length;i++)
        {
            var row=history[i];
            if(row==null || row.Millis<last)throw new MatchException("invalid_draft_record");
            Step(state,row,i);
            last=row.Millis;
        }
        draft=state;cursor=length;elapsed=last;
        anchor=clock.GetTimestamp();paused=true;
    }
    public byte[] Export()
    {
        Update();
        return JsonSerializer.SerializeToUtf8Bytes(new Save(1,identity.EngineBuild,identity.CardDataVersion,
            mode,format,seed,history.ToArray(),cursor,elapsed),ProtocolJson.Options);
    }
    public static RefereeDraft Import(byte[] bytes,TimeProvider? clock=null)
    {
        if(bytes.Length>1048576)throw new MatchException("invalid_draft_record");
        var file=JsonSerializer.Deserialize<Save>(bytes,ProtocolJson.Options);
        if(file==null || file.Schema!=1 || file.History is not {Length:<=512} || file.Millis is <0 or >31536000000L)
            throw new MatchException("invalid_draft_record");
        var desk=new RefereeDraft(file.Format,file.Mode,clock,file.Seed);
        if(desk.identity.EngineBuild!=file.Engine || desk.identity.CardDataVersion!=file.Data)
            throw new MatchException("wrong_engine_or_data");
        desk.history.AddRange(file.History);
        desk.Restore(file.History.Length);
        desk.Restore(file.Cursor);
        if(file.Millis<desk.elapsed)throw new MatchException("invalid_draft_record");
        desk.elapsed=file.Millis;
        desk.Update();
        return desk;
    }
    public TournamentView Act(string action,int side=0,int step=-1,string[]? keys=null,string search="",int page=0,string? session=null,IReadOnlySet<string>? shown=null)
    {
        Update();
        switch(action)
        {
            case "move" when session==id: Commit(new(side,step,keys??[],elapsed));break;
            case "pause":paused=true;break;
            case "resume":paused=false;break;
            case "undo":Restore(cursor-1);break;
            case "redo":Restore(cursor+1);break;
            case "reset":Restore(0);break;
            case "view":break;
            default:throw new MatchException("stale_bp_selection");
        }
        if(side is not (1 or 2) || !draft.For(side).MaySubmit)side=draft.For(1).MaySubmit?1:2;
        var view=draft.For(side);
        string stage=view.Forfeited!=null?"forfeit":view.Complete?"complete":"draft";
        var listing=new TournamentListing(id,format.Title,mode==MatchMode.WildCasual?"wild_casual":"standard_casual",
            ["A","B","X","Y"],stage,format.Revision,format.Series.RegulationGames,
            format.Series.Tie==TiePolicy.Draw?0:format.Series.OvertimeGames,"线下裁判");
        var panel=pool.Panel(view,draft.Current,true);
        if(shown!=null && panel.Candidates!=null)panel=panel with {Candidates=panel.Candidates.Where(shown.Contains).ToArray()};
        return new(stage,[],listing,Side:side,Captain:true,RemainingMs:view.Due?.ToUnixTimeMilliseconds()-elapsed,
            Winner:view.Forfeited is 1 or 2?3-view.Forfeited:null,
            Panel:TournamentPool.Page(panel,search,page),Paused:paused,
            Undo:cursor>0,Redo:cursor<history.Count,Schedule:TournamentFormats.Describe(format));
    }
}
