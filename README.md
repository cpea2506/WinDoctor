# WinDoctor

Finds out why a Windows 11 PC feels slow and what is safe to clean. The same idea as [MacDoctor](https://github.com/cpea2506/MacDoctor), built with WinUI 3 (Windows App SDK) on .NET 10.

It shows what it will touch, asks before anything irreversible, and sends undoable things to the Recycle Bin. The app runs as a normal user. Admin tasks ask for approval one at a time (UAC).

## What it does
- **Overview**: live CPU, memory and disk, ranked causes of slowness, busiest apps.
- **Checks** (15): disk, restart, search, uptime, security, Secure Boot, updates, drivers, crashes, Defender definitions, battery, services, proxy and hosts, system storage, WSL and Docker disks. Export as HTML or JSON.
- **Clean / Downloads / Large and old / Leftovers / Developer data**: scan, tick, confirm, remove.
- **Apps**: installed apps by size; Uninstall opens the app's own uninstaller.
- **Startup**: switch startup programs on or off (reversible), remove broken entries.
- **Maintenance**: SFC, DISM, search index rebuild, DNS flush, network reset, Windows Update reset.
- **Permissions**: which apps can use camera, microphone and location (read-only).
- **Notification area icon** with the health verdict; optional notifications for lasting problems.

## Build
    dotnet build src/WinDoctor.App -p:Platform=x64
    dotnet test tests/WinDoctor.Core.Tests
    src\WinDoctor.App\bin\x64\Debug\net10.0-windows10.0.19041.0\WinDoctor.App.exe

Needs the .NET 10 SDK on Windows 10 1809 or newer. See `docs/ARCHITECTURE.md` for the layout and the rules the code follows.

## Release
Add a section for the version to `CHANGELOG.md`, then push a tag:

    git tag v0.2.0
    git push origin v0.2.0

The release workflow tests, publishes a self-contained x64 build, zips it with a `.sha256` file, and creates the GitHub release. The app looks for new releases in `cpea2506/WinDoctor` (`UpdateChecker.Repo`). Change that constant if the repository lives elsewhere. The zip is not code-signed, so Windows SmartScreen may warn on first run.

## Layout
    src/WinDoctor.Core   checks, rules, scanners, guards (no UI, unit tested)
    src/WinDoctor.App    WinUI 3 app
    tests/               xUnit tests
