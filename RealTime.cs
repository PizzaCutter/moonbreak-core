#nullable enable
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// Wall-clock time for things that must keep moving through a hit-stop (<c>Engine.TimeScale = 0</c>), slow
/// motion or a paused tree: shakes, fades, on-screen logs. The <c>delta</c> Godot passes to
/// <c>_Process</c> is scaled, so it stops exactly when a freeze-frame wants the shake to sell the impact.
/// </summary>
public static class RealTime
{
    /// <summary>Seconds since the engine started, unscaled (<see cref="Time.GetTicksUsec"/>).</summary>
    public static double Seconds => Time.GetTicksUsec() / 1_000_000.0;
}

/// <summary>
/// An unscaled per-frame delta: <see cref="Restart"/> when the thing starts running, <see cref="Next"/> once
/// per frame. Steps are clamped to <see cref="MaxStep"/> because a long editor breakpoint or a window drag
/// would otherwise integrate one giant step (a spring flies off).
/// </summary>
public sealed class RealTimeStep
{
    public const float DefaultMaxStep = 0.1f;

    private ulong _lastTicksUsec;

    /// <summary>Longest step <see cref="Next"/> returns, seconds.</summary>
    public float MaxStep = DefaultMaxStep;

    /// <summary>Starts timing from now (the next <see cref="Next"/> measures from here).</summary>
    public void Restart() => _lastTicksUsec = Time.GetTicksUsec();

    /// <summary>Real seconds since the last call (or <see cref="Restart"/>), at most <see cref="MaxStep"/>.</summary>
    public float Next()
    {
        ulong now = Time.GetTicksUsec();
        float dt = Mathf.Min((now - _lastTicksUsec) / 1_000_000f, MaxStep);
        _lastTicksUsec = now;
        return dt;
    }
}
