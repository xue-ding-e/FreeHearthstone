#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SoloStone.MatchLink;
using UnityEngine;

// Optional screen for an authenticated operator projection. This class never constructs an engine,
// enters a ladder game, grants a reward, reads network credentials or changes AppContainer policy.
internal static partial class ClientBridge
{
    private static string linkedDirectory;
    private static BoardDisplay linkedBoard;
    private static long linkedSent;
    private static long linkedProof = -1;
    private static float linkedPoll;
    private static float linkedHealthCheck;
    private static string linkedNote;
    private static float linkedNoteUntil;
    private static BoardResultFlow linkedResult;
    private static float linkedResultPoll;
    private static long linkedDeadline;
    private static float linkedReattachAt = -10f;

    internal static bool LinkedBoardActive => linkedBoard != null;
    private static float retryBoardUntil, nextBoardRetry;
    private static Guid retryMatch;
    private static int retrySeat;

    // An idle native picker or a read-only collection is as safe as the Hub for a
    // challenge. Never navigate away from a deck edit, reward, pending transition or match.
    internal static bool LinkedMenuIdle()
    {
        if (match != null || LocalLadder.Profile == null || !SceneMgr.IsInitialized()) return false;
        var scene = SceneMgr.Get();
        if (scene.GetMode() == SceneMgr.Mode.HUB) return HomeIdle();
        var input = UniversalInputManager.Get();
        bool editing = scene.GetMode() == SceneMgr.Mode.COLLECTIONMANAGER &&
            (CollectionManager.Get() == null || CollectionManager.Get().GetEditedDeck() != null);
        return NativeLinkedRejoin.SafeMenu(scene.GetMode().ToString(), editing,
            input == null || input.IsDialogActive() || scene.IsTransitionNowOrPending() ||
            NativeRewardUI.BlocksHome || NativeAchievements.Active || NativeProfileSelector.BlocksHome ||
            LocalLadder.Profile.PendingRewardPresentation != null || LocalLadder.Profile.PackRevealPending);
    }

    private static void AwaitMatchingOpening(Guid id, int seat)
    {
        retryMatch = id;
        retrySeat = seat;
        nextBoardRetry = Time.realtimeSinceStartup + .25f;
        retryBoardUntil = nextBoardRetry + 30f;
    }

    private static void LinkedNotice(string text)
    {
        linkedNote = text;
        linkedNoteUntil = Time.realtimeSinceStartup + 6f;
    }
    internal static void LinkedLobbyNotice(bool ready) =>
        LinkedNotice(ready ? "双方已就绪    ·    按 F10 进入棋盘" : "收到好友约战或匹配确认    ·    按 F6 查看");

    internal static void DrawLinkedNotice()
    {
        if (linkedResult != null && linkedResult.Show(Time.realtimeSinceStartup))
        {
            DrawLinkedResult();
            return;
        }
        if (linkedDeadline>0 && linkedResult?.Terminal!=true)
        {
            long remaining=(linkedDeadline-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000;
            if (remaining>=0 && remaining<=3600)
                GUI.Box(new Rect(Screen.width-196,60,178,36),"本阶段剩余  "+remaining+" 秒");
        }
        if (string.IsNullOrEmpty(linkedNote) || Time.realtimeSinceStartup > linkedNoteUntil) return;
        float width = Math.Min(640, Screen.width - 20);
        GUI.Box(new Rect((Screen.width - width) / 2, 8, width, 36), linkedNote);
    }

    // Ask the companion to re-publish the current match from its opening on a fresh signed stream.
    // Used when F10 could not enter, after leaving the board, or when F11 resumes the previous match.
    internal static void RequestBoardReattach(string directory)
    {
        if (string.IsNullOrEmpty(directory)) return;
        float now = Time.realtimeSinceStartup;
        if (!NativeLinkedRejoin.ShouldRequestReattach(now, linkedReattachAt)) return;
        linkedReattachAt = now;
        try
        {
            SeatChannel.RequestBoardReattach(directory, Guid.NewGuid());
            log?.LogInfo("LINK_BOARD reattach-request");
        }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
        { log?.LogWarning("LINK_BOARD reattach-request failed: " + e.GetType().Name); }
    }

    private static BoardDisplay ReadFreshOpening(string directory)
    {
        var first = SeatChannel.ReadBoard(directory);
        bool history = false, choices = false;
        foreach (var packet in first.Packets)
        {
            if (packet.Kind == 19) history = true;
            else if (packet.Kind == 17) choices = true;
        }
        if (!NativeLinkedRejoin.AcceptableOpening(first.Stamp.Sequence, first.Finished, first.Stamp.Version, history, choices))
            throw new InvalidDataException("invalid_opening");
        // A mid-match rebuild replays the opening history into the first frame; it is never empty.
        if (first.Stamp.Version > 0 && first.Packets.Length == 0) throw new InvalidDataException("empty_resume");
        return first;
    }

    // Called only by NativeLinkedSeat after checking for the opted-in Mods installation.
    // F10 enters or leaves the board. F11 resumes/re-syncs the previous match: it enters directly
    // when a fresh stream is already waiting, otherwise it asks the companion to re-publish it.
    internal static bool PollLinkedBoard(string directory, bool rejoinKey = false)
    {
        if (!Application.isFocused) return LinkedBoardActive;
        bool enterFromLobby = NativeChallengeLobby.TakeEnterBoard();
        bool request = enterFromLobby || rejoinKey || Input.GetKeyDown(KeyCode.F10);
        float now = Time.realtimeSinceStartup;
        bool retry = !request && !LinkedBoardActive && retryBoardUntil > 0 && now < retryBoardUntil;
        if (retry && Input.GetKeyDown(KeyCode.Escape)) { retryBoardUntil = 0; return false; }
        if (retry && (now < nextBoardRetry || !LinkedMenuIdle())) return false;
        if (!request && !retry) return LinkedBoardActive;
        if (retry) nextBoardRetry = now + .5f;
        else retryBoardUntil = 0;
        if (LinkedBoardActive)
        {
            if (enterFromLobby) return true;
            // At a terminal result both keys continue (the overlay's current behaviour).
            if (linkedResult?.Terminal == true) { ContinueLinkedResult(); return true; }
            if (rejoinKey)
            {
                RequestBoardReattach(directory);
                LinkedNotice("正在重新同步当前对局，就绪后自动回到棋盘。");
                return true;
            }
            LeaveLinkedBoard("已退出棋盘显示。对局仍在进行，按 F10 可重新进入。");
            return true;
        }
        if (!LinkedMenuIdle())
        {
            LinkedNotice("请先完成编辑、弹窗或当前对局，再按 F11 继续。");
            return LinkedBoardActive;
        }
        if (retry && !File.Exists(Path.Combine(directory, SeatChannel.BoardFile))) return false;
        try
        {
            var first = ReadFreshOpening(directory);
            if (retry && retryMatch != Guid.Empty && (first.Stamp.Match != retryMatch || first.Stamp.Seat != retrySeat))
            {
                retryBoardUntil = 0;
                LinkedNotice("原对局已变更，请重新确认后进入。");
                return false;
            }
            EnsureCanStart();
            retryBoardUntil = 0;
            linkedDirectory = directory;
            linkedBoard = first;
            linkedResult = new BoardResultFlow();
            linkedRouteOwned = false;
            CheckLinkedSeat();
            matchId = first.Stamp.Match.ToString("N");
            match = new NativeMatch(Send) { MatchId = matchId, IsWild = first.Format == 1 };
            ArmStagedMatch();
            StartMatch = () => DeliverLinkedBoard(first);
            Option = (id, index, target, sub, pos) => SubmitLinked("option", id, index, target, sub, pos, null);
            Choices = (id, picks) => SubmitLinked("choice", id, 0, 0, -1, 0, picks);
            Concede = () => SubmitLinked("concede", 0, 0, 0, -1, 0, null);
            QueueStagedMatch(false);
            log?.LogInfo("LINK_BOARD enter version=" + first.Stamp.Version + " packets=" + first.Packets.Length);
            LinkedNotice(first.Stamp.Version == 0
                ? "好友对战 · F8 牌序 · 对局中请勿重复按 F10"
                : "已恢复进行中的对局 · F8 牌序 · F11 重新同步 · 请勿重复按 F10");
        }
        catch (Exception error)
        {
            log?.LogWarning("Platform board not opened: " + error.GetType().Name);
            if (LinkedBoardActive && match != null) ReleaseMatch(match);
            ClearLinkedBoard();
            // A board that is expected (the companion already verified an opening, or we are
            // resuming with F11) is re-served from the opening on a fresh signed stream instead of
            // consuming the only entry; a missing/stale file is never mistaken for "no match".
            // The request is harmless when no match exists: the companion ignores it.
            if (NativeChallengeLobby.MatchFinished(directory))
            {
                retryBoardUntil = 0;
                LinkedNotice("上一局已结算。按 F6 查看结果，按 R 返回约战。");
            }
            else if (rejoinKey || NativeChallengeLobby.BoardExpected(directory))
            {
                if (!retry)
                {
                    AwaitMatchingOpening(Guid.Empty, 0);
                    RequestBoardReattach(directory);
                    LinkedNotice("正在同步当前对局，就绪后自动进入。按 Esc 取消。");
                }
            }
            else LinkedNotice("还不能进入棋盘。请在游戏主页按 F6 查看本局状态。");
        }
        return true;
    }

    private static void CheckLinkedSeat()
    {
        var file = Path.Combine(linkedDirectory, SeatChannel.Display);
        if (!File.Exists(file) || Math.Abs((DateTime.UtcNow - File.GetLastWriteTimeUtc(file)).TotalSeconds) > 10)
            throw new InvalidDataException("seat_offline");
        var seat = SeatChannel.ReadView(linkedDirectory);
        if (seat.Seat != linkedBoard.Stamp.Seat || seat.Match != linkedBoard.Stamp.Match)
            throw new InvalidDataException("wrong_seat");
        try
        {
            linkedDeadline=File.Exists(Path.Combine(linkedDirectory,SeatChannel.ClockFile))
                ? SeatChannel.ReadClock(linkedDirectory,linkedBoard.Stamp) : 0;
        }
        catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
        { linkedDeadline=0; }
        if (seat.Proof.Revision == linkedProof) return;
        NativeDeckProof.Show(seat.Proof, seat.Seat == 1 ? "Platform A" : "Platform B");
        linkedProof = seat.Proof.Revision;
    }

    private static void UpdateLinkedStage(bool gameplay, bool left)
    {
        float now = Time.realtimeSinceStartup;
        if (linkedResult == null) linkedResult = new BoardResultFlow();
        if (linkedBoard.Finished) linkedResult.Finish(now);
        if (!linkedResult.Confirmed && now >= linkedResultPoll)
        {
            linkedResultPoll = now + .15f;
            try
            {
                if (File.Exists(Path.Combine(linkedDirectory, SeatChannel.ResultFile)) &&
                    linkedResult.Accept(SeatChannel.ReadResult(linkedDirectory), linkedBoard.Stamp, now))
                    log?.LogInfo("LINK_RESULT confirmed");
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            { linkedResultPoll = now + .5f; }
        }
        if (linkedResult.Terminal)
        {
            // The native end screen is ours while a linked result is on it: keep its continue
            // hitbox/text disarmed so a click-through, double click or delayed release cannot run
            // the native GT_VS_AI continue (Solo Adventures/Practice) after this board is left.
            DisarmLinkedEndScreen();
            if (linkedResult.Show(now) && linkedResult.Result != null && now >= linkedResultPoll)
            {
                linkedResultPoll = now + .20f;
                try
                {
                    if (File.Exists(Path.Combine(linkedDirectory, SeatChannel.ContinueFile)) &&
                        SeatChannel.ReadContinue(linkedDirectory) == linkedResult.Result.Stamp) linkedContinuePressed = true;
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { }
            }
            if (linkedResult.Show(now) && (linkedContinuePressed || Application.isFocused &&
                (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.R))))
            { ContinueLinkedResult(); return; }
            // A final snapshot may precede the last presentation by one poll. Give the real
            // packets a chance to play. No additional linked actions or heartbeats are required.
            if (linkedBoard.Finished || left || linkedResult.Show(now) || gameplayDisconnected) return;
        }
        else if (left)
        {
            // The player escaped the native game scene while the match is still live: keep the
            // companion in the match and make the next F10 rebuild the board from its opening.
            log?.LogInfo("LINK_BOARD left");
            LeaveLinkedBoard("已离开棋盘。请按 F10 重新进入当前对局。");
            return;
        }
        if (gameplayDisconnected || !requested && Time.realtimeSinceStartup - stageTime > 90f)
        {
            LeaveLinkedBoard("棋盘已关闭。按 F10 可重新进入，或在玩家窗口继续。");
            return;
        }
        try
        {
            if (!linkedResult.Terminal && now >= linkedHealthCheck)
            {
                linkedHealthCheck = now + .5f;
                CheckLinkedSeat();
            }
            if (!requested || !gameplay || now < linkedPoll) return;
            linkedPoll = now + .06f;
            if (!File.Exists(Path.Combine(linkedDirectory, SeatChannel.BoardFile))) return;
            var next = SeatChannel.ReadBoard(linkedDirectory);
            var previous = linkedBoard.Stamp;
            if (next.Stamp == previous) return; // Awaiting the companion's receipt read.
            bool sameBinding = next.Stamp.Binding == previous.Binding, sameMatch = next.Stamp.Match == previous.Match,
                sameSeat = next.Stamp.Seat == previous.Seat, sameFormat = next.Format == linkedBoard.Format,
                samePoison = next.LastingPoison == linkedBoard.LastingPoison;
            if (NativeLinkedRejoin.StreamRestart(next.Stamp.Sequence, !sameBinding, sameMatch && sameSeat,
                next.Stamp.Version >= previous.Version && sameFormat && samePoison))
            {
                // The companion re-served this same match from its opening after a reconnect or an
                // explicit re-attach. Rebuild from that exact room after the native scene settles.
                log?.LogInfo("LINK_BOARD restart version=" + next.Stamp.Version);
                LeaveLinkedBoard("连接已恢复，正在重建棋盘。", requestReattach: false);
                AwaitMatchingOpening(previous.Match, previous.Seat);
                return;
            }
            if (!NativeLinkedRejoin.Continuity(sameBinding, sameMatch, sameSeat, previous.Sequence, next.Stamp.Sequence,
                    next.Stamp.Version >= previous.Version && sameFormat && samePoison))
                throw new InvalidDataException("board_gap");
            DeliverLinkedBoard(next);
        }
        catch (Exception error)
        {
            log?.LogWarning("Platform board stopped: " + error.GetType().Name);
            if (linkedResult?.Terminal == true) return;
            LeaveLinkedBoard("棋盘传输已中断，正在重新同步… 请稍候按 F10 重新进入。");
        }
    }

    private static void DeliverLinkedBoard(BoardDisplay next)
    {
        var decoded = BoardPacketReader.Decode(next);
        linkedBoard = next;
        foreach (var row in decoded) Send(row.Id, row.Packet);
        SeatChannel.Acknowledge(linkedDirectory, next.Stamp);
        if (next.Finished)
        {
            linkedResult?.Finish(Time.realtimeSinceStartup);
            log?.LogInfo("LINK_RESULT final-frame");
        }
    }

    private static void SubmitLinked(string kind, int id, int index, int target, int sub, int pos, List<int> picks)
    {
        if (linkedBoard == null || linkedBoard.Finished || linkedResult?.Terminal == true || linkedSent == linkedBoard.Stamp.Sequence) return;
        try
        {
            var input = new BoardGesture(linkedBoard.Stamp, kind, id, index, target, sub, pos,
                picks?.ToArray() ?? Array.Empty<int>());
            SeatChannel.SubmitBoard(linkedDirectory, input);
            linkedSent = linkedBoard.Stamp.Sequence;
        }
        catch (Exception error)
        {
            log?.LogWarning("Platform input stopped: " + error.GetType().Name);
            LinkedNotice("棋盘操作未送达。按 F11 重新同步后按 F10 进入，或在玩家窗口继续。");
        }
    }

    private static void LeaveLinkedBoard(string notice, bool requestReattach = true)
    {
        if (!LinkedBoardActive) return;
        var directory = linkedDirectory;
        // A live (non-terminal) board that leaves display keeps its companion seat and asks for a
        // fresh signed stream so F10 can rebuild it from the opening. A terminal result does not:
        // the companion ends the match and returns to the lobby.
        bool live = linkedResult?.Terminal != true;
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        ReleaseMatch(match);
        LinkedNotice(notice);
        try
        {
            // Return to the HUB from wherever the board left us. A linked match must never be
            // stranded in the finished GAMEPLAY scene or in the native practice/adventure route.
            if (scene != null && scene.GetMode() != SceneMgr.Mode.HUB && !scene.IsTransitionNowOrPending())
                NativeUIProbe.Navigate(SceneMgr.Mode.HUB);
        }
        catch (Exception error) { log?.LogWarning("Platform exit: " + error.GetType().Name); }
        if (live && requestReattach) RequestBoardReattach(directory);
    }

    private static void ClearLinkedBoard()
    {
        if (linkedBoard != null) NativeDeckProof.Clear();
        linkedBoard = null;
        linkedResult = null;
        linkedDeadline = 0;
        linkedResultPoll = 0;
        linkedContinuePressed = false;
        linkedDirectory = null;
        linkedSent = 0;
        linkedProof = -1;
        linkedPoll = linkedHealthCheck = 0;
        linkedEndScreen = null;
        linkedEndDisarmAt = 0;
    }
}
#endif
