using System.Windows.Forms;
using static SoloStone.Server.Protocol.ProtocolMessageTypes;

namespace SoloStone.MatchLab;

internal enum SeatShortcut
{
    None, Back, Forward, Refresh, Help, Search, ToggleProofs, Dismiss,
    Tab1, Tab2, Tab3, Tab4, Tab5
}

// The assistant is a long-lived native window; make its navigation match ordinary desktop
// conventions: Backspace / Alt+Left / mouse side Back, Alt+Right / mouse Forward, F5 refresh,
// F1 help, Ctrl+F search and Ctrl+1..5 tabs. F8 stays the existing proof inspector toggle.
internal sealed partial class SeatForm
{
    internal static SeatShortcut ShortcutFor(Keys keyData, bool editingText)
    {
        Keys code = keyData & Keys.KeyCode;
        bool ctrl = (keyData & Keys.Control) != 0, alt = (keyData & Keys.Alt) != 0, shift = (keyData & Keys.Shift) != 0;
        if (ctrl && !alt && !shift)
        {
            if (code == Keys.F) return SeatShortcut.Search;
            if (code == Keys.R) return SeatShortcut.Refresh;
            return code switch
            {
                Keys.D1 => SeatShortcut.Tab1,
                Keys.D2 => SeatShortcut.Tab2,
                Keys.D3 => SeatShortcut.Tab3,
                Keys.D4 => SeatShortcut.Tab4,
                Keys.D5 => SeatShortcut.Tab5,
                _ => SeatShortcut.None
            };
        }
        if (alt && !ctrl && !shift)
        {
            if (code == Keys.Left) return SeatShortcut.Back;
            if (code == Keys.Right) return SeatShortcut.Forward;
            return SeatShortcut.None;
        }
        if (ctrl || alt || shift) return SeatShortcut.None;
        return code switch
        {
            Keys.F1 => SeatShortcut.Help,
            Keys.F5 => SeatShortcut.Refresh,
            Keys.F8 => SeatShortcut.ToggleProofs,
            Keys.Escape => SeatShortcut.Dismiss,
            Keys.Back when !editingText => SeatShortcut.Back,
            _ => SeatShortcut.None
        };
    }

    internal static SeatShortcut ShortcutForXButton(int button) => button switch
    {
        1 => SeatShortcut.Back,     // XBUTTON1, the conventional "Back" side button
        2 => SeatShortcut.Forward,  // XBUTTON2, the conventional "Forward" side button
        _ => SeatShortcut.None
    };

    private bool EditingText()
    {
        Control? active = ActiveControl;
        return active is TextBoxBase or NumericUpDown or ComboBox { DropDownStyle: not ComboBoxStyle.DropDownList };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        SeatShortcut shortcut = ShortcutFor(keyData, EditingText());
        if (ExecuteShortcut(shortcut)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_XBUTTONUP = 0x020C;
        if (m.Msg == WM_XBUTTONUP)
        {
            int button = (int)((long)m.WParam >> 16) & 0xFFFF;
            if (ExecuteShortcut(ShortcutForXButton(button)))
            {
                m.Result = (IntPtr)1;
                return;
            }
        }
        base.WndProc(ref m);
    }

    private bool ExecuteShortcut(SeatShortcut shortcut)
    {
        if (shortcut == SeatShortcut.None || IsDisposed) return false;
        switch (shortcut)
        {
            case SeatShortcut.Back:
                NavigateBack();
                return true;
            case SeatShortcut.Forward:
                NavigateForward();
                return true;
            case SeatShortcut.Refresh:
                _ = RefreshFromShortcut();
                return true;
            case SeatShortcut.Help:
                ShowShortcutHelp();
                return true;
            case SeatShortcut.Search:
                FocusPlayerSearch();
                return true;
            case SeatShortcut.ToggleProofs:
                proofs.Toggle(this);
                return true;
            case SeatShortcut.Dismiss:
                if (proofs.Visible) proofs.Toggle(this);
                else if (!string.IsNullOrEmpty(notice.Text)) notice.Text = "";
                else return false;
                return true;
            case SeatShortcut.Tab1:
            case SeatShortcut.Tab2:
            case SeatShortcut.Tab3:
            case SeatShortcut.Tab4:
            case SeatShortcut.Tab5:
                int index = shortcut - SeatShortcut.Tab1;
                if (index >= tabs.TabPages.Count) return false;
                tabs.SelectedTab = tabs.TabPages[index];
                return true;
            default:
                return false;
        }
    }

    private void NavigateBack()
    {
        if (proofs.Visible) { proofs.Toggle(this); return; }
        if (tabs.SelectedTab != lobby)
        {
            tabs.SelectedTab = lobby;
            return;
        }
        if (saved != null)
        {
            // An active game keeps its existing confirmation; a finished game returns immediately.
            ReturnToLobby();
            return;
        }
        if (tabs.TabPages.Contains(friends) && tabs.SelectedTab == friends) tabs.SelectedTab = lobby;
    }

    private void NavigateForward()
    {
        if (saved != null && tabs.TabPages.Contains(play))
        {
            tabs.SelectedTab = play;
            return;
        }
        if (tabs.SelectedTab == lobby && tabs.TabPages.Contains(friends) && self != null)
        {
            tabs.SelectedTab = friends;
        }
    }

    private async Task RefreshFromShortcut()
    {
        if (!connected)
        {
            Start();
            return;
        }
        try
        {
            if (tabs.SelectedTab == friends)
            {
                await RequestPeople();
                Note("已刷新好友列表。");
            }
            else if (joining && tabs.SelectedTab == lobby)
            {
                await Send(Lobby, new { });
                Note("已刷新公开大厅。");
            }
            else if (tabs.SelectedTab == lobby)
            {
                await FetchDecks();
                Note("已刷新套牌与房间。");
            }
            else
            {
                await Send(Ping, new { });
                Note("已与对战服务同步。");
            }
        }
        catch (Exception e) when (NetworkFailure(e))
        {
            ShowProblem();
        }
    }

    private void FocusPlayerSearch()
    {
        if (!tabs.TabPages.Contains(friends))
        {
            Note("离线练习没有好友搜索。");
            return;
        }
        tabs.SelectedTab = friends;
        findPlayer.Focus();
        findPlayer.SelectAll();
    }

    private void ShowShortcutHelp()
    {
        const string text =
            "F1  显示本帮助\n" +
            "F5 / Ctrl+R  刷新当前页面\n" +
            "F8  牌序校验浮窗\n" +
            "Alt+← / 鼠标侧键“后退” / Backspace  返回选牌页或大厅\n" +
            "Alt+→ / 鼠标侧键“前进”  回到对局页或好友页\n" +
            "Ctrl+F  在好友页搜索玩家\n" +
            "Ctrl+1…5  切换页签\n" +
            "Esc  收起牌序浮窗或当前提示";
        Note("快捷键：F1 帮助 · F5 刷新 · Alt+←/→ 或鼠标侧键前进后退 · F8 牌序 · Ctrl+F 搜索");
        MessageBox.Show(this, text, "对战助手快捷键", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
