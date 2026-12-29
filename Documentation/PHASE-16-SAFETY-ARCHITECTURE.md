# Phase 16 — Physical Safety Architecture and Machine Bring-up

**Status:** Safety architecture and fail-closed Core policy implemented for simulation review. User reported Windows CI Run #470 succeeded and explicitly approved Phase 16 closure on 2026-12-29.
**Branch:** `phase-16-physical-safety`
**Base:** `phase-15-grbl-integration`

## 1. Independent hardwired E-STOP architecture (design proposal only)

The emergency-stop circuit must be electrically independent of Windows, this application, USB, Ethernet and controller firmware. A qualified machine-safety electrician/integrator must select and validate components and wiring for the actual machine and applicable standards.

Conceptual power/enable chain:

```text
24 VDC control supply
  -> dual-channel, positive-opening E-STOP mushroom contacts
  -> safety relay / safety controller (monitored channels)
  -> monitored reset / restart interlock
  -> safety-rated drive STO inputs (where supported)
     OR appropriately engineered contactors removing hazardous energy
  -> drive enable / hazardous actuator power path

Controller + Windows + USB: monitoring / requests only; NOT in the E-STOP chain.
```

- Use a latching, dual-channel emergency-stop device and a safety relay/controller appropriate to the machine risk assessment.
- Route both channels independently; monitor discrepancy, shorts and cross-faults as required by the selected safety device.
- Reset must be deliberate and must not itself restart motion. A separate operator start/enable action is required.
- Prefer drive STO where the drive manufacturer supports it and the risk assessment permits it. STO is not electrical isolation and does not guarantee stopping distance; gravity axes, stored energy, spindle coast-down and pneumatic/hydraulic energy need separate engineered measures.
- Never wire mains/drive power from a software GPIO or USB signal. Never assume a controller E-stop pin is safety-rated.
- Safety relay outputs, contactors, fusing, protective earth, enclosure, cable routing, stop category, performance level/SIL and validation are machine-specific and must be designed and signed off by a qualified professional. This document is not a wiring diagram or certification.

## 2. Core hardware permission policy

`HardwarePermissionGate` is a fail-closed decision policy. It denies permission unless all are true:
1. Exact board and firmware profile has been independently verified.
2. All configured limit switches are confirmed healthy.
3. Limit signal is present (open circuit / lost signal fails closed).
4. Homing completed successfully for the verified machine profile.
5. Independent physical E-STOP chain reports healthy.
6. Controller communication is healthy.
7. Operator explicitly enables motion.

Any latched E-STOP, limit fault, lost limit signal or controller link blocks authorization even after an input recovers. Recovery requires a separate reviewed reset/re-arm procedure; no automatic restart is permitted.

**Important boundary:** passing this software policy does not energize outputs. The GRBL serial transport remains hard-locked; there is no physical command sender wired to this gate in Phase 16. The policy is not a safety-rated controller and cannot replace the hardwired circuit.

## 3. Pre-flight checklist

- [ ] Machine identity, board revision, firmware build/hash and axis map recorded.
- [ ] Manufacturer manuals and electrical drawings available.
- [ ] Independent E-STOP chain installed, risk-assessed and validated by a qualified person.
- [ ] E-STOP latching, dual-channel monitoring, manual reset and no-auto-restart verified.
- [ ] Drive STO / contactor function and hazardous-energy removal verified independently of PC/USB.
- [ ] Limit switch type, wiring, polarity, travel direction and fail-safe behavior documented.
- [ ] Each limit input tested individually; open/short/disconnected wire detected.
- [ ] Homing direction, pull-off, repeatability and travel limits verified at reduced risk.
- [ ] Controller loss, USB unplug and power interruption tested with safe energy state.
- [ ] Spindle/coolant and auxiliary energy interlocks reviewed separately.
- [ ] Guards, enclosure, protective earth, cable strain relief and isolation checked.
- [ ] Operator has clear stop, reset and recovery instructions; no automatic restart.
- [ ] Only after independent sign-off: staged no-tool / reduced-risk commissioning.

## 4. Simulation fault scenarios

| Scenario | Required software response |
|---|---|
| Limit switch fails / unhealthy | Deny motion; latch fault |
| Limit signal disappears while moving | Inhibit motion; latch fault; require inspection/reset |
| Controller/USB signal lost | Inhibit motion; latch fault; independent E-STOP remains effective |
| E-STOP activated | Hardwired safety relay removes drive enable/STO independently; software reports denied |
| Input returns after fault | Remain denied until deliberate reviewed re-arm |
| Operator enable absent | Deny motion |

## 5. What this phase does not prove

No actual machine, E-STOP circuit, limit switch, drive STO, contactor, homing cycle or stopping distance has been tested. No physical I/O or movement is enabled. A simulation test is not a substitute for electrical validation, risk assessment, standards compliance or competent-person commissioning.
