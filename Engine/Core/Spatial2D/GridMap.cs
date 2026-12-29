using System.Numerics;

namespace SmartEngine.Core.Spatial2D;

/// <summary>Integer grid cell.</summary>
public readonly record struct Cell(int X, int Y);

/// <summary>
/// Walkability grid. Cell (x, y) covers world rectangle [x*CellSize, (x+1)*CellSize) × [y*CellSize, (y+1)*CellSize).
/// Serializable as plain data (Width, Height, CellSize, Rows) so it can live in game state.
/// </summary>
public sealed class GridMap
{
    private int _width;
    private int _height;
    private float _cellSize = 1f;
    private bool[] _blocked = [];

    /// <summary>For deserialization.</summary>
    public GridMap() { }

    public GridMap(int width, int height, float cellSize = 1f)
    {
        ValidateDimension(width, nameof(width));
        ValidateDimension(height, nameof(height));
        CellSize = cellSize;
        _width = width;
        _height = height;
        _blocked = new bool[width * height];
    }

    /// <summary>Builds from text rows: '#' = blocked, anything else = walkable. Row 0 is y = 0.
    /// All rows must have equal length.</summary>
    public static GridMap FromRows(IReadOnlyList<string> rows, float cellSize = 1f)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var map = new GridMap { CellSize = cellSize };
        map.LoadRows(rows);
        return map;
    }

    /// <summary>Setting it resizes the grid, keeping existing cells; new cells are walkable.</summary>
    public int Width
    {
        get => _width;
        set { ValidateDimension(value, nameof(Width)); Resize(value, _height); }
    }

    /// <summary>Setting it resizes the grid, keeping existing cells; new cells are walkable.</summary>
    public int Height
    {
        get => _height;
        set { ValidateDimension(value, nameof(Height)); Resize(_width, value); }
    }

    public float CellSize
    {
        get => _cellSize;
        set
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(CellSize), value, "Cell size must be positive and finite.");
            _cellSize = value;
        }
    }

    /// <summary>Serialized form: one string per row, '#' blocked, '.' walkable. Setting it rebuilds the grid.</summary>
    public List<string> Rows
    {
        get
        {
            var rows = new List<string>(_height);
            var buf = new char[_width];
            for (int y = 0; y < _height; y++)
            {
                int o = y * _width;
                for (int x = 0; x < _width; x++) buf[x] = _blocked[o + x] ? '#' : '.';
                rows.Add(new string(buf));
            }
            return rows;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            LoadRows(value);
        }
    }

    public bool InBounds(Cell c) => (uint)c.X < (uint)_width && (uint)c.Y < (uint)_height;

    /// <summary>False for out-of-bounds cells.</summary>
    public bool IsWalkable(Cell c) => InBounds(c) && !_blocked[c.Y * _width + c.X];

    public void SetWalkable(Cell c, bool walkable)
    {
        if (!InBounds(c)) throw new ArgumentOutOfRangeException(nameof(c), c, "Cell is outside the grid.");
        _blocked[c.Y * _width + c.X] = !walkable;
    }

    public Cell WorldToCell(Vector2 world) =>
        new((int)MathF.Floor(world.X / _cellSize), (int)MathF.Floor(world.Y / _cellSize));

    public Vector2 CellCenter(Cell c) => new((c.X + 0.5f) * _cellSize, (c.Y + 0.5f) * _cellSize);

    private void LoadRows(IReadOnlyList<string> rows)
    {
        int height = rows.Count;
        if (height == 0)
        {
            // Keep Width so an N×0 grid survives a round trip.
            _height = 0;
            _blocked = [];
            return;
        }

        int width = rows[0]?.Length ?? throw new ArgumentException("Row 0 is null.", nameof(rows));
        var blocked = new bool[width * height];
        for (int y = 0; y < height; y++)
        {
            string row = rows[y] ?? throw new ArgumentException($"Row {y} is null.", nameof(rows));
            if (row.Length != width)
                throw new ArgumentException($"Row {y} has length {row.Length}, expected {width} (all rows must have equal length).", nameof(rows));
            for (int x = 0; x < width; x++) blocked[y * width + x] = row[x] == '#';
        }
        _width = width;
        _height = height;
        _blocked = blocked;
    }

    private void Resize(int width, int height)
    {
        if (width == _width && height == _height) return;
        var blocked = new bool[width * height];
        int w = Math.Min(width, _width), h = Math.Min(height, _height);
        for (int y = 0; y < h; y++)
            Array.Copy(_blocked, y * _width, blocked, y * width, w);
        _width = width;
        _height = height;
        _blocked = blocked;
    }

    private static void ValidateDimension(int value, string name)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(name, value, "Grid dimensions must be non-negative.");
    }
}
