using System.Numerics;
using System.Text.Json;
using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

// A tiny game used by the Core tests: a counter, a walker that moves one cell per tick towards a target,
// and "noise" that consumes the rules' Rng every tick so the seed matters.

public sealed class ToyState
{
    public int Counter { get; set; }
    public Vector2 Pos { get; set; }
    public Vector2 Target { get; set; }
    public long Noise { get; set; }
    public List<int> Rolls { get; set; } = new();
}

public sealed record AddCommand(int Amount) : ICommand;

public sealed record MoveCommand(Vector2 Target) : ICommand;

/// <summary>Not registered in the toy module; used to test unknown types.</summary>
public sealed record UnregisteredCommand(int X) : ICommand;

public sealed record AddedEvent(int Total, long Tick) : IGameEvent;

public sealed record ArrivedEvent(Vector2 Pos) : IGameEvent;

public sealed class ToyRules : IGameRules<ToyState>
{
    public void Apply(ToyState state, ICommand command, SimContext ctx)
    {
        switch (command)
        {
            case AddCommand add:
                state.Counter += add.Amount;
                state.Rolls.Add(ctx.Rng.Range(1, 7));
                ctx.Emit(new AddedEvent(state.Counter, ctx.Tick));
                break;
            case MoveCommand move:
                state.Target = move.Target;
                break;
        }
    }

    public void Step(ToyState state, SimContext ctx)
    {
        state.Noise = (state.Noise * 31 + ctx.Rng.NextInt(1000)) % 1_000_003;
        if (state.Pos == state.Target) return;
        var p = state.Pos;
        if (p.X != state.Target.X) p.X += Math.Sign(state.Target.X - p.X);
        else p.Y += Math.Sign(state.Target.Y - p.Y);
        state.Pos = p;
        if (p == state.Target) ctx.Emit(new ArrivedEvent(p));
    }

    public bool IsBusy(ToyState state) => state.Pos != state.Target;
}

/// <summary>An "AI" that randomly adds, sometimes scheduling the command a few ticks ahead.</summary>
public sealed class ToyAi : ICommandSource<ToyState>
{
    public void Poll(ToyState state, long tick, CommandSink sink)
    {
        if (!sink.Rng.Chance(0.4)) return;
        var amount = sink.Rng.Range(1, 4);
        if (sink.Rng.Chance(0.5)) sink.Submit(new AddCommand(amount));
        else sink.Submit(new AddCommand(-amount), tick + sink.Rng.Range(1, 4));
    }
}

public sealed class ToyModule : GameModule<ToyState>
{
    public override string Name => "toy";

    public override IGameRules<ToyState> CreateRules(ToyState state) => new ToyRules();

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<AddCommand>("add")
        .Command<MoveCommand>("move")
        .Event<AddedEvent>("added")
        .Event<ArrivedEvent>("arrived");

    public override ToyState CreateState(JsonElement setup, IContentSource content)
    {
        var state = new ToyState();
        if (setup.ValueKind != JsonValueKind.Object) return state;
        if (setup.TryGetProperty("counter", out var c)) state.Counter = c.GetInt32();
        if (setup.TryGetProperty("start", out var s))
            state.Pos = state.Target = s.Deserialize<Vector2>(Json);
        return state;
    }
}

internal static class Toy
{
    public static readonly ToyModule Module = new();

    public static Simulation<ToyState> NewSim(ulong seed = 1, SimConfig? config = null)
        => new(new ToyState(), new ToyRules(), seed, config);

    public static string Digest(Simulation<ToyState> sim) => Module.Digest(sim.State);

    /// <summary>A real-time scenario with a mix of commands spread over its ticks.</summary>
    public static Scenario RealTimeScenario(ulong seed = 7) => Scenario.Parse($$"""
        { "game": "toy", "seed": {{seed}}, "mode": "realTime", "ticks": 40,
          "setup": { "counter": 3, "start": [0, 0] },
          "commands": [
            { "tick": 0, "command": { "$type": "move", "target": [3, 2] } },
            { "tick": 2, "command": { "$type": "add", "amount": 5 } },
            { "tick": 2, "command": { "$type": "add", "amount": -1 } },
            { "tick": 15, "command": { "$type": "move", "target": [-2, 4] } },
            { "tick": 30, "command": { "$type": "add", "amount": 10 } }
          ] }
        """, Module.Json);

    public static Scenario TurnScenario() => Scenario.Parse("""
        { "game": "toy", "seed": 3, "mode": "turn",
          "setup": { "start": [1, 1] },
          "commands": [
            { "tick": 0, "command": { "target": [4, 5], "$type": "move" } },
            { "tick": 12, "command": { "amount": 2, "$type": "add" } }
          ] }
        """, Module.Json);

    public static IContentSource NoContent { get; } = new DirectoryContentSource(AppContext.BaseDirectory);
}
