# Phase 6 — Core, Settings, Board Profiles, and Simulation UI

**Status:** Implementation and automated CI acceptance complete.  
**Date:** 2026-12-28  
**Branch:** `phase-06-core-settings`  
**Pull request:** [PR #2](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/2) — open, draft, unmerged; base `phase-05-main-window`.  
**Verified implementation commit:** `7d966170c02cf3bc9b1b1307be59eacefa6ebfd8`  
**Latest branch head after documentation synchronization:** `45c8ce367b3713d4c2314d7bd9391ee58788aae1`.

## Acceptance evidence

- GitHub Actions run #63: [completed successfully](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52273374954).
- Exact head SHA: `7d966170c02cf3bc9b1b1307be59eacefa6ebfd8`.
- All workflow steps passed: restore, Release build, core unit tests, self-contained Windows x64 publish, JSON configuration validation, and artifact upload.
- Artifact: `JANDALI-CNC-4-AXIS-Windows-x64`, artifact ID `18039563744`, size 67,459,538 bytes.
- The latest run includes the final UI display of the supported axes and the profile verification state.
- Earlier intermediate commits had CI failures when a XAML event was committed before its matching code-behind handler. The next code commit supplied the handler; subsequent full workflows passed. These were transient incomplete-commit failures, not failures on the accepted head.

## Task 6.1 — Core domain models and settings loader

Implemented:
- Axis identifiers and linear unit conversion.
- Immutable axis and machine state models.
- Soft-limit checking, simulated jogging, simulated E-STOP lockout/reset, and zeroing.
- Typed application settings and validation.
- Read-only settings loading with explicit missing-file, access, IO, and malformed-JSON errors.
- Unsafe settings are rejected; defaults are not silently written over the user's files.

Verification:
- Run #29 passed on commit `ff5c64a0371140e0d3ff9d94f4153e506134edbd`, including build, tests, Windows x64 publish, JSON validation, and artifact upload.

## Task 6.2 — Board profile loader and validator

Implemented:
- Typed profile metadata and readiness classification (`Incomplete` / `Unverified`).
- Read-only profile loading.
- Validation of schema, metadata, connection information, supported axes, duplicate/unknown axes, axis pin mappings, and explicit safety state.
- Invalid pin types and negative numeric pin values are rejected.
- A valid profile is never considered physically verified. Every profile continues to report hardware motion disabled.

Verification:
- The test suite loads all six bundled board profile files through the production loader.
- Tests verify the GRBL profile exposes X/Y/Z only and that no profile authorizes hardware motion.
- Invalid motion-enabled profiles and invalid pin values are rejected.

## Task 6.3 — UI integration with validated profiles and simulation state

Implemented:
- Replaced ad-hoc board JSON parsing in the window with `BoardProfileLoader` and `BoardProfileValidator`.
- Board names are read from the validated bilingual profile metadata.
- Board status shows connection type, supported axes, and whether the profile is incomplete or hardware-unverified.
- DRO values and jog operations now use the `MachineState` model rather than a separate coordinate dictionary.
- Simulated E-STOP blocks jogging until reset; soft limits are enforced by the core model.
- Linear axes use mm or inch; A uses degrees with its own jog-step control and independent rotary soft limits.
- B remains a prepared future axis, not an active axis in the four-axis UI.

## Task 6.4 — Explicit settings persistence and backup recovery

Implemented:
- Startup first checks the user's Local Application Data settings file; if it does not exist, the bundled settings file is read.
- The bundled settings file is not modified by the application.
- Added an explicit **Save settings** action. No settings are written merely by starting the application or changing a control.
- Settings are validated before saving.
- Save writes a temporary file in the destination directory, flushes it, then replaces the target atomically while creating a uniquely named backup of the previous file.
- Backup restore validates the backup through the production settings loader before attempting restoration.
- Failed validation does not overwrite the current settings file.
- If settings cannot be loaded, the application reports the error and uses safe in-memory simulation settings; it does not silently overwrite the source file.

## Task 6.5 — Automated tests

Coverage includes:
- Linear unit conversion and axis soft limits.
- E-STOP lockout/reset and rejection of jogging outside simulation.
- Settings schema, active/prepared axis rules, simulation-only safety invariants, linear and rotary jog steps, and zero-inclusive limits.
- Loading the actual bundled settings file through `SettingsLoader`.
- Loading and validating all six actual board profiles.
- Rejection of unsafe profile motion settings, invalid/duplicate axes, malformed JSON, invalid pin types, and negative pin values.
- Settings save/reload, backup creation, restoration after corruption, and rejection of unsafe settings without overwriting the existing file.

## Task 6.6 — Safety review

The accepted Phase 6 implementation remains simulation-only:
- `hardwareMotionEnabled` must remain false.
- Every board profile must declare `safety.motionEnabled: false`.
- Simulation must remain enabled.
- An independent hardwired E-STOP remains a required safety condition.
- Motion without a physically verified controller profile remains prohibited.
- No serial/USB/LPT connection, vendor plugin, motor pulse, spindle command, or physical movement was implemented.
- The on-screen E-STOP is simulated only; it is not a physical emergency-stop circuit.

## Task 6.7 — Final build and report

<badge color="success">Complete — CI Run #63</badge>

The exact latest branch head passed the complete workflow and produced the Windows x64 artifact. The phase report and project roadmap are synchronized in the feature branch. Final documentation-head CI Run #66 also passed on `45c8ce367b3713d4c2314d7bd9391ee58788aae1`: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52273963123.

## Remaining manual gate before merge/release

Automated CI does not prove interactive desktop behavior. The published application still needs a manual run on a Windows 10/11 desktop:
1. Launch the published executable.
2. Check Arabic/English layout and text.
3. Select each of the six board profiles and confirm the displayed supported axes/readiness.
4. Test X/Y/Z/A simulated jogging, mm/inch display, A degrees, zeroing, soft-limit rejection, and simulated E-STOP lockout/reset.
5. Save settings, restart, and confirm the selected language/profile/steps persist and the backup is present.
6. Confirm no hardware connection or motor movement is attempted.

Phase 5 desktop runtime testing is also still outstanding. Do not merge PR #1 or PR #2, and do not release or claim hardware support until the required desktop and hardware verification gates have been completed and reviewed.

## Repository safety checkpoint

- `main` remains at `4ab52606be96df95768b98e957ab270a10cbcfef`; it was not modified.
- Phase 5 branch remains at `0acd410be5ebc2b673ef78d4b7fc3fe887b09b7b`.
- Phase 6 work remains isolated on `phase-06-core-settings`.
- PR #2 remains open as a draft and unmerged.
- No existing board profile was rewritten by the application. The bundled settings file was extended in this feature branch to document the rotary jog step and rotary soft limits.
