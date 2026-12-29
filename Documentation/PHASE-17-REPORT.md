# Phase 17 — Calibration, Reliability and Quality Assurance

**Status:** CLOSED — user explicitly approved closure on 2026-12-29 after reviewing Runs #478 and #479 (236/236 tests passed; 0 failed, 0 skipped).
**Branch:** `phase-17-calibration-qa`
**Base:** `phase-16-physical-safety`

## Calibration engine

- Linear axes X/Y/Z: `steps/mm = motor_steps_per_revolution × microsteps × gear_ratio ÷ travel_mm_per_output_revolution`.
- Rotary axis A: `steps/degree = motor_steps_per_revolution × microsteps × gear_ratio ÷ degrees_per_output_revolution` (normally 360 degrees for one output revolution; actual mechanism must be measured).
- Positive/negative direction is represented explicitly and applied to signed step targets.
- Backlash is applied only on a detected direction reversal; corrected targets are checked against soft travel limits.
- Invalid, non-finite, zero/negative configuration and numeric overflow are rejected.
- These calculations are configuration/math only. They do not write controller settings or emit pulses. Machine-specific values must come from measured mechanics and drive configuration, not defaults.

## Work coordinate offsets and homing repeatability

- Work offset table holds independent G54, G55, G56, G57, G58 and G59 values for X/Y/Z/A.
- Program coordinates are converted to machine coordinates by adding the selected work offset.
- Homing repeatability is evaluated from at least two finite measurements against an explicit tolerance. No physical homing was performed.

## Diagnostics and reliability

- Structured diagnostics events with UTC timestamps, severity, code, correlation ID and optional key/value data.
- JSON Lines file sink uses append mode, write-through and synchronized writes; in-memory sink supports deterministic tests.
- Synthetic reliability harness exercises long-running block workloads, pause/resume with explicit confirmation, alarm, connection loss and power interruption.
- Recovery checkpoints store job fingerprint, last completed block, active work offset and position snapshot. Recovery loads for inspection only. It never resumes motion automatically; a different job fingerprint is rejected.

## Safety boundary

- No physical calibration, EEPROM/controller setting write, axis movement, homing, spindle operation or power-cycle test was performed.
- Simulation does not prove motor steps/mm, rotary gearing, backlash, travel, homing repeatability, stopping behavior or power-loss behavior on a real machine.
- Recovery data is a review aid, not a guarantee of machine position after power loss. Operator must inspect actual machine state and re-establish safe reference before any new run.
- Existing Phase 16 E-STOP design and hardware permission gate remain required; this phase does not bypass or weaken them.

## Test plan

CI must verify linear and rotary formulas, direction, reversal compensation, soft-limit rejection, G54–G59 independence, repeatability tolerance, structured logging, long synthetic jobs, pause/resume, alarms, disconnects, power interruption and fail-safe recovery behavior.


## User acceptance and closure

On 2026-12-29, the user explicitly approved Phase 17 closure based on the documented report and successful Windows CI Runs #478 and #479. Both runs tested source/test SHA `884e437954e65c63cdd34972ce438ddbac22da78`; each reported 236 passed, 0 failed, 0 skipped. Release build reported 0 warnings and 0 errors. This acceptance closes the software implementation phase only; no physical machine calibration, homing, motor movement, or hardware commissioning is implied.
