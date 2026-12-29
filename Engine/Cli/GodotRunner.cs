using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SmartEngine.Cli;

/// <summary>Runs Godot (or an exported game) without ever showing a window.</summary>
internal static partial class GodotRunner
{
    [GeneratedRegex(@"^(ERROR|SCRIPT ERROR|USER ERROR|SHADER ERROR):|Unhandled exception|   at .*\.cs:line")]
    private static partial Regex ErrorLine { get; }

    /// <summary>Exit code of a program that Windows ended for an access violation (0xC0000005).</summary>
    internal const int Crashed = -1073741819;

    /// <summary>Runs <paramref name="exe"/>. The problem is null if it succeeded, otherwise why it failed. Error lines in
    /// the log count as a failure even if the exit code is 0.</summary>
    /// <param name="hidden">True: real GPU rendering on an invisible desktop (screenshots). False: no rendering.</param>
    /// <param name="environment">Further environment variables; only if <paramref name="hidden"/>.</param>
    private static (int Code, string? Problem) Run(string exe, bool hidden, string cwd, IEnumerable<string> args, string log, int timeoutSec, List<string> output,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        File.Delete(log);
        List<string> all = ["--log-file", log, .. args];
        int code;
        if (hidden)
        {
            code = HiddenDesktop.Run(Shell.CommandLine(exe, all), cwd, timeoutSec * 1000, environment);
        }
        else
        {
            all.Insert(0, "--headless");
            code = Shell.Capture(exe, all, cwd, timeoutSec).Code;
        }

        var lines = File.Exists(log) ? File.ReadAllLines(log) : [];
        var errors = lines.Where(l => ErrorLine.IsMatch(l)).ToList();
        var problem = code == Shell.TimedOut ? $"timeout after {timeoutSec} s"
            : code != 0 ? $"exit {code}"
            : errors.Count > 0 ? $"{errors.Count} error line(s) in the log" : null;
        if (problem == null) return (code, null);
        output.AddRange((errors.Count > 0 ? errors.Take(15) : lines.TakeLast(15)).Select(l => "log: " + l));
        output.Add("full log: " + log);
        return (code, problem);
    }

    /// <summary>Renders on the invisible desktop.</summary>
    public static string? RunHidden(IEnumerable<string> args, string cwd, string log, int timeoutSec, List<string> output) =>
        Run(GodotInstall.RequireExe(), true, cwd, args, log, timeoutSec, output).Problem;

    /// <summary>Runs without the graphics card.</summary>
    public static string? RunHeadless(IEnumerable<string> args, string cwd, string log, int timeoutSec, List<string> output) =>
        Run(GodotInstall.RequireExe(), false, cwd, args, log, timeoutSec, output).Problem;

    public static string? RunProject(GameProject game, IEnumerable<string> args, string log, int timeoutSec, List<string> output, bool hidden = false) =>
        StartProject(game, args, log, timeoutSec, output, hidden).Problem;

    private static (int Code, string? Problem) StartProject(GameProject game, IEnumerable<string> args, string log, int timeoutSec, List<string> output, bool hidden = false) =>
        Run(GodotInstall.RequireExe(), hidden, game.AssetsDir, ["--path", game.AssetsDir, .. args], log, timeoutSec, output);

    /// <summary>Lets Godot import the files that are new to it.</summary>
    public static string? Import(GameProject game, List<string> output) =>
        TwiceIfCrashed(o => StartProject(game, ["--import"], Path.Combine(game.OutDir, "import.log"), 600, o), output);

    /// <summary>Godot sometimes crashes while it imports many new files. Started again it goes on where it was. Any other
    /// failure, and a second crash, is a real one.</summary>
    internal static string? TwiceIfCrashed(Func<List<string>, (int Code, string? Problem)> start, List<string> output)
    {
        List<string> details = [];
        var (code, problem) = start(details);
        if (code == Crashed)
        {
            output.Add($"Godot crashed (exit {code}) and was started again");
            details.Clear(); // the second start replaces the log
            problem = start(details).Problem;
        }
        output.AddRange(details);
        return problem;
    }

    /// <summary>Plays one scenario in harness mode (see SmartEngine.Runtime.GameRunner) and checks its report.
    /// <paramref name="exportedExe"/>: null runs the project with Godot. <paramref name="more"/>: further RunOptions.
    /// Returns null or the failure.</summary>
    public static string? Harness(GameProject game, string? exportedExe, string scenario, string basePath, string? screenshot, List<string> output,
        params IEnumerable<string> more)
    {
        if (screenshot != null) File.Delete(screenshot);
        // Every frame lasts exactly 1/60 s for Godot too (animations, particles, tweens) and nothing waits for the clock.
        List<string> options = [.. more];
        if (screenshot != null) options.AddRange(["--screenshot", screenshot]);
        var problem = Play(game, exportedExe, scenario, basePath, screenshot != null, ["--fixed-fps", "60"], options, game.Config.Verify.Seconds, output);
        return screenshot == null || File.Exists(screenshot) ? problem : problem == null ? "screenshot missing" : problem + "; screenshot missing";
    }

    /// <summary>Plays one scenario at real speed, drawing every frame, and measures the frames: PaceReport in the report.</summary>
    /// <param name="overMilliseconds">Frames that took longer are listed.</param>
    public static string? Pace(GameProject game, string? exportedExe, string scenario, string basePath, double overMilliseconds,
        IReadOnlyDictionary<string, string>? environment, List<string> output)
    {
        // The usual limit covers the start; a scenario itself lasts at most RunOptions.MaxFrames (10000) at 60 per second.
        int seconds = game.Config.Verify.Seconds + 10000 / 60;
        // A second more than the scenario, for what its last events start.
        return Play(game, exportedExe, scenario, basePath, true, [],
            ["--pace", "--over", overMilliseconds.ToString(CultureInfo.InvariantCulture), "--settle-frames", "60"], seconds, output, environment);
    }

    private static string? Play(GameProject game, string? exportedExe, string scenario, string basePath, bool hidden, IEnumerable<string> godotOptions,
        IEnumerable<string> options, int timeoutSec, List<string> output, IReadOnlyDictionary<string, string>? environment = null)
    {
        string report = basePath + ".json", log = basePath + ".log";
        File.Delete(report);

        // The Dummy driver plays sounds without anyone hearing them.
        List<string> args = [.. godotOptions, "--audio-driver", "Dummy", "--", "--harness", "--scenario", scenario, "--report", report, .. options];
        if (exportedExe == null) args.InsertRange(0, ["--path", game.AssetsDir]);

        var cwd = exportedExe == null ? game.AssetsDir : Path.GetDirectoryName(exportedExe)!;
        List<string> problems = [];
        if (Run(exportedExe ?? GodotInstall.RequireExe(), hidden, cwd, args, log, timeoutSec, output, environment).Problem is { } problem) problems.Add(problem);
        problems.AddRange(CheckReport(report, output));
        return problems.Count == 0 ? null : string.Join("; ", problems);
    }

    /// <summary>What is wrong according to the report of the harness (SmartEngine.Runtime.HarnessReport).</summary>
    private static IEnumerable<string> CheckReport(string file, List<string> output)
    {
        if (!File.Exists(file))
        {
            yield return "report missing";
            yield break;
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var report = doc.RootElement;
        if (report.GetProperty("digest").GetString() == null || report.GetProperty("referenceDigest").GetString() == null) yield return "no digest";
        else if (!report.GetProperty("match").GetBoolean()) yield return $"digest mismatch at tick {report.GetProperty("tick").GetInt64()}";
        var errors = report.GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        if (errors.Count > 0) yield return $"{errors.Count} error(s)";
        output.AddRange(errors.Take(5).Select(e => "report: " + e));
        // smart pace also starts games that an older engine exported.
        if (report.TryGetProperty("warnings", out var warnings)) output.AddRange(warnings.EnumerateArray().Select(w => Steps.Warning + w.GetString()));
    }
}
