using SoloStone.MatchLink;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm
{
    private bool lobbyBusy;
    private string linkNotice = "";
    // Kept only for this linked player. Receiving an invite reloads the deck list even when
    // the mode hasn't changed. Recheck the chosen collection deck against the incoming rules.
    private (string Mode, PresetDto Deck, Guid SelectedBy)? transientDeck;

    private static string DeckProblem(MatchMode mode, string code, string error)
    {
        if (error is not ("unsupported_card" or "unknown_deck_code_card" or "invalid_sideboard" or "different_printing"))
            return ErrorText(error);
        try
        {
            var report = DeckInspection.Inspect(mode, code);
            var first = report.Cards.FirstOrDefault(x => x.Problem != null);
            if (first == null) return ErrorText(error);
            string card = first.Name ?? "DBF " + first.Dbf;
            string reason = first.Problem switch
            {
                "unknown_deck_code_card" => "编号未收录",
                "different_printing" => "印刷版本不同",
                "sideboard_pending" or "invalid_sideboard" => "副牌待支持",
                "wrong_class" => "职业不符",
                "card_not_in_format" => "模式不符",
                _ => "卡效待补"
            };
            return reason + " · " + card + (report.BlockedCopies > 1 ? " 等 " + report.BlockedCopies + " 张" : "");
        }
        catch (MatchException) { return ErrorText(error); }
    }

    private void SelectCollectionDeck(ModeChoice format, PresetDto candidate, Guid selectedBy = default)
    {
        var participant = DeckDraftEditor.Player(candidate);
        editorCatalog.ValidateDeck(format.Value, participant);
        var rules = invitation?.Rules ?? (joining ? currentList!.PlatformRules ?? client!.Hello.PlatformRules
            : RoomPolicy.Normalize(editor.Read(), currentList!.PlatformRules ?? client!.Hello.PlatformRules));
        editorCatalog.CheckBans(format.Value, rules, participant);
        var item = new DeckItem(candidate with { Id = "linked", Name = "游戏收藏 · " + LabStyle.Hero(candidate.HeroId) });
        var previous = deck.Items.Cast<DeckItem>().FirstOrDefault(d => d.Deck.Id == "linked");
        if (previous != null) deck.Items.Remove(previous);
        deck.Items.Insert(0, item);
        deck.SelectedItem = item;
        transientDeck = (format.Id, candidate, selectedBy);
        linkNotice = "已选";
    }

    private void ShowInvitedBoardStatus(SeatLink companion)
    {
        if (saved == null) return;
        LobbyPage page = ended ? LobbyPage.Finished :
            boardProblem.Length != 0 || !connected ? LobbyPage.Interrupted :
            openingPublished ? LobbyPage.BoardReady : LobbyPage.Preparing;
        string hint = ended ? "本局已结算 · 按 R 返回约战" :
            boardProblem.Length != 0 ? boardProblem :
            !connected ? "连接中断，正在恢复" :
            // The board is re-servable from the opening of this match: leaving it (or a failed
            // first F10) never consumes the only chance to enter; F10 re-enters the live board.
            openingPublished ? (companion.Board.OpeningConsumed ? "棋盘已就绪 · 可按 F10 重新进入" : "棋盘已就绪 · 按 F10 进入") :
            "等待核对棋盘，请勿换牌";
        string label = ended ? "可点击下方按钮继续约战，游戏将保持运行" :
            "请在游戏里操作 · 不用 F9 文字面板";
        if (ended && terminalSnapshot is { PlayerView: { } me } result)
        {
            var outcome = result.WinnerSeat == null ? "平局" : result.WinnerSeat == me.Seat ? "胜利" : "失败";
            hint = outcome + " · " + result.Turn + " 回合 · 按 R 返回约战";
        }
        var statusFrame = new LobbyFrame(Guid.NewGuid(), hint, "游戏内对战", label,
            [], "", false, ended, false, page);
        // No action token from the old invite may be applied to this match or the next one.
        var cmd = companion.PollLobby(statusFrame, "verified-board|" + saved.MatchId);
        if (ended && cmd?.Intent == LobbyIntent.Refresh) ReturnToLobby();
    }

    private async Task SendLobbyView(SeatLink companion)
    {
        if (lobbyBusy) return;
        if (InvitedBoard && saved != null)
        {
            ShowInvitedBoardStatus(companion);
            return;
        }
        if (arenaQueued && InvitedBoard)
        {
            bool cancellable = connected && pending == null && invitation == null && Mode != null && loaded == Mode.Id;
            var cancel = companion.PollLobby(new LobbyFrame(Guid.NewGuid(), "正在匹配同模式对手", Mode?.Name ?? "快速匹配",
                "匹配后双方确认开局 · 关闭此窗口不会退出队列", [], "", false, cancellable, false, LobbyPage.Queued),
                "queue|" + Mode?.Id);
            if (cancellable && cancel?.Intent == LobbyIntent.LeaveQueue)
                await Submit(ProtocolMessageTypes.ArenaQueue, new QueueRequestDto(Mode!.Id, false));
            return;
        }
        if (!HasSocial || !connected || saved != null || self == null || Mode == null)
        {
            companion.PollLobby(null, null);
            return;
        }
        if (nativeEvent && invitation == null && InvitedBoard)
        {
            await NativeEventView(companion);
            return;
        }
        var available = players.Where(p => !p.Busy)
            .OrderByDescending(p => identity.Favorites.ContainsKey(p.Id)).ThenBy(p => p.Id).ToArray();
        var labels = available.Select(p => (identity.Favorites.ContainsKey(p.Id) ? "★  " : "") +
            p.Name + "    " + p.Id).ToArray();
        var selected = (deck.SelectedItem as DeckItem)?.Deck;
        string title = Drafting ? "进房后禁选" : selected?.Name ?? "请选择套牌";
        if (InvitedBoard && selected?.Id != "linked" && !Drafting)
            title = "选择一套本次对战使用的套牌";
        string prompt = invitation == null ? "" : InvitationLabel + "  " + Rival!.Name + "  ·  " + Rival.Id;
        if (invitation?.Rules.Tuning is { } tuning) prompt = "【" + tuning.Title + "】" + prompt;
        if (invitation==null && SelectedProfile!=null) title=SelectedProfile.Title+" · "+title;
        bool ready = pending == null && !composing && Mode.Id == loaded &&
            (selected != null || Drafting || invitation != null || InvitedBoard && CanEdit())
            && RoomId == null && !practice.Checked;
        // In-game deck switching is also allowed while the sender waits for an answer; the
        // revision keeps the pending offer and the in-game selection in sync.
        bool useDeck = !Drafting && DeckAdjustable && CanEdit();
        byte formats = 0;
        if (InvitedBoard && invitation == null)
            for (int i = 0; i < GameFormats.Count; i++)
                if (mode.Items.Cast<ModeChoice>().Any(m => m.Id == GameFormats.Id(i))) formats |= (byte)(1 << i);
        bool personal = selected?.Id == "linked" && transientDeck?.Mode == Mode.Id;
        bool canQueue = InvitedBoard && gateway?.Direct == false && invitation == null && SelectedProfile == null &&
            !Drafting && SupportedMode(Mode.Id);
        var view = new LobbyFrame(Guid.NewGuid(), self.Name + "  ·  " + self.Id, Mode.Name,
            linkNotice.Length == 0 ? title : linkNotice + "   /   " + title, labels, prompt, Receiving, ready, useDeck,
            InvitedBoard ? LobbyPage.Friends : LobbyPage.Legacy, formats, InvitedBoard && personal,
            InvitedBoard && personal ? transientDeck?.SelectedBy ?? Guid.Empty : Guid.Empty,
            canQueue, InvitedBoard && invitation?.Assigned == true);
        var context = string.Join("|", self.Id, Mode.Id, invitation?.Id, selected?.Id, policy.Text);
        var cmd = companion.PollLobby(view, context);
        if (cmd == null) return;
        lobbyBusy = true;
        linkNotice = "";
        try
        {
            if (InvitedBoard && cmd.Intent is LobbyIntent.Invite or LobbyIntent.Accept &&
                (selected?.Id != "linked" || transientDeck?.Mode != Mode.Id || Drafting))
            {
                linkNotice = "请先按 D 选牌";
                return;
            }
            switch (cmd.Intent)
            {
                case LobbyIntent.Tournament when InvitedBoard && invitation == null:
                    nativeEvent=true;
                    await EventAction(["event","view"]);
                    break;
                case LobbyIntent.JoinQueue:
                    if (canQueue && ArenaPicked && personal && transientDeck?.SelectedBy != Guid.Empty)
                        await Submit(ProtocolMessageTypes.ArenaQueue, new QueueRequestDto(Mode.Id, true));
                    break;
                case LobbyIntent.ChangeFormat:
                    if (!InvitedBoard || !GameFormats.CanChange(view, cmd.Index) || invitation != null ||
                        saved != null || pending != null || composing) return;
                    var next = mode.Items.Cast<ModeChoice>().FirstOrDefault(m => m.Id == GameFormats.Id(cmd.Index));
                    if (next == null || next.Id == Mode.Id) return;
                    transientDeck = null;
                    linkNotice = "";
                    binding = true;
                    try { mode.SelectedItem = next; }
                    finally { binding = false; }
                    BoardLog.Current?.Record(BoardEvent.FormatSelected, cmd.Index);
                    await FetchDecks();
                    break;
                case LobbyIntent.Invite:
                    await InviteSelected(available[cmd.Index].Id);
                    break;
                case LobbyIntent.Refresh:
                    await RequestPeople();
                    break;
                case LobbyIntent.Accept:
                    BoardLog.Current?.Record(BoardEvent.InviteAccepted);
                    await AnswerInvitation(true);
                    break;
                case LobbyIntent.Decline:
                    BoardLog.Current?.Record(BoardEvent.InviteDeclined);
                    await AnswerInvitation(false);
                    break;
                case LobbyIntent.UseDeck:
                    var candidate = DeckCodes.Decode(Mode.Value, cmd.Code);
                    // A transient selection is not a write to either the user's deck library or the game save.
                    SelectCollectionDeck(Mode, candidate, cmd.Nonce);
                    await AfterDeckChanged();
                    BoardLog.Current?.Record(BoardEvent.DeckApplied);
                    Note("游戏内套牌已通过当前房规检查，仅用于本次选择。");
                    break;
            }
        }
        catch (MatchException e)
        {
            BoardLog.Current?.Record(cmd.Intent == LobbyIntent.UseDeck ? BoardEvent.DeckRejected : BoardEvent.LobbyProblem, error: e);
            if (InvitedBoard && cmd.Intent == LobbyIntent.UseDeck) transientDeck = null;
            linkNotice = cmd.Intent == LobbyIntent.UseDeck && Mode != null
                ? DeckProblem(Mode.Value, cmd.Code, e.Code) : ErrorText(e.Code);
            Note(linkNotice);
        }
        finally { lobbyBusy = false; }
    }
}
