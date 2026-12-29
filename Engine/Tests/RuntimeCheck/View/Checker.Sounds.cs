using System.Collections;
using Godot;
using RuntimeCheck.Core;
using SmartEngine.Core;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace RuntimeCheck.View;

/// <summary>Sound files, music, sounds in 3D.</summary>
public partial class Checker
{
    private IEnumerator Sounds()
    {
        var audio = Runner.Audio;
        Runner.Paused = true; // the scenario's ticks must not run out while listening
        string[] files = ["sounds/tone.wav", "sounds/tone.ogg", "sounds/tone.mp3", "sounds/tone.m4a"];
        var once = files.Select(f => audio.Play(f)).ToList();
        var loops = files.Select(f => audio.Loop(f, 0.5f)).ToList();
        Check(once.Concat(loops).All(s => s.Playing), "All sounds start.");
        yield return 900; // the files are 0.25 s long
        Check(once.All(s => !s.Playing), $"Ends by itself: {string.Join(", ", once.Where(s => s.Playing).Select(s => s.File))}");
        Check(loops.All(s => s.Playing), $"Loops: {string.Join(", ", loops.Where(s => !s.Playing).Select(s => s.File))}");
        once[0].Volume = 0.3f; // allowed after the end
        once[0].Stop();

        loops[0].Volume = 0.25f;
        Check(loops[0].Volume == 0.25f, "Volume of one sound.");
        loops[1].Stop();
        Check(!loops[1].Playing, "Stops.");
        loops[2].Stop(0.1f);
        Runner.Paused = false;
        Runner.Paused = true;
        Check(loops[0].Playing, "A paused loop counts as playing.");
        audio.StopSounds();
        yield return 200;
        Check(loops.All(s => !s.Playing), "Stops all.");
        Check(audio.Played["sounds/tone.m4a"] == 2, "Counts what was played.");

        var music = audio.PlayMusic("sounds/tone.mp3");
        Check(audio.PlayMusic("sounds/tone.mp3") == music, "The same music goes on.");
        audio.StopSounds();
        Check(music.Playing, "StopSounds leaves the music alone.");
        audio.PlayMusic("sounds/tone.ogg", fadeSeconds: 0.1f);
        Check(audio.Music == "sounds/tone.ogg" && !music.Playing, "Other music takes over.");
        audio.StopMusic(0);
        Check(audio.Music == null, "The music stops.");

        Runner.Settings.Set("masterVolume", 0.5f);
        Check(Mathf.Abs(audio.MasterVolume - 0.5f) < 0.01f, "The volume setting applies.");
        Runner.Settings.Set("masterVolume", 0);
        Check(AudioServer.IsBusMute(0), "Volume 0 is silent.");
        Runner.Settings.Set("masterVolume", 1);
        Check(!AudioServer.IsBusMute(0), "Volume 1 is not.");
        try
        {
            audio.Play("sounds/nothing.m4a");
            Check(false, "A missing file is an error.");
        }
        catch (FileNotFoundException)
        {
        }
        Runner.Paused = false;
    }

    /// <summary>Sounds in 3D, measured at the output: louder nearby, on the side they come from, moving along.</summary>
    private IEnumerator PlacedSounds()
    {
        var audio = Runner.Audio;
        int bus = AudioServer.GetBusIndex("Sounds");
        (float Left, float Right) Heard() => (AudioServer.GetBusPeakVolumeLeftDb(bus, 0), AudioServer.GetBusPeakVolumeRightDb(bus, 0));
        var world = GetTree().Root.Add(new Node3D { ProcessMode = ProcessModeEnum.Always });
        world.Add(new Camera3D()).MakeCurrent(); // at the origin, looking along -Z
        var source = world.Add(new Node3D { Position = new Vector3(0, 0, -5) });
        Runner.Paused = true;
        var loop = audio.LoopOn("sounds/tone.wav", source, range: 40);
        yield return 400;
        Check(loop.Playing && Heard().Left < -80, "Silent when started while the game is paused.");
        Runner.Paused = false;
        yield return 400;
        var near = Heard();
        source.Position = new Vector3(0, 0, -30);
        yield return 400;
        var far = Heard();
        source.Position = new Vector3(0, 0, -60);
        yield return 400;
        var gone = Heard();
        source.Position = new Vector3(-6, 0, 0);
        yield return 400;
        var left = Heard();
        source.Position = new Vector3(6, 0, 0);
        yield return 400;
        var right = Heard();
        GD.Print($"heard: near {near}, far {far}, out of range {gone}, left {left}, right {right}");
        Check(near.Left > -40 && near.Left - far.Left > 6 && far.Left > -80, "Quieter with the distance.");
        Check(gone.Left < -80, "Silent out of range.");
        Check(left.Left - left.Right > 3 && right.Right - right.Left > 3, "Heard from its side.");

        Runner.Paused = true;
        yield return 400;
        Check(loop.Playing && Heard().Left < -80, "Silent while the game is paused.");
        Runner.Paused = false;
        yield return 400;
        Check(Heard().Right > -60, "Goes on after the pause.");

        var once = audio.PlayAt("sounds/tone.ogg", new Vector3(0, 0, -5));
        var riding = audio.PlayOn("sounds/tone.mp3", source);
        Check(once.Playing && riding.Playing, "Plays at a place and on an object.");
        yield return 900;
        Check(!once.Playing && !riding.Playing && loop.Playing, "Only the loop goes on.");
        source.Free();
        Check(!loop.Playing, "Ends with its object.");
        loop.Volume = 0.5f; // allowed after the end
        loop.Stop(1);
        world.QueueFree();
    }
}
