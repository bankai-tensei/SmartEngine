using System.Text.Json;

namespace SmartEngine.Core;

/// <summary>
/// One game's entry point, shared by tests, the Godot runtime and the harness: its rules, its command/event types
/// and how to build the initial state from a scenario's "setup" block plus data files.
/// </summary>
public abstract class GameModule<TState> where TState : class
{
    private JsonSerializerOptions? _json;
    private JsonSerializerOptions? _jsonIndented;

    /// <summary>Short id, matches <see cref="Scenario.Game"/>.</summary>
    public abstract string Name { get; }

    public virtual SimConfig Config => new();

    /// <summary>Creates the rules. Called once per simulation; services (pathfinding etc.) are wired here.</summary>
    public abstract IGameRules<TState> CreateRules(TState state);

    /// <summary>Registers every command and event type of the game.</summary>
    protected abstract void RegisterTypes(TypeRegistry types);

    /// <summary>Builds the initial state. <paramref name="setup"/> is the scenario's game-specific block.</summary>
    public abstract TState CreateState(JsonElement setup, IContentSource content);

    public JsonSerializerOptions Json => _json ??= BuildOptions(false);
    public JsonSerializerOptions JsonIndented => _jsonIndented ??= BuildOptions(true);

    /// <summary>Creates a simulation for <paramref name="scenario"/> with its commands already queued.</summary>
    public Simulation<TState> CreateSimulation(Scenario scenario, IContentSource content)
    {
        var state = CreateState(scenario.Setup, content);
        var sim = new Simulation<TState>(state, CreateRules(state), scenario.Seed, Config);
        foreach (var c in scenario.Commands)
            sim.Submit(c.Command, c.Tick);
        return sim;
    }

    /// <summary>Runs <paramref name="scenario"/> to completion: real-time mode runs <see cref="Scenario.Ticks"/>
    /// ticks; turn mode runs until idle.</summary>
    public Simulation<TState> RunScenario(Scenario scenario, IContentSource content)
    {
        var sim = CreateSimulation(scenario, content);
        if (scenario.Mode == ScenarioMode.Turn) sim.RunUntilIdle();
        else sim.RunTicks(scenario.Ticks);
        return sim;
    }

    public string Digest(TState state) => StateDigest.Compute(state, Json);

    public string Save(Simulation<TState> sim) => SaveSystem.Save(sim, Json);

    public Simulation<TState> Load(string saveJson) => SaveSystem.Load<TState>(saveJson, CreateRules, Json, Config);

    private JsonSerializerOptions BuildOptions(bool indented)
    {
        var reg = new TypeRegistry();
        RegisterTypes(reg);
        return reg.CreateJsonOptions(indented);
    }
}
