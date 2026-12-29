using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>The look of screens for which the game has none of its own: a plain list on the left.</summary>
internal static class StandardLook
{
    /// <summary>Text: white on a dark shade, dark on a bright one.</summary>
    private static Color Ink(MenuScreen screen, float strength = 1) => new(Bright(screen) ? new Color(0.06f, 0.13f, 0.19f) : Colors.White, strength);

    private static bool Bright(MenuScreen screen) => screen.Options.Shade.Luminance > 0.5f;

    public static Control Build(MenuScreen screen)
    {
        var options = screen.Options;
        bool title = screen.Kind == MenuScreenKind.Title;
        var root = new Control();

        // Strong on the left, where the text is; the game stays visible on the right.
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(options.Shade, 0.93f));
        ramp.SetColor(1, new Color(options.Shade, title ? (Bright(screen) ? 0 : 0.12f) : 0.4f));
        var shade = root.Add(new TextureRect
        {
            Texture = new GradientTexture2D { Gradient = ramp, Width = 256, Height = 1 },
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        });
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var margin = root.Add(new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", screen.Size(86));
        var list = margin.Add(new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
        list.AddThemeConstantOverride("separation", screen.Size(8));

        Text(screen, list, screen.Heading, title ? 76 : screen.Kind is MenuScreenKind.Question or MenuScreenKind.Message ? 30 : 48, Ink(screen));
        if (title && options.Subtitle != null) Text(screen, list, options.Subtitle, 24, Ink(screen, 0.8f));
        Space(screen, list, title ? 34 : 22);
        foreach (var item in screen.Items)
        {
            if (item.Kind == MenuItemKind.Back && screen.Items.Count > 1) Space(screen, list, 14);
            if (item.Setting != null) Setting(screen, list, item);
            else Button(screen, list, item, item.Kind == MenuItemKind.Slot ? 640 : 340);
        }

        if (screen.Help != null)
        {
            var label = Text(screen, root, screen.Help, 19, Ink(screen, 0.75f));
            label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft, Control.LayoutPresetMode.Minsize);
            label.Position += new Vector2(screen.Size(98), -screen.Size(28));
        }
        return root;
    }

    private static Label Text(MenuScreen screen, Node parent, string text, int size, Color color)
    {
        var label = parent.Add(new Label { Text = text, Modulate = color, MouseFilter = Control.MouseFilterEnum.Ignore });
        label.AddThemeFontSizeOverride("font_size", screen.Size(size));
        return label;
    }

    private static void Space(MenuScreen screen, Node parent, float height) =>
        parent.Add(new Control { CustomMinimumSize = new Vector2(0, screen.Size(height)), MouseFilter = Control.MouseFilterEnum.Ignore });

    private static StyleBoxFlat Box(MenuScreen screen, Color color)
    {
        var box = new StyleBoxFlat { BgColor = color, ContentMarginLeft = screen.Size(16), ContentMarginRight = screen.Size(16) };
        box.SetCornerRadiusAll(screen.Size(8));
        return box;
    }

    /// <summary>The selected item is the focused one, for mouse, keys and gamepad alike.</summary>
    private static void Button(MenuScreen screen, Node parent, MenuItem item, float width)
    {
        var button = item.Bind(new Button
        {
            Text = item.Text,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(screen.Size(width), screen.Size(50)),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
        });
        parent.Add(button);
        var plain = Box(screen, Colors.Transparent);
        foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "hover_pressed" }) button.AddThemeStyleboxOverride(state, plain);
        // Drawn over the button, so it must let the text through.
        var focus = Box(screen, new Color(screen.Options.Accent, 0.24f));
        focus.BorderColor = screen.Options.Accent;
        focus.BorderWidthLeft = screen.Size(5);
        button.AddThemeStyleboxOverride("focus", focus);
        button.AddThemeColorOverride("font_color", Ink(screen, 0.85f));
        button.AddThemeColorOverride("font_disabled_color", Ink(screen, 0.35f));
        foreach (var state in new[] { "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            button.AddThemeColorOverride(state, Ink(screen));
    }

    private static void Setting(MenuScreen screen, Node parent, MenuItem item)
    {
        var row = parent.Add(new HBoxContainer { CustomMinimumSize = new Vector2(0, screen.Size(46)), MouseFilter = Control.MouseFilterEnum.Ignore });
        if (item.Setting!.IsToggle)
        {
            row.AddThemeConstantOverride("separation", 0);
            Button(screen, row, item, 248);
        }
        else
        {
            row.AddThemeConstantOverride("separation", screen.Size(16));
            row.Add(new Control { MouseFilter = Control.MouseFilterEnum.Ignore }); // indents by one separation, like the buttons
            var label = Text(screen, row, item.Text, 26, Ink(screen, 0.85f));
            label.CustomMinimumSize = new Vector2(screen.Size(216), 0);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var slider = row.Add(item.Bind(new HSlider
            {
                CustomMinimumSize = new Vector2(screen.Size(320), 0),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            }));
            StyleBoxFlat Bar(Color color)
            {
                var bar = new StyleBoxFlat { BgColor = color, ContentMarginTop = screen.Size(5), ContentMarginBottom = screen.Size(5) };
                bar.SetCornerRadiusAll(screen.Size(5));
                return bar;
            }
            slider.AddThemeStyleboxOverride("slider", Bar(Ink(screen, 0.2f)));
            slider.AddThemeStyleboxOverride("grabber_area", Bar(Ink(screen, 0.6f)));
            slider.AddThemeStyleboxOverride("grabber_area_highlight", Bar(screen.Options.Accent));
            slider.FocusEntered += () => label.Modulate = screen.Options.Accent;
            slider.FocusExited += () => label.Modulate = Ink(screen, 0.85f);
        }
        var value = Text(screen, row, item.ValueText, 26, Ink(screen));
        value.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        item.Changed += () => value.Text = item.ValueText;
    }
}
