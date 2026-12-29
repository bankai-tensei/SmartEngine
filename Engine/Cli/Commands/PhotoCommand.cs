namespace SmartEngine.Cli;

/// <summary>smart photo: pictures from the places in assets/data/views.json, with what each costs to draw.</summary>
internal static class PhotoCommand
{
    private const string Mark = "[photo] "; // Photos.cs writes the numbers to Godot's log with it

    public static int Run(GameProject game, List<string> names, string scenario, string? size, string? graphics)
    {
        GodotInstall.RequireExe();
        var dir = Path.Combine(game.OutDir, "photo");
        Directory.CreateDirectory(dir);
        if (names.Count == 0) Files.Delete(Files.In(dir, "*.png"));

        List<string> options = ["--photos", dir];
        if (names.Count > 0) options.AddRange(["--views", string.Join(',', names)]);
        if (size != null) options.AddRange(["--size", size]);
        if (graphics != null) options.AddRange(["--graphics", graphics]);
        var steps = new Steps();
        var run = Path.Combine(dir, "run");
        bool ok = GameAssets.Prepare(game, steps)
            && steps.Run("photo", output => GodotRunner.Harness(game, null, scenario, run, Path.Combine(dir, "_player.png"), output, options));
        int code = steps.Finish();
        if (ok)
        {
            Console.WriteLine($"Photos in {dir}:");
            foreach (var line in File.ReadLines(run + ".log").Where(l => l.StartsWith(Mark, StringComparison.Ordinal))) Console.WriteLine("  " + line[Mark.Length..]);
        }
        return code;
    }
}
