#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private readonly Lazy<CardLookup> cardLookup = new(() =>
    {
        using var source = QuickPlay.Resource("SoloStone.CardIndex.tsv");
        return new CardLookup(source);
    });
    private bool readingLibrary;
    private async Task LibraryCommand(string[] fields)
    {
        if (readingLibrary || exporting || operation != null)
        { ArenaSend("info","请等待当前操作完成。"); return; }
        readingLibrary = true;
        try
        {
            var library = PersonalDecks.Current;
            var cards = await Task.Run(() => cardLookup.Value);
            string action = fields[0], id=fields.Length>=2?fields[1]:"";
            if (action == "book-show")
            {
                var record=library.Get(id);
                ArenaSend("book-detail",record.Id,string.Join("|",cards.Entries(record.Data).Select(s=>s.Replace('|',' '))));
                return;
            }
            if (action == "book-copy")
            {
                Clipboard.SetText(library.Get(id).Code);
                ArenaSend("info","已复制原始牌组代码。可返回游戏收藏页导入。");
                return;
            }
            if (action == "book-use")
            {
                if (linkedPlayer == null || waitingLogin || boundGame == null || boundGame.Ended.IsCancellationRequested)
                { ArenaSend("info","请先启动游戏并登录大厅。");return; }
                var row=library.Get(id);
                // Hand only this one user-selected deck to the local helper. No server receives the library.
                WriteLine(playerChannel,"personal\t"+row.Name+"\t"+row.Code);
                return;
            }
            if (action == "book-export")
            {
                string content=await Task.Run(library.ExportText);
                if (content.Length==0){ArenaSend("info","个人牌库还没有套牌。");return;}
                using var box=new SaveFileDialog {Title="导出全部个人套牌",Filter="UTF-8 文本 (*.txt)|*.txt",
                    FileName="FreeHearthstone-Decks-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",AddExtension=true,OverwritePrompt=true};
                if (box.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                // FileMode.CreateNew leaves a pre-existing backup intact even after a stale dialog.
                await Task.Run(()=>PersonalDecks.SaveText(box.FileName,content));
                log.Record(BoardEvent.LibraryExported);
                ArenaSend("info","已导出全部个人套牌。请把备份保存在本机。");
                return;
            }
            if (action == "book-export-selected")
            {
                // Selected export keeps the caller's order and validates every id before the dialog.
                string[] selected=fields.Skip(1).ToArray();
                if (selected.Length==0){ArenaSend("info","请先选择要导出的套牌。");return;}
                if (selected.Length>PersonalDecks.Limit){ArenaSend("info","一次最多导出 "+PersonalDecks.Limit+" 套牌。");return;}
                string content;
                try { content=await Task.Run(()=>library.ExportText(selected)); }
                catch (InvalidDataException) { ArenaSend("info","所选套牌已不存在，请刷新牌库后重试。");return; }
                using var box=new SaveFileDialog {Title="导出所选个人套牌",Filter="UTF-8 文本 (*.txt)|*.txt",
                    FileName="FreeHearthstone-Decks-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",AddExtension=true,OverwritePrompt=true};
                if (box.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                // FileMode.CreateNew leaves a pre-existing backup intact even after a stale dialog.
                await Task.Run(()=>PersonalDecks.SaveText(box.FileName,content));
                log.Record(BoardEvent.LibraryExported);
                ArenaSend("info","已导出所选个人套牌。请把备份保存在本机。");
                return;
            }
            if (action == "book-rename" && fields.Length==3)
                library.Rename(id,fields[2]);
            else if (action == "book-archive")
            {
                library.Archive(id);
                ArenaSend("info","已归档。可在牌库目录的 archive 文件夹中重新导入。");
            }
            else if (action == "book-delete")
            {
                // Batch delete is recoverable: each deck moves to archive/ in one all-or-nothing
                // call, then the refreshed list below lets the UI fall back to the first remaining row.
                int removed=library.DeleteMany(fields.Skip(1));
                ArenaSend("info","已移除 "+removed+" 套牌，可在牌库目录的 archive 文件夹中重新导入。");
            }
            else if (action == "book-move")
            {
                // A malformed direction or field count is rejected by the outer handler; nothing changes.
                if (fields.Length!=4)throw new InvalidDataException("bad_move");
                bool after=fields[3] switch {"before"=>false,"after"=>true,_=>throw new InvalidDataException("bad_direction")};
                library.Move(id,fields[2],after);
            }
            else if (action == "book-folder")
            {
                var path=Path.Combine(ClientSetup.AppData,"SoloStoneMatchLab","PersonalDecks","v1");
                BundleInstall.RequireOrdinaryPath(path);
                Directory.CreateDirectory(path);
                BundleInstall.RequireOrdinaryPath(path);
                Process.Start(new ProcessStartInfo(path){UseShellExecute=true})?.Dispose();
                return;
            }
            else if (action is "book-paste" or "book-file" or "book-local")
            {
                string input;
                int skipped=0;
                if(action=="book-paste")
                {
                    if(!Clipboard.ContainsText()){ArenaSend("info","剪贴板没有文本，请先复制完整套牌代码。");return;}
                    input=Clipboard.GetText();
                }
                else if(action=="book-file")
                {
                    using var dialog=new OpenFileDialog{Title="导入一份或多份卡组文本",Filter="套牌文本|*.txt;*.deck",
                        Multiselect=true, CheckFileExists=true};
                    if(dialog.ShowDialog(DialogOwner)!=DialogResult.OK)return;
                    string[] choices=dialog.FileNames;
                    if(choices.Length>100)throw new InvalidDataException();
                    input=await Task.Run(()=>
                    {
                        var data=new StringBuilder();
                        foreach (var file in choices)
                        {
                            data.AppendLine(PersonalDecks.ReadText(file));
                            if(data.Length>2097152)throw new InvalidDataException();
                        }
                        return data.ToString();
                    });
                }
                else
                {
                    var result=await Task.Run(()=>
                    {
                        var output=new StringBuilder();int missing=0;
                        foreach(string root in new[]{ClientSetup.Mods,ClientSetup.DefaultMods}.Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            var restored=cards.ExtractProfiles(Path.Combine(root,"saves","unlocked","profiles"));
                            if(restored.Text.Length!=0)output.AppendLine(restored.Text);
                            missing+=restored.Skipped;
                        }
                        return (input:output.ToString(),skipped:missing);
                    });
                    input=result.input;skipped=result.skipped;
                    log.Record(BoardEvent.ProfileDecksRead,skipped);
                    if(input.Length==0){ArenaSend("info","未找到可同步的个人构筑。原始记录已保留，旧自动模板不会导入。");return;}
                }
                var receipt=await Task.Run(()=>library.Import(input));
                log.Record(BoardEvent.LibraryStored,receipt.Added);
                if(receipt.Invalid>0) log.Record(BoardEvent.LibraryRejected,receipt.Invalid);
                ArenaSend("info",receipt.Summary+(skipped>0?" 另跳过旧模板或不可读记录 "+skipped+" 条。":""));
            }
            else if (action != "book") return;
            int errors=0;
            var list=await Task.Run(()=>library.Read(()=>errors++));
            log.Record(BoardEvent.LibraryRead,list.Count);
            ArenaSend("book-begin",cards.Meta);
            foreach(var row in list)
                ArenaSend("book-row",row.Id,row.Name,cards.ClassName(row.Data.Hero),row.Data.Format.ToString(),
                    row.Data.CardCount.ToString(),row.Data.Sideboards.Sum(c=>c.qty).ToString(),cards.Pending(row.Data).ToString());
            ArenaSend("book-end",list.Count.ToString());
            if(errors!=0)ArenaSend("info","有 "+errors+" 个不可读文件，原文件已保留。");
        }
        catch(Exception e) when(e is not OutOfMemoryException)
        {
            log.Record(BoardEvent.LibraryRejected,error:e);
            ArenaSend("info",e is IOException?"本机文件不可用或同名文件已存在，请选新文件名重试。":"无法完成牌库操作。请检查输入格式和文件权限。");
        }
        finally{readingLibrary=false;}
    }
}
#endif
