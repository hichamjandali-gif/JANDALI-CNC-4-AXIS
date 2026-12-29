# Safety and Troubleshooting

## Non-negotiable release boundary
**This release is simulation / offline preview only. Physical motor motion and the physical controller command path remain locked.** The on-screen E-STOP is a simulated state and is not an emergency-stop circuit. Never rely on Windows, this application, USB, Ethernet or firmware as the machine's sole emergency-stop path.

## Safety principles
- A real machine requires an independent, hardwired, risk-assessed E-STOP circuit, appropriate safety relay/controller, monitored reset and no automatic restart.
- Drive STO, contactors, stored energy, gravity axes, spindle coast-down, coolant, pneumatic and hydraulic systems require machine-specific engineering.
- Limits and home switches must be wired and validated for fail-safe behavior; a disconnected wire must not silently appear healthy.
- Never connect unknown pins, apply unknown voltage, bypass interlocks, or test a drive with exposed hazardous energy.
- Qualified personnel must inspect protective earth, enclosure, wiring, isolation, guarding and applicable standards.
- Simulation, CI and a profile file do not certify machine safety.

## Current software protections
- Hardware permission policy is fail-closed in Core.
- Physical serial output remains hard-disabled.
- Simulated E-STOP, soft limits, alarms and recovery checks are software behaviors only.
- Recovery checkpoints are for inspection. They do not prove physical position and never automatically resume motion.

## Troubleshooting (offline application)
| Symptom | Safe response |
|---|---|
| App does not launch | Verify SHA-256, extract to a writable local folder, capture exact error and Windows build. |
| Settings warning | Preserve the existing settings file; check JSON syntax and permissions. Do not delete the original. |
| Board profile missing | Check that the `BoardProfiles` folder was extracted beside the app. A profile still does not imply hardware support. |
| G-code lines rejected | Read the reported source-line warning; verify dialect and unsupported commands with the CAM/post-processor owner. Do not strip commands blindly. |
| Toolpath preview looks wrong | Check units, absolute/incremental mode, arc-center mode, plane, stock and setup assumptions. Treat the preview as advisory. |
| Simulation E-STOP remains active | Use the simulated reset only after understanding the test state; it has no effect on a real safety circuit. |
| Lost power / uncertain position | Do not resume from a stored checkpoint. Inspect the machine physically and re-establish reference using an approved commissioning procedure. |

## Pre-commissioning checklist (future release only)
- [ ] Machine and controller exact model/revision/firmware recorded.
- [ ] Electrical drawings and manufacturer manuals available.
- [ ] Independent E-STOP and hazardous-energy controls validated by qualified personnel.
- [ ] Limit/home switches and disconnect fault behavior tested.
- [ ] Axis directions, travel, calibration and homing repeatability measured.
- [ ] Spindle/coolant and auxiliary interlocks reviewed.
- [ ] Stop behavior, loss of communication and power interruption tested safely.
- [ ] Risk assessment and signed commissioning record complete.
- [ ] Explicit authorization for a hardware-enabled build issued.

If there is any uncertainty about wiring, stopping, machine position or stored energy, stop and involve a qualified machine-safety professional.
