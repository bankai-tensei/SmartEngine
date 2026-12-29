using System.Reflection;
using Godot;

namespace SmartEngine.Runtime.Internal;

/// <summary>What went wrong in a running game. A mistake does not end the game: it is written to Godot's log, once for
/// each distinct one, and kept for the report of the harness.</summary>
internal sealed class ErrorLog
{
    private const int MaxRecorded = 50;

    private readonly List<string> _errors = [];
    private readonly HashSet<string> _known = [];

    public IReadOnlyList<string> Errors => _errors;

    /// <summary>Number of the current frame, noted with each error.</summary>
    public int Frame { get; set; }

    /// <summary>Does something and records what it throws. Returns false then.</summary>
    /// <param name="stage">What the game was doing, for the message.</param>
    public bool Try(string stage, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            Record(stage, ex);
            return false;
        }
    }

    public void Record(string stage, Exception ex)
    {
        var inner = ex is TargetInvocationException { InnerException: { } cause } ? cause : ex;
        if (Add(stage, $"{inner.GetType().Name}: {inner.Message}")) GD.PrintErr(inner.ToString());
    }

    public void Record(string stage, string message) => Add(stage, message);

    /// <summary>Returns false if it was a repeat.</summary>
    private bool Add(string stage, string message)
    {
        var text = $"{stage}: {message}";
        if (!_known.Add(text)) return false;
        if (_errors.Count < MaxRecorded) _errors.Add($"[frame {Frame}] {text}");
        else if (_errors.Count == MaxRecorded) _errors.Add("(further errors omitted)");
        GD.PushError($"[runner] frame {Frame} {text}");
        return true;
    }
}
