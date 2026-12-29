using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartEngine.Core;
using SmartEngine.Core.Spatial3D;

namespace __NAME__.Core;

// Units are metres, Y is up and -Z is "forward", as in Godot.

/// <summary>The whole game state. Plain data: serialized for saves and digests.</summary>
public sealed class __NAME__State
{
    /// <summary>Ticks since the start; drives the lifts.</summary>
    public long Clock { get; set; }

    public CharacterBody Player { get; set; } = new();
    public List<Box> Boxes { get; set; } = new();
    public List<Coin> Coins { get; set; } = new();
    public Vector3 Start { get; set; }

    /// <summary>Falling below this height puts the player back to the start.</summary>
    public float KillY { get; set; }

    [JsonIgnore] public int CoinsTaken => Coins.Count(c => c.Taken);
    [JsonIgnore] public bool Finished => CoinsTaken == Coins.Count;
}

/// <summary>A platform. Moves back and forth between two places if <see cref="To"/> is set.</summary>
public sealed class Box : IBox
{
    /// <summary>Middle of the top.</summary>
    public Vector3 At { get; set; }

    public Vector3 Size { get; set; }
    public Vector3 From { get; set; }
    public Vector3? To { get; set; }

    /// <summary>For the way there and back.</summary>
    public float Seconds { get; set; }

    [JsonIgnore] public Vector3 Min => At - new Vector3(Size.X / 2, Size.Y, Size.Z / 2);
    [JsonIgnore] public Vector3 Max => At + new Vector3(Size.X / 2, 0, Size.Z / 2);
}

public sealed class Coin
{
    public Vector3 At { get; set; }
    public bool Taken { get; set; }
}

/// <summary>data/level.json</summary>
public sealed record LevelDef(Vector3 Start, float KillY, List<Box> Boxes, List<Vector3> Coins);

/// <summary>Hold the stick in this world direction (x, z), length 0..1.</summary>
public sealed record MoveInput(Vector2 Direction) : ICommand;

/// <summary>Press or release the jump button. Holding it jumps higher.</summary>
public sealed record JumpInput(bool Held) : ICommand;

public sealed record Jumped(Vector3 Position) : IGameEvent;
public sealed record Landed(Vector3 Position, float Speed) : IGameEvent;
public sealed record CoinCollected(int Coin) : IGameEvent;
public sealed record PlayerFell : IGameEvent;
public sealed record AllCoinsCollected : IGameEvent;

public sealed class __NAME__Rules : IGameRules<__NAME__State>
{
    /// <summary>How the player moves: speed, jump height... See the properties of CharacterTuning.</summary>
    public static readonly CharacterTuning Tuning = new();

    private const float CoinReach = 0.95f;

    public void Apply(__NAME__State state, ICommand command, SimContext ctx)
    {
        switch (command)
        {
            case MoveInput move:
                CharacterMotor.SetMove(state.Player, move.Direction);
                break;
            case JumpInput jump:
                CharacterMotor.SetJump(state.Player, jump.Held, Tuning);
                break;
        }
    }

    public void Step(__NAME__State state, SimContext ctx)
    {
        float seconds = (float)ctx.TickSeconds;
        var player = state.Player;
        state.Clock++;
        MoveBoxes(state, seconds);

        var before = player.Position;
        var step = CharacterMotor.Step(player, state.Boxes, Tuning, seconds);
        if (step.Jumped) ctx.Emit(new Jumped(before));
        if (step.Landed) ctx.Emit(new Landed(player.Position, step.LandingSpeed));

        if (player.Position.Y < state.KillY)
        {
            player.Position = state.Start;
            player.Velocity = Vector3.Zero;
            ctx.Emit(new PlayerFell());
        }

        var middle = player.Position + new Vector3(0, Tuning.Height / 2, 0);
        for (int i = 0; i < state.Coins.Count; i++)
        {
            var coin = state.Coins[i];
            if (coin.Taken || Vector3.Distance(coin.At, middle) > CoinReach) continue;
            coin.Taken = true;
            ctx.Emit(new CoinCollected(i));
            if (state.Finished) ctx.Emit(new AllCoinsCollected());
        }
    }

    private static void MoveBoxes(__NAME__State state, float seconds)
    {
        for (int i = 0; i < state.Boxes.Count; i++)
        {
            var box = state.Boxes[i];
            if (box.To is not { } to) continue;
            float t = state.Clock * seconds % box.Seconds / box.Seconds * 2;
            if (t > 1) t = 2 - t;
            var delta = Vector3.Lerp(box.From, to, t * t * (3 - 2 * t)) - box.At;
            box.At += delta;
            CharacterMotor.BoxMoved(state.Player, state.Boxes, i, delta, Tuning);
        }
    }
}

public sealed class __NAME__Module : GameModule<__NAME__State>
{
    public override string Name => "__LOWER__";

    public override SimConfig Config => new() { TicksPerSecond = 60 };

    public override IGameRules<__NAME__State> CreateRules(__NAME__State state) => new __NAME__Rules();

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<MoveInput>("move")
        .Command<JumpInput>("jump")
        .Event<Jumped>("jumped")
        .Event<Landed>("landed")
        .Event<CoinCollected>("coinCollected")
        .Event<PlayerFell>("playerFell")
        .Event<AllCoinsCollected>("allCoinsCollected");

    public override __NAME__State CreateState(JsonElement setup, IContentSource content)
    {
        var level = JsonSerializer.Deserialize<LevelDef>(content.ReadText("level.json"), Json)
            ?? throw new InvalidDataException("level.json is null.");
        foreach (var box in level.Boxes)
        {
            if (box.To != null && box.Seconds <= 0) throw new InvalidDataException($"level.json: the moving box at {box.At} needs seconds > 0.");
            box.From = box.At;
        }
        return new __NAME__State
        {
            Start = level.Start,
            KillY = level.KillY,
            Player = new CharacterBody { Position = level.Start },
            Boxes = level.Boxes,
            Coins = level.Coins.Select(at => new Coin { At = at }).ToList(),
        };
    }
}
