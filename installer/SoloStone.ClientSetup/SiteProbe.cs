#if QUICK_PLAY
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SoloStone.ClientSetup;

// Checks the endpoint a gateway player would really use: HTTPS GET /hs/play on the configured
// site. No ticket, cookie, query or credential is sent, and redirects are not followed, so a
// parked domain or a moved site cannot masquerade as the match gateway.
internal static class SiteProbe
{
    internal const string Path = "/hs/play";
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);
    internal const string Ok = "ok";
    internal const string WebSocket = "ws";
    internal const string Busy = "busy";
    internal const string Missing = "missing";
    internal const string Unconfirmed = "unconfirmed";
    internal const string Redirect = "redirect";
    internal const string Denied = "denied";
    internal const string Server = "server";
    internal const string Timeout = "timeout";
    internal const string Dns = "dns";
    internal const string Refused = "refused";
    internal const string Tls = "tls";
    internal const string Network = "network";
    internal const string Error = "error";
    private static readonly string[] Codes = { Ok, WebSocket, Busy, Missing, Unconfirmed, Redirect, Denied, Server, Timeout, Dns, Refused, Tls, Network, Error };

    internal static bool Reachable(string code) => code is Ok or WebSocket or Busy;

    // 401 is the gateway's answer to an unauthenticated probe: the service is up and wants a ticket.
    // 400/426 are returned by an upgraded gateway that rejects a non-WebSocket request.
    internal static string Outcome(int status) => status switch
    {
        401 => Ok,
        400 or 426 => WebSocket,
        429 => Busy,
        404 or 410 => Missing,
        >= 300 and < 400 => Redirect,
        403 or 405 or 406 or 408 or 411 or 413 or 414 or 415 => Denied,
        200 => Denied,
        >= 500 => Server,
        _ => Error
    };

    internal static string Classify(Exception error)
    {
        for (Exception? e = error; e != null; e = e.InnerException)
        {
            // .NET 8+ classifies transport failures on HttpRequestException itself; .NET Framework
            // reports them through the wrapped WebException/SocketException handled below.
            if (e is HttpRequestException request)
            {
                string? hint = typeof(HttpRequestException).GetProperty("HttpRequestError")?.GetValue(request)?.ToString();
                switch (hint)
                {
                    case "NameResolutionError": return Dns;
                    case "ConnectionError": return Refused;
                    case "SecureConnectionError": return Tls;
                    case "Timeout": return Timeout;
                }
            }
            if (e is SocketException socket)
                return socket.SocketErrorCode switch
                {
                    SocketError.HostNotFound or SocketError.NoData or SocketError.TryAgain => Dns,
                    SocketError.ConnectionRefused => Refused,
                    SocketError.TimedOut => Timeout,
                    SocketError.NetworkUnreachable or SocketError.HostUnreachable or SocketError.NetworkDown => Network,
                    _ => Error
                };
            if (e is WebException web)
                return web.Status switch
                {
                    WebExceptionStatus.NameResolutionFailure or WebExceptionStatus.ProxyNameResolutionFailure => Dns,
                    WebExceptionStatus.ConnectFailure => Refused,
                    WebExceptionStatus.Timeout => Timeout,
                    WebExceptionStatus.TrustFailure or WebExceptionStatus.SecureChannelFailure => Tls,
                    _ => Error
                };
        }
        return Error;
    }

    internal static Uri Endpoint(string address)
    {
        string site = ConnectionChoice.Site(address);
        return new Uri("https://" + site + Path, UriKind.Absolute);
    }

    internal static HttpClientHandler Handler() => new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, UseDefaultCredentials = false
    };

    // The reported latency is always the first /play header round trip. Older gateways
    // have no identifier. Confirm those with their bounded, same-origin health response.
    internal static async Task<(string Code, int Ms)> CheckAsync(string address, HttpMessageHandler? handler = null,
        TimeSpan? timeout = null, CancellationToken token = default)
    {
        Uri uri;
        try { uri = Endpoint(address); }
        catch (Exception e) when (e is InvalidDataException or UriFormatException or ArgumentException) { return (Error, -1); }
        bool owned = handler == null;
        var clientHandler = handler ?? Handler();
        using var client = new HttpClient(clientHandler, disposeHandler: owned)
            { Timeout = System.Threading.Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 32 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("FreeHearthstone/1.0");
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(token);
        timer.CancelAfter(timeout ?? DefaultTimeout);
        var watch = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.TryAddWithoutValidation("Accept", "*/*");
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timer.Token).ConfigureAwait(false);
            watch.Stop();
            var code = Outcome((int)response.StatusCode);
            int elapsed = (int)Math.Max(1, watch.ElapsedMilliseconds);
            if (!Reachable(code)) return (code, elapsed);
            if (response.Headers.TryGetValues("X-FreeHearthstone-Gateway", out var marker))
                return (marker.SequenceEqual(new[] { "1" }) ? code : Unconfirmed, elapsed);
            response.Dispose();
            try
            {
                using var health = await client.GetAsync(new Uri(uri, "/hs/health"), timer.Token).ConfigureAwait(false);
                if (health.StatusCode == HttpStatusCode.OK &&
                    health.Content.Headers.ContentType?.MediaType == "text/plain" &&
                    (await health.Content.ReadAsByteArrayAsync().ConfigureAwait(false)).SequenceEqual(new byte[] { 111, 107, 10 }))
                    return (code, elapsed);
                return (Unconfirmed, elapsed);
            }
            catch (HttpRequestException) when (!timer.IsCancellationRequested) { return (Unconfirmed, elapsed); }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            watch.Stop();
            return (Timeout, -1);
        }
        catch (Exception e) when (e is not OutOfMemoryException && !token.IsCancellationRequested)
        {
            watch.Stop();
            return (Classify(e), -1);
        }
    }

    // Stable wire form for the `connection` event: "address|code|ms;address|code|ms".
    internal static string Encode(IEnumerable<KeyValuePair<string, (string Code, int Ms)>> results) =>
        string.Join(";", results.Select(r => r.Key + "|" + (Codes.Contains(r.Value.Code) ? r.Value.Code : Error) +
            "|" + r.Value.Ms.ToString(CultureInfo.InvariantCulture)));

    internal static string Summary(IReadOnlyList<(string Address, string Code, int Ms)> results)
    {
        if (results.Count == 0) return "没有可检查的预设站点。";
        int reachable = results.Count(r => Reachable(r.Code));
        var fastest = results.Where(r => Reachable(r.Code) && r.Ms >= 0).OrderBy(r => r.Ms).FirstOrDefault();
        var failed = results.Where(r => !Reachable(r.Code)).Select(r => r.Address + "（" + Describe(r.Code) + "）").ToArray();
        string head = "连通性检查完成：" + reachable + "/" + results.Count + " 个站点可连通";
        if (fastest.Address != null) head += "，最快 " + fastest.Address + " " + fastest.Ms + " ms";
        return failed.Length == 0 ? head + "。" : head + "；不可用：" + string.Join("、", failed) + "。";
    }

    internal static string Describe(string code) => code switch
    {
        Ok => "可连通，需要测试码",
        WebSocket => "可连通",
        Busy => "可连通但正忙",
        Missing => "未找到对战网关",
        Unconfirmed => "可访问，未确认是对战网关",
        Redirect => "地址发生了重定向",
        Denied => "服务器拒绝访问",
        Server => "服务器异常（5xx）",
        Timeout => "连接超时",
        Dns => "无法解析域名",
        Refused => "连接被拒绝",
        Tls => "TLS 证书校验失败",
        Network => "网络不可达",
        _ => "无法连接"
    };
}
#endif
