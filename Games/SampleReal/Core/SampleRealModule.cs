using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartEngine.Core;
using SmartEngine.Core.Spatial3D;

namespace SampleReal.Core;

/// <summary>What the traveller still has to do before leaving.</summary>
public enum Goal { ReadTimetable, BuyDrink, WaitForTrain, Board, Leave }

public sealed class StationState
{
    public long Clock { get; set; }
    public CharacterBody Player { get; set; } = new();

    /// <summary>Where the player looks: 0 = towards -Z (the sea), positive = to the left / up.</summary>
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public bool Running { get; set; }

    public bool TimetableRead { get; set; }
    public int Drinks { get; set; }

    /// <summary>Ticks since the train appeared, -1 before.</summary>
    public int TrainTicks { get; set; } = -1;

    /// <summary>Ticks until it appears, counted once everything else is done.</summary>
    public int TrainDelay { get; set; } = 5 * StationRules.TicksPerSecond;

    public bool Boarded { get; set; }

    /// <summary>Ticks since boarding.</summary>
    public int RideTicks { get; set; }

    public float TrainStop { get; set; }
    public List<Solid> Solids { get; set; } = new();
    public List<Target> Targets { get; set; } = new();

    [JsonIgnore] public bool TrainHere => TrainTicks >= StationRules.ArrivalTicks;

    /// <summary>0 = closed, 1 = open.</summary>
    [JsonIgnore] public float Doors => Boarded ? Math.Clamp(1 - RideTicks / 60f, 0, 1) : Math.Clamp((TrainTicks - StationRules.ArrivalTicks - 40) / 60f, 0, 1);

    [JsonIgnore] public Goal Goal => Boarded ? Goal.Leave : !TimetableRead ? Goal.ReadTimetable : Drinks == 0 ? Goal.BuyDrink
        : Doors < 1 ? Goal.WaitForTrain : Goal.Board;

    /// <summary>Middle of the train on the track, that many ticks from now (-1..0 between two ticks).</summary>
    public float TrainX(float offset = 0)
    {
        if (Boarded)
        {
            float gone = MathF.Max(0, RideTicks + offset - StationRules.DepartureTicks) / StationRules.TicksPerSecond;
            float faster = MathF.Min(gone, 18);
            return TrainStop + 0.5f * StationRules.Starting * faster * faster + StationRules.Starting * faster * (gone - faster);
        }
        float ticks = TrainTicks + offset;
        float left = MathF.Max(0, StationRules.ArrivalTicks - ticks) / StationRules.TicksPerSecond;
        return TrainStop - 0.5f * StationRules.Braking * left * left;
    }
}

/// <summary>A box that stops the player. Models are built from the same file.</summary>
public sealed record Solid(string Kind, Vector3 Min, Vector3 Max) : IBox;

/// <summary>Something to use when looked at from close by.</summary>
public sealed record Target(string Id, Vector3 At, float Reach);

/// <summary>data/station.json</summary>
public sealed record StationDef(Vector3 Start, float StartYaw, float TrainStop, List<Solid> Solids, List<Target> Targets);

/// <summary>Scenario setup: another place to start from, and how far the visit has come.</summary>
public sealed record StationSetup(Vector3? At = null, float? Yaw = null, float Pitch = 0, bool Done = false, int Train = -1);

public sealed record WalkInput(Vector2 Direction, bool Run = false) : ICommand;
public sealed record LookInput(float Yaw, float Pitch) : ICommand;
public sealed record Use : ICommand;

public sealed record TimetableRead : IGameEvent;
public sealed record DrinkBought(int Total) : IGameEvent;
public sealed record TrainAppeared : IGameEvent;
public sealed record TrainStopped : IGameEvent;
public sealed record Boarded : IGameEvent;

public sealed class StationRules : IGameRules<StationState>
{
    public const int TicksPerSecond = 60, ArrivalTicks = 20 * TicksPerSecond;
    public const int DepartureTicks = 2 * TicksPerSecond;
    public const float Braking = 0.9f, Starting = 0.55f; // metres per second, per second

    public static readonly CharacterTuning Walking = new()
    {
        Radius = 0.26f, Height = 1.7f, RunSpeed = 1.75f, GroundAcceleration = 14, TurnRate = 100, StepHeight = 0.3f, MaxSlope = 40,
        RiseGravity = 9.8f, FallGravity = 9.8f,
    };

    private static readonly CharacterTuning Hurrying = Walking with { RunSpeed = 3.9f };

    public void Apply(StationState state, ICommand command, SimContext ctx)
    {
        switch (command)
        {
            case WalkInput walk:
                CharacterMotor.SetMove(state.Player, walk.Direction);
                state.Running = walk.Run;
                break;
            case LookInput look when float.IsFinite(look.Yaw) && float.IsFinite(look.Pitch):
                state.Yaw = MathF.IEEERemainder(look.Yaw, MathF.Tau);
                state.Pitch = Math.Clamp(look.Pitch, -1.5f, 1.5f);
                break;
            case Use:
                UseTarget(state, ctx);
                break;
        }
    }

    public void Step(StationState state, SimContext ctx)
    {
        state.Clock++;
        CharacterMotor.Step(state.Player, state.Solids, state.Running ? Hurrying : Walking, (float)ctx.TickSeconds, controlled: !state.Boarded, terrain: Ground.Instance);
        if (state.Boarded) state.RideTicks++;
        else if (state.TrainTicks >= 0)
        {
            if (++state.TrainTicks == ArrivalTicks) ctx.Emit(new TrainStopped());
        }
        else if (state.TimetableRead && state.Drinks > 0 && --state.TrainDelay <= 0)
        {
            state.TrainTicks = 0;
            ctx.Emit(new TrainAppeared());
        }
    }

    /// <summary>What Use would act on now, or null.</summary>
    public static Target? Focus(StationState state)
    {
        if (state.Boarded) return null;
        var eyes = state.Player.Position + new Vector3(0, 1.58f, 0);
        var view = Vector3.Transform(-Vector3.UnitZ, Matrix4x4.CreateRotationX(state.Pitch) * Matrix4x4.CreateRotationY(state.Yaw));
        Target? best = null;
        float bestDot = 0.86f;
        foreach (var target in state.Targets)
        {
            if (target.Id == "door" && state.Doors < 1) continue;
            var way = target.At - eyes;
            float distance = way.Length(), dot = Vector3.Dot(way / distance, view);
            if (distance > target.Reach || dot <= bestDot) continue;
            (best, bestDot) = (target, dot);
        }
        return best;
    }

    private static void UseTarget(StationState state, SimContext ctx)
    {
        switch (Focus(state)?.Id)
        {
            case "timetable" when !state.TimetableRead:
                state.TimetableRead = true;
                ctx.Emit(new TimetableRead());
                break;
            case "vending" when state.Drinks < 3:
                state.Drinks++;
                ctx.Emit(new DrinkBought(state.Drinks));
                break;
            case "door":
                state.Boarded = true;
                ctx.Emit(new Boarded());
                break;
        }
    }
}

/// <summary>A quiet summer morning at a station by the sea: look around, buy a drink, take the train.</summary>
public sealed class SampleRealModule : GameModule<StationState>
{
    public override string Name => "samplereal";

    public override SimConfig Config => new() { TicksPerSecond = StationRules.TicksPerSecond };

    public override IGameRules<StationState> CreateRules(StationState state) => new StationRules();

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<WalkInput>("walk")
        .Command<LookInput>("look")
        .Command<Use>("use")
        .Event<TimetableRead>("timetableRead")
        .Event<DrinkBought>("drinkBought")
        .Event<TrainAppeared>("trainAppeared")
        .Event<TrainStopped>("trainStopped")
        .Event<Boarded>("boarded");

    public override StationState CreateState(JsonElement setup, IContentSource content)
    {
        var def = JsonSerializer.Deserialize<StationDef>(content.ReadText("station.json"), Json) ?? throw new InvalidDataException("station.json is null.");
        var start = setup.Deserialize<StationSetup>(Json) ?? new StationSetup();
        return new StationState
        {
            Player = new CharacterBody { Position = start.At ?? def.Start },
            Yaw = start.Yaw ?? def.StartYaw,
            Pitch = start.Pitch,
            TimetableRead = start.Done,
            Drinks = start.Done ? 1 : 0,
            TrainTicks = start.Train,
            TrainStop = def.TrainStop,
            Solids = def.Solids,
            Targets = def.Targets,
        };
    }
}
