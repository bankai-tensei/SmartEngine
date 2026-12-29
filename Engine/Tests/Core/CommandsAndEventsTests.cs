using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

public class CommandQueueTests
{
    [Fact]
    public void Pending_IsOrderedByTickThenSeq()
    {
        var q = new CommandQueue();
        q.Enqueue(5, new AddCommand(1));
        q.Enqueue(2, new AddCommand(2));
        q.Enqueue(5, new AddCommand(3));
        q.Enqueue(0, new AddCommand(4));
        q.Enqueue(2, new AddCommand(5));

        Assert.Equal(new long[] { 0, 2, 2, 5, 5 }, q.Pending.Select(c => c.Tick));
        Assert.Equal(new[] { 4, 2, 5, 1, 3 }, q.Pending.Select(c => ((AddCommand)c.Command).Amount));
        Assert.Equal(new long[] { 3, 1, 4, 0, 2 }, q.Pending.Select(c => c.Seq));
        Assert.Equal(5, q.NextSeq);
        Assert.Equal(5, q.Count);
    }

    [Fact]
    public void TakeDue_RemovesOnlyDueCommandsInOrder()
    {
        var q = new CommandQueue();
        q.Enqueue(3, new AddCommand(1));
        q.Enqueue(1, new AddCommand(2));
        q.Enqueue(2, new AddCommand(3));
        Assert.False(q.HasDue(0));
        Assert.True(q.HasDue(1));

        var due = new List<ScheduledCommand>();
        q.TakeDue(2, due);
        Assert.Equal(new[] { 2, 3 }, due.Select(c => ((AddCommand)c.Command).Amount));
        Assert.Single(q.Pending);
        Assert.False(q.HasDue(2));
    }

    [Fact]
    public void Restore_SortsAndKeepsSeq()
    {
        var q = new CommandQueue();
        q.Restore(new[] { new ScheduledCommand(4, 9, new AddCommand(1)), new ScheduledCommand(4, 2, new AddCommand(2)) }, 10);
        Assert.Equal(new long[] { 2, 9 }, q.Pending.Select(c => c.Seq));
        Assert.Equal(10, q.Enqueue(4, new AddCommand(3)).Seq);
        Assert.Throws<ArgumentException>(() => q.Restore(q.Pending.ToList(), 5));
    }

    [Fact]
    public void Simulation_RejectsPastTicksAndLogsAccepted()
    {
        var sim = Toy.NewSim();
        sim.RunTicks(3);
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Submit(new AddCommand(1), 2));
        var entry = sim.Submit(new AddCommand(1));
        Assert.Equal(3, entry.Tick); // defaults to the next tick
        sim.Submit(new AddCommand(2), 10);
        Assert.Equal(new long[] { 3, 10 }, sim.Log.Entries.Select(e => e.Tick));
    }
}

public class EventBusTests
{
    [Fact]
    public void Flush_DeliversInOrderThenClears()
    {
        var bus = new EventBus();
        var got = new List<IGameEvent>();
        bus.SubscribeAll(got.Add);
        bus.Enqueue(new AddedEvent(1, 0));
        bus.Enqueue(new ArrivedEvent(default));
        Assert.Empty(got);
        Assert.Equal(2, bus.PendingCount);
        bus.Flush();
        Assert.IsType<AddedEvent>(got[0]);
        Assert.IsType<ArrivedEvent>(got[1]);
        Assert.Equal(0, bus.PendingCount);
        bus.Flush();
        Assert.Equal(2, got.Count);
    }

    [Fact]
    public void TypedSubscription_FiltersAndUnsubscribes()
    {
        var bus = new EventBus();
        var added = new List<AddedEvent>();
        var all = 0;
        var sub = bus.Subscribe<AddedEvent>(added.Add);
        bus.SubscribeAll(_ => all++);
        bus.Enqueue(new AddedEvent(1, 0));
        bus.Enqueue(new ArrivedEvent(default));
        bus.Flush();
        Assert.Single(added);
        Assert.Equal(2, all);

        sub.Dispose();
        sub.Dispose(); // idempotent
        bus.Enqueue(new AddedEvent(2, 0));
        bus.Flush();
        Assert.Single(added);
        Assert.Equal(3, all);
    }

    [Fact]
    public void EventsEnqueuedByHandler_AreDeliveredInSameFlush()
    {
        var bus = new EventBus();
        var order = new List<string>();
        bus.Subscribe<AddedEvent>(e =>
        {
            order.Add("added");
            bus.Enqueue(new ArrivedEvent(default));
        });
        bus.Subscribe<ArrivedEvent>(_ => order.Add("arrived"));
        bus.Enqueue(new AddedEvent(1, 0));
        bus.Enqueue(new AddedEvent(2, 0));
        bus.Flush();
        Assert.Equal(new[] { "added", "added", "arrived", "arrived" }, order);
    }

    [Fact]
    public void HandlerExceptions_Propagate()
    {
        var bus = new EventBus();
        bus.SubscribeAll(_ => throw new InvalidOperationException("boom"));
        bus.Enqueue(new AddedEvent(1, 0));
        Assert.Throws<InvalidOperationException>(bus.Flush);
        Assert.Equal(0, bus.PendingCount);
    }
}
