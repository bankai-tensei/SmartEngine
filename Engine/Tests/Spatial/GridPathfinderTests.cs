using System.Numerics;
using SmartEngine.Core.Spatial2D;

namespace SmartEngine.Tests.Spatial;

public class GridPathfinderTests
{
    private static readonly double Sqrt2 = Math.Sqrt(2);

    private static double CellPathLength(List<Cell> cells)
    {
        double len = 0;
        for (int i = 1; i < cells.Count; i++)
        {
            int dx = Math.Abs(cells[i].X - cells[i - 1].X), dy = Math.Abs(cells[i].Y - cells[i - 1].Y);
            len += dx + dy == 2 ? Sqrt2 : 1.0;
        }
        return len;
    }

    /// <summary>Asserts every step is a legal move: adjacent, walkable, and no corner cutting.</summary>
    private static void AssertValidCellPath(GridMap map, List<Cell> cells, Cell start, Cell goal)
    {
        Assert.Equal(start, cells[0]);
        Assert.Equal(goal, cells[^1]);
        for (int i = 1; i < cells.Count; i++)
        {
            Cell a = cells[i - 1], b = cells[i];
            int dx = b.X - a.X, dy = b.Y - a.Y;
            Assert.True(Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1 && (dx != 0 || dy != 0), $"non-adjacent step {a} -> {b}");
            Assert.True(map.IsWalkable(b), $"step into blocked cell {b}");
            if (dx != 0 && dy != 0)
            {
                Assert.True(map.IsWalkable(new Cell(a.X + dx, a.Y)), $"corner cut at {a} -> {b}");
                Assert.True(map.IsWalkable(new Cell(a.X, a.Y + dy)), $"corner cut at {a} -> {b}");
            }
        }
    }

    /// <summary>Reference shortest path length: plain Dijkstra over the same move rules.</summary>
    private static double? DijkstraLength(GridMap map, Cell start, Cell goal)
    {
        var dist = new Dictionary<Cell, double> { [start] = 0 };
        var done = new HashSet<Cell>();
        var pq = new PriorityQueue<Cell, double>();
        pq.Enqueue(start, 0);
        while (pq.TryDequeue(out var c, out var d))
        {
            if (!done.Add(c)) continue;
            if (c == goal) return d;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new Cell(c.X + dx, c.Y + dy);
                if (!map.IsWalkable(n)) continue;
                if (dx != 0 && dy != 0 && (!map.IsWalkable(new Cell(c.X + dx, c.Y)) || !map.IsWalkable(new Cell(c.X, c.Y + dy)))) continue;
                double nd = d + (dx != 0 && dy != 0 ? Sqrt2 : 1.0);
                if (!dist.TryGetValue(n, out var old) || nd < old)
                {
                    dist[n] = nd;
                    pq.Enqueue(n, nd);
                }
            }
        }
        return null;
    }

    [Fact]
    public void StraightLine_SingleWaypointIsExactGoal()
    {
        var map = new GridMap(6, 3);
        var pf = new GridPathfinder(map);
        var path = new List<Vector2>();

        Assert.True(pf.TryFindPath(new Vector2(0.5f, 1.5f), new Vector2(5.2f, 1.7f), path));
        Assert.Equal(new[] { new Vector2(5.2f, 1.7f) }, path);

        Assert.True(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(2.5f, 2.5f), path)); // pure diagonal
        Assert.Equal(new[] { new Vector2(2.5f, 2.5f) }, path);
    }

    [Fact]
    public void AroundWall_WaypointsAtTurnsThenGoal()
    {
        var map = GridMap.FromRows(new[]
        {
            ".....",
            ".###.",
            ".....",
        });
        var pf = new GridPathfinder(map);
        var path = new List<Vector2>();

        Assert.True(pf.TryFindPath(new Vector2(0.5f, 1.5f), new Vector2(4.5f, 1.5f), path));
        Assert.Equal(3, path.Count);
        // Either over the top (y = 0.5) or under the bottom (y = 2.5); both are optimal (length 6).
        Assert.Equal(path[0].Y, path[1].Y);
        Assert.Contains(path[0].Y, new[] { 0.5f, 2.5f });
        Assert.Equal(new Vector2(0.5f, path[0].Y), path[0]);
        Assert.Equal(new Vector2(4.5f, path[0].Y), path[1]);
        Assert.Equal(new Vector2(4.5f, 1.5f), path[2]);

        var cells = new List<Cell>();
        Assert.True(pf.TryFindCells(new Cell(0, 1), new Cell(4, 1), cells));
        Assert.Equal(6.0, CellPathLength(cells), 9);
        AssertValidCellPath(map, cells, new Cell(0, 1), new Cell(4, 1));
    }

    [Fact]
    public void CellSize_ScalesWaypoints()
    {
        var map = GridMap.FromRows(new[] { "...", "##.", "..." }, 2f);
        var pf = new GridPathfinder(map);
        var path = new List<Vector2>();
        Assert.True(pf.TryFindPath(new Vector2(1f, 1f), new Vector2(0.5f, 5.5f), path));
        // (0,0) -> (2,0) -> (2,2) -> (0,2): turns at (2,0) and (2,2).
        Assert.Equal(new[] { new Vector2(5f, 1f), new Vector2(5f, 5f), new Vector2(0.5f, 5.5f) }, path);
    }

    [Fact]
    public void NoCornerCutting()
    {
        var pf = new GridPathfinder(GridMap.FromRows(new[] { "..", "#." }));
        var cells = new List<Cell>();
        Assert.True(pf.TryFindCells(new Cell(0, 0), new Cell(1, 1), cells));
        Assert.Equal(new[] { new Cell(0, 0), new Cell(1, 0), new Cell(1, 1) }, cells);

        var diagonalOnly = new GridPathfinder(GridMap.FromRows(new[] { ".#", "#." }));
        Assert.False(diagonalOnly.TryFindCells(new Cell(0, 0), new Cell(1, 1), cells));
        Assert.Empty(cells);
    }

    [Fact]
    public void Unreachable_ReturnsFalseAndEmptyPath()
    {
        var map = GridMap.FromRows(new[]
        {
            "..#..",
            "..#..",
            "..#..",
        });
        var pf = new GridPathfinder(map);
        var path = new List<Vector2> { new(9, 9) };
        Assert.False(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(4.5f, 2.5f), path));
        Assert.Empty(path);
    }

    [Fact]
    public void BlockedOrOutOfBoundsGoal_ReturnsFalseAndEmptyPath()
    {
        var map = GridMap.FromRows(new[] { "...", ".#.", "..." });
        var pf = new GridPathfinder(map);
        var path = new List<Vector2> { new(9, 9) };

        Assert.False(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(1.5f, 1.5f), path));
        Assert.Empty(path);

        path.Add(new Vector2(9, 9));
        Assert.False(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(3.5f, 0.5f), path));
        Assert.Empty(path);

        Assert.False(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f), path));
        Assert.Empty(path);
    }

    [Fact]
    public void SameCell_PathIsJustGoal()
    {
        var pf = new GridPathfinder(new GridMap(3, 3));
        var path = new List<Vector2>();
        Assert.True(pf.TryFindPath(new Vector2(1.1f, 1.2f), new Vector2(1.9f, 1.8f), path));
        Assert.Equal(new[] { new Vector2(1.9f, 1.8f) }, path);

        var cells = new List<Cell>();
        Assert.True(pf.TryFindCells(new Cell(2, 2), new Cell(2, 2), cells));
        Assert.Equal(new[] { new Cell(2, 2) }, cells);
    }

    [Fact]
    public void StartInBlockedCell_IsAllowed()
    {
        var map = GridMap.FromRows(new[] { "...", ".#.", "..." });
        var pf = new GridPathfinder(map);
        var cells = new List<Cell>();
        Assert.True(pf.TryFindCells(new Cell(1, 1), new Cell(1, 0), cells));
        Assert.Equal(new[] { new Cell(1, 1), new Cell(1, 0) }, cells);
    }

    public static IEnumerable<object[]> HandCheckedMaps()
    {
        // map rows, start, goal, optimal length
        yield return new object[] { new[] { ".....", ".....", "....." }, 0, 0, 4, 2, 2 + 2 * Math.Sqrt(2) };
        yield return new object[] { new[] { ".....", ".###.", "....." }, 0, 1, 4, 1, 6.0 };
        // U-turn: diagonals around the wall end are forbidden (no corner cutting).
        yield return new object[] { new[] { ".....", "####.", "....." }, 0, 0, 0, 2, 10.0 };
        // Gap in a wall: the gap (3,2) can only be entered/left orthogonally.
        // (0,0) -> (3,1): sqrt2 + 2; -> (3,2) -> (3,3): 2; -> (6,3): 3. Total 7 + sqrt2.
        yield return new object[] { new[] { ".......", ".......", "###.###", "......." }, 0, 0, 6, 3, 7 + Math.Sqrt(2) };
        yield return new object[] { new[] { "..", "#." }, 0, 0, 1, 1, 2.0 };
    }

    [Theory]
    [MemberData(nameof(HandCheckedMaps))]
    public void OptimalLength_HandChecked(string[] rows, int sx, int sy, int gx, int gy, double expected)
    {
        var map = GridMap.FromRows(rows);
        var pf = new GridPathfinder(map);
        var cells = new List<Cell>();
        Assert.True(pf.TryFindCells(new Cell(sx, sy), new Cell(gx, gy), cells));
        AssertValidCellPath(map, cells, new Cell(sx, sy), new Cell(gx, gy));
        Assert.Equal(expected, CellPathLength(cells), 9);
    }

    [Fact]
    public void OptimalLength_MatchesDijkstra_OnRandomMaps()
    {
        var rng = new Random(12345);
        var cells = new List<Cell>();
        for (int trial = 0; trial < 200; trial++)
        {
            int w = rng.Next(2, 16), h = rng.Next(2, 16);
            var map = new GridMap(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (rng.NextDouble() < 0.3) map.SetWalkable(new Cell(x, y), false);
            var pf = new GridPathfinder(map);

            for (int q = 0; q < 5; q++)
            {
                var start = new Cell(rng.Next(w), rng.Next(h));
                var goal = new Cell(rng.Next(w), rng.Next(h));
                if (!map.IsWalkable(start)) continue;
                double? reference = map.IsWalkable(goal) ? DijkstraLength(map, start, goal) : null;
                bool found = pf.TryFindCells(start, goal, cells);
                Assert.Equal(reference.HasValue, found);
                if (!found) continue;
                AssertValidCellPath(map, cells, start, goal);
                Assert.Equal(reference!.Value, CellPathLength(cells), 9);
            }
        }
    }

    [Fact]
    public void Deterministic_SameQueryGivesIdenticalPath()
    {
        // Open field: many equal-cost paths, so tie-breaking decides the result.
        var map = new GridMap(20, 20);
        map.SetWalkable(new Cell(10, 10), false);
        map.SetWalkable(new Cell(5, 12), false);
        var start = new Vector2(0.5f, 0.5f);
        var goal = new Vector2(17.3f, 13.9f);

        var pf = new GridPathfinder(map);
        var first = new List<Vector2>();
        Assert.True(pf.TryFindPath(start, goal, first));

        // Interleave another query so reused buffers are exercised.
        var other = new List<Vector2>();
        Assert.True(pf.TryFindPath(new Vector2(19.5f, 0.5f), new Vector2(0.5f, 19.5f), other));

        var second = new List<Vector2>();
        Assert.True(pf.TryFindPath(start, goal, second));
        Assert.Equal(first, second);

        var third = new List<Vector2>();
        Assert.True(new GridPathfinder(map).TryFindPath(start, goal, third));
        Assert.Equal(first, third);
    }

    [Fact]
    public void MapEditsBetweenCalls_AreSeen()
    {
        var map = new GridMap(5, 1);
        var pf = new GridPathfinder(map);
        var path = new List<Vector2>();
        Assert.True(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(4.5f, 0.5f), path));

        map.SetWalkable(new Cell(2, 0), false);
        Assert.False(pf.TryFindPath(new Vector2(0.5f, 0.5f), new Vector2(4.5f, 0.5f), path));

        map.Rows = new List<string> { "......", "..#...", "......" };
        Assert.True(pf.TryFindPath(new Vector2(0.5f, 1.5f), new Vector2(5.5f, 1.5f), path));
        Assert.Equal(new Vector2(5.5f, 1.5f), path[^1]);
    }
}
