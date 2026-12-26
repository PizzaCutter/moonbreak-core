#nullable enable
using System;
using System.Globalization;
using Godot;

namespace Moonbreak.Core;

/// <summary>Colours, sizes and number formats the parts of the <see cref="TimelineWindow"/> share.</summary>
internal static class TimelineStyle
{
    public const int FontSize = 13;
    public const float RowHeight = 20f;

    public static readonly Color Background = new("#1b1d23");
    public static readonly Color RowAlternate = new("#20232a");
    public static readonly Color Header = new("#2a2e37");
    public static readonly Color GridLine = new("#333843");
    public static readonly Color Text = new("#d7dae0");
    public static readonly Color TextDim = new("#8b92a1");
    public static readonly Color Selection = new("#3d5378");
    public static readonly Color Input = new("#c9b3ff");
    public static readonly Color Warning = new("#f0b04a");
    public static readonly Color Dropped = new("#ee5d5d");

    private static readonly Color[] ChannelColors =
    {
        new("#56b6c2"),
        new("#8cc570"),
        new("#d58fd0"),
        new("#6f9ff0"),
        new("#d9a072"),
    };

    public static Font Font => ThemeDB.FallbackFont;

    public static Color ColorOf(TimelineEntry entry, int channelIndex)
    {
        return entry.Status switch
        {
            TimelineStatus.Dropped => Dropped,
            TimelineStatus.Warning => Warning,
            _ => ColorOfChannel(entry.Channel, channelIndex),
        };
    }

    public static Color ColorOfChannel(string channel, int channelIndex)
    {
        if (channel == Timeline.InputChannel)
        {
            return Input;
        }
        return ChannelColors[Math.Max(0, channelIndex) % ChannelColors.Length];
    }

    /// <summary>Time since the start of the game: "12.41", "3:05.20", "1:02:03.00".</summary>
    public static string FormatTime(double seconds, string secondsFormat = "00.00")
    {
        double clamped = Math.Max(0.0, seconds);
        int minutes = (int)(clamped / 60.0);
        string rest = (clamped - minutes * 60.0).ToString(secondsFormat, CultureInfo.InvariantCulture);
        if (minutes < 60)
        {
            return $"{minutes}:{rest}";
        }
        return $"{minutes / 60}:{minutes % 60:00}:{rest}";
    }

    /// <summary>One line of text, vertically centred in a row and cut off at <paramref name="width"/>.</summary>
    public static void DrawText(CanvasItem canvas, string text, Vector2 rowTopLeft, float width, Color color, float rowHeight = RowHeight)
    {
        if (width <= 1f)
        {
            return;
        }
        float textHeight = Font.GetAscent(FontSize) + Font.GetDescent(FontSize);
        float baseline = rowTopLeft.Y + (rowHeight - textHeight) / 2f + Font.GetAscent(FontSize);
        TextServer.JustificationFlag noJustify = TextServer.JustificationFlag.None;
        canvas.DrawString(Font, new Vector2(rowTopLeft.X, baseline), text, HorizontalAlignment.Left, width, FontSize, color, noJustify);
    }
}
