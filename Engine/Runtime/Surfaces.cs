using System.Text.Json;
using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>Axis of a model along which wood grain, streaks and furrows run.</summary>
public enum Grain { X, Y, Z }

/// <summary>How a real surface looks. Textures come from <c>smart textures</c> or any site, as
/// assets/textures/&lt;name&gt;_color, _normal and _orm (red: shade in cracks, green: roughness, blue: height).</summary>
public sealed record SurfaceLook(string Texture)
{
    /// <summary>Multiplies the colour, together with the vertex colours of the model.</summary>
    public Color Tint { get; init; } = Colors.White;

    /// <summary>Size of one repeat. 0: as noted in &lt;name&gt;.json, else 2.</summary>
    public float Metres { get; init; }

    public Grain Grain { get; init; } = Grain.Y;

    /// <summary>Strength of the relief.</summary>
    public float Relief { get; init; } = 1;

    /// <summary>Multiplies the roughness of the texture. Below 1: polished or wet.</summary>
    public float Roughness { get; init; } = 1;

    public float Metallic { get; init; }

    /// <summary>Large light and dark patches that hide the repeats, 0..1.</summary>
    public float Patches { get; init; } = 0.5f;

    /// <summary>Mixes two places of the texture, so that long walls and floors do not repeat. Costs twice the texture reads.</summary>
    public bool Endless { get; init; }

    /// <summary>Height in metres up to which splashes darken the model from below. 0: none.</summary>
    public float Grime { get; init; }

    /// <summary>For things that move. Others get a different part of the texture at each place.</summary>
    public bool Moving { get; init; }
}

/// <summary>How leaves, needles or grass look: they let light through and move in the wind.</summary>
/// <param name="Texture">Picture with transparent parts from <c>twig</c>, or null for blades that are real geometry.</param>
public sealed record FoliageLook(string? Texture)
{
    public Color Tint { get; init; } = Colors.White;

    /// <summary>Metres that a point 1 m above the root moves.</summary>
    public float Sway { get; init; } = 0.06f;

    /// <summary>Trembling of single leaves in metres.</summary>
    public float Flutter { get; init; } = 0.015f;

    /// <summary>Light that shines through from behind.</summary>
    public float Glow { get; init; } = 0.5f;

    /// <summary>How much plants differ in colour from each other.</summary>
    public float Variety { get; init; } = 0.25f;

    /// <summary>For the anime look: two clear tones, and this multiplies the colour in the shade. Null: lit like a real plant.</summary>
    public Color? Shade { get; init; }
}

/// <summary>
/// The materials of a game by name. A model names its materials (kit: <c>surface('concrete')</c>), and
/// <see cref="Apply"/> puts the real ones on. Textures are projected from the sides, so models need no UVs.
/// </summary>
public sealed class Surfaces
{
    private static Shader? _surface, _foliage, _toonFoliage;
    private readonly Dictionary<string, Material> _materials = [];
    private readonly Dictionary<string, ToonLook> _toons = [];
    private readonly Dictionary<Material, Material> _drawn = [];

    public Surfaces Add(string name, SurfaceLook look) => Add(name, Create(look));

    public Surfaces Add(string name, FoliageLook look) => Add(name, Create(look));

    /// <summary>Anime look. The material keeps the texture and the colour it has in the model. Name "*": all materials
    /// that have no entry of their own, for models from elsewhere.</summary>
    public Surfaces Add(string name, ToonLook look)
    {
        _toons[name] = look;
        return this;
    }

    public Surfaces Add(string name, Material material)
    {
        _materials[name] = material;
        return this;
    }

    public Material this[string name] => _materials.TryGetValue(name, out var m) ? m
        : throw new KeyNotFoundException($"No surface '{name}'. There are: {string.Join(", ", _materials.Keys)}");

    /// <summary>Replaces the materials of a model that have a name known here. Others stay as they are.</summary>
    public T Apply<T>(T model) where T : Node
    {
        if (model is MeshInstance3D { Mesh: { } mesh } instance)
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                if (Find(mesh, i) is not { } material) continue;
                instance.SetSurfaceOverrideMaterial(i, material);
                if (material is not BaseMaterial3D { Transparency: not BaseMaterial3D.TransparencyEnum.Disabled }) continue;
                // Windows let the light in.
                instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                instance.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
            }
        foreach (var child in model.GetChildren()) Apply(child);
        return model;
    }

    /// <summary>The same for a mesh used many times, see <see cref="Scatter"/>.</summary>
    public Mesh Apply(Mesh mesh)
    {
        for (int i = 0; i < mesh.GetSurfaceCount(); i++)
            if (Find(mesh, i) is { } material) mesh.SurfaceSetMaterial(i, material);
        return mesh;
    }

    private Material? Find(Mesh mesh, int surface)
    {
        if (mesh.SurfaceGetMaterial(surface) is not { } own) return null;
        if (_materials.TryGetValue(own.ResourceName, out var material)) return material;
        if (!_toons.TryGetValue(own.ResourceName, out var look) && !_toons.TryGetValue("*", out look)) return null;
        if (!_drawn.TryGetValue(own, out var drawn)) _drawn[own] = drawn = Toon.Create(look, own);
        return drawn;
    }

    public static ShaderMaterial Create(SurfaceLook look)
    {
        var material = new ShaderMaterial { Shader = _surface ??= new Shader { Code = SurfaceShader } };
        material.SetShaderParameter("color_tex", Texture(look.Texture, "color")!);
        if (Texture(look.Texture, "normal", false) is { } normal) material.SetShaderParameter("normal_tex", normal);
        if (Texture(look.Texture, "orm", false) is { } orm) material.SetShaderParameter("orm_tex", orm);
        material.SetShaderParameter("metres", look.Metres > 0 ? look.Metres : Metres(look.Texture));
        material.SetShaderParameter("tint", look.Tint);
        material.SetShaderParameter("grain", (int)look.Grain);
        material.SetShaderParameter("relief", look.Relief);
        material.SetShaderParameter("rough", look.Roughness);
        material.SetShaderParameter("metallic", look.Metallic);
        material.SetShaderParameter("patches", look.Patches);
        material.SetShaderParameter("grime", look.Grime);
        material.SetShaderParameter("endless", look.Endless);
        material.SetShaderParameter("moving", look.Moving);
        return material;
    }

    public static ShaderMaterial Create(FoliageLook look)
    {
        var material = new ShaderMaterial
        {
            Shader = look.Shade == null ? _foliage ??= new Shader { Code = FoliageHead + FoliageShader }
                : _toonFoliage ??= new Shader { Code = FoliageHead + "#define TOON\n" + Toon.PlainLight + FoliageShader },
        };
        if (look.Shade is { } shade) material.SetShaderParameter("shade", shade);
        material.SetShaderParameter("has_tex", look.Texture != null);
        if (look.Texture != null)
        {
            material.SetShaderParameter("color_tex", Texture(look.Texture, "color")!);
            if (Texture(look.Texture, "normal", false) is { } normal) material.SetShaderParameter("normal_tex", normal);
        }
        material.SetShaderParameter("tint", look.Tint);
        material.SetShaderParameter("sway", look.Sway);
        material.SetShaderParameter("flutter", look.Flutter);
        material.SetShaderParameter("glow", look.Glow);
        material.SetShaderParameter("variety", look.Variety);
        return material;
    }

    /// <summary>assets/textures/&lt;name&gt;_&lt;kind&gt; with any of the usual endings.</summary>
    internal static Texture2D? Texture(string name, string kind, bool required = true)
    {
        foreach (var end in new[] { "webp", "png", "jpg", "jpeg", "tga" })
            if (ResourceLoader.Exists($"res://textures/{name}_{kind}.{end}")) return GD.Load<Texture2D>($"res://textures/{name}_{kind}.{end}");
        return required ? throw new FileNotFoundException($"Texture not found or not imported: res://textures/{name}_{kind}.webp (or .png, .jpg, .tga)") : null;
    }

    internal static float Metres(string name)
    {
        var path = $"res://textures/{name}.json";
        if (!Godot.FileAccess.FileExists(path)) return 2;
        using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(path));
        return doc.RootElement.TryGetProperty("metres", out var metres) ? metres.GetSingle() : 2;
    }

    private const string SurfaceShader = """
        shader_type spatial;
        uniform sampler2D color_tex : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
        uniform sampler2D normal_tex : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
        uniform sampler2D orm_tex : hint_default_white, repeat_enable, filter_linear_mipmap_anisotropic;
        uniform vec3 tint : source_color = vec3(1.0);
        uniform float metres = 2.0;
        uniform int grain = 1;
        uniform float relief = 1.0;
        uniform float rough = 1.0;
        uniform float metallic = 0.0;
        uniform float patches = 0.5;
        uniform float grime = 0.0;
        uniform bool moving = false;
        uniform bool endless = false;
        varying vec3 pos;
        varying vec3 nrm;
        varying flat vec3 shift;

        """ + ShaderCode.Noise + """

        void vertex() {
            pos = VERTEX;
            nrm = NORMAL;
            vec3 piece;
            piece = COLOR.a < 0.99 ? fract(COLOR.a * vec3(17.31, 29.77, 41.93)) * 5.0 : vec3(0.0); // parts of surface(..., { pieces })
            shift = piece + (moving ? vec3(0.0) : fract(MODEL_MATRIX[3].xyz * vec3(0.137, 0.173, 0.119)) * 7.0);
        }

        void fragment() {
            vec3 n = normalize(nrm), p = pos / metres + shift, dx = dFdx(p), dy = dFdy(p);
            vec3 w = pow(abs(n), vec3(8.0));
            w /= w.x + w.y + w.z;
            vec3 color = vec3(0.0), orm = vec3(0.0), bent = vec3(0.0);
            for (int i = 0; i < 3; i++) {
                if (w[i] < 0.02) continue;
                int b = i == grain ? (i == 2 ? 1 : 2) : grain, t = 3 - i - b;
                vec2 uv = vec2(p[t], p[b]), ux = vec2(dx[t], dx[b]), uy = vec2(dy[t], dy[b]);
                vec3 c = textureGrad(color_tex, uv, ux, uy).rgb, o = textureGrad(orm_tex, uv, ux, uy).rgb;
                vec2 m = textureGrad(normal_tex, uv, ux, uy).rg;
                if (endless) {
                    vec2 other = uv * 0.83 + vec2(0.37, 0.61);
                    float t = smoothstep(0.38, 0.62, value(uv * 0.9) * 0.7 + value(uv * 2.7 + 5.0) * 0.3);
                    c = mix(c, textureGrad(color_tex, other, ux * 0.83, uy * 0.83).rgb, t);
                    o = mix(o, textureGrad(orm_tex, other, ux * 0.83, uy * 0.83).rgb, t);
                    m = mix(m, textureGrad(normal_tex, other, ux * 0.83, uy * 0.83).rg, t);
                }
                vec3 patch_color = textureGrad(color_tex, uv * 0.173 + 0.31, ux * 0.173, uy * 0.173).rgb / max(textureLod(color_tex, uv, 12.0).rgb, 0.02);
                color += w[i] * c * mix(1.0, clamp(dot(patch_color, vec3(0.333)), 0.5, 1.6), patches);
                orm += w[i] * o;
                m = (m * 2.0 - 1.0) * relief;
                vec3 along = vec3(0.0), across = vec3(0.0), out_of = vec3(0.0);
                along[b] = 1.0;
                across[t] = 1.0;
                out_of[i] = sign(n[i]) * sqrt(max(0.05, 1.0 - dot(m, m)));
                bent += w[i] * (across * m.x - along * m.y + out_of);
            }
            // The relief is added to the curved normal of the model, not to the flat side it is projected from.
            vec3 flat_side = vec3(0.0);
            for (int i = 0; i < 3; i++) flat_side[i] = w[i] * sign(n[i]);
            n = normalize(n + bent - flat_side);
            color *= tint * COLOR.rgb;
            if (grime > 0.0) color *= mix(vec3(0.55, 0.5, 0.42), vec3(1.0), smoothstep(-0.2, 1.0, pos.y / grime + orm.b - 0.5));
            ALBEDO = color;
            NORMAL = normalize((VIEW_MATRIX * vec4(normalize(MODEL_NORMAL_MATRIX * n), 0.0)).xyz);
            AO = orm.r;
            AO_LIGHT_AFFECT = 0.4;
            ROUGHNESS = clamp(orm.g * rough, 0.03, 1.0);
            METALLIC = metallic;
        }
        """;

    /// <summary>Wind shared by everything that grows. p: place in the world.</summary>
    private const string FoliageHead = "shader_type spatial;\nrender_mode cull_disabled, diffuse_burley;\n";

    private const string FoliageShader = """
        uniform sampler2D color_tex : source_color, repeat_disable, filter_linear_mipmap_anisotropic;
        uniform sampler2D normal_tex : hint_normal, repeat_disable, filter_linear_mipmap;
        uniform bool has_tex = true;
        uniform vec3 tint : source_color = vec3(1.0);
        uniform float sway = 0.06;
        uniform float flutter = 0.015;
        uniform float glow = 0.5;
        uniform float variety = 0.25;
        varying flat vec3 own;

        float gust(vec2 p) {
            return 0.55 + 0.3 * sin(dot(p, vec2(0.11, 0.07)) - TIME * 1.1) + 0.25 * sin(dot(p, vec2(-0.05, 0.19)) - TIME * 1.7);
        }

        void vertex() {
            vec3 origin = MODEL_MATRIX[3].xyz, world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            float h = max(0.0, world.y - origin.y), r = fract(sin(dot(origin.xz, vec2(12.9898, 78.233))) * 43758.5);
            float push = gust(world.xz) * sway * h * sqrt(h) / (1.0 + 0.25 * h) * (1.0 + 0.35 * sin(TIME * 2.3 + r * 6.28));
            world += vec3(push, -0.3 * push * push, push * 0.45);
            float t = TIME * 5.0 + dot(VERTEX, vec3(7.0, 5.0, 9.0)) + r * 6.28;
            world += vec3(sin(t), sin(t * 1.3 + 1.0), cos(t * 0.9)) * flutter * gust(world.xz) * smoothstep(0.0, 0.5, h);
            VERTEX = (inverse(MODEL_MATRIX) * vec4(world, 1.0)).xyz;
            own = vec3(r, fract(r * 57.3), fract(r * 131.7)) - 0.5;
        }

        void fragment() {
            vec3 color = COLOR.rgb;
            if (has_tex) {
                vec4 tex = texture(color_tex, UV);
                // Small mipmaps average the leaves away: raise the alpha so that far trees stay as dense.
                vec2 size = vec2(textureSize(color_tex, 0));
                float mip = max(0.0, 0.5 * log2(max(dot(dFdx(UV * size), dFdx(UV * size)), dot(dFdy(UV * size), dFdy(UV * size)))));
                ALPHA = tex.a * (1.0 + mip * 0.35);
                ALPHA_SCISSOR_THRESHOLD = 0.42;
                color *= tex.rgb;
                NORMAL_MAP = texture(normal_tex, UV).rgb;
                NORMAL_MAP_DEPTH = 0.6;
            }
            // Cards are lit by the normal of the model on both sides: a crown is round, not a heap of planes.
            if (!FRONT_FACING) NORMAL = -NORMAL;
            color *= tint * (1.0 + variety * vec3(own.x * 0.9 + own.y * 0.5, own.x * 0.8, own.x * 0.5 - own.y * 0.4));
            ALBEDO = color;
            BACKLIGHT = color * glow;
            ROUGHNESS = 0.72;
            // Leaves deep in a crown are dark (vertex colour): they do not mirror the sky either.
            SPECULAR = has_tex ? 0.16 * smoothstep(0.35, 0.9, COLOR.g) : 0.2;
            if (has_tex) { AO = mix(0.75, 1.0, smoothstep(0.2, 0.85, COLOR.g)); AO_LIGHT_AFFECT = 0.15; }
        #ifdef TOON
            BACKLIGHT = vec3(0.0);
            SPECULAR = 0.0;
            AO = 0.12;
            AO_LIGHT_AFFECT = 0.0;
        #endif
        }
        """;
}
