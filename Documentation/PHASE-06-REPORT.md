# Phase 6 — Core, Settings, and Board Profile Architecture

## Starting conditions
- Active work is isolated on `phase-06-core-settings`, branched from the Phase 5 implementation.
- Phase 5 Windows CI passed, but interactive runtime testing on a physical Windows desktop remains outstanding and is still required before merge/release.
- PR #2 remains a draft; `main` is unchanged.
- No real controller connection, motor pulses, or hardware motion are implemented.

## Task 6.1 — Core domain and read-only settings loader

### Implemented
- `Core/Models/AxisId.cs`, `LengthUnit.cs`, `AxisState.cs`, and `MachineState.cs`.
- Typed settings models and validation in `Core/Settings/ApplicationSettings.cs` and `SettingsValidator.cs`.
- `SettingsLoadResult.cs` and `SettingsLoader.cs`: read-only JSON/file loading, validation before returning settings, actionable missing/access/IO/JSON errors, and no silent defaults or file writes.
- Unit tests cover unit conversion, soft limits, simulated E-STOP lockout, non-simulation jog rejection, settings validation, malformed JSON, unsafe settings, and missing files.

### Verification
- GitHub Actions run #25 passed the foundation build/tests/publish/JSON validation on commit `c7db7bce6283651057ec58b2218ad6f00cc22ec1`.
- GitHub Actions run #29 passed on commit `ff5c64a0371140e0d3ff9d94f4153e506134edbd`. All steps passed, including Release build, core unit tests, self-contained Windows x64 publish, JSON validation, and artifact upload. This run includes the `System.IO` import fix in `SettingsLoader.cs`.
- Run #27 failed due to the missing `System.IO` import. The fix was committed as `ff5c64a0371140e0d3ff9d94f4153e506134edbd`; run #29 is the verified successful rerun on that commit.

## Task 6.2 — Board Profiles Loader and Validator

### Implemented on the active branch
- `Core/Profiles/BoardProfile.cs`: normalized profile metadata and readiness classification.
- `BoardProfileValidationResult.cs`: separates file validity/errors/warnings from hardware permission.
- `BoardProfileValidator.cs`: checks JSON structure, schema version, required metadata, supported axis names and duplicates, axis pin mapping shape, and explicit safety state.
- `BoardProfileLoader.cs`: read-only file loading with missing/access/IO error reporting.
- Tests cover a valid but unverified profile, an incomplete profile template, unsafe motion-enabled profile rejection, invalid/duplicate axes, and malformed JSON.
- A structurally valid profile is classified as either `Incomplete` or `Unverified`; neither classification permits hardware motion. Physical verification of exact board revision, firmware, wiring, electrical safety, and independent E-STOP remains a separate requirement.

### Verification status
- Latest full workflow for the profile loader and its tests: run #35, commit `2304344ce1fee3f19f5b5691d37925225330af3e`.
- Run #35 status at this report update: in progress. Do not mark Task 6.2 complete until its build and unit-test steps pass.
- Older concurrent runs may target earlier commits; only the run whose head SHA matches the latest branch commit is authoritative for the current source.

## Next bounded task — Task 6.3
After Task 6.2 CI is green:
- Replace the UI's ad-hoc board JSON parsing with the validated profile loader.
- Bind the UI DRO and jog actions to the immutable `MachineState` model, keeping all operations simulation-only.
- Add settings persistence only with explicit save actions, atomic write/backup behavior, and tests for backup recovery. Never overwrite source settings or board profiles automatically.
- Preserve the existing settings/profile files unless a separate approved migration is designed.
