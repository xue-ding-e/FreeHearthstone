#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

// Runtime-only game UI. ButtonListMenu owns the popup layer, the frame, the
// heading and the button sounds. An in-match panel must never claim the
// client's modal lock, even during a scene change or when the player presses Esc.
internal sealed class NativePlayerPanel : ButtonListMenu
{
    internal enum Position { Menu, Side, Lobby }
    private readonly List<UIBButton> buttons = new List<UIBButton>();
    private readonly List<(GameObject Row, bool Text)> slices = new List<(GameObject, bool)>();
    private readonly Dictionary<string, Action> actions = new Dictionary<string, Action>(StringComparer.Ordinal);
    private Position placement;
    private Action cancel;
    private bool live, modal;
    private float width;
    private int lastWidth, lastHeight;
    private string queued;
    private NativeEventGallery gallery;

    internal void Preview(SoloStone.MatchLink.LobbyPicture picture)
    {
        if (picture==null || buttons.Count==0) return;
        gallery ??= new NativeEventGallery();
        gallery.Bind(buttons[buttons.Count-1],picture);
    }

    protected override void Awake()
    {
        m_showAnimation = false;
        base.Awake();
        gameObject.SetActive(false);
    }
    protected override List<UIBButton> GetButtons() => buttons;
    protected override void OnBlockerRelease(UIEvent _)
    {
        if (live && queued == null) queued = "back";
    }

    internal static NativePlayerPanel Build(string title, Position position, Action back, Action<NativePlayerPanel> populate)
    {
        var root = new GameObject("FreeHearthstonePanel-" + position);
        try
        {
            var instance = root.AddComponent<NativePlayerPanel>();
            instance.placement = position;
            instance.cancel = back;
            instance.width = position == Position.Side ? 1.15f : 1.65f;
            var header = AccessTools.Field(typeof(ButtonListMenuDef), "m_headerText").GetValue(instance.m_menu) as Component;
            ProfileFormKit.SetText(header, Safe(title));
            populate(instance);
            instance.Show(position != Position.Side);
            return instance;
        }
        catch
        {
            var panel = root.GetComponent<NativePlayerPanel>();
            if (panel != null) panel.Hide();
            UnityEngine.Object.Destroy(root);
            throw;
        }
    }

    internal static string Safe(string value) => (value ?? "").Replace('<', '＜').Replace('>', '＞')
        .Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');

    internal void ActionRow(string key, string label, Action onClick, bool enabled = true)
    {
        string copy = Safe(label);
        var button = CreateMenuButton("FreeHearthstone." + key, "GLOBAL_BUTTON_OK",
            _ => { if (live && queued == null && enabled) queued = key; });
        NativeButtonKit.FitOrThrow(button, copy, width, copy);
        button.SetEnabled(enabled);
        if (!enabled) NativeButtonTint.Apply(button, NativeButtonTint.Tint.Grey);
        else actions.Add(key, onClick);
        buttons.Add(button);
        slices.Add((button.gameObject, false));
    }

    internal void Caption(string text, bool accent = false) => LiveCaption(text,accent);
    internal Component LiveCaption(string text, bool accent = false)
    {
        var template = ProfileFormKit.Label(m_menu.m_templateButton);
        if (template == null) throw new InvalidOperationException("Missing panel font");
        var wrapper = new GameObject("FreeHearthstone.Caption");
        wrapper.transform.SetParent(m_menu.m_buttonContainer.transform, false);
        wrapper.layer = m_menu.gameObject.layer;
        var obj = UnityEngine.Object.Instantiate(template.gameObject, wrapper.transform, true);
        obj.SetActive(true);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localScale *= placement == Position.Side ? 1.08f : 1f;
        ProfileFormKit.SetLayer(obj, wrapper.layer);
        var label = obj.GetComponent(ProfileFormKit.TextType);
        ProfileFormKit.ScaleRect(label, "Width", width * (placement == Position.Side ? .99f : 1.13f));
        ProfileFormKit.ScaleRect(label, "Height", .38f);
        ProfileFormKit.SetColor(label, accent ? new Color(1f,.81f,.34f) : new Color(1f,.96f,.84f));
        ProfileFormKit.SetText(label, Safe(text));
        slices.Add((wrapper, true));
        return label;
    }

    public override void Show(bool playSound = true)
    {
        if (live) return;
        live = true;
        if (placement == Position.Menu)
        {
            int before = DeckExperience.GameDialogCount;
            try { base.Show(playSound); modal = true; }
            catch { modal = DeckExperience.GameDialogCount > before; throw; }
        }
        else
        {
            // A lobby overlay has its own click shield. A side panel is
            // nonmodal and only its actual buttons should receive clicks.
            gameObject.SetActive(true);
            m_blocker.gameObject.SetActive(placement == Position.Lobby);
            LayoutMenu();
        }
    }

    protected override void LayoutMenu()
    {
        var container = m_menu.m_buttonContainer;
        container.ClearSlices();
        foreach (var part in slices)
        {
            part.Row.SetActive(true);
            container.AddSlice(part.Row, Vector3.zero, Vector3.zero, false, true, false, part.Text);
        }
        container.UpdateSlices();
        LayoutMenuBackground();
        var camera = NativeUiTree.PhoneOrLayerCameraOf(m_menu.gameObject);
        if (camera == null || buttons.Count == 0) throw new InvalidOperationException("No native menu anchors");
        ProfileFormKit.CoverContent(m_menu, camera, slices.Select(row => row.Row), buttons[0]);
        PositionPanel();
    }

    private void PositionPanel()
    {
        var camera = NativeUiTree.PhoneOrLayerCameraOf(m_menu.gameObject);
        if (camera == null || buttons.Count == 0) throw new InvalidOperationException("No native menu camera");
        var pass = NativeUiTree.PhoneRenderPassOf(m_menu.gameObject);
        var bounds = DeckLayout.ScreenRect(m_menu.gameObject, camera, pass);
        float unit = DeckLayout.ScreenRect(buttons[0].gameObject, camera, pass).height;
        if (unit <= 0 || bounds.width <= 0 || bounds.height <= 0) throw new InvalidOperationException("Native menu size unavailable");
        var fit = ProfileMenuGeometry.Place(Screen.width, Screen.height, unit, bounds.width, bounds.height);
        bool side = placement == Position.Side;
        float scale = side ? Mathf.Min(Screen.width * .215f / bounds.width,
            Mathf.Min(Screen.height * .37f / bounds.height, Screen.height * .047f / unit)) : fit.Scale;
        m_menu.transform.localScale *= scale;
        bounds = DeckLayout.ScreenRect(m_menu.gameObject, camera, pass);
        var target = side
            ? new Vector2(Screen.width * .012f + bounds.width / 2, Screen.height * .977f - bounds.height / 2)
            : new Vector2(fit.CenterX, fit.CenterY);
        NativeUiTree.MoveOnScreen(m_menu.transform, camera, pass, bounds.center, target);
        lastWidth = Screen.width;
        lastHeight = Screen.height;
    }

    // One release, one transition, dispatched on Update outside the native
    // button's own listener traversal. A rebuilt menu discards stale releases.
    internal bool Tick()
    {
        if (!live) return false;
        if (lastWidth != Screen.width || lastHeight != Screen.height) PositionPanel();
        gallery?.Tick(m_menu.gameObject,transform);
        var key = queued;
        queued = null;
        if (key == null) return false;
        if (key == "back") cancel?.Invoke();
        else if (actions.TryGetValue(key, out var act)) act();
        return true;
    }

    internal static void Dispose(ref NativePlayerPanel instance)
    {
        var current = instance;
        instance = null;
        if (current == null) return;
        try { current.Hide(); }
        finally { UnityEngine.Object.Destroy(current.gameObject); }
    }

    public override void Hide()
    {
        live = false;
        gallery?.Dispose();
        gallery=null;
        if (modal) { modal = false; base.Hide(); }
        else gameObject.SetActive(false);
    }
    protected override void OnDestroy()
    {
        try { if (live) Hide(); }
        finally { base.OnDestroy(); }
    }
#if ISOLATED_VALIDATION
    internal IEnumerable<string> EnabledKeys => actions.Keys;
    internal bool Request(string key)
    {
        if (queued != null || !live || !actions.ContainsKey(key)) return false;
        var button = buttons.FirstOrDefault(b => b.gameObject.name == "FreeHearthstone." + key);
        if (button == null || !button.gameObject.activeInHierarchy || !button.IsEnabled(UIEventType.RELEASE)) return false;
        button.TriggerOver(); button.TriggerPress(); button.TriggerTap();
        button.TriggerRelease(); button.TriggerReleaseAll(true); button.TriggerOut();
        return queued == key;
    }
#endif
}
#endif
