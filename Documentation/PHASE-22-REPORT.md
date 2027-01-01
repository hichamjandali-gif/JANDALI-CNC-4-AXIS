# Phase 22 — Machine Configuration & Simulation I/O Report

Status: IMPLEMENTED — Windows CI passed on the implementation source; manual Windows acceptance is still required.
Branch: `phase-22-machine-config-io`
Base: `docs/mach3-architecture-gap-review`
Parent integration commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`

## 22.0 — Baseline audit

Reviewed the Phase 16 fail-closed `HardwarePermissionGate`, read-only `ControllerDiscovery`, Phase 20 simulation execution engine, Phase 21 planner work and current `Application/Settings/Settings.json` schema.

Findings:
- `HardwarePermissionGate` is an authorization policy model and does not transmit commands.
- `ControllerDiscovery` performs best-effort read-only COM/USB inventory; it does not open a port or identify a controller protocol.
- Settings use root schemaVersion 1 and separate `machine`, `machineSetup`, `motionPlanner` and `safety` sections. Phase 22 adds a separate `machineConfiguration` object while retaining root schema version 1 for backward compatibility.
- Board profiles and controller discovery are not valid sources for physical pin assignments. Phase 22 uses explicit virtual pin IDs only.

## 22.1 — Machine configuration model

Added `Core/Machine/MachineConfiguration.cs`:
- Versioned machine identity, units and 3-axis / 4-axis mode.
- Explicit X/Y/Z/A enablement and optional travel bounds.
- Per-axis homing seek/latch velocities, pull-off and direction.
- Virtual pin metadata: port, pin, direction, role, axis, active level, inversion and debounce.
- Spindle and coolant simulation settings.
- Fail-closed validation for schema, enum values, required XYZ, A-axis mode, finite travel/homing values, pin ownership, role/direction, axis association, debounce and spindle bounds.

## 22.2 — Virtual Pins/Ports registry

Added in-memory `VirtualIoRegistry`:
- Input injection/read and output write/read are separate.
- Unconfigured pins and direction mismatches are rejected.
- Active-high/low and inversion semantics are applied.
- Every change is recorded with SIMULATOR / SIMULATION source labels.
- No physical transport, device or vendor driver is implemented.

## 22.3 — Limit-switch simulation

Added `MachineLimitMonitor` for per-axis minimum/maximum virtual inputs. It reports active limits and contradictory simultaneous min/max states. The coordinator latches a motion-inhibit fault; releasing the input alone does not clear the fault.

## 22.4 — Homing simulation

Added deterministic FastSeek → Backoff → SlowLatch → PullOff → Completed states. A configured virtual Home input is required; no silent success occurs. Abort and failure latch an interlock. Active homing prevents Cycle Start, Resume, jog and simulated playback. A simulated zero reference is recorded only after the complete input sequence.

The machine configuration screen exposes simulated homing controls and the state sequence; virtual Home/Limit inputs can be toggled in the monitor.

## 22.5 — Spindle and coolant simulation

Added spindle Off/Clockwise/CounterClockwise, RPM validation, simulated at-speed delay and optional virtual enable output. M3/M4/M5 update only this virtual model. Flood/Mist can be independently combined; M7/M8/M9 update virtual coolant state only. No relay, PWM, VFD or physical output exists.

## 22.6 — UI and settings persistence

Added `Application/MachineConfigurationWindow/MachineConfigurationWindow.cs` and a main-window entry:
- Arabic RTL and English LTR only.
- Axis enablement, optional travel bounds and homing parameters.
- Virtual port/pin map with signal role, axis, direction, active-high/low, inversion, debounce and live state.
- Explicit SIMULATION state labels and a live monitor.
- Spindle enable/RPM/at-speed delay and Flood/Mist settings.
- Monitor-only mode while execution is active or an interlock is latched.

Added `machineConfiguration` to `Application/Settings/Settings.json` and `ApplicationSettings`. `SettingsValidator` now validates the machine configuration. Existing `SettingsStore.SaveToFile` performs validated atomic writes and preserves the previous settings file as a unique backup; persistence/backup round-trip tests were added.

## 22.7 — Execution and motion simulation integration

Added `MachineSimulationCoordinator`:
- Gates Phase 20 Cycle Start/Resume/Advance and the main UI's simulation playback and jog paths.
- Refreshes virtual limit inputs before each simulation frame; active or contradictory limits stop the executor and latch motion inhibition.
- Homing failure/abort latches the same interlock. The fault is cleared only by explicit Reset after all limit inputs are released.
- M3/M4/M5 and M7/M8/M9 source-line events are retained by the unified G-code interpreter and routed to virtual spindle/coolant models.
- STOP remains a separate non-resumable program termination operation; it does not act as Feed Hold or Reset and does not clear a latched machine fault.
- Reset does not bypass an active limit input.

The Phase 21 planner remains a software motion planner. The coordinator gates the simulation playback path before its visual frames advance; it does not add a physical controller connection.

## 22.8 — Tests and CI

Added:
- `Tests/MachineConfigurationTests.cs`: configuration, pin direction/uniqueness, polarity, limits, homing sequence, homing interlock, reset, spindle/coolant M-code routing, STOP separation and no-physical-transport surface checks.
- `Tests/MachineConfigurationSettingsTests.cs`: machineConfiguration schema, persistence round-trip and validated backup preservation.
- `.github/workflows/phase-22-windows-ci.yml`: Windows restore, Release build with warnings as errors, complete test suite, self-contained win-x64 publish, Settings.json safety validation, portable ZIP, SHA-256 manifest and artifact upload.

Earlier CI attempts exposed compile errors in enum qualification, executor test imports and statement syntax. Those issues were corrected. Windows CI Run #35 succeeded on source commit `ec896b04bffb4ff6ca6c9098e3807bca88a6173d`: 316 passed, 0 failed, 0 skipped. Release build reported 0 warnings and 0 errors. Self-contained win-x64 publish, Settings.json safety validation, portable ZIP packaging and artifact upload all succeeded. Run: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53189825142. Artifact ID `18421661976`, size 144,504,175 bytes, digest `sha256:05baeaca20b0c69d74c4287f3e65084b871340c69c674483510b83ddb31169f8`. Documentation-only follow-up commits may trigger another workflow; manual Windows acceptance remains outstanding.

## Remaining acceptance gates

- Confirm the latest branch-head Windows CI succeeds with zero failed tests, zero build warnings and zero build errors, and that publish, JSON validation and artifact upload all pass.
- Manual Windows visual/runtime acceptance of the new screen and interlock behavior remains outstanding.
- User approval is required before merge into the development integration branch. `main` remains unchanged.

## Safety boundary

Simulation only. No USB/Serial/COM/LPT/GPIO/native driver/vendor SDK/controller transport, physical pulses, relays, PWM, VFD, spindle or coolant hardware output. Simulated E-STOP is not the independent physical E-STOP. No physical machine test or safety certification is claimed.
