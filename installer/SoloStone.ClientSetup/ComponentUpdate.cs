#if QUICK_PLAY
namespace SoloStone.ClientSetup;

internal static class ComponentUpdate
{
    internal static string Prompt(string installed, string bundled, bool loader, bool keepOld, string? changes = null,
        bool online = false, bool workshop = false)
    {
        string Label(string version, string fallback) => string.IsNullOrWhiteSpace(version) || version.Length > 64 ||
            version.IndexOfAny(new[] { '\t', '\n', '\r' }) >= 0 ? fallback : version.Trim();
        string from = Label(installed, "旧版本");
        string to = Label(bundled, "新版本");
        string components = string.IsNullOrWhiteSpace(changes)
            ? (loader ? "游戏组件与中文路径兼容加载器（MonoMod.Utils.dll）" : "副本内的运行组件") : changes!;
        string reason = loader ? "当前副本需要新版加载器才能启动。"
            : workshop ? "这道工坊谜题需要新版游戏插件。"
            : online ? "联机需要与平台版本配套的规则和游戏插件。"
            : "无法核实旧组件的完整性或版本，需要先更新副本。";
        return $"副本 {from} → 启动器 {to}。本次更新{components}。"
            + "组件随启动器提供，从本机安装，无需单独下载。旧组件先备份到副本的 backups 目录，便于回退。原版游戏、存档和个人套牌保持不变。"
            + (keepOld ? "选择「沿用旧版离线玩」可立即进入，暂时用不了新版功能。"
                : reason + "选择「取消启动」保留当前副本，不启动游戏。");
    }
}
#endif
