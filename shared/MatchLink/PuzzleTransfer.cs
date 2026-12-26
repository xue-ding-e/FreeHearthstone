#nullable enable
using System;
using System.IO;
using System.Text;

namespace SoloStone.MatchLink;

// A single, bounded local handoff. The user picks the puzzle in the desktop workshop,
// then confirms it in the game. No path, command, socket or player identity is transferred.
internal static class PuzzleTransfer
{
    private const int Request = 0x46485001, Reply = 0x46485201;
    internal const int MaxBytes = 32768;
    internal enum Result : byte { Waiting, Opened, Busy, Invalid }
    private static string FileFor(string reports, Guid run, bool receipt)
    {
        if (run == Guid.Empty) throw new InvalidDataException("missing_run");
#if SOLOSTONE_PLUGIN
        string? root = global::InstallerRuntime.SandboxRoot;
        if (string.IsNullOrEmpty(root) || !global::SoloStone.Safety.Same(Path.GetFullPath(reports), Path.Combine(root!, "reports")))
            throw new InvalidDataException("wrong_reports_directory");
        global::SoloStone.Safety.NoLinks(reports);
#else
        for (var info = new DirectoryInfo(reports); info != null; info = info.Parent)
            if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("invalid_reports_directory");
#endif
        return Path.Combine(reports, "puzzle-" + run.ToString("N") + (receipt ? ".reply" : ".request"));
    }

    private static void Write(string file, int type, Guid nonce, Action<BinaryWriter> body)
    {
        if (nonce == Guid.Empty) throw new InvalidDataException("empty_request");
        string pending = file + "." + nonce.ToString("N") + ".tmp";
        bool owned = false;
        try
        {
            using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(output, Encoding.UTF8))
            {
                owned = true;
                writer.Write(type);
                writer.Write(nonce.ToByteArray());
                body(writer);
                writer.Flush();
                output.Flush(true);
            }
            File.Move(pending, file);
            owned = false;
        }
        finally { if (owned && File.Exists(pending)) File.Delete(pending); }
    }

    private static BinaryReader Open(string file)
    {
        var info = new FileInfo(file);
        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.Length < 21 || info.Length > MaxBytes + 44)
            throw new InvalidDataException("invalid_transfer");
        return new BinaryReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete));
    }

    internal static Guid Send(string reports, Guid run, byte[] puzzle, DateTime now)
    {
        if (puzzle == null || puzzle.Length == 0 || puzzle.Length > MaxBytes) throw new InvalidDataException("puzzle_size");
        var nonce = Guid.NewGuid();
        Write(FileFor(reports, run, false), Request, nonce, output =>
        {
            output.Write(run.ToByteArray());
            output.Write(now.ToUniversalTime().Ticks);
            output.Write(puzzle);
        });
        return nonce;
    }

    internal static byte[]? Read(string reports, Guid run, DateTime now, ref Guid last)
    {
        var file = FileFor(reports, run, false);
        if (!File.Exists(file)) return null;
        using var input = Open(file);
        if (input.ReadInt32() != Request) throw new InvalidDataException("wrong_transfer_type");
        Guid nonce = new(input.ReadBytes(16));
        if (nonce == last || nonce == Guid.Empty || new Guid(input.ReadBytes(16)) != run) return null;
        long issued = input.ReadInt64(), ticks = now.ToUniversalTime().Ticks;
        if (issued < ticks - TimeSpan.TicksPerMinute || issued > ticks + TimeSpan.TicksPerSecond) return null;
        var bytes = input.ReadBytes(MaxBytes + 1);
        if (bytes.Length is < 1 or > MaxBytes) throw new InvalidDataException("puzzle_size");
        last = nonce;
        return bytes;
    }

    internal static void Acknowledge(string reports, Guid run, Guid nonce, Result result)
    {
        if (result is not (Result.Opened or Result.Busy or Result.Invalid)) throw new InvalidDataException("invalid_result");
        Write(FileFor(reports, run, true), Reply, nonce, output => output.Write((byte)result));
    }

    internal static Result Status(string reports, Guid run, Guid nonce)
    {
        var file = FileFor(reports, run, true);
        if (!File.Exists(file)) return Result.Waiting;
        using var input = Open(file);
        if (input.BaseStream.Length != 21 || input.ReadInt32() != Reply || new Guid(input.ReadBytes(16)) != nonce)
            return Result.Waiting;
        var result = (Result)input.ReadByte();
        return result is Result.Opened or Result.Busy or Result.Invalid ? result : Result.Invalid;
    }

    internal static void Finish(string reports, Guid run, Guid nonce)
    {
        foreach (bool receipt in new[] { false, true })
        {
            string path = FileFor(reports, run, receipt);
            if (!File.Exists(path)) continue;
            using var input = Open(path);
            if (input.ReadInt32() == (receipt ? Reply : Request) && new Guid(input.ReadBytes(16)) == nonce)
                File.Delete(path);
        }
    }

    // One request at a time, on a separate channel from workshop imports. Public
    // callers go through the opt-in local launcher pipe and the bound game instance.
    private const int Control = 0x46484301, Answer = 0x46484101;
    private static string CommandFile(string reports, Guid run, bool reply) =>
        FileFor(reports, run, reply) + ".control";

    internal static Guid Submit(string reports, Guid run, string command, DateTime now)
    {
        if (command.Length is < 1 or > 224 || command.IndexOfAny(new[] { '\n', '\r', '\0' }) >= 0)
            throw new InvalidDataException("invalid_puzzle_command");
        var nonce = Guid.NewGuid();
        Write(CommandFile(reports, run, false), Control, nonce, w =>
        {
            w.Write(run.ToByteArray());
            w.Write(now.ToUniversalTime().Ticks);
            w.Write(Encoding.UTF8.GetBytes(command));
        });
        return nonce;
    }

    internal static string? Take(string reports, Guid run, DateTime now, ref Guid last)
    {
        var path = CommandFile(reports, run, false);
        if (!File.Exists(path)) return null;
        using var input = Open(path);
        if (input.BaseStream.Length is < 45 or > 268 || input.ReadInt32() != Control) return null;
        var nonce = new Guid(input.ReadBytes(16));
        if (nonce == Guid.Empty || nonce == last || new Guid(input.ReadBytes(16)) != run) return null;
        long issued = input.ReadInt64(), ticks = now.ToUniversalTime().Ticks;
        if (issued < ticks - TimeSpan.TicksPerSecond * 4 || issued > ticks + TimeSpan.TicksPerSecond) return null;
        var command = new UTF8Encoding(false, true).GetString(input.ReadBytes(225));
        if (command.IndexOfAny(new[] { '\n', '\r', '\0' }) >= 0) return null;
        last = nonce;
        return command;
    }

    internal static void Respond(string reports, Guid run, Guid nonce, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        if (bytes.Length > MaxBytes) bytes = Encoding.ASCII.GetBytes("{\"error\":\"puzzle_view_too_large\"}");
        Write(CommandFile(reports, run, true), Answer, nonce, w => w.Write(bytes));
    }

    internal static string? ReadAnswer(string reports, Guid run, Guid nonce)
    {
        var path = CommandFile(reports, run, true);
        if (!File.Exists(path)) return null;
        using var input = Open(path);
        if (input.ReadInt32() != Answer || new Guid(input.ReadBytes(16)) != nonce) return null;
        return new UTF8Encoding(false, true).GetString(input.ReadBytes(MaxBytes));
    }

    // Delete only this exchange. A late reply from a timed-out request is cleared
    // before the next request, never interpreted as its result.
    internal static void ClearCommand(string reports, Guid run, Guid nonce, DateTime now)
    {
        foreach (bool reply in new[] { false, true })
        {
            var path = CommandFile(reports, run, reply);
            if (!File.Exists(path)) continue;
            using var input = Open(path);
            if (input.ReadInt32() != (reply ? Answer : Control)) continue;
            var owner = new Guid(input.ReadBytes(16));
            if (owner == nonce || (nonce == Guid.Empty && (reply ||
                File.GetLastWriteTimeUtc(path) < now.ToUniversalTime().AddSeconds(-6))))
                File.Delete(path);
        }
    }
}
