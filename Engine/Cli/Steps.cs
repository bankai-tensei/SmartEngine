using System.Diagnostics;

namespace SmartEngine.Cli;

/// <summary>Runs named steps, prints PASS/FAIL with timing as they finish, and a summary at the end.</summary>
internal sealed class Steps
{
    private sealed record Result(string Status, string Name, double Seconds, string Detail, string? Screenshot);

    /// <summary>Begins a line of a step's details that deserves a look although the step passed.</summary>
    public const string Warning = "warning: ";

    private readonly Lock _lock = new(); // steps may run in parallel
    private readonly List<Result> _results = [];
    private readonly List<string> _screenshots = [];
    private readonly Stopwatch _total = Stopwatch.StartNew();
    private int _warnings;

    /// <param name="body">Returns null on success or the reason of the failure; adds details to the list.</param>
    public bool Run(string name, Func<List<string>, string?> body, string? screenshot = null)
    {
        List<string> output = [];
        var watch = Stopwatch.StartNew();
        string? problem;
        try
        {
            problem = body(output);
        }
        catch (Exception ex) when (ex is not SmartException)
        {
            problem = $"{ex.GetType().Name}: {ex.Message}";
        }
        Add(new Result(problem == null ? "PASS" : "FAIL", name, watch.Elapsed.TotalSeconds, problem ?? "", screenshot), output);
        return problem == null;
    }

    /// <summary>Further pictures to list at the end.</summary>
    public void AddScreenshots(IEnumerable<string> files)
    {
        lock (_lock) _screenshots.AddRange(files);
    }

    public void Skip(string name, string why) => Add(new Result("SKIP", name, 0, why, null), []);

    private void Add(Result r, List<string> output)
    {
        lock (_lock) // keeps the lines of a step together
        {
            _results.Add(r);
            Print(r);
            foreach (var line in output)
            {
                bool warning = line.StartsWith(Warning, StringComparison.Ordinal);
                if (warning)
                {
                    _warnings++;
                    Console.ForegroundColor = ConsoleColor.Yellow;
                }
                Console.WriteLine("       " + line);
                if (warning) Console.ResetColor();
            }
        }
    }

    private static void Print(Result r)
    {
        Console.ForegroundColor = r.Status switch { "PASS" => ConsoleColor.Green, "FAIL" => ConsoleColor.Red, _ => ConsoleColor.Yellow };
        Console.Write(r.Status);
        Console.ResetColor();
        Console.WriteLine($"  {r.Name,-36} {r.Seconds,6:0.0}s  {r.Detail}".TrimEnd());
    }

    /// <summary>Returns the exit code: 0 if nothing failed.</summary>
    public int Finish()
    {
        var failed = _results.Where(r => r.Status == "FAIL").ToList();
        var shots = _results.Where(r => r.Screenshot != null && File.Exists(r.Screenshot)).Select(r => r.Screenshot!).Concat(_screenshots).Order(StringComparer.Ordinal).ToList();
        if (shots.Count > 0)
        {
            Console.WriteLine("\nScreenshots:");
            foreach (var s in shots) Console.WriteLine("  " + s);
        }
        Console.WriteLine();
        if (failed.Count > 0)
        {
            Console.WriteLine($"FAIL: {failed.Count} step(s) in {_total.Elapsed.TotalSeconds:0.0}s");
            foreach (var r in failed) Print(r);
            return 1;
        }
        Console.WriteLine($"PASS in {_total.Elapsed.TotalSeconds:0.0}s" + (_warnings > 0 ? $", {_warnings} warning(s) above" : ""));
        return 0;
    }
}
