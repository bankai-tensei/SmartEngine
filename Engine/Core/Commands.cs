namespace SmartEngine.Core;

/// <summary>
/// Marker for a command: plain, JSON-serializable data (usually a record) that asks the rules to change state.
/// Players and AI never mutate state directly; they submit commands. Each concrete type is registered in a
/// <see cref="TypeRegistry"/> so it can be saved, logged and replayed.
/// </summary>
public interface ICommand { }

/// <summary>A command bound to the tick it executes on. <paramref name="Seq"/> is the global submission order,
/// used to order commands that share a tick deterministically.</summary>
public sealed record ScheduledCommand(long Tick, long Seq, ICommand Command);

/// <summary>Commands waiting to execute, ordered by (Tick, Seq).</summary>
public sealed class CommandQueue
{
    private readonly List<ScheduledCommand> _items = [];

    /// <summary>Sequence number the next enqueued command will get.</summary>
    public long NextSeq { get; private set; }

    public int Count => _items.Count;

    /// <summary>All waiting commands, sorted by (Tick, Seq).</summary>
    public IReadOnlyList<ScheduledCommand> Pending => _items;

    /// <summary>Adds a command for <paramref name="tick"/> and assigns it the next sequence number.</summary>
    public ScheduledCommand Enqueue(long tick, ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var entry = new ScheduledCommand(tick, NextSeq++, command);
        // The new Seq is the largest, so it goes after every entry with Tick <= tick.
        var index = _items.FindIndex(c => c.Tick > tick);
        _items.Insert(index < 0 ? _items.Count : index, entry);
        return entry;
    }

    /// <summary>True if any command is scheduled at or before <paramref name="tick"/>.</summary>
    public bool HasDue(long tick) => _items.Count > 0 && _items[0].Tick <= tick;

    /// <summary>Removes every command with Tick &lt;= <paramref name="tick"/> and appends them to
    /// <paramref name="into"/> in (Tick, Seq) order.</summary>
    public void TakeDue(long tick, List<ScheduledCommand> into)
    {
        var count = 0;
        while (count < _items.Count && _items[count].Tick <= tick) count++;
        into.AddRange(_items.GetRange(0, count));
        _items.RemoveRange(0, count);
    }

    /// <summary>Replaces the contents (used by load). Keeps the given Seq values.</summary>
    public void Restore(IEnumerable<ScheduledCommand> pending, long nextSeq)
    {
        _items.Clear();
        _items.AddRange(pending.OrderBy(c => c.Tick).ThenBy(c => c.Seq));
        if (_items.Count > 0 && _items.Max(c => c.Seq) >= nextSeq)
            throw new ArgumentException("nextSeq must be greater than every pending Seq.", nameof(nextSeq));
        NextSeq = nextSeq;
    }
}

/// <summary>Every command accepted by a simulation, in submission order. Feeding it back with the same seed and
/// initial state reproduces the run (see <see cref="Replay"/>).</summary>
public sealed class CommandLog
{
    private readonly List<ScheduledCommand> _entries = [];

    public IReadOnlyList<ScheduledCommand> Entries => _entries;

    public void Add(ScheduledCommand entry) => _entries.Add(entry);

    public void Restore(IEnumerable<ScheduledCommand> entries)
    {
        _entries.Clear();
        _entries.AddRange(entries);
    }
}

/// <summary>Something outside the rules that issues commands each tick, e.g. an enemy AI. Sources run at the start
/// of every tick, before due commands are applied. They read state but never write it; they must use only
/// <see cref="CommandSink.Rng"/> for randomness so that a replay (which skips sources and feeds the log instead)
/// stays identical.</summary>
public interface ICommandSource<TState> where TState : class
{
    void Poll(TState state, long tick, CommandSink sink);
}

/// <summary>Handed to <see cref="ICommandSource{TState}"/>; submits through the same queue as players.</summary>
public sealed class CommandSink(Func<ICommand, long?, ScheduledCommand> submit, Rng rng)
{
    /// <summary>Random stream reserved for command sources (saved separately from the rules' stream).</summary>
    public Rng Rng => rng;

    /// <summary>Submits a command; <paramref name="atTick"/> defaults to the tick currently being executed.</summary>
    public ScheduledCommand Submit(ICommand command, long? atTick = null) => submit(command, atTick);
}
