#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// The upper half of the <see cref="TimelineWindow"/>: time runs left to right, one lane per channel and name, input
/// presses as lines through all lanes. Wheel zooms around the mouse, dragging moves through time, the wheel over the
/// lane names (or with Shift) scrolls the lanes.
/// </summary>
internal partial class TimelineLanes : Control
{
    private const float NameWidth = 190f;
    private const float RulerHeight = 22f;
    private const float MinBarWidth = 4f;
    private const float ClickSlack = 5f;
    private const float DragThreshold = 4f;
    private const float ZoomStep = 1.25f;
    private const double MinSpan = 0.05;
    private const double MaxSpan = 3600.0;

    private static readonly double[] TickSteps = { 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 30, 60, 300, 600 };

    public event Action<TimelineEntry>? EntryPicked;

    /// <summary>The user moved through time by hand, so the view must stop following the game.</summary>
    public event Action? Scrubbed;

    /// <summary>Time at the right edge.</summary>
    public double ViewEnd { get; set; }

    /// <summary>Seconds between the left and the right edge.</summary>
    public double ViewSpan { get; private set; } = 10.0;

    private readonly List<string> _lanes = new();
    private readonly Dictionary<string, int> _laneIndex = new();
    private IReadOnlyList<TimelineEntry> _entries = Array.Empty<TimelineEntry>();
    private IReadOnlyList<string> _channels = Array.Empty<string>();
    private TimelineEntry? _selected;
    private float _scrollY;
    private bool _bPressed;
    private bool _bDragging;
    private float _pressX;

    public TimelineLanes()
    {
        ClipContents = true;
        FocusMode = FocusModeEnum.Click;
    }

    public void Show(IReadOnlyList<TimelineEntry> entries, IReadOnlyList<string> channels, TimelineEntry? selected)
    {
        _entries = entries;
        _channels = channels;
        _selected = selected;
        RebuildLanes();
        QueueRedraw();
    }

    /// <summary>Moves the view so <paramref name="entry"/> is visible, if it isn't.</summary>
    public void Reveal(TimelineEntry entry)
    {
        double viewStart = ViewEnd - ViewSpan;
        if (entry.Start < viewStart || entry.Start > ViewEnd)
        {
            ViewEnd = entry.Start + ViewSpan / 2.0;
        }
        if (_laneIndex.TryGetValue(LaneKey(entry), out int lane))
        {
            float top = lane * TimelineStyle.RowHeight;
            float visibleHeight = Size.Y - RulerHeight - TimelineStyle.RowHeight;
            _scrollY = Mathf.Clamp(_scrollY, top - visibleHeight, top);
        }
        QueueRedraw();
    }

    // --- Lanes ---

    private static string LaneKey(TimelineEntry entry) => entry.Channel + "\n" + entry.Name;

    // Grouped by channel, then in order of first appearance, so a lane doesn't jump around while the game runs.
    private void RebuildLanes()
    {
        _lanes.Clear();
        _laneIndex.Clear();
        foreach (string channel in _channels)
        {
            foreach (TimelineEntry entry in _entries)
            {
                if (entry.Channel != channel)
                {
                    continue;
                }
                if (_laneIndex.TryAdd(LaneKey(entry), _lanes.Count))
                {
                    _lanes.Add(LaneKey(entry));
                }
            }
        }
    }

    private float LaneTop(int lane) => RulerHeight + lane * TimelineStyle.RowHeight - _scrollY;

    private float MaxScroll => Math.Max(0f, _lanes.Count * TimelineStyle.RowHeight - (Size.Y - RulerHeight));

    // --- Time axis ---

    private float TrackWidth => Math.Max(1f, Size.X - NameWidth);

    private float XOf(double time)
    {
        double fraction = (time - (ViewEnd - ViewSpan)) / ViewSpan;
        return NameWidth + (float)(fraction * TrackWidth);
    }

    private double TimeAt(float x) => ViewEnd - ViewSpan + (x - NameWidth) / TrackWidth * ViewSpan;

    // --- Drawing ---

    public override void _Draw()
    {
        _scrollY = Mathf.Clamp(_scrollY, 0f, MaxScroll);
        DrawRect(new Rect2(Vector2.Zero, Size), TimelineStyle.Background);
        DrawLaneStripes();
        DrawTicks();
        DrawEntries();
        // Names and ruler go last: they cover bars that stick out of the track.
        DrawLaneNames();
        DrawRuler();
    }

    private void DrawLaneStripes()
    {
        for (int lane = 1; lane < _lanes.Count; lane += 2)
        {
            Rect2 stripe = new(0f, LaneTop(lane), Size.X, TimelineStyle.RowHeight);
            DrawRect(stripe, TimelineStyle.RowAlternate);
        }
    }

    private double TickStep()
    {
        const double minPixels = 70.0;
        foreach (double step in TickSteps)
        {
            if (step / ViewSpan * TrackWidth >= minPixels)
            {
                return step;
            }
        }
        return TickSteps[^1];
    }

    private void DrawTicks()
    {
        double step = TickStep();
        for (double time = FirstTick(step); time <= ViewEnd; time += step)
        {
            float x = XOf(time);
            DrawLine(new Vector2(x, RulerHeight), new Vector2(x, Size.Y), TimelineStyle.GridLine);
        }
    }

    private double FirstTick(double step) => Math.Max(0.0, Math.Ceiling((ViewEnd - ViewSpan) / step) * step);

    private void DrawEntries()
    {
        double now = RealTime.Seconds;
        double viewStart = ViewEnd - ViewSpan;
        foreach (TimelineEntry entry in _entries)
        {
            double end = Math.Min(entry.End, now);
            if (end < viewStart || entry.Start > ViewEnd)
            {
                continue;
            }
            if (entry.Channel == Timeline.InputChannel)
            {
                float x = XOf(entry.Start);
                Color faint = new(TimelineStyle.Input, 0.35f);
                DrawLine(new Vector2(x, RulerHeight), new Vector2(x, Size.Y), faint);
            }
            DrawEntry(entry, end);
        }
    }

    private void DrawEntry(TimelineEntry entry, double end)
    {
        Rect2 bar = BarOf(entry, end);
        int channelIndex = ChannelIndex(entry.Channel);
        Color color = TimelineStyle.ColorOf(entry, channelIndex);
        // The body is see-through so overlapping copies stay visible; the start edge is solid.
        DrawRect(bar, new Color(color, 0.45f));
        DrawRect(new Rect2(bar.Position, new Vector2(MinBarWidth, bar.Size.Y)), color);
        if (entry == _selected)
        {
            DrawRect(bar.Grow(1f), Colors.White, false, 1f);
        }
    }

    private Rect2 BarOf(TimelineEntry entry, double end)
    {
        const float margin = 3f;
        float x = Math.Max(XOf(entry.Start), NameWidth - MinBarWidth);
        float width = Math.Max(MinBarWidth, XOf(end) - x);
        float top = LaneTop(_laneIndex[LaneKey(entry)]) + margin;
        return new Rect2(x, top, width, TimelineStyle.RowHeight - 2f * margin);
    }

    private int ChannelIndex(string channel)
    {
        for (int i = 0; i < _channels.Count; i++)
        {
            if (_channels[i] == channel)
            {
                return i;
            }
        }
        return 0;
    }

    private void DrawLaneNames()
    {
        const float indent = 12f;
        DrawRect(new Rect2(0f, RulerHeight, NameWidth, Size.Y), TimelineStyle.Header);
        for (int lane = 0; lane < _lanes.Count; lane++)
        {
            float top = LaneTop(lane);
            if (top < 0f || top > Size.Y)
            {
                continue;
            }
            string[] parts = _lanes[lane].Split('\n', 2);
            Color channelColor = TimelineStyle.ColorOfChannel(parts[0], ChannelIndex(parts[0]));
            DrawRect(new Rect2(2f, top + 3f, 4f, TimelineStyle.RowHeight - 6f), channelColor);
            TimelineStyle.DrawText(this, parts[1], new Vector2(indent, top), NameWidth - indent - 4f, TimelineStyle.Text);
        }
    }

    private void DrawRuler()
    {
        DrawRect(new Rect2(0f, 0f, Size.X, RulerHeight), TimelineStyle.Header);
        double step = TickStep();
        string format = step < 0.1 ? "00.00" : step < 1.0 ? "00.0" : "00";
        for (double time = FirstTick(step); time <= ViewEnd; time += step)
        {
            float x = XOf(time);
            string label = TimelineStyle.FormatTime(time, format);
            TimelineStyle.DrawText(this, label, new Vector2(x + 3f, 0f), 80f, TimelineStyle.TextDim, RulerHeight);
        }
        DrawRect(new Rect2(0f, 0f, NameWidth, RulerHeight), TimelineStyle.Header);
    }

    // --- Input ---

    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true } wheel when WheelDirection(wheel) != 0:
                OnWheel(wheel, WheelDirection(wheel));
                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                OnLeftButton(button);
                AcceptEvent();
                break;
            case InputEventMouseMotion motion when _bPressed:
                OnDrag(motion);
                AcceptEvent();
                break;
        }
    }

    private static int WheelDirection(InputEventMouseButton button)
    {
        return button.ButtonIndex switch
        {
            MouseButton.WheelUp => -1,
            MouseButton.WheelDown => 1,
            _ => 0,
        };
    }

    private void OnWheel(InputEventMouseButton wheel, int direction)
    {
        if (wheel.ShiftPressed || wheel.Position.X < NameWidth)
        {
            _scrollY += direction * TimelineStyle.RowHeight * 2f;
            QueueRedraw();
            return;
        }
        double anchor = TimeAt(wheel.Position.X);
        double wanted = direction > 0 ? ViewSpan * ZoomStep : ViewSpan / ZoomStep;
        double span = Math.Clamp(wanted, MinSpan, MaxSpan);
        // Keep the time under the mouse where it is. While following, the window puts the right edge back at "now".
        ViewEnd = anchor + (ViewEnd - anchor) * (span / ViewSpan);
        ViewSpan = span;
        QueueRedraw();
    }

    private void OnLeftButton(InputEventMouseButton button)
    {
        if (button.Pressed)
        {
            _bPressed = true;
            _bDragging = false;
            _pressX = button.Position.X;
            return;
        }
        if (_bPressed && !_bDragging)
        {
            PickAt(button.Position);
        }
        _bPressed = false;
    }

    private void OnDrag(InputEventMouseMotion motion)
    {
        if (!_bDragging)
        {
            if (Math.Abs(motion.Position.X - _pressX) < DragThreshold)
            {
                return;
            }
            _bDragging = true;
            Scrubbed?.Invoke();
        }
        ViewEnd -= motion.Relative.X / TrackWidth * ViewSpan;
        QueueRedraw();
    }

    private void PickAt(Vector2 position)
    {
        if (position.X < NameWidth || position.Y < RulerHeight)
        {
            return;
        }
        double now = RealTime.Seconds;
        // Newest first: it is drawn on top.
        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            TimelineEntry entry = _entries[i];
            Rect2 bar = BarOf(entry, Math.Min(entry.End, now));
            if (bar.Grow(ClickSlack).HasPoint(position) && IsInLane(entry, position.Y))
            {
                EntryPicked?.Invoke(entry);
                return;
            }
        }
    }

    private bool IsInLane(TimelineEntry entry, float y)
    {
        float top = LaneTop(_laneIndex[LaneKey(entry)]);
        return y >= top && y < top + TimelineStyle.RowHeight;
    }
}
