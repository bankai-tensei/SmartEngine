using System.Numerics;
using SmartEngine.Core;
using SmartEngine.TestKit;
using __NAME__.Core;

namespace __NAME__.Tests;

public class __NAME__Tests
{
    private static readonly __NAME__Module Module = new();

    private static IContentSource Data => new DirectoryContentSource(Path.Combine(AppContext.BaseDirectory, "data"));

    private static Scenario Load(string name) => Scenario.Parse(Data.ReadText($"scenarios/{name}.json"), Module.Json);

    [Fact]
    public void Jump_scenario_takes_the_first_coin_and_lands_on_the_next_platform()
    {
        var sim = Module.CreateSimulation(Load("jump"), Data);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(100));
        Assert.Contains(new CoinCollected(0), events);
        Assert.Single(events.OfType<Jumped>());
        Assert.Equal(1, sim.State.Player.Ground);
    }

    [Fact]
    public void Lift_carries_the_player()
    {
        var sim = Module.CreateSimulation(Load("default"), Data);
        var lift = sim.State.Boxes.First(b => b.To != null);
        sim.State.Player.Position = lift.At;
        for (int i = 0; i < 300; i++)
        {
            sim.StepOnce();
            Assert.Equal(lift.At.Y, sim.State.Player.Position.Y, 2);
        }
    }

    [Fact]
    public void Falling_puts_the_player_back_to_the_start()
    {
        var sim = Module.CreateSimulation(Load("default"), Data);
        sim.State.Player.Position = new Vector3(50, 0, 0);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(120));
        Assert.Single(events.OfType<PlayerFell>());
        Assert.True(Vector3.Distance(sim.State.Start, sim.State.Player.Position) < 0.1f);
    }

    [Fact]
    public void Jump_scenario_is_deterministic() => SimTest.AssertDeterministic(Module, Load("jump"), Data);
}
