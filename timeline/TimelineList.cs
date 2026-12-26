#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// The rows under the lanes of the <see cref="TimelineWindow"/>: the same entries as text, oldest at the top. Draws only
/// the rows in view, so thousands of entries cost nothing. Up and Down step through them.
/// </summary>
internal partial class TimelineList : Control
{
    private const float TimeWidth = 76f;
    private const float NameWidth = 150f;
    private const float CallerWidth = 185f;
    private const float Gap = 8f;
    private const int WheelRows = 3;

    public event Action<TimelineEntry>? EntryPicked;

    private readonly VScrollBar _scroll = new();
    private IReadOnlyList<TimelineEntry> _entries = Array.Empty<TimelineEntry>();
    private IReadOnlyList<string> _channels = Array.Empty<string>();
    private TimelineEntry? _selected;

    public TimelineList()
    {
        ClipContents = true;
        FocusMode = FocusModeEnum.Click;
        AddChild(_scroll);
        _scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
        _scroll.Step = 1.0;
        _scroll.ValueChanged += _ => QueueRedraw();
    }

    private double VisibleRows => Math.Max(1.0, Size.Y / TimelineStyle.RowHeight);

    public void Show(IReadOnlyList<TimelineEntry> entries, IReadOnlyList<string> channels, TimelineEntry? selected, bool bToNewest)
    {
        _entries = entries;
        _channels = channels;
        _selected = selected;
        _scroll.MaxValue = entries.Count;
        _scroll.Page = Math.Min(VisibleRows, entries.Count);
        if (bToNewest)
        {
            _scroll.Value = entries.Count;
        }
        QueueRedraw();
    }

    /// <summary>Scrolls so <paramref name="entry"/> is visible, if it isn't.</summary>
    public void Reveal(TimelineEntry entry)
    {
        int row = IndexOf(entry);
        if (row < 0)
        {
            return;
        }
        double lastFullTop = row - Math.Floor(VisibleRows) + 1.0;
        if (row < _scroll.Value)
        {
            _scroll.Value = row;
        }
        else if (lastFullTop > _scroll.Value)
        {
            _scroll.Value = lastFullTop;
        }
    }

    private int IndexOf(TimelineEntry? entry)
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] == entry)
            {
                return i;
            }
        }
        return -1;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), TimelineStyle.Background);
        int first = (int)_scroll.Value;
        int last = Math.Min(_entries.Count, first + (int)Math.Ceiling(VisibleRows));
        for (int row = first; row < last; row++)
        {
            DrawRow(_entries[row], row, (row - first) * TimelineStyle.RowHeight);
        }
    }

    private void DrawRow(TimelineEntry entry, int row, float top)
    {
        float width = Size.X - _scroll.Size.X;
        Rect2 background = new(0f, top, width, TimelineStyle.RowHeight);
        if (entry == _selected)
        {
            DrawRect(background, TimelineStyle.Selection);
        }
        else if (row % 2 == 1)
        {
            DrawRect(background, TimelineStyle.RowAlternate);
        }

        bool bProblem = entry.Status != TimelineStatus.Ok;
        Color color = TimelineStyle.ColorOf(entry, ChannelIndex(entry.Channel));
        float x = Gap;
        TimelineStyle.DrawText(this, TimelineStyle.FormatTime(entry.Start), new Vector2(x, top), TimeWidth, TimelineStyle.TextDim);
        x += TimeWidth + Gap;
        TimelineStyle.DrawText(this, entry.Name, new Vector2(x, top), NameWidth, color);
        x += NameWidth + Gap;
        float callerX = Math.Max(x, width - CallerWidth - Gap);
        string note = entry.Status == TimelineStatus.Dropped ? $"DROPPED  {entry.Note}" : entry.Note;
        Color noteColor = bProblem ? color : TimelineStyle.Text;
        TimelineStyle.DrawText(this, note, new Vector2(x, top), callerX - x - Gap, noteColor);
        TimelineStyle.DrawText(this, entry.Caller, new Vector2(callerX, top), CallerWidth, TimelineStyle.TextDim);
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

    public override void _GuiInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }:
                _scroll.Value -= WheelRows;
                AcceptEvent();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }:
                _scroll.Value += WheelRows;
                AcceptEvent();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                Pick((int)_scroll.Value + (int)(click.Position.Y / TimelineStyle.RowHeight));
                AcceptEvent();
                break;
            case InputEventKey { Pressed: true, Keycode: Key.Up }:
                Step(-1);
                AcceptEvent();
                break;
            case InputEventKey { Pressed: true, Keycode: Key.Down }:
                Step(1);
                AcceptEvent();
                break;
        }
    }

    private void Step(int direction)
    {
        int current = IndexOf(_selected);
        if (current < 0)
        {
            Pick(_entries.Count - 1);
            return;
        }
        Pick(current + direction);
    }

    private void Pick(int row)
    {
        if (row >= 0 && row < _entries.Count)
        {
            EntryPicked?.Invoke(_entries[row]);
        }
    }
}
