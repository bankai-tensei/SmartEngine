using Godot;

namespace SmartEngine.Runtime;

/// <summary>
/// Lets hair, coats, skirts and wide sleeves hang and swing, without a physics engine. Finds the bones by their names: rows of
/// bones whose names contain Tail or Hair, Coat, Skirt or Cape, or Sleeve (Tail1, Tail2..., CoatBack1, CoatBack2...). Each bone
/// swings about its beginning; hair stays off the back, cloth off the legs. <see cref="ToonCharacter.Update"/> uses it.
/// </summary>
public sealed class HumanSway
{
    private const float Step = 1 / 60f, Gravity = 9.8f;

    private enum Kind { Hair, Cloth, Sleeve }

    /// <summary>How one kind moves.</summary>
    /// <param name="Keep">Share of the speed that is left after a step.</param>
    /// <param name="Pull">How strongly it goes back to the shape it has in the model.</param>
    /// <param name="Wind">What the wind does to it.</param>
    private sealed record Nature(float Keep, float Pull, float Wind);

    private static readonly Dictionary<Kind, Nature> Natures = new() { [Kind.Cloth] = new(0.88f, 6.5f, 62), [Kind.Sleeve] = new(0.70f, 1.0f, 18) };

    // Hair: how fast it swings at the root and at the end of a row (radians per second), how much of a swing is lost, how far the
    // air of a run bends it, and how much of a jolt (a step, a turn, a stop) it goes along with at once: at the end hardly any, so
    // that each step runs down through it.
    private const float RootSwing = 14, EndSwing = 7.5f, RootLoss = 0.50f, EndLoss = 0.30f, RunSpeed = 4.6f, RunBend = 0.78f, RootCarried = 0.85f, EndCarried = 0.25f;

    private sealed class Link(int bone, int parent, Transform3D rest, Vector3 tip, Kind kind, float depth)
    {
        /// <summary>0 = the first of its row, 1 = the last.</summary>
        public readonly float Depth = depth;

        public readonly int Bone = bone, Parent = parent;
        public readonly Transform3D Rest = rest;

        /// <summary>Its end, as seen from its beginning.</summary>
        public readonly Vector3 Tip = tip;
        public readonly Kind Kind = kind;
        public readonly Nature? Nature = Natures.GetValueOrDefault(kind);
        public Vector3 Now, Before, Start;
    }

    private readonly HumanRig _rig;
    private readonly Skeleton3D _bones;
    private readonly List<Link> _links = [];
    private readonly (int From, int To, float Radius)[] _legs;
    private readonly float _behind;
    private Vector3 _place, _air;
    private float _left, _gust;
    private bool _started;

    public HumanSway(HumanRig rig)
    {
        (_rig, _bones) = (rig, rig.Skeleton);
        for (int b = 0; b < _bones.GetBoneCount(); b++)
        {
            if (!rig.IsFree(b) || _bones.GetBoneParent(b) is var parent && parent < 0 || KindOf(_bones.GetBoneName(b)) is not { } kind) continue;
            var children = _bones.GetBoneChildren(b);
            var rest = _bones.GetBoneRest(b);
            // The last one is as long as the one before it.
            _links.Add(new Link(b, parent, rest, children.Length > 0 ? _bones.GetBoneRest(children[0]).Origin : rest.Basis.Inverse() * rest.Origin * 0.9f, kind, DepthOf(b)));
        }
        _legs =
        [
            (rig.BoneOf(Joint.LeftLeg), rig.BoneOf(Joint.LeftKnee), 0.105f), (rig.BoneOf(Joint.LeftKnee), rig.BoneOf(Joint.LeftFoot), 0.085f),
            (rig.BoneOf(Joint.RightLeg), rig.BoneOf(Joint.RightKnee), 0.105f), (rig.BoneOf(Joint.RightKnee), rig.BoneOf(Joint.RightFoot), 0.085f),
        ];
        // The first one is tied to the head; the others may come as close to the back as they are in the model.
        var hair = _links.Where(l => l.Kind == Kind.Hair).Select(l => rig.RestOf(l.Bone).Origin.Z).ToList();
        _behind = hair.Count == 0 ? 0 : hair.Skip(1).Append(hair[0]).Min() - 0.035f;
    }

    /// <summary>Where a bone is in its row.</summary>
    private float DepthOf(int bone)
    {
        int above = 0, below = 0;
        for (int b = _bones.GetBoneParent(bone); b >= 0 && KindOf(_bones.GetBoneName(b)) != null; b = _bones.GetBoneParent(b)) above++;
        for (var next = _bones.GetBoneChildren(bone); next.Length > 0; next = _bones.GetBoneChildren(next[0])) below++;
        return above + below == 0 ? 1 : (float)above / (above + below);
    }

    /// <summary>False if the model has no such bones.</summary>
    public bool Any => _links.Count > 0;

    /// <summary>Where the air goes, in the world. 1 long: a strong wind, or fast flight.</summary>
    public Vector3 Wind { get; set; }

    /// <summary>Height above the feet of what the character sits on: a coat lies on it behind the body instead of hanging through it.</summary>
    public float? Seat { get; set; }

    private static Kind? KindOf(string name)
    {
        bool Has(params string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
        return Has("sleeve") ? Kind.Sleeve : Has("tail", "hair") ? Kind.Hair : Has("coat", "skirt", "cape") ? Kind.Cloth : null;
    }

    /// <summary>Call every frame, after the pose of the body was set.</summary>
    public void Update(float seconds)
    {
        if (!Any || !_bones.IsInsideTree()) return;
        var world = _bones.GlobalTransform;
        var toBody = _rig.FromWorld;
        var toWorld = toBody.AffineInverse();
        // Somewhere else at once: a cut, not a movement.
        bool jumped = !_started || toWorld.Origin.DistanceTo(_place) > 0.6f;
        // The air of its own movement, without the haste of single frames.
        if (jumped) _air = Vector3.Zero;
        else if (seconds > 0) _air = _air.Lerp((_place - toWorld.Origin) / seconds / RunSpeed, 1 - Mathf.Exp(-6 * seconds));
        (_place, _started) = (toWorld.Origin, true);
        _left = Mathf.Min(_left + seconds, Step * 4);
        int steps = jumped ? 0 : (int)(_left / Step);
        _left -= jumped ? _left : steps * Step;
        _gust += seconds;
        foreach (var link in _links)
        {
            var parent = world * _bones.GetBoneGlobalPose(link.Parent);
            Vector3 start = parent * link.Rest.Origin, wanted = parent * (link.Rest * link.Tip);
            float length = start.DistanceTo(wanted);
            if (jumped) (link.Now, link.Before) = (wanted, wanted);
            // A sleeve goes with its arm, or it would fly up when the arm stops or falls.
            else if (link.Kind == Kind.Sleeve) (link.Now, link.Before) = (link.Now + (start - link.Start) * 0.85f, link.Before + (start - link.Start) * 0.85f);
            else if (link.Kind == Kind.Hair)
            {
                // It travels with the body; only what is sudden has to reach it through its root.
                var steady = -_air * (RunSpeed * seconds);
                var with = steady + (start - link.Start - steady) * Mathf.Lerp(RootCarried, EndCarried, Mathf.Sqrt(link.Depth));
                (link.Now, link.Before) = (link.Now + with, link.Before + with);
            }
            link.Start = start;
            for (int i = 0; i < steps; i++)
                if (link.Kind == Kind.Hair) Hang(link, start, (wanted - start) / length, length, toBody, toWorld);
                else Swing(link, start, wanted, length, toBody, toWorld);
            Vector3 to = (link.Now - start).Normalized(), from = (wanted - start).Normalized();
            if (to.IsZeroApprox() || from.Dot(to) < -0.99f) continue;
            var turned = new Basis(new Quaternion(from, to)) * (parent.Basis * link.Rest.Basis).Orthonormalized();
            _bones.SetBonePoseRotation(link.Bone, (parent.Basis.Orthonormalized().Inverse() * turned).GetRotationQuaternion());
        }
    }

    /// <summary>Hair keeps the shape it has in the model: it hangs like that whatever the head does, and the air bends it, from the
    /// root to the end more and more. Around that it swings.</summary>
    private void Hang(Link link, Vector3 start, Vector3 stiff, float length, Transform3D toBody, Transform3D toWorld)
    {
        float t = link.Depth, swing = Mathf.Lerp(RootSwing, EndSwing, t);
        var hanging = (toWorld.Basis * (_rig.RestOf(link.Bone).Basis * link.Tip)).Normalized();
        var air = (_air + Wind).LimitLength(1.4f);
        // Waves run down along it, in each row at another time; the air itself comes in gusts.
        float strong = air.Length(), row = _rig.RestOf(link.Bone).Origin.X * 11, at = _gust * 7.3f - t * 4.2f + row, loose = Mathf.Sqrt(t);
        var side = strong > 0.05f ? air.Cross(Vector3.Up) / strong : toWorld.Basis.X;
        air = (air with { Y = air.Y * 0.35f }) * (1 + 0.16f * Mathf.Sin(_gust * 2.1f + row * 0.6f)) + Vector3.Up * (0.27f * strong * loose * Mathf.Sin(at))
            + side * ((0.012f + 0.20f * strong) * loose * Mathf.Sin(at * 0.63f + row));
        var home = (stiff.Lerp(hanging, 0.35f + 0.45f * t) + air * (RunBend * (0.12f + 0.88f * t))).Normalized();
        var pull = (start + home * length - link.Now) * (swing * swing * Step * Step);
        var next = link.Now + (link.Now - link.Before) * Mathf.Exp(-2 * Mathf.Lerp(RootLoss, EndLoss, t) * swing * Step) + pull;
        var way = (next - start).Normalized();
        float bent = home.AngleTo(way), most = 0.20f + 0.40f * t;
        if (bent > most) way = home.Slerp(way, most / bent).Normalized();
        next = toWorld * OffTheBack(toBody * (start + way * length));
        (link.Before, link.Now) = (link.Now, start + (next - start).Normalized() * length);
    }

    private void Swing(Link link, Vector3 start, Vector3 wanted, float length, Transform3D toBody, Transform3D toWorld)
    {
        var next = link.Now + (link.Now - link.Before) * link.Nature!.Keep + Vector3.Down * (Gravity * Step * Step);
        if (!Wind.IsZeroApprox()) next += Wind * (link.Nature.Wind * (0.8f + 0.2f * Mathf.Sin(_gust * 9 + link.Bone * 1.7f)) * Step * Step);
        next = next.Lerp(wanted, 1 - Mathf.Exp(-link.Nature.Pull * Step));
        // A quick turn of the body must not throw it out like a flag; what gravity does to it may go farther.
        Vector3 way = (next - start).Normalized(), home = (wanted - start).Normalized();
        float bent = home.AngleTo(way), most = link.Kind switch { Kind.Sleeve => 0.95f, _ => 0.45f };
        if (bent > most) way = home.Slerp(way, most / bent).Normalized();
        var body = toBody * (start + way * length);
        if (link.Kind == Kind.Cloth)
        {
            body = OffTheLegs(body);
            if (Seat is { } seat) body = OnTheSeat(body, toBody * start, length, seat);
        }
        next = toWorld * body;
        (link.Before, link.Now) = (link.Now, start + (next - start).Normalized() * length);
    }

    /// <summary>What would go through the seat behind the body lies on it.</summary>
    private static Vector3 OnTheSeat(Vector3 at, Vector3 start, float length, float seat)
    {
        if (at.Y >= seat || at.Z < 0.02f || length < 0.001f) return at;
        float down = Mathf.Clamp((seat - start.Y) / length, -1, 1);
        var flat = new Vector3(at.X - start.X, 0, Mathf.Max(at.Z - start.Z, 0.05f)).Normalized() * Mathf.Sqrt(1 - down * down);
        return start + (flat + Vector3.Up * down) * length;
    }

    private Vector3 OffTheBack(Vector3 at)
    {
        int chest = _rig.ChestBone;
        // As if the back stood as in the model.
        var move = _rig.FromSkeleton * _bones.GetBoneGlobalPose(chest) * _rig.RestOf(chest).AffineInverse();
        var here = move.AffineInverse() * at;
        var back = _rig.RestOf(chest).Origin;
        return here.Y - back.Y < 0.12f && Mathf.Abs(here.X - back.X) < 0.24f && here.Z < _behind ? move * (here with { Z = _behind }) : at;
    }

    private Vector3 OffTheLegs(Vector3 at)
    {
        foreach (var (a, b, radius) in _legs)
        {
            Vector3 from = _rig.FromSkeleton * _bones.GetBoneGlobalPose(a).Origin, to = _rig.FromSkeleton * _bones.GetBoneGlobalPose(b).Origin;
            var near = Geometry3D.GetClosestPointToSegment(at, from, to);
            float far = at.DistanceTo(near);
            if (far < radius && far > 0.001f) at = near + (at - near) / far * radius;
        }
        return at;
    }
}
