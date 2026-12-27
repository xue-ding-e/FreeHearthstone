using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SoloStone.Server.Protocol;

internal static class AccountChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("gateway accounts: " + label);
    }

    internal static async Task Run(string root, int port, string domain, IPEndPoint realm, IReadOnlyList<string> rulesets,
        string ticketFile, string ticket, CancellationToken cancel)
    {
        string settings = Path.Combine(root, "auth-settings.json");
        string accounts = Path.Combine(root, "accounts.v1.json");
        string appFile = Path.Combine(root, "SoloStone-Play.exe");
        string name = "local." + Guid.NewGuid().ToString("N")[..8];
        string phrase = "用户 甲:" + Convert.ToHexString(RandomNumberGenerator.GetBytes(18)) + " 龙🐉 ";
        string key = GatewayAccount.Authorization(name, phrase);
        Check(GatewayAccount.TryRead(key, out var decodedName, out var decodedPhrase) &&
            decodedName == name && decodedPhrase == phrase, "UTF-8 credentials including spaces and colon");
        Check(!GatewayAccount.ValidName("a:b") && !GatewayAccount.ValidName("a\n") &&
            !GatewayAccount.ValidName(new string('a',65)) && !GatewayAccount.ValidPassphrase(phrase+"\r") &&
            !GatewayAccount.ValidPassphrase(new string('a',14)) && !GatewayAccount.ValidPassphrase(new string('a',129)),
            "credential limits");
        foreach (string invalid in new[]{"Basic !","Bearer data",key + ",x", key + " ",
            "Basic " + Convert.ToBase64String([65,58,255,254])})
            Check(!GatewayAccount.TryRead(invalid,out _,out _), "malformed authorization");
        string mode = "account_password";
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] digest = Rfc2898DeriveBytes.Pbkdf2(phrase, salt, 600_000, HashAlgorithmName.SHA256, 32);
        object Row(string username, bool enabled = true, int iterations = 600_000, byte[]? separateSalt = null) =>
            new { username, salt = separateSalt ?? salt, hash = digest, iterations, enabled };
        object config = new { mode, accounts_file = accounts };
        void Configure(object auth, bool withTicket = false, bool published = false)
        {
            File.WriteAllText(settings, JsonSerializer.Serialize(new
            {
                host = domain, port, realm_address = realm.Address.ToString(), realm_port = realm.Port,
                player_file = appFile, player_digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(appFile))),
                ticket_file = withTicket ? ticketFile : null, auth,
                release_tag = published ? "platform-v0.9.0-preview.20" : null,
                release_digest = published ? new string('a',64) : null
            }));
        }

        void Save(params object[] rows)
        {
            File.WriteAllText(accounts, JsonSerializer.Serialize(new { schema=1, algorithm="pbkdf2-sha256", accounts=rows }));
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(accounts,UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        async Task RefuseConfig()
        {
            try { await using var invalid = PlayerGateway.Create(settings); }
            catch (Exception e) when (e is InvalidDataException or JsonException) { return; }
            throw new InvalidOperationException("invalid authentication settings accepted");
        }

        Configure(new { mode="unknown" },true);
        await RefuseConfig();
        Configure(new { mode="disabled", accounts_file=accounts },true);
        await RefuseConfig();
        Configure(new { mode="disabled" });
        await RefuseConfig();
        Configure(config);
        await RefuseConfig();
        Save();
        await RefuseConfig();
        Save(Row(name),Row(name,separateSalt:RandomNumberGenerator.GetBytes(16)));
        await RefuseConfig();
        Save(Row(name),Row("other"));
        await RefuseConfig();
        Save(Row(name,iterations:1));
        await RefuseConfig();
        Save(Row(name,separateSalt:new byte[4]));
        await RefuseConfig();
        Save(new { username=name, passphrase="not-accepted" });
        await RefuseConfig();
        Save(Row(name),Row("locked",false,separateSalt:RandomNumberGenerator.GetBytes(16)));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(accounts,UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
            await RefuseConfig();
            File.SetUnixFileMode(accounts,UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        HttpClient Client()
        {
            var client = new HttpClient(new HttpClientHandler { UseCookies=false, AllowAutoRedirect=false, UseProxy=false })
                { BaseAddress=new($"http://127.0.0.1:{port}") };
            client.DefaultRequestHeaders.Host = domain;
            client.DefaultRequestHeaders.Add("X-Forwarded-Proto","https");
            client.DefaultRequestHeaders.Add("X-Hou-Client","127.0.0.1");
            return client;
        }

        async Task Ping(string header, string value)
        {
            using var ws = new ClientWebSocket();
            ws.Options.Proxy = null;
            ws.Options.SetRequestHeader("Host", domain);
            ws.Options.SetRequestHeader("X-Forwarded-Proto","https");
            ws.Options.SetRequestHeader("X-Hou-Client","127.0.0.1");
            ws.Options.SetRequestHeader(header,value);
            ws.Options.AddSubProtocol(WebSocketMatchTransport.Subprotocol);
            await ws.ConnectAsync(new($"ws://127.0.0.1:{port}/hs/play"),cancel);
            await using var match = await MatchClient.NegotiateAsync(WebSocketMatchTransport.FromAcceptedSocket(ws),
                "auth-local",rulesets,cancel);
            await match.SendAsync(ProtocolMessageTypes.Ping, new { },cancel);
            Check((await match.ReadAsync(cancel)).Type==ProtocolMessageTypes.Pong,"account handshake");
        }

        await using (var app = PlayerGateway.Create(settings))
        {
            await app.StartAsync(cancel);
            try
            {
                using var web = Client();
                string html = await web.GetStringAsync("/hs/",cancel);
                Check(html.Contains("name=\"account\"") && html.Contains("name=\"passphrase\"") &&
                    !html.Contains("name=\"code\"") && !html.Contains(name),"private form");
                async Task Login(string user, string value, int expected)
                {
                    using var reply = await web.PostAsync("/hs/access", new FormUrlEncodedContent(new Dictionary<string,string>
                        { ["account"]=user, ["passphrase"]=value }),cancel);
                    string body=await reply.Content.ReadAsStringAsync(cancel);
                    Check((int)reply.StatusCode==expected && reply.Headers.Contains("Set-Cookie")==(expected==302) &&
                        !body.Contains(value) && !body.Contains(name) && !body.Contains(phrase), "account form and redaction");
                    if (expected==401) Check(body.Contains("账号或密码未通过"), "generic failure");
                }
                await Login(name,phrase+"x",401);
                await Login("missing",phrase,401);
                await Login("locked",phrase,401);
                await Login(name,phrase,302);
                using var old = await web.PostAsync("/hs/access",
                    new FormUrlEncodedContent(new Dictionary<string,string> { ["code"]=ticket }),cancel);
                Check(old.StatusCode==HttpStatusCode.Unauthorized,"code-only form on account gateway");
                web.DefaultRequestHeaders.Add(WebSocketMatchTransport.TicketHeader,ticket);
                Check((await web.GetAsync("/hs/play",cancel)).StatusCode==HttpStatusCode.Unauthorized,"ticket-only rejected");
                web.DefaultRequestHeaders.Add("Authorization",key);
                Check((await web.GetAsync("/hs/play",cancel)).StatusCode==HttpStatusCode.Unauthorized,"mixed credentials");
                web.DefaultRequestHeaders.Remove(WebSocketMatchTransport.TicketHeader);
                await Ping("Authorization",key);
                for(int i=0;i<8;i++) await Login("rate",phrase,401);
                await Login("rate",phrase,429);
                await Login(name,phrase,302);
            }
            finally { await app.StopAsync(); }
        }
        Configure(config,true,true);
        await using (var app = PlayerGateway.Create(settings))
        {
            await app.StartAsync(cancel);
            try
            {
                using var web=Client();
                Check((await web.GetStringAsync("/hs/",cancel)).Contains("FreeHearthstone"),"public page stays open");
                web.DefaultRequestHeaders.Add(WebSocketMatchTransport.TicketHeader,ticket);
                Check((await web.GetAsync("/hs/play",cancel)).StatusCode==HttpStatusCode.Unauthorized,"no ticket fallback");
                await Ping("Authorization",key);
            }
            finally { await app.StopAsync(); }
        }
        Configure(new { mode="disabled" },true);
        await using (var app = PlayerGateway.Create(settings))
        {
            await app.StartAsync(cancel);
            try
            {
                using var web=Client();
                string html=await web.GetStringAsync("/hs/",cancel);
                Check(!html.Contains("name=\"account\"") && html.Contains("name=\"code\""),"default form changed");
                web.DefaultRequestHeaders.Add("Authorization",key);
                Check((await web.GetAsync("/hs/play",cancel)).StatusCode==HttpStatusCode.Unauthorized,"accounts not disabled");
                await Ping(WebSocketMatchTransport.TicketHeader,ticket);
            }
            finally { await app.StopAsync(); }
        }
        Console.WriteLine("PASS opt-in gateway accounts, disabled default, exclusive modes, validation, throttle and WebSocket negotiation");
    }
}
