# Phase 10 — Controller-Neutral Toolpath Generation

**Status:** Implementation and automated Windows CI complete — Run #140 succeeded on the exact final source/workflow head. Manual Windows desktop verification remains outstanding.  
**Branch:** `phase-10-toolpath-generation`  
**Base:** approved Phase 9 branch head `2cbbefeb3c722f09e0c498b7c86332114cf695cb`  
**PR:** [#6](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/6), draft, open and unmerged.

## Implemented

- Added pure core `ToolpathGenerator`; it references no controller, serial, USB, spindle, motor or UI APIs.
- Deterministic output for Profile, Pocket, Drilling and Facing, using enabled CAM operations in their validated order.
- Profile geometry supports line, rectangle, circle and arc sampling.
- Pocket clearing supports axis-aligned/rotated rectangle raster lanes and concentric circle rings. Unsupported pocket boundaries are rejected.
- Drilling requires explicit numeric `X` and `Y` entries in the operation parameter map; peck depth controls successive drill passes.
- Facing creates alternating raster lanes inside the explicitly defined stock area, leaving the tool-radius margin at the stock edges.
- Profile supports optional explicit `LeadLength`, with distinct LeadIn and LeadOut moves. A lead that crosses the stock XY boundary is rejected.
- Every generated move is checked for finite coordinates and stock XY/Z bounds. Safe and clearance heights are taken only from the validated CAM setup.
- Depth passes are deterministic; drilling uses peck-depth passes.
- Optional A-axis indexing is supported only when the caller supplies an explicit A angle. Optional min/max A limits are checked. The A value is carried on each generated position.
- A per-operation move-count guard prevents runaway path generation.

## Operation parameter contract

- Profile/Pocket: `ShapeIndex` is a zero-based integer identifying the drawing shape. Optional `LeadLength` is a finite non-negative value for Profile.
- Drilling: `X` and `Y` are required finite work-coordinate values.
- The project stock, work origin, clearance and safe heights, tool references, feeds, depths and pass values must first pass Phase 9 `CamValidator`.

## Tests added

15 focused tests cover deterministic output, profile depth layers, pocket rectangle and circle paths, explicit drilling coordinates, peck passes/retracts, facing margins, explicit A indexing and A limits, out-of-stock drilling/profile geometry, lead-in/out, invalid lead values, unsupported pocket geometry and rejection of invalid CAM setup.

## Important scope and safety limits

- These are controller-neutral planning coordinates, not G-code and not a machine-ready verified program.
- Profile follows the programmed drawing centerline; cutter-radius compensation/inside-outside contour selection is not implemented in this phase.
- XY checks validate generated points against stock bounds. They are not a swept-volume collision check and do not yet prove the cutter body remains inside stock at every interpolated point.
- Pocket supports rectangle and circle boundaries only; other boundary types are rejected.
- A is an explicitly supplied indexed angle only. Continuous rotary interpolation, rotary stock geometry, wrap transforms and rotary kinematic limits are not inferred or claimed.
- No toolpath preview, stock-removal simulation, collision simulation, G-code, postprocessor, controller communication, spindle/motor command or physical motion is included.
- Manual runtime testing on Windows 10/11 is still required. CI success alone does not establish desktop behavior or machine safety.

## CI acceptance

**Successful GitHub Actions Run #140 (push):** https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52289452820  
**Exact tested source/workflow head:** `eb84185afae5c81ece6d606ce61731fa5533036e`.  
- Restore: passed.  
- Release build: passed with no compiler warnings from the new toolpath source.  
- Unit tests: **75 passed, 0 failed, 0 skipped**.  
- Self-contained Windows x64 publish: passed.  
- JSON configuration validation: passed.  
- Artifact upload: passed — `JANDALI-CNC-4-AXIS-Windows-x64`, ID `18046982648`, size 67,481,466 bytes.  
- Artifact SHA-256: `6c84c2d8aa18b5c37ce492668d41d6114abcbcbbb3e2579012888bf3c9519aa3`.  
- The CI run tested the exact latest source/workflow commit. The report/roadmap documentation update is documentation-only; a PR validation run will verify the final reviewed branch head.
