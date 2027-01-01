# Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status:** Implementation in progress — exact-head Windows CI is pending; this is not a phase closure or hardware release.  
**Branch:** `phase-21-motion-planner-4-axis`  
**PR:** [#28](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/28) — draft, open, unmerged.  
**Current source checkpoint:** `a4c246e4358919496ea3396fa01ea76c34a99023`  
**Scope:** simulation-only, controller-neutral planning.

## Implemented on the feature branch

### Motion geometry and four-axis units
- X/Y/Z path length is measured in millimetres.
- A-only moves use angular path units (degrees) and require A velocity, acceleration and jerk limits in deg/s, deg/s² and deg/s³. They do not require a rotary radius.
- Simultaneous XYZ+A moves require an explicitly configured finite positive rotary radius in millimetres. A angular travel is converted to equivalent surface distance using the configured radius; no default radius is invented.
- A movement is rejected unless four-axis mode and A-axis planning are explicitly enabled.
- A-axis soft travel limits are evaluated in degrees; X/Y/Z limits are evaluated in millimetres.
- The unified interpreter now preserves A coordinates through linear moves and plane-arc interpolation and records source-line G61/G64 modal state.

### Look-ahead and profiles
- A bounded junction-speed calculation uses path-direction changes, junction deviation and participating-axis acceleration limits.
- G61 enforces zero junction speed; G64 permits only the calculated safe corner speed.
- Single Block forces zero speed at source-block boundaries.
- M0 forces a stop; M1 forces a stop only when Optional Stop is enabled.
- Trapezoidal profiles include acceleration, cruise and deceleration with entry/exit speeds.
- S-Curve profiles use jerk-ramped acceleration and deceleration phases (seven phases for a full profile, reduced phases where the distance does not require a constant-acceleration plateau). There is no silent fallback to Trapezoidal.
- The planner emits deterministic time samples and preserves canonical move/source-line identity.
- A simulation-only Feed Hold tail is generated with the selected profile and stops at the current canonical segment endpoint; the remaining path is replanned from rest before Resume.
- STOP remains a separate immediate simulation termination command; it is not routed through Feed Hold or connected to physical hardware.

### Settings and UI integration
- Added a bilingual Arabic RTL / English LTR motion-planner settings window.
- Added explicit X/Y/Z/A velocity, acceleration, jerk and optional travel bounds.
- Added curve selection, junction deviation, sample period, four-axis/A enable switches and optional rotary radius.
- Settings are stored under `motionPlanner` in `Application/Settings/Settings.json` and saved through the existing user-settings backup path.
- External G-code simulation uses planned time samples for playback, DRO and the 3D tool marker; the A angle is shown in DRO and rotates the marker.
- If measured limits are absent or invalid, playback is blocked while geometry preview remains available.

## Verification status

- Earlier baseline Run #6 succeeded on `4135c1ff8a0f261bd44ef51fc412645c749d5a18`; this only validated the earlier foundation and is not evidence for the current implementation.
- Current exact-head Windows CI Run #49 is in progress on `a4c246e4358919496ea3396fa01ea76c34a99023`: [Run #49](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53123193222).
- No final test count, warning count, publish result or artifact is claimed until this exact-head run completes successfully.
- Manual Windows visual/runtime acceptance at the target laptop resolution and DPI remains outstanding.

## Remaining review items / limitations

- Verify the mathematical profiles and all UI/engine state transitions against the full Windows CI logs; fix any failures and rerun on the new exact head.
- Review Feed Hold at very short remaining segments: the current implementation fails closed if a controlled stop cannot fit inside the active canonical segment.
- Verify reset/resume behavior and line highlighting after a Feed Hold/replan sequence.
- The 3D preview rotates the tool marker for A but does not yet render a full rotary stock-surface transformation or collision-checked rotary envelope.
- The current look-ahead uses a junction-deviation corner model and per-axis scalar acceleration bounds; it is a simulation planner foundation, not a certified industrial real-time controller.
- No controller transport, USB/Serial/LPT writes, pulses, spindle/coolant outputs, physical E-STOP, homing, real machine movement or safety certification exists in this phase.
- No physical machine has been connected or tested.

## Safety boundary

All motion planning and playback are offline simulation only. The physical controller gate remains closed. The software STOP is separate from Feed Hold and Reset, and it is not a physical emergency-stop circuit.
