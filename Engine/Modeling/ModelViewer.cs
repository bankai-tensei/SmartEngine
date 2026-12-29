using System.Globalization;
using Godot;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

/// <summary>
/// Shows .glb files as they look in Godot. Compiled into the project `smart models` generates in .smart/viewer:
/// <code>
/// -- --models &lt;dir&gt; name...                window: orbit with the mouse; files are reloaded when they change
/// -- --models &lt;dir&gt; --out &lt;dir&gt; name...    writes &lt;name&gt;.png (views and animation frames) and _all.png, then quits
/// </code>
/// </summary>
public partial class ModelViewer : Node
{
    private const int Big = 512, Small = 256, Width = Big + 4 * Small, Bar = 30, FramesPerClip = 6;

    private sealed record Shot(string Label, float Yaw, float Pitch, string? Clip = null, float At = 0);

    // Yaw 0 looks at the front, which is -Z like everything in Godot.
    private static readonly Shot[] Views =
    [
        new("", 35, 22), new("front (-Z)", 0, 0), new("side (-X)", 90, 0), new("back (+Z)", 180, 0), new("side (+X)", -90, 0),
        new("top", 0, 89), new("bottom", 0, -89), new("back, above", 215, 25), new("front, below", 35, -20),
    ];

    private readonly List<string> _names = [];
    private string _dir = "";
    private string? _out;
    private Node3D? _model;
    private AnimationPlayer? _animation;
    private Camera3D _camera = null!;
    private Aabb _bounds;

    // window mode
    private int _index, _clip;
    private float _yaw = 35, _pitch = 22, _zoom = 1;
    private DateTime _loaded;
    private Label _text = null!;

    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--models") _dir = args[++i];
                else if (args[i] == "--out") _out = args[++i];
                else _names.Add(args[i]);
            }
            if (_out != null)
            {
                await WriteSheets(_out);
                GetTree().Quit();
                return;
            }
            AddStage(this);
            _text = this.AddHud().AddLabel("", new Vector2(14, 10), 18);
            Open(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    // ---------------------------------------------------------------- stage

    private void AddStage(Node parent)
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.45f, 0.6f, 0.85f), SkyHorizonColor = new Color(0.9f, 0.93f, 1),
            GroundHorizonColor = new Color(0.9f, 0.93f, 1), GroundBottomColor = new Color(0.5f, 0.5f, 0.52f),
        };
        parent.Add(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.36f, 0.4f, 0.47f),
                Sky = new Sky { SkyMaterial = sky },
                AmbientLightSource = Godot.Environment.AmbientSource.Sky,
                AmbientLightEnergy = 0.4f,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                TonemapWhite = 6,
                SsaoEnabled = true,
                GlowEnabled = true,
                GlowIntensity = 0.4f,
            },
        });
        // From the front left, so that the three-quarter view shows a lit and a shaded side.
        parent.Add(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 160, 0), LightEnergy = 1.15f, ShadowEnabled = true });
        parent.Add(new MeshInstance3D { Mesh = Grid(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, "Grid");
        _camera = parent.Add(new Camera3D { Fov = 30 });
    }

    /// <summary>One square per metre at y = 0; the way to the front (-Z) is marked.</summary>
    private static ImmediateMesh Grid()
    {
        const int half = 10;
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        });
        void Line(Vector3 a, Vector3 b, Color c)
        {
            mesh.SurfaceSetColor(c);
            mesh.SurfaceAddVertex(a);
            mesh.SurfaceSetColor(c);
            mesh.SurfaceAddVertex(b);
        }
        for (int i = -half; i <= half; i++)
        {
            var c = new Color(1, 1, 1, i == 0 ? 0.35f : 0.14f);
            Line(new Vector3(i, 0, i == 0 ? 0 : -half), new Vector3(i, 0, half), c);
            Line(new Vector3(-half, 0, i), new Vector3(half, 0, i), c);
        }
        Line(Vector3.Zero, new Vector3(0, 0, -half), new Color(0.3f, 0.65f, 1));
        mesh.SurfaceEnd();
        return mesh;
    }

    private void Load(Node parent, string name)
    {
        _model?.Free();
        _model = null;
        var path = Path.Combine(_dir, name + ".glb");
        _loaded = File.GetLastWriteTimeUtc(path);
        var state = new GltfState();
        var document = new GltfDocument();
        var error = document.AppendFromFile(path, state);
        if (error != Error.Ok) throw new InvalidDataException($"{path}: {error}");
        // Seeking (see Pose) does not reset parts a clip has no track for: keep the tracks that never change.
        _model = parent.Add((Node3D)document.GenerateScene(state, removeImmutableTracks: false));
        ViewKit.UseVertexColors(_model);
        _animation = _model.FindAnimation();
        _bounds = Bounds();
    }

    private string[] Clips => _animation?.GetAnimationList() ?? [];

    private void Pose(string? clip, float at)
    {
        if (_animation == null) return;
        if (clip == null)
        {
            _animation.Stop();
            return;
        }
        _animation.Play(clip);
        _animation.Pause();
        _animation.Seek(at * _animation.GetAnimation(clip).Length, update: true);
    }

    private Aabb Bounds()
    {
        Aabb? all = null;
        foreach (var mesh in _model!.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
        {
            var box = mesh.GlobalTransform * mesh.GetAabb();
            all = all?.Merge(box) ?? box;
        }
        return all ?? new Aabb(Vector3.Zero, Vector3.One);
    }

    private void Aim(Aabb bounds, float yaw, float pitch, float zoom = 1)
    {
        float y = Mathf.DegToRad(yaw), p = Mathf.DegToRad(pitch), radius = Mathf.Max(bounds.Size.Length() / 2, 0.01f);
        var direction = new Vector3(-Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), -Mathf.Cos(y) * Mathf.Cos(p));
        float distance = radius / Mathf.Sin(Mathf.DegToRad(_camera.Fov / 2)) * zoom;
        _camera.Near = Mathf.Max(distance - radius * 3, distance * 0.02f);
        _camera.Far = distance + radius * 12;
        _camera.LookAtFromPosition(bounds.GetCenter() + direction * distance, bounds.GetCenter());
    }

    private string Describe(string name)
    {
        long triangles = 0;
        foreach (var mesh in _model!.FindChildren("*", nameof(MeshInstance3D), owned: false).Cast<MeshInstance3D>())
            triangles += mesh.Mesh.GetFaces().Length / 3;
        return string.Create(CultureInfo.InvariantCulture,
            $"{name}    {_bounds.Size.X:0.00} x {_bounds.Size.Y:0.00} x {_bounds.Size.Z:0.00} m, y {_bounds.Position.Y:0.00} to {_bounds.End.Y:0.00}    {triangles} triangles");
    }

    // ---------------------------------------------------------------- pictures

    private async Task WriteSheets(string folder)
    {
        var stage = this.Add(new SubViewport
        {
            Size = new Vector2I(Big, Big), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        });
        AddStage(stage);
        for (int i = 0; i < 4; i++) await Drawn(); // the sky's light needs a few frames

        var overview = new List<(string, ImageTexture)>();
        foreach (var name in _names)
        {
            Load(stage, name);
            var title = Describe(name);
            var shots = Views.ToList();
            // Clips may leave the resting bounds: keep the camera still, but far enough for all of their frames.
            var moving = _bounds;
            foreach (var clip in Clips)
            {
                for (int i = 0; i < FramesPerClip; i++)
                {
                    float at = i / (FramesPerClip - 1f);
                    Pose(clip, at);
                    moving = moving.Merge(Bounds());
                    var label = i > 0 ? $"{at:0%}" : string.Create(CultureInfo.InvariantCulture, $"{clip}  {_animation!.GetAnimation(clip).Length:0.0#} s");
                    shots.Add(new Shot(label, 35, 15, clip, at));
                }
            }
            // A pose stays until a clip changes it: the resting views come from a fresh copy.
            if (Clips.Length > 0) Load(stage, name);

            var pictures = new List<ImageTexture>();
            foreach (var shot in shots)
            {
                if (shot.Clip != null) Pose(shot.Clip, shot.At);
                Aim(shot.Clip == null ? _bounds : moving, shot.Yaw, shot.Pitch);
                await Drawn();
                pictures.Add(ImageTexture.CreateFromImage(stage.GetTexture().GetImage()));
            }
            overview.Add((name, pictures[0]));

            var cells = new List<(Rect2, string, Texture2D)>();
            for (int i = 0; i < shots.Count; i++)
            {
                int k = i - 1, c = i - Views.Length;
                var rect = i == 0 ? new Rect2(0, Bar, Big, Big)
                    : c < 0 ? new Rect2(Big + k % 4 * Small, Bar + k / 4 * Small, Small, Small)
                    : new Rect2(c % FramesPerClip * Small, Bar + Big + c / FramesPerClip * Small, Small, Small);
                cells.Add((rect, shots[i].Label, pictures[i]));
            }
            await Save(Path.Combine(folder, name + ".png"), title, cells);
        }
        if (_names.Count > 1)
        {
            await Save(Path.Combine(folder, "_all.png"), $"{_names.Count} models (not to scale)", overview
                .Select((m, i) => (new Rect2(i % 6 * Small, Bar + i / 6 * Small, Small, Small), m.Item1, (Texture2D)m.Item2)).ToList());
        }
    }

    private async Task Save(string path, string title, List<(Rect2 Rect, string Label, Texture2D Picture)> cells)
    {
        var sheet = new PictureSheet(this, new Vector2I(Width, (int)cells.Max(c => c.Rect.End.Y)), title);
        foreach (var (rect, text, picture) in cells)
        {
            sheet.Picture(picture, rect.Grow(-1));
            sheet.Label(text, rect.Position + new Vector2(8, 4), 14);
        }
        await Drawn();
        await Drawn();
        sheet.Save(path);
    }

    private async Task Drawn() => await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

    // ---------------------------------------------------------------- window

    private void Open(int index)
    {
        _index = Mathf.PosMod(index, _names.Count);
        Load(this, _names[_index]);
        PlayClip(_clip);
    }

    private void PlayClip(int clip)
    {
        var clips = Clips;
        _clip = clips.Length == 0 ? 0 : Mathf.PosMod(clip, clips.Length);
        if (clips.Length > 0)
        {
            _animation!.GetAnimation(clips[_clip]).LoopMode = Animation.LoopModeEnum.Linear;
            _animation.Play(clips[_clip]);
        }
        _text.Text = Describe(_names[_index]) + (clips.Length > 0 ? $"    clip: {clips[_clip]}" : "")
            + "\nDrag: turn    Wheel: zoom    Left / Right: model    Up / Down: clip    Esc: close";
    }

    public override void _Process(double delta)
    {
        if (_out != null || _model == null) return;
        Aim(_bounds, _yaw, _pitch, _zoom);
        if (File.GetLastWriteTimeUtc(Path.Combine(_dir, _names[_index] + ".glb")) == _loaded) return;
        try
        {
            Open(_index);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException)
        {
            _text.Text = ex.Message; // being written or broken: the next change tries again
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_out != null) return;
        switch (e)
        {
            case InputEventMouseMotion m when m.ButtonMask != 0:
                _yaw += m.Relative.X * 0.4f;
                _pitch = Mathf.Clamp(_pitch + m.Relative.Y * 0.4f, -89, 89);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp }: _zoom = Mathf.Max(0.2f, _zoom * 0.9f); break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown }: _zoom = Mathf.Min(4, _zoom / 0.9f); break;
            case InputEventKey { Pressed: true, Keycode: Key.Right }: Open(_index + 1); break;
            case InputEventKey { Pressed: true, Keycode: Key.Left }: Open(_index - 1); break;
            case InputEventKey { Pressed: true, Keycode: Key.Down }: PlayClip(_clip + 1); break;
            case InputEventKey { Pressed: true, Keycode: Key.Up }: PlayClip(_clip - 1); break;
            case InputEventKey { Pressed: true, Keycode: Key.Escape }: GetTree().Quit(); break;
        }
    }
}
