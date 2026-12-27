#if QUICK_PLAY
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.MatchLink;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private Process? workshop;
    private StreamWriter? workshopInput;
    private bool workshopBusy;
    private bool startingPuzzle;

    private async Task OpenGamePuzzle(byte[] document)
    {
        if (document.Length is 0 or > PuzzleTransfer.MaxBytes) throw new InvalidDataException();
        if (profiles.Selected.Mode != "offline" || linkedPlayer != null || !ClientSetup.AlreadyPrepared)
        {
            ArenaSend("puzzle-error","请先准备游戏并选择离线模式，再从工坊开始挑战。联机时也可在游戏主页按 F12 打开题库。");
            return;
        }
        if (boundGame == null)
        {
            startingPuzzle = true;
            try { await Run(false); }
            finally { startingPuzzle = false; }
        }
        var game = boundGame;
        if (game == null || game.Ended.IsCancellationRequested)
        { ArenaSend("puzzle-error","尚未进入游戏。请完成启动后重试。"); return; }
        string reports = Path.Combine(ClientSetup.Mods, "reports");
        var ended = game.Ended;
        var nonce = PuzzleTransfer.Send(reports, game.Run, document, DateTime.UtcNow);
        try
        {
            ActivateWindow(game.MainWindow);
            var elapsed = Stopwatch.StartNew();
            while (!IsDisposed && !ended.IsCancellationRequested && elapsed.Elapsed < TimeSpan.FromSeconds(60))
            {
                var result = PuzzleTransfer.Status(reports, game.Run, nonce);
                if (result == PuzzleTransfer.Result.Opened)
                {
                    ArenaSend("info","题目已在游戏里选中，点击「开始挑战」进入棋盘。");
                    ActivateWindow(game.MainWindow);
                    return;
                }
                if (result != PuzzleTransfer.Result.Waiting)
                {
                    ArenaSend("puzzle-error", result == PuzzleTransfer.Result.Busy
                        ? "游戏中已有对局，请结束后再打开谜题。" : "游戏未能验证题目。请核对卡牌、规则和组件版本。");
                    return;
                }
                await Task.Delay(250, windowLifetime.Token);
            }
            if (!IsDisposed) ArenaSend("puzzle-error","游戏未确认接收。请在游戏主页重试，并确认已更新谜题组件。");
        }
        finally { PuzzleTransfer.Finish(reports, game.Run, nonce); }
    }

    private void CloseWorkshop()
    {
        var old=workshop;
        workshop=null;
        try{workshopInput?.Dispose();}catch(IOException){}
        workshopInput=null;
        try { if(old!=null && !old.HasExited && !old.WaitForExit(750)) old.Kill(); }
        catch(Exception e) when(e is not OutOfMemoryException){}
        old?.Dispose();
    }
    private async Task PuzzleCommand(string[] args)
    {
        bool referee=args[0]=="referee";
        string error=referee?"referee-error":"puzzle-error";
        string busy=referee?"referee-busy":"puzzle-busy";
        if(workshopBusy || operation!=null) { ArenaSend(error,"请等待当前操作完成。");return; }
        workshopBusy=true;
        ArenaSend(busy,"1");
        try
        {
            if(args.Length<2)return;
            string command=string.Join("\t",args.Skip(referee?0:1));
            if(referee && args[1]=="game")
            {
                if(profiles.Selected.Mode!="offline" || linkedPlayer!=null || !ClientSetup.AlreadyPrepared)
                {ArenaSend(error,"请先准备游戏并选择离线模式。");return;}
                if(boundGame==null)
                {
                    startingPuzzle=true;
                    try { await Run(false); }
                    finally { startingPuzzle=false; }
                }
                var game=boundGame;
                if(game==null || game.Ended.IsCancellationRequested){ArenaSend(error,"未找到已就绪的离线副本。");return;}
                command="referee\tgame\t"+game.Run.ToString("N")+"\t"+game.Birth.ToString(System.Globalization.CultureInfo.InvariantCulture);
                ActivateWindow(game.MainWindow);
            }
            else if(referee && args[1] is "format" or "load")
            {
                using var file=new OpenFileDialog {Title=args[1]=="load"?"恢复裁判记录":"载入赛事格式",Filter="JSON|*.json"};
                if(file.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                var raw=PersonalDecks.ReadText(file.FileName,args[1]=="load"?1048576:65536);
                command+="\t"+Convert.ToBase64String(Encoding.UTF8.GetBytes(raw.Trim().TrimStart('\uFEFF')));
            }
            else if (!referee && args[1] is "file" or "paste")
            {
                string raw;
                if(args[1]=="file")
                {
                    using var chooser=new OpenFileDialog { Title="导入社区谜题",Filter="谜题文件|*.json;*.fhp;*.txt",CheckFileExists=true };
                    if(chooser.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                    raw=PersonalDecks.ReadText(chooser.FileName,32768);
                }
                else raw=Clipboard.GetText();
                raw=raw.Trim();
                if(raw.Length==0 || Encoding.UTF8.GetByteCount(raw)>32768)
                { ArenaSend("puzzle-error","请复制一份完整的分享码或小于 32 KiB 的 JSON。");return; }
                command="import\t"+Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
            }
            if(workshop==null || workshop.HasExited)
            {
                CloseWorkshop();
                var token=windowLifetime.Token;
                string program=await Task.Run(()=>QuickPlay.PlatformTools(_=>{},token),token);
                token.ThrowIfCancellationRequested();
                var start=new ProcessStartInfo(program,"--workshop"){ WorkingDirectory=Path.GetDirectoryName(program)! };
                Pipes(start);
                start.EnvironmentVariables[SoloStone.Diagnostics.BoardPaths.LocationVariable]="1";
                workshop=Process.Start(start)??throw new InvalidOperationException();
                workshop.ErrorDataReceived+=(_,_)=>{};
                workshop.BeginErrorReadLine();
                workshopInput=InputOf(workshop);
            }
            var pending=workshop.StandardOutput.ReadLineAsync();
            await workshopInput!.WriteLineAsync(command);
            if(await Task.WhenAny(pending,Task.Delay(30000,windowLifetime.Token))!=pending)
            {CloseWorkshop();throw new TimeoutException();}
            string reply=await pending??throw new IOException();
            if(reply.Length>(referee?1500000:600000))throw new InvalidDataException();
            int index=reply.IndexOf('\t');
            if(index<1)throw new InvalidDataException();
            string data=reply.Substring(index+1);
            if(referee)
            {
                if(args[1]=="detach" && reply=="referee-detached\t1")return;
                if(reply.StartsWith("referee-save\t",StringComparison.Ordinal) && args[1]=="save")
                {
                    using var save=new SaveFileDialog{Title="保存裁判记录",Filter="JSON|*.json",
                        FileName="FreeHearthstone-draft.json",OverwritePrompt=true};
                    if(save.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                    string value=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(data));
                    await Task.Run(()=>PersonalDecks.SaveText(save.FileName,value));
                    ArenaSend("info","裁判记录已保存。文件含双方选择与随机种子，请由裁判保管。");
                }
                else if(reply.StartsWith("referee-view\t",StringComparison.Ordinal))
                {
                    ArenaSend("referee-view",data);
                    if(args[1]=="game")ArenaSend("info","请在游戏主页按 F6。使用原生收藏搜索后再按 F6，选择当前页卡牌。");
                }
                else ArenaSend(error,"未应用操作，请检查步骤、格式或记录版本。"+data);
                return;
            }
            switch(reply.Substring(0,index))
            {
                case "view":ArenaSend("puzzle-view",data);break;
                case "game":
                    if (args.Length != 3 || args[1] != "game") throw new InvalidDataException();
                    await OpenGamePuzzle(Convert.FromBase64String(data));
                    break;
                case "copy":
                    if(args[1]!="copy" || !data.StartsWith("FHP1.",StringComparison.Ordinal)) throw new InvalidDataException();
                    Clipboard.SetText(data);
                    ArenaSend("info","分享码已复制，包含题目初始配置，不含你的操作记录。");break;
                case "export":
                    if(args[1]!="export")throw new InvalidDataException();
                    using(var box=new SaveFileDialog{Title="另存为可编辑谜题",FileName="FreeHearthstone-puzzle.json",Filter="JSON|*.json",
                        OverwritePrompt=true})
                    {
                        if(box.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                        string value=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(data));
                        await Task.Run(()=>PersonalDecks.SaveText(box.FileName,value));
                        ArenaSend("info","已导出完整题目。修改后可从文件导入。");
                    }
                    break;
                default:ArenaSend("puzzle-error","未应用这次操作，题目保持原样。"+data);break;
            }
        }
        catch(Exception e) when(e is not OutOfMemoryException)
        { if(!IsDisposed)ArenaSend(error,"本机工具未能完成操作，请检查文件与版本。"); }
        finally { workshopBusy=false;if(!IsDisposed)ArenaSend(busy,"0"); }
    }
}
#endif
