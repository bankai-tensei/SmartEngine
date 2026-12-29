using System.Globalization;
using Godot;
using Sample.Core;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;
using SmartEngine.Runtime;
using NVec = System.Numerics.Vector2;

namespace Sample.View;

/// <summary>
/// Draws the sample game: grid map (one node), units interpolated between ticks, each unit's remaining path and
/// destination, the route of its last move, event effects (rejected move, arrival) and a HUD. Input becomes
/// MoveCommand / StopCommand via <see cref="Simulation{TState}.Submit"/>; the view never writes to the state.
/// </summary>
public sealed class SampleView : IGameView<SampleState>
{
    private const float TopBar = 84f;
    private const float BottomBar = 30f;
    private const float Margin = 12f;
    private const double FlashSeconds = 1.2;

    private static readonly Color Background = new(0.05f, 0.06f, 0.08f);
    private static readonly Color MapBorder = new(0.32f, 0.36f, 0.44f);
    private static readonly Color FloorGap = new(0.13f, 0.15f, 0.19f);
    private static readonly Color Floor = new(0.21f, 0.24f, 0.30f);
    private static readonly Color WallEdge = new(0.50f, 0.46f, 0.40f);
    private static readonly Color Wall = new(0.80f, 0.76f, 0.68f);
    private static readonly Color RejectColor = new(1f, 0.18f, 0.18f);
    private static readonly Color ArriveColor = new(0.30f, 1f, 0.45f);
    private static readonly Color HudPanel = new(0f, 0f, 0f, 0.72f);
    private static readonly Color FallbackUnitColor = new(1f, 0f, 1f);

    private readonly Dictionary<int, NVec> _previous = new();   // unit positions at the start of the last tick
    private readonly Dictionary<int, Vector2> _drawn = new();   // interpolated pixel positions of this frame
    private readonly Dictionary<int, Line2D> _paths = new();    // remaining path while moving
    private readonly Dictionary<int, Line2D> _trails = new();   // full route of the last accepted move
    private readonly Dictionary<int, NVec> _rejectedAt = new(); // last rejected target, until the unit moves again
    private readonly HashSet<int> _arrived = new();             // arrived and not moved since
    private readonly List<Effect> _effects = new();

    private IReadOnlyDictionary<string, UnitDef> _defs = new Dictionary<string, UnitDef>();
    private GameRunner<SampleState> _runner = null!;
    private Simulation<SampleState> _sim = null!;
    private Node2D _world = null!;
    private Node2D _trailLayer = null!;
    private Node2D _pathLayer = null!;
    private DrawLayer _overlay = null!;
    private Label _status = null!;
    private Label _unitInfo = null!;
    private Label _eventLabel = null!;
    private float _ppu; // pixels per world unit
    private int _selected;
    private double _time;
    private string _lastEvent = "last event: -";
    private Color _lastEventColor = Colors.White;

    private enum EffectKind { Reject, Arrive, Stop }

    private readonly record struct Effect(EffectKind Kind, NVec Position, double Start, int UnitId);

    public void Build(Node root, Simulation<SampleState> sim, GameRunner<SampleState> runner)
    {
        _sim = sim;
        _runner = runner;
        _defs = Definitions.Load<UnitDef>(runner.Content, SampleModule.UnitsFile, runner.Module.Json);
        RenderingServer.SetDefaultClearColor(Background);

        // Layout: fit the whole map into the area between the HUD bars and centre it there.
        var map = sim.State.Map;
        var screen = root.GetViewport().GetVisibleRect().Size;
        float worldW = Math.Max(1, map.Width) * map.CellSize, worldH = Math.Max(1, map.Height) * map.CellSize;
        float areaW = screen.X - 2 * Margin, areaH = screen.Y - TopBar - BottomBar - 2 * Margin;
        _ppu = Math.Clamp(MathF.Floor(Math.Min(areaW / worldW, areaH / worldH)), 2f, 96f);
        var mapCentre = new Vector2(worldW, worldH) * _ppu / 2;
        var areaCentre = new Vector2(screen.X / 2, TopBar + Margin + areaH / 2);
        root.AddCamera2D(mapCentre - (areaCentre - screen / 2));

        _world = root.Add(new Node2D(), "World");
        _world.Add(new DrawLayer { OnDraw = DrawMap }, "Map");
        _trailLayer = _world.Add(new Node2D(), "Trails");
        _pathLayer = _world.Add(new Node2D(), "Paths");
        _overlay = _world.Add(new DrawLayer { OnDraw = DrawOverlay }, "Overlay");

        var hud = root.AddHud();
        hud.Add(new ColorRect { Color = HudPanel, Position = Vector2.Zero, Size = new Vector2(screen.X, TopBar), MouseFilter = Control.MouseFilterEnum.Ignore });
        hud.Add(new ColorRect { Color = HudPanel, Position = new Vector2(0, screen.Y - BottomBar), Size = new Vector2(screen.X, BottomBar), MouseFilter = Control.MouseFilterEnum.Ignore });
        _status = HudLabel(hud, new Vector2(12, 4), 18);
        _unitInfo = HudLabel(hud, new Vector2(12, 30), 18);
        _eventLabel = HudLabel(hud, new Vector2(12, 56), 17);
        var hint = HudLabel(hud, new Vector2(12, screen.Y - BottomBar + 4), 15);
        hint.Text = "Left click: move selected unit to cell    Right click / S: stop    Tab: select next unit";
        hint.Modulate = new Color(0.8f, 0.85f, 0.95f);

        Snapshot(sim);
        sim.BeforeTick += Snapshot;
        sim.Events.Subscribe<MoveStarted>(OnMoveStarted);
        sim.Events.Subscribe<MoveRejected>(OnMoveRejected);
        sim.Events.Subscribe<UnitArrived>(OnUnitArrived);
        sim.Events.Subscribe<UnitStopped>(OnUnitStopped);
        _selected = sim.State.Units.Count > 0 ? sim.State.Units[0].Id : 0;
    }

    public void Render(Simulation<SampleState> sim, double alpha)
    {
        _time += _world.GetProcessDeltaTime();
        _effects.RemoveAll(e => _time - e.Start > FlashSeconds);
        if (sim.State.FindUnit(_selected) == null && sim.State.Units.Count > 0) _selected = sim.State.Units[0].Id;

        _drawn.Clear();
        foreach (var u in sim.State.Units)
        {
            var prev = _previous.TryGetValue(u.Id, out var p) ? p : u.Position;
            var pos = ViewKit.Lerp(prev, u.Position, alpha) * _ppu;
            _drawn[u.Id] = pos;

            var line = LineFor(_paths, _pathLayer, u.Id, Math.Max(2.5f, _ppu * 0.09f), UnitColor(u).Lightened(0.35f));
            line.Visible = u.IsMoving;
            if (u.IsMoving)
            {
                var points = new Vector2[u.Path.Count + 1];
                points[0] = pos;
                for (int i = 0; i < u.Path.Count; i++) points[i + 1] = Px(u.Path[i]);
                line.Points = points;
            }
        }
        _overlay.QueueRedraw();
        UpdateHud(sim);
    }

    public void HandleInput(InputEvent e, Simulation<SampleState> sim)
    {
        if (_selected == 0) return;
        switch (e)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
            {
                var map = sim.State.Map;
                var local = _world.GetGlobalTransformWithCanvas().AffineInverse() * click.Position;
                var cell = map.WorldToCell((local / _ppu).ToNumerics());
                if (!map.InBounds(cell)) return;
                sim.Submit(new MoveCommand(_selected, map.CellCenter(cell))); // walls too: the rules decide
                _world.GetViewport().SetInputAsHandled();
                break;
            }
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.S }:
                sim.Submit(new StopCommand(_selected));
                _world.GetViewport().SetInputAsHandled();
                break;
            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab }:
            {
                var units = sim.State.Units;
                int i = units.FindIndex(u => u.Id == _selected);
                if (units.Count > 0) _selected = units[(i + 1) % units.Count].Id;
                _world.GetViewport().SetInputAsHandled();
                break;
            }
        }
    }

    // ---------------------------------------------------------------- events (visuals only)

    private void Snapshot(Simulation<SampleState> sim)
    {
        _previous.Clear();
        foreach (var u in sim.State.Units) _previous[u.Id] = u.Position;
    }

    private long EventTick => _sim.Tick - 1; // events are delivered right after the tick that emitted them

    private void OnMoveStarted(MoveStarted e)
    {
        _rejectedAt.Remove(e.UnitId);
        _arrived.Remove(e.UnitId);
        var unit = _sim.State.FindUnit(e.UnitId);
        if (unit != null && e.Path.Count > 0)
        {
            var start = _previous.TryGetValue(e.UnitId, out var p) ? p : unit.Position;
            var points = new Vector2[e.Path.Count + 1];
            points[0] = Px(start);
            for (int i = 0; i < e.Path.Count; i++) points[i + 1] = Px(e.Path[i]);
            var trail = LineFor(_trails, _trailLayer, e.UnitId, Math.Max(1.5f, _ppu * 0.05f), UnitColor(unit) with { A = 0.5f });
            trail.Points = points;
            trail.Visible = true;
        }
        var target = e.Path.Count > 0 ? Fmt(e.Path[^1]) : "?";
        SetEvent($"tick {EventTick}: unit #{e.UnitId} move started -> {target} ({e.Path.Count} waypoints)", Colors.White);
    }

    private void OnMoveRejected(MoveRejected e)
    {
        _rejectedAt[e.UnitId] = e.Target;
        _effects.Add(new Effect(EffectKind.Reject, e.Target, _time, e.UnitId));
        SetEvent($"tick {EventTick}: unit #{e.UnitId} MOVE REJECTED -> {Fmt(e.Target)}: {e.Reason}", new Color(1f, 0.45f, 0.45f));
    }

    private void OnUnitArrived(UnitArrived e)
    {
        _arrived.Add(e.UnitId);
        _effects.Add(new Effect(EffectKind.Arrive, e.Position, _time, e.UnitId));
        SetEvent($"tick {EventTick}: unit #{e.UnitId} ARRIVED at {Fmt(e.Position)}", new Color(0.5f, 1f, 0.6f));
    }

    private void OnUnitStopped(UnitStopped e)
    {
        _arrived.Remove(e.UnitId);
        _effects.Add(new Effect(EffectKind.Stop, e.Position, _time, e.UnitId));
        SetEvent($"tick {EventTick}: unit #{e.UnitId} stopped at {Fmt(e.Position)}", new Color(1f, 0.85f, 0.4f));
    }

    private void SetEvent(string text, Color color)
    {
        _lastEvent = "last event: " + text;
        _lastEventColor = color;
    }

    // ---------------------------------------------------------------- drawing

    private void DrawMap(DrawLayer g)
    {
        var map = _sim.State.Map;
        float cell = map.CellSize * _ppu;
        var size = new Vector2(map.Width, map.Height) * cell;
        float border = Math.Max(2f, cell * 0.08f);
        g.DrawRect(new Rect2(-Vector2.One * border, size + Vector2.One * 2 * border), MapBorder);
        g.DrawRect(new Rect2(Vector2.Zero, size), FloorGap);
        float gap = cell >= 8 ? 1f : 0f;
        float bevel = cell >= 10 ? Math.Max(1f, MathF.Round(cell * 0.12f)) : 0f;
        for (int y = 0; y < map.Height; y++)
        for (int x = 0; x < map.Width; x++)
        {
            var rect = new Rect2(new Vector2(x, y) * cell, new Vector2(cell, cell));
            if (map.IsWalkable(new Cell(x, y)))
            {
                g.DrawRect(rect.Grow(-gap), Floor);
            }
            else
            {
                g.DrawRect(rect, WallEdge);
                g.DrawRect(new Rect2(rect.Position, rect.Size - new Vector2(bevel, bevel)), Wall);
            }
        }
    }

    private void DrawOverlay(DrawLayer g)
    {
        var state = _sim.State;
        float cell = state.Map.CellSize * _ppu;
        float radius = Math.Max(5f, cell * 0.36f); // stays visible on large maps
        var font = ThemeDB.FallbackFont;

        // Destinations of moving units and last rejected targets.
        foreach (var u in state.Units)
        {
            if (u.Destination is { } dest)
            {
                var c = UnitColor(u).Lightened(0.35f);
                var d = Px(dest);
                g.DrawArc(d, radius * 0.75f, 0, Mathf.Tau, 32, c, Math.Max(2f, cell * 0.07f), true);
                g.DrawCircle(d, Math.Max(2f, radius * 0.22f), c);
            }
            if (_rejectedAt.TryGetValue(u.Id, out var rej)) DrawCross(g, Px(rej), radius * 0.6f, RejectColor, Math.Max(2f, cell * 0.08f));
        }

        // Event effects (fade out over FlashSeconds).
        foreach (var e in _effects)
        {
            float t = (float)((_time - e.Start) / FlashSeconds);
            float fade = 1f - t;
            var p = Px(e.Position);
            switch (e.Kind)
            {
                case EffectKind.Reject:
                    g.DrawRect(CellRect(e.Position), RejectColor with { A = 0.45f * fade });
                    DrawCross(g, p, radius * (1.1f + 0.4f * t), RejectColor with { A = fade }, Math.Max(3f, cell * 0.12f));
                    g.DrawArc(p, radius * (1.2f + 1.3f * t), 0, Mathf.Tau, 40, RejectColor with { A = fade }, Math.Max(2f, cell * 0.06f), true);
                    break;
                case EffectKind.Arrive:
                    g.DrawArc(p, radius * (1.1f + 1.4f * t), 0, Mathf.Tau, 40, ArriveColor with { A = fade }, Math.Max(2f, cell * 0.08f), true);
                    break;
                case EffectKind.Stop:
                    g.DrawArc(p, radius * (1.1f + 0.8f * t), 0, Mathf.Tau, 40, new Color(1f, 0.85f, 0.4f, fade), Math.Max(2f, cell * 0.06f), true);
                    break;
            }
        }

        // Units (interpolated), selection and arrival rings, id labels.
        foreach (var u in state.Units)
        {
            if (!_drawn.TryGetValue(u.Id, out var pos)) continue;
            var color = UnitColor(u);
            if (_arrived.Contains(u.Id))
                g.DrawArc(pos, radius + Math.Max(3f, cell * 0.1f), 0, Mathf.Tau, 40, ArriveColor, Math.Max(2f, cell * 0.06f), true);
            if (u.Id == _selected)
                g.DrawArc(pos, radius + Math.Max(2f, cell * 0.04f), 0, Mathf.Tau, 40, Colors.White, Math.Max(2f, cell * 0.05f), true);
            g.DrawCircle(pos, radius, Colors.Black);
            g.DrawCircle(pos, radius * 0.86f, color);
            if (radius >= 8)
            {
                int fontSize = (int)Math.Clamp(radius * 0.95f, 8, 28);
                var textColor = color.Luminance > 0.55f ? Colors.Black : Colors.White;
                float w = radius * 2;
                g.DrawString(font, pos + new Vector2(-w / 2, fontSize * 0.36f), u.Id.ToString(CultureInfo.InvariantCulture),
                    HorizontalAlignment.Center, w, fontSize, textColor);
            }
        }
    }

    private static void DrawCross(DrawLayer g, Vector2 p, float r, Color c, float width)
    {
        g.DrawLine(p + new Vector2(-r, -r), p + new Vector2(r, r), c, width, true);
        g.DrawLine(p + new Vector2(-r, r), p + new Vector2(r, -r), c, width, true);
    }

    private Rect2 CellRect(NVec world)
    {
        var map = _sim.State.Map;
        var c = map.WorldToCell(world);
        float cell = map.CellSize * _ppu;
        return new Rect2(new Vector2(c.X, c.Y) * cell, new Vector2(cell, cell));
    }

    // ---------------------------------------------------------------- HUD

    private void UpdateHud(Simulation<SampleState> sim)
    {
        string mode = _runner.IsTurnMode ? "turn" : "realTime";
        string scenario = _runner.Options.Scenario;
        var map = sim.State.Map;
        _status.Text = $"tick {sim.Tick}    mode {mode}    scenario {scenario}    map {map.Width}x{map.Height}    units {sim.State.Units.Count}";

        var u = sim.State.FindUnit(_selected);
        if (u == null)
        {
            _unitInfo.Text = "selected: (no units)";
        }
        else
        {
            var name = _defs.TryGetValue(u.Type, out var def) ? def.Name : u.Type;
            var cell = map.WorldToCell(u.Position);
            string where = $"pos {Fmt(u.Position)} cell ({cell.X}, {cell.Y})";
            _unitInfo.Text = u.IsMoving
                ? $"selected #{u.Id} {name}: MOVING to {(u.Destination is { } d ? Fmt(d) : "?")}, {where}, {u.Path.Count} waypoint(s) left"
                : $"selected #{u.Id} {name}: IDLE, {where}";
            _unitInfo.Modulate = UnitColor(u).Lightened(0.5f);
        }
        _eventLabel.Text = _lastEvent;
        _eventLabel.Modulate = _lastEventColor;
    }

    private static Label HudLabel(Node parent, Vector2 position, int fontSize)
    {
        var label = parent.AddLabel("", position, fontSize);
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }

    // ---------------------------------------------------------------- helpers

    private Vector2 Px(NVec world) => world.ToGodot() * _ppu;

    private Color UnitColor(Unit u) =>
        _defs.TryGetValue(u.Type, out var def) ? Color.FromString(def.Color, FallbackUnitColor) : FallbackUnitColor;

    private static Line2D LineFor(Dictionary<int, Line2D> lines, Node parent, int id, float width, Color color)
    {
        if (!lines.TryGetValue(id, out var line))
        {
            line = parent.Add(new Line2D
            {
                Width = width,
                DefaultColor = color,
                JointMode = Line2D.LineJointMode.Round,
                BeginCapMode = Line2D.LineCapMode.Round,
                EndCapMode = Line2D.LineCapMode.Round,
                Antialiased = true,
            }, $"Line{id}");
            lines[id] = line;
        }
        return line;
    }

    private static string Fmt(NVec v) =>
        string.Create(CultureInfo.InvariantCulture, $"({v.X:0.0}, {v.Y:0.0})");
}
