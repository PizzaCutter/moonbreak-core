#nullable enable
using Godot;

namespace Moonbreak.Core;

/// <summary>
/// The random stream for cosmetic variety: sound pitch / volume jitter and variant picks, shake noise
/// offsets, damage-number scatter. Never use it for anything that changes the game's outcome.
///
/// Why a separate stream: games seed the global RNG (<c>GD.Seed</c>, <c>GD.Randf</c>) so a test or a replay
/// reproduces every roll. A sound or a shake drawing from that same stream would shift every later roll by
/// how many sounds happened to play, so a seeded scenario would diverge on audio settings. Drawing cosmetics
/// from here leaves the gameplay stream untouched. Randomized once at startup; not seedable on purpose.
/// </summary>
public static class CosmeticRandom
{
    private static RandomNumberGenerator? _rng;

    /// <summary>The shared cosmetic generator (created and randomized on first use). Main thread only.</summary>
    public static RandomNumberGenerator Rng
    {
        get
        {
            if (_rng == null)
            {
                _rng = new RandomNumberGenerator();
                _rng.Randomize();
            }
            return _rng;
        }
    }

    /// <summary>Uniform in [0, 1].</summary>
    public static float Randf() => Rng.Randf();

    /// <summary>Uniform in [<paramref name="from"/>, <paramref name="to"/>].</summary>
    public static float RandfRange(float from, float to) => Rng.RandfRange(from, to);

    /// <summary>Uniform in [<paramref name="from"/>, <paramref name="to"/>], both inclusive.</summary>
    public static int RandiRange(int from, int to) => Rng.RandiRange(from, to);
}
