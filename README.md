# AngryMouse

<p align="center">
  <img src="AngryMouse/Resources/IconPng.png" alt="AngryMouse icon" width="100" height="100">
</p>

AngryMouse is a free, open-source Windows utility that makes the pointer grow when you shake the mouse, similar to macOS “shake to locate”.

This repository is a detached fork of the retired `Longi94/AngryMouse` project.

## Features

- Activate by shaking the mouse, a configurable keyboard shortcut or Double Ctrl gesture, or both.
- Choose hold or toggle activation.
- Tune shake sensitivity, visible duration, animation speed, and cursor size.
- Use the current Windows cursor or a PNG cursor collection, with per-role hotspot adjustment.
- Optionally hide the normal cursor while the enlarged collection cursor is visible.
- Light and dark themes, start-with-Windows support, and minimize-to-tray startup.
- Import/export settings packages, optionally including custom cursor collections.
- Multi-monitor and per-monitor DPI support.

## Install

AngryMouse requires Windows with .NET Framework 4.7.2 or later.

Download and run [AngryMouse-setup.exe](https://github.com/Jamir-boop/AngryMouse/releases/latest/download/AngryMouse-setup.exe) from the latest GitHub release.

Settings from the former paid product or AngryMouse 2.x are not migrated.

AngryMouse supports Windows 10 and Windows 11. Older Windows versions are best-effort and are not part of the compatibility test matrix.

## Use

AngryMouse opens its settings window on a normal launch and continues running in the notification area. Configure an activation source, shake the mouse or use the selected keyboard method, and use the tray menu to reopen settings or exit.

Under **Activation > Hotkey**, choose a regular shortcut, Double Left Ctrl, Double Right Ctrl, or Double Either Ctrl. Double Either requires both taps to use the same physical Ctrl key. In Toggle mode, press Ctrl twice to toggle the enlarged cursor. In Hold mode, tap Ctrl once, then hold the second press until you want to deactivate it. You can optionally require the Windows key to remain held for the full gesture. The Ctrl and Windows keys are passed through to Windows and other applications.

Keyboard activation is available only on the current interactive desktop, not the sign-in or secure desktop. AngryMouse clears incomplete key gestures after lock, unlock, session, UAC, or Ctrl+Alt+Del desktop transitions; an activation already latched in Toggle mode remains on.

Custom collections are stored in `%APPDATA%\AngryMouse\CursorCollections`. A collection is a folder of PNG files; use the cursor-role editor to assign images and adjust hotspots. Settings ZIP imports are validated and custom collections are renamed when a name already exists.

## Build

Requirements:

- Visual Studio with the .NET desktop development workload
- .NET Framework 4.7.2 targeting pack
- NuGet package restore
- NSIS 3

From PowerShell:

```powershell
.\build.ps1
.\smoke-test.ps1
```

The Release executable is written to `AngryMouse\bin\Release\AngryMouse.exe`; the installer and update metadata are written to `dist\`.

## Release

Run `.\build.ps1`.
Create a GitHub release tagged `v<version>`.
Attach `dist\AngryMouse-setup.exe` and `dist\version.json` to the release.

## Automated Windows tests

Run `python3 tools/test-windows.py` with an existing Windows SSH destination as its argument. The Windows account must have administrator access for first-time tool installation and an active, unlocked desktop for input tests.

The runner transfers the current working-tree files to a separate test directory, installs missing build tools, builds Debug and Release, and runs the Windows regression and smoke tests. It also tests silent installation, reinstallation of the same build over a running app, settings and cursor-data retention, and uninstall.

Tests run through an interactive scheduled task. The runner closes a running AngryMouse instance, preserves its data, registry entries, and shortcuts, then restores them and restarts it if necessary. A named mutex prevents overlapping runs. A state journal permits recovery after an interrupted run. Dedicate the desktop to the tests while they run; input is restricted to test-owned windows.

Reports, logs, screenshots, and the tested installer are copied to `artifacts/windows/`. Installer files are also copied to `dist/`. A failed check returns a nonzero exit code. The temporary scheduled task is removed after the run.

## Troubleshooting

- If no enlarged cursor appears, confirm at least one activation source is enabled and reduce the shake speed/turn thresholds.
- If Double Ctrl also triggers another pointer effect, disable the conflicting Windows or PowerToys shortcut, choose a different Ctrl side, or enable the Windows-key requirement.
- StickyKeys can latch Ctrl after repeated presses, while FilterKeys or BounceKeys can ignore the second press. If either accessibility feature interferes with Double Ctrl, use a regular AngryMouse shortcut instead.
- If a custom collection is missing or empty, AngryMouse falls back to the bundled Standard collection.
- Cursor PNGs must contain no more than 16,777,216 pixels (4096 × 4096, or an equivalent area). Reduce larger images before import. Oversized images have no preview and use the built-in cursor fallback; enable debug logging to see the reason.
- If the normal cursor remains hidden after an abnormal exit, reopening or exiting AngryMouse restores the Windows cursor scheme; Windows mouse settings can also reload it.
- Enable debug logging in Settings when diagnosing a problem. The log is `%APPDATA%\AngryMouse\debug.log` and is capped at 1 MiB.
- A settings-save warning means changes remain active only for the current session; check that `%APPDATA%` is writable before retrying.
