using System.Numerics;
using SampleReal.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace SampleReal.Tests;

internal static class GameData
{
    public static readonly SampleRealModule Module = new();
    public static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "data");
    public static readonly IContentSource Content = new DirectoryContentSource(Directory);

    public static Scenario Scenario(string name) => SimTest.LoadScenario(Module, Path.Combine(Directory, "scenarios", name + ".json"));

    public static Simulation<StationState> Station() => Module.CreateSimulation(Scenario("default"), Content);
}

/// <summary>Walks through the visit the way a player does: only by commands.</summary>
internal sealed class Visitor(Simulation<StationState> sim)
{
    public StationState State => sim.State;

    public void WalkTo(float x, float z, bool run = false)
    {
        var goal = new Vector2(x, z);
        for (int i = 0; i < 60 * 40; i++)
        {
            var p = State.Player.Position;
            var way = goal - new Vector2(p.X, p.Z);
            if (way.Length() < 0.12f) break;
            if (i % 4 == 0)
            {
                Turn(MathF.Atan2(-way.X, -way.Y), 0);
                sim.Submit(new WalkInput(Vector2.Normalize(way), run));
            }
            sim.StepOnce();
        }
        sim.Submit(new WalkInput(Vector2.Zero));
        sim.RunTicks(15);
        var end = State.Player.Position;
        Assert.True((goal - new Vector2(end.X, end.Z)).Length() < 0.6f, $"stuck at {end} on the way to {goal}");
    }

    public void LookAt(string target)
    {
        var way = State.Targets.Single(t => t.Id == target).At - (State.Player.Position + new Vector3(0, 1.58f, 0));
        for (int i = 0; i < 25; i++)
        {
            Turn(MathF.Atan2(-way.X, -way.Z), MathF.Atan2(way.Y, new Vector2(way.X, way.Z).Length()));
            sim.StepOnce();
        }
    }

    public void LookTo(float yaw)
    {
        for (int i = 0; i < 40; i++)
        {
            Turn(yaw, 0);
            sim.StepOnce();
        }
    }

    public void Use()
    {
        sim.Submit(new Use());
        sim.StepOnce();
    }

    public void Wait(int ticks) => sim.RunTicks(ticks);

    /// <summary>Heads turn at a human speed.</summary>
    private void Turn(float yaw, float pitch) => sim.Submit(new LookInput(
        CharacterMotorTurn(State.Yaw, yaw, 0.18f), State.Pitch + Math.Clamp(pitch - State.Pitch, -0.08f, 0.08f)));

    private static float CharacterMotorTurn(float from, float to, float max) => SmartEngine.Core.Spatial3D.CharacterMotor.TurnTowards(from, to, max);
}
