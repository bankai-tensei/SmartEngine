namespace SmartEngine.Runtime.Internal;

/// <summary>Parts that several shaders of the engine contain.</summary>
internal static class ShaderCode
{
    /// <summary><c>float hash(vec2)</c>: a random number, the same for the same place. <c>float value(vec2)</c>: soft patches
    /// about 1 wide. Both 0..1.</summary>
    public const string Noise = """

        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float value(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + 1.0), f.x), f.y);
        }

        """;
}
