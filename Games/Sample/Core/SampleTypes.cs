using System.Numerics;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;

namespace Sample.Core;

// Data contract of the sample game, shared by the rules (Sample.Core), the tests and the Godot view.
// World units: 1 unit = 1 grid cell (GridMap.CellSize = 1). The view decides pixels per unit.

/// <summary>Whole saved state of the sample game.</summary>
public sealed class SampleState
{
    public GridMap Map { get; set; } = new(1, 1);
    public List<Unit> Units { get; set; } = new();
    public int NextUnitId { get; set; } = 1;

    public Unit? FindUnit(int id) => Units.Find(u => u.Id == id);
}

public sealed class Unit
{
    public int Id { get; set; }

    /// <summary>Id of a <see cref="UnitDef"/> (data/units.json).</summary>
    public string Type { get; set; } = "";

    /// <summary>World units per second, copied from the definition when the unit is created.</summary>
    public float Speed { get; set; }

    public Vector2 Position { get; set; }

    /// <summary>Remaining waypoints (world positions); empty when idle. The unit walks toward Path[0].</summary>
    public List<Vector2> Path { get; set; } = new();

    /// <summary>Final destination of the current move, or null when idle.</summary>
    public Vector2? Destination { get; set; }

    public bool IsMoving => Path.Count > 0;
}

/// <summary>Unit type definition from data/units.json.</summary>
public sealed record UnitDef(string Id, string Name, float Speed, string Color) : IDefinition;

/// <summary>Scenario "setup" block: map rows ('#' = wall) and units to spawn at cells.</summary>
public sealed class SampleSetup
{
    public List<string> Map { get; set; } = new();
    public List<UnitSpawn> Units { get; set; } = new();
}

public sealed record UnitSpawn(string Type, Cell Cell);

// ---- Commands ($type names in parentheses) ----

/// <summary>("move") Walk unit <paramref name="UnitId"/> to <paramref name="Target"/> (world position) along a path.
/// A new move replaces the current one. Unknown unit or unreachable target → <see cref="MoveRejected"/>.</summary>
public sealed record MoveCommand(int UnitId, Vector2 Target) : ICommand;

/// <summary>("stop") Stop where it is.</summary>
public sealed record StopCommand(int UnitId) : ICommand;

// ---- Events ----

/// <summary>("moveStarted") A path was found; <paramref name="Path"/> = waypoints, last = target.</summary>
public sealed record MoveStarted(int UnitId, IReadOnlyList<Vector2> Path) : IGameEvent;

/// <summary>("moveRejected")</summary>
public sealed record MoveRejected(int UnitId, Vector2 Target, string Reason) : IGameEvent;

/// <summary>("unitArrived")</summary>
public sealed record UnitArrived(int UnitId, Vector2 Position) : IGameEvent;

/// <summary>("unitStopped")</summary>
public sealed record UnitStopped(int UnitId, Vector2 Position) : IGameEvent;
