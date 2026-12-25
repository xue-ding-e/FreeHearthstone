#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

// Fixed input set. No raw log lines, supplied paths, log-in data, dumps, game files or save files
// can become attachments. Third-party loader samples require a separate, explicit user selection.
internal sealed class SupportPack
{
    [DataContract]
    private sealed class Manifest
    {
        [DataMember(Name = "files")] internal Dictionary<string, string>? Files { get; set; }
        [DataMember(Name = "payload")] internal Manifest? Runtime { get; set; }
        [DataMember(Name = "clientVersion")] internal string? Version { get; set; }
        [DataMember(Name = "releaseVersion")] internal string? Release { get; set; }
    }
    private static readonly string[] Core =
    {
        "Hearthstone.exe", "UnityPlayer.dll", "Hearthstone_Data/Managed/Assembly-CSharp.dll",
        "Hearthstone_Data/Managed/blizzard.bgsclient.dll"
    };
    private static readonly HashSet<string> SampleFiles = new(StringComparer.Ordinal)
    {
        "BepInEx/core/MonoMod.Utils.dll", "BepInEx/core/MonoMod.RuntimeDetour.dll",
        "BepInEx/core/0Harmony.dll", "BepInEx/core/BepInEx.dll", "BepInEx/core/Mono.Cecil.dll",
        "BepInEx/plugins/SoloStone.Plugin.dll", "BepInEx/plugins/SabberStoneCore.dll"
    };
    private readonly StringBuilder inventory = new();
    private readonly StringBuilder events = new();
    private readonly List<string> needs = new();
    private readonly List<Sample> samples = new();
    private readonly string session;
    private readonly string id;
    private readonly bool sampledLegacy;
    internal IReadOnlyList<Sample> Samples => samples;
    internal int Problems { get; private set; }
    internal int CurrentProblems { get; private set; }
    internal int LegacyProblems { get; private set; }
    internal string? FirstProblem { get; private set; }

    internal sealed class Sample
    {
        internal readonly string Area, Name, File, Sha;
        internal Sample(string area, string name, string path, string sha)
        { Area = area; Name = name; File = path; Sha = sha; }
        public override string ToString() => Area + " / " + Name;
    }

    private static Manifest ReadManifest(Stream stream)
    {
        var settings = new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true, MaxItemsInObjectGraph = 32768 };
        return (Manifest)new DataContractJsonSerializer(typeof(Manifest), settings).ReadObject(stream)!;
    }

    private static string CleanVersion(string? text) =>
        text != null && Regex.IsMatch(text, @"^[0-9]{1,8}(\.[0-9]{1,10}){1,4}(-preview\.[0-9]{1,6})?$") ? text : "-";

    private static string Sha(string? digest) => digest != null && Regex.IsMatch(digest, @"\A[0-9a-fA-F]{64}\z")
        ? digest.ToLowerInvariant() : "-";

    private static FileStream Open(string root, string name, long limit)
    {
        string file = Path.Combine(root, BundleInstall.RelativeFile(name));
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(file)!);
        var info = new FileInfo(file);
        if (!info.Exists) throw new FileNotFoundException();
        if ((info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0 ||
            info.Length > limit) throw new InvalidDataException();
        return new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    // The only allowed file names come from our embedded, verified runtime and the fixed client list.
    // install.json is diagnostic data only. Its keys must never become arbitrary file paths.
    internal SupportPack(BoardLog log, Stream runtime, Stream gameReference, string? source, string active, string legacy)
    {
        session = log.Summary() + log.Recent();
        id = log.Session;
        inventory.AppendLine("area\tfile\tstatus\tsize\tmodified_utc\tnumeric_version\timage\texpected_at_install\tbundled_reference\tactual_sha256\thresult");
        var reference = ReadManifest(gameReference).Files ?? throw new InvalidDataException();
        using var archive = new ZipArchive(runtime, ZipArchiveMode.Read, leaveOpen: true);
        using var index = (archive.GetEntry("app/payload.json") ?? throw new InvalidDataException()).Open();
        var files = ReadManifest(index).Files ?? throw new InvalidDataException();
        var payload = files.Where(row => row.Key.StartsWith("BepInEx/", StringComparison.Ordinal) ||
            row.Key is "doorstop_config.ini" or "client.config" or "winhttp.dll")
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        if (payload.Count != files.Count || payload.Count == 0 || payload.Count > 512) throw new InvalidDataException();

        if (!string.IsNullOrEmpty(source))
        {
            try
            {
                string original = BoardPrep.ResolveSource(source!);
                events.AppendLine("ORIGINAL path_ascii=" + BoardPaths.IsAscii(original));
                foreach (string name in Core) InspectFile("ORIGINAL", original, name, null, reference[name]);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { events.AppendLine("ORIGINAL not_available"); }
        }
        InspectCopy("CURRENT", active, reference, payload);
        sampledLegacy = !string.Equals(active, legacy, StringComparison.OrdinalIgnoreCase) && Directory.Exists(legacy);
        if (sampledLegacy) InspectCopy("LEGACY", legacy, reference, payload);
    }

    private void InspectCopy(string area, string root, Dictionary<string,string> reference, Dictionary<string,string> payload)
    {
        string client = Path.Combine(root, "client");
        if (!Directory.Exists(client)) { events.AppendLine(area + " no_client"); return; }
        Manifest? installed = null;
        try
        {
            using var stream = Open(root, "install.json", 8 * 1024 * 1024);
            installed = ReadManifest(stream);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        { events.AppendLine(area + " install_record_unavailable hr=" + HResult(e)); }
        events.AppendLine(area + " path_ascii=" + BoardPaths.IsAscii(root) + " game=" +
            CleanVersion(installed?.Version) + " components=" + CleanVersion(installed?.Release));
        foreach (string name in Core) InspectFile(area, client, name, installed?.Files, reference[name]);
        foreach (var row in payload.OrderBy(x => x.Key, StringComparer.Ordinal))
            InspectFile(area, client, row.Key, installed?.Runtime?.Files, row.Value);
        var reports = Path.Combine(root, "reports");
        var snapshot = new StartupEvidence(reports);
        events.AppendLine(area + " stage=" + snapshot.StageText + " held=" + snapshot.Held +
            " refused=" + snapshot.Refused + " released=" + snapshot.Released + " loaded=" + snapshot.Loaded);
        CaptureFailure(area, reports, "Unity.log");
        CaptureFailure(area, client, "BepInEx/LogOutput.log");
    }

    private static string HResult(Exception ex) => "0x" + ex.GetBaseException().HResult.ToString("X8", CultureInfo.InvariantCulture);
    private static string Image(Stream f)
    {
        if (f.Length < 64 || f.ReadByte() != 77 || f.ReadByte() != 90) return "-";
        using var r = new BinaryReader(f, Encoding.UTF8, true);
        f.Position = 60;
        int start = r.ReadInt32();
        if (start < 64 || start > f.Length - 24) return "bad-pe";
        f.Position = start;
        if (r.ReadUInt32() != 0x4550) return "bad-pe";
        return r.ReadUInt16() switch { 0x8664 => "PE-AMD64", 0x14c => "PE-I386", 0xaa64 => "PE-ARM64", _ => "PE-other" };
    }

    private void InspectFile(string area, string folder, string name, Dictionary<string,string>? recorded, string wanted)
    {
        string expected = recorded != null && recorded.TryGetValue(name, out string? item) ? Sha(item) : "-";
        string fresh = Sha(wanted), digest = "-", version = "-", image = "-", time = "-", size = "-", hr = "-";
        string status;
        try
        {
            using var f = Open(folder, name, 768L * 1024 * 1024);
            digest = BundleInstall.Hash(f);
            size = f.Length.ToString(CultureInfo.InvariantCulture);
            time = File.GetLastWriteTimeUtc(f.Name).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            f.Position = 0;
            image = Image(f);
            if (image.StartsWith("PE-", StringComparison.Ordinal))
            {
                try
                {
                    var v = FileVersionInfo.GetVersionInfo(f.Name);
                    version = $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}.{v.FilePrivatePart}";
                }
                catch (Exception e) when (e is not OutOfMemoryException) { version = "unknown"; }
            }
            if (name == WindowsLoader.Component && area == "LEGACY" &&
                WindowsLoader.Same(digest, WindowsLoader.LocalExperiment))
                status = expected == digest ? "LEGACY_LOCAL_FIX" : "LEGACY_LOCAL_FIX_UNRECORDED";
            else if (expected != "-" && digest != expected) status = "MISMATCH";
            else if (digest == fresh) status = "OK";
            else if (name == WindowsLoader.Component && expected == digest && WindowsLoader.Upgrade(digest, fresh))
                status = area == "CURRENT" ? "UPDATE_AVAILABLE" : "OTHER_RELEASE";
            else if (Core.Contains(name)) status = "OTHER_BUILD";
            else if (expected == digest && name.StartsWith("BepInEx/plugins/", StringComparison.Ordinal))
                status = "OTHER_RELEASE";
            else status = "MISMATCH";
            if (status == "MISMATCH" && area != "ORIGINAL" && SampleFiles.Contains(name) && f.Length <= 40L * 1024 * 1024 &&
                image.StartsWith("PE-", StringComparison.Ordinal) && digest != fresh)
                samples.Add(new Sample(area, name, f.Name, digest));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            status = ex switch { FileNotFoundException or DirectoryNotFoundException => "MISSING",
                UnauthorizedAccessException => "DENIED", InvalidDataException => "UNSAFE_OR_LARGE", _ => "UNREADABLE" };
            hr = HResult(ex);
        }
        inventory.AppendLine(string.Join("\t", area, name, status, size, time, version, image, expected, fresh, digest, hr));
        if (status is "OK" or "OTHER_RELEASE" or "LEGACY_LOCAL_FIX" or "LEGACY_LOCAL_FIX_UNRECORDED" or "UPDATE_AVAILABLE") return;
        Problems++;
        if (area == "CURRENT") CurrentProblems++;
        if (area == "LEGACY") LegacyProblems++;
        if (FirstProblem == null || area == "CURRENT" && CurrentProblems == 1) FirstProblem = area + " / " + name;
        string next = samples.Any(s => s.Area == area && s.Name == name)
            ? "可选样本。只在本人同意时勾选该文件，供开发者离线静态分析。"
            : status == "MISSING" ? "文件缺失。只发报告，不用寻找或下载同名 DLL。"
            : "仅发送本包内的校验结果。无需提供游戏文件或其他目录。";
        needs.Add(area + " / " + name + "   " + status + "   " + next);
    }

    // Reduce only relevant failures to exception types and framework call names. Omit strings,
    // file locations, parameters, raw identities, unknown names and the rest of the game log.
    private void CaptureFailure(string area, string folder, string name)
    {
        try
        {
            using var input = OpenLog(folder, name);
            if (input.Length == 0) return;
            var data = new byte[(int)Math.Min(512 * 1024, input.Length)];
            input.Seek(-data.Length, SeekOrigin.End);
            int n = 0, read;
            while (n < data.Length && (read = input.Read(data, n, data.Length - n)) > 0) n += read;
            string text = Encoding.UTF8.GetString(data, 0, n);
            var stamp = File.GetLastWriteTimeUtc(input.Name).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            events.AppendLine(area + " " + name + " file_utc=" + stamp);
            foreach (var result in Regex.Matches(text, @"LINK_RESULT (final-frame|banner|confirmed|continue|home|hub-ready|return retry)\b")
                .Cast<Match>().Reverse().Take(24).Reverse())
                events.AppendLine("post_match=" + result.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"CLIENT_CHECK bindings rows=([0-9]{1,6}) missing=([0-9]{1,6})"))
                events.AppendLine("bindings_checked=" + m.Groups[1].Value + " missing=" + m.Groups[2].Value);
            int pos = text.LastIndexOf("Offline probe initialization failed", StringComparison.OrdinalIgnoreCase);
            if (pos < 0) return;
            var relevant = text.Substring(pos, Math.Min(12288, text.Length - pos));
            if (relevant.Contains("Illegal byte sequence") || relevant.Contains("String conversion error"))
                events.AppendLine("signature=MonoPathEncoding");
            foreach (string exception in new[] { "HarmonyException", "ExecutionEngineException", "FileNotFoundException",
                "FileLoadException", "MissingMethodException", "TypeLoadException", "MissingFieldException",
                "BadImageFormatException", "UnauthorizedAccessException", "IOException", "DllNotFoundException" })
                if (relevant.Contains(exception)) events.AppendLine("exception=" + exception);
            string[] prefixes = { "MonoMod.", "HarmonyLib.", "System.Reflection.", "System.Runtime.", "BepInEx.",
                "OfflineProbe.", "ClientChecks.", "ClientBindings.", "InstallerRuntime.", "RuntimeAssembly." };
            var calls = Regex.Matches(relevant, @"(?:^|\s)at\s+([A-Za-z_][A-Za-z0-9_.$+]{1,158})\s*\(",
                RegexOptions.Multiline, TimeSpan.FromMilliseconds(300)).Cast<Match>()
                .Select(m => m.Groups[1].Value).Where(v => prefixes.Any(p => v.StartsWith(p, StringComparison.Ordinal))
                    && !Regex.IsMatch(v, "[0-9a-fA-F]{12,}")).Distinct().Take(30);
            foreach (string symbol in calls) events.AppendLine("at " + symbol + "()");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { events.AppendLine(area + " " + name + " no_readable_log hr=" + HResult(ex)); }
    }

    private static FileStream OpenLog(string root, string name)
    {
        string path = Path.Combine(root, BundleInstall.RelativeFile(name));
        BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(path)!);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileData data);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileData
    {
        internal uint Flags;
        internal System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Modified;
        internal uint Volume, SizeHigh, SizeLow, Links, High, Low;
    }

    internal void Export(string destination, IReadOnlyList<Sample> selected)
    {
        if (selected.Count > samples.Count || selected.Distinct().Count() != selected.Count || selected.Any(s => !samples.Contains(s)))
            throw new InvalidDataException("请选择本次诊断中列出的文件。");
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Write(string name, string body)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(true));
                writer.Write(body);
            }
            string summary = "FreeHearthstone  /  " + id + Environment.NewLine +
                "只发送本次排障包。LEGACY 表示旧版副本，CURRENT 表示 FreeHearthstone 兼容的独立副本，ORIGINAL 表示所选原版。" + Environment.NewLine +
                "OTHER_RELEASE 表示其他组件版本。OTHER_BUILD 表示参考游戏版本差异。MISMATCH 表示校验不一致。" +
                Environment.NewLine + "UPDATE_AVAILABLE 表示已知旧版对应的升级。LEGACY_LOCAL_FIX 表示旧副本已有已知修复，后缀 UNRECORDED 表示它与旧记录不符。无需回传，不能用于当前副本。" +
                Environment.NewLine + "诊断仅作定位，不能证明游戏内画面、网络或两台设备都正常。" + Environment.NewLine +
                "如有样本，只供隔离环境下只读静态分析，不要运行、加载或放进游戏目录。" + Environment.NewLine +
                "主动勾选的样本数 " + selected.Count + Environment.NewLine;
            Write("00-回传说明.txt", summary + string.Join(Environment.NewLine, needs));
            Write("01-本次诊断.txt", session);
            Write("02-文件完整性.tsv", inventory.ToString());
            Write("03-启动证据.txt", events.ToString());
            long total = 0;
            foreach (var sample in selected)
            {
                BundleInstall.RequireOrdinaryPath(Path.GetDirectoryName(sample.File)!);
                if ((File.GetAttributes(sample.File) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException();
                using var file = new FileStream(sample.File, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!SampleFiles.Contains(sample.Name) || !GetFileInformationByHandle(file.SafeFileHandle, out var info) ||
                    info.Links != 1 || (info.Flags & (uint)FileAttributes.ReparsePoint) != 0 ||
                    (total += file.Length) > 64 * 1024 * 1024 || BundleInstall.Hash(file) != sample.Sha)
                    throw new InvalidDataException("样本已改变、链接异常或体积过大。");
                file.Position = 0;
                using var entry = archive.CreateEntry("samples/" + sample.Area + "/" + sample.Name).Open();
                file.CopyTo(entry);
            }
        }
        buffer.Position = 0;
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        buffer.CopyTo(output);
    }
}
#endif
