# Phase 18 — Documentation, Packaging and Final Release

**Branch:** `phase-18-final-release`  
**Base:** `phase-17-calibration-qa` (after recording the user's formal Phase 17 closure)  
**Status:** Automated release pipeline verified on PR Run #491; manual Windows 10/11 verification remains pending.

## Phase 17 acceptance
The user explicitly approved Phase 17 closure on 2026-12-29. Runs #478 and #479 each passed 236/236 tests with 0 failed and 0 skipped; the tested source/test SHA was `884e437954e65c63cdd34972ce438ddbac22da78`. Release build reported 0 warnings and 0 errors. No physical machine test is implied.

## Work in this phase
- Add installation, controller compatibility, G-code import/preview, safety/troubleshooting and release-note documentation.
- Extend Windows CI to run on this branch and PRs targeting the Phase 17 base.
- Publish self-contained Windows x64 output, create a portable ZIP, calculate SHA-256 hashes for published files and ZIP, and upload all release outputs as one workflow artifact.
- Audit and complete remaining main-window heading translations for Arabic/English; embedded CAD/CAM and G-code views are wired through the existing Arabic/English language switch.
- Audit localization claims: Arabic RTL and English LTR are implemented. German is deferred because the current UI language plumbing is binary Arabic/English; a proper third locale requires a resource-based refactor across embedded views.

## Exit criteria
- Windows CI completes restore, Release build, tests, JSON validation, self-contained publish, ZIP creation, SHA-256 generation and artifact upload.
- Final run number, tested commit, test counts, warnings/errors, artifact ID and checksums are recorded here and in the roadmap.
- Documentation accurately distinguishes implemented software behavior from untested hardware assumptions.
- User manually extracts and launches the package on Windows 10/11 and reports the result.

## Hardware safety boundary
No physical motor motion or controller command output is enabled by Phase 18. No machine, controller, physical E-STOP, drive, limit switch, homing cycle, spindle or coolant was tested. Do not use this package to operate a real CNC machine.


## Verified CI result — 2026-12-29

- Push workflow: Run #490, [run 52575693058](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52575693058), completed all build, test, publish, JSON validation, portable ZIP, SHA-256 and artifact upload steps successfully.
- Draft PR workflow: Run #491, [run 52575697618](https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52575697618), completed successfully.
- Both workflows target source commit `4d30ed050fb4db485da824f75715849ea309b1de`.
- Release build: 0 warnings, 0 errors. Tests: 236 passed, 0 failed, 0 skipped.
- Self-contained Windows x64 publish, all JSON configuration validation, portable ZIP generation, SHA-256 manifest generation and artifact upload passed.
- PR artifact ID: `18165699895` (135,332,492 bytes); artifact digest: `sha256:a81bbe03566453fd96ae9dbfa8e2d4b0fcc76f4df295a2a4c6c712fd1648922a`.
- Portable ZIP SHA-256: `ec32f648f7b2c27b9617e9b2251a0b742c6032490c9458a7b785806065594861`.
- Published executable SHA-256: `95285dfcb9ccf72c9fcfd906ec2b7bb0aa2a0f7ab7fbe6a04b855efbd0a7fb7d`.
- SHA256SUMS.txt includes the executable, settings, all board profile JSON files and portable ZIP. The manifest intentionally does not hash itself.
- The artifact is a Windows test candidate, not an approved machine-control release. Manual launch and UI review on Windows 10/11 are still required.
