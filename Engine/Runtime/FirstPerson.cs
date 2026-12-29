using Godot;
using SmartEngine.Core;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>
/// Camera and controls of a first-person game: WASD / left stick walk, Shift runs, mouse / right stick looks, E / A
/// uses what is looked at. Where the player looks is sent as a command as well: what can be used depends on it, and
/// recorded scenarios then show the same picture.
/// </summary>
public sealed class FirstPerson
{
    public const string LookSpeed = ActionControls.LookSpeed, InvertLook = ActionControls.InvertLook, HeadBob = "headBob";
    private const float Steepest = 1.45f;

    private readonly SettingsStore _settings;
    private readonly LookInput _input;
    private float _height;
    private bool _started;
    private Vector3 _feet;
    private System.Numerics.Vector2 _sentMove;
    private bool _sentRun;

    // Several mouse events can arrive before the next tick takes the first one over.
    private float _turnedYaw, _turnedPitch, _fromYaw = float.NaN, _fromPitch;

    /// <param name="eyes">Height of the eyes above the feet.</param>
    public FirstPerson(Node root, SettingsStore settings, float eyes = 1.58f, float fov = 62)
    {
        (_settings, _input, Eyes) = (settings, new LookInput(settings), eyes);
        Camera = root.Add(new Camera3D { Fov = fov, Near = 0.06f, Far = 9000 }, "Eyes");
        Camera.MakeCurrent();
    }

    public Camera3D Camera { get; }
    public float Eyes { get; set; }

    /// <summary>Called with the new world direction (x, z), length 0..1, and whether the run key is held.</summary>
    public Action<System.Numerics.Vector2, bool>? Move { get; set; }

    /// <summary>Called with the new yaw (0 = towards -Z, positive = to the left) and pitch (positive = up), in radians.</summary>
    public Action<float, float>? Look { get; set; }

    public Action? Use { get; set; }

    /// <summary>Metres walked on the ground, e.g. for the sound of steps.</summary>
    public float Walked { get; private set; }

    /// <summary>Call every frame with the interpolated position of the feet and the direction in the state.</summary>
    public void Update(Vector3 feet, float yaw, float pitch, bool onGround, float seconds)
    {
        if (!_started)
        {
            (_started, _feet, _height) = (true, feet, feet.Y);
        }
        var way = feet - _feet;
        _feet = feet;
        if (onGround) Walked += new Vector2(way.X, way.Z).Length();
        // Steps and kerbs are taken softly, falls at once.
        _height = Mathf.Abs(feet.Y - _height) > 0.6f ? feet.Y : Mathf.Lerp(_height, feet.Y, 1 - Mathf.Exp(-14 * seconds));
        float bob = _settings.IsOn(HeadBob, true) ? 1 : 0;
        Camera.Position = new Vector3(feet.X, _height + Eyes + Mathf.Sin(Walked * 4.2f) * 0.018f * bob, feet.Z);
        Camera.Rotation = new Vector3(pitch, yaw, Mathf.Sin(Walked * 2.1f) * 0.0022f * bob);
    }

    /// <summary>Call every frame, but not in harness mode, with the direction in the state. Takes the mouse pointer.</summary>
    public void ReadInput(float yaw, float pitch, float seconds)
    {
        _input.HoldPointer();
        var look = LookInput.Stick(JoyAxis.RightX, JoyAxis.RightY);
        if (look != Vector2.Zero) Turn(yaw, pitch, look * new Vector2(2.4f, 1.7f) * seconds);

        var move = LookInput.Walk(yaw);
        bool run = LookInput.Down(Key.Shift) || Input.IsJoyButtonPressed(0, JoyButton.LeftStick);
        if (!LookInput.Changed(move, _sentMove, 0.02f) && run == _sentRun) return;
        (_sentMove, _sentRun) = (move, run);
        Move?.Invoke(move, run);
    }

    /// <summary>Call from the view's HandleInput with the direction in the state.</summary>
    public void HandleInput(InputEvent e, float yaw, float pitch)
    {
        if (LookInput.IsLook(e, out var moved)) Turn(yaw, pitch, moved * 0.0022f);
        else if (!_input.ReleaseOrTake(e) && e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
            or InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E }
            or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.A }) Use?.Invoke();
    }

    private void Turn(float yaw, float pitch, Vector2 turn)
    {
        if (yaw != _fromYaw || pitch != _fromPitch) (_fromYaw, _fromPitch, _turnedYaw, _turnedPitch) = (yaw, pitch, yaw, pitch);
        turn = _input.AsSet(turn);
        _turnedYaw = Mathf.Wrap(_turnedYaw - turn.X, -Mathf.Pi, Mathf.Pi);
        _turnedPitch = Mathf.Clamp(_turnedPitch - turn.Y, -Steepest, Steepest);
        Look?.Invoke(_turnedYaw, _turnedPitch);
    }
}
