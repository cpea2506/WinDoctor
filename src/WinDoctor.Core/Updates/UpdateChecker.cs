using System.Net;
using System.Text.Json;

namespace WinDoctor.Core.Updates;

/// <summary>
/// A published release.
/// </summary>
/// <param name="Tag">The release tag, for example "v1.2.0".</param>
/// <param name="Version">The version parsed from the tag.</param>
/// <param name="PageUrl">The address of the release page.</param>
/// <param name="Notes">The release notes text.</param>
public sealed record ReleaseInfo(string Tag, Version Version, string PageUrl, string Notes);

/// <summary>
/// Looks for a newer GitHub release. It only reports; installing is left to the user (the release page).
/// </summary>
public static class UpdateChecker
{
    /// <summary>
    /// Where releases are published. Change this if the repository lives elsewhere.
    /// </summary>
    public const string Repo = "cpea2506/WinDoctor";

    /// <summary>
    /// Parses a release tag such as "v1.2.0"; null when it is not a version.
    /// </summary>
    public static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var t = tag.Trim().TrimStart('v', 'V');
        var cut = t.IndexOfAny(['-', '+']); // drop pre-release / build suffix
        if (cut >= 0)
        {
            t = t[..cut];
        }

        return Version.TryParse(t, out var v) ? v : null;
    }

    /// <summary>
    /// Whether the candidate version is newer than the current one.
    /// </summary>
    public static bool IsNewer(Version candidate, Version current) => Normalize(candidate) > Normalize(current);

    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    /// <summary>
    /// Reads the /releases/latest response. Drafts and pre-releases are ignored.
    /// </summary>
    public static ReleaseInfo? ParseLatest(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;

            if (r.TryGetProperty("draft", out var d) && d.GetBoolean())
            {
                return null;
            }

            if (r.TryGetProperty("prerelease", out var pre) && pre.GetBoolean())
            {
                return null;
            }

            var tag = r.GetProperty("tag_name").GetString() ?? "";
            var version = ParseVersion(tag);
            var url = r.TryGetProperty("html_url", out var u) ? u.GetString() ?? "" : "";
            // Only ever open a GitHub page for this repository.
            if (version is null || !url.StartsWith($"https://github.com/{Repo}/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var notes = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";

            return new ReleaseInfo(tag, version, url, notes);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// The largest reply the update check will read.
    /// </summary>
    public const long MaxReplyBytes = 1_000_000;

    /// <summary>
    /// Returns the newest release, or null when there is none, the network is down, or the reply is odd.
    /// </summary>
    public static async Task<ReleaseInfo?> GetLatestAsync(HttpClient http, CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
            req.Headers.UserAgent.ParseAdd("WinDoctor-UpdateCheck");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var res = await http.SendAsync(req, ct).ConfigureAwait(false);

            if (res.StatusCode == HttpStatusCode.NotFound || !res.IsSuccessStatusCode)
            {
                return null;
            }

            // A release description is a few kilobytes; refuse anything absurd rather than buffering it.
            if (res.Content.Headers.ContentLength > MaxReplyBytes)
            {
                return null;
            }

            return ParseLatest(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        }
        catch
        {
            return null;
        }
    }
}
