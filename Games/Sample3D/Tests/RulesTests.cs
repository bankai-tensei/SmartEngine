using System.Numerics;
using Sample3D.Core;
using SmartEngine.Core;
using SmartEngine.TestKit;

namespace Sample3D.Tests;

public class RulesTests
{
    private static SolidPlacement Floor(float x = 0, float y = 0, float z = 0) => new("island_l", new Vector3(x, y, z));

    private static LevelDef Flat(params SolidPlacement[] more) => new()
    {
        Goal = new Vector3(100, 0, 0),
        KillY = -5,
        Solids = [Floor(), .. more],
    };

    private static readonly Vector2 Right = new(1, 0), Forward = new(0, -1);

    [Fact]
    public void StandsStillOnTheFloor()
    {
        var sim = GameData.Level(Flat());
        sim.RunTicks(60);
        Assert.Equal(Vector3.Zero, sim.State.Player.Position);
        Assert.Equal(0, sim.State.Player.Ground);
    }

    [Fact]
    public void RunsAtRunSpeed_AndFacesTheWayItRuns()
    {
        var sim = GameData.Level(Flat());
        sim.Submit(new MoveInput(new Vector2(5, 0))); // too long: shortened to 1
        sim.RunTicks(30);
        Assert.Equal(Tuning.Body.RunSpeed, sim.State.Player.Velocity.X, 3);
        Assert.InRange(sim.State.Player.Position.X, 2.7f, 3.3f);
        Assert.Equal(-MathF.PI / 2, sim.State.Player.Facing, 3);
        sim.Submit(new MoveInput(Vector2.Zero));
        sim.RunTicks(10);
        Assert.Equal(0, sim.State.Player.Velocity.X);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    public void WallsStopThePlayer_WithoutStoppingTheSlideAlongThem(float x, float z)
    {
        var wall = new Vector3(x, 0, z) * 2;
        var sim = GameData.Level(Flat(new SolidPlacement("crate", wall)));
        sim.Submit(new MoveInput(new Vector2(x, z)));
        sim.RunTicks(60);
        float expected = 2 - 0.6f - Tuning.Body.Radius;
        Assert.Equal(expected, sim.State.Player.Position.X * x + sim.State.Player.Position.Z * z, 3);

        sim.Submit(new MoveInput(Vector2.Normalize(new Vector2(x + z, z + x))));
        sim.RunTicks(10);
        Assert.True(MathF.Abs(sim.State.Player.Position.X * z + sim.State.Player.Position.Z * x) > 0.3f, "slides along the wall");
    }

    [Theory]
    [InlineData(60, 1.9f, 2.3f)] // held
    [InlineData(4, 0.7f, 1.3f)]  // tapped
    public void JumpHeightDependsOnHowLongTheButtonIsHeld(int heldTicks, float min, float max)
    {
        var sim = GameData.Level(Flat());
        sim.RunTicks(5);
        sim.Submit(new JumpInput(true));
        sim.Submit(new JumpInput(false), sim.Tick + heldTicks);
        float top = 0;
        for (int i = 0; i < 60; i++)
        {
            sim.StepOnce();
            top = MathF.Max(top, sim.State.Player.Position.Y);
        }
        Assert.InRange(top, min, max);
        Assert.True(sim.State.Player.OnGround);
    }

    [Fact]
    public void HoldingTheButtonDoesNotJumpAgain()
    {
        var sim = GameData.Level(Flat());
        sim.Submit(new JumpInput(true), 5);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(180));
        Assert.Single(events.OfType<Jumped>());
    }

    [Fact]
    public void JumpStillWorksJustAfterLeavingAnEdge_ButNotLater()
    {
        Assert.True(JumpAfterEdge(4));
        Assert.False(JumpAfterEdge(12));

        static bool JumpAfterEdge(int ticks)
        {
            var sim = GameData.Level(Flat());
            sim.Submit(new MoveInput(Right));
            while (sim.State.Player.OnGround || sim.Tick < 5) sim.StepOnce();
            sim.RunTicks(ticks);
            sim.Submit(new JumpInput(true));
            return SimTest.CollectEvents(sim, () => sim.RunTicks(2)).OfType<Jumped>().Any();
        }
    }

    [Fact]
    public void JumpPressedJustBeforeLanding_IsRemembered()
    {
        var level = Flat();
        level.Start = new Vector3(0, 1, 0);
        var sim = GameData.Level(level);
        while (sim.State.Player.Position.Y > 0.6f) sim.StepOnce();
        sim.Submit(new JumpInput(true));
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(10));
        Assert.Equal(new[] { typeof(Landed), typeof(Jumped) }, events.Select(e => e.GetType()));
    }

    [Fact]
    public void HeadBumpsIntoTheCeiling()
    {
        var sim = GameData.Level(Flat(Floor(y: 3.5f))); // underside at 2.3
        sim.Submit(new JumpInput(true), 5);
        float top = 0;
        for (int i = 0; i < 40; i++)
        {
            sim.StepOnce();
            top = MathF.Max(top, sim.State.Player.Position.Y);
        }
        Assert.Equal(2.3f - Tuning.Body.Height, top, 3);
    }

    [Fact]
    public void FallingFromHighNeverPassesThroughThinPieces()
    {
        var level = Flat();
        level.Solids = [new SolidPlacement("bridge", Vector3.Zero)];
        level.Start = new Vector3(0, 60, 0);
        var sim = GameData.Level(level);
        sim.RunTicks(300);
        Assert.Equal(0, sim.State.Player.Position.Y, 3);
    }

    [Fact]
    public void LiftCarriesThePlayer_UpDownAndSideways()
    {
        var level = Flat();
        level.Solids = [new SolidPlacement("lift", Vector3.Zero, To: new Vector3(4, 3, -2), Seconds: 4)];
        var sim = GameData.Level(level);
        for (int i = 0; i < 480; i++)
        {
            sim.StepOnce();
            Assert.True(sim.State.Player.OnGround, $"tick {sim.Tick}");
            Assert.True(Vector3.Distance(sim.State.Solids[0].Position, sim.State.Player.Position) < 0.01f, $"tick {sim.Tick}");
        }
    }

    [Fact]
    public void LiftPushesAPlayerStandingInItsWay()
    {
        var sim = GameData.Level(Flat(new SolidPlacement("lift", new Vector3(-4, 0.5f, 0), To: new Vector3(1, 0.5f, 0), Seconds: 4)));
        sim.RunTicks(120);
        Assert.Equal(1 + 1.5f + Tuning.Body.Radius, sim.State.Player.Position.X, 2);
    }

    [Fact]
    public void MushroomThrowsThePlayerHigherThanAJump()
    {
        var level = Flat(new SolidPlacement("mushroom", Vector3.Zero));
        level.Start = new Vector3(0, 1.5f, 0);
        var sim = GameData.Level(level);
        float top = 0;
        var events = SimTest.CollectEvents(sim, () =>
        {
            for (int i = 0; i < 60; i++)
            {
                sim.StepOnce();
                top = MathF.Max(top, sim.State.Player.Position.Y);
            }
        });
        Assert.Contains(events, e => e is Bounced);
        Assert.InRange(top, 4.8f, 5.6f);
    }

    [Fact]
    public void CoinIsCollectedOnce()
    {
        var level = Flat();
        level.Coins = [new Vector3(0, 0.8f, 0), new Vector3(3, 0.8f, 0)];
        var sim = GameData.Level(level);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(30));
        Assert.Equal(new CoinCollected(0), Assert.Single(events.OfType<CoinCollected>()));
        Assert.Equal(1, sim.State.CoinsTaken);
    }

    [Fact]
    public void LandingOnAnEnemyDefeatsIt()
    {
        var level = Flat();
        level.Start = new Vector3(0, 3, 0);
        level.Enemies = [new EnemyPlacement(Vector3.Zero, Vector3.Zero, 0)];
        var sim = GameData.Level(level);
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(40));
        Assert.Contains(new EnemyDefeated(0), events);
        Assert.Equal(Tuning.MaxHealth, sim.State.Player.Health);
        Assert.True(sim.State.Player.Velocity.Y > 0, "bounces off");
    }

    [Fact]
    public void TouchingAnEnemyHurtsOnce_ThenEndsTheGameAtZeroHealth_AndRestartWorks()
    {
        var level = Flat();
        level.Solids = [Floor(), new SolidPlacement("crate", new Vector3(2.2f, 0, 0))]; // so the player cannot run past
        level.Enemies = [new EnemyPlacement(new Vector3(1.5f, 0, 0), new Vector3(1.5f, 0, 0), 0)];
        level.Coins = [new Vector3(0, 0.8f, 0)];
        var sim = GameData.Level(level);
        sim.Submit(new MoveInput(Right));
        var events = SimTest.CollectEvents(sim, () => sim.RunTicks(60));
        Assert.Equal(new PlayerHurt(2), Assert.Single(events.OfType<PlayerHurt>()));

        events = SimTest.CollectEvents(sim, () => sim.RunTicks(600));
        Assert.Equal(new[] { 1, 0 }, events.OfType<PlayerHurt>().Select(e => e.Health));
        Assert.Single(events.OfType<GameOver>());
        Assert.Equal(Phase.GameOver, sim.State.Phase);

        sim.Submit(new Restart());
        sim.StepOnce();
        Assert.Equal((Phase.Playing, Tuning.MaxHealth), (sim.State.Phase, sim.State.Player.Health));
        Assert.True(Vector3.Distance(sim.State.Start, sim.State.Player.Position) < 0.1f);
    }

    [Fact]
    public void FallingReturnsToTheLastCheckpoint()
    {
        var level = Flat();
        level.Checkpoints = [new Vector3(0, 0, -3)];
        var sim = GameData.Level(level);
        sim.Submit(new MoveInput(Forward));
        var events = SimTest.CollectEvents(sim, () =>
        {
            while (sim.State.Player.Health == Tuning.MaxHealth && sim.Tick < 600) sim.StepOnce();
        });
        Assert.Equal(new[] { typeof(CheckpointReached), typeof(PlayerFell) }, events.Where(e => e is CheckpointReached or PlayerFell).Select(e => e.GetType()));
        Assert.Equal(new Vector3(0, 0, -3), sim.State.Player.Position);
    }

    [Fact]
    public void InvalidInputIsIgnored()
    {
        var sim = GameData.Level(Flat());
        sim.Submit(new MoveInput(new Vector2(float.NaN, 1)));
        sim.RunTicks(10);
        Assert.Equal(Vector3.Zero, sim.State.Player.Position);
    }
}
