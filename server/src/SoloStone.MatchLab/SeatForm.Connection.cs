using System.Net.Sockets;
using System.Text.Json;
using SoloStone.Server.Protocol;
using static SoloStone.MatchLab.LabStyle;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm : Form
{
    private async Task Send<T>(string kind, T body, string? id = null)
    {
        var current = client;
        if (current == null || session == null || !connected) return;
        try { await current.SendAsync(kind, body, session.Token, id); }
        catch (Exception error) when (NetworkFailure(error))
        {
            if (client == current) await current.DisposeAsync();
        }
    }

    private async Task Submit<T>(string kind, T body)
    {
        if (pending != null || !connected || client == null) return;
        // Flush any pending host rule edit before the rules leave the form. A Changed callback
        // for a CheckedListBox click is dispatched after ItemCheck, so this is the reliable point
        // to persist exactly what Read() is about to send.
        if (editor.Edited && (kind is CreateMatch or SendChallenge)) SaveHostRules();
        pending = client.NextId();
        notice.Text = "";
        RefreshButtons();
        await Send(kind, body, pending);
    }

    private void Start()
    {
        if (GamePresence.Ending.IsCancellationRequested) return;
        session?.Cancel();
        session = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, GamePresence.Ending);
        _ = Run(session);
    }

    private static bool NetworkFailure(Exception e) => e is IOException or SocketException or OperationCanceledException
        or ObjectDisposedException or InvalidDataException or JsonException;

    private async Task Run(CancellationTokenSource owner)
    {
        var ct = owner.Token;
        try
        {
            var rulesets = ModeChoice.Modes.Select(m => m.Ruleset).Distinct().ToArray();
            for (int retryCount = 0; !ct.IsCancellationRequested; retryCount++)
            {
                connected = false;
                pending = null;
                resumingTicket = false;
                resumePendingId = null;
                ResetFriends();
                RefreshButtons();
                status.Text = retryCount == 0 ? "正在连接…" : $"正在重连 · 第 {retryCount} 次";
                try
                {
                    ct.ThrowIfCancellationRequested();
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeout.CancelAfter(TimeSpan.FromSeconds(8));
                    BoardLog.Current?.Record(BoardEvent.ConnectAttempt, retryCount + 1);
                    await using var connection = gateway != null
                        ? await gateway.ConnectAsync(rulesets, timeout.Token)
                        : await MatchClient.ConnectAsync(endpoint, rulesets, timeout.Token, PlayerIdentity.AssignmentClient);
                    using var closeWithGame = GamePresence.Ending.Register(() =>
                    {
                        BoardLog.Current?.Record(BoardEvent.TransportClosing);
                        _ = connection.DisposeAsync();
                    });
                    ct.ThrowIfCancellationRequested();
                    client = connection;
                    connected = true;
                    BoardLog.Current?.Record(BoardEvent.Connected);
                    if (saved != null)
                    {
                        pending = resumePendingId = connection.NextId();
                        await connection.SendAsync(ResumeMatch, new ResumeMatchRequestDto(saved.ResumeToken, proofs.LastRevision), ct, pending,
                            matchId: saved.MatchId);
                    }
                    else if (LoadResumeTicket() is { } ticket)
                    {
                        // The game or this helper was restarted while the room still holds the seat.
                        // Rebind it with the ticket kept on this machine; an expired/refused room
                        // falls back to the ordinary lobby after a few attempts.
                        resumingTicket = true;
                        pending = resumePendingId = connection.NextId();
                        BoardLog.Current?.Record(BoardEvent.ResumeOffered);
                        await connection.SendAsync(ResumeMatch, new ResumeMatchRequestDto(ticket.Token, ticket.LastReceipt), ct, pending,
                            matchId: ticket.MatchId);
                    }
                    else
                    {
                        binding = true;
                        mode.Items.Clear();
                        var all = ModeChoice.Modes.Where(m => connection.Hello.RulesetIds.Contains(m.Ruleset)
                            && (!offline || m.Id is "standard_casual" or "wild_casual" or "classic_casual")).ToArray();
                        mode.Items.AddRange(all);
                        mode.SelectedItem = all.FirstOrDefault(m => m.Id == desiredMode) ?? all[0];
                        binding = false;
                        status.Text = offline ? "本机陪练已就绪" : "已连接   " + EndpointLabel;
                        platform.Text = connection.Hello.PlatformRules.BanPick ? "平台启用禁选" : "可用预设由主机提供";
                        policy.Text = Policy(connection.Hello.PlatformRules);
                        await FetchDecks();
                        if (joining) await Send(Lobby, new { });
                        if (wantsPresence) await RegisterPlayer();
                    }
                    ct.ThrowIfCancellationRequested();
                    RefreshButtons();
                    while (true)
                    {
                        var message = await connection.ReadAsync(ct);
                        ct.ThrowIfCancellationRequested();
                        if (message.Type is IdentityNonce or PlayerRoster or LeaveRoster or ChallengeNotice or ChallengeEnded)
                            await HandleSocial(connection, message);
                        else await HandleMessage(connection, message);
                        if (message.Type == StateSnapshot && InvitedBoard)
                            await AttachInvitedBoard(connection, ct);
                        if (message.Type == StateSnapshot || message.Type == DraftState)
                        {
                            retryCount = 0;
                            resumeAttempts = 0;
                        }
                        // A standalone platform window keeps its existing retry/notice behaviour;
                        // only a linked session falls back from a lost seat to the ordinary lobby.
                        if (!InvitedBoard && message.Type == Error && saved != null && connection.Ready == null)
                            throw new IOException("resume_refused");
                    }
                }
                catch (Exception ex) when (NetworkFailure(ex))
                {
                    if (ct.IsCancellationRequested) return;
                    BoardLog.Current?.Record(connected ? BoardEvent.Disconnected : BoardEvent.ConnectFailed, error: ex);
                    // A transport outage says nothing about the room's lifetime. Only an explicit
                    // refusal from the authenticated server can invalidate a saved seat.
                    bool resumeAttempted = InvitedBoard && resumeFailed;
                    bool hadSavedSeat = saved != null;
                    connected = false;
                    if (boardRequested && !ended) EndBoard();
                    client = null;
                    resumeFailed = false;
                    resumingTicket = false;
                    resumePendingId = null;
                    RefreshButtons();
                    if (resumeAttempted)
                    {
                        // The previous socket may still be releasing the seat when a reattach or a
                        // cold restart connects; retry a bounded number of times before deciding the
                        // room no longer holds it. A corrupt frame is never retried.
                        resumeAttempts = ex is InvalidDataException or JsonException ? 99 : resumeAttempts + 1;
                        BoardLog.Current?.Record(BoardEvent.ResumeRejected, error: ex);
                        if (LinkedRejoinPolicy.GiveUp(hadSavedSeat, resumeAttempts))
                        {
                            ClearResumeTicket();
                            resumeAttempts = 0;
                            if (hadSavedSeat)
                            {
                                boardRequested = false;
                                attachedPeer = null;
                                openingPublished = false;
                                boardProblem = "";
                                try { link?.Board.ResetStream(); }
                                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                                saved = null;
                                ended = false;
                                hasBoard = false;
                                terminalSnapshot = null;
                                invite.Clear();
                                status.Text = "正在返回约战";
                                Note("上一局已结束或房间已关闭，已回到好友约战。");
                            }
                            else
                            {
                                status.Text = "正在进入大厅";
                                Note("上一局已结束或房间已关闭，可直接重新约战。");
                            }
                            retryCount = -1;
                            await Task.Delay(120, ct);
                            continue;
                        }
                        await Task.Delay(Math.Min(3000, (retryCount + 1) * 700), ct);
                        continue;
                    }
                    if (ended || retryCount >= 5 || ex is InvalidDataException or JsonException)
                    {
                        status.Text = ended ? "对局结束" : "已断开";
                        if (!ended)
                        {
                            Note(gateway?.Direct==true ? (gateway.Rejected ? "请重新连接并粘贴本次主机邀请。" : "请确认主机正在运行且地址和端口可达。") : InvitedBoard ? gateway?.Rejected == true
                                ? "未通过登录或连接校验。请点「重连」重新核对测试码，仍失败请复制诊断。"
                                : "无法建立或恢复连接，请重连或复制诊断。"
                                : "无法连接或恢复对局，可重连或返回大厅。 " + ex.Message);
                            ShowProblem();
                        }
                        return;
                    }
                    await Task.Delay(Math.Min(3000, (retryCount + 1) * 700), ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (!ct.IsCancellationRequested)
            {
                BoardLog.Current?.Record(BoardEvent.RuntimeError, error: e);
                connected = false;
                status.Text = "客户端已暂停";
                Note(InvitedBoard ? "联机助手已暂停，请复制诊断。" : e.GetType().Name + "  " + e.Message);
                RefreshButtons();
                ShowProblem();
            }
        }
        finally
        {
            if (ReferenceEquals(session, owner)) session = null;
            owner.Dispose();
        }
    }

    private static string Policy(RoomRulesDto rules) => string.Join("   ", new[]
    {
        rules.HeroBanPick ? "启用职业禁选" : rules.BanPick ? "启用套牌禁选" : "",
        rules.BannedHeroes?.Count > 0 ? "禁用职业 " + string.Join("、", rules.BannedHeroes.Select(Hero)) : "",
        rules.BannedCards?.Count > 0 ? "禁用卡牌 " + string.Join("、", rules.BannedCards) : "",
        rules.BannedDecks?.Count > 0 ? "禁用套牌 " + string.Join("、", rules.BannedDecks) : ""
    }.Where(s => s.Length != 0));

    private async Task HandleMessage(MatchClient connection, ProtocolEnvelope message)
    {
        bool answeredPending = pending != null && pending == message.RequestId;
        if (answeredPending && resumePendingId == message.RequestId && message.Type == Error)
        {
            // ResumeMatch was refused: the seat is no longer held (expired, replaced or closed).
            // Let Run decide whether to retry the previous socket or fall back to the lobby.
            var refusal = message.Read<ErrorDto>();
            pending = resumePendingId = null;
            resumeFailed = InvitedBoard && refusal.Code is "resume_refused" or "match_not_found" or "room_expired" or "room_cancelled";
            Note(ErrorText(refusal.Code) + "  (" + refusal.Code + ")");
            if (InvitedBoard) throw new IOException("resume_" + refusal.Code);
            return;
        }
        if (answeredPending && message.Type is StateSnapshot or DraftState or Error)
            pending = null;
        switch (message.Type)
        {
            case Lobby:
                var hall = message.Read<LobbyDto>();
                rooms.Items.Clear();
                foreach (var entry in hall.Rooms) rooms.Items.Add(new HallRow(entry));
                if (rooms.Items.Count != 0) rooms.SelectedIndex = 0;
                if (RoomId == null && rooms.Items.Count == 0) Note("当前没有公开房间，可直接输入邀请房间号。");
                break;
            case Decks:
                var result = message.Read<DeckListDto>();
                if (message.RequestId != listRequest || RoomId != result.Room?.MatchId || saved != null) return;
                binding = true;
                mode.SelectedItem = mode.Items.Cast<ModeChoice>().Single(m => m.Id == result.Mode);
                binding = false;
                desiredMode = result.Mode;
                currentList = result;
                BoardLog.Current?.Record(BoardEvent.DeckList, result.Decks.Count);
                loaded = result.Mode;
                var limits = result.PlatformRules ?? connection.Hello.PlatformRules;
                editor.SetChoices(result.Decks, limits);
                // Restore saved local host additions only for the local host seat, only outside
                // a challenge (an outgoing offer's effective rules and an incoming invitation
                // belong to the current negotiation, not to this tab), and only when there are
                // no unsaved edits to protect. This is purely local: it sends/invites nothing.
                if (HostRulesActive && invitation == null && !editor.Edited)
                    editor.ApplySaved(hostRules.Load(), result.Decks, limits);
                policy.Text = Policy(result.Room?.Rules ?? limits);
                platform.Text = Drafting ? "本房启用禁选，双方进房后再选择" : "普通房可自由组牌";
                LoadLibrary(priorSelection);
                if (pairedDeck != null && invitation?.Assigned == true)
                {
                    var option = deck.Items.Cast<DeckItem>().FirstOrDefault(x => x.Deck.Id == pairedDeck);
                    if (option != null) { deck.SelectedItem = option; picked = option.Deck; }
                    pairedDeck = null;
                }
                break;
            case MatchReady:
                bool fromEvent = eventState?.Room!=null;
                ClearEvent();
                arenaQueued = false;
                bool fromTicket = saved == null && resumingTicket;
                bool resumed = saved != null || fromTicket;
                bool created = saved == null && invitation == null && !fromTicket && !fromEvent;
                invitation = null;
                saved = connection.Ready!;
                invite.Text = saved.MatchId;
                resumingTicket = false;
                resumePendingId = null;
                resumeFailed = false;
                resumeAttempts = 0;
                PersistResume(saved);
                if (resumed && ArenaActive) gateway?.ConfirmIdentity();
                if (!joining && created && !practice.Checked) Invite?.Invoke(saved.MatchId, saved.Mode);
                BoardLog.Current?.Record(fromTicket ? BoardEvent.ResumeRecovered : resumed ? BoardEvent.Recovered : BoardEvent.MatchReady);
                if (resumed) Note("已恢复连接，以下为主机确认的最新状态。");
                break;
            case RoomInfo:
                var room = connection.Room!;
                if (room.Practice) Log("平台陪练   ·   不计入天梯");
                policy.Text = Policy(room.Rules);
                Log("房规  " + room.RulesetId + "   " + policy.Text);
                Log("引擎  " + room.EngineBuild);
                break;
            case PeerStatus:
                var peer = message.Read<PeerStatusDto>();
                BoardLog.Current?.Record(peer.Connected ? BoardEvent.PeerBack : BoardEvent.PeerLost);
                Note(peer.Connected ? "对方已回来" : $"对方已断线，将保留座位 {peer.ReconnectSeconds} 秒。");
                break;
            case DraftState:
                ShowDraft(connection.Draft!);
                break;
            case EventBatch:
                foreach (var row in message.Read<EventBatchDto>().Events)
                    Log($"#{row.Sequence}   {Seat(row.Seat)}   {row.Kind}    {row.CardId}  " +
                        (row.TargetEntityId == 0 ? "" : "→ #" + row.TargetEntityId) + (row.Amount == 0 ? "" : "  " + row.Amount));
                break;
            case Tournament:
                EventReceived(message);
                break;
            case Watch:
                WatchReceived(message);
                break;
            case ArenaSummary:
                ArenaReceived(message);
                break;
            case ArenaQueue:
                var queue = message.Read<QueueStateDto>();
                if (pending == message.RequestId) pending = null;
                arenaQueued = queue.Queued;
                if (queue.Status == "expired") Feedback("本轮匹配已超时，可以重新开始。");
                else if (queue.Status == "cancelled") Feedback("已取消快速匹配。");
                else if (queue.Status == "policy_changed") Feedback("服务器规则更新，请重新选择模式。");
                PublishArena();
                break;
            case StateSnapshot:
                ShowState(connection.State!);
                break;
            case BoardFrame:
                if (link != null && boardRequested) DeliverBoard(connection, message.Read<SignedBoardDto>().Frame);
                break;
            case Error:
                var error = message.Read<ErrorDto>();
                if (eventRequest != null && message.RequestId == eventRequest)
                {
                    eventRequest=null;
                    EventError(error.Code);
                    break;
                }
                if (arenaRequest != null && message.RequestId == arenaRequest)
                {
                    arenaRequest = null;
                    season = "all";
                    BoardLog.Current?.Record(BoardEvent.StatisticsFailed);
                    Feedback("当前服务暂未提供这份榜单，稍后可刷新。");
                    break;
                }
                if (ArenaActive) Feedback(ErrorText(error.Code));
                if (error.Code is "policy_changed" or "profiles_disabled" or "unsupported_rule_profile")
                    await AskArena(season);
                BoardLog.Current?.Record(ErrorEvent(error.Code));
                if (message.RequestId != null && (message.RequestId == nonceRequest || message.RequestId == loginRequest))
                {
                    wantsPresence = false;
                    nonceRequest = loginRequest = null;
                    ShowProblem();
                }
                if (boardRequested && !ended && error.Code.StartsWith("board_", StringComparison.Ordinal)) EndBoard();
                if (InvitedBoard && saved != null && error.Code is "board_unavailable" or "board_requires_opening"
                    or "board_out_of_sync" or "illegal_board_input" or "board_not_attached")
                    boardProblem = "棋盘操作中止 · " + error.Code;
                if (error.Snapshot != null) ShowState(error.Snapshot);
                Note(ErrorText(error.Code) + "  (" + error.Code + ")");
                break;
        }
        RefreshButtons();
    }

    private static string ErrorText(string code) => code switch
    {
        "already_ready" => "已确认，正在等待另一位玩家。",
        "identity_online" => "该固定玩家编号已在其他窗口上线。双窗口测试请用同机双窗口入口。",
        "invalid_identity" or "identity_expired" => "身份确认失败，请重新上线。",
        "identity_required" => "请先在好友约战页上线。",
        "player_offline" => "好友已下线，请刷新在线名单。",
        "challenge_self" => "不能向自己的玩家编号发起挑战。",
        "player_busy" or "challenge_pending" => "玩家正有约战或正在对局。",
        "challenge_cooldown" => "请等待三秒再邀请。",
        "challenge_not_sender" => "只有发起约战的一方可以更换套牌。",
        "challenge_locked" => "对方已确认或当前模式不支持更换套牌。",
        "challenge_not_found" or "challenge_not_recipient" => "没有可供此账号接受的约战。",
        "board_requires_opening" => "棋盘只能在本座位确认换牌前接入",
        "board_not_attached" or "board_unavailable" => "此对战区没有启用原生棋盘，可在桌面窗口继续",
        "board_out_of_sync" => "棋盘已暂停，请在当前窗口继续操作",
        "illegal_board_input" => "棋盘操作无效，请改用桌面窗口",
        "practice_requires_casual" => "陪练仅适用于未公开且未开启禁选的普通房间",
        "no_practice_deck" => "当前规则没有可供陪练使用的套牌",
        "admissions_paused" => "平台已暂停创建新房间",
        "banned_card" => "套牌中含有禁用卡，请更换套牌",
        "banned_hero" => "当前职业被禁用，请更换套牌",
        "banned_deck" => "这套牌已禁用，请更换套牌",
        "unknown_banned_card" => "请检查禁用卡牌 ID",
        "not_enough_heroes" => "启用职业禁选至少需要四个可用职业",
        "conflicting_draft" => "职业禁选和套牌禁选只能选一种",
        "deck_locked" => "套牌已经锁定",
        "unpicked_hero" => "请提交所选职业的套牌",
        "not_enough_decks" => "启用禁选需要至少四套合法套牌",
        "match_not_found" => "未找到房间，请核对房间号",
        "match_full" => "房间已满",
        "room_mode_mismatch" => "房间模式不同，请重新输入房间号",
        "invalid_deck_code" => "套牌代码不完整，请重新复制整套牌或完整代码。",
        "deck_code_format" => "套牌与当前模式不符，请切换模式再选牌。",
        "invalid_hero" => "无法识别套牌职业，请检查英雄和版本。",
        "hero_not_in_format" => "此模式不支持该职业，请切换对战模式。",
        "wrong_class" => "套牌含有其他职业的卡牌，请检查职业限制。",
        "different_printing" => "此印刷版本与已实现的版本有差异，原代码已保留。",
        "unknown_deck_code_card" => "有未识别的卡牌编号，请在牌库查看原码。",
        "unsupported_card" => "套牌含有卡效待补的牌，完整列表已保留。",
        "deck_must_have_30_cards" => "这套牌需要正好 30 张卡，请先在收藏中补齐或调整。",
        "deck_must_have_40_cards" => "这套牌需要正好 40 张卡，请先在收藏中补齐或调整。",
        "invalid_sideboard" => "备选栏需要调整",
        "invalid_deck" or "invalid_bundle" or "copy_limit" or "rune_limit" => "套牌不符合当前组牌规则",
        "ruleset_mismatch" or "card_not_in_format" => "请与房主选择相同的模式和版本",
        "policy_changed" => "房规已更新，请重新确认后再邀请。",
        "profiles_disabled" or "unsupported_rule_profile" => "这套房规当前不可用，请检查双方版本或选择其他规则。",
        "stale_version" or "illegal_action" => "局面已变化，请重新选择",
        "room_expired" or "room_cancelled" => "房间已关闭，请返回大厅",
        "resume_refused" => "暂时无法恢复该座位",
        _ => "主机拒绝了本次请求"
    };

    private sealed record DraftChoice(string Id, string Name)
    {
        public override string ToString() => Name;
    }

}
