#nullable enable
using System;
using System.Collections.Generic;

namespace Moonbreak.Core;

/// <summary>How an entry turned out. Everything but <see cref="Ok"/> counts as a problem in the viewer's filter.</summary>
public enum TimelineStatus
{
    Ok,
    /// <summary>It happened, but not as asked for (a sound cut short, one on a muted bus).</summary>
    Warning,
    /// <summary>It was asked for and did not happen.</summary>
    Dropped,
}

/// <summary>
/// One thing that happened (or was refused) on the <see cref="Timeline"/>. The system that records it fills it in;
/// the viewer only knows these generic fields. Keep the reference to change it later (<see cref="Finish"/>).
/// </summary>
public sealed class TimelineEntry
{
    /// <summary><see cref="End"/> of something that is still going on.</summary>
    public const double Open = double.PositiveInfinity;

    /// <summary>Which system it comes from ("audio", "vfx"): one toggle in the viewer.</summary>
    public string Channel { get; }

    /// <summary>What it is. Entries with the same channel and name share one lane.</summary>
    public string Name { get; }

    /// <summary><see cref="RealTime.Seconds"/> at which it was recorded.</summary>
    public double Start { get; }

    /// <summary>When it ended or will end; equal to <see cref="Start"/> for something instant.</summary>
    public double End { get; private set; }

    /// <summary>Process frame it was recorded in.</summary>
    public ulong Frame { get; }

    public TimelineStatus Status { get; private set; }

    /// <summary>Short text for the list row: the reason of a problem, or the most telling value.</summary>
    public string Note { get; set; } = "";

    /// <summary>"File.cs:12" of the code that asked for it; empty when unknown.</summary>
    public string Caller { get; internal set; } = "";

    /// <summary>The game code on the call stack, innermost first, one frame per line.</summary>
    public string CallStack { get; internal set; } = "";

    /// <summary>Optional: does it again. The viewer shows a Replay button when set.</summary>
    public Action? Replay { get; set; }

    /// <summary>Label and value lines for the detail pane, in the order they were added.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Details => _details;

    public bool IsOpen => double.IsPositiveInfinity(End);

    private readonly List<KeyValuePair<string, string>> _details = new();

    internal TimelineEntry(string channel, string name, double start, ulong frame)
    {
        Channel = channel;
        Name = name;
        Start = start;
        End = start;
        Frame = frame;
    }

    /// <summary>Gives it a length in seconds; <see cref="Open"/> = until <see cref="Finish"/>.</summary>
    public TimelineEntry Lasting(double seconds)
    {
        End = Start + Math.Max(0.0, seconds);
        return this;
    }

    public TimelineEntry Detail(string label, string value)
    {
        _details.Add(new KeyValuePair<string, string>(label, value));
        return this;
    }

    /// <summary>Marks it as a problem, with the reason as its <see cref="Note"/>.</summary>
    public TimelineEntry Problem(TimelineStatus status, string reason)
    {
        Status = status;
        Note = reason;
        return this;
    }

    /// <summary>Ends it now, if it was still going on.</summary>
    public void Finish()
    {
        End = Math.Min(End, RealTime.Seconds);
    }
}
