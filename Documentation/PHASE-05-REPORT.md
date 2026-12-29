# Phase 5 — Main Window Foundation

## Scope
Stabilize the first WPF main window and make its existing simulation controls and board profile selector resolve correctly from the repository layout.

## Changes
- Corrected App.xaml StartupUri to the actual Application/MainWindow.xaml location.
- Corrected board profile loading to read files from the actual BoardProfiles root folder.
- Added Arabic and English display names to the board selector.
- Added localized E-STOP caption and retained RTL/LTR switching.
- Added the missing Application/Settings/Settings.json expected by the project file.
- Kept all motion paths simulation-only; no serial, USB, LPT, plugin, or motor pulse code was added.

## Known limitations
- Standard Arduino Uno GRBL is generally three-axis; the profile does not make A/B available.
- Board pin mappings remain unverified until exact hardware revision and firmware are confirmed.
- The E-STOP in this UI is simulated and is not a machine safety circuit.
- Windows Release build verification: PASSED on GitHub Actions using Windows Server 2025 and .NET SDK 8.0.428. The latest verified PR-head run on commit `c489a0d051efcbc095a6eaad9dbd2351652a9dfa` is run `52165682305` (run #14): restore, Release build, self-contained win-x64 publish, JSON validation, and artifact upload all passed.
- Published ZIP artifact from run #14 `17997348822` was downloaded and inspected. It contains `JandaliCnc4Axis.exe`, `Application/Settings/Settings.json`, and all six JSON files directly under `BoardProfiles/`, matching the paths expected by the app. GitHub artifact digest for run #14: `sha256:56d11e86c36768cf59cd30236f23f6d11cbdf0c0f1d9cd62588e9c6bf69d68ad`. This digest is the GitHub artifact archive digest, not a separately computed hash of the extracted executable.
- Runtime interaction testing on a physical Windows desktop has NOT yet been performed. The successful CI build proves compilation, not full UI behavior or machine compatibility.

## Required verification
1. Completed: Windows CI restore and Release build on the latest verified PR head (`c489a0d051efcbc095a6eaad9dbd2351652a9dfa`), run #14.
2. Completed: self-contained Windows x64 publish and artifact upload.
3. Completed: JSON validation for Settings.json and all six board profiles.
4. Completed: inspected the downloaded ZIP and confirmed the executable and all required JSON files are present at the expected relative paths.
5. Still required on a Windows desktop: launch and verify the startup window.
6. Still required: switch Arabic/English and confirm RTL/LTR.
7. Still required: select each of the six profiles and confirm its JSON is loaded in the UI.
8. Still required: verify simulated Jog, bounds, zero, E-STOP lockout and reset.
9. Still required: confirm no hardware connection or movement is attempted during these UI tests.
