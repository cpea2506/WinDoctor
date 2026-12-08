using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Startup;

namespace WinDoctor.App.Views;

public sealed partial class StartupPage : Page
{
    public StartupPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        StatusText.Text = Strings.Get("S_36c4a06fc2", "Scanning…");
        try
        {
            var items = await Task.Run(StartupScanner.Scan);
            List.ItemsSource = items.Select(i => new StartupRow(i)).ToList();
            EmptyView.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            int broken = items.Count(i => i.ProgramMissing);
            StatusText.Text = Strings.F("S_bd52376379", "{0} startup item(s), {1} on", items.Count, items.Count(i => i.Enabled)) +
                              (broken > 0 ? Strings.F("S_b3d561419b", ", {0} with a missing program.", broken) : ".");
        }
        catch (Exception ex) { StatusText.Text = Strings.F("S_3bdbc9f526", "Could not scan startup items: {0}", ex.Message); }
    }

    private void Reveal_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.OpenLocation(((FrameworkElement)sender).Tag as string);
    private void CopyPath_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.Copy(((FrameworkElement)sender).Tag as string);
    private void Properties_Click(object sender, RoutedEventArgs e) => Platform.ShellActions.ShowProperties(((FrameworkElement)sender).Tag as string);
    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private void Toggle_Toggled(object sender, RoutedEventArgs e)
    {
        var sw = (ToggleSwitch)sender;
        if (sw.DataContext is not StartupRow row || sw.IsOn == row.Enabled) return;
        if (StartupScanner.SetEnabled(row.Item, sw.IsOn))
        {
            row.Enabled = sw.IsOn;
            Show(InfoBarSeverity.Success, Strings.F("S_43fbdaf6b7", "{0} will {1} with Windows.", row.Name, (sw.IsOn ? "start" : "no longer start")));
        }
        else
        {
            sw.IsOn = row.Enabled; // revert; Toggled fires again but now matches
            Show(InfoBarSeverity.Error, Strings.F("S_12361783d7", "Could not change {0}.", row.Name));
        }
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not StartupRow row) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.Get("S_4e49337cd9", "Remove this entry?"),
            Content = Strings.F("S_114b51914e", "{0} points to a program that no longer exists. The startup entry is deleted.", row.Name),
            PrimaryButtonText = Strings.Get("Common_remove", "Remove"),
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        bool ok = StartupScanner.RemoveBroken(row.Item);
        Show(ok ? InfoBarSeverity.Success : InfoBarSeverity.Error,
             ok ? Strings.F("S_5e34cda5a4", "Removed {0}.", row.Name) : Strings.F("S_fbbada27eb", "Could not remove {0}.", row.Name));
        await LoadAsync();
    }

    private void Show(InfoBarSeverity sev, string msg)
    {
        ResultBar.Severity = sev;
        ResultBar.Message = msg;
        ResultBar.IsOpen = true;
    }
}
