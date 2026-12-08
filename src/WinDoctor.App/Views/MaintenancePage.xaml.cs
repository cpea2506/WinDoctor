using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Maintenance;

namespace WinDoctor.App.Views;

public sealed partial class MaintenancePage : Page
{
    private bool _running;

    public MaintenancePage()
    {
        InitializeComponent();
        List.ItemsSource = MaintenanceActions.All;
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (_running || ((FrameworkElement)sender).DataContext is not MaintenanceAction action) return;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = Strings.F("Dialog_question", "{0}?", action.Title),
            Content = Strings.F("S_7eb9ffd917", "{0}\n\nTakes about: {1}.\nWindows will ask for administrator approval.", action.Description, action.Duration),
            PrimaryButtonText = "Run",
            CloseButtonText = Strings.Get("Common_cancel", "Cancel"),
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        _running = true;
        ResultBar.IsOpen = false;
        BusyText.Text = Strings.F("S_045a97e2ca", "Running: {0}…", action.Title);
        BusyPanel.Visibility = Visibility.Visible;
        try
        {
            var (ok, message) = await MaintenanceActions.RunAsync(action);
            ResultBar.Severity = ok ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
            ResultBar.Title = action.Title;
            ResultBar.Message = message;
            ResultBar.IsOpen = true;
        }
        finally
        {
            BusyPanel.Visibility = Visibility.Collapsed;
            _running = false;
        }
    }
}
