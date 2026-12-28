# Phase 6 — Core and Settings Architecture

## Starting conditions
- Work is isolated on branch `phase-06-core-settings`, created from the latest Phase 5 branch head.
- Phase 5 Windows CI run #17 completed successfully.
- Phase 5 interactive runtime testing on a physical Windows desktop remains outstanding. The user explicitly authorized proceeding with Phase 6; this does not waive the runtime verification requirement before merge/release.
- `main` remains untouched. No hardware connection or motor motion is implemented.

## Task 6.1 — Core domain foundation

### Implemented
- `Core/Models/AxisId.cs`: explicit X/Y/Z/A/B identifiers.
- `Core/Models/LengthUnit.cs`: millimeter/inch conversion with finite-value validation.
- `Core/Models/AxisState.cs`: immutable axis state, finite bounds, soft-limit checked movement, and zeroing guarded by bounds.
- `Core/Models/MachineState.cs`: simulation machine state, E-STOP lockout, axis jog, and all-axis zero.
- `Core/Settings/ApplicationSettings.cs`: typed models matching the current settings JSON structure.
- `Core/Settings/SettingsValidator.cs`: validates schema version, language, units, configured axes, jog step, soft limits, and safety invariants. It rejects hardware motion being enabled.
- `Tests/JandaliCnc4Axis.Tests.csproj` and `Tests/CoreModelTests.cs`: initial xUnit tests for unit conversion, soft limits, E-STOP behavior, non-simulation jog rejection, valid settings, and unsafe hardware-motion settings.
- Added the test project to the solution and configured Windows CI to run it.

### Verification status
- Pending GitHub Actions run on this branch. Do not mark the task complete until restore, build, and test results are green.
- No desktop UI integration or runtime verification is claimed.

### Next bounded task
Implement a read-only settings loader that deserializes the existing JSON, validates it, reports actionable errors, and returns safe defaults only when explicitly requested. Do not add automatic file writes or change existing settings/profile files in that task.
