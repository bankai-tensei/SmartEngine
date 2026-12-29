using SmartEngine.Core;

namespace SmartEngine.Tests.Core;

public class RngTests
{
    [Fact]
    public void Xoshiro_MatchesReferenceImplementation()
    {
        // Reference xoshiro256** output for state {1, 2, 3, 4}.
        var rng = new Rng(new RngState(1, 2, 3, 4));
        Assert.Equal(11520UL, rng.NextULong());
        Assert.Equal(0UL, rng.NextULong());
        Assert.Equal(1509978240UL, rng.NextULong());
        Assert.Equal(1215971899390074240UL, rng.NextULong());
    }

    [Fact]
    public void Seeding_UsesSplitMix64()
    {
        // SplitMix64 reference outputs for seed 0 become the initial state.
        var state = new Rng(0).State;
        Assert.Equal(0xE220A8397B1DCDAFUL, state.S0);
        Assert.Equal(0x6E789E6AA1B965F4UL, state.S1);
    }

    [Fact]
    public void FixedSeed_SequenceIsPinned()
    {
        var rng = new Rng(12345);
        var values = new[] { rng.NextInt(100), rng.NextInt(100), rng.NextInt(100), rng.NextInt(100), rng.NextInt(100) };
        Assert.Equal(PinnedSeed12345, values);
    }

    // Changing these values breaks every saved game, replay and pinned digest: only update on purpose.
    private static readonly int[] PinnedSeed12345 = { 74, 13, 96, 4, 55 };

    [Fact]
    public void State_RoundTripContinuesSequence()
    {
        var a = new Rng(99);
        a.NextULong();
        var saved = a.State;
        var expected = Enumerable.Range(0, 10).Select(_ => a.NextULong()).ToArray();
        var b = new Rng(saved);
        Assert.Equal(expected, Enumerable.Range(0, 10).Select(_ => b.NextULong()).ToArray());
        a.State = saved;
        Assert.Equal(expected[0], a.NextULong());
    }

    [Fact]
    public void State_AllZeroIsRejected() =>
        Assert.Throws<ArgumentException>(() => new Rng(new RngState(0, 0, 0, 0)));

    [Fact]
    public void NextInt_StaysInRangeAndCoversIt()
    {
        var rng = new Rng(5);
        var seen = new bool[7];
        for (var i = 0; i < 2000; i++)
        {
            var v = rng.NextInt(7);
            Assert.InRange(v, 0, 6);
            seen[v] = true;
        }
        Assert.All(seen, Assert.True);
        Assert.Equal(0, rng.NextInt(1));
        Assert.InRange(rng.NextInt(int.MaxValue), 0, int.MaxValue - 1);
    }

    [Fact]
    public void NextInt_RejectsNonPositive()
    {
        var rng = new Rng(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(-3));
    }

    [Fact]
    public void Range_BoundsAndFullIntSpan()
    {
        var rng = new Rng(8);
        for (var i = 0; i < 1000; i++) Assert.InRange(rng.Range(-3, 2), -3, 1);
        for (var i = 0; i < 100; i++) Assert.NotEqual(int.MaxValue, rng.Range(int.MinValue, int.MaxValue));
        Assert.Equal(4, rng.Range(4, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.Range(5, 5));
    }

    [Fact]
    public void FloatingPoint_InUnitInterval()
    {
        var rng = new Rng(3);
        for (var i = 0; i < 1000; i++)
        {
            Assert.InRange(rng.NextDouble(), 0.0, 0.9999999999999999);
            var f = rng.NextFloat();
            Assert.True(f >= 0f && f < 1f);
        }
        Assert.False(rng.Chance(0));
        Assert.True(rng.Chance(1));
    }

    [Fact]
    public void Fork_IsIndependentAndConsumesOneDraw()
    {
        var a = new Rng(42);
        var b = new Rng(42);
        var child = a.Fork();
        b.NextULong();
        Assert.Equal(b.NextULong(), a.NextULong()); // parent advanced exactly one draw
        var childValues = Enumerable.Range(0, 5).Select(_ => child.NextULong()).ToArray();
        var parentValues = Enumerable.Range(0, 5).Select(_ => a.NextULong()).ToArray();
        Assert.Empty(childValues.Intersect(parentValues));
        Assert.Equal(childValues[0], new Rng(42).Fork().NextULong()); // forks are deterministic
    }
}
