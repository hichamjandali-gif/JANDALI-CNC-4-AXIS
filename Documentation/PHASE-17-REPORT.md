# Phase 17 — Calibration, Reliability and Quality Assurance

**Status:** Core algorithms and deterministic simulation QA implemented; CI verification pending.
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
