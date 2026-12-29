using Godot;
using SampleReal.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;

namespace SampleReal.View;

public sealed class SampleRealView : IGameView<StationState>
{
    private static readonly Color Sea = new(0.05f, 0.5f, 0.66f);

    private Node3D _world = null!;
    private Simulation<StationState> _sim = null!;
    private GameRunner<StationState> _runner = null!;
    private FirstPerson _person = null!;
    private Node3D _train = null!;
    private readonly List<(Node3D Node, float Side)> _doors = new();
    private Hud _hud = null!;
    private Vector3 _previous;

    public void Build(Node root, Simulation<StationState> sim, GameRunner<StationState> runner)
    {
        (_sim, _runner) = (sim, runner);
        _world = root.Add(new Node3D(), "World");
        var daylight = new Daylight(_world, new DaylightOptions { SunHeight = 50, SunDirection = 128, SkyPhoto = "res://textures/photo_sky.hdr", SkyPhotoLight = 1.7f, Bounce = 2.9f, Saturation = 1.04f, Contrast = 1.05f }, runner.Settings);
        var surfaces = Materials.Create();
        Land.Add(_world, daylight);
        Station.Add(_world, surfaces, new StationDef(default, 0, 0, sim.State.Solids, sim.State.Targets));
        Station.AddLettering(_world);
        Plants.Add(_world, surfaces);

        _train = surfaces.Apply(_world.AddModel("res://models/train.glb"));
        _train.RotationDegrees = new Vector3(0, -90, 0); // models look towards -Z, the train drives towards +X
        foreach (var (name, side) in new[] { ("door_front", 1f), ("door_back", -1f) }) _doors.Add(((Node3D)_train.FindChild(name, owned: false), side));

        _person = new FirstPerson(_world, runner.Settings)
        {
            Move = (way, run) => sim.Submit(new WalkInput(way, run)),
            Look = (yaw, pitch) => sim.Submit(new LookInput(yaw, pitch)),
            Use = () => sim.Submit(new Use()),
        };
        _hud = new Hud(root);
        _previous = sim.State.Player.Position.ToGodot();
        sim.BeforeTick += s => _previous = s.State.Player.Position.ToGodot();
        sim.Events.Subscribe<DrinkBought>(e => _hud.Say(Hud.Japanese ? "冷たい麦茶を買った" : "You bought a cold barley tea"));
        sim.Events.Subscribe<TimetableRead>(_ => _hud.Say(Hud.Japanese ? "次は 10時21分。もうすぐ来る" : "The next one is at 10:21. Soon."));
    }

    public void Render(Simulation<StationState> sim, double alpha)
    {
        var state = sim.State;
        float seconds = (float)_world.GetProcessDeltaTime(), back = (float)alpha - 1;
        if (!_runner.Options.Harness) _person.ReadInput(state.Yaw, state.Pitch, seconds);

        _train.Visible = state.TrainTicks >= 0;
        _train.Position = new Vector3(state.TrainX(back), 0.115f, Station.TrackZ);
        foreach (var (door, _) in _doors)
        {
            float open = Mathf.SmoothStep(0, 1, state.Doors);
            door.Position = door.Position with { Z = (door.Position.Z < 0 ? -5.35f : 5.35f) + 0.98f * open, X = 1.285f - 0.05f * Mathf.Min(1, open * 8) };
        }
        if (state.Boarded)
        {
            // A seat at the window on the side of the sea.
            float settle = Mathf.SmoothStep(0, 1, Mathf.Clamp((state.RideTicks + back) / 90f, 0, 1));
            var seat = _train.Position + new Vector3(0.62f, 2.14f, -0.35f);
            var camera = _person.Camera;
            var from = _previous + new Vector3(0, _person.Eyes, 0);
            camera.Position = from.Lerp(seat, settle);
            camera.Rotation = new Vector3(-0.05f, Mathf.LerpAngle(state.Yaw, -0.18f, settle), 0);
        }
        else
        {
            _person.Update(_previous.Lerp(state.Player.Position.ToGodot(), (float)alpha), state.Yaw, state.Pitch, state.Player.OnGround, seconds);
        }
        _hud.Update(state, seconds);
    }

    public void HandleInput(InputEvent e, Simulation<StationState> sim) => _person.HandleInput(e, sim.State.Yaw, sim.State.Pitch);

    public MenuOptions Menu => new()
    {
        Title = Hud.Japanese ? "夏の駅" : "Summer Station",
        Subtitle = "SmartEngine Sample Real",
        Accent = Sea,
        Shade = new Color(0.94f, 0.975f, 0.99f),
        Help = Hud.Japanese ? "歩く WASD / 左スティック　　走る Shift　　見る マウス / 右スティック　　調べる E / A　　ポーズ Esc / Start"
            : "Walk: WASD / left stick     Run: Shift     Look: mouse / right stick     Use: E / A     Pause: Esc / Start",
        Settings =
        {
            Daylight.QualitySetting,
            GameSetting.Slider(FirstPerson.LookSpeed, Hud.Japanese ? "視点の速さ" : "Look speed", 1, 0.2f, 2, 0.1f),
            GameSetting.Toggle(FirstPerson.InvertLook, Hud.Japanese ? "視点の上下を逆にする" : "Invert look"),
            GameSetting.Toggle(FirstPerson.HeadBob, Hud.Japanese ? "歩くときの揺れ" : "Head bob", true),
        },
    };

    public string Summary(Simulation<StationState> sim) => Hud.Text(sim.State.Goal);
}
