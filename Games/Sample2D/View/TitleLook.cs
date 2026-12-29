using Godot;
using SmartEngine.Runtime;

namespace Sample2D.View;

/// <summary>The title screen: Sena before a turning magic circle, in a wind full of petals.</summary>
internal static class TitleLook
{
    public static Control Build(MenuScreen screen)
    {
        var root = new Control();
        root.Add(new TitleStage(screen.Appearing)).SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var column = root.Add(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End, MouseFilter = Control.MouseFilterEnum.Ignore });
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        (column.OffsetLeft, column.OffsetBottom) = (screen.Size(92), -screen.Size(76));
        column.AddThemeConstantOverride("separation", screen.Size(11));
        foreach (var item in screen.Items) column.AddChild(Button(screen, item));
        if (screen.Help != null)
        {
            var help = root.Add(new Label { Text = screen.Help, HorizontalAlignment = HorizontalAlignment.Center });
            help.AddThemeFontOverride("font", Art.Bold);
            help.AddThemeFontSizeOverride("font_size", screen.Size(17));
            help.AddThemeColorOverride("font_color", Colors.White);
            help.AddThemeColorOverride("font_outline_color", Art.Ink);
            help.AddThemeConstantOverride("outline_size", screen.Size(7));
            help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
            help.OffsetTop = -screen.Size(42);
        }
        return root;
    }

    private static Control Button(MenuScreen screen, MenuItem item)
    {
        var button = item.Bind(new Button { Text = item.Text, CustomMinimumSize = new Vector2(screen.Size(300), screen.Size(50)), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin });
        StyleBoxFlat Box(Color color, Color border)
        {
            var box = new StyleBoxFlat { BgColor = color, BorderColor = border, ShadowColor = Art.Ink with { A = 0.25f }, ShadowSize = screen.Size(6), ShadowOffset = new Vector2(0, screen.Size(3)), Skew = new Vector2(0.18f, 0) };
            box.SetCornerRadiusAll(screen.Size(10));
            box.SetBorderWidthAll(screen.Size(3));
            return box;
        }
        StyleBoxFlat plain = Box(Art.Cream with { A = 0.94f }, Art.Violet), chosen = Box(Art.Violet, Colors.White);
        void Show(bool on)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" }) button.AddThemeStyleboxOverride(state, on ? chosen : plain);
            foreach (var state in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" }) button.AddThemeColorOverride(state, on ? Colors.White : Art.Ink);
        }
        Show(false);
        button.AddThemeStyleboxOverride("disabled", Box(new Color(0.9f, 0.89f, 0.95f, 0.75f), Art.Violet with { A = 0.35f }));
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeColorOverride("font_disabled_color", Art.Ink with { A = 0.4f });
        button.AddThemeFontOverride("font", Art.Bold);
        button.AddThemeFontSizeOverride("font_size", screen.Size(23));
        button.FocusEntered += () => Show(true);
        button.FocusExited += () => Show(false);
        return button;
    }
}

internal partial class TitleStage : Control
{
    private readonly Texture2D _garden = Art.Get("garden.webp"), _sena = Art.Get("sena_title.webp"), _circle = Art.Get("circle.svg"), _glow = Art.Get("glow.svg"), _petal = Art.Get("petal.svg");
    private double _time;

    public TitleStage(bool appearing) => (_time, MouseFilter) = (appearing ? 0 : 2, MouseFilterEnum.Ignore);

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Drawn for 1280x720 and scaled to the window.
        float s = Mathf.Max(Size.X / 1280, Size.Y / 720), t = (float)_time, come = 1 - Mathf.Pow(1 - Mathf.Clamp(t / 0.6f, 0, 1), 3);
        var origin = new Vector2(Size.X - 1280 * s, Size.Y - 720 * s) / 2;
        DrawSetTransform(origin, 0, Vector2.One * s);
        DrawTextureRect(_garden, new Rect2(-240, -190, 1760, 990), false);
        Vector2[] all = [new(-200, -200), new(1480, -200), new(1480, 920), new(-200, 920)];
        DrawPolygon(all, [new Color(0.84f, 0.76f, 1, 0.94f), new Color(0.78f, 0.9f, 1, 0.80f), new Color(1, 0.86f, 0.93f, 0.55f), new Color(1, 0.95f, 0.98f, 0.86f)]);

        var center = new Vector2(925, 350);
        Turned(_glow, center, 0, 900, new Color(1, 1, 1, 0.85f));
        Turned(_circle, center, t * 0.12f, 660 * come, Art.Violet with { A = 0.42f });
        Turned(_circle, center, -t * 0.2f, 420 * come, Art.Pink with { A = 0.5f });

        DrawSetTransform(origin, 0, Vector2.One * s);
        float height = 1010, width = height * _sena.GetWidth() / _sena.GetHeight(), breath = Mathf.Sin(t * 1.4f) * 3;
        DrawTextureRect(_sena, new Rect2(930 - width / 2 + 60 * (1 - come), 34 + breath, width, height), false, new Color(1, 1, 1, come));

        Letters(Art.Say("星の花園", "Star Garden"), new Vector2(84, 250), Art.Japanese ? 124 : 88, t);
        DrawSetTransform(origin, 0, Vector2.One * s);
        DrawString(Art.Bold, new Vector2(98, 312), "SmartEngine Sample 2D", HorizontalAlignment.Left, -1, 24, Art.Ink);
        for (int i = 0; i < 26; i++)
        {
            float seed = Mathf.PosMod(Mathf.Sin(i * 57.3f) * 7919.3f, 1), speed = 34 + 60 * seed;
            var at = new Vector2(Mathf.PosMod(i * 173 + t * speed, 1400) - 60, Mathf.PosMod(i * 97 + t * speed * 0.55f + 18 * Mathf.Sin(t + i), 800) - 40);
            Turned(_petal, at, t * (0.6f + seed) + i, 16 + 20 * seed, new Color(1, 0.66f + 0.2f * seed, 0.86f, 0.9f));
        }

        void Turned(Texture2D picture, Vector2 at, float angle, float size, Color color)
        {
            DrawSetTransform(origin + at * s, angle, Vector2.One * s);
            DrawTextureRect(picture, new Rect2(-size / 2, -size / 2, size, size), false, color);
        }
        void Letters(string word, Vector2 at, int size, float time)
        {
            float x = at.X;
            for (int i = 0; i < word.Length; i++)
            {
                float pop = Mathf.Clamp((time - i * 0.06f) / 0.35f, 0, 1), u = pop - 1, scale = 1 + 2.7f * u * u * u + 1.7f * u * u;
                string letter = word[i].ToString();
                float wide = Art.Large.GetStringSize(letter, fontSize: size).X;
                DrawSetTransform(origin + new Vector2(x + wide / 2, at.Y + (i % 2 == 0 ? 0 : 8)) * s, -0.03f, Vector2.One * s * Mathf.Max(0.001f, scale));
                var corner = new Vector2(-wide / 2, 0);
                DrawStringOutline(Art.Large, corner + new Vector2(0, 7), letter, fontSize: size, size: 34, modulate: Art.Ink);
                DrawStringOutline(Art.Large, corner, letter, fontSize: size, size: 26, modulate: Colors.White);
                DrawString(Art.Large, corner, letter, fontSize: size, modulate: (i % 3) switch { 0 => Art.Violet, 1 => Art.Pink, _ => new Color(0.98f, 0.66f, 0.16f) });
                x += wide * 0.98f;
            }
        }
    }
}
