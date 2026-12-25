using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Server.Rules;

try
{
    RulesetCatalog.UseLocalClassicCache();
    if (args is ["--help"])
    {
        Console.WriteLine("""
            SoloStone.Server.Host [--bind IP] [--port PORT] [--data DIR] [--reconnect SECONDS]
                                  [--policy FILE] [--rulesets ID,ID]
            SoloStone.Server.Host --verify MATCH.jsonl [--receipts PUBLIC.jsonl]
            SoloStone.Server.Host --standings DIR
            SoloStone.Server.Host --check-competition FILE
            SoloStone.Server.Host --check-format FILE
            Default: loopback port 17890. Use a private LAN only for trusted local testing.
            """);
        return 0;
    }
    if (args is ["--check-competition" or "--check-format",var filename])
    {
        var info=new FileInfo(filename);
        if (info.Length is <2 or >65536 || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("invalid_config_file");
        byte[] bytes=File.ReadAllBytes(filename);
        if (args[0]=="--check-competition")
        {
            var plan=CompetitionCatalog.Parse(bytes);
            Console.WriteLine($"VALID competition revision={plan.Revision} enabled={plan.AllowRoomProfiles} profiles={plan.Presets.Length}");
        }
        else
        {
            var plan=SoloStone.Server.Core.Competition.FormatFile.Read(bytes);
            Console.WriteLine($"VALID format id={plan.Id} revision={plan.Revision} games={plan.Series.RegulationGames} phases={plan.Draft.Length}");
        }
        return 0;
    }
    if (args is ["--verify", _] or ["--verify", _, "--receipts", _])
    {
        var replay = MatchJournal.Verify(args[1], new RulesetCatalog());
        if (args.Length == 4) Console.WriteLine($"RECEIPTS VERIFIED count={ReceiptVerifier.Compare(replay, args[3])}");
        var final = replay.BuildSnapshot(1);
        Console.WriteLine($"VERIFIED {replay.MatchId} version={final.Version} winner={final.WinnerSeat} " +
            $"receipts={replay.CompletedOpenings().Count} public_hash={final.PublicHash}");
        return 0;
    }
    if (args is ["--standings", var path])
    {
        foreach (var rank in new MatchJournal(path).Standings()) Console.WriteLine(rank);
        return 0;
    }
    var options = ServerOptions.Parse(args);
    using var server = new GameServer(options);
    using var shutdown = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; shutdown.Cancel(); };
    var address = server.Start();
    Console.WriteLine($"READY {address} engine=SabberStone protocol={SoloStone.Server.Protocol.ProtocolConstants.CurrentVersion}");
    Console.WriteLine("Rulesets: " + string.Join(", ", server.Rulesets));
    Console.WriteLine("Private journals: " + options.DataDirectory);
    await server.RunAsync(shutdown.Token);
    return 0;
}
catch (Exception e) when (e is not OutOfMemoryException)
{
    Console.Error.WriteLine("Match Lab: " + e.Message);
    return 1;
}
