# Phase 13 — Versioned Post-Processors & Controller Compatibility

**Status:** Implementation committed; automated Windows CI is running. Do not treat this report as a passed build until both final Push and PR runs complete successfully.  
**Branch:** `phase-13-post-processors`  
**Exact base:** Phase 12 handover commit `f16ed2604cfe8af41cb7400c96afa707018cc44c`  
**Draft PR #9:** [phase-13-post-processors → phase-12-gcode-generation](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/9) — open, Draft, unmerged.  
**Current source/workflow SHA:** `04a448fd1a90b40e4a308e1e3e012556670392f5`  
**Push CI Run #204:** [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52416840968) — in progress at report creation.  
**PR CI:** pending confirmation; no run number is claimed here.

## 1. Architecture

Added `Core/Cam/PostProcessors.cs`:
- `IPostProcessor` is the common contract.
- `PostProcessorMetadata` carries stable ID, display name, `System.Version`, description, supported features, unsupported commands and compatibility warnings.
- `PostProcessorOutput` carries final text, line mapping, errors and warnings.
- `PostProcessorCatalog` exposes the three versioned processors.

Every processor calls the existing `GCodeGenerator.Generate` first. Therefore no processor can bypass Phase 11's exact SHA-256 project fingerprint, exact ordered toolpath fingerprint, valid verification result and fatal Error-finding gate. Each transformed result is then independently parsed by `GCodeValidator`; invalid output is returned empty and cannot be exported.

## 2. Baseline and controller-specific processors

### Generic Safe v1.0
- Retains the conservative Phase 12 ISO-style subset.
- No claim of universal controller compatibility.
- Does not emit automatic M6, canned cycles, macros, probing or controller I/O.

### GRBL v1.0
- Converts semicolon comments to parenthesized comments.
- Uses the supported motion/modal subset and independent validator.
- M6, canned cycles, macros, probing, tool-length compensation and controller I/O are unsupported and not emitted.
- Standard GRBL is treated as 3-axis. A-axis is emitted only when the caller explicitly enables it and supplies the verified indexed angle; this non-standard extension produces a visible compatibility warning. It requires a rotary-capable GRBL fork and matching configuration.

### Mach3 v1.0
- Adds an explicit versioned Mach3 header, parenthesized operator comments and retains M30 program termination.
- Indexed A is supported only when explicitly enabled and verified by the Phase 11-bound generation input.
- Tool changes remain manual comments. Automatic M6, macros, OEM I/O, probing and ATC automation are unsupported.

## 3. WPF preview

- Replaced the fixed single-output preview input with a selector for Generic Safe, GRBL and Mach3.
- Added Arabic/English labels, version display, description, supported/unsupported command lists and compatibility warnings.
- Changing the selected processor immediately regenerates and revalidates the visible code.
- Export remains enabled only for non-empty output that passed the Phase 11 safety gate and independent G-code validation.
- Export writes UTF-8 text locally as .nc or .gcode only.

## 4. Tests added

Added `Tests/PostProcessorTests.cs` with compatibility/golden header-footer coverage for all three processors:
- Versioned catalog identity and uniqueness.
- Header/footer golden assertions.
- Independent validator pass for each output.
- Three-axis output contains no A word.
- Indexed A appears only when explicitly enabled.
- Manual tool selection comment and no M6.
- GRBL parenthesized comments and A-extension warning.
- Mach3 versioned header, comments and M30 footer.
- Phase 11 Error findings block every processor.

The exact test count and pass/fail totals will be filled in only after Windows CI completes.

## 5. CI and artifact evidence

- Windows workflow now includes `phase-13-post-processors` for push events and `phase-12-gcode-generation` as a PR base.
- Push Run #204 is currently running against `04a448fd1a90b40e4a308e1e3e012556670392f5`.
- PR run number, final test totals, compiler warning/error counts, artifact ID, size and SHA-256 are intentionally not stated until GitHub reports them.

## 6. Offline-only safety boundary

This phase adds no serial, USB, LPT, controller transport, spindle, motor, machine command, or physical movement code. It creates, previews, validates and exports text files only. A compatible post-processor label is not proof that a particular controller, firmware, wiring, machine profile or safety system is compatible. Generated output requires qualified target-machine review before any future physical use.

## 7. Remaining verification

- Windows CI Push and PR runs must both pass before Phase 13 can be presented as automated-CI complete.
- WPF selector/live preview and local export still require manual Windows desktop runtime verification.
- No physical CNC controller has been connected or tested.
- PR #9 remains Draft/open/unmerged. Do not merge it or modify `main` without explicit user approval.
