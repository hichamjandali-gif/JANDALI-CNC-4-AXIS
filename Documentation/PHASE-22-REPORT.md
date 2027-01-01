# Phase 22 — Machine Configuration & Simulation I/O Report

Status: IN PROGRESS — Core simulation models implemented through 22.5; UI, persistence, execution integration and final verification remain.
Branch: `phase-22-machine-config-io`
Base: `docs/mach3-architecture-gap-review`
Parent integration commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`

## 22.0 — Baseline audit

Reviewed the Phase 16 fail-closed `HardwarePermissionGate`, read-only `ControllerDiscovery`, Phase 20 simulation execution engine, Phase 21 planner work and current `Application/Settings/Settings.json` schema.

Findings:
- `HardwarePermissionGate` is an authorization policy model and explicitly does not transmit commands.
- `ControllerDiscovery` performs best-effort read-only COM/USB inventory; it does not open a port or identify a controller protocol.
- Settings currently have top-level schemaVersion 1 and separate `machine`, `machineSetup`, `motionPlanner` and `safety` sections. Phase 22 must add a separate versioned `machineConfiguration` section without silently rewriting existing user settings.
- Existing board profiles and controller discovery are not valid sources for physical pin assignments. Phase 22 uses only explicit virtual pin IDs.

## Implemented Core slices

### 22.1 — Machine configuration model
Added `Core/Machine/MachineConfiguration.cs` with versioned machine identity, units, 3/4-axis mode, explicit X/Y/Z/A enablement and optional travel bounds, homing parameters, virtual pin assignment metadata, spindle and coolant simulation settings. Validation checks schema version, required XYZ axes, A-axis mode consistency, finite/ranged travel and homing values, unique pin ownership, role/direction compatibility, axis association, debounce range and spindle bounds.

### 22.2 — Virtual Pins/Ports registry
Added an in-memory `VirtualIoRegistry`:
- Configures only validated virtual assignments.
- Separates input injection/read from output write/read.
- Rejects unconfigured pins and direction mismatches.
- Applies active-level and inversion semantics.
- Records explicitly labelled SIMULATOR / SIMULATION event history.
- Contains no serial, USB, LPT, GPIO, native driver, vendor SDK or controller transport implementation.

### 22.3 — Limit-switch simulation
Added `MachineLimitMonitor` for configured per-axis minimum/maximum virtual inputs. It reports active limits and contradictory simultaneous min/max states with a motion-inhibited result. This is a simulation state report, not a physical safety circuit or motor stop.

### 22.4 — Homing simulation
Added an input-driven deterministic homing state machine with FastSeek, Backoff, SlowLatch, PullOff, Completed, Aborted and Faulted states. It requires a configured virtual Home input and only assigns a simulated zero reference after the complete trigger/release sequence. It does not generate motion or pulses.

### 22.5 — Spindle and coolant simulation
Added simulated spindle Off/Clockwise/CounterClockwise state, RPM bounds, explicit simulated at-speed delay and optional virtual spindle-enable output. Added Flood/Mist coolant state with configuration gating and optional virtual output updates. These models never access physical outputs.

## Tests added

`Tests/MachineConfigurationTests.cs` now covers default model validation, 3/4-axis consistency, duplicate/direction-invalid pins, numeric/travel validation, virtual input/output separation, invalid configuration rejection, contradictory limits, full homing sequence, homing failure/abort, spindle direction/RPM/at-speed behavior, coolant gating and input inversion semantics.

## Verification status

- Branch implementation commits include:
  - Machine model and virtual registry: `b67b917815e4e129a15ff7ddfce77c07ea98c7ba`
  - Initial tests: `beaf67d9dc49440c413407ad276a08f6ce4d1610`
  - Simulated limits/homing: `1c07fc530c256ea5b72dd284d3d22bcd109114c5`
  - Expanded tests: `6b99ef304299b65de18d5f1ed1333411dc892d3f`
  - Spindle/coolant simulation: `db4b47ee936aef7938a2fa880c9b7369a2751d94`
  - Final test assertion update in this checkpoint: `3644639420e9c1b6234a1565818a076a72e9e7f6`
- The earlier Phase 19/20/21 workflow runs started after the first implementation test commit and reported successful restore/build/test stages; those runs do not validate the later 22.3–22.5 additions or the current branch head.
- Current implementation branch head at this report update: `bb9bcace63e58aee1c49040fafba9c11eb01ac92`.\n- **No final passing CI result is claimed for the current branch head.**
- Settings.json persistence, bilingual UI, execution integration, final exact-head Windows CI and manual Windows acceptance remain outstanding.

## Safety boundary

This implementation is simulation-only. It does not open a device, load a vendor driver, send controller commands, generate pulses, switch a physical relay, drive a VFD, or operate a physical spindle/coolant output. Simulated E-STOP must never be treated as the independent physical emergency-stop circuit. No physical machine test or safety certification is claimed.
