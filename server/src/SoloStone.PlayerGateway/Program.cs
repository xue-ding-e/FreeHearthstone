using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using SoloStone.Server.Protocol;

// A private-network service, only reachable through the two loopback ends of an administrator-managed tunnel.
// The public page redirects only to verified releases on the project's two mirrors.
// No management, key, game, personal save or replay directory is exposed.
if (args.Length != 0) throw new ArgumentException("This service is configured through HOU_GATEWAY_CONFIG.");
var configFile = Environment.GetEnvironmentVariable("HOU_GATEWAY_CONFIG");
await using var application = PlayerGateway.Create(configFile);
await application.RunAsync();

public static class PlayerGateway
{
    public static WebApplication Create(string? configFile)
    {
        if (!Path.IsPathFullyQualified(configFile ?? "") || new FileInfo(configFile!).LinkTarget != null)
            throw new InvalidDataException("gateway_configuration_required");
        var cfg = JsonSerializer.Deserialize<Settings>(File.ReadAllBytes(configFile!), ProtocolJson.Options)
            ?? throw new InvalidDataException("invalid_gateway");
        var gateway = WebSocketMatchTransport.Site(cfg.Host);
        bool publicRelease=cfg.ReleaseTag!=null;
        bool singleFile = cfg.PortableDigest != null || cfg.SetupDigest != null;
        static bool Digest(string? value) =>
            System.Text.RegularExpressions.Regex.IsMatch(value ?? "", @"\A[a-f0-9]{64}\z");
        if (singleFile && (!publicRelease || !Digest(cfg.PortableDigest) || !Digest(cfg.SetupDigest)))
            throw new InvalidDataException("invalid_windows_release");
        if (publicRelease && (!System.Text.RegularExpressions.Regex.IsMatch(cfg.ReleaseTag!,
            @"\Aplatform-v[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}(?:-preview\.[0-9]{1,6})?\z") ||
            !Digest(cfg.ReleaseDigest)))
            throw new InvalidDataException("invalid_release_identity");
        if (gateway.Host != cfg.Host || cfg.Port is < 1024 or > 65535 ||
            cfg.DownloadKibPerSecond is < 0 or > 102400 or (> 0 and < 64) ||
            !ResolvePrivateHost(cfg.RealmAddress, out var host) ||
            !IPAddress.TryParse(cfg.Bind, out var bind) ||
            !(NetworkScope.IsPrivate(bind) || IPAddress.Any.Equals(bind) && cfg.AllowPrivateClients) ||
            cfg.RealmPort is < 1024 or > 65535 or 17889 or 17891 or 17892 || cfg.RealmPort == cfg.Port ||
            !publicRelease && (!Path.IsPathFullyQualified(cfg.PlayerFile) ||
            Path.GetFileName(cfg.PlayerFile) != "SoloStone-Play.exe" || cfg.PlayerDigest?.Length != 64))
            throw new InvalidDataException("invalid_gateway");
        var realm = new IPEndPoint(host, cfg.RealmPort);
        var authentication = GatewayAuthentication.Create(cfg.Auth, cfg.TicketFile);
        FileInfo? release=null, kit=null;
        long length=0;
        DateTime stamp=default;
        if (!publicRelease)
        {
            release = new FileInfo(cfg.PlayerFile);
            if (!release.Exists || release.Length is < 1 or > 200_000_000 || release.LinkTarget != null)
                throw new InvalidDataException("invalid_player_file");
            stamp = release.LastWriteTimeUtc;
            length = release.Length;
            using (var input = release.OpenRead())
                if (Convert.ToHexStringLower(SHA256.HashData(input)) != cfg.PlayerDigest)
                    throw new InvalidDataException("invalid_player_hash");
            if (cfg.KitFile != null || cfg.KitDigest != null)
            {
                if (!Path.IsPathFullyQualified(cfg.KitFile ?? "") || cfg.KitDigest?.Length != 64 ||
                    Path.GetFileName(cfg.KitFile) is not ("SoloStone-WAN-Win-x64-Board3.zip" or "SoloStone-WAN-Win-x64-Board3.1.zip" or
                        "SoloStone-WAN-Win-x64-Board4.zip" or "SoloStone-WAN-Win-x64-Board5.zip"))
                    throw new InvalidDataException("invalid_kit_path");
                kit = new FileInfo(cfg.KitFile!);
                if (!kit.Exists || kit.LinkTarget != null || kit.Length is < 1 or > 200_000_000)
                    throw new InvalidDataException("invalid_kit");
                using var data = kit.OpenRead();
                if (Convert.ToHexStringLower(SHA256.HashData(data)) != cfg.KitDigest) throw new InvalidDataException("invalid_kit_hash");
                data.Position = 0;
                using var archive = new System.IO.Compression.ZipArchive(data, System.IO.Compression.ZipArchiveMode.Read);
                var members = new HashSet<string>(StringComparer.Ordinal) { "SoloStone-Play.exe", "00-玩家完整指引.md", "01-交给对方AI.md" };
                if (archive.Entries.Count != 3 || !members.SetEquals(archive.Entries.Select(x => x.FullName)) ||
                    archive.Entries.Any(x => x.FullName == "SoloStone-Play.exe" ? x.Length != length : x.Length is < 1 or > 300000))
                    throw new InvalidDataException("unexpected_kit_contents");
                using var exe = archive.GetEntry("SoloStone-Play.exe")!.Open();
                if (Convert.ToHexStringLower(SHA256.HashData(exe)) != cfg.PlayerDigest)
                    throw new InvalidDataException("mismatched_kit_player");
            }
        }
        long kitLength = kit?.Length ?? 0;
        var kitStamp = kit?.LastWriteTimeUtc ?? default;
        static bool WantsKit(HttpRequest request) =>
            request.Path == "/hs/download" && request.QueryString.Value == "?bundle=1" &&
            (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method));
        string? ReleaseLink(HttpRequest req)
        {
            if (!publicRelease || req.Path != "/hs/download" ||
                !(HttpMethods.IsGet(req.Method) || HttpMethods.IsHead(req.Method))) return null;
            const string domestic = "https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/";
            const string overseas = "https://github.com/xue-ding-e/FreeHearthstone/releases/download/";
            const string zip = "FreeHearthstone-Windows-x64.zip";
            const string portable = "FreeHearthstone-Portable.exe";
            const string setup = "FreeHearthstone-Setup.exe";
            // The previous bundle and mirror links remain ZIP downloads. Match the raw query
            // exactly to reject duplicate parameters, alternate destinations and URL forwarding.
            var (source, asset) = req.QueryString.Value switch
            {
                null or "" => (domestic, singleFile ? portable : zip),
                "?bundle=1" or "?mirror=cnb" => (domestic, zip),
                "?mirror=github" => (overseas, zip),
                "?file=portable" when singleFile => (domestic, portable),
                "?file=portable&mirror=github" when singleFile => (overseas, portable),
                "?file=setup" when singleFile => (domestic, setup),
                "?file=setup&mirror=github" when singleFile => (overseas, setup),
                _ => (null, null)
            };
            return source == null ? null : source + cfg.ReleaseTag + "/" + asset;
        }
        var sessions = new Sessions();
        var players = new SemaphoreSlim(64, 64);
        var downloads = new SemaphoreSlim(6, 6);
        var budget = new DownloadBudget(cfg.DownloadKibPerSecond);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.AddServerHeader = false;
            k.Limits.MaxRequestBodySize = 2048;
            k.Limits.MaxConcurrentConnections = 196;
            k.Limits.MaxConcurrentUpgradedConnections = 64;
            k.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
            k.Listen(bind, cfg.Port);
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
                RateLimitPartition.GetFixedWindowLimiter(c.Request.Headers["X-Hou-Client"].ToString(), _ =>
                    new FixedWindowRateLimiterOptions { PermitLimit = 80, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
        var app = builder.Build();
        app.Lifetime.ApplicationStopped.Register(() => { players.Dispose(); downloads.Dispose(); });
        app.Use(async (ctx, next) =>
        {
            var req = ctx.Request;
            var headers = ctx.Response.Headers;
            headers.CacheControl = "no-store";
            headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
            // On a navigation POST, no-referrer can serialize even our own Origin as "null".
            // Keep the real origin on local forms without disclosing a referrer off-site.
            headers["Referrer-Policy"] = "same-origin";
            headers.XContentTypeOptions = "nosniff";
            if (ctx.Connection.RemoteIpAddress == null ||
                !(IPAddress.IsLoopback(ctx.Connection.RemoteIpAddress) ||
                  cfg.AllowPrivateClients && NetworkScope.IsPrivate(ctx.Connection.RemoteIpAddress)) ||
                req.Host.Value != cfg.Host || req.Headers["X-Forwarded-Proto"] != "https" ||
                !IPAddress.TryParse(req.Headers["X-Hou-Client"], out _) ||
                req.QueryString.HasValue && !(kit != null && WantsKit(req)) && ReleaseLink(req) == null)
            { ctx.Response.StatusCode = 403; return; }
            if (req.Headers.Origin.Count > 0 && req.Headers.Origin.ToString() != "https://" + cfg.Host)
            {
                ctx.Response.StatusCode = 403;
                if (HttpMethods.IsPost(req.Method) && req.Path == "/hs/access")
                {
                    ctx.Response.ContentType = "text/html; charset=utf-8";
                    await ctx.Response.WriteAsync("""
                        <!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
                        <title>请从测试站首页重新登录</title><main><h1>未能核对本次提交来源</h1>
                        <p>本次未校验测试码。请返回测试站首页，使用新打开的页面重新输入。</p>
                        <a href="/hs/">回到测试站首页</a></main></html>
                        """);
                }
                return;
            }
            try { await next(); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (ex is not (BadHttpRequestException or InvalidDataException or OperationCanceledException))
                    Console.Error.WriteLine("Player gateway request failed " + ex.GetType().Name + " at " + ex.TargetSite?.Name);
                if (!ctx.Response.HasStarted) ctx.Response.StatusCode = ex is BadHttpRequestException or InvalidDataException ? 400 : 503;
                else ctx.Abort();
            }
        });
        app.UseRateLimiter();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(18) });

        static string Page(string name)
        {
            using var input = typeof(Settings).Assembly.GetManifestResourceStream("Pages." + name + ".html")
                ?? throw new InvalidOperationException("missing_page");
            using var reader = new StreamReader(input, Encoding.UTF8);
            return reader.ReadToEnd();
        }

        bool Authorized(HttpContext c) => sessions.Contains(c.Request.Headers["X-Hou-Session"].ToString());
        var downloadPage=publicRelease ? Page(singleFile ? "download" : "public")
            .Replace("{VERSION}",cfg.ReleaseTag!.Substring("platform-v".Length))
            .Replace("{PORTABLE_SHA256}",cfg.PortableDigest)
            .Replace("{SETUP_SHA256}",cfg.SetupDigest)
            .Replace("{SHA256}",cfg.ReleaseDigest) : "";
        var login = Page("login")
            .Replace("{HELP}", authentication.UsesAccounts
                ? "使用此服务器单独分配的账号和密码。请勿输入战网密码。"
                : "粘贴测试负责人提供的测试码。无需输入战网账号或密码。")
            .Replace("{FIELDS}", authentication.UsesAccounts
                ? """
                  <label for="account">平台账号</label>
                  <input id="account" name="account" maxlength="64" autocomplete="username" required autofocus>
                  <label for="passphrase">平台密码</label>
                  <input id="passphrase" name="passphrase" type="password" maxlength="256" autocomplete="current-password" required>
                  """
                : """
                  <label for="code">测试码</label>
                  <input id="code" name="code" maxlength="64" autocomplete="off" type="password" placeholder="粘贴测试码" required autofocus>
                  """);
        var home = Page("player").Replace("{SHA256}", cfg.PlayerDigest)
            .Replace("{MIB}", (length / 1048576.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture))
            .Replace("{BUNDLE}", kit == null ? "" :
                "<a class=\"primary\" href=\"/hs/download?bundle=1\" download=\"" + kit.Name + "\">下载完整包 ZIP · 推荐</a>" +
                "<small>含启动器、玩家手册和 AI 指引。解压后只运行 SoloStone-Play.exe。</small>" +
                "<details><summary>完整包 SHA-256</summary><code>" + cfg.KitDigest + "</code></details>");
        app.MapGet("/hs/health", () => Results.Text("ok\n", "text/plain"));
        app.MapGet("/hs/", (HttpContext c) => Results.Content(publicRelease ? downloadPage : Authorized(c) ? home : login.Replace("{NOTICE}", ""), "text/html; charset=utf-8"));
        app.MapGet("/hs/access", () => Results.Redirect("/hs/"));
        app.MapPost("/hs/access", async (HttpContext c) =>
        {
            if (publicRelease) return Results.Redirect("/hs/");
            if (!c.Request.HasFormContentType) return Results.BadRequest();
            var form = await c.Request.ReadFormAsync(c.RequestAborted);
            var result = authentication.Form(form);
            if (result == AccessResult.Busy) return Results.StatusCode(429);
            if (result != AccessResult.Accepted)
                return Results.Content(login.Replace("{NOTICE}", authentication.UsesAccounts
                    ? "账号或密码未通过，请重新输入。" : "测试码不正确，请重新粘贴。"), "text/html; charset=utf-8", statusCode: 401);
            c.Response.Cookies.Append("housession", sessions.Open(), new CookieOptions {
                Path = "/hs/", HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromHours(8) });
            return Results.Redirect("/hs/");
        });
        app.MapMethods("/hs/download", ["GET", "HEAD"], async (HttpContext c) =>
        {
            if (publicRelease)
            {
                // Fixed publishers only. No caller-provided destinations, token or query forwarding.
                var destination = ReleaseLink(c.Request);
                if (destination == null) { c.Response.StatusCode = 403; return; }
                c.Response.Headers["Referrer-Policy"]="no-referrer";
                c.Response.Headers.CacheControl="no-store, max-age=0";
                c.Response.StatusCode=singleFile ? StatusCodes.Status302Found : StatusCodes.Status301MovedPermanently;
                c.Response.Headers.Location=destination;
                c.Response.ContentLength=0;
                return;
            }
            if (!Authorized(c)) { c.Response.StatusCode = 401; return; }
            if (!downloads.Wait(0)) { c.Response.StatusCode = 429; c.Response.Headers.RetryAfter = "15"; return; }
            try
            {
                bool zipped = WantsKit(c.Request);
                var selected = zipped ? kit! : release!;
                var expectedStamp = zipped ? kitStamp : stamp;
                var digest = zipped ? cfg.KitDigest! : cfg.PlayerDigest;
                var file = new FileInfo(selected.FullName);
                if (!file.Exists || file.LinkTarget != null || file.Length != (zipped ? kitLength : length) || file.LastWriteTimeUtc != expectedStamp)
                { Console.Error.WriteLine("Player installation file changed."); c.Response.StatusCode = 503; return; }
                await using var stream = budget.Apply(file.Open(new FileStreamOptions {
                    Mode = FileMode.Open, Access = FileAccess.Read, Share = FileShare.Read,
                    Options = FileOptions.Asynchronous | FileOptions.SequentialScan }));
                await Results.File(stream, zipped ? "application/zip" : "application/octet-stream", selected.Name, lastModified: expectedStamp,
                    entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue("\"" + digest + "\""),
                    enableRangeProcessing: true).ExecuteAsync(c);
            }
            finally { downloads.Release(); }
        });

        app.MapGet("/hs/play", async (HttpContext c) =>
        {
            // Public service identifier only. A probe still has no access to an account,
            // a WebSocket or a seat. Do not expose deployment names or build parameters.
            c.Response.Headers["X-FreeHearthstone-Gateway"] = "1";
            var result = authentication.Request(c.Request);
            if (result != AccessResult.Accepted)
            {
                c.Response.StatusCode = result == AccessResult.Busy ? 429 : 401;
                return;
            }
            if (!c.WebSockets.IsWebSocketRequest || c.Request.Headers.Origin.Count > 0 ||
                !c.WebSockets.WebSocketRequestedProtocols.Contains(WebSocketMatchTransport.Subprotocol))
            { c.Response.StatusCode = 400; return; }
            if (!players.Wait(0)) { c.Response.StatusCode = 429; return; }
            try
            {
                using var stop = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted, app.Lifetime.ApplicationStopping);
                using var backend = new TcpClient(realm.AddressFamily);
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(6));
                    await backend.ConnectAsync(realm.Address, realm.Port, timeout.Token);
                }
                using var ws = await c.WebSockets.AcceptWebSocketAsync(WebSocketMatchTransport.Subprotocol);
                await using var player = WebSocketMatchTransport.FromAcceptedSocket(ws);
                await using var game = new JsonLineConnection(backend);
                var inbound = Forward(player, game, true, stop.Token);
                var outbound = Forward(game, player, false, stop.Token);
                await Task.WhenAny(inbound, outbound);
                stop.Cancel();
                await Task.WhenAll(inbound, outbound);
            }
            finally { players.Release(); }
        });

        return app;
    }

    private static bool ResolvePrivateHost(string value, out IPAddress address)
    {
        if (IPAddress.TryParse(value, out address!) && NetworkScope.IsPrivate(address)) return true;
        address = IPAddress.None;
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace)) return false;
        try
        {
            var addresses = Dns.GetHostAddresses(value).Where(NetworkScope.IsPrivate).Distinct().ToArray();
            if (addresses.Length != 1) return false;
            address = addresses[0];
            return true;
        }
        catch (SocketException) { return false; }
    }

    private static async Task Forward(IMatchTransport source, IMatchTransport destination, bool incoming, CancellationToken cancel)
    {
        long since = Environment.TickCount64;
        int count = 0;
        bool hello = false;
        try
        {
            while (!cancel.IsCancellationRequested)
            {
                using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                timer.CancelAfter(TimeSpan.FromSeconds(incoming ? hello ? 85 : 15 : 105));
                var msg = await source.ReceiveAsync(timer.Token);
                if (msg == null) return;
                if (incoming)
                {
                    if (!hello && msg.Type != ProtocolMessageTypes.Hello) return;
                    if (msg.ProtocolVersion != ProtocolConstants.CurrentVersion || msg.RequestId is not { Length: > 0 and <= 96 } ||
                        msg.Type is not { Length: > 0 and <= 40 }) return;
                    hello = true;
                    if (Environment.TickCount64 - since >= 1000) { count = 0; since = Environment.TickCount64; }
                    if (++count > 48) return;
                }
                timer.CancelAfter(TimeSpan.FromSeconds(15));
                await destination.SendAsync(msg, timer.Token);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException or SocketException or InvalidDataException) { }
    }

}

internal sealed record Settings(string Host, int Port, string RealmAddress, int RealmPort, string? TicketFile=null, string PlayerFile="", string PlayerDigest="",
    int DownloadKibPerSecond = 0, string? KitFile = null, string? KitDigest = null, string? ReleaseTag=null, string? ReleaseDigest=null,
    string? PortableDigest=null, string? SetupDigest=null, GatewayAuthSettings? Auth=null, string Bind="127.0.0.1",
    bool AllowPrivateClients=false);

internal sealed class Sessions
{
    private readonly Dictionary<string, DateTimeOffset> active = new(StringComparer.Ordinal);
    public string Open()
    {
        lock (active)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var key in active.Where(kv => kv.Value <= now).Select(kv => kv.Key).ToArray()) active.Remove(key);
            if (active.Count >= 512) active.Remove(active.MinBy(x => x.Value).Key);
            var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            active.Add(id, now.AddHours(8));
            return id;
        }
    }
    public bool Contains(string id)
    {
        lock (active) return id.Length == 64 && active.TryGetValue(id, out var end) && end > DateTimeOffset.UtcNow;
    }
}
