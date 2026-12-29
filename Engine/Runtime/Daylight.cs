using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>Weather and time of a bright day outdoors.</summary>
public sealed record DaylightOptions
{
    /// <summary>Height of the sun above the horizon, in degrees.</summary>
    public float SunHeight { get; init; } = 48;

    /// <summary>Where the sun stands, in degrees: 0 = towards -Z, 90 = towards +X.</summary>
    public float SunDirection { get; init; } = 130;

    /// <summary>Part of the sky with clouds, 0..1.</summary>
    public float Clouds { get; init; } = 0.45f;

    /// <summary>Another number gives other clouds.</summary>
    public float CloudSeed { get; init; } = 1;

    /// <summary>0 = air after rain, 1 = summer haze.</summary>
    public float Haze { get; init; } = 0.35f;

    /// <summary>A photographed sky instead of the computed one: res:// path of an HDR panorama (.hdr, .exr), whole (2:1) or
    /// only its upper half (4:1). It is turned so that its sun stands at <see cref="SunDirection"/>; the height of the
    /// sun is taken from the picture. Clouds and haze of these options then do not change the sky.</summary>
    public string? SkyPhoto { get; init; }

    /// <summary>Brightness of the sky in the photo compared to the computed one.</summary>
    public float SkyPhotoLight { get; init; } = 1;

    /// <summary>For painted worlds and <see cref="ToonLook"/>: a lit surface shows its colour exactly as it was chosen.
    /// No film look that dulls strong colours, no adapting eyes; <see cref="Saturation"/> and <see cref="Contrast"/> do nothing.</summary>
    public bool Anime { get; init; }

    /// <summary>1.2 = strong summer colours, 1 = like a photo.</summary>
    public float Saturation { get; init; } = 1.2f;

    public float Contrast { get; init; } = 1.1f;

    /// <summary>Brightness of the picture, like the exposure of a camera.</summary>
    public float Exposure { get; init; } = 1;

    /// <summary>The picture gets brighter in the shade and indoors, as eyes and cameras do it.</summary>
    public bool EyesAdapt { get; init; } = true;

    /// <summary>Metres from the camera within which things cast shadows.</summary>
    public float ShadowDistance { get; init; } = 140;

    /// <summary>Strength of that bounced light: more makes rooms and shade brighter.</summary>
    public float Bounce { get; init; } = 1.9f;

    /// <summary>Light that bounces off lit surfaces into the shade. Costs graphics time; off at low quality.</summary>
    public bool BouncedLight { get; init; } = true;
}

/// <summary>
/// Sun, sky with clouds (<see cref="ComputedSky"/> or <see cref="PhotoSky"/>), and the camera settings of a photo-like day.
/// </summary>
public sealed class Daylight
{
    private const float SunLight = 2.7f;

    private static ISkyPicture? _shown; // the last one

    /// <summary>Name of the setting for the quality of the graphics: 0 = fast, 1 = normal, 2 = fine.</summary>
    public const string Quality = "graphics";

    /// <summary>Ready-made line for the settings screen: <c>MenuOptions.Settings</c>.</summary>
    public static GameSetting QualitySetting => OS.GetLocaleLanguage() == "ja"
        ? GameSetting.Choice(Quality, "画質", 1, "軽い", "標準", "きれい")
        : GameSetting.Choice(Quality, "Graphics", 1, "Fast", "Normal", "Fine");

    private readonly DaylightOptions _options;
    private readonly ISkyPicture _sky;

    /// <param name="settings">The runner's settings: the player can change <see cref="Quality"/> while the game runs.</param>
    public Daylight(Node root, DaylightOptions? options = null, SmartEngine.Core.SettingsStore? settings = null)
    {
        var o = _options = options ?? new DaylightOptions();
        _sky = o.SkyPhoto == null ? new ComputedSky(root, o, SunLight) : new PhotoSky(o);
        Environment = CreateEnvironment(o, SkyMaterial);
        var world = new WorldEnvironment { Environment = Environment };
        if (o.EyesAdapt && !o.Anime)
            world.CameraAttributes = new CameraAttributesPractical
            {
                AutoExposureEnabled = true, AutoExposureScale = 0.36f, AutoExposureSpeed = 2.5f,
                AutoExposureMinSensitivity = 95, AutoExposureMaxSensitivity = 480,
            };
        root.Add(world, "Daylight");
        Sun = root.Add(CreateSun(o), "Sun");
        Toon.ToSun = ToSun;
        Toon.FitTo(Environment);
        Sun.LookAtFromPosition(ToSun, Vector3.Zero, Mathf.Abs(ToSun.Y) > 0.99f ? Vector3.Right : Vector3.Up);

        bool known = _sky.Ready && _sky.SameAs(_shown);
        _shown = _sky;
        if (!known) Curtain(root);

        void Apply() => SetQuality(root.GetViewport(), (int)MathF.Round(settings?.Get(Quality, 1) ?? 1));
        Apply();
        if (settings == null) return;
        void Changed(string name)
        {
            if (name == Quality) Apply();
        }
        settings.Changed += Changed;
        root.TreeExiting += () => settings.Changed -= Changed;
    }

    private static Godot.Environment CreateEnvironment(DaylightOptions o, ShaderMaterial sky) => new()
    {
        BackgroundMode = Godot.Environment.BGMode.Sky,
        Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size256, ProcessMode = Sky.ProcessModeEnum.Quality },
        AmbientLightSource = Godot.Environment.AmbientSource.Sky,
        ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
        TonemapMode = o.Anime ? Godot.Environment.ToneMapper.Linear : Godot.Environment.ToneMapper.Agx,
        TonemapExposure = o.Exposure * (o.Anime ? 1 / SunLight : 1), // sunlit white is white
        AdjustmentEnabled = !o.Anime,
        AdjustmentContrast = o.Contrast,
        AdjustmentSaturation = o.Saturation,
        // Light from one thing to the next, and the shade where they touch: does the work of SSAO as well.
        SsilIntensity = 1.5f,
        SsrMaxSteps = 48,
        SsrFadeIn = 0.2f,
        SsrDepthTolerance = 0.3f,
        SdfgiEnabled = o.BouncedLight,
        SdfgiUseOcclusion = true,
        SdfgiReadSkyLight = true,
        SdfgiCascades = 4,
        SdfgiEnergy = o.Bounce,
        SdfgiBounceFeedback = 0.6f,
        SdfgiMinCellSize = 0.15f,
        SdfgiYScale = Godot.Environment.SdfgiyScale.Scale75Percent,
        GlowEnabled = true,
        GlowIntensity = 0.35f,
        GlowBloom = 0,
        GlowHdrThreshold = 1.6f,
        // Air between the camera and far things: takes the colour of the sky behind them.
        FogEnabled = true,
        FogDensity = Mathf.Lerp(0.00006f, 0.0005f, o.Haze),
        FogAerialPerspective = 1,
        FogSkyAffect = 0,
        FogSunScatter = 0.05f,
    };

    private static DirectionalLight3D CreateSun(DaylightOptions o) => new()
    {
        LightColor = (o.Anime ? new Color(1, 0.985f, 0.955f) : new Color(1, 0.955f, 0.88f)).Lerp(new Color(1, 0.72f, 0.42f), Mathf.Clamp(1 - o.SunHeight / 25, 0, 1)),
        LightEnergy = SunLight,
        LightAngularDistance = o.Anime ? 0 : 0.53f, // drawn shadows have a clear border
        ShadowEnabled = true,
        ShadowBlur = o.Anime ? 0.5f : 1,
        ShadowNormalBias = 1.2f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
        DirectionalShadowMaxDistance = o.ShadowDistance,
        DirectionalShadowSplit1 = 0.06f,
        DirectionalShadowSplit2 = 0.18f,
        DirectionalShadowSplit3 = 0.45f,
        DirectionalShadowBlendSplits = true,
    };

    /// <param name="around">0 = towards -Z, a quarter turn = towards +X.</param>
    internal static Vector3 Direction(float around, float up) =>
        new(Mathf.Sin(around) * Mathf.Cos(up), Mathf.Sin(up), -Mathf.Cos(around) * Mathf.Cos(up));

    /// <summary>A bright veil until the sky is drawn and the eyes have adapted.</summary>
    private static void Curtain(Node root)
    {
        var layer = root.Add(new CanvasLayer { Layer = 0 }, "DaylightCurtain");
        var veil = layer.Add(new ColorRect { Color = new Color(0.90f, 0.95f, 0.98f), MouseFilter = Control.MouseFilterEnum.Ignore });
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var tree = root.GetTree();
        double left = 1.1;
        void Fade()
        {
            if (!GodotObject.IsInstanceValid(layer))
            {
                tree.ProcessFrame -= Fade;
                return;
            }
            if (!Ready) return;
            left -= tree.Root.GetProcessDeltaTime();
            veil.Modulate = new Color(1, 1, 1, Mathf.Clamp((float)left / 0.7f, 0, 1));
            if (left > 0) return;
            tree.ProcessFrame -= Fade;
            layer.QueueFree();
        }
        tree.ProcessFrame += Fade;
    }

    private void SetQuality(Viewport screen, int quality)
    {
        // Only a part of the pixels is computed in each frame, the rest comes from earlier ones (FSR 2). That also calms
        // thin blades, wires and far leaves, which shimmer without it.
        screen.Scaling3DMode = Viewport.Scaling3DModeEnum.Fsr2;
        screen.Scaling3DScale = quality switch { <= 0 => 0.5f, 1 => 0.67f, _ => 1 };
        screen.MeshLodThreshold = quality switch { <= 0 => 3, 1 => 1.5f, _ => 1 };
        Environment.SdfgiEnabled = _options.BouncedLight && quality > 0;
        Environment.SsilEnabled = quality > 0;
        // At half size the edges of near things turn into saw teeth when the picture is scaled up.
        RenderingServer.EnvironmentSetSsilQuality(RenderingServer.EnvironmentSsilQuality.Medium, false, 0.5f, 4, 50, 300);
        // Fewer samples at the rim of a shadow: hardly to be seen, saves about 1 ms.
        RenderingServer.DirectionalSoftShadowFilterSetQuality(quality > 1 || _options.Anime ? RenderingServer.ShadowQuality.SoftLow : RenderingServer.ShadowQuality.SoftVeryLow);
        Environment.SsrEnabled = quality > 1;
        // Without the bounced light the whole sky shines into every room.
        Environment.AmbientLightEnergy = Environment.SdfgiEnabled ? 1 : 0.8f;
        RenderingServer.DirectionalShadowAtlasSetSize(quality <= 0 ? 2048 : 4096, true);
        Sun.DirectionalShadowMaxDistance = _options.ShadowDistance * (quality <= 0 ? 0.5f : 1);
    }

    /// <summary>Shader code of <c>vec3 sky_colour(vec3 direction)</c>, for materials that mirror the sky themselves.</summary>
    internal string SkyFunction => _sky.Function;

    /// <summary>Gives a material with <see cref="SkyFunction"/> the picture of the sky.</summary>
    internal void ShowSky(ShaderMaterial material)
    {
        foreach (var name in _sky.Uniforms) material.SetShaderParameter(name, SkyMaterial.GetShaderParameter(name));
    }

    /// <summary>Direction towards the sun.</summary>
    public Vector3 ToSun => _sky.ToSun;

    public DirectionalLight3D Sun { get; }
    public Godot.Environment Environment { get; }
    public ShaderMaterial SkyMaterial => _sky.Material;

    /// <summary>True once the clouds are drawn, a few frames after the start. A photographed sky needs no drawing.</summary>
    public static bool Ready => _shown is { Ready: true };
}
