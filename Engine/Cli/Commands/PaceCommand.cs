using System.Globalization;
using System.Text.Json;
using SmartEngine.Runtime;

namespace SmartEngine.Cli;

/// <summary>smart pace: one scenario at real speed, to find where the picture stands still. The other commands cannot see that:
/// they give every frame the same length, however long it took. Slow frames are not a failure.</summary>
internal static class PaceCommand
{
    private const int MaxListed = 20;

    public static int Run(GameProject game, string scenario, double over, bool exported, bool cold)
    {
        if (!File.Exists(Path.Combine(game.ScenarioDir, scenario + ".json"))) throw new SmartException($"no scenario assets/data/scenarios/{scenario}.json");
        string? exe = null;
        if (exported)
        {
            exe = Path.Combine(game.OutDir, "export", game.Name + ".exe");
            if (!File.Exists(exe)) throw new SmartException($"{exe} does not exist. Run smart export first.");
        }
        else
        {
            GodotInstall.RequireExe();
        }
        var dir = Path.Combine(game.OutDir, "pace");
        var run = Path.Combine(dir, scenario);
        Directory.CreateDirectory(dir);
        PaceReport? pace = null;
        var steps = new Steps();
        if (exported || GameAssets.Prepare(game, steps))
        {
            steps.Run("pace", output =>
            {
                using var caches = cold ? new EmptyCaches() : null;
                var problem = GodotRunner.Pace(game, exe, scenario, run, over, caches?.Environment, output);
                pace = File.Exists(run + ".json") ? Read(File.ReadAllText(run + ".json")) : null;
                return problem ?? (pace == null ? "nothing was measured. If the game was exported by an older version of the engine, run smart export again" : null);
            });
        }
        int code = steps.Finish();
        if (pace == null) return code;
        Console.WriteLine($"Pace of '{scenario}' ({(exported ? $"exported {File.GetLastWriteTime(exe!):yyyy-MM-dd HH:mm}" : "project")}{(cold ? ", empty shader caches" : "")}):");
        foreach (var line in Describe(pace)) Console.WriteLine("  " + line);
        if (cold && File.ReadLines(run + ".log").Any(l => l.StartsWith("D3D12 ", StringComparison.Ordinal)))
            Console.WriteLine("  Note: the game draws with D3D12, whose driver cache cannot be emptied. A player's first start may stall for longer.");
        Console.WriteLine($"All of it: {run}.json");
        return code;
    }

    internal static double ParseOver(string? text)
    {
        if (text == null) return 45;
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) && double.IsFinite(ms) && ms > 0 ? ms
            : throw new SmartException($"--over expects milliseconds, got '{text}'.");
    }

    /// <summary>The measurements in the report of the harness, or null.</summary>
    internal static PaceReport? Read(string report)
    {
        using var doc = JsonDocument.Parse(report);
        return doc.RootElement.TryGetProperty("pace", out var pace) ? pace.Deserialize<PaceReport>(JsonSerializerOptions.Web) : null;
    }

    internal static IEnumerable<string> Describe(PaceReport pace)
    {
        static string Text(FormattableString s) => FormattableString.Invariant(s);
        static string Count(int n) => n == 1 ? "1 frame" : $"{n} frames";
        static string Total(List<SlowFrame> frames) => Text($"{frames.Sum(f => f.Milliseconds):0} ms together");

        var loading = pace.Slow.Where(f => f.Loading).ToList();
        var playing = pace.Slow.Where(f => !f.Loading).OrderByDescending(f => f.Milliseconds).ToList();
        yield return pace.StartSeconds is { } start ? Text($"start:    {start:0.0} s until the first picture") : "start:    nothing was drawn";
        yield return loading.Count == 0 ? "loading:  no slow frame"
            : Text($"loading:  {Count(loading.Count)} over {pace.OverMilliseconds} ms in the first {pace.LoadingSeconds:0.0} s, {Total(loading)}; the longest:");
        if (loading.Count > 0) yield return Line(loading.MaxBy(f => f.Milliseconds)!);
        yield return Text($"playing:  {pace.Seconds:0.0} s, usual frame {pace.MedianMilliseconds:0.0} ms, ")
            + (playing.Count == 0 ? Text($"none over {pace.OverMilliseconds} ms")
                : Text($"{Count(playing.Count)} over {pace.OverMilliseconds} ms, {Total(playing)}{(playing.Count == 1 ? "" : "; the longest first")}:"));
        foreach (var frame in playing.Take(MaxListed)) yield return Line(frame);
        if (playing.Count > MaxListed) yield return $"  ... and {playing.Count - MaxListed} more";

        static string Line(SlowFrame f)
        {
            var events = f.Events.Select(e => e.SecondsBefore == 0 ? e.Name : Text($"{e.Name} {e.SecondsBefore:0.00} s before"));
            return Text($"  {f.Milliseconds,6:0} ms at {f.Seconds,6:0.00} s  tick {f.Tick,-5} drawing {f.DrawingMilliseconds:0} ms  {string.Join(", ", events)}").TrimEnd();
        }
    }

    /// <summary>
    /// Folders in which Godot and the graphics driver find no compiled shaders. The real ones are not touched.
    /// Godot keeps its shader cache and the pipeline cache in user://, below APPDATA. The NVIDIA driver keeps its own for Vulkan in
    /// __GL_SHADER_DISK_CACHE_PATH or else in LOCALAPPDATA\NVIDIA\GLCache. For D3D12 no such variable helps.
    /// </summary>
    private sealed class EmptyCaches : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("smart-cold-").FullName;

        public EmptyCaches()
        {
            Environment = new[] { "APPDATA", "LOCALAPPDATA", "__GL_SHADER_DISK_CACHE_PATH" }.ToDictionary(v => v, v => Directory.CreateDirectory(Path.Combine(_dir, v)).FullName);
        }

        public IReadOnlyDictionary<string, string> Environment { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_dir, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"smart: could not remove {_dir}: {ex.Message}");
            }
        }
    }
}
