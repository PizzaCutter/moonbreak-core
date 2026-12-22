#nullable enable
namespace Moonbreak.Core;

/// <summary>
/// The random stream for cosmetic variety: shake noise seeds and offsets, damage-number scatter, idle
/// fidgets. Never use it for anything that changes the game's outcome.
///
/// Why a separate stream: games seed the global RNG (<c>GD.Seed</c>, <c>GD.Randf</c>) so a test or a replay
/// reproduces every roll. A shake or a sound drawing from that same stream would shift every later roll by
/// how many of them happened to play, so a seeded scenario would diverge on presentation settings. Drawing
/// cosmetics from here leaves the gameplay stream untouched. Randomized per process; not seedable on purpose.
///
/// Backed by .NET's <see cref="System.Random.Shared"/> (thread-safe), not a Godot
/// <c>RandomNumberGenerator</c>: a Godot object held in a static outlives the scene tree and makes the
/// engine report leaked instances at exit. Code whose API takes a <c>RandomNumberGenerator</c> keeps its
/// own instance (owned by a node) instead.
/// </summary>
public static class CosmeticRandom
{
    /// <summary>Uniform in [0, 1).</summary>
    public static float Randf() => System.Random.Shared.NextSingle();

    /// <summary>Uniform in [<paramref name="from"/>, <paramref name="to"/>).</summary>
    public static float RandfRange(float from, float to) => from + (System.Random.Shared.NextSingle() * (to - from));

    /// <summary>Uniform in [<paramref name="from"/>, <paramref name="to"/>], both inclusive.</summary>
    public static int RandiRange(int from, int to) => (int)System.Random.Shared.NextInt64(from, (long)to + 1);

    /// <summary>A full-range 32-bit value (a noise seed).</summary>
    public static uint Randi() => (uint)System.Random.Shared.NextInt64(0, 1L << 32);
}
