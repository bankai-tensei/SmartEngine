using System.Collections;
using Godot;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Which pictures the harness warns about because they show nothing.</summary>
public partial class Checker
{
    private IEnumerator Blank()
    {
        static Color Grey(float level) => Color.Color8((byte)level, (byte)level, (byte)level);
        static Image Paint(Func<int, int, Color> colour, Image.Format format = Image.Format.Rgb8)
        {
            var picture = Image.CreateEmpty(320, 180, false, format);
            for (int y = 0; y < 180; y++)
                for (int x = 0; x < 320; x++) picture.SetPixel(x, y, colour(x, y));
            return picture;
        }
        Check(BlankPicture.Is(Paint((_, _) => Colors.Black)), "Black shows nothing.");
        Check(BlankPicture.Is(Paint((x, y) => Grey(77 + (x + y) % 2), Image.Format.Rgba8)), "Dithering shows nothing.");
        Check(!BlankPicture.Is(Paint((_, y) => Grey(200 + y / 20))), "A sky with a slight gradient is a picture.");
        Check(!BlankPicture.Is(Paint((x, y) => Grey(x is > 100 and < 140 && y > 90 ? 9 : 2))), "A dark scene is a picture.");
        Check(!BlankPicture.Is(Paint((x, _) => x < 160 ? new Color(0.4f, 0.4f, 0.4f) : new Color(0.4f, 0.4f, 0.45f))), "Each colour channel counts.");

        static string Spans(params (double, bool)[] shots) => string.Join(" ", BlankPicture.Spans(shots).Select(s => FormattableString.Invariant($"{s.From}-{s.To}")));
        Check(Spans((0, true), (1, true), (2, true), (3, false), (4, true), (5, false), (6, true), (8, true)) == "0-2 6-8", "Shots in a row are one span, a single one is none.");
        Check(Spans((0, false), (0.5, true), (1, true), (1.4, true), (1.5, false)) == "", "A short fade is normal.");
        Check(Spans((3, true), (3.1, true)) == "3-3.1", "A short film of nothing else is not.");

        if (DisplayServer.GetName() == "headless") yield break;
        // What the screen shows now: a small word on the plain background, also as small as in a film.
        var hud = RuntimeCheckView.Root.FindChildren("*", "Label", owned: false).Cast<Label>().Single();
        yield return null;
        using var word = Picture();
        Check(!BlankPicture.Is(word), "Small text is a picture.");
        word.Resize(160, 90, Image.Interpolation.Bilinear);
        Check(!BlankPicture.Is(word), "Also after making it smaller.");
        hud.Visible = false;
        yield return null;
        using var nothing = Picture();
        Check(BlankPicture.Is(nothing), "The background alone shows nothing.");
        hud.Visible = true;
    }
}
