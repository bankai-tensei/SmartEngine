using System.Numerics;
using System.Text.Json.Serialization;

namespace SmartEngine.Core.Spatial3D;

// Units are metres and seconds, Y is up and -Z is "forward", as in Godot.

/// <summary>Something solid: a box along the axes. Stand on it, bump into it, hide the camera behind it.</summary>
public interface IBox
{
    Vector3 Min { get; }
    Vector3 Max { get; }
}

/// <summary>Uneven ground: hills, slopes, stairs without edges. The view can draw the same function.</summary>
public interface ITerrain
{
    float Height(float x, float z);
}

/// <summary>How a character moves. The defaults give a quick, forgiving platformer hero.</summary>
public sealed record CharacterTuning
{
    /// <summary>Half the width of the collision box.</summary>
    public float Radius { get; init; } = 0.35f;
    public float Height { get; init; } = 1.4f;

    public float RunSpeed { get; init; } = 6.5f;
    public float GroundAcceleration { get; init; } = 60;
    public float AirAcceleration { get; init; } = 28;

    /// <summary>Radians per second.</summary>
    public float TurnRate { get; init; } = 14;

    public float JumpSpeed { get; init; } = 11;

    /// <summary>Upward speed left when the button is released early.</summary>
    public float JumpCutSpeed { get; init; } = 4.5f;

    public float RiseGravity { get; init; } = 28;
    public float FallGravity { get; init; } = 42;
    public float MaxFallSpeed { get; init; } = 24;

    /// <summary>Ledges up to this height are walked up and down without a jump. 0: every edge stops the character.</summary>
    public float StepHeight { get; init; }

    /// <summary>Steepest terrain that can be walked up, in degrees.</summary>
    public float MaxSlope { get; init; } = 45;

    /// <summary>Ticks in which a jump still works after walking off an edge.</summary>
    public int CoyoteTicks { get; init; } = 6;

    /// <summary>Ticks for which a jump pressed too early is remembered.</summary>
    public int JumpBufferTicks { get; init; } = 8;
}

/// <summary>State of a running and jumping character. Put it into the game state, or derive the game's own player
/// from it. Moved by <see cref="CharacterMotor"/>.</summary>
public class CharacterBody
{
    /// <summary>Centre of the feet.</summary>
    public Vector3 Position { get; set; }

    public Vector3 Velocity { get; set; }

    /// <summary>Direction the body faces, radians around Y; 0 looks along -Z.</summary>
    public float Facing { get; set; }

    /// <summary>Wanted movement on the ground plane (x, z), length 0..1.</summary>
    public Vector2 MoveInput { get; set; }

    public bool JumpHeld { get; set; }

    /// <summary>Value of <see cref="Ground"/> while standing on an <see cref="ITerrain"/>.</summary>
    public const int Terrain = int.MaxValue;

    /// <summary>Index of the box stood on, <see cref="Terrain"/>, or -1 in the air.</summary>
    public int Ground { get; set; } = -1;

    /// <summary>Ticks left in which a jump still works after walking off an edge.</summary>
    public int CoyoteTicks { get; set; }

    /// <summary>Ticks left in which a jump pressed too early is still remembered.</summary>
    public int JumpBufferTicks { get; set; }

    /// <summary>True while rising from a jump that releasing the button may still cut short.</summary>
    public bool JumpCanBeCut { get; set; }

    [JsonIgnore] public bool OnGround => Ground >= 0;
}

/// <summary>What happened to a character in one tick, for the game's own events.</summary>
/// <param name="Jumped">Left the ground by jumping.</param>
/// <param name="Landed">Touched the ground after being in the air.</param>
/// <param name="LandingSpeed">Falling speed at that moment.</param>
public readonly record struct CharacterStep(bool Jumped, bool Landed, float LandingSpeed);

/// <summary>Moves a <see cref="CharacterBody"/> among boxes. Pure computation: the same input gives the same result in
/// tests, in the game and in replays.</summary>
public static class CharacterMotor
{
    /// <summary>For the rules' move command. Longer than 1 is shortened to 1; invalid numbers are ignored.</summary>
    public static void SetMove(CharacterBody body, Vector2 direction)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y)) return;
        body.MoveInput = direction.LengthSquared() > 1 ? Vector2.Normalize(direction) : direction;
    }

    /// <summary>For the rules' jump command: the button was pressed or released. Holding it jumps higher.</summary>
    public static void SetJump(CharacterBody body, bool held, CharacterTuning tuning)
    {
        if (held && !body.JumpHeld) body.JumpBufferTicks = tuning.JumpBufferTicks;
        body.JumpHeld = held;
    }

    /// <summary>One tick of running, jumping and falling.</summary>
    /// <param name="controlled">False: the input is ignored (stunned, level finished).</param>
    /// <param name="sliding">True: no braking either, so a knockback carries on.</param>
    /// <param name="terrain">Ground below the boxes, if there is any.</param>
    public static CharacterStep Step(CharacterBody body, IReadOnlyList<IBox> boxes, CharacterTuning tuning, float seconds,
        bool controlled = true, bool sliding = false, ITerrain? terrain = null)
    {
        // Running: approach the wanted velocity.
        var wish = controlled ? body.MoveInput : Vector2.Zero;
        var flat = new Vector2(body.Velocity.X, body.Velocity.Z);
        if (!sliding)
        {
            var change = wish * tuning.RunSpeed - flat;
            float max = (body.OnGround ? tuning.GroundAcceleration : tuning.AirAcceleration) * seconds;
            flat += change.Length() <= max ? change : Vector2.Normalize(change) * max;
        }
        if (wish.LengthSquared() > 0.01f) body.Facing = TurnTowards(body.Facing, MathF.Atan2(-wish.X, -wish.Y), tuning.TurnRate * seconds);

        // Jumping.
        bool jumped = false;
        float vy = body.Velocity.Y;
        body.CoyoteTicks = body.OnGround ? tuning.CoyoteTicks : Math.Max(0, body.CoyoteTicks - 1);
        if (controlled && body.JumpBufferTicks > 0 && body.CoyoteTicks > 0)
        {
            vy = tuning.JumpSpeed;
            body.JumpBufferTicks = body.CoyoteTicks = 0;
            body.JumpCanBeCut = true;
            body.Ground = -1;
            jumped = true;
        }
        if (body.JumpBufferTicks > 0) body.JumpBufferTicks--;
        if (vy <= 0) body.JumpCanBeCut = false;
        if (body.JumpCanBeCut && !body.JumpHeld)
        {
            vy = MathF.Min(vy, tuning.JumpCutSpeed);
            body.JumpCanBeCut = false;
        }
        vy = MathF.Max(vy - (vy > 0 ? tuning.RiseGravity : tuning.FallGravity) * seconds, -tuning.MaxFallSpeed);

        // Moving, one axis at a time so the character slides along walls.
        if (Walk(body, boxes, tuning, 0, flat.X * seconds, terrain)) flat.X = 0;
        if (Walk(body, boxes, tuning, 2, flat.Y * seconds, terrain)) flat.Y = 0;
        bool wasInAir = !body.OnGround, landed = false;
        float fallSpeed = -vy;
        body.Ground = -1;
        if (MoveAxis(body, boxes, tuning, 1, vy * seconds, out int hit))
        {
            if (vy <= 0)
            {
                body.Ground = hit;
                landed = wasInAir;
            }
            vy = 0;
        }
        if (!body.OnGround && !wasInAir && !jumped && vy <= 0) StepDown(body, boxes, tuning, terrain, ref vy);
        if (terrain != null && vy <= 0 && terrain.Height(body.Position.X, body.Position.Z) is var height && body.Position.Y <= height)
        {
            body.Position = body.Position with { Y = height };
            body.Ground = CharacterBody.Terrain;
            landed = wasInAir;
            vy = 0;
        }
        body.Velocity = new Vector3(flat.X, vy, flat.Y);
        return new CharacterStep(jumped, landed, landed ? fallSpeed : 0);
    }

    /// <summary>Call right after box <paramref name="index"/> moved by <paramref name="delta"/> (lifts, moving
    /// platforms): carries whoever stands on it and pushes whoever is in its way.</summary>
    public static void BoxMoved(CharacterBody body, IReadOnlyList<IBox> boxes, int index, Vector3 delta, CharacterTuning tuning)
    {
        if (body.Ground == index)
        {
            MoveAxis(body, boxes, tuning, 0, delta.X, out _);
            MoveAxis(body, boxes, tuning, 2, delta.Z, out _);
            body.Position = body.Position with { Y = boxes[index].Max.Y };
        }
        else
        {
            PushOut(body, boxes[index], tuning);
        }
    }

    /// <summary>Turns an angle towards another one, the short way round, by at most <paramref name="max"/>.</summary>
    public static float TurnTowards(float from, float to, float max)
    {
        float difference = MathF.IEEERemainder(to - from, MathF.Tau);
        return MathF.IEEERemainder(from + Math.Clamp(difference, -max, max), MathF.Tau);
    }

    /// <summary>Moves the character out of a box that moved into it.</summary>
    private static void PushOut(CharacterBody body, IBox box, CharacterTuning tuning)
    {
        float r = tuning.Radius;
        Vector3 pos = body.Position, lo = box.Min, hi = box.Max;
        float left = pos.X + r - lo.X, right = hi.X - (pos.X - r);
        float back = pos.Z + r - lo.Z, front = hi.Z - (pos.Z - r);
        float up = hi.Y - pos.Y, down = pos.Y + tuning.Height - lo.Y;
        if (left <= 0 || right <= 0 || back <= 0 || front <= 0 || up <= 0 || down <= 0) return;
        float side = MathF.Min(MathF.Min(left, right), MathF.Min(back, front));
        if (up < 0.4f || up <= side) pos.Y = hi.Y;
        else if (side == left) pos.X = lo.X - r;
        else if (side == right) pos.X = hi.X + r;
        else if (side == back) pos.Z = lo.Z - r;
        else pos.Z = hi.Z + r;
        body.Position = pos;
    }

    /// <summary>Moves along the ground, up ledges that are low enough. Returns true if something stopped it.</summary>
    private static bool Walk(CharacterBody body, IReadOnlyList<IBox> boxes, CharacterTuning tuning, int axis, float distance, ITerrain? terrain)
    {
        if (distance == 0) return false;
        var start = body.Position;
        if (terrain != null)
        {
            var next = start;
            next[axis] += distance;
            float rise = terrain.Height(next.X, next.Z) - start.Y;
            if (rise > MathF.Abs(distance) * MathF.Tan(tuning.MaxSlope * MathF.PI / 180) + 0.01f) return true;
        }
        if (!MoveAxis(body, boxes, tuning, axis, distance, out _)) return false;
        if (tuning.StepHeight <= 0 || !body.OnGround) return true;

        // Something is in the way: try the same from higher up, then come down onto it.
        var stopped = body.Position;
        MoveAxis(body, boxes, tuning, 1, tuning.StepHeight, out _);
        float raised = body.Position.Y - stopped.Y;
        bool blocked = MoveAxis(body, boxes, tuning, axis, start[axis] + distance - stopped[axis], out _);
        if (MathF.Abs(body.Position[axis] - stopped[axis]) < 1e-4f)
        {
            body.Position = stopped;
            return true;
        }
        MoveAxis(body, boxes, tuning, 1, -raised, out _);
        return blocked;
    }

    /// <summary>Keeps the feet on the ground when walking down stairs and slopes, instead of falling off every edge.</summary>
    private static void StepDown(CharacterBody body, IReadOnlyList<IBox> boxes, CharacterTuning tuning, ITerrain? terrain, ref float vy)
    {
        if (tuning.StepHeight <= 0) return;
        var before = body.Position;
        bool found = MoveAxis(body, boxes, tuning, 1, -tuning.StepHeight, out int hit);
        if (terrain != null && terrain.Height(before.X, before.Z) is var height && height >= body.Position.Y && height > before.Y - tuning.StepHeight)
        {
            body.Position = before with { Y = height };
            (found, hit) = (true, CharacterBody.Terrain);
        }
        if (!found)
        {
            body.Position = before;
            return;
        }
        body.Ground = hit;
        vy = 0;
    }

    /// <summary>Moves along one axis until something is touched; returns true if a box stopped it.</summary>
    private static bool MoveAxis(CharacterBody body, IReadOnlyList<IBox> boxes, CharacterTuning tuning, int axis, float distance, out int hit)
    {
        const float slack = 1e-3f; // boxes that merely touch do not overlap
        hit = -1;
        if (distance == 0) return false;
        var pos = body.Position;
        var min = pos - new Vector3(tuning.Radius, 0, tuning.Radius);
        var max = pos + new Vector3(tuning.Radius, tuning.Height, tuning.Radius);
        int b = (axis + 1) % 3, c = (axis + 2) % 3;
        for (int i = 0; i < boxes.Count; i++)
        {
            Vector3 lo = boxes[i].Min, hi = boxes[i].Max;
            if (max[b] <= lo[b] + slack || min[b] >= hi[b] - slack || max[c] <= lo[c] + slack || min[c] >= hi[c] - slack) continue;
            float gap = distance > 0 ? lo[axis] - max[axis] : hi[axis] - min[axis];
            // Ignore boxes behind the character; stop at the nearest one ahead.
            if (distance > 0 ? gap >= -slack && gap < distance : gap <= slack && gap > distance)
            {
                distance = gap;
                hit = i;
            }
        }
        pos[axis] += distance;
        body.Position = pos;
        return hit >= 0;
    }
}
