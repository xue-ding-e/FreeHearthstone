using SoloStone.MatchLink;
using SoloStone.Server.Protocol;
using static SoloStone.MatchLab.LabStyle;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm
{
    private readonly Button linkBoard = Button("原生棋盘 F10");
    private bool boardRequested;
    private MatchClient? attachedPeer;
    private bool InvitedBoard => gateway?.BoardPin != null;
    private bool openingPublished;
    private string boardProblem = "";

    // This branch is only entered by a --linked build with a site-specific, pre-provisioned
    // verifier. The normal player still requires explicit key confirmation. Never trust a key
    // from the server. MatchClient verifies the seat and signature before DeliverBoard runs.
    private async Task AttachInvitedBoard(MatchClient peer, CancellationToken token)
    {
        if (gateway?.BoardPin is not { } pin || client != peer || link == null || saved == null ||
            !connected || ended || peer.BoardAttached) return;
        if (peer.State is not { } state || state.Phase is "waiting_for_players" or "finished") return;
        if (peer.Room?.BoardAvailable != true)
        {
            BoardLog.Current?.Record(BoardEvent.BoardMissing);
            boardProblem = "当前区没开棋盘，请停止测试";
            return;
        }
        boardRequested = true;
        attachedPeer = peer;
        openingPublished = false;
        boardProblem = "";
        RefreshButtons();
        BoardLog.Current?.Record(BoardEvent.AttachRequested);
        try
        {
            // A resumed seat gets its own signed stream from the opening of the same match, not
            // the pre-disconnect stream whose challenge and sequence the new connection never saw.
            link.Board.ResetStream();
            await peer.AttachBoardAsync(pin, token);
        }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException)
        {
            if (peer != client) return;
            BoardLog.Current?.Record(BoardEvent.AttachFailed, error: e);
            boardRequested = false;
            attachedPeer = null;
            boardProblem = "棋盘暂未就绪，按 F11 重新同步";
            Note("棋盘暂未就绪。可按 F11 重新同步，就绪后自动尝试进入。");
        }
    }

    private async Task BeginBoard()
    {
        if (InvitedBoard || client == null || session == null || boardRequested || !linkBoard.Enabled) return;
        var peer = client;
        using var prompt = new Form
        {
            Text = "实验功能 · 核对平台公钥", StartPosition = FormStartPosition.CenterParent,
            Size = new Size(660, 260), MinimumSize = new Size(530, 260), Font = Font,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
        };
        var entry = new TextBox { Dock = DockStyle.Fill, MaxLength = 360, Multiline = true, WordWrap = true };
        var accept = Button("验证并关联", true);
        accept.DialogResult = DialogResult.OK;
        var cancel = Button("取消");
        cancel.DialogResult = DialogResult.Cancel;
        var content = Column(Label("向运营人员单独索取本次启动的棋盘公钥。请勿填写管理密钥。", true),
            Label("接入后可在游戏内按 F10。未能进入或掉线时按 F11 继续。"), entry, Row(accept, cancel));
        prompt.Controls.Add(content);
        prompt.AcceptButton = accept;
        prompt.CancelButton = cancel;
        if (prompt.ShowDialog(this) != DialogResult.OK || peer != client || session == null || !linkBoard.Enabled) return;
        try
        {
            byte[] key = Convert.FromBase64String(entry.Text.Trim());
            linkGame.Checked = true;
            if (link == null) return;
            boardRequested = true;
            RefreshButtons();
            await peer.AttachBoardAsync(key, session.Token);
            attachedPeer = peer;
        }
        catch (Exception e) when (NetworkFailure(e) || e is FormatException or InvalidOperationException)
        {
            EndBoard();
            Note("棋盘关联失败，请确认公钥和换牌阶段。可使用桌面窗口继续。");
            RefreshButtons();
        }
    }

    private void DeliverBoard(MatchClient peer, BoardFrameDto frame)
    {
        try
        {
            link!.Board.Enqueue(frame, peer.Room!);
            if (frame.Sequence == 1)
            {
                openingPublished = true;
                boardProblem = "";
                BoardLog.Current?.Record(BoardEvent.VerifiedOpening);
                Note(frame.Version == 0
                    ? "棋盘公钥已核对。游戏内按 F10 进入，F8 查看牌序。"
                    : "已恢复进行中的对局。游戏内按 F11 继续，F8 查看牌序。");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            BoardLog.Current?.Record(BoardEvent.BoardProblem, error: e);
            if (InvitedBoard && link != null)
            {
                // Keep the link alive for another signed stream; the old stream cannot continue.
                boardRequested = false;
                attachedPeer = null;
                openingPublished = false;
                boardProblem = "棋盘正在重新同步，请稍后按 F10";
                try { link.Board.ResetStream(); } catch (Exception reset) when (reset is IOException or UnauthorizedAccessException) { }
                try { SeatChannel.RequestBoardReattach(link.Location, Guid.NewGuid()); }
                catch (Exception reset) when (reset is IOException or UnauthorizedAccessException or InvalidDataException) { }
                Note("棋盘正在重新同步。请稍后按 F10 重新进入。");
            }
            else
            {
                EndBoard();
                Note("本机棋盘通道不可用。可在此窗口继续对战。");
            }
        }
    }

    private void EndBoard()
    {
        boardRequested = false;
        attachedPeer = null;
        openingPublished = false;
        if (InvitedBoard)
        {
            BoardLog.Current?.Record(BoardEvent.BoardStopped);
            try { link?.Board.DetachBoard(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { BoardLog.Current?.Record(BoardEvent.GameLinkFailed, error: e); }
            boardProblem = "棋盘连接已中断，正在重新连接；恢复后可按 F10 重新进入";
            return;
        }
        linkGame.Checked = false;
    }
}
