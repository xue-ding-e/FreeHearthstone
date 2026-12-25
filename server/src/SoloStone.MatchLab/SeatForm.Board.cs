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
        if (gateway?.BoardPin is not { } pin || client != peer || link == null || boardRequested ||
            attachedPeer == peer || saved == null || !connected || ended || pending != null ||
            peer.State is not { Phase: "mulligan" } state) return;
        if (peer.Room?.BoardAvailable != true)
        {
            BoardLog.Current?.Record(BoardEvent.BoardMissing);
            boardProblem = "当前区没开棋盘，请停止测试";
            return;
        }
        if (!state.LegalActions.Any(o => o.Kind == ClientActionKind.Mulligan)) return;
        boardRequested = true;
        attachedPeer = peer;
        openingPublished = false;
        boardProblem = "";
        RefreshButtons();
        BoardLog.Current?.Record(BoardEvent.AttachRequested);
        try { await peer.AttachBoardAsync(pin, token); }
        catch (Exception e) when (e is InvalidOperationException or InvalidDataException)
        {
            if (peer != client) return;
            BoardLog.Current?.Record(BoardEvent.AttachFailed, error: e);
            boardRequested = false;
            boardProblem = "棋盘未关联，请核对受邀版本";
            Note(boardProblem);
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
            Label("接入后请在增强副本主页按 F10。断线时可回到桌面窗口继续。"), entry, Row(accept, cancel));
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
            link!.Board.Enqueue(frame, peer.Room!.Mode);
            if (frame.Sequence == 1)
            {
                openingPublished = true;
                BoardLog.Current?.Record(BoardEvent.VerifiedOpening);
                Note("棋盘公钥已核对。请在增强副本主页按 F10 进入，F8 查看牌序。");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            BoardLog.Current?.Record(BoardEvent.BoardProblem, error: e);
            EndBoard();
            Note(InvitedBoard ? "本机棋盘通道不可用，请保留错误信息。" : "本机棋盘通道不可用。可在此窗口继续对战。");
        }
    }

    private void EndBoard()
    {
        boardRequested = false;
        openingPublished = false;
        if (InvitedBoard)
        {
            BoardLog.Current?.Record(BoardEvent.BoardStopped);
            try { link?.Board.DetachBoard(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { BoardLog.Current?.Record(BoardEvent.GameLinkFailed, error: e); }
            boardProblem = "棋盘连接已中断，请停止操作";
            return;
        }
        linkGame.Checked = false;
    }
}
