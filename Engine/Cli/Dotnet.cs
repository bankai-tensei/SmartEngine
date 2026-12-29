using System.Text.RegularExpressions;

namespace SmartEngine.Cli;

/// <summary>dotnet build and dotnet test, reduced to what one needs to read.</summary>
internal static partial class Dotnet
{
    [GeneratedRegex(@": (warning|error) |^\s*(warning|error) ")]
    private static partial Regex Diagnostic { get; }

    public static string? Build(string project, string configuration, List<string> output)
    {
        var (code, lines) = Shell.Capture("dotnet", ["build", project, "-c", configuration, "-nologo", "-v", "q"], Path.GetDirectoryName(project)!);
        var diagnostics = lines.Where(l => Diagnostic.IsMatch(l)).Select(l => l.Trim()).Distinct().ToList();
        output.AddRange(diagnostics.Count > 0 || code == 0 ? diagnostics : lines.TakeLast(30));
        return code == 0 ? null : "build failed";
    }

    public static string? Test(string project, List<string> output)
    {
        var (code, lines) = Shell.Capture("dotnet", ["test", project, "--no-build", "-nologo"], Path.GetDirectoryName(project)!);
        if (code == 0)
        {
            output.AddRange(lines.Where(l => l.StartsWith("Passed!", StringComparison.Ordinal)));
            return null;
        }
        output.AddRange(lines.Where(l => l.Trim().Length > 0).TakeLast(80));
        return "tests failed";
    }
}
