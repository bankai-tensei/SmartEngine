namespace SmartEngine.Cli;

/// <summary>smart export: the game for Windows, started once to see that it works.</summary>
internal static class ExportCommand
{
    public const string Preset = "Windows Desktop";

    public static int Run(GameProject game, bool debug, bool skipSmoke, bool bakeShaders)
    {
        GodotInstall.RequireTemplates();
        var dir = Path.Combine(game.OutDir, "export");
        var checkDir = Path.Combine(game.OutDir, "export-check"); // logs and screenshots stay out of the shipped folder
        var exe = Path.Combine(dir, game.Name + ".exe");
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(checkDir);

        var steps = new Steps();
        bool ok = GameAssets.Prepare(game, steps, debug ? "ExportDebug" : "ExportRelease") && steps.Run("export", output =>
            bakeShaders ? ShaderBaker.Export(game, Path.ChangeExtension(exe, ".pck"), output, () => Export(output)) : Export(output));
        if (ok && !skipSmoke)
        {
            var png = Path.Combine(checkDir, "default.png");
            Parallel.Invoke(
                () => steps.Run("smoke headless", o => GodotRunner.Harness(game, exe, "default", Path.Combine(checkDir, "default.headless"), null, o)),
                () => steps.Run("smoke screenshot", o => GodotRunner.Harness(game, exe, "default", Path.Combine(checkDir, "default.screenshot"), png, o), png));
        }
        int code = steps.Finish();
        if (code == 0) Console.WriteLine($"Exported: {exe}");
        return code;

        string? Export(List<string> output) =>
            GodotRunner.RunProject(game, [debug ? "--export-debug" : "--export-release", Preset, exe], Path.Combine(checkDir, "export.log"), bakeShaders ? 1200 : 300, output, hidden: bakeShaders)
            ?? (File.Exists(exe) ? null : $"{exe} was not created");
    }
}
