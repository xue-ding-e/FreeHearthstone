using FreeHearthstone.Community;
using SoloStone.MatchLab;
using SoloStone.Server.Rules;
using SoloStone.Server.Core;
using System.Text;
using System.Text.Json;

namespace FreeHearthstone.Automation;

// Local only. The optional F6 display is tied to an explicitly selected offline process. It can emit
// options from the shared engine. Exported text is returned only on an explicit UI action.
internal sealed class PuzzlePanel
{
    private readonly PuzzleLibrary library=new();
    private PuzzleRun? current;
    private PuzzleSpec? source;
    private int revision;
    private static readonly UTF8Encoding Text=new(false,true);
    private static string Encode(string text)=>Convert.ToBase64String(Text.GetBytes(text));
    private static string Decode(string text)=>Text.GetString(Convert.FromBase64String(text));
    private void Load(PuzzleSpec value)
    {
        var candidate=PuzzleRun.Create(value);
        source=value;
        current=candidate;
    }
    private readonly RefereePanel referee=new();
    private readonly RefereeGame game=new();
    internal string Request(string command)
    {
        var args=command.Split('\t');
        if(args[0]=="referee")
        {
            try
            {
                if(args is ["referee","game",var run,var birth] && referee.Current!=null)
                {
                    game.Attach(Guid.ParseExact(run,"N"),long.Parse(birth));
                    return referee.Request(["view"]);
                }
                if(args is ["referee","detach"]) {game.Dispose();return "referee-detached\t1";}
                if(args[1] is "new" or "format" or "load")game.Dispose();
                return referee.Request(args[1..]);
            }
            catch(Exception e) when(e is not OutOfMemoryException)
            {return "referee-error\t"+(e is MatchException problem?problem.Code:"invalid_draft_record");}
        }
        switch(args)
        {
            case ["list"]:
                if(current==null)Load(library.Open(library.List().First().Key));
                break;
            case ["open",var key]:Load(library.Open(key));break;
            case ["import",var raw]:Load(PuzzleDocument.Read(Decode(raw).Trim().TrimStart('\uFEFF')));break;
            case ["reset"] when source!=null:Load(source);break;
            case ["undo"] when current!=null && source!=null:
            {
                var state=current.View();
                current=PuzzleRun.Replay(source,state.Id,state.Path.Take(Math.Max(0,state.Path.Length-1)).ToArray());
                break;
            }
            case ["move",var rev,var row] when current!=null && int.TryParse(row,out int index) &&
                int.TryParse(rev,out int expected) && expected==revision:
                current.Play(index);
                break;
            case ["copy"] when current!=null:return "copy\t"+current.Share();
            case ["game", var snapshot] when current != null && int.TryParse(snapshot, out int viewed) && viewed == revision:
                return "game\t" + Encode(JsonSerializer.Serialize(current.DefinitionForExport(), Workbench.Json));
            case ["export"] when current!=null:
                return "export\t"+Encode(JsonSerializer.Serialize(current.DefinitionForExport(),
                    new JsonSerializerOptions(Workbench.Json){WriteIndented=true}));
            case ["edit",var who,var life,var mana,var whoNext] when current!=null && source!=null &&
                int.TryParse(who,out int seat) && seat is 1 or 2 && int.TryParse(life,out int hp) && int.TryParse(mana,out int mp) &&
                int.TryParse(whoNext,out int first) && first is 1 or 2:
            {
                var side=seat==1?source.One:source.Two;
                var updated=side with {Health=hp,MaxHealth=Math.Max(side.MaxHealth,hp),Mana=mp,MaxMana=null};
                var result=source with {One=seat==1?updated:source.One,Two=seat==2?updated:source.Two,First=first};
                Load(result);
                break;
            }
            case ["add",var zone,var id,var to] when source!=null && int.TryParse(to,out int destination) && destination is 1 or 2:
            {
                var side=destination==1?source.One:source.Two;
                var changed=zone switch {
                    "hand"=>side with {Hand=[..side.Hand,id]},
                    "deck"=>side with {Deck=[..side.Deck,id]},
                    "board"=>side with {Board=[..side.Board,new PuzzleUnit{Card=id}]},
                    _=>throw new MatchException("invalid_zone")};
                Load(destination==1?source with {One=changed}:source with {Two=changed});
                break;
            }
            default:throw new MatchException("stale_puzzle");
        }
        var view=current!.View();
        return "view\t"+JsonSerializer.Serialize(new {
            revision=++revision,items=library.List(),view,
            start=new {first=source!.First,hp1=source.One.Health,hp2=source.Two.Health,mana1=source.One.Mana,mana2=source.Two.Mana}
        },Workbench.Json);
    }
    internal static int Run()
    {
        using var reader=new StreamReader(Console.OpenStandardInput(),Text);
        using var writer=new StreamWriter(Console.OpenStandardOutput(),Text){AutoFlush=true,NewLine="\n"};
        var panel=new PuzzlePanel();
        using var lifetime=panel.game;
        while(true)
        {
            var next=Task.Run(reader.ReadLine);
            while(!next.Wait(250))panel.game.Tick(panel.referee.Current);
            if(next.Result is not {Length:>0 and <=1500000} line)break;
            panel.game.Tick(panel.referee.Current);
            try
            {
                if(line.Length>48000 && !line.StartsWith("referee\t",StringComparison.Ordinal))
                    throw new MatchException("invalid_puzzle");
                writer.WriteLine(panel.Request(line));
            }
            catch(Exception e) when(e is not OutOfMemoryException){writer.WriteLine("error\t"+StdioApi.Reason(e));}
        }
        return 0;
    }
}
