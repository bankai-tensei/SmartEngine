using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace SmartEngine.Cli;

/// <summary>game.json: the only project settings a game writes by hand.</summary>
internal sealed partial class GameConfig
{
    /// <summary>C# identifier; the game must define &lt;Name&gt;.Core.&lt;Name&gt;Module and &lt;Name&gt;.View.&lt;Name&gt;View.</summary>
    public string Name { get; set; } = "";

    /// <summary>Window title and product name. Default: <see cref="Name"/>.</summary>
    public string? Title { get; set; }

    public WindowConfig Window { get; set; } = new();

    public VerifyConfig Verify { get; set; } = new();

    /// <summary>Extra project.godot settings: "display/window/stretch/mode": "canvas_items".</summary>
    public Dictionary<string, JsonElement> Godot { get; set; } = [];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, // a typo must not be ignored silently
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static GameConfig Parse(string json)
    {
        GameConfig c;
        try
        {
            c = JsonSerializer.Deserialize<GameConfig>(json, Options) ?? throw new SmartException("game.json is null.");
        }
        catch (JsonException ex)
        {
            throw new SmartException($"game.json: {ex.Message}");
        }
        CheckName(c.Name);
        if (c.Window is null || c.Window.Width <= 0 || c.Window.Height <= 0)
            throw new SmartException("game.json: window needs a positive width and height.");
        if (c.Verify is null || c.Verify.Seconds <= 0 || c.Verify.Parallel is <= 0)
            throw new SmartException("game.json: verify needs positive numbers for seconds and parallel.");
        foreach (var (key, value) in c.Godot ?? throw new SmartException("game.json: godot must be an object."))
        {
            if (key.IndexOf('/') is <= 0 || key.EndsWith('/'))
                throw new SmartException($"game.json: godot setting '{key}' must look like section/name.");
            if (value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False))
                throw new SmartException($"game.json: godot setting '{key}' must be a string, number or boolean.");
        }
        return c;
    }

    [GeneratedRegex("^[A-Z][A-Za-z0-9]*$")]
    private static partial Regex NamePattern { get; }

    public static void CheckName(string? name)
    {
        if (name is null || !NamePattern.IsMatch(name))
            throw new SmartException($"game name '{name}' must start with a capital letter and contain only letters and digits.");
        if (name is "Godot" or "System" or "SmartEngine" or "Microsoft" or "Xunit")
            throw new SmartException($"game name '{name}' clashes with a library namespace.");
    }
}

internal sealed class WindowConfig
{
    public int Width { get; set; } = 960;
    public int Height { get; set; } = 540;
}

/// <summary>For games that are heavy to draw.</summary>
internal sealed class VerifyConfig
{
    /// <summary>Longest time for one scenario, also in film, photo and export. smart pace adds the time a scenario may last.</summary>
    public int Seconds { get; set; } = 180;

    /// <summary>How many scenarios run at the same time. Null: as many as the processor allows, at most 4.</summary>
    public int? Parallel { get; set; }
}

/// <summary>A game folder: hand-written Core/, View/, Tests/, assets/ and game.json, plus generated files.</summary>
internal sealed class GameProject(string root, GameConfig config)
{
    public const string ConfigFile = "game.json";
    public const string PackageId = "smartengine.tool";

    public string Root => root;
    public GameConfig Config => config;
    public string Name => Config.Name;
    public string Title => Config.Title ?? Config.Name;

    /// <summary>The Godot project (res://).</summary>
    public string AssetsDir => Path.Combine(Root, "assets");

    /// <summary>Generated project files and build output of Core and Tests.</summary>
    public string WorkDir => Path.Combine(Root, ".smart");

    public string ScenarioDir => Path.Combine(AssetsDir, "data", "scenarios");
    public string OutDir => Path.Combine(Root, "out");
    public string SolutionPath => Path.Combine(WorkDir, Name + ".sln");
    public string ViewProjectPath => Path.Combine(AssetsDir, Name + ".View.csproj");
    public string TestsProjectPath => Path.Combine(WorkDir, "Tests", Name + ".Tests.csproj");

    /// <summary>Every file below assets/ except dot-folders (.godot), in a stable order.</summary>
    public IEnumerable<string> AssetFiles() =>
        Files.In(AssetsDir).Concat(Directory.EnumerateDirectories(AssetsDir).Where(d => !Path.GetFileName(d).StartsWith('.')).SelectMany(d => Files.In(d, deep: true)))
            .Order(StringComparer.Ordinal);

    public static GameProject Load(string root) =>
        new(root, GameConfig.Parse(File.ReadAllText(Path.Combine(root, ConfigFile))));

    public static string FindRoot(string start)
    {
        for (var dir = new DirectoryInfo(Path.GetFullPath(start)); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, ConfigFile))) return dir.FullName;
        throw new SmartException($"no {ConfigFile} in {Path.GetFullPath(start)} or above it. Create a game with: smart new <Name>");
    }

    /// <summary>The engine version in .config/dotnet-tools.json, or null if the game does not pin one.</summary>
    public static string? PinnedVersion(string root)
    {
        var path = Path.Combine(root, ".config", "dotnet-tools.json");
        if (!File.Exists(path)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            return doc.RootElement.TryGetProperty("tools", out var tools) && tools.TryGetProperty(PackageId, out var tool)
                ? tool.GetProperty("version").GetString() : null;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new SmartException($"{path}: {ex.Message}");
        }
    }
}
