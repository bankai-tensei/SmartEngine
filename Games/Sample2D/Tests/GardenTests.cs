using System.Numerics;
using Sample2D.Core;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;
using SmartEngine.TestKit;

namespace Sample2D.Tests;

public class GardenTests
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

    /// <summary>With SAMPLE2D_RECORD=&lt;file&gt; the run is also written there as a scenario. Needed after changing the garden or
    /// its numbers: ClearScenario_SavesTheGarden fails then.</summary>
    [Fact]
    public void Garden_CanBeSaved()
    {
        var sim = GameData.Garden();
        sim.Sources.Add(new Gardener());
        while (sim.State.Phase == Phase.Playing && sim.Tick < 30 * 240) sim.StepOnce();
        sim.RunTicks(75); // let the ending show
        var s = sim.State;
        Assert.True(s.Phase == Phase.Saved, $"{s.Phase} in wave {s.Wave} at tick {sim.Tick}: light {s.Light}, stardust {s.Stardust}, " +
            $"flowers {s.Flowers.Count}, shades {string.Join(", ", s.Shades.Select(b => $"{b.Type} {b.Health} at {b.Position}"))}");

        if (Environment.GetEnvironmentVariable("SAMPLE2D_RECORD") is { Length: > 0 } file)
        {
            var scenario = GameData.Scenario("default");
            scenario.Ticks = sim.Tick;
            scenario.Commands = [.. sim.Log.Entries.Select(e => new ScenarioCommand(e.Tick, e.Command))];
            File.WriteAllText(file, scenario.ToJson(GameData.Module.JsonIndented) + "\n");
        }
    }

    [Fact]
    public void ClearScenario_SavesTheGarden() =>
        Assert.True(SimTest.Run(GameData.Module, GameData.Scenario("clear"), GameData.Content).State.Phase == Phase.Saved, "record it again: see Garden_CanBeSaved");

    [Fact]
    public void WithoutFlowers_TheLightIsLost()
    {
        var sim = GameData.Garden();
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(30 * 120));
        Assert.Equal(Phase.Lost, sim.State.Phase);
        Assert.Single(events.OfType<GardenLost>());
    }

    [Fact]
    public void AFlowerInTheWay_IsWalkedAround()
    {
        var sim = GameData.Garden();
        float before = Length(sim.State);
        foreach (int y in new[] { 2, 3, 4, 5 }) sim.Submit(new Plant("daisy", new Cell(8, y)));
        sim.StepOnce();
        Assert.Equal(4, sim.State.Flowers.Count);
        Assert.True(Length(sim.State) > before + 0.5f, $"{before} -> {Length(sim.State)}");
        Assert.DoesNotContain(sim.State.Route, p => sim.State.FlowerAt(sim.State.Map.WorldToCell(p)) != null);

        static float Length(GardenState s) => GardenRules.WayLeft(new Shade { Position = s.Map.CellCenter(s.Rift), Path = s.Route });
    }

    [Fact]
    public void TheWay_CannotBeClosed()
    {
        var sim = GameData.Garden();
        sim.State.Stardust = 1000;
        var events = SimTest.CollectEvents(sim, () =>
        {
            for (int y = 1; y <= 7; y++) sim.Submit(new Plant("daisy", new Cell(8, y)));
            sim.StepOnce();
        });
        Assert.Equal(6, sim.State.Flowers.Count);
        Assert.Equal(Refusal.WouldCloseTheWay, Assert.Single(events.OfType<PlantRefused>()).Why);
        Assert.Equal(1000 - 6 * 40, sim.State.Stardust); // a refused flower costs nothing
    }

    [Theory]
    [InlineData(0, 4, Refusal.NotGrass)]  // rift
    [InlineData(4, 3, Refusal.NotGrass)]  // pond
    [InlineData(40, 3, Refusal.NotGrass)] // outside
    public void SomePlaces_AreNotForFlowers(int x, int y, Refusal why)
    {
        var sim = GameData.Garden();
        sim.Submit(new Plant("daisy", new Cell(x, y)));
        var events = SimTest.CollectEvents(sim, sim.StepOnce);
        Assert.Equal(why, Assert.IsType<PlantRefused>(Assert.Single(events)).Why);
    }

    [Fact]
    public void DiggingUp_GivesBackPart_AndOpensTheWay()
    {
        var sim = GameData.Garden();
        var route = sim.State.Route.ToList();
        sim.Submit(new Plant("sunflower", new Cell(8, 4)));
        sim.Submit(new DigUp(new Cell(8, 4)));
        sim.StepOnce();
        Assert.Empty(sim.State.Flowers);
        Assert.Equal(320 - 110 + 77, sim.State.Stardust);
        Assert.Equal(route, sim.State.Route);
    }

    [Fact]
    public void Bluebell_SlowsWhatItHits_ForAWhile()
    {
        var sim = GameData.Garden();
        var shade = new Shade { Id = 900, Type = "cloak", Health = 20, Position = new Vector2(6.5f, 4.5f), Path = [new Vector2(15.5f, 4.5f)] };
        sim.State.Shades.Add(shade);
        sim.Submit(new Plant("bluebell", new Cell(7, 3)));
        while (shade.Slow == 1 && sim.Tick < 60) sim.StepOnce();
        Assert.Equal(0.45f, shade.Slow);
        sim.Submit(new DigUp(new Cell(7, 3)));
        sim.RunTicks(60);
        Assert.Equal(1, shade.Slow);
    }

    [Fact]
    public void CallWave_EndsThePeace()
    {
        var sim = GameData.Garden();
        sim.Submit(new CallWave());
        var events = SimTest.CollectEvents(sim, sim.StepOnce);
        Assert.Equal(1, Assert.Single(events.OfType<WaveStarted>()).Number);
        Assert.Single(sim.State.Shades);
    }
}
