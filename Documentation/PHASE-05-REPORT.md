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
- Windows Release build verification: PASSED on GitHub Actions using Windows Server 2025 and .NET SDK 8.0.428. `dotnet restore JandaliCnc4Axis.sln` passed, `dotnet build JandaliCnc4Axis.sln --configuration Release --no-restore` passed, all Settings/BoardProfiles JSON files parsed successfully, and the build output artifact was uploaded.
- Runtime interaction testing on a physical Windows desktop has NOT yet been performed. The successful CI build proves compilation, not full UI behavior or machine compatibility.

## Required verification
1. Completed: Windows CI restore and Release build.
2. Completed: JSON validation for Settings.json and all six board profiles.
3. Still required on a Windows desktop: launch and verify the startup window.
4. Still required: switch Arabic/English and confirm RTL/LTR.
5. Still required: select each of the six profiles and confirm its JSON is loaded in the UI.
6. Still required: verify simulated Jog, bounds, zero, E-STOP lockout and reset.
