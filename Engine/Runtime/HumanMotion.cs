using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>What somebody does until told otherwise. Walking and running go on top of <see cref="Stand"/>.</summary>
public enum HumanIdle
{
    Stand, CrossedArms,

    /// <summary>Holds something with both hands and looks at it.</summary>
    Hold,

    /// <summary>On a chair of the height of the knees, feet on the ground.</summary>
    Sit,
}

public enum HumanGesture { Talk, Nod, Shake, Bow, Point, Think, Surprise, Laugh, Cheer, Wave, Sad, Angry, Kneel, Pet, Throw }

/// <summary>Standing, walking, running, jumping, falling, gestures and looking at something, for a character that came without
/// animations. Computed, so the steps fit every speed and every length of leg.</summary>
public sealed class HumanMotion
{
    private readonly HumanRig _rig;
    private readonly Dictionary<Joint, Vector3> _pose = [];
    private float _stride, _time, _moving, _run, _air, _fall, _lean, _lastFacing;
    private bool _started;

    // Gestures lie on top of that. They are followed a little slowly, which also joins one to the next.
    private const float Follow = 11, Glance = 5;
    private static readonly Joint[] Joints = Enum.GetValues<Joint>();
    private readonly HumanGestures _gestures;
    private readonly Dictionary<Joint, Vector3> _goal = [], _more = [];
    private readonly Dictionary<HumanIdle, float> _idles = [];
    private readonly float[][] _hands = [new float[HandBones.Angles], new float[HandBones.Angles]];
    private HumanGesture? _act;
    private float _actTime, _lift, _yaw, _pitch;
    private int _side = 1;

    private readonly float[] _even;

    public HumanMotion(HumanRig rig) => (_rig, _gestures, _even) = (rig, new HumanGestures(rig), HumanRun.Even(rig));

    /// <summary>What the character does until told otherwise.</summary>
    public HumanIdle Idle { get; set; }

    /// <summary>The gesture that is being made, or null.</summary>
    public HumanGesture? Gesture => _act;

    /// <summary>The head moves a little, as people do when they speak.</summary>
    public bool Talking { get; set; }

    /// <summary>A place in the world to look at. Head, neck and chest turn; what lies behind the back is ignored.</summary>
    public Vector3? LookAt { get; set; }

    /// <summary>Makes a gesture once, in place of the one before. Returns how many seconds it takes.</summary>
    public float Play(HumanGesture gesture)
    {
        (_act, _actTime) = (gesture, 0);
        if (gesture == HumanGesture.Talk) _side = -_side; // not always the same hand
        return HumanGestures.LengthOf(gesture);
    }

    /// <param name="speed">Over the ground, in metres per second.</param>
    /// <param name="rising">Upward speed.</param>
    /// <param name="facing">Direction of the body in radians: leans into turns.</param>
    public void Update(float seconds, float speed, bool onGround, float rising, float facing)
    {
        bool first = !_started;
        float Towards(float from, float to, float rate) => first ? to : Mathf.Lerp(from, to, 1 - Mathf.Exp(-rate * seconds));
        _time += seconds;
        _moving = Towards(_moving, Mathf.Clamp(speed / 1.2f, 0, 1), 12);
        _run = Towards(_run, Mathf.SmoothStep(1.8f, 3.8f, speed), 8);
        _air = Towards(_air, onGround ? 0 : 1, 14);
        _fall = Towards(_fall, rising < -1 ? 1 : 0, 7);
        _lean = Towards(_lean, seconds > 0 ? Mathf.Clamp(Mathf.AngleDifference(_lastFacing, facing) / seconds * 0.05f * _moving, -0.22f, 0.22f) : 0, 7);
        (_lastFacing, _started) = (facing, true);
        // Two steps: a run covers more ground than the legs reach, because it flies in between.
        float cycle = _rig.LegLength * Mathf.Lerp(1.75f, HumanRun.Cycle, _run);
        _stride = Mathf.PosMod(_stride + (onGround ? speed : speed * 0.3f) * seconds / cycle, 1);

        float s = Mathf.Sin(_stride * Mathf.Tau), c = Mathf.Cos(_stride * Mathf.Tau), b = Mathf.Sin(_time * Mathf.Tau / 3.8f), sway = Mathf.Sin(_time * Mathf.Tau / 7.6f);
        float run = _run, m = _moving;
        var body = HumanRun.Body(_stride, _rig.LegLength);
        _pose.Clear();
        void Set(Joint joint, Vector3 stand, Vector3 walk, Vector3 sprint, Vector3 jump, Vector3 fall)
            => _pose[joint] = stand.Lerp(walk.Lerp(sprint, run), m).Lerp(jump.Lerp(fall, _fall), _air);

        Set(Joint.Hips, new(0, 0.05f, 0.015f * sway), new(-0.02f, 0.09f * s, 0.03f * c), body.Hips + new Vector3(0, 0, _lean), new(-0.05f, 0, 0), new(-0.02f, 0, 0));
        Set(Joint.Chest, new(-0.015f + 0.012f * b, -0.03f, -0.01f * sway), new(-0.03f, -0.18f * s, -0.03f * c), body.Chest, new(-0.08f, 0, 0), new(-0.12f, 0, 0));
        Set(Joint.Neck, new(-0.01f * b, 0, 0), new(0.02f, 0.05f * s, 0), body.Neck, new(0.08f, 0, 0), new(0, 0, 0));
        Set(Joint.Head, new(-0.02f + 0.012f * b, -0.02f + 0.05f * sway, 0.02f), new(0.02f, 0.04f * s, 0), body.Head + new Vector3(0, 0, -_lean * 0.6f), new(0.06f, 0, 0), new(-0.10f, 0, 0));
        foreach (var (side, arm, elbow, hand, leg, knee, foot) in new[]
        {
            (-1, Joint.LeftArm, Joint.LeftElbow, Joint.LeftHand, Joint.LeftLeg, Joint.LeftKnee, Joint.LeftFoot),
            (1, Joint.RightArm, Joint.RightElbow, Joint.RightHand, Joint.RightLeg, Joint.RightKnee, Joint.RightFoot),
        })
        {
            float f = -side * s, g = -side * c; // left leg first; f = how far this leg is forward, g > 0 while it swings forward
            float swing = MathF.Max(0, g);
            var limbs = HumanRun.Side(_stride, side);
            Set(arm, new(0.02f + 0.012f * b, 0, side * (0.06f + 0.008f * b)), new(-0.42f * f, 0, side * 0.07f), limbs.Arm, new(side > 0 ? -0.35f : 0.65f, 0, side * 0.50f), new(0.15f, 0, side * 1.0f));
            Set(elbow, new(0.16f, 0, -side * 0.04f), new(0.30f - 0.16f * f, 0, 0), limbs.Elbow, new(0.75f, 0, 0), new(0.45f, 0, 0));
            Set(hand, new(0.05f, 0, 0), new(0.05f, 0, 0), limbs.Hand, new(0, 0, side * 0.1f), new(0, 0, side * 0.25f));
            Set(leg, new(0.02f, -side * 0.05f, side * 0.015f), new(0.05f + 0.42f * f + 0.10f * swing, 0, 0), limbs.Leg, new(side > 0 ? 0.95f : -0.05f, 0, 0), new(side > 0 ? 0.55f : 0.12f, 0, side * 0.04f));
            Set(knee, new(-0.05f, 0, 0), new(-0.10f - 0.85f * MathF.Pow(swing, 1.4f), 0, 0), limbs.Knee, new(side > 0 ? -1.30f : -0.50f, 0, 0), new(side > 0 ? -0.95f : -0.35f, 0, 0));
            Set(foot, new(0.03f, 0, 0), new(0.05f + 0.16f * f - 0.20f * MathF.Max(0, -f), 0, 0), limbs.Foot, new(-0.45f, 0, 0), new(-0.40f, 0, 0));
        }
        float at = _stride * _even.Length, flight = (body.Lift + Mathf.Lerp(_even[(int)at % _even.Length], _even[((int)at + 1) % _even.Length], at % 1)) * run * m;
        Gestures(seconds, first);
        _rig.Pose(_pose, flight * (1 - _air) + _lift);
    }

    /// <summary>Changes the pose by idle, gesture, speaking and looking.</summary>
    private void Gestures(float seconds, bool first)
    {
        float Towards(float from, float to, float rate) => first ? to : Mathf.Lerp(from, to, 1 - Mathf.Exp(-rate * seconds));
        _goal.Clear();
        foreach (var (joint, angle) in _pose) _goal[joint] = angle;
        _gestures.Begin(_goal);
        _gestures.Hand(0, 0.86f * _run * _moving, HandShape.Fist); // loose
        foreach (var idle in new[] { HumanIdle.CrossedArms, HumanIdle.Hold, HumanIdle.Sit })
        {
            float share = _idles[idle] = Towards(_idles.GetValueOrDefault(idle), Idle == idle ? 1 : 0, 6);
            if (share > 0.001f) _gestures.Rest(idle, share);
        }
        float look = 1, lift = 0;
        if (_act is { } act)
        {
            _actTime += seconds;
            float all = HumanGestures.LengthOf(act);
            if (_actTime < all) (look, lift) = _gestures.Act(act, _actTime, all, _side);
            else _act = null;
        }
        if (Talking && _moving < 0.5f)
            _gestures.Add(Joint.Head, new Vector3(0.030f * Mathf.Sin(_time * 5.3f) + 0.018f * Mathf.Sin(_time * 8.9f), 0.03f * Mathf.Sin(_time * 1.9f), 0.025f * Mathf.Sin(_time * 2.7f)));

        // The head does the looking; the neck and the chest help.
        var way = Way();
        (_yaw, _pitch) = (Towards(_yaw, Mathf.Clamp(way.X, -1.05f, 1.05f) * look, Glance), Towards(_pitch, Mathf.Clamp(way.Y, -0.45f, 0.5f) * look, Glance));
        foreach (var (joint, part) in new[] { (Joint.Chest, 0.14f), (Joint.Neck, 0.32f), (Joint.Head, 0.54f) }) _gestures.Add(joint, new Vector3(_pitch * part, _yaw * part, 0));

        foreach (var joint in Joints)
        {
            var below = _pose.GetValueOrDefault(joint);
            var more = _goal.GetValueOrDefault(joint) - below;
            bool arm = joint is >= Joint.LeftArm and < Joint.LeftLeg;
            _more[joint] = first ? more : _more[joint].Lerp(more, 1 - Mathf.Exp(-(arm && _act == HumanGesture.Surprise ? 20 : Follow) * seconds));
            _pose[joint] = below + _more[joint];
        }
        _lift = Towards(_lift, lift, 20);
        if (!_rig.HasFingers) return;
        // The fingers never move all at once: the little finger is the last.
        for (int hand = 0; hand < 2; hand++)
            for (int n = 0; n < HandBones.Angles; n++)
            {
                int finger = n < 5 ? 0 : (n - 2) / 3;
                float alive = finger == 0 ? 0 : 0.035f * Mathf.Sin(_time * 0.9f - finger * 0.8f + hand * 2.1f);
                _hands[hand][n] = Towards(_hands[hand][n], _gestures.Hands[hand][n] + alive, 13 - 1.2f * finger);
            }
        _rig.Hands(_hands[0], _hands[1]);
    }

    /// <summary>Angles to the left and up to what it looks at.</summary>
    private Vector2 Way()
    {
        if (LookAt is not { } target || !_rig.Skeleton.IsInsideTree()) return Vector2.Zero;
        var way = _rig.FromWorld * target - _rig.Face;
        float yaw = Mathf.Atan2(-way.X, -way.Z);
        return Mathf.Abs(yaw) > 2.2f || way.Length() < 0.3f ? Vector2.Zero : new Vector2(yaw, Mathf.Atan2(way.Y, new Vector2(way.X, way.Z).Length()));
    }
}
