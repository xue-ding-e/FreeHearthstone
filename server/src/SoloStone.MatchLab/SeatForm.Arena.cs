using System.Text;
using System.Text.Json;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

// Only the verified linked client has a private stdio peer. No listening socket, command
// interpolation or plaintext ticket in command-line arguments, logs, game files or settings.
internal static class ArenaWire
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static StreamReader? reader;
    private static StreamWriter? writer;
    internal static bool Attached => writer != null;
    internal static void Accept(string? session)
    {
        if (string.IsNullOrEmpty(session) || Environment.GetEnvironmentVariable("HOU_ARENA_SESSION") != session ||
            !Console.IsInputRedirected || !Console.IsOutputRedirected) return;
        Environment.SetEnvironmentVariable("HOU_ARENA_SESSION", null);
        reader = new StreamReader(Console.OpenStandardInput(), Utf8, false);
        writer = new StreamWriter(Console.OpenStandardOutput(), Utf8) { AutoFlush = true };
    }
    internal static void Send(string topic, object data) => SendRaw(topic, JsonSerializer.Serialize(data, ProtocolJson.Options));
    internal static void SendRaw(string topic, string json)
    {
        if (writer == null) return;
        try { writer.WriteLine("@arena\t" + topic + "\t" + json); }
        catch (IOException) { writer = null; }
    }
    internal static async Task<string[]?> Read(CancellationToken token)
    {
        if (reader == null) return null;
        try
        {
            // Console pipes can perform synchronous reads on Windows, even through a
            // StreamReader. Never let the Forms loop wait for the next desktop command.
            string? line = await Task.Run(async () => await reader.ReadLineAsync(token).ConfigureAwait(false), token).ConfigureAwait(false);
            if(line is {Length:>0 and <=8192} && (line.Length<=1200 || line.StartsWith("event\t",StringComparison.Ordinal)))
                return line.Split('\t');
            return null;
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or DecoderFallbackException) { return null; }
    }
}

internal sealed partial class SeatForm
{
    private readonly System.Windows.Forms.Timer arenaPulse = new() { Interval = 500 };
    private string? arenaLast, arenaRequest;
    private string season = "all";
    private PresetDto? picked;
    private bool arenaQueued;
    private string? pairedDeck;
    private RuleOption[] arenaProfiles = [];
    private RuleOption? selectedProfile;
    private RuleOption? SelectedProfile => selectedProfile?.Modes.Contains(Mode?.Id ?? "") == true ? selectedProfile : null;
    private string PolicyTitle => client?.Room?.Rules.Tuning?.Title ?? invitation?.Rules.Tuning?.Title ??
        (invitation==null ? SelectedProfile?.Title : null) ?? "默认规则";
    private string returnTicket = "";
    private bool initiallyOnline;
    private bool ArenaActive => ArenaWire.Attached && InvitedBoard;
    private bool ArenaPicked => deck.SelectedItem is DeckItem item && Mode is { } selected && selected.Id == loaded &&
        (item.Deck == picked || item.Deck.Id == "linked" && transientDeck?.Mode == selected.Id);
    private void ArenaStart()
    {
        if (!ArenaActive) return;
        arenaPulse.Tick += (_, _) => PublishArena();
        arenaPulse.Start();
        PublishArena();
        _ = ReadArena();
    }

    private void PublishArena()
    {
        if (!ArenaActive || IsDisposed || Disposing) return;
        // A revision that ended without its resent notice (older host, race with accept, expiry)
        // restores the deck the server still holds before the desktop state is rebuilt.
        ReconcileInviteDeck();
        var state = terminalSnapshot ?? client?.State;
        var view = state?.PlayerView;
        string stage = ended ? "finished" : saved != null ? link?.Board.OpeningConsumed == true ? "playing" :
            openingPublished ? "ready" : "waiting" : !connected ? "connecting" : self == null ? "auth" : "lobby";
        var roster = players.Select(p => new { p.Id, p.Name, p.Busy, favorite = identity.Favorites.ContainsKey(p.Id), online = true })
            .Concat(identity.Favorites.Where(kv => kv.Key != self?.Id && players.All(p => p.Id != kv.Key))
                .Select(p => new { Id = p.Key, Name = p.Value, Busy = false, favorite = true, online = false })).ToArray();
        var list = saved == null && Mode?.Id == loaded ? deck.Items.Cast<DeckItem>()
            .Select((d,i) => new { index = i, name = d.Deck.Name, hero = LabStyle.Hero(d.Deck.HeroId), selected = ArenaPicked && deck.SelectedIndex == i })
            .ToArray() : [];
        var wire = JsonSerializer.Serialize(new
        {
            stage, online = connected && (self != null || saved != null), nickname = self?.Name ?? nickname.Text, number = self?.Id ?? "",
            mode = saved?.Mode ?? Mode?.Id, modes = mode.Items.Cast<ModeChoice>().Select(m => m.Id).Where(SupportedMode).ToArray(),
            profile = invitation?.Rules.Profile ?? (invitation == null ? SelectedProfile?.Id : null) ?? "",
            policy_title = PolicyTitle,
            counts_for_rank = client?.Room?.Rules.Tuning?.CountsForRank ?? invitation?.Rules.Tuning?.CountsForRank ??
                (invitation==null ? SelectedProfile?.CountsForRank : null),
            seconds = state?.DisplayUntilUtcMs is long until ? Math.Max(0,(until-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000) : -1,
            available = pending == null && connected && self != null && saved == null && !composing && !lobbyBusy,
            roster, decks = list, selected = ArenaPicked, queued = arenaQueued, assigned = invitation?.Assigned == true,
            self_ready = invitation?.SelfReady == true, other_ready = invitation?.OtherReady == true,
            invite = invitation?.Id ?? "", invite_expires = invitation?.Expires.ToUnixTimeMilliseconds() ?? 0,
            // The deck picker stays usable for the waiting sender of a direct invite and for a
            // recipient choosing a deck; confirmed quick-match seats lock the submitted deck.
            deck_adjustable = saved == null && Mode?.Id == loaded && DeckAdjustable,
            incoming = Receiving, opponent = view?.Opponent.DisplayName ?? Rival?.Name ?? "",
            revision=state?.Version ?? -1, turn = state?.Turn ?? 0, outcome = !ended || view == null ? 0 : state!.WinnerSeat is not int winner ? 0 : winner == view.Seat ? 1 : -1,
            reason = state?.EndReason ?? "", result_action = returnTicket, problem = boardProblem, retry = !connected && session == null, denied = gateway?.Rejected == true
        }, ProtocolJson.Options);
        if (wire == arenaLast) return;
        arenaLast = wire;
        ArenaWire.SendRaw("desk",wire);
        // Never serialize a full snapshot, contact list, nickname, account, match ID, random
        // seed or a resume token to automation. The local launcher drops this when disabled.
        if (view==null || !connected || saved==null) ArenaWire.SendRaw("player-view","null");
        else
        {
            var visible=client?.Room is { } lockedRoom
                ? OfficialCatalog.Localize(view, RulesetCatalog.BoardUsesLastingPoison(lockedRoom))
                : OfficialCatalog.Localize(view);
            ArenaWire.Send("player-view",new {
                stage,turn=state!.Turn,version=state.Version,seat=visible.Seat,active_seat=state.ActiveSeat,
                own=visible.Own with {DisplayName=""},opponent=visible.Opponent with {DisplayName=""},
                hand=visible.Hand,choices=visible.Choices,secrets=visible.Secrets
            });
        }
    }

    private static bool SupportedMode(string? id) => id is "standard_casual" or "standard_ranked" or "wild_ranked" or "wild_casual";
    private void Feedback(string text) => ArenaWire.Send("notice", new { text });
    private async Task AskArena(string period)
    {
        if (!ArenaActive || self == null || saved != null || !connected || arenaRequest != null || client == null) return;
        season = period;
        arenaRequest = client.NextId();
        await Send(ProtocolMessageTypes.ArenaSummary, new ArenaQueryDto(season,1), arenaRequest);
    }
    private async Task ArenaOnline()
    {
        if (!ArenaActive || initiallyOnline) return;
        initiallyOnline = true;
        PublishArena();
        await AskArena(season);
    }
    private void ArenaReceived(ProtocolEnvelope envelope)
    {
        if (!ArenaActive || arenaRequest == null || envelope.RequestId != arenaRequest) return;
        arenaRequest = null;
        var summary = envelope.Read<ArenaSummaryDto>();
        if (summary.Season != season) return;
        arenaProfiles = (summary.Profiles ?? []).Where(p=>p is { Modes.Length: <= 4, Title.Length: <= 36, Id.Length: <= 40 }
            && !p.Title.Any(char.IsControl) && !p.Id.Any(char.IsControl)).Take(16).ToArray();
        if (selectedProfile != null && !arenaProfiles.Any(p=>p.Id==selectedProfile.Id && p.Revision==selectedProfile.Revision))
        {
            selectedProfile=null;
            Feedback("房规版本已更新，请重新选择。");
        }
        ArenaWire.Send("table", summary);
        BoardLog.Current?.Record(BoardEvent.StatisticsReceived,summary.Ranks.Length);
    }
    private async Task ReadArena()
    {
        var stop = lifetime.Token;
        while (!stop.IsCancellationRequested && !GamePresence.Ending.IsCancellationRequested)
        {
            var request = await ArenaWire.Read(stop);
            if (stop.IsCancellationRequested || IsDisposed || GamePresence.Ending.IsCancellationRequested) return;
            if (request == null)
            {
                // The game owns the session. An unexpected shell crash must not abandon a live match.
                arenaPulse.Stop();
                ShowInTaskbar = true;
                Opacity = 1;
                WindowState = FormWindowState.Minimized;
                Show();
                return;
            }
            try
            {
                if (request[0] is "event" or "watch")
                {
                    await EventAction(request);
                    continue;
                }
                if (request is ["view-refresh"]) { arenaLast=null;PublishArena();continue; }
                if (request is ["retry"] && !connected && session == null)
                {
                    if (gateway?.Rejected == true)
                    {
                        if (!gateway.Prompt()) return;
                        nickname.Text = gateway.PlayerName ?? nickname.Text;
                    }
                    Start();
                    continue;
                }
                if (request is ["stats", var period] && period.Length <= 7) { await AskArena(period); continue; }
                if (request is ["refresh"]) { await RequestPeople(); await AskArena(season); continue; }
                if (request is ["again",var receipt] && ended && terminalSnapshot != null &&
                    returnTicket.Length == 32 && returnTicket == receipt && saved != null)
                {
                    if (link == null || !link.Board.OpeningConsumed) ReturnToLobby();
                    else
                    {
                        link.Board.PublishResult(terminalSnapshot);
                        if (link.Board.AskContinue()) Feedback("正在返回好友大厅，游戏继续运行。");
                    }
                    continue;
                }
                if (saved != null || self == null || pending != null || !connected || composing || lobbyBusy || Mode == null)
                { Feedback("当前对局或连接状态已变化，请稍后再试。"); continue; }
                if (request is ["rules",var rule] && !arenaQueued && invitation == null)
                {
                    selectedProfile = rule=="default" ? null :
                        arenaProfiles.FirstOrDefault(p=>p.Id==rule && p.Modes.Contains(Mode.Id));
                    PublishArena();
                    continue;
                }
                if (request is ["queue", _, "join"] && SelectedProfile!=null)
                { Feedback("快速匹配仅使用默认规则，自定义房规请邀请好友。");continue; }
                if (request is ["queue",var target, var action] && target == Mode.Id && SupportedMode(target) &&
                    loaded == target && invitation == null && (action == "leave" || action == "join" && ArenaPicked))
                {
                    await Submit(ProtocolMessageTypes.ArenaQueue,new QueueRequestDto(target,action == "join"));
                    continue;
                }
                if (arenaQueued) { Feedback("请先取消快速匹配。"); continue; }
                if (request is ["personal",var title,var code] && title.Length <= 48 && !title.Any(char.IsControl) &&
                    DeckAdjustable && Mode.Id == loaded && !Drafting)
                {
                    try
                    {
                        var candidate = DeckCodes.Decode(Mode.Value,"### " + title + "\n" + code);
                        SelectCollectionDeck(Mode,candidate);
                        picked = (deck.SelectedItem as DeckItem)?.Deck;
                        BoardLog.Current?.Record(BoardEvent.DeckApplied);
                        Feedback("已通过当前模式的本地校验，可在对战页核对并邀请好友。");
                        // A waiting inviter's personal deck replaces the pending challenge's deck
                        // through the same validated revision path as the preset deck list.
                        await AfterDeckChanged();
                    }
                    catch (SoloStone.Server.Core.MatchException ex)
                    {
                        BoardLog.Current?.Record(BoardEvent.DeckRejected);
                        Feedback("暂不能参战，完整卡表已保留。" + DeckProblem(Mode.Value, code, ex.Code));
                    }
                    PublishArena();
                    continue;
                }
                if (request is ["favorite", var key] && PlayerIdentity.IsId(key))
                {
                    if (!identity.Favorites.Remove(key) && players.FirstOrDefault(p => p.Id == key) is { } who)
                    {
                        if (identity.Favorites.Count >= 128) { Feedback("收藏夹已满。"); continue; }
                        identity.Favorites[key] = who.Name;
                    }
                    StoreContacts(); PopulateFriends();
                }
                else if (request is ["mode", var id] && invitation == null && SupportedMode(id) && id != Mode.Id)
                {
                    var choice = mode.Items.Cast<ModeChoice>().FirstOrDefault(m => m.Id == id);
                    if (choice == null) continue;
                    picked = null;
                    transientDeck = null;
                    binding = true;
                    try { mode.SelectedItem = choice; }
                    finally { binding = false; }
                    await FetchDecks();
                }
                else if (request is ["deck", var format, var index] && format == Mode.Id && format == loaded &&
                    DeckAdjustable && int.TryParse(index,out int at) && at >= 0 && at < deck.Items.Count)
                {
                    deck.SelectedIndex = at;
                    picked = (deck.Items[at] as DeckItem)?.Deck;
                    if (picked?.Id != "linked") transientDeck = null;
                    BoardLog.Current?.Record(BoardEvent.DeckApplied);
                    // While waiting for the friend's answer the replacement is sent as a revision;
                    // this is the desktop's "switch deck while the invite is pending" path.
                    await AfterDeckChanged();
                }
                else if (request is ["invite", var person, var chosen, var idx, var profileId] &&
                    profileId==(SelectedProfile?.Id??"default") && PlayerIdentity.IsId(person) &&
                    invitation == null && ArenaPicked && chosen == Mode.Id && idx == deck.SelectedIndex.ToString() &&
                    players.Any(p => p.Id == person && !p.Busy))
                    await InviteSelected(person);
                else if (request is ["answer", var offer, var yes] && offer == invitation?.Id &&
                    (yes == "no" || yes == "yes" && Receiving && ArenaPicked))
                    await AnswerInvitation(yes == "yes");
                else Feedback("操作条件已变化，请刷新后再确认。");
                PublishArena();
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or ArgumentException)
            { Feedback("这次操作没有完成，请检查连接或切回游戏。"); }
        }
    }
}
