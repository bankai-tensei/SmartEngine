using System.Diagnostics;
using System.Text.Json;
using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// A verification run (<c>--harness</c>): the runner plays the scenario with a fixed frame time and without input, and this
/// class decides when it is over, takes the pictures, writes the report (<see cref="HarnessReport"/>) and quits.
/// <para>The run ends when the scenario is complete (real time: Tick &gt;= Ticks; turn: idle and the last tick has been
/// animated) plus <c>--settle-frames</c>, or at <c>--max-frames</c>. Then it saves <c>--screenshot</c>, <c>--screens</c>,
/// <c>--photos</c> and <c>--film</c> (unless the display is headless). With <c>--pace</c> it plays at real speed instead and
/// measures the frames. The exit code is 0 only if the runtime state's digest
/// equals a fresh pure-Core run to the same tick and no errors were recorded.</para>
/// </summary>
internal sealed class Harness<TState> where TState : class
{
    /// <summary>Drawn before the end of a scenario, so that particles, smoothing over time and exposure settle.</summary>
    private const double DrawnSeconds = 3;

    private readonly GameRunner<TState> _runner;
    private readonly Node _root;
    private readonly ErrorLog _errors;
    private readonly Menu? _menu;
    private readonly RunOptions _options;
    private readonly bool _draws = DisplayServer.GetName() != "headless";
    private readonly Film? _film;
    private readonly List<string> _warnings = [];
    private readonly Pace? _pace;
    private readonly double _processAge = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds; // when the clock started
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    /// <summary>What is still to do once the scenario is over. Each is called every frame until it returns true.</summary>
    private readonly Queue<Func<bool>> _closing = new();
    private HarnessReport? _report; // not null: the scenario is over
    private int _settled, _closingFrames, _screenFrames;

    public Harness(GameRunner<TState> runner, Node root, ErrorLog errors, Menu? menu)
    {
        (_runner, _root, _errors, _menu, _options) = (runner, root, errors, menu, runner.Options);
        if (runner.Simulation is not { } sim) return; // setup failed: only reported
        if (_options.Film != null)
        {
            Film? film = null;
            errors.Try("Setup", () => film = new Film(root, _options, sim.Events, _warnings.Add));
            _film = film;
        }
        if (_options.Pace)
        {
            _pace = new Pace(_options.Over);
            sim.Events.SubscribeAll(e => _pace.Event(e.GetType().Name));
            RenderingServer.FramePreDraw += OnDrawBegin;
            RenderingServer.FramePostDraw += OnDrawEnd;
        }
        if (_options.Screens is { } screens && menu != null)
        {
            _closing.Enqueue(CheckSaving);
            _closing.Enqueue(() => TakeScreens(menu, ToOsPath(screens)));
        }
        if (_options.Photos != null && _draws)
        {
            Photos? photos = null; // reads its views at the end, when the menu is out of the way
            _closing.Enqueue(() => (photos ??= new Photos(root, _options, runner.Content, runner.Module.Json, SavePicture)).Step());
        }
        if (_film != null) _closing.Enqueue(_film.Finish);
    }

    /// <summary>Frames have a fixed length anyway: render them as fast as possible instead of waiting for the screen.
    /// With <c>--pace</c> a timer keeps the usual speed, because the hidden desktop has no screen to wait for.</summary>
    public static void SetUpWindow(RunOptions options)
    {
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Godot.Engine.MaxFps = options.Pace ? 60 : 0;
        if (options.Size is { } size) DisplayServer.WindowSetSize(new Vector2I(size.Width, size.Height));
    }

    /// <summary>True once the game was told to quit.</summary>
    public bool Finished { get; private set; }

    /// <summary>Call at the start of every frame.</summary>
    public void BeforeFrame()
    {
        _film?.Capture();
        if (_report == null) _pace?.Begin(Now);
    }

    /// <summary>Call at the end of every frame.</summary>
    public void AfterFrame()
    {
        _pace?.Built(_runner.Simulation!.Tick, _runner.Warming);
        if (_report != null) Close();
        else if (_runner.Simulation is not { } sim || IsOver(sim)) Finish();
    }

    /// <summary>Seconds since the process started, by a real clock.</summary>
    private double Now => _processAge + _clock.Elapsed.TotalSeconds;

    private void OnDrawBegin() => _pace!.DrawBegin(Now);

    private void OnDrawEnd() => _pace!.DrawEnd(Now);

    private bool IsOver(Simulation<TState> sim)
    {
        double seconds = _runner.Frames * GameRunner<TState>.HarnessDelta;
        // Only the last picture is kept: draw the end of a long scenario, not all of it. The rest of the view runs as usual.
        if (_options.Screenshot != null && _film == null && _pace == null && !_runner.IsTurnMode)
            RenderingServer.RenderLoopEnabled = _runner.Scenario!.Ticks * (1.0 / sim.Config.TicksPerSecond) - seconds < DrawnSeconds;
        if (_film != null)
        {
            _errors.Try("Film", () => _film.Frame(seconds, sim.Tick));
            if (seconds > _options.To) return true;
        }
        bool complete = _runner.IsScenarioComplete;
        if (complete && ++_settled > _options.SettleFrames) return true;
        if (_runner.Frames < _options.MaxFrames) return false;
        if (!complete) _errors.Record("Harness", $"Reached --max-frames {_options.MaxFrames} before the scenario completed (tick {sim.Tick}).");
        return true;
    }

    /// <summary>The scenario is over: take the picture, compare the state, then go on with <see cref="_closing"/>.</summary>
    private void Finish()
    {
        RenderingServer.RenderLoopEnabled = true;
        if (_pace != null)
        {
            RenderingServer.FramePreDraw -= OnDrawBegin;
            RenderingServer.FramePostDraw -= OnDrawEnd;
        }
        if (_options.Screenshot != null) SavePicture(_options.Screenshot);
        _report = CreateReport();
        _runner.Audio.StopAll(); // Godot complains about sounds that are still playing when it quits
        Close();
    }

    private void Close()
    {
        _closingFrames++;
        while (_closing.TryPeek(out var step))
        {
            bool done = true; // also if it fails
            _errors.Try("Harness", () => done = step());
            if (!done) return;
            _closing.Dequeue();
        }
        if (_closingFrames >= 3) Quit(_report!); // let the audio thread drop the stopped sounds
    }

    // ---------------------------------------------------------------- after the scenario

    /// <summary>A view must be able to start in the middle of a game, and the loaded state must be the saved one.</summary>
    private bool CheckSaving()
    {
        var before = _runner.Module.Digest(_runner.Simulation!.State);
        _runner.SaveGame("1");
        _runner.LoadGame("1");
        if (_runner.Module.Digest(_runner.Simulation.State) != before) _errors.Record("Saves", "The loaded state differs from the saved one.");
        _runner.Draw();
        return true;
    }

    /// <summary>A picture of each screen of the menu. A screen needs a few frames to be laid out and drawn.</summary>
    private bool TakeScreens(Menu menu, string dir)
    {
        int perScreen = menu.HasLook ? 60 : 4; // the game's own look may have an entrance
        var (screen, frame) = Math.DivRem(_screenFrames++, perScreen);
        if (screen == Menu.Screens.Count) return true;
        var name = Menu.Screens[screen];
        if (frame == 0)
        {
            menu.Open(name);
        }
        else if (frame == perScreen - 1)
        {
            menu.CheckVisible();
            SavePicture(Path.Combine(dir, $"screen-{name}.png"));
        }
        return false;
    }

    private void SavePicture(string file)
    {
        if (!_draws) return;
        _errors.Try("Screenshot", () =>
        {
            var path = ToOsPath(file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var image = _root.GetViewport().GetTexture().GetImage();
            var error = image.SavePng(path);
            if (error != Error.Ok) _errors.Record("Screenshot", $"SavePng({path}) failed: {error}");
            // A film judges all of its pictures instead, its end too.
            if (_film == null && BlankPicture.Is(image)) _warnings.Add($"{Path.GetFileName(path)} shows nothing but one colour");
        });
    }

    // ---------------------------------------------------------------- report

    private HarnessReport CreateReport()
    {
        string? digest = null, reference = null;
        if (_runner is { Simulation: { } sim, Scenario: { } scenario })
        {
            _errors.Try("Digest", () => digest = _runner.Module.Digest(sim.State));
            _errors.Try("Reference", () =>
            {
                var pure = _runner.Module.CreateSimulation(scenario, _runner.Content);
                pure.RunTicks(sim.Tick);
                reference = _runner.Module.Digest(pure.State);
            });
        }
        return new HarnessReport
        {
            Game = _runner.Module.Name,
            Scenario = _runner.ScenarioName,
            Mode = _runner.Scenario == null ? null : _runner.IsTurnMode ? "turn" : "realTime",
            Display = DisplayServer.GetName(),
            Frames = _runner.Frames,
            Tick = _runner.Simulation?.Tick ?? 0,
            Digest = digest,
            ReferenceDigest = reference,
            Match = digest != null && digest == reference,
            Sounds = new SortedDictionary<string, int>(_runner.Audio.Played.ToDictionary(), StringComparer.Ordinal),
            Pace = _pace?.Finish(),
        };
    }

    private void Quit(HarnessReport report)
    {
        Finished = true;
        _runner.DeleteUserFiles();
        report.Errors = [.. _errors.Errors];
        report.Warnings = _warnings;
        bool ok = report.Match && report.Errors.Count == 0;
        if (_options.Report != null)
        {
            try
            {
                var path = ToOsPath(_options.Report);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonSerializer.Serialize(report, HarnessReport.JsonOptions));
            }
            catch (Exception ex)
            {
                GD.PushError($"[harness] could not write report: {ex.Message}");
                ok = false;
            }
        }
        GD.Print($"[harness] {(ok ? "OK" : "FAIL")} game={report.Game} scenario={report.Scenario} frames={report.Frames} tick={report.Tick} match={report.Match} errors={report.Errors.Count}");
        _root.GetTree().Quit(ok ? 0 : 1);
    }

    private static string ToOsPath(string path) =>
        path.StartsWith("res://", StringComparison.Ordinal) || path.StartsWith("user://", StringComparison.Ordinal) ? ProjectSettings.GlobalizePath(path) : Path.GetFullPath(path);
}
