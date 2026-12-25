using SoloStone.Server.Protocol;

namespace SoloStone.Server.Core.Competition;

// Private tournament code. Only a masked seat view is handed to a transport.
// The board plan fixes ordering, deck identifiers and first seat on the server.
public sealed class TwinBoard
{
    public GameSession First { get; }
    public GameSession Second { get; }
    public BoardPlan Plan { get; }
    public TwinBoard(BoardPlan plan, MatchMode mode, IRuleFactory factory, IReadOnlyDictionary<string,PresetDto> lockedDecks,
        RoomRulesDto policy, IMatchLog? journal=null)
    {
        var a=plan.First;var b=plan.Second;
        if (a.Table!=1 || b.Table!=2 || a.Board!=plan.Board || b.Board!=plan.Board ||
            a.Seed!=b.Seed || a.StartSeat!=b.StartSeat || a.StartSeat is not (1 or 2) ||
            a.DeckOne!=b.DeckOne || a.DeckTwo!=b.DeckTwo ||
            new[]{a.SeatOne,a.SeatTwo,b.SeatOne,b.SeatTwo}.Distinct().Count()!=4 ||
            !lockedDecks.ContainsKey(a.DeckOne)||!lockedDecks.ContainsKey(a.DeckTwo))throw new MatchException("unbalanced_board");
        Plan=plan;
        var effective=policy.Tuning??new MatchTuning("mirrored",1,"双桌镜像",[],new());
        var rules=RoomPolicy.Normalize(policy with {Profile=effective.Id,Tuning=effective with { FirstSeat=a.StartSeat,CountsForRank=false }});
        var decks=lockedDecks.ToDictionary(pair=>pair.Key,pair=>pair.Value with
        {
            Cards=pair.Value.Cards.ToArray(),Sideboards=pair.Value.Sideboards?.ToDictionary(s=>s.Key,s=>s.Value.ToArray())
        });
        PlayerSeatSetup Freeze(string player,string key)
        {
            var deck=decks[key];
            var seat=new PlayerSeatSetup(player,player,deck.HeroId,deck.Cards,deck.Sideboards);
            factory.ValidateDeck(mode,seat);
            factory.CheckBans(mode,rules,seat);
            return seat;
        }
        var all=new[]{Freeze(a.SeatOne,a.DeckOne),Freeze(a.SeatTwo,a.DeckTwo),Freeze(b.SeatOne,b.DeckOne),Freeze(b.SeatTwo,b.DeckTwo)};
        GameSession Open(int i)
        {
            var game=new GameSession(Guid.NewGuid(),mode,RulesetIdentity.IdFor(mode),a.Seed,all[i],factory,journal,rules);
            game.Join(all[i+1]);
            return game;
        }
        First=Open(0); Second=Open(2);
    }
}
