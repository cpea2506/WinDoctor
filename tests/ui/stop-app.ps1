# Shows what is holding WinDoctor's build output, and (with -Kill) stops only WinDoctor.App.
#   .\tests\ui\stop-app.ps1          list only (safe)
#   .\tests\ui\stop-app.ps1 -Kill    list, then stop WinDoctor.App processes
param([switch]$Kill)

$ErrorActionPreference = 'Stop'
$bin = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\src\WinDoctor.App\bin'))

# 1. WinDoctor itself (the usual culprit: closing the window only hides it in the tray).
$app = @(Get-Process -Name 'WinDoctor.App' -ErrorAction SilentlyContinue)

# 2. Any other process that has a file loaded from the build output (build servers, test hosts, debuggers).
$holders = foreach ($p in Get-Process) {
    try {
        $hit = $p.Modules | Where-Object { $_.FileName -like "$bin\*" } | Select-Object -First 1
        if ($hit) { [pscustomobject]@{ Id = $p.Id; Name = $p.ProcessName; Started = $p.StartTime; Holding = $hit.FileName } }
    } catch { } # protected or exited process: cannot be holding our files via a readable module list
}

if (-not $holders) { Write-Host 'Nothing is holding the build output.' }
else { $holders | Format-Table Id, Name, Started, Holding -AutoSize | Out-String -Width 200 | Write-Host }

if ($Kill) {
    foreach ($p in $app) {
        Write-Host "Stopping WinDoctor.App (PID $($p.Id))"
        $null = $p.CloseMainWindow()          # hides to tray when the tray is on, so do not rely on it
        if (-not $p.WaitForExit(2000)) { Stop-Process -Id $p.Id -Force }
    }
    $others = @($holders | Where-Object { $_.Name -ne 'WinDoctor.App' })
    if ($others) { Write-Host "Not stopping other processes: $(($others | ForEach-Object { "$($_.Name) ($($_.Id))" }) -join ', ')" }
}
