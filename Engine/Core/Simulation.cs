namespace SmartEngine.Core;

/// <summary>The rules of one game. All state changes happen here, driven by commands and ticks.</summary>
public interface IGameRules<TState> where TState : class
{
    /// <summary>Applies one command at the start of a tick (before <see cref="Step"/>). Invalid commands should be
    /// ignored (optionally emitting an event), not thrown.</summary>
    void Apply(TState state, ICommand command, SimContext ctx);

    /// <summary>Advances the world by one tick.</summary>
    void Step(TState state, SimContext ctx);

    /// <summary>Turn mode: true while something is still in progress (e.g. a unit walking), so
    /// <see cref="Simulation{TState}.RunUntilIdle"/> keeps ticking.</summary>
    bool IsBusy(TState state) => false;
}

/// <summary>What the rules may use during a tick besides the state itself.</summary>
public sealed class SimContext(EventBus events, Rng rng, double tickSeconds)
{
    /// <summary>The tick being executed.</summary>
    public long Tick { get; internal set; }

    /// <summary>Simulated seconds per tick (1 / TicksPerSecond).</summary>
    public double TickSeconds => tickSeconds;

    /// <summary>The rules' random stream (saved with the simulation).</summary>
    public Rng Rng => rng;

    /// <summary>Emits an event; subscribers receive it when the tick ends.</summary>
    public void Emit(IGameEvent gameEvent) => events.Enqueue(gameEvent);
}

public sealed class SimConfig
{
    public int TicksPerSecond { get; init; } = 20;

    /// <summary>Real-time mode: at most this many ticks per <see cref="Simulation{TState}.Advance"/> call; extra
    /// accumulated time is dropped (prevents a death spiral after a stall).</summary>
    public int MaxTicksPerAdvance { get; init; } = 8;
}

/// <summary>
/// Fixed-tick simulation loop, independent of render frames.
/// <para>Tick numbering: <see cref="Tick"/> is the number of ticks completed, which is also the number of the next
/// tick to execute. <see cref="StepOnce"/> executes tick <see cref="Tick"/>:
/// (1) raise <see cref="BeforeTick"/>, (2) poll command sources, (3) apply commands due at this tick in (Tick, Seq)
/// order, (4) rules.Step, (5) Tick++, (6) flush events.</para>
/// <para>Two drive modes share this loop: real time (<see cref="Advance"/> accumulates wall-clock seconds and runs
/// whole ticks, exposing <see cref="Alpha"/> for interpolation) and turn-based (<see cref="RunUntilIdle"/> ticks
/// only while commands are queued or the rules report busy).</para>
/// </summary>
public sealed class Simulation<TState> where TState : class
{
    private readonly SimContext _ctx;
    private readonly CommandSink _sink;
    private readonly List<ScheduledCommand> _due = [];
    private readonly double _tickSeconds;
    private double _accumulator;
    private bool _applying; // true while commands/Step of the current tick run; its tick can no longer take commands

    public Simulation(TState state, IGameRules<TState> rules, ulong seed, SimConfig? config = null)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        Rules = rules ?? throw new ArgumentNullException(nameof(rules));
        Config = config ?? new SimConfig();
        if (Config.TicksPerSecond <= 0 || Config.MaxTicksPerAdvance <= 0)
            throw new ArgumentException("TicksPerSecond and MaxTicksPerAdvance must be positive.", nameof(config));
        Seed = seed;
        // Two independent streams derived from the seed: rules never see the sources' draws, so a replay
        // without sources reproduces the rules' stream exactly.
        var root = new Rng(seed);
        Rng = root.Fork();
        SourceRng = root.Fork();
        _tickSeconds = 1.0 / Config.TicksPerSecond;
        _ctx = new SimContext(Events, Rng, _tickSeconds);
        _sink = new CommandSink(Submit, SourceRng);
    }

    public TState State { get; }
    public IGameRules<TState> Rules { get; }
    public SimConfig Config { get; }
    public ulong Seed { get; }

    /// <summary>Ticks completed so far (= number of the next tick to execute).</summary>
    public long Tick { get; private set; }

    /// <summary>The rules' random stream.</summary>
    public Rng Rng { get; }

    /// <summary>Random stream for command sources, forked from the seed; kept separate so replays match.</summary>
    public Rng SourceRng { get; }

    public EventBus Events { get; } = new();
    public CommandQueue Queue { get; } = new();
    public CommandLog Log { get; } = new();

    /// <summary>Command sources (AI etc.) polled at the start of every tick. Not saved; re-attach after load.</summary>
    public List<ICommandSource<TState>> Sources { get; } = [];

    /// <summary>Real-time mode: fraction [0,1) of the way from the last completed tick to the next one.
    /// The view interpolates previous→current tick values with it.</summary>
    public double Alpha => _accumulator / _tickSeconds;

    /// <summary>Raised at the very start of every tick, before anything changes. Views use it to snapshot
    /// "previous" values for interpolation.</summary>
    public event Action<Simulation<TState>>? BeforeTick;

    /// <summary>Schedules a command. <paramref name="atTick"/> defaults to <see cref="Tick"/> (the next tick).
    /// Throws <see cref="ArgumentOutOfRangeException"/> if atTick is in the past. The command is added to
    /// <see cref="Log"/>.</summary>
    public ScheduledCommand Submit(ICommand command, long? atTick = null)
    {
        ArgumentNullException.ThrowIfNull(command);
        var tick = atTick ?? Tick;
        var earliest = _applying ? Tick + 1 : Tick;
        if (tick < earliest)
            throw new ArgumentOutOfRangeException(nameof(atTick), tick, $"Tick {tick} is in the past (earliest allowed: {earliest}).");
        var entry = Queue.Enqueue(tick, command);
        Log.Add(entry);
        return entry;
    }

    /// <summary>Executes exactly one tick.</summary>
    public void StepOnce()
    {
        BeforeTick?.Invoke(this);
        _ctx.Tick = Tick;
        for (var i = 0; i < Sources.Count; i++)
            Sources[i].Poll(State, Tick, _sink);
        _applying = true;
        try
        {
            Queue.TakeDue(Tick, _due);
            foreach (var entry in _due)
                Rules.Apply(State, entry.Command, _ctx);
            Rules.Step(State, _ctx);
        }
        finally
        {
            _applying = false;
            _due.Clear();
        }
        Tick++;
        Events.Flush();
    }

    /// <summary>Executes <paramref name="count"/> ticks.</summary>
    public void RunTicks(long count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (long i = 0; i < count; i++) StepOnce();
    }

    /// <summary>Real-time mode: adds <paramref name="seconds"/> of wall-clock time, runs as many whole ticks as fit
    /// (capped by <see cref="SimConfig.MaxTicksPerAdvance"/>), updates <see cref="Alpha"/>, returns ticks run.</summary>
    public int Advance(double seconds)
    {
        if (!(seconds >= 0) || double.IsInfinity(seconds))
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Seconds must be finite and non-negative.");
        _accumulator += seconds;
        var ran = 0;
        while (_accumulator >= _tickSeconds && ran < Config.MaxTicksPerAdvance)
        {
            StepOnce();
            _accumulator -= _tickSeconds;
            ran++;
        }
        if (_accumulator >= _tickSeconds) _accumulator %= _tickSeconds; // cap hit: drop the excess
        return ran;
    }

    /// <summary>Turn mode: ticks while the queue is non-empty or the rules report busy, up to
    /// <paramref name="maxTicks"/>. Returns ticks run. Throws <see cref="InvalidOperationException"/> if the limit is
    /// hit (a rule that never settles is a bug).</summary>
    public long RunUntilIdle(long maxTicks = 100_000)
    {
        long ran = 0;
        while (Queue.Count > 0 || Rules.IsBusy(State))
        {
            if (ran >= maxTicks)
                throw new InvalidOperationException(
                    $"Simulation did not become idle within {maxTicks} ticks (tick {Tick}, {Queue.Count} queued commands).");
            StepOnce();
            ran++;
        }
        return ran;
    }

    /// <summary>Used by <see cref="SaveSystem"/> to rebuild a simulation at a saved point.</summary>
    internal void RestoreClock(long tick, RngState rng, RngState sourceRng)
    {
        Tick = tick;
        Rng.State = rng;
        SourceRng.State = sourceRng;
        _accumulator = 0;
    }
}
