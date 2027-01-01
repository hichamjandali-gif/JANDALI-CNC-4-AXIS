# Phase 22 — Machine Configuration & Simulation I/O Report

Status: IN PROGRESS — initial implementation slice only.
Branch: `phase-22-machine-config-io`
Base: `docs/mach3-architecture-gap-review`
Parent integration commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`

## 22.0 — Baseline audit

Reviewed the Phase 16 fail-closed `HardwarePermissionGate`, the read-only `ControllerDiscovery` boundary, Phase 20 simulation execution engine, Phase 21 planner work and current `Application/Settings/Settings.json` schema.

Findings:
- `HardwarePermissionGate` is an authorization policy model and explicitly does not transmit commands.
- `ControllerDiscovery` performs best-effort read-only COM/USB inventory; it does not open a port or identify a controller protocol.
- Settings currently have top-level schemaVersion 1 and separate `machine`, `machineSetup`, `motionPlanner` and `safety` sections. Phase 22 must add a separate versioned `machineConfiguration` section without silently rewriting existing user settings.
- Existing board profiles and controller discovery are not valid sources for physical pin assignments. Phase 22 uses only explicit virtual pin IDs.

## Implemented initial slice

### 22.1 — Machine configuration model
Added `Core/Machine/MachineConfiguration.cs` with:
- Versioned machine identity, units and 3-axis / 4-axis mode.
- Explicit X/Y/Z/A enablement and optional travel bounds.
- Per-axis homing seek/latch velocities, pull-off and seek direction.
- Virtual pin assignment metadata: port, pin, direction, role, active level, inversion and debounce.
- Spindle and coolant simulation configuration.
- Validation for schema version, required XYZ axes, A-axis mode consistency, finite/ranged travel and homing values, unique pin ownership, direction/role compatibility, and spindle bounds.

### 22.2 — Virtual Pins/Ports registry
Added an in-memory `VirtualIoRegistry`:
- Configures only validated virtual assignments.
- Separates input injection/read from output write/read.
- Rejects unconfigured pins and direction mismatches.
- Records an explicitly labelled SIMULATOR / SIMULATION event history.
- Contains no serial, USB, LPT, GPIO, native driver, vendor SDK or controller transport implementation.

### Tests added
Added `Tests/MachineConfigurationTests.cs` covering default validation, 3/4-axis consistency, duplicate and mismatched pins, invalid numeric/travel settings, virtual input/output behavior, event labelling and invalid configuration rejection.

## Verification status

- Source commits:
  - Machine model and virtual registry: `b67b917815e4e129a15ff7ddfce77c07ea98c7ba`
  - Initial tests: `beaf67d9dc49440c413407ad276a08f6ce4d1610`
- Windows CI runs for the test commit were observed starting and are pending. No passing result is claimed in this report.
- Settings.json persistence, UI, limit switches, homing sequence, spindle/coolant execution integration, full negative hardware-boundary tests and manual Windows acceptance remain outstanding.

## Safety boundary

This implementation is simulation-only. It does not open a device, load a vendor driver, send controller commands, generate pulses, switch a relay, drive a VFD, or operate a physical spindle/coolant output. Simulated E-STOP must never be treated as the independent physical emergency-stop circuit. No physical machine test or safety certification is claimed.
