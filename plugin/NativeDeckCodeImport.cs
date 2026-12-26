using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;

// Deck-code import, client-free: turns the card ids a pasted code holds into the deck SoloStone can save. Import grants
// nothing: ownership is never consulted here, unowned copies simply stay in the draft as missing slots.
internal enum DeckCodeRefusalReason { UnsupportedClass, Empty, NoUsableCards, Oversize, Malformed }

internal sealed class DeckCodeRefusal : Exception
{
    internal readonly DeckCodeRefusalReason Reason;
    internal DeckCodeRefusal(DeckCodeRefusalReason reason, string message) : base(message) { Reason = reason; }
}

internal sealed class DeckCodePlan
{
    internal string Hero, Name, PortraitId;
    internal bool IsClassic, IsWild;
    internal List<string> Cards = new List<string>();
    internal List<LocalSideboard> Sideboards = new List<LocalSideboard>();
    // Copies the code held (main deck plus sideboards) and what became of the ones that were not kept.
    internal int CodeCards, Unusable, WrongClass, OverLimit, SideboardCardsDropped;
    // Preserved by a lossless import but not playable in this build yet (unimplemented/unadmitted cards, native Zilliax modules
    // and E.T.C. band picks the engine cannot play yet).
    internal int AwaitingSupport;
    internal int Dropped => Unusable + WrongClass + OverLimit + SideboardCardsDropped;
}

internal static class NativeDeckCodeImport
{
    // 32 UTF-16 code units, the limit LocalShop.ValidateDeck puts on a saved deck name (not 32 visible characters).
    internal const int NameLength = 32;
    private const int MaximumCodeCopies = 200; // a real code holds at most 40 main cards plus a few sideboard cards

    // The editor's universe: the legacy custom pool, or a Standard card the profile ledger knows. Only collectible cards: tokens and
    // other uncollectible cards never enter through a hand-made code (Fabled companions ride with their primary). CATA_190h
    // (Deathwing, Worldbreaker) is a collectible hero card in the engine data, the ledger and the editor, so it is usable too.
    internal static bool Usable(string id) => id != null && Known(id) && Cards.FromId(id).Collectible
        && (LocalDecks.IsCustomCard(id) || LocalProfile.KnownLedgerCard(id) && LocalShop.IsStandardCard(Cards.FromId(id)));

    // Check collectibility and ledger membership before importing Wild collection cards. A saved deck with a card missing
    // from the ledger can occupy a slot while hidden by LocalProfile.VisibleDrafts. Fabled companions ride with their primary.
    internal static bool WildUsable(string id) => LocalDecks.IsPlayableWildCard(id) && (LocalDecks.IsWildCollectionCard(id)
        ? Known(id) && Cards.FromId(id).Collectible && LocalProfile.KnownLedgerCard(id)
        : Usable(id));

    private static bool Known(string id)
    {
        try { return Cards.FromId(id) != null; }
        catch (KeyNotFoundException) { return false; }
    }

    // The client fills a just-imported deck through the edit-mode paste: skipped (silently) only for that deck, once. The skip is
    // dropped when it is used, when the Collection is left, and when the next import starts.
    internal sealed class NativeFillSkip
    {
        private long deck;
        internal void Arm(long importedDeck) { deck = importedDeck; }
        internal void Reset() { deck = 0; }
        internal bool TryConsume(bool inCollection, long editedDeck)
        {
            long armed = deck;
            if (!inCollection) { deck = 0; return false; }
            if (armed == 0 || editedDeck != armed) return false;
            deck = 0;
            return true;
        }
    }

    internal static bool AllowClassicClipboardGate(bool classicSupported, bool isCollectionScene, bool isClassicFormat,
        string alertMessage, string classicInvalidMessage, bool heroUnlocked, bool duplicateEditedDeck) =>
        classicSupported && isCollectionScene && isClassicFormat
        && !string.IsNullOrEmpty(classicInvalidMessage)
        && string.Equals(alertMessage, classicInvalidMessage, StringComparison.Ordinal)
        && heroUnlocked && !duplicateEditedDeck;

    // preserveUnsupported is the lossless import path used by the native paste: every official card the engine knows is kept
    // (the native client can show it), even when SoloStone has not admitted or implemented it yet. Such a plan has Dropped=0 for
    // recognised cards and AwaitingSupport > 0; the saved deck stays a draft and cannot start a match until those cards are playable.
    internal static DeckCodePlan Plan(string hero, string codeName, string fallbackName,
        IEnumerable<(string id, int qty)> main, IEnumerable<(string owner, string id, int qty)> side, bool classic = false, bool wild = false,
        bool preserveUnsupported = false)
    {
        if (classic && LocalDecks.ClassicStarters.Count == 0)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.NoUsableCards, "Classic is unavailable on this client.");
        if (wild && !LocalDecks.WildEnabled)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.NoUsableCards, "Wild is unavailable on this client.");
        if (hero == null || !(classic ? LocalDecks.ClassicHeroes : LocalDecks.PlayerHeroes).Contains(hero))
            throw new DeckCodeRefusal(DeckCodeRefusalReason.UnsupportedClass, "This deck code is for a class SoloStone does not have.");
        var mainRows = (main ?? Enumerable.Empty<(string, int)>()).ToList();
        var sideRows = (side ?? Enumerable.Empty<(string, string, int)>()).ToList();
        long total = mainRows.Sum(row => (long)row.qty) + sideRows.Sum(row => (long)row.qty);
        if (mainRows.Any(row => row.qty < 0) || sideRows.Any(row => row.qty < 0) || total > MaximumCodeCopies)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.Malformed, "This deck code is damaged.");
        if (mainRows.Sum(row => row.qty) == 0)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.Empty, "This deck code holds no cards.");
        var plan = new DeckCodePlan { Hero = hero, IsClassic = classic, IsWild = wild, CodeCards = (int)total, Name = Name(hero, codeName, fallbackName) };
        var heroClass = LocalDecks.HeroClass(hero);

        // 1. Companions may be explicit or implicit. Consume each matching
        // primary slot once, so duplicate companions cannot silently disappear.
        var bundled = mainRows.Where(row => row.id != null)
            .SelectMany(row => LocalDecks.FabledBundle(row.id).Select(id => (id, row.qty)))
            .GroupBy(row => row.id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.qty), StringComparer.Ordinal);
        // The class pass is deck-aware: a main deck's single base-legal Tourist opens its named class's Perils in
        // Paradise cards, so it runs over the whole candidate list rather than one row at a time.
        var candidates = new List<string>();
        foreach (var row in mainRows)
            for (int copy = 0; copy < row.qty; copy++)
            {
                // A companion rides with its primary; one listed without its primary is dropped and counted.
                if (row.id != null && LocalDecks.IsFabledCompanion(row.id))
                {
                    if (!bundled.TryGetValue(row.id, out int slots) || slots == 0) plan.Unusable++;
                    else bundled[row.id] = slots - 1;
                    continue;
                }
                if (preserveUnsupported)
                {
                    // Official code rows are collectible cards; Fabled companions were handled above. Keep every known card
                    // regardless of pool admission/implementation or class: Wild decks can carry cross-class Tourist picks
                    // (e.g. Druid's Mistah Vistah with Mage's Go with the Flow), which the class rules do not model yet.
                    EngineCard card = null;
                    if (row.id != null) { try { card = Cards.FromId(row.id); } catch (KeyNotFoundException) { } }
                    if (card == null || !card.Collectible || card.Id.StartsWith("HERO_", StringComparison.Ordinal)
                        || card.Set == SabberStoneCore.Enums.CardSet.HERO_SKINS) { plan.Unusable++; continue; }
                    candidates.Add(row.id);
                    continue;
                }
                bool usable = classic ? LocalDecks.IsLegalClassicCard(row.id)
                    : wild ? WildUsable(row.id) && !LocalDecks.IsUnsupportedSideboardOwner(row.id)
                    : Usable(row.id) && !LocalDecks.IsUnsupportedSideboardOwner(row.id);
                if (!usable) { plan.Unusable++; continue; }
                candidates.Add(row.id);
            }
        var legal = new List<string>();
        EngineCard chosenTourist = null;
        foreach (string id in candidates)
        {
            EngineCard card = Cards.FromId(id);
            if (LocalDecks.IsTouristCard(card) && LocalDecks.IsAllowedInDeck(card, heroClass)) { chosenTourist = card; break; }
        }
        if (preserveUnsupported)
            // Lossless Wild import keeps cross-class picks (including a Tourist the hero cannot anchor) as a saved draft;
            // the class rule is enforced when the deck becomes complete/playable. The anchor Tourist is still used below
            // for the three-rune budget a Death Knight-granting Tourist imposes.
            legal = candidates;
        else
            foreach (string id in candidates)
            {
                EngineCard card = Cards.FromId(id);
                // Base class/Neutral, or the named class's Perils in Paradise (set 1905) card through the anchor Tourist.
                if (LocalDecks.IsAllowedInDeck(card, heroClass) || LocalDecks.IsAllowedByTourist(card, chosenTourist)) legal.Add(id);
                else plan.WrongClass++;
            }

        // 2. Trim to the playable copy limits (two, one for a Legendary, across printings of one card), the rune limit,
        // and the one-Tourist rule. Only the anchor Tourist may stay in an ordinary import; later Tourist copies are
        // over the deckbuilding limit. Lossless Wild import keeps every Tourist and lets playability reject the deck.
        var kept = new List<string>();
        var perGroup = new Dictionary<string, int>(StringComparer.Ordinal);
        bool touristKept = false;
        foreach (string id in legal)
        {
            string group = LocalCardCatalog.DeckCopyGroup(id);
            perGroup.TryGetValue(group, out int copies);
            bool tourist = LocalDecks.IsTouristCard(Cards.FromId(id));
            bool excessTourist = !preserveUnsupported && tourist && (chosenTourist == null || id != chosenTourist.Id || touristKept);
            if (copies + 1 > CopyLimit(id) || excessTourist || !RunesFit(kept, id, heroClass, chosenTourist)) { plan.OverLimit++; continue; }
            perGroup[group] = copies + 1;
            if (tourist && chosenTourist != null && id == chosenTourist.Id) touristKept = true;
            kept.Add(id);
        }

        // 3. Cards that carry a deck-size rule cannot share a deck with a different one: the first stays.
        int? size = null;
        for (int index = 0; index < kept.Count; index++)
        {
            int own = LocalDecks.DeckSize(new[] { kept[index] });
            if (own == 30) continue;
            if (size == null) size = own;
            else if (own != size) { kept.RemoveAt(index--); plan.OverLimit++; }
        }
        var ids = new List<string>();
        foreach (string id in kept) { ids.Add(id); ids.AddRange(LocalDecks.FabledBundle(id)); }
        if (ids.Count == 0)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.NoUsableCards, "None of the cards in this deck code can be used here.");
        if (ids.Count > LocalDecks.DraftLimit(ids))
            throw new DeckCodeRefusal(DeckCodeRefusalReason.Oversize,
                "This deck code holds more cards than a deck can: " + ids.Count + " of " + LocalDecks.DraftLimit(ids) + ".");
        try { LocalDecks.ValidateFabled(ids); }
        catch (InvalidOperationException error) { throw new DeckCodeRefusal(DeckCodeRefusalReason.Malformed, error.Message); }
        plan.Cards = ids;

        // 4. Sideboards: an owner SoloStone models, in the deck, with eligible cards that fit; anything else is dropped whole.
        foreach (var owner in sideRows.GroupBy(row => row.owner ?? "", StringComparer.Ordinal))
        {
            var wanted = owner.SelectMany(row => Enumerable.Repeat(row.id, row.qty)).ToList();
            var board = new List<string>();
            if (preserveUnsupported && !classic && owner.Key.Length > 0 && ids.Contains(owner.Key)
                && (LocalDecks.IsUnsupportedSideboardOwner(owner.Key) || LocalDecks.PreservesPendingSideboard(owner.Key)))
            {
                // Zilliax Deluxe 3000 / E.T.C. Band Manager: the native client owns these picks (including module tokens and
                // band cards the engine has not implemented or admitted yet). Keep every known row in order; an unknown id is
                // still counted as dropped. Playability is counted below, so the deck stays saved until every pick is playable.
                foreach (string id in wanted) { if (id != null && Known(id)) board.Add(id); }
                if (board.Count > 0) plan.Sideboards.Add(new LocalSideboard { Source = owner.Key, Cards = board });
                plan.SideboardCardsDropped += wanted.Count - board.Count;
                continue;
            }
            if (!classic && owner.Key.Length > 0 && ids.Contains(owner.Key) && LocalDecks.HasModelledSideboard(owner.Key))
                foreach (string id in wanted)
                    // Drop unsupported picks here so one invalid sideboard cannot prevent saving the main deck.
                    if (id != null && LocalDecks.SideboardEligible(owner.Key, id, heroClass)
                        && (!wild || WildUsable(id) || LocalDecks.SideboardCardSupported(owner.Key, id))
                        && board.Count < LocalDecks.SideboardSlotCount(owner.Key)) board.Add(id);
            bool accepted = board.Count > 0 && (preserveUnsupported || FitsSideboard(ids, owner.Key, board, heroClass));
            if (accepted) plan.Sideboards.Add(new LocalSideboard { Source = owner.Key, Cards = board });
            plan.SideboardCardsDropped += wanted.Count - (accepted ? board.Count : 0);
        }
        if (preserveUnsupported)
        {
            int awaiting = 0;
            foreach (string id in ids)
            {
                if (LocalDecks.IsFabledCompanion(id)) continue; // rides with its primary; the primary is counted above/below
                if (!(wild ? LocalDecks.IsPlayableWildCard(id) : Usable(id))) awaiting++;
            }
            foreach (var board in plan.Sideboards)
            {
                if (!LocalDecks.HasModelledSideboard(board.Source)) { awaiting += board.Cards.Count; continue; }
                // A Zilliax Deluxe 3000 sideboard is supported only as a complete two-Module-plus-Art configuration;
                // its noncollectible Module/Art tokens count as supported picks, an invalid/partial row still awaits support.
                if (!LocalDecks.SideboardSelectionComplete(board.Source, board.Cards)) { awaiting += board.Cards.Count; continue; }
                awaiting += board.Cards.Count(id => !(wild ? LocalDecks.IsPlayableWildCard(id) : Usable(id)) && !LocalDecks.IsFabledCompanion(id)
                    && !LocalDecks.SideboardCardSupported(board.Source, id));
            }
            plan.AwaitingSupport = awaiting;
        }
        return plan;
    }

    private static int CopyLimit(string id) => LocalCoreProgression.ById.TryGetValue(id, out var core) ? core.Copies
        : Cards.FromId(id).Rarity == SabberStoneCore.Enums.Rarity.LEGENDARY ? 1 : 2;

    private static bool RunesFit(List<string> kept, string id, SabberStoneCore.Enums.CardClass heroClass, EngineCard chosenTourist)
    {
        try
        {
            var ids = kept.Concat(new[] { id });
            // The anchor Tourist may appear later in the code; include it so a Death Knight-granting Tourist's
            // three-rune budget applies from the first rune card trimmed, not only once the Tourist itself is reached.
            if (chosenTourist != null && chosenTourist.Id != id && !kept.Contains(chosenTourist.Id)) ids = ids.Concat(new[] { chosenTourist.Id });
            LocalDecks.ValidateRunes(ids.Select(Cards.FromId), heroClass);
            return true;
        }
        catch (InvalidOperationException) { return false; }
    }

    private static bool FitsSideboard(IEnumerable<string> main, string owner, List<string> board, SabberStoneCore.Enums.CardClass heroClass)
    {
        // E.T.C.'s band has no meaning with fewer than its three slots; Beatrix/Underbelly keep their existing import rule.
        if (owner == "ETC_080" && board.Count != LocalDecks.SideboardSlotCount(owner)) return false;
        // Zilliax Deluxe 3000 needs exactly two distinct Modules and one Art Piece; a partial or invalid row drops whole.
        if (!LocalDecks.SideboardSelectionComplete(owner, board)) return false;
        try { LocalDecks.ValidateNativeSave(main, new[] { new LocalSideboard { Source = owner, Cards = board } }, deckClass: heroClass); return true; }
        catch (InvalidOperationException) { return false; }
    }

    // The deck name from the code, cut to what a deck name can hold; the usual new-deck name when it has none or none is valid.
    internal static string Name(string hero, string codeName, string fallbackName)
    {
        string name = codeName == null ? null : new string(codeName.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (!string.IsNullOrEmpty(name))
        {
            var elements = StringInfo.GetTextElementEnumerator(name);
            var cut = new System.Text.StringBuilder();
            while (elements.MoveNext() && cut.Length + elements.GetTextElement().Length <= NameLength) cut.Append(elements.GetTextElement());
            name = cut.ToString().Trim();
            if (ValidName(hero, name)) return name;
        }
        return fallbackName;
    }

    private static bool ValidName(string hero, string name)
    {
        try { LocalDecks.Draft(name, hero, Array.Empty<string>()); return true; }
        catch (ArgumentException) { return false; }
    }

    // What the player is told after an import; null when nothing was left out and nothing is missing.
    internal static DeckCodePlan RequireCompleteImport(DeckCodePlan plan)
    {
        if (plan == null || plan.Dropped != 0)
            throw new DeckCodeRefusal(DeckCodeRefusalReason.Malformed,
                "有 " + (plan?.Dropped ?? 0) + " 张无法完整识别或不符合构筑规则，当前套牌未改动。请在桌面「牌库」保留完整代码。");
        return plan;
    }

    internal static string StatusMessage(DeckCodePlan plan, int missing)
    {
        var parts = new List<string>();
        if (plan.Unusable > 0) parts.Add(plan.Unusable + " 张无法识别或不可用的牌");
        if (plan.WrongClass > 0) parts.Add(plan.WrongClass + " 张其他职业的牌");
        if (plan.OverLimit > 0) parts.Add(plan.OverLimit + " 张超过构筑上限的牌");
        if (plan.SideboardCardsDropped > 0) parts.Add(plan.SideboardCardsDropped + " 张副牌");
        if (parts.Count > 0) return "未导入 " + string.Join("、", parts) + "。";
        if (plan.AwaitingSupport > 0)
            return "套牌已完整保存，" + plan.AwaitingSupport + " 张牌的卡效或副牌规则尚未支持。可编辑，暂不能参战。";
        if (missing > 0) return "套牌已导入，收藏中还缺 " + missing + " 张牌。";
        return null;
    }
}
