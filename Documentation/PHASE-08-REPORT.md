# Phase 8 — Project Files and Document Management

**Status:** Implementation committed; automated Windows CI verification pending.  
**Date:** 2026-12-28  
**Branch:** `phase-08-project-files`  
**Base:** verified Phase 7 code/workflow head `831748ea3529fd81000519c6b8045c83a9a2ef2a`  
**PR:** Draft review only; do not merge without explicit user approval.

## 1. Versioned project format

- File extension: `.jcnc`.
- Current schema version: `1`.
- Human-readable UTF-8 JSON with camelCase property names and string-valued geometry enums.
- The project document contains creation/modification timestamps, application version, units (`mm` or `inch`), grid visibility/spacing/snap settings, drawing shapes, optional stock/material dimensions, tool definitions, and CAM operation records with numeric parameters.
- Unspecified stock dimensions remain null; the application does not guess stock dimensions.
- Unknown schema versions are rejected with an explicit unsupported-version result. Invalid JSON and invalid geometry are rejected without modifying the source file.

## 2. Drawing workspace integration

- New, Open, Save, and Save As controls are available in the drawing window.
- The active file name and unsaved-change marker are shown in the window title.
- New/Open/close prompts protect unsaved changes.
- Opening validates the complete project before replacing the in-memory drawing.
- Grid visibility, snap state, grid spacing, and units are restored from the project. Changing units converts geometry, grid spacing, stock dimensions, and tool dimensions to preserve physical size; operation parameters remain opaque until their CAM-specific units are defined.
- The drawing document supports validated replacement of all shapes and clears undo/redo history after a successful project load.

## 3. Safe save and recovery

- Saves write a temporary file in the destination directory, flush the file to disk, and then replace the target.
- When overwriting an existing project, the previous file is copied to a temporary backup and promoted to `.jcnc.bak` before the new file replaces the target.
- If validation or backup creation fails, the target file is not intentionally replaced.
- Backup recovery validates the backup and loads it into memory. The user is directed to Save As so a damaged original is not overwritten during recovery.
- Recovery is explicit; a damaged file is never silently replaced by a backup.

## 4. Automated test coverage added

- Full JSON round-trip of line, rectangle, circle, and arc geometry, including IDs, rotation, and sweep angle.
- Unit conversion of geometry with validation and history reset.
- Units, grid settings, stock/material dimensions, tool definitions, and CAM operation parameter persistence.
- Malformed JSON and unsupported schema-version rejection.
- Invalid geometry and invalid stock-dimension rejection.
- Safe backup creation and recovery after the primary file is corrupted.
- Invalid save does not overwrite an existing valid project.
- Drawing document replacement validates geometry, rejects duplicate IDs/null shapes, and clears history only after successful replacement.

**CI status:** Pending. Record the final workflow run, exact tested head SHA, test count, publish result, and artifact ID here after a successful run. No CI success is claimed in this report yet.

## 5. Scope and safety limits

- This phase implements project data persistence only.
- Stock, tool, and operation records are versioned and serializable; full CAM editing, toolpath calculation, G-code generation, and machine output belong to later phases.
- No controller connection, motor pulses, spindle commands, or physical movement were added.
- Software E-STOP remains a simulation-only UI state and is not a physical emergency-stop circuit.

## 6. Manual runtime verification still required

After CI succeeds, verify on Windows 10/11:
1. Create a project, draw shapes, save, close, reopen, and compare geometry.
2. Save As to a second path and verify the original remains intact.
3. Change units and grid/snap settings, save, reopen, and verify restoration.
4. Overwrite an existing project and confirm a `.bak` file is created.
5. Corrupt a test copy of a project, recover its backup, then Save As to a new file.
6. Confirm malformed and unsupported-version files show clear errors and do not clear the current drawing.
7. Confirm unsaved-change prompts work for New, Open, and window close.
8. Confirm no controller connection or machine movement is attempted.
