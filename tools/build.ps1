# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug')

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tools = & (Join-Path $PSScriptRoot 'bootstrap.ps1') -PassThru
$preset = 'windows-' + $Configuration.ToLowerInvariant()

Push-Location -LiteralPath $root
try {
    & $tools.CMake --preset windows-x64 "-DCMAKE_GENERATOR_INSTANCE:PATH=$($tools.VisualStudio)"
    if ($LASTEXITCODE -ne 0) { throw "CMake configure failed (exit $LASTEXITCODE)." }
    & $tools.CMake --build --preset $preset --parallel
    if ($LASTEXITCODE -ne 0) { throw "Core build failed (exit $LASTEXITCODE)." }
    & $tools.Dotnet restore .\WinTkaa.sln --locked-mode --configfile .\NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw "Locked Studio restore failed (exit $LASTEXITCODE)." }
    & $tools.Dotnet build .\WinTkaa.sln --configuration $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Studio build failed (exit $LASTEXITCODE)." }

    $core = Join-Path $root "out\native\windows-x64\src\core\$Configuration\WinTkaa.Core.exe"
    $studioOutput = Join-Path $root "src\studio\bin\$Configuration\net10.0-windows\win-x64"
    Copy-Item -LiteralPath $core -Destination $studioOutput
}
finally { Pop-Location }
