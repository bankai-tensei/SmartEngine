using System.Text.Json;

namespace SmartEngine.Core;

public enum ScenarioMode
{
    /// <summary>Run a fixed number of ticks (<see cref="Scenario.Ticks"/>).</summary>
    RealTime,

    /// <summary>Run until the queue is empty and the rules are idle.</summary>
    Turn,
}

public sealed record ScenarioCommand(long Tick, ICommand Command);

/// <summary>
/// Initial state + timed commands + how long to run. One JSON file is read both by Core tests and by the Godot
/// harness, so both run exactly the same thing. Example:
/// <code>
/// { "game": "sample", "seed": 1, "mode": "realTime", "ticks": 100,
///   "setup": { ...game specific... },
///   "commands": [ { "tick": 0, "command": { "$type": "move", "unitId": 1, "target": [5, 3] } } ] }
/// </code>
/// </summary>
public sealed class Scenario
{
    private static readonly JsonElement EmptyObject = JsonDocument.Parse("{}").RootElement.Clone();

    public string Game { get; set; } = "";
    public ulong Seed { get; set; }
    public ScenarioMode Mode { get; set; } = ScenarioMode.RealTime;
    public long Ticks { get; set; }

    /// <summary>Game-specific setup block; an empty object when the file has none.</summary>
    public JsonElement Setup { get; set; } = EmptyObject;

    public List<ScenarioCommand> Commands { get; set; } = [];

    /// <summary>Parses a scenario; <paramref name="options"/> must come from the game's
    /// <see cref="GameModule{TState}.Json"/> so commands resolve.</summary>
    public static Scenario Parse(string json, JsonSerializerOptions options)
    {
        var s = JsonSerializer.Deserialize<Scenario>(json, options) ?? throw new JsonException("Scenario is null.");
        s.Commands ??= [];
        if (s.Ticks < 0) throw new JsonException($"Scenario ticks must be >= 0 (got {s.Ticks}).");
        for (var i = 0; i < s.Commands.Count; i++)
            if (s.Commands[i]?.Command is null || s.Commands[i].Tick < 0)
                throw new JsonException($"Scenario command {i} is missing its command or has a negative tick.");
        return s;
    }

    public string ToJson(JsonSerializerOptions options) => JsonSerializer.Serialize(this, options);
}
