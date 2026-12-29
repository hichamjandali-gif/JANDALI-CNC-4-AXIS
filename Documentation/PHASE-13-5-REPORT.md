# Phase 13.5 — Industrial Unified Command Center UI

**Current status:** Implementation and automated Windows CI are complete, including the sampled cutter/holder swept-volume viewport. Manual interactive WPF verification on Windows 10/11 and the user's explicit phase review remain outstanding. Phase 14 has not started.

- Feature branch: `phase-13-5-unified-industrial-ui`
- Phase 13 base branch: `phase-13-post-processors`
- Exact Phase 13 base commit: `bf979c99483c5282c188d43bd023e6f7e456e2c4`
- Current executable source SHA tested by CI: `31079d9a6ea74ec1c364d24d7bb96575b2925fd2`
- Draft PR #10: [phase 13.5 pull request](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/10) — open, Draft, unmerged.

## 1. Unified command center

- Industrial three-column WPF shell, simulated X/Y/Z/A DRO and jog, profile selection, Arabic RTL / English LTR, and simulated E-STOP.
- Embedded editable 2D CAD workspace with project open/save/recovery, geometry tools, grid/snap, units and undo/redo.
- Embedded Phase 11 simulation playback, travel-limit verification inputs, optional holder dimensions and required measured rapid-rate input.
- Embedded CAM Setup editor with deep-copy working copy and Save/Cancel behavior.
- Embedded G-code preview/export with post-processor selection, validation and synchronized simulation/code-line selection.
- Native WPF 3D viewport with proportional ProjectStock, simulation-reviewed path ribbons and approximate voxel stock-removal visualization.
- Project edits invalidate stale path, simulation and G-code state. Phase 11 Error findings block playback and the command-center G-code workflow.

## 2. Cutter and holder swept-volume visualization

Implemented in `Core/Cam/ToolpathSweptVolumeBuilder.cs` and `Application/MainWindow.xaml.cs`.

- The builder consumes the exact Phase 11 `SimulationFrame` sequence. Each adjacent sampled position produces a connected swept-cylinder interval, rather than a collection of unrelated current-position cylinders.
- Linear moves are swept interval by interval. Arc moves use the simulator's interpolated arc frames, so the preview follows the arc rather than its endpoint chord.
- Cutter dimensions come from the selected operation's actual `ProjectTool` (diameter and cutting length). Holder geometry is added only when explicit holder diameter, holder length and tool stickout are supplied.
- Each operation resolves its own ToolId, so a tool change switches the dimensions used for subsequent sweep intervals.
- Rapid/retract, lead-in/lead-out and cutting cutter envelopes use separate colors; the holder envelope is shown separately.
- A maximum of 3,000 preview intervals bounds viewport mesh generation. If the limit is reached, the UI reports that the preview was truncated.
- Any Phase 11 simulation Error blocks the swept preview. Any non-zero A-axis motion is explicitly rejected by this XYZ-only preview; A-axis is not presented as simulated.

**Geometric limits:** this is a piecewise-sampled swept envelope of cylindrical cutter/holder approximations. Arc fidelity follows the Phase 11 interpolation step. It is not a Boolean-unioned watertight machining solid, does not model flute/tooth geometry, and is not a physical collision certificate. The separate stock-removal view remains an approximate voxel visualization. Non-zero A-axis swept geometry is unsupported.

## 3. Tests added

Added `Tests/ToolpathSweptVolumeBuilderTests.cs` covering:
1. Linear movement and connected interval continuity.
2. Arc sampling following the interpolated curve rather than the chord.
3. Explicit rejection of non-zero A-axis motion.
4. Blocking the preview when simulation verification contains Errors.
5. The 3,000-interval preview bound and truncation flag.
6. Tool changes preserving the correct operation-to-tool mapping.

Updated the industrial UI contract test to verify that the command center calls the swept-volume builder and creates connected cutter and optional holder meshes.

## 4. Final automated Windows CI

Both final workflows tested the same exact source SHA: `31079d9a6ea74ec1c364d24d7bb96575b2925fd2`.

- Push Run #351: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52533115788) — Success.
- PR Run #352: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52533124819) — Success.
- Unit tests: **148 passed, 0 failed, 0 skipped** in both runs.
- Release build: **0 compiler warnings, 0 errors**.
- Self-contained Windows x64 publish: passed.
- JSON configuration validation: passed.
- Artifact upload: passed.

### Windows x64 artifacts

- Push artifact ID `18150241592`, size `67,546,277` bytes; SHA-256 `3a7572f97326fb2cd4e4f6a3d74e2a119decba3786d9a241f3dc817ff5a5cb39`.
  - [Download from Push Run #351](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52533115788/artifacts/18150241592)
- PR artifact ID `18149042940`, size `67,546,203` bytes; SHA-256 `0ee30215fe3de26ba3bbb3ef464c636fe1eb68f7948a28a5fc06326fabd6004b`.
  - [Download from PR Run #352](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52533124819/artifacts/18149042940)

## 5. Remaining acceptance gate

Automated code/build/test gates are met. The following still must happen before Phase 13.5 is closed:

1. Launch the Windows x64 build on a Windows 10/11 desktop and manually exercise CAD edit/open/save, CAM Save/Cancel, toolpath generation/playback/scrubbing, G-code preview/export, Arabic/English RTL/LTR, 3D orbit/zoom, stock-removal and swept-volume display.
2. Fix any runtime-only issues found and rerun CI on the final source.
3. The user reviews the results and explicitly approves closure.

The WPF application has **not** been manually launched or interactively tested on a Windows desktop in this work session. CI build success is not represented as a desktop runtime test.

## 6. Hardware and safety boundary

- No serial, USB, LPT, controller transport, spindle, motor, step-pulse or physical machine movement is implemented.
- E-STOP remains simulated and is not a physical emergency-stop circuit.
- No board profile is promoted to hardware-verified status.
- Phase 14 Controller Abstraction has not started.

**Disposition:** Phase 13.5 is ready for manual Windows acceptance and user review, but is not yet closed. PR #10 remains Draft/open/unmerged. Do not merge it, modify `main`, or start Phase 14 before the user's explicit approval.
