using Godot;

namespace Sample2D.View;

/// <summary>Pictures, colours and small nodes that several parts of the view share.</summary>
internal static class Art
{
    public const float Cell = 80;

    public static readonly Color Ink = new(0.17f, 0.13f, 0.38f), Violet = new(0.48f, 0.36f, 0.93f), Pink = new(1, 0.53f, 0.76f), Gold = new(1, 0.82f, 0.36f), Cream = new(1, 0.985f, 0.95f);

    public static readonly Font Bold = new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.8f };

    public static readonly CanvasItemMaterial Shine = new() { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };

    /// <summary>For large words: heavier strokes would fill the gaps in kanji.</summary>
    public static readonly Font Large = new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.35f };

    public static bool Japanese => OS.GetLocaleLanguage() == "ja";

    public static string Say(string japanese, string english) => Japanese ? japanese : english;

    public static Texture2D Get(string file) => GD.Load<Texture2D>("res://images/" + file);

    public static Color Magic(string flower) => flower switch { "daisy" => new Color(1, 0.62f, 0.88f), "bluebell" => new Color(0.5f, 0.86f, 1), _ => new Color(1, 0.76f, 0.3f) };

    public static Vector2 At(System.Numerics.Vector2 v) => new(v.X * Cell, v.Y * Cell);

    public static Sprite2D Sprite(string file, float scale, Vector2 position = default, Color? color = null, bool shine = false) =>
        new() { Texture = Get(file), Scale = Vector2.One * scale, Position = position, Modulate = color ?? Colors.White, Material = shine ? Shine : null };

    /// <summary>The soft shadow under something that stands in the garden.</summary>
    public static Sprite2D Shadow(float width) => new() { Texture = Get("glow.svg"), Scale = new Vector2(width / 80, width / 190), Modulate = new Color(0.05f, 0.12f, 0.2f, 0.55f) };
}

internal partial class PaintNode : Node2D
{
    public Action<PaintNode>? OnDraw { get; init; }

    public override void _Draw() => OnDraw?.Invoke(this);
}

internal partial class PaintControl : Control
{
    public Action<PaintControl>? OnDraw { get; init; }

    public override void _Draw() => OnDraw?.Invoke(this);
}
