using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>Finds pictures that show nothing: practically a single colour. That can be intended (a fade to black), so the
/// harness only warns.</summary>
internal static class BlankPicture
{
    /// <summary>How far, of 255, a colour may be from that of the first pixel: hides dithering, but nothing that can be seen.</summary>
    private const int Tolerance = 3;

    /// <summary>A film may be blank for less than this without a warning: a cut, a flash, the middle of a fade.</summary>
    private const double Seconds = 1;

    /// <summary>One pixel that differs is enough to say no, because small text covers very few and a dark scene differs little.
    /// So this ends at once for nearly every picture.</summary>
    public static bool Is(Image picture)
    {
        if (picture.GetFormat() != Image.Format.Rgb8)
        {
            using var copy = (Image)picture.Duplicate();
            copy.Convert(Image.Format.Rgb8);
            return Is(copy);
        }
        var data = picture.GetData();
        for (int i = 3; i < data.Length; i++)
            if (Math.Abs(data[i] - data[i % 3]) > Tolerance) return false;
        return true;
    }

    /// <summary>From when to when a film is blank. Short spans are left out, unless there is nothing else in the film.</summary>
    public static IEnumerable<(double From, double To)> Spans(IReadOnlyList<(double Seconds, bool Blank)> shots)
    {
        for (int i = 0; i < shots.Count; i++)
        {
            if (!shots[i].Blank) continue;
            int first = i;
            while (i + 1 < shots.Count && shots[i + 1].Blank) i++;
            var (from, to) = (shots[first].Seconds, shots[i].Seconds);
            if (to - from >= Seconds || i - first + 1 == shots.Count) yield return (from, to);
        }
    }
}
