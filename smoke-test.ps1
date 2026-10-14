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
$roleHotspots = @{
    arrow = @(0.0, 0.0); ibeam = @(0.5, 0.5); wait = @(0.5, 0.5)
    appstarting = @(0.0, 0.0); crosshair = @(0.5, 0.5); uparrow = @(0.5, 0.0)
    sizens = @(0.5, 0.5); sizewe = @(0.5, 0.5); sizenwse = @(0.5, 0.5)
    sizenesw = @(0.5, 0.5); sizeall = @(0.5, 0.5); no = @(0.5, 0.5)
    hand = @(0.25, (1.0 / 24.0)); help = @(0.0, 0.0)
}
Add-Type -AssemblyName System.Drawing
foreach ($collectionName in $expectedCollections) {
    $sourceCollection = Join-Path $sourceRoot $collectionName
    $outputCollection = Join-Path $outputRoot $collectionName
    if ((Get-ChildItem -LiteralPath $sourceCollection -File -Filter *.png -Recurse).Count -ne 14 -or
        (Get-ChildItem -LiteralPath $outputCollection -File -Filter *.png -Recurse).Count -ne 14) {
        throw "$collectionName must contain exactly 14 PNG cursor files in source and build output."
    }

    $sourceSettingsPath = Join-Path $sourceCollection "cursor-settings.txt"
    $outputSettingsPath = Join-Path $outputCollection "cursor-settings.txt"
    if (-not (Test-Path -LiteralPath $sourceSettingsPath) -or
        -not (Test-Path -LiteralPath $outputSettingsPath) -or
        [IO.File]::ReadAllText($sourceSettingsPath) -cne [IO.File]::ReadAllText($outputSettingsPath)) {
        throw "$collectionName hotspot settings are missing or differ in the build output."
    }

    $renderSettings = ConvertFrom-StringData (Get-Content -LiteralPath $sourceSettingsPath -Raw)
    if ($renderSettings.Count -ne 28) {
        throw "$collectionName hotspot settings must contain exactly 28 values."
    }

    foreach ($role in $roleHotspots.Keys) {
        $xKey = "$role.hotspotOffsetX"
        $yKey = "$role.hotspotOffsetY"
        if (-not $renderSettings.ContainsKey($xKey) -or -not $renderSettings.ContainsKey($yKey)) {
            throw "$collectionName hotspot settings are incomplete for $role."
        }

        $imagePath = Get-ChildItem -LiteralPath $sourceCollection -File -Filter "$role.png" -Recurse | Select-Object -First 1 -ExpandProperty FullName
        $image = [System.Drawing.Image]::FromFile($imagePath)
        try {
            $runtimeWidth = [Math]::Max(1, [Math]::Round($image.Width * 254.0 / $image.Height))
            $hotspotX = $roleHotspots[$role][0] * $runtimeWidth + [double]::Parse($renderSettings[$xKey], [Globalization.CultureInfo]::InvariantCulture)
            $hotspotY = $roleHotspots[$role][1] * 254.0 + [double]::Parse($renderSettings[$yKey], [Globalization.CultureInfo]::InvariantCulture)
            if ($hotspotX -lt 0 -or $hotspotX -ge $runtimeWidth -or $hotspotY -lt 0 -or $hotspotY -ge 254) {
                throw "$collectionName $role hotspot is outside the runtime bitmap."
            }
        }
        finally {
            $image.Dispose()
        }
    }
}

$collectionManagerSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\Cursors\CursorCollectionManager.cs") -Raw
if ($collectionManagerSource -match 'ResetBundledRoleSettings|BundledHotspotsV1Applied') {
    throw "Bundled cursor setup still contains the destructive hotspot reset migration."
}
if ($collectionManagerSource -notmatch 'File\.Exists\(bundledRoleSettingsPath\)\s*&&\s*!File\.Exists\(targetRoleSettingsPath\)') {
    throw "Bundled cursor setup does not preserve existing role adjustments."
}

$settingsWindowXaml = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\SettingsWindow.xaml") -Raw
$settingsWindowSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\SettingsWindow.xaml.cs") -Raw
foreach ($accessibleName in @(
    'Cursor size', 'Grow and shrink speed', 'Visible duration',
    'Shake window', 'Shake speed', 'Direction changes',
    'Keyboard trigger mode', 'Keyboard trigger method', 'Keyboard shortcut',
    'Laser pointer shortcut mode', 'Laser pointer shortcut')) {
    if (-not $settingsWindowXaml.Contains("AutomationProperties.Name=`"$accessibleName`"")) {
        throw "Settings accessibility name is missing: $accessibleName"
    }
}
if ($settingsWindowXaml -notmatch 'MinWidth="800"' -or
    $settingsWindowXaml -notmatch 'MinHeight="480"' -or
    $settingsWindowXaml -notmatch 'HorizontalScrollBarVisibility="Auto"' -or
    $settingsWindowSource -notmatch 'SystemParameters\.WorkArea' -or
    $settingsWindowSource -notmatch 'MaxWidth = availableWidth' -or
    $settingsWindowSource -notmatch 'MaxHeight = availableHeight') {
    throw "Settings window does not constrain itself to the Windows work area."
}

$licensePanelXaml = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\LicensePanel.xaml") -Raw
$roleAdjustXaml = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\CursorRoleAdjustWindow.xaml") -Raw
if (-not $licensePanelXaml.Contains('AutomationProperties.Name="License key"') -or
    -not $roleAdjustXaml.Contains('AutomationProperties.Name="Horizontal cursor offset"') -or
    -not $roleAdjustXaml.Contains('AutomationProperties.Name="Vertical cursor offset"')) {
    throw "License or cursor-position inputs are missing accessibility names."
}

$appSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\App.xaml.cs") -Raw
$updateSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\Util\UpdateCheck.cs") -Raw
$updateWindowXaml = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\UpdateWindow.xaml") -Raw
$updateWindowSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\UpdateWindow.xaml.cs") -Raw
$laserOverlaySource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "rattlepop\LaserOverlayWindow.cs") -Raw
$buildSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot "build.ps1") -Raw
if ($appSource -match 'OpenUpdateDownload|UpdateCheck\.OpenDownload' -or
    $appSource -notmatch 'OpenUpdatePrompt\(update\)' -or
    $updateSource -notmatch 'DataMember\(Name = "sha256"\)' -or
    $updateSource -notmatch 'HashMatches\(temporaryPath, update\.Sha256\)' -or
    $updateSource -notmatch 'GetInstallerUrl\(update\.Version\)' -or
    $updateSource -notmatch 'DownloadRootUrl \+ "rattlepop-setup-" \+ version\.ToString\(3\) \+ "\.exe"' -or
    $updateWindowXaml -notmatch '<ProgressBar' -or
    $updateWindowSource -notmatch 'InstallButton\.Content = "Install update"' -or
    $buildSource -notmatch 'sha256 = \$hash') {
    throw "The automatic verified-update flow is incomplete."
}
if ($laserOverlaySource -match '\bHide\(\);' -or
    $laserOverlaySource -notmatch 'Opacity = 0;\s*_surface\.InvalidateVisual\(\);') {
    throw "Laser overlays can retain a hidden stale frame."
}

$installerScript = Get-Content -LiteralPath (Join-Path $PSScriptRoot "installer\rattlepop.nsi") -Raw
if ($installerScript -notmatch 'RMDir /r "\$INSTDIR\\Resources\\CursorCollections"') {
    throw "Installer does not remove stale bundled collections before an upgrade."
}
if (-not $installerScript.Contains('Call WaitForAppFileUnlock') -or
    -not $installerScript.Contains('FileOpen $1 "$INSTDIR\rattlepop.exe" a')) {
    throw "Installer does not wait for the running executable to unlock."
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

Write-Host "Smoke test passed: licensing, verified updater, laser lifecycle, cursor refresh, and upgrade handoff."
