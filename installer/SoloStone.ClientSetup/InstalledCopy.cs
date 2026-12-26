#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace SoloStone.ClientSetup;

// Only the current, verified launcher is executed. An installed component set can be
// retained offline after its complete receipt and the files in the copy both verify.
[DataContract]
internal sealed class InstalledCopyInfo
{
    [DataContract]
    private sealed class Record
    {
        [DataMember(Name = "schema")] public int Schema { get; set; }
        [DataMember(Name = "releaseVersion")] public string Release { get; set; } = "";
        [DataMember(Name = "payload")] public InstalledCopyInfo? Payload { get; set; }
    }

    [DataMember(Name = "schema")] public int Schema { get; private set; }
    [DataMember(Name = "sourceRevision")] public string Revision { get; private set; } = "";
    [DataMember(Name = "pluginSha256")] public string Plugin { get; private set; } = "";
    [DataMember(Name = "engineSha256")] public string Engine { get; private set; } = "";
    [DataMember(Name = "files")] public Dictionary<string,string> Files { get; private set; } = new();
    internal string Release { get; private set; } = "";

    private static T? ReadFile<T>(string path) where T : class
    {
        try
        {
            BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(path)!);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length is <= 0 or > 8 * 1024 * 1024 ||
                (info.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            using var input = File.OpenRead(path);
            return new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings
                { MaxItemsInObjectGraph = 8192, UseSimpleDictionaryFormat = true }).ReadObject(input) as T;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; }
    }

    internal static InstalledCopyInfo? Read(string mods)
    {
        var record = ReadFile<Record>(Path.Combine(mods, "install.json"));
        if (record?.Schema != 2 || record.Payload?.Schema != 1 || string.IsNullOrWhiteSpace(record.Release)) return null;
        record.Payload.Release = record.Release;
        return record.Payload;
    }

    internal static InstalledCopyInfo? Bundled(string exe) =>
        ReadFile<InstalledCopyInfo>(Path.Combine(Path.GetDirectoryName(exe)!, "payload.json"));

    internal bool Intact(string mods)
    {
        if (!WindowsLoader.Reviewed(Release, Revision, Plugin, Engine, Files)) return false;
        // Resolve paths only after the entire inventory matches an approved payload.
        try
        {
            foreach (var item in Files)
            {
                string file = Path.Combine(mods, "client", item.Key.Replace('/', Path.DirectorySeparatorChar));
                BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(file)!);
                var info = new FileInfo(file);
                if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                    info.Length > 512L * 1024 * 1024) return false;
                using var input = File.OpenRead(file);
                if (!WindowsLoader.Same(BundleInstall.Hash(input), item.Value)) return false;
            }
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    internal string Changes(InstalledCopyInfo? next, bool loader)
    {
        if (next?.Schema != 1 || Files == null || next.Files == null || Files.Count == 0 || next.Files.Count == 0) return "";
        var labels = new List<string>();
        if (!WindowsLoader.Same(Plugin, next.Plugin)) labels.Add("游戏插件（SoloStone.Plugin.dll）");
        if (!WindowsLoader.Same(Engine, next.Engine)) labels.Add("规则引擎（SabberStoneCore.dll）");
        if (loader) labels.Add("中文路径兼容加载器（MonoMod.Utils.dll）");
        if (Files.Count != next.Files.Count || Files.Any(f => !next.Files.TryGetValue(f.Key, out var hash) ||
                !WindowsLoader.Same(hash, f.Value) && f.Key != "BepInEx/plugins/SoloStone.Plugin.dll" &&
                f.Key != "BepInEx/plugins/SabberStoneCore.dll" && (!loader || f.Key != WindowsLoader.Component)))
            labels.Add("其他运行组件");
        return labels.Count == 0 ? "组件版本记录" : string.Join("、", labels);
    }
}
#endif
