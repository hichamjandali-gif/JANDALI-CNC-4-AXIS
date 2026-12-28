# Phase 11 — Toolpath Simulation, Swept-Volume Verification & Collision Safety

**Status:** Implementation in progress; CI fixes are being applied and the final push/PR verification gates are not yet green.  
**Branch:** phase-11-toolpath-simulation  
**Exact base commit:** 796654c92d46425871d7c395c52ffe4a61b3101f (Phase 10 handover commit)  
**Target/base PR branch:** phase-10-toolpath-generation  
**Draft PR:** [#7](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/7)

## Implemented on the working branch so far

### Pure-core simulation
- Added deterministic interpolation frames for generated toolpath segments, including XYZ and explicitly supplied indexed A coordinates.
- Added separate feed and rapid distance/time totals, total estimated duration, and A-axis angular travel accounting.
- Added configurable linear and angular interpolation resolution.
- Added finite-coordinate, feed-rate, stock datum and dimensions validation.
- Added stock XY swept cutter checks using conservative capsule axis-aligned bounds along each straight segment; toolpath arcs are already represented by sampled straight segments by Phase 10.
- Added cutting/flute-length and stock-depth checks.
- Added optional holder/collet diameter, length and flute-to-holder offset. Holder dimensions are required for a holder-collision conclusion; missing geometry is reported as Warning, not silently treated as clear.
- Added rapid-through-stock detection. Controlled Retract moves are accounted as feed moves and are not incorrectly classified as G0-equivalent rapids.
- Added optional machine X/Y/Z/A travel limits. Missing limits are warnings; incomplete or invalid configured limits are errors.
- Added structured Error / Warning / Pass findings.

### WPF preview and playback
- Added a separate bilingual WPF simulation window opened from the drawing workspace.
- Displays the stock outline, work-origin marker, path segments and current tool marker.
- Distinguishes rapid/retract (blue), lead-in/out (purple) and cutting (orange).
- Adds Play/Pause, step backward/forward, progress scrubber, playback speed, and live XYZ/A coordinate display.
- Allows explicit entry of machine axis limits, holder dimensions and rapid rate before re-verification.
- Drawing workspace accepts an optional explicit indexed A angle; no continuous rotary kinematics are inferred.

### Tests
- Added tests for rapid movement through stock, cutter radius at stock edges, flute-length overrun, feed/rapid distance and time, deterministic playback frames, missing holder/travel-limit warnings, A travel-limit violations, holder collision, controlled retract classification and invalid machine limits.
- A first CI attempt exposed two test-construction compiler errors and an existing xUnit collection-count analyzer warning. The test constructors and warning have been corrected on this branch. The first attempt is not an acceptance run.

## CI evidence — in progress

- Initial push Run #154: [workflow run](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52411638078) — failed at Release build due two target-typed new() test compile errors; one pre-existing xUnit analyzer warning also surfaced. Fixes were committed afterward.
- Follow-up push Run #164: [workflow run](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52411817382) — in progress at the time of this report update. Its checked-out SHA is the preceding branch revision, not the current final head.
- The branch workflow was updated to include Phase 11 push events and Phase 10 as a PR base filter. Note: GitHub evaluates pull_request trigger filters from the base branch workflow version. Phase 10's existing workflow does not yet list Phase 10 as a pull_request base, so a PR-event run may require a workflow-trigger adjustment on the base branch. No such base-branch change has been made; main and Phase 10 are being preserved.

## Safety and known limitations

- 100% software simulation only. No G-code, postprocessor, serial, USB, LPT, spindle, motor or physical motion commands.
- Swept cutter XY verification uses conservative capsule bounds and interpolation samples. It may report conservative false positives near rectangular corners; it is not a certified physical collision model.
- Phase 10's arcs are tessellated into line segments before simulation; exact analytic arc-volume intersection is not claimed.
- Holder collision verification is only available when holder geometry is explicitly entered.
- Machine travel checks require operator-supplied travel limits; absent limits produce warnings.
- A-axis remains explicit indexed-angle planning only. No continuous rotary interpolation, rotary stock transform or wrap machining is implemented.
- No stock-removal/material simulation or physical machine safety certification is provided.
- Manual Windows 10/11 runtime verification remains required.

## Acceptance gate

Phase 11 is **not complete** until:
1. The latest branch head has successful Windows push CI and a successful PR CI result, both matching the final source/workflow SHA.
2. All unit tests pass with no compiler or analyzer warnings.
3. Release build, self-contained Windows x64 publish, configuration validation and artifact upload pass.
4. The report and roadmap record exact final run IDs, head SHA, test counts and artifact details.
5. The user reviews the phase. The draft PR must remain unmerged unless explicitly approved.
