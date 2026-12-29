using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime;

/// <summary>How things that are there by the thousand are drawn.</summary>
public sealed record ScatterOptions
{
    /// <summary>Drawn only between these distances from the camera, in metres. 0 = no limit.</summary>
    public float From { get; init; }
    public float To { get; init; }

    /// <summary>Metres over which they fade in and out.</summary>
    public float Fade { get; init; } = 8;

    /// <summary>Drawn or left out together. Small for small things close to the camera.</summary>
    public float Chunk { get; init; } = 12;

    public bool Shadows { get; init; } = true;
    public ulong Seed { get; init; } = 1;
}

/// <summary>Grass, stones, trees: one mesh at many places, in one draw call per chunk.</summary>
public static class Scatter
{
    /// <summary>Random places in an area (x, z). place(x, z, random) returns where and how one stands, or null for none there.</summary>
    public static List<Transform3D> Places(Rect2 area, float perSquareMetre, ulong seed, Func<float, float, Rng, Transform3D?> place)
    {
        var random = new Rng(seed);
        var list = new List<Transform3D>();
        for (long i = (long)(area.Area * perSquareMetre); i > 0; i--)
        {
            float x = area.Position.X + (float)random.NextDouble() * area.Size.X, z = area.Position.Y + (float)random.NextDouble() * area.Size.Y;
            if (place(x, z, random) is { } at) list.Add(at);
        }
        return list;
    }

    /// <summary>Upright at a place, turned and tilted at random.</summary>
    public static Transform3D Stand(Vector3 at, float size, Rng random, float tilt = 0)
    {
        var basis = new Basis(Vector3.Up, (float)random.NextDouble() * Mathf.Tau);
        if (tilt > 0) basis = new Basis(new Vector3((float)random.NextDouble() - 0.5f, 0, (float)random.NextDouble() - 0.5f).Normalized(), tilt * (float)random.NextDouble()) * basis;
        return new Transform3D(basis.Scaled(Vector3.One * size), at);
    }

    /// <summary>Puts a model from assets/models at all these places.</summary>
    public static Node3D AddMany(this Node parent, string model, Surfaces surfaces, IReadOnlyList<Transform3D> places, ScatterOptions? options = null)
    {
        var source = ViewKit.Load<PackedScene>(model).Instantiate<Node3D>();
        ViewKit.UseVertexColors(source);
        var root = parent.Add(new Node3D(), Path.GetFileNameWithoutExtension(model) + "s");
        void Visit(Node node, Transform3D at)
        {
            if (node is Node3D place && node != source) at *= place.Transform;
            if (node is MeshInstance3D { Mesh: { } mesh }) root.AddMany(surfaces.Apply(mesh), at == Transform3D.Identity ? places : places.Select(p => p * at).ToList(), options);
            foreach (var child in node.GetChildren()) Visit(child, at);
        }
        Visit(source, Transform3D.Identity);
        source.Free();
        return root;
    }

    public static void AddMany(this Node parent, Mesh mesh, IReadOnlyList<Transform3D> places, ScatterOptions? options = null)
    {
        var o = options ?? new ScatterOptions();
        foreach (var chunk in places.GroupBy(p => (Mathf.FloorToInt(p.Origin.X / o.Chunk), Mathf.FloorToInt(p.Origin.Z / o.Chunk))))
        {
            var list = chunk.ToList();
            // The distance limits count from the node, so it stands in the middle of its chunk.
            var middle = list.Aggregate(Vector3.Zero, (sum, p) => sum + p.Origin) / list.Count;
            var buffer = new float[list.Count * 12];
            for (int i = 0; i < list.Count; i++)
            {
                var (b, at) = (list[i].Basis, list[i].Origin - middle);
                for (int row = 0; row < 3; row++)
                {
                    buffer[i * 12 + row * 4] = b.X[row];
                    buffer[i * 12 + row * 4 + 1] = b.Y[row];
                    buffer[i * 12 + row * 4 + 2] = b.Z[row];
                    buffer[i * 12 + row * 4 + 3] = at[row];
                }
            }
            parent.Add(new MultiMeshInstance3D
            {
                Position = middle,
                Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = list.Count, Buffer = buffer },
                CastShadow = o.Shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                VisibilityRangeBegin = o.From,
                VisibilityRangeEnd = o.To,
                VisibilityRangeBeginMargin = o.From > 0 ? o.Fade : 0,
                VisibilityRangeEndMargin = o.To > 0 ? o.Fade : 0,
                VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self,
            });
        }
    }
}
