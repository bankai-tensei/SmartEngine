using System.Numerics;
using System.Text.Json;
using SmartEngine.Core;
using SmartEngine.Core.Spatial3D;

namespace SampleAnime.Core;

/// <summary>A tree or rock: a model with a box around what stops the traveller.</summary>
public sealed record Thing(string Model, Vector3 At, float Size, float Turn);

/// <summary>data/meadow.json. The heights come from <see cref="Hills"/>.</summary>
public sealed record MeadowDef(Vector3 Start, List<Thing> Trees, List<Thing> Rocks);

public sealed record Solid(Vector3 Min, Vector3 Max) : IBox;

public sealed class MeadowState
{
    public long Clock { get; set; }
    public CharacterBody Player { get; set; } = new();
    public Vector3 Start { get; set; }
    public List<Solid> Solids { get; set; } = new();

    /// <summary>Where the sun stands, in degrees (0 = towards -Z, 90 = towards +X). Only for the view.</summary>
    public float Sun { get; set; }

    /// <summary>How far away the camera is, in metres. Only for the view.</summary>
    public float Camera { get; set; }
}

/// <summary>Scenario setup: another place, direction (degrees), sun or camera, to look at her and at the shading.</summary>
public sealed record MeadowSetup(Vector3? At = null, float Facing = 0, float Sun = 60, float Camera = 4.2f);

public sealed record MoveInput(Vector2 Direction) : ICommand;
public sealed record JumpInput(bool Held) : ICommand;

/// <summary>What she shows when asked. The view turns it into a gesture and a face.</summary>
public enum Emote { Wave, Talk, Cheer, Laugh, Bow, Think, Surprise, Sad, Angry }

public sealed record EmoteInput(Emote Emote) : ICommand;

public sealed record Emoted(Emote Emote) : IGameEvent;
public sealed record Jumped(Vector3 Position) : IGameEvent;
public sealed record Landed(Vector3 Position, float Speed) : IGameEvent;

/// <summary>Fell off the cliff and stands at the start again.</summary>
public sealed record Returned : IGameEvent;

public sealed class MeadowRules : IGameRules<MeadowState>
{
    public static readonly CharacterTuning Body = new()
    {
        Radius = 0.25f, Height = 1.7f, RunSpeed = 4.2f, GroundAcceleration = 32, TurnRate = 11, JumpSpeed = 6.2f, JumpCutSpeed = 3,
        RiseGravity = 14, FallGravity = 17, StepHeight = 0.25f, MaxSlope = 42,
    };

    /// <summary>Slower than this counts as standing: only then she has her hands free.</summary>
    private const float StandingSpeed = 0.5f;

    public void Apply(MeadowState state, ICommand command, SimContext ctx)
    {
        switch (command)
        {
            case MoveInput move:
                CharacterMotor.SetMove(state.Player, move.Direction);
                break;
            case JumpInput jump:
                CharacterMotor.SetJump(state.Player, jump.Held, Body);
                break;
            case EmoteInput emote when state.Player.OnGround && new Vector2(state.Player.Velocity.X, state.Player.Velocity.Z).Length() < StandingSpeed:
                ctx.Emit(new Emoted(emote.Emote));
                break;
        }
    }

    public void Step(MeadowState state, SimContext ctx)
    {
        state.Clock++;
        var step = CharacterMotor.Step(state.Player, state.Solids, Body, (float)ctx.TickSeconds, terrain: Hills.Instance);
        if (step.Jumped) ctx.Emit(new Jumped(state.Player.Position));
        if (step.Landed) ctx.Emit(new Landed(state.Player.Position, step.LandingSpeed));
        if (state.Player.Position.Y > Hills.SeaLevel + 6) return;
        state.Player.Position = state.Start;
        state.Player.Velocity = Vector3.Zero;
        ctx.Emit(new Returned());
    }
}

public sealed class SampleAnimeModule : GameModule<MeadowState>
{
    public override string Name => "sampleanime";

    public override SimConfig Config => new() { TicksPerSecond = 60 };

    public override IGameRules<MeadowState> CreateRules(MeadowState state) => new MeadowRules();

    protected override void RegisterTypes(TypeRegistry types) => types
        .Command<MoveInput>("move")
        .Command<JumpInput>("jump")
        .Command<EmoteInput>("emote")
        .Event<Emoted>("emoted")
        .Event<Jumped>("jumped")
        .Event<Landed>("landed")
        .Event<Returned>("returned");

    public MeadowDef LoadMeadow(IContentSource content) =>
        JsonSerializer.Deserialize<MeadowDef>(content.ReadText("meadow.json"), Json) ?? throw new InvalidDataException("meadow.json is null.");

    public override MeadowState CreateState(JsonElement setup, IContentSource content)
    {
        var def = LoadMeadow(content);
        var options = setup.Deserialize<MeadowSetup>(Json) ?? new MeadowSetup();
        var start = Hills.Instance.OnGround(options.At ?? def.Start);
        Solid Around(Thing thing, float half, float height)
        {
            var foot = Hills.Instance.OnGround(thing.At);
            return new Solid(foot - new Vector3(half, 1, half) * thing.Size, foot + new Vector3(half, height, half) * thing.Size);
        }
        return new MeadowState
        {
            Start = start,
            Sun = options.Sun,
            Camera = options.Camera,
            Player = new CharacterBody { Position = start, Facing = options.Facing * MathF.PI / 180, Ground = CharacterBody.Terrain },
            Solids = def.Trees.Select(t => Around(t, 0.28f, 5)).Concat(def.Rocks.Select(r => Around(r, 0.72f, 0.55f))).ToList(),
        };
    }
}

/// <summary>A hill above the sea. Towards -Z it breaks off; behind it the land rises.</summary>
public sealed class Hills : ITerrain
{
    public const float SeaLevel = -24;

    public static readonly Hills Instance = new();

    public Vector3 OnGround(Vector3 at) => at with { Y = Height(at.X, at.Z) };

    /// <summary>z of the edge of the cliff.</summary>
    public static float Edge(float x) => -33 + 7 * Noise(x * 0.028f, 3) + 0.0016f * x * x * (x < 0 ? 0.7f : 1);

    /// <summary>0 = on the path, in metres beside it.</summary>
    public static float FromPath(float x, float z) => MathF.Abs(x - (2.2f * MathF.Sin(z * 0.13f + 0.4f) + 1.1f * MathF.Sin(z * 0.31f) - 1.9f)) / 1.15f;

    public float Height(float x, float z)
    {
        float inland = z - Edge(x);
        float land = 1.1f * Noise(x * 0.045f, z * 0.045f) + 0.12f * Noise(x * 0.3f, z * 0.3f) + 0.6f;
        land += Smooth(26, 130, z) * (22 + 14 * Noise(x * 0.012f, z * 0.012f)) + Smooth(120, 480, z) * 130 * (0.8f + 0.5f * Noise(x * 0.004f + 7, z * 0.004f));
        land *= 1 - 0.75f * Smooth(9, 2, MathF.Sqrt(x * x + z * z)); // level where the traveller stands
        float shore = SeaLevel - 7 + 6.5f * Smooth(-40, 0, inland);
        float height = Lerp(shore, land, Smooth(-3.2f, 0.8f, inland + 0.9f * Noise(x * 0.25f, z * 0.25f)));
        return z < -120 ? MathF.Max(height, Pillars(x, z)) : height;
    }

    /// <summary>Steep green islands in the sea.</summary>
    private static float Pillars(float x, float z)
    {
        float height = SeaLevel - 12;
        foreach (var (cx, cz, wide, high) in new[] { (-150f, -330f, 46f, 92f), (-230f, -420f, 70f, 140f), (-80f, -520f, 60f, 74f), (130f, -460f, 78f, 150f), (235f, -380f, 50f, 88f), (40f, -760f, 120f, 120f), (330f, -640f, 130f, 230f), (-420f, -700f, 160f, 260f), (-60f, -1150f, 260f, 300f) })
        {
            float dx = (x - cx) / wide, dz = (z - cz) / wide, far = MathF.Sqrt(dx * dx + dz * dz) * (1 + 0.28f * Noise(x * 0.022f, z * 0.022f));
            height = MathF.Max(height, SeaLevel - 12 + high * Smooth(1.15f, 0.42f, far) * (0.86f + 0.42f * Noise(x * 0.011f + 9, z * 0.011f)));
        }
        return height;
    }

    public static float Smooth(float from, float to, float v)
    {
        float t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    /// <summary>Four octaves of value noise, about -1..1.</summary>
    public static float Noise(float x, float y)
    {
        float sum = 0, amp = 0.55f;
        for (int i = 0; i < 4; i++, amp *= 0.5f, x = x * 2.03f + 17.1f, y = y * 2.03f + 9.7f)
        {
            float fx = MathF.Floor(x), fy = MathF.Floor(y), u = x - fx, v = y - fy;
            int ix = (int)fx, iy = (int)fy;
            u = u * u * (3 - 2 * u);
            v = v * v * (3 - 2 * v);
            sum += amp * (Lerp(Lerp(Hash(ix, iy), Hash(ix + 1, iy), u), Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), u), v) * 2 - 1);
        }
        return sum;
    }

    private static float Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) / 4294967295f;
        }
    }
}
