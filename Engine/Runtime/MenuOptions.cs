using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime;

/// <summary>Looks and contents of the built-in screens. Everything has a default.</summary>
public sealed class MenuOptions
{
    /// <summary>Default: the title in game.json.</summary>
    public string? Title { get; set; }

    public string? Subtitle { get; set; }

    /// <summary>How to play, shown at the bottom of the title and pause screens.</summary>
    public string? Help { get; set; }

    /// <summary>Colour of the selected item.</summary>
    public Color Accent { get; set; } = new(1, 0.8f, 0.3f);

    /// <summary>Colour laid over the game behind the screens. The standard look writes in white on a dark one and in a
    /// dark colour on a bright one.</summary>
    public Color Shade { get; set; } = new(0.03f, 0.05f, 0.11f);

    /// <summary>Font file below assets/. Default: Godot's font, with the system's fonts for Japanese.</summary>
    public string? Font { get; set; }

    /// <summary>Shows the logo of SmartEngine before the title screen when the game is started (<see cref="Runtime.EngineSplash"/>).</summary>
    public bool EngineSplash { get; set; }

    /// <summary>Music of the title screen, below assets/.</summary>
    public string? Music { get; set; }

    /// <summary>Sounds for moving to another item and for choosing it, below assets/.</summary>
    public string? MoveSound { get; set; }

    public string? ChooseSound { get; set; }

    /// <summary>0: the game cannot be saved.</summary>
    public int SaveSlots { get; set; } = 3;

    /// <summary>The game's own settings, listed after volume and full screen. Read them with
    /// <c>runner.Settings.Get(name, default)</c>.</summary>
    public List<GameSetting> Settings { get; } = [];

    /// <summary>Makes the game's own look for a screen: a control that fills the window, with a control for each of
    /// <see cref="MenuScreen.Items"/>. Return null to keep the standard look for that screen. What the screens do stays
    /// the engine's business. An entrance may take up to 0.9 seconds, or it is cut off in the pictures of smart verify.</summary>
    public Func<MenuScreen, Control?>? Look { get; set; }

    /// <summary>Default: Japanese on a Japanese computer, otherwise English.</summary>
    public MenuTexts Texts { get; set; } = MenuTexts.ForLanguage(OS.GetLocaleLanguage());
}
