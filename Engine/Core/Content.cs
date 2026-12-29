using System.Text.Json;

namespace SmartEngine.Core;

/// <summary>Reads game data files by relative path ("units.json", "maps/test.json"). Core reads from disk
/// (<see cref="DirectoryContentSource"/>); the Godot runtime reads from res:// so exported builds work.</summary>
public interface IContentSource
{
    /// <summary>Returns the file's text. Throws <see cref="FileNotFoundException"/> if missing.</summary>
    string ReadText(string relativePath);

    bool Exists(string relativePath);
}

public sealed class DirectoryContentSource : IContentSource
{
    private readonly string _root;

    public DirectoryContentSource(string rootDirectory)
    {
        _root = Path.GetFullPath(rootDirectory);
        if (!Directory.Exists(_root)) throw new DirectoryNotFoundException($"Content directory not found: {_root}");
    }

    public string ReadText(string relativePath)
    {
        var path = Resolve(relativePath);
        if (!File.Exists(path)) throw new FileNotFoundException($"Content file not found: {relativePath}", path);
        return File.ReadAllText(path);
    }

    public bool Exists(string relativePath) => File.Exists(Resolve(relativePath));

    private string Resolve(string relativePath)
    {
        var path = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!path.StartsWith(_root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException($"Path escapes the content directory: {relativePath}", nameof(relativePath));
        return path;
    }
}

/// <summary>A data-defined thing (unit type, building type...). Ids are unique within a set.</summary>
public interface IDefinition
{
    string Id { get; }
}

public sealed class DefinitionException : Exception
{
    public DefinitionException(string message) : base(message) { }

    public DefinitionException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>Loads definition sets from JSON arrays, e.g. <c>[{ "id": "soldier", "speed": 3.5 }]</c>.</summary>
public static class Definitions
{
    /// <summary>Parses a JSON array into an id → definition map (insertion order preserved). Throws
    /// <see cref="DefinitionException"/> naming the offending entry for: not an array, null entry, missing/empty id,
    /// duplicate id.</summary>
    public static IReadOnlyDictionary<string, T> Load<T>(string json, JsonSerializerOptions options)
        where T : class, IDefinition
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException ex) { throw new DefinitionException($"Invalid JSON: {ex.Message}", ex); }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array)
                throw new DefinitionException($"Definitions must be a JSON array, got {root.ValueKind}.");
            var result = new OrderedDictionary<string, T>(StringComparer.Ordinal); // Dictionary does not promise an order
            var index = 0;
            foreach (var element in root.EnumerateArray())
            {
                T? def;
                try { def = element.Deserialize<T>(options); }
                catch (JsonException ex)
                {
                    throw new DefinitionException($"Entry {index} (id '{RawId(element)}'): {ex.Message}", ex);
                }
                if (def is null) throw new DefinitionException($"Entry {index} is null.");
                if (string.IsNullOrWhiteSpace(def.Id)) throw new DefinitionException($"Entry {index} has a missing or empty id.");
                if (result.IndexOf(def.Id) is int first and >= 0)
                    throw new DefinitionException($"Entry {index}: duplicate id '{def.Id}' (first defined at entry {first}).");
                result.Add(def.Id, def);
                index++;
            }
            return result;
        }
    }

    public static IReadOnlyDictionary<string, T> Load<T>(IContentSource content, string relativePath,
        JsonSerializerOptions options) where T : class, IDefinition
    {
        try { return Load<T>(content.ReadText(relativePath), options); }
        catch (DefinitionException ex) { throw new DefinitionException($"{relativePath}: {ex.Message}", ex); }
    }

    private static string? RawId(JsonElement e) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String
            ? id.GetString() : null;
}
