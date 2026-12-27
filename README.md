# JANDALI CNC 4 AXIS

Foundation build 0.1.0 — C# WPF / .NET 8 / Windows 10 and 11.

## Current scope
- WPF main window with four simulated DRO axes: X, Y, Z, A.
- Arabic/English UI toggle with RTL/LTR layout.
- Simulated Jog, zero, and simulated E-STOP state.
- Board profile selector backed by JSON files in `BoardProfiles/`.
- GRBL, LPT Green, LPT Blue, USB RnR Red, USB AKZ250, and Custom profile files.
- Settings stored in `Application/Settings/Settings.json`.

## Safety boundary
This build is simulation-only. It contains no serial, USB, LPT, plugin, step-pulse, or real motion implementation. The E-STOP button is a software simulation control and is NOT a machine safety circuit.

Unknown board pins are intentionally null. The Green LPT mapping is recorded from the user's supplied mapping and is not independently verified. GRBL pin mapping is a common Uno reference and must be checked against the exact board and firmware.

## Build
Requires Windows 10/11 and .NET 8 SDK with WPF targeting support.

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

See `Documentation/PHASE-05-REPORT.md` for the latest implementation and verification status.
