using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>Joints of a human body, whatever the program that made the skeleton calls them.</summary>
public enum Joint
{
    Hips, Chest, Neck, Head,
    LeftArm, LeftElbow, LeftHand, RightArm, RightElbow, RightHand,
    LeftLeg, LeftKnee, LeftFoot, RightLeg, RightKnee, RightFoot,
}

/// <summary>
/// Moves the skeleton of a human by angles that mean the same for every model: in the space of the character (looks towards
/// -Z), counted from a pose with hanging arms. Knows the names of Meshy, Mixamo, Unreal and VRM skeletons.
/// </summary>
public sealed class HumanRig
{
    private static readonly Dictionary<Joint, string[]> Known = new()
    {
        [Joint.Hips] = ["hips", "pelvis", "jbipchips"], [Joint.Neck] = ["neck", "neck01", "jbipcneck"], [Joint.Head] = ["head", "jbipchead"],
        [Joint.LeftArm] = ["leftarm", "leftupperarm", "upperarml", "jbiplupperarm"], [Joint.RightArm] = ["rightarm", "rightupperarm", "upperarmr", "jbiprupperarm"],
        [Joint.LeftElbow] = ["leftforearm", "leftlowerarm", "lowerarml", "jbipllowerarm"], [Joint.RightElbow] = ["rightforearm", "rightlowerarm", "lowerarmr", "jbiprlowerarm"],
        [Joint.LeftHand] = ["lefthand", "handl", "jbiplhand"], [Joint.RightHand] = ["righthand", "handr", "jbiprhand"],
        [Joint.LeftLeg] = ["leftupleg", "leftupperleg", "thighl", "jbiplupperleg"], [Joint.RightLeg] = ["rightupleg", "rightupperleg", "thighr", "jbiprupperleg"],
        [Joint.LeftKnee] = ["leftleg", "leftlowerleg", "calfl", "jbipllowerleg"], [Joint.RightKnee] = ["rightleg", "rightlowerleg", "calfr", "jbiprlowerleg"],
        [Joint.LeftFoot] = ["leftfoot", "footl", "jbiplfoot"], [Joint.RightFoot] = ["rightfoot", "footr", "jbiprfoot"],
    };

    private readonly Dictionary<Joint, int> _bones = [];
    private readonly Joint?[] _joints;
    private readonly bool[] _head;
    private readonly List<int> _spine = [];
    private readonly Transform3D[] _rest; // in the space of the character
    private readonly Quaternion[] _hang;
    private readonly Dictionary<int, int> _halves = []; // from a bone at the root of an arm to the bone of that arm
    private readonly Quaternion[] _fingers; // away from the pose of the model
    private readonly HandBones? _left, _right;
    private readonly float _soles;

    internal HumanRig(Node3D model, Skeleton3D skeleton)
    {
        Skeleton = skeleton;
        int count = skeleton.GetBoneCount();
        string Plain(int bone) => new(skeleton.GetBoneName(bone).ToString().ToLowerInvariant().Replace("mixamorig", "").Where(char.IsLetterOrDigit).ToArray());
        foreach (var (joint, names) in Known)
            for (int b = 0; b < count && !_bones.ContainsKey(joint); b++)
                if (names.Contains(Plain(b))) _bones[joint] = b;
        if (Known.Keys.FirstOrDefault(j => !_bones.ContainsKey(j), (Joint)(-1)) is var missing && missing >= 0)
            throw new InvalidDataException($"The skeleton of {model.Name} has no bone for {missing}. Its bones: {string.Join(", ", Enumerable.Range(0, count).Select(b => skeleton.GetBoneName(b)))}");

        // From the skeleton to the model, and turned to look towards -Z.
        var into = Transform3D.Identity;
        for (Node3D? n = skeleton; n != null && n != model; n = n.GetParent() as Node3D) into = n.Transform * into;
        Vector3 At(Joint j) => into * skeleton.GetBoneGlobalRest(_bones[j]).Origin;
        var right = (At(Joint.RightArm) - At(Joint.LeftArm)) with { Y = 0 };
        // Someone who looks towards -Z has the right hand towards +X.
        float turn = Mathf.Round(Mathf.Atan2(right.Z, right.X) / (Mathf.Pi / 2)) * (Mathf.Pi / 2);
        FromSkeleton = new Transform3D(new Basis(Vector3.Up, turn), Vector3.Zero) * into;
        model.Rotation = new Vector3(0, turn, 0);

        _rest = Enumerable.Range(0, count).Select(b => FromSkeleton * skeleton.GetBoneGlobalRest(b)).ToArray();
        _joints = new Joint?[count];
        foreach (var (joint, bone) in _bones) _joints[bone] = joint;
        for (int b = skeleton.GetBoneParent(_bones[Joint.Neck]); b >= 0 && b != _bones[Joint.Hips]; b = skeleton.GetBoneParent(b)) _spine.Add(b);
        _head = new bool[count];
        for (int b = 0; b < count; b++)
            for (int up = b; up >= 0; up = skeleton.GetBoneParent(up))
                if (up == _bones[Joint.Head]) _head[b] = true;
        HeadPlace = _rest[_bones[Joint.Head]].Origin;

        foreach (var (name, arm) in new[] { ("leftarmhalf", Joint.LeftArm), ("rightarmhalf", Joint.RightArm) })
            for (int b = 0; b < count; b++)
                if (Plain(b) == name && skeleton.GetBoneParent(b) == skeleton.GetBoneParent(_bones[arm])) _halves[b] = _bones[arm];

        // Arms may stick out to the sides in the model (T or A pose).
        _hang = Enumerable.Repeat(Quaternion.Identity, count).ToArray();
        foreach (var (arm, elbow, hand, side) in new[] { (Joint.LeftArm, Joint.LeftElbow, Joint.LeftHand, -1), (Joint.RightArm, Joint.RightElbow, Joint.RightHand, 1) })
        {
            var down = new Vector3(side * 0.10f, -1, 0).Normalized();
            Vector3 Way(Joint from, Joint to) => (_rest[_bones[to]].Origin - _rest[_bones[from]].Origin).Normalized();
            _hang[_bones[arm]] = new Quaternion(Way(arm, elbow), down);
            _hang[_bones[elbow]] = _hang[_bones[hand]] = new Quaternion(Way(elbow, hand), down);
        }
        _fingers = Enumerable.Repeat(Quaternion.Identity, count).ToArray();
        var plain = Enumerable.Range(0, count).Select(Plain).ToArray();
        var places = _rest.Select(t => t.Origin).ToArray();
        HandBones? Hand(Joint hand, bool left) => HandBones.Of(plain, b => skeleton.GetBoneParent(b), _bones[hand], left, places, _hang[_bones[hand]]);
        (_left, _right) = (Hand(Joint.LeftHand, true), Hand(Joint.RightHand, false));
        Palm = _right?.Palm ?? 0.051f;
        Face = HeadPlace + new Vector3(0, 0.07f, -0.07f);

        _soles = Math.Min(_rest[_bones[Joint.LeftFoot]].Origin.Y, _rest[_bones[Joint.RightFoot]].Origin.Y);
        LegLength = _rest[_bones[Joint.LeftLeg]].Origin.Y - _soles;
        Vector3 hip = _rest[_bones[Joint.LeftLeg]].Origin, knee = _rest[_bones[Joint.LeftKnee]].Origin, foot = _rest[_bones[Joint.LeftFoot]].Origin;
        float thigh = hip.DistanceTo(knee), shin = knee.DistanceTo(foot);
        const float below = 0.06f; // a knee is this thick below its joint
        Kneeling = Mathf.Acos(Mathf.Clamp((thigh + below - shin - foot.Y) / thigh, -0.6f, 0.4f));
    }

    internal Skeleton3D Skeleton { get; }

    /// <summary>Between eyes and mouth, as seen from the feet. A guess from the bones until somebody knows better.</summary>
    internal Vector3 Face { get; set; }

    /// <summary>See <see cref="HandBones.AnglesOf"/>.</summary>
    internal IReadOnlyDictionary<string, float[]>? OwnHands { get; set; }

    /// <summary>From the wrist to the root of the middle finger.</summary>
    internal float Palm { get; }

    /// <summary>The highest bone of the back, between the shoulders.</summary>
    internal int ChestBone => _spine.Count > 0 ? _spine[0] : _bones[Joint.Hips];

    internal int BoneOf(Joint joint) => _bones[joint];

    /// <summary>A bone that nothing else moves: no joint, no part of the back.</summary>
    internal bool IsFree(int bone) => _joints[bone] == null && !_spine.Contains(bone) && !_halves.ContainsKey(bone);

    /// <summary>In the pose of the model, in the space of the character.</summary>
    internal Transform3D RestOf(int bone) => _rest[bone];

    /// <summary>From the world into the space of the character: feet at the origin, looks towards -Z.</summary>
    internal Transform3D FromWorld => FromSkeleton * Skeleton.GlobalTransform.AffineInverse();

    /// <summary>Where the right wrist is when shoulder and elbow stand like this and the rest of the body hangs straight.</summary>
    internal Vector3 Wrist(Vector3 arm, Vector3 elbow)
    {
        int a = _bones[Joint.RightArm], e = _bones[Joint.RightElbow], h = _bones[Joint.RightHand];
        Quaternion shoulder = Quaternion.FromEuler(arm), both = shoulder * Quaternion.FromEuler(elbow);
        return _rest[a].Origin + (shoulder * _hang[a]).Normalized() * (_rest[e].Origin - _rest[a].Origin) + (both * _hang[e]).Normalized() * (_rest[h].Origin - _rest[e].Origin);
    }

    /// <summary>True if the model has bones for all ten fingers (names as in Mixamo, Unreal or VRM).</summary>
    public bool HasFingers => _left != null && _right != null;

    /// <summary>Shapes of the hands for the next <see cref="Pose"/>. Does nothing for a model without fingers.</summary>
    public void Hands(HandShape left, HandShape right) => Hands(HandBones.AnglesOf(left, OwnHands), HandBones.AnglesOf(right, OwnHands));

    internal void Hands(float[] left, float[] right)
    {
        _left?.Bend(left, _fingers);
        _right?.Bend(right, _fingers);
    }

    internal Transform3D FromSkeleton { get; }

    /// <summary>Right side and front of the character in the space of the skeleton.</summary>
    internal Vector3 Side => (FromSkeleton.Basis.Inverse() * Vector3.Right).Normalized();
    internal Vector3 Front => (FromSkeleton.Basis.Inverse() * Vector3.Forward).Normalized();

    internal Vector3 HeadPlace { get; }
    internal bool IsHead(int bone) => bone >= 0 && _head[bone];

    /// <summary>For a bone of a leg: the same bone of the other leg, and the side it belongs to (-1 = left). Null: no leg.</summary>
    internal (int Other, int Side)? OtherLeg(int bone)
    {
        var way = new Stack<int>(); // from the hip down, as numbers among the children
        for (int b = bone; b >= 0; b = Skeleton.GetBoneParent(b))
        {
            int side = b == _bones[Joint.LeftLeg] ? -1 : b == _bones[Joint.RightLeg] ? 1 : 0;
            if (side != 0)
            {
                int other = _bones[side < 0 ? Joint.RightLeg : Joint.LeftLeg];
                foreach (int child in way)
                {
                    var children = Skeleton.GetBoneChildren(other);
                    if (child >= children.Length) return null;
                    other = children[child];
                }
                return (other, side);
            }
            int parent = Skeleton.GetBoneParent(b);
            if (parent >= 0) way.Push(Array.IndexOf(Skeleton.GetBoneChildren(parent), b));
        }
        return null;
    }

    /// <summary>x between the legs.</summary>
    internal float Middle => (_rest[_bones[Joint.LeftLeg]].Origin.X + _rest[_bones[Joint.RightLeg]].Origin.X) / 2;

    internal float HipHeight => LegLength + _soles;

    internal Transform3D HeadMove
    {
        get
        {
            int head = _bones[Joint.Head];
            return Skeleton.GetBoneGlobalPose(head) * Skeleton.GetBoneGlobalRest(head).AffineInverse();
        }
    }

    /// <summary>From the hip to the ankle, in metres.</summary>
    public float LegLength { get; }

    /// <summary>For somebody who kneels on one knee: how far the other thigh is raised, in radians, with the shin below it
    /// upright. A fixed angle would leave the knee in the air or press it into the ground, depending on the legs.
    /// <code>[LeftLeg] = (Kneeling, 0, 0), [LeftKnee] = (-Kneeling, 0, 0), [RightKnee] = (-1.62f, 0, 0), [RightFoot] = (-0.55f, 0, 0)</code></summary>
    public float Kneeling { get; }

    /// <summary>Sets the whole body. Angles in radians around X (+ = the limb swings forward), Y and Z; joints left out hang straight.
    /// Bones named LeftArmHalf and RightArmHalf, next to those of the arms, make half of their turn: skin bound to them keeps a
    /// shoulder from collapsing under a raised arm. lift: metres above the ground for the lower foot; null leaves the hips where the model has them.</summary>
    public void Pose(IReadOnlyDictionary<Joint, Vector3> angles, float? lift = 0)
    {
        var place = Solve(angles, 0);
        if (lift is { } above) place = Solve(angles, _soles - Lowest(place) + above);
        var back = FromSkeleton.AffineInverse();
        for (int b = 0; b < place.Length; b++)
        {
            int parent = Skeleton.GetBoneParent(b);
            var local = parent < 0 ? back * place[b] : place[parent].AffineInverse() * place[b];
            Skeleton.SetBonePoseRotation(b, local.Basis.Orthonormalized().GetRotationQuaternion());
            if (b == _bones[Joint.Hips]) Skeleton.SetBonePosePosition(b, local.Origin);
        }
    }

    /// <summary>How far the hips have to move up from where the model has them until the lower foot stands on the ground.</summary>
    internal float Rise(IReadOnlyDictionary<Joint, Vector3> angles) => _soles - Lowest(Solve(angles, 0));

    private float Lowest(Transform3D[] place) => Math.Min(place[_bones[Joint.LeftFoot]].Origin.Y, place[_bones[Joint.RightFoot]].Origin.Y);

    /// <summary>Where all bones are, in the space of the character. shift: moves the hips up.</summary>
    private Transform3D[] Solve(IReadOnlyDictionary<Joint, Vector3> angles, float shift)
    {
        int count = _rest.Length;
        var turns = new Quaternion[count]; // of each bone, away from the pose of the model without the hanging of the arms
        var place = new Transform3D[count];
        Quaternion Angle(Joint j) => angles.TryGetValue(j, out var a) ? Quaternion.FromEuler(a) : Quaternion.Identity;
        var chest = _spine.Count == 0 ? Quaternion.Identity : Quaternion.Identity.Slerp(Angle(Joint.Chest), 1f / _spine.Count);
        for (int b = 0; b < count; b++)
        {
            int parent = Skeleton.GetBoneParent(b);
            var inherited = parent < 0 ? Quaternion.Identity : turns[parent];
            var hang = _joints[b] != null || parent < 0 ? _hang[b] : _hang[b] = _hang[parent]; // fingers follow the hand
            turns[b] = inherited * (_joints[b] is { } joint ? Angle(joint) : _spine.Contains(b) ? chest : hang * _fingers[b] * hang.Inverse());
            var origin = parent < 0 ? _rest[b].Origin : place[parent] * (_rest[parent].AffineInverse() * _rest[b].Origin);
            if (b == _bones[Joint.Hips]) origin.Y += shift;
            if (_halves.TryGetValue(b, out int arm))
            {
                var above = (inherited * _hang[parent]).Normalized();
                var whole = above.Inverse() * (inherited * Angle(_joints[arm]!.Value) * _hang[arm]).Normalized();
                (turns[b], hang) = ((above * Quaternion.Identity.Slerp(whole, 0.5f)).Normalized(), _hang[b] = Quaternion.Identity);
            }
            place[b] = new Transform3D(new Basis(turns[b] * hang) * _rest[b].Basis, origin);
        }
        return place;
    }
}
