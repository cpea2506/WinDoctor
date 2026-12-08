using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.App.Views;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        OsText.Text = System.Runtime.InteropServices.RuntimeInformation.OSDescription;
        VersionText.Text = AppInfo.VersionText;
    }
}
