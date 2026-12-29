using System.Numerics;
using SmartEngine.Core;
using SmartEngine.Core.Spatial;

namespace Sample.Core;

/// <summary>Rules of the sample game: move/stop commands and walking along waypoints at a constant speed.</summary>
public sealed class SampleRules : IGameRules<SampleState>
{
    public const string ReasonUnknownUnit = "unknown unit";
    public const string ReasonUnreachable = "unreachable";

    private readonly IPathfinder _pathfinder;
    private readonly List<Vector2> _scratch = new();

    public SampleRules(IPathfinder pathfinder)
    {
        _pathfinder = pathfinder ?? throw new ArgumentNullException(nameof(pathfinder));
    }

    public void Apply(SampleState state, ICommand command, SimContext ctx)
    {
        switch (command)
        {
            case MoveCommand move:
                ApplyMove(state, move, ctx);
                break;
            case StopCommand stop:
                ApplyStop(state, stop, ctx);
                break;
        }
    }

    private void ApplyMove(SampleState state, MoveCommand move, SimContext ctx)
    {
        var unit = state.FindUnit(move.UnitId);
        if (unit is null)
        {
            ctx.Emit(new MoveRejected(move.UnitId, move.Target, ReasonUnknownUnit));
            return;
        }
        // Search into a scratch list so a failed search leaves the current move untouched.
        if (!_pathfinder.TryFindPath(unit.Position, move.Target, _scratch) || _scratch.Count == 0)
        {
            ctx.Emit(new MoveRejected(move.UnitId, move.Target, ReasonUnreachable));
            return;
        }
        unit.Path.Clear();
        unit.Path.AddRange(_scratch);
        unit.Destination = unit.Path[^1];
        ctx.Emit(new MoveStarted(unit.Id, unit.Path.ToArray()));
    }

    private static void ApplyStop(SampleState state, StopCommand stop, SimContext ctx)
    {
        var unit = state.FindUnit(stop.UnitId);
        if (unit is null || !unit.IsMoving) return;
        unit.Path.Clear();
        unit.Destination = null;
        ctx.Emit(new UnitStopped(unit.Id, unit.Position));
    }

    public void Step(SampleState state, SimContext ctx)
    {
        foreach (var unit in state.Units)
        {
            if (!unit.IsMoving) continue;
            var remaining = (float)(unit.Speed * ctx.TickSeconds);
            var pos = unit.Position;
            while (unit.Path.Count > 0)
            {
                var waypoint = unit.Path[0];
                var dist = Vector2.Distance(pos, waypoint);
                if (dist <= remaining)
                {
                    // Reach the waypoint exactly and carry the leftover distance to the next one.
                    pos = waypoint;
                    remaining -= dist;
                    unit.Path.RemoveAt(0);
                    continue;
                }
                pos += (waypoint - pos) * (remaining / dist);
                break;
            }
            unit.Position = pos;
            if (unit.Path.Count == 0)
            {
                unit.Destination = null;
                ctx.Emit(new UnitArrived(unit.Id, pos));
            }
        }
    }

    public bool IsBusy(SampleState state) => state.Units.Exists(u => u.IsMoving);
}
