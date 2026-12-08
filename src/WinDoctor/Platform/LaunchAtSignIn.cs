using Microsoft.Win32;
using WinDoctor.Core.Activation;

namespace WinDoctor.Platform;

/// <summary>
/// Start at sign-in. Packaged: a StartupTask declared in the manifest (Windows shows it in Settings > Startup apps).
/// Unpackaged: a per-user Run key. Both start the app hidden in the notification area.
/// </summary>
public static class LaunchAtSignIn
{
    /// <summary>
    /// The startup task identifier declared in the package manifest.
    /// </summary>
    public const string TaskId = "WinDoctorStartup";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WinDoctor";

    /// <summary>
    /// Turns launching at sign-in on or off and returns whether it succeeded.
    /// </summary>
    public static async Task<bool> SetAsync(bool enable, CancellationToken ct = default)
    {
        try
        {
            if (AppIdentity.IsPackaged)
            {
                var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId).AsTask(ct);
                if (enable)
                {
                    var state = await task.RequestEnableAsync().AsTask(ct);
                    return state is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
                }
                task.Disable();
                return true;
            }

            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enable)
            {
                key.SetValue(ValueName, LaunchArguments.SignInCommand(Environment.ProcessPath ?? ""));
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// The real current state (the user can change it in Windows Settings), not just what we last saved.
    /// </summary>
    public static async Task<bool> IsEnabledAsync(CancellationToken ct = default)
    {
        try
        {
            if (AppIdentity.IsPackaged)
            {
                var s = (await Windows.ApplicationModel.StartupTask.GetAsync(TaskId).AsTask(ct)).State;
                return s is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
            }
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string;
        }
        catch
        {
            return false;
        }
    }
}
