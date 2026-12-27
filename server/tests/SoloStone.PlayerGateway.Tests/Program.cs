using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SoloStone.Server.Host;
using SoloStone.Server.Protocol;

static void Check(bool ok, string task)
{
    if (!ok) throw new InvalidOperationException(task);
}

var dir = Directory.CreateTempSubdirectory("hou-test-");
using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(2));
var ct = stop.Token;
using var host = new GameServer(new(IPAddress.Loopback, 0, null));
var realm = host.Start();
var runner = host.RunAsync(ct);
try
{
    foreach (var invalid in new[] { "localhost", "127.0.0.1", "https://games.example", "site.example/test", "user@example.org", "127.0.0.1:42", "x.example?x", "x.example#f" })
    {
        try { WebSocketMatchTransport.Site(invalid); throw new Exception("accepted invalid endpoint"); }
        catch (InvalidDataException) { }
    }
    Check(WebSocketMatchTransport.Site("players.example.org").AbsoluteUri == "wss://players.example.org/hs/play", "origin");
    Check(WebSocketMatchTransport.Site("players.example.org:18081").AbsoluteUri == "wss://players.example.org:18081/hs/play", "custom port");
    foreach (string invalid in new[]{"foo.example:123:4","foo.example:+443","foo.example:0","foo.example:65536"})
    {
        try { WebSocketMatchTransport.Site(invalid); throw new Exception("bad port accepted"); }
        catch (InvalidDataException) { }
    }
    var ticket = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
    var secret = Path.Combine(dir.FullName, "ticket");
    var program = Path.Combine(dir.FullName, "SoloStone-Play.exe");
    var config = Path.Combine(dir.FullName, "config.json");
    File.WriteAllText(secret, ticket);
    if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(secret, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    var payload = Encoding.ASCII.GetBytes("MZ" + new string('a', 131070));
    File.WriteAllBytes(program, payload);
    string package = Path.Combine(dir.FullName, "SoloStone-WAN-Win-x64-Board5.zip");
    using (var archive = System.IO.Compression.ZipFile.Open(package, System.IO.Compression.ZipArchiveMode.Create))
    {
        foreach (string name in new[]{"SoloStone-Play.exe","00-玩家完整指引.md","01-交给对方AI.md"})
        {
            using var member = archive.CreateEntry(name).Open();
            member.Write(name.EndsWith(".exe") ? payload : Encoding.UTF8.GetBytes("guide"));
        }
    }
    int port;
    using (var bind = new TcpListener(IPAddress.Loopback, 0))
    {
        bind.Start();
        port = ((IPEndPoint)bind.LocalEndpoint).Port;
    }
    var settings = new { host = "players.example.org", port, realm_address = realm.Address.ToString(),
        realm_port = realm.Port, player_file = program, ticket_file = secret, download_kib_per_second = 256,
        kit_file = package, kit_digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(package))),
        player_digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(program))) };
    File.WriteAllText(config, JsonSerializer.Serialize(settings));
    await using var gateway = PlayerGateway.Create(config);
    await gateway.StartAsync(ct);
    try
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
            { BaseAddress = new($"http://127.0.0.1:{port}") };
        async Task<HttpResponseMessage> Get(string path, int status)
        {
            var response = await http.GetAsync(path, ct);
            Check((int)response.StatusCode == status, "unexpected status " + path + " " + response.StatusCode);
            string body = await response.Content.ReadAsStringAsync(ct);
            Check(!body.Contains(ticket) && !body.Contains(secret), "secret was disclosed");
            return response;
        }
        await Get("/hs/health", 403);
        http.DefaultRequestHeaders.Host = settings.host;
        http.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        http.DefaultRequestHeaders.Add("X-Hou-Client", "127.0.0.1");
        await Get("/hs/health", 200);
        using (var probe = await Get("/hs/play", 401))
            Check(probe.Headers.TryGetValues("X-FreeHearthstone-Gateway", out var ids) && ids.SequenceEqual(new[]{"1"}),
                "public reachability probe is marked but remains unauthenticated");
        using (var form = await Get("/hs/", 200))
        {
            Check(form.Headers.GetValues("Referrer-Policy").Single() == "same-origin" &&
                (await form.Content.ReadAsStringAsync(ct)).Contains("<meta name=\"referrer\" content=\"same-origin\">"),
                "navigation POST must not get an opaque Origin on the download form");
        }
        using (var back = await Get("/hs/access", 302))
            Check(back.Headers.Location?.OriginalString == "/hs/" && !back.Headers.Contains("Set-Cookie"),
                "a direct GET must return to the form, not sign in");
        await Get("/hs/play", 401);
        await Get("/hs/download", 401);
        await Get("/hs/download?bundle=1", 401);
        await Get("/hs/download?bundle=1&extra=true", 403);
        await Get("/hs/access?bundle=1", 403);
        await Get("/hs/download?token=dummy", 403);
        foreach (string forbidden in new[] { "/api/status", "/hs/api/status", "/hs/operator.key", "/hs/game/Hearthstone.exe", "/hs/SoloStone-Private.exe" })
            await Get(forbidden, 404);
        http.DefaultRequestHeaders.Add("Origin", "https://untrusted.example.org");
        await Get("/hs/", 403);
        http.DefaultRequestHeaders.Remove("Origin");
        async Task<HttpResponseMessage> Login(string value) => await http.PostAsync("/hs/access",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["code"] = value }), ct);
        using (var failed = await Login("wrong")) Check((int)failed.StatusCode == 401, "wrong code");
        foreach (string origin in new[] { "null", "https://untrusted.example.org", "http://" + settings.host })
        {
            http.DefaultRequestHeaders.Add("Origin", origin);
            using var rejected = await Login(ticket);
            string body = await rejected.Content.ReadAsStringAsync(ct);
            Check((int)rejected.StatusCode == 403 && !rejected.Headers.Contains("Set-Cookie") &&
                body.Contains("回到测试站首页") && !body.Contains(ticket), "opaque or foreign browser POST accepted");
            http.DefaultRequestHeaders.Remove("Origin");
        }
        http.DefaultRequestHeaders.Add("Origin", "https://" + settings.host);
        using (var badForm = await Login("wrong"))
            Check((int)badForm.StatusCode == 401 && (await badForm.Content.ReadAsStringAsync(ct)).Contains("测试码不正确"),
                "same-origin form should provide a useful validation error");
        using var signed = await Login(ticket);
        http.DefaultRequestHeaders.Remove("Origin");
        Check((int)signed.StatusCode == 302, "login");
        string cookie = signed.Headers.GetValues("Set-Cookie").Single();
        Check(new[] { "httponly", "secure", "samesite=strict", "path=/hs/" }.All(x => cookie.Contains(x, StringComparison.OrdinalIgnoreCase)),
            "unsafe download session");
        http.DefaultRequestHeaders.Add("X-Hou-Session", cookie.Split(';')[0].Split('=')[1]);
        using var page = await Get("/hs/", 200);
        Check((await page.Content.ReadAsStringAsync(ct)).Contains(settings.player_digest), "installer receipt");
        Check((await page.Content.ReadAsStringAsync(ct)).Contains(settings.kit_digest), "ZIP receipt");
        Check((await page.Content.ReadAsStringAsync(ct)).Contains(Path.GetFileName(package)), "ZIP name");
        using (var batch = await http.GetAsync("/hs/download?bundle=1", ct))
        {
            Check((int)batch.StatusCode == 200 && batch.Content.Headers.ContentType!.MediaType=="application/zip" &&
                (await batch.Content.ReadAsByteArrayAsync(ct)).SequenceEqual(File.ReadAllBytes(package)), "wrong full ZIP");
        }
        http.DefaultRequestHeaders.Range = new(0, 1);
        using (var brief = await Get("/hs/download?bundle=1",206))
            Check((await brief.Content.ReadAsStringAsync(ct)) == "PK", "wrong kit range");
        using var file = await Get("/hs/download", 206);
        Check((await file.Content.ReadAsStringAsync(ct)) == "MZ", "download range");
        http.DefaultRequestHeaders.Range = null;
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var copies = await Task.WhenAll(http.GetByteArrayAsync("/hs/download", ct), http.GetByteArrayAsync("/hs/download", ct));
        Check(copies.All(copy => copy.SequenceEqual(payload)), "download differs");
        Check(timer.ElapsedMilliseconds >= 800, "simultaneous downloads did not share one budget");
        using var partial = new HttpRequestMessage(HttpMethod.Get, "/hs/download");
        partial.Headers.Range = new(payload.Length - 8111, null);
        using var tail = await http.SendAsync(partial, ct);
        Check(tail.StatusCode == HttpStatusCode.PartialContent &&
            (await tail.Content.ReadAsByteArrayAsync(ct)).SequenceEqual(payload.TakeLast(8111)), "resumed bytes");
        Console.WriteLine("PASS shared download budget and resumed range");
        File.AppendAllText(program, "changed");
        await Get("/hs/download", 503);
        File.AppendAllText(package,"changed");
        await Get("/hs/download?bundle=1",503);
        using var ws = new ClientWebSocket();
        ws.Options.Proxy = null;
        ws.Options.SetRequestHeader("Host", settings.host);
        ws.Options.SetRequestHeader("X-Forwarded-Proto", "https");
        ws.Options.SetRequestHeader("X-Hou-Client", "127.0.0.1");
        ws.Options.SetRequestHeader(WebSocketMatchTransport.TicketHeader, ticket);
        ws.Options.AddSubProtocol(WebSocketMatchTransport.Subprotocol);
        await ws.ConnectAsync(new($"ws://127.0.0.1:{port}/hs/play"), ct);
        await using var match = await MatchClient.NegotiateAsync(WebSocketMatchTransport.FromAcceptedSocket(ws),
            "test-app", host.Rulesets, ct);
        await match.SendAsync(ProtocolMessageTypes.Ping, new { }, ct);
        Check((await match.ReadAsync(ct)).Type == ProtocolMessageTypes.Pong, "gateway match protocol");
        Console.WriteLine("PASS isolated player gateway, code, session, range, changed file, private paths and WebSocket negotiation");
    }
    finally { await gateway.StopAsync(); }

    await AccountChecks.Run(dir.FullName, port, settings.host, realm, host.Rulesets, secret, ticket, ct);

    // Public-release mode must have no dependency on local archives and never open a remote
    // connection to a repository. The client's browser follows one publisher-bound 301.
    var releaseSettings=new { settings.host, settings.port,settings.realm_address,settings.realm_port,settings.ticket_file,
        release_tag="platform-v0.9.0-preview.13",release_digest=new string('a',64) };
    File.WriteAllText(config,JsonSerializer.Serialize(releaseSettings));
    await using var redirects=PlayerGateway.Create(config);
    await redirects.StartAsync(ct);
    try
    {
        using var web=new HttpClient(new HttpClientHandler { AllowAutoRedirect=false,UseCookies=false,UseProxy=false })
            {BaseAddress=new($"http://127.0.0.1:{port}")};
        web.DefaultRequestHeaders.Host=settings.host;
        web.DefaultRequestHeaders.Add("X-Forwarded-Proto","https");
        web.DefaultRequestHeaders.Add("X-Hou-Client","127.0.0.1");
        string html=await web.GetStringAsync("/hs/",ct);
        Check(html.Contains("CNB 国内") && html.Contains("GitHub 海外") && html.Contains("FreeHearthstone")&&!html.Contains(ticket),"public landing");
        foreach(string query in new[]{"","?bundle=1","?mirror=cnb","?mirror=github"})
        foreach(var method in new[]{HttpMethod.Get,HttpMethod.Head})
        {
            using var req=new HttpRequestMessage(method,"/hs/download"+query);
            using var result=await web.SendAsync(req,ct);
            var target=result.Headers.Location;
            Check((int)result.StatusCode==301 && target?.Scheme=="https" &&
                target.Host==(query=="?mirror=github"?"github.com":"cnb.cool") &&
                target.AbsolutePath.EndsWith("/releases/download/"+releaseSettings.release_tag+"/FreeHearthstone-Windows-x64.zip") &&
                target.Query=="" && !result.Headers.Contains("Set-Cookie") &&
                (await result.Content.ReadAsByteArrayAsync(ct)).Length==0,"only release 301");
        }
        foreach(var uri in new[]{"/hs/download?mirror=https://bad.example","/hs/download?mirror=cnb&mirror=github","/hs/download?token=bad","/hs/play?mirror=cnb"})
            Check((int)(await web.GetAsync(uri,ct)).StatusCode==403,"reject unknown mirror");
        Check((int)(await web.GetAsync("/hs/play",ct)).StatusCode==401,"game stays private");
        Console.WriteLine("PASS public page, old links, both 301 destinations, zero package bytes, unknown destinations and play authentication");
    }
    finally { await redirects.StopAsync(); }

    const string current = "platform-v0.9.0-preview.18";
    var portable = new string('b', 64);
    var setup = new string('c', 64);
    string SettingsFor(string? portableHash, string? setupHash) => JsonSerializer.Serialize(new
    {
        settings.host, settings.port, settings.realm_address, settings.realm_port, settings.ticket_file,
        release_tag = current, release_digest = releaseSettings.release_digest,
        portable_digest = portableHash, setup_digest = setupHash
    });
    foreach (var invalid in new[] { SettingsFor("bad", setup), SettingsFor(portable, null), SettingsFor(null, setup) })
    {
        File.WriteAllText(config, invalid);
        try { await using var unexpected = PlayerGateway.Create(config); throw new Exception("incomplete distribution"); }
        catch (InvalidDataException e) when (e.Message == "invalid_windows_release") { }
    }
    File.WriteAllText(config, SettingsFor(portable, setup));
    await using var currentApp = PlayerGateway.Create(config);
    await currentApp.StartAsync(ct);
    try
    {
        using var web = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false, UseProxy=false })
            { BaseAddress = new($"http://127.0.0.1:{port}") };
        web.DefaultRequestHeaders.Host = settings.host;
        web.DefaultRequestHeaders.Add("X-Forwarded-Proto","https");
        web.DefaultRequestHeaders.Add("X-Hou-Client","127.0.0.1");
        string html = await web.GetStringAsync("/hs/", ct);
        Check(html.Contains("0.9.0-preview.18") && html.Contains(portable) && html.Contains(setup) &&
              html.Contains(releaseSettings.release_digest) && !html.Contains(ticket) && !html.Contains("{SHA256}") &&
              html.Contains("FreeHearthstone-Portable.exe") && html.Contains("离线游玩") &&
              html.Contains("37.2.0.258741") && html.Contains("准备并进入游戏") && html.IndexOf("准备并进入游戏", StringComparison.Ordinal) <
              html.IndexOf("其他下载方式", StringComparison.Ordinal), "Windows quick start");
        const string one = "FreeHearthstone-Portable.exe", wizard = "FreeHearthstone-Setup.exe",
            zipName = "FreeHearthstone-Windows-x64.zip";
        var links = new Dictionary<string,string> {
            ["?file=portable"] = one, ["?file=portable&mirror=github"] = one,
            ["?file=setup"] = wizard, ["?file=setup&mirror=github"] = wizard,
            ["?mirror=cnb"] = zipName, ["?mirror=github"] = zipName };
        foreach (string query in links.Keys)
            Check(WebUtility.HtmlDecode(html).Contains("href=\"/hs/download" + query + "\""), "missing link " + query);
        links[""] = one;
        links["?bundle=1"] = zipName;
        foreach (var (query, file) in links)
        foreach (var method in new[]{ HttpMethod.Get, HttpMethod.Head })
        {
            using var req = new HttpRequestMessage(method, "/hs/download" + query);
            using var response = await web.SendAsync(req, ct);
            string prefix = query.EndsWith("=github", StringComparison.Ordinal)
                ? "https://github.com/xue-ding-e/FreeHearthstone/releases/download/"
                : "https://cnb.cool/xue-ding-e/FreeHearthstone/-/releases/download/";
            Check((int)response.StatusCode == 302 && response.Headers.Location?.AbsoluteUri == prefix + current + "/" + file &&
                !response.Headers.Contains("Set-Cookie") && response.Headers.CacheControl?.NoStore == true &&
                (await response.Content.ReadAsByteArrayAsync(ct)).Length == 0, "release link " + query);
        }
        foreach (var query in new[]{"?file=other","?file=setup&file=portable","?file=setup&mirror=other",
            "?file=portable&mirror=github&url=elsewhere","?file=portable&code=x","?file=setup%26mirror=github"})
            Check((int)(await web.GetAsync("/hs/download"+query,ct)).StatusCode==403,"reject invalid parameters");
        Check((int)(await web.GetAsync("/hs/play",ct)).StatusCode==401,"public downloads keep private game access");
        Console.WriteLine("PASS portable, installer and ZIP links, both mirrors, exact targets, no auth forwarding");
    }
    finally { await currentApp.StopAsync(); }
}
finally
{
    stop.Cancel();
    await runner;
    dir.Delete(true);
}
