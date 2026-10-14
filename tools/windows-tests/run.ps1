[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$RunRoot)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$source = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$results = Join-Path $RunRoot 'results'
New-Item -ItemType Directory -Force -Path $results | Out-Null
$backup = Join-Path $RunRoot 'state-backup'
$journalPath = Join-Path $RunRoot 'state-journal.json'
$journal = @{ Paths=@(); Registry=@(); RunValue=$null; RunSnapshotTaken=$false; Restart=$null }
$checks = [Collections.Generic.List[object]]::new()
$failure = $null
$version = $null
$restored = $false
$mutex = [Threading.Mutex]::new($false,'Global\rattlepop.AutomatedTests')
$ownsLock = $false
function Save-Journal {
    $temporary=$journalPath+'.tmp'
    $journal | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $temporary -Encoding UTF8
    if(Test-Path $journalPath){[IO.File]::Replace($temporary,$journalPath,$journalPath+'.previous')}else{[IO.File]::Move($temporary,$journalPath)}
}
function Backup-Path([string]$Path) {
    $item = @{Path=$Path; Backup=(Join-Path $backup ([string]$journal.Paths.Count)); Existed=(Test-Path -LiteralPath $Path)}
    $journal.Paths += $item; Save-Journal
    if ($item.Existed) { Move-Item -LiteralPath $Path -Destination $item.Backup }
}
function Backup-Registry([string]$Key) {
    $exists = Test-Path -LiteralPath $Key.Replace('HKCU\','HKCU:\')
    $file = Join-Path $backup ("registry-$($journal.Registry.Count).reg")
    if ($exists) { & reg.exe export $Key $file /y *> $null; if ($LASTEXITCODE -ne 0) { throw "Cannot preserve registry key $Key" } }
    $journal.Registry += @{Key=$Key;File=$file;Existed=$exists}; Save-Journal
    if ($exists) { Remove-Item -LiteralPath $Key.Replace('HKCU\','HKCU:\') -Recurse -Force }
}
function Run-Exe([string]$Path,[string]$Arguments,[int]$Seconds=90) {
    $process = Start-Process -FilePath $Path -ArgumentList $Arguments -PassThru
    $null = $process.Handle
    if (-not $process.WaitForExit($Seconds*1000)) { $process.Kill(); throw "Process timed out: $Path" }
    if ($process.ExitCode -ne 0) { throw "Process failed ($($process.ExitCode)): $Path" }
}
function Check([bool]$Passed,[string]$Name) {
    $checks.Add(@{name=$Name;passed=$Passed})
    if (-not $Passed) { throw $Name }
    Write-Output "PASS $Name"
}
function Config-For([string]$Version) {
    $files = @(Get-ChildItem -LiteralPath (Join-Path $env:LOCALAPPDATA 'Jamir-boop') -Filter user.config -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Directory.Name -eq $Version -and $_.LastWriteTimeUtc -ge $script:installedStart })
    if ($files.Count -ne 1) { throw "Expected one new settings file for $Version, found $($files.Count)." }
    return $files[0].FullName
}
Start-Transcript -Path (Join-Path $results 'run.log') -Force | Out-Null
try {
    if ([Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0) { throw 'Run this script in an interactive scheduled task.' }
    try { $ownsLock=$mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $ownsLock=$true }
    if(-not $ownsLock){throw 'Another Windows test run is using this profile.'}
    & (Join-Path $PSScriptRoot 'test-restore-mutex.ps1') -RunRoot $RunRoot
    Check $true 'Recovery mutex exclusion and reentrancy'
    foreach($previous in Get-ChildItem -LiteralPath (Split-Path $RunRoot -Parent) -Directory -Filter 'run-*'){
        if($previous.FullName -ne $RunRoot -and (Test-Path (Join-Path $previous.FullName 'state-journal.json'))){
            $orphans=@(Get-Process -Name 'rattlepop*',uninstall -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($previous.FullName+'\',[StringComparison]::OrdinalIgnoreCase) })
            foreach($orphan in $orphans){if(-not $orphan.HasExited){$null=$orphan.Handle;Stop-Process -Id $orphan.Id -Force -ErrorAction SilentlyContinue;if(-not $orphan.WaitForExit(5000)){throw 'An interrupted test process did not stop.'}}}
            & (Join-Path $PSScriptRoot 'restore.ps1') -RunRoot $previous.FullName
        }
    }
    if (Test-Path $journalPath) { throw "An earlier state backup requires recovery: $journalPath" }
    '<configuration><packageSources><clear/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources></configuration>' | Set-Content (Join-Path $source 'NuGet.Config') -Encoding UTF8
    Write-Output 'Building Debug and Release with the normal project scripts.'
    & (Join-Path $source 'build.ps1') -Configuration Debug -SkipInstaller
    if ($LASTEXITCODE -ne 0) { throw 'Debug build failed.' }
    & (Join-Path $source 'build.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Release build or installer failed.' }
    $version=[Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $source 'rattlepop\bin\Release\rattlepop.exe')).ProductVersion
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $csc = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
    $bin = Join-Path $source 'rattlepop\bin\Debug'
    $testExe = Join-Path $bin 'rattlepop.WindowsTests.exe'
    $ref = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
    $compilerArgs = @('/nologo','/target:exe','/platform:anycpu','/langversion:7.3','/define:DEBUG',"/win32manifest:$(Join-Path $source 'rattlepop\app.manifest')","/out:$testExe",("/r:"+(Join-Path $bin 'rattlepop.exe')))
    foreach ($name in @('System','System.Core','System.Configuration','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.Xml','UIAutomationClient','UIAutomationTypes','WindowsBase','PresentationCore','PresentationFramework','System.Xaml')) { $compilerArgs += "/r:$(Join-Path $ref ($name+'.dll'))" }
    & $csc @compilerArgs (Join-Path $PSScriptRoot 'WindowsTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Windows test compilation failed.' }
    Copy-Item (Join-Path $bin 'rattlepop.exe.config') "$testExe.config"
    New-Item -ItemType Directory -Force -Path $backup | Out-Null
    $existing = @(Get-Process -Name rattlepop -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq [Diagnostics.Process]::GetCurrentProcess().SessionId })
    if ($existing.Count -gt 1) { throw 'More than one user instance is running.' }
    if ($existing.Count -eq 1) { $journal.Restart=$existing[0].Path; Save-Journal; Run-Exe $journal.Restart '--shutdown'; if (-not $existing[0].WaitForExit(10000)) { throw 'The user instance did not close.' } }
    $originalExe = Join-Path $env:LOCALAPPDATA 'Programs\rattlepop\rattlepop.exe'
    $originalHash = if(Test-Path $originalExe){(Get-FileHash $originalExe).Hash}else{$null}
    foreach ($path in @("$env:APPDATA\rattlepop", "$env:LOCALAPPDATA\rattlepop", (Join-Path ([Environment]::GetFolderPath('Programs')) 'rattlepop.lnk'), (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'rattlepop.lnk'))) { Backup-Path $path }
    foreach ($key in @('HKCU\Software\rattlepop\License','HKCU\Software\Jamir-boop\rattlepop','HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B26D41E8-024D-42A1-8387-E6FDD9F27A8D}','HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\083d395670c91532')) { Backup-Registry $key }
    $runKey = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Run',$true)
    if ($runKey -and $runKey.GetValueNames() -contains 'rattlepop') { $journal.RunValue=@{Value=$runKey.GetValue('rattlepop',$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames);Kind=[string]$runKey.GetValueKind('rattlepop')} }
    $journal.RunSnapshotTaken=$true; Save-Journal
    if($journal.RunValue){$runKey.DeleteValue('rattlepop')}
    if($runKey){$runKey.Dispose()}
    Write-Output 'Running native Framework, WPF, mouse and keyboard tests.'
    $process=Start-Process $testExe -ArgumentList "`"$results`"" -PassThru -RedirectStandardOutput (Join-Path $results 'windows-tests.log') -RedirectStandardError (Join-Path $results 'windows-tests.stderr.log')
    $null=$process.Handle
    if(-not $process.WaitForExit(60000)){$process.Kill();throw 'Windows test program timed out.'}
    if(-not(Test-Path (Join-Path $results 'windows-tests.json'))){throw "Windows test program exited with code $($process.ExitCode) before writing its report. See windows-tests.stderr.log."}
    $testResult=Get-Content (Join-Path $results 'windows-tests.json') -Raw | ConvertFrom-Json
    Check ($process.ExitCode -eq 0 -and $testResult.failures -eq 0) 'Windows regression suite'
    Write-Output 'Running the complete smoke-test.ps1.'
    & (Join-Path $source 'smoke-test.ps1')
    if($LASTEXITCODE -ne 0){throw 'Full smoke test failed.'}
    Check $true 'Complete Windows smoke test'
    Write-Output 'Testing silent install, upgrade, data retention and uninstall.'
    $install = Join-Path $RunRoot 'installed'
    $old = Join-Path $source 'website\public-site\download\rattlepop-setup-3.4.4.exe'
    if((Get-FileHash $old).Hash -ne '2a0f3bc98846df2ad486db0c2d26309bc6ef559e6a0dcad88475160b3e7d973c'){throw 'Baseline installer checksum mismatch.'}
    Run-Exe $old "/S /D=$install"
    $installedExe=Join-Path $install 'rattlepop.exe'
    Check ([Diagnostics.FileVersionInfo]::GetVersionInfo($installedExe).ProductVersion -eq '3.4.4') 'Baseline installer version'
    $script:installedStart=[DateTime]::UtcNow
    $baseline=Start-Process $installedExe -ArgumentList '--autostart' -PassThru
    Start-Sleep -Seconds 2
    Check (-not $baseline.HasExited) 'Installed baseline starts'
    Run-Exe $installedExe '--shutdown'
    $baseline.WaitForExit(10000) | Out-Null
    $oldConfig=Config-For '3.4.4.0'
    [xml]$config=Get-Content $oldConfig
    $section=$config.configuration.userSettings.'rattlepop.Properties.Settings'
    foreach($pair in @(@('ThemeMode','Light'),@('CursorSize','6'))){
        $setting=@($section.setting | Where-Object {$_.name -eq $pair[0]}) | Select-Object -First 1
        if(-not $setting){$setting=$config.CreateElement('setting');$setting.SetAttribute('name',$pair[0]);$setting.SetAttribute('serializeAs','String');$value=$config.CreateElement('value');$setting.AppendChild($value)|Out-Null;$section.AppendChild($setting)|Out-Null}
        $setting.value=$pair[1]
    }
    $config.Save($oldConfig)
    $marker=Join-Path $env:APPDATA 'rattlepop\CursorCollections\test-preservation.txt'
    Set-Content -LiteralPath $marker -Value 'Preserve this test data.'
    $baseline=Start-Process $installedExe -ArgumentList '--autostart' -PassThru
    Start-Sleep -Seconds 1
    $installer=Get-ChildItem (Join-Path $source 'dist') -Filter 'rattlepop-setup-*.exe' | Select-Object -First 1
    Run-Exe $installer.FullName "/S /D=$install"
    Check ($baseline.WaitForExit(10000)) 'Upgrade closes the old process'
    Check ([Diagnostics.FileVersionInfo]::GetVersionInfo($installedExe).ProductVersion -eq $version) 'Upgraded installer version'
    $upgraded=Start-Process $installedExe -ArgumentList '--autostart' -PassThru
    Start-Sleep -Seconds 2
    Check (-not $upgraded.HasExited) 'Upgraded application starts'
    Run-Exe $installedExe '--shutdown';$upgraded.WaitForExit(10000)|Out-Null
    [xml]$newConfig=Get-Content (Config-For ([Reflection.AssemblyName]::GetAssemblyName($installedExe).Version.ToString()))
    $values=@{};foreach($s in $newConfig.configuration.userSettings.'rattlepop.Properties.Settings'.setting){$values[$s.name]=[string]$s.value}
    Check ($values.ThemeMode -eq 'Light' -and $values.CursorSize -eq '6') 'Upgrade preserves application settings'
    Check ((Get-Content $marker -Raw).Trim() -eq 'Preserve this test data.') 'Upgrade preserves cursor data'
    Run-Exe (Join-Path $install 'uninstall.exe') "/S _?=$install"
    Check (-not (Test-Path $installedExe)) 'Uninstall removes the test executable'
    Check (Test-Path $marker) 'Uninstall retains cursor data'
    Check (-not (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B26D41E8-024D-42A1-8387-E6FDD9F27A8D}')) 'Uninstall removes its test registration'
    if($originalHash){Check ((Get-FileHash $originalExe).Hash -eq $originalHash) 'Original installation binary is unchanged'}
    Copy-Item (Join-Path $source 'dist\*') $results -Force
}
catch { $failure=$_.Exception.ToString(); Write-Output "FAIL $failure" }
finally {
    try {
        if($ownsLock){
            Get-Process -Name rattlepop,rattlepop.WindowsTests -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($RunRoot+'\',[StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force -ErrorAction SilentlyContinue
            & (Join-Path $PSScriptRoot 'restore.ps1') -RunRoot $RunRoot
            Add-Type 'using System.Runtime.InteropServices; public static class CursorRestore { [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a,uint b,System.IntPtr c,uint d); }'
            if(-not [CursorRestore]::SystemParametersInfo(0x57,0,[IntPtr]::Zero,0)){throw 'Native cursor restoration failed.'}
        }
        $restored=$true
    }catch{$failure=([string]$failure)+"`nRESTORE FAILED: "+$_.Exception.Message}
    @{passed=($null -eq $failure);restored=$restored;error=$failure;checks=$checks;version=$version} | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $results 'summary.json.tmp') -Encoding UTF8
    Move-Item -LiteralPath (Join-Path $results 'summary.json.tmp') -Destination (Join-Path $results 'summary.json') -Force
    if($ownsLock){$mutex.ReleaseMutex()}
    $mutex.Dispose()
    Stop-Transcript | Out-Null
}
if($failure){exit 1}
