using SmartEngine.Cli;

namespace SmartEngine.Tests;

/// <summary>models/*.mjs to .glb. Needs Node.js, like the command itself. Previews are covered by tools/verify.ps1.</summary>
public sealed class ModelTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-models-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private const string Imports = """
        import * as THREE from 'three';
        import { Parts, box, clip, data, loft } from 'smartengine/kit';

        """;

    private (string? Problem, string Output) Build(params string[] files)
    {
        Assert.Null(Tools.MissingNode());
        File.WriteAllText(Path.Combine(_root, "game.json"), """{ "name": "Tactics" }""");
        Directory.CreateDirectory(Path.Combine(_root, "assets", "data"));
        Directory.CreateDirectory(Path.Combine(_root, "models"));
        File.WriteAllText(Path.Combine(_root, "assets", "data", "sizes.json"), """{ "crate": [2, 1, 3] }""");
        for (int i = 0; i < files.Length; i++) File.WriteAllText(Path.Combine(_root, "models", $"m{i}.mjs"), Imports + files[i]);
        var game = GameProject.Load(_root);
        var output = new List<string>();
        return (ModelBuilder.Build(game, ModelBuilder.Sources(game), ModelBuilder.TargetDir(game), output), string.Join('\n', output));
    }

    private string Glb(string name) => Path.Combine(_root, "assets", "models", name + ".glb");

    private const string Crate = "export default { crate: () => new Parts().add(box(...data('sizes.json').crate)).build('body') };";

    [Fact]
    public void Builds_WithSizesFromTheGamesData()
    {
        var (problem, output) = Build(Crate, "export const helper = 1; // no default export: not a list of models");
        Assert.Null(problem);
        Assert.Contains("2.00 x  1.00 x  3.00 m", output);
        Assert.Equal("glTF"u8.ToArray(), File.ReadAllBytes(Glb("crate"))[..4]);
    }

    /// <summary>Surfaces reads the number of the part from the alpha of the vertex colours.</summary>
    [Theory]
    [InlineData("{ pieces: true }", true)]
    [InlineData("{}", false)]
    public void Pieces_AreNumberedInTheVertexColours(string options, bool numbered)
    {
        var (problem, output) = Build($"import {{ surface }} from 'smartengine/kit';\nexport default {{ boards: () => new Parts().add(box(1, 1, 1), 0xffffff, {{ material: surface('wood', 0.8, {options}) }}).build('x') }};");
        Assert.True(problem == null, problem + output);
        var glb = File.ReadAllBytes(Glb("boards"));
        using var gltf = System.Text.Json.JsonDocument.Parse(glb.AsMemory(20, BitConverter.ToInt32(glb, 12)));
        int colours = gltf.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0].GetProperty("attributes").GetProperty("COLOR_0").GetInt32();
        Assert.Equal(numbered ? "VEC4" : "VEC3", gltf.RootElement.GetProperty("accessors")[colours].GetProperty("type").GetString());
    }

    [Fact]
    public void UnchangedModels_AreNotWrittenAgain()
    {
        Build(Crate);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Glb("crate"), old);
        Assert.Null(Build(Crate).Problem);
        Assert.Equal(old, File.GetLastWriteTimeUtc(Glb("crate")));
    }

    [Theory]
    [InlineData("export default { a: () => new Parts().add(box(NaN, 1, 1)).build('x') };", "not a number")]
    [InlineData("export default { a: () => 5 };", "must return an Object3D")]
    [InlineData("export default { a: () => new THREE.Group() };", "no meshes")]
    [InlineData("export default { a: 5 };", "must be a function")]
    [InlineData("export default { a: () => oops() };", "oops is not defined")]
    [InlineData("export default { a: () => { const r = new Parts().add(box(1, 1, 1)).build('x'); return [r, [new THREE.AnimationClip('walk', 1, [new THREE.VectorKeyframeTrack('leg.position', [0], [0, 0, 0])])]]; } };", "'leg', which does not exist")]
    [InlineData("export default {", "Unexpected end of input")]
    public void Mistakes_AreReported(string source, string expected)
    {
        var (problem, output) = Build(source);
        Assert.NotNull(problem);
        Assert.Contains(expected, output);
    }

    [Fact]
    public void SameNameInTwoFiles_IsAnError() => Assert.Contains("'crate' is defined twice", Build(Crate, Crate).Output);

    [Theory]
    [InlineData("[ring(0), ring(1)]", true)]
    [InlineData("[ring(1), ring(0)]", false)]
    public void InsideOutParts_AreAWarning(string rings, bool warned)
    {
        var (problem, output) = Build($$"""
            const ring = (y) => [[1, y, 0], [0, y, 1], [-1, y, 0], [0, y, -1]];
            export default { a: () => new Parts().add(loft({{rings}})).build('x') };
            """);
        Assert.Null(problem);
        Assert.Equal(warned, output.Contains("inside out"));
    }

    [Fact]
    public void MirroredParts_AreNotInsideOut() => Assert.DoesNotContain("inside out",
        Build("export default { a: () => new Parts().add(box(1, 1, 1), 0xffffff, { at: [2, 0, 0], scale: [-1, 1, 1] }).build('x') };").Output);
}
