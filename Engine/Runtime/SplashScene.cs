using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// What <see cref="EngineSplash"/> shows: a prompt is typed, its cursor stands up and becomes the player, and the world it runs through is the logo.
/// Everything is a function of the time, so any moment can be drawn on its own.
/// </summary>
internal sealed class SplashScene
{
    public const float Length = 4.6f;
    private const float LetterHeight = 3.4f, RowGap = 2.6f, Space = 1.3f, Tile = 2.6f;
    private const string Prompt = "make a game";
    private const float TypeFrom = 0.3f, TypeTo = 0.95f, Enter = 1.12f, Slam = 2.72f;
    private static readonly Color Paper = new("eef1f4"), Ink = new("14171c"), Accent = new("1f5bff");

    private sealed record Letter(MeshInstance3D Node, Vector3 At, Vector3 Center, float Rise);
    private sealed record Hop(float Time, Vector3 At);

    private readonly List<Letter> _letters = [];
    private readonly List<Hop> _hops = [];
    private readonly MultiMesh _tiles;
    private readonly float[] _tileData; // of all tiles in one piece: thousands of single calls per frame would be slow
    private bool _still;
    private readonly List<(float X, float Z, float FromStart, float FromSlot, float Hill, float Calm, float Shade, Color Done)> _ground = [];
    private readonly List<(Vector3 At, float Size)> _trees = [];
    private readonly MultiMesh _leaves, _trunks;
    private readonly Node3D _hero;
    private readonly Godot.Environment _sky;
    private readonly DirectionalLight3D _sun;
    private readonly StandardMaterial3D _paint;
    private static readonly float[] Cam = [12, 44, 60, 13.5f, 6, 64]; // the last shot: pitch, field of view, distance, height and depth to look at, tilt of the title
    private readonly StandardMaterial3D _heroPaint;
    private readonly Label3D _text;
    private readonly Camera3D _camera;
    private readonly OmniLight3D _glow;
    private readonly float _textLeft, _advance;
    private readonly Vector3 _slot, _middle;

    public SplashScene(Node3D root)
    {
        root.Add(new WorldEnvironment { Environment = _sky = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Paper,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("c9d8ee"), AmbientLightEnergy = 0.55f,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color("5b8fd6"), SkyHorizonColor = new Color("ffffff"), GroundHorizonColor = new Color("ffffff"), GroundBottomColor = new Color("aeb8c6") } },
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Linear,
            SsaoEnabled = true, SsaoRadius = 2.2f, SsaoIntensity = 2.4f,
            GlowEnabled = true, GlowIntensity = 0.5f, GlowBloom = 0, GlowHdrThreshold = 1.1f,
            FogEnabled = true, FogMode = Godot.Environment.FogModeEnum.Depth, FogLightColor = Paper, FogDepthBegin = 105, FogDepthEnd = 230, FogDensity = 1, FogSunScatter = 0,
        } });
        _sun = root.Add(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-38, -52, 0), LightColor = new Color("fff3e0"), LightEnergy = 0.95f, ShadowEnabled = true,
            LightAngularDistance = 0.6f, DirectionalShadowMaxDistance = 220, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
        });

        _paint = new StandardMaterial3D { AlbedoColor = new Color("262b35"), Roughness = 0.3f, MetallicSpecular = 0.7f };
        var side = new StandardMaterial3D { AlbedoColor = new Color("262b35"), Roughness = 0.35f, MetallicSpecular = 0.6f };
        float Row(string word, float z, Func<int, float, float> rise)
        {
            float x = 0;
            for (int i = 0; i < word.Length; i++)
            {
                var g = SplashLetters.Get(word[i]);
                var center = new Vector3(x + g.Width / 2, 0, z + 5);
                if (word[i] == 'I') _letters.Add(null!);
                else
                {
                    var node = root.Add(new MeshInstance3D { Mesh = SplashLetters.Solid(g, LetterHeight, 0.05f, 0.34f), Position = new Vector3(x, 0, z) });
                    node.SetSurfaceOverrideMaterial(0, _paint);
                    node.SetSurfaceOverrideMaterial(1, side);
                    _letters.Add(new Letter(node, node.Position, center, rise(i, center.X)));
                }
                x += g.Width + Space;
            }
            return x - Space;
        }
        float[] steps = [1.42f, 1.62f, 1.8f, 1.98f, 2.16f];
        float width = Row("SMART", 0, (i, _) => steps[i]);
        float slotX = "ENG".Sum(c => SplashLetters.Get(c).Width + Space) + 1.5f;
        Row("ENGINE", 10 + RowGap, (_, x) => Slam + Mathf.Abs(x - slotX) * 0.006f);
        _slot = new Vector3(slotX, 0, 15 + RowGap);
        _middle = new Vector3(width / 2, 0, 10 + RowGap / 2);

        // The prompt: monospaced, so the cursor knows where every character ends.
        var font = new SystemFont { FontNames = ["Cascadia Mono", "Consolas", "monospace"], FontWeight = 600 };
        const int size = 200;
        _advance = font.GetStringSize("m", HorizontalAlignment.Left, -1, size).X * 0.055f;
        _textLeft = _middle.X - (Prompt.Length * _advance + 3) / 2;
        _text = root.Add(new Label3D
        {
            Font = font, FontSize = size, PixelSize = 0.055f, OutlineSize = 0, Modulate = Ink, HorizontalAlignment = HorizontalAlignment.Left,
            Position = new Vector3(_textLeft, 0.06f, _middle.Z), RotationDegrees = new Vector3(-90, 0, 0), Shaded = false,
        });

        _heroPaint = new StandardMaterial3D { AlbedoColor = Accent, Roughness = 0.35f, EmissionEnabled = true, Emission = Accent };
        _hero = root.Add(new Node3D());
// Two halves, back to back: it turns over in the air and is seen from all sides.
        var half = SplashLetters.Solid(SplashLetters.Get('I'), 1.5f, 0, 0.28f);
        _hero.Add(new MeshInstance3D { Mesh = half, MaterialOverride = _heroPaint, Position = new Vector3(-1.5f, 0, -5) });
        _hero.Add(new MeshInstance3D { Mesh = half, MaterialOverride = _heroPaint, Position = new Vector3(1.5f, 0, -5), RotationDegrees = new Vector3(0, 0, 180) });
        _glow = root.Add(new OmniLight3D { LightColor = Accent, OmniRange = 16, LightEnergy = 0, LightSpecular = 0, ShadowEnabled = false });

        _hops.Add(new Hop(Enter, new Vector3(CaretX(Prompt.Length), 0, _middle.Z)));
        for (int i = 0; i < 5; i++) _hops.Add(new Hop(steps[i], _letters[i].Center + Vector3.Up * LetterHeight));
        _hops.Add(new Hop(Slam, _slot));

        // The ground: a page of square tiles that turns into terrain away from the words.
        var noise = new FastNoiseLite { Seed = 7, Frequency = 0.028f };
        for (int j = -74; j < 20; j++)
        for (int i = -56; i < 78; i++)
        {
            float x = (i + 0.5f) * Tile, z = (j + 0.5f) * Tile;
            float away = new Vector2(Mathf.Max(0, Mathf.Abs(x - _middle.X) - width / 2 - 3), Mathf.Max(0, Mathf.Abs(z - _middle.Z) - 14.5f)).Length();
            float land = noise.GetNoise2D(x, z), hill = Mathf.Max(0, land + 0.12f) * Mathf.SmoothStep(3, 34, away) * 26 + Mathf.SmoothStep(20, 90, away) * 5
                + Mathf.SmoothStep(-45, -130, z) * Mathf.Max(0, 0.55f + noise.GetNoise2D(x * 0.8f + 500, z * 0.8f)) * 36;
            bool water = land < -0.1f && away > 4 && hill < 3.5f;
            if (water) hill = -1.3f;
            uint h = (uint)(i * 73856093 ^ j * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            float step = Mathf.Round(hill / 0.9f) * 0.9f, chance = (h % 1000) / 1000f;
            _ground.Add((x, z, new Vector2(x - _hops[0].At.X, z - _hops[0].At.Z).Length(), new Vector2(x - _slot.X, z - _slot.Z).Length(), step, Mathf.SmoothStep(0, 7, away), chance, new Color(
                water ? "2fa9d6" : step > 23 ? "ffffff" : step > 13 ? "8d93a6" : step > 6.5f ? "4f9a62" : step > 0.5f ? "66b35c" : "93c965")));
            if (!water && !(z > 20 && z < 46 && Mathf.Abs(x - _middle.X) < 31) && away > 2.5f && step < 13 && chance > (step > 0.5f ? 0.8f : 0.88f)) _trees.Add((new Vector3(x, step, z), 0.75f + (h >> 12) % 100 / 160f));
        }
        _tiles = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = new Vector3(Tile - 0.07f, 30, Tile - 0.07f) }, InstanceCount = _ground.Count };
        _tileData = new float[_ground.Count * 16];
        root.Add(new MultiMeshInstance3D { Multimesh = _tiles, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.95f } });

        MultiMesh Many(Mesh mesh, string color)
        {
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = _trees.Count };
            root.Add(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(color), Roughness = 0.9f } });
            return many;
        }
        _leaves = Many(new CylinderMesh { TopRadius = 0, BottomRadius = 1.35f, Height = 4.6f, RadialSegments = 6, Rings = 0 }, "1f6b4f");
        _trunks = Many(new BoxMesh { Size = new Vector3(0.5f, 1.4f, 0.5f) }, "6b4a38");

        _camera = root.Add(new Camera3D { Fov = 28, Near = 1, Far = 400 });
        _camera.MakeCurrent();
    }

    private float CaretX(int typed) => _textLeft + typed * _advance + 1.9f;
    private static float Part(float t, float from, float to) => Mathf.Clamp((t - from) / (to - from), 0, 1);
    private static float Smooth(float x) => x * x * x * (x * (x * 6 - 15) + 10);
    private static float Spring(float x) => x <= 0 ? 0 : 1 - Mathf.Exp(-7 * x) * Mathf.Cos(13 * x);

    private static float Wave(float distance, float t, float from, float speed, float height)
    {
        float s = (t - from) - distance / speed;                       // seconds since the front passed
        return s <= 0 ? 0 : height * Mathf.Exp(-4.2f * s) * Mathf.Sin(s * 11) * Mathf.Exp(-distance * 0.012f);
    }

    public void Show(float t)
    {
        bool still = t > Slam + 3; // the ground and the trees have settled
        if (!still || !_still) ShowWorld(t);
        _still = still;

        // The landing kicks the words up: they turn to the player as one title.
        float kick = t - Slam - 0.12f, stand = kick <= 0 ? 0 : 1 - Mathf.Exp(-6.5f * kick) * (Mathf.Cos(7 * kick) + 0.9f * Mathf.Sin(7 * kick));
        var pivot = new Vector3(0, 0, 20 + RowGap);
        var title = new Transform3D(Basis.Identity, pivot + new Vector3(0, 1.2f * stand, 0)) * new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(Cam[5]) * stand), Vector3.Zero) * new Transform3D(Basis.Identity, -pivot);
        foreach (var letter in _letters)
        {
            if (letter == null) continue;
            float up = Spring((t - letter.Rise + 0.03f) * 1.5f);
            letter.Node.Visible = up > 0.001f;
            letter.Node.Transform = title * new Transform3D(Basis.FromScale(new Vector3(1, Mathf.Max(0.001f, up), 1)), letter.At);
        }

        int typed = Mathf.Clamp(Mathf.FloorToInt(Part(t, TypeFrom, TypeTo) * Prompt.Length + 0.001f), 0, Prompt.Length);
        _text.Text = Prompt[..typed];
        _text.Modulate = new Color(Ink, 1 - Part(t, Enter, Enter + 0.12f));
        _text.Visible = t < Enter + 0.12f;
        float day = Smooth(Part(t, Slam, Slam + 0.7f));
        _sky.BackgroundColor = _sky.FogLightColor = Paper.Lerp(new Color("a9d3f2"), day);
        _sun.LightColor = new Color("fff3e0").Lerp(new Color("ffe4bd"), day);
        _sun.LightEnergy = Mathf.Lerp(0.95f, 1.35f, day);
        _sky.AmbientLightEnergy = Mathf.Lerp(0.55f, 0.6f, day);
        _paint.AlbedoColor = new Color("262b35").Lerp(new Color("d3e0f3"), day);
        ShowHero(t, typed);
        if (t >= Slam) _hero.Transform = title * _hero.Transform;
        ShowCamera(t);
    }

    private void ShowWorld(float t)
    {
        for (int i = 0; i < _ground.Count; i++)
        {
            var g = _ground[i];
            float d = g.FromStart, e = g.FromSlot;
            float grown = Spring((t - Enter - d / 75) * 1.3f);
            float y = g.Hill * grown + Wave(d, t, Enter, 75, 3.2f) + Wave(e, t, Slam, 80, 3.2f) * (0.12f + 0.88f * g.Calm);
            float shade = 1 - 0.07f * g.Shade * grown, done = Mathf.SmoothStep(0, 0.16f, t - Slam - e / 80);
            var color = new Color(0.93f * shade, 0.945f * shade, 0.96f * shade).Lerp(g.Done * new Color(shade, shade, shade), done);
            // Three rows of the transform, then the colour.
            var data = _tileData.AsSpan(i * 16, 16);
            (data[0], data[5], data[10]) = (1, 1, 1);
            (data[3], data[7], data[11]) = (g.X, y - 15, g.Z);
            (data[12], data[13], data[14], data[15]) = (color.R, color.G, color.B, 1);
        }
        _tiles.Buffer = _tileData;
        for (int i = 0; i < _trees.Count && (t >= Slam || t == 0); i++) // invisibly small until then
        {
            var (at, size) = _trees[i];
            float s = Mathf.Max(0.0001f, size * Spring((t - Slam - 0.1f - new Vector2(at.X - _slot.X, at.Z - _slot.Z).Length() / 80) * 1.4f));
            _trunks.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * s), at + new Vector3(0, 0.6f * s, 0)));
            _leaves.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * s), at + new Vector3(0, 3.4f * s, 0)));
        }
    }

    private void ShowHero(float t, int typed)
    {
        Vector3 at;
        float lie = 0, stretch = 1, spin = 0, lean = 0;                          // lie: 0 flat on the page, 1 standing
        if (t < Enter)
        {
            at = new Vector3(CaretX(typed), 0, _middle.Z);
            float press = Mathf.Sin(Mathf.Pi * Part(t, Enter - 0.14f, Enter));
            stretch = 1 - 0.3f * press;
        }
        else
        {
            int k = _hops.FindLastIndex(h => t >= h.Time);
            var a = _hops[k];
            if (k == _hops.Count - 1)
            {
                at = a.At + Vector3.Up * (LetterHeight - 0.9f);
                float s = t - Slam;
                at.Y += -1.6f * Mathf.Exp(-9 * s) * Mathf.Cos(22 * s);
            }
            else
            {
                var b = _hops[k + 1];
                float u = Part(t, a.Time, b.Time), lift = k == 0 ? 13 : k == _hops.Count - 2 ? 11 : 5.5f;
                float floorA = k == 0 ? 0 : a.At.Y, floorB = k + 1 == _hops.Count - 1 ? LetterHeight - 0.9f : b.At.Y;
                at = a.At.Lerp(b.At, u);
                at.Y = Mathf.Lerp(floorA, floorB, u) + 4 * lift * u * (1 - u);
                lie = 1;
                float turn = Smooth(Mathf.Min(1, u * 1.15f));
                if (k == 0) lie = turn;
                if (k == _hops.Count - 2) { lie = 1 - turn; spin = -Mathf.Tau * turn; }
                float squash = Mathf.Exp(-u * 9) + Mathf.Exp(-(1 - u) * 16) * 0.5f;
                if (k is > 0 && k < _hops.Count - 2) lean = -0.22f * Mathf.Sin(Mathf.Pi * u);
                stretch = k == 0 ? 1 : 1 - 0.34f * squash + 0.16f * Mathf.Sin(Mathf.Pi * u);
                at.Y += 5 * stretch * lie;
            }
        }
        float wide = 1 / Mathf.Sqrt(stretch);
        _hero.Transform = new Transform3D(new Basis(Vector3.Back, lean) * new Basis(Vector3.Right, lie * Mathf.Pi / 2 + spin) * Basis.FromScale(new Vector3(wide, wide, stretch)), at);
        if (t < Enter) _hero.Position += Vector3.Up * (-1.42f);        // only its face shows: a flat mark on the page
        bool on = t < TypeFrom ? t is < 0.1f or > 0.2f : t < Slam + 0.75f || (t - Slam - 0.75f) % 0.9f > 0.4f;
        float power = t >= Slam ? 0.55f + 2.2f * Mathf.Exp(-(t - Slam) * 5) : 0.45f;
        _hero.Visible = t >= TypeFrom || on;
        _heroPaint.EmissionEnergyMultiplier = on ? power : 0.02f;
        _glow.Position = _hero.Position + new Vector3(0, 3, 0);
        _glow.LightEnergy = t < Enter ? 0 : (on ? 1 : 0) * (1.2f + 5 * Mathf.Exp(-Mathf.Max(0, t - Slam) * 5) * (t >= Slam ? 1 : 0));
    }

    private void ShowCamera(float t)
    {
        // Straight down on a page, then low behind the runner, then out to the whole logo with the world behind it.
        float dive = Smooth(Part(t, Enter - 0.05f, 1.75f)), rise = Smooth(Part(t, 1.95f, Slam + 0.6f));
        var run = new Vector3(Mathf.Lerp(8, 42, Part(t, 1.3f, 2.3f)), 6.5f, 6);
        var look = _middle.Lerp(run, dive).Lerp(_middle + new Vector3(0, Cam[3], Cam[4]), rise);
        float pitch = Mathf.Lerp(Mathf.Lerp(90, 27, dive), Cam[0], rise), yaw = Mathf.Lerp(Mathf.Lerp(0, 24, dive), 0, rise);
        float distance = Mathf.Lerp(Mathf.Lerp(92, 74, dive), Cam[2], rise);
        // On a window narrower than 16:9 it sees more above and below, so that the words keep their room at the sides.
        var window = _camera.GetViewport().GetVisibleRect().Size;
        float narrow = Mathf.Max(1, 16 / 9f / (window.X / window.Y));
        _camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(Mathf.Lerp(28, Cam[1], rise)) / 2) * narrow));
        distance -= 3 * Smooth(Part(t, Slam + 0.3f, Length)); // never quite still
        float s = t - Slam;
        if (s > 0) look += new Vector3(0, 0.9f * Mathf.Exp(-8 * s) * Mathf.Sin(s * 50), 0);
        float p = Mathf.DegToRad(pitch), w = Mathf.DegToRad(yaw);
        var basis = new Basis(Vector3.Up, w) * new Basis(Vector3.Right, -p);
        _camera.Transform = new Transform3D(basis, look + basis.Z * distance);
    }
}
