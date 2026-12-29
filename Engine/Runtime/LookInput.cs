using Godot;
using SmartEngine.Core;

namespace SmartEngine.Runtime.Internal;

/// <summary>What the controls of 3D games have in common: the sticks and keys for walking, and a mouse that belongs to the
/// game until the player presses Esc.</summary>
internal sealed class LookInput(SettingsStore settings)
{
    private bool _released;

    /// <summary>Call every frame.</summary>
    public void HoldPointer()
    {
        if (!_released && Input.MouseMode != Input.MouseModeEnum.Captured) Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    /// <summary>Esc gives the pointer back, a click takes it again. Returns true if the input was used for that.</summary>
    public bool ReleaseOrTake(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { Pressed: true } when _released:
                _released = false;
                return true;
            case InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }:
                _released = true;
                Input.MouseMode = Input.MouseModeEnum.Visible;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Pixels the mouse was moved while it belongs to the game.</summary>
    public static bool IsLook(InputEvent e, out Vector2 moved)
    {
        moved = e is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured ? motion.Relative : Vector2.Zero;
        return moved != Vector2.Zero;
    }

    /// <summary>A turn (right, down) as the player has set it.</summary>
    public Vector2 AsSet(Vector2 turn) =>
        turn * settings.Get(ActionControls.LookSpeed, 1) * new Vector2(1, settings.IsOn(ActionControls.InvertLook) ? -1 : 1);

    /// <summary>WASD, arrows or left stick as a direction in the world (x, z), length 0..1.</summary>
    /// <param name="yaw">Direction of the view.</param>
    public static System.Numerics.Vector2 Walk(float yaw)
    {
        var move = Stick(JoyAxis.LeftX, JoyAxis.LeftY);
        if (Down(Key.A, Key.Left)) move.X -= 1;
        if (Down(Key.D, Key.Right)) move.X += 1;
        if (Down(Key.W, Key.Up)) move.Y -= 1;
        if (Down(Key.S, Key.Down)) move.Y += 1;
        return ToWorld(move.LimitLength(), yaw);
    }

    /// <summary>Small changes are not worth a command, but stopping always is.</summary>
    public static bool Changed(System.Numerics.Vector2 now, System.Numerics.Vector2 sent, float least) =>
        (now - sent).Length() > least || (now == System.Numerics.Vector2.Zero && sent != now);

    /// <summary>Turns input (x right, y down) into a direction in the world (x, z).</summary>
    public static System.Numerics.Vector2 ToWorld(Vector2 input, float yaw)
    {
        var v = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, yaw);
        return new System.Numerics.Vector2(v.X, v.Z);
    }

    public static bool Down(params ReadOnlySpan<Key> keys)
    {
        foreach (var key in keys) if (Input.IsPhysicalKeyPressed(key)) return true;
        return false;
    }

    public static Vector2 Stick(JoyAxis x, JoyAxis y)
    {
        var v = new Vector2(Input.GetJoyAxis(0, x), Input.GetJoyAxis(0, y));
        return v.Length() < 0.2f ? Vector2.Zero : v.LimitLength();
    }
}
