using System.Collections;
using Godot;
using SmartEngine.Runtime;

namespace RuntimeCheck.View;

/// <summary>The engine's logo as an opening.</summary>
public partial class Checker
{
    private bool SplashShows => GetTree().Root.FindChildren("EngineSplash*", owned: false).Any(n => !Closing(n));

    private IEnumerator Splash()
    {
        var game = GetTree().Root;
        Runner.Open();
        Check(!SplashShows && Shows("Check"), "Without the option the game begins with the title screen.");
        Choose("New Game");
        yield return null;

        RuntimeCheckView.Splash = true;
        Runner.NewGame("default");
        Runner.Open();
        Check(SplashShows && Runner.Paused && game.Disable3D && !Shows("Check"), "The opening comes before the title screen.");
        int frames = 0;
        for (; !Shows("Check") && frames < 400; frames++)
        {
            if (frames == 50 && DisplayServer.GetName() != "headless")
            {
                using var picture = Picture();
                var page = picture.GetPixel(picture.GetWidth() / 2 + 7, 23);
                Check(page.R > 0.8f && page.B > 0.8f, $"The bright page is on the screen: {page}.");
            }
            yield return null;
        }
        Check(frames is > 250 and < 300, $"It lasts 4.6 seconds: {frames} frames.");
        Check(!game.Disable3D, "The game draws again.");
        for (int i = 0; i < 30; i++) yield return null;
        Check(!SplashShows && Shows("Check"), "It is gone after fading out.");
        Choose("New Game");
        yield return null;

        // Without a menu. A key skips it and does not reach the game.
        int finished = 0;
        EngineSplash.Show(RuntimeCheckView.Root, () => finished++);
        yield return null;
        Press(Key.Space);
        yield return null;
        Check(finished == 1 && !game.Disable3D, $"A key ends it: {finished}.");
        for (int i = 0; i < 30; i++) yield return null;
        Check(finished == 1 && !SplashShows, "It ends once.");

        // The game may end first.
        EngineSplash.Show(RuntimeCheckView.Root, () => finished++);
        yield return null;
        RuntimeCheckView.Splash = false;
        Runner.NewGame("default");
        yield return null;
        yield return null;
        Check(finished == 1 && !SplashShows && !game.Disable3D, "It goes away with its node.");
    }
}
