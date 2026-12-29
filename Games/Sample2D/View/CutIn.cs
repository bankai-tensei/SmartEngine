using Godot;
using SmartEngine.Runtime;

namespace Sample2D.View;

/// <summary>Sena, large, on a slanted band across the screen, with speed lines and a few words.</summary>
internal partial class CutIn : Node2D
{
    private const float Half = 118, Slant = 34;

    private readonly Polygon2D _band;
    private readonly PaintNode _lines, _edge;
    private readonly Sprite2D _sena;
    private readonly Label _title, _small;
    private readonly double _stays;
    private double _time;

    /// <param name="stays">Seconds until it leaves. 0: it stays.</param>
    public CutIn(string picture, string title, string small, Color from, Color to, double stays, Vector2 face)
    {
        (_stays, Position) = (stays, new Vector2(640, 350));
        Vector2[] shape = [new(-700, -Half + Slant), new(700, -Half - Slant), new(700, Half - Slant), new(-700, Half + Slant)];
        _band = this.Add(new Polygon2D { Polygon = shape, VertexColors = [from, to, to, from], ClipChildren = ClipChildrenMode.AndDraw });
        _lines = _band.Add(new PaintNode { OnDraw = Lines });
        _sena = _band.Add(Art.Sprite(picture, 0.7f));
        _sena.Offset = -face; // the middle of her face is where the sprite is
        _edge = this.Add(new PaintNode { OnDraw = g =>
        {
            g.DrawLine(shape[0], shape[1], Colors.White, 6, true);
            g.DrawLine(shape[3], shape[2], Colors.White, 6, true);
        } });
        _title = Words(title, 62, new Vector2(-560, -62));
        _small = Words(small, 25, new Vector2(-556, 30));
        _Process(0);
    }

    private Label Words(string text, int size, Vector2 at)
    {
        var label = this.Add(new Label { Text = text, Position = at, Rotation = -0.048f });
        label.AddThemeFontOverride("font", size > 40 ? Art.Large : Art.Bold);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Colors.White);
        label.AddThemeColorOverride("font_outline_color", Art.Ink);
        label.AddThemeConstantOverride("outline_size", size / 4);
        return label;
    }

    private void Lines(PaintNode g)
    {
        for (int i = 0; i < 34; i++)
        {
            float seed = Mathf.PosMod(Mathf.Sin(i * 91.7f) * 4375.5f, 1), y = -Half - 30 + (2 * Half + 60) * i / 33f;
            float x = 900 - Mathf.PosMod((float)_time * (1500 + 1300 * seed) + seed * 2400, 2400), length = 180 + 420 * seed;
            g.DrawLine(new Vector2(x, y), new Vector2(x + length, y - length * Slant / 700), new Color(1, 1, 1, 0.10f + 0.22f * seed), 2 + 5 * seed);
        }
    }

    private static float Out(float t) => 1 - Mathf.Pow(1 - Mathf.Clamp(t, 0, 1), 4);

    public override void _Process(double delta)
    {
        _time += delta;
        float t = (float)_time, open = Out(t / 0.22f), close = _stays > 0 ? Mathf.Clamp((t - (float)_stays) / 0.2f, 0, 1) : 0;
        _band.Scale = _edge.Scale = new Vector2(1, open * (1 - close * close));
        _sena.Position = new Vector2(330 + 520 * (1 - Out(t / 0.4f)) - t * 9 + 500 * close * close, -14);
        _title.Position = _title.Position with { X = -560 - 500 * (1 - Out((t - 0.08f) / 0.35f)) + t * 7 - 700 * close * close };
        _small.Position = _small.Position with { X = -556 - 600 * (1 - Out((t - 0.16f) / 0.35f)) + t * 7 - 700 * close * close };
        _lines.QueueRedraw();
        if (close >= 1) QueueFree();
    }
}
