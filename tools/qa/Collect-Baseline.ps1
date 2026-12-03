# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateRange(0, 900)]
    [int]$IdleSeconds = 0,

    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

function Get-ToolVersions {
    param([string]$Name, [string]$Argument, [regex]$VersionPattern)

    $command = Get-Command -Name $Name -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if (-not $command) {
        return [ordered]@{ status = 'not_found'; versions = @() }
    }

    try {
        $lines = @(& $command.Source $Argument 2>$null)
        if ($LASTEXITCODE -ne 0) {
            return [ordered]@{ status = 'error'; versions = @() }
        }
        $versions = @(foreach ($line in $lines) {
            $match = $VersionPattern.Match([string]$line)
            if ($match.Success) { $match.Groups[1].Value }
        })
        $status = if ($versions.Count) { 'found' } else { 'version_unavailable' }
        return [ordered]@{ status = $status; versions = $versions }
    }
    catch {
        return [ordered]@{ status = 'error'; versions = @() }
    }
}

function Get-KnownTaskbarTools {
    $names = @('WinTkaa', 'WinTkaa.Core', 'WinTkaa.Recovery', 'TranslucentTB', 'Windhawk', 'windhawkengine')
    $processes = @(Get-Process -Name $names -ErrorAction SilentlyContinue)
    foreach ($process in $processes) {
        try { $process.ProcessName.ToLowerInvariant() }
        finally { $process.Dispose() }
    }
}

function Get-ExplorerProcesses {
    param([int]$SessionId)

    foreach ($process in @(Get-Process -Name explorer -ErrorAction SilentlyContinue)) {
        try {
            if ($process.SessionId -ne $SessionId) { continue }
            $path = $process.Path
            $version = if ($path) {
                $v = [Diagnostics.FileVersionInfo]::GetVersionInfo($path)
                '{0}.{1}.{2}.{3}' -f $v.FileMajorPart, $v.FileMinorPart, $v.FileBuildPart, $v.FilePrivatePart
            }
            $cpu = $process.CPU
            $started = $process.StartTime
            [pscustomobject]@{
                Key        = '{0}/{1}' -f $process.Id, $started.ToUniversalTime().Ticks
                Version    = $version
                CpuSeconds = $cpu
            }
        }
        catch {
            [pscustomobject]@{ Key = $null; Version = $null; CpuSeconds = $null }
        }
        finally { $process.Dispose() }
    }
}

function Get-ExplorerIdleResult {
    param(
        [array]$Before,
        [array]$After,
        [double]$ElapsedSeconds,
        [int]$LogicalProcessors
    )

    if ($Before.Count -eq 0 -or $After.Count -eq 0) {
        return [ordered]@{ status = 'unavailable'; reason = 'explorer_missing' }
    }
    foreach ($sample in ($Before + $After)) {
        if (-not $sample.Key -or $null -eq $sample.CpuSeconds) {
            return [ordered]@{ status = 'unavailable'; reason = 'explorer_sample_missing' }
        }
    }

    $beforeByKey = @{}
    foreach ($sample in $Before) { $beforeByKey[$sample.Key] = $sample.CpuSeconds }
    if ($Before.Count -ne $After.Count) {
        return [ordered]@{ status = 'unavailable'; reason = 'explorer_processes_changed' }
    }

    $cpuSeconds = 0.0
    foreach ($sample in $After) {
        if (-not $beforeByKey.ContainsKey($sample.Key) -or $sample.CpuSeconds -lt $beforeByKey[$sample.Key]) {
            return [ordered]@{ status = 'unavailable'; reason = 'explorer_processes_changed' }
        }
        $cpuSeconds += $sample.CpuSeconds - $beforeByKey[$sample.Key]
    }
    if ($ElapsedSeconds -le 0 -or $LogicalProcessors -le 0) {
        return [ordered]@{ status = 'unavailable'; reason = 'invalid_sampling_interval' }
    }

    return [ordered]@{
        status                 = 'sampled'
        elapsedSeconds         = [Math]::Round($ElapsedSeconds, 3)
        explorerCount          = $Before.Count
        explorerCpuSeconds     = [Math]::Round($cpuSeconds, 4)
        logicalProcessors      = $LogicalProcessors
        explorerCpuPercent     = [Math]::Round(100 * $cpuSeconds / ($ElapsedSeconds * $LogicalProcessors), 4)
    }
}

function Get-DisplayTopology {
    try {
        Add-Type -AssemblyName System.Windows.Forms
        $screens = @(foreach ($screen in [Windows.Forms.Screen]::AllScreens) {
            [ordered]@{
                display = $screen.DeviceName
                primary = $screen.Primary
                bounds = [ordered]@{
                    x = $screen.Bounds.X
                    y = $screen.Bounds.Y
                    width = $screen.Bounds.Width
                    height = $screen.Bounds.Height
                }
            }
        })
        $status = if ($screens.Count) { 'found' } else { 'unavailable' }
        return [ordered]@{ status = $status; screens = $screens }
    }
    catch {
        return [ordered]@{ status = 'unavailable'; screens = @() }
    }
}

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Collect-Baseline.ps1 must run in the interactive Windows desktop session.'
}
if (-not [Environment]::UserInteractive) {
    throw 'Open PowerShell on the Windows desktop to collect the M01 baseline.'
}

$capturedAt = [DateTime]::UtcNow
$buildInfo = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
if ($buildInfo.CurrentBuild -notmatch '^\d+$' -or $null -eq $buildInfo.UBR -or $buildInfo.UBR -notmatch '^\d+$') {
    throw 'The exact Windows build and UBR are unavailable.'
}
$hostProcess = [Diagnostics.Process]::GetCurrentProcess()
try { $sessionId = $hostProcess.SessionId }
finally { $hostProcess.Dispose() }
$architecture = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
$explorer = @(Get-ExplorerProcesses -SessionId $sessionId)
$knownTools = @(Get-KnownTaskbarTools | Sort-Object -Unique)
$explorerVersions = @($explorer | ForEach-Object Version | Where-Object { $_ } | Sort-Object -Unique)
$report = [ordered]@{
    schemaVersion = 1
    capturedAtUtc = $capturedAt.ToString('o')
    windows = [ordered]@{
        build = [int]$buildInfo.CurrentBuild
        ubr = [int]$buildInfo.UBR
        buildWithUbr = '{0}.{1}' -f $buildInfo.CurrentBuild, $buildInfo.UBR
        displayVersion = $buildInfo.DisplayVersion
        editionId = $buildInfo.EditionID
        architecture = $architecture
    }
    explorer = [ordered]@{ processCount = $explorer.Count; fileVersions = $explorerVersions }
    displays = Get-DisplayTopology
    toolchain = [ordered]@{
        git = Get-ToolVersions 'git' '--version' '^git version ([0-9][0-9A-Za-z.+-]*)'
        cmake = Get-ToolVersions 'cmake' '--version' '^cmake version ([0-9][0-9A-Za-z.+-]*)'
        dotnetSdks = Get-ToolVersions 'dotnet' '--list-sdks' '^([0-9][0-9A-Za-z.+-]*)\s+\['
    }
    detectedTaskbarTools = $knownTools
    idle = [ordered]@{ status = 'not_run'; reason = 'idle_sample_not_requested' }
}

if ($IdleSeconds -gt 0) {
    if ($knownTools.Count) {
        $report.idle = [ordered]@{ status = 'not_run'; reason = 'known_taskbar_tool_active' }
    }
    else {
        Write-Host ('Measuring Explorer baseline for {0} s. Leave the desktop idle.' -f $IdleSeconds)
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $before = @(Get-ExplorerProcesses -SessionId $sessionId)
        $startMidpoint = $clock.Elapsed.TotalSeconds / 2
        if ($before.Count) {
            Start-Sleep -Seconds $IdleSeconds
            $endStart = $clock.Elapsed.TotalSeconds
            $after = @(Get-ExplorerProcesses -SessionId $sessionId)
            $endMidpoint = ($endStart + $clock.Elapsed.TotalSeconds) / 2
            $toolsAfter = @(Get-KnownTaskbarTools | Sort-Object -Unique)
            if ($toolsAfter.Count) {
                $report.detectedTaskbarTools = $toolsAfter
                $report.idle = [ordered]@{ status = 'unavailable'; reason = 'known_taskbar_tool_started' }
            }
            else {
                $report.idle = Get-ExplorerIdleResult $before $after ($endMidpoint - $startMidpoint) ([Environment]::ProcessorCount)
            }
        }
        else {
            $report.idle = [ordered]@{ status = 'unavailable'; reason = 'explorer_missing' }
        }
    }
}

$json = $report | ConvertTo-Json -Depth 6
if ($OutputPath) {
    $absolutePath = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes($json + [Environment]::NewLine)
    $stream = [IO.File]::Open($absolutePath, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
    try { $stream.Write($bytes, 0, $bytes.Length) }
    finally { $stream.Dispose() }
}
$json
