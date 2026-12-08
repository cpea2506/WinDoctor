using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using WinDoctor.App.ViewModels;
using WinDoctor.Core.Privacy;

namespace WinDoctor.App.Views;

public sealed partial class PermissionsPage : Page
{
    public PermissionsPage() => InitializeComponent();

    private async void OpenPrivacy_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:privacy"));

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        StatusText.Text = Strings.Get("S_af08a3d097", "Reading permissions…");
        try
        {
            var items = await Task.Run(PermissionScanner.Scan);
            List.ItemsSource = items.Select(p => new PermissionRow(p)).ToList();
            EmptyView.Visibility = items.Count == 0 ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            int live = items.Count(p => p.InUseNow);
            StatusText.Text = Strings.F("S_835ec35c76", "{0} app(s) have access", items.Count) + (live > 0 ? Strings.F("S_ba99d99f38", ", {0} using it right now.", live) : ".");
        }
        catch (Exception ex) { StatusText.Text = Strings.F("S_eb6f1a9913", "Could not read permissions: {0}", ex.Message); }
    }
}
