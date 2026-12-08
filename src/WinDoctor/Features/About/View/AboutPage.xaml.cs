using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Features.About;

/// <summary>
/// Shows the app's version and details.
/// </summary>
public sealed partial class AboutPage : Page
{
    /// <summary>
    /// The view model behind the page.
    /// </summary>
    public AboutViewModel Vm { get; } = new();

    /// <summary>
    /// Creates the page.
    /// </summary>
    public AboutPage() => InitializeComponent();
}
