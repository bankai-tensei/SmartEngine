using System.Numerics;
using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

public class SimulationTests
{
    private sealed record Note(string Text) : ICommand;

    private sealed record Happened(string Text) : IGameEvent;

    private sealed class RecordingRules(List<string> trace) : IGameRules<object>
    {
        public void Apply(object state, ICommand command, SimContext ctx)
        {
            trace.Add($"apply {((Note)command).Text} @{ctx.Tick}");
            ctx.Emit(new Happened(((Note)command).Text));
        }

        public void Step(object state, SimContext ctx) => trace.Add($"step @{ctx.Tick}");
    }

    private sealed class RecordingSource(List<string> trace) : ICommandSource<object>
    {
        public void Poll(object state, long tick, CommandSink sink)
        {
            trace.Add($"poll @{tick}");
            if (tick == 1) sink.Submit(new Note("ai"));
        }
    }

    [Fact]
    public void StepOnce_FollowsDocumentedOrder()
    {
        var trace = new List<string>();
        var sim = new Simulation<object>(new object(), new RecordingRules(trace), 1);
        sim.Sources.Add(new RecordingSource(trace));
        sim.BeforeTick += s => trace.Add($"before tick={s.Tick}");
        sim.Events.Subscribe<Happened>(e => trace.Add($"event {e.Text} tick={sim.Tick}"));
        sim.Submit(new Note("b"), 1);
        sim.Submit(new Note("a"), 1);

        sim.RunTicks(2);

        Assert.Equal(new[]
        {
            "before tick=0", "poll @0", "step @0",
            "before tick=1", "poll @1", "apply b @1", "apply a @1", "apply ai @1", "step @1",
            "event b tick=2", "event a tick=2", "event ai tick=2",
        }, trace);
        Assert.Equal(3, sim.Log.Entries.Count); // the AI's command is logged too
    }

    [Fact]
    public void Submit_DuringApplyCannotTargetCurrentTick()
    {
        var sim = new Simulation<object>(new object(), new SubmittingRules(), 1);
        SubmittingRules.Sim = sim;
        sim.Submit(new Note("x"));
        Assert.Throws<ArgumentOutOfRangeException>(sim.StepOnce);
    }

    private sealed class SubmittingRules : IGameRules<object>
    {
        public static Simulation<object>? Sim;
        public void Apply(object state, ICommand command, SimContext ctx) => Sim!.Submit(new Note("late"));
        public void Step(object state, SimContext ctx) { }
    }

    [Fact]
    public void Advance_RunsWholeTicksAndExposesAlpha()
    {
        var sim = Toy.NewSim(config: new SimConfig { TicksPerSecond = 4, MaxTicksPerAdvance = 8 }); // 0.25 s per tick
        Assert.Equal(0, sim.Advance(0));
        Assert.Equal(0, sim.Advance(0.125));
        Assert.Equal(0.5, sim.Alpha);
        Assert.Equal(1, sim.Advance(0.125));
        Assert.Equal(0, sim.Alpha);
        Assert.Equal(2, sim.Advance(0.625));
        Assert.Equal(0.5, sim.Alpha);
        Assert.Equal(3, sim.Tick);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Advance(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Advance(double.NaN));
    }

    [Fact]
    public void Advance_CapDropsExcessTime()
    {
        var sim = Toy.NewSim(config: new SimConfig { TicksPerSecond = 4, MaxTicksPerAdvance = 3 });
        Assert.Equal(3, sim.Advance(10.125));
        Assert.Equal(3, sim.Tick);
        Assert.InRange(sim.Alpha, 0, 0.999);
        Assert.Equal(0, sim.Advance(0)); // the excess is gone, not carried over
    }

    [Fact]
    public void RunUntilIdle_RunsUntilRulesSettle()
    {
        var sim = Toy.NewSim();
        sim.Submit(new MoveCommand(new Vector2(2, 3)));
        var arrived = new List<ArrivedEvent>();
        sim.Events.Subscribe<ArrivedEvent>(arrived.Add);

        var ran = sim.RunUntilIdle();

        Assert.Equal(5, ran); // 2 steps in x + 3 in y
        Assert.Equal(new Vector2(2, 3), sim.State.Pos);
        Assert.Single(arrived);
        Assert.Equal(0, sim.RunUntilIdle()); // already idle
    }

    [Fact]
    public void RunUntilIdle_ProcessesFutureCommands()
    {
        var sim = Toy.NewSim();
        sim.Submit(new AddCommand(1), 6);
        Assert.Equal(7, sim.RunUntilIdle());
        Assert.Equal(1, sim.State.Counter);
    }

    [Fact]
    public void RunUntilIdle_ThrowsPastLimit()
    {
        var sim = Toy.NewSim();
        sim.Submit(new MoveCommand(new Vector2(100, 0)));
        var ex = Assert.Throws<InvalidOperationException>(() => sim.RunUntilIdle(10));
        Assert.Contains("10 ticks", ex.Message);
        Assert.Equal(10, sim.Tick);
    }

    [Fact]
    public void Rules_UseContextRng_SoSeedMatters()
    {
        var a = Toy.NewSim(1);
        var b = Toy.NewSim(1);
        var c = Toy.NewSim(2);
        foreach (var sim in new[] { a, b, c })
        {
            sim.Submit(new AddCommand(3), 2);
            sim.RunTicks(20);
        }
        Assert.Equal(Toy.Digest(a), Toy.Digest(b));
        Assert.NotEqual(Toy.Digest(a), Toy.Digest(c));
    }
}
