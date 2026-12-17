"""Local regression checks for the Windows SSH test driver."""
import base64
import contextlib
import importlib.util
import io
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch


spec = importlib.util.spec_from_file_location('windows_driver', Path(__file__).resolve().parents[1] / 'test-windows.py')
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)
RUN_ID = 'run-0123456789ab'
REMOTE = rf'C:\Users\superadmin\AppData\Local\rattlepop-test-runs\{RUN_ID}'
RECOVERY = f'powershell -NoProfile -ExecutionPolicy Bypass -File "{REMOTE}\\source\\tools\\windows-tests\\restore.ps1" -RunRoot "{REMOTE}"'


class DriverTests(unittest.TestCase):
    def execute(self, summary=None, poll_error=None, copy_error=None, unregister_error=None, states=('Ready',), state_error=None, dist_error=None):
        scripts, events = [], []
        output = io.StringIO()
        state_index = 0
        copy2 = shutil.copy2
        error = None
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)

            def check_transport_options(command):
                options = ['-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=yes', '-o', 'ConnectTimeout=15', '-o', 'ServerAliveInterval=15', '-o', 'ServerAliveCountMax=4']
                self.assertEqual(command[1:1 + len(options)], options)

            def check_output(command, **kwargs):
                nonlocal state_index
                if command[0] == 'git':
                    return b''
                self.assertEqual(command[0], 'ssh')
                check_transport_options(command)
                script = base64.b64decode(command[-1].split()[-1]).decode('utf-16le')
                scripts.append(script)
                if 'New-Item -ItemType Directory -Path $p' in script:
                    return REMOTE + '\n'
                if 'summary.json' in script:
                    if poll_error:
                        raise poll_error
                    return 'DONE\n' + json.dumps(summary) if summary is not None else 'Running'
                if script.strip().endswith('Select-Object -ExpandProperty State'):
                    events.append('state')
                    if state_error:
                        raise state_error
                    state = states[min(state_index, len(states) - 1)]
                    state_index += 1
                    return state
                if 'Unregister-ScheduledTask' in script:
                    events.append('unregister')
                    if unregister_error:
                        raise unregister_error
                if 'Remove-Item' in script:
                    events.append('delete')
                    self.assertTrue((root / 'dist' / 'version.json').is_file())
                    self.assertTrue((root / 'dist' / 'rattlepop-setup-3.4.5.exe').is_file())
                return ''

            def run(command, **kwargs):
                self.assertEqual(command[0], 'scp')
                check_transport_options(command)
                if '-r' in command:
                    events.append('results-copy')
                    if copy_error:
                        raise copy_error
                    local = Path(command[-1])
                    (local / 'version.json').write_text('{}')
                    (local / 'rattlepop-setup-3.4.5.exe').write_bytes(b'installer')

            def copy(source, destination):
                events.append('dist-copy')
                if dist_error:
                    raise dist_error
                return copy2(source, destination)

            with patch.object(driver, 'ROOT', root), patch.object(sys, 'argv', ['test-windows.py', 'superadmin@workLP']), \
                    patch.object(driver.uuid, 'uuid4', return_value=SimpleNamespace(hex='0123456789abcdef')), \
                    patch.object(driver.subprocess, 'check_output', side_effect=check_output), \
                    patch.object(driver.subprocess, 'run', side_effect=run), patch.object(driver.time, 'sleep'), \
                    patch('shutil.copy2', side_effect=copy), contextlib.redirect_stdout(output):
                try:
                    driver.main()
                except BaseException as caught:
                    error = caught
        return error, output.getvalue(), scripts, events

    def test_timeout_prints_desktop_recovery_and_keeps_original_error(self):
        error, output, scripts, events = self.execute(unregister_error=subprocess.CalledProcessError(255, ['ssh']))
        self.assertIsInstance(error, TimeoutError)
        self.assertIn(RECOVERY, output.splitlines())
        self.assertIn('Wait until the test task has stopped.', output)
        self.assertIn('never over SSH', output)
        self.assertIn('Remote cleanup failed.', output)
        self.assertNotIn('delete', events)
        self.assertFalse(any('restore.ps1' in script for script in scripts))

    def test_polling_ssh_failure_preserves_error_even_if_unregister_fails(self):
        original = subprocess.CalledProcessError(255, ['ssh', 'poll'])
        for unregister_error in (None, subprocess.CalledProcessError(255, ['ssh', 'unregister'])):
            with self.subTest(unregister_error=unregister_error):
                error, output, scripts, events = self.execute(poll_error=original, unregister_error=unregister_error)
                self.assertIs(error, original)
                self.assertIn(RECOVERY, output.splitlines())
                self.assertNotIn('delete', events)
                self.assertFalse(any('restore.ps1' in script for script in scripts))

    def test_success_copies_results_then_waits_and_deletes_only_guarded_run(self):
        error, output, scripts, events = self.execute({'passed': True, 'restored': True}, states=('Running', 'Ready'))
        self.assertIsNone(error)
        self.assertEqual(events, ['results-copy', 'dist-copy', 'dist-copy', 'state', 'state', 'unregister', 'delete'])
        self.assertIn('Remote run removed: ' + REMOTE, output)
        cleanup = next(script for script in scripts if 'Remove-Item' in script)
        for guard in ("$root='" + REMOTE + "'", '[string]::IsNullOrWhiteSpace($root)',
                      '[string]::IsNullOrWhiteSpace($env:LOCALAPPDATA)', '[IO.Path]::GetFullPath($root)',
                      "$path.StartsWith($base+'\\run-'", '[IO.Path]::GetDirectoryName($path) -ne $base',
                      "[IO.Path]::GetFileName($path) -ne '" + RUN_ID + "'", '$path -ne $root'):
            self.assertIn(guard, cleanup)
            self.assertLess(cleanup.index(guard), cleanup.index('Remove-Item -LiteralPath $path -Recurse -Force'))

    def test_failed_or_unrestored_run_is_retained(self):
        for summary, error_type in (({'passed': False, 'restored': True}, SystemExit),
                                    ({'passed': True, 'restored': False}, RuntimeError)):
            with self.subTest(summary=summary):
                error, _, _, events = self.execute(summary)
                self.assertIsInstance(error, error_type)
                self.assertEqual(events, ['results-copy', 'unregister'])

    def test_result_or_dist_copy_failure_is_retained(self):
        for options, expected_events in (({'copy_error': subprocess.CalledProcessError(1, ['scp'])}, ['results-copy', 'unregister']),
                                         ({'dist_error': OSError('local copy failed')}, ['results-copy', 'dist-copy', 'unregister'])):
            with self.subTest(options=options):
                error, _, _, events = self.execute({'passed': True, 'restored': True}, **options)
                self.assertIs(error, next(iter(options.values())))
                self.assertEqual(events, expected_events)

    def test_running_task_or_cleanup_transport_failure_is_retained(self):
        failure = subprocess.CalledProcessError(255, ['ssh'])
        for options in ({'states': ('Running',)}, {'state_error': failure}, {'unregister_error': failure}):
            with self.subTest(options=options):
                error, output, _, events = self.execute({'passed': True, 'restored': True}, **options)
                self.assertIsNone(error)
                self.assertNotIn('delete', events)
                self.assertIn(REMOTE, output)
                if 'states' in options:
                    self.assertEqual(events.count('state'), 30)
                    self.assertIn('Test task has not stopped.', output)
                else:
                    self.assertIn('Remote cleanup failed.', output)


if __name__ == '__main__':
    unittest.main()
