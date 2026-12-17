[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$RunRoot)
$ErrorActionPreference='Stop'
$recoveryMutex=[Threading.Mutex]::new($false,'Global\rattlepop.AutomatedTests')
$ownsRecoveryLock=$false
try {
    try { $ownsRecoveryLock=$recoveryMutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $ownsRecoveryLock=$true }
    if(-not $ownsRecoveryLock){throw 'A test run is still active'}
    $base=Join-Path $env:LOCALAPPDATA 'rattlepop-test-runs'
    if(-not ([IO.Path]::GetFullPath($RunRoot)).StartsWith($base+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected test directory.'}
    $journalPath=Join-Path $RunRoot 'state-journal.json'
    if(-not (Test-Path $journalPath)){return}
    $journal=Get-Content $journalPath -Raw | ConvertFrom-Json
    $backup=Join-Path $RunRoot 'state-backup'
    $allowedPaths=@("$env:APPDATA\rattlepop", "$env:LOCALAPPDATA\rattlepop", (Join-Path ([Environment]::GetFolderPath('Programs')) 'rattlepop.lnk'), (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'rattlepop.lnk'))
    $allowedKeys=@('HKCU\Software\rattlepop\License','HKCU\Software\Jamir-boop\rattlepop','HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B26D41E8-024D-42A1-8387-E6FDD9F27A8D}','HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\083d395670c91532')
    foreach($item in $journal.Paths){
        if([string]::IsNullOrWhiteSpace($item.Path) -or $allowedPaths -notcontains $item.Path -or -not $item.Backup.StartsWith($backup+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected backup path.'}
        if($item.Existed){
            if(Test-Path -LiteralPath $item.Backup){
                if(Test-Path -LiteralPath $item.Path){Remove-Item -LiteralPath $item.Path -Recurse -Force}
                Move-Item -LiteralPath $item.Backup -Destination $item.Path
            }elseif(-not(Test-Path -LiteralPath $item.Path)){throw "Original data and backup are missing: $($item.Path)"}
        }elseif(Test-Path -LiteralPath $item.Path){Remove-Item -LiteralPath $item.Path -Recurse -Force}
    }
    foreach($item in $journal.Registry){
        if($allowedKeys -notcontains $item.Key -or -not $item.File.StartsWith($backup+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Unexpected registry backup.'}
        if($item.Existed -and -not(Test-Path -LiteralPath $item.File)){throw 'A required registry backup is missing.'}
        $providerPath=$item.Key.Replace('HKCU\','HKCU:\')
        if(Test-Path -LiteralPath $providerPath){Remove-Item -LiteralPath $providerPath -Recurse -Force}
        if($item.Existed){& reg.exe import $item.File | Out-Null;if($LASTEXITCODE -ne 0){throw "Registry restore failed: $($item.Key)"}}
    }
    if($journal.RunSnapshotTaken){
        $key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\Microsoft\Windows\CurrentVersion\Run')
        if($journal.RunValue){$key.SetValue('rattlepop',$journal.RunValue.Value,[Microsoft.Win32.RegistryValueKind]$journal.RunValue.Kind)}else{$key.DeleteValue('rattlepop',$false)}
        $key.Dispose()
    }
    if($journal.Restart){Start-Process $journal.Restart -ArgumentList '--autostart'|Out-Null}
    if([string]::IsNullOrWhiteSpace($backup)){throw 'Empty backup path.'}
    Remove-Item -LiteralPath $journalPath
    foreach($extra in @(($journalPath+'.tmp'),($journalPath+'.previous'))){if(Test-Path -LiteralPath $extra){Remove-Item -LiteralPath $extra}}
    Remove-Item -LiteralPath $backup -Recurse -Force
    Write-Output 'Original application state restored.'
} finally {
    try { if($ownsRecoveryLock){$recoveryMutex.ReleaseMutex()} }
    finally { $recoveryMutex.Dispose() }
}
