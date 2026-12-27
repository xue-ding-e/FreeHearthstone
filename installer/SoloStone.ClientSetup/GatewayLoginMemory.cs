#if QUICK_PLAY
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SoloStone.ClientSetup;

// One active helper owns this state. The desktop chooses whether to remember a login,
// but never receives a stored ticket. The helper protocol remains exactly three fields.
internal sealed class GatewayLoginMemory
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly string directory;
    private byte[]? pending;
    private string? pendingScope;
    private string? attempted;
    private bool offered;

    internal GatewayLoginMemory(string home) => directory = Path.Combine(home, "GatewayAccess");

    internal static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 24 &&
        name == name.Trim() && !name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) &&
        IsUtf8(name);

    private static bool IsUtf8(string text)
    {
        try { Utf8.GetByteCount(text); return true; }
        catch (EncoderFallbackException) { return false; }
    }

    private static bool Valid(string name, string ticket) =>
        ValidName(name) && ticket.Length == 24 && ticket.All(Uri.IsHexDigit);

    // Same normalization as the saved profile, including explicit port 443. An
    // address or key change can never turn a stored code into a credential for another host.
    private static string Scope(ConnectionChoice choice)
    {
        if (choice.Mode != "gateway") throw new InvalidDataException();
        var gateway = new ConnectionChoice { Mode = "gateway", Address = choice.Address, Pin = choice.Pin }.Validate();
        using var sha = SHA256.Create();
        byte[] hash = sha.ComputeHash(Utf8.GetBytes("FreeHearthstone/gateway-access/v1\n" + gateway.Address + "\n" + gateway.Pin));
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }

    private string PathFor(string scope)
    {
        BundleInstall.RequireOrdinaryPath(directory);
        string path = Path.Combine(directory, scope + ".dat");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException();
        return path;
    }

    internal bool Exists(ConnectionChoice choice)
    {
        if (choice.Mode != "gateway") return false;
        try { return File.Exists(PathFor(Scope(choice))); }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }

    internal void Reset()
    {
        pending = null;
        pendingScope = attempted = null;
        offered = false;
    }

    // Only called on the initial prompt of a verified game-bound helper. No disk
    // reads on startup, a site probe, a manual retry, a direct invite or offline play.
    internal string? Offer(ConnectionChoice choice, bool denied, out string warning)
    {
        warning = "";
        if (denied || offered || choice.Mode != "gateway") return null;
        offered = true;
        try
        {
            string scope = Scope(choice);
            string path = PathFor(scope);
            if (!File.Exists(path)) return null;
            using var input = File.OpenRead(path);
            if (input.Length is < 1 or > 4096) throw new InvalidDataException();
            var blob = new byte[(int)input.Length];
            for (int n = 0; n < blob.Length;)
            {
                int count = input.Read(blob, n, blob.Length - n);
                if (count == 0) throw new EndOfStreamException();
                n += count;
            }
            byte[] plain = WindowsUserProtection.Transform(blob, Utf8.GetBytes(scope), false);
            try
            {
                string[] fields = Utf8.GetString(plain).Split('\t');
                if (fields.Length != 2 || !Valid(fields[0],fields[1])) throw new InvalidDataException();
                attempted = scope;
                return "connect\t" + fields[0] + "\t" + fields[1];
            }
            finally { Array.Clear(plain, 0, plain.Length); }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            warning = "无法读取本机登录记录，请重新输入。可在连接设置中清除旧记录。";
            return null;
        }
    }

    internal string? Submit(ConnectionChoice choice, string[] args, out string warning)
    {
        warning = "";
        if (choice.Mode != "gateway" || args.Length is not (3 or 4) || args[0] != "connect" ||
            (args.Length == 4 && args[3] is not ("0" or "1")) || !Valid(args[1],args[2])) return null;
        attempted = pendingScope = null;
        pending = null;
        offered = true;
        if (args.Length == 4 && args[3] == "1")
        {
            try
            {
                string scope = Scope(choice);
                byte[] plain = Utf8.GetBytes(args[1] + "\t" + args[2]);
                try { pending = WindowsUserProtection.Transform(plain, Utf8.GetBytes(scope), true); }
                finally { Array.Clear(plain, 0, plain.Length); }
                pendingScope = scope;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                warning = "未能加密保存，本次仍可连接。";
            }
        }
        return string.Join("\t", args, 0, 3);
    }

    // Commit only when the linked helper confirms its own roster or a restored seat.
    internal string Confirm(ConnectionChoice choice)
    {
        byte[]? value = pending;
        string? expected = pendingScope;
        pending = null;
        pendingScope = null;
        if (value == null || choice.Mode != "gateway") return "";
        try
        {
            string scope = Scope(choice);
            if (expected != scope) return "";
            BundleInstall.RequireOrdinaryPath(directory);
            Directory.CreateDirectory(directory);
            string path = PathFor(scope);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    output.Write(value, 0, value.Length);
                    output.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            attempted = scope;
            return "已记住此服务器的昵称和测试码。";
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return "已连接，但无法保存登录信息。请检查本机权限。";
        }
    }

    // Only an explicit refusal of this code invalidates a saved login. Transport
    // errors, cancellation or a failed match resume never delete unrelated credentials.
    internal string Denied(ConnectionChoice choice)
    {
        pending = null;
        pendingScope = null;
        if (choice.Mode != "gateway" || attempted == null || attempted != Scope(choice)) return "";
        return Forget(choice) ? "保存的测试码已失效，请重新输入。" : "旧测试码已失效，无法清除本机记录。";
    }

    internal bool Forget(ConnectionChoice choice)
    {
        if (choice.Mode != "gateway") return false;
        try
        {
            string scope = Scope(choice);
            if (pendingScope == scope) { pending = null; pendingScope = null; }
            if (attempted == scope) attempted = null;
            string path = PathFor(scope);
            File.Delete(path);
            return !File.Exists(path);
        }
        catch (DirectoryNotFoundException) { return true; }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }
}

// Current-user DPAPI for both net48 and the .NET 10 verification harness. No machine
// scope, UI prompts, external packages, plaintext or portable fallback.
internal static class WindowsUserProtection
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { internal int Length; internal IntPtr Bytes; }

    [DllImport("crypt32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern bool CryptProtectData(ref Blob input, IntPtr description, ref Blob entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("crypt32.dll", SetLastError = true, ExactSpelling = true)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, ref Blob entropy,
        IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern IntPtr LocalFree(IntPtr memory);

    internal static byte[] Transform(byte[] input, byte[] entropy, bool protect)
    {
        if (Environment.OSVersion.Platform != PlatformID.Win32NT) throw new PlatformNotSupportedException();
        const int forbidUi = 1;
        GCHandle source = GCHandle.Alloc(input, GCHandleType.Pinned);
        GCHandle key = default;
        Blob result = default;
        try
        {
            key = GCHandle.Alloc(entropy, GCHandleType.Pinned);
            var data = new Blob { Length = input.Length, Bytes = source.AddrOfPinnedObject() };
            var salt = new Blob { Length = entropy.Length, Bytes = key.AddrOfPinnedObject() };
            bool ok = protect
                ? CryptProtectData(ref data, IntPtr.Zero, ref salt, IntPtr.Zero, IntPtr.Zero, forbidUi, out result)
                : CryptUnprotectData(ref data, IntPtr.Zero, ref salt, IntPtr.Zero, IntPtr.Zero, forbidUi, out result);
            if (!ok || result.Bytes == IntPtr.Zero || result.Length is < 1 or > 4096) throw new CryptographicException();
            var bytes = new byte[result.Length];
            Marshal.Copy(result.Bytes, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            if (result.Bytes != IntPtr.Zero)
            {
                if (!protect) for (int i = 0; i < result.Length; i++) Marshal.WriteByte(result.Bytes, i, 0);
                LocalFree(result.Bytes);
            }
            if (key.IsAllocated) key.Free();
            source.Free();
        }
    }
}
#endif
