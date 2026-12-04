# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param([string]$OutputPath)

$ErrorActionPreference = 'Stop'
$package = [IO.Path]::GetDirectoryName($MyInvocation.MyCommand.Path)
if (-not $OutputPath) {
    $OutputPath = Join-Path $package ('WinTkaa-QA-{0:yyyyMMdd-HHmmss-fff}.json' -f (Get-Date))
}

$checks = [Collections.Generic.List[object]]::new()
$utf8 = [Text.UTF8Encoding]::new($false)
$studio = Join-Path $package 'WinTkaa.exe'
$core = Join-Path $package 'WinTkaa.Core.exe'
$collector = Join-Path $package 'Collect-M05Inspection.ps1'

function Add-Check {
    param([string]$Id, [string]$Status, $Details)
    $checks.Add([ordered]@{ id = $Id; status = $Status; details = $Details })
    Write-Host ('{0,-7} {1}' -f $Status.ToUpperInvariant(), $Id)
}

function Test-Studio {
    param([string]$Id, [string]$Argument)
    $start = [Diagnostics.ProcessStartInfo]::new($studio, $Argument)
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.EnvironmentVariables.Remove('WINTKAA_STUDIO_CAPTURE_DIR')

    $child = $null
    try {
        $child = [Diagnostics.Process]::Start($start)
        $stdout = $child.StandardOutput.ReadToEndAsync()
        $stderr = $child.StandardError.ReadToEndAsync()
        if (-not $child.WaitForExit(45000)) {
            try { $child.Kill() } catch [InvalidOperationException] { if (-not $child.HasExited) { throw } }
            [void]$child.WaitForExit(3000)
            Add-Check $Id 'fail' @{ reason = 'timeout'; timeoutSeconds = 45 }
            return
        }

        if (-not [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($stdout, $stderr), 3000)) {
            Add-Check $Id 'fail' @{ reason = 'diagnosticsTimeout' }
            return
        }
        if ($child.ExitCode -ne 0) {
            Add-Check $Id 'fail' @{ reason = 'processFailed'; exitCode = $child.ExitCode }
            return
        }

        # Emit only structured observations. Raw diagnostics can contain local paths.
        $diagnostics = $stderr.GetAwaiter().GetResult()
        if ($Id -eq 'desktopPipe') {
            $prefix = 'WINTKAA_DESKTOP_QA '
            $line = @($diagnostics -split [Environment]::NewLine | Where-Object { $_.StartsWith($prefix) })
            if ($line.Count -ne 1) { throw 'Expected a desktop diagnostic snapshot.' }
            $live = $line[0].Substring($prefix.Length) | ConvertFrom-Json
            if (($live.monitorCount -isnot [int] -and $live.monitorCount -isnot [long]) -or
                ($live.taskbarCount -isnot [int] -and $live.taskbarCount -isnot [long]) -or
                $live.monitorCount -lt 0 -or $live.taskbarCount -lt 0 -or
                -not $live.PSObject.Properties['autoHide'] -or
                ($null -ne $live.autoHide -and $live.autoHide -isnot [bool])) {
                throw 'Unexpected desktop snapshot.'
            }
            Add-Check $Id 'pass' @{ monitorCount = $live.monitorCount; taskbarCount = $live.taskbarCount }
            $settingStatus = if ($null -eq $live.autoHide) { 'review' } else { 'pass' }
            Add-Check 'windowsAutoHide' $settingStatus @{ observedValue = $live.autoHide }
        } elseif ($diagnostics.Contains('PASS Studio editor, display drafts, 2D and 3D')) {
            Add-Check $Id 'pass' @{ exitCode = 0 }
        } else {
            Add-Check $Id 'fail' @{ reason = 'editorSelfTestNotConfirmed' }
        }
    } catch {
        Add-Check $Id 'fail' @{ reason = 'processError'; errorType = $_.Exception.GetType().Name }
    } finally {
        if ($child) { $child.Dispose() }
    }
}

function Add-XamlReadinessChecks {
    param([object[]]$Panels, $Runtime)

    $hosts = @($Panels | ForEach-Object {
        [ordered]@{
            monitor = $_.monitor
            role = $_.role
            status = $_.win32XamlHosts.status
            contentBridgeCount = $_.win32XamlHosts.desktopWindowContentBridge
            childSiteBridgeCount = $_.win32XamlHosts.desktopChildSiteBridge
        }
    })
    $matchedHosts = @($hosts | Where-Object {
        $_.status -eq 'inspected' -and ($_.contentBridgeCount -gt 0 -or $_.childSiteBridgeCount -gt 0)
    })
    $hostStatus = if ($hosts.Count -gt 0 -and $matchedHosts.Count -eq $hosts.Count) { 'pass' } else { 'review' }
    Add-Check 'xamlWin32Hosts' $hostStatus @{ panels = $hosts; matchedPanels = $matchedHosts.Count }

    $runtimes = @($Runtime.modules | Where-Object { $_.role -eq 'xamlRuntime' })
    $read = @($runtimes | Where-Object { $_.fileVersion -and $_.xamlDiagnosticsExports.status -eq 'checked' })
    $candidates = @($read | Where-Object { $_.xamlDiagnosticsExports.namedExports -contains 'InitializeXamlDiagnosticsEx' })
    $exportStatus = if ($Runtime.status -eq 'enumerated' -and $read.Count -eq $runtimes.Count -and
        $candidates.Count -gt 0) { 'pass' } else { 'review' }
    Add-Check 'xamlDiagnosticsExports' $exportStatus @{
        runtimeCount = $runtimes.Count; checkedRuntimeCount = $read.Count; candidateCount = $candidates.Count
    }
}

$required = @('WinTkaa.exe', 'WinTkaa.Core.exe', 'Collect-M05Inspection.ps1')
$missing = @($required | Where-Object { -not (Test-Path -LiteralPath (Join-Path $package $_) -PathType Leaf) })
$report = $null
$studioSha = $null
$coreSha = $null
if ($missing.Count -gt 0) {
    Add-Check 'package' 'fail' @{ missing = $missing }
} else {
    try {
        $studioSha = (Get-FileHash -LiteralPath $studio -Algorithm SHA256).Hash
        $coreSha = (Get-FileHash -LiteralPath $core -Algorithm SHA256).Hash
        Add-Check 'package' 'pass' @{ requiredFiles = $required }
    } catch {
        Add-Check 'package' 'fail' @{ reason = 'unreadablePackage'; errorType = $_.Exception.GetType().Name }
    }

    Test-Studio 'studioEditor' '--smoke-test'
    Test-Studio 'desktopPipe' '--desktop-smoke-test'

    $temporary = Join-Path ([IO.Path]::GetTempPath()) ('WinTkaa-QA-' + [guid]::NewGuid().ToString('N'))
    try {
        [void](New-Item -ItemType Directory -Path $temporary)
        $inspectionPath = Join-Path $temporary 'inspection.json'
        & $collector -CorePath $core -OutputPath $inspectionPath
        $inspection = Get-Content -LiteralPath $inspectionPath -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($inspection.coreSha256 -ne $coreSha -or $inspection.schemaVersion -ne 1 -or
            $inspection.report.writeAllowed -isnot [bool] -or $inspection.report.writeAllowed) {
            throw 'M05 report did not match the bundled Core.'
        }

        $report = $inspection.report
        $displays = @($report.monitors | Where-Object { $_ })
        $panels = @($report.taskbars | Where-Object { $_ })
        $displayNames = @($displays | ForEach-Object { $_.gdiDevice })
        $primary = @($panels | Where-Object { $_.role -eq 'primary' -and $displayNames -contains $_.monitor })
        $secondary = @($panels | Where-Object { $_.role -eq 'secondary' -and $displayNames -contains $_.monitor })
        $expectedSecondary = @($displayNames | Where-Object { @($primary.monitor) -notcontains $_ })
        $matchedSecondary = @($secondary.monitor | Where-Object { $expectedSecondary -contains $_ } | Sort-Object -Unique)
        $missingSecondary = @($expectedSecondary | Where-Object { $matchedSecondary -notcontains $_ })
        $targetCount = ($displays | Measure-Object -Property physicalTargetCount -Sum).Sum

        Add-Check 'm05Report' 'pass' @{ mode = $report.inspection; writeAllowed = $report.writeAllowed }
        $displayStatus = if ($report.monitorsEnumerated -and $displays.Count -gt 0) { 'pass' } else { 'review' }
        Add-Check 'windowsDisplays' $displayStatus @{
            activeDesktopSources = $displays.Count; physicalTargetsObserved = [int]$targetCount
        }

        $panelStatus = if ($primary.Count -eq 1) { 'pass' } else { 'review' }
        Add-Check 'primaryTaskbar' $panelStatus @{ matchedPanels = $primary.Count; shellStatus = $report.shellStatus }

        $secondaryStatus = if ($displays.Count -gt 1 -and $primary.Count -eq 1 -and $missingSecondary.Count -eq 0) {
            'pass'
        } else { 'review' }
        $secondaryReason = if ($displays.Count -le 1) { 'requiresExtendedDesktop' }
            elseif ($secondaryStatus -eq 'pass') { 'allAdditionalDisplaysMatched' }
            else { 'secondaryTaskbarNotMatched' }
        Add-Check 'secondaryTaskbar' $secondaryStatus @{
            matchedSources = $matchedSecondary; missingSources = $missingSecondary; reason = $secondaryReason
        }

        $available = @($panels | Where-Object { $_.accessibilityStatus -eq 'available' })
        $uiaStatus = if ($panels.Count -gt 0 -and $available.Count -eq $panels.Count) { 'pass' } else { 'review' }
        Add-Check 'uiAutomation' $uiaStatus @{
            availablePanels = $available.Count; totalPanels = $panels.Count; status = $report.accessibilityStatus
        }

        $runtimeStatus = if ($report.explorerRuntime.status -eq 'enumerated') { 'pass' } else { 'review' }
        Add-Check 'explorerRuntime' $runtimeStatus @{ status = $report.explorerRuntime.status }
        Add-XamlReadinessChecks $panels $report.explorerRuntime
    } catch {
        Add-Check 'm05Report' 'fail' @{ reason = 'inspectionFailed'; errorType = $_.Exception.GetType().Name }
    } finally {
        if (Test-Path -LiteralPath $temporary) {
            Remove-Item -LiteralPath $temporary -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
}

$overall = if (@($checks | Where-Object status -eq 'fail').Count) { 'fail' }
    elseif (@($checks | Where-Object status -eq 'review').Count) { 'review' }
    else { 'pass' }
$result = [ordered]@{
    schemaVersion = 1
    capturedUtc = [datetime]::UtcNow.ToString('o')
    overall = $overall
    package = @{ studioSha256 = $studioSha; coreSha256 = $coreSha }
    checks = $checks.ToArray()
    systemInspection = $report
    notTested = @('xamlVisualTree', 'applyingVisualStylesToWindows', 'rollbackAfterRestart')
}

$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
[IO.File]::WriteAllText($destination, ($result | ConvertTo-Json -Depth 16) + [Environment]::NewLine, $utf8)
Write-Host ('Result: {0}. Saved {1}' -f $overall.ToUpperInvariant(), [IO.Path]::GetFileName($destination))
switch ($overall) {
    'fail' { exit 1 }
    'review' { exit 2 }
    default { exit 0 }
}
