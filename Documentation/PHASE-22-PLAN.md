# Phase 22 — Machine Configuration & Simulation I/O Plan

Status: IMPLEMENTED — 22.0–22.8 source, UI, persistence and integration work recorded. Windows CI Run #39 passed on branch head `1da86a6ab61322a18e91dd70bf657bc875963e72` (316/316 tests, 0 warnings, 0 errors). Manual Windows acceptance remains outstanding.
Branch: `phase-22-machine-config-io`
Base: `docs/mach3-architecture-gap-review`
Parent integration commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`

## Objective

Create a machine-configuration model and a deterministic, fully simulated Pins/Ports I/O layer for the JANDALI-CNC-4-AXIS application. This phase must not open or communicate with any physical device. All input and output states are virtual, explicitly identified as simulation, and isolated from controller transports.

## Engineering sequence

### 22.0 — Baseline audit and safety boundary
- Audit Phase 16 HardwarePermissionGate, controller abstraction, Phase 20 execution states, Phase 21 motion planner settings, and current Settings.json validation.
- Define a strict simulation I/O interface with no Serial, USB, LPT, GPIO, driver, SDK, or native hardware implementation.
- Keep the physical hardware permission gate closed. Reject attempts to instantiate a physical backend from this phase.
- Record the current settings schema and compatibility/migration requirements before changing it.

**Progress checkpoint (2027-01-01):** 22.0–22.5 Core simulation models are implemented. 22.6 bilingual UI and versioned Settings.json persistence/backup are implemented. 22.7 execution/playback/jog interlocks, homing controls and M-code virtual spindle/coolant routing are integrated. 22.8 tests and a dedicated Windows CI workflow are added. Final exact-head CI and manual Windows acceptance remain open.

### 22.1 — Machine configuration model
- Define a versioned MachineConfiguration model: machine identity, 3/4-axis capability, axis enablement, units, travel ranges, homing parameters, input/output pin assignments, spindle and coolant simulation settings.
- Model ports and pins using stable identifiers, direction (input/output), signal role, active level, debounce and optional inversion.
- Validate uniqueness, direction/role compatibility, supported ranges, and required assignments.
- Never infer a real board pinout from a board name or USB VID/PID.

### 22.2 — Virtual Pins/Ports registry
- Implement an in-memory deterministic registry of virtual ports and pins.
- Support read/write only within the simulation boundary; output writes update virtual state and event history, never hardware.
- Reject duplicate pin ownership, invalid port references, direction mismatches, and writes to input-only pins.
- Provide explicit simulation labels in diagnostics and UI.

### 22.3 — Limit-switch simulation
- Add per-axis minimum/maximum limit input configuration, active-high/active-low semantics, optional debounce, and virtual trigger/release controls.
- Feed simulated limit states into a machine-state/safety monitor without creating physical controller commands.
- Define deterministic behavior for simultaneous limits, contradictory states, disconnected/unassigned virtual pins, and limit activation while simulated motion is active.
- Keep hard/soft limits distinct; Phase 21 planner soft travel limits remain a separate software constraint.

### 22.4 — Homing simulation
- Model a configurable, deterministic homing sequence per enabled axis: seek direction, simulated fast seek, back-off, slow latch, pull-off, and zero/reference assignment.
- Require the relevant virtual home/limit input to be configured and triggered by the simulator; do not silently succeed when absent.
- Support X/Y/Z and optional A with angular units for A. Do not imply physical repeatability or calibration.
- Abort the simulated homing sequence safely on STOP, simulated fault, contradictory limit states, or invalid configuration.
- Homing is simulation-only; no pulses, physical movement, or controller homing command.

### 22.5 — Spindle and coolant simulation
- Model spindle Off/Clockwise/Counter-clockwise, commanded RPM, configured simulated RPM bounds, and optional at-speed delay/state.
- Model coolant Off, Flood, and Mist as virtual outputs with mutually compatible configuration rules.
- Reflect M3/M4/M5 and M7/M8/M9 as simulated state changes only, preserving interpreter/execution semantics.
- Do not drive relays, VFDs, PWM, or physical outputs.

### 22.6 — UI and settings persistence
- Add a Machine Configuration screen in Arabic RTL and English LTR only.
- Provide clear sections for axis enablement, virtual ports/pins, limit switches, homing, spindle, and coolant.
- Add a visual virtual I/O monitor showing signal name, assigned virtual pin, direction, active state, inversion and simulation status.
- Persist configuration in a versioned `machineConfiguration` section of Settings.json with safe defaults and schema validation.
- Handle invalid or older settings explicitly; no silent pin remapping or automatic hardware detection.

### 22.7 — Integration with simulation and operator controls
- Connect virtual input/output state only to the simulation machine-state layer.
- Integrate simulated limits/homing and spindle/coolant states with the Phase 20 execution engine and Phase 21 planner through explicit interfaces.
- Preserve distinct Cycle Start, Feed Hold, STOP, Reset, and simulated E-STOP behaviors. STOP remains a separate program termination command; it must not be conflated with Feed Hold or Reset.
- Ensure simulated limit/homing faults prevent further simulated motion until the defined reset/recovery path is followed.
- No physical controller transport is registered or enabled.

### 22.8 — Verification, documentation and review
- Add unit tests for schema validation, pin uniqueness/direction, active polarity, debounce, limit transitions, contradictory switches, homing success/failure/abort, spindle/coolant state transitions, and execution integration.
- Add explicit negative tests proving that no physical I/O backend can be created or reached from the Phase 22 simulation path.
- Run Windows CI on the exact final commit: restore, build, complete tests, self-contained win-x64 publish, Settings.json validation and artifact upload.
- Record exact source SHA, run URL, test counts, warnings/errors and known limitations in the Phase 22 report and project roadmap.
- Request user manual acceptance before declaring Phase 22 closed.

## Safety invariants

1. Simulation-only: no USB, Serial/COM, LPT, GPIO, native driver, vendor SDK, controller transport, step/direction pulses, relay, PWM, VFD, spindle or coolant hardware output.
2. Physical E-STOP remains an independent hardware circuit; a simulated E-STOP is not a substitute and must be labelled as simulated.
3. No board-specific pin mapping is assumed. Board selection and any future physical compatibility work require verified manufacturer documentation and a separately approved hardware phase.
4. Missing, invalid, contradictory or ambiguous configuration fails closed.
5. The user-facing UI and documentation must never imply that simulation proves real machine wiring, homing, limit-switch operation, spindle control, or safety certification.

## Exit criteria

- All 22.0–22.8 deliverables implemented and documented.
- Windows CI Run #39 succeeded on the exact branch head `1da86a6ab61322a18e91dd70bf657bc875963e72` with 316 passed, 0 failed/skipped, 0 build warnings and 0 build errors; publish, JSON validation and artifact upload passed.
- Negative safety-boundary tests pass.
- Manual Windows UI acceptance is recorded.
- Phase 22 is not merged into the development base or main until the user explicitly approves the completed phase.
