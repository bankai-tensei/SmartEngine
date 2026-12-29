using System.Numerics;
using Sample.Core;
using SmartEngine.Core;
using SmartEngine.Core.Spatial2D;
using SmartEngine.TestKit;

namespace Sample.Tests;

/// <summary>Runs the scenario files shared with the Godot harness (assets/data/scenarios).</summary>
public class SampleScenarioTests
{
    // Facts of default.json / turn.json: walker (speed 4) at cell (3,3), target cell (12,3) behind the wall x = 7
    // (y = 1..6); the only gap is cell (7,7). Shortest 8-way path without corner cutting: 3 + 7·√2 cells.
    private static readonly Vector2 Start = new(3.5f, 3.5f);
    private static readonly Vector2 Target = new(12.5f, 3.5f);
    private static readonly double ExpectedPathLength = 3 + 7 * Math.Sqrt(2); // ≈ 12.90
    private const double StepPerTick = 4.0 / 20; // speed 4 units/s at 20 ticks/s
    private const long ExpectedArrivalTick = 65; // ceil(12.90 / 0.2); ticks completed when UnitArrived fires

    private readonly SampleModule _module = new();
    private readonly IContentSource _content = SampleData.Content;

    [Fact]
    public void Default_UnitArrivesExactlyAtTarget_AndNeverEntersAWall()
    {
        var scenario = SampleData.LoadScenario(_module, "default");
        var sim = _module.CreateSimulation(scenario, _content);
        var unit = sim.State.Units.Single();
        Assert.Equal(Start, unit.Position);

        var previous = unit.Position;
        void CheckWalkable(Simulation<SampleState> s)
        {
            var u = s.State.Units.Single();
            // Sample the segment walked since the last check, not just the end points.
            for (var i = 0; i <= 10; i++)
            {
                var p = Vector2.Lerp(previous, u.Position, i / 10f);
                Assert.True(s.State.Map.IsWalkable(s.State.Map.WorldToCell(p)),
                    $"tick {s.Tick}: unit at {p} is inside a wall");
            }
            previous = u.Position;
        }
        sim.BeforeTick += CheckWalkable;

        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));
        CheckWalkable(sim);

        Assert.Equal(Target, unit.Position);
        Assert.Empty(unit.Path);
        Assert.Null(unit.Destination);
        Assert.False(unit.IsMoving);
        Assert.Single(events.OfType<MoveStarted>());
        var arrived = Assert.Single(events.OfType<UnitArrived>());
        Assert.Equal(new UnitArrived(1, Target), arrived);
        Assert.Empty(events.OfType<MoveRejected>());
    }

    [Fact]
    public void Default_ArrivalTickMatchesPathLengthAndSpeed()
    {
        var scenario = SampleData.LoadScenario(_module, "default");
        var sim = _module.CreateSimulation(scenario, _content);
        MoveStarted? started = null;
        long arrivalTick = -1;
        sim.Events.Subscribe<MoveStarted>(e => started = e);
        sim.Events.Subscribe<UnitArrived>(_ => arrivalTick = sim.Tick);
        sim.RunTicks(scenario.Ticks);

        Assert.NotNull(started);
        Assert.Equal(Target, started.Path[^1]);
        var length = 0.0;
        var from = Start;
        foreach (var p in started.Path)
        {
            length += Vector2.Distance(from, p);
            from = p;
        }
        Assert.True(length > Vector2.Distance(Start, Target) + 1, "path should detour around the wall");
        Assert.Equal(ExpectedPathLength, length, 3);

        var expected = (long)Math.Ceiling(length / StepPerTick);
        Assert.Equal(ExpectedArrivalTick, expected);
        Assert.InRange(arrivalTick, expected - 1, expected + 1);
        Assert.Equal(ExpectedArrivalTick, arrivalTick);
        Assert.True(scenario.Ticks >= arrivalTick + 20, "scenario should leave at least one second of margin after arrival");
    }

    [Fact]
    public void Default_UnitIsBusyWhileWalking_AndHasDestination()
    {
        var scenario = SampleData.LoadScenario(_module, "default");
        var sim = _module.CreateSimulation(scenario, _content);
        sim.RunTicks(10);
        var unit = sim.State.Units.Single();
        Assert.True(sim.Rules.IsBusy(sim.State));
        Assert.Equal(Target, unit.Destination);
        Assert.NotEqual(Start, unit.Position);
    }

    [Fact]
    public void Turn_RunUntilIdle_EndsWhereTheRealTimeRunEnds()
    {
        var realTime = SimTest.Run(_module, SampleData.LoadScenario(_module, "default"), _content);
        var turnScenario = SampleData.LoadScenario(_module, "turn");
        Assert.Equal(ScenarioMode.Turn, turnScenario.Mode);
        var turn = SimTest.Run(_module, turnScenario, _content);

        var unit = turn.State.Units.Single();
        Assert.Equal(realTime.State.Units.Single().Position, unit.Position);
        Assert.Equal(Target, unit.Position);
        Assert.False(turn.Rules.IsBusy(turn.State));
        Assert.InRange(turn.Tick, ExpectedArrivalTick - 1, ExpectedArrivalTick + 1);
        Assert.Equal(_module.Digest(realTime.State), _module.Digest(turn.State));
    }

    [Fact]
    public void Rejected_WallTargetIsUnreachable_ThenALaterMoveSucceeds()
    {
        var scenario = SampleData.LoadScenario(_module, "rejected");
        var sim = _module.CreateSimulation(scenario, _content);
        var unit = sim.State.Units.Single();
        sim.BeforeTick += s =>
        {
            if (s.Tick <= 10) Assert.Equal(Start, s.State.Units.Single().Position);
        };
        long arrivalTick = -1;
        sim.Events.Subscribe<UnitArrived>(_ => arrivalTick = sim.Tick);

        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(scenario.Ticks));

        var rejected = Assert.Single(events.OfType<MoveRejected>());
        Assert.Equal(new MoveRejected(1, new Vector2(7.5f, 3.5f), SampleRules.ReasonUnreachable), rejected);
        Assert.Single(events.OfType<MoveStarted>());
        Assert.Equal(new UnitArrived(1, new Vector2(5.5f, 3.5f)), Assert.Single(events.OfType<UnitArrived>()));
        Assert.Equal(new Vector2(5.5f, 3.5f), unit.Position);
        Assert.InRange(arrivalTick, 19, 21); // 2 cells at 0.2/tick, starting at tick 10
        Assert.Equal(EventOrder(events), new[] { "MoveRejected", "MoveStarted", "UnitArrived" });
    }

    [Fact]
    public void Default_IsDeterministic() =>
        SimTest.AssertDeterministic(_module, SampleData.LoadScenario(_module, "default"), _content);

    [Theory]
    [InlineData("default", 0)]
    [InlineData("default", 30)] // mid-walk
    [InlineData("default", 100)]
    [InlineData("turn", 30)]
    [InlineData("rejected", 5)]
    [InlineData("rejected", 15)]
    public void SaveLoad_IsTransparent(string scenario, long saveAtTick) =>
        SimTest.AssertSaveLoadTransparent(_module, SampleData.LoadScenario(_module, scenario), _content, saveAtTick);

    [Theory]
    [InlineData("default")]
    [InlineData("turn")]
    [InlineData("rejected")]
    public void Replay_MatchesTheOriginalRun(string scenario) =>
        SimTest.AssertReplayMatches(_module, SampleData.LoadScenario(_module, scenario), _content);

    [Fact]
    public void SaveMidWalk_KeepsPathAndDestination()
    {
        var sim = _module.CreateSimulation(SampleData.LoadScenario(_module, "default"), _content);
        sim.RunTicks(30);
        var loaded = _module.Load(_module.Save(sim));
        var a = sim.State.Units.Single();
        var b = loaded.State.Units.Single();
        Assert.Equal(a.Position, b.Position);
        Assert.Equal(a.Path, b.Path);
        Assert.Equal(a.Destination, b.Destination);
        Assert.Equal(sim.Tick, loaded.Tick);
    }

    [Fact]
    public void StraightLinePathfinderFake_UnitWalksStraightThroughTheWall()
    {
        var module = new SampleModule(_ => new StraightLinePathfinder());
        var scenario = SampleData.LoadScenario(module, "default");
        var sim = module.CreateSimulation(scenario, _content);
        var crossedWall = false;
        long arrivalTick = -1;
        sim.Events.Subscribe<UnitArrived>(_ => arrivalTick = sim.Tick);
        sim.BeforeTick += s =>
        {
            var p = s.State.Units.Single().Position;
            Assert.Equal(3.5f, p.Y);
            crossedWall |= !s.State.Map.IsWalkable(s.State.Map.WorldToCell(p));
        };
        sim.RunTicks(scenario.Ticks);

        Assert.True(crossedWall, "the fake ignores walls, so the unit should pass through x = 7");
        Assert.Equal(Target, sim.State.Units.Single().Position);
        var expected = (long)Math.Ceiling(Vector2.Distance(Start, Target) / StepPerTick); // 45
        Assert.InRange(arrivalTick, expected - 1, expected + 1);
    }

    private static string[] EventOrder(IEnumerable<IGameEvent> events) => events.Select(e => e.GetType().Name).ToArray();
}
