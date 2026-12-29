using Sample.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace Sample.Tests;

/// <summary>The game's assets/data folder (res://data in Godot), copied next to the test assembly.</summary>
internal static class SampleData
{
    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    public static IContentSource Content => new DirectoryContentSource(DataDirectory);

    public static Scenario LoadScenario(SampleModule module, string name) =>
        SimTest.LoadScenario(module, Path.Combine(DataDirectory, "scenarios", name + ".json"));
}
