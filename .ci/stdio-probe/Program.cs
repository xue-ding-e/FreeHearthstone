// CI only. Call the real JSON-lines and MCP entry point without starting Windows Forms.
using System.Reflection;
using System.Runtime.Loader;

if (args is not ["mcp" or "jsonl"]) return 64;
var directory = AppContext.BaseDirectory;
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    if (name.Name is not "SabberStoneCore" && name.Name?.StartsWith("SoloStone.", StringComparison.Ordinal) != true)
        return null;
    return context.LoadFromAssemblyPath(Path.Combine(directory, name.Name + ".dll"));
};
var assembly = Assembly.LoadFrom(Path.Combine(directory, "SoloStone.LocalPlay.dll"));
var api = assembly.GetType("FreeHearthstone.Automation.StdioApi", throwOnError: true)!;
var run = api.GetMethod("Run", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException(api.FullName, "Run");
using var input = Console.OpenStandardInput();
using var output = Console.OpenStandardOutput();
return await (Task<int>)run.Invoke(null, [args[0] == "mcp", input, output, CancellationToken.None])!;
