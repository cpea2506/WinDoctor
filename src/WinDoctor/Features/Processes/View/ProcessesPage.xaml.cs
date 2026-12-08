using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace WinDoctor.Features.Processes;

public sealed partial class ProcessesPage : Page, IShowHide
{
    private readonly IShellActions _shell = App.GetService<IShellActions>();
    private bool _running;

    public ProcessesModel Model { get; } = new(App.GetService<ITimerFactory>());

    public ProcessesPage() => InitializeComponent();

    private void EmptyClear_Click(object sender, RoutedEventArgs e) => Model.ClearSearchCommand.Execute(null);

    // No sampling while the section is hidden; the host calls these.
    public async void OnShown()
    {
        if (_running)
        {
            return;
        }

        _running = true;
        await Model.StartAsync();
    }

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
