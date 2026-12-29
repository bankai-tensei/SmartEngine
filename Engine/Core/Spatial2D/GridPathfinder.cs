using System.Numerics;
using SmartEngine.Core.Spatial;

namespace SmartEngine.Core.Spatial2D;

/// <summary>
/// A* on a <see cref="GridMap"/>: 8 directions, no corner cutting (diagonal needs both orthogonal neighbours
/// walkable), octile heuristic, deterministic tie-breaking. Waypoints are cell centres with collinear points
/// removed; the final waypoint is the exact goal. A start inside a blocked cell is allowed (it searches from that
/// cell); a goal in a blocked or out-of-bounds cell fails.
/// </summary>
/// <remarks>
/// Not thread-safe: search buffers are reused across calls. The map may be edited (or resized) between calls.
/// A start outside the grid fails. Ties in f are broken by smaller h, then by insertion order.
/// </remarks>
public sealed class GridPathfinder : IPathfinder
{
    private const double Sqrt2 = 1.4142135623730951;

    // Neighbour order is fixed: it is part of the deterministic tie-breaking.
    private static readonly int[] Dx = [1, 0, -1, 0, 1, -1, -1, 1];
    private static readonly int[] Dy = [0, 1, 0, -1, 1, 1, -1, -1];

    private readonly GridMap _map;
    private readonly List<Cell> _cellBuffer = [];

    // Per-cell search state, valid only where _stamp[i] == _generation.
    private double[] _g = [];
    private int[] _parent = [];
    private uint[] _stamp = [];
    private bool[] _closed = [];
    private uint _generation;

    private HeapNode[] _heap = new HeapNode[64];
    private int _heapCount;
    private long _counter;

    public GridPathfinder(GridMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        _map = map;
    }

    public bool TryFindPath(Vector2 start, Vector2 goal, List<Vector2> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        path.Clear();
        if (!TryFindCells(_map.WorldToCell(start), _map.WorldToCell(goal), _cellBuffer)) return false;

        var cells = _cellBuffer;
        for (int i = 1; i < cells.Count - 1; i++)
        {
            Cell prev = cells[i - 1], cur = cells[i], next = cells[i + 1];
            bool collinear = cur.X - prev.X == next.X - cur.X && cur.Y - prev.Y == next.Y - cur.Y;
            if (!collinear) path.Add(_map.CellCenter(cur));
        }
        path.Add(goal);
        return true;
    }

    /// <summary>Cell-level search; fills <paramref name="cells"/> from start to goal inclusive.</summary>
    public bool TryFindCells(Cell start, Cell goal, List<Cell> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        cells.Clear();
        if (!_map.IsWalkable(goal) || !_map.InBounds(start)) return false;
        if (start == goal)
        {
            cells.Add(goal);
            return true;
        }

        int width = _map.Width;
        EnsureCapacity(width * _map.Height);
        NextGeneration();
        _heapCount = 0;
        _counter = 0;

        int startIndex = start.Y * width + start.X;
        int goalIndex = goal.Y * width + goal.X;
        Touch(startIndex, 0.0, -1);
        Push(startIndex, Heuristic(start.X, start.Y, goal.X, goal.Y), Heuristic(start.X, start.Y, goal.X, goal.Y));

        while (_heapCount > 0)
        {
            HeapNode node = Pop();
            int index = node.Index;
            if (_closed[index]) continue; // stale duplicate
            _closed[index] = true;
            if (index == goalIndex)
            {
                BuildCells(goalIndex, width, cells);
                return true;
            }

            int x = index % width, y = index / width;
            double g = _g[index];
            for (int d = 0; d < 8; d++)
            {
                int nx = x + Dx[d], ny = y + Dy[d];
                var n = new Cell(nx, ny);
                if (!_map.IsWalkable(n)) continue;
                bool diagonal = d >= 4;
                if (diagonal && (!_map.IsWalkable(new Cell(nx, y)) || !_map.IsWalkable(new Cell(x, ny)))) continue;

                int ni = ny * width + nx;
                bool seen = _stamp[ni] == _generation;
                if (seen && _closed[ni]) continue;
                double ng = g + (diagonal ? Sqrt2 : 1.0);
                if (seen && ng >= _g[ni]) continue;

                Touch(ni, ng, index);
                double h = Heuristic(nx, ny, goal.X, goal.Y);
                Push(ni, ng + h, h);
            }
        }
        return false;
    }

    private static double Heuristic(int x0, int y0, int x1, int y1)
    {
        int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
        int min = Math.Min(dx, dy), max = Math.Max(dx, dy);
        return (max - min) + Sqrt2 * min;
    }

    private void BuildCells(int goalIndex, int width, List<Cell> cells)
    {
        for (int i = goalIndex; i >= 0; i = _parent[i]) cells.Add(new Cell(i % width, i / width));
        cells.Reverse();
    }

    private void EnsureCapacity(int size)
    {
        if (_g.Length >= size) return;
        _g = new double[size];
        _parent = new int[size];
        _stamp = new uint[size];
        _closed = new bool[size];
        _generation = 0;
    }

    private void NextGeneration()
    {
        if (++_generation == 0)
        {
            Array.Clear(_stamp);
            _generation = 1;
        }
    }

    private void Touch(int index, double g, int parent)
    {
        if (_stamp[index] != _generation)
        {
            _stamp[index] = _generation;
            _closed[index] = false;
        }
        _g[index] = g;
        _parent[index] = parent;
    }

    // ---- Binary min-heap ordered by (F, H, Order). Order is unique, so the ordering is total. ----

    private struct HeapNode
    {
        public double F;
        public double H;
        public long Order;
        public int Index;
    }

    private static bool Less(in HeapNode a, in HeapNode b)
    {
        if (a.F != b.F) return a.F < b.F;
        if (a.H != b.H) return a.H < b.H;
        return a.Order < b.Order;
    }

    private void Push(int index, double f, double h)
    {
        if (_heapCount == _heap.Length) Array.Resize(ref _heap, _heap.Length * 2);
        var node = new HeapNode { F = f, H = h, Order = _counter++, Index = index };
        int i = _heapCount++;
        while (i > 0)
        {
            int p = (i - 1) >> 1;
            if (!Less(node, _heap[p])) break;
            _heap[i] = _heap[p];
            i = p;
        }
        _heap[i] = node;
    }

    private HeapNode Pop()
    {
        HeapNode top = _heap[0];
        HeapNode last = _heap[--_heapCount];
        int i = 0;
        while (true)
        {
            int l = 2 * i + 1;
            if (l >= _heapCount) break;
            int r = l + 1;
            int c = r < _heapCount && Less(_heap[r], _heap[l]) ? r : l;
            if (!Less(_heap[c], last)) break;
            _heap[i] = _heap[c];
            i = c;
        }
        if (_heapCount > 0) _heap[i] = last;
        return top;
    }
}
