# Phase 13 — Versioned Post-Processors & Controller Compatibility

**Status:** Implementation and automated Windows CI complete. Manual Windows desktop runtime verification remains outstanding.  
**Branch:** `phase-13-post-processors`  
**Exact base:** Phase 12 handover commit `f16ed2604cfe8af41cb7400c96afa707018cc44c`  
**Draft PR #9:** [phase-13-post-processors → phase-12-gcode-generation](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/9) — open, Draft, unmerged.  
**Final tested source/workflow SHA:** `2a47a6321317e354b10d33fa40a130769125db3e`

## 1. Versioned architecture

Added `Core/Cam/PostProcessors.cs`:
- `IPostProcessor` is the common interface.
- `PostProcessorMetadata` carries stable ID, display name, `System.Version`, description, supported features, unsupported commands and compatibility warnings.
- `PostProcessorOutput` carries final text, line mapping, errors and warnings.
- `PostProcessorCatalog` exposes the three versioned processors.

Every processor calls the existing `GCodeGenerator.Generate` first. This enforces the Phase 11 exact SHA-256 project fingerprint, exact ordered toolpath fingerprint, valid verification result and fatal Error-finding gate. Each transformed result is independently parsed by `GCodeValidator`; invalid output is returned empty and cannot be exported.

## 2. Baseline and controller-specific processors

### Generic Safe v1.0
- Retains the conservative Phase 12 ISO-style subset.
- Does not claim universal controller compatibility.
- Does not emit automatic M6, canned cycles, macros, probing or controller I/O.

### GRBL v1.0
- Converts semicolon comments to parenthesized comments.
- Uses the supported motion/modal subset and independent validator.
- M6, canned cycles, macros, probing, tool-length compensation and controller I/O are unsupported and not emitted.
- Standard GRBL is treated as 3-axis. The WPF indexed-A checkbox is hidden unless the verified path contains one indexed A angle and defaults unchecked. A output requires the user to explicitly check it and produces a compatibility warning; it is a non-standard extension requiring a rotary-capable GRBL fork and matching configuration.

### Mach3 v1.0
- Adds an explicit versioned Mach3 header, parenthesized operator comments and retains M30 program termination.
- Indexed A is supported only after explicit user opt-in and Phase 11-bound verification.
- Tool changes remain manual comments. Automatic M6, macros, OEM I/O, probing and ATC automation are unsupported.

## 3. WPF preview

- Added a selector for Generic Safe, GRBL and Mach3 inside the G-code preview window.
- Added Arabic/English labels, version display, description, supported/unsupported command lists and compatibility warnings.
- Changing the processor immediately regenerates and revalidates the visible code.
- Added an explicit, default-off indexed-A checkbox. The app no longer automatically enables A just because a path contains an A coordinate.
- Export is enabled only for non-empty output that passed the Phase 11 safety gate and independent G-code validation.
- Export writes UTF-8 text locally as .nc or .gcode only.

## 4. Golden fixtures and tests

Added three checked-in fixtures under `Tests/GoldenFiles/` and `Tests/PostProcessorTests.cs`. Tests cover:
- Golden header/footer match and independent validation for all three processors.
- Stable unique processor IDs and version 1.0.
- Three-axis output without A.
- Indexed A only when explicitly enabled.
- Manual tool-selection comments and no M6.
- GRBL parenthesized comments and indexed-A compatibility warning.
- Mach3 versioned header, parenthesized tool comments and M30 footer.
- Phase 11 Error findings block every processor.

**Full repository tests:** 122 passed, 0 failed, 0 skipped.

## 5. Final Windows CI evidence

Both final runs tested the same source/workflow SHA: `2a47a6321317e354b10d33fa40a130769125db3e`.

**Intermediate CI correction:** Push Run #217 failed on an intermediate commit because the XAML checkbox event reference was committed before its code-behind handler. The handler and explicit A-axis option flow were added in subsequent commits; final Push Run #222 and PR Run #223 both passed on the completed source/workflow SHA above. The intermediate failure is retained here for an accurate audit trail.

- Push Run #222: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52417255158) — Success.
- PR Run #223: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52417260813) — Success.
- Release build: **0 compiler warnings, 0 errors**.
- Unit tests: **122 passed, 0 failed, 0 skipped**.
- Self-contained Windows x64 publish: passed.
- JSON configuration validation: passed.
- Artifact upload: passed.

### Windows x64 artifact

- Name: `JANDALI-CNC-4-AXIS-Windows-x64`
- Push artifact ID: `18099304362`
- Size: `67,529,713` bytes
- SHA-256: `1be350c01bdf96a4e94ae5a6497c4d8ad150bb6073a69328d831dafdc6ed7e58`
- [Download from Push Run #222](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52417255158/artifacts/18099304362)

The PR run also uploaded artifact ID `18101856191` (67,529,649 bytes; SHA-256 `734619edd3a15075face6cc4c751ea710d1e293c91c4933094ef872b77d59a74`).

## 6. Offline-only safety boundary

This phase adds no serial, USB, LPT, controller transport, spindle, motor, machine command, or physical movement code. It creates, previews, validates and exports text files only. A compatible post-processor label is not proof that a particular controller, firmware, wiring, machine profile or safety system is compatible. Generated output requires qualified target-machine review before any future physical use.

## 7. Remaining verification and repository state

- Automated Windows Push and PR CI gates are met.
- Manual Windows desktop runtime verification of the WPF selector, live preview, A opt-in and local export remains outstanding.
- No physical CNC controller has been connected or tested.
- PR #9 remains Draft/open/unmerged and targets `phase-12-gcode-generation`.
- Phase 13 was based directly on `f16ed2604cfe8af41cb7400c96afa707018cc44c`.
- `main` remains unchanged at `4ab52606be96df95768b98e957ab270a10cbcfef`.
- Do not merge PR #9 or modify `main` without explicit user approval.
