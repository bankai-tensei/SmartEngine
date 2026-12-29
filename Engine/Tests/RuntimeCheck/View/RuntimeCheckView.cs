using System.Collections;
using Godot;
using RuntimeCheck.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Not a game: checks sound, the menu, water and screen effects of Engine/Runtime inside Godot. tools/verify.ps1 runs it.</summary>
public sealed class RuntimeCheckView : IGameView<RuntimeCheckState>
{
    private static Checker? _checker;

    public static int Built { get; private set; }

    public static Node Root { get; private set; } = null!;

    public static Func<MenuScreen, Control?>? Look { get; set; }

    public static bool Splash { get; set; }

    public MenuOptions Menu => new()
    {
        Title = "Check", Music = "sounds/tone.ogg", ChooseSound = "sounds/tone.wav", Texts = MenuTexts.English,
        Look = Look, EngineSplash = Splash, Settings = { GameSetting.Slider("speed", "Speed", 1, 0, 2), GameSetting.Toggle("invert", "Invert") },
    };

    public string Summary(Simulation<RuntimeCheckState> sim) => $"count {sim.State.Count}";

    public void Build(Node root, Simulation<RuntimeCheckState> sim, GameRunner<RuntimeCheckState> runner)
    {
        Built++;
        Root = root;
        root.AddHud().AddLabel("hud", Vector2.Zero);
        if (_checker != null) return;
        _checker = new Checker { Runner = runner, ProcessMode = Node.ProcessModeEnum.Always };
        root.GetTree().Root.CallDeferred(Node.MethodName.AddChild, _checker);
    }

    public void Render(Simulation<RuntimeCheckState> sim, double alpha) { }

    public void HandleInput(InputEvent e, Simulation<RuntimeCheckState> sim) => throw new InvalidOperationException("Input reached the paused game.");
}
