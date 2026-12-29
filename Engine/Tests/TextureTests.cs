using System.Text.Json;
using SmartEngine.Cli;

namespace SmartEngine.Tests;

/// <summary>textures/*.mjs to pictures. Needs Node.js and ffmpeg, like the command itself.</summary>
public sealed class TextureTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-textures-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private const string Wall = """
        export default { wall: () => surface({ metres: 3, size: 64, height: (u, v) => 0.01 * noise(u, v, 4), shade: () => ({ c: [0.5, 0.5, 0.5], r: 0.7 }) }) };
        """;

    private (string? Problem, string Output) Build(string source)
    {
        Assert.Null(TextureBuilder.Missing());
        File.WriteAllText(Path.Combine(_root, "game.json"), """{ "name": "Tactics" }""");
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        Directory.CreateDirectory(Path.Combine(_root, "textures"));
        File.WriteAllText(Path.Combine(_root, "textures", "walls.mjs"), "import { noise, surface } from 'smartengine/paint';\n" + source);
        var output = new List<string>();
        return (TextureBuilder.Build(GameProject.Load(_root), [], output), string.Join('\n', output));
    }

    private string Made(string file) => Path.Combine(_root, "assets", "textures", file);

    [Fact]
    public void MakesThePictures_TheirSize_AndTheImportSettings()
    {
        var (problem, output) = Build(Wall);
        Assert.True(problem == null, problem + output);
        TextureBuilder.WriteImportSettings(GameProject.Load(_root));
        foreach (var part in new[] { "color", "normal", "orm" })
        {
            Assert.Equal("RIFF"u8.ToArray(), File.ReadAllBytes(Made($"wall_{part}.webp"))[..4]);
            var import = File.ReadAllText(Made($"wall_{part}.webp.import"));
            Assert.Contains("mipmaps/generate=true", import);
            Assert.Contains("compress/mode=2", import);
        }
        Assert.Equal(3, JsonDocument.Parse(File.ReadAllText(Made("wall.json"))).RootElement.GetProperty("metres").GetDouble());
    }

    [Theory]
    [InlineData("")]
    [InlineData("side: 3, gather: 1, fan: 1, ")]
    public void Twigs_HaveATransparentGround(string shape)
    {
        var (problem, output) = Build("import { twig } from 'smartengine/paint';\nexport default { leaf: () => twig({ size: 64, twigs: 3, " + shape + "count: 30, length: [0.1, 0.2], width: 0.4, reach: 0.3, colors: [[0.1, 0.3, 0.1], [0.2, 0.5, 0.2]] }) };");
        Assert.True(problem == null, problem + output);
        var file = File.ReadAllBytes(Made("leaf_color.webp"));
        Assert.True(file.AsSpan().IndexOf("ALPH"u8) > 0 || file.AsSpan().IndexOf("VP8L"u8) > 0, "no alpha channel");
        Assert.False(File.Exists(Made("leaf_orm.webp")));
    }

    [Fact]
    public void UnchangedTextures_AreNotMadeAgain()
    {
        Build(Wall);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Made("wall_color.webp"), old);
        var steps = new Steps();
        Assert.True(TextureBuilder.Run(GameProject.Load(_root), steps));
        Assert.Equal(old, File.GetLastWriteTimeUtc(Made("wall_color.webp")));
    }

    [Theory]
    [InlineData("export default { wall: () => oops() };", "oops is not defined")]
    [InlineData("export default { wall: () => 5 };", "wall")]
    public void Mistakes_AreExplained(string source, string expected)
    {
        var (problem, output) = Build(source);
        Assert.NotNull(problem);
        Assert.Contains(expected, problem + output);
    }
}
