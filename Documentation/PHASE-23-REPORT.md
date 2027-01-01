# Phase 23 — Baseline Audit & Implementation Log

**Branch:** `phase-23-mdi-jog-mpg`  
**Plan:** [PHASE-23-PLAN.md](PHASE-23-PLAN.md)  
**Baseline:** Phase 22 feature head `62e2d3c3c6f662ceb78ea497112e2ae4f5deb6df`  
**Current status:** 23.0 audit complete; shared simulation motion ownership implemented and integrated with Phase 22 coordinator. MDI/Jog/MPG motion generation and UI are not yet implemented. No physical I/O added.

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
