namespace SmartEngine.Cli;

/// <summary>smart models: build the models and render them with Godot, without needing the rest of the game to work.</summary>
internal static class ModelsCommand
{
    private const string Overview = "_all.png";

    /// <param name="draft">A .mjs file to build into out/models only, leaving the game's assets alone.</param>
    public static int Run(GameProject game, List<string> names, string? draft, bool skipPreview, bool view)
    {
        var sources = ModelBuilder.Sources(game);
        var previews = Path.Combine(game.OutDir, "models");
        var modelDir = ModelBuilder.TargetDir(game);
        if (draft != null)
        {
            if (!File.Exists(draft)) throw new SmartException($"{draft} does not exist.");
            sources = [Path.GetFullPath(draft)];
            modelDir = Path.Combine(previews, "draft");
            if (Directory.Exists(modelDir)) Directory.Delete(modelDir, recursive: true);
        }
        if (!skipPreview) GodotInstall.RequireExe();
        if (sources.Count > 0 && Tools.MissingNode() is { } missing) throw new SmartException(missing);

        var steps = new Steps();
        bool built = true, viewer = true;
        Parallel.Invoke(
            () => built = sources.Count == 0 || steps.Run("models", output => ModelBuilder.Build(game, sources, modelDir, output)),
            () => viewer = skipPreview || steps.Run("viewer", output => Viewer.Models.Build(game, output)));
        if (!built || !viewer || skipPreview) return steps.Finish();

        var all = Files.NamesIn(modelDir, "*.glb");
        if (all.Count == 0) throw new SmartException("no models: write models/*.mjs. See: smart guide models");
        if (Files.Unknown(names, all, "model") is { } unknown) throw new SmartException(unknown);
        if (names.Count == 0) names = all;

        if (view) return Viewer.Models.Open(game, ["--models", modelDir, .. names]);
        var pictures = names.Select(n => n + ".png").ToList();
        if (names.Count > 1) pictures.Insert(0, Overview);
        bool ok = steps.Run("preview", output => Viewer.Models.Render(game, ["--models", modelDir, .. names], previews, pictures, output));
        int code = steps.Finish();
        if (ok)
        {
            Console.WriteLine("\nPreviews:");
            foreach (var picture in pictures) Console.WriteLine($"  {Path.Combine(previews, picture)}{(picture == Overview ? "  (all of them)" : "")}");
        }
        return code;
    }
}
