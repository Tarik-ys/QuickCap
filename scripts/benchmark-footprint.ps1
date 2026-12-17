[CmdletBinding()]
param(
    [string]$ExecutablePath = "",
    [string]$Configuration = "Release",
    [int]$WaitSeconds = 3,
    [string]$OutputJsonPath = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
if ([string]::IsNullOrWhiteSpace($ExecutablePath)) {
    $candidates = @(
        (Join-Path $repoRoot "publish-smoke\QuickCap.exe"),
        (Join-Path $repoRoot "bin\$Configuration\net8.0-windows7.0\win-x64\publish\QuickCap.exe"),
        (Join-Path $repoRoot "bin\$Configuration\net8.0-windows7.0\QuickCap.exe")
    )
    $ExecutablePath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($ExecutablePath) -or -not (Test-Path $ExecutablePath)) {
    throw "QuickCap.exe not found. Pass -ExecutablePath or build/publish QuickCap first."
}

$exeItem = Get-Item $ExecutablePath
$exeDir = $exeItem.DirectoryName

$allFiles = Get-ChildItem -Path $exeDir -File -Recurse
$appFiles = $allFiles | Where-Object { $_.FullName -notmatch '[\\/]ffmpeg[\\/]' }
$exeSizeMb = [Math]::Round($exeItem.Length / 1MB, 2)
$appFootprintMb = [Math]::Round((($appFiles | Measure-Object -Property Length -Sum).Sum) / 1MB, 2)
$totalFootprintMb = [Math]::Round((($allFiles | Measure-Object -Property Length -Sum).Sum) / 1MB, 2)

$versionOutput = (& $ExecutablePath --version | Out-String).Trim()
$diagnosticsRaw = (& $ExecutablePath --diagnostics | Out-String).Trim()

$sw = [System.Diagnostics.Stopwatch]::StartNew()
$proc = $null
$workingSetMb = 0.0
$privateMb = 0.0
$pagedMb = 0.0

try {
    $proc = Start-Process -FilePath $ExecutablePath -ArgumentList "--portable" -PassThru
    try {
        $proc.WaitForInputIdle(5000) | Out-Null
    }
    catch {
    }
    $sw.Stop()

    Start-Sleep -Seconds ([Math]::Max(1, $WaitSeconds))
    $proc.Refresh()
    if ($proc.HasExited) {
        Write-Warning "QuickCap exited early (possibly another QuickCap instance is already running)."
    }
    else {
        $workingSetMb = [Math]::Round($proc.WorkingSet64 / 1MB, 2)
        $privateMb = [Math]::Round($proc.PrivateMemorySize64 / 1MB, 2)
        $pagedMb = [Math]::Round($proc.PagedMemorySize64 / 1MB, 2)
    }
}
finally {
    if ($null -ne $proc -and -not $proc.HasExited) {
        $proc.CloseMainWindow() | Out-Null
        if (-not $proc.WaitForExit(2000)) {
            $proc.Kill()
            $proc.WaitForExit(3000) | Out-Null
        }
    }
}

$report = [PSCustomObject]@{
    Version = $versionOutput
    ExecutablePath = $exeItem.FullName
    ExecutableSizeMb = $exeSizeMb
    AppFolderWithoutFfmpegMb = $appFootprintMb
    TotalFolderWithFfmpegMb = $totalFootprintMb
    StartupInputIdleMs = [Math]::Round($sw.Elapsed.TotalMilliseconds, 1)
    IdleWorkingSetMb = $workingSetMb
    IdlePrivateMemoryMb = $privateMb
    IdlePagedMemoryMb = $pagedMb
    DiagnosticsJson = $diagnosticsRaw
}

Write-Host ""
Write-Host "QuickCap Footprint Benchmark"
Write-Host "----------------------------"
Write-Host ("Version             : {0}" -f $report.Version)
Write-Host ("QuickCap.exe Size   : {0:N2} MB" -f $report.ExecutableSizeMb)
Write-Host ("Folder (excl FFmpeg): {0:N2} MB" -f $report.AppFolderWithoutFfmpegMb)
Write-Host ("Folder (incl FFmpeg): {0:N2} MB" -f $report.TotalFolderWithFfmpegMb)
Write-Host ("Startup InputIdle   : {0:N1} ms" -f $report.StartupInputIdleMs)
Write-Host ("Idle Working Set    : {0:N2} MB" -f $report.IdleWorkingSetMb)
Write-Host ("Idle Private Bytes  : {0:N2} MB" -f $report.IdlePrivateMemoryMb)

if (-not [string]::IsNullOrWhiteSpace($OutputJsonPath)) {
    $outParent = Split-Path -Path $OutputJsonPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($outParent)) {
        New-Item -ItemType Directory -Path $outParent -Force | Out-Null
    }
    $report | ConvertTo-Json -Depth 4 | Set-Content -Path $OutputJsonPath -Encoding UTF8
    Write-Host "Saved JSON benchmark report to $OutputJsonPath"
}
