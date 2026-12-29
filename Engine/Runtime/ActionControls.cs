using Godot;
using SmartEngine.Core;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>
/// Keys, mouse and gamepad of a third-person action game: WASD / arrows / left stick move, Space / A jumps, mouse /
/// right stick turns the camera. Reports only changes, so that the game sends few commands.
/// </summary>
public sealed class ActionControls
{
    /// <summary>Settings to offer in <see cref="MenuOptions.Settings"/>: how fast the camera turns, and upside down.</summary>
    public const string LookSpeed = "lookSpeed", InvertLook = "invertLook";

    private readonly FollowCamera _camera;
    private readonly LookInput _input;
    private readonly Action<System.Numerics.Vector2> _move;
    private readonly Action<bool> _jump;
    private System.Numerics.Vector2 _sentMove;
    private bool _sentJump;

    /// <param name="move">Called with the new world direction (x, z), length 0..1.</param>
    /// <param name="jump">Called when the button is pressed or released.</param>
    public ActionControls(FollowCamera camera, SettingsStore settings, Action<System.Numerics.Vector2> move, Action<bool> jump)
    {
        (_camera, _input, _move, _jump) = (camera, new LookInput(settings), move, jump);
    }

    /// <summary>Call every frame, but not in harness mode. Takes the mouse pointer for the camera.</summary>
    public void Update(float seconds)
    {
        _input.HoldPointer();
        Turn(LookInput.Stick(JoyAxis.RightX, JoyAxis.RightY) * new Vector2(2.8f, 1.8f) * seconds);

        var move = LookInput.Walk(_camera.Yaw);
        if (LookInput.Changed(move, _sentMove, 0.03f)) _move(_sentMove = move);

        bool jump = LookInput.Down(Key.Space) || Input.IsJoyButtonPressed(0, JoyButton.A);
        if (jump != _sentJump) _jump(_sentJump = jump);
    }

    /// <summary>Call from the view's HandleInput. Esc gives the pointer back in games without a pause menu.</summary>
    public void HandleInput(InputEvent e)
    {
        if (LookInput.IsLook(e, out var moved)) Turn(moved * new Vector2(0.0035f, 0.0028f));
        else _input.ReleaseOrTake(e);
    }

    private void Turn(Vector2 turn)
    {
        turn = _input.AsSet(turn);
        _camera.Turn(turn.X, turn.Y);
    }
}
