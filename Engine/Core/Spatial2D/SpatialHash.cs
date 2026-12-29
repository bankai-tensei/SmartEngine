using System.Numerics;
using SmartEngine.Core.Spatial;

namespace SmartEngine.Core.Spatial2D;

/// <summary>Uniform-grid spatial hash implementing <see cref="ISpatialQuery"/>.</summary>
public sealed class SpatialHash : ISpatialQuery
{
    private readonly float _bucketSize;
    private readonly Dictionary<long, List<int>> _buckets = [];
    private readonly Dictionary<int, Entry> _entries = [];
    private readonly Stack<List<int>> _pool = [];

    private readonly record struct Entry(Vector2 Position, long Key);

    public SpatialHash(float bucketSize)
    {
        if (!(bucketSize > 0f) || float.IsInfinity(bucketSize))
            throw new ArgumentOutOfRangeException(nameof(bucketSize), bucketSize, "Bucket size must be positive and finite.");
        _bucketSize = bucketSize;
    }

    public void Set(int id, Vector2 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y))
            throw new ArgumentException("Position must be finite.", nameof(position));
        long key = Key(BucketCoord(position.X), BucketCoord(position.Y));
        if (_entries.TryGetValue(id, out var old))
        {
            if (old.Key != key)
            {
                RemoveFromBucket(old.Key, id);
                AddToBucket(key, id);
            }
        }
        else
        {
            AddToBucket(key, id);
        }
        _entries[id] = new Entry(position, key);
    }

    public void Remove(int id)
    {
        if (_entries.Remove(id, out var old)) RemoveFromBucket(old.Key, id);
    }

    public void Clear()
    {
        foreach (var list in _buckets.Values)
        {
            list.Clear();
            _pool.Push(list);
        }
        _buckets.Clear();
        _entries.Clear();
    }

    public void QueryCircle(Vector2 center, float radius, List<int> results)
    {
        ArgumentNullException.ThrowIfNull(results);
        results.Clear();
        if (!(radius >= 0f) || _entries.Count == 0) return;
        if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) return;
        float r2 = radius * radius;

        // Bucket range, padded by one bucket on each side to absorb float rounding at borders.
        long x0 = ClampBucket((center.X - (double)radius) / _bucketSize) - 1;
        long x1 = ClampBucket((center.X + (double)radius) / _bucketSize) + 1;
        long y0 = ClampBucket((center.Y - (double)radius) / _bucketSize) - 1;
        long y1 = ClampBucket((center.Y + (double)radius) / _bucketSize) + 1;
        double span = (double)(x1 - x0 + 1) * (y1 - y0 + 1);

        if (span > _buckets.Count)
        {
            // Large query: scanning every entry is cheaper than walking the bucket range.
            foreach (var (id, e) in _entries)
                if (Vector2.DistanceSquared(e.Position, center) <= r2) results.Add(id);
        }
        else
        {
            for (long by = y0; by <= y1; by++)
            for (long bx = x0; bx <= x1; bx++)
            {
                if (!_buckets.TryGetValue(Key((int)bx, (int)by), out var list)) continue;
                foreach (int id in list)
                    if (Vector2.DistanceSquared(_entries[id].Position, center) <= r2) results.Add(id);
            }
        }
        results.Sort();
    }

    // Bucket coords are clamped to [int.MinValue + 2, int.MaxValue - 2] (far-away points share the edge buckets;
    // the exact distance test still filters them), so the padded query range always fits in an int.
    private int BucketCoord(float v) => ClampBucket(v / (double)_bucketSize);

    private static int ClampBucket(double scaled) =>
        double.IsNaN(scaled) ? 0 : (int)Math.Clamp(Math.Floor(scaled), int.MinValue + 2.0, int.MaxValue - 2.0);

    private static long Key(int bx, int by) => ((long)bx << 32) | (uint)by;

    private void AddToBucket(long key, int id)
    {
        if (!_buckets.TryGetValue(key, out var list))
        {
            list = _pool.Count > 0 ? _pool.Pop() : new List<int>();
            _buckets.Add(key, list);
        }
        list.Add(id);
    }

    private void RemoveFromBucket(long key, int id)
    {
        var list = _buckets[key];
        list.Remove(id);
        if (list.Count == 0)
        {
            _buckets.Remove(key);
            _pool.Push(list);
        }
    }
}
