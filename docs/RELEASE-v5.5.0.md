# After Dark 5.5 — English Edition

**Pre-release** of the independent After Dark compatibility project.

## What's new

- **Different screensaver per monitor:** Options → Choose modules… assigns an installed module to each connected display. Click OK, then Apply.
- **One continuous animation across the extended desktop:** choose Span all displays (one animation).
- Also supports one instance of the current module per display, or primary-display-only playback.
- Private native DATA isolation prevents original libraries and modules from sharing incompatible state across processes.
- Preview respects the chosen module. Fixed monitor assignments take precedence over Randomizer.
- Display diagnostics records the detected monitors, mode, assignments and native module loading.
- English control panel and classic installer, with version metadata **5.5.0.0**.

Each module uses its saved settings. Two displays assigned the same module share that module's parameter settings. Display assignments are saved by Windows device identifier; review them after hardware or port changes.

## Download and update

Under **Assets**, download **AfterDark-5.5-Setup-English.exe**. The complete source archive and **SHA256SUMS.txt** are also available.

Choose **Exit** from the current tray icon and close previews before installing. Keep the existing folder suggested by Setup. No prior uninstall is required.

For different modules, open **Options → Choose modules…**, choose each module, click **OK → Apply → Preview**. To return to a single extended animation, select **Span all displays (one animation)** and click Apply. The floating Setup configuration panel continues to use the primary display.

## Status

The maintainer reported successful operation of the recent display-mode builds on a two-monitor setup. Automated checks cover native DATA isolation, relocation handling, assignment resolution, private selection paths, display layouts, coordinated shutdown and package integrity. Sandbox rendering checks use default settings and do not establish compatibility with every original module, sound configuration or mixed-DPI arrangement. This remains a pre-release.

## Credits and notice

Credit to **Xnitro67 on YouTube**, author of the original **After Dark 4.0 Settings.bat** used as the basis for the settings implementation.

This is an unofficial, independent project, not affiliated with or endorsed by Berkeley Systems or the current rights holders. Original After Dark software and resources belong to their respective owners. Inclusion here does not make those materials open source or grant redistribution permission. Read README, NOTICE and THIRD_PARTY_FILES.csv for details.
