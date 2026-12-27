#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    private ConnectionProfiles profiles = ConnectionProfiles.Load(AppDomain.CurrentDomain.BaseDirectory,ConnectionProfiles.Home);
    private readonly CancellationTokenSource windowLifetime = new();
    private CancellationTokenSource? download;
    private SignedUpdates? offer;
    private bool checking, updateStartup;
    private string message="";
    private int updatePercent=-1;
    // Automatic update checks: a startup check is not enough for a launcher that stays open for
    // hours. While the player is idle the signed channel is re-read periodically; an unannounced
    // offer is retried until the desktop UI confirms that it displayed the prompt.
    private string announcedTag="";
    private bool announcePending;
    private DateTime lastCheckUtc=DateTime.MinValue;
    private System.Windows.Forms.Timer? updateTimer;
    private const int UpdateTickMilliseconds=60000;
    private static readonly TimeSpan UpdateInterval=TimeSpan.FromMinutes(30);
    // Preset sites: reachability results keyed by normalized address, plus the in-flight probe.
    private readonly Dictionary<string,(string Code,int Ms)> probeResults=new(StringComparer.Ordinal);
    private bool probing;
    private string presetAck="";
    private string failedStage="";
    private bool applying;
    private bool SwitchingBlocked => boundGame!=null || linkedPlayer!=null || operation!=null || exporting ||
        backupBusy || workshopBusy || waitingLogin || openingRoom || RoomAlive;

    private void PublishConnections()
    {
        var choice=profiles.Selected;
        string statuses=string.Join(";",profiles.Presets.Where(p=>probeResults.ContainsKey(p.Address)).Select(p=>{
            var result=probeResults[p.Address];
            return p.Address+"|"+result.Code+"|"+result.Ms.ToString(CultureInfo.InvariantCulture);
        }));
        ArenaSend("connection",choice.Mode,choice.Address,choice.Label,profiles.Automation?"1":"0",
            string.Join(",",profiles.Presets.Select(x=>x.Address)),profiles.Notice,
            statuses,probing?"1":"0",string.Join(",",profiles.Builtin),presetAck,
            gatewayMemory.Exists(choice) ? "1" : "0");
    }
    private bool StagedFor(SignedUpdates? release)
    {
        if (release==null || applying) return false;
        try
        {
            return failedStage!=release.Tag &&
                UpdateInstall.LoadStaged(ConnectionProfiles.Home,profiles.InstallMode,release.Display,false)?.Matches(release)==true;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }
    private string PreviousAvailable()
    {
        try
        {
            if (ReleaseNotice.Parse(ReleaseNotice.Current)==null) return "";
            return UpdateInstall.PreviousVersion(profiles.InstallMode,ConnectionProfiles.Home,ReleaseNotice.Current.Replace("platform-v",""));
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return ""; }
    }
    private void PublishRelease(bool announce=false)
    {
        ArenaSend("release", ReleaseNotice.Current.Replace("platform-v",""),offer?.Display??"",message,
            profiles.AutomaticUpdates?"1":"0", updatePercent.ToString(), announce?"1":"0", checking || applying?"1":"0",
            profiles.InstallMode, StagedFor(offer)?"1":"0", PreviousAvailable());
    }
    private bool ShouldAnnounce() => announcePending && offer!=null && !SwitchingBlocked && uiReady &&
        download==null && !checking && !applying && profiles.AutomaticUpdates;

    private async Task CheckRelease(bool manual)
    {
        if (checking || download!=null || applying) return;
        if (ReleaseNotice.Parse(ReleaseNotice.Current)==null)
        {
            message="当前启动器缺少版本标记，无法检查更新。请从发行页重新获取完整安装包。";
            if (!IsDisposed) PublishRelease();
            return;
        }
        checking=true;
        lastCheckUtc=DateTime.UtcNow;
        message="正在检查更新…";
        PublishRelease();
        try
        {
            var candidate=await SignedUpdates.Latest(windowLifetime.Token);
            if (candidate.NewerThan(ReleaseNotice.Current))
            {
                if (offer?.Tag == candidate.Tag && offer.Digest != candidate.Digest)
                    throw new InvalidDataException("mirror_conflict");
                offer=candidate;
                announcePending=profiles.AutomaticUpdates && candidate.Tag!=announcedTag;
            }
            else { offer=null; announcePending=false; }
            string time=DateTime.Now.ToString("HH:mm",CultureInfo.InvariantCulture);
            message=time+" 检查完成  ·  "+(offer==null?"已是最新版本。":StagedFor(offer)?
                ("新版本 "+offer.Display+" 已准备好，点击「立即更新并重启」完成切换。"):("发现新版本 "+offer.Display+"。"));
        }
        catch (InvalidDataException)
        {
            offer=null;
            announcePending=false;
            message="两个发布站的同版本内容不一致，已暂停更新。稍后会重新检查。";
            lastCheckUtc=DateTime.UtcNow-UpdateInterval+TimeSpan.FromMinutes(5);
        }
        catch(Exception e) when (e is not OutOfMemoryException)
        {
            message=offer==null?"暂时无法核实版本。可稍后重试，游戏不受影响。":("暂时无法核实版本，已有更新 "+offer.Display+" 可继续下载。");
            // A failed automatic check is retried sooner than the normal 30 minute interval.
            if (profiles.AutomaticUpdates) lastCheckUtc=DateTime.UtcNow-UpdateInterval+TimeSpan.FromMinutes(5);
        }
        finally
        {
            checking=false;
            if (!IsDisposed) PublishRelease(ShouldAnnounce());
        }
    }
    // Called when the player becomes idle again and from the minute timer: retries a prompt the
    // desktop UI could not show yet and re-reads the signed channel while automatic checks are on.
    private void AnnounceOrCheck()
    {
        if (IsDisposed || !uiReady || download!=null || checking || applying) return;
        if (ShouldAnnounce()) { PublishRelease(true); return; }
        if (profiles.AutomaticUpdates && !SwitchingBlocked &&
            DateTime.UtcNow-lastCheckUtc>=UpdateInterval) _=CheckRelease(false);
    }
    private void BeginUpdateChecks()
    {
        if (updateTimer!=null) return;
        updateTimer=new System.Windows.Forms.Timer { Interval=UpdateTickMilliseconds };
        updateTimer.Tick+=(_,_)=>AnnounceOrCheck();
        updateTimer.Start();
    }
    private void StopUpdateChecks()
    {
        try { updateTimer?.Stop(); updateTimer?.Dispose(); } catch (Exception e) when (e is not OutOfMemoryException) { }
        updateTimer=null;
    }
    private async Task DownloadRelease(string mirror, bool restart)
    {
        if (download!=null || checking || applying || offer==null || mirror is not ("github" or "cnb")) return;
        var release=offer;
        string mode=profiles.InstallMode;
        bool ready=false;
        using var owner=CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
        download=owner;
        updatePercent=0;
        message=mirror=="cnb"?"从 CNB 下载中…":"从 GitHub 下载中…";
        PublishRelease();
        try
        {
            string folder=Path.Combine(UpdateInstall.UpdatesRoot(ConnectionProfiles.Home),release.Display);
            BundleInstall.RequireOrdinaryPath(folder);
            Directory.CreateDirectory(folder);
            BundleInstall.RequireOrdinaryPath(folder);
            string path=UpdateInstall.ArchivePath(ConnectionProfiles.Home,release.Display);
            bool cached=false;
            if (File.Exists(path))
            {
                if ((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0) throw new InvalidDataException();
                using (var file=File.OpenRead(path))
                    cached=file.Length==release.Size && await Task.Run(()=>BundleInstall.Hash(file))==release.Digest;
                if (!cached) File.Delete(path);
            }
            if (!cached)
            {
                var progress=new Progress<int>(n=>{
                    if (download!=owner || IsDisposed) return;
                    updatePercent=n*90/100;
                    PublishRelease();
                });
                await release.Download(mirror,path,progress,owner.Token);
            }
            owner.Token.ThrowIfCancellationRequested();
            updatePercent=90;
            message="下载完成，正在复核签名摘要并解压到独立版本目录…";
            PublishRelease();
            var extraction=new Progress<int>(n=>{
                if (download!=owner || IsDisposed) return;
                int next=Math.Min(99,90+n/10);
                if (next>updatePercent) { updatePercent=next; PublishRelease(); }
            });
            var staged=await Task.Run(()=>UpdateInstall.Stage(ConnectionProfiles.Home,release,mode,path,
                p=>((IProgress<int>)extraction).Report(p),owner.Token),owner.Token);
            owner.Token.ThrowIfCancellationRequested();
            failedStage="";
            ready=staged.Matches(release);
            message="新版本 "+release.Display+" 已通过校验并解压完成（"+UpdateInstall.ModeLabel(profiles.InstallMode)+"）。点击「立即更新并重启」切换到新版本。";
        }
        catch(Exception e) when (e is not OutOfMemoryException)
        {
            message=owner.IsCancellationRequested?"已取消下载。":e is InvalidDataException?
                "更新包校验或解压未通过，已停止，未替换任何文件。请重新下载或更换下载站。":"下载或解压失败。请检查磁盘空间，或换另一个下载站重试。";
        }
        finally
        {
            download=null;
            updatePercent=-1;
            if (!IsDisposed && (!ready || !restart || SwitchingBlocked)) { PublishRelease(); ArenaSend("info",message); }
        }
        if (ready && restart && !SwitchingBlocked && !IsDisposed && profiles.InstallMode==mode && offer==release)
            await ApplyStagedRelease();
    }
    // Wait for the new launcher to validate its own tag, path and live parent. Starting a
    // process alone is not a successful handoff. Until the acknowledgement we own the UI.
    private async Task<bool> HandOff(UpdateInstall.StagedUpdate target)
    {
        using var current = Process.GetCurrentProcess();
        var plan = new UpdateInstall.HandoffPlan
        {
            Schema = 1, FromVersion = UpdateInstall.Display(ReleaseNotice.Current), ToVersion = target.Display,
            Mode = target.Mode, Executable = target.Executable, PreviousExecutable = Application.ExecutablePath,
            Parent = current.Id, Birth = current.StartTime.ToUniversalTime().Ticks, Ready = Guid.NewGuid().ToString("N")
        };
        using var signal = new EventWaitHandle(false, EventResetMode.ManualReset, UpdateInstall.ReadyEvent(plan.Ready), out bool created);
        if (!created) return false;
        string planPath = UpdateInstall.WriteHandoff(ConnectionProfiles.Home, target.Display, plan);
        try
        {
            var start = new ProcessStartInfo(target.Executable, "--handoff " + current.Id.ToString(CultureInfo.InvariantCulture)
                + " " + UpdateInstall.QuoteArgument(planPath)) { UseShellExecute = false, WorkingDirectory = target.Directory };
            using var next = Process.Start(start);
            if (next == null) return false;
            var deadline = Stopwatch.StartNew();
            while (!signal.WaitOne(0) && !next.HasExited && deadline.Elapsed < TimeSpan.FromSeconds(25) && !IsDisposed)
                await Task.Delay(80);
            return !IsDisposed && !SwitchingBlocked && signal.WaitOne(0) && !next.HasExited;
        }
        finally
        {
            try { File.Delete(planPath); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private Task ApplyStagedRelease() => SwitchVersion(false);
    private async Task SwitchVersion(bool rollback)
    {
        if (applying || download != null || checking) return;
        if (SwitchingBlocked)
        {
            message = "游戏、主机房间或资料操作仍在进行，已保留下载。结束后可点「立即更新并重启」。";
            PublishRelease(); ArenaSend("info", message); return;
        }
        var release = rollback ? null : offer;
        string mode = profiles.InstallMode;
        string display = rollback ? PreviousAvailable() : release?.Display ?? "";
        if (display.Length == 0)
        {
            message = rollback ? "没有可回退的旧版本。" : "当前没有可用的更新。";
            PublishRelease(); return;
        }
        applying = true;
        message = rollback ? "正在核对旧版本签名和文件…" : "正在核对新版本签名和文件…";
        PublishRelease();
        try
        {
            var target = await Task.Run(() => UpdateInstall.VerifiedForStart(ConnectionProfiles.Home, mode, display, release));
            if (IsDisposed || SwitchingBlocked) return;
            if (target == null)
            {
                if (!rollback) failedStage = release!.Tag;
                message = rollback ? "旧版本签名或文件未通过校验，未回退。" : "更新文件未通过校验，请重新下载。";
                return;
            }
            if (UpdateInstall.SamePath(target.Executable, Application.ExecutablePath))
            { message = "已经在运行这个版本。"; return; }
            message = "正在启动 " + display + "，等待新版本确认…";
            PublishRelease();
            if (await HandOff(target))
            {
                updateTimer?.Stop();
                Close();
            }
            else message = "目标版本未确认启动，当前程序已保留。请稍后重试。";
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Record(BoardEvent.RuntimeError, error:e);
            message = "未能切换版本，当前程序和存档已保留。请重试或查看诊断。";
        }
        finally
        {
            applying = false;
            if (!IsDisposed) { PublishRelease(); ArenaSend("info",message); }
        }
    }

    private async Task SetInstallMode(string mode)
    {
        if (applying || download != null || checking || SwitchingBlocked)
        { ArenaSend("info", "请等游戏、主机房间和当前操作结束后再切换安装方式。"); return; }
        mode = UpdateInstall.NormalizeMode(mode);
        if (profiles.InstallMode == mode) { PublishRelease(); return; }
        applying = true;
        try
        {
            if (mode == UpdateInstall.Installed)
            {
                string display = UpdateInstall.Display(ReleaseNotice.Current);
                string servers = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"FreeHearthstone.servers.json");
                string exe = Application.ExecutablePath;
                var installed = await Task.Run(() => UpdateInstall.AdoptInstalled(ConnectionProfiles.Home, exe, display, servers));
                if (IsDisposed) return;
                profiles.SetInstallMode(mode);
                try
                {
                    ClientSetup.Shortcuts(installed, "FreeHearthstone", "", UpdateInstall.InstallRoot(mode, ConnectionProfiles.Home));
                    message = "已安装当前版本，桌面与开始菜单快捷方式已就绪。后续更新将自动沿用安装版。";
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                { message = "程序已安装，未能创建全部快捷方式。可从 " + Path.GetDirectoryName(installed) + " 打开。"; }
            }
            else
            {
                profiles.SetInstallMode(mode);
                message = "已选择免安装版。后续更新会保留旧版本，不创建快捷方式。";
            }
            failedStage = "";
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Record(BoardEvent.RuntimeError,error:e);
            message = "安装方式未更改。请检查安装位置、可用空间和写入权限。";
        }
        finally
        {
            applying = false;
            if (!IsDisposed) { ArenaSend("info", message); PublishRelease(); }
        }
    }

    private async Task CheckPresets(string only)
    {
        if (probing) return;
        var targets=new List<string>();
        if (only.Length>0)
        {
            try { only=ConnectionChoice.Site(only); } catch (Exception e) when (e is InvalidDataException or FormatException) { return; }
            targets.Add(only);
        }
        else targets.AddRange(profiles.Presets.Select(p=>p.Address));
        if (targets.Count==0) { ArenaSend("info","还没有预设站点可检查。请先添加预设站点。"); return; }
        probing=true;
        PublishConnections();
        try
        {
            using var timer=CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
            timer.CancelAfter(TimeSpan.FromSeconds(8));
            var tasks=targets.Select(async address=>{
                var result=await SiteProbe.CheckAsync(address,null,SiteProbe.DefaultTimeout,timer.Token).ConfigureAwait(false);
                return (address,result.Code,result.Ms);
            }).ToArray();
            var results=await Task.WhenAll(tasks);
            foreach (var result in results) probeResults[result.address]=(result.Code,result.Ms);
            ArenaSend("info",SiteProbe.Summary(results));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            ArenaSend("info","连通性检查未能完成，请稍后重试。");
        }
        finally
        {
            probing=false;
            if (!IsDisposed) PublishConnections();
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
                    if (target.Mode != "host" || target.Address != roomAddress) ReleaseRoom(true);
                    if (target.Mode != "join" || target.Address != guestJoinAddress) guestJoinConnect = guestJoinAddress = null;
                    PublishConnections();
                    ArenaSend("connection-saved",target.Label);
                    return;
                case "preset-check":
                    await CheckPresets(args.Length>=2 ? args[1].Trim() : ""); return;
                case "preset-add" when args.Length==3:
                    var added=profiles.AddPreset(args[1].Trim(),args[2].Trim());
                    probeResults.Remove(added.Address);
                    presetAck=added.Address; PublishConnections(); presetAck="";
                    ArenaSend("info","已保存预设站点 "+added.Address+"。");
                    return;
                case "preset-remove" when args.Length==2:
                    var removed = profiles.Presets.FirstOrDefault(p => p.Address == ConnectionChoice.Site(args[1]));
                    profiles.RemovePreset(args[1].Trim());
                    bool erased = removed == null || gatewayMemory.Forget(removed);
                    probeResults.Remove(ConnectionChoice.Site(args[1].Trim()));
                    presetAck=ConnectionChoice.Site(args[1].Trim()); PublishConnections(); presetAck="";
                    ArenaSend("info",erased ? "已删除预设站点 "+ConnectionChoice.Site(args[1])+" 及其本机登录记录。" :
                        "已删除预设站点，但无法清除本机登录记录。请检查本机权限。");
                    return;
                case "preset-reset":
                    profiles.RestoreBuiltinPresets();
                    probeResults.Clear();
                    presetAck="*"; PublishConnections(); presetAck="";
                    ArenaSend("info","已恢复内置预设站点。");
                    return;
                case "credential-forget" when args.Length == 2:
                    if (profiles.Selected.Mode != "gateway" || profiles.Selected.Address != args[1])
                        throw new InvalidDataException("所选服务器已变更，请重新打开连接设置。");
                    bool cleared = gatewayMemory.Forget(profiles.Selected);
                    PublishConnections();
                    ArenaSend("info",cleared ? "已清除该服务器的登录记录，下次进入时请重新输入。" :
                        "清除登录记录失败，请检查本机权限。");
                    return;
                case "release-check": await CheckRelease(true); return;
                case "release-auto" when args.Length==2 && args[1] is "1" or "0":
                    profiles.Save(profiles.Selected,args[1]=="1",profiles.Automation);
                    PublishRelease();
                    if (profiles.AutomaticUpdates)
                    {
                        if (offer!=null && offer.Tag!=announcedTag) announcePending=true;
                        await CheckRelease(false);
                    }
                    return;
                case "release-ack" when args.Length>=2 && args[1] is "0" or "1":
                    // "1": the desktop UI opened or already shows the release dialog for this offer.
                    // "0": it could not show it yet; keep the offer pending and retry when idle.
                    // A stale acknowledgement for an older offer never clears a newer pending one.
                    if (offer==null) return;
                    if (args.Length>=3 && args[2].Length>0 && args[2]!=offer.Display) return;
                    if (args[1]=="1") { announcedTag=offer.Tag; announcePending=false; }
                    return;
                case "release-get" when args.Length==2: await DownloadRelease(args[1], false); return;
                case "release-update" when args.Length==2: await DownloadRelease(args[1], true); return;
                case "release-stop": download?.Cancel(); return;
                case "release-mode" when args.Length==2 && args[1] is "portable" or "installed":
                    await SetInstallMode(args[1]); return;
                case "release-apply": await ApplyStagedRelease(); return;
                case "release-rollback": await SwitchVersion(true); return;
                case "release-folder":
                    var dir=UpdateInstall.UpdatesRoot(ConnectionProfiles.Home);
                    BundleInstall.RequireOrdinaryPath(dir);
                    Directory.CreateDirectory(dir);
                    Process.Start(new ProcessStartInfo(dir){UseShellExecute=true})?.Dispose();
                    return;
            }
        }
        catch(Exception e) when(e is not OutOfMemoryException)
        {
            ArenaSend(args[0]=="connection" || args[0]=="preset-add"?"connection-error":"info",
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
            AnnounceOrCheck();
        }));
    }
}
#endif
