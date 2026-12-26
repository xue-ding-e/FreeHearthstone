#if QUICK_PLAY
using System;
using System.Collections.Generic;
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
    // User-managed sites layered over the packaged list: overrides/additions by address and the
    // addresses the player removed. Both persist, so a deleted packaged site never returns by itself.
    [DataMember(Name="presets")] public ConnectionChoice[] Customs { get; set; } = Array.Empty<ConnectionChoice>();
    [DataMember(Name="removedPresets")] public string[] Removed { get; set; } = Array.Empty<string>();
    [DataMember(Name="installMode")] public string InstallMode { get; set; } = UpdateInstall.Portable;
    internal ConnectionChoice[] Presets { get; private set; } = Array.Empty<ConnectionChoice>();
    // Addresses of the effective presets that come from the packaged list (for the UI badge).
    internal string[] Builtin { get; private set; } = Array.Empty<string>();
    internal string Notice { get; private set; } = "";
    internal const int MaximumBuiltin = 16;
    internal const int MaximumCustom = 16;
    internal const int MaximumRemoved = 48;
    internal static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FreeHearthstone");
    private string file = "";
    private ConnectionChoice[] defaults = Array.Empty<ConnectionChoice>();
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
                if (presets.Length>MaximumBuiltin || presets.Any(e=>e?.Validate().Mode!="gateway") ||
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
                settings.Selected ??= new ConnectionChoice();
                settings.Customs ??= Array.Empty<ConnectionChoice>();
                settings.Removed ??= Array.Empty<string>();
                settings.InstallMode = UpdateInstall.NormalizeMode(settings.InstallMode);
                settings.Selected.Validate();
            }
            // A packaged address offers a server. Only an explicit player choice opts in.
            // A fresh profile can enter offline play without first supplying a ticket.
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            settings=new ConnectionProfiles { AutomaticUpdates=false };
            warning="上次选择无法读取，已改为离线。请重新选择。";
        }
        settings.file=file;
        settings.defaults=presets;
        settings.Notice=warning;
        string? presetWarning=settings.NormalizePresets();
        if (presetWarning != null) settings.Notice=settings.Notice.Length==0?presetWarning:settings.Notice+" "+presetWarning;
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
            {MaxItemsInObjectGraph=512}).ReadObject(input) as T ?? throw new InvalidDataException();
    }
    // Cleans the layered preset lists, recomputes the effective list and reports dropped entries.
    private string? NormalizePresets()
    {
        string? warning = null;
        var customs = new List<ConnectionChoice>();
        foreach (var entry in Customs ?? Array.Empty<ConnectionChoice>())
        {
            if (entry == null) { warning = "部分自定义预设无效，已忽略。"; continue; }
            try
            {
                var valid = new ConnectionChoice { Mode = entry.Mode, Address = entry.Address, Pin = entry.Pin }.Validate();
                if (valid.Mode != "gateway" || customs.Any(c => c.Address == valid.Address)) throw new InvalidDataException();
                if (customs.Count >= MaximumCustom) throw new InvalidDataException();
                customs.Add(valid);
            }
            catch (Exception e) when (e is InvalidDataException or FormatException or ArgumentException) { warning = "部分自定义预设无效，已忽略。"; }
        }
        var removed = new List<string>();
        foreach (var address in Removed ?? Array.Empty<string>())
        {
            try
            {
                var site = ConnectionChoice.Site(address);
                if (!removed.Contains(site) && removed.Count < MaximumRemoved) removed.Add(site);
            }
            catch (Exception e) when (e is InvalidDataException or FormatException or ArgumentException) { warning = "部分预设删除记录无效，已忽略。"; }
        }
        Customs = customs.ToArray();
        Removed = removed.ToArray();
        Recompute();
        return warning;
    }
    private void Recompute()
    {
        var custom = Customs ?? Array.Empty<ConnectionChoice>();
        var removed = Removed ?? Array.Empty<string>();
        var list = new List<ConnectionChoice>();
        var builtin = new List<string>();
        foreach (var site in defaults ?? Array.Empty<ConnectionChoice>())
        {
            if (removed.Contains(site.Address)) continue;
            var over = custom.FirstOrDefault(c => c.Address == site.Address);
            list.Add(over ?? site);
            builtin.Add(site.Address);
        }
        foreach (var entry in custom)
            if (!list.Any(p => p.Address == entry.Address)) list.Add(entry);
        Presets = list.ToArray();
        Builtin = builtin.ToArray();
    }
    internal bool IsBuiltin(string address) => Builtin.Contains(address);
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
    private void Write(ConnectionProfiles next)
    {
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
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
    private ConnectionProfiles Snapshot(ConnectionChoice selected, bool automatic, bool automation) => new()
    {
        Selected=selected.Validate(), AutomaticUpdates=automatic, Automation=automation,
        Customs=(Customs ?? Array.Empty<ConnectionChoice>()).ToArray(), Removed=(Removed ?? Array.Empty<string>()).ToArray(),
        InstallMode=UpdateInstall.NormalizeMode(InstallMode)
    };
    internal void Save(ConnectionChoice selected, bool automatic, bool automation)
    {
        var next=Snapshot(selected,automatic,automation);
        Write(next);
        Selected=next.Selected; AutomaticUpdates=automatic; Automation=automation; Notice="";
    }
    // Adds a site or replaces the public key of an existing one. A packaged site keeps its default
    // pin unless the player supplies a different one; restoring a removed packaged site just clears
    // the removal record. Nothing about the selected connection is changed behind the player's back.
    internal ConnectionChoice AddPreset(string address, string pin)
    {
        var site=ConnectionChoice.Site(address);
        pin=(pin ?? "").Trim();
        var current=Presets.FirstOrDefault(p=>p.Address==site);
        if (pin.Length==0)
        {
            if (current==null) throw new InvalidDataException("新增预设站点需要填写棋盘公钥。");
            pin=current.Pin;
        }
        var preset=new ConnectionChoice { Mode="gateway", Address=site, Pin=pin }.Validate();
        var defaultsList=defaults ?? Array.Empty<ConnectionChoice>();
        var builtinDefault=defaultsList.FirstOrDefault(d=>d.Address==site);
        var customs=(Customs ?? Array.Empty<ConnectionChoice>()).Where(c=>c.Address!=site).ToList();
        bool overridePin=builtinDefault!=null && !string.Equals(builtinDefault.Pin,preset.Pin,StringComparison.Ordinal);
        bool wasRemoved=(Removed ?? Array.Empty<string>()).Contains(site);
        if (overridePin || builtinDefault==null)
        {
            customs.Add(preset);
            if (customs.Count>MaximumCustom) throw new InvalidDataException("自定义预设站点最多 "+MaximumCustom+" 个。");
        }
        if (builtinDefault!=null && !overridePin && !wasRemoved && current!=null) return current;
        var removed=(Removed ?? Array.Empty<string>()).Where(a=>a!=site).ToArray();
        var next=Snapshot(Selected,AutomaticUpdates,Automation);
        next.Customs=customs.ToArray(); next.Removed=removed;
        Write(next);
        Customs=next.Customs; Removed=next.Removed;
        Notice="";
        Recompute();
        return preset;
    }
    // Deletes any preset, packaged or added. A packaged site is remembered as removed so it is not
    // silently offered again on the next start; the current connection snapshot stays untouched.
    internal bool RemovePreset(string address)
    {
        var site=ConnectionChoice.Site(address);
        if (!Presets.Any(p=>p.Address==site)) throw new InvalidDataException("预设站点不存在，可能已被删除。");
        var customs=(Customs ?? Array.Empty<ConnectionChoice>()).Where(c=>c.Address!=site).ToArray();
        var removed=(Removed ?? Array.Empty<string>()).Where(a=>a!=site).ToList();
        if ((defaults ?? Array.Empty<ConnectionChoice>()).Any(d=>d.Address==site) && !removed.Contains(site))
        {
            if (removed.Count>=MaximumRemoved) throw new InvalidDataException("删除的预设站点过多，请先恢复内置预设。");
            removed.Add(site);
        }
        var next=Snapshot(Selected,AutomaticUpdates,Automation);
        next.Customs=customs; next.Removed=removed.ToArray();
        Write(next);
        Customs=next.Customs; Removed=next.Removed;
        Notice="";
        Recompute();
        return true;
    }
    // Restores the packaged defaults exactly (removed sites return, packaged pins reset); sites the
    // player added themselves are kept.
    internal void RestoreBuiltinPresets()
    {
        var defaultsList=defaults ?? Array.Empty<ConnectionChoice>();
        var customs=(Customs ?? Array.Empty<ConnectionChoice>()).Where(c=>!defaultsList.Any(d=>d.Address==c.Address)).ToArray();
        var next=Snapshot(Selected,AutomaticUpdates,Automation);
        next.Customs=customs; next.Removed=Array.Empty<string>();
        Write(next);
        Customs=next.Customs; Removed=next.Removed;
        Notice="";
        Recompute();
    }
    internal void SetInstallMode(string mode)
    {
        var normalized=UpdateInstall.NormalizeMode(mode);
        if (normalized==InstallMode) return;
        var next=Snapshot(Selected,AutomaticUpdates,Automation);
        next.InstallMode=normalized;
        Write(next);
        InstallMode=normalized;
    }
}
#endif
