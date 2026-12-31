# Phase 19 — Unified G-code Interpreter and Coordinate Semantics

**Status:** Core implementation and operator setup UI delivered on the independent Phase 19 branch; final exact-head Windows CI and user desktop acceptance remain pending.  
**Base:** Gate 0 reconciliation checkpoint on `docs/mach3-architecture-gap-review`.  
**Branch:** `phase-19-unified-gcode-interpreter`.  
**Safety:** Pure offline interpretation and visualization only. No controller transport, step pulses, spindle/coolant outputs or physical movement.

## Gate 0 reconciliation

The roadmap previously contained a stale Phase 18 / 166-test handover. It is now reconciled to the current preview release:
- `v1.1.0-preview.1`
- source/test SHA `1dc06f385637e1812e50f48d0fb63cb307b57991`
- Windows CI Run #52837942079
- 242 passed, 0 failed, 0 skipped; 0 warnings, 0 errors.
- PR #23 remains open/unmerged; `main` remains unchanged.

## Implementation delivered on the Phase 19 branch so far

### Unified Core interpreter
- Added `Core/Cam/UnifiedGCodeInterpreter.cs`.
- Added modal snapshots for units, absolute/incremental mode, arc-center mode, plane, motion, work coordinate system, cutter compensation, tool-length compensation, feed mode, canned cycle, local/G92 offsets and spindle state.
- Added a compatibility facade: `ExternalGCodeParser` now delegates to the unified interpreter. The old independent external-preview parser implementation has been removed.
- The interpreter produces canonical preview moves in transformed machine-space millimetres. Existing external preview and simulation frames consume these moves, so work-coordinate transforms affect the rendered path and simulated DRO frames.

### Modal and geometric semantics
- G20/G21, G90/G91, G90.1/G91.1.
- G17/G18/G19 plane-aware G2/G3 arcs with I/J, I/K, J/K and R forms.
- G54–G59; G54 defaults to zero. G55–G59 require explicit offsets through `UnifiedGCodeOptions.WorkOffsets`.
- G52 local offsets and G92/G92.1 temporary offsets.
- G43 Hn/G49 using explicit tool-length register data.
- G40/G41/G42 with explicit D register diameter data, simple G17 linear compensation, generated lead-in and explicit G40 lead-out. Arc compensation and complex contour joins are rejected/not certified.
- G80/G81/G82/G83 drilling cycles in G17, including R/Z/F, P dwell, Q peck and G98/G99 return behavior. G83 is bounded to 100,000 peck segments. G82 dwell is retained as metadata/warning and not included in timing.
- G93/G95 are rejected until inverse-time and units-per-revolution feed semantics are implemented. G94 is the supported feed mode.
- Non-zero A is rejected. M6/T remains manual metadata. Coolant is metadata only.

### Tests
- Added `Tests/UnifiedGCodeInterpreterTests.cs` for modal persistence, plane arcs, work offsets, G52, G92, tool-length compensation, cutter compensation, drilling cycles, missing offsets/registers, and malformed/conflicting commands.
- Updated `Tests/ExternalGCodeParserTests.cs` to validate the unified interpreter behavior.
- Full-suite baseline before Phase 19: 242 tests.
- A first CI run exposed a missing shared result contract after parser extraction; that was corrected.
- A subsequent CI run exposed a definite-assignment issue in the arc branch; that was corrected.
- A later run exposed two test expectation mismatches (G83 segment count and wording of the M6 diagnostic); both tests were corrected. The latest exact-head CI run is still required before reporting a pass.

## Operator setup and axis-mode integration

- Added a bilingual Work Offsets / Tool Table dialog. G54–G59 each expose X/Y/Z values in millimetres; tool rows expose H length and D diameter in millimetres.
- Settings are stored in the per-user `%LOCALAPPDATA%/JandaliCnc4Axis/Settings.json` file through the existing atomic settings store and backup mechanism. The bundled defaults remain untouched.
- External G-code import now builds `UnifiedGCodeOptions` from the saved WCS and tool tables, so G54–G59 and G43/G41/G42 registers are passed directly into the unified interpreter before preview/simulation frames are created. Settings changed after a file is already loaded apply on the next import.
- Added a persistent 3-axis / 4-axis UI mode. 3-axis hides A DRO and A jog controls; 4-axis restores them. It changes only the simulation UI/active axis list, not board profiles or hardware state.
- Added validation for finite WCS values, unique tool numbers, and non-negative finite H/D registers, plus unit tests for JSON round-trip and axis selection.

## Remaining Phase 19 work / limitations

1. Confirm the latest exact branch head passes Windows Release build, full test suite, publish and JSON validation with zero warnings/errors.
2. Add/verify an operator-facing, persisted work-offset and H/D tool-register configuration path. The current MainWindow external import uses default G54 zero; non-default WCS and tool compensation data are supported by the Core API but are not yet exposed as an editable UI setup screen.
3. Review G41/G42 geometry and G40 lead-out against more complex contours. Current implementation is deliberately limited to simple G17 linear segments and is not equivalent to a full industrial cutter-compensation planner.
4. Add more regression cases for offset precedence, G92 partial-axis updates, G98/G99 repeated cycles, invalid R/Z ordering and feed-mode errors.
5. Update Arabic/English operator guidance and create a review PR targeting the Gate 0 documentation branch.
6. Obtain user review and manual Windows desktop acceptance. CI does not prove interactive desktop behavior.

## Explicit non-goals

No macros/subprogram execution, probing cycles, G53 machine-coordinate execution, automatic tool changing, continuous rotary kinematics, controller-specific I/O, physical machine execution or safety certification.
