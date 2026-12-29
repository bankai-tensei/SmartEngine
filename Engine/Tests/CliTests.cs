using System.Text.RegularExpressions;
using SmartEngine.Cli;

namespace SmartEngine.Tests;

/// <summary>The smart tool: game.json, generated project files, version pin. Running Godot is covered by tools/verify.ps1.</summary>
public sealed class CliTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("smart-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private GameProject Game(string json = """{ "name": "Tactics" }""")
    {
        File.WriteAllText(Path.Combine(_root, "game.json"), json);
        foreach (var dir in new[] { "Core", "View", "Tests", "assets" }) Directory.CreateDirectory(Path.Combine(_root, dir));
        return GameProject.Load(_root);
    }

    [Theory]
    [InlineData("""{ "name": "tactics" }""", "capital letter")]
    [InlineData("""{ "name": "My Game" }""", "capital letter")]
    [InlineData("""{ }""", "capital letter")]
    [InlineData("""{ "name": "Godot" }""", "clashes")]
    [InlineData("""{ "name": "Tactics", "titel": "x" }""", "titel")]
    [InlineData("""{ "name": "Tactics", "window": { "width": 0, "height": 5 } }""", "positive")]
    [InlineData("""{ "name": "Tactics", "godot": { "stretch": 1 } }""", "section/name")]
    [InlineData("""{ "name": "Tactics", "godot": { "a/b": [1] } }""", "string, number or boolean")]
    [InlineData("""{ "name": "Tactics", "verify": { "seconds": 0 } }""", "verify needs positive")]
    [InlineData("""{ "name": "Tactics", "verify": { "parallel": 0 } }""", "verify needs positive")]
    [InlineData("not json", "game.json")]
    public void GameJson_ProblemsAreReported(string json, string expected) =>
        Assert.Contains(expected, Assert.Throws<SmartException>(() => Game(json)).Message);

    [Fact]
    public void Characters_NeedAModelAndAreNotCommitted()
    {
        var game = Game();
        Directory.CreateDirectory(ModelBuilder.TargetDir(game));
        var steps = new Steps();
        Assert.True(CharacterBuilder.Run(game, steps)); // none: nothing to do
        File.WriteAllText(Path.Combine(ModelBuilder.TargetDir(game), "hero.toon.json"), "{}");
        Assert.False(CharacterBuilder.Run(game, steps));
        Assert.Contains("*.toon.res\n", ProjectFiles.Generate(game, _root)["assets/.gitignore"]);
    }

    [Fact]
    public void Characters_PicturesAreCompressedUnlessSomebodyChose()
    {
        var game = Game();
        var models = ModelBuilder.TargetDir(game);
        Directory.CreateDirectory(models);
        const string Untouched = "importer=\"texture\"\ncompress/mode=0\ncompress/high_quality=false\ndetect_3d/compress_to=1\n", Chosen = "importer=\"texture\"\ncompress/mode=0\ndetect_3d/compress_to=0\n";
        string Of(string name) => Path.Combine(models, name + ".import");
        foreach (var (name, text) in new[] { ("hero_0.jpg", Untouched), ("hero_1.png", Chosen), ("rock_0.png", Untouched) }) File.WriteAllText(Of(name), text);
        Assert.False(CharacterBuilder.CompressPictures(game)); // no character
        File.WriteAllText(Path.Combine(models, "hero.toon.json"), "{}");
        Assert.True(CharacterBuilder.CompressPictures(game));
        Assert.Contains("compress/mode=2\ncompress/high_quality=true", File.ReadAllText(Of("hero_0.jpg")));
        Assert.Equal((Chosen, Untouched), (File.ReadAllText(Of("hero_1.png")), File.ReadAllText(Of("rock_0.png"))));
        Assert.False(CharacterBuilder.CompressPictures(game));
    }

    [Theory]
    [InlineData(new[] { 0 }, 1, true)]
    [InlineData(new[] { 1 }, 1, false)]
    [InlineData(new[] { Shell.TimedOut }, 1, false)]
    [InlineData(new[] { GodotRunner.Crashed, 0 }, 2, true)]
    [InlineData(new[] { GodotRunner.Crashed, 1 }, 2, false)]
    [InlineData(new[] { GodotRunner.Crashed, GodotRunner.Crashed, 0 }, 2, false)]
    public void Import_IsStartedAgainOnceAfterACrash(int[] codes, int starts, bool works)
    {
        int started = 0;
        List<string> output = [];
        var problem = GodotRunner.TwiceIfCrashed(details =>
        {
            int code = codes[started++];
            if (code == 0) return (code, null);
            details.Add($"log of start {started}");
            return (code, $"exit {code}");
        }, output);
        Assert.Equal((starts, works), (started, problem == null));
        Assert.Equal(starts == 2, output.Any(l => l.Contains("started again")));
        // Only the last start still has a log to look at.
        Assert.Equal(works ? [] : new[] { $"log of start {starts}" }, output.Where(l => l.StartsWith("log")));
    }

    [Fact]
    public void GameJson_SetsTimeAndNumberOfRuns()
    {
        var verify = Game("""{ "name": "Tactics", "verify": { "seconds": 400, "parallel": 2 } }""").Config.Verify;
        Assert.Equal((400, 2), (verify.Seconds, verify.Parallel));
        verify = Game().Config.Verify;
        Assert.Equal((180, null), (verify.Seconds, verify.Parallel));
    }

    [Fact]
    public void ProjectGodot_CombinesDefaultsAndGameSettings()
    {
        var game = Game("""
            { "name": "Tactics", "title": "Say \"hi\"", "window": { "width": 1280, "height": 720 },
              "godot": { "display/window/stretch/mode": "canvas_items", "physics/common/ticks": 30, "application/run/low_processor_mode": true } }
            """);
        var text = ProjectFiles.Generate(game, _root)["assets/project.godot"];
        Assert.Contains("config/name=\"Say \\\"hi\\\"\"\n", text);
        Assert.Contains("run/low_processor_mode=true\n", text);
        Assert.Contains("window/size/viewport_width=1280\n", text);
        Assert.Contains("reflections/reflection_atlas/reflection_count=8\n", text);
        Assert.Contains("window/stretch/mode=\"canvas_items\"\n", text);
        Assert.Contains("[physics]\n\ncommon/ticks=30\n", text);
        Assert.Contains("project/assembly_name=\"Tactics.View\"\n", text);
        Assert.Single(Regex.Matches(text, @"\[display\]"));
    }

    [Fact]
    public void CoreAndTestsProjects_CannotSeeGodot()
    {
        var files = ProjectFiles.Generate(Game(), _root);
        foreach (var path in new[] { ".smart/Engine.props", ".smart/Core/Tactics.Core.csproj", ".smart/Tests/Tactics.Tests.csproj" })
        {
            Assert.False(ArchitectureTests.ProjectXmlReferencesGodot(files[path]), path);
            Assert.DoesNotContain("View", files[path]);
            Assert.DoesNotContain(@"Runtime\", files[path]);
        }
        Assert.True(ArchitectureTests.ProjectXmlReferencesGodot(files["assets/Tactics.View.csproj"]));
    }

    [Fact]
    public void BootScene_HasOnlyTheMainNode() =>
        Assert.Single(Regex.Matches(ProjectFiles.Generate(Game(), _root)["assets/boot.tscn"], @"^\[node ", RegexOptions.Multiline));

    [Fact]
    public void GeneratedAssets_AreAllIgnoredByGit()
    {
        var files = ProjectFiles.Generate(Game(), _root);
        var ignored = files["assets/.gitignore"].Split('\n');
        foreach (var path in files.Keys.Where(k => k.StartsWith("assets/")))
            Assert.Contains(path["assets".Length..], ignored);
    }

    [Fact]
    public void Write_DoesNotTouchUnchangedFiles()
    {
        var game = Game();
        ProjectFiles.Write(game);
        var old = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(game.ViewProjectPath, old);
        ProjectFiles.Write(game);
        Assert.Equal(old, File.GetLastWriteTimeUtc(game.ViewProjectPath));
    }

    [Fact]
    public void EngineAndGames_UseTheSameDotnet()
    {
        foreach (var project in new[] { "Core/SmartEngine.Core", "TestKit/SmartEngine.TestKit", "Cli/SmartEngine.Cli", "Tests/SmartEngine.Tests" })
            Assert.Contains($"<TargetFramework>{ProjectFiles.TargetFramework}</TargetFramework>", File.ReadAllText(Path.Combine(ArchitectureTests.Root, "Engine", project + ".csproj")));
    }

    [Fact]
    public void Layout_RejectsScenesAndCodeInAssets()
    {
        var game = Game();
        ProjectFiles.Write(game);
        var output = new List<string>();
        Assert.Null(VerifyCommand.CheckLayout(game, output));
        Directory.CreateDirectory(Path.Combine(_root, "assets", "ui"));
        File.WriteAllText(Path.Combine(_root, "assets", "ui", "menu.tscn"), "");
        File.WriteAllText(Path.Combine(_root, "assets", "Stray.cs"), "");
        Assert.NotNull(VerifyCommand.CheckLayout(game, output));
        Assert.Equal(new[] { "assets/Stray.cs", "assets/ui/menu.tscn" }, output.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void PinnedVersion_IsReadFromTheToolManifest()
    {
        Assert.Null(GameProject.PinnedVersion(_root));
        Directory.CreateDirectory(Path.Combine(_root, ".config"));
        var manifest = Path.Combine(_root, ".config", "dotnet-tools.json");
        File.WriteAllText(manifest, """{ "version": 1, "tools": { "other": { "version": "1.0.0" } } }""");
        Assert.Null(GameProject.PinnedVersion(_root));
        File.WriteAllText(manifest, """{ "version": 1, "tools": { "smartengine.tool": { "version": "0.3.0", "commands": ["smart"] } } }""");
        Assert.Equal("0.3.0", GameProject.PinnedVersion(_root));
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("", "\"\"")]
    [InlineData(@"C:\a b\", @"""C:\a b\\""")]
    [InlineData("say \"hi\"", @"""say \""hi\""""")]
    public void CommandLineQuoting(string arg, string expected) => Assert.Equal(expected, Shell.Quote(arg));

    /// <summary>On a busy computer the thread pool has no thread to spare for seconds. What a program wrote must not get lost then.</summary>
    [Fact]
    public void Capture_GetsTheOutput_WhenTheThreadPoolIsBusy()
    {
        using var done = new ManualResetEventSlim();
        ThreadPool.GetMinThreads(out int threads, out _);
        for (int i = 0; i < threads + 50; i++) ThreadPool.UnsafeQueueUserWorkItem(_ => done.Wait(), null);
        try
        {
            var (code, lines) = Shell.Capture("cmd", ["/c", "echo hello"], Path.GetTempPath(), 30);
            Assert.Equal(0, code);
            Assert.Equal(["hello"], lines);
        }
        finally
        {
            done.Set();
            Thread.Sleep(50); // the last of them still look at the event
        }
    }
}
