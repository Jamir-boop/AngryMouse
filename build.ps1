[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$solution = Join-Path $PSScriptRoot "AngryMouse.sln"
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

Write-Host "Built ${Configuration}: AngryMouse\bin\$Configuration\AngryMouse.exe"

if ($SkipInstaller) {
    return
}

if ($Configuration -ne "Release") {
    throw "The installer can only be built from the Release configuration."
}

$executable = Join-Path $PSScriptRoot "AngryMouse\bin\Release\AngryMouse.exe"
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

& $makensis "/DAPP_VERSION=$version" "/V2" "/WX" (Join-Path $PSScriptRoot "installer\AngryMouse.nsi")
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$installer = Get-Item (Join-Path $dist "AngryMouse-setup.exe")
$hash = (Get-FileHash -LiteralPath $installer.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$manifest = [ordered]@{ version = $version; notes = ""; sha256 = $hash } | ConvertTo-Json
[IO.File]::WriteAllText(
    (Join-Path $dist "version.json"),
    $manifest + "`r`n",
    (New-Object Text.UTF8Encoding($false)))

Write-Host "Built installer: $($installer.FullName)"
