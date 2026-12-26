#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;
using SoloStone.MatchLink;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private CancellationTokenSource? automation;
    private Guid puzzleConsent;
    private string? playerView;
    private readonly Dictionary<string,DateTime> requests=new(StringComparer.Ordinal);
    private static readonly Regex CardId=new(@"\A[A-Za-z0-9_]{1,64}\z",RegexOptions.CultureInvariant);
    private void SetAutomation()
    {
        puzzleConsent=Guid.Empty;
        automation?.Cancel();
        automation?.Dispose();
        automation=null;
        if (!profiles.Automation || IsDisposed) { playerView=null;return; }
        automation=CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        var stop=automation.Token;
        _=Task.Run(async ()=>{
            try
            {
                using var identity=WindowsIdentity.GetCurrent();
                var sid=identity.User??throw new UnauthorizedAccessException();
                var security=new PipeSecurity();
                security.SetAccessRuleProtection(true,false);
                security.SetOwner(sid);
                security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),
                    PipeAccessRights.FullControl,AccessControlType.Deny));
                security.AddAccessRule(new PipeAccessRule(sid,PipeAccessRights.FullControl,AccessControlType.Allow));
                while(!stop.IsCancellationRequested)
                {
                    using var pipe=new NamedPipeServerStream("FreeHearthstone.Local.v1."+sid.Value,PipeDirection.InOut,1,
                        PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,65536,security);
                    using var registration=stop.Register(pipe.Dispose);
                    try
                    {
                        await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
                        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
                        timeout.CancelAfter(TimeSpan.FromSeconds(5));
                        using var registration2=timeout.Token.Register(pipe.Dispose);
                        var buffer=new byte[256];int total=0;
                        while(total<buffer.Length)
                        {
                            int count=await pipe.ReadAsync(buffer,total,buffer.Length-total,timeout.Token).ConfigureAwait(false);
                            if(count==0)break;
                            total+=count;
                            if(Array.IndexOf(buffer,(byte)10,0,total)>=0)break;
                        }
                        if(total==0 || total==buffer.Length || buffer[total-1]!=10)continue;
                        var input=Encoding.ASCII.GetString(buffer,0,total).TrimEnd('\n','\r').Split('\t');
                        timeout.CancelAfter(TimeSpan.FromSeconds(90));
                        var reply=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                        using var abandoned=timeout.Token.Register(()=>reply.TrySetCanceled());
                        Dispatch(async ()=>{
                            try
                            {
                                if(stop.IsCancellationRequested||reply.Task.IsCompleted)return;
                                string answer = input[0] is "game_puzzle_status" or "game_puzzle_action"
                                    ? await RunPuzzleCommand(input, timeout.Token) : AutomationCall(input);
                                reply.TrySetResult(answer);
                            }
                            catch(Exception e) when(e is not OutOfMemoryException){ reply.TrySetResult(Failure("operation_refused")); }
                        });
                        var response=await reply.Task.ConfigureAwait(false);
                        byte[] bytes=Encoding.UTF8.GetBytes(response+"\n");
                        await pipe.WriteAsync(bytes,0,bytes.Length,timeout.Token).ConfigureAwait(false);
                        await pipe.FlushAsync(timeout.Token).ConfigureAwait(false);
                    }
                    catch(Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) {}
                }
            }
            catch(Exception e) when(e is not OutOfMemoryException && !stop.IsCancellationRequested)
            {
                Dispatch(()=>ArenaSend("info","本机 AI 接口启动失败。请关闭后再开启。"));
            }
        });
    }
    private static string Failure(string code)=>"{\"error\":\""+code+"\"}";
    private static string Answer(string code)=>"{\"status\":\""+code+"\"}";
    private async Task<string> RunPuzzleCommand(string[] args, CancellationToken token)
    {
        var game = boundGame;
        bool Online() => profiles.Selected.Mode != "offline" || linkedPlayer != null;
        if (game == null || game.Ended.IsCancellationRequested || Online()) return Failure("offline_game_required");
        if (!profiles.Automation || token.IsCancellationRequested) return Failure("automation_disabled");
        string command;
        if (args.Length == 1 && args[0] == "game_puzzle_status") command = "status";
        else if (args.Length == 4 && args[0] == "game_puzzle_action" &&
            args[1] is string action && args[2] is string revision && args[3] is string value &&
            action is "open" or "start" or "act" or "undo" or "restart" or "next" or "exit" &&
            Guid.TryParseExact(revision, "N", out var stamp) && stamp != Guid.Empty &&
            value.Length is > 0 and <= 64 && Regex.IsMatch(value, @"\A[A-Za-z0-9_:-]+\z", RegexOptions.CultureInvariant))
        {
            if (puzzleConsent != game.Run)
            {
                if (MessageBox.Show(DialogOwner, "允许本机 AI 操作这次启动的离线谜题吗？可选择题目、出牌、撤销和退出谜题。不会登录、操作联机对局或修改个人套牌。关闭本机 AI 接口或退出游戏即撤销。",
                    "FreeHearthstone · 离线谜题授权", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return Answer("declined");
                if (token.IsCancellationRequested || game != boundGame || game.Ended.IsCancellationRequested ||
                    !profiles.Automation || Online()) return Failure("session_changed");
                puzzleConsent = game.Run;
            }
            command = action + "|" + revision + "|" + value;
        }
        else return Failure("invalid_arguments");
        string reports = Path.Combine(ClientSetup.Mods, "reports");
        PuzzleTransfer.ClearCommand(reports, game.Run, Guid.Empty, DateTime.UtcNow);
        var nonce = PuzzleTransfer.Submit(reports, game.Run, command, DateTime.UtcNow);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token, game.Ended);
            deadline.CancelAfter(TimeSpan.FromSeconds(4));
            while (!deadline.IsCancellationRequested && game == boundGame && profiles.Automation && !Online())
            {
                var reply = PuzzleTransfer.ReadAnswer(reports, game.Run, nonce);
                if (reply != null) return reply;
                await Task.Delay(75, deadline.Token);
            }
        }
        catch (OperationCanceledException) { }
        finally { PuzzleTransfer.ClearCommand(reports, game.Run, nonce, DateTime.UtcNow); }
        return Failure("puzzle_client_unavailable");
    }
    private string AutomationCall(string[] args)
    {
        if (!profiles.Automation || automation==null || args.Length==0 || automation.IsCancellationRequested)
            return Failure("automation_disabled");
        bool playing=boundGame!=null && !boundGame.Ended.IsCancellationRequested;
        string B(bool b)=>b?"true":"false";
        switch (args[0])
        {
            case "launcher_status" when args.Length==1:
                return "{\"installed\":"+B(ClientSetup.AlreadyPrepared)+",\"game\":"+B(playing)+
                    ",\"busy\":"+B(operation!=null)+",\"mode\":\""+profiles.Selected.Mode+
                    "\",\"linked\":"+B(playing && linkedPlayer is {HasExited:false})+
                    ",\"update_available\":"+B(offer!=null)+",\"can_read_view\":"+B(playing && playerView!=null)+"}";
            case "game_view" when args.Length==1:
                if(!playing || playerView==null || linkedPlayer is not {HasExited:false}) return Failure("no_live_view");
                return playerView;
            case "game_show" when args.Length==1:
                if(!playing)return Failure("no_game");
                ActivateWindow(boundGame!.MainWindow);
                return Answer("requested");
            case "launcher_check" when args.Length==1:
                if(operation!=null || exporting || playing)return Failure("busy");
                _=Run(true);
                return Answer("checking");
            case "launcher_updates" when args.Length==1:
                if(checking || download!=null)return Failure("busy");
                _=CheckRelease(true);
                return Answer("checking");
            case "game_start" when args.Length==1:
                if(operation!=null || exporting || playing)return Failure("busy");
                if(MessageBox.Show(DialogOwner,"本机 AI 请求启动游戏。当前连接方式为 "+profiles.Selected.Label+
                    "。是否继续？","FreeHearthstone",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return Answer("declined");
                if(operation!=null || boundGame!=null || !profiles.Automation)return Failure("busy");
                _=Run(false);
                return Answer("requested");
            case "launcher_open" when args.Length==2 && args[1] is "home" or "play" or "library" or "data" or "rank" or
                "friends" or "tools" or "puzzles" or "connections" or "updates":
                if (operation!=null || waitingLogin || consent!=null)return Failure("busy");
                ArenaSend("navigate",args[1]);
                return Answer("requested");
            case "collection_request" when args.Length==3:
            case "collection_result" when args.Length==2:
                if(!playing || profiles.Selected.Mode!="offline" || linkedPlayer!=null)return Failure("offline_game_required");
                return CardRequest(args,boundGame!);
            default:return Failure("unknown_action");
        }
    }
    private string CardRequest(string[] args,LinkedGame owner)
    {
        string folder=Path.Combine(ClientSetup.Mods,"reports");
        BundleInstall.RequireOrdinaryPath(folder);
        var now=DateTime.UtcNow;
        if(args[0]=="collection_result")
        {
            if(!Guid.TryParseExact(args[1],"N",out _) || !requests.TryGetValue(args[1],out var expiry))return Failure("unknown_request");
            var reply=Path.Combine(folder,"fh-card-"+args[1]+".reply");
            if(!File.Exists(reply))return Answer(now>expiry?"expired":"waiting_for_player");
            var info=new FileInfo(reply);
            if(info.Length is <1 or >32 || (info.Attributes&FileAttributes.ReparsePoint)!=0)return Failure("invalid_reply");
            string status=File.ReadAllText(reply,Encoding.ASCII);
            return status is "granted" or "declined" or "refused" or "not_eligible" or "missing_definition" or
                "expired" or "already_owned" ? Answer(status):Failure("invalid_reply");
        }
        if(!CardId.IsMatch(args[1]) || args[2] is not ("1" or "2") ||
            !cardLookup.Value.Available(args[1]))return Failure("unsupported_card");
        if(requests.Count>=32)return Failure("request_limit");
        string file=Path.Combine(folder,"fh-card.request");
        if(File.Exists(file))
        {
            var item=new FileInfo(file);
            if ((item.Attributes&FileAttributes.ReparsePoint)!=0 || item.Length>256)return Failure("invalid_request_file");
            var parts=File.ReadAllText(file,Encoding.ASCII).Split('|');
            if(parts.Length==5 && parts[0]==owner.Run.ToString("D") && long.TryParse(parts[2],out long time) && time>now.Ticks)
                return Failure("pending_request");
            File.Delete(file);
        }
        string id=Guid.NewGuid().ToString("N");
        var until=now.AddMinutes(2);
        string tmp=file+"."+id+".tmp";
        byte[] data=Encoding.ASCII.GetBytes(string.Join("|",owner.Run.ToString("D"),id,until.Ticks.ToString(),args[1],args[2]));
        using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) output.Write(data,0,data.Length);
        try{File.Move(tmp,file);}finally{if(File.Exists(tmp))File.Delete(tmp);}
        requests.Add(id,until);
        return "{\"status\":\"waiting_for_player\",\"request\":\""+id+"\",\"expires_seconds\":120}";
    }
}
#endif
