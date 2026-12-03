# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
[CmdletBinding()]
param([switch]$PassThru)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT -or
    -not [Environment]::Is64BitProcess -or $env:PROCESSOR_ARCHITECTURE -ne 'AMD64') {
    throw 'Open 64-bit PowerShell on Windows x64 to check the WinTkaa development tools.'
}

$root = Split-Path -Parent $PSScriptRoot
$globalJson = Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw | ConvertFrom-Json
$presets = Get-Content -LiteralPath (Join-Path $root 'CMakePresets.json') -Raw | ConvertFrom-Json
$preset = $presets.configurePresets | Where-Object name -eq 'windows-x64'
$cmakeVersion = $presets.cmakeMinimumRequired
$minimumCMake = [version]::new($cmakeVersion.major, $cmakeVersion.minor, $cmakeVersion.patch)
if ($preset.architecture -notmatch '^x64,version=(\d+\.\d+\.\d+\.\d+)$') {
    throw 'CMakePresets.json must specify the Windows SDK in the x64 architecture value.'
}
$windowsSdk = $Matches[1]
$dotnetSdk = $globalJson.sdk.version
$missing = [Collections.Generic.List[string]]::new()

$git = (Get-Command git.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if ($git) {
    $gitVersion = & $git --version
    if ($LASTEXITCODE -ne 0) { $missing.Add('Git is present but git --version failed.') }
}
else {
    $missing.Add('Git for Windows is missing from PATH.')
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
    $vswhere = (Get-Command vswhere.exe -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1).Source
}

$instances = @()
if ($vswhere) {
    $encoding = [Console]::OutputEncoding
    try {
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        $vswhereJson = & $vswhere -all -products '*' -format json -utf8
        if ($LASTEXITCODE -eq 0 -and $vswhereJson) {
            $instances = @(ConvertFrom-Json -InputObject ($vswhereJson -join [Environment]::NewLine))
        }
    }
    finally { [Console]::OutputEncoding = $encoding }
}

$standardRoots = @(
    (Join-Path $env:ProgramFiles 'Microsoft Visual Studio\2022')
    (Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\2022')
)
$paths = @(foreach ($instance in ($instances | Where-Object installationVersion -Like '17.*' |
        Sort-Object { [version]$_.installationVersion } -Descending)) {
    $instance.installationPath
})
$paths += @(foreach ($visualStudioRoot in $standardRoots) {
    if (Test-Path -LiteralPath $visualStudioRoot -PathType Container) {
        Get-ChildItem -LiteralPath $visualStudioRoot -Directory | ForEach-Object FullName
    }
})

$visualStudio = $null
$msvc = $null
foreach ($path in ($paths | Where-Object { $_ } | Select-Object -Unique)) {
    $versionFile = Join-Path $path 'VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt'
    if (-not (Test-Path -LiteralPath $versionFile -PathType Leaf)) { continue }
    $candidate = (Get-Content -LiteralPath $versionFile -Raw).Trim()
    if (Test-Path -LiteralPath (Join-Path $path "VC\Tools\MSVC\$candidate\bin\Hostx64\x64\cl.exe") -PathType Leaf) {
        if (Test-Path -LiteralPath (Join-Path $path 'MSBuild\Current\Bin\amd64\MSBuild.exe') -PathType Leaf) {
            $visualStudio = $path
            $msvc = $candidate
            break
        }
    }
}
if (-not $visualStudio) {
    $found = ($instances | ForEach-Object installationVersion) -join ', '
    if (-not $found) { $found = 'none' }
    $locator = if ($vswhere) { 'available' } else { 'missing' }
    $missing.Add("Visual Studio 2022 or Build Tools 2022 with MSVC v143 x64 and MSBuild is required. vswhere: $locator, versions: $found, candidate directories: $($paths.Count).")
}

$kitsKey = 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots'
$kitsRoot = Get-ItemPropertyValue -LiteralPath $kitsKey -Name KitsRoot10 -ErrorAction SilentlyContinue
$sdkFiles = @(
    "Include\$windowsSdk\um\Windows.h"
    "Include\$windowsSdk\ucrt\stdio.h"
    "Lib\$windowsSdk\um\x64\kernel32.lib"
    "Lib\$windowsSdk\ucrt\x64\ucrt.lib"
    "bin\$windowsSdk\x64\rc.exe"
)
foreach ($file in $sdkFiles) {
    if (-not $kitsRoot -or -not (Test-Path -LiteralPath (Join-Path $kitsRoot $file) -PathType Leaf)) {
        $missing.Add("Windows SDK $windowsSdk for x64 is missing or incomplete.")
        break
    }
}

$cmake = (Get-Command cmake.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (-not $cmake -and $visualStudio) {
    $bundledCMake = Join-Path $visualStudio 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
    if (Test-Path -LiteralPath $bundledCMake -PathType Leaf) { $cmake = $bundledCMake }
}
$ctest = $null
if ($cmake) {
    $cmakeOutput = & $cmake --version
    $versionLine = $cmakeOutput | Select-Object -First 1
    if ($LASTEXITCODE -ne 0 -or $versionLine -notmatch '^cmake version (\d+\.\d+\.\d+)' -or
        [version]$Matches[1] -lt $minimumCMake) {
        $missing.Add("CMake $minimumCMake or newer is required.")
    }
    $ctest = Join-Path (Split-Path -Parent $cmake) 'ctest.exe'
    if (-not (Test-Path -LiteralPath $ctest -PathType Leaf)) {
        $missing.Add('CTest is missing from the CMake installation.')
    }
}
else {
    $missing.Add("CMake $minimumCMake or newer was not found on PATH or in Visual Studio.")
}

$dotnet = (Get-Command dotnet.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if ($dotnet) {
    Push-Location -LiteralPath $root
    try {
        $selectedSdk = & $dotnet --version 2>$null
        if ($LASTEXITCODE -ne 0 -or $selectedSdk -cne $dotnetSdk) {
            $missing.Add(".NET SDK $dotnetSdk (x64) is required by global.json.")
        }
    }
    catch {
        $missing.Add(".NET SDK $dotnetSdk (x64) could not be selected. Check dotnet --list-sdks.")
    }
    finally { Pop-Location }
}
else {
    $missing.Add(".NET SDK $dotnetSdk (x64) is missing from PATH.")
}

$newLine = [Environment]::NewLine
if ($missing.Count) { throw ("Development tools check failed:${newLine} - " + ($missing -join "${newLine} - ")) }

if ($PassThru) {
    [pscustomobject]@{
        Git          = $git
        VisualStudio = $visualStudio
        CMake        = $cmake
        CTest        = $ctest
        Dotnet       = $dotnet
    }
}
else {
    Write-Host 'Ready: Windows x64'
    Write-Host "Ready: $gitVersion"
    Write-Host "Ready: MSVC v143 ($msvc), Windows SDK $windowsSdk"
    Write-Host "Ready: $versionLine and CTest"
    Write-Host "Ready: .NET SDK $dotnetSdk"
}
