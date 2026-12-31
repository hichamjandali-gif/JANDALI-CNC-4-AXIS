# Phase 19 — Unified G-code Interpreter and Coordinate Semantics

**Status:** COMPLETE — formally approved by the user on 2026-12-31. Unified interpreter, persisted WCS/tool setup dialog, and 3-axis/4-axis simulation UI are implemented and Windows CI Run #68 passed on the exact Phase 19 head.  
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
- A later run exposed two test expectation mismatches (G83 segment count and wording of the M6 diagnostic); both tests were corrected. Windows CI Run #68 passed on the exact Phase 19 head; details are recorded below.

## Operator setup and axis-mode integration

- Added a bilingual Work Offsets / Tool Table dialog. G54–G59 each expose X/Y/Z values in millimetres; tool rows expose H length and D diameter in millimetres.
- Settings are stored in the per-user `%LOCALAPPDATA%/JandaliCnc4Axis/Settings.json` file through the existing atomic settings store and backup mechanism. The bundled defaults remain untouched.
- External G-code import now builds `UnifiedGCodeOptions` from the saved WCS and tool tables, so G54–G59 and G43/G41/G42 registers are passed directly into the unified interpreter before preview/simulation frames are created. Settings changed after a file is already loaded apply on the next import.
- Added a persistent 3-axis / 4-axis UI mode. 3-axis hides A DRO and A jog controls; 4-axis restores them. It changes only the simulation UI/active axis list, not board profiles or hardware state.
- Added validation for finite WCS values, unique tool numbers, and non-negative finite H/D registers, plus tests for JSON round-trip, axis selection, explicit WCS enablement, and end-to-end transfer of WCS/H/D values into the unified interpreter.

## Phase 19 closure and retained limitations

The user formally approved Phase 19 closure on 2026-12-31 after confirming Windows CI Run #68. The phase is complete for its documented simulation scope. Manual Windows desktop acceptance of the setup dialog and 3-axis/4-axis visibility remains a separate user runtime check; CI does not prove interactive desktop behavior.

The following interpreter limitations remain documented and are not represented as full Mach3 parity: G41/G42 compensation is limited to simple G17 linear segments; compensated arcs and complex contour joins are rejected/not certified. G82 dwell timing is not simulated. G93/G95, macros/subprograms, probing, G53, automatic tool changing and continuous rotary kinematics remain unsupported.

## Verification checkpoint before operator UI additions

Windows CI Run #68 completed successfully on the exact Phase 19 head `af81bffb1d87a783e28996d7995b6a2afb7ed7ad`: **265 passed, 0 failed, 0 skipped**. Release build completed with **0 warnings and 0 errors**. Restore, self-contained Windows x64 publish, JSON configuration validation and artifact upload all succeeded. Official run: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52948963222. The user formally approved Phase 19 closure on 2026-12-31.

## Explicit non-goals

No macros/subprogram execution, probing cycles, G53 machine-coordinate execution, automatic tool changing, continuous rotary kinematics, controller-specific I/O, physical machine execution or safety certification.
