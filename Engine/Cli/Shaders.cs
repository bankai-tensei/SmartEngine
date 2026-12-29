using System.Text;
using System.Text.RegularExpressions;

namespace SmartEngine.Cli;

/// <summary>The shader files of a game, assets/shaders/**/*.gdshader. <see cref="Viewer.Shaders"/> compiles and shows them.</summary>
internal static partial class ShaderFiles
{
    public const string Extension = ".gdshader", IncludeExtension = ".gdshaderinc";

    public static bool IsShader(string file) => Path.GetExtension(file).ToLowerInvariant() is Extension or IncludeExtension;

    public static string SourceDir(GameProject game) => Path.Combine(game.AssetsDir, "shaders");

    /// <summary>Shaders and the files they include.</summary>
    private static List<string> Sources(GameProject game) => [.. Files.In(SourceDir(game), deep: true).Where(IsShader)];

    /// <summary>Paths below assets/shaders without extension, e.g. "water" or "sky/clouds".</summary>
    public static List<string> Names(GameProject game) => [.. Sources(game).Where(f => Path.GetExtension(f).Equals(Extension, StringComparison.OrdinalIgnoreCase))
        .Select(f => Path.ChangeExtension(Path.GetRelativePath(SourceDir(game), f), null).Replace('\\', '/'))];

    /// <summary>For verify: adds a step if the game has shader files. Returns false on failure.</summary>
    public static bool Run(GameProject game, Steps steps)
    {
        var names = Names(game);
        if (names.Count == 0) return true;
        return steps.Run("shaders", output =>
        {
            var print = Fingerprint(game);
            var stamp = new Stamp(Path.Combine(Viewer.Shaders.Dir(game), "checked.stamp"));
            if (stamp.Is(print)) return null;
            var problem = Viewer.Shaders.Build(game, output) ?? Check(game, names, output);
            if (problem == null) stamp.Set(print);
            return problem;
        });
    }

    internal static string Fingerprint(GameProject game)
    {
        var text = new StringBuilder($"{Program.Version} {ProjectFiles.GodotVersion}");
        foreach (var file in Sources(game)) text.Append($"\n== {Path.GetRelativePath(SourceDir(game), file)}\n").Append(File.ReadAllText(file));
        return Files.Hash(text.ToString());
    }

    /// <summary>Compiles shaders with Godot, without the graphics card. Adds a line per mistake to
    /// <paramref name="output"/>; returns null or the failure.</summary>
    public static string? Check(GameProject game, List<string> names, List<string> output)
    {
        CopyToViewer(game);
        var log = Path.Combine(game.OutDir, "shaders", "check.log");
        List<string> details = [];
        var problem = Viewer.Shaders.RunHeadless(game, ["--check", .. names], log, details);
        var mistakes = Mistakes(File.Exists(log) ? File.ReadAllLines(log) : [], res => Path.Combine(game.AssetsDir, res));
        if (mistakes.Count == 0)
        {
            output.AddRange(details);
            return problem;
        }
        output.AddRange(mistakes);
        return $"{mistakes.Count} shader(s) with a mistake";
    }

    /// <summary>Copied to the same place below res://, because that is what #include refers to.</summary>
    private static void CopyToViewer(GameProject game)
    {
        var target = Path.Combine(Viewer.Shaders.Dir(game), "shaders");
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        foreach (var file in Sources(game))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(SourceDir(game), file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    // ---------------------------------------------------------------- Godot's log

    [GeneratedRegex(@"^\[shader\] (?<name>.+)$")]
    private static partial Regex Marker { get; }

    [GeneratedRegex(@"^SHADER ERROR: (?<text>.+)$")]
    private static partial Regex Mistake { get; }

    [GeneratedRegex(@"^\s+at: .*\((res://(?<file>[^()]*))?:(?<line>\d+)\)\s*$")]
    private static partial Regex Place { get; }

    [GeneratedRegex(@"^ERROR: (?<text>.+)$")]
    private static partial Regex Other { get; }

    [GeneratedRegex(@"^\s*#\s*include\s+""(?<file>[^""]+)""")]
    private static partial Regex Include { get; }

    /// <summary>"assets/shaders/water.gdshader:12: message" for each mistake in the log of ShaderViewer --check. Godot
    /// stops at the first one in each shader.</summary>
    /// <param name="onDisk">From a path below res:// to the file.</param>
    internal static List<string> Mistakes(IReadOnlyList<string> log, Func<string, string> onDisk)
    {
        List<string> found = [];
        string? shader = null;
        bool known = false; // the compiler told more about this shader than that it failed
        for (int i = 0; i < log.Count; i++)
        {
            if (Marker.Match(log[i]) is { Success: true } marker)
            {
                (shader, known) = ($"shaders/{marker.Groups["name"].Value}{Extension}", false);
            }
            else if (shader != null && Mistake.Match(log[i]) is { Success: true } mistake)
            {
                known = true;
                var place = i + 1 < log.Count ? Place.Match(log[i + 1]) : Match.Empty;
                var file = place.Groups["file"].Success ? place.Groups["file"].Value : shader;
                var text = mistake.Groups["text"].Value;
                if (text.Contains("Unknown character #35", StringComparison.Ordinal)) found.Add(Preprocessor(shader, onDisk));
                else found.Add($"assets/{file}:{(place.Success ? place.Groups["line"].Value : "1")}: {text}");
            }
            else if (shader != null && !known && Other.Match(log[i]) is { Success: true } other)
            {
                known = true;
                var text = other.Groups["text"].Value;
                // An empty file, or one without a (known) type.
                if (text.StartsWith("Shader type", StringComparison.Ordinal) || text.Contains("is null", StringComparison.Ordinal))
                    text = "The first line must be: shader_type spatial; (or canvas_item, sky, particles, fog)";
                found.Add($"assets/{shader}:1: {text}");
            }
        }
        return found;
    }

    /// <summary>Godot does not tell what is wrong with a # line. Most often it is an included file that is not there.</summary>
    private static string Preprocessor(string shader, Func<string, string> onDisk)
    {
        var seen = new HashSet<string>();
        string? Missing(string file)
        {
            if (!seen.Add(file) || !File.Exists(onDisk(file))) return null;
            var lines = File.ReadAllLines(onDisk(file));
            for (int i = 0; i < lines.Length; i++)
            {
                if (Include.Match(lines[i]) is not { Success: true } include) continue;
                var name = include.Groups["file"].Value;
                var target = name.StartsWith("res://", StringComparison.Ordinal) ? name["res://".Length..] : $"{Path.GetDirectoryName(file)!.Replace('\\', '/')}/{name}";
                if (!File.Exists(onDisk(target))) return $"assets/{file}:{i + 1}: Included file not found: {name}";
                if (Missing(target) is { } deeper) return deeper;
            }
            return null;
        }
        int First() => File.Exists(onDisk(shader)) ? Math.Max(0, Array.FindIndex(File.ReadAllLines(onDisk(shader)), l => l.TrimStart().StartsWith('#'))) + 1 : 1;
        return Missing(shader) ?? $"assets/{shader}:{First()}: Mistake in a # line (#if, #define, #include...) of this file or one it includes. Godot does not say in which.";
    }
}
