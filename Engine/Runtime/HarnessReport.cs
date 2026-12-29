using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartEngine.Runtime;

/// <summary>JSON written by harness mode to <c>--report</c>. Read by smart verify, smart pace and smart export.</summary>
public sealed class HarnessReport
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string Game { get; set; } = "";
    public string Scenario { get; set; } = "";

    /// <summary>"realTime" or "turn"; null if the scenario could not be loaded.</summary>
    public string? Mode { get; set; }

    /// <summary>Godot display server name ("headless", "Windows").</summary>
    public string Display { get; set; } = "";

    public int Frames { get; set; }
    public long Tick { get; set; }

    /// <summary>Digest of the runtime's state at the end.</summary>
    public string? Digest { get; set; }

    /// <summary>Digest of a fresh pure-Core run of the same scenario to the same tick.</summary>
    public string? ReferenceDigest { get; set; }

    public bool Match { get; set; }

    /// <summary>Sound files that were started, and how often.</summary>
    public SortedDictionary<string, int> Sounds { get; set; } = [];

    /// <summary>Only with <c>--pace</c>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PaceReport? Pace { get; set; }

    public List<string> Errors { get; set; } = [];

    /// <summary>What may be intended but deserves a look, e.g. a picture of a single colour. Not a failure.</summary>
    public List<string> Warnings { get; set; } = [];
}
