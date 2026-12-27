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
    // A linked game or its companion may be restarted after a crash. Keep the other seat's room
    // and its resume token alive long enough for the Windows client, plugin check and rejoin to
    // complete; the invited test realm default (45 s) is shorter than a cold game start.
    internal const int ReconnectSeconds = 240;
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
    // This headless process owns only the temporary listening socket and authoritative room.
    // It is launched after the host confirms, using the same verified package as the seat.
    internal static int HostRoom(string host,bool teamRoom=false)
    {
        if (!IPEndPoint.TryParse(host, out var endpoint) || endpoint.ToString() != host ||
            !DirectInvite.Valid(endpoint) || endpoint.Port < 1024 || !Console.IsInputRedirected ||
            !Console.IsOutputRedirected || Environment.GetEnvironmentVariable(BoardPaths.LocationVariable) != "1") return 64;
        LinkedGame? owner = null;
        IBoardFactory? factory = null;
        try
        {
            BoardPaths.Check(false);
            string root = BoardPaths.Root;
            owner = LinkedGame.Inherit(root);
            if (owner == null || owner.Ended.IsCancellationRequested) return 2;
            CancellationToken? Bind(string command)
            {
                if (command.Split('\t') is not ["bind", var run, var birth] ||
                    !Guid.TryParseExact(run, "D", out var instance) ||
                    !long.TryParse(birth, NumberStyles.None, CultureInfo.InvariantCulture, out long stamp) || stamp <= 0)
                    return null;
                if (owner.Run == instance && owner.Birth == stamp) return owner.Ended;
                if (!owner.Ended.IsCancellationRequested) return null;
                var replacement = LinkedGame.Open(root, instance, 0, stamp);
                if (replacement == null) return null;
                owner.Dispose();
                owner = replacement;
                return owner.Ended;
            }
            RulesetCatalog.UseLocalClassicCache();
            var projection = Projection(Path.Combine(root, "client", "Hearthstone_Data", "Managed"));
            factory = projection.Factory;
            using var admission = new PeerAdmission(projection.PublicKey,teamRoom);
            string? journal=teamRoom?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FreeHearthstone","TeamHost","matches"):null;
            using var server = new GameServer(new(endpoint.Address, endpoint.Port, journal, ReconnectSeconds), factory, admission);
            using var input = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false, true), false);
            using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false, true)) { AutoFlush = true };
            PeerRoomLifetime.Serve(server, admission, Bind, input, output, TimeSpan.FromSeconds(ReconnectSeconds),
                CancellationToken.None).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return 1; }
        finally { owner?.Dispose(); (factory as IDisposable)?.Dispose(); }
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
        try
        {
            ApplicationConfiguration.Initialize();
            Application.SetDefaultFont(new Font("Microsoft YaHei UI",10f));
            if(!ArenaWire.Attached || !GamePresence.Attach(true) || GamePresence.BoardRoot == null) return 2;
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
                try { peer=DirectInvite.Parse(code);break; }
                catch(Exception e) when(e is InvalidDataException or FormatException or CryptographicException){}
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
            GamePresence.Release();
            BoardLog.Current?.Record(BoardEvent.PlayerExit);
        }
    }
}
