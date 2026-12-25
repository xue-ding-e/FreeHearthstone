using System.Diagnostics;
using SoloStone.Diagnostics;

namespace SoloStone.MatchLab;

// Only --linked takes this path. A normal platform program has its own lifetime.
internal static class GamePresence
{
    private static LinkedGame? owner;
    private static CancellationTokenRegistration onExit;
    private static System.Threading.Timer? shutdownLimit;
    internal static CancellationToken Ending { get; private set; }
    internal static string? BoardRoot { get; private set; }

    internal static bool Attach(bool secure)
    {
        if (secure && Environment.GetEnvironmentVariable(BoardPaths.LocationVariable) == "1")
        {
            BoardPaths.Check(false);
            BoardRoot = BoardPaths.Root;
        }
        var mods = Path.GetFullPath(Path.Combine(SeatLink.Folder, "..", ".."));
        // A private-kit launch may start the helper before the game. Keep it offline until
        // that copy has a current owner. The invited build always requires an explicit handoff.
        if (secure || Environment.GetEnvironmentVariable(LinkedGame.RunVariable) != null)
            owner = LinkedGame.Inherit(mods);
        else
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < TimeSpan.FromMinutes(2))
            {
                Guid run = LinkedGame.CurrentRun(Path.Combine(mods, "reports"));
                if (run != Guid.Empty) owner = LinkedGame.Open(mods, run, 0);
                if (owner != null) break;
                Thread.Sleep(250);
            }
        }
        if (owner == null)
        {
            BoardLog.Current?.Record(BoardEvent.GameNotRunning);
            return false;
        }
        Ending = owner.Ended;
        onExit = Ending.Register(() =>
        {
            // UI callbacks first close forms and dispose any local lease. A hung modal or UI
            // thread must never keep this companion's socket or file handle alive indefinitely.
            shutdownLimit = new System.Threading.Timer(_ => Environment.Exit(0), null, 1800, Timeout.Infinite);
            BoardLog.Current?.Record(BoardEvent.GameExited);
        });
        BoardLog.Current?.Record(BoardEvent.LiveReady);
        return !Ending.IsCancellationRequested;
    }

    internal static void Follow(Form form)
    {
        var token = Ending;
        if (!token.CanBeCanceled) return;
        // Shown guarantees a WinForms handle. Registration observes exits even if the game
        // died between Process.Start and displaying the first dialog.
        CancellationTokenRegistration registration = default;
        form.Shown += (_, _) =>
        {
            registration = token.Register(() =>
            {
                try
                {
                    if (!form.IsDisposed && form.IsHandleCreated)
                        form.BeginInvoke((Action)(() => { if (!form.IsDisposed) form.Close(); }));
                }
                catch (InvalidOperationException) { }
            });
        };
        form.Disposed += (_, _) => registration.Dispose();
    }

    internal static void Release()
    {
        onExit.Dispose();
        owner?.Dispose();
        owner = null;
        BoardRoot = null;
        shutdownLimit?.Dispose();
        shutdownLimit = null;
    }
}
