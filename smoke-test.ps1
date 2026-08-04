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

Write-Host "Smoke test passed: update parser and upgrade shutdown handoff."
