using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

/// <summary>
/// The logo of SmartEngine as an opening of 4.6 seconds. It is never shown by itself. A game with a menu sets
/// <see cref="MenuOptions.EngineSplash"/>; any other calls <see cref="Show"/>. Pictures of the logo for other uses are in
/// the engine's folder logo/ (<c>smart guide logo</c>).
/// </summary>
public static class EngineSplash
{
    private const float LongestStep = 1 / 30f; // a slow frame, like the first ones, delays the show instead of cutting it

    /// <summary>Lays the opening over everything on the screen. A key, a click or a gamepad button skips it.</summary>
    /// <param name="parent">Any node inside the tree. The opening ends with it.</param>
    /// <param name="finished">Called once when it is over or skipped, while its last picture fades out.</param>
    public static void Show(Node parent, Action? finished = null)
    {
        var tree = parent.GetTree();
        var game = parent.GetViewport();
        var layer = parent.Add(new CanvasLayer { Layer = 120, ProcessMode = Node.ProcessModeEnum.Always }, "EngineSplash");
        // Drawn in the pixels of the window, also in a game that stretches a smaller picture.
        var view = layer.Add(new SubViewport { OwnWorld3D = true, Size = tree.Root.Size, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always });
        var frame = layer.Add(new TextureRect
        {
            Texture = view.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var scene = new SplashScene(view.Add(new Node3D()));
        // Takes the input, so that none of it reaches the game or its menu.
        var cover = layer.Add(new Control { FocusMode = Control.FocusModeEnum.All });
        cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        cover.GrabFocus();

        float time = 0, fade = 0;
        bool over = false, gameDraws = !game.Disable3D;
        game.Disable3D = true; // nobody sees the game's own world meanwhile

        void Finish()
        {
            if (over) return;
            over = true;
            game.Disable3D = !gameDraws;
            cover.QueueFree();
            finished?.Invoke();
        }
        void Frame()
        {
            float seconds = Mathf.Min((float)layer.GetProcessDeltaTime(), LongestStep);
            if (!over)
            {
                if (view.Size != tree.Root.Size) view.Size = tree.Root.Size;
                scene.Show(time);
                time += seconds;
                if (time >= SplashScene.Length) Finish();
                return;
            }
            fade += seconds / 0.35f;
            frame.Modulate = new Color(1, 1, 1, 1 - Mathf.Min(1, fade));
            if (fade >= 1) layer.QueueFree();
        }
        cover.GuiInput += e =>
        {
            cover.AcceptEvent();
            if (e is InputEventKey { Pressed: true, Echo: false } or InputEventMouseButton { Pressed: true } or InputEventJoypadButton { Pressed: true }) Finish();
        };
        layer.TreeExiting += () =>
        {
            tree.ProcessFrame -= Frame;
            if (!over) game.Disable3D = !gameDraws;
        };
        scene.Show(0);
        tree.ProcessFrame += Frame;
    }
}
