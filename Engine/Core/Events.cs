namespace SmartEngine.Core;

/// <summary>Marker for something that happened in the simulation. Events are output only: the view, audio and
/// tests subscribe to them. They are not part of saved state.</summary>
public interface IGameEvent { }

/// <summary>
/// Collects events emitted during a tick and delivers them when the tick ends (<see cref="Flush"/>), so
/// subscribers always see a consistent, fully-stepped state. Handlers run in emission order.
/// </summary>
public sealed class EventBus
{
    private readonly List<IGameEvent> _pending = [];
    private Action<IGameEvent>[] _handlers = []; // copy-on-write
    private bool _flushing;

    /// <summary>Number of events waiting for the next <see cref="Flush"/>.</summary>
    public int PendingCount => _pending.Count;

    /// <summary>Subscribes to events of type <typeparamref name="T"/> (including subtypes).
    /// Dispose the result to unsubscribe.</summary>
    public IDisposable Subscribe<T>(Action<T> handler) where T : IGameEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        return SubscribeAll(e => { if (e is T typed) handler(typed); });
    }

    /// <summary>Subscribes to every event.</summary>
    public IDisposable SubscribeAll(Action<IGameEvent> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handlers = [.. _handlers, handler];
        return new Subscription(() =>
        {
            var list = _handlers.ToList();
            list.Remove(handler);
            _handlers = list.ToArray();
        });
    }

    /// <summary>Buffers an event until the next <see cref="Flush"/>.</summary>
    public void Enqueue(IGameEvent gameEvent)
    {
        ArgumentNullException.ThrowIfNull(gameEvent);
        _pending.Add(gameEvent);
    }

    /// <summary>Delivers buffered events in order and clears the buffer. Events enqueued by a handler during
    /// flush are delivered in the same flush, after the current ones.</summary>
    public void Flush()
    {
        if (_flushing) return; // a handler called Flush; the outer loop delivers everything
        _flushing = true;
        try
        {
            for (var i = 0; i < _pending.Count; i++)
                foreach (var handler in _handlers)
                    handler(_pending[i]);
        }
        finally
        {
            _pending.Clear();
            _flushing = false;
        }
    }

    private sealed class Subscription(Action unsubscribe) : IDisposable
    {
        private Action? _unsubscribe = unsubscribe;

        public void Dispose()
        {
            _unsubscribe?.Invoke();
            _unsubscribe = null;
        }
    }
}
