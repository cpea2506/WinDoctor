using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Models;
using WinDoctor.Core.Startup;

namespace WinDoctor.Features.Startup;

/// <summary>
/// Programs that start with Windows. Turning one off is reversible (the same switch Task Manager uses); a broken per-user entry can be removed.
/// </summary>
public sealed partial class StartupViewModel(IDialogService dialogs) : ObservableObject
{
    /// <summary>
    /// The startup items shown.
    /// </summary>
    public BulkCollection<StartupRow> Rows { get; } = [];

    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial bool HasResult { get; set; }
    [ObservableProperty] public partial string ResultMessage { get; set; } = "";
    [ObservableProperty] public partial NoticeLevel ResultLevel { get; set; } = NoticeLevel.Info;

    /// <summary>
    /// Scans the startup items again and replaces the rows.
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        Status = Strings.Get("S_36c4a06fc2", "Scanning…");

        try
        {
            var items = await Task.Run(StartupScanner.Scan);
            Rows.ReplaceAll(items.Select(i => new StartupRow(i)));
            IsEmpty = items.Count == 0;
            var broken = items.Count(i => i.ProgramMissing);
            Status = Strings.F("S_bd52376379", "{0} startup item(s), {1} on", items.Count, items.Count(i => i.Enabled)) +
                     (broken > 0 ? Strings.F("S_b3d561419b", ", {0} with a missing program.", broken) : ".");
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_3bdbc9f526", "Could not scan startup items: {0}", ex.Message);
        }
    }

    /// <summary>
    /// Switches an item on or off. Returns false when Windows refused, so the switch can snap back.
    /// </summary>
    public bool SetEnabled(StartupRow row, bool on)
    {
        if (on == row.Enabled)
        {
            return true;
        }

        if (StartupScanner.SetEnabled(row.Item, on))
        {
            row.Enabled = on;
            Show(NoticeLevel.Success, on
                ? Strings.F("Startup_willStart", "{0} will start with Windows.", row.Name)
                : Strings.F("Startup_willNotStart", "{0} will no longer start with Windows.", row.Name));

            return true;
        }

        Show(NoticeLevel.Error, Strings.F("S_12361783d7", "Could not change {0}.", row.Name));

        return false;
    }

    [RelayCommand]
    private async Task RemoveAsync(StartupRow? row)
    {
        if (row is null)
        {
            return;
        }

        var go = await dialogs.ConfirmAsync(
            Strings.Get("S_4e49337cd9", "Remove this entry?"),
            Strings.F("S_114b51914e", "{0} points to a program that no longer exists. The startup entry is deleted.", row.Name),
            Strings.Get("Common_remove", "Remove"));

        if (!go)
        {
            return;
        }

        var ok = StartupScanner.RemoveBroken(row.Item);
        Show(ok ? NoticeLevel.Success : NoticeLevel.Error,
             ok ? Strings.F("S_5e34cda5a4", "Removed {0}.", row.Name) : Strings.F("S_fbbada27eb", "Could not remove {0}.", row.Name));
        await RefreshAsync();
    }

    private void Show(NoticeLevel level, string message)
    {
        ResultLevel = level;
        ResultMessage = message;
        HasResult = true;
    }
}
