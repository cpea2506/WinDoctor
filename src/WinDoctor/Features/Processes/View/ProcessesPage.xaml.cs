using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Features.Processes;

/// <summary>
/// The page that lists running processes.
/// </summary>
public sealed partial class ProcessesPage : Page, IShowHide
{
    private readonly IShellActions _shell = App.GetService<IShellActions>();
    private bool _running;

    /// <summary>
    /// The model behind the page.
    /// </summary>
    public ProcessesModel Model { get; } = new(App.GetService<ITimerFactory>());

    /// <summary>
    /// Creates the page.
    /// </summary>
    public ProcessesPage() => InitializeComponent();

    private void EmptyClear_Click(object sender, RoutedEventArgs e) => Model.ClearSearchCommand.Execute(null);

    // No sampling while the section is hidden; the host calls these.

    /// <summary>
    /// Starts refreshing when the page is shown.
    /// </summary>
    public async void OnShown()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        await UiGuard.RunAsync(Model.StartAsync, "Processes start");
    }

    /// <summary>
    /// Stops refreshing when the page is hidden.
    /// </summary>
    public void OnHidden()
    {
        _running = false;
        Model.Stop();
    }

    // Shell menu on rows (the process's path travels in the item's Tag).
    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            _shell.OpenLocation(path);
        }
    }
    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string text })
        {
            _shell.Copy(text);
        }
    }
    private void Properties_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            _shell.ShowProperties(path);
        }
    }
}
