using System.Numerics;
using System.Text.Json.Serialization;
using SmartEngine.Core;
using SmartEngine.Core.Spatial3D;

namespace Sample3D.Core;

// Units are metres, Y is up and -Z is "forward", as in Godot.

public enum Phase { Playing, Cleared, GameOver }

/// <summary>Whole saved state of the game.</summary>
public sealed class Sample3DState
{
    /// <summary>Level file name without extension (data/levels).</summary>
    public string Level { get; set; } = "";

    public Phase Phase { get; set; }

    /// <summary>Ticks since the (re)start; drives the lifts.</summary>
    public long Clock { get; set; }

    public Player Player { get; set; } = new();
    public List<Solid> Solids { get; set; } = new();
    public List<Coin> Coins { get; set; } = new();
    public List<Enemy> Enemies { get; set; } = new();
    public List<Vector3> Checkpoints { get; set; } = new();

    /// <summary>Index of the last checkpoint reached, or -1: respawn at <see cref="Start"/>.</summary>
    public int Checkpoint { get; set; } = -1;

    public Vector3 Start { get; set; }
    public Vector3 Goal { get; set; }

    /// <summary>Falling below this height costs one health.</summary>
    public float KillY { get; set; }

    public int CoinsTaken => Coins.Count(c => c.Taken);
}

public sealed class Player : CharacterBody
{
    public int Health { get; set; }
    public int InvulnerableTicks { get; set; }

    /// <summary>Ticks left without control after being hit.</summary>
    public int StunTicks { get; set; }
}

/// <summary>A box to stand on or bump into. Moves back and forth between two points if <see cref="To"/> is set.</summary>
public sealed class Solid : IBox
{
    /// <summary>Id of a <see cref="PieceDef"/>, which is also the name of its model.</summary>
    public string Piece { get; set; } = "";

    public Vector3 Position { get; set; }

    /// <summary>Extents of the box around <see cref="Position"/>.</summary>
    public Vector3 BoxMin { get; set; }
    public Vector3 BoxMax { get; set; }

    /// <summary>Upward speed given to whoever lands on it; 0 = none.</summary>
    public float Bounce { get; set; }

    /// <summary>Quarter turns around Y.</summary>
    public int Turn { get; set; }

    public Vector3 From { get; set; }
    public Vector3? To { get; set; }

    /// <summary>Ticks for the way there and back.</summary>
    public int PeriodTicks { get; set; }

    [JsonIgnore] public Vector3 Min => Position + BoxMin;
    [JsonIgnore] public Vector3 Max => Position + BoxMax;
}

public sealed class Coin
{
    public Vector3 Position { get; set; }
    public bool Taken { get; set; }
}

/// <summary>Walks back and forth. Touching it hurts, landing on it defeats it.</summary>
public sealed class Enemy
{
    public Vector3 Position { get; set; }
    public Vector3 From { get; set; }
    public Vector3 To { get; set; }
    public float Speed { get; set; }
    public bool Returning { get; set; }
    public bool Defeated { get; set; }
}

// ---- Data files ----

/// <summary>data/pieces.json: collision size of each piece. models/models.mjs reads the same file.</summary>
/// <param name="Standing">True: the position is the middle of the bottom (props). False: the middle of the top
/// (platforms), so a platform at height 2 is walked on at height 2.</param>
public sealed record PieceDef(string Id, Vector3 Size, bool Standing = false, float Bounce = 0) : IDefinition;

/// <summary>data/levels/*.json</summary>
public sealed class LevelDef
{
    public Vector3 Start { get; set; }
    public Vector3 Goal { get; set; }
    public float KillY { get; set; }
    public List<SolidPlacement> Solids { get; set; } = new();
    public List<Vector3> Coins { get; set; } = new();
    public List<EnemyPlacement> Enemies { get; set; } = new();
    public List<Vector3> Checkpoints { get; set; } = new();

    /// <summary>Models without collision. Only the view uses them.</summary>
    public List<DecorPlacement> Decor { get; set; } = new();
}

public sealed record SolidPlacement(string Piece, Vector3 At, int Turn = 0, Vector3? To = null, float Seconds = 0);
public sealed record EnemyPlacement(Vector3 From, Vector3 To, float Speed = 1.5f);
public sealed record DecorPlacement(string Model, Vector3 At, float Yaw = 0, float Scale = 1);

/// <summary>Scenario "setup" block. <paramref name="Start"/> overrides the level's start (to try one spot).</summary>
public sealed record Sample3DSetup(string Level = "garden", Vector3? Start = null);

// ---- Commands ($type names in parentheses). The view sends them only when the input changes. ----

/// <summary>("move") Hold the stick in this world direction (x, z). Longer than 1 is shortened to 1.</summary>
public sealed record MoveInput(Vector2 Direction) : ICommand;

/// <summary>("jump") Press or release the jump button. Holding it jumps higher.</summary>
public sealed record JumpInput(bool Held) : ICommand;

/// <summary>("restart") Start the level over.</summary>
public sealed record Restart : ICommand;

// ---- Events ----

public sealed record Jumped(Vector3 Position) : IGameEvent;
public sealed record Bounced(int Solid) : IGameEvent;
public sealed record Landed(Vector3 Position, float Speed) : IGameEvent;
public sealed record CoinCollected(int Coin) : IGameEvent;
public sealed record EnemyDefeated(int Enemy) : IGameEvent;
public sealed record PlayerHurt(int Health) : IGameEvent;

/// <summary>Fell off; back at the last checkpoint unless that was the last health.</summary>
public sealed record PlayerFell(int Health) : IGameEvent;

public sealed record CheckpointReached(int Checkpoint) : IGameEvent;
public sealed record LevelCleared(int Coins, long Ticks) : IGameEvent;
public sealed record GameOver : IGameEvent;
public sealed record Restarted : IGameEvent;
