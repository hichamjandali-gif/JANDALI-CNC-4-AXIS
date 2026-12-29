# JANDALI CNC 4 AXIS — Phase 18 Release Notes

**Release candidate:** Phase 18 Windows x64 portable package (not yet a signed production release)  
**Platform:** Windows 10/11 x64, WPF, .NET 8 self-contained publish  
**Branch:** `phase-18-final-release`

## Included
- Existing CAD/CAM drawing, project, toolpath, simulation and G-code preview capabilities as implemented in the preceding phases.
- GRBL protocol and controller abstraction components with physical serial output locked.
- Phase 17 calibration calculations, G54–G59 offset data, diagnostics, reliability simulation and inspection-only recovery checkpoints.
- CI-generated portable ZIP and SHA-256 manifest (produced only when the Phase 18 workflow succeeds).

## Language
- Arabic and English are the currently implemented UI languages.
- Arabic uses right-to-left flow; English uses left-to-right flow.
- German is not included in this release candidate. The current UI language plumbing and embedded workspace interfaces are boolean Arabic/English switches rather than a complete resource-based locale system. Adding German safely requires a separate localization refactor and screen-by-screen review; no partial or misleading German translation is claimed.

## Explicit limitations
- Physical motor movement and physical controller command output remain disabled.
- No physical controller, E-STOP circuit, drive, limit switch, homing, spindle, coolant or machine calibration has been tested.
- Generic GRBL hardware is not certified; common Uno-class GRBL is generally three-axis. Four-axis support requires an exact verified controller/firmware.
- External G-code preview is limited to the documented supported subset and does not apply all machine offsets or tool compensation.
- The app is not a safety-rated controller and is not approved to operate a machine.

## Verification
The final test count, commit SHA, workflow run URL, artifact ID, ZIP SHA-256 and manifest contents must be filled from the actual successful Phase 18 CI run. A workflow configuration change alone is not evidence of a built release. Manual Windows 10/11 runtime testing remains a separate required acceptance step.
