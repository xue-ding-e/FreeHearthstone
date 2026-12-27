using SoloStone.MatchLink;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm
{
    private bool nativeEvent,nativeWatch;
    private long nativeUntil;
    private readonly HashSet<string> nativeSelected=new(StringComparer.Ordinal);
    private HashSet<string>? nativeCards;

    private void CloseNativeEvent()
    {
        nativeEvent=nativeWatch=false;
        nativeCards=null;
        nativeSelected.Clear();
        nativeUntil=0;
    }

    private async Task NativeEventView(SeatLink companion)
    {
        var data=eventState;
        var room=data?.Room;
        var rows=new List<(string Label,string[] Action)>();
        var pictures=new List<LobbyPicture>();
        void Row(string text,params string[] action)
        {
            if(rows.Count==512)return;
            string label=new string(text.Where(c=>!char.IsControl(c)).Take(96).ToArray()).Trim();
            if(label.Length>0)rows.Add((label,action));
        }
        void Picture(string? key,bool hero=false)
        {
            if(key==null || rows.Count==0 || pictures.Any(x=>x.Row==rows.Count-1))return;
            int dbf=TournamentPool.DisplayDbf(key);
            if(dbf>0)pictures.Add(new(rows.Count-1,key,dbf,hero));
        }
        void Act(string text,string action,string choice="") =>
            Row(text,"event",action,room!.Id,data!.Round.ToString(),(data.Panel?.Step??-1).ToString(),
                room.Revision.ToString(),choice);
        string status=eventHint;
        string header=room?.Title??"赛事大厅";
        string title="赛事";
        if(nativeWatch)
        {
            title="观战与回放";
            if(watchState?.Frame is { } frame && watchState.Current is { } match)
            {
                header=$"第 {frame.Turn} 回合 · {frame.Index+1} / {watchState.Count}";
                status=match.Role switch {"ob"=>"OB · 双方手牌","teammate"=>"队友视角","self"=>"个人回放",_=>"延时公开视角"};
                void Side(WatchSide side)
                {
                    var p=side.Public;
                    Row($"{p.DisplayName} · {p.Hero.Health} 生命 + {p.Hero.Armor} 护甲 · {p.Mana}/{p.MaxMana} 法力");
                    Picture(side.Portrait??p.Hero.CardId,true);
                    if(p.Weapon!=null){Row($"武器 · {p.Weapon.Name}  {p.Weapon.Attack}/{p.Weapon.Health}");Picture(p.Weapon.CardId);}
                    foreach(var card in p.Board){Row($"场上 · {card.Name}  {card.Attack}/{card.Health}");Picture(card.CardId);}
                    if(side.Hand!=null)foreach(var card in side.Hand){Row($"手牌 · {card.Cost}  {card.Name}");Picture(card.CardId);}
                    else Row($"手牌 {p.HandCount} · 牌库 {p.DeckCount}");
                    foreach(var secret in side.Secrets??[]){Row("奥秘 · "+secret.Name);Picture(secret.CardId);}
                    foreach(var choice in side.Choices??[]){Row("选择 · "+choice.Name);Picture(choice.CardId);}
                }
                Row("返回观战列表","watch","list");
                Row("返回赛事","back");
                if(frame.Index>0)Row("上一步","watch",match.Match,(frame.Index-1).ToString(),"0");
                if(frame.Index+1<watchState.Count)Row("下一步","watch",match.Match,(frame.Index+1).ToString(),"0");
                Row("最新画面","watch",match.Match,"-1","0");
                Side(frame.One);Side(frame.Two);
            }
            else
            {
                Row("返回赛事","back");
                Row("刷新观战列表","watch","list");
                foreach(var item in watchState?.Items??[])
                    Row((item.Live?"直播 · ":"回放 · ")+item.Left+" 对 "+item.Right,"watch",item.Match,item.Live?"-1":"0","0");
            }
        }
        else if(data?.Room==null)
        {
            Row("返回好友大厅","exit");
            Row("创建双桌 2v2","event","create","twin");
            Row("创建双局 1v1","event","create","duel");
            if(data?.Formats?.Length>2)Row(data.Formats[2],"event","create","custom");
            Row("观战与回放","watch","list");
            foreach(var open in data?.Rooms??[])
                for(int i=0;i<open.Seats.Length;i++)
                    if(open.Seats[i]=="")Row(open.Seats[0]+" · 加入 "+(i<open.Seats.Length/2?"主队":"客队")+
                        $" {i+1} 号位","event","join",open.Id,(i+1).ToString());
        }
        else
        {
            header=$"{(data.Side==1?"主队":"客队")} · {data.Slot} 号席 · {data.Home/2.0} 比 {data.Away/2.0}";
            if(status=="")status=data.Ready?"已锁定 · 请等待":"请确认本轮操作";
            switch(data.Stage)
            {
                case "forming":
                    status=string.Join(" / ",room!.Seats.Select(s=>s.Length==0?"空席":s));
                    Row((room.Ranked?"系列天梯":"仅记战绩")+" · "+room.Profile+" · "+room.Regulation+" 局");
                    Row("公开观众延时 60 秒 · OB 可看双方手牌");
                    if(!data.Ready && room.Seats.All(s=>s.Length>0))Act("确认参赛","ready");
                    Act(data.Slot==1?"取消组队":"离开","leave");break;
                case "draft" when data.Panel is { } phase:
                    title=phase.Subject=="Card"?"卡牌禁选":"赛事禁选";
                    status=(phase.Subject switch {"Card"=>"卡牌","Hero"=>"职业","Pack"=>"扩展包",_=>"套牌"})+
                        (phase.Intent=="Ban"?"禁用":"选用")+$" · {nativeSelected.Count}/{phase.Count}";
                    if(phase.MaySubmit)
                    {
                        if(nativeSelected.Count==phase.Count)Act("确认锁定","move",string.Join(",",nativeSelected));
                        if(phase.Candidates!=null)
                        {
                            if(nativeCards!=null)Row("显示全部候选","all");
                            if(choicePage>0)Row("上一组","page",(choicePage-1).ToString());
                            var filtered=phase with {Candidates=nativeCards==null?phase.Candidates:
                                phase.Candidates.Where(nativeCards.Contains).ToArray()};
                            var page=TournamentPool.Page(filtered,filter,choicePage);
                            if(page.Total>(page.Page+1)*24)Row("下一组","page",(page.Page+1).ToString());
                            if(page.Total==0)Row("本页没有可选卡牌");
                            foreach(var c in page.Choices)
                            {
                                Row((nativeSelected.Contains(c.Key)?"✓ ":"")+c.Cost+" · "+c.Label,"toggle",c.Key,phase.Count.ToString());
                                Picture(c.Card);
                            }
                        }
                        else foreach(var c in phase.Choices)
                        {
                            Row((nativeSelected.Contains(c.Key)?"✓ ":"")+c.Label,"toggle",c.Key,phase.Count.ToString());
                            Picture(c.Card,true);
                        }
                    }
                    else status=data.Ready?"本队已锁定":"等待队长或对方选择";
                    break;
                case "build":
                    title="构筑登记";
                    if(data.Captain&&!data.Ready)
                    {
                        if(nativeSelected.Count==data.Decks)Act("提交阵容","build",string.Join(",",nativeSelected));
                        Act("登记已选的个人套牌","add");
                        foreach(var deck in data.Pool??[])
                        {
                            Row((nativeSelected.Contains(deck.Key)?"✓ ":"")+deck.Label,"toggle",deck.Key,data.Decks.ToString());
                            Picture(deck.Card,true);
                        }
                    }
                    else if(!data.Ready)
                    {
                        status="队员可登记本轮个人构筑";
                        Act("登记已选的个人套牌","add");
                    }
                    else status="等待两队提交";
                    break;
                case "confirm":
                    foreach(var deck in data.Lineup??[])Row(deck);
                    if(!data.Ready)Act("确认交换用牌并开局","confirm");break;
                case "playing":
                    status="等待两桌结束";
                    if(data.Watch!=null)Row("观战队友","watch",data.Watch,"-1","0");
                    break;
                case "break":
                    if(!data.Ready)Act("准备下一桌","next");break;
                default:
                    status=data.Winner switch {1=>"主队胜",2=>"客队胜",0=>"平局",_=>"比赛作废"};
                    Act("返回赛事大厅","dismiss");break;
            }
            Row("返回好友大厅","exit");
            foreach(var result in (data.Panel?.Results??[]).Reverse())
                Row($"{result.Step+1} · {(result.Intent=="Ban"?"禁":"选")}  "+string.Join("、",result.One.Concat(result.Two).Concat(result.Extra)));
        }

        var frameView=new LobbyFrame(Guid.NewGuid(),header,title,status,rows.Select(r=>r.Label).ToArray(),
            "",false,true,false,LobbyPage.Tournament,UntilUtcMs:nativeWatch?0:nativeUntil,Pictures:pictures.ToArray());
        var context=string.Join("|",room?.Id,data?.Stage,data?.Round,data?.Panel?.Step,watchState?.Frame?.Index,
            string.Join(";",rows.Select(r=>string.Join(",",r.Action))));
        var input=companion.PollLobby(frameView,context);
        if(input==null)
        {
            if(eventRequest==null && Environment.TickCount64-lastEventPoll>1200)
            {
                if(!nativeWatch)await EventAction(["event","view"]);
                else if(watchState?.Current is {Live:true} live && watchState.Frame?.Index==watchState.Count-1)
                    await EventAction(["watch",live.Match,"-1","0"]);
            }
            return;
        }
        eventHint="";
        if(input.Intent==LobbyIntent.CollectionPage)
        {
            nativeCards=input.Code.Split(',').ToHashSet(StringComparer.Ordinal);
            choicePage=0;filter="";return;
        }
        if(input.Intent!=LobbyIntent.EventRow)return;
        var cmd=rows[input.Index].Action;
        switch(cmd)
        {
            case ["exit"]:CloseNativeEvent();break;
            case ["back"]:nativeWatch=false;await EventAction(["event","view"]);break;
            case ["page",var page]:choicePage=int.Parse(page);break;
            case ["all"]:nativeCards=null;choicePage=0;break;
            case ["toggle",var id,var count]:
                if(!nativeSelected.Remove(id))
                {
                    if(count=="1")nativeSelected.Clear();
                    if(nativeSelected.Count<int.Parse(count))nativeSelected.Add(id);
                }
                break;
            case []:break;
            default:
                nativeWatch=cmd[0]=="watch";
                await EventAction(cmd);
                break;
        }
    }
}
