# Phase 11 — Toolpath Simulation, Swept-Volume Verification & Collision Safety

**Status:** Implementation and automated Windows CI complete — Push Run #184 and PR Run #185 both succeeded on the exact final source/workflow head. Manual Windows desktop runtime verification remains outstanding.  
**Branch:** phase-11-toolpath-simulation  
**Exact base commit:** 796654c92d46425871d7c395c52ffe4a61b3101f (Phase 10 handover commit)  
**Base PR branch:** phase-10-toolpath-generation  
**Draft PR:** [#7](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/7), open and unmerged  
**Final tested source/workflow SHA:**  c429d5801c52b9a5246e321c6e9de56ba042cd3e

## 1. Pure-core deterministic simulation

- Added deterministic segment interpolation frames for XYZ and explicitly indexed A-axis positions.
- Added separate feed and rapid distance/time totals, estimated total time, and A-axis angular travel in degrees.
- Linear interpolation resolution is configurable in core options; rotary interpolation uses an explicit angular resolution.
- Simulation validates explicit stock dimensions, work origin, CAM setup, tool geometry and finite move data.
- Controlled Retract is classified as a feed move, not a G0-equivalent rapid.
- No controller, G-code, serial, USB, LPT, spindle, motor or UI API is referenced by the pure-core simulator.

## 2. Swept-volume and collision verification

- Cutter radius is swept along each straight segment using conservative capsule axis-aligned bounds; XY stock-edge checks are not limited to endpoints.
- Rapid segment volume is checked against stock XY and Z volume; rapid moves intersecting stock produce fatal Error findings.
- Cutting depth is checked against the tool's explicit cutting/flute length and stock bottom.
- Holder/collet checks use explicit holder diameter, holder length and tool stickout (tip-to-holder distance). Stickout shorter than flute length is rejected.
- Holder swept envelope is checked along the full segment using conservative bounds.
- Optional machine X/Y/Z travel limits and A-axis limits are checked. Missing limits produce Warning findings; incomplete or invalid configured limits produce Error findings.
- Verification results are classified as Error, Warning or Pass. Missing holder geometry is never treated as proof of clearance.

## 3. WPF preview and playback

- Added a bilingual WPF simulation window opened from the 2D drawing workspace.
- Displays the stock outline, work-origin marker, path segments and current tool marker.
- Color legend: Rapid/Retract blue, Lead-in/Lead-out purple, Cutting orange, Origin green, Tool yellow.
- Includes Play/Pause, step backward/forward, progress scrubber, playback speed, and current XYZ/A coordinates.
- Includes operator-entered machine travel limits, holder diameter/length, tool stickout and rapid rate for re-verification.
- Drawing workspace accepts an optional explicit indexed A angle. Continuous rotary kinematics and wrap machining are not inferred.

## 4. Tests

The Phase 11 test file contains 12 focused tests covering:
- Rapid segment passing through stock.
- Cutter radius crossing stock boundaries.
- Cutting depth exceeding flute length.
- Holder/collet collision.
- Tool stickout shorter than flute length.
- Controlled retract classification.
- Incomplete machine limits rejected.
- A-axis travel limit violation.
- A-axis interpolation and angular time estimate.
- Feed/rapid distances and time calculations.
- Deterministic step-by-step simulation frames.
- Warnings when holder geometry and machine limits are missing.

**Total repository unit tests:** 89 passed, 0 failed, 0 skipped.

## 5. Final Windows CI evidence

Both final runs tested the same source/workflow SHA: c429d5801c52b9a5246e321c6e9de56ba042cd3e.

- Push Run #184: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52412181954) — Success.
- Pull Request Run #185: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52412187794) — Success.
- Release build: succeeded with **0 compiler warnings and 0 errors**.
- Unit tests: **89 passed, 0 failed, 0 skipped**.
- Self-contained Windows x64 publish: passed.
- JSON configuration validation: passed.
- Artifact upload: passed.

### Windows x64 artifact

- Name: JANDALI-CNC-4-AXIS-Windows-x64
- Push artifact ID: 18099481099
- Size: 67,495,824 bytes
- SHA-256: 77c04cd51feb80ff9f449c33502a2d89ffd880e200c2f436a2418af769f0a53c
- Artifact is available from the Run #184 page under Artifacts.

## 6. Known limitations and safety boundary

- This phase is 100% software simulation. No G-code, postprocessor, serial/USB/LPT, spindle, motor or physical motion commands are present.
- Phase 10 represents arcs as sampled line segments; Phase 11 checks those segments, not exact analytic arc surfaces.
- Swept collision bounds are conservative axis-aligned envelopes. They may report false positives near rectangular corners and are not a certified physical collision model.
- Holder collision verification requires explicit holder geometry and tool stickout. Missing holder geometry produces a warning.
- Machine travel verification requires operator-supplied travel limits. Missing limits produce warnings.
- A-axis is limited to explicit indexed-angle planning; continuous rotary interpolation, rotary stock transforms and wrap machining are not implemented.
- No stock-removal/material simulation or physical machine safety certification is provided.
- Manual Windows 10/11 desktop runtime verification remains outstanding.

## 7. Repository state and acceptance

- Phase 11 branch is based directly on Phase 10 commit 796654c92d46425871d7c395c52ffe4a61b3101f.
- PR #7 targets phase-10-toolpath-generation, remains Draft/open/unmerged.
- main remains untouched at 4ab52606be96df95768b98e957ab270a10cbcfef.
- Phase 10 base branch remains at 796654c92d46425871d7c395c52ffe4a61b3101f.
- Automated implementation and CI exit gates are met. Manual desktop runtime checks remain a separate pre-merge/release requirement.
- Do not merge PR #7 or modify main without explicit user approval.
