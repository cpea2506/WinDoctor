using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using WinDoctor.App.Platform;
using WinDoctor.App.Tray;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Activation;
using WinDoctor.Core.Settings;

namespace WinDoctor.App;

public partial class App : Application
{
    private const string InstanceKey = "WinDoctor.Main";

    public static MainWindow? MainWindow { get; private set; }
    public static AppSettings Settings { get; private set; } = new();
    public static TrayController? Tray { get; private set; }

    public App()
    {
        InitializeComponent();
        // Record why the app is about to fail, so a crash can be diagnosed from %LocalAppData%\WinDoctor\native.log.
        UnhandledException += (_, e) => NativeLog.Write("unhandled XAML exception: " + e.Message, e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => NativeLog.Write("unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => NativeLog.Write("unobserved task exception", e.Exception);
    }

    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        // One copy only. A second launch (shortcut, jump list task, toast button) hands its request to the first and exits.
        JumpTasks.SetProcessId();
        var instance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!instance.IsCurrent)
        {
            await instance.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
            Environment.Exit(0);
            return;
        }
        AppInstance.GetCurrent().Activated += (_, e) => RunOnUi(() => Handle(RequestFrom(e)));

        Settings = AppSettings.Load();
        var first = RequestFrom(AppInstance.GetCurrent().GetActivatedEventArgs());
        // Toast notifications can only be registered after the settings exist; if the platform refuses, the tray balloon is used instead.
        Toasts.Initialize();
        Toasts.Invoked += r => RunOnUi(() => Handle(r));

        MainWindow = new MainWindow(); // also creates SystemModel
        Tray = new TrayController();
        Tray.Apply();

        // Started at sign-in: stay in the notification area (when there is one) instead of opening a window.
        bool hidden = first.Background && Tray.IsActive;
        if (!hidden) MainWindow.Activate();
        Handle(first with { Background = false });

        _ = MainWindow.CheckForUpdatesAsync(manual: false);
        _ = JumpTasks.RegisterAsync();
    }

    /// <summary>Turns activation arguments (launch, toast button, redirected launch) into one request.</summary>
    private static LaunchRequest RequestFrom(AppActivationArguments e)
    {
        try
        {
            switch (e.Kind)
            {
                case ExtendedActivationKind.Launch when e.Data is Windows.ApplicationModel.Activation.ILaunchActivatedEventArgs la:
                    return LaunchArguments.Parse(la.Arguments);
                case ExtendedActivationKind.AppNotification:
                    return LaunchRequest.Default; // the Toasts.Invoked event carries the button that was pressed
            }
        }
        catch { }
        return LaunchArguments.Parse(string.Join(' ', Environment.GetCommandLineArgs().Skip(1)));
    }

    /// <summary>Acts on a request. It only ever navigates or starts a read-only scan; nothing here deletes anything.</summary>
    private static void Handle(LaunchRequest r)
    {
        var w = MainWindow;
        if (w == null) return;
        switch (r.Action)
        {
            case LaunchAction.Scan: w.ShowAndActivate("checks"); _ = SystemModel.Instance.RunChecksAsync(); break;
            case LaunchAction.Clean: w.ShowAndActivate("clean"); break;
            case LaunchAction.Settings: w.ShowAndActivate("settings"); break;
            default:
                if (!r.Background) w.ShowAndActivate();
                break;
        }
    }

    private static void RunOnUi(Action a)
    {
        var q = MainWindow?.DispatcherQueue;
        if (q == null) return;
        q.TryEnqueue(() => a());
    }
}
