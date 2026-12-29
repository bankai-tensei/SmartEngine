using SmartEngine.Cli;
using SmartEngine.Runtime;
using SmartEngine.Runtime.Internal;

namespace SmartEngine.Tests;

/// <summary>smart pace: which frames are reported as slow, and how. Measuring in Godot is not covered.</summary>
public sealed class PaceTests
{
    /// <summary>Plays frames of the given lengths in milliseconds; the process started 2 s before the first.</summary>
    /// <param name="events">Frame number → what happens in it.</param>
    private static PaceReport Play(IEnumerable<double> lengths, params (int Frame, string Name)[] events)
    {
        var pace = new Pace(45);
        double now = 2;
        int frame = 0;
        foreach (var length in lengths)
        {
            pace.Begin(now);
            foreach (var e in events.Where(e => e.Frame == frame)) pace.Event(e.Name);
            pace.Built(100 + frame++);
            pace.DrawBegin(now + 0.001);
            pace.DrawEnd(now + 0.003);
            now += length / 1000;
        }
        pace.Begin(now);
        return pace.Finish();
    }

    private static IEnumerable<double> Usual(int frames) => Enumerable.Repeat(16.0, frames);

    [Fact]
    public void UsualFrames_AreNotListed()
    {
        var pace = Play(Usual(100));
        Assert.Empty(pace.Slow);
        Assert.Equal((100, 1.6, 16.0, 0.0), (pace.Frames, pace.Seconds, pace.MedianMilliseconds, pace.LoadingSeconds));
        Assert.Equal(2.003, pace.StartSeconds);
    }

    [Fact]
    public void SlowFrame_IsTheOneInWhichTheWorkWasDone()
    {
        var pace = Play([.. Usual(50), 300, .. Usual(50)], (10, "Old"), (40, "Hit"), (48, "Hit"), (50, "Fell"), (51, "Later"));
        var slow = Assert.Single(pace.Slow);
        Assert.Equal((0.8, 150, 300.0, 2.0, false), (slow.Seconds, slow.Tick, slow.Milliseconds, slow.DrawingMilliseconds, slow.Loading));
        // The latest first, each name once.
        Assert.Equal([new("Fell", 0), new("Hit", 0.032), new("Old", 0.64)], slow.Events);
    }

    [Fact]
    public void Loading_EndsWithTheFirstCalmHalfSecond()
    {
        var pace = Play([200, .. Usual(10), 60, .. Usual(40), 70, .. Usual(5)]);
        Assert.Equal([true, true, false], pace.Slow.Select(f => f.Loading));
        Assert.Equal(0.42, pace.LoadingSeconds);
    }

    [Fact]
    public void Loading_DoesNotSwallowAGameThatAlwaysStutters()
    {
        var pace = Play(Enumerable.Repeat(99.0, 80));
        Assert.Equal((51, 29), (pace.Slow.Count(f => f.Loading), pace.Slow.Count(f => !f.Loading)));
    }

    [Fact]
    public void WarmingUp_IsLoadingAndWhatFollowsIsNot()
    {
        var pace = new Pace(45);
        double now = 0;
        foreach (var (length, warming) in new[] { (900.0, true), (16, true), (800, true), (16, false), (70, false), (16, false) })
        {
            pace.Begin(now);
            pace.Built(0, warming);
            now += length / 1000;
        }
        pace.Begin(now);
        Assert.Equal([(900.0, true), (800, true), (70, false)], pace.Finish().Slow.Select(f => (f.Milliseconds, f.Loading)));
    }

    [Fact]
    public void Description_HasLoadingApartAndTheWorstFrameFirst()
    {
        var lines = PaceCommand.Describe(Play([200, 90, .. Usual(50), 80, .. Usual(5), 300, .. Usual(5)], (52, "Hit"))).ToList();
        Assert.Equal("start:    2.0 s until the first picture", lines[0]);
        Assert.Equal("loading:  2 frames over 45 ms in the first 0.3 s, 290 ms together; the longest:", lines[1]);
        Assert.Equal("     200 ms at   0.00 s  tick 100   drawing 2 ms", lines[2]);
        Assert.Equal("playing:  1.6 s, usual frame 16.0 ms, 2 frames over 45 ms, 380 ms together; the longest first:", lines[3]);
        Assert.Equal("     300 ms at   1.25 s  tick 158   drawing 2 ms  Hit 0.16 s before", lines[4]);
        Assert.Equal("      80 ms at   1.09 s  tick 152   drawing 2 ms  Hit", lines[5]);
    }

    [Fact]
    public void Description_IsLimited()
    {
        var lines = PaceCommand.Describe(Play([.. Usual(50), .. Enumerable.Repeat(50.0, 30)])).ToList();
        Assert.Equal("  ... and 10 more", lines[^1]);
        Assert.Equal(3 + 20 + 1, lines.Count);
    }

    [Fact]
    public void Report_IsRead()
    {
        Assert.Null(PaceCommand.Read("""{ "tick": 3, "errors": [] }"""));
        var pace = PaceCommand.Read("""{ "pace": { "startSeconds": null, "medianMilliseconds": 16.7, "slow": [ { "tick": 4, "events": [ { "name": "Hit", "secondsBefore": 0.5 } ] } ] } }""")!;
        Assert.Equal((null, 16.7, 4), (pace.StartSeconds, pace.MedianMilliseconds, pace.Slow[0].Tick));
        Assert.Equal(new PaceEvent("Hit", 0.5), pace.Slow[0].Events[0]);
    }

    [Fact]
    public void Over_NeedsAPositiveNumber()
    {
        Assert.Equal((45, 33.4), (PaceCommand.ParseOver(null), PaceCommand.ParseOver("33.4")));
        foreach (var wrong in new[] { "fast", "0", "-3", "NaN" }) Assert.Throws<SmartException>(() => PaceCommand.ParseOver(wrong));
    }

    [Fact]
    public void EnvironmentBlock_HasTheVariablesOfThisProcessAndTheNewOnes()
    {
        var block = HiddenDesktop.EnvironmentBlock(new Dictionary<string, string> { ["localappdata"] = @"C:\empty", ["__SMART_TEST"] = "1" });
        Assert.EndsWith("\0\0", block);
        var all = block[..^2].Split('\0');
        Assert.Contains("__SMART_TEST=1", all);
        Assert.Equal(@"C:\empty", Assert.Single(all, v => v.StartsWith("localappdata=", StringComparison.OrdinalIgnoreCase)).Split('=')[1]);
        Assert.Contains(all, v => v.StartsWith("PATH=", StringComparison.OrdinalIgnoreCase));
    }
}
