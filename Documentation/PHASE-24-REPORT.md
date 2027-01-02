# Phase 24 — Unified CAM Toolpath Planning & Execution Report

**Status:** Implementation in progress; exact-head Windows CI pending. No phase closure or merge is claimed.
**Branch:** `phase-24-cam-execution-pipeline`
**Base:** `docs/mach3-architecture-gap-review`
**Initial plan commit:** `1bf269caada5ca7064d90eae83223530684ae239`
**Safety mode:** Simulation only.

## Implemented in the current work slice

### Canonical CAM adapter
- Added `Core/Cam/CamExecutionAdapter.cs`.
- Converts ordered `GeneratedOperationToolpath` records directly into `ExternalGCodeProgram`; it does not generate text G-code or reparse text.
- Rapid maps to rapid canonical motion. Retract, LeadIn, Cutting and LeadOut preserve feed-motion semantics from ToolpathSimulator and MotionPlanner.
- Preserves operation ID/name, original CAM move index, segment index/count and original move kind in a sidecar provenance map.
- Uses deterministic bounded XY arc tessellation with explicit chord tolerance, radius tolerance and per-arc/global segment caps.
- Rejects malformed arcs, non-finite values, invalid rates, unsupported non-planar arc motion and cap overflow.
- Requires an explicit finite current machine position; no starting position is inferred. Project mm/inch coordinates and linear feeds are normalized to planner millimeters. Every operation must start and finish at or above Safe Z, and the current position must already be at/above Safe Z.

### Verification and planner gate
- Added `Core/Cam/CamExecutionPipeline.cs`.
- Requires exact project and ordered-toolpath fingerprints from `ToolpathSimulator`.
- Blocks missing verification, verification errors, stale fingerprints, missing planner limits and planner errors.
- Requires explicit Safe Z and a current machine Z at or above Safe Z. The first generated CAM move must be an explicit rapid/retract at or above Safe Z; this prevents an unverified initial approach below the safe plane.
- Verification warnings require a separate explicit operator acknowledgement for the current simulation preview. Warnings are retained in the prepared result and are not converted to passes.
- Plans canonical CAM motion through the existing Phase 21 `MotionPlanner`.

### Operator UI integration
- Generated CAM playback is routed through `ProgramExecutionEngine` and the same planner-sample playback structures used by external G-code.
- Active source blocks map to CAM operation and original CAM move provenance.
- Planned samples drive the simulation marker and DRO.
- Feed Hold/Resume, STOP, Reset and Single Block reuse the canonical execution engine semantics.
- Manual progress scrubbing is disabled while a canonical program is loaded; program execution controls own the cursor.
- Added a bilingual warning-acknowledgement control. Arabic RTL and English LTR remain the only UI languages.

## Tests added

- `Tests/CamExecutionAdapterTests.cs`: canonical mapping, source provenance, deterministic arc tessellation, invalid arc radius, segment caps, invalid feeds and explicit A preservation.
- `Tests/CamExecutionPipelineTests.cs`: shared planner preparation, verification requirements, stale fingerprint rejection, warning acknowledgement, mandatory planner limits, explicit start position and Safe Z gate.

## Current verification

The dedicated workflow is `.github/workflows/phase-24-windows-ci.yml`. It runs restore, Release build with warnings as errors, the complete test suite, self-contained Windows x64 publish, Settings.json safety validation, portable ZIP, SHA-256 manifest and artifact upload.

**Checkpoint evidence (not final acceptance):** Run #53278399382 tested commit `b19202d4241eb9772dec5a8ec7a75ba8d2c5066b` and completed successfully: 310 passed, 0 failed, 0 skipped; Release build 0 warnings/0 errors; self-contained Windows x64 publish, Settings.json validation, ZIP packaging, SHA-256 and artifact upload all succeeded. Artifact ID `18458170980`, size 144,468,366 bytes, digest `sha256:95d297941829374a9050a35e2f3dbcf3bb29a3226de7a2010fab1f46e22befdd`.

This checkpoint predates later UI/unit/marker and arc-metadata changes. **Do not record CI as final acceptance until a completed run tests the exact current branch head.** The current head is newer and its dedicated run is still pending/in progress.

## Remaining work / review gates

- Complete exact-head Windows CI and fix all failures.
- Review CAM execution state transitions and operation highlighting against the final code.
- Confirm warnings/verification gating and source mapping with regression tests.
- Update final test count, exact source SHA, CI run URL, artifact ID and digest after the final commit.
- Manual Windows visual/runtime acceptance remains separate and has not been performed.
- No physical controller, CNC machine, motor, spindle, coolant or E-STOP was tested. No physical safety certification is claimed.
- PR #31 is draft/open and unmerged. PR #29 and PR #30 remain independent and untouched. `main` must remain unchanged.
