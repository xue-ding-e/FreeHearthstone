#if ENGINE_SOURCE && SOLOSTONE_PUZZLES
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BepInEx.Logging;
using UnityEngine;
using SabberStoneCore.Enums;
using EngineCards = SabberStoneCore.Model.Cards;

// IMGUI for the in-game puzzle mode: the Home library (select a puzzle, read its goal and opening) and the in-match HUD
// (title, goal, steps/turns, verdict, Restart / Undo / Exit, Play again / Next / Undo last step / Back to home).
// The HUD only reads NativePuzzleMode and the live NativeMatch session; it never touches the engine or the board.
internal static partial class NativePuzzleUI
{
    private static ManualLogSource log;
    private static bool open;
    private static bool hudVisible = true;
    private static int selected;
    private static readonly PanelScroll listScroll = new PanelScroll(), detailScroll = new PanelScroll();
    private static readonly Dictionary<string, string> cardNames = new Dictionary<string, string>(StringComparer.Ordinal);
    private static string error = "";
    private static GameObject blocker;
    private static NativeMatch lastHudMatch;

    private static GUIStyle title, heading, body, small, button, hidden, wrap;
    private static int styleLine;
    private static Texture2D backdrop, panel, border, rowFill, rowSelected, buttonFill, buttonDisabled;
    private static readonly Color Gold = new Color(.86f, .7f, .36f);
    private static readonly Color Good = new Color(.6f, 1f, .64f);
    private static readonly Color Bad = new Color(1f, .52f, .46f);
    private static readonly Color Soft = new Color(.93f, .93f, .95f);
    private static readonly Color Dim = new Color(.73f, .76f, .82f);

    internal static bool IsOpen => open;

    internal static void Initialize(ManualLogSource logger) { log = logger; }

    internal static void OpenWorkshop()
    {
        selected = 0;
        Open();
        if (!fallback) InspectPuzzle(0);
    }

    internal static void Open()
    {
        error = "";
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, PuzzleCatalog.All.Count - 1));
        listScroll.Reset(selected);
        detailScroll.Reset();
        cardNames.Clear();
        open = true;
        category = null;
        listPage = 0;
        inspecting = false;
        fallback = false;
        ShowLibrary();
    }

    internal static void Close(string why)
    {
        NativePlayerPanel.Dispose(ref menu);
        if (!open) { DestroyBlocker(); return; }
        open = false;
        DestroyBlocker();
        log?.LogInfo("PUZZLE library closed (" + why + ")");
    }

    internal static void SetError(string message) { error = message ?? ""; if (open && !fallback) ShowLibrary(); }

    private static string L(string key, string fallback) => LocalUiText.Get(key, fallback);
    private static string F(string key, string fallback, params object[] args) => LocalUiText.Format(key, fallback, args);
    private static bool Chinese() => PuzzleText.Chinese(LocalUiText.LocaleProvider?.Invoke());

    private static void EnsureBlocker()
    {
        if (blocker != null) return;
        try
        {
            var box = Box.Get();
            Camera view = box == null ? null : NativeUiTree.PhoneOrLayerCameraOf(box.gameObject);
            if (view == null || box == null) return;
            blocker = CameraUtils.CreateInputBlocker(view, "SoloStonePuzzleInputBlocker", box, box, 10f);
            if (blocker != null) blocker.layer = box.gameObject.layer;
        }
        catch (Exception exception) { log?.LogWarning("PUZZLE input blocker unavailable: " + exception.Message); }
    }

    private static void DestroyBlocker()
    {
        if (blocker == null) return;
        try { UnityEngine.Object.Destroy(blocker); } catch (Exception) { }
        blocker = null;
    }

    // Called from NativePuzzleMode.Tick before the flow, so the library hotkey and keyboard selection work even while
    // OnGUI is not receiving events. A HUD-only hotkey toggles the bar without leaving the match.
    internal static void Tick(bool inPuzzle)
    {
        if (Input.GetKeyDown(NativePuzzleMode.Hotkey))
        {
            if (inPuzzle) hudVisible = !hudVisible;
            else if (open) Close("hotkey");
            else if (!NativePuzzleMode.Busy && ClientBridge.HomeIdle()) NativePuzzleMode.OpenLibrary();
        }
        if (open)
        {
            if (!SceneMgr.IsInitialized() || SceneMgr.Get().GetMode() != SceneMgr.Mode.HUB) { Close("left home"); return; }
            if (!fallback)
            {
                if (menu != null && menu.Tick()) return;
                if (Input.GetKeyDown(KeyCode.Escape)) { LibraryBack(); return; }
                if (HandleListKeys()) return;
                if (menu == null) ShowLibrary();
                return;
            }
            EnsureBlocker();
            if (Input.GetKeyDown(KeyCode.Escape)) { Close("escape"); return; }
            if (PuzzleCatalog.All.Count > 0)
            {
                if (Input.GetKeyDown(KeyCode.DownArrow)) SelectPuzzle(Mathf.Min(PuzzleCatalog.All.Count - 1, selected + 1), true);
                else if (Input.GetKeyDown(KeyCode.UpArrow)) SelectPuzzle(Mathf.Max(0, selected - 1), true);
                else if (Input.GetKeyDown(KeyCode.Home)) SelectPuzzle(0, true);
                else if (Input.GetKeyDown(KeyCode.End)) SelectPuzzle(PuzzleCatalog.All.Count - 1, true);
                else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) NativePuzzleMode.PlaySelected(selected);
            }
        }
        else DestroyBlocker();
        if (inPuzzle)
        {
            NativeMatch match = ClientBridge.CurrentMatch;
            if (!ReferenceEquals(lastHudMatch, match))
            {
                lastHudMatch = match;
                hudVisible = true;
                hudFallback = false;
                hudKey = null;
            }
            TickPuzzlePanel(match);
        }
        else { lastHudMatch = null; NativePlayerPanel.Dispose(ref hud); }
    }

    internal static void Draw()
    {
        if (open && fallback) DrawLibrary();
        NativeMatch match = ClientBridge.CurrentMatch;
        if (hudFallback && hudVisible && NativePuzzleMode.OwnsMatch(match) && match != null) DrawHud(match);
    }

    // ---- styles and primitives ------------------------------------------------------------------------------------

    private static GUIStyle Label(int fontSize, Color color)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(8, fontSize), wordWrap = false, clipping = TextClipping.Clip };
        style.padding = new RectOffset(0, 0, 0, 0);
        style.normal.textColor = color;
        return style;
    }

    private static void Styles(int line)
    {
        if (title != null && styleLine == line) return;
        backdrop = backdrop ?? Solid(new Color(0f, 0f, 0f, .66f));
        panel = panel ?? Solid(new Color(.055f, .065f, .095f, .97f));
        border = border ?? Solid(Gold);
        rowFill = rowFill ?? Solid(new Color(.1f, .11f, .15f, 1f));
        rowSelected = rowSelected ?? Solid(new Color(.2f, .25f, .38f, 1f));
        buttonFill = buttonFill ?? Solid(new Color(.17f, .2f, .29f, 1f));
        buttonDisabled = buttonDisabled ?? Solid(new Color(.1f, .11f, .14f, 1f));
        title = Label(Mathf.RoundToInt(line * 1.15f), new Color(1f, .9f, .65f));
        heading = Label(Mathf.RoundToInt(line * .82f), Gold);
        body = Label(Mathf.RoundToInt(line * .68f), Soft);
        small = Label(Mathf.RoundToInt(line * .58f), Dim);
        button = Label(Mathf.RoundToInt(line * .68f), Color.white);
        hidden = new GUIStyle();
        wrap = Label(Mathf.RoundToInt(line * .66f), Soft);
        wrap.wordWrap = true;
        wrap.clipping = TextClipping.Clip;
        styleLine = line;
    }

    private static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color); texture.Apply();
        return texture;
    }

    private static void Text(Rect area, string text, GUIStyle style, MatchOverlay.Align align)
    {
        MatchOverlay.Text(area, text, style, align);
    }

    private static float WrappedHeight(string text, GUIStyle style, float width) =>
        style.CalcHeight(new GUIContent(text ?? ""), Mathf.Max(1f, width));

    private static void Wrapped(Rect area, string text, GUIStyle style)
    {
        GUI.Label(area, text ?? "", style);
    }

    private static void Outline(Rect area, float thick)
    {
        GUI.DrawTexture(new Rect(area.x, area.y, area.width, thick), border);
        GUI.DrawTexture(new Rect(area.x, area.yMax - thick, area.width, thick), border);
        GUI.DrawTexture(new Rect(area.x, area.y, thick, area.height), border);
        GUI.DrawTexture(new Rect(area.xMax - thick, area.y, thick, area.height), border);
    }

    private static bool Button(Rect area, string text, bool enabled = true)
    {
        if (!enabled)
        {
            GUI.DrawTexture(area, buttonDisabled);
            GUI.DrawTexture(new Rect(area.x + 1, area.y + 1, area.width - 2, area.height - 2), buttonDisabled);
            button.normal.textColor = new Color(.48f, .5f, .55f);
            Text(area, text, button, MatchOverlay.Align.Center);
            button.normal.textColor = Color.white;
            return false;
        }
        GUI.DrawTexture(area, border);
        GUI.DrawTexture(new Rect(area.x + 2, area.y + 2, area.width - 4, area.height - 4), buttonFill);
        Text(area, text, button, MatchOverlay.Align.Center);
        return GUI.Button(area, "", hidden);
    }

    private static float ButtonWidth(string text, float line)
    {
        return Mathf.Max(line * 4.4f, MatchOverlay.Measure(text, button).x + line * 1.5f);
    }

    private static string CardName(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return "";
        if (cardNames.TryGetValue(id, out string known)) return known;
        try
        {
            var card = EngineCards.FromId(id);
            int dbf = GameUtils.TranslateCardIdToDbId(id);
            if (dbf > 0 && card != null && card.Id == id && card.AssetId == dbf && GameUtils.TranslateDbIdToCardId(dbf) == id)
            {
                var def = DefLoader.Get().GetEntityDef(id);
                string localized = def == null ? null : CardTextBuilder.GetRawCardName(def);
                if (!string.IsNullOrWhiteSpace(localized)) return cardNames[id] = localized;
            }
        }
        catch (Exception) { /* An unavailable local definition must not hide the entire puzzle. */ }
        return cardNames[id] = id + (Chinese() ? "（缺少匹配卡名）" : " (name unavailable)");
    }

    private static void SelectPuzzle(int index, bool keyboard)
    {
        if (keyboard) listScroll.Reveal(index);
        if (selected != index) detailScroll.Reset();
        selected = index;
        error = "";
    }

    // ---- library --------------------------------------------------------------------------------------------------

    private static void DrawLibrary()
    {
        try
        {
            float h = Screen.height, w = Screen.width, line = Mathf.Max(9f, h * .0215f);
            Styles(Mathf.Max(8, Mathf.RoundToInt(line)));
            Event current = Event.current;
            bool zh = Chinese();
            GUI.DrawTexture(new Rect(0, 0, w, h), backdrop);
            float pw = Mathf.Min(w * .94f, h * 1.9f), ph = h * .88f, px = (w - pw) / 2f, py = (h - ph) / 2f, pad = line * .9f;
            var frame = new Rect(px, py, pw, ph);
            GUI.DrawTexture(frame, panel);
            Outline(frame, Mathf.Max(2f, line * .08f));

            float y = py + pad * .55f;
            Text(new Rect(px + pad, y, pw - pad * 2 - line * 6f, line * 1.7f), L("puzzle.title", "Puzzle Lab"), title, MatchOverlay.Align.Left);
            if (Button(new Rect(px + pw - pad - line * 4.6f, y + line * .1f, line * 4.6f, line * 1.45f), L("puzzle.close", "Close"))) { Close("close button"); return; }
            y += line * 1.7f;
            Text(new Rect(px + pad, y, pw - pad * 2, line * 1.25f),
                L("puzzle.subtitle", "Play FreeHearthstone's designed puzzles on the real game board."), small, MatchOverlay.Align.Left);
            y += line * 1.45f;
            string shownError = !string.IsNullOrEmpty(error) ? error : (PuzzleCatalog.Errors.Count > 0 ? PuzzleCatalog.Errors[0] : "");
            if (!string.IsNullOrEmpty(shownError))
            {
                body.normal.textColor = Bad;
                Text(new Rect(px + pad, y, pw - pad * 2, line * 1.35f), shownError, body, MatchOverlay.Align.Left);
                body.normal.textColor = Soft;
                y += line * 1.55f;
            }
            float top = y + line * .15f, bottom = py + ph - pad;
            if (PuzzleCatalog.All.Count == 0)
            {
                Text(new Rect(px + pad, top, pw - pad * 2, line * 1.5f), L("puzzle.empty", "No puzzles are available."), body, MatchOverlay.Align.Left);
                return;
            }
            selected = Mathf.Clamp(selected, 0, PuzzleCatalog.All.Count - 1);
            float listWidth = pw * .32f;
            var list = new Rect(px + pad, top, listWidth, bottom - top);
            var detail = new Rect(list.xMax + pad, top, px + pw - pad - list.xMax - pad, bottom - top);
            DrawList(current, list, line, zh);
            DrawDetail(detail, PuzzleCatalog.All[selected], line, zh);
        }
        catch (Exception exception)
        {
            log?.LogWarning("PUZZLE library closed after an error: " + exception);
            Close("draw error");
        }
    }

    private static void DrawList(Event current, Rect area, float line, bool zh)
    {
        float rowHeight = line * 2.25f, gap = Mathf.Max(2f, line * .12f);
        float content = PuzzleCatalog.All.Count * rowHeight;
        listScroll.Layout(content, area.height, line * 1.6f, rowHeight);
        area = NativeScrollRail.Draw(current, area, listScroll, line);

        GUI.BeginGroup(area, new GUIContent(), hidden);
        try
        {
            for (int i = 0; i < PuzzleCatalog.All.Count; i++)
            {
                PuzzleEntry entry = PuzzleCatalog.All[i];
                var row = new Rect(0, i * rowHeight - listScroll.Position, area.width, rowHeight - gap);
                if (row.yMax < 0 || row.y > area.height) continue;
                bool chosen = i == selected;
                GUI.DrawTexture(row, chosen ? rowSelected : rowFill);
                if (chosen) GUI.DrawTexture(new Rect(row.x, row.y, Mathf.Max(3f, line * .13f), row.height), border);
                Text(new Rect(row.x + line * .65f, row.y + line * .16f, row.width - line * 1.1f, line * 1.1f),
                    entry.Title, chosen ? title : body, MatchOverlay.Align.Left);
                string tag = entry.Source == "local" ? L("puzzle.custom", "Custom puzzle") : ShortGoal(entry.Spec.Goal, zh);
                Text(new Rect(row.x + line * .65f, row.y + line * 1.2f, row.width - line * 1.1f, line * .9f), tag, small, MatchOverlay.Align.Left);
                if (GUI.Button(row, "", hidden)) SelectPuzzle(i, false);
            }
        }
        finally { GUI.EndGroup(); }
    }

    private static string ShortGoal(PuzzleGoal goal, bool zh)
    {
        switch (goal.Type)
        {
            case "lethal": return zh ? "击败对手" : "Lethal";
            case "clear": return zh ? "清空战场" : "Clear the board";
            case "mirror": return zh ? "镜像战场" : "Mirror the board";
            case "survive": return zh ? "存活 " + goal.Turns + " 回合" : "Survive " + goal.Turns + " turn(s)";
            case "position": return zh ? "达成指定局面" : "Reach a position";
            default: return goal.Type;
        }
    }

    private static void DrawDetail(Rect area, PuzzleEntry entry, float line, bool zh)
    {
        PuzzleSpec spec = entry.Spec;
        float x = area.x, y = area.y, width = area.width;
        Text(new Rect(x, y, width, line * 1.45f), spec.Title, title, MatchOverlay.Align.Left);
        y += line * 1.55f;
        string source = entry.Source == "local"
            ? L("puzzle.source.local", "Local design file")
            : L("puzzle.source.builtin", "Built-in FreeHearthstone puzzle");
        Text(new Rect(x, y, width, line * 1.05f), source + "  ·  " + entry.Id, small, MatchOverlay.Align.Left);
        y += line * 1.3f;

        string goal = PuzzleText.Goal(spec.Goal, zh);
        float goalHeight = WrappedHeight(goal, wrap, width);
        Wrapped(new Rect(x, y, width, goalHeight), goal, wrap);
        y += goalHeight + line * .5f;

        heading.normal.textColor = Gold;
        Text(new Rect(x, y, width, line * 1.15f), L("puzzle.detail.position", "Starting position"), heading, MatchOverlay.Align.Left);
        y += line * 1.35f;

        PuzzleSide you = spec.Solver == 1 ? spec.One : spec.Two;
        PuzzleSide opponent = spec.Solver == 1 ? spec.Two : spec.One;
        string first = spec.First == spec.Solver ? L("puzzle.you-start", "You go first.") : L("puzzle.opponent-start", "Opponent goes first.");
        string limit = F("puzzle.limit", "Action limit: {0}", spec.Limit);
        Text(new Rect(x, y, width, line * 1.05f), first + "  " + limit, small, MatchOverlay.Align.Left);
        y += line * 1.25f;
        string lines = DescribeSide(L("puzzle.you", "You"), you, zh) + "\n" + DescribeSide(L("puzzle.opponent", "Opponent"), opponent, zh);
        // Reserve the footer even when a workshop entry lists two full hands and boards.
        var view = new Rect(x, y, width, Mathf.Max(1f, area.yMax - y - line * 2.15f));
        float linesHeight = Mathf.Max(line, WrappedHeight(lines, wrap, width));
        if (linesHeight > view.height)
            linesHeight = Mathf.Max(line, WrappedHeight(lines, wrap, width - Mathf.Max(13f, line * .8f)));
        detailScroll.Layout(linesHeight, view.height, line * 1.6f);
        view = NativeScrollRail.Draw(Event.current, view, detailScroll, line);
        GUI.BeginGroup(view, new GUIContent(), hidden);
        try { Wrapped(new Rect(0, -detailScroll.Position, view.width, linesHeight), lines, wrap); }
        finally { GUI.EndGroup(); }

        // Play sits at the bottom right of the detail pane, above the footer hint.
        string playLabel = L("puzzle.play", "Play");
        float bw = ButtonWidth(playLabel, line), bh = line * 1.65f;
        var play = new Rect(area.xMax - bw, area.yMax - bh, bw, bh);
        if (Button(play, playLabel)) { NativePuzzleMode.PlaySelected(selected); return; }
        Text(new Rect(area.x, area.yMax - line * 1.1f, area.width - bw - line, line * 1f),
            L("puzzle.hint", "F12 opens this list from Home. Play on the board with clicks and drags as usual."), small, MatchOverlay.Align.Left);
    }

    private static string DescribeSide(string label, PuzzleSide side, bool zh)
    {
        var text = new StringBuilder();
        text.Append(label).Append(": ").Append(CardName(side.Hero));
        text.Append("  ").Append(side.Health).Append("/").Append(side.MaxHealth).Append(" HP");
        if (side.Armor > 0) text.Append("  +").Append(side.Armor).Append(zh ? " 护甲" : " Armor");
        text.Append("  ").Append(side.Mana).Append(zh ? " 法力" : " Mana");
        if (side.Frozen) text.Append(zh ? "  已冻结" : "  Frozen");
        if (side.Hand.Length > 0)
            text.Append("\n").Append(zh ? "手牌：" : "Hand: ").Append(string.Join(", ", side.Hand.Select(CardName).ToArray()));
        if (side.Board.Length > 0)
        {
            text.Append("\n").Append(zh ? "战场：" : "Board: ");
            for (int i = 0; i < side.Board.Length; i++)
            {
                if (i > 0) text.Append("; ");
                PuzzleUnit unit = side.Board[i];
                text.Append(CardName(unit.Card));
                try
                {
                    SabberStoneCore.Model.Card card = EngineCards.FromId(unit.Card);
                    if (card != null) text.Append(" ").Append(card[GameTag.ATK]).Append("/").Append(Math.Max(0, card[GameTag.HEALTH] - unit.Damage));
                }
                catch (Exception) { }
                if (!unit.Ready) text.Append(zh ? " 未就绪" : " not ready");
                if (unit.Frozen) text.Append(zh ? " 冻结" : " frozen");
                if (unit.Taunt == true) text.Append(zh ? " 嘲讽" : " taunt");
                if (unit.Shield == true) text.Append(zh ? " 圣盾" : " shield");
            }
        }
        if (side.Weapon != null) text.Append("\n").Append(zh ? "武器：" : "Weapon: ").Append(CardName(side.Weapon));
        if (side.Secrets.Length > 0) text.Append("\n").Append(zh ? "奥秘：" : "Secrets: ").Append(side.Secrets.Length);
        if (side.Quest != null) text.Append("\n").Append(zh ? "任务：" : "Quest: ").Append(CardName(side.Quest.Card)).Append(" (").Append(side.Quest.Progress).Append(")");
        if (side.Deck.Length > 0) text.Append("\n").Append(zh ? "牌库：" : "Deck: ").Append(side.Deck.Length).Append(zh ? " 张" : " card(s)");
        return text.ToString();
    }

    // ---- in-match HUD ---------------------------------------------------------------------------------------------

    private static void DrawHud(NativeMatch match)
    {
        NativePuzzleSetup setup = match.Puzzle;
        PuzzleSession session = match.PuzzleSession;
        SabberStoneCore.Model.Game game = match.Game;
        float h = Screen.height, w = Screen.width, line = Mathf.Max(9f, h * .0215f);
        Styles(Mathf.Max(8, Mathf.RoundToInt(line)));
        bool zh = Chinese();
        float pad = line * .75f, gap = line * .42f;
        float width = Mathf.Min(w * .4f, line * 36f), x = line * .8f, y = line * .8f;
        if (setup == null || session == null || game == null)
        {
            var loading = new Rect(x, y, width, line * 2.6f);
            GUI.DrawTexture(loading, panel); Outline(loading, Mathf.Max(2f, line * .08f));
            Text(loading, L("puzzle.starting", "Loading the puzzle board..."), body, MatchOverlay.Align.Center);
            return;
        }

        bool stopped = session.Stopped;
        bool solved = session.Status == "solved";
        string statusShort = stopped ? (solved ? PuzzleText.Status("solved", zh) : PuzzleText.Status("failed", zh))
            : !NativePuzzleMode.BoardPresented ? L("puzzle.starting", "Loading the puzzle board...")
            : game.CurrentPlayer.PlayerId == 2 ? L("puzzle.status.opponent", "Opponent is acting...") : L("puzzle.status.playing", "Your move");
        string statusDetail = stopped ? (solved ? F("puzzle.solved-detail", "Goal complete: {0}", GoalShort(setup.Opening.Goal, zh)) : PuzzleText.Reason(session.Reason, zh)) : "";
        string goal = PuzzleText.Goal(setup.Spec.Goal, zh);
        string metrics = F("puzzle.steps", "Steps: {0}/{1}", session.Steps, setup.Opening.Limit) + "    "
            + F("puzzle.turn", "Turn: {0}/{1}", game.Turn, setup.Opening.Goal.Turns);
        float inner = width - pad * 2f;
        float goalHeight = WrappedHeight(goal, wrap, inner);
        float detailHeight = stopped ? Mathf.Max(line * 1.05f, WrappedHeight(statusDetail, wrap, inner)) + line * .25f : 0f;
        float buttonsHeight = stopped ? line * 3.4f + gap : line * 1.7f;
        float height = pad * .55f + line * 1.5f + goalHeight + line * .2f + detailHeight + line * 1.25f + line * .25f + buttonsHeight + pad * .55f;
        var frame = new Rect(x, y, width, height);
        GUI.DrawTexture(frame, panel); Outline(frame, Mathf.Max(2f, line * .08f));

        float top = y + pad * .55f;
        Text(new Rect(x + pad, top, inner - line * 7.5f, line * 1.35f), setup.Spec.Title, title, MatchOverlay.Align.Left);
        heading.normal.textColor = stopped ? (solved ? Good : Bad) : Gold;
        Text(new Rect(x + pad + inner - line * 12f, top, line * 12f, line * 1.35f), statusShort, heading, MatchOverlay.Align.Right);
        top += line * 1.5f;
        Wrapped(new Rect(x + pad, top, inner, goalHeight), goal, wrap);
        top += goalHeight + line * .2f;
        if (stopped)
        {
            body.normal.textColor = solved ? Good : Bad;
            float dh = Mathf.Max(line * 1.05f, WrappedHeight(statusDetail, body, inner));
            Wrapped(new Rect(x + pad, top, inner, dh), statusDetail, body);
            body.normal.textColor = Soft;
            top += dh + line * .25f;
        }
        Text(new Rect(x + pad, top, inner, line * 1.15f), metrics, small, MatchOverlay.Align.Left);
        top += line * 1.25f + line * .25f;

        // Buttons: one row; actions collected first so drawing never mutates the match mid-frame.
        bool restart = false, undo = false, exit = false, next = false;
        float bx = x + pad;
        float bh = line * 1.7f;
        bool Row(string label, bool enabled = true)
        {
            float bw = ButtonWidth(label, line);
            if (bx + bw > x + pad + inner && bx > x + pad) { bx = x + pad; top += bh + gap; }
            bool clicked = Button(new Rect(bx, top, bw, bh), label, enabled);
            bx += bw + gap;
            return clicked;
        }
        if (!stopped)
        {
            if (Row(L("puzzle.restart", "Restart"))) restart = true;
            if (Row(L("puzzle.undo", "Undo"), session.CanUndo)) undo = true;
            if (Row(L("puzzle.exit", "Exit"))) exit = true;
        }
        else
        {
            if (Row(L("puzzle.play-again", "Play again"))) restart = true;
            if (Row(L("puzzle.undo-last", "Undo last step"), session.CanUndo)) undo = true;
            if (Row(L("puzzle.next", "Next puzzle"))) next = true;
            if (Row(L("puzzle.back-home", "Back to home"))) exit = true;
        }
        if (restart) NativePuzzleMode.Restart();
        else if (undo) NativePuzzleMode.Undo();
        else if (next) NativePuzzleMode.Next();
        else if (exit) NativePuzzleMode.Exit();
    }

    private static string GoalShort(PuzzleGoal goal, bool zh)
    {
        switch (goal.Type)
        {
            case "lethal": return zh ? "击败敌方英雄" : "lethal";
            case "clear": return zh ? "清空战场" : "clear the board";
            case "mirror": return zh ? "镜像战场" : "mirror the board";
            case "survive": return zh ? "存活" : "survive";
            case "position": return zh ? "指定局面" : "target position";
            default: return goal.Type;
        }
    }
}
#endif
