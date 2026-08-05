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

$sourceRoot = Join-Path $PSScriptRoot "rattlepop\Resources\CursorCollections"
$outputRoot = Join-Path $PSScriptRoot "rattlepop\bin\Debug\Resources\CursorCollections"
$expectedCollections = @("Adwaita", "Adwaita Yellow", "Standard", "Standard Black")
foreach ($collectionName in $expectedCollections) {
    $sourceCollection = Join-Path $sourceRoot $collectionName
    $outputCollection = Join-Path $outputRoot $collectionName
    if ((Get-ChildItem -LiteralPath $sourceCollection -File -Filter *.png -Recurse).Count -ne 14 -or
        (Get-ChildItem -LiteralPath $outputCollection -File -Filter *.png -Recurse).Count -ne 14) {
        throw "$collectionName must contain exactly 14 PNG cursor files in source and build output."
    }
}

$yellowSettings = Join-Path $outputRoot "Adwaita Yellow\cursor-settings.txt"
if (-not (Test-Path -LiteralPath $yellowSettings)) {
    throw "Adwaita Yellow hotspot settings were not copied to the build output."
}

$installerScript = Get-Content -LiteralPath (Join-Path $PSScriptRoot "installer\rattlepop.nsi") -Raw
if ($installerScript -notmatch 'RMDir /r "\$INSTDIR\\Resources\\CursorCollections"') {
    throw "Installer does not remove stale bundled collections before an upgrade."
}
if ($installerScript -notmatch '\$0 != 0' -or
    $installerScript -notmatch 'License deactivation failed with exit code \$0') {
    throw "Installer does not report every nonzero license-deactivation exit code."
}
if (-not $installerScript.Contains('!define MUI_FINISHPAGE_RUN_PARAMETERS "--show-settings"') -or
    -not $installerScript.Contains('WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "rattlepop" "$\"$INSTDIR\rattlepop.exe$\" --autostart"')) {
    throw "Installer launch arguments do not distinguish setup from Windows sign-in."
}

$executable = Join-Path $PSScriptRoot "rattlepop\bin\Debug\rattlepop.exe"
$process = Start-Process $executable -ArgumentList "--autostart" -WindowStyle Hidden -PassThru
try {
    Start-Sleep -Milliseconds 1000
    if ($process.HasExited) {
        throw "rattlepop exited during startup."
    }

    $settingsSignal = Start-Process $executable -ArgumentList "--show-settings" -WindowStyle Hidden -Wait -PassThru
    Start-Sleep -Milliseconds 500
    if ($settingsSignal.ExitCode -ne 0 -or $process.HasExited) {
        throw "The settings window handoff failed."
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

Write-Host "Smoke test passed: licensing self-checks, cursor refresh, clean bundle, and upgrade shutdown handoff."
