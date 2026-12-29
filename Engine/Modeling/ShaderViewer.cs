using Godot;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

/// <summary>
/// Compiles and shows the .gdshader files of a game. Compiled into the project `smart shaders` generates in
/// .smart/shaders, which has a copy of them in res://shaders:
/// <code>
/// -- --check name...         compiles each one. Godot logs the mistakes, after a line "[shader] name" (runs headless)
/// -- --out &lt;dir&gt; name...     writes &lt;name&gt;.png: how it looks at three moments
/// </code>
/// </summary>
public partial class ShaderViewer : Node
{
    private const int Width = 560, Height = 420, Bar = 30, Gap = 2;
    private const double Between = 0.7; // seconds from picture to picture

    public override async void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if (args[0] == "--check")
            {
                foreach (var name in args.Skip(1))
                {
                    GD.Print($"[shader] {name}");
                    var shader = GD.Load<Shader>(PathOf(name));
                    _ = shader.GetRid(); // compiled when first used, not when loaded
                    if (shader.Code.Trim().Length == 0) GD.PushError("Shader type is missing"); // Godot says nothing
                }
                GD.Print("[shader]");
            }
            else
            {
                foreach (var name in args.Skip(2)) await Show(name, Path.Combine(args[1], name + ".png"));
            }
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private static string PathOf(string name) => $"res://shaders/{name}.gdshader";

    private async Task Show(string name, string file)
    {
        var shader = GD.Load<Shader>(PathOf(name));
        var mode = shader.GetMode();
        bool overlay = mode == Shader.Mode.Spatial && shader.Code.Contains("POSITION =", StringComparison.Ordinal)
            || mode == Shader.Mode.CanvasItem && shader.Code.Contains("hint_screen_texture", StringComparison.Ordinal);
        var material = new ShaderMaterial { Shader = shader };

        var scene = NewViewport();
        var environment = AddStage(scene);
        if (mode != Shader.Mode.Spatial || overlay) AddThings(scene, null);
        var viewport = scene;
        Texture2D? plain = null;
        if (overlay || mode == Shader.Mode.CanvasItem)
        {
            await Frames(8);
            plain = ImageTexture.CreateFromImage(scene.GetTexture().GetImage());
        }
        var kind = mode.ToString();
        switch (mode)
        {
            case Shader.Mode.Spatial when overlay:
                _ = new ScreenEffect(scene, shader);
                kind = "spatial, over the whole picture";
                break;
            case Shader.Mode.Spatial:
                AddThings(scene, material);
                break;
            case Shader.Mode.CanvasItem:
                viewport = NewViewport();
                if (overlay)
                {
                    AddPicture(viewport, plain!, Vector2.Zero, new Vector2(Width, Height));
                    _ = new ScreenEffect(viewport, shader);
                    kind = "canvas_item, over the whole picture";
                }
                else
                {
                    AddSquares(viewport);
                    AddPicture(viewport, plain!, new Vector2(Width, Height) * 0.1f, new Vector2(Width, Height) * 0.8f).Material = material;
                    kind = "canvas_item, on a picture";
                }
                break;
            case Shader.Mode.Sky:
                environment.Sky = new Sky { SkyMaterial = material };
                environment.BackgroundMode = Godot.Environment.BGMode.Sky;
                break;
            case Shader.Mode.Particles:
                scene.Add(new GpuParticles3D
                {
                    ProcessMaterial = material, Amount = 200, Lifetime = 2, UseFixedSeed = true, Position = new Vector3(0, 1, 0.6f),
                    VisibilityAabb = new Aabb(Vector3.One * -50, Vector3.One * 100),
                    DrawPass1 = new SphereMesh { Radius = 0.04f, Height = 0.08f, Material = new StandardMaterial3D { AlbedoColor = new Color(1, 0.35f, 0.1f), VertexColorUseAsAlbedo = true } },
                });
                break;
            case Shader.Mode.Fog:
                environment.VolumetricFogEnabled = true;
                environment.VolumetricFogDensity = 0; // only what the shader makes
                scene.Add(new FogVolume { Material = material, Size = new Vector3(5, 3, 5), Position = new Vector3(0, 1.5f, 0) });
                break;
            default:
                kind += ", not shown: only compiled";
                break;
        }

        var pictures = new List<(string, Texture2D)>();
        if (overlay) pictures.Add(("without", plain!));
        double time = 0;
        for (int i = 0; pictures.Count < 3; i++)
        {
            int frames = (int)Math.Round((i == 0 ? 0.5 : Between) * 60);
            await Frames(frames);
            time += frames / 60.0;
            pictures.Add((FormattableString.Invariant($"{time:0.0} s"), ImageTexture.CreateFromImage(viewport.GetTexture().GetImage())));
        }
        // Without a value from the game a texture is plain white: the picture says little then.
        var blank = shader.GetShaderUniformList().Select(u => u.AsGodotDictionary())
            .Where(u => u["type"].As<Variant.Type>() == Variant.Type.Object).Select(u => u["name"].AsString()).ToList();
        await Save(file, $"{name}    {kind}" + (blank.Count > 0 ? $"    no texture here: {string.Join(", ", blank)}" : ""), pictures);
        scene.QueueFree();
        if (viewport != scene) viewport.QueueFree();
    }

    private SubViewport NewViewport() => this.Add(new SubViewport
    {
        Size = new Vector2I(Width, Height), OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
    });

    /// <summary>A bright day, with the sun from the front left.</summary>
    private static Godot.Environment AddStage(Node parent)
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky
            {
                SkyMaterial = new ProceduralSkyMaterial
                {
                    SkyTopColor = new Color(0.3f, 0.52f, 0.85f), SkyHorizonColor = new Color(0.8f, 0.88f, 0.96f),
                    GroundHorizonColor = new Color(0.8f, 0.88f, 0.96f), GroundBottomColor = new Color(0.5f, 0.5f, 0.52f),
                },
            },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.6f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapWhite = 6,
        };
        parent.Add(new WorldEnvironment { Environment = environment });
        parent.Add(new DirectionalLight3D { RotationDegrees = new Vector3(-48, -35, 0), LightEnergy = 1.2f, ShadowEnabled = true });
        parent.Add(new Camera3D { Fov = 42 }).LookAtFromPosition(new Vector3(0, 2.3f, 6.2f), new Vector3(0, 0.75f, 0));
        return environment;
    }

    /// <summary>A ball, a box and a piece of floor.</summary>
    /// <param name="material">Null: different colours, with more things further away and a glass ball, for effects over the whole picture.</param>
    private static void AddThings(Node parent, Material? material)
    {
        static StandardMaterial3D Plain(float r, float g, float b, float a = 1) => new()
        {
            AlbedoColor = new Color(r, g, b, a), Roughness = a < 1 ? 0.1f : 0.6f,
            Transparency = a < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        };
        parent.Add(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(400, 400) }, MaterialOverride = Plain(0.62f, 0.62f, 0.58f), Position = new Vector3(0, -0.4f, 0) });
        // Fine meshes, for shaders that move the vertices.
        parent.Add(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(5, 3), SubdivideWidth = 100, SubdivideDepth = 60 }, MaterialOverride = material ?? Plain(0.45f, 0.62f, 0.35f) });
        parent.Add(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.75f, Height = 1.5f, RadialSegments = 96, Rings = 48 }, MaterialOverride = material ?? Plain(0.9f, 0.35f, 0.25f), Position = new Vector3(-1.05f, 0.85f, 0) });
        parent.Add(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Vector3.One * 1.2f, SubdivideWidth = 24, SubdivideHeight = 24, SubdivideDepth = 24 },
            MaterialOverride = material ?? Plain(0.95f, 0.8f, 0.4f), Position = new Vector3(1.05f, 0.65f, 0), RotationDegrees = new Vector3(0, 28, 0),
        });
        if (material != null) return;
        parent.Add(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f }, MaterialOverride = Plain(0.2f, 0.5f, 0.95f, 0.6f), Position = new Vector3(0.05f, 0.4f, 1) });
        for (int i = 0; i < 6; i++)
            parent.Add(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.5f, 5, 1.5f) }, MaterialOverride = Plain(0.85f, 0.87f, 0.9f), Position = new Vector3(i % 2 == 0 ? -4.5f - i : 4.5f + i, 2, -5 - i * 7) });
    }

    private static TextureRect AddPicture(Node parent, Texture2D picture, Vector2 position, Vector2 size) => parent.Add(new TextureRect
    {
        // Before the size: a TextureRect is never smaller than its texture otherwise.
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = picture, Position = position, Size = size,
    });

    /// <summary>Light squares, so that one sees what is transparent.</summary>
    private static void AddSquares(Node parent)
    {
        const int side = 28;
        for (int y = 0; y * side < Height; y++)
            for (int x = 0; x * side < Width; x++)
                parent.Add(new ColorRect { Color = (x + y) % 2 == 0 ? Colors.White : new Color(0.82f, 0.84f, 0.87f), Position = new Vector2(x, y) * side, Size = Vector2.One * side });
    }

    private async Task Save(string path, string title, List<(string Label, Texture2D Picture)> pictures)
    {
        var sheet = new PictureSheet(this, new Vector2I(pictures.Count * (Width + Gap) - Gap, Bar + Height), title);
        for (int i = 0; i < pictures.Count; i++)
        {
            var at = new Vector2(i * (Width + Gap), Bar);
            sheet.Picture(pictures[i].Picture, new Rect2(at, Width, Height));
            var label = sheet.Label(pictures[i].Label, at + new Vector2(8, 4), 15);
            label.AddThemeConstantOverride("outline_size", 5);
            label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.6f));
        }
        await Frames(2);
        sheet.Save(path);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
}
