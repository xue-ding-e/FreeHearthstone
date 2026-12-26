// Pure rules of the linked-board rejoin/end-route fixes (plugin/NativeLinkedRejoin.cs). No client needed.
internal static class LinkedRejoinTests
{
    private static void Check(bool value, string message) { if (!value) throw new Exception("linked rejoin: " + message); }
    internal static void Run()
    {
        // A fresh signed stream: sequence 1, not finished, carries PowerHistory. A mid-match rebuild
        // from the opening carries history alone; a version 0 mulligan opening keeps its choice prompt.
        Check(NativeLinkedRejoin.AcceptableOpening(1, false, 0, true, true), "mulligan opening accepted");
        Check(NativeLinkedRejoin.AcceptableOpening(1, false, 7, true, false), "mid-match replay opening accepted");
        Check(!NativeLinkedRejoin.AcceptableOpening(2, false, 7, true, true), "a stream that does not restart at sequence 1 is not an opening");
        Check(!NativeLinkedRejoin.AcceptableOpening(1, true, 9, true, false), "a finished frame is not an opening");
        Check(!NativeLinkedRejoin.AcceptableOpening(1, false, 0, true, false), "a version 0 opening without its mulligan prompt is refused");
        Check(!NativeLinkedRejoin.AcceptableOpening(1, false, 3, false, true), "an opening without PowerHistory is refused");

        // A re-served match (reconnect / explicit re-attach) starts a new binding at sequence 1:
        // that is a resumable restart. Anything else discontinuous is still a corrupt gap.
        Check(NativeLinkedRejoin.StreamRestart(1, true, true, true), "new binding at sequence 1 restarts the stream");
        Check(!NativeLinkedRejoin.StreamRestart(2, true, true, true), "a rebinding mid-stream is a gap");
        Check(!NativeLinkedRejoin.StreamRestart(1, false, true, true), "sequence 1 on the same binding is a gap");
        Check(!NativeLinkedRejoin.StreamRestart(1, true, false, true) &&
            !NativeLinkedRejoin.StreamRestart(1, true, true, false), "restart must keep match, seat, rules and monotone version");
        foreach (var menu in new[] { "HUB", "COLLECTIONMANAGER", "TOURNAMENT", "GAME_MODE" })
            Check(NativeLinkedRejoin.SafeMenu(menu, false, false) && !NativeLinkedRejoin.SafeMenu(menu, true, false) &&
                !NativeLinkedRejoin.SafeMenu(menu, false, true), "only idle menus permit entry");
        Check(!NativeLinkedRejoin.SafeMenu("GAMEPLAY", false, false), "never replace a live match");
        var nonce = Guid.NewGuid();
        Check(NativeLinkedRejoin.CurrentPrompt(nonce, nonce, true, true) &&
            !NativeLinkedRejoin.CurrentPrompt(nonce, Guid.NewGuid(), true, true) &&
            !NativeLinkedRejoin.CurrentPrompt(nonce, nonce, false, true) &&
            !NativeLinkedRejoin.CurrentPrompt(nonce, nonce, true, false), "native prompt bound to a fresh, focused lobby");
        Check(NativeLinkedRejoin.Continuity(true, true, true, 4, 5, true), "normal frame continuity");
        Check(!NativeLinkedRejoin.Continuity(true, true, true, 4, 6, true), "sequence jump refused");
        Check(!NativeLinkedRejoin.Continuity(false, true, true, 4, 5, true), "binding change refused");
        Check(!NativeLinkedRejoin.Continuity(true, false, true, 4, 5, true), "match change refused");
        Check(!NativeLinkedRejoin.Continuity(true, true, false, 4, 5, true), "seat change refused");
        Check(!NativeLinkedRejoin.Continuity(true, true, true, 4, 5, false), "older version refused");

        // Reattach requests are throttled: a failed first F10 or repeated key press cannot spam the channel.
        Check(NativeLinkedRejoin.ShouldRequestReattach(10f, -10f), "first request allowed");
        Check(!NativeLinkedRejoin.ShouldRequestReattach(11f, 10f), "second request inside the interval throttled");
        Check(NativeLinkedRejoin.ShouldRequestReattach(12f, 10f), "next request after the interval allowed");

        // Post-result route: repair GAMEPLAY and the native GT_VS_AI adventure/game-mode routes to
        // HUB, never another menu; the ownership latch stays active for the bounded return window.
        Check(NativeLinkedRejoin.RepairTarget("GAMEPLAY") && NativeLinkedRejoin.RepairTarget("ADVENTURE") &&
            NativeLinkedRejoin.RepairTarget("GAME_MODE"), "repairable routes");
        Check(!NativeLinkedRejoin.RepairTarget("HUB") && !NativeLinkedRejoin.RepairTarget("TOURNAMENT") &&
            !NativeLinkedRejoin.RepairTarget("COLLECTIONMANAGER"), "other menus are never navigated away");
        Check(NativeLinkedRejoin.RouteActive(5f, 1f, 60f) && NativeLinkedRejoin.RouteActive(61f, 1f, 60f),
            "route latch active inside its window");
        Check(!NativeLinkedRejoin.RouteActive(62f, 1f, 60f) && !NativeLinkedRejoin.RouteActive(0.5f, 1f, 60f),
            "route latch ends after its window or before it started");
        Pins();
    }

    // Source-text pins for the plugin pieces that only a real Unity client can execute: the F11
    // rejoin key, the reattach request, and the host-mode end-screen ownership/route repair must
    // stay wired exactly as tested above. These fail on a missing/renamed hook before a real game.
    private static void Pins()
    {
        string root = RepoRoot.Find("plugin/NativeLinkedRejoin.cs") ?? throw new InvalidOperationException("repository root not found");
        string Read(string name) => File.ReadAllText(Path.Combine(root, "plugin", name));
        string seat = Read("NativeLinkedSeat.cs"), runModes = Read("NativeRunModes.cs"), result = Read("NativeLinkedResult.cs"),
            board = Read("NativeLinkedBoard.cs"), lobby = Read("NativeChallengeLobby.cs");
        void Has(string source, string needle, string why) { if (!source.Contains(needle, StringComparison.Ordinal)) throw new Exception("linked rejoin pin: " + why); }
        Has(seat, "KeyCode.F11", "F11 is the in-game rejoin/resync key");
        Has(seat, "ClientBridge.PollLinkedBoard(directory, rejoinKey)", "F11 reaches the linked board poll");
        Has(board, "NativeLinkedRejoin.AcceptableOpening(", "entry accepts a replayed mid-match opening");
        Has(board, "NativeLinkedRejoin.StreamRestart(", "a re-served stream restarts instead of leaving a gap");
        Has(board, "NativeLinkedRejoin.Continuity(", "ordinary frames still require strict continuity");
        Has(board, "SeatChannel.RequestBoardReattach(", "F10/F11/leave ask the companion to re-serve the board");
        Has(board, "DisarmLinkedEndScreen();", "terminal linked results keep the native end screen disarmed");
        Has(board, "scene.GetMode() != SceneMgr.Mode.HUB", "leaving the board returns to HUB from any non-HUB scene");
        Has(result, "internal static bool LinkedEndOwned => LinkedBoardActive || linkedRouteOwned;", "end ownership latches past board release");
        Has(result, "linkedRouteOwned = true;", "the result route takes end ownership");
        Has(result, "if (screen.m_hitbox != null && screen.m_hitbox.gameObject.activeSelf)", "native continue hitbox is disarmed");
        Has(result, "m_continueText", "native continue text is disarmed");
        Has(result, "NativeLinkedRejoin.RouteActive(now, routeStarted)", "route ownership is bounded");
        Has(result, "NativeLinkedRejoin.RepairTarget(mode)", "stray GAMEPLAY/ADVENTURE/GAME_MODE is repaired to HUB");
        Has(result, "NativeUIProbe.LeaveStuckScene(scene.GetMode(), SceneMgr.Mode.HUB)", "route repair goes back to HUB");
        Has(runModes, "return ClientBridge.LinkedEndOwned;", "RunModes end-screen hooks use the route latch, not only the active board");
        Has(runModes, "ClientBridge.LinkedEndScreenShown(__instance);", "linked end screen is disarmed when shown");
        Has(lobby, "internal static bool BoardExpected(string directory)", "failed F10/F11 distinguishes syncing from no match");
    }
}
