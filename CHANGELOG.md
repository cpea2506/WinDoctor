# Changelog

## 0.1.0

First release.

- Overview: live CPU, memory and disk, ranked "why is it slow" causes, busiest apps.
- Checks (15): disk health, pending restart, Windows Search, uptime, security, Secure Boot, Windows Update, drivers, crashes, Defender definitions, battery wear, failing services, proxy and hosts file, system storage (hibernation, page file, Windows.old), WSL and Docker disks.
- Export the check results as an HTML or JSON report.
- Apps: installed desktop apps by size, with a button that opens each app's own uninstaller.
- Clean, Downloads, Large and old, Leftovers, Developer data: review first, then remove. Recycle Bin unless the files are caches that rebuild themselves.
- Startup: turn startup programs on or off, remove broken entries.
- Maintenance: system file check, DISM repair, Defender quick scan, search index rebuild, DNS flush, network reset, Windows Update reset.
- Permissions: which apps can use the camera, microphone and location.
- Notification area icon showing health, optional notifications for lasting problems (off by default).
- Daily check for a newer release (can be turned off).
- Keyboard shortcuts: F5 or Ctrl+R to rescan, Delete for the main action on review pages, Ctrl+, for Settings.
- Overview adapts to narrow windows. A short first-run tip explains that nothing is removed without asking.
- Only one copy runs at a time; launching again brings the first one forward.
