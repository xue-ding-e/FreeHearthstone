using System.Diagnostics;
using System.Text;
using SoloStone.Server.Rules;

namespace FreeHearthstone.Referee;

// Optional tournament desk for a venue without any installed game or player account.
// Run the same Rune screen with only the local referee protocol attached.
internal static class Program
{
    private static readonly UTF8Encoding Utf8=new(false,true);
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"FreeHearthstone.Arena.exe"),
            "--board-ui --referee-only")
        {
            UseShellExecute=false, RedirectStandardInput=true, RedirectStandardOutput=true,
            StandardInputEncoding=Utf8, StandardOutputEncoding=Utf8, WorkingDirectory=AppContext.BaseDirectory
        };
        try
        {
            using var app=Process.Start(start)??throw new IOException();
            var panel=new RefereePanel();
            using var game=new SoloStone.MatchLab.RefereeGame();
            var pipe=app.StandardInput;
            pipe.AutoFlush=true;
            while(!app.HasExited)
            {
                var next=app.StandardOutput.ReadLineAsync();
                while(!next.Wait(250))game.Tick(panel.Current);
                if(next.Result is not {} line)break;
                game.Tick(panel.Current);
                if(line.Length>8196 || !line.StartsWith("@ui\treferee\t",StringComparison.Ordinal))continue;
                var args=line.Split('\t')[2..];
                pipe.WriteLine("referee-busy\t1");
                try
                {
                    if(args is ["game"] && panel.Current!=null)
                    {
                        try {game.AttachCurrent();pipe.WriteLine("info\t已接入离线副本，请在游戏主页按 F6。");}
                        catch(Exception ex) when(ex is not OutOfMemoryException)
                        {pipe.WriteLine("referee-error\t请先启动支持赛事的离线游戏副本，并确保当前没有联机席位。");}
                        continue;
                    }
                    if(args[0] is "new" or "format" or "load" or "detach")game.Dispose();
                    if(args is ["detach"])continue;
                    if(args[0] is "format" or "load")
                    {
                        using var file=new OpenFileDialog {Title=args[0]=="load"?"恢复裁判记录":"载入赛制",Filter="JSON|*.json"};
                        if(file.ShowDialog()!=DialogResult.OK)continue;
                        var info=new FileInfo(file.FileName);
                        if(info.Length is <2 or >1048576 || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                            throw new InvalidDataException();
                        string data=File.ReadAllText(info.FullName,Utf8).Trim();
                        args=[..args,Convert.ToBase64String(Utf8.GetBytes(data))];
                    }
                    string reply=panel.Request(args);
                    if(args[0]=="save" && reply.StartsWith("referee-save\t",StringComparison.Ordinal))
                    {
                        using var file=new SaveFileDialog {Title="保存裁判记录",FileName="FreeHearthstone-draft.json",
                            Filter="JSON|*.json",OverwritePrompt=true};
                        if(file.ShowDialog()!=DialogResult.OK)continue;
                        var bytes=Convert.FromBase64String(reply.Split('\t')[1]);
                        string pending=file.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
                        using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        {output.Write(bytes);output.Flush(true);}
                        File.Move(pending,file.FileName,true);
                        pipe.WriteLine("info\t裁判记录已保存，请保管好未公开的选择与随机种子。");
                    }
                    else pipe.WriteLine(reply);
                }
                catch(Exception ex) when(ex is not OutOfMemoryException)
                {pipe.WriteLine("referee-error\t操作未完成，请确认步骤、文件格式与版本。");}
                finally {pipe.WriteLine("referee-busy\t0");}
            }
            app.WaitForExit();
            return app.ExitCode;
        }
        catch(Exception ex) when(ex is not OutOfMemoryException)
        {
            MessageBox.Show("请从完整的裁判台目录启动，确认同目录包含 FreeHearthstone.Arena.exe。","FreeHearthstone");
            return 1;
        }
    }
}
