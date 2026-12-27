using System.Security.Cryptography;
using SoloStone.Server.Protocol;
using static SoloStone.MatchLab.LabStyle;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm
{
    private readonly TabPage friends = Page("好友约战");
    private readonly Label playerNumber = Label("未上线");
    private readonly Label challengeStatus = Label("");
    private readonly Label friendInfo = Label("");
    private readonly Button goOnline = Button("上线接收约战", true);
    private readonly Button copyNumber = Button("复制我的编号");
    private readonly Button updateRoster = Button("刷新");
    private readonly Button favorite = Button("收藏好友");
    private readonly Button challengeButton = Button("发起约战", true);
    private readonly Button acceptChallenge = Button("接受并开局", true);
    private readonly Button declineChallenge = Button("拒绝");
    private readonly ListBox people = new() { Dock = DockStyle.Fill, IntegralHeight = false, ItemHeight = 30 };
    private readonly TextBox findPlayer = new() { Width = 320, PlaceholderText = "输入玩家编号或昵称", MaxLength = 48 };
    private readonly FriendIdentity identity;
    private PlayerCardDto? self;
    private string? nonceRequest, loginRequest;
    private bool wantsPresence;
    private IReadOnlyList<PlayerCardDto> players = [];
    private ChallengeNoticeDto? invitation;
    private bool Receiving => self != null && invitation != null &&
        (invitation.Assigned ? !invitation.SelfReady : invitation.To.Id == self.Id);
    private PlayerCardDto? Rival => invitation == null ? null : invitation.From.Id == self?.Id ? invitation.To : invitation.From;
    // Outgoing direct invitation deck tracking. The server keeps the deck submitted with the
    // invitation until the recipient accepts; changing the selection while waiting sends
    // `revise_challenge`, and a newer selection made while a revision is in flight is queued.
    private PresetDto? inviteDeck, inviteDeckPending;
    private bool inviteDeckDirty;
    // The sender of a direct invitation may keep changing the deck while waiting for the answer.
    // Assigned quick-match offers and already confirmed seats lock the submitted deck.
    private bool SenderWaiting => self != null && invitation is { Assigned: false } offer &&
        offer.From.Id == self.Id && !Receiving;
    private bool DeckAdjustable => invitation == null || Receiving || SenderWaiting;
    private string InvitationLabel => invitation?.Assigned == true ?
        (invitation.SelfReady ? "已准备 · 等待对方" : invitation.OtherReady ? "平台约战 · 对方已准备" : "平台约战 · 请确认")
        : Receiving ? "收到约战" : "等待接受";
    private sealed record Person(PlayerCardDto Card, bool Favorite, bool Online)
    {
        public override string ToString() => (Favorite ? "★   " : "") + Card.Name + "   ·   " +
            (!Online ? "离线" : Card.Busy ? "忙碌" : "在线") + "   ·   " + Card.Id;
    }

    private void ConfigureFriends()
    {
        friendInfo.MaximumSize = new Size(760, 80);
        challengeStatus.MaximumSize = new Size(770, 90);
        friends.Controls.Add(Column(Row(Label("我的编号", true), playerNumber, copyNumber),
            Row(goOnline, updateRoster, findPlayer), Label("上线后同一区的玩家可见你的昵称和固定编号。收藏仅保存在本机。"),
            people, friendInfo, Row(favorite, challengeButton, ButtonToLobby())));
        goOnline.Click += async (_, _) =>
        {
            if (self == null) await RegisterPlayer();
            else
            {
                wantsPresence = false;
                await Send(LeaveRoster, new { });
            }
        };
        updateRoster.Click += async (_, _) => await RequestPeople();
        findPlayer.TextChanged += (_, _) => PopulateFriends();
        people.SelectedIndexChanged += (_, _) => UpdateFriends();
        favorite.Click += (_, _) =>
        {
            if (people.SelectedItem is not Person person || self == null) return;
            if (!identity.Favorites.Remove(person.Card.Id))
            {
                if (identity.Favorites.Count >= 128) { friendInfo.Text = "已收藏 128 位玩家。"; return; }
                identity.Favorites[person.Card.Id] = person.Card.Name;
            }
            StoreContacts();
            PopulateFriends();
        };
        copyNumber.Click += (_, _) =>
        {
            try { if (self != null) Clipboard.SetText(self.Id); }
            catch (System.Runtime.InteropServices.ExternalException) { Note("剪贴板暂不可用。"); }
        };
        challengeButton.Click += async (_, _) =>
        {
            if (people.SelectedItem is Person target) await InviteSelected(target.Card.Id);
        };
        acceptChallenge.Click += async (_, _) => await AnswerInvitation(true);
        declineChallenge.Click += async (_, _) => await AnswerInvitation(false);
        tabs.SelectedIndexChanged += async (_, _) =>
        {
            if (tabs.SelectedTab == friends && self != null) await RequestPeople();
        };
        Button ButtonToLobby()
        {
            var b = Button("返回选牌");
            b.Click += (_, _) => tabs.SelectedTab = lobby;
            return b;
        }
    }

    private void StoreContacts()
    {
        try { if (self != null) identity.Save(self.Name); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        { Note("本机无法保存好友设置，本次会话仍可继续。"); }
    }

    private bool HasSocial => !offline && client?.Hello.ServerBuild == "hou-v3-invites1";
    private async Task RegisterPlayer()
    {
        if (!HasSocial || saved != null || !connected || nonceRequest != null || loginRequest != null ||
            string.IsNullOrWhiteSpace(nickname.Text)) return;
        wantsPresence = true;
        nonceRequest = client!.NextId();
        BoardLog.Current?.Record(BoardEvent.IdentityStarted);
        RefreshButtons();
        await Send(IdentityNonce, new { }, nonceRequest);
    }

    private Task RequestPeople() => self != null && saved == null && connected && pending == null
        ? Send(PlayerRoster, new RosterQueryDto()) : Task.CompletedTask;

    private void PopulateFriends()
    {
        string? before = (people.SelectedItem as Person)?.Card.Id;
        string q = findPlayer.Text.Trim();
        var known = players.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var rows = players.Select(p => new Person(p, identity.Favorites.ContainsKey(p.Id), true))
            .Concat(identity.Favorites.Where(p => !known.Contains(p.Key) && p.Key != self?.Id)
                .Select(p => new Person(new(p.Key, p.Value), true, false)))
            .Where(p => p.Card.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                p.Card.Id.Contains(q, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Online).ThenByDescending(p => p.Favorite).ThenBy(p => p.Card.Name).ToArray();
        people.BeginUpdate();
        people.Items.Clear();
        people.Items.AddRange(rows);
        people.SelectedItem = rows.FirstOrDefault(p => p.Card.Id == before);
        if (people.SelectedIndex < 0 && rows.Length > 0) people.SelectedIndex = 0;
        people.EndUpdate();
        UpdateFriends();
    }

    private void UpdateFriends()
    {
        if (offline) return;
        bool idle = connected && saved == null && pending == null && HasSocial;
        bool free = idle && invitation == null && nonceRequest == null && loginRequest == null;
        var target = people.SelectedItem as Person;
        var selected = (deck.SelectedItem as DeckItem)?.Deck;
        playerNumber.Text = self?.Id ?? (HasSocial ? "未上线" : "此版本未启用好友约战");
        copyNumber.Enabled = self != null;
        goOnline.Enabled = free && !string.IsNullOrWhiteSpace(nickname.Text);
        goOnline.Text = self == null ? "上线接收约战" : "下线并编辑昵称";
        updateRoster.Enabled = idle && self != null;
        favorite.Enabled = self != null && target != null;
        favorite.Text = target?.Favorite == true ? "取消收藏" : "收藏好友";
        bool ready = Mode != null && Mode.Id == loaded && (selected != null || Drafting);
        challengeButton.Enabled = free && self != null && target is { Online: true, Card.Busy: false } &&
            ready && RoomId == null && !practice.Checked;
        friendInfo.Text = self == null ? "先在房间页填写昵称，再上线。可以复制编号让朋友准确找到你。" :
            $"当前选择   {Mode?.Name}   /   {(Drafting ? "入场后禁选" : selected?.Name ?? "请先选牌")}。到房间页可更换套牌。";
        challengeStatus.Visible = acceptChallenge.Visible = declineChallenge.Visible = invitation != null && saved == null;
        enter.Visible = invitation == null;
        if (invitation != null)
        {
            var other = Rival!;
            challengeStatus.Text = InvitationLabel + "  " + other.Name + "  ·  " + other.Id +
                "  ·  " + Mode?.Name + "  ·  " + invitation.Expires.LocalDateTime.ToString("HH:mm:ss") + " 前有效";
            acceptChallenge.Visible = Receiving && saved == null;
            acceptChallenge.Text = invitation.Assigned ? "确认准备" : "接受并开局";
            acceptChallenge.Enabled = Receiving && idle && ready && !composing;
            declineChallenge.Text = Receiving ? "拒绝" : "撤回约战";
            declineChallenge.Enabled = idle;
        }
    }

    private async Task InviteSelected(string targetId)
    {
        if (self == null || invitation != null || Mode == null || saved != null || RoomId != null ||
            practice.Checked || !players.Any(p => p.Id == targetId && !p.Busy) || Mode.Id != loaded) return;
        var selected = Drafting ? new PresetDto("", "", "", []) : (deck.SelectedItem as DeckItem)?.Deck;
        if (selected == null) return;
        if (pending != null) return;
        // Remember the exact deck this invitation carries; it stays the server's pending deck until
        // a revision is acknowledged.
        inviteDeck = selected;
        inviteDeckPending = null;
        inviteDeckDirty = false;
        var rules = joining ? null : editor.Read();
        if (ArenaActive && SelectedProfile is { } custom)
            rules = (rules ?? new RoomRulesDto()) with { Profile=custom.Id, RequestedRevision=custom.Revision };
        await Submit(SendChallenge, new ChallengeDto(targetId, Mode.Id, Mode.Ruleset, selected.HeroId,
            selected.Cards, selected.Sideboards, rules) { PortraitId = selected.PortraitId });
    }

    private async Task AnswerInvitation(bool accept)
    {
        if (invitation == null || saved != null || accept && (!Receiving || !acceptChallenge.Enabled)) return;
        var selected = (deck.SelectedItem as DeckItem)?.Deck;
        await Submit(AnswerChallenge, !accept || invitation.Rules.NeedsDraft()
            ? new ChallengeAnswerDto(invitation.Id, accept)
            : new ChallengeAnswerDto(invitation.Id, true, selected!.HeroId, selected.Cards, selected.Sideboards) { PortraitId = selected.PortraitId });
    }

    private static bool SameDeck(PresetDto? a, PresetDto? b) =>
        a != null && b != null && a.HeroId == b.HeroId && a.Cards.SequenceEqual(b.Cards) &&
        (a.Sideboards == null ? b.Sideboards == null : b.Sideboards != null && a.Sideboards.Count == b.Sideboards.Count &&
            a.Sideboards.All(row => b.Sideboards.TryGetValue(row.Key, out var other) && row.Value.SequenceEqual(other)));

    // Called after the selected deck changes (`deck` / `personal` command or the native UseDeck
    // intent). While the sender waits for a direct invitation's answer the replacement is sent to
    // the server; while the invitation itself is still in flight the change is applied afterwards.
    private async Task AfterDeckChanged()
    {
        if (SenderWaiting) await ReviseInvitation();
        else if (invitation == null && pending != null) inviteDeckDirty = true;
    }

    private async Task ReviseInvitation()
    {
        if (!SenderWaiting || invitation == null || Drafting || Mode == null || Mode.Id != loaded ||
            Mode.Id != invitation.Mode) return;
        var selected = (deck.SelectedItem as DeckItem)?.Deck;
        if (selected == null) return;
        // A selection made while a previous revision is in flight is always queued: it may have
        // returned to the deck the server held before that revision, which the acknowledgement is
        // about to replace. Only a request sent with nothing pending can be skipped as a no-op.
        if (pending != null || !connected || client == null) { inviteDeckDirty = true; return; }
        if (SameDeck(selected, inviteDeck)) { inviteDeckDirty = false; return; }
        inviteDeckDirty = false;
        inviteDeckPending = selected;
        await Submit(ReviseChallenge, new ChallengeRevisionDto(invitation.Id, selected.HeroId, selected.Cards, selected.Sideboards)
            { PortraitId = selected.PortraitId });
        if (pending == null && inviteDeckPending != null)
        {
            // Submit refused without sending (the connection or invitation changed between the
            // checks above); a processed acknowledgement has already cleared inviteDeckPending.
            inviteDeckPending = null;
            inviteDeckDirty = true;
        }
    }

    // The revision acknowledgement is the resent `challenge_notice` carrying our request id. When
    // the request ends without one (an older host answers `unknown_message_type`, the offer expired
    // or the recipient accepted first) restore the deck the server still holds so the desktop never
    // displays a deck that the started match will not use.
    private void ReconcileInviteDeck()
    {
        if (invitation == null)
        {
            inviteDeckPending = null;
            inviteDeckDirty = false;
            if (saved != null) inviteDeck = null;
            return;
        }
        if (inviteDeckPending == null || pending != null || !SenderWaiting) return;
        inviteDeckPending = null;
        inviteDeckDirty = false;
        var fallback = inviteDeck;
        Feedback("未能更换约战套牌，已恢复为发出约战时的套牌；对方确认时按该套牌开局。");
        if (fallback == null || Mode == null || loaded != Mode.Id || invitation.Mode != Mode.Id) return;
        if (fallback.Id == "linked")
        {
            foreach (var old in deck.Items.Cast<DeckItem>().Where(item => item.Deck.Id == "linked").ToArray())
                deck.Items.Remove(old);
            var linked = new DeckItem(fallback);
            deck.Items.Insert(0, linked);
            deck.SelectedIndex = 0;
            picked = linked.Deck;
            transientDeck = (loaded, fallback, Guid.Empty);
            return;
        }
        var row = deck.Items.Cast<DeckItem>().FirstOrDefault(item => item.Deck.Id == fallback.Id && SameDeck(item.Deck, fallback));
        if (row == null) return;
        deck.SelectedIndex = deck.Items.IndexOf(row);
        picked = row.Deck;
    }

    private void ResetFriends()
    {
        ClearEvent();
        initiallyOnline = false;
        arenaQueued = false;
        selectedProfile = null;
        arenaProfiles = [];
        pairedDeck = null;
        arenaRequest = null;
        picked = null;
        self = null;
        nonceRequest = loginRequest = null;
        invitation = null;
        inviteDeck = null;
        inviteDeckPending = null;
        inviteDeckDirty = false;
        players = [];
        PopulateFriends();
    }

    private async Task HandleSocial(MatchClient connection, ProtocolEnvelope msg)
    {
        if (connection != client || saved != null) return;
        switch (msg.Type)
        {
            case IdentityNonce when msg.RequestId == nonceRequest && nonceRequest != null:
                nonceRequest = null;
                try
                {
                    var proof = identity.Sign(msg.Read<IdentityNonceDto>(), nickname.Text);
                    loginRequest = connection.NextId();
                    await Send(IdentifyPlayer, proof, loginRequest);
                }
                catch (Exception e) when (e is CryptographicException or IOException or InvalidDataException or PlatformNotSupportedException)
                {
                    BoardLog.Current?.Record(BoardEvent.IdentityProblem, error: e);
                    wantsPresence = false;
                    loginRequest = null;
                    Note(InvitedBoard ? "本机无法建立玩家身份，请复制诊断。" : "此电脑无法建立玩家身份，仍可使用房间号。");
                    ShowProblem();
                }
                break;
            case PlayerRoster:
                var roster = msg.Read<RosterDto>();
                if (roster.Self.Id != identity.Number || roster.Players == null || roster.Players.Count > 512 ||
                    roster.Players.Any(p => p == null || !PlayerIdentity.IsId(p.Id) || p.Name == null || p.Name.Length > 32 ||
                        p.Name.Any(char.IsControl))) throw new InvalidDataException("invalid_player_roster");
                if (loginRequest != null && msg.RequestId == loginRequest)
                {
                    loginRequest = null;
                    if (roster.Self.Name != nickname.Text.Trim()) throw new InvalidDataException("unexpected_player_name");
                    self = roster.Self;
                    BoardLog.Current?.Record(BoardEvent.IdentityOnline);
                    if (ArenaActive) gateway?.ConfirmIdentity();
                    StoreContacts();
                }
                if (self == null) return;
                players = roster.Players;
                PopulateFriends();
                await ArenaOnline();
                break;
            case LeaveRoster:
                ResetFriends();
                break;
            case ChallengeNotice:
                var notice = msg.Read<ChallengeNoticeDto>();
                var choice = mode.Items.Cast<ModeChoice>().FirstOrDefault(m => m.Id == notice.Mode && m.Ruleset == notice.RulesetId);
                if (self == null || choice == null || notice.From == null || notice.To == null ||
                    (self.Id != notice.To.Id && self.Id != notice.From.Id) || !Guid.TryParseExact(notice.Id, "N", out _) ||
                    notice.Rules == null) throw new InvalidDataException("invalid_invitation");
                bool newInvite = invitation?.Id != notice.Id;
                // A same-id notice is either a revision acknowledgement for the waiting sender or
                // the recipient learning that the sender changed the pending deck.
                bool ackRevision = !newInvite && msg.RequestId != null && inviteDeckPending != null && pending == msg.RequestId;
                bool revisedByOther = !newInvite && !ackRevision && invitation != null && Receiving && !notice.Assigned;
                invitation = notice;
                if (newInvite) BoardLog.Current?.Record(Receiving ? BoardEvent.InviteReceived : BoardEvent.InviteSent);
                this.notice.Text = "";
                if (pending == msg.RequestId) pending = null;
                tabs.SelectedTab = lobby;
                if (newInvite && Receiving)
                {
                    if (notice.Assigned && ArenaPicked && Mode?.Id == notice.Mode)
                        pairedDeck = (deck.SelectedItem as DeckItem)?.Deck.Id;
                    binding = true;
                    mode.SelectedItem = choice;
                    binding = false;
                    practice.Checked = false;
                    policy.Text = Policy(notice.Rules);
                    await FetchDecks();
                }
                else if (newInvite)
                {
                    inviteDeck ??= (deck.SelectedItem as DeckItem)?.Deck;
                    inviteDeckPending = null;
                    if (inviteDeckDirty && SenderWaiting) { inviteDeckDirty = false; await ReviseInvitation(); }
                }
                else if (ackRevision)
                {
                    inviteDeck = inviteDeckPending;
                    inviteDeckPending = null;
                    Feedback("已更新约战套牌，对方确认后将以最新套牌开局。");
                    if (inviteDeckDirty && SenderWaiting) { inviteDeckDirty = false; await ReviseInvitation(); }
                }
                else if (revisedByOther)
                {
                    Feedback("对方更新了约战套牌，接受时将按最新套牌开局。");
                }
                break;
            case ChallengeEnded:
                var end = msg.Read<ChallengeEndDto>();
                if (invitation?.Id != end.Id) return;
                BoardLog.Current?.Record(BoardEvent.InviteEnded);
                invitation = null;
                pending = null;
                pairedDeck = null;
                inviteDeck = null;
                inviteDeckPending = null;
                inviteDeckDirty = false;
                if (ArenaActive) Feedback(end.Reason switch { "expired" => "约战已过期。","declined" => "邀请已拒绝。",
                    "cancelled" => "约战已取消。", "disconnected" => "对方已离线。",
                    "policy_changed" => "房规已更新，本次邀请已取消。请重新确认房规再邀请。", _ => "本次邀请已结束。" });
                if (end.Reason == "policy_changed") await AskArena(season);
                Note(end.Reason switch { "expired" => "约战已过期。", "declined" => "约战已拒绝。",
                    "cancelled" => "约战已撤回。", "operator_cancelled" => "运营方已取消约战。", "policy_changed" => "房规已变更，请重新邀请。", _ => "对方已下线。" });
                await FetchDecks();
                await RequestPeople();
                break;
        }
        RefreshButtons();
    }
}
