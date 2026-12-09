# After Dark 5.5 — Different module per monitor

Adds **Options → Choose modules…**. Choose an installed screensaver for each connected display, click OK, then Apply. The dialog selects **Different module per display** automatically. Preview, Run now and automatic Windows activation then use those assignments.

The existing spanning mode, a common module with one instance per display, and primary-only mode remain available. Existing display-mode settings are preserved on upgrade.

## Download

Open [After Dark 5.5 — English Edition](https://github.com/gpetruzzi/after-dark-classic/releases/tag/v5.5.0) and download **AfterDark-5.5-Setup-English.exe** under Assets. The source archive and SHA-256 checksums are also included.

![Display modes](docs/options-5.5-english.png)

![Choose modules per monitor](docs/monitor-modules-5.5-english.png)

## Assignments

Choices are saved by Windows display device name under `HKCU\Software\AfterDarkClassic\MonitorModules`. They follow that identifier when primary status or enumeration order changes. Windows can assign new identifiers after hardware or port changes; review the assignments then. Disconnected-display entries are retained. A new display or a removed/uninstalled assigned module falls back to the current available main-panel module.

Each assigned engine reads a private, temporary folder-selection key. Only the folder-key path in that process's memory is redirected; the user's global module choice is never cycled between screens. Temporary keys are removed after normal cleanup. Forced wrapper termination may leave unused temporary keys, which later sessions do not reuse.

Each module uses its existing saved module settings. If the same module is assigned twice, both use the same saved settings. This version does not provide separate parameter sets for the same module on different screens. Fixed per-monitor assignments take precedence over Randomizer in this mode. Other modes retain the configured randomizer behavior.

## Install or update

Exit the tray application and close previews. Run `AfterDark-5.5-Setup-English.exe`, keeping the existing installation folder. No uninstall is needed. In Options, choose modules, accept the dialog and click Apply. Then use Preview.

## Native compatibility and source

Retains the 5.1.3 private native DATA correction and the 5.2 spanning canvas. Original engine, DLL and module files are not modified. `src/MonitorModules.cs` implements assignments and their dialog. `NativeEngine.cs` gives each process a private folder-selection path; `EnginePrivateData.cs` isolates native shared DATA before DLL initialization. Session windows and native processes still exit together on input or layout changes.

Build on Windows with Windows PowerShell and .NET Framework 4.5 or later:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Destination .\dist
powershell -ExecutionPolicy Bypass -File .\tests\run.ps1
```

The shared-DATA fixture tests additionally require Python 3 and run via `tests/run-shared-data.ps1`.

## Verification and limits

Tests cover different assignment resolution by device identifier, unavailable-module fallback, assigned-mode layout, and native memory containing different selection paths in two concurrent engine processes. Existing spanning, independent-process, shutdown, startup rollback and crash-cleanup tests passed. Options and assignment-dialog rendering were inspected. Installer payload hashes and module catalog were checked.

Automated checks cover assignment resolution and private native selection paths; sandbox rendering uses default settings. The maintainer reported successful operation of the recent display-mode builds on a two-monitor setup. This does not establish compatibility with every original module, sound configuration or mixed-DPI arrangement. This release remains marked Pre-release.

## Credits and notices

Credit to Xnitro67 on YouTube, author of `After Dark 4.0 Settings.bat`, used as the basis for the settings implementation.

This is an independent, unofficial compatibility project. Original After Dark software, modules, artwork, help and sounds belong to their respective owners. Version 5.5 identifies this project, not an official Berkeley Systems release. See NOTICE.md and THIRD_PARTY_FILES.csv. No redistribution authorization for all original files has been verified; this notice grants no rights to them. A license for newly written code has not yet been selected.
