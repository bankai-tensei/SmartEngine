using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// Air and clouds, computed once by the graphics card, a strip per frame, into a panorama; afterwards the sky costs next to
/// nothing. The panorama is kept for the next view of the game.
/// </summary>
internal sealed class ComputedSky : ISkyPicture
{
    private const int Width = 6144, Height = 1536, Strips = 24;

    private static SubViewport? _picture;
    private static DaylightOptions? _pictureOf;
    private static ShaderMaterial? _shows; // the material of the current view
    private static int _strip;

    /// <param name="sunLight">Energy of the sun, for the painted sky of <see cref="DaylightOptions.Anime"/>.</param>
    public ComputedSky(Node root, DaylightOptions options, float sunLight)
    {
        ToSun = Daylight.Direction(Mathf.DegToRad(options.SunDirection), Mathf.DegToRad(options.SunHeight));
        if (_picture == null || _pictureOf != options)
        {
            _picture?.QueueFree();
            _picture = Draw(root, options);
        }
        Material = _shows = new ShaderMaterial { Shader = new Shader { Code = Code } };
        Material.SetShaderParameter("panorama", _picture.GetTexture());
        Material.SetShaderParameter("painted", options.Anime ? sunLight : 0);
    }

    public Vector3 ToSun { get; }
    public ShaderMaterial Material { get; }
    public string Function => Look;
    public IReadOnlyList<string> Uniforms { get; } = ["panorama", "painted"];
    public bool Ready => _strip > Strips;

    public bool SameAs(ISkyPicture? other) => other is ComputedSky;

    private SubViewport Draw(Node root, DaylightOptions o)
    {
        var view = new SubViewport
        {
            Name = "SkyPanorama",
            Size = new Vector2I(Width, Height),
            Disable3D = true,
            UseHdr2D = true,
            RenderTargetClearMode = SubViewport.ClearMode.Never,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        var material = new ShaderMaterial { Shader = new Shader { Code = DrawingCode } };
        material.SetShaderParameter("noise", CloudNoise());
        material.SetShaderParameter("to_sun", ToSun);
        material.SetShaderParameter("cover", o.Clouds);
        material.SetShaderParameter("seed", o.CloudSeed);
        material.SetShaderParameter("haze", o.Haze);
        var strip = view.Add(new ColorRect { Material = material, Size = new Vector2(Width / Strips, Height) });
        (_pictureOf, _strip) = (o, 0);
        var tree = root.GetTree();
        tree.Root.CallDeferred(Node.MethodName.AddChild, view); // outlives this view of the game: the next one uses it again
        void Next()
        {
            if (!GodotObject.IsInstanceValid(view) || _picture != view)
            {
                tree.ProcessFrame -= Next;
                return;
            }
            if (!view.IsInsideTree() || !RenderingServer.RenderLoopEnabled) return;
            strip.Position = new Vector2(Width / Strips * Math.Min(_strip, Strips - 1), 0);
            if (_strip++ < Strips) return;
            view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            // The light from the sky is computed again when its material changes.
            if (GodotObject.IsInstanceValid(_shows)) _shows.SetShaderParameter("ready", 1.0f);
            tree.ProcessFrame -= Next;
        }
        tree.ProcessFrame += Next;
        return view;
    }

    /// <summary>Seamless billows (red) and wisps (green), 64 x 64 x 64.</summary>
    private static ImageTexture3D CloudNoise()
    {
        const int n = 64;
        var random = new Random(3);
        var points = new[] { 4, 8, 16, 32 }.Select(f => Enumerable.Range(0, f * f * f * 3).Select(_ => random.NextSingle()).ToArray()).ToArray();
        float Billow(float x, float y, float z, int octave)
        {
            int f = 4 << octave;
            var p = points[octave];
            (x, y, z) = (x * f, y * f, z * f);
            int a = (int)x, b = (int)y, c = (int)z;
            float nearest = 9;
            for (int k = c - 1; k <= c + 1; k++)
                for (int j = b - 1; j <= b + 1; j++)
                    for (int i = a - 1; i <= a + 1; i++)
                    {
                        int q = (((k + f) % f * f + (j + f) % f) * f + (i + f) % f) * 3;
                        float dx = i + p[q] - x, dy = j + p[q + 1] - y, dz = k + p[q + 2] - z;
                        nearest = Math.Min(nearest, dx * dx + dy * dy + dz * dz);
                    }
            return 1 - Math.Min(1, MathF.Sqrt(nearest));
        }
        var slices = new Image[n];
        Parallel.For(0, n, z =>
        {
            var bytes = new byte[n * n * 2];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n, w = (z + 0.5f) / n;
                    float b0 = Billow(u, v, w, 0), b1 = Billow(u, v, w, 1), b2 = Billow(u, v, w, 2), b3 = Billow(u, v, w, 3);
                    bytes[(y * n + x) * 2] = (byte)(255 * (b0 * 0.6f + b1 * 0.28f + b2 * 0.12f));
                    bytes[(y * n + x) * 2 + 1] = (byte)(255 * (b1 * 0.45f + b2 * 0.33f + b3 * 0.22f));
                }
            slices[z] = Image.CreateFromData(n, n, false, Image.Format.Rg8, bytes);
        });
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.Rg8, n, n, n, false, new Godot.Collections.Array<Image>(slices));
        return texture;
    }

    private const string Look = """
        uniform sampler2D panorama : filter_linear, repeat_enable;
        uniform float painted = 0.0; // 0: as computed, else the light that shows as white

        vec3 sky_colour(vec3 d) {
            float up = clamp(d.y, 0.0, 1.0);
            vec2 uv = vec2(atan(d.x, -d.z) / TAU + 0.5, 1.0 - sqrt(asin(up) / (PI * 0.5)));
            uv.y = clamp(uv.y, 0.0005, 0.9995);
            vec3 c = textureLod(panorama, uv, 0.0).rgb;
            if (painted > 0.0) { // deep blue, and clouds that are white instead of lit by a sun as bright as in a photo
                c = painted * (1.0 - exp(-c * 2.1 / painted));
                c = max(vec3(0.0), mix(vec3(dot(c, vec3(0.3, 0.6, 0.1))), c, 1.45));
            }
            return c;
        }
        """;

    private const string Code = "shader_type sky;\n" + Look + """

        uniform float ready = 0.0;

        void sky() {
            vec3 d = EYEDIR;
            vec3 c = sky_colour(d);
            if (ready < 0.5) c = max(c, vec3(0.05));
            // Below the horizon: what the ground throws back.
            c *= mix(1.0, 0.32, smoothstep(0.0, -0.08, d.y));
            if (!AT_CUBEMAP_PASS && LIGHT0_ENABLED && d.y > 0.0) {
                float a = acos(clamp(dot(d, LIGHT0_DIRECTION), -1.0, 1.0));
                c += LIGHT0_COLOR * (smoothstep(0.0052, 0.0043, a) * 40.0 + 0.35 * exp(-a * 22.0));
            }
            COLOR = c;
        }
        """;

    /// <summary>Panorama of the upper half of the sky; rows are denser near the horizon. Single scattering in the air and a
    /// march through a layer of cumulus clouds.</summary>
    private const string DrawingCode = """
        shader_type canvas_item;
        render_mode unshaded, blend_disabled;
        uniform sampler3D noise : repeat_enable, filter_linear;
        uniform vec3 to_sun;
        uniform float cover = 0.45;
        uniform float seed = 1.0;
        uniform float haze = 0.35;

        const float R = 6360000.0;
        const float BASE = 1150.0;
        const float TOP = 4300.0;

        float reach(float height, float up, float radius) { // from a height above the ground to a sphere around the earth
            float b = (R + height) * up, c = (R + height) * (R + height) - radius * radius;
            return -b + sqrt(max(0.0, b * b - c));
        }

        vec3 air(vec3 d, float mu, out vec3 clear) {
            vec3 rayleigh = vec3(5.8, 13.5, 33.1) * 1e-6, ozone = vec3(0.65, 1.88, 0.085) * 1e-6;
            float mie = mix(3.0, 22.0, haze) * 1e-6;
            float len = reach(10.0, max(d.y, 0.0), R + 60000.0), dt = len / 24.0;
            vec3 sum_r = vec3(0.0), sum_m = vec3(0.0), again = vec3(0.0), depth = vec3(0.0);
            for (int i = 0; i < 24; i++) {
                float t = (float(i) + 0.5) * dt, h = sqrt((R + 10.0) * (R + 10.0) + t * t + 2.0 * (R + 10.0) * t * d.y) - R;
                float dr = exp(-h / 8000.0) * dt, dm = exp(-h / 1300.0) * dt, oz = max(0.0, 1.0 - abs(h - 25000.0) / 15000.0) * dt;
                depth += rayleigh * dr + mie * 1.1 * dm + ozone * oz;
                float ls = reach(h, to_sun.y, R + 60000.0) / 6.0, lr = 0.0, lm = 0.0;
                for (int k = 0; k < 6; k++) {
                    float s = (float(k) + 0.5) * ls, lh = sqrt((R + h) * (R + h) + s * s + 2.0 * (R + h) * s * to_sun.y) - R;
                    lr += exp(-lh / 8000.0) * ls;
                    lm += exp(-lh / 1300.0) * ls;
                }
                vec3 seen = exp(-depth - rayleigh * lr - mie * 1.1 * lm);
                sum_r += seen * dr;
                sum_m += seen * dm;
                again += exp(-0.3 * (depth + rayleigh * lr + mie * 1.1 * lm)) * (rayleigh * dr + mie * dm);
            }
            clear = exp(-depth);
            float g = 0.76, pr = 0.0597 * (1.0 + mu * mu), pm = 0.1194 * (1.0 - g * g) * (1.0 + mu * mu) / ((2.0 + g * g) * pow(1.0 + g * g - 2.0 * g * mu, 1.5));
            // Light scattered more than once is close to even in all directions.
            return 19.0 * (sum_r * rayleigh * pr + sum_m * mie * pm + again * vec3(0.034, 0.036, 0.040));
        }

        float density(vec3 p, float h, bool fine) {
            vec2 q = p.xz / 30000.0 + seed * vec2(0.37, 0.71);
            float field = texture(noise, vec3(q, 0.13 * seed)).r * 0.65 + texture(noise, vec3(q * 2.7 + 0.4, 0.6)).r * 0.35;
            float mass = smoothstep(0.80 - 0.50 * cover, 0.98 - 0.45 * cover, field);
            if (mass <= 0.0) return 0.0;
            float billow = texture(noise, p / vec3(5200.0, 4200.0, 5200.0)).r;
            float d = mass * 1.3 - 0.12 - h * 1.05 + (billow - 0.62) * 1.7 * smoothstep(0.0, 0.35, mass);
            d = min(d, 1.0) * smoothstep(0.0, 0.06, h);
            if (d <= 0.0) return 0.0;
            if (fine) {
                // Single flakes far away would only be specks.
                float near = 1.0 - smoothstep(6000.0, 22000.0, length(p.xz));
                float wisp = mix(texture(noise, p / 1300.0).g, texture(noise, p / 340.0).g, 0.3 * near);
                d -= (1.0 - wisp) * 0.62 * (1.0 - smoothstep(0.15, 0.95, d)) + 0.02;
            }
            return clamp((d - 0.03) * 1.6, 0.0, 1.0);
        }

        float hg(float mu, float g) { return 0.0796 * (1.0 - g * g) / pow(1.0 + g * g - 2.0 * g * mu, 1.5); }

        void fragment() {
            float v = 1.0 - SCREEN_UV.y, el = v * v * PI * 0.5, az = (SCREEN_UV.x - 0.5) * TAU;
            vec3 d = vec3(sin(az) * cos(el), sin(el), -cos(az) * cos(el));
            float mu = dot(d, to_sun);
            vec3 clear, sky = air(d, mu, clear), unused;
            vec3 zenith = air(vec3(0.0, 1.0, 0.0), to_sun.y, unused);
            vec3 sun = vec3(1.0, 0.95, 0.87) * 2.9;

            float t0 = reach(10.0, d.y, R + BASE), t1 = min(reach(10.0, d.y, R + TOP), t0 + 14000.0);
            const int STEPS = 180;
            float dt = (t1 - t0) / float(STEPS), through = 1.0, far = 0.0, weight = 0.0;
            float jitter = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
            vec3 light = vec3(0.0);
            if (t0 < 90000.0) for (int i = 0; i < STEPS && through > 0.01; i++) {
                float t = t0 + (float(i) + jitter) * dt;
                vec3 p = d * t;
                float alt = p.y + t * t / (2.0 * R) * (1.0 - d.y * d.y), h = (alt - BASE) / (TOP - BASE);
                p.y = alt;
                float rho = density(p, h, true);
                if (rho <= 0.001) continue;
                float tau = 0.0, s = 25.0;
                vec3 q = p;
                for (int k = 0; k < 6; k++) {
                    q += to_sun * s;
                    float qh = (q.y - BASE) / (TOP - BASE);
                    if (qh > 1.0) break;
                    tau += density(q, qh, k < 2) * s;
                    s *= 1.75;
                }
                tau *= 0.035;
                vec3 lit = vec3(0.0);
                float a = 1.0, b = 1.0, c = 1.0;
                for (int k = 0; k < 4; k++) { // light scattered again and again goes deeper and more evenly
                    lit += a * exp(-tau * b) * mix(hg(mu, 0.75 * c), hg(mu, -0.2 * c), 0.35);
                    a *= 0.62;
                    b *= 0.32;
                    c *= 0.5;
                }
                vec3 glow = sun * lit * 6.2 + zenith * mix(0.55, 1.35, h) + vec3(0.10, 0.11, 0.11) * (1.0 - h);
                float step_through = exp(-rho * 0.045 * dt);
                light += glow * through * (1.0 - step_through);
                far += t * through * (1.0 - step_through);
                weight += through * (1.0 - step_through);
                through *= step_through;
            }
            float body = 1.0 - through;
            if (weight > 0.0) {
                float air_between = 1.0 - exp(-(far / weight) / mix(60000.0, 26000.0, haze));
                light = mix(light, sky * body, air_between);
            }
            // Thin ice clouds, far above.
            vec2 c = d.xz / (d.y + 0.12) * 0.16 + seed;
            float veil = texture(noise, vec3(c.x * 0.6 + c.y * 0.25, c.y * 2.6 - c.x * 0.5, 0.3)).g * texture(noise, vec3(c * 0.4, 0.8)).r;
            veil = smoothstep(0.33, 0.75, veil) * 0.4 * smoothstep(0.03, 0.3, d.y);
            sky = mix(sky, sun * 0.33, veil);
            COLOR = vec4(sky * through + light, 1.0);
        }
        """;
}
