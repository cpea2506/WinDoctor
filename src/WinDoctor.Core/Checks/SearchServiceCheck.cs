using System.ServiceProcess;
using WinDoctor.Core.Models;

namespace WinDoctor.Core.Checks;

/// <summary>
/// Windows Search service state (the counterpart of the Spotlight index check).
/// </summary>
public sealed class SearchServiceCheck : IDoctorCheck
{
    public string Id => "search-service";
    public string Title => "Windows Search";
    public bool IsSlow => false;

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
