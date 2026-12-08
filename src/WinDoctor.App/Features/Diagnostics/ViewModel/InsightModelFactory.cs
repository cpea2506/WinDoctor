namespace WinDoctor.App.Features.Diagnostics;

public sealed class InsightModelFactory(IDialogService dialogs)
{
    public InsightModel Create(InsightKind kind) => new(kind, dialogs);
}
