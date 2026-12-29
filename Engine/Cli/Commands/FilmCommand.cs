using System.Net;

namespace SmartEngine.Cli;

/// <summary>smart film: one scenario as a sheet of pictures (for a quick look) and a page to step through it.</summary>
internal static class FilmCommand
{
    public static int Run(GameProject game, string scenario, string? from, string? to)
    {
        GodotInstall.RequireExe();
        if (!File.Exists(Path.Combine(game.ScenarioDir, scenario + ".json"))) throw new SmartException($"no scenario assets/data/scenarios/{scenario}.json");
        var dir = Path.Combine(game.OutDir, "film", scenario);
        string sheet = Path.Combine(dir, "sheet.png"), page = Path.Combine(dir, "film.html"), frames = Path.Combine(dir, "frames.json");
        Directory.CreateDirectory(dir);
        Files.Delete(sheet, page, frames);

        List<string> options = ["--film", dir];
        if (from != null) options.AddRange(["--from", from]);
        if (to != null) options.AddRange(["--to", to]);
        var steps = new Steps();
        bool ok = GameAssets.Prepare(game, steps) && steps.Run("film", output =>
            GodotRunner.Harness(game, null, scenario, Path.Combine(dir, "run"), Path.Combine(dir, "end.png"), output, options)
            ?? WritePage($"{game.Title}: {scenario}", frames, page));
        int code = steps.Finish();
        if (ok) Console.WriteLine($"Film:\n  {sheet}  (overview)\n  {page}  (every picture, step by step)");
        return code;
    }

    private static string? WritePage(string title, string frames, string page)
    {
        if (!File.Exists(frames)) return $"{frames} was not created";
        File.WriteAllText(page, File.ReadAllText(Path.Combine(Program.EngineDir, "film.html"))
            .Replace("__TITLE__", WebUtility.HtmlEncode(title)).Replace("__FRAMES__", File.ReadAllText(frames)));
        File.Delete(frames);
        return null;
    }
}
