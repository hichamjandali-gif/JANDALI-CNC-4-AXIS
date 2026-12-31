# Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status:** Planning only — no Phase 21 runtime code has been written.  
**Branch:** \`phase-21-motion-planner-4-axis\`  
**Base:** Phase 20 integration commit \`151e8ea72b0689f539ab2fda2e2f0597fef2dc6b\` on \`docs/mach3-architecture-gap-review\`.  
**Previous phase:** Phase 20 merged by PR #27. Automated Windows CI passed 277/277 on exact head \`16e302845848baf1f4ca8728c2ac51a6dc2bfc88\`. Manual desktop acceptance remains outstanding.  
**Safety boundary:** Phase 21 remains offline and simulation-only. It must not add controller I/O, motor pulses, spindle/coolant outputs or physical motion.

## 1. Objective

Build a deterministic, controller-neutral motion planner that consumes the canonical machine-space moves emitted by the Phase 19 unified interpreter and the Phase 20 program execution layer. The planner will calculate feasible time-parameterized motion for X/Y/Z and, when explicitly configured, a coordinated rotary A axis.

The planner must separate:
- geometric path and source-block identity;
- kinematic constraints and axis capabilities;
- scalar path velocity/acceleration/jerk planning;
- time sampling for the simulation viewport, DRO and execution clock.

The planner does not parse G-code and does not send commands to a controller.

## 2. Phase 21.0 — Requirements and contracts (Gate 0)

Before implementation:
1. Audit Phase 19 canonical move semantics, Phase 20 source-block boundaries, current simulation frame model, machine setup settings and axis limits.
2. Define immutable planner input/output contracts with explicit units and finite-number validation.
3. Define path parameter \(s\) in millimetres for linear path distance. For a coordinated rotary move, define how A degrees map to equivalent surface distance using an explicitly entered rotary/workpiece radius. Do not infer a radius from a drawing, STL, stock preview or board profile.
4. Distinguish an independent angular A move (degrees and angular feed limits) from a surface-speed coordinated XYZ+A move. Reject ambiguous feed interpretation.
5. Define how modal G94 feed in mm/min is converted to planner units. Keep G93 and G95 rejected until their interpreter semantics are implemented and tested.
6. Confirm three-axis mode rejects non-zero A motion; four-axis mode still requires an explicitly enabled A axis and valid rotary limits.

**Gate 0 deliverable:** a documented units/constraints contract and a traceable mapping from canonical moves to planner blocks. No runtime changes before this contract is reviewed.

## 3. Phase 21.1 — Axis kinematic model

Introduce explicit per-axis limits:
- X/Y/Z: maximum velocity (mm/s), acceleration (mm/s²), and jerk (mm/s³).
- A: maximum angular velocity (deg/s), angular acceleration (deg/s²), and angular jerk (deg/s³).
- Optional soft travel bounds and direction/capability flags, validated as finite and physically meaningful positive magnitudes.

Requirements:
- No default machine limits that could be mistaken for measured machine capability. Missing limits block planning for the affected axis.
- Use explicit machine setup values; do not silently substitute generic machine values.
- Validate zero-length moves, invalid units, non-finite values, overflow and impossible constraints.
- Preserve exact source line and canonical move identity through every planner stage.
- Keep the existing fail-closed hardware permission gate unchanged.

## 4. Phase 21.2 — Path geometry and coordinated 4-axis transform

1. Build a path metric over canonical linear segments. For XYZ, derive segment length from the canonical coordinates.
2. For A-only motion, plan angular displacement using A-axis limits.
3. For coordinated XYZ+A surface motion, require explicit effective rotary radius \(R\) (or explicit workpiece diameter converted to radius). Convert angular change to surface travel using \(s_A = R \cdot \Delta A_{\mathrm{rad}}\).
4. Combine linear and rotary components into one coordinated path metric while checking each participating axis's velocity, acceleration and jerk constraints.
5. Support explicit rotary direction/wrap policy only. Do not silently choose shortest-path wrapping, continuous unwind, or multi-turn behavior.
6. Preserve A angle separately from the equivalent surface-distance representation so DRO and diagnostics show degrees correctly.
7. Reject unsupported rotary configurations, missing radius for surface-speed coordination, out-of-range A travel and incompatible axis modes with source-line diagnostics.

**No five-axis claim:** B remains reserved. This phase targets X/Y/Z/A only.

## 5. Phase 21.3 — Look-ahead and junction planning

- Add a bounded look-ahead queue over consecutive canonical blocks.
- Compute entry/exit speeds using explicit acceleration constraints and a configurable junction-deviation or equivalent geometric corner tolerance.
- Enforce zero-speed boundaries at program start/end, mandatory stops, tool/program stop boundaries and any discontinuity that cannot be blended safely.
- Preserve exact endpoints; any corner blending must be explicit, bounded and disabled by default until validated.
- Ensure block boundaries do not erase Phase 20 Single Block, M0/M1 or source-line semantics.
- Add deterministic handling of tiny segments, collinear moves, reversals, sharp corners and rapid/feed transitions.

## 6. Phase 21.4 — Trapezoidal velocity profiles

Implement a scalar path-velocity profile with:
- acceleration ramp;
- optional constant-velocity cruise;
- deceleration ramp.

Support both triangular profiles (when the requested distance is too short to reach cruise speed) and full trapezoidal profiles. Apply the most restrictive participating axis limit after converting path velocity/acceleration to per-axis demand.

Required outputs:
- total duration;
- acceleration/cruise/deceleration phase durations;
- sampled position, velocity and acceleration at deterministic timestamps;
- exact start/end position and zero terminal velocity at planned stop boundaries.

## 7. Phase 21.5 — Jerk-limited S-curve profiles

Add a separate jerk-limited S-curve planner:
- bounded positive/negative jerk;
- continuous acceleration and velocity;
- seven-phase profile where applicable, with reduced-phase forms for short moves;
- deterministic triangular/short-distance handling;
- explicit feasibility checks when a requested distance cannot satisfy the configured jerk/acceleration/velocity limits.

Do not label a profile “S-curve” unless jerk is actually bounded and the generated acceleration is continuous at phase transitions. Compare the S-curve result against the trapezoidal reference for endpoints, duration, peak velocity, acceleration and jerk.

The selected profile (Trapezoidal or S-curve) must be explicit in settings. No hidden fallback from S-curve to trapezoidal; infeasible settings must produce a clear planning error unless the operator explicitly changes profile.

## 8. Phase 21.6 — Simulation and Phase 20 integration

- Replace constant-step playback for planned canonical moves with time-stamped planner samples.
- Drive viewport tool marker and DRO from the same sampled state to avoid display divergence.
- Keep Cycle Start, Feed Hold/Resume, Stop/Reset, Single Block, M0 and M1 source semantics intact.
- Define simulation Feed Hold as a planned deceleration to zero using the selected profile, with exact pause position and deterministic resume/replan behavior.
- Define Stop separately from Feed Hold. It must not be resumable as a pause; the simulation may show a controlled planned deceleration, but this is not a physical stop-distance guarantee.
- Keep the UI clear that the profile and deceleration are simulation estimates, not certified controller behavior.
- Do not use the visual E-STOP button as a substitute for an independent physical E-STOP circuit.

## 9. Phase 21.7 — Settings and UI

Add a clear Machine Motion Planner section to the setup dialog:
- Profile selector: Trapezoidal / S-curve.
- Per-axis max velocity, acceleration and jerk fields, with unit labels.
- Explicit A-axis enable and angular limits.
- Explicit rotary/workpiece radius or diameter input only when coordinated surface-speed planning requires it.
- Explicit rotary direction/wrap policy.
- Junction tolerance/look-ahead settings with safe validation bounds.
- Display active planner profile, planned duration, peak velocity and any limiting axis.
- Show a precise error for missing/unmeasured constraints; do not silently create machine values.

Persist settings with versioning, validation, backup/restore coverage and Arabic RTL / English LTR UI only.

## 10. Phase 21.8 — Test strategy and CI

Core unit tests:
- dimensional/unit conversion and finite-value validation;
- linear axis velocity/acceleration/jerk limiting;
- A-axis angular limits and radius conversion;
- coordinated XYZ+A interpolation with explicit radius;
- three-axis rejection of A motion;
- wrap/direction policy and multi-turn rejection cases;
- trapezoidal full and triangular profiles;
- S-curve full and reduced-phase profiles, jerk bounds and acceleration continuity;
- look-ahead entry/exit speeds and junction limits;
- short segments, zero-length blocks, reversals, collinear paths and sharp corners;
- deterministic sampling and repeatability;
- exact endpoints and zero terminal velocity;
- Feed Hold deceleration, pause position and resume without replay;
- Stop vs Feed Hold semantics;
- Single Block, M0/M1 boundaries and source-line mapping;
- invalid/missing limits and impossible profiles fail closed.

Integration/regression tests:
- Phase 19 canonical interpreter output is consumed without reparsing G-code.
- Phase 20 source block boundaries and execution controls remain intact.
- DRO, viewport and timeline use the same planner sample.
- Arabic/English UI settings persistence and JSON validation.
- No controller I/O, motor pulse, spindle/coolant or hardware permission regression.

CI exit:
- Windows restore, Release build, full test suite, self-contained win-x64 publish, JSON validation and artifact upload all pass on the exact branch head.
- Record exact source SHA, run URL, test counts, warnings/errors and artifact digest.
- Manual desktop review is recorded separately from CI.

## 11. Delivery sequence

1. Gate 0 audit and units/kinematics contract.
2. Axis limit model and validated settings.
3. Path metric and explicit A-axis radius/wrap model.
4. Look-ahead and junction-speed planner.
5. Trapezoidal profile generator.
6. Jerk-limited S-curve generator.
7. Deterministic time sampler and planner diagnostics.
8. Phase 20 execution integration and controlled simulation Feed Hold.
9. WPF setup controls and live planner/DRO/viewport integration.
10. Comprehensive regression tests, Windows CI, report and review.

Each stage is committed and tested on this branch. No merge to \`main\`, public release, or physical hardware activation is implied.

## 12. Explicit non-goals and safety exclusions

- No physical controller transport, USB/Serial/LPT writes, step/direction pulses or drive enable.
- No spindle, coolant, tool changer, probe or relay output.
- No physical E-STOP, limit switch, homing or safety certification.
- No claim that a profile matches a real machine until measured values are entered and independently validated.
- No automatic board capability inference; a selected board profile is not proof of A-axis capability.
- No B axis, five-axis kinematics, inverse-time G93, feed-per-revolution G95, macros or probing.
- No automatic inference of rotary radius, stock diameter, wrap direction or safe machine limits.

## 13. Phase 21 exit criteria

Phase 21 may be proposed for closure only when:
1. Trapezoidal and true jerk-limited S-curve profiles are mathematically and numerically validated.
2. XYZ and explicitly configured A-axis constraints are enforced for coordinated moves.
3. Look-ahead and junction handling are deterministic and preserve source-block semantics.
4. Simulation, DRO and viewport share the same time-stamped planner samples.
5. Feed Hold/Resume and Stop semantics pass regression tests.
6. All tests and Windows CI pass on the exact latest head with no warnings/errors.
7. Phase report, roadmap, limitations and artifact details are recorded.
8. Manual Windows desktop acceptance is separately reviewed.

**Current decision:** Phase 21 branch and plan are created for review only. No Phase 21 runtime implementation has started. Phase 20 is integrated into the development base, but its manual Windows desktop acceptance and formal closure remain outstanding.