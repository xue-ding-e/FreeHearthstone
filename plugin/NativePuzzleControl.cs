#if ENGINE_SOURCE && SOLOSTONE_PUZZLES && SOLOSTONE_INSTALLER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SoloStone.MatchLink;
using UnityEngine;

// An opt-in practice client. Read the client's own option packet after its presentation
// queue drains. Only the puzzle owner can submit and only via the normal client callbacks.
internal static class NativePuzzleControl
{
    private static Guid last;
    private static float next;
    private static string fingerprint, revision;
    private static bool changed;
#if ISOLATED_VALIDATION
    private static MiniJSON.JsonNode gesture;
    private static string gestureResult = "";
    internal static void InstallGestures() => NativeGameplayDrag.Initialize(new HarmonyLib.Harmony("freehearthstone.lab.puzzle"));
#endif

    internal static void Tick(string reports, Guid run)
    {
#if ISOLATED_VALIDATION
        if (gesture != null)
        {
            try
            {
                if (!NativeGameplayDrag.Tick(gesture)) return;
                gestureResult = "released";
            }
            catch (Exception ex) { gestureResult = ex.GetBaseException().Message; }
            gesture = null;
            NativeGameplayDrag.Cancel();
        }
#endif
        if (run == Guid.Empty || string.IsNullOrEmpty(reports) || Time.realtimeSinceStartup < next) return;
        next = Time.realtimeSinceStartup + .1f;
        try
        {
            var command = PuzzleTransfer.Take(reports, run, DateTime.UtcNow, ref last);
            if (command == null) return;
            string response;
            try { response = Execute(command.Split('|'), reports); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                response = Error("puzzle_not_ready");
                NativeProfileSelector.Log("PUZZLE control " + e.GetType().Name);
            }
            PuzzleTransfer.Respond(reports, run, last, response);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { next += .5f; }
    }

    private static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        foreach (var c in value ?? "")
        {
            if (c == '"' || c == '\\') text.Append('\\').Append(c);
            else if (char.IsControl(c) || char.IsSurrogate(c)) text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            else text.Append(c);
        }
        return text.Append('"').ToString();
    }

    private static string Error(string code) => "{\"error\":" + Quote(code) + "}";
    private static string Accepted() { changed = true; return "{\"status\":\"submitted\"}"; }

    private sealed class Move
    {
        internal int Index, Target, Sub, Position, Source, Choice;
        internal string Kind, Card;
        internal string Json() => FormattableString.Invariant(
            $"{{\"kind\":{Quote(Kind)},\"source\":{Source},\"card\":{Quote(Card)},\"target\":{Target},\"sub\":{Sub},\"position\":{Position}}}");
    }

    private static IEnumerable<Move> Moves(NativeMatch match, GameState front)
    {
        if (match.HumanChoiceId >= 0)
        {
            var picks = front.GetFriendlyEntityChoices();
            if (picks == null || picks.ID != match.HumanChoiceId || picks.CountMin != 1 || picks.CountMax != 1 ||
                picks.ChoiceType is not (CHOICE_TYPE.GENERAL or CHOICE_TYPE.TARGET)) yield break;
            foreach (int id in picks.Entities)
                if (picks.UnchoosableEntities?.Contains(id) != true && front.GetEntity(id) != null)
                    yield return new Move { Kind = "choose", Choice = id, Source = id, Card = front.GetEntity(id).GetCardId() };
            yield break;
        }
        var packet = front.GetOptionsPacket();
        if (packet == null || packet.ID != match.HumanOptionsId) yield break;
        for (int index = 0; index < packet.List.Count; index++)
        {
            var row = packet.List[index];
            if (row.Type == Network.Options.Option.OptionType.END_TURN)
            {
                yield return new Move { Kind = "end_turn", Index = index, Sub = -1 };
                continue;
            }
            if (row.Type != Network.Options.Option.OptionType.POWER || row.Main?.PlayErrorInfo?.IsValid() != true) continue;
            int count = row.Subs?.Count ?? 0;
            for (int sub = count == 0 ? -1 : 0; sub < count; sub++)
            {
                var branch = sub < 0 ? row.Main : row.Subs[sub];
                if (branch?.PlayErrorInfo?.IsValid() != true) continue;
                var targets = (branch.Targets?.Count ?? 0) == 0 ? new[] { 0 } :
                    branch.Targets.Where(t => t.PlayErrorInfo?.IsValid() == true).Select(t => t.ID).ToArray();
                foreach (int target in targets)
                for (int pos = 0; pos <= 7; pos++)
                {
                    string kind;
                    try { kind = match.ValidateOption(packet.ID, index, target, sub, pos).GetType().Name; }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { continue; }
                    yield return new Move { Kind = kind, Source = row.Main.ID, Card = front.GetEntity(row.Main.ID)?.GetCardId(),
                        Index = index, Target = target, Sub = sub, Position = pos };
                }
            }
        }
    }

    // Read only the visible practice board. Resolve names from this client's
    // definitions, never by re-translating the IDs or enumerating hidden zones.
    private static string Visible(GameState front, IEnumerable<int> ids)
    {
        if (front == null) return "[]";
        var items = new List<string>();
        foreach (int id in ids)
        {
            var card = front.GetEntity(id);
            if (card == null) continue;
            int health = card.GetTag(GAME_TAG.HEALTH) - card.GetTag(GAME_TAG.DAMAGE);
            items.Add(FormattableString.Invariant(
                $"{{\"id\":{id},\"card\":{Quote(card.GetCardId())},\"name\":{Quote(card.GetName())},\"cost\":{card.GetTag(GAME_TAG.COST)},\"attack\":{card.GetTag(GAME_TAG.ATK)},\"health\":{health},\"frozen\":{card.GetTag(GAME_TAG.FROZEN)},\"taunt\":{card.GetTag(GAME_TAG.TAUNT)}}}"));
        }
        return "[" + string.Join(",", items) + "]";
    }

    private static string Execute(string[] command, string reports)
    {
        var match = NativePuzzleMode.Active;
        if (ClientBridge.CurrentMatch != null && !NativePuzzleMode.OwnsMatch(ClientBridge.CurrentMatch))
            return Error("puzzle_only");
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        string page = scene == null ? "boot" : scene.GetMode().ToString();
        var front = GameState.Get();
        var session = match?.PuzzleSession;
        bool playing = match?.Game != null && session != null && !session.Stopped;
        bool ready = playing && front != null && NativePuzzleMode.CanInteract;
        bool atHome = scene != null && !scene.IsTransitionNowOrPending() && !NativePuzzleMode.Busy &&
            (ClientBridge.HomeIdle() || NativePuzzleMode.LibraryOpen);
        var moves = ready ? Moves(match, front).ToArray() : Array.Empty<Move>();
        ready = moves.Length != 0;
        string snapshot = string.Join(":", page, atHome, NativePuzzleMode.LibraryOpen, match?.MatchId, session?.Status,
            session?.Steps, match?.HumanOptionsId, match?.HumanChoiceId, ready, moves.Length, NativePuzzleMode.Busy);
        if (changed || snapshot != fingerprint) { revision = Guid.NewGuid().ToString("N"); fingerprint = snapshot; changed = false; }

#if ISOLATED_VALIDATION
        if (command.Length == 3 && command[0] == "panel" && command[1] == revision)
            return (NativePuzzleUI.ValidationPanel?.Request(command[2]) == true ||
                NativeChallengeLobby.ValidationPress(command[2])) ? Accepted() : Error("missing_button");
        if (command.Length == 1 && command[0] == "capture")
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(reports, "lab-" + last.ToString("N") + ".png"));
            return "{\"status\":\"capturing\"}";
        }
        if (command.Length == 1 && command[0] == "close" && atHome)
        {
            Application.Quit();
            return "{\"status\":\"closing\"}";
        }
#endif
        if (command.Length == 1 && command[0] == "status")
        {
            var cards = match?.LocalSeatController;
            string entries = string.Join(",", PuzzleCatalog.All.Where(e => e.Source == "built-in" || e.Source == "workshop")
                .Select(e => Quote(e.Id)));
            string state = session?.Status ?? (NativePuzzleMode.Busy ? "loading" : atHome ? "home" : "busy");
            string B(bool value) => value ? "true" : "false";
            var result = new StringBuilder("{\"scene\":").Append(Quote(page))
                .Append(",\"revision\":").Append(Quote(revision)).Append(",\"status\":").Append(Quote(state))
                .Append(",\"ready\":").Append(B(ready)).Append(",\"home\":").Append(B(atHome))
                .Append(",\"library\":").Append(B(NativePuzzleMode.LibraryOpen))
                .Append(",\"entry\":").Append(Quote(NativePuzzleMode.CurrentEntry))
                .Append(",\"steps\":").Append(session?.Steps ?? 0).Append(",\"undo\":").Append(B(session?.CanUndo == true))
                .Append(",\"turn\":").Append(match?.Game?.Turn ?? 0)
                .Append(",\"hero\":").Append(cards?.Hero?.Id ?? 0).Append(",\"health\":").Append(cards?.Hero?.Health ?? 0)
                .Append(",\"enemy_hero\":").Append(cards?.Opponent?.Hero?.Id ?? 0)
                .Append(",\"enemy_health\":").Append(cards?.Opponent?.Hero?.Health ?? 0)
                .Append(",\"armor\":").Append(cards?.Hero?.Armor ?? 0)
                .Append(",\"enemy_armor\":").Append(cards?.Opponent?.Hero?.Armor ?? 0)
                .Append(",\"mana\":").Append(cards?.RemainingMana ?? 0)
                .Append(",\"entries\":[").Append(entries).Append("],\"options\":[")
                .Append(string.Join(",", moves.Select(move => move.Json()))).Append("]");
            if (cards != null && front != null && NativePuzzleMode.BoardPresented)
            {
                result.Append(",\"hand\":").Append(Visible(front, cards.HandZone.Select(card => card.Id)))
                    .Append(",\"board\":").Append(Visible(front, cards.BoardZone.Slots.Select(card => card.Id)))
                    .Append(",\"enemy_board\":").Append(Visible(front, cards.Opponent.BoardZone.Slots.Select(card => card.Id)));
            }
#if ISOLATED_VALIDATION
            var panel = NativePuzzleUI.ValidationPanel ?? NativeChallengeLobby.ValidationPanel;
            result.Append(",\"focused\":").Append(B(Application.isFocused))
                .Append(",\"friend_button\":").Append(B(NativeChallengeLobby.FriendButtonAvailable))
                .Append(",\"picker\":").Append(B(NativeChallengeLobby.Picking));
            result.Append(",\"panel\":[").Append(panel == null ? "" : string.Join(",", panel.EnabledKeys.Select(Quote))).Append("]");
#endif
            if (front != null && match != null)
            {
                var input = InputManager.Get();
                result.Append(",\"presented\":").Append(B(NativePuzzleMode.BoardPresented))
                    .Append(",\"plane\":").Append(B(Board.Get()?.FindCollider("DragPlane")?.enabled == true));
#if ISOLATED_VALIDATION
                result.Append(",\"gesture\":").Append(Quote(gestureResult));
#endif
                result.Append(",\"client_busy\":").Append(B(front.IsBusy()))
                    .Append(",\"mulligan\":").Append(B(front.IsMulliganManagerActive()))
                    .Append(",\"intro\":").Append(B(front.IsMulliganManagerIntroActive()))
                    .Append(",\"input\":").Append(B(input != null && input.IsInputEnabled() && input.PermitDecisionMakingInput()))
                    .Append(",\"response\":").Append(Quote(front.GetResponseMode().ToString()))
                    .Append(",\"client_step\":").Append(front.GetGameEntity()?.GetTag(GAME_TAG.STEP) ?? -1)
                    .Append(",\"packet\":").Append(front.GetOptionsPacket()?.ID ?? -1)
                    .Append(",\"expected_packet\":").Append(match.HumanOptionsId);
            }
            return result.Append("}").ToString();
        }
        if (command.Length != 3 || command[1] != revision) return Error("stale_puzzle_view");
        string argument = command[2];
        switch (command[0])
        {
            case "open" when atHome:
                NativePuzzleMode.OpenLibrary(); return Accepted();
            case "start" when atHome:
                if (PuzzleCatalog.Find(argument) == null) return Error("missing_puzzle");
                NativePuzzleMode.Play(argument); return Accepted();
            case "restart" when match != null:
                NativePuzzleMode.Restart(); return Accepted();
            case "undo" when match != null && session?.CanUndo == true:
                NativePuzzleMode.Undo(); return Accepted();
            case "next" when match != null && session?.Stopped == true:
                NativePuzzleMode.Next(); return Accepted();
            case "exit" when match != null || NativePuzzleMode.LibraryOpen:
                NativePuzzleMode.Exit(); return Accepted();
#if ISOLATED_VALIDATION
            case "drag" when ready:
#endif
            case "act" when ready:
                if (!int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int at) ||
                    at < 0 || at >= moves.Length) return Error("illegal_option");
                var move = moves[at];
#if ISOLATED_VALIDATION
                if (command[0] == "drag" && move.Source > 0)
                {
                    var trace = new MiniJSON.JsonNode();
                    try
                    {
                        NativeGameplayDrag.BeginGesture(match.MatchId, move.Choice > 0, false, move.Source,
                            move.Target, Math.Max(1, move.Position), false, trace);
                        gesture = trace;
                        gestureResult = "dragging";
                        return Accepted();
                    }
                    catch (Exception ex) { return Error(ex.GetBaseException().Message); }
                }
#endif
                if (move.Choice > 0) InputManager.Get().DoNetworkResponse(front.GetEntity(move.Choice));
                else if (move.Kind == "end_turn") InputManager.Get().DoEndTurnButton();
                else
                {
                    front.SetSelectedOption(move.Index);
                    front.SetSelectedSubOption(move.Sub);
                    front.SetSelectedOptionTarget(move.Target);
                    front.SetSelectedOptionPosition(move.Position);
                    front.SendOption();
                }
                return Accepted();
            default: return Error("puzzle_not_ready");
        }
    }
}
#endif
