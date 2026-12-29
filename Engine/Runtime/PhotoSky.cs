using System.Runtime.InteropServices;
using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>A photographed sky, see <see cref="DaylightOptions.SkyPhoto"/>.</summary>
internal sealed class PhotoSky : ISkyPicture
{
    private readonly string _path;

    public PhotoSky(DaylightOptions options)
    {
        _path = options.SkyPhoto!;
        var photo = ViewKit.Load<Texture2D>(_path);
        var sun = FindSun(photo);
        float around = Mathf.DegToRad(options.SunDirection);
        ToSun = Daylight.Direction(around, sun.Height);
        Material = new ShaderMaterial { Shader = new Shader { Code = Code } };
        Material.SetShaderParameter("panorama", photo);
        Material.SetShaderParameter("panorama_turn", sun.Around - around / Mathf.Tau);
        Material.SetShaderParameter("panorama_rows", IsHalf(photo.GetWidth(), photo.GetHeight()) ? 1f : 0.5f);
        Material.SetShaderParameter("panorama_light", options.SkyPhotoLight * 0.42f / sun.Light);
    }

    public Vector3 ToSun { get; }
    public ShaderMaterial Material { get; }
    public string Function => Look;
    public IReadOnlyList<string> Uniforms { get; } = ["panorama", "panorama_turn", "panorama_rows", "panorama_light"];
    public bool Ready => true;

    public bool SameAs(ISkyPicture? other) => other is PhotoSky sky && sky._path == _path;

    /// <summary>Only the part above the horizon.</summary>
    private static bool IsHalf(int width, int height) => width >= height * 3;

    /// <summary>Where the sun is in the picture (part of the whole turn, height in radians), and the usual brightness.</summary>
    private static (float Around, float Height, float Light) FindSun(Texture2D photo)
    {
        var image = photo.GetImage();
        if (image.IsCompressed()) image.Decompress();
        image.Convert(Image.Format.Rgbf);
        bool half = IsHalf(image.GetWidth(), image.GetHeight());
        image.Resize(1024, half ? 256 : 512, Image.Interpolation.Lanczos);
        var pixels = MemoryMarshal.Cast<byte, float>(image.GetData());
        float best = 0;
        int at = 0;
        var all = new List<float>();
        for (int i = 0; i < 1024 * 256; i++)
        {
            float light = pixels[i * 3] * 0.21f + pixels[i * 3 + 1] * 0.72f + pixels[i * 3 + 2] * 0.07f;
            if (light > best) (best, at) = (light, i);
            if (i % 7 == 0) all.Add(light);
        }
        all.Sort();
        return ((at % 1024 + 0.5f) / 1024 - 0.5f, (1 - (at / 1024 + 0.5f) / 256) * Mathf.Pi / 2, MathF.Max(1e-4f, all[all.Count / 2]));
    }

    private const string Look = """
        uniform sampler2D panorama : filter_linear, repeat_enable;
        uniform float panorama_turn = 0.0;
        uniform float panorama_rows = 0.5;
        uniform float panorama_light = 1.0;

        vec3 sky_colour(vec3 d) {
            vec2 uv = vec2(atan(d.x, -d.z) / TAU + 0.5 + panorama_turn, acos(clamp(max(d.y, 0.002), 0.0, 1.0)) / (PI * 0.5) * panorama_rows);
            uv.y = clamp(uv.y, 0.0005, panorama_rows - 0.0015);
            return textureLod(panorama, uv, 0.0).rgb * panorama_light;
        }
        """;

    private const string Code = "shader_type sky;\n" + Look + """

        void sky() {
            vec3 d = EYEDIR;
            vec3 c = sky_colour(d);
            // The sun itself is a lamp of the scene: as light on surfaces it would count twice.
            float peak = max(c.r, max(c.g, c.b)), most = AT_CUBEMAP_PASS ? 5.0 : 60.0;
            c *= min(1.0, most / max(peak, 0.001));
            c *= mix(1.0, 0.32, smoothstep(0.0, -0.08, d.y));
            COLOR = c;
        }
        """;
}
