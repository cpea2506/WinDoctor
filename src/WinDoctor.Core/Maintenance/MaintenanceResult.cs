namespace WinDoctor.Core.Maintenance;

public enum MaintenanceOutcome { Succeeded, Declined, CouldNotStart, FinishedWithErrors }

/// <summary>
/// The outcome of one repair task. Made only through the factory methods, so the outcome and its message always agree.
/// </summary>
public sealed record MaintenanceResult
{
    private MaintenanceResult(MaintenanceOutcome outcome, string message)
    {
        Outcome = outcome;
        Message = message;
    }

    public MaintenanceOutcome Outcome { get; }

    public string Message { get; }

    public bool IsSuccess => Outcome == MaintenanceOutcome.Succeeded;

    public static MaintenanceResult Succeeded(bool needsRestart) =>
        new(MaintenanceOutcome.Succeeded, needsRestart ? "Done. Restart your PC to finish." : "Done.");

    public static MaintenanceResult Declined() =>
        new(MaintenanceOutcome.Declined, "Administrator approval was declined. Nothing was changed.");

    public static MaintenanceResult CouldNotStart() => new(MaintenanceOutcome.CouldNotStart, "Could not start the task.");

    public static MaintenanceResult FinishedWithErrors(int exitCode) =>
        new(MaintenanceOutcome.FinishedWithErrors, $"Finished with errors (exit code {exitCode}).");
}
