#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SoloStone.MatchLink;
using UnityEngine;

internal static partial class NativeChallengeLobby
{
    private static Component eventClockLabel;
    private static string eventClockText;
    private static string EventCaption()
    {
        string time = frame.UntilUtcMs <= 0 ? "" : " · " +
            Math.Max(0,(frame.UntilUtcMs-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+999)/1000)+" 秒";
        return eventClockText = Short(frame.Deck,19)+time;
    }

    private static void UpdateEventClock()
    {
        if(eventClockLabel==null)return;
        string previous=eventClockText;
        string next=EventCaption();
        if(previous!=next)ProfileFormKit.SetText(eventClockLabel,NativePlayerPanel.Safe(next));
    }

    // The collection owns art, hover, zoom, class, mana and search. Only the visible
    // card IDs are used as a local filter. Selection and locking remain separate actions.
    private static void ShowCollectionPage(string directory)
    {
        try
        {
            var manager=CollectionManager.Get();
            if(manager==null || manager.GetEditedDeck()!=null || !ClientBridge.LinkedMenuIdle())return;
            var display=manager.GetCollectibleDisplay();
            var groups=AccessTools.Field(display.GetType(),"m_cardActors")?.GetValue(display) as List<CollectionCardActors>;
            var actors=AccessTools.Field(typeof(CollectionCardActors),"m_cardActors");
            string[] shown=(groups??new List<CollectionCardActors>())
                .SelectMany(group=>actors?.GetValue(group) as List<Actor>??new List<Actor>())
                .Where(actor=>actor!=null && actor.gameObject.activeInHierarchy &&
                    actor.GetComponentsInChildren<Renderer>().Any(r=>r.enabled && r.gameObject.activeInHierarchy && r.isVisible))
                .Select(actor=>actor.GetEntityDef()?.GetCardId()).Where(id=>!string.IsNullOrEmpty(id)).Distinct().Take(32).ToArray();
            if(shown.Length>0)
            {
                Send(directory,LobbyIntent.CollectionPage,-1,string.Join(",",shown));
                return;
            }
        }
        catch(Exception e) when(e is not OutOfMemoryException) { }
        hint="本页无可用卡牌，请翻页或使用赛事列表";
    }
}
#endif
