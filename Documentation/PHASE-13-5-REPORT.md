# Phase 13.5 — Industrial CNC Machine-Control Workflow

**Current status:** The primary machine-control workflow, external G-code importer, playback/source-line synchronization, 3D path preview, optional CAD/CAM wizard area, and sampled cutter/holder swept-volume preview are implemented. Final Push and PR CI both pass. The user explicitly approved Phase 13.5 closure on 2026-12-29. Manual interactive WPF acceptance on a Windows 10/11 desktop remains a separate pre-release requirement. Phase 14 proceeds on its own branch.

- Feature branch: `phase-13-5-unified-industrial-ui`
- Phase 13 base branch: `phase-13-post-processors`
- Phase 13 base commit: `bf979c99483c5282c188d43bd023e6f7e456e2c4`
- Latest application-source SHA: `8c451e06555fc47862c2983e5974f4da94fd68a6` (modal-conflict and balanced-comment guards).  
- Latest tested branch/source-and-test SHA: `2f8a142efc4a0eedb2d62da39de99d1e83a08aa1`.
- Draft PR #10: [phase 13.5 pull request](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/10) — open, Draft, unmerged.
- `main` is unchanged.

## 1. Product workflow correction — machine control first

The primary window now opens directly into **MACHINE CONTROL**:
- Left side: X/Y/Z/A DRO, Jog, zeroing, simulated E-STOP, and simulation-only spindle/feed override controls.
- Main center: external G-code source-line reader and 3D path viewport together, with Play, Step Back, Step Forward and a progress slider.
- Right side: optional CAM, generated G-code/post-processor and WIZARDS / CAD-CAM tabs.
- CAD/CAM drawing and setup are optional workshop tools; they are no longer required to import or preview an externally generated G-code program.
- Selecting a source line seeks the playback preview to that source line. Playback also selects and scrolls the source line as the simulation advances.
- Feed and spindle values are read from modal G-code state. The override sliders and M3/M5 buttons are **simulation-only UI controls** and do not send any physical command.

## 2. External G-code import

Implemented in `Core/Cam/ExternalGCodeParser.cs` and `Application/MainWindow.xaml.cs`.

The file picker accepts:
- `.nc`
- `.tap`
- `.gcode`
- `.ngc`
- `.cnc`
- `.txt`
- Also allows selecting another extension through “All files”; the parser still validates the contents.

Parser behavior:
- Handles common whitespace and compact word formatting, N sequence numbers, O program headers, percent delimiters, checksums after `*`, semicolon comments, nested parenthesis comments and block-delete prefix.
- Handles common modal motion and units: G0/G1/G2/G3, G17, G20/G21, G90/G91, G90.1/G91.1, G94, G54–G59, G40/G43/G49 and G61/G64.
- Handles common M-code metadata: M0/M1/M2/M3/M4/M5/M6/M7/M8/M9/M30; F, S, T and H words.
- Converts inch coordinates and feed rates to millimeters for the viewport.
- Linear moves are shown as connected path segments. G2/G3 arcs in the G17 XY plane are tessellated into connected segments, supporting I/J center offsets and R radius form. Arc interpolation is capped at a 5-degree angular step by default.
- Source lines are retained and synchronized with playback.
- Files larger than 20 MB are rejected by the UI before parsing. Parser compatibility warnings are displayed in the machine-control status area.

### Compatibility boundary — important

The accepted extensions do **not** imply that every proprietary dialect or every command emitted by every version of ArtCAM, Fusion 360, Aspire, VCarve, SolidWorks CAM, Mastercam, PowerMill, SheetCam or JandaliHcam-PRO is supported without qualification. There is no universal G-code dialect.

The parser accepts a broad common ISO-style subset and is deliberately explicit where semantics are not implemented:
- Non-zero A-axis motion is rejected; this external preview is XYZ only.
- G18/G19 arcs are rejected; only G17 XY arcs are tessellated.
- Canned cycles, macros, probing, machine-coordinate moves, and unknown G/M/word syntax are rejected rather than guessed.
- Cutter compensation G41/G42 is not accepted.
- G54–G59 work-coordinate selection and G43/G49 tool-length compensation are recognized as metadata with warnings, but their offsets are **not applied** to the displayed path.
- M6 and T words are retained as operator/manual-tool-change metadata only; no automatic tool change is performed.
- Coolant and pause commands are source metadata only; no output is sent.
- The viewport maps the programmed XYZ coordinates to a fitted preview volume. It does not claim machine-coordinate accuracy, stock-bound verification, tool-length correction, collision checking or safe-to-run status.

If a file contains unsupported or malformed commands, the UI shows line-numbered parser errors and does not replace the currently loaded program. It does not silently skip an unknown command and pretend the program is valid.

## 3. Existing CAD/CAM and generated-program workflow

- Editable 2D CAD project workspace, project open/save/recovery and drawing tools remain available in the optional Wizards tab.
- CAM Setup retains its working-copy Save/Cancel workflow.
- Internal toolpath generation, Phase 11 simulation verification, post-processor selection, generated G-code preview and export remain available.
- Project edits continue to invalidate stale generated toolpaths and verification.
- External G-code preview is independent of the internal CAD/CAM generator and does not require an active project.

## 4. Cutter/holder swept-volume preview

Implemented in `Core/Cam/ToolpathSweptVolumeBuilder.cs` and `Application/MainWindow.xaml.cs`.

- Uses Phase 11 simulation frames to build connected sampled cylindrical cutter/holder envelopes.
- Linear movement is represented interval-by-interval; arc motion follows the simulator's interpolated frames.
- Per-operation ToolId mapping preserves tool changes.
- Rapid/retract, lead and cutting envelopes are visually distinguished.
- Optional holder geometry requires explicit measured holder diameter, length and tool stickout.
- Preview is capped at 3,000 intervals; truncation is disclosed. Simulation Errors block this preview. Non-zero A-axis motion is rejected.
- This remains a piecewise-sampled cylindrical envelope, not a Boolean-unioned watertight solid, flute/tooth model or physical collision certificate. The separate stock-removal preview remains approximate voxel visualization.

External G-code preview does not create cutter/holder swept solids because an external program may not supply a trusted tool table, holder geometry, work offsets or verified stock setup.

## 5. Added and updated tests

Added `Tests/ExternalGCodeParserTests.cs` for:
1. Common CAM formatting, comments, sequence numbers and modal commands.
2. Inch-to-mm coordinate and feed conversion.
3. I/J and R arc tessellation and continuity.
4. Nested comments, block-delete, checksums and absolute arc centers.
5. Rejection of unknown commands, canned cycles and non-zero A-axis movement.
6. Rejection of malformed arc geometry.
7. T/M6/G43 tool metadata handling without physical execution.
8. End-of-file preview with a missing M2/M30 warning.
9. Conflicting G-code modal groups (motion, plane, units, distance mode, arc-center mode, feed mode, path control, work coordinate system, cutter/tool-length compensation) are rejected with line-numbered errors.
10. Conflicting spindle M3/M4/M5 commands in one block are rejected rather than applying source-order state silently.
11. Unbalanced opening or closing parenthesis comments are rejected with a line-numbered diagnostic; semicolon comments are handled without interpreting parentheses after the semicolon.
12. Existing nested-parenthesis comment support remains covered.
13. Added a Windows STA-thread WPF startup and interaction smoke test that instantiates the application and main command-center window, verifies the external G-code reader, 3D viewport, embedded CAD workspace, CAM setup and generated G-code preview controls, then exercises Arabic/English direction switching, feed override, simulated spindle start/stop and simulated E-STOP/reset event handlers.

Updated `Tests/IndustrialUiContractTests.cs` to assert:
- Machine control is the default/primary workspace.
- External G-code import and source-line list share the primary screen with the 3D viewport.
- CAD/CAM is hosted in the optional Wizards tab.
- File extensions are exposed in the import filter.
- Spindle and feed override controls are clearly simulation-only.

The existing six swept-volume tests remain.

## 6. Final automated Windows CI

The Windows workflow uses current Node 24-compatible actions:
- `actions/checkout@v7.0.1`
- `actions/setup-dotnet@v6.1.0`
- `actions/upload-artifact@v7.0.2`

The latest application-source and UI-test changes were validated on the same SHA, `2f8a142efc4a0eedb2d62da39de99d1e83a08aa1`:
- Push Run #439: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52552712995) — Success.
- PR Run #440: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52552723743) — Success.
- Unit tests: **166 passed, 0 failed, 0 skipped** in both runs.
- Release build: **0 compiler warnings, 0 errors**.
- Self-contained Windows x64 publish, JSON configuration validation and artifact upload all passed.
- Push artifact ID `18156374209`, 67,566,997 bytes.
- PR artifact ID `18158615585`, 67,567,107 bytes.

The Windows STA-thread WPF smoke test now exercises event handlers for language direction switching, feed override changes, simulation-only spindle start/stop, and simulated E-STOP/reset, in addition to constructing the primary command center and embedded controls. It does not replace manual interactive desktop acceptance: it does not verify physical screen rendering quality, actual mouse/keyboard input, long-running playback or behavior on the user's own Windows 10/11 machine.

The preceding runs #435/#436 validated the initial WPF construction smoke test. The latest #439/#440 runs include the added event-handler assertions.

## 7. Remaining acceptance gate

Automated source/build/test/publish gates are met. Before Phase 13.5 is closed:
1. Launch the Windows x64 application on a Windows 10/11 desktop.
2. Manually load representative files from several CAM post-processors and verify parser warnings/errors, G-code line selection, step/playback and the 3D preview.
3. Manually test generated-project workflows: CAD edit/open/save, CAM Save/Cancel, internal toolpath generation/playback, G-code preview/export, Arabic/English RTL/LTR, 3D orbit/zoom and swept-volume display.
4. Fix any runtime-only issues and rerun CI on the final source.
5. Obtain the user's explicit review and approval to close Phase 13.5.

The WPF application has **not** been manually launched or interactively tested on a Windows desktop in this work session. CI build success is not a desktop runtime test.

## 8. Hardware and safety boundary

- No serial, USB, LPT, controller transport, step-pulse or physical machine movement is implemented.
- Spindle M3/M4/M5, coolant and feed/spindle override controls are simulation/UI only; no hardware commands are sent.
- E-STOP remains simulated and is not a physical emergency-stop circuit.
- No board profile is promoted to hardware-verified status.
- Phase 14 Controller Abstraction has not started.

**Disposition:** The revised machine-control workflow and external G-code preview are implemented and pass CI. The user explicitly approved closure of Phase 13.5 on 2026-12-29. Manual Windows acceptance remains a pre-release requirement. PR #10 remains Draft/open/unmerged. Do not merge it or modify `main` without explicit user approval.
