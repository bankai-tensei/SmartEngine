using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>Colour and movement of a sea or lake.</summary>
public sealed record WaterOptions
{
    /// <summary>Height of the surface when calm.</summary>
    public float Level { get; init; }

    /// <summary>Metres from trough to crest of the largest waves.</summary>
    public float Waves { get; init; } = 0.35f;

    /// <summary>Direction the waves run, in degrees: 0 = towards -Z, 90 = towards +X.</summary>
    public float Direction { get; init; } = 180;

    /// <summary>Colour of deep water.</summary>
    public Color Deep { get; init; } = new(0.012f, 0.10f, 0.155f);

    /// <summary>Colour over a light ground at about 2 m.</summary>
    public Color Shallow { get; init; } = new(0.05f, 0.42f, 0.42f);

    /// <summary>Metres one can see into it.</summary>
    public float Clarity { get; init; } = 5;

    /// <summary>White water where it meets the ground, 0..1.</summary>
    public float Foam { get; init; } = 1;

    public float Radius { get; init; } = 7000;

    /// <summary>The land below, the same as for the terrain. With it the colour, the foam and the waves follow the true depth.</summary>
    public SmartEngine.Core.Spatial3D.ITerrain? Ground { get; init; }

    /// <summary>The sky it mirrors. Without it the water takes what the engine offers, which is blurred and ends in a line
    /// some 80 m away when the light bounces (<see cref="DaylightOptions.BouncedLight"/>).</summary>
    public Daylight? Sky { get; init; }

    /// <summary>Side of the square around the centre in which the depth is known, in metres.</summary>
    public float GroundSize { get; init; } = 320;
}

/// <summary>Water up to the horizon: waves, reflections, the ground shining through, foam along the shore.</summary>
public static class Water
{
    /// <param name="centre">The surface is finest here; put it where the player is.</param>
    public static MeshInstance3D AddWater(this Node parent, Vector2 centre, WaterOptions? options = null)
    {
        var o = options ?? new WaterOptions();
        const int around = 200, rings = 220;
        var points = new Vector3[(rings + 1) * around + 1];
        points[0] = Vector3.Zero;
        for (int r = 0; r <= rings; r++)
        {
            float t = (r + 1f) / (rings + 1), distance = 60 * t + (o.Radius - 60) * Mathf.Pow(t, 6);
            for (int a = 0; a < around; a++) points[1 + r * around + a] = new Vector3(distance, 0, 0).Rotated(Vector3.Up, a * Mathf.Tau / around);
        }
        var index = new List<int>();
        for (int a = 0; a < around; a++) index.AddRange([0, 1 + (a + 1) % around, 1 + a]);
        for (int r = 0; r < rings; r++)
            for (int a = 0; a < around; a++)
            {
                int i = 1 + r * around + a, j = 1 + r * around + (a + 1) % around;
                index.AddRange([i, j, i + around, j, j + around, i + around]);
            }
        var mesh = MeshArrays.ToMesh(MeshArrays.Create(points, Enumerable.Repeat(Vector3.Up, points.Length).ToArray(), [.. index]));

        var material = new ShaderMaterial { Shader = new Shader { Code = o.Sky == null ? Code : Code.Replace("specular_schlick_ggx;", "specular_schlick_ggx, ambient_light_disabled;\n#define OWN_SKY\n" + o.Sky.SkyFunction) } };
        o.Sky?.ShowSky(material);
        float way = Mathf.DegToRad(o.Direction);
        material.SetShaderParameter("way", new Vector2(Mathf.Sin(way), -Mathf.Cos(way)));
        material.SetShaderParameter("waves", o.Waves);
        material.SetShaderParameter("deep", o.Deep);
        material.SetShaderParameter("shallow", o.Shallow);
        material.SetShaderParameter("clarity", o.Clarity);
        material.SetShaderParameter("foam", o.Foam);
        if (o.Ground is { } ground)
        {
            const int side = 768;
            var heights = new float[side * side];
            var corner = centre - Vector2.One * o.GroundSize / 2;
            Parallel.For(0, side, y =>
            {
                for (int x = 0; x < side; x++) heights[y * side + x] = ground.Height(corner.X + (x + 0.5f) / side * o.GroundSize, corner.Y + (y + 0.5f) / side * o.GroundSize);
            });
            var image = Image.CreateFromData(side, side, false, Image.Format.Rf, System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(heights).ToArray());
            material.SetShaderParameter("ground_tex", ImageTexture.CreateFromImage(image));
            material.SetShaderParameter("ground_area", new Vector4(corner.X, corner.Y, o.GroundSize, o.GroundSize));
            material.SetShaderParameter("has_ground", true);
        }
        return parent.Add(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Position = new Vector3(centre.X, o.Level, centre.Y),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            GIMode = GeometryInstance3D.GIModeEnum.Disabled,
            ExtraCullMargin = 2,
        }, "Water");
    }

    private const string Code = """
        shader_type spatial;
        render_mode depth_draw_always, cull_back, specular_schlick_ggx;
        uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
        uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
        uniform vec2 way = vec2(0.0, 1.0);
        uniform float waves = 0.35;
        uniform vec3 deep : source_color;
        uniform vec3 shallow : source_color;
        uniform float clarity = 5.0;
        uniform float foam = 1.0;
        uniform bool has_ground = false;
        uniform sampler2D ground_tex : repeat_disable, filter_linear;
        uniform vec4 ground_area; // x, z, size x, size z
        varying vec3 world;
        #ifdef OWN_SKY
        varying flat vec3 sky_light; // on a level surface
        #endif

        // Sum of sharp-crested waves; each is shifted by the slope of the larger ones, which makes them look alive.
        float swell(vec2 p, int count) {
            float sum = 0.0, total = 0.0, k = 0.42, amp = 1.0, turn = 0.0, speed = 1.35;
            for (int i = 0; i < count; i++) {
                float a = sin(turn) * (i < 3 ? 0.45 : 1.6);
                vec2 dir = vec2(way.x * cos(a) - way.y * sin(a), way.x * sin(a) + way.y * cos(a));
                float x = dot(dir, p) * k - TIME * speed + turn * 7.0, w = exp(sin(x) - 1.0);
                p += dir * w * cos(x) * amp * 0.35 / k * 0.4;
                sum += w * amp;
                total += amp;
                amp *= 0.80;
                k *= 1.21;
                speed *= 1.085;
                turn += 1.713;
            }
            return sum / total;
        }

        """ + ShaderCode.Noise + """
        float net(vec2 p) { // the borders between bubbles: 1 on a thread, 0 in a hole
            vec2 cell = floor(p), f = fract(p);
            float first = 8.0, second = 8.0;
            for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) {
                vec2 o = vec2(float(x), float(y)), at = o + vec2(hash(cell + o), hash(cell + o + 57.0)) - f;
                float d = dot(at, at);
                if (d < first) { second = first; first = d; } else if (d < second) second = d;
            }
            return 1.0 - smoothstep(0.02, 0.30, sqrt(second) - sqrt(first));
        }
        float bottom(vec2 p) { return textureLod(ground_tex, (p - ground_area.xy) / ground_area.zw, 0.0).r; }
        float charted(vec2 p) { // 1 where the height of the ground is known
            vec2 rim = min(p - ground_area.xy, ground_area.xy + ground_area.zw - p);
            return smoothstep(1.0, 20.0, min(rim.x, rim.y));
        }

        void vertex() {
        #ifdef OWN_SKY
            sky_light = vec3(0.0);
            for (int i = 0; i < 12; i++) {
                float up = sqrt((float(i) + 0.5) / 12.0), a = float(i) * 2.39996;
                sky_light += min(sky_colour(vec3(cos(a) * sqrt(1.0 - up * up), up, sin(a) * sqrt(1.0 - up * up))), vec3(5.0)) / 12.0;
            }
        #endif
            world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            float near = 1.0 - smoothstep(60.0, 320.0, distance(world, CAMERA_POSITION_WORLD));
            if (near > 0.0) {
                float deepness = has_ground ? mix(1.0, smoothstep(0.0, 1.6, world.y - bottom(world.xz)), charted(world.xz)) : 1.0;
                float rise = (swell(world.xz, 10) - 0.4) * waves * 2.0 * mix(0.12, 1.0, deepness) + 0.035 * sin(TIME * 0.8 + value(world.xz * 0.11) * 7.0) * (1.0 - deepness);
                VERTEX.y += rise * near;
                world.y += rise * near;
            }
        }

        void fragment() {
            float far = length(VERTEX);
            int count = far < 60.0 ? 26 : far < 300.0 ? 20 : 13;
            float e = clamp(far * 0.0016, 0.02, 1.5);
            float h0 = swell(world.xz, count);
            vec2 slope = vec2(swell(world.xz + vec2(e, 0.0), count) - h0, swell(world.xz + vec2(0.0, e), count) - h0) / e * waves * 2.0;
            // Waves too small to see far away turn into a rougher surface.
            float calm = smoothstep(30.0, 900.0, far);
            slope *= mix(1.0, 0.22, calm);
            vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));

            vec2 uv = SCREEN_UV + n.xz * 0.045 / (1.0 + far * 0.03);
            vec4 q = INV_PROJECTION_MATRIX * vec4(uv * 2.0 - 1.0, textureLod(depth_map, uv, 0.0).r, 1.0);
            if (-q.z / q.w < -VERTEX.z) { // something in front of the water: no bending
                uv = SCREEN_UV;
                q = INV_PROJECTION_MATRIX * vec4(uv * 2.0 - 1.0, textureLod(depth_map, uv, 0.0).r, 1.0);
            }
            // Light bends down in the water: one sees what lies below a point, not what is far behind it.
            float known = has_ground ? charted(world.xz) : 0.0, depth = 0.0;
            if (known > 0.0) {
                depth = max(0.0, world.y - bottom(world.xz));
                vec3 ray = refract(normalize(world - CAMERA_POSITION_WORLD), n, 0.75);
                vec4 spot = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world + ray * depth / max(0.4, -ray.y), 1.0);
                vec2 at = mix(uv, 1.0 - abs(1.0 - abs(spot.xy / spot.w * 0.5 + 0.5)), known); // folded back at the rim of the screen
                vec4 p = INV_PROJECTION_MATRIX * vec4(at * 2.0 - 1.0, textureLod(depth_map, at, 0.0).r, 1.0);
                if (-p.z / p.w > -VERTEX.z - 0.3) {
                    uv = at;
                    q = p;
                }
            }
            vec3 ground = q.xyz / q.w;
            float path = max(0.0, length(ground) - far);
            float contact = max(0.0, world.y - (INV_VIEW_MATRIX * vec4(ground, 1.0)).y), below = contact;
            if (known > 0.0) {
                below = mix(contact, depth, known);
                path = mix(path, min(path, depth * 1.5 + 0.02), known);
            }
            vec3 through = exp(-path / clarity * vec3(2.6, 0.72, 0.62));
            float open = 1.0 - exp(-below / (clarity * 0.55));
            vec3 body = mix(shallow, deep, open);

            // Foam: waves break, run up the beach with a sharp front and leave torn threads behind.
            float white = 0.0;
            if (foam > 0.0 && below < 3.0 && far < 260.0) {
                vec2 fp = world.xz + way * TIME * 0.10;
                fp += 0.35 * vec2(value(fp * 0.9), value(fp * 0.9 + 31.0));
                float threads = max(net(fp * 1.5), 0.8 * net(fp * 4.3 + 9.0)), grain = value(fp * 17.0) * 0.5 + value(fp * 41.0) * 0.5;
                float along = value(world.xz * 0.11) * 1.1 + value(world.xz * 0.45) * 0.28;
                float since = fract(below * 0.62 + TIME * 0.13 + along);
                float fresh = exp(-since * 6.5) * smoothstep(0.0, 0.035, since) * (1.0 - smoothstep(0.7, 1.9, below)) * smoothstep(0.25, 0.6, value(world.xz * 0.23 + TIME * 0.05) + 0.25);
                float left = 0.42 * exp(-below * 1.9) * smoothstep(0.3, 0.75, value(world.xz * 0.6 + TIME * 0.03));
                float edge = 1.0 - smoothstep(0.012, 0.05, min(below, contact) + 0.03 * (1.0 - threads) - 0.01);
                white = smoothstep(1.0, 0.45, 1.0 - fresh + (1.0 - threads) * 0.55 + (1.0 - grain) * 0.18);
                white = max(white, left * threads * (0.6 + 0.8 * grain));
                white = max(white, edge * (0.35 + 0.5 * threads));
                white = clamp(white, 0.0, 0.92) * foam * (1.0 - smoothstep(90.0, 260.0, far));
            }

            float facing = clamp(dot(normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz), normalize(-VERTEX)), 0.0, 1.0);
            float mirror = 0.02 + 0.98 * pow(1.0 - facing, 5.0);
            vec3 seen = textureLod(screen, uv, 0.0).rgb;
            ALBEDO = mix(body * (1.0 - through.g * 0.96), vec3(0.80, 0.83, 0.84), white);
            EMISSION = seen * through * (1.0 - mirror) * (1.0 - white);
            NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
            ROUGHNESS = mix(mix(0.05, 0.26, calm), 0.9, white);
            SPECULAR = 0.5;
        #ifdef OWN_SKY
            vec3 d = reflect(normalize(world - CAMERA_POSITION_WORLD), n), glow = vec3(0.0);
            for (int i = 0; i < 4; i++) { // rough water smears the picture upwards
                float up = abs(d.y) + ROUGHNESS * 0.5 * float(i);
                glow += min(sky_colour(normalize(vec3(d.x, up, d.z))), vec3(5.0)) * 0.25;
            }
            EMISSION += glow * mirror * (1.0 - white) + ALBEDO * sky_light;
        #endif
        }
        """;
}
