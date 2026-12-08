namespace WinDoctor.Core.Processes;

/// <summary>
/// The column a process list is sorted by.
/// </summary>
public enum ProcessSortKey
{
    /// <summary>
    /// Highest CPU use first.
    /// </summary>
    Cpu,

    /// <summary>
    /// Largest working set first.
    /// </summary>
    Memory,

    /// <summary>
    /// Alphabetical by name.
    /// </summary>
    Name,

    /// <summary>
    /// Most handles first.
    /// </summary>
    Handles,
}

/// <summary>
/// Search and ordering for the process list. Pure, so the rules are tested rather than hidden in a view model.
/// </summary>
public static class ProcessListing
{
    /// <summary>
    /// A search matches part of the name or path (any case), or an exact PID. An empty search matches everything.
    /// </summary>
    public static bool Matches(ProcessInfo p, string query)
    {
        ArgumentNullException.ThrowIfNull(p);
        ArgumentNullException.ThrowIfNull(query);

        var q = query.Trim();

        return q.Length == 0
            || p.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || p.Id.ToString() == q
            || (p.Path ?? "").Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Filters processes by a search query and sorts them.
    /// </summary>
    public static IReadOnlyList<ProcessInfo> Filter(IEnumerable<ProcessInfo> all, string query, ProcessSortKey sort)
    {
        ArgumentNullException.ThrowIfNull(all);
        ArgumentNullException.ThrowIfNull(query);

        return Sort(all.Where(p => Matches(p, query)), sort).ToList();
    }

    /// <summary>
    /// Sorts processes by the key.
    /// </summary>
    public static IEnumerable<ProcessInfo> Sort(IEnumerable<ProcessInfo> items, ProcessSortKey key) => key switch
    {
        ProcessSortKey.Memory => items.OrderByDescending(p => p.WorkingSetBytes),
        ProcessSortKey.Name => items.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Id),
        ProcessSortKey.Handles => items.OrderByDescending(p => p.Handles),
        _ => items.OrderByDescending(p => p.CpuPercent).ThenByDescending(p => p.WorkingSetBytes),
    };
}
