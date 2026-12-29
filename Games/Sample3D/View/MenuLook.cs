using Godot;
using SmartEngine.Runtime;

namespace Sample3D.View;

/// <summary>How the menu looks in this game: a little 3D scene with a logo for the title, a card for everything else.
/// What the items do is the engine's business.</summary>
internal static class MenuLook
{
    public static readonly Color Navy = new(0.08f, 0.12f, 0.32f), Gold = new(1, 0.79f, 0.24f), Cream = new(1, 0.97f, 0.89f),
        Coral = new(1, 0.42f, 0.4f), Mint = new(0.3f, 0.82f, 0.68f), Sky = new(0.36f, 0.72f, 1);

    private static readonly Font Bold = new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.9f };

    /// <param name="progress">One line about the running game, shown while it is paused.</param>
    public static Control Build(MenuScreen screen, string progress) =>
        screen.Kind == MenuScreenKind.Title ? Title(screen) : Card(screen, progress);

    // ---------------------------------------------------------------- title

    private static Control Title(MenuScreen screen)
    {
        var root = new Control();
        Fill(root.Add(new TitleStage()));

        var column = root.Add(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
        column.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.LeftWide);
        column.OffsetLeft = screen.Size(84);
        column.AddThemeConstantOverride("separation", screen.Size(12));
        int index = 0;
        foreach (var word in screen.Heading.Split(' '))
        {
            column.Add(new Logo(word, Bold, screen.Size(118), index, screen.Appearing));
            index += word.Length;
        }
        if (screen.Options.Subtitle != null)
        {
            var subtitle = Text(screen, column, screen.Options.Subtitle, 24, Colors.White, outline: 8);
            subtitle.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
            subtitle.CustomMinimumSize = new Vector2(0, screen.Size(50));
            subtitle.VerticalAlignment = VerticalAlignment.Bottom;
        }
        column.Add(new Control { CustomMinimumSize = new Vector2(0, screen.Size(14)), MouseFilter = Control.MouseFilterEnum.Ignore });
        foreach (var item in screen.Items) column.Add(Button(screen, item, 330));

        if (screen.Help != null)
        {
            var help = Text(screen, root, screen.Help, 18, Colors.White, outline: 7);
            help.HorizontalAlignment = HorizontalAlignment.Center;
            help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
            help.OffsetTop = -screen.Size(46);
        }
        return root;
    }

    // ---------------------------------------------------------------- pause, settings, saves, questions

    private static Control Card(MenuScreen screen, string progress)
    {
        var root = new Control();
        Fill(root.Add(new ColorRect { Color = new Color(0.1f, 0.2f, 0.5f, 0.55f) }));
        var center = root.Add(new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        Fill(center);
        var stack = center.Add(new Entrance(screen.Appearing) { MouseFilter = Control.MouseFilterEnum.Ignore });
        stack.AddThemeConstantOverride("separation", -screen.Size(34)); // the heading sits on the edge of the card

        bool sentence = screen.Kind is MenuScreenKind.Question or MenuScreenKind.Message;
        if (!sentence)
        {
            var tab = stack.Add(new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, ZIndex = 1 });
            tab.AddThemeStyleboxOverride("panel", Box(screen, Coral, 34, 44, 6, Colors.White, 5));
            Text(screen, tab, screen.Heading, 38, Colors.White);
        }

        var card = stack.Add(new PanelContainer());
        card.AddThemeStyleboxOverride("panel", Box(screen, Cream, 34, 56, sentence ? 44 : 58, Navy, 6, shadow: 18));
        var list = card.Add(new VBoxContainer());
        list.AddThemeConstantOverride("separation", screen.Size(10));
        if (sentence)
        {
            var text = Text(screen, list, screen.Heading, 27, Navy);
            text.HorizontalAlignment = HorizontalAlignment.Center;
            list.Add(new Control { CustomMinimumSize = new Vector2(0, screen.Size(12)) });
        }
        if (screen.Kind == MenuScreenKind.Pause)
        {
            var text = Text(screen, list, progress, 25, new Color(0.42f, 0.45f, 0.6f));
            text.HorizontalAlignment = HorizontalAlignment.Center;
        }

        Container buttons = list;
        if (sentence)
        {
            buttons = list.Add(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
            buttons.AddThemeConstantOverride("separation", screen.Size(18));
        }
        foreach (var item in screen.Items)
        {
            if (item.Setting != null) Setting(screen, list, item);
            else buttons.AddChild(Button(screen, item, item.Kind == MenuItemKind.Slot ? 620 : sentence ? 190 : 380, item.Kind == MenuItemKind.Slot));
        }
        if (screen.Help != null)
        {
            var help = Text(screen, root, screen.Help, 18, Colors.White, outline: 7);
            help.HorizontalAlignment = HorizontalAlignment.Center;
            help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
            help.OffsetTop = -screen.Size(46);
        }
        return root;
    }

    private static void Setting(MenuScreen screen, Node list, MenuItem item)
    {
        var row = list.Add(new HBoxContainer { CustomMinimumSize = new Vector2(0, screen.Size(44)) });
        row.AddThemeConstantOverride("separation", screen.Size(18));
        var label = Text(screen, row, item.Text, 24, Navy);
        label.CustomMinimumSize = new Vector2(screen.Size(290), 0);
        Control control = item.Setting!.IsToggle ? new Switch(item) : new Bar(item);
        control.CustomMinimumSize = new Vector2(screen.Size(280), screen.Size(34));
        control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.Add(item.Bind(control));
        var value = Text(screen, row, item.ValueText, 24, Navy);
        value.CustomMinimumSize = new Vector2(screen.Size(80), 0);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        item.Changed += () => value.Text = item.ValueText;
        control.FocusEntered += () => label.AddThemeColorOverride("font_color", Coral);
        control.FocusExited += () => label.AddThemeColorOverride("font_color", Navy);
    }

    // ---------------------------------------------------------------- pieces

    /// <summary>A round button that turns gold and grows a little when it is selected.</summary>
    private static Button Button(MenuScreen screen, MenuItem item, float width, bool left = false)
    {
        var button = item.Bind(new Button
        {
            Text = item.Text,
            Alignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(screen.Size(width), screen.Size(54)),
            SizeFlagsHorizontal = screen.Kind == MenuScreenKind.Title ? Control.SizeFlags.ShrinkBegin : Control.SizeFlags.ShrinkCenter,
        });
        StyleBoxFlat plain = Box(screen, Colors.White, 27, 28, 4, Navy, 4), selected = Box(screen, Gold, 27, 28, 4, Navy, 4, shadow: 8),
            off = Box(screen, new Color(0.85f, 0.87f, 0.92f, 0.75f), 27, 28, 4, new Color(Navy, 0.3f), 4);
        void Show(StyleBox box, float scale)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" }) button.AddThemeStyleboxOverride(state, box);
            if (!button.IsInsideTree()) return;
            button.PivotOffset = button.Size / 2;
            button.CreateTween().TweenProperty(button, "scale", Vector2.One * scale, 0.12).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Show(plain, 1);
        button.AddThemeStyleboxOverride("disabled", off);
        button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        button.AddThemeFontOverride("font", Bold);
        button.AddThemeFontSizeOverride("font_size", screen.Size(left ? 23 : 25));
        foreach (var state in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(state, Navy);
        button.AddThemeColorOverride("font_disabled_color", new Color(Navy, 0.4f));
        button.FocusEntered += () => Show(selected, 1.05f);
        button.FocusExited += () => Show(plain, 1);
        return button;
    }

    private static Label Text(MenuScreen screen, Node parent, string text, int size, Color color, int outline = 0)
    {
        var label = parent.Add(new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        label.AddThemeFontOverride("font", Bold);
        label.AddThemeFontSizeOverride("font_size", screen.Size(size));
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Navy);
        label.AddThemeConstantOverride("outline_size", screen.Size(outline));
        return label;
    }

    private static StyleBoxFlat Box(MenuScreen screen, Color color, int radius, int side, int top, Color border, int width, int shadow = 0)
    {
        var box = new StyleBoxFlat
        {
            BgColor = color, BorderColor = border, ShadowColor = new Color(0.03f, 0.06f, 0.2f, 0.35f), ShadowSize = screen.Size(shadow),
            ShadowOffset = new Vector2(0, screen.Size(shadow / 2f)), CornerDetail = 12,
            ContentMarginLeft = screen.Size(side), ContentMarginRight = screen.Size(side), ContentMarginTop = screen.Size(top), ContentMarginBottom = screen.Size(top > 40 ? 40 : top),
        };
        box.SetCornerRadiusAll(screen.Size(radius));
        box.SetBorderWidthAll(screen.Size(width));
        return box;
    }

    private static void Fill(Control control) => control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
}

/// <summary>Pops up when it appears.</summary>
internal partial class Entrance(bool animated) : VBoxContainer
{
    private double _time;

    public override void _Process(double delta)
    {
        _time += delta;
        float t = animated ? Mathf.Min(1, (float)_time / 0.28f) : 1, u = t - 1;
        PivotOffset = Size / 2;
        Scale = Vector2.One * (1 + 0.25f * (2.7f * u * u * u + 1.7f * u * u)); // 0.75 to 1, a little too far on the way
        Modulate = new Color(1, 1, 1, Mathf.Min(1, t * 3));
        if (t >= 1) SetProcess(false);
    }
}

/// <summary>One word of the logo: every letter drops in, then keeps bobbing.</summary>
internal partial class Logo : Control
{
    private static readonly Color[] Colours = [MenuLook.Gold, MenuLook.Coral, MenuLook.Mint, MenuLook.Sky];
    private readonly string _word;
    private readonly Font _font;
    private readonly int _size, _first;
    private double _time;

    public Logo(string word, Font font, int size, int first, bool animated)
    {
        (_word, _font, _size, _first, _time) = (word, font, size, first, animated ? 0 : 5);
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(font.GetStringSize(word, fontSize: size).X * 1.1f, size * 0.92f);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // All outlines first, so that no letter is cut by the next one's.
        for (int pass = 0; pass < 3; pass++)
        {
            float x = 0;
            for (int i = 0; i < _word.Length; i++)
            {
                var letter = _word[i].ToString();
                float width = _font.GetStringSize(letter, fontSize: _size).X, t = Mathf.Clamp(((float)_time - (_first + i) * 0.045f) / 0.4f, 0, 1), u = t - 1;
                float drop = 1 + 2.7f * u * u * u + 1.7f * u * u, bob = Mathf.Sin((float)_time * 2.2f - (_first + i) * 0.55f) * _size * 0.025f;
                var at = new Vector2(x + width / 2, _size * 0.84f + bob - (1 - drop) * _size * 4);
                DrawSetTransform(at, Mathf.Sin((_first + i) * 2.1f) * 0.07f);
                var origin = new Vector2(-width / 2, 0);
                if (pass == 0) DrawStringOutline(_font, origin + new Vector2(0, _size * 0.07f), letter, fontSize: _size, size: _size / 3, modulate: MenuLook.Navy);
                else if (pass == 1) DrawStringOutline(_font, origin, letter, fontSize: _size, size: _size / 7, modulate: Colors.White);
                else DrawString(_font, origin, letter, fontSize: _size, modulate: Colours[(_first + i) % Colours.Length]);
                x += width * 1.08f;
            }
        }
        DrawSetTransform(Vector2.Zero);
    }
}

/// <summary>A slider that draws itself. The engine handles left and right; only the mouse needs work here.</summary>
internal partial class Bar(MenuItem item) : HSlider
{
    public override void _Ready()
    {
        foreach (var name in new[] { "slider", "grabber_area", "grabber_area_highlight" }) AddThemeStyleboxOverride(name, new StyleBoxEmpty());
        foreach (var name in new[] { "grabber", "grabber_highlight", "grabber_disabled" }) AddThemeIconOverride(name, new PlaceholderTexture2D { Size = Vector2.Zero });
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
        ValueChanged += _ => QueueRedraw();
    }

    public override void _Draw()
    {
        float middle = Size.Y / 2, thick = Size.Y * 0.42f, knob = Size.Y * 0.44f;
        float x = Mathf.Lerp(knob, Size.X - knob, (item.Value - item.Setting!.Min) / (item.Setting.Max - item.Setting.Min));
        void Line(float to, float width, Color color)
        {
            DrawLine(new Vector2(knob, middle), new Vector2(to, middle), color, width);
            foreach (float end in new[] { knob, to }) DrawCircle(new Vector2(end, middle), width / 2, color, antialiased: true);
        }
        Line(Size.X - knob, thick, new Color(0.82f, 0.81f, 0.81f));
        Line(x, thick, MenuLook.Mint);
        DrawCircle(new Vector2(x, middle), knob, MenuLook.Navy, antialiased: true);
        DrawCircle(new Vector2(x, middle), knob * 0.72f, HasFocus() ? MenuLook.Gold : Colors.White, antialiased: true);
    }
}

/// <summary>An on/off switch that draws itself. It is no button at all, just any control given to MenuItem.Bind.</summary>
internal partial class Switch(MenuItem item) : Control
{
    private float _shown = item.Value;

    public override void _Ready()
    {
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
    }

    public override void _Process(double delta)
    {
        if (Mathf.IsEqualApprox(_shown, item.Value)) return;
        _shown = Mathf.MoveToward(_shown, item.Value, (float)delta * 8);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = Size.Y / 2, length = Size.Y * 2.1f;
        void Pill(float radius, Color color)
        {
            DrawLine(new Vector2(r, r), new Vector2(length - r, r), color, radius * 2);
            foreach (float x in new[] { r, length - r }) DrawCircle(new Vector2(x, r), radius, color, antialiased: true);
        }
        Pill(r, MenuLook.Navy);
        Pill(r * 0.8f, new Color(0.72f, 0.75f, 0.84f).Lerp(MenuLook.Mint, _shown));
        DrawCircle(new Vector2(Mathf.Lerp(r, length - r, _shown), r), r * 0.62f, HasFocus() ? MenuLook.Gold : Colors.White, antialiased: true);
    }
}

/// <summary>The 3D scene behind the title, made of the game's models. It has a world of its own, so the game is not involved.</summary>
internal partial class TitleStage : SubViewportContainer
{
    private readonly List<Node3D> _coins = new(), _clouds = new();
    private Camera3D _camera = null!;
    private Node3D _hero = null!;
    private double _time;

    public override void _Ready()
    {
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        var view = this.Add(new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, HandleInputLocally = false });
        view.Add(Sample3DView.CreateSky());
        view.Add(Sample3DView.CreateSun());

        Node3D Place(string model, float x, float y, float z, float yaw = 0, float scale = 1)
        {
            var node = view.AddModel($"res://models/{model}.glb", new Vector3(x, y, z));
            node.RotationDegrees = new Vector3(0, yaw, 0);
            node.Scale = Vector3.One * scale;
            return node;
        }
        // The hero looks along -Z, so the camera stands there. That makes -X the right side of the picture.
        Place("island_m", -2, 0, 0, 20);
        Place("tree", -4.1f, 0, 1.5f, 40).LoopAnimation("sway");
        Place("mushroom", 0.1f, 0, 1.3f, 0, 0.8f);
        Place("rock", -0.2f, 0, -1.2f, 60, 0.7f);
        Place("slime", -3.9f, 0, -0.6f, 25).LoopAnimation("walk");
        _hero = Place("hero", -2, 0, -0.9f, -14, 1.25f);
        _hero.LoopAnimation("cheer");
        Place("island_l", 12, -2.5f, 20, 30);
        Place("tree", 14, -2.5f, 20, 0, 1.3f);
        Place("island_s", -11, 2.2f, 13, 10);
        Place("goal", -11, 2.2f, 13).LoopAnimation("spin");
        for (int i = 0; i < 6; i++) _coins.Add(Place("coin", 0, 0, 0));
        foreach (var (x, y, z, s) in new[] { (7f, 4.5f, 22f, 2.4f), (-13f, 7f, 28f, 3f), (1f, -3.2f, 12f, 2.6f), (-8f, -3f, 7f, 1.8f), (16f, 1f, 30f, 3f) })
            _clouds.Add(Place("cloud", x, y, z, x * 20, s));
        _camera = view.Add(new Camera3D { Fov = 42 });
        _camera.MakeCurrent();
        _Process(0);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        float t = (float)_time;
        _camera.Position = new Vector3(0.2f + Mathf.Sin(t * 0.35f) * 0.45f, 1.9f + Mathf.Sin(t * 0.27f) * 0.15f, -7.4f);
        _camera.LookAt(new Vector3(0, 1.25f, 0));
        for (int i = 0; i < _coins.Count; i++)
        {
            float a = t * 0.8f + i * Mathf.Tau / _coins.Count;
            _coins[i].Position = new Vector3(-2 + Mathf.Cos(a) * 1.5f, 2.5f + Mathf.Sin(a) * 0.3f, -0.9f + Mathf.Sin(a) * 1.1f);
            _coins[i].Rotation = new Vector3(0, t * 3 + i, 0);
        }
        for (int i = 0; i < _clouds.Count; i++) _clouds[i].Position += new Vector3((float)delta * (0.12f + i * 0.03f), 0, 0);
    }
}
