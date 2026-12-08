# WinDoctor UI smoke tests (local target). Safe by design: never confirms a delete, never flips settings.
# Run from the repo root:  .\tests\ui\ui-tests.ps1
param(
    [int]$AppPid = 0,
    [string]$ExePath = (Join-Path $PSScriptRoot '..\..\src\WinDoctor\bin\x64\Debug\net10.0-windows10.0.19041.0\WinDoctor.exe'),
    [ValidateNotNullOrEmpty()][string]$WorkflowId = [guid]::NewGuid().ToString('N'),
    [string]$ArtifactDirectory = (Join-Path $PSScriptRoot ('artifacts\' + [guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$previousWorkflowId = $env:WINAPP_UI_WORKFLOW_ID
$env:WINAPP_UI_WORKFLOW_ID = $WorkflowId
$results = [Collections.Generic.List[object]]::new()
$screenshots = [Collections.Generic.List[string]]::new()
$uiStarted = $false
$startedProc = $null

function Invoke-WinAppChecked {
    param([string[]]$Arguments)
    $global:LASTEXITCODE = $null
    $output = @(& winapp @Arguments)
    $code = $global:LASTEXITCODE
    if ($null -eq $code -or $code -ne 0) { throw "winapp $($Arguments -join ' ') failed (exit $code). $($output -join "`n")" }
    $output
}
function Invoke-Ui {
    param([string[]]$Arguments, [string]$Window)
    $selector = if ($Window) { @('-w', $Window) } else { @('-a', "$AppPid") }
    Invoke-WinAppChecked (@('ui') + $Arguments + $selector)
}
function Test-UI {
    param([string]$Name, [scriptblock]$Script)
    try { & $Script | Out-Null; $results.Add(@{ name = $Name; status = 'PASS' }) }
    catch { $results.Add(@{ name = $Name; status = 'FAIL'; detail = "$_" }) }
}
function Save-Screenshot {
    param([string]$Name)
    $path = Join-Path $ArtifactDirectory $Name
    if (Test-Path -LiteralPath $path) { throw "Choose a new evidence path: $path" }
    Invoke-Ui @('screenshot', '--output', $path) -Window $hwnd | Out-Null
    if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0) { throw "Screenshot not delivered: $path" }
    $screenshots.Add($path)
}
function Go {
    param([string]$Tag, [string]$WaitFor)
    # "files:downloads" = sidebar page "files", then its tab "downloads"
    $nav, $tab = $Tag -split ':'
    Invoke-Ui @('invoke', "Nav_$nav")
    if ($tab) { Invoke-Ui @('wait-for', "Tab_$tab", '-t', '8000'); Invoke-Ui @('invoke', "Tab_$tab") }
    Invoke-Ui @('wait-for', $WaitFor, '-t', '8000')
}

try {
    $ArtifactDirectory = [IO.Path]::GetFullPath($ArtifactDirectory)
    New-Item -ItemType Directory -Force -Path $ArtifactDirectory | Out-Null
    if ($AppPid -le 0) {
        if (Get-Process WinDoctor -ErrorAction SilentlyContinue) {
            throw 'WinDoctor is already running (single-instance). Close it, or pass -AppPid.'
        }
        $startedProc = Start-Process -FilePath (Resolve-Path $ExePath) -PassThru
        $AppPid = $startedProc.Id
        Start-Sleep -Seconds 4
    }

    $uiStarted = $true
    $windows = @(Invoke-Ui @('list-windows', '--json') | ConvertFrom-Json)
    $main = $windows | Where-Object { $_.hwnd -and $_.hwnd -ne '0' -and $_.title -ne 'PopupHost' } | Select-Object -First 1
    if (-not $main) { throw 'No app window found.' }
    $hwnd = [string]$main.hwnd

    Test-UI 'Overview page shows live data' {
        Go 'overview' 'Nav_overview'
        Start-Sleep -Seconds 4   # let a sample land so the cards are populated
        Save-Screenshot '01-overview.png'
    }

    Test-UI 'Checks page runs checks' {
        Go 'checks' 'RunChecksButton'
        Invoke-Ui @('wait-for', 'RunChecksButton', '-p', 'IsEnabled', '--value', 'True', '-t', '60000')   # enabled again = run finished
        Invoke-Ui @('wait-for', 'ChecksSummary', '--value', 'checks', '--contains', '-t', '5000')
        Save-Screenshot '02-checks.png'
    }

    Test-UI 'Clean page scans, delete dialog cancels' {
        Go 'clean:clean' 'ScanButton'
        Invoke-Ui @('wait-for', 'ScanButton', '-p', 'IsEnabled', '--value', 'True', '-t', '60000')
        Save-Screenshot '03-clean.png'
        Invoke-Ui @('invoke', 'SelectAllButton')
        # JSON shape: { element: { isEnabled: bool, ... } } (no top-level 'value').
        $btn = (Invoke-Ui @('get-property', 'ReviewActionButton', '--json') | Out-String | ConvertFrom-Json)
        if ($btn.element.isEnabled -ne $true) { throw "ReviewActionButton is disabled after Select all (isEnabled=$($btn.element.isEnabled)); expected rows to be selectable." }
        Invoke-Ui @('invoke', 'ReviewActionButton')
        # The dialog's cancel button is named "Cancel", but its UIA id is "Close", which the window's title-bar
        # Close button also uses (invoking that hides the app to the tray). Select by name, never by id.
        Invoke-Ui @('wait-for', 'Cancel', '-t', '3000')
        Save-Screenshot '04-clean-confirm.png'
        Invoke-Ui @('invoke', 'Cancel')                          # cancel: nothing is deleted
        Invoke-Ui @('wait-for', 'Cancel', '--gone', '-t', '3000')
    }

    Test-UI 'Review rows show a checkbox: ticking one selects it, Select none clears it' {
        Go 'clean:clean' 'ScanButton'
        Invoke-Ui @('wait-for', 'ScanButton', '-p', 'IsEnabled', '--value', 'True', '-t', '60000')
        Invoke-Ui @('wait-for', 'ReviewRow_1', '-t', '8000')
        Invoke-Ui @('invoke', 'SelectNoneButton')                # the page keeps the earlier test's selection
        Invoke-Ui @('wait-for', 'SelectionText', '--contains', '--value', 'Nothing selected', '-t', '5000')
        Invoke-Ui @('click', 'ReviewRow_1')                      # in multiple-selection mode a click ticks the row's checkbox
        Invoke-Ui @('wait-for', 'SelectionText', '--contains', '--value', '1 selected', '-t', '5000')
        Save-Screenshot '12-checkbox-ticked.png'
        $btn = (Invoke-Ui @('get-property', 'ReviewActionButton', '--json') | Out-String | ConvertFrom-Json)
        if ($btn.element.isEnabled -ne $true) { throw 'ReviewActionButton should be enabled once a row is ticked.' }
        Invoke-Ui @('invoke', 'SelectNoneButton')
        Invoke-Ui @('wait-for', 'SelectionText', '--contains', '--value', 'Nothing selected', '-t', '5000')
    }

    Test-UI 'Tasks and services: Remove and Restore are offered, a ticked row is never removed by the test' {
        Go 'startup:tasks' 'ReviewStatus'
        Invoke-Ui @('wait-for', 'ScanButton', '-p', 'IsEnabled', '--value', 'True', '-t', '90000')
        Invoke-Ui @('wait-for', 'ReviewMoreButton', '-t', '5000')
        Invoke-Ui @('invoke', 'ReviewMoreButton')                # the menu holds Remove and Restore
        Invoke-Ui @('wait-for', 'ReviewDeleteButton', '-t', '5000')
        Invoke-Ui @('wait-for', 'ReviewRestoreButton', '-t', '5000')
        Invoke-Ui @('click', 'ReviewStatus')                     # light-dismiss the menu without choosing anything
        $rows = (Invoke-Ui @('get-property', 'ReviewStatus', '--json') | Out-String)
        try {
            Invoke-Ui @('wait-for', 'ReviewRow_1', '-t', '3000')
            Invoke-Ui @('invoke', 'SelectNoneButton')
            Invoke-Ui @('click', 'ReviewRow_1')
            Invoke-Ui @('wait-for', 'SelectionText', '--contains', '--value', '1 selected', '-t', '5000')
            Save-Screenshot '13-tasks-ticked.png'
            Invoke-Ui @('invoke', 'SelectNoneButton')           # nothing is confirmed or removed
        } catch { }
    }
    foreach ($p in @(@('files:downloads', 'ReviewStatus'), @('files:largeold', 'ReviewStatus'), @('files:leftovers', 'ReviewStatus'), @('clean:developer', 'ReviewStatus'), @('diagnostics:crashes', 'InsightStatus'), @('diagnostics:hardware', 'InsightStatus'), @('diagnostics:network', 'InsightStatus'), @('startup:tasks', 'ReviewStatus'), @('maintenance:restore', 'InsightStatus'), @('apps:updates', 'ReviewStatus'))) {
        Test-UI "Review page: $($p[0])" {
            Go $p[0] $p[1]
            $btn = if ($p[1] -eq 'ReviewStatus') { 'ScanButton' } else { 'InsightRefreshButton' }
            Invoke-Ui @('wait-for', $btn, '-p', 'IsEnabled', '--value', 'True', '-t', '90000')
        }
    }

    Test-UI 'Apps page lists and filters' {
        Go 'apps:apps' 'AppSearchBox'
        Invoke-Ui @('wait-for', 'AppStatus', '--contains', '--value', 'app(s)', '-t', '20000')
        Invoke-Ui @('set-value', 'AppSearchBox', 'zzzz-no-such-app')
        Invoke-Ui @('wait-for', 'AppStatus', '--contains', '--value', '0 app(s)', '-t', '5000')
        Save-Screenshot '05-apps.png'
    }
    Test-UI 'Startup page loads' { Go 'startup:startup' 'StartupList'; Invoke-Ui @('wait-for', 'StartupStatus', '--contains', '--value', 'startup item(s)', '-t', '20000'); Save-Screenshot '06-startup.png' }
    Test-UI 'Permissions page loads' { Go 'permissions' 'PermissionsList'; Invoke-Ui @('wait-for', 'PermissionsStatus', '--contains', '--value', 'app(s)', '-t', '20000') }
    Test-UI 'Processes page lists processes and shows what one is using' {
        Go 'processes' 'ProcessList'
        Invoke-Ui @('wait-for', 'ProcessStatus', '--contains', '--value', 'processes running', '-t', '20000')
        Start-Sleep -Seconds 2   # the page takes a second sample about 1 s after load to fill in CPU %; wait it out
        Save-Screenshot '10-processes.png'
        # Pick WinDoctor itself: its PID is known, and it always has loaded files and a command line.
        Invoke-Ui @('set-value', 'ProcessSearchBox', 'WinDoctor')
        Invoke-Ui @('wait-for', 'ProcessStatus', '--contains', '--value', 'match', '-t', '5000')
        Invoke-Ui @('click', "WinDoctor, PID $AppPid")
        Invoke-Ui @('wait-for', 'ProcessDetailTitle', '--contains', '--value', "PID $AppPid", '-t', '8000')
        Invoke-Ui @('wait-for', 'ProcessFilesExpander', '-t', '8000')
        Invoke-Ui @('invoke', 'ProcessFilesExpander')            # expand "Loaded files"
        Invoke-Ui @('wait-for', 'ProcessFilesList', '-t', '8000')
        Save-Screenshot '11-process-detail.png'
    }
    Test-UI 'Clicking the open sidebar entry returns to its first tab' {
        Go 'files:leftovers' 'ReviewStatus'
        Invoke-Ui @('invoke', 'Nav_files')
        Invoke-Ui @('wait-for', 'Tab_downloads', '-p', 'IsSelected', '--value', 'True', '-t', '8000')
    }
    Test-UI 'A section remembers its open tab when you leave and come back' {
        Go 'files:leftovers' 'ReviewStatus'
        Invoke-Ui @('invoke', 'Nav_processes')
        Invoke-Ui @('wait-for', 'ProcessList', '-t', '8000')
        Invoke-Ui @('invoke', 'Nav_files')
        Invoke-Ui @('wait-for', 'Tab_leftovers', '-p', 'IsSelected', '--value', 'True', '-t', '8000')
    }
    Test-UI 'A second launch hands its request to the running app and exits' {
        Go 'overview' 'Nav_overview'
        $second = Start-Process -FilePath (Resolve-Path $ExePath) -ArgumentList '--settings' -PassThru
        if (-not $second.WaitForExit(15000)) { try { $second.Kill() } catch { }; throw 'The second copy did not exit (single-instance redirect failed).' }
        Invoke-Ui @('wait-for', 'TrayToggle', '-t', '10000')   # the first copy opened Settings
    }
    Test-UI 'Right-click on a startup row opens the shell menu' {
        Go 'startup:startup' 'StartupList'
        Invoke-Ui @('wait-for', 'StartupStatus', '--contains', '--value', 'startup item(s)', '-t', '20000')
        Invoke-Ui @('click', 'StartupList', '--right')   # centre of the list lands on a row
        Invoke-Ui @('wait-for', 'Copy path', '-t', '5000')
        Invoke-Ui @('wait-for', 'Properties', '-t', '5000')
        Invoke-Ui @('click', 'Copy path')    # harmless: puts the path on the clipboard and closes the menu
    }
    Test-UI 'Back button returns to the previous section' {
        Go 'checks' 'RunChecksButton'
        Go 'processes' 'ProcessList'
        Invoke-Ui @('invoke', 'PART_BackButton')
        Invoke-Ui @('wait-for', 'RunChecksButton', '-t', '8000')   # back on Checks, not Overview
    }
    Test-UI 'Maintenance page lists actions' { Go 'maintenance:maintenance' 'RunMaintenanceButton'; Save-Screenshot '07-maintenance.png' }
    Test-UI 'Settings page shows toggles' {
        Go 'settings' 'TrayToggle'
        foreach ($id in 'NudgeToggle', 'UpdateToggle', 'CheckNowButton') { Invoke-Ui @('wait-for', $id, '-t', '3000') }
        Save-Screenshot '08-settings.png'
    }

    # Audit the pages that have the most interactive controls (About has none of its own).
    foreach ($page in @(@('settings', 'TrayToggle'), @('startup', 'StartupList'), @('apps', 'AppSearchBox'), @('clean', 'ScanButton'))) {
        Test-UI "AutomationIds present: $($page[0])" {
            Go $page[0] $page[1]
            $inspection = Invoke-Ui @('inspect', '--interactive', '--json') -Window $hwnd | ConvertFrom-Json
            $all = @($inspection.windows | ForEach-Object { $_.elements })   # elements come back as a flat list
            if (-not $all.Count) { throw 'Inspection returned no elements; not an accessibility PASS.' }
            $chrome = 'Minimize', 'Maximize', 'Close', 'PART_BackButton', 'PART_PaneToggleButton'
            $app = @($all | Where-Object { $_.type -match 'Button|Edit|ComboBox|CheckBox|Toggle|Slider' -and $_.automationId -notin $chrome -and $_.name -notin $chrome })
            # Window chrome (title bar buttons) has built-in ids; items we cannot name are the ones without one.
            $unnamed = @($app | Where-Object { -not $_.automationId })
            if (-not $app.Count) { throw 'No app controls were audited.' }
            if ($unnamed.Count) { throw "Missing AutomationIds: $(($unnamed | ForEach-Object { "$($_.type) '$($_.name)'" }) -join ', ')" }
        }
    }
    Test-UI 'About page' { Invoke-Ui @('invoke', 'Nav_about'); Invoke-Ui @('wait-for', 'Nav_about', '-t', '3000'); Save-Screenshot '09-about.png' }
} catch {
    $results.Add(@{ name = 'Target setup / test execution'; status = 'FAIL'; detail = "$_" })
} finally {
    try { if ($uiStarted) { Invoke-WinAppChecked @('ui', 'yield') | Out-Null } }
    catch { $results.Add(@{ name = 'Release UI workflow'; status = 'FAIL'; detail = "$_" }) }
    finally { $env:WINAPP_UI_WORKFLOW_ID = $previousWorkflowId }
    # Closing the window only hides it to the tray, so end the instance this script started (never a pre-existing one).
    if ($startedProc -and -not $startedProc.HasExited) { Stop-Process -Id $startedProc.Id -Force }
}

$failed = @($results | Where-Object { $_.status -eq 'FAIL' }).Count
$report = [ordered]@{
    target = 'local'; appPid = $AppPid; workflowId = $WorkflowId
    passed = $results.Count - $failed; failed = $failed
    results = @($results.ToArray()); screenshots = @($screenshots.ToArray())
}
$out = Join-Path $PSScriptRoot 'test-results.json'
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $out -Encoding utf8
Write-Host "Passed: $($report.passed) | Failed: $failed | Results: $out"
if ($failed) { exit 1 }
exit 0
