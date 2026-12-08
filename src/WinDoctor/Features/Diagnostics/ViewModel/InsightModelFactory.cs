namespace WinDoctor.Features.Diagnostics;

/// <summary>
/// Creates the view model for each kind of insight.
/// </summary>
public sealed class InsightModelFactory(IDialogService dialogs)
{
    /// <summary>
    /// Creates the view model for the given insight kind.
    /// </summary>
    public InsightModel Create(InsightKind kind) => new(kind, dialogs);
}
