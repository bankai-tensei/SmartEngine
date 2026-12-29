using Godot;

namespace SmartEngine.Runtime;

/// <summary>Short bursts of small balls in 3D: dust, sparkles, drops.</summary>
public sealed class Effects
{
    private readonly Node3D _root;
    private uint _seed;

    public Effects(Node root) => _root = root.Add(new Node3D(), "Effects");

    /// <param name="speed">Metres per second at the start, mostly upwards.</param>
    /// <param name="size">Radius of the largest balls.</param>
    public void Burst(Vector3 at, Color color, int count, float speed, float size, float seconds, float gravity = 9, bool glow = false)
    {
        var shrink = new Curve();
        shrink.AddPoint(new Vector2(0, 1));
        shrink.AddPoint(new Vector2(1, 0));
        var material = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f };
        if (glow)
        {
            material.EmissionEnabled = true;
            material.Emission = color;
            material.EmissionEnergyMultiplier = 1.5f;
        }
        var particles = _root.Add(new CpuParticles3D
        {
            Position = at,
            Amount = count,
            Lifetime = seconds,
            OneShot = true,
            Explosiveness = 1,
            UseFixedSeed = true,
            Seed = ++_seed,
            Mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 10, Rings = 5, Material = material },
            Direction = Vector3.Up,
            Spread = 75,
            InitialVelocityMin = speed * 0.5f,
            InitialVelocityMax = speed,
            Gravity = new Vector3(0, -gravity, 0),
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1,
            ScaleAmountCurve = shrink,
        });
        particles.Finished += particles.QueueFree;
        particles.Emitting = true;
    }
}
