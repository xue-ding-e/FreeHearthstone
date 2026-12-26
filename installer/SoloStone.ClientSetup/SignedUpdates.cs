using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SoloStone.ClientSetup;

// Trust a publisher, never a room, a feed-provided URL or an executable name.
// The signed, line-oriented channel is deliberately independent of game/runtime versions.
internal sealed class SignedUpdates
{
    internal const string Git = "https://github.com/xue-ding-e/FreeHearthstone";
    internal const string Cnb = "https://cnb.cool/xue-ding-e/freehearthstone";
    internal const string AssetName = "FreeHearthstone-Windows-x64.zip";
    private const string Channel = "FreeHearthstone/windows-x64/1";
    private const string Modulus = "2EbLsEiT05hiKAw34Wvh8et6TLGqcFVjZMOsMl2AYi+N+BXDi57nzPTOXB8+mTua4Cwg5wyPm+xC4/u8nsF+kx7eRl8rX8AhgwRmyYj/uXRRZugqIiuujsmAyMr1P0TZEYvfKFO9nuIe8QJDftmghdl8o49/4ek0zlqk3GhC4l3lgd3+9e7BEiV0EwL0A8PWGx6l7UPCvMocIh2mor9p0HEXjqhiuGgLrdqKA+VxvHfMmsSLt6Ior4Tfaq0xGxlAynG06l/ttyQpRMKclqRqC+z6ASgaLlbCbVrKwhnI0CzWjOzJSSCXc8KOtpinqkFwBq7DlDatSMxMNct4FGvQzftkYsOI7sAdLHi2vFwRiADFYJhADbZqxrI/gFiWcy7q5/6pEOGmEwnnShNOXuHsKyzzYXtbIjOWoBPDOu/3hfmSFxEghhI8Ws1y7P72VNf7i9Y9Wfvo5NJMFca2+JvG12/JAPTVUlMAP7bVnYyHqf4phsOzx7PWm5/8Uqt11Yb5";
    internal string Tag { get; }
    internal long Size { get; }
    internal string Digest { get; }
    internal string Display => Tag.Substring("platform-v".Length);
    internal string Receipt { get; }
    private SignedUpdates(string tag, long size, string digest, byte[] receipt)
    { Tag = tag; Size = size; Digest = digest; Receipt = Convert.ToBase64String(receipt); }
    internal string Address(string source) => source switch
    {
        "cnb" => Cnb + "/-/releases/download/" + Tag + "/" + AssetName,
        "github" => Git + "/releases/download/" + Tag + "/" + AssetName,
        _ => throw new InvalidDataException("请选择下载站。")
    };
    internal static SignedUpdates Verify(byte[] bytes) => Verify(bytes, new RSAParameters
        { Modulus = Convert.FromBase64String(Modulus), Exponent = new byte[] {1, 0, 1} });
    internal static SignedUpdates Verify(byte[] bytes, RSAParameters pin)
    {
        if (bytes == null || bytes.Length < 100 || bytes.Length > 2048 ||
            bytes.Any(b => b != 10 && (b < 32 || b > 126))) throw new InvalidDataException("invalid_channel");
        var lines = Encoding.ASCII.GetString(bytes).Split('\n');
        if (lines.Length != 6 || lines[5] != "" || lines[0] != Channel || ReleaseNotice.Parse(lines[1]) == null ||
            !long.TryParse(lines[2], NumberStyles.None, CultureInfo.InvariantCulture, out long size) ||
            size < 1 || size > 512L*1024*1024 || !Regex.IsMatch(lines[3], @"\A[0-9a-f]{64}\z"))
            throw new InvalidDataException("invalid_channel_fields");
        var body = Encoding.ASCII.GetBytes(string.Join("\n", lines.Take(4)) + "\n");
        using var verifier = RSA.Create();
        verifier.ImportParameters(pin);
        if (!verifier.VerifyData(body, Convert.FromBase64String(lines[4]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("invalid_channel_signature");
        return new SignedUpdates(lines[1], size, lines[3], bytes);
    }
    internal bool NewerThan(string current)
    {
        var local = ReleaseNotice.Parse(current) ?? throw new InvalidDataException("invalid_local_version");
        var offered = ReleaseNotice.Parse(Tag)!;
        return offered > local && (local.Revision != int.MaxValue || offered.Revision == int.MaxValue);
    }
    private static HttpClient Network()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false,
            UseDefaultCredentials=false }) { Timeout=Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FreeHearthstone/1.0");
        return client;
    }
    private static async Task<SignedUpdates?> Fetch(string url, CancellationToken ct)
    {
        try
        {
            using var net = Network();
            net.MaxResponseContentBufferSize = 2048;
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timer.CancelAfter(TimeSpan.FromSeconds(8));
            using var response = await net.GetAsync(url,timer.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return Verify(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
        }
        catch (Exception e) when (e is not OutOfMemoryException && !ct.IsCancellationRequested) { return null; }
    }
    internal static async Task<SignedUpdates> Latest(CancellationToken ct)
    {
        var all = await Task.WhenAll(
            Fetch(Cnb + "/-/git/raw/main/updates/windows-x64.txt",ct),
            Fetch("https://raw.githubusercontent.com/xue-ding-e/FreeHearthstone/main/updates/windows-x64.txt",ct)
        ).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        var verified = all.OfType<SignedUpdates>().OrderByDescending(v=>ReleaseNotice.Parse(v.Tag)).ToArray();
        if (verified.Length == 0) throw new IOException("channel_unavailable");
        if (verified.Length == 2 && verified[0].Tag == verified[1].Tag &&
            (verified[0].Size != verified[1].Size || verified[0].Digest != verified[1].Digest))
            throw new InvalidDataException("mirror_conflict");
        return verified[0];
    }

    internal static bool AllowedAsset(string source, Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.HostNameType != UriHostNameType.Dns) return false;
        var host = uri.IdnHost.ToLowerInvariant();
        return source == "github" ? host is "github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"
            : source == "cnb" && (host == "cnb.cool" || host.EndsWith(".cnb.cool",StringComparison.Ordinal) ||
                host.EndsWith(".myqcloud.com",StringComparison.Ordinal) || host.EndsWith(".cnbcdn.com",StringComparison.Ordinal));
    }
    internal async Task Download(string source, string path, IProgress<int> progress, CancellationToken token)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(TimeSpan.FromMinutes(40));
        using var net = Network();
        var url = new Uri(Address(source));
        for (int n=0; n<6; n++)
        {
            if (!AllowedAsset(source,url)) throw new InvalidDataException("untrusted_mirror");
            using var response = await net.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timer.Token).ConfigureAwait(false);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is Uri next)
            {
                url = new Uri(url,next);
                continue;
            }
            if (response.StatusCode != System.Net.HttpStatusCode.OK ||
                response.Content.Headers.ContentLength is long reported && reported != Size)
                throw new IOException("unexpected_download");
            using var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var cancelRead = timer.Token.Register(input.Dispose);
            await Receive(input,path,progress,timer.Token).ConfigureAwait(false);
            return;
        }
        throw new InvalidDataException("too_many_redirects");
    }
    internal async Task Receive(Stream input, string path, IProgress<int> progress, CancellationToken token)
    {
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".part";
        bool owned = false;
        try
        {
            using (var output = new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true))
            using (var sha = SHA256.Create())
            {
                owned=true;
                byte[] buffer = new byte[81920];
                int last=-1, read;
                long count=0;
                while ((read=await input.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))!=0)
                {
                    count+=read;
                    if (count>Size) throw new InvalidDataException("wrong_size");
                    sha.TransformBlock(buffer,0,read,buffer,0);
                    await output.WriteAsync(buffer,0,read,token).ConfigureAwait(false);
                    int percent = (int)(count*99/Size);
                    if (percent>last) progress.Report(last=percent);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                if (count!=Size || BitConverter.ToString(sha.Hash!).Replace("-","").ToLowerInvariant()!=Digest)
                    throw new InvalidDataException("digest_mismatch");
                output.Flush(true);
            }
            token.ThrowIfCancellationRequested();
            File.Move(tmp,path);
            owned=false;
            progress.Report(100);
        }
        finally { if (owned && File.Exists(tmp)) File.Delete(tmp); }
    }
}
