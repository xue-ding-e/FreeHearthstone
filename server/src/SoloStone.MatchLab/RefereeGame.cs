using SoloStone.Diagnostics;
using SoloStone.MatchLink;
using SoloStone.Server.Core;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

// One optional rendering lease, tied to the verified local game. The chosen page
// of the collection is a local filter. Neither it nor the decision log goes online.
internal sealed class RefereeGame : IDisposable
{
    private LinkedGame? owner;
    private SeatLink? link;
    private readonly HashSet<string> chosen=new(StringComparer.Ordinal);
    private HashSet<string>? visible;
    private string stage="", hint="";
    private int page,side;
    private long until;
    internal void Attach(Guid run,long birth)
    {
        if(run==Guid.Empty || birth<=0 ||
            Environment.GetEnvironmentVariable(BoardPaths.LocationVariable)!="1")throw new MatchException("missing_game");
        BoardPaths.Check(false);
        Bind(BoardPaths.Root,run,birth);
    }

    internal void AttachCurrent()
    {
        BoardPaths.Check(false);
        string root=BoardPaths.Root;
        var run=LinkedGame.CurrentRun(Path.Combine(root,"reports"));
        if(run==Guid.Empty)throw new MatchException("missing_game");
        using var test=LinkedGame.Open(root,run,0)??throw new MatchException("missing_game");
        Bind(root,run,test.Birth);
    }

    internal void Bind(string root,Guid run,long birth)
    {
        if(owner?.Run==run && owner.Birth==birth && !owner.Ended.IsCancellationRequested)return;
        Dispose();
        owner=LinkedGame.Open(root,run,0,birth)??throw new MatchException("missing_game");
        try {link=new SeatLink(Path.Combine(root,"reports",SeatChannel.Folder));}
        catch {Dispose();throw;}
    }

    internal void Tick(RefereeDraft? desk)
    {
        if(link==null)return;
        if(owner==null || owner.Ended.IsCancellationRequested || desk==null){Dispose();return;}
        try
        {
            var view=desk.Act("view",side,page:page,shown:visible);
            var panel=view.Panel!;
            string context=$"{view.Room!.Id}|{panel.Step}|{view.Side}|{view.Stage}|{view.Paused}";
            if(stage!=context)
            {
                if(!stage.StartsWith(view.Room.Id+"|"+panel.Step+"|"+view.Side+"|",StringComparison.Ordinal))
                {
                    chosen.Clear();page=0;visible=null;hint="";
                    view=desk.Act("view",view.Side);
                    panel=view.Panel!;
                }
                stage=context;
            }
            side=view.Side;
            until=view.RemainingMs is long ms && !view.Paused ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+ms : 0;
            var rows=new List<(string Text,string Action,string Id)>();
            var pictures=new List<LobbyPicture>();
            void Row(string text,string action,string id="") =>
                rows.Add((text.Length<=94?text:text[..94],action,id));
            if(view.Stage=="draft")
            {
                if(chosen.Count==panel.Count)Row("确认锁定","submit");
                if(panel.Actors=="Simultaneous")Row(side==1?"交给客队":"交给主队","switch");
                if(visible!=null)Row("取消收藏页筛选","all");
                if(page>0)Row("上一组","previous");
                if((page+1)*24<panel.Total)Row("下一组","more");
                foreach(var c in panel.Choices)
                {
                    Row((chosen.Contains(c.Key)?"✓  ":"")+(c.Cost<0?"":c.Cost+" 费 · ")+c.Label,"choice",c.Key);
                    if(c.Card!=null && c.Dbf>0)pictures.Add(new(rows.Count-1,c.Card,c.Dbf,panel.Subject!="Card"));
                }
                if(panel.Choices.Length==0)Row("本页没有可选卡牌","all");
                Row(view.Paused?"继续计时":"暂停计时",view.Paused?"resume":"pause");
            }
            if(view.Undo)Row("撤销上一步","undo");
            if(view.Redo)Row("重做","redo");
            Row("回到开头","reset");
            foreach(var r in panel.Results.Reverse().Take(32))
                Row($"{r.Step+1} · {(r.Intent=="Ban"?"禁":"选")} "+string.Join("、",r.One.Concat(r.Two).Concat(r.Extra)),"");
            Row("结束游戏内展示","detach");
            string status=view.Stage=="draft"?$"{(side==1?"主队":"客队")} · {(panel.Intent=="Ban"?"禁用":"选用")} {chosen.Count}/{panel.Count}":
                view.Stage=="forfeit"?"已超时":"禁选完成";
            var request=link.PollLobby(new(Guid.NewGuid(),"线下裁判 · "+status,panel.Subject=="Card"?"卡牌禁选":"线下禁选",
                hint!=""?hint:view.Paused?"已暂停":$"第 {panel.Step+1} 步",rows.Select(x=>x.Text).ToArray(),
                "",false,true,false,LobbyPage.Tournament,UntilUtcMs:until,Pictures:pictures.ToArray()),
                context+"|"+page+"|"+string.Join(",",rows.Select(x=>x.Id)));
            if(request==null)return;
            hint="";
            if(request.Intent==LobbyIntent.CollectionPage)
            {
                visible=request.Code.Split(',').ToHashSet(StringComparer.Ordinal);page=0;return;
            }
            if(request.Intent!=LobbyIntent.EventRow)return;
            var row=rows[request.Index];
            switch(row.Action)
            {
                case "choice":
                    if(!chosen.Remove(row.Id))
                    {
                        if(panel.Count==1)chosen.Clear();
                        if(chosen.Count<panel.Count)chosen.Add(row.Id);
                    }
                    break;
                case "switch":side=3-side;chosen.Clear();page=0;visible=null;break;
                case "previous":page--;break;
                case "more":page++;break;
                case "all":visible=null;page=0;break;
                case "submit":desk.Act("move",side,panel.Step,chosen.ToArray(),session:view.Room.Id);break;
                case "detach":Dispose();break;
                case "":break;
                default:desk.Act(row.Action,side);break;
            }
        }
        catch(MatchException){hint="选择已过期，请重新选择。";chosen.Clear();}
        catch(Exception ex) when(ex is not OutOfMemoryException) {Dispose();}
    }

    public void Dispose()
    {
        try {link?.Dispose();}
        catch(IOException){}
        finally
        {
            link=null;owner?.Dispose();owner=null;stage=hint="";
            chosen.Clear();page=side=0;visible=null;
        }
    }
}
