# Phase 19 — Unified G-code Interpreter and Coordinate Semantics

**Status:** Unified interpreter, persisted WCS/tool setup dialog, and 3-axis/4-axis UI mode are implemented on the independent Phase 19 branch. Final exact-head Windows CI and user desktop acceptance remain pending.  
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
- Added validation for finite WCS values, unique tool numbers, and non-negative finite H/D registers, plus tests for JSON round-trip, axis selection, explicit WCS enablement, and end-to-end transfer of WCS/H/D values into the unified interpreter.

## Remaining Phase 19 work / limitations

1. Run Windows CI against the new UI/settings implementation and verify the exact final branch head, all tests, publish and JSON validation.
2. Perform manual Windows desktop acceptance of the setup dialog, persistence after restart, and 3-axis/4-axis visibility at the user's laptop resolution and DPI.
3. Review G41/G42 geometry and G40 lead-out against more complex contours. Current implementation is deliberately limited to simple G17 linear segments and is not equivalent to a full industrial cutter-compensation planner.
4. Add more regression cases for offset precedence, G92 partial-axis updates, G98/G99 repeated cycles, invalid R/Z ordering and feed-mode errors.
5. Update Arabic/English operator guidance and close Phase 19 only after user review. CI does not prove interactive desktop behavior.

## Verification checkpoint before operator UI additions

Windows CI Run #52947010437 (Run #26), source SHA `db45588209d7c08f3340054ae1171d158045dc36`, completed successfully: 260 passed, 0 failed, 0 skipped; Release build 0 warnings and 0 errors; self-contained win-x64 publish and JSON validation succeeded. This run validates the interpreter-core checkpoint only, not the subsequent setup UI and axis-mode additions. A new exact-head CI run is required. Current implementation head: `18dc7f1f260a65ae2beb52419ee832b56a5fbd36`. Five new machine-setup tests have been added since the 260-test baseline (expected suite size: 265); they are not yet reported as passing. The GitHub Actions connector did not expose a workflow run or status for this head, so no new CI success is claimed.

## Explicit non-goals

No macros/subprogram execution, probing cycles, G53 machine-coordinate execution, automatic tool changing, continuous rotary kinematics, controller-specific I/O, physical machine execution or safety certification.
