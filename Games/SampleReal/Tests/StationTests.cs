using System.Numerics;
using SampleReal.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace SampleReal.Tests;

public class StationTests
{
    public static TheoryData<string> Scenarios => new(Directory.GetFiles(Path.Combine(GameData.Directory, "scenarios"), "*.json")
        .Select(f => Path.GetFileNameWithoutExtension(f)!).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void EveryScenario_IsDeterministic_SavesAndReplays(string name)
    {
        var scenario = GameData.Scenario(name);
        SimTest.AssertDeterministic(GameData.Module, scenario, GameData.Content);
        SimTest.AssertSaveLoadTransparent(GameData.Module, scenario, GameData.Content, scenario.Ticks / 2);
        SimTest.AssertReplayMatches(GameData.Module, scenario, GameData.Content);
    }

    /// <summary>The whole visit. With SAMPLEREAL_RECORD=&lt;file&gt; it is also written there as a scenario (visit.json);
    /// needed after moving things in station.json.</summary>
    [Fact]
    public void Visit_FromTheRoadToTheTrain()
    {
        var sim = GameData.Station();
        var visitor = new Visitor(sim);
        var events = SimTest.CollectEvents(sim, () =>
        {
            visitor.WalkTo(-7.8f, 10.6f);
            visitor.WalkTo(-7.8f, 7f); // up the steps, into the waiting room
            Assert.Equal(1, sim.State.Player.Position.Y, 2);
            visitor.WalkTo(-7.8f, 3.2f); // out to the platform
            Assert.Equal(Goal.ReadTimetable, sim.State.Goal);
            visitor.WalkTo(-9.2f, 2.8f);
            visitor.LookAt("timetable");
            visitor.Use();
            Assert.Equal(Goal.BuyDrink, sim.State.Goal);
            visitor.WalkTo(-2.8f, 2f);
            visitor.LookAt("vending");
            visitor.Use();
            Assert.Equal(Goal.WaitForTrain, sim.State.Goal);
            visitor.WalkTo(6.85f, 2.2f);
            visitor.LookTo(MathF.PI / 2); // where it comes from
            for (int i = 0; i < 60 * 60 && sim.State.Goal != Goal.Board; i++) sim.StepOnce();
            visitor.LookAt("door");
            visitor.Use();
            visitor.Wait(60 * 12);
        });
        Assert.True(sim.State.Boarded, $"at {sim.State.Player.Position}; {string.Join(", ", events)}");
        Assert.True(sim.State.TrainX() > sim.State.TrainStop + 10);
        if (Environment.GetEnvironmentVariable("SAMPLEREAL_RECORD") is { Length: > 0 } file)
        {
            var scenario = GameData.Scenario("default");
            scenario.Ticks = sim.Tick;
            scenario.Commands = sim.Log.Entries.Select(e => new ScenarioCommand(e.Tick, e.Command)).ToList();
            File.WriteAllText(file, scenario.ToJson(GameData.Module.JsonIndented) + "\n");
        }
    }

    [Fact]
    public void Beach_IsReachedByTheRampAndTheCrossing_ButTheSeaIsNot()
    {
        var sim = GameData.Station();
        var visitor = new Visitor(sim);
        sim.State.Player.Position = new Vector3(20, 1, 2);
        visitor.WalkTo(41.5f, 2, run: true);
        visitor.WalkTo(42, -5, run: true);
        visitor.WalkTo(42, -15, run: true);
        Assert.InRange(sim.State.Player.Position.Y, Ground.SeaLevel, 0);
    }

    /// <summary>Nobody falls off the platform, and nobody climbs onto it from the track.</summary>
    [Theory]
    [InlineData(1, 1, -1)]
    [InlineData(-0.1f, -1.5f, 1)]
    public void PlatformEdge_StopsFromBothSides(float y, float z, int way)
    {
        var sim = GameData.Station();
        sim.State.Player.Position = new Vector3(12, y, z);
        sim.Submit(new WalkInput(new Vector2(0, way), Run: true));
        sim.RunTicks(180);
        Assert.Equal(z > 0, sim.State.Player.Position.Z > 0);
        Assert.Equal(y, sim.State.Player.Position.Y, 1);
    }

    [Fact]
    public void Train_BrakesToAStandstill_AndNeverJumps()
    {
        var state = new StationState { TrainTicks = 0, TrainStop = 1.5f };
        float before = state.TrainX(), speed = float.MaxValue;
        while (state.TrainTicks < StationRules.ArrivalTicks)
        {
            state.TrainTicks++;
            float now = state.TrainX();
            Assert.True(now >= before && now - before <= speed + 1e-3f);
            (speed, before) = (now - before, now);
        }
        Assert.Equal(1.5f, before, 4);
        state.Boarded = true;
        Assert.Equal(1.5f, state.TrainX(), 4);
    }
}
