using System.Numerics;
using SmartEngine.Core.Spatial3D;

namespace SmartEngine.Tests.Spatial;

/// <summary>The parts that games rely on; Games/Sample3D tests the feel in more detail.</summary>
public class CharacterTests
{
    private sealed record Box(Vector3 Min, Vector3 Max) : IBox;

    private static readonly CharacterTuning Tuning = new();
    private static readonly Box Floor = new(new Vector3(-10, -1, -10), new Vector3(10, 0, 10));

    private const float Dt = 1 / 60f;

    private static CharacterBody Standing(params IBox[] boxes)
    {
        var body = new CharacterBody();
        CharacterMotor.Step(body, boxes, Tuning, Dt);
        Assert.True(body.OnGround);
        return body;
    }

    [Fact]
    public void RunsStopsAtAWall_AndFacesTheWay()
    {
        IBox[] boxes = [Floor, new Box(new Vector3(2, 0, -1), new Vector3(3, 2, 1))];
        var body = Standing(boxes);
        CharacterMotor.SetMove(body, new Vector2(3, 0));
        for (int i = 0; i < 60; i++) CharacterMotor.Step(body, boxes, Tuning, Dt);
        Assert.Equal(2 - Tuning.Radius, body.Position.X, 3);
        Assert.Equal(-MathF.PI / 2, body.Facing, 3);
    }

    [Fact]
    public void JumpsAndLandsOnce_WhileTheButtonIsHeld()
    {
        IBox[] boxes = [Floor];
        var body = Standing(boxes);
        CharacterMotor.SetJump(body, true, Tuning);
        int jumped = 0, landed = 0;
        float top = 0;
        for (int i = 0; i < 120; i++)
        {
            var step = CharacterMotor.Step(body, boxes, Tuning, Dt);
            if (step.Jumped) jumped++;
            if (step.Landed) landed++;
            if (step.Landed) Assert.True(step.LandingSpeed > 5);
            top = MathF.Max(top, body.Position.Y);
        }
        Assert.Equal((1, 1), (jumped, landed));
        Assert.InRange(top, 1.9f, 2.3f);
    }

    [Fact]
    public void WithoutControl_TheInputIsIgnored_AndSlidingKeepsTheSpeed()
    {
        IBox[] boxes = [Floor];
        var body = Standing(boxes);
        body.Velocity = new Vector3(5, 0, 0);
        CharacterMotor.SetMove(body, new Vector2(0, 1));
        CharacterMotor.Step(body, boxes, Tuning, Dt, controlled: false, sliding: true);
        Assert.Equal(5, body.Velocity.X);
        Assert.Equal(0, body.Velocity.Z);
    }

    [Fact]
    public void MovingBox_CarriesAndPushes()
    {
        var delta = new Vector3(1, 0.5f, 0);
        var lift = new Box(Floor.Min + delta, Floor.Max + delta);
        var rider = Standing(Floor);
        CharacterMotor.BoxMoved(rider, [lift], 0, delta, Tuning);
        Assert.Equal(delta, rider.Position);

        var wall = new Box(new Vector3(-3, 0, -2), new Vector3(0, 3, 2)); // has moved into the character
        var body = Standing(Floor);
        CharacterMotor.BoxMoved(body, [Floor, wall], 1, new Vector3(0.1f, 0, 0), Tuning);
        Assert.Equal(Tuning.Radius, body.Position.X, 3);
    }

    [Fact]
    public void InvalidInputIsIgnored()
    {
        var body = new CharacterBody { MoveInput = Vector2.UnitX };
        CharacterMotor.SetMove(body, new Vector2(float.NaN, 1));
        Assert.Equal(Vector2.UnitX, body.MoveInput);
    }

    [Theory]
    [InlineData(0f, 1f, 0.5f, 0.5f)]
    [InlineData(0f, 0.2f, 0.5f, 0.2f)]
    [InlineData(3f, -3f, 0.1f, 3.1f)] // the short way round
    public void TurnsTheShortWay(float from, float to, float max, float expected) =>
        Assert.Equal(expected, CharacterMotor.TurnTowards(from, to, max), 3);

    private sealed class Slope(float rise) : ITerrain
    {
        public float Height(float x, float z) => MathF.Max(0, x) * rise;
    }

    private static CharacterBody WalkRight(IBox[] boxes, CharacterTuning tuning, int ticks, ITerrain? terrain = null, Vector3 from = default)
    {
        var body = new CharacterBody { Position = from };
        CharacterMotor.Step(body, boxes, tuning, Dt, terrain: terrain);
        CharacterMotor.SetMove(body, new Vector2(1, 0));
        for (int i = 0; i < ticks; i++) CharacterMotor.Step(body, boxes, tuning, Dt, terrain: terrain);
        return body;
    }

    [Theory]
    [InlineData(0f, 0.2f, false)] // no steps unless asked for
    [InlineData(0.3f, 0.2f, true)]
    [InlineData(0.3f, 0.4f, false)]
    public void WalksUpLowLedgesOnly(float stepHeight, float ledge, bool climbs)
    {
        IBox[] boxes = [Floor, new Box(new Vector3(2, 0, -1), new Vector3(9, ledge, 1))];
        var body = WalkRight(boxes, Tuning with { StepHeight = stepHeight }, 50);
        Assert.Equal(climbs ? ledge : 0, body.Position.Y, 3);
        Assert.Equal(climbs, body.Position.X > 2);
    }

    [Fact]
    public void StepUnderALowCeiling_IsNotTaken()
    {
        IBox[] boxes = [Floor, new Box(new Vector3(2, 0, -1), new Vector3(9, 0.2f, 1)), new Box(new Vector3(2, Tuning.Height + 0.1f, -1), new Vector3(9, 3, 1))];
        var body = WalkRight(boxes, Tuning with { StepHeight = 0.3f }, 50);
        Assert.Equal(2 - Tuning.Radius, body.Position.X, 2);
        Assert.Equal(0, body.Position.Y, 3);
    }

    [Fact]
    public void WalksDownStairs_WithoutLeavingTheGround()
    {
        IBox[] boxes = [Floor, new Box(new Vector3(-9, 0, -1), new Vector3(1, 0.4f, 1)), new Box(new Vector3(1, 0, -1), new Vector3(1.6f, 0.2f, 1))];
        var tuning = Tuning with { StepHeight = 0.3f };
        var body = new CharacterBody { Position = new Vector3(0, 0.4f, 0) };
        CharacterMotor.Step(body, boxes, tuning, Dt);
        CharacterMotor.SetMove(body, new Vector2(1, 0));
        for (int i = 0; i < 40; i++)
        {
            CharacterMotor.Step(body, boxes, tuning, Dt);
            Assert.True(body.OnGround, $"tick {i} at {body.Position}");
        }
        Assert.Equal(0, body.Position.Y, 3);
    }

    [Theory]
    [InlineData(0.5f, true)]
    [InlineData(1.5f, false)]
    public void Terrain_CarriesUpToTheSteepestSlope(float rise, bool climbs)
    {
        var terrain = new Slope(rise);
        var body = WalkRight([], Tuning, 60, terrain, new Vector3(-1, 0, 0));
        Assert.Equal(climbs, body.Position.X > 2);
        Assert.Equal(terrain.Height(body.Position.X, 0), body.Position.Y, 2);
        Assert.Equal(CharacterBody.Terrain, body.Ground);
    }
}
