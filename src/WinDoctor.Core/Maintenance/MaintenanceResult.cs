namespace WinDoctor.Core.Maintenance;

/// <summary>
/// How a maintenance task ended.
/// </summary>
public enum MaintenanceOutcome
{
    /// <summary>
    /// The task completed.
    /// </summary>
    Succeeded,

    /// <summary>
    /// The user declined the administrator prompt.
    /// </summary>
    Declined,

    /// <summary>
    /// The task could not be started.
    /// </summary>
    CouldNotStart,

    /// <summary>
    /// The task ran but reported errors.
    /// </summary>
    FinishedWithErrors,
}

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

    /// <summary>
    /// How the task ended.
    /// </summary>
    public MaintenanceOutcome Outcome { get; }

    /// <summary>
    /// A message describing the outcome.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Whether the task succeeded.
    /// </summary>
    public bool IsSuccess => Outcome == MaintenanceOutcome.Succeeded;

    /// <summary>
    /// Creates a success result, noting whether a restart is needed.
    /// </summary>
    public static MaintenanceResult Succeeded(bool needsRestart) =>
        new(MaintenanceOutcome.Succeeded, needsRestart ? "Done. Restart your PC to finish." : "Done.");

    /// <summary>
    /// Creates a result for when the user declined the administrator prompt.
    /// </summary>
    public static MaintenanceResult Declined() =>
        new(MaintenanceOutcome.Declined, "Administrator approval was declined. Nothing was changed.");

    /// <summary>
    /// Creates a result for when the task could not be started.
    /// </summary>
    public static MaintenanceResult CouldNotStart() => new(MaintenanceOutcome.CouldNotStart, "Could not start the task.");

    /// <summary>
    /// Creates a result for when the task finished with errors.
    /// </summary>
    public static MaintenanceResult FinishedWithErrors(int exitCode) =>
        new(MaintenanceOutcome.FinishedWithErrors, $"Finished with errors (exit code {exitCode}).");
}
