# Phase 13.5 — Industrial Unified Command Center UI

**Current implementation status:** The unified CAD / simulation / CAM / G-code workspaces are embedded, and approximate voxel stock-removal plus current cutter/optional holder visualization are implemented. Automated Windows CI is green. Manual Windows desktop runtime verification and user review remain outstanding; this report does not authorize starting Phase 14.  
**Branch:** `phase-13-5-unified-industrial-ui`  
**Exact base:** Phase 13 branch head `bf979c99483c5282c188d43bd023e6f7e456e2c4`  
**Draft PR #10:** [phase-13-5-unified-industrial-ui → phase-13-post-processors](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/10) — open, Draft, unmerged.  
**Latest tested source/workflow SHA:** `c910cb51cdcf73d05ed8e1721de85a1e172858fb` (Push #325 / PR #326).

## 1. Industrial theme

Updated `App.xaml` with the requested palette:
- Deep Carbon `#0B0F19`
- Slate Graphite `#151C2C`
- Electric Cyan `#06B6D4`
- Amber Gold `#F59E0B`
- Emerald `#10B981`
- Crimson `#DC2626`

Replaced the implicit default WPF Button template with a custom rounded industrial template and Hover, Pressed, Disabled and keyboard-focus states. Added reusable Primary, Danger and PanelCard styles, and themed ComboBox / TextBox / Tab controls. The main status area uses an amber simulation LED and emerald readiness text; E-STOP is prominent crimson and remains software simulation only.

## 2. Main command-center shell

Rebuilt `Application/MainWindow.xaml` as a three-column command-center layout:
- Top bar: application identity, Simulation-Only status, board-profile selector, 2D/.jcnc workspace entry, language toggle and simulated E-STOP.
- Left: X/Y/Z/A digital readouts, per-axis simulated zero, Zero All, linear and rotary jog-step selection, XY jog pad, Z/A jog controls, simulated E-STOP reset and settings save.
- Center: 2D CAD, Toolpath Simulation and 3D Isometric tabs.
- Right: CAM and G-code workflow tabs.
- Bottom: status and explicit hardware-disabled notice.

The language toggle applies root RTL/LTR direction and updates the primary command-center labels and mode tabs in Arabic/English. The simulated DRO does not introduce a separate G54 work-offset model: it explicitly labels the values as simulated positions rather than claiming distinct machine and work coordinates.

## 3. Native WPF 3D viewport

Added a native WPF `Viewport3D` with:
- A fixed illustrative stock block and colored XYZ orientation axes.
- Mouse-drag orbit and mouse-wheel zoom.
- No external 3D library.

**Important boundary:** the block is an illustrative default model, not loaded from the current ProjectStock. Verified toolpath geometry, cutting animation and stock removal are not yet overlaid. This is a viewport interaction foundation, not a finished CAM 3D simulation.

## 4. Legacy workflow preservation and integration boundary

The established windows remain present and callable:
- `DrawingWindow`
- `CamSetupWindow`
- `ToolpathSimulationWindow`
- `GCodePreviewWindow`

The new center tabs and right-side CAM/G-code panels currently act as launch/entry panels into those existing windows. The actual CAD canvas, simulation playback, CAM editor, processor selector, live G-code line synchronization and text export have **not** yet been embedded into the main window. The user must still open the dedicated workspace windows to use those existing functions.

This is deliberately recorded as outstanding rather than represented as completed unified integration. The current top-level workspace button opens the established drawing/project workflow where .jcnc open/save is available; it does not yet provide separate one-click Open and Save actions in the command bar.

## 5. Safety

- Simulation state remains in-memory application state; per-axis zero and jog never address hardware.
- Software E-STOP remains simulated and is not a physical emergency-stop circuit.
- No serial, USB, LPT, controller transport, spindle, motor, machine command or physical movement code was added.
- No machine profile was promoted to hardware-verified status.

## 6. UI contract tests

Added `Tests/IndustrialUiContractTests.cs` and embedded XAML/code-behind fixtures without copying XAML into the main project build tree. Five UI contract tests cover:
1. Required industrial palette values.
2. Button Hover / Pressed / Disabled template triggers.
3. Three viewport tabs, 3D viewport and simulated per-axis zero controls.
4. Arabic RTL / English LTR and mode-switching code contracts.
5. Simulation-only warning and preservation of legacy windows.

## 7. Final Windows CI evidence

Both final runs tested the same source/workflow SHA: `dc8ec983754e2e3ab2fc1292fb36c0dcb5079515`.

- Push Run #240: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52490130628) — Success.
- PR Run #241: [GitHub Actions](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52490137681) — Success.
- Unit tests: **127 passed, 0 failed, 0 skipped**.
- Release build: **0 compiler warnings, 0 errors**.
- Self-contained Windows x64 publish: passed.
- JSON configuration validation: passed.
- Artifact upload: passed.

### Windows x64 artifact

- Name: `JANDALI-CNC-4-AXIS-Windows-x64`
- Push artifact ID: `18130908143`
- Size: `67,515,118` bytes
- SHA-256: `bf614a703ebf89430d1918029fc573d8e73cfcbcb4aa3ddc1cce8f86be7a6629`
- [Download from Push Run #240](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52490130628/artifacts/18130908143)

## 8. CI correction history

Intermediate CI failures were investigated and corrected on this feature branch:
- Early push/PR runs #227–#232 exposed code-behind references being committed before the new XAML names were present. The matching command-center XAML was then committed.
- Runs #233–#235 exposed duplicate WPF Page compilation because linked XAML test fixtures were copied into the main project tree. Fixtures were changed to embedded resources.
- Run #234 also exposed a palette test reading a XAML `Color` element as an attribute; the test was corrected to read element text.
- Push Run #236 passed 126/126 tests after those corrections.
- The language/mode contract test was then added, and the final runs #240/#241 passed 127/127 on the final tested SHA.

## 9. Remaining acceptance work before Phase 13.5 can be closed

The requested full unified experience is **not yet complete**:
- Embed the real 2D CAD workspace into the center tab, including its existing tools and project open/save.
- Embed the real toolpath simulation and playback controls in the center tab.
- Bind the 3D stock model to actual ProjectStock and overlay the verified toolpath geometry.
- Integrate CAM setup and live post-processor G-code preview/line synchronization/export into the right-side tabs.
- Add true machine-coordinate vs G54 work-coordinate separation only when supported by a defined coordinate model; do not label identical simulated values as distinct offsets.
- Complete manual Windows desktop visual/interaction verification of the full command center.

Automated CI verifies compilation, publishing and tests; it does not prove that the WPF interface has been manually exercised on a Windows desktop.


## Follow-up integration update — 2026-12-29

**Latest implementation commit:** c6a11e412fc7758d0d38d5617b93cba5eed34727.

- The command-center 3D viewport now receives the active project and generated toolpaths from the drawing workflow.
- Toolpath generation is followed by the Phase 11 ToolpathSimulator verification before the viewport overlay is updated.
- The 3D viewport draws controller-neutral centerline ribbons over the actual project-stock dimensions, mapped using the explicit work origin. Rapid/retract, lead-in/lead-out and cutting moves use separate colors.
- If simulation reports any Error finding, the overlay is cleared and the UI reports that the path preview is blocked. Warnings remain visible in the status note; a warning-free stock preview is not claimed to certify machine travel or physical safety.
- Project changes clear the previous overlay so stale paths are not shown against a changed stock/project.
- Added a UI contract test for the event bridge, simulation-before-overlay flow and error blocking.

### Follow-up CI evidence

Both workflows passed on the exact same source/workflow SHA c6a11e412fc7758d0d38d5617b93cba5eed34727:
- Push Run #249: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52498513725 — Success.
- PR Run #250: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52498522591 — Success.
- Tests: **129 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18133619882, size 67,518,163 bytes; SHA-256 2b413d538482dfe9e7c268b491cded64f1d27ab492d2e609337a941c451f1cc7.
- PR artifact ID 18133829097, size 67,518,158 bytes; SHA-256 e4c500157883002799e26163ea402315bbdb4ffc69ce671cdad252fb3ead2405.

**Important limitation:** the overlay is a visualization of generated path centerlines, not a rendered cutter/holder swept volume, stock-removal simulation, or machine-scale model. It does not replace the Phase 11 safety report.


## Follow-up workflow integration — 2026-12-29

**Latest source commit:** c15c03f4ea64629b0237ec77b2e65bf62661052e.

- The command-center CAM button now opens CAM Setup against a deep working copy of the active project. Cancel discards the copy; Save updates the active project and notifies the drawing workspace so its dirty state is tracked.
- The command-center G-code button now opens G-code preview from the most recently generated and simulation-reviewed toolpaths. It blocks preview if the latest simulation contains Error findings.
- The drawing workspace is reused rather than opening duplicate drawing windows.
- Every drawing edit now copies the current drawing geometry, units and grid settings into the active ProjectDocument and publishes a project-change event. This clears the 3D overlay and invalidates cached toolpaths/G-code preview when source geometry changes, preventing stale output from being treated as current.
- Added two UI contract tests covering active-project CAM/G-code routing and drawing-edit invalidation.

### Follow-up CI evidence

Both workflows passed on source/workflow SHA c15c03f4ea64629b0237ec77b2e65bf62661052e:
- Push Run #254: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52499232451 — Success.
- PR Run #255: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52499239666 — Success.
- Tests: **131 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18135731258, size 67,519,862 bytes; SHA-256 b6e0fab89b9a5e9f640a405097cc6185f485d9d7d770bf19d1c89766a8a05397.
- PR artifact ID 18135692144, size 67,519,828 bytes; SHA-256 f90afeeb3f64aab5a035760f5575f4758dc6fb26ff0d9d3eb9e7f9d14b23ccfc.

**Remaining limitation:** CAD editing, playback/scrubbing, CAM editing and G-code preview are still dedicated windows launched from the command center rather than fully embedded in its center/right panels. Full embedded view integration, cutter/holder swept-volume and stock-removal visualization, and manual Windows desktop verification remain open. No machine connection or movement is enabled.


## Embedded simulation playback update — 2026-12-29

**Latest implementation commit tested by CI:** 99dcc5dd11c49ac39b01a9edc0297193fbc9c696.

- The center command viewport's TOOLPATH SIM tab now contains playback controls: Play/Pause, Step Back, Step Forward, progress scrubber and live X/Y/Z/A frame coordinates.
- Playback consumes the exact Phase 11 ToolpathSimulationResult delivered with generated toolpaths. It does not independently reinterpret or regenerate toolpath geometry.
- Playback is enabled only when the supplied simulation result has no Error findings and contains frames. If errors are present, playback is blocked and the user is told why.
- Editing the project clears the active simulation and resets the controls, so stale frames cannot be played against changed geometry.
- Controls and status labels are localized in Arabic and English.
- The previous dedicated simulation window remains available from the established drawing workflow; this change adds an embedded playback surface without yet migrating the full verification-options UI into the command center.

### CI evidence for embedded playback

Both workflows passed on the exact same source/workflow SHA 99dcc5dd11c49ac39b01a9edc0297193fbc9c696:
- Push Run #261: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52501612147 — Success.
- PR Run #262: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52501618898 — Success.
- Tests: **132 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18136990520, size 67,521,594 bytes; SHA-256 c3a8879d2f097b0c946d56795d54cdfb68ccef6e4ee9305f899576beab01387b.
- PR artifact ID 18136955595, size 67,521,699 bytes; SHA-256 d376ae8fbcefc216ba7f869a3042adb8de1112f4203b9f8269b98d1dd64684a3.

**Remaining:** embed the full editable CAD workspace and complete simulation verification options into the center tabs; embed CAM and G-code views in the right tabs; add cutter/holder swept-volume and stock-removal visualization; perform manual Windows desktop verification. No physical machine connection or movement is enabled.


## Embedded CAD workspace integration — 2026-12-29

**Latest implementation SHA tested by CI:** 60ad15246f96e8bed92427adf9b8840cabcc8140.

- Extracted the established editable 2D drawing editor into a reusable WPF UserControl, preserving the existing drawing tools, project open/save/recovery, units, grid/snap, undo/redo and CAM entry point.
- MainWindow's 2D CAD tab now hosts that actual editor directly. The top-level 2D workspace action selects the CAD tab instead of creating a separate window.
- The editor publishes project changes and generated toolpaths to the command center. In embedded mode, generating toolpaths does not open a second simulation window; the command center's verified playback controls receive the simulation result.
- Preserved the original DrawingWindow as a compatibility host around the reusable editor, so standalone usage remains available to other callers.
- Dialogs and file pickers resolve their owning Window from the editor's visual tree. The embedded editor avoids changing the main command-center title.
- Added UI contract coverage for the actual UserControl host, event wiring, embedded-mode configuration and the retained standalone Window host.

### CI evidence for embedded CAD

Both workflows passed on the exact same source/workflow SHA 60ad15246f96e8bed92427adf9b8840cabcc8140:
- Push Run #283: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52503056651 — Success.
- PR Run #284: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52503064661 — Success.
- Tests: **133 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18137247198, size 67,521,592 bytes; SHA-256 26ca6ec37572db068ecfd89eee763483351e10d7583068804e2b0839a80816c.
- PR artifact ID 18136698515, size 67,521,603 bytes; SHA-256 208c303bac6226f4559e7b7640eff521434aaae3d2d40c1d95088c17fa60b62e.

**Remaining:** embed the full simulation verification-options panel, embed CAM Setup and G-code preview/export in the right-side tabs, add cutter/holder swept-volume and stock-removal visualization, and perform manual Windows desktop verification. No physical machine connection or movement is enabled.


## Embedded travel / holder verification controls — 2026-12-29

**Latest implementation SHA tested by CI:** aab89094e6773f6c5fca3b7b5ff45ff2f83c4968.

- The center TOOLPATH SIM tab now includes an expandable advanced verification panel with optional X/Y/Z/A machine travel limits, optional holder diameter/length/tool stickout and a required measured rapid rate for time estimation.
- Axis limit pairs must be supplied together and must be finite and ordered. Blank pairs explicitly skip that axis limit; the interface does not invent machine travel limits or holder measurements.
- Holder dimensions remain optional and are only checked when supplied. Invalid entries or simulator argument/state errors are reported in the UI rather than silently ignored.
- The panel re-runs ToolpathSimulator with the user-entered options, updates the 3D overlay and playback frames from that result, and refreshes the G-code gate. Any Error finding blocks playback and G-code preview; warnings remain visible.
- Advanced controls and verification summary labels are localized in Arabic and English. The rapid-rate field has no guessed default; the operator must enter a measured value before requesting this advanced verification/time estimate.

### CI evidence for embedded verification controls

Both workflows passed on the exact same source/workflow SHA aab89094e6773f6c5fca3b7b5ff45ff2f83c4968:
- Push Run #288: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52503744974 — Success.
- PR Run #289: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52503753823 — Success.
- Tests: **134 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18137291902, size 67,527,193 bytes; SHA-256 82e4cce1db1cf84c37251fe62f6395799b378b51d97c62f137c924c626093e58.
- PR artifact ID 18137063490, size 67,527,283 bytes; SHA-256 f25d198f4c3d777a24f6162c155dd7b4f238941d708637ef4cd45674c872b47f.

**Remaining:** embed CAM Setup and G-code preview/export views in the right tabs; add cutter/holder swept-volume and stock-removal visualization; complete manual Windows desktop verification. Verification remains a software check, not a physical machine travel or collision certification.


## Embedded CAM and G-code workspaces — 2026-12-29

**Latest implementation SHA tested by CI:** 168e58d4dcccf00548feb5400d9ac3a0377e565e.

- The full CAM Setup editor is now a reusable WPF UserControl embedded in the command center's CAM tab. The former CamSetupWindow remains as a compatibility host.
- Embedded CAM edits occur on a deep working copy. Save validates and applies Stock, Cam, Tools and Operations to the active project; Cancel discards the working copy and reloads the active project. An explicit reload button warns that it discards unsaved edits.
- The full G-code preview/export editor is now a reusable WPF UserControl embedded in the G-code tab. The former GCodePreviewWindow remains as a compatibility host.
- The embedded G-code panel selects among existing post-processors, shows generated code and validation findings, supports explicit indexed-A opt-in where available, and exports only valid text files with .nc/.gcode extensions.
- G-code preview is bound to the latest toolpaths and simulation result. Project edits clear stale output. Any simulation Error finding blocks the command-center G-code action/export path.
- Selecting a G-code line seeks the simulation to the matching operation/segment; simulation playback highlights the corresponding G-code line.
- The G-code panel explicitly states it is offline text preview/export only and does not contact a controller. No machine commands or physical motion are enabled.

### CI evidence for embedded CAM/G-code

Both workflows passed on the exact same source/workflow SHA 168e58d4dcccf00548feb5400d9ac3a0377e565e:
- Push Run #308: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52505667528 — Success.
- PR Run #309: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52505677269 — Success.
- Tests: **136 passed, 0 failed, 0 skipped**.
- Release build, Windows x64 self-contained publish, JSON validation and artifact upload all passed.
- Push artifact ID 18138770808, size 67,533,416 bytes; SHA-256 0b1c5501a3b30cb92608364c342e95e604bc22f7aa36236f7cb1a03334d2dc90.
- PR artifact ID 18138427358, size 67,533,519 bytes; SHA-256 370aeed766ea9c3c8ba66c15863e43246de7b230030bc714290d103b15a8d626.

**Remaining:** add cutter/holder swept-volume and stock-removal visualization; complete manual Windows desktop verification. The current toolpath overlay remains centerline ribbons, not a volumetric cutter/holder or stock-removal simulation. No physical machine connection or movement is enabled.

## 10. Repository state and current acceptance

- Phase 13.5 branch is based directly on Phase 13 handover SHA `bf979c99483c5282c188d43bd023e6f7e456e2c4`.
- Current branch head: `c910cb51cdcf73d05ed8e1721de85a1e172858fb`.
- PR #10 remains Draft/open/unmerged and targets `phase-13-post-processors`.
- `main` remains unchanged at `4ab52606be96df95768b98e957ab270a10cbcfef`.
- Phase 13 post-processors are complete under their own automated CI gate; Phase 13.5 is the active phase.
- Phase 14 Controller Abstraction has not started.
- Manual Windows desktop runtime verification and explicit user review/closure of Phase 13.5 remain outstanding.
- No physical CNC controller has been connected and no motor movement is enabled.

## 11. Latest implementation — voxel stock removal and cutter/holder visualization

**Implementation commit:** `c910cb51cdcf73d05ed8e1721de85a1e172858fb`.

- Added a controller-neutral voxel stock-removal preview. It samples cutting segments and supported XY arcs, removes approximate voxels using the selected tool diameter and cutting length, and renders the remaining stock with a distinct cut-surface material.
- The preview requires explicit stock dimensions, work origin, valid tool references, positive tool diameter and cutting length. It rejects invalid/out-of-stock cutting geometry and applies grid/sample safety caps.
- Non-zero A-axis motion is explicitly excluded from this stock-removal preview; the application reports that no material was removed in that preview rather than pretending to support rotary stock simulation.
- Added a current-frame cylindrical cutter visualization and optional holder cylinder when the operator supplies holder diameter, holder length and stickout. The visual is hidden during non-zero A-axis frame motion.
- This is an approximate visual aid, not a true swept-volume mesh, full material-removal physics, machine-scale model or physical collision certification. Phase 11's separate conservative software verification remains the collision-checking layer.
- Added stock-removal unit tests and a command-center UI contract test.

### Latest CI evidence

Both workflows passed on the exact same branch head `c910cb51cdcf73d05ed8e1721de85a1e172858fb`:
- Push Run #325: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52507587918 — Success.
- PR Run #326: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52507595955 — Success.
- Tests: **142 passed, 0 failed, 0 skipped** in each run.
- Release build, self-contained Windows x64 publish, JSON configuration validation and artifact upload all passed.
- Push artifact ID `18138967696`, size 67,554,857 bytes; SHA-256 `af2231d0fa9c206a650408826c0a7ea50035048437a22b8305fa96a658836cad`.
- PR artifact ID `18139051598`, size 67,554,810 bytes; SHA-256 `9cfcef25cd146687a3330dbc305ac6ef36af60a28fcafbbf61fb1fbe92b57725`.

### Remaining before Phase 13.5 closure

1. Implement true cutter/holder swept-volume visualization along the simulated tool motion. The current-frame cylinders are only a position marker; they do not show the full volume swept by the cutter/holder. Keep A-axis motion explicitly unsupported until its kinematics are defined.
2. Manually launch and interact with the WPF application on Windows 10/11: CAD edit/open/save, CAM Save/Cancel, toolpath generation/playback, G-code preview/export, Arabic/English direction, 3D orbit/zoom and stock/tool visualization.
3. Resolve any runtime-only UI issues discovered during that desktop check.
4. Review the final report and explicitly approve closure before any later phase begins.

No controller transport, spindle, motor, step pulses or machine movement is enabled. Do not merge PR #10 or modify `main` without explicit user approval.
