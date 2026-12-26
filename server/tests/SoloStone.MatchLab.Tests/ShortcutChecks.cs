using System.Windows.Forms;

namespace SoloStone.MatchLab;

// Pure checks for the assistant's keyboard and mouse-side-button map. The WinForms window uses the
// same mapping through ProcessCmdKey and WM_XBUTTONUP; no network or game client is needed here.
internal static class SeatShortcutChecks
{
    private static void Check(bool ok, string problem)
    {
        if (!ok) throw new InvalidOperationException("assistant shortcut: " + problem);
    }

    internal static void Run()
    {
        Check(SeatForm.ShortcutFor(Keys.F1, false) == SeatShortcut.Help, "F1 help");
        Check(SeatForm.ShortcutFor(Keys.F5, false) == SeatShortcut.Refresh &&
            SeatForm.ShortcutFor(Keys.R | Keys.Control, false) == SeatShortcut.Refresh, "refresh keys");
        Check(SeatForm.ShortcutFor(Keys.F8, false) == SeatShortcut.ToggleProofs, "F8 proof inspector");
        Check(SeatForm.ShortcutFor(Keys.Escape, false) == SeatShortcut.Dismiss, "Escape dismiss");
        Check(SeatForm.ShortcutFor(Keys.F | Keys.Control, false) == SeatShortcut.Search, "Ctrl+F search");
        Check(SeatForm.ShortcutFor(Keys.Left | Keys.Alt, false) == SeatShortcut.Back &&
            SeatForm.ShortcutFor(Keys.Right | Keys.Alt, false) == SeatShortcut.Forward, "Alt+Left/Right history");
        Check(SeatForm.ShortcutFor(Keys.Back, false) == SeatShortcut.Back &&
            SeatForm.ShortcutFor(Keys.Back, true) == SeatShortcut.None, "Backspace only outside text editing");
        for (int i = 0; i < 5; i++)
        {
            Keys key = (Keys)((int)Keys.D1 + i);
            SeatShortcut expected = (SeatShortcut)((int)SeatShortcut.Tab1 + i);
            Check(SeatForm.ShortcutFor(key | Keys.Control, false) == expected, "Ctrl+" + (i + 1) + " tab");
        }
        Check(SeatForm.ShortcutFor(Keys.D6 | Keys.Control, false) == SeatShortcut.None, "unmapped tab ignored");
        Check(SeatForm.ShortcutFor(Keys.F | Keys.Control | Keys.Shift, false) == SeatShortcut.None &&
            SeatForm.ShortcutFor(Keys.Left | Keys.Alt | Keys.Control, false) == SeatShortcut.None,
            "chords with extra modifiers are not hijacked");
        Check(SeatShortcutChecks_Mouse(1) == SeatShortcut.Back && SeatShortcutChecks_Mouse(2) == SeatShortcut.Forward &&
            SeatShortcutChecks_Mouse(0) == SeatShortcut.None && SeatShortcutChecks_Mouse(3) == SeatShortcut.None,
            "mouse XBUTTON1/XBUTTON2 map to back/forward");
        Console.WriteLine("PASS assistant shortcuts: F1/F5/F8/Esc, Alt+Left/Right, Backspace, Ctrl+F, Ctrl+1..5, mouse side Back/Forward");
    }

    private static SeatShortcut SeatShortcutChecks_Mouse(int button) => SeatForm.ShortcutForXButton(button);
}
