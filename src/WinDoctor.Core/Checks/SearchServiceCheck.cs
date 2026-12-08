using System.ServiceProcess;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Windows Search service state (the counterpart of the Spotlight index check).
/// </summary>
public sealed class SearchServiceCheck : IDoctorCheck
{
    /// <summary>
    /// The check's identifier.
    /// </summary>
    public string Id => "search-service";

    /// <summary>
    /// The check's display name.
    /// </summary>
    public string Title => "Windows Search";

    /// <summary>
    /// Whether the check takes long to run.
    /// </summary>
    public bool IsSlow => false;

    /// <summary>
    /// Runs the check.
    /// </summary>
    public Task<CheckResult> RunAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        try
        {
            using var sc = new ServiceController("WSearch");

            return Evaluate(sc.Status, sc.StartType);
        }
        catch (Exception ex)
        {
            return new CheckResult(Id, Title, Severity.Skipped, "Windows Search service not found.", ex.Message);
        }
    }, ct);

    /// <summary>
    /// Rates the service from its status and start mode.
    /// </summary>
    public CheckResult Evaluate(ServiceControllerStatus status, ServiceStartMode start)
    {
        var detail = $"Status: {status}, startup: {start}";

        if (start == ServiceStartMode.Disabled)
        {
            return new CheckResult(Id, Title, Severity.Warn, "Search indexing is disabled.", detail,
                "Set the Windows Search service to Automatic (services.msc).");
        }

        if (status == ServiceControllerStatus.Running)
        {
            return new CheckResult(Id, Title, Severity.Ok, "Search indexing is running.", detail);
        }

        if (start == ServiceStartMode.Automatic)
        {
            return new CheckResult(Id, Title, Severity.Warn, "Search is set to start but is not running.", detail,
                "Start the Windows Search service.");
        }

        return new CheckResult(Id, Title, Severity.Ok, "Search starts on demand.", detail);
    }
}
