using System.Numerics;
using System.Text.Json;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace SmartEngine.Tests.Core;

public sealed record UnitDef(string Id, float Speed) : IDefinition;

public class DefinitionsTests
{
    private static JsonSerializerOptions Json => Toy.Module.Json;

    [Fact]
    public void Load_PreservesOrder()
    {
        var defs = Definitions.Load<UnitDef>("""[{"id":"zeta","speed":1},{"id":"alpha","speed":2.5},{"id":"mid","speed":3}]""", Json);
        Assert.Equal(new[] { "zeta", "alpha", "mid" }, defs.Keys);
        Assert.Equal(2.5f, defs["alpha"].Speed);
        Assert.True(defs.TryGetValue("mid", out var mid) && mid.Speed == 3);
        Assert.False(defs.ContainsKey("nope"));
    }

    [Theory]
    [InlineData("""{"id":"a"}""", "array")]
    [InlineData("""[{"id":"a","speed":1}, null]""", "Entry 1 is null")]
    [InlineData("""[{"speed":1}]""", "Entry 0 has a missing or empty id")]
    [InlineData("""[{"id":"","speed":1}]""", "Entry 0 has a missing or empty id")]
    [InlineData("""[{"id":"a"},{"id":"b"},{"id":"a"}]""", "Entry 2: duplicate id 'a' (first defined at entry 0)")]
    [InlineData("""[{"id":"a","speed":"fast"}]""", "Entry 0 (id 'a')")]
    [InlineData("""[{"id":"a",""", "Invalid JSON")]
    public void Load_ReportsErrors(string json, string expected)
    {
        var ex = Assert.Throws<DefinitionException>(() => Definitions.Load<UnitDef>(json, Json));
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Load_FromContentSource_NamesTheFile()
    {
        using var dir = new TempDir();
        dir.Write("data/units.json", """[{"id":"a"},{"id":"a"}]""");
        var ex = Assert.Throws<DefinitionException>(() =>
            Definitions.Load<UnitDef>(new DirectoryContentSource(dir.Path), "data/units.json", Json));
        Assert.StartsWith("data/units.json: Entry 1", ex.Message);
    }
}

public class DirectoryContentSourceTests
{
    [Fact]
    public void ReadsRelativeFiles()
    {
        using var dir = new TempDir();
        dir.Write("maps/a.json", "{}");
        var content = new DirectoryContentSource(dir.Path);
        Assert.True(content.Exists("maps/a.json"));
        Assert.False(content.Exists("maps/b.json"));
        Assert.Equal("{}", content.ReadText("maps/a.json"));
        Assert.Throws<FileNotFoundException>(() => content.ReadText("maps/b.json"));
        Assert.Throws<ArgumentException>(() => content.ReadText("../outside.json"));
        Assert.Throws<DirectoryNotFoundException>(() => new DirectoryContentSource(Path.Combine(dir.Path, "missing")));
    }
}

public class ScenarioTests
{
    [Fact]
    public void Parse_ReadsAllFields()
    {
        var s = Toy.TurnScenario();
        Assert.Equal("toy", s.Game);
        Assert.Equal(3UL, s.Seed);
        Assert.Equal(ScenarioMode.Turn, s.Mode);
        Assert.Equal(new Vector2(4, 5), ((MoveCommand)s.Commands[0].Command).Target);
        Assert.Equal(12, s.Commands[1].Tick);
        Assert.Equal(JsonValueKind.Object, s.Setup.ValueKind);
    }

    [Fact]
    public void Parse_DefaultsAndRoundTrip()
    {
        var s = Scenario.Parse("""{ "game": "toy", "ticks": 5 }""", Toy.Module.Json);
        Assert.Equal(ScenarioMode.RealTime, s.Mode);
        Assert.Empty(s.Commands);
        Assert.Equal(JsonValueKind.Object, s.Setup.ValueKind);

        var original = Toy.RealTimeScenario();
        var again = Scenario.Parse(original.ToJson(Toy.Module.Json), Toy.Module.Json);
        Assert.Equal(original.ToJson(Toy.Module.Json), again.ToJson(Toy.Module.Json));
        Assert.Contains("\"mode\":\"realTime\"", again.ToJson(Toy.Module.Json));
    }

    [Fact]
    public void Parse_RejectsUnknownCommandType()
    {
        var ex = Assert.ThrowsAny<JsonException>(() => Scenario.Parse(
            """{ "commands": [ { "tick": 0, "command": { "$type": "explode" } } ] }""", Toy.Module.Json));
        Assert.Contains("explode", ex.Message);
    }

    [Fact]
    public void RunScenario_HonoursMode()
    {
        var turn = Toy.Module.RunScenario(Toy.TurnScenario(), Toy.NoContent);
        Assert.Equal(new Vector2(4, 5), turn.State.Pos);
        Assert.Equal(2, turn.State.Counter);
        Assert.Equal(13, turn.Tick); // the add at tick 12 is the last thing to run

        var rt = Toy.Module.RunScenario(Toy.RealTimeScenario(), Toy.NoContent);
        Assert.Equal(40, rt.Tick);
        Assert.Equal(3 + 5 - 1 + 10, rt.State.Counter);
    }
}

public class SimTestTests
{
    [Fact]
    public void Helpers_PassOnToyGame()
    {
        foreach (var scenario in new[] { Toy.RealTimeScenario(), Toy.TurnScenario() })
        {
            Assert.Matches("^[0-9a-f]{64}$", SimTest.AssertDeterministic(Toy.Module, scenario, Toy.NoContent));
            SimTest.AssertSaveLoadTransparent(Toy.Module, scenario, Toy.NoContent, 0);
            SimTest.AssertSaveLoadTransparent(Toy.Module, scenario, Toy.NoContent, 5);
            SimTest.AssertReplayMatches(Toy.Module, scenario, Toy.NoContent);
        }
    }

    [Fact]
    public void LoadScenario_ReadsFileAndChecksGame()
    {
        using var dir = new TempDir();
        var path = dir.Write("s.json", Toy.RealTimeScenario().ToJson(Toy.Module.JsonIndented));
        Assert.Equal(40, SimTest.LoadScenario(Toy.Module, path).Ticks);
        var other = dir.Write("o.json", """{ "game": "other" }""");
        Assert.Throws<SimAssertException>(() => SimTest.LoadScenario(Toy.Module, other));
        Assert.Throws<SimAssertException>(() => SimTest.LoadScenario(Toy.Module, Path.Combine(dir.Path, "none.json")));
    }

    [Fact]
    public void CollectEvents_RecordsDuringActionOnly()
    {
        var sim = Toy.NewSim();
        sim.Submit(new AddCommand(1));
        var events = SimTest.CollectEvents(sim, () => sim.StepOnce());
        Assert.Equal(new AddedEvent(1, 0), Assert.Single(events));
        sim.Submit(new AddCommand(1));
        sim.StepOnce();
        Assert.Single(events);
    }

    [Fact]
    public void Run_WrapsFailuresWithTick()
    {
        var module = new ExplodingModule();
        var scenario = Scenario.Parse("""{ "ticks": 10 }""", module.Json);
        var ex = Assert.Throws<SimAssertException>(() => SimTest.Run(module, scenario, Toy.NoContent));
        Assert.Contains("tick 4", ex.Message);
    }

    [Fact]
    public void AssertDeterministic_ReportsDifferences()
    {
        var module = new NondeterministicModule();
        var scenario = Scenario.Parse("""{ "ticks": 3 }""", module.Json);
        var ex = Assert.Throws<SimAssertException>(() => SimTest.AssertDeterministic(module, scenario, Toy.NoContent));
        Assert.Contains("digest", ex.Message);
        Assert.Contains("first difference at line", ex.Message);
        Assert.Contains("\"noise\"", ex.Message);
    }

    [Fact]
    public void AssertSaveLoadTransparent_DetectsUnsavedState()
    {
        var module = new HiddenStateModule();
        var scenario = Scenario.Parse("""{ "ticks": 10 }""", module.Json);
        var ex = Assert.Throws<SimAssertException>(() =>
            SimTest.AssertSaveLoadTransparent(module, scenario, Toy.NoContent, 5));
        Assert.Contains("tick 5", ex.Message);
    }

    private sealed class ExplodingModule : DerivedToyModule
    {
        public override IGameRules<ToyState> CreateRules(ToyState state) => new Rules();

        private sealed class Rules : IGameRules<ToyState>
        {
            private int _ticks;
            public void Apply(ToyState state, ICommand command, SimContext ctx) { }
            public void Step(ToyState state, SimContext ctx) { if (++_ticks == 5) throw new InvalidOperationException("boom"); }
        }
    }

    private static int s_counter;

    /// <summary>Breaks determinism on purpose by reading a static counter.</summary>
    private sealed class NondeterministicModule : DerivedToyModule
    {
        public override IGameRules<ToyState> CreateRules(ToyState state) => new Rules();

        private sealed class Rules : IGameRules<ToyState>
        {
            public void Apply(ToyState state, ICommand command, SimContext ctx) { }
            public void Step(ToyState state, SimContext ctx) => state.Noise += Interlocked.Increment(ref s_counter);
        }
    }

    /// <summary>Keeps progress in the rules object instead of the state, so a load loses it.</summary>
    private sealed class HiddenStateModule : DerivedToyModule
    {
        public override IGameRules<ToyState> CreateRules(ToyState state) => new Rules();

        private sealed class Rules : IGameRules<ToyState>
        {
            private int _hidden;
            public void Apply(ToyState state, ICommand command, SimContext ctx) { }
            public void Step(ToyState state, SimContext ctx) => state.Counter = ++_hidden * 2;
        }
    }

    private abstract class DerivedToyModule : GameModule<ToyState>
    {
        public override string Name => "toy";
        protected override void RegisterTypes(TypeRegistry types) => types.Command<AddCommand>("add");
        public override ToyState CreateState(JsonElement setup, IContentSource content) => new();
    }
}

internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "smartengine-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Write(string relative, string text)
    {
        var full = System.IO.Path.Combine(Path, relative);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        return full;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
