using WinDoctor.Core.Checks;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Leftovers;
using WinDoctor.Core.Maintenance;
using WinDoctor.Core.Models;
using WinDoctor.Core.Privacy;
using WinDoctor.Core.Startup;
using Xunit;

namespace WinDoctor.Core.Tests;

public class DeveloperAndMaintenanceTests
{
    [Fact]
    public void Developer_targets_are_inside_profile_and_not_admin()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var t in CleanRules.DeveloperTargets())
        {
            Assert.False(t.RequiresAdmin);
            Assert.All(t.Roots, r => Assert.StartsWith(profile, r, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Maintenance_actions_have_unique_ids_and_scripts()
    {
        Assert.Equal(MaintenanceActions.All.Count, MaintenanceActions.All.Select(a => a.Id).Distinct().Count());
        Assert.All(MaintenanceActions.All, a => Assert.False(string.IsNullOrWhiteSpace(a.Script)));
    }

    [Fact]
    public void Permission_names()
    {
        Assert.Equal("Zoom.exe", PermissionScanner.DisplayName(@"C:#Users#me#AppData#Roaming#Zoom#bin#Zoom.exe", false));
        Assert.Equal("Microsoft.WindowsCamera", PermissionScanner.DisplayName("Microsoft.WindowsCamera_8wekyb3d8bbwe", true));
        Assert.Null(PermissionScanner.FromFileTime(0L));
        Assert.NotNull(PermissionScanner.FromFileTime(DateTime.UtcNow.ToFileTimeUtc()));
    }
}

