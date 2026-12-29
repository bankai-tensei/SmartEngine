using Godot;
using SmartEngine.Core;
using SmartEngine.Runtime;
using __NAME__.Core;

namespace __NAME__.View;

/// <summary>Shows the state in 3D, interpolated between ticks, and turns keys, mouse and gamepad into commands.
/// The hero and the coin come from models/models.mjs, the platforms from data/level.json.</summary>
public sealed class __NAME__View : IGameView<__NAME__State>
{
    private static readonly Color Gold = new(1, 0.8f, 0.25f), Dust = new(0.95f, 0.92f, 0.85f);

    private GameRunner<__NAME__State> _runner = null!;
    private Node3D _world = null!, _hero = null!;
    private AnimationPlayer _animation = null!;
    private FollowCamera _camera = null!;
    private ActionControls _controls = null!;
    private Effects _effects = null!;
    private Label _coinText = null!, _message = null!;
    private readonly List<Node3D> _boxes = new(), _coins = new();
    private Vector3[] _previousBoxes = [];
    private Vector3 _previous;
    private float _previousFacing;
    private double _time;

    public MenuOptions Menu => new()
    {
        Help = "WASD: move     Space: jump     Mouse: camera     Esc: pause",
        Settings = { GameSetting.Slider(ActionControls.LookSpeed, "Camera", 1, 0.2f, 2, 0.1f) },
    };

    public string Summary(Simulation<__NAME__State> sim) => $"{sim.State.CoinsTaken} / {sim.State.Coins.Count}";

    public void Build(Node root, Simulation<__NAME__State> sim, GameRunner<__NAME__State> runner)
    {
        _runner = runner;
        var state = sim.State;
        _world = root.Add(new Node3D(), "World");
        AddLight();
        foreach (var box in state.Boxes) _boxes.Add(AddBox(box));
        foreach (var coin in state.Coins) _coins.Add(_world.AddModel("res://models/coin.glb", coin.At.ToGodot()));
        _hero = _world.AddModel("res://models/hero.glb", state.Player.Position.ToGodot());
        _animation = _hero.LoopAnimation("idle");
        _animation.GetAnimation("run").LoopMode = Animation.LoopModeEnum.Linear;
        _animation.PlaybackDefaultBlendTime = 0.1;

        _effects = new Effects(_world);
        _camera = new FollowCamera(_world, state.Player.Position.ToGodot());
        _controls = new ActionControls(_camera, runner.Settings, d => sim.Submit(new MoveInput(d)), held => sim.Submit(new JumpInput(held)));
        var hud = root.AddHud();
        _coinText = hud.AddLabel("", new Vector2(28, 20), 32);
        _message = hud.AddLabel("", new Vector2(0, 150), 64);
        _message.Size = new Vector2(1280, 0);
        _message.HorizontalAlignment = HorizontalAlignment.Center;

        Snapshot(sim);
        sim.BeforeTick += Snapshot;
        // Sounds go here too: put a file into assets/sounds and call, for example,
        // runner.Audio.PlayAt("sounds/coin.wav", state.Coins[e.Coin].At.ToGodot()), or Play(...) without a place.
        sim.Events.Subscribe<Jumped>(e => _effects.Burst(e.Position.ToGodot(), Dust, 8, 2, 0.09f, 0.4f, 1));
        sim.Events.Subscribe<Landed>(e =>
        {
            if (e.Speed > 4) _effects.Burst(e.Position.ToGodot(), Dust, 12, 2.6f, 0.11f, 0.45f, 1);
        });
        sim.Events.Subscribe<CoinCollected>(e => _effects.Burst(state.Coins[e.Coin].At.ToGodot(), Gold, 14, 4, 0.06f, 0.5f, 6, glow: true));
        sim.Events.Subscribe<PlayerFell>(_ => Snapshot(sim)); // do not slide from the old place to the new one
    }

    private void AddLight()
    {
        _world.Add(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky
                {
                    SkyMaterial = new ProceduralSkyMaterial
                    {
                        SkyTopColor = new Color(0.2f, 0.42f, 0.8f), SkyHorizonColor = new Color(0.8f, 0.9f, 1),
                        GroundHorizonColor = new Color(0.8f, 0.9f, 1), GroundBottomColor = new Color(0.45f, 0.62f, 0.85f),
                    },
                },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.6f,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapWhite = 6,
                SsaoEnabled = true,
                GlowEnabled = true,
                GlowIntensity = 0.5f,
            },
        });
        _world.Add(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-52, 38, 0),
            LightColor = new Color(1, 0.95f, 0.85f),
            LightEnergy = 1.3f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 60,
        });
    }

    /// <summary>A block with a coloured top layer. Replace it with a model once the game has its own look.</summary>
    private Node3D AddBox(Box box)
    {
        var node = _world.Add(new Node3D { Position = box.At.ToGodot() });
        var size = box.Size.ToGodot();
        const float top = 0.18f;
        void Layer(float from, float to, float grow, Color color) => node.Add(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(size.X - grow, to - from, size.Z - grow) },
            Position = new Vector3(0, (from + to) / 2, 0),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f },
        });
        Layer(-top, 0, 0, box.To != null ? new Color(0.95f, 0.75f, 0.35f) : new Color(0.5f, 0.78f, 0.42f));
        Layer(-size.Y, -top, 0.12f, new Color(0.55f, 0.43f, 0.4f));
        return node;
    }

    private void Snapshot(Simulation<__NAME__State> sim)
    {
        _previous = sim.State.Player.Position.ToGodot();
        _previousFacing = sim.State.Player.Facing;
        _previousBoxes = sim.State.Boxes.Select(b => b.At.ToGodot()).ToArray();
    }

    public void Render(Simulation<__NAME__State> sim, double alpha)
    {
        var state = sim.State;
        float a = (float)alpha, seconds = (float)_world.GetProcessDeltaTime();
        _time += seconds;
        if (!_runner.Options.Harness) _controls.Update(seconds);

        for (int i = 0; i < _boxes.Count; i++) _boxes[i].Position = _previousBoxes[i].Lerp(state.Boxes[i].At.ToGodot(), a);
        for (int i = 0; i < _coins.Count; i++)
        {
            _coins[i].Visible = !state.Coins[i].Taken;
            _coins[i].Rotation = new Vector3(0, (float)_time * 2.6f + i, 0);
        }

        var p = state.Player;
        _hero.Position = _previous.Lerp(p.Position.ToGodot(), a);
        _hero.Rotation = new Vector3(0, Mathf.LerpAngle(_previousFacing, p.Facing, a), 0);
        float speed = new Vector2(p.Velocity.X, p.Velocity.Z).Length();
        var clip = !p.OnGround ? "jump" : speed > 0.4f ? "run" : "idle";
        if (_animation.AssignedAnimation != clip) _animation.Play(clip);

        _camera.Update(_hero.Position, state.Boxes, seconds);
        _coinText.Text = $"Coins {state.CoinsTaken} / {state.Coins.Count}";
        _message.Text = state.Finished ? "ALL COINS!" : "";
    }

    public void HandleInput(InputEvent e, Simulation<__NAME__State> sim) => _controls.HandleInput(e);
}
