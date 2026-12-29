using System.Text.Json;
using SmartEngine.Core;

namespace __NAME__.Core;

/// <summary>The whole game state. Plain data: serialized for saves and digests.</summary>
public sealed class __NAME__State
{
    public int Width { get; set; } = 12;
    public int Height { get; set; } = 8;
    public int X { get; set; }
    public int Y { get; set; }
    public int TargetX { get; set; }
    public int TargetY { get; set; }
    public int Moves { get; set; }
}

/// <summary>Asks the marker to walk to a cell, one cell per tick. Ignored if outside the board.</summary>
public sealed record MoveTo(int X, int Y) : ICommand;

public sealed record Arrived(int X, int Y) : IGameEvent;

public sealed class __NAME__Rules : IGameRules<__NAME__State>
{
    public void Apply(__NAME__State state, ICommand command, SimContext ctx)
    {
        if (command is MoveTo m && m.X >= 0 && m.Y >= 0 && m.X < state.Width && m.Y < state.Height)
        {
            state.TargetX = m.X;
            state.TargetY = m.Y;
        }
    }

    public void Step(__NAME__State state, SimContext ctx)
    {
        if (!IsBusy(state)) return;
        state.X += Math.Sign(state.TargetX - state.X);
        state.Y += Math.Sign(state.TargetY - state.Y);
        state.Moves++;
        if (!IsBusy(state)) ctx.Emit(new Arrived(state.X, state.Y));
    }

    public bool IsBusy(__NAME__State state) => state.X != state.TargetX || state.Y != state.TargetY;
}

public sealed class __NAME__Module : GameModule<__NAME__State>
{
    public override string Name => "__LOWER__";

    public override SimConfig Config => new() { TicksPerSecond = 10 };

    public override IGameRules<__NAME__State> CreateRules(__NAME__State state) => new __NAME__Rules();

    protected override void RegisterTypes(TypeRegistry types) =>
        types.Command<MoveTo>("moveTo").Event<Arrived>("arrived");

    /// <summary>setup: { "width": 12, "height": 8, "x": 1, "y": 1 }</summary>
    public override __NAME__State CreateState(JsonElement setup, IContentSource content)
    {
        var state = setup.ValueKind == JsonValueKind.Object
            ? setup.Deserialize<__NAME__State>(Json) ?? new __NAME__State()
            : new __NAME__State();
        state.TargetX = state.X;
        state.TargetY = state.Y;
        return state;
    }
}
