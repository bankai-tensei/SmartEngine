using Godot;
using SampleAnime.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;

namespace SampleAnime.View;

/// <summary>A girl on a hill above the sea, drawn like an anime.</summary>
public sealed class SampleAnimeView : IGameView<MeadowState>
{
    private static readonly Color Teal = new(0.13f, 0.62f, 0.66f), GrassShade = new(0.50f, 0.66f, 0.72f);

    private GameRunner<MeadowState> _runner = null!;
    private Node3D _world = null!;
    private Sena _sena = null!;
    private FollowCamera _camera = null!;
    private ActionControls _controls = null!;
    private Vector3 _previous;
    private float _previousFacing;

    private static bool Japanese => OS.GetLocaleLanguage() == "ja";

    public void Build(Node root, Simulation<MeadowState> sim, GameRunner<MeadowState> runner)
    {
        _runner = runner;
        _world = root.Add(new Node3D(), "World");
        var daylight = new Daylight(_world, new DaylightOptions { Anime = true, SunHeight = 46, SunDirection = sim.State.Sun, Clouds = 0.55f, CloudSeed = 3, Haze = 0.3f }, runner.Settings);
        var surfaces = new Surfaces()
            .Add("rock", ToonLook.Cloth with { Shade = new Color(0.60f, 0.62f, 0.78f), Outline = 0, Rim = 0 })
            .Add("bark", ToonLook.Cloth with { Shade = new Color(0.62f, 0.55f, 0.70f), Outline = 0, Rim = 0 })
            .Add("leaf", new FoliageLook("leafage") { Shade = new Color(0.56f, 0.78f, 0.74f), Sway = 0.012f, Flutter = 0.025f, Variety = 0.10f })
            .Add("grass", new FoliageLook(null) { Shade = GrassShade, Sway = 0.30f, Flutter = 0.006f, Variety = 0.10f })
            .Add("petal", new FoliageLook(null) { Shade = GrassShade, Sway = 0.22f, Flutter = 0.006f, Variety = 0.05f });
        daylight.Environment.FogDensity = 0.0011f; // far islands fade into the sky
        AddLand(daylight);
        AddPlants(surfaces, ((SampleAnimeModule)runner.Module).LoadMeadow(runner.Content));

        _sena = new Sena(_world.Add(new Node3D(), "Sena"));
        Snapshot(sim);
        _camera = new FollowCamera(_world, _previous, distance: sim.State.Camera, height: 1.25f) { Pitch = 0.16f, Closest = 1.5f };
        _camera.Camera.Far = 4000;
        _controls = new ActionControls(_camera, runner.Settings, d => sim.Submit(new MoveInput(d)), held => sim.Submit(new JumpInput(held)));
        sim.BeforeTick += Snapshot;
        sim.Events.Subscribe<Returned>(_ => Snapshot(sim));
        sim.Events.Subscribe<Emoted>(e => _sena.Show(e.Emote));
        sim.Events.Subscribe<Landed>(e => _sena.Landed(e.Speed));
    }

    private void Snapshot(Simulation<MeadowState> sim) => (_previous, _previousFacing) = (sim.State.Player.Position.ToGodot(), sim.State.Player.Facing);

    private void AddLand(Daylight daylight)
    {
        _world.AddTerrain(Hills.Instance, new TerrainOptions
        {
            Near = new Rect2(-60, -48, 120, 100), Far = new Rect2(-1400, -1500, 2800, 2400), Spacing = 0.5f,
            Layers = ["meadow", "path", "cliff"], Shade = GrassShade,
            Weights = (p, up) =>
            {
                float rock = Hills.Smooth(0.78f, 0.62f, up + 0.05f * Hills.Noise(p.X * 0.3f, p.Z * 0.3f)), path = OnPath(p.X, p.Z) * (1 - rock);
                return new Color(1 - rock - path, path, rock, 0);
            },
        });
        _world.AddWater(new Vector2(0, -60), new WaterOptions
        {
            Level = Hills.SeaLevel, Waves = 0.35f, Ground = Hills.Instance, GroundSize = 700, Sky = daylight,
            Deep = new Color(0.03f, 0.30f, 0.52f), Shallow = new Color(0.12f, 0.72f, 0.74f), Clarity = 7,
        });
    }

    private static float OnPath(float x, float z) => MathF.Abs(z) < 60 ? Hills.Smooth(1.15f, 0.75f, Hills.FromPath(x, z) + 0.3f * Hills.Noise(x * 0.9f, z * 0.9f)) : 0;

    private void AddPlants(Surfaces surfaces, MeadowDef def)
    {
        foreach (var thing in def.Trees.Concat(def.Rocks))
        {
            var node = surfaces.Apply(_world.AddModel($"res://models/{thing.Model}.glb", Hills.Instance.OnGround(thing.At).ToGodot()));
            node.RotationDegrees = new Vector3(0, thing.Turn, 0);
            node.Scale = Vector3.One * thing.Size;
        }
        Func<float, float, Rng, Transform3D?> Grow(float small, float large, Func<float, float, bool>? where = null) => (x, z, r) =>
        {
            if (z < Hills.Edge(x) + 1.4f || OnPath(x, z) > 0.25f || where?.Invoke(x, z) == false) return null;
            return Scatter.Stand(new Vector3(x, Hills.Instance.Height(x, z), z), Mathf.Lerp(small, large, (float)r.NextDouble()) * (1 + 0.3f * Hills.Noise(x * 0.2f, z * 0.2f)), r, 0.15f);
        };
        void Plant(string model, Rect2 area, float perSquareMetre, ulong seed, Func<float, float, Rng, Transform3D?> grow, ScatterOptions options) =>
            _world.AddMany($"res://models/{model}.glb", surfaces, Scatter.Places(area, perSquareMetre, seed, grow), options);
        var near = new Rect2(-40, -44, 80, 84);
        Plant("grass_a", near, 9, 1, Grow(0.8f, 1.2f), new ScatterOptions { To = 34, Chunk = 8, Shadows = false });
        Plant("grass_b", near, 3, 2, Grow(0.8f, 1.2f), new ScatterOptions { To = 40, Chunk = 8, Shadows = false });
        Plant("grass_far", new Rect2(-70, -50, 140, 130), 3, 3, Grow(0.9f, 1.4f), new ScatterOptions { From = 30, To = 110, Chunk = 14, Shadows = false });
        foreach (var (name, seed) in new[] { ("flowers_white", 11ul), ("flowers_blue", 12ul), ("flowers_yellow", 13ul) })
            Plant(name, near, 2.4f, seed, Grow(0.8f, 1.2f, (x, z) => Hills.Noise(x * 0.10f + seed * 9, z * 0.10f) > 0.20f), new ScatterOptions { To = 45, Chunk = 10, Shadows = false });
        Plant("bush", new Rect2(-60, -40, 120, 90), 0.007f, 21, Grow(0.7f, 1.5f, (x, z) => x * x + z * z > 60), new ScatterOptions { Chunk = 30 });
        Plant("tree_far", new Rect2(-180, 34, 360, 190), 0.010f, 22, Grow(0.8f, 1.5f), new ScatterOptions { Chunk = 60 });
    }

    public void Render(Simulation<MeadowState> sim, double alpha)
    {
        var p = sim.State.Player;
        float seconds = (float)_world.GetProcessDeltaTime(), a = (float)alpha;
        _sena.Node.Position = _previous.Lerp(p.Position.ToGodot(), a);
        _sena.Node.Rotation = new Vector3(0, Mathf.LerpAngle(_previousFacing, p.Facing, a), 0);
        _sena.Update(seconds, p.Velocity.ToGodot(), p.OnGround, _camera.Camera.GlobalPosition);
        if (!_runner.Options.Harness) _controls.Update(seconds);
        _camera.Update(_sena.Node.Position, sim.State.Solids, seconds);
    }

    public void HandleInput(InputEvent e, Simulation<MeadowState> sim)
    {
        _controls.HandleInput(e);
        // 1-9, and the four directions of the cross on a gamepad.
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: >= Key.Key1 and <= Key.Key9 } key) sim.Submit(new EmoteInput((Emote)(key.PhysicalKeycode - Key.Key1)));
        if (e is InputEventJoypadButton { Pressed: true, ButtonIndex: >= JoyButton.DpadUp and <= JoyButton.DpadRight } pad) sim.Submit(new EmoteInput((Emote)(pad.ButtonIndex - JoyButton.DpadUp)));
    }

    public MenuOptions Menu => new()
    {
        Title = Japanese ? "風の丘" : "Hill of Winds",
        Subtitle = "SmartEngine Sample Anime",
        Accent = Teal,
        Shade = new Color(0.94f, 0.98f, 0.98f),
        Help = Japanese ? "走る WASD / 左スティック　　跳ぶ Space / A　　見る マウス / 右スティック　　身ぶり 1〜9 / 十字キー　　ポーズ Esc / Start"
            : "Run: WASD / left stick     Jump: Space / A     Look: mouse / right stick     Gestures: 1-9 / D-pad     Pause: Esc / Start",
        Settings =
        {
            Daylight.QualitySetting,
            GameSetting.Slider(ActionControls.LookSpeed, Japanese ? "視点の速さ" : "Look speed", 1, 0.2f, 2, 0.1f),
            GameSetting.Toggle(ActionControls.InvertLook, Japanese ? "視点の上下を逆にする" : "Invert look"),
        },
    };

    public string Summary(Simulation<MeadowState> sim) => $"{sim.State.Clock / 60} s";
}
