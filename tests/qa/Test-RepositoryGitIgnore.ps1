# SPDX-License-Identifier: GPL-3.0-only
#requires -Version 5.1
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$cases = [ordered]@{
    'out/native/WinTkaa.Core.exe'         = 0
    'build/build.ninja'                  = 0
    'src/studio/bin/Debug/WinTkaa.exe'    = 0
    'src/studio/obj/project.assets.json'  = 0
    'Data/profile.json'                  = 0
    'logs/runtime.txt'                   = 0
    'runtime.log'                        = 0
    '.env.local'                         = 0
    'signing.pfx'                        = 0
    'config.local.json'                  = 0
    'CMakeUserPresets.json'              = 0
    'WinTkaa-Windows-Baseline.json'      = 0
    '.env.example'                       = 1
    'CMakePresets.json'                  = 1
    'src/studio/packages.lock.json'      = 1
}
foreach ($entry in $cases.GetEnumerator()) {
    & git -C $root check-ignore --no-index --quiet -- $entry.Key
    if ($LASTEXITCODE -ne $entry.Value) {
        throw "Unexpected check-ignore exit code for $($entry.Key): $LASTEXITCODE (expected $($entry.Value))."
    }
}
Write-Host "PASS repository ignore policy ($($cases.Count) paths)"
exit 0
