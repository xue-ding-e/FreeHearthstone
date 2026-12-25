using System.Text;
using System.Text.Json;
using SoloStone.Server.Core;

namespace FreeHearthstone.Automation;

internal sealed class StdioApi
{
    private bool started,ready;
    private const string Standard="2025-11-25";
    private static readonly JsonElement Empty=JsonSerializer.SerializeToElement(new {});
    private static string Encode(object value)=>JsonSerializer.Serialize(value,Workbench.Json);
    internal static string Reason(Exception e)=>e switch {
        MatchException m=>m.Code, JsonException=>"invalid_json", OperationCanceledException=>"timed_out",
        UnauthorizedAccessException=>"access_denied", IOException=>"io_failure", _=>"request_failed"
    };
    internal static async Task<object> Invoke(string name,JsonElement args,CancellationToken ct)
    {
        try {return new {ok=true,result=await Workbench.Call(name,args,ct)};}
        catch(Exception e) when(e is not OutOfMemoryException) {return new {ok=false,error=Reason(e)};}
    }
    private static object Error(object? id,int code,string message)=>new Dictionary<string,object?>{
        ["jsonrpc"]="2.0",["id"]=id,["error"]=new {code,message}};
    private async Task<object?> Rpc(JsonElement row,CancellationToken ct)
    {
        if(row.ValueKind!=JsonValueKind.Object ||
            !row.TryGetProperty("jsonrpc",out var ver) || ver.ValueKind!=JsonValueKind.String || ver.GetString()!="2.0" ||
            !row.TryGetProperty("method",out var method) || method.ValueKind!=JsonValueKind.String)
            return Error(null,-32600,"Invalid request");
        string command=method.GetString()!;
        if(!row.TryGetProperty("id",out var id))
        {
            if(command=="notifications/initialized" && started)ready=true;
            return null;
        }
        if(id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))return Error(null,-32600,"Invalid id");
        object Reply(object result)=>new {jsonrpc="2.0",id,result};
        var p=row.TryGetProperty("params",out var args)?args:Empty;
        if(p.ValueKind!=JsonValueKind.Object)return Error(id,-32602,"Params must be an object");
        if(command=="ping")return Reply(new{});
        if(command=="initialize")
        {
            if(started || !p.TryGetProperty("protocolVersion",out var protocol) || protocol.ValueKind!=JsonValueKind.String)
                return Error(id,-32602,"Invalid initialize request");
            started=true;
            string? requested=protocol.GetString();
            return Reply(new Dictionary<string,object?> {
                ["protocolVersion"]=requested is "2024-11-05" or "2025-03-26" or "2025-06-18" or Standard ? requested:Standard,
                ["capabilities"]=new {tools=new Dictionary<string,bool>{{"listChanged",false}}},
                ["serverInfo"]=new { name="FreeHearthstone", version="1.0.0" },
                ["instructions"]="Use only the current player's authorized view. Never request credentials or upload a save. Ask the player to confirm offline changes in the game."
            });
        }
        if(!ready)return Error(id,-32002,"Initialize and send notifications/initialized first");
        if(command=="tools/list")
        {
            // MCP keys use camelCase. Game DTOs nested inside tool responses stay snake_case.
            var tools=JsonSerializer.SerializeToElement(Workbench.List());
            return Reply(new {tools});
        }
        if(command!="tools/call")return Error(id,-32601,"Method not found");
        if(!p.TryGetProperty("name",out var name) || name.ValueKind!=JsonValueKind.String)
            return Error(id,-32602,"Tool name required");
        var result=await Invoke(name.GetString()!,p.TryGetProperty("arguments",out var input)?input:Empty,ct);
        var content=JsonSerializer.SerializeToElement(result,Workbench.Json);
        return Reply(new Dictionary<string,object>{
            ["content"]=new[]{ new { type="text", text=content.GetRawText() } },
            ["structuredContent"]=content,["isError"]=!content.GetProperty("ok").GetBoolean()
        });
    }
    internal static async Task<int> Run(bool mcp,Stream input,Stream output,CancellationToken ct)
    {
        var api=new StdioApi();
        using var reader=new StreamReader(input,new UTF8Encoding(false,true),false,4096,true);
        using var writer=new StreamWriter(output,new UTF8Encoding(false),4096,true){AutoFlush=true,NewLine="\n"};
        var buffer=new char[4096];
        var text=new StringBuilder();
        bool tooLong=false;
        int read;
        while((read=await reader.ReadAsync(buffer.AsMemory(),ct))>0)
        {
            for(int i=0;i<read;i++)
            {
                char ch=buffer[i];
                if(ch!='\n')
                {
                    if(text.Length<131072)text.Append(ch);else tooLong=true;
                    continue;
                }
                object? reply;
                try
                {
                    if(tooLong) throw new JsonException();
                    var row=JsonSerializer.Deserialize<JsonElement>(text.ToString(),Workbench.Json);
                    if(mcp)reply=await api.Rpc(row,ct);
                    else if(row.ValueKind==JsonValueKind.Object && row.TryGetProperty("name",out var n) && n.ValueKind==JsonValueKind.String)
                        reply=await Invoke(n.GetString()!,row.TryGetProperty("arguments",out var p)?p:Empty,ct);
                    else reply=new {ok=false,error="expected_name_and_arguments"};
                }
                catch(Exception ex) when(ex is not OutOfMemoryException)
                {reply=mcp?Error(null,-32700,"Parse error"):new {ok=false,error=Reason(ex)};}
                text.Clear();tooLong=false;
                if(reply!=null)await writer.WriteLineAsync(Encode(reply));
            }
        }
        return 0;
    }
}
