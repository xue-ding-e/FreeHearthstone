global using SoloStone.Diagnostics;
using static SoloStone.MatchLab.LabStyle;

namespace SoloStone.MatchLab;

internal sealed partial class SeatForm
{
    private void AddDiagnostics(FlowLayoutPanel header)
    {
        if (!InvitedBoard || BoardLog.Current is not { } report) return;
        var copy = Button("复制诊断");
        var folder = Button("日志目录");
        copy.Click += (_, _) =>
        {
            try { Clipboard.SetText(report.Summary()); Note("已复制助手诊断。完整启动与连接记录在 " + report.FileName); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Note("剪贴板不可用。请查看日志目录。"); }
        };
        folder.Click += (_, _) =>
        {
            if (report.Location is not string path) { Note("无法自动保存。请在关闭前复制诊断。"); return; }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetDirectoryName(path)!)
                    { UseShellExecute = true });
                Note("本次记录  " + report.FileName);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Note("无法打开日志目录，请点「复制诊断」。"); }
        };
        header.Controls.AddRange([copy, folder]);
    }

    private void ShowProblem()
    {
        if (ArenaActive)
        {
            ArenaWire.Send("problem", new { denied = gateway?.Rejected == true });
            return;
        }
        if (!InvitedBoard || IsDisposed || Disposing || !Visible) return;
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
    }

    // Only translate known server reasons to fixed event names. Do not log a server-supplied string.
    private static BoardEvent ErrorEvent(string code) => code switch
    {
        "identity_online" or "invalid_identity" or "identity_expired" or "identity_required" => BoardEvent.IdentityProblem,
        "board_out_of_sync" or "board_unavailable" or "board_requires_opening" or "illegal_board_input"
            or "board_not_attached" => BoardEvent.BoardRejected,
        "player_offline" or "challenge_self" or "challenge_cooldown" or "challenge_not_found"
            or "challenge_pending" or "challenge_not_recipient" or "player_busy" => BoardEvent.InvitationFailed,
        "banned_card" or "banned_hero" or "banned_deck" or "invalid_deck" => BoardEvent.DeckRejected,
        "stale_version" or "illegal_action" => BoardEvent.ActionProblem,
        _ => BoardEvent.ServerDenied
    };
}
