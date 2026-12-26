#nullable enable
using System;
using System.IO;
using System.Linq;

namespace SoloStone.MatchLink;

// Optional companion messages. The game only sees display labels and a short-lived choice index.
// No address, key, identity proof, invite token or arbitrary command crosses this boundary.
public sealed record LobbyFrame(Guid Nonce, string Self, string Mode, string Deck, string[] Targets,
    string Invitation, bool Incoming, bool Ready, bool CanUseDeck,
    LobbyPage Page = LobbyPage.Legacy, byte Formats = 0, bool DeckSelected = false,
    Guid SelectedBy = default, bool CanQueue = false, bool Matched = false);
public enum LobbyPage : byte { Legacy, Friends, Preparing, BoardReady, BoardOpen, Finished, Interrupted, Queued }
public enum LobbyIntent : byte { Refresh, Invite, Accept, Decline, UseDeck, ChangeFormat, JoinQueue, LeaveQueue }
public sealed record LobbyInput(Guid Nonce, LobbyIntent Intent, int Index, string Code);

// Only these game-facing modes are selectable. The desktop library's other modes and its
// public protocol are independent of this small local extension.
public static class GameFormats
{
    public const int Count = 4;
    public static string Id(int index) => index switch
    {
        0 => "standard_casual", 1 => "standard_ranked", 2 => "wild_ranked", 3 => "wild_casual", _ => ""
    };
    public static string Name(int index) => index switch
    {
        0 => "标准普通", 1 => "标准天梯", 2 => "狂野天梯", 3 => "狂野普通", _ => ""
    };
    public static bool CanChange(LobbyFrame frame, int index) => frame.Page == LobbyPage.Friends &&
        frame.Ready && frame.Invitation.Length == 0 && index >= 0 && index < Count &&
        (frame.Formats & (1 << index)) != 0;
}

public static partial class SeatChannel
{
    public const string LobbyDisplay = "lobby.view";
    public const string LobbyRequest = "lobby.move";
    private const int LobbySchema = 0x4c425901, LobbyRequestSchema = 0x4c424901;

    public static void PublishLobby(string directory, LobbyFrame v)
    {
        Check(v);
        Write(directory, LobbyDisplay, w =>
        {
            w.Write(LobbySchema);
            w.Write(v.Nonce.ToByteArray());
            Text(w, v.Self);
            Text(w, v.Mode);
            Text(w, v.Deck);
            w.Write(v.Targets.Length);
            foreach (string s in v.Targets) Text(w, s);
            Text(w, v.Invitation);
            w.Write(v.Incoming);
            w.Write(v.Ready);
            w.Write(v.CanUseDeck);
            // The original platform path still produces byte-for-byte legacy frames.
            if (v.Page != LobbyPage.Legacy)
            {
                w.Write((byte)v.Page);
                w.Write(v.Formats);
                w.Write(v.DeckSelected);
                // The nonce identifies the local UseDeck request that actually won. It
                // contains no card data. A desktop selection invalidates this receipt.
                if (v.SelectedBy != Guid.Empty || v.CanQueue || v.Matched)
                {
                    w.Write(v.SelectedBy.ToByteArray());
                    w.Write(v.CanQueue);
                    w.Write(v.Matched);
                }
            }
        });
    }

    private static LobbyFrame Check(LobbyFrame v)
    {
        if (v.Nonce == Guid.Empty || v.Targets.Length > 512 || v.Targets.Any(t => string.IsNullOrWhiteSpace(t) ||
            t.Length > 100 || t.Any(char.IsControl)) || v.Incoming && v.Invitation.Length == 0 ||
            (byte)v.Page > (byte)LobbyPage.Queued || v.Formats >= 1 << GameFormats.Count ||
            v.SelectedBy != Guid.Empty && !v.DeckSelected ||
            v.CanQueue && (v.Page != LobbyPage.Friends || v.Invitation.Length != 0) ||
            v.Matched && (v.Page != LobbyPage.Friends || v.Invitation.Length == 0) ||
            v.Page != LobbyPage.Friends && (v.Formats != 0 || v.DeckSelected) ||
            v.Page != LobbyPage.Legacy && v.Page != LobbyPage.Friends &&
                (v.CanUseDeck || v.Targets.Length != 0 || v.Invitation.Length != 0 ||
                    v.Ready && v.Page != LobbyPage.Finished && v.Page != LobbyPage.Queued))
            throw new InvalidDataException("invalid_lobby");
        return v;
    }

    public static LobbyFrame ReadLobby(string directory) => Read(directory, LobbyDisplay, LobbySchema, r =>
    {
        var frame = new LobbyFrame(new Guid(r.ReadBytes(16)), Text(r), Text(r), Text(r), ArrayOf(r, 512, () => Text(r)),
            Text(r), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean());
        if (r.BaseStream.Position == r.BaseStream.Length) return Check(frame);
        var page = (LobbyPage)r.ReadByte();
        if (page == LobbyPage.Legacy) throw new InvalidDataException("invalid_lobby_extension");
        frame = frame with { Page = page, Formats = r.ReadByte(), DeckSelected = r.ReadBoolean() };
        if (r.BaseStream.Position == r.BaseStream.Length) return Check(frame);
        if (r.BaseStream.Length - r.BaseStream.Position != 18) throw new InvalidDataException("invalid_lobby_receipt");
        return Check(frame with { SelectedBy = new Guid(r.ReadBytes(16)), CanQueue = r.ReadBoolean(), Matched = r.ReadBoolean() });
    });

    public static bool AcceptsLobby(LobbyFrame view, LobbyInput action)
    {
        if (view.Nonce != action.Nonce || !view.Ready || action.Code == null ||
            action.Intent != LobbyIntent.UseDeck && action.Code.Length != 0 ||
            action.Intent != LobbyIntent.Invite && action.Intent != LobbyIntent.ChangeFormat && action.Index != -1) return false;
        if (view.Page == LobbyPage.Finished) return action.Intent == LobbyIntent.Refresh;
        if (view.Page == LobbyPage.Queued) return action.Intent == LobbyIntent.LeaveQueue;
        if (view.Page != LobbyPage.Legacy && view.Page != LobbyPage.Friends) return false;
        if (view.Page == LobbyPage.Friends && !view.DeckSelected &&
            (action.Intent == LobbyIntent.Invite || action.Intent == LobbyIntent.Accept)) return false;
        switch (action.Intent)
        {
            case LobbyIntent.JoinQueue: return view.Page == LobbyPage.Friends && view.CanQueue &&
                view.DeckSelected && view.SelectedBy != Guid.Empty && view.Invitation.Length == 0;
            case LobbyIntent.ChangeFormat: return GameFormats.CanChange(view, action.Index);
            case LobbyIntent.Refresh: return view.Invitation.Length == 0;
            case LobbyIntent.Invite: return view.Invitation.Length == 0 && action.Index >= 0 && action.Index < view.Targets.Length;
            case LobbyIntent.Accept: return view.Incoming && view.Invitation.Length != 0;
            case LobbyIntent.Decline: return view.Invitation.Length != 0;
            case LobbyIntent.UseDeck: return view.CanUseDeck && action.Code.Length is >= 8 and <= 1024 &&
                action.Code.StartsWith("AAE", StringComparison.Ordinal) &&
                action.Code.All(ch => ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '+' or '/' or '=');
            default: return false;
        }
    }

    public static void SendLobby(string directory, LobbyFrame view, LobbyIntent intent, int index = -1, string code = "")
    {
        var action = new LobbyInput(view.Nonce, intent, index, code);
        if (!AcceptsLobby(view, action)) throw new InvalidDataException("stale_lobby_selection");
        Write(directory, LobbyRequest, w =>
        {
            w.Write(LobbyRequestSchema);
            w.Write(action.Nonce.ToByteArray());
            w.Write((byte)action.Intent);
            w.Write(action.Index);
            Text(w, action.Code);
        });
    }

    public static LobbyInput ReadLobbyInput(string directory) => Read(directory, LobbyRequest, LobbyRequestSchema,
        r => new LobbyInput(new Guid(r.ReadBytes(16)), (LobbyIntent)r.ReadByte(), r.ReadInt32(), Text(r)));
}
