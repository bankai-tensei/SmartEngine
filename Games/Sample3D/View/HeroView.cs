using Godot;
using Sample3D.Core;
using SmartEngine.Runtime;

namespace Sample3D.View;

/// <summary>The player's model: picks the animation, squashes on landing, blinks after a hit, casts a drop shadow.</summary>
internal sealed class HeroView
{
    private readonly Node3D _node, _model;
    private readonly AnimationPlayer _animation;
    private readonly MeshInstance3D _shadow;
    private Vector3 _previous;
    private float _previousFacing;

    public HeroView(Node root, Player player)
    {
        _node = root.Add(new Node3D(), "Hero");
        _model = _node.AddModel("res://models/hero.glb");
        _animation = _model.FindAnimation()!;
        foreach (var name in new[] { "idle", "run", "fall", "cheer" }) _animation.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
        foreach (var name in _animation.GetAnimationList())
            foreach (var next in _animation.GetAnimationList()) _animation.SetBlendTime(name, next, 0.09);

        // The sun's shadow falls to the side: a spot right below shows where a jump will land.
        _shadow = root.Add(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.01f, RadialSegments = 24, Rings = 0 },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.05f, 0.1f, 0.15f, 0.4f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            },
        }, "DropShadow");
        Snapshot(player);
        Position = _previous;
    }

    /// <summary>Interpolated position of the feet in this frame.</summary>
    public Vector3 Position { get; private set; }

    public void Snapshot(Player player)
    {
        _previous = player.Position.ToGodot();
        _previousFacing = player.Facing;
    }

    /// <summary>After a respawn: do not slide from the old place to the new one.</summary>
    public void Teleport(Player player) => Snapshot(player);

    public void Squash(float amount)
    {
        var tween = _model.CreateTween();
        tween.TweenProperty(_model, "scale", new Vector3(1 + amount, 1 - amount, 1 + amount), 0.05);
        tween.TweenProperty(_model, "scale", Vector3.One, 0.18).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    public void Render(Sample3DState state, float alpha, float towardsCamera)
    {
        var p = state.Player;
        Position = _previous.Lerp(p.Position.ToGodot(), alpha);
        _node.Position = Position;
        float facing = state.Phase == Phase.Cleared ? towardsCamera : Mathf.LerpAngle(_previousFacing, p.Facing, alpha);
        _node.Rotation = new Vector3(0, state.Phase == Phase.Cleared ? Mathf.LerpAngle(_node.Rotation.Y, facing, 0.12f) : facing, 0);
        _node.Visible = p.InvulnerableTicks == 0 || p.InvulnerableTicks / 5 % 2 == 0 || state.Phase != Phase.Playing;

        float speed = new Vector2(p.Velocity.X, p.Velocity.Z).Length();
        string animation = state.Phase == Phase.Cleared && p.OnGround ? "cheer"
            : p.StunTicks > 0 || state.Phase == Phase.GameOver ? "hurt"
            : !p.OnGround ? (p.Velocity.Y > 0 ? "jump" : "fall")
            : speed > 0.4f ? "run" : "idle";
        if (_animation.AssignedAnimation != animation) _animation.Play(animation);
        _animation.SpeedScale = animation == "run" ? 0.4f + speed / Tuning.Body.RunSpeed * 0.8f : 1;

        float? ground = null;
        foreach (var s in state.Solids)
        {
            var (min, max) = (s.Min, s.Max);
            if (Position.X > min.X && Position.X < max.X && Position.Z > min.Z && Position.Z < max.Z && max.Y < Position.Y + 0.3f)
                ground = Mathf.Max(ground ?? max.Y, max.Y);
        }
        _shadow.Visible = ground != null && Position.Y - ground > 0.05f;
        if (ground is { } y) _shadow.Position = new Vector3(Position.X, y + 0.02f, Position.Z);
    }
}
