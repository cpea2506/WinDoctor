using WinDoctor.Core.Checks;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Models;
using WinDoctor.Core.Privacy;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class NewCheckTests
{
    [Fact]
    public void Update_check()
    {
        var now = DateTime.UtcNow; var c = new WindowsUpdateCheck();
        Assert.Equal(Severity.Warn, c.Evaluate(true, now, now).Severity);
        Assert.Equal(Severity.Warn, c.Evaluate(false, now.AddDays(-90), now).Severity);
        Assert.Equal(Severity.Ok, c.Evaluate(false, now.AddDays(-5), now).Severity);
        Assert.Equal(Severity.Ok, c.Evaluate(false, null, now).Severity);
    }

    [Fact]
    public void Drivers_check()
    {
        Assert.Equal(Severity.Ok, new DriversCheck().Evaluate([]).Severity);
        Assert.Equal(Severity.Warn, new DriversCheck().Evaluate(["Foo (code 28)"]).Severity);
    }

    [Theory]
    [InlineData(0, 0, 0, Severity.Ok)]
    [InlineData(3, 0, 0, Severity.Ok)]
    [InlineData(12, 0, 0, Severity.Warn)]
    [InlineData(0, 1, 0, Severity.Warn)]
    [InlineData(0, 1, 1, Severity.Critical)]
    public void Crashes_check(int apps, int power, int blue, Severity expected) =>
        Assert.Equal(expected, new CrashesCheck().Evaluate(apps, power, blue).Severity);

    [Fact]
    public void Secure_boot()
    {
        Assert.Equal(Severity.Ok, new SecureBootCheck().Evaluate(true).Severity);
        Assert.Equal(Severity.Warn, new SecureBootCheck().Evaluate(false).Severity);
        Assert.Equal(Severity.Skipped, new SecureBootCheck().Evaluate(null).Severity);
    }

    [Fact]
    public async Task Real_checks_never_throw()
    {
        foreach (var c in DoctorChecks.All.Where(c => !c.IsSlow))
        {
            Assert.NotNull(await c.RunAsync());
        }
    }
}
