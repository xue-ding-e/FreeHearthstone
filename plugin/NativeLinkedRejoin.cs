using System;

// Pure decisions for linked-board entry, re-entry and the post-result route. Compiled into the
// plugin and into the logic tests; kept free of Unity/game types so every rule can be verified
// without a real client.
internal static class NativeLinkedRejoin
{
    // The in-game hotkey for "resume the previous match / resync the board". F10 enters or leaves
    // the board; F11 asks the companion to re-publish the current match from its opening.
    internal const string RejoinKeyLabel = "F11";

    internal static bool SafeMenu(string mode, bool editing, bool blocked) =>
        !blocked && !editing && mode is "HUB" or "TOURNAMENT" or "COLLECTIONMANAGER" or "GAME_MODE";

    internal static bool CurrentPrompt(Guid displayed, Guid current, bool fresh, bool focused) =>
        fresh && focused && displayed != Guid.Empty && displayed == current;

    // A fresh signed stream starts at sequence 1 and carries a PowerHistory packet (kind 19).
    // EntityChoices (kind 17) is only present while a mulligan prompt is open, so a mid-match
    // resume rebuilt from the opening carries history alone. A version 0 opening always keeps
    // the mulligan prompt it was created with.
    internal static bool AcceptableOpening(long sequence, bool finished, long version, bool hasHistory, bool hasChoices) =>
        sequence == 1 && !finished && hasHistory && (version > 0 || hasChoices);

    // The companion re-serves the same match on a new binding starting again at sequence 1 after
    // a reconnect or an explicit re-attach: that is a resumable restart, not a corrupt gap.
    internal static bool StreamRestart(long nextSequence, bool bindingChanged, bool sameSeatAndMatch, bool currentRules) =>
        bindingChanged && nextSequence == 1 && sameSeatAndMatch && currentRules;

    // Every other frame must continue the delivered stream: same binding/match/seat and the next
    // sequence number at the same or a newer version.
    internal static bool Continuity(bool sameBinding, bool sameMatch, bool sameSeat, long previousSequence,
        long nextSequence, bool versionNotOlder) => sameBinding && sameMatch && sameSeat && versionNotOlder &&
        nextSequence == previousSequence + 1;

    // A first F10 that fails to enter, a deliberate exit, a stalled native match or F11 asks the
    // companion to re-publish the live board from its opening, at most once per interval.
    internal static bool ShouldRequestReattach(float now, float lastRequest, float interval = 2f) =>
        interval > 0f && (lastRequest < 0f || now - lastRequest >= interval);

    // After a linked result is acknowledged, the plugin owns the native end screen until Home is
    // idle. Native end-game "continue" for a staged GT_VS_AI game routes to Solo Adventures /
    // Practice; it must stay blocked for as long as this route is active.
    internal static bool RouteActive(float now, float started, float limit = 60f) =>
        limit > 0f && now - started >= 0f && now - started <= limit;

    // A stray scene the post-result route repairs back to HUB. GAMEPLAY is the finished board;
    // ADVENTURE/GAME_MODE is where the native end-game continue could send a linked match.
    internal static bool RepairTarget(string mode) => mode is "GAMEPLAY" or "ADVENTURE" or "GAME_MODE";

}
