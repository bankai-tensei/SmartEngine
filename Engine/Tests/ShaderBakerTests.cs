using SmartEngine.Cli;

namespace SmartEngine.Tests;

/// <summary>smart export --bake-shaders without Godot: the files made for the export, and that nothing of them stays.</summary>
public sealed class ShaderBakerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-bake-").FullName;
    private readonly GameProject _game;

    public ShaderBakerTests()
    {
        File.WriteAllText(Path.Combine(_root, "game.json"), """{ "name": "Tactics" }""");
        foreach (var dir in new[] { "Core", "View", "assets" }) Directory.CreateDirectory(Path.Combine(_root, dir));
        _game = GameProject.Load(_root);
        ProjectFiles.Write(_game);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Materials => Path.Combine(_game.AssetsDir, ShaderBaker.MaterialsFile);

    private string Preset => File.ReadAllText(Path.Combine(_game.AssetsDir, "export_presets.cfg"));

    private void AssertNothingIsLeft()
    {
        Assert.False(File.Exists(Materials));
        Assert.DoesNotContain("shader_baker", Preset);
        Assert.Null(VerifyCommand.CheckLayout(_game, []));
    }

    [Fact]
    public void Materials_UseEveryShaderOnce() =>
        Assert.Equal("""
            [gd_resource type="Resource" format=3]

            [ext_resource type="Shader" path="res://shaders/water.gdshader" id="0"]
            [ext_resource type="Shader" path="res://shaders/空 & [sky]/it's.gdshader" id="1"]

            [sub_resource type="ShaderMaterial" id="m0"]
            shader = ExtResource("0")

            [sub_resource type="ShaderMaterial" id="m1"]
            shader = ExtResource("1")

            [resource]
            metadata/materials = [SubResource("m0"), SubResource("m1")]

            """.ReplaceLineEndings("\n"), ShaderBaker.Materials(["water", "空 & [sky]/it's"]));

    [Fact]
    public void Materials_MayBeNone() =>
        Assert.Equal("[gd_resource type=\"Resource\" format=3]\n\n\n[resource]\nmetadata/materials = []\n", ShaderBaker.Materials([]));

    [Fact]
    public void Preset_BakesOnlyWhenAsked()
    {
        Assert.DoesNotContain("shader_baker", ProjectFiles.ExportPresets("Tactics"));
        var options = ProjectFiles.ExportPresets("Tactics", bakeShaders: true).ReplaceLineEndings("\n").Split("[preset.0.options]\n")[1];
        Assert.Contains("\nshader_baker/enabled=true\n", options);
    }

    [Fact]
    public void Export_LeavesNothingBehind()
    {
        Directory.CreateDirectory(ShaderFiles.SourceDir(_game));
        File.WriteAllText(Path.Combine(ShaderFiles.SourceDir(_game), "water.gdshader"), "shader_type spatial;");
        var earlier = Directory.CreateDirectory(Path.Combine(_game.AssetsDir, ".godot", "exported", "123")).FullName;
        // Their content and time decide whether the next command imports everything again.
        List<(string, DateTime)> Generated() => [.. new[] { "export_presets.cfg", "project.godot" }.Select(f => Path.Combine(_game.AssetsDir, f)).Select(f => (File.ReadAllText(f), File.GetLastWriteTimeUtc(f)))];
        var before = Generated();
        Assert.Equal("broken", ShaderBaker.Export(_game, "", [], () =>
        {
            Assert.Contains("res://shaders/water.gdshader", File.ReadAllText(Materials));
            Assert.Contains("shader_baker/enabled=true", Preset);
            Assert.False(Directory.Exists(earlier));
            File.WriteAllText(Path.Combine(_game.AssetsDir, "project.godot"), "as Godot writes it");
            return "broken";
        }));
        AssertNothingIsLeft();
        Assert.Equal(before, Generated());
        Assert.Throws<InvalidOperationException>(() => ShaderBaker.Export(_game, "", [], () => throw new InvalidOperationException()));
        AssertNothingIsLeft();
    }

    [Fact]
    public void KilledExport_IsCleanedUpByTheNextCommand()
    {
        File.WriteAllText(Materials, "");
        File.WriteAllText(Path.Combine(_game.AssetsDir, "export_presets.cfg"), ProjectFiles.ExportPresets("Tactics", bakeShaders: true));
        Assert.Contains("/" + ShaderBaker.MaterialsFile + "\n", File.ReadAllText(Path.Combine(_game.AssetsDir, ".gitignore")));
        ProjectFiles.Write(_game);
        AssertNothingIsLeft();
    }

    [Fact]
    public void Check_LooksForTheShadersInTheGame()
    {
        const string Baked = ".godot/shader_cache/SkyShaderRD/a/b.vulkan.cache", Materials = "baked_shaders.tres.remap";
        List<string> output = [];
        Assert.Contains("did not bake", ShaderBaker.Check([Materials, "shaders/water.gdshader"], output));
        Assert.Contains("did not see", ShaderBaker.Check([Baked], output));
        Assert.Empty(output);
        Assert.Null(ShaderBaker.Check([Baked, Materials], output));
        Assert.Equal(["1 shaders baked"], output);
    }

    [Fact]
    public void Packed_ReadsTheListOfFiles()
    {
        var pack = Path.Combine(_root, "game.pck");
        using (var writer = new BinaryWriter(File.Create(pack)))
        {
            foreach (var number in new uint[] { 0x43504447, 4, 4, 7, 2, 2 }) writer.Write(number);
            writer.Write(112L);
            writer.Write(120L); // where the list is
            writer.Write(new byte[80]);
            writer.Write(2);
            foreach (var name in new[] { "a.txt\0\0\0", "shaders/空.gdshader\0\0" })
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(name);
                writer.Write(bytes.Length);
                writer.Write(bytes);
                writer.Write(new byte[36]);
            }
        }
        Assert.Equal(["a.txt", "shaders/空.gdshader"], ShaderBaker.Packed(pack));
        File.WriteAllText(pack, "something else");
        Assert.Throws<InvalidDataException>(() => ShaderBaker.Packed(pack));
    }
}
