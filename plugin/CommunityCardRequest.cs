using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

// A deliberately narrow mailbox. A file is only a request for a confirmation popup.
// A stale run, a live match, an ambiguous profile or an expired confirmation cannot write.
internal static class CommunityCardRequest
{
    private static long next;
    private static bool showing;
    internal static void Poll(OfflineLaunchContext context,LocalProfile profile)
    {
        long now=DateTime.UtcNow.Ticks;
        if (showing || now<next || context.LaneId!=0 || context.SnapshotId!=null || SaveHold.Held) return;
        next=now+TimeSpan.TicksPerSecond;
        string file=Path.Combine(context.Reports,"fh-card.request");
        try
        {
            if(!File.Exists(file))return;
            var item=new FileInfo(file);
            if(item.Length>256 || (item.Attributes&FileAttributes.ReparsePoint)!=0)return;
            var parts=File.ReadAllText(file,Encoding.ASCII).Split('|');
            if(parts.Length!=5 || !Guid.TryParseExact(context.RunId,"D",out var run) || parts[0]!=run.ToString("D") ||
                !Guid.TryParseExact(parts[1],"N",out var request) ||
                !long.TryParse(parts[2],NumberStyles.None,CultureInfo.InvariantCulture,out long until) ||
                until<now || until>now+TimeSpan.TicksPerMinute*3 ||
                parts[3].Length<1 || parts[3].Length>64 || parts[3].Any(c=>!(char.IsLetterOrDigit(c)||c=='_')) ||
                !int.TryParse(parts[4],NumberStyles.None,CultureInfo.InvariantCulture,out int count) || count<1 || count>2)return;
            if(!ClientBridge.HomeIdle() || NativeProfileSelector.SwitchBlocker()!=null)return;
            string id=parts[3];
            File.Delete(file);
            void Report(string status)
            {
                try
                {
                    string path=Path.Combine(context.Reports,"fh-card-"+request.ToString("N")+".reply");
                    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        var bytes=Encoding.ASCII.GetBytes(status);f.Write(bytes,0,bytes.Length);
                    }
                }
                catch(IOException){} catch(UnauthorizedAccessException){}
            }
            if(LocalCrafting.GetIneligibility(id)!=CraftIneligibility.None || count>LocalCrafting.Playset(id))
            {Report("not_eligible");return;}
            if(profile.Collection.TryGetValue(id,out int have) && have>=count){Report("already_owned");return;}
            string name=DefLoader.Get()?.GetEntityDef(id)?.GetName();
            var manager=DialogManager.Get();
            if(manager==null || string.IsNullOrWhiteSpace(name)){Report("missing_definition");return;}
            showing=true;
            manager.ShowUniquePopup(new AlertPopup.PopupInfo {
                m_id="FREEHEARTHSTONE_LOCAL_CARD",m_headerText="FreeHearthstone · 离线收藏",
                m_text="本机工具请求将当前离线存档中的「"+name+"」补至 "+count+" 张。确认后会先备份。不会改动战网账号。请在下次启动或切换存档后查看。",
                m_showAlertIcon=false,m_responseDisplay=AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_confirmText="备份并补齐",m_cancelText="取消",m_keyboardEscIsCancel=true,
                m_responseCallback=(response,data)=>{
                    showing=false;
                    if(response!=AlertPopup.Response.CONFIRM){Report("declined");return;}
                    if(DateTime.UtcNow.Ticks>until || !ReferenceEquals(profile,LocalLadder.Profile) ||
                        NativeProfileSelector.InMatch || SaveHold.Held || profile.HasPendingMatch)
                    {Report("expired");return;}
                    try{Report(profile.CommunityPlayset(id,count)>0?"granted":"already_owned");}
                    catch(Exception){Report("refused");}
                }
            });
        }
        catch(Exception e) {showing=false;NativeProfileSelector.Log("LOCAL_CARD "+e.GetType().Name);}
    }
}
