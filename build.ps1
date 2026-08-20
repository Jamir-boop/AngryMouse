[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$SkipInstaller,

    [switch]$AllowUnconfiguredLicensing
)

$ErrorActionPreference = "Stop"
$solution = Join-Path $PSScriptRoot "rattlepop.sln"
$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"

if (-not (Test-Path $vswhere)) {
    throw "Visual Studio Installer (vswhere.exe) was not found."
}

$msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" |
    Select-Object -First 1

if (-not $msbuild) {
    throw "MSBuild was not found. Install Visual Studio with the .NET desktop development workload."
}

& $msbuild $solution /restore /t:Build "/p:RestorePackagesConfig=true" "/p:Configuration=$Configuration" "/p:Platform=Any CPU" /m
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Built ${Configuration}: rattlepop\bin\$Configuration\rattlepop.exe"

if ($SkipInstaller) {
    return
}

if ($Configuration -ne "Release") {
    throw "The installer can only be built from the Release configuration."
}

$licenseServicePath = Join-Path $PSScriptRoot "rattlepop\Licensing\LicenseService.cs"
$licenseSource = Get-Content -LiteralPath $licenseServicePath -Raw
$requiredProviderIds = @("ExpectedStoreId", "ExpectedProductId", "MonthlyVariantId", "YearlyVariantId", "LifetimeVariantId")
$licensingConfigured = $true
foreach ($providerId in $requiredProviderIds) {
    if ($licenseSource -notmatch "private\s+const\s+long\s+$providerId\s*=\s*[1-9]\d*\s*;") {
        $licensingConfigured = $false
        break
    }
}

if (-not $licensingConfigured) {
    if (-not $AllowUnconfiguredLicensing) {
        throw "Release installer blocked: configure the Lemon Squeezy store, product, and all three variant IDs first. Use -AllowUnconfiguredLicensing only for local installer testing."
    }

    Write-Warning "Building a local test installer with unconfigured licensing. Do not publish this build."
}

$executable = Join-Path $PSScriptRoot "rattlepop\bin\Release\rattlepop.exe"
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo($executable).ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Unexpected product version: $version"
}

$makensis = @(
    (Join-Path ${env:ProgramFiles(x86)} "NSIS\makensis.exe")
    (Join-Path $env:ProgramFiles "NSIS\makensis.exe")
    (Join-Path $env:LOCALAPPDATA "Programs\NSIS\makensis.exe")
) | Where-Object { Test-Path $_ } | Select-Object -First 1

if (-not $makensis) {
    throw "NSIS was not found. Install NSIS 3 or run build.ps1 -SkipInstaller."
}

$dist = Join-Path $PSScriptRoot "dist"
[IO.Directory]::CreateDirectory($dist) | Out-Null

& $makensis "/DAPP_VERSION=$version" "/V2" "/WX" (Join-Path $PSScriptRoot "installer\rattlepop.nsi")
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$installer = Get-Item (Join-Path $dist "rattlepop-setup-$version.exe")
$stableInstaller = Join-Path $dist "rattlepop-setup.exe"
Copy-Item $installer.FullName $stableInstaller -Force

$stream = [IO.File]::OpenRead($installer.FullName)
try {
    $sha256 = [Security.Cryptography.SHA256]::Create()
    try {
        $hash = ([BitConverter]::ToString($sha256.ComputeHash($stream)) -replace '-', '').ToLowerInvariant()
    }
    finally {
        $sha256.Dispose()
    }
}
finally {
    $stream.Dispose()
}
[IO.File]::WriteAllText(
    "$($installer.FullName).sha256",
    "$hash  $($installer.Name)`r`n",
    [Text.Encoding]::ASCII)

$manifest = [ordered]@{ version = $version; notes = ""; sha256 = $hash } | ConvertTo-Json
[IO.File]::WriteAllText(
    (Join-Path $dist "version.json"),
    $manifest + "`r`n",
    (New-Object Text.UTF8Encoding($false)))

Write-Host "Built installer: $($installer.FullName)"
