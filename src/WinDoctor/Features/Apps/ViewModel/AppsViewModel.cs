using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Apps;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Models;

namespace WinDoctor.Features.Apps;

/// <summary>
/// Installed desktop apps, biggest first. Uninstall opens the app's own uninstaller; WinDoctor never removes an app itself.
/// </summary>
public sealed partial class AppsViewModel(IDialogService dialogs, IShellActions shell) : ObservableObject
{
    private IReadOnlyList<InstalledApp> _all = [];

    /// <summary>
    /// The installed apps shown in the list, after filtering.
    /// </summary>
    public BulkCollection<AppRow> Rows { get; } = [];

    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string ResultMessage { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel ResultLevel { get; set; } = NoticeLevel.Info;

    partial void OnSearchChanged(string value) => ApplyFilter();

    /// <summary>
    /// Reads the installed apps again.
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        Status = Strings.Get("S_fcb9b8b4c6", "Reading installed apps…");

        try
        {
            _all = await Task.Run(InstalledApps.Scan);
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_2393b01d89", "Could not read installed apps: {0}", ex.Message);
        }
    }

    private void ApplyFilter()
    {
        var shown = InstalledApps.Filter(_all, Search);
        Rows.ReplaceAll(shown.Select(a => new AppRow(a)));
        IsEmpty = shown.Count == 0;
        var total = shown.Sum(a => a.SizeBytes);

        if (shown.Count == 0 && _all.Count > 0)
        {
            Status = Strings.Get("Apps_noMatch", "0 app(s). No apps match your search. Try part of the name or the publisher.");

            return;
        }

        Status = Strings.F("S_e2909b279a", "{0} app(s)", shown.Count) + (total > 0 ? Strings.F("S_4316a1149d", ", {0} reported by the apps.", FileSize.Format(total)) : ".");
    }

    [RelayCommand]
    private void ClearSearch() => Search = "";

    [RelayCommand]
    private async Task UninstallAsync(AppRow? row)
    {
        if (row is null)
        {
            return;
        }

        var go = await dialogs.ConfirmAsync(
            Strings.F("S_62909a54fe", "Uninstall {0}?", row.Name),
            Strings.Get("S_9c2928842b", "This opens the app's own uninstaller. Follow its steps to finish. WinDoctor does not remove anything itself."),
            Strings.Get("S_b8350802de", "Open uninstaller"));

        if (!go)
        {
            return;
        }

        try
        {
            // Started directly (no shell), so the registry string can only ever supply a program and its arguments.
            var (file, args) = InstalledApps.SplitCommand(row.App.UninstallCommand);
            shell.Launch(file, args);
            ResultLevel = NoticeLevel.Info;
            ResultMessage = Strings.F("S_91cbbbd13c", "Opened the uninstaller for {0}. Press Refresh when it finishes.", row.Name);
        }
        catch (Exception ex)
        {
            ResultLevel = NoticeLevel.Error;
            ResultMessage = Strings.F("S_6536a3dc21", "Could not start the uninstaller: {0}", ex.Message);
        }

        HasResult = true;
    }
}
