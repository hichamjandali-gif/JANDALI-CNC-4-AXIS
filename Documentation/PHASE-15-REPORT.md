# Phase 15 — GRBL Integration (bench-first)

**Status:** Implementation and automated Windows CI complete. User explicitly approved closure on 2026-12-29 after 202/202 tests passed.
**Feature branch:** `phase-15-grbl-integration`
**Base branch:** `phase-14-controller-abstraction`
**Base SHA:** `d123bcb4e2c198c63bfe229f10e228b7f0d5c82f`

## Implemented in this phase branch

- Added `IGrblTransport` as a transport seam.
- Added `LoopbackGrblTransport` as the default isolated bench implementation. It synthesizes GRBL startup, status, hold, cycle-start, reset, and homing acknowledgement responses without opening a device.
- Added `SerialPortGrblTransport` using `System.IO.Ports` with 115200/8-N-1 configuration support. Physical open/read/write are hard-disabled in Phase 15; no COM port is opened or written.
- Added `GrblProtocolParser` for status reports, `ok`, `error:n`, `ALARM:n`, startup lines and bracket messages. Parses MPos/WPos/WCO, FS/F and Pn fields using invariant numeric parsing.
- Added `GrblControllerClient` for realtime status query `?`, feed hold `!`, cycle start/resume `~`, soft reset Ctrl-X, and alarm/message reads.
- Added `GrblStatusPollingService` for cancellable periodic status polling.
- Added `HomeAsync` using `$H` only in isolated loopback mode; it is explicitly simulated. A non-isolated transport is rejected with `PHYSICAL_MOTION_LOCKED`.
- Added profile validation: standard GRBL 1.1h is exactly X/Y/Z; A is accepted only for an explicitly declared grblHAL or FluidNC profile with X/Y/Z/A in protocol order.

## Safety boundary

- Default path is loopback bench mode; no real COM port is opened.
- Physical serial open/read/write are hard-disabled by a Phase 15 constant gate.
- No G-code streaming, jog, move, spindle, coolant or step-pulse API is added.
- `$H` is a physical homing/motion command and is never sent through a physical transport in this phase.
- Ctrl-X, !, ~ and ? are realtime commands; loopback tests verify byte-level command behavior.
- An A-axis profile is a declaration of firmware capability only, not hardware verification.
- Phase 16 must separately design and review hardwired E-STOP, limits, interlocks, board identity, firmware build, and operator authorization before any physical I/O or movement can be enabled.

## Verification

Both final Windows CI runs passed on the exact same source/test SHA `5ad3da57982545c43453c385c3dbe5258ee3e175`:
- Push Run #464: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52558851284 — success.
- Draft PR Run #465: https://github.com/hichamjandali-gif/JANDALI-CNC-4-AXIS/actions/runs/52558855766 — success.
- Full suite: **202 passed, 0 failed, 0 skipped** in both runs.
- Release build: **0 warnings, 0 errors**.
- Restore, self-contained Windows x64 publish, JSON configuration validation and artifact upload all passed.
- Push artifact ID `18160531924`, size `67,605,523` bytes.
- PR artifact ID `18161475236`, size `67,605,651` bytes.

The report/roadmap updates are documentation-only and do not change the verified application source or tests.

## Tests added

- Standard 3-axis GRBL profile and extended grblHAL/FluidNC A-axis profile validation.
- Axis-order and unsupported-A rejection.
- Status, position, feed/spindle, pin, startup, bracket message, ok/error/alarm parsing.
- Malformed and non-finite coordinate rejection.
- Loopback startup, realtime status polling, feed hold, resume, Ctrl-X, simulated homing, alarm read and polling cancellation.
- Physical serial open/read/write lockout and physical homing denial.

## Not claimed

No real controller was connected. No physical serial communication, homing, limit-switch test, machine motion, E-STOP test, or board-specific verification has been performed.
