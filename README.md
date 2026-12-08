# WinDoctor

**Find out why your Windows PC feels slow, and clean it up safely.**

WinDoctor looks at your PC, tells you in plain language what is wrong, and helps you fix it. It shows exactly what it would touch, asks before anything is removed, and sends undoable things to the Recycle Bin. It is a native Windows 11 app built with WinUI 3, and it is the Windows sibling of [MacDoctor](https://github.com/cpea2506/MacDoctor).

<img width="1106" height="570" alt="Overview: health score, CPU, memory and storage at a glance" src="https://github.com/user-attachments/assets/82e6b990-c768-4cc9-be8b-d79b6c48862c" />

## Why use it

- **A clear answer.** One health score and a short verdict instead of a wall of numbers.
- **Safe by design.** Nothing is deleted without a review screen and a confirmation. Cleaned files go to the Recycle Bin whenever Windows allows it.
- **No surprises.** It runs as a normal user. Anything that needs administrator rights asks for approval one task at a time (UAC).
- **Private.** No account, no telemetry. See [Privacy](#privacy).

## Install

1. Download the latest `WinDoctor-vX.Y.Z-win-x64.zip` from the [Releases](https://github.com/cpea2506/WinDoctor/releases) page.
2. Optional: compare the zip with its `.sha256` file (`Get-FileHash <zip> -Algorithm SHA256`).
3. Extract the zip anywhere and run `WinDoctor.exe`. There is no installer, and nothing else needs to be installed.

Requires Windows 10 version 1809 or newer (Windows 11 recommended), 64-bit. The release is not code-signed yet, so Windows SmartScreen may warn on the first run: choose **More info**, then **Run anyway**.

## Quick start

1. Open **Overview** and press **Scan now**. You get a health score and the likeliest reasons the PC feels slow.
2. Open **Checks** to see 15 health checks (updates, security, drivers, disk health and more) with what to do about each one.
3. Press **Clean up**, or open **Clean** and **Files**. Pick what to remove, review the list, and confirm.

Press **Ctrl+K** at any time to search every page and action.

## What it does

| Area | What you get |
| --- | --- |
| **Overview** | Health score, live CPU, memory and storage, busiest apps, a chart of space freed over 14 days, and an HTML health report you can export. |
| **Checks** | 15 checks: disk health, pending restart, Windows Search, uptime, security, Secure Boot, Windows Update, drivers, crashes, Defender definitions, battery wear, failing services, proxy and hosts file, system storage, WSL and Docker disks. |
| **Processes** | What is using CPU and memory right now, with details, parent process and loaded modules. |
| **Diagnostics** | Crashes and blue screens explained in plain language, disk and battery health, boot time per startup item, and a network panel (DNS, Wi-Fi quality, latency on demand). |
| **Clean** | Temp files and caches, browser caches (Edge, Chrome, Brave, Firefox; cookies and passwords are never touched), and developer caches such as NuGet, npm, pip, Gradle and Cargo. |
| **Files** | Old Downloads, large and old files, duplicate files (always keeps one copy), and leftovers from uninstalled apps. Drag a folder onto the page to scan it. |
| **Apps** | Installed apps by size with a button to open each app's own uninstaller, plus winget updates you can review and apply. |
| **Startup and tasks** | Turn startup programs on or off, remove broken entries, and audit non-Microsoft scheduled tasks and services: disable them (with undo information), or remove the clearly unused ones (program gone, or already disabled) after a backup you can restore from. |
| **Permissions** | Which apps can use your camera, microphone and location. Read-only. |
| **Maintenance** | System file check, DISM repair, Defender quick scan, search index rebuild, DNS flush, network reset, Windows Update reset, and restore points (list and create). |

| | |
| --- | --- |
| <img width="1106" height="772" alt="Checks: 15 health checks with advice" src="https://github.com/user-attachments/assets/93259bfe-e4e5-4a43-91d7-221960bc0e2d" /> | <img width="1106" height="772" alt="Clean: review what can be freed before removing anything" src="https://github.com/user-attachments/assets/0765c63a-08a6-487f-8127-98e42d2247d3" /> |
| <img width="1106" height="470" alt="Diagnostics: drive health, crashes, boot time and network" src="https://github.com/user-attachments/assets/15b5bd50-fcf0-4221-81b7-126fcdbd72ae" /> | <img width="1106" height="773" alt="Maintenance: repair tasks that ask before they run" src="https://github.com/user-attachments/assets/559677a1-a107-439e-ad32-7bb8c43d8387" /> |

## Everyday features

- **Scheduled scans.** Run a scan daily or weekly in the background and get a notification with the result (off by default).
- **Notification area icon** that shows your health and offers Scan now.
- **Jump list and command line.** Right-click the taskbar icon for Scan now and Clean up. `WinDoctor.exe --scan`, `--clean` and `--settings` hand off to the running copy.
- **Start at sign-in**, theme (match Windows, light or dark) and notifications are in **Settings**.
- **Native feel.** Light and dark themes, Mica backdrop, high contrast, keyboard navigation, saved window position, and a screen-reader friendly layout.

<img width="1106" height="773" alt="Settings: theme, sign-in, notifications and scheduled scans" src="https://github.com/user-attachments/assets/acaea83b-e690-44aa-8910-f5200f5a0a7c" />

### Keyboard shortcuts

| Keys | Action |
| --- | --- |
| Ctrl+K | Search pages and actions |
| Ctrl+1 to Ctrl+9 | Jump to a page |
| F5 or Ctrl+R | Rescan the current page |
| Delete | Main action on review pages (asks first) |
| Ctrl+A | Select all on review pages |
| Space | Tick or untick the focused row on review pages |
| Ctrl+, | Settings |
| Alt+Left | Back |

## Safety

- Every removal goes through one guard that refuses anything outside the folders a cleanup is allowed to touch, and anything that is a link.
- You always see the list first. You choose what goes.
- Files go to the Recycle Bin unless they are caches that rebuild themselves.
- Duplicates always keep one copy, and program and package folders are skipped.
- Disabling a task or service saves undo information first. Nothing is deleted or stopped.
- Removing a task or service is offered only for entries that are not from Microsoft or Windows and are clearly unused: their program no longer exists, or they are already disabled. Running or system-critical entries, and anything WinDoctor cannot verify, stay Disable-only. Each removal asks for administrator approval once, backs the entry up first (task XML, service definition and key export) to `%LOCALAPPDATA%\WinDoctor\removed-entries`, and can be undone with Restore removed entries.
- Every row in a review list has a checkbox, so you see exactly what is ticked before anything happens.

## Privacy

WinDoctor has no account and sends no telemetry. The only network use is:

- A daily check for a newer release on GitHub (turn it off in Settings).
- The latency test on the Network tab, which pings your router and `1.1.1.1` only when you press the button.
- `winget`, only when you open App updates and press upgrade.

Settings, history and undo information live in `%LOCALAPPDATA%\WinDoctor`. To remove WinDoctor, delete the folder you extracted and that data folder.

## Troubleshooting

- **A UAC prompt appears.** Some actions (boot log, restore points, task changes, repairs) need administrator rights. Approve only if you started the action.
- **Boot time or SMART details are empty.** They need administrator rights. Open the page and press the "Read with administrator approval" button.
- **The Wi-Fi panel is blank.** It reads English Windows labels today.
- **Something crashed.** Details are written to `%LOCALAPPDATA%\WinDoctor\native.log`. Please include it in a bug report.

## For developers

### Build and run

    dotnet build WinDoctor.sln -p:Platform=x64
    dotnet test tests/WinDoctor.Core.Tests
    dotnet run --project src/WinDoctor -p:Platform=x64

Needs the .NET 10 SDK on Windows. WinUI UI tests live in `tests/ui` (they drive the real app through UI Automation with the `winapp` CLI; close WinDoctor first, it is single-instance).

### Layout

    src/WinDoctor        WinUI 3 app: Shell, Navigation, Services, Platform, Features/<Feature>/{View,ViewModel}
    src/WinDoctor.Core   checks, rules, scanners and guards (no UI, unit tested)
    tests/               xUnit tests for Core, and UI Automation tests

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the rules the code follows (Core stays UI-free, MVVM with CommunityToolkit.Mvvm, dependency injection, every removal goes through `DeletionGuard`). Code style is enforced by `.editorconfig`; format XAML with XamlStyler (`dotnet tool restore`, then `dotnet tool run xstyler -- -d src -c Settings.XamlStyler -r`).

### Release

Add a section for the version to `CHANGELOG.md`, then push a tag:

    git tag v0.2.0
    git push origin v0.2.0

The release workflow builds, tests, publishes a self-contained x64 build, zips it with a `.sha256` file, and creates the GitHub release. The app looks for new releases in `cpea2506/WinDoctor` (`UpdateChecker.Repo`); change that constant if the repository lives elsewhere.

### Contributing

Issues and pull requests are welcome. Keep changes small, run the tests, and follow the existing style (`var`, braces on their own line, LF endings, documented public API). Commit subjects are short and imperative, with details as one-line bullets in the body.
