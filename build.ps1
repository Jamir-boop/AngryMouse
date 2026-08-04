[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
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
