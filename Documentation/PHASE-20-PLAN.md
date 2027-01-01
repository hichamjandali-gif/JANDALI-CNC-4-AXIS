# Phase 20 — Program Execution: Implementation Plan

**Status:** Merged into `docs/mach3-architecture-gap-review` by PR #27; automated Windows CI passed 277/277; manual desktop acceptance and formal user phase closure remain pending.
**Branch:** `phase-20-program-execution`
**Starting point:** Phase 19 branch head `af81bffb1d87a783e28996d7995b6a2afb7ed7ad`.
**Execution boundary:** simulation-only. This phase must not introduce controller transport, serial/USB/LPT writes, step pulses, spindle/coolant outputs, or physical movement.

## 1. Goals

Implement a deterministic program-execution state machine over the canonical blocks and motion segments emitted by the Phase 19 unified G-code interpreter:

- Cycle Start
- Feed Hold / Resume
- Stop
- Single Block
- Optional Stop (M1)
- Active G-code source-line indicator

Keep the interpreter pure: program execution consumes its output and does not create a second G-code parser.

## 2. Proposed architecture

### 2.1 Core execution model

Add a controller-neutral, simulation-only execution engine with explicit states:

- Idle — no active run.
- Running — advancing the current program.
- HoldPending — a feed hold was requested and is being applied at a deterministic simulation boundary.
- Held — execution is paused with the current source block, segment progress, modal snapshot and simulated position preserved.
- Stopping — controlled stop requested; simulation advances to a defined safe stop boundary.
- Stopped — run ended by operator Stop; restart requires a new Cycle Start from the documented restart point (no implicit resume).
- Completed — all executable blocks completed.
- Faulted — invalid execution request or inconsistent program state; restart requires reset/reload.

State transitions must be explicit and tested. Invalid transitions are rejected without advancing position or block index.

### 2.2 Cycle Start

- Accept only a successfully interpreted, non-empty program.
- Start from the defined initial program position, or continue from Held only through the dedicated Resume action.
- Initialize the execution cursor from canonical interpreter output and preserve modal snapshots.
- Repeated Cycle Start while Running must not duplicate or restart the job.

### 2.3 Feed Hold and Resume

- Feed Hold requests a deterministic hold at the next simulation update boundary; it must not discard the current segment or modal state.
- Held state preserves source line, current segment, interpolation fraction, position, feed and modal snapshot.
- Resume continues from the exact saved simulation cursor without replaying completed blocks.
- Repeated hold/resume requests and invalid states receive deterministic results.
- No real-time or physical deceleration claim is made; this is a software simulation behavior only.

### 2.4 Stop

- Stop cancels the active simulation run and moves to Stopped through a defined transition.
- Stop must be distinct from Feed Hold: it is not resumable as if it were a pause.
- Reset/reload behavior and restart semantics must be explicit and covered by tests.
- This is not a hardware E-STOP and must not be presented as one.

### 2.5 Single Block

- When enabled, execute exactly one source G-code block per Cycle Start/Step action, then enter Held.
- Modal-only and non-motion blocks must still count as source blocks and update modal state in order.
- A block expanding into multiple canonical segments (for example a canned cycle) must complete its defined expansion before pausing at the next source-block boundary.
- Preserve exact source line mapping for every expanded segment.

### 2.6 Optional Stop M1

- Add a persisted or explicit run option, default OFF, named Optional Stop.
- When enabled, M1 requests a pause at its source-block boundary; when disabled, M1 is treated as a non-stopping optional program marker.
- M00 remains a mandatory program stop only if Phase 19 interpreter semantics expose it as a supported block; otherwise report it as unsupported and do not silently treat it as M1.
- M1 behavior must be tested both enabled and disabled, including interaction with Single Block and Feed Hold.

### 2.7 Active source-line indicator

- Extend canonical program data with stable source block/line identifiers if not already present.
- Map each simulated segment back to its originating source line, including arc tessellation and expanded drilling-cycle segments.
- UI highlights the active source line, scrolls it into view without changing the layout, and retains a distinct completed/current/upcoming visual state.
- Diagnostics and unsupported-block errors continue to use original source line numbers.
- No line number may be guessed from segment index.

## 3. UI work

- Add dedicated Cycle Start, Feed Hold/Resume, Stop and Single Block controls in the existing machine-control workspace.
- Add an Optional Stop M1 toggle with clear enabled/disabled state.
- Add an obvious active-line highlight in the G-code list.
- Keep the existing 3-axis/4-axis mode and Arabic RTL / English LTR behavior.
- Keep controls responsive at the supported laptop layout; do not reintroduce outer scrolling or layout shifting.
- Keep simulation status visually distinct from physical controller readiness.

## 4. Test plan

### Core state-machine tests
- Valid and invalid transitions for every execution state.
- Cycle Start on valid, empty, invalid and already-running programs.
- Feed Hold during rapid, feed, arc and canned-cycle expansion.
- Resume preserves exact cursor, interpolation progress, modal state and position.
- Stop cannot be resumed as Feed Hold; reset/reload permits a documented new start.
- Completion and repeated command idempotency.

### Single Block / M1 tests
- One source block per step, including modal-only blocks.
- Multi-segment arc and drilling-cycle expansion pauses only after the source block is complete.
- M1 disabled continues; M1 enabled enters Held at the correct source boundary.
- Interactions between M1, Single Block, Feed Hold and Stop.

### Source-line mapping tests
- One-to-one mapping for linear blocks.
- Many-segment mapping for arcs and canned cycles.
- Active, completed and upcoming line selection.
- Diagnostics preserve original line numbers, including blank/comment lines.

### UI contract and regression tests
- Required control names and command bindings.
- Active-line highlighting is bound to the execution cursor.
- Arabic RTL and English LTR layout contracts.
- Existing viewport, DRO, 3/4-axis and G-code list layout regressions.

## 5. CI and acceptance gates

- Windows restore, Release build, full test suite, self-contained win-x64 publish and JSON validation.
- CI must pass on the exact latest Phase 20 head with zero warnings and errors.
- Report exact run URL, head SHA, test count, artifact and limitations.
- Manual Windows desktop acceptance remains separate from CI.
- No physical controller, serial/USB/LPT transport, step pulses, spindle/coolant outputs or physical motion.

## 6. Explicit non-goals

- Hardware Cycle Start, hardware Feed Hold, physical Stop or E-STOP.
- Real-time motion planning, jerk-limited deceleration or certified stop-distance behavior.
- Controller streaming, buffer management, reconnect/resume, homing or machine-state synchronization.
- Automatic tool changes or spindle/coolant actuation.
- Any claim of Mach3 parity or physical-machine safety certification.

## 7. Proposed delivery sequence

1. Audit Phase 19 canonical program/block data and source-line metadata.
2. Implement and unit-test the Core execution state machine.
3. Add deterministic simulation cursor/interpolation and pause/resume/stop semantics.
4. Implement Single Block and Optional Stop M1 behavior.
5. Add source-line mapping and active-line selection model.
6. Integrate UI controls and active-line highlighting in Arabic/English.
7. Add regression tests, Windows CI, report and roadmap updates.
8. Present the exact tested result for user review before closure or any release.

**No Phase 20 implementation code is authorized by this plan document.**


## Implementation checkpoint — 2026-12-31

The first implementation slice is now present on `phase-20-program-execution`:

- Added `Core/Cam/ProgramExecutionEngine.cs`, a deterministic simulation-only state machine consuming canonical Phase 19 moves.
- Added explicit Idle, Running, HoldPending, Held, Stopping, Stopped, Completed and Faulted states.
- Implemented Cycle Start, deterministic Feed Hold boundary, exact-cursor Resume, Stop and Reset.
- Added source-line-aware segment progression and Single Block pausing after a complete source motion block, including multi-segment arcs.
- Extended `ExternalGCodeLine` with interpreted M0/M1 semantic metadata. M0 always pauses; M1 pauses only when Optional Stop is enabled (default OFF).
- Added initial Core tests and a dedicated Windows CI workflow.
- Added UI controls and wired the external-program playback path to the execution engine.

**Remaining acceptance work:** inspect Windows CI results on the exact latest head, correct any failures, complete manual desktop validation, and review the PR. Core now exposes executable source-block metadata and Single Block advances modal-only blocks individually; the UI now selects the active source line from the execution snapshot, including M0/M1 boundaries. No release or merge is authorized by this checkpoint.


## Final automated CI checkpoint — 2026-12-31

- Windows CI Run #49: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53036097281
- Exact tested head: `cf7368d8bf1ba4afccc706df1976d0cb5db4fab0`
- 277 passed, 0 failed, 0 skipped; 0 warnings and 0 errors.
- Self-contained Windows x64 publish, JSON validation and CI artifact upload passed.
- Report: [PHASE-20-REPORT.md](PHASE-20-REPORT.md)
- Manual Windows desktop acceptance and user phase closure remain pending. PR #27 remains draft/unmerged; main is unchanged.
