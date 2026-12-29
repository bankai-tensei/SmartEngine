using Godot;
using SmartEngine.Core;
using SmartEngine.Runtime;
using __NAME__.Core;

namespace __NAME__.View;

/// <summary>Draws the board and the marker (interpolated between ticks); a left click submits MoveTo.</summary>
public sealed class __NAME__View : IGameView<__NAME__State>
{
    private const float Cell = 48f;
    private static readonly Vector2 Origin = new(48, 64);

    private ColorRect _marker = null!;
    private Label _status = null!;
    private Vector2 _previous; // marker cell at the start of the last tick

    /// <summary>Title screen, pause (Esc), settings and saves. Remove this for a game without them.</summary>
    public MenuOptions Menu => new() { Help = "Click a cell to move     Esc: pause" };

    public string Summary(Simulation<__NAME__State> sim) => $"{sim.State.Moves} moves";

    public void Build(Node root, Simulation<__NAME__State> sim, GameRunner<__NAME__State> runner)
    {
        var s = sim.State;
        var board = root.Add(new Node2D(), "Board");
        for (int y = 0; y < s.Height; y++)
        for (int x = 0; x < s.Width; x++)
        {
            board.Add(new ColorRect
            {
                Position = Origin + new Vector2(x, y) * Cell + Vector2.One,
                Size = new Vector2(Cell - 2, Cell - 2),
                Color = (x + y) % 2 == 0 ? new Color(0.16f, 0.2f, 0.28f) : new Color(0.12f, 0.15f, 0.21f),
            });
        }
        _marker = board.Add(new ColorRect { Size = new Vector2(Cell - 12, Cell - 12), Color = new Color(1f, 0.75f, 0.2f) }, "Marker");
        _status = root.AddHud().AddLabel("", new Vector2(16, 16), 20);
        _previous = new Vector2(s.X, s.Y);
        sim.BeforeTick += x => _previous = new Vector2(x.State.X, x.State.Y);
    }

    public void Render(Simulation<__NAME__State> sim, double alpha)
    {
        var s = sim.State;
        var cell = _previous.Lerp(new Vector2(s.X, s.Y), (float)alpha);
        _marker.Position = Origin + cell * Cell + new Vector2(6, 6);
        _status.Text = $"tick {sim.Tick}   pos ({s.X}, {s.Y})   moves {s.Moves}   - click a cell to move";
    }

    public void HandleInput(InputEvent e, Simulation<__NAME__State> sim)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            var cell = ((click.Position - Origin) / Cell).Floor();
            sim.Submit(new MoveTo((int)cell.X, (int)cell.Y));
        }
    }
}
