# Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status:** Implementation and automated CI completed on the feature branch; manual Windows acceptance and user phase closure remain pending.  
**Branch:** `phase-21-motion-planner-4-axis`  
**PR:** [#28](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/28) — draft, open, unmerged.  
**Verified source SHA:** `1fb414a3a0255b7cd964512e4a60fc6cfe3a1f4a`  
**Windows CI:** [Run #106](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53124448757) — completed successfully on this exact head.  
**Scope:** simulation-only, controller-neutral planning.

## Implementation delivered on the feature branch

### 21.0 — Planning contract and safety boundary
- Planner inputs require explicit positive finite velocity, acceleration and jerk limits for each participating axis.
- Invalid/non-finite geometry, limits, sample periods, junction deviation and rotary radius fail closed.
- Per-move sample allocation is capped at 250,000 samples and a whole plan at 2,000,000 samples.
- No controller connection or hardware output was added.

### 21.1–21.2 — Linear and rotary geometry
- X/Y/Z path length is measured in millimetres.
- A-only moves use angular path units (degrees) and require A velocity, acceleration and jerk limits in deg/s, deg/s² and deg/s³. They do not require a rotary radius.
- Simultaneous XYZ+A moves require an explicitly configured finite positive rotary radius in millimetres. A angular travel is converted to equivalent surface distance using the configured radius; no default radius is invented.
- A movement is rejected unless four-axis mode and A-axis planning are explicitly enabled.
- A-axis soft travel limits are evaluated in degrees; X/Y/Z limits are evaluated in millimetres.
- Plan samples and blocks expose their path, velocity and acceleration units explicitly.
- The unified interpreter preserves A coordinates through linear moves and plane-arc interpolation and records source-line G61/G64 modal state. XYZ-only programs retain a null A coordinate.

### 21.3 — Look-ahead and source-block boundaries
- A bounded junction-speed calculation uses path-direction changes, junction deviation and participating-axis acceleration limits.
- G61 enforces zero junction speed at programmed source-block boundaries; G64 permits only the calculated safe corner speed.
- Single Block forces zero speed at source-block boundaries, but does not stop inside one expanded source block such as an arc tessellation.
- M0 forces a stop; M1 forces a stop only when Optional Stop is enabled.
- A transition between angular-only and linear path units is forced to zero speed rather than blending incompatible units.

### 21.4–21.5 — Trapezoidal and 7-phase S-Curve profiles
- Trapezoidal profiles include acceleration, cruise and deceleration with non-zero entry/exit speeds where look-ahead allows.
- S-Curve profiles use jerk-ramped acceleration and deceleration phases (seven phases for a full profile, reduced phases where the distance does not require a constant-acceleration plateau).
- The selected curve type is respected; there is no silent fallback to Trapezoidal.
- Profile generation emits deterministic time samples and preserves canonical move/source-line identity.

### 21.6 — Simulation, DRO, viewport and Feed Hold
- External G-code simulation uses planned time samples for playback, DRO and active source-line highlighting.
- The A angle is displayed in DRO and rotates the 3D tool marker; the current preview does not rotate the entire stock surface or generate a collision-certified rotary envelope.
- Feed Hold generates a controlled deceleration tail using the selected profile to reach zero velocity at the active canonical segment endpoint. The remaining path is replanned from rest before Resume.
- If the remaining segment is too short for the configured controlled deceleration, Feed Hold fails closed with a clear message; it does not substitute an abrupt pause.
- STOP remains a separate immediate simulation termination command. It is not routed through Feed Hold or Reset.
- Generated CAM-operation playback still uses the existing CAM simulation path; Phase 21's new planner integration currently targets external G-code playback.

### 21.7 — Settings UI and persistence
- Added a bilingual Arabic RTL / English LTR motion-planner settings window.
- Added explicit X/Y/Z/A velocity, acceleration, jerk and optional travel bounds.
- Added curve selection, junction deviation, sample period, four-axis/A enable switches and optional rotary radius.
- Settings are stored under `motionPlanner` in `Application/Settings/Settings.json` and saved through the existing settings mechanism.
- `SettingsValidator` validates curve type, sample period, junction deviation, rotary radius, A-axis mode and partially configured axis limits. Unset zero limits are allowed at rest but block planning when that axis participates.

### 21.8 — Tests and Windows CI
- Windows CI Run #106 completed successfully on exact source SHA `1fb414a3a0255b7cd964512e4a60fc6cfe3a1f4a`.
- **292 passed, 0 failed, 0 skipped.**
- Release build: **0 warnings, 0 errors.**
- Self-contained Windows x64 publish succeeded.
- Settings/profile JSON validation succeeded.
- CI artifact uploaded:
  - Artifact ID: `18396325065`
  - Name: `JANDALI-CNC-Phase-21-win-x64`
  - Size: 72,202,859 bytes
  - Digest: `sha256:78fe929d3b12f068e866d91d649849c23a64b027357fdbe274a90883a38c6672`
  - Expires: 2027-01-15.

## Remaining acceptance and limitations

- Manual Windows desktop acceptance at the target laptop resolution and DPI remains outstanding.
- Review actual settings-dialog usability, rotary DRO/marker behavior, G61/G64 corner behavior, Single Block, M0/M1, Feed Hold/replan/Resume, STOP and Reset on the user's Windows machine.
- The planner is a simulation foundation, not a certified industrial real-time controller. Junction-deviation planning and profile calculations require independent engineering review before any physical application.
- Full rotary stock-surface kinematics, collision-checked rotary envelope and integration with generated CAM-operation playback remain future work.
- No controller transport, USB/Serial/LPT writes, pulses, spindle/coolant outputs, physical E-STOP, homing, real machine movement or safety certification exists in this phase.
- No physical machine has been connected or tested.

## Safety boundary

All motion planning and playback delivered here are offline simulation only. The physical controller gate remains closed. The software STOP is separate from Feed Hold and Reset, and it is not a physical emergency-stop circuit.
