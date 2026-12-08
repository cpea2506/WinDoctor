namespace WinDoctor.Core.Search;

/// <summary>
/// Ranks command palette entries against what the user typed. Pure and unit tested.
/// </summary>
public static class CommandSearch
{
    /// <summary>
    /// Higher is better; 0 means no match. Every word typed must match the start of a word in the title or
    /// keywords, or appear inside the title. An empty query matches everything with a neutral score.
    /// </summary>
    public static int Score(string query, string title, string keywords = "")
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(keywords);

        var q = query.Trim();

        if (q.Length == 0)
        {
            return 1;
        }

        var t = title.ToLowerInvariant();
        var k = keywords.ToLowerInvariant();
        var total = 0;

        foreach (var word in q.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var s = 0;

            if (t == word)
            {
                s = 100;
            }
            else if (t.StartsWith(word, StringComparison.Ordinal))
            {
                s = 80;
            }
            else if (StartsAnyWord(t, word))
            {
                s = 60;
            }
            else if (StartsAnyWord(k, word))
            {
                s = 40;
            }
            else if (t.Contains(word, StringComparison.Ordinal))
            {
                s = 20;
            }
            else if (k.Contains(word, StringComparison.Ordinal))
            {
                s = 10;
            }

            if (s == 0)
            {
                return 0;
            }

            total += s;
        }

        return total;
    }

    /// <summary>
    /// Returns the matching items ordered by relevance.
    /// </summary>
    public static IReadOnlyList<T> Rank<T>(IEnumerable<T> items, string query, Func<T, string> title, Func<T, string> keywords) =>
        items.Select((item, index) => (item, index, score: Score(query, title(item), keywords(item))))
             .Where(x => x.score > 0)
             .OrderByDescending(x => x.score)
             .ThenBy(x => x.index)
             .Select(x => x.item)
             .ToList();

    private static bool StartsAnyWord(string text, string prefix) =>
        text.Split([' ', '-', '/'], StringSplitOptions.RemoveEmptyEntries).Any(w => w.StartsWith(prefix, StringComparison.Ordinal));
}
