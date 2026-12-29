using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// The upper layer of <see cref="HumanMotion"/>: what somebody does with the body while standing or walking. It changes the
/// angles of the pose below and picks the shapes of the hands. Angles as in <see cref="HumanRig.Pose"/>: x + = the limb swings
/// forward (a head: looks up), y + = turns to the left, z = to the side.
/// </summary>
internal sealed class HumanGestures(HumanRig rig)
{
    private readonly record struct Arm((float Forward, float Inward, float Outward) Shoulder, (float Bend, float Inward) Elbow, float Palm = 0, float Wrist = 0);

    private Dictionary<Joint, Vector3> _pose = [];
    private readonly float[][] _hands = [new float[HandBones.Angles], new float[HandBones.Angles]];

    // The right arm when the hand comes to the chin, and before the mouth: found for the arms and the face of this person.
    private Arm? _chin, _mouth;

    /// <summary>Left and right.</summary>
    public float[][] Hands => _hands;

    public static float LengthOf(HumanGesture gesture) => gesture switch
    {
        HumanGesture.Nod => 1.1f, HumanGesture.Shake or HumanGesture.Surprise => 1.5f, HumanGesture.Bow or HumanGesture.Laugh => 2.0f,
        HumanGesture.Cheer => 1.9f, HumanGesture.Throw => 1.0f, HumanGesture.Think => 3.0f, HumanGesture.Talk => 2.4f,
        HumanGesture.Pet => 3.4f, HumanGesture.Kneel => 3.6f, _ => 2.2f,
    };

    /// <summary>Starts a frame: everything below changes this pose.</summary>
    public void Begin(Dictionary<Joint, Vector3> pose)
    {
        _pose = pose;
        Hand(0, 1, HandShape.Rest);
    }

    private void Set(Joint joint, Vector3 to, float share) => _pose[joint] = _pose.GetValueOrDefault(joint).Lerp(to, share);

    public void Add(Joint joint, Vector3 more) => _pose[joint] = _pose.GetValueOrDefault(joint) + more;

    /// <summary>The shape of one hand (side: -1 = left) or, with 0, of both.</summary>
    public void Hand(int side, float share, HandShape shape)
    {
        var to = HandBones.AnglesOf(shape, rig.OwnHands);
        for (int hand = 0; hand < 2; hand++)
            if (side == 0 || side < 0 == (hand == 0))
                for (int n = 0; n < to.Length; n++) _hands[hand][n] = Mathf.Lerp(_hands[hand][n], to[n], share);
    }

    /// <summary>One arm. side: -1 = left. Inward turns the limb towards the other side, Outward away from the body, Palm + turns the palm up.</summary>
    private void Move(int side, float share, Arm arm)
    {
        Set(side < 0 ? Joint.LeftArm : Joint.RightArm, new Vector3(arm.Shoulder.Forward, side * arm.Shoulder.Inward, side * arm.Shoulder.Outward), share);
        Set(side < 0 ? Joint.LeftElbow : Joint.RightElbow, new Vector3(arm.Elbow.Bend, side * arm.Elbow.Inward, 0), share);
        Set(side < 0 ? Joint.LeftHand : Joint.RightHand, new Vector3(arm.Wrist, -side * arm.Palm, 0), share);
    }

    private void Both(float share, Arm arm)
    {
        Move(-1, share, arm);
        Move(1, share, arm);
    }

    /// <summary>Turns shoulder and elbow as little as possible until the wrist is at the goal.</summary>
    private Arm Reach(Vector3 arm, Vector3 elbow, Vector3 goal)
    {
        float[] first = [arm.X, arm.Y, elbow.X, elbow.Y], now = [.. first];
        float Cost(float[] a) => rig.Wrist(new Vector3(a[0], a[1], 0), new Vector3(a[2], a[3], 0)).DistanceSquaredTo(goal) + 0.0006f * a.Zip(first, (x, y) => (x - y) * (x - y)).Sum();
        float best = Cost(now);
        for (float step = 0.16f; step > 0.004f; step *= 0.6f)
            for (int round = 0; round < 6; round++)
                for (int i = 0; i < 8; i++)
                {
                    float before = now[i / 2];
                    now[i / 2] = Mathf.Clamp(before + (i % 2 == 0 ? step : -step), -0.3f, 2.62f);
                    if (Cost(now) is var cost && cost < best) best = cost;
                    else now[i / 2] = before;
                }
        return new Arm((now[0], now[1], 0), (now[2], now[3]));
    }

    public void Rest(HumanIdle idle, float share)
    {
        switch (idle)
        {
            case HumanIdle.CrossedArms:
                Hand(0, share, HandShape.Soft);
                Move(1, share, new((0.62f, 0.20f, 0.16f), (1.55f, 1.45f)));
                Move(-1, share, new((0.50f, 0.20f, 0.16f), (1.42f, 1.45f)));
                break;
            case HumanIdle.Hold:
                Hand(0, share, HandShape.Cup);
                Both(share, new((0.42f, 0.16f, 0.10f), (1.22f, 0.42f), 1.0f));
                Set(Joint.Head, new Vector3(-0.22f, 0, 0.03f), share);
                break;
            case HumanIdle.Sit:
                Hand(0, share, HandShape.Soft);
                Set(Joint.Hips, new Vector3(-0.04f, 0, 0), share);
                Set(Joint.Chest, new Vector3(-0.02f, 0, 0), share);
                Both(share, new((0.42f, 0.12f, 0.05f), (0.80f, 0.28f), -0.5f));
                foreach (int side in new[] { -1, 1 })
                {
                    Set(side < 0 ? Joint.LeftLeg : Joint.RightLeg, new Vector3(1.56f, -side * 0.03f, side * 0.05f), share);
                    Set(side < 0 ? Joint.LeftKnee : Joint.RightKnee, new Vector3(-1.52f, 0, 0), share);
                    Set(side < 0 ? Joint.LeftFoot : Joint.RightFoot, Vector3.Zero, share);
                }
                break;
        }
    }

    /// <summary>A gesture at a moment. Returns how much the head still follows what it looks at, and how high the feet are.</summary>
    /// <param name="side">The hand that speaks: -1 = left.</param>
    public (float Look, float Lift) Act(HumanGesture gesture, float t, float all, int side)
    {
        // Comes, stays, goes.
        float w = Mathf.SmoothStep(0, 1, t / 0.28f) * (1 - Mathf.SmoothStep(0, 1, (t - all + 0.45f) / 0.45f)), p = t / all;
        switch (gesture)
        {
            case HumanGesture.Talk:
                Hand(side, w, HandShape.Open);
                Hand(-side, w * 0.55f, HandShape.Soft);
                float beat = Mathf.Sin(t * 5.2f);
                Move(side, w, new((0.34f + 0.05f * beat, 0.02f, 0.16f), (1.28f + 0.16f * beat, -0.14f), 0.95f, 0.10f));
                Move(-side, w * 0.55f, new((0.16f, 0.10f, 0.10f), (0.72f - 0.06f * beat, 0.35f), 0.5f));
                Add(Joint.Head, new Vector3(-0.03f * beat, 0, side * 0.05f) * w);
                return (1, 0);
            case HumanGesture.Nod:
                float down = Mathf.Max(0, Mathf.Sin(p * Mathf.Tau * 2 - 0.4f));
                Add(Joint.Head, new Vector3(-0.24f * down - 0.05f, 0, 0) * w);
                Add(Joint.Neck, new Vector3(-0.10f * down, 0, 0) * w);
                return (1, 0);
            case HumanGesture.Shake:
                Hand(side, w, HandShape.Flat);
                Add(Joint.Head, new Vector3(-0.08f, 0.34f * Mathf.Sin(p * Mathf.Tau * 2.5f) * (1 - 0.5f * p), 0) * w);
                Move(side, w * 0.7f, new((0.30f, 0.10f, 0.08f), (1.35f, 0.25f), -0.9f, 0.35f));
                return (0.8f, 0);
            case HumanGesture.Bow:
                Hand(0, w, HandShape.Soft);
                Set(Joint.Hips, new Vector3(-0.20f, 0, 0), w);
                Set(Joint.Chest, new Vector3(-0.50f, 0, 0), w);
                Set(Joint.Neck, new Vector3(-0.10f, 0, 0), w);
                Set(Joint.Head, new Vector3(-0.16f, 0, 0), w);
                Both(w, new((0.62f, 0.34f, 0), (0.62f, 0.55f), -0.4f));
                Set(Joint.LeftLeg, new Vector3(0.20f, 0, 0), w);
                Set(Joint.RightLeg, new Vector3(0.20f, 0, 0), w);
                return (1 - w, 0);
            case HumanGesture.Point:
                Hand(1, w, HandShape.Point);
                Hand(-1, w * 0.5f, HandShape.Soft);
                Move(1, w, new((1.30f, -0.12f, 0.05f), (0.16f, 0), -0.75f, 0.12f));
                Move(-1, w * 0.5f, new((0.10f, 0.1f, 0.12f), (0.75f, 0.5f)));
                Add(Joint.Chest, new Vector3(-0.03f, 0.10f, 0) * w);
                return (1, 0);
            case HumanGesture.Think:
                _chin ??= Reach(new Vector3(0.50f, 0.40f, 0), new Vector3(2.36f, 0.28f, 0), rig.Face + new Vector3(0.045f, -0.086f - rig.Palm, -0.051f));
                Hand(1, w, HandShape.Chin);
                Hand(-1, w, HandShape.Soft);
                Move(1, w, _chin.Value with { Palm = -0.5f, Wrist = 0.28f });
                Move(-1, w, new((0.56f, 0.06f, 0.06f), (1.36f, 0.98f), -0.3f));
                Add(Joint.Head, new Vector3(-0.10f + 0.03f * Mathf.Sin(t * 1.7f), -0.06f, 0.10f) * w);
                return (0.75f, 0);
            case HumanGesture.Surprise:
                float start = Mathf.SmoothStep(0, 1, t / 0.12f) * (1 - Mathf.SmoothStep(0, 1, (t - all + 0.6f) / 0.6f));
                Hand(0, start, HandShape.Open);
                Both(start, new((0.42f, 0.02f, 0.30f), (1.85f, 0.10f), -1.15f, -0.20f));
                Add(Joint.Chest, new Vector3(0.12f, 0, 0) * start);
                Add(Joint.Head, new Vector3(0.10f, 0, 0) * start);
                return (1, 0.035f * Mathf.Max(0, Mathf.Sin(Mathf.Min(1, t / 0.30f) * Mathf.Pi)));
            case HumanGesture.Laugh:
                _mouth ??= Reach(new Vector3(0.50f, 0.50f, 0), new Vector3(2.38f, 0.42f, 0), rig.Face + new Vector3(0.014f, -0.087f - rig.Palm, -0.026f));
                Hand(1, w, HandShape.Cover);
                Hand(-1, w, HandShape.Soft);
                float shake = Mathf.Sin(t * 19) * (1 - p);
                Move(1, w, _mouth.Value with { Palm = 0.75f, Wrist = 0.05f });
                Move(-1, w, new((0.52f, 0.06f, 0.06f), (1.32f, 0.98f)));
                Add(Joint.Chest, new Vector3(-0.08f + 0.022f * shake, 0, 0) * w);
                Add(Joint.Head, new Vector3(-0.06f + 0.030f * shake, 0, 0.12f) * w);
                return (0.7f, 0);
            case HumanGesture.Cheer:
                Hand(0, w, HandShape.Fist);
                float hop = Mathf.Abs(Mathf.Sin(Mathf.Min(t, 1.2f) / 0.6f * Mathf.Pi));
                Move(1, w, new((2.55f, 0, 0.30f), (0.62f - 0.25f * hop, 0), 0.3f));
                Move(-1, w, new((0.30f, 0.05f, 0.22f), (1.95f, 0.25f), 0.2f));
                Add(Joint.Chest, new Vector3(0.08f, 0, 0) * w);
                Add(Joint.Head, new Vector3(0.08f, 0, 0.05f) * w);
                Add(Joint.LeftKnee, new Vector3(-0.30f * hop, 0, 0) * w);
                Add(Joint.RightKnee, new Vector3(-0.30f * hop, 0, 0) * w);
                return (0.8f, 0.055f * hop * w);
            case HumanGesture.Wave:
                Hand(1, w, HandShape.Flat);
                Move(1, w, new((0.95f, -0.30f, 0.35f), (1.80f, 0), -1.35f, -0.10f)); // the palm to whom it greets
                Add(Joint.RightElbow, new Vector3(0, 0, 0.36f * Mathf.Sin(t * 9.5f)) * w);
                Add(Joint.Head, new Vector3(0, 0, -0.08f) * w);
                return (1, 0);
            case HumanGesture.Sad:
                Hand(0, w, HandShape.Soft);
                Set(Joint.Head, new Vector3(-0.42f, 0.05f, 0.03f), w);
                Add(Joint.Chest, new Vector3(-0.12f, 0, 0) * w);
                Both(w, new((0.42f, 0.34f, -0.02f), (0.86f, 0.62f), -0.3f));
                return (1 - 0.9f * w, 0);
            case HumanGesture.Angry:
                Hand(0, w, HandShape.Fist);
                Both(w, new((-0.16f, 0, 0.26f), (0.72f, 0.12f), -0.4f));
                Add(Joint.Chest, new Vector3(-0.10f, 0, 0) * w);
                Add(Joint.Head, new Vector3(-0.05f + 0.02f * Mathf.Sin(t * 14), 0, 0) * w);
                return (1, 0);
            case HumanGesture.Kneel:
                Hand(0, w, HandShape.Cup);
                Set(Joint.Hips, new Vector3(-0.10f, 0, 0), w);
                Set(Joint.Chest, new Vector3(-0.24f, 0, 0), w);
                Set(Joint.LeftLeg, new Vector3(rig.Kneeling + 0.10f, -0.05f, -0.06f), w); // the shin stands upright: the hips lean by 0.10
                Set(Joint.LeftKnee, new Vector3(-rig.Kneeling, 0, 0), w);
                Set(Joint.RightLeg, new Vector3(0.02f, 0.05f, 0.10f), w);
                Set(Joint.RightKnee, new Vector3(-1.62f, 0, 0), w);
                Set(Joint.RightFoot, new Vector3(-0.55f, 0, 0), w);
                Both(w, new((0.72f, 0.12f, 0.04f), (0.62f, 0.30f), 0.4f));
                return (1, 0);
            case HumanGesture.Pet:
                Hand(1, w, HandShape.Flat);
                float stroke = Mathf.Sin(t * 3.4f);
                Move(1, w, new((1.12f + 0.07f * stroke, 0.06f, 0.04f), (0.36f - 0.12f * stroke, 0), -1.1f, 0.28f));
                Add(Joint.Chest, new Vector3(-0.16f, 0.08f, 0) * w);
                Add(Joint.Head, new Vector3(-0.08f, 0, 0.08f) * w);
                return (0.8f, 0);
            case HumanGesture.Throw:
                float swing = Mathf.SmoothStep(0.25f, 0.55f, p);
                Hand(1, w, swing < 0.7f ? HandShape.Grip : HandShape.Open);
                Move(1, w, new((Mathf.Lerp(2.7f, 0.9f, swing), 0, 0.20f), (Mathf.Lerp(1.5f, 0.15f, swing), 0), -0.6f));
                Add(Joint.Chest, new Vector3(Mathf.Lerp(0.12f, -0.16f, swing), Mathf.Lerp(-0.25f, 0.25f, swing), 0) * w);
                return (1, 0);
            default:
                return (1, 0);
        }
    }
}
