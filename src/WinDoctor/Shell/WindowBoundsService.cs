using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinDoctor.Core.Settings;
using Windows.Graphics;

namespace WinDoctor.Shell;

/// <summary>
/// Restores and remembers the window's size and position, and sets its minimum size.
/// </summary>
public sealed class WindowBoundsService(ISettingsService settings)
{
    private Window? _window;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _saveTimer;
    private RectInt32 _lastNormalBounds;

    /// <summary>
    /// Restores the saved window bounds and starts tracking changes.
    /// </summary>
    public void Initialize(Window window)
    {
        _window = window;
        var appWindow = window.AppWindow;

        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            var scale = NativeWindow.GetDpiForWindow(hwnd) / 96.0;
            NativeWindow.SetMinSize(hwnd, WindowPlacement.MinWidth, WindowPlacement.MinHeight);

            // Index instead of enumerating: the projected list does not support LINQ enumeration here.
            var found = DisplayArea.FindAll();
            var areas = new List<WorkArea>();

            for (var i = 0; i < found.Count; i++)
            {
                var w = found[i].WorkArea;
                areas.Add(new WorkArea(w.X, w.Y, w.Width, w.Height));
            }

            var fit = WindowPlacement.Fit(settings.Current.Window, areas);

            if (fit is not null)
            {
                appWindow.MoveAndResize(new RectInt32(fit.X, fit.Y, fit.Width, fit.Height));

                if (fit.Maximized && appWindow.Presenter is OverlappedPresenter p)
                {
                    p.Maximize();
                }
            }
            else
            {
                appWindow.Resize(new SizeInt32((int)(1120 * scale), (int)(780 * scale)));
            }

            _lastNormalBounds = new RectInt32(appWindow.Position.X, appWindow.Position.Y, appWindow.Size.Width, appWindow.Size.Height);

            _saveTimer = window.DispatcherQueue.CreateTimer();
            _saveTimer.Interval = TimeSpan.FromMilliseconds(600);
            _saveTimer.IsRepeating = false;
            _saveTimer.Tick += (_, _) => Save();
        }
        catch
        {
            appWindow.Resize(new SizeInt32(1120, 780));
        }
        // sizing must never stop the app starting
    }

    /// <summary>
    /// Call when the window moved or resized; the save is debounced so dragging does not write a file on every pixel.
    /// </summary>
    public void Touched()
    {
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    /// <summary>
    /// Saves the window's current size and position.
    /// </summary>
    public void Save()
    {
        if (_window is null)
        {
            return;
        }

        var appWindow = _window.AppWindow;
        var state = (appWindow.Presenter as OverlappedPresenter)?.State;

        if (state == OverlappedPresenterState.Minimized)
        {
            return;
        }

        var max = state == OverlappedPresenterState.Maximized;
        // While maximized keep the last normal rectangle so un-maximizing restores something sensible.
        if (!max)
        {
            _lastNormalBounds = new RectInt32(appWindow.Position.X, appWindow.Position.Y, appWindow.Size.Width, appWindow.Size.Height);
        }

        var b = _lastNormalBounds;
        settings.Update(s => s with { Window = new WindowBounds(b.X, b.Y, b.Width, b.Height, max) });
    }
}
