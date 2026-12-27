#if ENGINE_SOURCE
using System;
using System.Linq;
using System.Globalization;
using SoloStone.MatchLink;
using UnityEngine;

internal static partial class NativeChallengeLobby
{
    private enum Section { Main, Modes, Friends, Decks }
    private static Section section;
    private const int Rows = 5;
    private static int offset;
    private static NativePlayerPanel panel;
    private static string panelKey;
    private static bool legacyControls;
    private static bool openPicker;

#if ISOLATED_VALIDATION
    internal static NativePlayerPanel ValidationPanel => panel;
    internal static bool ValidationPress(string key)
    {
        if (key == "friends-open" && !open && FriendButtonAvailable)
        {
            OpenFromFriendButton();
            return reopenUntil > Time.realtimeSinceStartup;
        }
        if (key == "picker-play" && Picking && pickerButton != null &&
            pickerButton.gameObject.activeInHierarchy && pickerButton.IsEnabled(UIEventType.RELEASE))
        {
            // The release can synchronously complete selection and unbind pickerButton.
            var button = pickerButton;
            button.TriggerOver(); button.TriggerPress(); button.TriggerTap();
            button.TriggerRelease(); button.TriggerReleaseAll(true); button.TriggerOut();
            return true;
        }
        if (key.StartsWith("tile-", StringComparison.Ordinal) && Picking && int.TryParse(key.Substring(5), out int index)
            && index >= 0 && index < local.Length)
        {
            var tile = UnityEngine.Object.FindObjectsByType<CollectionDeckBoxVisual>(FindObjectsSortMode.None)
                .SingleOrDefault(item => item.GetDeckID() == local[index].Id && item.GetCollectionDeck()?.ID == local[index].Id &&
                    item.gameObject.activeInHierarchy && item.IsEnabled() && item.CanSelectDeck() && item.IsDeckPlayable() &&
                    item.GetComponent<BoxCollider>()?.enabled == true);
            if (tile == null) return false;
            tile.TriggerOver(); tile.TriggerPress(); tile.TriggerTap();
            tile.TriggerRelease(); tile.TriggerReleaseAll(true); tile.TriggerOut();
            return true;
        }
        return panel?.Request(key) == true;
    }
#endif

    private static void ResetMenu()
    {
        NativePlayerPanel.Dispose(ref panel);
        eventClockLabel=null;
        section = Section.Main;
        offset = 0;
        legacyControls = openPicker = false;
        panelKey = null;
    }

    private static void Page(Section next, int first = 0)
    {
        section = next;
        offset = Math.Max(0, first);
        panelKey = null;
    }

    private static void Back()
    {
        if (frame?.Page == LobbyPage.Tournament && offset>0) {Page(Section.Main);return;}
        if (section == Section.Main) Hide();
        else Page(Section.Main);
    }

    private static string Short(string value, int limit = 17)
    {
        value = NativePlayerPanel.Safe(value);
        var body = new StringInfo(value);
        return body.LengthInTextElements <= limit ? value : body.SubstringByTextElements(0, limit - 1) + "…";
    }

    // The native menu and keyboard route through exactly the same nonce-checked
    // intent handlers. Only rebuild on a visual change, never on a heartbeat.
    private static void TickMenu()
    {
        if (legacyControls) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
        if (section != Section.Main && (frame.Page != LobbyPage.Friends ||
            frame.Invitation.Length > 0 && section is Section.Friends or Section.Modes)) Page(Section.Main);
        string key = string.Join(":", frame.Nonce, section, offset, player, deck, Applied, sent, hint);
        try
        {
            if (panel != null && key == panelKey)
            {
                if (frame.Page == LobbyPage.Tournament) UpdateEventClock();
                panel.Tick();
                return;
            }
            NativePlayerPanel.Dispose(ref panel);
            panelKey = key;
            var title = section switch
            {
                Section.Modes => "对战模式", Section.Friends => "选择好友", Section.Decks => "我的套牌",
                _ => frame.Page == LobbyPage.Tournament ? frame.Mode :
                    frame.Page == LobbyPage.Queued ? "正在匹配" : frame.Matched ? "匹配成功" :
                    frame.Invitation.Length > 0 ? (frame.Incoming ? "收到约战" : "等待好友") : "好友对战"
            };
            panel = NativePlayerPanel.Build(title, NativePlayerPanel.Position.Lobby, Back, FillMenu);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            NativeProfileSelector.Log("DIRECT_LOBBY using keyboard panel " + e.GetType().Name);
            NativePlayerPanel.Dispose(ref panel);
            legacyControls = true;
            EnsureLobbyBlocker();
        }
    }

    private static void FillMenu(NativePlayerPanel ui)
    {
        var prompt = frame;
        bool ready = prompt.Ready && sent != prompt.Nonce;
        bool invited = prompt.Invitation.Length > 0;
        void Intent(string key, string label, int type, int index = 0, bool enabled = true)
        {
            ui.ActionRow(key, label, () =>
            {
                if (frame?.Nonce != prompt.Nonce || !open) return;
                pointerFrame = prompt.Nonce;
                pointerCommand = type;
                pointerIndex = index;
                Page(Section.Main);
            }, enabled);
        }
        void Paged(int count, Action<int> row)
        {
            int last = Math.Max(0, (count - 1) / Rows * Rows);
            offset = Math.Min(offset, last);
            if (count == 0) ui.Caption(section == Section.Decks ? "请先在收藏中保存一套牌" : "暂时没有在线好友");
            for (int i = offset; i < Math.Min(offset + Rows, count); ++i) row(i);
            if (last == 0) return;
            ui.Caption($"第 {offset / Rows + 1} / {last / Rows + 1} 页");
            ui.ActionRow("previous", "上一页", () => Page(section, offset - Rows), offset > 0);
            ui.ActionRow("more", "下一页", () => Page(section, offset + Rows), offset < last);
        }
        if (prompt.Page == LobbyPage.Tournament)
        {
            ui.Caption(Short(prompt.Self,26),true);
            eventClockLabel = ui.LiveCaption(EventCaption());
            if (hint.Length>0) ui.Caption(Short(hint,25));
            if (prompt.Mode == "卡牌禁选")
            {
                if (SceneMgr.Get().GetMode() == SceneMgr.Mode.COLLECTIONMANAGER)
                    Intent("event-page","从当前收藏页选择",EventCardsPress,enabled:ready);
                Intent("event-search","收藏中搜索 · F6 返回",FindCardsPress,enabled:ready);
            }
            Paged(prompt.Targets.Length, i =>
            {
                Intent("event-"+i, Short(prompt.Targets[i],21),EventRowPress,i,ready);
                ui.Preview(prompt.Pictures?.FirstOrDefault(x=>x.Row==i));
            });
        }
        else if (section == Section.Modes)
        {
            ui.Caption("普通对局不计入排名");
            foreach (int n in new[] { 0, 1, 3, 2 })
            {
                bool current = prompt.Mode == GameFormats.Name(n);
                Intent("mode-" + n, GameFormats.Name(n) + (current ? "（当前）" : ""), FormatPress, n,
                    ready && !current && GameFormats.CanChange(prompt, n));
            }
        }
        else if (section == Section.Friends)
        {
            Paged(prompt.Targets.Length, i => Intent("friend-" + i, Short(prompt.Targets[i]), RivalPress, i, ready && !invited));
            Intent("refresh", "刷新好友", RefreshPress, enabled: ready);
        }
        else if (section == Section.Decks)
        {
            ui.Caption("选择后用于本次对战");
            Paged(local.Length, i =>
            {
                var item=local[i];
                Intent("deck-" + i, Short(item.Name), ChoosePress, i + 1, ready && prompt.CanUseDeck);
                var skin=SabberStoneCore.Loader.ConstructedIds.Lookup(item.HeroSkin);
                if(skin is {Portrait:true} && skin.Target==item.Hero)
                    ui.Preview(new LobbyPicture(i,skin.Id,skin.Dbf,true));
                else if(SabberStoneCore.Model.Cards.TryFromId(item.Hero,out var hero))
                    ui.Preview(new LobbyPicture(i,hero.Id,hero.AssetId,true));
            });
        }
        else if (prompt.Page != LobbyPage.Friends)
        {
            ui.Caption(Short(prompt.Self, 28), true);
            ui.Caption(Short(prompt.Mode + "  ·  " + prompt.Deck, 28));
            if (prompt.Page == LobbyPage.BoardReady) Intent("enter", "进入对局", BoardPress);
            else if (prompt.Page == LobbyPage.Queued) Intent("leave", "取消匹配", LeaveQueuePress, enabled: ready);
            else if (prompt.Page == LobbyPage.Finished) Intent("again", "继续约战", RefreshPress, enabled: ready);
        }
        else
        {
            bool chosen = deck > 0 && deck <= local.Length;
            bool canSelect = ready && prompt.CanUseDeck;
            if (invited) ui.Caption(Short(prompt.Invitation, 28), true);
            if (hint.Length != 0) ui.Caption(Short(hint, 28));
            else if (!Applied && prompt.Deck.Length != 0) ui.Caption(Short(prompt.Deck, 28));
            if (invited || prompt.Formats == 0) ui.Caption(Short(prompt.Mode), true);
            else ui.ActionRow("modes", "模式  ·  " + prompt.Mode, () => Page(Section.Modes), ready);
            if (Applied) ui.Caption("已选  ·  " + Short(local[deck - 1].Name), true);
            ui.ActionRow("picker", Applied || invited ? "更换套牌" : "选择套牌", () => openPicker = true, canSelect);
            ui.ActionRow("decks", "从列表快速选择",
                () => Page(Section.Decks, Math.Max(0, deck - 1) / Rows * Rows), canSelect && local.Length > 0);
            if (chosen && !Applied && browsing) Intent("apply", "使用  ·  " + Short(local[deck - 1].Name, 11), ApplyPress, enabled: canSelect);
            if (!invited)
            {
                bool any = prompt.Targets.Length > 0;
                ui.ActionRow("friends", any ? "好友  ·  " + Short(prompt.Targets[player], 11) : "查看在线好友",
                    () => Page(Section.Friends, player / Rows * Rows), ready);
                if (any) Intent("invite", "发起约战", ConfirmPress, enabled: ready && Applied);
                if (prompt.CanQueue) Intent("queue", "快速匹配", QueuePress, enabled: ready && Applied);
                Intent("competition","赛事与观战",EventPress,enabled:ready);
            }
            else
            {
                if (prompt.Incoming) Intent("accept", prompt.Matched ? "确认准备" : "接受约战", ConfirmPress, enabled: ready && Applied);
                Intent("decline", prompt.Incoming ? "拒绝" : "取消邀请", DeclinePress, enabled: ready);
            }
        }
        ui.ActionRow("return", section == Section.Main ? "关闭" : "返回", Back);
    }
}
#endif
