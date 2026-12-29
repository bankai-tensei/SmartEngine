using System.Text.Json;
using SmartEngine.Core;

namespace SmartEngine.TestKit;

/// <summary>Helpers for "feed commands, check state after N ticks" tests. Framework-agnostic: failures throw
/// <see cref="SimAssertException"/>.</summary>
public static class SimTest
{
    /// <summary>Loads a scenario file (path relative to <paramref name="scenarioPath"/>'s location or absolute)
    /// with the module's JSON options.</summary>
    public static Scenario LoadScenario<TState>(GameModule<TState> module, string scenarioPath) where TState : class
    {
        var path = Path.GetFullPath(scenarioPath);
        Scenario scenario;
        try { scenario = Scenario.Parse(File.ReadAllText(path), module.Json); }
        catch (Exception ex) when (ex is JsonException or IOException or NotSupportedException)
        {
            throw new SimAssertException($"Could not load scenario '{path}': {ex.Message}", ex);
        }
        if (scenario.Game.Length > 0 && scenario.Game != module.Name)
            throw new SimAssertException($"Scenario '{path}' is for game '{scenario.Game}', not '{module.Name}'.");
        return scenario;
    }

    /// <summary>Runs <paramref name="scenario"/> to completion (same as <see cref="GameModule{TState}.RunScenario"/>,
    /// with a clearer failure message if the run throws).</summary>
    public static Simulation<TState> Run<TState>(GameModule<TState> module, Scenario scenario,
        IContentSource content) where TState : class
    {
        var sim = module.CreateSimulation(scenario, content);
        try
        {
            if (scenario.Mode == ScenarioMode.Turn) sim.RunUntilIdle();
            else sim.RunTicks(scenario.Ticks);
        }
        catch (Exception ex)
        {
            throw new SimAssertException(
                $"Scenario '{scenario.Game}' (seed {scenario.Seed}) threw during tick {sim.Tick}: {ex.GetType().Name}: {ex.Message}", ex);
        }
        return sim;
    }

    /// <summary>Records every event published during <paramref name="action"/>.</summary>
    public static List<IGameEvent> CollectEvents<TState>(Simulation<TState> sim, Action action) where TState : class
    {
        var events = new List<IGameEvent>();
        using (sim.Events.SubscribeAll(events.Add)) action();
        return events;
    }

    /// <summary>Runs the scenario twice from scratch and throws if the final digests differ. Returns the digest.</summary>
    public static string AssertDeterministic<TState>(GameModule<TState> module, Scenario scenario,
        IContentSource content) where TState : class
    {
        var first = Run(module, scenario, content);
        var second = Run(module, scenario, content);
        AssertSameState(module, "Determinism: two runs of the same scenario", first, second);
        return module.Digest(first.State);
    }

    /// <summary>Runs the scenario straight through, and again with a save → load at <paramref name="saveAtTick"/>;
    /// throws if the final digests differ.</summary>
    public static void AssertSaveLoadTransparent<TState>(GameModule<TState> module, Scenario scenario,
        IContentSource content, long saveAtTick) where TState : class
    {
        var straight = Run(module, scenario, content);
        if (saveAtTick < 0 || saveAtTick > straight.Tick)
            throw new ArgumentOutOfRangeException(nameof(saveAtTick), saveAtTick, $"The scenario completes {straight.Tick} ticks.");

        var sim = module.CreateSimulation(scenario, content);
        sim.RunTicks(saveAtTick);
        var save = module.Save(sim);
        var loaded = module.Load(save);
        var resave = module.Save(loaded);
        if (resave != save)
            throw new SimAssertException(
                $"Save at tick {saveAtTick} does not round-trip through JSON (state has data that is not serialized or not restored).\n"
                + FirstDifference(Indent(save), Indent(resave)));

        if (scenario.Mode == ScenarioMode.Turn) loaded.RunUntilIdle();
        else loaded.RunTicks(scenario.Ticks - loaded.Tick);
        AssertSameState(module, $"Save/load at tick {saveAtTick}: straight run vs loaded run", straight, loaded);
    }

    /// <summary>Runs the scenario, then replays its command log from a fresh initial state; throws if the digests
    /// differ.</summary>
    public static void AssertReplayMatches<TState>(GameModule<TState> module, Scenario scenario,
        IContentSource content) where TState : class
    {
        var original = Run(module, scenario, content);
        var fresh = module.CreateState(scenario.Setup, content);
        var replay = Replay.Run(fresh, module.CreateRules(fresh), scenario.Seed, original.Log.Entries, original.Tick, module.Config);
        AssertSameState(module, "Replay of the command log", original, replay);
    }

    private static void AssertSameState<TState>(GameModule<TState> module, string what,
        Simulation<TState> expected, Simulation<TState> actual) where TState : class
    {
        string a = module.Digest(expected.State), b = module.Digest(actual.State);
        if (a == b && expected.Tick == actual.Tick) return;
        throw new SimAssertException(
            $"{what}: states differ.\n  expected: tick {expected.Tick}, digest {a}\n  actual:   tick {actual.Tick}, digest {b}\n"
            + FirstDifference(JsonSerializer.Serialize(expected.State, module.JsonIndented),
                JsonSerializer.Serialize(actual.State, module.JsonIndented)));
    }

    private static string FirstDifference(string expected, string actual)
    {
        var a = expected.Split('\n');
        var b = actual.Split('\n');
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var la = i < a.Length ? a[i].Trim() : "<end>";
            var lb = i < b.Length ? b[i].Trim() : "<end>";
            if (la != lb) return $"  first difference at line {i + 1}:\n    expected: {Clip(la)}\n    actual:   {Clip(lb)}";
        }
        return "  (JSON is identical)";
    }

    private static string Indent(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true });
    }

    private static string Clip(string s) => s.Length <= 200 ? s : s[..200] + "...";
}

public sealed class SimAssertException : Exception
{
    public SimAssertException(string message) : base(message) { }

    public SimAssertException(string message, Exception inner) : base(message, inner) { }
}
