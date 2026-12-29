using Godot;
using SmartEngine.Runtime;

namespace Sample2D.View;

/// <summary>Short effects. Each removes itself.</summary>
internal sealed class Magic(Node2D ground, Node2D air)
{
    private uint _seed;

    public void Burst(string picture, Vector2 at, Color color, int count, float speed, float size, float seconds, float gravity = 120, bool shine = true)
    {
        var sparks = air.Add(new CpuParticles2D
        {
            Texture = Art.Get(picture), Position = at, Amount = count, OneShot = true, Explosiveness = 0.95f, Lifetime = seconds, UseFixedSeed = true, Seed = ++_seed, Material = shine ? Art.Shine : null,
            Direction = Vector2.Up, Spread = 180, InitialVelocityMin = speed * 0.35f, InitialVelocityMax = speed, Gravity = new Vector2(0, gravity), DampingMin = speed * 0.6f, DampingMax = speed,
            AngleMin = 0, AngleMax = 360, AngularVelocityMin = -260, AngularVelocityMax = 260, ScaleAmountMin = size * 0.5f, ScaleAmountMax = size, Color = color,
            ColorRamp = new Gradient { Colors = [Colors.White, Colors.White, new Color(1, 1, 1, 0)], Offsets = [0, 0.55f, 1] },
        });
        sparks.Emitting = true;
        sparks.CreateTween().TweenCallback(Callable.From(sparks.QueueFree)).SetDelay(seconds + 0.3);
    }

    /// <summary>A magic circle that opens on the ground.</summary>
    public void Circle(Vector2 at, Color color, float width, double seconds)
    {
        var flat = ground.Add(new Node2D { Position = at, Scale = new Vector2(1, 0.72f) });
        var circle = flat.Add(Art.Sprite("circle.svg", width / 512 * 0.3f, color: color.Lightened(0.35f)));
        flat.Add(Art.Sprite("glow.svg", width / 100, color: color with { A = 0.75f }));
        var tween = circle.CreateTween().SetParallel();
        tween.TweenProperty(circle, "scale", Vector2.One * width / 512, seconds * 0.4).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(circle, "rotation", 2.4f, seconds).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(flat, "modulate", new Color(1, 1, 1, 0), seconds * 0.4).SetDelay(seconds * 0.6);
        tween.Chain().TweenCallback(Callable.From(flat.QueueFree));
    }

    /// <summary>A ring of light that spreads and is gone.</summary>
    public void Flash(Vector2 at, Color color, float width)
    {
        var flash = air.Add(Art.Sprite("glow.svg", width / 128 * 0.4f, at, color.Lightened(0.45f)));
        var tween = flash.CreateTween().SetParallel();
        tween.TweenProperty(flash, "scale", Vector2.One * width / 128, 0.22).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(flash, "modulate", color with { A = 0 }, 0.26);
        tween.Chain().TweenCallback(Callable.From(flash.QueueFree));
    }

    public void Words(string text, Vector2 at, Color color, int size = 22)
    {
        var label = air.Add(new Label { Text = text, Position = at - new Vector2(100, 20), Size = new Vector2(200, 30), HorizontalAlignment = HorizontalAlignment.Center });
        label.AddThemeFontOverride("font", Art.Bold);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", Art.Ink);
        label.AddThemeConstantOverride("outline_size", 8);
        var tween = label.CreateTween().SetParallel();
        tween.TweenProperty(label, "position:y", label.Position.Y - 34, 0.9).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(label, "modulate:a", 0, 0.3).SetDelay(0.6);
        tween.Chain().TweenCallback(Callable.From(label.QueueFree));
    }
}
