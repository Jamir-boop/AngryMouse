#!/usr/bin/env python3
"""Provision and test the current working tree on a Windows SSH host."""
import argparse
import base64
import json
from pathlib import Path
import subprocess
import tempfile
import time
import uuid
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('host', help='Existing SSH destination, for example user@windows-host')
    args = parser.parse_args()
    if args.host.startswith('-') or any(c.isspace() for c in args.host):
        parser.error('Use one SSH host or user@host.')
    options = ['-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=yes', '-o', 'ConnectTimeout=15', '-o', 'ServerAliveInterval=15', '-o', 'ServerAliveCountMax=4']

    def ps(script):
        encoded = base64.b64encode(("$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';\n" + script).encode('utf-16le')).decode()
        return subprocess.check_output(['ssh', *options, args.host, 'powershell.exe -NoProfile -EncodedCommand ' + encoded], text=True)

    run_id = 'run-' + uuid.uuid4().hex[:12]
    remote = ps("$p=Join-Path $env:LOCALAPPDATA 'rattlepop-test-runs\\" + run_id + "';New-Item -ItemType Directory -Path $p | Out-Null;Write-Output $p").strip()
    task = 'rattlepop-test-' + run_id
    local = ROOT / 'artifacts' / 'windows' / run_id
    local.mkdir(parents=True)
    print('Windows run:', remote, flush=True)
    tracked = subprocess.check_output(['git', 'ls-files', '-z'], cwd=ROOT).decode().split('\0')
    include = [p for p in tracked if p and (p.startswith(('rattlepop/', 'installer/', 'website/public-site/fonts/')) or p in ('rattlepop.sln', 'build.ps1', 'smoke-test.ps1', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt', 'AGENTS.md') or p == 'website/public-site/download/rattlepop-setup-3.4.4.exe')]
    include += [str(p.relative_to(ROOT)) for p in (ROOT / 'tools' / 'windows-tests').glob('*') if p.is_file()]
    with tempfile.TemporaryDirectory(prefix='rattlepop-windows-') as temp:
        archive = Path(temp) / 'source.zip'
        with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED) as z:
            for name in sorted(set(include)):
                z.write(ROOT / name, name)
        subprocess.run(['scp', *options, str(archive), args.host + ':' + remote.replace('\\', '/') + '/source.zip'], check=True)
    print('Installing missing build prerequisites.', flush=True)
    print(ps("$root='" + remote + "';Expand-Archive -LiteralPath ($root+'\\source.zip') -DestinationPath ($root+'\\source');& ($root+'\\source\\tools\\windows-tests\\setup.ps1')"), flush=True)
    launch = r'''
$root='REMOTE';$task='TASK'
$action=New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -ExecutionPolicy Bypass -File "'+$root+'\source\tools\windows-tests\run.ps1" -RunRoot "'+$root+'"')
$principal=New-ScheduledTaskPrincipal -UserId ([Security.Principal.WindowsIdentity]::GetCurrent().Name) -LogonType Interactive -RunLevel Limited
$settings=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 20)
Register-ScheduledTask -TaskName $task -Action $action -Principal $principal -Settings $settings | Out-Null
Start-ScheduledTask -TaskName $task
'''.replace('REMOTE', remote).replace('TASK', task)
    ps(launch)
    print('Running in the signed-in desktop. Logs and screenshots will be collected.', flush=True)
    last = ''
    remove_remote = False
    try:
        try:
            for _ in range(240):
                data = ps(r"$p='REMOTE\results\summary.json';if(Test-Path $p){Write-Output 'DONE';Get-Content $p -Raw}else{$log='REMOTE\results\run.log';if(Test-Path $log){Get-Content $log -Tail 2}else{Get-ScheduledTask -TaskName 'TASK' | Select-Object -ExpandProperty State}}".replace('REMOTE', remote).replace('TASK', task)).strip()
                if data.startswith('DONE'):
                    result = json.loads(data[4:].lstrip('\ufeff\r\n '))
                    break
                if data != last:
                    print(data, flush=True)
                    last = data
                time.sleep(5)
            else:
                raise TimeoutError('Windows run did not finish. Inspect its state journal before any cleanup.')
        except (OSError, subprocess.SubprocessError):
            print('Wait until the test task has stopped. Run this command on the workLP desktop, never over SSH:', flush=True)
            print(f'powershell -NoProfile -ExecutionPolicy Bypass -File "{remote}\\source\\tools\\windows-tests\\restore.ps1" -RunRoot "{remote}"', flush=True)
            raise
        subprocess.run(['scp', *options, '-r', args.host + ':' + remote.replace('\\', '/') + '/results/.', str(local)], check=True)
        print(json.dumps(result, indent=2), flush=True)
        print('Local results:', local, flush=True)
        if result['restored'] is not True:
            raise RuntimeError('Windows state restoration failed; the backup was retained on the host.')
        if result['passed'] is not True:
            raise SystemExit(1)
        for file in [*local.glob('rattlepop-setup*.exe*'), local / 'version.json']:
            import shutil
            (ROOT / 'dist').mkdir(exist_ok=True)
            shutil.copy2(file, ROOT / 'dist' / file.name)
        remove_remote = True
    finally:
        try:
            if remove_remote:
                # The summary is written before the task releases its mutex and transcript.
                for _ in range(30):
                    state = ps("Get-ScheduledTask -TaskName '" + task + "' | Select-Object -ExpandProperty State").strip()
                    if state in ('Ready', 'Disabled'):
                        break
                    time.sleep(1)
                else:
                    remove_remote = False
                    print('Test task has not stopped. Remote run retained:', remote, flush=True)
            # Removing registration does not stop a task that is still restoring user state.
            ps("Unregister-ScheduledTask -TaskName '" + task + "' -Confirm:$false -ErrorAction SilentlyContinue")
            if remove_remote:
                ps(r'''
$root='REMOTE'
if([string]::IsNullOrWhiteSpace($root) -or [string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)){throw 'Empty test directory.'}
$base=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'rattlepop-test-runs'))
$path=[IO.Path]::GetFullPath($root)
if(-not $path.StartsWith($base+'\run-',[StringComparison]::OrdinalIgnoreCase) -or [IO.Path]::GetDirectoryName($path) -ne $base -or [IO.Path]::GetFileName($path) -ne 'RUN_ID' -or $path -ne $root){throw 'Unexpected test directory.'}
Remove-Item -LiteralPath $path -Recurse -Force
'''.replace('REMOTE', remote.replace("'", "''")).replace('RUN_ID', run_id))
                print('Remote run removed:', remote, flush=True)
        except (OSError, subprocess.SubprocessError):
            print('Remote cleanup failed. Inspect the retained run folder:', remote, flush=True)


if __name__ == '__main__':
    main()
