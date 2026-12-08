# WinDoctor architecture

This file is the plan for the source layout and the rules the code follows. Behavior and appearance do not change when code moves.

## Layers

    WinDoctor.Core        pure .NET (Windows APIs allowed, no WinUI). Scans, rules, parsing, formatting, decisions. Unit tested.
    WinDoctor         WinUI 3 shell, views, view models, platform integration. Wires Core to the UI.
    WinDoctor.Core.Tests  xUnit tests for Core, plus guards on App wiring that need no UI (resources, uids).

Dependency flow is one way: App -> Core. Core must not reference WinUI, Windows App SDK or any App type. Anything testable
(parsing, formatting, sorting, decisions) belongs in Core; code-behind only wires UI events.

## Source layout

    src/WinDoctor
      App.xaml(.cs)            application object, composition root (DI container)
      Shell/                   MainWindow, title bar search, window bounds, scheduler, notifications host
      Navigation/              NavMap, navigation service, tab host
      Services/                interfaces and implementations used by view models (settings, dialogs, shell actions, clock)
      Platform/                Win32 and COM interop (taskbar, jump list, toasts, launch at sign-in, native window)
      Features/<Feature>/      View (page + XAML) and ViewModel for Overview, Checks, Processes, Clean, Files, Apps,
                               Startup, Maintenance, Permissions, Diagnostics, Settings, About
      Controls/                reusable controls (EmptyState, SettingsRow)
      Styles/                  merged resource dictionaries (spacing, cards, text)
      Strings/en-US/           Resources.resw (x:Uid in XAML, Strings.Get in code)
    src/WinDoctor.Core         one folder per feature: Apps, Audit, Boot, Checks, Cleaning, Crashes, Diagnostics, Downloads,
                               Duplicates, Hardware, Leftovers, Maintenance, Network, Platform, Privacy, Processes, Reports,
                               Restore, Search, Settings, Startup, Updates
    tests/WinDoctor.Core.Tests one file per feature, named <Feature>Tests.cs

## Rules

- Safety: every removal goes through DeletionGuard; nothing is deleted without showing it and asking.
- View models use CommunityToolkit.Mvvm ([ObservableProperty], [RelayCommand]); they hold no UI types (no Visibility, brushes, controls).
- Pages bind with x:Bind and an explicit Mode (OneTime for immutable data, OneWay/TwoWay for changing data).
- Pages never reach into MainWindow; they use INavigationService. Dialogs go through IDialogService.
- User-facing text lives in Resources.resw (x:Uid) or Strings.Get in code. Core returns data, not translated sentences, where it can.
- Shared build settings live in Directory.Build.props; package versions in Directory.Packages.props; style rules in .editorconfig.
- Core builds with warnings as errors.

## Audit notes (before this restructure)

- 144 warnings: 92 WUI2011 (x:Bind without a Mode), 52 WUI3001 (field-style [ObservableProperty]). Core: 0.
- Largest files: ReviewModel (479 lines), MainWindow.xaml.cs (413), InsightModel (317), ProcessesModel (284), SystemModel (264).
- MainWindow.xaml.cs mixes shell, scheduling, window bounds, search, updates and navigation.
- Pages call App.MainWindow and App.Settings directly (static access).
- Formatting helpers (FormatAgo, uptime, GB) live in view models.

## What the restructure changed

- Layout: `Shell/`, `Navigation/`, `Services/`, `Platform/` (with `Tray/`), `Features/<Feature>/{View,ViewModel}`, `Controls/`, `Styles/`, `Resources/`.
  Namespaces mirror the folders (`WinDoctor.Features.Overview` covers both View and ViewModel); App namespaces are imported globally in `GlobalUsings.cs`.
- Composition: `App.xaml.cs` is the only composition root (Microsoft.Extensions.DependencyInjection). Pages get their view model with `App.GetService<T>()`;
  everything else receives its dependencies through constructors. Services: settings, navigation, dialogs, theme, notifications, updates,
  taskbar, timers, shell actions, `TimeProvider`.
- `MainWindow` only wires controls. Navigation (sections, back history), window bounds, scan scheduling, shortcuts, the search catalog and
  activation handling each have their own class.
- `ReviewModel` is the shared "scan, tick, confirm, remove" model; each kind of list is a `ReviewSource` (`Features/Review/ViewModel/Sources`).
- View models hold no UI types: results use `NoticeLevel` (Core), timers use `ITimerFactory`, XAML turns data into visuals with `Converters`.
- Logic that is testable moved to Core: relative time and memory formatting, process search and sort, audit reconcile, boot startup matching,
  app search, report saving, setting choices.
- Build: `Directory.Build.props` (language version, nullable, analyzers), `Directory.Packages.props` (all package versions),
  `.editorconfig`; Core builds with warnings as errors. `LangVersion=preview` is required by CommunityToolkit.Mvvm partial properties.
- Deliberately not done: one `Resources.resw` is kept (splitting would need a named ResourceLoader per file); `InsightModel` (317 lines) is
  still one class with a per-kind `LoadAsync`; file-system abstractions for Core were not added because its scanners already take their roots
  and clock as parameters and are tested against real temp folders.

## Coding standards

The code follows the aaronontheweb `csharp-coding-standards` skill (SKILL.md and its four reference files), with the repository style
rules from `.editorconfig` taking priority: `var` everywhere, braces on their own line, multi-line XML summaries, file-scoped namespaces, LF.
The fetch tool returned summaries of the reference files rather than the full text, so the decisions below follow those summaries.

Taken:

- Value objects as `readonly record struct`, validated once, no implicit conversions: `Percent`, `WingetPackageId`, `RestorePointDescription`.
- Immutable records for results and settings: `AppSettings` is a record changed through `ISettingsService.Update`; public Core APIs return
  `IReadOnlyList` and `IReadOnlySet`.
- Pattern matching: `is null` and `is not null`, property patterns for shell menu handlers, switch expressions for result mapping.
  `ArgumentNullException.ThrowIfNull` guards the public Core boundaries.
- Async: every Core async method takes a `CancellationToken` and awaits with `ConfigureAwait(false)`. Winget listing and the Wi-Fi read run
  under a linked timeout, and winget is killed when its caller cancels.
- Domain result types with factory methods for expected failures (`WingetListResult`, `RestoreReadResult`, `RestoreCreateResult`,
  `BootReadResult`, `MaintenanceResult`); exceptions stay for unexpected errors. There is no generic `Result<T>`.
- Composition over inheritance: `IReviewSource` plus the small capability interfaces `IDropTargetSource` and `ISecondaryActionSource`; shared
  texts are static helpers in `ReviewTexts`.
- Performance only where measured: duplicate partial hashing uses `ArrayPool` and static `SHA256.HashData`.
- No reflection-based mapping libraries; mapping is explicit code.

Rejected, and why:

- `ProcessId` and a `ByteSize` quantity type: dozens of call sites (UI bindings, sorting, formatting) for no safety gain.
- `IAsyncEnumerable` for scans: scans report progress through `IProgress<string>` and are consumed as a whole list by the view models.
- Immutable `ReviewRow`: it is an observable row whose selection changes while the user ticks it.
- `Span<T>` in process sampling and file enumeration: no measured hot path there.

## Removing tasks and services

- `Core/Audit/RemovalGuard` decides, from the entry and a `PathProbe` of its program, whether Remove may be offered. Only non-Microsoft entries that are not running and either have a missing program or are already disabled pass; everything else is refused with a reason. `PathProbe` answers Missing only when Windows says so on a ready fixed drive, never because of an access error.
- `RemovalBackup` names the batch folder (`removed-entries\<utc time>`), plans generated backup file names and reads and writes `manifest.json`. `RemovalScripts` builds the elevated PowerShell: every name is validated and single-quoted, file names are generated, and an entry is deleted only after its backup file exists and is not empty. A batch is capped at 8 entries to stay inside the command-line limit.
- `AuditSource` re-checks the guard at removal time, runs one UAC prompt, re-reads Windows to see what really went away, and records each removal in the undo log (`UndoRecord.BackupFolder`). Removed entries stay listed until restored; Restore recreates tasks with `schtasks /create /xml` and services with `reg import`.
- `ReviewModel` gains the optional `IDeleteActionSource` and `IRestoreActionSource` capabilities, the same way it already had `ISecondaryActionSource`. The review list uses `SelectionMode=Multiple`, so every row has a checkbox.

## UI conventions added in 0.2.0

- Page-load handlers (sync void) run their work through UiGuard.RunAsync, which logs a failure to native.log instead of ending the app.
- A review page shows one accent button (Scan or Refresh) in the header. Secondary actions sit in the More actions menu in the footer; the main action stays a plain button next to it.
- Brushes that must also draw in high contrast (the sparklines) are defined in a theme dictionary with an explicit HighContrast entry.
- Backup files are hashed (SHA-256) after a removal, and the hashes are checked before a restore.

## Screenshots

Screenshots are never committed. The UI tests write theirs to 	ests/ui/artifacts (ignored by git), and the README images live on the GitHub CDN. Only the app icons and logos in src/WinDoctor/Assets are images in the repository.
