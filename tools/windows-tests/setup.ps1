[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$work = Join-Path $env:LOCALAPPDATA 'AngryMouse-test-runs\tools'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = if (Test-Path $vswhere) { & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | Select-Object -First 1 }
if (-not $msbuild) {
    $setup = Join-Path $work 'vs_buildtools.exe'
    Invoke-WebRequest 'https://aka.ms/vs/17/release/vs_buildtools.exe' -OutFile $setup -UseBasicParsing
    $signature = Get-AuthenticodeSignature -LiteralPath $setup
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') { throw 'The Visual Studio installer signature is invalid.' }
    $process = Start-Process $setup -ArgumentList '--quiet --wait --norestart --nocache --add Microsoft.VisualStudio.Workload.ManagedDesktopBuildTools' -Wait -PassThru
    if ($process.ExitCode -notin @(0,3010)) { throw "Build Tools install failed: $($process.ExitCode)" }
}
$nsis = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
if (-not (Test-Path $nsis)) {
    $setup = Join-Path $work 'nsis-3.13-setup.exe'
    $expectedHash = 'DB9A1038BBC0E53FEF24F423FD609979BD578E942F1BE1198DB186D1C42652A3'
    if (-not (Test-Path $setup) -or (Get-FileHash $setup -Algorithm SHA256).Hash -ne $expectedHash) {
        Invoke-WebRequest 'https://downloads.sourceforge.net/project/nsis/NSIS%203/3.13/nsis-3.13-setup.exe' -OutFile $setup -UseBasicParsing
    }
    if ((Get-FileHash $setup -Algorithm SHA256).Hash -ne $expectedHash) { throw 'The NSIS installer checksum is invalid.' }
    $process = Start-Process $setup -ArgumentList '/S' -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "NSIS install failed: $($process.ExitCode)" }
}
if (-not (Test-Path $nsis)) { throw 'NSIS was not installed at the expected path.' }
if (-not (Test-Path "${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2")) { throw '.NET Framework 4.7.2 targeting pack is missing.' }
Write-Output 'Windows build prerequisites are ready.'
