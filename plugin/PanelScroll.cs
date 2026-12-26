using System;

// Browsing a list never changes the selected item. Only explicit keyboard
// navigation requests that it be brought into view, once, after the next layout.
internal sealed class PanelScroll
{
    private float content, view, grab;
    private int reveal = -1;
    private bool alignTop;
    internal float Position { get; private set; }
    internal float Thumb { get; private set; }
    internal float Offset => TrackerSizing.ThumbOffset(Position, content, view, Thumb);
    internal bool Overflow => content > view && view > 0;
    internal bool Dragging { get; private set; }

    internal void Reset(int row = -1)
    {
        Position = 0;
        Dragging = false;
        reveal = row;
        alignTop = false;
    }

    internal void Reveal(int row, bool atTop = false) { reveal = row; alignTop = atTop; }

    internal void Layout(float height, float visible, float minimum, float rowHeight = 0)
    {
        content = height;
        view = visible;
        Thumb = TrackerSizing.ThumbLength(content, view, Math.Min(view * .8f, minimum));
        if (!Overflow) Dragging = false;
        if (reveal >= 0 && rowHeight > 0)
        {
            float top = reveal * rowHeight;
            if (alignTop || top < Position) Position = top;
            else if (top + rowHeight > Position + view) Position = top + rowHeight - view;
            reveal = -1;
        }
        Position = TrackerSizing.ClampScroll(Position, content, view);
    }

    internal void Wheel(float pixels) => Position = TrackerSizing.ClampScroll(Position + pixels, content, view);

    internal void Press(float y)
    {
        if (!Overflow) return;
        float delta = y - Offset;
        grab = delta >= 0 && delta <= Thumb ? delta : Thumb * .5f;
        Dragging = true;
        Drag(y);
    }

    internal void Drag(float y)
    {
        if (Dragging) Position = TrackerSizing.ScrollAtThumbOffset(y - grab, content, view, Thumb);
    }

    internal void Release() => Dragging = false;
}
