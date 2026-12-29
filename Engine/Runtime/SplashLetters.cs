using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>The letters of the engine's logo: outlines on a grid 10 high (x right, z down), and the solids made from them.
/// tools/make-logo.mjs reads the outlines from here too.</summary>
internal static class SplashLetters
{
    public sealed record Glyph(char Name, float Width, Vector2[][] Loops); // first loop is the outline, others are holes

    private static Vector2[] L(params float[] v) => Enumerable.Range(0, v.Length / 2).Select(i => new Vector2(v[i * 2], v[i * 2 + 1])).ToArray();

    private static readonly Glyph[] All =
    [
        new('S', 9, [L(1.8f,0, 9,0, 9,2.6f, 3,2.6f, 3,3.7f, 7.2f,3.7f, 9,5.5f, 9,8.2f, 7.2f,10, 0,10, 0,7.4f, 6,7.4f, 6,6.3f, 1.8f,6.3f, 0,4.5f, 0,1.8f)]),
        new('M', 11.4f, [L(0,0, 3.2f,0, 5.7f,3.6f, 8.2f,0, 11.4f,0, 11.4f,10, 8.4f,10, 8.4f,4.9f, 5.7f,8.6f, 3,4.9f, 3,10, 0,10)]),
        new('A', 10.6f, [L(3.5f,0, 7.1f,0, 10.6f,10, 7.4f,10, 6.8f,8.2f, 3.8f,8.2f, 3.2f,10, 0,10), L(5f,3.4f, 4.3f,5.9f, 6.3f,5.9f, 5.6f,3.4f)]),
        new('R', 9.4f, [L(0,0, 7.4f,0, 9.2f,1.8f, 9.2f,5, 7.7f,6.5f, 9.4f,10, 6,10, 4.4f,6.8f, 3,6.8f, 3,10, 0,10), L(3,2.6f, 3,4.3f, 6.2f,4.3f, 6.2f,2.6f)]),
        new('T', 9.4f, [L(0,0, 9.4f,0, 9.4f,2.6f, 6.2f,2.6f, 6.2f,10, 3.2f,10, 3.2f,2.6f, 0,2.6f)]),
        new('E', 8.4f, [L(1.8f,0, 8.4f,0, 8.4f,2.6f, 3,2.6f, 3,3.8f, 7.6f,3.8f, 7.6f,6.2f, 3,6.2f, 3,7.4f, 8.4f,7.4f, 8.4f,10, 1.8f,10, 0,8.2f, 0,1.8f)]),
        new('N', 9.6f, [L(0,0, 3.2f,0, 6.6f,5.2f, 6.6f,0, 9.6f,0, 9.6f,10, 6.4f,10, 3,4.8f, 3,10, 0,10)]),
        new('G', 9.4f, [L(1.8f,0, 9.4f,0, 9.4f,2.6f, 3,2.6f, 3,7.4f, 6.4f,7.4f, 6.4f,6.6f, 4.8f,6.6f, 4.8f,4.2f, 9.4f,4.2f, 9.4f,10, 1.8f,10, 0,8.2f, 0,1.8f)]),
        new('I', 3, [L(0,0, 3,0, 3,10, 0,10)]),
    ];

    public static Glyph Get(char c) => All.First(g => g.Name == c);

    /// <summary>Moves every edge of a loop inwards by <paramref name="d"/> (all loops turn so that the solid is on the right).</summary>
    private static Vector2[] Inset(Vector2[] p, float d, bool hole)
    {
        float sign = (Area(p) > 0 ? 1 : -1) * (hole ? -1 : 1);
        return p.Select((v, i) =>
        {
            Vector2 a = (v - p[(i + p.Length - 1) % p.Length]).Normalized(), b = (p[(i + 1) % p.Length] - v).Normalized();
            Vector2 na = new Vector2(-a.Y, a.X) * sign, nb = new Vector2(-b.Y, b.X) * sign;
            return v + (na + nb) * (d / (1 + na.Dot(nb)));
        }).ToArray();
    }

    private static float Area(Vector2[] p) => p.Select((v, i) => v.Cross(p[(i + 1) % p.Length])).Sum() / 2;

    /// <summary>A solid from y = -depth to y = height with a bevelled top edge.</summary>
    public static ArrayMesh Solid(Glyph g, float height, float depth, float bevel)
    {
        SurfaceTool face = new(), walls = new(), tool = walls;   // surface 0: the face with its bevel, 1: the walls
        face.Begin(Mesh.PrimitiveType.Triangles);
        walls.Begin(Mesh.PrimitiveType.Triangles);
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 towards)
        {
            var n = (b - a).Cross(c - a).Normalized();
            if (n.Dot(towards) < 0) (b, c, n) = (c, b, -n);
            tool.SetNormal(n);                       // Godot's front faces are clockwise
            tool.AddVertex(a); tool.AddVertex(c); tool.AddVertex(b);
        }
        var top = new List<Vector2[]>();
        for (int k = 0; k < g.Loops.Length; k++)
        {
            var p = g.Loops[k];
            var q = Inset(p, bevel, k > 0);
            float sign = (Area(p) > 0 ? 1 : -1) * (k > 0 ? -1 : 1);
            top.Add(q);
            for (int i = 0; i < p.Length; i++)
            {
                int j = (i + 1) % p.Length;
                var e = p[j] - p[i];
                var outward = new Vector3(e.Y, 0, -e.X) * sign;
                Vector3 V(Vector2 v, float y) => new(v.X, y, v.Y);
                tool = walls;
                Tri(V(p[i], -depth), V(p[j], -depth), V(p[j], height - bevel), outward);
                Tri(V(p[i], -depth), V(p[j], height - bevel), V(p[i], height - bevel), outward);
                tool = face;
                Tri(V(p[i], height - bevel), V(p[j], height - bevel), V(q[j], height), outward + Vector3.Up);
                Tri(V(p[i], height - bevel), V(q[j], height), V(q[i], height), outward + Vector3.Up);
            }
        }
        tool = face;
        var flat = top[0];
        foreach (var hole in top.Skip(1)) flat = new[] { 1f, -1f }.Select(side => Bridge(flat, hole, side)).FirstOrDefault(p => Geometry2D.TriangulatePolygon(p).Length > 0) ?? [];
        var index = Geometry2D.TriangulatePolygon(flat);
        if (index.Length == 0) throw new InvalidOperationException($"Cannot fill '{g.Name}'.");
        for (int i = 0; i < index.Length; i += 3)
            Tri(new(flat[index[i]].X, height, flat[index[i]].Y), new(flat[index[i + 1]].X, height, flat[index[i + 1]].Y),
                new(flat[index[i + 2]].X, height, flat[index[i + 2]].Y), Vector3.Up);
        return walls.Commit(face.Commit());
    }

    /// <summary>Joins a hole to the outline with a cut too thin to see.</summary>
    private static Vector2[] Bridge(Vector2[] outline, Vector2[] hole, float side)
    {
        if (Area(outline) * Area(hole) > 0) hole = hole.Reverse().ToArray();
        int a = 0, b = 0;
        float best = float.MaxValue;
        for (int i = 0; i < outline.Length; i++)
        for (int j = 0; j < hole.Length; j++)
            if (outline[i].DistanceTo(hole[j]) < best) (best, a, b) = (outline[i].DistanceTo(hole[j]), i, j);
        var cut = (hole[b] - outline[a]).Normalized().Orthogonal() * 0.002f * side;
        return [.. outline.Take(a + 1), .. Enumerable.Range(0, hole.Length).Select(i => hole[(b + i) % hole.Length]),
            hole[b] - cut, outline[a] - cut, .. outline.Skip(a + 1)];
    }
}
