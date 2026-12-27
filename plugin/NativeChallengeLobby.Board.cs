#if ENGINE_SOURCE
using System;
using System.Linq;
using SoloStone.MatchLink;
using UnityEngine;

// User-facing commands remain in the opt-in game's existing lobby. The platform supplies
// only allowed formats and public player labels. The local collection never crosses the link.
internal static partial class NativeChallengeLobby
{
    private static GameObject lobbyBlocker;
    private static bool enterBoard;
    private static int applied, submittedDeck;
    private static Guid appliedBy, submittedBy;
    private static readonly PanelScroll deckScroll = new PanelScroll(), rivalScroll = new PanelScroll();
    private static string lastMode;
    private static int pointerCommand, pointerIndex;
    private static Guid pointerFrame;
    private const int FormatPress = 1, DeckPress = 2, ApplyPress = 3, RivalPress = 4,
        ConfirmPress = 5, DeclinePress = 6, RefreshPress = 7, ClosePress = 8, BoardPress = 9,
        QueuePress = 10, LeaveQueuePress = 11, DeckPagePress = 12, RivalPagePress = 13, ChoosePress = 14,
        EventPress = 15, EventRowPress = 16, EventCardsPress = 17, FindCardsPress = 18;
    private static bool browsing;

    internal static bool TakeEnterBoard()
    {
        bool accept = enterBoard && open && frame?.Page == LobbyPage.BoardReady;
        enterBoard = false;
        return accept;
    }

    private static void ClearBoardPanel()
    {
        ResetMenu();
        CancelPicker();
        if (lobbyBlocker != null) UnityEngine.Object.Destroy(lobbyBlocker);
        lobbyBlocker = null;
        enterBoard = false;
        pointerCommand = applied = submittedDeck = 0;
        browsing = false;
        submittedBy = appliedBy = Guid.Empty;
        deckScroll.Reset();
        rivalScroll.Reset();
        lastMode = null;
    }

    private static void EnsureLobbyBlocker()
    {
        if (lobbyBlocker == null)
        {
            // Use the same in-game input barrier as the existing stats panel. If the home
            // camera is unavailable, keyboard actions still work and mouse input is disabled.
            try
            {
                Component owner = Box.Get();
                if (owner == null) owner = BnetBar.Get();
                Camera camera = owner == null ? null : NativeUiTree.PhoneOrLayerCameraOf(owner.gameObject);
                if (camera != null)
                {
                    lobbyBlocker = CameraUtils.CreateInputBlocker(camera, "SoloStoneFriendLobby", owner, owner, 10f);
                    if (lobbyBlocker != null) lobbyBlocker.layer = owner.gameObject.layer;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { NativeProfileSelector.Log("DIRECT_LOBBY input " + ex.GetType().Name); }
        }
    }

    private static void UpdateBoardPanel(LobbyFrame next)
    {
        if (next.Page == LobbyPage.Legacy) { ResetMenu(); return; }
        if (legacyControls) EnsureLobbyBlocker();
        if (next.Page != LobbyPage.Friends) return;
        if (next.Mode != lastMode)
        {
            lastMode = next.Mode;
            browsing = false;
            bool wild = next.Mode == GameFormats.Name(2) || next.Mode == GameFormats.Name(3);
            local = LocalLadder.Profile.CustomDecks.Where(d => d.Cards?.Count > 0 &&
                d.Format != LocalProfile.ClassicFormat && (wild || d.Format != LocalProfile.WildFormat))
                .OrderByDescending(d => wild && d.Format == LocalProfile.WildFormat).ToArray();
            applied = submittedDeck = 0;
            submittedBy = appliedBy = Guid.Empty;
            deck = local.Length > 0 ? 1 : 0;
            deckScroll.Reset();
        }
        if (frame != null && !next.Targets.SequenceEqual(frame.Targets))
        {
            // Preserve the highlighted friend, not the list index, across presence updates.
            string previous = player < frame.Targets.Length ? frame.Targets[player] : null;
            int same = previous == null ? -1 : Array.IndexOf(next.Targets, previous);
            player = same < 0 ? 0 : same;
            rivalScroll.Reveal(player);
        }
        if (submittedDeck > 0 && next.SelectedBy == submittedBy && submittedBy != Guid.Empty)
        {
            applied = submittedDeck;
            appliedBy = submittedBy;
        }
        if (next.Nonce != submittedBy)
        {
            submittedDeck = 0;
            submittedBy = Guid.Empty;
        }
        if (!next.DeckSelected || appliedBy != next.SelectedBy)
        {
            applied = 0;
            appliedBy = Guid.Empty;
        }
    }

    private static bool Applied => frame.DeckSelected && appliedBy != Guid.Empty && frame.SelectedBy == appliedBy &&
        applied > 0 && applied == deck && deck <= local.Length;
    private static void TickBoardPanel(string directory, float now)
    {
        TickMenu();
        if (!open || frame == null) return;
        if (openPicker)
        {
            openPicker = false;
            BeginPicker(directory);
            return;
        }
        int command = pointerFrame == frame.Nonce ? pointerCommand : 0;
        int index = pointerIndex;
        pointerCommand = 0;
        if (command == ClosePress) { Hide(); return; }
        if (frame.Page == LobbyPage.BoardReady)
        {
            if (command == BoardPress || Input.GetKeyDown(KeyCode.Space)) enterBoard = true;
            return;
        }
        if (!frame.Ready || frame.Nonce == sent) return;
        if (frame.Page == LobbyPage.Tournament)
        {
            if (command == EventRowPress) Send(directory,LobbyIntent.EventRow,index);
            else if (command == EventCardsPress) ShowCollectionPage(directory);
            else if (command == FindCardsPress)
            {
                Hide();
                if (SceneMgr.Get().GetMode() != SceneMgr.Mode.COLLECTIONMANAGER)
                    NativeUIProbe.Navigate(SceneMgr.Mode.COLLECTIONMANAGER);
            }
            return;
        }
        if (frame.Page == LobbyPage.Queued)
        {
            if (command == LeaveQueuePress || Input.GetKeyDown(KeyCode.Backspace)) Send(directory, LobbyIntent.LeaveQueue);
            return;
        }
        if (frame.Page == LobbyPage.Finished)
        {
            if (command == RefreshPress || Input.GetKeyDown(KeyCode.R)) Send(directory, LobbyIntent.Refresh);
            return;
        }
        if (frame.Page != LobbyPage.Friends) return;
        bool invited = frame.Invitation.Length != 0;
        if (!invited && (command == EventPress || Input.GetKeyDown(KeyCode.T)))
        { Send(directory,LobbyIntent.Tournament); return; }
        if (confirm != Guid.Empty && now > confirmUntil) { confirm = Guid.Empty; hint = ""; }
        int mode = command == FormatPress ? index : Input.GetKeyDown(KeyCode.Alpha1) ? 0 :
            Input.GetKeyDown(KeyCode.Alpha2) ? 1 : Input.GetKeyDown(KeyCode.Alpha3) ? 2 :
            Input.GetKeyDown(KeyCode.Alpha4) ? 3 : -1;
        if (mode >= 0 && GameFormats.CanChange(frame, mode) && frame.Mode != GameFormats.Name(mode))
        {
            confirm = Guid.Empty;
            Send(directory, LobbyIntent.ChangeFormat, mode);
            return;
        }
        if ((command == RefreshPress || Input.GetKeyDown(KeyCode.R)) && !invited)
        { Send(directory, LobbyIntent.Refresh); return; }
        if ((command == DeclinePress || Input.GetKeyDown(KeyCode.Backspace)) && invited)
        { Send(directory, LobbyIntent.Decline); return; }
        int horizontal = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
        int vertical = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
        if (!invited && (vertical != 0 || command == RivalPress || command == RivalPagePress))
        {
            player = Mathf.Clamp(command == RivalPress || command == RivalPagePress ? index : player + vertical, 0, Math.Max(0, frame.Targets.Length - 1));
            rivalScroll.Reveal(player, command == RivalPagePress);
            confirm = Guid.Empty;
            hint = "";
        }
        if (frame.CanUseDeck && command == ChoosePress && index >= 1 && index <= local.Length)
        {
            UseDeck(directory, frame.Nonce, local[index - 1]);
            return;
        }
        if (frame.CanUseDeck && local.Length > 0 && (command == DeckPress || command == DeckPagePress || horizontal != 0))
        {
            browsing = true;
            deck = command == DeckPress || command == DeckPagePress ? Mathf.Clamp(index, 1, local.Length) :
                1 + (deck - 1 + horizontal + local.Length) % local.Length;
            deckScroll.Reveal(deck - 1, command == DeckPagePress);
            confirm = Guid.Empty;
            hint = "";
        }
        if (frame.CanUseDeck && deck > 0 && (command == ApplyPress || Input.GetKeyDown(KeyCode.D)))
        {
            UseDeck(directory, frame.Nonce, local[deck - 1]);
            return;
        }
        if (frame.CanQueue && !invited && Applied && (command == QueuePress || Input.GetKeyDown(KeyCode.Q)))
        {
            confirm = Guid.Empty;
            Send(directory, LobbyIntent.JoinQueue);
            return;
        }
        // Enter belongs to the client's chat. The board route uses Space or a mouse button.
        if (!(command == ConfirmPress || Input.GetKeyDown(KeyCode.Space))) return;
        if (!Applied) { hint = "请先选择并确认本次使用的套牌。"; return; }
        if (!frame.Incoming && (invited || frame.Targets.Length == 0)) return;
        if (confirm == Guid.Empty)
        {
            var prompt = frame;
            int rival = player;
            var action = prompt.Matched ? "确认准备" : prompt.Incoming ? "接受约战" : "发起约战";
            string name = prompt.Incoming ? prompt.Invitation : prompt.Targets[rival];
            if (Ask(directory, prompt, action, name + "\n" + prompt.Mode + "  ·  " + local[deck - 1].Name,
                action, () =>
                {
                    if (!open || frame != prompt || !Applied || sent == prompt.Nonce) return;
                    if (prompt.Incoming) Send(directory, LobbyIntent.Accept);
                    else Send(directory, LobbyIntent.Invite, rival);
                })) return;
        }
        if (confirm != frame.Nonce || now > confirmUntil)
        {
            confirm = frame.Nonce;
            confirmUntil = now + 6;
            hint = "请核对模式和好友，六秒内再次确认。";
            return;
        }
        if (frame.Incoming) Send(directory, LobbyIntent.Accept);
        else Send(directory, LobbyIntent.Invite, player);
    }

    // All controls use explicit rectangles so rendering never changes the pointer target.
    // Queue a typed request for the next Update instead of sending twice from OnGUI.
    private static void DrawBoardPanel()
    {
        var original = GUI.color;
        bool originalEnabled = GUI.enabled;
        try
        {
            float u = Mathf.Min(Screen.width / 54f, Screen.height / 32f);
            float left = (Screen.width - 49 * u) / 2, top = (Screen.height - 27 * u) / 2;
            Rect Area(float x, float y, float w, float h) => new Rect(left + x * u, top + y * u, u * w, u * h);
            var fg = new Color(.93f, .97f, 1f);
            var muted = new Color(.67f, .77f, .83f);
            var mint = new Color(.45f, .91f, .78f);
            var gold = new Color(1f, .81f, .45f);
            void Fill(Rect rect, Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
            }
            string Safe(string value) => (value ?? "").Replace('<', '＜').Replace('>', '＞').Replace('\r', ' ').Replace('\n', ' ');
            var caption = new GUIStyle(GUI.skin.label)
            {
                clipping = TextClipping.Clip, wordWrap = false,
                fontSize = Math.Max(10, (int)(u * .78f))
            };
            caption.normal.textColor = Color.white;
            void Label(float x, float y, float w, string value, Color color, float size = .75f)
            {
                GUI.color = color;
                caption.fontSize = Math.Max(10, (int)(size * u));
                GUI.Label(Area(x, y, w, 1.55f), Safe(value), caption);
            }
            var choice = new GUIStyle(GUI.skin.button)
            {
                fontSize = Math.Max(10, (int)(.75f * u)), clipping = TextClipping.Clip,
                wordWrap = false
            };
            void Key(float x, float y, float w, string label, int command, int index = 0, bool enabled = true, bool selected = false)
            {
                GUI.color = enabled ? (selected ? mint : fg) : muted;
                GUI.enabled = originalEnabled && enabled && Application.isFocused && lobbyBlocker != null;
                if (GUI.Button(Area(x, y, w, 1.85f), Safe(label), choice))
                {
                    pointerCommand = command;
                    pointerIndex = index;
                    pointerFrame = frame.Nonce;
                }
                GUI.enabled = originalEnabled;
            }
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, .55f));
            Fill(Area(0, 0, 49, 27), new Color(.035f, .085f, .12f, .986f));
            Fill(Area(0, 0, 49, .14f), mint);
            Label(1.1f, .8f, 11, "好友对战", fg, 1.12f);
            Key(42, .65f, 5.9f, "关闭  F6", ClosePress);
            if (frame.Page != LobbyPage.Friends)
            {
                Label(3, 8, 43, frame.Self, mint, 1.1f);
                Label(3, 10.2f, 43, frame.Deck, muted);
                if (frame.Page == LobbyPage.BoardReady)
                    Key(3, 14, 18, "进入棋盘    F10", BoardPress, selected: true);
                else if (frame.Page == LobbyPage.Queued)
                {
                    Label(3, 5.5f, 43, frame.Mode, gold);
                    Key(3, 14, 18, "取消匹配    Backspace", LeaveQueuePress, enabled: frame.Ready && sent != frame.Nonce);
                }
                else if (frame.Page == LobbyPage.Finished)
                    Key(3, 14, 18, "返回约战    R", RefreshPress, selected: true);
                return;
            }
            bool pending = sent == frame.Nonce || !frame.Ready;
            bool invited = frame.Invitation.Length != 0;
            // Browse without implicitly choosing a deck or a rival. Snap the viewport to
            // whole buttons and leave the scrollbar gutter outside their hit rectangles.
            int FirstRow(PanelScroll scroll, int count, float x, ref float width)
            {
                float row = 2.04f * u;
                Rect area = Area(x, 9.12f, width, 5 * 2.04f);
                scroll.Layout(count * row, area.height, u * 1.1f, row);
                Rect view = NativeScrollRail.Draw(Event.current, area, scroll, u,
                    Application.isFocused && lobbyBlocker != null);
                width = view.width / u;
                return Mathf.Clamp(Mathf.RoundToInt(scroll.Position / row), 0, Math.Max(0, count - 5));
            }
            Label(11.5f, .85f, 30, frame.Self, muted, .62f);
            for (int n = 0; n < GameFormats.Count; n++)
            {
                bool current = frame.Mode == GameFormats.Name(n);
                Key(1.2f + 11.7f * n, 3.05f, 11.15f, (current ? "✓  " : "") + (n + 1) + "  " + GameFormats.Name(n),
                    FormatPress, n, !pending && GameFormats.CanChange(frame, n), current);
            }
            Label(1.2f, 5.4f, 46, frame.Mode + "    /    " + frame.Deck, gold, .82f);
            Label(1.2f, 7.35f, 20, "我的收藏   " + deck + " / " + local.Length, mint);
            Label(25.1f, 7.35f, 22, invited ? "本次邀请" : "在线玩家   " + frame.Targets.Length, mint);
            float deckWidth = 22.35f;
            int first = FirstRow(deckScroll, local.Length, 1.2f, ref deckWidth);
            if (local.Length == 0) Label(1.2f, 10.2f, 22, "请回收藏保存合规套牌", muted);
            for (int j = first; j < Math.Min(first + 5, local.Length); j++)
                Key(1.2f, 9.12f + 2.04f * (j - first), deckWidth, (deck == j + 1 ? "▶  " : "") + local[j].Name,
                    DeckPress, j + 1, !pending && frame.CanUseDeck, deck == j + 1);
            if (invited)
            {
                Label(25.1f, 9.4f, 22.5f, frame.Invitation.Split('·').First(), fg, .86f);
                Label(25.1f, 11.3f, 22.5f, frame.Invitation.Split('·').Last(), muted, .6f);
                Label(25.1f, 13.3f, 22, frame.Incoming ? "确认当前模式与套牌后接受" :
                    frame.CanUseDeck ? "等待中 · 可选其他套牌并应用" : "正在等待对方确认…", gold);
                Key(25.1f, 17, 11, frame.Matched ? "取消匹配" : frame.Incoming ? "拒绝" : "撤回邀请", DeclinePress, enabled: !pending);
            }
            else
            {
                float rivalWidth = 22.5f;
                int from = FirstRow(rivalScroll, frame.Targets.Length, 25.1f, ref rivalWidth);
                if (frame.Targets.Length == 0) Label(25.1f, 10, 22, "暂无空闲好友，请稍后刷新", muted);
                for (int j = from; j < Math.Min(from + 5, frame.Targets.Length); j++)
                {
                    var target = frame.Targets[j];
                    int split = target.LastIndexOf("    hou-", StringComparison.Ordinal);
                    string name = split > 0 ? target.Substring(0, split) + "  ·  " + target.Substring(target.Length - 6) : target;
                    Key(25.1f, 9.12f + 2.04f * (j - from), rivalWidth, (j == player ? "▶  " : "") + name,
                        RivalPress, j, !pending, j == player);
                }
                if (frame.Targets.Length > 5)
                {
                    Key(25.1f, 19.7f, 5.5f, "上一页", RivalPagePress, Math.Max(0, from - 5), from > 0 && !pending);
                    Key(31f, 19.7f, 5.5f, "下一页", RivalPagePress, from + 5, from + 5 < frame.Targets.Length && !pending);
                    Label(37.1f, 19.85f, 10.5f, (player + 1) + " / " + frame.Targets.Length, muted);
                }
                else if (frame.Targets.Length > 0) Label(25.1f, 19.4f, 22.6f, frame.Targets[player], muted, .57f);
            }
            Key(1.2f, 19.7f, 5.5f, "上一页", DeckPagePress, first - 4, first > 0 && frame.CanUseDeck && !pending);
            Key(7.1f, 19.7f, 5.5f, "下一页", DeckPagePress, first + 6, first + 5 < local.Length && frame.CanUseDeck && !pending);
            Key(13, 19.7f, 10.55f, Applied ? "已应用" : "使用这套牌 D", ApplyPress, enabled: deck > 0 && frame.CanUseDeck && !pending, selected: Applied);
            if (!invited) Key(25.1f, 21.9f, 7, "刷新  R", RefreshPress, enabled: !pending);
            bool canConfirm = !pending && Applied && (frame.Incoming || !invited && frame.Targets.Length > 0);
            string title = frame.Matched ? "确认准备" : frame.Incoming ? "接受约战" : "发起约战";
            if (!invited || frame.Incoming)
                Key(33, 21.9f, 14.6f, (confirm == frame.Nonce ? "再次确认" : title) + "  ·  空格", ConfirmPress,
                    enabled: canConfirm, selected: canConfirm);
            if (frame.CanQueue)
                Key(1.2f, 21.9f, 22.35f, "快速匹配    Q", QueuePress, enabled: !pending && Applied, selected: Applied);
            else Label(1.2f, 22.2f, 22.4f, "← → 选牌     ↑ ↓ 选人", muted);
            Label(1.2f, 24.4f, 46, lobbyBlocker == null ? "当前仅支持键盘。数字 1–4 选模式，D 应用，空格确认。" :
                hint.Length > 0 ? hint : "切换模式后重新选牌。邀请发出以后，模式暂时锁定。", gold);
        }
        finally { GUI.enabled = originalEnabled; GUI.color = original; }
    }
}
#endif
