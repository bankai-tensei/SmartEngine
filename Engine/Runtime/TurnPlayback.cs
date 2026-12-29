using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// Turn scenarios: nothing ticks while the simulation is idle (queue empty and rules not busy). When work appears (a
/// command was submitted, or the rules became busy) it is <i>played back</i> at the simulation's tick rate instead of being
/// resolved instantly like <see cref="Simulation{TState}.RunUntilIdle"/>: the first tick runs immediately, then one tick per
/// <see cref="SimContext.TickSeconds"/> of frame time (at most <see cref="SimConfig.MaxTicksPerAdvance"/> per frame), with
/// alpha going 0→1 between ticks so movement animates. After the last tick it keeps animating for one more tick period, then
/// reports alpha = 1. The ticks executed are exactly those RunUntilIdle would execute, so the result is identical; only the
/// pacing differs.
/// </summary>
internal sealed class TurnPlayback<TState>(Simulation<TState> sim) where TState : class
{
    private bool _playing; // or animating the last tick
    private double _accumulated; // frame time towards the next tick
    private long _ticks; // in the current burst

    /// <summary>Nothing to do, and the last tick has been animated.</summary>
    public bool Idle => !_playing && !HasWork;

    private bool HasWork => sim.Queue.Count > 0 || sim.Rules.IsBusy(sim.State);

    /// <summary>Call every frame. Returns the alpha for the view.</summary>
    public double Step(double seconds)
    {
        double tick = 1.0 / sim.Config.TicksPerSecond;
        if (_playing)
        {
            _accumulated += seconds;
        }
        else
        {
            if (!HasWork) return 1;
            _playing = true;
            _accumulated = tick; // run the first tick right away
            _ticks = 0;
        }

        for (int ran = 0; _accumulated >= tick && ran < sim.Config.MaxTicksPerAdvance && HasWork; ran++)
        {
            if (++_ticks > GameRunner<TState>.MaxTurnTicks)
            {
                _playing = false;
                throw new InvalidOperationException($"Turn did not settle within {GameRunner<TState>.MaxTurnTicks} ticks (rules stay busy).");
            }
            sim.StepOnce();
            _accumulated -= tick;
        }

        if (_accumulated >= tick && !HasWork)
        {
            // The last tick has been shown for a full tick period: idle again.
            _playing = false;
            return 1;
        }
        if (_accumulated >= tick) _accumulated = tick; // per-frame cap hit: drop the backlog, continue next frame
        return Math.Clamp(_accumulated / tick, 0, 1);
    }
}
