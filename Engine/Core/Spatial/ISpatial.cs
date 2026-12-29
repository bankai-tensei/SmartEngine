using System.Numerics;

namespace SmartEngine.Core.Spatial;

/// <summary>
/// Path search boundary. 2D games use <see cref="SmartEngine.Core.Spatial2D.GridPathfinder"/> (pure C#, in Core);
/// 3D games implement this in their Godot runtime on top of NavigationServer3D. Tests use a fake.
/// Coordinates are world units.
/// </summary>
public interface IPathfinder
{
    /// <summary>Finds a path from <paramref name="start"/> to <paramref name="goal"/>. On success clears and fills
    /// <paramref name="path"/> with waypoints after the start, the last one being exactly <paramref name="goal"/>,
    /// and returns true. Returns false (path left empty) if the goal is blocked or unreachable.</summary>
    bool TryFindPath(Vector2 start, Vector2 goal, List<Vector2> path);
}

/// <summary>
/// Proximity query boundary (spatial hash in 2D; PhysicsServer queries in a future 3D runtime). Entities are ints.
/// Results are always sorted by ascending id so rules stay deterministic.
/// </summary>
public interface ISpatialQuery
{
    /// <summary>Inserts or moves an entity.</summary>
    void Set(int id, Vector2 position);

    void Remove(int id);

    void Clear();

    /// <summary>Clears <paramref name="results"/> and fills it with ids within <paramref name="radius"/>
    /// (inclusive) of <paramref name="center"/>, ascending.</summary>
    void QueryCircle(Vector2 center, float radius, List<int> results);
}
