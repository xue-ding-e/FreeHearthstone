using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using SoloStone.MatchLink;
using SoloStone.Server.Core;
using SoloStone.Server.Host;
using SoloStone.Practice;
using SoloStone.Server.Protocol;
using SoloStone.Server.Rules;

namespace SoloStone.MatchLab;

internal static class UiCheck
{
    // Opt-in, disposable game UI probe. No network, save writes, real players or match actions.
    private static int RefereeWindow(string source)
    {
        string root=Path.GetFullPath(source);
        string reports=Path.Combine(root,"reports");
        if(!Path.GetFileName(root).Equals("SoloStoneMods",StringComparison.Ordinal) ||
            Directory.GetParent(root)?.Parent?.Name!="copy" || root==SoloStone.Diagnostics.BoardPaths.Root)
            throw new InvalidOperationException("Only a disposable isolated validation copy is permitted.");
        using var record=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"install.json")));
        if(record.RootElement.GetProperty("releaseVersion").GetString()?.StartsWith("0.9.0-lab.",StringComparison.Ordinal)!=true)
            throw new InvalidOperationException("Expected an isolated validation kit.");
        Guid run=SoloStone.Diagnostics.LinkedGame.CurrentRun(reports);
        using var owner=SoloStone.Diagnostics.LinkedGame.Open(root,run,0)??throw new Exception("Game not ready.");
        using var display=new RefereeGame();
        display.Bind(root,run,owner.Birth);
        var desk=new RefereeDraft(TournamentFormats.Standard(true),MatchMode.StandardCasual);
        desk.Act("pause");
        int before=-1;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        while(timer.Elapsed<TimeSpan.FromMinutes(4) && !owner.Ended.IsCancellationRequested)
        {
            display.Tick(desk);
            var now=desk.Act("view");
            if(now.Panel!.Step!=before)
                Console.WriteLine($"REFEREE F6 step={before=now.Panel.Step} side={now.Side} type={now.Panel.Subject} paused={now.Paused}");
            if(now.Stage=="complete"){Console.WriteLine("PASS local referee F6 and final choices");return 0;}
            Thread.Sleep(150);
        }
        return 1;
    }

    private static void CheckTournamentChannel(string root)
    {
        string path=Path.Combine(root,"team");
        using var link=new SeatLink(path);
        var frame=new LobbyFrame(Guid.NewGuid(),"主队 1 号","卡牌禁选","同时禁选",["选择","确认"],"",false,true,false,
            LobbyPage.Tournament,UntilUtcMs:DateTimeOffset.UtcNow.AddSeconds(30).ToUnixTimeMilliseconds(),
            Pictures:[new(0,"CS2_029",315,false)]);
        link.PollLobby(frame,"board-1");
        var read=SeatChannel.ReadLobby(path);
        if(read.Page!=LobbyPage.Tournament || read.UntilUtcMs!=frame.UntilUtcMs ||
            read.Pictures?.Single()!=frame.Pictures!.Single() ||
            SeatChannel.AcceptsLobby(read,new(read.Nonce,LobbyIntent.EventRow,2,"")) ||
            SeatChannel.AcceptsLobby(read,new(read.Nonce,LobbyIntent.CollectionPage,-1,"key\tcommand")) ||
            SeatChannel.AcceptsLobby(read,new(read.Nonce,LobbyIntent.Accept,-1,"")))
            throw new Exception("tournament context was not isolated");
        SeatChannel.SendLobby(path,read,LobbyIntent.EventRow,0);
        if(link.PollLobby(frame with {Nonce=Guid.NewGuid()},"board-2")!=null)
            throw new Exception("stale event selection reached another board");
        var current=SeatChannel.ReadLobby(path);
        SeatChannel.SendLobby(path,current,LobbyIntent.CollectionPage,-1,"CS2_029,CS2_024");
        if(link.PollLobby(frame,"board-2") is not {Intent:LobbyIntent.CollectionPage} ||
            link.PollLobby(frame,"board-2")!=null)throw new Exception("collection filter was not single use");
        Console.WriteLine("PASS F6 tournament nonce, stage isolation, local collection filter and timer");
    }

    private static void CheckBoardQueue(string root)
    {
        var path = Path.Combine(root, "board");
        var binding = Guid.NewGuid();
        var match = Guid.NewGuid();
        var seat = 2;
        var first = new BoardFrameDto(binding.ToString("N"), match.ToString(), seat, 1, 0, false, [new(19, [4])]);
        using var link = new SeatLink(path);
        var channel = link.Board;
        channel.Enqueue(first, "wild_ranked");
        channel.Enqueue(first with { Sequence = 2, Packets = [] }, "wild_ranked");
        var display = SeatChannel.ReadBoard(path);
        if (!display.LastingPoison) throw new Exception("default weapon lifetime lost by the board link");
        try
        {
            channel.Enqueue(first with { Sequence=3 }, "wild_ranked", false);
            throw new Exception("accepted a mid-match display rule change");
        }
        catch (InvalidDataException e) when(e.Message=="board_rule_changed") { }
        if (display.Format != 1 || display.Stamp.Sequence != 1) throw new Exception("frame overwritten before ack");
        SeatChannel.Acknowledge(path, display.Stamp with { Seat = 1 });
        channel.PollBoard(null, false);
        if (SeatChannel.ReadBoard(path).Stamp.Sequence != 1) throw new Exception("other seat advanced frame");
        SeatChannel.Acknowledge(path, display.Stamp);
        channel.PollBoard(null, false);
        var second = SeatChannel.ReadBoard(path);
        if (second.Stamp.Sequence != 2) throw new Exception("missing ordered frame");
        SeatChannel.Acknowledge(path, second.Stamp);
        channel.PollBoard(null, false);
        if (File.Exists(Path.Combine(path, SeatChannel.BoardFile))) throw new Exception("unreleased frame");
        var gesture = new BoardGesture(second.Stamp, "choice", 2, 0, 0, -1, 0, [4, 5]);
        EntityViewDto hero = new(1, "id", "test", "hero", seat, 0, 30, 30, 0);
        SideDto side = new(seat, "player", hero, hero, null, 0, 30, 0, 0, 0, []);
        PlayerViewDto view = new(seat, "p", side, side with { Seat = 1 }, [], [], [], []);
        var state = new StateSnapshotDto(match.ToString(), 0, "mulligan", 0, 0, view, [], "", null, 0);
        SeatChannel.SubmitBoard(path, gesture with { Stamp = gesture.Stamp with { Binding = Guid.NewGuid() } });
        if (channel.PollBoard(state, true) != null) throw new Exception("other binding sent a move");
        SeatChannel.SubmitBoard(path, gesture);
        if (channel.PollBoard(state, true) is not { Kind: "choice", Picks: [4, 5] }) throw new Exception("lost board gesture");
        SeatChannel.SubmitBoard(path, gesture);
        if (channel.PollBoard(state, true) != null) throw new Exception("repeated board input");
        Console.WriteLine("PASS ordered local board frames, seat binding and single-use input");
        var final = state with { Version = 3, Phase = "finished", WinnerSeat = 2, EndReason = "concede", Turn = 9 };
        if (channel.PublishResult(state) || channel.PublishResult(final with { MatchId = Guid.NewGuid().ToString() }) ||
            channel.PublishResult(final with { PlayerView = view with { Seat = 1 } }) || !channel.PublishResult(final) ||
            channel.PublishResult(final)) throw new Exception("incorrect result publication");
        var result = SeatChannel.ReadResult(path);
        var flow = new BoardResultFlow();
        if (flow.Accept(result, second.Stamp with { Binding = Guid.NewGuid() }, 1) ||
            !flow.Accept(result, second.Stamp, 2) || result.Outcome != 1 || result.Reason != 2 || result.Turns != 9 ||
            flow.Continue(3) || !flow.Show(7) || !flow.Continue(7) || flow.Continue(8))
            throw new Exception("terminal fallback or receipt did not apply once");
        foreach (int winner in new[] { 0, 1, 2 })
        {
            var withNativeBanner = new BoardResultFlow();
            withNativeBanner.Banner(1);
            var row = result with { Winner = winner, Reason = 3 };
            if (!withNativeBanner.Accept(row, second.Stamp, 1) || withNativeBanner.Show(2) ||
                !withNativeBanner.Show(2.3f) || row.Outcome != (winner == 0 ? 0 : winner == 2 ? 1 : -1))
                throw new Exception("native result timing or perspective");
        }
        var pending = new BoardResultFlow();
        pending.Finish(1); pending.Finish(4);
        if (pending.Show(8) || !pending.Show(9) || pending.Confirmed) throw new Exception("missing snapshot must not invent an outcome");
        SeatChannel.ReturnFromBoard(path, result.Stamp with { Seat = 1 });
        if (channel.TakeReturn()) throw new Exception("stale continue for another seat");
        if (!channel.AskContinue() || SeatChannel.ReadContinue(path) != result.Stamp)
            throw new Exception("desktop continue must address this result");
        SeatChannel.ReturnFromBoard(path, result.Stamp);
        if (!channel.TakeReturn() || channel.TakeReturn()) throw new Exception("result click must be one shot");
        channel.DetachBoard();
        if (File.Exists(Path.Combine(path, SeatChannel.ResultFile)) || File.Exists(Path.Combine(path, SeatChannel.ContinueFile)))
            throw new Exception("result leaked into next match");
        channel.Enqueue(first with { Match = Guid.NewGuid().ToString(), Challenge = Guid.NewGuid().ToString("N") }, "standard_ranked");
        if (channel.PublishResult(final) || channel.OpeningConsumed) throw new Exception("stale game reused");
        Console.WriteLine("PASS result handoff, win/loss/tie, concede, disconnect, native and fallback, next game");
    }

    private static void CheckResumeStore(string root)
    {
        var dir = Path.Combine(root, "resume-store");
        Directory.CreateDirectory(dir);
        string key = Guid.NewGuid().ToString();
        string token = new string('a', 64);
        var ticket = new LinkedResumeTicket("first.example:17890", key, token, "standard_casual", 2);
        if (!ticket.Valid || !ticket.Matches("first.example:17890") || ticket.Matches("second.example:17890") ||
            !LinkedResumeStore.Save(dir, ticket))
            throw new Exception("resume ticket validation");
        if (LinkedResumeStore.Load(dir) != ticket) throw new Exception("resume ticket round trip");
        if (ticket.ToString().Contains(token) || !(ticket with { MatchId = Guid.Parse(key).ToString("N") }).Valid)
            throw new Exception("ticket log redaction / compact match id");
        if (LinkedResumeStore.Save(dir, ticket with { MatchId = "not-a-guid" }) ||
            LinkedResumeStore.Save(dir, ticket with { Token = "short" }) ||
            LinkedResumeStore.Save(dir, ticket with { Endpoint = "" }) ||
            LinkedResumeStore.Save(dir, ticket with { Endpoint = "host\ntoken" }) ||
            LinkedResumeStore.Save(dir, ticket with { MatchId = Guid.Empty.ToString() }) ||
            LinkedResumeStore.Save(dir, ticket with { Mode = "unrecognised" }) ||
            LinkedResumeStore.Save(dir, ticket with { LastReceipt = -2 }) ||
            LinkedResumeStore.Save(dir, ticket with { Token = new string('a', 63) + "-" }))
            throw new Exception("invalid resume ticket accepted");
        File.WriteAllText(LinkedResumeStore.PathFor(dir), "tampered");
        if (LinkedResumeStore.Load(dir) != null) throw new Exception("tampered resume ticket loaded");
        LinkedResumeStore.Save(dir, ticket);
        LinkedResumeStore.Clear(dir);
        if (LinkedResumeStore.Load(dir) != null || File.Exists(LinkedResumeStore.PathFor(dir)))
            throw new Exception("resume ticket not cleared");
        if (LinkedResumeStore.Load(Path.Combine(dir, "missing")) != null) throw new Exception("missing folder loaded a ticket");
        // A restarted helper retries a persisted ticket three times and a live saved seat five
        // times before clearing the seat and falling back to the lobby.
        if (LinkedRejoinPolicy.GiveUp(false, 2) || !LinkedRejoinPolicy.GiveUp(false, 3) ||
            LinkedRejoinPolicy.GiveUp(true, 4) || !LinkedRejoinPolicy.GiveUp(true, 5))
            throw new Exception("resume retry policy");
        Console.WriteLine("PASS linked resume ticket store, validation and retry policy");
    }

    private static void CheckBoardReattach(string root)
    {
        var path = Path.Combine(root, "reattach");
        using var link = new SeatLink(path);
        var channel = link.Board;
        var binding = Guid.NewGuid();
        var match = Guid.NewGuid();
        var first = new BoardFrameDto(binding.ToString("N"), match.ToString(), 1, 1, 0, false, [new(19, [4])]);
        channel.Enqueue(first, "standard_casual");
        var frame = SeatChannel.ReadBoard(path);
        if (frame.Stamp.Sequence != 1 || frame.Stamp.Version != 0) throw new Exception("opening frame");
        SeatChannel.Acknowledge(path, frame.Stamp);
        channel.PollBoard(null, false);
        channel.Enqueue(first with { Sequence = 2, Version = 1, Packets = [] }, "standard_casual");
        frame = SeatChannel.ReadBoard(path);
        if (frame.Stamp.Sequence != 2 || frame.Stamp.Version != 1) throw new Exception("live stream continuation");
        // A failed/left board asks for the same match to be re-served; the request is one-shot and
        // repeated requests inside the throttle interval are consumed but not acted on.
        int reports = 0;
        SeatChannel.RequestBoardReattach(path, Guid.NewGuid());
        if (!channel.TakeReattach(() => reports++) || reports != 1) throw new Exception("reattach request not taken");
        SeatChannel.RequestBoardReattach(path, Guid.NewGuid());
        if (channel.TakeReattach(() => reports++)) throw new Exception("reattach throttle ignored");
        if (File.Exists(Path.Combine(path, SeatChannel.BoardReattach))) throw new Exception("reattach request not consumed");
        Thread.Sleep(1600);
        SeatChannel.RequestBoardReattach(path, Guid.NewGuid());
        if (!channel.TakeReattach(() => reports++)) throw new Exception("reattach not allowed after the interval");
        // Re-serving the match: ResetStream retires the old stream; a new binding at sequence 1 at
        // the current version is a fresh replay of the same match, not a gap.
        channel.ResetStream();
        if (File.Exists(Path.Combine(path, SeatChannel.BoardFile)) || File.Exists(Path.Combine(path, SeatChannel.ResultFile)))
            throw new Exception("old stream survived reset");
        var replay = new BoardFrameDto(Guid.NewGuid().ToString("N"), match.ToString(), 1, 1, 5, false, [new(19, [9, 9])]);
        channel.Enqueue(replay, "standard_casual");
        var resumed = SeatChannel.ReadBoard(path);
        if (resumed.Stamp.Sequence != 1 || resumed.Stamp.Version != 5 ||
            resumed.Stamp.Binding != Guid.ParseExact(replay.Challenge, "N"))
            throw new Exception("replayed stream did not restart at the current state");
        Console.WriteLine("PASS board reattach request, throttle, stream reset and replayed opening");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--referee-live",var lab])return RefereeWindow(lab);
        if (args is ["--test-gateway-login"])
        {
            // Disposable pipe peer for installer QA. Uses the production prompt and
            // post-identity notification, with no game, contacts, network or real user.
            const string testSession = "login-check";
            Environment.SetEnvironmentVariable("HOU_ARENA_SESSION",testSession);
            ArenaWire.Accept(testSession);
            if (!ArenaWire.Attached) return 3;
            var login = new GatewayLogin("login.example",linked:true);
            if (login.BoardPin == null || !login.Prompt() || login.PlayerName != "联调玩家") return 4;
            login.ConfirmIdentity();
            login.ConfirmIdentity();
            return 0;
        }
        if (args is ["--test-arena-streams"])
        {
            const string testSession = "isolated-stdio";
            Environment.SetEnvironmentVariable("HOU_ARENA_SESSION",testSession);
            ArenaWire.Accept("stale");
            if (ArenaWire.Attached) return 3;
            ArenaWire.Accept(testSession);
            if (!ArenaWire.Attached) return 4;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var first = ArenaWire.Read(timeout.Token);
            ArenaWire.Send("login", new { waiting = true });
            var row = first.GetAwaiter().GetResult();
            if (row is not ["connect","中文昵称",var ticket] || !WebSocketMatchTransport.ValidTicket(ticket)) return 5;
            ArenaWire.Send("desk",new { nickname=row[1], online=true });
            if (ArenaWire.Read(timeout.Token).GetAwaiter().GetResult() is not ["queue","standard_ranked","join"]) return 6;
            ArenaWire.Send("notice",new { text="匹配中" });
            return 0;
        }
        ApplicationConfiguration.Initialize();
        Application.SetDefaultFont(new Font("Microsoft YaHei UI", 10f));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        if (args is ["--host-rules"]) return HostRulesChecks.Run();
        bool realWindow = args is ["--linked-window"];
        if (realWindow) SeatForm.RequirePrivateGame();
        var root = Directory.CreateTempSubdirectory("solo-ui-");
        DisplaySettings.Root = root.FullName;
        // There is no common duration for three independent UI games. Only a completed
        // transition earns more time. Per-step deadlines and the action bound still apply.
        using var stop = new CancellationTokenSource(realWindow ? TimeSpan.FromSeconds(630) : TimeSpan.FromMinutes(3));
        using var host = new GameServer(new(IPAddress.Loopback, 0, Path.Combine(root.FullName, "runtime")));
        var ep = host.Start();
        var server = Task.Run(() => host.RunAsync(stop.Token));
        try
        {
            SeatShortcutChecks.Run();
            CheckBoardQueue(root.FullName);
            CheckTournamentChannel(root.FullName);
            CheckResumeStore(root.FullName);
            CheckBoardReattach(root.FullName);
            if (args is ["--board-only"]) return 0;
            // Automation uses disposable identities and a separate settings directory.
            using var a = new SeatForm(ep, false, true, device: new FriendIdentity(false, ECDsa.Create(ECCurve.NamedCurves.nistP256)));
            using var b = new SeatForm(ep, true, true, device: new FriendIdentity(true, ECDsa.Create(ECCurve.NamedCurves.nistP256)));
            string? capture = args is ["--capture", var directory] ? Directory.CreateDirectory(directory).FullName : null;
            Exception? failure = null;
            a.Invite += b.AcceptInvite;
            a.ModeSelected += b.UseMode;
            foreach (var form in new[] { a, b })
            {
                form.ShowInTaskbar = false;
                form.Opacity = 0;
                form.Size = new Size(1060, 1000);
            }
            a.Shown += async (_, _) =>
            {
                try
                {
                    if(args is ["--tournament-window"])await SeatForm.TournamentWindows(a,b,ep,root.FullName,stop.Token);
                    else if (realWindow) await SeatForm.CheckPrivateGame(a, b, root.FullName, stop.Token);
                    else await SeatForm.Drive(a, b, root.FullName, capture, stop);
                }
                catch (Exception error) { failure = error; }
                finally { b.Close(); a.Close(); }
            };
            b.Show();
            Application.Run(a);
            if (failure != null) throw failure;
            Console.WriteLine("MATCH_LAB_WINDOWS PASS");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            stop.Cancel();
            server.GetAwaiter().GetResult();
            root.Delete(true);
        }
    }
}

internal sealed partial class SeatForm
{
    protected override bool ShowWithoutActivation => true;
    internal static async Task Drive(SeatForm a, SeatForm b, string root, string? capture, CancellationTokenSource watchdog)
    {
        var token = watchdog.Token;
        var pair = new[] { a, b };
        void Capture(Control control, string name)
        {
            if (capture == null) return;
            using var bmp = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
            bmp.Save(Path.Combine(capture, name + ".png"));
        }
        async Task Until(Func<bool> done, string phase)
        {
            for (int i = 0; i < 650; i++)
            {
                await Task.Delay(12, token);
                if (done())
                {
                    watchdog.CancelAfter(TimeSpan.FromMinutes(3));
                    return;
                }
            }
            throw new TimeoutException(phase + " " + string.Join(" / ", pair.Select(p =>
                p.status.Text + " " + p.notice.Text + " " + p.client?.State?.Phase + " " + p.client?.State?.Version)));
        }
        var journal = new MatchJournal(Path.Combine(root, "runtime"));
        string gameFolder = Path.Combine(root, "local-game");
        using var link = new SeatLink(gameFolder);
        try { using var invalid = new SeatLink(gameFolder); throw new InvalidOperationException("multiple writers"); }
        catch (IOException) { }
        int linkedActions = 0;
        async Task SubmitLinked(SeatForm form, int index, int mask = 0)
        {
            var state = form.client!.State!;
            link.Poll(form.board, state, true);
            var visible = SeatChannel.ReadView(gameFolder);
            if (!visible.Proof.IsPlayerSafe() || visible.Seat != form.saved!.Seat ||
                visible.Version != state.Version || visible.Match != Guid.Parse(state.MatchId))
                throw new InvalidDataException("wrong game seat");
            SeatChannel.Submit(gameFolder, visible, index, mask);
            var move = link.Poll(form.board, state, true) ?? throw new InvalidDataException("game input lost");
            SeatChannel.Submit(gameFolder, visible, index, mask);
            if (link.Poll(form.board, state, true) != null) throw new InvalidDataException("reused game input");
            if (mask != 0 && !move.MulliganEntityIds.SequenceEqual(state.PlayerView!.MulliganOffer.Take(1)))
                throw new InvalidDataException("incorrect mulligan subset");
            linkedActions++;
            await form.Submit(ProtocolMessageTypes.Action, move);
        }
        foreach (string variant in new[] { "custom", "hero", "deck" })
        {
            bool draft = variant != "custom";
            bool heroDraft = variant == "hero";
            await Until(() => a.enter.Enabled && b.deck.Items.Count >= 2, "connect");
            if (!draft)
            {
                foreach (var side in pair)
                {
                    if (!side.build.Enabled) throw new InvalidOperationException("custom deck editor disabled");
                    using var workshop = new DeckWorkshop(side.editorCatalog, side.Mode!.Value,
                        side.client!.Hello.PlatformRules, side.custom) { Opacity = 0, ShowInTaskbar = false };
                    workshop.Show();
                    var result = workshop.BuildCustom(side.joining ? "HERO_01" : "HERO_08", Capture);
                    side.LoadLibrary(result.Id);
                    side.priorSelection = result.Id;
                    if ((side.deck.SelectedItem as DeckItem)?.Deck.Id != result.Id)
                        throw new InvalidOperationException("custom deck selection lost");
                }
            }
            Capture(a, "lobby");
            if (draft)
            {
                a.tabs.SelectedTab = a.settings;
                a.editor.EnableDraft(heroDraft);
                Capture(a, "rules");
                a.tabs.SelectedTab = a.lobby;
            }
            if (!draft)
            {
                await a.RegisterPlayer();
                await b.RegisterPlayer();
                await Until(() => a.self != null && b.self != null, "players online");
                await a.RequestPeople();
                await Until(() => a.players.Count == 1 && a.players[0].Id == b.self!.Id, "friend presence");
                a.tabs.SelectedTab = a.friends;
                a.favorite.PerformClick();
                if (!a.identity.Favorites.ContainsKey(b.self!.Id)) throw new InvalidDataException("friend not pinned");
                Capture(a, "friends");
                a.tabs.SelectedTab = a.lobby;
                await a.SendLobbyView(link);
                var view = SeatChannel.ReadLobby(gameFolder);
                var priorDeckId = ((DeckItem)a.deck.SelectedItem!).Deck.Id;
                var code = DeckCodes.Encode(a.Mode!.Value, ((DeckItem)a.deck.SelectedItem!).Deck);
                SeatChannel.SendLobby(gameFolder, view, LobbyIntent.UseDeck, -1, code);
                await a.SendLobbyView(link);
                if ((a.deck.SelectedItem as DeckItem)?.Deck.Id != "linked")
                    throw new InvalidDataException("in-game deck transfer rejected");
                a.deck.SelectedItem = a.deck.Items.Cast<DeckItem>().Single(d => d.Deck.Id == priorDeckId);
                await a.SendLobbyView(link);
                var selected = SeatChannel.ReadLobby(gameFolder);
                if (selected.Nonce == view.Nonce || SeatChannel.AcceptsLobby(selected,
                    new LobbyInput(view.Nonce, LobbyIntent.Invite, 0, ""))) throw new InvalidDataException("stale invitation");
                SeatChannel.SendLobby(gameFolder, selected, LobbyIntent.Invite, 0);
                await a.SendLobbyView(link);
                await Until(() => b.Receiving && b.acceptChallenge.Enabled && a.invitation != null, "incoming invitation");
                if (b.self.Id != b.invitation!.To.Id || b.invitation.From.Id != a.self!.Id)
                    throw new InvalidDataException("wrong friend");
                b.deck.SelectedItem = b.deck.Items.Cast<DeckItem>().Single(row => Guid.TryParse(row.Deck.Id, out _));
                Capture(b, "incoming");
                string second = Path.Combine(root, "second-game");
                using var guest = new SeatLink(second);
                await b.SendLobbyView(guest);
                var prompt = SeatChannel.ReadLobby(second);
                SeatChannel.SendLobby(second, prompt, LobbyIntent.Accept);
                await b.SendLobbyView(guest);
                Console.WriteLine("PASS friend list, F6 deck transfer, nonce binding, specific player challenge and acceptance");
            }
            else
            {
                a.enter.PerformClick();
                await Until(() => b.enter.Enabled, "invite");
                if (b.currentList?.Room?.Rules.NeedsDraft() != draft || b.build.Enabled == draft)
                    throw new InvalidOperationException("room rules missing in preview");
                b.enter.PerformClick();
            }
            if (draft)
            {
                for (int i = 0; i < 4; i++)
                {
                    await Until(() => pair.All(f => f.client?.Draft?.Revision == i && f.client?.Draft?.ActiveSeat != 0)
                        && pair.Any(p => p.move.Enabled), "ban-pick " + i);
                    var seat = pair.Single(p => p.move.Enabled);
                    if (heroDraft)
                    {
                        string heroId = new[] { "HERO_02", "HERO_03", "HERO_01", "HERO_08" }[i];
                        seat.choice.SelectedItem = seat.choice.Items.Cast<DraftChoice>().Single(p => p.Id == heroId);
                    }
                    Capture(seat, heroDraft ? "hero" : "draft");
                    seat.move.PerformClick();
                }
            }
            if (heroDraft)
            {
                await Until(() => pair.All(p => p.client?.Draft?.Phase == "building" && p.move.Enabled), "draft build");
                foreach (var side in pair)
                {
                    side.choice.SelectedItem = side.choice.Items.Cast<DeckItem>().Single(d => Guid.TryParse(d.Deck.Id, out _));
                    if (!side.buildAfterPick.Enabled) throw new InvalidOperationException("hero crafting unavailable");
                }
                a.move.PerformClick();
                await Until(() => b.client!.Draft!.LockedA && b.move.Enabled && !a.move.Enabled, "hero lock");
                if (b.choice.SelectedItem is not DeckItem choice || !Guid.TryParse(choice.Deck.Id, out _))
                    throw new InvalidOperationException("peer action reset my selection");
                Capture(b, "lock");
                b.move.PerformClick();
            }
            await Until(() => pair.All(p => p.client?.State?.Phase == "mulligan" && p.pending == null), "deal");
            Capture(a, "opening");
            if (!draft)
            {
                a.proofs.Opacity = 0;
                a.proofs.Toggle(a);
                a.proofs.CheckDisplay();
                Capture(a.proofs, "proof");
                a.proofs.Hide();
            }
            if (!draft)
            {
                await SubmitLinked(a, 0, 1);
                b.board.AutoPlay();
            }
            else foreach (var seat in pair) seat.board.AutoPlay();
            await Until(() => pair.All(p => p.client?.State?.Version == 1), "mulligan");
            if (!draft)
            {
                await b.client!.DisposeAsync();
                await Until(() => b.client is { Disconnected: false, State.Version: 1 } && a.client!.PeerOnline,
                    "resume");
            }
            int steps = 0;
            while (!a.ended && steps++ < 450)
            {
                var state = a.client!.State!;
                var seat = pair[state.ActiveSeat - 1];
                if (steps == 8) Capture(seat, "main");
                if (seat == a && !draft)
                {
                    var game = seat.board.Project(true);
                    var index = Array.IndexOf(game.Moves, PracticePilot.Choose(state));
                    await SubmitLinked(a, index);
                }
                else seat.board.AutoPlay();
                await Until(() => pair.All(p => p.client?.State?.Version > state.Version && p.pending == null), "play");
                if (a.client.State!.PublicHash != b.client!.State!.PublicHash) throw new InvalidDataException("diverged");
                if (steps % 40 == 0)
                    Console.WriteLine($"UI progress variant={variant} actions={steps} turn={state.Turn} phase={state.Phase}");
            }
            if (!a.ended || !b.ended) throw new InvalidOperationException($"unfinished {variant}, turn {a.client!.State!.Turn}");
            var id = Guid.Parse(a.saved!.MatchId);
            var replay = MatchJournal.Verify(journal.PathFor(id), new RulesetCatalog());
            if (!draft || heroDraft)
            {
                var header = JsonSerializer.Deserialize<MatchHeader>(File.ReadLines(journal.PathFor(id)).First(), ProtocolJson.Options)!;
                foreach (var side in pair)
                {
                    var picked = heroDraft ? side.custom.Read(side.Mode!.Ruleset, _ => { }).First(s => s.Complete).Deck
                        : ((DeckItem)side.deck.SelectedItem!).Deck;
                    var submitted = side.joining ? header.Second : header.First;
                    if (picked.HeroId != submitted.HeroId || !picked.Cards.SequenceEqual(submitted.DeckCardIds) ||
                        !Guid.TryParseExact(picked.Id, "N", out _)) throw new InvalidOperationException("wrong submitted deck");
                }
                Console.WriteLine("PASS custom decks reach both seats in saved order");
            }
            foreach (var seat in pair)
                ReceiptVerifier.Compare(replay, Path.Combine(root, "receipts", seat.seatName, id.ToString("N") + ".jsonl"));
            Console.WriteLine($"PASS UI variant={variant} steps={steps} receipts={replay.CompletedOpenings().Count} both verified");
            foreach (var seat in pair) seat.leave.PerformClick();
        }
        if (linkedActions < 4) throw new InvalidOperationException("missing linked actions");
        Console.WriteLine($"PASS shared in-game channel moves={linkedActions}, single-use and seat bound");
    }
}

internal sealed partial class DeckWorkshop
{
    protected override bool ShowWithoutActivation => true;
    internal PresetDto BuildCustom(string heroId, Action<Control, string> capture)
    {
        New(heroId);
        name.Text = "联机测试套牌";
        var list = available.Where(c => c.Card.MaxAllowedInDeck == 2 && c.Card.Cost is >= 1 and <= 4
            && c.Card.Type == SabberStoneCore.Enums.CardType.MINION
            && !SabberStoneCore.Actions.FabledRules.IsFabled(c.Card.Id)
            && !SabberStoneCore.Actions.DeckbuildingRules.HasSideboard(c.Card.Id)
            && c.Card[(SabberStoneCore.Enums.GameTag)997] == 0)
            .DistinctBy(c => c.Card.Identity).Take(15).ToArray();
        foreach (var card in list)
        {
            cards.SelectedItem = card;
            add.PerformClick();
            add.PerformClick();
        }
        if (!save.Enabled) throw new InvalidOperationException("cannot use a complete deck: " + message.Text);
        string before = preview.Text;
        selected.SelectedIndex = 1;
        down.PerformClick();
        if (before == preview.Text) throw new InvalidDataException("order digest unchanged");
        remove.PerformClick();
        if (save.Enabled) throw new InvalidOperationException("incomplete deck accepted");
        SaveDeck(false, false);
        if (saved.SelectedItem is not LocalDeckLibrary.Saved stored || stored.Complete || stored.Deck.Cards.Count != 29)
            throw new InvalidOperationException("draft missing");
        search.Text = list[0].Card.Id;
        cards.SelectedItem = available.Single(c => c.Card.Id == list[0].Card.Id);
        add.PerformClick();
        search.Clear();
        if (!save.Enabled) throw new InvalidOperationException(message.Text);
        capture(this, "editor");
        save.PerformClick();
        return Result ?? throw new InvalidOperationException("no saved deck");
    }
}

internal sealed partial class RoomEditor
{
    internal void EnableDraft(bool heroes)
    {
        if (heroes) heroDraft.Checked = true;
        else draft.Checked = true;
    }
}

internal sealed partial class GameTable
{
    internal void AutoPlay()
    {
        if (busy) throw new InvalidOperationException("not ready for input");
        if (swap.Count != 0) swap.First().Value.Checked = true;
        if (options.Items.Count == 0)
        {
            if (!end.Enabled) throw new InvalidOperationException("no action");
            end.PerformClick();
            return;
        }
        var best = options.Items.Cast<ActionRow>().OrderBy(r => r.Action.Kind switch
        {
            ClientActionKind.Attack => 0, ClientActionKind.PlayCard => 1, ClientActionKind.HeroPower => 2, _ => 3
        }).ThenBy(r => r.Action.TargetEntityId == state!.PlayerView!.Opponent.Hero.EntityId ? 0 : 1).First();
        options.SelectedItem = best;
        if (!apply.Enabled) throw new InvalidOperationException("disabled");
        apply.PerformClick();
    }
}

internal sealed partial class ProofInspector
{
    protected override bool ShowWithoutActivation => true;
    internal void CheckDisplay()
    {
        previous.PerformClick();
        if (!caption.Text.Contains("已洗牌")) throw new InvalidOperationException("missing shuffle");
        previous.PerformClick();
        if (!caption.Text.Contains("双方提交")) throw new InvalidOperationException("missing submission");
        follow.PerformClick();
        if (!caption.Text.Contains("已发牌")) throw new InvalidOperationException("missing deal");
        if (digest.Lines.Count(s => s.Contains("SHA-256")) != 4 || digest.Lines.Count(s => s.Contains("MD5")) != 4
            || digest.Lines.Count(s => s.EndsWith(new string('*', 32))) != 8
            || digest.Lines.Count(s => s.Contains("MD5") && s.EndsWith(new string('*', 16))) != 4)
            throw new InvalidOperationException("proof display");
        open.Checked = true;
        size.Value = 11;
        corner.SelectedIndex = 2;
        if (DisplaySettings.Load(path) != new DisplaySettings(true, 2, 11)) throw new InvalidDataException("preferences");
        open.Checked = false;
    }
}
