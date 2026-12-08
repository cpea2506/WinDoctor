using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Apps;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.App.Views;

public sealed partial class AppsPage : Page
{
    private IReadOnlyList<InstalledApp> _all = [];

    public AppsPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        StatusText.Text = Strings.Get("S_fcb9b8b4c6", "Reading installed apps…");
        try
        {
            _all = await Task.Run(InstalledApps.Scan);
            ApplyFilter();
        }
        catch (Exception ex) { StatusText.Text = Strings.F("S_2393b01d89", "Could not read installed apps: {0}", ex.Message); }
    }

    private void ApplyFilter()
    {
        string q = Search.Text.Trim();
        var shown = _all.Where(a => q.Length == 0 || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                                                  || a.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        List.ItemsSource = shown.Select(a => new AppRow(a)).ToList();
        EmptyView.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        long total = shown.Sum(a => a.SizeBytes);
        if (shown.Count == 0 && _all.Count > 0)
        {
            StatusText.Text = Strings.Get("Apps_noMatch", "0 app(s). No apps match your search. Try part of the name or the publisher.");
            return;
        }
        StatusText.Text = Strings.F("S_e2909b279a", "{0} app(s)", shown.Count) + (total > 0 ? Strings.F("S_4316a1149d", ", {0} reported by the apps.", FileSize.Format(total)) : ".");
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e) => Search.Text = "";
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();
    private void Search_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not AppRow row) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.F("S_62909a54fe", "Uninstall {0}?", row.Name),
            Content = Strings.Get("S_9c2928842b", "This opens the app's own uninstaller. Follow its steps to finish. WinDoctor does not remove anything itself."),
            PrimaryButtonText = Strings.Get("S_b8350802de", "Open uninstaller"),
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            // Started directly (no shell), so the registry string can only ever supply a program and its arguments.
            var (file, args) = InstalledApps.SplitCommand(row.App.UninstallCommand);
            Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
            ResultBar.Severity = InfoBarSeverity.Informational;
            ResultBar.Message = Strings.F("S_91cbbbd13c", "Opened the uninstaller for {0}. Press Refresh when it finishes.", row.Name);
        }
        catch (Exception ex)
        {
            ResultBar.Severity = InfoBarSeverity.Error;
            ResultBar.Message = Strings.F("S_6536a3dc21", "Could not start the uninstaller: {0}", ex.Message);
        }
        ResultBar.IsOpen = true;
    }
}
