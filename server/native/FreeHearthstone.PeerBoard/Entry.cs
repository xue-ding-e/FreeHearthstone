using HarmonyLib;
using SoloStone.NativePlatform;
using SoloStone.Server.Core;

namespace FreeHearthstone.PeerBoard;

public static class Entry
{
    // The bridge is loaded only by a player who explicitly selects the host role.
    public static (IBoardFactory Factory, byte[] PublicKey) Open()
    {
        HeadlessHooks.Install(new Harmony("freehearthstone.peer.projection"));
        var factory=new NativeBoardFactory();
        return (factory,factory.PublicKey);
    }
}
