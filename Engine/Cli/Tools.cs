using System.ComponentModel;

namespace SmartEngine.Cli;

/// <summary>Programs that only some games need and that the user installs: Node.js and ffmpeg.</summary>
internal static class Tools
{
    private static readonly Version OldestNode = new(22, 15); // module.registerHooks

    /// <summary>Why Node.js cannot be used on this computer, or null.</summary>
    public static string? MissingNode()
    {
        if (Ask("node", "--version") is not { } answer) return $"Node.js is not installed. Install version {OldestNode} or later from https://nodejs.org";
        var found = answer.Lines.FirstOrDefault() ?? "";
        return Version.TryParse(found.TrimStart('v'), out var version) && version >= OldestNode ? null
            : $"Node.js {found} is too old: {OldestNode} or later is needed. See https://nodejs.org";
    }

    /// <summary>Why ffmpeg cannot be used on this computer, or null.</summary>
    public static string? MissingFfmpeg() =>
        Ask("ffmpeg", "-version") is { Code: 0 } ? null : "ffmpeg is not installed. Install it with: winget install Gyan.FFmpeg";

    /// <summary>Runs one of the scripts in modeling/, which take their settings as JSON.</summary>
    /// <param name="what">What it makes, for the message if it fails.</param>
    public static (string? Problem, IEnumerable<string> Lines) RunScript(GameProject game, string script, string settings, string what, int timeoutSec)
    {
        var (code, lines) = Shell.Capture("node", [Path.Combine(Program.EngineDir, "modeling", script), settings], game.Root, timeoutSec);
        return (code == 0 ? null : code == Shell.TimedOut ? "timeout" : $"{what} failed", lines.Where(l => l.Length > 0));
    }

    /// <summary>Null if there is no such program.</summary>
    private static (int Code, List<string> Lines)? Ask(string program, string option)
    {
        try
        {
            return Shell.Capture(program, [option], Path.GetTempPath(), 30);
        }
        catch (Win32Exception)
        {
            return null;
        }
    }
}
