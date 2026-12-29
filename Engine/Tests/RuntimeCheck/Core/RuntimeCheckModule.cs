using System.Text.Json;
using SmartEngine.Core;

namespace RuntimeCheck.Core;

/// <summary>Counts ticks: just enough state to see whether the game runs, stands still or was loaded.</summary>
public sealed class RuntimeCheckState
{
    public int Count { get; set; }
}

public sealed record Nothing : ICommand;

public sealed class RuntimeCheckModule : GameModule<RuntimeCheckState>, IGameRules<RuntimeCheckState>
{
    public override string Name => "runtimecheck";
    public override SimConfig Config => new() { TicksPerSecond = 60 };
    public override IGameRules<RuntimeCheckState> CreateRules(RuntimeCheckState state) => this;
    public override RuntimeCheckState CreateState(JsonElement setup, IContentSource content) => new();
    protected override void RegisterTypes(TypeRegistry types) => types.Command<Nothing>("nothing");
    public void Apply(RuntimeCheckState state, ICommand command, SimContext ctx) { }
    public void Step(RuntimeCheckState state, SimContext ctx) => state.Count++;
}
