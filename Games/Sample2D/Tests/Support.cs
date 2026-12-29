using Sample2D.Core;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;
using SmartEngine.TestKit;

namespace Sample2D.Tests;

internal static class GameData
{
    public static readonly Sample2DModule Module = new();

    public static string Directory => Path.Combine(AppContext.BaseDirectory, "data");

    public static IContentSource Content => new DirectoryContentSource(Directory);

    public static Scenario Scenario(string name) => SimTest.LoadScenario(Module, Path.Combine(Directory, "scenarios", name + ".json"));

    public static Simulation<GardenState> Garden() => Module.CreateSimulation(new Scenario { Game = Module.Name, Seed = 1 }, Content);
}

/// <summary>Plays the garden with commands only, like a player: plants the next flower of its plan as soon as there is stardust for
/// it. Proves that the garden can be saved, and records the "clear" scenario.</summary>
internal sealed class Gardener : ICommandSource<GardenState>
{
    // Two walls of flowers, open at the bottom and at the top, send the shades down and up through everyone's range.
    private static readonly (string Type, int X, int Y)[] Plan =
    [
        ("daisy", 7, 4), ("daisy", 7, 5), ("bluebell", 7, 6), ("daisy", 7, 3), ("daisy", 7, 2), ("daisy", 7, 1), ("sunflower", 10, 5), ("daisy", 10, 4),
        ("bluebell", 10, 3), ("daisy", 10, 2), ("sunflower", 5, 5), ("sunflower", 12, 4), ("bluebell", 12, 2), ("daisy", 13, 4), ("sunflower", 5, 6),
        ("sunflower", 12, 5), ("daisy", 13, 5), ("bluebell", 4, 2), ("sunflower", 5, 2), ("daisy", 6, 2), ("bluebell", 12, 7), ("sunflower", 13, 7),
    ];

    private int _next;
    private long _notBefore = 15;

    public void Poll(GardenState state, long tick, CommandSink sink)
    {
        if (_next == Plan.Length || tick < _notBefore) return;
        var (type, x, y) = Plan[_next];
        var cell = new Cell(x, y);
        if (state.FlowerAt(cell) != null) _next++;
        else if (state.Stardust >= state.FlowerDefs.Find(d => d.Id == type)!.Cost)
        {
            sink.Submit(new Plant(type, cell));
            _notBefore = tick + 12;
        }
    }
}
