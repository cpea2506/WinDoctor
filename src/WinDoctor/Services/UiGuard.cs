namespace WinDoctor.Services;

/// <summary>
/// Runs the work of an async void UI handler so that a failure is logged instead of crashing the app.
/// Cancellation is expected (a page was left) and is ignored.
/// </summary>
public static class UiGuard
{
    /// <summary>
    /// Awaits the work and logs anything it throws to native.log.
    /// </summary>
    public static async Task RunAsync(Func<Task> work, string what)
    {
        ArgumentNullException.ThrowIfNull(work);

        try
        {
            await work();
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            NativeLog.Write(what + " failed", ex);
        }
    }
}