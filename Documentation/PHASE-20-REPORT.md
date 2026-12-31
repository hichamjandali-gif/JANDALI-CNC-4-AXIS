# Phase 20 — Program Execution Report

**Status:** Implementation and automated Windows CI checkpoint passed; manual desktop acceptance and user phase closure remain pending.  
**Branch:** \`phase-20-program-execution\`  
**Pull request:** [#27 — Phase 20 deterministic simulation program execution](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/27)  
**Tested source SHA:** \`cf7368d8bf1ba4afccc706df1976d0cb5db4fab0\`

## Implemented

- Added \`Core/Cam/ProgramExecutionEngine.cs\`, a deterministic simulation-only state machine over the canonical moves produced by the Phase 19 interpreter.
- Explicit execution states: Idle, Running, HoldPending, Held, Stopping, Stopped, Completed and Faulted.
- Cycle Start accepts a valid loaded program and prevents duplicate starts.
- Feed Hold is applied at a deterministic simulation update boundary; Resume continues from the preserved move cursor and position without replay.
- Stop is distinct from Feed Hold and is not resumable; Reset returns the loaded simulation to its initial cursor.
- Single Block steps one validated source block at a time, including modal-only blocks. Multi-segment arcs and canned-cycle expansions remain grouped under their originating source line and complete before the next block pause.
- The unified interpreter now preserves validated source-block metadata and M0/M1 markers on each source line.
- M0 pauses unconditionally. M1 pauses only when Optional Stop is enabled; Optional Stop defaults OFF.
- External G-code UI now exposes Cycle Start/Resume, Feed Hold, Stop, Reset, Single Block and Optional Stop M1.
- The external playback path is driven by the execution engine. External preview scrubbing and manual step buttons are disabled while the execution engine is active to prevent cursor desynchronization.
- Active source line is selected from the execution snapshot. Completed lines are shown in green, the active line in amber, and upcoming lines retain the neutral list appearance.
- Arabic RTL and English LTR labels are provided.

## Automated verification

Windows GitHub Actions Run #49:
- URL: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/53036097281
- Exact source SHA: \`cf7368d8bf1ba4afccc706df1976d0cb5db4fab0\`
- **277 passed, 0 failed, 0 skipped**
- Release build: **0 warnings, 0 errors**
- Self-contained Windows x64 publish: passed
- JSON configuration validation: passed
- Windows x64 CI artifact upload: passed
- Artifact ID: \`18358753808\`
- Artifact size: \`72,175,422\` bytes
- Artifact digest: \`sha256:ffe83e1be7fa971dc805309446b68f7aa41f9e27d8da28a47122b69232076653\`

## Safety boundary and limitations

This phase remains software simulation only. It adds no physical controller transport, serial/USB/LPT writes, motor pulses, spindle/coolant outputs, physical motion, or physical E-STOP function. Feed Hold and Stop do not model certified physical deceleration or stop distance. No real CNC machine or hardware controller has been tested.

Manual Windows 10/11 desktop acceptance, including visual inspection of the control layout and line-state colors on the target laptop/DPI settings, remains outstanding. The CI artifact is a test artifact, not a public release. PR #27 remains a draft and is not merged. The \`main\` branch remains unchanged at \`8ead156342a643c2c46b16ea6f7d390903a7b76b\`.

## Next gate

Review the Windows build on the user's desktop, verify Cycle Start, Feed Hold/Resume, Stop/Reset, Single Block, M1 enabled/disabled, active/completed line colors and Arabic/English layout. Only after that review should Phase 20 be formally closed or a release/merge be considered.
