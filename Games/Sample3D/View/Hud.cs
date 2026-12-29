using Godot;
using Sample3D.Core;
using SmartEngine.Runtime;

namespace Sample3D.View;

/// <summary>Hearts, coin counter, time, controls and the big message in the middle.</summary>
internal sealed class Hud
{
    private readonly HudIcons _icons;
    private readonly Label _coins, _time, _title, _subtitle;
    private readonly Control _message;

    public Hud(Node root)
    {
        var layer = root.AddHud();
        _icons = layer.Add(new HudIcons());
        _icons.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _coins = Text(layer, 30, new Vector2(0, 22), HorizontalAlignment.Right, 1256);
        _time = Text(layer, 22, new Vector2(0, 26), HorizontalAlignment.Center, 1280);
        var help = Text(layer, 17, new Vector2(0, 682), HorizontalAlignment.Center, 1280);
        help.Text = "WASD / left stick: run     Space / A: jump (hold for higher)     Mouse / right stick: camera     R: restart     Esc: menu";
        help.Modulate = new Color(1, 1, 1, 0.85f);

        _message = layer.Add(new Control());
        var band = _message.Add(new ColorRect { Color = new Color(0.07f, 0.1f, 0.28f, 0.72f), Position = new Vector2(0, 500), Size = new Vector2(1280, 150) });
        band.MouseFilter = Control.MouseFilterEnum.Ignore;
        _title = Text(_message, 62, new Vector2(0, 508), HorizontalAlignment.Center, 1280);
        _subtitle = Text(_message, 24, new Vector2(0, 596), HorizontalAlignment.Center, 1280);
    }

    private static Label Text(Node parent, int size, Vector2 position, HorizontalAlignment align, float width)
    {
        var label = parent.AddLabel("", position, size);
        label.HorizontalAlignment = align;
        label.Size = new Vector2(width, 0);
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        label.AddThemeColorOverride("font_outline_color", new Color(0.07f, 0.1f, 0.28f));
        label.AddThemeConstantOverride("outline_size", Math.Max(6, size / 4));
        return label;
    }

    public void Update(Sample3DState state)
    {
        _icons.Show(state.Player.Health);
        _coins.Text = $"{state.CoinsTaken} / {state.Coins.Count}";
        if (state.Phase == Phase.Playing) _time.Text = Clock(state.Clock);
        _message.Visible = state.Phase != Phase.Playing;
        if (state.Phase == Phase.Cleared)
        {
            _title.Text = "STAGE CLEAR!";
            _subtitle.Text = $"Time {_time.Text}     Coins {state.CoinsTaken} / {state.Coins.Count}     Press R to play again";
        }
        else if (state.Phase == Phase.GameOver)
        {
            _title.Text = "GAME OVER";
            _subtitle.Text = "Press R to try again";
        }
    }

    public static string Clock(long ticks)
    {
        long hundredths = ticks * 100 / Tuning.TicksPerSecond;
        return $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
    }
}

/// <summary>Hearts on the left and the coin next to the counter.</summary>
internal partial class HudIcons : Control
{
    private static readonly Color Outline = new(0.07f, 0.1f, 0.28f);
    private int _health = -1;

    public HudIcons() => MouseFilter = MouseFilterEnum.Ignore;

    public void Show(int health)
    {
        if (health == _health) return;
        _health = health;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int i = 0; i < Tuning.MaxHealth; i++)
        {
            var at = new Vector2(48 + i * 50, 44);
            DrawColoredPolygon(Heart(at, 23), Outline);
            DrawColoredPolygon(Heart(at, 18), i < _health ? new Color(1, 0.29f, 0.35f) : new Color(0.32f, 0.36f, 0.55f));
            if (i < _health) DrawCircle(at + new Vector2(-8, -7), 3.5f, new Color(1, 0.8f, 0.82f), antialiased: true);
        }
        var coin = new Vector2(1118, 44);
        DrawCircle(coin, 20, Outline, antialiased: true);
        DrawCircle(coin, 16, new Color(1, 0.76f, 0.18f), antialiased: true);
        DrawArc(coin, 11, 0, Mathf.Tau, 32, new Color(0.85f, 0.52f, 0.05f), 2.5f, true);
    }

    private static Vector2[] Heart(Vector2 center, float size)
    {
        var points = new Vector2[40];
        for (int i = 0; i < points.Length; i++)
        {
            float t = i * Mathf.Tau / points.Length, s = Mathf.Sin(t);
            points[i] = center + new Vector2(16 * s * s * s,
                -(13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t))) * size / 17;
        }
        return points;
    }
}
