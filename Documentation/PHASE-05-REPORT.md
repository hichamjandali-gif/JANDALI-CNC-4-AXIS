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
- Windows WPF build and runtime testing have not yet been performed in this execution environment.

## Required verification
1. Run dotnet restore on Windows 10/11 with .NET 8 SDK.
2. Run dotnet build -c Release.
3. Launch and verify the startup window.
4. Switch Arabic/English and confirm RTL/LTR.
5. Select each of the six profiles and confirm its JSON is loaded.
6. Verify simulated Jog, bounds, zero, E-STOP lockout and reset.
