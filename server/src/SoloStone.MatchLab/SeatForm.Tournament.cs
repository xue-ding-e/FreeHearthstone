using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

// Rune and F6 share this connection, selection and last acknowledged revision.
internal sealed partial class SeatForm
{
    private string? eventRequest;
    private TournamentView? eventState;
    private WatchView? watchState;
    private string filter="";
    private int choicePage;
    private long lastEventPoll;
    private string eventHint="";

    private void ClearEvent()
    {
        eventRequest=null;
        eventState=null;
        watchState=null;
        choicePage=0;
        filter=eventHint="";
        CloseNativeEvent();
    }

    private void EventError(string code)
    {
        if(code is "watch_unavailable" or "frame_unavailable" or "replay_unavailable")watchState=null;
        eventHint=code switch {
            "invalid_lineup" or "draft_violation"=>"构筑不符合本轮禁选或必选要求，请核对主牌和副牌。",
            "invalid_bp_choice"=>"选择数量或候选已变化，请重新选择。",
            "stale_bp_selection" or "stage_closed"=>"阶段已结束，请查看最新步骤。",
            "player_busy" or "slot_taken"=>"席位已占用或正在参加其他比赛。",
            "replay_unavailable"=>"记录不完整或版本校验失败，未展示回放。",
            "watch_unavailable" or "frame_unavailable"=>"视角不可用或画面仍在延时中。",
            "unknown_message_type"=>"服务器尚未启用赛事协议。",
            "personal_required"=>"请先在牌库选用本赛制的个人套牌。",
            "duplicate_deck"=>"此构筑已登记。",
            _=>"操作未完成 · "+code
        };
        ArenaWire.SendRaw("event-error",eventHint);
    }

    private void EventReceived(ProtocolEnvelope message)
    {
        if(message.RequestId!=eventRequest)return;
        eventRequest=null;
        var data=message.Read<TournamentView>();
        if(eventState?.Room?.Id!=data.Room?.Id || eventState?.Round!=data.Round || eventState?.Panel?.Step!=data.Panel?.Step ||
            eventState?.Stage!=data.Stage) {filter="";choicePage=0;nativeSelected.Clear();nativeCards=null;}
        eventState=data;
        nativeUntil=data.RemainingMs is long ms ? DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+ms : 0;
        PublishEvent();
    }

    private void PublishEvent()
    {
        if(eventState is not { } data)return;
        var display=data.Panel==null?data:data with {Panel=TournamentPool.Page(data.Panel,filter,choicePage)};
        ArenaWire.Send("event-view",display);
    }

    private void WatchReceived(ProtocolEnvelope message)
    {
        if(message.RequestId!=eventRequest)return;
        eventRequest=null;
        var data=message.Read<WatchView>();
        if(data.Frame is { } frame)
        {
            static EntityViewDto Label(EntityViewDto entity)=>entity with {Name=OfficialCatalog.Name(entity.CardId)};
            static WatchSide Side(WatchSide side)=>new(side.Public with {
                Hero=Label(side.Public.Hero),Power=Label(side.Public.Power),
                Weapon=side.Public.Weapon is {} weapon?Label(weapon):null,
                Board=side.Public.Board.Select(Label).ToArray()
            },side.Hand?.Select(Label).ToArray(),side.Secrets?.Select(Label).ToArray(),side.Choices?.Select(Label).ToArray(),side.Portrait);
            data=data with {Frame=frame with {One=Side(frame.One),Two=Side(frame.Two)}};
        }
        watchState=data;
        ArenaWire.Send("watch-view",data);
    }

    private async Task EventAction(string[] command)
    {
        if(saved!=null || self==null || !connected || client==null || Mode==null || arenaQueued || invitation!=null)
        {EventError("player_busy");return;}
        if(eventRequest!=null && Environment.TickCount64-lastEventPoll<6000)
        {
            if(command is not ["event","view"] && command[0]!="watch")EventError("请求处理中，请稍后再试");
            return;
        }
        var view=eventState;
        TournamentRequest? request=null;
        WatchRequest? watch=null;
        switch(command)
        {
            case ["event","view"]:request=new("view");break;
            case ["event","create",var preset] when preset is "duel" or "twin" or "custom":
                request=new("create",Mode:Mode.Id,Format:preset,Profile:SelectedProfile?.Id,Revision:SelectedProfile?.Revision);break;
            case ["event","join",var id,var index] when int.TryParse(index,out int slot) &&
                view?.Rooms.Any(x=>x.Id==id)==true:
                request=new("join",id,Slot:slot);break;
            case ["event","filter",var at,var query] when int.TryParse(at,out int page) && query.Length<=100:
                filter=query;choicePage=page;PublishEvent();return;
            case ["event",var action,var id,var board,var step,var revision,var ids] when
                view?.Room?.Id==id && board==view.Round.ToString() && step==(view.Panel?.Step??-1).ToString() &&
                revision==view.Room.Revision.ToString():
            {
                LockDeckDto? custom=null;
                if(action=="add")
                {
                    if(Mode.Id!=view.Room.Mode || !ArenaPicked || (deck.SelectedItem as DeckItem)?.Deck is not {} build ||
                        build.Id!="linked"){EventError("personal_required");return;}
                    custom=new(build.HeroId,build.Cards,build.Sideboards){PortraitId=build.PortraitId};
                }
                request=new(action,id,view.Round,view.Panel?.Step??-1,Keys:ids.Split(',',StringSplitOptions.RemoveEmptyEntries),
                    Deck:custom,Revision:view.Room.Revision);
                break;
            }
            case ["watch","list"]:watch=new();break;
            case ["watch",var match,var frame,var change] when Guid.TryParseExact(match,"N",out _) &&
                int.TryParse(frame,out int at) && int.TryParse(change,out int delta):
                watch=new(match,at<0?null:at,delta);break;
            default:EventError("stage_closed");return;
        }
        eventRequest=client.NextId();
        lastEventPoll=Environment.TickCount64;
        if(watch!=null)await Send(ProtocolMessageTypes.Watch,watch,eventRequest);
        else await Send(ProtocolMessageTypes.Tournament,request!,eventRequest);
    }
}
