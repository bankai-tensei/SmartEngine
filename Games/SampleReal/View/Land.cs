using Godot;
using SampleReal.Core;
using SmartEngine.Runtime;

namespace SampleReal.View;

/// <summary>Ground and sea.</summary>
internal static class Land
{
    public static void Add(Node root, Daylight daylight)
    {
        root.AddTerrain(Ground.Instance, new TerrainOptions
        {
            Near = new Rect2(-45, -24, 110, 44),
            Far = new Rect2(-900, -1750, 1900, 2650),
            Spacing = 0.4f,
            Layers = ["photo_turf", "photo_dirt", "photo_sand", "photo_ballast"],
            Tints = [new Color(0.54f, 0.72f, 0.5f), new Color(1.0f, 1.08f, 1.15f), new Color(1.22f, 1.58f, 1.72f), new Color(0.95f, 0.95f, 0.98f)],
            Weights = Weights,
            WetBelow = Ground.SeaLevel + 0.16f,
            Brightness = p => Woods(p) ? 0.45f : 1,
        });
        root.AddWater(new Vector2(5, -20), new WaterOptions { Level = Ground.SeaLevel, Waves = 0.3f, Direction = 170, Ground = Ground.Instance, Sky = daylight });
    }

    /// <summary>Where the distant trees stand so close that the ground is in their shade.</summary>
    private static bool Woods(Vector3 p) => p.Z > 44 || p.Z < -960 && p.Y > 3 || p.X is < -125 or > 235 && p.Z is < -16 and > -310 && p.Y > 1.5f;

    /// <summary>Grass, earth, sand, gravel.</summary>
    public static Color Weights(Vector3 p, float up)
    {
        float inland = p.Z - Ground.Shore(p.X), n = Ground.Noise(p.X * 0.35f, p.Z * 0.35f);
        if (p.Z is > -3.9f and < 0.4f && p.Y < 0.2f) return new Color(0, 0, 0, 1);
        bool path = p.X is > 39.8f and < 44.6f && p.Z < 5;
        if (p.Z < Ground.SeaWall + 0.1f && p.Y < 0.3f + n || path && p.Z < -9)
            return new Color(0, 0.15f * Ground.Smooth(9, 13, inland), 1, 0);
        if (path) return new Color(0.15f, 1, 0.3f, 0.25f);
        if (p.Z is > 9.7f and < 14.3f && MathF.Abs(p.X) < 400) return new Color(0, 0.2f, 0, 0.8f); // under the asphalt
        // Trodden earth in front of the station.
        float trodden = Ground.Smooth(5.5f, 2, MathF.Abs(p.X + 7.8f)) * Ground.Smooth(4, 7, p.Z) * Ground.Smooth(11, 9.4f, p.Z);
        float bare = Mathf.Clamp(trodden * 1.3f + Ground.Smooth(0.35f, 0.8f, n) * 0.7f + (Woods(p) ? 0 : Ground.Smooth(0.75f, 0.55f, up)), 0, 1);
        return new Color(1 - bare, bare, 0, 0);
    }
}
