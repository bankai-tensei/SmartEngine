using System.Reflection;
using System.Text;

namespace SmartEngine.Cli;

/// <summary>A problem to show to the user as one message, without a stack trace.</summary>
internal sealed class SmartException(string message) : Exception(message);

internal static class Program
{
    /// <summary>Set by tools/smart.ps1 when running from the engine's sources: ignore the version a game pins.</summary>
    private const string DevVariable = "SMARTENGINE_DEV";

    private static string Usage => $"""
        smart - build, verify, run and export code-only Godot games

          smart setup [--templates]      download Godot (and the export templates) once per computer
          smart new <Name> [--3d]        create a game in ./<Name>
          smart verify                   build, test, run every scenario in Godot and take screenshots
              --skip-screenshots         headless Godot runs only
              --skip-godot               build and tests only
          smart film [scenario]          record a scenario as pictures, to check how it moves (out/film)
              --from <s>  --to <s>       only this span, in seconds
          smart photo [view...]          pictures from the cameras in assets/data/views.json and what they cost to draw
              --scenario <name>          state to show (default: default)   --size 1920x1080   --graphics 0|1|2 (fast, normal, fine)
          smart pace [scenario]          play a scenario at real speed and list the frames that took too long (out/pace)
              --over <ms>                what is too long (default: 45)
              --exported                 measure the game made by smart export
              --cold                     with empty shader caches, as on a player's first start
          smart run [scenario]           open the game in a window (for a human to play)
          smart export                   export for Windows and smoke-test the result
              --debug  --skip-smoke
              --bake-shaders             compile shaders now, not when a player first starts the game
          smart models [name...]         build models/*.mjs (Three.js) into assets/models/*.glb and render previews
              --try <file.mjs>           only try a model out: build and preview it in out/models
              --skip-preview             build only
              --view                     open the models in a window (for a human)
          smart textures [name...]       build textures/*.mjs into assets/textures and preview them
          smart shaders [name...]        compile assets/shaders/*.gdshader and render previews (out/shaders)
              --skip-preview             compile only
          smart gen                      only regenerate the project files (for an IDE)
          smart guide [topic]            how to write a game with this engine version, or more about: {string.Join(", ", GuideTopics)}
          smart version

        verify, film, photo, pace, run, export, models, textures, shaders and gen work on the game containing the current directory, or on --game <dir>.
        """;

    /// <summary>Version of the engine this tool carries.</summary>
    public static string Version { get; } =
        typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    /// <summary>Folder with everything the engine ships: SmartEngine.*.dll, Runtime/, modeling/, logo/, template/, template3d/, film.html, guide.md.</summary>
    public static string EngineDir { get; } = AppContext.BaseDirectory;

    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (!OperatingSystem.IsWindows()) throw new SmartException("smart only supports Windows for now.");
            return Dispatch(new Arguments(args), args);
        }
        catch (SmartException ex)
        {
            Console.Error.WriteLine($"smart: {ex.Message}");
            return 1;
        }
    }

    /// <summary>The commands that work on a game. Each takes its options and returns what to do with the game.</summary>
    private static readonly Dictionary<string, Func<Arguments, Func<GameProject, int>>> GameCommands = new()
    {
        ["gen"] = _ => game =>
        {
            Console.WriteLine($"Generated: {game.SolutionPath}");
            return 0;
        },
        ["verify"] = a =>
        {
            bool skipGodot = a.Flag("--skip-godot"), skipScreenshots = a.Flag("--skip-screenshots");
            return game => VerifyCommand.Run(game, skipGodot, skipScreenshots);
        },
        ["run"] = a =>
        {
            var scenario = a.Next();
            return game => RunCommand.Run(game, scenario);
        },
        ["film"] = a =>
        {
            string? from = a.Value("--from"), to = a.Value("--to");
            var scenario = a.Next() ?? "default";
            return game => FilmCommand.Run(game, scenario, from, to);
        },
        ["photo"] = a =>
        {
            string? scenario = a.Value("--scenario"), size = a.Value("--size"), graphics = a.Value("--graphics");
            var names = a.Rest();
            return game => PhotoCommand.Run(game, names, scenario ?? "default", size, graphics);
        },
        ["pace"] = a =>
        {
            var over = PaceCommand.ParseOver(a.Value("--over"));
            bool exported = a.Flag("--exported"), cold = a.Flag("--cold");
            var scenario = a.Next() ?? "default";
            return game => PaceCommand.Run(game, scenario, over, exported, cold);
        },
        ["models"] = a =>
        {
            var draft = a.Value("--try") is { } file ? Path.GetFullPath(file) : null;
            bool skipPreview = a.Flag("--skip-preview"), view = a.Flag("--view");
            var names = a.Rest();
            return game => ModelsCommand.Run(game, names, draft, skipPreview, view);
        },
        ["textures"] = a =>
        {
            var names = a.Rest();
            return game => TexturesCommand.Run(game, names);
        },
        ["shaders"] = a =>
        {
            bool skipPreview = a.Flag("--skip-preview");
            var names = a.Rest();
            return game => ShadersCommand.Run(game, names, skipPreview);
        },
        ["export"] = a =>
        {
            bool debug = a.Flag("--debug"), skipSmoke = a.Flag("--skip-smoke"), bakeShaders = a.Flag("--bake-shaders");
            return game => ExportCommand.Run(game, debug, skipSmoke, bakeShaders);
        },
    };

    private static int Dispatch(Arguments a, string[] raw)
    {
        var name = a.Next();
        if (name != null && GameCommands.TryGetValue(name, out var parse)) return OnGame(a, raw, parse);
        switch (name)
        {
            case null or "help" or "--help" or "-h":
                Console.WriteLine(Usage);
                return 0;
            case "version" or "--version":
                Console.WriteLine(Version);
                return 0;
            case "guide":
                var topic = a.Next();
                a.End();
                return ShowGuide(topic);
            case "setup":
                bool templates = a.Flag("--templates");
                a.End();
                return GodotInstall.Setup(templates);
            case "new":
                var game = a.Next() ?? throw new SmartException("smart new needs a name, e.g. smart new Tactics");
                bool threeD = a.Flag("--3d");
                a.End();
                return NewCommand.Run(game, Directory.GetCurrentDirectory(), threeD ? "template3d" : "template");
            default:
                throw new SmartException($"unknown command '{name}'. See: smart help");
        }
    }

    private static string GuideFile(string topic) => Path.Combine(EngineDir, "modeling", $"guide-{topic}.md");

    /// <summary>What smart guide has more about: modeling/guide-&lt;topic&gt;.md.</summary>
    internal static IReadOnlyList<string> GuideTopics => [.. Files.NamesIn(Path.Combine(EngineDir, "modeling"), "guide-*.md").Select(f => f["guide-".Length..])];

    /// <param name="topic">Null: the guide for the game itself.</param>
    private static int ShowGuide(string? topic)
    {
        if (topic != null && Files.Unknown([topic], GuideTopics, "guide") is { } unknown) throw new SmartException(unknown);
        Console.WriteLine($"SmartEngine {Version}: {EngineDir}\n");
        Console.WriteLine(File.ReadAllText(topic == null ? Path.Combine(EngineDir, "guide.md") : GuideFile(topic)));
        return 0;
    }

    /// <summary>Runs a command on a game: hands over to the version the game pins if it is another one, otherwise
    /// regenerates the project files and runs what <paramref name="parse"/> makes of the options.</summary>
    private static int OnGame(Arguments a, string[] raw, Func<Arguments, Func<GameProject, int>> parse)
    {
        var root = GameProject.FindRoot(a.Value("--game") ?? Directory.GetCurrentDirectory());
        // Before parsing: another version may know other options and another game.json.
        var pinned = GameProject.PinnedVersion(root);
        if (pinned != null && pinned != Version && Environment.GetEnvironmentVariable(DevVariable) != "1")
        {
            Console.WriteLine($"smart {Version}: this game pins {pinned}; handing over to it.");
            if (Shell.Passthrough("dotnet", ["tool", "restore"], root) != 0)
                throw new SmartException($"could not restore SmartEngine.Tool {pinned} (see above).");
            return Shell.Passthrough("dotnet", ["smart", .. Arguments.Without(raw, "--game"), "--game", root], root);
        }
        var command = parse(a);
        a.End();
        var game = GameProject.Load(root);
        ProjectFiles.Write(game);
        return command(game);
    }
}
