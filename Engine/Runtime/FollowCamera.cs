using Godot;
using SmartEngine.Core.Spatial3D;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>Third-person camera: follows softly, is turned by the player, and moves closer when a box is in the way.
/// See <see cref="ActionControls"/> for the input.</summary>
public sealed class FollowCamera
{
    private Vector3 _focus;
    private float _distance;

    /// <param name="target">Feet of whoever is followed.</param>
    public FollowCamera(Node root, Vector3 target, float distance = 7.4f, float height = 1.1f)
    {
        (Distance, Height, _distance) = (distance, height, distance);
        _focus = target + new Vector3(0, height, 0);
        Camera = root.Add(new Camera3D { Fov = 55, Near = 0.1f, Far = 260 }, "Camera");
        Camera.MakeCurrent();
    }

    public Camera3D Camera { get; }
    public float Distance { get; set; }

    /// <summary>The camera never comes closer than this, whatever is in the way.</summary>
    public float Closest { get; set; } = 2.5f;

    /// <summary>Height above the feet it looks at.</summary>
    public float Height { get; set; }

    /// <summary>Direction from the target to the camera on the ground, in radians.</summary>
    public float Yaw { get; set; }

    /// <summary>Angle looking down, in radians.</summary>
    public float Pitch { get; set; } = 0.38f;

    public void Turn(float yaw, float pitch)
    {
        Yaw = Mathf.Wrap(Yaw - yaw, -Mathf.Pi, Mathf.Pi);
        Pitch = Mathf.Clamp(Pitch + pitch, -0.15f, 1.25f);
    }

    /// <summary>Turns stick or key input (x right, y down) into a world direction (x, z).</summary>
    public System.Numerics.Vector2 ToWorld(Vector2 input) => LookInput.ToWorld(input, Yaw);

    /// <summary>Call every frame with the interpolated position of the feet.</summary>
    public void Update(Vector3 target, IReadOnlyList<IBox> obstacles, float seconds)
    {
        // Follow quickly on the ground plane and lazily in height, so jumps do not shake the picture.
        target += new Vector3(0, Height, 0);
        float side = 1 - Mathf.Exp(-12 * seconds), up = 1 - Mathf.Exp(-5 * seconds);
        _focus = new Vector3(Mathf.Lerp(_focus.X, target.X, side), Mathf.Lerp(_focus.Y, target.Y, up), Mathf.Lerp(_focus.Z, target.Z, side));

        var direction = new Vector3(0, Mathf.Sin(Pitch), Mathf.Cos(Pitch)).Rotated(Vector3.Up, Yaw);
        float free = Distance;
        foreach (var box in obstacles)
            if (Entry(_focus, direction, box.Min.ToGodot(), box.Max.ToGodot()) is { } hit) free = Mathf.Min(free, Mathf.Max(Closest, hit - 0.3f));
        // Come closer at once, go back slowly.
        _distance = free < _distance ? free : Mathf.Lerp(_distance, free, 1 - Mathf.Exp(-3 * seconds));
        Camera.LookAtFromPosition(_focus + direction * _distance, _focus);
    }

    /// <summary>Distance at which a ray enters a box, or null if it misses it or starts inside.</summary>
    private static float? Entry(Vector3 from, Vector3 direction, Vector3 min, Vector3 max)
    {
        float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
        for (int i = 0; i < 3; i++)
        {
            if (Mathf.IsZeroApprox(direction[i]))
            {
                if (from[i] < min[i] || from[i] > max[i]) return null;
                continue;
            }
            float a = (min[i] - from[i]) / direction[i], b = (max[i] - from[i]) / direction[i];
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            leave = Mathf.Min(leave, Mathf.Max(a, b));
        }
        return enter > 0 && enter <= leave ? enter : null;
    }
}
