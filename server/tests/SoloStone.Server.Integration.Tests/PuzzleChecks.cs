using System.Net;
using FreeHearthstone.Community;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;
using static TestChecks;

internal static class PuzzleChecks
{
    public static async Task Run()
    {
        var folder=Directory.CreateTempSubdirectory("fh-puzzle-test-");
        using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var ct=stop.Token;
        using var server=new GameServer(new(IPAddress.Loopback,0,folder.FullName));
        var endpoint=server.Start();
        var worker=server.RunAsync(ct);
        try
        {
            await using var client=await MatchClient.ConnectAsync(endpoint,server.Rulesets,ct);
            async Task<PuzzleReply> Query(PuzzleQuery query,string? refusal=null)
            {
                await Task.Delay(180,ct);
                await client.SendAsync(Puzzle,query,ct);
                var response=await client.ReadAsync(ct);
                if(refusal!=null)
                {
                    Check(response.Type==Error && response.Read<ErrorDto>().Code==refusal,"puzzle error "+refusal);
                    return new();
                }
                Check(response.Type==ProtocolMessageTypes.PuzzleView,"expected puzzle view");
                return response.Read<PuzzleReply>();
            }
            var all=(await Query(new())).Items!;
            Check(all.Length>=8,"built-in challenges");
            var stock=new PuzzleLibrary();
            var home=Directory.CreateDirectory(Path.Combine(folder.FullName,"community-v1"));
            string custom=Path.Combine(home.FullName,"workshop.json");
            bool extended=SabberStoneCore.Model.OfflinePoolPolicy.Load().ActiveMetaId=="black-empire";
            string chosen=extended?"01-sunrise":"07-counter";
            File.WriteAllText(custom,PuzzleRun.Create(stock.Open(chosen)).Share());
            Check((await Query(new())).Items!.Length==all.Length+1,"hot add");
            var initial=(await Query(new("workshop"))).State!;
            var local=PuzzleRun.Create(stock.Open(chosen));
            var card=initial.Player.Hand.Single(c=>c.CardId==(extended?"DMF_058":"CS2_023"));
            int play=Array.FindIndex(initial.Options,o=>o.SourceEntityId==card.EntityId);
            local.Play(play);
            var next=(await Query(new("workshop",initial.Id,[play]))).State!;
            Check(next.Steps==1 && next.Player.Hand.Count==1,"shared engine");
            int hit=Array.FindIndex(next.Options,x=>x.Kind==ClientActionKind.PlayCard && x.TargetEntityId==next.Player.Opponent.Hero.EntityId);
            local.Play(hit);
            var solved=(await Query(new("workshop",initial.Id,[play,hit]))).State!;
            Check(solved.Status=="solved" && solved.Id==local.Id &&
                System.Text.Json.JsonSerializer.Serialize(solved)==System.Text.Json.JsonSerializer.Serialize(local.View()),"same offline/wire verdict");
            File.WriteAllText(custom,PuzzleRun.Create(stock.Open("03-twins")).Share());
            await Query(new("workshop",initial.Id,[play]),"stale_puzzle");
            await Query(new("../outside"),"invalid_puzzle_key");
            File.Delete(custom);
            await Query(new("workshop"),"unknown_puzzle");
            Check(server.RoomCount==0 && server.OnlineCount==0,"no ladder/replay mutation");
            Console.WriteLine("PASS network puzzle listing, hot add/replace/remove, identical offline solution, isolation and stale rejection");
        }
        finally {stop.Cancel(); await worker; folder.Delete(true);}
    }
}
