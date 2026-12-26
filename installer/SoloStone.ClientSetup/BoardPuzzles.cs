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
        if(workshopBusy || operation!=null) { ArenaSend("puzzle-error","请等待当前操作完成。");return; }
        workshopBusy=true;
        ArenaSend("puzzle-busy","1");
        try
        {
            if(args.Length<2)return;
            string command=string.Join("\t",args.Skip(1));
            if (args[1] is "file" or "paste")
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
            if(reply.Length>600000)throw new InvalidDataException();
            int index=reply.IndexOf('\t');
            if(index<1)throw new InvalidDataException();
            string data=reply.Substring(index+1);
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
        { if(!IsDisposed)ArenaSend("puzzle-error","谜题工具无法读取，请检查文件或重新打开题库。"); }
        finally { workshopBusy=false;if(!IsDisposed)ArenaSend("puzzle-busy","0"); }
    }
}
#endif
