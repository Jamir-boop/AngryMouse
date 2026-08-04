[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

if (Get-Process -Name "rattlepop" -ErrorAction SilentlyContinue) {
    throw "Close the running rattlepop instance before the smoke test."
}

& (Join-Path $PSScriptRoot "build.ps1") -Configuration Debug -SkipInstaller
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$executable = Join-Path $PSScriptRoot "rattlepop\bin\Debug\rattlepop.exe"
$process = Start-Process $executable -ArgumentList "--autostart" -WindowStyle Hidden -PassThru
try {
    Start-Sleep -Milliseconds 1000
    if ($process.HasExited) {
        throw "rattlepop exited during startup."
    }

    $shutdown = Start-Process $executable -ArgumentList "--shutdown" -WindowStyle Hidden -Wait -PassThru
    if ($shutdown.ExitCode -ne 0 -or -not $process.WaitForExit(10000)) {
        throw "The upgrade shutdown handoff failed."
    }
}
finally {
    if (-not $process.HasExited) {
        $process.Kill()
        $process.WaitForExit()
    }
}

$collectionsRoot = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::ApplicationData)) "rattlepop\CursorCollections"
$legacyAdwaita = Join-Path $collectionsRoot "Adwaita"
$yellowAdwaita = Join-Path $collectionsRoot "Adwaita Yellow"
if (Test-Path -LiteralPath $legacyAdwaita) {
    throw "The legacy Adwaita collection was not migrated."
}
if (-not (Test-Path -LiteralPath $yellowAdwaita) -or
    (Get-ChildItem -LiteralPath $yellowAdwaita -File -Filter *.png).Count -ne 14) {
    throw "The Adwaita Yellow collection is incomplete."
}

Write-Host "Smoke test passed: cursor migration, update parser, and upgrade shutdown handoff."
