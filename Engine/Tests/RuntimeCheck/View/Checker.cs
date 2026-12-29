using System.Collections;
using Godot;
using RuntimeCheck.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Runs the checks step by step; each yield waits for the next frame. An exception fails the run.</summary>
public partial class Checker : Node
{
    private IEnumerator _steps = null!;
    private bool _done;

    public GameRunner<RuntimeCheckState> Runner { get; init; } = null!;

    public override void _Ready() => _steps = All();

    public override void _Process(double delta)
    {
        if (_done) return;
        try
        {
            _done = !_steps.MoveNext();
        }
        catch (Exception ex)
        {
            _done = true;
            GD.PushError($"CHECK FAILED: {ex}");
        }
    }

    public override void _ExitTree()
    {
        if (!_done) GD.PushError("CHECK FAILED: the scenario ended before the checks.");
    }

    private IEnumerator All()
    {
        foreach (var part in new[] { Sounds(), PlacedSounds(), Controls(), Menu(), OwnLook(), Sea(), Anime(), Drawings(), People(), Faces(), Effects(), Splash(), Blank(), Warming() })
        {
            while (part.MoveNext())
            {
                yield return null;
                // The sound driver runs in real time, the frames as fast as they can.
                var until = Time.GetTicksMsec() + (ulong)(part.Current as int? ?? 0);
                while (Time.GetTicksMsec() < until)
                {
                    OS.DelayMsec(Runner.Paused ? 5 : 50); // each frame of the running game uses up a tick
                    yield return null;
                }
            }
        }
        GD.Print("checks done");
    }

    private static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException(what);
    }
}
