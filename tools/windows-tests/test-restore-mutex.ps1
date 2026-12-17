[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$RunRoot)
$ErrorActionPreference='Stop'
if([string]::IsNullOrWhiteSpace($RunRoot) -or [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)){throw 'Empty test directory.'}
$testBase=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'AngryMouse-test-runs'))
$canonicalRunRoot=[IO.Path]::GetFullPath($RunRoot)
if(-not $canonicalRunRoot.StartsWith($testBase+'\run-',[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetDirectoryName($canonicalRunRoot) -ne $testBase -or $canonicalRunRoot -ne $RunRoot){throw 'Unexpected test directory.'}
$fixtureRoot=Join-Path $canonicalRunRoot 'mutex-fixture'
if(Test-Path -LiteralPath $fixtureRoot){throw 'Mutex fixture already exists.'}
$recoveryScript=Join-Path $PSScriptRoot 'restore.ps1'
$fixtureJournal=Join-Path $fixtureRoot 'state-journal.json'
$fixtureBackup=Join-Path $fixtureRoot 'state-backup'
$fixtureMarker=Join-Path $fixtureBackup 'marker.txt'
$fixturePassed=$false
function Assert-RecoveryBlocked {
    $probeScript=@'
$ErrorActionPreference='Stop'
try { & 'RESTORE' -RunRoot 'FIXTURE'; exit 2 }
catch { if($_.Exception.Message -eq 'A test run is still active'){exit 0}; throw }
'@.Replace('RESTORE',$recoveryScript.Replace("'","''")).Replace('FIXTURE',$fixtureRoot.Replace("'","''"))
    $encodedProbe=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($probeScript))
    $probe=Start-Process powershell.exe -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -EncodedCommand '+$encodedProbe) -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $RunRoot 'results\restore-mutex.stdout.log') -RedirectStandardError (Join-Path $RunRoot 'results\restore-mutex.stderr.log')
    try {
        $null=$probe.Handle
        if(-not $probe.WaitForExit(15000)){
            $probe.Kill()
            if(-not $probe.WaitForExit(5000)){throw 'Recovery mutex probe did not stop.'}
            throw 'Recovery mutex probe timed out.'
        }
        if($probe.ExitCode -ne 0){throw "Recovery mutex exclusion failed ($($probe.ExitCode)). See restore-mutex.stderr.log."}
    } finally { $probe.Dispose() }
}
try {
    New-Item -ItemType Directory -Path $fixtureBackup | Out-Null
    @{Paths=@();Registry=@();RunSnapshotTaken=$false;Restart=$null} | ConvertTo-Json | Set-Content -LiteralPath $fixtureJournal -Encoding UTF8
    Set-Content -LiteralPath $fixtureMarker -Value 'Mutex fixture data.' -Encoding UTF8
    $journalHash=(Get-FileHash -LiteralPath $fixtureJournal).Hash
    $markerHash=(Get-FileHash -LiteralPath $fixtureMarker).Hash
    Assert-RecoveryBlocked
    if((Get-FileHash -LiteralPath $fixtureJournal).Hash -ne $journalHash -or (Get-FileHash -LiteralPath $fixtureMarker).Hash -ne $markerHash){throw 'Blocked recovery changed the mutex fixture.'}

    & $recoveryScript -RunRoot (Join-Path $fixtureRoot 'no-journal')
    $errorRoot=Join-Path $fixtureRoot 'invalid-journal'
    New-Item -ItemType Directory -Path $errorRoot | Out-Null
    Set-Content -LiteralPath (Join-Path $errorRoot 'state-journal.json') -Value 'invalid JSON' -Encoding UTF8
    $recoveryFailed=$false
    try { & $recoveryScript -RunRoot $errorRoot } catch { $recoveryFailed=$true }
    if(-not $recoveryFailed){throw 'Recovery did not reject the invalid fixture journal.'}
    Assert-RecoveryBlocked
    if((Get-FileHash -LiteralPath $fixtureJournal).Hash -ne $journalHash -or (Get-FileHash -LiteralPath $fixtureMarker).Hash -ne $markerHash){throw 'Blocked recovery changed the mutex fixture.'}

    & $recoveryScript -RunRoot $fixtureRoot
    if((Test-Path -LiteralPath $fixtureJournal) -or (Test-Path -LiteralPath $fixtureBackup)){throw 'Reentrant fixture restoration failed.'}
    Assert-RecoveryBlocked
    $fixturePassed=$true
} finally {
    if($fixturePassed){
        if([string]::IsNullOrWhiteSpace($fixtureRoot)){throw 'Empty mutex fixture path.'}
        Remove-Item -LiteralPath $fixtureRoot -Recurse -Force
    }else{Write-Output "Mutex fixture retained: $fixtureRoot"}
}
