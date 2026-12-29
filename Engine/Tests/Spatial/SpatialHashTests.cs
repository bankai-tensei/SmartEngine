using System.Numerics;
using SmartEngine.Core.Spatial;
using SmartEngine.Core.Spatial2D;
using SmartEngine.TestKit;

namespace SmartEngine.Tests.Spatial;

public class SpatialHashTests
{
    [Fact]
    public void Basic_SetMoveRemoveClear()
    {
        var hash = new SpatialHash(4f);
        var results = new List<int> { 99 };

        hash.Set(3, new Vector2(1, 1));
        hash.Set(1, new Vector2(2, 1));
        hash.Set(2, new Vector2(50, 50));
        hash.QueryCircle(new Vector2(0, 0), 3f, results);
        Assert.Equal(new[] { 1, 3 }, results);

        hash.Set(2, new Vector2(0, 2)); // move into range
        hash.QueryCircle(new Vector2(0, 0), 3f, results);
        Assert.Equal(new[] { 1, 2, 3 }, results);

        hash.Remove(1);
        hash.Remove(12345); // unknown id is a no-op
        hash.QueryCircle(new Vector2(0, 0), 3f, results);
        Assert.Equal(new[] { 2, 3 }, results);

        hash.Clear();
        hash.QueryCircle(new Vector2(0, 0), 100f, results);
        Assert.Empty(results);

        hash.Set(7, new Vector2(-1, -1));
        hash.QueryCircle(new Vector2(0, 0), 2f, results);
        Assert.Equal(new[] { 7 }, results);
    }

    [Fact]
    public void Radius_IsInclusive_AcrossBucketBorders()
    {
        var hash = new SpatialHash(4f);
        var results = new List<int>();
        hash.Set(1, new Vector2(4, 0));  // exactly on a bucket border, exactly at the radius
        hash.Set(2, new Vector2(-4, 0));
        hash.Set(3, new Vector2(0, 4));
        hash.Set(4, new Vector2(0, -4));
        hash.Set(5, new Vector2(4.001f, 0));
        hash.QueryCircle(new Vector2(0, 0), 4f, results);
        Assert.Equal(new[] { 1, 2, 3, 4 }, results);

        hash.QueryCircle(new Vector2(4, 0), 0f, results); // zero radius hits exact position only
        Assert.Equal(new[] { 1 }, results);
    }

    [Fact]
    public void FakePathfinder_ReturnsGoal()
    {
        IPathfinder pf = new StraightLinePathfinder();
        var path = new List<Vector2> { new(1, 1), new(2, 2) };
        Assert.True(pf.TryFindPath(Vector2.Zero, new Vector2(3, 4), path));
        Assert.Equal(new[] { new Vector2(3, 4) }, path);
    }

    private static Vector2 RandomPoint(Random rng, float bucket)
    {
        switch (rng.Next(4))
        {
            case 0: // exactly on bucket corners/edges
                return new Vector2(rng.Next(-6, 7) * bucket, rng.Next(-6, 7) * bucket);
            case 1: // integer lattice (exact distances against integer radii)
                return new Vector2(rng.Next(-25, 26), rng.Next(-25, 26));
            default:
                return new Vector2((float)(rng.NextDouble() * 50 - 25), (float)(rng.NextDouble() * 50 - 25));
        }
    }

    [Theory]
    [InlineData(4f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(30f)]
    public void MatchesBruteForce_OnRandomData(float bucketSize)
    {
        var rng = new Random(20261207); // test-only randomness, fixed seed
        ISpatialQuery hash = new SpatialHash(bucketSize);
        ISpatialQuery brute = new BruteForceSpatialQuery();
        var expected = new List<int>();
        var actual = new List<int>();
        var live = new List<int>();

        for (int step = 0; step < 4000; step++)
        {
            int op = rng.Next(10);
            if (op < 4 || live.Count == 0)
            {
                int id = rng.Next(-50, 400); // includes negative ids; may also move an existing id
                var p = RandomPoint(rng, bucketSize);
                hash.Set(id, p);
                brute.Set(id, p);
                if (!live.Contains(id)) live.Add(id);
            }
            else if (op < 6)
            {
                int id = live[rng.Next(live.Count)];
                var p = RandomPoint(rng, bucketSize);
                hash.Set(id, p); // move
                brute.Set(id, p);
            }
            else if (op < 7)
            {
                int id = live[rng.Next(live.Count)];
                hash.Remove(id);
                brute.Remove(id);
                live.Remove(id);
            }
            else if (step % 1000 == 999)
            {
                hash.Clear();
                brute.Clear();
                live.Clear();
            }

            // Query after every operation.
            var c = RandomPoint(rng, bucketSize);
            float r = rng.Next(3) switch
            {
                0 => rng.Next(0, 12),                 // integer radius (exact hits on lattice points)
                1 => rng.Next(0, 4) * bucketSize,     // radius equal to bucket multiples
                _ => (float)(rng.NextDouble() * 15),
            };
            if (rng.Next(50) == 0) r = 200f; // huge query
            brute.QueryCircle(c, r, expected);
            hash.QueryCircle(c, r, actual);
            Assert.True(expected.SequenceEqual(actual),
                $"step {step}: center {c}, radius {r}: expected [{string.Join(",", expected)}] got [{string.Join(",", actual)}]");
        }
    }

    [Fact]
    public void Results_AreSortedAscending()
    {
        var hash = new SpatialHash(1f);
        var results = new List<int>();
        int[] ids = { 42, -3, 7, 1000, 0, 15 };
        for (int i = 0; i < ids.Length; i++) hash.Set(ids[i], new Vector2(i * 0.7f, -i * 0.3f));
        hash.QueryCircle(Vector2.Zero, 100f, results);
        Assert.Equal(ids.OrderBy(x => x), results);
        hash.QueryCircle(Vector2.Zero, 3f, results);
        Assert.Equal(results.OrderBy(x => x), results);
    }
}
