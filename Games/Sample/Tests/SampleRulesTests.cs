using System.Numerics;
using System.Text.Json;
using Sample.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace Sample.Tests;

/// <summary>Commands and setup, mostly with scenarios built in code ("feed commands, check state after N ticks").</summary>
public class SampleRulesTests
{
    private readonly SampleModule _module = new();
    private readonly IContentSource _content = SampleData.Content;

    private static readonly string[] OpenMap = ["..........", "..........", "..........", ".........."];

    private Scenario MakeScenario(long ticks, string[] map, IEnumerable<(int X, int Y)> spawns, params ScenarioCommand[] commands)
    {
        var setup = new SampleSetup
        {
            Map = map.ToList(),
            Units = spawns.Select(s => new UnitSpawn("walker", new(s.X, s.Y))).ToList(),
        };
        return new Scenario
        {
            Game = "sample",
            Seed = 7,
            Mode = ScenarioMode.RealTime,
            Ticks = ticks,
            Setup = JsonSerializer.SerializeToElement(setup, _module.Json),
            Commands = commands.ToList(),
        };
    }

    [Fact]
    public void FeedCommands_CheckStateAfterNTicks()
    {
        // Walker at cell (0,0) → (8,0): 8 units at 0.2 per tick = 40 ticks.
        var scenario = MakeScenario(60, OpenMap, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(8.5f, 0.5f))));
        var sim = _module.CreateSimulation(scenario, _content);

        sim.RunTicks(10);
        AssertNear(new Vector2(2.5f, 0.5f), sim.State.Units[0].Position);
        sim.RunTicks(10);
        AssertNear(new Vector2(4.5f, 0.5f), sim.State.Units[0].Position);

        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(40));
        Assert.Equal(new Vector2(8.5f, 0.5f), sim.State.Units[0].Position);
        Assert.Single(events.OfType<UnitArrived>());
        Assert.False(sim.Rules.IsBusy(sim.State));
    }

    [Fact]
    public void ScenarioBuiltInCode_RunsLikeAFile()
    {
        var scenario = MakeScenario(30, OpenMap, [(0, 0), (0, 3)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(4.5f, 0.5f))),
            new ScenarioCommand(5, new MoveCommand(2, new Vector2(0.5f, 1.5f))));
        var roundTripped = Scenario.Parse(scenario.ToJson(_module.Json), _module.Json);

        var sim = SimTest.Run(_module, roundTripped, _content);
        Assert.Equal(new Vector2(4.5f, 0.5f), sim.State.FindUnit(1)!.Position);
        Assert.Equal(new Vector2(0.5f, 1.5f), sim.State.FindUnit(2)!.Position);
        SimTest.AssertDeterministic(_module, roundTripped, _content);
        SimTest.AssertReplayMatches(_module, roundTripped, _content);
    }

    [Fact]
    public void Stop_MidWalk_StaysWhereItStopped()
    {
        var scenario = MakeScenario(60, OpenMap, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(8.5f, 0.5f))),
            new ScenarioCommand(10, new StopCommand(1)));
        var sim = _module.CreateSimulation(scenario, _content);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));

        var unit = sim.State.Units[0];
        // Ticks 0..9 walked (10 × 0.2); the stop applies at the start of tick 10, before that tick's step.
        AssertNear(new Vector2(2.5f, 0.5f), unit.Position);
        Assert.Empty(unit.Path);
        Assert.Null(unit.Destination);
        Assert.False(sim.Rules.IsBusy(sim.State));
        var stopped = Assert.Single(events.OfType<UnitStopped>());
        Assert.Equal(unit.Position, stopped.Position);
        Assert.Empty(events.OfType<UnitArrived>());
    }

    [Fact]
    public void Stop_WhenIdleOrUnknown_IsIgnored()
    {
        var scenario = MakeScenario(5, OpenMap, [(0, 0)],
            new ScenarioCommand(0, new StopCommand(1)),
            new ScenarioCommand(0, new StopCommand(99)));
        var sim = _module.CreateSimulation(scenario, _content);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));
        Assert.Empty(events);
        Assert.Equal(new Vector2(0.5f, 0.5f), sim.State.Units[0].Position);
    }

    [Fact]
    public void NewMove_ReplacesTheCurrentOne()
    {
        var scenario = MakeScenario(80, OpenMap, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(8.5f, 0.5f))),
            new ScenarioCommand(10, new MoveCommand(1, new Vector2(2.5f, 3.5f))));
        var sim = _module.CreateSimulation(scenario, _content);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));

        var unit = sim.State.Units[0];
        Assert.Equal(new Vector2(2.5f, 3.5f), unit.Position);
        Assert.Equal(2, events.OfType<MoveStarted>().Count());
        Assert.Equal(new UnitArrived(1, new Vector2(2.5f, 3.5f)), Assert.Single(events.OfType<UnitArrived>()));
        Assert.Empty(events.OfType<UnitStopped>());
    }

    [Fact]
    public void UnreachableMove_WhileWalking_KeepsTheCurrentMove()
    {
        var map = new[] { "......", "...#..", "......" };
        var scenario = MakeScenario(40, map, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(5.5f, 0.5f))),
            new ScenarioCommand(5, new MoveCommand(1, new Vector2(3.5f, 1.5f)))); // wall cell
        var sim = _module.CreateSimulation(scenario, _content);
        sim.RunTicks(5);
        var before = sim.State.Units[0].Path.ToList();

        var events = SimTest.CollectEvents(sim, () => sim.StepOnce());
        Assert.Equal(new MoveRejected(1, new Vector2(3.5f, 1.5f), SampleRules.ReasonUnreachable),
            Assert.Single(events.OfType<MoveRejected>()));
        Assert.Equal(before, sim.State.Units[0].Path);
        Assert.Equal(new Vector2(5.5f, 0.5f), sim.State.Units[0].Destination);

        sim.RunTicks(scenario.Ticks - sim.Tick);
        Assert.Equal(new Vector2(5.5f, 0.5f), sim.State.Units[0].Position);
    }

    [Fact]
    public void Move_UnknownUnit_IsRejected()
    {
        var scenario = MakeScenario(5, OpenMap, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(42, new Vector2(3.5f, 0.5f))));
        var sim = _module.CreateSimulation(scenario, _content);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));
        Assert.Equal(new MoveRejected(42, new Vector2(3.5f, 0.5f), SampleRules.ReasonUnknownUnit), Assert.Single(events));
        Assert.Equal(new Vector2(0.5f, 0.5f), sim.State.Units[0].Position);
    }

    [Fact]
    public void Move_CarriesLeftoverDistanceAcrossWaypointsInOneTick()
    {
        // Path (0,0) → (1,1) → (1,3): the corner is passed mid-tick, so per-tick distance stays 0.2.
        var map = new[] { "..#", "...", "...", "..." };
        var scenario = MakeScenario(40, map, [(0, 0)],
            new ScenarioCommand(0, new MoveCommand(1, new Vector2(1.5f, 3.5f))));
        var sim = _module.CreateSimulation(scenario, _content);
        MoveStarted? started = null;
        sim.Events.Subscribe<MoveStarted>(e => started = e);
        sim.StepOnce();
        Assert.NotNull(started);
        Assert.True(started.Path.Count >= 2, "expected a path with a corner");

        while (sim.Rules.IsBusy(sim.State))
        {
            var p0 = sim.State.Units[0].Position;
            sim.StepOnce();
            var p1 = sim.State.Units[0].Position;
            if (sim.Rules.IsBusy(sim.State))
            {
                // Along the polyline the unit covers exactly 0.2 per tick; the straight chord can only be shorter.
                Assert.True(Vector2.Distance(p0, p1) <= 0.2f + 1e-5f);
            }
        }
        // Total time equals polyline length / 0.2, rounded up: no distance is lost at the corner.
        var length = Vector2.Distance(new Vector2(0.5f, 0.5f), started.Path[0]);
        for (var i = 1; i < started.Path.Count; i++) length += Vector2.Distance(started.Path[i - 1], started.Path[i]);
        Assert.InRange(sim.Tick, (long)Math.Ceiling(length / 0.2) - 1, (long)Math.Ceiling(length / 0.2) + 1);
        Assert.Equal(new Vector2(1.5f, 3.5f), sim.State.Units[0].Position);
    }

    [Fact]
    public void CreateState_SpawnsUnitsWithSequentialIdsAtCellCentres()
    {
        var scenario = MakeScenario(0, OpenMap, [(1, 2), (4, 0), (9, 3)]);
        var state = _module.CreateState(scenario.Setup, _content);

        Assert.Equal(new[] { 1, 2, 3 }, state.Units.Select(u => u.Id));
        Assert.Equal(4, state.NextUnitId);
        Assert.Equal(new Vector2(1.5f, 2.5f), state.Units[0].Position);
        Assert.Equal(new Vector2(9.5f, 3.5f), state.Units[2].Position);
        Assert.All(state.Units, u =>
        {
            Assert.Equal("walker", u.Type);
            Assert.Equal(4f, u.Speed);
            Assert.Empty(u.Path);
            Assert.Null(u.Destination);
        });
        Assert.Equal(10, state.Map.Width);
        Assert.Equal(4, state.Map.Height);
    }

    [Fact]
    public void CreateState_UnknownUnitType_ThrowsNamingTheType()
    {
        var setup = JsonDocument.Parse("""{ "map": ["..."], "units": [ { "type": "dragon", "cell": { "x": 0, "y": 0 } } ] }""").RootElement;
        var ex = Assert.Throws<InvalidDataException>(() => _module.CreateState(setup, _content));
        Assert.Contains("dragon", ex.Message);
        Assert.Contains("units.json", ex.Message);
    }

    [Fact]
    public void CreateState_SpawnOnWall_Throws()
    {
        var setup = JsonDocument.Parse("""{ "map": [".#."], "units": [ { "type": "walker", "cell": { "x": 1, "y": 0 } } ] }""").RootElement;
        Assert.Throws<InvalidDataException>(() => _module.CreateState(setup, _content));
    }

    [Fact]
    public void UnitDefinitions_LoadFromData()
    {
        var defs = Definitions.Load<UnitDef>(_content, SampleModule.UnitsFile, _module.Json);
        var walker = defs["walker"];
        Assert.Equal(new UnitDef("walker", "Walker", 4f, "#4aa3ff"), walker);
    }

    private static void AssertNear(Vector2 expected, Vector2 actual, float tolerance = 1e-4f) =>
        Assert.True(Vector2.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");
}
