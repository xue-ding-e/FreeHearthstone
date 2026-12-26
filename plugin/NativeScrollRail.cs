#if ENGINE_SOURCE
using UnityEngine;

internal static class NativeScrollRail
{
    internal static Rect Draw(Event current, Rect area, PanelScroll scroll, float line, bool interactive = true)
    {
        if (!scroll.Overflow) return area;
        float gutter = Mathf.Max(13f, line * .8f);
        var track = new Rect(area.xMax - gutter, area.y, gutter, area.height);
        bool over = interactive && track.Contains(current.mousePosition);
        float y = current.mousePosition.y - area.y;
        if (!interactive) scroll.Release();
        else if (current.type == EventType.ScrollWheel && area.Contains(current.mousePosition))
        {
            scroll.Wheel(current.delta.y * line * 1.4f);
            current.Use();
        }
        else if (current.type == EventType.MouseDown && current.button == 0 && over)
        {
            scroll.Press(y);
            current.Use();
        }
        else if (scroll.Dragging && current.type == EventType.MouseDrag)
        {
            scroll.Drag(y);
            current.Use();
        }
        else if (scroll.Dragging && (current.type == EventType.MouseUp || current.type == EventType.Ignore))
        {
            scroll.Release();
            if (current.type == EventType.MouseUp) current.Use();
        }
        bool active = over || scroll.Dragging;
        float width = gutter * (active ? .65f : .42f);
        var previous = GUI.color;
        try
        {
            GUI.color = new Color(.11f, .09f, .085f, 1f);
            GUI.DrawTexture(new Rect(track.x + gutter * .1f, track.y, gutter * .8f, area.height), Texture2D.whiteTexture);
            GUI.color = active ? new Color(1f, .87f, .57f) : new Color(.83f, .64f, .38f);
            GUI.DrawTexture(new Rect(track.x + (gutter - width) / 2, area.y + scroll.Offset, width, scroll.Thumb), Texture2D.whiteTexture);
        }
        finally { GUI.color = previous; }
        return new Rect(area.x, area.y, area.width - gutter, area.height);
    }
}
#endif
