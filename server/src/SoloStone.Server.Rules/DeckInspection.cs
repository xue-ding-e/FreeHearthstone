using SabberStoneCore.Actions;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SoloStone.Server.Core;

namespace SoloStone.Server.Rules;

// Report every failing printing without uploading a collection, changing the deck or
// deriving an alternate play permission. The normal server validator has the last word.
public sealed record InspectedCard(int Dbf, string? Id, string? Name, int Copies, int? OwnerDbf,
    string? RulesId, bool WildCollection, bool Implemented, string? Problem);

public sealed record DeckInspection(int HeroDbf, string? HeroId, string? PortraitId, int Count,
    int Sideboards, bool Playable, string? Error, int BlockedCopies, IReadOnlyList<InspectedCard> Cards)
{
    public static DeckInspection Inspect(MatchMode mode, string text)
    {
        var data = DeckCodeText.TryDecode(DeckCodes.CodeLine(text)) ?? throw new MatchException("invalid_deck_code");
        if (data.Cards.Sum(c => (long)c.qty) is < 1 or > 40 || data.Sideboards.Sum(c => (long)c.qty) > 12)
            throw new MatchException("invalid_deck_code");
        var hero = ConstructedIds.Hero(data.Hero);
        var portrait = ConstructedIds.Lookup(data.Hero);
        var format = RulesetCatalog.Format(mode);
        var pool = mode == MatchMode.WildRanked || hero == null || !RulesetCatalog.Heroes(mode).Contains(hero.Id)
            ? new Dictionary<int,string>()
            : RulesetCatalog.CardPool(mode, hero.Id, new()).GroupBy(c => c.Identity)
                .ToDictionary(g => g.Key, g => g.OrderBy(c => c.AssetId).First().Id);
        InspectedCard Row(int dbf,int qty,int? owner)
        {
            var pair = ConstructedIds.Lookup(dbf);
            var card = ConstructedIds.DeckCard(dbf);
            string? id = pair?.Id ?? card?.Id;
            string? rulesId = card?.Id;
            string? problem = null;
            if (pair?.Portrait == true) problem = "portrait_not_card";
            else if (pair?.Equivalent == false) problem = "different_printing";
            else if (card == null) problem = "unknown_deck_code_card";
            else if (!card.Implemented) problem = "effect_pending";
            else if (owner.HasValue)
            {
                string? parent = ConstructedIds.DeckCard(owner.Value)?.Id;
                if (parent == null || !DeckbuildingRules.HasSideboard(parent)) problem = "sideboard_pending";
                else if (!RulesetCatalog.Admitted(mode, card) || !DeckbuildingRules.Eligible(parent,card,format.Format))
                    problem = "invalid_sideboard";
            }
            else if (card[(SabberStoneCore.Enums.GameTag)2931] > 0 && !DeckbuildingRules.HasSideboard(card.Id))
                problem = "sideboard_pending";
            else if (!FabledRules.IsCompanion(card.Id))
            {
                if (hero == null) problem = "invalid_hero";
                else if (!CardClassRules.IsAllowedInDeck(card,hero.Class)) problem = "wrong_class";
                else if (!RulesetCatalog.Admitted(mode,card))
                {
                    if (mode != MatchMode.WildRanked && pool.TryGetValue(card.Identity, out var other)) rulesId = other;
                    else problem = "card_not_in_format";
                }
            }
            return new(dbf,id,id==null?null:OfficialCatalog.Name(id),qty,owner,rulesId,
                WildCatalog.IsPrinting(card),card?.Implemented==true,problem);
        }
        var rows = data.Cards.Select(r=>Row(r.dbId,r.qty,null))
            .Concat(data.Sideboards.Select(r=>Row(r.dbId,r.qty,r.owner))).ToArray();
        string? failure = null;
        try { RulesetCatalog.Validate(mode,DeckDraftEditor.Player(DeckCodes.Decode(mode,text)),true); }
        catch (MatchException e) { failure=e.Code; }
        return new(data.Hero,hero?.Id,portrait?.Portrait==true?portrait.Id:null,data.CardCount,
            data.Sideboards.Sum(r=>r.qty),failure==null,failure,
            rows.Where(row=>row.Problem!=null).Sum(row=>row.Copies),rows);
    }
}
