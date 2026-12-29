using Godot;

namespace SmartEngine.Runtime;

/// <summary>
/// The look of a character in a modern anime game: two clear tones with a coloured shade, lines around the shape, a thin
/// light along the edge, and a face whose shade is drawn instead of computed. Colours come from the vertex colours and
/// the texture of the model. Use <c>with</c> on <see cref="Skin"/>, <see cref="Face"/>, <see cref="Hair"/>,
/// <see cref="Cloth"/> or <see cref="Metal"/>.
/// </summary>
public sealed record ToonLook
{
    public static readonly ToonLook Cloth = new();

    public static readonly ToonLook Skin = new()
    {
        Shade = new Color(0.95f, 0.79f, 0.78f), Edge = new Color(1, 0.75f, 0.67f), EdgeWidth = 0.05f, OutlineColor = new Color(0.62f, 0.36f, 0.32f),
    };

    /// <summary>For the mesh of a head that looks towards -Z of its own node.</summary>
    public static readonly ToonLook Face = Skin with { IsFace = true, EdgeWidth = 0.02f, Softness = 0.012f, Outline = 0.0011f, Rim = 0 };

    public static readonly ToonLook Hair = new() { Shade = new Color(0.74f, 0.62f, 0.72f), Edge = new Color(0.86f, 0.66f, 0.66f), Shine = 0.55f };

    public static readonly ToonLook Metal = new() { Shade = new Color(0.62f, 0.48f, 0.46f), Edge = new Color(0.8f, 0.6f, 0.45f), Gloss = 1 };

    /// <summary>Multiplies the colour of the model.</summary>
    public Color Tint { get; init; } = Colors.White;

    /// <summary>assets/textures/&lt;name&gt;_color. Null: the texture inside the model, if it has one.</summary>
    public string? Texture { get; init; }

    /// <summary>Parts of the texture are holes (alpha below one half).</summary>
    public bool Cutout { get; init; }

    /// <summary>Multiplies the colour in the shade. Never grey: warm for skin, towards violet or blue for cloth.</summary>
    public Color Shade { get; init; } = new(0.70f, 0.66f, 0.80f);

    /// <summary>The same along the border between light and shade.</summary>
    public Color Edge { get; init; } = new(0.80f, 0.70f, 0.80f);

    /// <summary>Width of that border, as a part of the way from light to dark.</summary>
    public float EdgeWidth { get; init; } = 0.035f;

    /// <summary>Where the shade begins: 0 = never, 0.5 = where light only grazes the surface, 1 = everywhere.</summary>
    public float ShadeFrom { get; init; } = 0.52f;

    /// <summary>0.01 = cut with a knife, 0.3 = soft.</summary>
    public float Softness { get; init; } = 0.02f;

    /// <summary>Share of the light of sky and surroundings. 0: only the lights count.</summary>
    public float Ambient { get; init; } = 0.12f;

    /// <summary>Thickness of the lines in metres, seen from 3 m. 0: none.</summary>
    public float Outline { get; init; } = 0.0016f;

    /// <summary>Metres the lines lie behind the surface: more leaves only those around the whole shape, 0 draws every fold.</summary>
    public float OutlineBehind { get; init; } = 0.004f;

    /// <summary>Multiplies the colour of the model to get the colour of its lines.</summary>
    public Color OutlineColor { get; init; } = new(0.42f, 0.32f, 0.40f);

    /// <summary>Width in metres of the light along the edge of the shape. 0: none.</summary>
    public float Rim { get; init; } = 0.006f;

    /// <summary>How much brighter that edge is.</summary>
    public float RimLight { get; init; } = 0.55f;

    /// <summary>The bright ring around hair.</summary>
    public float Shine { get; init; }

    /// <summary>Bands of light and dark that move with the camera, as on polished metal.</summary>
    public float Gloss { get; init; }

    /// <summary>Glows by itself, by this many times its colour.</summary>
    public float Glow { get; init; }

    /// <summary>The picture is a drawing that has its light and shade already: it is shown as it is. The whole model is lit like one
    /// sheet that looks to the camera, <see cref="Shade"/> tints the side away from the sun (it should be pale), only things farther
    /// away cast shadows on it, and strong light does not burn it out. In a picture with a film look (<see cref="Daylight"/>
    /// without <see cref="DaylightOptions.Anime"/>), which makes skin pale, the colours start deeper. Rim, shine, gloss and the
    /// drawn shade of faces are not used.</summary>
    public bool Drawn { get; init; }

    /// <summary>Shade by the direction of the light around the head, not by the relief of the face; no shadows of the
    /// shadow map except from things farther away; the hair casts a short, sharp one.</summary>
    public bool IsFace { get; init; }

    /// <summary>assets/textures/&lt;name&gt;_shade, with the uv of the face: for each point the part of the half turn
    /// (0 = light from the front, 1 = from behind) up to which it stays lit, while the light goes round on the side of u = 1.
    /// Null: a plain border; <see cref="ToonCharacter"/> has a drawn one.</summary>
    public string? FaceShade { get; init; }

    /// <summary>Length in metres of the shadow of the hair on the face.</summary>
    public float HairShadow { get; init; } = 0.020f;
}

/// <summary>Materials for <see cref="ToonLook"/>. Usually by <see cref="Surfaces.Add(string, ToonLook)"/>.</summary>
public static class Toon
{
    private const string Sun = "smart_to_sun", Film = "smart_film", Brightest = "smart_brightest";

    /// <summary>Light of one lamp that a drawing takes over in full, at an exposure of 1: white cloth stays white and does not glow.</summary>
    private const float BrightestDrawn = 1.25f;

    private static Shader? _body, _solidBody, _overlay, _outline, _fresh;
    private static bool _ready;

    /// <summary>Direction towards the main light. <see cref="Daylight"/> sets it; games with a light of their own do it here.</summary>
    public static Vector3 ToSun
    {
        set
        {
            Prepare();
            RenderingServer.GlobalShaderParameterSet(Sun, value.Normalized());
        }
    }

    /// <summary>Tells <see cref="ToonLook.Drawn"/> how the picture is developed. <see cref="Daylight"/> does it; games with an environment
    /// of their own do it here.</summary>
    public static void FitTo(Godot.Environment environment)
    {
        Prepare();
        RenderingServer.GlobalShaderParameterSet(Film, environment.TonemapMode == Godot.Environment.ToneMapper.Linear ? 0f : 1f);
        RenderingServer.GlobalShaderParameterSet(Brightest, BrightestDrawn / Mathf.Max(0.2f, environment.TonemapExposure));
    }

    /// <summary>Values for all materials of all characters. The shaders do not compile before it exists.</summary>
    private static void Prepare()
    {
        if (_ready) return;
        _ready = true;
        RenderingServer.GlobalShaderParameterAdd(Sun, RenderingServer.GlobalShaderParameterType.Vec3, new Vector3(0.4f, 0.8f, 0.45f).Normalized());
        RenderingServer.GlobalShaderParameterAdd(Film, RenderingServer.GlobalShaderParameterType.Float, 0f);
        RenderingServer.GlobalShaderParameterAdd(Brightest, RenderingServer.GlobalShaderParameterType.Float, BrightestDrawn);
    }

    /// <param name="like">Material of the model: gives the texture and colour, if the look names none.</param>
    public static ShaderMaterial Create(ToonLook look, Material? like = null)
    {
        Prepare();
        var own = like as BaseMaterial3D;
        var picture = look.Texture != null ? Surfaces.Texture(look.Texture, "color") : own?.AlbedoTexture;
        var faceShade = !look.IsFace ? null : look.FaceShade != null ? Surfaces.Texture(look.FaceShade, "shade") : null;
        var tint = own == null ? look.Tint : look.Tint * own.AlbedoColor;
        bool cutout = look.Cutout || own is { Transparency: BaseMaterial3D.TransparencyEnum.AlphaScissor or BaseMaterial3D.TransparencyEnum.AlphaHash };

        ShaderMaterial Pass(Shader shader)
        {
            var m = new ShaderMaterial { Shader = shader };
            if (picture != null) m.SetShaderParameter("color_tex", picture);
            m.SetShaderParameter("tint", tint);
            m.SetShaderParameter("cutout", cutout);
            m.SetShaderParameter("outline", look.Outline);
            m.SetShaderParameter("as_drawn", look.Drawn);
            return m;
        }
        ShaderMaterial Lit(Shader shader)
        {
            var m = Pass(shader);
            m.SetShaderParameter("shade", look.Shade);
            m.SetShaderParameter("edge", look.Edge);
            m.SetShaderParameter("edge_width", look.EdgeWidth);
            m.SetShaderParameter("shade_from", look.ShadeFrom);
            m.SetShaderParameter("softness", look.Softness);
            m.SetShaderParameter("ambient", look.Ambient);
            m.SetShaderParameter("shine", look.Shine);
            m.SetShaderParameter("gloss", look.Gloss);
            m.SetShaderParameter("glow", look.Glow);
            m.SetShaderParameter("is_face", look.IsFace);
            if (faceShade != null) m.SetShaderParameter("face_map", faceShade);
            m.SetShaderParameter("has_face_map", faceShade != null);
            m.SetShaderParameter("rim", look.Rim);
            m.SetShaderParameter("rim_light", look.RimLight);
            m.SetShaderParameter("hair_shadow", look.IsFace ? look.HairShadow : 0);
            return m;
        }

        // Cut-out parts are thin sheets: seen from both sides.
        var material = Lit(cutout ? _body ??= new Shader { Code = Code("cull_disabled", "") } : _solidBody ??= new Shader { Code = Code("cull_back", "") });
        ShaderMaterial last = material;
        if (look.Outline > 0)
        {
            var line = Pass(_outline ??= new Shader { Code = OutlineShader });
            line.SetShaderParameter("line_color", look.OutlineColor);
            line.SetShaderParameter("behind", look.OutlineBehind);
            last.NextPass = line;
            last = line;
        }
        // Reads the depth of the finished opaque picture, so it has to be drawn after it.
        if (!look.Drawn && (look.Rim > 0 || look.IsFace && look.HairShadow > 0))
            last.NextPass = Lit(_overlay ??= new Shader { Code = Code("cull_back, blend_mix, depth_draw_never", "#define OVERLAY") });
        return material;
    }

    /// <summary>
    /// What has just changed in a face, once more on top of it and as something you can see through. FSR 2 keeps thin dark lines of
    /// the last pictures alive on solid things: lids that shut for a blink stayed invisible, with the dots of the open eyes around
    /// them. What lies in the layer of see-through things it takes from the new picture.
    /// </summary>
    internal static ShaderMaterial Fresh(ToonLook look, Material? like)
    {
        var material = Create(look with { Outline = 0, Rim = 0, HairShadow = 0 }, like);
        material.Shader = _fresh ??= new Shader { Code = Code("cull_back, blend_mix, depth_draw_never", "#define FRESH") };
        return material;
    }

    /// <summary>Two tones for ground and plants, without lines.</summary>
    internal const string PlainLight = """
        uniform vec3 shade : source_color = vec3(0.6, 0.65, 0.8);

        void light() {
            if (LIGHT_IS_DIRECTIONAL) {
                float lit = smoothstep(0.47, 0.55, dot(NORMAL, LIGHT) * 0.5 + 0.5) * smoothstep(0.25, 0.75, ATTENUATION);
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * mix(shade, vec3(1.0), lit);
            } else {
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * smoothstep(-0.2, 0.6, dot(NORMAL, LIGHT));
            }
        }

        """;

    private static string Code(string mode, string define) => $"shader_type spatial;\nrender_mode specular_disabled, {mode};\n{define}\n" + BodyShader;

    private const string BodyShader = """
        global uniform vec3 smart_to_sun;
        global uniform float smart_film;
        global uniform float smart_brightest;
        uniform bool as_drawn = false;
        varying vec3 shape;
        uniform sampler2D color_tex : source_color, hint_default_white, repeat_enable, filter_linear_mipmap_anisotropic;
        uniform sampler2D face_map : hint_default_white, repeat_disable, filter_linear;
        uniform vec3 tint : source_color = vec3(1.0);
        uniform bool cutout = false;
        uniform vec3 shade : source_color = vec3(0.7);
        uniform vec3 edge : source_color = vec3(0.8);
        uniform float edge_width = 0.035;
        uniform float shade_from = 0.52;
        uniform float softness = 0.02;
        uniform float ambient = 0.12;
        uniform float shine = 0.0;
        uniform float gloss = 0.0;
        uniform float glow = 0.0;
        uniform bool is_face = false;
        uniform bool has_face_map = false;
        uniform bool follows_bone = false; // then uv2 is the place in the face, and these turn with the head
        uniform float eyes = 0.0;
        uniform vec4 eye_left;
        uniform vec4 eye_right;
        uniform vec3 iris = vec3(0.4, 0.5, 0.7);
        uniform vec3 nose;
        uniform float nose_size = 0.0;
        uniform vec3 bone_side = vec3(1.0, 0.0, 0.0);
        uniform vec3 bone_front = vec3(0.0, 0.0, -1.0);
        uniform float rim = 0.006;
        uniform float rim_light = 0.55;
        uniform float outline = 0.0016;
        uniform float hair_shadow = 0.0;
        uniform bool mended = false; // then the vertex colour does not multiply, it replaces the picture where its alpha is 1
        vec3 paint(vec3 picture, vec4 vertex) {
            vertex = clamp(vertex, 0.0, 1.0); // with MSAA it runs past the rim of a triangle, and pow() of less than 0 is no number: a glowing white dot
            return mended ? mix(picture, pow(vertex.rgb, vec3(2.2)), vertex.a) : picture * vertex.rgb;
        }
        // Pieces of the face drawn anew (HumanFace), by uv2.
        uniform bool alive = false;
        uniform sampler2D faces : source_color, hint_default_transparent, repeat_disable, filter_linear_mipmap_anisotropic;
        uniform vec4 eyes_place; // left, top, width, height
        uniform vec4 brows_place;
        uniform vec4 mouth_place;
        uniform vec2 eyes_scale;
        uniform vec2 brows_scale;
        uniform vec2 mouth_scale;
        uniform vec2 eyes_now = vec2(-1.0); // where its picture begins in the sheet; below 0 = as on the model
        uniform vec2 brows_now = vec2(-1.0);
        uniform vec2 brows_before = vec2(-1.0);
        uniform vec2 mouth_now = vec2(-1.0);
        uniform float brows_new = 1.0;
        #ifdef FRESH
        uniform bool fresh = false;
        #endif
        vec4 piece(vec4 place, vec2 scale, vec2 at, vec2 spot, vec2 dx, vec2 dy) {
            vec2 p = spot - place.xy;
            if (at.x < 0.0 || p.x < 0.0 || p.y < 0.0 || p.x > place.z || p.y > place.w) return vec4(0.0);
            return textureGrad(faces, at + p * scale, dx * scale, dy * scale);
        }
        varying flat vec3 head_side; // +X and -Z of the head, in the world
        varying flat vec3 head_front;
        varying vec3 local_normal;
        varying vec2 lit_until; // for light from the side of u = 1 and from the other side
        varying float ring;
        varying float in_hair_shadow;
        varying float on_rim;
        #ifdef OVERLAY
        uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
        float metres(vec2 uv, mat4 inverse_projection) {
            vec4 p = inverse_projection * vec4(uv * 2.0 - 1.0, textureLod(depth_map, uv, 0.0).r, 1.0);
            return -p.z / p.w;
        }
        vec3 view_place(vec2 uv, mat4 inverse_projection) {
            vec4 p = inverse_projection * vec4(uv * 2.0 - 1.0, textureLod(depth_map, uv, 0.0).r, 1.0);
            return p.xyz / p.w;
        }
        #endif

        void vertex() {
            head_side = normalize(MODEL_MATRIX[0].xyz);
            head_front = -normalize(MODEL_MATRIX[2].xyz);
            if (follows_bone) {
                head_side = normalize(mat3(MODEL_MATRIX) * bone_side);
                head_front = normalize(mat3(MODEL_MATRIX) * bone_front);
            }
            local_normal = NORMAL;
        #ifdef FRESH
            if (!fresh) VERTEX = vec3(0.0); // nothing to draw most of the time
        #endif
        }

        void fragment() {
            vec4 color = texture(color_tex, UV);
            color.rgb = paint(color.rgb, COLOR);
            if (eyes > 0.0) {
                vec4 eye = UV2.x < 0.5 ? eye_left : eye_right;
                vec2 q = (UV2 - eye.xy) / eye.zw * vec2(1.0, -1.0); // -1..1 in the iris, y up
                q.x *= dot(cross(head_side, head_front), vec3(0.0, 1.0, 0.0)) > 0.0 ? 1.0 : -1.0;
                float r = length(q), soft = clamp(fwidth(r), 0.02, 0.3);
                float strand = smoothstep(0.0, 0.06, color.r - color.b) * smoothstep(0.2, 0.35, color.r); // hair and skin in front of it
                float in_eye = eyes * (1.0 - smoothstep(1.0 - soft, 1.0 + soft, r)) * (1.0 - strand) * smoothstep(0.80, 0.55, q.y);
                vec3 vivid = iris / max(iris.r, max(iris.g, iris.b));
                vivid = pow(vivid, vec3(2.2));
                vivid = clamp(mix(vec3(dot(vivid, vec3(0.3, 0.5, 0.2))), vivid, 1.9), 0.0, 1.0); // pictures from a generator are greyish
                vec3 drawn = mix(vivid * vec3(0.95), vivid * 0.10, smoothstep(-0.55, 0.75, q.y));
                drawn = mix(drawn, mix(vivid, vec3(1.0), 0.45), smoothstep(0.52, 0.30, length((q - vec2(0.0, -0.62)) * vec2(0.62, 1.0)))); // light gathers below
                drawn = mix(drawn, vivid * 0.05, (1.0 - smoothstep(0.30 - soft, 0.36 + soft, length(q * vec2(1.15, 0.85)))) * 0.92);
                drawn = mix(drawn, vivid * 0.09, smoothstep(0.80 - soft, 0.92, r));
                float gleam = 1.0 - smoothstep(0.20 - soft, 0.20 + soft, length((q - vec2(-0.36, 0.34)) * vec2(1.0, 0.8)));
                gleam = max(gleam, 1.0 - smoothstep(0.09 - soft, 0.09 + soft, length(q - vec2(0.42, -0.36))));
                color.rgb = mix(color.rgb, mix(drawn, vec3(1.0), gleam), in_eye);
            }
            float replaced = 0.0;
            if (alive) {
                vec2 dx = dFdx(UV2), dy = dFdy(UV2);
                vec4 c = piece(brows_place, brows_scale, brows_before, UV2, dx, dy);
                color.rgb = mix(color.rgb, c.rgb, c.a);
                c = piece(brows_place, brows_scale, brows_now, UV2, dx, dy);
                color.rgb = mix(color.rgb, c.rgb, c.a * brows_new);
                c = piece(eyes_place, eyes_scale, eyes_now, UV2, dx, dy);
                replaced = c.a;
                color.rgb = mix(color.rgb, c.rgb, c.a);
                c = piece(mouth_place, mouth_scale, mouth_now, UV2, dx, dy);
                replaced = max(replaced, c.a);
                color.rgb = mix(color.rgb, c.rgb, c.a);
            }
            color.rgb = min(color.rgb * tint, vec3(1.0));
            ALBEDO = color.rgb;
            ROUGHNESS = 1.0;
            AO = ambient; // weakens only the light of the surroundings
            AO_LIGHT_AFFECT = 0.0;
            vec3 to_sun = (VIEW_MATRIX * vec4(smart_to_sun, 0.0)).xyz;
            // Shadows are looked up a little closer to the sun: a head without the shadow of its own hair on the face,
            // cloth without the noise of its own folds.
            LIGHT_VERTEX = VERTEX + to_sun * (is_face ? 0.32 : 0.035);
            if (is_face) {
                vec2 place = follows_bone ? UV2 : UV;
                if (has_face_map) lit_until = vec2(texture(face_map, place).r, texture(face_map, vec2(1.0 - place.x, place.y)).r);
                else {
                    vec2 around = normalize(local_normal.xz + vec2(0.0, 1e-4));
                    float turn = atan(around.x, -around.y) / PI; // 0 = front, +-0.5 = ears
                    lit_until = clamp(0.5 + vec2(turn, -turn), 0.0, 1.0);
                }
            }
            // A ring around the head, wherever the camera stands: only the slope of the hair counts.
            vec2 slope = normalize(NORMAL.yz + vec2(0.0, 1e-4));
            ring = smoothstep(0.985, 0.992, dot(slope, normalize(vec2(0.52, 0.85))));
            in_hair_shadow = 0.0;
            on_rim = 0.0;
        #ifdef OVERLAY
            vec2 per_metre = vec2(PROJECTION_MATRIX[0][0], -PROJECTION_MATRIX[1][1]) * 0.5 / -VERTEX.z;
            float here = -VERTEX.z;
            if (rim > 0.0) {
                float width = max(rim, 1.6 / (abs(per_metre.y) * VIEWPORT_SIZE.y)) + outline * max(1.0, sqrt(here / 3.0));
                float behind = metres(SCREEN_UV + normalize(NORMAL.xy + 1e-5) * per_metre * width, INV_PROJECTION_MATRIX) - here;
                on_rim = smoothstep(0.05, 0.09, behind) * smoothstep(0.35, 0.6, length(NORMAL.xy)) * smoothstep(40.0, 15.0, here);
            }
            if (hair_shadow > 0.0) {
                vec2 way = to_sun.xy / max(0.35, length(to_sun.xy));
                vec3 other = view_place(SCREEN_UV + way * per_metre * hair_shadow, INV_PROJECTION_MATRIX);
                float before = here + other.z;
                in_hair_shadow = smoothstep(0.0095, 0.0115, before) * smoothstep(0.16, 0.12, before);
                if (nose_size > 0.0) {
                    // Only hair, not the nose, throws this shadow.
                    vec3 from_nose = other - (VIEW_MATRIX * MODEL_MATRIX * vec4(nose, 1.0)).xyz;
                    float up = clamp(dot(from_nose, VIEW_MATRIX[1].xyz) , 0.0, nose_size * 0.8);
                    in_hair_shadow *= smoothstep(0.85, 1.05, length(from_nose - VIEW_MATRIX[1].xyz * up) / nose_size);
                }
            }
            ALPHA = max(on_rim, in_hair_shadow);
            if (cutout) ALPHA *= step(0.5, color.a);
        #elif defined(FRESH)
            if (replaced < 0.004) discard;
            ALPHA = replaced;
        #else
            if (cutout) { ALPHA = color.a; ALPHA_SCISSOR_THRESHOLD = 0.5; }
        #endif
            EMISSION = color.rgb * glow;
            shape = NORMAL;
            if (as_drawn) {
                if (smart_film > 0.0) { // it lifts the middle tones and bleaches skin. Measured with Daylight in the sun, in the shade and in a room
                    color.rgb *= 1.2 * (0.3 + 0.7 * color.rgb);
                    color.rgb = max(vec3(0.0), mix(vec3(dot(color.rgb, vec3(0.25, 0.6, 0.15))), color.rgb, 1.45));
                    AO = max(ambient, 0.7);
                }
                ALBEDO = color.rgb;
                EMISSION = color.rgb * max(glow, 0.15); // can be read in the dark
                // To the camera and a little up, where most of the light comes from.
                NORMAL = normalize(vec3(0.0, 0.0, 1.0) + 0.55 * (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
                LIGHT_VERTEX = VERTEX + to_sun * 0.7;
            }
        }

        void light() {
            if (as_drawn) {
                float strong = max(LIGHT_COLOR.r, max(LIGHT_COLOR.g, LIGHT_COLOR.b)), most = smart_brightest * PI;
                float held = strong > most ? (most + 0.03 * min(strong - most, most)) / strong : 1.0;
                vec3 tone = LIGHT_IS_DIRECTIONAL ? mix(shade, vec3(1.0), smoothstep(-0.12, 0.10, dot(shape, LIGHT))) : vec3(1.0);
                // In an anime picture the shade of a tree is a pale colour over the drawing, as over everything else.
                vec3 in_shadow = LIGHT_IS_DIRECTIONAL ? mix(vec3(0.74, 0.73, 0.84), vec3(0.12), smart_film) : vec3(0.0);
                DIFFUSE_LIGHT += LIGHT_COLOR / PI * held * tone * (0.72 + 0.28 * dot(NORMAL, LIGHT)) * mix(in_shadow, vec3(1.0), ATTENUATION);
            } else {
                float l = dot(NORMAL, LIGHT) * 0.5 + 0.5;
                if (is_face) {
                    vec3 way = (INV_VIEW_MATRIX * vec4(LIGHT, 0.0)).xyz;
                    vec2 around = normalize(vec2(dot(way, head_side), dot(way, head_front)) + vec2(0.0, 1e-4));
                    l = shade_from + (around.x > 0.0 ? lit_until.x : lit_until.y) - acos(clamp(around.y, -1.0, 1.0)) / PI;
                }
                float lit = smoothstep(shade_from - softness, shade_from + softness, l);
                if (gloss > 0.0) {
                    float mirrored = dot(NORMAL, normalize(LIGHT + VIEW));
                    float bands = 0.55 + 0.45 * smoothstep(0.45, 0.5, mirrored) + 0.9 * smoothstep(0.90, 0.93, mirrored) - 0.25 * smoothstep(0.62, 0.66, mirrored) * smoothstep(0.80, 0.76, mirrored);
                    DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * (bands - 1.0) * gloss * mix(0.3, 1.0, lit);
                }
                if (LIGHT_IS_DIRECTIONAL) {
                    // The shadows of other things have the same clear border and the same colour as the shade.
                    float cast = smoothstep(0.3, 0.7, ATTENUATION) * (1.0 - in_hair_shadow);
                    vec3 tone = mix(mix(shade, edge, smoothstep(shade_from - edge_width - softness, shade_from, l) * cast), vec3(1.0), lit * cast);
                    tone *= 1.0 + (ring * shine + on_rim * rim_light) * mix(0.35, 1.0, lit * cast);
                    DIFFUSE_LIGHT += LIGHT_COLOR / PI * tone;
                } else {
                    DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * mix(0.15, 1.0, lit);
                }
            }
        }
        """;

    /// <summary>The model once more, a little fatter and inside out. The kit stores normals without gaps at sharp edges
    /// in UV2 (moved by 8, so that they cannot be mistaken for anything else).</summary>
    private const string OutlineShader = """
        shader_type spatial;
        render_mode cull_front, specular_disabled, ambient_light_disabled, shadows_disabled;
        uniform sampler2D color_tex : source_color, hint_default_white, repeat_enable, filter_linear_mipmap;
        uniform vec3 tint : source_color = vec3(1.0);
        uniform vec3 line_color : source_color = vec3(0.4, 0.3, 0.38);
        uniform float outline = 0.0016;
        uniform float behind = 0.003;
        uniform bool cutout = false;
        uniform bool as_drawn = false;
        global uniform float smart_brightest;
        uniform bool mended = false; // then the vertex colour does not multiply, it replaces the picture where its alpha is 1
        vec3 paint(vec3 picture, vec4 vertex) {
            vertex = clamp(vertex, 0.0, 1.0); // with MSAA it runs past the rim of a triangle, and pow() of less than 0 is no number: a glowing white dot
            return mended ? mix(picture, pow(vertex.rgb, vec3(2.2)), vertex.a) : picture * vertex.rgb;
        }

        void vertex() {
            vec3 n = NORMAL;
            if (UV2.x > 4.0) {
                vec2 o = UV2 - 8.0;
                n = vec3(o, 1.0 - abs(o.x) - abs(o.y));
                if (n.z < 0.0) n.xy = (1.0 - abs(n.yx)) * vec2(n.x < 0.0 ? -1.0 : 1.0, n.y < 0.0 ? -1.0 : 1.0);
                n = normalize(n);
            }
            float away = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
            // Thinner with distance, but slower than everything else; gone where it would only flicker.
            float width = outline * min(max(1.0, sqrt(away / 3.0)), 3.0) * clamp(away / 0.7, 0.3, 1.0) * smoothstep(45.0, 25.0, away);
            // Never thinner than a line the screen can draw without gaps.
            width = max(width, min(1.25 * away / (PROJECTION_MATRIX[1][1] * VIEWPORT_SIZE.y * 0.5), outline * 2.5)) * step(0.00001, width);
            VERTEX += n * width / length(MODEL_MATRIX[1].xyz);
            // A little behind the model: the outline stays, the thousand short lines in every fold go.
            vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            world += normalize(world - CAMERA_POSITION_WORLD) * behind;
            VERTEX = (inverse(MODEL_MATRIX) * vec4(world, 1.0)).xyz;
        }

        void fragment() {
            vec4 color = texture(color_tex, UV);
            ALBEDO = paint(color.rgb, COLOR) * tint * line_color;
            if (cutout) { ALPHA = color.a; ALPHA_SCISSOR_THRESHOLD = 0.5; }
        }

        void light() {
            float strong = max(LIGHT_COLOR.r, max(LIGHT_COLOR.g, LIGHT_COLOR.b));
            DIFFUSE_LIGHT += LIGHT_COLOR / PI * (LIGHT_IS_DIRECTIONAL ? 1.0 : ATTENUATION * 0.5) * (as_drawn ? min(1.0, smart_brightest * PI / max(strong, 0.001)) : 1.0);
        }
        """;
}
