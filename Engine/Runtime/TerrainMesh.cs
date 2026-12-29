using Godot;
using SmartEngine.Core.Spatial3D;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>What is drawn of an <see cref="ITerrain"/>.</summary>
public sealed record TerrainOptions
{
    /// <summary>The part drawn finely: where the player can be.</summary>
    public required Rect2 Near { get; init; }

    /// <summary>Everything up to the horizon or the shore. The mesh gets coarser towards its rim.</summary>
    public required Rect2 Far { get; init; }

    /// <summary>Metres between points in the near part.</summary>
    public float Spacing { get; init; } = 0.5f;

    /// <summary>One to four textures (see <see cref="Surfaces"/>), mixed by the weights.</summary>
    public required string[] Layers { get; init; }

    /// <summary>Colour of each layer, multiplied with its texture. More than 1 makes it brighter. Null: as they are.</summary>
    public Color[]? Tints { get; init; }

    /// <summary>The ground is dark and shiny below this height: a beach that the waves reach.</summary>
    public float WetBelow { get; init; } = -10000;

    /// <summary>For the anime look: two clear tones, and this multiplies the colour in the shade. Null: lit like real ground.</summary>
    public Color? Shade { get; init; }

    /// <summary>Brightness at a place, 1 = as it is. For shade that is not computed, like the ground of distant woods.</summary>
    public Func<Vector3, float>? Brightness { get; init; }

    /// <summary>Share of each layer at a place (x, height, z) with a slope (1 = flat, 0 = upright): red = the first ... alpha = the fourth.</summary>
    public required Func<Vector3, float, Color> Weights { get; init; }
}

/// <summary>Draws the ground that the rules walk on: the same height function, so feet and picture always agree.</summary>
public static class TerrainMesh
{
    private const int Chunk = 48;

    public static Node3D AddTerrain(this Node parent, ITerrain terrain, TerrainOptions options)
    {
        if (options.Layers.Length is 0 or > 4) throw new ArgumentException("A terrain needs one to four layers.", nameof(options));
        var material = new ShaderMaterial { Shader = new Shader { Code = Head + (options.Shade == null ? "" : "#define TOON\n" + Toon.PlainLight) + Code } };
        if (options.Shade is { } shade) material.SetShaderParameter("shade", shade);
        Texture2D[] Load(string kind) => Enumerable.Range(0, 4).Select(i => Surfaces.Texture(options.Layers[Math.Min(i, options.Layers.Length - 1)], kind)!).ToArray();
        material.SetShaderParameter("color_tex", Load("color"));
        material.SetShaderParameter("normal_tex", Load("normal"));
        material.SetShaderParameter("orm_tex", Load("orm"));
        var metres = Enumerable.Range(0, 4).Select(i => Surfaces.Metres(options.Layers[Math.Min(i, options.Layers.Length - 1)])).ToArray();
        material.SetShaderParameter("metres", new Vector4(metres[0], metres[1], metres[2], metres[3]));
        material.SetShaderParameter("wet_below", options.WetBelow);
        material.SetShaderParameter("tint", Enumerable.Range(0, 4).Select(i =>
        {
            var tint = options.Tints?.ElementAtOrDefault(i) is { A: > 0 } given ? given.SrgbToLinear() : Colors.White;
            return new Vector3(tint.R, tint.G, tint.B);
        }).ToArray());

        float[] xs = Lines(options.Near.Position.X, options.Near.End.X, options.Far.Position.X, options.Far.End.X, options.Spacing);
        float[] zs = Lines(options.Near.Position.Y, options.Near.End.Y, options.Far.Position.Y, options.Far.End.Y, options.Spacing);
        var points = new Vector3[xs.Length, zs.Length];
        Parallel.For(0, xs.Length, i =>
        {
            for (int k = 0; k < zs.Length; k++) points[i, k] = new Vector3(xs[i], terrain.Height(xs[i], zs[k]), zs[k]);
        });

        var root = parent.Add(new Node3D(), "Terrain");
        for (int i = 0; i < xs.Length - 1; i += Chunk)
            for (int k = 0; k < zs.Length - 1; k += Chunk)
                root.Add(new MeshInstance3D { Mesh = Build(points, i, k, options), MaterialOverride = material });
        return root;
    }

    /// <summary>Even steps in the near part, then steps that grow by 9 % each.</summary>
    private static float[] Lines(float near0, float near1, float far0, float far1, float spacing)
    {
        var list = new List<float>();
        int count = Mathf.CeilToInt((near1 - near0) / spacing);
        for (int i = 0; i <= count; i++) list.Add(Mathf.Lerp(near0, near1, (float)i / count));
        for (float at = near1, step = spacing; at < far1;)
        {
            step *= 1.09f;
            list.Add(at = Mathf.Min(far1, at + step));
        }
        for (float at = near0, step = spacing; at > far0;)
        {
            step *= 1.09f;
            list.Insert(0, at = Mathf.Max(far0, at - step));
        }
        return list.ToArray();
    }

    private static ArrayMesh Build(Vector3[,] all, int i0, int k0, TerrainOptions options)
    {
        int w = Math.Min(Chunk, all.GetLength(0) - 1 - i0) + 1, d = Math.Min(Chunk, all.GetLength(1) - 1 - k0) + 1;
        var points = new Vector3[w * d];
        var normals = new Vector3[w * d];
        var colors = new Color[w * d];
        var light = new Vector2[w * d];
        int maxI = all.GetLength(0) - 1, maxK = all.GetLength(1) - 1;
        for (int i = 0; i < w; i++)
            for (int k = 0; k < d; k++)
            {
                int a = i0 + i, b = k0 + k, n = i * d + k;
                points[n] = all[a, b];
                var alongX = all[Math.Min(a + 1, maxI), b] - all[Math.Max(a - 1, 0), b];
                var alongZ = all[a, Math.Min(b + 1, maxK)] - all[a, Math.Max(b - 1, 0)];
                normals[n] = alongZ.Cross(alongX).Normalized();
                colors[n] = options.Weights(points[n], normals[n].Y);
                light[n] = new Vector2(options.Brightness?.Invoke(points[n]) ?? 1, 0);
            }
        var index = new List<int>((w - 1) * (d - 1) * 6);
        for (int i = 0; i + 1 < w; i++)
            for (int k = 0; k + 1 < d; k++)
            {
                int a = i * d + k;
                index.AddRange([a, a + d, a + 1, a + 1, a + d, a + d + 1]);
            }
        return MeshArrays.ToMesh(MeshArrays.Create(points, normals, [.. index], colors, light));
    }

    private const string Head = "shader_type spatial;\n";

    private const string Code = """
        uniform sampler2D color_tex[4] : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
        uniform sampler2D normal_tex[4] : repeat_enable, filter_linear_mipmap_anisotropic;
        uniform sampler2D orm_tex[4] : repeat_enable, filter_linear_mipmap_anisotropic;
        uniform vec4 metres;
        uniform vec3 tint[4];
        uniform float wet_below = -10000.0;
        varying vec3 world;
        varying vec3 up;

        void vertex() {
            world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            up = NORMAL;
        }

        void fragment() {
            vec4 share = COLOR / max(0.001, COLOR.r + COLOR.g + COLOR.b + COLOR.a);
            float far = smoothstep(12.0, 90.0, length(VERTEX));
            vec3 color = vec3(0.0), orm = vec3(0.0);
            vec2 bend = vec2(0.0);
            float total = 0.0;
            for (int i = 0; i < 4; i++) {
                if (share[i] < 0.01) continue;
                vec2 uv = world.xz / metres[i];
                vec3 o = texture(orm_tex[i], uv).rgb;
                // Stones stick out of the grass instead of fading into it.
                float w = share[i] * share[i] * (0.15 + o.b) * (0.15 + o.b);
                vec3 mean = max(textureLod(color_tex[i], uv, 12.0).rgb, 0.02);
                vec3 large = texture(color_tex[i], uv * 0.13 + 0.37).rgb, c = texture(color_tex[i], uv).rgb;
                c *= mix(vec3(1.0), clamp(large / mean, 0.6, 1.5), 0.55);
                color += w * mix(c, large, far * 0.6) * tint[i];
                orm += w * o;
                bend += w * (texture(normal_tex[i], uv).rg * 2.0 - 1.0) * (1.0 - 0.7 * far);
                total += w;
            }
            float wet = 1.0 - smoothstep(wet_below - 0.02, wet_below + 0.12, world.y + 0.05 * sin(world.x * 0.9 + 1.3 * sin(world.x * 0.37)));
            ALBEDO = color / total * UV.x * mix(1.0, 0.52, wet);
            bend /= total;
            vec3 n = normalize(up + vec3(bend.x, 0.0, -bend.y));
            NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
            AO = orm.r / total;
            AO_LIGHT_AFFECT = 0.4;
            ROUGHNESS = orm.g / total * mix(1.0, 0.3, wet);
            SPECULAR = 0.35;
        #ifdef TOON
            SPECULAR = 0.0;
            AO = 0.12;
            AO_LIGHT_AFFECT = 0.0;
        #endif
        }
        """;
}
