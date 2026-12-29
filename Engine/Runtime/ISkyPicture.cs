using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>What <see cref="Daylight"/> has to know about a sky.</summary>
internal interface ISkyPicture
{
    /// <summary>Direction towards the sun.</summary>
    Vector3 ToSun { get; }

    ShaderMaterial Material { get; }

    /// <summary>Shader code of <c>vec3 sky_colour(vec3 direction)</c> with the uniforms it reads.</summary>
    string Function { get; }

    /// <summary>Names of those uniforms. <see cref="Material"/> has a value for each.</summary>
    IReadOnlyList<string> Uniforms { get; }

    /// <summary>Nothing is left to be drawn.</summary>
    bool Ready { get; }

    /// <summary>The player has seen this sky already: no need to hide how it appears.</summary>
    bool SameAs(ISkyPicture? other);
}
