using System.Globalization;
using System.Text.Json;

namespace SmartEngine.Cli;

/// <summary>Runs Engine/Modeling/build.mjs: models/*.mjs (Three.js) to assets/models/*.glb.</summary>
internal static class ModelBuilder
{
    public static string TargetDir(GameProject game) => Path.Combine(game.AssetsDir, "models");

    public static List<string> Sources(GameProject game) => Files.In(Path.Combine(game.Root, "models"), "*.mjs");

    /// <summary>Keeps assets/models up to date with models/. Without Node.js the committed files are used.</summary>
    public static bool Run(GameProject game, Steps steps)
    {
        var sources = Sources(game);
        if (sources.Count == 0) return true;
        if (Tools.MissingNode() is { } missing)
        {
            steps.Skip("models", $"using the existing .glb files. {missing}");
            return true;
        }
        return steps.Run("models", output =>
        {
            var problem = Build(game, sources, TargetDir(game), output);
            if (problem == null) output.RemoveAll(l => !l.StartsWith("warning", StringComparison.Ordinal)); // sizes: smart models
            return problem;
        });
    }

    /// <summary>Returns null or the failure; adds a line per model to <paramref name="output"/>.</summary>
    public static string? Build(GameProject game, IEnumerable<string> sources, string outDir, List<string> output)
    {
        var settings = JsonSerializer.Serialize(new { sources, @out = outDir, data = Path.Combine(game.AssetsDir, "data") });
        var (problem, lines) = Tools.RunScript(game, "build.mjs", settings, "models", 300);
        output.AddRange(lines.Select(l => l.StartsWith('{') ? Describe(l) : l));
        return problem;
    }

    private static string Describe(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var m = doc.RootElement;
        double[] Vector(string name) => [.. m.GetProperty(name).EnumerateArray().Select(v => v.GetDouble())];
        double[] min = Vector("min"), max = Vector("max");
        var clips = m.GetProperty("clips").EnumerateArray().Select(c => c.GetString()).ToList();
        return string.Create(CultureInfo.InvariantCulture,
            $"{m.GetProperty("name").GetString(),-14} {max[0] - min[0],5:0.00} x {max[1] - min[1],5:0.00} x {max[2] - min[2],5:0.00} m, y {min[1],5:0.00} to {max[1],5:0.00} {m.GetProperty("triangles").GetDouble(),7:0} triangles {m.GetProperty("bytes").GetInt64() / 1024,5} KB")
            + (clips.Count > 0 ? "  clips: " + string.Join(", ", clips) : "");
    }
}
