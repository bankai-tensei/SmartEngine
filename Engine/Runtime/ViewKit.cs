using System.Collections.Concurrent;
using Godot;

namespace SmartEngine.Runtime;

/// <summary>Small helpers for building views by code (no .tscn) and for converting Core values.</summary>
public static class ViewKit
{
    /// <summary>Adds <paramref name="child"/> to <paramref name="parent"/> and returns it (handy for one-liners).</summary>
    public static T Add<T>(this Node parent, T child, string? name = null) where T : Node
    {
        if (name != null) child.Name = name;
        parent.AddChild(child);
        return child;
    }

    private const string HudGroup = "smart_hud";

    /// <summary>A screen-space layer for HUD controls (unaffected by the camera). Hidden while the menu is open.</summary>
    public static CanvasLayer AddHud(this Node root, int layer = 10)
    {
        var hud = root.Add(new CanvasLayer { Layer = layer }, "Hud");
        hud.AddToGroup(HudGroup);
        return hud;
    }

    /// <summary>Shows or hides everything made with <see cref="AddHud"/>.</summary>
    internal static void ShowHuds(this Node any, bool visible)
    {
        foreach (var hud in any.GetTree().GetNodesInGroup(HudGroup).OfType<CanvasLayer>()) hud.Visible = visible;
    }

    /// <summary>GD.Load that does not return null for a file that is missing or not imported.</summary>
    /// <param name="path">E.g. "res://models/hero.glb".</param>
    internal static T Load<T>(string path) where T : Resource =>
        GD.Load<T>(path) ?? throw new FileNotFoundException($"{typeof(T).Name} not found or not imported: {path}", path);

    private static readonly ConcurrentDictionary<string, Shader> Shaders = new(); // a game may load on several threads

    /// <summary>A shader of the game, compiled, that stays in memory until the program ends. GD.Load forgets one as soon as nothing
    /// uses it and compiles it anew the next time, which holds up the picture in the middle of the game.</summary>
    /// <param name="path">E.g. "res://shaders/slash.gdshader".</param>
    public static Shader LoadShader(string path) => Shaders.GetOrAdd(path, static p =>
    {
        var shader = Load<Shader>(p);
        shader.GetRid(); // compiles it
        return shader;
    });

    /// <summary>A current 2D camera centered on <paramref name="center"/> (world pixels).</summary>
    public static Camera2D AddCamera2D(this Node root, Vector2 center, float zoom = 1f)
    {
        var cam = root.Add(new Camera2D { Position = center, Zoom = new Vector2(zoom, zoom) }, "Camera");
        cam.MakeCurrent();
        return cam;
    }

    public static Label AddLabel(this Node parent, string text, Vector2 position, int fontSize = 16)
    {
        var label = parent.Add(new Label { Text = text, Position = position });
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    public static Vector2 ToGodot(this System.Numerics.Vector2 v) => new(v.X, v.Y);

    public static System.Numerics.Vector2 ToNumerics(this Vector2 v) => new(v.X, v.Y);

    public static Vector3 ToGodot(this System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    public static System.Numerics.Vector3 ToNumerics(this Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>Interpolates a Core position between the previous and current tick.</summary>
    public static Vector2 Lerp(System.Numerics.Vector2 previous, System.Numerics.Vector2 current, double alpha)
        => previous.ToGodot().Lerp(current.ToGodot(), (float)alpha);

    /// <summary>Interpolates a 3D Core position between the previous and current tick.</summary>
    public static Vector3 Lerp(System.Numerics.Vector3 previous, System.Numerics.Vector3 current, double alpha)
        => previous.ToGodot().Lerp(current.ToGodot(), (float)alpha);

    /// <summary>Adds an instance of an imported 3D model (res://models/hero.glb), with its
    /// vertex colours shown.</summary>
    public static Node3D AddModel(this Node parent, string path, Vector3 position = default)
    {
        var model = Load<PackedScene>(path).Instantiate<Node3D>();
        model.Position = position;
        UseVertexColors(model);
        return parent.Add(model);
    }

    /// <summary>The player of the clips in an imported model, or null if it has none.</summary>
    public static AnimationPlayer? FindAnimation(this Node model) =>
        model.FindChildren("*", nameof(AnimationPlayer), owned: false).OfType<AnimationPlayer>().FirstOrDefault();

    /// <summary>Plays a clip of an imported model over and over.</summary>
    /// <param name="offset">Seconds to start at, so that several models do not move in step.</param>
    public static AnimationPlayer LoopAnimation(this Node model, string clip, double offset = 0)
    {
        var player = model.FindAnimation() ?? throw new InvalidOperationException($"{model.Name} has no animations.");
        if (!player.HasAnimation(clip)) throw new ArgumentException($"No animation '{clip}'. There are: {string.Join(", ", player.GetAnimationList())}", nameof(clip));
        player.GetAnimation(clip).LoopMode = Animation.LoopModeEnum.Linear;
        player.Play(clip);
        player.Seek(offset % player.CurrentAnimationLength, true);
        return player;
    }

    /// <summary>Shows the vertex colours of a model, as glTF demands: Godot imports them but leaves them unused.
    /// <see cref="AddModel"/> does this already.</summary>
    public static void UseVertexColors(Node node)
    {
        if (node is MeshInstance3D { Mesh: ArrayMesh mesh })
        {
            for (int i = 0; i < mesh.GetSurfaceCount(); i++)
                if (mesh.SurfaceGetFormat(i).HasFlag(Mesh.ArrayFormat.FormatColor) && mesh.SurfaceGetMaterial(i) is BaseMaterial3D material)
                    material.VertexColorUseAsAlbedo = true;
        }
        foreach (var child in node.GetChildren()) UseVertexColors(child);
    }
}
