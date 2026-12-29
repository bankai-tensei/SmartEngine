using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime;

public enum MenuScreenKind { Title, Pause, Settings, Save, Load, Question, Message }

public enum MenuItemKind { Start, Continue, Settings, Quit, Resume, Save, Load, Restart, ToTitle, Setting, Slot, Back, Yes, No }

/// <summary>
/// What one screen of the menu shows and does, without saying how it looks. <see cref="MenuOptions.Look"/> turns it into
/// controls. The engine keeps doing the rest: pausing, starting, saving, loading, settings, questions, Esc and gamepad,
/// moving between items, sounds, and going back.
/// </summary>
public sealed class MenuScreen
{
    private readonly float _unit;

    internal MenuScreen(MenuScreenKind kind, string heading, MenuOptions options, IReadOnlyList<MenuItem> items, float unit, bool appearing)
    {
        (Kind, Heading, Options, Items, _unit, Appearing) = (kind, heading, options, items, unit, appearing);
        Help = kind is MenuScreenKind.Title or MenuScreenKind.Pause ? options.Help : null;
    }

    public MenuScreenKind Kind { get; }

    /// <summary>Title of the game or of the screen, or the text of the question or message.</summary>
    public string Heading { get; }

    /// <summary>How to play; only on the title and pause screens.</summary>
    public string? Help { get; }

    public MenuOptions Options { get; }

    /// <summary>Everything that can be chosen here, in the usual order. Each enabled one needs a control
    /// (<see cref="MenuItem.Bind{T}"/>).</summary>
    public IReadOnlyList<MenuItem> Items { get; }

    /// <summary>False when the same screen is only built again, because the window changed its size: no entrance then.</summary>
    public bool Appearing { get; }

    /// <summary>Screen pixels for a length designed for a window 720 pixels high.</summary>
    public int Size(float design) => Mathf.RoundToInt(design * _unit);
}

/// <summary>Something to choose or set. Give it a control with <see cref="Bind{T}"/>; that is all it needs to work.</summary>
public sealed class MenuItem
{
    private readonly Action? _choose;
    private float _value;

    internal MenuItem(MenuItemKind kind, string text, Action? choose, bool enabled = true) =>
        (Kind, Text, _choose, Enabled) = (kind, text, choose, enabled);

    public MenuItemKind Kind { get; }
    public string Text { get; }

    /// <summary>False: shown, but cannot be chosen, e.g. "Continue" without a save.</summary>
    public bool Enabled { get; }

    /// <summary>For <see cref="MenuItemKind.Slot"/>: its number, from 1.</summary>
    public int Slot { get; internal init; }

    /// <summary>For <see cref="MenuItemKind.Slot"/>: what is saved there, or null if it is empty.</summary>
    public SaveInfo? Save { get; internal init; }

    /// <summary>For <see cref="MenuItemKind.Setting"/>.</summary>
    public GameSetting? Setting { get; internal init; }

    /// <summary>Value of the setting. Setting it applies and stores it.</summary>
    public float Value
    {
        get => _value;
        set
        {
            if (Setting == null) throw new InvalidOperationException($"'{Text}' is not a setting.");
            value = Mathf.Clamp(value, Setting.Min, Setting.Max);
            if (Mathf.IsEqualApprox(value, _value)) return;
            _value = value;
            Store?.Invoke(value);
            Changed?.Invoke();
        }
    }

    public bool IsOn => _value > 0.5f;

    /// <summary>The value as shown to the player: "80%", "1.5", "On".</summary>
    public string ValueText => Setting switch
    {
        null => "",
        { IsToggle: true } => IsOn ? OnText : OffText,
        { Choices: { } words } => words[Math.Clamp((int)MathF.Round(_value), 0, words.Length - 1)],
        { Max: <= 1 } => $"{_value * 100:0}%",
        { Step: < 1 } => $"{_value:0.0}",
        _ => $"{_value:0}",
    };

    /// <summary>The setting has a new value.</summary>
    public event Action? Changed;

    internal string OnText { get; init; } = "";
    internal string OffText { get; init; } = "";
    internal float InitialValue { init => _value = value; }
    internal Action<float>? Store { get; init; }
    internal Action? Moved { get; init; }
    internal Action? Chosen { get; init; }

    /// <summary>The control given to <see cref="Bind{T}"/>.</summary>
    internal Control? Control { get; private set; }

    internal void Unbind()
    {
        Control = null;
        Changed = null;
    }

    /// <summary>Does what the item is for. A bound control calls it by itself.</summary>
    public void Choose()
    {
        if (!Enabled) return;
        if (Setting is { IsToggle: true }) Value = IsOn ? 0 : 1;
        else if (_choose != null) _choose();
        else return;
        Chosen?.Invoke(); // afterwards: starting a game stops all sounds
    }

    /// <summary>
    /// Makes a control the one for this item, for mouse, keyboard and gamepad: a button (also a TextureButton), a slider for
    /// a setting, or any other control, e.g. one that draws itself. The selected item is the focused control:
    /// react to FocusEntered and FocusExited to show it. Returns the control.
    /// </summary>
    public T Bind<T>(T control) where T : Control
    {
        if (Control != null) throw new InvalidOperationException($"'{Text}' already has a control.");
        Control = control;
        control.FocusMode = Enabled ? Godot.Control.FocusModeEnum.All : Godot.Control.FocusModeEnum.None;
        if (control.MouseFilter == Godot.Control.MouseFilterEnum.Ignore) control.MouseFilter = Godot.Control.MouseFilterEnum.Stop;
        control.MouseEntered += () =>
        {
            if (Enabled) control.GrabFocus();
        };
        control.FocusEntered += () => Moved?.Invoke();

        if (Setting is { IsToggle: false } && control is Godot.Range range)
        {
            (range.MinValue, range.MaxValue, range.Step) = (Setting.Min, Setting.Max, Setting.Step);
            range.SetValueNoSignal(Value);
            range.ValueChanged += v => Value = (float)v;
            Changed += () => range.SetValueNoSignal(Value);
            return control;
        }
        var button = control as BaseButton;
        if (button != null)
        {
            button.Disabled = !Enabled;
            button.Pressed += Choose;
            if (button.ToggleMode)
            {
                button.SetPressedNoSignal(IsOn);
                Changed += () => button.SetPressedNoSignal(IsOn);
            }
        }
        control.GuiInput += e =>
        {
            int way = Setting == null ? 0 : e.IsActionPressed("ui_right", true) ? 1 : e.IsActionPressed("ui_left", true) ? -1 : 0;
            if (way != 0) Value = Setting!.IsToggle ? (way > 0 ? 1 : 0) : Value + way * Setting.Step;
            else if (button == null && (e.IsActionPressed("ui_accept") || e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })) Choose();
            else return;
            if (GodotObject.IsInstanceValid(control) && control.IsInsideTree()) control.AcceptEvent();
        };
        return control;
    }
}
