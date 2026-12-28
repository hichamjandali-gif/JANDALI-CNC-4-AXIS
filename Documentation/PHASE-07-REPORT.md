# Phase 7 — 2D Drawing Workspace and Geometry Engine

**Status:** Implementation committed; automated Windows CI verification in progress.  
**Date:** 2026-12-28  
**Branch:** `phase-07-2d-drawing`  
**Base:** approved Phase 6 head `d0b988223ce5742e0e15410f74a07fc5f3823188`  
**Phase 6 PR #2:** remains open as draft and unmerged; Phase 7 is isolated on its own branch.

## Scope delivered

### 7.1 Drawing workspace and coordinate system
- Added a separate WPF 2D drawing window launched from the main application.
- Added a world coordinate system with positive X to the right and positive Y upward.
- Implemented reversible world-to-screen and screen-to-world transforms.
- Added mouse-wheel zoom anchored at the cursor and panning with the Pan tool or right mouse button.
- Added view reset and bounded zoom scale to prevent unusable extremes.
- The workspace is available in Arabic or English based on the main application's selected language.

### 7.2 Drawing primitives, grid, and snapping
- Added line, rectangle, circle, and quarter-circle arc creation tools.
- Added a visible grid with selectable spacing (1, 5, 10, 25 drawing units).
- Added independent grid visibility and snap-to-grid toggles.
- Snapping handles positive and negative coordinates with a defined midpoint rounding rule.
- Drawing coordinates are application geometry units (shown as mm in the initial workspace); no machine coordinates or controller commands are used.

### 7.3 Editing and history
- Added selection by hit testing, drag-to-move, 15-degree rotate, and delete.
- Added undo and redo with full immutable shape snapshots; a new edit clears redo history.
- Added visual selection and live previews while creating or moving geometry.
- Added coordinate and object-count status readout.

## Core geometry implementation
- `Core/Drawing/DrawingEngine.cs` contains pure .NET geometry primitives, immutable shape records, shape hit testing, a drawing document with undo/redo, viewport transforms, and grid snapping.
- Drawing engine code has no WPF dependencies, so its geometric behavior is unit-testable independently.

## Automated tests added
- Viewport world/screen round-trip.
- Cursor-anchored zoom and scale clamping.
- Grid snapping for positive and negative coordinates and invalid spacing rejection.
- Drawing shape hit testing, move, rotate, and delete.
- Undo/redo snapshot restoration and redo invalidation after a new edit.
- Rejection of zero-size and non-finite geometry.
- Rotation of a line around its midpoint.

## Safety and scope boundaries
- The drawing workspace is offline and local.
- No G-code generation, toolpath calculation, controller connection, motor pulse, spindle command, or physical movement is part of Phase 7.
- This is a foundational 2D geometry workspace, not yet a full ArtCAM replacement. Dimensioned text, vector import/export, layers, advanced constraints, and CAM operations are outside this phase.

## CI acceptance
- Workflow: Windows WPF build and core tests.
- Required gates: restore, Release build, all unit tests, self-contained Windows x64 publish, JSON configuration validation, and artifact upload.
- The phase is not accepted until a completed successful workflow corresponds to the latest code/documentation branch head.
- Record the final run ID, head SHA, test summary, and artifact details here after the green run.

## Manual runtime verification
After CI is green, launch the published build on Windows 10/11 and check:
1. Main window opens the 2D drawing workspace.
2. Arabic and English labels/layout.
3. Line, rectangle, circle, and arc creation.
4. Grid visibility and snap on/off behavior.
5. Pan and cursor-centered zoom.
6. Selection, drag-move, rotate, delete, undo, and redo.
7. No controller connection or machine movement is attempted.

Manual desktop verification is separate from automated CI and remains a required pre-release check.
