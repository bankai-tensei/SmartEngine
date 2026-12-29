using System.Text.Json;
using System.Text.Json.Nodes;

namespace SmartEngine.Core;

/// <summary>What a list of saves shows about one of them, without loading it.</summary>
/// <param name="Slot">Name of the slot: letters, digits, - and _.</param>
/// <param name="SavedAt">When it was saved.</param>
/// <param name="Scenario">Scenario the game was started from.</param>
/// <param name="Summary">One line written by the game, e.g. "Stage 2, 14 coins".</param>
/// <param name="Damaged">True if the file cannot be read; loading it fails.</param>
public sealed record SaveInfo(string Slot, DateTimeOffset SavedAt, string Scenario, string Summary, bool Damaged = false);

/// <summary>Saved games in a folder, one JSON file per slot. The simulation inside is the text made by
/// <see cref="SaveSystem"/>.</summary>
public sealed class SaveStore(string directory)
{
    public bool Exists(string slot) => File.Exists(PathOf(slot));

    /// <summary>Replaces the slot. If the program dies halfway, the previous save is still there.</summary>
    public void Write(SaveInfo info, string simulationJson)
    {
        var file = new JsonObject
        {
            ["savedAt"] = info.SavedAt,
            ["scenario"] = info.Scenario,
            ["summary"] = info.Summary,
            ["simulation"] = JsonNode.Parse(simulationJson),
        };
        AtomicFile.Write(PathOf(info.Slot), file.ToJsonString());
    }

    /// <summary>Returns the description and the simulation. Throws <see cref="InvalidDataException"/> if the slot is
    /// empty or damaged.</summary>
    public (SaveInfo Info, string SimulationJson) Read(string slot)
    {
        var path = PathOf(slot);
        if (!File.Exists(path)) throw new InvalidDataException($"There is no save in slot '{slot}'.");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var info = new SaveInfo(slot, root.GetProperty("savedAt").GetDateTimeOffset(),
                root.GetProperty("scenario").GetString() ?? "", root.GetProperty("summary").GetString() ?? "");
            return (info, root.GetProperty("simulation").GetRawText());
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"The save in slot '{slot}' is damaged: {ex.Message}", ex);
        }
    }

    /// <summary>Every save, newest first.</summary>
    public IReadOnlyList<SaveInfo> List()
    {
        if (!Directory.Exists(directory)) return [];
        var saves = new List<SaveInfo>();
        foreach (var path in Directory.GetFiles(directory, "*.json"))
        {
            var slot = Path.GetFileNameWithoutExtension(path);
            if (!IsValid(slot)) continue;
            try
            {
                saves.Add(Read(slot).Info);
            }
            catch (InvalidDataException)
            {
                saves.Add(new SaveInfo(slot, File.GetLastWriteTimeUtc(path), "", "", Damaged: true));
            }
        }
        return saves.OrderByDescending(s => s.SavedAt).ThenBy(s => s.Slot, StringComparer.Ordinal).ToList();
    }

    public void Delete(string slot) => File.Delete(PathOf(slot));

    private string PathOf(string slot) => IsValid(slot)
        ? Path.Combine(directory, slot + ".json")
        : throw new ArgumentException($"Slot '{slot}' may only contain letters, digits, - and _.", nameof(slot));

    private static bool IsValid(string slot) => slot.Length > 0 && slot.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

/// <summary>The player's settings: numbers by name (on = 1, off = 0), kept in one JSON file. They are not part of the
/// game state, so rules must not depend on them.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path;
    private readonly SortedDictionary<string, float> _values = new(StringComparer.Ordinal);

    /// <summary>Reads the file. A missing or damaged one means default settings.</summary>
    public SettingsStore(string path)
    {
        _path = path;
        if (!File.Exists(path)) return;
        try
        {
            foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, float>>(File.ReadAllText(path)) ?? [])
                _values[key] = value;
        }
        catch (JsonException)
        {
        }
    }

    /// <summary>Raised with the name of a setting after it changed.</summary>
    public event Action<string>? Changed;

    public float Get(string name, float fallback) => _values.TryGetValue(name, out var value) ? value : fallback;

    public bool IsOn(string name, bool fallback = false) => Get(name, fallback ? 1 : 0) > 0.5f;

    public void Set(string name, float value)
    {
        if (!float.IsFinite(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (_values.TryGetValue(name, out var old) && old == value) return;
        _values[name] = value;
        Changed?.Invoke(name);
    }

    public void Save() => AtomicFile.Write(_path, JsonSerializer.Serialize(_values, Json));
}

internal static class AtomicFile
{
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }
}
