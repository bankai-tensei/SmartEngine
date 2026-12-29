namespace SmartEngine.Cli;

/// <summary>Finds the parts of the characters (SmartEngine.Runtime.ToonCharacter) before the game starts: for each
/// assets/models/&lt;name&gt;.toon.json it writes &lt;name&gt;.toon.res, which is not committed. The game itself does it, in place of playing.
/// Pictures of eyes, brows and mouths in faces/&lt;name&gt;/ go into the same file. out/characters gets a front view of each face, to
/// draw them on.</summary>
internal static class CharacterBuilder
{
    private const string Recipe = ".toon.json", Result = ".toon.res";

    /// <summary>Godot takes the pictures out of a model while it imports it, and leaves them uncompressed: one of 8192 pixels fills
    /// 360 MB of video memory instead of 90. Changes the settings Godot wrote for the characters' pictures; those that somebody
    /// changed are left alone. Returns true if Godot has to import again.</summary>
    public static bool CompressPictures(GameProject game)
    {
        bool changed = false;
        foreach (var recipe in Files.In(ModelBuilder.TargetDir(game), "*" + Recipe, deep: true))
            foreach (var file in Files.In(Path.GetDirectoryName(recipe)!, Path.GetFileName(recipe)[..^Recipe.Length] + "_*.import"))
            {
                var text = File.ReadAllText(file);
                // Set by Godot until somebody chooses something in the editor or the picture is seen in 3D there.
                if (!text.Contains("importer=\"texture\"") || !text.Contains("compress/mode=0") || !text.Contains("detect_3d/compress_to=1")) continue;
                File.WriteAllText(file, text.Replace("compress/mode=0", "compress/mode=2").Replace("compress/high_quality=false", "compress/high_quality=true")
                    .Replace("detect_3d/compress_to=1", "detect_3d/compress_to=0"));
                // Without the note about the last import Godot imports again; changed settings alone are not enough.
                Files.Delete(Files.In(Path.Combine(game.AssetsDir, ".godot", "imported"), Path.GetFileNameWithoutExtension(file) + "-*.md5"));
                changed = true;
            }
        return changed;
    }

    public static bool IsResult(string file) => file.EndsWith(Result, StringComparison.OrdinalIgnoreCase);

    public static bool Run(GameProject game, Steps steps)
    {
        var recipes = Files.In(ModelBuilder.TargetDir(game), "*" + Recipe, deep: true);
        var stale = new List<(string Model, Stamp Stamp, string Print)>();
        List<string> lost = [];
        foreach (var recipe in recipes)
        {
            var name = recipe[..^Recipe.Length];
            if (new[] { ".glb", ".gltf", ".fbx" }.Select(end => name + end).FirstOrDefault(File.Exists) is not { } model)
            {
                lost.Add(recipe);
                continue;
            }
            var stamp = new Stamp(Path.Combine(game.WorkDir, "characters", Files.Hash(recipe)[..16]));
            var print = Fingerprint(model, recipe, Files.In(Path.Combine(game.Root, "faces", Path.GetFileName(name)), "*.png"));
            if (!stamp.Is(print) || !File.Exists(name + Result)) stale.Add((model, stamp, print));
        }
        if (lost.Count + stale.Count == 0) return true;
        return steps.Run("characters", output =>
        {
            output.AddRange(lost.Select(f => $"{Path.GetRelativePath(game.AssetsDir, f)} has no model with the same name next to it (.glb, .gltf or .fbx)"));
            if (lost.Count > 0) return "a model is missing";
            // An export compiles only the release version, and Godot starts the other one.
            if (Dotnet.Build(game.ViewProjectPath, "Debug", output) is { } broken) return broken;
            Files.Delete(stale.Select(s => ResultOf(s.Model)));
            var paths = stale.Select(s => "res://" + Path.GetRelativePath(game.AssetsDir, s.Model).Replace('\\', '/'));
            var problem = GodotRunner.RunProject(game, ["--", "--characters", string.Join(',', paths), "--faces", Path.Combine(game.Root, "faces"), "--pictures", Path.Combine(game.OutDir, "characters")], Path.Combine(game.OutDir, "characters.log"), 60 + 30 * stale.Count, output);
            foreach (var (model, stamp, print) in stale.Where(s => File.Exists(ResultOf(s.Model)))) stamp.Set(print);
            return problem ?? (stale.FirstOrDefault(s => !File.Exists(ResultOf(s.Model))) is { Model: { } missing } ? $"{ResultOf(missing)} was not created" : null);
        });
    }

    private static string ResultOf(string model) => Path.ChangeExtension(model, null) + Result;

    /// <summary>The model with its import settings, the recipe, and how the engine finds the parts.</summary>
    private static string Fingerprint(string model, string recipe, List<string> pictures)
    {
        static string Print(string file) => new FileInfo(file) is var info ? $"{info.Name}|{info.Length}|{info.LastWriteTimeUtc.Ticks}" : "";
        var import = model + ".import";
        var code = Files.In(Path.Combine(Program.EngineDir, "Runtime"), "Toon*.cs").Append(Path.Combine(Program.EngineDir, "Runtime", "FaceSheet.cs")).Append(Path.Combine(Program.EngineDir, "Runtime", "HumanRig.cs"));
        return Files.Hash(string.Join('\n', [ProjectFiles.GodotVersion, Print(model), .. pictures.Select(Print), File.Exists(import) ? File.ReadAllText(import) : "", File.ReadAllText(recipe), .. code.Select(File.ReadAllText)]));
    }
}
