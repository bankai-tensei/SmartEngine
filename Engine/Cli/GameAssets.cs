using System.Text;

namespace SmartEngine.Cli;

/// <summary>Everything that has to happen before Godot can start a game. All commands that start it go through here.</summary>
internal static class GameAssets
{
    /// <summary>Compiles the game and brings its assets up to date. Returns false if a step failed.</summary>
    public static bool Prepare(GameProject game, Steps steps, string configuration = "Debug") =>
        steps.Run("build", output => Dotnet.Build(game.ViewProjectPath, configuration, output)) && Convert(game, steps) && Import(game, steps);

    /// <summary>Makes the files Godot reads from those it cannot read: models/, textures/ and some kinds of sounds.</summary>
    public static bool Convert(GameProject game, Steps steps) =>
        ModelBuilder.Run(game, steps) & SoundConverter.Run(game, steps) & TextureBuilder.Run(game, steps); // report the problems of all three

    /// <summary>Lets Godot import the assets, then prepares the characters among them. The game has to be compiled for that.</summary>
    public static bool Import(GameProject game, Steps steps) => ImportFiles(game, steps) && CharacterBuilder.Run(game, steps);

    /// <summary>Does nothing if Godot has seen the current files. Otherwise (first run, or images, sounds... changed) it imports.</summary>
    private static bool ImportFiles(GameProject game, Steps steps)
    {
        var stamp = new Stamp(Path.Combine(game.WorkDir, "import.stamp"));
        if (stamp.Is(Fingerprint(game)) && File.Exists(Path.Combine(game.AssetsDir, ".godot", "uid_cache.bin"))) return true;
        return steps.Run("import", output =>
        {
            var problem = GodotRunner.Import(game, output);
            if (problem == null && CharacterBuilder.CompressPictures(game)) problem = GodotRunner.Import(game, output);
            // Afterwards, because importing writes *.import files next to the assets.
            if (problem == null) stamp.Set(Fingerprint(game));
            return problem;
        });
    }

    private static string Fingerprint(GameProject game)
    {
        var sb = new StringBuilder(ProjectFiles.GodotVersion);
        // Godot reads shaders and the prepared characters as they are.
        foreach (var file in game.AssetFiles().Where(f => Path.GetExtension(f) is not (".json" or ".cs" or ".uid" or ".csproj" or ".sln") && !ShaderFiles.IsShader(f) && !CharacterBuilder.IsResult(f)))
        {
            var info = new FileInfo(file);
            sb.Append($"\n{file}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
        }
        return Files.Hash(sb.ToString());
    }
}
