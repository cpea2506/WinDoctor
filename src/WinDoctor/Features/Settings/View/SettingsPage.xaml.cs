using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Features.Settings;

/// <summary>
/// The page where the user changes settings.
/// </summary>
public sealed partial class SettingsPage : Page
{
    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public SettingsViewModel Vm { get; } = App.GetService<SettingsViewModel>();

    /// <summary>
    /// Creates the page.
    /// </summary>
    public SettingsPage() => InitializeComponent();
}
