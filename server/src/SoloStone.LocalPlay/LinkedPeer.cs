using System.Globalization;
using System.Net;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using SoloStone.MatchLab;
using SoloStone.Diagnostics;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.LocalPlay;

internal static class LinkedPeer
{
    private static Stream Resource(string name) =>
        typeof(LinkedPeer).Assembly.GetManifestResourceStream("FreeHearthstone."+name)
        ?? throw new InvalidDataException("peer_component_missing");

    // Resolve only known assemblies from the verified, active copy. Never load DLLs from the
    // invite, a server URL, PATH, the executable's current working directory or user content.
    internal static (IBoardFactory Factory,byte[] PublicKey) Projection(string managed)
    {
        using var source=Resource("References");
        using var reader=new StreamReader(source,Encoding.ASCII);
        var pins=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        while(reader.ReadLine() is string line)
        {
            if(line=="") continue;
            var a=line.Split("  ");
            if(a.Length!=2 || a[0].Length!=64 || Path.GetFileName(a[1])!=a[1] || !a[1].EndsWith(".dll",StringComparison.Ordinal))
                throw new InvalidDataException("peer_manifest");
            pins.Add(a[1],a[0]);
        }
        var loader=AssemblyLoadContext.Default;
        loader.Resolving+=(context,name)=>
        {
            if(name.Name=="0Harmony")
            {
                using var lib=Resource("Harmony.dll");
                return context.LoadFromStream(lib);
            }
            string file=name.Name+".dll";
            if(!pins.TryGetValue(file,out var digest))return null;
            var item=new FileInfo(Path.Combine(managed,file));
            if(!item.Exists || item.Length is <=0 or >67108864 || item.LinkTarget!=null)
                throw new InvalidDataException("peer_reference_missing");
            using var stream=item.OpenRead();
            if(!Convert.ToHexString(SHA256.HashData(stream)).Equals(digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("peer_reference_mismatch");
            stream.Position=0;
            return context.LoadFromStream(stream);
        };
        using var adapter=Resource("PeerBoard.dll");
        var entry=loader.LoadFromStream(adapter).GetType("FreeHearthstone.PeerBoard.Entry",true)!;
        return ((IBoardFactory,byte[]))entry.GetMethod("Open",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,null)!;
    }
    internal static int Run(string role,string host)
    {
        if(role is not ("host" or "join") || !IPEndPoint.TryParse(host,out var endpoint) ||
            endpoint.ToString()!=host || !DirectInvite.Valid(endpoint) || role=="host" && endpoint.Port<1024) return 64;
        BoardLog.Begin(true);
        ArenaWire.Accept(BoardLog.Current?.Session);
        using var lease=new Mutex(false,@"Local\FreeHearthstone.GamePeer.v1",out bool acquired);
        if (!acquired) return 2;
        using var stop=new CancellationTokenSource();
        IBoardFactory? factory=null;
        PeerAdmission? admission=null;
        GameServer? server=null;
        Task? worker=null;
        try
        {
            ApplicationConfiguration.Initialize();
            Application.SetDefaultFont(new Font("Microsoft YaHei UI",10f));
            if(!ArenaWire.Attached || !GamePresence.Attach(true) || GamePresence.BoardRoot is not string root) return 2;
            using var watch=GamePresence.Ending.Register(stop.Cancel);
            RulesetCatalog.UseLocalClassicCache();
            DirectInvite? peer=null;
            string? nickname=null;
            while(!stop.IsCancellationRequested)
            {
                ArenaWire.Send("login",new { rejected=nickname!=null });
                var fields=ArenaWire.Read(stop.Token).GetAwaiter().GetResult();
                if(fields==null || fields is ["cancel"])return 0;
                if(fields is not ["connect",var name,var code] || string.IsNullOrWhiteSpace(name) ||
                    name.Length>24 || name.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==UnicodeCategory.Format))continue;
                nickname=name.Trim();
                if(role=="host" && code=="host")break;
                if(role!="join") continue;
                try { peer=DirectInvite.Parse(code);break; }
                catch(Exception e) when(e is InvalidDataException or FormatException or CryptographicException){}
            }
            stop.Token.ThrowIfCancellationRequested();
            if(role=="host")
            {
                var projection=Projection(Path.Combine(root,"client","Hearthstone_Data","Managed"));
                factory=projection.Factory;
                admission=new PeerAdmission(projection.PublicKey);
                server=new GameServer(new(endpoint.Address,endpoint.Port),factory,admission);
                server.Start();
                worker=Task.Run(()=>server.RunAsync(stop.Token));
                peer=admission.Local;
                ArenaWire.SendRaw("peer-invite",admission.Guest.Share());
            }
            stop.Token.ThrowIfCancellationRequested();
            using var windows=new MatchLab.Program.LabWindows(endpoint,false,false,true,new GatewayLogin(peer!,endpoint,nickname!,role=="join"));
            Application.Run(windows);
            return 0;
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { return 0; }
        catch(Exception e) when(e is not OutOfMemoryException)
        {
            BoardLog.Current?.Record(BoardEvent.RuntimeError,error:e.GetBaseException());
            ArenaWire.Send("notice",new { text=e is System.Net.Sockets.SocketException ?
                "主机地址不可用。请填写本机网卡的 IP，确认端口未被占用。" :
                "直连启动失败，请导出排障包并核对双方客户端版本。" });
            return 1;
        }
        finally
        {
            stop.Cancel();
            try {worker?.GetAwaiter().GetResult();} catch(OperationCanceledException){}
            server?.Dispose();
            admission?.Dispose();
            (factory as IDisposable)?.Dispose();
            GamePresence.Release();
            BoardLog.Current?.Record(BoardEvent.PlayerExit);
        }
    }
}
