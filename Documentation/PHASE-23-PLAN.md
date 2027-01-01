# Phase 23 — MDI, Manual Jog & MPG

**Status:** Core implementation and bilingual operator UI for MDI, incremental/continuous Jog and simulated MPG are implemented. Exact-head Windows CI passed 353/353. Manual Windows acceptance and user approval remain pending.  
**Branch:** `phase-23-mdi-jog-mpg`  
**Base:** Phase 22 feature head `62e2d3c3c6f662ceb78ea497112e2ae4f5deb6df` on `phase-22-machine-config-io`.  
**Integration target:** `docs/mach3-architecture-gap-review` after Phase 22 review/approval.  
**Protected branch:** `main` must remain unchanged.  
**Language scope:** Arabic RTL and English LTR only.

## 1. Objective

Add operator-facing Manual Data Input (MDI), controlled manual axis jogging, and a simulated Manual Pulse Generator (MPG) handwheel. These functions must use the existing unified G-code interpreter, motion planner, program-execution state model, and Phase 22 machine-simulation interlocks rather than creating parallel motion semantics.

This phase remains **simulation-only**. It must not open a controller connection or emit physical pulses.

## 2. Mandatory baseline audit (23.0)

Before implementation:
- Inspect Phase 19 interpreter APIs and the supported command subset.
- Inspect Phase 20 execution states and Cycle Start / Feed Hold / STOP / Reset semantics.
- Inspect Phase 21 planner units, axis limits, rotary-radius requirements, and sample generation.
- Inspect Phase 22 MachineSimulationCoordinator, virtual limits, homing state, machine configuration, and latched interlocks.
- Identify existing UI layout and localization patterns.
- Record actual API names and integration points in the phase report; do not assume signatures from this plan.

## 3. Work packages

### 23.1 — MDI command pipeline
- Add an MDI input and command history with explicit operator submit.
- Validate a command through the authoritative unified interpreter and current machine/work/tool configuration.
- Reject malformed, unsupported, multi-block, or unsafe commands with source diagnostics before any simulated movement.
- Define a conservative initial MDI allowlist. Motion commands may be simulated only through the same planner/execution pipeline used by imported G-code.
- Reject program-control and machine-output commands in MDI unless a fully specified simulation-only behavior is explicitly implemented and tested. M3/M4/M5 and M7/M8/M9 may update virtual models only; no physical outputs.
- No implicit tool changes, probing, homing, or machine-coordinate bypass.
- Preserve modal state deliberately; document whether each MDI command shares the active interpreter context or uses a cloned/transactional context. Failed validation must not partially mutate live modal state.
- Add clear units, active WCS, and coordinate feedback.

### 23.2 — Manual Jog engine
- Provide explicit X/Y/Z/A axis selection and positive/negative direction.
- Support configured incremental jog distances and controlled continuous-jog press/release.
- Use Phase 21 axis velocity/acceleration/jerk constraints and Phase 22 machine configuration and interlocks.
- Enforce enabled-axis rules, travel bounds, virtual limit states, homing requirements where configured, and the explicit rotary radius rule for coordinated XYZ+A motion.
- Reject non-finite values, zero/negative configuration, invalid axis/mode combinations, and out-of-range targets.
- Jog must be mutually exclusive with MDI execution, program execution, and homing. No hidden priority or silent takeover.
- Releasing the continuous-jog control must request a controlled stop; loss of UI focus/window deactivation must also release the simulated jog request.
- STOP must terminate the active simulated action immediately and remain distinct from Feed Hold and Reset.

### 23.3 — Simulated MPG handwheel
- Add an MPG simulation model with explicit axis selector and increment selector.
- Convert detent/tick input to deterministic incremental targets; linear axes use configured machine units and A uses degrees.
- Support a documented set of increments, with invalid/unsupported values rejected.
- Bound tick accumulation and reject overflow or non-finite calculations.
- Apply the same axis enablement, soft travel bounds, limit interlocks, homing policy, and planner constraints as manual jog.
- Add an explicit enable/deadman state; disable, focus loss, mode switch, or interlock must stop accepting ticks.
- Clearly label the control **SIMULATED MPG**. No real encoder, USB, serial, GPIO, or hardware handwheel input.

### 23.4 — Motion ownership and safety arbitration
- Implement one explicit motion-owner state (Idle, Program, MDI, Jog, MPG, Homing, Faulted or equivalent after baseline audit).
- Only one motion source may own the simulated motion pipeline at a time.
- Reject conflicting requests deterministically; do not queue hidden movement.
- Phase 22 latched faults block all MDI/Jog/MPG requests until the documented Reset preconditions are met.
- STOP is immediate, non-resumable termination of the active simulated action; Feed Hold remains a controlled program pause; Reset clears eligible software state only and never bypasses active limits.
- Physical E-STOP remains an independent hardware circuit and is not represented as satisfied by this software phase.

### 23.5 — Bilingual operator UI
- Add MDI, Manual Jog, and MPG controls consistent with existing WPF layout.
- Arabic RTL and English LTR only.
- Show selected axis, direction, increment, owner/mode, current coordinates, and interlock/limit status.
- Disable or visibly reject unavailable controls while program execution, homing, or a latched fault owns/blocks motion.
- Keep STOP clearly visible and separate from Feed Hold and Reset.
- Keyboard shortcuts, if added, must not trigger motion while text input has focus and must be released safely on focus loss.

### 23.6 — Persistence and diagnostics
- Persist only operator preferences that are safe and meaningful (for example selected jog increment and MPG increment), using existing validated SettingsStore patterns.
- Do not persist a live motion request, active owner, pending ticks, or an assumed machine position as resumable motion.
- Log simulation-only command/jog/MPG transitions with timestamps and explicit source labels.
- Do not store sensitive or unnecessary command content in diagnostics.

### 23.7 — Tests, documentation, and Windows CI
- Positive and negative tests for MDI validation, modal transaction behavior, command history, and planner routing.
- Jog tests for axis enablement, bounds, velocity constraints, release/deactivation, interlocks, homing, and mutual exclusion.
- MPG tests for tick conversion, increment selection, overflow, deadman/focus loss, axis constraints, and mutual exclusion.
- Arbitration tests covering Program/MDI/Jog/MPG/Homing conflicts.
- Regression tests proving STOP differs from Feed Hold and Reset and cannot clear an active limit fault.
- Safety-surface tests proving no physical transport, native driver, pulse, relay, PWM, VFD, spindle, coolant, or GPIO output was introduced.
- Update operator guide, safety guide, phase report, and project roadmap.
- Windows CI: restore, Release build with warnings as errors, complete test suite, self-contained win-x64 publish, Settings.json validation, portable ZIP, SHA-256 manifest, and artifact upload.
- Record exact tested head SHA, run URL, test count, warnings/errors, artifact ID and digest.

## 4. Acceptance gates

Phase 23 is complete only when:
1. MDI, Jog, and MPG all route through the shared planner and Phase 22 interlock coordinator.
2. Exactly one motion owner is possible at a time.
3. All invalid, conflicting, or unsafe requests fail closed with actionable operator feedback.
4. STOP remains immediate and distinct from Feed Hold and Reset.
5. Tests cover both normal operation and negative safety cases.
6. Exact-head Windows CI passes with zero warnings and errors.
7. Documentation matches the actual implementation.
8. Manual Windows visual/runtime acceptance is recorded separately from CI.

## 5. Explicit exclusions

- No physical controller communication, USB/COM/Serial/LPT/GPIO, vendor SDK, native driver, encoder input, step/direction pulses, relays, PWM, VFD, spindle/coolant hardware output, or physical motion.
- No claim of physical MPG compatibility, machine commissioning, safety certification, or Mach3 equivalence.
- No automatic homing or movement at application startup.
- No unverified board mapping or inferred A-axis capability.
- No merge into `main`; no release until separately reviewed and approved.

## 6. Delivery sequence

1. Complete baseline audit and record concrete integration points.
2. Implement core motion ownership/arbitration and tests first.
3. Implement MDI, then Jog, then simulated MPG on the shared pipeline.
4. Integrate UI and safe preferences.
5. Run full Windows CI, fix failures on this branch, and update reports.
6. Submit a reviewable PR to the development integration branch. Do not merge without explicit user approval.


## Implementation progress — 2027-01-01

### Completed first implementation slice
- Added `Core/Machine/MotionOwnershipArbiter.cs`: thread-safe exclusive owner model for Program, MDI, Jog, MPG and Homing, with fail-closed fault latch, explicit safe-reset gate, no implicit queueing or owner transfer.
- Integrated ownership into `MachineSimulationCoordinator`: Program owns the pipeline across Feed Hold/Held/Resume; STOP releases the active owner; Homing claims the same owner; manual MDI/Jog/MPG claims are exposed through a narrow simulation-only API; latched limit/homing faults block new claims until explicit safe Reset.
- Added unit and coordinator integration tests, including concurrent acquisition with exactly one winner, owner release, conflict rejection, fault latch/reset, program hold/resume/stop and homing exclusion.
- Added `.github/workflows/phase-23-windows-ci.yml` for exact-branch Windows Release build, full test suite, self-contained publish, Settings.json safety validation and artifact packaging.

### Verified Phase 21 planner API
The actual source is `Core/Cam/MotionPlanner.cs`. Verified entry points:
- `MotionPlanner.Plan(ExternalGCodeProgram?, MotionPlannerOptions?)`
- `MotionPlanner.Plan(UnifiedGCodeResult, MotionPlannerOptions?)`
- `MotionPlanner.CreateFeedHoldDeceleration(...)`

Manual motion work must create a canonical, validated `ExternalGCodeProgram` and use the planner with explicit axis limits. It must not bypass planner validation or fabricate missing machine limits.

### Verification status
- Windows CI run #1 is running against the exact branch head that added the workflow; final outcome is not yet available.
- No manual Windows visual/runtime test is claimed.
- No physical controller or machine test is claimed.


## Execution result — 2027-01-01

| Work package | Result |
|---|---|
| 23.0 Baseline audit | Complete; source APIs verified |
| 23.1 Transactional MDI | Implemented; conservative one-block allowlist and persistent modal session |
| 23.2 Incremental / continuous Jog | Implemented; planner-generated segments, release-at-rest boundary, travel/interlock gates |
| 23.3 Simulated MPG | Implemented; bounded detents, validated increments, Deadman and focus-loss stop |
| 23.4 Motion ownership | Implemented; Program / MDI / Jog / MPG / Homing exclusive ownership |
| 23.5 Operator UI | Implemented; Arabic RTL / English LTR MDI and MPG panel, hold-to-Jog mode |
| 23.6 Preferences | Implemented; MPG and continuous-Jog preferences persisted through validated SettingsStore; Deadman not persisted |
| 23.7 Tests and documentation | Implemented |
| 23.8 Windows CI | Passed on exact head `a55f3d318441b75ec02d8e045e41636d83dc6669`, Run #101, 353/353 |

### Verified artifact
- Run: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53207080874
- Artifact ID: `18429135348`
- Size: 144,543,271 bytes
- Digest: `sha256:ac1084474f87b553d8478785d4f9a0000e74d160fc9457cd951aeea7f7fbd046`

### Acceptance gates not yet passed
- User's manual Windows visual/runtime acceptance is outstanding.
- PR #30 is open and unmerged; no merge/release approval is implied.
- No physical controller or CNC machine has been connected or tested. No physical E-STOP certification is claimed.


## Final UI safety review and exact-head verification — 2027-01-01

The final operator-interface review corrected hold-to-Jog handling for every X/Y/Z/A direction. Each direction now has press, release and lost-capture handling; the button captures the mouse during a hold so release outside the button is observed. A failed mouse capture does not start motion. Focus loss and manual STOP clear the MPG Deadman state, and manual stop paths refresh the machine-state model and DRO.

Final exact source head: `f268cfd5d7864f711f69ea34242694186f81976c`.

- Windows CI Run #119: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53210656522
- **353 passed, 0 failed, 0 skipped; 0 warnings; 0 errors.**
- Publish, settings safety validation, portable ZIP, SHA-256 and artifact upload succeeded.
- Artifact ID `18430610550`; size `144543906` bytes; digest `sha256:c2b70bd4aaf4a752db409c0f6fba71bbee90a4bc558a17847e34f4075a56227b`.
- Manual Windows visual/runtime acceptance remains outstanding; no physical CNC test or safety certification is claimed.
