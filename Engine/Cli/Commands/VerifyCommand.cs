namespace SmartEngine.Cli;

/// <summary>smart verify: build, tests, and every scenario in Godot.</summary>
internal static class VerifyCommand
{
    /// <summary>One start of Godot.</summary>
    /// <param name="Hidden">True: draws, for a screenshot. False: headless.</param>
    private sealed record Play(string Scenario, bool Hidden);

    public static int Run(GameProject game, bool skipGodot, bool skipScreenshots)
    {
        if (!skipGodot) GodotInstall.RequireExe();
        var steps = new Steps();
        steps.Run("layout", output => CheckLayout(game, output));
        bool built = false, assets = false, shaders = true;
        Parallel.Invoke(
            () => shaders = skipGodot || ShaderFiles.Run(game, steps),
            () => built = steps.Run("build", output => Dotnet.Build(game.SolutionPath, "Debug", output)),
            () => assets = GameAssets.Convert(game, steps));
        if (!built || !assets || !shaders) return steps.Finish();

        // Tests and Godot only read the build output, so they can overlap.
        var tests = Task.Run(() => RunTests(game, steps));
        if (skipGodot) steps.Skip("godot", "--skip-godot");
        else if (GameAssets.Import(game, steps)) RunScenarios(game, steps, skipScreenshots);
        tests.GetAwaiter().GetResult();
        return steps.Finish();
    }

    private static void RunTests(GameProject game, Steps steps)
    {
        if (Directory.Exists(Path.Combine(game.Root, "Tests"))) steps.Run("test", output => Dotnet.Test(game.TestsProjectPath, output));
        else steps.Skip("test", "no Tests/ folder");
    }

    private static void RunScenarios(GameProject game, Steps steps, bool skipScreenshots)
    {
        var scenarios = Files.NamesIn(game.ScenarioDir, "*.json");
        if (scenarios.Count == 0)
        {
            steps.Skip("scenarios", "no assets/data/scenarios/*.json");
            return;
        }
        var outDir = Path.Combine(game.OutDir, "verify");
        Directory.CreateDirectory(outDir);
        Files.Delete(Files.In(outDir, "screen-*.png"));
        // One of the runs also takes pictures of the menu, if the game has one.
        var menuScenario = scenarios.Contains("default") ? "default" : scenarios[0];
        List<Play> plays = [.. scenarios.SelectMany(s => skipScreenshots ? [new Play(s, false)] : new[] { new Play(s, false), new Play(s, true) })];

        // The first rendering run ever creates Godot's shader cache; several at once would fail over its folders.
        var shaderCache = new Stamp(Path.Combine(game.WorkDir, "shaders.stamp"));
        if (!skipScreenshots && !shaderCache.Is(""))
        {
            var first = plays.First(p => p.Hidden);
            plays.Remove(first);
            if (Start(first)) shaderCache.Set("");
        }
        var limit = new ParallelOptions { MaxDegreeOfParallelism = game.Config.Verify.Parallel ?? Math.Clamp(Environment.ProcessorCount / 2, 1, 4) };
        Parallel.ForEach(plays, limit, play => Start(play));

        bool Start(Play play)
        {
            var mode = play.Hidden ? "screenshot" : "headless";
            var png = play.Hidden ? Path.Combine(outDir, play.Scenario + ".png") : null;
            bool menu = play.Hidden && play.Scenario == menuScenario;
            bool ok = steps.Run($"{play.Scenario} {mode}", output =>
                GodotRunner.Harness(game, null, play.Scenario, Path.Combine(outDir, $"{play.Scenario}.{mode}"), png, output, menu ? ["--screens", outDir] : []), png);
            if (menu) steps.AddScreenshots(Files.In(outDir, "screen-*.png"));
            return ok;
        }
    }

    /// <summary>Scenes, resources and scripts must come from code or data, and code belongs outside assets/.</summary>
    internal static string? CheckLayout(GameProject game, List<string> output)
    {
        if (Find(f => Path.GetExtension(f).ToLowerInvariant() is ".tscn" or ".scn" or ".tres" or ".gd" or ".cs"))
            return "assets/ must not contain scenes, .tres, .gd or .cs files";
        // Elsewhere nobody would compile them before the game does.
        var shaderDir = ShaderFiles.SourceDir(game) + Path.DirectorySeparatorChar;
        return Find(f => ShaderFiles.IsShader(f) && !f.StartsWith(shaderDir, StringComparison.OrdinalIgnoreCase)) ? "shader files belong in assets/shaders/" : null;

        bool Find(Func<string, bool> wrong)
        {
            var bad = game.AssetFiles().Where(wrong).Select(f => Path.GetRelativePath(game.AssetsDir, f)).Where(f => f is not ("boot.tscn" or "Main.cs")).ToList();
            output.AddRange(bad.Select(f => "assets/" + f.Replace('\\', '/')));
            return bad.Count > 0;
        }
    }
}
