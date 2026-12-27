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
- Windows Release build verification: PASSED on GitHub Actions using Windows Server 2025 and .NET SDK 8.0.428. The latest run on current branch head `3d8a2ce859babaff4d968b6a33a9632dd3c628a0` is run `52161884410` (run #9): restore, Release build, self-contained win-x64 publish, JSON validation, and artifact upload all passed.
- Published ZIP artifact `17997110538` was downloaded and inspected. It contains `JandaliCnc4Axis.exe`, `Application/Settings/Settings.json`, and all six JSON files directly under `BoardProfiles/`, matching the paths expected by the app. ZIP SHA-256: `760fcb9a563e4c0c79f4b566f3ff561fcdbf615ac73b702744c5d8df40745e1c`.
- Runtime interaction testing on a physical Windows desktop has NOT yet been performed. The successful CI build proves compilation, not full UI behavior or machine compatibility.

## Required verification
1. Completed: Windows CI restore and Release build on the current branch head.
2. Completed: self-contained Windows x64 publish and artifact upload.
3. Completed: JSON validation for Settings.json and all six board profiles.
4. Completed: inspected the downloaded ZIP and confirmed the executable and all required JSON files are present at the expected relative paths.
5. Still required on a Windows desktop: launch and verify the startup window.
6. Still required: switch Arabic/English and confirm RTL/LTR.
7. Still required: select each of the six profiles and confirm its JSON is loaded in the UI.
8. Still required: verify simulated Jog, bounds, zero, E-STOP lockout and reset.
9. Still required: confirm no hardware connection or movement is attempted during these UI tests.
