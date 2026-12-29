namespace SmartEngine.Cli;

/// <summary>smart textures: build them and show each one repeated in slanting light.</summary>
internal static class TexturesCommand
{
    private const string OverviewFile = "_all.png";

    public static int Run(GameProject game, List<string> names)
    {
        if (TextureBuilder.Sources(game).Count == 0) throw new SmartException("no textures: write textures/*.mjs. See: smart guide textures");
        if (TextureBuilder.Missing() is { } missing) throw new SmartException(missing);
        var steps = new Steps();
        var previews = Path.Combine(game.OutDir, "textures");
        steps.Run("textures", output => TextureBuilder.Build(game, names, output) ?? Overview(previews));
        TextureBuilder.WriteImportSettings(game);
        int code = steps.Finish();
        if (code == 0) Console.WriteLine($"\nPreviews (2 x 2 repeats):\n  {Path.Combine(previews, OverviewFile)}  (all of them, by name)");
        return code;
    }

    /// <summary>All previews side by side, in the order of their names.</summary>
    private static string? Overview(string dir)
    {
        var files = Files.In(dir, "*.png").Select(f => Path.GetFileName(f)).Where(f => f[0] != '_').ToList();
        if (files.Count == 0) return null;
        int columns = Math.Min(files.Count, 5), rows = (files.Count + columns - 1) / columns;
        var list = Path.Combine(dir, "_all.txt");
        File.WriteAllLines(list, files.Select(f => $"file '{f}'"));
        var (code, lines) = Shell.Capture("ffmpeg", ["-nostdin", "-y", "-v", "error", "-f", "concat", "-i", list, "-vf", $"scale=384:-1,tile={columns}x{rows}",
            "-frames:v", "1", Path.Combine(dir, OverviewFile)], dir, 60);
        File.Delete(list);
        return code == 0 ? null : "ffmpeg: " + string.Join(' ', lines);
    }
}
