using SoloStone.Server.Protocol;
using static SoloStone.MatchLab.LabStyle;

namespace SoloStone.MatchLab;

internal sealed partial class RoomEditor : UserControl
{
    private readonly CheckedListBox heroes = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly CheckedListBox decks = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    private readonly TextBox cards = new() { Dock = DockStyle.Top, PlaceholderText = "例如 CORE_CS2_029, CORE_CS2_024" };
    private readonly CheckBox draft = new() { AutoSize = true, Text = "开局前轮流禁选套牌（A 禁、B 禁、B 选、A 选）" };
    private readonly CheckBox heroDraft = new() { AutoSize = true, Text = "轮流禁选职业，选定后各自组牌" };
    private readonly Label policy = Label("平台限制由主机配置，房主仅可追加限制。");
    private bool applying;
    private bool edited;
    private sealed record HeroItem(string Id) { public override string ToString() => Hero(Id) + "  " + Id; }

    public RoomEditor()
    {
        Dock = DockStyle.Fill;
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(Label("禁用职业", true), 0, 0);
        grid.Controls.Add(Label("禁用预设套牌", true), 1, 0);
        grid.Controls.Add(heroes, 0, 1);
        grid.Controls.Add(decks, 1, 1);
        draft.CheckedChanged += (_, _) => { if (draft.Checked) heroDraft.Checked = false; };
        heroDraft.CheckedChanged += (_, _) => { if (heroDraft.Checked) draft.Checked = false; };
        // Registered after the mutual-exclusion handlers so every Changed subscriber reads the
        // settled pair of draft checkboxes. SetChoices and ApplySaved are programmatic and quiet.
        cards.TextChanged += (_, _) => OnEdited();
        heroes.ItemCheck += (_, _) => OnItemCheck();
        decks.ItemCheck += (_, _) => OnItemCheck();
        draft.CheckedChanged += (_, _) => OnEdited();
        heroDraft.CheckedChanged += (_, _) => OnEdited();
        Controls.Add(Column(policy, Row(draft), Row(heroDraft), Label("禁用卡牌 ID，用逗号或空格分隔", true), cards, grid));
    }

    // Raised after a user change is reflected by Read(): setting a card id, toggling a list
    // entry or changing either draft checkbox. Never raised by SetChoices or ApplySaved.
    public event EventHandler? Changed;

    // True while user edits have not been accepted by a successful save or a restore. The seat
    // form uses this so a later SetChoices (mode switch, list refresh, reconnect) never replaces
    // unsaved current input with an older file; when the file is up to date, re-applying it is
    // safe and keeps the host's saved rules across mode switches and matches.
    internal bool Edited => edited;

    public void SetChoices(IEnumerable<PresetDto> eligible, RoomRulesDto platform)
    {
        applying = true;
        try
        {
            decks.Items.Clear();
            heroes.Items.Clear();
            var choices = eligible.ToArray();
            foreach (var d in choices) decks.Items.Add(new DeckItem(d));
            foreach (string id in choices.Select(x => x.HeroId).Distinct().Order()) heroes.Items.Add(new HeroItem(id));
            draft.Checked = platform.BanPick;
            heroDraft.Checked = platform.HeroBanPick;
            draft.Enabled = heroDraft.Enabled = !platform.NeedsDraft();
            policy.Text = $"平台已禁用 {platform.BannedCards?.Count ?? 0} 张卡、{platform.BannedHeroes?.Count ?? 0} 个职业、{platform.BannedDecks?.Count ?? 0} 套牌。可追加限制。";
        }
        finally { applying = false; }
    }

    // Loads saved host rules into the editor for the candidate list SetChoices just installed.
    // Only local additions that are still valid options are applied; platform bans and forced
    // draft choices win. This only changes controls: it never sends, invites or saves, and it
    // does not raise Changed. Call after SetChoices.
    public void ApplySaved(RoomRulesDto saved, IEnumerable<PresetDto> eligible, RoomRulesDto platform)
    {
        var restored = HostRules.Restore(saved, eligible, platform);
        applying = true;
        try
        {
            cards.Text = string.Join(", ", restored.BannedCards ?? []);
            var bannedHeroes = new HashSet<string>(restored.BannedHeroes ?? [], StringComparer.Ordinal);
            for (int i = 0; i < heroes.Items.Count; i++)
                if (heroes.Items[i] is HeroItem hero) heroes.SetItemChecked(i, bannedHeroes.Contains(hero.Id));
            var bannedDecks = new HashSet<string>(restored.BannedDecks ?? [], StringComparer.Ordinal);
            for (int i = 0; i < decks.Items.Count; i++)
                if (decks.Items[i] is DeckItem deck) decks.SetItemChecked(i, bannedDecks.Contains(deck.Deck.Id));
            draft.Checked = restored.BanPick;
            heroDraft.Checked = restored.HeroBanPick;
        }
        finally { applying = false; }
        edited = false;
    }

    // Called by the host seat after Read() was successfully persisted, so the next SetChoices
    // may re-apply the stored file without replacing unsaved input.
    internal void MarkSaved() => edited = false;

    private void OnEdited()
    {
        if (applying) return;
        edited = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void OnItemCheck()
    {
        if (applying) return;
        edited = true;
        // CheckedListBox.ItemCheck runs before CheckedItems reflects the new value. Raise Changed
        // after the control has applied it so Read() returns the new selection.
        if (IsHandleCreated) BeginInvoke(new Action(RaiseChanged));
        else RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!IsDisposed) Changed?.Invoke(this, EventArgs.Empty);
    }

    internal bool DraftEnabled => draft.Checked || heroDraft.Checked;
    internal event EventHandler? DraftChanged
    {
        add { draft.CheckedChanged += value; heroDraft.CheckedChanged += value; }
        remove { draft.CheckedChanged -= value; heroDraft.CheckedChanged -= value; }
    }

    public RoomRulesDto Read() => new(cards.Text.Split([',', '，', ' ', '\t', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
        heroes.CheckedItems.Cast<HeroItem>().Select(h => h.Id).ToArray(),
        decks.CheckedItems.Cast<DeckItem>().Select(x => x.Deck.Id).ToArray(), draft.Checked, heroDraft.Checked);
}
