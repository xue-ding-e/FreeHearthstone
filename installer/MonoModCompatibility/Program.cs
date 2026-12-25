using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SoloStone;
using Mono.Cecil;
using Mono.Cecil.Cil;

// Build-only compatibility adjustment to the MIT MonoMod.Utils 22.1.29.1 net35 dependency.
// It cannot consume a game assembly, an installation tree or an arbitrary library version.
internal static class Program
{
    private const string Source = WindowsLoader.Vendor;
    private const string AssemblyType = "System.Reflection.Assembly";
    private const string NameType = "System.Reflection.AssemblyName";
    private static string Hash(byte[] data)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }
    private static void Require(bool condition, string problem)
    {
        if (!condition) throw new InvalidDataException(problem);
    }
    private static MethodDefinition Importer(AssemblyDefinition lib)
    {
        Require(lib.Name.Name == "MonoMod.Utils" && lib.Name.Version.ToString() == "22.1.29.1" &&
            !lib.Name.HasPublicKey && lib.Modules.Count == 1, "Unexpected assembly");
        var type = lib.MainModule.GetType("MonoMod.Utils.MMReflectionImporter");
        return type.Methods.Single(m => m.Name == "ImportReference" && m.Parameters.Count == 1 &&
            m.Parameters[0].ParameterType.FullName == AssemblyType && m.ReturnType.FullName == "Mono.Cecil.AssemblyNameReference");
    }
    private static bool IsCall(Instruction i, Code op, string owner, string member) =>
        i.OpCode.Code == op && i.Operand is MethodReference m && m.DeclaringType.FullName == owner && m.Name == member;
    private static string[] Contracts(AssemblyDefinition lib) =>
        lib.MainModule.AssemblyReferences.Select(r => r.FullName).ToArray();

    private static byte[] Build(byte[] input)
    {
        Require(input.Length == 187904 && Hash(input) == Source, "Input must be the approved stock loader.");
        using var stream = new MemoryStream(input, false);
        using var library = AssemblyDefinition.ReadAssembly(stream);
        string[] before = Contracts(library);
        var module = library.MainModule;
        var method = Importer(library);
        var names = method.Body.Instructions.Single(i => IsCall(i, Code.Callvirt, AssemblyType, "GetName"));
        var signature = (MethodReference)names.Operand;
        Require(names.Previous.OpCode.Code == Code.Ldarg_1 && signature.Parameters.Count == 0 &&
            signature.ReturnType.FullName == NameType && signature.DeclaringType.Scope.Name == "mscorlib" &&
            IsCall(names.Next, Code.Callvirt, "Mono.Cecil.DefaultReflectionImporter", "ImportReference") &&
            method.Body.Instructions.Count == 26 && !method.Body.HasExceptionHandlers,
            "Unexpected reflection importer contract.");
        // Do not import the build host's System.Private.CoreLib or its mscorlib. Both references
        // must use exactly the core library that the target already references.
        var fullName = new MethodReference("get_FullName", module.TypeSystem.String, signature.DeclaringType)
            { HasThis = true };
        var fromDisplayName = new MethodReference(".ctor", module.TypeSystem.Void, signature.ReturnType)
            { HasThis = true };
        fromDisplayName.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
        var il = method.Body.GetILProcessor();
        names.Operand = fullName;
        il.InsertAfter(names, il.Create(OpCodes.Newobj, fromDisplayName));
        using var bytes = new MemoryStream();
        library.Write(bytes);
        var result = bytes.ToArray();
        Require(result.Length == 187392 && Hash(result) == WindowsLoader.Patched, "Unexpected output; not publishing.");
        using var encoded = new MemoryStream(result, false);
        using var saved = AssemblyDefinition.ReadAssembly(encoded);
        Require(before.SequenceEqual(Contracts(saved)), "Assembly dependency set changed.");
        var updated = Importer(saved).Body.Instructions;
        var full = updated.Single(i => IsCall(i, Code.Callvirt, AssemblyType, "get_FullName"));
        Require(updated.Count == 27 && !updated.Any(i => IsCall(i, Code.Callvirt, AssemblyType, "GetName")) &&
            IsCall(full.Next, Code.Newobj, NameType, ".ctor") &&
            IsCall(full.Next.Next, Code.Callvirt, "Mono.Cecil.DefaultReflectionImporter", "ImportReference") &&
            updated.Any(i => i.Operand is MethodReference m && m.Name == "ApplyRuntimeHash"), "Invalid compiled importer.");
        return result;
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2 || Path.GetFileName(args[0]) != "MonoMod.Utils.dll" ||
            Path.GetFileName(args[1]) != "MonoMod.Utils.dll") return 64;
        try
        {
            var source = new FileInfo(args[0]);
            Require(source.Exists && source.Length == 187904 &&
                (source.Attributes & FileAttributes.ReparsePoint) == 0, "Missing approved input.");
            byte[] result = Build(File.ReadAllBytes(source.FullName));
            using var output = new FileStream(args[1], FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(result, 0, result.Length);
            Console.WriteLine("MonoMod.Utils 22.1.29.1 net35, source " + Source + ", output " + Hash(result) + ", bytes " + result.Length);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message);
            return 1;
        }
    }
}
