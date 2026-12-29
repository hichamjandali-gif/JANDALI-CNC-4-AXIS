# JANDALI CNC 4 AXIS

**Windows desktop application:** C# / WPF / .NET 8 / Windows 10 and 11.  
**Current development checkpoint:** Phase 18 — documentation and Windows x64 release packaging in progress.  
**Working branch:** `phase-18-final-release`.

## Main workflow
- The default screen is MACHINE CONTROL: X/Y/Z/A DRO, Jog, G-code source-line reader, 3D path preview, step/playback and progress.
- External file picker accepts `.nc`, `.tap`, `.gcode`, `.ngc`, `.cnc`, `.txt`, and an All files option (20 MB preview limit).
- Common ISO-style parser supports G0/G1/G2/G3, G17 XY arcs (I/J or R), G20/G21, G90/G91, G90.1/G91.1, common comments, line numbers, checksums and common modal metadata.
- Unsupported commands are reported with source line numbers instead of being silently ignored; compatibility warnings are shown in the machine-control status area.
- CAD/CAM is optional in the right-side WIZARDS tab. Internal CAM, toolpath simulation, post-processors and generated G-code preview/export remain available.
- Simulation-only spindle start/stop and feed/spindle override controls are present; they do not send hardware commands.

## Compatibility and safety boundary
This is a common ISO-style preview parser, **not a guarantee that every proprietary dialect or command from every CAM application is supported**. Non-zero A-axis, G18/G19 arcs, canned cycles, macros, probing, machine-coordinate moves and cutter compensation are currently rejected. G54–G59 and G43/G49 are recognized as metadata with warnings, but their offsets are not applied. M6/T are manual tool metadata only.

External preview displays programmed XYZ coordinates; it does not verify machine travel limits, work offsets, tool-length correction, stock boundaries, collisions or whether the file is safe to run. No serial, USB, LPT, controller transport, spindle, coolant, motor pulses or physical machine movement is implemented. E-STOP is a simulated UI state, not a physical safety circuit.

The cutter/holder swept preview for internally generated and verified toolpaths remains a sampled cylindrical envelope, not a Boolean-unioned collision-certified solid. Non-zero A-axis swept visualization is unsupported.

## Latest automated verification
- Push Run #409 and PR Run #410 passed on `8e36cfc0f94dacf6017876071355be2433366eee`.
- **158/158 tests passed**, 0 failed, 0 skipped.
- Release build: 0 compiler warnings, 0 errors.
- Windows x64 self-contained publish and JSON validation passed.
- [Windows x64 artifact — Push Run #409](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52542442795/artifacts/18153523066)

Manual interactive WPF verification on a Windows 10/11 desktop remains outstanding; CI is not a desktop runtime test.

## Project records
- [Complete project roadmap](PROJECT-ROADMAP.md)
- [Phase 13.5 implementation and verification report](Documentation/PHASE-13-5-REPORT.md)
- [Phase 13 post-processor report](Documentation/PHASE-13-REPORT.md)


## Phase 18 release documentation
- [Installation and setup](Documentation/INSTALLATION-AND-SETUP.md)
- [Controller compatibility matrix](Documentation/CONTROLLER-COMPATIBILITY-MATRIX.md)
- [G-code import and operation](Documentation/GCODE-IMPORT-AND-OPERATION.md)
- [Safety and troubleshooting](Documentation/SAFETY-AND-TROUBLESHOOTING.md)
- [Phase 18 release notes](Documentation/RELEASE-NOTES-PHASE-18.md)
- [Phase 18 report](Documentation/PHASE-18-REPORT.md)

Arabic RTL and English LTR are implemented. German is deferred pending a complete resource-based localization refactor. The release remains simulation-only: physical controller output and motor motion are locked.
