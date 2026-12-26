#if ENGINE_SOURCE
using System;
using System.Linq;
using SoloStone.MatchLink;
using UnityEngine;

// A player opens this picker explicitly. Even when the invitation expires
// while browsing, a press on "Use deck" must not start an offline match.
internal static partial class NativeChallengeLobby
{
    private static Guid pickingFor;
    private static string pickerDirectory;
    private static float pickerStarted;
    private static bool pickerEntered;
    private static bool invalidated;
    private static PlayButton pickerButton;
    private static DeckPickerTrayDisplay pickerTray;
    private static string previousHeader;
    private static readonly System.Reflection.FieldInfo ModeLabel =
        HarmonyLib.AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_modeName");
    private static string normalText;
    private static readonly System.Reflection.FieldInfo PlayLabel =
        HarmonyLib.AccessTools.Field(typeof(PlayButton), "m_newPlayButtonText");
    private static string ReadLabel(PlayButton button) => button == null ? null :
        ProfileFormKit.ReadText(PlayLabel?.GetValue(button) as Component);
    private const string PickLabel = "使用套牌";
    internal static bool Picking => pickingFor != Guid.Empty;
    internal static bool PickingWild => frame?.Mode == GameFormats.Name(2) || frame?.Mode == GameFormats.Name(3);

    private static void RestorePlayLabel()
    {
        if (pickerButton != null && ReadLabel(pickerButton) == PickLabel && normalText != null)
            pickerButton.SetText(normalText);
        pickerButton = null;
        normalText = null;
    }

    internal static void BindPickerLabel(DeckPickerTrayDisplay tray, PlayButton play)
    {
        if (!Picking) return;
        if (tray != null && frame != null)
        {
            if (tray != pickerTray) { pickerTray = tray; previousHeader = null; }
            string title = "约战  ·  " + frame.Mode;
            string shownMode = ProfileFormKit.ReadText(ModeLabel?.GetValue(tray) as Component);
            if (!string.IsNullOrEmpty(shownMode) && shownMode != title)
            {
                previousHeader = shownMode;
                tray.SetHeaderText(title);
            }
        }
        if (pickerButton != play) RestorePlayLabel();
        pickerButton = play;
        string current = ReadLabel(play);
        if (string.IsNullOrEmpty(current) || current == PickLabel) return;
        normalText = current;
        play.SetText(PickLabel);
    }

    private static void BeginPicker(string directory)
    {
        if (!ClientBridge.LinkedMenuIdle() || !NativeUIProbe.PickerCanStart || frame == null || !frame.Ready ||
            frame.Page != LobbyPage.Friends || !frame.CanUseDeck || frame.Nonce == sent || Fresh(directory)?.Nonce != frame.Nonce)
        { hint = "约战状态已改变，请重新选择。"; return; }
        if (local.Length == 0)
        { hint = "请先在收藏中保存符合当前模式的套牌。"; return; }
        pickingFor = frame.Nonce;
        NativeUIProjection.LinkedRanked = frame.Mode == GameFormats.Name(1) || frame.Mode == GameFormats.Name(2);
        pickerDirectory = directory;
        pickerStarted = Time.realtimeSinceStartup;
        confirm = Guid.Empty;
        hint = "";
        ResetMenu();
        NativeRematchUI.Cancel("choosing a linked deck");
        pickerEntered = SceneMgr.Get().GetMode() == SceneMgr.Mode.TOURNAMENT;
        if (!pickerEntered) NativeUIProbe.Navigate(SceneMgr.Mode.TOURNAMENT);
        else NativeFormatLock.RefreshLinkedTray(DeckPickerTrayDisplay.Get());
    }

    private static void CancelPicker()
    {
        if (!Picking) return;
        pickingFor = Guid.Empty;
        NativeUIProjection.LinkedRanked = null;
        pickerDirectory = null;
        pickerEntered = false;
        RestorePlayLabel();
        if (pickerTray != null && previousHeader != null) pickerTray.SetHeaderText(previousHeader);
        NativeFormatLock.RefreshLinkedTray(pickerTray);
        pickerTray = null;
        previousHeader = null;
        nextRead = 0;
    }

    private static bool UpdatePicker()
    {
        if (ClientBridge.CurrentMatch != null || !SceneMgr.IsInitialized() || LocalLadder.Profile == null)
        { Hide(); return false; }
        var scene = SceneMgr.Get();
        if (scene.IsTransitionNowOrPending()) return true;
        if (scene.GetMode() == SceneMgr.Mode.TOURNAMENT) pickerEntered = true;
        else if (pickerEntered || Time.realtimeSinceStartup - pickerStarted > 8f)
        {
            // The client's Back button actually left the picker, or navigation was declined.
            bool entered = pickerEntered;
            CancelPicker();
            if (!entered) hint = "选牌盘暂时不可用，可改用收藏列表。";
            return true;
        }
        if (Input.GetKeyDown(KeyCode.F6)) CancelPicker();
        return true;
    }

    internal static bool BlockLocalPlay(bool rematch)
    {
        if (!Picking) return open && frame?.Page != LobbyPage.Legacy;
        if (rematch || !NativeUIProbe.PickerCanStart || !ClientBridge.LinkedMenuIdle() || !Application.isFocused ||
            SceneMgr.Get().GetMode() != SceneMgr.Mode.TOURNAMENT) return true;
        var nonce = pickingFor;
        string directory = pickerDirectory;
        try
        {
            var tray = UnityEngine.Object.FindFirstObjectByType<DeckPickerTrayDisplay>();
            var native = tray?.GetSelectedCollectionDeck();
            var saved = native == null ? null : LocalLadder.Profile.GetDraft(native.ID);
            if (saved == null) { hint = "请在选牌盘选择自己的收藏套牌。"; return true; }
            NativeUIProbe.ValidateNative(native);
            UseDeck(directory, nonce, saved);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            NativeProfileSelector.Log("DIRECT_LOBBY selection refused " + ex.GetType().Name);
            hint = "无法使用这套牌，请检查收藏或刷新约战。";
        }
        finally { CancelPicker(); }
        return true;
    }

    private static bool SameDeck(LocalCustomDeck a, LocalCustomDeck b) =>
        a.Id == b.Id && a.Name == b.Name && a.Hero == b.Hero && a.Format == b.Format &&
        a.Cards.SequenceEqual(b.Cards) && NativeUIProbe.SideboardSignature(a.Sideboards) == NativeUIProbe.SideboardSignature(b.Sideboards);

    private static void UseDeck(string directory, Guid expected, LocalCustomDeck selected)
    {
        var current = Fresh(directory);
        if (!open || frame == null || frame.Nonce != expected || expected == sent ||
            !NativeLinkedRejoin.CurrentPrompt(expected, current?.Nonce ?? Guid.Empty,
                current?.Page == LobbyPage.Friends && current.Ready && current.CanUseDeck, Application.isFocused))
        { invalidated = true; hint = "约战已变化，未发送套牌。请重新选择。"; return; }
        int at = Array.FindIndex(local, candidate => candidate.Id == selected.Id);
        // Profile accessors return copies. Compare the deck shown, including its sideboards.
        var saved = LocalLadder.Profile.GetDraft(selected.Id);
        if (at < 0 || saved == null || !SameDeck(saved, local[at]) || !SameDeck(saved, selected))
        { hint = "所选套牌不适用于当前模式。"; return; }
        if (selected.IncompleteImport || !LocalLadder.Profile.IsDeckComplete(selected.Id))
        { hint = "套牌尚未补全，请先检查收藏。"; return; }
        string code = Share(selected);
        Send(directory, LobbyIntent.UseDeck, -1, code);
        deck = submittedDeck = at + 1;
        browsing = false;
        submittedBy = expected;
        confirm = Guid.Empty;
    }
}
#endif
