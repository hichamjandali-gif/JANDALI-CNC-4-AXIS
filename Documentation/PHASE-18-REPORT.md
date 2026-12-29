# Phase 18 — Documentation, Packaging and Final Release

**Branch:** `phase-18-final-release`  
**Base:** `phase-17-calibration-qa` (after recording the user's formal Phase 17 closure)  
**Status:** In progress — final CI and manual Windows verification pending.

## Phase 17 acceptance
The user explicitly approved Phase 17 closure on 2026-12-29. Runs #478 and #479 each passed 236/236 tests with 0 failed and 0 skipped; the tested source/test SHA was `884e437954e65c63cdd34972ce438ddbac22da78`. Release build reported 0 warnings and 0 errors. No physical machine test is implied.

## Work in this phase
- Add installation, controller compatibility, G-code import/preview, safety/troubleshooting and release-note documentation.
- Extend Windows CI to run on this branch and PRs targeting the Phase 17 base.
- Publish self-contained Windows x64 output, create a portable ZIP, calculate SHA-256 hashes for published files and ZIP, and upload all release outputs as one workflow artifact.
- Audit localization claims: Arabic and English exist; German is deferred because the current UI language plumbing is binary Arabic/English and a proper third locale requires a resource-based refactor across embedded views.

## Exit criteria
- Windows CI completes restore, Release build, tests, JSON validation, self-contained publish, ZIP creation, SHA-256 generation and artifact upload.
- Final run number, tested commit, test counts, warnings/errors, artifact ID and checksums are recorded here and in the roadmap.
- Documentation accurately distinguishes implemented software behavior from untested hardware assumptions.
- User manually extracts and launches the package on Windows 10/11 and reports the result.

## Hardware safety boundary
No physical motor motion or controller command output is enabled by Phase 18. No machine, controller, physical E-STOP, drive, limit switch, homing cycle, spindle or coolant was tested. Do not use this package to operate a real CNC machine.
