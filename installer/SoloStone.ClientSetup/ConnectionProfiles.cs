#if QUICK_PLAY
using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;

namespace SoloStone.ClientSetup;

// No credentials, invitation codes or operator paths belong here. Sites are templates supplied
// next to the executable. The saved choice is a per-user snapshot and survives changing ZIPs.
[DataContract]
internal sealed class ConnectionChoice
{
    [DataMember(Name="mode")] public string Mode { get; set; } = "offline";
    [DataMember(Name="address")] public string Address { get; set; } = "";
    [DataMember(Name="boardPublicKey")] public string Pin { get; set; } = "";
    internal string Label => Mode switch
    {
        "gateway" => Address, "host" => "我是主机 · " + Address,
        "join" => "直连 · " + Address, _ => "离线"
    };
    internal ConnectionChoice Validate()
    {
        if (Mode == "offline" && Address=="" && Pin=="") return this;
        if (Mode is "host" or "join" && Pin=="")
        {
            Address = PeerAddress(Address,Mode=="host").ToString();
            return this;
        }
        if (Mode == "gateway")
        {
            Address = Site(Address);
            // A second check on the player side imports the actual P-256 SubjectPublicKeyInfo.
            if (Pin is { Length: 124 } && Regex.IsMatch(Pin,@"\A[A-Za-z0-9+/]{122}==\z") &&
                Convert.FromBase64String(Pin).Length==91) return this;
        }
        throw new InvalidDataException("请核对服务器地址和该站的棋盘公钥。");
    }
    internal static IPEndPoint PeerAddress(string value, bool bind)
    {
        var parts = (value ?? "").Trim().Split(':');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0],out var ip) || ip.ToString()!=parts[0] ||
            ip.GetAddressBytes().Length!=4 || !int.TryParse(parts[1],NumberStyles.None,CultureInfo.InvariantCulture,out int port) ||
            port is <1 or >65535 || ip.GetAddressBytes()[0] is 0 or >=224 ||
            (ip.GetAddressBytes()[0]==169 && ip.GetAddressBytes()[1]==254))
            throw new InvalidDataException("请输入完整的 IPv4 地址，后接半角冒号和端口，例如 :17890。");
        if (bind && port<1024) throw new InvalidDataException("请使用 1024 到 65535 之间的主机端口。");
        return new IPEndPoint(ip,port);
    }
    internal static string Site(string raw)
    {
        string s=(raw ?? "").Trim().ToLowerInvariant();
        foreach (var prefix in new[]{"https://","wss://"})
            if (s.StartsWith(prefix,StringComparison.Ordinal)) { s=s.Substring(prefix.Length); break; }
        if (s.EndsWith("/",StringComparison.Ordinal)) s=s.Substring(0,s.Length-1);
        if (s.EndsWith("/hs/play",StringComparison.Ordinal)) s=s.Substring(0,s.Length-8);
        var a=s.Split(':');
        var domain=a[0];
        int port=443;
        if (a.Length>2 || domain.Length is <4 or >253 || !domain.Contains(".") ||
            !Regex.IsMatch(domain,@"\A[a-z0-9.-]+\z") || Uri.CheckHostName(domain)!=UriHostNameType.Dns ||
            domain.Split('.').Any(p=>p.Length is 0 or >63 || p[0]=='-' || p[p.Length-1]=='-') ||
            a.Length==2 && (!int.TryParse(a[1],NumberStyles.None,CultureInfo.InvariantCulture,out port) || port is <1 or >65535))
            throw new InvalidDataException("请输入对战域名或 HTTPS 地址。直连 IP 请选「加入主机」。");
        return port==443 ? domain : domain+":"+port.ToString(CultureInfo.InvariantCulture);
    }
}

[DataContract]
internal sealed class ConnectionProfiles
{
    [DataMember(Name="selected")] public ConnectionChoice Selected { get; set; } = new();
    [DataMember(Name="automaticUpdates")] public bool AutomaticUpdates { get; set; } = true;
    [DataMember(Name="automation")] public bool Automation { get; set; }
    internal ConnectionChoice[] Presets { get; private set; } = Array.Empty<ConnectionChoice>();
    internal string Notice { get; private set; } = "";
    internal static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FreeHearthstone");
    private string file = "";
    internal static ConnectionProfiles Load(string root, string home)
    {
        var settings=new ConnectionProfiles();
        var file=Path.Combine(home,"preferences.v1.json");
        var presets=Array.Empty<ConnectionChoice>();
        string warning="";
        try
        {
            var path=Path.Combine(root,"FreeHearthstone.servers.json");
            if (File.Exists(path))
            {
                presets=Read<ConnectionChoice[]>(path);
                if (presets.Length>16 || presets.Any(e=>e?.Validate().Mode!="gateway") ||
                    presets.Select(p=>p.Address).Distinct().Count()!=presets.Length)
                    throw new InvalidDataException();
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            presets=Array.Empty<ConnectionChoice>();
            warning="预设站点配置无效，已忽略。请从原发行包恢复配置。";
        }
        try
        {
            if (File.Exists(file))
            {
                settings=Read<ConnectionProfiles>(file);
                settings.Selected.Validate();
            }
            else if (presets.Length>0) settings.Selected=presets[0];
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            settings=new ConnectionProfiles { AutomaticUpdates=false };
            warning="上次选择无法读取，已改为离线。请重新选择。";
        }
        settings.file=file;
        settings.Presets=presets;
        settings.Notice=warning;
        return settings;
    }
    // Staged imports validate the exact file before any current local data is replaced.
    internal static ConnectionProfiles ValidateFile(string path)
    {
        var settings=Read<ConnectionProfiles>(path);
        if(settings.Selected==null)throw new InvalidDataException();
        settings.Selected.Validate();
        return settings;
    }
    private static T Read<T>(string path) where T:class
    {
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(path)!);
        using var input=File.OpenRead(path);
        if (input.Length is 0 or >32768 || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new InvalidDataException();
        return new DataContractJsonSerializer(typeof(T),new DataContractJsonSerializerSettings
            {MaxItemsInObjectGraph=128}).ReadObject(input) as T ?? throw new InvalidDataException();
    }
    internal ConnectionChoice Choice(string mode,string address,string pin)
    {
        if (mode=="offline") return new ConnectionChoice();
        if (mode=="gateway")
        {
            address=ConnectionChoice.Site(address);
            var known=Presets.FirstOrDefault(p=>p.Address==address);
            if (pin.Length==0)
                pin=Selected.Mode=="gateway" && Selected.Address==address ? Selected.Pin : known?.Pin ?? "";
        }
        return new ConnectionChoice { Mode=mode,Address=address,Pin=pin }.Validate();
    }
    internal void Save(ConnectionChoice selected, bool automatic, bool automation)
    {
        var next=new ConnectionProfiles {Selected=selected.Validate(),AutomaticUpdates=automatic,Automation=automation};
        var dir=Path.GetDirectoryName(file)!;
        BundleInstall.RequireOrdinaryPath(dir);
        Directory.CreateDirectory(dir);
        BundleInstall.RequireOrdinaryPath(dir);
        if (File.Exists(file) && (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0) throw new IOException();
        var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        using (var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            new DataContractJsonSerializer(typeof(ConnectionProfiles)).WriteObject(output,next);
            output.Flush(true);
        }
        try
        {
            if (File.Exists(file)) File.Replace(tmp,file,null);
            else File.Move(tmp,file);
            Selected=next.Selected; AutomaticUpdates=automatic; Automation=automation; Notice="";
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}
#endif
