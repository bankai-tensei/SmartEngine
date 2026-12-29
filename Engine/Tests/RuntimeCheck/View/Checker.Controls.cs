using System.Collections;
using Godot;
using SmartEngine.Runtime;

namespace RuntimeCheck.View;

/// <summary>Keys and mouse buttons of the 3D controls. Only without a display: they take the mouse pointer.</summary>
public partial class Checker
{
    private IEnumerator Controls()
    {
        if (DisplayServer.GetName() != "headless") yield break;
        static void Hold(Key key, bool pressed)
        {
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = pressed });
            Input.FlushBufferedEvents();
        }
        static bool Near(System.Numerics.Vector2 a, float x, float z) => (a - new System.Numerics.Vector2(x, z)).Length() < 0.001f;
        var world = GetTree().Root.Add(new Node3D());

        var (walk, runs, moves, uses) = (new System.Numerics.Vector2(9, 9), false, 0, 0);
        var person = new FirstPerson(world, Runner.Settings) { Move = (d, run) => (walk, runs, moves) = (d, run, moves + 1), Use = () => uses++ };
        person.ReadInput(0, 0, 0.1f);
        Check(moves == 0, "Standing still sends nothing.");
        Hold(Key.W, true);
        person.ReadInput(0, 0, 0.1f);
        person.ReadInput(0, 0, 0.1f);
        Check(moves == 1 && Near(walk, 0, -1) && !runs, $"W walks towards -Z, sent once: {walk}, {moves}");
        Hold(Key.Shift, true);
        person.ReadInput(Mathf.Pi / 2, 0, 0.1f);
        Check(moves == 2 && Near(walk, -1, 0) && runs, $"Runs where the eyes look: {walk}");
        Hold(Key.Shift, false);
        Hold(Key.W, false);
        person.ReadInput(0, 0, 0.1f);
        Check(moves == 3 && Near(walk, 0, 0), "Stops.");
        var click = new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left };
        person.HandleInput(click, 0, 0);
        person.HandleInput(new InputEventKey { Pressed = true, PhysicalKeycode = Key.E }, 0, 0);
        Check(uses == 2, "A click and E use something.");
        person.HandleInput(new InputEventKey { Pressed = true, PhysicalKeycode = Key.Escape }, 0, 0);
        person.HandleInput(click, 0, 0);
        Check(uses == 2, "The click that takes the pointer back does nothing else.");
        person.HandleInput(click, 0, 0);
        Check(uses == 3, "The next one does.");

        var (move, jump) = (System.Numerics.Vector2.Zero, false);
        var camera = new FollowCamera(world, Vector3.Zero);
        var controls = new ActionControls(camera, Runner.Settings, d => move = d, held => jump = held);
        Hold(Key.D, true);
        Hold(Key.S, true);
        Hold(Key.Space, true);
        controls.Update(0.1f);
        Check(jump && Near(move, MathF.Sqrt(0.5f), MathF.Sqrt(0.5f)), $"Walks aslant, not faster, and jumps: {move}");
        foreach (var key in new[] { Key.D, Key.S, Key.Space }) Hold(key, false);
        controls.Update(0.1f);
        Check(!jump && move == System.Numerics.Vector2.Zero, "Lets go.");
        Input.MouseMode = Input.MouseModeEnum.Visible;
        world.QueueFree();
        yield return null;
    }
}
