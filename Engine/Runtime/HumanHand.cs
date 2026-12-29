using Godot;

namespace SmartEngine.Runtime;

/// <summary>Shapes of a hand with finger bones. See <see cref="HumanRig.Hands"/>.</summary>
public enum HandShape
{
    /// <summary>At ease: every finger a little more bent than the one before.</summary>
    Rest,
    Open, Flat, Soft,

    /// <summary>Holds something from below.</summary>
    Cup,

    /// <summary>Before the mouth.</summary>
    Cover,

    /// <summary>At the chin.</summary>
    Chin,
    Grip, Fist, Point,
}
