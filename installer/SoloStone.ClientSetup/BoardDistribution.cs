#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private readonly ConnectionProfiles profiles = ConnectionProfiles.Load(AppDomain.CurrentDomain.BaseDirectory,ConnectionProfiles.Home);
    private readonly CancellationTokenSource windowLifetime = new();
    private CancellationTokenSource? download;
    private SignedUpdates? offer;
    private bool checking, updateStartup;
    private string message="";
    private int updatePercent=-1;
    private void PublishConnections()
    {
        var choice=profiles.Selected;
        ArenaSend("connection",choice.Mode,choice.Address,choice.Label,profiles.Automation?"1":"0",
            string.Join(",",profiles.Presets.Select(x=>x.Address)),profiles.Notice);
    }
    private void PublishRelease(bool announce=false)
    {
        ArenaSend("release", ReleaseNotice.Current.Replace("platform-v",""),offer?.Display??"",message,
            profiles.AutomaticUpdates?"1":"0", updatePercent.ToString(), announce?"1":"0", checking?"1":"0");
    }
    private async Task CheckRelease(bool manual)
    {
        if (checking || download!=null || ReleaseNotice.Parse(ReleaseNotice.Current)==null) return;
        checking=true;
        message="正在检查更新…";
        PublishRelease();
        try
        {
            var candidate=await SignedUpdates.Latest(windowLifetime.Token);
            if (candidate.NewerThan(ReleaseNotice.Current) &&
                (offer==null || ReleaseNotice.Parse(candidate.Tag)>ReleaseNotice.Parse(offer.Tag))) offer=candidate;
            message=offer==null?"已是最新版本。":"发现新版本 "+offer.Display;
        }
        catch(Exception e) when (e is not OutOfMemoryException)
        {
            message="暂时无法核实版本。可稍后重试，游戏不受影响。";
        }
        finally
        {
            checking=false;
            if (!IsDisposed) PublishRelease(!manual && offer!=null && boundGame==null && operation==null);
        }
    }
    private async Task DownloadRelease(string mirror)
    {
        if (download!=null || checking || offer==null || mirror is not ("github" or "cnb")) return;
        var release=offer;
        using var owner=CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        download=owner;
        updatePercent=0;
        message=mirror=="cnb"?"从 CNB 下载中…":"从 GitHub 下载中…";
        PublishRelease();
        try
        {
            var dir=Path.Combine(ConnectionProfiles.Home,"Updates",release.Display);
            BundleInstall.RequireOrdinaryPath(dir);
            Directory.CreateDirectory(dir);
            BundleInstall.RequireOrdinaryPath(dir);
            var path=Path.Combine(dir,SignedUpdates.AssetName);
            if (File.Exists(path))
            {
                if ((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException();
                using var file=File.OpenRead(path);
                if (file.Length!=release.Size || await Task.Run(()=>BundleInstall.Hash(file))!=release.Digest)
                    throw new InvalidDataException();
            }
            else
            {
                var progress=new Progress<int>(n=>{
                    if (download!=owner || IsDisposed) return;
                    updatePercent=n;
                    PublishRelease();
                });
                await release.Download(mirror,path,progress,owner.Token);
            }
            owner.Token.ThrowIfCancellationRequested();
            message="校验通过。请解压到新目录，退出旧版后打开新程序。";
            try { Process.Start(new ProcessStartInfo(dir) {UseShellExecute=true})?.Dispose(); }
            catch(Exception) { message="已保存到本地 FreeHearthstone 的 Updates 目录。"; }
        }
        catch(Exception e) when (e is not OutOfMemoryException)
        {
            message=owner.IsCancellationRequested?"已取消下载。":e is InvalidDataException?
                "校验未通过，已停止。请检查已有文件或更换下载站。":"下载失败。请检查磁盘空间，或换另一个下载站重试。";
        }
        finally
        {
            download=null;
            updatePercent=-1;
            if (!IsDisposed) { PublishRelease(); ArenaSend("info",message); }
        }
    }
    private async Task DistributionCommand(string[] args)
    {
        try
        {
            switch (args[0])
            {
                case "automation" when args.Length==2 && args[1] is "0" or "1":
                    profiles.Save(profiles.Selected,profiles.AutomaticUpdates,args[1]=="1");
                    SetAutomation();
                    PublishConnections();
                    if (linkedPlayer!=null && !waitingLogin) WriteLine(playerChannel,"view-refresh");
                    ArenaSend("info",profiles.Automation?"本机 AI 接口已开启。仅允许本机当前用户访问。":"本机 AI 接口已关闭。");
                    return;
                case "connection" when args.Length==4:
                    if (operation!=null || boundGame!=null || linkedPlayer!=null)
                        throw new InvalidDataException("游戏运行期间不能切换连接。请先正常退出游戏。");
                    var target=profiles.Choice(args[1],args[2].Trim(),args[3].Trim());
                    profiles.Save(target,profiles.AutomaticUpdates,profiles.Automation);
                    PublishConnections();
                    ArenaSend("connection-saved",target.Label);
                    return;
                case "release-check": await CheckRelease(true); return;
                case "release-auto" when args.Length==2 && args[1] is "1" or "0":
                    profiles.Save(profiles.Selected,args[1]=="1",profiles.Automation);
                    PublishRelease();
                    if (profiles.AutomaticUpdates) await CheckRelease(true);
                    return;
                case "release-get" when args.Length==2: await DownloadRelease(args[1]); return;
                case "release-stop": download?.Cancel(); return;
                case "release-folder":
                    var dir=Path.Combine(ConnectionProfiles.Home,"Updates");
                    BundleInstall.RequireOrdinaryPath(dir);
                    Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo(dir){UseShellExecute=true})?.Dispose();
                    return;
            }
        }
        catch(Exception e) when(e is not OutOfMemoryException)
        {
            ArenaSend(args[0]=="connection"?"connection-error":"info",
                e is InvalidDataException ? e.Message:"无法保存设置，请检查本机权限。");
        }
    }
    private void ObserveOffline(LinkedGame game)
    {
        var observer=LinkedGame.Open(ClientSetup.Mods,game.Run,0,game.Birth) ??
            throw new BootFailure(244,"游戏已退出。");
        boundGame=observer;
        log.Record(BoardEvent.GameWatchStarted);
        ArenaSend("game","游戏已启动，离线模式");
        observer.Ended.Register(()=>Dispatch(()=>{
            if (boundGame!=observer) return;
            log.Record(BoardEvent.GameWatchExited);
            boundGame=null;
            requests.Clear();
            observer.Dispose();
            ArenaSend("offline","游戏已退出");
            Configuration();
        }));
    }
}
#endif
