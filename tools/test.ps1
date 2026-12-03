# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tools = & (Join-Path $PSScriptRoot 'bootstrap.ps1') -PassThru
$preset = 'windows-' + $Configuration.ToLowerInvariant()
$studio = Join-Path $root "src\studio\bin\$Configuration\net10.0-windows\win-x64\WinTkaa.exe"

Push-Location -LiteralPath $root
try {
    & $tools.CTest --preset $preset --no-tests=error
    if ($LASTEXITCODE -ne 0) { throw "Core smoke failed (exit $LASTEXITCODE)." }

    if (-not (Test-Path -LiteralPath $studio -PathType Leaf)) {
        throw "Studio build is missing. Run tools/build.ps1 for $Configuration first."
    }
    $start = [Diagnostics.ProcessStartInfo]::new($studio, '--smoke-test')
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $process = [Diagnostics.Process]::Start($start)
    try {
        if (-not $process.WaitForExit(20000)) {
            if (-not $process.HasExited) {
                $process.Kill()
                [void]$process.WaitForExit(5000)
            }
            throw 'Studio smoke timed out after 20 seconds.'
        }
        if ($process.ExitCode -ne 0) { throw "Studio smoke failed (exit $($process.ExitCode))." }
        Write-Host 'PASS Studio WPF startup'
    }
    finally { $process.Dispose() }

    & .\tests\qa\Test-CollectBaseline.ps1
    & .\tests\qa\Test-RepositoryGitIgnore.ps1
}
finally { Pop-Location }
