using Godot;
using SmartEngine.Core;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>What the generated <c>Main : Node</c> of a game needs from its runner, without knowing the state type.</summary>
public interface IGameRunner
{
    /// <summary>Call from <c>Main._Process</c>.</summary>
    void Process(double delta);

    /// <summary>Call from <c>Main._UnhandledInput</c>. Ignored in harness mode.</summary>
    void Input(InputEvent e);
}

public static class GameRunner
{
    /// <summary>Creates the runner, inferring the state type from the module and the view.</summary>
    public static IGameRunner Create<TState>(Node root, GameModule<TState> module, Func<IGameView<TState>> createView)
        where TState : class
    {
        var options = RunOptions.FromCommandLine();
        return options.Characters is { } models ? new ToonPreparation(root, models, options.Faces, options.Pictures, module.Json) : new GameRunner<TState>(root, module, createView, options);
    }
}

/// <summary>
/// Owns and drives one game inside Godot. Created by the game's <c>Main : Node</c>, which <c>smart</c> generates and
/// which only forwards frames and input.
/// On construction it parses <see cref="RunOptions"/>, loads <c>res://data/scenarios/&lt;name&gt;.json</c> through a
/// <see cref="GodotContentSource"/> rooted at res://data, creates the simulation with
/// <see cref="GameModule{TState}.CreateSimulation"/> and calls <see cref="IGameView{TState}.Build"/>.
/// <para><b>Menu</b>: if the view returns <see cref="IGameView{TState}.Menu"/>, the game begins with the title screen
/// and can be paused, saved and loaded. Each new or loaded game gets a new simulation and a new view.</para>
/// <para><b>Real-time scenarios</b>: every frame <c>sim.Advance(delta)</c>; the view interpolates with
/// <see cref="Simulation{TState}.Alpha"/>.</para>
/// <para><b>Turn scenarios</b>: played back tick by tick, see <see cref="TurnPlayback{TState}"/>.</para>
/// <para><b>Harness mode</b> (<c>--harness</c>): frame time is a fixed 1/60 s (not wall clock) and input is ignored, so runs
/// are reproducible. Only <c>--pace</c> plays in real time. See <see cref="Harness{TState}"/>.</para>
/// <para>Exceptions thrown during setup, Process, Input or Render are caught, pushed to the Godot log with
/// <c>GD.PushError</c> and recorded in <see cref="Errors"/>; the game keeps running.</para>
/// </summary>
public sealed class GameRunner<TState> : IGameRunner, IMenuHost where TState : class
{
    /// <summary>Frame time used in harness mode.</summary>
    public const double HarnessDelta = 1.0 / 60.0;

    /// <summary>Turn mode: ticks played back in one burst before it is treated as a rule that never settles
    /// (same limit as <see cref="Simulation{TState}.RunUntilIdle"/>'s default).</summary>
    public const long MaxTurnTicks = 100_000;

    private readonly Node _root;
    private readonly Func<IGameView<TState>> _createView;
    private readonly ErrorLog _errors = new();
    private readonly string _userDir;
    private readonly Menu? _menu;
    private readonly Harness<TState>? _harness;
    private readonly Warmup _warmup;

    private IGameView<TState>? _view;
    private Node? _gameNode; // everything the view created
    private TurnPlayback<TState>? _turn; // turn mode only
    private bool _paused, _drawn, _openLater;

    public GameRunner(Node root, GameModule<TState> module, Func<IGameView<TState>> createView, RunOptions? options = null)
    {
        _root = root;
        _root.ProcessMode = Node.ProcessModeEnum.Always; // pausing stops only the view's nodes
        Module = module;
        _createView = createView;
        Options = options ?? RunOptions.FromCommandLine();
        Content = new GodotContentSource("res://data");
        foreach (var e in Options.Errors) _errors.Record("Options", e);
        if (Options.Harness) Harness<TState>.SetUpWindow(Options);

        // Checks must neither depend on the player's files nor change them.
        _userDir = Options.Harness ? Path.Combine(Path.GetTempPath(), $"smartengine-{System.Environment.ProcessId}") : OS.GetUserDataDir();
        Settings = new SettingsStore(Path.Combine(_userDir, "settings.json"));
        Saves = new SaveStore(Path.Combine(_userDir, "saves"));
        Audio = new Audio(root);
        _warmup = new Warmup(root, _errors, draws: DisplayServer.GetName() != "headless" && Options is not { Harness: true, Pace: false });
        ApplySettings();
        Settings.Changed += _ => ApplySettings();
        if (Options is { Harness: true, Graphics: { } graphics }) Settings.Set(Daylight.Quality, graphics);

        try
        {
            NewGame(Options.Scenario);
            GD.Print($"[runner] {module.Name}: scenario '{ScenarioName}' ({Scenario!.Mode}), harness={Options.Harness}, display={DisplayServer.GetName()}");
            if (_view!.Menu is { } menu) _menu = new Menu(this, menu);
            if (!Options.Harness && !Options.ScenarioGiven) Open();
        }
        catch (Exception ex)
        {
            _errors.Record("Setup", ex);
        }
        if (Options.Harness) _harness = new Harness<TState>(this, root, _errors, _menu);
    }

    public GameModule<TState> Module { get; }
    public RunOptions Options { get; }
    public IContentSource Content { get; }

    /// <summary>Sound files, music and their volume.</summary>
    public Audio Audio { get; }

    /// <summary>What the player chose on the settings screen.</summary>
    public SettingsStore Settings { get; }

    public SaveStore Saves { get; }

    /// <summary>File name of <see cref="Scenario"/> without extension (data/scenarios).</summary>
    public string ScenarioName { get; private set; } = "";

    /// <summary>Null if setup failed (see <see cref="Errors"/>).</summary>
    public Scenario? Scenario { get; private set; }

    /// <summary>Null if setup failed (see <see cref="Errors"/>).</summary>
    public Simulation<TState>? Simulation { get; private set; }

    /// <summary>While true no tick runs, the view is not called and its nodes stand still.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            if (_paused == value) return;
            _paused = value;
            _root.GetTree().Paused = value;
            Audio.PauseSounds(value);
        }
    }

    /// <summary>Opens the title screen over the current game. Does nothing without <see cref="IGameView{TState}.Menu"/>.</summary>
    public void ShowTitle() => _menu?.Open("title");

    /// <summary>What the player sees first: the title screen, after the engine's logo if the game wants it.</summary>
    internal void Open()
    {
        _openLater = _warmup.Busy;
        if (_openLater) return;
        if (_view!.Menu is not { EngineSplash: true })
        {
            ShowTitle();
            return;
        }
        Paused = true;
        EngineSplash.Show(_root, ShowTitle);
    }

    /// <summary>Opens the pause menu. Does nothing without <see cref="IGameView{TState}.Menu"/>.</summary>
    public void ShowPauseMenu() => _menu?.Open("pause");

    /// <summary>
    /// Draws things once before the game needs them, one per frame and behind a cover, so that the picture does not stop when they
    /// first appear: only then does the graphics card prepare a material. Call it in <see cref="IGameView{TState}.Build"/>, or
    /// later, e.g. before a fight. Until it is over no tick runs, input is ignored, and the title screen waits.
    /// <para>What was drawn stays in memory. A name is done once per start of the program: calling this in every Build costs
    /// nothing. smart verify only makes the things, all at once; smart pace shows whether something is missing.</para>
    /// </summary>
    /// <param name="things">Each makes something below the node it gets, which is in front of the camera: a model, particles, an
    /// effect with its material. No sounds.</param>
    /// <param name="screen">What to show meanwhile, over the whole window. It can read <see cref="Warmed"/>. Null: a plain screen
    /// with a bar.</param>
    public void Warm(string name, IReadOnlyList<Action<Node3D>> things, Func<Control>? screen = null) => _warmup.Add(name, things, screen);

    /// <summary>How much of the current <see cref="Warm"/> is done, 0..1. 1 if there is none.</summary>
    public float Warmed => _warmup.Share;

    internal bool Warming => _warmup.Busy;

    /// <summary>Starts a scenario from its beginning with a new simulation and a new view.</summary>
    public void NewGame(string scenario)
    {
        var path = $"scenarios/{scenario}.json";
        var loaded = SmartEngine.Core.Scenario.Parse(Content.ReadText(path), Module.Json);
        if (loaded.Game.Length > 0 && loaded.Game != Module.Name)
            _errors.Record("Setup", $"{path} is for game '{loaded.Game}', not '{Module.Name}'.");
        Begin(scenario, loaded, Module.CreateSimulation(loaded, Content));
    }

    /// <summary>Saves the running game. Slots 1, 2, 3... are the ones shown in the menu; other names are free for the
    /// game, e.g. "auto".</summary>
    public void SaveGame(string slot)
    {
        var sim = Simulation ?? throw new InvalidOperationException("No game is running.");
        Saves.Write(new SaveInfo(slot, DateTimeOffset.UtcNow, ScenarioName, _view!.Summary(sim)), Module.Save(sim));
    }

    /// <summary>Continues a saved game. Throws and leaves the running game alone if the save cannot be read.</summary>
    public void LoadGame(string slot)
    {
        var (info, json) = Saves.Read(slot);
        var scenario = SmartEngine.Core.Scenario.Parse(Content.ReadText($"scenarios/{info.Scenario}.json"), Module.Json);
        Begin(info.Scenario, scenario, Module.Load(json));
    }

    private void Begin(string name, Scenario scenario, Simulation<TState> sim)
    {
        Audio.StopSounds();
        _warmup.Cancel();
        // Freed after the new view was built, so that models used by both stay loaded.
        var old = _gameNode;
        if (old != null) _root.RemoveChild(old);
        try
        {
            (ScenarioName, Scenario, Simulation) = (name, scenario, sim);
            _turn = scenario.Mode == ScenarioMode.Turn ? new TurnPlayback<TState>(sim) : null;
            (Alpha, _drawn) = (1, false);
            _view = _createView();
            _gameNode = _root.Add(new Node { ProcessMode = Node.ProcessModeEnum.Pausable }, "Game");
            _view.Build(_gameNode, sim, this);
            if (_paused) Audio.PauseSounds(true);
        }
        finally
        {
            old?.Free();
        }
    }

    private void ApplySettings()
    {
        Audio.MasterVolume = Settings.Get(SettingNames.MasterVolume, SettingNames.DefaultVolume);
        Audio.MusicVolume = Settings.Get(SettingNames.MusicVolume, SettingNames.DefaultVolume);
        Audio.SoundVolume = Settings.Get(SettingNames.SoundVolume, SettingNames.DefaultVolume);
        if (Options.Harness) return;
        bool full = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        if (Settings.IsOn(SettingNames.Fullscreen) != full)
            DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }

    Node IMenuHost.Root => _root;

    MenuOptions? IMenuHost.MenuOptions => _view?.Menu;

    void IMenuHost.StartGame(bool again) => NewGame(again ? ScenarioName : Options.Scenario);

    void IMenuHost.ReportError(string stage, Exception ex) => _errors.Record(stage, ex);

    public bool IsTurnMode => Scenario?.Mode == ScenarioMode.Turn;

    /// <summary>Alpha passed to the view in the last frame.</summary>
    public double Alpha { get; private set; } = 1;

    /// <summary>Frames processed so far.</summary>
    public int Frames { get; private set; }

    public IReadOnlyList<string> Errors => _errors.Errors;

    /// <summary>True when the scenario has run its course (real time: Tick &gt;= Ticks; turn: idle and the last
    /// tick has been animated).</summary>
    public bool IsScenarioComplete => !Warming && Simulation != null && Scenario != null && (_turn?.Idle ?? Simulation.Tick >= Scenario.Ticks);

    /// <summary>Call from <c>Main._Process</c>.</summary>
    public void Process(double delta)
    {
        if (_harness is { Finished: true }) return;
        _errors.Frame = ++Frames;
        _harness?.BeforeFrame();
        if (Warming)
        {
            _warmup.Frame();
            if (_openLater && !Warming) Open();
        }
        if (Simulation is { } sim && _view != null && (!_paused || !_drawn)) // behind the title screen the game is drawn once
        {
            _errors.Try("Process", () => Step(sim, Options is { Harness: true, Pace: false } ? HarnessDelta : delta));
            _drawn = true;
            _errors.Try("Render", () => _view.Render(sim, Alpha));
        }
        _harness?.AfterFrame();
    }

    private void Step(Simulation<TState> sim, double seconds)
    {
        Alpha = 1;
        if (_paused || Warming || (_harness != null && IsScenarioComplete)) return; // the harness keeps rendering the end state
        if (_turn != null)
        {
            Alpha = _turn.Step(seconds);
            return;
        }
        sim.Advance(seconds);
        Alpha = sim.Alpha;
    }

    /// <summary>Shows the current state at once, without waiting for the next frame.</summary>
    internal void Draw() => _view!.Render(Simulation!, 1);

    /// <summary>Settings and saves of a harness run are not kept.</summary>
    internal void DeleteUserFiles()
    {
        if (Options.Harness && Directory.Exists(_userDir)) _errors.Try("Saves", () => Directory.Delete(_userDir, recursive: true));
    }

    /// <summary>Call from <c>Main._UnhandledInput</c>. Ignored in harness mode.</summary>
    public void Input(InputEvent e)
    {
        if (Options.Harness || Warming || Simulation == null || _view == null) return;
        _errors.Try("Input", () =>
        {
            if (_menu != null && _menu.HandleInput(e)) return;
            if (!_paused) _view.HandleInput(e, Simulation);
        });
    }
}
