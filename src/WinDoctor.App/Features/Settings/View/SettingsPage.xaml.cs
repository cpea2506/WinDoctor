using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.App.Features.Settings;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel Vm { get; } = App.GetService<SettingsViewModel>();

    public SettingsPage() => InitializeComponent();
}
