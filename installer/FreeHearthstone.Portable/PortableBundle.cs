using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace SoloStone.ClientSetup;

internal static partial class BundleInstall
{
    private const string EntryPoint = "FreeHearthstone.exe";
    private static readonly string[] Required =
    {
        EntryPoint, "FreeHearthstone.servers.json", "fh.exe",
        "licenses/LICENSE", "licenses/NOTICE", "licenses/LICENSE-ADDITIONAL-PERMISSION.md"
    };

    // Only the reviewed, embedded Windows archive can supply files. There is no external
    // archive, destination, program name, command line or URL accepted from the caller.
    internal static string PreparePortable(Stream bundle, string digest, string home)
    {
        if (!bundle.CanSeek || bundle.Length is <= 0 or > 512L * 1024 * 1024 || !Path.IsPathRooted(home))
            throw new InvalidDataException("无法读取免安装包或本机缓存位置。");
        bundle.Position = 0;
        if (Hash(bundle) != digest) throw new InvalidDataException("免安装包摘要不匹配。");
        bundle.Position = 0;
        using var archive = new ZipArchive(bundle, ZipArchiveMode.Read, leaveOpen: true);
        var files = CheckPortableContents(archive, out long size);
        return CacheValidatedFiles(Path.Combine(home, "Portable"), null, digest, EntryPoint,
            files, size, _ => { }, default, null);
    }

    internal static List<(ZipArchiveEntry Entry, string Relative)> CheckPortableContents(ZipArchive archive, out long size)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<(ZipArchiveEntry Entry, string Relative)>();
        size = 0;
        foreach (var entry in archive.Entries)
        {
            string key = entry.FullName;
            string path = RelativeFile(key);
            int type = (entry.ExternalAttributes >> 16) & 0xf000;
            if (!names.Add(key) || type is not (0 or 0x8000) ||
                (entry.ExternalAttributes & (int)(FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0 ||
                files.Count >= 4096 || entry.Length is < 0 or > 512L * 1024 * 1024 ||
                (size += entry.Length) > 1024L * 1024 * 1024)
                throw new InvalidDataException("免安装包包含重复、异常或过大的文件。");
            if (!Required.Contains(key, StringComparer.Ordinal) && !IsDocument(key))
                throw new InvalidDataException("免安装包包含未识别的文件。");
            files.Add((entry, path));
        }
        if (Required.Any(name => archive.GetEntry(name) == null))
            throw new InvalidDataException("免安装包缺少程序、站点配置或许可。");
        using (var main = archive.GetEntry(EntryPoint)!.Open())
            if (main.ReadByte() != 'M' || main.ReadByte() != 'Z')
                throw new InvalidDataException("免安装包中的主程序无效。");
        return files;
    }

    private static bool IsDocument(string path)
    {
        static bool In(string name, string directory, string extension) =>
            name.StartsWith(directory + "/", StringComparison.Ordinal) &&
            name.EndsWith(extension, StringComparison.Ordinal) &&
            name.IndexOf('/', directory.Length + 1) < 0;
        return path is "00-玩家完整指引.md" or "01-交给对方AI.md" or "02-谜题格式.md" or
            "skills/freehearthstone/SKILL.md" or "skills/freehearthstone/agents/openai.yaml" or
            "licenses/Rune.md" || In(path, "licenses", ".txt") || In(path, "examples", ".json") ||
            In(path, "coverage", ".md") || In(path, "coverage", ".tsv");
    }
}
