using System.Text.Json;
using SoloStone.Server.Core;
using SoloStone.Server.Core.Competition;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Rules;

// This interpreter is only called from local stdio. No online message maps to it.
public sealed class RefereePanel
{
    private RefereeDraft? desk;
    public RefereeDraft? Current=>desk;
    public string Request(string[] fields)
    {
        static MatchMode Mode(string mode) => mode switch {
            "standard_casual"=>MatchMode.StandardCasual, "wild_casual"=>MatchMode.WildCasual,
            _=>throw new MatchException("unsupported_mode")
        };
        TournamentView view;
        switch(fields)
        {
            case ["new",var mode,var preset, ..var options] when preset is "twin" or "packs" or "random":
            {
                var format=TournamentFormats.Standard(true);
                if(preset=="packs")format=format with {Title="随机包与强制选择",Draft=[
                    new(Subject.Pack,Intent.Ban,Actors.Alternating,2,30),
                    new(Subject.Card,Intent.Ban,Actors.Simultaneous,2,45,Collision:Collision.Consume),
                    new(Subject.Pack,Intent.Pick,Actors.Simultaneous,1,Control:Control.Random,Collision:Collision.Shared),
                    new(Subject.Hero,Intent.Pick,Actors.Simultaneous,1,30,Collision:Collision.Shared)]};
                if(preset=="random")format=format with {Title="随机禁用与强制选用",Draft=[
                    new(Subject.Card,Intent.Ban,Actors.Simultaneous,1,Control:Control.Random,Collision:Collision.Replace),
                    new(Subject.Pack,Intent.Pick,Actors.Simultaneous,1,Control:Control.Random,Collision:Collision.Shared),
                    new(Subject.Hero,Intent.Pick,Actors.Simultaneous,1,30,Collision:Collision.Shared)]};
                if(options.Length>0)
                {
                    if(options is not [var seconds,var quantity,var collision] || !int.TryParse(seconds,out int time) ||
                        !int.TryParse(quantity,out int count) || count is <1 or >8 || collision is not ("consume" or "replace"))
                        throw new MatchException("invalid_bp_config");
                    format=format with {Draft=format.Draft.Select(step=>step with {
                        Seconds=step.Control==Control.Player?time:0,
                        Count=step.Subject is Subject.Card || step.Control==Control.Random ? count:step.Count,
                        Collision=step.Intent==Intent.Ban && step.Actors==Actors.Simultaneous?
                            collision=="replace"?Collision.Replace:Collision.Consume:step.Collision
                    }).ToArray()};
                }
                desk=new(format,Mode(mode));
                view=desk.Act("view");
                break;
            }
            case ["format",var mode,var payload]:
                desk=new(FormatFile.Read(Convert.FromBase64String(payload)),Mode(mode));
                view=desk.Act("view");break;
            case ["load",var payload]:
                desk=RefereeDraft.Import(Convert.FromBase64String(payload));view=desk.Act("view");break;
            case ["save"] when desk!=null: return "referee-save\t"+Convert.ToBase64String(desk.Export());
            case ["move",var id,var seat,var step,var keys] when desk!=null:
                view=desk.Act("move",int.Parse(seat),int.Parse(step),keys.Split(','),session:id);break;
            case ["view",var seat,var page,var search] when desk!=null:
                view=desk.Act("view",int.Parse(seat),search:search,page:int.Parse(page));break;
            case [var action] when desk!=null: view=desk.Act(action);break;
            default: throw new MatchException("invalid_draft_record");
        }
        return "referee-view\t"+JsonSerializer.Serialize(view,ProtocolJson.Options);
    }
}
