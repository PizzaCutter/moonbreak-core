#nullable enable
using System;
using System.Collections.Generic;
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// A running history of what the game did, for debugging: sounds, effects, animation triggers, input. Any system
/// records to its own channel; <see cref="TimelineWindow"/> shows them on one time axis. Only the last
/// <see cref="Capacity"/> entries are kept, so it can record all the time and be looked at after something went wrong.
///
/// Recording is off until <see cref="TimelineHost.Ensure"/> turns it on, which only happens in a running debug build.
/// Check <see cref="bRecording"/> first so a release build does no work:
/// <code>
/// if (Timeline.bRecording)
/// {
///     Timeline.Add("vfx", "explosion").Lasting(0.8).Detail("Scale", "1.5");
/// }
/// </code>
/// Main thread only.
/// </summary>
public static class Timeline
{
    /// <summary>Channel of the mouse, key and gamepad presses <see cref="TimelineHost"/> records.</summary>
    public const string InputChannel = "input";

    public static bool bRecording { get; internal set; }

    /// <summary>How many entries are kept before the oldest is forgotten.</summary>
    public static int Capacity { get; set; } = 4000;

    /// <summary>Oldest first.</summary>
    public static IReadOnlyList<TimelineEntry> Entries => _entries;

    /// <summary>Entries recorded since the start, including forgotten ones.</summary>
    public static long TotalRecorded { get; private set; }

    private static readonly List<TimelineEntry> _entries = new();

    /// <summary>Records something that happens now; it is instant until <see cref="TimelineEntry.Lasting"/> says otherwise.
    /// <paramref name="bWithCaller"/> also stores which game code asked for it.</summary>
    public static TimelineEntry Add(string channel, string name, bool bWithCaller = true)
    {
        TimelineEntry entry = new(channel, name, RealTime.Seconds, Engine.GetProcessFrames());
        if (!bRecording)
        {
            return entry;
        }
        if (bWithCaller)
        {
            TimelineCaller.Fill(entry);
        }
        _entries.Add(entry);
        TotalRecorded++;
        if (_entries.Count > Math.Max(1, Capacity))
        {
            ForgetOldest();
        }
        return entry;
    }

    public static void Clear()
    {
        // What is still going on stays: music that started an hour ago is still playing.
        _entries.RemoveAll(entry => !entry.IsOpen);
    }

    private static void ForgetOldest()
    {
        int index = _entries.FindIndex(entry => !entry.IsOpen);
        _entries.RemoveAt(Math.Max(0, index));
    }
}
