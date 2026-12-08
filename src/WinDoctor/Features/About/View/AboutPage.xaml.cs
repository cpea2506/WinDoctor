using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Features.About;

public sealed partial class AboutPage : Page
{
    public AboutViewModel Vm { get; } = new();

    public AboutPage() => InitializeComponent();
}
