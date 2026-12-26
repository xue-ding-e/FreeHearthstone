#if ENGINE_SOURCE
using System;
using System.IO;
using System.Linq;
using SoloStone.MatchLink;
using UnityEngine;
using SabberStoneCore.Actions;
using Catalog = SabberStoneCore.Model.Cards;

// All networking and the private device identity stay in the opted-in desktop companion.
// Only the deck the user explicitly chooses is exported. Never publish the entire local collection.
internal static partial class NativeChallengeLobby
{
    private static LobbyFrame frame;
    private static LocalCustomDeck[] local = Array.Empty<LocalCustomDeck>();
    private static float nextRead, confirmUntil, sentAt;
    private static bool open;
    private static int player, deck;
    private static Guid sent, confirm;
    private static string hint = "";
    private static GUIStyle style;
    private static string reported;
    private static float peekAt;
    private static string lastOffer = "";
    private static bool wasReady;
    private static float buttonUntil, reopenUntil;
    internal static bool FriendButtonAvailable => buttonUntil > Time.realtimeSinceStartup &&
        ClientBridge.CurrentMatch == null && ClientBridge.LinkedMenuIdle();
    internal static void OpenFromFriendButton()
    {
        if (FriendButtonAvailable && Application.isFocused)
            reopenUntil = Time.realtimeSinceStartup + 3f;
    }

    private const string DialogId = "freehearthstone.linked.friends";
    private static Guid shown;
    private static float dialogUntil;
    private static bool enterWhenReady;
    private static string Plain(string text) => (text ?? "").Replace('<', '＜').Replace('>', '＞');

    private static LobbyFrame Fresh(string directory)
    {
        var file = new FileInfo(Path.Combine(directory, SeatChannel.LobbyDisplay));
        return !file.Exists || Math.Abs((DateTime.UtcNow - file.LastWriteTimeUtc).TotalSeconds) > 7
            ? null : SeatChannel.ReadLobby(directory);
    }

    // The native popup only confirms a specific view. It never submits a later selection from a
    // changed list, a replacement invitation or a stale session. F6 remains the keyboard fallback.
    private static bool Ask(string directory, LobbyFrame view, string title, string body, string action, Action confirmed)
    {
        if (shown != Guid.Empty || DialogManager.Get() == null) return false;
        var nonce = view.Nonce;
        shown = nonce;
        dialogUntil = Time.realtimeSinceStartup + 30f;
        try
        {
            var popup = new AlertPopup.PopupInfo
            {
                m_id = DialogId, m_headerText = title, m_showAlertIcon = false, m_keyboardEscIsCancel = true,
                m_text = Plain(body), m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_confirmText = action, m_cancelText = "取消",
                m_responseCallback = (response, _) =>
                {
                    if (shown != nonce) return;
                    shown = Guid.Empty;
                    if (response != AlertPopup.Response.CONFIRM || ClientBridge.CurrentMatch != null) return;
                    try
                    {
                        var current = Fresh(directory);
                        if (NativeLinkedRejoin.CurrentPrompt(nonce, current?.Nonce ?? Guid.Empty,
                            current != null && Time.realtimeSinceStartup <= dialogUntil, Application.isFocused))
                            confirmed();
                        else hint = "邀请或套牌已变化，请重新确认。";
                    }
                    catch (Exception e) when (e is not OutOfMemoryException)
                    { hint = "本次约战已变化，未提交操作。"; }
                }
            };
            if (DialogManager.Get().ShowUniquePopup(popup)) return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        { NativeProfileSelector.Log("LINK_DIALOG unavailable " + e.GetType().Name); }
        shown = Guid.Empty;
        return false;
    }

    private static void ClosePrompt()
    {
        if (shown == Guid.Empty) return;
        shown = Guid.Empty;
        try { DialogManager.Get()?.DismissAlertOrRemoveFromQueue(DialogId); }
        catch (Exception e) when (e is not OutOfMemoryException) { }
    }

    private static void NotifyAtHome(string directory)
    {
        float now = Time.realtimeSinceStartup;
        if (now < peekAt || !Application.isFocused) return;
        peekAt = now + .75f;
        if (!ClientBridge.LinkedMenuIdle()) return;
        try
        {
            var latest = Fresh(directory);
            if (latest == null || latest.Page == LobbyPage.Legacy)
            { lastOffer = ""; wasReady = false; buttonUntil = 0; return; }
            buttonUntil = now + 1.5f;
            bool ready = latest.Page == LobbyPage.BoardReady;
            string request = latest.Incoming ? latest.Invitation : "";
            if (ready && !wasReady) ClientBridge.LinkedLobbyNotice(true);
            else if (request.Length > 0 && request != lastOffer &&
                !Ask(directory, latest, latest.Matched ? "匹配成功" : "收到约战", request + "\n" + latest.Mode + "  ·  选好套牌后再确认开局。",
                    "选择套牌", () => reopenUntil = Time.realtimeSinceStartup + 3f))
                ClientBridge.LinkedLobbyNotice(false);
            lastOffer = request;
            wasReady = ready;
        }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { }
    }

    // True while the companion reports a linked match whose board is expected ready or being
    // re-synchronised. Used to answer a failed F10/F11 with "syncing" instead of "no match".
    internal static bool BoardExpected(string directory)
    {
        return LobbyPageOf(directory) is LobbyPage.BoardReady or LobbyPage.BoardOpen or LobbyPage.Preparing or LobbyPage.Interrupted;
    }

    // A resumed match that already finished has no live board; F6 shows the settled state and R
    // returns to the friend lobby. Tells a failed F10/F11 apart from "no match here".
    internal static bool MatchFinished(string directory) => LobbyPageOf(directory) == LobbyPage.Finished;

    private static LobbyPage? LobbyPageOf(string directory)
    {
        try
        {
            var path = Path.Combine(directory, SeatChannel.LobbyDisplay);
            if (!File.Exists(path) || Math.Abs((DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds) > 7) return null;
            return SeatChannel.ReadLobby(directory).Page;
        }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { return null; }
    }

    internal static void Hide()
    {
        ClosePrompt();
        enterWhenReady = false;
        reopenUntil = 0;
        ClearBoardPanel();
        invalidated = false;
        open = false;
        frame = null;
        sent = confirm = Guid.Empty;
        local = Array.Empty<LocalCustomDeck>();
    }

    internal static string Share(LocalCustomDeck source)
    {
        int Db(string card)
        {
            int db = Catalog.FromId(card)?.AssetId ?? 0;
            if (db <= 0) throw new InvalidDataException("unknown_card");
            return db;
        }
        int format = source.Format == LocalProfile.ClassicFormat ? 3 : source.Format == LocalProfile.WildFormat ? 1 : 2;
        // Only the selected deck leaves the game. Unknown future skins fall back to
        // the class hero instead of making the deck invalid on an older host.
        string chosen = LocalLadder.Profile?.DeckHero(source.Id, source.Hero, new System.Random()) ?? source.HeroSkin;
        var skin = SabberStoneCore.Loader.ConstructedIds.Lookup(chosen);
        int heroDbf = skin != null && skin.Portrait && skin.Target == source.Hero ? skin.Dbf : Db(source.Hero);
        return DeckCodeText.Write(format, heroDbf, source.Cards.Where(c => !FabledRules.IsCompanion(c))
            .GroupBy(Db).Select(g => (g.Key, g.Count())), source.Sideboards.SelectMany(s =>
            s.Cards.GroupBy(Db).Select(g => (g.Key, g.Count(), Db(s.Source)))));
    }

    internal static bool Tick(string directory)
    {
        if (shown != Guid.Empty)
        {
            if (Time.realtimeSinceStartup > dialogUntil || ClientBridge.CurrentMatch != null) ClosePrompt();
            return true;
        }
        if (Picking) return UpdatePicker();
        bool resume = TryResumeFriends();
        bool native = reopenUntil > Time.realtimeSinceStartup && ClientBridge.LinkedMenuIdle();
        if (resume || native || Input.GetKeyDown(KeyCode.F6))
        {
            reopenUntil = 0;
            if (open) { if (!resume) Hide(); return true; }
            if (!ClientBridge.LinkedMenuIdle()) return false;
            open = true;
            deck = player = 0;
            nextRead = 0;
            hint = "";
            local = LocalLadder.Profile.CustomDecks.Where(d => d.Cards?.Count > 0).ToArray();
        }
        if (!open) { NotifyAtHome(directory); return false; }
        if (Input.GetKeyDown(KeyCode.F9) || Input.GetKeyDown(KeyCode.F7) || !ClientBridge.LinkedMenuIdle()
            || ClientBridge.CurrentMatch != null)
        {
            Hide();
            return false;
        }
        float now = Time.realtimeSinceStartup;
        try
        {
            if (now >= nextRead)
            {
                nextRead = now + .25f;
                var path = Path.Combine(directory, SeatChannel.LobbyDisplay);
                if (!File.Exists(path) || Math.Abs((DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds) > 7)
                {
                    ResetMenu();
                    frame = null;
                    hint = File.Exists(Path.Combine(directory, SeatChannel.Display))
                        ? "正在同步对局，请稍候。" : "请先完成登录。若已登录，请等待助手上线。";
                    return true;
                }
                var next = SeatChannel.ReadLobby(directory);
                if (next.Page == LobbyPage.BoardReady && enterWhenReady)
                {
                    enterBoard = true;
                    enterWhenReady = false;
                }
                if (next.Page == LobbyPage.Finished || next.Page == LobbyPage.Friends &&
                    next.Ready && next.Invitation.Length == 0 && next.Nonce != sent)
                    enterWhenReady = false;
                if (frame == null || frame.Nonce != next.Nonce)
                {
                    UpdateBoardPanel(next);
                    player = Mathf.Clamp(player, 0, Math.Max(0, next.Targets.Length - 1));
                    sent = confirm = Guid.Empty;
                    hint = invalidated ? "约战已变化，未发送套牌。请重新选择。" : "";
                    invalidated = false;
                }
                frame = next;
                reported = null;
            }
            if (frame == null || !Application.isFocused) return true;
            if (frame.Page != LobbyPage.Legacy)
            {
                TickBoardPanel(directory, now);
                return true;
            }
            if (!frame.Ready) return true;
            if (sent == frame.Nonce)
            {
                if (now - sentAt > 4) hint = "请在桌面窗口查看处理结果，或按 F6 重新打开。";
                return true;
            }
            int vertical = Input.GetKeyDown(KeyCode.DownArrow) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) ? -1 : 0;
            int horizontal = Input.GetKeyDown(KeyCode.RightArrow) ? 1 : Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : 0;
            if (vertical != 0 || horizontal != 0)
            {
                confirm = Guid.Empty;
                player = Mathf.Clamp(player + vertical, 0, Math.Max(0, frame.Targets.Length - 1));
                deck = (deck + horizontal + local.Length + 1) % (local.Length + 1);
                hint = "";
            }
            if (Input.GetKeyDown(KeyCode.R) && frame.Invitation.Length == 0)
                Send(directory, LobbyIntent.Refresh);
            else if (Input.GetKeyDown(KeyCode.Backspace) && frame.Invitation.Length > 0)
                Send(directory, LobbyIntent.Decline);
            else if (Input.GetKeyDown(KeyCode.D) && deck > 0 && frame.CanUseDeck)
                Send(directory, LobbyIntent.UseDeck, -1, Share(local[deck - 1]));
            else if (Input.GetKeyDown(KeyCode.Return) && (frame.Incoming || frame.Invitation.Length == 0 && frame.Targets.Length > 0))
            {
                if (confirm != frame.Nonce || now > confirmUntil)
                {
                    confirm = frame.Nonce; confirmUntil = now + 4;
                    hint = "使用上方已选套牌。四秒内再次按回车" + (frame.Incoming ? "接受约战。" : "发出约战。");
                }
                else if (frame.Incoming) Send(directory, LobbyIntent.Accept);
                else Send(directory, LobbyIntent.Invite, player);
            }
            if (confirm != Guid.Empty && now > confirmUntil) { confirm = Guid.Empty; hint = ""; }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            string reason = error.GetType().Name;
            if (reason != reported) NativeProfileSelector.Log("DIRECT_LOBBY refused " + reason);
            reported = reason;
            hint = "操作未完成。请核对套牌、联机界面和当前模式。";
            nextRead = now + 1;
            sent = confirm = Guid.Empty;
        }
        return true;
    }

    private static void Send(string directory, LobbyIntent intent, int index = -1, string code = "")
    {
        SeatChannel.SendLobby(directory, frame, intent, index, code);
        if (intent is LobbyIntent.Invite or LobbyIntent.Accept) enterWhenReady = true;
        else if (intent == LobbyIntent.Decline) enterWhenReady = false;
        sent = frame.Nonce;
        sentAt = Time.realtimeSinceStartup;
        hint = "已提交，等待确认…";
    }

    internal static void Draw()
    {
        if (!open || shown != Guid.Empty || Picking || panel != null) return;
        if (frame?.Page != LobbyPage.Legacy && !legacyControls && frame != null) return;
        if (frame != null && frame.Page != LobbyPage.Legacy)
        {
            DrawBoardPanel();
            return;
        }
        if (Event.current.type != EventType.Repaint) return;
        Color original = GUI.color;
        try
        {
            float unit = Mathf.Clamp(Mathf.Min(Screen.width / 60f, Screen.height / 34f), 10f, 38f);
            int px = (int)(unit * .81f);
            if (style == null || style.fontSize != px)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = px, clipping = TextClipping.Clip, wordWrap = false };
                style.normal.textColor = Color.white;
            }
            float width = Mathf.Min(unit * 49f, Screen.width - unit * 3), left = (Screen.width - width) / 2;
            int rows = frame == null ? 5 : frame.Invitation.Length != 0 ? 11 : 10 + Math.Min(7, frame.Targets.Length);
            float panel = Mathf.Min(26 * unit, (rows * 1.48f + 1.2f) * unit);
            float y = (Screen.height - panel) / 2;
            var focus = new Color(.55f, .94f, .80f);
            GUI.color = new Color(.025f, .074f, .113f, .985f);
            GUI.DrawTexture(new Rect(left, y, width, panel), Texture2D.whiteTexture);
            y += unit;
            void Line(string text, Color color)
            {
                GUI.color = color;
                GUI.Label(new Rect(left + unit, y, width - unit * 2, unit * 1.48f), text.Replace('<', '＜').Replace('>', '＞'), style);
                y += unit * 1.48f;
            }
            Line("好友约战     F6 关闭     F9 对局     F7 畅玩设置     F11 继续上一局", focus);
            if (frame != null)
            {
                Line(frame.Self, Color.white);
                Line("当前  " + frame.Mode + "    /    " + frame.Deck, focus);
                if (frame.CanUseDeck)
                    Line("← → 收藏套牌    " + (deck == 0 ? "使用桌面选择" : local[deck - 1].Name) +
                        (deck == 0 ? "" : "    D 应用"), Color.white);
                if (frame.Invitation.Length > 0)
                {
                    Line(frame.Invitation, focus);
                    Line(frame.Incoming ? "回车接受    Backspace 拒绝" : "等待对方回应    Backspace 撤回", Color.white);
                }
                else
                {
                    Line("↑ ↓ 选择玩家     回车约战     R 刷新", focus);
                    if (frame.Targets.Length == 0) Line("当前没有可邀请的玩家。", Color.white);
                    for (int i = player / 7 * 7; i < Math.Min(frame.Targets.Length, player / 7 * 7 + 7); i++)
                        Line((i == player ? "▶   " : "      ") + frame.Targets[i], i == player ? focus : Color.white);
                }
            }
            if (hint.Length > 0) Line(hint, new Color(1f, .78f, .44f));
        }
        finally { GUI.color = original; }
    }
}
#endif
