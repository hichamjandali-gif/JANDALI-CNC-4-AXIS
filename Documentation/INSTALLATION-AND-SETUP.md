# Installation and Setup — JANDALI CNC 4 AXIS

## Target platform
- Windows 10/11, 64-bit (x64).
- Release package is intended to be self-contained for .NET 8; a separate .NET runtime installation should not be required when the published package is complete.
- The package is unsigned unless a later release explicitly records a verified code-signing certificate. Windows SmartScreen may show an unknown-publisher warning.

## Install / portable use
1. Download the Windows x64 portable ZIP from the Phase 18 GitHub Actions artifact or the eventual approved GitHub Release.
2. Verify its SHA-256 using the accompanying `SHA256SUMS.txt` before extracting.
3. Extract the ZIP to a writable folder, for example `Documents\\JANDALI-CNC-4-AXIS`. Do not run the application from inside the ZIP.
4. Start `JandaliCnc4Axis.exe`.
5. On first start, confirm the header explicitly says simulation only / hardware motion disabled.
6. Select a board profile only for offline profile inspection. Selecting a profile does not establish hardware compatibility.
7. Save settings only after reviewing the selected language and simulation preferences.

## User data and settings
- Bundled defaults are stored under `Application/Settings/Settings.json` in the package.
- User settings are stored under `%LOCALAPPDATA%\\JandaliCnc4Axis\\Settings.json`.
- Project files use the `.jcnc` format. Keep independent backups of project files and any machine-specific measurements.
- Do not overwrite or delete the user's settings or project backups when upgrading. Copy them aside before replacing an older portable folder.

## First-run checks
- Confirm the application opens without an unhandled exception.
- Switch Arabic/English and inspect right-to-left / left-to-right layout.
- Open the CAD/CAM workspace, load a sample project, and inspect its drawing and toolpath preview.
- Load a G-code file only for parsing and preview; do not connect a machine.
- Confirm the E-STOP indicator is understood as a software simulation indicator, not a physical emergency stop.

## Troubleshooting
- If Windows blocks launch, verify the ZIP checksum and extract again to a local writable folder. Do not disable security software blindly.
- If the application does not start, record the Windows version, exact error text, and package SHA-256.
- If settings fail to load, preserve the original file before any repair. The application may fall back to safe in-memory simulation settings.
- For display clipping, use a larger desktop resolution and Windows display scaling; the main window has a minimum size.
- Report issues with the exact app version, steps, and a screenshot/log. Do not include private project files unless necessary.

## Release verification boundary
A successful CI publish proves that the Windows x64 package was produced by the workflow. It does not prove manual launch on every Windows PC, driver compatibility, controller communication, machine calibration, or safe physical operation. Those require separate user testing and qualified machine commissioning.
