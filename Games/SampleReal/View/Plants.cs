using Godot;
using SampleReal.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;

namespace SampleReal.View;

/// <summary>Grass, flowers, trees, and loose stones: everything there is a lot of.</summary>
internal static class Plants
{
    public static void Add(Node root, Surfaces surfaces)
    {
        float H(float x, float z) => Ground.Instance.Height(x, z);
        bool Meadow(float x, float z)
        {
            if (z is > -3.9f and < 4.4f && x < 47 || z is > 9.6f and < 14.3f) return false;
            if (z < Ground.SeaWall + 0.45f && x is > -110 and < 170) return false;
            if (x is > 39.7f and < 44.7f && z < 5 || x is > 30 and < 47 && z is > -0.5f and < 5) return false;
            if (x is > -11.4f and < -4.2f && z is > 4 and < 9.9f) return false;
            return Land.Weights(new Vector3(x, H(x, z), z), 1).R > 0.45f;
        }
        Func<float, float, Rng, Transform3D?> Grow(float small, float large, float tilt = 0.2f) => (x, z, r) =>
            Meadow(x, z) ? Scatter.Stand(new Vector3(x, H(x, z), z), Mathf.Lerp(small, large, (float)r.NextDouble()) * (1 + 0.45f * Ground.Noise(x * 0.3f, z * 0.3f)), r, tilt) : null;

        var near = new[] { new Rect2(-42, -9, 100, 5.2f), new Rect2(-42, 4.4f, 100, 5.2f), new Rect2(-42, 14.3f, 100, 7) };
        ulong seed = 1;
        foreach (var area in near)
        {
            root.AddMany("res://models/grass_a.glb", surfaces, Scatter.Places(area, 40, seed++, Grow(0.7f, 1.2f)), new ScatterOptions { To = 30, Chunk = 6, Shadows = false });
            root.AddMany("res://models/grass_b.glb", surfaces, Scatter.Places(area, 13, seed++, Grow(0.7f, 1.35f)), new ScatterOptions { To = 38, Chunk = 6 });
            root.AddMany("res://models/weed.glb", surfaces, Scatter.Places(area, 1.6f, seed++, Grow(0.6f, 1.3f)), new ScatterOptions { To = 45, Chunk = 12 });
            root.AddMany("res://models/flowers.glb", surfaces, Scatter.Places(area, 2.2f, seed++, (x, z, r) => Ground.Noise(x * 0.22f + 40, z * 0.22f) > 0.12f ? Grow(0.8f, 1.2f)(x, z, r) : null), new ScatterOptions { To = 40, Chunk = 12 });
            root.AddMany("res://models/grass_far.glb", surfaces, Scatter.Places(area, 9, seed++, Grow(0.9f, 1.5f)), new ScatterOptions { From = 26, To = 95, Chunk = 12, Shadows = false });
        }
        // Weeds in the joints of the platform and along its fence.
        root.AddMany("res://models/grass_a.glb", surfaces, Scatter.Places(new Rect2(-31, 3.9f, 62, 0.28f), 16, 77, (x, z, r) =>
            x is > -11.2f and < -2.2f || Ground.Noise(x * 0.8f, 3) < 0.05f ? null : Scatter.Stand(new Vector3(x, 0.99f, z), 0.45f + 0.5f * (float)r.NextDouble(), r, 0.3f)), new ScatterOptions { To = 30 });
        foreach (var name in new[] { "sunflower_a", "sunflower_b" })
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(-1.5f, 5.0f, 25, 1.7f), 1.15f, seed++, (x, z, r) =>
                new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(150 + 60 * ((float)r.NextDouble() - 0.5f))).Scaled(Vector3.One * (0.85f + 0.4f * (float)r.NextDouble())), new Vector3(x, H(x, z), z))), new ScatterOptions { Chunk = 9 });
        root.AddMany("res://models/bush.glb", surfaces, Scatter.Places(new Rect2(-60, 15.6f, 130, 5), 0.32f, seed++, Grow(0.8f, 1.9f, 0)), new ScatterOptions { Chunk = 20 });
        root.AddMany("res://models/bush.glb", surfaces, Scatter.Places(new Rect2(-42, 4.6f, 29, 4.4f), 0.16f, seed++, Grow(0.8f, 1.6f, 0)), new ScatterOptions { Chunk = 20 });

        // Loose stones of the track.
        foreach (var name in new[] { "chip_a", "chip_b", "chip_c" })
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(-22, -3.75f, 60, 3.7f), 150, seed++, (x, z, r) =>
            {
                float side = MathF.Abs(z - Station.TrackZ), size = 0.017f + 0.016f * (float)r.NextDouble();
                if (x > 39.5f || side is > 0.5f and < 0.64f) return null;
                float heap = side < 1.35f ? -0.085f : Mathf.Lerp(-0.085f, -0.12f, Mathf.Clamp((side - 1.35f) / 0.5f, 0, 1));
                return Scatter.Stand(new Vector3(x, heap + 0.03f * ((float)r.NextDouble() - 0.4f), z), size, r, 1.2f);
            }), new ScatterOptions { To = 24, Chunk = 5, Shadows = false });

        // Woods: whole trees close by, simple ones on the hills.
        Transform3D? Tree(float x, float z, Rng r, float low, float high) => new Vector2(x, z) is var p && Ground.Instance.Height(x, z) is var h && h > 1.0f
            ? Scatter.Stand(new Vector3(x, h, z), Mathf.Lerp(low, high, (float)r.NextDouble()), r, 0.06f) : null;
        var close = new Rect2(-75, 19, 165, 26);
        var woods = new ScatterOptions { Chunk = 30 };
        root.AddMany("res://models/tree_a.glb", surfaces, Scatter.Places(close, 0.017f, seed++, (x, z, r) => Tree(x, z, r, 0.8f, 1.2f)), woods);
        root.AddMany("res://models/tree_b.glb", surfaces, Scatter.Places(close, 0.017f, seed++, (x, z, r) => Tree(x, z, r, 0.8f, 1.2f)), woods);
        var far = new ScatterOptions { Chunk = 90, Shadows = false };
        root.AddMany("res://models/tree_far_a.glb", surfaces, Scatter.Places(new Rect2(-260, -1720, 1130, 760), 0.011f, seed++, (x, z, r) => H(x, z) > 3 ? Tree(x, z, r, 1.5f, 2.4f) : null), far);
        foreach (var name in new[] { "tree_far_a", "tree_far_b" })
        {
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(-420, 42, 860, 210), 0.016f, seed++, (x, z, r) => Tree(x, z, r, 0.9f, 1.5f)), far);
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(-520, -300, 400, 285), 0.016f, seed++, (x, z, r) => z - Ground.Shore(x) > 18 && z < -14 ? Tree(x, z, r, 0.9f, 1.4f) : null), far);
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(230, -110, 300, 95), 0.016f, seed++, (x, z, r) => z - Ground.Shore(x) > 18 && z < -14 ? Tree(x, z, r, 0.9f, 1.4f) : null), far);
        }
        foreach (var (x, z, size) in new[] { (27f, -7.4f, 0.85f), (-24f, -7.6f, 0.95f), (-33f, -7.2f, 0.75f), (52f, -6.5f, 1f), (57f, -7.2f, 0.8f), (-17f, 7.4f, 0.9f), (30f, 7.6f, 0.95f) })
            root.AddMany("res://models/pine.glb", surfaces, [new Transform3D(new Basis(Vector3.Up, x).Scaled(Vector3.One * size), new Vector3(x, H(x, z), z))]);
        foreach (var name in new[] { "rock_a", "rock_b" })
            root.AddMany($"res://models/{name}.glb", surfaces, Scatter.Places(new Rect2(-14, -22, 80, 11), 0.05f, seed++, (x, z, r) => x is > 38 and < 46 ? null
                : Scatter.Stand(new Vector3(x, H(x, z) + 0.02f, z), 0.25f + 0.9f * MathF.Pow((float)r.NextDouble(), 3), r, 0.6f)), new ScatterOptions { Chunk = 25 });
    }
}
