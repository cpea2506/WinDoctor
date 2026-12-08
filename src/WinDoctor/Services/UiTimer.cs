using Microsoft.UI.Dispatching;

namespace WinDoctor.Services;

/// <summary>
/// A timer that ticks on the UI thread. View models use this instead of a dispatcher timer, so they hold no UI types.
/// </summary>
public interface IUiTimer
{
    event Action Tick;
    TimeSpan Interval { get; set; }
    bool IsRunning { get; }
    void Start();
    void Stop();
}

public interface ITimerFactory
{
    /// <summary>
    /// Creates a repeating timer that ticks on the thread this was called from (the UI thread).
    /// </summary>
    IUiTimer Create();
}

public sealed class UiTimerFactory : ITimerFactory
{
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
