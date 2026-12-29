using SmartEngine.Core;
using SmartEngine.TestKit;
using __NAME__.Core;

namespace __NAME__.Tests;

public class DefaultScenarioTests
{
    private static readonly __NAME__Module Module = new();

    private static IContentSource Data => new DirectoryContentSource(Path.Combine(AppContext.BaseDirectory, "data"));

    private static Scenario LoadDefault() => Scenario.Parse(Data.ReadText("scenarios/default.json"), Module.Json);

    [Fact]
    public void Marker_walks_to_the_target()
    {
        var sim = SimTest.Run(Module, LoadDefault(), Data);
        Assert.Equal((8, 5), (sim.State.X, sim.State.Y));
        Assert.Equal(7, sim.State.Moves);
    }

    [Fact]
    public void Default_scenario_is_deterministic() => SimTest.AssertDeterministic(Module, LoadDefault(), Data);
}
