using WinDoctor.Core.Boot;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Restore;
using WinDoctor.Core.Updates;
using Xunit;

namespace WinDoctor.Core.Tests;

public class ResultTypeTests
{
    [Fact]
    public void Winget_results_match_their_status()
    {
        var ok = WingetListResult.Listed([]);
        var missing = WingetListResult.NotInstalled();
        var failed = WingetListResult.Failed("boom");

        Assert.True(ok.IsSuccess);
        Assert.Empty(ok.Message);
        Assert.Equal(WingetStatus.NotInstalled, missing.Status);
        Assert.Contains("not available", missing.Message);
        Assert.False(failed.IsSuccess);
        Assert.Equal("boom", failed.Message);
        Assert.Empty(failed.Packages);
    }

    [Fact]
    public void Restore_results_carry_the_messages_the_user_sees()
    {
        Assert.True(RestoreCreateResult.Created().IsSuccess);
        Assert.Equal("Restore point created.", RestoreCreateResult.Created().Message);
        Assert.Equal(RestoreStatus.Declined, RestoreCreateResult.Declined().Status);
        Assert.Equal(RestoreStatus.Declined, RestoreReadResult.Declined().Status);
        Assert.False(RestoreReadResult.Failed("x").IsSuccess);
        Assert.True(RestoreReadResult.Read([]).IsSuccess);
    }

    [Fact]
    public void Boot_results_match_their_status()
    {
        Assert.Equal(BootReadStatus.NeedsAdministrator, BootReadResult.NeedsAdministrator().Status);
        Assert.Equal(BootReadStatus.Declined, BootReadResult.Declined().Status);
        Assert.True(BootReadResult.Read(new BootReport([], [])).IsSuccess);
        Assert.Empty(BootReadResult.Failed("x").Report.Boots);
    }

    [Fact]
    public void Maintenance_results_say_whether_a_restart_is_needed()
    {
        Assert.Equal("Done.", MaintenanceResult.Succeeded(false).Message);
        Assert.Equal("Done. Restart your PC to finish.", MaintenanceResult.Succeeded(true).Message);
        Assert.False(MaintenanceResult.Declined().IsSuccess);
        Assert.Contains("exit code 5", MaintenanceResult.FinishedWithErrors(5).Message);
        Assert.Equal(MaintenanceOutcome.CouldNotStart, MaintenanceResult.CouldNotStart().Outcome);
    }
}
