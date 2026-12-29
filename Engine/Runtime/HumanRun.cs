using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>
/// One cycle (two steps) of an easy run, taken from a human movement generated with Tripo (text to motion): about 170 steps a minute at 4.5 m/s, upright, elbows bent,
/// the feet on one line. Averaged over several cycles and made equal on both sides, then kept as waves, so that it is smooth and has no
/// seam. The curves are those of the left side; the right side does the same half a cycle later, as in a mirror.
/// </summary>
internal static class HumanRun
{
    /// <summary>Way of the body in one cycle, in lengths of the leg. With it a foot on the ground stays where it is.</summary>
    public const float Cycle = 3.85f;

    /// <summary>Angles around X, Y and Z (see <see cref="HumanRig.Pose"/>), each as mean, then cosine and sine of the first wave, of the second...</summary>
    private sealed record Curve(float[] X, float[] Y, float[] Z)
    {
        public Vector3 At(float phase) => new(Wave(X, phase), Wave(Y, phase), Wave(Z, phase));
    }

    private static readonly Curve Hips = new(
        [-0.014f, 0, 0, 0.023f, -0.061f, 0, 0, 0.005f, -0.005f],
        [0, -0.01f, -0.019f, 0, 0, -0.013f, -0.007f],
        [0, 0.056f, -0.085f, 0, 0, 0.039f, -0.048f]);

    private static readonly Curve Chest = new(
        [-0.129f, 0, 0, -0.052f, 0.035f, 0, 0, -0.004f, -0.002f],
        [0, 0.111f, 0.249f, 0, 0, 0.007f, -0.005f],
        [0, -0.103f, 0.111f, 0, 0, -0.053f, 0.054f]);

    private static readonly Curve Neck = new(
        [0.075f, 0, 0, 0.003f, 0.017f, 0, 0, 0, 0.002f],
        [0, 0.01f, -0.051f, 0, 0, 0.005f, -0.01f],
        [0, 0.068f, 0.069f, 0, 0, 0.008f, -0.02f]);

    private static readonly Curve Head = new(
        [0.055f, 0, 0, 0.061f, -0.012f, 0, 0, 0.007f, 0],
        [0, -0.024f, -0.147f, 0, 0, 0.012f, -0.01f],
        [0, 0.008f, -0.08f, 0, 0, 0.006f, -0.004f]);

    private static readonly Curve Arm = new(
        [-0.38f, -0.125f, -0.232f, 0.074f, -0.021f, -0.004f, -0.002f],
        [0.05f, 0.06f, 0.14f, -0.008f, 0.02f, 0.009f, 0, -0.002f, -0.004f],
        [-0.314f, 0.075f, 0.108f, -0.004f, -0.051f, 0.015f, -0.007f, -0.003f, 0.008f]);

    private static readonly Curve Elbow = new(
        [1.86f, 0.05f, -0.047f, -0.082f, 0.061f, 0.009f, -0.004f, 0.002f, 0.008f],
        [0],
        [0.005f, -0.003f, -0.021f, -0.004f, 0.005f, -0.006f, 0]);

    /// <summary>The wrists are straight, the thumbs up and a little inwards.</summary>
    private static readonly Curve Hand = new(
        [0.02f, 0.03f, -0.05f],
        [-0.22f],
        [-0.04f]);

    private static readonly Curve Leg = new(
        [0.205f, 0.277f, 0.648f, 0.106f, 0.03f, -0.004f, 0.04f, -0.009f, 0.003f, 0, 0, 0, 0.004f],
        [0.094f, -0.094f, 0.038f, -0.081f, -0.036f, -0.013f, -0.013f, -0.023f, -0.012f, -0.002f, 0.006f, 0.005f, -0.002f],
        [0.025f, -0.14f, 0.172f, -0.031f, 0, -0.051f, 0.045f, 0, -0.005f, 0.005f, -0.013f]);

    private static readonly Curve Knee = new(
        [-0.948f, -0.627f, 0.03f, -0.371f, 0.212f, 0.027f, -0.066f, 0.006f, 0.002f, -0.004f, 0.003f, 0.003f, -0.008f],
        [0],
        [0.001f, 0, 0, 0, -0.002f, 0.002f, 0]);

    private static readonly Curve Foot = new(
        [0.071f, -0.113f, 0.198f, 0.224f, -0.027f, -0.077f, 0.01f, 0.042f, 0.011f, -0.008f, -0.01f, -0.01f, 0.003f],
        [0],
        [0]);

    /// <summary>How high the left ankle is above where it stands, in lengths of the leg.</summary>
    private static readonly float[] High = [0.214f, 0.166f, -0.141f, -0.019f, -0.026f, 0, 0, 0.004f, 0, 0.002f, 0.004f, 0, 0.002f];

    /// <param name="Lift">How high the lower one of the ankles is above where it stands, in metres.</param>
    public sealed record Trunk(Vector3 Hips, Vector3 Chest, Vector3 Neck, Vector3 Head, float Lift);

    public sealed record Limbs(Vector3 Arm, Vector3 Elbow, Vector3 Hand, Vector3 Leg, Vector3 Knee, Vector3 Foot);

    /// <param name="phase">0 = the left foot passes the right one on its way forward.</param>
    public static Trunk Body(float phase, float leg) => new(Hips.At(phase), Chest.At(phase), Neck.At(phase), Head.At(phase),
        MathF.Max(0, MathF.Min(Wave(High, phase), Wave(High, phase + 0.5f))) * leg);

    /// <param name="side">-1 = left, 1 = right.</param>
    public static Limbs Side(float phase, int side)
    {
        Vector3 Of(Curve curve) => side < 0 ? curve.At(phase) : curve.At(phase + 0.5f) * new Vector3(1, -1, -1);
        return new Limbs(Of(Arm), Of(Elbow), Of(Hand), Of(Leg), Of(Knee), Of(Foot));
    }

    /// <summary>The legs of every model differ a little from those the curves come from, and then the hips would stop with a jerk where the
    /// weight goes from one foot to the other. Returns how far to correct the height of the feet, in metres, over one cycle, so that
    /// the hips go up and down like a ball.</summary>
    public static float[] Even(HumanRig rig)
    {
        const int count = 64;
        var high = new float[count];
        for (int i = 0; i < count; i++)
        {
            float phase = i / (float)count;
            var body = Body(phase, rig.LegLength);
            Limbs left = Side(phase, -1), right = Side(phase, 1);
            high[i] = rig.Rise(new Dictionary<Joint, Vector3>
            {
                [Joint.Hips] = body.Hips, [Joint.LeftLeg] = left.Leg, [Joint.LeftKnee] = left.Knee, [Joint.LeftFoot] = left.Foot,
                [Joint.RightLeg] = right.Leg, [Joint.RightKnee] = right.Knee, [Joint.RightFoot] = right.Foot,
            }) + body.Lift;
        }
        // Two steps in a cycle: the second and the fourth wave are enough.
        var smooth = new float[count];
        Array.Fill(smooth, high.Average());
        foreach (int wave in new[] { 2, 4 })
        {
            float c = 0, s = 0;
            for (int i = 0; i < count; i++) (c, s) = (c + high[i] * Mathf.Cos(Mathf.Tau * wave * i / count), s + high[i] * Mathf.Sin(Mathf.Tau * wave * i / count));
            for (int i = 0; i < count; i++) smooth[i] += (c * Mathf.Cos(Mathf.Tau * wave * i / count) + s * Mathf.Sin(Mathf.Tau * wave * i / count)) * 2 / count;
        }
        return smooth.Select((h, i) => h - high[i]).ToArray();
    }

    private static float Wave(float[] curve, float phase)
    {
        float sum = curve[0];
        for (int k = 1; k < curve.Length; k += 2)
        {
            float at = phase * Mathf.Tau * ((k + 1) / 2);
            sum += curve[k] * Mathf.Cos(at) + (k + 1 < curve.Length ? curve[k + 1] * Mathf.Sin(at) : 0);
        }
        return sum;
    }
}
