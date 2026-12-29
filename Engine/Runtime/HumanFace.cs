using Godot;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Runtime;

public enum HumanMood { Calm, Smile, Laugh, Serious, Surprise, Sad, Angry, Pain, Closed }

/// <summary>
/// Moods, blinking and speaking of a <see cref="ToonCharacter"/> whose eyes, brows and mouths were drawn as pictures
/// (faces/&lt;name&gt;/, see <c>smart guide anime</c>). They are laid over the face from the front: the model needs neither bones
/// nor shapes for that.
/// </summary>
public sealed class HumanFace
{
    /// <summary>Seconds of a blink: half closed, closed, half open. And how long the brows take to a new mood.</summary>
    private const float Closing = 0.045f, Shut = 0.075f, Opening = 0.055f, BrowSeconds = 0.13f;

    /// <summary>Seconds for which something new in the face is drawn on top as well (Toon.Fresh): a few pictures.</summary>
    private const float FreshSeconds = 0.08f;

    /// <summary>Seconds a big laugh or a surprise stays on a face that no longer speaks.</summary>
    private const float Fades = 1.3f;

    private readonly IReadOnlyList<ShaderMaterial> _skins;
    private readonly FaceSheet _sheet;
    private readonly RandomNumberGenerator _dice = new();
    private HumanMood _asked, _mood, _shown;
    private string _eyes = "calm", _brows = "calm", _mouth = "calm";
    private float _quiet, _fresh, _blink = -1, _next = 2.2f, _browNew = 1, _syllable;
    private bool _again;

    internal HumanFace(IReadOnlyList<ShaderMaterial> skins, FaceSheet sheet, string name)
    {
        (_skins, _sheet) = (skins, sheet);
        _dice.Seed = name.Aggregate(17ul, (sum, c) => sum * 31 + c); // not everybody blinks at once
        Set("faces", sheet.Picture);
        foreach (var name_ in new[] { FaceSheet.Eyes, FaceSheet.Brows, FaceSheet.Mouth })
        {
            if (sheet.Part(name_) is not { } part) continue;
            Set(name_ + "_place", new Vector4(part.Place.Position.X, part.Place.Position.Y, part.Place.Size.X, part.Place.Size.Y));
            Set(name_ + "_scale", part.Size / part.Place.Size);
            Set(name_ + "_now", At(name_, "calm"));
        }
        Set("alive", true);
    }

    public HumanMood Mood
    {
        get => _asked;
        set
        {
            _quiet = 0;
            Wear(_asked = value);
        }
    }

    /// <summary>The mouth moves.</summary>
    public bool Talking { get; set; }

    private void Wear(HumanMood mood)
    {
        if (_mood == mood) return;
        _mood = mood;
        Set("brows_before", At(FaceSheet.Brows, _brows));
        Set("brows_now", At(FaceSheet.Brows, _brows = NameOf(mood)));
        Set("brows_new", _browNew = 0);
        // The eyes change behind closed lids; only a surprise opens them at once.
        if (mood == HumanMood.Surprise) (_shown, _blink) = (mood, -1);
        else if (_blink < 0) _blink = 0;
        _syllable = 0;
    }

    /// <summary>Call every frame. <see cref="ToonCharacter.Update"/> does it.</summary>
    public void Update(float seconds)
    {
        if (_browNew < 1) Set("brows_new", Mathf.SmoothStep(0, 1, _browNew = Mathf.Min(1, _browNew + seconds / BrowSeconds)));
        // Nobody holds a big laugh or wide open eyes for long.
        _quiet = Talking ? 0 : _quiet + seconds;
        if (_quiet > Fades && _mood is HumanMood.Laugh or HumanMood.Surprise && _quiet > Fades) Wear(_mood == HumanMood.Laugh ? HumanMood.Smile : HumanMood.Calm);
        if (_fresh > 0 && (_fresh -= seconds) <= 0) Set("fresh", false);
        Blink(seconds);
        Speak(seconds);
    }

    /// <summary>Moods in which the eyes are shut already.</summary>
    private static bool IsShut(HumanMood mood) => mood is HumanMood.Laugh or HumanMood.Closed or HumanMood.Pain;

    private void Blink(float seconds)
    {
        bool shut = IsShut(_shown);
        if (_blink < 0 && !shut && (_next -= seconds) <= 0) _blink = 0;
        if (_blink >= 0)
        {
            _blink += seconds;
            if (_blink >= Closing) _shown = _mood;
            if (_blink >= Closing + Shut + Opening)
            {
                _blink = -1;
                // Now and then twice in a row.
                _again = !_again && _dice.Randf() < 0.16f;
                _next = _again ? 0.10f : _dice.RandfRange(1.8f, 5.2f);
            }
        }
        string eyes = _shown == HumanMood.Closed ? "shut" : NameOf(_shown);
        if (_blink >= 0)
            eyes = _blink < Closing ? shut ? eyes : "half" : shut || IsShut(_shown) ? eyes : _blink < Closing + Shut ? "shut" : "half";
        if (eyes == _eyes) return;
        _eyes = eyes;
        Change(FaceSheet.Eyes, eyes);
    }

    /// <summary>Another shape of the mouth about ten times a second, as in hand-drawn films. Between the words it closes.</summary>
    private void Speak(float seconds)
    {
        string mouth = _mouth, rest = NameOf(_mood);
        if (!Talking) (mouth, _syllable) = (rest, 0);
        else if ((_syllable -= seconds) <= 0)
        {
            string[] shapes = _mood switch
            {
                HumanMood.Smile => ["grin", "i", "a", "smile", "o", "grin"],
                HumanMood.Laugh => ["laugh", "grin", "laugh", "a"],
                HumanMood.Surprise => ["surprise", "a", "o", "a", "surprise"],
                HumanMood.Pain => ["pain", "i", "pain", "a"],
                HumanMood.Angry => ["a", "angry", "i", "a", "o"],
                _ => ["a", "i", "o", "a", rest, "i"],
            };
            for (int tries = 0; tries < 4 && (mouth = shapes[_dice.RandiRange(0, shapes.Length - 1)]) == _mouth; tries++) { }
            _syllable = mouth == rest ? _dice.RandfRange(0.06f, 0.16f) : _dice.RandfRange(0.07f, 0.12f);
        }
        if (mouth == _mouth) return;
        _mouth = mouth;
        Change(FaceSheet.Mouth, mouth);
    }

    private void Change(string part, string shape)
    {
        Set(part + "_now", At(part, shape));
        Set("fresh", true);
        _fresh = FreshSeconds;
    }

    private static string NameOf(HumanMood mood) => mood == HumanMood.Closed ? "calm" : mood.ToString().ToLowerInvariant();

    /// <summary>Below 0: nothing is laid over the model. A shape without a picture is that of the calm face.</summary>
    private Vector2 At(string part, string shape) =>
        _sheet.Part(part) is not { } p ? -Vector2.One : p.Shapes.TryGetValue(shape, out var at) || p.Shapes.TryGetValue("calm", out at) ? at : -Vector2.One;

    private void Set(string name, Variant value)
    {
        foreach (var skin in _skins) skin.SetShaderParameter(name, value);
    }
}
