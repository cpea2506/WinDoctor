using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Models;

namespace WinDoctor.App.ViewModels;

/// <summary>One check row, shaped for binding.</summary>
public sealed class CheckItem
{
    public CheckItem(CheckResult r)
    {
        Title = r.Title;
        Summary = r.Summary;
        Detail = r.Detail;
        Remedy = r.Remedy ?? "";
        HasRemedy = r.Remedy != null;
        HasDetail = r.Detail.Length > 0;
        (Glyph, SeverityText) = r.Severity switch
        {
            Severity.Ok => ("", "OK"),
            Severity.Warn => ("", Strings.Get("S_e9c4556335", "Warning")),
            Severity.Critical => ("", Strings.Get("S_04b7b26c8c", "Critical")),
            _ => ("", Strings.Get("Severity_skipped", "Skipped")),
        };
        Severity = r.Severity;
    }

    public string Title { get; }
    public string Summary { get; }
    public string Detail { get; }
    public string Remedy { get; }
    public bool HasRemedy { get; }
    public bool HasDetail { get; }
    public bool HasNoDetail => !HasDetail;
    public string Glyph { get; }
    public string SeverityText { get; }
    public Severity Severity { get; }
}

public sealed class CauseItem(SlownessCause c)
{
    public string Title { get; } = c.Title;
    public string Detail { get; } = c.Detail;
    public string ConfidenceText { get; } = Strings.F("S_dffc69ed6b", "{0} confidence", c.Confidence);
}

public sealed class ProcessItem(ProcessSample p)
{
    public string Name { get; } = p.Name;
    public double CpuValue { get; } = Math.Clamp(p.CpuPercent, 0, 100);
    public string Cpu { get; } = $"{p.CpuPercent:0}%";
    public string Memory { get; } = Fmt(p.WorkingSetBytes);

    private static string Fmt(long b) => b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : $"{b / (double)(1L << 20):0} MB";
}

/// <summary>Owns sampling and checks for the whole app (the counterpart of MacDoctor's SystemModel).</summary>
public sealed partial class SystemModel : ObservableObject
{
    public const int HistoryLength = 60;
    private static readonly TimeSpan PageInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BackgroundInterval = TimeSpan.FromSeconds(10);

    private readonly HealthSampler _sampler = new();
    private readonly DispatcherQueueTimer _timer;
    private readonly List<double> _cpuHistory = [];
    private readonly List<double> _memHistory = [];
    private Severity _liveVerdict = Severity.Ok;
    private bool _pageVisible, _background, _sampling;

    public SystemModel(DispatcherQueue queue)
    {
        VerdictSeverity = InfoBarSeverity.Informational;
        VerdictTitle = Strings.Get("S_1910079c83", "Checking your PC…");
        VerdictMessage = "";
        MemoryText = DiskText = UptimeText = "";
        ChecksSummary = Strings.Get("S_a545b1a04a", "Checks have not run yet.");
        // Taskbar button shows busy while checks run.
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsRunningChecks)) Platform.TaskbarButton.SetBusy(IsRunningChecks);
        };
        _timer = queue.CreateTimer();
        _timer.Tick += async (_, _) => await SampleAsync();
    }

    public static SystemModel Instance { get; private set; } = null!;
    public static void Initialize(DispatcherQueue queue) => Instance = new SystemModel(queue);

    public ObservableCollection<CauseItem> Causes { get; } = [];
    public ObservableCollection<ProcessItem> TopProcesses { get; } = [];
    public ObservableCollection<CheckItem> Checks { get; } = [];
    public IReadOnlyList<double> CpuHistory => _cpuHistory;
    public IReadOnlyList<double> MemoryHistory => _memHistory;
    public IReadOnlyList<WinDoctor.Core.Models.CheckResult> LastResults { get; private set; } = [];
    public event Action? HistoryChanged;

    /// <summary>Raised after each sample with the overall verdict, for the tray icon and nudges.</summary>
    public event Action<HealthSnapshot, Severity>? SnapshotTaken;

    [ObservableProperty] private InfoBarSeverity _verdictSeverity;
    [ObservableProperty] private string _verdictTitle;
    [ObservableProperty] private string _verdictMessage;
    [ObservableProperty] private double _cpu;
    [ObservableProperty] private double _memoryPercent;
    [ObservableProperty] private string _memoryText;
    [ObservableProperty] private double _diskUsedPercent;
    [ObservableProperty] private string _diskText;
    [ObservableProperty] private string _uptimeText;
    [ObservableProperty] private bool _hasCauses;
    [ObservableProperty] private bool _isRunningChecks;
    [ObservableProperty] private string _checksSummary;
    [ObservableProperty] private bool _hasSample;
    [ObservableProperty] private int _score;
    [ObservableProperty] private string _scoreText = "--";
    [ObservableProperty] private string _heroTitle = Strings.Get("S_1910079c83", "Checking your PC…");
    [ObservableProperty] private string _heroMessage = "";
    [ObservableProperty] private Severity _heroLevel = Severity.Skipped;
    [ObservableProperty] private string _lastScanText = Strings.Get("S_d4543dd1a2", "Not scanned yet");

    /// <summary>Sample fast while a live page is visible.</summary>
    public void StartSampling() { _pageVisible = true; ApplyTimer(); }
    public void StopSampling() { _pageVisible = false; ApplyTimer(); }

    /// <summary>Keep sampling slowly while the window is closed (tray icon and nudges).</summary>
    public void SetBackgroundSampling(bool on) { _background = on; ApplyTimer(); }

    private void ApplyTimer()
    {
        if (!_pageVisible && !_background) { _timer.Stop(); return; }
        _timer.Interval = _pageVisible ? PageInterval : BackgroundInterval;
        if (!_timer.IsRunning) { _ = SampleAsync(); _timer.Start(); }
    }

    private async Task SampleAsync()
    {
        if (_sampling) return; // a slow sample must not pile up
        _sampling = true;
        try
        {
            var snap = await Task.Run(_sampler.Sample);
            var causes = SlownessAnalyzer.Analyze(snap);
            var verdict = SlownessAnalyzer.Verdict(snap, causes);

            Cpu = snap.CpuPercent;
            MemoryPercent = snap.MemoryUsedPercent;
            MemoryText = Strings.F("S_3b4502b557", "{0} of {1} used", Gb(snap.MemoryUsedBytes), Gb(snap.MemoryTotalBytes));
            DiskUsedPercent = 100 - snap.SystemDriveFreePercent;
            DiskText = Strings.F("S_59066c13f9", "{0:0}% free on the system drive", snap.SystemDriveFreePercent);
            UptimeText = UptimeCheck.Format(snap.Uptime);

            (VerdictSeverity, VerdictTitle, VerdictMessage) = verdict switch
            {
                Severity.Critical => (InfoBarSeverity.Error, Strings.Get("S_e00291b0d9", "Your PC needs attention"),
                    causes.FirstOrDefault()?.Title ?? Strings.Get("S_b0cc00dbe1", "Resources are critically low.")),
                Severity.Warn => (InfoBarSeverity.Warning, Strings.Get("S_f28ec619a9", "Your PC may feel slow"),
                    causes.FirstOrDefault()?.Title ?? Strings.Get("S_63ae4f4fac", "Something is using resources.")),
                _ => (InfoBarSeverity.Success, Strings.Get("S_4799760c69", "Your PC looks healthy"), Strings.Get("S_572dd7779d", "Nothing is slowing it down right now.")),
            };

            _liveVerdict = verdict;
            HasSample = true;
            RefreshHero();
            Replace(Causes, causes.Select(c => new CauseItem(c)));
            Replace(TopProcesses, snap.TopProcesses.Take(5).Select(p => new ProcessItem(p)));
            HasCauses = causes.Count > 0;

            _cpuHistory.Add(snap.CpuPercent);
            if (_cpuHistory.Count > HistoryLength) _cpuHistory.RemoveAt(0);
            _memHistory.Add(snap.MemoryUsedPercent);
            if (_memHistory.Count > HistoryLength) _memHistory.RemoveAt(0);
            HistoryChanged?.Invoke();
            SnapshotTaken?.Invoke(snap, verdict);
        }
        catch (Exception) { /* keep the last good values; the next tick tries again */ }
        finally { _sampling = false; }
    }

    public async Task RunChecksAsync()
    {
        if (IsRunningChecks) return;
        IsRunningChecks = true;
        ChecksSummary = Strings.Get("S_e526530d3d", "Running checks…");
        try
        {
            var results = await Task.WhenAll(DoctorChecks.All.Where(c => !c.IsSlow).Select(async c =>
            {
                try { return await c.RunAsync(); }
                catch (Exception ex) { return new CheckResult(c.Id, c.Title, Severity.Skipped, Strings.Get("S_e5e796fbb7", "This check could not run."), ex.Message); }
            }));
            LastResults = results;
            // Badge on the taskbar button: only when something needs attention.
            var lvl = HealthScore.Compute(_liveVerdict, results).Level;
            Platform.TaskbarButton.SetBadge(lvl == Severity.Critical ? "tray-critical.ico" : lvl == Severity.Warn ? "tray-warn.ico" : null,
                lvl == Severity.Critical ? Strings.Get("S_a126722ec0", "Needs attention") : Strings.Get("S_828c96a933", "Something to look at"));
            App.Settings.LastScanUtc = DateTime.UtcNow;
            App.Settings.Save();
            RefreshHero();
            Replace(Checks, results.Select(r => new CheckItem(r)));
            int warn = results.Count(r => r.Severity == Severity.Warn);
            int crit = results.Count(r => r.Severity == Severity.Critical);
            ChecksSummary = crit + warn == 0
                ? Strings.F("S_258ed89026", "All {0} checks passed.", results.Length)
                : Strings.F("S_1697c76d05", "{0} critical, {1} warning out of {2} checks.", crit, warn, results.Length);
        }
        finally
        {
            IsRunningChecks = false;
        }
    }

    /// <summary>Writes the health report (score, verdict, every check, space freed) as HTML under Documents\WinDoctor Reports. Runs the checks first if none have run.</summary>
    public async Task<string> ExportHtmlAsync()
    {
        if (LastResults.Count == 0) await RunChecksAsync();
        var score = HealthScore.Compute(_liveVerdict, LastResults.Count > 0 ? LastResults : null);
        long freed = WinDoctor.Core.Cleaning.CleanHistory.Total(WinDoctor.Core.Cleaning.CleanHistory.Load());
        var results = LastResults;
        return await Task.Run(() =>
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WinDoctor Reports");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"WinDoctor-{DateTime.Now:yyyyMMdd-HHmmss}.html");
            File.WriteAllText(path, WinDoctor.Core.Reports.ReportWriter.ToHtml(results, DateTime.Now, Environment.MachineName,
                System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                new WinDoctor.Core.Reports.ReportWriter.Headline(score.Score, score.Headline, score.Verdict, freed)));
            return path;
        });
    }

    /// <summary>Recomputes the hero score from the live verdict and the latest check results.</summary>
    private void RefreshHero()
    {
        var r = HealthScore.Compute(_liveVerdict, LastResults.Count > 0 ? LastResults : null);
        Score = r.Score;
        ScoreText = r.Score.ToString();
        HeroTitle = r.Headline;
        HeroMessage = r.Verdict;
        HeroLevel = r.Level;
        LastScanText = App.Settings.LastScanUtc is { } t ? Strings.F("S_f8dc1218ef", "Last scan {0}", FormatAgo(DateTime.UtcNow - t)) : Strings.Get("S_d4543dd1a2", "Not scanned yet");
    }

    public static string FormatAgo(TimeSpan d) =>
        d.TotalMinutes < 1 ? Strings.Get("S_a7f8e7cc0d", "just now")
        : d.TotalHours < 1 ? Strings.F("S_b9e7312c9f", "{0} min ago", (int)d.TotalMinutes)
        : d.TotalDays < 1 ? Strings.F("S_f29997e604", "{0} h ago", (int)d.TotalHours)
        : Strings.F("S_4a93a5aeee", "{0} d ago", (int)d.TotalDays);

    private static string Gb(long bytes) => $"{bytes / (double)(1L << 30):0.0} GB";

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var i in items) target.Add(i);
    }
}

/// <summary>One bar of the space-freed chart.</summary>
public sealed record FreedBar(double Height, string Tip);

