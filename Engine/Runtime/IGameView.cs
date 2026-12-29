using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime;

/// <summary>
/// The Godot-side presentation of one game. Reads state and draws it; turns input into commands. A view never
/// changes the state directly (rules live in the game's Core). A new instance is created whenever a game is started
/// or loaded, so it may keep whatever it needs in fields.
/// </summary>
public interface IGameView<TState> where TState : class
{
    /// <summary>Called once after the simulation is created, which may be in the middle of a game (a loaded save):
    /// show what the state says. Create nodes/UI by code under <paramref name="root"/> (no .tscn); they are removed
    /// with it. Subscribe here to <see cref="Simulation{TState}.BeforeTick"/> to snapshot "previous" values for
    /// interpolation, and to <see cref="Simulation{TState}.Events"/> for effects/sounds. <paramref name="runner"/>
    /// gives access to the module (JSON options), data files, sounds, settings, scenario and run options; keep it if
    /// needed later.</summary>
    void Build(Node root, Simulation<TState> sim, GameRunner<TState> runner);

    /// <summary>Called every frame after the simulation was advanced, but not while the game is paused. Draw
    /// <c>lerp(previous, current, alpha)</c>: <paramref name="alpha"/> is 0 right after a tick and approaches 1
    /// just before the next one; it is exactly 1 when nothing is stepping (show the current state).</summary>
    void Render(Simulation<TState> sim, double alpha);

    /// <summary>Called for unhandled input (not in harness mode, not while paused). Convert it to commands with
    /// <see cref="Simulation{TState}.Submit"/>; never mutate state. In turn mode the runner notices the queued
    /// command on the next frame and plays the resulting ticks back.</summary>
    void HandleInput(InputEvent e, Simulation<TState> sim);

    /// <summary>Return options to get a title screen, pause menu (Esc / Start), settings and saves. Null: none.</summary>
    MenuOptions? Menu => null;

    /// <summary>One line that describes the state in the list of saves, e.g. "Stage 2, 14 coins".</summary>
    string Summary(Simulation<TState> sim) => "";
}
