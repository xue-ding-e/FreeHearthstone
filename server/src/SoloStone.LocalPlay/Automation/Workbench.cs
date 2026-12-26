using System.IO.Pipes;
using System.Net;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using FreeHearthstone.Community;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace FreeHearthstone.Automation;

// One registry for stdio MCP, JSON-lines CLI and the desktop puzzle panel. UI commands,
// remote puzzle calls and local engine requests never share credentials or storage.
internal static class Workbench
{
    private sealed record Tool(string Name,string About,string Schema,string Required="",bool Write=false);
    private const string Position="key:s,document:d,id:s,path:a";
    private static readonly Tool[] Registry=[
        new("system_info","列出版本、接口和实际加载的规则。",""),
        new("card_search","按官方卡名、卡牌 ID 或 DBF 查询。返回精确名称、规则实现状态和构筑范围。","query:s,limit:n","query"),
        new("deck_diagnose","只读检查整副套牌、英雄外观、印刷版本和每个未支持的主副牌编号。","mode:s,code:s","mode,code"),
        new("deck_check","校验本机提供的套牌代码。模式为 standard_casual、standard_ranked、wild_casual 或 wild_ranked，不保存。","mode:s,code:s","mode,code"),
        new("puzzle_list","列出内置谜题。",""),
        new("puzzle_template","读取可编辑的原始模板，包括起始牌序。只对内置公开题目开放。","key:s","key"),
        new("puzzle_validate","校验 JSON 或 FHP1 分享码，返回题目、当前引擎、起始可见状态和可用动作。","document:d","document"),
        new("puzzle_export","将一份已验证的原创题目导出为 FHP1 文本。","document:d","document"),
        new("puzzle_view","通过 key 或 document 读取题目。回放 path 时必须附带 id。",Position),
        new("puzzle_play","在离线题目中执行 options 数组的零基序号，提供原来的 id 和完整 path。",Position+",option:n","id,path,option"),
        new("puzzle_add_card","复制并编辑原创题目。在指定一侧的手牌或牌堆加入可用卡，绝不写入个人存档。","document:d,seat:n,zone:s,card:s,count:n","document,seat,zone,card"),
        new("network_puzzle","使用单独的可信局域网连接从自建服务器读题或验证动作路径。无 key 则列出题目。","endpoint:s,key:s,id:s,path:a","endpoint"),
        new("launcher_status","只读本机运行状态。不读取账号、站点、对手信息和凭证。",""),
        new("launcher_open","切换当前桌面页面，允许 home、play、library、data、rank、friends、tools、puzzles、connections、updates。","page:s","page",true),
        new("launcher_check","启动现有环境检查，不会进入游戏。","","",true),
        new("launcher_updates","手动查询已签名的版本通道，不会安装更新。","","",true),
        new("game_show","让已关联的游戏回到前台。","","",true),
        new("game_start","请求用户确认从当前平台启动游戏。联机凭证必须由本人输入。","","",true),
        new("game_view","只读本机玩家可见的对局信息。须先在工具中启用本机 AI。",""),
        new("game_puzzle_status","读取已启动离线游戏的题库、真实棋盘状态、输入就绪标志、当前操作序号与 revision。与独立解题引擎的 puzzle_view 分开。",""),
        new("game_puzzle_action","在本人授权的本次离线游戏中操作谜题。action 为 open、start、act、undo、restart、next 或 exit。每次须传最新 revision。start 另传题目 key，act 另传当前 options 的零基 option。提交后须重读状态。","action:s,revision:s,key:s,option:n","action,revision",true),
        new("collection_request","离线游戏主页请求玩家确认，把一种已支持的普通卡补到目标总数。必须在游戏内亲自确认。","card:s,count:n","card,count",true),
        new("collection_result","查询本次请求状态。仅接受当前游戏发出的请求编号。","request:s","request")
    ];
    internal static readonly JsonSerializerOptions Json=new(PuzzleDocument.Json)
    {
        Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,MaxDepth=32
    };
    private static Dictionary<string,string> Fields(Tool tool)=>tool.Schema.Split(',',StringSplitOptions.RemoveEmptyEntries)
        .Select(x=>x.Split(':')).ToDictionary(k=>k[0],k=>k[1],StringComparer.Ordinal);
    private static object Field(string t)=>t switch {
        "s"=>new {type="string",maxLength=65536},
        "n"=>new {type="integer",minimum=0,maximum=65535},
        "a"=>new {type="array",maxItems=96,items=new {type="integer",minimum=0,maximum=65535}},
        _=>new {oneOf=new object[]{new {type="object"},new {type="string",maxLength=32768}}}
    };
    internal static object[] List()=>Registry.Select(t=>(object)new {
        name=t.Name,description=t.About,
        inputSchema=new {type="object",additionalProperties=false,
            properties=Fields(t).ToDictionary(k=>k.Key,k=>Field(k.Value)),
            required=t.Required.Split(',',StringSplitOptions.RemoveEmptyEntries)},
        annotations=new {readOnlyHint=!t.Write,destructiveHint=false,openWorldHint=t.Name=="network_puzzle" || t.Name=="launcher_updates"}
    }).ToArray();
    private static void Validate(string name,JsonElement p)
    {
        var tool=Registry.FirstOrDefault(t=>t.Name==name)??throw new MatchException("unknown_tool");
        if(p.ValueKind!=JsonValueKind.Object)throw new MatchException("arguments_must_be_object");
        var fields=Fields(tool);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        static bool Num(JsonElement v)=>v.ValueKind==JsonValueKind.Number && v.TryGetInt32(out var n) && n is >=0 and <=65535;
        foreach(var arg in p.EnumerateObject())
        {
            var v=arg.Value;
            if(!seen.Add(arg.Name) || !fields.TryGetValue(arg.Name,out var type) || !(type switch
            {
                "s"=>v.ValueKind==JsonValueKind.String && v.GetString() is {Length:>0 and <=65536},
                "n"=>Num(v),
                "a"=>v.ValueKind==JsonValueKind.Array && v.GetArrayLength()<=96 && v.EnumerateArray().All(Num),
                "d"=>v.ValueKind is JsonValueKind.Object or JsonValueKind.String && v.GetRawText().Length<=98304,
                _=>false
            }))throw new MatchException("invalid_arguments");
        }
        if(tool.Required.Split(',',StringSplitOptions.RemoveEmptyEntries).Any(k=>!seen.Contains(k)))
            throw new MatchException("missing_argument");
    }
    private static readonly PuzzleLibrary Library=new();
    private static string S(JsonElement p,string k)=>p.TryGetProperty(k,out var v)?v.GetString()!:"";
    private static int N(JsonElement p,string k,int d=0)=>p.TryGetProperty(k,out var v)?v.GetInt32():d;
    private static int[]? Steps(JsonElement p)=>p.TryGetProperty("path",out var a)?a.Deserialize<int[]>():null;
    private static PuzzleSpec Spec(JsonElement p)
    {
        bool document=p.TryGetProperty("document",out var d);
        if(document==p.TryGetProperty("key",out _))throw new MatchException("choose_exactly_one_source");
        return document?PuzzleDocument.Read(d.ValueKind==JsonValueKind.String?d.GetString()!:d.GetRawText()):Library.Open(S(p,"key"));
    }
    internal static async Task<object> Call(string name,JsonElement p,CancellationToken ct)
    {
        Validate(name,p);
        switch(name)
        {
            case "system_info":
                return new {product="FreeHearthstone",api=1,engine=PuzzleRun.Build,
                    version=typeof(Workbench).Assembly.GetCustomAttributesData().Where(x=>x.AttributeType.Name=="AssemblyMetadataAttribute" &&
                        x.ConstructorArguments[0].Value?.ToString()=="Release").Select(x=>x.ConstructorArguments[1].Value?.ToString()).FirstOrDefault()??"development",
                    cards=OfficialCatalog.All.Count(),puzzles=Library.List().Length,tools=Registry.Select(t=>t.Name)};
            case "card_search":
            {
                string q=S(p,"query").Trim();
                if(q.Length is 0 or >64 || q.Any(char.IsControl))throw new MatchException("invalid_query");
                var results=OfficialCatalog.All.Where(c=>c.Name.Contains(q,StringComparison.OrdinalIgnoreCase) ||
                    c.Id.Contains(q,StringComparison.OrdinalIgnoreCase) || c.Dbf.ToString()==q)
                    .OrderByDescending(c=>c.Id.Equals(q,StringComparison.OrdinalIgnoreCase)||c.Dbf.ToString()==q)
                    .ThenByDescending(c=>c.Name==q).ThenByDescending(c=>c.Wild).ThenBy(c=>c.Dbf)
                    .Take(Math.Clamp(N(p,"limit",10),1,50)).ToArray();
                return new {cards=results};
            }
            case "deck_diagnose":
            case "deck_check":
            {
                var mode=S(p,"mode") switch {
                    "wild_casual"=>MatchMode.WildCasual,"wild_ranked"=>MatchMode.WildRanked,"standard_ranked"=>MatchMode.StandardRanked,
                    "standard_casual"=>MatchMode.StandardCasual,_=>throw new MatchException("unknown_mode")};
                if (name=="deck_diagnose") return DeckInspection.Inspect(mode,S(p,"code"));
                var deck=DeckCodes.Decode(mode,S(p,"code"));
                RulesetCatalog.Validate(mode,DeckDraftEditor.Player(deck),true);
                return new {hero=deck.HeroId,portrait=deck.PortraitId,count=deck.Cards.Count,sideboards=deck.Sideboards?.Sum(a=>a.Value.Length)??0,playable=true};
            }
            case "puzzle_list":return new {items=Library.List()};
            case "puzzle_template":return new {document=Library.Open(S(p,"key"))};
            case "puzzle_validate": case "puzzle_view": case "puzzle_play":
            {
                var run=PuzzleRun.Replay(Spec(p),p.TryGetProperty("id",out _)?S(p,"id"):null,Steps(p));
                if(name=="puzzle_play")run.Play(N(p,"option"));
                return run.View();
            }
            case "puzzle_export":
            {
                var run=PuzzleRun.Create(Spec(p));
                return new {run.Id,share=run.Share(),document=run.DefinitionForExport()};
            }
            case "puzzle_add_card":
            {
                var source=Spec(p);int count=N(p,"count",1);
                int seat=N(p,"seat");
                if(seat is not (1 or 2) || count is <1 or >10)throw new MatchException("invalid_seat_or_count");
                var side=seat==1?source.One:source.Two;
                var add=Enumerable.Repeat(S(p,"card"),count);
                side=S(p,"zone") switch {
                    "hand"=>side with {Hand=[..side.Hand,..add]},
                    "deck"=>side with {Deck=[..side.Deck,..add]},
                    _=>throw new MatchException("invalid_zone") };
                var updated=seat==1?source with { One=side }:source with {Two=side};
                var run=PuzzleRun.Create(updated);
                return new {run.Id,document=run.DefinitionForExport(),share=run.Share()};
            }
            case "network_puzzle":
            {
                if(!IPEndPoint.TryParse(S(p,"endpoint"),out var target)||target.ToString()!=S(p,"endpoint") ||
                    !NetworkScope.IsPrivate(target.Address) || target.Port<1024)throw new MatchException("private_server_required");
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(12));
                await using var client=await MatchClient.ConnectAsync(target,new RulesetCatalog().Supported,timeout.Token,"fh-community-v1");
                var query=new PuzzleQuery(p.TryGetProperty("key",out _)?S(p,"key"):null,p.TryGetProperty("id",out _)?S(p,"id"):null,Steps(p));
                await client.SendAsync(ProtocolMessageTypes.Puzzle,query,timeout.Token);
                var reply=await client.ReadAsync(timeout.Token);
                if(reply.Type!=ProtocolMessageTypes.PuzzleView)throw new MatchException("puzzle_unavailable");
                return reply.Read<PuzzleReply>();
            }
            default:return await LauncherPort.Call(name,p,ct);
        }
    }
}

internal static class LauncherPort
{
    internal static string[] PuzzleArguments(JsonElement p)
    {
        var action = p.GetProperty("action").GetString()!;
        var stamp = p.GetProperty("revision").GetString()!;
        if (!Guid.TryParseExact(stamp,"N",out var parsed) || parsed == Guid.Empty)
            throw new MatchException("invalid_arguments");
        bool hasKey = p.TryGetProperty("key",out var key), hasOption = p.TryGetProperty("option",out var option);
        if (action is not ("open" or "start" or "act" or "undo" or "restart" or "next" or "exit") ||
            (action=="start")!=hasKey || (action=="act")!=hasOption) throw new MatchException("invalid_arguments");
        var value = hasKey ? key.GetString()! : hasOption ? option.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture) : "-";
        if (value.Length is < 1 or > 64 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or ':')))
            throw new MatchException("invalid_arguments");
        return [action, stamp, value];
    }

    internal static async Task<object> Call(string name,JsonElement p,CancellationToken ct)
    {
        var args=name switch
        {
            "collection_request"=>new[]{p.GetProperty("card").GetString()!,p.GetProperty("count").GetInt32().ToString()},
            "collection_result"=>new[]{p.GetProperty("request").GetString()!},
            "launcher_open"=>new[]{p.GetProperty("page").GetString()!},
            "game_puzzle_action"=>PuzzleArguments(p),
            _=>Array.Empty<string>()
        };
        if(name!="game_puzzle_action" && args.Any(s=>s.Length>64 || s.Any(c=>!char.IsAsciiLetterOrDigit(c) && c!='_')))
            throw new MatchException("invalid_arguments");
        string sid=WindowsIdentity.GetCurrent().User?.Value??throw new MatchException("no_windows_account");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(name is "game_start" or "game_puzzle_action" ? 90 : 8));
        using var pipe=new NamedPipeClientStream(".","FreeHearthstone.Local.v1."+sid,PipeDirection.InOut,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,TokenImpersonationLevel.Identification);
        try {await pipe.ConnectAsync(1600,deadline.Token);}
        catch(Exception e) when(e is TimeoutException or IOException or OperationCanceledException)
        {throw new MatchException("launcher_not_running_or_access_disabled");}
        // One request per pipe. A StreamWriter disposed after a StreamReader
        // can flush a closed handle and turn a successful action into an error.
        var bytes=Encoding.UTF8.GetBytes(string.Join('\t',new[]{name}.Concat(args))+"\n");
        await pipe.WriteAsync(bytes.AsMemory(),deadline.Token);
        using var reader=new StreamReader(pipe,new UTF8Encoding(false,true),leaveOpen:true);
        var line=await reader.ReadLineAsync(deadline.Token);
        if(line is not {Length:>0 and <=65536})throw new MatchException("launcher_response_error");
        var reply=JsonSerializer.Deserialize<JsonElement>(line,Workbench.Json);
        if(reply.TryGetProperty("error",out var code))throw new MatchException(code.GetString()??"launcher_refused");
        return reply;
    }
}
