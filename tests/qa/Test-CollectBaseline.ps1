# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path (Join-Path $PSScriptRoot '../../tools/qa') 'Collect-Baseline.ps1'
$tokens = $errors = $null
$ast = [Management.Automation.Language.Parser]::ParseFile($scriptPath, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors.Message -join [Environment]::NewLine) }

$definition = $ast.EndBlock.Statements |
    Where-Object { $_ -is [Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -eq 'Get-ExplorerIdleResult' }
if (@($definition).Count -ne 1) { throw 'Expected one idle calculation function.' }
. ([scriptblock]::Create($definition.Extent.Text))

function Assert-Equal($Expected, $Actual, [string]$Case) {
    if ($Expected -cne $Actual) { throw ('{0}: expected {1}, got {2}' -f $Case, $Expected, $Actual) }
    Write-Host "PASS $Case"
}

$a = [pscustomobject]@{ Key = '10/100'; CpuSeconds = 10.0 }
$b = [pscustomobject]@{ Key = '11/100'; CpuSeconds = 3.0 }
$a2 = [pscustomobject]@{ Key = '10/100'; CpuSeconds = 12.0 }
$b2 = [pscustomobject]@{ Key = '11/100'; CpuSeconds = 5.0 }
$replacement = [pscustomobject]@{ Key = '10/200'; CpuSeconds = 30.0 }
$missing = [pscustomobject]@{ Key = '10/100'; CpuSeconds = $null }

$sample = Get-ExplorerIdleResult @($a, $b) @($b2, $a2) 100 8
Assert-Equal 'sampled' $sample.status 'valid sample'
Assert-Equal 0.5 $sample.explorerCpuPercent 'normalization and process order'
Assert-Equal 'explorer_processes_changed' (Get-ExplorerIdleResult @($a) @($replacement) 100 8).reason 'PID reuse'
Assert-Equal 'explorer_processes_changed' (Get-ExplorerIdleResult @($a) @($a2, $b2) 100 8).reason 'process set changed'
Assert-Equal 'explorer_processes_changed' (Get-ExplorerIdleResult @($a2) @($a) 100 8).reason 'counter decreased'
Assert-Equal 'explorer_sample_missing' (Get-ExplorerIdleResult @($a) @($missing) 100 8).reason 'CPU sample missing'
Assert-Equal 'explorer_missing' (Get-ExplorerIdleResult @() @($a2) 100 8).reason 'no Explorer'
Assert-Equal 'invalid_sampling_interval' (Get-ExplorerIdleResult @($a) @($a2) 0 8).reason 'zero time'
Assert-Equal 'invalid_sampling_interval' (Get-ExplorerIdleResult @($a) @($a2) 100 0).reason 'zero logical CPUs'

if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    $output = Join-Path ([IO.Path]::GetTempPath()) ('wintkaa-' + [guid]::NewGuid().ToString('N') + '.json')
    try {
        $null = & $scriptPath -OutputPath $output
        throw 'Expected Linux entry point to fail.'
    }
    catch {
        Assert-Equal 'Collect-Baseline.ps1 must run in the interactive Windows desktop session.' $_.Exception.Message 'non-Windows rejection'
    }
    Assert-Equal $false (Test-Path -LiteralPath $output) 'no report on unsupported platform'
}
