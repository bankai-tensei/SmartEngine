using System.Text.RegularExpressions;
using SmartEngine.Cli;

namespace SmartEngine.Tests;

/// <summary>smart shaders without Godot: what is read from its log, the generated project, where shader files may be.
/// Compiling and drawing is covered by RuntimeCheck.</summary>
public sealed class ShaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-shaders-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private GameProject Game()
    {
        File.WriteAllText(Path.Combine(_root, "game.json"), """{ "name": "Tactics" }""");
        foreach (var dir in new[] { "Core", "View", "assets" }) Directory.CreateDirectory(Path.Combine(_root, dir));
        return GameProject.Load(_root);
    }

    private void Write(string asset, string text)
    {
        var path = Path.Combine(_root, "assets", asset);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private List<string> Mistakes(string log) => ShaderFiles.Mistakes(log.ReplaceLineEndings("\n").Split('\n'), res => Path.Combine(_root, "assets", res));

    [Fact]
    public void Mistakes_AreReportedWithFileAndLine()
    {
        // As Godot 4.7.2 writes it, shortened.
        var found = Mistakes("""
            Godot Engine v4.7.2.stable.mono.official.ed1daf0bf - https://godotengine.org
            [shader] fine
            [shader] sky/clouds
            --Main Shader--
                1 | shader_type sky;
            E   2->  COLOR = vec4(1.0);
            SHADER ERROR: Invalid arguments to operator '=': 'vec3, vec4'.
               at: (null) (:2)
               C# backtrace (most recent call first):
                   [0] void ShaderViewer+<_Ready>d__5.MoveNext() (C:\Games\.smart\shaders\ShaderViewer.cs:27)
            ERROR: Shader compilation failed.
               at: shader_set_code (servers/rendering/dummy/storage/material_storage.cpp:192)
            [shader] water
            SHADER ERROR: Unknown identifier in expression: 'q'.
               at: (null) (res://shaders/common.gdshaderinc:31)
            ERROR: Shader compilation failed.
            [shader] typo
            ERROR: Shader type spatal not supported in Dummy renderer.
               at: shader_set_code (servers/rendering/dummy/storage/material_storage.cpp:185)
            [shader]
            """);
        Assert.Equal(3, found.Count);
        Assert.Equal("assets/shaders/sky/clouds.gdshader:2: Invalid arguments to operator '=': 'vec3, vec4'.", found[0]);
        Assert.Equal("assets/shaders/common.gdshaderinc:31: Unknown identifier in expression: 'q'.", found[1]);
        Assert.StartsWith("assets/shaders/typo.gdshader:1: The first line must be", found[2]);
    }

    /// <summary>For any mistake in a # line Godot only says that it does not know the character #.</summary>
    [Fact]
    public void MistakesOfThePreprocessor_AreExplained()
    {
        Write("shaders/a.gdshader", "shader_type spatial;\n\n#include \"b.gdshaderinc\"\n");
        Write("shaders/b.gdshaderinc", "// more\n#include \"res://shaders/gone.gdshaderinc\"\n");
        Write("shaders/c.gdshader", "shader_type spatial;\n#if (\n");
        const string log = "SHADER ERROR: Tokenizer: Unknown character #35: '#'\n   at: (null) (:3)";
        Assert.Equal(["assets/shaders/b.gdshaderinc:2: Included file not found: res://shaders/gone.gdshaderinc"], Mistakes("[shader] a\n" + log));
        Assert.StartsWith("assets/shaders/c.gdshader:2: Mistake in a # line", Assert.Single(Mistakes("[shader] c\n" + log)));
    }

    [Fact]
    public void Viewer_IsAProjectOfItsOwn()
    {
        var files = ProjectFiles.Viewer(Program.EngineDir, "ShaderViewer", "ViewKit.cs", "PictureSheet.cs", "ScreenEffect.cs");
        Assert.Contains("class ShaderViewer : Node", files["ShaderViewer.cs"]);
        Assert.Contains("res://ShaderViewer.cs", files["viewer.tscn"]);
        Assert.Contains("project/assembly_name=\"ShaderViewer\"", files["project.godot"]);
        var sources = Regex.Matches(files["ShaderViewer.csproj"], "<Compile Include=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(3, sources.Count);
        Assert.All(sources, file => Assert.True(File.Exists(file), file));
    }

    [Fact]
    public void Layout_WantsShadersInTheirFolder()
    {
        var game = Game();
        Write("shaders/water.gdshader", "");
        Write("shaders/sky/noise.gdshaderinc", "");
        var output = new List<string>();
        Assert.Null(VerifyCommand.CheckLayout(game, output));
        Write("textures/lost.gdshader", ""); // nobody would compile it
        Assert.Contains("assets/shaders/", VerifyCommand.CheckLayout(game, output));
        Assert.Equal(["assets/textures/lost.gdshader"], output);
        Write("shaders/tool.gd", "");
        Assert.Contains(".gd", VerifyCommand.CheckLayout(game, output));
    }

    [Fact]
    public void Verify_ChecksShadersOnlyIfThereAreAny()
    {
        var game = Game();
        Write("shaders/only.gdshaderinc", "");
        Assert.Empty(ShaderFiles.Names(game));
        Assert.True(ShaderFiles.Run(game, new Steps()));
        Assert.False(Directory.Exists(Path.Combine(game.WorkDir, "shaders"))); // nothing was built or run
        Write("shaders/water.gdshader", "");
        Write("shaders/sky/clouds.gdshader", "");
        Assert.Equal(["sky/clouds", "water"], ShaderFiles.Names(game));
    }

    [Fact]
    public void Check_IsRepeatedWhenAShaderOrAnIncludedFileChanges()
    {
        var game = Game();
        Write("shaders/water.gdshader", "shader_type spatial;");
        Write("shaders/noise.gdshaderinc", "float a;");
        var before = ShaderFiles.Fingerprint(game);
        File.SetLastWriteTimeUtc(Path.Combine(_root, "assets", "shaders", "water.gdshader"), new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(before, ShaderFiles.Fingerprint(game));
        Write("shaders/noise.gdshaderinc", "float b;");
        Assert.NotEqual(before, ShaderFiles.Fingerprint(game));
    }

    [Fact]
    public void Guides_AreShippedAndListed()
    {
        var folder = Path.Combine(Program.EngineDir, "modeling");
        Assert.Equal(["anime", "characters", "logo", "models", "shaders", "textures"], Program.GuideTopics);
        foreach (var topic in Program.GuideTopics)
        {
            Assert.True(File.Exists(Path.Combine(folder, $"guide-{topic}.md")), topic);
            Assert.Contains($"smart guide {topic}", File.ReadAllText(Path.Combine(Program.EngineDir, "guide.md")));
            Assert.Equal(0, Program.Main(["guide", topic]));
        }
    }

    [Fact]
    public void Logo_IsShippedAndEveryFileIsInItsGuide()
    {
        var guide = File.ReadAllText(Path.Combine(Program.EngineDir, "modeling", "guide-logo.md"));
        var folder = Path.Combine(Program.EngineDir, "logo");
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        foreach (var file in files) Assert.Contains(Path.GetFileNameWithoutExtension(file), guide);
        foreach (var svg in Directory.GetFiles(folder, "*.svg"))
            Assert.True(File.Exists(Path.Combine(folder, "png", Path.GetFileNameWithoutExtension(svg) + ".png")), svg);
    }
}
