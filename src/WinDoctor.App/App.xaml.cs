using System.Threading;
using Microsoft.UI.Xaml;
using WinDoctor.App.Tray;
using WinDoctor.Core.Settings;

namespace WinDoctor.App;

public partial class App : Application
{
    private const string ShowEventName = @"Local\WinDoctor.Show";
    private const string MutexName = @"Local\WinDoctor.SingleInstance";
    private static Mutex? _mutex; // held for the life of the process
    private static EventWaitHandle? _showEvent;

    public static MainWindow? MainWindow { get; private set; }
    public static AppSettings Settings { get; private set; } = new();
    public static TrayController? Tray { get; private set; }

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // One copy only: a second launch asks the first to show its window, then exits.
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _mutex = new Mutex(true, MutexName, out bool first);
        if (!first)
        {
            _showEvent.Set();
            Environment.Exit(0);
            return;
        }

        Settings = AppSettings.Load();
        MainWindow = new MainWindow(); // also creates SystemModel
        Tray = new TrayController();
        Tray.Apply();
        MainWindow.Activate();

        // Window.DispatcherQueue may only be read on the UI thread, so capture it here for the listener.
        var uiQueue = MainWindow.DispatcherQueue;
        var showEvent = _showEvent;
        var listener = new Thread(() =>
        {
            while (showEvent.WaitOne())
                uiQueue.TryEnqueue(() => MainWindow?.ShowAndActivate());
        }) { IsBackground = true, Name = "WinDoctor show listener" };
        listener.Start();

        _ = MainWindow.CheckForUpdatesAsync(manual: false);
    }
}