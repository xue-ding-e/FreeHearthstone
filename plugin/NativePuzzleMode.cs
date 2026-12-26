#if ENGINE_SOURCE && SOLOSTONE_PUZZLES
using System;
using System.Collections.Generic;
using SoloStone.MatchLink;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// In-game puzzle mode (plugin/Puzzles): an overlay library at Home (a Puzzles button above the bottom bar, or F12) that
// starts a community puzzle on the native board, plus the HUD with the goal, limits and Restart/Undo/Exit. A match is an
// ordinary NativeMatch configured by NativePuzzleSetup; the native client projects and plays it exactly like any other
// match. No ladder pending record, run fight, collection, shop or save progression is touched. The only client hooks are
// the end-screen handlers for a lethal finish (the client's own victory/defeat screen), which route back Home.
internal static class NativePuzzleMode
{
    internal const KeyCode Hotkey = KeyCode.F12;
    private const float EndScreenBannerWait = 8f;

    private static ManualLogSource log;
    private static string catalogDirectory;
    private static string workshopReports;
    private static Guid workshopRun, lastOffer;
    private static float nextOfferCheck;
    private static bool toolsEnabled;

    internal static void BindWorkshop(string reports, string run)
    {
        if (Guid.TryParse(run, out workshopRun))
        {
            workshopReports = reports;
            toolsEnabled = Environment.GetEnvironmentVariable("FH_OFFLINE_PUZZLES") == "1";
        }
    }

    private static void CheckWorkshop()
    {
        if (workshopRun == Guid.Empty || string.IsNullOrEmpty(workshopReports) || Time.realtimeSinceStartup < nextOfferCheck) return;
        nextOfferCheck = Time.realtimeSinceStartup + .5f;
        try
        {
            // A cold start can still be waiting for the player to choose a save.
            if (!Busy && !ClientBridge.HomeIdle() && !LibraryOpen) return;
            var bytes = PuzzleTransfer.Read(workshopReports, workshopRun, DateTime.UtcNow, ref lastOffer);
            if (bytes == null) return;
            var result = PuzzleTransfer.Result.Busy;
            if (!Busy)
            {
                try
                {
                    PuzzleCatalog.Offer(bytes);
                    NativePuzzleUI.OpenWorkshop();
                    result = PuzzleTransfer.Result.Opened;
                }
                catch (Exception e) when (e is not OutOfMemoryException) { result = PuzzleTransfer.Result.Invalid; }
            }
            PuzzleTransfer.Acknowledge(workshopReports, workshopRun, lastOffer, result);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            nextOfferCheck += 4f;
            log?.LogWarning("PUZZLE transfer unavailable " + e.GetType().Name);
        }
    }
    private static NativeMatch owner;
    private static bool openingFinished, skipSeen;
    private static string currentId;
    private static bool starting;
    private static string pendingId;
    private static List<PuzzleActionKey> pendingReplay;
    private static bool wantStart;
    private static bool wantHome;
    private static bool wantErrorHome;
    private static string errorMessage = "";
    private static EndGameScreen resultScreen, departingScreen;

    internal static bool Enabled => true;
    internal static bool OwnsMatch(NativeMatch match) => match != null && ReferenceEquals(owner, match);
    internal static bool LibraryOpen => NativePuzzleUI.IsOpen;
    internal static bool Busy => wantStart || starting || owner != null || ClientBridge.CurrentMatch != null;
    internal static NativeMatch Active => owner;
    internal static bool BoardPresented => openingFinished;
    internal static bool CanInteract => owner != null && openingFinished && TurnInput.Ready(owner);
    internal static string CurrentEntry => currentId;

    internal static void Install(Harmony harmony, ManualLogSource logger, string reports)
    {
        log = logger;
        NativePuzzleUI.Initialize(logger);
        string extra = null;
        try { if (!string.IsNullOrEmpty(reports)) extra = System.IO.Path.Combine(reports, "puzzles"); }
        catch (Exception) { extra = null; }
        catalogDirectory = extra;
        PuzzleCatalog.Refresh(extra);
        log?.LogInfo("PUZZLE catalog=" + PuzzleCatalog.All.Count + " errors=" + PuzzleCatalog.Errors.Count);
        InstallEndScreen(harmony);
        harmony.Patch(AccessTools.Method(typeof(MulliganManager), "SkipMulligan", Type.EmptyTypes),
            prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(ObserveSkip)));
    }

    private static void ObserveSkip()
    {
        if (InPuzzleMatch) skipSeen = true;
    }

    // StartAtDecision deals exact puzzle hands. There is no replacement choice
    // or answer packet to finish the client's normal versus presentation. The
    // option packet alone can already report ready with DragPlane still disabled.
    private static void FinishOpening()
    {
        if (openingFinished || owner?.Game == null || !ClientBridge.OwnsLiveMatch || !InPuzzleMatch ||
            SceneMgr.Get().IsTransitionNowOrPending() || GameState.Get() == null) return;
        var manager = MulliganManager.Get();
        var board = Board.Get();
        if (manager == null || board == null || manager.IsMulliganIntroActive() ||
            manager.IsMulliganIntroRunning() || manager.IsCustomIntroActive()) return;
        var plane = board.FindCollider("DragPlane");
        if (plane == null || InputManager.Get() == null || EndTurnButton.Get() == null) return;
        if (!skipSeen)
        {
            if (GameState.Get().GetFriendlyEntityChoices()?.ChoiceType == CHOICE_TYPE.MULLIGAN) return;
            skipSeen = true;
            log?.LogInfo("PUZZLE finishing versus presentation, plane=" + plane.enabled);
            manager.SkipMulligan();
        }
        if (!plane.enabled || GameState.Get().IsMulliganManagerActive()) return;
        openingFinished = true;
        log?.LogInfo("PUZZLE board presented");
    }

    // The client's own victory/defeat screen for a puzzle that ends the game (lethal/game_over). It has no rewards, no XP,
    // no rank and no pet framing; Continue goes Home and leaves the puzzle. Copy of the co-op end-screen isolation.
    private static void InstallEndScreen(Harmony harmony)
    {
        foreach (string handler in new[] { "ContinueButtonPress_PrevMode", "ContinueButtonPress_Common" })
            harmony.Patch(AccessTools.Method(typeof(EndGameScreen), handler), prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(EndScreenContinue)));
        harmony.Patch(AccessTools.Method(typeof(EndGameScreen), "Show"), postfix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(EndScreenShown)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameScreen), "Awake"), postfix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(EndScreenAwake)));
        foreach (var method in new[] { AccessTools.DeclaredMethod(typeof(EndGameScreen), "ShouldMakeUtilRequests"),
            AccessTools.DeclaredMethod(typeof(EndGameScreen), "ShowBmecRewards"), AccessTools.DeclaredMethod(typeof(VictoryScreen), "JustEarnedHeroReward") })
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(NoServiceResult)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameScreen), "ShowJournalGameOnlyXpGains"), prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(NoServiceStep)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(EndGameTwoScoop), "Show"), prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(BannerWithoutXp)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(NameBanner), "ShouldShowGameIconBanner"), postfix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(NoModeIconBanner)));
        harmony.Patch(AccessTools.Method(typeof(GameState), nameof(GameState.HasPetEndgame)), prefix: new HarmonyMethod(typeof(NativePuzzleMode), nameof(NoPetEndgame)));
    }

    private static bool InPuzzleMatch => OwnsMatch(ClientBridge.CurrentMatch);
    private static bool OwnsEndScreen => InPuzzleMatch && !ClientBridge.OwnsLocalPostMatch;

    private static void EndScreenAwake(EndGameScreen __instance)
    {
        if (!OwnsEndScreen || __instance == null) return;
        try
        {
            foreach (string ready in new[] { "m_netCacheReady", "m_achievesReady", "m_rewardsLoaded" })
                AccessTools.Field(typeof(EndGameScreen), ready).SetValue(__instance, true);
            foreach (string shown in new[] { "m_shouldShowRankChange", "m_shouldShowRankedCardBackProgress", "m_shouldShowRewardXpGains" })
                AccessTools.Field(typeof(EndGameScreen), shown).SetValue(__instance, false);
        }
        catch (Exception error) { log?.LogWarning("PUZZLE end screen keeps its service waits: " + error.GetBaseException().Message); }
    }

    private static bool NoServiceResult(ref bool __result)
    {
        if (!OwnsEndScreen) return true;
        __result = false;
        return false;
    }

    private static bool NoServiceStep() => !OwnsEndScreen;

    private static void BannerWithoutXp(ref bool showXPBar)
    {
        if (OwnsEndScreen) showXPBar = false;
    }

    private static void NoModeIconBanner(ref bool __result)
    {
        if (__result && OwnsEndScreen) __result = false;
    }

    private static bool NoPetEndgame(ref bool __result)
    {
        if (!OwnsEndScreen) return true;
        __result = false;
        return false;
    }

    private static void EndScreenShown(EndGameScreen __instance)
    {
        if (!InPuzzleMatch || __instance?.m_hitbox == null) return;
        resultScreen = __instance;
        float shownAt = Time.realtimeSinceStartup;
        var bannerShown = AccessTools.Field(typeof(EndGameScreen), "m_haveShownTwoScoop");
        __instance.m_hitbox.AddEventListener(UIEventType.RELEASE, _ => {
            bool banner = bannerShown == null || (bool)bannerShown.GetValue(__instance);
            if (banner || Time.realtimeSinceStartup - shownAt > EndScreenBannerWait) EndScreenContinue(__instance);
        });
        log?.LogInfo("PUZZLE end screen shown");
    }

    private static bool EndScreenContinue(EndGameScreen __instance)
    {
        if (ReferenceEquals(departingScreen, __instance)) return false;
        if (!InPuzzleMatch || !ReferenceEquals(resultScreen, __instance)) return true;
        departingScreen = __instance;
        log?.LogInfo("PUZZLE end screen continued: home");
        Exit();
        return false;
    }

    // ---- entry points from the HUD / library ----------------------------------------------------------------------

    internal static void OpenLibrary()
    {
        try
        {
            if (Busy && !InPuzzleMatch) return;
            if (ClientBridge.CurrentMatch != null) return;
            // Re-read the bundled and local design files every time the library opens, so a new local JSON is picked up
            // without restarting the game.
            PuzzleCatalog.Refresh(catalogDirectory);
            NativePuzzleUI.Open();
        }
        catch (Exception error) { log?.LogWarning("PUZZLE library did not open: " + error.Message); }
    }

    internal static void PlaySelected(int index)
    {
        if (PuzzleCatalog.All.Count == 0) return;
        index = Mathf.Clamp(index, 0, PuzzleCatalog.All.Count - 1);
        Play(PuzzleCatalog.All[index].Id);
    }

    internal static void Play(string entryId)
    {
        try
        {
            if (owner != null || wantStart || starting) return;
            if (ClientBridge.CurrentMatch != null) return;
            if (PuzzleCatalog.Find(entryId) == null) throw new PuzzleException("missing_puzzle");
            pendingId = entryId;
            pendingReplay = null;
            wantStart = true;
            NativePuzzleUI.Close("play");
            RouteToModes();
        }
        catch (Exception error)
        {
            log?.LogWarning("PUZZLE play refused: " + error.Message);
            ShowErrorAndGoHome(error);
        }
    }

    // Restart and Undo leave the old match through the Modes scene (the same route co-op uses for its end screen), so the
    // client never has two matches staged at once; Tick starts the fresh match once the scene is settled and released.
    internal static void Restart()
    {
        if (currentId == null) return;
        pendingId = currentId;
        pendingReplay = null;
        wantStart = true;
        LeaveForNextMatch();
    }

    internal static void PlayAgain() => Restart();

    internal static void Undo()
    {
        NativeMatch match = owner;
        PuzzleSession session = match != null ? match.PuzzleSession : null;
        if (match == null || currentId == null || session == null || !session.CanUndo) return;
        pendingId = currentId;
        pendingReplay = session.UndoPrefix();
        wantStart = true;
        LeaveForNextMatch();
    }

    internal static void Next()
    {
        PuzzleEntry next = PuzzleCatalog.Next(currentId);
        if (next == null) return;
        pendingId = next.Id;
        pendingReplay = null;
        wantStart = true;
        LeaveForNextMatch();
    }

    internal static void Exit()
    {
        wantStart = false;
        pendingId = null;
        pendingReplay = null;
        wantHome = true;
        if (owner != null) ClientBridge.LeaveHotSeat(owner);
        NativePuzzleUI.Close("exit");
        TryGoHome();
    }

    private static void LeaveForNextMatch()
    {
        NativePuzzleUI.Close("next match");
        // Release the old puzzle (and the ladder screen "Playing" that starting any native match sets) before routing:
        // NativeUIProbe.Navigate refuses while LocalLadder.Screen is "Playing". Leave() keeps the pending request.
        if (owner != null) ClientBridge.LeaveHotSeat(owner);
        if (ClientBridge.CurrentMatch != null) return;
        RouteToModes();
        TryGoModes();
    }

    private static void RouteToModes()
    {
        if (!SceneMgr.IsInitialized()) return;
        if (SceneMgr.Get().IsTransitionNowOrPending()) return;
        SceneMgr.Mode mode = SceneMgr.Get().GetMode();
        if (mode == SceneMgr.Mode.GAME_MODE) return; // Tick starts once settled
        if (mode == SceneMgr.Mode.HUB && NativeModesMenu.Enabled) { NativeModesMenu.Open(); return; }
        TryGoModes();
    }

    private static void TryGoModes()
    {
        if (!SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitionNowOrPending()) return;
        if (SceneMgr.Get().GetMode() == SceneMgr.Mode.GAME_MODE) return;
        if (NativeModesMenu.Enabled)
        {
            try { NativeUIProbe.Navigate(SceneMgr.Mode.GAME_MODE); }
            catch (Exception error) { log?.LogWarning("PUZZLE modes route unavailable: " + error.Message); }
            return;
        }
        // No Modes screen entry to land on: go Home; TickFlow then starts the puzzle directly from Home.
        try { if (SceneMgr.Get().GetMode() != SceneMgr.Mode.HUB) NativeUIProbe.Navigate(SceneMgr.Mode.HUB); }
        catch (Exception error) { log?.LogWarning("PUZZLE home route unavailable: " + error.Message); }
    }

    private static void TryGoHome()
    {
        if (!SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitionNowOrPending()) return;
        if (SceneMgr.Get().GetMode() == SceneMgr.Mode.HUB) { wantHome = false; return; }
        try { NativeUIProbe.Navigate(SceneMgr.Mode.HUB); }
        catch (Exception error) { log?.LogWarning("PUZZLE home route unavailable: " + error.Message); }
    }

    // ---- per-frame ------------------------------------------------------------------------------------------------

    internal static void Tick()
    {
        try
        {
            CheckWorkshop();
            NativePuzzleUI.Tick(InPuzzleMatch && ClientBridge.CurrentMatch?.Game != null);
            TickFlow();
            FinishOpening();
#if SOLOSTONE_INSTALLER
            if (toolsEnabled) NativePuzzleControl.Tick(workshopReports, workshopRun);
#endif
        }
        catch (Exception error) { log?.LogWarning("PUZZLE tick failed: " + error.Message); }
    }

    internal static void Draw()
    {
        try { NativePuzzleUI.Draw(); }
        catch (Exception error) { log?.LogWarning("PUZZLE overlay failed: " + error.Message); NativePuzzleUI.Close("draw error"); }
    }

    private static void TickFlow()
    {
        if (wantHome)
        {
            if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.HUB) wantHome = false;
            else TryGoHome();
        }
        if (wantErrorHome)
        {
            if (!SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitionNowOrPending()) return;
            if (SceneMgr.Get().GetMode() == SceneMgr.Mode.HUB)
            {
                wantErrorHome = false;
                NativePuzzleUI.Open();
                NativePuzzleUI.SetError(errorMessage);
            }
            else TryGoHome();
            return;
        }
        if (!wantStart) return;
        // An old puzzle is still in the client: leave Gameplay; ClientBridge.Update releases it once the scene has left.
        if (owner != null || ClientBridge.CurrentMatch != null)
        {
            if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY && !SceneMgr.Get().IsTransitionNowOrPending())
                TryGoModes();
            return;
        }
        if (!NativeUIProbe.SceneSettled || !SceneMgr.IsInitialized()) return;
        SceneMgr.Mode mode = SceneMgr.Get().GetMode();
        if (mode == SceneMgr.Mode.GAME_MODE) BeginStart();
        else if (mode == SceneMgr.Mode.HUB)
        {
            if (NativeModesMenu.Enabled) NativeModesMenu.Open();
            else BeginStart();
        }
        else TryGoModes();
    }

    private static void BeginStart()
    {
        string id = pendingId;
        List<PuzzleActionKey> replay = pendingReplay;
        pendingId = null;
        pendingReplay = null;
        wantStart = false;
        starting = true;
        try
        {
            PuzzleEntry entry = PuzzleCatalog.Find(id) ?? throw new PuzzleException("missing_puzzle");
            var setup = new NativePuzzleSetup(entry.Id, entry.Spec, replay);
            setup.Validate();
            string missing = setup.MissingClientCard(ClientBridge.ClientKnowsCard);
            if (missing != null) throw new PuzzleException("missing_client_card:" + missing);
            NativeMatch prepared = ClientBridge.PreparePuzzleMatch(setup);
            owner = prepared;
            openingFinished = skipSeen = false;
            currentId = entry.Id;
            starting = false;
            departingScreen = null;
            resultScreen = null;
            string matchId = "puzzle:" + entry.Id + ":" + Guid.NewGuid().ToString("N");
            ClientBridge.StartPuzzleMatch(prepared, matchId);
            log?.LogInfo("PUZZLE start " + entry.Id + " replay=" + setup.ReplayKeys.Count + " match=" + matchId);
        }
        catch (Exception error)
        {
            starting = false;
            if (owner != null)
            {
                NativeMatch failed = owner;
                owner = null;
                currentId = null;
                ClientBridge.ReleaseMatch(failed);
            }
            log?.LogError("PUZZLE start failed: " + error);
            ShowErrorAndGoHome(error);
        }
    }

    internal static void RecoverStartFailure(NativeMatch match, Exception error)
    {
        log?.LogError("PUZZLE start failed after staging: " + error);
        if (OwnsMatch(match)) Leave(match);
        starting = false;
        wantStart = false;
        ShowErrorAndGoHome(error);
    }

    // Called by ClientBridge when the player leaves Gameplay with the puzzle still owned (or after a native disconnect).
    // A queued restart/undo/next keeps its pending request; Exit/Continue has already cleared it.
    internal static void Leave(NativeMatch match)
    {
        if (!OwnsMatch(match)) return;
        openingFinished = skipSeen = false;
        owner = null;
        currentId = null;
        starting = false;
        resultScreen = null;
        log?.LogInfo("PUZZLE leave");
    }

    private static void ShowErrorAndGoHome(Exception error)
    {
        errorMessage = FormatError(error);
        pendingId = null;
        pendingReplay = null;
        wantStart = false;
        wantErrorHome = true;
        NativePuzzleUI.Close("error");
        if (SceneMgr.IsInitialized() && !SceneMgr.Get().IsTransitionNowOrPending())
        {
            if (SceneMgr.Get().GetMode() == SceneMgr.Mode.HUB)
            {
                wantErrorHome = false;
                NativePuzzleUI.Open();
                NativePuzzleUI.SetError(errorMessage);
            }
            else TryGoHome();
        }
    }

    private static string FormatError(Exception error)
    {
        Exception inner = error;
        while (inner.InnerException != null) inner = inner.InnerException;
        string code = inner is PuzzleException puzzle ? puzzle.Code : inner.Message;
        if (code == "puzzle_replay_choice" || code == "puzzle_replay_desync" || code == "puzzle_replay_abort")
            return LocalUiText.Get("puzzle.undo-unavailable", "Undo isn't available for this state. Use Restart instead.");
        if (code == "unsupported_opening")
            return LocalUiText.Get("puzzle.error.unsupported-opening", "This puzzle's opening is not supported by the current engine.");
        if (code.StartsWith("unsupported_card:", StringComparison.Ordinal))
            return LocalUiText.Format("puzzle.error.unsupported-card", "Unsupported card: {0}", code.Substring("unsupported_card:".Length));
        if (code.StartsWith("missing_client_card:", StringComparison.Ordinal))
            return LocalUiText.Format("puzzle.error.missing-card", "This game client does not know card {0}.", code.Substring("missing_client_card:".Length));
        if (code.StartsWith("Current card definition missing:", StringComparison.Ordinal))
            return LocalUiText.Format("puzzle.error.missing-card", "This game client does not know card {0}.", code.Substring("Current card definition missing:".Length).Trim());
        if (code == "missing_puzzle")
            return LocalUiText.Get("puzzle.error.missing", "That puzzle is no longer in the library.");
        return LocalUiText.Format("puzzle.error.generic", "The puzzle could not be started: {0}", code);
    }
}
#else
using System;
using BepInEx.Logging;
using HarmonyLib;

// Prebuilt older engines have no puzzle-only setup API (StartAtDecision, SetPuzzleRolls): the in-game puzzle mode is not
// compiled in that configuration, and the HUB button / hotkey stay off.
internal static class NativePuzzleMode
{
    internal const UnityEngine.KeyCode Hotkey = UnityEngine.KeyCode.F12;
    internal static bool Enabled => false;
    internal static bool LibraryOpen => false;
    internal static bool Busy => false;
    internal static bool OwnsMatch(NativeMatch match) => false;
    internal static void Install(Harmony harmony, ManualLogSource log, string reports) { }
    internal static void OpenLibrary() { }
    internal static void Tick() { }
    internal static void Draw() { }
    internal static void RecoverStartFailure(NativeMatch match, Exception error) { }
    internal static void Leave(NativeMatch match) { }
}
#endif
