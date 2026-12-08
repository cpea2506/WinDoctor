using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Privacy;

namespace WinDoctor.Features.Permissions;

/// <summary>
/// Which apps can use the camera, microphone and location. Read-only.
/// </summary>
public sealed partial class PermissionsViewModel : ObservableObject
{
    /// <summary>
    /// The apps and the permissions they use.
    /// </summary>
    public BulkCollection<PermissionRow> Rows { get; } = [];

    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool IsEmpty { get; set; }

    /// <summary>
    /// Reads the permissions and replaces the rows.
    /// </summary>
    public async Task LoadAsync()
    {
        Status = Strings.Get("S_af08a3d097", "Reading permissions…");

        try
        {
            var items = await Task.Run(PermissionScanner.Scan);
            Rows.ReplaceAll(items.Select(p => new PermissionRow(p)));
            IsEmpty = items.Count == 0;
            var live = items.Count(p => p.InUseNow);
            Status = Strings.F("S_835ec35c76", "{0} app(s) have access", items.Count) + (live > 0 ? Strings.F("S_ba99d99f38", ", {0} using it right now.", live) : ".");
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_eb6f1a9913", "Could not read permissions: {0}", ex.Message);
        }
    }

    [RelayCommand]
    private void OpenPrivacy() => SystemSettings.OpenPrivacy();
}
