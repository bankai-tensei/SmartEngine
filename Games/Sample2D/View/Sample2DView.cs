using Godot;
using Sample2D.Core;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;
using SmartEngine.Runtime;

namespace Sample2D.View;

/// <summary>Sena's garden, drawn like an anime. The garden and Sena are pictures taken of 3D models; flowers, shades and magic are
/// SVG. One cell is 80 pixels, and the garden fills the window, so there is no camera.</summary>
public sealed class Sample2DView : IGameView<GardenState>
{
    private readonly Dictionary<int, System.Numerics.Vector2> _before = [];
    private readonly Dictionary<int, FlowerNode> _flowers = [];
    private readonly Dictionary<int, ShadeNode> _shades = [];
    private readonly Dictionary<int, ShotNode> _shots = [];

    private GameRunner<GardenState> _runner = null!;
    private GardenRules _rules = null!;
    private GardenState _state = null!;
    private Node2D _world = null!, _things = null!, _air = null!;
    private PaintNode _ground = null!;
    private Sprite2D _rift = null!, _lily = null!;
    private CanvasLayer _front = null!;
    private SenaNode _sena = null!;
    private Magic _magic = null!;
    private Hud _hud = null!;
    private Cell? _hover;
    private double _time;
    private float _routeShines, _quake;

    public void Build(Node root, Simulation<GardenState> sim, GameRunner<GardenState> runner)
    {
        (_runner, _state, _rules) = (runner, sim.State, (GardenRules)sim.Rules);
        _world = root.Add(new Node2D(), "World");
        _world.Add(new Sprite2D { Texture = Art.Get("garden.webp"), Centered = false, Scale = Vector2.One * 0.5f });
        _ground = _world.Add(new PaintNode { OnDraw = DrawGround });
        var circles = _world.Add(new Node2D(), "Circles");
        _rift = _world.Add(Art.Sprite("rift.svg", 0.52f, Center(_state.Rift) + new Vector2(4, 0)));
        _things = _world.Add(new Node2D { YSortEnabled = true }, "Things");
        _air = _world.Add(new Node2D(), "Air");
        _magic = new Magic(circles, _air);

        var lily = _things.Add(new Node2D { Position = Center(_state.Lily) + new Vector2(-2, 34) });
        lily.Add(Art.Shadow(110));
        lily.Add(Art.Sprite("glow.svg", 2.6f, new Vector2(0, -74), new Color(1, 0.86f, 0.5f, 0.45f), shine: true));
        _lily = lily.Add(Art.Sprite("lily.svg", 0.44f, new Vector2(0, -62)));
        _sena = _things.Add(new SenaNode(Center(_state.Lily) + new Vector2(-12, 206)));
        AddWind();

        _hud = new Hud(root.AddHud(), _state);
        _front = root.AddHud(11);
        foreach (var flower in _state.Flowers) AddFlower(flower.Id, flower.Type, flower.Cell);
        if (_state.Phase == Phase.Saved) _sena.Cheers(forever: true);
        if (_state.Phase == Phase.Lost) _sena.Grieves(forever: true);

        Snapshot(sim);
        sim.BeforeTick += Snapshot;
        Subscribe(sim.Events);
    }

    private static Vector2 Center(Cell cell) => new((cell.X + 0.5f) * Art.Cell, (cell.Y + 0.5f) * Art.Cell);

    private void AddWind()
    {
        _air.Add(new CpuParticles2D
        {
            Texture = Art.Get("petal.svg"), Amount = 26, Lifetime = 14, Preprocess = 14, UseFixedSeed = true, Seed = 7, Position = new Vector2(500, -20), EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle,
            EmissionRectExtents = new Vector2(860, 10), Direction = new Vector2(0.55f, 1), Spread = 12, InitialVelocityMin = 40, InitialVelocityMax = 80, Gravity = Vector2.Zero, AngleMax = 360,
            AngularVelocityMin = -90, AngularVelocityMax = 90, ScaleAmountMin = 0.2f, ScaleAmountMax = 0.42f, Color = new Color(1, 0.74f, 0.88f, 0.9f),
        });
        _air.Add(new CpuParticles2D
        {
            Texture = Art.Get("glow.svg"), Amount = 30, Lifetime = 5, Preprocess = 5, UseFixedSeed = true, Seed = 9, Position = new Vector2(640, 380), EmissionShape = CpuParticles2D.EmissionShapeEnum.Rectangle, Material = Art.Shine,
            EmissionRectExtents = new Vector2(640, 330), Direction = Vector2.Up, Spread = 40, InitialVelocityMin = 6, InitialVelocityMax = 18, Gravity = Vector2.Zero, ScaleAmountMin = 0.04f, ScaleAmountMax = 0.12f,
            Color = new Color(1, 0.95f, 0.7f), ColorRamp = new Gradient { Colors = [new Color(1, 1, 1, 0), Colors.White, new Color(1, 1, 1, 0)], Offsets = [0, 0.5f, 1] },
        });
    }

    private FlowerNode AddFlower(int id, string type, Cell cell) => _flowers[id] = _things.Add(new FlowerNode(type, Center(cell), id));

    // ---------------------------------------------------------------- what happened

    private void Subscribe(EventBus events)
    {
        events.Subscribe<Planted>(e =>
        {
            AddFlower(e.Id, e.Type, e.Cell).Sprout();
            var at = Center(e.Cell) + new Vector2(0, 20);
            _magic.Circle(at, Art.Magic(e.Type), 170, 1.1);
            _magic.Burst("petal.svg", at - new Vector2(0, 24), Art.Magic(e.Type), 14, 190, 0.42f, 0.8f, shine: false);
            _sena.Casts();
            _routeShines = 1;
        });
        events.Subscribe<PlantRefused>(e => _magic.Words(e.Why switch
        {
            Refusal.TooDear => Art.Say("星くずが足りない", "Not enough stardust"),
            Refusal.WouldCloseTheWay => Art.Say("道をふさげない", "The way must stay open"),
            Refusal.ShadeInTheWay => Art.Say("影がいる", "A shade is there"),
            _ => Art.Say("ここには植えられない", "Not here"),
        }, Center(e.Cell), new Color(1, 0.6f, 0.7f), 20));
        events.Subscribe<DugUp>(e =>
        {
            if (_flowers.Remove(e.Id, out var flower)) flower.QueueFree();
            _magic.Burst("petal.svg", Center(e.Cell), Colors.White, 10, 140, 0.36f, 0.6f, shine: false);
            _magic.Words($"+{e.Stardust}", Center(e.Cell), Art.Gold);
            _routeShines = 1;
        });
        events.Subscribe<ShotFired>(e =>
        {
            if (_flowers.TryGetValue(e.Flower, out var flower) && _shades.TryGetValue(e.Shade, out var shade)) flower.Shoot(shade.Position);
        });
        events.Subscribe<ShotLanded>(e =>
        {
            var (at, color) = (Art.At(e.Position) - new Vector2(0, 14), Art.Magic(e.Type));
            bool sun = e.Type == "sunflower";
            _magic.Flash(at, color, e.Type switch { "daisy" => 70, "bluebell" => 170, _ => 230 });
            _magic.Burst(e.Type == "bluebell" ? "ice.svg" : "spark.svg", at, color, sun ? 14 : 5, sun ? 260 : 130, sun ? 0.7f : 0.36f, 0.45f, gravity: 0);
            if (sun) _quake = Mathf.Max(_quake, 0.35f);
        });
        events.Subscribe<ShadeDefeated>(e =>
        {
            var at = Art.At(e.Position) - new Vector2(0, 20);
            if (_shades.Remove(e.Id, out var shade)) shade.Vanish();
            bool giant = e.Type == "giant";
            _magic.Burst("spark.svg", at, new Color(1, 0.86f, 0.5f), giant ? 60 : 9, giant ? 520 : 190, giant ? 1.1f : 0.5f, giant ? 1.2f : 0.7f, gravity: -30);
            _magic.Burst("petal.svg", at, Art.Pink, giant ? 50 : 6, giant ? 460 : 170, 0.4f, giant ? 1.6f : 0.9f, shine: false);
            _magic.Words($"+{e.Stardust}", at - new Vector2(0, 20), Art.Gold, giant ? 38 : 20);
            if (!giant) return;
            _magic.Flash(at, new Color(1, 0.9f, 1), 900);
            _quake = 1;
        });
        events.Subscribe<LightTaken>(e =>
        {
            if (_shades.Remove(e.Id, out var shade)) shade.Vanish();
            _magic.Flash(Center(_state.Lily) - new Vector2(0, 40), Art.Violet, 380);
            _hud.Hurt();
            _sena.Grieves();
            _quake = 0.7f;
        });
        events.Subscribe<WaveStarted>(e =>
        {
            bool last = e.Number == _state.Garden.Waves.Count;
            Show("sena_ready.webp", last ? Art.Say("ラストウェーブ！", "The last wave!") : Art.Say($"ウェーブ {e.Number}", $"Wave {e.Number}"),
                last ? Art.Say("この光は、渡さない。", "You will not have this light.") : Art.Say("影が来る。咲いて、みんな！", "Shades are coming. Bloom, everyone!"), Art.Violet, last ? new Color(1, 0.35f, 0.5f) : Art.Pink, 1.35, new Vector2(44, 4));
            _magic.Circle(Center(_state.Rift), Art.Violet, 300, 2);
        });
        events.Subscribe<GardenSaved>(_ =>
        {
            Show("sena_joy.webp", Art.Say("花園は守られた！", "The garden is safe!"), Art.Say("[R] もう一度", "[R] Play again"), new Color(1, 0.62f, 0.3f), Art.Pink, 0, new Vector2(64, -21));
            _sena.Cheers(forever: true);
            _magic.Circle(Center(_state.Lily), Art.Gold, 460, 3);
        });
        events.Subscribe<GardenLost>(_ =>
        {
            Show("sena_worry.webp", Art.Say("光が消えた…", "The light is gone..."), Art.Say("[R] もう一度", "[R] Try again"), new Color(0.24f, 0.2f, 0.5f), new Color(0.45f, 0.5f, 0.85f), 0, new Vector2(-14, -44));
            _sena.Grieves(forever: true);
        });
        void Show(string picture, string title, string small, Color from, Color to, double stays, Vector2 face) => _front.Add(new CutIn(picture, title, small, from, to, stays, face));
    }

    // ---------------------------------------------------------------- every frame

    private void Snapshot(Simulation<GardenState> sim)
    {
        _before.Clear();
        foreach (var shade in sim.State.Shades) _before[shade.Id] = shade.Position;
        foreach (var shot in sim.State.Shots) _before[shot.Id] = shot.Position;
    }

    public void Render(Simulation<GardenState> sim, double alpha)
    {
        float seconds = (float)_world.GetProcessDeltaTime();
        _time += seconds;
        Vector2 Now(int id, System.Numerics.Vector2 at) => ViewKit.Lerp(_before.GetValueOrDefault(id, at), at, alpha) * Art.Cell;

        foreach (var shade in _state.Shades)
        {
            if (!_shades.TryGetValue(shade.Id, out var node)) node = _shades[shade.Id] = _things.Add(new ShadeNode(shade.Type, shade.Id));
            // They do not walk in single file.
            var beside = new Vector2(0, 16 + (shade.Id * 7 % 5 - 2) * (shade.Type == "giant" ? 0 : 6));
            node.Show(Now(shade.Id, shade.Position) + beside, shade.Health / (float)_state.ShadeDefs.Find(d => d.Id == shade.Type)!.Health, shade.SlowTicks > 0);
        }
        foreach (var shot in _state.Shots)
        {
            if (!_shots.TryGetValue(shot.Id, out var node)) node = _shots[shot.Id] = _air.Add(new ShotNode(shot.Type));
            node.Show(Now(shot.Id, shot.Position) - new Vector2(0, 18));
        }
        foreach (int id in _shots.Keys.Where(id => !_state.Shots.Exists(s => s.Id == id)).ToList())
        {
            _shots[id].QueueFree();
            _shots.Remove(id);
        }

        _rift.Rotation += seconds * (_state.Peace ? 0.8f : 2.6f);
        _lily.Rotation = Mathf.Sin((float)_time * 1.3f) * 0.05f;
        _routeShines = Mathf.Max(0, _routeShines - seconds * 0.8f);
        _quake = Mathf.Max(0, _quake - seconds * 2.4f);
        _world.Position = new Vector2(Mathf.Sin((float)_time * 71), Mathf.Cos((float)_time * 53)) * _quake * _quake * 9;
        _ground.QueueRedraw();
        _hud.Update(seconds);
    }

    /// <summary>The way the shades will take, and the place under the pointer.</summary>
    private void DrawGround(PaintNode g)
    {
        var way = new List<Vector2> { Center(_state.Rift) };
        way.AddRange(_state.Route.Select(Art.At));
        float gap = 30, next = gap * Mathf.PosMod((float)_time * 1.4f, 1), at = 0;
        for (int i = 1; i < way.Count; i++)
        {
            float length = way[i - 1].DistanceTo(way[i]);
            for (; next < at + length; next += gap)
            {
                var p = way[i - 1].Lerp(way[i], (next - at) / length);
                g.DrawCircle(p, 4.5f + 2 * _routeShines, new Color(0.35f, 0.2f, 0.75f, 0.28f + 0.3f * _routeShines), antialiased: true);
                g.DrawCircle(p, 2.6f + 1.5f * _routeShines, new Color(0.93f, 0.85f, 1, 0.75f), antialiased: true);
            }
            at += length;
        }
        if (_hover is not { } cell || _state.Phase != Phase.Playing) return;
        var def = _state.FlowerDefs[_hud.Chosen];
        var here = _state.FlowerAt(cell);
        bool good = here != null || _rules.WhyNot(_state, def, cell) == null;
        var color = good ? Art.Magic(here?.Type ?? def.Id) : new Color(1, 0.3f, 0.4f);
        float range = (here != null ? _state.FlowerDefs.Find(d => d.Id == here.Type)! : def).Range * Art.Cell;
        g.DrawCircle(Center(cell), range, color with { A = 0.13f }, antialiased: true);
        g.DrawArc(Center(cell), range, 0, Mathf.Tau, 72, color with { A = 0.8f }, 3, true);
        g.DrawRect(new Rect2(cell.X * Art.Cell + 4, cell.Y * Art.Cell + 4, Art.Cell - 8, Art.Cell - 8), color with { A = 0.45f });
        if (here == null) g.DrawTextureRect(Art.Get(def.Id + ".svg"), new Rect2(Center(cell) - new Vector2(37, 55), Vector2.One * 74), false, new Color(1, 1, 1, good ? 0.75f : 0.35f));
    }

    public void HandleInput(InputEvent e, Simulation<GardenState> sim)
    {
        switch (e)
        {
            case InputEventMouseMotion move:
                _hover = CellAt(move.Position);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click when _hud.CardAt(click.Position) is >= 0 and var card:
                _hud.Chosen = card;
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click when CellAt(click.Position) is { } cell && _state.FlowerAt(cell) == null:
                sim.Submit(new Plant(_state.FlowerDefs[_hud.Chosen].Id, cell));
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } click when CellAt(click.Position) is { } cell:
                sim.Submit(new DigUp(cell));
                break;
            case InputEventKey { Pressed: true, Echo: false } key:
                int number = (int)(key.PhysicalKeycode - Key.Key1);
                if (number >= 0 && number < _state.FlowerDefs.Count) _hud.Chosen = number;
                else if (key.PhysicalKeycode == Key.Space) sim.Submit(new CallWave());
                else if (key.PhysicalKeycode == Key.R && _state.Phase != Phase.Playing) _runner.NewGame("default");
                break;
        }
    }

    private Cell? CellAt(Vector2 at)
    {
        var cell = _state.Map.WorldToCell((at / Art.Cell).ToNumerics());
        return cell.X is > 0 and < 15 && cell.Y is > 0 and < 8 && _hud.CardAt(at) < 0 ? cell : null;
    }

    public MenuOptions Menu => new()
    {
        Title = Art.Say("星の花園", "Star Garden"),
        Accent = Art.Violet,
        Shade = new Color(0.95f, 0.92f, 1),
        Help = Art.Say("花を選ぶ 1〜3　　植える 左クリック　　抜く 右クリック　　次のウェーブを呼ぶ Space　　ポーズ Esc",
            "Choose a flower: 1-3     Plant: left click     Dig up: right click     Call the next wave: Space     Pause: Esc"),
        Look = screen => screen.Kind == MenuScreenKind.Title ? TitleLook.Build(screen) : null,
    };

    public string Summary(Simulation<GardenState> sim) => Art.Say($"ウェーブ {_state.Wave}、光 {_state.Light}", $"Wave {_state.Wave}, light {_state.Light}");
}
