using System.Text.Json;
using SmartEngine.Core;
using SmartEngine.Core.Spatial;
using SmartEngine.Core.Spatial2D;

namespace Sample.Core;

/// <summary>Entry point of the sample game: one or more units walking on a grid when given move commands.</summary>
public sealed class SampleModule : GameModule<SampleState>
{
    /// <summary>Unit definitions file, relative to the content root.</summary>
    public const string UnitsFile = "units.json";

    private readonly Func<SampleState, IPathfinder> _pathfinderFactory;

    /// <param name="pathfinderFactory">Builds the pathfinder for a state (tests inject fakes). Default:
    /// <see cref="GridPathfinder"/> over <see cref="SampleState.Map"/>.</param>
    public SampleModule(Func<SampleState, IPathfinder>? pathfinderFactory = null)
    {
        _pathfinderFactory = pathfinderFactory ?? (state => new GridPathfinder(state.Map));
    }

    public override string Name => "sample";

    public override IGameRules<SampleState> CreateRules(SampleState state) => new SampleRules(_pathfinderFactory(state));

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<MoveCommand>("move")
        .Command<StopCommand>("stop")
        .Event<MoveStarted>("moveStarted")
        .Event<MoveRejected>("moveRejected")
        .Event<UnitArrived>("unitArrived")
        .Event<UnitStopped>("unitStopped");

    public override SampleState CreateState(JsonElement setup, IContentSource content)
    {
        ArgumentNullException.ThrowIfNull(content);
        SampleSetup parsed;
        try
        {
            parsed = setup.Deserialize<SampleSetup>(Json) ?? throw new InvalidDataException("Sample setup is null.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid sample setup: {ex.Message}", ex);
        }
        if (parsed.Map is null || parsed.Map.Count == 0)
            throw new InvalidDataException("Sample setup has no map rows.");

        GridMap map;
        try { map = GridMap.FromRows(parsed.Map); }
        catch (ArgumentException ex) { throw new InvalidDataException($"Invalid sample map: {ex.Message}", ex); }

        var defs = Definitions.Load<UnitDef>(content, UnitsFile, Json);
        var state = new SampleState { Map = map };
        var spawns = parsed.Units ?? new List<UnitSpawn>();
        for (var i = 0; i < spawns.Count; i++)
        {
            var spawn = spawns[i] ?? throw new InvalidDataException($"Unit spawn {i} is null.");
            if (!defs.TryGetValue(spawn.Type ?? "", out var def))
                throw new InvalidDataException(
                    $"Unit spawn {i}: unknown unit type '{spawn.Type}' (not defined in {UnitsFile}; known: {string.Join(", ", defs.Keys)}).");
            if (!(def.Speed > 0f) || float.IsInfinity(def.Speed))
                throw new InvalidDataException($"Unit type '{def.Id}' in {UnitsFile} must have a positive, finite speed (got {def.Speed}).");
            if (!map.IsWalkable(spawn.Cell))
                throw new InvalidDataException($"Unit spawn {i} ({def.Id}) at cell ({spawn.Cell.X}, {spawn.Cell.Y}) is outside the map or on a wall.");

            state.Units.Add(new Unit
            {
                Id = state.NextUnitId++,
                Type = def.Id,
                Speed = def.Speed,
                Position = map.CellCenter(spawn.Cell),
            });
        }
        return state;
    }
}
