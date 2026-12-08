using CommunityToolkit.Mvvm.ComponentModel;
using WinDoctor.Core.Cleaning;

namespace WinDoctor.Features.Review;

/// <summary>
/// One row the user can tick. Payload carries the thing to act on.
/// </summary>
public sealed partial class ReviewRow : ObservableObject
{
    [ObservableProperty] public partial bool IsSelected { get; set; }

    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required long Bytes { get; init; }
    public string? Path { get; init; }
    public bool IsEnabled { get; init; } = true;
    public object? Payload { get; init; }

    /// <summary>
    /// Shown instead of the size when set (for example "1.2 -> 1.3" for an app update).
    /// </summary>
    public string? ValueText { get; init; }

    public string SizeText => ValueText ?? FileSize.Format(Bytes);
    public bool HasPath => Path is not null;
}
