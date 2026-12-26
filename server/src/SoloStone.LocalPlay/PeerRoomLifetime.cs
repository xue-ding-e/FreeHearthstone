using SoloStone.Server.Host;

namespace SoloStone.LocalPlay;

// The room has no player identity, UI or seat. Only the launcher owns these private pipes.
// Each lease represents an independently verified, live game instance. A closed pipe does
// not interrupt a game in progress, but can never authorize a replacement game.
internal static class PeerRoomLifetime
{
    internal static async Task Serve(GameServer server, PeerAdmission admission,
        Func<string, CancellationToken?> bind, TextReader input, TextWriter reply,
        TimeSpan grace, CancellationToken stop)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Task? serving = null;
        // Console.ReadLine can block synchronously on Windows even when called via ReadLineAsync.
        Task<string?> Read() => Task.Run(input.ReadLine);
        try
        {
            var line = Read();
            if (await Task.WhenAny(line, Task.Delay(TimeSpan.FromSeconds(15), stop)) != line ||
                await line is not { } first || bind(first) is not { IsCancellationRequested: false } game) return;
            server.Start();
            serving = server.RunAsync(lifetime.Token);
            while (!stop.IsCancellationRequested && !serving.IsCompleted)
            {
                // Only the parent receives the local capability. Never echo it to the game,
                // the Rune process, the clipboard or any diagnostic stream.
                await reply.WriteLineAsync("ready\t" + admission.Local.Share() + "\t" + admission.Guest.Share());
                await reply.FlushAsync();
                line = Read();
                using var watch = CancellationTokenSource.CreateLinkedTokenSource(game, stop);
                var exited = Task.Delay(Timeout.Infinite, watch.Token);
                var winner = await Task.WhenAny(line, exited, serving);
                if (winner == serving || stop.IsCancellationRequested) return;
                if (winner == exited)
                {
                    // No lobby or unaccepted invitation survives a game exit. Keep the same
                    // authority, turn, timers and signed history only for a two-seat match.
                    if (!server.ActiveRooms.Any(r => r.B != null && !r.Practice)) return;
                    server.Configure(server.Policy, false);
                    if (await Task.WhenAny(line, serving, Task.Delay(grace, stop)) != line) return;
                }
                if (await line is not { } command)
                {
                    // Desktop closed first. The original game can finish without the launcher.
                    await Task.WhenAny(exited, serving);
                    return;
                }
                if (stop.IsCancellationRequested || command == "close") return;
                if (bind(command) is not { IsCancellationRequested: false } next) return;
                game = next;
                if (!server.Accepting) server.Configure(server.Policy, true);
            }
        }
        finally
        {
            lifetime.Cancel();
            if (serving != null) await serving;
        }
    }
}
