using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using WinDoctor.Core.Activation;

namespace WinDoctor.Platform;

/// <summary>
/// Windows toast notifications with Scan and Open buttons. They need the notification platform to accept this app;
/// when registration fails (some unpackaged setups) the caller falls back to the tray balloon.
/// </summary>
public static class Toasts
{
    private static bool _ready;
    public static event Action<LaunchRequest>? Invoked;

    public static bool IsReady => _ready;

    public static void Initialize()
    {
        try
        {
            AppNotificationManager.Default.NotificationInvoked += (_, args) =>
            {
                var command = args.Arguments.TryGetValue("command", out var c) ? c : null;
                Invoked?.Invoke(LaunchArguments.Parse(command));
            };
            AppNotificationManager.Default.Register();
            _ready = true;
        }
        catch (Exception ex)
        {
            _ready = false;
            NativeLog.Write("toast registration failed", ex);
        }
    }

    /// <summary>
    /// Shows a toast. Returns false when it could not (the caller then uses another channel).
    /// </summary>
    public static bool Show(string title, string message)
    {
        if (!_ready)
        {
            return false;
        }

        try
        {
            var toast = new AppNotificationBuilder()
                .AddText(title)
                .AddText(message)
                .AddButton(new AppNotificationButton(Strings.Get("Jump_scan", "Scan now")).AddArgument("command", LaunchArguments.Scan))
                .AddButton(new AppNotificationButton(Strings.Get("Toast_open", "Open WinDoctor")).AddArgument("command", ""))
                .BuildNotification();
            AppNotificationManager.Default.Show(toast);

            return true;
        }
        catch (Exception ex)
        {
            NativeLog.Write("toast show failed", ex);

            return false;
        }
    }

    public static void Unregister()
    {
        try
        {
            if (_ready)
            {
                AppNotificationManager.Default.Unregister();
            }
        }
        catch
        {
        }
    }
}
