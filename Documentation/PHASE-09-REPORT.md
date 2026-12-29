# Phase 9 — CAM Setup, Stock, Tool Library and 2D Operations

**Status:** Implementation and automated Windows CI complete — Runs #119 (push) and #120 (pull request). Manual Windows desktop runtime verification remains outstanding.  
**Date:** 2026-12-28  
**Branch:** `phase-09-cam-foundation`  
**Base:** approved Phase 8 branch head `0f7c2fdda3a0d2eed9595feb5e160f181f446111`  
**PR:** [#5](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/5), open as draft and unmerged; do not merge without explicit user approval.

## 1. Stock, work origin and safety heights

- Added project-persisted stock/material definition: material label, length, width and height.
- Added explicit numeric work-origin X/Y/Z coordinates.
- Datum convention: Z0 is the stock top face; positive cutting depth travels into the stock; clearance and safe heights are positive above Z0.
- Clearance height and safe height are required for enabled CAM operations; safe height must be greater than clearance height.
- Stock dimensions, origin coordinates, and safety heights are never guessed, inferred from drawing geometry, or silently defaulted.
- Enabled operations are rejected unless stock length/width/height, material label, all three work-origin coordinates, clearance height and safe height are explicitly supplied and valid.
- Operation depth cannot exceed the explicitly defined stock height.

## 2. Tool library

Each tool stores:
- Stable GUID, name and geometry kind: EndMill, BallNose, Drill or FaceMill.
- Diameter, flute count, optional cutting length, corner radius and tip angle.
- Feed rate, plunge rate, spindle RPM.
- Maximum axial step-down and radial step-over.

Enabled CAM operations require complete positive feed/plunge rates, spindle RPM, cutting length and maximum step-down. Profile, Pocket and Facing operations additionally require a maximum step-over; Drilling does not use a lateral step-over limit. Step-over cannot exceed tool diameter; maximum step-down cannot exceed cutting length. Drill geometry requires an explicit positive tip angle.

Linear dimensions and feed rates use the project units (mm/min or inch/min); spindle speed remains RPM.

## 3. Operations

Implemented operation data records and editor support for:
- Profile / Contour
- Pocket
- Drilling (with peck depth)
- Facing

Operations include enabled state, unique positive order, tool reference, total depth, step-down, step-over where applicable, optional peck depth and stock-to-leave. The editor supports adding/removing operations and moving them up/down. Validation checks tool references, operation type, unique order, positive finite values, tool-specific pass limits, drilling peck depth, pocket step-over, and depth within stock height.

A deterministic depth-pass helper splits total depth into step-down increments and always includes the exact final depth. This is planning data only, not a toolpath.

## 4. Project persistence and unit conversion

- CAM setup, tool data and operation data are persisted in the existing versioned `.jcnc` JSON project format.
- Added atomic project unit conversion tested independently: all typed linear dimensions and linear feed rates are scaled; spindle RPM and opaque parameter maps remain unchanged. The source project is not mutated if conversion validation fails.
- Added a CAM Setup entry point in the drawing window.
- CAM editing uses a working copy; Cancel discards edits, Save validates before applying them to the in-memory project.
- Save the project separately to persist CAM edits to disk.
- Changing mm/inch converts geometry, stock, origin, safe heights, tool dimensions, linear feed rates and operation depth/pass dimensions. RPM and operation parameter maps remain unchanged; opaque operation parameters are not converted because their units are not yet formally typed.

## 5. Automated tests added

- CAM setup is not fabricated for an empty drawing-only project.
- Enabled operations require explicit stock, datum and safe heights.
- Safe height must exceed clearance height.
- All four basic operation types validate with complete settings.
- Tool geometry, feed, plunge, RPM, corner radius, flute length, max step-down and max step-over validation.
- Operation depth, step-down, step-over, stock-height bounds, drilling peck depth and order validation.
- Disabled operations are excluded from execution ordering.
- Drill tools do not require a lateral step-over limit; geometry-specific constraints are applied.
- Deterministic depth-pass calculation and invalid numeric rejection.
- Project JSON round-trip includes CAM setup, tool cutting data and operation pass values.

**CI verification — successful:**
- GitHub Actions Run #119 (push): https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52283220975
- GitHub Actions Run #120 (pull request): https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52283229645
- Exact tested source/workflow head: `09ca2074deeb96cc5da7c2d246cc75b6778eeb32`.
- Restore and Release build passed.
- All 62 unit tests passed (62 passed, 0 failed, 0 skipped).
- Self-contained Windows x64 publish passed.
- JSON configuration validation passed.
- Artifact upload passed: `JANDALI-CNC-4-AXIS-Windows-x64`, ID `18044662437`, 67,471,373 bytes.
- Artifact SHA-256: `a03d85359a29aa4bc124a6dca4955b3b29375a4b3e3e3137cf6503381b1f2c88`.
- The final source/workflow head is the same SHA for both successful push and PR runs.

## 6. Scope and safety limits

- No toolpath geometry generation, pocket offsets, contour compensation, collision simulation, G-code, postprocessor, controller communication, motor pulses, spindle commands or physical movement.
- Feed and spindle values are project data only; no machine command is issued.
- A valid CAM record does not prove a real cutter, collet, material or machine setup is safe. Operator and machine-specific verification remain mandatory.
- Software E-STOP remains simulation-only and is not a physical emergency-stop circuit.

## 7. Manual Windows runtime checks still required

1. Open a copy of a project and configure stock dimensions and material explicitly.
2. Enter work-origin X/Y/Z, clearance and safe heights; verify missing/invalid values block enabled operations.
3. Add each tool geometry with diameter, flute count, cutting length, feed/plunge, RPM, corner radius/tip angle and maximum step values.
4. Add Profile, Pocket, Drilling and Facing operations; verify tool references and required pass values.
5. Reorder, disable, enable and remove operations; save and reopen the project.
6. Verify unit conversion preserves all dimensional CAM values and linear feed rates; confirm RPM does not change.
7. Verify Cancel in CAM Setup discards edits and Save applies them only to the project until project Save is invoked.
8. Confirm no G-code, controller connection or machine movement is attempted.
