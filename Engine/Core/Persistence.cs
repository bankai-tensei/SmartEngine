using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SmartEngine.Core;

/// <summary>
/// Maps concrete command/event types to stable JSON names ("$type" discriminator) and builds the
/// <see cref="JsonSerializerOptions"/> used for saves, logs, scenarios and digests.
/// Options: camelCase properties, enums as camelCase strings, System.Numerics.Vector2 as [x, y],
/// polymorphic <see cref="ICommand"/> / <see cref="IGameEvent"/> via the registered names.
/// </summary>
public sealed class TypeRegistry
{
    private readonly List<JsonDerivedType> _commands = [];
    private readonly List<JsonDerivedType> _events = [];

    /// <summary>Registers a command type. Throws on duplicate name or type.</summary>
    public TypeRegistry Command<T>(string name) where T : ICommand => Add(_commands, typeof(T), name);

    /// <summary>Registers an event type (optional; needed only to serialize events, e.g. for logs).</summary>
    public TypeRegistry Event<T>(string name) where T : IGameEvent => Add(_events, typeof(T), name);

    /// <summary>Creates options with the registered types. Pass indented=true for human-readable files.</summary>
    public JsonSerializerOptions CreateJsonOptions(bool indented = false)
    {
        var commands = _commands.ToArray();
        var events = _events.ToArray();
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            var derived = info.Type == typeof(ICommand) ? commands : info.Type == typeof(IGameEvent) ? events : null;
            if (derived is null) return;
            info.PolymorphismOptions = new JsonPolymorphismOptions { TypeDiscriminatorPropertyName = "$type" };
            foreach (var d in derived) info.PolymorphismOptions.DerivedTypes.Add(d);
        });
        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = indented,
            AllowOutOfOrderMetadataProperties = true,
            TypeInfoResolver = resolver,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase), new Vector2Converter(), new Vector3Converter() },
        };
    }

    private TypeRegistry Add(List<JsonDerivedType> list, Type type, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (list.Any(d => d.DerivedType == type))
            throw new ArgumentException($"Type {type.Name} is already registered.", nameof(name));
        if (list.Any(d => (string)d.TypeDiscriminator! == name))
            throw new ArgumentException($"Type name '{name}' is already registered.", nameof(name));
        list.Add(new JsonDerivedType(type, name));
        return this;
    }
}

/// <summary>Writes Vector2 as [x, y].</summary>
internal sealed class Vector2Converter : JsonConverter<Vector2>
{
    public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        Span<float> v = stackalloc float[2];
        VectorJson.Read(ref reader, v);
        return new Vector2(v[0], v[1]);
    }

    public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
        => VectorJson.Write(writer, [value.X, value.Y]);
}

/// <summary>Writes Vector3 as [x, y, z].</summary>
internal sealed class Vector3Converter : JsonConverter<Vector3>
{
    public override Vector3 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        Span<float> v = stackalloc float[3];
        VectorJson.Read(ref reader, v);
        return new Vector3(v[0], v[1], v[2]);
    }

    public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        => VectorJson.Write(writer, [value.X, value.Y, value.Z]);
}

internal static class VectorJson
{
    public static void Read(ref Utf8JsonReader reader, scoped Span<float> values)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw Error(values.Length);
        for (var i = 0; i < values.Length; i++)
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.Number) throw Error(values.Length);
            values[i] = reader.GetSingle();
        }
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw Error(values.Length);
    }

    public static void Write(Utf8JsonWriter writer, ReadOnlySpan<float> values)
    {
        writer.WriteStartArray();
        foreach (var v in values) writer.WriteNumberValue(v);
        writer.WriteEndArray();
    }

    private static JsonException Error(int n) => new($"Expected a vector as an array of {n} numbers.");
}

/// <summary>Everything needed to resume a simulation exactly.</summary>
public sealed class SaveData<TState> where TState : class
{
    public int FormatVersion { get; set; } = 1;
    public ulong Seed { get; set; }
    public long Tick { get; set; }
    public RngState Rng { get; set; } = new(0, 0, 0, 0);
    public RngState SourceRng { get; set; } = new(0, 0, 0, 0);
    public long NextSeq { get; set; }
    public List<ScheduledCommand> Pending { get; set; } = [];
    public List<ScheduledCommand> Log { get; set; } = [];
    public TState State { get; set; } = null!;
}

/// <summary>Save/load with System.Text.Json. Events and command sources are not saved.</summary>
public static class SaveSystem
{
    private const int CurrentFormatVersion = 1;

    public static string Save<TState>(Simulation<TState> sim, JsonSerializerOptions options) where TState : class
    {
        var data = new SaveData<TState>
        {
            FormatVersion = CurrentFormatVersion,
            Seed = sim.Seed,
            Tick = sim.Tick,
            Rng = sim.Rng.State,
            SourceRng = sim.SourceRng.State,
            NextSeq = sim.Queue.NextSeq,
            Pending = sim.Queue.Pending.ToList(),
            Log = sim.Log.Entries.ToList(),
            State = sim.State,
        };
        return JsonSerializer.Serialize(data, options);
    }

    /// <summary>Rebuilds a simulation from <see cref="Save{TState}"/> output. Continuing it gives the same results
    /// as the original would have.</summary>
    public static Simulation<TState> Load<TState>(string json, Func<TState, IGameRules<TState>> createRules,
        JsonSerializerOptions options, SimConfig? config = null) where TState : class
    {
        var data = JsonSerializer.Deserialize<SaveData<TState>>(json, options)
            ?? throw new InvalidDataException("Save data is null.");
        if (data.FormatVersion != CurrentFormatVersion)
            throw new InvalidDataException(
                $"Unsupported save format version {data.FormatVersion} (expected {CurrentFormatVersion}).");
        if (data.State is null) throw new InvalidDataException("Save data has no state.");
        var sim = new Simulation<TState>(data.State, createRules(data.State), data.Seed, config);
        sim.RestoreClock(data.Tick, data.Rng, data.SourceRng);
        sim.Queue.Restore(data.Pending, data.NextSeq);
        sim.Log.Restore(data.Log);
        return sim;
    }
}

/// <summary>Stable fingerprint of a state: lowercase hex SHA-256 of its JSON. Used to compare runs
/// (determinism tests, Core-vs-Godot harness check).</summary>
public static class StateDigest
{
    public static string Compute<TState>(TState state, JsonSerializerOptions options)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state, options))).ToLowerInvariant();
}
