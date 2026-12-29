using Godot;
using SampleAnime.Core;
using SmartEngine.Runtime;

namespace SampleAnime.View;

/// <summary>Sena (星名), the engine's own character: how she moves, what her face shows and where she looks.</summary>
public sealed class Sena
{
    /// <summary>Seconds she stands still before she turns to whoever is watching.</summary>
    private const float Patience = 2.5f;

    private readonly ToonCharacter _girl;
    private readonly HumanMotion _motion;
    private float _stands, _shows, _hurt;
    private bool _speaks;

    public Sena(Node3D node)
    {
        Node = node;
        _girl = ToonCharacter.Add(node, "res://models/sena.glb", ToonCharacterOptions.Drawn);
        _motion = new HumanMotion(_girl.Rig);
    }

    public Node3D Node { get; }

    private HumanMood Mood { set { if (_girl.Face is { } face && face.Mood != value) face.Mood = value; } }

    public void Show(Emote emote)
    {
        var (gesture, mood, speaks) = emote switch
        {
            Emote.Wave => (HumanGesture.Wave, HumanMood.Smile, true),
            Emote.Talk => (HumanGesture.Talk, HumanMood.Calm, true),
            Emote.Cheer => (HumanGesture.Cheer, HumanMood.Laugh, false),
            Emote.Laugh => (HumanGesture.Laugh, HumanMood.Laugh, false),
            Emote.Bow => (HumanGesture.Bow, HumanMood.Smile, false),
            Emote.Think => (HumanGesture.Think, HumanMood.Serious, false),
            Emote.Surprise => (HumanGesture.Surprise, HumanMood.Surprise, false),
            Emote.Sad => (HumanGesture.Sad, HumanMood.Sad, false),
            _ => (HumanGesture.Angry, HumanMood.Angry, true),
        };
        _shows = _motion.Play(gesture);
        _speaks = speaks;
        _stands = Patience;
        Mood = mood;
    }

    public void Landed(float speed) => _hurt = speed > 11 ? 0.9f : 0;

    /// <param name="watcher">Where the camera is.</param>
    public void Update(float seconds, Vector3 velocity, bool onGround, Vector3 watcher)
    {
        float speed = new Vector2(velocity.X, velocity.Z).Length();
        bool stands = onGround && speed < 0.3f;
        _stands = stands ? _stands + seconds : 0;
        _hurt -= seconds;
        _shows = stands ? _shows - seconds : 0;
        bool shows = _shows > 0;
        if (!shows) Mood = _hurt > 0 ? HumanMood.Pain : !onGround || _stands > Patience ? HumanMood.Smile : HumanMood.Calm;

        _motion.LookAt = _stands >= Patience ? watcher : null;
        // She stops speaking a little before the hand comes down.
        _motion.Talking = shows && _speaks && _shows > 0.5f;
        if (_girl.Face is { } face) face.Talking = _motion.Talking;
        _motion.Update(seconds, speed, onGround, velocity.Y, Node.Rotation.Y);
        _girl.Update(seconds);
    }
}
