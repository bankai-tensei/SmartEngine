using System.Numerics;
using Sample3D.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace Sample3D.Tests;

public class LevelTests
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

    /// <summary>With SAMPLE3D_RECORD=&lt;file&gt; the run is also written there as a scenario. Needed after changing the
    /// level or the tuning: Runs_ClearScenario fails then.</summary>
    [Fact]
    public void Garden_CanBeCleared()
    {
        var sim = GameData.Garden();
        sim.Sources.Add(new GardenBot());
        var events = SimTest.CollectEvents(sim, () =>
        {
            while (sim.State.Phase == Phase.Playing && sim.Tick < 60 * 90) sim.StepOnce();
            sim.RunTicks(45); // let the goal show
        });
        var p = sim.State.Player;
        Assert.True(sim.State.Phase == Phase.Cleared,
            $"stuck at {p.Position} (tick {sim.Tick}, health {p.Health}); events: {string.Join(", ", events.TakeLast(8))}");
        Assert.Equal(Tuning.MaxHealth, p.Health);

        if (Environment.GetEnvironmentVariable("SAMPLE3D_RECORD") is { Length: > 0 } file)
        {
            var scenario = GameData.Scenario("default");
            scenario.Ticks = sim.Tick;
            scenario.Commands = sim.Log.Entries.Select(e => new ScenarioCommand(e.Tick, e.Command)).ToList();
            File.WriteAllText(file, scenario.ToJson(GameData.Module.JsonIndented) + "\n");
        }
    }

    [Fact]
    public void ClearScenario_ReachesTheGoal()
    {
        var sim = SimTest.Run(GameData.Module, GameData.Scenario("clear"), GameData.Content);
        Assert.True(sim.State.Phase == Phase.Cleared, "record it again: see Garden_CanBeCleared");
    }

    [Fact]
    public void StompScenario_DefeatsAnEnemy() =>
        Assert.Contains(SimTest.Run(GameData.Module, GameData.Scenario("stomp"), GameData.Content).State.Enemies, e => e.Defeated);

    /// <summary>Nothing may start inside a piece, and nobody may walk or respawn on air.</summary>
    [Fact]
    public void Garden_IsWellFormed()
    {
        var state = GameData.Garden().State;
        bool Inside(Vector3 p) => state.Solids.Any(s =>
            p.X > s.Min.X && p.X < s.Max.X && p.Y > s.Min.Y && p.Y < s.Max.Y && p.Z > s.Min.Z && p.Z < s.Max.Z);
        bool OnTop(Vector3 p) => state.Solids.Any(s =>
            MathF.Abs(p.Y - s.Max.Y) < 0.01f && p.X > s.Min.X && p.X < s.Max.X && p.Z > s.Min.Z && p.Z < s.Max.Z);

        Assert.All(state.Coins, c => Assert.False(Inside(c.Position), $"coin at {c.Position}"));
        Assert.All(state.Enemies.SelectMany(e => new[] { e.From, e.To }).Concat(state.Checkpoints).Append(state.Start).Append(state.Goal), p =>
        {
            Assert.True(OnTop(p), $"{p} is not on a piece");
            Assert.False(Inside(p + new Vector3(0, 0.5f, 0)), $"{p} is inside a piece");
        });
    }
}
