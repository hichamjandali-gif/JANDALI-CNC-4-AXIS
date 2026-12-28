# JANDALI CNC 4 AXIS — Project Roadmap & Handover

**Last updated:** 2026-12-28 (live repository re-check)  
**Repository:** https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS  
**Active working branch:** `phase-06-core-settings`  
**Protected baseline:** `main` (must not be edited directly)  
**Current phase:** Phase 6 — Core domain models, settings validation, and automated tests  
**Next action:** Verify Phase 6 Task 6.2 (Board Profiles Loader & Validator) on the latest CI head, then integrate the validated profile service and simulation core into the UI. Phase 5 desktop runtime verification remains outstanding and must be completed before any merge/release.

> This file is the durable project handover. Update it after every meaningful implementation, test, or decision. Never mark a task complete without evidence.

---

## 1. Product definition and fixed decisions

- Desktop CNC/CAM application for Windows 10/11, implemented in C# WPF on .NET 8.
- UI languages: Arabic and English, with correct RTL/LTR behavior.
- Four-axis target interface: X, Y, Z, A. The code/design may be prepared for a future B axis, but do not claim five-axis motion is implemented.
- Controller/board configurations are JSON profiles.
- GRBL is the intended first open controller integration, subject to confirming the exact board/firmware and axis capabilities.
- LPT Green, LPT Blue, USB RnR Red, USB AKZ250, and Custom profile files exist. A profile file is not proof of working hardware support.
- USB RnR Red and AKZ250 require a supported Mach3/plugin integration; no such integration is implemented.
- Standard Arduino Uno GRBL is generally three-axis; do not claim A-axis support unless the exact controller and firmware prove it.
- Simulation first. No real motor pulses or hardware motion until the controller layer, limits, interlocks, and physical safety chain are separately designed and tested.
- Software E-STOP is only a simulated UI state. It is not a physical emergency-stop circuit and must never be represented as one.

## 2. What has actually been implemented

### Earlier foundation work (Phases 1–4)
The user previously approved the plan and decisions for Phases 1–4. This handover does not invent a detailed completion checklist for those phases where source evidence is not recorded here. Their exact implementation status must be reconciled against repository files before relying on any feature.

### Phase 5 — Main Window Foundation
Implemented on branch `phase-05-main-window`:
- Corrected `App.xaml` startup URI to `Application/MainWindow.xaml`.
- Corrected board-profile loading to use the repository's actual `BoardProfiles/` root.
- Added Arabic/English board display names and UI direction switching.
- Added/retained simulated Jog, zero, soft-limit behavior, status display, and simulated E-STOP lockout/reset behavior.
- Added the missing `Application/Settings/Settings.json`.
- Kept motion simulation-only; no serial, USB, LPT, plugin, step-pulse, or real motion code was added.
- Fixed the WPF application namespace collision in `App.xaml.cs`.
- Added GitHub Actions Windows build workflow at `.github/workflows/windows-build.yml`.
- Workflow restores, builds Release, publishes a self-contained Windows x64 package, validates Settings/BoardProfiles JSON, and uploads an artifact.

### Verified automated results
- GitHub Actions run on the exact current branch head: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52165682305
- Run ID: `52165682305`, run number `14`, head SHA `c489a0d051efcbc095a6eaad9dbd2351652a9dfa`.
- Run result: completed successfully (Windows runner); all build, publish, JSON-validation, and artifact-upload steps passed.
- The earlier run `52161386279` also passed on parent code commit `726796078e9bb90c47560591e799024d29184da5`.
- .NET SDK installed: 8.0.428 (recorded in Phase 5 report).
- `dotnet restore JandaliCnc4Axis.sln`: passed.
- `dotnet build JandaliCnc4Axis.sln --configuration Release --no-restore`: passed.
- `dotnet publish` self-contained Windows x64: passed.
- Settings and all six board profile JSON files: parsed successfully.
- Latest artifact: `JANDALI-CNC-4-AXIS-Windows-x64` (artifact ID `17997110538`, 67,438,681 bytes; expires `2027-01-10T19:46:33Z`).
- The ZIP was retrieved and its contents inspected: executable plus `Application/Settings/Settings.json` and all six `BoardProfiles/*.json` files are present at the expected relative paths.
- The earlier downloaded ZIP checksum belongs to the previously inspected artifact and is not asserted as the checksum of run #14.

## 3. Git safety and current repository state

- Baseline `main` at the last comparison: `4ab52606be96df95768b98e957ab270a10cbcfef`.
- Working branch: `phase-05-main-window`.
- The branch was verified ahead of `main` by eight commits and behind by zero at commit `c489a0d051efcbc095a6eaad9dbd2351652a9dfa`. Documentation synchronization commits may increase this count; re-check before any merge.
- Latest branch / PR head verified live before this documentation refresh: `c489a0d051efcbc095a6eaad9dbd2351652a9dfa`.
- Key recorded commits:
  - `70ca5cad3a9d01570339abd24a224b17aa9a7210` — initial Phase 5 main-window stabilization.
  - `0248827aede534f6e7bb7beef607ec59f4a3553c` — WPF Application namespace collision fix.
  - `4dbac8e5b811ce20f7cf062e417c8c617390ade2` — Phase 5 report update after CI verification.
  - `726796078e9bb90c47560591e799024d29184da5` — Windows standalone publish workflow update (parent of the roadmap commit).
  - `3d8a2ce859babaff4d968b6a33a9632dd3c628a0` — initial project roadmap and handover documentation.
  - `d8c5afe...` — subsequent roadmap documentation refresh (short SHA recorded in prior handover).
  - `c489a0d051efcbc095a6eaad9dbd2351652a9dfa` — latest verified PR head before this refresh; documentation-only follow-up.
- Pull Request #1: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/pull/1
- Live re-check: PR remains open, draft, and unmerged. Its head at the latest pre-refresh check was `c489a0d051efcbc095a6eaad9dbd2351652a9dfa`.
- Do not merge PR #1 or modify `main` without explicit user approval after review.
- Keep commits small and descriptive. After each code change, build/test and update this roadmap and the relevant phase report.

## 4. Work remaining — exact next steps

### Phase 5 — finish verification (CURRENT; do not skip)
1. On a Windows 10/11 desktop, download and extract the standalone ZIP.
2. Launch `JandaliCnc4Axis.exe`; record whether the main window opens and whether any runtime error appears.
3. Switch English ↔ Arabic; verify labels, alignment, and RTL/LTR.
4. Select each of the six JSON board profiles; verify names and loaded values in the UI.
5. Test simulated Jog for X/Y/Z/A, zeroing, positive/negative soft-limit rejection, E-STOP lockout, and reset.
6. Confirm no hardware movement or controller connection is attempted.
7. Record exact outcomes, screenshots/logs if available, and update `Documentation/PHASE-05-REPORT.md` and this file.
8. Only after these checks decide whether Phase 5 is complete and ask/obtain user approval before merging PR #1.

**Phase 5 is NOT fully complete yet:** CI compilation/publishing/JSON validation passed, but interactive runtime testing on a physical Windows desktop has not been performed.

### Phase 6 — application core and settings architecture (CURRENT; Tasks 6.1 and 6.2 implemented, latest verification pending)
- Active branch: `phase-06-core-settings`; PR #2 is a draft and remains unmerged. `main` is unchanged.
- Task 6.1 implemented core axis/machine models, settings models/validation, and a read-only settings loader. The loader never writes settings or silently substitutes defaults.
- Run #25 passed the initial core foundation CI.
- Run #29 passed on commit `ff5c64a0371140e0d3ff9d94f4153e506134edbd`, including Release build, core unit tests, self-contained Windows x64 publish, JSON validation, and artifact upload. This verifies the `System.IO` fix in `SettingsLoader.cs`.
- Task 6.2 implemented `Core/Profiles/BoardProfile.cs`, `BoardProfileValidationResult.cs`, `BoardProfileValidator.cs`, and `BoardProfileLoader.cs`, plus tests.
- Profile validity is deliberately separate from hardware readiness. A structurally valid profile is marked `Incomplete` or `Unverified`; `HardwareMotionAllowed` remains false. A profile with `safety.motionEnabled=true` is rejected.
- Latest source CI at this checkpoint is run #35 on commit `2304344ce1fee3f19f5b5691d37925225330af3e`; its result must be checked before declaring Task 6.2 complete.
- Next: after green CI, integrate profile loading into the UI, bind DRO/jog to `MachineState`, then implement explicit settings save with atomic backups and recovery tests.
- Keep all motion simulation-only. Do not change existing settings/profile files automatically.
### Phase 7 — drawing and geometry foundation (planned; not started)
- Define a clear 2D drawing workspace and editable primitives (line, rectangle, circle, arc) with select/move/resize/zoom/pan.
- Add unit handling and coordinate transforms.
- Save/load project files with versioned schema and backups.
- Validate geometry and provide undo/redo.
- No machine output yet.

### Phase 8 — CAM and toolpath simulation (planned; not started)
- Add material, stock, tool, work-zero, safe-Z, feeds/speeds, and operation settings with explicit validation.
- Generate toolpaths only from explicit user settings; never infer safety-critical stock dimensions silently.
- Preview toolpaths in simulation, show bounds and warnings, and test known geometry cases.
- Add G-code generation only after independent tests and clear postprocessor selection.
- Do not send generated code to hardware.

### Phase 9 — controller abstraction and offline controller testing (planned; not started)
- Design a controller interface separate from UI and CAM.
- Implement a mock/offline controller first and test state transitions, alarms, limits, connection loss, and cancellation.
- Add GRBL communication only after verifying the exact controller board, firmware, supported axes, electrical interface, and command behavior.
- Treat each LPT/USB profile as unverified until matched against exact hardware revision, driver, plugin, firmware, and authoritative pinout.
- Do not implement proprietary USB motion by guessing or bypassing vendor/plugin requirements.

### Phase 10 — safety validation, machine integration, and release (planned; not started)
- Document a real physical E-stop chain, limit switches, homing, travel limits, interlocks, spindle controls, and safe recovery behavior with hardware-level review.
- Keep physical E-stop independent of the PC/software.
- Perform staged tests: static review, unit tests, simulation, controller disconnected, then controlled hardware tests by a qualified operator.
- Produce installer/portable release, versioned changelog, checksums, backups, and user documentation.
- No claim of production readiness until hardware tests are documented.

## 5. Engineering rules

1. Truthful status only: distinguish implemented, simulated, CI-verified, desktop-tested, hardware-tested, and unverified.
2. One bounded task at a time; inspect before editing.
3. Preserve `main`; use feature branches and reviewable commits.
4. Never alter user data, profiles, or machine settings without explicit approval.
5. No real machine motion until safety and controller work is separately reviewed and approved.
6. Do not guess board pins, axis counts, firmware capabilities, or plugin compatibility.
7. Every phase ends with evidence: commit SHA, tests run, results, known limitations, and next action.
8. After resuming work, read this file and the latest phase report first; verify the live branch/PR state before making changes.

---

## 6. Handover checkpoint

**Stop point (live re-verified):** Phase 6 is active on `phase-06-core-settings` with PR #2 open as a draft. Run #29 passed settings-loader build/tests/publish on commit `ff5c64a0371140e0d3ff9d94f4153e506134edbd`. Board profile loader/validator and tests are committed; run #35 on commit `2304344ce1fee3f19f5b5691d37925225330af3e` was pending at the last check. Phase 5 Windows desktop runtime testing remains outstanding. `main` remains unchanged; no hardware connection or motor motion is enabled.

**Do not do next:** do not merge PR #1, do not connect a real CNC board, and do not start Phase 6 until Phase 5 runtime results have been recorded and the user has approved the next step.
