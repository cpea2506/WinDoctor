using Microsoft.Windows.AppLifecycle;
using WinDoctor.Core.Activation;

namespace WinDoctor.Shell;

/// <summary>
/// Acts on a launch or activation request (command line, jump list task, toast button). It only navigates or starts a read-only scan; nothing here deletes anything.
/// </summary>
public sealed class ActivationHandler(INavigationService nav, SystemModel system, MainWindow window)
{
    /// <summary>
    /// Turns activation arguments (launch, toast button, redirected launch) into one request.
    /// </summary>
    public static LaunchRequest RequestFrom(AppActivationArguments e)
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
        catch
        {
        }

        return LaunchArguments.Parse(string.Join(' ', Environment.GetCommandLineArgs().Skip(1)));
    }

    /// <summary>
    /// Handles a launch request.
    /// </summary>
    public void Handle(LaunchRequest r)
    {
        switch (r.Action)
        {
            case LaunchAction.Scan: nav.ShowWindow("checks"); _ = system.RunChecksAsync(); break;
            case LaunchAction.Clean: nav.ShowWindow("clean"); break;
            case LaunchAction.Settings: nav.ShowWindow("settings"); break;
            default:
                if (!r.Background)
                {
                    nav.ShowWindow();
                }

                break;
        }
    }

    /// <summary>
    /// Activation events arrive on a background thread.
    /// </summary>
    public void HandleOnUi(LaunchRequest r) => window.DispatcherQueue.TryEnqueue(() => Handle(r));
}
