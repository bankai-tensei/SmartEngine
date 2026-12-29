using System.Numerics;
using SmartEngine.Core;
using SmartEngine.Core.Spatial3D;

namespace Sample3D.Core;

/// <summary>Everything that decides how the game feels. Metres and seconds.</summary>
public static class Tuning
{
    public const int TicksPerSecond = 60;
    public const float Dt = 1f / TicksPerSecond;

    public static readonly CharacterTuning Body = new()
    {
        Radius = 0.35f, Height = 1.4f,
        RunSpeed = 6.5f, GroundAcceleration = 60, AirAcceleration = 28, TurnRate = 14,
        JumpSpeed = 11, JumpCutSpeed = 4.5f, RiseGravity = 28, FallGravity = 42, MaxFallSpeed = 24,
        CoyoteTicks = 6, JumpBufferTicks = 8,
    };

    public const int MaxHealth = 3;

    public const float EnemyRadius = 0.45f;
    public const float EnemyHeight = 0.75f;
    public const float StompBounce = 9.5f;
    public const float KnockbackSpeed = 7f;
    public const float KnockbackLift = 6f;
    public const int StunTicks = 18;
    public const int InvulnerableTicks = 90;

    public const float CoinReach = 0.95f;
    public const float CheckpointReach = 1.3f;
    public const float GoalReach = 1.2f;
}

public sealed class Sample3DRules : IGameRules<Sample3DState>
{
    public void Apply(Sample3DState state, ICommand command, SimContext ctx)
    {
        var p = state.Player;
        switch (command)
        {
            case MoveInput move:
                CharacterMotor.SetMove(p, move.Direction);
                break;
            case JumpInput jump:
                CharacterMotor.SetJump(p, jump.Held, Tuning.Body);
                break;
            case Restart:
                Reset(state);
                ctx.Emit(new Restarted());
                break;
        }
    }

    public void Step(Sample3DState state, SimContext ctx)
    {
        state.Clock++;
        MoveSolids(state);
        MoveEnemies(state);
        MovePlayer(state, ctx);
        if (state.Phase == Phase.Playing) Touch(state, ctx);
    }

    /// <summary>Puts everything that can change back to its starting value; the held input stays.</summary>
    public static void Reset(Sample3DState state)
    {
        state.Phase = Phase.Playing;
        state.Clock = 0;
        state.Checkpoint = -1;
        foreach (var s in state.Solids) s.Position = s.From;
        foreach (var c in state.Coins) c.Taken = false;
        foreach (var e in state.Enemies)
        {
            e.Position = e.From;
            e.Returning = e.Defeated = false;
        }
        state.Player = new Player
        {
            Position = state.Start,
            Health = Tuning.MaxHealth,
            MoveInput = state.Player.MoveInput,
            JumpHeld = state.Player.JumpHeld,
        };
    }

    // ---------------------------------------------------------------- world

    /// <summary>Where a moving solid is at <paramref name="clock"/>: eased at both ends.</summary>
    private static Vector3 PathPosition(Solid s, long clock)
    {
        float t = clock % s.PeriodTicks / (float)s.PeriodTicks * 2;
        if (t > 1) t = 2 - t;
        return Vector3.Lerp(s.From, s.To!.Value, t * t * (3 - 2 * t));
    }

    private static void MoveSolids(Sample3DState state)
    {
        for (int i = 0; i < state.Solids.Count; i++)
        {
            var s = state.Solids[i];
            if (s.To == null) continue;
            var delta = PathPosition(s, state.Clock) - s.Position;
            s.Position += delta;
            CharacterMotor.BoxMoved(state.Player, state.Solids, i, delta, Tuning.Body);
        }
    }

    private static void MoveEnemies(Sample3DState state)
    {
        foreach (var e in state.Enemies)
        {
            if (e.Defeated) continue;
            var target = e.Returning ? e.From : e.To;
            var way = target - e.Position;
            float step = e.Speed * Tuning.Dt, distance = way.Length();
            if (distance <= step)
            {
                e.Position = target;
                e.Returning = !e.Returning;
            }
            else
            {
                e.Position += way / distance * step;
            }
        }
    }

    // ---------------------------------------------------------------- player

    private static void MovePlayer(Sample3DState state, SimContext ctx)
    {
        var p = state.Player;
        if (p.InvulnerableTicks > 0) p.InvulnerableTicks--;
        if (p.StunTicks > 0) p.StunTicks--;
        bool stunned = p.StunTicks > 0;
        var from = p.Position;
        var step = CharacterMotor.Step(p, state.Solids, Tuning.Body, Tuning.Dt, controlled: state.Phase == Phase.Playing && !stunned, sliding: stunned);
        if (step.Jumped) ctx.Emit(new Jumped(from));
        if (step.Landed) ctx.Emit(new Landed(p.Position, step.LandingSpeed));
        if (p.OnGround && state.Solids[p.Ground].Bounce > 0)
        {
            ctx.Emit(new Bounced(p.Ground));
            p.Velocity = p.Velocity with { Y = state.Solids[p.Ground].Bounce };
            p.Ground = -1;
        }
    }

    // ---------------------------------------------------------------- touching things

    private static void Touch(Sample3DState state, SimContext ctx)
    {
        var p = state.Player;
        if (p.Position.Y < state.KillY)
        {
            p.Health--;
            ctx.Emit(new PlayerFell(p.Health));
            p.Position = state.Checkpoint >= 0 ? state.Checkpoints[state.Checkpoint] : state.Start;
            p.Velocity = Vector3.Zero;
            p.InvulnerableTicks = Tuning.InvulnerableTicks;
            EndIfDead(state, ctx);
            return;
        }

        var middle = p.Position + new Vector3(0, Tuning.Body.Height / 2, 0);
        for (int i = 0; i < state.Coins.Count; i++)
        {
            var coin = state.Coins[i];
            if (coin.Taken || Vector3.Distance(coin.Position, middle) > Tuning.CoinReach) continue;
            coin.Taken = true;
            ctx.Emit(new CoinCollected(i));
        }
        for (int i = state.Checkpoint + 1; i < state.Checkpoints.Count; i++)
        {
            if (Vector3.Distance(state.Checkpoints[i], p.Position) > Tuning.CheckpointReach) continue;
            state.Checkpoint = i;
            ctx.Emit(new CheckpointReached(i));
        }
        for (int i = 0; i < state.Enemies.Count; i++) TouchEnemy(state, i, ctx);

        if (state.Phase == Phase.Playing && Vector3.Distance(state.Goal, p.Position) <= Tuning.GoalReach)
        {
            state.Phase = Phase.Cleared;
            ctx.Emit(new LevelCleared(state.CoinsTaken, state.Clock));
        }
    }

    private static void TouchEnemy(Sample3DState state, int index, SimContext ctx)
    {
        var p = state.Player;
        var e = state.Enemies[index];
        if (e.Defeated) return;
        var away = p.Position - e.Position;
        float reach = Tuning.Body.Radius + Tuning.EnemyRadius;
        if (MathF.Abs(away.X) >= reach || MathF.Abs(away.Z) >= reach || away.Y >= Tuning.EnemyHeight || away.Y <= -Tuning.Body.Height) return;

        if (p.Velocity.Y < 0 && away.Y > Tuning.EnemyHeight * 0.4f)
        {
            e.Defeated = true;
            p.Velocity = p.Velocity with { Y = Tuning.StompBounce };
            ctx.Emit(new EnemyDefeated(index));
        }
        else if (p.InvulnerableTicks == 0)
        {
            p.Health--;
            p.InvulnerableTicks = Tuning.InvulnerableTicks;
            p.StunTicks = Tuning.StunTicks;
            var push = new Vector2(away.X, away.Z);
            push = push.LengthSquared() > 1e-6f ? Vector2.Normalize(push) : Vector2.UnitY;
            p.Velocity = new Vector3(push.X * Tuning.KnockbackSpeed, Tuning.KnockbackLift, push.Y * Tuning.KnockbackSpeed);
            p.Ground = -1;
            ctx.Emit(new PlayerHurt(p.Health));
            EndIfDead(state, ctx);
        }
    }

    private static void EndIfDead(Sample3DState state, SimContext ctx)
    {
        if (state.Player.Health > 0) return;
        state.Phase = Phase.GameOver;
        ctx.Emit(new GameOver());
    }
}
