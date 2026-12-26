#if ENGINE_SOURCE && SOLOSTONE_PUZZLES
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static partial class NativePuzzleUI
{
    private static NativePlayerPanel menu, hud;
    private static string category, hudKey;
    private static bool inspecting, fallback, hudFallback;
    private static int listPage;
    private const int PageSize = 5;
    private static readonly string[] Categories = { "lethal", "survive", "clear", "mirror", "position", "local" };
    private static string NameOf(string kind) => kind switch
    {
        "lethal" => Chinese() ? "斩杀" : "Lethal",
        "survive" => Chinese() ? "生存" : "Survival",
        "clear" => Chinese() ? "清场" : "Board Clear",
        "mirror" => Chinese() ? "镜像" : "Mirror",
        "local" => Chinese() ? "我的谜题" : "My puzzles",
        _ => Chinese() ? "布局" : "Position"
    };
    private static int[] Entries(string kind) => Enumerable.Range(0, PuzzleCatalog.All.Count).Where(i =>
    {
        var entry = PuzzleCatalog.All[i];
        return kind == "local" ? entry.Source != "built-in" :
            entry.Source == "built-in" && entry.Spec.Goal.Type == kind;
    }).ToArray();

    private static string GoalLine(PuzzleSpec spec)
    {
        var g = spec.Goal;
        if (g.Type == "survive")
        {
            int waves = (g.Turns + (spec.First == spec.Solver ? 0 : 1)) / 2;
            string hp = Chinese() ? (g.IncludeArmor ? "生命与护甲" : "生命") : (g.IncludeArmor ? "HP + Armor" : "HP");
            if (waves > 0)
                return Chinese() ? $"守住 {waves} 轮 · {hp} ≥ {g.MinHealth}" : $"Hold {waves} waves · {hp} ≥ {g.MinHealth}";
        }
        if (g.Type == "clear") return Chinese() ? "清空双方战场" : "Clear both sides";
        if (g.Type == "mirror") return Chinese() ? "双方随从、顺序与状态相同" : "Match both boards in order";
        if (g.Type == "lethal" && g.Turns == 1) return Chinese() ? "本回合击败敌方英雄" : "Defeat the enemy this turn";
        return PuzzleText.Goal(g, Chinese());
    }

    private static void SelectCategory(string kind)
    {
        category = kind;
        listPage = 0;
        inspecting = false;
        var entries = Entries(kind);
        if (entries.Length > 0) selected = entries[0];
        ShowLibrary();
    }

    private static void InspectPuzzle(int index)
    {
        if (index < 0 || index >= PuzzleCatalog.All.Count) return;
        SelectPuzzle(index, true);
        var entry = PuzzleCatalog.All[index];
        category = entry.Source == "built-in" ? entry.Spec.Goal.Type : "local";
        listPage = Math.Max(0, Array.IndexOf(Entries(category), index)) / PageSize;
        inspecting = true;
        ShowLibrary();
    }

    private static void LibraryBack()
    {
        if (inspecting) inspecting = false;
        else if (category != null) category = null;
        else { Close("back"); return; }
        ShowLibrary();
    }

    private static bool HandleListKeys()
    {
        if (PuzzleCatalog.All.Count == 0) return false;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            if (inspecting) NativePuzzleMode.PlaySelected(selected);
            else InspectPuzzle(selected);
            return true;
        }
        int delta = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
        bool first = Input.GetKeyDown(KeyCode.Home), last = Input.GetKeyDown(KeyCode.End);
        if (delta == 0 && !first && !last) return false;
        var entries = category == null ? Enumerable.Range(0, PuzzleCatalog.All.Count).ToArray() : Entries(category);
        if (entries.Length == 0) return false;
        var index = Math.Max(0, Array.IndexOf(entries, selected));
        InspectPuzzle(entries[first ? 0 : last ? entries.Length-1 : Mathf.Clamp(index + delta, 0, entries.Length-1)]);
        return true;
    }

    private static void ShowLibrary()
    {
        NativePlayerPanel.Dispose(ref menu);
        try
        {
            string title = category == null ? L("puzzle.button", "Puzzles") : NameOf(category);
            menu = NativePlayerPanel.Build(title, NativePlayerPanel.Position.Menu, LibraryBack, panel =>
            {
                if (!string.IsNullOrEmpty(error)) panel.Caption(error, true);
                if (category == null)
                {
                    foreach (string kind in Categories)
                    {
                        int count = Entries(kind).Length;
                        if (count == 0) continue;
                        panel.ActionRow("group-" + kind, NameOf(kind) + "   ·   " + count, () => SelectCategory(kind));
                    }
                    if (PuzzleCatalog.All.Count == 0) panel.Caption(L("puzzle.empty", "No puzzles available"));
                }
                else if (inspecting)
                {
                    var entry = PuzzleCatalog.All[selected];
                    var spec = entry.Spec;
                    var me = spec.Solver == 1 ? spec.One : spec.Two;
                    var enemy = spec.Solver == 1 ? spec.Two : spec.One;
                    panel.Caption(entry.Title, true);
                    panel.Caption(GoalLine(spec));
                    panel.Caption(Chinese() ? $"我方   {me.Health} 生命   {me.Armor} 护甲   {me.Mana} 法力" :
                        $"You   {me.Health} HP   {me.Armor} Armor   {me.Mana} Mana");
                    panel.Caption(Chinese() ? $"敌方   {enemy.Health} 生命   {enemy.Board.Length} 个随从" :
                        $"Rival   {enemy.Health} HP   {enemy.Board.Length} minions");
                    panel.Caption((spec.First == spec.Solver ? L("puzzle.you-start", "You go first.") :
                        L("puzzle.opponent-start", "Rival goes first.")) + "  " + F("puzzle.limit", "Limit {0}", spec.Limit));
                    panel.ActionRow("play", L("puzzle.play", "Play"), () => NativePuzzleMode.Play(entry.Id));
                    panel.ActionRow("details", Chinese() ? "查看局面" : "Opening", () => ShowPosition(entry));
                }
                else
                {
                    var entries = Entries(category);
                    int pages = Math.Max(1, (entries.Length + PageSize - 1) / PageSize);
                    listPage = Mathf.Clamp(listPage, 0, pages - 1);
                    foreach (int index in entries.Skip(listPage * PageSize).Take(PageSize))
                    {
                        var entry = PuzzleCatalog.All[index];
                        panel.ActionRow("puzzle-" + index, entry.Title, () => InspectPuzzle(index));
                    }
                    if (pages > 1)
                    {
                        panel.Caption($"{listPage + 1} / {pages}");
                        panel.ActionRow("prev-page", Chinese() ? "上一页" : "Previous", () => { listPage--; ShowLibrary(); }, listPage > 0);
                        panel.ActionRow("next-page", Chinese() ? "下一页" : "More", () => { listPage++; ShowLibrary(); }, listPage + 1 < pages);
                    }
                }
                panel.ActionRow("return", category == null ? L("puzzle.close", "Close") :
                    Chinese() ? "返回" : "Back", LibraryBack);
            });
        }
        catch (Exception ex)
        {
            log?.LogWarning("PUZZLE native library unavailable " + ex.GetType().Name + " " + ex.Message);
            fallback = true;
            EnsureBlocker();
        }
    }

    private static void ShowPosition(PuzzleEntry entry)
    {
        var spec = entry.Spec;
        bool zh = Chinese();
        var me = spec.Solver == 1 ? spec.One : spec.Two;
        var enemy = spec.Solver == 1 ? spec.Two : spec.One;
        string description = PuzzleText.Goal(spec.Goal, zh) + "\n\n" + DescribeSide(L("puzzle.you", "You"), me, zh) +
            "\n\n" + DescribeSide(L("puzzle.opponent", "Opponent"), enemy, zh);
        var dialog = DialogManager.Get();
        if (dialog == null) return;
        dialog.ShowUniquePopup(new AlertPopup.PopupInfo
        {
            m_id = "freehearthstone.puzzle.preview", m_headerText = NativePlayerPanel.Safe(entry.Title),
            m_text = description.Replace('<', '＜').Replace('>', '＞'),
            m_showAlertIcon = false, m_keyboardEscIsCancel = true,
            m_responseDisplay = AlertPopup.ResponseDisplay.OK
        });
    }

    private static void TickPuzzlePanel(NativeMatch match)
    {
        var session = match.PuzzleSession;
        if (!hudVisible || session == null || hudFallback || !SceneMgr.IsInitialized() ||
            SceneMgr.Get().GetMode() != SceneMgr.Mode.GAMEPLAY || SceneMgr.Get().IsTransitionNowOrPending())
        {
            NativePlayerPanel.Dispose(ref hud);
            return;
        }
        try
        {
            bool ended = session.Stopped;
            string phase = ended ? PuzzleText.Status(session.Status, Chinese()) : !NativePuzzleMode.BoardPresented ?
                L("puzzle.starting", "Loading...") : match.Game.CurrentPlayer != match.LocalSeatController ?
                L("puzzle.status.opponent", "Rival plays") : NativePuzzleMode.CanInteract ?
                L("puzzle.status.playing", "Your move") : (Chinese() ? "结算中" : "Resolving");
            string key = phase + ":" + session.Steps + ":" + match.Game.Turn + ":" + session.CanUndo;
            if (hud != null && key == hudKey) { hud.Tick(); return; }
            NativePlayerPanel.Dispose(ref hud);
            hudKey = key;
            var spec = match.Puzzle.Opening;
            hud = NativePlayerPanel.Build(NameOf(spec.Goal.Type), NativePlayerPanel.Position.Side, null, panel =>
            {
                panel.Caption(phase, true);
                panel.Caption(ended && session.Status == "failed" ? PuzzleText.Reason(session.Reason, Chinese()) : GoalLine(spec));
                panel.Caption(Chinese() ? $"{session.Steps}/{spec.Limit} 步  ·  回合 {Math.Min(spec.Goal.Turns, match.Game.Turn)}/{spec.Goal.Turns}" :
                    $"Steps {session.Steps}/{spec.Limit}   ·   Turn {Math.Min(spec.Goal.Turns, match.Game.Turn)}/{spec.Goal.Turns}");
                if (ended) panel.ActionRow("next", L("puzzle.next", "Next"), NativePuzzleMode.Next);
                panel.ActionRow("undo", L("puzzle.undo-last", "Undo"), NativePuzzleMode.Undo, session.CanUndo);
                panel.ActionRow("restart", L("puzzle.restart", "Restart"), NativePuzzleMode.Restart);
                panel.ActionRow("exit", L("puzzle.back-home", "Home"), NativePuzzleMode.Exit);
            });
        }
        catch (Exception ex)
        {
            log?.LogWarning("PUZZLE native panel unavailable " + ex.GetType().Name + " " + ex.Message);
            hudFallback = true;
            NativePlayerPanel.Dispose(ref hud);
        }
    }

#if ISOLATED_VALIDATION
    internal static NativePlayerPanel ValidationPanel => open ? menu : hud;
#endif
}
#endif
