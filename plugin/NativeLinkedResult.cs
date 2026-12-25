#if ENGINE_SOURCE
using System;
using System.IO;
using SoloStone.MatchLink;
using UnityEngine;

internal static partial class ClientBridge
{
    private static bool linkedContinuePressed, linkedHomeOnly;
    internal static void LinkedBannerSeen()
    {
        if (!LinkedBoardActive || linkedResult == null) return;
        linkedResult.Banner(Time.realtimeSinceStartup);
        log?.LogInfo("LINK_RESULT banner");
    }

    private static void ContinueLinkedResult()
    {
        var flow = linkedResult;
        if (flow == null || !flow.Continue(Time.realtimeSinceStartup)) return;
        bool friends = !linkedHomeOnly;
        linkedHomeOnly = false;
        if (flow.Result != null)
        {
            try { SeatChannel.ReturnFromBoard(linkedDirectory, flow.Result.Stamp); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
            { log?.LogWarning("LINK_RESULT return retry " + e.GetType().Name); }
        }
        log?.LogInfo(friends ? "LINK_RESULT continue" : "LINK_RESULT home");
        NativeChallengeLobby.ResumeAfterMatch(friends);
        LeaveLinkedBoard(friends ? "正在返回好友约战…" : "本局已结束。按 F6 可再次约战。");
    }

    // The native banner is retained. This screen consumes only a compact, seat-bound outcome.
    // No ladder rewards, save edits, hidden cards or rank estimates pass through this view.
    private static void DrawLinkedResult()
    {
        var oldColor = GUI.color;
        bool enabled = GUI.enabled;
        try
        {
            GUI.enabled = Application.isFocused;
            var outcome = linkedResult.Result;
            int result = outcome?.Outcome ?? 0;
            Color accent = result > 0 ? new Color(1f,.81f,.43f) :
                result < 0 ? new Color(.76f,.82f,1f) : new Color(.24f,.89f,.84f);
            float unit = Mathf.Min(Screen.width / 38f, Screen.height / 26f);
            float x0 = (Screen.width - 26f * unit) * .5f, y0 = (Screen.height - 15.8f * unit) * .5f;
            Rect R(float x, float y, float w, float h) => new Rect(x0+x*unit,y0+y*unit,w*unit,h*unit);
            void Box(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); }
            Box(new Rect(0,0,Screen.width,Screen.height),new Color(0f,.01f,.04f,.52f));
            Box(R(-.04f,-.04f,26.08f,15.88f),new Color(.27f,.36f,.49f,.86f));
            Box(R(0,0,26,15.8f),new Color(.047f,.087f,.14f,.98f));
            Box(R(0,0,26,.09f),accent);
            Box(R(1.5f,7.4f,23,.025f),new Color(.20f,.26f,.35f));
            var style = new GUIStyle(GUI.skin.label) { wordWrap = false };
            style.normal.textColor = Color.white;
            void Label(Rect r, string label, float scale, Color c)
            {
                style.fontSize = Math.Max(11, (int)(unit*scale));
                GUI.color = c;
                var extent = style.CalcSize(new GUIContent(label));
                GUI.Label(new Rect(r.x + (r.width - extent.x) / 2, r.y + (r.height - extent.y) / 2,
                    extent.x + 2, extent.y + 2), label, style);
            }
            var secondary = new Color(.65f,.73f,.83f);
            Label(R(0,1,26,1.35f), "SOLOSTONE    /    好友对战", .66f, secondary);
            Label(R(0,2.55f,26,3.3f), outcome == null ? "对局结束" :
                result > 0 ? "胜 利" : result < 0 ? "失 败" : "平 局", 2.05f, accent);
            string reason = outcome?.Reason == 2 ? "认输结束" : outcome?.Reason == 3 ? "断线判定" : outcome?.Reason == 4 ? "超时判定" :
                outcome == null ? "结果正在同步，可返回大厅查询战绩" : "对局完成";
            Label(R(0,5.65f,26,1.35f),reason,.72f,secondary);
            var mode = linkedBoard.Format == 1 ? "狂野" : linkedBoard.Format == 2 ? "经典" : "标准";
            Label(R(0,8.05f,26,1.5f),mode + (outcome == null ? "" : "    ·    " + outcome.Turns + " 回合"),.91f,Color.white);
            Label(R(0,9.65f,26,1.35f),"游戏将保持运行",.65f,secondary);
            var button = new GUIStyle(GUI.skin.button) { fontSize = Math.Max(12,(int)(unit*.81f)) };
            GUI.color = Color.white;
            if (GUI.Button(R(2,11.85f,9.5f,2.2f),"返回主页", button))
            { linkedHomeOnly = true; linkedContinuePressed = true; }
            GUI.color = new Color(.42f,1f,.91f);
            if (GUI.Button(R(12.1f,11.85f,11.9f,2.2f),"继续约战   [空格]", button))
            { linkedHomeOnly = false; linkedContinuePressed = true; }
        }
        finally { GUI.color = oldColor; GUI.enabled = enabled; }
    }
}

internal static partial class NativeChallengeLobby
{
    private static bool resumeFriends, routingHome;
    private static float routeStarted, checkRoute;
    internal static void ResumeAfterMatch(bool friends)
    {
        resumeFriends = friends;
        routingHome = true;
        routeStarted = Time.realtimeSinceStartup;
        checkRoute = routeStarted + 2.5f;
    }

    private static bool TryResumeFriends()
    {
        if (!routingHome || ClientBridge.CurrentMatch != null || !SceneMgr.IsInitialized()) return false;
        var scene = SceneMgr.Get();
        float now = Time.realtimeSinceStartup;
        if (ClientBridge.HomeIdle())
        {
            routingHome = false;
            NativeProfileSelector.Log("LINK_RESULT hub-ready");
            return resumeFriends;
        }
        if (now - routeStarted > 30f) { routingHome = false; return false; }
        // Only repair a completed board still sitting in GAMEPLAY. Never navigate out of
        // another menu, a different game or an already pending transition.
        if (now >= checkRoute && scene.GetMode() == SceneMgr.Mode.GAMEPLAY && !scene.IsTransitionNowOrPending())
        {
            checkRoute = now + 4f;
            NativeUIProbe.LeaveStuckScene(SceneMgr.Mode.GAMEPLAY, SceneMgr.Mode.HUB);
        }
        return false;
    }
}
#endif
