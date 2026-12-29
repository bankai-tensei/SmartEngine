using System.Numerics;
using SmartEngine.Core.Spatial;

namespace SmartEngine.TestKit;

/// <summary>Fake pathfinder: always succeeds with a straight line (single waypoint = goal).</summary>
public sealed class StraightLinePathfinder : IPathfinder
{
    public bool TryFindPath(Vector2 start, Vector2 goal, List<Vector2> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        path.Clear();
        path.Add(goal);
        return true;
    }
}

/// <summary>Fake spatial query: brute force over a dictionary. Reference implementation for tests.</summary>
public sealed class BruteForceSpatialQuery : ISpatialQuery
{
    private readonly Dictionary<int, Vector2> _positions = [];

    public void Set(int id, Vector2 position) => _positions[id] = position;

    public void Remove(int id) => _positions.Remove(id);

    public void Clear() => _positions.Clear();

    public void QueryCircle(Vector2 center, float radius, List<int> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        float r2 = radius * radius;
        if (!(radius >= 0f)) return;
        foreach (var (id, p) in _positions)
            if (Vector2.DistanceSquared(p, center) <= r2) results.Add(id);
        results.Sort();
    }
}
