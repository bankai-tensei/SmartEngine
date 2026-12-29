using System.Globalization;
using System.Numerics;

namespace SmartEngine.Runtime;

/// <summary>
/// Options passed after <c>--</c> on the Godot command line (<c>OS.GetCmdlineUserArgs()</c>):
/// <code>
/// --scenario &lt;name&gt;     scenario file res://data/scenarios/&lt;name&gt;.json (default "default"). Without it, a game that has a
///                       menu shows its title screen first
/// --harness             reproducible verification run: fixed 1/60 s per frame, no input, quits when done
/// --settle-frames &lt;n&gt;   harness: frames rendered after the scenario completes (default 10)
/// --max-frames &lt;n&gt;      harness: hard frame limit; reaching it is an error (default 10000)
/// --screenshot &lt;path&gt;   harness: PNG written at the end (skipped when the display is headless)
/// --report &lt;path&gt;       harness: JSON report written at the end
/// --screens &lt;dir&gt;       harness: also save pictures of the menu screens and try saving and loading (needs a display)
/// --film &lt;dir&gt;          harness: record the run as pictures (needs a display); --from and --to limit it to a
///                       span in seconds, and the run ends at --to
/// --photos &lt;dir&gt;        harness: also save a picture from each camera in data/views.json (needs a display);
///                       --views a,b takes only these, --size 1920x1080 sets the size of the window, --graphics 0|1|2 the quality
/// --pace                harness: play at real speed (60 frames per second at most) and report the frames that took longer
///                       than --over &lt;ms&gt; (default 45); see PaceReport
/// --characters &lt;a,b&gt;     only finds the parts of these models (see ToonCharacter) and writes them next to each as
///                       &lt;name&gt;.toon.res, then quits. --faces &lt;dir&gt; has the pictures of their faces,
///                       --pictures &lt;dir&gt; gets a front view of each face
/// </code>
/// Unknown arguments are kept in <see cref="Extra"/> for the game. Parsing never throws; problems are listed in
/// <see cref="Errors"/>.
/// </summary>
public sealed class RunOptions
{
    public string Scenario { get; set; } = "default";

    /// <summary>True if --scenario was given: start right there, without a title screen.</summary>
    public bool ScenarioGiven { get; set; }

    public bool Harness { get; set; }
    public int SettleFrames { get; set; } = 10;
    public int MaxFrames { get; set; } = 10000;
    public string? Screenshot { get; set; }
    public string? Report { get; set; }
    public string? Screens { get; set; }
    public string? Film { get; set; }
    public string? Photos { get; set; }
    public bool Pace { get; set; }
    public double Over { get; set; } = 45;

    /// <summary>Paths of the models whose parts are to be found, instead of a game.</summary>
    public string[]? Characters { get; set; }
    public string Faces { get; set; } = "faces";
    public string Pictures { get; set; } = "out";

    /// <summary>Names of the views to photograph. Null: all.</summary>
    public string[]? Views { get; set; }

    /// <summary>Value of the graphics setting (<c>Daylight.Quality</c>) in harness mode. Null: the default.</summary>
    public int? Graphics { get; set; }

    /// <summary>Size of the window in pixels. Null: as in game.json.</summary>
    public (int Width, int Height)? Size { get; set; }

    public double From { get; set; }
    public double To { get; set; } = double.PositiveInfinity;
    public List<string> Extra { get; } = [];
    public List<string> Errors { get; } = [];

    public static RunOptions FromCommandLine() => Parse(Godot.OS.GetCmdlineUserArgs());

    public static RunOptions Parse(IReadOnlyList<string> args)
    {
        var o = new RunOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            string? Value()
            {
                if (i + 1 < args.Count) return args[++i];
                o.Errors.Add($"Option {a} needs a value.");
                return null;
            }
            T Number<T>(T fallback, string expected) where T : struct, INumber<T>
            {
                if (Value() is not { } text) return fallback;
                if (T.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number >= T.Zero) return number;
                o.Errors.Add($"Option {a} expects {expected}, got '{text}'.");
                return fallback;
            }
            switch (a)
            {
                case "--scenario":
                    o.Scenario = Value() ?? o.Scenario;
                    o.ScenarioGiven = true;
                    break;
                case "--harness": o.Harness = true; break;
                case "--settle-frames": o.SettleFrames = Number(o.SettleFrames, "a non-negative integer"); break;
                case "--max-frames": o.MaxFrames = Number(o.MaxFrames, "a non-negative integer"); break;
                case "--screenshot": o.Screenshot = Value(); break;
                case "--report": o.Report = Value(); break;
                case "--screens": o.Screens = Value(); break;
                case "--film": o.Film = Value(); break;
                case "--photos": o.Photos = Value(); break;
                case "--pace": o.Pace = true; break;
                case "--over": o.Over = Number(o.Over, "milliseconds"); break;
                case "--characters": o.Characters = Value()?.Split(','); break;
                case "--faces": o.Faces = Value() ?? o.Faces; break;
                case "--pictures": o.Pictures = Value() ?? o.Pictures; break;
                case "--views": o.Views = Value()?.Split(','); break;
                case "--graphics": o.Graphics = Number(o.Graphics ?? 1, "0, 1 or 2"); break;
                case "--size":
                    if (Value() is not { } size) break;
                    if (size.Split('x') is [var w, var h] && int.TryParse(w, out int width) && int.TryParse(h, out int height) && width > 0 && height > 0) o.Size = (width, height);
                    else o.Errors.Add($"Option {a} expects e.g. 1920x1080, got '{size}'.");
                    break;
                case "--from": o.From = Number(o.From, "seconds"); break;
                case "--to": o.To = Number(o.To, "seconds"); break;
                default: o.Extra.Add(a); break;
            }
        }
        return o;
    }
}
