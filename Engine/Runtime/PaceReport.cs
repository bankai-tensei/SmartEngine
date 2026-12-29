namespace SmartEngine.Runtime;

/// <summary>How long the frames of a scenario took at real speed (<c>--pace</c>). Part of <see cref="HarnessReport"/>; smart pace
/// is compiled with this file too, so it must not use Godot.</summary>
public sealed class PaceReport
{
    /// <summary>Frames that took longer are listed in <see cref="Slow"/>.</summary>
    public double OverMilliseconds { get; set; }

    /// <summary>From the start of the process to its first picture. Null if nothing was drawn.</summary>
    public double? StartSeconds { get; set; }

    public int Frames { get; set; }

    /// <summary>From the first frame of the scenario to the last.</summary>
    public double Seconds { get; set; }

    /// <summary>Half of the frames took longer, half shorter.</summary>
    public double MedianMilliseconds { get; set; }

    /// <summary>When the last frame marked <see cref="SlowFrame.Loading"/> ended.</summary>
    public double LoadingSeconds { get; set; }

    /// <summary>In the order they happened.</summary>
    public List<SlowFrame> Slow { get; set; } = [];
}

public sealed class SlowFrame
{
    /// <summary>When it began, counted from the first frame of the scenario.</summary>
    public double Seconds { get; set; }

    /// <summary>What it showed: ticks completed.</summary>
    public long Tick { get; set; }

    /// <summary>Until the next frame began.</summary>
    public double Milliseconds { get; set; }

    /// <summary>The part Godot spent drawing, which includes compiling shaders. The rest is the game's code, loading files, and waiting.</summary>
    public double DrawingMilliseconds { get; set; }

    /// <summary>It belongs to the slow frames with which most games begin.</summary>
    public bool Loading { get; set; }

    /// <summary>What happened in this frame and shortly before it, the latest first.</summary>
    public List<PaceEvent> Events { get; set; } = [];
}

/// <param name="SecondsBefore">0: in the slow frame itself.</param>
public sealed record PaceEvent(string Name, double SecondsBefore);
