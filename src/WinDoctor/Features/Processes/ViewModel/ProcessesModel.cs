using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Processes;

namespace WinDoctor.Features.Processes;

/// <summary>
/// One process in the list. Values update in place so the list does not jump while you read it.
/// </summary>
public sealed partial class ProcessRow : ObservableObject
{
    /// <summary>
    /// Creates a row from a process snapshot.
    /// </summary>
    public ProcessRow(ProcessInfo p)
    {
        Info = p;
        Id = p.Id;
        Name = p.Name;
        Path = p.Path ?? "";
        Update(p);
    }

    /// <summary>
    /// The latest snapshot of the process.
    /// </summary>
    public ProcessInfo Info { get; private set; }

    /// <summary>
    /// The process id.
    /// </summary>
    public int Id { get; }

    /// <summary>
    /// The process name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The full path of the executable, or empty when unknown.
    /// </summary>
    public string Path { get; }

    /// <summary>
    /// The executable path used by the row's context menu.
    /// </summary>
    public string PathForMenu => Path;

    /// <summary>
    /// Whether the executable exists on disk, so file actions can be offered.
    /// </summary>
    public bool HasMenuPath => Path.Length > 0 && File.Exists(Path);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CpuText))]
    public partial double Cpu { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MemoryText))]
    public partial long WorkingSet { get; set; }

    [ObservableProperty]
    public partial int Handles { get; set; }

    /// <summary>
    /// The CPU use formatted for display.
    /// </summary>
    public string CpuText => $"{Cpu:0.#}%";

    /// <summary>
    /// The working set formatted as a file size.
    /// </summary>
    public string MemoryText => FileSize.Format(WorkingSet);

    /// <summary>
    /// A one-line description with the process id and path.
    /// </summary>
    public string Caption => Path.Length > 0 ? $"PID {Id} · {Path}" : $"PID {Id}";

    /// <summary>
    /// Refreshes the row's live values from a new snapshot.
    /// </summary>
    public void Update(ProcessInfo p)
    {
        Info = p;
        Cpu = p.CpuPercent;
        WorkingSet = p.WorkingSetBytes;
        Handles = p.Handles;
    }

    /// <summary>
    /// Returns the process name and id.
    /// </summary>
    public override string ToString() => Strings.F("S_c446eeb58b", "{0}, PID {1}", Name, Id);
}

/// <summary>
/// A labelled fact about the selected process.
/// </summary>
/// <param name="Label">The fact's name.</param>
/// <param name="Value">The fact's value.</param>
public sealed record FactRow(string Label, string Value);

/// <summary>
/// An open file of the selected process.
/// </summary>
/// <param name="Name">The file name.</param>
/// <param name="Path">The full file path.</param>
/// <param name="SizeText">The file size formatted for display.</param>
public sealed record FileRow(string Name, string Path, string SizeText);

/// <summary>
/// A network connection of the selected process.
/// </summary>
/// <param name="Endpoint">The remote address and port.</param>
/// <param name="State">The connection state.</param>
public sealed record ConnectionRow(string Endpoint, string State);

/// <summary>
/// Running processes, and what the selected one is using. Read-only: it never ends or changes a process.
/// </summary>
public sealed partial class ProcessesModel : ObservableObject
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);
    private readonly ProcessSampler _sampler = new();
    private readonly IUiTimer _timer;
    private readonly Dictionary<int, ProcessRow> _byId = new();
    private bool _busy, _detailBusy;

    /// <summary>
    /// Creates the model, using the factory for its refresh timer.
    /// </summary>
    public ProcessesModel(ITimerFactory timers)
    {
        Filter = "";
        Status = Strings.Get("S_a291602c88", "Reading processes…");
        DetailTitle = "";
        FilesNote = "";
        Rows.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ShowNoMatches));
        _timer = timers.Create();
        _timer.Interval = Interval;
        _timer.Tick += async () => await TickAsync();
    }

    /// <summary>
    /// The processes currently shown.
    /// </summary>
    public ObservableCollection<ProcessRow> Rows { get; } = [];

    /// <summary>
    /// Facts about the selected process.
    /// </summary>
    public ObservableCollection<FactRow> Facts { get; } = [];

    /// <summary>
    /// Files opened by the selected process.
    /// </summary>
    public ObservableCollection<FileRow> Files { get; } = [];

    /// <summary>
    /// Network connections of the selected process.
    /// </summary>
    public ObservableCollection<ConnectionRow> Connections { get; } = [];

    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    [ObservableProperty]
    public partial int SortIndex { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [ObservableProperty]
    public partial bool IsLive { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(HasNoSelection))]
    public partial ProcessRow? Selected { get; set; }

    [ObservableProperty]
    public partial string DetailTitle { get; set; } = "";

    [ObservableProperty]
    public partial string FilesNote { get; set; } = "";

    [ObservableProperty]
    public partial string FilesHeader { get; set; } = Strings.Get("S_a356392c64", "Loaded files");

    [ObservableProperty]
    public partial string ConnectionsHeader { get; set; } = Strings.Get("S_9be4660419", "Network connections");

    /// <summary>
    /// Whether a process is selected.
    /// </summary>
    public bool HasSelection => Selected is not null;

    /// <summary>
    /// Whether no process is selected.
    /// </summary>
    public bool HasNoSelection => Selected is null;

    // ---- lifecycle ----

    /// <summary>
    /// Loads the process list and starts the refresh timer.
    /// </summary>
    public async Task StartAsync()
    {
        await RefreshAsync();                 // first sample has no CPU baseline, so every row reads 0%
        await Task.Delay(1000);
        // Second sample gives real CPU % and a correct "Sort: CPU" order. Skipped if you already searched or picked
        // a process, so the list never reshuffles under your cursor.
        if (Selected is null && Filter.Length == 0)
        {
            await RefreshAsync();
        }

        if (IsLive)
        {
            _timer.Start();
        }
    }

    /// <summary>
    /// Stops the refresh timer.
    /// </summary>
    public void Stop() => _timer.Stop();

    partial void OnIsLiveChanged(bool value)
    {
        if (value)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    partial void OnFilterChanged(string value)
    {
        Rebuild();
        OnPropertyChanged(nameof(ShowNoMatches));
    }

    [RelayCommand]
    private void ClearSearch() => Filter = "";

    /// <summary>
    /// The empty state shows only when a search hides every row (not while the first read is still running).
    /// </summary>
    public bool ShowNoMatches => Rows.Count == 0 && Filter.Trim().Length > 0;
    partial void OnSortIndexChanged(int value) => Rebuild();

    partial void OnSelectedChanged(ProcessRow? value)
    {
        Facts.Clear(); Files.Clear(); Connections.Clear();
        FilesNote = "";
        FilesHeader = Strings.Get("S_a356392c64", "Loaded files");
        ConnectionsHeader = Strings.Get("S_9be4660419", "Network connections");
        DetailTitle = value?.ToString() ?? "";

        if (value is not null)
        {
            _ = LoadDetailAsync(value.Id);
        }
    }

    // ---- list ----

    /// <summary>
    /// Re-reads everything and re-sorts. Called by Refresh, search and sort changes.
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;

        try
        {
            var snapshot = await Task.Run(_sampler.Sample);
            Merge(snapshot);
            Rebuild();
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_3291331471", "Could not read processes: {0}", ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// Live tick: update values and add or remove rows, but keep the order so the list stays readable.
    /// </summary>
    private async Task TickAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;

        try
        {
            var snapshot = await Task.Run(_sampler.Sample);
            var added = Merge(snapshot);

            foreach (var row in added.Where(Matches))
            {
                Rows.Add(row);
            }

            for (var i = Rows.Count - 1; i >= 0; i--)
            {
                if (!_byId.ContainsKey(Rows[i].Id))
                {
                    Rows.RemoveAt(i);
                }
            }

            UpdateStatus();

            if (Selected is { } sel)
            {
                if (_byId.ContainsKey(sel.Id))
                {
                    await LoadDetailAsync(sel.Id);
                }
                else
                {
                    Selected = null; // the process ended
                }
            }
        }
        catch (Exception ex)
        {
            Status = Strings.F("S_3291331471", "Could not read processes: {0}", ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private List<ProcessRow> Merge(IReadOnlyList<ProcessInfo> snapshot)
    {
        var added = new List<ProcessRow>();
        var live = new HashSet<int>();

        foreach (var p in snapshot)
        {
            live.Add(p.Id);

            if (_byId.TryGetValue(p.Id, out var row) && row.Name == p.Name)
            {
                row.Update(p);
            }
            else
            {
                row = new ProcessRow(p);
                _byId[p.Id] = row;
                added.Add(row);
            }
        }

        foreach (var gone in _byId.Keys.Where(k => !live.Contains(k)).ToList())
        {
            _byId.Remove(gone);
        }

        return added;
    }

    private bool Matches(ProcessRow r)
    {
        return ProcessListing.Matches(r.Info, Filter);
    }

    private void Rebuild()
    {
        var keep = Selected?.Id;
        var sorted = ProcessListing.Filter(_byId.Values.Select(r => r.Info), Filter, (ProcessSortKey)SortIndex)
            .Select(i => _byId[i.Id]).ToList();
        Rows.Clear();

        foreach (var r in sorted)
        {
            Rows.Add(r);
        }

        if (keep is int id)
        {
            Selected = Rows.FirstOrDefault(r => r.Id == id) ?? (_byId.ContainsKey(id) ? Selected : null);
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        Status = Filter.Trim().Length == 0
            ? Strings.F("S_d24fc0e72f", "{0} processes running.", _byId.Count)
            : Rows.Count == 0
                ? Strings.Get("S_d3246ada49", "No processes match your search. Try part of the name, a PID or a path.")
                : Strings.F("S_e81e6e3d07", "{0} of {1} processes match.", Rows.Count, _byId.Count);
    }

    // ---- detail ----

    private async Task LoadDetailAsync(int pid)
    {
        if (_detailBusy)
        {
            return;
        }

        _detailBusy = true;

        try
        {
            var d = await Task.Run(() => ProcessInspector.Describe(pid));

            if (Selected?.Id != pid)
            {
                return; // selection moved on while we were reading
            }

            if (d is null)
            {
                Facts.Clear();
                Files.Clear();
                Connections.Clear();
                FilesNote = Strings.Get("S_4a1dd9dbde", "This process has ended.");

                return;
            }

            Apply(d);
        }
        catch (Exception ex)
        {
            FilesNote = Strings.F("S_faf159d26d", "Could not read this process: {0}", ex.Message);
        }
        finally
        {
            _detailBusy = false;
        }
    }

    private void Apply(ProcessDetail d)
    {
        var facts = new List<FactRow>();
        // The command line already starts with the program path, so only list the program on its own when there is none.
        if (string.IsNullOrWhiteSpace(d.CommandLine))
        {
            facts.Add(new(Strings.Get("Facts_program", "Program"), d.Path ?? Strings.Get("S_7a8d4c726b", "Not available (protected process)")));
        }

        facts.AddRange(new FactRow[]
        {
            new(Strings.Get("Facts_started", "Started"), d.StartTimeUtc is { } s ? s.ToLocalTime().ToString("g") : Strings.Get("S_bc7819b34f", "Unknown")),
            new(Strings.Get("S_1900652427", "Started by"), d.ParentId is int p ? Strings.F("S_de4661addc", "{0} (PID {1})", d.ParentName ?? "Unknown", p) : Strings.Get("S_bc7819b34f", "Unknown")),
            new(Strings.Get("Facts_memory", "Memory"), Strings.F("Facts_memoryValue", "{0} in use, {1} private", FileSize.Format(d.WorkingSetBytes), FileSize.Format(d.PrivateBytes))),
            new(Strings.Get("Facts_activity", "Activity"), Strings.F("S_469bead54b", "{0} threads, {1} handles", d.Threads, d.Handles)),
        });

        if (!string.IsNullOrWhiteSpace(d.CommandLine))
        {
            facts.Add(new(Strings.Get("S_f6fe35e209", "Command line"), d.CommandLine!));
        }

        Replace(Facts, facts);

        Replace(Files, d.Files.Select(f => new FileRow(f.Name, f.Path, f.SizeBytes > 0 ? FileSize.Format(f.SizeBytes) : "")));
        FilesHeader = Strings.F("S_9d462a254d", "Loaded files ({0})", d.Files.Count);
        FilesNote = d.FilesError ?? (d.Files.Count == 0 ? Strings.Get("S_b54418dc23", "No files reported.") : "");

        Replace(Connections, d.Connections.Select(c => new ConnectionRow(
            c.IsListening ? Strings.F("S_a84eb0d24b", "Listening on {0}:{1}", c.LocalAddress, c.LocalPort)
                          : $"{c.LocalAddress}:{c.LocalPort} → {c.RemoteAddress}:{c.RemotePort}", c.State)));
        ConnectionsHeader = Strings.F("S_e84e6f2fd7", "Network connections ({0})", d.Connections.Count);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        var list = items.ToList();

        if (target.SequenceEqual(list))
        {
            return; // live ticks: do not reset the scroll position when nothing changed
        }

        target.Clear();

        foreach (var i in list)
        {
            target.Add(i);
        }
    }
}
