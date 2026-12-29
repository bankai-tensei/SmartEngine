using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// The finger bones of one hand. A shape is 17 angles in radians: five for the thumb (three turns of its root: to the palm, to
/// the little finger, about itself; then its two joints), three for each other finger (root, middle, end).
/// </summary>
internal sealed class HandBones
{
    public const int Angles = 17;

    /// <summary>Names of the fingers, whatever the program that made the skeleton calls them.</summary>
    private static readonly string[][] Fingers = [["thumb"], ["index"], ["middle"], ["ring"], ["pinky", "little"]];

    private static readonly Dictionary<HandShape, float[]> Shapes = new()
    {
        [HandShape.Rest] = [0, 0, 0, .10f, .15f, .12f, .22f, .12f, .17f, .28f, .14f, .23f, .32f, .16f, .27f, .34f, .18f],
        [HandShape.Open] = [-.10f, 0, 0, 0, .05f, .06f, .14f, .08f, .10f, .18f, .10f, .14f, .22f, .12f, .16f, .24f, .14f],
        [HandShape.Flat] = [-.15f, 0, 0, 0, 0, -.02f, .04f, .02f, 0, .05f, .02f, .02f, .06f, .03f, .04f, .08f, .04f],
        [HandShape.Soft] = [0, 0, 0, .15f, .20f, .42f, .55f, .28f, .52f, .62f, .32f, .60f, .68f, .36f, .65f, .70f, .38f],
        [HandShape.Cup] = [0, 0, 0, .05f, .10f, .32f, .34f, .20f, .36f, .38f, .22f, .40f, .42f, .24f, .44f, .44f, .26f],
        [HandShape.Cover] = [-.05f, .40f, 0, .10f, .15f, .16f, .30f, .18f, .20f, .34f, .20f, .26f, .38f, .22f, .32f, .42f, .24f],
        [HandShape.Chin] = [0, 0, 0, .15f, .15f, .45f, .55f, .25f, .95f, 1.20f, .55f, 1.10f, 1.35f, .65f, 1.15f, 1.35f, .70f],
        [HandShape.Grip] = [.52f, -.41f, -.52f, .48f, .52f, .95f, 1.25f, .65f, 1.05f, 1.30f, .70f, 1.10f, 1.30f, .70f, 1.10f, 1.30f, .70f],
        [HandShape.Fist] = [1.08f, -.25f, -1.42f, 1.12f, 1.10f, 1.30f, 1.55f, .85f, 1.35f, 1.60f, .90f, 1.35f, 1.60f, .90f, 1.30f, 1.55f, .90f],
        [HandShape.Point] = [1.02f, -.24f, -1.36f, 1.05f, 1.10f, .02f, .06f, .03f, 1.25f, 1.55f, .80f, 1.30f, 1.60f, .85f, 1.30f, 1.55f, .85f],
    };

    private readonly int[] _bones; // five fingers, three bones each
    private readonly Vector3[] _axes; // what each of these bones turns about; the root of the thumb has three instead
    private readonly Vector3 _toPalm, _toLittle, _about;

    private HandBones(int[] bones, Vector3[] axes, Vector3 toPalm, Vector3 toLittle, Vector3 about, float palm) =>
        (_bones, _axes, _toPalm, _toLittle, _about, Palm) = (bones, axes, toPalm, toLittle, about, palm);

    /// <summary>From the wrist to the root of the middle finger, in metres.</summary>
    public float Palm { get; }

    /// <summary>Null if the model has no fingers.</summary>
    /// <param name="names">Names of all bones in small letters, without anything but letters and digits.</param>
    /// <param name="place">Where the bones are in the pose of the model, in the space of the character.</param>
    /// <param name="hang">Turns the hand of that pose into that of a hanging arm.</param>
    public static HandBones? Of(string[] names, Func<int, int> parentOf, int hand, bool left, Vector3[] place, Quaternion hang)
    {
        bool InHand(int b)
        {
            while (b >= 0 && b != hand) b = parentOf(b);
            return b == hand;
        }
        var ofHand = Enumerable.Range(0, names.Length).Where(b => b != hand && InHand(b)).ToList();
        // From the root to the tip. The palm bones some skeletons have in front of them (metacarpals) do not bend.
        var fingers = Fingers.Select(words => ofHand.Where(b => words.Any(names[b].Contains) && !names[b].Contains("metacarpal")).ToList()).ToList();
        if (fingers.Any(f => f.Count < 3)) return null;
        Vector3 At(int finger, int joint) => joint < fingers[finger].Count ? place[fingers[finger][joint]]
            : place[fingers[finger][2]] + (place[fingers[finger][2]] - place[fingers[finger][1]]) * 0.8f; // the tip has no bone everywhere
        // Directions of the hand: towards the fingertips, the little finger and the palm, which looks at the body when the arm hangs.
        Vector3 along = ((At(1, 0) + At(4, 0)) / 2 - place[hand]).Normalized(), across = At(4, 0) - At(1, 0);
        across = (across - along * across.Dot(along)).Normalized();
        var palm = across.Cross(along);
        if ((hang * palm).X * (left ? 1 : -1) < 0) palm = -palm;
        // The pad of the thumb looks at the root of the forefinger.
        var pad = At(1, 1) * 0.6f + At(2, 0) * 0.4f - At(0, 2);
        var axes = new Vector3[15];
        for (int f = 0; f < 5; f++)
            for (int i = 0; i < 3; i++)
                axes[f * 3 + i] = (At(f, i + 1) - At(f, i)).Normalized().Cross(f == 0 ? pad : palm).Normalized();
        return new HandBones([.. Enumerable.Range(0, 15).Select(n => fingers[n / 3][n % 3])], axes, along.Cross(palm), along.Cross(across), across.Cross(palm), At(2, 0).DistanceTo(place[hand]));
    }

    /// <param name="own">Shapes of a person whose fingers are longer or shorter than usual, so that no tip comes out of the back of a fist.</param>
    public static float[] AnglesOf(HandShape shape, IReadOnlyDictionary<string, float[]>? own) =>
        own?.FirstOrDefault(p => p.Key.Equals(shape.ToString(), StringComparison.OrdinalIgnoreCase)).Value ?? Shapes[shape];

    /// <summary>Writes how each finger bone turns against the bone before it, in the pose of the model.</summary>
    public void Bend(float[] shape, Quaternion[] turns)
    {
        var root = _toPalm * shape[0] + _toLittle * shape[1] + _about * shape[2];
        turns[_bones[0]] = root.Length() is > 1e-5f and var angle ? new Quaternion(root / angle, angle) : Quaternion.Identity;
        for (int n = 1; n < _bones.Length; n++) turns[_bones[n]] = _axes[n].IsZeroApprox() ? Quaternion.Identity : new Quaternion(_axes[n], shape[n + 2]);
    }
}
