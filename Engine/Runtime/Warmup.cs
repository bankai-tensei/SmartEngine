using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// Behind <see cref="GameRunner{TState}.Warm"/>: draws things once before they are needed. They stand in front of the game's own
/// camera, and a screen covers them, because the graphics card prepares a thing for the settings of the viewport that shows it.
/// </summary>
internal sealed class Warmup
{
    /// <summary>Frames each thing is drawn. The first may only start what takes time, e.g. particles.</summary>
    private const int Frames = 3;

    private const float Distance = 6;

    private sealed record Group(string Name, IReadOnlyList<Action<Node3D>> Things, Func<Control>? Screen);

    private readonly Node _root;
    private readonly ErrorLog _errors;
    private readonly bool _draws;
    private readonly HashSet<string> _done = [];
    private readonly Queue<Group> _groups = new();
    private readonly List<(Node3D Stage, int Since)> _shown = [];
    private readonly List<Node3D> _kept = []; // outside the tree
    private CanvasLayer? _cover;
    private ProgressBar? _bar;
    private int _next, _frame;

    /// <param name="draws">False: things are made, to find mistakes, but not shown.</param>
    public Warmup(Node root, ErrorLog errors, bool draws)
    {
        (_root, _errors, _draws) = (root, errors, draws);
        root.TreeExiting += () =>
        {
            foreach (var stage in _kept.Where(GodotObject.IsInstanceValid)) stage.Free();
            _kept.Clear();
        };
    }

    public bool Busy => _groups.Count > 0;

    /// <summary>How much of the current group is done, 0..1.</summary>
    public float Share => _groups.TryPeek(out var group) ? (float)_next / group.Things.Count : 1;

    public void Add(string name, IReadOnlyList<Action<Node3D>> things, Func<Control>? screen)
    {
        if (things.Count == 0 || _done.Contains(name) || _groups.Any(g => g.Name == name)) return;
        if (_draws)
        {
            _groups.Enqueue(new Group(name, things, screen));
            if (_groups.Count == 1) Cover(screen);
            return;
        }
        _done.Add(name);
        foreach (var thing in things) TakeAway(Show(thing));
    }

    /// <summary>Call every frame while <see cref="Busy"/>. Starts one thing.</summary>
    public void Frame()
    {
        _frame++;
        while (_shown.Count > 0 && _frame - _shown[0].Since >= Frames)
        {
            TakeAway(_shown[0].Stage);
            _shown.RemoveAt(0);
        }
        var group = _groups.Peek();
        if (_next < group.Things.Count)
        {
            _shown.Add((Show(group.Things[_next++]), _frame));
        }
        else if (_shown.Count == 0)
        {
            _done.Add(group.Name);
            _groups.Dequeue();
            _next = 0;
            Uncover();
            if (_groups.TryPeek(out var following)) Cover(following.Screen);
        }
        if (_bar != null) _bar.Value = Share;
        if (_root.GetViewport().GetCamera3D() is { } camera)
            foreach (var (stage, _) in _shown.Where(s => GodotObject.IsInstanceValid(s.Stage))) stage.GlobalTransform = InFrontOf(camera);
    }

    /// <summary>The game that wanted it is gone.</summary>
    public void Cancel()
    {
        foreach (var (stage, _) in _shown) TakeAway(stage);
        _shown.Clear();
        _groups.Clear();
        _next = 0;
        Uncover();
    }

    private static Transform3D InFrontOf(Camera3D camera) => camera.GlobalTransform.Orthonormalized().TranslatedLocal(Vector3.Forward * Distance);

    private Node3D Show(Action<Node3D> thing)
    {
        // The game may be paused, or stand still behind the cover.
        var stage = _root.Add(new Node3D { ProcessMode = Node.ProcessModeEnum.Always }, "Warmup");
        if (_root.GetViewport().GetCamera3D() is { } camera) stage.GlobalTransform = InFrontOf(camera);
        _errors.Try("Warm", () => thing(stage));
        return stage;
    }

    /// <summary>It stays in memory: Godot forgets a shader when the last thing that uses it is gone.</summary>
    private void TakeAway(Node3D stage)
    {
        if (!GodotObject.IsInstanceValid(stage)) return; // it removed itself
        _root.RemoveChild(stage);
        _kept.Add(stage);
    }

    private void Cover(Func<Control>? screen)
    {
        _cover = _root.Add(new CanvasLayer { Layer = 110, ProcessMode = Node.ProcessModeEnum.Always }, "WarmupCover"); // above the menu
        Control? own = null;
        if (screen != null) _errors.Try("Warm", () => own = screen());
        _cover.Add(own ?? Plain()).SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    /// <summary>A bright screen with a thin bar.</summary>
    private Control Plain()
    {
        var plain = new ColorRect { Color = new Color(0.90f, 0.95f, 0.98f) };
        _bar = plain.Add(new ProgressBar { MaxValue = 1, Step = 0, ShowPercentage = false, AnchorLeft = 0.35f, AnchorRight = 0.65f, AnchorTop = 0.8f, AnchorBottom = 0.8f, OffsetBottom = 6 });
        foreach (var (part, color) in new[] { ("background", new Color(0.78f, 0.85f, 0.90f)), ("fill", new Color(0.35f, 0.62f, 0.82f)) })
        {
            var box = new StyleBoxFlat { BgColor = color };
            box.SetCornerRadiusAll(3);
            _bar.AddThemeStyleboxOverride(part, box);
        }
        return plain;
    }

    private void Uncover()
    {
        _bar = null;
        _cover?.QueueFree();
        _cover = null;
    }
}
