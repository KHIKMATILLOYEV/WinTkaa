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

    & $tools.Dotnet test .\WinTkaa.sln --configuration $Configuration --no-build --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Managed contract tests failed (exit $LASTEXITCODE)." }

    if (-not (Test-Path -LiteralPath $studio -PathType Leaf)) {
        throw "Studio build is missing. Run tools/build.ps1 for $Configuration first."
    }
    foreach ($check in @('--smoke-test', '--desktop-smoke-test')) {
        $start = [Diagnostics.ProcessStartInfo]::new($studio, $check)
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $start.RedirectStandardError = $true
        $process = [Diagnostics.Process]::Start($start)
        $diagnostics = $process.StandardError.ReadToEndAsync()
        try {
            if (-not $process.WaitForExit(45000)) {
                if (-not $process.HasExited) {
                    $process.Kill()
                    [void]$process.WaitForExit(5000)
                }
                throw "Studio $check timed out after 45 seconds."
            }
            $log = $diagnostics.GetAwaiter().GetResult()
            if ($log) { Write-Host $log.TrimEnd() }
            if ($process.ExitCode -ne 0) { throw "Studio $check failed (exit $($process.ExitCode))." }
            Write-Host "PASS Studio $check"
        }
        finally { $process.Dispose() }
    }

    & .\tests\qa\Test-CollectBaseline.ps1
    & .\tests\qa\Test-RepositoryGitIgnore.ps1
}
finally { Pop-Location }
