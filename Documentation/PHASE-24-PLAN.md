# Phase 24 — Unified CAM Toolpath Planning & Program Execution

Status: PLAN CREATED — implementation not yet started.
Branch: `phase-24-cam-execution-pipeline`
Base: `docs/mach3-architecture-gap-review`
Base commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`
Protected branch: `main` (must remain unchanged).
Language scope: Arabic RTL and English LTR only.

## 1. Objective

Close the architectural gap identified in Phase 21: generated CAM-operation toolpaths currently have their own preview/simulation route, while the coordinated MotionPlanner and ProgramExecutionEngine pipeline is used for external G-code. Phase 24 will make generated CAM operations use one validated, planner-controlled, deterministic simulation execution path.

The target flow is:

`ProjectDocument → ToolpathGenerator → CAM execution adapter → canonical ExternalGCodeProgram → MotionPlanner → ProgramExecutionEngine → operation-aware UI/DRO/preview`

This phase is simulation-only. It does not transmit G-code or motion commands to a controller.

## 2. Baseline audit findings

Audited on the development integration base `0d934b54a81564136b8b2bcb4d60bb6050bfff44`:

- `ToolpathGenerator.Generate` emits ordered `GeneratedOperationToolpath` collections containing `ToolpathMove` records with operation IDs, move kinds, positions, feed rates and optional arc metadata.
- `ExternalGCodeMove` is the canonical motion record consumed by `MotionPlanner` and `ProgramExecutionEngine`; it carries source-line identity, move kind, start/end positions, feed and spindle metadata.
- `MotionPlanner.Plan(ExternalGCodeProgram, MotionPlannerOptions)` is the verified planner entry point.
- `ProgramExecutionEngine.Load/CycleStart/FeedHold/Resume/Stop/Reset/Advance` is a deterministic canonical-program executor.
- The current WPF main window maintains separate generated-CAM preview/playback state and external-G-code planned execution state. The CAM-generated path is not yet fully routed through the same planner/executor pipeline.
- Generated CAM moves may contain arc metadata, whereas the canonical external move model is linear-segment based. Phase 24 must explicitly and deterministically tessellate supported CAM arcs before planning, with configured chord tolerance/maximum segment safeguards; it must not discard arc geometry silently.
- Existing stock/swept-volume verification remains a separate pre-execution validation gate. Phase 24 must preserve its findings and fingerprints and must not claim collision-free motion if required inputs are absent.

## 3. Engineering work packages

### 24.0 — Baseline and contract freeze
- Record the exact project, CAM, planner, execution, verification and UI integration APIs before source changes.
- Define one immutable CAM execution request/result contract.
- Preserve the original project fingerprint, ordered toolpath fingerprint, operation IDs/names and source move indices through conversion.
- Reject stale or mismatched verification results.

### 24.1 — Canonical CAM-to-motion adapter
- Convert generated operation paths into a canonical `ExternalGCodeProgram` without emitting textual G-code and reparsing it.
- Map Rapid to rapid motion; preserve Retract, LeadIn, Cutting and LeadOut as feed motion so planner/execution semantics match the existing ToolpathSimulator contract. Use explicit finite positive rates.
- Preserve operation and move provenance in a sidecar source map; source-line numbers must be deterministic and unique.
- Normalize project linear positions, arc centers and feeds from mm/inch into planner millimeters; the explicit current machine position remains in machine millimeters. Preserve A values in degrees only when present and valid. Never infer A-axis enablement or rotary radius.
- Convert arc moves into deterministic linear chords using explicit tolerance and hard segment caps. Reject malformed radii, inconsistent start/end planes, non-finite data and segment-cap overflow.
- Validate continuity, feed semantics, coordinate finiteness, move count and safe-height transitions. Require every operation to begin and end at or above explicit Safe Z, and require the current machine position to start at or above Safe Z. No silent repair.

### 24.2 — Shared MotionPlanner integration
- Plan the canonical CAM program through the existing Phase 21 MotionPlanner.
- Require explicit X/Y/Z axis limits and A limits when A moves are present.
- Preserve configured acceleration, velocity, jerk, curve type, sample period and junction deviation.
- Reject missing limits, infeasible profiles, out-of-range positions, invalid feed rates and planner errors.
- Ensure all generated CAM operation boundaries and rapid/cutting transitions are represented in the planner input without inventing motion.

### 24.3 — Execution and operation provenance
- Load the planned canonical program into ProgramExecutionEngine.
- Map active/completed source blocks back to operation ID, operation name and original CAM move index.
- Preserve Cycle Start, Feed Hold, Resume, STOP, Reset and Single Block semantics.
- STOP remains immediate and non-resumable; Feed Hold remains a distinct controlled pause. Reset must not bypass validation.
- Ensure each source CAM move's tessellated segments remain associated with the same original move for status/highlighting.

### 24.4 — Verification gate and stale-data protection
- Require a successful ToolpathSimulator verification for the exact project/toolpath fingerprints before CAM execution can be armed.
- Any project edit, operation reorder, tool change, toolpath regeneration or simulation-option change invalidates the execution authorization.
- Preserve warnings distinctly from errors. Missing machine travel or holder data must remain visible and must never be reported as a full safety pass.
- Do not interpret software verification as physical collision certification.

### 24.5 — WPF operator integration
- Route generated CAM operations through the same planned execution path as external G-code.
- Display active operation, source move, planned position, DRO and execution state.
- Synchronize CAM operation highlighting and 3D tool marker with planner samples and ProgramExecutionEngine state.
- Keep STOP visible and distinct from Feed Hold and Reset.
- Disable conflicting manual/preview controls while program execution is active.
- Arabic RTL and English LTR only; no German localization work in this phase.

### 24.6 — Regression tests and documentation
- Test deterministic adapter output, operation mapping, arc tessellation, feed/rapid mapping, A-axis preservation, invalid data and hard caps.
- Test planner rejection for missing axis limits, soft-limit violations and infeasible motion profiles.
- Test execution lifecycle, single-block grouping, source/operation highlighting, STOP non-resumability, Feed Hold/Resume and Reset behavior.
- Test stale project/toolpath fingerprint rejection and warnings-versus-errors behavior.
- Add negative tests proving no controller transport, USB/Serial/LPT/GPIO, vendor SDK, pulses, spindle/coolant outputs or physical motion are introduced.
- Update operator, safety, Phase 24 report and project roadmap documentation.

### 24.7 — Exact-head Windows CI and review
- Restore, Release build with warnings as errors, complete test suite, self-contained Windows x64 publish, Settings.json validation, portable ZIP, SHA-256 manifest and artifact upload.
- Record exact source/workflow SHA, run URL, test counts, warnings/errors, artifact ID and digest.
- Create a reviewable PR against `docs/mach3-architecture-gap-review`; do not merge without explicit user approval.
- Keep `main` unchanged.

## 4. Acceptance criteria

1. Generated CAM operations and external G-code use the same MotionPlanner and ProgramExecutionEngine motion pipeline.
2. CAM operation/move provenance remains stable through conversion, planning and execution.
3. Invalid, stale, incomplete or unsafe input fails closed.
4. Arc tessellation is deterministic, bounded and tested.
5. Cycle Start, Feed Hold, Resume, STOP, Reset and Single Block semantics remain correct.
6. Exact-head Windows CI passes with zero compiler warnings and errors.
7. Documentation matches the implemented behavior.
8. Manual Windows acceptance is recorded separately from automated CI.

## 5. Safety and scope exclusions

- No physical controller connection or command transmission.
- No USB, COM/Serial, LPT, GPIO, native driver, vendor SDK, encoder, step/direction pulses, relay, PWM, VFD or physical spindle/coolant output.
- No physical E-STOP implementation or certification. The independent hardwired E-STOP remains mandatory for any future hardware phase.
- No automatic tool changer, probing, macros/subprogram execution, or unverified board mapping.
- No claim of physical collision safety, machine commissioning, Mach3 equivalence or real machine testing.
- Phase 22/23 PRs remain independent and untouched; this phase must not silently depend on their unmerged branches.
- No merge into `main`, no release and no hardware enablement without separate explicit approval.

## 6. Delivery sequence

1. Commit this plan before implementation.
2. Implement and test the pure Core adapter first.
3. Integrate the shared planner and execution engine.
4. Add provenance, verification fingerprint gate and UI integration.
5. Run exact-head Windows CI and resolve all failures.
6. Update report/roadmap and submit PR for review.
