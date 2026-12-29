using System.Collections;
using Godot;
using RuntimeCheck.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>The screens of the menu, with the standard look and with one of the game.</summary>
public partial class Checker
{
    private Simulation<RuntimeCheckState> Sim => Runner.Simulation!;

    private IEnumerable<T> Visible<T>() where T : Control => GetTree().Root.FindChildren("*", typeof(T).Name, owned: false).OfType<T>()
        .Where(c => c.IsVisibleInTree() && !Closing(c));

    private static bool Closing(Node? node) => node != null && (node.IsQueuedForDeletion() || Closing(node.GetParent()));

    private bool Shows(string text) => Visible<Label>().Any(l => l.Text == text);

    private Button Item(string text) => Visible<Button>().FirstOrDefault(b => b.Text.StartsWith(text, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"No item '{text}'. There are: {string.Join(" | ", Visible<Button>().Select(b => b.Text))}");

    private void Choose(string text)
    {
        var item = Item(text);
        Check(!item.Disabled, $"'{text}' can be chosen.");
        item.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private void Escape()
    {
        Runner.Options.Harness = false; // where input is ignored
        ((IGameRunner)Runner).Input(new InputEventKey { Pressed = true, PhysicalKeycode = Key.Escape });
        Runner.Options.Harness = true;
    }

    private IEnumerator Menu()
    {
        // Pause and go on.
        Check(Shows("hud"), "The HUD is visible in the game.");
        Escape();
        int count = Sim.State.Count;
        Check(Runner.Paused && Shows("Paused") && !Shows("hud"), "Esc pauses and hides the HUD.");
        yield return 50;
        Check(Sim.State.Count == count, "Nothing moves while paused.");
        Check(Item("Resume").HasFocus(), "The first item is selected.");
        Check(Item("Load").Disabled, "Nothing to load yet.");
        Escape();
        Check(!Runner.Paused && Shows("hud"), "Esc goes back to the game.");
        yield return null;
        yield return null;
        Check(Sim.State.Count > count, "The game goes on.");

        // Settings.
        Runner.ShowPauseMenu();
        Choose("Settings");
        yield return null;
        Visible<HSlider>().ElementAt(1).Value = 0.25;
        Visible<HSlider>().ElementAt(3).Value = 1.5;
        Choose("Invert");
        Check(Mathf.Abs(Runner.Audio.MusicVolume - 0.25f) < 0.01f && Runner.Settings.Get("speed", 1) == 1.5f && Runner.Settings.IsOn("invert"), "Settings apply.");
        var userDir = Path.Combine(Path.GetTempPath(), $"smartengine-{System.Environment.ProcessId}");
        Check(new SettingsStore(Path.Combine(userDir, "settings.json")).Get("speed", 1) == 1.5f, "Settings are kept.");
        Escape();
        Check(Shows("Paused"), "Esc goes back one screen.");

        // Save, change, load.
        int saved = Sim.State.Count;
        Choose("Save");
        Choose("1   Empty");
        Check(Item("1   ").Text.EndsWith($"count {saved}"), "The save is listed with its summary.");
        Escape();
        Escape();
        yield return null;
        yield return null;
        yield return null;
        Runner.ShowPauseMenu();
        int later = Sim.State.Count, built = RuntimeCheckView.Built;
        Check(later > saved, "The game went on.");
        Choose("Load");
        Choose("1   ");
        Check(Sim.State.Count == saved && RuntimeCheckView.Built == built + 1 && !Runner.Paused, "Loading goes back to the save.");

        // Overwriting asks first; a damaged save is listed but cannot be loaded.
        yield return null;
        yield return null;
        Runner.ShowPauseMenu();
        saved = Sim.State.Count;
        Choose("Save");
        Choose("1   ");
        Check(Shows("Replace this save?"), "Asks before replacing.");
        Choose("Yes");
        Check(Item("1   ").Text.EndsWith($"count {saved}"), "Replaced.");
        File.WriteAllText(Path.Combine(userDir, "saves", "2.json"), "{ oops");
        Escape();
        Choose("Load");
        Check(Item("2   Cannot be read").Disabled, "A damaged save cannot be chosen.");
        Escape();

        // Start over, title screen, new game.
        Choose("Start Over");
        Choose("Yes");
        Check(Sim.State.Count == 0 && !Runner.Paused, "Starts over.");
        yield return null;
        Runner.ShowPauseMenu();
        Choose("Title Screen");
        Choose("Yes");
        Check(Shows("Check") && Runner.Paused && Runner.Audio.Music == "sounds/tone.ogg", "Shows the title with its music.");
        Escape();
        Check(Shows("Check"), "Esc does not leave the title.");
        yield return null;
        Choose("Continue");
        Choose("1   ");
        Check(Sim.State.Count == saved && !Runner.Paused && Runner.Audio.Music == null, "Continues from the title.");
        Runner.ShowTitle();
        Choose("New Game");
        Check(Sim.State.Count == 0 && !Runner.Paused, "Starts a new game.");
    }

    private MenuScreen _shown = null!;

    /// <summary>No buttons at all: every item is a bare control, so everything it does comes from MenuItem.Bind.</summary>
    private Control Bare(MenuScreen screen)
    {
        _shown = screen;
        var list = new VBoxContainer();
        foreach (var item in screen.Items) list.AddChild(item.Bind(new Control { CustomMinimumSize = new Vector2(200, 24) }));
        return list;
    }

    private void Press(Key key)
    {
        foreach (bool down in new[] { true, false }) GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
    }

    private void Click(MenuItem item)
    {
        var at = item.Control!.GetGlobalRect().GetCenter();
        foreach (bool down in new[] { true, false })
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at });
    }

    private MenuItem Selected => _shown.Items.FirstOrDefault(i => i.Control!.HasFocus()) ?? throw new InvalidOperationException($"Nothing is selected on {_shown.Kind}.");

    private MenuItem One(MenuItemKind kind) => _shown.Items.First(i => i.Kind == kind);

    private IEnumerator OwnLook()
    {
        RuntimeCheckView.Look = Bare;
        yield return null;
        yield return null;
        Runner.ShowPauseMenu();
        yield return null;
        Check(_shown.Kind == MenuScreenKind.Pause && Runner.Paused && Selected.Kind == MenuItemKind.Resume, "The own look is shown, with the first item selected.");
        Press(Key.Up);
        Check(Selected.Kind == MenuItemKind.ToTitle, "Up from the first item leads to the last.");
        Press(Key.Down);
        Press(Key.Down);
        Check(Selected.Kind == MenuItemKind.Save, "Down leads to the next item.");

        int saved = Sim.State.Count;
        Press(Key.Enter);
        yield return null;
        Check(_shown.Kind == MenuScreenKind.Save && _shown.Items.Count(i => i.Kind == MenuItemKind.Slot) == 3, "Enter opens the saves.");
        Check(_shown.Items[0].Save != null && _shown.Items[2].Save == null, "Slots tell what is saved there.");
        Click(_shown.Items[2]);
        yield return null;
        Check(_shown.Items[2].Save?.Summary == $"count {saved}", "A click saves.");
        Click(_shown.Items[2]);
        yield return null;
        Check(_shown.Kind == MenuScreenKind.Question && Selected.Kind == MenuItemKind.No, "Replacing asks, with No selected.");
        Escape();
        Escape();
        yield return null;

        Click(One(MenuItemKind.Settings));
        yield return null;
        var volume = _shown.Items[0];
        volume.Value = 0.5f;
        Press(Key.Right);
        Check(Mathf.Abs(volume.Value - 0.55f) < 0.001f && volume.ValueText == "55%" && Mathf.Abs(Runner.Audio.MasterVolume - 0.55f) < 0.01f, "Right raises the volume.");
        var invert = _shown.Items.First(i => i.Setting?.Name == "invert");
        bool on = invert.IsOn;
        Click(invert);
        Check(invert.IsOn != on && Runner.Settings.IsOn("invert") != on, "A click turns a switch.");
        Click(One(MenuItemKind.Back));
        yield return null;
        Check(_shown.Kind == MenuScreenKind.Pause, "Back leads to the pause menu.");
        Click(One(MenuItemKind.Resume));
        yield return null;
        yield return null;
        yield return null;
        Check(!Runner.Paused && Sim.State.Count > saved, "The game goes on.");

        Runner.ShowPauseMenu();
        yield return null;
        Click(One(MenuItemKind.Load));
        yield return null;
        Click(_shown.Items[2]);
        Check(!Runner.Paused && Sim.State.Count == saved, "A click loads.");
        RuntimeCheckView.Look = null;

        // A look that forgets something is reported, and the menu stays usable.
        var host = new FakeHost(this.Add(new Node()), Runner);
        var menu = new Menu(host, host.MenuOptions);
        menu.Open("pause");
        Check(host.Errors.Count == 1 && host.Errors[0].Contains("'Save' (Save)") && !host.Errors[0].Contains("'Resume'"), $"Reports what is missing: {string.Join(" | ", host.Errors)}");
        Choose("Resume");
        Check(!host.Paused && !menu.IsOpen, "The standard look steps in.");
        host.Root.QueueFree();
    }

    private sealed class FakeHost(Node root, GameRunner<RuntimeCheckState> runner) : IMenuHost
    {
        public List<string> Errors { get; } = new();
        public Node Root => root;
        public MenuOptions MenuOptions { get; } = new()
        {
            Texts = MenuTexts.English,
            Look = screen =>
            {
                var only = new Control();
                only.AddChild(screen.Items[0].Bind(new Button()));
                return only;
            },
        };
        public Audio Audio => runner.Audio;
        public SettingsStore Settings => runner.Settings;
        public SaveStore Saves => runner.Saves;
        public bool Paused { get; set; }
        public void StartGame(bool again) { }
        public void SaveGame(string slot) { }
        public void LoadGame(string slot) { }
        public void ReportError(string stage, Exception ex) => Errors.Add(ex.Message);
    }
}
