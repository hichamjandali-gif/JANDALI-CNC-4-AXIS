# Phase 23 — Baseline Audit & Implementation Log

**Branch:** `phase-23-mdi-jog-mpg`  
**Plan:** [PHASE-23-PLAN.md](PHASE-23-PLAN.md)  
**Baseline:** Phase 22 feature head `62e2d3c3c6f662ceb78ea497112e2ae4f5deb6df`  
**Current status:** Core implementation and operator UI for transactional MDI, incremental/continuous Jog, and simulated MPG are implemented. Exact-head Windows CI passed 353/353. Manual Windows acceptance remains outstanding. Simulation only; no physical I/O added.

## 23.0 — Verified baseline findings

### Program execution
Inspected `Core/Cam/ProgramExecutionEngine.cs`.
- Public state model: Idle, Running, HoldPending, Held, Stopping, Stopped, Completed, Faulted.
- Public command surface includes Load, CycleStart, FeedHold, Resume, Stop, Reset and deterministic Advance.
- STOP is immediate and non-resumable in this simulation engine; it is not Feed Hold or Reset.
- The engine is program-oriented and accepts an `ExternalGCodeProgram`; it does not expose a manual-motion ownership API.

### Unified interpreter
Inspected `Core/Cam/UnifiedGCodeInterpreter.cs`.
- Entry point: `UnifiedGCodeInterpreter.Interpret(string? code, string sourceName = "External program", UnifiedGCodeOptions? options = null)`.
- Returns `UnifiedGCodeResult` with parsed `ExternalGCodeProgram`, modal snapshots, final machine position and final work position.
- Interpreter state is initialized locally inside each Interpret call. It does not expose a public incremental block/session API or accept a prior modal snapshot as an input.
- Therefore MDI must not pretend that repeated independent Interpret calls automatically preserve modal state. A transactional modal-session design or a carefully tested single-block adapter is required before claiming Mach3-like persistent MDI behavior.
- Program moves are documented as machine-space millimetres. A coordinates are preserved by the interpreter where supported.

### Phase 22 machine coordinator
Inspected `Core/Machine/MachineSimulationCoordinator.cs`.
- Constructor binds a validated MachineConfiguration, VirtualIoRegistry and ProgramExecutionEngine.
- Existing motion-facing surface includes MotionPermitted, RefreshSafety, CycleStart, Resume, AdvanceExecution, FeedHold, Stop and Reset.
- It currently gates program execution and simulated homing/limits; it does not yet expose a general manual-motion request, MDI execution, MPG tick, or exclusive motion-owner abstraction.
- Virtual limit faults latch; Reset refuses while any virtual minimum/maximum/contradictory limit remains active.
- Homing is input-driven and simulation-only.
- M3/M4/M5 and M7/M8/M9 are routed to virtual spindle/coolant models only.

### Phase 21 planning contract
Inspected `Documentation/PHASE-21-REPORT.md`.
- Linear planning uses millimetres; A-only motion uses degrees and angular velocity/acceleration/jerk units.
- Simultaneous XYZ+A requires an explicit positive rotary radius.
- Planner limits, sample bounds, junction policy and controlled Feed Hold deceleration are documented.
- Phase 21's external G-code playback is planner-integrated; generated CAM playback and full rotary stock-surface kinematics remain limitations.
- Verified source: `Core/Cam/MotionPlanner.cs`.
- Verified APIs: `MotionPlanner.Plan(ExternalGCodeProgram?, MotionPlannerOptions?)`, `MotionPlanner.Plan(UnifiedGCodeResult, MotionPlannerOptions?)`, and `MotionPlanner.CreateFeedHoldDeceleration(...)`.
- Manual actions must be represented as canonical `ExternalGCodeProgram` moves and passed through explicit planner limits; no defaults or axis limits may be invented.

## Engineering consequences

1. Build a single simulation motion-owner/arbitration service before adding UI commands. Program, MDI, Jog, MPG and Homing cannot independently mutate motion state.
2. Extend the Phase 22 coordinator through a narrow simulation-only contract; do not bypass its virtual limits or fault latch.
3. MDI needs a tested modal transaction/session strategy because the current interpreter is a whole-program static call with locally initialized modal state.
4. Manual and MPG moves must be converted into canonical planner inputs using verified Phase 21 APIs. If an API cannot be verified, stop and adapt the design rather than inventing a signature.
5. The existing program executor's STOP semantics must be preserved; new manual actions need an equally explicit immediate STOP path and no resume after STOP.
6. No physical transport, pulse, GPIO, USB/Serial/LPT, vendor SDK, encoder hardware, relay, PWM, VFD, spindle/coolant hardware output, or physical movement is permitted in this phase.

## Verification

This commit records a source audit only. No test count or CI success is claimed for Phase 23 yet. Phase 22's previously reported CI result does not validate Phase 23 changes.


## 23.4 — Shared motion ownership first slice

Implemented on the Phase 23 branch:
- Added `MotionOwnershipArbiter`, a thread-safe exclusive owner for Program, MDI, Jog, MPG and Homing.
- Acquisition is deterministic: the first valid owner succeeds; conflicting owners are rejected as Busy. There is no queue or silent takeover.
- Release requires the exact current owner.
- Fault state is latched and blocks all future claims. Only an explicit reset with interlocks confirmed clear can release the fault.
- Integrated Program execution with ownership: Cycle Start claims Program; Feed Hold/Held retains Program ownership; Resume requires Program ownership; STOP releases active ownership; terminal execution releases Program ownership.
- Integrated Homing ownership: active homing excludes all manual owners; successful completion releases ownership; abort/failure latches the fault.
- Exposed simulation-only acquire/release methods for MDI, Jog and MPG through `MachineSimulationCoordinator`. These are arbitration contracts only; they do not yet execute manual motion.

### Tests added
- `Tests/MotionOwnershipArbiterTests.cs`: valid/invalid owners, conflict rejection, exact-owner release, stop, fault reset, and concurrent acquisition.
- `Tests/MachineMotionOwnershipIntegrationTests.cs`: program ownership across Feed Hold/Resume/STOP, manual owner mutual exclusion, limit fault blocking and homing exclusion.

### CI
- Added `.github/workflows/phase-23-windows-ci.yml`.
- First exact-branch run: [Run #1](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53192612719).
- At the time this report update was written, the run was still in progress; no test count or pass claim is made.

## Remaining Phase 23 work
1. Add transactional MDI session semantics. Independent interpreter calls currently reset modal state; this must be solved rather than hidden.
2. Build a shared manual-motion request engine that constructs canonical moves and routes them through Phase 21 planner options and Phase 22 interlocks.
3. Add incremental/continuous Jog, safe release/deactivation and soft-limit enforcement.
4. Add simulated MPG with bounded detents, increments and deadman/focus-loss behavior.
5. Add bilingual Arabic RTL / English LTR operator UI and safe preference persistence.
6. Run exact-head Windows CI and update this report with actual results.
7. Manual Windows acceptance remains a separate later gate.


---

## Implementation completion update — 2027-01-01

### 23.1 — Transactional MDI session

Implemented `Core/Machine/MdiSession.cs` and extended the authoritative interpreter with explicit initial context:
- The interpreter can now receive the previous modal snapshot, current machine position and current work position. This avoids resetting G-code modal state for each MDI command.
- Modal-only blocks are accepted only when the caller explicitly enables `AllowModalOnlyProgram`; ordinary external G-code files retain the previous requirement for actual motion.
- MDI accepts exactly one block (maximum 256 characters) and a conservative allowlist: G0/G1 motion; G17/G18/G19; G20/G21; G54–G59; G61/G64; G90/G91; G90.1/G91.1; and X/Y/Z/A/F words.
- M-codes, spindle/coolant commands, tool changes, arcs, canned cycles, G92, G53, probing and unapproved words are rejected before state mutation.
- Interpretation is transactional. The new modal state commits only after successful interpretation and, for motion, successful planner validation and exclusive MDI ownership acquisition.
- MDI motion uses the same Phase 21 MotionPlanner, Phase 22 machine travel/interlock checks and Phase 23 motion-owner arbitration as Jog.
- STOP is immediate and non-resumable. After STOP or an interlock termination, the MDI work coordinate is reconciled from the actual simulated stop position before another relative command is accepted.
- Configured work offsets, including non-zero G54, are accounted for when initializing and synchronizing the MDI work position.

### 23.2 — Manual Jog

- Incremental Jog now creates a canonical G1 move and routes it through MotionPlanner and machine safety checks; it no longer directly changes the DRO position.
- Hold-to-Jog uses short, planner-generated 0.1-unit segments (mm for X/Y/Z, degrees for A). Each segment reaches its planned rest boundary. Releasing the control requests stop at the next boundary; focus loss stops the active manual action.
- Axis enablement, machine travel bounds, planner soft limits and motion ownership are checked before each segment. Reaching a configured travel boundary stops further segment generation.
- The UI displays the planner-updated simulated coordinates and synchronizes the machine-state model.

### 23.3 — Simulated MPG

- Added bounded detent requests for X/Y/Z/A with explicit increment validation and a required Deadman-enabled request.
- Detents are limited to 1–1000 per command. Linear increments: 0.001/0.01/0.1/1/10 mm; rotary increments: 0.001/0.01/0.1/1/10 degrees.
- Disabling Deadman or losing application focus terminates the current simulated manual action.
- The UI clearly labels MPG as virtual; there is no encoder hardware or hardware input.

### 23.4–23.6 — Ownership, UI and preferences

- `MotionOwnershipArbiter` provides exclusive Program/MDI/Jog/MPG/Homing ownership, rejects conflicting requests, and uses a latched fail-closed fault/reset path.
- Program ownership remains through Feed Hold/Held/Resume; STOP releases Program ownership and remains distinct from Feed Hold and Reset.
- Added the MDI / Manual tab, one-block command input, command history, MDI STOP, modal-state readout, simulated MPG controls, Deadman checkbox, and hold-to-Jog selection.
- Arabic RTL and English LTR labels are provided; no German UI was added.
- Persisted MPG axis, linear/rotary increment, detent count and continuous-Jog preference through the existing validated atomic SettingsStore/backup mechanism. Deadman is intentionally never persisted and defaults unchecked.
- Added settings validation for MPG preferences. Invalid axis/increment/detent settings fail settings validation.

### Tests and exact-head Windows CI

- Added `Tests/MdiSessionTests.cs`: modal persistence, absolute/relative motion, configured G54 offsets, transactional rejection, planner failure, motion-owner conflict and STOP coordinate reconciliation.
- Expanded `Tests/ManualMotionEngineTests.cs`: planner-routed incremental Jog, continuous Jog release/travel-boundary behavior, MPG detents/deadman, A-axis gating, focus-loss stop and interlock response.
- Expanded `Tests/MachineConfigurationSettingsTests.cs`: MPG preference validation and safe round-trip persistence.
- Dedicated workflow: `.github/workflows/phase-23-windows-ci.yml`.
- Exact source head tested: `a55f3d318441b75ec02d8e045e41636d83dc6669`.
- CI Run #101: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53207080874
- Results: **353 passed, 0 failed, 0 skipped; 0 build warnings; 0 build errors.**
- Self-contained Windows x64 publish, Settings.json safety validation, portable ZIP packaging, SHA-256 generation and artifact upload all succeeded.
- Artifact ID: `18429135348`; size: `144,543,271` bytes; uploaded artifact digest: `sha256:ac1084474f87b553d8478785d4f9a0000e74d160fc9457cd951aeea7f7fbd046`; expires 2027-01-31.
- Artifact URL: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53207080874/artifacts/18429135348

### Remaining acceptance gates and safety boundary

- Manual Windows visual/runtime acceptance by the user remains outstanding. The GitHub Windows runner build and tests do not replace testing the actual application on the user's Windows computer.
- Phase 23 PR #30 remains open and unmerged; its base is `phase-22-machine-config-io`. No merge or release is authorized by this report.
- Protected `main` was verified at baseline `8ead156342a643c2c46b16ea6f7d390903a7b76b`; do not merge without explicit user approval.
- No physical controller, USB/COM/Serial/LPT/GPIO, vendor SDK, native driver, encoder hardware, step/direction pulses, relays, PWM, VFD, physical spindle/coolant output or physical motion was tested or enabled.
- Physical E-STOP remains an independent hardware circuit. No physical safety certification is claimed.


---

## Final operator-interface safety review — 2027-01-01

A final source review after the first successful Phase 23 CI run found two operator-interface details worth correcting before handing over the build:

1. Hold-to-Jog press/release/capture handlers are now wired to **all eight direction buttons** (X±, Y±, Z±, A±), not just the initial Y controls.
2. Hold-to-Jog explicitly captures the mouse while pressed. This ensures a release outside the button is still received and requests a stop at the next planned rest boundary. Failed capture means no motion starts.
3. Application focus loss and explicit manual STOP clear the simulated MPG Deadman permission. The permission is not persisted.
4. Manual STOP and Deadman/focus-loss paths synchronize both the machine-state model and DRO with the last simulated position. STOP status distinguishes MDI from Jog/MPG.

### Final exact-head CI after this review
- Exact branch head: `f268cfd5d7864f711f69ea34242694186f81976c`.
- Windows CI Run #119: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53210656522
- **353 passed, 0 failed, 0 skipped; 0 build warnings; 0 build errors.**
- Self-contained Windows x64 publish, Settings.json safety validation, portable ZIP packaging, SHA-256 and artifact upload all succeeded.
- Artifact ID: `18430610550`; size: `144543906` bytes; digest: `sha256:c2b70bd4aaf4a752db409c0f6fba71bbee90a4bc558a17847e34f4075a56227b`; expires 2027-01-31.
- Artifact URL: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53210656522/artifacts/18430610550

Manual Windows interaction testing remains outstanding. The automated build and tests do not prove physical mouse behavior, screen layout on the user's display, or physical CNC safety.
