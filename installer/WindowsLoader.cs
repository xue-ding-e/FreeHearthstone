#nullable enable
using System;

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
    internal static bool Same(string? x, string pin) => string.Equals(x, pin, StringComparison.OrdinalIgnoreCase);
    internal static bool Upgrade(string? from, string? to) => Same(from, Vendor) && Same(to, Patched);
    internal static int State(string? digest) => Same(digest, Patched) ? 1 :
        Same(digest, Vendor) ? 3 : Same(digest, LocalExperiment) ? 4 : 2;
}
