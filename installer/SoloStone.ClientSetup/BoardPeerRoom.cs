#if QUICK_PLAY
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SoloStone.Diagnostics;

namespace SoloStone.ClientSetup;

internal sealed partial class BoardSetupForm
{
    // The room and the linked seat have independent lifetimes. This handle belongs only to
    // the verified copy we spawned for this endpoint, never a process found by name.
    private Process? peerRoom;
    private StreamWriter? roomInput;
    private string? roomAddress, roomNickname;
    private bool openingRoom, teamRoom;
    private bool RoomAlive => peerRoom is { HasExited: false };

    private void ReleaseRoom(bool close)
    {
        if (close) WriteLine(roomInput, "close");
        try { roomInput?.Dispose(); } catch (IOException) { }
        roomInput = null;
        peerRoom?.Dispose();
        peerRoom = null;
        roomAddress = roomNickname = guestInvite = null;
        teamRoom = false;
    }

    private static bool IsCapability(string s) => s.Length == 200 && s.StartsWith("FH1.", StringComparison.Ordinal)
        && s.Skip(4).All(c => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_');

    private async Task ConnectHost(string name,bool teams)
    {
        if (openingRoom || linkedPlayer == null || linkedInfo == null || boundGame == null || playerChannel == null ||
            boundGame.Ended.IsCancellationRequested || profiles.Selected.Mode != "host") return;
        var helper = linkedPlayer;
        var game = boundGame;
        var address = profiles.Selected.Address;
        var ended = game.Ended;
        openingRoom = true;
        waitingLogin = false;
        try
        {
            if (address != roomAddress || !RoomAlive)
            {
                ReleaseRoom(true);
                var info = PlayerCommand(linkedInfo.FileName, game);
                teamRoom=teams;
                info.Arguments = (teams?"--peer-team-room ":"--peer-room ") + address;
                Pipes(info);
                var process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.ErrorDataReceived += (_, _) => { };
                process.Exited += (_, _) => Dispatch(() =>
                {
                    if (peerRoom != process) return;
                    ReleaseRoom(false);
                    ArenaSend("peer-ready", "0");
                });
                try { if (!process.Start()) throw new IOException(); }
                catch { process.Dispose(); throw; }
                peerRoom = process;
                roomAddress = address;
                roomInput = InputOf(process);
                process.BeginErrorReadLine();
            }
            var room = peerRoom!;
            roomInput!.WriteLine("bind\t" + game.Run.ToString("D") + "\t" + game.Birth.ToString(CultureInfo.InvariantCulture));
            var read = room.StandardOutput.ReadLineAsync();
            if (await Task.WhenAny(read, Task.Delay(45000)) != read) throw new TimeoutException();
            var fields = (await read ?? "").Split('\t');
            if (peerRoom != room || fields.Length != 3 || fields[0] != "ready" ||
                !IsCapability(fields[1]) || !IsCapability(fields[2]) || fields[1] == fields[2])
                throw new InvalidDataException();
            if (ended.IsCancellationRequested || boundGame != game || linkedPlayer != helper) return;
            roomNickname = name;
            guestInvite = fields[2];
            // Send the host capability only through the linked player's private stdin.
            WriteLine(playerChannel, "connect\t" + name + "\t" + fields[1]);
            ArenaSend("peer-ready", "1");
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (ended.IsCancellationRequested || linkedPlayer != helper) return;
            ReleaseRoom(true);
            WriteLine(playerChannel, "cancel");
            ArenaSend("info", "主机房间未能启动。请确认本机 IP 和端口可用，再选择重新连接。");
        }
        finally { openingRoom = false; }
    }
}
#endif
