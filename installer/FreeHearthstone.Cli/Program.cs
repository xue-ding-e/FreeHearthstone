using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Runtime.Serialization.Json;

namespace FreeHearthstone.Cli;

internal static class Program
{
    private static readonly UTF8Encoding Utf8=new(false,true);
    private static string Quote(string value)
    {
        using var bytes=new MemoryStream();
        new DataContractJsonSerializer(typeof(string)).WriteObject(bytes,value);
        return Utf8.GetString(bytes.ToArray());
    }
    private static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding=Utf8;
            if(args.Length==0 || args[0] is "help" or "--help")
            {
                Console.WriteLine("FreeHearthstone | Windows x64\nfh info  •  fh card 日蚀  •  fh puzzles\nfh live status  •  fh live start <revision> <key>  •  fh live act <revision> <option>\nfh live open|undo|restart|next|exit <revision>\nfh call <tool> [JSON]  |  fh call <tool> --file <arguments.json>  |  fh call <tool> --stdin\nfh mcp  •  fh jsonl\n请阅读同目录的 AI 指引。无需安装 Python 或 .NET SDK。");
                return 0;
            }
            string? request=null;
            switch(args[0])
            {
                case "mcp":case "jsonl": if(args.Length!=1)return 64;break;
                case "info" when args.Length==1:request="{\"name\":\"system_info\"}";break;
                case "card" when args.Length==2:request="{\"name\":\"card_search\",\"arguments\":{\"query\":"+Quote(args[1])+"}}";break;
                case "puzzles" when args.Length==1:request="{\"name\":\"puzzle_list\"}";break;
                case "live" when args.Length == 2 && args[1] == "status":
                    request="{\"name\":\"game_puzzle_status\"}";break;
                case "live" when args.Length is 3 or 4:
                    if (!Guid.TryParseExact(args[2], "N", out var stamp) || stamp == Guid.Empty) return 64;
                    string extra;
                    if (args.Length == 4 && args[1] == "start") extra=",\"key\":"+Quote(args[3]);
                    else if (args.Length == 4 && args[1] == "act" && ushort.TryParse(args[3], out var at)) extra=",\"option\":"+at;
                    else if (args.Length == 3 && args[1] is "open" or "undo" or "restart" or "next" or "exit") extra="";
                    else return 64;
                    request="{\"name\":\"game_puzzle_action\",\"arguments\":{\"action\":"+Quote(args[1])+
                        ",\"revision\":"+Quote(args[2])+extra+"}}";
                    break;
                case "call" when args.Length>=2 && args.Length<=4 && Regex.IsMatch(args[1],@"\A[a-z_]{1,60}\z"):
                {
                    string json;
                    if (args.Length==4 && args[2]=="--file")
                    {
                        var info=new FileInfo(args[3]);
                        if(!info.Exists || info.Length>131072 || (info.Attributes&FileAttributes.ReparsePoint)!=0)return 64;
                        json=File.ReadAllText(info.FullName,Utf8);
                    }
                    else if(args.Length==3 && args[2]=="--stdin")
                    {
                        using var reader=new StreamReader(Console.OpenStandardInput(),Utf8);
                        var chunk=new char[131073];
                        var length=reader.ReadBlock(chunk,0,chunk.Length);
                        if(length==chunk.Length)return 64;
                        json=new string(chunk,0,length);
                    }
                    else if(args.Length<4)json=args.Length==2?"{}":args[2];
                    else return 64;
                    json=json.Trim();
                    if(!json.StartsWith("{",StringComparison.Ordinal)|| !json.EndsWith("}",StringComparison.Ordinal))return 64;
                    request="{\"name\":"+Quote(args[1])+",\"arguments\":"+json.Replace("\r"," ").Replace("\n"," ")+"}";
                    break;
                }
                default:return 64;
            }
            var launcher=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FreeHearthstone.exe");
            var start=new ProcessStartInfo(launcher,args[0]=="mcp"?"--mcp":"--jsonl"){
                WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardInput=true,StandardOutputEncoding=Utf8};
            using var child=Process.Start(start) ?? throw new IOException();
            if(request==null)
            {
                return global::FreeHearthstone.ToolPipe.Forward(child);
            }
            var bytes=Utf8.GetBytes(request+"\n");
            if(bytes.Length>131072){child.StandardInput.Close();return 64;}
            child.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            child.StandardInput.Close();
            string answer=child.StandardOutput.ReadToEnd();
            child.WaitForExit();
            if(child.ExitCode!=0||string.IsNullOrWhiteSpace(answer))return 1;
            Console.Write(answer);
            return answer.StartsWith("{\"ok\":true,",StringComparison.Ordinal)?0:2;
        }
        catch(Exception e) when(e is not OutOfMemoryException)
        {Console.Error.WriteLine("FreeHearthstone CLI: "+e.GetType().Name+"。请完整解压并保留同目录的 FreeHearthstone.exe。");return 1;}
    }
}
