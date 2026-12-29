using System.Numerics;
using SmartEngine.Core.Spatial3D;

namespace SampleReal.Core;

/// <summary>The land around the station, from the sea floor to the hills. The track runs along X; the sea lies towards -Z.</summary>
public sealed class Ground : ITerrain
{
    public const float SeaLevel = -3.2f, Yard = 0.55f, TrackBed = -0.12f, SeaWall = -9.3f;

    public static readonly Ground Instance = new();

    /// <summary>z of the water's edge.</summary>
    public static float Shore(float x) =>
        -20.5f - 300 * Smooth(-130, -420, x) - 90 * Smooth(230, 520, x) - 14 * Smooth(520, 700, x) + 1.6f * MathF.Sin(x * 0.045f) + 0.7f * MathF.Sin(x * 0.17f + 1);

    public float Height(float x, float z)
    {
        float inland = z - Shore(x);
        // Beach and sea floor.
        float beach = inland < 0 ? MathF.Max(SeaLevel + inland * 0.10f, -16) : SeaLevel + 1.25f * Smooth(-1, 13, inland) + 0.12f * Noise(x * 0.35f, z * 0.35f) * Smooth(1, 5, inland);
        if (z < -650) return MathF.Max(beach, Islands(x, z));
        if (inland < 0) return beach;

        // Between sea wall and hills: bank, track, yard, road.
        float land = z < -4.6f ? Lerp(0.12f, TrackBed - 0.1f, Smooth(-6.5f, -4.6f, z)) + 0.07f * Noise(x * 0.5f, z * 0.5f)
            : z < 0.2f ? TrackBed
            : Lerp(TrackBed, Yard, Smooth(0.2f, 3.5f, z)) + 0.04f * Noise(x * 0.4f, z * 0.4f) * Smooth(4.3f, 5, z) * (1 - Smooth(8.5f, 10, z));
        // Ramp from the end of the platform down to the crossing.
        if (x > 32 && z < 6)
        {
            float ramp = x < 40 ? Lerp(1, 0.12f, (x - 32) / 8) : 0.12f;
            float inside = Smooth(5.0f, 4.2f, z) * Smooth(-0.6f, 0.0f, z) * (1 - Smooth(45, 47, x));
            land = Lerp(land, ramp, inside);
        }
        if (x > 40 && x < 44.4f && z is > -9.8f and < 0.3f) land = MathF.Max(land, 0.06f); // crossing and path to the beach
        float hills = Smooth(17, 150, z) * (34 + 26 * Noise(x * 0.006f + 3, z * 0.006f)) + Smooth(150, 700, z) * 150 * (0.75f + 0.5f * Noise(x * 0.0021f, z * 0.0021f + 5));
        hills += Smooth(16.5f, 30, z) * (2.2f + 2.6f * Noise(x * 0.04f, z * 0.05f));
        // The capes on both sides, between track and sea.
        hills += Smooth(-14, -80, z) * Smooth(10, 75, inland) * (44 + 52 * Noise(x * 0.0085f, z * 0.0085f) + 10 * Noise(x * 0.03f, z * 0.03f)) * MathF.Max(Smooth(-140, -330, x), 0.55f * Smooth(260, 420, x));
        land += hills;

        // Down to the beach: behind the wall where there is one, over rocks elsewhere.
        bool wall = x is > -110 and < 170;
        float edge = wall ? Smooth(SeaWall - 0.25f, SeaWall + 0.2f, z) : Smooth(6, 16, inland);
        if (x is > 40.2f and < 43.8f) edge = Smooth(-14.6f, -9.2f, z); // slope through the gap in the wall
        return Lerp(beach, land, edge);
    }

    /// <summary>Two islands off the coast.</summary>
    private static float Islands(float x, float z)
    {
        float height = -16;
        foreach (var (cx, cz, wide, high) in new[] { (330f, -1250f, 330f, 105f), (-60f, -1500f, 190f, 52f), (610f, -1420f, 240f, 70f) })
        {
            float dx = (x - cx) / wide, dz = (z - cz) / (wide * 0.6f), far = MathF.Sqrt(dx * dx + dz * dz);
            height = MathF.Max(height, (1 - far) * high * (1.25f + 0.55f * Noise(x * 0.012f, z * 0.012f)) + SeaLevel - 8 * far);
        }
        return height;
    }

    public static float Smooth(float from, float to, float v)
    {
        float t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Four octaves of value noise, about -1..1.</summary>
    public static float Noise(float x, float y)
    {
        float sum = 0, amp = 0.55f;
        for (int i = 0; i < 4; i++, amp *= 0.5f, x = x * 2.03f + 17.1f, y = y * 2.03f + 9.7f)
        {
            float fx = MathF.Floor(x), fy = MathF.Floor(y), u = x - fx, v = y - fy;
            int ix = (int)fx, iy = (int)fy;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            sum += amp * (Lerp(Lerp(Hash(ix, iy), Hash(ix + 1, iy), u), Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), u), v) * 2 - 1);
        }
        return sum;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / 4294967295f;
        }
    }
}
