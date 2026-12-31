# JANDALI CNC — Mach3 Functional Study and Architecture Gap Review

**Date:** 2026-12-31  
**Base:** `1dc06f385637e1812e50f48d0fb63cb307b57991` (v1.1 visual board selector feature branch)  
**Branch:** `docs/mach3-architecture-gap-review`  
**Status:** Engineering review document only. No application source, machine profile, settings, database, or hardware behavior changed.

## 1. Reference material reviewed

This review uses the published Mach3 product feature overview, the Mach3 Mill Installation and Configuration Guide, and the Mach3 Mill Usage Guide (release 1.84+). The manuals cover screen controls, DRO entry, jogging, MDI/Teach, Wizards, G-code loading/running, toolpath display, E-stop, limits/home switches, spindle/coolant, probing, encoders/MPG, charge pump, motor tuning, ports/pins, backlash, slaving, work offsets, tool tables, fixtures, and program execution controls.

This is a functional/architecture study, not a claim to have reverse-engineered Mach3 source code. Mach3 is proprietary. We must implement independent code and must not copy protected implementation.

## 2. Mach3 functional model relevant to JANDALI CNC

1. **Operator screen:** machine state, reset, DROs, machine/work coordinates, jog, feed/spindle overrides, G-code list, toolpath viewport, cycle controls and status.
2. **Machine configuration:** machine profile, axis enable/direction, step scaling, velocity/acceleration, input/output mapping, spindle setup, homing direction/speed/offset, soft limits, backlash and slaving.
3. **Program execution:** parser/interpreter, modal state, line numbers, single block, optional stop, block delete, rewind, feed hold, stop, run-from-line and safe restart.
4. **Coordinate/tool data:** machine coordinates, G54–G59, G52/G92, tool table, tool-length and diameter compensation, fixture offsets and touch-off workflows.
5. **Motion:** coordinated interpolation, rapid/feed moves, arcs, constant-velocity/blended corners, acceleration constraints, rotary axes and synchronized state reporting.
6. **Machine I/O:** spindle direction/speed, relays, coolant, probe, home/limit inputs, MPG/encoders and optional charge-pump/drive-enable interlocks.
7. **Extensibility:** screen customization, Wizards, macros and hardware-vendor motion plugins.

Mach3's manuals emphasize that a USB motion device requires its own vendor plugin; a generic USB-to-parallel adapter is not equivalent. Therefore JANDALI must not identify a board from a generic USB VID/PID alone or invent a USB protocol.

## 3. Verified JANDALI implementation already present

### CAD/CAM and file pipeline
- WPF/.NET 8 Windows desktop foundation; Arabic RTL and English LTR only.
- 2D geometry drawing and editing, project save/open, versioned project format and backup recovery.
- CAM stock/setup, tool records, Profile/Pocket/Drilling/Facing operation data.
- Deterministic toolpath generation for supported geometries and operations.
- Toolpath simulation with sampled cutter/holder envelope checks, stock and configured travel-bound checks.
- G-code generation, strict validation, preview and text export.
- Versioned Generic Safe, GRBL and Mach3-style post-processors.

### Machine-control and software architecture
- Machine-control-first UI with X/Y/Z/A DRO, Jog, external G-code source list, 3D preview, playback controls and simulation overrides.
- Common ISO-style external G-code preview parser. It is not a full Mach3 interpreter and rejects unsupported constructs.
- Controller abstraction, offline mock, GRBL parser/loopback and hard-disabled physical serial transport.
- Fail-closed hardware permission policy, conceptual independent E-STOP architecture, calibration calculations, G54–G59 storage/conversion, diagnostics and inspection-only recovery checkpoints.
- Visual controller profile selector with read-only COM/USB inventory. It does not open ports, identify firmware, configure pins or authorize motion.

### Verification status
- Historical Phase 14–18 records report successful Windows CI and automated tests; Phase 17/18 report 236 passing tests on their recorded source SHA.
- v1.0.3-simulation was published from a validated release candidate and is simulation-only.
- v1.1.0-preview.1 was published from the visual-selector feature branch with 242 passing tests on SHA `1dc06f385637e1812e50f48d0fb63cb307b57991`.
- CI success is not a substitute for manual interactive Windows testing or physical machine commissioning.
- PR #23 (v1.1 selector) is open and unmerged. Do not merge to main without explicit user approval.

## 4. Important gaps against Mach3-class functionality

| Area | Current JANDALI status | Required work |
|---|---|---|
| Full G-code interpreter | Common ISO preview parser + constrained generated-code validator | One authoritative modal interpreter shared by import, preview, simulation and future execution; explicit dialect/version profiles |
| Coordinate offsets | G54–G59 data/conversion exists in core; external preview warns and does not apply offsets | Correct G54–G59, G52/G92, machine/work coordinate display, persistence and validation |
| Tool management | Tool geometry records; M6/T are manual metadata | Tool table, tool number/length/diameter data, touch-off workflow and safe manual tool-change state machine |
| Compensation | External G43/G49 metadata only; cutter compensation unsupported | G43/G49 and G40/G41/G42 semantics with validated geometry and postprocessor tests |
| Program execution | Simulation playback only | Deterministic execution state machine: single block, optional stop, block delete, rewind, line restart with modal-state reconstruction and safe preflight |
| MDI / macros | Not a complete machine MDI or macro runtime | Sandboxed MDI interpreter and versioned macro API; no arbitrary script access to hardware |
| Motion planner | Offline generated path/frame simulation | Look-ahead planner, acceleration/velocity limits, corner blending, feed override and deterministic trajectory validation |
| Rotary A axis | Indexed A metadata/angle only; continuous rotary kinematics absent | Explicit rotary geometry, axis configuration, units, limits, wrapping policy and verified 4-axis postprocessor/kinematics |
| Jog / MPG | Simulated Jog UI | Controller-neutral jog state machine, incremental/continuous modes, deadman handling and MPG scaling after hardware proof |
| Homing / limits | Calibration and safety policy models; no physical operation | Homing state machine, switch debounce/fault handling, soft-limit enforcement tied to trusted machine position |
| Spindle / coolant / I/O | Simulation controls only | Isolated I/O abstraction, spindle feedback/speed calibration, M3/M4/M5, M7/M8/M9, relay mapping and fault response |
| Probe / encoder | Not implemented as verified physical subsystem | Probe cycles, tool setter, encoder feedback and input diagnostics with exact hardware contracts |
| Collision / stock removal | Conservative sampled swept-envelope checks | Higher-confidence geometry, stock-removal simulation, fixtures/clamps and explicit limitations; never label a preview as certified safety |
| Hardware plugins | No vendor plugin integrations | Vendor SDK/plugin contracts, signed/versioned adapters, exact board/firmware identity and isolated fault handling |

## 5. Release and repository reconciliation findings

The checked-in `PROJECT-ROADMAP.md` on the v1.1 feature branch still contains an older handover checkpoint describing Phase 18 as current and referring to earlier 166-test verification. That conflicts with the later Phase 18 release records and the v1.1 preview record (242 tests). The roadmap must be reconciled to the actual tags, release assets, branch heads and CI runs before it is treated as the single source of truth.

The v1.1 preview branch is based on the v1.0.3 release candidate line, not proof that its changes are merged into `main`. PR #23 remains unmerged. Keep this distinction visible.

## 6. Recommended next development sequence

### Gate 0 — Repository and desktop acceptance reconciliation
- Update the roadmap/handover with authoritative current branch, tag, PR, source SHA, CI run, release URL and test count.
- Record manual Windows test results separately from CI.
- Review PR #23 and v1.0.1–v1.0.3 UI work without merging anything automatically.

### Phase 19 — Unified G-code interpreter and coordinate semantics
- Define a versioned supported dialect and modal-state model.
- Add conformance tests for units, planes, absolute/incremental modes, arc-center modes, feed modes, work offsets, tool-length/diameter compensation, canned cycles and program end/stop behavior.
- Apply offsets consistently in preview and simulation.
- Reject unsupported or ambiguous commands with exact line/column diagnostics; never silently ignore them.

### Phase 20 — Program execution and recovery simulation
- Implement single-block, optional stop, block delete, feed hold, stop, rewind and safe restart.
- Reconstruct modal state at restart line and require a preflight checklist.
- Keep all execution offline until independent hardware/safety gates are approved.

### Phase 21 — Motion planner and true 4-axis model
- Implement look-ahead, acceleration/deceleration, corner blending, feed override and deterministic trajectory tests.
- Specify continuous A-axis kinematics, rotary units, radius/diameter conventions, wrap limits and synchronization.
- Do not claim 4-axis machining until the same validated semantics are supported end-to-end.

### Phase 22 — Machine configuration and I/O abstraction
- Versioned machine profiles, axis tuning, homing/limit configuration, input/output map, spindle/coolant/probe/encoder abstractions.
- Vendor controller plugins only from documented SDKs and exact hardware revisions.
- Board auto-detection remains advisory until identity is proven by vendor protocol/firmware handshake.

### Phase 23 — Safety validation and staged commissioning
- Independent hardwired E-STOP and drive energy-removal/STO, limit and home circuits, fault latching, safe reset and operator enable.
- Electrical review, bench tests, controlled machine commissioning and documented sign-off by qualified personnel.
- Physical output remains disabled until each prerequisite is independently verified and explicitly approved.

## 7. Non-negotiable engineering rules
- Simulation, CI, desktop-tested and hardware-tested are separate evidence levels.
- No claims of physical support from a profile card, VID/PID, successful build or loopback test.
- No guessed pins, voltage levels, firmware capabilities or axis counts.
- No direct hardware output from UI code; all future motion must pass a single fail-closed safety and controller boundary.
- Preserve main, user data and machine profiles. No merge or destructive configuration change without explicit approval.
- Arabic/English only.
