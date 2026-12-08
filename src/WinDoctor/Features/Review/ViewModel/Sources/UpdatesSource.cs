using WinDoctor.Core.Models;
using WinDoctor.Core.Updates;

namespace WinDoctor.Features.Review;

/// <summary>
/// Apps with a newer version in winget. Ticked ones are updated one at a time; nothing runs until the user confirms.
/// </summary>
public sealed class UpdatesSource : IReviewSource
{
    private string? _problem;

    /// <inheritdoc/>
    public string Title => Strings.Get("S_16213f85d7", "App updates");

    /// <inheritdoc/>
    public string Description => Strings.Get("S_171a9ce999", "Apps with a newer version in the Windows Package Manager (winget). Tick the ones to update. Some installers ask for administrator approval or close the app first.");

    /// <inheritdoc/>
    public string ActionText => Strings.Get("S_45f73b8dc9", "Update selected");

    /// <inheritdoc/>
    public string EmptyTitle => Strings.Get("S_f518031748", "Everything is up to date");

    /// <inheritdoc/>
    public string EmptyMessage => Strings.Get("S_a6d4852fa6", "winget did not find newer versions of your installed apps.");

    /// <inheritdoc/>
    public bool ShowsSize => false;

    /// <inheritdoc/>
    public async Task<ReviewScan> ScanAsync(IProgress<string> progress, CancellationToken ct)
    {
        var r = await WingetUpgrades.ListAsync(ct);
        _problem = r.IsSuccess ? null : r.Message;
        var rows = r.Packages.Select(p => new ReviewRow
        {
            Title = p.Name,
            Detail = p.NeedsExplicitTarget ? Strings.F("S_68365ba237", "{0} · winget lists this one separately (pinned or version not detected); it can still be updated by name", p.Id.Value) : p.Id.Value,
            Bytes = 0,
            ValueText = p.Available.Length > 0 ? $"{p.Version} → {p.Available}" : p.Version,
            Payload = p,
        }).ToList();

        return new ReviewScan(rows, _problem);
    }

    /// <inheritdoc/>
    public string Summarize(ReviewScan scan) =>
        scan.Problem ?? (scan.Rows.Count == 0
            ? Strings.Get("S_ba3d48080c", "Nothing to review. All clear.")
            : Strings.F("S_c56acb936f", "{0} update(s) available.", scan.Rows.Count));

    /// <inheritdoc/>
    public string ConfirmBody(int count, long bytes) =>
        Strings.F("S_4ba8ef51d4", "{0} app(s) will be updated through winget. Installers may ask for administrator approval or close the app.", count);

    /// <inheritdoc/>
    public async Task<ReviewResult> RemoveAsync(IReadOnlyList<ReviewRow> chosen, IProgress<string> progress, CancellationToken ct)
    {
        int ok = 0, failed = 0, n = 0;
        var failedNames = new List<string>();

        foreach (var row in chosen)
        {
            var pkg = (WingetPackage)row.Payload!;
            progress.Report(Strings.F("S_2a66d65d1c", "Updating {0} ({1} of {2})…", pkg.Name, ++n, chosen.Count));
            var code = await WingetUpgrades.UpgradeAsync(pkg.Id, ct);

            if (code == 0)
            {
                ok++;
            }
            else
            {
                failed++;
                failedNames.Add(pkg.Name);
            }
        }

        return failed == 0
            ? new ReviewResult(Strings.F("S_6ecdb6c822", "Updated {0} app(s).", ok), NoticeLevel.Success)
            : new ReviewResult(Strings.F("S_d5a931b663", "Updated {0} app(s). {1} did not finish ({2}). They may be open, or need administrator approval; try again after closing them.", ok, failed, string.Join(", ", failedNames.Take(3))), NoticeLevel.Warning);
    }
}
