using Godot;

namespace SmartEngine.Runtime;

/// <summary>
/// Plays sound files below assets/: <c>runner.Audio.Play("sounds/coin.wav")</c>. Godot reads .wav, .ogg and .mp3; the
/// smart tool converts the other formats (.m4a, .flac...) to .ogg, and they are played by their original name.
/// Whether something loops is decided here, not in Godot's import settings. All volumes are 0 (silent) to 1 (as recorded).
/// <para>In 3D, <see cref="PlayAt"/>, <see cref="PlayOn"/> and <see cref="LoopOn"/> give a sound a place: it gets quieter
/// with the distance to the current camera and is heard from its side. Such a sound belongs to the game: started while the
/// game is paused (also behind the title screen), it is heard once the game goes on.</para>
/// </summary>
public sealed class Audio
{
    /// <summary>Default distance to the camera, in metres, at which a sound in 3D can no longer be heard.</summary>
    public const float DefaultRange = 45;

    private const int MaxSounds = 48;

    // Full volume up to here, so that the hero is not quieter than the rest just because the camera stands behind.
    private const float FullVolumeDistance = 9;

    // Godot's default (1) is hard to hear with a camera behind the hero, where most things are more ahead than aside.
    private const float Panning = 1.5f;

    private const string MusicBus = "Music", SoundBus = "Sounds";

    private readonly Node _node;
    private readonly Dictionary<(string Path, bool Loop), AudioStream> _streams = [];
    private readonly List<Sound> _sounds = [];
    private readonly SortedDictionary<string, int> _played = new(StringComparer.Ordinal);
    private Sound? _music;

    internal Audio(Node root)
    {
        // Keeps running while the game is paused, so that music and menu sounds go on.
        _node = root.Add(new Node { ProcessMode = Node.ProcessModeEnum.Always }, "Audio");
        foreach (var bus in new[] { MusicBus, SoundBus })
        {
            if (AudioServer.GetBusIndex(bus) >= 0) continue;
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, bus);
        }
    }

    /// <summary>Volume of everything, as set by the player.</summary>
    public float MasterVolume { get => BusVolume("Master"); set => SetBusVolume("Master", value); }

    public float MusicVolume { get => BusVolume(MusicBus); set => SetBusVolume(MusicBus, value); }

    public float SoundVolume { get => BusVolume(SoundBus); set => SetBusVolume(SoundBus, value); }

    /// <summary>File of the current music, or null.</summary>
    public string? Music => _music is { Playing: true } ? _music.File : null;

    /// <summary>How often each file was started; written to the harness report, since nobody listens there.</summary>
    public IReadOnlyDictionary<string, int> Played => _played;

    /// <summary>Plays a file once. The result is only needed to stop or change it.</summary>
    /// <param name="pitch">Speed: 2 = one octave higher and twice as fast.</param>
    public Sound Play(string file, float volume = 1, float pitch = 1) => Start(file, false, SoundBus, volume, pitch, 0);

    /// <summary>Plays a file over and over until <see cref="Sound.Stop"/>, e.g. wind or an engine.</summary>
    public Sound Loop(string file, float volume = 1, float pitch = 1, float fadeSeconds = 0) =>
        Start(file, true, SoundBus, volume, pitch, fadeSeconds);

    /// <summary>Plays a file once at a place in the 3D world, e.g. an explosion.</summary>
    /// <param name="range">Distance to the camera, in metres, at which it can no longer be heard.</param>
    public Sound PlayAt(string file, Vector3 position, float volume = 1, float pitch = 1, float range = DefaultRange) =>
        Start3D(file, false, _node, position, volume, pitch, 0, range);

    /// <summary>Plays a file once from a 3D object and moves along with it. Ends early if the object is freed: use
    /// <see cref="PlayAt"/> for the last sound of something that disappears.</summary>
    /// <param name="range">Distance to the camera, in metres, at which it can no longer be heard.</param>
    public Sound PlayOn(string file, Node3D source, float volume = 1, float pitch = 1, float range = DefaultRange) =>
        Start3D(file, false, source, Vector3.Zero, volume, pitch, 0, range);

    /// <summary>Plays a file over and over from a 3D object, moving along with it, until it is stopped or the object is
    /// freed, e.g. a waterfall or an enemy's engine.</summary>
    /// <param name="range">Distance to the camera, in metres, at which it can no longer be heard.</param>
    public Sound LoopOn(string file, Node3D source, float volume = 1, float pitch = 1, float range = DefaultRange, float fadeSeconds = 0) =>
        Start3D(file, true, source, Vector3.Zero, volume, pitch, fadeSeconds, range);

    /// <summary>Loops a file as the music, fading over from the previous one. Does nothing if it is already playing,
    /// so it can be called whenever a screen or level starts.</summary>
    public Sound PlayMusic(string file, float volume = 1, float fadeSeconds = 0.8f)
    {
        if (Music == file) return _music!;
        bool fadeIn = Music != null;
        StopMusic(fadeSeconds);
        return _music = Start(file, true, MusicBus, volume, 1, fadeIn ? fadeSeconds : 0);
    }

    public void StopMusic(float fadeSeconds = 0.8f)
    {
        _music?.Stop(fadeSeconds);
        _music = null;
    }

    /// <summary>Stops everything except the music.</summary>
    public void StopSounds()
    {
        foreach (var s in _sounds.Where(s => s != _music).ToList()) s.Stop();
    }

    public void StopAll()
    {
        StopMusic(0);
        foreach (var s in _sounds.ToList()) s.Stop();
    }

    /// <summary>Freezes the sounds that are playing now. Music goes on, and new sounds (menus) can be played.</summary>
    internal void PauseSounds(bool paused)
    {
        foreach (var s in _sounds) if (s != _music) s.Pause(paused);
    }

    private Sound Start(string file, bool loop, string bus, float volume, float pitch, float fadeSeconds)
    {
        var player = new AudioStreamPlayer { Stream = Load(file, loop), Bus = bus, PitchScale = pitch };
        player.Finished += player.QueueFree;
        _node.AddChild(player);
        return Begin(new Sound(player, file, loop, volume, fadeSeconds));
    }

    private Sound Start3D(string file, bool loop, Node parent, Vector3 position, float volume, float pitch, float fadeSeconds, float range)
    {
        var player = new AudioStreamPlayer3D
        {
            Stream = Load(file, loop), Bus = SoundBus, PitchScale = pitch, Position = position,
            UnitSize = FullVolumeDistance, MaxDistance = range, PanningStrength = Panning,
            // Part of the game's world: Godot holds it while the game is paused. PauseSounds could not, because these
            // only start in the next physics frame, and a pause set before that is forgotten.
            ProcessMode = Node.ProcessModeEnum.Pausable,
        };
        player.Finished += player.QueueFree;
        parent.AddChild(player);
        return Begin(new Sound(player, file, loop, volume, fadeSeconds));
    }

    private Sound Begin(Sound sound)
    {
        _sounds.RemoveAll(s => !s.Playing);
        if (_sounds.Count >= MaxSounds) _sounds.FirstOrDefault(s => !s.Looping)?.Stop();
        _played[sound.File] = _played.GetValueOrDefault(sound.File) + 1;
        sound.Start();
        _sounds.Add(sound);
        return sound;
    }

    private AudioStream Load(string file, bool loop)
    {
        if (_streams.TryGetValue((file, loop), out var stream)) return stream;
        var path = "res://" + file;
        if (Path.GetExtension(file).ToLowerInvariant() is not (".wav" or ".ogg" or ".mp3")) path += ".ogg"; // converted by smart
        if (!ResourceLoader.Exists(path)) throw new FileNotFoundException($"Sound not found: assets/{file} (looked for {path})", file);
        stream = (AudioStream)GD.Load<AudioStream>(path).Duplicate(); // the loaded one is shared
        switch (stream)
        {
            case AudioStreamOggVorbis ogg:
                ogg.Loop = loop;
                break;
            case AudioStreamMP3 mp3:
                mp3.Loop = loop;
                break;
            case AudioStreamWav wav:
                wav.LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled;
                wav.LoopBegin = 0;
                wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
                break;
        }
        return _streams[(file, loop)] = stream;
    }

    // Loudness is felt as roughly the square of the amplitude: with v * v half the slider sounds like half.
    private static float BusVolume(string bus) => Mathf.Sqrt(Mathf.DbToLinear(AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(bus))));

    private static void SetBusVolume(string bus, float volume)
    {
        volume = Mathf.Clamp(volume, 0, 1);
        int index = AudioServer.GetBusIndex(bus);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Mathf.Max(volume * volume, 1e-5f)));
        AudioServer.SetBusMute(index, volume <= 0);
    }
}

/// <summary>One playing sound. Everything here is safe to use after it has ended.</summary>
public sealed class Sound
{
    private readonly AudioStreamPlayer? _flat; // one of these two
    private readonly AudioStreamPlayer3D? _placed;
    private readonly Node _player;
    private readonly float _fadeIn;
    private float _volume, _applied;
    private bool _stopped;
    private Tween? _fade;

    internal Sound(Node player, string file, bool looping, float volume, float fadeIn)
    {
        _player = player;
        _flat = player as AudioStreamPlayer;
        _placed = player as AudioStreamPlayer3D;
        (File, Looping, _volume, _fadeIn) = (file, looping, volume, fadeIn);
    }

    public string File { get; }
    public bool Looping { get; }

    /// <summary>False once it has ended or was stopped (also while fading out).</summary>
    public bool Playing => !_stopped && Alive && (_flat != null ? _flat.Playing || _flat.StreamPaused : _placed!.Playing || _placed.StreamPaused);

    public float Volume
    {
        get => _volume;
        set
        {
            _volume = value;
            if (_stopped || !Alive) return;
            _fade?.Kill();
            Apply(value);
        }
    }

    public float Pitch
    {
        get => !Alive ? 1 : _flat?.PitchScale ?? _placed!.PitchScale;
        set
        {
            if (!Alive) return;
            if (_flat != null) _flat.PitchScale = value;
            else _placed!.PitchScale = value;
        }
    }

    private bool Alive => GodotObject.IsInstanceValid(_player) && !_player.IsQueuedForDeletion();

    /// <summary>Changes the volume over time.</summary>
    public void FadeTo(float volume, float seconds)
    {
        if (_stopped || !Alive) return;
        _volume = volume;
        Fade(volume, seconds);
    }

    public void Stop(float fadeSeconds = 0)
    {
        if (_stopped) return;
        bool playing = Playing;
        _stopped = true;
        if (!Alive) return;
        if (fadeSeconds > 0 && playing) Fade(0, fadeSeconds).TweenCallback(Callable.From(End));
        else End();
    }

    internal void Start()
    {
        Apply(_fadeIn > 0 ? 0 : _volume);
        if (_fadeIn > 0) Fade(_volume, _fadeIn);
        if (_flat != null) _flat.Play();
        else _placed!.Play();
    }

    internal void Pause(bool paused)
    {
        if (!Alive) return;
        if (_flat != null) _flat.StreamPaused = paused; // Godot itself pauses the placed ones, see Start3D
    }

    private Tween Fade(float volume, float seconds)
    {
        _fade?.Kill();
        _fade = _player.CreateTween();
        _fade.TweenMethod(Callable.From<float>(Apply), _applied, volume, seconds);
        return _fade;
    }

    private void Apply(float volume)
    {
        _applied = volume;
        float db = Mathf.LinearToDb(Mathf.Max(volume, 1e-5f));
        if (_flat != null) _flat.VolumeDb = db;
        else (_placed!.VolumeDb, _placed.MaxDb) = (db, Mathf.Min(db, 6)); // MaxDb: coming closer never makes it louder than this
    }

    private void End()
    {
        if (!Alive) return;
        if (_flat != null) _flat.Stop();
        else _placed!.Stop();
        _player.QueueFree();
    }
}
