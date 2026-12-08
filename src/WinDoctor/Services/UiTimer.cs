using Microsoft.UI.Dispatching;

namespace WinDoctor.Services;

/// <summary>
/// A timer that ticks on the UI thread. View models use this instead of a dispatcher timer, so they hold no UI types.
/// </summary>
public interface IUiTimer
{
    /// <summary>
    /// Raised each time the timer ticks, on the UI thread.
    /// </summary>
    event Action Tick;

    /// <summary>
    /// The time between ticks.
    /// </summary>
    TimeSpan Interval { get; set; }

    /// <summary>
    /// Whether the timer is running.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Starts the timer.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the timer.
    /// </summary>
    void Stop();
}

/// <summary>
/// Creates timers that tick on the UI thread.
/// </summary>
public interface ITimerFactory
{
    /// <summary>
    /// Creates a repeating timer that ticks on the thread this was called from (the UI thread).
    /// </summary>
    IUiTimer Create();
}

/// <summary>
/// Creates timers backed by the UI dispatcher queue.
/// </summary>
public sealed class UiTimerFactory : ITimerFactory
{
    /// <inheritdoc/>
    public IUiTimer Create() => new UiTimer(DispatcherQueue.GetForCurrentThread().CreateTimer());

    private sealed class UiTimer : IUiTimer
    {
        private readonly DispatcherQueueTimer _timer;

        public UiTimer(DispatcherQueueTimer timer)
        {
            _timer = timer;
            _timer.Tick += (_, _) => Tick?.Invoke();
        }

        public event Action? Tick;
        public TimeSpan Interval { get => _timer.Interval; set => _timer.Interval = value; }
        public bool IsRunning => _timer.IsRunning;
        public void Start() => _timer.Start();
        public void Stop() => _timer.Stop();
    }
}
