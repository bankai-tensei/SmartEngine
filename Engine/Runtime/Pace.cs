namespace SmartEngine.Runtime.Internal;

/// <summary>
/// Finds the frames of a run that took too long. It is told what happens and when, in seconds of a real clock that began with
/// the process (Godot's own frame time is limited after a stall). No Godot in here: the engine's tests compile this file.
/// <para>A frame lasts from its <see cref="Begin"/> to the next one, because Godot draws, and compiles shaders, after the game's
/// <c>_Process</c> has returned.</para>
/// </summary>
internal sealed class Pace(double overMilliseconds)
{
    /// <summary>Events this long before a slow frame may have caused it.</summary>
    private const double Recent = 1;

    private const int MaxEvents = 6;

    /// <summary>Loading is over after this many seconds without a slow frame, and in any case after <see cref="MaxLoading"/>.</summary>
    private const double Calm = 0.5, MaxLoading = 5;

    private readonly PaceReport _report = new() { OverMilliseconds = overMilliseconds };
    private readonly List<double> _durations = []; // milliseconds
    private readonly List<(string Name, double Frame)> _events = []; // with the start of the frame they happened in
    private double? _first;
    private double _begin, _drawBegin, _drawing, _calmSince;
    private long _tick;
    private bool _loading = true, _warming;

    /// <summary>A frame begins, which ends the one before.</summary>
    public void Begin(double now)
    {
        if (_first == null) _first = _calmSince = now;
        else End(now);
        (_begin, _drawing) = (now, 0);
    }

    public void Event(string name) => _events.Add((name, _begin));

    /// <summary>The game has done its part of the frame.</summary>
    /// <param name="warming">It prepares things behind a cover. That is loading, and what follows is not.</param>
    public void Built(long tick, bool warming = false)
    {
        _tick = tick;
        if (_warming && !warming) _loading = false;
        _warming = warming;
    }

    public void DrawBegin(double now) => _drawBegin = now;

    public void DrawEnd(double now)
    {
        _report.StartSeconds ??= now;
        _drawing += now - _drawBegin;
    }

    /// <summary>The frame that is not over yet does not count.</summary>
    public PaceReport Finish()
    {
        _report.Frames = _durations.Count;
        _report.Seconds = Math.Round(_begin - (_first ?? _begin), 3);
        _report.StartSeconds = _report.StartSeconds is { } start ? Math.Round(start, 3) : null;
        _durations.Sort();
        if (_durations.Count > 0) _report.MedianMilliseconds = Math.Round(_durations[_durations.Count / 2], 1);
        return _report;
    }

    private void End(double now)
    {
        double took = (now - _begin) * 1000, first = _first!.Value;
        _durations.Add(took);
        _events.RemoveAll(e => _begin - e.Frame > Recent);
        if (_begin - _calmSince >= Calm || _begin - first >= MaxLoading) _loading = false;
        if (took <= overMilliseconds) return;
        if (_loading || _warming)
        {
            _calmSince = now;
            _report.LoadingSeconds = Math.Round(now - first, 3);
        }
        _report.Slow.Add(new SlowFrame
        {
            Seconds = Math.Round(_begin - first, 3),
            Tick = _tick,
            Milliseconds = Math.Round(took, 1),
            DrawingMilliseconds = Math.Round(_drawing * 1000, 1),
            Loading = _loading || _warming,
            Events = [.. Enumerable.Reverse(_events).DistinctBy(e => e.Name).Take(MaxEvents).Select(e => new PaceEvent(e.Name, Math.Round(_begin - e.Frame, 3)))],
        });
    }
}
