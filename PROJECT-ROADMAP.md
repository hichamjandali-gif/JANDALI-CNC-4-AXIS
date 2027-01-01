# JANDALI CNC 4 AXIS — Complete Project Roadmap & Handover

**Last updated:** 2027-01-01 (Phase 23 MDI/Jog/MPG implementation and exact-head Windows CI passed 353/353)  
**Repository:** https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS  
**Current phase:** Phase 23 — transactional MDI, planner-routed incremental/continuous Jog, simulated MPG and operator UI implemented on `phase-23-mdi-jog-mpg`; exact-head Windows CI passed. Manual Windows acceptance remains pending.  
**Current preview release:** [v1.1.0-preview.1](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/releases/tag/v1.1.0-preview.1)  
**Current preview branch:** `feature/v1.1-visual-board-selector` (PR #23 open/unmerged).  
**Protected baseline:** `main` — do not modify or merge without explicit user approval.  
**Gate 0 documentation branch:** `docs/mach3-architecture-gap-review`.  
**Phase 19 integration:** PR #24 merged into `docs/mach3-architecture-gap-review`. **Phase 20 integration:** PR #27 merged into the same development base. `main` remains unchanged.

> This is the durable project handover. Update it after each meaningful implementation, test, or decision. Never mark a task complete without evidence. Update it after each meaningful implementation, test, or decision. Never mark a task complete without evidence.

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

##### Phase 13.5 — Machine-control-first CNC workflow

<badge color="success">Implementation and automated CI complete; user approved phase closure 2026-12-29</badge>

- Branch: `phase-13-5-unified-industrial-ui`, based on Phase 13 handover SHA `bf979c99483c5282c188d43bd023e6f7e456e2c4`.
- Report: [Documentation/PHASE-13-5-REPORT.md](Documentation/PHASE-13-5-REPORT.md).
- Draft PR #10: [phase-13-5-unified-industrial-ui → phase-13-post-processors](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/10), open, Draft, unmerged.
- Latest tested source/test SHA: `2f8a142efc4a0eedb2d62da39de99d1e83a08aa1`.
- Main screen defaults to MACHINE CONTROL: DRO/Jog on the left; G-code source-line reader and 3D viewport together in the center; CAM, generated G-code and WIZARDS / CAD-CAM tabs on the right.
- CAD/CAM is optional and is no longer required to import or preview externally generated G-code.
- File picker accepts `.nc`, `.tap`, `.gcode`, `.ngc`, `.cnc`, `.txt`, and an All files choice; parser input is limited to 20 MB.
- Added `Core/Cam/ExternalGCodeParser.cs`: common ISO-style parsing for compact/spaced words, N/O headers, %, block delete, checksums, nested parentheses and semicolon comments; G0/G1/G2/G3; G17; G20/G21; G90/G91; G90.1/G91.1; G94; G54–G59; G40/G43/G49; G61/G64; common M0/M1/M2/M3/M4/M5/M6/M7/M8/M9/M30; F/S/T/H metadata.
- Supports I/J center-offset and R-radius G2/G3 arcs in G17 XY, tessellated at a default maximum 5-degree angular step. Inch coordinates and feed are converted to mm.
- Source lines and playback are synchronized in both directions. 3D viewport fits programmed XYZ bounds; rapid and feed moves use separate colors.
- Unsupported or malformed syntax is reported with line numbers and the new file is not loaded. Non-zero A is rejected; G18/G19, canned cycles, macros, probing, machine-coordinate moves and G41/G42 are not supported. G54–G59 and G43/G49 are recognized only as metadata: offsets are not applied. M6/T are manual tool metadata only.
- External preview is **not** machine-coordinate verification: no stock, travel-limit, work-offset, tool-length, collision or safe-to-run validation is performed for imported files. No hardware commands are sent.
- Added external parser and machine-control UI tests; existing six swept-volume tests remain. Simulated spindle M3/M5 buttons and feed/spindle override sliders are UI-only.
- Hardened external G-code parsing: contradictory G-code modal groups (motion, plane, units, distance, arc-center distance, feed mode, path control, work coordinate system, cutter compensation, tool-length compensation) now produce line-numbered errors instead of silently relying on word order. Conflicting spindle M3/M4/M5 words in one block are also rejected. Unbalanced parenthesis comments are rejected with line-numbered diagnostics.
- Added a Windows STA-thread WPF startup and interaction smoke test that instantiates the application and main command-center window, verifies the external G-code, 3D viewport, embedded CAD, CAM and generated G-code controls, then exercises Arabic/English direction switching, feed override, simulation-only spindle start/stop and simulated E-STOP/reset handlers. It does not replace manual interactive desktop acceptance.
- Existing embedded CAD, CAM Save/Cancel, generated toolpaths, Phase 11 verification, post-processors and generated G-code preview/export remain in the optional workflows.
- Cutter/holder swept preview remains a piecewise-sampled cylindrical envelope based on Phase 11 frames; 3,000-interval bound, error blocking and A-axis exclusion remain. It is not a Boolean-unioned solid or physical collision certification.
- Push Run #439: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52552712995 — Success.
- PR Run #440: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52552723743 — Success.
- Both tested exact source/test SHA `2f8a142efc4a0eedb2d62da39de99d1e83a08aa1`; **166/166 tests passed**, 0 failed, 0 skipped. Release build had 0 compiler warnings and 0 errors. Windows x64 self-contained publish, JSON validation and artifact upload passed.
- Push artifact ID `18156374209`, size 67,566,997 bytes.
- PR artifact ID `18158615585`, size 67,567,107 bytes.
- The WPF STA smoke test exercises startup, language switching, feed override, simulation spindle controls and simulated E-STOP/reset. It is not a manual desktop acceptance test.
- Manual interactive WPF verification on Windows 10/11 remains outstanding. CI does not prove desktop runtime behavior. This remains a pre-release acceptance item, not a blocker to the user's explicit phase closure.
- No serial, USB, LPT, controller transport, step-pulse or physical machine movement is enabled. Spindle/coolant and override controls are simulation-only.

**Exit gate:** code, tests and automated Windows CI are complete. User explicitly approved closure on 2026-12-29. Manual Windows desktop acceptance remains required before merge/release.

  # Phase 14 — Controller abstraction and offline controller testing

- Create a controller interface separate from UI, CAM, and G-code generation.
- Add a mock/offline controller for connection state, alarms, status, feed hold, reset, and cancellation tests.
- Model connection loss, timeouts, partial responses, and recovery.
- Keep all physical commands disabled by default.
- Do not guess proprietary USB or LPT protocols.

**Exit gate:** controller state behavior is testable offline and cannot bypass the safety layer.

### Phase 14 — Controller abstraction and offline controller testing

<badge color="success">Implementation and automated Windows CI complete — Runs #448 and #449</badge>

- Branch: `phase-14-controller-abstraction`, created from the approved Phase 13.5 head `a3e981fa207661261fdba1ad6638ee6f11a41b75`.
- Report: [Documentation/PHASE-14-REPORT.md](Documentation/PHASE-14-REPORT.md).
- Added Core-layer `IControllerAdapter` for connect/disconnect, status, feed hold and reset, independent of WPF, CAM and G-code generation.
- The interface deliberately excludes jog/move, spindle, coolant, step-pulse and raw-command methods.
- Added deterministic offline mock adapter with connection states, status snapshots, alarm and feed-hold state, one-shot connection-loss/timeout/partial-response faults, reconnect and cancellation handling.
- Added a safety policy whose physical-motion authorization remains hard-disabled throughout Phase 14, even if all prerequisite flags are set.
- Added focused tests for normal and failure states, recovery, cancellation, safety policy and adapter contract.
- No serial, USB, LPT, network or physical controller I/O is implemented. No real movement or physical E-STOP is claimed.
- Final Push Run #448 and PR Run #449 both passed on exact source/test SHA `3d7ce1a47285fc6c2bb573b26b2598e745f116f6`.
- Both runs: **181 passed, 0 failed, 0 skipped**; Release build **0 warnings, 0 errors**; restore, Windows x64 publish, JSON validation and artifact upload passed.
- Push artifact ID `18159031952` (67,576,489 bytes); PR artifact ID `18159387724` (67,576,518 bytes).

**Exit gate:** implementation and Windows CI gates were met; user explicitly approved Phase 14 closure on 2026-12-29. Offline mock success is not hardware verification.

### Phase 15 — GRBL integration (bench-first)

<badge color="success">Implementation and Windows CI complete — Runs #464 and #465</badge>

- Branch: `phase-15-grbl-integration`, created from Phase 14 head `d123bcb4e2c198c63bfe229f10e228b7f0d5c82f`.
- Report: [Documentation/PHASE-15-REPORT.md](Documentation/PHASE-15-REPORT.md).
- Added `IGrblTransport`, isolated `LoopbackGrblTransport`, and a `System.IO.Ports` serial transport whose physical open/read/write methods are hard-disabled in Phase 15.
- Added GRBL protocol parser for status, positions, feed/spindle, pins, acknowledgements, errors, alarms, startup and bracket messages.
- Added real-time `?`, `!`, `~`, Ctrl-X operations and cancellable periodic status polling.
- `$H` is available only as a loopback simulation; physical homing is blocked.
- Standard GRBL 1.1h is X/Y/Z only. A is accepted only in an explicitly declared grblHAL/FluidNC profile with X/Y/Z/A axis order.
- Added parser, profile, loopback and safety-gate tests.
- Push Run #464 and Draft PR Run #465 both passed on exact source/test SHA `5ad3da57982545c43453c385c3dbe5258ee3e175`: **202 passed, 0 failed, 0 skipped**, Release build **0 warnings, 0 errors**, restore/publish/JSON validation/artifact upload all passed.
- Push artifact `18160531924` (67,605,523 bytes); PR artifact `18161475236` (67,605,651 bytes).

**Exit gate:** implementation and automated Windows CI gates are met. User explicitly approved closure on 2026-12-29. No physical I/O or machine movement is enabled.

### Phase 16 — Physical safety architecture and machine bring-up

<badge color="success">User approved closure — CI Run #470 reported successful</badge>

- Branch: `phase-16-physical-safety`, created from `phase-15-grbl-integration` after the user's explicit Phase 15 closure approval.
- Added `Core/Safety/HardwarePermissionGate.cs`: fail-closed authorization requiring verified board/firmware, healthy limit switches and signal, completed homing, healthy independent E-STOP chain, healthy controller link, and explicit operator enable.
- Latched faults deny authorization; emergency stop and signal-loss paths return explicit denial results.
- Added automated policy tests for missing prerequisites, latched faults, E-STOP and signal-loss cases.
- Added [PHASE-16-SAFETY-ARCHITECTURE.md](Documentation/PHASE-16-SAFETY-ARCHITECTURE.md) with conceptual independent E-STOP chain, engineering caveats, pre-flight checklist and fault scenarios.
- Physical serial I/O remains hard-locked. The permission policy is not yet wired to any physical sender and cannot enable movement.
- Actual electrical design, exact machine/board/firmware verification, limit switch commissioning, STO/contactor validation and qualified-person sign-off remain outstanding.

**Exit gate:** Phase 16 implementation and simulation CI were accepted by the user on 2026-12-29 after GitHub Actions Run #470 succeeded. Physical electrical validation and qualified-person sign-off remain outstanding; no physical movement before independent review and sign-off.

### Phase 17 — Calibration, reliability, and quality assurance

<badge color="success">Implementation and Windows CI complete — Runs #478 and #479</badge>

- Branch: `phase-17-calibration-qa`, created from `phase-16-physical-safety` after the user's explicit Phase 16 closure approval.
- Added `Core/Calibration/CalibrationEngine.cs` for linear steps/mm and rotary steps/degree formulas, direction sign, reversal-only backlash correction, finite-value/overflow validation and soft travel bounds.
- Added independent G54–G59 work offset storage and programmed-to-machine coordinate conversion.
- Added homing repeatability range evaluation against an explicit tolerance.
- Added structured UTC diagnostics events, synchronized JSON Lines file logging and an in-memory sink.
- Added deterministic synthetic long-job, pause/resume, alarm, controller-disconnect and power-loss scenarios.
- Added atomic recovery checkpoints with job-fingerprint validation. Restore is inspection-only; automatic motion resume is always denied.
- Added focused tests for calibration formulas, direction, backlash, limits, offsets, repeatability, logging, 100,000-block synthetic runs, faults and recovery.
- No physical calibration, homing, controller setting writes, pulses, spindle operations or real power interruption tests are performed.

- Push Run #478 and Draft PR Run #479 both passed on source/test SHA `884e437954e65c63cdd34972ce438ddbac22da78`.
- Both runs: **236 passed, 0 failed, 0 skipped**, Release build **0 warnings, 0 errors**, restore, Windows x64 publish, JSON validation and artifact upload passed.
- Push artifact ID `18163867827` (67,635,693 bytes); PR artifact ID `18162863786` (67,635,693 bytes).

**Exit gate:** implementation and automated Windows CI are complete. User review/closure pending. Real machine calibration, homing repeatability and measured mechanical compensation remain unverified and require controlled commissioning.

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

**Current work:** Phase 19 is formally closed and PR #24 is integrated into `docs/mach3-architecture-gap-review`. Phase 20 is integrated through PR #27 (merge `151e8ea72b0689f539ab2fda2e2f0597fef2dc6b`); exact-head CI Run #55 and user-referenced Run #95 passed 277/277 with 0 warnings/errors on `16e302845848baf1f4ca8728c2ac51a6dc2bfc88`. Manual Windows desktop acceptance and formal Phase 20 closure remain pending. Phase 21 planning branch `phase-21-motion-planner-4-axis` is created; see `Documentation/PHASE-21-PLAN.md`. `main` remains unchanged.

Latest public preview checkpoint:
- Release: `v1.1.0-preview.1`
- Feature branch: `feature/v1.1-visual-board-selector`
- Exact source/test SHA: `1dc06f385637e1812e50f48d0fb63cb307b57991`
- Windows CI: Run #52837942079 — success.
- Tests: **242 passed, 0 failed, 0 skipped**.
- Build: 0 warnings, 0 errors; Windows x64 self-contained publish and portable preview release succeeded.
- Release ZIP SHA-256: `77cebce44d6b554cd930a7733494923774e50d3df9b5fb526f874c027531026b`.
- PR #23 remains open/unmerged. The release tag is a preview and does not imply a merge into `main`.
- Manual interactive laptop verification of v1.1 remains outstanding.

Implemented baseline:
- Windows WPF/.NET 8 desktop foundation; Arabic RTL and English LTR only.
- Drawing/project management, CAM setup, tool/operation records, deterministic toolpath generation, sampled simulation/verification, constrained G-code generation and Generic Safe/GRBL/Mach3-style post-processors.
- Machine-control UI, external G-code preview, X/Y/Z/A DRO and simulation playback.
- Offline controller abstraction, GRBL protocol parser/loopback, fail-closed safety policy, calibration calculations, work-offset data model, diagnostics and inspection-only recovery checkpoints.
- Visual board selector with read-only COM/USB inventory; no physical controller I/O.

Known G-code limitations before Phase 19:
- `ExternalGCodeParser` is a common ISO-style preview parser, not a unified authoritative interpreter.
- It currently supports G17 XY arcs only; G18/G19 are rejected.
- G54–G59, G43/G49 and G40/G41/G42 are recognized only as metadata or warnings; offsets and compensation are not applied in imported preview.
- Canned cycles, macros, probing, machine-coordinate moves, non-zero A and cutter compensation are unsupported.
- The parser's state is local to one import operation and does not expose a reusable modal-state engine for all application workflows.
- Tool changes remain manual; no M6 execution or hardware output exists.
- Generated G-code validation and imported preview parsing are separate components and do not yet share one semantic interpreter.

Gate 0 reconciliation:
- This roadmap was stale and named Phase 18 / an older 166-test checkpoint as current.
- The verified current preview checkpoint is v1.1.0-preview.1 with 242/242 tests on SHA `1dc06f385637e1812e50f48d0fb63cb307b57991`.
- Phase 18 release records remain historical. v1.1 is a preview branch, not a claim that PR #23 is merged into main.
- Main remains protected. No physical motion, step pulses, controller output, spindle or coolant commands are enabled.

Phase 19 authorized scope:
1. Build one reusable modal G-code state model for units, distance modes, planes, feed modes, motion modes and program state.
2. Implement G17/G18/G19 arc geometry in their correct planes, with strict radius/center and numeric validation.
3. Implement G54–G59 plus G52/G92 offset semantics and apply them consistently to imported preview, DRO/work-machine coordinate display and simulation.
4. Implement G43/G49 tool-length compensation using explicit tool-table/length data and deterministic coordinate transforms.
5. Implement G40/G41/G42 cutter compensation with explicit tool diameter, lead-in/out, plane rules and geometric rejection for ambiguous or unsafe paths.
6. Implement a documented subset of basic drilling cycles (G81/G82/G83 and cancellation G80) with explicit retract/return-plane semantics and expansion to deterministic motion segments.
7. Add comprehensive positive, negative, modal-persistence, unit, plane, offset, compensation, cycle, parser-diagnostic and regression tests.
8. Keep the engine pure/offline. Do not send controller commands or enable physical motion.

Phase 19 exit gate:
- One authoritative interpreter/state engine is used by external import/preview and the simulation path.
- All implemented modal and coordinate transformations are deterministic and tested.
- Unsupported dialect commands are rejected with exact source line diagnostics.
- Tool/offset data must be explicit; no guessed tool length, diameter, stock datum or safe height.
- Windows CI passes on the exact latest branch head with zero warnings/errors and a recorded test count.
- Manual desktop acceptance remains separate from CI; physical hardware remains disabled.

## Phase 17 closure — user approval (2026-12-29)

Phase 17 (`phase-17-calibration-qa`) is formally closed by explicit user approval. CI Runs #478 and #479 both passed on source/test SHA `884e437954e65c63cdd34972ce438ddbac22da78`: 236 passed, 0 failed, 0 skipped; Release build 0 warnings and 0 errors. The tested implementation includes calibration calculations, G54–G59 work offsets, homing-repeatability evaluation from supplied measurements, structured diagnostics, synthetic reliability scenarios, and inspection-only recovery checkpoints. No physical calibration, homing, motor movement, controller setting write, or hardware test was performed. Phase 18 proceeds on its own branch; `main` remains protected and no merge is authorized.


## Phase 17 closure — explicit user approval (2026-12-29)

Phase 17 is formally closed by the user's explicit approval. Windows CI Runs #478 and #479 each passed on source/test SHA `884e437954e65c63cdd34972ce438ddbac22da78`: 236 passed, 0 failed, 0 skipped; Release build 0 warnings and 0 errors. No physical calibration, homing, motor movement, controller setting write or machine test was performed.

## Phase 18 — Documentation, Packaging and Final Release

**Status:** Phases 1–18 formally approved for closure by the user on 2026-12-29; Windows desktop acceptance testing deferred until the user returns home.  
**Branch:** `phase-18-final-release`, based on the approved Phase 17 line after recording closure.  
**Report:** [Documentation/PHASE-18-REPORT.md](Documentation/PHASE-18-REPORT.md)

Added guides: [Installation and Setup](Documentation/INSTALLATION-AND-SETUP.md), [Controller Compatibility Matrix](Documentation/CONTROLLER-COMPATIBILITY-MATRIX.md), [G-code Import and Operation](Documentation/GCODE-IMPORT-AND-OPERATION.md), [Safety and Troubleshooting](Documentation/SAFETY-AND-TROUBLESHOOTING.md), and [Phase 18 Release Notes](Documentation/RELEASE-NOTES-PHASE-18.md).

The Windows workflow now includes this branch, creates a self-contained win-x64 publish, a portable ZIP, and a SHA-256 manifest for the published files and ZIP. CI passed on the final source/workflow checkpoint recorded below; manual Windows runtime acceptance is deferred until the user returns home. The SHA manifest excludes itself by design.

Localization audit: the UI currently supports Arabic (RTL) and English (LTR). German is not included: the current language plumbing is a binary Arabic/English switch across the main and embedded workspaces, not a resource-based locale system. A complete German translation requires a dedicated localization refactor and screen-by-screen review; no partial German support is claimed.

**Release boundary:** physical controller command output and motor movement remain locked. No controller, drive, physical E-STOP, limits, homing, spindle, coolant or machine calibration has been field-tested. The Windows package still requires manual extraction and launch testing on a Windows 10/11 desktop.


### Phase 18 CI verification — 2026-12-29

- Push Run #490: [52575693058](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52575693058) — all steps succeeded.
- Draft PR Run #491: [52575697618](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52575697618) — all steps succeeded.
- Tested source SHA: `4d30ed050fb4db485da824f75715849ea309b1de`; 236 tests passed, 0 failed, 0 skipped; 0 build warnings/errors.
- Windows x64 self-contained publish, JSON validation, portable ZIP, SHA-256 manifest and artifact upload all passed.
- PR artifact ID `18165699895`, 135,332,492 bytes; artifact digest `sha256:a81bbe03566453fd96ae9dbfa8e2d4b0fcc76f4df295a2a4c6c712fd1648922a`.
- Portable ZIP SHA-256: `ec32f648f7b2c27b9617e9b2251a0b742c6032490c9458a7b785806065594861`.
- Executable SHA-256: `95285dfcb9ccf72c9fcfd906ec2b7bb0aa2a0f7ab7fbe6a04b855efbd0a7fb7d`.
- Manual Windows 10/11 launch, language/layout inspection and acceptance remain outstanding. No physical machine test or hardware release is approved.


### Final Phase 18 packaging verification — Runs #493 and #494

- Corrected SHA-256 manifest paths to be relative to the portable ZIP root.
- Push Run #493 [52576291082](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52576291082) and Draft PR Run #494 [52576302036](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52576302036): both succeeded.
- Tested source/workflow SHA: `20d74aff4dcfe9ac247923be72063beb9bb664f3`; 236 tests passed, 0 failed, 0 skipped; 0 warnings and 0 errors.
- Final PR artifact ID: `18167067976`; digest `sha256:99567cc79780c788ebb2f2fa8646d6be1bce39ecd9bcd88bc5a16547897a247f`.
- Portable ZIP SHA-256: `2c59175c73e6f96232ab28d09b99c386b89e895c50d313b62d0ed0ae4786c855`.
- Executable SHA-256: `69b6e1d78ebfb66ed015bbbb8ece8b55820dc13b61db55af322812b24f5d1a5f`.
- Manual Windows 10/11 desktop verification remains the final user acceptance gate. No physical CNC hardware is approved or tested.


### Formal Phase 18 closure and project approval — 2026-12-29

The user formally approved closure of Phase 18 and all project phases 1–18, and authorized integration of the complete phase chain into `main`. The user is traveling and will manually test the Windows package upon returning home. The project is Arabic/English only (Arabic RTL, English LTR); no German language is included.

Release target: `v1.0.0-simulation`, a simulation/preparation release. Physical motor motion and controller command output remain locked. A future `v1.1` hardware-enabled version is only a target for consideration after field testing, independent safety validation, controller/firmware verification, staged commissioning and separate approval; it is not guaranteed by this release.


## Gate 0 — roadmap and release reconciliation (2026-12-31)

**Status:** completed as a documentation-only reconciliation.  
**Evidence:** v1.1.0-preview.1 release, feature branch head `1dc06f385637e1812e50f48d0fb63cb307b57991`, Windows CI Run #52837942079, 242/242 tests, 0 warnings and 0 errors.  
**Safety boundary:** no source behavior, controller profile, machine settings, main branch or hardware state was changed by Gate 0.

## Phase 19 — Unified G-code Interpreter and Coordinate Semantics

**Status:** **COMPLETE — user approved 2026-12-31.** Windows CI Run #68 passed on exact head `af81bffb1d87a783e28996d7995b6a2afb7ed7ad`: 265 passed, 0 failed, 0 skipped; 0 warnings and 0 errors. Self-contained Windows x64 publish, JSON validation and artifact upload passed. [Run #68](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52948963222). See [Phase 19 report](Documentation/PHASE-19-REPORT.md). PR #24 was merged into `docs/mach3-architecture-gap-review`.  
**Planned architecture:** pure Core interpreter and immutable/explicit modal snapshots; parsed blocks produce canonical semantic blocks and transformed motion segments. WPF preview, DRO and simulation consume the same canonical output instead of independently reinterpreting source text.

### Phase 19.1 — Modal interpreter and plane geometry
- Modal persistence for G20/G21, G90/G91, G90.1/G91.1, G17/G18/G19, G0/G1/G2/G3, G93/G94/G95 (only where fully implemented), and program end/pause semantics.
- Plane-correct arcs: XY (G17, I/J), XZ (G18, I/K), YZ (G19, J/K), plus R format with deterministic major/minor arc rules.
- Reject unsupported or contradictory modal groups and invalid arcs with line-numbered diagnostics.

### Phase 19.2 — Work coordinate and local offsets
- G54–G59 work coordinate systems with explicit machine-to-work and work-to-machine transforms.
- G52 local coordinate shift and G92 temporary coordinate offset with documented precedence, cancellation and reset semantics.
- Consistent DRO, viewport and simulation coordinates. Preserve machine coordinates separately from displayed work coordinates.
- Explicit offset persistence and round-trip tests.

### Phase 19.3 — Tool compensation
- G43/G49 tool-length compensation using explicit H/tool-table data; reject missing or ambiguous tool records.
- G40/G41/G42 cutter compensation for supported plane/geometry cases, with explicit tool diameter, lead-in/out requirements, corner handling and self-intersection rejection.
- No silent approximation: unsupported geometry or ambiguous compensation must fail validation.

### Phase 19.4 — Basic canned drilling cycles
- G80 cancel, G81 drill, G82 dwell, G83 peck drill.
- Explicit R plane, Z depth, F feed, P dwell, Q peck and G98/G99 return behavior where defined.
- Expand cycles to canonical linear segments for preview and simulation; reject missing parameters and invalid peck values.

### Phase 19.5 — Integration and acceptance
- Added persisted operator setup for G54–G59 and H/D tool registers; only explicitly enabled WCS entries are passed to the interpreter, and tool registers are added deliberately rather than assumed. External G-code import passes saved setup values into the unified interpreter. Five new setup/persistence/interpreter integration tests are included in the 265-test passing suite (Windows CI Run #68).
- Added persisted 3-axis / 4-axis UI mode; 3-axis hides A DRO and A jog controls, 4-axis restores them. No controller profile or hardware connection is changed.
- Replace duplicated preview parsing with the unified semantic engine.
- Apply transforms before producing display/simulation positions, while retaining source and machine-coordinate metadata.
- Add comprehensive tests for state persistence, block ordering, unit conversion, plane arcs, offsets, compensation, cycles, errors and regression cases.
- Update operator documentation and compatibility notes.
- Run full Windows restore/build/test/publish/JSON validation CI. Record exact head SHA and test results.
- Keep hardware I/O and physical execution disabled.

**Explicit exclusions:** macros/subprogram execution, probing cycles, machine-coordinate G53 execution, automatic tool changing, controller-specific I/O, continuous rotary kinematics and physical motion remain outside Phase 19 unless separately designed and approved.


## Phase 20 — Program Execution (integrated; desktop acceptance pending)

- Branch: `phase-20-program-execution`
- PR #27: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/27 — merged into `docs/mach3-architecture-gap-review`.
- Merge commit: `151e8ea72b0689f539ab2fda2e2f0597fef2dc6b`.
- Exact tested head: `16e302845848baf1f4ca8728c2ac51a6dc2bfc88`.
- Dedicated Phase 20 Windows CI Run #55: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53036272285 — success.
- User-referenced Run #95: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53036272235 — success on the same exact head SHA. Its workflow display name still says Phase 19; the dedicated Phase 20 Run #55 confirms the correct Phase 20 workflow.
- **277 passed, 0 failed, 0 skipped; 0 warnings, 0 errors.**
- Windows x64 self-contained publish, JSON configuration validation and CI artifact upload passed.
- Implemented deterministic simulation execution, Cycle Start, Feed Hold/Resume, Stop/Reset, Single Block including modal-only blocks, M0/M1 behavior, and active/completed/upcoming source-line visual states.
- Engine remains controller-neutral and has no physical controller I/O, USB/Serial/LPT writes, pulses, spindle/coolant outputs, physical motion or physical E-STOP.
- **Manual Windows desktop acceptance and formal user closure remain pending.** This merge is development integration only, not a public release or hardware approval.

## Phase 21 — Motion Planner & Coordinated 4-Axis Kinematics

**Status: COMPLETE — user approved; merged into the development integration branch.** Main remains untouched.

- Branch: `phase-21-motion-planner-4-axis`; PR #28 merged into `docs/mach3-architecture-gap-review`.
- Final tested branch head: `650644655305e4bf3ac941d6981818b94a6fd956`.
- Development integration commit: `0d934b54a81564136b8b2bcb4d60bb6050bfff44`.
- Windows CI Run #110: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53124624791 — 292 passed, 0 failed, 0 skipped; 0 warnings and 0 errors. Self-contained Windows x64 publish, JSON validation and artifact upload passed.
- Implemented independent rotary A planning, explicit radius for simultaneous XYZ+A, 3/4-axis enablement validation, G61/G64 look-ahead, trapezoidal and S-curve profiles, planner-sampled external G-code playback and controlled Feed Hold deceleration/replan.
- Persisted bilingual motion planner settings for X/Y/Z/A.
- Limitations: generated CAM-operation playback still uses the earlier CAM simulation path; full rotary stock-surface kinematics and collision-certified rotary envelopes remain future work.
- Simulation only. No physical I/O, pulses, spindle/coolant outputs, physical E-STOP or physical machine motion. Manual Windows acceptance remains outstanding.

## Phase 20 / Phase 21 management checkpoint — 2026-12-31

- PR #27 merged into the approved development integration branch `docs/mach3-architecture-gap-review`; merge SHA `151e8ea72b0689f539ab2fda2e2f0597fef2dc6b`.
- Phase 20 exact-head source SHA `16e302845848baf1f4ca8728c2ac51a6dc2bfc88`; dedicated Phase 20 Run #55 and Run #95 both succeeded with 277/277 tests, 0 warnings and 0 errors. Run #95 retains a stale Phase 19 workflow display name; Run #55 is the dedicated Phase 20 workflow.
- Phase 20 manual Windows desktop acceptance remains outstanding; integration does not mean formal phase closure or hardware acceptance.
- New branch `phase-21-motion-planner-4-axis` created from the Phase 20 merge commit.
- Phase 21 plan: `Documentation/PHASE-21-PLAN.md`. Planning only; no runtime code.
- Main remains unchanged at `8ead156342a643c2c46b16ea6f7d390903a7b76b`.

## Phase 22 — Machine Configuration & Simulation I/O

**Status: IMPLEMENTED — Windows CI passed; manual Windows acceptance pending.** PR #29 remains open/unmerged against `docs/mach3-architecture-gap-review`. Main remains untouched.

- Branch: `phase-22-machine-config-io`.
- Plan: [Documentation/PHASE-22-PLAN.md](Documentation/PHASE-22-PLAN.md).
- Report: [Documentation/PHASE-22-REPORT.md](Documentation/PHASE-22-REPORT.md).
- 22.0–22.5: versioned machine model, validated virtual Pins/Ports registry, simulated min/max limit monitoring, input-driven homing state machine, simulated spindle and coolant.
- 22.6: Arabic RTL / English LTR Machine Configuration & Virtual I/O Monitor, axis/travel/homing settings, live simulated pin states, spindle/coolant settings, versioned `machineConfiguration` Settings.json section, SettingsValidator and atomic SettingsStore backup.
- 22.7: MachineSimulationCoordinator gates Phase 20 execution and Phase 21 simulation playback/jog. Limit or homing faults latch motion inhibition until explicit Reset after input release. M3/M4/M5 and M7/M8/M9 route to virtual spindle/coolant state only. STOP remains independent from Feed Hold and Reset.
- 22.8: unit, negative safety-boundary, M-code, homing, interlock, persistence and backup tests. Dedicated Windows workflow: [phase-22-windows-ci.yml](.github/workflows/phase-22-windows-ci.yml).
- Windows CI Run #39 passed on latest branch head `1da86a6ab61322a18e91dd70bf657bc875963e72`: 316 passed, 0 failed, 0 skipped; 0 build warnings and 0 build errors. Self-contained win-x64 publish, Settings.json validation, ZIP packaging and artifact upload all succeeded. Run: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53190028127. Artifact ID `18421028098`, size 144,504,207 bytes, digest `sha256:1426ce3fc469be8fe6a2487f3e65084b871340c69c674483510b83ddb31169c9`. Manual Windows acceptance remains outstanding.
- Safety boundary: no USB/Serial/COM/LPT/GPIO/native driver/vendor SDK/controller transport, physical pulses, relays, PWM, VFD, spindle or coolant hardware output. Simulated E-STOP is not the independent physical E-STOP. No physical machine test or safety certification.
- Exit gate: Windows CI Run #39 passed all automated gates on the latest branch head. Manual Windows UI/runtime acceptance remains outstanding. Merge requires explicit user approval.



---

## 2027-01-01 authoritative engineering checkpoint — Phase 23

This section supersedes earlier "current phase" summaries above.

- **Active development branch:** `phase-23-mdi-jog-mpg`
- **Phase 23 PR:** [#30](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/30), base `phase-22-machine-config-io`, open and unmerged.
- **Phase 22 PR:** #29 remains open/unmerged. Phase 23 is based on the Phase 22 feature branch so its implementation remains available for review; do not merge either PR without explicit approval.
- **Protected main:** verified at `8ead156342a643c2c46b16ea6f7d390903a7b76b`. Keep it unchanged absent separate approval.
- **Phase 23 report:** [Documentation/PHASE-23-REPORT.md](Documentation/PHASE-23-REPORT.md).
- **Phase 23 plan:** [Documentation/PHASE-23-PLAN.md](Documentation/PHASE-23-PLAN.md).

### Implemented Phase 23 capabilities
- Thread-safe exclusive motion ownership across Program, MDI, Jog, MPG and Homing.
- Transactional MDI single-block session with modal persistence, current machine/work coordinates, configured WCS offsets and conservative G-code allowlist. Failed parsing/planning or an active motion owner does not mutate modal state.
- Incremental Jog and hold-to-Jog, routed through the Phase 21 planner and Phase 22 machine configuration/interlocks. Continuous Jog advances in short planned segments and stops at a planned rest boundary on release.
- Simulated MPG detents with explicit axis/increment selection, bounded detent count, required Deadman flag and focus-loss/deadman stop behavior. No encoder or hardware input.
- Arabic RTL / English LTR MDI and MPG operator panel, command history and manual STOP.
- MPG axis/increment/detent and continuous-Jog preferences persisted through validated SettingsStore. Deadman is intentionally not persisted.
- Settings validation, MDI transactional tests, continuous Jog tests and MPG preference round-trip tests.

### Exact-head verification
- Tested source head: `a55f3d318441b75ec02d8e045e41636d83dc6669`.
- Windows CI Run #101: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53207080874
- **353 passed, 0 failed, 0 skipped; 0 build warnings; 0 build errors.**
- Windows x64 self-contained publish, Settings.json validation, ZIP packaging, SHA-256 generation and artifact upload all passed.
- Artifact ID `18429135348`, size `144543271` bytes, digest `sha256:ac1084474f87b553d8478785d4f9a0000e74d160fc9457cd951aeea7f7fbd046`, expires 2027-01-31.

### Remaining gates
- Manual visual/runtime acceptance on the user's Windows computer is still outstanding. CI does not replace that test.
- Phase 23 has not been merged or released. No merge is authorized by the CI result.
- Simulation only: no controller transport, encoder hardware, motor pulses, spindle/coolant hardware outputs, physical machine motion or physical E-STOP test. No physical safety certification is claimed.


---

## Latest Phase 23 checkpoint after final operator-interface review — 2027-01-01

- Branch: `phase-23-mdi-jog-mpg`
- Exact source head: `f268cfd5d7864f711f69ea34242694186f81976c`
- PR #30 remains open and unmerged, based on `phase-22-machine-config-io`.
- Protected `main` remains `8ead156342a643c2c46b16ea6f7d390903a7b76b`.
- Final UI review wired hold-to-Jog press/release/lost-capture handling to all eight X/Y/Z/A direction buttons. Mouse capture ensures release outside the button is observed. Focus loss and manual STOP clear the MPG Deadman state and synchronize the DRO/machine-state model.
- Exact-head Windows CI Run #119: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53210656522
- Results: **353 passed, 0 failed, 0 skipped; 0 build warnings; 0 build errors.**
- Windows x64 self-contained publish, Settings.json validation, ZIP packaging, SHA-256 and artifact upload succeeded.
- Artifact ID `18430610550`; size `144543906` bytes; digest `sha256:c2b70bd4aaf4a752db409c0f6fba71bbee90a4bc558a17847e34f4075a56227b`; expires 2027-01-31.
- Manual Windows acceptance remains outstanding. Simulation only; no physical controller or CNC machine was tested.
