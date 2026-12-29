# JANDALI CNC 4 AXIS

**Windows desktop application:** C# / WPF / .NET 8 / Windows 10 and 11.  
**Current development checkpoint:** Phase 13.5 — Unified Industrial Command Center UI.  
**Working branch:** `phase-13-5-unified-industrial-ui`.

## Current implementation
- Four simulated axes: X, Y, Z and A; B is reserved only.
- Arabic/English command-center UI with RTL/LTR layout.
- Embedded 2D CAD workspace, CAM editor, G-code preview/export and toolpath simulation playback.
- Offline post-processors: Generic Safe, GRBL and Mach3 dialects.
- Native WPF 3D viewport with proportional stock, toolpath overlay, approximate voxel stock-removal preview and current cutter/optional holder visualization.
- Latest verified automated build: Push Run #325 and PR Run #326, 142/142 tests passed on commit `c910cb51cdcf73d05ed8e1721de85a1e172858fb`.

## Safety and verification boundary
This application remains **simulation/offline only**. No serial, USB, LPT, controller transport, spindle, motor pulses or physical machine movement is implemented. E-STOP is a simulated UI state, not a physical safety circuit. Voxel stock removal and the current cutter/holder drawing are approximate visualization aids, not machine-scale collision certification. Non-zero A-axis stock-removal and cutter/holder visualization are not supported.

True cutter/holder swept-volume visualization and manual WPF desktop verification on Windows 10/11 remain outstanding. The current cutter/holder cylinders show only the current frame. Do not treat successful CI as proof of interactive desktop behavior or hardware support.

## Project records
- [Complete project roadmap](PROJECT-ROADMAP.md)
- [Phase 13.5 implementation and verification report](Documentation/PHASE-13-5-REPORT.md)
- [Phase 13 post-processor report](Documentation/PHASE-13-REPORT.md)
