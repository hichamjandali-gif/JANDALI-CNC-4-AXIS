# Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status:** In progress — first linear planner increment committed; CI not yet verified.  
**Branch:** `phase-21-motion-planner-4-axis`  
**Scope:** simulation-only, controller-neutral planning.

## Current implementation

- Added `Core/Cam/MotionPlanner.cs` with planner data contracts and an initial deterministic XYZ trapezoidal profile.
- Requires explicit positive X/Y/Z velocity, acceleration and jerk limit values; missing axis limits produce a planning issue.
- Applies optional configured axis travel bounds.
- Produces deterministic time samples with source-line identity, exact endpoint and zero terminal velocity.
- Rejects A-axis movement in this increment with `ROTARY_NOT_YET_SUPPORTED`. It does not infer a rotary radius or silently convert degrees to millimetres.
- Added four focused tests in `Tests/MotionPlannerTests.cs`.

## Important limitations

This is only the first linear foundation, not the completed Phase 21 planner:
- Maximum jerk is validated but is not yet used to generate a jerk-limited profile.
- No look-ahead or junction blending is implemented.
- No coordinated XYZ+A or independent A angular planner is implemented.
- No integration with the Phase 20 simulation clock, DRO or UI has been made.
- The current per-block profile starts and ends at zero velocity; it is conservative but not a continuous multi-block planner.
- No physical controller or machine is connected or tested.

## Verification

A Windows CI workflow has been added at `.github/workflows/phase-21-motion-planner.yml`. The first run and its exact-head result must be checked before reporting any test count or build status. No public release or merge to the development base/main is authorized by this report.
