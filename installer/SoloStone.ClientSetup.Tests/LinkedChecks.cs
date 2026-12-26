using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.Json;
using SoloStone.ClientSetup;
using SoloStone.Diagnostics;
using SoloStone.MatchLink;

internal static class LinkedChecks
{
    private static void Require(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException(problem);
    }

    internal static async Task Run(string parent)
    {
        var root = Directory.CreateDirectory(Path.Combine(parent, "diagnostic")).FullName;
        var reports = Directory.CreateDirectory(Path.Combine(root, "reports")).FullName;
        var lobby = new LobbyFrame(Guid.NewGuid(), "self", "标准普通", "selected", ["test"], "", false, true, true);
        SeatChannel.PublishLobby(reports, lobby);
        var ordinary = SeatChannel.ReadLobby(reports);
        Require(ordinary.Page == LobbyPage.Legacy &&
            SeatChannel.AcceptsLobby(ordinary, new(ordinary.Nonce,LobbyIntent.Invite,0,"")) &&
            !SeatChannel.AcceptsLobby(ordinary, new(ordinary.Nonce,LobbyIntent.ChangeFormat,1,"")),
            "desktop lobby shape changed");
        var linked = lobby with { Page=LobbyPage.Friends, Formats=15, Nonce=Guid.NewGuid() };
        SeatChannel.PublishLobby(reports,linked);
        var online=SeatChannel.ReadLobby(reports);
        for(int i=0;i<GameFormats.Count;i++)
        {
            SeatChannel.SendLobby(reports,online,LobbyIntent.ChangeFormat,i);
            Require(SeatChannel.ReadLobbyInput(reports)==new LobbyInput(online.Nonce,LobbyIntent.ChangeFormat,i,""),
                "format selection not round-tripped");
        }
        Require(!SeatChannel.AcceptsLobby(online,new(online.Nonce,LobbyIntent.Invite,0,"")) &&
            SeatChannel.AcceptsLobby(online with {DeckSelected=true},new(online.Nonce,LobbyIntent.Invite,0,"")) &&
            !SeatChannel.AcceptsLobby(online with {Invitation="pending"},new(online.Nonce,LobbyIntent.ChangeFormat,1,"")) &&
            !SeatChannel.AcceptsLobby(online with {Formats=3},new(online.Nonce,LobbyIntent.ChangeFormat,2,"")) &&
            !SeatChannel.AcceptsLobby(online,new(online.Nonce,LobbyIntent.ChangeFormat,-1,"")) &&
            !SeatChannel.AcceptsLobby(online,new(ordinary.Nonce,LobbyIntent.ChangeFormat,1,"")) &&
            !SeatChannel.AcceptsLobby(online,new(online.Nonce,LobbyIntent.ChangeFormat,4,"")) &&
            !SeatChannel.AcceptsLobby(online,new(online.Nonce,LobbyIntent.ChangeFormat,2,"unexpected")),
            "invitation or format checks failed");
        var complete=online with {Page=LobbyPage.Finished,CanUseDeck=false,Targets=[],Formats=0};
        var queued=online with { Page=LobbyPage.Queued, CanUseDeck=false, Targets=[], Formats=0, Nonce=Guid.NewGuid() };
        var choice=online with { DeckSelected=true, SelectedBy=online.Nonce, CanQueue=true, Nonce=Guid.NewGuid() };
        SeatChannel.PublishLobby(reports, choice);
        var withReceipt=SeatChannel.ReadLobby(reports);
        var join = new LobbyInput(withReceipt.Nonce, LobbyIntent.JoinQueue, -1, "");
        Require(withReceipt.SelectedBy==online.Nonce && withReceipt.CanQueue &&
            SeatChannel.AcceptsLobby(withReceipt,join) &&
            !SeatChannel.AcceptsLobby(withReceipt with { SelectedBy=Guid.Empty },join) &&
            !SeatChannel.AcceptsLobby(withReceipt with { CanQueue=false },join) &&
            !SeatChannel.AcceptsLobby(withReceipt with { Invitation="changed" },join) &&
            !SeatChannel.AcceptsLobby(withReceipt with { Nonce=Guid.NewGuid() },join) &&
            !SeatChannel.AcceptsLobby(withReceipt,join with { Code="unexpected" }) &&
            !SeatChannel.AcceptsLobby(withReceipt,join with { Index=0 }), "queue requires a current in-game deck receipt and default rules");
        SeatChannel.SendLobby(reports,withReceipt,LobbyIntent.JoinQueue);
        Require(SeatChannel.ReadLobbyInput(reports)==join, "in-game queue request round trip");
        SeatChannel.PublishLobby(reports,queued);
        var waiting=SeatChannel.ReadLobby(reports);
        var leave = new LobbyInput(waiting.Nonce,LobbyIntent.LeaveQueue,-1,"");
        Require(SeatChannel.AcceptsLobby(waiting,leave) && !SeatChannel.AcceptsLobby(waiting,join with {Nonce=waiting.Nonce}) &&
            !SeatChannel.AcceptsLobby(waiting with {Ready=false},leave) && !SeatChannel.AcceptsLobby(online, leave with {Nonce=online.Nonce}),
            "queue cancellation is valid only for a live waiting player");
        SeatChannel.SendLobby(reports,waiting,LobbyIntent.LeaveQueue);
        Require(SeatChannel.ReadLobbyInput(reports)==leave, "in-game queue cancellation round trip");
        var matched=choice with { CanQueue=false, Matched=true, Incoming=true, Invitation="paired", Nonce=Guid.NewGuid() };
        SeatChannel.PublishLobby(reports,matched);
        var assigned=SeatChannel.ReadLobby(reports);
        Require(assigned.Matched && assigned.SelectedBy==choice.SelectedBy &&
            SeatChannel.AcceptsLobby(assigned,new(assigned.Nonce,LobbyIntent.Accept,-1,"")) &&
            !SeatChannel.AcceptsLobby(assigned,leave) && !SeatChannel.AcceptsLobby(assigned,join with {Nonce=assigned.Nonce}),
            "matched seat requires a fresh confirmation");
        Require(SeatChannel.AcceptsLobby(complete,new(online.Nonce,LobbyIntent.Refresh,-1,"")) &&
            !SeatChannel.AcceptsLobby(complete,new(online.Nonce,LobbyIntent.ChangeFormat,0,"")),"completed match state");
        Console.WriteLine("PASS legacy platform, in-game formats, explicit deck, pending offers and stale-input rejection");
        var log = new BoardLog(root, root, false);
        Require(BoardPrep.RunningDecision(1,0,0,true,true,false,true,true)==0, "reuse only a verified matching session");
        Require(BoardPrep.RunningDecision(1,0,0,true,false,false,true,true)==203, "unverified game must not attach");
        Require(BoardPrep.RunningDecision(1,0,0,true,true,true,true,true)==208, "update must stop before changing a live copy");
        Require(BoardPrep.RunningDecision(1,0,0,true,true,false,false,true)==209, "no stale startup markers");
        Require(BoardPrep.RunningDecision(1,0,0,true,true,false,true,false)==209, "no reattachment without the matching launcher");
        Require(BoardPrep.RunningDecision(1,0,1,true,true,false,true,true)==204, "an existing helper cannot be duplicated");
        Require(BoardPrep.RunningDecision(1,1,0,true,true,false,true,true)==203, "cannot attach during original game update");
        Require(BoardPrep.RunningDecision(2,0,0,true,true,false,true,true)==203, "ambiguous instances refused");
        string run = Guid.NewGuid().ToString("D");
        string other = Guid.NewGuid().ToString("D");
        void Marker(string name, string content) => File.WriteAllText(Path.Combine(reports, name + ".txt"), content);
        Marker("startup-stage", run + "\nchecking client bindings");
        Marker("client-check", "schema=1\nrunId=" + run + "\nstate=held\ncheck=bindings\n");
        Marker("plugin-loaded", other + "\nold");
        Marker("linked-game", other + "\n123");
        Require(!LinkedGame.Ready(reports, Guid.Parse(run), out _) && !LinkedGame.Ready(reports, Guid.Parse(other), out _),
            "old ready markers admitted");
        var blocked = new StartupEvidence(reports);
        Require(blocked.Held && !blocked.Loaded && StartupEvidence.Stop(blocked).Code == 242, "binding stop not classified");
        Marker("client-check", "schema=1\nrunId=" + run + "\nstate=released\ncheck=cards\n");
        Marker("plugin-loaded", run + "\nfixture");
        Require(!LinkedGame.Ready(reports, Guid.Parse(run), out _), "foreign owner accepted");
        Marker("linked-game", run + "\n123");
        Require(LinkedGame.Ready(reports, Guid.Parse(run), out int pid) && pid == 123, "fresh owner missing");
        Marker("linked-game", run + "\n-1");
        Require(!LinkedGame.Ready(reports, Guid.Parse(run), out _), "invalid pid");
        Console.WriteLine("PASS matching run, held/failed stages, stale and malformed process ownership");
        foreach (bool failed in new[] { false, true })
        {
            var app = Environment.ProcessPath ?? throw new Exception("no process path");
            var options = new ProcessStartInfo(app)
            {
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true
            };
            if (Path.GetFileNameWithoutExtension(app).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                options.ArgumentList.Add(typeof(LinkedChecks).Assembly.Location);
            options.ArgumentList.Add("--lifetime-fixture");
            using var child = Process.Start(options)!;
            try
            {
                Require(await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15)) == "READY", "test child not ready");
                long birth = child.StartTime.ToUniversalTime().Ticks;
                Require(LinkedGame.Observe(child.Id, app + ".not-ours", Guid.Parse(run), 0, birth) == null &&
                    LinkedGame.Observe(child.Id, app, Guid.Parse(run), 0, birth + 1) == null &&
                    LinkedGame.Observe(child.Id, app, Guid.Parse(run), birth + 1, 0) == null,
                    "wrong executable, recycled pid or stale process admitted");
                using var owner = LinkedGame.Observe(child.Id, app, Guid.Parse(run), 0, birth)
                    ?? throw new InvalidOperationException("unable to observe fixture");
                using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(owner.Ended);
                var disconnect = Task.Delay(Timeout.Infinite, shutdown.Token);
                var elapsed = Stopwatch.StartNew();
                child.StandardInput.WriteLine(failed ? "exit-error" : "exit");
                child.StandardInput.Flush();
                await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                try { await disconnect.WaitAsync(TimeSpan.FromSeconds(3)); }
                catch (OperationCanceledException) { }
                Require(owner.Ended.IsCancellationRequested && disconnect.IsCanceled && child.ExitCode == (failed ? 42 : 0),
                    "game lifetime did not cancel active work");
                Console.WriteLine("PASS disposable owner exit " + child.ExitCode + ", cancellation observed in " + elapsed.ElapsedMilliseconds + " ms");
            }
            finally { child.StandardInput.Close(); }
        }

        var mods = Path.Combine(root, "SoloStoneMods");
        var client = Directory.CreateDirectory(Path.Combine(mods, "client")).FullName;
        string markerId = Guid.NewGuid().ToString("N");
        string markerPath = Path.Combine(client, ".solostone-client");
        File.WriteAllText(markerPath, markerId);
        string sampleName = "BepInEx/core/MonoMod.Utils.dll";
        string wanted = new string('A', 64);
        var payload = new {schema=1,files=new Dictionary<string,string> { [sampleName] = wanted }};
        void WriteRecord(string path) => File.WriteAllText(Path.Combine(mods,"install.json"),
            JsonSerializer.Serialize(new {schema=2,sandbox="SoloStoneMods",installId=markerId,
                root=mods,clientPath=path,clientVersion="37.2.0",releaseVersion="0.9.0-preview.7",payload}));
        WriteRecord(client);
        BoardPrep.CheckIdentity(mods, log);
        WriteRecord(Path.Combine(root, "not-the-client"));
        try { BoardPrep.CheckIdentity(mods, log); throw new Exception("wrong client location accepted"); }
        catch (BootFailure e) when (e.Code == 250) { }
        WriteRecord(client);
        File.WriteAllText(markerPath, Guid.NewGuid().ToString("N"));
        try { BoardPrep.CheckIdentity(mods, log); throw new Exception("foreign marker accepted"); }
        catch (BootFailure e) when (e.Code == 250) { }
        File.WriteAllText(markerPath,markerId);
        Console.WriteLine("PASS sandbox path and installation marker mismatch classified; no repairs to user data");

        string sample = Path.Combine(client, sampleName.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(sample)!);
        File.Copy(typeof(LinkedChecks).Assembly.Location, sample);
        const string secret = "private-not-for-report-7826";
        Directory.CreateDirectory(Path.Combine(mods,"reports"));
        File.WriteAllText(Path.Combine(mods,"reports","Unity.log"),
            "CLIENT_CHECK bindings rows=4719 missing=0\nOffline probe initialization failed: HarmonyLib.HarmonyException: " +
            "System.ExecutionEngineException: String conversion error: Illegal byte sequence\n" +
            " at MonoMod.Utils.MMReflectionImporter.ImportReference (secret=" + secret + ") at " + mods + "\n" +
            " at System.Reflection.Assembly.GetName (private)\n");
        using var runtime = new MemoryStream();
        using (var z = new ZipArchive(runtime, ZipArchiveMode.Create,true))
        {
            using var output = z.CreateEntry("app/payload.json").Open();
            JsonSerializer.Serialize(output, payload);
        }
        runtime.Position = 0;
        using var reference = typeof(LinkedChecks).Assembly.GetManifestResourceStream("tested-client.json")!;
        var previous = new BoardLog(root, root, false);
        previous.Record(BoardEvent.IdentityOnline);
        File.AppendAllText(previous.Location!, secret + "\n");
        var runningPlayer = new BoardLog(root, root, true, log.Session);
        runningPlayer.Record(BoardEvent.ResultPublished);
        runningPlayer.Record(BoardEvent.ResultAcknowledged);
        File.AppendAllText(runningPlayer.Location!, secret + "\n");
        var pack = new SupportPack(log, runtime, reference,null,mods,mods);
        Require(pack.Samples.Count==1 && pack.Samples[0].Name==sampleName, "wrong DLL sample recommendation");
        string plain = Path.Combine(root, "no-samples.zip");
        pack.Export(plain,[]);
        using (var view = ZipFile.OpenRead(plain))
        {
            Require(view.Entries.Count==4 && view.Entries.All(e=>!e.FullName.EndsWith(".dll")), "DLL included by default");
            string contents = string.Join("\n", view.Entries.Select(e=>{
                using var text = new StreamReader(e.Open());return text.ReadToEnd();
            }));
            Require(contents.Contains("MISMATCH") && contents.Contains("MonoPathEncoding") &&
                contents.Contains("System.Reflection.Assembly.GetName()") && contents.Contains("IdentityOnline") &&
                contents.Contains("ResultPublished") && contents.Contains("ResultAcknowledged") &&
                !contents.Contains(secret) && !contents.Contains(mods) && !contents.Contains(markerId),
                "stack, metadata or previous-session redaction");
        }
        if (OperatingSystem.IsWindows())
        {
            string withSamples = Path.Combine(root, "selected.zip");
            pack.Export(withSamples,pack.Samples);
            using var combined = ZipFile.OpenRead(withSamples);
            Require(combined.Entries.Count==5 && combined.GetEntry("samples/CURRENT/"+sampleName)!=null, "selected sample missing");
            File.AppendAllText(sample,"changed");
            string stale=Path.Combine(root,"stale.zip");
            try {pack.Export(stale,pack.Samples);throw new Exception("stale DLL exported");}
            catch(InvalidDataException){}
            Require(!File.Exists(stale),"partial sample left behind");
        }
        Console.WriteLine("PASS diagnostic bundle redaction, metadata-only default, opt-in single sample and source-change guard");
    }
}
