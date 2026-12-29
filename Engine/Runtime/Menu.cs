using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>What the menu needs from the runner, without the state type.</summary>
internal interface IMenuHost
{
    Node Root { get; }

    /// <summary>Of the current view, so that a look can show something of the running game.</summary>
    MenuOptions? MenuOptions { get; }

    Audio Audio { get; }
    SettingsStore Settings { get; }
    SaveStore Saves { get; }
    bool Paused { get; set; }

    /// <summary>Starts the scenario that was given at launch, or the current one again.</summary>
    void StartGame(bool again);

    void SaveGame(string slot);
    void LoadGame(string slot);
    void ReportError(string stage, Exception ex);
}

/// <summary>What the title, pause, settings and save screens do. How they look comes from <see cref="MenuOptions.Look"/>
/// or <see cref="StandardLook"/>. The game stays visible, paused, behind them.</summary>
internal sealed class Menu
{
    private static readonly OrderedDictionary<string, Action<Menu>> Tops = new()
    {
        ["title"] = m => m.ShowTitle(),
        ["pause"] = m => m.ShowPause(),
        ["settings"] = m => m.ShowSettings(),
        ["saves"] = m => m.ShowSlots(saving: true),
        ["question"] = m => m.Ask(m._options.Texts.AskLeave, m.Back),
    };

    /// <summary>What <see cref="Open"/> can show. smart verify takes a picture of each.</summary>
    public static IReadOnlyList<string> Screens => Tops.Keys;

    private readonly IMenuHost _host;
    private readonly CanvasLayer _layer;
    private readonly Stack<Action> _back = new(); // how to show the screens below the current one again
    private MenuOptions _options;
    private Control? _root;
    private MenuScreen? _screen;
    private Action? _rebuild;
    private bool _onTitle, _quiet, _refreshing;
    private Input.MouseModeEnum _mouse;

    public Menu(IMenuHost host, MenuOptions options)
    {
        (_host, _options) = (host, options);
        _layer = host.Root.Add(new CanvasLayer { Layer = 100, ProcessMode = Node.ProcessModeEnum.Always }, "Menu");
        host.Root.GetViewport().SizeChanged += Refresh;
    }

    public bool IsOpen => _root != null;

    public bool HasLook => _options.Look != null;

    /// <summary>The top screen, starting afresh.</summary>
    public void Open(string screen)
    {
        if (!Tops.TryGetValue(screen, out var show)) throw new ArgumentException($"No screen '{screen}'.", nameof(screen));
        _options = _host.MenuOptions ?? _options;
        if (!IsOpen) _mouse = Input.MouseMode;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        _back.Clear();
        _onTitle = screen == "title";
        _host.Paused = true;
        _host.Root.ShowHuds(false); // it would shine through
        show(this);
    }

    /// <summary>Back to the game.</summary>
    public void Close()
    {
        if (!IsOpen) return;
        _root!.QueueFree();
        _root = null;
        _screen = null;
        _rebuild = null;
        _back.Clear();
        _host.Root.ShowHuds(true);
        Input.MouseMode = _mouse;
        _host.Paused = false;
    }

    /// <summary>Returns true if the input was for the menu.</summary>
    public bool HandleInput(InputEvent e)
    {
        bool pause = e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }
            or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start };
        bool back = pause || e is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B };
        if (!IsOpen)
        {
            if (pause) Open("pause");
            return pause;
        }
        if (back) Back();
        return true;
    }

    private void Back()
    {
        if (_back.TryPop(out var previous)) previous();
        else if (!_onTitle) Close();
    }

    // ---------------------------------------------------------------- screens

    private void ShowTitle()
    {
        if (_options.Music != null) _host.Audio.PlayMusic(_options.Music);
        else _host.Audio.StopMusic();
        var t = _options.Texts;
        var items = new List<MenuItem> { Item(MenuItemKind.Start, t.Start, () => Leave(() => _host.StartGame(again: false))) };
        if (_options.SaveSlots > 0)
            items.Add(Item(MenuItemKind.Continue, t.Continue, () => Push(ShowTitle, () => ShowSlots(saving: false)), _host.Saves.List().Count > 0));
        items.Add(Item(MenuItemKind.Settings, t.Settings, () => Push(ShowTitle, ShowSettings)));
        items.Add(Item(MenuItemKind.Quit, t.Quit, () => _host.Root.GetTree().Quit()));
        Show(ShowTitle, MenuScreenKind.Title, _options.Title ?? (string)ProjectSettings.GetSetting("application/config/name"), items);
    }

    private void ShowPause()
    {
        var t = _options.Texts;
        var items = new List<MenuItem> { Item(MenuItemKind.Resume, t.Resume, Close) };
        if (_options.SaveSlots > 0)
        {
            items.Add(Item(MenuItemKind.Save, t.Save, () => Push(ShowPause, () => ShowSlots(saving: true))));
            items.Add(Item(MenuItemKind.Load, t.Load, () => Push(ShowPause, () => ShowSlots(saving: false)), _host.Saves.List().Count > 0));
        }
        items.Add(Item(MenuItemKind.Settings, t.Settings, () => Push(ShowPause, ShowSettings)));
        items.Add(Item(MenuItemKind.Restart, t.Restart, () => Push(ShowPause, () => Ask(t.AskLeave, () => Leave(() => _host.StartGame(again: true))))));
        items.Add(Item(MenuItemKind.ToTitle, t.ToTitle, () => Push(ShowPause, () => Ask(t.AskLeave, () =>
        {
            if (Try(t.LoadFailed, () => _host.StartGame(again: false))) Open("title");
        }))));
        Show(ShowPause, MenuScreenKind.Pause, t.Paused, items);
    }

    private void ShowSettings()
    {
        var t = _options.Texts;
        var settings = new List<GameSetting>
        {
            GameSetting.Slider(SettingNames.MasterVolume, t.MasterVolume, SettingNames.DefaultVolume),
            GameSetting.Slider(SettingNames.MusicVolume, t.MusicVolume, SettingNames.DefaultVolume),
            GameSetting.Slider(SettingNames.SoundVolume, t.SoundVolume, SettingNames.DefaultVolume),
            GameSetting.Toggle(SettingNames.Fullscreen, t.Fullscreen),
        };
        settings.AddRange(_options.Settings);
        var items = settings.Select(s => new MenuItem(MenuItemKind.Setting, s.Label, null)
        {
            Setting = s, InitialValue = _host.Settings.Get(s.Name, s.Default), OnText = t.On, OffText = t.Off,
            Store = v => Store(s.Name, v), Moved = PlayMove, Chosen = PlayChoose,
        }).ToList();
        items.Add(Item(MenuItemKind.Back, t.Back, Back));
        Show(ShowSettings, MenuScreenKind.Settings, t.Settings, items);
    }

    private void Store(string setting, float value)
    {
        _host.Settings.Set(setting, value);
        try
        {
            _host.Settings.Save();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _host.ReportError("Settings", ex); // still applies until the game is closed
        }
    }

    private void ShowSlots(bool saving)
    {
        var t = _options.Texts;
        var saves = _host.Saves.List().ToDictionary(s => s.Slot);
        var items = new List<MenuItem>();
        for (int i = 1; i <= _options.SaveSlots; i++)
        {
            var slot = i.ToString();
            var save = saves.GetValueOrDefault(slot);
            var what = save == null ? t.EmptySlot : save.Damaged ? t.DamagedSlot
                : $"{save.SavedAt.ToLocalTime().ToString(t.DateFormat)}   {save.Summary}".TrimEnd();
            items.Add(new MenuItem(MenuItemKind.Slot, $"{i}   {what}", () =>
            {
                if (!saving) Leave(() => _host.LoadGame(slot), t.LoadFailed);
                else if (save == null) SaveTo(slot);
                else Push(() => ShowSlots(saving), () => Ask(t.AskOverwrite, () =>
                {
                    _back.Pop();
                    SaveTo(slot);
                }));
            }, saving || save is { Damaged: false }) { Slot = i, Save = save, Moved = PlayMove, Chosen = PlayChoose });
        }
        items.Add(Item(MenuItemKind.Back, t.Back, Back));
        Show(() => ShowSlots(saving), saving ? MenuScreenKind.Save : MenuScreenKind.Load, saving ? t.Save : t.Load, items);
    }

    private void SaveTo(string slot)
    {
        if (Try(_options.Texts.SaveFailed, () => _host.SaveGame(slot))) ShowSlots(saving: true); // shows the new entry
    }

    private void Ask(string question, Action yes) => Show(() => Ask(question, yes), MenuScreenKind.Question, question,
        [Item(MenuItemKind.No, _options.Texts.No, Back), Item(MenuItemKind.Yes, _options.Texts.Yes, yes)]);

    private void Message(string text) =>
        Show(() => Message(text), MenuScreenKind.Message, text, [Item(MenuItemKind.Back, _options.Texts.Back, Back)]);

    /// <summary>Does something that replaces the running game, then shows it.</summary>
    private void Leave(Action start, string? failed = null)
    {
        if (_onTitle) _host.Audio.StopMusic(); // before the game starts its own
        if (Try(failed ?? _options.Texts.LoadFailed, start)) Close();
    }

    private bool Try(string failed, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportError("Menu", ex);
            if (_rebuild != null) _back.Push(_rebuild);
            Message(failed);
            return false;
        }
    }

    private void Push(Action current, Action next)
    {
        _back.Push(current);
        next();
    }

    // ---------------------------------------------------------------- showing

    private MenuItem Item(MenuItemKind kind, string text, Action choose, bool enabled = true) =>
        new(kind, text, choose, enabled) { Moved = PlayMove, Chosen = PlayChoose };

    private void PlayMove()
    {
        if (_options.MoveSound != null && !_quiet) _host.Audio.Play(_options.MoveSound);
    }

    private void PlayChoose()
    {
        if (_options.ChooseSound != null) _host.Audio.Play(_options.ChooseSound);
    }

    private void Show(Action again, MenuScreenKind kind, string heading, IReadOnlyList<MenuItem> items)
    {
        _root?.QueueFree();
        _rebuild = again;
        var window = _host.Root.GetViewport().GetVisibleRect().Size;
        _screen = new MenuScreen(kind, heading, _options, items, Mathf.Min(window.Y / 720, window.X / 1000), !_refreshing);

        var theme = new Theme { DefaultFontSize = _screen.Size(26) };
        if (_options.Font != null)
            theme.DefaultFont = ViewKit.Load<Font>("res://" + _options.Font);
        _root = _layer.Add(new Control { Theme = theme, MouseFilter = Control.MouseFilterEnum.Stop });
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var look = _root.Add(OwnLook(_screen) ?? StandardLook.Build(_screen));
        look.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Going up from the first item leads to the last one, and the other way round.
        var controls = Selectable();
        if (controls.Count > 1)
        {
            var (first, last) = (controls[0], controls[^1]);
            if (first.FocusNeighborTop.IsEmpty) first.FocusNeighborTop = first.GetPathTo(last);
            if (last.FocusNeighborBottom.IsEmpty) last.FocusNeighborBottom = last.GetPathTo(first);
        }
        Select(0);
    }

    /// <summary>The game's look. If it fails or leaves something out, the standard one keeps the menu usable.</summary>
    private Control? OwnLook(MenuScreen screen)
    {
        Control? look = null;
        try
        {
            look = _options.Look?.Invoke(screen);
            if (look == null) return null;
            var missing = screen.Items.Where(i => i.Enabled && (i.Control == null || (i.Control != look && !look.IsAncestorOf(i.Control)))).Select(i => $"'{i.Text}' ({i.Kind})").ToList();
            if (missing.Count == 0) return look;
            throw new InvalidOperationException($"The look of the {screen.Kind} screen has no control for {string.Join(", ", missing)}. Use MenuItem.Bind.");
        }
        catch (Exception ex)
        {
            _host.ReportError("Menu", ex);
            look?.Free();
            foreach (var item in screen.Items) item.Unbind();
            return null;
        }
    }

    /// <summary>For smart verify: reports items that the player could not see.</summary>
    public void CheckVisible()
    {
        if (_screen == null) return;
        var window = new Rect2(Vector2.Zero, _host.Root.GetViewport().GetVisibleRect().Size).Grow(1);
        foreach (var item in _screen.Items)
            if (item.Control is { } c && (!c.IsVisibleInTree() || !window.Encloses(c.GetGlobalRect())))
                _host.ReportError("Menu", new InvalidOperationException($"{_screen.Kind} screen: '{item.Text}' is hidden or outside the window ({c.GetGlobalRect()})."));
    }

    /// <summary>Builds the screen again for a new window size, with the same item selected.</summary>
    private void Refresh()
    {
        if (_rebuild == null) return;
        int selected = Selectable().FindIndex(c => c.HasFocus());
        _refreshing = true;
        _rebuild();
        _refreshing = false;
        if (selected >= 0) Select(selected);
    }

    private List<Control> Selectable() => _screen!.Items.Where(i => i.Enabled && i.Control != null).Select(i => i.Control!).ToList();

    private void Select(int index)
    {
        _quiet = true;
        Selectable().ElementAtOrDefault(index)?.GrabFocus();
        _quiet = false;
    }
}
