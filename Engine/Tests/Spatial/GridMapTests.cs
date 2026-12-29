using System.Numerics;
using System.Text.Json;
using SmartEngine.Core.Spatial2D;

namespace SmartEngine.Tests.Spatial;

public class GridMapTests
{
    [Fact]
    public void FromRows_ParsesBlockedAndWalkable()
    {
        var map = GridMap.FromRows(new[] { "..#", "#S.", });

        Assert.Equal(3, map.Width);
        Assert.Equal(2, map.Height);
        Assert.Equal(1f, map.CellSize);
        Assert.True(map.IsWalkable(new Cell(0, 0)));
        Assert.False(map.IsWalkable(new Cell(2, 0)));
        Assert.False(map.IsWalkable(new Cell(0, 1)));
        Assert.True(map.IsWalkable(new Cell(1, 1))); // anything but '#' is walkable
    }

    [Fact]
    public void Rows_RoundTrip_NormalisesToHashAndDot()
    {
        var map = GridMap.FromRows(new[] { "..#", "#S." }, 0.5f);
        Assert.Equal(new List<string> { "..#", "#.." }, map.Rows);

        var copy = GridMap.FromRows(map.Rows, map.CellSize);
        Assert.Equal(map.Rows, copy.Rows);
    }

    [Fact]
    public void Rows_Setter_Rebuilds()
    {
        var map = new GridMap(2, 2);
        map.Rows = new List<string> { "#..#", "....", ".##." };
        Assert.Equal(4, map.Width);
        Assert.Equal(3, map.Height);
        Assert.False(map.IsWalkable(new Cell(3, 0)));
        Assert.False(map.IsWalkable(new Cell(2, 2)));
        Assert.True(map.IsWalkable(new Cell(0, 2)));
    }

    [Fact]
    public void InconsistentRowLengths_Throw()
    {
        Assert.Throws<ArgumentException>(() => GridMap.FromRows(new[] { "...", ".." }));
        var map = new GridMap();
        Assert.Throws<ArgumentException>(() => map.Rows = new List<string> { "..", "..." });
    }

    [Fact]
    public void Constructor_AllWalkable_SetWalkableWorks()
    {
        var map = new GridMap(3, 2, 2f);
        Assert.Equal(new List<string> { "...", "..." }, map.Rows);
        map.SetWalkable(new Cell(1, 1), false);
        Assert.Equal(new List<string> { "...", ".#." }, map.Rows);
        map.SetWalkable(new Cell(1, 1), true);
        Assert.True(map.IsWalkable(new Cell(1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.SetWalkable(new Cell(3, 0), false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridMap(2, 2, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridMap(-1, 2));
    }

    public static IEnumerable<object[]> JsonOptions()
    {
        yield return new object[] { "default" };
        yield return new object[] { "camel" };
    }

    private static JsonSerializerOptions Options(string kind) => kind == "camel"
        ? new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }
        : new JsonSerializerOptions();

    [Theory]
    [MemberData(nameof(JsonOptions))]
    public void Json_RoundTrip(string kind)
    {
        var options = Options(kind);
        var map = GridMap.FromRows(new[] { ".#..", "..#.", "#..." }, 1.5f);

        string json = JsonSerializer.Serialize(map, options);
        Assert.Contains(kind == "camel" ? "\"rows\"" : "\"Rows\"", json);

        var back = JsonSerializer.Deserialize<GridMap>(json, options)!;
        Assert.Equal(map.Width, back.Width);
        Assert.Equal(map.Height, back.Height);
        Assert.Equal(map.CellSize, back.CellSize);
        Assert.Equal(map.Rows, back.Rows);
        Assert.Equal(json, JsonSerializer.Serialize(back, options));
    }

    private sealed record Holder(string Name, GridMap Map);

    [Theory]
    [MemberData(nameof(JsonOptions))]
    public void Json_RoundTrip_AsPartOfState(string kind)
    {
        var options = Options(kind);
        var state = new Holder("level1", GridMap.FromRows(new[] { "##", ".." }, 2f));
        var back = JsonSerializer.Deserialize<Holder>(JsonSerializer.Serialize(state, options), options)!;
        Assert.Equal("level1", back.Name);
        Assert.Equal(state.Map.Rows, back.Map.Rows);
        Assert.Equal(2f, back.Map.CellSize);
    }

    [Fact]
    public void Json_RowsBeforeDimensions_StillConsistent()
    {
        var back = JsonSerializer.Deserialize<GridMap>("{\"Rows\":[\"#..\",\"..#\"],\"CellSize\":3,\"Width\":3,\"Height\":2}")!;
        Assert.Equal(new List<string> { "#..", "..#" }, back.Rows);
        Assert.Equal(3f, back.CellSize);
    }

    [Fact]
    public void WorldToCell_And_CellCenter_WithCellSize()
    {
        var map = new GridMap(10, 10, 2f);

        Assert.Equal(new Cell(0, 0), map.WorldToCell(new Vector2(0f, 0f)));
        Assert.Equal(new Cell(0, 0), map.WorldToCell(new Vector2(1.99f, 1.99f)));
        Assert.Equal(new Cell(1, 0), map.WorldToCell(new Vector2(2f, 0.5f)));
        Assert.Equal(new Cell(1, 2), map.WorldToCell(new Vector2(3.9f, 5f)));
        Assert.Equal(new Cell(-1, -1), map.WorldToCell(new Vector2(-0.1f, -2f)));
        Assert.Equal(new Cell(-2, 0), map.WorldToCell(new Vector2(-2.1f, 0f)));

        Assert.Equal(new Vector2(1f, 1f), map.CellCenter(new Cell(0, 0)));
        Assert.Equal(new Vector2(3f, 5f), map.CellCenter(new Cell(1, 2)));
        Assert.Equal(new Cell(7, 3), map.WorldToCell(map.CellCenter(new Cell(7, 3))));
    }

    [Fact]
    public void Bounds()
    {
        var map = new GridMap(3, 2);
        Assert.True(map.InBounds(new Cell(0, 0)));
        Assert.True(map.InBounds(new Cell(2, 1)));
        Assert.False(map.InBounds(new Cell(3, 0)));
        Assert.False(map.InBounds(new Cell(0, 2)));
        Assert.False(map.InBounds(new Cell(-1, 0)));
        Assert.False(map.InBounds(new Cell(0, -1)));
        Assert.False(map.IsWalkable(new Cell(-1, 0)));
        Assert.False(map.IsWalkable(new Cell(3, 1)));
    }
}
