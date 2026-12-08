using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.App.Features.About;

public sealed partial class AboutPage : Page
{
    public AboutViewModel Vm { get; } = new();

    public AboutPage() => InitializeComponent();
}
