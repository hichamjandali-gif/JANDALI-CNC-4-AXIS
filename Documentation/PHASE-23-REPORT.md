# Phase 23 — Baseline Audit & Implementation Log

**Branch:** `phase-23-mdi-jog-mpg`  
**Plan:** [PHASE-23-PLAN.md](PHASE-23-PLAN.md)  
**Baseline:** Phase 22 feature head `62e2d3c3c6f662ceb78ea497112e2ae4f5deb6df`  
**Current status:** 23.0 audit started; no MDI/Jog/MPG runtime implementation or physical I/O added.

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
- Exact planner source/API integration points still need to be identified from the Phase 21 source tree before implementation. No guessed API calls will be introduced.

## Engineering consequences

1. Build a single simulation motion-owner/arbitration service before adding UI commands. Program, MDI, Jog, MPG and Homing cannot independently mutate motion state.
2. Extend the Phase 22 coordinator through a narrow simulation-only contract; do not bypass its virtual limits or fault latch.
3. MDI needs a tested modal transaction/session strategy because the current interpreter is a whole-program static call with locally initialized modal state.
4. Manual and MPG moves must be converted into canonical planner inputs using verified Phase 21 APIs. If an API cannot be verified, stop and adapt the design rather than inventing a signature.
5. The existing program executor's STOP semantics must be preserved; new manual actions need an equally explicit immediate STOP path and no resume after STOP.
6. No physical transport, pulse, GPIO, USB/Serial/LPT, vendor SDK, encoder hardware, relay, PWM, VFD, spindle/coolant hardware output, or physical movement is permitted in this phase.

## Verification

This commit records a source audit only. No test count or CI success is claimed for Phase 23 yet. Phase 22's previously reported CI result does not validate Phase 23 changes.
