# JANDALI CNC Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status:** Implementation and automated Windows CI completed on the feature branch; manual Windows acceptance and user phase closure remain pending. Run #106 passed 292/292 tests on exact branch head `1fb414a3a0255b7cd964512e4a60fc6cfe3a1f4a` with 0 warnings and 0 errors.  
**Branch:** `phase-21-motion-planner-4-axis`  
**Development base:** `docs/mach3-architecture-gap-review` via Phase 20 merge commit `151e8ea72b0689f539ab2fda2e2f0597fef2dc6b`.  
**Safety boundary:** offline and simulation-only. No controller I/O, motor pulses, spindle/coolant outputs or physical motion.

## Objective

Create a deterministic controller-neutral planner that converts Phase 19 canonical machine-space moves into time-parameterized motion while preserving source lines and Phase 20 execution boundaries. X/Y/Z and A are not treated as interchangeable units: A requires explicit angular limits and an explicit kinematic mapping.

## Implemented increment — Phase 21.1 foundation

Added `Core/Cam/MotionPlanner.cs`:
- Immutable axis limit, planner option, issue, sample, block and plan contracts.
- Explicit X/Y/Z velocity, acceleration, jerk and optional travel bounds.
- Finite/positive validation; missing participating-axis limits fail closed.
- Linear XYZ path metric and conservative per-axis scalar velocity/acceleration constraints.
- Deterministic triangular/trapezoidal acceleration profile with sampled position, velocity and acceleration.
- Exact segment endpoint and zero terminal velocity.
- Source line and canonical move index preserved.
- Rotary A motion explicitly rejected in this first increment rather than approximated or silently treated as millimetres.

Added `Tests/MotionPlannerTests.cs` for profile endpoint/timestamp, missing limits, unsupported rotary motion and invalid sample period.

## Remaining implementation sequence

1. **Rotary kinematics:** A-only angular profile with deg/s, deg/s², deg/s³; coordinated XYZ+A surface metric only with explicit rotary radius; explicit wrap policy; 3-axis rejection and A soft bounds.
2. **Look-ahead:** bounded queue, entry/exit speeds, acceleration-feasible junctions, exact mandatory-stop and source-block boundaries.
3. **Jerk-limited S-curve:** seven-phase and reduced-phase profiles, feasibility checks, jerk/acceleration continuity; no silent trapezoid fallback when S-curve selected.
4. **Simulation integration:** use planner timestamps for tool marker and DRO; preserve Phase 20 Feed Hold/Resume, Stop, Single Block, M0/M1 semantics.
5. **Settings UI:** explicit measured axis limits, A enable and rotary radius/policy only when needed; persist and validate settings; Arabic RTL and English LTR.
6. **Verification:** Windows restore/build/full tests/self-contained publish/JSON validation; exact-head CI evidence; update report and roadmap; manual Windows acceptance.

## Explicit non-goals

No physical controller transport, USB/Serial/LPT writes, pulses, spindle/coolant outputs, physical E-stop, homing, real machine movement or safety certification. No invented machine limits, rotary radius, wrap direction or board capability. B axis, G93/G95, macros, probing and automatic tool change remain outside this phase.

## Acceptance criteria

All axis constraints must be explicit and enforced; rotary mapping must be dimensionally correct; trapezoid and true jerk-limited S-curve must pass independent tests; look-ahead must preserve mandatory stop semantics; planner samples must drive simulation and DRO consistently; CI must pass on the exact final commit; manual Windows visual/runtime acceptance must be recorded separately from CI.
