using System.Text;
using System.Text.Json;

namespace SmartEngine.Cli;

/// <summary>Runs Engine/Modeling/build-textures.mjs: textures/*.mjs to assets/textures/*.webp. Slow (seconds per
/// texture), so only what changed is built. textures/built.json remembers what the committed images were made from.</summary>
internal static class TextureBuilder
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private static string SourceDir(GameProject game) => Path.Combine(game.Root, "textures");
    private static string TargetDir(GameProject game) => Path.Combine(game.AssetsDir, "textures");
    private static string BuiltFile(GameProject game) => Path.Combine(SourceDir(game), "built.json");

    public static List<string> Sources(GameProject game) => Files.In(SourceDir(game), "*.mjs");

    /// <summary>For verify, run, film...: adds a step only if there is something to build. Returns false on failure.</summary>
    public static bool Run(GameProject game, Steps steps)
    {
        bool ok = true;
        var sources = Sources(game);
        if (sources.Count > 0 && (!File.Exists(BuiltFile(game)) || ReadBuilt(game).Values.Any(v => v != Fingerprint(sources))))
        {
            if (Missing() is { } missing) steps.Skip("textures", $"using the existing images. {missing}");
            else ok = steps.Run("textures", output => Build(game, [], output));
        }
        WriteImportSettings(game);
        return ok;
    }

    /// <summary>Why textures cannot be built on this computer, or null.</summary>
    public static string? Missing() => Tools.MissingNode() ?? Tools.MissingFfmpeg();

    /// <summary>Builds the given textures, or all that are out of date. Returns null or the failure.</summary>
    public static string? Build(GameProject game, List<string> names, List<string> output)
    {
        var sources = Sources(game);
        var (problem, all) = RunScript(game, sources, null, output);
        if (problem != null) return problem;
        if (Files.Unknown(names, all, "texture") is { } unknown) return unknown;

        var print = Fingerprint(sources);
        var built = ReadBuilt(game);
        foreach (var gone in built.Keys.Except(all).ToList()) built.Remove(gone);
        if (names.Count == 0) names = [.. all.Where(n => built.GetValueOrDefault(n) != print || !File.Exists(Path.Combine(TargetDir(game), n + "_color.webp")))];
        if (names.Count > 0)
        {
            (problem, var done) = RunScript(game, sources, names, output);
            foreach (var name in done) built[name] = print;
        }
        Files.WriteIfChanged(BuiltFile(game), JsonSerializer.Serialize(built, Indented) + "\n");
        return problem;
    }

    /// <summary>Builds <paramref name="names"/>; null only lists what there is.</summary>
    private static (string? Problem, List<string> Names) RunScript(GameProject game, List<string> sources, List<string>? names, List<string> output)
    {
        var settings = JsonSerializer.Serialize(new
        {
            sources, names, @out = TargetDir(game), previews = Path.Combine(game.OutDir, "textures"), data = Path.Combine(game.AssetsDir, "data"),
        });
        var (problem, lines) = Tools.RunScript(game, "build-textures.mjs", settings, "textures", 600);
        List<string> done = [];
        foreach (var line in lines)
        {
            if (!line.StartsWith('{'))
            {
                output.Add(line);
                continue;
            }
            using var doc = JsonDocument.Parse(line);
            done.Add(doc.RootElement.GetProperty("name").GetString()!);
        }
        return (problem, done);
    }

    private static SortedDictionary<string, string> ReadBuilt(GameProject game) => File.Exists(BuiltFile(game))
        ? JsonSerializer.Deserialize<SortedDictionary<string, string>>(File.ReadAllText(BuiltFile(game)))! : [];

    private static string Fingerprint(List<string> sources)
    {
        var text = new StringBuilder();
        // Line ends differ between checkouts.
        foreach (var file in sources.Append(Path.Combine(Program.EngineDir, "modeling", "paint.mjs"))) text.Append(File.ReadAllText(file).ReplaceLineEndings("\n"));
        return Files.Hash(text.ToString())[..16];
    }

    /// <summary>Godot imports images for flat 2D drawing: without mipmaps they flicker in the distance, and normal maps
    /// are read as colours. Images below assets/textures are for 3D surfaces, whoever made them, and get the right
    /// settings before Godot sees them. Existing settings are left alone.</summary>
    internal static void WriteImportSettings(GameProject game)
    {
        if (!Directory.Exists(TargetDir(game))) return;
        foreach (var file in Directory.EnumerateFiles(TargetDir(game), "*", SearchOption.AllDirectories))
        {
            if (Path.GetExtension(file).ToLowerInvariant() is not (".webp" or ".png" or ".jpg" or ".jpeg" or ".tga" or ".hdr" or ".exr") || File.Exists(file + ".import")) continue;
            bool normal = Path.GetFileNameWithoutExtension(file).EndsWith("_normal", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(file + ".import", $"""
                [remap]

                importer="texture"
                type="CompressedTexture2D"

                [deps]

                source_file="res://{Path.GetRelativePath(game.AssetsDir, file).Replace('\\', '/')}"

                [params]

                compress/mode=2
                compress/high_quality=false
                compress/normal_map={(normal ? 1 : 2)}
                mipmaps/generate=true
                detect_3d/compress_to=0

                """);
        }
    }
}
