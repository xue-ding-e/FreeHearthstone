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

    internal static bool LinkedBoardActive => linkedBoard != null;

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

    // Called only by NativeLinkedSeat after checking for the opted-in Mods installation.
    internal static bool PollLinkedBoard(string directory)
    {
        if (!Application.isFocused) return LinkedBoardActive;
        bool enterFromLobby = NativeChallengeLobby.TakeEnterBoard();
        if (!enterFromLobby && !Input.GetKeyDown(KeyCode.F10)) return LinkedBoardActive;
        if (LinkedBoardActive)
        {
            if (enterFromLobby) return true;
            if (linkedResult?.Terminal == true) { ContinueLinkedResult(); return true; }
            LeaveLinkedBoard("已退出棋盘显示。对局仍由玩家窗口管理。");
            return true;
        }
        if (!HomeIdle() || match != null) return false;
        try
        {
            var first = SeatChannel.ReadBoard(directory);
            if (first.Stamp.Sequence != 1 || first.Stamp.Version != 0 || first.Finished ||
                !first.Packets.Any(p => p.Kind == 19) || !first.Packets.Any(p => p.Kind == 17))
                throw new InvalidDataException("invalid_opening");
            EnsureCanStart();
            linkedDirectory = directory;
            linkedBoard = first;
            linkedResult = new BoardResultFlow();
            CheckLinkedSeat();
            matchId = first.Stamp.Match.ToString("N");
            match = new NativeMatch(Send) { MatchId = matchId, IsWild = first.Format == 1 };
            ArmStagedMatch();
            StartMatch = () => DeliverLinkedBoard(first);
            Option = (id, index, target, sub, pos) => SubmitLinked("option", id, index, target, sub, pos, null);
            Choices = (id, picks) => SubmitLinked("choice", id, 0, 0, -1, 0, picks);
            Concede = () => SubmitLinked("concede", 0, 0, 0, -1, 0, null);
            QueueStagedMatch(false);
            LinkedNotice("好友对战 · F8 牌序 · 对局中请勿重复按 F10");
        }
        catch (Exception error)
        {
            log?.LogWarning("Platform board not opened: " + error.GetType().Name);
            if (LinkedBoardActive && match != null) ReleaseMatch(match);
            ClearLinkedBoard();
            LinkedNotice("还不能进入棋盘。请在游戏主页按 F6 查看本局状态。");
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
        else if (left) { ReleaseMatch(match); return; }
        if (gameplayDisconnected || !requested && Time.realtimeSinceStartup - stageTime > 90f)
        {
            LeaveLinkedBoard("棋盘已关闭，请在玩家窗口继续。");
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
            if (next.Stamp.Binding != previous.Binding || next.Stamp.Match != previous.Match ||
                next.Stamp.Seat != previous.Seat || next.Stamp.Sequence != previous.Sequence + 1 ||
                next.Stamp.Version < previous.Version || next.Format != linkedBoard.Format ||
                next.LastingPoison != linkedBoard.LastingPoison)
                throw new InvalidDataException("board_gap");
            DeliverLinkedBoard(next);
        }
        catch (Exception error)
        {
            log?.LogWarning("Platform board stopped: " + error.GetType().Name);
            if (linkedResult?.Terminal == true) return;
            LeaveLinkedBoard("棋盘传输已中断，请回到玩家窗口继续。");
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
            LinkedNotice("棋盘操作未送达。请按 F10 退出并在玩家窗口继续。");
        }
    }

    private static void LeaveLinkedBoard(string notice)
    {
        if (!LinkedBoardActive) return;
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        ReleaseMatch(match);
        LinkedNotice(notice);
        try
        {
            if (scene?.GetMode() == SceneMgr.Mode.GAMEPLAY && !scene.IsTransitionNowOrPending())
                NativeUIProbe.Navigate(SceneMgr.Mode.HUB);
        }
        catch (Exception error) { log?.LogWarning("Platform exit: " + error.GetType().Name); }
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
    }
}
#endif
