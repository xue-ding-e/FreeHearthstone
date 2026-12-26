using SoloStone.Server.Protocol;
using SoloStone.DeckProofs;

namespace SoloStone.Server.Core;

// Only an explicitly configured operator process instantiates a renderer. The player application
// cannot select a library or submit serialized packets. The renderer never receives the receipt key.
public interface IBoardFactory
{
    IBoardProjection Create(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two, int local);
    IBoardProjection CreateWithRules(MatchMode mode, long seed, PlayerSeatSetup one, PlayerSeatSetup two, int local, RoomRulesDto rules)
        => rules.Tuning == null ? Create(mode,seed,one,two,local) : throw new MatchException("tuning_unsupported");
    SignedBoardDto Sign(BoardFrameDto frame);
}

public interface IBoardProjection
{
    void Apply(int seat, ClientActionDto action, BoardInputDto? localInput = null);
    ClientActionDto Resolve(BoardInputDto input);
    BoardPacketDto[] TakePackets();
    DeckOrder Order { get; }
    int? Winner { get; }
    int Turn { get; }
    (MatchPhase Phase, int ActiveSeat) Decision { get; }
}

public sealed partial class GameSession
{
    public IBoardProjection OpenBoard(IBoardFactory factory, int seat)
    {
        lock (gate)
        {
            // A viewer may join or rejoin at any dealt state. The projection starts from the same seed and
            // replays the complete accepted history (both seats) before the first frame is signed, so a
            // player whose game/companion crashed, or who re-enters after a missed F10, resumes the same
            // board instead of being refused once their own mulligan or first move is on record.
            if (engine == null || header == null || seat is not (1 or 2) || frame.Phase == MatchPhase.WaitingForPlayers)
                throw new MatchException("board_requires_opening");
            var board = factory.CreateWithRules(Mode, seed, header.First, header.Second, seat, RoomRules);
            foreach (var row in history) board.Apply(row.Seat, row.Action);
            CheckBoard(board);
            return board;
        }
    }

    public void CheckBoard(IBoardProjection board)
    {
        lock (gate)
        {
            if (engine == null || engine.Turn != board.Turn || board.Winner != engine.WinnerSeat ||
                !engine.Order.SameAs(board.Order) || board.Decision != (engine.Phase, engine.ActiveSeat))
                throw new MatchException("board_out_of_sync");
        }
    }
}
