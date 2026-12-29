using System.Collections;
using Godot;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Shaders that stay in memory, and things that are drawn before they are needed.</summary>
public partial class Checker
{
    private IEnumerator Warming()
    {
        const string Path = "res://shaders/near.gdshader";
        ulong id = ViewKit.LoadShader(Path).GetInstanceId();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        yield return null;
        Check(ResourceLoader.HasCached(Path) && ViewKit.LoadShader(Path).GetInstanceId() == id, "A shader stays although nothing uses it.");

        // What the runner does in a harness run.
        int made = 0;
        Runner.Warm("check", [_ => made++]);
        Runner.Warm("check", [_ => made++]);
        Check(made == 1 && !Runner.Warming && Runner.Warmed == 1, $"Made at once, and once per name: {made}.");

        // What it does in a game.
        var world = GetTree().Root.Add(new Node3D());
        var camera = world.Add(new Camera3D { Position = new Vector3(3, 50, 0), RotationDegrees = new Vector3(0, 90, 0) });
        camera.MakeCurrent();
        var errors = new ErrorLog();
        var warmup = new Warmup(world, errors, draws: true);
        var stages = new List<Node3D>();
        var screen = new Control();
        Action<Node3D> thing = stages.Add;
        warmup.Add("a", [thing, thing, s => s.QueueFree()], () => screen);
        warmup.Add("a", [thing], null);
        warmup.Add("b", [thing], null);
        Check(warmup is { Busy: true, Share: 0 } && screen.IsInsideTree(), "It waits for the next frame behind the game's own screen.");
        warmup.Frame();
        Check(stages.Count == 1 && warmup.Share is > 0.3f and < 0.4f, $"One thing in each frame: {stages.Count}, {warmup.Share}.");
        Check(camera.IsPositionInFrustum(stages[0].GlobalPosition), $"It stands in front of the camera: {stages[0].GlobalPosition}.");
        int frames = 1;
        for (; warmup.Busy && frames < 50; frames++)
        {
            yield return null; // also lets the third one remove itself
            warmup.Frame();
        }
        Check(frames < 15 && stages.Count == 3 && !IsInstanceValid(screen), $"Both groups are done, and the cover is gone: {frames} frames, {stages.Count} things.");
        Check(stages.All(s => IsInstanceValid(s) && !s.IsInsideTree()), "What was drawn stays in memory, out of sight.");
        warmup.Add("b", [thing], null);
        Check(!warmup.Busy, "Not again.");
        warmup.Add("c", [thing, thing], null);
        warmup.Frame();
        warmup.Cancel();
        Check(!warmup.Busy && !stages[^1].IsInsideTree(), "Given up when another game begins.");
        Check(errors.Errors.Count == 0, string.Join(", ", errors.Errors));
        world.Free();
        Check(stages.All(s => !IsInstanceValid(s)), "Nothing is left at the end.");
        yield return null;
    }
}
