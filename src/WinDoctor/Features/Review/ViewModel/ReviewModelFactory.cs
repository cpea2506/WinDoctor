namespace WinDoctor.Features.Review;

/// <summary>
/// Creates the right source for a kind of review list. The kinds are the pages and tabs that share the review page.
/// </summary>
public sealed class ReviewModelFactory(IDialogService dialogs, ITaskbarService taskbar)
{
    /// <summary>
    /// Creates the view model for the given kind of review list.
    /// </summary>
    public ReviewModel Create(ReviewKind kind) => new(CreateSource(kind), dialogs, taskbar);

    /// <summary>
    /// Creates the data source for the given kind of review list.
    /// </summary>
    public static IReviewSource CreateSource(ReviewKind kind) => kind switch
    {
        ReviewKind.Clean => new TargetCleanSource(TargetFlavor.Clean),
        ReviewKind.Developer => new TargetCleanSource(TargetFlavor.Developer),
        ReviewKind.Browsers => new TargetCleanSource(TargetFlavor.Browsers),
        ReviewKind.Downloads => new DownloadsSource(),
        ReviewKind.Leftovers => new LeftoversSource(),
        ReviewKind.Duplicates => new DuplicatesSource(),
        ReviewKind.Updates => new UpdatesSource(),
        ReviewKind.Audit => new AuditSource(),
        _ => new LargeOldSource(),
    };
}
