using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Loader;
using SoloStone.Server.Core;
using SoloStone.Server.Protocol;

namespace SoloStone.Server.Rules;

// Read exactly the same version-1 deckstrings as the local deck editor, including pasted lists and sideboards.
public static class DeckCodes
{
    private static int Format(MatchMode mode) => mode switch
    {
        MatchMode.WildRanked or MatchMode.WildCasual => 1, MatchMode.ClassicCasual => 3, _ => 2
    };

    public static PresetDto Decode(MatchMode mode, string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 65536) throw new MatchException("invalid_deck_code");
        var code = DeckCodeText.FindCode(text, out string name);
        var data = DeckCodeText.TryDecode(code, strict: true) ?? throw new MatchException("invalid_deck_code");
        if (data.Format != Format(mode) && !(Format(mode) == 1 && data.Format == 2))
            throw new MatchException("deck_code_format");
        if (data.Cards.Sum(p => (long)p.qty) is < 1 or > 40 || data.Sideboards.Sum(p => (long)p.qty) > 12)
            throw new MatchException("invalid_deck_code");
        var card = ConstructedIds.Hero(data.Hero);
        if (card == null || !RulesetCatalog.IsPlayableHero(card))
            throw new MatchException("invalid_hero");
        string hero = Cards.HeroCard(card.Class).Id;
        // Identity groups cap duplicate copies. They are not a license to swap a
        // submitted printing for a different Core, Classic or historical version.
        string Resolve(int id)
        {
            var found = ConstructedIds.DeckPrinting(id) ?? throw new MatchException(
                ConstructedIds.Lookup(id) is { Portrait:false, Equivalent:false } ? "different_printing" : "unknown_deck_code_card");
            return found.Id; // The common validator returns the actual class / format rejection.
        }
        var ids = data.Cards.SelectMany(p => Enumerable.Repeat(Resolve(p.dbId), p.qty)).ToList();
        // Some clients include the companion DBFs, others leave them implicit.
        foreach (var companion in ids.SelectMany(FabledRules.Bundle).ToArray())
            if (!ids.Contains(companion)) ids.Add(companion);
        var side = data.Sideboards.GroupBy(p => Resolve(p.owner)).ToDictionary(g => g.Key,
            g => g.SelectMany(p => Enumerable.Repeat(Resolve(p.dbId), p.qty)).ToArray());
        var deck = new PresetDto("", string.IsNullOrWhiteSpace(name) ? "导入的套牌" : name.Trim(), hero, ids, side)
        { PortraitId = card.AssetId == data.Hero ? null : ConstructedIds.Lookup(data.Hero)?.Id };
        RulesetCatalog.Validate(mode, new("editor", "editor", deck.HeroId, deck.Cards, deck.Sideboards), false);
        return deck;
    }

    public static string Encode(MatchMode mode, PresetDto deck)
    {
        RulesetCatalog.Validate(mode, new("editor", "editor", deck.HeroId, deck.Cards, deck.Sideboards), true);
        int Db(string id)
        {
            int dbf = Cards.FromId(id).AssetId;
            return dbf > 0 ? dbf : throw new MatchException("unknown_deck_code_card");
        }
        // Current official deckstrings include the companion DBFs. An older code
        // may omit them on input, but exports describe the complete physical list.
        var rows = deck.Cards.GroupBy(Db).Select(g => (g.Key, g.Count()));
        var side = deck.Sideboards?.SelectMany(pair => pair.Value.GroupBy(Db).Select(g => (g.Key, g.Count(), Db(pair.Key))));
        var portrait = ConstructedIds.Lookup(deck.PortraitId ?? deck.HeroId);
        int heroDbf = portrait is { Portrait:true } && portrait.Target == RulesetCatalog.BaseHeroId(deck.HeroId)
            ? portrait.Dbf : Db(RulesetCatalog.BaseHeroId(deck.HeroId));
        return DeckCodeText.Write(Format(mode), heroDbf, rows, side);
    }

    // The original client owns its localized collection UI. Desktop exports use the same comment-based
    // clipboard contract, so both clients can paste either plain Base64 or a complete annotated list.
    public static string Share(MatchMode mode, PresetDto deck)
    {
        string SingleLine(string value) => string.Concat(value.Where(ch => !char.IsControl(ch))).Trim();
        var name = SingleLine(deck.Name ?? "");
        if (name.Length == 0) name = "我的套牌";
        var fmt = mode switch { MatchMode.WildRanked or MatchMode.WildCasual => "狂野模式", MatchMode.ClassicCasual => "经典模式", _ => "标准模式" };
        Card Definition(string id) => mode == MatchMode.ClassicCasual ? Cards.FromId(id) :
            SabberStoneCore.CardSets.Client.ConstructedPrintings.Current(Cards.FromId(id));
        var lines = new List<string> { "### " + name, "# 职业：" + HeroNames.Chinese(deck.HeroId), "# 模式：" + fmt, "#" };
        void Append(IEnumerable<string> ids, bool board)
        {
            foreach (var group in ids.GroupBy(id => id).OrderBy(g => Definition(g.Key).Cost)
                .ThenBy(g => OfficialCatalog.Name(g.Key), StringComparer.Ordinal).ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                var c = Definition(group.Key);
                lines.Add($"# {(board ? "  " : "")}{group.Count()}x ({c.Cost}) {SingleLine(OfficialCatalog.Name(c.Id))}");
                if (!board && deck.Sideboards?.TryGetValue(group.Key, out var extras) == true) Append(extras, true);
            }
        }
        var code = Encode(mode, deck);
        Append(deck.Cards, false);
        lines.Add("#");
        lines.Add(code);
        lines.Add("#");
        lines.Add("# 想要使用这副套牌，请先复制到剪贴板，然后在游戏中创建一副新套牌。");
        return string.Join("\r\n", lines) + "\r\n";
    }

    public static string CodeLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 65536) throw new MatchException("invalid_deck_code");
        string code = DeckCodeText.FindCode(text, out _);
        if (DeckCodeText.TryDecode(code, strict: true) == null) throw new MatchException("invalid_deck_code");
        return code;
    }
}
