using System.Numerics;

namespace SmartEngine.Core;

/// <summary>Complete internal state of an <see cref="Rng"/>; saving and restoring it continues the same sequence.</summary>
public sealed record RngState(ulong S0, ulong S1, ulong S2, ulong S3);

/// <summary>
/// Seeded, savable random generator (xoshiro256**, seeded with SplitMix64). Same seed gives the same sequence on
/// every machine. System.Random is not used because its state cannot be saved.
/// </summary>
public sealed class Rng
{
    private ulong _s0, _s1, _s2, _s3;

    public Rng(ulong seed)
    {
        var x = seed;
        _s0 = SplitMix64(ref x);
        _s1 = SplitMix64(ref x);
        _s2 = SplitMix64(ref x);
        _s3 = SplitMix64(ref x);
    }

    public Rng(RngState state) => State = state;

    /// <summary>Get or set the full internal state.</summary>
    public RngState State
    {
        get => new(_s0, _s1, _s2, _s3);
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if ((value.S0 | value.S1 | value.S2 | value.S3) == 0)
                throw new ArgumentException("An all-zero xoshiro256** state is invalid.", nameof(value));
            (_s0, _s1, _s2, _s3) = (value.S0, value.S1, value.S2, value.S3);
        }
    }

    public ulong NextULong()
    {
        var result = BitOperations.RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = BitOperations.RotateLeft(_s3, 45);
        return result;
    }

    /// <summary>Uniform integer in [0, <paramref name="maxExclusive"/>), unbiased. Throws if maxExclusive &lt;= 0.</summary>
    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        return (int)NextUInt((uint)maxExclusive);
    }

    /// <summary>Uniform integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
    public int Range(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
            throw new ArgumentOutOfRangeException(nameof(maxExclusive), "maxExclusive must be greater than minInclusive.");
        return unchecked(minInclusive + (int)NextUInt((uint)(maxExclusive - minInclusive)));
    }

    /// <summary>Uniform double in [0, 1).</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Uniform float in [0, 1).</summary>
    public float NextFloat() => (NextULong() >> 40) * (1f / (1 << 24));

    /// <summary>True with probability <paramref name="p"/>.</summary>
    public bool Chance(double p) => NextDouble() < p;

    /// <summary>Derives an independent generator (e.g. for command sources) without disturbing this one more than
    /// one draw.</summary>
    public Rng Fork() => new(NextULong());

    // Lemire's nearly-divisionless method: unbiased uniform value in [0, range), range > 0.
    private uint NextUInt(uint range)
    {
        var m = (ulong)(uint)(NextULong() >> 32) * range;
        if ((uint)m < range)
        {
            var threshold = (0u - range) % range;
            while ((uint)m < threshold)
                m = (ulong)(uint)(NextULong() >> 32) * range;
        }
        return (uint)(m >> 32);
    }

    private static ulong SplitMix64(ref ulong x)
    {
        var z = x += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
