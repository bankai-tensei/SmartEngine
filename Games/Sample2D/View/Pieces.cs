using Godot;
using SmartEngine.Runtime;

namespace Sample2D.View;

internal partial class FlowerNode : Node2D
{
    private readonly Sprite2D _head, _light;
    private readonly string _type;
    private double _time;
    private float _kick, _lean;

    public FlowerNode(string type, Vector2 center, int id)
    {
        (_type, _time, Position) = (type, id * 0.7, center + new Vector2(0, 28));
        this.Add(Art.Shadow(74));
        this.Add(Art.Sprite("leaves.svg", 0.5f, new Vector2(0, -20)));
        _light = this.Add(Art.Sprite("glow.svg", 0.9f, new Vector2(0, -46), Art.Magic(type) with { A = 0.35f }));
        _head = this.Add(Art.Sprite(type + ".svg", 0.46f, new Vector2(0, -46)));
    }

    /// <summary>Springs up out of the ground.</summary>
    public void Sprout()
    {
        Scale = new Vector2(0.2f, 0);
        CreateTween().TweenProperty(this, "scale", Vector2.One, 0.55).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
    }

    public void Shoot(Vector2 at)
    {
        _kick = 1;
        _lean = Mathf.Clamp((at.X - Position.X) / 200, -1, 1) * 0.3f;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _kick = Mathf.Max(0, _kick - (float)delta * 4.5f);
        _lean = Mathf.Lerp(_lean, 0, (float)delta * 1.5f);
        float sway = Mathf.Sin((float)_time * 1.9f) * 0.07f;
        _head.Rotation = sway + _lean;
        _head.Position = new Vector2(sway * 26 + _lean * 16, -46 - _kick * 5);
        _head.Scale = Vector2.One * 0.46f * (1 + _kick * (_type == "sunflower" ? 0.32f : 0.2f));
        _light.Modulate = _light.Modulate with { A = 0.3f + 0.08f * Mathf.Sin((float)_time * 2.6f) + _kick * 0.6f };
    }
}

/// <summary>A shade. The view moves it; it bobs, blinks out and shows how hurt it is by itself.</summary>
internal partial class ShadeNode : Node2D
{
    private readonly Sprite2D _body, _ice;
    private readonly PaintNode _bar;
    private readonly bool _giant;
    private readonly float _ground;
    private readonly CpuParticles2D _smoke;
    private double _time;
    private float _hurt, _side = 1, _shown = 1;

    public ShadeNode(string type, int id)
    {
        (_giant, _time) = (type == "giant", id * 0.37);
        _ground = _giant ? -68 : type == "cloak" ? -34 : -30;
        float size = _giant ? 0.5f : type == "cloak" ? 0.52f : 0.46f;
        this.Add(Art.Shadow(_giant ? 150 : 66));
        _smoke = this.Add(new CpuParticles2D
        {
            Texture = Art.Get("glow.svg"), Amount = _giant ? 22 : 8, Lifetime = 0.9, LocalCoords = false, UseFixedSeed = true, Seed = (uint)id, Position = new Vector2(0, -12),
            EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere, EmissionSphereRadius = _giant ? 50 : 18, Gravity = new Vector2(0, -36), InitialVelocityMin = 2, InitialVelocityMax = 10,
            ScaleAmountMin = 0.18f, ScaleAmountMax = _giant ? 0.7f : 0.36f, Color = new Color(0.36f, 0.2f, 0.75f, 0.5f), ColorRamp = new Gradient { Colors = [Colors.White, new Color(1, 1, 1, 0)], Offsets = [0, 1] },
        });
        _body = this.Add(Art.Sprite(type + ".svg", size));
        _ice = this.Add(Art.Sprite("ice.svg", 0.34f, new Vector2(0, _ground * 2 - 4), new Color(0.75f, 0.95f, 1)));
        _bar = this.Add(new PaintNode { OnDraw = Bar });
        Scale = Vector2.One * 0.2f;
        CreateTween().TweenProperty(this, "scale", Vector2.One, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public Vector2 Heart => Position + new Vector2(0, _ground);

    public void Show(Vector2 position, float health, bool slowed)
    {
        if (Mathf.Abs(position.X - Position.X) > 0.05f) _side = position.X > Position.X ? 1 : -1;
        Position = position;
        if (health < _shown) _hurt = 1;
        _shown = health;
        _ice.Visible = slowed;
        _bar.QueueRedraw();
    }

    public void Vanish()
    {
        _smoke.Emitting = _bar.Visible = _ice.Visible = false;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(this, "scale", new Vector2(1.5f, 0.1f), 0.28).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        tween.TweenProperty(_body, "modulate", new Color(3, 2.4f, 3, 0), 0.28);
        tween.Chain().TweenCallback(Callable.From(QueueFree)).SetDelay(0.7);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _hurt = Mathf.Max(0, _hurt - (float)delta * 6);
        if (_shown <= 0) return;
        float t = (float)_time * (_giant ? 4 : 7), hop = Mathf.Abs(Mathf.Sin(t));
        float size = _giant ? 0.5f : _ground < -32 ? 0.52f : 0.46f;
        _body.Position = new Vector2(0, _ground - hop * (_giant ? 7 : 6));
        _body.Scale = new Vector2(_side * size * (1.05f - 0.09f * hop), size * (0.95f + 0.1f * hop));
        _body.Rotation = Mathf.Sin(t) * 0.05f;
        var calm = _ice.Visible ? new Color(0.7f, 1.15f, 1.6f) : Colors.White;
        _body.Modulate = calm.Lerp(new Color(3.2f, 2.6f, 3.4f), _hurt * 0.8f);
        _ice.Rotation = (float)_time;
    }

    private void Bar(PaintNode g)
    {
        if (_shown is >= 1 or <= 0) return;
        float w = _giant ? 110 : 44, y = _ground * 2 - (_giant ? 26 : 16);
        g.DrawRect(new Rect2(-w / 2 - 2, y - 2, w + 4, 9), Art.Ink);
        g.DrawRect(new Rect2(-w / 2, y, w * _shown, 5), Art.Pink);
    }
}

/// <summary>Sena, who grows the flowers: 12 pictures for each of 4 movements, taken of her 3D model.</summary>
internal partial class SenaNode : Node2D
{
    private const int Idle = 0, Cast = 1, Cheer = 2, Sad = 3, Pictures = 12;

    private readonly Sprite2D _body, _light;
    private int _does = Idle;
    private double _time;
    private bool _forever;

    public SenaNode(Vector2 feet)
    {
        Position = feet;
        this.Add(Art.Shadow(96));
        _light = this.Add(Art.Sprite("glow.svg", 2.2f, new Vector2(0, -96), new Color(1, 0.9f, 0.7f, 0.18f), shine: true));
        _body = this.Add(new Sprite2D { Texture = Art.Get("sena.webp"), Hframes = Pictures, Vframes = 4, Scale = Vector2.One * 0.57f, Position = new Vector2(0, -110) });
    }

    public void Casts() => Do(Cast);

    public void Cheers(bool forever = false) => Do(Cheer, forever);

    public void Grieves(bool forever = false) => Do(Sad, forever);

    private void Do(int what, bool forever = false)
    {
        if (_forever) return;
        (_does, _time, _forever) = (what, 0, forever);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        int at = (int)(_time * (_does == Idle ? 6.5 : _does == Cast ? 13 : 9));
        if (_does != Idle && !_forever && at >= Pictures) (_does, _time, at) = (Idle, 0, 0);
        // There and back again, so that no movement jumps.
        int turn = at % (2 * Pictures - 2), picture = turn < Pictures ? turn : 2 * Pictures - 2 - turn;
        if (_forever && at >= Pictures) picture = 3 + Math.Abs(turn % 10 - 5); // keeps the arm up, or the head down
        _body.Frame = _does * Pictures + picture;
        _light.Modulate = _light.Modulate with { A = _does == Cast ? 0.5f : 0.18f };
    }
}

/// <summary>A piece of magic on its way, with a ribbon of light behind it.</summary>
internal partial class ShotNode : Node2D
{
    private readonly Line2D _ribbon;
    private readonly Sprite2D _core;
    private readonly List<Vector2> _trail = [];

    public ShotNode(string type)
    {
        var color = Art.Magic(type);
        float size = type == "sunflower" ? 1.5f : 1;
        _ribbon = this.Add(new Line2D
        {
            TopLevel = true, Width = 12 * size, JointMode = Line2D.LineJointMode.Round, WidthCurve = Taper(),
            Gradient = new Gradient { Colors = [color with { A = 0 }, color.Lightened(0.35f)], Offsets = [0, 1] },
        });
        this.Add(Art.Sprite("glow.svg", 0.6f * size, color: color));
        _core = this.Add(Art.Sprite(type switch { "daisy" => "petal.svg", "bluebell" => "ice.svg", _ => "spark.svg" }, 0.42f * size));
    }

    private static Curve Taper()
    {
        var curve = new Curve();
        curve.AddPoint(new Vector2(0, 0));
        curve.AddPoint(new Vector2(1, 1));
        return curve;
    }

    public void Show(Vector2 at)
    {
        Position = at;
        _trail.Add(at);
        if (_trail.Count > 9) _trail.RemoveAt(0);
        _ribbon.Points = [.. _trail];
        _core.Rotation += 0.25f;
    }
}
