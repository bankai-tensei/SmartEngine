using System.Numerics;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;

namespace Sample2D.Core;

// ---------------------------------------------------------------- data (assets/data)

/// <param name="Range">How far it shoots, in cells.</param>
/// <param name="Seconds">Time between two shots.</param>
/// <param name="Splash">Everything this close to the shade that was hit is hit too. 0: only that shade.</param>
/// <param name="Slow">Speed of a shade that was hit, as a share of its own. 0: does not slow.</param>
public sealed record FlowerDef(string Id, int Cost, float Range, float Seconds, int Damage, float Splash = 0, float Slow = 0, float SlowSeconds = 0) : IDefinition;

/// <param name="Stardust">What defeating it earns.</param>
/// <param name="Light">What it takes if it reaches the lily.</param>
public sealed record ShadeDef(string Id, int Health, float Speed, int Stardust, int Light) : IDefinition;

public sealed record ShadeGroup(string Type, int Count, float Every);

/// <param name="Wait">Seconds of peace before it.</param>
public sealed record WaveDef(float Wait, List<ShadeGroup> Shades);

/// <param name="Rows">'S' rift, 'G' light lily, '#' hedge, 'o' rock, '~' pond, '.' grass.</param>
public sealed record GardenDef(List<string> Rows, int Stardust, int Light, List<WaveDef> Waves);

// ---------------------------------------------------------------- state

public enum Phase { Playing, Saved, Lost }

/// <summary>The whole game. Holds the definitions too, so that a save keeps the numbers it was played with.</summary>
public sealed class GardenState
{
    public GardenDef Garden { get; set; } = new([], 0, 0, []);
    public List<FlowerDef> FlowerDefs { get; set; } = [];
    public List<ShadeDef> ShadeDefs { get; set; } = [];

    /// <summary>Where shades can walk: flowers block it.</summary>
    public GridMap Map { get; set; } = new();
    public Cell Rift { get; set; }
    public Cell Lily { get; set; }

    /// <summary>The way a shade that comes out now would take.</summary>
    public List<Vector2> Route { get; set; } = [];

    public Phase Phase { get; set; }
    public int Stardust { get; set; }
    public int Light { get; set; }

    /// <summary>Waves that have started.</summary>
    public int Wave { get; set; }

    /// <summary>Ticks until the next wave, while there is peace.</summary>
    public int WaitTicks { get; set; }

    public List<Arrival> Arrivals { get; set; } = [];
    public List<Flower> Flowers { get; set; } = [];
    public List<Shade> Shades { get; set; } = [];
    public List<Shot> Shots { get; set; } = [];
    public int Defeated { get; set; }
    public int NextId { get; set; } = 1;

    public bool Peace => Phase == Phase.Playing && Arrivals.Count == 0 && Shades.Count == 0 && Wave < Garden.Waves.Count;

    public Flower? FlowerAt(Cell cell) => Flowers.Find(f => f.Cell == cell);
}

/// <summary>A shade that is still in the rift.</summary>
public sealed class Arrival
{
    public int Ticks { get; set; }
    public string Type { get; set; } = "";
}

public sealed class Flower
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public Cell Cell { get; set; }
    public int Cooldown { get; set; }
}

public sealed class Shade
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public Vector2 Position { get; set; }
    public int Health { get; set; }
    public List<Vector2> Path { get; set; } = [];
    public float Slow { get; set; } = 1;
    public int SlowTicks { get; set; }
}

public sealed class Shot
{
    public int Id { get; set; }

    /// <summary>The kind of flower it came from.</summary>
    public string Type { get; set; } = "";
    public Vector2 Position { get; set; }
    public int Target { get; set; }

    /// <summary>Where the target is, or was when it was last seen.</summary>
    public Vector2 Aim { get; set; }
}

// ---------------------------------------------------------------- commands and events

public sealed record Plant(string Type, Cell Cell) : ICommand;

/// <summary>Takes a flower out again, for part of what it cost.</summary>
public sealed record DigUp(Cell Cell) : ICommand;

/// <summary>Do not wait for the next wave.</summary>
public sealed record CallWave : ICommand;

public enum Refusal { NotGrass, TooDear, ShadeInTheWay, WouldCloseTheWay }

public sealed record Planted(int Id, string Type, Cell Cell) : IGameEvent;
public sealed record PlantRefused(string Type, Cell Cell, Refusal Why) : IGameEvent;
public sealed record DugUp(int Id, Cell Cell, int Stardust) : IGameEvent;
public sealed record WaveStarted(int Number) : IGameEvent;
public sealed record ShotFired(int Flower, int Shade) : IGameEvent;
public sealed record ShotLanded(string Type, Vector2 Position) : IGameEvent;
public sealed record ShadeDefeated(int Id, string Type, Vector2 Position, int Stardust) : IGameEvent;
public sealed record LightTaken(int Id, int Left) : IGameEvent;
public sealed record GardenSaved(int Light) : IGameEvent;
public sealed record GardenLost : IGameEvent;
