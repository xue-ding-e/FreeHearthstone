#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone;

// Windows program payload pins. The vendor archive remains verified against loader-inputs.json.
// The community sample is recognized for diagnostics only. It is not an executable trust pin.
internal static class WindowsLoader
{
    internal const string Component = "BepInEx/core/MonoMod.Utils.dll";
    internal const string Vendor = "9d1495f147ac93c4f81f84538c1a326e8f8a6aefc78d6289d798f3ce1162c5e9";
    internal const string Patched = "751d0ac33ef4cbd510be4520a82754e7b64135bd64cf1d11c539b7d6555895ac";
    internal const string LocalExperiment = "45e3eb584db7967381e999b27d6e24a28b432d096c49c777914ddd651b8c0e0d";
    internal const string Previous = "0.9.0-preview.8";
    // Only an explicit, offline continuation may select a prior payload. These are complete
    // manifest digests from reviewed releases, including every loader and configuration file.
    // The launcher additionally checks the bytes on disk before starting the copy.
    internal const string ContinueVariable = "FH_CONTINUE_OFFLINE_PAYLOAD";
    internal static bool Reviewed(string? version, string? revision, string? plugin, string? engine,
        IDictionary<string, string>? files)
    {
        string? expected = version switch
        {
            "0.9.0-preview.14" => "4b48a8156562fdd6e1b007858756729eb0726ca5aa95db18b96c8baf4a0727e7",
            "0.9.0-preview.15" => "6cf82bf83ab54afa90ac4835f840834648d2a2f62d0252e40f098e74a48b70ea",
            "0.9.0-preview.16" => "3444a8f97393cec45966f62752a8cf94bff8768179623c987ab35b9183535d0e",
            "0.9.0-preview.17" => "975bc0dc692d324b2b910316fdca668fbef2222c18400298922fd7a958248ad1",
            "0.9.0-preview.18" => "29c8d28311a9bb5bf214559f576f8087a22c864cd05e3bea5271272760455fdf",
            _ => null
        };
        if (expected == null || files == null || revision == null || plugin == null || engine == null) return false;
        return Same(Fingerprint(version!, revision, plugin, engine, files), expected);
    }

    internal static string Fingerprint(string version, string revision, string plugin, string engine, IDictionary<string,string> files)
    {
        if (revision.Length != 40 || !revision.All(Uri.IsHexDigit) ||
            !Digest(plugin) || !Digest(engine) || files.Any(p => string.IsNullOrEmpty(p.Key) ||
                p.Key.Any(char.IsControl) || p.Key.Contains("=") || !Digest(p.Value))) return "";
        string text = string.Join("\n", new[] { version, revision, plugin.ToLowerInvariant(), engine.ToLowerInvariant() }
            .Concat(files.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.ToLowerInvariant()))) + "\n";
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
    }
    private static bool Digest(string? value) => value is { Length: 64 } && value.All(Uri.IsHexDigit);
    internal static bool Same(string? x, string pin) => string.Equals(x, pin, StringComparison.OrdinalIgnoreCase);
    internal static bool Upgrade(string? from, string? to) => Same(from, Vendor) && Same(to, Patched);
    internal static int State(string? digest) => Same(digest, Patched) ? 1 :
        Same(digest, Vendor) ? 3 : Same(digest, LocalExperiment) ? 4 : 2;
}
