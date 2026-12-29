# JANDALI CNC 4 AXIS — Complete Project Roadmap & Handover

**Last updated:** 2026-12-29  
**Repository:** https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS  
**Current phase:** Phase 13.5 — unified industrial UI foundation implemented; in-window CAD/simulation/CAM/G-code integration remains outstanding.  
**Active working branch:** `phase-13-5-unified-industrial-ui`  
**Protected baseline:** `main` — do not modify directly.  
**Phase 7 base commit:** `d0b988223ce5742e0e15410f74a07fc5f3823188` (approved Phase 6 head).  
**Phase 6 PR:** [#2](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/2), open as draft, unmerged.

> This is the durable project handover. Update it after each meaningful implementation, test, or decision. Never mark a task complete without evidence.

---

## 1. Product definition and fixed decisions

- Windows 10/11 desktop CNC/CAM application using C# WPF and .NET 8.
- Arabic and English UI with correct RTL/LTR behavior.
- Four-axis target: X, Y, Z, A. B is reserved as a future prepared axis; do not claim five-axis motion.
- Simulation-first development. A profile file is not proof of working hardware support.
- GRBL is the intended first controller integration, only after confirming the exact board, firmware, axis capabilities, electrical interface, and safety chain.
- Standard Arduino Uno GRBL is generally three-axis. Do not claim A-axis support unless the exact firmware/controller proves it.
- LPT Green, LPT Blue, USB RnR Red, USB AKZ250, and Custom profile files are descriptive configurations only until physically verified.
- USB RnR Red and AKZ250 require an appropriate supported vendor/Mach3 plugin integration. Do not invent a direct USB protocol.
- Software E-STOP is only a simulated UI state. It is not a physical emergency-stop circuit.
- No real motor pulses or hardware movement until controller support, limits, interlocks, and independent physical safety are separately designed, reviewed, and tested.

## 2. Verified implementation status

### Phases 1–4 — historical foundation

Earlier work was approved and discussed, but this handover does not invent a detailed completion checklist where source evidence is not recorded. Reconcile exact source behavior before relying on any earlier feature.

### Phase 5 — Main Window Foundation

Implemented on `phase-05-main-window`:
- WPF startup and main window foundation.
- Board profile discovery from the correct `BoardProfiles/` directory.
- Arabic/English UI direction and labels.
- Simulated Jog, zeroing, soft-limit behavior, simulated E-STOP lockout/reset.
- Bundled settings file.
- Windows GitHub Actions workflow for restore, Release build, self-contained Windows x64 publish, JSON validation, and artifact upload.

**Verification:** Phase 5 CI passed. Interactive runtime testing on a Windows 10/11 desktop remains outstanding. Do not treat successful compilation/publishing as proof that the application was manually tested.

### Phase 6 — Core, Settings, Board Profiles, and Simulation UI

<badge color="success">Implementation and CI complete — Run #63</badge>

- Report: [Documentation/PHASE-06-REPORT.md](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/blob/phase-06-core-settings/Documentation/PHASE-06-REPORT.md)
- Exact verified head: `7d966170c02cf3bc9b1b1307be59eacefa6ebfd8`.
- CI Run #63: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52273374954
- All steps passed: restore, Release build, unit tests, self-contained Windows x64 publish, JSON validation, and artifact upload.
- Artifact: `JANDALI-CNC-4-AXIS-Windows-x64`, artifact ID `18039563744`, 67,459,538 bytes.
- Implemented core machine/axis state, typed settings and validation, read-only settings loader, board profile loader/validator, simulation UI integration, separate linear and rotary jog steps/limits, explicit settings saving, atomic backup creation, and validated backup recovery.
- Tests load all six actual board profiles and the bundled settings file. They cover simulation safety, soft limits, E-STOP, invalid profile pin values, settings persistence, backup recovery, and unsafe write rejection.
- No real controller connection, motor pulse, spindle command, or physical movement exists.
- Phase 6 manual desktop runtime verification is still required before merge/release.

### Repository safety checkpoint

- `main` remains at `4ab52606be96df95768b98e957ab270a10cbcfef`; it was not modified.
- Phase 5 branch remains at `0acd410be5ebc2b673ef78d4b7fc3fe887b09b7b`.
- Phase 6 is isolated on `phase-06-core-settings`.
- PR #1 remains open as draft and unmerged.
- PR #2 remains open as draft and unmerged, based on `phase-05-main-window`.
- No PR merge or change to `main` without explicit user approval.

---

## 3. Phase 7 current work and remaining project phases — through final release

### Phase 7 — 2D drawing workspace and geometry engine

<badge color="success">Complete — CI Run #79</badge>

- Report: [Documentation/PHASE-07-REPORT.md](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/blob/phase-07-2d-drawing/Documentation/PHASE-07-REPORT.md)
- Branch: `phase-07-2d-drawing`, based on approved Phase 6 head `d0b988223ce5742e0e15410f74a07fc5f3823188`.
- Separate WPF drawing window with Arabic/English UI.
- World/screen coordinate transform, cursor-anchored zoom, pan, reset view.
- Line, rectangle, circle, and 90-degree arc drawing.
- Grid visibility and configurable spacing, snapping, selection, move, rotate, delete, undo/redo.
- Pure geometry engine and unit tests added.
- No CAM, G-code, controller communication, or physical motion.
- GitHub Actions Run #79 passed on code/workflow head `831748ea3529fd81000519c6b8045c83a9a2ef2a`: restore, Release build, all 34 tests, self-contained Windows x64 publish, JSON validation, and artifact upload.
- Artifact: `JANDALI-CNC-4-AXIS-Windows-x64`, ID `18042141678`, 67,448,089 bytes.
- Report: [Documentation/PHASE-07-REPORT.md](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/blob/phase-07-2d-drawing/Documentation/PHASE-07-REPORT.md).
- Manual desktop testing on Windows 10/11 remains a separate pre-release check.



The following sequence is the full planned path. The exact subtasks may be refined after inspecting the implementation at the start of each phase, without weakening the product goals or safety rules.

### Phase 8 — Project files and document management

<badge color="success">Implementation and CI complete — Run #92</badge>

- Branch: `phase-08-project-files`, based on verified Phase 7 code/workflow head `831748ea3529fd81000519c6b8045c83a9a2ef2a`.
- Report: [Documentation/PHASE-08-REPORT.md](Documentation/PHASE-08-REPORT.md).
- Format specification: [Documentation/PROJECT-FILE-FORMAT-V1.md](Documentation/PROJECT-FILE-FORMAT-V1.md).
- Project format: `.jcnc`, schema version 1, UTF-8 JSON with named geometry enums.
- Persisted data model: drawing geometry, units, grid/snap settings, optional stock/material dimensions, tool definitions, and CAM operation parameter records.
- Added validated document replacement, New/Open/Save/Save As, dirty-state prompts, automatic `.bak` snapshots on overwrite, and explicit backup recovery that requires Save As rather than overwriting the damaged source.
- Changing units converts geometry, grid spacing, stock dimensions, and tool dimensions to preserve physical size. Operation parameter maps remain unchanged until their CAM-specific dimensional meaning is formally defined.
- Added round-trip, invalid/future schema, geometry validation, backup, corruption recovery, unit-conversion, and non-overwrite tests.
- CI Run #92 passed on exact code/workflow head `c01dff20d152ede5c2381356ec321651e6a26d4c`: restore, Release build, all 44 unit tests, self-contained Windows x64 publish, JSON validation, and artifact upload.
- Artifact: `JANDALI-CNC-4-AXIS-Windows-x64`, ID `18042068339`, 67,476,614 bytes; SHA-256 `031ac1ba790a02e679c8c6be19ea6ce60b86ac0378d28369723766488c2fa864`.
- Later documentation-only commits record this result; no executable source or workflow changes were made after the tested head.
- User explicitly approved closure of Phase 8 on 2026-12-28. Manual Windows desktop runtime verification remains a separate pre-release check.
- No CAM generation, G-code, controller connection, or physical machine movement is included.

### Phase 9 — CAM setup, stock, tools, and operations

<badge color="success">Implementation and CI complete — Runs #119 and #120</badge>

- Branch: `phase-09-cam-foundation`, created from approved Phase 8 branch head `0f7c2fdda3a0d2eed9595feb5e160f181f446111`.
- Report: [Documentation/PHASE-09-REPORT.md](Documentation/PHASE-09-REPORT.md).
- Data contract: [Documentation/CAM-SETUP-AND-OPERATIONS-V1.md](Documentation/CAM-SETUP-AND-OPERATIONS-V1.md).
- Explicit stock/material dimensions and work origin X/Y/Z; Z0 convention is stock top face.
- Clearance and Safe Z are positive above Z0; Safe Z must exceed clearance. No critical values are inferred.
- Tool library supports EndMill, BallNose, Drill and FaceMill geometry records, diameter/flutes/cutting length/corner radius/tip angle, feed/plunge, spindle RPM, max step-down and max step-over.
- CAM editor integrated into drawing workspace; Cancel discards edits, Save validates the in-memory project data.
- Supports Profile/Contour, Pocket, Drilling and Facing operation records, tool references, enabled state, unique order, depth, step-down, step-over, peck depth and stock-to-leave.
- Deterministic depth-pass planner includes exact final depth. This is operation planning data, not toolpath generation.
- Added atomic mm/inch project conversion covering drawing geometry, stock, datum, safe heights, tool dimensions, linear feeds and operation passes; RPM and opaque parameter maps remain unchanged.
- Added CAM safety, tool geometry/feed/speed, operation, ordering, depth-pass, unit-conversion and project round-trip tests.
- CI Runs #119 (push) and #120 (PR) both passed on exact source/workflow head `09ca2074deeb96cc5da7c2d246cc75b6778eeb32`: restore, Release build, all 62 tests, self-contained Windows x64 publish, JSON validation and artifact upload.
- Artifact: `JANDALI-CNC-4-AXIS-Windows-x64`, ID `18044662437`, 67,471,373 bytes; SHA-256 `a03d85359a29aa4bc124a6dca4955b3b29375a4b3e3e3137cf6503381b1f2c88`.
- Manual Windows desktop runtime verification remains outstanding; Phase 9 awaits user review.
- No toolpath geometry generation, G-code, controller communication or physical machine movement.

**Exit gate:** CAM parameters validate and produce deterministic operation data with explicit safety-critical inputs.

### Phase 10 — Toolpath generation

<badge color="success">Implementation and CI complete — Runs #147 and #148</badge>

- Branch: `phase-10-toolpath-generation`, based on approved Phase 9 branch head `2cbbefeb3c722f09e0c498b7c86332114cf695cb`.
- Report: [Documentation/PHASE-10-REPORT.md](Documentation/PHASE-10-REPORT.md).
- PR #6: [draft and unmerged](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/6), base `phase-09-cam-foundation`.
- Added controller-neutral deterministic path generation for Profile, Pocket, Drilling and Facing.
- Profile samples line, rectangle, circle and arc drawing geometry. Pocket supports rectangle raster lanes and circle rings; unsupported boundaries are rejected.
- Drilling requires explicit operation X/Y parameters and uses peck-depth passes using the operation's explicit PeckDepth, independently of StepDown.
- Facing rasterizes the explicit stock area while keeping the tool-radius margin.
- Profile supports explicit LeadLength with LeadIn/LeadOut moves; invalid or out-of-stock leads are rejected.
- All emitted coordinates are checked for finite values and stock XY/Z bounds; Safe/Clearance heights come from validated CAM setup.
- A-axis support is limited to an explicitly supplied indexed A angle with optional min/max bounds. Continuous rotary motion, wrapping and rotary kinematics are not implemented or inferred.
- Added 15 focused toolpath tests, including actual LeadIn/LeadOut emission and distinct PeckDepth-vs-StepDown behavior; CI Runs #147 (push) and #148 (PR) passed all 77 tests (0 failed, 0 skipped).
- CI Run #147 (push): https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52290026612.
- CI Run #148 (PR): https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52290027401; exact tested source/workflow head `6614561a5ebe054b0aaa202a0ca5a174ac13d5db`.
- Restore, Release build, self-contained Windows x64 publish, JSON validation and artifact upload all passed; no compiler warnings from the new toolpath source.
- Artifact ID `18049050166`, 67,481,389 bytes; SHA-256 `b09aaf2499d51aa2d6af9eba47c7b9aa095e1881eaeba634af71e2e8f2f8fb7f`.
- No cutter-radius compensation, swept-volume collision checking, stock-removal simulation, G-code, postprocessor, controller communication or physical movement.
- Manual Windows desktop runtime verification remains outstanding.

**Exit gate:** met for automated implementation and CI. Manual Windows desktop runtime verification remains outstanding.

### Phase 11 — Toolpath simulation, swept-volume verification and collision safety

<badge color="success">Implementation and automated CI complete — User approved closure 2026-12-29; Runs #184 and #185</badge>

- Branch: `phase-11-toolpath-simulation`, created directly from exact Phase 10 handover commit `796654c92d46425871d7c395c52ffe4a61b3101f`.
- Final tested source/workflow head: `c429d5801c52b9a5246e321c6e9de56ba042cd3e`.
- Report: [Documentation/PHASE-11-REPORT.md](Documentation/PHASE-11-REPORT.md).
- Draft PR #7: [phase-11-toolpath-simulation → phase-10-toolpath-generation](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/7), open and unmerged.
- Added deterministic interpolation frames, feed/rapid distance and time estimates, and indexed A-axis angular travel accounting.
- Added conservative swept cutter capsule bounds along line segments, stock depth/flute length checks, explicit tool stickout, holder/collet swept-envelope checks, rapid-through-stock detection, and optional machine X/Y/Z/A travel limits.
- Verification findings are classified as Error, Warning or Pass. Missing machine/holder inputs remain visible warnings; invalid/incomplete configured travel limits and insufficient tool stickout are fatal errors.
- Added a bilingual WPF preview/playback window with stock outline, work origin, rapid/lead/cutting color distinction, current tool marker, Play/Pause, step back/forward, scrubber, speed, coordinates and editable travel/holder verification inputs.
- Added optional explicit A-axis indexing input. No continuous rotary kinematics or wrap machining is inferred.
- Added 12 focused Phase 11 tests. Full repository suite: 89 passed, 0 failed, 0 skipped.
- Push Run #184: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52412181954) — Success.
- PR Run #185: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52412187794) — Success.
- Both runs tested exact source/workflow SHA `c429d5801c52b9a5246e321c6e9de56ba042cd3e`.
- Release build: 0 compiler warnings, 0 errors; self-contained Windows x64 publish, JSON validation and artifact upload all passed.
- Windows x64 artifact ID `18099481099`, size 67,495,824 bytes; SHA-256 `77c04cd51feb80ff9f449c33502a2d89ffd880e200c2f436a2418af769f0a53c`.
- Known limits: swept bounds are conservative and may false-positive near rectangular corners; Phase 10 arcs are tessellated into line segments; no stock-removal simulation or physical safety certification.
- Manual Windows desktop runtime verification remains outstanding.

**Exit gate:** automated implementation and CI gates met. Manual Windows desktop runtime verification remains a separate pre-merge/release requirement. User review is next.

### Phase 12 — G-code generation, validation and line-by-line preview

<badge color="success">Implementation and automated Windows CI complete — Runs #201 and #202</badge>

- Branch: phase-12-gcode-generation, created from approved Phase 11 head cf80d21df386735e0649a332e58f8c7c7643ce7f.
- Report: [Documentation/PHASE-12-REPORT.md](Documentation/PHASE-12-REPORT.md).
- Draft PR #8: [phase-12-gcode-generation → phase-11-toolpath-simulation](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/8), open and unmerged.
- Final tested source/workflow SHA: c64b757c7e4c374dbed3175c5ae50ea7ca0dc03c.
- Added a deterministic pure-core offline generator with G20/G21, G17, G90, G54–G59, G0/G1, M3/M5 with explicit RPM, M30, per-operation comments and explicit manual-tool-selection comments.
- Safe Z is emitted as the absolute coordinate WorkOriginZ + SafeHeight; project unit selection must match G20/G21. No critical coordinate or tool value is inferred.
- A-axis words are emitted only when an explicit indexed angle is enabled and matches the verified moves. Three-axis output rejects any A word. Continuous rotary motion is not supported.
- Optional G2/G3 output uses explicit arc-center metadata and incremental I/J offsets. Phase 10 profile circles/arcs and circular pocket rings now retain arc metadata. If arc output is disabled, moves are emitted as G1.
- Phase 11 simulation now follows arc geometry for frames and distance/time, checks arc radius, and conservatively checks sweep extrema against stock, holder and configured X/Y travel bounds before generation can pass the safety gate.
- The generator requires both the exact SHA-256 project fingerprint and exact ordered toolpath fingerprint from Phase 11. Any Error finding, changed project, or substituted path blocks generation.
- Added an independent strict parser for the supported G-code subset: syntax, finite numbers, feed-before-cut, spindle state, A-axis mode, supported commands, and G2/G3 radius consistency.
- Added bilingual WPF line-numbered preview, operation/move mapping, synchronized simulation/code selection, validation status and .nc / .gcode text export only after validation.
- Tool changes remain operator-managed comments; no T/M6 tool-changer command or controller-specific postprocessor is emitted.
- Added 17 Phase 12 test cases. Full repository suite: 106 passed, 0 failed, 0 skipped.
- Push Run #201: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52414306469) — Success.
- PR Run #202: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52414313645) — Success.
- Both final runs tested exact source/workflow SHA c64b757c7e4c374dbed3175c5ae50ea7ca0dc03c.
- Release build: 0 compiler warnings, 0 errors; self-contained Windows x64 publish, JSON validation and artifact upload all passed.
- Windows x64 artifact ID 18099284847, size 67,526,646 bytes; SHA-256 f07e52f158b0242392fb6ac95e10970f6cf8a92b3365c62f1d60704ed8e038d7.
- Known limits: output is a conservative generic G-code subset, not a controller-specific postprocessor. Tool changes are manual. A-axis is indexed only. G-code export is text-only and is never transmitted to hardware.
- Manual Windows desktop runtime verification of the preview/export UI remains outstanding.

**Exit gate:** automated generation, verification, parser, unit-test and Windows CI gates met. Manual Windows desktop runtime verification and user review remain before merge/release.

### Phase 13 — Versioned post-processors and controller compatibility

<badge color="success">Implementation and automated Windows CI complete — Runs #222 and #223</badge>

- Branch: `phase-13-post-processors`, created directly from exact Phase 12 handover commit `f16ed2604cfe8af41cb7400c96afa707018cc44c`.
- Report: [Documentation/PHASE-13-REPORT.md](Documentation/PHASE-13-REPORT.md).
- Draft PR #9: [phase-13-post-processors → phase-12-gcode-generation](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/9), open and unmerged.
- Final tested source/workflow SHA: `2a47a6321317e354b10d33fa40a130769125db3e`.
- Push Run #222: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52417255158) — Success.
- PR Run #223: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52417260813) — Success.
- Both final runs tested the same SHA; 122/122 tests passed, 0 compiler warnings and 0 errors. Windows x64 publish and JSON validation passed.
- Push artifact ID `18099304362`, size 67,529,713 bytes, SHA-256 `1be350c01bdf96a4e94ae5a6497c4d8ad150bb6073a69328d831dafdc6ed7e58`.
- Added `IPostProcessor`, versioned `PostProcessorMetadata`, `PostProcessorOutput` and catalog.
- Added Generic Safe v1.0, GRBL v1.0 and Mach3 v1.0. All run the Phase 11 SHA-256/Error gate through `GCodeGenerator` and then validate final text through `GCodeValidator`.
- GRBL uses parenthesized comments. Standard GRBL is treated as 3-axis; indexed A is an explicit non-standard opt-in and emits a compatibility warning. M6 is not emitted.
- Mach3 uses a versioned header, parenthesized operator comments and M30 termination. Tool selection remains manual; automatic M6 is unsupported.
- Added bilingual WPF post-processor selector, compatibility/limitations card and live regeneration of preview text.
- Indexed A is now default-off and requires an explicit checkbox in the preview; it is not automatically enabled from path geometry.
- Added `Tests/PostProcessorTests.cs` for header/footer golden assertions, independent validation, 3-axis A suppression, explicit indexed A, manual tool-change policy, GRBL/Mach3 dialect markers and Phase 11 Error blocking.
- Updated Windows CI push filter to include phase-13-post-processors and PR base filter to include phase-12-gcode-generation.
- Final suite: 122 passed, 0 failed, 0 skipped; Release build: 0 compiler warnings, 0 errors.
- Push artifact ID 18099304362; exact size and SHA-256 are recorded in the phase report.
- Offline text generation/preview/export only; no serial, USB, LPT, controller, spindle, motor or machine transport.

**Exit gate:** automated Windows Push and PR CI gates are met. WPF desktop runtime verification remains a separate manual pre-merge/release requirement.

##### Phase 13.5 — Industrial unified command-center UI

<badge color="warning">UI foundation and automated CI complete — full in-window integration still outstanding</badge>

- Branch: `phase-13-5-unified-industrial-ui`, created directly from exact Phase 13 branch head `bf979c99483c5282c188d43bd023e6f7e456e2c4`.
- Report: [Documentation/PHASE-13-5-REPORT.md](Documentation/PHASE-13-5-REPORT.md).
- Draft PR #10: [phase-13-5-unified-industrial-ui → phase-13-post-processors](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/10), open and unmerged.
- Final tested source/workflow SHA: `dc8ec983754e2e3ab2fc1292fb36c0dcb5079515`.
- Push Run #240: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52490130628) — Success.
- PR Run #241: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52490137681) — Success.
- Both runs tested the same SHA; 127/127 tests passed, 0 compiler warnings and 0 errors. Windows x64 publish and JSON validation passed.
- Follow-up toolpath-overlay integration commit c6a11e412fc7758d0d38d5617b93cba5eed34727 passed Push Run #249 and PR Run #250: 129/129 tests, Release build, Windows x64 publish, JSON validation and artifact upload all succeeded. Push artifact ID 18133619882; SHA-256 2b413d538482dfe9e7c268b491cded64f1d27ab492d2e609337a941c451f1cc7.
- Push artifact ID `18130908143`, size 67,515,118 bytes, SHA-256 `bf614a703ebf89430d1918029fc573d8e73cfcbcb4aa3ddc1cce8f86be7a6629`.
- Added Deep Carbon / Graphite / Cyan / Amber / Emerald / Crimson palette and custom Button ControlTemplate states.
- MainWindow now has three-column command-center layout, simulated DRO / jog controls / per-axis zero, board profile, language switch, simulated E-STOP, central mode tabs, CAM and G-code entry panels.
- Added native interactive WPF Viewport3D with illustrative stock and XYZ axes, mouse orbit and wheel zoom.
- Added five UI contract tests for palette, button states, mode tabs/3D, RTL/LTR switching and legacy/safety contracts.
- Existing CAD, CAM, toolpath simulation and G-code windows are preserved. The command-center CAM button now edits the active project through a deep working copy; the G-code button opens preview only from the latest simulation-reviewed paths. CAD and playback, plus CAM/G-code views, remain separate windows and are not yet embedded.
- The 3D viewport now binds to the active ProjectStock and overlays generated toolpath centerlines after Phase 11 simulation reports no Error findings. Rapid/retract, lead and cutting moves are color-coded; any Error finding blocks the overlay. Warnings remain visible. This is not a cutter/holder swept-volume or stock-removal simulation.
- Drawing edits publish current geometry/units/grid to the active ProjectDocument and invalidate cached toolpaths/G-code preview. The command center reuses one drawing window rather than spawning duplicates.
- DRO does not implement separate machine and G54 coordinate systems.
- Offline simulation/UI only; no serial, USB, LPT, controller, spindle, motor or machine transport.
- Intermediate CI corrections are documented in the phase report; final Push/PR runs #240/#241 pass on the final tested SHA.

**Exit gate:** automated Windows CI is met, but Phase 13.5 remains open until the real CAD, simulation, CAM and live G-code workflows are integrated into the main window and manual Windows desktop verification is completed. Do not begin Phase 14 before the user reviews and closes Phase 13.5.

# Phase 14 — Controller abstraction and offline controller testing

- Create a controller interface separate from UI, CAM, and G-code generation.
- Add a mock/offline controller for connection state, alarms, status, feed hold, reset, and cancellation tests.
- Model connection loss, timeouts, partial responses, and recovery.
- Keep all physical commands disabled by default.
- Do not guess proprietary USB or LPT protocols.

**Exit gate:** controller state behavior is testable offline and cannot bypass the safety layer.

### Phase 15 — GRBL integration

- Confirm the exact board revision, firmware build, supported axes, serial settings, command behavior, and electrical interface.
- Implement serial connection and protocol parsing only for the confirmed GRBL target.
- Add status polling, alarms, feed hold, reset, homing, limits, and error handling.
- Enforce profile compatibility: unsupported axes must not be sent.
- Treat A-axis support as unavailable until proven by the actual firmware/controller combination.

**Exit gate:** protocol tests and controlled disconnected/bench tests pass; no unverified board is enabled.

### Phase 16 — Physical safety architecture and machine bring-up

- Document and review the independent hardwired E-STOP chain.
- Verify limit switches, homing, travel limits, interlocks, spindle controls, and safe recovery.
- Ensure emergency stop does not depend on Windows, the application, USB, or network availability.
- Add hardware permission gates requiring a verified profile and explicit operator action.
- Perform staged tests: static review, offline tests, controller disconnected, then controlled hardware tests by a qualified operator.
- Do not bypass vendor plugins or electrical protections.

**Exit gate:** physical safety design and controller compatibility are documented and independently reviewed before any motor test.

### Phase 17 — Calibration, reliability, and quality assurance

- Calibrate linear steps/mm, rotary steps/degree, direction, backlash, and travel.
- Validate work offsets and homing repeatability.
- Test long-running jobs, pauses, alarms, disconnects, power interruption, and restart recovery.
- Add logs, diagnostics, error reporting, performance checks, and regression tests.
- Record machine-specific settings and backups.

**Exit gate:** documented repeatable machine tests and stable recovery behavior.

### Phase 18 — Documentation, packaging, and final release

- Complete Arabic and English translations and RTL/LTR review.
- Write installation, setup, controller compatibility, CAM, troubleshooting, and safety guides.
- Build a versioned Windows installer/portable package.
- Include checksums, release notes, backups, and a known-limitations list.
- Verify clean installation and upgrade behavior on Windows 10/11.
- Publish only after all desktop and hardware acceptance gates pass.

**Exit gate:** reproducible release artifact, documented tests, and truthful hardware support matrix.

---

## 4. Mandatory acceptance gates

Before any phase is declared complete:
1. All planned tasks for that phase are implemented.
2. Unit/integration tests are added and pass.
3. Windows Release build and publish pass.
4. JSON/configuration validation passes.
5. Any CI failure is investigated and fixed on the working branch.
6. The final successful CI run must match the latest branch head SHA.
7. The phase report and this roadmap are updated with commit SHA, CI run, artifact, tests, and limitations.
8. User receives a clear completion statement and reviews the phase before the next phase begins.

Before merge/release:
- Complete Phase 5 and Phase 6 manual desktop runtime checks.
- Review PRs and obtain explicit user approval.
- Keep `main` untouched until approval.
- Do not claim hardware support without exact-board and machine-level verification.

---

## 5. Engineering and safety rules

1. Truthful status only: distinguish implemented, simulated, CI-verified, desktop-tested, hardware-tested, and unverified.
2. One phase at a time; complete all of its tasks and tests before asking for review.
3. Fix CI errors automatically on the same feature branch; do not leave a phase half-finished.
4. Use small, descriptive commits and preserve branch history.
5. Do not alter user data, settings, board profiles, or machine configuration without explicit approval.
6. No real machine motion until controller support and physical safety are separately reviewed and approved.
7. Never guess board pins, axis counts, firmware capabilities, plugin compatibility, or safe travel.
8. A profile being valid JSON or structurally valid does not make the hardware verified.
9. Keep backups and record commit hashes and test evidence.
10. After each phase, present the exact result and wait for the user's review before starting the next phase.

---

## 6. Handover checkpoint

**Current stop point:** Phase 13.5 — Unified Industrial Command Center UI. The working branch is `phase-13-5-unified-industrial-ui`, based on the approved Phase 13 branch head. Latest implementation SHA tested by CI: `99dcc5dd11c49ac39b01a9edc0297193fbc9c696`.

Implemented in Phase 13.5:
- Three-column industrial command-center shell, simulated DRO/Jog, board-profile selector, Arabic/English UI and clearly simulated E-STOP.
- The actual editable 2D drawing editor is extracted as a reusable WPF UserControl and hosted directly inside MainWindow's CAD tab. New/open/save/recovery, geometry tools, grid/snap, units and undo/redo remain available in the embedded workspace. The old DrawingWindow remains as a compatibility host.
- The center TOOLPATH SIM tab embeds advanced verification options: optional X/Y/Z/A travel limits, optional holder geometry and required measured rapid rate. It re-runs ToolpathSimulator with those values and refreshes playback/3D/G-code gates. No unentered machine travel or holder dimensions are assumed; Error findings block playback and G-code preview.
- The full CAM Setup editor is embedded in the right CAM tab with deep-copy Save/Cancel semantics and an explicit reload/discard action. The old CamSetupWindow remains as a compatibility host.
- The full G-code preview/export editor is embedded in the right G-code tab. It displays processor output/findings, supports valid .nc/.gcode export, synchronizes selected code segments with simulation frames and explicitly remains offline-only. The old GCodePreviewWindow remains as a compatibility host.
- Interactive WPF 3D viewport with proportional ProjectStock dimensions and simulation-reviewed toolpath centerline ribbons. This is not a machine-scale model, swept-volume model or physical-safety certification.
- The center TOOLPATH SIM tab embeds Play/Pause, Step Back/Forward, progress scrubber and X/Y/Z/A frame coordinates from the Phase 11 simulation result. Playback is disabled when Error findings exist, and project edits invalidate stale playback frames.
- CAM Setup uses a deep working copy of the active project; cancel discards changes and save updates the drawing workspace.
- G-code preview uses the latest simulation-reviewed toolpaths and is blocked on verification errors.
- Drawing workspace is reused rather than duplicated; drawing edits publish current geometry, units and grid to the active project.

**CI evidence for the latest implementation SHA:**
- Push Run #308: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52505667528 — Success.
- PR Run #309: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52505677269 — Success.
- 136/136 tests passed, 0 failed, 0 skipped. Release build, Windows x64 self-contained publish, JSON validation and artifact upload passed.
- Push artifact ID `18138770808`, SHA-256 `0b1c5501a3b30cb92608364c342e95e604bc22f7aa36236f7cb1a03334d2dc90`.

**Remaining before Phase 13.5 closure:** add cutter/holder swept-volume and stock-removal visualization; complete manual Windows desktop verification.

Draft PR #10 remains open and unmerged. `main` remains unchanged at `4ab52606be96df95768b98e957ab270a10cbcfef`. No serial, USB, LPT, controller transport, spindle, motor or machine movement is enabled. Do not start Phase 14 until Phase 13.5 is reviewed and explicitly closed by the user. Do not merge PR #10 or modify `main` without explicit approval.
