# Changelog

## Unreleased

- Review lists show a checkbox on every row, so it is clear what is selected. Select all and none, Ctrl+A, Space and Delete work as before.
- Tasks and services: Remove for non-Microsoft entries that are clearly unused (the program is gone, or the entry is already disabled). A guard refuses Microsoft and Windows entries, running or system-critical services and anything it cannot verify. Each removal is backed up first and can be undone with Restore removed entries.

## 0.1.0

First release.

- Overview: health score with a plain-language verdict, live CPU, memory and storage, busiest apps, a 14-day space-freed chart, and one-click Scan now, Clean up and Export report.
- Checks (15): disk health, pending restart, Windows Search, uptime, security, Secure Boot, Windows Update, drivers, crashes, Defender definitions, battery wear, failing services, proxy and hosts file, system storage (hibernation, page file, Windows.old), WSL and Docker disks. Export as HTML or JSON.
- Processes: live list with details, parent process and loaded modules. It only reads.
- Diagnostics: crashes and blue screens explained in plain language, disk and battery health, boot time per startup item, and a network panel (DNS, Wi-Fi quality, on-demand latency test).
- Clean: temp files and caches, browser caches (Edge, Chrome, Brave, Firefox; never cookies, history or passwords) and developer caches. Review first, then remove.
- Files: old Downloads, large and old files, duplicate files (always keeps one copy) and leftovers from uninstalled apps. Drop a folder on a page to scan it. Removals go to the Recycle Bin unless the files are caches that rebuild themselves.
- Apps: installed apps by size with each app's own uninstaller, and winget updates you can review and apply.
- Startup and tasks: turn startup programs on or off, remove broken entries, and audit non-Microsoft scheduled tasks and services with undo information.
- Permissions: which apps can use the camera, microphone and location.
- Maintenance: system file check, DISM repair, Defender quick scan, search index rebuild, DNS flush, network reset, Windows Update reset, and restore points (list and create).
- Native Windows 11 shell: Mica, title-bar search (Ctrl+K), grouped navigation with tabs, back navigation, Settings-style page, saved window position, light, dark and high contrast.
- Windows integration: toast notifications with actions, jump list, taskbar progress, start at sign-in, scheduled scans (off by default), notification area icon, single instance with `--scan`, `--clean` and `--settings` hand-off.
- Context menus, multi-select and the Delete key on review lists. Keyboard shortcuts: Ctrl+K, Ctrl+1 to 9, F5 or Ctrl+R, Ctrl+A, Ctrl+, and Alt+Left.
- Daily check for a newer release (can be turned off). No account, no telemetry.