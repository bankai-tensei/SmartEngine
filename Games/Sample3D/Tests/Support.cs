using System.Numerics;
using System.Text.Json;
using Sample3D.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace Sample3D.Tests;

internal static class GameData
{
    public static readonly Sample3DModule Module = new();

    public static string Directory => Path.Combine(AppContext.BaseDirectory, "data");

    public static IContentSource Content => new DirectoryContentSource(Directory);

    public static Scenario Scenario(string name) => SimTest.LoadScenario(Module, Path.Combine(Directory, "scenarios", name + ".json"));

    public static Simulation<Sample3DState> Garden(Vector3? start = null) => Create(Content, new Sample3DSetup("garden", start));

    /// <summary>A level written in the test, using the real pieces.</summary>
    public static Simulation<Sample3DState> Level(LevelDef level) => Create(new OneLevel(level), new Sample3DSetup("test"));

    private static Simulation<Sample3DState> Create(IContentSource content, Sample3DSetup setup) =>
        Module.CreateSimulation(new Scenario { Game = Module.Name, Seed = 1, Setup = JsonSerializer.SerializeToElement(setup, Module.Json) }, content);

    private sealed class OneLevel(LevelDef level) : IContentSource
    {
        public bool Exists(string path) => path == "levels/test.json" || Content.Exists(path);

        public string ReadText(string path) =>
            path == "levels/test.json" ? JsonSerializer.Serialize(level, Module.Json) : Content.ReadText(path);
    }
}

/// <summary>Plays the garden level from start to goal by following a route, using only commands like a player.
/// Proves the level can be finished and records the "clear" scenario.</summary>
internal sealed class GardenBot : ICommandSource<Sample3DState>
{
    private enum Kind { Walk, Jump, WaitForLift, WaitForEnemy }

    private readonly record struct Leg(Kind Kind, float X, float Z, float Value = 0);

    private static readonly Leg[] Route =
    [
        new(Kind.Walk, 0, -3.9f),
        new(Kind.Jump, 0, -7.7f),
        new(Kind.WaitForEnemy, 0, 0),
        new(Kind.Walk, 0, -11),
        new(Kind.Walk, 3.6f, -10.9f),
        new(Kind.Walk, 4.5f, -10),
        new(Kind.Walk, 10.8f, -10),
        new(Kind.Walk, 10.8f, -11.2f),
        new(Kind.WaitForLift, 0, 0, 0.75f),
        new(Kind.Jump, 10.8f, -14),
        new(Kind.WaitForLift, 0, 0, 3.5f),
        new(Kind.Jump, 10.8f, -16.9f),
        new(Kind.WaitForEnemy, 1, 0),
        new(Kind.Walk, 10.8f, -20.4f),
        new(Kind.Walk, 8.4f, -19.8f),
        new(Kind.Jump, 5, -19.6f),
        new(Kind.Jump, 1.2f, -20.6f),
        new(Kind.Jump, -3.6f, -21.6f),   // onto the mushroom, which throws the player up
        new(Kind.Walk, -3.6f, -25.2f),
        new(Kind.WaitForEnemy, 2, 0),
        new(Kind.Walk, -3.6f, -31),
    ];

    private int _leg;
    private bool _jumped, _held;
    private Vector2 _direction;

    public void Poll(Sample3DState state, long tick, CommandSink sink)
    {
        var p = state.Player;
        if (_leg >= Route.Length || state.Phase != Phase.Playing)
        {
            Steer(Vector2.Zero, sink);
            return;
        }
        var leg = Route[_leg];
        var to = new Vector2(leg.X - p.Position.X, leg.Z - p.Position.Z);
        switch (leg.Kind)
        {
            case Kind.Walk:
                if (to.Length() < 0.3f && p.OnGround) Next();
                else Steer(to, sink);
                break;
            case Kind.Jump:
                if (!_jumped)
                {
                    Steer(to, sink);
                    Jump(true, sink);
                    _jumped = true;
                }
                else
                {
                    Steer(to.Length() < 0.3f ? Vector2.Zero : to, sink);
                    // The mushroom never counts as ground: leave this leg once it threw the player up.
                    bool bounced = p.Velocity.Y > Tuning.Body.JumpSpeed + 1;
                    if ((p.OnGround && p.CoyoteTicks < Tuning.Body.CoyoteTicks) || (p.OnGround && to.Length() < 1.2f) || bounced)
                    {
                        Jump(false, sink);
                        Next();
                    }
                }
                break;
            case Kind.WaitForLift:
            {
                Steer(Vector2.Zero, sink);
                var lift = state.Solids.First(s => s.To != null);
                bool rising = state.Clock % lift.PeriodTicks < lift.PeriodTicks / 2;
                if (leg.Value < 2 ? lift.Position.Y < leg.Value && rising : lift.Position.Y > leg.Value) Next();
                break;
            }
            case Kind.WaitForEnemy:
            {
                Steer(Vector2.Zero, sink);
                var e = state.Enemies[(int)leg.X];
                var ahead = (e.Returning ? e.From : e.To) - e.Position;
                float aside = e.Position.X - p.Position.X;
                // Go when it has passed and is walking away.
                if (e.Defeated || (MathF.Abs(aside) > 0.9f && MathF.Sign(ahead.X) == MathF.Sign(aside))) Next();
                break;
            }
        }
    }

    private void Next()
    {
        _leg++;
        _jumped = false;
    }

    /// <summary>Holds one of 16 directions, like a player would, so few commands are needed.</summary>
    private void Steer(Vector2 to, CommandSink sink)
    {
        var d = Vector2.Zero;
        if (to.Length() > 0.05f)
        {
            float a = MathF.Round(MathF.Atan2(to.Y, to.X) / (MathF.Tau / 16)) * (MathF.Tau / 16);
            d = new Vector2(MathF.Round(MathF.Cos(a), 3), MathF.Round(MathF.Sin(a), 3));
        }
        if (d == _direction) return;
        _direction = d;
        sink.Submit(new MoveInput(d));
    }

    private void Jump(bool held, CommandSink sink)
    {
        if (held == _held) return;
        _held = held;
        sink.Submit(new JumpInput(held));
    }
}
