namespace SmartEngine.Core;

/// <summary>Re-runs a recorded command log from the initial state with the same seed. Command sources are not
/// attached: their commands are already in the log.</summary>
public static class Replay
{
    /// <summary>Builds a fresh simulation from <paramref name="initialState"/>, queues every log entry at its
    /// original tick (preserving order) and runs until <paramref name="untilTick"/> ticks are completed.</summary>
    public static Simulation<TState> Run<TState>(TState initialState, IGameRules<TState> rules, ulong seed,
        IEnumerable<ScheduledCommand> log, long untilTick, SimConfig? config = null) where TState : class
    {
        ArgumentOutOfRangeException.ThrowIfNegative(untilTick);
        var sim = new Simulation<TState>(initialState, rules, seed, config);
        // Log order is submission order, so re-submitting keeps the relative Seq order of same-tick commands.
        foreach (var entry in log)
            sim.Submit(entry.Command, entry.Tick);
        sim.RunTicks(untilTick);
        return sim;
    }
}
