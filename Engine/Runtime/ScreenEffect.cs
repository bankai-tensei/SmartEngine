using Godot;

namespace SmartEngine.Runtime;

/// <summary>
/// A shader over the whole picture of the game, below the HUD and the menu. The type of the shader decides how it works:
/// <para><b>canvas_item</b>: changes the finished picture, which it reads through <c>hint_screen_texture</c>. For colour
/// changes, blur, distortion... in 2D and 3D.</para>
/// <para><b>spatial</b>: drawn into the 3D scene before tone mapping, and can also read the depth and the normals. For
/// outlines, haze, sun shafts, under water... Its <c>vertex()</c> must contain
/// <c>POSITION = vec4(VERTEX.xy, 1.0, 1.0);</c>.</para>
/// It goes away with its parent, so an effect made in <see cref="IGameView{TState}.Build"/> lasts as long as the view.
/// How to write such shaders: <c>smart guide shaders</c>.
/// </summary>
public sealed class ScreenEffect
{
    /// <summary>The visual layer (1..20) of spatial effects. Take it out of the CullMask of further cameras in the same
    /// world, e.g. of a map, that should not show them.</summary>
    public const int VisualLayer = 20;

    /// <summary>The uniform that <see cref="Strength"/> sets.</summary>
    private const string StrengthName = "strength";

    private readonly Node _node; // what is removed at the end
    private readonly GeometryInstance3D? _quad;
    private readonly CanvasLayer? _layer;
    private readonly ShaderMaterial _material;
    private readonly HashSet<string> _uniforms;
    private float _strength = 1;
    private Tween? _fade;

    /// <param name="path">E.g. "res://shaders/outline.gdshader".</param>
    /// <param name="order">Of several effects of the same type, a higher one works on the result of the lower ones. For
    /// canvas_item it is the canvas layer: the HUD is on 10, the game's own 2D nodes are on 0.</param>
    public ScreenEffect(Node parent, string path, int order = 5)
        : this(parent, ViewKit.LoadShader(path), order) { }

    public ScreenEffect(Node parent, Shader shader, int order = 5)
    {
        _material = new ShaderMaterial { Shader = shader };
        _uniforms = shader.GetShaderUniformList().Select(u => u.AsGodotDictionary()["name"].AsString()).ToHashSet();
        if (_uniforms.Contains(StrengthName)) _material.SetShaderParameter(StrengthName, _strength);
        switch (shader.GetMode())
        {
            case Shader.Mode.CanvasItem:
                _node = _layer = parent.Add(new CanvasLayer { Layer = order }, "ScreenEffect");
                // A layer of its own for each effect: Godot reads the picture anew for each layer, not for each control.
                var rect = _layer.Add(new ColorRect { Material = _material, MouseFilter = Control.MouseFilterEnum.Ignore });
                rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                break;
            case Shader.Mode.Spatial:
                _material.RenderPriority = Math.Clamp(100 + order, -128, 127); // after water, glass, particles
                _node = _quad = parent.Add(new MeshInstance3D
                {
                    Mesh = new QuadMesh { Size = new Vector2(2, 2), FlipFaces = true }, // seen from the front as clip coordinates
                    MaterialOverride = _material,
                    CustomAabb = new Aabb(Vector3.One * -1e5f, Vector3.One * 2e5f), // in view wherever the camera looks
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    GIMode = GeometryInstance3D.GIModeEnum.Disabled,
                    Layers = 1u << (VisualLayer - 1),
                }, "ScreenEffect");
                break;
            default:
                throw new ArgumentException($"A ScreenEffect needs a canvas_item or spatial shader, not {shader.GetMode()}.", nameof(shader));
        }
    }

    /// <summary>False once it was removed, by <see cref="Remove"/> or together with its parent. Everything else is
    /// still allowed then and does nothing.</summary>
    public bool Alive => GodotObject.IsInstanceValid(_node) && !_node.IsQueuedForDeletion();

    /// <summary>Sets the shader's <c>uniform float strength</c>, 0..1. At 0 nothing is drawn, which costs nothing.</summary>
    public float Strength
    {
        get => _strength;
        set
        {
            _fade?.Kill();
            Apply(value);
        }
    }

    /// <summary>Sets a uniform of the shader.</summary>
    public void Set(string uniform, Variant value)
    {
        // Godot ignores a wrong name without a word.
        if (!_uniforms.Contains(uniform))
            throw new ArgumentException($"The shader has no uniform '{uniform}'. There are: {string.Join(", ", _uniforms)}", nameof(uniform));
        if (Alive) _material.SetShaderParameter(uniform, value);
    }

    /// <summary>Changes <see cref="Strength"/> little by little. Stands still while the game is paused.</summary>
    public void FadeTo(float strength, double seconds)
    {
        _fade?.Kill();
        if (!Alive) return;
        if (seconds <= 0)
        {
            Apply(strength);
            return;
        }
        _fade = _node.CreateTween();
        _fade.TweenMethod(Callable.From<float>(Apply), _strength, strength, seconds);
    }

    /// <summary>Takes it away, after fading out.</summary>
    public void Remove(double fadeSeconds = 0)
    {
        if (!Alive) return;
        if (fadeSeconds <= 0)
        {
            _node.QueueFree();
            return;
        }
        FadeTo(0, fadeSeconds);
        _fade!.TweenCallback(Callable.From(_node.QueueFree));
    }

    private void Apply(float strength)
    {
        Set(StrengthName, strength);
        _strength = strength;
        if (!Alive) return;
        if (_layer != null) _layer.Visible = strength > 0;
        else _quad!.Visible = strength > 0;
    }
}
