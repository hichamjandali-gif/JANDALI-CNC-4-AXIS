# Phase 12 — G-code Generation, Validation & Line-by-Line Preview

**Status:** Implementation and automated Windows CI complete. Manual Windows desktop runtime verification remains outstanding.  
**Branch:** phase-12-gcode-generation  
**Exact base:** approved Phase 11 branch head cf80d21df386735e0649a332e58f8c7c7643ce7f  
**Draft PR:** [#8](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/8), base phase-11-toolpath-simulation, open and unmerged  
**Final tested source/workflow SHA:** c64b757c7e4c374dbed3175c5ae50ea7ca0dc03c

## 1. Pure-core deterministic G-code generation

- Added Core/Cam/GCodeGenerator.cs with deterministic generation from generated operation toolpaths.
- Header includes project-matched G20 or G21, G17, G90, and an explicit G54–G59 work coordinate system.
- Safe Z is an absolute coordinate computed as WorkOriginZ + SafeHeight; it is not incorrectly treated as a height relative to machine zero.
- Supports G0 rapid and G1 linear motion, M3 S<rpm>, M5, operation comments, manual tool-selection comments, safe-Z retracts and M30.
- G20/G21 selection must match the project's stored units. Invalid or mismatched unit selection is rejected.
- A-axis is emitted only when explicitly enabled with a finite indexed angle. Every move must match that selected angle. A-axis coordinates are rejected in three-axis mode.
- Tool changes are not silently automated: the program comments identify the tool and require manual tool selection. No T or M6 command is emitted.

## 2. Arc output and simulation safety

- ToolpathMove now supports explicit arc-center metadata and direction.
- Profile circle/arc paths and circular pocket rings carry explicit center metadata. When arc output is enabled, the generator emits G2 or G3 with incremental I/J offsets. When disabled, the same moves are emitted as G1 linear segments.
- Phase 11 simulation follows the explicit arc geometry for interpolation frames and path distance/time.
- Arc start/end radii are checked against the explicit center. The simulator checks the actual commanded sweep, including cardinal extrema, against stock boundaries, holder envelope and configured X/Y machine travel. This prevents a safe-looking chord from concealing an unsafe arc sweep.
- Arc geometry errors and swept-volume violations are fatal Phase 11 Error findings and therefore block generation.

## 3. Mandatory pre-generation safety gate

- Generation requires the Phase 11 ToolpathSimulationResult and its verification report.
- Any Error finding blocks generation.
- The verification result is bound to SHA-256 fingerprints of both the exact serialized project configuration and the exact ordered toolpath set.
- A changed project or substituted toolpath cannot reuse an earlier verification result.
- Warning findings remain visible and do not silently become proof of machine clearance.

## 4. Independent G-code validator

- Added GCodeValidator, which parses the final generated text independently of the generator's internal move objects.
- Validates the supported command subset and rejects malformed/unsupported words and commands.
- Rejects malformed or non-finite numeric values, including NaN/Infinity representations.
- Requires a positive feed before G1, G2 or G3 cutting moves, and requires spindle-on state before cutting.
- Rejects A-axis words when three-axis mode is selected.
- Validates G2/G3 endpoint and incremental I/J center radius consistency.
- Requires program termination with M30 and rejects commands after program end.

## 5. WPF preview and export

- Added bilingual GCodePreviewWindow with numbered G-code lines and independent validation status.
- Each generated line has a mapping record. Motion lines map to operation ID/name, move index and move kind.
- Selecting a code motion line selects its matching simulation segment; simulation playback selects/highlights the matching code line.
- Arc output can be enabled from the simulation window. If disabled, generated arcs are safely represented as linear G1 segments.
- Export is enabled only after generation and independent validation pass. Only .nc and .gcode extensions are accepted.
- Export writes a local UTF-8 text file only. No controller transport or hardware command is present.

## 6. Tests

Added 17 Phase 12 test cases covering:
- Blocking on Phase 11 collision/Error findings.
- Rejecting a project changed after verification.
- Rejecting substituted toolpaths after verification.
- G20/G21 and G54–G59 header selection.
- A-axis suppression in three-axis mode and explicit indexed A output.
- G2 and G3 generation, arc-disabled G1 fallback, and arc radius validation.
- Arc sweeps leaving stock even when chord endpoints are inside.
- Circle profile arc-center metadata.
- Absolute Safe Z using non-zero WorkOriginZ.
- Line-to-operation/move mapping.
- Missing feed, invalid numeric values, A-axis violations and unsupported commands.

**Full repository unit tests:** 106 passed, 0 failed, 0 skipped.

## 7. Final Windows CI evidence

Both final runs tested the same source/workflow SHA: c64b757c7e4c374dbed3175c5ae50ea7ca0dc03c.

- Push Run #201: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52414306469) — Success.
- PR Run #202: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52414313645) — Success.
- Release build: **0 compiler warnings, 0 errors**.
- Unit tests: **106 passed, 0 failed, 0 skipped**.
- Self-contained Windows x64 publish: passed.
- JSON configuration validation: passed.
- Artifact upload: passed.

### Windows x64 artifact

- Name: JANDALI-CNC-4-AXIS-Windows-x64
- Push artifact ID: 18099284847
- Size: 67,526,646 bytes
- SHA-256: f07e52f158b0242392fb6ac95e10970f6cf8a92b3365c62f1d60704ed8e038d7
- Available from the Run #201 page under Artifacts.

## 8. Safety boundary and remaining limitations

- This phase is offline G-code text generation, validation, preview and local export only.
- No serial, USB, LPT, controller, spindle, motor, machine transport, or physical movement command was added.
- This is a conservative generic G-code subset, not a controller-specific postprocessor. Vendor-specific commands are intentionally rejected.
- Tool changes require manual operator selection; no automatic tool changer is supported.
- A-axis support remains explicit indexed positioning only; continuous rotary kinematics and wrap machining are not implemented.
- No physical CNC board has been connected and no machine motion has been tested or enabled.
- No physical safety certification is implied. Generated code must be reviewed and verified for the target controller and machine by a qualified operator before any future use.
- Manual Windows desktop runtime verification of the WPF preview, line synchronization and export remains outstanding.

## 9. Repository state and acceptance

- Phase 12 branch is based directly on approved Phase 11 head cf80d21df386735e0649a332e58f8c7c7643ce7f.
- PR #8 targets phase-11-toolpath-simulation, remains Draft/open/unmerged.
- Main remains unchanged at 4ab52606be96df95768b98e957ab270a10cbcfef.
- Automated implementation and CI exit gates are met. Manual Windows desktop runtime verification and user review remain before merge/release.
- Do not merge PR #8 or modify main without explicit user approval.
