# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$CorePath,
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'
$scriptDirectory = [IO.Path]::GetDirectoryName($MyInvocation.MyCommand.Path)
if (-not $CorePath) {
    if (-not $scriptDirectory) {
        throw 'Run START-M05-QA.cmd from the extracted package or pass -CorePath.'
    }
    $CorePath = Join-Path $scriptDirectory 'WinTkaa.Core.exe'
}
$core = (Get-Item -LiteralPath $CorePath).FullName
if (-not $OutputPath) {
    $reportDirectory = if ($scriptDirectory) { $scriptDirectory } else { [IO.Path]::GetDirectoryName($core) }
    $OutputPath = Join-Path $reportDirectory ('WinTkaa-M05-Inspection-{0:yyyyMMdd-HHmmss}.json' -f (Get-Date))
}
$utf8 = [Text.UTF8Encoding]::new($false)
$start = [Diagnostics.ProcessStartInfo]::new($core, '--inspect-taskbars')
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.StandardOutputEncoding = $utf8
$start.StandardErrorEncoding = $utf8

$child = [Diagnostics.Process]::Start($start)
try {
    $stdout = $child.StandardOutput.ReadToEndAsync()
    $stderr = $child.StandardError.ReadToEndAsync()
    if (-not $child.WaitForExit(20000)) {
        if (-not $child.HasExited) {
            try { $child.Kill() } catch [InvalidOperationException] {
                if (-not $child.HasExited) { throw }
            }
            [void]$child.WaitForExit(3000)
        }
        throw 'WinTkaa inspection timed out after 20 seconds.'
    }
    if ($child.ExitCode -ne 0) {
        throw ('WinTkaa inspection failed ({0}). {1}' -f $child.ExitCode, $stderr.GetAwaiter().GetResult().Trim())
    }
    $inspection = $stdout.GetAwaiter().GetResult() | ConvertFrom-Json
} finally {
    $child.Dispose()
}

if ($inspection.inspection -ne 'uiAutomation' -or $inspection.writeAllowed -isnot [bool] -or
    $inspection.writeAllowed -or -not $inspection.explorerRuntime.PSObject.Properties['modules']) {
    throw 'Unexpected M05 inspection format. Extract the full package before running this script.'
}

foreach ($display in $inspection.monitors) {
    $display | Add-Member -NotePropertyName physicalTargetCount -NotePropertyValue @($display.targetDevicePaths).Count
    $display.PSObject.Properties.Remove('targetDevicePaths')
}

$report = [ordered]@{
    schemaVersion = 1
    capturedUtc = [datetime]::UtcNow.ToString('o')
    coreSha256 = (Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash
    report = $inspection
}
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
[IO.File]::WriteAllText($destination, ($report | ConvertTo-Json -Depth 12) + [Environment]::NewLine, $utf8)
Write-Host ('Saved {0}' -f [IO.Path]::GetFileName($destination))
Write-Host ('Monitors: {0}. Taskbars: {1}. Explorer runtime: {2}.' -f @($inspection.monitors).Count,
    @($inspection.taskbars).Count, $inspection.explorerRuntime.status)
