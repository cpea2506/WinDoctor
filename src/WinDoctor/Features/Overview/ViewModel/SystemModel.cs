using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinDoctor.Core.Checks;
using WinDoctor.Core.Cleaning;
using WinDoctor.Core.Diagnostics;
using WinDoctor.Core.Formatting;
using WinDoctor.Core.Models;
using WinDoctor.Core.Reports;

namespace WinDoctor.Features.Overview;

/// <summary>
/// A slowness cause shaped for display in the overview list.
/// </summary>
public sealed class CauseItem(SlownessCause c)
{
    /// <summary>
    /// The short name of the cause.
    /// </summary>
    public string Title { get; } = c.Title;

    /// <summary>
    /// The explanation shown under the title.
    /// </summary>
    public string Detail { get; } = c.Detail;

    /// <summary>
    /// The confidence level as display text.
    /// </summary>
    public string ConfidenceText { get; } = Strings.F("S_dffc69ed6b", "{0} confidence", c.Confidence);
}

/// <summary>
/// A busy process shaped for display in the overview list.
/// </summary>
public sealed class ProcessItem(ProcessSample p)
{
    /// <summary>
    /// The process name.
    /// </summary>
    public string Name { get; } = p.Name;

    /// <summary>
    /// CPU use as a number from 0 to 100, for progress bars.
    /// </summary>
    public double CpuValue { get; } = Math.Clamp(p.CpuPercent, 0, 100);

    /// <summary>
    /// CPU use as display text.
    /// </summary>
    public string Cpu { get; } = $"{p.CpuPercent:0}%";

    /// <summary>
    /// Working-set memory as display text.
    /// </summary>
    public string Memory { get; } = FileSize.Memory(p.WorkingSetBytes);
}

/// <summary>
/// Owns sampling and checks for the whole app (the counterpart of MacDoctor's SystemModel).
/// </summary>
public sealed partial class SystemModel : ObservableObject
{
    /// <summary>
    /// How many CPU and memory samples are kept for the history charts.
    /// </summary>
    public const int HistoryLength = 60;
    private static readonly TimeSpan PageInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan BackgroundInterval = TimeSpan.FromSeconds(10);

    private readonly HealthSampler _sampler = new();
    private readonly IUiTimer _timer;
    private readonly List<double> _cpuHistory = [];
    private readonly List<double> _memHistory = [];
    private Severity _liveVerdict = Severity.Ok;
    private bool _pageVisible, _background, _sampling;

    private readonly ISettingsService _settings;
    private readonly ITaskbarService _taskbar;

    /// <summary>
    /// Creates the model with its timer, settings and taskbar services.
    /// </summary>
    public SystemModel(ITimerFactory timers, ISettingsService settings, ITaskbarService taskbar)
    {
        _settings = settings;
        _taskbar = taskbar;
        MemoryText = DiskText = UptimeText = "";
        ChecksSummary = Strings.Get("S_a545b1a04a", "Checks have not run yet.");
        // Taskbar button shows busy while checks run.
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsRunningChecks))
            {
                _taskbar.SetBusy(IsRunningChecks);
            }
        };
        _timer = timers.Create();
        _timer.Tick += async () => await SampleAsync();
    }

    /// <summary>
    /// The current likely causes of slowness.
    /// </summary>
    public ObservableCollection<CauseItem> Causes { get; } = [];

    /// <summary>
    /// The busiest processes at the last sample.
    /// </summary>
    public ObservableCollection<ProcessItem> TopProcesses { get; } = [];

    /// <summary>
    /// The health check rows.
    /// </summary>
    public ObservableCollection<CheckItem> Checks { get; } = [];

    /// <summary>
    /// Recent CPU samples, oldest first.
    /// </summary>
    public IReadOnlyList<double> CpuHistory => _cpuHistory;

    /// <summary>
    /// Recent memory samples, oldest first.
    /// </summary>
    public IReadOnlyList<double> MemoryHistory => _memHistory;

    /// <summary>
    /// The results of the most recent check run.
    /// </summary>
    public IReadOnlyList<WinDoctor.Core.Models.CheckResult> LastResults { get; private set; } = [];

    /// <summary>
    /// Raised when the CPU or memory history changes.
    /// </summary>
    public event Action? HistoryChanged;

    /// <summary>
    /// Raised after each sample with the overall verdict, for the tray icon and nudges.
    /// </summary>
    public event Action<HealthSnapshot, Severity>? SnapshotTaken;

    [ObservableProperty] public partial double Cpu { get; set; }
    [ObservableProperty] public partial double MemoryPercent { get; set; }
    [ObservableProperty] public partial string MemoryText { get; set; } = "";
    [ObservableProperty] public partial double DiskUsedPercent { get; set; }
    [ObservableProperty] public partial string DiskText { get; set; } = "";
    [ObservableProperty] public partial string UptimeText { get; set; } = "";
    [ObservableProperty] public partial bool HasCauses { get; set; }
    [ObservableProperty] public partial bool IsRunningChecks { get; set; }
    [ObservableProperty] public partial string ChecksSummary { get; set; } = "";
    [ObservableProperty] public partial bool HasSample { get; set; }
    [ObservableProperty] public partial int Score { get; set; }
    [ObservableProperty] public partial string ScoreText { get; set; } = "--";
    [ObservableProperty] public partial string HeroTitle { get; set; } = Strings.Get("S_1910079c83", "Checking your PC…");
    [ObservableProperty] public partial string HeroMessage { get; set; } = "";
    [ObservableProperty] public partial Severity HeroLevel { get; set; } = Severity.Skipped;
    [ObservableProperty] public partial string LastScanText { get; set; } = Strings.Get("S_d4543dd1a2", "Not scanned yet");

    /// <summary>
    /// Sample fast while a live page is visible.
    /// </summary>
    public void StartSampling() { _pageVisible = true; ApplyTimer(); }

    /// <summary>
    /// Stops fast sampling once the live page is no longer visible.
    /// </summary>
    public void StopSampling() { _pageVisible = false; ApplyTimer(); }

    /// <summary>
    /// Keep sampling slowly while the window is closed (tray icon and nudges).
    /// </summary>
    public void SetBackgroundSampling(bool on) { _background = on; ApplyTimer(); }

    private void ApplyTimer()
    {
        if (!_pageVisible && !_background)
        {
            _timer.Stop();

            return;
        }

        _timer.Interval = _pageVisible ? PageInterval : BackgroundInterval;

        if (!_timer.IsRunning)
        {
            _ = SampleAsync();
            _timer.Start();
        }
    }

    private async Task SampleAsync()
    {
        if (_sampling)
        {
            return; // a slow sample must not pile up
        }

        _sampling = true;

        try
        {
            var snap = await Task.Run(_sampler.Sample);
            var causes = SlownessAnalyzer.Analyze(snap);
            var verdict = SlownessAnalyzer.Verdict(snap, causes);

            Cpu = snap.CpuPercent;
            MemoryPercent = snap.MemoryUsedPercent;
            MemoryText = Strings.F("S_3b4502b557", "{0} of {1} used", FileSize.Gigabytes(snap.MemoryUsedBytes), FileSize.Gigabytes(snap.MemoryTotalBytes));
            DiskUsedPercent = 100 - snap.SystemDriveFreePercent;
            DiskText = Strings.F("S_59066c13f9", "{0:0}% free on the system drive", snap.SystemDriveFreePercent);
            UptimeText = UptimeCheck.Format(snap.Uptime);

            _liveVerdict = verdict;
            HasSample = true;
            RefreshHero();
            Replace(Causes, causes.Select(c => new CauseItem(c)));
            Replace(TopProcesses, snap.TopProcesses.Take(5).Select(p => new ProcessItem(p)));
            HasCauses = causes.Count > 0;

            _cpuHistory.Add(snap.CpuPercent);

            if (_cpuHistory.Count > HistoryLength)
            {
                _cpuHistory.RemoveAt(0);
            }

            _memHistory.Add(snap.MemoryUsedPercent);

            if (_memHistory.Count > HistoryLength)
            {
                _memHistory.RemoveAt(0);
            }

            HistoryChanged?.Invoke();
            SnapshotTaken?.Invoke(snap, verdict);
        }
        catch (Exception)
        {
            /* keep the last good values;
            the next tick tries again */
        }
        finally
        {
            _sampling = false;
        }
    }

    /// <summary>
    /// Runs all health checks and updates the results and score.
    /// </summary>
    public async Task RunChecksAsync()
    {
        if (IsRunningChecks)
        {
            return;
        }

        IsRunningChecks = true;
        ChecksSummary = Strings.Get("S_e526530d3d", "Running checks…");

        try
        {
            var results = await Task.WhenAll(DoctorChecks.All.Where(c => !c.IsSlow).Select(async c =>
            {
                try
                {
                    return await c.RunAsync();
                }
                catch (Exception ex)
                {
                    return new CheckResult(c.Id, c.Title, Severity.Skipped, Strings.Get("S_e5e796fbb7", "This check could not run."), ex.Message);
                }
            }));
            LastResults = results;
            // Badge on the taskbar button: only when something needs attention.
            var lvl = HealthScore.Compute(_liveVerdict, results).Level;
            _taskbar.SetBadge(lvl == Severity.Critical ? "tray-critical.ico" : lvl == Severity.Warn ? "tray-warn.ico" : null,
                lvl == Severity.Critical ? Strings.Get("S_a126722ec0", "Needs attention") : Strings.Get("S_828c96a933", "Something to look at"));
            _settings.Update(s => s with { LastScanUtc = DateTime.UtcNow });
            RefreshHero();
            Replace(Checks, results.Select(r => new CheckItem(r)));
            var warn = results.Count(r => r.Severity == Severity.Warn);
            var crit = results.Count(r => r.Severity == Severity.Critical);
            ChecksSummary = crit + warn == 0
                ? Strings.F("S_258ed89026", "All {0} checks passed.", results.Length)
                : Strings.F("S_1697c76d05", "{0} critical, {1} warning out of {2} checks.", crit, warn, results.Length);
        }
        finally
        {
            IsRunningChecks = false;
        }
    }

    /// <summary>
    /// Writes the health report (score, verdict, every check, space freed) as HTML under Documents\WinDoctor Reports. Runs the checks first if none have run.
    /// </summary>
    public async Task<string> ExportHtmlAsync()
    {
        if (LastResults.Count == 0)
        {
            await RunChecksAsync();
        }

        var score = HealthScore.Compute(_liveVerdict, LastResults.Count > 0 ? LastResults : null);
        var freed = WinDoctor.Core.Cleaning.CleanHistory.Total(WinDoctor.Core.Cleaning.CleanHistory.Load());
        var results = LastResults;

        return await Task.Run(() => ReportStore.Save(
            ReportWriter.ToHtml(results, DateTime.Now, Environment.MachineName,
                System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                new ReportWriter.Headline(score.Score, score.Headline, score.Verdict, freed)),
            "html", DateTime.Now));
    }

    /// <summary>
    /// Recomputes the hero score from the live verdict and the latest check results.
    /// </summary>
    private void RefreshHero()
    {
        var r = HealthScore.Compute(_liveVerdict, LastResults.Count > 0 ? LastResults : null);
        Score = r.Score.Value;
        ScoreText = r.Score.ToString();
        HeroTitle = r.Headline;
        HeroMessage = r.Verdict;
        HeroLevel = r.Level;
        LastScanText = _settings.Current.LastScanUtc is { } t ? Strings.F("S_f8dc1218ef", "Last scan {0}", FormatAgo(DateTime.UtcNow - t)) : Strings.Get("S_d4543dd1a2", "Not scanned yet");
    }

    /// <summary>
    /// Formats an elapsed time as a short phrase such as "5 min ago".
    /// </summary>
    public static string FormatAgo(TimeSpan d)
    {
        var a = RelativeTime.Ago(d);

        return a.Unit switch
        {
            RelativeUnit.JustNow => Strings.Get("S_a7f8e7cc0d", "just now"),
            RelativeUnit.Minutes => Strings.F("S_b9e7312c9f", "{0} min ago", a.Count),
            RelativeUnit.Hours => Strings.F("S_f29997e604", "{0} h ago", a.Count),
            _ => Strings.F("S_4a93a5aeee", "{0} d ago", a.Count),
        };
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();

        foreach (var i in items)
        {
            target.Add(i);
        }
    }
}

/// <summary>
/// One bar of the space-freed chart.
/// </summary>
public sealed record FreedBar(double Height, string Tip);
