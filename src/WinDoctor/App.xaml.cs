using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using WinDoctor.Core.Activation;

namespace WinDoctor;

/// <summary>
/// The application entry point and service host.
/// </summary>
public partial class App : Application
{
    private const string InstanceKey = "WinDoctor.Main";

    /// <summary>
    /// The composition root. Built after the single-instance check so a redirected launch never loads anything.
    /// </summary>
    public IServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Gets a registered service.
    /// </summary>
    public static T GetService<T>() where T : notnull => ((App)Current).Services.GetRequiredService<T>();

    /// <summary>
    /// Creates the application.
    /// </summary>
    public App()
    {
        InitializeComponent();
        // Record why the app is about to fail, so a crash can be diagnosed from %LocalAppData%\WinDoctor\native.log.
        UnhandledException += (_, e) => NativeLog.Write("unhandled XAML exception: " + e.Message, e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => NativeLog.Write("unhandled exception", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => NativeLog.Write("unobserved task exception", e.Exception);
    }

    /// <summary>
    /// Starts the app when it is launched.
    /// </summary>
    protected override async void OnLaunched(LaunchActivatedEventArgs args)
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

        Services = ConfigureServices();
        var activation = Services.GetRequiredService<ActivationHandler>();
        AppInstance.GetCurrent().Activated += (_, e) => activation.HandleOnUi(ActivationHandler.RequestFrom(e));

        var first = ActivationHandler.RequestFrom(AppInstance.GetCurrent().GetActivatedEventArgs());
        Toasts.Initialize(); // if the platform refuses, the tray balloon is used instead
        Toasts.Invoked += r => activation.HandleOnUi(r);

        var window = Services.GetRequiredService<MainWindow>();
        var tray = Services.GetRequiredService<TrayController>();
        tray.Apply();
        Services.GetRequiredService<NudgeService>(); // starts listening for lasting problems

        // Started at sign-in: stay in the notification area (when there is one) instead of opening a window.
        var hidden = first.Background && tray.IsActive;

        if (!hidden)
        {
            window.Activate();
        }

        activation.Handle(first with { Background = false });

        _ = Services.GetRequiredService<IUpdateService>().CheckAsync(manual: false);
        _ = JumpTasks.RegisterAsync();
    }

    private static IServiceProvider ConfigureServices() => new ServiceCollection()
        .AddSingleton(TimeProvider.System)
        .AddSingleton<ISettingsService, SettingsService>()
        .AddSingleton<ITimerFactory, UiTimerFactory>()
        .AddSingleton<SystemModel>()
        .AddSingleton<NavigationService>()
        .AddSingleton<INavigationService>(sp => sp.GetRequiredService<NavigationService>())
        .AddSingleton<DialogService>()
        .AddSingleton<IDialogService>(sp => sp.GetRequiredService<DialogService>())
        .AddSingleton<IThemeService, ThemeService>()
        .AddSingleton<TrayController>()
        .AddSingleton<INotificationService, NotificationService>()
        .AddSingleton<NudgeService>()
        .AddSingleton<IUpdateService, UpdateService>()
        .AddSingleton<ScanScheduler>()
        .AddSingleton<WindowBoundsService>()
        .AddSingleton<CommandCatalog>()
        .AddSingleton<ActivationHandler>()
        .AddSingleton<ITaskbarService, TaskbarService>()
        .AddSingleton<IShellActions, ShellActionsService>()
        .AddSingleton<ReviewModelFactory>()
        .AddSingleton<InsightModelFactory>()
        .AddTransient<OverviewViewModel>()
        .AddTransient<SettingsViewModel>()
        .AddTransient<MaintenanceViewModel>()
        .AddTransient<PermissionsViewModel>()
        .AddTransient<AppsViewModel>()
        .AddTransient<ChecksViewModel>()
        .AddTransient<StartupViewModel>()
        .AddSingleton<MainWindow>()
        .BuildServiceProvider();
}
