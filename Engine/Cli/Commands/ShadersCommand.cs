namespace SmartEngine.Cli;

/// <summary>smart shaders: compile the shader files and show what they look like.</summary>
internal static class ShadersCommand
{
    public static int Run(GameProject game, List<string> names, bool skipPreview)
    {
        GodotInstall.RequireExe();
        var all = ShaderFiles.Names(game);
        if (all.Count == 0) throw new SmartException("no shaders: write assets/shaders/*.gdshader. See: smart guide shaders");
        names = [.. names.Select(n => n.Replace('\\', '/'))];
        if (Files.Unknown(names, all, "shader") is { } unknown) throw new SmartException(unknown);
        if (names.Count == 0) names = all;

        var steps = new Steps();
        var previews = Path.Combine(game.OutDir, "shaders");
        var pictures = names.Select(n => n.Replace('/', Path.DirectorySeparatorChar) + ".png").ToList();
        bool ok = steps.Run("viewer", output => Viewer.Shaders.Build(game, output))
            && steps.Run("compile", output => ShaderFiles.Check(game, names, output)) // also copies them to the viewer
            && !skipPreview && steps.Run("preview", output => Viewer.Shaders.Render(game, names, previews, pictures, output));
        int code = steps.Finish();
        if (ok)
        {
            Console.WriteLine("\nPreviews:");
            foreach (var picture in pictures) Console.WriteLine($"  {Path.Combine(previews, picture)}");
        }
        return code;
    }
}
