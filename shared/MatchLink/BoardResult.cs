#nullable enable
using System;
using System.IO;

namespace SoloStone.MatchLink;

// The outcome comes from the player's authenticated final state. A projection may have
// no packets on disconnect. Never compute a result from hit points, timers or a click.
public sealed record BoardResult(BoardStamp Stamp, int Winner, int Turns, int Reason)
{
    public bool For(BoardStamp board) => Stamp.Binding == board.Binding && Stamp.Match == board.Match &&
        Stamp.Seat == board.Seat && Stamp.Version >= board.Version;
    public bool Valid => Winner is >= 0 and <= 2 && Turns is >= 0 and <= 100000 && Reason is >= 0 and <= 4;
    public int Outcome => Winner == 0 ? 0 : Winner == Stamp.Seat ? 1 : -1;
}

public static partial class SeatChannel
{
    public const string ResultFile = "board.result", ReturnFile = "board.return";
    public const string ContinueFile = "board.continue";
    public const string ClockFile = "board.timer";
    private const int ClockSchema = 0x53544301;
    public static void PublishClock(string directory,BoardStamp mark,long due) =>
        Write(directory, ClockFile, writer =>
        {
            writer.Write(ClockSchema);
            Stamp(writer,mark);
            writer.Write(due);
        });
    public static long ReadClock(string directory,BoardStamp expected) => Read(directory,ClockFile,ClockSchema,reader=>
    {
        var mark=Stamp(reader);
        long due=reader.ReadInt64();
        return mark.Binding==expected.Binding&&mark.Match==expected.Match&&mark.Seat==expected.Seat&&
            mark.Version==expected.Version && due>0 ? due : 0L;
    });
    private const int ContinueSchema = 0x53525001;
    private const int ResultSchema = 0x53525201, ReturnSchema = 0x53524301;
    public static void PublishResult(string directory, BoardResult result)
    {
        if (!result.Valid) throw new InvalidDataException("invalid_result");
        Write(directory, ResultFile, writer =>
        {
            writer.Write(ResultSchema);
            Stamp(writer, result.Stamp);
            writer.Write(result.Winner);
            writer.Write(result.Turns);
            writer.Write(result.Reason);
        });
    }
    public static BoardResult ReadResult(string directory) => Read(directory, ResultFile, ResultSchema, reader =>
    {
        var result = new BoardResult(Stamp(reader), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        return result.Valid ? result : throw new InvalidDataException("invalid_result");
    });
    public static void ReturnFromBoard(string directory, BoardStamp stamp) =>
        Write(directory, ReturnFile, writer => { writer.Write(ReturnSchema); Stamp(writer, stamp); });
    public static BoardStamp ReadReturn(string directory) => Read(directory, ReturnFile, ReturnSchema, Stamp);
    public static void AskContinue(string directory, BoardStamp stamp) =>
        Write(directory, ContinueFile, writer => { writer.Write(ContinueSchema); Stamp(writer, stamp); });
    public static BoardStamp ReadContinue(string directory) => Read(directory, ContinueFile, ContinueSchema, Stamp);
}

// Time is monotonic Unity realtime. Let the native banner run first but never depend on
// a cache/reward callback arriving for an external match. Repeated finish frames are inert.
public sealed class BoardResultFlow
{
    public BoardResult? Result { get; private set; }
    private float finishedAt = -1, bannerAt = -1;
    public bool Leaving { get; private set; }
    public bool Confirmed => Result != null;
    public bool Terminal => finishedAt >= 0;
    public void Finish(float now) { if (!Terminal) finishedAt = now; }
    public void Banner(float now) { if (bannerAt < 0) bannerAt = now; }
    public bool Accept(BoardResult result, BoardStamp board, float now)
    {
        if (Leaving || !result.Valid || !result.For(board) || Result != null) return false;
        Result = result;
        Finish(now);
        return true;
    }
    public bool Show(float now) => Terminal && !Leaving &&
        ((Confirmed && bannerAt >= 0 && now - bannerAt >= 1.25f) || now - finishedAt >= (Confirmed ? 5f : 8f));
    public bool Continue(float now)
    {
        if (!Show(now)) return false;
        Leaving = true;
        return true;
    }
}
